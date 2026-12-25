using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Räuchern: Kacheln 0–19 ihres Bereichs
public static partial class TextureAtlas
{
    private static Texel? SmokeTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 12400 + k * 41;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case Larder.SmokeWood: // Stangen, vom Rauch gebräunt: Maserung waagerecht, rußige Flecken
            {
                double grain = Value(seed, x * 0.125, y, 8) * 13 + Value(seed + 1, x * 0.25, y, 4) * 9;
                double soot = System.Math.Max(0, Fbm(seed + 5, x, y) + 0.15) * -34;
                return Tone((116, 82, 52), grain + soot + (Value(seed + 2, x * 0.125, y, 2) > 0.7 ? -22 : 0) + n * 5);
            }
            case Larder.SmokeBronze: // gehämmert: flache Dellen, jede fängt das Licht anders
            {
                var c = Cells(seed, x, y, 8);
                double dent = (c.Cx - x + c.Cy - y) * 3.2, edge = c.D2 - c.D1 < 1 ? 14 : 0;
                double tone = (Hashing.Unit(seed, c.Id, 0, 2) - 0.5) * 16 + dent + edge + n * 4;
                return Rgb(168 + tone, 112 + tone * 0.85, 52 + tone * 0.55);
            }
            case Larder.SmokeSoot: // dieselbe Bronze unter Ruß, an ein paar Stellen blank
            {
                double worn = Fbm(seed, x, y, 8);
                return worn > 0.42 ? Rgb(112 + n * 9, 76 + n * 7, 40 + n * 5) : Tone((48, 40, 34), worn * 16 + n * 6);
            }
            case Larder.SmokeChips: // Hobelspäne und Splitter kreuz und quer, manche angekohlt
            {
                var c = Cells(seed, x, y, 4);
                double kind = Hashing.Unit(seed, c.Id, 0, 3), lie = Hashing.Unit(seed, c.Id, 0, 4) < 0.5 ? x - c.Cx : y - c.Cy;
                double light = lie * 7 + n * 6 + (c.D2 - c.D1 < 0.8 ? -38 : 0);
                return kind < 0.3 ? Tone((74, 52, 38), light * 0.7) : kind < 0.62 ? Tone((146, 104, 64), light) : Tone((190, 148, 98), light);
            }
            case Larder.SmokeGlow: // Glut zwischen verkohlten Spänen: hell nur in den Ritzen
            {
                var c = Cells(seed, x, y, 8);
                double gap = System.Math.Clamp(1 - (c.D2 - c.D1) / 2.6, 0, 1), heat = gap * (0.75 + 0.35 * Value(seed + 3, x, y, 8));
                double coal = 26 + Hashing.Unit(seed, c.Id, 0, 5) * 20 + n * 5;
                return Rgb(coal + 24 + heat * 205, coal * 0.8 + heat * 92, coal * 0.72 + heat * 14);
            }
            case Larder.SmokeRawMeat: // roh, matter als in der Hand: am Haken hängt viel davon nebeneinander. Das Fett zieht in dünnen Streifen durch
            {
                double fibre = Value(seed, x * 0.25, y, 4) * 9 + Value(seed + 1, x * 0.5, y, 2) * 5 + n * 4;
                double at = y + Value(seed + 2, x, y, 16) * 5, line = at - System.Math.Floor(at / 9) * 9;
                bool streak = line < 1.5 && Value(seed + 3, x, y, 8) > -0.35;
                return streak ? Rgb(198 + fibre, 158 + fibre, 128 + fibre) : Rgb(150 + fibre, 72 + fibre * 0.7, 62 + fibre * 0.6);
            }
            case Larder.SmokeRawRim: // Fettrand: längliche Streifen von cremefarbenem Fett und Fleisch, keine glatte Fläche
            {
                double band = Value(seed, x, y * 0.25, 4) * 0.7 + Value(seed + 1, x, y * 0.5, 8) * 0.5, light = Fbm(seed + 2, x, y, 8) * 9 + n * 4;
                double s = System.Math.Clamp((band + 0.12) * 3.5, 0, 1);
                return Rgb(156 + 44 * s + light, 84 + 88 * s + light, 70 + 64 * s + light);
            }
            case Larder.SmokeMeat: // angetrocknet
                return SmokedFlesh(seed, x, y, n, (130, 58, 47), 0.45);
            case Larder.SmokeMeat + 1: // halb geräuchert: rotbraun
                return SmokedFlesh(seed, x, y, n, (100, 46, 34), 0.28);
            case Larder.SmokeMeat + 2: // fertig: fast schwarze Kruste, in den Falten ein roter Schein
                return SmokedFlesh(seed, x, y, n, (66, 36, 28), 0.16);
            case Larder.SmokeBird: // Haut im Rauch: golden
                return SmokedSkin(seed, px, py, x, y, n, (218, 158, 86));
            case Larder.SmokeBird + 1: // und dann kastanienbraun
                return SmokedSkin(seed, px, py, x, y, n, (158, 88, 40));
            case Larder.SmokeFishSkin:
                return SmokedScales(seed, x, y, n, (190, 148, 78));
            case Larder.SmokeFishSkin + 1:
                return SmokedScales(seed, x, y, n, (138, 88, 38));
            case Larder.SmokeFillet:
                return SmokedFlakes(seed, x, y, n, (228, 164, 100));
            case Larder.SmokeFillet + 1:
                return SmokedFlakes(seed, x, y, n, (194, 112, 54));
            case Larder.SmokeRind: // Käse: erst goldgelb
                return Tone((220, 166, 88), Fbm(seed, x, y) * 16 + n * 4);
            case Larder.SmokeRind + 1: // dann braun wie Leder, mit dem Abdruck der Bretter
                return Tone((152, 92, 46), Fbm(seed, x, y) * 20 + ((py & 7) == 0 ? -10 : 0) + n * 5);
            case Larder.SmokeHamRind: // Schwarte mit eingeschnittenen Rauten, darin schaut der bräunliche Speck heraus
            {
                int a = Wrap(px + py, 16), b = Wrap(px - py, 16);
                double light = Fbm(seed, x, y, 8) * 13 + n * 5;
                if (a < 2 || b < 2) return Tone((172, 112, 58), light + (a == 0 || b == 0 ? -26 : 0));
                return Tone((98, 50, 30), light + (a < 4 || b < 4 ? 10 : 0));
            }
            case Larder.SmokeHamCut: // Anschnitt: rosarot, die Muskeln durch helle Bänder getrennt
            {
                var c = Cells(seed, x, y, 16);
                double light = Fbm(seed + 3, x, y, 8) * 12 + (Hashing.Unit(seed, c.Id, 0, 7) - 0.5) * 26 + n * 5;
                return c.D2 - c.D1 < 1.2 ? Rgb(226 + n * 6, 178 + n * 6, 150 + n * 6) : Rgb(178 + light, 74 + light * 0.7, 68 + light * 0.65);
            }
            default:
                return null;
        }
    }

    /// <summary>Fleisch im Rauch: Fasern waagerecht, darin noch etwas vom hellen Fett (<paramref name="fat"/>), das mit nachdunkelt.</summary>
    private static Texel SmokedFlesh(int seed, double x, double y, double n, (int R, int G, int B) c, double fat)
    {
        double fibre = Value(seed, x * 0.25, y, 4) * 12 + Value(seed + 1, x * 0.5, y, 2) * 7, vein = Value(seed + 2, x, y, 8) * 0.6 + Value(seed + 3, x, y, 4) * 0.4;
        double k = vein > 0.4 ? fat : 0, light = fibre * (0.4 + c.R / 190.0) + n * 4;
        return Rgb(c.R + (214 - c.R) * k + light, c.G + (164 - c.G) * k + light * 0.6, c.B + (112 - c.B) * k + light * 0.5);
    }

    /// <summary>Haut vom Geflügel: Pünktchen der Federn, das Fett darunter glänzt.</summary>
    private static Texel SmokedSkin(int seed, int px, int py, double x, double y, double n, (int R, int G, int B) c)
    {
        double k = 1 + Fbm(seed, x, y, 8) * 0.13 + n * 0.03 + (Value(seed + 4, x, y, 8) > 0.55 ? 0.14 : 0);
        if (Wrap(px + py / 3 % 2, 4) == 1 && Wrap(py, 3) == 1) k *= 0.88;
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    /// <summary>Fischhaut: Reihen von Schuppen, jede mit einem goldenen Rand.</summary>
    private static Texel SmokedScales(int seed, double x, double y, double n, (int R, int G, int B) c)
    {
        int row = (int)(y / 4);
        double sx = (x + (row & 1) * 2) % 4 - 2, sy = y - row * 4;
        double rim = System.Math.Abs(System.Math.Sqrt(sx * sx + sy * sy) - 3) < 0.7 ? 24 : 0;
        return Tone(c, rim - sy * 5 + 8 + Fbm(seed, x, y, 8) * 14 + n * 4);
    }

    /// <summary>Fischfleisch, das in Lagen auseinandergeht.</summary>
    private static Texel SmokedFlakes(int seed, double x, double y, double n, (int R, int G, int B) c)
    {
        double at = x + System.Math.Abs(y - 16) * 0.5 + Value(seed, x, y, 8) * 1.2, line = at - System.Math.Floor(at / 8) * 8;
        return Tone(c, (line < 1 ? -34 : line < 2.2 ? 14 : 0) + Fbm(seed, x, y, 8) * 10 + n * 4);
    }
}
