using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>Blöcke der Zäune und Zauntore (Regeln in <see cref="Fences"/> und <see cref="Gates"/>, Modelle in Models.Fences.cs; keine eigenen Kacheln).</summary>
public static partial class BlockRegistry
{
    private static IEnumerable<BlockDef> FenceBlocks(BlockDef[] all, BlockDef gap)
    {
        // Holzart: Kürzel aus dem Bretterblock („birch_planks“ → „birch“), Name aus der Liste der Bauteile („Birkenholz“)
        (string Key, string Name, int Tile) Wood(int w)
        {
            ushort planks = Trees.AllPlanks.ElementAt(w);
            return (w == 0 ? "oak" : all[planks].Key.Replace("_planks", ""), Shapes.Materials.First(m => m.Block == planks).Name, all[planks].TileSide);
        }
        static BlockDef Fence(ushort id, string key, string name, int tile, BlockMaterial material, float hardness) =>
            new(id, key, name, RenderKind.Pipe, true, hardness, id, tile, tile, tile) { Material = material, Box = (1, 0, 1, 15, 16, 15) };

        (string Key, string Name, int Tile)[] woods = [.. Enumerable.Range(0, Fences.BoardWoods).Select(Wood)];

        for (int w = 0; w < Fences.BoardWoods; w++)
            yield return Fence((ushort)(BlockIds.BoardFence + w), $"board_fence_{woods[w].Key}", $"Bretterzaun aus {woods[w].Name}", woods[w].Tile, BlockMaterial.Wood, 1);
        for (int w = 0; w < Fences.RoughWoods; w++)
            yield return Fence((ushort)(BlockIds.RoughFence + w), $"rough_fence_{woods[w].Key}", $"Grober Zaun aus {woods[w].Name}", woods[w].Tile, BlockMaterial.Wood, 1.2f);
        yield return Fence(BlockIds.BambooFence, "bamboo_fence", "Bambuszaun", TileBrownBambooSide, BlockMaterial.Wood, 0.7f);
        yield return Fence(BlockIds.StoneFence, "stone_fence", "Steinzaun", TileDryStoneWall, BlockMaterial.Stone, 1.5f);
        yield return Fence(BlockIds.IronFence, "iron_fence", "Eisenzaun", TileGateIron, BlockMaterial.Stone, 5);
        for (int i = BlockIds.FencesEnd; i < BlockIds.FenceGateRight; i++) yield return gap;

        foreach (var d in FenceGateStates(BlockIds.FenceGateRight, Gates.FenceStates, 8, "fence_gate", "Flechtzauntor", TileGateRail, BlockMaterial.Wood, 0.9f))
            yield return d with { ItemTile = TileGateIcon0 + 2 };
        for (int w = 0; w < Fences.BoardWoods; w++)
            foreach (var d in FenceGateStates((ushort)(BlockIds.BoardGate + w * Gates.FenceGateStates), Gates.FenceGateStates, 0, $"board_gate_{woods[w].Key}", $"Zauntor aus {woods[w].Name}", woods[w].Tile, BlockMaterial.Wood, 1))
                yield return d;
        for (int w = 0; w < Fences.RoughWoods; w++)
            foreach (var d in FenceGateStates((ushort)(BlockIds.RoughGate + w * Gates.FenceGateStates), Gates.FenceGateStates, 0, $"rough_gate_{woods[w].Key}", $"Grobes Zauntor aus {woods[w].Name}", woods[w].Tile, BlockMaterial.Wood, 1.2f))
                yield return d;
        foreach (var d in FenceGateStates(BlockIds.BambooGate, Gates.FenceGateStates, 0, "bamboo_gate", "Bambuszauntor", TileBrownBambooSide, BlockMaterial.Wood, 0.7f)) yield return d;
        foreach (var d in FenceGateStates(BlockIds.IronGate, Gates.FenceGateStates, 0, "iron_gate", "Eisenzauntor", TileGateIron, BlockMaterial.Stone, 5)) yield return d;
    }

    /// <summary>Zustände eines Zauntors; <paramref name="state"/> ist der des ersten (beim Flechtzauntor stehen hier nur die mit der Angel rechts).</summary>
    internal static IEnumerable<BlockDef> FenceGateStates(ushort first, int count, int state, string key, string name, int tile, BlockMaterial material, float hardness) =>
        Enumerable.Range(0, count).Select(i =>
        {
            ushort id = (ushort)(first + i);
            return new BlockDef(id, state + i == 0 ? key : $"{key}_{state + i}", name, RenderKind.Pipe, Gates.SolidBoxes(id).Count > 0, hardness, Gates.ItemOf(id), tile, tile, tile)
            {
                Interactable = true, Material = material, Box = GateFrame(id),
            };
        });
}
