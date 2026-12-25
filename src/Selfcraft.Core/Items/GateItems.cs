using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Rezepte der Falltüren und Tore: Nummern 1230–1239.</summary>
public static class GateItems
{
    internal static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };
        ushort planks = Items.Recipes.AnyPlanks, stick = ItemIds.Stick, fe = ItemIds.IronPlate, st = ItemIds.SteelPlate;

        yield return R(1230, BlockIds.WoodHatch, 2, "###", (planks, 2), (stick, 1), (planks, 2));
        yield return R(1231, BlockIds.IronHatch, 1, "###", (fe, 1), (fe, 1), (fe, 1));
        yield return R(1232, BlockIds.FenceGate, 1, "###", (stick, 2), (planks, 1), (stick, 2));
        yield return R(1233, BlockIds.Portcullis, 4, "##/##", (planks, 2), (planks, 2), (fe, 1), (fe, 1));
        yield return R(1234, BlockIds.RollGate, 4, "#/#", (st, 2), (st, 2));
    }
}
