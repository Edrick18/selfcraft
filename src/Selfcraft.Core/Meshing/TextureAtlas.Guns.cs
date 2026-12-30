using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Fernwaffen: Oberflächen der Waffenbank, der Waffen und ihres Zubehörs (Kacheln der Gruppe <see cref="ModernGroup.GunParts"/>, keine Symbole). Alles
/// Längliche liegt in seinem Modell entlang Y, darum läuft die Maserung hier von oben nach unten.
/// </summary>
public static partial class TextureAtlas
{
    // Der Lauf ist dunkel und kühl, damit er sich vom Schaft abhebt, rohes Schmiedeeisen fast schwarz, das Schloss blank mit einem Stich ins Graue
    private static readonly MetalLook
        BarrelLook = new((84, 88, 98), (66, 70, 80), (104, 84, 72), 0.02),
        ForgedLook = new((64, 63, 64), (48, 47, 49), (98, 68, 52), 0.12),
        LockLook = new((138, 139, 140), (112, 114, 117), (104, 88, 76), 0.02),
        TemperedLook = new((78, 88, 116), (62, 70, 96), (110, 84, 92), 0),
        LeadLook = new((108, 111, 120), (86, 89, 98), (134, 136, 140), 0.12),
        BluedLook = new((63, 66, 72), (47, 50, 55), (98, 94, 91), 0.02), // dunkler Stahl mit einem Hauch Blau, nicht blau: Der Himmel färbt ihn noch dazu
        GroundLook = new((122, 126, 133), (98, 102, 110), (104, 92, 84), 0),
        SilverSteelLook = new((166, 170, 175), (138, 142, 148), (150, 146, 140), 0),
        PrimerLook = new((178, 108, 74), (148, 86, 58), (120, 76, 56), 0.02);

    /// <summary>Holz der Schäfte: die Töne der Bretter, vom Öl satter und dunkler.</summary>
    private static (int R, int G, int B) StockTone(TreeKind kind)
    {
        ushort planks = Trees.All.First(t => t.Kind == kind).Planks;
        int at = planks - BlockIds.BirchPlanks;
        var c = kind is TreeKind.GreenBamboo or TreeKind.BrownBamboo ? (186, 164, 108) : at >= 0 && at < WoodFigures.Length - 1 ? WoodFigures[at + 1].Tone : FrameOak;
        double mean = (c.Item1 + c.Item2 + c.Item3) / 3.0;
        int Oiled(double v, double warm) => (int)System.Math.Clamp((mean + (v - mean) * 1.5) * 0.88 * warm, 0, 255);
        var tone = (Oiled(c.Item1, 1.12), Oiled(c.Item2, 0.97), Oiled(c.Item3, 0.84));
        return kind == TreeKind.CrimsonKing ? Blend(tone, (104, 40, 40), 0.35) : tone; // roter Ahorn: dieselben Bretter, das Herzholz rötlich
    }

    private static readonly System.Lazy<(int R, int G, int B)[]> StockTones = new(() => [.. Enumerable.Range(0, Trees.All.Count).Select(k => StockTone((TreeKind)k))]);

