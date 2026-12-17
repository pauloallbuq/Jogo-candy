namespace Zeus.Scripts.Gpc;

public enum FunctionCategory { Input, Controller, Sensitivity, Calibration, Profile, Device, Utility, Event, Other }

/// <summary>How a GPC built-in maps onto ZEUS.</summary>
public enum BuiltinSupport
{
    /// <summary>Converted with the same semantics.</summary>
    Supported,
    /// <summary>Converted, with documented differences.</summary>
    Partial,
    /// <summary>Depends on Cronus hardware (OLED, LED, slots, console detection...). Not convertible.</summary>
    HardwareSpecific,
    /// <summary>Known GPC function, not implemented in ZEUS.</summary>
    Unsupported,
}

public sealed record GpcBuiltin(string Name, FunctionCategory Category, BuiltinSupport Support, string Signature, string Description);

/// <summary>Logical control in ZEUS IR. Values use the GPC scale: sticks −100..100, buttons/triggers 0..100.</summary>
public enum Control
{
    Guide = 0, Back = 1, Start = 2, RB = 3, RT = 4, RS = 5, LB = 6, LT = 7, LS = 8,
    RX = 9, RY = 10, LX = 11, LY = 12, Up = 13, Down = 14, Left = 15, Right = 16,
    Y = 17, B = 18, A = 19, X = 20, Touch = 27,
}

