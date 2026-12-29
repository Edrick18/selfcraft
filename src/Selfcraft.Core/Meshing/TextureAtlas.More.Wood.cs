using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Bilder aus <see cref="MoreWoods"/>: alte Bretter aus Akazie und Ebenholz, die geschnitzten Säulen.</summary>
public static partial class TextureAtlas
{
    private static Texel MoreWoodTexel(int k, int x, int y) => k switch
    {
        0 => OldPlank(29000, x, y, (152, 84, 58), 0.45),
        1 => OldPlank(29030, x, y, (66, 56, 54), 0.4),
        2 => Rotten(x, y),
        9 => ColumnEnd(x, y),
        10 => OldLath(29070, x, y, (146, 124, 98), 0.35),
        11 => OldLath(29090, x, y, (112, 104, 92), 1),
        _ => Carved((k - 3) / 2, (k - 3) % 2 == 1, x, y),
    };

    /// <summary>Eine alte Latte: dasselbe Holz wie die alten Bretter, aber am Stück und senkrecht gemasert, mit langen Rissen und ausgebleichten Stellen.</summary>
    private static Texel OldLath(int seed, int x, int y, (int R, int G, int B) c, double age)
    {
        var t = Beam(seed, y, x, c, 1.1, false);
        double light = Fbm(seed + 8, x + 0.5, y + 0.5, 16) * 22 + (Hashing.Unit(seed, x, y / 5, 6) - 0.5) * 12;
        if (Hashing.Unit(seed, x, (y + x * 5) / 9, 7) < 0.05 + age * 0.05) light -= 34; // Risse längs der Faser
        double k = System.Math.Max(0.35, 1 + light / 140), r = t.R * k, g = t.G * k, b = t.B * k;
        if (age > 0.5 && Fbm(seed + 20, x + 0.5, y + 0.5, 8) > 0.3 && Hashing.Unit(seed, x, y, 9) < 0.75) (r, g, b) = (r * 0.82 + 4, g * 0.95 + 8, b * 0.72); // Flechten
        return Rgb(r, g, b);
    }

    /// <summary>Morsches Ebenholz: zerfressen, mit Löchern, faserigem Bruch und grünlichem Belag.</summary>
    private static Texel Rotten(int x, int y)
    {
        const int seed = 29060;
        var plank = OldPlank(seed, x, y, (84, 74, 66), 1);
        double rot = Fbm(seed + 5, x + 0.5, y + 0.5, 16) + Value(seed + 6, x + 0.5, y + 0.5, 4) * 0.35;
        if (rot > 0.42) return Lit((34, 28, 24), (Hashing.Unit(seed, x, y, 4) - 0.5) * 14); // durchgefault
        if (rot > 0.32) return Rgb(plank.R + 26, plank.G + 18, plank.B + 6); // ausgefranster Rand
        if (rot < -0.3) return Rgb(plank.R * 0.78 + 14, plank.G * 0.82 + 26, plank.B * 0.72 + 10); // Belag
        return plank;
    }

    // ---------------- geschnitzte Säulen ----------------

    /// <summary>Stirnholz der Säule: Jahresringe, von einem Riss gespalten, außen dunkel.</summary>
    private static Texel ColumnEnd(int px, int py)
    {
        double x = px - 15.5, y = py - 15.5, r = System.Math.Sqrt(x * x + y * y) + Fbm(29100, px + 0.5, py + 0.5, 16) * 2.2, edge = System.Math.Max(System.Math.Abs(x), System.Math.Abs(y));
        double light = System.Math.Sin(r * 2.1) * 9 + (Hashing.Unit(29101, px, py, 1) - 0.5) * 14;
        if (edge > 14.4) return Tone((92, 58, 42), light * 0.5);
        if (System.Math.Abs(y - x * 0.4 - System.Math.Sin(x * 0.7) * 0.8) < 0.55 && x > -2) return Tone((58, 36, 28), 0);
        return Tone((150, 96, 68), light);
    }

