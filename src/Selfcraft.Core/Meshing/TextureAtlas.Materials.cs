using Selfcraft.Core.Items;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Werkstoffe in voller Feinheit (32 × 32): Man soll sehen, woraus etwas ist. Feuerstein bricht muschelig und hat eine helle Rinde,
/// geschliffener Stein ist gesprenkelt, Holz hat Maserung und Jahresringe, Knochen Poren, die Metalle Glanz und eigene Flecken.
/// Die Werkzeugkörper und ihre Inventarbilder nehmen dieselben Flächen.
/// </summary>
public static partial class TextureAtlas
{
    private readonly record struct Flintlike((double R, double G, double B) Base, (double R, double G, double B) Dark,
        (double R, double G, double B) Warm, (double R, double G, double B) Ridge, (double R, double G, double B) Edge);

    private static readonly Flintlike FlintLook = new((68, 64, 68), (42, 40, 46), (116, 84, 54), (128, 124, 128), (128, 118, 108));

    private static Flintlike LookOf(StoneAgeMaterial m)
    {
        var (r, g, b) = m.Color;
        var (er, eg, eb) = m.Edge;
        return new((r, g, b), (r * 0.7, g * 0.7, b * 0.7), (r * 1.35, g * 1.25, b * 1.15), ((r + er) / 2.0, (g + eg) / 2.0, (b + eb) / 2.0), (er, eg, eb));
    }

    /// <summary>
    /// Die 16er-Fassung davon (Formen flacher Gegenstände, Durchschnittsfarben): deckend, wenn eines der vier feinen Bildpunkte deckt.
    /// </summary>
    private static (byte R, byte G, byte B, byte A)? MaterialCoarse(int tile, int x, int y)
    {
        if (MaterialTexel(tile, x * 2, y * 2) is not { } first) return null;
        if (first.A >= 128) return first;
        foreach (var (dx, dy) in new[] { (1, 0), (0, 1), (1, 1) })
            if (MaterialTexel(tile, x * 2 + dx, y * 2 + dy) is { A: >= 128 } p) return p;
        return Clear;
    }

    /// <summary>Die fein gezeichnete Fassung einer Kachel aus einem Werkstoff, oder null für alle anderen.</summary>
    private static (byte R, byte G, byte B, byte A)? MaterialTexel(int tile, int x, int y)
    {
        const int seed = 4111;
        if (tile == BlockRegistry.TileToolFlint) return Knapped32(seed, x, y, FlintLook);
        if (tile == BlockRegistry.TileToolStone) return Ground32(x, y, edge: false);
        if (tile == BlockRegistry.TileToolWood) return Wood32(x, y);
        if (tile == BlockRegistry.TileWoodEnd) return WoodEnd32(x, y);
        if (tile == BlockRegistry.TileToolBone) return Bone32(x, y);
        if (tile == BlockRegistry.TileToolCord) return Cord32(x, y);
        if (tile == BlockRegistry.TileCortex) return Cortex32(x, y);
        if (tile == BlockRegistry.TileToolLeather) return Leather32(x, y);
        if (tile >= BlockRegistry.TileToolMetal0 && tile < BlockRegistry.TileToolMetal0 + 4)
            return Metal32(Metals.ToolMetals[tile - BlockRegistry.TileToolMetal0], x, y, edge: false);
        if (tile == BlockRegistry.TileToolEdge0) return KnappedEdge32(x, y, FlintLook);
        if (tile == BlockRegistry.TileToolEdge0 + 1) return Ground32(x, y, edge: true);
        if (tile >= BlockRegistry.TileToolEdge0 + 2 && tile < BlockRegistry.TileToolEdge0 + 6)
            return Metal32(Metals.ToolMetals[tile - BlockRegistry.TileToolEdge0 - 2], x, y, edge: true);

        if (tile == BlockRegistry.TileFlint) return Nodule32(x, y, FlintLook);
        if (tile == BlockRegistry.TileLooseFlint) return Fbm(seed + 7, x + 0.5, y + 0.5, 8) > 0.57 ? Cortex32(x, y) : Knapped32(seed, x, y, FlintLook);
        if (tile == BlockRegistry.TileFlintVein) return Vein32(x, y);
        if (tile >= BlockRegistry.TileFlintHead0 && tile < BlockRegistry.TileFlintHead0 + 5)
            return Head32((cx, cy) => Workpieces.HeadCell((FlintHead)(tile - BlockRegistry.TileFlintHead0), cx, cy), x, y, FlintLook);
        if (tile == BlockRegistry.TileFlintArrowhead) return Head32(Workpieces.ArrowheadCell, x, y, FlintLook);
        if (tile >= BlockRegistry.TileStoneHead0 && tile < BlockRegistry.TileStoneHead0 + 5)
            return StoneHead32((cx, cy) => Workpieces.HeadCell((FlintHead)(tile - BlockRegistry.TileStoneHead0), cx, cy), x, y);
        if (tile == BlockRegistry.TileStoneArrowhead) return StoneHead32(Workpieces.ArrowheadCell, x, y);

        if (tile >= BlockRegistry.TileStoneAge0)
        {
            var (m, part, edge) = StoneAgeMaterials.TileContent(tile);
            var look = LookOf(m);
            if (part is null) return edge ? KnappedEdge32(x, y, look) : Knapped32(seed + 1, x, y, look);
            if (part == StoneAgePart.Chunk) return Nodule32(x, y, look);
            if (part == StoneAgePart.Arrowhead) return Head32(Workpieces.ArrowheadCell, x, y, look);
            if (part is >= StoneAgePart.Blade and <= StoneAgePart.HoeHead or StoneAgePart.SpearHead)
                return Head32((cx, cy) => Workpieces.HeadCell((FlintHead)(part.Value - StoneAgePart.Blade), cx, cy), x, y, look);
            return null;
        }
        if (tile >= BlockRegistry.TileMaterials0)
        {
            var (m, part, edge) = ToolMaterials.TileContent(tile);
            return part is null ? Metal32(m.Metal, x, y, edge) : null;
        }
        return null;
    }

