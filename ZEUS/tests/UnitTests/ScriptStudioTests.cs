using System.Text;
using Zeus.Core.Configuration;
using Zeus.Scripts.Analysis;
using Zeus.Scripts.Conversion;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.Import;
using Zeus.Scripts.IR;
using Zeus.Scripts.Library;
using Zeus.Scripts.Modules;
using Zeus.Scripts.Runtime;
using Zeus.Scripts.Sandbox;
using Zeus.Scripts.Structural;
using Zeus.Scripts.Syntax;
using static Zeus.UnitTests.ScriptSamples;

namespace Zeus.UnitTests;

public class ImportTests
{
    [Theory]
    [InlineData(Legit, ScriptFormat.Txt, ScriptLanguage.Gpc)]
    [InlineData(Legit, ScriptFormat.Pasted, ScriptLanguage.Gpc)]
    [InlineData(Lua, ScriptFormat.Txt, ScriptLanguage.Lua)]
    [InlineData(Js, ScriptFormat.Pasted, ScriptLanguage.JavaScript)]
    [InlineData("{\"a\": 1, \"b\": [\"x\"]}", ScriptFormat.Txt, ScriptLanguage.Json)]
    [InlineData("lista de compras\nleite\npão", ScriptFormat.Txt, ScriptLanguage.PlainText)]
    public void Detects_language(string content, ScriptFormat format, ScriptLanguage expected) =>
        Assert.Equal(expected, LanguageDetector.Detect(content, format).Language);

    [Fact]
    public void Content_beats_extension()
    {
        var g = LanguageDetector.Detect(Legit, ScriptFormat.Lua);
        Assert.Equal(ScriptLanguage.Gpc, g.Language);
        Assert.NotEmpty(g.Evidence);
    }

    [Fact]
    public void Imports_file_and_computes_integrity()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "script.gpc");
        File.WriteAllText(path, "\uFEFF" + Legit.Replace("\n", "\r\n"));
        var doc = ScriptImporter.FromFile(path);
        Assert.Equal("script", doc.Name);
        Assert.Equal(ScriptFormat.Gpc, doc.Format);
        Assert.Equal(ScriptLanguage.Gpc, doc.Language);
        Assert.True(doc.Integrity.Ok);
        Assert.DoesNotContain('\r', doc.Content);
        Assert.Equal(64, doc.Integrity.Sha256.Length);
    }

    [Fact]
    public void Rejects_binary_and_unknown_extensions()
    {
        Assert.Throws<ScriptImportException>(() => ScriptImporter.FromBytes("x", [0x4D, 0x5A, 0x00, 0x01], ScriptFormat.Txt));
        var exe = Path.Combine(Directory.CreateTempSubdirectory().FullName, "a.exe");
        File.WriteAllText(exe, "x");
        Assert.Throws<ScriptImportException>(() => ScriptImporter.FromFile(exe));
    }

    [Fact]
    public void Flags_problems_without_failing()
    {
        var latin = Encoding.Latin1.GetBytes("main { set_val(PS4_CROSS, 100); } // ação");
        var doc = ScriptImporter.FromBytes("l", latin, ScriptFormat.Gpc);
        Assert.Contains(doc.Integrity.Problems, p => p.Contains("Latin-1"));
        var empty = ScriptImporter.FromPaste("   ");
        Assert.False(empty.Integrity.Ok);
        var badJson = ScriptImporter.FromBytes("j", Encoding.UTF8.GetBytes("{ nope"), ScriptFormat.Json);
        Assert.Contains(badJson.Integrity.Problems, p => p.Contains("JSON"));
    }
}

