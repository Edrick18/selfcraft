using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Wildnis (<see cref="BlockRegistry.TileCave0"/> bis <see cref="BlockRegistry.TileCount"/>), je Gruppe von ihrer Datei gemalt.</summary>
public static partial class TextureAtlas
{
    private static Texel? WildsTexel(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileCave0 || tile >= BlockRegistry.TileCount) return null;
        if (IsSplitWood(tile)) return SplitWood(tile - BlockRegistry.TileSplit0, x, y); // frisch gespaltenes Holz (TextureAtlas.Split.cs)
        if (tile >= BlockRegistry.TileHandSaw0 && tile < BlockRegistry.TileHandSaw0 + BlockRegistry.HandSawTiles) return null; // malt ihr Körper (IsModelIcon)
        if (tile == BlockRegistry.TileReedBasket) return StorageIcons.GetOrAdd(tile, DrawStorageIcon)[y * TileSize + x]; // Standkorb, aus seinem Modell
        if (TreeSeeds.IsTile(tile)) return TreeSproutTexel(tile - BlockRegistry.TileTreeSprout0, x, y); // Baumsamen und Setzlinge (TextureAtlas.TreeSeeds.cs)
        if (BerryTiles.IsTile(tile)) return BerryTexel(tile - BlockRegistry.TileBushes0, x, y); // Beerensträucher (TextureAtlas.Berries.cs)
        if (ShroomTiles.Is(tile)) return ShroomFarmTexel(tile - BlockRegistry.TileShroomFarm0, x, y); // Pilzzucht (TextureAtlas.ShroomFarm.cs)
        if (ShroomParts.IsTile(tile)) return ShroomTexel(tile - BlockRegistry.TileShroom0, x, y); // Pilze (TextureAtlas.Mushrooms.cs)
        if (GrassTufts.IsTile(tile)) return TuftTexel(tile - BlockRegistry.TileTuft0, x, y); // hohes Gras (TextureAtlas.Tufts.cs)
        if (Peat.IsTile(tile)) return PeatTexel(tile - BlockRegistry.TilePeat0, x, y); // Torf (TextureAtlas.Peat.cs)
        if (Wrecks.IsTile(tile)) return WreckTexel(tile - BlockRegistry.TileWreck0, x, y); // Trümmer (TextureAtlas.Wrecks.cs)
        if (Clutter.IsTile(tile)) return ClutterTexel(tile - BlockRegistry.TileClutter0, x, y); // Zierat (TextureAtlas.Clutter.cs)
        if (tile >= BlockRegistry.TileQuench0 && tile < BlockRegistry.TileQuench0 + BlockRegistry.QuenchTiles) return QuenchTexel(tile - BlockRegistry.TileQuench0, x, y); // heißes und gehärtetes Metall (TextureAtlas.Quench.cs)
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
