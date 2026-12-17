using System.Windows;
using System.Windows.Controls;
using Zeus.Scripts.Sandbox;

namespace Zeus.Desktop.Views.ScriptStudio;

/// <summary>
/// Sandbox: runs the generated module in the separate Zeus.ScriptHost process against an input timeline.
/// Limits: wall-clock timeout, memory limit, step budget per tick, no file/network/process access; Stop kills it at once.
/// </summary>
internal sealed class SandboxTab : StudioTab
{
    private const string SampleTimeline = """
        # Linha do tempo de entrada (uma linha por trecho)
        dt 10
        100ms
        300ms A=100
        200ms LX=-50
        100ms
        """;

    private readonly DockPanel _root = new();
    private readonly TextBox _timeline = Ui.Code(readOnly: false);
    private readonly TextBlock _status = Ui.Muted();
    private readonly TextBlock _limits = Ui.Muted();
    private readonly TextBox _log = Ui.Code();
    private readonly DataGrid _outputs = Ui.Grid(("Tick", "Tick", 0), ("Tempo", "Time", 0), ("Saídas diferentes de zero", "Values", 3));
    private readonly Button _run, _stop;
    private CancellationTokenSource? _cts;

    public override string Title => "Sandbox";
    public override FrameworkElement View => _root;

    public SandboxTab(StudioSession session) : base(session)
    {
        _timeline.Text = SampleTimeline;
        _run = Ui.Button("Executar no sandbox", async (_, _) => await Run(), accent: true);
        _stop = Ui.Button("Parar", (_, _) => _cts?.Cancel());
        _stop.IsEnabled = false;

        var top = new StackPanel();
        top.Children.Add(Ui.Muted("Testa o módulo gerado num processo separado (Zeus.ScriptHost), nunca no processo do ZEUS. " +
                                  "Formato: 'dt N' define o tick em ms; cada linha 'DURAÇÃOms CONTROLE=valor …' mantém essas entradas por esse tempo."));
        top.Children.Add(_limits);
        top.Children.Add(Ui.Toolbar(_run, _stop));
        top.Children.Add(_status);
        DockPanel.SetDock(top, Dock.Top);
        _root.Children.Add(top);

        var left = Ui.Titled("Entrada", _timeline);
        var right = new Grid();
        right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star) });
        right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var outPane = Ui.Titled("Saídas por tick (somente mudanças)", _outputs);
        right.Children.Add(outPane);
        var logPane = Ui.Titled("Log e exceções", _log);
        Grid.SetRow(logPane, 1);
        right.Children.Add(logPane);

        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        g.Children.Add(left);
        Grid.SetColumn(right, 1);
        right.Margin = new Thickness(12, 0, 0, 0);
        g.Children.Add(right);
        _root.Children.Add(g);
    }

    public override void Refresh()
    {
        var host = Session.Studio.Sandbox.FindHost();
        var m = Session.Module;
        _limits.Text = (host is null ? "⚠ Zeus.ScriptHost não encontrado ao lado do ZEUS.exe — o sandbox não pode ser executado. " : "Host do sandbox pronto. ")
                       + "Limites: 5 s de execução, 128 MB de memória, 100 000 passos por tick, até 100 000 ticks."
                       + (m is null ? "" : $" Módulo: {m.Id} v{m.Version}. Parâmetros: " +
                          (m.Settings.Count == 0 ? "nenhum" : string.Join(", ", Session.SandboxParameters().Select(kv => $"{kv.Key}={kv.Value}"))));
        _run.IsEnabled = host is not null && m is not null && _cts is null;
        if (Session.Entry is null) _status.Text = "Nenhum script aberto.";
        else if (m is null) _status.Text = "Gere o módulo (aba Módulo) para testá-lo no sandbox.";
    }

    public override void Leaving() => _cts?.Cancel();

    private async Task Run()
    {
        var m = Session.Module;
        if (m is null || _cts is not null) return;
        _cts = new CancellationTokenSource();
        _run.IsEnabled = false;
        _stop.IsEnabled = true;
        _status.Text = "Executando…";
        _log.Text = "";
        _outputs.ItemsSource = null;
        try
        {
            var result = await Session.Studio.RunSandboxAsync(m, _timeline.Text, Session.SandboxParameters(), _cts.Token);
            Show(result);
        }
        catch (FormatException ex) { _status.Text = "Linha do tempo inválida: " + ex.Message; }
        catch (Exception ex)
        {
            _status.Text = "Falha ao executar o sandbox: " + ex.Message;
            App.Runtime.Logger.For("Scripts").Error("Sandbox falhou.", ex);
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            _stop.IsEnabled = false;
            Refresh();
        }
    }

    private void Show(SandboxResult r)
    {
        _status.Text = $"{r.Status} — {r.Message} (processo: {r.ElapsedMs:F0} ms" + (r.ExitCode is { } c ? $", código {c})" : ")");
        _status.SetResourceReference(TextBlock.ForegroundProperty, r.Status == SandboxStatus.Ok ? "Ok" : "Bad");
        var lines = new List<string>();
        if (r.Response is { } resp)
        {
            lines.AddRange(resp.Log);
            lines.Add($"{resp.Ticks} tick(s) em {resp.ElapsedMs:F1} ms · memória gerenciada máx. {resp.PeakManagedBytes / 1024.0:F0} KB");
            if (!resp.Ok) lines.Add($"EXCEÇÃO {resp.ErrorCode} no tick {resp.FailedAtTick}: {resp.Error}");

            var frames = SandboxTimeline.Parse(_timeline.Text);
            var rows = new List<object>();
            string? previous = null;
            int time = 0;
            for (int i = 0; i < resp.Outputs.Count; i++)
            {
                time += i < frames.Count ? frames[i].DtMs : 0;
                var values = resp.Outputs[i].Count == 0 ? "(nada)" : string.Join("  ", resp.Outputs[i].Select(kv => $"{kv.Key}={kv.Value}"));
                if (values == previous) continue;
                previous = values;
                rows.Add(new { Tick = i, Time = $"{time} ms", Values = values });
            }
            _outputs.ItemsSource = rows;
        }
        if (!string.IsNullOrWhiteSpace(r.Stderr)) lines.Add("stderr: " + r.Stderr.Trim());
        _log.Text = string.Join('\n', lines);
    }
}

