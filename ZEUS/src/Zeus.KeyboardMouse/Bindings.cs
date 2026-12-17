using System.Text.Json.Serialization;
using Zeus.Input;

namespace Zeus.KeyboardMouse;

public enum KbmSourceKind { Key, MouseButton, WheelUp, WheelDown }

/// <summary>A keyboard key (Code = Windows virtual-key, left/right modifiers distinct), mouse button (0–4) or wheel direction.</summary>
public sealed record KbmSource(KbmSourceKind Kind, int Code)
{
    [JsonIgnore]
    public string Display => Kind switch
    {
        KbmSourceKind.Key => KeyNames.Name(Code),
        KbmSourceKind.MouseButton => Code switch { 0 => "Mouse esquerdo", 1 => "Mouse direito", 2 => "Mouse meio", 3 => "Mouse X1", 4 => "Mouse X2", _ => $"Mouse {Code}" },
        KbmSourceKind.WheelUp => "Roda ↑",
        _ => "Roda ↓",
    };
}

/// <summary>Controller element a binding drives.</summary>
public enum KbmTarget
{
    A, B, X, Y, LB, RB, Back, Start, Guide, LS, RS, DPadUp, DPadDown, DPadLeft, DPadRight,
    LT, RT,
    LeftStickUp, LeftStickDown, LeftStickLeft, LeftStickRight,
    RightStickUp, RightStickDown, RightStickLeft, RightStickRight,
}

public enum BindingMode
{
    /// <summary>Active while held.</summary>
    Hold,
    /// <summary>Each press switches on/off.</summary>
    Toggle,
}

public sealed class KbmBinding
{
    public KbmSource Source { get; set; } = new(KbmSourceKind.Key, 0);
    public KbmTarget Target { get; set; }
    /// <summary>Strength for sticks/triggers (0.05–1). Buttons ignore it.</summary>
    public double Value { get; set; } = 1.0;
    public BindingMode Mode { get; set; } = BindingMode.Hold;

    public void Validate()
    {
        if (Value is < 0.05 or > 1) throw new ArgumentException("Intensidade deve estar entre 0,05 e 1.");
        if (Source.Kind == KbmSourceKind.Key && Source.Code is < 1 or > 254) throw new ArgumentException("Tecla inválida.");
        if (Source.Kind == KbmSourceKind.MouseButton && Source.Code is < 0 or > 4) throw new ArgumentException("Botão do mouse inválido.");
        if (!Enum.IsDefined(Target)) throw new ArgumentException("Destino inválido.");
    }
}

public sealed class KbmProfile
{
    public string Name { get; set; } = "Padrão";
    /// <summary>Mouse movement drives the right stick (see Sensitivity → Mouse → analógico).</summary>
    public bool MouseToRightStick { get; set; } = true;
    public List<KbmBinding> Bindings { get; set; } = new();

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name)) throw new ArgumentException("O perfil precisa de um nome.");
        foreach (var b in Bindings) b.Validate();
    }

    /// <summary>A neutral starting layout (movement, face buttons, triggers on the mouse). Any game's own controls may differ.</summary>
    public static KbmProfile CreateDefault()
    {
        KbmBinding K(int vk, KbmTarget t, double v = 1) => new() { Source = new(KbmSourceKind.Key, vk), Target = t, Value = v };
        KbmBinding M(int b, KbmTarget t) => new() { Source = new(KbmSourceKind.MouseButton, b), Target = t };
        return new KbmProfile
        {
            Name = "Padrão",
            Bindings =
            [
                K('W', KbmTarget.LeftStickUp), K('S', KbmTarget.LeftStickDown), K('A', KbmTarget.LeftStickLeft), K('D', KbmTarget.LeftStickRight),
                K(0x20, KbmTarget.A), K('C', KbmTarget.B), K('E', KbmTarget.X), K('Q', KbmTarget.Y),
                K('G', KbmTarget.LB), K('F', KbmTarget.RB), K(0xA0, KbmTarget.LS), K('V', KbmTarget.RS),
                K(0x09, KbmTarget.Back), K(0x1B, KbmTarget.Start),
                K(0x26, KbmTarget.DPadUp), K(0x28, KbmTarget.DPadDown), K(0x25, KbmTarget.DPadLeft), K(0x27, KbmTarget.DPadRight),
                M(0, KbmTarget.RT), M(1, KbmTarget.LT),
                new() { Source = new(KbmSourceKind.WheelUp, 0), Target = KbmTarget.DPadUp },
                new() { Source = new(KbmSourceKind.WheelDown, 0), Target = KbmTarget.DPadDown },
            ],
        };
    }
}

