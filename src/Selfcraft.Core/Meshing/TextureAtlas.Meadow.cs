using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);
using Tone3 = (int R, int G, int B);

namespace Selfcraft.Core.Meshing;

// Kacheln der Gruppe Wiese (World/Meadow.cs): Kräuter (TextureAtlas.Herbs.cs), Streu des Waldbodens und Farbflächen
public static partial class TextureAtlas
{
    /// <summary>Kachel der Gruppe in voller Feinheit, null für alle anderen.</summary>
    private static Texel? MeadowTexel(int tile, int x, int y)
    {
        if (!Meadow.IsTile(tile)) return null;
        int k = tile - BlockRegistry.TileMeadow0;
        return k < Meadow.TileFloor ? HerbPlantTexel(k - Meadow.TileHerb, x, y)
            : k < Meadow.TileSwatch ? FloorTiles.GetOrAdd(k - Meadow.TileFloor, DrawFloor)[(y & 31) * TileSize + (x & 31)]
            : k >= Meadow.TileCrowbar ? CrowbarIcon(k - Meadow.TileCrowbar, x, y)
            : TintTexel((Tint)((k - Meadow.TileSwatch) % (Meadow.Tints / 2)), k - Meadow.TileSwatch >= Meadow.Tints / 2, x, y);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte[]> CrowbarIcons = new();

    /// <summary>Symbol einer Brechstange, wie bei den übrigen Werkzeugen aus ihrem Körper gezeichnet.</summary>
    private static Texel CrowbarIcon(int index, int x, int y)
    {
        var rgba = CrowbarIcons.GetOrAdd(index, i => ToolIconRgba((ushort)(Items.Crowbars.First + i), 0));
        int at = ((y & 31) * TileSize + (x & 31)) * 4;
        return (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]);
    }

    // ---------------- Farbflächen ----------------

    private static readonly Tone3[] TintColors =
    [
        (238, 238, 228), (246, 214, 58), (248, 178, 36), (240, 134, 28), (204, 48, 34), (230, 138, 182), (236, 200, 214), (206, 84, 154), (146, 92, 116), (142, 88, 192),
        (186, 160, 216), (152, 124, 204), (104, 92, 206), (62, 98, 222), (164, 186, 236), (118, 160, 240), (214, 226, 178), (198, 176, 112),
        (88, 142, 66), (110, 176, 70), (70, 106, 62), (136, 156, 128), (184, 192, 166), (78, 112, 88), (112, 148, 78), (146, 104, 84), (118, 90, 66), (190, 164, 116), (134, 134, 82),
        (244, 222, 128), (246, 230, 156), (222, 212, 120), (246, 238, 214), (224, 226, 196), (112, 54, 38), (128, 66, 50), (230, 214, 176), (96, 34, 60), (104, 112, 58),
    ];

    private static Texel TintTexel(Tint tint, bool dried, int x, int y)
    {
        var (r, g, b) = TintColors[(int)tint];
        if (dried) // trocken: blasser und bräunlich, die Art bleibt an der Farbe zu erkennen
        {
            double grey = (r * 0.3 + g * 0.59 + b * 0.11) * 0.86;
            (r, g, b) = ((int)(r * 0.42 + grey * 0.34 + 164 * 0.24), (int)(g * 0.42 + grey * 0.34 + 136 * 0.24), (int)(b * 0.42 + grey * 0.34 + 78 * 0.24));
        }
        double grain = (Hashing.Unit(9650 + (int)tint, x, y, 0) - 0.5) * 16 + (Hashing.Unit(9651 + (int)tint, x / 4, y / 4, 0) - 0.5) * 12;
        return Rgb(r + grain, g + grain, b + grain);
    }

    // ---------------- Waldboden ----------------

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Texel[]> FloorTiles = new();

    /// <summary>So viele Blätter oder Nadelbüschel liegen je Dichte auf einer Kachel; die dichtere enthält immer die dünnere.</summary>
    private static readonly int[] LeafCounts = [9, 22, 46, 96], NeedleCounts = [26, 64, 140, 300];

