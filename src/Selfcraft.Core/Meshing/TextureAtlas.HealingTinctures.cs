using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Symbole der Heilmittel: Tinkturen und Tränke. Kachel 0 und 1 sind die Becher (der gebrannte Tonbecher der Getränke, in dem die
/// Flüssigkeit steht: Kräutertinktur dunkel olivbraun mit zwei Kräuterflocken, der Heiltrank rötlich golden mit zwei Goldtupfern),
/// 2 bis 4 die Tropfen für die Flüssigkeit im Fass, 5 bis 7 die Holzeimer damit und 8 bis 10 die Oberfläche der Flüssigkeit am Becher
/// am Boden. Je drei: Kräutertinktur, Honigtinktur (die Zwischenstufe, bernsteinfarben und dickflüssig), Heiltrank. 11 bis 14 sind frei.
/// Alle sehen aus wie ihre Geschwister, die Getränke (Becher mit Met, Eimer mit Wodka, Tropfen Honig): gezeichnet im 16er-Raster und
/// verdoppelt, mit den Formen aus <c>TextureAtlas.HealingVessels.cs</c>.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Bildpunkt (x, y) von 0 bis <c>TileSize</c> der Kachel <paramref name="k"/> (0 bis 14) dieses Teils; <c>null</c>, wenn nichts gemalt ist.</summary>
    private static Texel? TinctureTexel(int k, int x, int y)
    {
        if (k is < 0 or > 10) return null;
        int tile = BlockRegistry.TileHeal0 + BlockRegistry.HealHerbTiles + BlockRegistry.HealBandageTiles + k;
        // Flüssigkeit je Kachel: Becher Tinktur und Trank, dann je dreimal Tinktur, Honigtinktur, Trank
        int brew = k switch { 0 => LiquidTincture, 1 => LiquidDraught, _ => (k - 2) % 3 };
        return k switch
        {
            0 or 1 => HealDoubled(tile, x, y, (gx, gy, n, _) => HealCup(gx, gy, n, brew)),
            <= 4 => HealDoubled(tile, x, y, (gx, gy, n, _) => HealDrop(gx, gy, n, brew)),
            <= 7 => HealDoubled(tile, x, y, (gx, gy, n, _) => HealBucket(gx, gy, n, brew)),
            _ => HealDoubled(tile, x, y, (gx, gy, n, n2) => HealTop(gx, gy, n, n2, brew)),
        };
    }
}
