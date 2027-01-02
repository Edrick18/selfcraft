using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;
using T = Selfcraft.Core.Content.DyeingTiles;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Dyeing (38): Färben mit Pflanzen in Kessel und Waidküpe, Wäscheleine, Seide vom Maulbeerbaum bis zum Kleid, Seife aus Lauge und Fett. Kennungen in
/// <see cref="DyeingIds"/>, Zahlen in <see cref="DyeKettle"/>, <see cref="WoadVat"/>, <see cref="WashLine"/>, <see cref="Silkworms"/> und <see cref="SoapWorks"/>.
/// </summary>
public sealed partial class DyeingPack : ContentPack
{
    public override ContentId Id => ContentId.Dyeing;

    public override ushort FirstItem => DyeingIds.FirstItem;
    public override ushort FirstBlock => DyeingIds.First;
    public override int FirstRecipe => DyeingIds.FirstRecipe;
    public override int FirstProbe => DyeingIds.FirstProbe;
    public override int ItemSpan => DyeingIds.EndItem - DyeingIds.FirstItem;
    public override int BlockSpan => DyeingIds.End - DyeingIds.First;
    public override int RecipeSpan => DyeingIds.RecipeCount;

    public override int TileCount => T.Count;
    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => T.Texel(index, x, y);

    // ---------------- Gegenstände ----------------

    public override IEnumerable<ItemDef> Items()
    {
        int orchard = ContentPacks.Of(ContentId.Orchard).FirstTile;
        var mulberry = FruitTrees.Of(FruitKind.Mulberry);
        yield return new(DyeingIds.MadderSeeds, "madder_seeds", "Krappsamen", T.Tile(T.MadderRoot));
        yield return new(DyeingIds.Madder, "madder_root", "Krappwurzel", T.Tile(T.MadderRoot));
        yield return new(DyeingIds.WoadSeeds, "woad_seeds", "Waidsamen", T.Tile(T.Husk));
        yield return new(DyeingIds.WoadLeaves, "woad_leaves", "Waidblätter", T.Tile(T.WoadLeaf));
        yield return new(DyeingIds.WeldSeeds, "weld_seeds", "Wausamen", T.Tile(T.Husk));
        yield return new(DyeingIds.Weld, "weld", "Wau", T.Tile(T.WeldSpike));
        yield return new(DyeingIds.WalnutHusk, "walnut_husk", "Walnussschalen", T.Tile(T.Husk));
        yield return new(DyeingIds.OnionSkin, "onion_skin", "Zwiebelschalen", T.Tile(T.OnionSkin));
        yield return new(DyeingIds.WoadBall, "woad_ball", "Waidkugel", T.Tile(T.WoadBall));
        yield return new(DyeingIds.MulberryLeaves, "mulberry_leaf_pick", "Maulbeerblätter", orchard + OrchardArt.Leaf(FruitKind.Mulberry, 0));
        yield return new(DyeingIds.SilkEggs, "silkworm_eggs", "Seidenspinnereier", T.Tile(T.Eggs));
        yield return new(DyeingIds.Cocoon, "silk_cocoon", "Seidenkokon", T.Tile(T.Cocoon));
        yield return new(DyeingIds.RawSilk, "raw_silk", "Rohseide", T.Thread(0));
        yield return new(DyeingIds.SilkThread, "silk_thread", "Seidenfaden", T.Thread(0));
        yield return new(DyeingIds.SilkCloth, "silk_cloth", "Seidenstoff", T.Silk(0));
        yield return new(DyeingIds.MulberryFruit, mulberry.Key, mulberry.Fruit, orchard + OrchardArt.Skin(FruitKind.Mulberry), new FoodInfo(mulberry.Satiety, FoodGroup.Fruit));
        yield return new(DyeingIds.MulberryCutting, mulberry.Key + "_cutting", mulberry.Cutting, orchard + OrchardArt.Leaf(FruitKind.Mulberry, 0));
        yield return new(DyeingIds.Lye, "lye_liquid", "Lauge (Liter)", T.Tile(T.Lye));
        yield return new(DyeingIds.BucketLye, "bucket_lye", "Eimer mit Lauge", T.Tile(T.Lye));
        yield return new(DyeingIds.Soda, "soda", "Soda", T.Tile(T.Soda));
        yield return new(DyeingIds.SoapMass, "soap_mass_liquid", "Seifenmasse (Liter)", T.Tile(T.SoapMass));
        yield return new(DyeingIds.BucketSoap, "bucket_soap_mass", "Eimer mit Seifenmasse", T.Tile(T.SoapMass));
        for (int s = 0; s < DyeingIds.Scents; s++)
        {
            var scent = SoapWorks.Scents[s];
            yield return new((ushort)(DyeingIds.FreshSoap + s), $"soap_fresh_{scent.Key}", $"Frische {scent.Name}", T.Tile(T.Soap + s));
            yield return new((ushort)(DyeingIds.Soap + s), $"soap_{scent.Key}", scent.Name, T.Tile(T.Soap + s), Tool: new(ToolKind.None, 1, SoapWorks.Washes, ItemRegistry.FistDamage));
        }
        for (int i = 0; i < DyeingIds.ShadeLinens; i++)
        {
            var d = (Dye)(Dyes.Count + 1 + i);
            yield return new((ushort)(DyeingIds.ShadeLinen + i), $"linen_{Shades.Key(d)}", $"{Shades.Adjective(d)}es Leinen", T.Tile(T.Airing));
        }
        yield return new(DyeingIds.Parachute, "silk_parachute", "Fallschirm aus Seide", T.Silk(0));
    }

