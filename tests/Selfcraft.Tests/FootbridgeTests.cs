using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Hängebrücke: was sich spannen lässt, wie sie trägt und schwankt, Bretter, Tiere und Karren darauf, Landrechte und Spielstand.</summary>
public static class FootbridgeTests
{
    private static Footbridge? Between(BlockPos a, BlockPos b, int make, params BlockPos[] posts) => Footbridge.Between(1, a, b, make, posts.Contains).Bridge;

    private static byte[] Full(Footbridge b) => [.. Enumerable.Repeat((byte)1, b.Boards)];

    // ---------------- Regeln ----------------

    [Test]
    public static void ItNeedsTwoPairsOfPosts()
    {
        BlockPos a = new(0, 20, 0), a2 = new(0, 20, 2), b = new(12, 21, 1), b2 = new(12, 21, 3);
        BlockPos[] all = [a, a2, b, b2];
        foreach (var (p, q) in ((BlockPos, BlockPos)[])[(a, b), (a2, b2), (b, a), (b2, a), (a2, b)])
            Assert.True(Between(p, q, 0, all) is { AlongX: true, Width: 2, Length: 12 } made && made.A == a && made.B == b, $"von {p} nach {q}: immer dieselbe Brücke");
        Assert.True(Between(a, b, 0, a, a2, b) is null && Between(a, b, 0, a, b, b2) is null, "ein Pfosten fehlt");
        Assert.True(Between(a, b, 0, a, a2, b, b2.Offset(0, 0, 1)) is null, "beide Seiten gleich breit");
        Assert.True(Between(new(0, 20, 0), new(2, 20, 0), 0, new(0, 20, 0), new(0, 20, 2), new(2, 20, 0), new(2, 20, 2)) is null, "zu kurz");
        Assert.True(Between(a, new(12, 26, 1), 0, a, a2, new(12, 26, 1), new(12, 26, 3)) is null, "zu steil");
        for (int make = 0; make < 3; make++)
        {
            int most = Footbridge.MostLength[make];
            BlockPos[] P(int l) => [new(3, 20, 0), new(6, 20, 0), new(3, 20, l), new(6, 20, l)];
            Assert.True(Between(P(most)[0], P(most)[2], make, P(most)) is { AlongX: false, Width: 3 } && Between(P(most + 1)[0], P(most + 1)[2], make, P(most + 1)) is null, $"{Footbridge.MakeName(make)}: bis {most}");
        }
        Assert.True(Footbridge.RopeCost(24) is > 12 and < 24 && Footbridge.MostLength is [< 30, _, > 40], "Stahl reicht weiter");
    }

