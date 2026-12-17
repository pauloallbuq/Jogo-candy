using Zeus.Scripts.Editing;
using Zeus.Scripts.Gpc;

namespace Zeus.UnitTests;

public class EditorServicesTests
{
    private const string Text = "int speed = 10;\nset_val(PS4_UP, speed);\nSpeed = speedy;";

    [Fact]
    public void Finds_with_case_and_whole_word_options()
    {
        Assert.Equal(4, TextSearch.FindAll(Text, "speed", new()).Count);
        Assert.Equal(3, TextSearch.FindAll(Text, "speed", new(MatchCase: true)).Count);
        Assert.Equal(3, TextSearch.FindAll(Text, "speed", new(WholeWord: true)).Count);
        Assert.Equal(2, TextSearch.FindAll(Text, "speed", new(MatchCase: true, WholeWord: true)).Count);
    }

    [Fact]
    public void Find_next_and_previous_wrap_around()
    {
        var o = new SearchOptions(MatchCase: true, WholeWord: true);
        var first = TextSearch.FindNext(Text, "speed", o, 0)!.Value;
        Assert.Equal(4, first.Offset);
        var second = TextSearch.FindNext(Text, "speed", o, first.Offset + 1)!.Value;
        Assert.Equal(Text.IndexOf("speed);", StringComparison.Ordinal), second.Offset);
        Assert.Equal(first, TextSearch.FindNext(Text, "speed", o, second.Offset + 1));             // wraps forward
        Assert.Equal(second, TextSearch.FindNext(Text, "speed", o, 0, backwards: true));           // wraps backward
        Assert.Null(TextSearch.FindNext(Text, "nothing", o, 0));
    }

    [Fact]
    public void Replace_all_plain_and_regex()
    {
        var (t1, n1) = TextSearch.ReplaceAll(Text, "speed", "rate", new(MatchCase: true, WholeWord: true));
        Assert.Equal(2, n1);
        Assert.Contains("int rate = 10;", t1);
        Assert.Contains("speedy", t1);

        var (t2, n2) = TextSearch.ReplaceAll("a1 b22 c333", @"([a-z])(\d+)", "$2$1", new(Regex: true));
        Assert.Equal(3, n2);
        Assert.Equal("1a 22b 333c", t2);
        var m = TextSearch.FindNext("x9", @"([a-z])(\d)", new(Regex: true), 0)!.Value;
        Assert.Equal("9x", TextSearch.ReplacementFor("x9", m, @"([a-z])(\d)", "$2$1", new(Regex: true)));
    }

    [Fact]
    public void Invalid_regex_is_reported()
    {
        Assert.ThrowsAny<ArgumentException>(() => TextSearch.FindAll(Text, "(", new(Regex: true)));
        Assert.ThrowsAny<ArgumentException>(() => TextSearch.FindAll(Text, "", new()));
    }

    [Fact]
    public void Completion_offers_builtins_controls_and_document_identifiers()
    {
        const string doc = "int my_speed = 1;\nmain { set_v";
        Assert.Equal("set_v", Completion.WordBefore(doc, doc.Length));
        var c = Completion.Candidates("set_v", GpcCatalog.CompletionWords, doc);
        Assert.Contains("set_val", c);
        Assert.Contains("PS4_CROSS", Completion.Candidates("PS4_CR", GpcCatalog.CompletionWords, doc));
        Assert.Contains("my_speed", Completion.Candidates("my_", GpcCatalog.CompletionWords, doc));
        Assert.Empty(Completion.Candidates("", GpcCatalog.CompletionWords, doc));
    }
}
