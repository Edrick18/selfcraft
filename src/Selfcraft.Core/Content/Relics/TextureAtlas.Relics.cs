using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.RelicTiles;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Die Oberflächen des Pakets Relics (<see cref="RelicTiles"/>), 32 × 32, nahtlos: Schiffsholz, rostiges Blech, Segeltuch, Fossilien.</summary>
public static partial class TextureAtlas
{
    /// <summary>Weiches Rauschen, das sich über die Kachel schließt, −0,5 bis 0,5.</summary>
    private static double Wrap(int seed, double x, double y, int cx, int cy)
    {
        int nx = 32 / cx, ny = 32 / cy;
        double fx = (x + 0.5) / cx, fy = (y + 0.5) / cy;
        int ix = (int)System.Math.Floor(fx), iy = (int)System.Math.Floor(fy);
        double tx = fx - ix, ty = fy - iy;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        double At(int i, int j) => Hashing.Unit(seed, (i % nx + nx) % nx, 7, (j % ny + ny) % ny);
        return (At(ix, iy) * (1 - tx) + At(ix + 1, iy) * tx) * (1 - ty) + (At(ix, iy + 1) * (1 - tx) + At(ix + 1, iy + 1) * tx) * ty - 0.5;
    }

    /// <summary>Waagerechte Planken, vier je Block: ausgewaschene Maserung, dunkle Fugen, Nagelköpfe an den Stößen.</summary>
    private static (double R, double G, double B) ShipWood(int seed, int x, int y, double r, double g, double b)
    {
        int plank = y / 8, py = y % 8, butt = plank * 13 % 32, along = (x - butt + 32) % 32;
        double grain = Wrap(seed + plank, x, y * 2 % 32, 16, 2), fine = Hashing.Unit(seed + 9, x / 3, y, plank) - 0.5, n = Hashing.Unit(seed, x, y, 1) - 0.5;
        double k = 0.94 + Hashing.Unit(seed, plank, 5, 3) * 0.16 + grain * 0.24 + fine * 0.1 + n * 0.06;
        if (py == 0) k *= 0.5;
        else if (py == 7) k *= 0.82;
        else if (py == 1) k *= 1.07;
        if (along == 0 && py > 0) k *= 0.58;
        if (along is 2 or 29 && py is 2 or 5) return (74 + n * 20, 50 + n * 14, 38); // verrostete Nägel
        return (r * k, g * k, b * k);
    }

    /// <summary>Algen, Seepocken und Kalkröhren über einer Oberfläche.</summary>
    private static (double R, double G, double B) Grown(int seed, int x, int y, (double R, double G, double B) on)
    {
        double weed = Wrap(seed + 31, x, y, 8, 8) + Wrap(seed + 32, x, y, 4, 4) * 0.5, n = Hashing.Unit(seed + 33, x, y, 1) - 0.5;
        for (int j = -1; j <= 1; j++) // Seepocken: kleine helle Ringe mit dunklem Mund
        for (int i = -1; i <= 1; i++)
        {
            int cx = (x / 8 + i + 4) % 4, cy = (y / 8 + j + 4) % 4;
            if (Hashing.Unit(seed + 34, cx, 1, cy) > 0.42) continue;
            double dx = (x / 8 + i) * 8 + 1.5 + Hashing.Unit(seed + 34, cx, 2, cy) * 5 - x, dy = (y / 8 + j) * 8 + 1.5 + Hashing.Unit(seed + 34, cx, 3, cy) * 5 - y;
            double d = System.Math.Sqrt(dx * dx + dy * dy);
            if (d < 0.8) return (70, 66, 58);
            if (d < 2.3) return (186 + n * 26, 180 + n * 26, 164 + n * 24);
        }
        if (weed > 0.05) return weed > 0.22 ? (58 + n * 18, 84 + n * 26, 44 + n * 14) : (84 + n * 18, 100 + n * 22, 56 + n * 14);
        return (on.R * 0.82, on.G * 0.9, on.B * 0.84);
    }

    private static (double R, double G, double B) Plate(int seed, int x, int y)
    {
        double rust = Wrap(seed, x, y, 8, 8) + Wrap(seed + 1, x, y, 4, 4) * 0.6, n = Hashing.Unit(seed + 2, x, y, 1) - 0.5, run = Wrap(seed + 3, x, y, 2, 16) * 0.5;
        bool seam = y % 16 == 0 || x == 0;
        bool rivet = (y % 16 is 2 or 3 && x % 4 is 1 or 2 && y % 16 is 2 or 3) || (x is 2 or 3 && y % 4 is 1 or 2);
        var c = rust + run > 0.06 ? (R: 138 + n * 30, G: 72 + n * 20, B: 40 + n * 12) : rust + run > -0.2 ? (R: 104 + n * 22, G: 62 + n * 14, B: 46 + n * 10) : (R: 72 + n * 12, G: 66 + n * 12, B: 64 + n * 12);
        double k = seam ? 0.55 : rivet ? (y % 16 == 2 || y % 4 == 1 && x is 2 or 3 ? 1.25 : 0.84) : 1;
        return (c.R * k, c.G * k, c.B * k);
    }

