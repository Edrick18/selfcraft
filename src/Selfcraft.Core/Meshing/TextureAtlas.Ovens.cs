using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Öfen: eigene 32er-Kacheln (Bruchstein, Lehmputz, Ziegel, Quader, Eisen, Ruß, Glut, Kupfer und mehr) und die Symbole der Öfen,
/// schräg von vorn aus denselben Quadern gezeichnet wie der Block. Die Kacheln liegen nach Blockpixeln auf den Modellen
/// (Bildzeile = Höhe), deshalb passen die Fugen der Lagen (alle 4 Pixel) zu den Kanten der Quader.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Symbole ab <see cref="BlockRegistry.TileOvIcon0"/>, in dieser Reihenfolge.</summary>
    private static readonly ushort[] OvenIcons =
    [
        BlockIds.Campfire, BlockIds.ClayOven, BlockIds.Smelter, BlockIds.Bloomery, BlockIds.BloomeryChimney, BlockIds.CementationFurnace,
        BlockIds.Forge, BlockIds.CokeOvenDoor, BlockIds.BlastHearth, BlockIds.TapHole, BlockIds.FineryForge, BlockIds.FurnaceHatch, BlockIds.Still,
    ];

    private static bool IsOvenTile(int tile) =>
        tile is >= BlockRegistry.TileOvFoot and < BlockRegistry.TileOvEnd or BlockRegistry.TileForgeTop or BlockRegistry.TileForgeLit;

    /// <summary>Gezeichnete Ofenkacheln (32er-Raster); null für alle anderen.</summary>
    private static (byte R, byte G, byte B, byte A)? OvenTexel(int tile, int px, int py)
    {
        if (!IsOvenTile(tile)) return null;
        if (tile >= BlockRegistry.TileOvIcon0) return OvenIconPixel(tile, px, py);
        double x = px + 0.5, y = py + 0.5;
        int seed = tile * 131;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        if (WallStyle(tile, px, py) is { } wall) return wall; // Mauern, Lehm, Ruß und Ton (TextureAtlas.Style.Wall.cs), hier nur noch fürs 16er-Raster
        switch (tile)
        {
            case BlockRegistry.TileOvIron:
            {
                var cell = Cells(seed, x, y, 8);
                double facet = (Hashing.Unit(seed, cell.Id, 0, 3) - 0.5) * 20 + n * 5;
                if (Hashing.Unit(seed, px, py, 4) < 0.035) facet += 34;
                double rust = System.Math.Clamp((Fbm(seed + 1, x, y, 8) - 0.28) * 2.2, 0, 0.7);
                return Rgb(70 + facet + (118 - 70) * rust, 70 + facet + (74 - 70) * rust, 77 + facet + (46 - 77) * rust);
            }
            case BlockRegistry.TileOvPlate:
            {
                double v = Value(seed, x, y, 4) * 6 + Fbm(seed + 1, x, y, 16) * 8 + n * 4 + (Hashing.Unit(seed, px, py / 3, 5) < 0.05 ? 14 : 0);
                return Rgb(50 + v, 50 + v, 57 + v);
            }
            case BlockRegistry.TileOvGlow:
                return Embers(seed, x, y, n, dark: 0.22);
            case BlockRegistry.TileOvMolten:
            {
                double f = Fbm(seed, x, y, 16) + Value(seed + 3, x, y, 4) * 0.35;
                return f > 0.3 ? Rgb(255, 246 + n * 6, 196 + n * 20)
                    : f > -0.12 ? Rgb(255, 188 + f * 90 + n * 6, 62 + f * 80)
                    : Rgb(240 + n * 8, 120 + f * 40, 26);
            }
            case BlockRegistry.TileOvCoal:
                return Coals(seed, x, y, n, ash: 0.04);
            case BlockRegistry.TileOvCopper:
                return Hammered(seed, px, py, n, (192, 112, 68));
            case BlockRegistry.TileOvCopperDark:
                return Hammered(seed, px, py, n, (136, 78, 52));
            case BlockRegistry.TileOvPebble:
            {
                double v = Fbm(seed, x, y, 8) * 24 + n * 8 - (Hashing.Unit(seed, px, py, 6) < 0.06 ? 24 : 0);
                return Rgb(136 + v, 133 + v, 126 + v);
            }
            case BlockRegistry.TileOvPebbleBrown:
            {
                double v = Fbm(seed, x, y, 8) * 24 + n * 8 - (Hashing.Unit(seed, px, py, 6) < 0.06 ? 24 : 0);
                return Rgb(138 + v, 114 + v, 94 + v);
            }
            case BlockRegistry.TileOvSlag:
            {
                var bubble = Cells(seed + 5, x, y, 8);
                if (bubble.D1 < 1.2 && Hashing.Unit(seed, bubble.Id, 1, 8) < 0.6) return Rgb(14, 12, 14);
                double v = Fbm(seed, x, y, 8) * 16 + n * 5;
                return Value(seed + 2, x, y, 4) > 0.3 ? Rgb(96 + v, 95 + v, 97 + v) : Rgb(68 + v, 58 + v, 53 + v); // glasig
            }
            case BlockRegistry.TileOvSand:
            {
                double v = n * 18 + Fbm(seed, x, y, 8) * 12;
                return Rgb(170 + v, 138 + v, 92 + v);
            }
            case BlockRegistry.TileForgeTop:
                return Coals(seed, x, y, n, ash: 0.18);
            case BlockRegistry.TileForgeLit:
            {
                // die Hitze sitzt in der Mitte, zum Rand hin schwarze Kohlen
                double far = System.Math.Sqrt((x - 16) * (x - 16) + (y - 16) * (y - 16)) / 16;
                return Hashing.Unit(seed, Cells(seed, x, y, 8).Id, 2, 12) < (far - 0.35) * 1.5
                    ? Coals(seed, x, y, n, ash: 0.05)
                    : Embers(seed, x, y, n, dark: 0.46, gap: 164);
            }
            default:
                return null;
        }
    }

    /// <summary>Für das 16er-Raster (Formen flacher Gegenstände, Prüfungen): ein Punkt aus dem 32er-Bild; Symbole deckend, wenn einer deckt.</summary>
    private static (byte R, byte G, byte B, byte A)? OvenCoarse(int tile, int x, int y)
    {
        if (!IsOvenTile(tile)) return null;
        if (tile < BlockRegistry.TileOvIcon0) return OvenTexel(tile, x * 2 + 1, y * 2 + 1);
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var p = OvenIconPixel(tile, x * 2 + dx, y * 2 + dy);
            if (p.A >= 128) return p;
        }
        return Clear;
    }

    // ---------------- Baustoffe ----------------

    /// <summary>Glut: dunkle und helle Kohlen, in den Fugen dazwischen gelbweiße Hitze.</summary>
    private static (byte R, byte G, byte B, byte A) Embers(int seed, double x, double y, double n, double dark, int gap = 204)
    {
        var cell = Cells(seed, x, y, 8);
        if (cell.D2 - cell.D1 < 1.3) return Rgb(255, gap + Fbm(seed + 2, x, y, 8) * 60 + n * 10, gap * 0.4 + n * 20);
        double h = Hashing.Unit(seed, cell.Id, 0, 5);
        double v = n * 9 - cell.D1 * 3;
        if (h < dark) return Rgb(92 + v, 34 + v * 0.6, 26 + v * 0.4);
        return h < 0.68 ? Rgb(226 + v, 92 + v * 1.4, 30) : Rgb(255, 146 + v * 2, 40);
    }

    /// <summary>Holzkohle: kantige schwarze Stücke mit bläulichem Glanz oben links, dazwischen etwas Asche.</summary>
    private static (byte R, byte G, byte B, byte A) Coals(int seed, double x, double y, double n, double ash)
    {
        if (Hashing.Unit(seed, (int)x, (int)y, 11) < ash) return Rgb(128 + n * 16, 122 + n * 16, 114 + n * 16);
        var cell = Cells(seed, x, y, 8);
        if (cell.D2 - cell.D1 < 1.3) return Rgb(12, 10, 10);
        double lit = System.Math.Clamp((cell.Cx - x + (cell.Cy - y)) * 5, -12, 34);
        double v = lit + n * 6 + (Hashing.Unit(seed, cell.Id, 0, 5) - 0.5) * 12;
        return Rgb(42 + v, 40 + v, 44 + v * 1.15);
    }

    /// <summary>Gehämmertes Kupfer: flache Dellen mit Glanzrand, unten hier und da Grünspan.</summary>
    private static (byte R, byte G, byte B, byte A) Hammered(int seed, int px, int py, double n, (int R, int G, int B) metal)
    {
        double x = px + 0.5, y = py + 0.5;
        var cell = Cells(seed, x, y, 8);
        double light = System.Math.Clamp((x - cell.Cx + (y - cell.Cy)) * 5.5, -24, 34) + Fbm(seed + 1, x, y, 16) * 14 + n * 4;
        if (Fbm(seed + 9, x, y, 8) > 0.68 && Hashing.Unit(seed, px, py, 7) < 0.5) return Rgb(92 + light * 0.4, 142 + light * 0.4, 118 + light * 0.4);
        return Rgb(metal.R + light, metal.G + light * 0.85, metal.B + light * 0.65);
    }

    // ---------------- Symbole aus den Ofenmodellen ----------------

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> OvenIconCache = new();

    private static (byte R, byte G, byte B, byte A) OvenIconPixel(int tile, int x, int y) =>
        OvenIconCache.GetOrAdd(tile, DrawOvenIcon)[y * TileSize + x];

    /// <summary>
    /// Zeichnet ein Symbol: die Quader des Ofens schräg von vorn rechts oben gesehen (ein Sehstrahl je Bildpunkt), jede Fläche mit
    /// ihrer Kachel, der Rand unten und rechts dunkel wie bei den Werkzeugsymbolen.
    /// </summary>
    private static (byte R, byte G, byte B, byte A)[] DrawOvenIcon(int tile)
    {
        var boxes = Models.OvenIconShape(OvenIcons[tile - BlockRegistry.TileOvIcon0]);
        var icon = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];

        // Blickrichtung und Bildebene
        var eye = Unit3((0.45f, 0.52f, 0.73f));
        var dir = (X: -eye.X, Y: -eye.Y, Z: -eye.Z);
        var right = Unit3((-dir.Z, 0, dir.X));
        var up = (X: right.Y * dir.Z - right.Z * dir.Y, Y: right.Z * dir.X - right.X * dir.Z, Z: right.X * dir.Y - right.Y * dir.X);

        float left = float.MaxValue, rightMost = float.MinValue, low = float.MaxValue, high = float.MinValue;
        foreach (var b in boxes)
            for (int c = 0; c < 8; c++)
            {
                var p = Models.RotatePoint(b, (c & 1) == 0 ? b.X0 : b.X1, (c & 2) == 0 ? b.Y0 : b.Y1, (c & 4) == 0 ? b.Z0 : b.Z1);
                float h = p.X * right.X + p.Y * right.Y + p.Z * right.Z, v = p.X * up.X + p.Y * up.Y + p.Z * up.Z;
                left = System.MathF.Min(left, h); rightMost = System.MathF.Max(rightMost, h);
                low = System.MathF.Min(low, v); high = System.MathF.Max(high, v);
            }
        float scale = (TileSize - 1) / System.MathF.Max(rightMost - left, high - low);
        float midH = (left + rightMost) / 2, midV = (low + high) / 2;

        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            float h = midH + (x + 0.5f - TileSize / 2f) / scale, v = midV - (y + 0.5f - TileSize / 2f) / scale;
            var origin = (X: right.X * h + up.X * v + eye.X * 100, Y: right.Y * h + up.Y * v + eye.Y * 100, Z: right.Z * h + up.Z * v + eye.Z * 100);
            float nearest = float.MaxValue;
            icon[y * TileSize + x] = Clear;
            foreach (var b in boxes)
                if (!b.Cross && Models.Hit(b, origin, dir) is { } hit && hit.Distance < nearest)
                {
                    nearest = hit.Distance;
                    var color = Drawn(hit.Tile, Wrap((int)System.MathF.Floor(hit.U * TileSize), TileSize),
                        Wrap((int)System.MathF.Floor(hit.V * TileSize), TileSize));
                    float light = Models.TileGlows(hit.Tile) ? 1.05f : hit.Normal.Y > 0.7f ? 1.14f : System.MathF.Abs(hit.Normal.Z) > 0.7f ? 0.96f : 0.68f;
                    icon[y * TileSize + x] = Rgb(color.R * light, color.G * light, color.B * light);
                }
        }

        var rim = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];
        bool Empty(int x, int y) => x < 0 || y < 0 || x >= TileSize || y >= TileSize || icon[y * TileSize + x].A == 0;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            var c = icon[y * TileSize + x];
            double light = Empty(x + 1, y) || Empty(x, y + 1) ? 0.6 : Empty(x - 1, y) || Empty(x, y - 1) ? 1.2 : 1;
            rim[y * TileSize + x] = c.A == 0 ? Clear : Rgb(c.R * light, c.G * light, c.B * light);
        }
        return rim;
    }

    private static (float X, float Y, float Z) Unit3((float X, float Y, float Z) v)
    {
        float l = System.MathF.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
        return (v.X / l, v.Y / l, v.Z / l);
    }
}
