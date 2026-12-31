using Selfcraft.Core.World;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die drei Blasebälge (<see cref="Metalwork"/>). Alle im lokalen Rahmen: Pixel ab Blockmitte, +Z zeigt zum Feuer; der Deckel klappt an der Düse, bei Wellenwinkel 0 liegt er
/// auf. Der einfache ist ein Fellsack zwischen verschnürten Stangen, der kleine ein Lederbalg auf einem Tisch mit Trethebel, der große liegt breit am Boden unter einem
/// Wellbaum, dessen Nocken den Deckel niederdrücken.
/// </summary>
public static partial class Models
{
    // ---------------- einfach ----------------

    private static ModelBox[] CrudeBellowsBody()
    {
        int log = BlockRegistry.TileLogSide, end = BlockRegistry.TileLogTop, fur = F.Tile(F.PadFur), cord = BlockRegistry.TileToolCord;
        return
        [
            new(-6, -8, -7.4f, -4.5f, -6.6f, 3.8f, log, end), // zwei Stangen am Boden, zwei Querstöcke
            new(4.5f, -8, -7.4f, 6, -6.6f, 3.8f, log, end),
            new(-6.7f, -7.3f, -5.9f, 6.7f, -6.1f, -4.8f, log, end),
            new(-6.7f, -7.3f, 0.2f, 6.7f, -6.1f, 1.3f, log, end),
            new(-6.3f, -8, -6.2f, -4.2f, -5.8f, -4.5f, cord),
            new(4.2f, -8, -6.2f, 6.3f, -5.8f, -4.5f, cord),
            new(-6.3f, -8, -0.1f, -4.2f, -5.8f, 1.6f, cord),
            new(4.2f, -8, -0.1f, 6.3f, -5.8f, 1.6f, cord),
            new(-5.2f, -6.9f, -6.6f, 5.2f, -4.6f, -1, fur),
            new(-4.1f, -6.9f, -1, 4.1f, -4.6f, 2, fur),
            new(-2.7f, -7, 2, 2.7f, -4.6f, 4.2f, fur),
            new(-1.9f, -7.4f, 4, 1.9f, -4.4f, 5.2f, cord), // Bindung um das Rohr
            new(-1.2f, -7.1f, 5, 1.2f, -5.1f, 8, log, end), // ausgehöhltes Holz als Düse
        ];
    }

    private static DrivenPart CrudeBellowsLid()
    {
        int log = BlockRegistry.TileLogSide, end = BlockRegistry.TileLogTop, fur = F.Tile(F.PadFur), trim = F.Tile(F.FurTrim), cord = BlockRegistry.TileToolCord;
        return new DrivenPart(
        [
            new(-5.6f, -6.6f, -6.9f, 5.6f, -3.6f, -1.2f, fur),
            new(-4.5f, -6.6f, -1.2f, 4.5f, -3.7f, 1.9f, fur),
            new(-3, -6.6f, 1.9f, 3, -3.8f, 3.7f, fur),
            new(-5.3f, -6.2f, -7.4f, 5.3f, -4.1f, -6.9f, trim), // der Saum des Fells
            new(-5.9f, -3.9f, -7.6f, -4.6f, -2.6f, 3.4f, log, end),
            new(4.6f, -3.9f, -7.6f, 5.9f, -2.6f, 3.4f, log, end),
            new(-6.6f, -2.9f, -5.9f, 6.6f, -1.8f, -4.8f, log, end), // der Querstock ist zugleich der Griff
            new(-6, -2.9f, 0.3f, 6, -1.8f, 1.4f, log, end),
            new(-6.2f, -4.1f, -6.2f, -4.3f, -1.5f, -4.5f, cord),
            new(4.3f, -4.1f, -6.2f, 6.2f, -1.5f, -4.5f, cord),
            new(-6.1f, -4.1f, 0, -4.4f, -1.5f, 1.7f, cord),
            new(4.4f, -4.1f, 0, 6.1f, -1.5f, 1.7f, cord),
        ], 4, DriveKind.Breathe, (1, 0, 0), (0, -3.6f, 4.4f), Amount: 13, Ratio: 1);
    }

    // ---------------- klein ----------------