public sealed class KbmSettings
{
    public int SchemaVersion { get; set; } = 1;
    public string ActiveProfile { get; set; } = "Padrão";
    public List<KbmProfile> Profiles { get; set; } = new();
    /// <summary>Key that switches the virtual controller output on/off from anywhere (default: Pause).</summary>
    public int OutputToggleKey { get; set; } = 0x13;
    /// <summary>How long one wheel notch keeps its binding pressed.</summary>
    public int WheelPulseMs { get; set; } = 60;

    public void Validate()
    {
        if (Profiles.Count == 0) throw new ArgumentException("É preciso pelo menos um perfil.");
        foreach (var p in Profiles) p.Validate();
        if (Profiles.Select(p => p.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != Profiles.Count) throw new ArgumentException("Nomes de perfil repetidos.");
        if (Profiles.All(p => p.Name != ActiveProfile)) throw new ArgumentException("Perfil ativo não existe.");
        if (OutputToggleKey is < 0 or > 254) throw new ArgumentException("Tecla de ativação inválida.");
        if (WheelPulseMs is < 10 or > 1000) throw new ArgumentException("Pulso da roda deve estar entre 10 e 1000 ms.");
    }
}

/// <summary>Readable names for virtual-key codes.</summary>
public static class KeyNames
{
    private static readonly Dictionary<int, string> Names = new()
    {
        [0x08] = "Backspace", [0x09] = "Tab", [0x0D] = "Enter", [0x13] = "Pause", [0x14] = "Caps Lock", [0x1B] = "Esc", [0x20] = "Espaço",
        [0x21] = "Page Up", [0x22] = "Page Down", [0x23] = "End", [0x24] = "Home", [0x25] = "←", [0x26] = "↑", [0x27] = "→", [0x28] = "↓",
        [0x2C] = "Print Screen", [0x2D] = "Insert", [0x2E] = "Delete", [0x91] = "Scroll Lock", [0x90] = "Num Lock",
        [0xA0] = "Shift esq.", [0xA1] = "Shift dir.", [0xA2] = "Ctrl esq.", [0xA3] = "Ctrl dir.", [0xA4] = "Alt esq.", [0xA5] = "Alt dir.",
        [0x5B] = "Win esq.", [0x5C] = "Win dir.", [0x5D] = "Menu",
        [0xBA] = ";", [0xBB] = "=", [0xBC] = ",", [0xBD] = "-", [0xBE] = ".", [0xBF] = "/", [0xC0] = "`", [0xDB] = "[", [0xDC] = "\\", [0xDD] = "]", [0xDE] = "'",
        [0x6A] = "Num *", [0x6B] = "Num +", [0x6D] = "Num -", [0x6E] = "Num .", [0x6F] = "Num /",
    };

    public static string Name(int vk)
    {
        if (Names.TryGetValue(vk, out var n)) return n;
        if (vk is >= 'A' and <= 'Z' or >= '0' and <= '9') return ((char)vk).ToString();
        if (vk is >= 0x70 and <= 0x87) return $"F{vk - 0x6F}";
        if (vk is >= 0x60 and <= 0x69) return $"Num {vk - 0x60}";
        return $"VK 0x{vk:X2}";
    }
}

/// <summary>Maps <see cref="KbmTarget"/> buttons to XInput flags.</summary>
internal static class TargetMap
{
    public static ushort Button(KbmTarget t) => t switch
    {
        KbmTarget.A => (ushort)GamepadButton.A, KbmTarget.B => (ushort)GamepadButton.B,
        KbmTarget.X => (ushort)GamepadButton.X, KbmTarget.Y => (ushort)GamepadButton.Y,
        KbmTarget.LB => (ushort)GamepadButton.LeftShoulder, KbmTarget.RB => (ushort)GamepadButton.RightShoulder,
        KbmTarget.Back => (ushort)GamepadButton.Back, KbmTarget.Start => (ushort)GamepadButton.Start,
        KbmTarget.Guide => 0x0400, // XInput/ViGEm guide bit
        KbmTarget.LS => (ushort)GamepadButton.LeftThumb, KbmTarget.RS => (ushort)GamepadButton.RightThumb,
        KbmTarget.DPadUp => (ushort)GamepadButton.DPadUp, KbmTarget.DPadDown => (ushort)GamepadButton.DPadDown,
        KbmTarget.DPadLeft => (ushort)GamepadButton.DPadLeft, KbmTarget.DPadRight => (ushort)GamepadButton.DPadRight,
        _ => 0,
    };
}