    /// <summary>Nächster Abschlag auf der (ringsum fortgesetzten) Kachel: Nummer, Abstand zum nächsten und zweitnächsten Schlagpunkt.</summary>
    private static (int Cell, double Near, double Next, double Dx, double Dy) Facet(int seed, int x, int y, int count)
    {
        double best = 1e9, second = 1e9, bx = 0, by = 0;
        int cell = 0;
        for (int i = 0; i < count; i++)
        {
            double dx = x + 0.5 - Hashing.Unit(seed, i, 0, 1) * 32, dy = y + 0.5 - Hashing.Unit(seed, i, 1, 2) * 32;
            dx -= 32 * System.Math.Round(dx / 32);
            dy -= 32 * System.Math.Round(dy / 32);
            double d = System.Math.Sqrt(dx * dx + dy * dy);
            if (d < best) { second = best; best = d; cell = i; bx = dx; by = dy; }
            else if (d < second) second = d;
        }
        return (cell, best, second, bx, by);
    }

    /// <summary>Geklopfter Stein: muschelige Mulden mit Wellenringen, scharfe helle Grate, hier und da Glasglanz.</summary>
    private static (byte R, byte G, byte B, byte A) Knapped32(int seed, int x, int y, Flintlike look)
    {
        var (cell, near, next, dx, dy) = Facet(seed, x, y, 7);
        double pick = Hashing.Unit(seed, cell, 0, 3);
        var (r, g, b) = pick < 0.3 ? look.Warm : pick < 0.6 ? look.Dark : look.Base;
        double v = System.Math.Clamp((-dx - dy) / 10, -1, 1) * 14 + System.Math.Sin(near * 1.5) * 13; // Wellenringe vom Schlagpunkt
        if (next - near < 1.3) // Grat: nur die eine Seite blitzt, die andere liegt im Schatten
        {
            if (dx + dy > 0) { (r, g, b) = look.Ridge; v = 0; }
            else v -= 22;
        }
        v += (Hashing.Unit(seed, x, y, 4) - 0.5) * 9;
        if (Hashing.Unit(seed, x, y, 5) < 0.012) return Rgb(222, 228, 240);
        return Rgb(r + v, g + v, b + v);
    }

