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
/// Paket Kiln (37): Töpferscheibe und Glasbläserei. Kennungen in <see cref="KilnIds"/>, Regeln in <see cref="PotteryWheel"/> und <see cref="Glassworks"/>, Formen in
/// Models.Kilnware.cs. Beides ergänzt, was es gibt: Ton lässt sich weiter von Hand formen, Glas weiter im Tiegel gießen.
/// </summary>
public sealed partial class KilnPack : ContentPack
{
    public override ContentId Id => ContentId.Kiln;

    public override ushort FirstItem => KilnIds.FirstItem;
    public override ushort FirstBlock => KilnIds.First;
    public override int FirstRecipe => KilnIds.FirstRecipe;
    public override int FirstProbe => KilnIds.FirstProbe;
    public override int ItemSpan => KilnIds.EndItem - KilnIds.FirstItem;
    public override int BlockSpan => KilnIds.End - KilnIds.First;
    public override int RecipeSpan => KilnIds.Recipes;

    /// <summary>So oft brennt eine Holzform beim Blasen durch; die eiserne hält ewig.</summary>
    public const double MoldBurns = 0.04;

    // ---------------- Dinge ----------------

    private static readonly (WareForm Form, string Key, string Name, string Raw)[] Wares =
    [
        (WareForm.BellyVase, "belly_vase", "Bauchige Vase", "Ungebrannte bauchige Vase"), (WareForm.SlimVase, "slim_vase", "Schlanke Vase", "Ungebrannte schlanke Vase"),
        (WareForm.SmallAmphora, "handled_amphora", "Henkelamphore", "Ungebrannte Henkelamphore"), (WareForm.WineJug, "wine_jug", "Weinkrug", "Ungebrannter Weinkrug"),
        (WareForm.Plate, "clay_plate", "Tonteller", "Ungebrannter Tonteller"),
    ];

    private static readonly (string Key, string Name)[] MoldNames = [("bottle", "Flasche"), ("jar", "Einmachglas"), ("tumbler", "Trinkglas"), ("chimney", "Lampenglas"), ("jug", "Glaskrug")];

    public override IEnumerable<ItemDef> Items()
    {
        int clear = GlassworksTiles.WallOf(0);
        yield return new(KilnIds.Pipe, "blowpipe", "Glasmacherpfeife", LeisureTiles.Tile(LeisureTiles.Iron));
        yield return new(KilnIds.LoadedPipe, "loaded_blowpipe", "Glasmacherpfeife mit Glas", LeisureTiles.Tile(LeisureTiles.Iron));
        yield return new(KilnIds.Cullet, "glass_cullet", "Glasscherben", clear);
        yield return new(KilnIds.Bottle, "glass_bottle", "Glasflasche", clear);
        yield return new(KilnIds.Tumbler, "glass_tumbler", "Trinkglas", clear);
        yield return new(KilnIds.Jug, "glass_jug", "Glaskrug", clear);
        yield return new(KilnIds.Chimney, "lamp_glass", "Lampenglas", clear);
        yield return new(KilnIds.Ball, "glass_ball", "Glaskugel", clear);
        foreach (var w in Wares) yield return new(KilnIds.RawWare(w.Form), "raw_" + w.Key, w.Raw, BlockRegistry.TileClay);
    }