    private static readonly Tone3[] LitterLeaves = [(113, 89, 63), (97, 74, 54), (129, 104, 72), (83, 66, 51), (140, 111, 73), (102, 72, 53), (123, 104, 81)];

    private static readonly Tone3[] LitterNeedles = [(113, 87, 67), (94, 71, 54), (127, 102, 78), (81, 62, 50), (109, 91, 71)];

    /// <summary>0–3 Laub, 4–7 Nadeln, 8 und 9 der Rand von beidem oben an einer hohen Kante.</summary>
    private static Texel[] DrawFloor(int k)
    {
        var px = new Texel[TileSize * TileSize];
        bool needles = k is >= 4 and < 8 or 9;
        int density = k >= 8 ? 3 : k % 4;
        if (density >= 2) // unter dichter Streu liegt dunkler Mulm
            for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
                if (Fbm(9670, x + 0.5, y + 0.5, 8) * 0.5 + 0.5 is var damp && damp < (density == 3 ? 0.92 : 0.46))
                    px[y * TileSize + x] = WfTone(needles ? (80, 63, 50) : (77, 62, 48), (Hashing.Unit(9671, x, y, 0) - 0.5) * 20);
        int count = (needles ? NeedleCounts : LeafCounts)[density];
        for (int i = 0; i < count; i++)
        {
            double cx = Hashing.Unit(9672, i, needles ? 1 : 0, 0) * 32, cy = Hashing.Unit(9672, i, needles ? 1 : 0, 1) * 32, turn = Hashing.Unit(9672, i, needles ? 1 : 0, 2) * System.Math.Tau;
            double size = Hashing.Unit(9672, i, needles ? 1 : 0, 3);
            if (needles) Needle(cx, cy, turn, 2.4 + size * 2.4, LitterNeedles[i % LitterNeedles.Length]);
            else Leaf(cx, cy, turn, 1.9 + size * 1.3, LitterLeaves[i % LitterLeaves.Length]);
        }
        if (k >= 8) // nur ein ausgefranster Streifen an der Oberkante
            for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
                if (y > 3 + Hashing.Unit(9673, x / 2, 0, 0) * 5) px[y * TileSize + x] = default;
        return px;

        void Put(int x, int y, Texel t) => px[(y & 31) * TileSize + (x & 31)] = t;

        void Leaf(double cx, double cy, double turn, double len, Tone3 color)
        {
            double cos = System.Math.Cos(turn), sin = System.Math.Sin(turn), wide = len * 0.62;
            for (int y = (int)(cy - len - 1); y <= cy + len + 1; y++)
            for (int x = (int)(cx - len - 1); x <= cx + len + 1; x++)
            {
                double ox = x + 0.5 - cx, oy = y + 0.5 - cy, u = ox * cos + oy * sin, v = -ox * sin + oy * cos;
                double edge = u * u / (len * len) + v * v / (wide * wide);
                if (edge > 1) continue;
                // Rippe hell, eine Hälfte im Schatten, dunkler Rand: so liegt jedes Blatt einzeln da
                Put(x, y, WfTone(color, System.Math.Abs(v) < 0.4 ? 24 : (v > 0 ? -10 : 8) - (edge > 0.7 && v > 0 ? 22 : 0)));
            }
        }

        void Needle(double cx, double cy, double turn, double len, Tone3 color)
        {
            double dx = System.Math.Cos(turn), dy = System.Math.Sin(turn), fork = turn + 0.35;
            for (double t = 0; t <= len; t += 0.5)
            {
                Put((int)System.Math.Floor(cx + dx * t), (int)System.Math.Floor(cy + dy * t), WfTone(color, 14 - t * 6));
                if (t <= len * 0.8) Put((int)System.Math.Floor(cx + System.Math.Cos(fork) * t), (int)System.Math.Floor(cy + System.Math.Sin(fork) * t), WfTone(color, -4 - t * 4)); // Nadeln sitzen zu zweit
            }
        }
    }
}