public class GpcParserTests
{
    [Fact]
    public void Parses_all_top_level_constructs()
    {
        var p = GpcParser.Parse(Legit, out var diags);
        Assert.DoesNotContain(diags, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(p.Items, n => n is DefineNode { Name: "TOGGLE_BTN" });
        Assert.Contains(p.Items, n => n is VarDeclNode { Name: "hold_time" });
        Assert.Contains(p.Items, n => n is RemapNode { To: not null });
        Assert.Contains(p.Items, n => n is FunctionNode { Kind: FunctionKind.Main });
        Assert.Contains(p.Items, n => n is FunctionNode { Kind: FunctionKind.Combo, Name: "Wave" });
    }

    [Fact]
    public void Ast_has_expected_shape()
    {
        var p = GpcParser.Parse("main { if (a > 1 && !b) x = y * 2 + 1; }", out _);
        var main = Assert.IsType<FunctionNode>(Assert.Single(p.Items));
        var iff = Assert.IsType<IfNode>(Assert.Single(main.Body.Statements));
        var cond = Assert.IsType<BinaryExpr>(iff.Condition);
        Assert.Equal("&&", cond.Op);
        Assert.IsType<UnaryExpr>(cond.Right);
        var assign = Assert.IsType<AssignExpr>(Assert.IsType<ExprStmt>(iff.Then).Expression);
        var sum = Assert.IsType<BinaryExpr>(assign.Value);
        Assert.Equal("+", sum.Op);                     // precedence: (y * 2) + 1
        Assert.Equal("*", Assert.IsType<BinaryExpr>(sum.Left).Op);
        Assert.Contains("if", AstPrinter.Tree(p));
    }

    [Fact]
    public void Functions_arrays_enums_loops_and_data()
    {
        const string src = """
            enum { MODE_A, MODE_B = 5, MODE_C }
            const int8 table[] = { 1, -2, 0x10 };
            int buf[4];
            data(1, 2, 3);
            function add(a, b) { return a + b; }
            main {
                for (i = 0; i < 4; i++) { buf[i] = add(i, MODE_C); }
                while (0) { break; }
                do { } while (0);
            }
            int i;
            """;
        var p = GpcParser.Parse(src, out var d);
        Assert.DoesNotContain(d, x => x.Severity == DiagnosticSeverity.Error);
        var sym = new GpcSymbols(p);
        Assert.Equal(6, sym.ConstInt(new Ident("MODE_C", default)));
        Assert.Equal(new[] { "a", "b" }, sym.Functions["add"].Parameters);
        var table = sym.Globals["table"];
        Assert.True(table.IsConst && table.IsArray);
        Assert.Equal(16, sym.ConstInt(table.ArrayInit![2]));
    }

    [Fact]
    public void Errors_are_reported_and_parsing_continues()
    {
        var p = GpcParser.Parse("main { set_val(PS4_CROSS 100); set_val(PS4_CIRCLE, 100); }\n@@@\ncombo C { wait(10); }", out var d);
        Assert.Contains(d, x => x.Severity == DiagnosticSeverity.Error);
        var main = p.Items.OfType<FunctionNode>().First(f => f.Kind == FunctionKind.Main);
        Assert.Contains(main.Body.Statements, s => s is UnknownNode);
        Assert.Contains(main.Body.Statements, s => s is ExprStmt);    // second statement survived
        Assert.Contains(p.Items, n => n is FunctionNode { Kind: FunctionKind.Combo });
    }

    [Fact]
    public void Formatter_reindents_and_keeps_comments()
    {
        var ugly = "main {\nif (a) { // comentário { \nset_val(PS4_CROSS, 100);\n}\n\n\n\n}";
        var f = CodeFormatter.Format(ugly, ScriptLanguage.Gpc);
        Assert.Equal("main {\n    if (a) { // comentário { \n        set_val(PS4_CROSS, 100);\n    }\n\n}\n".Replace(" \n", "\n"), f.Replace(" \n", "\n"));
        var lua = CodeFormatter.Format("function f()\nif x then\nreturn 1\nelse\nreturn 2\nend\nend", ScriptLanguage.Lua);
        Assert.Equal("function f()\n    if x then\n        return 1\n    else\n        return 2\n    end\nend\n", lua);
    }
}

public class StructuralParserTests
{
    [Fact]
    public void Lua_functions_locals_conditionals_and_requires()
    {
        var r = ScriptAnalyzer.Analyze(Lua, ScriptLanguage.Lua);
        Assert.NotNull(r.Ast);
        Assert.Contains(r.Functions, f => f.Name == "scale" && f.Parameters.SequenceEqual(["v", "k"]));
        Assert.Contains(r.Functions, f => f.Name == "M.apply");
        Assert.Contains("json", r.Dependencies);
        Assert.True(r.Conditionals >= 2);
        Assert.Equal(1, r.Loops);
        Assert.Contains(r.Parameters, p => p.Name == "sensitivity" && p.Ui == UiControlKind.Slider);
        Assert.Contains(r.Parameters, p => p.Name == "enabled" && p.Ui == UiControlKind.Checkbox);
        Assert.Contains(r.Parameters, p => p.Name == "name" && p.Ui == UiControlKind.Input);
        Assert.All(r.Functions, f => Assert.Equal(Compatibility.AnalysisOnly, f.Compatibility));
        Assert.False(r.Convertible);
    }

