using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);
using Rgb3 = (double R, double G, double B);

namespace Selfcraft.Core.Meshing;

// Wasserwelt: Kacheln der Riffe, der Tiefe und der Pflanzen auf dem Wasser (Waterlife.Reefs.cs)
public static partial class TextureAtlas
{
    private static Texel? LaterWaterTexel(int k, int x, int y) => k switch
    {
        Waterlife.TileReefRose => ReefTexel(k, x, y, 0.62, 0.24),
        Waterlife.TileReefOchre => ReefTexel(k, x, y, 0.24, 0.6),
        Waterlife.TileReefViolet => ReefTexel(k, x, y, 0.22, 0.2),
        Waterlife.TileVentStone => VentTexel(x, y),
        Waterlife.TilePebbleDrift => Drift(x, y, BlockRegistry.TileGravel, 4, 0.34),
        Waterlife.TileSandDrift => Drift(x, y, BlockRegistry.TileSand, 8, 0.5),
        Waterlife.TileSoftCoral => PolypTree(x, y),
        Waterlife.TileBarnacle => Ribbed(x, y),
        Waterlife.TileTurf => Ribbons(k, x, y, (66, 74, 40), 12, 1.05, 0.34),
        Waterlife.TileClamMantle => Mantle(x, y),
        Waterlife.TileTubeSponge => Pitted(k, x, y, (158, 92, 146), 0.13),
        Waterlife.TileSugarKelp => BroadBlades(x, y),
        Waterlife.TileSeaPen => Feather(x, y),
        Waterlife.TileGlassSponge => GlassMesh(x, y),
        Waterlife.TileDuckweed => Lentils(x, y),
        Waterlife.TilePlantain => SpoonLeaf(x, y),
        Waterlife.TileRoots => HangingRoots(x, y),
        _ => null,
    };

    // Rauschen im Bereich 0..1
    private static double Soft(int seed, double x, double y, int cell) => 0.5 + 0.5 * Value(seed, x, y, cell);
    private static double Cloud(int seed, double x, double y, int largest) => 0.5 + 0.5 * Fbm(seed, x, y, largest);

    /// <summary>
    /// Korallenfels: Krusten in runden Flecken, die aneinander stoßen, dazwischen schmale Schatten, darauf kleine Kelche und Löcher. Alle drei Kacheln malen mit
    /// denselben Farben, nur in anderen Anteilen (<paramref name="rose"/>, <paramref name="ochre"/>, der Rest violett): So gehen die Blöcke ineinander über.
    /// </summary>
    private static Texel ReefTexel(int k, int x, int y, double rose, double ochre) => ReefCrusts(k, x, y, (pick, kind) =>
        pick < rose ? kind < 0.6 ? (150, 104, 94) : (154, 90, 86) : pick < rose + ochre ? kind < 0.6 ? (152, 128, 88) : (134, 120, 82) : kind < 0.6 ? (124, 102, 122) : (110, 108, 126));

    /// <summary>Die Zeichnung dazu; <paramref name="toneOf"/> wählt die Farbe eines Flecks aus zwei Würfen.</summary>
    private static Texel ReefCrusts(int k, int x, int y, System.Func<double, double, Rgb3> toneOf)
    {
        var (d1, d2, id, _, _) = Cells(6600 + k, x + 3 * (Soft(6601 + k, x, y, 8) - 0.5), y + 3 * (Soft(6602 + k, x, y, 8) - 0.5), 8);
        double pick = Hashing.Unit(6603 + k, id, 0, 0), kind = Hashing.Unit(6607 + k, id, 1, 0), seam = d2 - d1, v = (Cloud(6604 + k, x, y, 8) - 0.5) * 44 + WaterGrit(k, x, y, 12);
        var tone = toneOf(pick, kind);
        if (seam < 0.8) return WaterTone(tone, v - 20);
        // Kelche in einem verschobenen Raster, nur auf einem Teil der Flecken
        int cx = (x + (y / 4 & 1) * 2) / 4, cy = y / 4, px = (x + (y / 4 & 1) * 2) % 4, py = y % 4;
        if (Hashing.Unit(6605 + k, cx & 7, cy, 0) < (pick is > 0.2 and < 0.62 ? 0.62 : 0.16))
            v += px is 1 or 2 && py is 1 or 2 ? -30 : px == 0 || py == 0 ? 0 : 20;
        if (Hashing.Unit(6606 + k, x / 2, y / 2, 0) < 0.05) v -= 42;
        return WaterTone(tone, v + (seam < 1.9 ? 10 : 0));
    }

    /// <summary>Schlotgestein: fast schwarzer, poriger Fels mit gelben und rostroten Krusten.</summary>
    private static Texel VentTexel(int x, int y)
    {
        double v = (Cloud(6611, x, y, 8) - 0.5) * 34 + WaterGrit(50, x, y, 14), crust = Cloud(6612, x, y, 16);
        if (Hashing.Unit(6613, x / 2, y / 2, 0) < 0.12) v -= 22;
        return crust > 0.6 ? WaterTone((150, 128, 66), v) : crust > 0.545 ? WaterTone((112, 70, 46), v) : WaterTone((66, 62, 60), v * 0.8);
    }

