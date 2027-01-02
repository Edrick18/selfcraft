using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;
using T = Selfcraft.Core.Content.GameTiles;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Games (45): Mühle, Dame, Schach und Backgammon für zwei am Tisch, Kegelbahn mit Aufstellmaschine, Zielscheiben und eine Tafel, die anschreibt.
/// Kennungen in <see cref="GameIds"/>, Regeln in <see cref="TableGame"/> und seinen Spielen, <see cref="PinFall"/>, <see cref="Lanes"/> und <see cref="TargetState"/>.
/// </summary>
public sealed partial class GamesPack : ContentPack
{
    public override ContentId Id => ContentId.Games;

    public override ushort FirstItem => GameIds.FirstItem;
    public override ushort FirstBlock => GameIds.First;
    public override int FirstRecipe => GameIds.FirstRecipe;
    public override int FirstProbe => GameIds.FirstProbe;
    public override int ItemSpan => GameIds.EndItem - GameIds.FirstItem;
    public override int BlockSpan => GameIds.End - GameIds.First;
    public override int RecipeSpan => GameIds.RecipeCount;

    public override int TileCount => T.Count;
    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => TextureAtlas.GameTexel(index, x, y);

    // ---------------- Gegenstände und Blöcke ----------------

    public override IEnumerable<ItemDef> Items() =>
    [
        new(GameIds.Ball, "bowling_ball", "Kegelkugel", T.Tile(T.Resin)),
        new(GameIds.Pin, "bowling_pin", "Kegel", T.Tile(T.PinWood)),
    ];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => GameIds.IsItem(id) ? Models.GameItem(id) : null;

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.GameShape(id);

    private readonly record struct Piece(GameBlock Block, string Key, string Name, float Hardness, int Tile, (int X0, int Y0, int Z0, int X1, int Y1, int Z1) Box, bool Stands = true, BlockMaterial Material = BlockMaterial.Wood);

    private static Piece[] Pieces()
    {
        int oak = Clutter.Tile(Clutter.TileOak);
        return
        [
            new(GameBlock.Morris, "morris_board", "Mühlebrett", 0.5f, T.Tile(T.Light), (0, 0, 0, 16, 2, 16)),
            new(GameBlock.Draughts, "draughts_board", "Damebrett", 0.5f, T.Tile(T.Dark), (0, 0, 0, 16, 2, 16)),
            new(GameBlock.Chess, "chess_board", "Schachbrett", 0.5f, T.Tile(T.Dark), (0, 0, 0, 16, 2, 16)),
            new(GameBlock.Backgammon, "backgammon_board", "Backgammonbrett", 0.5f, T.Tile(T.Felt), (0, 0, 0, 16, 2, 16)),
            new(GameBlock.Lane, "bowling_lane", "Kegelbahn", 1.2f, T.Tile(T.Boards), (0, 0, 0, 16, 5, 16)),
            new(GameBlock.PinDeck, "pin_deck", "Kegelstand", 1.5f, T.Tile(T.Boards), (0, 0, 0, 16, 12, 16)),
            new(GameBlock.BallRack, "ball_rack", "Kugelkasten", 1.2f, oak, (3, 0, 0, 13, 10, 16)),
            new(GameBlock.SetterShaft, "pin_setter", "Kegelaufsteller", 2f, oak, (0, 3, 0, 16, 16, 16), false),
            new(GameBlock.SetterMotor, "motor_pin_setter", "Kegelaufsteller mit Motor", 2.5f, Clutter.Tile(Clutter.TileIron), (0, 3, 0, 16, 16, 16), false, BlockMaterial.Stone),
            new(GameBlock.ScoreBoard, "score_board", "Ergebnistafel", 0.8f, T.Tile(T.Slate), (0, 1, 0, 16, 16, 2), false),
            new(GameBlock.StrawTarget, "straw_target", "Zielscheibe aus Stroh", 0.8f, T.Tile(T.Straw), (1, 0, 0, 15, 16, 9)),
            new(GameBlock.WoodTarget, "wood_target", "Zielscheibe aus Holz", 1.5f, T.Tile(T.EndGrain), (1, 0, 0, 15, 16, 9)),
            new(GameBlock.Catcher, "ball_catcher", "Kugelfang", 1.5f, oak, (0, 0, 0, 16, 16, 16)),
        ];
    }

    public override IEnumerable<BlockDef> Blocks()
    {
        foreach (var p in Pieces())
            for (int f = 0; f < 4; f++)
            {
                var (x0, z0, x1, z1) = Anvils.TurnRect(f, p.Box.X0, p.Box.Z0, p.Box.X1, p.Box.Z1);
                yield return new BlockDef(GameIds.Make(p.Block, f), f == 0 ? p.Key : $"{p.Key}_{f}", p.Name, RenderKind.Model, false, p.Hardness, GameIds.Make(p.Block), p.Tile, p.Tile, p.Tile)
                {
                    Material = p.Material, Box = ((byte)x0, (byte)p.Box.Y0, (byte)z0, (byte)x1, (byte)p.Box.Y1, (byte)z1), Interactable = p.Block != GameBlock.Lane, NeedsSupport = p.Stands,
                };
            }
    }

    // ---------------- Stapel und Rezepte ----------------