    [Fact]
    public void Js_functions_defaults_arrows_imports_and_unknowns()
    {
        var r = ScriptAnalyzer.Analyze(Js, ScriptLanguage.JavaScript);
        var dz = Assert.Single(r.Functions, f => f.Name == "applyDeadzone");
        Assert.Equal(new string?[] { null, "deadzone" }, dz.Defaults);
        Assert.Contains(r.Functions, f => f.Name == "curve" && f.Kind == FunctionKind.Arrow);
        Assert.Contains("./math.js", r.Dependencies);
        Assert.Contains(r.Findings, f => f.Subject.Contains("class"));
        Assert.Contains(r.Parameters, p => p.Name == "deadzone");
        Assert.Contains(r.Parameters, p => p.Name == "invertY" && p.Type == ParamValueType.Bool);
    }

    [Fact]
    public void Json_parameters()
    {
        var r = ScriptAnalyzer.Analyze("""{"sens": {"x": 1.2, "y": -40}, "invert": true, "mode": ["a","b"], "label": "z"}""", ScriptLanguage.Json);
        Assert.Contains(r.Parameters, p => p.Name == "sens.x" && p.Step == 0.01);
        Assert.Contains(r.Parameters, p => p.Name == "sens.y" && p.Min < 0);
        Assert.Contains(r.Parameters, p => p.Name == "invert" && p.Ui == UiControlKind.Checkbox);
        Assert.Contains(r.Parameters, p => p.Name == "mode" && p.Options.SequenceEqual(["a", "b"]));
        Assert.Contains(r.Parameters, p => p.Name == "label" && p.Ui == UiControlKind.Input);
    }
}

public class GpcAnalysisTests
{
    [Fact]
    public void Detects_functions_symbols_events_and_categories()
    {
        var r = ScriptAnalyzer.AnalyzeGpc(Legit);
        Assert.False(r.IsBlocked);
        var main = Assert.Single(r.Functions, f => f.Kind == FunctionKind.Main);
        Assert.Equal(FunctionCategory.Event, main.Category);
        Assert.Contains("combo Wave", main.Dependencies);
        Assert.Equal(Compatibility.Full, main.Compatibility);
        var wave = Assert.Single(r.Functions, f => f.Name == "Wave");
        Assert.Equal(FunctionCategory.Controller, wave.Category);
        Assert.Contains("2 espera", wave.Description);
        Assert.Contains(r.Symbols, s => s.Name == "TOGGLE_BTN" && s.Kind == SymbolKind.Define);
        Assert.Contains(r.Events, e => e.Kind == "event_press" && e.Detail.Contains("Back"));
        Assert.Contains(r.Events, e => e.Kind == "combo" && e.Detail == "Wave");
        Assert.True(r.Conditionals >= 3);
        Assert.True(r.Convertible);
    }

    [Fact]
    public void Reports_unknown_and_hardware_commands()
    {
        var r = ScriptAnalyzer.AnalyzeGpc(HardwareAndUnknown);
        Assert.Contains(r.Findings, f => f.Kind == FindingKind.UnknownCommand && f.Subject == "foo_bar");
        Assert.Contains(r.Findings, f => f.Kind == FindingKind.HardwareSpecific && f.Subject == "set_led");
        Assert.Equal(Compatibility.Partial, r.Functions.Single().Compatibility);
    }

