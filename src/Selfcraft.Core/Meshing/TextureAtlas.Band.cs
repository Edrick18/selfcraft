using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln des Förderbands als Bahn (siehe Models.Band): der Riemen aus dunklem Leder mit hellen Lederkanten und Nähten (flach, und für die Schräge mit Rautengriff),
/// die Seite der Lagen, die hellen Querleisten, die Scheibe der Rolle (Speiche, Eisenreif, Nabe), die Innenseite der Schlaufe und der eiserne Rand der Scheiben, dazu die
/// Symbole der Rolle und des Bandverbinders (gezeichnet aus ihren Modellen). Alles 32 × 32 und nahtlos. Der Riemen ändert sich entlang der Bahn kaum (er läuft ja, die
/// Kachel nicht): Nähte und Abnutzung verlaufen längs; was über ihn wandert, sind die Leisten als eigene Teile.
/// </summary>
public static partial class TextureAtlas
{
    private static bool IsBandTile(int tile) => tile >= BlockRegistry.TileBandBelt && tile <= BlockRegistry.TileBandSlopeX;

    /// <summary>Fein gezeichnete Kachel des Förderbands, oder null für alle anderen.</summary>
    private static (byte R, byte G, byte B, byte A)? BandTexel(int tile, int x, int y) => tile switch
    {
        BlockRegistry.TileBandBelt => BandLeather(y, x, false),   // Nähte laufen längs v: quer dazu ist u
        BlockRegistry.TileBandBeltX => BandLeather(x, y, false),  // Nähte laufen längs u
        BlockRegistry.TileBandSlope => BandLeather(y, x, true),   // die Schräge: dasselbe Leder mit Rautengriff
        BlockRegistry.TileBandSlopeX => BandLeather(x, y, true),
        BlockRegistry.TileBandEdge => BandEdge(x, y),
        BlockRegistry.TileBandCleat => BandCleat(x, y),
        BlockRegistry.TileBandHub => BandHub((x + 16) % 32, (y + 16) % 32), // bewegtes Teil: seine Mitte ist der Kachelrand, daher verschoben
        BlockRegistry.TileBandInner => BandInner(x, y),
        BlockRegistry.TileBandWrap => BandWrap(x, y),
        BlockRegistry.TileBandRollerIcon or BlockRegistry.TileBandLinkIcon => BandIcons.GetOrAdd(tile, DrawBandIcon)[y * TileSize + x],
        _ => null,
    };

