using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Rezepte der Falltüren und Tore: Nummern 1230–1239.</summary>
public static class GateItems
{
    internal static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };
        ushort boards = Items.Recipes.AnyBoard, stick = ItemIds.Stick, fe = ItemIds.IronPlate, st = ItemIds.SteelPlate;

        yield return R(1230, BlockIds.WoodHatch, 2, "###", (boards, 3), (stick, 3), (boards, 3));
        yield return R(1231, BlockIds.IronHatch, 1, "###", (fe, 1), (Nails.Of(Metal.Iron), 2), (fe, 1));
        yield return new(1232, new ItemStack(BlockIds.FenceGate, 1), [stick, stick, stick], ToolKind.Knife) { Shape = "T#/##" }; // Vintage Story: „K G / G G“
        yield return R(1233, BlockIds.Portcullis, 4, "##/##", (boards, 2), (boards, 2), (fe, 1), (fe, 1));
        yield return R(1234, BlockIds.RollGate, 4, "#/#", (st, 2), (st, 2));
    }
}
