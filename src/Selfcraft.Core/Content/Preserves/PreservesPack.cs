using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;
using T = Selfcraft.Core.Content.PreserveTiles;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Preserves (40): Einmachgläser mit Gummi oder Korken, Konservendosen, Einkochkessel, Druckkessel und Falzmaschine.
/// Kennungen in <see cref="PreserveIds"/>, Regeln und Zahlen in <see cref="Canning"/> und <see cref="CanLine"/>.
/// </summary>
public sealed partial class PreservesPack : ContentPack
{
    public override ContentId Id => ContentId.Preserves;

    public override ushort FirstItem => PreserveIds.FirstItem;
    public override ushort FirstBlock => PreserveIds.First;
    public override int FirstRecipe => PreserveIds.FirstRecipe;
    public override int FirstProbe => PreserveIds.FirstProbe;
    public override int ItemSpan => PreserveIds.EndItem - PreserveIds.FirstItem;
    public override int BlockSpan => PreserveIds.End - PreserveIds.First;
    public override int RecipeSpan => PreserveIds.RecipeCount;

    public override int TileCount => T.Count;
    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => TextureAtlas.PreserveTexel(index, x, y);

    // ---------------- Gegenstände ----------------

    /// <summary>Züge, bis ein Dosenöffner stumpf ist.</summary>
    public const int OpenerUses = 240;

    public override IEnumerable<ItemDef> Items() =>
    [
        new(PreserveIds.Jar, "glass_jar", "Einmachglas", T.Tile(T.Clear)),
        new(PreserveIds.JarOpen, "glass_jar_open", "Offenes Einmachglas", T.Tile(T.Clear)),
        new(PreserveIds.JarRing, "glass_jar_ringed", "Einmachglas mit Gummiring", T.Tile(T.Clear)),
        new(PreserveIds.JarClosed, "glass_jar_closed", "Einmachglas mit Bügel", T.Tile(T.Clear)),
        new(PreserveIds.JarLoose, "glass_jar_loose", "Einmachglas ohne Gummiring", T.Tile(T.Clear)),
        new(PreserveIds.JarCork, "glass_jar_corked", "Einmachglas mit Korken", T.Tile(T.Cork)),
        new(PreserveIds.JarWaxed, "glass_jar_waxed", "Einmachglas mit Wachs", T.Tile(T.Wax)),
        new(PreserveIds.Ring, "jar_ring", "Einmachgummi", T.Tile(T.Gum)),
        new(PreserveIds.Lid, "jar_lid", "Glasdeckel mit Bügel", Glazing.Tile(Glazing.TileClear)),
        new(PreserveIds.Cork, "jar_cork", "Korken", T.Tile(T.Cork)),
        new(PreserveIds.Tinplate, "tinplate", "Weißblech", T.Tile(T.Tin)),
        new(PreserveIds.Can, "food_can", "Leere Dose", T.Tile(T.Tin)),
        new(PreserveIds.CanLid, "food_can_lid", "Dosendeckel", T.Tile(T.TinLid)),
        new(PreserveIds.CanOpen, "food_can_open", "Offene Dose", T.Tile(T.Tin)),
        new(PreserveIds.CanLidded, "food_can_lidded", "Dose mit losem Deckel", T.Tile(T.Tin)),
        new(PreserveIds.CanSealed, "food_can_sealed", "Konservendose", T.Tile(T.Tin)),
        new(PreserveIds.CanUsed, "food_can_used", "Ausgelöffelte Dose", T.Tile(T.Tin)),
        new(PreserveIds.Label, "jar_label", "Etikett", T.Tile(T.Paper)),
        new(PreserveIds.Opener, "can_opener", "Dosenöffner", T.Tile(T.Tin), Tool: new ToolInfo(ToolKind.None, 1, OpenerUses, ItemRegistry.FistDamage)),
        new(PreserveIds.TinCup, "tin_cup", "Blechbecher", T.Tile(T.Tin)),
    ];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => PreserveIds.IsItem(id) ? Models.PreserveThing(id) : null;

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.PreserveBlock(id);

    /// <summary>Gefülltes verdirbt; wie lange es hält, sagt <see cref="Canning.ShelfLifeDays"/>.</summary>
    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => PreserveIds.IsFilled(id) ? (24, 0, 1) : null;

    // ---------------- Blöcke ----------------

    private static BlockDef Piece(int id, string key, string name, int drop, float hardness, int tile, (byte, byte, byte, byte, byte, byte) box, bool click) =>
        new((ushort)id, key, name, RenderKind.Model, false, hardness, (ushort)drop, tile, tile, tile) { Material = BlockMaterial.Stone, Box = box, Interactable = click, NeedsSupport = true };

