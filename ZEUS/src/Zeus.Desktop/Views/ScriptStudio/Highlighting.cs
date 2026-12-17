using System.IO;
using System.Security;
using System.Text;
using System.Xml;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using Zeus.Scripts.Gpc;
using Zeus.Scripts.Import;

namespace Zeus.Desktop.Views.ScriptStudio;

/// <summary>Syntax highlighting for the editor. GPC keywords, built-ins and controls come from the same catalog the parser uses.</summary>
internal static class Highlighting
{
    private static readonly Dictionary<ScriptLanguage, IHighlightingDefinition?> Cache = new();

    public static IHighlightingDefinition? For(ScriptLanguage language)
    {
        if (Cache.TryGetValue(language, out var d)) return d;
        try { d = Create(language); }
        catch (Exception ex) when (ex is XmlException or HighlightingDefinitionInvalidException or InvalidOperationException)
        {
            App.Runtime.Logger.For("Scripts").Error($"Realce de sintaxe para {language} indisponível.", ex);
            d = null; // editor still works, without colours
        }
        Cache[language] = d;
        return d;
    }

    private static IHighlightingDefinition? Create(ScriptLanguage language) => language switch
        {
            ScriptLanguage.Gpc => Build("GPC", cStyle: true,
                ("Keyword", "#C792EA", GpcParser.Keywords),
                ("Builtin", "#82AAFF", GpcCatalog.Builtins.Keys),
                ("Control", "#4FC1FF", GpcCatalog.ControlIdentifiers),
                ("Constant", "#F78C6C", GpcCatalog.Constants.Keys)),
            ScriptLanguage.Lua => Build("Lua", cStyle: false,
                ("Keyword", "#C792EA", ["and", "break", "do", "else", "elseif", "end", "false", "for", "function", "goto", "if", "in",
                                        "local", "nil", "not", "or", "repeat", "return", "then", "true", "until", "while"]),
                ("Builtin", "#82AAFF", ["require", "print", "pairs", "ipairs", "type", "tostring", "tonumber", "math", "string", "table"])),
            ScriptLanguage.JavaScript => HighlightingManager.Instance.GetDefinition("JavaScript"),
            ScriptLanguage.Json => HighlightingManager.Instance.GetDefinition("Json") ?? HighlightingManager.Instance.GetDefinition("JavaScript"),
            _ => null,
        };

    private static IHighlightingDefinition Build(string name, bool cStyle, params (string Color, string Hex, IEnumerable<string> Words)[] groups)
    {
        var x = new StringBuilder();
        x.Append($"""<SyntaxDefinition name="{name}" xmlns="http://icsharpcode.net/sharpdevelop/syntaxdefinition/2008">""");
        x.Append("""<Color name="Comment" foreground="#6A9955"/><Color name="String" foreground="#CE9178"/><Color name="Number" foreground="#B5CEA8"/>""");
        foreach (var g in groups) x.Append($"""<Color name="{g.Color}" foreground="{g.Hex}" fontWeight="{(g.Color == "Keyword" ? "bold" : "normal")}"/>""");
        x.Append("<RuleSet>");
        if (cStyle)
        {
            x.Append("""<Span color="Comment"><Begin>//</Begin></Span>""");
            x.Append("""<Span color="Comment" multiline="true"><Begin>/\*</Begin><End>\*/</End></Span>""");
        }
        else
        {
            x.Append("""<Span color="Comment" multiline="true"><Begin>--\[\[</Begin><End>\]\]</End></Span>""");
            x.Append("""<Span color="Comment"><Begin>--</Begin></Span>""");
        }
        x.Append("""<Span color="String"><Begin>"</Begin><End>"</End><RuleSet><Span begin="\\" end="."/></RuleSet></Span>""");
        x.Append("""<Span color="String"><Begin>'</Begin><End>'</End><RuleSet><Span begin="\\" end="."/></RuleSet></Span>""");
        foreach (var g in groups)
        {
            x.Append($"""<Keywords color="{g.Color}">""");
            foreach (var w in g.Words.Distinct()) x.Append("<Word>").Append(SecurityElement.Escape(w)).Append("</Word>");
            x.Append("</Keywords>");
        }
        x.Append("""<Rule color="Number">\b0[xX][0-9a-fA-F]+|\b\d+(\.\d+)?</Rule>""");
        x.Append("</RuleSet></SyntaxDefinition>");
        using var reader = XmlReader.Create(new StringReader(x.ToString()));
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }
}
