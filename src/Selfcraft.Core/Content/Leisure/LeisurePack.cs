using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;
using T = Selfcraft.Core.Content.LeisureTiles;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Leisure (36): Springbrunnen aus Teilen, Glasbecken für Fische und Kleintiere, Schneemann und Eisfiguren, Feuerwerk, dazu Sonnenuhr, Windspiel und Vogelbad.
/// Kennungen in <see cref="LeisureIds"/>, Zahlen in <see cref="LeisureRules"/>, <see cref="Snowmen"/> und <see cref="Fireworks"/>.
/// </summary>
public sealed partial class LeisurePack : ContentPack
{
    public override ContentId Id => ContentId.Leisure;

    public override ushort FirstItem => LeisureIds.FirstItem;
    public override ushort FirstBlock => LeisureIds.First;
    public override int FirstRecipe => LeisureIds.FirstRecipe;
    public override int FirstProbe => LeisureIds.FirstProbe;
    public override int ItemSpan => LeisureIds.EndItem - LeisureIds.FirstItem;
    public override int BlockSpan => LeisureIds.End - LeisureIds.First;
    public override int RecipeSpan => LeisureIds.RecipeCount;

    // ---------------- Gegenstände ----------------

    public override IEnumerable<ItemDef> Items() =>
    [
        .. Enumerable.Range(0, LeisureIds.Colors).Select(c => new ItemDef((ushort)(LeisureIds.Star + c), $"firework_star_{Fireworks.Colors[c].Key}", $"Sternsatz, {Fireworks.Colors[c].Name.ToLowerInvariant()}", T.Tile(T.Wrap + c))),
        new(LeisureIds.Paper, "rag_paper", "Büttenpapier", T.Tile(T.Paper)),
        new(LeisureIds.Tube, "paper_tube", "Papierhülsen", T.Tile(T.Paper)),
        new(LeisureIds.LiveFrog, "live_frog", "Lebender Frosch", T.Tile(T.Frog)),
        new(LeisureIds.LiveCrayfish, "live_crayfish", "Lebender Flusskrebs", T.Tile(T.Crayfish)),
        new(LeisureIds.LiveCrab, "live_crab", "Lebende Strandkrabbe", T.Tile(T.Crab)),
        new(LeisureIds.TankChest, "tank_chest", "Kleine Schatztruhe", Clutter.Tile(Clutter.TileDark)),
        new(LeisureIds.TankTower, "tank_tower", "Kleine Turmruine", Clutter.Tile(Clutter.TileRubble)),
        new(LeisureIds.TankRoot, "tank_root", "Moorwurzel", Clutter.Tile(Clutter.TileDark)),
        new(LeisureIds.TankJar, "tank_jar", "Kleine Amphore", Clutter.Tile(Clutter.TileTerra)),
    ];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => LeisureIds.IsItem(id) ? Models.LeisureThing(id) : null;

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.LeisureBlock(id);

    // ---------------- Blöcke ----------------

    /// <summary>Kachel eines Werkstoffs, ohne im Verzeichnis nachzuschlagen: Es entsteht gerade erst.</summary>
    private static int StuffTile(int stuff) => stuff switch
    {
        0 => BlockRegistry.TileGranite, 1 => BlockRegistry.TileStone, 2 => BlockRegistry.TileSandstone, 3 => BlockRegistry.TileLimestone, 4 => BlockRegistry.TileBasalt, _ => T.Tile(T.Copper + stuff - LeisureIds.StoneStuffs),
    };

    private static string State(int n) => n == 0 ? "" : $"_{n}";

    private static BlockDef Piece(int id, string key, string name, int drop, float hardness, int tile, (byte, byte, byte, byte, byte, byte) box, BlockMaterial material, RenderKind render = RenderKind.Model) =>
        new((ushort)id, key, name, render, false, hardness, (ushort)drop, tile, tile, tile) { Material = material, Box = box };

    private static (byte, byte, byte, byte, byte, byte) Turned(int facing, int x0, int y0, int z0, int x1, int y1, int z1)
    {
        var (ax, az, bx, bz) = Anvils.TurnRect(facing, x0, z0, x1, z1);
        return ((byte)ax, (byte)y0, (byte)az, (byte)bx, (byte)y1, (byte)bz);
    }

