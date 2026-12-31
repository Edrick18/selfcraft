using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Kacheln des Pakets Epochs: erst die Stoffe (gemalt in <c>TextureAtlas.Epochs.cs</c>), dahinter die Symbole, gezeichnet aus den Körpern der Dinge.</summary>
public static class EpochTiles
{
    // Gummi und Förderband
    public const int Rubber = 0, RawRubber = 1, RubberMix = 2, Belt = 3, BeltX = 4, BeltEdge = 5, BeltCleat = 6, BeltHub = 7, BeltInner = 8, BeltWrap = 9, BeltSlope = 10, BeltSlopeX = 11;

    // Pulver, Scheiben, Tiegel, Bleche
    public const int Grit = 12, DiamondDust = 13, Flux = 14, Abrasive = 15, DiamondRim = 16, Disc = 17, Graphite = 18, RawGraphite = 19, Manganese = 20, Melt = 21, Ceramic = 22,
        RawCeramic = 23, WelderGlass = 24, Aramid = 25, Membrane = 26, Battery = 27, Contact = 28;

    // Elektrowerkzeuge
    public const int Shell = 29, Grip = 30, Chrome = 31, Accent = 32, Led = 33, Vent = 34;

    // Induktionsherd
    public const int Hob = 35, HobOn = 36, Panel = 37, PanelOn = 38, Brushed = 39, OvenGlass = 40;

    // Rüstungen
    public const int FieldPaint = 41, FieldCloth = 42, Webbing = 43, Split = 44, SplitEdge = 45, Mask = 46, Polymer = 47, Cordura = 48, CorduraDark = 49, Velcro = 50, Rivet = 51, ClearVisor = 52;

    /// <summary>Die Stoffe der modernen Kleidung: <see cref="Fab.Denim"/> und alle dahinter.</summary>
    public const int Fabric = 53, FabricEnd = Fabric + (int)Fab.GlassSmoke - (int)Fab.Jade;

    /// <summary>So viele Stoffe; dahinter liegen die Symbole.</summary>
    public const int Surfaces = FabricEnd;

    /// <summary>Dinge, deren Symbol ihr Körper ist. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Icons =
    [
        .. Range(EpochIds.RawRubber, EpochIds.Materials), EpochIds.RubberRoller, EpochIds.RubberBelt, EpochIds.Induction, .. Range(EpochIds.Spade, EpochIds.Tools),
        .. Range(EpochIds.Armor, EpochIds.ArmorCount),
    ];

    public static readonly int Count = Surfaces + Icons.Length;

    public static int Tile(int k) => BlockRegistry.TileEpoch0 + k;

    /// <summary>Kachel des Symbols.</summary>
    public static int Icon(ushort item) => Tile(Surfaces + Array.IndexOf(Icons, item));

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileEpoch0 && tile < BlockRegistry.TileEpoch0 + Count;

    private static IEnumerable<ushort> Range(ushort first, int count) => Enumerable.Range(first, count).Select(i => (ushort)i);
}
