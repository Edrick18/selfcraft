using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Wildnis (<see cref="BlockRegistry.TileCave0"/> bis <see cref="BlockRegistry.TileCount"/>), je Gruppe von ihrer Datei gemalt.</summary>
public static partial class TextureAtlas
{
    private static Texel? WildsTexel(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileCave0 || tile >= BlockRegistry.TileCount) return null;
        if (tile >= BlockRegistry.TileQuench0) return QuenchTexel(tile - BlockRegistry.TileQuench0, x, y); // heißes und gehärtetes Metall (TextureAtlas.Quench.cs)
        if (tile >= BlockRegistry.TileModern0) return ModernTexel(tile, x, y); // Moderne (TextureAtlas.Modern.cs)
        if (tile >= BlockRegistry.TileGate0) return GateTexel(tile, x, y) ?? HealingPlaceholder(tile - BlockRegistry.TileGate0, x, y); // Falltüren und Tore
        if (tile >= BlockRegistry.TileElectric0) return ElectricTexel(tile - BlockRegistry.TileElectric0, x, y) ?? HealingPlaceholder(tile - BlockRegistry.TileElectric0, x, y);
        var painted = tile < BlockRegistry.TileClimate0 ? CaveTexel(tile - BlockRegistry.TileCave0, x, y)
            : tile < BlockRegistry.TileShore0 ? ClimateTexel(tile - BlockRegistry.TileClimate0, x, y)
            : tile < BlockRegistry.TileDetail0 ? ShoreTexel(tile - BlockRegistry.TileShore0, x, y)
            : DetailTexel(tile - BlockRegistry.TileDetail0, x, y);
        return painted ?? HealingPlaceholder(tile - BlockRegistry.TileCave0, x, y);
    }
}
