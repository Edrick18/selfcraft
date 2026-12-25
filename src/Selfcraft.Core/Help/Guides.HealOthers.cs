using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    /// <summary>
    /// Abschnitte im Artikel „Heilmittel und Verarzten“ darüber, wie man andere Spieler verarztet (Teil „Andere verarzten“): welche Heilmittel dafür taugen
    /// (<see cref="HealingOthers.CanTreat(ItemDef)"/>, die Namen kommen aus den Gegenständen), wie man zielt, was dabei wem gehört und was nur bei einem selbst
    /// wirkt. Gibt es keine solchen Heilmittel, bleibt es leer.
    /// </summary>
    private static IEnumerable<LexiconPart> HealOthersParts(IReadOnlyList<ItemDef> heals)
    {
        var others = heals.Where(HealingOthers.CanTreat).ToList();
        if (others.Count == 0) return [];
        var onlyYou = heals.Except(others).ToList();
        string Names(IEnumerable<ItemDef> list) => string.Join(", ", list.Select(d => d.Name));

        var rules = new List<string>
        {
            $"Nimm das Heilmittel in die Hand, ziele mit dem Fadenkreuz auf den Mitspieler (höchstens {HealingOthers.Reach:0.#} Blöcke weit, ohne Wand oder Tier davor) und halte die rechte Maustaste, so lange wie bei dir selbst (Spalte „Dauer“). Dann wirkt es bei ihm, nicht bei dir: erst die Sofortheilung, dann die Heilung über Zeit.",
            "Der Mitspieler muss verletzt sein. Bei vollem Leben bleibt das Heilmittel bei dir, und es geschieht nichts. Läufst du weg, verlierst du ihn aus dem Fadenkreuz oder lässt du die Taste los, beginnt die Anwendung von vorn.",
            "Einen Mitspieler mit vollem Leben nimmt das Fadenkreuz gar nicht erst als Ziel: deine Hand streckt sich nicht zu ihm, und was hinter ihm liegt, bleibt erreichbar. Durch eine Wand wirkt kein Heilmittel, auch nicht, wenn der Mitspieler dicht dahinter steht; Gras, Wasser und Luft stören nicht.",
            $"Verbraucht wird bei dir: ein Stück aus dem Stapel, beim Verbandskasten eine Anwendung. Was übrig bleibt, behältst du{LeftoverText(others)}. Auch die Pause von {Healing.Pause:0.#} Sekunden zwischen zwei Anwendungen gilt für dich. Der Klang ist beim Verletzten zu hören.",
            "Zielst du auf niemanden, verarztest du dich wie sonst. Hältst du Umschalt, verarztest du immer dich selbst, auch wenn ein Mitspieler vor dir steht.",
            $"Mehrere Helfer häufen sich beim Verletzten wie mehrere Anwendungen bei dir selbst: Was noch aussteht, zählt zusammen, höchstens {Healing.PoolCap:0} Lebenspunkte.",
        };
        var parts = new List<LexiconPart>
        {
            P.Heading("Andere verarzten"),
            P.Text($"Im Mehrspielerspiel kannst du einen verletzten Mitspieler verarzten, mit allem, was man anlegt oder aufträgt: {Names(others)}."),
            P.List([.. rules]),
        };
        if (onlyYou.Count > 0)
            parts.Add(P.Text($"Was man trinkt oder kaut, wirkt nur bei dir selbst: {Names(onlyYou)}."));
        return parts;
    }

    /// <summary>„ (Wundsalbe: Schüssel)“: was Heilmittel zum Weitergeben zurücklassen (leer, wenn nichts zurückbleibt).</summary>
    private static string LeftoverText(IEnumerable<ItemDef> others)
    {
        var left = others.Where(d => d.Heal!.Leftover != 0 && ItemRegistry.Exists(d.Heal.Leftover))
            .Select(d => $"{d.Name}: {ItemRegistry.Get(d.Heal!.Leftover).Name}").ToList();
        return left.Count == 0 ? "" : $" ({string.Join(", ", left)})";
    }
}
