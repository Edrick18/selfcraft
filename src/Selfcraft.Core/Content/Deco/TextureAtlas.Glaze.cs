using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln des Teils „Glaze“ von Bauen und Deko (32 × 32, selbst gezeichnet): Fliesenwände zu je vier Fliesen mit Mörtelfugen, die Fläche einer
/// einzelnen Fliese, farbiges Quarzglas, Rosen- und Rauchquarz, rosa Tuch und Färbebad, gefärbtes Leder. Reihenfolge wie <see cref="GlazeTiles"/>.
/// </summary>
public static partial class TextureAtlas
{
    internal static Texel GlazeTexel(int k, int x, int y) => k switch
    {
        >= GlazeTiles.Wall and < GlazeTiles.Wall + GlazeIds.TileKinds => TileWall(k - GlazeTiles.Wall, x, y),
        >= GlazeTiles.Single and < GlazeTiles.Single + GlazeIds.TileKinds => TileFace(k - GlazeTiles.Single, x, y),
        >= GlazeTiles.Glass and < GlazeTiles.Glass + 2 * GlazeIds.GlassKinds => TintedGlass((k - GlazeTiles.Glass) / 2, rim: (k - GlazeTiles.Glass) % 2 == 1, x, y),
        GlazeTiles.RoseCrystal => CrystalFacets(9710, x, y, (224, 146, 166)),
        GlazeTiles.SmokyCrystal => CrystalFacets(9720, x, y, (126, 106, 92)),
        GlazeTiles.PinkCloth => PinkCloth(x, y),
        GlazeTiles.PinkHem => PinkHem(x, y),
        GlazeTiles.PinkBath => PinkBathTexel(x, y),
        >= GlazeTiles.Leather and < GlazeTiles.Leather + GlazeIds.LeatherKinds => DyedLeather(k - GlazeTiles.Leather, x, y),
        _ => default,
    };

    private static readonly (int R, int G, int B) PinkTone = (200, 110, 140);

    // ---------------- Fliesen ----------------

    /// <summary>Grundfarben in der Reihenfolge der Fliesen: Erdorange, Blau, Feuerton, Rot, Rot mit Mitte, Rot mit Kreis; dahinter die aus <see cref="MoreTiles"/>.</summary>
    private static (int R, int G, int B) TileTone(int kind) => kind switch
    {
        0 => (178, 112, 66),
        1 => (90, 112, 142),
        2 => (190, 170, 136),
        6 => (54, 51, 50),
        7 => (104, 70, 50),
        8 => (206, 188, 150),
        9 => (134, 133, 130),
        10 => (194, 116, 52),
        11 => (182, 143, 104),
        12 => (206, 190, 160),
        _ => (156, 68, 52),
    };

    private static readonly (int R, int G, int B) TileCream = (214, 194, 150);

    /// <summary>Gebrannter Ton: jede Fliese eine Spur anders, mit Wolken, Korn und dunklen Sprenkeln.</summary>
    private static double ClaySurface(int seed, int tx, int ty, int x, int y)
    {
        double v = (Hashing.Unit(seed, tx, ty, 1) - 0.5) * 18 + Fbm(seed + 1, x + 0.5, y + 0.5, 8) * 11 + (Hashing.Unit(seed + 2, x, y, 3) - 0.5) * 11;
        if (Hashing.Unit(seed + 3, x, y, 4) < 0.018) v -= 30;
        return v;
    }

    /// <summary>Eine Wand aus 2 × 2 Fliesen: Fugen oben und links je Fliese (so kachelt es nahtlos), helle Kante oben und links, dunkle unten und rechts.</summary>
    private static Texel TileWall(int kind, int x, int y)
    {
        int lx = x % 16, ly = y % 16, tx = x / 16, ty = y / 16;
        if (lx == 0 || ly == 0)
        {
            double g = (Hashing.Unit(9601, x, y, 1) - 0.5) * 18 + Value(9602, x + 0.5, y + 0.5, 4) * 6 - (lx == 0 && ly == 0 ? 10 : 0);
            return Rgb(158 + g, 147 + g, 128 + g);
        }
        var c = TileTone(kind);
        bool motif = false;
        if (kind == 4) // eine helle Raute mit rotem Kern in jeder Fliese
        {
            int d = System.Math.Abs(lx - 8) + System.Math.Abs(ly - 8);
            if (d is >= 2 and <= 4) (c, motif) = (TileCream, true);
            else if (d == 5) c = (112, 46, 38);
        }
        else if (kind == 5) // ein Ring um die Blockmitte, an den Blockecken kleine Scheiben
        {
            double mid = System.Math.Sqrt((x + 0.5 - 16.5) * (x + 0.5 - 16.5) + (y + 0.5 - 16.5) * (y + 0.5 - 16.5));
            double cx = System.Math.Min(x + 0.5 - 0.5, 32.5 - x - 0.5), cy = System.Math.Min(y + 0.5 - 0.5, 32.5 - y - 0.5);
            double corner = System.Math.Sqrt(cx * cx + cy * cy);
            if (mid is >= 8.2 and <= 11.4 || corner <= 5) (c, motif) = (TileCream, true);
            else if (mid is >= 7.2 and < 8.2 or > 11.4 and <= 12.4 || corner is > 5 and <= 6) c = (112, 46, 38);
        }
        double v = ClaySurface(9610 + kind * 7, tx, ty, x, y) * (motif ? 0.6 : 1);
        if (kind == GlazeIds.TileKinds + MoreTiles.TravertineAt) v = TravertineCut(9610 + kind * 7 + tx * 3 + ty * 5, x, y) + (Hashing.Unit(9603, tx, ty, 1) - 0.5) * 14;
        if (lx == 1 || ly == 1) v += 16;
        if (lx == 15 || ly == 15) v -= 20;
        return Rgb(c.R + v, c.G + v, c.B + v * 0.9);
    }