    private static ushort One(GameBlock b) => GameIds.Make(b);

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (4, [One(GameBlock.PinDeck), One(GameBlock.BallRack), One(GameBlock.SetterShaft), One(GameBlock.SetterMotor), One(GameBlock.Catcher), One(GameBlock.StrawTarget), One(GameBlock.WoodTarget), GameIds.Ball]),
        (8, [One(GameBlock.Morris), One(GameBlock.Draughts), One(GameBlock.Chess), One(GameBlock.Backgammon), One(GameBlock.ScoreBoard)]),
        (32, [GameIds.Pin]),
    ];

    public override IEnumerable<ushort> WholeStacks() => [One(GameBlock.Lane)];

    public override IEnumerable<Recipe> Recipes()
    {
        int no = FirstRecipe;
        Recipe R(ushort output, int count, string shape, ToolKind tool, params (ushort Id, int Count)[] goods) => new(no++, new ItemStack(output, count), [.. goods.Select(g => g.Id)], tool)
        {
            Shape = shape, Exact = true, Amounts = goods.All(g => g.Count == 1) ? null : [.. goods.Select(g => g.Count)],
        };
        const ushort board = Grid.AnyBoard, log = Grid.AnyLog, stick = ItemIds.Stick, coal = ItemIds.Charcoal, resin = ItemIds.Resin, iron = ItemIds.IronPlate, cord = ItemIds.Cordage, steel = ItemIds.SteelPlate;

        yield return R(One(GameBlock.Morris), 1, "T#/##", ToolKind.Knife, (board, 3), (stick, 2), (coal, 1));
        yield return R(One(GameBlock.Draughts), 1, "T##/_##", ToolKind.Knife, (board, 2), (board, 2), (stick, 4), (coal, 2));
        yield return R(One(GameBlock.Chess), 1, "T##/###", ToolKind.Knife, (board, 2), (board, 2), (log, 1), (coal, 2), (resin, 1));
        yield return R(One(GameBlock.Backgammon), 1, "T##/###", ToolKind.Knife, (board, 3), (board, 3), (ItemIds.Leather, 1), (ItemIds.Linen, 1), (ItemIds.Bone, 2));

        no = FirstRecipe + 10;
        yield return R(GameIds.Pin, 9, "T#/##", ToolKind.Knife, (log, 1), (log, 1), (resin, 1));
        yield return R(GameIds.Ball, 1, "T#/_#", ToolKind.Knife, (log, 1), (resin, 3));
        yield return R(One(GameBlock.Lane), 2, "T##/###", ToolKind.Saw, (board, 2), (board, 2), (board, 2), (board, 2), (resin, 1));
        yield return R(One(GameBlock.PinDeck), 1, "###/#T#", ToolKind.Hammer, (GameIds.Pin, 3), (GameIds.Pin, 3), (GameIds.Pin, 3), (board, 4), (iron, 1));
        yield return R(One(GameBlock.Catcher), 1, "###/#T#", ToolKind.Hammer, (board, 3), (ItemIds.Leather, 3), (board, 3), (cord, 1), (board, 2));
        yield return R(One(GameBlock.BallRack), 1, "#T#/###", ToolKind.Hammer, (board, 2), (board, 2), (stick, 2), (iron, 1), (stick, 2));
        yield return R(One(GameBlock.SetterShaft), 1, "###/#T#/###", ToolKind.Hammer, (board, 3), (Grid.AnyGear, 2), (board, 3), (cord, 5), (cord, 4), (iron, 1), (ItemIds.Leather, 1), (iron, 1));
        yield return R(One(GameBlock.SetterMotor), 1, "###/#T#/###", ToolKind.Hammer, (steel, 2), (BlockIds.ElectricMotor, 1), (steel, 2), (cord, 5), (cord, 4), (Grid.AnyGear, 2), (ItemIds.CopperWire, 4), (Grid.AnyGear, 2));
        yield return R(One(GameBlock.ScoreBoard), 1, "#T#/###", ToolKind.Knife, (board, 2), (board, 2), (ItemIds.StoneChunk, 2), (coal, 2), (ItemIds.StoneChunk, 2));

        no = FirstRecipe + 20;
        yield return R(One(GameBlock.StrawTarget), 1, "###/_#_", ToolKind.None, (ItemIds.DryGrass, 8), (cord, 2), (ItemIds.DryGrass, 8), (stick, 4));
        yield return R(One(GameBlock.WoodTarget), 1, "T#/##", ToolKind.Axe, (log, 2), (stick, 4), (coal, 1));
    }

    // ---------------- Server und Spiel ----------------

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.UseGames(player, pos, block, sneak);

    public override void Tick(GameServer server) => server.TickGames();

    public override void PlayerJoined(GameServer server, int player) => server.GamesJoined(player);

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => kind switch
    {
        GameDataMsg.Number => GameDataMsg.Read(r), TableActMsg.Number => TableActMsg.Read(r), BowlMsg.Number => BowlMsg.Read(r), BowlThrowMsg.Number => BowlThrowMsg.Read(r),
        ScoreActMsg.Number => ScoreActMsg.Read(r), _ => null,
    };

    public override void Receive(GameServer server, int player, ContentMsg msg) => server.ReceiveGames(player, msg);

    public override void Apply(GameClient client, ContentMsg msg)
    {
        if (msg is not GameDataMsg m) return;
        if (m.Data.Length == 0) client.GameData.Remove(m.Pos);
        else client.GameData[m.Pos] = m.Data;
    }
}
