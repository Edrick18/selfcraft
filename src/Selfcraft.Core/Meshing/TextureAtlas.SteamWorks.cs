using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Industrie: Oberflächen der Gruppe „Dampf“ (Kacheln 0–63 der Gruppe, keine Symbole).</summary>
public static partial class TextureAtlas
{
    private static Texel? SteamWorksTexel(int k, int x, int y)
    {
        int seed = 11200 + k * 41;
        double grit = Hashing.Unit(seed, x, y, 1) - 0.5;
        switch (k)
        {
            case Steam.TilePlate: // verrußtes Kesselblech in Bahnen von acht Pixeln, an den Stößen genietet; hier und da Rost
            {
                double soot = Fbm(seed + 5, x + 0.5, y + 0.5, 16), run = Hashing.Unit(seed, x, 0, 6), fleck = Fbm(seed + 13, x, y, 8) + grit * 0.25;
                var c = Blend((78, 78, 79), (46, 45, 45), 0.25 + soot * 1.3);
                if (fleck > 0.62) c = Blend(c, (92, 64, 48), System.Math.Min(0.6, (fleck - 0.62) * 4));
                return MetalLit(c, Plated(x, y, 3) + grit * 13 + (run - 0.5) * 9);
            }
            case Steam.TileLagging: // Leinenbandage, schräg gewickelt: alle acht Bildpunkte eine Kante mit Schatten, Fäden kreuz und quer, Ruß in den Falten
            {
                int wrap = Wrap(x + y / 8, 32) & 7;
                double edge = wrap == 0 ? -34 : wrap == 1 ? 13 : wrap == 7 ? -8 : 0, weave = ((x + y) & 1) == 0 ? 5 : -5;
                double dirt = Fbm(seed + 3, x + 0.5, y + 0.5, 16);
                return MetalLit(Blend((168, 158, 138), (116, 104, 90), 0.2 + dirt * 1.1), edge + weave + grit * 16);
            }
            case Steam.TileFrame: // Guss unter mattem, abgestoßenem Rotbraun
                return Lacquer(seed, x, y, (112, 62, 50), 0.3, Relief((a, b) => Value(seed + 11, a, b, 4), x + 0.5, y + 0.5) * 10, CastLook);
            case Steam.TileRam: // geschmiedeter Klotz, von Öl dunkel
                return Beaten(seed, x, y, SteelLook with { Body = (112, 111, 110), Dull = (84, 82, 80), Crust = (70, 58, 48) }, 0, 0.7);
            case Steam.TileRib: // Heizkörperguss, matt gestrichen, oben auf den Gliedern liegt Staub
                return MetalLit(Blend((172, 167, 154), (142, 135, 122), 0.3 + Fbm(seed + 13, x + 0.5, y + 0.5, 16)), grit * 15 + Relief((a, b) => Value(seed + 11, a, b, 4), x + 0.5, y + 0.5) * 7);
            case Steam.TileGauge:
                return SteamGauge(seed, x, y, grit);
            case Steam.TileGlass: // Wasser im Standglas, an der Seite der helle Strich des Glases
                return (x & 7) < 2 ? Rgb(196, 214, 216) : Tone((70, 112, 128), grit * 14);
            case Steam.TileFace: // blank geschlagen und von der Stange blank gerieben
                return Rolled(seed, x, y, SteelLook, 6, 0.8);
            case Steam.TileBand: // verzinktes Blechband, Kanten angelaufen
                return Rolled(seed, x, y, new((124, 124, 121), (102, 100, 97), (100, 80, 64), 0.05), 0, 0.7);
            case Steam.TileNeedle:
                return Tone((34, 30, 28), grit * 10);
            case Steam.TileMark: // der rote Bereich der Skala
                return Tone((158, 42, 32), grit * 16);
            case Steam.TileBrass: // angelaufen, in den Vertiefungen Ruß
            {
                double soot = Fbm(seed + 5, x + 0.5, y + 0.5, 8) * 0.9 + Fbm(seed + 6, x + 0.5, y + 0.5, 16) * 0.5;
                return MetalLit(Blend((108, 88, 53), (50, 44, 37), 0.18 + soot * 1.5), grit * 18 + (Hashing.Unit(seed, x / 3, y, 2) - 0.5) * 10);
            }
            case Steam.TileBright: // von Händen und Reibung blank, nicht poliert
                return MetalLit(Blend((146, 121, 72), (98, 80, 49), 0.2 + Fbm(seed + 5, x + 0.5, y + 0.5, 8) * 1.2), grit * 16 + (Hashing.Unit(seed, x / 4, y, 2) - 0.5) * 12);
            default:
                return null;
        }
    }

    /// <summary>
    /// Zifferblatt des Manometers auf einer ganzen Kachel: vergilbte Emaille, ein Kranz aus elf Strichen über 240 Grad, jeder fünfte lang. Links und
    /// rechts gleich, weil die Kachel je nach Richtung des Kessels gespiegelt liegt; die Ecken sind Messing.
    /// </summary>
    private static Texel SteamGauge(int seed, int x, int y, double grit)
    {
        double dx = x - 15.5, dy = y - 15.5, r = System.Math.Sqrt(dx * dx + dy * dy);
        if (r > 15.2) return MetalLit((98, 80, 49), grit * 16);
        if (r > 14.2) return Tone((70, 60, 46), grit * 12);
        double angle = System.Math.Atan2(dx, -dy) * 180 / System.Math.PI; // 0 nach oben
        double step = (angle + 120) / 24, near = System.Math.Abs(step - System.Math.Round(step)) * 24 * System.Math.PI / 180 * r;
        int mark = (int)System.Math.Round(step);
        bool ink = System.Math.Abs(angle) <= 121 && near < 0.75 && r > (mark % 5 == 0 ? 9.2 : 11.2) && r < 13.4;
        if (ink) return Tone((44, 38, 34), grit * 10);
        return Tone((206, 198, 174), Fbm(seed + 2, x + 0.5, y + 0.5, 16) * 14 + grit * 8 - (r > 12.8 ? 8 : 0));
    }
}