    [Fact]
    public void Extracts_parameters_with_ui_types_and_limits()
    {
        var r = ScriptAnalyzer.AnalyzeGpc(Parameters);
        var mode = Assert.Single(r.Parameters, p => p.Name == "mode");
        Assert.Equal(UiControlKind.Select, mode.Ui);
        Assert.Equal(new[] { "0", "1", "2" }, mode.Options);
        var speed = Assert.Single(r.Parameters, p => p.Name == "speed");
        Assert.Equal((10.0, 90.0, true), (speed.Min!.Value, speed.Max!.Value, speed.LimitsExplicit));
        Assert.Equal(UiControlKind.Checkbox, Assert.Single(r.Parameters, p => p.Name == "enabled").Ui);
        Assert.DoesNotContain(r.Parameters, p => p.Name == "counter"); // runtime state, not configuration

        var legit = ScriptAnalyzer.AnalyzeGpc(Legit);
        Assert.Equal(UiControlKind.Checkbox, legit.Parameters.Single(p => p.Name == "crouch_toggle").Ui);
        var hold = legit.Parameters.Single(p => p.Name == "hold_time");
        Assert.False(hold.LimitsExplicit);
        Assert.DoesNotContain(legit.Parameters, p => p.Name == "TOGGLE_BTN"); // control alias
    }
}

public class CombatPolicyTests
{
    [Theory]
    [InlineData(AntiRecoil, "AIM_MANIPULATION")]
    [InlineData(RapidFire, "AUTO_FIRE")]
    [InlineData(RapidFire, "ACTION_WHILE_FIRING")]
    [InlineData(DropShotViaAliasAndVariable, "ACTION_WHILE_FIRING")]
    public void Blocks_combat_automation(string script, string rule)
    {
        var r = ScriptAnalyzer.AnalyzeGpc(script);
        Assert.True(r.IsBlocked);
        Assert.Contains(r.PolicyViolations, v => v.Rule == rule);
        Assert.False(r.Convertible);
        var conv = GpcConverter.Convert(r, "x");
        Assert.Equal(ConversionStatus.Blocked, conv.Status);
        Assert.Null(conv.Module);
    }

    [Theory]
    [InlineData(Legit)]
    [InlineData(AdsSensitivity)]
    [InlineData("main { set_val(PS4_RX, get_val(PS4_RX) * 90 / 100); set_val(PS4_RY, inv(get_val(PS4_RY))); }")]
    [InlineData("main { set_val(PS4_R2, get_val(PS4_L1)); set_val(PS4_L1, 0); }")]
    public void Allows_remaps_scaling_and_ads_sensitivity(string script) =>
        Assert.Empty(ScriptAnalyzer.AnalyzeGpc(script).PolicyViolations);

    [Fact]
    public void Blocks_via_raw_index_and_function_indirection()
    {
        Assert.Contains(ScriptAnalyzer.AnalyzeGpc("main { set_val(10, get_val(10) + 5); }").PolicyViolations, v => v.Rule == "AIM_MANIPULATION");
        const string indirect = """
            function press() { set_val(PS4_SQUARE, 100); }
            main { if (event_press(PS4_R2)) press(); }
            """;
        Assert.Contains(ScriptAnalyzer.AnalyzeGpc(indirect).PolicyViolations, v => v.Rule == "ACTION_WHILE_FIRING");
    }
}

public class ConversionAndRuntimeTests
{
    private static IrModule ConvertOk(string src)
    {
        var r = ScriptAnalyzer.AnalyzeGpc(src);
        var c = GpcConverter.Convert(r, "t");
        Assert.True(c.Status is ConversionStatus.Complete or ConversionStatus.Partial, string.Join("\n", c.Items.Select(i => i.Message)));
        // round-trip through JSON like the sandbox does
        return IrSerializer.Deserialize(IrSerializer.Serialize(c.Module!));
    }

    private static int[] In(params (Control C, int V)[] values)
    {
        var a = new int[IrInterpreter.ControlCount];
        foreach (var (c, v) in values) a[(int)c] = v;
        return a;
    }

