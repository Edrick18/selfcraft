using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.EpochTiles;

namespace Selfcraft.Core.Content;

/// <summary>Paket Epochs: die Blöcke (Gummiförderband, Induktionsherd).</summary>
public sealed partial class EpochPack
{
    public override IEnumerable<BlockDef> Blocks()
    {
        // nicht über BeltKind.Rubber: Wer die Sorte als Erstes anfasst, legt damit erst die Blöcke an, und sie wäre hier noch leer
        const string name0 = BeltKind.RubberName;
        int belt = T.Tile(T.Belt), edge = T.Tile(T.BeltEdge), icon = T.Icon(EpochIds.RubberBelt);
        (ushort First, string Key, string Name)[] lanes =
        [
            (EpochIds.RubberBelt, "rubber_belt", name0), (EpochIds.RubberRoller, "steel_roller", BeltKind.RubberRollerName),
            (EpochIds.RubberUp, "rubber_belt_up", $"{name0} (steigend)"), (EpochIds.RubberDown, "rubber_belt_down", $"{name0} (fallend)"),
        ];
        foreach (var (first, key, name) in lanes)
            for (int f = 0; f < 4; f++)
            {
                bool roller = first == EpochIds.RubberRoller;
                var def = new BlockDef((ushort)(first + f), f == 0 ? key : $"{key}_{f}", name, RenderKind.Model, true, 1.2f, roller ? first : EpochIds.RubberBelt, belt, edge, edge)
                    { Material = BlockMaterial.Stone, ItemTile = roller ? T.Icon(EpochIds.RubberRoller) : icon };
                yield return first is EpochIds.RubberUp or EpochIds.RubberDown ? def : def with { Box = (0, 0, 0, 16, (byte)Belt.SurfacePx, 16) };
            }

        int steel = T.Tile(T.Brushed);
        for (int n = 0; n < 8; n++)
            yield return new BlockDef((ushort)(EpochIds.Induction + n), n == 0 ? Stoves.InductionKey : $"{Stoves.InductionKey}_{n}", n < 4 ? "Induktionsherd" : "Induktionsherd (an)",
                RenderKind.Model, true, 1.6f, EpochIds.Induction, steel, steel, steel)
                { Interactable = true, NeedsSupport = true, Material = BlockMaterial.Stone, ItemTile = T.Icon(EpochIds.Induction) };
    }
}