    /// <summary>
    /// Übergang am Grund: Flecken von Sand oder Kies, durchsichtig dazwischen; sie liegen am Rand der einen Fläche auf der anderen
    /// (<c>ChunkMesher.DriftAt</c>). Die Körner sind die der Nachbarkachel, damit beide ohne Kante ineinander übergehen.
    /// </summary>
    private static Texel Drift(int x, int y, int tile, int size, double share)
    {
        double heap = size == 8 ? Cloud(6621, x, y, 8) : Hashing.Unit(6622, x / 4, y / 4, 0) * 0.6 + Soft(6623, x, y, 4) * 0.4;
        bool grain = Hashing.Unit(6624 + size, x / 2, y / 2, 0) < 0.12;
        return heap > 1 - share || grain ? Drawn(tile, x, y) : Clear;
    }

    private static readonly System.Lazy<Twig[]> SoftTwigs = new(() => Grown(6631, 2, 5, 8.6, 0.8, 0.44, 2.1));

    /// <summary>Weichkoralle: dicke, weiche Äste, an den Enden dicht besetzt mit hellen Polypen.</summary>
    private static Texel PolypTree(int x, int y)
    {
        var (off, at) = Nearest(SoftTwigs.Value, x + 0.5, y + 0.5);
        double rise = (TileSize - y) / (double)TileSize;
        bool polyp = off < 1.6 && at.Level >= 2 && Hashing.Unit(6632, x, y, 0) < 0.55;
        if (off > 0 && !polyp) return Clear;
        return polyp ? WaterTone((158, 112, 92), WaterGrit(52, x, y, 28)) : WaterTone((118 + 14 * rise, 62 + 16 * rise, 58 + 14 * rise), at.Level * 5 - 12 + WaterGrit(52, x, y, 14));
    }

    /// <summary>Schale mit senkrechten Rippen: Seepocken und Riesenmuschel.</summary>
    private static Texel Ribbed(int x, int y)
    {
        double rib = System.Math.Sin((x + 1.5 * Soft(6641, x, y, 8)) * System.Math.Tau / 5.33), ring = Soft(6642, 0, y, 4) - 0.5;
        return WaterTone((176, 168, 150), rib * 17 + ring * 22 + WaterGrit(53, x, y, 14));
    }

    /// <summary>Mantel der Riesenmuschel: blaugrün, mit goldbraunen Bändern und hellen Punkten.</summary>
    private static Texel Mantle(int x, int y)
    {
        double wave = System.Math.Sin((x + 5 * Soft(6651, x, y, 8)) * System.Math.Tau / 16 + y * System.Math.Tau / 32);
        if (Hashing.Unit(6652, x / 2, y / 2, 0) < 0.13) return WaterTone((116, 188, 178), WaterGrit(55, x, y, 20));
        return wave > 0.45 ? WaterTone((130, 112, 62), wave * 14 + WaterGrit(55, x, y, 14)) : WaterTone((40, 104, 122), -wave * 16 + WaterGrit(55, x, y, 14));
    }

    /// <summary>Zuckertang: zwei breite Bänder vom unteren Rand, der Rand gewellt, längs der Mitte gerunzelt.</summary>
    private static Texel BroadBlades(int x, int y)
    {
        double px = x + 0.5, rise = TileSize - y - 0.5;
        for (int i = 0; i < 2; i++)
        {
            double high = 31 - 5 * i, t = rise / high;
            if (t > 1) continue;
            double mid = 9.5 + 13 * i + 2.2 * System.Math.Sin(rise * 0.17 + i * 2.4), dx = px - mid, side = dx < 0 ? 1.7 : 0;
            double wide = 6.3 * System.Math.Pow(System.Math.Sin(System.Math.PI * System.Math.Clamp(0.07 + t * 0.86, 0, 1)), 0.55) + 0.9 * System.Math.Sin(rise * 0.95 + side + i);
            if (t < 0.16) wide = System.Math.Min(wide, 0.9 + t * 14); // unten ein Stiel
            if (System.Math.Abs(dx) > wide) continue;
            double across = System.Math.Abs(dx) / wide, pucker = across < 0.55 ? System.Math.Sin(rise * 1.25) * 11 : 0;
            return WaterTone((136, 108, 48), pucker + (across < 0.12 ? -12 : 0) + (across > 0.82 ? 16 : 0) + 20 * t - 12 - i * 9 + WaterGrit(57, x, y, 9));
        }
        return Clear;
    }

