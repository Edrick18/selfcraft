using System.Text.Json;
using System.Text.Json.Nodes;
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
/// Paket Music (46): Instrumente, Plattenspieler, Glocken. Kennungen in <see cref="MusicIds"/>, Regeln in <see cref="MusicRules"/> und <see cref="Instruments"/>, Noten in
/// <see cref="Scores"/>, Formen in Models.Music.cs. Der Server sagt nur, wer was spielt; erklingen lässt es jedes Spiel selbst aus denselben Aufnahmen.
/// </summary>
public sealed partial class MusicPack : ContentPack
{
    public override ContentId Id => ContentId.Music;

    public override ushort FirstItem => MusicIds.FirstItem;
    public override ushort FirstBlock => MusicIds.First;
    public override int FirstRecipe => MusicIds.FirstRecipe;
    public override int FirstProbe => MusicIds.FirstProbe;
    public override int ItemSpan => MusicIds.EndItem - MusicIds.FirstItem;
    public override int BlockSpan => MusicIds.End - MusicIds.First;
    public override int RecipeSpan => MusicIds.Recipes;

    public override int TileCount => MusicTiles.Count;
    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => MusicTiles.Texel(index, x, y);

    // ---------------- Dinge ----------------

    public override IEnumerable<ItemDef> Items()
    {
        int clay = BlockRegistry.TileClay, wood = Clutter.Tile(Clutter.TilePale), brass = Clutter.Tile(Clutter.TileBrass);
        yield return new(MusicIds.Ocarina, "ocarina", "Okarina", Clutter.Tile(Clutter.TileTerra));
        yield return new(MusicIds.RawOcarina, "raw_ocarina", "Ungebrannte Okarina", clay);
        yield return new(MusicIds.Recorder, "recorder", "Blockflöte", wood);
        yield return new(MusicIds.FrameDrum, "frame_drum", "Rahmentrommel", MusicTiles.Tile(MusicTiles.Skin));
        yield return new(MusicIds.Lute, "lute", "Laute", MusicTiles.Tile(MusicTiles.Spruce));
        yield return new(MusicIds.HandBell, "hand_bell", "Handglocke", brass);
        yield return new(MusicIds.GutStrings, "gut_strings", "Darmsaiten", MusicTiles.Tile(MusicTiles.Gut));
        yield return new(MusicIds.WireStrings, "wire_strings", "Drahtsaiten", MusicTiles.Tile(MusicTiles.Wire));
        yield return new(MusicIds.Keyboard, "piano_keyboard", "Klaviatur", MusicTiles.Tile(MusicTiles.Ivory));
        yield return new(MusicIds.Horn, "gramophone_horn", "Schalltrichter", brass);
        yield return new(MusicIds.SpringDrive, "spring_drive", "Federwerk", brass);
        yield return new(MusicIds.RawBellMold, "raw_mold_bell", "Ungebrannte Gussform (Glocke)", BlockRegistry.TileRawMold0);
        yield return new(MusicIds.BellMold, "mold_bell", "Gussform (Glocke)", BlockRegistry.TileMold0);
        yield return new(MusicIds.BellBody, "bell_body", "Glockenkörper", MusicTiles.Tile(MusicTiles.Bell));
        for (int i = 0; i < MusicIds.Tunes; i++)
            yield return new(MusicIds.Disc((Tune)i), $"disc_{((Tune)i).ToString().ToLowerInvariant()}", $"Schallplatte ({MusicRules.TuneName((Tune)i)})", MusicTiles.Tile(MusicTiles.Label + i));
        yield return new(MusicIds.BlankDisc, "disc_blank", "Leere Wachsplatte", Clutter.Tile(Clutter.TileTerra));
        yield return new(MusicIds.OwnDisc, "disc_own", "Selbst bespielte Platte", MusicTiles.Tile(MusicTiles.Label + MusicIds.Tunes + 1));
    }