    public override IEnumerable<BlockDef> Blocks()
    {
        foreach (var k in KilnIds.Kinds)
            for (int n = 0; n < k.High * 4; n++)
            {
                ushort id = (ushort)(k.First + n);
                bool wood = k.Part is KilnPart.BronzeWheel or KilnPart.BeltWheel, brick = KilnIds.Burns(id);
                int tile = brick ? BlockRegistry.TileOvBrick : wood ? BlockRegistry.TilePlanks : k.Part == KilnPart.Marver ? GlassworksTiles.Tile(GlassworksTiles.Marble) : LeisureTiles.Tile(LeisureTiles.Iron);
                yield return new BlockDef(id, n == 0 ? k.Key : $"{k.Key}_{n}", k.Name, RenderKind.Model, false, brick ? 2 : wood ? 1 : 1.5f, KilnIds.Item(k.Part switch
                {
                    KilnPart.GlassFurnaceLit => KilnPart.GlassFurnace, KilnPart.LehrLit => KilnPart.Lehr, _ => k.Part,
                }), tile, tile, tile)
                {
                    Material = wood ? BlockMaterial.Wood : BlockMaterial.Stone, Interactable = true, LightEmission = k.Part == KilnPart.GlassFurnaceLit ? (byte)13 : k.Part == KilnPart.LehrLit ? (byte)9 : (byte)0,
                    Box = k.Part switch
                    {
                        KilnPart.GlassFurnace or KilnPart.GlassFurnaceLit => (1, 0, 1, 15, 16, 15),
                        KilnPart.Marver => (1, 0, 1, 15, 13, 15),
                        KilnPart.Lehr or KilnPart.LehrLit => (1, 0, 1, 15, 16, 15),
                        _ => (1, 0, 1, 15, 12, 15),
                    },
                };
            }
        for (int i = 0; i < 2 * KilnIds.Molded.Length; i++)
        {
            bool iron = i >= KilnIds.Molded.Length;
            var (key, name) = MoldNames[i % KilnIds.Molded.Length];
            int tile = iron ? LeisureTiles.Tile(LeisureTiles.Iron) : Clutter.Tile(Clutter.TileDark);
            ushort id = (ushort)(KilnIds.MoldFirst + i);
            yield return new BlockDef(id, $"{(iron ? "iron" : "wooden")}_{key}_mold", $"{(iron ? "Eiserne" : "Hölzerne")} Blasform ({name})", RenderKind.Model, false, iron ? 1 : 0.5f, id, tile, tile, tile)
            {
                Material = iron ? BlockMaterial.Stone : BlockMaterial.Wood, NeedsSupport = true, Box = (2, 0, 2, 14, KilnIds.MoldForm(id) switch { BlownForm.Tumbler => (byte)8, BlownForm.Bottle => (byte)14, _ => (byte)11 }, 14),
            };
        }
        foreach (var w in Wares)
            for (int hue = 0; hue < Clays.Hues; hue++)
            {
                ushort id = KilnIds.Ware(w.Form, hue);
                var f = PotteryWheel.Forms[PotteryWheel.FormOf(KilnIds.RawWare(w.Form))];
                int tile = WareTiles.Clay(BlockRegistry.TileFiredClay, hue), r = (int)System.Math.Ceiling(f.Widest);
                yield return new BlockDef(id, hue == 0 ? w.Key : $"{w.Key}_{Clays.Colors[hue].Key}", hue == 0 ? w.Name : $"{w.Name} ({Clays.Colors[hue].Name})", RenderKind.Model, false, 0.3f, id, tile, tile, tile)
                {
                    Material = BlockMaterial.None, NeedsSupport = true, Interactable = KilnIds.HoldsFlowers(id), Box = ((byte)(8 - r), 0, (byte)(8 - r), (byte)(8 + r), (byte)System.Math.Ceiling(f.Height), (byte)(8 + r)),
                };
            }
        for (int c = 0; c < KilnIds.Colors; c++)
        {
            int tile = GlassworksTiles.WallOf(c);
            ushort id = (ushort)(KilnIds.VaseFirst + c);
            yield return new BlockDef(id, c == 0 ? "glass_vase" : $"glass_vase_{Dyes.Key((Dye)(c - 1))}", c == 0 ? "Glasvase" : $"Glasvase ({Glassworks.ColorName(c)})", RenderKind.Model, false, 0.2f, id, tile, tile, tile)
            {
                Material = BlockMaterial.None, NeedsSupport = true, Interactable = true, Box = (4, 0, 4, 12, 13, 12),
            };
        }
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [KilnIds.Pipe, KilnIds.LoadedPipe, KilnIds.Item(KilnPart.GlassFurnace), KilnIds.Item(KilnPart.BronzeWheel), KilnIds.Item(KilnPart.IronWheel), KilnIds.Item(KilnPart.BeltWheel), KilnIds.Item(KilnPart.MotorWheel)]),
        (4, [KilnIds.Item(KilnPart.Marver), KilnIds.Item(KilnPart.Lehr), .. Enumerable.Range(0, 2 * KilnIds.Molded.Length).Select(i => (ushort)(KilnIds.MoldFirst + i))]),
        (8, [KilnIds.Bottle, KilnIds.Tumbler, KilnIds.Jug, KilnIds.Chimney, KilnIds.Ball, .. Enumerable.Range(0, KilnIds.Colors).Select(i => (ushort)(KilnIds.VaseFirst + i)),
            .. Enumerable.Range(0, KilnIds.WareForms).Select(i => (ushort)(KilnIds.RawWareFirst + i)), .. Enumerable.Range(0, KilnIds.WareEnd - KilnIds.WareFirst).Select(i => (ushort)(KilnIds.WareFirst + i))]),
    ];

    public override IEnumerable<ushort> WholeStacks() => [KilnIds.Cullet]; // wie Glasgemenge

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        const ushort board = Grid.AnyBoard, log = Grid.AnyLog, gear = Grid.AnyGear, nails = Grid.AnyNails, brick = ItemIds.Brick, fire = ItemIds.FireBrick, iron = ItemIds.IronPlate, bronze = ItemIds.BronzePlate;
        static Recipe R(int n, ItemStack output, string shape, ToolKind tool, params (ushort Item, int Count)[] parts) =>
            new(KilnIds.FirstRecipe + n, output, [.. parts.Select(p => p.Item)], tool) { Shape = shape, Amounts = parts.All(p => p.Count == 1) ? null : [.. parts.Select(p => p.Count)] };
        static ItemStack One(ushort id, int count = 1) => new(id, count);

        // Scheiben: jede spätere entsteht aus der vorigen oder aus neuem Material
        yield return R(0, One(KilnIds.Item(KilnPart.BronzeWheel)), "_#T/###/#_#", ToolKind.Hammer, (bronze, 1), (board, 4), (log, 1), (board, 4), (board, 2), (board, 2));
        yield return R(1, One(KilnIds.Item(KilnPart.IronWheel)), "_#T/###/#_#", ToolKind.Hammer, (iron, 1), (iron, 2), (ItemIds.BronzePlate, 1), (iron, 2), (nails, 2), (nails, 2));
        yield return R(2, One(KilnIds.Item(KilnPart.BeltWheel)), "_#_/###/_#_", ToolKind.None, (ItemIds.Leather, 2), (BlockIds.Axle, 1), (KilnIds.Item(KilnPart.BronzeWheel), 1), (gear, 2), (iron, 2));
        yield return R(3, One(KilnIds.Item(KilnPart.BeltWheel)), "_#_/###/_#_", ToolKind.None, (ItemIds.Leather, 2), (BlockIds.Axle, 1), (KilnIds.Item(KilnPart.IronWheel), 1), (gear, 2), (board, 4));
        yield return R(4, One(KilnIds.Item(KilnPart.MotorWheel)), "_#_/###/_#_", ToolKind.None, (ItemIds.SteelPlate, 2), (ItemIds.SteelPlate, 1), (BlockIds.ElectricMotor, 1), (ItemIds.SteelPlate, 1), (ItemIds.CopperWire, 2));

        // Glashütte
        yield return R(10, One(KilnIds.Item(KilnPart.GlassFurnace)), "###/#_#/###", ToolKind.None, (brick, 6), (fire, 2), (brick, 6), (fire, 2), (fire, 2), (brick, 6), (iron, 1), (brick, 6));
        yield return R(11, One(KilnIds.Item(KilnPart.Lehr)), "###/#_#/###", ToolKind.None, (brick, 3), (fire, 1), (brick, 3), (brick, 2), (brick, 2), (fire, 1), (iron, 1), (fire, 1));
        yield return R(12, One(KilnIds.Item(KilnPart.Marver)), "#T/#_", ToolKind.Hammer, (Masonry.Polished(Array.IndexOf(Rocks.All, Rocks.Marble)), 1), (iron, 2)) with { Exact = true };
        yield return R(13, Glassworks.Empty(BlownForm.Bottle), "__#/T#_/#__", ToolKind.Hammer, (iron, 1), (iron, 1), (ItemIds.Stick, 1));

        // Blasformen: aus Holz geschnitzt, später aus Eisen
        string[] cuts = ["#T/#_", "##T", "#T", "#/#/T", "##/_T"];
        for (int i = 0; i < KilnIds.Molded.Length; i++)
        {
            int n = cuts[i].Count(c => c == '#');
            yield return R(20 + i, One(KilnIds.Mold(KilnIds.Molded[i], false)), cuts[i], ToolKind.Chisel, [.. Enumerable.Repeat(((ushort)log, 1), n)]);
            yield return R(30 + i, One(KilnIds.Mold(KilnIds.Molded[i], true)), "##T", ToolKind.Hammer, (KilnIds.Mold(KilnIds.Molded[i], false), 1), (iron, 2));
        }

        // Geblasenes statt Scheiben oder Quarz: neue Wege zu Stücken, die es schon gibt
        ushort candle = Lamps.ByKey("candle").First, wire = ItemIds.CopperWire;
        static ushort Lamp(string key) => Lamps.ByKey(key).First;
        yield return R(40, One(HouseIds.Make(HousePart.Crockery, 3), 4), "##/##", ToolKind.None, (KilnIds.Tumbler, 1), (KilnIds.Tumbler, 1), (KilnIds.Tumbler, 1), (KilnIds.Tumbler, 1));
        yield return R(41, One(HouseIds.Make(HousePart.Crockery, 4), 1), "#/#", ToolKind.None, (KilnIds.Bottle, 1), (KilnIds.Tumbler, 1));
        yield return R(42, One(Lamp("iron_lantern")), "#/#/#", ToolKind.None, (iron, 1), (KilnIds.Chimney, 1), (candle, 1));
        yield return R(43, One(Lamp("clockwork_lamp")), "_#_/###/_#_", ToolKind.None, (KilnIds.Chimney, 1), (gear, 2), (candle, 2), (wire, 2), (bronze, 2));
        yield return R(44, One(Lamp("miner_lamp")), "#/#/#", ToolKind.None, (KilnIds.Chimney, 1), (candle, 2), (ItemIds.SteelPlate, 1));
        yield return R(45, One(ElectricLamps.Kinds[0].First, 2), "#/#/#", ToolKind.None, (KilnIds.Ball, 1), (wire, 1), (ItemIds.CopperPlate, 1));
    }

    public override IEnumerable<ProcessRecipe> Processes()
    {
        ushort wheel = KilnIds.Item(KilnPart.BronzeWheel);
        foreach (var f in PotteryWheel.Forms)
            yield return new ProcessRecipe(KilnIds.WheelKind, ItemIds.ClayBall, f.Raw, PotteryWheel.Clay(f), Place: "Töpferscheibe", Deed: "drehen", Note: "Mit Ton in der Hand anklicken, die Form wählen und die rechte Taste halten.");
        foreach (var form in Glassworks.Forms)
            yield return new ProcessRecipe(KilnIds.LehrKind, ItemIds.GlassBatch, KilnIds.Piece(form, 0).Id, Glassworks.Gathers(form), Needs: KilnIds.Pipe, Place: "Kühlofen", Deed: "Glas blasen",
                Note: "Mit der Glasmacherpfeife am Glasmacherofen aufnehmen, formen und im Kühlofen kühlen.");
        for (int c = 1; c < KilnIds.Colors; c++)
            yield return new ProcessRecipe(KilnIds.LehrKind, ItemIds.GlassBatch, (ushort)(KilnIds.VaseFirst + c), Glassworks.Gathers(BlownForm.Vase), Needs: KilnIds.Pipe, Place: "Kühlofen", Deed: "Glas blasen",
                Note: $"Wie die klare Glasvase, aus gefärbtem Glas im Hafen: {ItemRegistry.Get(ItemIds.DyeOf((Dye)(c - 1))).Name}.");
    }

    // ---------------- Formen und Verhalten ----------------

    /// <summary>Wie es klingt, darauf zu treten, es zu setzen und abzubauen.</summary>
    internal static SoundGround GroundOf(ushort id) => KilnIds.IsGlassVase(id) ? SoundGround.Glass
        : KilnIds.IsMold(id) ? KilnIds.IsIronMold(id) ? SoundGround.Metal : SoundGround.Wood
        : KilnIds.IsPart(id, KilnPart.BronzeWheel) || KilnIds.IsPart(id, KilnPart.BeltWheel) ? SoundGround.Wood
        : KilnIds.IsWheel(id) ? SoundGround.Metal : SoundGround.Stone;

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.KilnBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => KilnIds.IsItem(id) ? Models.KilnForm(new ItemStack(id, 1, id == KilnIds.LoadedPipe ? 1100 : 0, id == KilnIds.LoadedPipe ? 3 << 4 : 0)) : null;

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        WheelFormMsg.Number => WheelFormMsg.Read(r), GlassHandMsg.Number => GlassHandMsg.Read(r), PipeFormMsg.Number => PipeFormMsg.Read(r), _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        switch (msg)
        {
            case WheelFormMsg m: server.StartWheel(player, m.Pos, m.Form); break;
            case GlassHandMsg m: server.GlassByHand(player, m.Finish, m.At); break;
            case PipeFormMsg m: server.ChoosePipeForm(player, m.Form); break;
        }
    }

    public override void Tick(GameServer server) => server.KilnTick();

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.UseKiln(player, pos, block, sneak);

    public override void PlayerLeaves(GameServer server, int player) => server.ForgetGlass(player);
}
