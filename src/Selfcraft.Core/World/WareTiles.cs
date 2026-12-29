using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.World;

/// <summary>Kacheln der Bretterdächer, der farbigen Keramik und der Laternen (gemalt in TextureAtlas.Wares.cs). Nur hinten anfügen.</summary>
public static class WareTiles
{
    /// <summary>Kacheln gebrannten Tons, die es in jeder Farbe gibt: gebaut wird mit ihnen, <see cref="Clay"/> tauscht sie.</summary>
    private static readonly Func<int>[] Fired =
    [
        () => BlockRegistry.TileFiredClay, () => BlockRegistry.TileVesselSide, () => BlockRegistry.TileVesselTop, () => VesselForms.Tile(VesselForms.CrucibleClay),
        () => VesselForms.Tile(VesselForms.InsideFired), () => Decor.Tile(Decor.TilePot), () => Decor.Tile(Decor.TilePotPlain), () => Decor.Tile(Decor.TileBowl),
        () => Decor.Tile(Decor.TileBowlPlain), () => Meals.TileOf(Meals.TileStoneware), () => Meals.TileOf(Meals.TileGlaze), () => BlockRegistry.TileOilLamp,
    ];

    private const int FiredKinds = 12;

    public const int Roofs0 = 0, Clay0 = Roofs0 + WoodVariants.Woods, RawRed = Clay0 + FiredKinds * (Clays.Hues - 1), Pots0 = RawRed + 1, Bowls0 = Pots0 + 2 * 10,
        Paintings0 = Bowls0 + 2 * 11, Lantern0 = Paintings0 + 2 * 34, Jar0 = Lantern0 + 6, Count = Jar0 + 2;

    public static int Tile(int k) => BlockRegistry.TileWares0 + k;

    /// <summary>Bretter die Schräge hinab, zwei je Kachel, mit Nägeln und vom Wetter gezeichnet.</summary>
    public static int RoofBoards(int wood) => Tile(Roofs0 + wood);

    private static Dictionary<int, int>? _firedIndex;

    /// <summary>
    /// Die Kachel der Keramiksorte <paramref name="style"/> (<see cref="Clays.Of"/>) zu einer Kachel des bisherigen Tons; andere Kacheln bleiben. Glasuren
    /// und Muster ersetzen die Wand und den Rand ihres Gefäßes.
    /// </summary>
    public static int Clay(int tile, int style)
    {
        if (style <= 0 || tile < 0) return tile;
        if (style >= Clays.Hues)
        {
            int k = 2 * (style - Clays.Hues);
            return tile == Decor.Tile(Decor.TilePot) ? Tile(Pots0 + k) : tile == Decor.Tile(Decor.TilePotPlain) ? Tile(Pots0 + k + 1)
                : tile == Decor.Tile(Decor.TileBowl) ? Tile(Bowls0 + k) : tile == Decor.Tile(Decor.TileBowlPlain) ? Tile(Bowls0 + k + 1)
                : tile == BlockRegistry.TileVesselSide ? Tile(Paintings0 + k) : tile == BlockRegistry.TileVesselTop ? Tile(Paintings0 + k + 1) : tile;
        }
        if (tile == BlockRegistry.TileClay) return style == (int)ClayHue.Fire ? BlockRegistry.TileFireClayFace : style == (int)ClayHue.Earth ? Tile(RawRed) : tile;
        _firedIndex ??= Fired.Select((t, k) => (Tile: t(), k)).ToDictionary(x => x.Tile, x => x.k);
        return _firedIndex.TryGetValue(tile, out int at) ? Tile(Clay0 + (style - 1) * FiredKinds + at) : tile;
    }

    /// <summary>Aus welcher Kachel und für welche Farbe diese umgefärbte entsteht, sonst null.</summary>
    internal static (int Plain, ClayHue Hue)? Source(int k) =>
        k < Clay0 || k >= RawRed ? null : (Fired[(k - Clay0) % FiredKinds](), (ClayHue)((k - Clay0) / FiredKinds + 1));

    /// <summary>Dieselben Quader in dieser Keramiksorte.</summary>
    public static IReadOnlyList<ModelBox> Retile(IReadOnlyList<ModelBox> boxes, int style) => style <= 0 ? boxes :
        [.. boxes.Select(b => b with { Tile = Clay(b.Tile, style), EndTile = Clay(b.EndTile, style), TopTile = Clay(b.TopTile, style) })];
}
