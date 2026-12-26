namespace Selfcraft.Core.World;

public static partial class BlockRegistry
{
    /// <summary>Alle Pilze außer den beiden alten (<see cref="BlockIds.Mushroom0"/>), je Kennung einer; die Lücken bleiben frei.</summary>
    private static IEnumerable<BlockDef> ShroomBlocks(BlockDef gap)
    {
        for (int id = BlockIds.ShroomFrom; id < BlockIds.ShroomTo; id++)
        {
            if (Mushrooms.Of((ushort)id) is not { } kind)
            {
                yield return gap;
                continue;
            }
            int side = id - kind.Id, tile = ShroomParts.Cap(kind);
            var def = new BlockDef((ushort)id, side == 0 ? kind.Key : $"{kind.Key}_{side}", ShroomLore.Nobody, RenderKind.Plant, false, 0.05f, BlockIds.Air, tile, tile, tile) { Material = BlockMaterial.Plant };
            yield return kind.OnTrunk ? def : def with { NeedsSupport = true, Replaceable = true };
        }
    }
}
