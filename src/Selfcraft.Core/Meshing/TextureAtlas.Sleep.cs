using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Schlaf, Teil 1: Pelz, Steppstoff und die Symbole der drei Schlafsäcke.</summary>
public static partial class TextureAtlas
{
    private static (byte R, byte G, byte B, byte A) BedPixel(int tile, int x, int y, double n, double n2)
    {
        switch (tile)
        {
            case BlockRegistry.TileFurPelt: // braunes Fell mit hellen und dunklen Haaren
            {
                double hair = Hashing.Unit(447, x, y / 2, 1);
                if (hair < 0.16) return Shade(176, 134, 88, n * 8);
                if (hair > 0.86) return Shade(78, 52, 30, n * 8);
                return Shade(134, 94, 56, n * 10 + n2 * 10 + (y % 3 == 0 ? 8 : 0));
            }
            case BlockRegistry.TileStrawMat: // lose Strohhalme: helle Zeilen aus kurzen Halmen, je Zeile versetzt, unten ein Schattenstrich, ein paar goldene und braune Halme
            {
                int len = 3 + (int)(Hashing.Unit(461, y, 0, 2) * 4);     // Halmlänge je Zeile, 3 bis 6
                int shift = (int)(Hashing.Unit(461, y, 1, 3) * 7);
                int seg = (x + shift) / len;
                double t = Hashing.Unit(462, seg, y, 4);
                if (y % 4 == 3) return Shade(214, 170, 82, n * 6);       // Schatten unter jeder Zeile
                if ((x + shift) % len == len - 1 && t > 0.45) return Shade(220, 176, 86, n * 6); // Fuge zwischen zwei Halmen
                if (t < 0.28) return Shade(255, 238, 160, n * 5);        // heller, frischer Halm
                if (t > 0.9) return Shade(222, 172, 80, n * 6);          // brauner Halm
                return Shade(248, 214, 114, n * 7 + (y % 4 == 0 ? 10 : 0));
            }
            case BlockRegistry.TileQuilt: // gesteppter Stoff: helle Kissen, dunklere Nähte im Raster
                if (x % 5 == 0 || y % 5 == 0) return Shade(112, 120, 140, n * 6);
                return Shade(222, 224, 232, n * 8 + ((x % 5) is 1 or 2 && (y % 5) is 1 or 2 ? 14 : -8));
            case BlockRegistry.TileStrawBedItem:
            case BlockRegistry.TileFeatherBedItem: // Symbole der Betten: Seitenansicht, Pfosten, Rahmen, Matratze und Kissen
            {
                bool feather = tile == BlockRegistry.TileFeatherBedItem;
                if (y is >= 12 and <= 14 && x is 2 or 3 or 12 or 13) return Shade(150, 112, 66, n * 8);       // Pfosten
                if (y is 11 && x is >= 1 and <= 14) return Shade(160, 122, 74, n * 8 + (x % 5 == 0 ? -16 : 0)); // Rahmen
                if (feather && x is >= 1 and <= 3 && y is >= 3 and <= 10) return Shade(150, 112, 66, n * 8);     // hohes Kopfbrett
                if (y is >= 6 and <= 10 && x is >= 4 and <= 14 && feather) // Federmatratze mit Decke
                    return x >= 8 && y <= 8 ? Shade(134, 94, 56, n * 8) : Shade(222, 224, 232, n * 8 + (x % 4 == 0 || y % 4 == 0 ? -22 : 0));
                if (y is >= 8 and <= 10 && x is >= 2 and <= 14 && !feather) return Shade(238, 200, 104, n * 12 + (y == 8 ? 18 : y == 10 ? -26 : 0) + ((x * 3 + y) % 5 == 0 ? -20 : 0));
                if (y is 6 or 7 && x is >= 4 and <= 8) return feather ? Shade(236, 238, 244, n * 6) : Shade(250, 222, 134, n * 8); // Kissen
                if (!feather && y == 7 && x is >= 3 and <= 7) return Shade(250, 222, 134, n * 8);
                return Clear;
            }
            default: // Symbole: ein Schlafsack, der zur Rolle gewickelt ist, mit Band
            {
                var (r, g, b) = tile switch
                {
                    BlockRegistry.TileStrawBagItem => (238, 200, 104),
                    BlockRegistry.TileFurBagItem => (134, 94, 56),
                    _ => (222, 224, 232),
                };
                double cx = 4.2, cy = 9.5; // die runde Stirn der Rolle links
                double dx = (x + 0.5 - cx) / 3.6, dy = (y + 0.5 - cy) / 5;
                bool cap = dx * dx + dy * dy <= 1;
                bool tube = x >= 4 && x <= 13 && y >= 5 && y <= 14;
                if (!cap && !tube) return Clear;
                if (cap && tile != BlockRegistry.TileDownBagItem) return Shade(r * 3 / 4, g * 3 / 4, b * 3 / 4, n * 8); // Stirnseite dunkler
                if (x is 7 or 11 && y is >= 5 and <= 14) return Shade(60, 42, 26, n * 6); // Riemen
                return Shade(r, g, b, n * 8 + (y <= 6 ? 18 : y >= 13 ? -34 : 0) + (tile == BlockRegistry.TileQuilt ? 0 : (x + y) % 4 == 0 ? -10 : 0));
            }
        }
    }
}