    public override IEnumerable<BlockDef> Blocks()
    {
        const BlockMaterial stone = BlockMaterial.Stone, soft = BlockMaterial.Soil, wood = BlockMaterial.Wood;
        var names = LeisureIds.StuffNames;
        foreach (var (first, key, name, box, pipe) in ((int, string, string, (byte, byte, byte, byte, byte, byte), bool)[])
                 [(LeisureIds.Basin, "basin", "Brunnenbecken", (0, 0, 0, 16, 9, 16), true), (LeisureIds.Column, "column", "Brunnensäule", (4, 0, 4, 12, 16, 12), true), (LeisureIds.Bowl, "bowl", "Brunnenschale", (0, 0, 0, 16, 11, 16), true)])
            for (int s = 0; s < LeisureIds.Stuffs; s++)
            for (int n = 0; n < LeisureIds.States; n++)
                yield return Piece(first + s * 4 + n, $"fountain_{key}_{names[s].Key}{State(n)}", $"{name} aus {names[s].Of}", first + s * 4, 1.8f, StuffTile(s), box, stone, pipe ? RenderKind.Pipe : RenderKind.Model)
                    with { Interactable = true };
        for (int s = 0; s < LeisureIds.Stuffs; s++)
        for (int n = 0; n < 16; n++)
            yield return Piece(LeisureIds.Spout + s * 16 + n, $"fountain_spout_{names[s].Key}{State(n)}", $"Wasserspeier aus {names[s].Of}", LeisureIds.Spout + s * 16, 1.5f, StuffTile(s), Turned(n & 3, 2, 1, 0, 14, 15, 8), stone, RenderKind.Pipe)
                with { Interactable = true };
        for (int m = 0; m < LeisureIds.NozzleMetals; m++)
        for (int n = 0; n < 12; n++)
            yield return Piece(LeisureIds.Nozzle + m * 12 + n, $"fountain_nozzle_{names[LeisureIds.StoneStuffs + m].Key}{State(n)}", $"Springdüse aus {names[LeisureIds.StoneStuffs + m].Of}", LeisureIds.Nozzle + m * 12, 1f,
                StuffTile(LeisureIds.StoneStuffs + m), (4, 0, 4, 12, 10, 12), stone, RenderKind.Pipe) with { Interactable = true };

        string[] frames = ["iron", "brass", "wood"], tanks = ["Glasbecken mit Eisenrahmen", "Glasbecken mit Messingrahmen", "Glasbecken mit Holzrahmen"];
        int[] bars = [T.Tile(T.Iron), Clutter.Tile(Clutter.TileBrass), Clutter.Tile(Clutter.TileOak)];
        for (int f = 0; f < LeisureIds.TankFrames; f++)
            yield return Piece(LeisureIds.Tank + f, $"glass_tank_{frames[f]}", tanks[f], LeisureIds.Tank + f, 0.8f, bars[f], (0, 0, 0, 16, 16, 16), stone, RenderKind.Pipe) with { Interactable = true };

        int snow = T.Tile(T.Snow), ice = T.Tile(T.Ice);
        string[] balls = ["Kleine Schneekugel", "Schneekugel", "Größere Schneekugel", "Große Schneekugel", "Dicke Schneekugel", "Riesige Schneekugel"];
        for (int b = 0; b < LeisureIds.BallSizes; b++)
        {
            byte r = (byte)System.Math.Ceiling(Snowmen.Radius(b)), high = (byte)System.Math.Min(16, 2 * r);
            yield return Piece(LeisureIds.Ball + b, $"snow_ball{State(b)}", balls[b], LeisureIds.Ball + b, 0.4f, snow, ((byte)(8 - r), (byte)0, (byte)(8 - r), (byte)(8 + r), high, (byte)(8 + r)), soft, RenderKind.Rotor) with { Interactable = true, NeedsSupport = true };
        }
        for (int n = 0; n < 8; n++)
            yield return Piece(LeisureIds.Snowman + n, $"snowman{State(n)}", "Schneemann", BlockIds.Air, 0.7f, snow, ((byte, byte, byte, byte, byte, byte))(n < 4 ? (1, 0, 1, 15, 16, 15) : (3, 0, 3, 13, 14, 13)), soft, RenderKind.Rotor) with { Interactable = true, NeedsSupport = n < 4 };
        string[] iceKeys = ["swan", "bear", "fish", "spire"], iceNames = ["Schwan aus Eis", "Bär aus Eis", "Fisch aus Eis", "Kristall aus Eis"];
        for (int i = 0; i < LeisureIds.IceShapes; i++)
        for (int n = 0; n < 12; n++)
            yield return Piece(LeisureIds.Ice + i * 12 + n, $"ice_{iceKeys[i]}{State(n)}", n < 4 ? iceNames[i] : $"{iceNames[i]} (schmilzt)", n < 4 ? LeisureIds.Ice + i * 12 : BlockIds.Air, 0.5f, ice,
                (2, 0, 2, 14, (byte)(n < 4 ? 16 : n < 8 ? 12 : 7), 14), stone) with { NeedsSupport = true };

        for (int k = 0; k < LeisureIds.BurstShapes; k++)
        for (int c = 0; c < LeisureIds.Colors; c++)
            yield return Piece(LeisureIds.Rocket + k * LeisureIds.Colors + c, $"rocket_{Fireworks.Bursts[k].Key}_{Fireworks.Colors[c].Key}", $"{Fireworks.Bursts[k].Name}, {Fireworks.Colors[c].Name.ToLowerInvariant()}", LeisureIds.Rocket + k * LeisureIds.Colors + c,
                0.1f, T.Tile(T.Wrap + c), (5, 0, 5, 11, 15, 13), wood) with { NeedsSupport = true };
        for (int c = 0; c < LeisureIds.Colors; c++)
            yield return Piece(LeisureIds.Fount + c, $"firework_fountain_{Fireworks.Colors[c].Key}", $"Feuerfontäne, {Fireworks.Colors[c].Name.ToLowerInvariant()}", LeisureIds.Fount + c, 0.1f, T.Tile(T.Wrap + c), (3, 0, 3, 13, 12, 13), wood) with { NeedsSupport = true };
        for (int c = 0; c < LeisureIds.Colors; c++)
            yield return Piece(LeisureIds.Candle + c, $"roman_candle_{Fireworks.Colors[c].Key}", $"Römisches Licht, {Fireworks.Colors[c].Name.ToLowerInvariant()}", LeisureIds.Candle + c, 0.1f, T.Tile(T.Wrap + c), (5, 0, 5, 11, 16, 11), wood) with { NeedsSupport = true };
        for (int n = 0; n < 8; n++)
            yield return Piece(LeisureIds.Wheel + n, $"firework_wheel{State(n)}", "Feuerrad", n < 4 ? LeisureIds.Wheel : BlockIds.Air, 0.2f, Clutter.Tile(Clutter.TilePale), Turned(n & 3, 1, 1, 0, 15, 15, 5), wood);
        yield return Piece(LeisureIds.Banger, "firework_banger", "Böller", LeisureIds.Banger, 0.1f, T.Tile(T.Wrap), (4, 0, 4, 12, 7, 12), wood) with { NeedsSupport = true };
        yield return Piece(LeisureIds.Battery, "firework_battery", "Feuerwerksbatterie", LeisureIds.Battery, 0.3f, Clutter.Tile(Clutter.TileDark), (2, 0, 2, 14, 9, 14), wood) with { NeedsSupport = true };
        for (int n = 0; n < 2; n++)
            yield return Piece(LeisureIds.Cord + n, n == 0 ? "quick_match" : "quick_match_1", n == 0 ? "Zündschnur" : "Zündschnur (brennt)", n == 0 ? LeisureIds.Cord : BlockIds.Air, 0.05f, T.Tile(T.Cord), (0, 0, 0, 16, 2, 16), wood, RenderKind.Pipe)
                with { NeedsSupport = true, LightEmission = n == 0 ? (byte)0 : (byte)8 };

        for (int s = 0; s < LeisureIds.StoneStuffs; s++)
            yield return Piece(LeisureIds.Sundial + s, $"sundial_{names[s].Key}", $"Sonnenuhr aus {names[s].Of}", LeisureIds.Sundial + s, 1.5f, StuffTile(s), (1, 0, 1, 15, 16, 15), stone) with { NeedsSupport = true, Interactable = true };
        string[] chimeKeys = ["bamboo", "copper", "shell"], chimeNames = ["Windspiel aus Bambus", "Windspiel aus Kupferrohr", "Windspiel aus Muscheln"];
        for (int k = 0; k < 3; k++)
            yield return Piece(LeisureIds.Chime + k, $"wind_chime_{chimeKeys[k]}", chimeNames[k], LeisureIds.Chime + k, 0.2f, Clutter.Tile(Clutter.TilePale), (4, 1, 4, 12, 16, 12), wood) with { Interactable = true };
        for (int s = 0; s < LeisureIds.StoneStuffs; s++)
        for (int n = 0; n < 3; n++)
            yield return Piece(LeisureIds.Birdbath + s * 3 + n, $"birdbath_{names[s].Key}{State(n)}", $"Vogelbad aus {names[s].Of}", LeisureIds.Birdbath + s * 3, 1.5f, StuffTile(s), (1, 0, 1, 15, 14, 15), stone) with { NeedsSupport = true, Interactable = true };
    }

