using Zeus.Scripts.Gpc;
using Zeus.Scripts.IR;

namespace Zeus.Scripts.Runtime;

public sealed class InterpreterLimits
{
    public int MaxStepsPerTick { get; init; } = 100_000;
    public int MaxCallDepth { get; init; } = 32;
    public int MaxVariables { get; init; } = 4096;
    public int MaxArrayLength { get; init; } = 65_536;
    public int MaxRunningCombos { get; init; } = 64;
}

public sealed class ScriptRuntimeException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>
/// Executes ZEUS IR with GPC-compatible semantics, one controller "tick" at a time:
/// <list type="number">
/// <item>output := input; press timers updated.</item>
/// <item>main runs (set_val writes the output being built; get_val reads it; get_ival reads the input).</item>
/// <item>running combos advance: statements up to the next wait; values set in a step are held during its wait.</item>
/// <item>timed blocks, remaps/swaps/unmaps are applied; values are clamped.</item>
/// </list>
/// Every tick has a step budget; arrays, variables, call depth and running combos are bounded.
/// The interpreter has no access to anything outside its own state.
/// </summary>
public sealed class IrInterpreter
{
    public const int ControlCount = 32;

    private sealed class ComboRun(IrFunction combo)
    {
        public readonly IrFunction Combo = combo;
        public List<IrStmt> Body = combo.Body;
        public int Pc;
        public int Remaining;
        public readonly Dictionary<int, int> Held = new();
        public readonly Stack<(List<IrStmt> Body, int Pc)> Calls = new();
    }

    private enum Flow { Normal, Break, Continue, Return }

    private readonly IrModule _m;
    private readonly InterpreterLimits _lim;
    private readonly Dictionary<string, int[]> _vars = new(StringComparer.Ordinal);
    private readonly HashSet<string> _consts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IrFunction> _functions;
    private readonly Dictionary<string, IrFunction> _combos;
    private readonly List<ComboRun> _running = new();
    private readonly int[] _input = new int[ControlCount], _prev = new int[ControlCount], _out = new int[ControlCount], _ptime = new int[ControlCount];
    private readonly int[] _blockedUntil = new int[ControlCount];
    private readonly List<(int From, int? To)> _tickRemaps = new();
    private readonly List<(int From, int? To)> _staticRemaps = new();
    private ComboRun? _currentCombo;
    private int _steps, _depth, _dt, _clock;
    private int _returnValue;

    public long Ticks { get; private set; }
    public IReadOnlyList<string> RunningCombos => _running.Select(r => r.Combo.Name).ToList();

    public IrInterpreter(IrModule module, IReadOnlyDictionary<string, int>? parameters = null, InterpreterLimits? limits = null)
    {
        _m = module;
        _lim = limits ?? new InterpreterLimits();
        if (module.Format != IrModule.FormatVersion) throw new ScriptRuntimeException("FORMAT", $"Versão de IR não suportada: {module.Format}.");
        if (module.Variables.Count > _lim.MaxVariables) throw new ScriptRuntimeException("MEMORY", "Variáveis demais.");
        long total = 0;
        foreach (var v in module.Variables)
        {
            if (v.Length < 1 || v.Length > _lim.MaxArrayLength) throw new ScriptRuntimeException("MEMORY", $"Array '{v.Name}' excede o limite ({v.Length}).");
            total += v.Length;
            if (total > (long)_lim.MaxArrayLength * 4) throw new ScriptRuntimeException("MEMORY", "Memória total de variáveis excedida.");
            var arr = new int[v.Length];
            for (int i = 0; i < Math.Min(arr.Length, v.Initial.Count); i++) arr[i] = v.Initial[i];
            _vars[v.Name] = arr;
            if (v.IsConst) _consts.Add(v.Name);
        }
        if (parameters is not null)
            foreach (var (k, val) in parameters)
            {
                if (!module.Parameters.Contains(k)) throw new ScriptRuntimeException("PARAM", $"Parâmetro desconhecido '{k}'.");
                _vars[k][0] = val;
            }
        _functions = module.Functions.ToDictionary(f => f.Name, StringComparer.Ordinal);
        _combos = module.Combos.ToDictionary(f => f.Name, StringComparer.Ordinal);

        foreach (var r in module.Remaps)
        {
            switch (r)
            {
                case IrRemap rm: _staticRemaps.Add((Ctl(Eval(rm.From)), Ctl(Eval(rm.To)))); break;
                case IrUnmap um: _staticRemaps.Add((Ctl(Eval(um.Control)), null)); break;
                default: throw new ScriptRuntimeException("STMT", "Somente remap/unmap são permitidos no nível do módulo.");
            }
        }
        _steps = 0;
        foreach (var s in _m.Init) if (Exec(s) == Flow.Return) break;
    }

