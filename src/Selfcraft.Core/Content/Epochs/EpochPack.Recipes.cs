using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>Paket Epochs: Rezepte für Gummiförderband, Induktionsherd, Akkugeräte und die drei Rüstungen (Kleidung: <c>EpochClothes</c>).</summary>
public sealed partial class EpochPack
{
    private static Recipe R(int id, ushort output, int count, ToolKind tool, string shape, params (ushort Item, int Count)[] parts) =>
        new(EpochIds.FirstRecipe + id, new ItemStack(output, count), [.. parts.Select(p => p.Item)], tool) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

    private static IEnumerable<Recipe> DeviceRecipes()
    {
        ushort steel = ItemIds.SteelPlate, iron = ItemIds.IronPlate, coil = ItemIds.Coil, gear = Grid.AnyGear, tube = ItemIds.SteelTube, rubber = EpochIds.Rubber, pack = EpochIds.BatteryPack;
        yield return R(20, EpochIds.RubberBelt, 8, "#/#/#", (rubber, 4), (ItemIds.Linen, 2), (iron, 1));
        yield return R(21, EpochIds.RubberRoller, 1, "###", (rubber, 1), (tube, 1), (gear, 1));
        yield return R(22, EpochIds.Induction, 1, "_#_/###/_#_", (ItemIds.Glass, 2), (coil, 4), (ItemIds.ControlBoard, 1), (OreIds.CupronickelIngot, 1), (steel, 4));

        // Akkugeräte: je ein Akkublock, eine Spule, Gummi für den Griff und das, womit sie arbeiten
        yield return R(30, EpochIds.Spade, 1, "_#_/###/_#_", (rubber, 1), (coil, 2), (pack, 1), (gear, 1), (steel, 3));
        yield return R(31, EpochIds.Brushcutter, 1, "_#_/###/_#_", (rubber, 1), (coil, 2), (pack, 1), (tube, 2), (steel, 1));
        yield return R(32, EpochIds.HedgeTrimmer, 1, "_#_/###/_#_", (rubber, 1), (coil, 2), (pack, 1), (gear, 1), (ArmorParts.Platelets(Metal.Steel), 6));
        yield return R(33, EpochIds.Grinder, 1, "_#_/###/_#_", (rubber, 1), (coil, 2), (pack, 1), (gear, 2), (iron, 2));
        yield return R(34, EpochIds.Driver, 1, "_#_/###", (rubber, 1), (coil, 1), (pack, 1), (gear, 1));
        yield return R(35, EpochIds.CoreDrill, 1, "_#_/###/_#_", (rubber, 1), (coil, 3), (pack, 1), (gear, 1), (tube, 3));
    }

    /// <summary>Werkstoff je Körperstelle, Kopf bis Schienbein.</summary>
    private static readonly int[] SpotCost = [2, 4, 2, 1, 1, 2, 1, 2];

    private static IEnumerable<Recipe> ArmorRecipes()
    {
        ushort At(int set, int spot) => (ushort)(EpochIds.Armor + set * ArmorParts.BodySpots + spot);
        for (int s = 0; s < ArmorParts.BodySpots; s++)
        {
            int n = SpotCost[s];
            bool core = (ArmorSpot)s is ArmorSpot.Helm or ArmorSpot.Chest;
            // jede Stelle hat ihre eigene Anordnung, sonst gäben gleiche Mengen dasselbe Rezept
            string shape = (ArmorSpot)s switch
            {
                ArmorSpot.Helm => "_T/#_/#_", ArmorSpot.Chest => "#T/#_", ArmorSpot.Shoulders => "#_#/_T_", ArmorSpot.UpperArms => "#T#", ArmorSpot.Forearms => "T/#/#",
                ArmorSpot.Thighs => "_T_/#_#", ArmorSpot.Knees => "##/T_", _ => "#_/#_/T_",
            };
            yield return R(40 + s, At(0, s), 1, ToolKind.Hammer, shape, (EpochIds.ManganesePlate, n), (core ? ItemIds.Leather : ItemIds.Linen, 1));
            yield return R(50 + s, At(1, s), 1, ToolKind.Needle, shape, (ItemIds.Leather, n), ((ArmorSpot)s == ArmorSpot.Helm ? ItemIds.IronPlate : ItemIds.CopperWire, 1));
            yield return R(60 + s, At(2, s), 1, ToolKind.Needle, shape, (EpochIds.Aramid, n), (core ? EpochIds.Ceramic : EpochIds.Rubber, core ? n / 2 : 1));
        }
        int visor = 3 * ArmorParts.BodySpots;
        yield return R(70, (ushort)(EpochIds.Armor + visor), 1, "##", (ItemIds.Glass, 1), (ItemIds.Leather, 1));
        yield return R(71, (ushort)(EpochIds.Armor + visor + 1), 1, "#/#", (EpochIds.WelderGlass, 1), (ItemIds.IronPlate, 1));
        yield return R(72, (ushort)(EpochIds.Armor + visor + 2), 1, "##", (ItemIds.Glass, 1), (EpochIds.Aramid, 1));
    }
}