    [Fact]
    public void Legit_script_converts_completely_and_keeps_semantics()
    {
        var r = ScriptAnalyzer.AnalyzeGpc(Legit);
        var c = GpcConverter.Convert(r, "Legit");
        Assert.Equal(ConversionStatus.Complete, c.Status);
        Assert.Contains("remap(A -> B)", c.IrText);
        Assert.Contains("sequence Wave", c.IrText);
        Assert.Contains("gpc:", c.IrText);
        Assert.Equal(new[] { "crouch_toggle", "hold_time", "move_scale" }, c.Module!.Parameters.OrderBy(x => x));

        var vm = new IrInterpreter(IrSerializer.Deserialize(IrSerializer.Serialize(c.Module!)));
        // remap: Cross (A) → Circle (B)
        var o = vm.Tick(10, In((Control.A, 100)));
        Assert.Equal((0, 100), (o[(int)Control.A], o[(int)Control.B]));
        // toggle on press of Share/Back
        vm.Tick(10, In((Control.Back, 100)));
        o = vm.Tick(10, In());
        Assert.Equal(100, o[(int)Control.RS]);
        // move scaled to 80 %
        o = vm.Tick(10, In((Control.LX, -50)));
        Assert.Equal(-40, o[(int)Control.LX]);
        // hold triangle (Y) > 250 ms → combo: Up 100 ms, then Down 100 ms
        for (int i = 0; i < 27; i++) o = vm.Tick(10, In((Control.Y, 100))); // ptime resets on press: 26 × 10 ms = 260 > 250
        Assert.Equal(100, o[(int)Control.Up]);
        Assert.Contains("Wave", vm.RunningCombos);
        for (int i = 0; i < 10; i++) o = vm.Tick(10, In());
        Assert.Equal((0, 100), (o[(int)Control.Up], o[(int)Control.Down]));
        for (int i = 0; i < 10; i++) o = vm.Tick(10, In());
        Assert.Empty(vm.RunningCombos);
        Assert.Equal(0, o[(int)Control.Down]);
    }

    [Fact]
    public void Partial_conversion_omits_and_reports()
    {
        var r = ScriptAnalyzer.AnalyzeGpc(HardwareAndUnknown);
        var c = GpcConverter.Convert(r, "p");
        Assert.Equal(ConversionStatus.Partial, c.Status);
        Assert.Contains(c.Items, i => i.Status == ItemStatus.Omitted && i.Message.Contains("hardware Cronus"));
        Assert.Contains(c.Items, i => i.Status == ItemStatus.Omitted && i.Message.Contains("foo_bar"));
        Assert.Contains(c.Items, i => i.Status == ItemStatus.Converted && i.Converted!.Contains("output[A] = 100"));
    }

    [Fact]
    public void Non_gpc_and_syntax_errors_are_not_converted()
    {
        Assert.Equal(ConversionStatus.Failed, GpcConverter.Convert(ScriptAnalyzer.Analyze(Lua, ScriptLanguage.Lua), "l").Status);
        Assert.Equal(ConversionStatus.Failed, GpcConverter.Convert(ScriptAnalyzer.AnalyzeGpc("main { set_val( }"), "e").Status);
    }

    [Fact]
    public void Functions_loops_arrays_and_ads_sensitivity_execute()
    {
        var m = ConvertOk("""
            int ads_sens = 50;
            int vals[3] = { 10, 20, 30 };
            int total;
            function sum3() { int s = 0; for (i = 0; i < 3; i++) { s += vals[i]; } return s; }
            int i;
            main {
                total = sum3();
                if (get_val(PS4_L2)) sensitivity(PS4_RX, NOT_USE, ads_sens);
            }
            """);
        var vm = new IrInterpreter(m, new Dictionary<string, int> { ["ads_sens"] = 50 });
        var o = vm.Tick(10, In((Control.LT, 100), (Control.RX, 80)));
        Assert.Equal(60, vm.GetVariable("total"));
        Assert.Equal(40, o[(int)Control.RX]);
    }