    /// <summary>Gezackte, dünne Schneide: heller, weil das Licht durchscheint, mit kleinen Kerben.</summary>
    private static (byte R, byte G, byte B, byte A) KnappedEdge32(int x, int y, Flintlike look)
    {
        var (r, g, b) = look.Edge;
        double v = (Hashing.Unit(4113, x, y, 1) - 0.5) * 12;
        if (Fbm(4114, x + 0.5, y + 0.5, 8) > 0.6) { r = (r + look.Warm.R) / 2 + 20; g = (g + look.Warm.G) / 2 + 14; b = (b + look.Warm.B) / 2 + 8; }
        if ((x * 2 + y) % 7 == 0) v -= 46;          // Kerbe
        else if ((x * 2 + y) % 7 == 1) v += 26;     // frischer Grat daneben
        return Rgb(r + v, g + v, b + v);
    }

    /// <summary>Rinde des Feuersteins: kreidig, cremefarben, mit Poren.</summary>
    private static (byte R, byte G, byte B, byte A) Cortex32(int x, int y)
    {
        double mottle = (Fbm(4121, x + 0.5, y + 0.5, 8) - 0.5) * 60 + (Hashing.Unit(4122, x, y, 1) - 0.5) * 16;
        if (Hashing.Unit(4123, x, y, 2) < 0.09) mottle -= 48;
        return Value(4124, x + 0.5, y + 0.5, 8) > 0.68 ? Rgb(190 + mottle, 160 + mottle, 118 + mottle) : Rgb(218 + mottle, 208 + mottle, 184 + mottle);
    }

    /// <summary>Geschliffener Stein: matt, körnig, mit hellem Quarz, dunklem Glimmer und rötlichem Feldspat.</summary>
    private static (byte R, byte G, byte B, byte A) Ground32(int x, int y, bool edge)
    {
        double v = (Fbm(4131, x + 0.5, y + 0.5, 8) - 0.5) * 30 + (Hashing.Unit(4132, x, y, 1) - 0.5) * 12 + (edge ? 34 : 0);
        double grain = Hashing.Unit(4133, x / 2, y / 2, 2);
        double share = edge ? 0.5 : 1;
        if (grain < 0.10 * share) return Rgb(198 + v, 196 + v, 188 + v);
        if (grain > 1 - 0.11 * share) return Rgb(76 + v, 72 + v, 70 + v);
        if (grain > 0.5 && grain < 0.5 + 0.07 * share) return Rgb(166 + v, 124 + v, 108 + v);
        return Rgb(140 + v, 136 + v, 126 + v);
    }

    /// <summary>Holz längs: wellige Maserung und ein Ast.</summary>
    private static (byte R, byte G, byte B, byte A) Wood32(int x, int y)
    {
        double wave = System.Math.Sin(y * 0.2) * 1.4 + System.Math.Sin(y * 0.55 + x * 0.2) * 0.6;
        int line = (int)System.Math.Floor(x + wave + 64) % 5;
        double v = (Hashing.Unit(4141, x, y, 1) - 0.5) * 12;
        double kx = (x - 21) / 2.4, ky = (y - 9) / 4.0, knot = kx * kx + ky * ky;
        if (knot < 1) return knot < 0.3 ? Rgb(84 + v, 52 + v, 28 + v) : Rgb(122 + v, 82 + v, 46 + v);
        var (r, g, b) = line switch { 0 => (108.0, 70.0, 38.0), 1 => (134.0, 94.0, 54.0), 3 => (176.0, 134.0, 84.0), _ => (154.0, 112.0, 68.0) };
        return Rgb(r + v, g + v, b + v);
    }

    /// <summary>Hirnholz: Jahresringe (um die Kachelecke, dort liegt die Mitte schmaler Körper).</summary>
    private static (byte R, byte G, byte B, byte A) WoodEnd32(int x, int y)
    {
        double dx = x + 0.5, dy = y + 0.5;
        dx -= 32 * System.Math.Round(dx / 32);
        dy -= 32 * System.Math.Round(dy / 32);
        double d = System.Math.Sqrt(dx * dx + dy * dy) + (Fbm(4151, x + 0.5, y + 0.5, 8) - 0.5) * 1.6;
        double v = (Hashing.Unit(4152, x, y, 1) - 0.5) * 12;
        if (d < 1.4) return Rgb(96 + v, 64 + v, 36 + v);
        return d % 3.2 < 1.1 ? Rgb(138 + v, 96 + v, 56 + v) : Rgb(196 + v, 156 + v, 104 + v);
    }

