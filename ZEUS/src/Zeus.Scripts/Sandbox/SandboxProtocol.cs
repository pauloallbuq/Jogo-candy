using System.Globalization;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.IR;

namespace Zeus.Scripts.Sandbox;

public sealed class SandboxFrame
{
    public int DtMs { get; set; } = 10;
    /// <summary>Control name (A, RT, LX…) → value on the GPC scale.</summary>
    public Dictionary<string, int> Inputs { get; set; } = new();
}

public sealed class SandboxRequest
{
    public IrModule Module { get; set; } = new();
    public Dictionary<string, int> Parameters { get; set; } = new();
    public List<SandboxFrame> Frames { get; set; } = new();
    public int MaxStepsPerTick { get; set; } = 100_000;
    public int MaxArrayLength { get; set; } = 65_536;
}

public sealed class SandboxResponse
{
    public bool Ok { get; set; }
    public string? ErrorCode { get; set; }
    public string? Error { get; set; }
    public int FailedAtTick { get; set; } = -1;
    /// <summary>Per tick: controls whose output is non-zero.</summary>
    public List<Dictionary<string, int>> Outputs { get; set; } = new();
    public List<string> Log { get; set; } = new();
    public long Ticks { get; set; }
    public double ElapsedMs { get; set; }
    public long PeakManagedBytes { get; set; }
}

/// <summary>
/// Input timeline for sandbox tests. One line per segment:
/// <code>
/// # comentário
/// dt 10                 (duração de cada tick em ms; padrão 10)
/// 200ms                 (nada pressionado por 200 ms)
/// 300ms A=100 LX=-50    (A pressionado e analógico esquerdo à esquerda por 300 ms)
/// </code>
/// </summary>
public static class SandboxTimeline
{
    public const int MaxFrames = 100_000;

    public static List<SandboxFrame> Parse(string text)
    {
        var frames = new List<SandboxFrame>();
        int dt = 10, lineNo = 0;
        foreach (var raw in (text ?? "").Split('\n'))
        {
            lineNo++;
            var line = raw.Split('#')[0].Trim();
            if (line.Length == 0) continue;
            var parts = line.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts[0] == "dt")
            {
                if (parts.Length != 2 || !int.TryParse(parts[1], out dt) || dt is < 1 or > 1000)
                    throw new FormatException($"Linha {lineNo}: 'dt' deve ser um número entre 1 e 1000.");
                continue;
            }
            if (!parts[0].EndsWith("ms", StringComparison.OrdinalIgnoreCase) || !int.TryParse(parts[0][..^2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int duration) || duration <= 0)
                throw new FormatException($"Linha {lineNo}: comece com a duração, por exemplo '300ms'.");
            var inputs = new Dictionary<string, int>();
            foreach (var kv in parts.Skip(1))
            {
                var p = kv.Split('=');
                if (p.Length != 2 || !Enum.TryParse<Control>(p[0], true, out var c) || !Enum.IsDefined(c) || !int.TryParse(p[1], out int v))
                    throw new FormatException($"Linha {lineNo}: '{kv}' inválido. Use CONTROLE=valor, por exemplo A=100 ou LX=-50.");
                inputs[c.ToString()] = v;
            }
            for (int t = 0; t < duration; t += dt)
            {
                frames.Add(new SandboxFrame { DtMs = dt, Inputs = inputs });
                if (frames.Count > MaxFrames) throw new FormatException($"Linha do tempo longa demais (máximo {MaxFrames} ticks).");
            }
        }
        return frames;
    }

    public const string Example = """
        # Linha do tempo de teste (cada linha: duração e controles)
        dt 10
        100ms
        300ms A=100
        200ms
        300ms LX=-60 LY=40
        """;
}
