using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Feldmaschinen im Paket Wasser und Acker: Nummern in <see cref="BlockIds.Thresher"/> und <see cref="FieldItems"/>, Regeln in <see cref="FieldMachines"/>.</summary>
public sealed partial class WaterPack
{
    private static bool IsField(ushort id) => FieldMachines.Is(id) || FieldItems.IsItem(id);

    private static IEnumerable<(int Size, ushort[] Items)> FieldStacks() =>
    [
        (1, [FieldItems.Drill, FieldItems.Reaper]), (4, [BlockIds.Thresher, BlockIds.FieldWinch, BlockIds.RopeSheave]), (16, [.. FieldItems.Sheaves]),
    ];

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind == FieldLoadMsg.Number ? FieldLoadMsg.Read(r) : null;

    public override void Apply(GameClient client, ContentMsg msg)
    {
        if (msg is FieldLoadMsg m && client.Entities.TryGetValue(m.Entity, out var animal)) animal.FieldLoad = m.Load;
    }

    public override IReadOnlyList<Meshing.ModelBox>? BlockModel(ushort id) => Meshing.Models.FieldBlock(id);

    public override IEnumerable<ProcessRecipe> Processes()
    {
        foreach (ushort sheaf in FieldItems.Sheaves)
        {
            var crop = FieldItems.CropOf(sheaf)!;
            foreach (ushort item in FieldMachines.ThreshedFrom(crop))
                yield return new ProcessRecipe(ContainerKind.Thresher, sheaf, item, Note: item == ItemIds.DryGrass ? "Stroh" : "");
        }
    }

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static IEnumerable<LexiconPage> FieldPages()
    {
        ushort drill = FieldItems.Drill, reaper = FieldItems.Reaper;
        yield return new LexiconPage("guide:feldmaschinen", Lexicon.Farm, "Feldmaschinen",
        [
            LexiconPart.Text("Mit Eisen und Zahnrädern wird aus Handarbeit eine Fahrt übers Feld: säen, mähen und dreschen."),
            LexiconPart.Heading("Hinter dem Rind"),
            LexiconPart.List(
                $"{Name(drill)} und {Name(reaper)} hängst du wie den {Name(ItemIds.Plow)} mit Rechtsklick an ein Tier im Halfter und gehst hinterher. Sie sind schwer: Nur ein Rind zieht sie.",
                $"Beide arbeiten {FieldMachines.Rows} Felder breit und halten {FieldMachines.DrillUses} Felder.",
                $"{Name(drill)}: Rechtsklick mit Saatgut füllt den Kasten, {FieldMachines.SeedBox} Körner einer Sorte. Sie sät nur auf offenen Acker und nichts, was bei diesem Wetter erfriert oder verdorrt.",
                "Durch die Rohre passt fast alles. Zu groß sind Maniok, Ananas und Kürbis.",
                $"{Name(reaper)}: Sie schneidet nur, was reif ist und auf einem Halm steht. Rüben, Kohl und Kräuter lässt sie stehen, ebenso alles Unreife.",
                $"Auf ihrem Tisch sammeln sich die Garben. Sind es {FieldMachines.TableSheaves}, wirft sie das Bündel hinter sich ab. Rechtsklick mit leerer Hand nimmt den Rest vom Tisch.",
                "Auf fremdem Land lassen beide die Felder in Ruhe."),
            LexiconPart.Recipes(drill, reaper),
            LexiconPart.Heading("Dreschen"),
            LexiconPart.List(
                $"Garben kommen in die {Name(BlockIds.Thresher)}: Rechtsklick legt bis zu {FieldMachines.SheavesIn} auf, eine Sorte zur Zeit.",
                "Mit leerer Hand die rechte Taste halten dreht die Kurbel. Eine Welle von links oder rechts "
                + $"({FieldMachines.ThresherDemand} Kraft) nimmt dir das ab; mehrere Maschinen stehen nebeneinander an derselben Achse.",
                $"Eine Garbe braucht {FieldMachines.ThreshSeconds:0} Sekunden und gibt so viel wie die Pflanze von Hand, dazu Stroh ({Name(ItemIds.DryGrass)}); Flachs gibt Fasern.",
                "Rechtsklick unten auf den Kasten nimmt Korn und Stroh heraus. Greifer und Trichter legen Garben nach und holen das Gedroschene ab.",
                "Bienen in der Nähe machen das Feld dichter: Dann gibt eine Pflanze manchmal zwei Garben."),
            LexiconPart.Recipes(BlockIds.Thresher),
            LexiconPart.Heading("Mähen am Seil"),
            LexiconPart.List(
                $"Die {Name(BlockIds.FieldWinch)} mäht ohne Tier. Stell sie an den Rand des Felds, auf die Höhe der Pflanzen, und gegenüber eine {Name(BlockIds.RopeSheave)}: "
                + $"{FieldMachines.ShortestStrip} bis {FieldMachines.LongestStrip} Blöcke weit weg, dazwischen eben und frei.",
                $"Rechtsklick mit der {Name(reaper)} hängt sie ans Seil.",
                $"Von der Seite kommt eine Welle, etwa von einer Dampfmaschine ({FieldMachines.WinchDemand} Kraft). Sobald in den drei Reihen etwas reif ist, fährt sie los, mäht bis zur Rolle und holt "
                + "die Maschine zurück. In Ruhe braucht sie keine Kraft.",
                "Die Garben liegen im Gestell der Winde. Rechtsklick mit leerer Hand oder ein Greifer nimmt sie; ist es voll, wartet sie.",
                "Für ein breites Feld stehen mehrere Winden im Abstand von drei Blöcken an derselben Achse."),
            LexiconPart.Recipes(BlockIds.FieldWinch, BlockIds.RopeSheave),
            LexiconPart.See("guide:ackerbau", "guide:zugtiere", "guide:raeder"),
        ], [drill, reaper, .. FieldItems.Sheaves, .. Enumerable.Range(BlockIds.Thresher, 12).Select(i => (ushort)i)]);
    }
}