    [Fact]
    public void Runtime_limits_are_enforced()
    {
        var loop = new IrInterpreter(ConvertOk("main { while (1) { } }"), limits: new InterpreterLimits { MaxStepsPerTick = 1000 });
        Assert.Equal("BUDGET", Assert.Throws<ScriptRuntimeException>(() => loop.Tick(10, In())).Code);

        var div = new IrInterpreter(ConvertOk("int z; int r; main { r = 10 / z; }"));
        Assert.Equal("DIV0", Assert.Throws<ScriptRuntimeException>(() => div.Tick(10, In())).Code);

        var m = ConvertOk("int big[10]; main { }");
        Assert.Equal("MEMORY", Assert.Throws<ScriptRuntimeException>(() => new IrInterpreter(m, limits: new InterpreterLimits { MaxArrayLength = 5 })).Code);
        Assert.Equal("PARAM", Assert.Throws<ScriptRuntimeException>(() => new IrInterpreter(m, new Dictionary<string, int> { ["nope"] = 1 })).Code);
    }

    [Fact]
    public void Recursion_and_nested_waits_are_omitted()
    {
        var r = ScriptAnalyzer.AnalyzeGpc("""
            function f(n) { return f(n - 1); }
            combo C { if (1) { wait(10); } }
            main { set_val(PS4_CROSS, 100); }
            """);
        var c = GpcConverter.Convert(r, "x");
        Assert.Equal(ConversionStatus.Partial, c.Status);
        Assert.Empty(c.Module!.Functions);
        Assert.Empty(c.Module.Combos);
    }

    [Fact]
    public void Sandbox_timeline_parses()
    {
        var frames = SandboxTimeline.Parse("dt 20\n40ms A=100 lx=-5\n# c\n20ms");
        Assert.Equal(3, frames.Count);
        Assert.Equal(-5, frames[0].Inputs["LX"]);
        Assert.Empty(frames[2].Inputs);
        Assert.Throws<FormatException>(() => SandboxTimeline.Parse("10ms FOO=1"));
        Assert.Throws<FormatException>(() => SandboxTimeline.Parse("A=100"));
        Assert.NotEmpty(SandboxTimeline.Parse(SandboxTimeline.Example));
    }

    [Fact]
    public void Executor_reports_outputs_and_errors()
    {
        var ok = SandboxExecutor.Execute(new SandboxRequest { Module = ConvertOk(Legit), Frames = SandboxTimeline.Parse("10ms A=100") });
        Assert.True(ok.Ok);
        Assert.Equal(100, ok.Outputs[0]["B"]);
        var bad = SandboxExecutor.Execute(new SandboxRequest { Module = ConvertOk("main { while (1) {} }"), Frames = SandboxTimeline.Parse("10ms"), MaxStepsPerTick = 100 });
        Assert.False(bad.Ok);
        Assert.Equal("BUDGET", bad.ErrorCode);
        Assert.Equal(0, bad.FailedAtTick);
    }
}

public class ModuleAndLibraryTests
{
    private static AppPaths Paths()
    {
        var p = new AppPaths(Path.Combine(Path.GetTempPath(), "zeus-ss-" + Guid.NewGuid()));
        p.EnsureCreated();
        return p;
    }

    [Fact]
    public void Generates_versioned_modules_and_refuses_blocked_or_unconfirmed_partial()
    {
        var r = ScriptAnalyzer.AnalyzeGpc(Legit);
        var c = GpcConverter.Convert(r, "Legit");
        var m1 = ModuleGenerator.Generate(c, r, new ModuleRequest("Meu Módulo Ação"), "hash");
        Assert.Equal("user.meu-modulo-acao", m1.Id);
        Assert.Equal("1.0.0", m1.Version);
        Assert.Contains("zeus.controller", m1.Dependencies);
        Assert.Contains("sequence:Wave", m1.Dependencies);
        Assert.Equal(1, m1.Settings["hold_time"] / 250);
        Assert.Single(m1.History);

        var m2 = ModuleGenerator.Generate(c, r, new ModuleRequest("Meu Módulo Ação", "nova descrição"), "hash", m1);
        Assert.Equal("1.0.1", m2.Version);
        var r3 = ScriptAnalyzer.AnalyzeGpc(Legit.Replace("* move_scale / 100", "* move_scale / 50"));
        var m3 = ModuleGenerator.Generate(GpcConverter.Convert(r3, "x"), r3, new ModuleRequest("Meu Módulo Ação"), "h3", m2);
        Assert.Equal("1.1.0", m3.Version);
        Assert.Equal(3, m3.History.Count);

        var blocked = ScriptAnalyzer.AnalyzeGpc(AntiRecoil);
        Assert.Throws<ModuleGenerationException>(() => ModuleGenerator.Generate(GpcConverter.Convert(blocked, "b"), blocked, new ModuleRequest("b"), "h"));

        var partial = ScriptAnalyzer.AnalyzeGpc(HardwareAndUnknown);
        var pc = GpcConverter.Convert(partial, "p");
        Assert.Throws<ModuleGenerationException>(() => ModuleGenerator.Generate(pc, partial, new ModuleRequest("p"), "h"));
        var pm = ModuleGenerator.Generate(pc, partial, new ModuleRequest("p", AllowPartial: true), "h");
        Assert.Equal("Partial", pm.Compatibility.Status);
        Assert.Equal(2, pm.Compatibility.OmittedItems.Count);
    }

