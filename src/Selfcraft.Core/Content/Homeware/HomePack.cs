using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Homeware (26): weitere Wandteppiche, Satteldecken und Schilde, gewebte Bildteppiche, Rautenteppich und Läufer, Vorhänge, Sitzkissen, Polsterhocker,
/// Geländer, Fensterläden, Blumenkästen und Trageseile. Kennungen in <see cref="HomeIds"/>, Formen in Models.Homeware.cs, Verhalten in GameServer.Homeware.cs.
/// </summary>
public sealed partial class HomePack : ContentPack
{
    public override ContentId Id => ContentId.Homeware;

    // eigene Bereiche hinter denen der anderen Pakete
    public override ushort FirstItem => HomeIds.FirstItem;
    public override ushort FirstBlock => HomeIds.First;
    public override int FirstRecipe => HomeIds.FirstRecipe;
    public override int FirstProbe => HomeIds.FirstProbe;
    public override int ItemSpan => HomeIds.EndItem - HomeIds.FirstItem;
    public override int BlockSpan => HomeIds.End - HomeIds.First;
    public override int RecipeSpan => HomeIds.Recipes;

    // ---------------- Gegenstände ----------------

    public static readonly string[] RopeNames = ["Dünnes Trageseil", "Trageseil", "Dickes Trageseil"];
    private static readonly string[] RopeKeys = ["support_rope_thin", "support_rope", "support_rope_thick"];

    public override IEnumerable<ItemDef> Items() =>
    [
        .. DecoBlankets.More.Select((b, i) => new ItemDef((ushort)(HomeIds.Blanket + i), b.Key, b.Name, Tile(TileBlanket + i))),
        .. HomeShields.Items(),
        .. Enumerable.Range(0, HomeIds.Ropes).Select(i => new ItemDef((ushort)(HomeIds.Rope + i), RopeKeys[i], RopeNames[i], Clutter.Tile(Clutter.TileRope))),
    ];

    // ---------------- Blöcke ----------------

    private static readonly string[] PartKeys = ["", "_left", "_right"];

