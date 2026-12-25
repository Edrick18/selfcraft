using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>Blöcke der Freileitung: Strommast und Isolator (Regeln in <see cref="Overheads"/>, Modelle in Models.Overheads.cs).</summary>
public static partial class BlockRegistry
{
    private static IEnumerable<BlockDef> OverheadBlocks()
    {
        for (int n = 0; n < 6; n++)
        {
            ushort id = (ushort)(BlockIds.PowerPole + n);
            int part = Overheads.PolePart(id);
            yield return new BlockDef(id, n == 0 ? "power_pole" : $"power_pole_{n}", "Strommast", RenderKind.Model, true, 1.6f, BlockIds.PowerPole, TilePlanks, TilePlanks, TilePlanks)
            {
                Material = BlockMaterial.Wood, ItemTile = Electrics.IconTile(BlockIds.PowerPole),
                Box = part switch { 0 => ((byte)3, (byte)0, (byte)3, (byte)13, (byte)16, (byte)13), 1 => (5, 0, 5, 11, 16, 11), _ => (5, 0, 5, 11, 15, 11) },
            };
        }
        for (int n = 0; n < 6; n++)
        {
            ushort id = (ushort)(BlockIds.Insulator + n);
            yield return new BlockDef(id, n == 0 ? "insulator" : $"insulator_{n}", "Isolator", RenderKind.Model, false, 0.4f, BlockIds.Insulator,
                Electrics.TileCeramic, Electrics.TileCeramic, Electrics.TileCeramic)
            {
                ItemTile = Electrics.IconTile(BlockIds.Insulator),
                Box = Overheads.InsulatorMount(id) switch
                {
                    0 => ((byte)6, (byte)4, (byte)2, (byte)16, (byte)12, (byte)14),
                    1 => (0, 4, 2, 10, 12, 14),
                    2 => (2, 6, 4, 14, 16, 12),
                    4 => (2, 4, 6, 14, 12, 16),
                    5 => (2, 4, 0, 14, 12, 10),
                    _ => (2, 0, 4, 14, 10, 12),
                },
            };
        }
    }
}
