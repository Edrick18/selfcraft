using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Pflügen mit dem Hakenpflug und der Karren hinter dem Tier. Zahlen aus den Regeln (<see cref="Draft"/>).</summary>
public static partial class Lexicon
{
    /// <summary>Abschnitt „Pflügen und Ziehen“ der Seite über Zugtiere.</summary>
    private static LexiconPart[] PlowParts()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static string Row(EntityKind kind, byte variant)
        {
            double speed = Draft.PlowSpeed(kind, variant);
            int rows = Draft.PlowRows(kind);
            return $"{Livestock.Name(kind, variant)}|{(rows == 1 ? "1 Block" : $"{rows} Blöcke")}|{speed:0.0}|{speed * rows * 60:0}";
        }
        ushort plow = ItemIds.Plow, cart = ItemIds.Cart;
        return
        [
            LexiconPart.Heading("Pflügen und Ziehen"),
            LexiconPart.Text($"Der {NameOf(plow)} macht aus Wiese Acker, Bahn für Bahn. Ein Tier im Halfter zieht ihn, du gehst hinterher und hältst ihn am Griff."),
            LexiconPart.List(
                $"Nimm den {NameOf(plow)} in die Hand und klick rechts auf das Tier: Er hängt dran, und du führst es.",
                "Geh vorwärts: Das Tier geht voraus, dorthin, wohin du blickst. Bleibst du stehen, steht es auch.",
                "Blick gerade in eine Himmelsrichtung, dann bleibt die Bahn schnurgerade. Am Ende drehst du dich um: Das Tier geht im Bogen um dich herum, und die nächste Bahn liegt neben der letzten.",
                "Mit Umschalt hebst du die Schar aus dem Boden. So kommst du zum Feld, ohne den Weg aufzureißen.",
                $"Rechtsklick auf das Tier oder auf den {NameOf(plow)} selbst nimmt ihn wieder ab. Hast du es losgelassen, nimmt der erste Klick nur das Seil wieder auf."),
            LexiconPart.Table(["Tier|Bahn|Blöcke je Sekunde|Felder je Minute",
                Row(EntityKind.Cattle, Livestock.Male), Row(EntityKind.Cattle, Livestock.Female), Row(EntityKind.Goat, Livestock.Female)]),
            LexiconPart.List(
                "Schaf und Schwein pflügen wie die Ziege.",
                "Die Schar greift, wo auch die Hacke greift: Erde und Gras, darüber Luft oder Gras. Wege, Stein und alles, worauf etwas steht, bleiben, wie sie sind. Über Zäune kommt sie nicht.",
                $"Der {NameOf(plow)} hält {Draft.PlowUses} Felder.",
                $"Untergepflügtes Gras düngt: {Nutrients.Names[0]} {Draft.Turf.N}, {Nutrients.Names[1]} {Draft.Turf.P}, {Nutrients.Names[2]} {Draft.Turf.K} wandern nach und nach in den Boden. Stand hohes Gras darauf, kommen {Draft.Weeds.N}, {Draft.Weeds.P} und {Draft.Weeds.K} dazu. Die Hacke wirft das Gras nur weg."),
            LexiconPart.Heading("Karren hinter dem Tier"),
            LexiconPart.List(
                $"Führ das Tier zum {NameOf(cart)} und klick ihn mit Umschalt rechts an: Er hängt hinter dem Tier statt an dir, deine Hände bleiben frei, und du läufst so schnell wie sonst.",
                "Noch einmal mit Umschalt auf Karren oder Tier: Er ist wieder los.",
                "Rechtsklick ohne Umschalt öffnet ihn wie immer, auch unterwegs.",
                "Ein Tier zieht entweder den Pflug, eine Feldmaschine, den Karren oder am Göpel."),
            LexiconPart.Recipes(plow),
        ];
    }
}
