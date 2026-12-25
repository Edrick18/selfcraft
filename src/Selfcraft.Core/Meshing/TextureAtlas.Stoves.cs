using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kochherde: die Symbole (<see cref="BlockRegistry.TileStoveIcon0"/>, aus den kalten Modellen) und die Werkstoffkacheln der Modelle
/// (<see cref="BlockRegistry.TileStove0"/> und dahinter): Lehmbewurf mit Stroh, Gussbronze, Ziegel, Klinker, Stahlblech, grüne
/// Ofenkachel, Feldstein in Kalkmörtel, Schmiedeeisen, Gusseisen, Messing, blanker Stahl, Email, Herdplatte, Eiche, dunkle Bronze und
/// roter Lack. Die Kacheln liegen nach Blockpixeln auf den Modellen (Bildzeile = Höhe).
/// </summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> StoveIcons = new();

    private static bool IsStoveTile(int tile) => tile >= BlockRegistry.TileStoveIcon0 && tile < BlockRegistry.TileStove0 + BlockRegistry.StoveTiles;

    private static (byte R, byte G, byte B, byte A)? StoveTexel(int tile, int x, int y)
    {
        if (!IsStoveTile(tile)) return null;
        if (tile < BlockRegistry.TileStove0) return StoveIcons.GetOrAdd(tile, DrawStoveIcon)[y * TileSize + x];
        int seed = tile * 4111;
        double px = x + 0.5, py = y + 0.5;
        double n = Hashing.Unit(seed, x, y, 1) * 2 - 1;
        if (WallStyle(tile, x, y) is { } wall) return wall; // Lehmbewurf, Ziegel, Klinker, Feldstein (TextureAtlas.Style.Wall.cs), hier nur noch fürs 16er-Raster
        switch (tile - BlockRegistry.TileStove0)
        {
            case 1: // Gussbronze, golden angelaufen
                return Bronze(seed, x, y, n, (188, 122, 60));
            case 4: // Stahlblech: blaugrau poliert, schräger Glanz
            {
                int d = (x + y) % 32;
                double light = n * 3 + Value(seed, px, py, 16) * 9 + (d is >= 6 and < 10 ? 16 : d is >= 10 and < 12 ? 7 : 0);
                return Rgb(80 + light, 92 + light, 112 + light);
            }
            case 5: // Ofenkachel: tiefgrüne Glasur, Fase und Buckel, schmale helle Fugen
                return Glaze(seed, x, y, n);
            case 7: // Schmiedeeisen: blauschwarz, Hammerfacetten, etwas Rost
            {
                var cell = Cells(seed, px, py, 8);
                double light = System.Math.Clamp((px - cell.Cx + (py - cell.Cy)) * 4.6, -16, 24) + n * 4;
                if (cell.D2 - cell.D1 < 0.8) light -= 12;
                if (Hashing.Unit(seed, x, y, 3) < 0.03) light += 42;
                double rust = System.Math.Clamp((Fbm(seed + 1, px, py, 8) - 0.42) * 2.4, 0, 0.75);
                return Rgb(62 + light + 60 * rust, 65 + light + 14 * rust, 76 + light - 28 * rust);
            }
            case 8: // Gusseisen: fast schwarz, körnig, matte Glanzbahn
            {
                double light = n * 6 + Fbm(seed, px, py, 8) * 8 + (x % 16 is 4 or 5 ? 16 : x % 16 is 3 or 6 ? 8 : 0);
                if (Hashing.Unit(seed, x, y, 3) < 0.05) light -= 14;
                return Rgb(46 + light, 45 + light, 50 + light);
            }
            case 9: // Messing
            {
                double light = n * 8 + Fbm(seed, px, py, 8) * 22 + ((x - y + 64) % 16 < 3 ? 22 : 0);
                return Rgb(196 + light, 158 + light * 0.9, 70 + light * 0.6);
            }
            case 10: // blanker Stahl: waagrechte Glanzlinien
            {
                double light = n * 5 + Value(seed, px, py, 8) * 8 + (y % 8 == 1 ? 34 : y % 8 == 2 ? 18 : y % 8 == 5 ? -26 : 0);
                return Rgb(170 + light, 177 + light, 188 + light);
            }
            case 11: // Email: cremeweiß mit Glanzpunkten und wenigen Abplatzern
            {
                if (Hashing.Unit(seed, x / 2, y / 2, 9) < 0.012) return Rgb(52, 56, 68);
                double light = n * 3 + Fbm(seed, px, py, 16) * 8 + ((x * 2 + y) % 23 < 3 ? 16 : 0);
                return Rgb(226 + light, 217 + light, 190 + light);
            }
            case 12: // Herdplatte: geschliffenes Eisen, blank gescheuert in Flecken
            {
                double light = n * 4 + Hashing.Unit(seed, x / 5, y, 4) * 12 + System.Math.Max(0, Fbm(seed, px, py, 16)) * 30;
                return Rgb(62 + light, 62 + light, 68 + light);
            }
            case 13: // Eiche, geräuchert: senkrechte Maserung mit Ästen
            {
                double wave = System.Math.Sin(y * 0.22) * 1.2 + Value(seed, px, py, 8) * 1.4;
                int line = ((int)System.Math.Floor(x + wave + 64)) % 5;
                double kx = (x - 9) / 2.0, ky = (y - 21) / 3.6;
                if (kx * kx + ky * ky < 1) return Rgb(62 + n * 6, 38 + n * 5, 22 + n * 4);
                var (r, g, b) = line switch { 0 => (80.0, 50.0, 28.0), 1 => (112.0, 74.0, 42.0), 3 => (150.0, 106.0, 62.0), _ => (128.0, 86.0, 50.0) };
                return Rgb(r + n * 7, g + n * 6, b + n * 5);
            }
            case 14: // dunkle Bronze: Beschläge und Ringe
                return Bronze(seed, x, y, n, (118, 76, 38));
            case 15: // roter Lack: Ventilrad und Marken
            {
                double light = n * 5 + Value(seed, px, py, 8) * 10 + ((x + y) % 16 < 3 ? 30 : 0);
                return Rgb(170 + light, 40 + light * 0.6, 32 + light * 0.5);
            }
            default:
                return Rgb(128 + n * 8, 128 + n * 8, 128 + n * 8);
        }
    }

    /// <summary>
    /// Grüne Ofenkachel, 8 × 8 Punkte (4 Blockpixel). Das Raster ist so verschoben, dass an den Herden ganze Kacheln sitzen: Fugen bei
    /// x bzw. z = 2, 6, 10, 14 und bei y = 1, 5, 9. Fase oben links hell, unten rechts dunkel, in der Mitte ein Buckel mit Glanzpunkt.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) Glaze(int seed, int x, int y, double n)
    {
        int lx = (x + 4) % 8, ly = (y + 2) % 8;
        if (lx == 0 || ly == 0) return Rgb(140 + n * 8, 133 + n * 8, 116 + n * 6);
        double light = n * 4 + Value(seed, x + 0.5, y + 0.5, 8) * 9 + (Hashing.Unit(seed, (x + 4) / 8, (y + 2) / 8, 5) - 0.5) * 16;
        if (ly == 1 || lx == 1) light += 20;
        else if (ly == 7 || lx == 7) light -= 18;
        else if (lx is >= 3 and <= 5 && ly is >= 3 and <= 5) light += lx == 3 && ly == 3 ? 46 : 9;
        else light -= 8;
        light += Grain(seed, x, y) * 0.5; // Glasur, fleckig geflossen
        return Rgb(82 + light * 0.8, 112 + light, 90 + light * 0.85);
    }

    /// <summary>Gegossene Bronze: warmer Goldton mit schrägem Glanzband, blanken Kerben und wenig Grünspan.</summary>
    private static (byte R, byte G, byte B, byte A) Bronze(int seed, int x, int y, double n, (int R, int G, int B) metal)
    {
        double px = x + 0.5, py = y + 0.5;
        double light = n * 5 + Fbm(seed, px, py, 8) * 10 + System.Math.Sin((x + y) * System.Math.PI / 16) * 16 + Value(seed + 5, px, py, 4) * 6;
        if (Hashing.Unit(seed, x, y, 3) < 0.025) light -= 30;
        if (Hashing.Unit(seed, x, y, 4) < 0.02) light += 46;
        double mix = System.Math.Clamp((Fbm(seed + 9, px, py, 8) - 0.5) * 3, 0, 0.55);
        return Rgb(metal.R + (96 - metal.R) * mix + light, metal.G + (128 - metal.G) * mix + light * 0.92,
            metal.B + (92 - metal.B) * mix + light * 0.55);
    }

    /// <summary>Für das 16er-Raster: deckend, wenn einer der vier feinen Punkte deckt.</summary>
    private static (byte R, byte G, byte B, byte A)? StoveCoarse(int tile, int x, int y)
    {
        if (!IsStoveTile(tile)) return null;
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var p = StoveTexel(tile, x * 2 + dx, y * 2 + dy)!.Value;
            if (p.A >= 128) return p;
        }
        return Clear;
    }

    /// <summary>Symbol eines Herds: sein kaltes Modell schräg von vorn rechts oben.</summary>
    private static (byte R, byte G, byte B, byte A)[] DrawStoveIcon(int tile) =>
        // es gibt mehr Symbolplätze als Herde: die übrigen zeigen den letzten, damit keine Kachel leer bleibt
        DrawRayIcon(Models.Block(Stoves.Kinds[System.Math.Min(tile - BlockRegistry.TileStoveIcon0, Stoves.Kinds.Length - 1)].First)!,
            (0.5f, 0.55f, 0.67f), 0.95f);

    /// <summary>
    /// Ein Modell als Symbol, gesehen aus der Richtung <paramref name="from"/>: ein Sehstrahl je Bildpunkt (auch schräg stehende Teile),
    /// Dünnes (Ketten, Stangen) auf <paramref name="thinPixels"/> Bildpunkte verdickt, der Rand unten und rechts dunkel.
    /// </summary>
    private static (byte R, byte G, byte B, byte A)[] DrawRayIcon(IReadOnlyList<ModelBox> boxes, (float X, float Y, float Z) from,
        float thinPixels)
    {
        var eye = Unit3(from);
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
        float midH = (left + rightMost) / 2, midV = (low + high) / 2, thin = thinPixels / scale;
        var shapes = boxes.Select(b =>
        {
            float gx = System.MathF.Max(0, thin - (b.X1 - b.X0)) / 2, gy = System.MathF.Max(0, thin - (b.Y1 - b.Y0)) / 2,
                gz = System.MathF.Max(0, thin - (b.Z1 - b.Z0)) / 2;
            return b with { X0 = b.X0 - gx, X1 = b.X1 + gx, Y0 = b.Y0 - gy, Y1 = b.Y1 + gy, Z0 = b.Z0 - gz, Z1 = b.Z1 + gz };
        }).ToArray();

        var icon = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            float h = midH + (x + 0.5f - TileSize / 2f) / scale, v = midV - (y + 0.5f - TileSize / 2f) / scale;
            var origin = (X: right.X * h + up.X * v + eye.X * 100, Y: right.Y * h + up.Y * v + eye.Y * 100, Z: right.Z * h + up.Z * v + eye.Z * 100);
            float nearest = float.MaxValue, pane = float.MaxValue;
            (byte R, byte G, byte B, byte A) glass = Clear;
            icon[y * TileSize + x] = Clear;
            foreach (var b in shapes)
            {
                if (Models.Hit(b, origin, dir) is not { } hit) continue;
                if (Glazing.IsGlassTile(hit.Tile)) // durch Glas scheint, was dahinter liegt
                {
                    if (hit.Distance < pane) (pane, glass) = (hit.Distance, GlassInIcon(hit.Tile, x, y));
                }
                else if (hit.Distance < nearest)
                {
                    nearest = hit.Distance;
                    var color = Drawn(hit.Tile, Wrap((int)System.MathF.Floor(hit.U * TileSize), TileSize),
                        Wrap((int)System.MathF.Floor(hit.V * TileSize), TileSize));
                    float light = Models.TileGlows(hit.Tile) ? 1.05f
                        : hit.Normal.Y > 0.7f ? 1.18f : 0.66f + 0.34f * System.MathF.Abs(hit.Normal.Z);
                    icon[y * TileSize + x] = Rgb(color.R * light, color.G * light, color.B * light);
                }
            }
            if (pane >= nearest || glass.A == 0) continue;
            var behind = icon[y * TileSize + x];
            icon[y * TileSize + x] = behind.A == 0 ? glass
                : Rgb((behind.R * 3 + glass.R * 2) / 5.0, (behind.G * 3 + glass.G * 2) / 5.0, (behind.B * 3 + glass.B * 2) / 5.0);
        }

        var rim = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];
        bool Empty(int x, int y) => x < 0 || y < 0 || x >= TileSize || y >= TileSize || icon[y * TileSize + x].A == 0;
        // Dunkles Eisen verschwände auf den dunklen Feldern des Inventars: aufhellen, wenn das Bild im Ganzen dunkel ist
        var seen = icon.Where(p => p.A > 0).ToArray();
        double mean = seen.Length == 0 ? 255 : seen.Average(p => (p.R + p.G + p.B) / 3.0);
        double lift = System.Math.Max(0, 96 - mean) * 0.7;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            var c = icon[y * TileSize + x];
            double light = Empty(x + 1, y) || Empty(x, y + 1) ? 0.6 : Empty(x - 1, y) || Empty(x, y - 1) ? 1.14 : 1;
            rim[y * TileSize + x] = c.A == 0 ? Clear : Rgb((c.R + lift) * light, (c.G + lift) * light, (c.B + lift) * light);
        }
        return rim;
    }
}