    private static readonly (double R, double G, double B)[] HostColors = [(186, 176, 152), (196, 160, 112), (88, 94, 102), (104, 98, 92)];

    /// <summary>Gestein in Lagen, wie Fossilien darin liegen.</summary>
    private static (double R, double G, double B) HostRock(int host, int x, int y)
    {
        int seed = 44200 + host * 7;
        var c = HostColors[host];
        double bed = Wrap(seed, x, y, 16, 4), n = Hashing.Unit(seed + 1, x, y, 1) - 0.5, soft = Wrap(seed + 2, x, y, 8, 8);
        double k = 1 + bed * 0.2 + soft * 0.1 + n * (host == 1 ? 0.14 : 0.08) - (host >= 2 && Hashing.Unit(seed + 3, x / 8, y, 2) < 0.16 ? 0.16 : 0);
        return (c.R * k, c.G * k, c.B * k);
    }

    /// <summary>Spirale eines Ammoniten: 0 außerhalb, sonst Helligkeit mit Rippen; (x, y) von der Mitte.</summary>
    private static double Coil(double x, double y, double size)
    {
        double r = System.Math.Sqrt(x * x + y * y), turn = System.Math.Atan2(y, x) / (2 * System.Math.PI);
        if (r > size || r > size * (0.82 + 0.18 * ((turn + 1) % 1))) return 0;
        double wind = System.Math.Log(System.Math.Max(r, 0.4) / size) / System.Math.Log(1.9) - turn;
        double groove = wind - System.Math.Floor(wind);
        double rib = System.Math.Sin(turn * 2 * System.Math.PI * 14) * 0.13;
        return groove is < 0.13 or > 0.93 ? 0.55 : 0.92 + rib + (groove < 0.5 ? groove : 1 - groove) * 0.35;
    }

    private static Texel BuriedTexel(int host, int family, int x, int y)
    {
        var rock = HostRock(host, x, y);
        double n = Hashing.Unit(44260 + host, x, y, 3) - 0.5;
        Texel Of((double R, double G, double B) c, double k) => Rgb(c.R * k, c.G * k, c.B * k);
        switch (family)
        {
            case 0: // ein Rippenbogen und zwei Wirbel schauen aus dem Stein
            {
                for (int i = 0; i < 4; i++)
                {
                    double bow = 5 + i * 6.5 + System.Math.Sin(y / 32.0 * System.Math.PI) * 3.4, d = x - bow;
                    if (y > 7 && y < 25 - i * 2 && System.Math.Abs(d) < 1.3) return Of((214, 190, 146), 0.94 + n * 0.14 - (d > 0.5 ? 0.2 : 0));
                    if (y > 7 && y < 25 - i * 2 && d is >= 1.3 and < 2.3) return Of(rock, 0.66);
                }
                if (y is >= 3 and <= 6 && x % 7 is >= 1 and <= 5) return Of((206, 180, 134), 0.96 + n * 0.14 - (y == 6 ? 0.2 : 0));
                return Of(rock, y is 2 or 7 ? 0.84 : 1);
            }
            case 1: // ein Ammonit und der Rand eines zweiten
            {
                double a = Coil(x - 12.5, y - 13.5, 9.5), b = Coil(x - 26, y - 26.5, 5.5), k = System.Math.Max(a, b);
                if (k > 0) return Of((196, 164, 118), k + n * 0.1);
                bool edge = Coil(x - 13.5, y - 14.5, 9.8) > 0 || Coil(x - 27, y - 27.5, 5.8) > 0;
                return Of(rock, edge ? 0.68 : 1);
            }
            default: // ein Farnwedel als dunkler Abdruck
                return Of(Frond(x, y, 15.5) ? (66, 54, 44) : rock, 1 + n * 0.1);
        }
    }

    /// <summary>Farnwedel von unten nach oben durch die Kachel.</summary>
    private static bool Frond(int x, int y, double middle)
    {
        double axis = middle + System.Math.Sin(y * 0.11) * 2.2, d = System.Math.Abs(x + 0.5 - axis), rise = (31 - y) / 31.0;
        if (y is < 2 or > 30) return false;
        if (d < 0.9) return true;
        double reach = 11.5 * System.Math.Sin(System.Math.Min(1, (1 - rise) * 1.5 + 0.06) * System.Math.PI / 2) * (y < 26 ? 1 : 0.3);
        double leaf = (y + d * 0.55) % 4;
        return d < reach && leaf < 1.9 - d / reach * 0.7;
    }