/// <summary>History: library activity, saved versions (open/restore) and module versions.</summary>
internal sealed class HistoryTab(StudioSession session) : StudioTab(session)
{
    private readonly ScrollViewer _root = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    public override string Title => "Histórico";
    public override FrameworkElement View => _root;

    public override void Refresh()
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        _root.Content = panel;
        var e = Session.Entry;
        if (e is null) { panel.Children.Add(NoScript()); return; }

        panel.Children.Add(Ui.H2($"Versões salvas ({e.Versions.Count})"));
        var versions = Ui.Grid(("Versão", "Number", 0), ("Criada", "Created", 0), ("Nota", "Note", 2), ("Caracteres", "Characters", 0), ("SHA-256", "Sha", 1));
        versions.ItemsSource = e.Versions.OrderByDescending(v => v.Number)
            .Select(v => new { v.Number, Created = v.CreatedAt.LocalDateTime.ToString("g"), v.Note, v.Characters, Sha = v.Sha256[..16] + "…" }).ToList();
        versions.MaxHeight = 260;
        panel.Children.Add(versions);
        int Selected() => versions.SelectedItem?.GetType().GetProperty("Number")?.GetValue(versions.SelectedItem) as int? ?? 0;
        panel.Children.Add(Ui.Toolbar(
            Ui.Button("Abrir versão no editor", (_, _) => { if (Selected() is > 0 and var n) Session.OpenVersion(n); }),
            Ui.Button("Restaurar como nova versão", (_, _) =>
            {
                if (Selected() is not (> 0 and var n)) return;
                Session.OpenVersion(n);
                Session.SaveVersion($"Restaurado da v{n}");
            })));

        panel.Children.Add(Ui.H2($"Atividade ({e.History.Count})"));
        var hist = Ui.Grid(("Quando", "At", 0), ("Ação", "Action", 1), ("Detalhe", "Detail", 3));
        hist.ItemsSource = e.History.OrderByDescending(h => h.At).Select(h => new { At = h.At.LocalDateTime.ToString("g"), h.Action, h.Detail }).ToList();
        hist.MaxHeight = 320;
        panel.Children.Add(hist);

        if (Session.Module is { } m)
        {
            panel.Children.Add(Ui.H2($"Módulo {m.Id}"));
            var mh = Ui.Grid(("Quando", "At", 0), ("Versão", "Version", 0), ("Alteração", "Change", 3));
            mh.ItemsSource = m.History.OrderByDescending(h => h.At).Select(h => new { At = h.At.LocalDateTime.ToString("g"), h.Version, h.Change }).ToList();
            mh.MaxHeight = 220;
            panel.Children.Add(mh);
        }
    }
}