    public int GetVariable(string name, int index = 0) => _vars[name][index];

    public int[] Tick(int dtMs, ReadOnlySpan<int> input)
    {
        if (dtMs < 0 || dtMs > 60_000) throw new ScriptRuntimeException("TIME", "Intervalo de tick inválido.");
        _dt = dtMs;
        _clock += dtMs;
        _steps = 0;
        Array.Copy(_input, _prev, ControlCount);
        Array.Clear(_input);
        input[..Math.Min(input.Length, ControlCount)].CopyTo(_input);
        for (int c = 0; c < ControlCount; c++)
        {
            bool now = _input[c] != 0, before = _prev[c] != 0;
            _ptime[c] = now != before ? 0 : Math.Min(_ptime[c] + dtMs, int.MaxValue / 2);
        }
        Array.Copy(_input, _out, ControlCount);
        _tickRemaps.Clear();

        _currentCombo = null;
        foreach (var s in _m.Main) if (Exec(s) == Flow.Return) break;

        foreach (var run in _running.ToList()) Advance(run);
        _currentCombo = null;

        for (int c = 0; c < ControlCount; c++) if (_blockedUntil[c] > _clock) _out[c] = 0;

        var final = (int[])_out.Clone();
        var remaps = _staticRemaps.Concat(_tickRemaps).ToList();
        if (remaps.Count > 0)
        {
            var targets = remaps.Where(r => r.To is not null).Select(r => r.To!.Value).ToHashSet();
            foreach (var (from, to) in remaps)
            {
                if (to is { } t) final[t] = _out[from];
                if (!targets.Contains(from)) final[from] = 0;
            }
        }
        for (int c = 0; c < ControlCount; c++) final[c] = Clamp(c, final[c]);
        Ticks++;
        return final;
    }

    private static int Clamp(int control, int v)
    {
        var ctl = (Control)control;
        if (!Enum.IsDefined(ctl) || GpcCatalog.IsStick(ctl)) return Math.Clamp(v, -100, 100);
        return Math.Clamp(v, 0, 100);
    }

    private void Advance(ComboRun run)
    {
        _currentCombo = run;
        if (run.Remaining > 0)
        {
            run.Remaining -= _dt;
            if (run.Remaining > 0)
            {
                // Still inside wait(): the values set before it stay applied.
                foreach (var (c, v) in run.Held) _out[c] = v;
                return;
            }
        }
        run.Held.Clear();
        while (true)
        {
            if (run.Pc >= run.Body.Count)
            {
                if (run.Calls.Count > 0) { (run.Body, run.Pc) = run.Calls.Pop(); continue; }
                _running.Remove(run);
                return;
            }
            var s = run.Body[run.Pc++];
            Step();
            switch (s)
            {
                case IrWait w:
                    run.Remaining += Math.Max(0, Eval(w.Milliseconds));
                    if (run.Remaining > 0) return;
                    run.Held.Clear();
                    continue;
                case IrCallCombo cc:
                    if (run.Calls.Count >= _lim.MaxCallDepth) throw new ScriptRuntimeException("DEPTH", "call() aninhado demais.");
                    run.Calls.Push((run.Body, run.Pc));
                    run.Body = Combo(cc.Combo).Body;
                    run.Pc = 0;
                    continue;
                default:
                    if (Exec(s) == Flow.Return) { run.Pc = run.Body.Count; run.Calls.Clear(); }
                    if (!_running.Contains(run)) return; // stopped itself
                    break;
            }
        }
    }

    private IrFunction Combo(string name) =>
        _combos.TryGetValue(name, out var c) ? c : throw new ScriptRuntimeException("NAME", $"Combo '{name}' não existe.");

    private void Step()
    {
        if (++_steps > _lim.MaxStepsPerTick)
            throw new ScriptRuntimeException("BUDGET", $"Limite de {_lim.MaxStepsPerTick} passos por tick excedido (laço infinito?).");
    }

    private int Ctl(int c) => c is >= 0 and < ControlCount ? c : throw new ScriptRuntimeException("CONTROL", $"Controle inválido: {c}.");