    private static Texel PrintTexel(int k, int x, int y)
    {
        var rock = HostRock(k is 0 or 3 ? 3 : 0, x, y);
        double n = Hashing.Unit(44290 + k, x, y, 3) - 0.5, px = x + 0.5 - 16, py = y + 0.5 - 16;
        (double R, double G, double B) ink = k switch { 0 => (52, 44, 38), 1 => (116, 76, 42), 2 => (106, 72, 44), _ => (70, 50, 34) };
        bool on = false;
        switch (k)
        {
            case 0: on = Frond(x, y, 15.5); break;
            case 1: // Fisch nach links: Kopf, Gräten, Schwanz
            {
                double body = 6.2 * System.Math.Sqrt(System.Math.Max(0, 1 - px * px / 130)) * (px < 0 ? 1 : 1 - px / 16);
                on = px > -11.4 && px < 9 && System.Math.Abs(py) < 0.9
                    || px is > -6 and < 8 && System.Math.Abs(py) < body && (x + (int)(System.Math.Abs(py) * 0.5)) % 3 == 0
                    || px is > -11.5 and <= -6 && System.Math.Abs(py) < body && !(System.Math.Abs(px + 8.5) < 1 && System.Math.Abs(py + 1.4) < 1)
                    || px is >= 8 and < 14 && System.Math.Abs(py) < (px - 7) * 1.05 && System.Math.Abs(py) > (px - 10.5) * 0.9 && (y + x) % 2 == 0
                    || px is > -2 and < 4 && py < -body && py > -body - 3 + System.Math.Abs(px - 1) * 0.6 && x % 2 == 0;
                break;
            }
            case 2: // Libelle mit vier Flügeln
            {
                on = System.Math.Abs(px) < 1.2 && py is > -7 and < 12 && y % 3 != 2 || px * px + (py + 8) * (py + 8) < 4.5;
                foreach (double tilt in new[] { -0.32, 0.24 })
                {
                    double along = System.Math.Abs(px), across = py + 3.4 - along * tilt - (tilt > 0 ? 2.4 : 0);
                    if (along is > 1 and < 14.5 && System.Math.Abs(across) < 2.3 * System.Math.Sqrt(System.Math.Max(0, 1 - System.Math.Pow((along - 8.5) / 6.4, 2))) + 0.35)
                        on |= System.Math.Abs(System.Math.Abs(across) - 1.9) < 0.6 || (x + y * 2) % 4 == 0 || System.Math.Abs(across) < 0.4;
                }
                break;
            }
            default: // Blatt mit Adern
            {
                double w = 8.6 * System.Math.Sin(System.Math.Clamp((py + 12) / 23, 0, 1) * System.Math.PI) * (py < 0 ? 0.92 : 1);
                on = System.Math.Abs(px) < w && py is > -12 and < 11;
                bool vein = System.Math.Abs(px) < 0.7 || (y + (int)(System.Math.Abs(px) * 0.8)) % 5 == 0;
                if (on && vein) return Rgb(34 + n * 10, 26 + n * 8, 20);
                on |= System.Math.Abs(px) < 0.8 && py is >= 11 and < 15;
                break;
            }
        }
        double shade = 1 + n * 0.14;
        return on ? Rgb(ink.R * shade, ink.G * shade, ink.B * shade) : Rgb(rock.R, rock.G, rock.B);
    }