    private static ModelBox[] SmallBellowsBody()
    {
        int wood = BlockRegistry.TileRotorTimber, leather = BlockRegistry.TileSteamLeather, cast = BlockRegistry.TileSteamCast, end = BlockRegistry.TileLogTop;
        var list = new List<ModelBox>();
        foreach (float x in new[] { -5.6f, 4 }) // vier Beine mit Streben
        {
            list.Add(new(x, -8, -5.8f, x + 1.6f, -2.6f, -4.2f, wood, end));
            list.Add(new(x, -8, 1.8f, x + 1.6f, -2.6f, 3.4f, wood, end));
            list.Add(new(x + 0.3f, -6.6f, -4.2f, x + 1.3f, -5.5f, 1.8f, wood));
        }
        list.Add(new(-4, -6.4f, -5.5f, 4, -5.3f, -4.5f, wood));
        list.Add(new(-5.8f, -2.6f, -6, 5.8f, -1.5f, 0, wood, TopTile: wood)); // Bodenbrett, nach vorn schmaler
        list.Add(new(-4.6f, -2.6f, 0, 4.6f, -1.5f, 2.6f, wood, TopTile: wood));
        list.Add(new(-2.8f, -2.6f, 2.6f, 2.8f, -1.5f, 4.2f, wood, TopTile: wood));
        list.Add(new(-5.2f, -1.5f, -5.4f, 5.2f, 0.4f, 0, leather));
        list.Add(new(-4, -1.5f, 0, 4, 0.4f, 2.6f, leather));
        list.Add(new(-2.6f, -2.9f, 4, 2.6f, 1.2f, 5, cast)); // Kopfstück, davor das Knie hinab zur Esse
        list.Add(new(-1.5f, -7.6f, 4.8f, 1.5f, -0.6f, 6.6f, cast));
        list.Add(new(-1.9f, -4.4f, 4.6f, 1.9f, -3.4f, 6.9f, BlockRegistry.TileAnvilSide));
        list.Add(new(-1.1f, -7.3f, 6.4f, 1.1f, -5.1f, 8, BlockRegistry.TileAnvilSide, EndTile: cast));
        return [.. list];
    }

    private static readonly DrivenPart SmallBellowsLid = new(
        [
            new(-5.6f, -1.3f, -5.8f, 5.6f, 0.5f, 0.1f, BlockRegistry.TileSteamLeather), // zwei Falten übereinander
            new(-4.4f, -1.3f, 0.1f, 4.4f, 0.5f, 2.8f, BlockRegistry.TileSteamLeather),
            new(-5.1f, 0.5f, -5.3f, 5.1f, 1.5f, 0, BlockRegistry.TileSteamLeather),
            new(-3.9f, 0.5f, 0, 3.9f, 1.5f, 2.6f, BlockRegistry.TileSteamLeather),
            new(-5.8f, 1.5f, -6, 5.8f, 2.5f, 0, BlockRegistry.TileRotorTimber, TopTile: BlockRegistry.TileRotorTimber),
            new(-4.6f, 1.5f, 0, 4.6f, 2.5f, 2.6f, BlockRegistry.TileRotorTimber, TopTile: BlockRegistry.TileRotorTimber),
            new(-2.8f, 1.5f, 2.6f, 2.8f, 2.5f, 4.2f, BlockRegistry.TileRotorTimber, TopTile: BlockRegistry.TileRotorTimber),
            new(-6, 1.3f, -4.8f, 6, 2.9f, -4, BlockRegistry.TileSteamCast), // Beschläge mit Nägeln
            new(-6, 1.3f, -1.6f, 6, 2.9f, -0.8f, BlockRegistry.TileSteamCast),
            new(-4.4f, 2.9f, -4.7f, -3.6f, 3.3f, -4.1f, BlockRegistry.TileAnvilSide),
            new(3.6f, 2.9f, -4.7f, 4.4f, 3.3f, -4.1f, BlockRegistry.TileAnvilSide),
            new(-0.8f, 2.5f, -6.8f, 0.8f, 3.7f, 1.6f, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop), // Trethebel mit Querholz
            new(-2.8f, 2.6f, -7.6f, 2.8f, 3.6f, -6.6f, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop),
        ], 4, DriveKind.Breathe, (1, 0, 0), (0, 0.2f, 4.4f), Amount: 15, Ratio: 1);

    // ---------------- groß ----------------

    private static ModelBox[] LargeBellowsBody()
    {
        int wood = BlockRegistry.TileRotorTimber, leather = BlockRegistry.TileSteamLeather, cast = BlockRegistry.TileSteamCast, log = BlockRegistry.TileLogSide, end = BlockRegistry.TileLogTop;
        return
        [
            new(-6.4f, -8, -6.2f, 6.4f, -7, 1, wood, TopTile: wood),
            new(-5.2f, -8, 1, 5.2f, -7, 3.6f, wood, TopTile: wood),
            new(-3.4f, -8, 3.6f, 3.4f, -7, 5, wood, TopTile: wood),
            new(-5.9f, -7, -5.8f, 5.9f, -5.2f, 1, leather),
            new(-4.7f, -7, 1, 4.7f, -5.2f, 3.6f, leather),
            new(-3, -8, 4.8f, 3, -3.4f, 5.9f, cast),
            new(-1.9f, -7.8f, 5.9f, 1.9f, -4.6f, 6.8f, cast),
            new(-1.1f, -7.3f, 6.6f, 1.1f, -5.1f, 8, BlockRegistry.TileAnvilSide, EndTile: cast),
            new(-8, -8, -1.8f, -6.5f, 2.6f, 1.8f, log, end), // Lagerböcke der Welle
            new(6.5f, -8, -1.8f, 8, 2.6f, 1.8f, log, end),
            new(-7.9f, 2.6f, -2.1f, -6.6f, 3.3f, 2.1f, cast),
            new(6.6f, 2.6f, -2.1f, 7.9f, 3.3f, 2.1f, cast),
            new(-7.6f, -8, -8, -6, 4, -6.5f, log, end), // hinten der Galgen, durch den das Zugseil läuft
            new(6, -8, -8, 7.6f, 4, -6.5f, log, end),
            new(-7.9f, 4, -7.9f, -0.9f, 5.8f, -6.4f, log, end),
            new(0.9f, 4, -7.9f, 7.9f, 5.8f, -6.4f, log, end),
            new(-0.95f, 4.2f, -8, 0.95f, 5.6f, -7.5f, cast),
            new(-0.95f, 4.2f, -6.8f, 0.95f, 5.6f, -6.3f, cast),
        ];
    }