    [Test]
    public static void OneWalksOverItFromBankToBank()
    {
        for (int make = 0; make < 3; make++)
            foreach (int rise in (int[])[0, 3, -3])
                foreach (bool alongX in (bool[])[true, false])
                {
                    int length = Footbridge.MostLength[make] - 4;
                    var map = SpanSite.Empty();
                    BlockPos At(int u, int y, int v) => alongX ? new(u, y, v) : new(v, y, u);
                    void Bank(int u0, int u1, int top)
                    {
                        BlockPos p = At(u0, top, -3), q = At(u1, top, 5);
                        SpanSite.Fill(map, p.X, top - 3, p.Z, q.X, top, q.Z, BlockIds.Stone);
                    }
                    Bank(-4, 0, 39);
                    Bank(length, length + 4, 39 + rise);
                    BlockPos[] posts = [At(0, 40, 0), At(0, 40, 2), At(length, 40 + rise, 0), At(length, 40 + rise, 2)];
                    foreach (var p in posts) map.SetBlock(p, SpanIds.Post);
                    var bridge = Between(posts[0], posts[2], make, posts)!;
                    bridge = bridge with { Planks = Full(bridge) };
                    map.Spans.Put(bridge);
                    foreach (bool back in (bool[])[false, true])
                    {
                        var start = At(back ? length + 2 : -2, back ? 40 + rise : 40, 1);
                        var body = new PlayerBody { Position = start.Center with { Y = start.Y + 0.01 }, Yaw = (alongX ? SpanSite.East : Math.PI) + (back ? Math.PI : 0) };
                        string what = $"{Footbridge.MakeName(make)}, {length} weit, {rise} hoch, {(alongX ? "Ost" : "Süd")}{(back ? " zurück" : "")}";
                        double lowest = 99;
                        bool there = false;
                        for (int i = 0; i < 60 * 30 && !there; i++)
                        {
                            body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
                            double u = bridge.Along(body.Position);
                            lowest = Math.Min(lowest, body.Position.Y);
                            if (u > bridge.From + 1 && u < bridge.To - 1)
                                Assert.True(Math.Abs(body.Position.Y - bridge.Height(u)) < 0.35 && map.Spans.BridgeUnder(body.Position) is not null, $"{what}: bei {u:0.0} auf den Brettern ({body.Position.Y:0.00}, {bridge.Height(u):0.00})");
                            there = back ? u < -1 : u > length + 2;
                        }
                        Assert.True(there, $"{what}: drüben, steht bei {body.Position}");
                        double dip = Math.Min(40, 40 + rise) - lowest;
                        if (rise == 0) Assert.True(Math.Abs(dip - bridge.Sag) < 0.15 && dip > 0.5, $"{what}: in der Mitte {dip:0.00} tiefer");
                    }
                    // schräg gegen das Geländer: Man bleibt auf der Brücke
                    var side = new PlayerBody { Position = bridge.World(length / 2.0, bridge.Height(length / 2.0) + 0.05, bridge.Side(0) + 1), Yaw = (alongX ? SpanSite.East : Math.PI) + 0.9 };
                    for (int i = 0; i < 300; i++) side.Step(map, new MoveInput(1, 0, false, true, false), 1.0 / 60);
                    Assert.True(side.Position.Y > 36, "das Geländer hält");
                }
    }

    [Test]
    public static void AMissingBoardIsAHoleAndASingleGapIsNot()
    {
        var map = SpanSite.Empty();
        BlockPos[] posts = [new(0, 40, 0), new(0, 40, 2), new(10, 40, 0), new(10, 40, 2)];
        var bridge = Between(posts[0], posts[2], 2, posts)!;
        var planks = Full(bridge);
        planks[9] = 0;
        map.Spans.Put(bridge with { Planks = planks });
        bool Falls()
        {
            var body = new PlayerBody { Position = new(2.5, 40.1, 1.5), Yaw = SpanSite.East };
            for (int i = 0; i < 400 && body.Position.X < 9 && body.Position.Y > 30; i++) body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            return body.Position.Y < 38;
        }
        Assert.True(!Falls(), "über ein fehlendes Brett tritt man hinweg");
        planks = (byte[])planks.Clone();
        planks[8] = planks[10] = 0;
        map.Spans.Put(bridge with { Planks = planks });
        Assert.True(Falls(), "durch drei fehlende fällt man");
        // der Blick findet das Loch und das Brett daneben
        var b = map.Spans.Bridge(1)!;
        foreach (int k in (int[])[9, 13])
        {
            var (from, to) = b.BoardAt(k);
            var to1 = new Vec3d((from + to) / 2, b.Height((from + to) / 2) - 0.05, 1.5);
            var eye = to1 + new Vec3d(-1, 1.7, 0);
            Assert.True(b.Hit(eye, (to1 - eye).Normalized(), 5) is { } hit && hit.Board == k, $"Brett {k}");
        }
        Assert.True(map.Spans.Occupied(new(5, 39, 1)) && !map.Spans.Occupied(new(5, 41, 1)) && !map.Spans.Occupied(new(5, 37, 1)), "in die Bretter setzt man nichts, darüber und darunter schon");
    }

