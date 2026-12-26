using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Trümmer (<see cref="Wrecks"/>), 32 × 32: Eisen, das der Rost gefressen hat, morsches Holz mit langen Rissen und Moos, gesprungener Stein,
/// Lehm und Ziegel, denen der Regen zugesetzt hat, ein rissiger Riemen und Messing voller Grünspan. Die Werkstoffe sind dieselben wie bei den heilen
/// Maschinen (TextureAtlas.Style*.cs), damit man sieht, was es war. Holz ist längs der Zeile gemalt; die Modelle drehen es mit <see cref="ModelBox.Grain"/>.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly MetalLook WreckRust = new((134, 74, 42), (84, 52, 40), (186, 98, 42), 0.34),
        WreckBrass = new((142, 118, 66), (98, 92, 58), (78, 140, 114), 0.44);

    private static Texel WreckTexel(int k, int px, int py)
    {
        int seed = 14300 + k * 40;
        double x = px + 0.5, y = py + 0.5;
        return k switch
        {
            Wrecks.TilePlate => WreckPlate(seed, px, py, x, y),
            Wrecks.TileCast => WreckFlaked(seed, Casting(seed, px, py, WreckRust), x, y),
            Wrecks.TileFlakes => WreckLoose(seed, px, py, x, y),
            Wrecks.TileWood => WreckWood(seed, px, py, x, y),
            Wrecks.TileButt => WreckButt(seed, px, py, x, y),
            Wrecks.TileMossy => Overgrown(seed, WreckWood(seed - 80, px, py, x, y), px, py, x, y, 0.12),
            Wrecks.TileMoss => MossCushion(seed, px, py, x, y),
            Wrecks.TileMillstone => WreckMillstone(seed, px, py, x, y),
            Wrecks.TileClay => WreckClay(seed, px, py, x, y),
            Wrecks.TileBrick => WreckBrick(seed, px, py, x, y),
            Wrecks.TileBelt => WreckBelt(seed, px, py, x, y),
            Wrecks.TileVerdigris => Beaten(seed, px, py, WreckBrass, 0, 0.7),
            Wrecks.TileMillface => WreckMillface(seed, px, py, x, y),
            _ => WreckCloth(seed, px, py, x, y),
        };
    }

    // ---------------- Rost ----------------

    /// <summary>Frischer heller Rost in Nestern, daneben Stellen, an denen die Haut abgeplatzt und dunkel ist.</summary>
    private static Texel WreckFlaked(int seed, Texel c, double x, double y)
    {
        double n = Fbm(seed + 20, x, y, 8);
        return n > 0.3 ? RuinMix(c, (204, 108, 42), System.Math.Min((n - 0.3) * 1.9, 0.6)) : n < -0.34 ? RuinMix(c, (44, 28, 24), System.Math.Min((-0.34 - n) * 2.4, 0.6)) : c;
    }

    /// <summary>Kesselblech: Nietreihe an den Kanten, dazwischen vom Rost gefressen, an einigen Stellen ganz durch.</summary>
    private static Texel WreckPlate(int seed, int px, int py, double x, double y)
    {
        double left = Fbm(seed + 21, x, y, 16); // wo noch altes Blech zu sehen ist
        var iron = Rolled(seed, px, py, IronLook with { Crusted = 0.2 });
        var rust = WreckFlaked(seed, Rolled(seed + 1, px, py, WreckRust), x, y);
        double t = System.Math.Clamp(0.78 - left * 1.7, 0.25, 1);
        var c = RuinMix(iron, (rust.R, rust.G, rust.B), t);
        if (py is 0 or 31) c = RuinMix(c, (34, 24, 22), 0.6); // Stoß der Bleche
        else if (py is 3 or 4 or 27 or 28 && px % 6 is 2 or 3) // Niete, jede vierte fehlt
            c = Hashing.Unit(seed, px / 6, py / 8, 9) < 0.25 ? Rgb(30, 22, 20) : py is 3 or 27 ? RuinMix(c, (206, 134, 86), 0.55) : RuinMix(c, (52, 32, 26), 0.45);
        double hole = Fbm(seed + 24, x, y, 8);
        return hole > 0.52 ? Rgb(26, 19, 18) : hole > 0.43 ? RuinMix(c, (212, 118, 46), 0.65) : c;
    }

    /// <summary>Loser Rost, der abgeblättert auf dem Boden liegt: Schuppen und Staub.</summary>
    private static Texel WreckLoose(int seed, int px, int py, double x, double y)
    {
        var (d1, d2, id, _, _) = Cells(seed, x, y, 4);
        double light = (Hashing.Unit(seed, id, 0, 1) - 0.5) * 60 + (Hashing.Unit(seed, px, py, 2) - 0.5) * 36 - (d2 - d1 < 0.7 ? 38 : 0);
        return Lit(Hashing.Unit(seed, id, 0, 3) < 0.35 ? (92, 58, 44) : (160, 86, 42), light);
    }

    // ---------------- Holz ----------------

    /// <summary>
    /// Morsches Holz: vom Wetter grau, darin lange klaffende Risse längs der Faser, braunfaule Stellen, die in Würfel zerfallen, und Bohrlöcher vom Holzwurm.
    /// </summary>
    private static Texel WreckWood(int seed, int px, int py, double x, double y)
    {
        double rot = Fbm(seed + 21, x, y, 16);
        var c = Beam(seed, px, py, rot > 0.12 ? (98, 72, 52) : (134, 118, 98), 1.15);
        if (rot > 0.2) // Braunfäule: kurze Risse quer zur Faser
        {
            int cube = (int)System.Math.Floor(x / 4 + Hashing.Unit(seed, py / 5, 0, 7) * 4);
            bool cross = System.Math.Abs(x / 4 + Hashing.Unit(seed, py / 5, 0, 7) * 4 - cube) < 0.26;
            c = RuinMix(c, (40, 28, 22), cross || py % 5 == 0 ? 0.6 : 0.12);
        }
        for (int i = 0; i < 4; i++) // klaffende Risse, leicht wellig
        {
            double at = 4 + i * 8 + Hashing.Unit(seed, i, 0, 11) * 5, from = Hashing.Unit(seed, i, 0, 12) * 32, len = 12 + Hashing.Unit(seed, i, 0, 13) * 16;
            double along = (x - from + 32) % 32, off = System.Math.Abs(y - at - Value(seed + 30 + i, x, 0.5, 8) * 1.3);
            double wide = 0.95 * System.Math.Min(1, System.Math.Min(along, len - along) / 4);
            if (along < len && off < wide) return RuinMix(c, (22, 16, 13), 0.85);
            if (along < len && off < wide + 1 && y > at) c = RuinMix(c, (188, 172, 146), 0.28); // Lichtkante
        }
        return Hashing.Unit(seed, px / 2, py / 2, 14) < 0.02 ? RuinMix(c, (26, 18, 14), 0.8) : c;
    }

    /// <summary>Hirnholz: Ringe, vom Kern aus sternförmig gerissen, außen schwarz vor Nässe.</summary>
    private static Texel WreckButt(int seed, int px, int py, double x, double y)
    {
        var c = Butt(seed, px, py, (124, 100, 76), 15.5, 15.5);
        double dx = x - 15.5, dy = y - 15.5, r = System.Math.Sqrt(dx * dx + dy * dy), turn = System.Math.Atan2(dy, dx) / System.Math.Tau * 6 + Value(seed + 3, x, y, 8) * 0.12;
        double gap = System.Math.Abs(turn - System.Math.Round(turn)) * r;
        if (gap < 0.62 && r < 7 + Hashing.Unit(seed, (int)System.Math.Round(turn) + 6, 0, 5) * 9) return Rgb(30, 22, 18);
        return r < 2.4 ? RuinMix(c, (34, 25, 20), 0.7) : RuinMix(c, (52, 44, 34), System.Math.Clamp(Fbm(seed + 4, x, y, 8) * 0.9, 0, 0.5));
    }

    /// <summary>Zeichnet Moos in Polstern über einen anderen Bildpunkt; <paramref name="bare"/> größer heißt weniger Moos.</summary>
    private static Texel Overgrown(int seed, Texel under, int px, int py, double x, double y, double bare)
    {
        double n = Fbm(seed + 21, x, y, 8) + Fbm(seed + 26, x, y, 16) * 0.5 - bare;
        return n > 0 ? MossCushion(seed, px, py, x, y) : n > -0.09 ? RuinMix(under, (34, 38, 22), 0.5) : under;
    }

    /// <summary>Moospolster: dicht, jedes Polster oben hell und in den Fugen dunkel, einzelne gelbe Spitzen.</summary>
    private static Texel MossCushion(int seed, int px, int py, double x, double y)
    {
        var (d1, d2, id, _, cy) = Cells(seed + 5, x, y, 8);
        double light = System.Math.Clamp(d2 - d1, 0, 3) * 9 - 22 - (y - cy) * 3.2 + (Hashing.Unit(seed, px, py, 6) - 0.5) * 42 + (Hashing.Unit(seed, id, 0, 7) - 0.5) * 16;
        return Lit(Hashing.Unit(seed, px, py, 8) > 0.93 ? (146, 146, 74) : (90, 108, 50), light);
    }

    // ---------------- Stein, Lehm, Ziegel ----------------

    /// <summary>Rand und Bruchfläche eines Mühlsteins: grobes Korn, Flechten und Wasserflecken.</summary>
    private static Texel WreckMillstone(int seed, int px, int py, double x, double y)
    {
        var c = Quern(px, py);
        double stain = Fbm(seed + 21, x, y, 16);
        c = stain < 0 ? RuinMix(c, (92, 86, 76), System.Math.Min(-stain * 1.4, 0.55)) : c;
        double lichen = Fbm(seed + 25, x, y, 8);
        return lichen > 0.36 ? RuinMix(c, Hashing.Unit(seed, px, py, 3) < 0.4 ? (122, 128, 92) : (166, 170, 134), 0.7) : c;
    }

    /// <summary>
    /// Mahlfläche eines Mühlsteins, die Mitte des Steins in der Mitte der Kachel: glatt gemahlen, acht Hauptfurchen, die schräg am Auge vorbei zum Rand laufen, in
    /// jedem Feld eine kurze daneben. Ein feiner Sprung und etwas Flechte.
    /// </summary>
    private static Texel WreckMillface(int seed, int px, int py, double x, double y)
    {
        double dx = x - 16, dy = y - 16, r = System.Math.Sqrt(dx * dx + dy * dy);
        double light = Fbm(seed + 1, x, y, 16) * 16 + (Hashing.Unit(seed, px, py, 1) - 0.5) * 17;
        var c = Lit((166, 157, 140), light);
        for (int k = 0; k < 8; k++)
        {
            double a = k * System.Math.PI / 4 + 0.2, along = dx * System.Math.Cos(a) + dy * System.Math.Sin(a), side = dy * System.Math.Cos(a) - dx * System.Math.Sin(a);
            double off = side - 2.4, off2 = side - 5.8; // die Hauptfurche und die kurze daneben
            if (along > 0 && System.Math.Abs(off) < 0.62 || along > 7.4 && System.Math.Abs(off2) < 0.55) c = Lit((104, 96, 84), light * 0.6);
            else if (along > 0 && off is > 0.6 and < 1.5) c = RuinMix(c, (206, 198, 180), 0.45); // das Licht auf der Kante
        }
        if (r < 4.6) c = RuinMix(c, (92, 84, 72), 0.55); // ausgebrochen und rostig ums Auge
        double crack = System.Math.Abs(dy + dx * 0.45 - 5 + Value(seed + 3, x, y, 4) * 2.2);
        if (dx > 1 && crack < 0.5) c = Rgb(62, 56, 50);
        double lichen = Fbm(seed + 25, x, y, 8);
        return lichen > 0.42 ? RuinMix(c, Hashing.Unit(seed, px, py, 3) < 0.4 ? (118, 126, 86) : (158, 164, 122), 0.6) : c;
    }

    /// <summary>Gebrannter Lehm, ausgewaschen und in Schollen gerissen, mit Strohhalmen und Ruß.</summary>
    private static Texel WreckClay(int seed, int px, int py, double x, double y)
    {
        var (d1, d2, id, _, _) = Cells(seed, x + Value(seed + 3, x, y, 4) * 1.2, y + Value(seed + 4, x, y, 4) * 1.2, 8);
        double light = Fbm(seed + 1, x, y, 16) * 26 + (Hashing.Unit(seed, id, 0, 2) - 0.5) * 22 + (Hashing.Unit(seed, px, py, 3) - 0.5) * 20;
        var c = Lit((164, 118, 82), light);
        if (d2 - d1 < 0.85) c = Rgb(50, 36, 28);
        else if (d2 - d1 < 1.7) c = RuinMix(c, (206, 166, 126), 0.25);
        if (Hashing.Unit(seed, px / 5, py, 9) < 0.035) c = RuinMix(c, (196, 172, 112), 0.6);
        double soot = Fbm(seed + 6, x, y, 16);
        return soot > 0.08 ? RuinMix(c, (36, 31, 29), System.Math.Min((soot - 0.08) * 2.2, 0.7)) : c;
    }

    /// <summary>Ziegel vom Herd: verrußt, die Fugen ausgewaschen, einzelne abgeplatzt.</summary>
    private static Texel WreckBrick(int seed, int px, int py, double x, double y)
    {
        var c = Course(seed, px, py, new Coursing(BrickRows, BrickJoints, (150, 84, 60), (112, 68, 54), (58, 50, 44), 0.8, 0.95));
        double chip = Fbm(seed + 21, x, y, 4), soot = Fbm(seed + 23, x, y, 16);
        if (chip > 0.5) c = RuinMix(c, (188, 116, 84), 0.55);
        if (soot > -0.02) c = RuinMix(c, (32, 28, 27), System.Math.Min((soot + 0.02) * 2, 0.68));
        return Overgrown(seed + 7, c, px, py, x, y, 0.62);
    }

    // ---------------- Riemen und Tuch ----------------

    /// <summary>Riemen quer zur Laufrichtung gerissen, spröde und ausgeblichen; an den Rändern stehen Fäden heraus.</summary>
    private static Texel WreckBelt(int seed, int px, int py, double x, double y)
    {
        var c = Hide(seed, px, py, (74, 56, 46)); // dunkler als das Holz, sonst geht das Band im Gestell unter
        c = RuinMix(c, (128, 114, 98), System.Math.Clamp(0.08 + Fbm(seed + 21, x, y, 16) * 0.9, 0, 0.4)); // Bleiche
        for (int i = 0; i < 6; i++)
        {
            double at = 2.5 + i * 5.3 + Hashing.Unit(seed, i, 0, 4) * 2.6, bend = Value(seed + 30 + i, 0.5, y, 8) * 2.2;
            double from = Hashing.Unit(seed, i, 0, 5) * 20, len = 8 + Hashing.Unit(seed, i, 0, 6) * 20;
            if (y < from || y > from + len) continue;
            if (System.Math.Abs(x - at - bend) < 0.75) return Rgb(30, 23, 19);
            if (x - at - bend is > 0 and < 1.8) c = RuinMix(c, (182, 160, 130), 0.4);
        }
        return py is < 2 or > 29 && Hashing.Unit(seed, px, py, 7) < 0.45 ? RuinMix(c, (188, 172, 140), 0.55) : c;
    }

    /// <summary>Altes Segeltuch: ausgeblichenes Gewebe mit Stockflecken.</summary>
    private static Texel WreckCloth(int seed, int px, int py, double x, double y)
    {
        double weave = ((px / 2 + py / 2) & 1) == 0 ? 8 : -8, stain = Fbm(seed + 21, x, y, 8);
        var c = Lit((164, 152, 128), weave + (Hashing.Unit(seed, px, py, 1) - 0.5) * 22 + Fbm(seed + 1, x, y, 16) * 22);
        return stain > 0.2 ? RuinMix(c, (84, 78, 58), System.Math.Min((stain - 0.2) * 2, 0.6)) : c;
    }
}
