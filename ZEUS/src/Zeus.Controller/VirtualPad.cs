using System.Runtime.Versioning;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using Zeus.Input.Translation;

namespace Zeus.Controller;

public enum DriverState { Available, NotInstalled, Unsupported, Error }

public sealed record DriverStatus(DriverState State, string Message)
{
    public bool Available => State == DriverState.Available;
}

/// <summary>A connected virtual gamepad. Submit is called from the output thread only.</summary>
public interface IVirtualPad : IDisposable
{
    string Name { get; }
    void Submit(in GamepadState state);
}

public interface IVirtualPadFactory
{
    DriverStatus Probe();
    IVirtualPad Create();
}

/// <summary>Used where no virtual controller backend exists (non-Windows builds and tests of the "missing driver" path).</summary>
public sealed class UnavailablePadFactory(DriverStatus status) : IVirtualPadFactory
{
    public DriverStatus Probe() => status;
    public IVirtualPad Create() => throw new InvalidOperationException(status.Message);
}

/// <summary>
/// Virtual Xbox 360 controller through the ViGEmBus driver (Nefarius.ViGEm.Client, MIT).
/// ViGEmBus is a third-party driver that its author retired in 2023: it still installs and works on Windows 10/11 but
/// receives no updates. ZEUS does not install it and does not disguise the virtual device: it appears to Windows and
/// games as the standard ViGEm virtual controller.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ViGEmPadFactory : IVirtualPadFactory
{
    public const string DriverUrl = "https://github.com/nefarius/ViGEmBus/releases";

    public DriverStatus Probe()
    {
        try
        {
            using var client = new ViGEmClient();
            return new DriverStatus(DriverState.Available, "ViGEmBus instalado.");
        }
        catch (VigemBusNotFoundException)
        {
            return new DriverStatus(DriverState.NotInstalled, $"Driver ViGEmBus não encontrado. Instale-o a partir de {DriverUrl} (projeto descontinuado pelo autor, sem novas atualizações) e reinicie o ZEUS.");
        }
        catch (VigemBusVersionMismatchException)
        {
            return new DriverStatus(DriverState.Error, "Versão do ViGEmBus incompatível com o cliente. Atualize o driver para a última versão publicada.");
        }
        catch (Exception ex) when (ex is VigemBusAccessFailedException or DllNotFoundException or BadImageFormatException or TypeInitializationException)
        {
            return new DriverStatus(DriverState.Error, "Não foi possível acessar o ViGEmBus: " + ex.Message);
        }
    }

    public IVirtualPad Create() => new ViGEmPad();

    private sealed class ViGEmPad : IVirtualPad
    {
        private readonly ViGEmClient _client;
        private readonly IXbox360Controller _pad;
        private bool _disposed;

        public string Name => "Controle Xbox 360 virtual (ViGEm)";

        public ViGEmPad()
        {
            _client = new ViGEmClient();
            try
            {
                _pad = _client.CreateXbox360Controller();
                _pad.AutoSubmitReport = false;
                _pad.Connect();
            }
            catch
            {
                _client.Dispose();
                throw;
            }
        }

        public void Submit(in GamepadState s)
        {
            _pad.SetButtonsFull(s.Buttons);
            _pad.SetAxisValue(Xbox360Axis.LeftThumbX, s.LeftX);
            _pad.SetAxisValue(Xbox360Axis.LeftThumbY, s.LeftY);
            _pad.SetAxisValue(Xbox360Axis.RightThumbX, s.RightX);
            _pad.SetAxisValue(Xbox360Axis.RightThumbY, s.RightY);
            _pad.SetSliderValue(Xbox360Slider.LeftTrigger, s.LeftTrigger);
            _pad.SetSliderValue(Xbox360Slider.RightTrigger, s.RightTrigger);
            _pad.SubmitReport();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _pad.ResetReport(); _pad.SubmitReport(); _pad.Disconnect(); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { /* driver gone: nothing left to release */ }
            _client.Dispose();
        }
    }
}