    private static (byte, byte, byte, byte, byte, byte) BoxOf(MusicSpot s)
    {
        (int X0, int Y0, int Z0, int X1, int Y1, int Z1) b = s.Kind.Part switch
        {
            MusicPart.Harp => s.Row == 0 ? (7, 0, 1, 15, 16, 14) : (9, 0, 1, 13, 14, 16),
            MusicPart.BassDrum => (1, 0, 3, 15, 16, 13),
            MusicPart.Piano => (0, 0, 0, 16, 16, 15),
            MusicPart.Stool => (4, 0, 4, 12, 7, 12),
            MusicPart.StoolNear => (4, 0, 0, 12, 7, 8),
            MusicPart.StoolToRight => (12, 0, 0, 16, 7, 8),
            MusicPart.StoolToLeft => (0, 0, 0, 4, 7, 8),
            MusicPart.Gramophone => (2, 0, 2, 14, 16, 15),
            MusicPart.RecordPlayer => (1, 0, 1, 15, 15, 14),
            MusicPart.TowerBell => s.Row == 0 ? (0, 0, 0, 16, 16, 16) : (0, 0, 3, 14, 12, 13),
            _ => (13, 0, 12, 16, 16, 15),
        };
        var (x0, z0, x1, z1) = Anvils.TurnRect(s.Facing, b.X0, b.Z0, b.X1, b.Z1);
        return ((byte)x0, (byte)b.Y0, (byte)z0, (byte)x1, (byte)b.Y1, (byte)z1);
    }