    internal static Texel RelicTexel(int k, int x, int y)
    {
        int seed = 44000 + k * 29;
        double n = Hashing.Unit(seed, x, y, 1) - 0.5, soft = Wrap(seed + 1, x, y, 8, 8), wide = Wrap(seed + 2, x, y, 16, 16);
        static Texel Of((double R, double G, double B) c) => Rgb(c.R, c.G, c.B);
        if (k is >= T.Buried and < T.Bone) return BuriedTexel((k - T.Buried) / 3, (k - T.Buried) % 3, x, y);
        if (k >= T.Print) return PrintTexel(k - T.Print, x, y);
        switch (k)
        {
            case 0: return Of(ShipWood(seed, x, y, 138, 118, 92)); // verwittert, graubraun
            case 1: return Of(Grown(seed, x, y, ShipWood(44000, x, y, 118, 100, 76)));
            case 2: // Spantholz: ein Balken, dunkel vom Teer, lange Risse
            {
                double grain = Wrap(seed + 3, x, y, 2, 16), crack = Hashing.Unit(seed + 4, x, 1, 1) < 0.14 && Wrap(seed + 5, x, y, 4, 8) > -0.1 ? 0.55 : 1;
                return Tone(92, 70, 50, (1 + grain * 0.34 + n * 0.08) * crack);
            }
            case 3: return Of(Plate(seed, x, y));
            case 4: return Of(Grown(seed, x, y, Plate(44087, x, y)));
            case 5: // Leinwand: Fäden, Stockflecken, eine genähte Bahn
            {
                double weave = (x + y) % 2 == 0 ? 0.03 : -0.03, stain = soft + wide * 0.8;
                var c = stain > 0.3 ? (R: 146.0, G: 132.0, B: 102.0) : stain > 0.12 ? (R: 176.0, G: 164.0, B: 132.0) : (R: 200.0, G: 190.0, B: 162.0);
                double k5 = 1 + weave + n * 0.05 + (x % 16 == 0 ? -0.22 : x % 16 == 1 && y % 4 < 2 ? -0.14 : 0);
                return Rgb(c.R * k5, c.G * k5, c.B * k5);
            }
            case 6: // Reif und Eis auf den Planken
            {
                var wood = ShipWood(44000, x, y, 124, 116, 106);
                double frost = System.Math.Clamp(soft * 1.5 + wide + 0.42 + n * 0.3, 0, 1) * 0.78;
                return Rgb(wood.R + (214 - wood.R) * frost, wood.G + (230 - wood.G) * frost, wood.B + (240 - wood.B) * frost);
            }
            case 7: return Tone(178, 100, 64, 1 + n * 0.07 + soft * 0.18 + (y % 8 == 0 ? -0.1 : 0)); // gebrannter Ton, Drehrillen
            case T.Plinth or T.Plinth + 2 or T.Plinth + 4: // Seite: Fußleiste, Spiegel, Deckplatte
            {
                int kind = (k - T.Plinth) / 2;
                double line = y is 4 or 26 ? 0.62 : y is 5 or 27 ? 1.14 : x is >= 5 and <= 26 && y is >= 8 and <= 23 ? (x == 5 || y == 8 ? 0.66 : x == 26 || y == 23 ? 1.16 : 0.96) : 1;
                return PlinthTone(kind, seed, x, y, line, n);
            }
            case T.Plinth + 1 or T.Plinth + 3 or T.Plinth + 5:
            {
                int edge = System.Math.Min(System.Math.Min(x, 31 - x), System.Math.Min(y, 31 - y));
                return PlinthTone((k - T.Plinth) / 2, seed, x, y, edge == 2 ? 0.74 : edge < 2 ? 1.06 : 1, n);
            }
            case T.Bone: // versteinert: ocker bis braun, feine Risse
                return Tone(202, 176, 132, 1 + soft * 0.2 + wide * 0.14 + n * 0.09 + (Hashing.Unit(seed + 6, x / 2, y / 5, 2) < 0.07 ? -0.26 : 0));
            case T.DustyBone: // noch voll Gesteinsstaub
                return soft + n * 0.5 > 0.02 ? Tone(182, 174, 158, 1 + n * 0.12) : Tone(190, 168, 130, 1 + n * 0.1);
            case T.Shell:
                return Tone(198, 166, 120, 1 + soft * 0.16 + n * 0.08 + (x % 4 == 0 ? -0.12 : 0));
            case T.Carbon:
                return Tone(70, 58, 48, 1 + soft * 0.24 + n * 0.14);
            case T.Mother: // die Platte hinter Wandstücken
                return Of(HostRock(0, x, y));
            case T.Dark:
                return Tone(38, 32, 28, 1 + n * 0.16);
            case T.Hair: // Borsten
                return Tone(176, 132, 82, 1 + (x % 3 == 0 ? -0.24 : 0) + n * 0.12);
        }
        return Rgb(200, 200, 200);
    }

    private static Texel PlinthTone(int kind, int seed, int x, int y, double k, double n)
    {
        if (kind == 0) return Tone(110, 74, 46, k * (1 + Wrap(seed + 7, x, y, 16, 2) * 0.24 + n * 0.05));
        if (kind == 1) return Tone(146, 142, 134, k * (1 + Wrap(seed + 7, x, y, 4, 4) * 0.12 + n * 0.08));
        double vein = System.Math.Abs(Wrap(seed + 8, x + y * 0.5, y, 16, 8));
        return Tone(222, 218, 210, k * (1 + n * 0.03 - (vein < 0.03 ? 0.14 : 0)));
    }
}
