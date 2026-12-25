using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kraftübertragung: Achsen, großes Zahnrad, Bremse, Übertragung, Kupplung und Verteilergetriebe. Eigene 32er-Kacheln für die
/// gedrechselte Eichenwelle (Maserung längs, mit Hirnholz-Kappe), Schmiedeeisen, Messing, Eichenholz, Hartholz für die Zähne und Leder;
/// dazu die Symbole der Kraftteile, gezeichnet aus ihren Modellen. Die Modelle stehen in Models.Trans.cs. Die Wellen eines drehenden
/// Teils liegen um die Blockmitte, deshalb sitzt ihre Mitte auf der Ecke der Kachel: Hirnholz und Querschnitte malen um die Ecke.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Fein gezeichnete Kachel der Kraftteile, oder null für alle anderen.</summary>
    private static (byte R, byte G, byte B, byte A)? TransTexel(int tile, int x, int y)
    {
        switch (tile)
        {
            case BlockRegistry.TileTransShaft: return TransTimber(6101, x, y, (148, 104, 60));
            case BlockRegistry.TileTransShaftUp: return TransTimber(6101, y, x, (148, 104, 60));
            case BlockRegistry.TileTransCap: return TransCap(x, y);
            case BlockRegistry.TileTransIron: return TransIron(x, y);
            case BlockRegistry.TileTransBrass: return TransBrass(x, y);
            case BlockRegistry.TileTransOak: return TransTimber(6121, x, y, (176, 132, 84));
            case BlockRegistry.TileTransOakUp: return TransTimber(6121, y, x, (176, 132, 84));
            case BlockRegistry.TileTransOakEnd: return TransEnd(x, y);
            case BlockRegistry.TileTransHard: return TransTimber(6141, y, x, (122, 84, 50));
            case BlockRegistry.TileTransLeather: return TransLeather(x, y);
        }
        return TransIconId(tile) is { } id ? TransIcons.GetOrAdd(tile, _ => TransDrawIcon(id))[y * TileSize + x] : null;
    }

    /// <summary>Für das 16er-Raster (Formen flacher Gegenstände, Prüfungen): jeder zweite Bildpunkt; Symbole deckend, wenn einer deckt.</summary>
    private static (byte R, byte G, byte B, byte A)? TransCoarse(int tile, int x, int y)
    {
        if (TransIconId(tile) is null) return TransTexel(tile, x * 2, y * 2);
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
            if (TransTexel(tile, x * 2 + dx, y * 2 + dy) is { A: >= 128 } p) return p;
        return Clear;
    }

    /// <summary>Welcher Block zu einer Symbolkachel gehört, oder null.</summary>
    private static ushort? TransIconId(int tile) => tile switch
    {
        BlockRegistry.TileTransAxleItem => BlockIds.Axle,
        BlockRegistry.TileLargeGearItem => BlockIds.LargeGear,
        BlockRegistry.TileBrakeItem => BlockIds.Brake,
        BlockRegistry.TileTransmissionItem => BlockIds.Transmission,
        BlockRegistry.TileClutchItem => BlockIds.Clutch,
        BlockRegistry.TileDistributorItem => BlockIds.Distributor,
        _ => null,
    };

    // ---------------- Holz ----------------

    /// <summary>
    /// Eichenholz, die Maserung läuft in x (<paramref name="along"/>): etwa alle drei Bildpunkte eine dunkle Faser, sanft gewellt, dazu
    /// offene Poren als kurze Striche. Quer zur Kachel (die Teile sind schmal) bleiben die Fasern auch auf vier Pixeln Breite sichtbar.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) TransTimber(int seed, int along, int across, (int R, int G, int B) c)
    {
        double x = along + 0.5, y = across + 0.5;
        double warp = y + Value(seed, x, y, 16) * 1.5 + Value(seed + 1, x, y, 8) * 0.5;
        int fibre = Wrap((int)System.Math.Floor(warp), 32);
        double tone = (fibre % 8) switch { 0 => -18, 1 => 4, 2 => 10, 3 => -10, 4 => 2, 5 => 13, 6 => -6, _ => 6 };
        tone += (Hashing.Unit(seed, fibre, 0, 2) - 0.5) * 8 + Value(seed + 2, x, y, 8) * 6 + (Hashing.Unit(seed, along, across, 3) - 0.5) * 6;
        if (Hashing.Unit(seed, along / 3, across, 4) < 0.06) tone -= 20;
        return Rgb(c.R + tone, c.G + tone * 0.82, c.B + tone * 0.6);
    }

    /// <summary>Hirnholz: Jahresringe um die Kachelecke (dort liegt die Mitte), ein Kernriss und das dunkle Mark.</summary>
    private static (byte R, byte G, byte B, byte A) TransEnd(int x, int y)
    {
        double dx = x + 0.5, dy = y + 0.5;
        dx -= 32 * System.Math.Round(dx / 32);
        dy -= 32 * System.Math.Round(dy / 32);
        double d = System.Math.Sqrt(dx * dx + dy * dy) + Value(6151, x + 0.5, y + 0.5, 8) * 0.7;
        double v = (Hashing.Unit(6152, x, y, 1) - 0.5) * 10;
        if (System.Math.Abs(dx - dy * 0.4) < 0.6 && d > 2) v -= 24;
        if (d < 1.2) return Rgb(90 + v, 60 + v, 34 + v);
        return d % 2.8 < 1.1 ? Rgb(126 + v, 90 + v, 54 + v) : Rgb(172 + v, 132 + v, 86 + v);
    }

    /// <summary>
    /// Stirnfläche der Welle (vier Pixel im Quadrat um die Kachelecke, acht Bildpunkte): ein schmaler Eisenreif außen, darin das Hirnholz
    /// mit Jahresringen und dem dunklen Mark in der Mitte.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) TransCap(int x, int y)
    {
        double dx = x + 0.5, dy = y + 0.5;
        dx -= 32 * System.Math.Round(dx / 32);
        dy -= 32 * System.Math.Round(dy / 32);
        double edge = System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy));
        if (edge > 3.1) return TransIron(x, y);
        double d = System.Math.Sqrt(dx * dx + dy * dy);
        double v = (Hashing.Unit(6161, x, y, 1) - 0.5) * 9;
        if (d < 0.8) return Rgb(84 + v, 56 + v, 32 + v);
        return d % 1.9 < 0.8 ? Rgb(124 + v, 88 + v, 52 + v) : Rgb(170 + v, 130 + v, 84 + v);
    }

    // ---------------- Metall und Leder ----------------

    /// <summary>
    /// Geschmiedetes Eisen: dunkel blaugrau, flache Hammerschläge mit hellem Rand oben links, etwas Flugrost. Ohne feste Nieten, denn die
    /// Teile sind schmale Bänder, die die Kachel an ganz verschiedenen Stellen treffen.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) TransIron(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, cx, cy) = Cells(6231, px, py, 8);
        double v = (Hashing.Unit(6232, id, 0, 1) - 0.5) * 14 + (d2 - d1 < 1 ? -8 : 0) + (Hashing.Unit(6233, x, y, 1) - 0.5) * 7;
        v += System.Math.Clamp((cx - px + (cy - py)) * 1.6, -5, 8);
        if (Fbm(6234, px, py, 8) > 0.56) return Rgb(98 + v, 66 + v * 0.7, 48 + v * 0.5); // Flugrost
        return Rgb(66 + v, 69 + v, 80 + v);
    }

    /// <summary>Messing: warmes Gelb mit schrägen Glanzstreifen, feinen Kratzern und einzelnen dunklen Flecken.</summary>
    private static (byte R, byte G, byte B, byte A) TransBrass(int x, int y)
    {
        int k = (x + y) % 16;
        double sheen = k < 3 ? 32 : k < 5 ? 14 : k is >= 9 and < 12 ? -20 : 0;
        double speck = Hashing.Unit(6241, x, y, 3) < 0.04 ? -26 : 0;
        double v = sheen + speck + Fbm(6242, x + 0.5, y + 0.5, 8) * 10 + (Hashing.Unit(6243, x, y, 1) - 0.5) * 8;
        return Rgb(206 + v, 164 + v * 0.92, 72 + v * 0.55);
    }

    /// <summary>Dunkles Leder für die Bremsbeläge: Narbung, feine Falten und eine Reihe Stiche.</summary>
    private static (byte R, byte G, byte B, byte A) TransLeather(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = Fbm(6251, px, py, 4) * 12 + (Hashing.Unit(6252, x, y, 1) - 0.5) * 9;
        if (y % 8 == 2 && x % 3 != 0) v -= 22; // Naht
        if (y % 8 == 3 && x % 3 == 0) v += 10;
        return Rgb(84 + v, 54 + v * 0.8, 33 + v * 0.55);
    }

    // ---------------- Symbole aus den Modellen ----------------

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> TransIcons = new();

    /// <summary>
    /// Zeichnet das Symbol: die Quader des Bauteils (Gestell und drehende Teile) schräg von vorn rechts oben gesehen, ein Sehstrahl je
    /// Bildpunkt, jede Fläche mit ihrer Kachel, der Rand unten und rechts dunkel wie bei den Ofensymbolen.
    /// </summary>
    private static (byte R, byte G, byte B, byte A)[] TransDrawIcon(ushort block)
    {
        var boxes = Models.TransIconShape(block);
        var icon = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];

        var eye = TransUnit((0.45f, 0.52f, 0.73f));
        var dir = (X: -eye.X, Y: -eye.Y, Z: -eye.Z);
        var right = TransUnit((-dir.Z, 0, dir.X));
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
        float scale = (TileSize - 2) / System.MathF.Max(rightMost - left, high - low);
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
                    var color = Drawn(hit.Tile, Wrap((int)System.MathF.Floor(hit.U * TileSize), TileSize), Wrap((int)System.MathF.Floor(hit.V * TileSize), TileSize));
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

    private static (float X, float Y, float Z) TransUnit((float X, float Y, float Z) v)
    {
        float l = System.MathF.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
        return (v.X / l, v.Y / l, v.Z / l);
    }
}