/// <summary>
/// Reference data for GPC: built-in functions and controller identifiers.
/// Control indices follow the public Cronus identifier table (PS4_*/XB1_* share indices 0–20).
/// Scripts may use names, aliases via define, or raw numbers — all resolve to <see cref="Control"/>.
/// </summary>
public static class GpcCatalog
{
    public static readonly IReadOnlyDictionary<string, GpcBuiltin> Builtins = new[]
    {
        B("get_val", FunctionCategory.Input, BuiltinSupport.Supported, "get_val(control)", "Valor atual do controle (já com alterações feitas nesta iteração)."),
        B("get_ival", FunctionCategory.Input, BuiltinSupport.Supported, "get_ival(control)", "Valor original de entrada do controle."),
        B("get_lval", FunctionCategory.Input, BuiltinSupport.Supported, "get_lval(control)", "Valor do controle na iteração anterior."),
        B("get_ptime", FunctionCategory.Input, BuiltinSupport.Supported, "get_ptime(control)", "Tempo (ms) desde a última mudança de estado do controle."),
        B("get_brtime", FunctionCategory.Input, BuiltinSupport.Unsupported, "get_brtime(control)", "Tempo desde a última liberação."),
        B("event_press", FunctionCategory.Event, BuiltinSupport.Supported, "event_press(control)", "Verdadeiro na iteração em que o controle é pressionado."),
        B("event_release", FunctionCategory.Event, BuiltinSupport.Supported, "event_release(control)", "Verdadeiro na iteração em que o controle é solto."),
        B("set_val", FunctionCategory.Controller, BuiltinSupport.Supported, "set_val(control, value)", "Define o valor de saída do controle."),
        B("block", FunctionCategory.Controller, BuiltinSupport.Supported, "block(control, ms)", "Bloqueia a saída do controle por um tempo."),
        B("swap", FunctionCategory.Controller, BuiltinSupport.Supported, "swap(control1, control2)", "Troca dois controles."),
        B("remap", FunctionCategory.Controller, BuiltinSupport.Supported, "remap(from, to)", "Remapeia um controle para outro."),
        B("unmap", FunctionCategory.Controller, BuiltinSupport.Supported, "unmap(control)", "Desliga a saída de um controle."),
        B("sensitivity", FunctionCategory.Sensitivity, BuiltinSupport.Partial, "sensitivity(control, midpoint, sensitivity)", "Escala o controle. Apenas midpoint NOT_USE é convertido."),
        B("deadzone", FunctionCategory.Calibration, BuiltinSupport.Unsupported, "deadzone(x, y, dzx, dzy)", "Deadzone do Cronus; a semântica exata não é reproduzida — use o Calibration Engine."),
        B("stickize", FunctionCategory.Calibration, BuiltinSupport.Unsupported, "stickize(x, y, radius)", "Conversão para analógico; use o Keyboard & Mouse Engine."),
        B("combo_run", FunctionCategory.Utility, BuiltinSupport.Supported, "combo_run(combo)", "Inicia um combo se não estiver em execução."),
        B("combo_stop", FunctionCategory.Utility, BuiltinSupport.Supported, "combo_stop(combo)", "Para um combo."),
        B("combo_restart", FunctionCategory.Utility, BuiltinSupport.Supported, "combo_restart(combo)", "Reinicia um combo."),
        B("combo_running", FunctionCategory.Utility, BuiltinSupport.Supported, "combo_running(combo)", "Verdadeiro se o combo estiver em execução."),
        B("combo_stopped", FunctionCategory.Utility, BuiltinSupport.Supported, "combo_stopped(combo)", "Verdadeiro se o combo não estiver em execução."),
        B("call", FunctionCategory.Utility, BuiltinSupport.Supported, "call(combo)", "Executa um combo dentro de outro e continua depois dele."),
        B("wait", FunctionCategory.Utility, BuiltinSupport.Supported, "wait(ms)", "Mantém as saídas do passo atual do combo pelo tempo indicado."),
        B("get_rtime", FunctionCategory.Utility, BuiltinSupport.Supported, "get_rtime()", "Duração (ms) da iteração anterior."),
        B("abs", FunctionCategory.Utility, BuiltinSupport.Supported, "abs(v)", "Valor absoluto."),
        B("inv", FunctionCategory.Utility, BuiltinSupport.Supported, "inv(v)", "Inverte o sinal."),
        B("pow", FunctionCategory.Utility, BuiltinSupport.Supported, "pow(base, exp)", "Potência inteira."),
        B("isqrt", FunctionCategory.Utility, BuiltinSupport.Supported, "isqrt(v)", "Raiz quadrada inteira."),
        B("min", FunctionCategory.Utility, BuiltinSupport.Supported, "min(a, b)", "Menor valor."),
        B("max", FunctionCategory.Utility, BuiltinSupport.Supported, "max(a, b)", "Maior valor."),
        B("clamp", FunctionCategory.Utility, BuiltinSupport.Supported, "clamp(v, lo, hi)", "Limita um valor."),
        B("test_bit", FunctionCategory.Utility, BuiltinSupport.Supported, "test_bit(v, bit)", "Testa um bit."),
        B("set_bit", FunctionCategory.Utility, BuiltinSupport.Unsupported, "set_bit(var, bit)", "Altera variável por referência."),
        B("clear_bit", FunctionCategory.Utility, BuiltinSupport.Unsupported, "clear_bit(var, bit)", "Altera variável por referência."),
        B("random", FunctionCategory.Utility, BuiltinSupport.Unsupported, "random(lo, hi)", "Números aleatórios não são convertidos (resultado não reproduzível)."),
        B("set_pvar", FunctionCategory.Profile, BuiltinSupport.Unsupported, "set_pvar(slot, value)", "Variável persistente do dispositivo; no ZEUS use parâmetros do perfil."),
        B("get_pvar", FunctionCategory.Profile, BuiltinSupport.Unsupported, "get_pvar(slot, min, max, default)", "Variável persistente do dispositivo; no ZEUS use parâmetros do perfil."),
        B("get_slot", FunctionCategory.Profile, BuiltinSupport.HardwareSpecific, "get_slot()", "Slot de memória do dispositivo Cronus."),
        B("load_slot", FunctionCategory.Profile, BuiltinSupport.HardwareSpecific, "load_slot(n)", "Troca de slot no dispositivo Cronus."),
        B("set_led", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "set_led(led, state)", "LED do controle via dispositivo Cronus."),
        B("set_ledx", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "set_ledx(led, n)", "LED do controle via dispositivo Cronus."),
        B("get_led", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "get_led(led)", "LED do controle via dispositivo Cronus."),
        B("set_rgb", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "set_rgb(r, g, b)", "Cor da light bar via dispositivo Cronus."),
        B("set_rumble", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "set_rumble(motor, value)", "Vibração via dispositivo Cronus."),
        B("get_rumble", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "get_rumble(motor)", "Vibração via dispositivo Cronus."),
        B("block_rumble", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "block_rumble()", "Vibração via dispositivo Cronus."),
        B("reset_rumble", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "reset_rumble()", "Vibração via dispositivo Cronus."),
        B("get_battery", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "get_battery()", "Bateria lida pelo dispositivo Cronus."),
        B("get_controller", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "get_controller()", "Tipo de controle conectado ao Cronus."),
        B("get_console", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "get_console()", "Console conectado ao Cronus."),
        B("turn_off", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "turn_off()", "Desliga o controle via Cronus."),
        B("ps4_touchpad", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "ps4_touchpad(axis)", "Touchpad via Cronus."),
        B("ps4_authtimeout", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "ps4_authtimeout()", "Autenticação PS4 do Cronus."),
        B("vm_tctrl", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "vm_tctrl(ms)", "Tempo da VM do Cronus."),
        B("cls_oled", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "cls_oled(color)", "Tela OLED do Cronus Zen."),
        B("line_oled", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "line_oled(...)", "Tela OLED do Cronus Zen."),
        B("rect_oled", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "rect_oled(...)", "Tela OLED do Cronus Zen."),
        B("circle_oled", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "circle_oled(...)", "Tela OLED do Cronus Zen."),
        B("pixel_oled", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "pixel_oled(...)", "Tela OLED do Cronus Zen."),
        B("putc_oled", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "putc_oled(...)", "Tela OLED do Cronus Zen."),
        B("puts_oled", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "puts_oled(...)", "Tela OLED do Cronus Zen."),
        B("print", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "print(...)", "Tela OLED do Cronus Zen."),
        B("printf", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "printf(...)", "Tela OLED do Cronus Zen."),
        B("image_oled", FunctionCategory.Device, BuiltinSupport.HardwareSpecific, "image_oled(...)", "Tela OLED do Cronus Zen."),
        B("set_polar", FunctionCategory.Controller, BuiltinSupport.Unsupported, "set_polar(stick, angle, radius)", "Coordenadas polares do Cronus Zen."),
        B("get_polar", FunctionCategory.Input, BuiltinSupport.Unsupported, "get_polar(stick, which)", "Coordenadas polares do Cronus Zen."),
        B("get_ipolar", FunctionCategory.Input, BuiltinSupport.Unsupported, "get_ipolar(stick, which)", "Coordenadas polares do Cronus Zen."),
    }.ToDictionary(b => b.Name, StringComparer.Ordinal);

