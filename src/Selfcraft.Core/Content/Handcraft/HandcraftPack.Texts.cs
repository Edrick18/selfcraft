using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Texte des Pakets Handcraft: Herkunft, Gebrauch und die Seiten im Nachschlagewerk.</summary>
public sealed partial class HandcraftPack
{
    public override string? Source(ushort id) =>
        HandIds.IsBeamItem(id) ? $"Rechtsklick auf zwei Stellen setzt ihn dazwischen, in jedem Winkel, höchstens {Beam.MaxLength:0} Blöcke lang. Je angefangenem Block kostet er ein Stück. Die Brechstange nimmt ihn wieder ab."
        : HandIds.IsCabinetDoor(id) ? "Rechtsklick hängt das Paar in einen Schrankteil aus demselben Holz. Umschalt und Rechtsklick mit leerer Hand nimmt es wieder ab."
            + (id >= HandIds.GlassDoor ? " Durch das Glas sieht man, was darin steht." : "")
        : id == HandIds.LeatherCover ? "Bezug für Wände, Decken und Möbel aus festen Blöcken: Rechtsklick auf eine Seite bringt ihn an, er nimmt keinen Platz weg. Mit dem Messer bekommst du ihn wieder ab."
        : id == HandIds.PapyrusRoot ? "Eine ausgegrabene Papyruspflanze mit dem Messer zerteilen; die Pflanze ist dann verbraucht."
        : RoastFishes.Is(id) ? "Einen ganzen Fisch auf Feuerstelle oder Herd garen. Je größer er ist, desto länger dauert es und desto satter macht er."
        : WindowSource(id) is { } window ? window
        : !HandIds.Is(id) ? null
        : BrickPatterns.Is(id) ? BrickPatterns.Help(id)
        : Querns.IsNew(id) ? "Mahlt wie die Handmühle aus Granit, nur der Stein ist ein anderer."
        : HandIds.IsPaneDoor(id) ? "Holztür mit einem kleinen Fenster aus sechs Scheiben in Augenhöhe. Rechtsklick öffnet und schließt sie."
        : HandIds.IsPaneHatch(id) ? "Falltür mit vier Scheiben: Durch sie fällt Licht in den Keller, zu steht man darauf. Rechtsklick öffnet und schließt sie."
        : Cabinets.Is(id) ? CabinetText(id) : null;

    private static string CabinetText(ushort id) => Cabinets.PartOf(id) switch
    {
        CabinetPart.Bottom => "Steht auf einem Sockel; darauf passen Mittelteil und Oberteil.",
        CabinetPart.Middle => "Schließt oben und unten bündig an, für Schränke in jeder Höhe.",
        CabinetPart.Top => "Schließt den Schrank mit einem Kranz ab.",
        _ => "Sockel und Kranz in einem Block, für sich allein.",
    } + " Zwei Böden, frei einzuräumen: Rechtsklick stellt etwas hinein. Türen aus Holz oder mit Glas gibt es dazu.";

    public override bool Explains(ushort id) => HandIds.IsItem(id) && !Barrels.IsLiquid(id) && !Barrels.IsBucket(id) && Drinks.ByCup(id) is null || HandIds.Is(id) && HandIds.ItemOf(id) == id;

    public override string? Uses(ushort id) =>
        id == HandIds.PapyrusRoot ? "Roh ist sie holzig und nicht zu essen; auf der Feuerstelle gegart macht sie satt wie die Rohrkolbenwurzel."
        : RoastFishes.Is(id) ? "Fertig zum Essen. Zerlegt man den rohen Fisch, geben die Filets in Eintopf und Pastete mehr her."
        : null;

