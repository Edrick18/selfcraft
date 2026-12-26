using System.Collections.Concurrent;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Gruppe „Erze“ (<see cref="Minerals"/>): die Erze neben Kupferkies, Zinn, Hämatit und Steinkohle, gezeichnet wie diese (TextureAtlas.Style.Ore.cs), dazu die
/// Bruchflächen der Brocken und jedes Erz ohne Gestein als Auflage. Jedes hat seine Gestalt: Malachit als grün gebänderte Kruste, Limonit als erdige,
/// löchrige Nester, Magnetit als Schwarm schwarzer Körner, Zinkblende als honigbraune Kristalle, Wismutglanz als silbrige Nadeln mit buntem Anlauf.
/// Die Kohlen im Flöz stehen in TextureAtlas.Seams.cs, hier nur ihre Bruchflächen; Schwefel, Pyrit und die Bleierze in TextureAtlas.Minerals2.cs.
/// </summary>
public static partial class TextureAtlas
{
    // Erzbilder in fester Reihenfolge: 0–5 die alten (OreTexel), danach diese
    private const int LookCoal = 5, LookMalachite = 6, LookLimonite = 7, LookMagnetite = 8, LookZinc = 9, LookBismuth = 10, LookLignite = 11, LookAnthracite = 12,
        LookChromite = 13, OreLooks = 18; // 14–17 in TextureAtlas.Minerals2.cs

    private static int OreSeed(int kind) => kind <= LookCoal ? 8600 + kind * 50 : 19300 + kind * 50;

    /// <summary>Anteil des Erzes an der Kachel, wenn es nur eine Güte hat; null bei Erzen mit Güten (<see cref="OreShare"/>).</summary>
    private static double? PlainShare(int kind) => kind switch
    {
        3 or LookSulfur => OreShare[2],
        4 => OreShare[1],

        LookZinc or LookBismuth => 0.34,
        _ => null,
    };

    private static Texel? MineralsTexel(int k, int x, int y)
    {
        switch (k)
        {
            case < 12: return OreRock(LookMalachite + k / 4, (OreGrade)(k % 4), x, y);
            case <= Minerals.TileAnthracite: return OreRock(LookZinc + k - Minerals.TileZinc, OreGrade.Medium, x, y);
            case Minerals.TileMalachiteLump: return MineralLump(LookMalachite, x, y);
            case Minerals.TileLimoniteLump: return MineralLump(LookLimonite, x, y);
            case Minerals.TileLigniteLump: return MineralLump(LookLignite, x, y);
            case Minerals.TileZincLump: return MineralLump(LookZinc, x, y);
            case Minerals.TileBismuthLump: return MineralLump(LookBismuth, x, y);
            case Minerals.TileAnthraciteLump: return MineralLump(LookAnthracite, x, y);
            case Minerals.TileMagnetiteLump: return MineralLump(LookMagnetite, x, y);
            case Minerals.TileChromite: return OreRock(LookChromite, OreGrade.Medium, x, y);
        }
        if (k >= Minerals.TileSeam0)
        {
            int at = k - Minerals.TileSeam0, side = at % Minerals.SeamSides;
            var seam = OreCover((at / Minerals.SeamSides) switch { 0 => LookCoal, 1 => LookLignite, _ => LookAnthracite }, OreGrade.Medium, x, y, side + 1, side == Minerals.SeamSides - 1);
            return (Clamp(seam.R), Clamp(seam.G), Clamp(seam.B), Clamp(seam.A * 255));
        }
        int n = k - Minerals.TileCover0;
        if (n < 0 || n >= Minerals.FirstPage) return null;
        // Reihenfolge von Minerals.AllOres
        var (kind, grade) = n < 12 ? (n / 4, n % 4) : n < 24 ? (LookMalachite + (n - 12) / 4, n % 4)
            : (n - 24 < 3 ? 3 + n - 24 : LookZinc + n - 27, (int)OreGrade.Medium);
        var (r, g, b, a) = OreCover(kind, (OreGrade)grade, x, y);
        return (Clamp(r), Clamp(g), Clamp(b), Clamp(a * 255));
    }

    /// <summary>Bruchfläche eines Brockens: nur Erz, kein Gestein.</summary>
    private static Texel MineralLump(int kind, int px, int py)
    {
        var (d1, _, _, _, _) = Cells(OreSeed(kind) + 30, px + 0.5, py + 0.5, 16);
        var texel = OreTexel(kind, 0.7 + d1 * 0.32, px, py); // von runden Kernen nach außen, daher die Ringe im Malachit
        return LumpColors(kind) is var (deep, tone, light) ? Recolor(kind, texel, deep, tone, light) : texel;
    }

