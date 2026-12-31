using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Oberflächen der Gruppe Metall: Rüstung aus Schwarzbronze, Meteoreisen, Silber und Gold
public static partial class TextureAtlas
{
    /// <summary>Grundfarbe an der Rüstung: Gold satter als am Barren, sonst sähen die Teile im Fach aus wie Leinen.</summary>
    private static (int R, int G, int B) ArmorTone(Metal m) => m == Metal.Gold ? (230, 178, 66) : MetalColor(m);

    /// <summary>
    /// Verarbeitung der späteren Rüstungsmetalle: Schwarzbronze dunkel gegossen mit violettem Anlauf und blanken Kanten, Meteoreisen mit den gekreuzten Streifen seiner
    /// Kristalle (geätzt), Silber glatt poliert mit dunkel angelaufenen Stellen, Gold mit gepunzten Perlen.
    /// </summary>
    private static Texel WorkedLater(ArmorStuff stuff, int px, int py, double tone, int depth)
    {
        var c = ArmorTone(ArmorParts.MetalOf(stuff)!.Value);
        switch (stuff)
        {
            case ArmorStuff.BlackBronze:
                if (depth == 2) tone += 34;
                else if (depth == 3) tone -= 16;
                if (Hashing.Unit(8801, (px + py) / 5, (px - py + 64) / 5, 3) < 0.22) return Rgb(c.R * 0.92 + tone + 6, c.G * 0.86 + tone - 4, c.B * 1.02 + tone + 12);
                return Rgb(c.R + tone, c.G + tone * 0.94, c.B + tone * 0.9);
            case ArmorStuff.MeteoricIron:
            {
                // drei Scharen feiner Streifen, stückweise unterbrochen
                bool Lath(int along, int across, int seed) => (across + 960) % 7 == 0 && Hashing.Unit(8810 + seed, (across + 960) / 7, (along + 960) / 9, 5) < 0.62;
                bool lath = Lath(px - py, px + py, 1) || Lath(px + py, px - py, 2) || Lath(px, py * 2 - px / 2, 3);
                tone = tone * 0.8 + (lath ? 34 : -10);
                return Rgb(c.R + tone, c.G + tone, c.B + tone + (lath ? 6 : 0));
            }
            case ArmorStuff.Silver:
                if (Hashing.Unit(8821, px / 3, py / 3, 7) < 0.07) return Rgb(c.R * 0.72 + tone * 0.6, c.G * 0.72 + tone * 0.6, c.B * 0.78 + tone * 0.6);
                tone = tone * 0.9 + 6 + ((px - py + 64) % 18 is 0 or 1 ? 26 : 0);
                return Rgb(c.R + tone, c.G + tone, c.B + tone);
            default: // Gold
                tone = tone * 0.9 + (px % 5 == 1 && py % 5 == 1 ? 46 : px % 5 is 1 or 2 && py % 5 is 1 or 2 ? 10 : px % 5 == 3 && py % 5 is 2 or 3 ? -20 : 0);
                return Rgb(c.R + tone, c.G + tone * 0.92, c.B + tone * 0.55);
        }
    }

    /// <summary>
    /// Tuch des geschneiderten Polsters: enge senkrechte Steppnähte mit gewölbten Bahnen dazwischen, alle paar Punkte versetzt abgenäht; die Borte ist dunkler und gedreht wie
    /// eine Kordel. <paramref name="color"/>: 0 ungefärbt, dann die Farben, zuletzt Rosa.
    /// </summary>
    private static Texel TailoredCloth(int color, bool trim, int px, int py)
    {
        (byte R, byte G, byte B) c = color == 0 ? ((byte)206, (byte)188, (byte)148) : Content.Wardrobe.ToneOf((World.Dye)(color - 1));
        double n = Hashing.Unit(8831, px, py, 2) * 10 - 5;
        if (trim)
        {
            int twist = (px + py) % 4;
            double t = n * 0.6 + (twist == 0 ? 24 : twist == 2 ? -20 : 0);
            return Rgb(c.R * 0.66 + t, c.G * 0.66 + t, c.B * 0.66 + t);
        }
        int lane = px % 8, stitch = (py + px / 8 * 4) % 8;
        double tone = n + (lane == 0 ? (py % 2 == 0 ? -46 : -30) : lane is 3 or 4 ? 14 : lane is 1 or 7 ? -10 : 4);
        if (lane != 0 && stitch == 0) tone -= 26; // Quernaht
        else if (lane != 0 && stitch == 1) tone += 8;
        return Rgb(c.R + tone, c.G + tone, c.B + tone);
    }
}
