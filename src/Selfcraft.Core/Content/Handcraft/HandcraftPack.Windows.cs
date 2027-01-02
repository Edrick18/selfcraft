using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>Fenster je Epoche im Paket Handcraft: Rezepte, Herkunft und die Seite „Fenster und Zugluft“. Zahlen aus <see cref="EpochWindows"/>.</summary>
public sealed partial class HandcraftPack
{
    // ---------------- Rezepte (53400–53499) ----------------

    private static IEnumerable<Recipe> WindowRecipes(int no)
    {
        const ushort stick = ItemIds.Stick, glass = ItemIds.Glass, lead = ItemIds.LeadIngot, board = Grid.AnyBoard;
        ushort horn = HandIds.HornPane, bullseye = HandIds.BullseyePane, pane = HandIds.InsulatedPane, parchment = WritingIds.Parchment;
        // Scheiben
        yield return new(no, new ItemStack(horn, 2), [ItemIds.HornPlates], ToolKind.Knife);
        yield return new(no + 1, new ItemStack(bullseye, 4), [glass, stick], ToolKind.Tongs) { Shape = "T/#/#" };
        yield return new(no + 2, new ItemStack(pane, 2), [glass, EpochIds.Rubber, glass, ItemIds.StainlessSheet], ToolKind.Hammer) { Shape = "###/T#_" };

        yield return new(no + 3, new ItemStack(EpochWindows.Linen, 2), [stick, stick, stick, ItemIds.Linen, ItemIds.Beeswax, ItemIds.Linen, stick, stick, stick]) { Shape = "###/###/###" };
        yield return new(no + 4, new ItemStack(EpochWindows.Parchment, 2), [stick, ItemIds.Cordage, stick, parchment, ItemIds.Tallow, parchment, stick, ItemIds.Cordage, stick]) { Shape = "###/###/###" };
        yield return new(no + 5, new ItemStack(EpochWindows.Horn, 2), [board, horn, board, board, horn, board, board, horn, board]) { Shape = "###/###/###" };
        for (int w = 0; w < EpochWindows.Woods; w++)
        {
            ushort b = Boards.Of(w);
            yield return new(no + 10 + w, new ItemStack(EpochWindows.Make(WindowKind.Bullseye, w), 2), [b, lead, b, bullseye, lead, bullseye, b, lead, b])
                { Shape = "###/###/###", OneWood = true, Amounts = [1, 1, 1, 4, 1, 4, 1, 1, 1] };
            yield return new(no + 30 + w, new ItemStack(EpochWindows.Make(WindowKind.Box, w), 2), [b, b, glass, ItemIds.BrassSheet, glass, b, b], ToolKind.Hammer)
                { Shape = "#T#/###/#T#", More = [ToolKind.Saw], OneWood = true, Amounts = [2, 2, 2, 1, 2, 2, 2] };
        }
        ushort[] colour = [ItemIds.DyeOf(Dye.White), ItemIds.DyeOf(Dye.Black), board];
        for (int c = 0; c < EpochWindows.Colours; c++)
            yield return new(no + 50 + c, new ItemStack(EpochWindows.Make(WindowKind.Insulated, c), 2), [ItemIds.StainlessSheet, colour[c], ItemIds.StainlessSheet, pane, EpochIds.Rubber, pane], ToolKind.Hammer)
                { Shape = "###/###/_T_" };
        yield return new(no + 55, new ItemStack(EpochWindows.Roof, 2), [lead, glass, lead, board, glass, board], ToolKind.Hammer) { Shape = "###/###/T_T", More = [ToolKind.Saw], Amounts = [1, 2, 1, 1, 2, 1] };
        yield return new(no + 56, new ItemStack(EpochWindows.Flat, 2), [glass, ItemIds.BrassSheet, glass, board, lead, board], ToolKind.Hammer) { Shape = "###/###/T_T", More = [ToolKind.Saw], Amounts = [2, 1, 2, 1, 1, 1] };
    }

    // ---------------- Texte ----------------