    /// <summary>Knochen: elfenbeinfarben, feine Längsrillen und Poren, stellenweise vergilbt.</summary>
    private static (byte R, byte G, byte B, byte A) Bone32(int x, int y)
    {
        double v = (Hashing.Unit(4161, x, y, 1) - 0.5) * 10;
        if ((int)System.Math.Floor(x + System.Math.Sin(y * 0.3) * 1.2 + 64) % 6 == 0) v -= 24;
        if (Hashing.Unit(4162, x, y, 2) < 0.045) v -= 70;
        double old = System.Math.Max(0, Fbm(4163, x + 0.5, y + 0.5, 16) - 0.45) * 110;
        return Rgb(226 + v - old * 0.4, 216 + v - old * 0.7, 188 + v - old);
    }

    /// <summary>Schnur: gedrehte Pflanzenfaser.</summary>
    private static (byte R, byte G, byte B, byte A) Cord32(int x, int y)
    {
        double v = (Hashing.Unit(4171, x, y, 1) - 0.5) * 14;
        var (r, g, b) = ((x + y * 2) % 6) switch { 0 => (112.0, 84.0, 48.0), 1 or 2 => (170.0, 138.0, 88.0), 5 => (222.0, 198.0, 146.0), _ => (198.0, 168.0, 114.0) };
        return Rgb(r + v, g + v, b + v);
    }

    private static (byte R, byte G, byte B, byte A) Leather32(int x, int y)
    {
        double v = (Hashing.Unit(4181, x, y, 1) - 0.5) * 16 + (((x + y) % 8) is 0 ? -34 : ((x + y) % 8) is 1 ? 20 : 0);
        return Rgb(108 + v, 68 + v, 44 + v);
    }

    /// <summary>Metall: Hammerschläge, Glanzstreifen und was das Metall ausmacht (Grünspan, Rost, Spiegelglanz).</summary>
    private static (byte R, byte G, byte B, byte A) Metal32(Metal metal, int x, int y, bool edge)
    {
        var c = metal == Metal.Gold ? (R: 232, G: 176, B: 56) : MetalColor(metal); // Gold satter als der Barren, sonst wirkt es in der Hand wie Stein
        double r = c.R, g = c.G, b = c.B;
        double v = (Hashing.Unit(4191, x, y, 1) - 0.5) * 8;
        if (edge)
        {
            if (metal is Metal.Gold or Metal.BlackBronze) // farbiges Metall glänzt in seiner Farbe, zu Weiß hin würde es blass
            {
                double shine = metal == Metal.Gold ? 1.1 : 1.45;
                v += (x + y) % 9 == 1 ? 30 : (x + y) % 9 == 5 ? -14 : 0;
                return Rgb(r * shine + v, g * shine * 1.06 + v, b * shine * (metal == Metal.Gold ? 1.5 : 1) + v * 0.8);
            }
            r += (255 - r) * 0.42; g += (255 - g) * 0.42; b += (255 - b) * 0.42;
            v += (x + y) % 9 == 1 ? 30 : (x + y) % 9 == 5 ? -14 : 0;
            return Rgb(r + v, g + v, b + v);
        }
        var (_, _, _, dx, dy) = Facet(4192, x, y, 12);
        v += System.Math.Clamp((-dx - dy) / 6, -1, 1) * 13;
        double k = 0.86;
        if (metal == Metal.Iron) k = 0.74;
        r *= k; g *= k; b *= k;
        int streak = (x + y) % 13;
        v += streak is 2 or 3 ? (metal == Metal.Steel ? 48 : metal == Metal.Iron ? 14 : 30) : streak == 8 ? -18 : 0;
        double fleck = Hashing.Unit(4193, x, y, 2), patch = Fbm(4194, x + 0.5, y + 0.5, 8);
        switch (metal)
        {
            case Metal.Copper:
                if (patch > 0.62) { r -= 30; g -= 26; b -= 18; }              // angelaufen
                if (fleck < 0.018) return Rgb(104 + v, 138 + v, 112 + v);     // Grünspan
                break;
            case Metal.Bronze:
                if (patch > 0.62) { r -= 34; g -= 22; b -= 6; }               // oliv angelaufen
                if (fleck < 0.03) return Rgb(92 + v, 80 + v, 38 + v);
                break;
            case Metal.Iron:
                if (fleck < 0.03 || patch > 0.68) return Rgb(138 + v, 86 + v, 54 + v); // Rost
                break;
        }
        return Rgb(r + v, g + v, b + v);
    }

