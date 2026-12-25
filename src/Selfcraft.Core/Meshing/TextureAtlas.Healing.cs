using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Heilmittel: 40 hinter den alten Truhen (<see cref="BlockRegistry.TileHeal0"/>), je Teil ein Abschnitt, den dessen Datei malt
/// (Kräuter <c>TextureAtlas.HealingHerbs.cs</c>, Verbände <c>…HealingBandages.cs</c>, Tinkturen <c>…HealingTinctures.cs</c>). Jede Kachel
/// ist ein Gegenstandssymbol; <c>null</c> heißt „nicht hier gemalt“.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? HealingTexel(int tile, int x, int y)
    {
        if (WildsTexel(tile, x, y) is { } wild) return wild; // Wildnis (TextureAtlas.Wilds.cs), ganz hinten
        if (FormTexel(tile, x, y) is { } form) return form; // Oberflächen für die Körper der übrigen Gegenstände (TextureAtlas.Forms.cs)
        if (HealingPartTexel(tile, x, y) is { } part) return part; // Oberflächen für die Körper der Heilmittel (TextureAtlas.HealingParts.cs)
        if (tile < BlockRegistry.TileHeal0 || tile >= BlockRegistry.TileHeal0 + BlockRegistry.HealTiles) return null;
        int k = tile - BlockRegistry.TileHeal0;
        Texel? painted;
        if (k < BlockRegistry.HealHerbTiles) painted = HerbTexel(k, x, y);
        else if (k - BlockRegistry.HealHerbTiles < BlockRegistry.HealBandageTiles) painted = BandageTexel(k - BlockRegistry.HealHerbTiles, x, y);
        else painted = TinctureTexel(k - BlockRegistry.HealHerbTiles - BlockRegistry.HealBandageTiles, x, y);
        return painted ?? HealingPlaceholder(k, x, y);
    }

    /// <summary>Was eine noch nicht gemalte Kachel zeigt: ein schlichtes, je Kachel anderes Täfelchen (damit nichts fehlt oder abstürzt).</summary>
    private static Texel HealingPlaceholder(int k, int x, int y)
    {
        bool inside = x >= 6 && x < TileSize - 6 && y >= 6 && y < TileSize - 6;
        if (!inside) return (0, 0, 0, 0);
        bool edge = x < 8 || x >= TileSize - 8 || y < 8 || y >= TileSize - 8;
        byte r = (byte)(90 + k * 37 % 120), g = (byte)(120 + k * 53 % 100), b = (byte)(80 + k * 71 % 120);
        return edge ? ((byte)(r / 2), (byte)(g / 2), (byte)(b / 2), (byte)255) : (r, g, b, (byte)255);
    }

    /// <summary>
    /// Für das 16er-Raster (die Form des gehaltenen Gegenstands): je vier Bildpunkte der feinen Zeichnung zu einem. Er ist da, wenn mindestens
    /// zwei davon da sind, und hat den Mittelwert der vorhandenen. So bleibt ein Umriss von einem Punkt Breite als dunkler Rand erhalten
    /// (jeder zweite Punkt hätte ihn je nach Lage verschluckt oder zerrissen).
    /// </summary>
    private static Texel? HealingCoarse(int tile, int x, int y)
    {
        if (HealingTexel(tile, x * 2, y * 2) is not { } first) return null;
        int r = 0, g = 0, b = 0, n = 0;
        for (int i = 0; i < 4; i++)
        {
            var t = i == 0 ? first : HealingTexel(tile, x * 2 + i % 2, y * 2 + i / 2)!.Value;
            if (t.A < 128) continue;
            r += t.R; g += t.G; b += t.B; n++;
        }
        return n >= 2 ? ((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)255) : Clear;
    }
}