    /// <summary>Die Fläche einer einzelnen Fliese (in der Hand, im Fach und im Haufen): ohne Fuge, das Muster in der Mitte.</summary>
    private static Texel TileFace(int kind, int x, int y)
    {
        var c = TileTone(kind);
        double dx = x + 0.5 - 16, dy = y + 0.5 - 16;
        bool motif = false;
        if (kind == 4)
        {
            double d = System.Math.Abs(dx) + System.Math.Abs(dy);
            if (d is >= 2.5 and <= 7) (c, motif) = (TileCream, true);
            else if (d is > 7 and <= 8.5) c = (112, 46, 38);
        }
        else if (kind == 5)
        {
            double d = System.Math.Sqrt(dx * dx + dy * dy);
            if (d is >= 4 and <= 7.5) (c, motif) = (TileCream, true);
            else if (d is > 7.5 and <= 8.8 or >= 2.8 and < 4) c = (112, 46, 38);
        }
        double v = ClaySurface(9660 + kind * 7, 0, 0, x, y) * (motif ? 0.6 : 1);
        if (kind == GlazeIds.TileKinds + MoreTiles.TravertineAt) v = TravertineCut(9660, x, y);
        return Rgb(c.R + v, c.G + v, c.B + v * 0.9);
    }

    /// <summary>Gesägter Travertin: feine Lagen in wechselndem Ton und längliche Poren darin.</summary>
    private static double TravertineCut(int seed, int x, int y)
    {
        double bed = y + Value(seed, x + 0.5, y + 0.5, 8) * 1.4;
        double v = (Hashing.Unit(seed + 1, Wrap((int)System.Math.Floor(bed), 32), 0, 2) - 0.5) * 24 + (Hashing.Unit(seed + 2, x, y, 3) - 0.5) * 7;
        if (Hashing.Unit(seed + 3, x / 3, y, 4) < 0.05) v -= 34;
        return v;
    }

    // ---------------- Glas ----------------

    // Reihenfolge wie GlazeIds.Glasses: klar, rosa, rauchig, dann grün, violett, blau, rot, gelb, braun
    private static (int R, int G, int B) GlassTint(int kind, bool rim) => kind switch
    {
        0 => rim ? (206, 218, 228) : (226, 234, 240),
        1 => rim ? (212, 118, 142) : (232, 156, 176),
        2 => rim ? (86, 72, 62) : (122, 102, 88),
        3 => rim ? (44, 112, 62) : (72, 158, 86),
        4 => rim ? (100, 62, 158) : (142, 98, 196),
        5 => rim ? (38, 78, 160) : (62, 116, 204),
        6 => rim ? (138, 30, 30) : (188, 48, 40),
        7 => rim ? (184, 144, 26) : (232, 196, 52),
        _ => rim ? (112, 54, 6) : (178, 94, 16),
    };

    /// <summary>Quarzglas: fast klar mit milchigen Schlieren und Einschlüssen; der Rand (Schnittkante) ist dichter.</summary>
    private static Texel TintedGlass(int kind, bool rim, int x, int y)
    {
        var c = GlassTint(kind, rim);
        double v = Value(9690 + kind, x + 0.5, y + 0.5, 16) * 9 + Value(9693 + kind, x * 0.5 + 0.5, y + 0.5, 8) * 5;
        bool fleck = !rim && Hashing.Unit(9696 + kind, x / 2, y / 2, 1) < 0.035;
        var p = Rgb(c.R + v + (fleck ? 20 : 0), c.G + v + (fleck ? 20 : 0), c.B + v + (fleck ? 20 : 0));
        int alpha = rim ? kind switch { 0 or 1 => 148, 7 => 164, _ => 176 } : kind switch { 0 => 56, 1 => 74, 2 => 92, 7 => 96, 8 => 136, _ => 112 };
        return (p.R, p.G, p.B, (byte)System.Math.Clamp(alpha + (fleck ? 14 : 0) + v, 0, 255));
    }