    public override IEnumerable<LexiconPage> Pages()
    {
        ushort[] beams = [.. Kinds(HandIds.BeamItem, HandIds.Woods, 1)], solid = [.. Kinds(HandIds.SolidDoor, HandIds.Woods, 1)], glass = [.. Kinds(HandIds.GlassDoor, HandIds.Woods, 1)];
        ushort[] parts = [.. Enumerable.Range(0, Cabinets.Parts).Select(p => Cabinets.Make(0, (CabinetPart)p))];
        yield return new LexiconPage("guide:schrankbau", Lexicon.Craft, "Schrank aus Teilen",
            LexiconPart.Text("Aus Unterteil, Mittelteil und Oberteil baust du Schränke in jeder Höhe und Breite, in jedem Holz. Das Schränkchen hat Sockel und Kranz in einem Block."),
            LexiconPart.List(
                "Jeder Teil hat zwei Böden. Du räumst sie frei ein wie ein Regal: Rechtsklick stellt ein Stück genau dorthin, wo du hinschaust, leere Hand nimmt es heraus, ~toolmode~ dreht es.",
                "An einen anderen Teil gesetzt richtet sich der neue nach ihm.",
                "Türen gibt es aus Holz und mit Glas, immer als Paar. Rechtsklick mit den Türen hängt sie ein, sie müssen aus demselben Holz sein.",
                "Rechtsklick auf geschlossene Türen öffnet sie. Offen klickst du mit leerer Hand auf eine freie Stelle, dann gehen sie wieder zu.",
                "Umschalt und Rechtsklick mit leerer Hand hängt die Türen aus."),
            LexiconPart.Show(parts),
            LexiconPart.Recipes([.. parts, solid[0], glass[0]]),
            LexiconPart.See("guide:ablagen"))
        { About = [.. Enumerable.Range(0, HandIds.Woods).SelectMany(w => Enumerable.Range(0, Cabinets.Parts).Select(p => Cabinets.Make(w, (CabinetPart)p))), .. solid, .. glass] };
        yield return new LexiconPage("guide:stuetzbalken", Lexicon.Craft, "Freie Stützbalken",
            LexiconPart.Text("Ein Kantholz zwischen zwei Punkten, in jedem Winkel: für Dachstühle, Streben unter dem Balkon, Vordächer und Brücken."),
            LexiconPart.List(
                "Balken in die Hand und Rechtsklick auf die erste Stelle, dann auf die zweite. Dazwischen siehst du, wo er liegen wird. Dieselbe Stelle noch einmal angeklickt nimmt das erste Ende wieder weg.",
                $"Er darf {Beam.MaxLength:0} Blöcke lang sein und kostet je angefangenem Block ein Stück.",
                "Ein Ende darf auch an einem anderen Balken sitzen.",
                "Er ist fest: Man stößt daran, und flach geneigt kann man auf ihm gehen. Er nimmt keinen Block weg.",
                "Mit der Brechstange nimmst du ihn ab und bekommst alles zurück. Verliert er an einem Ende den Halt, fällt er herunter."),
            LexiconPart.Recipes(beams[0], TimberworkPack.BeamId(0, TimberworkPack.Post), beams[HomeIds.OldWood]))
        { About = beams };
        ushort[] red = [.. Enumerable.Range(0, BrickPatterns.Bonds).Select(k => (ushort)(HandIds.Course + k * BrickPatterns.Colours))];
        yield return new LexiconPage("guide:ziegelverbaende", Lexicon.Craft, "Ziegelverbände",
            LexiconPart.Text("Wie die Ziegel liegen, macht das Muster: Läufer zeigen die lange Seite, Binder die kurze, in der Grenadierschicht stehen sie aufrecht. Jeden Verband gibt es im Großformat und im Kleinformat, in allen Ziegelfarben. Klinker gibt es nur im großen Läuferverband."),
            LexiconPart.List(
                "Acht Ziegel um einen Mörtel geben vier Blöcke im großen Läuferverband, Klinker zwei.",
                "Zwei oder vier Blöcke im Herstellraster setzt du in einen anderen Verband um.",
                "Ein Block allein im Herstellraster wird zu seinem versetzten Gegenstück und wieder zurück.",
                "Mit Meißel und Mörtel wird aus einem großen Block das Kleinformat."),
            LexiconPart.Show(red),
            LexiconPart.Recipes(red))
        { About = [.. BrickPatterns.All] };
        yield return WindowPage();
    }
}
