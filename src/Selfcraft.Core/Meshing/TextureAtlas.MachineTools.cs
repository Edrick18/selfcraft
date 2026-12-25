using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Industrie und Moderne: Oberflächen der Gruppe „Werkzeugmaschinen“ (Kacheln 0–63 der Gruppe, keine Symbole). Ein Modellpixel sind zwei Bildpunkte. Die
/// vier Maschinen unterscheiden sich schon in der Farbe: flaschengrüner Lack, schwarzer Guss, Blaugrau, helles Gehäuse mit dunklem Rahmen.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly MetalLook
        StainlessChip = new((198, 204, 208), (164, 170, 176), (150, 148, 140), 0),
        PressCast = new((58, 59, 63), (46, 47, 51), (96, 72, 58), 0.05);

    /// <summary>Leuchtet von selbst: Lampe und Schirm.</summary>
    internal static bool MachineToolGlows(int tile) => tile == MachineTools.Tile(MachineTools.TileLampOn) || tile == MachineTools.Tile(MachineTools.TileScreenOn);

    private static Texel? MachiningTexel(int k, int px, int py)
    {
        int seed = 17330 + k * 43;
        double x = px + 0.5, y = py + 0.5, grit = Hashing.Unit(seed, px, py, 1) - 0.5;
        if (k is >= MachineTools.TileSwarf0 and < MachineTools.TileSwarf0 + 7) return Curls(seed, px, py, SwarfLook(k - MachineTools.TileSwarf0));
        switch (k)
        {
            case MachineTools.TileCast: // Drehbank: flaschengrüner Lack auf Guss, an den Griffstellen dunkel von Öl
                return Lacquer(seed, px, py, Blend((60, 88, 68), (44, 56, 46), System.Math.Max(0, Fbm(seed + 3, x, y, 16)) * 1.1), 0.42);
            case MachineTools.TileCastEdge: // bearbeitete Kanten und Bleche: grau, geölt
                return Rolled(seed, px, py, IronLook, 16, 0.8);
            case MachineTools.TileSteel:
                return Rolled(seed, px, py, SteelLook, 8, 0.9);
            case MachineTools.TileSteelEnd: // plangedreht: heller, mit feinen Ringen
                return Rolled(seed, py, px, SteelLook, 24, 0.7);
            case MachineTools.TileWay: // geschliffene Führungsbahn: sehr hell, Schliff in einer Richtung, vom Öl gestreift
                return Rolled(seed, px, py, SteelLook, Hashing.Unit(seed, 0, py / 2, 4) > 0.8 ? 12 : 34, 1.2);
            case MachineTools.TileBrass:
                return Rolled(seed, px, py, BrassLook, Fbm(seed + 3, x, y, 8) > 0.34 ? -22 : 2);
            case MachineTools.TileGear: // Zahnkranz: dunkler Guss, die Flanken blank gelaufen
            {
                double rub = Value(seed + 2, x, y, 4);
                return rub > 0.36 ? MetalLit((138, 138, 137), grit * 24) : MetalLit(Blend((84, 84, 86), (54, 48, 43), System.Math.Clamp(0.4 - rub, 0, 1)), grit * 22 + rub * 14);
            }
            case MachineTools.TileBelt: // Leder: rotbraun, längs gestreift, alle acht Bildpunkte eine Naht
            {
                double stripe = (Hashing.Unit(seed, px, 0, 3) - 0.5) * 16 + Value(seed + 2, x, y, 8) * 14;
                return MetalLit(Blend((122, 78, 48), (92, 58, 38), 0.5 + Fbm(seed + 4, x, y, 8)), stripe + grit * 18 - (py % 16 == 7 ? 34 : 0));
            }
            case MachineTools.TileSwarf:
                return Curls(seed, px, py, SteelLook);
            case MachineTools.TileBoard: // Programmtafel: vergilbtes Papier unter Firnis, feine Linien
            {
                bool line = px % 8 == 0 || py % 8 == 0;
                return MetalLit(Blend((206, 194, 158), (180, 164, 126), 0.4 + Fbm(seed + 2, x, y, 16)), grit * 12 - (line ? 16 : 0));
            }
            case MachineTools.TilePress: // schwarzer Guss
                return Casting(seed, px, py, PressCast);
            case MachineTools.TilePressEdge: // abgenutzte Kanten daran
                return Beaten(seed, px, py, IronLook, 10, 0.4);
            case MachineTools.TileLacquer: // Fräsmaschine: blaugrauer Lack
                return Lacquer(seed, px, py, (96, 118, 136), 0.16);
            case MachineTools.TileLacquerEdge:
                return Lacquer(seed, px, py, (62, 76, 92), 0.2);
            case MachineTools.TilePanel: // Tastenfeld: Knöpfe im Raster von zwei Pixeln, dazwischen dunkles Blech
            {
                int bx = px >> 2, by = py >> 2, ix = px & 3, iy = py & 3;
                if (ix == 3 || iy == 3) return Moulded(seed, px, py, (52, 56, 62));
                double pick = Hashing.Unit(seed, bx, by, 5);
                var c = pick < 0.12 ? (176, 58, 44) : pick < 0.26 ? (76, 140, 84) : pick < 0.42 ? (206, 172, 78) : (188, 190, 184);
                return MetalLit(c, grit * 10 + (iy == 0 ? 14 : iy == 2 ? -22 : 0));
            }
            case MachineTools.TileHose: // Metallschlauch: Ringe
                return Moulded(seed, px, py, (44, 45, 48), (py & 3) == 0 ? 26 : (py & 3) == 2 ? -14 : 0);
            case MachineTools.TileCase: // Gehäuse: helles Blech, kaum gebraucht
                return MetalLit((204, 207, 203), grit * 9 + Value(seed + 5, x, y, 16) * 5 + Fbm(seed + 2, x, y, 8) * 7);
            case MachineTools.TileFrame:
                return Lacquer(seed, px, py, (58, 63, 70), 0.06);
            case MachineTools.TileGlass:
                return MetalLit((150, 176, 184), grit * 8 + ((px + py) % 32 < 5 ? 26 : 0));
            case MachineTools.TileLampOn:
                return Rgb(238 + grit * 14, 244 + grit * 12, 226 + grit * 16);
            case MachineTools.TileLampOff:
                return MetalLit((126, 132, 128), grit * 14 + ((px & 7) == 0 ? -16 : 0));
            case MachineTools.TileScreenOn: // Schirm: dunkles Blaugrün mit einem Raster und hellen Zeilen am Rand; in der Mitte steht das Teil
            {
                bool grid = px % 8 == 0 || py % 8 == 0;
                double dash = Hashing.Unit(seed, px / 3, py / 4, 6);
                if (py % 16 == 3 && dash > 0.45) return Rgb(120, 214, 186);
                return grid ? Rgb(34, 92, 92) : Rgb(18 + grit * 8, 54 + grit * 10, 60 + grit * 10);
            }
            case MachineTools.TileScreenOff:
                return MetalLit((34, 40, 44), grit * 10 + ((px + py) % 32 < 6 ? 16 : 0));
            case MachineTools.TileStripe: // Zierband
                return Lacquer(seed, px, py, (34, 116, 124), 0.05);
            case MachineTools.TileInside: // Arbeitsraum: dunkles, mattes Blech, davor hebt sich das Werkstück ab; vom Kühlwasser gefleckt
                return MetalLit((78, 86, 92), grit * 10 + Fbm(seed + 2, x, y, 8) * 26);
            case MachineTools.TileTread: // Riffelblech: schräge Stollen, abwechselnd
            {
                int cx = px >> 2, cy = py >> 2;
                bool bump = ((cx + cy) & 1) == 0 ? (px & 3) == (py & 3) : (px & 3) == 3 - (py & 3);
                return bump ? MetalLit((116, 118, 120), grit * 20) : MetalLit((74, 76, 79), grit * 22 + Value(seed + 2, x, y, 8) * 12);
            }
            case MachineTools.TileRod: // gewalzte Stange: Längsriefen unter dünner Walzhaut
                return Rolled(seed, px, py, new((128, 132, 138), (104, 108, 115), (112, 92, 78), 0.02), py % 8 == 2 ? 14 : 0, 1.1);
            case MachineTools.TileBrassSheet:
                return Rolled(seed, px, py, FreshBrass, 6, 0.15);
            case MachineTools.TileBrassIngot:
                return Beaten(seed, px, py, FreshBrass, -2, 0.3);
            case MachineTools.TileScrew:
                return Rolled(seed, py, px, SteelLook, -26);
            case MachineTools.TileRubber:
                return Moulded(seed, px, py, (38, 38, 41));
            case MachineTools.TileGrip: // rote Griffe und Not-Aus
                return Lacquer(seed, px, py, (172, 44, 34), 0.18);
            case MachineTools.TileCrate:
                return Rolled(seed, px, py, ZincLook, 0);
            case MachineTools.TileBlank: // Rohling aus Stahl: graublaue Haut vom Walzen
                return Rolled(seed, px, py, MillSkin, 4, 0.8);
            case MachineTools.TileWood: // frisch gedrehtes Holz
                return MetalLit(Blend((206, 170, 118), (182, 142, 92), 0.5 + System.Math.Sin((y + Fbm(seed + 2, x, y, 16) * 6) * 0.9) * 0.4), grit * 12);
            case MachineTools.TileOil:
                return MetalLit((34, 33, 33), grit * 12 + Value(seed + 2, x, y, 8) * 18);
            case MachineTools.TileDial: // Uhr: helles Blatt mit dunklen Strichen
                return px % 8 < 2 && py % 4 == 1 ? Rgb(54, 52, 50) : MetalLit((222, 218, 204), grit * 10);
            default:
                return null;
        }
    }

    /// <summary>Blankes Messing, satter gelb als das angelaufene an Schildern und Lampen; sonst sähe ein Blech davon aus wie ein Brett.</summary>
    private static readonly MetalLook FreshBrass = new((206, 163, 62), (188, 146, 56), (150, 118, 54), 0);

    private static MetalLook SwarfLook(int i) => i switch { 0 => CopperLook, 1 => BronzeLook, 2 => BrassLook, 3 => CastLook with { Body = (92, 93, 95) }, 4 => IronLook with { Body = (112, 113, 114) }, 5 => SteelLook, _ => StainlessChip };

    /// <summary>Krause Späne: kurze helle Bögen über dunklen Lücken.</summary>
    private static Texel Curls(int seed, int px, int py, MetalLook m)
    {
        double x = px + 0.5, y = py + 0.5;
        var (d1, d2, id, cx, cy) = Cells(seed + 11, x, y, 4);
        double ring = System.Math.Abs(System.Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - 1.6);
        double gap = d2 - d1 < 0.7 ? -46 : 0, shine = ring < 0.6 ? 30 : -8;
        return MetalLit(Blend(m.Body, m.Dull, Hashing.Unit(seed, id, 0, 5)), gap + shine + (Hashing.Unit(seed, px, py, 1) - 0.5) * 30);
    }
}