    [Fact]
    public void Library_versions_drafts_search_favorites()
    {
        var lib = new ScriptLibrary(Paths());
        var e = lib.Add(ScriptImporter.FromPaste(Legit, "Remaps"));
        Assert.Same(e.Id, lib.Add(ScriptImporter.FromPaste(Legit, "Outro nome")).Id); // dedupe by content
        Assert.Equal(1, lib.SaveVersion(e.Id, Legit));                                  // unchanged → same version
        Assert.Equal(2, lib.SaveVersion(e.Id, Legit + "\n// v2"));
        Assert.Equal(Legit, lib.ReadVersion(e.Id, 1));
        lib.SaveDraft(e.Id, "rascunho");
        Assert.Equal("rascunho", lib.ReadDraft(e.Id));
        lib.SaveVersion(e.Id, "v3");
        Assert.Null(lib.ReadDraft(e.Id));                                               // saving clears the draft

        var other = lib.Add(ScriptImporter.FromPaste(Lua, "Config Lua"));
        lib.Update(other.Id, x => { x.Favorite = true; x.Tags.Add("sensibilidade"); });
        Assert.Equal(other.Id, lib.Search(new LibraryQuery(FavoritesOnly: true)).Single().Id);
        Assert.Equal(other.Id, lib.Search(new LibraryQuery("sensib")).Single().Id);
        Assert.Equal(e.Id, lib.Search(new LibraryQuery(Language: ScriptLanguage.Gpc)).Single().Id);
        Assert.Equal(other.Id, lib.Search(new LibraryQuery())[0].Id);                   // favorites first
        Assert.Contains(lib.Get(e.Id)!.History, h => h.Action == "Reimportado");
    }

    [Fact]
    public void Library_persists_exports_imports_and_deletes_with_backup()
    {
        var paths = Paths();
        var lib = new ScriptLibrary(paths);
        var e = lib.Add(ScriptImporter.FromPaste(Legit, "Remaps"));
        var r = ScriptAnalyzer.AnalyzeGpc(Legit);
        lib.SaveModule(e.Id, ModuleGenerator.Generate(GpcConverter.Convert(r, "m"), r, new ModuleRequest("m"), "h"));

        var reloaded = new ScriptLibrary(paths);
        Assert.Equal(LibraryItemKind.Module, reloaded.Get(e.Id)!.Kind);
        Assert.Equal("user.m", reloaded.ReadModule(e.Id)!.Id);

        var bundle = Path.Combine(paths.Root, "export.json");
        lib.Export(e.Id, bundle);
        var copy = lib.ImportBundle(bundle);
        Assert.NotEqual(e.Id, copy.Id);
        Assert.Equal(Legit, lib.ReadVersion(copy.Id));
        Assert.NotNull(lib.ReadModule(copy.Id));

        File.WriteAllText(bundle, File.ReadAllText(bundle).Replace("crouch_toggle = !crouch_toggle", "crouch_toggle = 1"));
        Assert.Throws<InvalidDataException>(() => lib.ImportBundle(bundle)); // tampered content

        lib.Delete(e.Id);
        Assert.Null(lib.Get(e.Id));
        Assert.Single(Directory.GetDirectories(Path.Combine(paths.Backups, "scripts")));
    }
}
