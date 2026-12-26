using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>Blöcke der Falltüren und Tore (Regeln in <see cref="Gates"/>, Modelle in Models.Gates.cs, Kacheln in TextureAtlas.Gates.cs).</summary>
public static partial class BlockRegistry
{
    /// <summary>Kacheln ab <see cref="TileGate0"/>: zuerst die Oberflächen, dahinter die Symbole.</summary>
    private const int GateSurfaces = 13, GateIconCount = 5;
    public const int GateTiles = GateSurfaces + GateIconCount;

    /// <summary>Bretter der Falltür: Maserung quer (u) und längs (v), Stirnholz.</summary>
    public static int TileGateBoard => TileGate0;
    public static int TileGateBoardUp => TileGate0 + 1;
    public static int TileGateBoardEnd => TileGate0 + 2;

    /// <summary>Geschmiedetes Eisen (Bänder, Stäbe) und die genietete Platte der Eisenluke.</summary>
    public static int TileGateIron => TileGate0 + 3;
    public static int TileGatePlate => TileGate0 + 4;

    /// <summary>Balken des Fallgatters: Maserung quer und längs.</summary>
    public static int TileGateBeam => TileGate0 + 5;
    public static int TileGateBeamUp => TileGate0 + 6;

    /// <summary>Latten des Flechtzauntors: helles, verwittertes Holz, quer und längs.</summary>
    public static int TileGateRail => TileGate0 + 7;
    public static int TileGateRailUp => TileGate0 + 8;

    /// <summary>Rolltor: Lamelle, lackiertes Blech des Kastens, dunkle Schiene und Gummileiste.</summary>
    public static int TileGateSlat => TileGate0 + 9;
    public static int TileGateCase => TileGate0 + 10;
    public static int TileGateTrack => TileGate0 + 11;
    public static int TileGateRubber => TileGate0 + 12;

    /// <summary>Symbole, in der Reihenfolge von <see cref="GateItemIds"/>.</summary>
    public static int TileGateIcon0 => TileGate0 + GateSurfaces;

    /// <summary>Falltüren und Tore als Gegenstände.</summary>
    public static readonly ushort[] GateItemIds = [BlockIds.WoodHatch, BlockIds.IronHatch, BlockIds.FenceGate, BlockIds.Portcullis, BlockIds.RollGate];

    private static BlockDef[] GateBlocks() =>
    [
        .. GateStates(BlockIds.WoodHatch, Gates.HatchStates, "wood_hatch", "Falltür", TileGateBoardUp, 0, BlockMaterial.Wood, 1.5f),
        .. GateStates(BlockIds.IronHatch, Gates.HatchStates, "iron_hatch", "Eiserne Falltür", TileGatePlate, 1, BlockMaterial.Stone, 7f),
        .. GateStates(BlockIds.FenceGate, Gates.FenceStates, "fence_gate", "Flechtzauntor", TileGateRail, 2, BlockMaterial.Wood, 0.9f),
        .. GateStates(BlockIds.Portcullis, Gates.LiftStates, "portcullis", "Fallgatter", TileGateBeamUp, 3, BlockMaterial.Wood, 4f),
        .. GateStates(BlockIds.RollGate, Gates.LiftStates, "roll_gate", "Rolltor", TileGateSlat, 4, BlockMaterial.Stone, 5f),
    ];

    private static IEnumerable<BlockDef> GateStates(ushort first, int count, string key, string name, int tile, int icon, BlockMaterial material, float hardness) =>
        Enumerable.Range(0, count).Select(i =>
        {
            ushort id = (ushort)(first + i);
            // Ein Hubtor richtet sich im Bild nach seinen Nachbarn (Schienen nur am Rand, Spitzen nur unten), ein Zauntor nach seinem zweiten Flügel
            return new BlockDef(id, i == 0 ? key : $"{key}_{i}", name, !Gates.IsHatch(id) ? RenderKind.Pipe : RenderKind.Model, Gates.SolidBoxes(id).Count > 0, hardness, first, tile, tile, tile)
            {
                Interactable = true, Material = material, ItemTile = TileGateIcon0 + icon, Box = GateFrame(id),
            };
        });

    private static (byte, byte, byte, byte, byte, byte) GateFrame(ushort id)
    {
        var b = Gates.Frame(new ChunkMap(), default, id);
        return (b.X0, b.Y0, b.Z0, b.X1, b.Y1, b.Z1);
    }
}
