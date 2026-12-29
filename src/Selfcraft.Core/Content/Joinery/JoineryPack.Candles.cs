using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kerzenbund (Vintage Story „bunchocandles“): mit einer Kerze in der Hand auf eine stehende Kerze geklickt, stehen zwei bis neun beisammen und leuchten
/// von 8 bis 15. Abgebaut kommen alle Kerzen zurück (<see cref="Items.BlockDrops"/>).
/// </summary>
public sealed partial class JoineryPack
{
    private static IEnumerable<BlockDef> BunchBlocks() => Enumerable.Range(2, Lamps.MaxBunch - 1).Select(n =>
    {
        var spots = Lamps.BunchSpots.Take(n).ToArray();
        byte x0 = (byte)(spots.Min(s => s.X) - 1.4f), x1 = (byte)MathF.Ceiling(spots.Max(s => s.X) + 1.4f);
        byte z0 = (byte)(spots.Min(s => s.Z) - 1.4f), z1 = (byte)MathF.Ceiling(spots.Max(s => s.Z) + 1.4f);
        return new BlockDef(Lamps.Bunch(n), $"candle_bunch_{n}", "Kerzenbund", RenderKind.Model, false, 0.05f, Lamps.Candle,
            BlockRegistry.TileWax, BlockRegistry.TileWax, BlockRegistry.TileWax)
        {
            LightEmission = Lamps.BunchLight(n), NeedsSupport = true, ItemTile = BlockRegistry.TileLampIcon0,
            Box = (x0, 0, z0, x1, (byte)MathF.Ceiling(spots.Max(s => s.Height) + 1.6f), z1),
        };
    });

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) =>
        JoineryIds.IsTallCase(block) ? server.UseTallCase(player, pos, block, sneak) : !sneak && server.UseCandleBunch(player, pos, block);
}