    /// <summary>Seefeder: ein Kiel, von dem beidseits gebogene Äste mit hellen Polypen abstehen.</summary>
    private static Texel Feather(int x, int y)
    {
        double dx = System.Math.Abs(x + 0.5 - 16), t = (y + 0.5) / TileSize;
        if (dx < 1.1) return WaterTone((118, 62, 46), WaterGrit(58, x, y, 14));
        double wide = 14 * System.Math.Pow(System.Math.Sin(System.Math.PI * System.Math.Clamp(t * 0.96 + 0.02, 0, 1)), 0.6), step = (y + dx * 0.75 + 0.03 * dx * dx + 32) % 4;
        if (dx > wide || step > 2.3) return Clear;
        bool polyp = dx > wide - 3.4;
        return polyp ? WaterTone((164, 118, 92), WaterGrit(58, x, y, 22)) : WaterTone((134, 72, 52), 10 - step * 9 + WaterGrit(58, x, y, 12));
    }

    /// <summary>Glasschwamm: ein weißliches Gitter mit offenen Maschen.</summary>
    private static Texel GlassMesh(int x, int y)
    {
        double bend = 0.9 * (Soft(6671, x, y, 8) - 0.5);
        double u = (x + bend + 64) % 5.33, v = (y + bend + 64) % 5.33;
        bool bar = u < 1.9 || v < 1.9, brace = System.Math.Abs(u - v) < 0.8 && ((x / 5 + y / 5) & 1) == 0;
        if (!bar && !brace) return Clear;
        return WaterTone((198, 200, 186), (u < 1.9 && v < 1.9 ? 18 : -8) + WaterGrit(59, x, y, 16));
    }

    /// <summary>Wasserlinsen: ein runder, am Rand lockerer Fleck aus kleinen Blättchen.</summary>
    private static Texel Lentils(int x, int y)
    {
        for (int cy = -1; cy <= 1; cy++)
        for (int cx = -1; cx <= 1; cx++)
        {
            int gx = (x >> 2) + cx, gy = (y >> 2) + cy, wx = gx & 7, wy = gy & 7;
            double far = System.Math.Sqrt((gx - 3.5) * (gx - 3.5) + (gy - 3.5) * (gy - 3.5)); // ein runder Fleck, zum Rand hin locker
            if (gx != wx || gy != wy || Hashing.Unit(6681, wx, wy, 0) > (4.2 - far) * 0.5) continue;
            double at = gx * 4 + 1 + 2.4 * Hashing.Unit(6683, wx, wy, 0), to = gy * 4 + 1 + 2.4 * Hashing.Unit(6683, wx, wy, 1), r = 1.35 + 0.75 * Hashing.Unit(6683, wx, wy, 2);
            double dx = x + 0.5 - at, dy = y + 0.5 - to, d = System.Math.Sqrt(dx * dx + dy * dy);
            if (d > r) continue;
            return WaterTone((112, 138, 56), 20 * (Hashing.Unit(6684, wx, wy, 0) - 0.5) + (d > r - 0.7 ? -10 : 8) + WaterGrit(60, x, y, 10));
        }
        return Clear;
    }

    /// <summary>Gestieltes Blatt des Froschlöffels: unten der Stiel, oben eine breite Spreite mit Bogenadern.</summary>
    private static Texel SpoonLeaf(int x, int y)
    {
        double dx = System.Math.Abs(x + 0.5 - 16), t = (y + 0.5) / 17;
        if (t >= 1) return dx < 1.7 ? WaterTone((118, 136, 74), WaterGrit(61, x, y, 14) - 8) : Clear;
        double wide = 12.5 * System.Math.Pow(System.Math.Sin(System.Math.PI * System.Math.Pow(t, 0.72)), 0.8);
        if (dx > wide + 0.4) return Clear;
        double vein = System.Math.Abs(dx / System.Math.Max(1, wide) * 3 % 1 - 0.5);
        return WaterTone((94, 126, 58), (dx < 0.9 ? 22 : vein < 0.1 ? 12 : 0) - (dx > wide - 1 ? 12 : 0) + 10 * (1 - t) + WaterGrit(61, x, y, 10));
    }

    /// <summary>Wurzeln, die aus einer Uferkante ins Wasser hängen: oben dicht, nach unten einzelne, verzweigte Fäden.</summary>
    private static Texel HangingRoots(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        for (int i = 0; i < 7; i++)
        {
            double u = Hashing.Unit(6691, i, 0, 0), deep = 12 + 20 * Hashing.Unit(6691, i, 1, 0);
            if (py > deep || py < 9 * Hashing.Unit(6691, i, 2, 0)) continue; // jede tritt in anderer Höhe aus der Erde
            double at = (i + 0.5) * TileSize / 7.0 + 2.2 * System.Math.Sin(py * 0.21 + u * 9) + (u - 0.5) * 5 * py / TileSize, half = 1.25 * (1 - py / deep) + 0.45;
            bool hair = (y + i * 3) % 6 == 0 && System.Math.Abs(px - at) < 3.2 && py > 5;
            if (System.Math.Abs(px - at) > half && !hair) continue;
            return WaterTone((76, 60, 43), (hair ? 6 : 0) + 18 * (u - 0.5) + 12 * py / TileSize - 8 + WaterGrit(62, x, y, 12));
        }
        return Clear;
    }
}
