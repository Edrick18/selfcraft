using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Games am Server: Bretter für zwei, Kegelbahn mit Maschine, Tafel und Zielscheiben.</summary>
public static class GamesTests
{
    private const float East = (float)HuntTests.East;

    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static GameMove M(string move, int extra = 0) => new((byte)(move[0] - 'a' + (move[1] - '1') * 8), (byte)(move[2] - 'a' + (move[3] - '1') * 8), (byte)extra);

    // ---------------- Listen und Formen ----------------

    [Test]
    public static void EverythingHasANameAWayToGetItAndALook()
    {
        var pack = ContentPacks.Of(ContentId.Games);
        var listed = ItemCatalog.Listed.Select(d => d.Id).ToHashSet();
        ushort[] all = [GameIds.Ball, GameIds.Pin, .. Enumerable.Range(0, GameIds.Blocks).Select(b => GameIds.Make((GameBlock)b))];
        foreach (ushort id in all)
        {
            string name = ItemRegistry.Get(id).Name;
            Assert.True(ContentPacks.Owner(id) == pack && listed.Contains(id) && Recipes.All.Any(r => r.Output.Id == id), $"{name}: Paket, Liste und Rezept");
            Assert.True(pack.Explains(id) && pack.Source(id) is { Length: > 20 } && pack.Pages().Any(p => p.About.Contains(id)), $"{name}: Kurztext und Seite");
            Assert.True(Models.Item(id).Indices.Count > 0, $"{name}: Form in der Hand");
        }
        for (int b = 0; b < GameIds.Blocks; b++)
            for (int f = 0; f < 4; f++)
            {
                ushort id = GameIds.Make((GameBlock)b, f);
                Assert.True(Facings.Has(id) && Facings.Make(GameIds.Make((GameBlock)b), f) == id && Facings.Of(id) == f && GameIds.Facing(id) == f, $"{(GameBlock)b}: Richtung {f}");
                Assert.True(Models.Block(id) is { Count: > 0 } && ItemRegistry.MaxStack(id) == ItemRegistry.MaxStack(GameIds.ItemOf(id)) && (f == 0 || !listed.Contains(id)), $"{(GameBlock)b}: Form und Stapel");
            }
        foreach (var kind in Enum.GetValues<TableKind>())
            foreach (var p in TableGame.New(kind).Pieces().DistinctBy(p => (p.Type, p.Side))) Assert.True(Models.TablePiece(kind, p.Type, p.Side).Count > 0, $"{kind}: Figur");
    }

    [Test]
    public static void MessagesKeepTheirContent()
    {
        static ContentMsg Round(ContentMsg m)
        {
            var bytes = Protocol.Encode(m);
            return (ContentMsg)Protocol.Decode(bytes.AsSpan(4));
        }
        var at = new BlockPos(3, -4, 5);
        var data = (GameDataMsg)Round(new GameDataMsg(at, [1, 2, 3]));
        Assert.True(data.Pos == at && data.Data.SequenceEqual(new byte[] { 1, 2, 3 }), "Stand");
        Assert.Equal<ContentMsg>(new TableActMsg(at, TableAct.Move, new GameMove(1, 2, 3)), Round(new TableActMsg(at, TableAct.Move, new GameMove(1, 2, 3))), "Zug");
        Assert.Equal<ContentMsg>(new BowlMsg(0.5f, 1), Round(new BowlMsg(0.5f, 1)), "Wurf");
        Assert.Equal<ContentMsg>(new BowlThrowMsg(at, 1, 7, 0.1, 8, 0.2, 5), Round(new BowlThrowMsg(at, 1, 7, 0.1, 8, 0.2, 5)), "Kugel rollt");
        Assert.Equal<ContentMsg>(new ScoreActMsg(at, ScoreAct.Mode), Round(new ScoreActMsg(at, ScoreAct.Mode)), "Tafel");
    }

    // ---------------- Bretter ----------------