    /// <summary>
    /// Farben der Brocken, die sonst im Gras, auf Sand oder auf Erde untergingen oder einem anderen Erz glichen: Schatten, Grundton, Glanz. Malachit
    /// geht ins Blaugrüne (auf Gras), Limonit ist stumpfer Ocker, Braunkohle fast schwarzbraun, Zinkblende leuchtend honiggelb. Die Zeichnung bleibt.
    /// </summary>
    private static ((int R, int G, int B) Deep, (int R, int G, int B) Tone, (int R, int G, int B) Light)? LumpColors(int kind) => kind switch
    {
        LookMalachite => ((4, 62, 76), (16, 140, 146), (170, 244, 224)),
        LookLimonite => ((74, 42, 6), (170, 112, 8), (232, 172, 32)),
        LookLignite => ((20, 12, 8), (58, 34, 20), (140, 98, 60)),
        LookZinc => ((176, 142, 8), (246, 220, 34), (255, 252, 190)),
        _ => null,
    };

    private static readonly ConcurrentDictionary<int, (double Low, double High)> LumpRanges = new();

    private static double Luma(Texel t) => 0.3 * t.R + 0.59 * t.G + 0.11 * t.B;

    /// <summary>Legt die Helligkeiten der Zeichnung von der dunkelsten zur hellsten auf den Verlauf Schatten, Grundton, Glanz.</summary>
    private static Texel Recolor(int kind, Texel texel, (int R, int G, int B) deep, (int R, int G, int B) tone, (int R, int G, int B) light)
    {
        var (low, high) = LumpRanges.GetOrAdd(kind, static k =>
        {
            double least = 255, most = 0;
            for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                var (d, _, _, _, _) = Cells(OreSeed(k) + 30, x + 0.5, y + 0.5, 16);
                double l = Luma(OreTexel(k, 0.7 + d * 0.32, x, y));
                (least, most) = (System.Math.Min(least, l), System.Math.Max(most, l));
            }
            return (least, System.Math.Max(most, least + 1));
        });
        double t = System.Math.Clamp((Luma(texel) - low) / (high - low), 0, 1) * 2;
        var (from, to, at) = t < 1 ? (deep, tone, t) : (tone, light, t - 1);
        return Rgb(from.R + (to.R - from.R) * at, from.G + (to.G - from.G) * at, from.B + (to.B - from.B) * at);
    }

    /// <summary>Der Hof, den das Erz im Gestein daneben hinterlässt.</summary>
    private static (int R, int G, int B) MineralHalo(int kind) => kind switch
    {
        LookMalachite => (104, 122, 104),
        LookLimonite => (128, 100, 70),
        LookMagnetite => (134, 108, 84), // eine Spur Rost: Im dunklen Basalt verrät sie die schwarzen Körner
        LookZinc => (118, 106, 90),
        LookBismuth => (84, 82, 84),
        LookLignite => (92, 80, 68),
        LookChromite => (166, 171, 150), // Serpentin: blassgrün, im Basalt viel heller als das Gestein
        LookPyrite => (112, 92, 70), // Rost, wo er verwittert
        LookGalena => (178, 174, 165), // Kalkspat: Im dunklen Schiefer hebt er die grauen Würfel heraus
        LookCerussite => (134, 98, 66), // rostige Erde: ohne sie ginge das Weiß im Kalkstein unter
        LookSulfur => (140, 132, 88),
        _ => (84, 84, 88),
    };

    /// <summary>
    /// Wismutnadeln: schräge Reihen langer, schmaler Nadeln, in jeder Reihe zwei je Kachel, nahtlos. Liefert, wie weit die Stelle quer von der Mitte ihrer
    /// Nadel liegt (−1 bis 1), wie weit vom Ende (in Bildpunkten) und die Kennung der Nadel. <paramref name="crossed"/> legt sie andersherum schräg.
    /// </summary>
    private static (double Across, double End, int Id) Needle(int seed, double x, double y, bool crossed)
    {
        const int rows = 8;
        double along = crossed ? y - x : x + y, across = (crossed ? x + y : y - x) * rows / TileSize + 0.5;
        int row = (int)System.Math.Floor(across), key = ((row % rows) + rows) % rows + (crossed ? rows : 0);
        along = along / (TileSize / 2) + Hashing.Unit(seed, key, 0, 21);
        int n = (int)System.Math.Floor(along);
        return ((across - row - 0.5) * 2, (0.5 - System.Math.Abs(along - n - 0.5)) * TileSize / 2 / 1.414, key * 2 + (n & 1));
    }

    /// <summary>Die Nadel, die an dieser Stelle obenauf liegt, und wie weit sie reicht (größer als 0: Nadel).</summary>
    private static (double Across, int Id, double Reach) TopNeedle(int seed, double x, double y)
    {
        var (a0, e0, i0) = Needle(seed, x, y, false);
        var (a1, e1, i1) = Needle(seed, x, y, true);
        double r0 = Hashing.Unit(seed, i0, 0, 1) + System.Math.Min(0, e0 - 1.5) * 0.4, r1 = Hashing.Unit(seed, i1, 0, 1) * 0.9 + System.Math.Min(0, e1 - 1.5) * 0.4;
        return r0 >= r1 ? (a0, i0, r0) : (a1, i1, r1);
    }

    /// <summary>Das Erzbild der neuen Erze, siehe <see cref="OreField"/>; <paramref name="fine"/> ist das gemeinsame feine Rauschen samt Rand.</summary>
    private static double MineralField(int kind, int seed, double x, double y, double fine)
    {
        switch (kind)
        {
            case LookMalachite: // rundliche, traubige Krusten
            {
                var (d1, _, id, _, _) = Cells(seed + 9, x + Value(seed + 3, x, y, 4) * 0.8, y + Value(seed + 4, x, y, 4) * 0.8, 8);
                return Hashing.Unit(seed, id, 0, 1) * 0.55 - d1 * 0.13 + Value(seed + 8, x + y, y - x, 8) * 0.3 + fine * 0.6;
            }
            case LookLimonite: return Value(seed, x, y, 8) * 0.6 + fine * 1.5; // mürbe, ausgefranst
            case LookMagnetite: // viele einzelne Körner, in Schwärmen dichter
            {
                var (d1, d2, id, _, _) = Cells(seed + 40, x, y, 4);
                return Value(seed + 5, x, y, 8) * 0.5 + Hashing.Unit(seed, id, 0, 1) * 0.5 + System.Math.Min(d2 - d1, 1.6) * 0.16 + fine * 0.25;
            }
            case LookZinc: // Drusen aus kleinen Kristallen
            {
                var (d1, d2, id, _, _) = Cells(seed + 40, x, y, 4);
                return Value(seed + 5, x, y, 8) * 0.85 + Hashing.Unit(seed, id, 0, 1) * 0.25 + System.Math.Min(d2 - d1, 1) * 0.04 + fine * 0.5;
            }
            case LookBismuth: // Büschel langer Nadeln, kreuz und quer
                return TopNeedle(seed, x, y).Reach * 0.9 + Value(seed + 6, x, y, 8) * 0.34 + fine * 0.15;
            default: return LateField(kind, seed, x, y, fine);
        }
    }

    /// <summary>Die neuen Erze selbst, siehe <see cref="OreTexel"/>.</summary>
    private static Texel MineralTexel(int kind, int seed, double depth, int px, int py, double light)
    {
        double x = px + 0.5, y = py + 0.5, grit = (Hashing.Unit(seed, px, py, 8) - 0.5) * 14;
        switch (kind)
        {
            case >= LookPyrite: return LateTexel(kind, seed, depth, px, py, light);
            case LookMalachite:
            {
                // Glaskopf: helle und dunkle Bänder folgen der runden Kruste, außen ein dunkler Saum
                light = light * 0.8 + grit * 0.7;
                if (depth < 0.45) return Rgb(44 + light, 74 + light, 60 + light);
                double band = System.Math.Sin((depth + Value(seed + 44, x, y, 8) * 0.8 + Value(seed + 45, x, y, 4) * 0.3) * 4.4);
                return band > 0.4 ? Rgb(136 + light, 172 + light, 142 + light) : band < -0.45 ? Rgb(46 + light, 90 + light, 70 + light) : Rgb(82 + light, 134 + light, 104 + light);
            }
            case LookLimonite:
            {
                // Brauneisen: ockerfarbene Erde in rostbraunen Krusten, voller Poren, ohne jeden Glanz
                light = light * 0.7 + grit + (Value(seed + 44, x, y, 4) * 0.6 + Value(seed + 45, x, y, 2) * 0.4) * 18;
                if (depth > 0.5 && Hashing.Unit(seed, px, py, 3) < 0.08) return Rgb(62 + light * 0.4, 42 + light * 0.4, 30 + light * 0.4);
                if (depth < 0.45) return Rgb(96 + light, 60 + light * 0.9, 36 + light * 0.8); // rostiger Saum, sonst ginge es im Sandstein unter
                return Value(seed + 46, x, y, 8) + Value(seed + 47, x, y, 4) * 0.4 > -0.1 ? Rgb(184 + light, 134 + light * 0.95, 68 + light * 0.8) : Rgb(138 + light, 82 + light * 0.9, 44 + light * 0.8);
            }
            case LookMagnetite:
            {
                // schwarze Achtflächner: eine Seite spiegelt wie Metall, die andere bleibt fast schwarz
                var (d1, d2, id, cx, cy) = Cells(seed + 40, x, y, 4);
                double face = Hashing.Unit(seed, id, 0, 7), tilt = cx - x + (cy - y);
                light = light * 0.5 + grit * 0.6 + (face - 0.5) * 18;
                if (d2 - d1 < 0.5) return Rgb(28 + light * 0.4, 28 + light * 0.4, 30 + light * 0.4);
                if (tilt > 0.8 && face > 0.25) return Rgb(172 + light, 177 + light, 188 + light);
                return tilt > 0 ? Rgb(88 + light, 90 + light, 97 + light) : Rgb(42 + light, 42 + light, 46 + light);
            }
            case LookZinc:
            {
                // Honigblende: durchscheinend braun, dunkle Kristalle dazwischen, einzelne Flächen mit Harzglanz
                var (d1, d2, id, cx, cy) = Cells(seed + 40, x, y, 4);
                double face = Hashing.Unit(seed, id, 0, 7), tilt = cx - x + (cy - y);
                light = light * 0.7 + grit * 0.8 + System.Math.Clamp(tilt * 9, -16, 18);
                if (d2 - d1 < 0.45) return Rgb(54 + light * 0.4, 36 + light * 0.4, 26 + light * 0.4);
                if (face > 0.6 && tilt > 0.5) return Rgb(212 + light * 0.6, 176 + light * 0.6, 116 + light * 0.6);
                return face < 0.5 ? Rgb(82 + light, 52 + light * 0.9, 34 + light * 0.8) : Rgb(164 + light, 118 + light * 0.9, 58 + light * 0.8);
            }
            case LookBismuth:
            {
                // bleigraue bis silbrige Nadeln, oben hell, unten dunkel, darauf ein Hauch Gelb, Rosa und Blau
                var (across, id, reach) = TopNeedle(seed, x, y);
                double face = Hashing.Unit(seed, id, 0, 7), hue = Value(seed + 44, x, y, 8) * 0.45 + (face - 0.5) * 1.3;
                light = light * 0.3 + grit * 0.8 + (Hashing.Unit(seed, id, 1, 7) - 0.5) * 40;
                if (across > 0.6 || reach < 0.02) return Rgb(92 + light, 91 + light, 97 + light);
                light -= across * 22;
                if (hue > 0.5) return Rgb(168 + light, 150 + light, 108 + light);
                if (hue < -0.6) return Rgb(112 + light, 127 + light, 154 + light);
                if (hue < -0.48) return Rgb(156 + light, 127 + light, 142 + light);
                return Rgb(154 + light, 157 + light, 163 + light);
            }
            case LookLignite:
            {
                // Holz, das schon halb Kohle ist: Fasern längs, Trockenrisse, kein Glanz
                double fibre = Value(seed + 44, x, y * 4, 8) * 0.6 + Value(seed + 45, x, y * 2, 4) * 0.4;
                var (d1, d2, _, _, _) = Cells(seed + 40, x + Value(seed + 3, x, y, 8) * 1.2, y * 2, 8);
                light = light * 0.7 + grit * 0.7 + fibre * 16;
                if (d2 - d1 < 0.7) return Rgb(40 + light * 0.4, 30 + light * 0.4, 24 + light * 0.4);
                return fibre > 0.36 ? Rgb(112 + light, 86 + light, 62 + light) : Rgb(74 + light, 56 + light, 43 + light);
            }
            default:
            {
                // Anthrazit: glasig und tiefschwarz, die Bruchflächen spiegeln in schmalen, hellen Bögen
                var (d1, d2, id, cx, cy) = Cells(seed + 40, x, y, 8);
                double face = Hashing.Unit(seed, id, 0, 7), tilt = cx - x + (cy - y);
                light = light * 0.35 + grit * 0.3 + (face - 0.5) * 10 + System.Math.Clamp(tilt * 2.5, -8, 12);
                if (d2 - d1 < 0.5) return Rgb(17 + light * 0.3, 17 + light * 0.3, 20 + light * 0.3);
                if (tilt > 0.8 && System.Math.Abs(d1 - 1.4 - face * 1.6) < 0.45) return Rgb(168 + light, 174 + light, 186 + light);
                return Rgb(33 + light, 33 + light, 38 + light);
            }
        }
    }
}
