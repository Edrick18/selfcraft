using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Hearth (41): Kachelofen mit Bank, Parkett und Mosaik. Kennungen in <see cref="HearthIds"/>, Regeln in <see cref="TileStove"/>, <see cref="Parquet"/> und <see cref="Mosaics"/>,
/// Formen in Models.TileStoves.cs.
/// </summary>
public sealed partial class HearthPack : ContentPack
{
    public override ContentId Id => ContentId.Hearth;

    public override ushort FirstItem => HearthIds.FirstItem;
    public override ushort FirstBlock => HearthIds.First;
    public override int FirstRecipe => HearthIds.FirstRecipe;
    public override int FirstProbe => HearthIds.FirstProbe;
    public override int ItemSpan => HearthIds.EndItem - HearthIds.FirstItem;
    public override int BlockSpan => HearthIds.End - HearthIds.First;
    public override int RecipeSpan => HearthIds.Recipes;

    /// <summary>So viele Ofenkacheln brennen in einer Grube.</summary>
    public const int TilesPerPit = 24;

    /// <summary>„Ofenbank (rot)“, „Ofenbank, Glasur Seladon“.</summary>
    private static string Colored(string name, int color) => color == 0 ? name : color < Clays.Hues ? $"{name} ({HearthIds.ColorName(color)})" : $"{name} (Glasur {HearthIds.ColorName(color)})";

    private static string KeyOf(string key, int color) => color == 0 ? key : $"{key}_{HearthIds.ColorKey(color)}";

    /// <summary>Die Kachel, aus der Ofen und Ofenkachel dieser Farbe gemacht sind: die der farbigen Keramik und der glasierten Töpfe.</summary>
    public static int TileOf(int color) => color < Clays.Hues ? WareTiles.Clay(BlockRegistry.TileFiredClay, color) : WareTiles.Clay(Decor.Tile(Decor.TilePotPlain), color);

    // ---------------- Dinge ----------------

    public override IEnumerable<ItemDef> Items()
    {
        for (int c = 1; c <= Mosaics.Colors; c++) yield return new(HearthIds.StoneItem(c), "mosaic_" + Mosaics.Of(c).Key, $"Mosaiksteine ({Mosaics.Of(c).Name})", TileOf(0));
        for (int w = 0; w < HearthIds.Woods; w++) yield return new((ushort)(HearthIds.Staves + w), $"{TimberworkPack.Woods[w].Key}_staves", $"Parkettstäbe aus {TimberworkPack.Woods[w].Name}", TimberworkPack.Woods[w].Planks);
        yield return new(HearthIds.RawTile, "raw_stove_tile", "Ungebrannte Ofenkachel", BlockRegistry.TileClay);
        for (int c = 0; c < HearthIds.Colors; c++) yield return new((ushort)(HearthIds.Tile + c), KeyOf("stove_tile", c), Colored("Ofenkachel", c), TileOf(c));
    }

