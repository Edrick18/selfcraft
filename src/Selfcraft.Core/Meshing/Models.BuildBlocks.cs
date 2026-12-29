using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class Models
{
    /// <summary>Glashalbblock: eine Glasplatte in halber Blockdicke; was <see cref="Shapes.GlassMask"/> nennt, fällt weg.</summary>
    private static List<ModelBox> GlassSlabForm(ushort id, int mask)
    {
        var (x0, y0, z0, x1, y1, z1) = Shapes.SideOf(id) switch
        {
            0 => (0, 0, 0, 16, 8, 16), 1 => (0, 8, 0, 16, 16, 16), 2 => (0, 0, 0, 16, 16, 8),
            3 => (8, 0, 0, 16, 16, 16), 4 => (0, 0, 8, 16, 16, 16), _ => (0, 0, 0, 8, 16, 16),
        };
        return [new ModelBox(x0, y0, z0, x1, y1, z1, BlockRegistry.Get(id).TileSide, Hide: Hidden(mask & 63))];
    }

    /// <summary>
    /// Eckstamm (Vintage Story: log-quad-corner): unten läuft ein halber Stamm nach Süden aus der Wand, oben einer nach Osten, und beide
    /// stehen an ihrer Seite zwei Pixel über. An den Enden sieht man das Stirnholz der Viertel.
    /// </summary>
    private static List<ModelBox> CornerForm(ushort id)
    {
        int wood = TimberworkPack.CornerWood(id), bare = TimberworkPack.CornerDebarked(id) ? 1 : 0;
        int upright = BuildBlocks.SideTile(wood, bare), laid = BuildBlocks.LaidTile(wood, bare), end = BuildBlocks.EndTile(wood, bare);
        List<ModelBox> parts =
        [
            new(0, 0, 0, 16, 8, 18, laid, EndTile: end, TopTile: upright),
            new(0, 8, 0, 18, 16, 16, laid, EndTile: end, TopTile: laid),
        ];
        return Swing(TimberworkPack.CornerFacing(id), parts);
    }
}
