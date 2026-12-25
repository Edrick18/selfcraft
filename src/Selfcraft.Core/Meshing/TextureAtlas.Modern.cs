using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Moderne ab <see cref="BlockRegistry.TileModern0"/>, je Gruppe 64 (<see cref="Modern.GroupTiles"/>).</summary>
public static partial class TextureAtlas
{
    private static readonly Dictionary<int, Texel[]> ModernIcons = new();

    /// <summary>Freie Kachel: ein graues Täfelchen mit ihrer Nummer als Punktmuster, damit keine zwei gleich aussehen.</summary>
    private static Texel ModernPlaceholder(int n, int x, int y)
    {
        int cell = x * 4 / TileSize + y * 4 / TileSize * 4;
        byte v = (byte)((n >> cell & 1) != 0 ? 190 : 90);
        return (v, v, (byte)(v + 20), 255);
    }

    private static Texel ModernTexel(int tile, int x, int y)
    {
        if (tile >= BlockRegistry.TileRockMoss0 && tile < BlockRegistry.TileRockMossEnd) return RockMossTexel(tile - BlockRegistry.TileRockMoss0, x, y); // Gestein: bemoost und verwittert
        int n = tile - BlockRegistry.TileModern0, k = n % Modern.GroupTiles;
        var group = (ModernGroup)(n / Modern.GroupTiles);
        var painted = group switch
        {
            ModernGroup.Glazing => GlazingTexel(k, x, y),
            ModernGroup.Chips => ChipsTexel(k, x, y),
            ModernGroup.Controls => ControlsTexel(k, x, y),
            ModernGroup.Estate => EstateTexel(k, x, y),
            ModernGroup.Cells => CellsTexel(k, x, y),
            ModernGroup.Outfit => OutfitTexel(k, x, y),
            ModernGroup.Boats => BoatsTexel(k, x, y),
            ModernGroup.Angling => AnglingTexel(k, x, y),
            ModernGroup.Fishes => FishesTexel(k, x, y),
            ModernGroup.Charring => MoreFishesTexel(k, x, y), // der Meiler selbst braucht keine
            ModernGroup.Harbor => HarborTexel(k, x, y),
            ModernGroup.Works => WorksTexel(k, x, y),
            ModernGroup.Prospect => ProspectTexel(k, x, y),
            ModernGroup.Draft => DraftTexel(k, x, y),
            ModernGroup.Larder => LarderTexel(k, x, y),
            ModernGroup.Meals => MealTexel(k, x, y),
            ModernGroup.Monsters => MonsterTexel(k, x, y),
            ModernGroup.Masonry => MasonryTexel(k, x, y),
            ModernGroup.Dyes => DyesTexel(k, x, y),
            ModernGroup.Roofing => RoofingTexel(k, x, y),
            ModernGroup.Decor => DecorTexel(k, x, y),
            ModernGroup.Furniture => FurnitureTexel(k, x, y),
            ModernGroup.Shelves => ShelvesTexel(k, x, y),
            ModernGroup.Rolling => RollingTexel(k, x, y),
            ModernGroup.Machining => MachiningTexel(k, x, y),
            ModernGroup.Steam => SteamWorksTexel(k, x, y),
            ModernGroup.Rails => RailsTexel(k, x, y),
            ModernGroup.Rocks => RocksTexel(k, x, y),
            ModernGroup.Minerals => MineralsTexel(k, x, y),
            ModernGroup.Streams => Minerals2Texel(k, x, y), // die zweite Seite der Erze
            ModernGroup.Stainless => StainlessTexel(k, x, y),
            ModernGroup.Ice => IceboxTexel(k, x, y),
            ModernGroup.Waterlife => WaterlifeTexel(k, x, y),
            ModernGroup.Earthen => EarthenTexel(k, x, y),
            ModernGroup.GunParts => GunPartsTexel(k, x, y),
            ModernGroup.Guns => BowyerTexel(k, x, y),
            ModernGroup.Hives => HivesTexel(k, x, y),
            ModernGroup.Apiary => ApiaryTexel(k, x, y),
            ModernGroup.Bags => BagsTexel(k, x, y),
            _ => null,
        };
        if (painted is { } p) return p;
        if (Modern.ShowsBodies(group)) return ModernPlaceholder(n, x, y); // ohne gemalte Symbole
        var items = Modern.IconItems(group);
        int icon = k - Modern.GroupSurfaces;
        if (icon < 0 || icon >= items.Length) return ModernPlaceholder(n, x, y);
        lock (ModernIcons)
        {
            if (!ModernIcons.TryGetValue(n, out var drawn)) ModernIcons[n] = drawn = DrawRayIcon(Models.ModernItem(items[icon]), (0.5f, 0.55f, 0.67f), 0.95f);
            return drawn[y * TileSize + x];
        }
    }
}