    public override IEnumerable<BlockDef> Blocks()
    {
        string[] state = ["", "_1", "_2"];
        for (int n = 0; n < 3; n++)
            yield return Piece(PreserveIds.Bath + n, $"canning_kettle{state[n]}", "Einkochkessel", PreserveIds.Bath, 1.2f, T.Tile(T.Copper), (0, 0, 0, 16, 11, 16), true);
        for (int n = 0; n < 3; n++)
            yield return Piece(PreserveIds.Cooker + n, $"pressure_canner{state[n]}", "Druckkessel", PreserveIds.Cooker, 1.8f, T.Tile(T.Iron), (0, 0, 0, 16, 15, 16), true);
        for (int f = 0; f < 4; f++)
            yield return Piece(PreserveIds.Seamer + f, f == 0 ? "can_seamer" : $"can_seamer_{f}", "Falzmaschine", PreserveIds.Seamer, 2.2f, T.Tile(T.Iron), (1, 0, 1, 15, 15, 15), true);
        yield return Piece(PreserveIds.CanLantern, "can_lantern", "Dosenlaterne", PreserveIds.CanLantern, 0.3f, T.Tile(T.Tin), (4, 0, 4, 12, 11, 12), false) with { LightEmission = 10 };
    }

    // ---------------- Stapel ----------------

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (4, [PreserveIds.JarOpen, PreserveIds.JarRing, PreserveIds.JarClosed, PreserveIds.JarLoose, PreserveIds.JarCork, PreserveIds.JarWaxed, PreserveIds.CanOpen, PreserveIds.Bath, PreserveIds.Cooker, PreserveIds.Seamer]),
        (8, [PreserveIds.TinCup]),
        (16, [PreserveIds.Jar, PreserveIds.CanLidded, PreserveIds.CanSealed, PreserveIds.CanLantern]),
        (32, [PreserveIds.Lid, PreserveIds.Can, PreserveIds.CanUsed]),
    ];

    public override IEnumerable<ushort> WholeStacks() => [PreserveIds.Ring, PreserveIds.Cork, PreserveIds.Tinplate, PreserveIds.CanLid, PreserveIds.Label];

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        int no = FirstRecipe;
        Recipe R(ushort output, int count, string shape, ushort[] inputs, ToolKind tool = ToolKind.None) => new(no++, new ItemStack(output, count), inputs, tool) { Shape = shape, Exact = true };

        const ushort tin = PreserveIds.Tinplate, iron = ItemIds.IronPlate, copper = ItemIds.CopperPlate, pig = ItemIds.PigIron;

        yield return R(PreserveIds.Ring, 4, "T#", [EpochIds.Rubber], ToolKind.Knife);
        yield return R(PreserveIds.Lid, 2, "#/#", [ItemIds.CopperWire, ItemIds.Glass]);
        yield return R(PreserveIds.Cork, 4, "T#", [ItemIds.OakBark], ToolKind.Knife);

        no = FirstRecipe + 10;
        yield return R(tin, 6, "#T#/_#_", [iron, iron, Metals.Ingot(Metal.Tin)], ToolKind.Hammer); // Bleche oben: Zinn oben ergibt die Tafelform (Pantry)
        yield return R(PreserveIds.Can, 4, "T#/_#", [tin, tin], ToolKind.Hammer);
        yield return R(PreserveIds.CanLid, 4, "T#", [tin], ToolKind.Hammer);
        yield return R(PreserveIds.Label, 8, "##", [LeisureIds.Paper, ItemIds.DyeOf(Dye.Black)]);
        yield return R(PreserveIds.Opener, 1, "T#/_#", [iron, ItemIds.Stick], ToolKind.Hammer);

        no = FirstRecipe + 20;
        yield return R(PreserveIds.Bath, 1, "_#_/#T#/###", [ItemIds.CopperWire, copper, copper, copper, copper, copper], ToolKind.Hammer); // mit Drahtgriffen; Zucker- und Färbekessel haben keine
        yield return R(PreserveIds.Cooker, 1, "T##/#_#/###", [ItemIds.CastIronPipe, EpochIds.Rubber, iron, iron, iron, iron, iron], ToolKind.Hammer);
        yield return new(no++, new ItemStack(PreserveIds.Seamer, 1), [Grid.AnyGear, copper, Grid.AnyGear, pig, pig, pig, pig, pig], ToolKind.Hammer) { Shape = "###/#T#/###" };

        // Leere Dosen: wieder Blech, Becher, Laterne
        no = FirstRecipe + 30;
        yield return R(tin, 1, "T#/_#", [PreserveIds.CanUsed, PreserveIds.CanUsed], ToolKind.Hammer);
        yield return R(PreserveIds.TinCup, 1, "T#", [PreserveIds.CanUsed], ToolKind.Hammer);
        yield return R(PreserveIds.CanLantern, 1, "T#/_#", [PreserveIds.CanUsed, Lamps.Candle], ToolKind.Knife);
    }

    // ---------------- Server ----------------

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.UsePreserves(player, pos, block, sneak);
}