    public override IEnumerable<BlockDef> Blocks()
    {
        int iron = LeisureTiles.Tile(LeisureTiles.Iron);
        for (int c = 0; c < HearthIds.Colors; c++)
        for (int n = 0; n < 8; n++)
        {
            ushort id = HearthIds.MakeFirebox(c, n & 3, n >= 4);
            yield return Stone(id, KeyOf("tile_stove", c) + (n == 0 ? "" : $"_{n}"), Colored("Kachelofen", c), TileOf(c)) with { Interactable = true, LightEmission = n >= 4 ? (byte)9 : (byte)0 };
        }
        for (int c = 0; c < HearthIds.Colors; c++)
        for (int f = 0; f < 4; f++)
            yield return Stone(HearthIds.MakeBench(c, f), KeyOf("stove_bench", c) + (f == 0 ? "" : $"_{f}"), Colored("Ofenbank", c), TileOf(c)) with { Interactable = true, Box = (0, 0, 0, 16, 8, 16) };
        for (int c = 0; c < HearthIds.Colors; c++) yield return Stone(HearthIds.MakeTop(c), KeyOf("stove_top", c), Colored("Ofenaufsatz", c), TileOf(c));
        for (int n = 0; n < 5; n++)
            yield return Stone((ushort)(HearthIds.Pipe + n), n == 0 ? "stove_pipe" : n == 1 ? "stove_pipe_elbow" : $"stove_pipe_elbow_{n - 1}", n == 0 ? "Ofenrohr" : "Ofenrohrknie", iron) with { Hardness = 0.8f, Box = n switch { 0 => (4, 0, 4, 12, 16, 12), 1 => (4, 0, 0, 12, 13, 12), 2 => (4, 0, 4, 16, 13, 12), 3 => (4, 0, 4, 12, 13, 16), _ => (0, 0, 4, 12, 13, 12) } };
        for (int w = 0; w < HearthIds.Woods; w++)
        for (int p = 0; p < HearthIds.Patterns; p++)
        {
            ushort id = HearthIds.MakeParquet(w, (ParquetPattern)p);
            var wood = TimberworkPack.Woods[w];
            yield return new BlockDef(id, $"{wood.Key}_{Parquet.Looks[p].Key}", $"Parkett aus {wood.Name} ({Parquet.Patterns[p].Name})", RenderKind.Opaque, true, 1, id, wood.Planks, wood.Planks, wood.Planks) { Material = BlockMaterial.Wood };
        }

        static BlockDef Stone(ushort id, string key, string name, int tile) => new(id, key, name, RenderKind.Model, false, 1.6f, HearthIds.ItemOf(id), tile, tile, tile)
        {
            Material = BlockMaterial.Stone, Box = (0, 0, 0, 16, 16, 16),
        };
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (4, [.. Enumerable.Range(0, HearthIds.Colors).Select(c => HearthIds.MakeFirebox(c, 0))]),
        (16, [HearthIds.Pipe, HearthIds.Elbow, .. Enumerable.Range(0, HearthIds.Colors).SelectMany(c => (ushort[])[HearthIds.MakeBench(c, 0), HearthIds.MakeTop(c)])]),
        (32, [HearthIds.RawTile, .. Enumerable.Range(0, HearthIds.Colors).Select(c => (ushort)(HearthIds.Tile + c))]),
    ];

    public override IEnumerable<ushort> WholeStacks() =>
        [.. Enumerable.Range(1, Mosaics.Colors).Select(HearthIds.StoneItem), .. Enumerable.Range(0, HearthIds.Woods).Select(w => (ushort)(HearthIds.Staves + w)),
            .. Enumerable.Range(HearthIds.Parquet, HearthIds.ParquetEnd - HearthIds.Parquet).Select(i => (ushort)i)];

    // ---------------- Rezepte ----------------

    /// <summary>Was einer Ofenkachel ihre Farbe gibt, in der Reihenfolge von <see cref="HearthIds.ColorName"/> ab 1. Glasuren brauchen dazu Holzasche.</summary>
    private static readonly ushort[] Pigments =
    [
        ItemIds.RedClayBall, BlockIds.Sand, ItemIds.DyeOf(Dye.Black), ItemIds.DyeOf(Dye.Brown), ItemIds.Lime, ItemIds.DyeOf(Dye.Gray), ItemIds.DyeOf(Dye.Orange), ItemIds.DyeOf(Dye.Red), ItemIds.DyeOf(Dye.White),
        ItemIds.DyeOf(Dye.Yellow), ItemIds.BoneMeal, ItemIds.LimoniteChunk, ItemIds.CopperNugget, ItemIds.RedClayBall, ItemIds.DyeOf(Dye.Green), ItemIds.DyeOf(Dye.Orange), ItemIds.Quartz, ItemIds.Salt, ItemIds.IronOreChunk,
    ];

    private static ushort Rock(ushort rock) => Masonry.Polished(Array.IndexOf(Masonry.Rocks, rock));

    /// <summary>Polierte Platte zu einem der Gesteine des Mosaiks (ab 0).</summary>
    internal static int RockTile(int i) => Masonry.PolishedTile(Array.IndexOf(Masonry.Rocks, MosaicRocks[i]));

    private static ushort[] MosaicRocks => [Rocks.Marble, BlockIds.Limestone, BlockIds.Sandstone, BlockIds.Granite, Rocks.Andesite, BlockIds.Slate, BlockIds.Basalt, Rocks.Claystone, OreIds.RedMarble, OreIds.GreenMarble];

