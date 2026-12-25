using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Bauen und Einrichten: Oberflächen der Gruppe „Farben“ (Kacheln 0–63 der Gruppe, keine Symbole): je Farbe Tuch, Saum, angerührte Farbe und Färbebad.</summary>
public static partial class TextureAtlas
{
    private static Texel? DyesTexel(int k, int x, int y) => k switch
    {
        < Dyes.TileHem0 => DyedCloth(x, y, (Dye)k),
        < Dyes.TilePaint0 => DyedHem(x, y, (Dye)(k - Dyes.TileHem0)),
        < Dyes.TileBath0 => PaintTexel(x, y, (Dye)(k - Dyes.TilePaint0)),
        < Dyes.TileBowl => DyeBathTexel(x, y, (Dye)(k - Dyes.TileBath0)),
        Dyes.TileBowl => DyeBowlTexel(x, y),
        _ => null,
    };

    /// <summary>Gefärbtes Leinen: dasselbe Gewebe wie das ungefärbte, die Farbe hier und da etwas satter eingezogen.</summary>
    private static Texel DyedCloth(int x, int y, Dye dye)
    {
        var (r, g, b) = Dyes.Rgb(dye);
        double dark = dye is Dye.Black ? 2.6 : dye is Dye.Brown or Dye.Purple or Dye.Blue ? 1.6 : 1.2;
        return Shaded(PartCloth(x, y, (r, g, b), 10 + (int)dye, dark), 1 + Fbm(10800, x + 0.5, y + 0.5, 16) * 0.07);
    }

    /// <summary>Das lose Ende mit gesäumten Rändern wie am ungefärbten Leinen, die Stiche aus hellem Garn.</summary>
    private static Texel DyedHem(int x, int y, Dye dye)
    {
        var cloth = DyedCloth(x, y, dye);
        if (x is 20 or 24 && y % 4 != 3) return dye == Dye.White ? BandageMul((176, 150, 108), 0.95) : BandageMul((222, 206, 168), 0.92 + PartNoise(7735, x, y) * 0.1);
        return x is 21 or 23 ? Shaded(cloth, 0.86) : cloth;
    }

    /// <summary>Angerührte Farbe im Schälchen: dick und satt, vom Rühren ein paar hellere Schlieren, oben links ein Glanzpunkt.</summary>
    private static Texel PaintTexel(int x, int y, Dye dye)
    {
        var (r, g, b) = Dyes.Rgb(dye);
        double dx = x - 15.5, dy = y - 15.5, far = System.Math.Sqrt(dx * dx + dy * dy), swirl = System.Math.Sin(far * 0.9 + System.Math.Atan2(dy, dx) * 2);
        double lift = (swirl > 0.72 ? 16 : swirl < -0.8 ? -9 : 0) + PartNoise(10810, x, y) * 6;
        if (y is 11 or 12 && x is >= 11 and <= 14 || y == 13 && x is 11 or 12) lift += dye == Dye.White ? 16 : 58;
        return Rgb(r + lift, g + lift, b + lift);
    }

    /// <summary>Färbebad: die Farbe in viel Wasser, heller und kühler, mit Wellen.</summary>
    private static Texel DyeBathTexel(int x, int y, Dye dye)
    {
        var (r, g, b) = Dyes.Rgb(dye);
        double wave = Value(10820, x + 0.5, y + 0.5, 4) * 10 + Value(10821, x + 0.5, y + 0.5, 8) * 8 + PartNoise(10822, x, y) * 5;
        if (y is 12 or 13 && x is >= 12 and <= 15) wave += 46;
        const double water = 0.22;
        return Rgb(r + (92 - r) * water + wave, g + (120 - g) * water + wave, b + (138 - b) * water + wave);
    }

    /// <summary>Das Schälchen: heller, an der Luft getrockneter Ton mit Fingerspuren in waagerechten Streifen.</summary>
    private static Texel DyeBowlTexel(int x, int y)
    {
        double light = System.Math.Sin(y * System.Math.PI / 2.7) * 5 + Fbm(10830, x + 0.5, y + 0.5, 8) * 8 + PartNoise(10831, x, y) * 8;
        return Rgb(190 + light, 166 + light, 136 + light);
    }
}
