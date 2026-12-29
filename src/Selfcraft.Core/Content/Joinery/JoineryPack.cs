using Selfcraft.Core.Meshing;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Holz-, Metall- und Naturzier: geschälte Stämme, alte Bretter, Kerzenbund, Spinnennetz, Vitrine, Gittertür, Farne. Nur Blöcke.</summary>
public sealed partial class JoineryPack : ContentPack
{
    public override ContentId Id => ContentId.Joinery;

    // ---------------- Kacheln ----------------

    private const int TileAged = 0, TileVeryAged = 1, TileScorchedNarrow = 2, TileCharredNarrow = 3, TileBlackened = 4, TileCharred = 5, TileCobweb = 6,
        TileBarDoorIcon = 7, TileBarHatchIcon = 8,
        TileCinnamon = 9, TileDeer = 10, TileHart = 11, TileCinnamonFrond = 12, TileDeerFrond = 13, TileHartFrond = 14, TileSpike = 15;
    /// <summary>Stirnholz der Stöcke und frisch angespitztes Holz, für die Modelle.</summary>
    internal const int TileStickEnd = 16, TileFreshWood = 17;

    public override int TileCount => TileFreshWood + 1;

    /// <summary>Nummer einer eigenen Kachel; die Blockliste darf sie schon beim Bauen nehmen.</summary>
    private static int Tile(int index) => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Joinery) + index;

    /// <summary>Kachel der alten (0) oder uralten (1) Bretter, für den Zaun aus ihnen.</summary>
    internal static int OldPlanksTile(int age) => Tile(TileAged + age);

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => TextureAtlas.JoineryTexel(index, x, y);

    // ---------------- Inhalte ----------------

    public override IEnumerable<BlockDef> Blocks() => [.. LaidLogs.PlainDefs(), .. PlankBlocks(), .. BunchBlocks(), CobwebBlock(), .. TallCaseBlocks(), .. BarBlocks(), .. FernBlocks(), .. StickBlocks()];

    public override IReadOnlyList<Meshing.ModelBox>? ItemForm(ushort id) =>
        id == JoineryIds.Cobweb ? Meshing.Models.CobwebForm() : JoineryIds.IsNewFern(id) ? Meshing.Models.JoineryFern(id) : null;

    public override IEnumerable<Recipe> Recipes() => [.. TallCaseRecipes(), .. BarRecipes(), .. StickRecipes()];

    public override IReadOnlyList<Meshing.ModelBox>? BlockModel(ushort id) =>
        JoineryIds.IsTallCase(id) ? Meshing.Models.TallCase(id) : JoineryIds.IsBarDoor(id) ? Meshing.Models.BarDoor(id)
        : JoineryIds.IsStickLayer(id) ? Meshing.Models.StickLayer(id) : JoineryIds.IsStakes(id) ? Meshing.Models.Stakes(id) : null;

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(32, [.. OldPlanks.Select(p => p.Id)])];

    public override IEnumerable<ushort> WholeStacks() => [JoineryIds.Cobweb, JoineryIds.TallCase, JoineryIds.BarDoor, JoineryIds.BarHatch,
        JoineryIds.CinnamonFern, JoineryIds.DeerFern, JoineryIds.HartsTongue, JoineryIds.StickLayer, JoineryIds.Stakes];

    // Der Text sagt, was das Ding tut oder woher es kommt: kein „Fundort:“ davor
    public override bool Explains(ushort id) => JoineryIds.IsOldPlanks(id) || JoineryIds.IsNewFern(id) || id is JoineryIds.StickLayer or JoineryIds.Stakes
        || id is JoineryIds.Cobweb or JoineryIds.TallCase or JoineryIds.BarDoor or JoineryIds.BarHatch;

    public override string? Source(ushort id) => PlankSource(id) ?? CobwebSource(id) ?? TallCaseSource(id) ?? BarSource(id) ?? FernSource(id) ?? StickSource(id);
}
