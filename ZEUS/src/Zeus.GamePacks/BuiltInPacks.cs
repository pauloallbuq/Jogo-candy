using Zeus.Controller;
using Zeus.Profiles;
using Zeus.Sensitivity;

namespace Zeus.GamePacks;

/// <summary>Packs that ship with ZEUS.</summary>
public static class BuiltInPacks
{
    public static IEnumerable<GamePack> All()
    {
        yield return Fortnite();
    }

    /// <summary>
    /// Fortnite: keyboard and mouse only. Epic forbids devices/software that make KB&amp;M appear as a controller, so this
    /// profile turns the virtual controller off and the GameGuard keeps it paused while Fortnite is in the foreground.
    /// ZEUS sends nothing to the game: the profile is about measuring and keeping your mouse setup consistent.
    /// </summary>
    public static GamePack Fortnite() => new()
    {
        Id = "zeus.fortnite",
        Name = "Fortnite — Teclado e Mouse",
        Game = "Fortnite",
        Version = "1.0",
        Author = "ZEUS",
        Description = "Perfil somente teclado e mouse. O controle virtual fica desligado e é pausado com o Fortnite em primeiro plano.",
        Processes = ["FortniteClient-Win64-Shipping", "FortniteLauncher"],
        VirtualControllerAllowed = false,
        Notes =
        [
            "O ZEUS não envia entradas ao Fortnite: o jogo usa seu teclado e mouse diretamente.",
            "Meça o DPI real do mouse em Calibração → DPI real do mouse (régua, 3+ medições).",
            "Meça a taxa de envio em Calibração → Taxa de envio; mantenha-a estável (ex.: 1000 Hz) para evitar variação.",
            "Ao trocar de DPI, use Sensibilidade → Calculadora → 'Converter para DPI' para manter o mesmo cm/360°.",
            "Desative 'Aumentar precisão do ponteiro' (aceleração) no Windows para o DPI medido corresponder ao jogo.",
            "Acompanhe latência interna e desconexões do mouse em Device Monitor durante as partidas.",
        ],
        Profiles =
        [
            new ZeusProfile
            {
                Name = "Fortnite (KB&M)",
                Description = "Controle virtual desligado; troca automática ao abrir o Fortnite.",
                KeyboardMouseOnly = true,
                Sensitivity = new SensitivitySettings(),
                Controller = new ControllerSettings { Source = ControllerSource.KeyboardMouse, RateHz = 500 },
            },
        ],
    };
}