    public override IEnumerable<BlockDef> Blocks()
    {
        foreach (var h in Hangings.More)
        for (int cell = 0; cell < h.Cells; cell++)
        for (int f = 0; f < 4; f++)
        {
            ushort id = Hangings.Make(h, cell % h.Wide, cell / h.Wide, f);
            yield return Make(id, h.Key + (id == h.First ? "" : $"_{id - h.First}"), h.Name, h.First, 0.3f, Hangings.TileOf(h, cell), Turned(f, 0, 0, 0, 16, 16, 1), BlockMaterial.Plant);
        }
        foreach (var d in Carpets.All)
        for (int cell = 0; cell < d.Cells; cell++)
        for (int f = 0; f < 4; f++)
        {
            ushort id = Carpets.Make(d, cell % d.Wide, cell / d.Wide, f);
            yield return Rug(id, d.Key + (id == d.First ? "" : $"_{id - d.First}"), d.Name, d.First, Tile(TileCarpet + d.Tile + cell), RenderKind.Model);
        }
        foreach (var dye in Dyes.All)
        {
            yield return Rug((ushort)(HomeIds.Diamond + (int)dye), $"diamond_rug_{Dyes.Key(dye)}", $"{Dyes.Adjective(dye)}er Rautenteppich", (ushort)(HomeIds.Diamond + (int)dye), Tile(TileDiamond + (int)dye));
            ushort runner = (ushort)(HomeIds.Runner + 2 * (int)dye);
            for (int axis = 0; axis < 2; axis++)
                yield return Rug((ushort)(runner + axis), $"runner_{Dyes.Key(dye)}{(axis == 0 ? "" : "_x")}", $"{Dyes.Adjective(dye)}er Läufer", runner, Tile(TileRunner + (int)dye))
                    with { Box = axis == 0 ? ((byte)2, (byte)0, (byte)0, (byte)14, (byte)1, (byte)16) : ((byte)0, (byte)0, (byte)2, (byte)16, (byte)1, (byte)14) };
        }
        for (int c = 0; c < HomeIds.Cloths; c++)
        {
            for (int state = 0; state < 8; state++)
            {
                bool open = state >= 4;
                int f = state & 3;
                yield return new BlockDef(HomeIds.CurtainId(c, f, open), $"curtain_{HomeIds.ClothKey(c)}{(open ? "_open" : "")}{(f == 0 ? "" : $"_{f}")}", c == HomeIds.Pink ? "Rosa Vorhang" : $"{Dyes.Adjective((Dye)c)}er Vorhang",
                    RenderKind.Pipe, false, 0.3f, HomeIds.CurtainId(c), Tile(TileCurtain + c), Tile(TileCurtain + c), Tile(TileCurtain + c))
                {
                    Material = BlockMaterial.Plant, Interactable = true, Box = Turned(f, 0, 0, 0, 16, 16, 3),
                };
            }
            int cushion = Tile(TileCushion + c);
            yield return Make((ushort)(HomeIds.Cushion + c), $"cushion_{HomeIds.ClothKey(c)}", c == HomeIds.Pink ? "Rosa Sitzkissen" : $"{Dyes.Adjective((Dye)c)}es Sitzkissen", (ushort)(HomeIds.Cushion + c), 0.3f, cushion,
                (2, 0, 2, 14, 4, 14), BlockMaterial.Plant) with { NeedsSupport = true, Interactable = true };
            yield return Make((ushort)(HomeIds.Pouf + c), $"pouf_{HomeIds.ClothKey(c)}", c == HomeIds.Pink ? "Rosa Polsterhocker" : $"{Dyes.Adjective((Dye)c)}er Polsterhocker", (ushort)(HomeIds.Pouf + c), 0.7f, cushion,
                (1, 0, 1, 15, 9, 15), BlockMaterial.Wood) with { NeedsSupport = true, Interactable = true };
        }
        for (int s = 0; s < HomeIds.RailingStuffs; s++)
        {
            bool iron = s == HomeIds.IronRailing;
            int tile = iron ? BlockRegistry.TileGatePlate : HomeIds.WoodTile(s);
            for (int sides = 1; sides < 16; sides++)
                yield return new BlockDef(HomeIds.RailingId(s, sides), $"railing_{(iron ? "iron" : HomeIds.WoodKey(s))}{(sides == 1 ? "" : $"_{sides}")}",
                    iron ? "Eisengeländer" : $"Geländer aus {HomeIds.WoodName(s)}", RenderKind.Pipe, false, iron ? 3f : 1f, HomeIds.RailingId(s), tile, tile, tile)
                { Material = iron ? BlockMaterial.Stone : BlockMaterial.Wood, NeedsSupport = true };
        }
        for (int w = 0; w < HomeIds.Woods; w++)
        {
            int planks = HomeIds.WoodTile(w);
            for (int part = 0; part < 3; part++)
            for (int state = 0; state < 8; state++)
            {
                bool open = state >= 4;
                int f = state & 3;
                yield return new BlockDef(HomeIds.ShutterId(w, f, (ShutterPart)part, open), $"shutter_{HomeIds.WoodKey(w)}{PartKeys[part]}{(open ? "_open" : "")}{(f == 0 ? "" : $"_{f}")}",
                    $"Fensterladen aus {HomeIds.WoodName(w)}", RenderKind.Pipe, false, 0.8f, HomeIds.ShutterId(w), planks, planks, planks)
                {
                    Material = BlockMaterial.Wood, Interactable = true, Box = Turned(f, 0, 0, 0, 16, 16, 2),
                };
            }
            for (int f = 0; f < 4; f++)
                yield return Make(HomeIds.FlowerBoxId(w, f), $"flower_box_{HomeIds.WoodKey(w)}{(f == 0 ? "" : $"_{f}")}", $"Blumenkasten aus {HomeIds.WoodName(w)}", HomeIds.FlowerBoxId(w), 0.8f, planks,
                    Turned(f, 0, 5, 0, 16, 16, 7), BlockMaterial.Wood) with { Interactable = true };
        }
    }

    private static BlockDef Rug(ushort id, string key, string name, ushort drop, int tile, RenderKind render = RenderKind.Pipe) => new(id, key, name, render, false, 0.2f, drop, tile, tile, tile)
    {
        Material = BlockMaterial.Plant, NeedsSupport = true, Replaceable = true, Box = (0, 0, 0, 16, 1, 16),
    };