    // ---------------- Blöcke ----------------

    private static BlockDef Piece(int id, string key, string name, int drop, float hardness, int tile, (byte, byte, byte, byte, byte, byte) box, BlockMaterial material, RenderKind render = RenderKind.Model) =>
        new((ushort)id, key, name, render, false, hardness, (ushort)drop, tile, tile, tile) { Material = material, Box = box };

    private static (byte, byte, byte, byte, byte, byte) Turned(int facing, int x0, int y0, int z0, int x1, int y1, int z1)
    {
        var (ax, az, bx, bz) = Anvils.TurnRect(facing, x0, z0, x1, z1);
        return ((byte)ax, (byte)y0, (byte)az, (byte)bx, (byte)y1, (byte)bz);
    }

    private static string State(int n) => n == 0 ? "" : $"_{n}";

    public override IEnumerable<BlockDef> Blocks()
    {
        const BlockMaterial wood = BlockMaterial.Wood, stone = BlockMaterial.Stone;
        int oak = Clutter.Tile(Clutter.TileOak), copper = Clutter.Tile(Clutter.TileCopper), rope = Clutter.Tile(Clutter.TileRope), dark = Clutter.Tile(Clutter.TileDark);
        foreach (var tree in OrchardPack.TreeBlocks([FruitTrees.Of(FruitKind.Mulberry)], ContentPacks.Of(ContentId.Orchard).FirstTile)) yield return tree;
        foreach (var (first, key, name, row) in ((ushort, string, string, int)[])
                 [(DyeingIds.Madder0, "madder", "Krapp", 0), (DyeingIds.Woad0, "woad_crop", "Waid", 1), (DyeingIds.Weld0, "weld_crop", "Wau", 2)])
            for (int s = 0; s < DyeingIds.Stages; s++)
            {
                int tile = T.Tile(T.Crops + row * DyeingIds.Stages + s);
                yield return new BlockDef((ushort)(first + s), $"{key}_plant_{s}", s == DyeingIds.Stages - 1 ? $"{name} (reif)" : name, RenderKind.Plant, false, 0.05f, BlockIds.Air, tile, tile, tile)
                    { NeedsSupport = true, Material = BlockMaterial.Plant, ItemTile = tile };
            }
        for (int f = 0; f < 4; f++)
            yield return Piece(DyeingIds.Kettle + f, $"dye_kettle{State(f)}", "Färbekessel", DyeingIds.Kettle, 1, copper, (1, 0, 1, 15, 12, 15), stone) with { Interactable = true };
        yield return Piece(DyeingIds.Vat, "woad_vat", "Waidküpe", DyeingIds.Vat, 1, oak, (1, 0, 1, 15, 13, 15), wood) with { Interactable = true, NeedsSupport = true };
        for (int n = 0; n < 8; n++)
            yield return Piece(DyeingIds.Line + n, $"wash_line{State(n)}", "Wäscheleine", DyeingIds.Line, 0.3f, rope, (n & 1) == 0 ? ((byte)0, (byte)8, (byte)6, (byte)16, (byte)16, (byte)10) : ((byte)6, (byte)8, (byte)0, (byte)10, (byte)16, (byte)16), wood)
                with { Interactable = true, NeedsSupport = true };
        for (int f = 0; f < 4; f++)
            yield return Piece(DyeingIds.Tray + f, $"silkworm_rack{State(f)}", "Raupengestell", DyeingIds.Tray, 0.6f, oak, Turned(f, 1, 0, 2, 15, 15, 14), wood) with { Interactable = true, NeedsSupport = true };
        for (int f = 0; f < 4; f++)
            yield return Piece(DyeingIds.Reel + f, $"silk_reel{State(f)}", "Seidenhaspel", DyeingIds.Reel, 0.8f, dark, Turned(f, 1, 0, 1, 15, 16, 15), wood) with { Interactable = true, NeedsSupport = true };
        for (int f = 0; f < 4; f++)
            yield return Piece(DyeingIds.Mould + f, $"soap_mould{State(f)}", "Seifenform", DyeingIds.Mould, 0.4f, oak, Turned(f, 1, 0, 3, 15, 5, 13), wood) with { Interactable = true, NeedsSupport = true };
        // Seide im Haus: dieselben Stücke wie aus Leinen (Paket Homeware), nur glänzend
        for (int h = 0; h < DyeingIds.Hues; h++)
        {
            string key = h == 0 ? "silk" : $"silk_{Dyes.Key((Dye)(h - 1))}", curtain = h == 0 ? "Seidenvorhang" : $"{Dyes.Adjective((Dye)(h - 1))}er Seidenvorhang", cushion = h == 0 ? "Seidenkissen" : $"{Dyes.Adjective((Dye)(h - 1))}es Seidenkissen";
            int tile = T.Silk((byte)h);
            for (int n = 0; n < 8; n++)
            {
                ushort id = (ushort)(DyeingIds.Curtain + h * 8 + n);
                bool open = (n & 4) != 0;
                yield return Piece(id, $"curtain_{key}{(open ? "_open" : "")}{State(n & 3)}", curtain, DyeingIds.Curtain + h * 8, 0.3f, tile, Turned(n & 3, 0, 0, 0, 16, 16, 3), BlockMaterial.Plant, RenderKind.Pipe) with { Interactable = true };
            }
            yield return Piece(DyeingIds.Cushion + h, $"cushion_{key}", cushion, DyeingIds.Cushion + h, 0.3f, tile, (2, 0, 2, 14, 4, 14), BlockMaterial.Plant) with { Interactable = true, NeedsSupport = true };
        }
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => DyeingIds.IsMulberry(id) ? OrchardModels.Block(id, ContentPacks.Of(ContentId.Orchard).FirstTile) : DyeingIds.IsCushion(id) ? Models.HomeBlock(id) : Models.DyeingBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => DyeingIds.IsItem(id) ? Models.DyeingThing(id) : null;

    // ---------------- Stapel ----------------

    private static IEnumerable<ushort> Kinds(int first, int count, int step = 1) => Enumerable.Range(0, count).Select(i => (ushort)(first + i * step));

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [DyeingIds.BucketLye, DyeingIds.BucketSoap, DyeingIds.Parachute, .. Kinds(DyeingIds.Soap, DyeingIds.Scents)]),
        (8, [DyeingIds.Kettle, DyeingIds.Vat, DyeingIds.Tray, DyeingIds.Reel]),
        (16, [DyeingIds.Mould, DyeingIds.SilkEggs, .. Kinds(DyeingIds.FreshSoap, DyeingIds.Scents)]),
        (32, [DyeingIds.Line, DyeingIds.WoadBall, DyeingIds.RawSilk, DyeingIds.SilkThread, DyeingIds.SilkCloth, .. Kinds(DyeingIds.ShadeLinen, DyeingIds.ShadeLinens), .. Kinds(DyeingIds.Curtain, DyeingIds.Hues, 8),
            .. Kinds(DyeingIds.Cushion, DyeingIds.Hues)]),
    ];

    public override IEnumerable<ushort> WholeStacks() =>
        [DyeingIds.Madder, DyeingIds.WoadLeaves, DyeingIds.Weld, DyeingIds.WalnutHusk, DyeingIds.OnionSkin, DyeingIds.MulberryLeaves, DyeingIds.Cocoon, DyeingIds.MulberryFruit, DyeingIds.MulberryCutting, DyeingIds.Soda];

    /// <summary>Blätter welken, die Maulbeeren verderben wie anderes Obst. Getrocknetes und Kokons halten.</summary>
    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => id == DyeingIds.MulberryLeaves ? (240, 72, 0) : OrchardItems.Perish(id);

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        static ushort Good(char c) => c switch
        {
            'C' => ItemIds.CopperPlate, 'b' => Grid.AnyBoard, 's' => ItemIds.Stick, 'Z' => ItemIds.Cordage, 'N' => Grid.AnyNails, 'W' => DyeingIds.WoadLeaves, 'o' => ItemIds.Onion, 'w' => ItemIds.Walnut,
            'S' => DyeingIds.SilkCloth, 'Y' => DyeingIds.SilkThread, 'f' => ItemIds.Feather, 'L' => ItemIds.Leather, 'c' => DyeingIds.Cocoon, 'M' => ItemIds.Rope,
            _ => throw new InvalidOperationException($"Färberei: Zutat {c}"),
        };
        Recipe R(int n, int item, int count, string lay, ToolKind tool = ToolKind.None, params ToolKind[] more) =>
            WoolRecipes.Laid(FirstRecipe + n, new ItemStack((ushort)item, count), lay, Good, tool, more);

        // Geräte
        yield return R(0, DyeingIds.Kettle, 1, "CTC/C_C/CCC", ToolKind.Hammer);
        yield return R(1, DyeingIds.Vat, 1, "bTb/ZbZ/bbb", ToolKind.Axe);
        yield return R(2, DyeingIds.Line, 4, "sZs/sZs");
        yield return R(3, DyeingIds.Tray, 1, "sbs/ZbZ/sbs");
        yield return R(4, DyeingIds.Reel, 1, "sbs/bsb/bNb");
        yield return R(5, DyeingIds.Mould, 1, "b_b/bNb");

        // Färbepflanzen zurichten
        yield return R(10, DyeingIds.WoadBall, 1, "W3/");
        yield return R(11, DyeingIds.OnionSkin, 2, "To/", ToolKind.Knife);
        yield return R(12, DyeingIds.WalnutHusk, 2, "Tw/", ToolKind.Knife);

        // Seide im Haus; welche Farbe sie bekommt, sagt der Stoff im Raster (Tinted)
        yield return R(20, DyeingIds.Curtain, 4, "sss/S_S");
        yield return R(21, DyeingIds.Cushion, 2, "S/f6/S");
        yield return R(22, DyeingIds.Parachute, 1, "SSS/SSS/ZLZ");
    }

    /// <summary>Vorhang und Kissen aus Seide haben je Farbe eine eigene Kennung: die Farbe, die am häufigsten im Raster liegt. Null: kein Seidenstück.</summary>
    public static ItemStack? Tinted(ItemStack output, ReadOnlySpan<ItemStack> grid)
    {
        bool curtain = DyeingIds.IsCurtain(output.Id);
        if (output.IsEmpty || !curtain && !DyeingIds.IsCushion(output.Id)) return null;
        Span<int> count = stackalloc int[DyeingIds.Hues];
        int best = 0;
        foreach (var s in grid)
            if (!s.IsEmpty && s.Id == DyeingIds.SilkCloth && s.Hue < DyeingIds.Hues && ++count[s.Hue] > (best == s.Hue ? 0 : count[best])) best = s.Hue;
        return output with { Id = (ushort)(curtain ? DyeingIds.Curtain + best * 8 : DyeingIds.Cushion + best) };
    }

    // ---------------- Verfahren für Rezeptseiten ----------------

    public override IEnumerable<ProcessRecipe> Processes()
    {
        const string kettle = "Färbekessel";
        foreach (var p in DyeKettle.Plants)
            yield return new(DyeingIds.KettleKind, ItemIds.Linen, DyeingIds.LinenOf(p.Steps[^1]), 4, 4, Extra: p.Item, ExtraCount: DyeKettle.MostMatter, Place: kettle, Deed: "färben",
                Note: $"{string.Join(", dann ", p.Steps.Select(d => Dyes.Noun(d)))}. {(p.NeedsAlum ? "Ab dem zweiten Ton mit Alaun." : "Ohne Beize.")}");
        yield return new(DyeingIds.VatKind, ItemIds.Linen, DyeingIds.LinenOf(Shades.DarkBlue), 4, 4, Extra: DyeingIds.WoadBall, ExtraCount: WoadVat.BallsNeeded, Place: "Waidküpe", Deed: "färben",
            Note: "Mit Lauge ansetzen und gären lassen; jedes Eintauchen macht das Blau tiefer.");
        yield return new(DyeingIds.TrayKind, DyeingIds.MulberryLeaves, DyeingIds.Cocoon, Silkworms.LeavesInAll, Silkworms.PerClutch, Needs: DyeingIds.SilkEggs, Place: "Raupengestell", Deed: "Seidenraupen füttern",
            Note: "Bleiben die Kokons liegen, schlüpfen Falter und legen neue Eier.");
        yield return new(DyeingIds.ReelKind, DyeingIds.Cocoon, DyeingIds.RawSilk, Silkworms.PerSkein, 1, Needs: DyeingIds.Kettle, Place: "Seidenhaspel", Deed: "abhaspeln",
            Note: "Die Kokons liegen im heißen Wasser eines Färbekessels daneben. Rechte Taste halten.");
        for (int s = 0; s < DyeingIds.Scents; s++)
            yield return new(DyeingIds.KettleKind, ItemIds.Tallow, (ushort)(DyeingIds.FreshSoap + s), DyeKettle.FatPerKettle, SoapWorks.Bars, Needs: DyeingIds.Mould, Extra: SoapWorks.Scents[s].Herb,
                ExtraCount: s == 0 ? 0 : SoapWorks.HerbsPerKettle, Place: kettle, Deed: "Seife sieden", Note: $"In {DyeKettle.Liters} l Lauge sieden, in die Seifenform gießen, schneiden und reifen lassen.");
        for (int s = 0; s < DyeingIds.Scents; s++)
            yield return new(DyeingIds.MouldKind, (ushort)(DyeingIds.FreshSoap + s), (ushort)(DyeingIds.Soap + s), Place: "Seifenform", Deed: "reifen", Note: $"{SoapWorks.RipeHours / 24:0} Tage, in der Form oder am Trockengestell.");
    }

    // ---------------- Server ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind == SoapMsg.Number ? SoapMsg.Read(r) : null;

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        if (msg is SoapMsg soap) server.WashWithSoap(player, soap.At);
    }

    public override void Tick(GameServer server) => server.DyeingTick();

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.DyeingUse(player, pos, block, sneak);
}