    /// <summary>
    /// Säule aus dunkel gewordenem Akazienholz, in das Rillen und Muster geschnitten sind: Der Fuß hat Wülste und einen Sockel, der Schaft senkrechte Rillen,
    /// der Kopf Wülste und eine Deckplatte. Verziert kommen am Fuß ein Zackenband, am Schaft ein Rautengeflecht und am Kopf Blätter dazu.
    /// Gezeichnet ist die Höhe des Holzes; Licht kommt von oben links.
    /// </summary>
    private static Texel Carved(int part, bool fancy, int px, int py)
    {
        int seed = 29120 + part * 7 + (fancy ? 3 : 0);
        double h(double a, double b) => CarvedHeight(part, fancy, a, b);
        double x = px + 0.5, y = py + 0.5;
        double slope = h(x - 0.8, y - 0.8) - h(x + 0.8, y + 0.8), deep = h(x, y);
        double fibre = (Hashing.Unit(seed, px, py / 7, 1) - 0.5) * 14 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 9 + Fbm(seed + 1, x, y, 16) * 9;
        double light = -slope * 26 + (deep - 0.6) * 22 + fibre;
        // ein Trockenriss läuft der Länge nach durch
        if (System.Math.Abs(x - 21.5 - System.Math.Sin(y * 0.35 + part) * 1.3) < 0.5 && Value(seed + 2, 3.5, y, 8) > -0.1) light -= 26;
        return Tone((136, 82, 58), light);
    }

    /// <summary>Höhe des geschnitzten Holzes, 0 tief bis 1 ganz außen.</summary>
    private static double CarvedHeight(int part, bool fancy, double x, double y)
    {
        double Bulge(double from, double to) => y < from || y > to ? 0 : System.Math.Sqrt(System.Math.Max(0, 1 - System.Math.Pow((y - (from + to) / 2) / ((to - from) / 2), 2)));
        double flutes = 0.45 + 0.4 * System.Math.Abs(System.Math.Cos(x * System.Math.PI / 5.3333)); // sechs Rillen je Seite
        switch (part)
        {
            case MoreWoods.Foot when y > 24: return 1; // Sockel
            case MoreWoods.Foot when y > 18.5: return 0.55 + 0.45 * Bulge(18.5, 24);
            case MoreWoods.Foot when y > 15: return 0.4 + 0.4 * Bulge(15, 18.5);
            case MoreWoods.Foot when fancy && y > 5: return ZigZag(x, y - 5);
            case MoreWoods.Foot when fancy && y > 3.6: return 0.2;
            case MoreWoods.Head when y < 6: return 1; // Deckplatte
            case MoreWoods.Head when y < 11: return 0.55 + 0.45 * Bulge(6, 11);
            case MoreWoods.Head when fancy && y < 25: return Leaves(x, y - 11);
            case MoreWoods.Head when y < 14.5: return 0.4 + 0.4 * Bulge(11, 14.5);
            case MoreWoods.Shaft when fancy: return Lattice(x, y);
            default: return flutes;
        }

        // Zackenband, zehn Pixel hoch
        static double ZigZag(double x, double y)
        {
            double tooth = System.Math.Abs(Wrap((int)System.Math.Floor(x * 2), 16) / 2.0 + (x * 2 - System.Math.Floor(x * 2)) / 2 - 4) * 2; // 0 bis 8
            double d = System.Math.Abs(y - 1 - tooth);
            return d < 1.1 ? 0.95 : y > tooth + 2 ? 0.55 : 0.3;
        }

        // Geflecht aus schrägen Bändern, in jeder Raute ein Knopf
        static double Lattice(double x, double y)
        {
            double a = System.Math.Abs((x + y) / 16 - System.Math.Round((x + y) / 16)) * 16, b = System.Math.Abs((x - y) / 16 - System.Math.Round((x - y) / 16)) * 16;
            if (a < 1.6 || b < 1.6) return a < 1.6 && b < 1.6 ? 1 : 0.85;
            double u = x / 8 - System.Math.Floor(x / 8) - 0.5, v = y / 8 - System.Math.Floor(y / 8) - 0.5, r = System.Math.Sqrt(u * u + v * v) * 8;
            bool middle = System.Math.Min(a, b) > 4;
            return middle && r < 2.6 ? 0.45 + 0.4 * (1 - r / 2.6) : 0.28;
        }

        // Vier Blätter nebeneinander, unten spitz, mit Mittelrippe
        static double Leaves(double x, double y)
        {
            double u = x / 8 - System.Math.Floor(x / 8) - 0.5, half = y < 8 ? 0.47 : 0.47 * (14 - y) / 6;
            double d = System.Math.Abs(u);
            if (d > half) return 0.2;
            return d < 0.05 ? 0.55 : 0.95 - d / System.Math.Max(0.1, half) * 0.35;
        }
    }
}
