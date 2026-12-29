using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket Furnish: Kurztexte für Katalog und Lexikon.</summary>
public sealed partial class FurnishPack
{
    public override string? Source(ushort id) =>
        id == FurnishIds.SpurGear ? "Zahnrad für Wellen nebeneinander: Es sitzt mit seiner Welle an der Seite, an die du es setzt. Zwei Stirnräder in einer Ebene greifen ineinander und drehen sich gegenläufig."
        : id == FurnishIds.LargeTrough ? "Zwei Blöcke breit, für Schweine, Schafe, Ziegen, Rinder und Reittiere. Hühnern und Hasen ist er zu hoch. Rechtsklick legt Futter hinein."
        : id == FurnishIds.LabelChest ? "Truhe mit Schild. Umschalt + Rechtsklick mit leerer Hand beschriftet sie, Rechtsklick öffnet sie. Beim Abbauen geht die Schrift verloren, der Inhalt fällt heraus."
        : FurnishIds.IsTreasure(id) ? "Steht selten in den Kammern alter Ruinen und hat vier Felder. Man kann sie mitnehmen und selbst aufstellen."
        : FurnishIds.IsDummy(id) ? "Trägt Kleidung und Rüstung. Rechtsklick mit einem Kleidungsstück zieht es ihr an, mit leerer Hand aus. Sie nimmt nur, was zu ihrem Teil des Körpers gehört."
        : id == FurnishIds.Gomoku ? "Spielbrett mit fünfzehn mal fünfzehn Punkten, beim Luxushändler und beim Schatzsucher. Wer zuerst fünf Steine in einer Reihe hat, gewinnt."
        : FurnishIds.IsStone(id) ? "Spielstein für das Gomoku-Brett. Zwanzig davon schmelzen im Tiegel wieder zu einem Barren."
        : FurnishIds.IsPlaque(id) ? "Kommt an eine Wand. Rechtsklick graviert bis zu vier Zeilen."
        : id == FurnishIds.WindowDoor ? "Eisentür mit einem vergitterten Fenster in Augenhöhe. Rechtsklick öffnet und schließt sie."
        : id == FurnishIds.BrassHolder ? "Hält eine Fackel an der Wand. Darin brennt sie ewig, nur Regen und Wasser löschen sie."
        : FurnishIds.IsScrap(id) ? "Liegt in Ruinen ab der Eisenzeit. Beim Abbauen bleiben Schrott und Metallteile übrig."
        : id == FurnishIds.MetalScrap ? "Aus Schrotthaufen und Truhen in Ruinen. Mit Sprengpulver wird daraus eine Splitterbombe."
        : id == FurnishIds.MetalParts ? "Bolzen, Federn und Bleche aus Schrotthaufen in Ruinen. Der Rohstoffhändler und der Schatzsucher kaufen sie."
        : Hangings.Is(id) ? HangingText(Hangings.Of(id))
        : null;

    private static string HangingText(HangingDef h)
    {
        string size = h.Cells == 1 ? "" : $"{h.Wide} Blöcke breit, {h.High} hoch. ";
        return h.Cloth ? $"Gewebtes Bild: {h.Shows}. {size}Braucht eine Wand hinter jedem Block." : $"Gemalt: {h.Shows}. {size}Beim Luxushändler, beim Schatzsucher und selten in alten Truhen.";
    }

    public override bool Explains(ushort id) => FurnishIds.Is(id) && FurnishIds.ItemOf(id) == id || id is >= FurnishIds.FirstItem and < FurnishIds.EndItem;

