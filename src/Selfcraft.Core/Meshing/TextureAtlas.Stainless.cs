using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Moderne: Oberflächen der Gruppe „Edelstahl“ (Kacheln 0–63 der Gruppe, keine Symbole). Ein Modellpixel sind zwei Bildpunkte.</summary>
public static partial class TextureAtlas
{
    /// <summary>Edelstahl: heller und kühler als Stahl, ohne Rost; stumpf wird er nur vom Anfassen.</summary>
    private static readonly MetalLook StainlessLook = new((191, 197, 200), (168, 174, 178), (142, 140, 134), 0);

    /// <summary>
    /// Gebürstetes Blech: viele feine Striche in eine Richtung (<paramref name="along"/>), die mitten im Blech anfangen und aufhören, darüber breite, matte
    /// Schlieren vom Wischen und einzelne feine Kratzer. Wenig Gegensatz: Aus der Ferne ist es eine ruhige, matte Fläche.
    /// </summary>
    private static Texel Brushed(int seed, int along, int across, double light = 0, double smear = 1, MetalLook? look = null)
    {
        double x = along + 0.5, y = across + 0.5;
        int run = Wrap(along + (int)(Hashing.Unit(seed, across, 0, 5) * 32), 32) / 8;
        light += (Hashing.Unit(seed, across, run, 1) - 0.5) * 13 + (Hashing.Unit(seed, across, 0, 2) - 0.5) * 12 + (Hashing.Unit(seed, along, across, 3) - 0.5) * 7;
        double cloud = Fbm(seed + 11, x, y, 16), wiped = Value(seed + 17, x + y, y, 8);
        light += (cloud * 9 + wiped * 5) * smear;
        double scratch = Hashing.Unit(seed, Wrap(along + across / 3, 32) / 10, across, 8);
        if (scratch < 0.012) light += 16; else if (scratch > 0.988) light -= 13;
        var m = look ?? StainlessLook;
        return MetalLit(Blend(m.Body, m.Dull, 0.4 + cloud * 0.7), light);
    }

    /// <summary>
    /// Runder Nietkopf von drei Bildpunkten um die Mitte (0 | 0): Zuschlag zum Licht, 0 daneben. Das Licht fällt von oben links, unten rechts liegt ein
    /// schmaler Schatten.
    /// </summary>
    private static double Rivet(int dx, int dy)
    {
        int ax = System.Math.Abs(dx), ay = System.Math.Abs(dy);
        if (ax > 2 || ay > 2 || ax == 2 && ay == 2) return 0;
        if (ax == 2 || ay == 2) return dx + dy > 0 ? -24 : -5;
        return 12 - (dx + dy) * 13;
    }

    /// <summary>Farbe der Eissorten: gefroren, die weiche Masse ist etwas satter; dahinter die der Früchte.</summary>
    private static readonly (int R, int G, int B)[]
        IceTint = [(222, 170, 180), (196, 178, 206), (236, 220, 168), (234, 214, 172)],
        IceFruit = [(168, 38, 52), (98, 62, 118), (228, 182, 72), (214, 146, 46)];

