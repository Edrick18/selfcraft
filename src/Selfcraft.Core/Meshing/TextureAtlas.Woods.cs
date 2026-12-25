using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bilder aus Vintage-Treue 8, Teil 1: sieben Baumarten, Bambus, Bambusstangen und Bretter je Holzart. Farben nach den Bildern im
/// Vintage-Story-Wiki und den echten Hölzern (das Wiki nennt keine Farben; vorläufig).
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Rinde und Holz (Stirnseite) je neuer Art: Kachel der Stirn, Rinde, Holz.</summary>
    private static readonly (int Top, (int R, int G, int B) Bark, (int R, int G, int B) Wood)[] WoodEnds =
    [
        (BlockRegistry.TileBaldCypressTop, (122, 86, 62), (204, 164, 112)),
        (BlockRegistry.TileMedCypressTop, (112, 94, 78), (196, 156, 104)),
        (BlockRegistry.TileRedwoodTop, (142, 72, 50), (184, 96, 66)),
        (BlockRegistry.TileKapokTop, (158, 156, 140), (226, 208, 170)),
        (BlockRegistry.TilePurpleheartTop, (128, 112, 100), (136, 62, 108)),
    ];

    /// <summary>Bretter ab <see cref="BlockRegistry.TilePlanks1"/> (Reihenfolge wie die Bretter ab Birke; gestapelter Bambus eigen).</summary>
    private static readonly (int R, int G, int B)[] PlankColors =
    [
        (214, 190, 150), (196, 160, 108), (206, 170, 124), (200, 140, 96), (120, 84, 56), (196, 108, 64),
        (204, 164, 112), (176, 90, 66), (226, 208, 170), (58, 46, 42), (134, 60, 106),
    ];

    private static (byte R, byte G, byte B, byte A) WoodsPixel(int tile, int x, int y, double n, double n2)
    {
        foreach (var (top, bark, wood) in WoodEnds)
            if (tile == top) return EndGrain(x, y, n, bark, wood);
        if (tile >= BlockRegistry.TilePlanks1 && tile < BlockRegistry.TilePlanks1 + PlankColors.Length)
        {
            int i = tile - BlockRegistry.TilePlanks1;
            var (r, g, b) = PlankColors[i];
            return Shade(r, g, b, n * 6 + (y % 4 == 3 ? -26 : 0) + Hashing.Unit(221, x / 5 + (y / 4) * 3, y / 4, 33 + i) * 12);
        }
        switch (tile)
        {
            // ---------------- Rinde ----------------
            case BlockRegistry.TileBaldCypressSide:
                // rotbraune, faserige Rinde in Längsstreifen
                return Shade(122, 86, 62, n * 8 + (Hashing.Unit(901, x, y / 6, 0) < 0.25 ? -20 : 0) + (x % 3 == 0 ? -10 : 0));
            case BlockRegistry.TileMedCypressSide:
                return Shade(112, 94, 78, n * 8 + (x % 2 == 0 ? -8 : 4));
            case BlockRegistry.TileRedwoodSide:
                // tiefrote, dicke Faserborke mit langen Furchen
                return Shade(142, 72, 50, n * 10 + ((x + (int)(Hashing.Unit(902, x / 2, y / 8, 0) * 2)) % 4 == 0 ? -28 : 0));
            case BlockRegistry.TileKapokSide:
                // glatte, hellgraue Rinde mit Flecken
                return Shade(158, 156, 140, n * 6 + n2 * 8);
            case BlockRegistry.TileEbonySide:
                // fast schwarze Rinde mit feinen Rissen
                return Shade(62, 58, 56, n * 8 + (Hashing.Unit(903, x / 2, y / 2, 0) < 0.2 ? -14 : 0));
            case BlockRegistry.TilePurpleheartSide:
                return Shade(128, 112, 100, n * 8 + (Hashing.Unit(904, x, y, 0) < 0.1 ? 14 : 0));
            case BlockRegistry.TileEbonyTop:
            {
                // schwarzes Kernholz in hellem Splint
                double dx = x - 7.5, dy = y - 7.5, ring = System.Math.Sqrt(dx * dx + dy * dy);
                if (ring > 6.6) return Shade(62, 58, 56, n * 8);
                if (ring > 5.2) return Shade(170, 140, 100, n * 6);
                return Shade(44, 36, 34, ((int)ring % 2 == 0 ? -6 : 0) + n * 4);
            }

            // ---------------- Laub ----------------
            case BlockRegistry.TileBaldCypressLeaves:
                // fedrige, hellgrüne Nadeln (im Herbst rostrot)
                return Shade(98, 142, 66, n * 14 + (n2 > 0.5 ? -18 : 0) + ((x + y) % 3 == 0 ? 10 : 0));
            case BlockRegistry.TileMedCypressLeaves:
                return Shade(44, 86, 46, n * 10 + (n2 > 0.6 ? -12 : 0));
            case BlockRegistry.TileRedwoodLeaves:
                return Shade(50, 96, 56, n * 14 + (n2 > 0.5 ? -16 : 0) + ((x * 2 + y) % 5 == 0 ? 10 : 0));
            case BlockRegistry.TileKapokLeaves:
                return Shade(72, 142, 52, n * 16 + (n2 > 0.55 ? -24 : 0));
            case BlockRegistry.TileEbonyLeaves:
                // dunkel und glänzend
                return Shade(42, 98, 42, n * 14 + ((x + y * 3) % 7 == 0 ? 22 : 0) + (n2 > 0.6 ? -14 : 0));
            case BlockRegistry.TilePurpleheartLeaves:
                return Shade(64, 124, 46, n * 16 + (n2 > 0.5 ? -22 : 0));
            case BlockRegistry.TileCrimsonKingLeaves:
                // karminrot wie der Ahorn gelappt
                return Shade(118, 30, 44, n * 14 + (n2 > 0.55 ? -20 : 0) + ((x / 3 + y / 3) % 2 == 0 ? 6 : 0));

            // ---------------- Bambus ----------------
            case BlockRegistry.TileGreenBambooSide:
            case BlockRegistry.TileBrownBambooSide:
            {
                // Rohr mit Knoten; das Rohr zeigt die Spalten 5–10 des Bilds
                var (r, g, b) = tile == BlockRegistry.TileGreenBambooSide ? (112, 164, 62) : (156, 124, 72);
                return Shade(r, g, b, n * 6 + (y % 8 == 0 ? -30 : y % 8 == 1 ? 10 : 0) + (x is 6 or 7 ? 14 : x is 5 or 10 ? -12 : 0));
            }
            case BlockRegistry.TileGreenBambooTop:
            case BlockRegistry.TileBrownBambooTop:
            {
                var (r, g, b) = tile == BlockRegistry.TileGreenBambooTop ? (112, 164, 62) : (156, 124, 72);
                double dx = x - 7.5, dy = y - 7.5;
                return dx * dx + dy * dy > 4 ? Shade(r, g, b, n * 6) : Shade(206, 194, 132, n * 6);
            }
            case BlockRegistry.TileGreenBambooLeaves:
            case BlockRegistry.TileBrownBambooLeaves:
            {
                // schmale, lange Blätter in Schrägstreifen
                var (r, g, b) = tile == BlockRegistry.TileGreenBambooLeaves ? (92, 152, 62) : (108, 140, 58);
                return Shade(r, g, b, n * 12 + ((x + y) % 4 == 0 ? 14 : 0) + (n2 > 0.7 ? -22 : 0));
            }
            case BlockRegistry.TileBambooStakes:
            {
                // Bündel aus fünf Stangen, schräg, in der Mitte gebunden
                int d = x - y, s = x + y;
                if (s < 5 || s > 25) return Clear;
                if (s is 15 or 16 && System.Math.Abs(d) <= 5) return Shade(150, 120, 80, n * 8);
                return d is -4 or -2 or 0 or 2 or 4 ? Shade(176, 168, 96, n * 8 + (s % 6 == 0 ? -24 : 0)) : Clear;
            }
            case BlockRegistry.TilePlanks1 + 11:
                // gestapelter Bambus: liegende Rohre mit Knoten
                return Shade(176, 168, 96, n * 6 + (y % 4 == 3 ? -30 : y % 4 == 0 ? 12 : 0) + ((x + y / 4 * 5) % 8 == 0 ? -18 : 0));
            default:
                return CropsPixel(tile, x, y, n, n2);
        }
    }

    /// <summary>Stirnseite eines Stamms: Rinde am Rand, Jahresringe im Holz.</summary>
    private static (byte R, byte G, byte B, byte A) EndGrain(int x, int y, double n, (int R, int G, int B) bark, (int R, int G, int B) wood)
    {
        double dx = x - 7.5, dy = y - 7.5, ring = System.Math.Sqrt(dx * dx + dy * dy);
        if (ring > 6.6) return Shade(bark.R, bark.G, bark.B, n * 8);
        return Shade(wood.R, wood.G, wood.B, ((int)ring % 2 == 0 ? -12 : 0) + n * 5);
    }
}