    /// <summary>Knolle: außen helle Rinde, rechts unten aufgeschlagen, sodass man den Stein sieht.</summary>
    private static (byte R, byte G, byte B, byte A) Nodule32(int x, int y, Flintlike look)
    {
        double px = x + 0.5, py = y + 0.5;
        double dx = (px - 16) / 12.5, dy = (py - 17) / 10;
        double d = dx * dx + dy * dy + (Fbm(4201, px, py, 8) - 0.5) * 0.7;
        if (d > 1) return Clear;
        double split = dx * 0.75 + dy * 0.45 + (Fbm(4202, px, py, 8) - 0.5) * 0.5;
        var texel = split > -0.08 ? Knapped32(4203, x, y, look) : Cortex32(x, y);
        double light = d > 0.78 ? 0.68 : -dx - dy > 0.45 ? 1.14 : 1.0;
        if (split is > -0.17 and <= -0.08) return Rgb(look.Edge.R, look.Edge.G, look.Edge.B); // Bruchkante
        return Rgb(texel.R * light, texel.G * light, texel.B * light);
    }

    /// <summary>Gestein mit Feuersteinknollen: dunkel, mit heller Rinde darum.</summary>
    private static (byte R, byte G, byte B, byte A) Vein32(int x, int y)
    {
        var (cell, near, _, _, _) = Facet(4211, x, y, 7);
        double size = 2.6 + Hashing.Unit(4211, cell, 0, 7) * 2.8 + (Fbm(4212, x + 0.5, y + 0.5, 4) - 0.5) * 2.4;
        if (near < size) return Knapped32(4213, x, y, FlintLook);
        if (near < size + 1.5) return Cortex32(x, y);
        return Limestone(x + 0.5, y + 0.5); // steckt im Kalkstein, also genau dessen Bild
    }

    /// <summary>Geklopftes Teil nach seiner Vorlage, mit ausgesplittertem Rand und heller Schneide.</summary>
    private static (byte R, byte G, byte B, byte A) Head32(System.Func<int, int, bool> cell, int x, int y, Flintlike look)
    {
        bool In(int px, int py) => px >= 0 && py >= 0 && px < 32 && py < 32 && cell(px / 2, py / 2);
        if (!In(x, y)) return Clear;
        int open = (In(x - 1, y) ? 0 : 1) + (In(x + 1, y) ? 0 : 1) + (In(x, y - 1) ? 0 : 1) + (In(x, y + 1) ? 0 : 1);
        bool outer = open > 0;
        if (open == 1 && Hashing.Unit(4221, x, y, 1) < 0.22) return Clear; // Zacken, ohne dünne Stellen zu zerlöchern
        bool rim = outer || !In(x - 2, y) || !In(x + 2, y) || !In(x, y - 2) || !In(x, y + 2);
        return rim ? KnappedEdge32(x, y, look) : Knapped32(4222, x, y, look);
    }

    private static (byte R, byte G, byte B, byte A) StoneHead32(System.Func<int, int, bool> cell, int x, int y)
    {
        bool In(int px, int py) => px >= 0 && py >= 0 && px < 32 && py < 32 && cell(px / 2, py / 2);
        if (!In(x, y)) return Clear;
        bool rim = !In(x - 2, y) || !In(x + 2, y) || !In(x, y - 2) || !In(x, y + 2);
        return Ground32(x, y, rim);
    }
}
