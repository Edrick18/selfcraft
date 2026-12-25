namespace Selfcraft.Core.World;

/// <summary>Blöcke der Moderne aus den Tabellen ihrer Gruppen (<see cref="Modern"/>). Freie Nummern bleiben Lücken wie vor der zweiten Reihe.</summary>
public static partial class BlockRegistry
{
    private static IEnumerable<BlockDef> ModernBlocks(BlockDef gap)
    {
        for (ushort id = BlockIds.ModernFrom; id < BlockIds.ModernEnd; id++)
        {
            if (Modern.KindAt(id) is not { } k) { yield return gap; continue; }
            int n = id - k.First, tile = Modern.Tile(Modern.GroupOf(id)!.Value, k.Tile);
            bool on = Modern.IsOn(id);
            var def = new BlockDef(id, n == 0 ? k.Key : $"{k.Key}_{n}", on ? k.OnName ?? k.Name : k.Name, k.Render, k.Solid, k.Hardness, k.First, tile, tile, tile)
            {
                Interactable = k.Interactable, Material = k.Material, ItemTile = Modern.IconTile(id), LightEmission = on || !k.HasOn ? k.Light : (byte)0,
                NeedsSupport = false,
            };
            if (k.Box is { } box) def = def with { Box = box(n) };
            yield return k.Tune is { } tune ? tune(def, n) : def;
        }
    }
}