    private Flow Exec(IrStmt s)
    {
        Step();
        switch (s)
        {
            case IrAssign a:
            {
                if (_consts.Contains(a.Name)) throw new ScriptRuntimeException("CONST", $"'{a.Name}' é constante.");
                var arr = Var(a.Name);
                int idx = a.Index is null ? 0 : Eval(a.Index);
                if ((uint)idx >= (uint)arr.Length) throw new ScriptRuntimeException("INDEX", $"Índice {idx} fora de '{a.Name}'.");
                int v = Eval(a.Value);
                arr[idx] = a.Op switch
                {
                    "=" => v, "+=" => unchecked(arr[idx] + v), "-=" => unchecked(arr[idx] - v), "*=" => unchecked(arr[idx] * v),
                    "/=" => Div(arr[idx], v), "%=" => Mod(arr[idx], v), "&=" => arr[idx] & v, "|=" => arr[idx] | v, "^=" => arr[idx] ^ v,
                    "<<=" => arr[idx] << v, ">>=" => arr[idx] >> v,
                    _ => throw new ScriptRuntimeException("OP", $"Operador '{a.Op}' inválido."),
                };
                return Flow.Normal;
            }
            case IrSetOutput o:
            {
                int c = Ctl(Eval(o.Control)), v = Eval(o.Value);
                _out[c] = v;
                if (_currentCombo is not null) _currentCombo.Held[c] = v;
                return Flow.Normal;
            }
            case IrIf i:
                return Block(Eval(i.Condition) != 0 ? i.Then : i.Else);
            case IrLoop l:
            {
                if (l.TestAfter || l.Condition is null || Eval(l.Condition) != 0)
                {
                    do
                    {
                        var f = Block(l.Body);
                        if (f == Flow.Break) break;
                        if (f == Flow.Return) return f;
                        Block(l.Step);
                        Step();
                    } while (l.Condition is null || Eval(l.Condition) != 0);
                }
                return Flow.Normal;
            }
            case IrBreak: return Flow.Break;
            case IrContinue: return Flow.Continue;
            case IrReturn r:
                _returnValue = r.Value is null ? 0 : Eval(r.Value);
                return Flow.Return;
            case IrEval e: Eval(e.Expression); return Flow.Normal;
            case IrComboControl cc:
            {
                var combo = Combo(cc.Combo);
                var existing = _running.FirstOrDefault(r => r.Combo == combo);
                switch (cc.Action)
                {
                    case ComboAction.Run when existing is null:
                        if (_running.Count >= _lim.MaxRunningCombos) throw new ScriptRuntimeException("COMBOS", "Combos simultâneos demais.");
                        _running.Add(new ComboRun(combo));
                        break;
                    case ComboAction.Stop when existing is not null:
                        _running.Remove(existing);
                        break;
                    case ComboAction.Restart:
                        if (existing is not null) _running.Remove(existing);
                        _running.Add(new ComboRun(combo));
                        break;
                }
                return Flow.Normal;
            }
            case IrCallCombo:
            case IrWait:
                throw new ScriptRuntimeException("CONTEXT", "wait/call só podem aparecer no nível principal de um combo.");
            case IrRemap rm:
                _tickRemaps.Add((Ctl(Eval(rm.From)), Ctl(Eval(rm.To))));
                return Flow.Normal;
            case IrUnmap um:
                _tickRemaps.Add((Ctl(Eval(um.Control)), null));
                return Flow.Normal;
            case IrBlock b:
            {
                int c = Ctl(Eval(b.Control));
                _blockedUntil[c] = Math.Max(_blockedUntil[c], _clock + Math.Max(0, Eval(b.Milliseconds)));
                return Flow.Normal;
            }
            case IrSensitivity se:
            {
                int c = Ctl(Eval(se.Control));
                _out[c] = Div(unchecked(_out[c] * Eval(se.Percent)), 100);
                return Flow.Normal;
            }
        }
        throw new ScriptRuntimeException("STMT", $"Instrução desconhecida: {s.GetType().Name}.");
    }

    private Flow Block(List<IrStmt> list)
    {
        foreach (var s in list)
        {
            var f = Exec(s);
            if (f != Flow.Normal) return f;
        }
        return Flow.Normal;
    }

    private int[] Var(string name) =>
        _vars.TryGetValue(name, out var v) ? v : throw new ScriptRuntimeException("NAME", $"Variável desconhecida '{name}'.");

    private static int Div(int a, int b) => b == 0 ? throw new ScriptRuntimeException("DIV0", "Divisão por zero.") : (a == int.MinValue && b == -1 ? a : a / b);
    private static int Mod(int a, int b) => b == 0 ? throw new ScriptRuntimeException("DIV0", "Divisão por zero.") : (b == -1 ? 0 : a % b);

