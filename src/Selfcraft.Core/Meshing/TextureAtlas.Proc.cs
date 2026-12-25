using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Maschinen neu bauen, Verarbeiter: die Flächen für Handmühle, Sägewerk und Drahtzieherei in voller Feinheit (32 × 32): Läuferstein mit
/// Mühlenhieb (acht Felder, in jedem parallele Rillen um die Kachelecke), behauener Steinrand, Sägestahl mit Schliffringen um den Punkt
/// (30, 28) (dort liegt die Mitte des Blatts im Modell), Kupferdraht in Windungen, frisches Holz, Sägemehl und die drei Symbole.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Die Blöcke, deren Quader die Symbole ab <see cref="BlockRegistry.TileProcMillIcon"/> zeigen, in dieser Reihenfolge.</summary>
    private static readonly ushort[] ProcIconBlocks = [BlockIds.Millstone, BlockIds.Sawmill, BlockIds.WireDrawer];

    /// <summary>Die fein gezeichnete Fassung einer Kachel der Verarbeiter, oder null für alle anderen.</summary>
    private static (byte R, byte G, byte B, byte A)? ProcTexel(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileProc0 || tile >= BlockRegistry.TileProcEnd) return null;
        return tile switch
        {
            BlockRegistry.TileProcRunnerTop => ProcRunnerTop(x, y),
            BlockRegistry.TileProcStoneEdge => ProcStoneEdge(x, y),
            BlockRegistry.TileProcSteel => ProcSteel(x, y),
            BlockRegistry.TileProcWire => ProcWire(x, y),
            BlockRegistry.TileProcFresh => ProcFresh(x, y),
            BlockRegistry.TileProcSawdust => ProcSawdust(x, y),
            _ => ProcIconCache.GetOrAdd(tile, ProcDrawIcon)[y * TileSize + x],
        };
    }

    /// <summary>Für das 16er-Raster: ein Punkt aus dem 32er-Bild; Symbole deckend, wenn einer der vier deckt.</summary>
    private static (byte R, byte G, byte B, byte A)? ProcCoarse(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileProc0 || tile >= BlockRegistry.TileProcEnd) return null;
        if (tile < BlockRegistry.TileProcMillIcon) return ProcTexel(tile, x * 2 + 1, y * 2 + 1);
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
            if (ProcTexel(tile, x * 2 + dx, y * 2 + dy) is { A: >= 128 } p) return p;
        return Clear;
    }

    /// <summary>
    /// Oberseite des Läufersteins: heller, warmer Sandstein, der Mühlenhieb in acht Feldern um die Mitte (Kachelecke), in jedem Feld
    /// parallele Rillen zur Mitte des Feldes mit hellem Rand, außen der glatte Rand.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) ProcRunnerTop(int x, int y)
    {
        double dx = x + 0.5, dy = y + 0.5;
        dx -= 32 * System.Math.Round(dx / 32);
        dy -= 32 * System.Math.Round(dy / 32);
        double r = System.Math.Sqrt(dx * dx + dy * dy);
        double v = (Hashing.Unit(5301, x, y, 1) - 0.5) * 6 + Value(5302, x + 0.5, y + 0.5, 8) * 5;
        int sector = (int)System.Math.Floor((System.Math.Atan2(dy, dx) + System.Math.PI) / (System.Math.PI / 4));
        double phi = -System.Math.PI + (sector + 0.5) * System.Math.PI / 4;
        double across = -dx * System.Math.Sin(phi) + dy * System.Math.Cos(phi);
        double along = dx * System.Math.Cos(phi) + dy * System.Math.Sin(phi);
        if (r is > 4.8 and < 7.6 && along > 3)
        {
            int groove = (int)System.Math.Floor(across + sector * 0.7 + 64);
            if (groove % 3 == 0) v -= 36;      // Rille
            else if (groove % 3 == 1) v += 8;  // Kamm daneben
        }
        else if (r >= 7.6) v += 7;             // glatter Rand
        return Rgb(176 + v, 168 + v * 0.95, 152 + v * 0.85);
    }

    /// <summary>Seite des Mühlsteins und der Steinkränze: grau, körnig, mit schrägen Spitzeisenhieben.</summary>
    private static (byte R, byte G, byte B, byte A) ProcStoneEdge(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = Fbm(5311, px, py, 8) * 16 + (Hashing.Unit(5312, x, y, 1) - 0.5) * 14;
        if ((x * 2 + y) % 9 == 0 && Hashing.Unit(5313, x / 3, y / 3, 2) < 0.7) v -= 16;
        if (y % 16 == 0) v += 10;
        return Rgb(168 + v, 160 + v, 146 + v);
    }

    /// <summary>
    /// Sägestahl: bläulich grau, Schliffringe um die Mitte (30, 28), eine dunkle Nabe, am Rand die helle Schneidenfase, feine Schleifspuren.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) ProcSteel(int x, int y)
    {
        double dx = x + 0.5 - 30, dy = y + 0.5 - 28;
        dx -= 32 * System.Math.Round(dx / 32);
        dy -= 32 * System.Math.Round(dy / 32);
        double r = System.Math.Sqrt(dx * dx + dy * dy);
        double angle = System.Math.Atan2(dy, dx);
        double v = System.Math.Sin(r * 2.1) * 5 + Value(5321, x + 0.5, y + 0.5, 8) * 5 + (Hashing.Unit(5322, x, y, 1) - 0.5) * 7
            + (Hashing.Unit(5323, (int)System.Math.Floor((angle + System.Math.PI) * 6), 0, 1) - 0.5) * 8;
        if (r < 2.4) v -= 46;                 // Nabenloch
        else if (r < 3.4) v += 16;            // Bund
        if (r > 8.6) v += 14;                 // Schneidenfase
        if (r is > 6.2 and < 6.9) v -= 12;    // Rille
        return Rgb(146 + v, 153 + v, 166 + v);
    }

    /// <summary>Kupferdraht in dichten Windungen von je drei Bildzeilen: Licht oben, Schatten zwischen den Lagen, leichte Schräge.</summary>
    private static (byte R, byte G, byte B, byte A) ProcWire(int x, int y)
    {
        double v = (Hashing.Unit(5331, x, y, 1) - 0.5) * 8 + Value(5332, x + 0.5, y + 0.5, 8) * 6;
        double twist = (x + y * 0.5) % 8 < 1 ? -9 : 0;
        v += (y % 3) switch { 0 => 30, 1 => 4, _ => -36 } + twist;
        return Rgb(190 + v, 112 + v * 0.8, 62 + v * 0.55);
    }

    /// <summary>Frisch gesägtes Holz: hell, mit feiner Maserung in x und einer Fuge alle acht Zeilen (die Bretter im Stapel).</summary>
    private static (byte R, byte G, byte B, byte A) ProcFresh(int x, int y)
    {
        var c = Timber32(5341, x, y, (226, 204, 156));
        int seam = y % 8 == 0 ? -22 : y % 8 == 7 ? 8 : 0;
        return Rgb(c.R + seam, c.G + seam * 0.9, c.B + seam * 0.7);
    }

    /// <summary>Sägemehl: helle, gelbliche Späne und feines Mehl, hier und da ein dunkles Rindenstück.</summary>
    private static (byte R, byte G, byte B, byte A) ProcSawdust(int x, int y)
    {
        double v = (Hashing.Unit(5351, x, y, 1) - 0.5) * 26 + Value(5352, x + 0.5, y + 0.5, 4) * 10;
        if (Hashing.Unit(5353, x, y, 2) < 0.05) return Rgb(120 + v * 0.3, 86 + v * 0.3, 52 + v * 0.3);
        return Rgb(218 + v, 188 + v * 0.95, 132 + v * 0.8);
    }

    // ---------------- Symbole aus den Modellen ----------------

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> ProcIconCache = new();

    /// <summary>
    /// Zeichnet das Symbol einer Maschine: die Quader schräg von vorn rechts oben gesehen (ein Sehstrahl je Bildpunkt), jede Fläche mit
    /// ihrer Kachel, der Rand unten und rechts dunkel wie bei den Ofensymbolen.
    /// </summary>
    private static (byte R, byte G, byte B, byte A)[] ProcDrawIcon(int tile)
    {
        var boxes = Models.ProcIconShape(ProcIconBlocks[tile - BlockRegistry.TileProcMillIcon]);
        var icon = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];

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
                    float light = hit.Normal.Y > 0.7f ? 1.14f : System.MathF.Abs(hit.Normal.Z) > 0.7f ? 0.96f : 0.68f;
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
}