    public override IEnumerable<LexiconPage> Pages()
    {
        ushort[] dummies = [FurnishIds.DummyId(DummyPart.Head), FurnishIds.DummyId(DummyPart.Torso), FurnishIds.DummyId(DummyPart.Legs), FurnishIds.DummyId(DummyPart.Whole)];
        yield return new LexiconPage("guide:schneiderpuppe", Lexicon.Craft, "Schneiderpuppe",
            LexiconPart.Text("Eine Puppe aus Stroh und Leinen zeigt Kleidung und Rüstung, die du nicht am Leib trägst. Es gibt sie als Kopf, Rumpf und Beine und ganz, dann ist sie zwei Blöcke hoch."),
            LexiconPart.List("Rechtsklick mit einem Kleidungsstück oder Rüstungsteil: anziehen. Steckt dort schon etwas, wird getauscht.",
                "Rechtsklick mit leerer Hand: das Stück ausziehen, auf das du zeigst.",
                "Der Kopf nimmt Helm, Kopfbedeckung und Gesichtsschmuck, die Beine nehmen Hose, Schuhe und Beinschutz, der Rumpf den Rest.",
                "Beim Abbauen fällt alles heraus."),
            LexiconPart.Recipes(dummies)) { About = dummies };
        ushort[] game = [FurnishIds.Gomoku, FurnishIds.Stone0, FurnishIds.Stone0 + 1, FurnishIds.Stone0 + 2];
        yield return new LexiconPage("guide:gomoku", Lexicon.Craft, "Gomoku",
            LexiconPart.Text("Ein Brettspiel für zwei. Jeder nimmt Steine aus einem Metall, gesetzt wird abwechselnd auf die Kreuzungen der Linien. Wer zuerst fünf eigene Steine in einer Reihe hat, waagerecht, senkrecht oder schräg, gewinnt."),
            LexiconPart.List("Rechtsklick mit einem Stein: auf die Kreuzung setzen, auf die du zeigst.", "Rechtsklick mit leerer Hand: den Stein dort nehmen.",
                "Umschalt + Rechtsklick mit leerer Hand: das ganze Brett abräumen.", "Beim Anschauen steht, wie viele Steine liegen und ob schon jemand gewonnen hat."),
            LexiconPart.Recipes(FurnishIds.Stone0, FurnishIds.Stone0 + 1, FurnishIds.Stone0 + 2)) { About = game };
        ushort[] art = [.. Hangings.All.Select(h => h.First)];
        yield return new LexiconPage("guide:gemaelde", Lexicon.Craft, "Gemälde und Wandteppiche",
            LexiconPart.Text("Bilder und Teppiche hängen an der Wand und sind bis zu vier Blöcke breit. Hinter jedem Block muss eine Wand stehen, und alle Blöcke müssen frei sein. Gesetzt wird mit einem Klick auf die Wand: Der Teppich sucht sich darum herum Platz."),
            LexiconPart.Text("Gemälde verkaufen der Luxushändler und der Schatzsucher, manche liegen in alten Truhen. Wandteppiche webst du aus Leinen und zwei Farben."),
            LexiconPart.Recipes([.. Hangings.All.Where(h => h.Cloth).Select(h => h.First)])) { About = art };
        ushort[] metal = [.. Enumerable.Range(0, FurnishIds.PlaqueMetals.Length).Select(m => FurnishIds.PlaqueId(m))];
        yield return new LexiconPage("guide:metalltafeln", Lexicon.Craft, "Metalltafeln",
            LexiconPart.Text("Tafeln aus Metall tragen Schrift wie ein Holzschild, hängen aber nur an der Wand. Rechtsklick öffnet das Fenster zum Gravieren."),
            LexiconPart.Recipes(metal)) { About = metal };
        ushort[] junk = [FurnishIds.MetalScrap, FurnishIds.MetalParts, FurnishIds.Scrap, FurnishIds.Scrap + 1, FurnishIds.Scrap + 2, FurnishIds.Scrap + 3];
        yield return new LexiconPage("guide:schrott", Lexicon.Craft, "Schrott",
            LexiconPart.Text("In Ruinen ab der Eisenzeit rosten Haufen aus Blech, Rohren und Bolzen. Je größer der Haufen, desto mehr Schrott steckt darin."),
            LexiconPart.List("Metallschrott füllt Splitterbomben.", "Metallteile kaufen der Rohstoffhändler und der Schatzsucher."),
            LexiconPart.Recipes(junk[2..])) { About = junk };
    }
}