    private static GpcBuiltin B(string n, FunctionCategory c, BuiltinSupport s, string sig, string d) => new(n, c, s, sig, d);

    /// <summary>Named constants that GPC predefines and that are not controls.</summary>
    public static readonly IReadOnlyDictionary<string, int> Constants = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["TRUE"] = 1, ["FALSE"] = 0, ["NOT_USE"] = -1,
        ["LED_1"] = 0, ["LED_2"] = 1, ["LED_3"] = 2, ["LED_4"] = 3,
        ["RUMBLE_A"] = 0, ["RUMBLE_B"] = 1, ["RUMBLE_RT"] = 2, ["RUMBLE_LT"] = 3,
        ["PIO_PS3"] = 1, ["PIO_XB360"] = 2, ["PIO_PS4"] = 3, ["PIO_XB1"] = 4,
    };

    private static readonly Dictionary<string, Control> ControlNames = BuildControls();

    private static Dictionary<string, Control> BuildControls()
    {
        var d = new Dictionary<string, Control>(StringComparer.Ordinal);
        void Add(Control c, params string[] names) { foreach (var n in names) d[n] = c; }
        Add(Control.Guide, "PS4_PS", "PS5_PS", "PS3_PS", "XB1_XBOX", "XB360_XBOX");
        Add(Control.Back, "PS4_SHARE", "PS5_CREATE", "PS3_SELECT", "XB1_VIEW", "XB360_BACK");
        Add(Control.Start, "PS4_OPTIONS", "PS5_OPTIONS", "PS3_START", "XB1_MENU", "XB360_START");
        Add(Control.RB, "PS4_R1", "PS5_R1", "PS3_R1", "XB1_RB", "XB360_RB");
        Add(Control.RT, "PS4_R2", "PS5_R2", "PS3_R2", "XB1_RT", "XB360_RT");
        Add(Control.RS, "PS4_R3", "PS5_R3", "PS3_R3", "XB1_RS", "XB360_RS");
        Add(Control.LB, "PS4_L1", "PS5_L1", "PS3_L1", "XB1_LB", "XB360_LB");
        Add(Control.LT, "PS4_L2", "PS5_L2", "PS3_L2", "XB1_LT", "XB360_LT");
        Add(Control.LS, "PS4_L3", "PS5_L3", "PS3_L3", "XB1_LS", "XB360_LS");
        Add(Control.RX, "PS4_RX", "PS5_RX", "PS3_RX", "XB1_RX", "XB360_RX", "STICK_1_X");
        Add(Control.RY, "PS4_RY", "PS5_RY", "PS3_RY", "XB1_RY", "XB360_RY", "STICK_1_Y");
        Add(Control.LX, "PS4_LX", "PS5_LX", "PS3_LX", "XB1_LX", "XB360_LX", "STICK_2_X");
        Add(Control.LY, "PS4_LY", "PS5_LY", "PS3_LY", "XB1_LY", "XB360_LY", "STICK_2_Y");
        Add(Control.Up, "PS4_UP", "PS5_UP", "PS3_UP", "XB1_UP", "XB360_UP");
        Add(Control.Down, "PS4_DOWN", "PS5_DOWN", "PS3_DOWN", "XB1_DOWN", "XB360_DOWN");
        Add(Control.Left, "PS4_LEFT", "PS5_LEFT", "PS3_LEFT", "XB1_LEFT", "XB360_LEFT");
        Add(Control.Right, "PS4_RIGHT", "PS5_RIGHT", "PS3_RIGHT", "XB1_RIGHT", "XB360_RIGHT");
        Add(Control.Y, "PS4_TRIANGLE", "PS5_TRIANGLE", "PS3_TRIANGLE", "XB1_Y", "XB360_Y");
        Add(Control.B, "PS4_CIRCLE", "PS5_CIRCLE", "PS3_CIRCLE", "XB1_B", "XB360_B");
        Add(Control.A, "PS4_CROSS", "PS5_CROSS", "PS3_CROSS", "XB1_A", "XB360_A");
        Add(Control.X, "PS4_SQUARE", "PS5_SQUARE", "PS3_SQUARE", "XB1_X", "XB360_X");
        Add(Control.Touch, "PS4_TOUCH", "PS5_TOUCH");
        return d;
    }

    public static IEnumerable<string> ControlIdentifiers => ControlNames.Keys;

    public static bool TryControl(string name, out Control c) => ControlNames.TryGetValue(name, out c);

    public static bool TryControl(int index, out Control c)
    {
        c = (Control)index;
        return Enum.IsDefined(c);
    }

    public static bool IsStick(Control c) => c is Control.RX or Control.RY or Control.LX or Control.LY;
    /// <summary>Right stick: camera/aim on virtually every shooter.</summary>
    public static bool IsAimAxis(Control c) => c is Control.RX or Control.RY;
    /// <summary>Triggers: fire (RT) and aim down sights (LT) on the default layout of console/PC shooters.</summary>
    public static bool IsFireOrAim(Control c) => c is Control.RT or Control.LT;

    /// <summary>Alias names that scripts use for fire/aim buttons (e.g. "define FIRE = PS4_R1;").</summary>
    public static bool IsFireOrAimAlias(string name)
    {
        var n = name.ToUpperInvariant();
        return n.Contains("FIRE") || n.Contains("SHOOT") || n.Contains("ADS") || n.Contains("AIM") || n.Contains("SCOPE");
    }

    /// <summary>Everything the editor can autocomplete.</summary>
    public static IEnumerable<string> CompletionWords =>
        Builtins.Keys.Concat(ControlNames.Keys).Concat(Constants.Keys).Concat(GpcParser.Keywords).Distinct().OrderBy(s => s, StringComparer.Ordinal);
}
