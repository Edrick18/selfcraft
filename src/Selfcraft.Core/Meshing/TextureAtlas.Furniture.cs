using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Möbel: gehobeltes Holz in vier Tönen (waagerecht gemasert) mit Stirnholz, Leinen in allen Farben samt Keder, Leder glatt und
/// geheftet, Wiener Geflecht, blankes Metall, eine grob behauene Steinplatte und was der Drehstuhl braucht.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? FurnitureTexel(int k, int x, int y) => k switch
    {
        Furniture.TileOak => Planed(8601, x, y, (164, 120, 72)),
        Furniture.TileOakEnd => PlanedEnd(8602, x, y, (164, 120, 72)),
        Furniture.TileWalnut => Planed(8603, x, y, (96, 70, 50)),
        Furniture.TileWalnutEnd => PlanedEnd(8604, x, y, (96, 70, 50)),
        Furniture.TileBeech => Planed(8605, x, y, (188, 148, 100)),
        Furniture.TileBeechEnd => PlanedEnd(8606, x, y, (188, 148, 100)),
        Furniture.TileOldOak => Planed(8607, x, y, (150, 110, 66)),
        Furniture.TileOldOakEnd => PlanedEnd(8608, x, y, (150, 110, 66)),
        Furniture.TileBark => Drawn(BlockRegistry.TileLogSide, x, y),
        Furniture.TileStumpTop => StumpRings(x, y),
        >= Furniture.TileCloth and < Furniture.TileCloth + 1 + Dyes.Count => Woven(8621, x, y, CoverColor(k - Furniture.TileCloth)),
        >= Furniture.TilePiping and < Furniture.TilePiping + 1 + Dyes.Count => Piping(x, y, CoverColor(k - Furniture.TilePiping)),
        Furniture.TileLeather => ChairLeather(x, y, (118, 83, 61)),
        Furniture.TileTufted => Tufted(x, y, (118, 83, 61)),
        Furniture.TileLeatherDark => ChairLeather(x, y, (77, 55, 42)),
        Furniture.TileCane => Cane(x, y),
        Furniture.TileChrome => Chrome(x, y),
        Furniture.TileSteel => Brushed(8642, x, y, (128, 131, 134), 13),
        Furniture.TileBrass => Metallic(8643, x, y, (200, 160, 78), 14),
        Furniture.TileCopper => Metallic(8644, x, y, (190, 108, 66), 14),
        Furniture.TileBronze => Metallic(8645, x, y, (164, 118, 62), 14),
        Furniture.TileIron => Metallic(8646, x, y, (74, 74, 80), 10),
        Furniture.TileSlab => Slab(x, y),
        Furniture.TileSlabSide => SlabSide(x, y),
        Furniture.TilePlastic => Dull(8651, x, y, (48, 49, 53), 5),
        Furniture.TileMesh => SeatMesh(x, y),
        Furniture.TileBaize => ChairLeather(x, y, (64, 82, 66)),
        Furniture.TileCord => HempRope(8655, x, y, (160, 141, 107)),
        Furniture.TileFur => PeltHair(x, y),
        Furniture.TileHideEdge => Dull(8652, x, y, (180, 158, 127), 12),
        Furniture.TileShadow => Dull(8653, x, y, (40, 28, 19), 4),
        _ => null,
    };

    /// <summary>Bezug 0 ist Naturleinen, dahinter die Farben.</summary>
    private static (int R, int G, int B) CoverColor(int cover) => cover == 0 ? LinenColor : Dyes.Rgb((Dye)(cover - 1));

    /// <summary>Gehobeltes, geöltes Holz: feine Fasern in weiten Bögen, kurze dunkle Poren, kaum Äste. Die Maserung läuft waagerecht.</summary>
    private static Texel Planed(int seed, int x, int y, (int R, int G, int B) c)
    {
        double px = x + 0.5, py = y + 0.5;
        double line = py + Value(seed + 1, px, py, 16) * 2.6 + Value(seed + 2, px, py, 8) * 0.3;
        int fibre = Wrap((int)System.Math.Floor(line * 1.25), 40);
        double tone = (Hashing.Unit(seed, fibre, 0, 1) - 0.5) * 26 + (Hashing.Unit(seed, x / 16, fibre, 2) - 0.5) * 8 + Value(seed + 3, px, py, 16) * 7;
        tone += (Hashing.Unit(seed, x, y, 3) - 0.5) * 6;
        if (Hashing.Unit(seed, (x + fibre * 3) / 3 % 11, fibre, 4) < 0.08) tone -= 17; // Poren
        double depth = (c.R + c.G + c.B) / 380.0; // dunkles Holz schwankt weniger
        tone *= System.Math.Clamp(depth, 0.55, 1.1);
        return Rgb(c.R + tone, c.G + tone * 0.84, c.B + tone * 0.64);
    }

    /// <summary>Stirnholz: flache Jahresringe und Markstrahlen, dunkler als die Fläche.</summary>
    private static Texel PlanedEnd(int seed, int x, int y, (int R, int G, int B) c)
    {
        double px = x + 0.5, py = y + 0.5, dx = px - 16, dy = py - 46;
        double d = System.Math.Sqrt(dx * dx * 0.7 + dy * dy) + Value(seed + 1, px, py, 8) * 0.8;
        double v = (Hashing.Unit(seed, x, y, 1) - 0.5) * 8 + (d % 2.7 < 0.95 ? -26 : 4);
        if (Hashing.Unit(seed, x, 0, 2) < 0.14) v += 7;
        double dim = 0.84;
        v *= System.Math.Clamp((c.R + c.G + c.B) / 380.0, 0.5, 1);
        return Rgb(c.R * dim + v, c.G * dim + v * 0.84, c.B * dim + v * 0.62);
    }

    /// <summary>Gesägter Stamm von oben, Mitte in der Kachelmitte: Rinde, helles Splintholz, Ringe, ein Trockenriss durchs Mark. Er bleibt in der Mitte, weil dieselbe Kachel auf allen vier Quadern des Achtecks liegt.</summary>
    private static Texel StumpRings(int x, int y)
    {
        double px = x + 0.5 - 16, py = y + 0.5 - 16;
        double r = System.Math.Sqrt(px * px + py * py) + Value(8611, x + 0.5, y + 0.5, 8) * 0.7;
        double n = (Hashing.Unit(8612, x, y, 1) - 0.5) * 9;
        if (r > 10.6) return Rgb(82 + n * 1.6, 60 + n * 1.3, 39 + n);
        if (r > 9.9) return Rgb(120 + n, 86 + n, 52 + n * 0.7);
        if (px is > -3.8 and < 3.8 && System.Math.Abs(py - System.Math.Sign(px) * 0.5) < 0.6) return Rgb(84 + n, 58 + n, 34 + n);
        double ring = r % 2.05 < 0.75 ? -22 : 0, sap = System.Math.Clamp((r - 6) * 5, 0, 16);
        double v = n + ring + sap + Value(8614, x + 0.5, y + 0.5, 16) * 7;
        return Rgb(176 + v, 134 + v * 0.88, 84 + v * 0.7);
    }

    /// <summary>Der Keder an der Kante: derselbe Stoff, dunkler und schräg gewickelt.</summary>
    private static Texel Piping(int x, int y, (int R, int G, int B) c)
    {
        double v = (Wrap(x + y, 4) < 2 ? 8 : -9) + (Hashing.Unit(8625, x, y, 1) - 0.5) * 7;
        return Rgb(c.R * 0.7 + v, c.G * 0.7 + v, c.B * 0.7 + v);
    }

    /// <summary>Glattes, gefettetes Leder: weiche helle Stellen, wo es blank gesessen ist, feine Narben und Falten.</summary>
    private static Texel ChairLeather(int x, int y, (int R, int G, int B) c)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, _, _) = Cells(8631, px + Value(8632, px, py, 8), py, 4);
        double tone = Value(8633, px, py, 16) * 13 + Value(8634, px, py, 8) * 7 + (Hashing.Unit(8635, id, 0, 1) - 0.5) * 20 + (Hashing.Unit(8636, x, y, 1) - 0.5) * 14;
        if (d2 - d1 < 0.3) tone -= 14;
        double shine = System.Math.Max(0, Value(8637, px, py, 16) - 0.35) * 40; // Glanz
        double f = System.Math.Clamp(c.R / 120.0, 0.45, 1.1);
        return Rgb(c.R + tone * f + shine, c.G + tone * 0.72 * f + shine * 0.85, c.B + tone * 0.5 * f + shine * 0.7);
    }

    /// <summary>Geheftetes Leder: tiefe Rauten, in jeder Kreuzung ein Knopf. Knöpfe bei 0/8 und 4/12 Pixeln, damit das Muster gedreht und gespiegelt passt.</summary>
    private static Texel Tufted(int x, int y, (int R, int G, int B) c)
    {
        double px = x + 0.5, py = y + 0.5;
        double a = System.Math.Abs(System.Math.IEEERemainder(px + py, 16)), b = System.Math.Abs(System.Math.IEEERemainder(px - py, 16));
        double away = System.Math.Min(a, b), knot = System.Math.Sqrt((a * a + b * b) / 2);
        var skin = ChairLeather(x, y, c);
        double v = away < 0.9 ? -40 : away < 2 ? -20 : System.Math.Min(away, 6) * 3.2 - 6;
        double low = System.Math.IEEERemainder(py - 8, 16); // jedes Polster ist oben heller
        v += away > 2 ? System.Math.Clamp(-low, -4, 4) * 1.4 : 0;
        if (knot < 1.9) return Rgb(c.R * 0.62 + (knot < 0.9 ? 26 : 0), c.G * 0.6 + (knot < 0.9 ? 18 : 0), c.B * 0.6 + (knot < 0.9 ? 12 : 0));
        return Rgb(skin.R + v, skin.G + v * 0.7, skin.B + v * 0.5);
    }

    /// <summary>Wiener Geflecht: helle Rohrfäden über Kreuz, dazwischen kleine Löcher (dunkel, nicht durchsichtig).</summary>
    private static Texel Cane(int x, int y)
    {
        double n = (Hashing.Unit(8638, x, y, 1) - 0.5) * 12 + Value(8639, x + 0.5, y + 0.5, 8) * 6;
        if ((x & 1) == 0 && (y & 1) == 0) return Rgb(126 + n, 94 + n, 58 + n * 0.8);
        double t = (x & 1) == 1 && (y & 1) == 1 ? 10 : (x + y >> 1 & 1) == 0 ? 2 : -9; // wo Fäden kreuzen, liegt einer oben
        return Rgb(198 + n + t, 162 + n + t, 106 + n * 0.8 + t);
    }

    /// <summary>Verchromtes Rohr: Himmel und Boden spiegeln sich als helle und dunkle Bänder längs.</summary>
    private static Texel Chrome(int x, int y)
    {
        double band = Wrap(y, 8) switch { 0 => 40, 1 => 22, 2 => -14, 3 => -46, 4 => -30, 5 => 4, 6 => 26, _ => 34 };
        double v = band + (Hashing.Unit(8641, x / 11, y, 1) - 0.5) * 12;
        return Rgb(150 + v, 153 + v, 157 + v);
    }

    /// <summary>Gebürstetes Metall: feine Striche längs, matte Wolken.</summary>
    private static Texel Brushed(int seed, int x, int y, (int R, int G, int B) c, double spread)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = (Hashing.Unit(seed, x / 9, y, 1) - 0.5) * spread * 1.3 + (Hashing.Unit(seed, 0, y, 2) - 0.5) * spread + Value(seed + 5, px, py, 16) * spread * 0.7;
        return Rgb(c.R + v, c.G + v, c.B + v);
    }

    private static Texel Dull(int seed, int x, int y, (int R, int G, int B) c, double spread)
    {
        double v = (Hashing.Unit(seed, x, y, 1) - 0.5) * spread + Value(seed + 5, x + 0.5, y + 0.5, 8) * spread * 0.8;
        return Rgb(c.R + v, c.G + v, c.B + v);
    }

    /// <summary>Steinplatte von oben: gepickt und abgegriffen, flache Dellen, ein paar helle Einsprengsel.</summary>
    private static Texel Slab(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, cx, cy) = Cells(8661, px + Value(8662, px, py, 8) * 1.5, py, 8);
        double v = (Hashing.Unit(8663, id, 0, 1) - 0.5) * 12 + Value(8664, px, py, 16) * 9 + (Hashing.Unit(8665, x, y, 1) - 0.5) * 9;
        v += System.Math.Clamp((cx - px + (cy - py)) * 1.1, -5, 6);
        if (d2 - d1 < 0.35) v -= 9;
        if (Hashing.Unit(8666, x, y, 1) < 0.05) v += 16;
        return Rgb(148 + v, 143 + v, 134 + v);
    }

    /// <summary>Bruchkante der Platte: Lagen, dunkler als oben.</summary>
    private static Texel SlabSide(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, line = py + Value(8671, px, py, 8) * 1.4;
        double v = (Hashing.Unit(8672, (int)System.Math.Floor(line / 2), x / 7, 1) - 0.5) * 20 + (Hashing.Unit(8673, x, y, 1) - 0.5) * 9;
        if (Wrap((int)System.Math.Floor(line), 6) == 0) v -= 14;
        return Rgb(122 + v, 117 + v, 110 + v);
    }

    /// <summary>Blaugrauer Netzstoff des Drehstuhls.</summary>
    private static Texel SeatMesh(int x, int y)
    {
        double n = (Hashing.Unit(8654, x, y, 1) - 0.5) * 6;
        bool hole = (x & 1) == 0 && (y + (x >> 1 & 1) & 1) == 0;
        return hole ? Rgb(54 + n, 60 + n, 68 + n) : Rgb(72 + n, 80 + n, 92 + n);
    }

    /// <summary>Fell: kurze Haare in Strähnen, die nach unten fallen, graubraun mit dunklem Grund und hellen Spitzen.</summary>
    private static Texel PeltHair(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        // jede Spalte eine Strähne aus kurzen Haaren, jedes unten heller als an der Wurzel
        int from = Wrap(y + (int)(Hashing.Unit(8656, x, 0, 1) * 8), 32), hair = from / 8;
        double along = from % 8 / 7.0, v = along * 40 - 22 + (Hashing.Unit(8657, x, hair, 1) - 0.5) * 34 + (Hashing.Unit(8658, x, y, 1) - 0.5) * 8 + Value(8660, px, py, 16) * 18;
        return Rgb(142 + v, 116 + v * 0.93, 88 + v * 0.82);
    }
}