    public override IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int n, ItemStack output, string shape, ToolKind tool, params (ushort Item, int Count)[] parts) =>
            new(HearthIds.FirstRecipe + n, output, [.. parts.Select(p => p.Item)], tool) { Shape = shape, Amounts = parts.All(p => p.Count == 1) ? null : [.. parts.Select(p => p.Count)] };
        static ItemStack One(ushort id, int count = 1) => new(id, count);
        ushort mortar = ItemIds.Mortar, iron = ItemIds.IronPlate, brick = ItemIds.Brick, board = Grid.AnyBoard;

        for (int c = 0; c < HearthIds.Colors; c++)
        {
            ushort tile = (ushort)(HearthIds.Tile + c);
            yield return R(c, One(HearthIds.MakeFirebox(c, 0)), "###/###/###", ToolKind.None, (tile, 2), (tile, 2), (tile, 2), (tile, 1), (iron, 2), (tile, 1), (brick, 3), (mortar, 2), (brick, 3));
            yield return R(20 + c, One(HearthIds.MakeBench(c, 0)), "###/###", ToolKind.None, (board, 1), (board, 1), (board, 1), (tile, 2), (mortar, 1), (tile, 2));
            yield return R(40 + c, One(HearthIds.MakeTop(c)), "###/_#_/###", ToolKind.None, (tile, 2), (brick, 2), (tile, 2), (mortar, 1), (tile, 2), (brick, 2), (tile, 2));
            if (c == 0) continue;
            yield return c < Clays.Hues ? R(60 + c, One(tile, 8), "#/#", ToolKind.None, (HearthIds.Tile, 8), (Pigments[c - 1], 1)) with { Exact = true }
                : R(60 + c, One(tile, 8), "#/#/#", ToolKind.None, (ItemIds.WoodAsh, 1), (HearthIds.Tile, 8), (Pigments[c - 1], 1)) with { Exact = true };
        }
        yield return R(80, One(HearthIds.RawTile, 4), "###/#_#", ToolKind.None, (Grid.AnyClay, 1), (Grid.AnyClay, 1), (Grid.AnyClay, 1), (Grid.AnyClay, 1), (Grid.AnyClay, 1));
        yield return R(81, One(HearthIds.Pipe, 4), "#T/#_", ToolKind.Hammer, (iron, 1), (iron, 1));
        yield return R(82, One(HearthIds.Elbow), "#/T", ToolKind.Hammer, (HearthIds.Pipe, 1));

        string[] layouts = ["#_#/_#_/#_#", "###/_#_/_#_", "##/##/_#", "#_#/###", "_#_/###/_#_"];
        int[] middle = [2, 3, 4, 3, 2]; // an dieser Stelle der Reihe nach liegt der Bretterblock, alles andere sind Stäbe
        for (int w = 0; w < HearthIds.Woods; w++)
        {
            ushort staves = (ushort)(HearthIds.Staves + w), planks = HomeIds.PlanksOf(w);
            yield return R(84 + w, One(staves, 4), "#T", ToolKind.Saw, (Parquet.Board(w), 1)) with { Exact = true };
            for (int p = 0; p < HearthIds.Patterns; p++)
                yield return R(96 + w * HearthIds.Patterns + p, One(HearthIds.MakeParquet(w, (ParquetPattern)p)), layouts[p], ToolKind.None, [.. Enumerable.Range(0, 5).Select(i => (i == middle[p] ? planks : staves, 1))]) with { Exact = true };
        }

        for (int c = 1; c <= Mosaics.Colors; c++)
        {
            var output = One(HearthIds.StoneItem(c), 16);
            yield return c < Mosaics.FirstGlass ? R(155 + c, output, "##/T_", ToolKind.Hammer, ((ushort)(HearthIds.Tile + c - 1), 1), ((ushort)(HearthIds.Tile + c - 1), 1)) with { Exact = true }
                : c < Mosaics.FirstRock ? R(155 + c, output, "##/T_", ToolKind.Hammer, (ItemIds.Glass, 1), (ItemIds.DyeOf((Dye)(c - Mosaics.FirstGlass)), 1)) with { Exact = true }
                : R(155 + c, output with { Count = 32 }, "#/T", ToolKind.Hammer, (Rock(MosaicRocks[c - Mosaics.FirstRock]), 1)) with { Exact = true };
        }
    }

    // ---------------- Formen und Verhalten ----------------

    /// <summary>Wie es klingt, darauf zu treten, es zu setzen und abzubauen.</summary>
    internal static SoundGround GroundOf(ushort id) => HearthIds.IsParquet(id) ? SoundGround.Wood : HearthIds.IsPipe(id) ? SoundGround.Metal : SoundGround.Stone;

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => HearthIds.IsStove(id) ? Models.TileStove(id) : null;

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.HearthForm(id);

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.UseTileStove(player, pos, block, sneak);

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind == MosaicPutMsg.Number ? MosaicPutMsg.Read(r) : null;

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        if (msg is MosaicPutMsg m) server.LayMosaic(player, m);
    }
}