    private int Eval(IrExpr e)
    {
        switch (e)
        {
            case IrConst c: return c.Value;
            case IrVar v: return Var(v.Name)[0];
            case IrIndex ix:
            {
                var arr = Var(ix.Array);
                int i = Eval(ix.Index);
                return (uint)i < (uint)arr.Length ? arr[i] : throw new ScriptRuntimeException("INDEX", $"Índice {i} fora de '{ix.Array}'.");
            }
            case IrGet g:
            {
                int c = Ctl(Eval(g.Control));
                return g.Mode switch { ReadMode.Input => _input[c], ReadMode.Previous => _prev[c], _ => _out[c] };
            }
            case IrEvent ev:
            {
                int c = Ctl(Eval(ev.Control));
                return ev.Press ? (_input[c] != 0 && _prev[c] == 0 ? 1 : 0) : (_input[c] == 0 && _prev[c] != 0 ? 1 : 0);
            }
            case IrPressTime p: return _ptime[Ctl(Eval(p.Control))];
            case IrComboState cs:
            {
                var combo = Combo(cs.Combo);
                bool running = _running.Any(r => r.Combo == combo);
                return (cs.Running ? running : !running) ? 1 : 0;
            }
            case IrUnary u:
            {
                int v = Eval(u.Operand);
                return u.Op switch { "!" => v == 0 ? 1 : 0, "-" => unchecked(-v), "~" => ~v, "+" => v, _ => throw new ScriptRuntimeException("OP", $"Operador '{u.Op}'.") };
            }
            case IrBinary b:
            {
                if (b.Op == "&&") return Eval(b.Left) != 0 && Eval(b.Right) != 0 ? 1 : 0;
                if (b.Op == "||") return Eval(b.Left) != 0 || Eval(b.Right) != 0 ? 1 : 0;
                int l = Eval(b.Left), r = Eval(b.Right);
                return b.Op switch
                {
                    "+" => unchecked(l + r), "-" => unchecked(l - r), "*" => unchecked(l * r), "/" => Div(l, r), "%" => Mod(l, r),
                    "<<" => l << r, ">>" => l >> r, "&" => l & r, "|" => l | r, "^" => l ^ r,
                    "==" => l == r ? 1 : 0, "!=" => l != r ? 1 : 0, "<" => l < r ? 1 : 0, ">" => l > r ? 1 : 0,
                    "<=" => l <= r ? 1 : 0, ">=" => l >= r ? 1 : 0,
                    _ => throw new ScriptRuntimeException("OP", $"Operador '{b.Op}'."),
                };
            }
            case IrConditional ce: return Eval(ce.Condition) != 0 ? Eval(ce.WhenTrue) : Eval(ce.WhenFalse);
            case IrBuiltin bi: return Builtin(bi);
            case IrCall call: return Call(call);
        }
        throw new ScriptRuntimeException("EXPR", $"Expressão desconhecida: {e.GetType().Name}.");
    }

    private int Builtin(IrBuiltin b)
    {
        int A(int i) => i < b.Args.Count ? Eval(b.Args[i]) : throw new ScriptRuntimeException("ARGS", $"{b.Name}: argumentos insuficientes.");
        switch (b.Name)
        {
            case "abs": { int v = A(0); return v == int.MinValue ? int.MaxValue : Math.Abs(v); }
            case "inv": return unchecked(-A(0));
            case "min": return Math.Min(A(0), A(1));
            case "max": return Math.Max(A(0), A(1));
            case "clamp": { int v = A(0), lo = A(1), hi = A(2); return lo > hi ? lo : Math.Clamp(v, lo, hi); }
            case "isqrt": { int v = A(0); return v <= 0 ? 0 : (int)Math.Sqrt(v); }
            case "pow":
            {
                int bas = A(0), ex = A(1);
                if (ex < 0) return 0;
                long r = 1;
                for (int i = 0; i < ex && i < 64; i++) { r *= bas; if (r > int.MaxValue || r < int.MinValue) return unchecked((int)r); }
                return (int)r;
            }
            case "test_bit": return (A(0) >> (A(1) & 31)) & 1;
            case "tick_ms": return _dt;
        }
        throw new ScriptRuntimeException("BUILTIN", $"Função interna desconhecida '{b.Name}'.");
    }

    private int Call(IrCall call)
    {
        if (!_functions.TryGetValue(call.Function, out var f)) throw new ScriptRuntimeException("NAME", $"Função '{call.Function}' não existe.");
        if (++_depth > _lim.MaxCallDepth) throw new ScriptRuntimeException("DEPTH", "Profundidade de chamadas excedida.");
        try
        {
            var args = call.Args.Select(Eval).ToArray();
            for (int i = 0; i < f.Parameters.Count; i++) Var(f.Parameters[i])[0] = i < args.Length ? args[i] : 0;
            _returnValue = 0;
            Block(f.Body);
            return _returnValue;
        }
        finally { _depth--; }
    }
}
