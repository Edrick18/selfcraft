using Selfcraft.Core.Client;

namespace Selfcraft.Tests;

/// <summary>Makros (Strg+M) und die eigenen Befehle mit Punkt.</summary>
public static class MacroTests
{
    private static Macro Of(string name, KeyBind? key, string commands) => new() { Name = name, Key = key?.Write() ?? "", Commands = commands };

    [Test]
    public static void MacrosSurviveTheFile()
    {
        var macros = new List<Macro> { Of("Heim", KeyBind.Key('P', BindMods.Ctrl), "/zeit\n\n  .hilfe  \nHallo"), Of("Ohne Taste", null, "") };
        var read = Macros.Read(Macros.Write(macros));
        Assert.Equal(2, read.Count, "beide Makros");
        Assert.Equal("Heim", read[0].Name, "der Name");
        Assert.Equal((KeyBind?)KeyBind.Key('P', BindMods.Ctrl), read[0].Bind, "die Taste");
        Assert.Equal("/zeit|.hilfe|Hallo", string.Join("|", read[0].Lines), "leere Zeilen und Ränder fallen weg");
        Assert.True(read[1].Bind is null && !read[1].Lines.Any(), "ohne Taste, ohne Befehl");
        foreach (string broken in new[] { "", "   ", "{", "[1,2", "null", "7" }) Assert.Equal(0, Macros.Read(broken).Count, $"„{broken}“");
        Assert.Equal(0, Macros.Read("[null]").Count, "leere Plätze fallen weg");
        var many = Enumerable.Range(0, Macros.Most + 10).Select(i => Of($"m{i}", null, string.Join('\n', Enumerable.Repeat("x", Macros.MaxLines + 5)))).ToList();
        Assert.Equal(Macros.Most, Macros.Read(Macros.Write(many)).Count, "nicht beliebig viele");
        Assert.Equal(Macros.MaxLines, many[0].Lines.Count(), "und nicht beliebig lang");
    }

    [Test]
    public static void AMacroAnswersToExactlyItsKey()
    {
        var macros = new List<Macro> { Of("a", KeyBind.Key('P'), "1"), Of("b", KeyBind.Key('P', BindMods.Ctrl), "2"), Of("c", KeyBind.Button(KeyCodes.MouseBack), "3"), Of("d", KeyBind.Key(KeyCodes.Enter), "4") };
        Assert.Equal("a", Macros.OnKey(macros, false, 'P', BindMods.None)?.Name, "die Taste allein");
        Assert.Equal("b", Macros.OnKey(macros, false, 'P', BindMods.Ctrl)?.Name, "mit Strg");
        Assert.True(Macros.OnKey(macros, false, 'P', BindMods.Shift) is null, "mit Umschalt ist es eine andere Taste");
        Assert.Equal("c", Macros.OnKey(macros, true, KeyCodes.MouseBack, BindMods.None)?.Name, "eine Maustaste");
        Assert.True(Macros.OnKey(macros, false, KeyCodes.MouseBack, BindMods.None) is null, "Taste ist nicht Maustaste");
        Assert.Equal("d", Macros.OnKey(macros, false, KeyCodes.KpEnter, BindMods.None)?.Name, "die Eingabetaste am Ziffernblock zählt mit");
        Assert.Equal("b", Macros.Find(macros, " B ")?.Name, "beim Namen, groß oder klein");
        Assert.True(Macros.Find(macros, "e") is null, "kein solcher Name");
    }

    [Test]
    public static void DotCommandsStayOnThisMachine()
    {
        Assert.Equal(("hilfe", ""), ClientCommands.Parse(".hilfe")!.Value, "ohne Zusatz");
        Assert.Equal(("makro", "Mein Heim"), ClientCommands.Parse("  .Makro   Mein Heim  ")!.Value, "mit Zusatz");
        foreach (string text in new[] { "", ".", "...", ". nur ein Punkt", ".5 Liter", "/zeit", "Hallo.", ".:" }) Assert.True(ClientCommands.Parse(text) is null, $"„{text}“ ist gewöhnlicher Text");
    }
}
