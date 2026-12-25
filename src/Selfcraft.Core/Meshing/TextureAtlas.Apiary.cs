using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Imkerei (<see cref="Apiary"/>): Blasebalg, Ruß, dicht gedrängte Bienen und die Farben der Honigsorten.</summary>
public static partial class TextureAtlas
{
    /// <summary>Farbe der Sorten nach dem Wiesenhonig: Heide dunkel rotbraun, Lavendel blass wie Elfenbein, Obstblüte hellgelb, Kornblume grünlich golden.</summary>
    private static readonly (double R, double G, double B)[] HoneyColors = [(150, 66, 26), (240, 222, 164), (252, 206, 66), (176, 168, 48)];

    /// <summary>Ein Bildpunkt des Wiesenhonigs in der Farbe einer Sorte: Hell und Dunkel bleiben, Wachs behält etwas von seinem Ton.</summary>
    private static Texel HoneyTint(Texel t, int sort, double keep)
    {
        var (r, g, b) = HoneyColors[sort - 1];
        double light = (t.R * 0.5 + t.G * 0.4 + t.B * 0.1) / 170, shine = System.Math.Max(0, light - 1.15) * 170;
        light = System.Math.Min(light, 1.15);
        return Rgb(Mix2(r * light + shine, t.R, keep), Mix2(g * light + shine, t.G, keep), Mix2(b * light + shine, t.B, keep));
    }

    private static Texel? ApiaryTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        switch (k)
        {
            case >= Apiary.TileHoney0 and < Apiary.TileComb0: return HoneyTint(VesselHoney(px, py), k - Apiary.TileHoney0 + 1, 0);
            case >= Apiary.TileComb0 and < Apiary.TileComb0 + Honey.Kinds - 1: return HoneyTint(FdCombFace(px, py), k - Apiary.TileComb0 + 1, 0.12);
            case Apiary.TileBellows:
            {
                // senkrechte Falten, die Kanten abgegriffen hell, die Tiefen dunkel
                double fold = System.Math.Abs(px % 8 - 3.5) / 3.5, v = Fbm(9901, x, y, 16) * 12 + (Hashing.Unit(9902, px, py, 1) - 0.5) * 8;
                double tone = v + (0.5 - fold) * 46;
                return Rgb(128 + tone, 82 + tone * 0.8, 48 + tone * 0.6);
            }
            case Apiary.TileSoot:
            {
                double v = Fbm(9911, x, y, 8) * 14 + (Hashing.Unit(9912, px, py, 1) - 0.5) * 6;
                return Rgb(40 + v, 36 + v, 33 + v);
            }
            case Apiary.TileSwarm:
            {
                // Schuppen aus Bienen: jede vier Bildpunkte breit und fünf hoch, reihenweise versetzt, hell am Kopf, dunkel gestreift, dazwischen Schatten
                int row = py / 5, cx = (px + (row & 1) * 2) % 32, col = cx / 4, u = cx % 4, v = py % 5;
                double own = (Hashing.Unit(9921, col, row, 1) - 0.5) * 34, fine = (Hashing.Unit(9922, px, py, 1) - 0.5) * 12;
                if (u == 0 || v == 4) return Rgb(38 + fine, 24 + fine * 0.8, 12 + fine * 0.5);
                double ring = v is 1 or 3 ? 1 : 0;
                double wing = u == 3 && v < 3 ? 26 : 0;
                return Rgb(Mix2(178, 92, ring) + own + fine + wing, Mix2(118, 56, ring) + own * 0.8 + fine + wing, Mix2(42, 24, ring) + own * 0.4 + fine * 0.6 + wing);
            }
            case Apiary.TileWaxCloth or Apiary.TileWaxFold: // Leinen, vom Wachs gelb und an den Knicken heller; außen ein Muster aus kleinen Sechsecken
            {
                bool print = k == Apiary.TileWaxCloth;
                double weave = ((px + py) % 2 == 0 ? 3 : -3) + (Hashing.Unit(9941, px, py, 1) - 0.5) * 8, sheen = Fbm(9942, x, y, 9) * 26, crease = Fbm(9943, x, y, 5) > 0.42 ? 14 : 0;
                int row = py / 8, cx = (px + row % 2 * 5) % 10, cy = py % 8;
                bool line = cy switch { 0 => cx is 4 or 5, 1 => cx is 2 or 3 or 6 or 7, 2 or 3 or 4 => cx is 1 or 8, 5 => cx is 2 or 3 or 6 or 7, 6 => cx is 4 or 5, _ => false };
                double tone = weave + sheen + crease - (print ? 0 : 16);
                return print && line ? Rgb(186 + tone * 0.7, 122 + tone * 0.6, 44 + tone * 0.4) : Rgb(226 + tone * 0.7, 196 + tone * 0.8, 124 + tone);
            }
            case Apiary.TileSteel: // Rückwand der Automatikbeute: gebürstet, mit Reihen feiner Lüftungslöcher
            {
                bool field = px is > 3 and < 28 && py is > 3 and < 28, dot = field && px % 4 is 1 or 2 && py % 4 is 1 or 2 && field;
                return dot ? Rgb(52 + (px % 4) * 5, 54 + (px % 4) * 5, 58 + (px % 4) * 5) : Brushed(9931, px, py, px is 0 or 31 || py is 0 or 31 ? -16 : 4, 0.7);
            }
            default: return null;
        }
    }
}
