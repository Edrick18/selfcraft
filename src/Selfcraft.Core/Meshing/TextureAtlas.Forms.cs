using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln für die Körper der übrigen Gegenstände (<c>Models.Forms*.cs</c>): hinter denen der Heilmittel (<see cref="BlockRegistry.TileHealPart0"/>) liegen
/// fünf Bereiche, je einer für eine Gruppe (Nahrung, Gefäße, Stoffe, Rüstung, Pflanzen), den die Datei der Gruppe malt
/// (<c>TextureAtlas.FormsFood.cs</c> und so weiter). Es sind keine Gegenstandssymbole, sondern Oberflächen für kleine Quader: schlichte Stoffe sehen überall
/// gleich aus, Bilder für große Flächen sind für einen bestimmten Quader gemalt (siehe <see cref="HealingParts"/> als Muster). Eine Kachel im Bereich, die
/// keiner malt, zeigt das schlichte, je Kachel andere Täfelchen der Heilmittel (<c>HealingPlaceholder</c>); die Tests der Gruppen prüfen, dass jede benutzte Kachel von ihrer Gruppe gemalt ist.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? FormTexel(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileForm0 || tile >= BlockRegistry.TileForm0 + BlockRegistry.FormTiles) return null;
        return FoodFormTexel(tile, x, y) ?? VesselFormTexel(tile, x, y) ?? MaterialFormTexel(tile, x, y) ?? ArmorFormTexel(tile, x, y)
            ?? PlantFormTexel(tile, x, y) ?? HealingPlaceholder(tile - BlockRegistry.TileForm0 + BlockRegistry.HealTiles, x, y);
    }
}