    private static BlockPos Board(Rig rig, GameBlock kind, ushort under = BlockIds.Stone)
    {
        var at = rig.At(2, 1);
        rig.Build((at.Offset(0, -1, 0), under), (at, GameIds.Make(kind, 1)), (rig.At(0, -1), BlockIds.Stone), (rig.At(0, -1, 1), BlockIds.Stone));
        rig.Stand();
        return at;
    }

    private static TableMatch Seen(Rig rig, BlockPos at) => rig.Client.MatchAt(at)!;

    private static void Moves(Rig rig, GameClient who, BlockPos at, string move, int extra = 0)
    {
        int before = Seen(rig, at).Game.History.Count;
        who.SendContent(new TableActMsg(at, TableAct.Move, M(move, extra)));
        Assert.Eventually(() => Seen(rig, at).Game.History.Count == before + 1, rig.Pump, move);
    }

    private static void Refused(Rig rig, GameClient who, TableActMsg msg, string what)
    {
        var before = Seen(rig, msg.Pos).Pack();
        who.SendContent(msg);
        rig.Settle();
        Assert.True(Seen(rig, msg.Pos).Pack().SequenceEqual(before), what);
    }

    private static void Settle(this Rig rig, double seconds = 0.35)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until) { rig.Pump(); Thread.Sleep(10); }
    }

    private static GameClient Join(Rig rig, string name, double x, double z, List<ClientEvent>? events = null)
    {
        var c = GameClient.Connect("127.0.0.1", rig.Server.Port, name, TimeSpan.FromSeconds(10));
        Assert.Eventually(() => c.World.HasChunk(rig.O.Chunk), () => { rig.Pump(); c.Poll(e => events?.Add(e)); }, $"{name} ist da");
        c.SendMove(new Vec3d(rig.O.X + x, rig.O.Y, rig.O.Z + z), East, 0);
        return c;
    }

    [Test]
    public static void OnePlayerPlaysBothSidesAndTheGameSurvivesARestart()
    {
        using var rig = new Rig();
        var at = Board(rig, GameBlock.Chess);
        Moves(rig, rig.Client, at, "e2e4");
        Moves(rig, rig.Client, at, "e7e5");
        Assert.True(Seen(rig, at).Seats.SequenceEqual(["Anna", ""]), "sie sitzt bei Weiß und zieht beide");
        Refused(rig, rig.Client, new TableActMsg(at, TableAct.Move, M("e4e5")), "besetztes Feld");
        Refused(rig, rig.Client, new TableActMsg(at, TableAct.Move, M("d7d5")), "fremde Farbe am Zug");
        Refused(rig, rig.Client, new TableActMsg(at, TableAct.Move, new GameMove(200, 250, 9)), "Unsinn");
        Refused(rig, rig.Client, new TableActMsg(at, TableAct.Move, new GameMove(TableGame.Resign, 1)), "Aufgabe als Zug verkleidet");
        Refused(rig, rig.Client, new TableActMsg(at, TableAct.Roll), "beim Schach wird nicht gewürfelt");
        Refused(rig, rig.Client, new TableActMsg(at, (TableAct)99), "unbekannter Knopf");
        Moves(rig, rig.Client, at, "g1f3");
        rig.Client.SendContent(new TableActMsg(at, TableAct.Undo));
        Assert.Eventually(() => Seen(rig, at).Game.History.Count == 2, rig.Pump, "zurückgenommen");
        Moves(rig, rig.Client, at, "f1c4");
        var before = Seen(rig, at).Pack();

        rig.Client.Dispose();
        rig.Server.Dispose();
        using var again = new GameServer(MechanicsTests.Options(rig.Dir));
        again.Start();
        using var anna = GameClient.Connect("127.0.0.1", again.Port, "Anna", TimeSpan.FromSeconds(10));
        Assert.Eventually(() => anna.World.HasChunk(at.Chunk) && anna.GameData.ContainsKey(at), () => anna.Poll(_ => { }), "das Brett ist noch da");
        Assert.True(anna.GameData[at].SequenceEqual(before) && anna.MatchAt(at)!.Game.Turn == 1, "die Partie steht wie zuvor");
    }

    [Test]
    public static void TwoPlayersTakeSeatsAndSpectatorsWatch()
    {
        using var rig = new Rig();
        var at = Board(rig, GameBlock.Draughts);
        using var ben = Join(rig, "Ben", 0.5, 1.5);
        using var cleo = Join(rig, "Cleo", 1.5, 1.5);
        void Pump() { rig.Pump(); ben.Poll(_ => { }); cleo.Poll(_ => { }); }

        Moves(rig, rig.Client, at, "c3d4");
        Moves(rig, ben, at, "b6a5");
        Assert.True(Seen(rig, at).Seats.SequenceEqual(["Anna", "Ben"]), "beide sitzen");
        Refused(rig, ben, new TableActMsg(at, TableAct.Move, M("d4e5")), "Ben zieht nicht für Anna");
        Refused(rig, cleo, new TableActMsg(at, TableAct.Move, M("d4e5")), "Zuschauer ziehen nicht");
        Refused(rig, cleo, new TableActMsg(at, TableAct.Resign), "Zuschauer geben nicht auf");
        Refused(rig, cleo, new TableActMsg(at, TableAct.New), "Zuschauer räumen nicht ab");
        Refused(rig, ben, new TableActMsg(at, TableAct.Undo), "zu zweit nimmt niemand zurück");
        Assert.Eventually(() => cleo.MatchAt(at) is { Game.History.Count: 2 }, Pump, "Cleo sieht beide Züge");
        using (var late = Join(rig, "Dora", 2.5, 1.5)) Assert.Eventually(() => late.MatchAt(at) is { Game.History.Count: 2 }, () => { Pump(); late.Poll(_ => { }); }, "wer später kommt, auch");

        ben.SendContent(new TableActMsg(at, TableAct.Draw));
        Assert.Eventually(() => Seen(rig, at).DrawBy == 1, Pump, "Ben bietet Unentschieden");
        Moves(rig, rig.Client, at, "d4e5");
        Assert.Equal(-1, Seen(rig, at).DrawBy, "Anna zog lieber");
        ben.SendContent(new TableActMsg(at, TableAct.Draw));
        Assert.Eventually(() => Seen(rig, at).DrawBy == 1, Pump, "noch einmal");
        rig.Client.SendContent(new TableActMsg(at, TableAct.Draw));
        Assert.Eventually(() => Seen(rig, at).Game is { Over: true, Winner: -1, Reason: EndReason.Agreed }, Pump, "angenommen");
        Refused(rig, rig.Client, new TableActMsg(at, TableAct.Move, M("a3b4")), "vorbei ist vorbei");
        cleo.SendContent(new TableActMsg(at, TableAct.New));
        Assert.Eventually(() => Seen(rig, at).IsFresh && Seen(rig, at).Seats.All(s => s == ""), Pump, "ein fertiges Spiel räumt jeder weg");

        // Nicht zu weit weg, nicht durch Wände, und abgebaut ist alles weg
        Moves(rig, rig.Client, at, "c3d4");
        cleo.SendMove(new Vec3d(rig.O.X + 20, rig.O.Y, rig.O.Z), East, 0);
        rig.Settle();
        Refused(rig, cleo, new TableActMsg(at, TableAct.Move, M("b6a5")), "außer Reichweite");
        rig.Server.SetBlocks([(at, BlockIds.Air)]);
        Assert.Eventually(() => rig.Server.GameDataForTest(at) is null && rig.Client.MatchAt(at) is null, Pump, "mit dem Brett ist die Partie weg");
    }

    [Test]
    public static void TheServerRollsTheDice()
    {
        using var rig = new Rig();
        var at = Board(rig, GameBlock.Backgammon);
        Refused(rig, rig.Client, new TableActMsg(at, TableAct.Move, new GameMove(TableGame.Roll, 6, 6)), "eigene Würfel gelten nicht");
        Refused(rig, rig.Client, new TableActMsg(at, TableAct.Move, new GameMove(23, 17, 6)), "erst würfeln");
        rig.Client.SendContent(new TableActMsg(at, TableAct.Roll));
        Assert.Eventually(() => Seen(rig, at).Game is BackgammonGame { Opening: false } g && g.Dice.A != g.Dice.B, rig.Pump, "der erste Wurf");
        Refused(rig, rig.Client, new TableActMsg(at, TableAct.Roll), "nicht zweimal");
        Refused(rig, rig.Client, new TableActMsg(at, TableAct.Undo), "gewürfelt bleibt gewürfelt");
        var move = Seen(rig, at).Game.Legal()[0];
        rig.Client.SendContent(new TableActMsg(at, TableAct.Move, move));
        Assert.Eventually(() => Seen(rig, at).Game.History.Count == 2, rig.Pump, "gezogen");
        rig.Client.SendContent(new TableActMsg(at, TableAct.Resign));
        Assert.Eventually(() => Seen(rig, at).Game is { Reason: EndReason.Resigned }, rig.Pump, "aufgegeben");
    }

    [Test]
    public static void BoardsStandOnTables()
    {
        using var rig = new Rig();
        var table = rig.At(2, 0);
        foreach (ushort wood in BlockRegistry.All.Where(d => d.Key is "table" or "oak_table" or "table_oak" || d.Name == "Tisch").Select(d => d.Id).Take(1).DefaultIfEmpty(BlockIds.Planks))
        {
            rig.Build((table.Offset(0, -1, 0), BlockIds.Stone), (table, wood), (table.Offset(0, 1, 0), BlockIds.Air), (rig.At(0, -1), BlockIds.Stone));
            rig.Hold(GameIds.Make(GameBlock.Chess), 1);
            rig.Place(table.Offset(0, 1, 0), 2, GameIds.Make(GameBlock.Chess, 1), $"auf {BlockRegistry.Get(wood).Name}");
        }
    }

    // ---------------- Kegelbahn ----------------

    /// <summary>Eine Bahn nach Osten: <paramref name="length"/> Stücke ab zwei Blöcke vor Anna, Kegelstand und Fang.</summary>
    private static BlockPos Alley(Rig rig, int length = 4, bool catcher = true)
    {
        var parts = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= length + 4; x++)
            for (int z = -1; z <= 1; z++)
            {
                parts.Add((rig.At(x, -1, z), BlockIds.Stone));
                for (int y = 0; y <= 2; y++) parts.Add((rig.At(x, y, z), BlockIds.Air));
            }
        rig.Build([.. parts]);
        parts.Clear();
        for (int x = 1; x <= length; x++) parts.Add((rig.At(x), GameIds.Make(GameBlock.Lane, 1)));
        parts.Add((rig.At(length + 1), GameIds.Make(GameBlock.PinDeck, 1)));
        if (catcher) parts.Add((rig.At(length + 2), GameIds.Make(GameBlock.Catcher, 1)));
        rig.Build([.. parts]);
        return rig.At(length + 1);
    }

    private static PinDeckState Deck(Rig rig, BlockPos at) => PinDeckState.Unpack(rig.Client.GameData.GetValueOrDefault(at));

    private static ScoreSheet Sheet(Rig rig, BlockPos at) => ScoreSheet.Unpack(rig.Client.GameData.GetValueOrDefault(at));

    [Test]
    public static void ABallKnocksPinsAndTheBoardCounts()
    {
        using var rig = new Rig();
        rig.Server.NoSpreadForTest = true;
        var deck = Alley(rig);
        var wall = rig.At(3, 1, -1);
        rig.Build((wall.Offset(0, 0, -1), BlockIds.Planks), (wall, GameIds.Make(GameBlock.ScoreBoard, 0)));
        rig.Hold(GameIds.Ball, 1);
        rig.Settle();
        rig.Client.SendContent(new BowlMsg(0.6f, East + 0.012f));
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "die Kugel ist aus der Hand");
        Assert.Eventually(() => Deck(rig, deck) is { News: DeckNews.Thrown, Balls: 1 }, rig.Pump, "der Wurf ist vorbei", 25000);
        var state = Deck(rig, deck);
        int fell = PinFall.Pins - state.Standing;
        Assert.True(fell > 0, $"{fell} gefallen");
        Assert.Eventually(() => Sheet(rig, wall).Lines is [{ Name: "Anna", Shots: false }] and var l && l[0].Sum == fell, rig.Pump, "an der Tafel");

        // Kugel zurück, Gefallene weg, alle neu
        rig.Client.UseBlock(rig.At(6));
        Assert.Eventually(() => Deck(rig, deck).Balls == 0 && rig.Total(GameIds.Ball) == 1, rig.Pump, "Kugel zurück");
        rig.Client.UseBlock(deck);
        if (state.Standing > 0) Assert.Eventually(() => Deck(rig, deck) is { News: DeckNews.ByHand, Lying: 0 } d && d.Standing == state.Standing, rig.Pump, "weggeräumt");
        rig.Client.UseBlock(deck);
        Assert.Eventually(() => Deck(rig, deck).Standing == PinFall.Pins, rig.Pump, "alle neun stehen");

        // Die Tafel: Länge einer Runde, abwischen
        rig.Client.SendContent(new ScoreActMsg(wall, ScoreAct.Rounds));
        Assert.Eventually(() => Sheet(rig, wall).PerGame == 20, rig.Pump, "zwanzig Würfe");
        rig.Client.SendContent(new ScoreActMsg(wall, ScoreAct.New));
        Assert.Eventually(() => Sheet(rig, wall).Lines.Count == 0, rig.Pump, "abgewischt");
    }

    [Test]
    public static void BadAlleysAndForgedThrowsAreRefused()
    {
        using var rig = new Rig();
        var deck = Alley(rig, catcher: false);
        rig.Hold(GameIds.Ball, 1);
        rig.Client.SendContent(new BowlMsg(1, East));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Kugelfang")), rig.Pump, "ohne Fang kein Wurf");
        rig.Build((rig.At(6), GameIds.Make(GameBlock.Catcher, 1)));
        rig.Client.SendContent(new BowlMsg(float.NaN, East));
        rig.Client.SendContent(new BowlMsg(1, float.PositiveInfinity));
        rig.Client.SendContent(new BowlMsg(1, East + 3)); // dreht der Bahn den Rücken zu
        rig.Settle(0.6);
        Assert.Equal(GameIds.Ball, rig.Client.Inventory[0].Id, "nichts davon wirft");
        rig.Hold(ItemIds.Stick, 1);
        rig.Client.SendContent(new BowlMsg(1, East));
        rig.Settle();
        Assert.True(rig.Client.Inventory[0].Id == ItemIds.Stick && Deck(rig, deck).Standing == 9, "nur mit Kugel");
    }

    [Test]
    public static void TheMachineSetsPinsAndSendsTheBallBack()
    {
        using var rig = new Rig();
        rig.Server.NoSpreadForTest = true;
        var deck = Alley(rig);
        var rack = rig.At(1, 0, 1);
        rig.Build((deck.Offset(0, 1, 0), GameIds.Make(GameBlock.SetterMotor, 1)), (deck.Offset(0, 1, 1), BlockIds.Battery), (rack, GameIds.Make(GameBlock.BallRack, 1)));
        rig.Server.SetBatteryForTest(deck.Offset(0, 1, 1), 1);
        rig.Settle(1);
        rig.Hold(GameIds.Ball, 1);
        rig.Settle();
        rig.Client.SendContent(new BowlMsg(0.7f, East));
        Assert.Eventually(() => Deck(rig, deck) is { News: DeckNews.Thrown }, rig.Pump, "geworfen", 25000);
        Assert.Eventually(() => Deck(rig, deck) is { News: DeckNews.ByMachine, Standing: 9 }, rig.Pump, "die Maschine stellt auf", 10000);
        Assert.Eventually(() => rig.Client.GameData.GetValueOrDefault(rack) is [1], rig.Pump, "die Kugel liegt im Kasten", 15000);
        rig.Hold(ItemIds.Stick, 1);
        rig.Client.SelectSlot(3);
        rig.Settle();
        rig.Client.UseBlock(rack);
        Assert.Eventually(() => rig.Total(GameIds.Ball) == 1 && rig.Client.GameData.GetValueOrDefault(rack) is [0], rig.Pump, "wieder herausgenommen");
        Assert.Equal(1, rig.Settled(GameIds.Ball), "es bleibt bei einer Kugel");
    }

    [Test]
    public static void TheShaftMachineNeedsPower()
    {
        ushort setter = GameIds.Make(GameBlock.SetterShaft, 0);
        Assert.True(Mechanics.IsMechanical(setter) && Mechanics.Demand(setter) == 2 && PowerNet.HasPort(setter, PowerNet.FacingDir(1)) && !PowerNet.HasPort(setter, PowerNet.FacingDir(3)), "Welle rechts");
        using var rig = new Rig();
        var deck = Alley(rig);
        var top = deck.Offset(0, 1, 0);
        rig.Build((top, GameIds.Make(GameBlock.SetterShaft, 1)));
        rig.Settle(0.5);
        rig.Client.UseBlock(top);
        rig.Stand();
        rig.Client.SendMove(new Vec3d(rig.O.X + 3.5, rig.O.Y + 0.3, rig.O.Z + 0.5), East, 0);
        rig.Settle();
        rig.Client.UseBlock(top);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("fehlt die Kraft")), rig.Pump, "steht still");
        var (x, z) = GameIds.Step(2); // rechts von Osten ist Süden
        rig.Build((top.Offset(x, 0, z), PowerNet.Axle(2)), (top.Offset(2 * x, 0, 2 * z), Rotors.Make(RotorKind.WindLarge, 1, 2)));
        Assert.Eventually(() => rig.Server.PowerAt(top).Supply > 0, rig.Pump, "Kraft", 20000);
        rig.Chats.Clear();
        rig.Client.UseBlock(top);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("ist bereit")), rig.Pump, "bereit");
    }

    // ---------------- Zielscheibe ----------------

    private static BlockPos Target(HuntTests.Field f, GameBlock kind, int far = 6)
    {
        var at = f.Feet.Offset(far, 1, 0);
        var board = f.Feet.Offset(3, 1, -3);
        f.Server.SetBlocks([(at.Offset(0, -1, 0), BlockIds.Planks), (at, GameIds.Make(kind, 1)), (board.Offset(0, 0, -1), BlockIds.Planks), (board, GameIds.Make(GameBlock.ScoreBoard, 0))]);
        Assert.Eventually(() => f.A.World.GetBlock(at) == GameIds.Make(kind, 1) && f.A.World.GetBlock(board) == GameIds.Make(GameBlock.ScoreBoard, 0), f.Pump, "Scheibe steht");
        return at;
    }

    private static TargetState Hits(HuntTests.Field f, BlockPos at) => TargetState.Unpack(f.A.GameData.GetValueOrDefault(at));

    private static List<ScoreLine> Lines(HuntTests.Field f) => ScoreSheet.Unpack(f.A.GameData.GetValueOrDefault(f.Feet.Offset(3, 1, -3))).Lines;

    [Test]
    public static void ArrowsAndSpearsStickCountAndComeOut() => HuntTests.Run(f =>
    {
        var at = Target(f, GameBlock.StrawTarget);
        f.Give(0, ItemIds.LongBow);
        f.Give(1, ItemIds.FlintArrow, 3);
        f.A.SelectSlot(0);
        f.Shoot(HuntTests.East, 0.02, hold: 2);
        Assert.Eventually(() => Hits(f, at).Stuck.Count == 1, f.Pump, "der Pfeil steckt");
        Assert.True(Hits(f, at).Stuck[0] is var m && m.Item == ItemIds.FlintArrow && TargetState.Ring(m.X, m.Y) is var ring && Lines(f) is [{ Shots: true, Name: "Anna" } l] && l.Sum == ring && ring > 0, "und zählt");
        f.Shoot(HuntTests.East, 0.02, hold: 2);
        Assert.Eventually(() => Hits(f, at).Stuck.Count == 2, f.Pump, "der zweite auch");
        f.Give(2, ItemIds.FlintSpear);
        f.A.SelectSlot(2);
        f.Wait(0.3);
        f.Shoot(HuntTests.East, 0.06, hold: 1.5);
        Assert.Eventually(() => Hits(f, at).Stuck.Count == 3 && f.Count(ItemIds.FlintSpear) == 0, f.Pump, "der Speer");

        f.A.SelectSlot(7);
        f.A.SendMove(new Vec3d(f.Feet.X + 3.5, f.Feet.Y, f.Feet.Z + 0.5), (float)HuntTests.East, 0);
        f.Wait(0.3);
        f.A.UseBlock(at);
        Assert.Eventually(() => Hits(f, at).Stuck.Count == 2 && f.Count(ItemIds.FlintSpear) == 1, f.Pump, "der letzte zuerst");
        f.A.SendMove(new Vec3d(f.Feet.X + 3.5, f.Feet.Y, f.Feet.Z + 0.5), (float)HuntTests.East, 0, true);
        f.A.UseBlock(at, true);
        Assert.Eventually(() => Hits(f, at).Stuck.Count == 0 && f.Count(ItemIds.FlintArrow) == 3, f.Pump, "mit Umschalt alle, heil");
    });

    [Test]
    public static void BulletsAndSlingStonesLeaveHoles() => HuntTests.Run(f =>
    {
        var at = Target(f, GameBlock.WoodTarget);
        f.Server.SetSlotForTest("Anna", 0, Hunting.WithLoad(new ItemStack(ItemIds.Musket, 1), ItemIds.LeadBall, 1));
        f.A.SelectSlot(0);
        f.Wait(0.3);
        f.A.Gun(GunAct.Fire, HuntTests.East, 0);
        Assert.Eventually(() => Hits(f, at).Holes.Count == 1 && Lines(f) is [{ Throws.Count: 1 }], f.Pump, "ein Loch, ein Schuss");
        Assert.Equal(0, Hits(f, at).Stuck.Count, "eine Kugel steckt nicht sichtbar");

        f.Give(1, ThrownItems.Sling);
        f.Give(2, ItemIds.StoneChunk, 5);
        f.A.SelectSlot(1);
        f.Wait(0.3);
        for (int i = 0; i < 4 && Hits(f, at).Holes.Count < 2; i++)
        {
            f.Shoot(HuntTests.East, 0.05 + i * 0.03, hold: 1.5);
            f.Wait(1);
        }
        Assert.True(Hits(f, at).Holes.Count == 2, "der Stein auch");
        f.A.SelectSlot(7);
        f.A.SendMove(new Vec3d(f.Feet.X + 3.5, f.Feet.Y, f.Feet.Z + 0.5), (float)HuntTests.East, 0);
        f.Wait(0.3);
        f.A.UseBlock(at);
        Assert.Eventually(() => Hits(f, at).Holes.Count == 0, f.Pump, "zugemacht");
    });
}