    private static Texel? GunPartsTexel(int k, int px, int py)
    {
        int seed = 14200 + k * 43;
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 1) - 0.5;
        if (k >= WeaponBench.TileWood0 && k < WeaponBench.TileWood0 + Trees.All.Count) return Beam(seed, py, px, StockTones.Value[k - WeaponBench.TileWood0], 0.8, false);
        switch (k)
        {
            case WeaponBench.TileTop: // Platte: dicke Bohlen, zerschnitten, mit Öl- und Brandflecken
            {
                var c = Board(seed, px, py, (140, 104, 70), 16, false);
                double cut = Hashing.Unit(seed, Wrap(px + py / 3, 32) / 5, py, 5), stain = Fbm(seed + 3, x, y, 16);
                double light = cut < 0.05 ? -30 : cut > 0.965 ? 16 : 0;
                if (stain > 0.34) light -= (stain - 0.34) * 120;
                return Tone((c.R, c.G, c.B), light + grit * 6);
            }
            case WeaponBench.TileSide:
                return Beam(seed, px, py, (118, 86, 58), 1, true);
            case WeaponBench.TileEnd:
                return Butt(seed, px, py, (150, 116, 80), 16, 16);
            case WeaponBench.TileBarrel: // feine Züge längs
                return Rolled(seed, py, px, BarrelLook, 0, 0.7);
            case WeaponBench.TileBright:
                return Rolled(seed, py, px, LockLook, 0, 0.6);
            case WeaponBench.TileBrass:
                return Rolled(seed, py, px, BrassLook, -8, 0.6);
            case WeaponBench.TileBore:
                return MetalLit((22, 21, 22), grit * 10);
            case WeaponBench.TileLead: // stumpf, mit der hellen Haut von frischem Guss
                return Beaten(seed, px, py, LeadLook, 0, 0.35);
            case WeaponBench.TilePowder: // Körner: schwarz, einzelne glänzen
            {
                double grain = Hashing.Unit(seed, px / 2, py / 2, 2);
                return grain > 0.86 ? MetalLit((96, 98, 106), grit * 20) : MetalLit((44, 44, 48), (grain - 0.5) * 44 + grit * 14);
            }
            case WeaponBench.TilePaper: // gefettetes Leinen, fein gewebt, mit dunklen Fettflecken
            {
                double weave = ((px ^ py) & 1) == 0 ? 7 : -7, fat = Fbm(seed + 2, x, y, 8);
                return Tone(fat > 0.2 ? (176, 152, 108) : (202, 184, 146), weave + grit * 9);
            }
            case WeaponBench.TileMatch: // gedrehte Schnur, grau vom Salpeter
            {
                int m = Wrap(px + py * 2, 8);
                return Tone((148, 134, 108), (m < 2 ? -46 : m < 4 ? 2 : m < 6 ? 16 : -10) + grit * 14);
            }
            case WeaponBench.TileEmber:
                return Hashing.Unit(seed, px / 2, py / 2, 3) < 0.28 ? Tone((150, 40, 16), grit * 30) : Tone((250, 138, 40), grit * 50);
            case WeaponBench.TileLeather:
                return Tone((104, 70, 44), Fbm(seed, x, y, 8) * 18 + grit * 12);
            case WeaponBench.TileSulfur: // gelb und spröde, in den Klüften grünlich
            {
                var c = Cells(seed, x, y, 8);
                double split = c.D2 - c.D1 < 1.1 ? -34 : 0;
                return Tone(Blend((226, 200, 66), (188, 176, 70), Fbm(seed + 2, x, y, 8) + 0.4), split + (Hashing.Unit(seed, c.Id, 0, 2) - 0.5) * 26 + grit * 12);
            }
            case WeaponBench.TileRaw:
                return Beaten(seed, px, py, ForgedLook, 0, 0.8);
            case WeaponBench.TileDamp: // feucht: dunkel, mit einem matten Schein
                return Tone((58, 56, 60), Fbm(seed, x, y, 8) * 20 + (Value(seed + 4, x, y, 4) > 0.5 ? 14 : 0) + grit * 8);
            case WeaponBench.TileCake: // getrocknet: grau, rissig
            {
                var c = Cells(seed, x, y, 16);
                return Tone((92, 90, 92), (c.D2 - c.D1 < 1.2 ? -40 : 0) + Fbm(seed + 2, x, y, 8) * 14 + grit * 12);
            }
            case WeaponBench.TileFlint:
                return Tone((74, 70, 70), Value(seed, x, y, 8) * 20 + (Value(seed + 1, x, y, 4) > 0.55 ? 26 : 0) + grit * 6);
            case WeaponBench.TileSpring: // blau angelassen
                return Rolled(seed, py, px, TemperedLook, 0, 0.5);
            case WeaponBench.TileTeeth: // Hieb der Feile: schräge Rillen über Kreuz
                return MetalLit((122, 124, 126), (Wrap(py * 2 + px, 6) < 2 ? -46 : 10) + (Wrap(py * 2 - px, 8) == 0 ? -20 : 0) + grit * 10);
            case WeaponBench.TileHorn: // Horn: hell und dunkel geflammt
                return Tone(Blend((188, 160, 116), (92, 68, 46), Value(seed, x, y * 0.25, 8) * 0.7 + 0.35), Value(seed + 1, x, y * 0.25, 2) * 8 + grit * 5);
            case WeaponBench.TileMix: // grau, darin gelbe und weiße Krümel
            {
                double crumb = Hashing.Unit(seed, px / 2, py / 2, 2);
                return crumb > 0.88 ? Tone((214, 192, 84), grit * 20) : crumb < 0.14 ? Tone((206, 204, 198), grit * 20) : Tone((78, 76, 78), (crumb - 0.5) * 30 + grit * 14);
            }
            case WeaponBench.TileBlued: // brüniert: dunkles Blaugrau, an den Kanten durchgescheuert
                return Rolled(seed, py, px, BluedLook, 0, 0.45);
            case WeaponBench.TileSteel:
                return Rolled(seed, py, px, GroundLook, 0, 0.5);
            case WeaponBench.TileDark: // matt und körnig, fast ohne Glanz
                return MetalLit((52, 54, 58), Fbm(seed, x, y, 8) * 9 + grit * 7);
            case WeaponBench.TileStainless:
                return Rolled(seed, py, px, SilverSteelLook, 0, 0.45);
            case WeaponBench.TileHull or WeaponBench.TileSlugHull: // gewachstes Leinen, längs gewickelt
            {
                bool shot = k == WeaponBench.TileHull;
                return Tone(shot ? (150, 48, 40) : (52, 88, 62), (Wrap(px, 8) == 0 ? -16 : 0) + (((px ^ py) & 1) == 0 ? 3 : -3) + Fbm(seed, x, y, 8) * 12 + grit * 8);
            }
            case WeaponBench.TileGlass: // dunkel mit einem schrägen Schein
            {
                double shine = Wrap(px + py, 32) is >= 9 and < 15 ? 46 : Wrap(px + py, 32) is >= 17 and < 19 ? 26 : 0;
                return Tone((44, 62, 86), shine + (16 - y) * 0.9 + grit * 4);
            }
            case WeaponBench.TileRedDot:
                return Tone((255, 46, 34), grit * 14);
            case WeaponBench.TileLamp or WeaponBench.TileLampLit: // Reflektor in Ringen, in der Mitte die Birne
            {
                double far = System.Math.Sqrt((x - 16) * (x - 16) + (y - 16) * (y - 16));
                return k == WeaponBench.TileLampLit ? Tone((255, 244, 206), (far < 7 ? 10 : -far * 0.8) + grit * 4)
                    : Tone(far < 4 ? (196, 188, 160) : (142, 148, 154), Wrap((int)far, 4) == 0 ? -18 : 6);
            }
            case WeaponBench.TilePropellant: // feine graugrüne Plättchen
            {
                double flake = Hashing.Unit(seed, px / 2, (py + px / 4) / 2, 2);
                return Tone((98, 102, 84), (flake - 0.5) * 52 + grit * 10);
            }
            case WeaponBench.TileDough:
                return Tone((84, 78, 68), Fbm(seed, x, y, 8) * 24 + (Value(seed + 4, x, y, 4) > 0.55 ? 12 : 0) + grit * 7);
            case WeaponBench.TileCopper:
                return Rolled(seed, py, px, PrimerLook, 0, 0.5);
            default:
                return null;
        }
    }
}