    // ---------------- Stapel ----------------

    private static IEnumerable<ushort> Kinds(int first, int count, int step = 1) => Enumerable.Range(0, count).Select(i => (ushort)(first + i * step));

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [.. Kinds(LeisureIds.Ball, LeisureIds.BallSizes), LeisureIds.LiveFrog, LeisureIds.LiveCrayfish, LeisureIds.LiveCrab]),
        (4, [.. Kinds(LeisureIds.Ice, LeisureIds.IceShapes, 12), LeisureIds.Battery]),
        (8, [.. Kinds(LeisureIds.Sundial, LeisureIds.StoneStuffs), .. Kinds(LeisureIds.Birdbath, LeisureIds.StoneStuffs, 3)]),
        (16, [.. Kinds(LeisureIds.Bowl, LeisureIds.Stuffs, 4), .. Kinds(LeisureIds.Spout, LeisureIds.Stuffs, 16), .. Kinds(LeisureIds.Nozzle, LeisureIds.NozzleMetals, 12), .. Kinds(LeisureIds.Tank, LeisureIds.TankFrames),
            LeisureIds.Wheel, .. Kinds(LeisureIds.Chime, 3), LeisureIds.TankChest, LeisureIds.TankTower, LeisureIds.TankRoot, LeisureIds.TankJar]),
        (32, [.. Kinds(LeisureIds.Basin, LeisureIds.Stuffs, 4), .. Kinds(LeisureIds.Column, LeisureIds.Stuffs, 4), .. Kinds(LeisureIds.Rocket, LeisureIds.FountEnd - LeisureIds.Rocket), .. Kinds(LeisureIds.Candle, LeisureIds.Colors)]),
    ];

    public override IEnumerable<ushort> WholeStacks() => [.. Kinds(LeisureIds.Star, LeisureIds.Colors), LeisureIds.Paper, LeisureIds.Tube, LeisureIds.Cord, LeisureIds.Banger];

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        int no = FirstRecipe;
        Recipe R(ushort output, int count, string shape, ushort[] inputs, ToolKind tool = ToolKind.None, ToolKind more = ToolKind.None) =>
            new(no++, new ItemStack(output, count), inputs, tool) { Shape = shape, Exact = true, More = more == ToolKind.None ? [] : [more] };

        // Springbrunnen: Stein mit Hammer und Meißel, Metall mit dem Hammer
        ushort pipe = ItemIds.CastIronPipe;
        for (int s = 0; s < LeisureIds.Stuffs; s++)
        {
            bool rock = s < LeisureIds.StoneStuffs;
            ushort m = rock ? Masonry.Polished(LeisureIds.RockKinds[s]) : s == 5 ? ItemIds.CopperPlate : s == 6 ? ItemIds.BronzePlate : ItemIds.PigIron;
            ToolKind more = rock ? ToolKind.Chisel : ToolKind.None;
            string second = rock ? "T" : "_";
            yield return R((ushort)(LeisureIds.Basin + s * 4), 4, $"T{second}_/#_#/###", [m, m, m, m, m], ToolKind.Hammer, more);
            yield return R((ushort)(LeisureIds.Column + s * 4), 3, $"T#/{second}#/_#", [m, m, m], ToolKind.Hammer, more);
            yield return R((ushort)(LeisureIds.Bowl + s * 4), 1, $"T{second}_/###/_#_", [m, m, m, m], ToolKind.Hammer, more);
            yield return R((ushort)(LeisureIds.Spout + s * 16), 1, $"T{second}_/###", [m, m, pipe], ToolKind.Hammer, more);
        }
        ushort[] metals = [ItemIds.CopperPlate, ItemIds.BronzePlate, ItemIds.PigIron];
        for (int m = 0; m < LeisureIds.NozzleMetals; m++)
            yield return R((ushort)(LeisureIds.Nozzle + m * 12), 1, "T#/_#/_#", [metals[m], pipe, metals[m]], ToolKind.Hammer);

        // Glasbecken und Zierat
        no = FirstRecipe + 40;
        ushort pane = Glazing.Pane;
        ushort[] bars = [ItemIds.IronPlate, ItemIds.BrassSheet, Grid.AnyBoard];
        for (int f = 0; f < LeisureIds.TankFrames; f++)
            yield return new(no++, new ItemStack((ushort)(LeisureIds.Tank + f), 2), [bars[f], pane, bars[f], pane, ItemIds.Resin, pane, bars[f], pane, bars[f]]) { Shape = "###/###/###" };
        yield return new(no++, new ItemStack(LeisureIds.TankChest, 1), [Grid.AnyBoard, Grid.AnyNails, ItemIds.BrassSheet], ToolKind.Knife);
        yield return new(no++, new ItemStack(LeisureIds.TankTower, 1), [ItemIds.StoneChunk, ItemIds.StoneChunk, ItemIds.StoneChunk, ItemIds.ClayBall], ToolKind.Chisel);
        yield return new(no++, new ItemStack(LeisureIds.TankRoot, 1), [ItemIds.Stick, ItemIds.Stick, ItemIds.Stick, OverlayItems.Moss], ToolKind.Knife);
        yield return new(no++, new ItemStack(LeisureIds.TankJar, 2), [ItemIds.Bowl, ItemIds.DyeOf(Dye.Black)], ToolKind.Knife);

        // Eisfiguren: aus Eisbrocken gemeißelt
        no = FirstRecipe + 50;
        string[] shapes = ["_#T/##_/##_", "#T/##/##", "_#T/#_#/_#_", "#T/#_/#_"];
        for (int i = 0; i < LeisureIds.IceShapes; i++)
        {
            int n = shapes[i].Count(x => x == '#');
            yield return new(no++, new ItemStack((ushort)(LeisureIds.Ice + i * 12), 1), [.. Enumerable.Repeat(ItemIds.IceLump, n)], ToolKind.Chisel) { Shape = shapes[i], Amounts = [.. Enumerable.Repeat(2, n)] };
        }

        // Feuerwerk
        no = FirstRecipe + 60;
        const ushort powder = ItemIds.Gunpowder, paper = LeisureIds.Paper, tube = LeisureIds.Tube, cord = LeisureIds.Cord, stick = ItemIds.Stick;
        yield return new(no++, new ItemStack(paper, 8), [Grid.AnyLinen, Grid.AnyLinen, ItemIds.BucketWater]) { Shape = "##_/_#_" };
        yield return new(no++, new ItemStack(paper, 1), [OverlayItems.PaperScraps, OverlayItems.PaperScraps, OverlayItems.PaperScraps]);
        yield return new(no++, new ItemStack(tube, 2), [paper, paper, ItemIds.Flour]);
        yield return new(no++, new ItemStack(cord, 8), [ItemIds.Cordage, powder]);
        for (int c = 0; c < LeisureIds.Colors; c++) // Sternsatz: das Salz färbt, der Salpeter gibt den Sauerstoff
            yield return new(no++, new ItemStack((ushort)(LeisureIds.Star + c), 4), [Fireworks.Colors[c].Salt, powder, ItemIds.Saltpeter, ItemIds.Flour]);
        no = FirstRecipe + 80;
        for (int k = 0; k < LeisureIds.BurstShapes; k++)
        for (int c = 0; c < LeisureIds.Colors; c++)
        {
            ushort star = (ushort)(LeisureIds.Star + c);
            var (shape, inputs) = (BurstShape)k switch // oben die Ladung, darunter Hülse mit Treibsatz, unten der Leitstab
            {
                BurstShape.Ball => ("_#_/##_/_#_", (ushort[])[star, powder, tube, stick]),
                BurstShape.Ring => ("#_#/_#_/##_", [star, star, tube, powder, stick]),
                BurstShape.Palm => ("_#_/###/_#_", [star, powder, tube, powder, stick]),
                BurstShape.Willow => ("_#_/###/_#_", [star, powder, tube, ItemIds.Charcoal, stick]),
                BurstShape.Double => ("###/_#_/_#_", [star, powder, star, tube, stick]),
                _ => ("_#_/###/_#_", [star, powder, tube, ItemIds.Sulfur, stick]),
            };
            yield return new(no++, new ItemStack(LeisureIds.RocketOf((BurstShape)k, c), 2), inputs) { Shape = shape, Exact = true };
        }
        for (int c = 0; c < LeisureIds.Colors; c++)
            yield return new(no++, new ItemStack((ushort)(LeisureIds.Fount + c), 2), [(ushort)(LeisureIds.Star + c), paper, powder, paper, ItemIds.ClayBall]) { Shape = "_#_/###/_#_" };
        for (int c = 0; c < LeisureIds.Colors; c++)
            yield return new(no++, new ItemStack((ushort)(LeisureIds.Candle + c), 2), [(ushort)(LeisureIds.Star + c), powder, (ushort)(LeisureIds.Star + c), tube, BlockIds.Sand]) { Shape = "###/_#_/_#_" };
        yield return new(no++, new ItemStack(LeisureIds.Wheel, 1), [tube, powder, tube, cord, Grid.AnyBoard, cord, tube, powder, tube]) { Shape = "###/###/###" };
        yield return new(no++, new ItemStack(LeisureIds.Banger, 4), [paper, powder, cord]);
        yield return new(no++, new ItemStack(LeisureIds.Battery, 1), [(ushort)(LeisureIds.Star + 7), (ushort)(LeisureIds.Star), (ushort)(LeisureIds.Star + 4), tube, tube, tube, powder, Grid.AnyBoard, powder]) { Shape = "###/###/###" };

        // Garten
        no = FirstRecipe + 170;
        for (int s = 0; s < LeisureIds.StoneStuffs; s++)
        {
            ushort m = Masonry.Polished(LeisureIds.RockKinds[s]);
            yield return R((ushort)(LeisureIds.Sundial + s), 1, "TT/#_/#_/".TrimEnd('/'), [ItemIds.CopperPlate, m], ToolKind.Hammer, ToolKind.Chisel);
            yield return R((ushort)(LeisureIds.Birdbath + s * 3), 1, "T#T/_#_", [m, m], ToolKind.Hammer, ToolKind.Chisel);
        }
        ushort rope = ItemIds.Cordage;
        foreach (var (kind, part) in ((ChimeKind, ushort)[])[(ChimeKind.Bamboo, ItemIds.BambooStakes), (ChimeKind.Copper, ItemIds.CopperPlate), (ChimeKind.Shell, BlockIds.Shells)])
            yield return new(no++, new ItemStack((ushort)(LeisureIds.Chime + (int)kind), 1), [Grid.AnyBoard, rope, rope, rope, part, part, part]) { Shape = "_#_/###/###" };
    }

    // ---------------- Nachrichten, Server, Spielstand ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch { FireworkMsg.Number => FireworkMsg.Read(r), BallRolledMsg.Number => BallRolledMsg.Read(r), _ => null };

    public override void Tick(GameServer server) => server.LeisureTick();

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.LeisureUse(player, pos, block, sneak);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveFireworks() is { } burning ? new JsonObject { ["fireworks"] = burning } : null;

    public override void LoadWorld(GameServer server, JsonElement data)
    {
        if (data.TryGetProperty("fireworks", out var burning)) server.LoadFireworks(burning);
    }
}
