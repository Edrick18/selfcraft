using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Gegenstände und Rezepte der Feldmaschinen (<see cref="FieldMachines"/>): Gegenstände 29700–29749, Rezepte 54300–54399 (docs/BEREICHE.md). Sie gehören zum Paket
/// Wasser und Acker (<c>WaterPack.Fields.cs</c>).
/// </summary>
public static class FieldItems
{
    public const ushort FirstItem = 29700, EndItem = 29750;
    public const int FirstRecipe = 54300;

    public const ushort Drill = FirstItem, Reaper = FirstItem + 1, FirstSheaf = FirstItem + 10;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    /// <summary>Was auf einem Halm steht und in Garben kommt; die Garben folgen in dieser Reihe ab <see cref="FirstSheaf"/> (nur hinten anfügen).</summary>
    public static IReadOnlyList<CropDef> Crops { get; } =
        [Farming.Wheat, Farming.Rye, Farming.Rice, Farming.Amaranth, Farming.Flax, Farming.Soybean, Farming.Sunflower];

    private static readonly (string Key, string Name)[] SheafNames =
        [("spelt_sheaf", "Dinkelgarbe"), ("rye_sheaf", "Roggengarbe"), ("rice_sheaf", "Reisgarbe"), ("amaranth_sheaf", "Amaranthgarbe"), ("flax_sheaf", "Flachsgarbe"),
            ("soybean_sheaf", "Sojagarbe"), ("sunflower_sheaf", "Sonnenblumengarbe")];

    public static bool IsSheaf(ushort id) => id >= FirstSheaf && id < FirstSheaf + Crops.Count;

    public static ushort Sheaf(int crop) => (ushort)(FirstSheaf + crop);

    /// <summary>Platz der Garbe in <see cref="Crops"/>, −1 für alles andere.</summary>
    public static int IndexOf(ushort sheaf) => IsSheaf(sheaf) ? sheaf - FirstSheaf : -1;

    public static CropDef? CropOf(ushort sheaf) => IsSheaf(sheaf) ? Crops[sheaf - FirstSheaf] : null;

    /// <summary>Die Garbe dieser Pflanze, 0 bei allem, was man ausgräbt oder pflückt.</summary>
    public static ushort SheafOf(CropDef crop)
    {
        for (int i = 0; i < Crops.Count; i++) if (Crops[i] == crop) return Sheaf(i);
        return 0;
    }

    public static IEnumerable<ushort> Sheaves => Enumerable.Range(0, Crops.Count).Select(Sheaf);

    // Keine Handarbeit damit: Sie nutzen sich hinter dem Tier ab, in der Hand gilt die Faust (wie beim Pflug)
    public static IEnumerable<ItemDef> Defs()
    {
        yield return new(Drill, "seed_drill", "Sämaschine", BlockRegistry.TileRotorTimber, Tool: new ToolInfo(ToolKind.None, 2, FieldMachines.DrillUses, ItemRegistry.FistDamage));
        yield return new(Reaper, "reaping_machine", "Mähmaschine", BlockRegistry.TileRotorTimber, Tool: new ToolInfo(ToolKind.None, 2, FieldMachines.ReaperUses, ItemRegistry.FistDamage));
        for (int i = 0; i < Crops.Count; i++) yield return new(Sheaf(i), SheafNames[i].Key, SheafNames[i].Name, Meadow.Of(Tint.Straw));
    }

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, string shape, params (ushort Item, int Count)[] parts) =>
            new(FirstRecipe + id, new ItemStack(output, 1), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort board = Items.Recipes.AnyBoard, stick = ItemIds.Stick, gear = Items.Recipes.AnyGear, plate = ItemIds.IronPlate, iron = Metals.Ingot(Metal.Iron), rope = ItemIds.Rope;
        // Sämaschine: oben der Saatkasten zwischen zwei Rädern, in der Mitte die Säwelle, unten die eisernen Schare
        yield return R(0, Drill, "###/###/###", (stick, 2), (board, 6), (stick, 2), (gear, 1), (BlockIds.Axle, 1), (gear, 1), (iron, 1), (plate, 1), (iron, 1));
        // Mähmaschine: oben die Haspel, darunter Räder und Achse, vorn der Messerbalken
        yield return R(1, Reaper, "###/###/###", (stick, 2), (board, 4), (stick, 2), (gear, 1), (BlockIds.Axle, 1), (gear, 1), (plate, 1), (plate, 1), (plate, 1));
        // Dreschmaschine: Kasten mit Trommel und Sieb, die Welle geht quer hindurch
        yield return R(2, BlockIds.Thresher, "###/###/###", (board, 4), (plate, 1), (board, 4), (gear, 1), (BlockIds.Axle, 1), (gear, 1), (board, 2), (iron, 2), (board, 2));
        // Feldwinde: Gusseisen und Stahl aus der Industriezeit, auf der Trommel das lange Seil
        yield return R(3, BlockIds.FieldWinch, "###/###/###", (ItemIds.SteelPlate, 1), (rope, 8), (ItemIds.SteelPlate, 1), (ItemIds.CastIronGear, 1), (BlockIds.Axle, 1), (ItemIds.CastIronGear, 1),
            (board, 3), (ItemIds.SteelPlate, 1), (board, 3));
        yield return R(4, BlockIds.RopeSheave, "_#_/###/#_#", (ItemIds.SteelPlate, 1), (iron, 1), (ItemIds.CastIronGear, 1), (iron, 1), (iron, 1), (iron, 1));
    }

    /// <summary>Kurztext im Lexikon und unter dem Namen.</summary>
    public static string? Help(ushort id) => id switch
    {
        Drill => $"Rechtsklick auf ein Rind im Halfter hängt sie an, Rechtsklick mit Saatgut füllt den Kasten ({FieldMachines.SeedBox} Körner). Geh hinterher: Sie sät {FieldMachines.Rows} "
                 + $"Reihen auf offenen Acker. Hält {FieldMachines.DrillUses} Felder.",
        Reaper => $"Rechtsklick auf ein Rind im Halfter hängt sie an. Geh hinterher: Sie schneidet reifes Korn {FieldMachines.Rows} Felder breit und bindet es zu Garben. "
                  + $"Auch die Feldwinde zieht sie. Hält {FieldMachines.ReaperUses} Felder.",
        BlockIds.Thresher => $"Rechtsklick mit Garben legt sie auf. Drehen: Rechtsklick mit leerer Hand halten oder eine Welle von der Seite ({FieldMachines.ThresherDemand} Kraft). Aus jeder Garbe "
                             + "fallen Korn, Samen und Stroh.",
        BlockIds.FieldWinch => $"Zieht an der Welle ({FieldMachines.WinchDemand} Kraft) eine Mähmaschine am Seil über {FieldMachines.Rows} Reihen, bis {FieldMachines.LongestStrip} Blöcke weit. "
                               + "Gegenüber steht eine Umlenkrolle.",
        BlockIds.RopeSheave => "Steht am anderen Ende des Felds und lenkt das Seil der Feldwinde um.",
        _ => IsSheaf(id) ? "Gebundene Halme von der Mähmaschine. Das Korn holt erst die Dreschmaschine heraus." : null,
    };
}
