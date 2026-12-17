using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Zeus.Input.Translation;
using static Zeus.Input.Windows.NativeMethods;

namespace Zeus.Input.Windows;

/// <summary>
/// Keyboard and mouse capture through Raw Input. Runs a dedicated thread owning a message-only window,
/// registered with RIDEV_INPUTSINK (receives input while ZEUS is in the background) and RIDEV_DEVNOTIFY
/// (hot-plug notifications). Capture is read-only: it does not block or alter input reaching other apps.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed unsafe class RawInputSource : IInputSource
{
    public const string InjectedDeviceId = "rawinput:injected";

    private readonly Dictionary<IntPtr, string> _handleToId = new();
    private readonly InputEvent[] _scratch = new InputEvent[16];
    private readonly byte[] _buffer = new byte[1024];
    private WndProc? _wndProc; // must stay referenced while the window exists
    private IInputSink? _sink;
    private Thread? _thread;
    private IntPtr _hwnd;
    private string _className = "";
    private readonly ManualResetEventSlim _ready = new(false);
    private Exception? _startError;

    public string Name => "Raw Input";

    public void Start(IInputSink sink)
    {
        if (_thread is not null) return;
        _sink = sink;
        _ready.Reset();
        _thread = new Thread(Run) { IsBackground = true, Name = "ZEUS.RawInput", Priority = ThreadPriority.Highest };
        _thread.Start();
        _ready.Wait();
        if (_startError is not null) { _thread = null; throw _startError; }
    }

    public void Stop()
    {
        if (_thread is null) return;
        PostMessage(_hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        _thread.Join(2000);
        _thread = null;
    }

    public void Dispose() { Stop(); _ready.Dispose(); }

    private void Run()
    {
        try
        {
            var instance = GetModuleHandle(null);
            _className = "ZEUS.RawInput." + Environment.CurrentManagedThreadId;
            _wndProc = WindowProc;
            var wc = new WNDCLASSEX
            {
                Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), WndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                Instance = instance, ClassName = _className,
            };
            if (RegisterClassEx(ref wc) == 0) throw new InvalidOperationException($"RegisterClassEx failed ({Marshal.GetLastWin32Error()}).");
            _hwnd = CreateWindowEx(0, _className, "ZEUS Raw Input", 0, 0, 0, 0, 0, HWND_MESSAGE, IntPtr.Zero, instance, IntPtr.Zero);
            if (_hwnd == IntPtr.Zero) throw new InvalidOperationException($"CreateWindowEx failed ({Marshal.GetLastWin32Error()}).");

            var devices = new[]
            {
                new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x02, Flags = RIDEV_INPUTSINK | RIDEV_DEVNOTIFY, Target = _hwnd }, // mouse
                new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x06, Flags = RIDEV_INPUTSINK | RIDEV_DEVNOTIFY, Target = _hwnd }, // keyboard
            };
            if (!RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>()))
                throw new InvalidOperationException($"RegisterRawInputDevices failed ({Marshal.GetLastWin32Error()}).");

            EnumerateExisting();
        }
        catch (Exception ex)
        {
            _startError = ex;
            Cleanup();
            _ready.Set();
            return;
        }
        _ready.Set();

        while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
            DispatchMessage(ref msg);
        Cleanup();
    }

    private void Cleanup()
    {
        if (_hwnd != IntPtr.Zero)
        {
            var remove = new[]
            {
                new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x02, Flags = RIDEV_REMOVE },
                new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x06, Flags = RIDEV_REMOVE },
            };
            RegisterRawInputDevices(remove, 2, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
        if (_className.Length > 0) UnregisterClass(_className, GetModuleHandle(null));
    }

    private IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WM_INPUT:
                try { HandleInput(lParam); } catch { /* never let an exception unwind into user32 */ }
                break; // DefWindowProc must still be called for WM_INPUT
            case WM_INPUT_DEVICE_CHANGE:
                try { HandleDeviceChange((int)wParam, lParam); } catch { }
                return IntPtr.Zero;
            case WM_CLOSE:
                DestroyWindow(hwnd);
                _hwnd = IntPtr.Zero;
                return IntPtr.Zero;
            case WM_DESTROY:
                PostQuitMessage(0);
                return IntPtr.Zero;
        }
        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private void HandleInput(IntPtr hRawInput)
    {
        long ts = Stopwatch.GetTimestamp();
        uint size = (uint)_buffer.Length;
        uint headerSize = (uint)sizeof(RAWINPUTHEADER);
        fixed (byte* p = _buffer)
        {
            if (GetRawInputData(hRawInput, RID_INPUT, p, ref size, headerSize) == unchecked((uint)-1)) return;
            var header = (RAWINPUTHEADER*)p;
            byte* data = p + headerSize;
            // hDevice == 0: input injected with SendInput (other software, remote desktop...).
            string id = header->Device == IntPtr.Zero ? InjectedDeviceId : IdFor(header->Device);
            var sink = _sink!;

            if (header->Type == RIM_TYPEKEYBOARD)
            {
                var kb = (RAWKEYBOARD*)data;
                if (RawInputTranslator.TryKeyboard(kb->VKey, kb->MakeCode, kb->Flags, id, ts, out var e))
                    sink.Post(e);
            }
            else if (header->Type == RIM_TYPEMOUSE)
            {
                var m = (RAWMOUSE*)data;
                int n = RawInputTranslator.Mouse(m->Flags, m->ButtonFlags, m->ButtonData, m->LastX, m->LastY, id, ts, _scratch);
                for (int i = 0; i < n; i++) sink.Post(_scratch[i]);
            }
        }
    }

    private string IdFor(IntPtr handle)
    {
        if (_handleToId.TryGetValue(handle, out var id)) return id;
        // Device we have not been notified about yet (e.g. arrival raced with input).
        var info = Describe(handle);
        if (info is null) return InjectedDeviceId;
        _handleToId[handle] = info.Id;
        _sink!.OnDeviceChanged(info, true);
        return info.Id;
    }

    private void HandleDeviceChange(int change, IntPtr handle)
    {
        if (change == GIDC_ARRIVAL)
        {
            if (_handleToId.ContainsKey(handle)) return;
            var info = Describe(handle);
            if (info is null) return;
            _handleToId[handle] = info.Id;
            _sink!.OnDeviceChanged(info, true);
        }
        else if (change == GIDC_REMOVAL && _handleToId.Remove(handle, out var id))
        {
            // Name cannot be queried after removal; the registry knows the device by id.
            _sink!.OnDeviceChanged(new DeviceInfo(id, DeviceKind.Other, "", 0, 0, Name), false);
        }
    }

    private void EnumerateExisting()
    {
        uint count = 0, size = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();
        GetRawInputDeviceList(null, ref count, size);
        if (count == 0) return;
        var list = new RAWINPUTDEVICELIST[count];
        if (GetRawInputDeviceList(list, ref count, size) == unchecked((uint)-1)) return;
        foreach (var d in list.Take((int)count))
        {
            if (d.Type is not (RIM_TYPEMOUSE or RIM_TYPEKEYBOARD)) continue;
            var info = Describe(d.Device);
            if (info is null) continue;
            _handleToId[d.Device] = info.Id;
            _sink!.OnDeviceChanged(info, true);
        }
    }

    private DeviceInfo? Describe(IntPtr handle)
    {
        uint chars = 0;
        GetRawInputDeviceInfo(handle, RIDI_DEVICENAME, null, ref chars);
        if (chars == 0) return null;
        var name = new char[chars];
        fixed (char* n = name)
            if (GetRawInputDeviceInfo(handle, RIDI_DEVICENAME, n, ref chars) == unchecked((uint)-1)) return null;
        string path = new string(name).TrimEnd('\0');

        // RID_DEVICE_INFO: cbSize (uint) then dwType (uint) at offset 4.
        uint infoSize = 32;
        byte* info = stackalloc byte[32];
        *(uint*)info = 32;
        var kind = DeviceKind.Other;
        if (GetRawInputDeviceInfo(handle, RIDI_DEVICEINFO, info, ref infoSize) != unchecked((uint)-1))
            kind = *(uint*)(info + 4) switch { RIM_TYPEMOUSE => DeviceKind.Mouse, RIM_TYPEKEYBOARD => DeviceKind.Keyboard, _ => DeviceKind.Other };

        var (vid, pid) = RawInputTranslator.ParseVidPid(path);
        string friendly = vid != 0 ? $"{kind} {vid:X4}:{pid:X4}" : $"{kind} ({ShortPath(path)})";
        return new DeviceInfo(path, kind, friendly, vid, pid, Name);
    }

    private static string ShortPath(string path)
    {
        var parts = path.Split('#');
        return parts.Length > 1 ? parts[1] : path;
    }
}