    /// <summary>Für das 16er-Raster: ein Punkt aus der feinen Zeichnung; die Symbole deckend, wenn einer der vier Punkte deckt.</summary>
    private static (byte R, byte G, byte B, byte A)? BandCoarse(int tile, int x, int y)
    {
        if (!IsBandTile(tile)) return null;
        if (tile is not (BlockRegistry.TileBandRollerIcon or BlockRegistry.TileBandLinkIcon)) return BandTexel(tile, x * 2 + 1, y * 2 + 1);
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var p = BandIcons.GetOrAdd(tile, DrawBandIcon)[(y * 2 + dy) * TileSize + x * 2 + dx];
            if (p.A >= 128) return p;
        }
        return Clear;
    }

    /// <summary>
    /// Die Außenseite des Riemens: dunkles, schweres Leder in drei Streifen mit feinen Nähten dazwischen und einer helleren Lederkante auf jeder Seite (die
    /// äußersten vier Spalten, das ist die Kante der 14 Pixel breiten Bahn) mit einem Rand, einer hellen Naht und dem Leder dahinter; dazu Abnutzung: einzelne
    /// Spuren, die längs der Bahn heller gelaufen sind. <paramref name="across"/> läuft quer zur Bahn. Mit <paramref name="grip"/> (die Schräge) kommt ein
    /// feines Rautenmuster als Griff dazu. Es ändert sich entlang der Bahn kaum (der Riemen läuft ja, die Kachel nicht): was wandert, sind die Leisten.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) BandLeather(int along, int across, bool grip)
    {
        if (across is < 2 or > 29) return Rgb(26, 19, 14); // außerhalb der Bahn, nur der Vollständigkeit halber
        int edge = across < 16 ? across - 2 : 29 - across; // 0 am äußersten Rand
        double n = (Hashing.Unit(5201, along, across, 1) - 0.5) * 5 + Value(5202, along + 0.5, across + 0.5, 8) * 3;
        if (edge < 4)
            return edge switch
            {
                0 => Rgb(158 + n, 118 + n, 72 + n),        // heller Rand der Lederkante
                1 => Rgb(124 + n, 88 + n, 53 + n),
                2 => Rgb(190 + n, 160 + n, 108 + n),       // helle Naht, durchlaufend
                _ => Rgb(106 + n, 74 + n, 44 + n),
            };
        int strip = across < 12 ? 0 : across < 20 ? 1 : 2;
        if (across is 12 or 19) return Rgb(24 + n, 17 + n, 12 + n); // Naht zwischen den Streifen
        double wear = Hashing.Unit(5203, across, 0, 2) > 0.8 ? 11 : 0; // Spuren, längs gleich
        wear += Value(5204, along + 0.5, across + 0.5, 16) * 4;
        double tone = strip switch { 0 => 0, 1 => -3, _ => 2 } + wear;
        if (across is 13 or 18 or 11 or 20) tone += 3; // der Streifen wölbt sich zur Naht hin etwas hell
        if (grip && ((along + across) % 6 == 0 || (along - across + 64) % 6 == 0)) tone -= 11;
        return Rgb(58 + tone + n, 44 + tone * 0.85 + n * 0.85, 34 + tone * 0.7 + n * 0.7);
    }

    /// <summary>
    /// Die Seite der Lagen: Leder in der Farbe der Kante, ohne Höhe (die Lagen sind gedreht, die Kachel wird an ihrer Stelle im Block gelesen und soll überall gleich aussehen);
    /// feine Fasern längs der Bahn und eine leichte Fleckung.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) BandEdge(int x, int y)
    {
        double v = (Hashing.Unit(5232, x, y, 1) - 0.5) * 7 + Value(5233, x + 0.5, y + 0.5, 8) * 5 + Value(5234, x + 0.5, 0.5, 4) * 3;
        return Rgb(110 + v, 76 + v * 0.85, 45 + v * 0.6);
    }

    /// <summary>
    /// Querleiste: helles Holz. Die Leiste wandert über die ganze Kachel, deshalb hängt die Farbe hier nur von der Spalte ab (leichte Streifen
    /// längs der Leiste), nicht von der Zeile.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) BandCleat(int x, int y)
    {
        double v = (Hashing.Unit(5241, x, 0, 1) - 0.5) * 12 + Value(5242, x + 0.5, 0.5, 8) * 5;
        double ends = x is <= 4 or >= 27 ? -22 : x is 5 or 26 ? -8 : 0; // das Ende der Leiste liegt im Schatten der Lederkante
        return Rgb(178 + v + ends, 134 + v * 0.85 + ends * 0.9, 84 + v * 0.6 + ends * 0.7);
    }

    /// <summary>
    /// Scheibe der Rolle, von der Seite gesehen: in der Kachel zeigen nur die Spalten 12 bis 19 und die Zeilen 7 bis 25 (die Bohle der Scheibe, vier
    /// Pixel breit und gut neun lang), je vier gedrehte Bohlen ergeben die Scheibe. Außen ein Eisenreif, dann das Blech, in der Mitte die Nabe mit dem Niet.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) BandHub(int x, int y)
    {
        double v = (Hashing.Unit(5251, x, y, 1) - 0.5) * 8;
        int col = x - 12;
        if (col is < 0 or > 7 || y is < 7 or > 25) return Rgb(54 + v, 55 + v, 62 + v);
        if (y is <= 9 or >= 23) return y is 7 or 25 ? Rgb(132 + v, 134 + v, 144 + v) : Rgb(92 + v, 94 + v, 104 + v);   // Eisenreif, außen heller Rand
        if (y is >= 13 and <= 19 && col is >= 1 and <= 6) return y == 16 && col is 3 or 4 ? Rgb(168 + v, 170 + v, 180 + v) : Rgb(112 + v, 114 + v, 126 + v); // Nabe mit Niet
        return Rgb(74 + v, 76 + v, 86 + v); // Scheibe aus Eisenblech
    }

    /// <summary>
    /// Dunkles, altes Holz mit Maserung längs <paramref name="along"/>: Fasern, die nach der Breite wechseln, mit leichter Welle und vereinzelten Poren.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) BandWood(int seed, int along, int across, (int R, int G, int B) c)
    {
        double a = along + 0.5, b = across + 0.5;
        double warp = b + Value(seed, a, b, 16) * 0.9 + Value(seed + 1, a, b, 8) * 0.3;
        int fibre = Wrap((int)System.Math.Floor(warp), 32);
        double tone = (fibre % 5) switch { 0 => -12, 1 => 3, 2 => 8, 3 => -5, _ => 5 };
        tone += (Hashing.Unit(seed, fibre, 0, 2) - 0.5) * 8 + (Hashing.Unit(seed, along, across, 3) - 0.5) * 6;
        if (Hashing.Unit(seed, along / 3, across, 4) < 0.05) tone -= 16; // Poren als kurze Striche
        return Rgb(c.R + tone, c.G + tone * 0.82, c.B + tone * 0.6);
    }

    /// <summary>Innenseite der Schlaufe und Unterseite der Bahn: rauhes, dunkles Leder ohne Richtung.</summary>
    private static (byte R, byte G, byte B, byte A) BandInner(int x, int y)
    {
        double v = (Hashing.Unit(5271, x, y, 1) - 0.5) * 9 + Value(5272, x + 0.5, y + 0.5, 8) * 7;
        return Rgb(52 + v, 38 + v * 0.85, 26 + v * 0.6);
    }

    /// <summary>
    /// Rand der Scheiben (die Enden der Bohlen): ein Eisenband mit hellem Saum, wie der Reif eines Wagenrads; die Scheiben sind um ihre Mitte gebaut, die Kachel
    /// ist hier an der Naht gelesen (Zeilen 31 bis 1).
    /// </summary>
    private static (byte R, byte G, byte B, byte A) BandWrap(int x, int y)
    {
        double v = (Hashing.Unit(5281, x, y, 1) - 0.5) * 7;
        if (y is 31 or 0 or 1) return Rgb(132 + v, 134 + v, 144 + v);
        if (y is 30 or 2) return Rgb(58 + v, 59 + v, 66 + v);
        return Rgb(92 + v, 94 + v, 104 + v);
    }

    // ---------------- Symbole der Rolle und des Bandverbinders ----------------

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> BandIcons = new();

    /// <summary>Das Symbol: die Quader der Rolle (Schlaufe, Scheiben, Welle) oder des Bandverbinders schräg von vorn rechts oben gesehen, Rand unten und rechts dunkel wie bei den Öfen.</summary>
    private static (byte R, byte G, byte B, byte A)[] DrawBandIcon(int tile)
    {
        var boxes = tile == BlockRegistry.TileBandLinkIcon ? Models.BandLinkShape() : Models.BandIconShape(BlockIds.BeltRoller);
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
                    // die Scheiben der Rolle sind im Spiel um ihre Mitte gebaut, hier schon in den Block gelegt: die Kachel um ihre halbe Breite zurück
                    int shift = tile == BlockRegistry.TileBandRollerIcon && hit.Tile == BlockRegistry.TileBandHub ? TileSize / 2 : 0;
                    var color = Drawn(hit.Tile, Wrap((int)System.MathF.Floor(hit.U * TileSize) + shift, TileSize),
                        Wrap((int)System.MathF.Floor(hit.V * TileSize) + shift, TileSize));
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