    private static string? WindowSource(ushort id)
    {
        if (id == HandIds.HornPane) return "Hornplatten mit dem Messer zu dünnen Scheiben spalten und glattschaben.";
        if (id == HandIds.BullseyePane) return "Glas am Stab zu runden Scheiben schleudern, die Zange hält den Stab. In der Mitte bleibt ein dicker Butzen stehen.";
        if (id == HandIds.InsulatedPane) return "Zwei Scheiben mit Abstandhalter aus Blech und Dichtung aus Gummi. Für Isolierglasfenster.";
        if (!EpochWindows.Is(id)) return null;
        string heat = EpochWindows.HeatWord(EpochWindows.Heat(id));
        string holds = EpochWindows.Leak(id) > 1 ? $"Hält die Wärme {heat}, durch die Ritzen zieht es." : EpochWindows.Leak(id) > 0 ? $"Hält die Wärme {heat} und ist fast dicht." : $"Hält die Wärme {heat} und ist dicht.";
        return holds + EpochWindows.KindOf(id) switch
        {
            WindowKind.Linen => " Gewachstes Leinen lässt gelbliches Licht herein, aber keinen Blick hinaus. Rechtsklick klappt es auf.",
            WindowKind.Parchment => " Das Pergament ist mit Schnur in den Rahmen genäht und lässt warmes, gedämpftes Licht herein. Rechtsklick klappt es auf.",
            WindowKind.Horn => " Überlappende Hornplatten geben bernsteinfarbenes Licht und halten den Regen ab. Rechtsklick klappt es auf.",
            WindowKind.Bullseye => " Vier runde Scheiben je Block in Blei gefasst, mit leicht grünem Licht. Es lässt sich nicht öffnen.",
            WindowKind.Box => " Zwei Fenster hintereinander, dazwischen steht Luft. Rechtsklick öffnet alle vier Flügel nach innen.",
            WindowKind.Insulated => " Rechtsklick kippt das Fenster, noch einmal öffnet es ganz, dann schließt es wieder.",
            WindowKind.Roof => " Passt in schräge Dächer und steigt an wie das Dach daneben. Rechtsklick schwingt es auf.",
            _ => " Liegt im Flachdach, zu kann man darübergehen. Rechtsklick hebt es an.",
        };
    }

    private static LexiconPage WindowPage()
    {
        string Row(ushort id, string name, string how) => $"{name}|{EpochWindows.HeatWord(EpochWindows.Heat(id))}|{EpochWindows.LeakWord(EpochWindows.Leak(id))}|{Loss(EpochWindows.Heat(id) + EpochWindows.Leak(id))}|{how}";
        static string Loss(double weight) => $"{weight / Thermal.Wall:0.0}-mal";
        ushort[] show = [EpochWindows.Linen, EpochWindows.Parchment, EpochWindows.Horn, EpochWindows.Bullseye, EpochWindows.Box, EpochWindows.Insulated, EpochWindows.Roof, EpochWindows.Flat];
        return new LexiconPage("guide:fenster", Lexicon.Craft, "Fenster und Zugluft",
            LexiconPart.Text("Jedes Fenster verliert Wärme durch die Scheibe, undichte dazu durch ihre Ritzen. Die Tabelle zeigt, wie viel, verglichen mit einer einfachen Wand gleicher Größe bei mittlerem Wind."),
            LexiconPart.Table([
                "Fenster|hält Wärme|Ritzen|Verlust|Licht",
                Row(EpochWindows.Linen, "Leinenfenster", "gedämpft, gelblich"),
                Row(EpochWindows.Parchment, "Pergamentfenster", "gedämpft, warm"),
                Row(EpochWindows.Horn, "Hornfenster", "etwas gedämpft, bernsteinfarben"),
                Row(EpochWindows.Bullseye, "Butzenfenster", "hell, leicht grün"),
                Row(Glazing.Pane, "Einfaches Glas, Bleiglas", "ganz hell"),
                Row(EpochWindows.Roof, "Dachfenster, Oberlicht", "ganz hell"),
                Row(EpochWindows.Box, "Kastenfenster", "ganz hell"),
                Row(EpochWindows.Insulated, "Isolierglasfenster", "ganz hell"),
                $"Loch mit geschlossenem Laden|schlecht|zieht|{Loss(EpochWindows.ShutterHeat + EpochWindows.ShutterLeak)}|dunkel",
                $"Gekipptes Fenster|–|offen|{Loss(EpochWindows.TiltedWeight)}|",
                $"Offenes Fenster|–|offen|{Loss(Thermal.OpenWindow)}|"]),
            LexiconPart.List(
                "Durch ein Loch ohne Scheibe und ohne Laden geht die Luft frei: Dann ist es drinnen wie draußen.",
                "Durch Ritzen zieht es mit dem Wind. Bei Sturm kühlt ein Raum mit Leinenfenstern viel schneller aus als bei Windstille.",
                "Ein geschlossener Fensterladen, ein zugezogener Vorhang und eine geschlossene Jalousie helfen auch vor der Scheibe.",
                "Zwei Fenster hintereinander halten besser als eines. Bei Zug zählt das dichtere.",
                "Offen lüftet jedes Fenster: Der Rauch zieht hinaus, die Wärme auch. Durch undichte zieht immer etwas Rauch ab.",
                "Nebeneinander und übereinander gesetzt werden gleiche Fenster zu einem großen, ohne Rahmen dazwischen. Kastenfenster und Isolierglasfenster öffnen übereinander als ein Flügel.",
                "Schau ein Fenster an, dann steht da, wie gut es hält. Die Info-Tafel nennt drinnen, was am meisten Wärme kostet."),
            LexiconPart.Show(show),
            LexiconPart.Recipes([.. show, HandIds.HornPane, HandIds.BullseyePane, HandIds.InsulatedPane]),
            LexiconPart.See("guide:raumwaerme", "guide:glas", "guide:rauch"))
        { About = [.. EpochWindows.Items, HandIds.HornPane, HandIds.BullseyePane, HandIds.InsulatedPane] };
    }
}
