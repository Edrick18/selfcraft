using Selfcraft.Core.Help;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Texte des Pakets Relics: Herkunft, Hinweise und die beiden Lexikonseiten.</summary>
public sealed partial class RelicsPack
{
    public override string? Source(ushort id) => id switch
    {
        RelicIds.Brush => "Fegt den Staub von einem Fossil, das der Meißel schon freigelegt hat.",
        RelicIds.Shard => "Bleibt von einem zerschlagenen Fossil. Mit dem Hammer wird Knochenmehl daraus.",
        RelicIds.ShipPlanks or RelicIds.ShipFrame => "Von einem Schiffswrack am Meeresgrund, am Strand oder im Eis. Baustoff, oder mit dem Beil zu Feuerholz.",
        RelicIds.GrownPlanks => "Aus einem versunkenen Schiff, mit Algen und Seepocken bewachsen.",
        RelicIds.IcyPlanks => "Aus einem Schiff, das im Packeis festsitzt.",
        RelicIds.RustPlate or RelicIds.GrownPlate => "Genietetes Blech vom Rumpf eines Frachtdampfers.",
        RelicIds.Canvas => "Segelreste an den Masten der Wracks.",
        RelicIds.Terracotta => "Krüge aus dem Laderaum versunkener Küstensegler.",
        RelicIds.Plinth or RelicIds.Plinth + 1 or RelicIds.Plinth + 2 => "Für Skelette und andere Ausstellungsstücke.",
        _ when RelicIds.IsPart(id) => "Mit Meißel und Pinsel aus Kalkstein, Sandstein, Schiefer oder Schieferton geholt. Auf Sockeln nebeneinander gestellt ergeben die Teile ein Skelett.",
        _ when RelicIds.IsWall(id) => "Mit Meißel und Pinsel aus Kalkstein, Sandstein, Schiefer oder Schieferton geholt. Kommt an die Wand oder in die Vitrine.",
        _ => null,
    };

    public override bool Explains(ushort id) => id is RelicIds.Brush or RelicIds.Shard || RelicIds.IsPlinth(id) || RelicIds.IsShowpiece(id);

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:fossilien", Lexicon.World, "Fossilien",
        [
            LexiconPart.Text("In Kalkstein, Sandstein, Schiefer und Schieferton liegen Knochen, Schalen und Abdrücke aus der Urzeit. Schaut ein kleiner Felsbuckel mit einer Versteinerung aus dem Boden, liegt darunter mehr."),
            LexiconPart.Heading("Freilegen"),
            LexiconPart.List(
                $"Meißel in die Hand, Hammer in die Nebenhand: {2 * Fossils.ChiselStrokes} Schläge lösen das Fossil aus dem Stein.",
                $"Dann der Pinsel: nach {Fossils.BrushStrokes} Strichen ist es sauber.",
                "Ein Rechtsklick nimmt es heraus.",
                "Mit Spitzhacke oder Faust zerbricht es, übrig bleibt ein Bruchstück."),
            LexiconPart.Heading("Ausstellen"),
            LexiconPart.Text("Ammoniten, Trilobiten und Abdrücke hängen an der Wand oder liegen in der Vitrine. Skelette stellst du auf Sockel, ein Teil auf jeden: Das nächste Teil dreht sich von selbst passend dazu. Beim Ansehen steht, was noch fehlt."),
            LexiconPart.Table(["Skelett|Teile", .. Fossils.Beasts.Select(b => $"{b.Name}|{string.Join(", ", b.Parts)}")]),
        ], [RelicIds.Brush, RelicIds.Shard, RelicIds.Plinth, RelicIds.Plinth + 1, RelicIds.Plinth + 2, .. Fossils.Beasts.Select(b => RelicIds.PartId(b.First)), .. Enumerable.Range(0, RelicIds.WallKinds).Select(RelicIds.WallOf)]);

        yield return new LexiconPage("guide:wracks", Lexicon.World, "Wracks und Tempel",
        [
            LexiconPart.Text("Wracks liegen auf dem Meeresgrund, halb im Strand oder im Packeis. Durch den aufgerissenen Rumpf kommt man in den Laderaum, über die Treppe an Deck und in die Kajüte."),
            LexiconPart.Text("Kisten unter Wasser öffnet ein Rechtsklick, der Inhalt geht gleich in den Rucksack."),
            LexiconPart.Heading("Schiffe"),
            LexiconPart.Table(["Schiff|Epoche|Was dort ist", .. Gen.ShipWrecks.Forms.Select(f => $"{f.Name}|{World.RuinChests.EpochName(f.Epoch)}|{f.About}")]),
            LexiconPart.Heading("Tempel"),
            LexiconPart.Table(["Ruine|Was dort ist", .. Gen.TempleStructures.Defs.Select(d => $"{d.Name}|{d.About}")]),
        ], [RelicIds.ShipPlanks, RelicIds.ShipFrame, RelicIds.RustPlate]);
    }
}
