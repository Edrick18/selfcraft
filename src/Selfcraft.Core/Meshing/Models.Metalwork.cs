using Selfcraft.Core.Items;
using Stuff = Selfcraft.Core.Items.Metal; // hier gibt es schon eine Methode Metal

namespace Selfcraft.Core.Meshing;

// Formen der Gruppe Metall: der Metallbruch (Items/MetalItems.Scrap.cs)
public static partial class Models
{
    /// <summary>
    /// Vorderseite der Schilde aus Meteoreisen, Silber und Gold: Winkel übereinander, die nach oben zeigen, Strahlen vom Buckel zum Rand, ein geperlter
    /// Rand mit Sonnenkranz. Kachel und wie weit die Zelle vorsteht.
    /// </summary>
    private static (int Tile, float Z) LaterShieldCell(ShieldInfo s, float x, float y, int i, int j, bool rim, bool nextToRim, int plate, int light)
    {
        float d = MathF.Sqrt(x * x + y * y);
        float turn = MathF.Atan2(y, x) * 4 / MathF.PI; // Achtelkreise
        switch (s.Metal)
        {
            case Stuff.MeteoricIron:
            {
                if (rim) return (plate, 0.95f);
                if (d < 1.6f) return (light, 1.3f); // Buckel
                return (int)MathF.Floor(MathF.Abs(x) - y + 40) % 5 < 2 ? (light, 0.85f) : (plate, 0.45f);
            }
            case Stuff.Silver:
                if (rim) return (light, 0.9f);
                if (nextToRim) return (plate, 0.4f);
                return MathF.Abs(turn - MathF.Round(turn)) < (d > 4 ? 0.2f : 0.28f) ? (light, 0.85f) : (plate, 0.5f);
            default: // Gold
                if (rim) return (i + j) % 2 == 0 ? (light, 1.3f) : (plate, 0.85f);
                if (nextToRim) return (plate, 0.45f);
                bool ray = d > 3 && MathF.Abs(turn + 0.5f - MathF.Round(turn + 0.5f)) < 0.22f;
                return d is >= 2.4f and < 3.3f || ray ? (light, 0.95f) : (plate, 0.5f);
        }
    }

    /// <summary>Lage, Maß und Drehung der Stücke eines Häufchens: abgeschrotete Ecken, Streifen und Schnipsel.</summary>
    private static readonly (float X, float Y, float Z, float Wide, float High, float Deep, float Turn, float Tilt)[] BitPieces =
    [
        (5.4f, 5.0f, 6.2f, 3.4f, 1.3f, 2.2f, 18, 0), (9.6f, 5.0f, 6.4f, 2.6f, 1.6f, 2.6f, -34, 0), (7.4f, 5.0f, 9.6f, 3.8f, 1.1f, 1.7f, 62, 0), (11.2f, 5.0f, 9.4f, 2.1f, 1.4f, 2.0f, 12, 0),
        (4.6f, 5.0f, 9.8f, 1.8f, 1.2f, 1.8f, -20, 0), (7.6f, 6.4f, 7.4f, 3.2f, 1.1f, 2.0f, -52, 9), (9.4f, 6.3f, 8.8f, 2.2f, 1.0f, 1.8f, 30, -12), (8.0f, 5.0f, 4.4f, 1.9f, 0.9f, 1.4f, 44, 0),
    ];

    /// <summary>
    /// Ein Häufchen Metallbruch: kantige Stücke in der Farbe des Metalls, die Schnittkanten blank. Metalle ohne Werkzeug nehmen beide Flächen von ihrem Barren.
    /// </summary>
    private static List<ModelBox>? BuildBits(ushort id)
    {
        if (MetalItems.BitsMetal(id) is not { } metal) return null;
        int face, cut;
        if (ToolMaterials.Find(metal) is not null) (face, cut) = (ToolMaterials.SurfaceTile(metal), ToolMaterials.EdgeTile(metal));
        else if (ItemForm(Metals.Ingot(metal)) is not { Count: > 0 } ingot) face = cut = MetalItems.IngotTile(metal);
        else
        {
            face = ingot[0].Tile;
            cut = ingot.Select(b => b.TopTile).Concat(ingot.Select(b => b.Tile)).FirstOrDefault(t => t >= 0 && t != face, face);
        }
        var list = new List<ModelBox>();
        int n = 0;
        foreach (var (x, y, z, wide, high, deep, turn, tilt) in BitPieces)
        {
            ModelBox Part(float x0, float y0, float z0, float x1, float y1, float z1, int tile) =>
                new(x + x0, y + y0, z + z0, x + x1, y + y1, z + z1, tile, RotY: turn, RotZ: tilt, Ox: x, Oy: y, Oz: z);
            float w = wide / 2, d = deep / 2;
            list.Add(Part(-w, 0, -d, w, high, d, face));
            // eine Schnittfläche je Stück, abwechselnd vorn und seitlich, dazu ein stehengebliebener Grat
            if (n++ % 2 == 0) list.Add(Part(-w - 0.12f, 0.12f, -d + 0.1f, -w + 0.05f, high - 0.1f, d - 0.1f, cut));
            else list.Add(Part(-w + 0.1f, 0.12f, d - 0.05f, w - 0.1f, high - 0.1f, d + 0.12f, cut));
            list.Add(Part(-w * 0.6f, high - 0.05f, -d * 0.5f, w * 0.7f, high + 0.12f, -d * 0.5f + 0.35f, cut));
        }
        return list;
    }
}