    [Test]
    public static void ItSwaysOnlyWhileSomeoneWalks()
    {
        foreach (int make in (int[])[0, 1, 2])
        {
            var bridge = new Footbridge(1, new(0, 40, 0), new(20, 40, 0), true, 2, (byte)make, new byte[40]);
            var sway = new BridgeSway();
            double down = 0, across = 0, jump = 0;
            (double Down, double Across) last = default;
            for (int i = 0; i < 600; i++)
            {
                double at = 1 + i / 60.0 * 1.8;
                sway.Update(bridge, [(1, at, 1, 4)], 1.0 / 60);
                var now = sway.Offset(bridge, at);
                (down, across) = (Math.Max(down, now.Down), Math.Max(across, Math.Abs(now.Across)));
                jump = Math.Max(jump, Math.Max(Math.Abs(now.Down - last.Down), Math.Abs(now.Across - last.Across)));
                last = now;
                Assert.True(sway.Offset(bridge, 0.6) == (0, 0) && sway.Offset(bridge, 20.4) == (0, 0), "an den Ufern liegt sie still");
            }
            Assert.True(down is > 0.03 and < 0.5 && across is > 0.01 and < 0.17, $"{make}: {down:0.00} tief, {across:0.00} quer");
            Assert.True(jump < 0.02, $"{make}: ohne Ruck ({jump:0.000} je Bild)");
            for (int i = 0; i < 60 * 15 && sway.Moves; i++) sway.Update(bridge, [], 1.0 / 60);
            Assert.True(!sway.Moves, $"{make}: kommt zur Ruhe");
        }
    }

    [Test]
    public static void MessagesCarryTheWholeBridge()
    {
        var b = new Footbridge(7, new(-40, 91, -7), new(-30, 90, -6), true, 3, 1, [.. Enumerable.Range(0, 20).Select(i => (byte)(i % 4))]);
        var got = SpanSite.Sent(new BridgeMsg(b)).Bridge;
        Assert.True((got.Id, got.A, got.B, got.AlongX, got.Width, got.Make) == (b.Id, b.A, b.B, b.AlongX, b.Width, b.Make) && got.Planks.SequenceEqual(b.Planks), "Brücke");
        foreach (var msg in (ContentMsg[])[new SpanActMsg(SpanAct.Throw, 3, new(1, -2, 3), -1, new(0.5, 0.25, -1)), new SpanGoneMsg(SpanSort.Car, 9), new SpanStartMsg(null), new SpanStartMsg(new BlockPos(4, 5, 6))])
            Assert.Equal((object)msg, SpanSite.Sent(msg), msg.GetType().Name);
    }

    // ---------------- Im Spiel ----------------

    private const int Length = 12;

    private static BlockPos[] Posts(SmokeTests.Rig rig) => [rig.Feet.Offset(0, 0, -1), rig.Feet.Offset(0, 0, 1), rig.Feet.Offset(Length, 0, -1), rig.Feet.Offset(Length, 0, 1)];