    private static BlockDef Make(ushort id, string key, string name, ushort drop, float hardness, int tile, (byte, byte, byte, byte, byte, byte) box, BlockMaterial material) =>
        new(id, key, name, RenderKind.Model, false, hardness, drop, tile, tile, tile) { Material = material, Box = box };

    /// <summary>Kasten für Richtung Norden (vorn +Z) in die Richtung <paramref name="facing"/> gedreht.</summary>
    private static (byte, byte, byte, byte, byte, byte) Turned(int facing, int x0, int y0, int z0, int x1, int y1, int z1)
    {
        var (ax, az, bx, bz) = Anvils.TurnRect(facing, x0, z0, x1, z1);
        return ((byte)ax, (byte)y0, (byte)az, (byte)bx, (byte)y1, (byte)bz);
    }

    // ---------------- Stapel ----------------

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (DecoBlankets.Stack, [.. Enumerable.Range(0, DecoBlankets.More.Length).Select(i => (ushort)(HomeIds.Blanket + i))]),
        (16, [.. Hangings.More.Select(h => h.First), .. Carpets.All.Where(c => c.Cells > 1).Select(c => c.First), .. Kinds(HomeIds.Pouf, HomeIds.Cloths, 1)]),
        (32, [.. Carpets.All.Where(c => c.Cells == 1).Select(c => c.First), .. Kinds(HomeIds.Diamond, Dyes.Count, 1), .. Kinds(HomeIds.Runner, Dyes.Count, 2), .. Kinds(HomeIds.Curtain, HomeIds.Cloths, 8),
            .. Kinds(HomeIds.Cushion, HomeIds.Cloths, 1), .. Kinds(HomeIds.Shutter, HomeIds.Woods, 24), .. Kinds(HomeIds.FlowerBox, HomeIds.Woods, 4), .. Kinds(HomeIds.Rope, HomeIds.Ropes, 1)]),
    ];

    public override IEnumerable<ushort> WholeStacks() => Kinds(HomeIds.Railing + 1, HomeIds.RailingStuffs, 16);

    /// <summary>Die Gegenstände einer Reihe von Blöcken: jede <paramref name="step"/>-te Kennung.</summary>
    private static IEnumerable<ushort> Kinds(int first, int count, int step) => Enumerable.Range(0, count).Select(i => (ushort)(first + i * step));

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        const ushort board = Grid.AnyBoard, stick = ItemIds.Stick, nails = Grid.AnyNails, linen = ItemIds.Linen, kit = ItemIds.SewingKit, cord = ItemIds.Cordage;
        int no = FirstRecipe;
        ushort Cloth(Dye d) => ItemIds.LinenOf(d);

        // Wandteppiche wie die bisherigen: Leinen in zwei Farben an einer Stange, je Block Fläche zwei Leinen
        foreach (var h in Hangings.More)
        {
            var (ground, figure) = HangingArt.Dyes(h.Key);
            yield return new(no++, new ItemStack(h.First, 1), [stick, ItemIds.DyeOf(ground), linen, ItemIds.DyeOf(figure)]) { Shape = "_#_/###", Amounts = [h.Wide, 1, 2 * h.Cells, 1] };
        }

        // Satteldecken; die von Prinz, König, Hochadel und Alchemist verkauft der Luxushändler
        no = FirstRecipe + 40;
        foreach (var (k, a, b, c, tool) in new[]
                 {
                     (0, Dye.Black, Dye.Yellow, Dye.Black, kit), (1, Dye.Red, Dye.White, Dye.Red, kit), (2, Dye.Blue, Dye.White, Dye.Blue, kit), (6, Dye.Gray, Dye.Black, Dye.Gray, kit),
                     (8, Dye.Brown, Dye.Red, Dye.Brown, cord), (9, Dye.Green, Dye.Brown, Dye.Green, kit),
                 })
            yield return new(no++, new ItemStack((ushort)(HomeIds.Blanket + k), 1), [Cloth(a), Cloth(b), Cloth(c), tool]) { Shape = "###/_#_" };

        // Bildteppiche: Grund und Muster aus gefärbtem Leinen, geknüpft mit Schnur; je Block Fläche zwei Leinen
        no = FirstRecipe + 60;
        foreach (var d in Carpets.All)
        {
            ushort figure = HomeIds.LinenOf(d.Figure), ground = HomeIds.LinenOf(d.Ground);
            yield return d.Cells == 1 ? new(no++, new ItemStack(d.First, 1), [figure, ground, figure, cord]) { Shape = "###/_#_" }
                : new(no++, new ItemStack(d.First, 1), [figure, ground, figure, cord, cord, cord])
                    { Shape = "###/###", Amounts = [d.Cells / 2, d.Cells, d.Cells / 2, d.Wide, d.Wide, d.Wide] };
        }
        // Rautenteppich: gegenüber dem einfarbigen eine Lage Schnur dazu; Läufer: zwei Bahnen übereinander
        no = FirstRecipe + 80;
        foreach (var d in Dyes.All)
        {
            yield return new(no + (int)d, new ItemStack((ushort)(HomeIds.Diamond + (int)d), 6), [Cloth(d), cord, Cloth(d)]) { Shape = "###" };
            yield return new(no + 10 + (int)d, new ItemStack((ushort)(HomeIds.Runner + 2 * (int)d), 6), [Cloth(d), cord, Cloth(d)]) { Shape = "#/#/#" };
        }

        // Vorhänge, Kissen, Hocker
        no = FirstRecipe + 110;
        for (int c = 0; c < HomeIds.Cloths; c++)
        {
            ushort cloth = HomeIds.LinenOf(c);
            yield return new(no + c, new ItemStack(HomeIds.CurtainId(c), 4), [stick, stick, stick, cloth, cloth]) { Shape = "###/#_#" };
            yield return new(no + 15 + c, new ItemStack((ushort)(HomeIds.Cushion + c), 2), [cloth, ItemIds.Feather, cloth]) { Shape = "#/#/#", Amounts = [1, 6, 1] };
            yield return new(no + 30 + c, new ItemStack((ushort)(HomeIds.Pouf + c), 1), [(ushort)(HomeIds.Cushion + c), board, board, stick, stick]) { Shape = "_#_/#_#/#_#" };
        }

        // Geländer, Fensterläden, Blumenkästen je Holz; das eiserne schmiedet man aus Blech und Nägeln
        no = FirstRecipe + 160;
        for (int w = 0; w < HomeIds.Woods; w++)
        {
            ushort plank = Boards.Of(w);
            yield return new(no + w, new ItemStack(HomeIds.RailingId(w), 6), [plank, plank, plank, stick, stick, stick]) { Shape = "###/###", Exact = true };
            yield return new(no + 20 + w, new ItemStack(HomeIds.ShutterId(w), 2), [plank, stick, plank, plank, plank, plank, stick, plank]) { Shape = "###/#_#/###", Exact = true };
            yield return new(no + 40 + w, new ItemStack(HomeIds.FlowerBoxId(w), 1), [plank, cord, plank, plank, plank, plank]) { Shape = "###/###", Exact = true };
        }
        yield return new(no + 15, new ItemStack(HomeIds.RailingId(HomeIds.IronRailing), 8), [ItemIds.IronPlate, nails, nails, nails], ToolKind.Hammer) { Shape = "_#T/###" };

        // Trageseile: das dünne aus zwei Seilen, das mittlere aus zwei dünnen, das dicke aus drei
        no = FirstRecipe + 230;
        yield return new(no, new ItemStack(HomeIds.Rope, 2), [ItemIds.Rope, ItemIds.Rope, ItemIds.Resin]) { Shape = "#/#/#" };
        yield return new(no + 1, new ItemStack(HomeIds.Rope + 1, 1), [HomeIds.Rope, HomeIds.Rope]) { Shape = "#/#" };
        yield return new(no + 2, new ItemStack(HomeIds.Rope + 2, 1), [HomeIds.Rope, HomeIds.Rope, HomeIds.Rope]) { Shape = "#/#/#" };

        foreach (var r in HomeShields.Recipes(FirstRecipe + 300)) yield return r;
    }

    // ---------------- Formen ----------------

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.HomeBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => HomeShields.Is(id) ? null : Models.HomeItem(id); // Schilde zeichnet Models.Shield

    // ---------------- Rechtsklick ----------------

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.HomeUse(player, pos, block, sneak);
}
