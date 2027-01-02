using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Gruppe „Glas und Gold“: 0–39 Oberflächen, ab 40 Symbole (nur, wo das aus dem Modell gezeichnete nicht reicht).
///
/// <para>Glas ist halb durchsichtig: Seine Deckkraft bleibt unter der Hälfte, damit kein Verkleinern sie auf deckend streckt. Glanzstreifen
/// und Spiegelung rechnet der Shader nach Ort und Blick, in der Kachel sähe man sie je Block wiederholt.</para>
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? GlazingTexel(int k, int x, int y) => k switch
    {
        Glazing.TileVein => VeinQuartz(x, y, 0),
        Glazing.TileGoldVein => VeinGold(x, y, 0.62, 0),
        >= Glazing.TileVeinVariants and < Glazing.TileVeinVariants + 4 => (k & 1) == 0 ? VeinQuartz(x, y, k / 2 - 11) : VeinGold(x, y, 0.62, k / 2 - 11),
        Glazing.TileGlass => GlassSheet(x, y),
        Glazing.TileRim => GlassEdge(x, y),
        Glazing.TileClear => GlassSheet(x, y) with { A = 10 },
        Glazing.TileFrame => GateTimber(8211, y, x, (152, 112, 68), 32),
        Glazing.TileFrameLong => GateTimber(8213, x, y, (152, 112, 68), 32),
        Glazing.TileFrameEnd => FrameEnd(x, y),
        Glazing.TileBrass => Metallic(8221, x, y, (190, 152, 74), 14),
        Glazing.TileHinge => Metallic(8222, x, y, (72, 74, 80), 9),
        Glazing.TileBatten => GateTimber(8215, y, x, (128, 104, 78), 32),
        Glazing.TileBattenLong => GateTimber(8217, x, y, (128, 104, 78), 32),
        Glazing.TileGold => Metallic(8231, x, y, (222, 172, 52), 12),
        Glazing.TileGoldEdge => Metallic(8232, x, y, (250, 214, 104), 10),
        Glazing.TileBatch => Batch(x, y),
        Glazing.TileGoldChunk => VeinGold(x, y, 0.5, 0),
        _ => null,
    };

    /// <summary>Glas im Symbol: dort gibt es nichts Durchscheinendes, also ein helles Blaugrün mit zwei schrägen Glanzstreifen.</summary>
    internal static Texel GlassInIcon(int tile, int x, int y)
    {
        if (Content.DecoPack.IsGlazeGlassTile(tile)) return Content.DecoPack.GlazeIcon(tile, x, y); // farbiges Quarzglas
        if (Content.GlassworksTiles.IsGlass(tile)) return BlownIcon(tile, x, y); // geblasenes Glas
        if (tile == Content.HandcraftPack.Tile(Content.HandcraftPack.TileBullseye)) return BullseyeGlass(x * 2, y * 2) with { A = 255 };
        if (tile == Glazing.Tile(Glazing.TileRim)) return Rgb(206, 236, 228);
        int streak = Wrap(x + y, 32);
        return streak is >= 8 and <= 11 or 14 ? Rgb(226, 246, 242) : Rgb(150, 198, 196);
    }

    /// <summary>Blankes Glas mit einem Hauch Grün, kaum merkliche Schlieren vom Gießen.</summary>
    private static Texel GlassSheet(int x, int y)
    {
        double v = Value(8201, x + 0.5, y + 0.5, 16) * 5 + Value(8202, x * 0.5 + 0.5, y + 0.5, 8) * 3;
        var c = Rgb(196 + v, 224 + v, 216 + v);
        return (c.R, c.G, c.B, (byte)(34 + System.Math.Clamp(v, -4, 4)));
    }

    /// <summary>Schnittkante des Glases: grünlich und dichter, dort sieht man das Glas selbst.</summary>
    private static Texel GlassEdge(int x, int y)
    {
        double v = Value(8203, x + 0.5, y + 0.5, 8) * 9;
        var c = Rgb(158 + v, 212 + v, 194 + v);
        return (c.R, c.G, c.B, 112);
    }

    /// <summary>
    /// Quarz im Gang: milchig weiß, zu schrägen Kristallbündeln erstarrt, jede Bruchfläche fängt das Licht anders; dazwischen haardünne
    /// graue und rostige Risse. Ruhig genug, dass sich große Flächen nicht sichtbar wiederholen.
    /// </summary>
    private static Texel VeinQuartz(int x, int y, int variant)
    {
        int s = 8241 + variant * 100;
        double px = x + 0.5, py = y + 0.5;
        // schräg gescherte Zellen (Schritt 2 auf 1, damit die Kachel nahtlos bleibt): längliche Splitter statt Pflaster
        double sx = px + py * 0.5 + Value(s + 5, px, py, 16) * 2;
        var (d1, d2, id, cx, cy) = Cells(s, px + Value(s + 6, px, py, 8) * 2.4, py + Value(s + 7, px, py, 8) * 2.4, 8);
        double face = Hashing.Unit(s + 1, id, 0, 1), v = (face - 0.5) * 30 + Value(s + 2, px, py, 16) * 6 + Rough(s + 9, px, py) * 24 + (Hashing.Unit(s + 3, x, y, 1) - 0.5) * 16;
        v += System.Math.Clamp((cx - px + (cy - py)) * 1.5, -8, 10);
        if (Hashing.Unit(s + 8, (int)System.Math.Floor(sx) & 31, id, 1) < 0.16) v += 9; // Glanz auf einzelnen Fasern
        if (d2 - d1 < 0.45) v -= face < 0.5 ? 24 : 12;
        double rust = d2 - d1 < 0.8 && Hashing.Unit(s + 4, id, 1, 1) < 0.14 ? 0.24 : 0;
        return Rgb(202 + v - rust * 20, 196 + v - rust * 55, 188 + v - rust * 90);
    }

    /// <summary>Derselbe Quarz mit Gold: gezackte Adern und verstreute Körner.</summary>
    private static Texel VeinGold(int x, int y, double from, int variant)
    {
        int s = 8251 + variant * 100;
        double px = x + 0.5, py = y + 0.5;
        double vein = 1 - System.Math.Abs(Fbm(s, px, py, 16)) * 5.5, patch = 0.5 + 0.5 * Value(s + 1, px, py, 16);
        bool gold = vein * (0.55 + 0.75 * patch) > from || Hashing.Unit(s + 2, x / 2, y / 2, 1) < 0.045;
        if (!gold) return VeinQuartz(x, y, variant) is var q ? Rgb(q.R * 0.93, q.G * 0.92, q.B * 0.92) : default;
        double v = (Hashing.Unit(8254, x, y, 1) - 0.5) * 34 + Value(8255, px, py, 4) * 14;
        return Rgb(206 + v, 162 + v, 78 + v * 0.8);
    }

    /// <summary>Stirnholz der Rahmen und Leisten: enge, flache Jahresringe.</summary>
    private static Texel FrameEnd(int x, int y)
    {
        double d = y + 0.5 + Value(8261, x + 0.5, y + 0.5, 16) * 2.4 + (x - 16) * (x - 16) * 0.012;
        double v = (Hashing.Unit(8262, x, y, 1) - 0.5) * 8;
        return d % 3 < 1 ? Rgb(112 + v, 80 + v, 47 + v) : Rgb(158 + v, 120 + v, 77 + v);
    }

    /// <summary>Blankes Metall: ruhige Wolken, feine Striche, je Fleck etwas anderer Glanz.</summary>
    private static Texel Metallic(int seed, int x, int y, (int R, int G, int B) c, double spread)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = Value(seed, px, py, 16) * spread + Value(seed + 40, px, py, 4) * spread * 0.4 + (Hashing.Unit(seed, y, x / 6, 1) - 0.5) * spread * 0.7;
        return Rgb(c.R + v, c.G + v, c.B + v * 0.8);
    }

    /// <summary>Glasgemenge: heller Sand, graue Asche und ein paar dunkle Holzkohlekrümel.</summary>
    private static Texel Batch(int x, int y)
    {
        double grain = Hashing.Unit(8271, x, y, 1), ash = 0.5 + 0.5 * Value(8272, x + 0.5, y + 0.5, 8);
        double v = (Hashing.Unit(8273, x, y, 2) - 0.5) * 24;
        if (grain < 0.02) return Rgb(64 + v, 60 + v, 58 + v);
        return grain < ash * 0.7 ? Rgb(176 + v, 174 + v, 170 + v) : Rgb(222 + v, 206 + v, 164 + v);
    }
}