    /// <summary>Schlucht mit Pfosten an beiden Ufern; Anna spannt Seile und legt alle Bretter.</summary>
    private static Footbridge Build(SmokeTests.Rig rig, int make = 0, bool planks = true)
    {
        SpanSite.Canyon(rig, Length);
        var posts = Posts(rig);
        rig.Server.SetBlocks([.. posts.Select(p => (p, SpanIds.Post))]);
        rig.Until(() => posts.All(p => rig.Anna.World.GetBlock(p) == SpanIds.Post), "Pfosten");
        ushort rope = SpanIds.RopeItem(make);
        rig.Hold("Anna", rig.Anna, new ItemStack(rope, 12));
        rig.Anna.SpanDo(SpanAct.Tie, pos: posts[0]);
        rig.Until(() => rig.Anna.SpanStart == posts[0], "angebunden");
        Assert.Equal(12, rig.Anna.Count(rope), "erst die fertige Brücke kostet Seil");
        Go(rig, Length);
        rig.Anna.SpanDo(SpanAct.Tie, pos: posts[3]);
        rig.Until(() => rig.Anna.World.Spans.Bridges.Count == 1 && rig.Anna.SpanStart is null, "gespannt");
        var bridge = rig.Anna.World.Spans.Bridges.First();
        rig.Until(() => rig.Anna.Count(rope) == 12 - Footbridge.RopeCost(bridge.Span), "Seil verbraucht");
        if (!planks) return bridge;
        rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.Planks, 30));
        rig.Anna.SpanDo(SpanAct.FillPlanks, bridge.Id);
        rig.Until(() => rig.Anna.World.Spans.Bridge(bridge.Id)!.Planks.All(p => p == 1) && rig.Anna.Count(BlockIds.Planks) == 30 - bridge.Boards, "alle Bretter");
        return rig.Anna.World.Spans.Bridge(bridge.Id)!;
    }

    private static void Go(SmokeTests.Rig rig, double x, double y = 0, double z = 0, GameClient? who = null)
    {
        var at = new Vec3d(rig.Feet.X + 0.5 + x, rig.Feet.Y + y, rig.Feet.Z + 0.5 + z);
        (who ?? rig.Anna).SendMove(at, 0, 0);
        rig.Until(() => rig.Server.PositionForTest(who is null ? "Anna" : "Bernd") is { } p && (p - at).Length < 0.01, "dort");
    }

    [Test]
    public static void TwoPlayersBuildMendAndCrossIt() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir, two: true);
        var bridge = Build(rig);
        var bernd = rig.Bernd!;
        rig.Until(() => bernd.World.Spans.Bridge(bridge.Id)?.Planks.All(p => p == 1) == true, "Bernd sieht dieselbe");
        // einzelne Bretter: herausnehmen, anderes Holz einsetzen, tauschen
        Go(rig, 3);
        rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.Planks, 2));
        rig.Anna.SpanDo(SpanAct.PryPlank, bridge.Id, value: 6);
        rig.Server.SetSlotForTest("Anna", 1, new ItemStack(Crowbars.Of(Metal.Iron), 1));
        rig.Until(() => rig.Anna.Inventory[1].Id == Crowbars.Of(Metal.Iron), "Brechstange");
        rig.Anna.SelectSlot(1);
        rig.Anna.SpanDo(SpanAct.PryPlank, bridge.Id, value: 6);
        rig.Until(() => bernd.World.Spans.Bridge(bridge.Id)!.Planks[6] == 0 && rig.Anna.Count(BlockIds.Planks) == 3, "nur mit der Brechstange, und nur dieses");
        rig.Anna.SpanDo(SpanAct.PryPlank, bridge.Id, value: 23);
        rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.BirchPlanks, 2));
        rig.Anna.SpanDo(SpanAct.LayPlank, bridge.Id, value: 6);
        rig.Until(() => bernd.World.Spans.Bridge(bridge.Id)!.Planks[6] == 2, "Birke eingesetzt");
        Assert.True(bernd.World.Spans.Bridge(bridge.Id)!.Planks[23] == 1, "das ferne Brett ist außer Reichweite");
        rig.Anna.SpanDo(SpanAct.LayPlank, bridge.Id, value: 7);
        rig.Until(() => rig.Anna.World.Spans.Bridge(bridge.Id)!.Planks[7] == 2 && rig.Anna.Count(BlockIds.BirchPlanks) == 0 && rig.Anna.Count(BlockIds.Planks) == 1, "getauscht, das alte Brett zurück");

        // kein Block in die Bretter
        rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.Stone, 2));
        rig.Anna.RequestPlace(rig.Feet.Offset(4, -1, 0));
        // beide gehen hinüber, auch für den Server
        var a = new SpanSite.Walker(rig.Anna, new(rig.Feet.X - 1.5, rig.Feet.Y + 0.01, rig.Feet.Z + 0.5));
        var b = new SpanSite.Walker(bernd, new(rig.Feet.X - 2.5, rig.Feet.Y + 0.01, rig.Feet.Z + 0.5));
        a.Go(SpanSite.East);
        b.Go(SpanSite.East);
        bool swayed = false;
        rig.Until(() =>
        {
            a.Step();
            b.Step();
            if (a.Body.Position.X > rig.Feet.X + Length + 2) a.Halt();
            if (rig.Anna.SwayAt(a.Body.Position).Length > 0.02) swayed = true;
            return b.Body.Position.X > rig.Feet.X + Length + 1;
        }, "beide drüben");
        Assert.True(Math.Min(a.Lowest, b.Lowest) > rig.Feet.Y - 1.2 && swayed, "über die Bretter, und sie schwankt");
        rig.Until(() => { b.Step(); return rig.Server.PositionForTest("Bernd")!.Value.X > rig.Feet.X + Length + 1; }, "auch beim Server");
        Assert.True(rig.Server.BlockForTest(rig.Feet.Offset(4, -1, 0)) == BlockIds.Air && rig.Anna.Count(BlockIds.Stone) == 2, "kein Block in der Brücke");
        Assert.True(bernd.Stats is null || bernd.Stats.Health >= bernd.Stats.MaxHealth - 0.01f, "ohne Schaden");

        // abbauen: nicht, solange jemand darauf steht
        Go(rig, 4, -0.5, 0, bernd);
        Go(rig, 1);
        rig.Anna.SelectSlot(1);
        rig.Anna.SpanDo(SpanAct.TakeBridge, bridge.Id, value: 1);
        rig.Until(() => rig.Said.Any(t => t.Contains("ist noch jemand")), "Bernd steht darauf");
        Go(rig, -3, 0, 0, bernd);
        Go(rig, -1); // auch Anna selbst nicht
        int before = rig.Anna.Count(BlockIds.Planks);
        rig.Anna.SpanDo(SpanAct.TakeBridge, bridge.Id, value: 1);
        rig.Until(() => bernd.World.Spans.Bridges.Count == 0 && rig.Anna.World.Spans.Bridges.Count == 0, "abgebaut");
        rig.Until(() => rig.Anna.Count(BlockIds.Planks) == before + bridge.Boards - 2 && rig.Anna.Count(BlockIds.BirchPlanks) == 2, "alle Bretter zurück");
    });

    [Test]
    public static void AnimalsAndCartsCrossIt() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        var bridge = Build(rig, make: 2);
        var f = rig.Feet;
        // ein zahmes Schaf steht mitten darauf und bleibt eine Weile oben
        int sheep = rig.Server.SpawnAnimalForTest(EntityKind.Sheep, 0, bridge.World(f.X + 6, bridge.Height(f.X + 6) + 0.1, f.Z + 0.5), 8);
        // den Karren zieht Anna hinüber
        rig.Hold("Anna", rig.Anna, new ItemStack(ItemIds.Cart, 1));
        Go(rig, -2);
        rig.Anna.UseBlock(f.Offset(-1, -1, 0));
        rig.Until(() => rig.Server.Carts().Length == 1 && rig.Anna.Entities.Values.Any(e => e.Kind == EntityKind.Cart), "Karren steht");
        int cart = rig.Anna.Entities.Values.First(e => e.Kind == EntityKind.Cart).Id;
        rig.Anna.UseEntity(cart, shift: true);
        rig.Until(() => rig.Server.Carts()[0].Item3, "angespannt");
        var a = new SpanSite.Walker(rig.Anna, new(f.X + 0.5, f.Y + 0.05, f.Z + 0.5));
        double low = 99, sheepLow = 99;
        rig.Until(() =>
        {
            a.Step();
            // wie ein Mensch: Er wartet, wenn der Karren zurückbleibt, und kehrt am Schaf nicht um
            var at = rig.Server.Carts()[0].Item2;
            if (a.Body.Position.X - at.X < 4 && a.Body.Position.X < f.X + Length + 4) a.Go(SpanSite.East); else a.Halt();
            low = Math.Min(low, at.Y - f.Y);
            if (rig.Server.AnimalPositionForTest(sheep) is { } s) sheepLow = Math.Min(sheepLow, s.Y - f.Y);
            return at.X > f.X + Length + 0.6;
        }, "der Karren ist drüben");
        Assert.True(low > -1.2, $"er fiel nicht hinab ({low:0.00})");
        Assert.True(sheepLow > -1.2, $"das Schaf auch nicht ({sheepLow:0.00})");
        // und es läuft nicht durch das Geländer: eine Weile hin und her
        var until = DateTime.UtcNow.AddSeconds(4);
        while (DateTime.UtcNow < until)
        {
            rig.Pump();
            if (rig.Server.AnimalPositionForTest(sheep) is { } s) Assert.True(s.Y > f.Y - 1.2, $"auf der Brücke oder am Ufer ({s})");
            Thread.Sleep(20);
        }
    });

    [Test]
    public static void ItSurvivesARestartAndFallsWithAPost() => SmokeTests.In(dir =>
    {
        Footbridge bridge;
        BlockPos f;
        using (var rig = new SmokeTests.Rig(dir))
        {
            bridge = Build(rig, make: 1, planks: false);
            f = rig.Feet;
            rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.Planks, 3));
            rig.Anna.SpanDo(SpanAct.FillPlanks, bridge.Id);
            rig.Until(() => rig.Anna.World.Spans.Bridge(bridge.Id)!.Planks.Count(p => p == 1) == 3, "nur drei Bretter da");
            Assert.True(rig.Anna.World.Spans.Bridge(bridge.Id)!.Planks[^3..].All(p => p == 1), "vom Ufer aus, an dem sie steht");
        }
        using var server = new GameServer(MechanicsTests.Options(dir));
        server.Start();
        server.NoSightForTest = true;
        using var client = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        void Later(Func<bool> done, string what) => Assert.Eventually(done, () => client.Poll(_ => { }), what, 15000);
        Later(() => client.World.Spans.Bridges.Count == 1 && client.World.HasChunk(f.Chunk) && client.World.HasChunk(f.Offset(Length, 0, 0).Chunk), "gespeichert");
        var again = client.World.Spans.Bridges.First();
        Assert.True((again.A, again.B, again.Make, again.Width) == (bridge.A, bridge.B, bridge.Make, bridge.Width) && again.Planks.Count(p => p == 1) == 3, "unverändert");
        server.SetBlocks((again.B, BlockIds.Air));
        Later(() => client.World.Spans.Bridges.Count == 0, "ohne Pfosten keine Brücke");
        Later(() => server.LooseItemCount(SpanIds.Chain) == Footbridge.RopeCost(bridge.Span) && server.LooseItemCount(BlockIds.Planks) == 3, "Kette und Bretter liegen da");
    });

    [Test]
    public static void OnClaimedLandOnlyItsOwnerBuilds() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir, two: true);
        var bridge = Build(rig);
        var f = rig.Feet;
        Go(rig, 0);
        foreach (string line in (string[])["/land claim new", "/land claim start", "/land claim end", "/land claim grow east 4", "/land claim grow west 2", "/land claim grow south 3", "/land claim grow north 3",
                     "/land claim grow up 4", "/land claim grow down 4", "/land claim add", "/land claim save Ufer"]) rig.Anna.SendChat(line);
        rig.Until(() => rig.Server.ClaimOwnerForTest(f.Offset(3, 0, 0)) == "Anna", "beansprucht");
        var bernd = rig.Bernd!;
        Go(rig, 2, 0, 0, bernd);
        rig.Hold("Bernd", bernd, new ItemStack(Crowbars.Of(Metal.Iron), 1));
        bernd.SpanDo(SpanAct.PryPlank, bridge.Id, value: 4);
        bernd.SpanDo(SpanAct.TakeBridge, bridge.Id, value: 4);
        rig.Hold("Bernd", bernd, new ItemStack(BlockIds.BirchPlanks, 9));
        bernd.SpanDo(SpanAct.LayPlank, bridge.Id, value: 4);
        rig.Hold("Bernd", bernd, new ItemStack(ItemIds.Rope, 9));
        bernd.SpanDo(SpanAct.Tie, pos: Posts(rig)[0]);
        // eine Antwort danach zeigt, dass alles davor verarbeitet ist
        Go(rig, 2.5, 0, 0, bernd);
        Assert.True(rig.Server.SpansForTest(s => s.Bridge(bridge.Id)?.Planks.All(p => p == 1)) == true && bernd.SpanStart is null && bernd.Count(BlockIds.BirchPlanks) + bernd.Count(ItemIds.Rope) == 9, "Bernd ändert nichts");
        // hinter der Grenze schon
        Go(rig, 9, 0, 0, bernd);
        rig.Hold("Bernd", bernd, new ItemStack(Crowbars.Of(Metal.Iron), 1));
        bernd.SpanDo(SpanAct.PryPlank, bridge.Id, value: 18);
        rig.Until(() => rig.Server.SpansForTest(s => s.Bridge(bridge.Id)!.Planks[18]) == 0, "drüben gehört es niemandem");
    });
}
