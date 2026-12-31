using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Wie die Lagen in gestampfter Erde liegen, in der Reihenfolge, in der ein Rechtsklick sie wechselt.</summary>
public enum EarthLayers : byte { Fine, Broad, Wavy, Gravel, Plain, FineDark, BroadDark }

/// <summary>
/// Bauen mit Erde (Wunsch des Nutzers): feste Blöcke vom ersten Tag an, in drei Stufen. Verdichtete Erde drückt man mit der Hand zusammen, gestampfte
/// Erde hat sichtbare Lagen und hält mehr aus, Kalkerde bindet mit gelöschtem Kalk fast wie Stein. Alle drei sind Baustoff und kein Boden: Darauf
/// wächst nichts, sie fallen nicht, brennen nicht und geben sich beim Abbauen selbst zurück. Für Keller zählen sie wie jede Erde
/// (<see cref="Rooms.IsCooling"/>). Treppen, Halbblöcke und Schornsteine daraus stehen in <see cref="Shapes"/>, das Erddach in <see cref="Roofs"/>.
/// </summary>
public static class Earthen
{
    /// <summary>Zahl der Muster (<see cref="EarthLayers"/>).</summary>
    public const int Layers = 7;

    /// <summary>So viele Muster liegen in den Kacheln der Gruppe; die übrigen (ohne Lagen, dunkle Lagen) bringt das Paket Handcraft mit.</summary>
    private const int OwnLayers = 4;

    public const ushort Packed = BlockIds.EarthFrom, PackedLight = BlockIds.EarthFrom + 1, LimeEarth = BlockIds.EarthFrom + 2;

    /// <summary>Gestampfte Erde: je Sorte sieben Muster hintereinander, der Gegenstand ist das erste.</summary>
    public const ushort Rammed0 = BlockIds.EarthFrom + 8, RammedLight0 = BlockIds.EarthFrom + 16;

    /// <summary>Sekunden zum Abbauen von Hand je Stufe (vorläufig, von Claude); lose Erde 0,6, Stampflehm 1,4, Bruchstein 2.</summary>
    public const float PackedHardness = 1.2f, RammedHardness = 2.0f, LimeHardness = 3.2f;

    // Kacheln der Gruppe: die Oberflächen, dahinter je zwei Abwandlungen (Variant), dann Erddach und Stampfer
    public const int TilePacked = 0, TilePackedLight = 1, TileLime = 2, TileTop = 3, TileTopLight = 4, TileLimeTop = 5, TileRammed = 6, TileRammedLight = 10,
        TileVaried = 14, TileMore = 14, TileSod = 42, TileSodEdge = 43, TileStalks = 44, TileUnder = 45, TileStick = 46, TileStickEnd = 47,
        TileMaul = 48, TileMaulEnd = 49, TileHandle = 50, TileRammer = 51, TileTufts = 52;

    public static int Tile(int k) => Modern.Tile(ModernGroup.Earthen, k);

    private static int Local(int tile) => tile - Tile(0);

    /// <summary>Kachel der Abwandlung 1 oder 2; null: keine Erde zum Bauen.</summary>
    public static int? Variant(int tile, int variant) => Local(tile) is >= 0 and < TileVaried and var k ? Tile(TileMore + k * 2 + variant - 1)
        : FromHandcraft(tile) && (tile - MoreSide(0, OwnLayers)) % 3 == 0 ? tile + variant : null;

    private static bool FromHandcraft(int tile) => tile >= MoreSide(0, OwnLayers) && tile < MoreSide(0, OwnLayers) + 18;

    /// <summary>Wandkachel eines Musters ab <see cref="EarthLayers.Plain"/>, dunkel (0) oder hell (1); je drei Abwandlungen.</summary>
    private static int MoreSide(int light, int n) => Content.HandcraftPack.Tile(Content.HandcraftPack.TileEarth + (light * (Layers - OwnLayers) + n - OwnLayers) * 3);

    /// <summary>Diese Kacheln sind schon in ihren Endfarben gemalt, auch die Abwandlungen.</summary>
    public static bool KeepsColor(int tile) => Local(tile) is >= 0 and < Modern.GroupTiles || FromHandcraft(tile);

    /// <summary>
    /// Wie der Flächenbau die Kachel wenden darf (TextureAtlas.Orientation): Wände liegen waagerecht und werden nur gespiegelt, damit die Lagen von Block zu Block
    /// durchlaufen; von oben ist jede Richtung recht.
    /// </summary>
    public static int? Turns(int tile) => Local(tile) switch
    {
        _ when FromHandcraft(tile) => 1,
        < 0 or >= Modern.GroupTiles => null,
        TilePacked or TilePackedLight or TileLime or TileTop or TileTopLight or TileLimeTop => 2,
        >= TileRammed and < TileVaried => 1,
        _ => 0,
    };

