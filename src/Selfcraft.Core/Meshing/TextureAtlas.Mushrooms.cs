using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Pilze (<see cref="ShroomParts"/>). Eine Hutkachel zeigt den ganzen Hut von oben, die Mitte in der Mitte: Wenige Zeichnungen (<see cref="ShroomSkin"/>) werden mit den Farben der
/// Art eingefärbt (<see cref="ShroomLook"/>). Unterseiten und Stiele teilen sich viele Arten.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel ShroomTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        if (k < ShroomParts.Under0) return ShroomCap(ShroomLooks.Of(World.Mushrooms.All[k]), 13000 + k * 10, x, y);
        if (k < ShroomParts.Stalk0) return ShroomBelow((ShroomUnder)(k - ShroomParts.Under0), x, y);
        if (k < ShroomParts.Bit0) return ShroomStem((ShroomStalk)(k - ShroomParts.Stalk0), x, y);
        double n = Fbm(13650, x, y, 8);
        if (k != ShroomParts.Bit0) // Tropfen: satt, oben links ein Glanz
        {
            double shine = 1 - Ease(2, 9, System.Math.Sqrt((x - 11) * (x - 11) + (y - 10) * (y - 10)));
            return Shaded(Blend(k - ShroomParts.Bit0 == (int)ShroomBit.RedDrop ? (168, 18, 22) : (232, 178, 40), (255, 236, 214), shine * 0.55), 1 + n * 0.06);
        }
        return Shaded((238, 229, 204), 1 + n * 0.07 + (Cells(13651, x, y, 4).D1 - 1.6) * -0.05);
    }

    private static Texel Shaded((double R, double G, double B) c, double light) => Rgb(c.R * light, c.G * light, c.B * light);

    private static (double R, double G, double B) Blend((double R, double G, double B) a, (double R, double G, double B) b, double t)
    {
        t = System.Math.Clamp(t, 0, 1);
        return (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
    }

    private static double Ease(double from, double to, double x)
    {
        double t = System.Math.Clamp((x - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static Texel ShroomCap(ShroomLook look, int seed, double x, double y)
    {
        (double R, double G, double B) body = look.Base, deep = look.Deep, pale = look.Pale;
        double nx = x / 16 - 1, ny = y / 16 - 1, r = System.Math.Sqrt(nx * nx + ny * ny), n = Fbm(seed, x, y, 16), fine = Fbm(seed + 5, x, y, 4);
        switch (look.Skin)
        {
            case ShroomSkin.Dots: // satte Haut, Mitte dunkler, am Rand kurz gerieft
            {
                var c = Blend(deep, body, Ease(0.05, 0.75, r + n * 0.18));
                double groove = r > 0.84 ? System.Math.Cos(System.Math.Atan2(ny, nx) * 34) * 0.05 : 0;
                return Shaded(c, 1 + fine * 0.05 + groove);
            }
            case ShroomSkin.PaleRim: // matte Haut, oben glatt und satt, zum Rand heller, der äußerste Saum fast weiß
            {
                var c = Blend(Blend(deep, body, Ease(0.05, 0.7, r + n * 0.25)), pale, Ease(0.9, 1.0, r + fine * 0.04) * 0.75);
                return Shaded(c, 1 + n * 0.06 + fine * 0.04);
            }
            case ShroomSkin.Pits: // Wabe: schmale helle Rippen, dunkle Gruben
            {
                var (d1, d2, id, _, _) = Cells(seed, x, y * 0.8, 8); // etwas höher als breit
                double wall = 1 - Ease(0.5, 1.7, d2 - d1);
                var c = Blend(Blend(body, deep, Ease(0.25, 0.8, 1 - d1 / 5.5)), pale, wall);
                return Shaded(c, 1 + fine * 0.07 + (Gen.Hashing.Unit(seed, id, 3, 0) - 0.5) * 0.12 * (1 - wall));
            }
            case ShroomSkin.Leather: // glatt und hell, nur feine, weiche Unebenheiten
            {
                var c = Blend(Blend(body, pale, 0.45 + n * 0.9), deep, Ease(0.1, 0.75, Value(seed + 8, x, y, 6)) * 0.16);
                return Shaded(c, 1 + fine * 0.035);
            }
            case ShroomSkin.Zones: // Zonen quer zum Wuchs, außen ein breiter heller Saum
            {
                double band = System.Math.Sin((r + n * 0.07) * 17) * 0.5 + 0.5;
                var c = Blend(Blend(body, deep, band * 0.55 * (1 - Ease(0.6, 0.85, r))), pale, Ease(0.76, 0.95, r + n * 0.08));
                return Shaded(c, 1 + fine * 0.05 + n * 0.05);
            }
            case ShroomSkin.Quilt: // rissige Felder, zur Mitte dichter
            {
                var (d1, d2, id, _, _) = Cells(seed, x, y, 6);
                double crack = 1 - Ease(0.25, 1.1, d2 - d1);
                var c = Blend(Blend(body, deep, Ease(0.2, 0.9, 1 - r) * 0.5 + (Gen.Hashing.Unit(seed, id, 3, 0) - 0.5) * 0.5), pale, crack * Ease(0, 0.35, r));
                return Shaded(c, 1 + fine * 0.05);
            }
            case ShroomSkin.Scales: // dunkle Schuppen in Ringen, in der Mitte geschlossen
            {
                double turn = System.Math.Atan2(ny, nx) / System.Math.Tau, ring = r * 5 + n * 0.5, row = System.Math.Floor(ring), many = System.Math.Max(3, System.Math.Round(row * 4.2));
                double along = turn * many + (((int)row & 1) == 0 ? 0 : 0.5) + 8, part = along - System.Math.Floor(along), rise = ring - row;
                double scale = r < 0.16 ? 1 : Ease(0.05, 0.3, 0.42 - System.Math.Abs(part - 0.5) - rise * 0.32 + n * 0.12);
                return Shaded(Blend(Blend(body, pale, Ease(0.6, 1, r) * 0.7), deep, scale * 0.85), 1 + fine * 0.06);
            }
            case ShroomSkin.Fibers: // eingewachsene Fasern von der Mitte zum Rand
            {
                double ux = nx / (r + 0.01), uy = ny / (r + 0.01), fiber = Value(seed + 3, 40 + ux * 9 + r, 40 + uy * 9, 1) * 0.6 + Value(seed + 4, 60 + ux * 19 + r * 2, 60 + uy * 19, 1) * 0.4;
                var c = Blend(Blend(deep, body, Ease(0, 0.65, r + n * 0.12)), pale, Ease(0.7, 1.05, r + n * 0.08) * 0.6);
                return Shaded(Blend(c, deep, Ease(0.55, 0.95, fiber) * 0.5), 1 + fine * 0.04);
            }
            case ShroomSkin.Lacquer: // glänzend wie lackiert, Ringe quer zum Wuchs, heller Saum; für Fächer: Nach außen geht es dort immer entlang y
            {
                double out1 = System.Math.Sqrt(ny * ny + nx * nx * 0.12), band = System.Math.Sin((out1 + n * 0.05) * 21) * 0.5 + 0.5, gloss = Ease(0.55, 1, System.Math.Sin((out1 + nx * 0.25) * 8 + 1.2) * 0.5 + 0.5) * (1 - out1);
                var c = Blend(Blend(body, deep, band * 0.5 * (1 - out1) + (1 - out1) * 0.35), pale, Ease(0.86, 0.96, out1 + n * 0.03));
                return Shaded(Blend(c, (250, 220, 196), gloss * 0.4), 1 + fine * 0.03);
            }
            case ShroomSkin.Tufts: // helle Flöckchen, zum Rand hin mehr
            {
                var (d1, _, id, _, _) = Cells(seed, x, y, 5);
                double tuft = Gen.Hashing.Unit(seed, id, 5, 0) < 0.35 + r * 0.7 ? 1 - Ease(0.9, 1.8, d1) : 0;
                var c = Blend(deep, body, Ease(0.05, 0.8, r + n * 0.2));
                return Shaded(Blend(c, pale, tuft * Ease(0.25, 0.6, r)), 1 + fine * 0.06 + n * 0.05);
            }
            case ShroomSkin.Wrinkles: // strahlige Runzeln um die Mitte, am Rand gerieft
            {
                double turn = System.Math.Atan2(ny, nx), fold = System.Math.Sin(turn * 9 + System.Math.Sin(r * 9 + n * 4) * 1.2) * 0.5 + 0.5;
                var c = Blend(Blend(deep, body, Ease(0, 0.6, r)), pale, Ease(0.75, 1, r) * 0.6);
                return Shaded(Blend(c, deep, Ease(0.62, 0.9, fold) * 0.75), 1 + fine * 0.05);
            }
            case ShroomSkin.Hair: // senkrechte Fasern
            {
                double strand = Value(seed + 3, x, y / 7, 2) * 0.65 + Value(seed + 4, x, y / 4, 3) * 0.35;
                return Shaded(Blend(Blend(body, pale, strand * 0.9), deep, Ease(0.6, 0.95, 1 - strand) * 0.6), 1 + fine * 0.03);
            }
            default: // glatt: zur Mitte satter, der Rand heller
            {
                var c = Blend(Blend(deep, body, Ease(0, 0.6, r + n * 0.15)), pale, Ease(0.72, 1.05, r + n * 0.1) * 0.7);
                return Shaded(c, 1 + n * 0.06 + fine * 0.05);
            }
        }
    }

    /// <summary>Lamellen strahlen von der Mitte aus, Leisten laufen am Trichter hinunter, Poren sind feine Punkte.</summary>
    private static Texel ShroomBelow(ShroomUnder under, double x, double y)
    {
        double fine = Fbm(13500, x, y, 4), nx = x / 16 - 1, ny = y / 16 - 1;
        switch (under)
        {
            case ShroomUnder.EggRidges or ShroomUnder.Ash:
            {
                bool egg = under == ShroomUnder.EggRidges;
                double wave = System.Math.Sin((x + System.Math.Sin(y * 0.4) * 0.7) * System.Math.PI / 2); // alle vier Bildpunkte eine Leiste
                return Shaded(egg ? Blend((206, 134, 34), (240, 186, 78), wave * 0.5 + 0.5) : Blend((104, 98, 98), (142, 136, 134), wave * 0.3 + 0.5), 1 + fine * 0.05);
            }
            case ShroomUnder.YellowPores or ShroomUnder.SulphurPores or ShroomUnder.RedPores or ShroomUnder.PinkPores:
            {
                bool pore = ((int)x + ((int)y & 1) * 2) % 4 < 2 && ((int)y & 1) == 0;
                var (light, dark) = under switch
                {
                    ShroomUnder.YellowPores => ((226, 212, 162), (206, 188, 132)),
                    ShroomUnder.RedPores => ((190, 60, 40), (150, 36, 28)),
                    ShroomUnder.PinkPores => ((226, 190, 178), (204, 160, 150)),
                    _ => (((double R, double G, double B))(246, 224, 112), ((double R, double G, double B))(222, 190, 74)),
                };
                return Shaded(pore ? dark : light, 1 + fine * 0.06);
            }
            default: // Lamellen
            {
                var (light, dark) = under switch
                {
                    ShroomUnder.OrangeGills => ((232, 158, 82), (196, 112, 46)),
                    ShroomUnder.BlueGills => ((126, 152, 200), (76, 102, 164)),
                    ShroomUnder.VioletGills => ((128, 92, 158), (84, 54, 118)),
                    ShroomUnder.PinkGills => ((222, 158, 160), (176, 108, 112)),
                    ShroomUnder.DarkGills => ((112, 90, 92), (70, 54, 60)),
                    ShroomUnder.RustGills => ((178, 116, 62), (132, 78, 38)),
                    _ => (((double R, double G, double B))(240, 232, 210), ((double R, double G, double B))(196, 180, 148)),
                };
                double ray = System.Math.Cos(System.Math.Atan2(ny, nx) * 28);
                return Shaded(Blend(dark, light, ray * 0.5 + 0.55), 1 + fine * 0.04);
            }
        }
    }

    /// <summary>Stiele: feine Längsfasern, zum Hut hin heller. Die Kachel liegt über dem ganzen Stiel, unten der Fuß.</summary>
    private static Texel ShroomStem(ShroomStalk stalk, double x, double y)
    {
        ((double R, double G, double B) light, (double R, double G, double B) dark) = stalk switch
        {
            ShroomStalk.Cream => ((224, 206, 168), (178, 148, 104)),
            ShroomStalk.Egg => ((236, 184, 82), (204, 142, 48)),
            ShroomStalk.Orange => ((226, 152, 84), (190, 106, 50)),
            ShroomStalk.Blue => ((126, 150, 196), (78, 102, 160)),
            ShroomStalk.Violet => ((132, 104, 166), (84, 58, 120)),
            ShroomStalk.Pink => ((236, 192, 204), (212, 148, 170)),
            ShroomStalk.Straw => ((222, 198, 148), (158, 120, 74)),
            ShroomStalk.Brown => ((164, 116, 70), (88, 56, 34)),
            ShroomStalk.Ash => ((190, 184, 180), (130, 124, 122)),
            ShroomStalk.BrownNet => ((206, 178, 130), (164, 128, 84)),
            ShroomStalk.RedNet => ((224, 176, 74), (178, 48, 40)), // oben gelb, der Bauch rot
            _ => ((238, 232, 216), (202, 192, 170)),
        };
        double fiber = Value(13600 + (int)stalk, x, y / 6, 2) * 0.6 + Value(13610 + (int)stalk, x, y / 3, 4) * 0.4, foot = Ease(4, 30, y);
        double net = 0;
        if (stalk == ShroomStalk.Cream) // feines helles Netz, das nach unten verschwindet
        {
            var (d1, d2, _, _, _) = Cells(13630, x, y * 0.7, 4);
            net = (1 - Ease(0.2, 0.9, d2 - d1)) * (1 - Ease(14, 26, y)) * 0.35;
        }
        var c = Blend(dark, light, 0.95 - foot * (stalk is ShroomStalk.RedNet or ShroomStalk.Brown or ShroomStalk.Straw ? 0.95 : 0.55) + fiber * 0.35 + net);
        switch (stalk)
        {
            case ShroomStalk.Scabers: // dunkle Schüppchen in Reihen
            {
                var (d1, _, id, _, _) = Cells(13640, x, y, 4);
                c = Blend(c, (92, 70, 58), (1 - Ease(0.6, 1.2, d1)) * Ease(0.25, 0.7, Gen.Hashing.Unit(13641, id, 0, 0)) * 0.9);
                break;
            }
            case ShroomStalk.BrownNet or ShroomStalk.RedNet: // grobes dunkles Netz
            {
                var (d1, d2, _, _, _) = Cells(13642, x, y * 0.7, 3);
                c = Blend(c, stalk == ShroomStalk.RedNet ? (150, 30, 30) : (108, 74, 46), (1 - Ease(0.2, 0.8, d2 - d1)) * 0.45);
                break;
            }
            case ShroomStalk.BlueStain: // unten und an Druckstellen blau angelaufen
                c = Blend(c, (74, 112, 164), Ease(0.3, 0.75, Value(13643, x, y, 8) * 0.55 + foot * 0.55) * 0.85);
                break;
        }
        return Shaded(c, 1 + net * 0.25 + Fbm(13620, x, y, 4) * 0.04);
    }
}
