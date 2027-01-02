using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Bilder der Auflagen für Fenster und Vorschau (<see cref="Overlays"/>): das ganze Muster, auf seinem Grund oder durchsichtig.</summary>
public static class WallArt
{
    /// <summary>Das Muster als RGBA, je Feld <see cref="TextureAtlas.TileSize"/> Pixel breit; <paramref name="ground"/>: Kachel dahinter, −1 durchsichtig.</summary>
    public static byte[] Picture(OverlayLook look, int hue, int ground) => look.Group == OverlayGroup.Parquet ? Laid(look, hue) : Mixed(look.Wide, look.High, (c, r) => Overlays.Tile(look.Image(c, r)), Overlays.HueRgb(hue), ground);

    /// <summary>So viele Felder ist das Bild dieses Musters breit und hoch: beim Parkett so viele, bis es sich wiederholt.</summary>
    public static (int Wide, int High) Size(OverlayLook look) => look.Group != OverlayGroup.Parquet ? (look.Wide, look.High)
        : Parquet.Patterns[look.Number - Parquet.FirstImage].Size is var n ? (n, n) : default;

    private static byte[] Laid(OverlayLook look, int wood)
    {
        const int T = TextureAtlas.TileSize;
        int n = Size(look).Wide, first = Parquet.FirstTile((ParquetPattern)(look.Number - Parquet.FirstImage));
        var data = new byte[n * T * n * T * 4];
        for (int k = 0; k < n * n; k++)
        {
            var tile = ChunkMesher.CoverImage(ChunkMesher.ParquetCode(first + k, wood, 0));
            for (int y = 0; y < T; y++) System.Array.Copy(tile, y * T * 4, data, ((k / n * T + y) * n * T + k % n * T) * 4, T * 4);
        }
        return data;
    }

    /// <summary>Eine Schnitzerei auf dem Holz dieses Stamms.</summary>
    public static byte[] Carving(int pattern, ushort log) =>
        Mixed(1, 1, (_, _) => CarvedLogs.PatternTile(pattern), Overlays.HueRgb(Overlays.NoHue), BlockRegistry.Get(log).TileSide);

    private static byte[] Mixed(int wide, int high, System.Func<int, int, int> tile, (byte R, byte G, byte B) hue, int ground)
    {
        const int T = TextureAtlas.TileSize;
        var data = new byte[wide * T * high * T * 4];
        var under = ground < 0 ? null : TextureAtlas.BuildTileRgba(ground);
        for (int r = 0; r < high; r++)
        for (int c = 0; c < wide; c++)
        {
            var over = TextureAtlas.BuildTileRgba(tile(c, r));
            for (int y = 0; y < T; y++)
            for (int x = 0; x < T; x++)
            {
                int from = (y * T + x) * 4, to = ((r * T + y) * wide * T + c * T + x) * 4, a = over[from + 3];
                for (int k = 0; k < 3; k++)
                {
                    int ink = over[from + k] * (k == 0 ? hue.R : k == 1 ? hue.G : hue.B) / 255;
                    data[to + k] = (byte)(under is null ? ink : (ink * a + under[from + k] * (255 - a)) / 255);
                }
                data[to + 3] = under is null ? (byte)a : (byte)255;
            }
        }
        return data;
    }

    /// <summary>Überschrift je Gruppe im Auswahlfenster.</summary>
    public static string GroupName(OverlayGroup group) => group switch
    {
        OverlayGroup.Cave => "Höhlenmalerei",
        OverlayGroup.Scribble => "Kritzeleien",
        OverlayGroup.Symbol => "Alte Zeichen",
        OverlayGroup.Road => "Straßenmarkierung",
        _ => "",
    };
}