    private static readonly DrivenPart LargeBellowsLid = new(
        [
            new(-6.2f, -6.7f, -6.1f, 6.2f, -4.8f, 1, BlockRegistry.TileSteamLeather),
            new(-5, -6.7f, 1, 5, -4.8f, 3.7f, BlockRegistry.TileSteamLeather),
            new(-5.7f, -4.8f, -5.7f, 5.7f, -4.3f, 1, BlockRegistry.TileSteamLeather),
            new(-6.4f, -4.3f, -6.3f, 6.4f, -3.5f, 1, BlockRegistry.TileRotorTimber, TopTile: BlockRegistry.TileRotorTimber),
            new(-5.2f, -4.3f, 1, 5.2f, -3.5f, 3.6f, BlockRegistry.TileRotorTimber, TopTile: BlockRegistry.TileRotorTimber),
            new(-3.4f, -4.3f, 3.6f, 3.4f, -3.5f, 4.7f, BlockRegistry.TileRotorTimber, TopTile: BlockRegistry.TileRotorTimber),
            new(-6.3f, -4.5f, -4.9f, 6.3f, -3.3f, -4, BlockRegistry.TileSteamCast),
            new(-4.4f, -3.5f, -1.6f, -2, -3.3f, 1.8f, BlockRegistry.TileSteamCast), // Schleifbleche unter den Nocken
            new(2, -3.5f, -1.6f, 4.4f, -3.3f, 1.8f, BlockRegistry.TileSteamCast),
            new(-1.1f, -3.5f, -7.6f, 1.1f, -2.7f, -5.2f, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop),
            new(-0.4f, -2.9f, -7.4f, 0.4f, 4.8f, -6.8f, BlockRegistry.TileToolCord), // das Seil zieht den Deckel wieder hoch
        ], 4, DriveKind.Breathe, (1, 0, 0), (0, -3.9f, 5), Amount: 12, Ratio: 1);

    /// <summary>Wellbaum mit zwei Nocken; bei Winkel 0 zeigen sie nach unten und drücken den Deckel zu.</summary>
    private static readonly ModelBox[] LargeBellowsShaft =
    [
        new(-1.5f, -1.5f, -8, 1.5f, 1.5f, 8, BlockRegistry.TileAxle, BlockRegistry.TileLogTop),
        new(-1.4f, -3.2f, 2.2f, 1.4f, 2.1f, 4.2f, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop),
        new(-1.4f, -3.2f, -4.2f, 1.4f, 2.1f, -2.2f, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop),
        new(-2, -2, 4.4f, 2, 2, 5.1f, BlockRegistry.TileAnvilSide),
        new(-2, -2, -5.1f, 2, 2, -4.4f, BlockRegistry.TileAnvilSide),
        new(-2.6f, -0.8f, 7, 2.6f, 0.8f, 8, BlockRegistry.TileAxle, BlockRegistry.TileLogTop),
        new(-2.6f, -0.8f, -8, 2.6f, 0.8f, -7, BlockRegistry.TileAxle, BlockRegistry.TileLogTop),
    ];

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>> BellowsCache = new();

    /// <summary>Der feste Teil der beiden größeren Blasebälge, gedreht.</summary>
    internal static IReadOnlyList<ModelBox>? MetalworkBlock(ushort id)
    {
        if (!Metalwork.IsBellows(id)) return null;
        lock (Lock)
        {
            if (BellowsCache.TryGetValue(id, out var cached)) return cached;
            int dir = BodyDir(id);
            return BellowsCache[id] = Separate([.. (Metalwork.IsLargeBellows(id) ? LargeBellowsBody() : SmallBellowsBody()).Select(b => Lay(b, dir))]);
        }
    }

    private static IReadOnlyList<DrivenPart> MetalworkDriven(ushort id) =>
        Metalwork.IsLargeBellows(id) ? [LargeBellowsLid with { Dir = BodyDir(id) }] : Metalwork.IsSmallBellows(id) ? [SmallBellowsLid with { Dir = BodyDir(id) }] : [];

    private static IReadOnlyList<SpinPart>? LargeBellowsSpin(ushort id) => Metalwork.IsLargeBellows(id) ? [new SpinPart(LargeBellowsShaft, Metalwork.ShaftDir(id))] : null;
}