    private static Texel? StainlessTexel(int k, int px, int py)
    {
        int seed = 15210 + k * 37;
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 1) - 0.5;
        if (k is >= Stainless.TileIce0 and < Stainless.TileIce0 + IceCream.SortCount) // gefroren: feine Kristalle, vom Löffel rau aufgerissen
        {
            double rough = Value(seed + 2, x, y, 4) * 9 + Value(seed + 3, x, y, 2) * 8 + grit * 14, fleck = Hashing.Unit(seed, px / 2, py / 2, 4);
            int sort = k - Stainless.TileIce0;
            var c = fleck > 0.93 && sort != 3 ? Blend(IceTint[sort], IceFruit[sort], 0.45) : Blend(IceTint[sort], (244, 244, 246), System.Math.Max(0, rough) * 0.02);
            return MetalLit(c, rough);
        }
        if (k is >= Stainless.TileMix0 and < Stainless.TileMix0 + IceCream.SortCount) // weich: glatt gerührt, Schlieren vom Löffel
        {
            int sort = k - Stainless.TileMix0;
            double swirl = System.Math.Sin((Fbm(seed + 2, x, y, 16) * 5 + (x + y) / 32 * 2) * System.Math.PI);
            return MetalLit(Blend(IceTint[sort], IceFruit[sort], 0.1 + 0.12 * swirl), swirl * 5 + grit * 5);
        }
        if (k is >= Stainless.TileFruit0 and < Stainless.TileFruit0 + IceCream.SortCount)
        {
            double shine = Value(seed + 2, x, y, 4);
            return MetalLit(IceFruit[k - Stainless.TileFruit0], shine * 22 + grit * 16 + (shine > 0.6 ? 22 : 0));
        }
        switch (k)
        {
            case Stainless.TileBrushed: return Brushed(seed, px, py);
            case Stainless.TileShell: return Brushed(seed, py, px, 0, 1.2); // gewalzt, der Strich läuft an der Wand hinauf
            case Stainless.TileEdge: return Brushed(seed, px, py, 13, 0.5);
            case Stainless.TileSheet: return Brushed(seed, px, py, 6, 0.8, StainlessLook with { Body = (194, 201, 205), Dull = (170, 178, 184) });
            case Stainless.TileWall: return StainlessPanel(seed, px, py, true);
            case Stainless.TileWallTop: return StainlessPanel(seed, py, px, false);
            case Stainless.TileIngot: // gegossen und blank geschliffen: heller und kühler als der Stahlbarren, ohne dessen Flecken
                return Brushed(seed, px, py, 6, 0.8, StainlessLook with { Body = (198, 206, 211), Dull = (174, 183, 190) });
            case Stainless.TileChrome: // Ferrochrom: spröde, im Bruch lauter kleine Spiegel
            {
                var cell = Cells(seed, x, y, 4);
                double facet = (Hashing.Unit(seed, cell.Id, 0, 5) - 0.5) * 62, rim = cell.D2 - cell.D1 < 0.5 ? -16 : 0;
                return MetalLit(Blend((142, 146, 152), (112, 114, 120), 0.4 + Fbm(seed + 4, x, y, 16) * 0.7), facet + rim + grit * 16);
            }
            case Stainless.TileLiner: // Innenwanne: glatt weiß lackiert, vom Wischen etwas wolkig, mit einzelnen Kratzern
            {
                double cloud = Fbm(seed + 2, x, y, 16) * 7 + Value(seed + 3, x, y, 8) * 4, scratch = Hashing.Unit(seed, py, px / 7, 4);
                return MetalLit((204, 209, 210), cloud + grit * 5 + (scratch > 0.985 ? -14 : 0));
            }
            case Stainless.TileFrost: // Reif: körnig, bläulich in den Tiefen
            {
                double deep = Value(seed + 2, x, y, 4) * 0.6 + Value(seed + 3, x, y, 2) * 0.5 + grit * 0.7;
                return MetalLit(Blend((232, 238, 242), (200, 214, 225), 0.45 - deep), deep * 7);
            }
            case Stainless.TileSeal: return Moulded(seed, px, py, (52, 53, 55), (py & 3) == 0 ? 6 : 0);
            case Stainless.TileGrille: // Schlitze im Blech, dahinter ist es dunkel und staubig
            {
                int slat = py & 3;
                if (slat is 1 or 2 && (px & 15) is > 0 and < 15) return MetalLit((44, 46, 48), (slat == 1 ? -10 : 6) + grit * 18);
                return Brushed(seed, px, py, slat == 0 ? -10 : 12, 0.5);
            }
            case Stainless.TileGlass: // leeres Standrohr: helles Glas mit einem Lichtstreif
                return MetalLit(Blend((176, 192, 196), (140, 158, 164), px % 8 / 7.0), (px % 8 is 2 ? 24 : 0) + grit * 8);
            case Stainless.TileWeld: // Schweißnaht: Schuppe neben Schuppe, daneben leicht angelaufen
            {
                double bead = System.Math.Sin((px + (py & 7) * 0.25) * System.Math.PI / 2) * 9;
                return Brushed(seed, px, py, bead + 6, 0.4, StainlessLook with { Body = (172, 172, 170), Dull = (142, 138, 134) });
            }
            case Stainless.TileFitting: return Rolled(seed, px, py, StainlessLook with { Body = (150, 155, 159), Dull = (122, 127, 132) }, 0, 0.7);
            case Stainless.TileMark: return Moulded(seed, px, py, (118, 34, 30), 0, 0.1);
            case Stainless.TileScale: // Teilung hinter dem Standrohr: alle vier Pixel ein langer Strich, dazwischen ein kurzer
            {
                bool line = (py & 7) == 0, half = (py & 7) == 4;
                bool drawn = line || half && (px & 7) is >= 2 and <= 5;
                return drawn ? MetalLit((54, 56, 60), grit * 12) : Enamel(seed, px, py, (204, 204, 196));
            }
            case Stainless.TileLampOn: return MetalLit((128, 214, 134), 10 + grit * 14 - (System.Math.Abs(x % 8 - 4) + System.Math.Abs(y % 8 - 4)) * 3);
            case Stainless.TileLampOff: return MetalLit((196, 74, 54), 6 + grit * 14 - (System.Math.Abs(x % 8 - 4) + System.Math.Abs(y % 8 - 4)) * 3);
            case Stainless.TileFace: return FreezerFace(seed, px, py);
            default: return null;
        }
    }

    /// <summary>
    /// Eine Tafel der Wand: gebürstetes Blech mit schmaler, dunkler Fuge und heller Kante, in den vier Ecken eine Niete. Oben und unten
    /// (<paramref name="face"/> falsch) läuft der Strich quer und die Nieten fehlen.
    /// </summary>
    private static Texel StainlessPanel(int seed, int px, int py, bool face)
    {
        // Die Fuge liegt nur rechts und unten, so bleibt sie zwischen zwei Tafeln einen Bildpunkt schmal
        if (px == 31 || py == 31) return MetalLit((104, 108, 112), (Hashing.Unit(seed, px, py, 6) - 0.5) * 12);
        double light = px == 0 || py == 0 ? 14 : px == 30 || py == 30 ? -10 : 0;
        if (face)
        {
            int dx = px < 16 ? px - 4 : px - 26, dy = py < 16 ? py - 4 : py - 26;
            light += Rivet(dx, dy);
            if (dx is >= -1 and <= 1 && dy is > 2 and < 9) light -= (9 - dy) * 0.9; // unter den Nieten läuft es ein wenig nach
        }
        return Brushed(seed, px, py, light);
    }

    /// <summary>Zifferblatt der Truhe: helles Blatt mit Strichen von −30 bis 30 °C, der Bereich der Kälte ist blau unterlegt, der Gefrierpunkt steht oben.</summary>
    private static Texel FreezerFace(int seed, int px, int py)
    {
        double dx = px + 0.5 - 16, dy = 16 - (py + 0.5), r = System.Math.Sqrt(dx * dx + dy * dy), grit = Hashing.Unit(seed, px, py, 1) - 0.5;
        if (r > 15.4) return Moulded(seed, px, py, (52, 53, 55));
        double angle = System.Math.Atan2(dx, dy) * 180 / System.Math.PI; // 0 oben, im Uhrzeigersinn
        double degrees = (angle + 120) / 240 * (Models.FreezerScaleTo - Models.FreezerScaleFrom) + Models.FreezerScaleFrom;
        bool scale = System.Math.Abs(angle) <= 122;
        if (scale && r is > 10 and < 14)
        {
            double near = System.Math.Abs(degrees - System.Math.Round(degrees / 10) * 10);
            if (near < 0.9 + (r > 12 ? 0 : 0.2)) return MetalLit((44, 46, 50), grit * 10);
            if (degrees <= Stainless.FrozenBelow && r > 11.4) return MetalLit((108, 142, 178), grit * 12);
        }
        return Enamel(seed, px, py, (206, 204, 194), r > 14 ? -22 : 0);
    }
}