    public override IEnumerable<BlockDef> Blocks()
    {
        foreach (var k in MusicIds.Kinds)
            for (int n = 0; n < k.Cells * 4; n++)
            {
                ushort id = (ushort)(k.First + n);
                var spot = MusicIds.Of(id);
                bool rope = k.Part is MusicPart.BellRope or MusicPart.RopeEnd;
                int tile = k.Part switch
                {
                    MusicPart.Piano or MusicPart.Stool or >= MusicPart.StoolNear => MusicTiles.Tile(MusicTiles.Lacquer),
                    MusicPart.TowerBell => Clutter.Tile(Clutter.TileOak),
                    _ when rope => Clutter.Tile(Clutter.TileRope),
                    _ => MusicTiles.Tile(MusicTiles.Walnut),
                };
                yield return new BlockDef(id, n == 0 ? k.Key : $"{k.Key}_{n}", k.Name, RenderKind.Model, false, rope ? 0.3f : k.Part is MusicPart.TowerBell or MusicPart.Piano ? 2 : 1, MusicIds.ItemOf(id), tile, tile, tile)
                {
                    Material = rope ? BlockMaterial.None : BlockMaterial.Wood, Interactable = true, Box = BoxOf(spot),
                };
            }
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [MusicIds.Ocarina, MusicIds.Recorder, MusicIds.FrameDrum, MusicIds.Lute, MusicIds.HandBell, MusicIds.BellBody, MusicIds.OwnDisc,
            .. new[] { MusicPart.Harp, MusicPart.BassDrum, MusicPart.Piano, MusicPart.Gramophone, MusicPart.RecordPlayer, MusicPart.TowerBell }.Select(MusicIds.Block)]),
        (4, [MusicIds.Block(MusicPart.Stool), MusicIds.Keyboard, MusicIds.Horn, MusicIds.SpringDrive, MusicIds.RawOcarina]), // die Glockenform steht schon bei allen Gussformen
        (16, [MusicIds.Block(MusicPart.BellRope), MusicIds.BlankDisc, MusicIds.GutStrings, MusicIds.WireStrings, .. Enumerable.Range(0, MusicIds.Tunes).Select(i => (ushort)(MusicIds.DiscFirst + i))]),
    ];

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        const ushort board = Grid.AnyBoard, log = Grid.AnyLog, gear = Grid.AnyGear, nails = Grid.AnyNails, iron = ItemIds.IronPlate, steel = ItemIds.SteelPlate, glue = ItemIds.HideGlue,
            cord = ItemIds.Cordage, stick = ItemIds.Stick, leather = ItemIds.Leather, brass = ItemIds.BrassSheet, gut = MusicIds.GutStrings;
        static Recipe R(int n, ItemStack output, string shape, ToolKind tool, params (ushort Item, int Count)[] parts) =>
            new(MusicIds.FirstRecipe + n, output, [.. parts.Select(p => p.Item)], tool) { Shape = shape, Amounts = parts.All(p => p.Count == 1) ? null : [.. parts.Select(p => p.Count)] };
        static ItemStack One(ushort id, int count = 1) => new(id, count);

        // früh: aus Ton (die Okarina formt man), Holz, Fell und Sehnen
        yield return R(0, One(MusicIds.Recorder), "#T/#_", ToolKind.Chisel, (log, 1), (cord, 1));
        yield return R(1, One(MusicIds.FrameDrum), "_#T/###/_#_", ToolKind.Knife, (stick, 2), (stick, 2), (leather, 1), (stick, 2), (cord, 3));
        yield return R(2, One(gut), "###/_T_", ToolKind.Knife, (ItemIds.RawSinew, 1), (ItemIds.RawSinew, 1), (ItemIds.RawSinew, 1));
        yield return R(3, One(MusicIds.Lute), "__#/T#_/##_", ToolKind.Chisel, (board, 1), (gut, 1), (board, 3), (glue, 1));
        // Bronze und Eisen: die großen Instrumente
        yield return R(10, One(MusicIds.Block(MusicPart.Harp)), "##T/###/#__", ToolKind.Chisel, (board, 3), (board, 3), (log, 1), (gut, 3), (board, 3), (glue, 1));
        yield return R(11, One(MusicIds.Block(MusicPart.BassDrum)), "_#T/###/_#_", ToolKind.Hammer, (board, 4), (leather, 2), (cord, 6), (leather, 2), (board, 4));
        yield return R(12, One(MusicIds.HandBell), "#T/#_", ToolKind.Hammer, (stick, 1), (ItemIds.BronzePlate, 1));
        yield return R(13, One(MusicIds.Block(MusicPart.TowerBell)), "###/#_#/#T#", ToolKind.Hammer, (log, 1), (iron, 2), (log, 1), (log, 1), (log, 1), (nails, 2), (MusicIds.BellBody, 1));
        yield return R(14, One(MusicIds.Block(MusicPart.BellRope), 4), "#/#/#", ToolKind.None, (ItemIds.Rope, 1), (ItemIds.Linen, 1), (ItemIds.Rope, 1));
        // Stahl: Klavier und Grammophon
        yield return R(20, One(MusicIds.WireStrings), "#T/#_", ToolKind.Hammer, (steel, 1), (ItemIds.CopperWire, 2));
        yield return R(21, One(MusicIds.Keyboard), "##T/##_", ToolKind.Chisel, (ItemIds.Bone, 4), (board, 2), (leather, 1), (glue, 1));
        yield return R(22, One(MusicIds.Block(MusicPart.Piano)), "###/###/#T#", ToolKind.Hammer, (board, 6), (MusicIds.WireStrings, 4), (board, 6), (MusicIds.Keyboard, 1), (iron, 4), (glue, 2), (board, 4), (brass, 1));
        yield return R(23, One(MusicIds.Block(MusicPart.Stool)), "#T/#_/#_", ToolKind.Chisel, (leather, 1), (board, 2), (board, 2));
        yield return R(24, One(MusicIds.Horn), "##T/#__", ToolKind.Hammer, (brass, 1), (brass, 1), (brass, 1));
        yield return R(25, One(MusicIds.SpringDrive), "##T/##_", ToolKind.Hammer, (gear, 1), (gear, 1), (steel, 1), (brass, 1));
        yield return R(26, One(MusicIds.Block(MusicPart.Gramophone)), "_#T/###/_#_", ToolKind.Hammer, (MusicIds.Horn, 1), (board, 2), (MusicIds.SpringDrive, 1), (board, 2), (nails, 1));
        yield return R(27, One(MusicIds.BlankDisc, 2), "#/#", ToolKind.None, (ItemIds.Beeswax, 1), (ItemIds.Resin, 1));
        // Strom
        yield return R(30, One(MusicIds.Block(MusicPart.RecordPlayer)), "###/###/_T_", ToolKind.Hammer, (board, 2), (steel, 1), (board, 2), (ItemIds.CopperWire, 2), (BlockIds.ElectricMotor, 1), (ItemIds.Coil, 1));
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.MusicBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => id is MusicIds.RawBellMold or MusicIds.BellMold ? null : MusicIds.IsItem(id) ? Models.MusicItem(id) : null;

    // ---------------- Server ----------------

    public override ContentMsg? ReadMessage(byte kind, BinaryReader r) => MusicMessages.Read(kind, r);

    public override void Receive(GameServer server, int player, ContentMsg msg)
    {
        switch (msg)
        {
            case PlayMsg m: server.StartPlaying(player, m.Piece, m.At); break;
            case StopPlayMsg: server.StopPlaying(player); break;
            case StrokesMsg m: server.TakeStrokes(player, m.Strokes); break;
            case DiscAskMsg m: server.SendRecord(player, m.Record); break;
            case HandBellMsg: server.ShakeHandBell(player); break;
        }
    }

    public override void Tick(GameServer server) => server.MusicTick();

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.UseMusic(player, pos, block, sneak);

    public override void PlayerLeaves(GameServer server, int player) => server.ForgetMusic(player);

    public override void PlayerDied(GameServer server, int player) => server.StopPlaying(player);

    public override JsonNode? SaveWorld(GameServer server) => server.SaveMusic();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadMusic(data);
}