    public static readonly ModernKind[] Kinds =
    [
        Kind(Packed, "packed_earth", "Verdichtete Erde", PackedHardness, TilePacked, TilePacked),
        Kind(PackedLight, "packed_earth_light", "Helle verdichtete Erde", PackedHardness, TilePackedLight, TilePackedLight),
        Kind(LimeEarth, "lime_earth", "Kalkerde", LimeHardness, TileLime, TileLimeTop),
        Kind(Rammed0, "rammed_earth", "Gestampfte Erde", RammedHardness, TileRammed, TileTop, Layers),
        Kind(RammedLight0, "rammed_earth_light", "Helle gestampfte Erde", RammedHardness, TileRammedLight, TileTopLight, Layers),
    ];

    /// <summary>Ein voller Block. Nicht „bedienbar“, damit man ohne Umschalt weiterbauen kann; siehe <see cref="Reacts"/>.</summary>
    private static ModernKind Kind(ushort first, string key, string name, float hardness, int side, int top, int states = 1) => new(first, key, name)
    {
        Extra = states, Render = RenderKind.Opaque, Interactable = false, Hardness = hardness, Material = BlockMaterial.Soil, Tile = side,
        Tune = (def, n) => def with { TileSide = n < OwnLayers ? Tile(side + n) : MoreSide(side == TileRammedLight ? 1 : 0, n), TileTop = Tile(top), TileBottom = Tile(top) },
    };

    public static bool Is(ushort id) => Modern.GroupOf(id) == ModernGroup.Earthen && Modern.Is(id);

    public static bool IsRammed(ushort id) => id is >= Rammed0 and < Rammed0 + Layers or >= RammedLight0 and < RammedLight0 + Layers;

    public static EarthLayers LayersOf(ushort rammed) => (EarthLayers)((rammed - Rammed0) % 8);

    public static ushort With(ushort rammed, EarthLayers layers) => (ushort)(rammed - (int)LayersOf(rammed) + (int)layers);

    public static ushort Next(ushort rammed) => With(rammed, (EarthLayers)(((int)LayersOf(rammed) + 1) % Layers));

    // ---------------- Holzstampfer ----------------

    /// <summary>So viele Schläge macht der Stampfer für eine Stufe, so weit liegen sie auseinander (Sekunden), und so viele hält er (vorläufig).</summary>
    public const int BlowsPerStep = 3, RammerBlows = 360;
    public const double BlowPause = 0.6;

    /// <summary>
    /// Was der Stampfer aus dem Block macht: aus gewachsener Erde und Grasboden verdichtete, aus verdichteter gestampfte Erde, ebenso bei Treppen, Halbblöcken und
    /// Schornsteinen. Null: Hier hilft er nicht. Acker und Pflanzerde lässt er in Ruhe.
    /// </summary>
    public static ushort? Rammed(ushort id)
    {
        if (Soil.CanTill(id)) return id == BlockIds.PlantingSoil ? null : Packed;
        if (id == Packed) return Rammed0;
        if (id == PackedLight) return RammedLight0;
        if (!Shapes.Is(id) || Shapes.MaterialOf(id) is not (Packed or PackedLight) || Rammed(Shapes.MaterialOf(id)) is not { } better) return null;
        return Shapes.Of(id, better);
    }

    /// <summary>Wie <see cref="Rammed(ushort)"/>; gestampfte Erde nimmt das Muster einer Wand an, an die sie grenzt, zuerst neben, dann unter und über sich.</summary>
    public static ushort? Rammed(IBlockAccess world, BlockPos pos)
    {
        if (Rammed(world.GetBlock(pos.X, pos.Y, pos.Z)) is not { } next) return null;
        if (next == Packed && Rooted(world.GetBlock(pos.X, pos.Y + 1, pos.Z))) return null; // Setzling, Feldfrucht oder Busch wächst darauf
        if (!IsRammed(next)) return next;
        foreach (var (dx, dy, dz) in Beside)
            if (world.GetBlock(pos.X + dx, pos.Y + dy, pos.Z + dz) is var near && IsRammed(near)) return With(next, LayersOf(near));
        return next;
    }

    /// <summary>Etwas Angepflanztes, dem man den Boden nicht unter den Wurzeln feststampft; hohes Gras zählt nicht, das wird mit eingestampft.</summary>
    private static bool Rooted(ushort above) => BlockRegistry.Get(above) is { Material: BlockMaterial.Plant, Replaceable: false, Render: RenderKind.Plant };

    private static readonly (int X, int Y, int Z)[] Beside = [(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, -1, 0), (0, 1, 0)];

    public static bool IsRammer(ushort item) => item == ItemIds.WoodRammer;

    /// <summary>Tut ein Rechtsklick mit diesem Gegenstand (0: leere Hand) hier etwas? Der Stampfer verdichtet, die leere Hand wechselt das Muster gestampfter Erde.</summary>
    public static bool Reacts(ushort id, ushort held) => IsRammer(held) ? Rammed(id) is not null : held == 0 && IsRammed(id);
}