    /// <summary>Im Symbol gibt es nichts Durchscheinendes: die Farbe des Glases mit zwei schrägen Glanzstreifen.</summary>
    internal static Texel GlazeInIcon(int kind, int x, int y)
    {
        var c = GlassTint(kind, rim: false);
        int streak = Wrap(x + y, 32);
        return streak is >= 8 and <= 11 or 14 ? Rgb(c.R + 34, c.G + 34, c.B + 34) : Rgb(c.R - 6, c.G - 6, c.B - 6);
    }

    // ---------------- Quarz ----------------

    /// <summary>Kristallflächen: breite senkrechte Bänder unterschiedlicher Helligkeit mit Glanzkanten, unten etwas dunkler.</summary>
    private static Texel CrystalFacets(int seed, int x, int y, (int R, int G, int B) c)
    {
        double px = x + 0.5 + Value(seed, x + 0.5, y + 0.5, 16) * 1.6;
        int band = (int)System.Math.Floor(px / 5.3);
        double v = (Hashing.Unit(seed + 1, band, 0, 1) - 0.5) * 56 + (Hashing.Unit(seed + 2, x, y, 2) - 0.5) * 12 + Value(seed + 3, x + 0.5, y + 0.5, 8) * 9;
        if (px - band * 5.3 < 1.1) v += 34; // Glanz auf der Kante
        v -= System.Math.Max(0, y - 22) * 1.6;
        if (Hashing.Unit(seed + 4, x / 2, y / 2, 3) < 0.03) v += 42;
        return Rgb(c.R + v, c.G + v, c.B + v);
    }

    // ---------------- Rosa ----------------

    private static Texel PinkCloth(int x, int y) => Shaded(PartCloth(x, y, PinkTone, 24, 1.2), 1 + Fbm(9730, x + 0.5, y + 0.5, 16) * 0.07);

    /// <summary>Das gesäumte lose Ende mit hellen Stichen, wie beim übrigen gefärbten Leinen.</summary>
    private static Texel PinkHem(int x, int y)
    {
        var cloth = PinkCloth(x, y);
        if (x is 20 or 24 && y % 4 != 3) return BandageMul((230, 214, 176), 0.92 + PartNoise(9731, x, y) * 0.1);
        return x is 21 or 23 ? Shaded(cloth, 0.86) : cloth;
    }

    private static Texel PinkBathTexel(int x, int y)
    {
        double wave = Value(9732, x + 0.5, y + 0.5, 4) * 10 + Value(9733, x + 0.5, y + 0.5, 8) * 8 + PartNoise(9734, x, y) * 5;
        if (y is 12 or 13 && x is >= 12 and <= 15) wave += 46;
        const double water = 0.22;
        var c = PinkTone;
        return Rgb(c.R + (92 - c.R) * water + wave, c.G + (120 - c.G) * water + wave, c.B + (138 - c.B) * water + wave);
    }

    // ---------------- Leder ----------------

    /// <summary>Gefärbtes Leder: dasselbe Narbenbild wie beim ungefärbten, die Farbe etwas vom Braun durchschimmert.</summary>
    private static Texel DyedLeather(int kind, int x, int y)
    {
        (int R, int G, int B) tone = PinkTone;
        double mix = 0.14;
        if (kind < GlazeIds.LeatherDyes.Length)
        {
            var (r, g, b) = Dyes.Rgb(GlazeIds.LeatherDyes[kind]);
            tone = (r, g, b);
            if (GlazeIds.LeatherDyes[kind] == Dye.White) (tone, mix) = ((222, 210, 184), 0); // gebleichtes Leder
            else if (GlazeIds.LeatherDyes[kind] == Dye.Black) mix = 0;
        }
        double cr = tone.R + (150 - tone.R) * mix, cg = tone.G + (100 - tone.G) * mix, cb = tone.B + (60 - tone.B) * mix;
        double v = Fbm(9741 + kind, x + 0.5, y + 0.5, 4) * 14 + PartNoise(9742, x, y) * 7;
        double u = Hashing.Unit(9743 + kind, x / 2, y / 2, 2);
        double k = u < 0.22 ? 0.80 : u > 0.86 ? 1.16 : 1;
        return Rgb(cr * k + v, cg * k + v, cb * k + v);
    }
}

/// <summary>Reihenfolge der Kacheln des Teils „Glaze“.</summary>
internal static class GlazeTiles
{
    public const int Wall = 0, Single = Wall + GlazeIds.TileKinds, Glass = Single + GlazeIds.TileKinds, RoseCrystal = Glass + 2 * GlazeIds.GlassKinds,
        SmokyCrystal = RoseCrystal + 1,
        PinkCloth = SmokyCrystal + 1, PinkHem = PinkCloth + 1, PinkBath = PinkHem + 1, Leather = PinkBath + 1, Count = Leather + GlazeIds.LeatherKinds;
}
