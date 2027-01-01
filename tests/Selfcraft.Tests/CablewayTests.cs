using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Seilbahn: Tragseile und Strecken, Gleiten mit der Laufrolle, Gondel, Lastkorb mit Trichtern, Kraft und Spielstand.</summary>
public static class CablewayTests
{
    private static CableEnd End(int x, int y, int z, int facing = 0, int station = 0) => new(new(x, y, z), (byte)facing, (byte)station);

    // ---------------- Regeln ----------------

    [Test]
    public static void ALineRunsOverAllSupportsFromEitherEnd()
    {
        var spans = new SpanMap();
        CableEnd a = End(0, 50, 0, 0, 1), b = End(20, 54, 1), c = End(45, 50, 0), d = End(60, 46, 2, 0, 2);
        spans.Put(new Cable(1, a, b, 2));
        spans.Put(new Cable(2, c, b, 2)); // verkehrt herum gespannt
        Assert.True(spans.LineFrom(a.Pos) is { Carries: true, End.Station: 0 }, "bis zur letzten Stütze");
        spans.Put(new Cable(3, c, d, 2));
        CableLine line = spans.LineFrom(a.Pos)!, back = spans.LineFrom(d.Pos)!;
        Assert.True(line.Carries && line.End.Pos == d.Pos && back.End.Pos == a.Pos && Math.Abs(line.Length - back.Length) < 1e-9, "ganz hinüber, von beiden Enden");
        for (double s = 0; s <= line.Length; s += 0.1)
        {
            Assert.True((line.At(s) - back.At(line.Length - s)).Length < 1e-6, $"dieselbe Bahn bei {s:0.0}");
            Assert.True((line.At(s + 0.1) - line.At(s)).Length is < 0.15, $"ohne Sprung bei {s:0.0}");
        }
        var car = new CableCar(9, CarKind.Gondola, a.Pos);
        spans.Put(car);
        Assert.True(spans.LineAt(d.Pos) is var (same, hung) && hung == car && same.Start.Pos == a.Pos, "auch von der anderen Station gefunden");
        var two = (car.Seat(line, 30, 0), car.Seat(line, 30, 1));
        Assert.True((two.Item1 - two.Item2).Length is > 0.8 and < 1.4, "zwei Plätze gegenüber");
        spans.Put(new Cable(3, c, d, 0));
        Assert.True(spans.LineFrom(a.Pos) is { Carries: false }, "ein Stück Hanf trägt kein Fahrzeug");
        spans.RemoveCable(2);
        Assert.True(spans.LineFrom(a.Pos)!.End.Pos == b.Pos, "unterbrochen");
    }

    [Test]
    public static void TheTrolleyGlidesDownAndOverSupports()
    {
        var map = SpanSite.Empty();
        SpanSite.Fill(map, -40, 32, -6, 60, 32, 6, BlockIds.Stone);
        map.Spans.Put(new Cable(1, End(-20, 60, 2), End(5, 50, 2), 0));
        map.Spans.Put(new Cable(2, End(30, 42, 2), End(5, 50, 2), 2));
        var (cable, t) = map.Spans.CableInReach(new(-18, 57.5, 0.5), 4)!.Value;
        var body = new PlayerBody { Position = new(-18, 56.5, 0.5), Yaw = SpanSite.East };
        Assert.True(body.HangOn(map, cable, t) && body.Ride is not null, "eingehängt");
        double fastest = 0, last = body.Position.X, seconds = 0;
        var at = body.Position;
        while (body.Ride is not null && seconds < 30)
        {
            body.Step(map, default, 1.0 / 60);
            seconds += 1.0 / 60;
            if (body.Ride is null) break;
            Assert.True((body.Position - at).Length < 0.5, $"ohne Sprung bei {body.Position}");
            at = body.Position;
            fastest = Math.Max(fastest, body.Velocity.Length);
            Assert.True(map.Spans.CableAbove(body.Position, 1.2) is not null, "immer unter dem Seil");
        }
        Assert.True(body.Position.X > 27 && fastest is > 3 and < 13.1, $"bis ans Ende des zweiten Seils ({body.Position}, {fastest:0.0} Blöcke/s, {seconds:0.0} s)");
        // ohne Gefälle zieht man sich mit den Händen weiter, und wer springt, lässt los
        map.Spans.Put(new Cable(3, End(-20, 45, -3), End(0, 45, -3), 2));
        var flat = map.Spans.CableOf(3)!;
        body.Position = flat.Point(0.55) with { Y = flat.Point(0.55).Y - 2.2 };
        Assert.True(body.HangOn(map, flat, 0.55), "am ebenen Seil");
        double from = body.Position.X;
        for (int i = 0; i < 120; i++) body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
        Assert.True(body.Position.X - from is > 1 and < 3.5 && body.Ride is not null, $"von Hand {body.Position.X - from:0.0} Blöcke in zwei Sekunden");
        body.Step(map, new MoveInput(0, 0, true, false, false), 1.0 / 60);
        Assert.True(body.Ride is null, "losgelassen");
        // hinter dem Seil eine Wand: Er bleibt davor hängen, statt hineinzugleiten
        SpanSite.Fill(map, -2, 33, -6, -2, 60, 6, BlockIds.Stone);
        Assert.True(body.HangOn(map, flat, 0.5), "noch einmal");
        for (int i = 0; i < 1200 && body.Ride is not null; i++)
        {
            body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            Assert.True(!PlayerBody.Collides(map, body.Position), "nie in der Wand");
        }
    }

    [Test]
    public static void MessagesCarryCablesAndCars()
    {
        var cable = new Cable(4, End(-3, 70, 9, 3, 1), End(8, 71, -20, 1, 2), 2);
        Assert.Equal(cable, SpanSite.Sent(new CableMsg(cable)).Cable, "Seil");
        var car = new CableCar(5, CarKind.Basket, new(1, 2, 3)) { D = 12.5, Speed = -2, Goal = -1 };
        car.Riders[1] = 7;
        car.Cargo[2] = new ItemStack(BlockIds.Stone, 33);
        var got = SpanSite.Sent(CarMsg.Of(car));
        Assert.True((got.Id, got.Car, got.Home, got.D, got.Speed, got.Goal) == (5, CarKind.Basket, car.Home, 12.5f, -2f, (sbyte)-1) && got.Riders.SequenceEqual(car.Riders) && got.Cargo[2] == car.Cargo[2] && got.Cargo[0].IsEmpty, "Fahrzeug");
    }

    // ---------------- Im Spiel ----------------

    private const int Long = 16;

    /// <summary>
    /// Ebener Platz, der Antrieb im Norden, die Umlenkstation <see cref="Long"/> Blöcke südlich, beide mit dem Ausleger nach Osten und <paramref name="up"/> Blöcke über dem Boden; das Seil
    /// läuft bei x = 2. Die Welle des Antriebs zeigt nach Westen.
    /// </summary>
    private static (BlockPos Drive, BlockPos Turn) Build(SmokeTests.Rig rig, ushort? car = null, bool power = false, int up = 2, (BlockPos, ushort)[]? more = null)
    {
        var f = rig.Feet;
        TestSite.Clear(rig.Server, rig.Anna, f.Offset(-6, 0, -6), f.Offset(6, 9, Long + 6), rig.Pump);
        BlockPos drive = f.Offset(0, up, 0), turn = f.Offset(0, up, Long);
        var blocks = new Dictionary<BlockPos, ushort>();
        for (int x = -6; x <= 6; x++)
        for (int z = -6; z <= Long + 6; z++) blocks[f.Offset(x, -1, z)] = BlockIds.Stone;
        foreach (var at in (BlockPos[])[drive, turn])
            for (int y = 1; y <= up; y++) blocks[at.Offset(0, -y, 0)] = BlockIds.Stone;
        foreach (var (at, id) in ((BlockPos, ushort)[])[(drive, SpanIds.Drive + 1), (turn, SpanIds.Turn + 1), .. more ?? []]) blocks[at] = id;
        rig.Server.SetBlocks([.. blocks.Select(b => (b.Key, b.Value))]);
        rig.Until(() => blocks.All(b => rig.Anna.World.GetBlock(b.Key) == b.Value), "Stationen stehen");
        rig.Hold("Anna", rig.Anna, new ItemStack(SpanIds.SteelRope, 16));
        Go(rig, 2, 0);
        rig.Anna.SpanDo(SpanAct.Tie, pos: drive);
        rig.Until(() => rig.Anna.SpanStart == drive, "angebunden");
        Go(rig, 2, Long);
        rig.Anna.SpanDo(SpanAct.Tie, pos: turn);
        rig.Until(() => rig.Anna.World.Spans.Cables.Count == 1 && rig.Anna.Count(SpanIds.SteelRope) == 16 - Cable.Cost(rig.Anna.World.Spans.Cables.First().Length), "gespannt");
        Go(rig, 2, 0);
        if (power)
        {
            rig.Server.SetBlocks((drive.Offset(-1, 0, 0), BlockIds.Axle));
            MechanicsTests.Stream(rig.Server, drive.Offset(-2, 0, 0));
            rig.Until(() => rig.Server.PowerAt(drive).Supply > 0, "Kraft am Antrieb");
        }
        if (car is { } item)
        {
            rig.Hold("Anna", rig.Anna, new ItemStack(item, 1));
            rig.Anna.SpanDo(SpanAct.HangCar, pos: drive);
            rig.Until(() => rig.Anna.World.Spans.Cars.Count == 1 && rig.Anna.Inventory[0].IsEmpty, "das Fahrzeug hängt");
        }
        return (drive, turn);
    }

    private static void Go(SmokeTests.Rig rig, double x, double z, GameClient? who = null)
    {
        var at = new Vec3d(rig.Feet.X + 0.5 + x, rig.Feet.Y, rig.Feet.Z + 0.5 + z);
        (who ?? rig.Anna).SendMove(at, 0, 0);
        rig.Until(() => rig.Server.PositionForTest(who is null ? "Anna" : "Bernd") is { } p && (p - at).Length < 0.01, "dort");
    }

    private static double D(GameServer server) => server.SpansForTest(s => s.Cars.First().D);

    [Test]
    public static void TheGondolaCarriesTwoAcross() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir, two: true);
        var (drive, turn) = Build(rig, SpanIds.Gondola, power: true);
        var bernd = rig.Bernd!;
        var car = rig.Anna.World.Spans.Cars.First();
        double length = rig.Anna.World.Spans.LineFrom(car.Home)!.Length - CableCar.Stop;
        Go(rig, 2.9, 1.5, bernd);
        rig.Anna.SpanDo(SpanAct.Board, car.Id);
        bernd.SpanDo(SpanAct.Board, car.Id);
        rig.Until(() => rig.Anna.CarSeatOf(rig.Anna.PlayerId) is not null && rig.Anna.CarSeatOf(bernd.PlayerId) is not null && bernd.CarSeatOf(rig.Anna.PlayerId) is not null, "beide sitzen, für beide");
        Assert.True(rig.Anna.CarSeatOf(rig.Anna.PlayerId)!.Value.Seat != rig.Anna.CarSeatOf(bernd.PlayerId)!.Value.Seat, "auf zwei Plätzen");
        var a = new SpanSite.Walker(rig.Anna, rig.Server.PositionForTest("Anna")!.Value);
        var b = new SpanSite.Walker(bernd, rig.Server.PositionForTest("Bernd")!.Value);
        rig.Anna.SpanDo(SpanAct.SendCar, car.Id);
        double fastest = 0, apart = 0;
        bool refused = false;
        rig.Until(() =>
        {
            a.Step();
            b.Step();
            fastest = Math.Max(fastest, Math.Abs(car.Speed));
            apart = Math.Max(apart, (a.Body.Position - rig.Server.PositionForTest("Anna")!.Value).Length);
            // mitten über dem Platz geht es nicht hinaus: Dort ist sie in Fahrt
            if (!refused && car.D > 5) { refused = true; rig.Anna.SpanDo(SpanAct.TakeCar, car.Id); }
            return car.Docked(rig.Anna.World.Spans.LineFrom(car.Home)!) == 1 && D(rig.Server) == length;
        }, "drüben");
        Assert.True(fastest is > CableCar.HandSpeed + 0.5 and <= CableCar.ShaftSpeed * 1.3, $"mit der Welle schneller als von Hand ({fastest:0.0})");
        Assert.True(apart < 1.2, $"Spiel und Server fahren gemeinsam ({apart:0.00})");
        Assert.True(rig.Anna.World.Spans.Cars.Count == 1, "in Fahrt nimmt sie keiner ab");
        rig.Anna.SpanDo(SpanAct.Leave);
        rig.Until(() => rig.Anna.CarSeatOf(rig.Anna.PlayerId) is null, "ausgestiegen");
        rig.Until(() => rig.Server.PositionForTest("Anna") is { } p && Math.Abs(p.Y - rig.Feet.Y) < 0.05 && Math.Abs(p.Z - rig.Feet.Z - 0.5 - Long) < 2.5, "auf festem Boden neben der Station");
        // sitzt noch jemand darin, nimmt sie keiner ab; wer das Spiel verlässt, macht den Platz frei
        rig.Anna.SelectSlot(5);
        rig.Anna.SpanDo(SpanAct.TakeCar, car.Id);
        rig.Until(() => rig.Said.Any(t => t.Contains("sitzt noch jemand")), "Bernd sitzt");
        bernd.Dispose();
        rig.Until(() => car.Empty, "Bernd ist weg");
        // der Hebel an der anderen Station ruft sie zurück
        Go(rig, 2, 1);
        rig.Anna.SpanDo(SpanAct.SendCar, pos: drive);
        rig.Until(() => { a.Step(); return D(rig.Server) == CableCar.Stop; }, "zurückgerufen");
        Go(rig, 2.9, 1);
        rig.Anna.SelectSlot(5);
        rig.Until(() => rig.Server.SpansForTest(s => s.Cars.First().Speed) == 0, "steht");
        rig.Anna.SpanDo(SpanAct.TakeCar, car.Id);
        rig.Until(() => rig.Anna.World.Spans.Cars.Count == 0 && rig.Anna.Count(SpanIds.Gondola) == 1, "abgenommen");
    });

    [Test]
    public static void TheBasketHaulsBetweenHoppers() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        var f = rig.Feet;
        // Der Korb hängt zwei Blöcke unter dem Ausleger, also einen über dem Boden: ein Block vor der Seilscheibe: im Norden ein Trichter über seinem hinteren Ende, im Süden einer unter ihm
        BlockPos from = f.Offset(2, 2, 0), into = f.Offset(2, -1, Long - 1);
        Build(rig, SpanIds.Basket, up: 3, more: [(from, BlockIds.Hopper), (f.Offset(2, 0, Long - 1), BlockIds.Hopper), (into, BlockIds.Chest)]);
        int Box(BlockPos at, ushort id) => rig.Server.ContainerSlotsForTest(at).Where(s => s.Id == id).Sum(s => s.Count);
        int Aboard() => rig.Server.SpansForTest(s => s.Cars.First().Cargo.Where(c => !c.IsEmpty).Sum(c => c.Count));
        var car = rig.Anna.World.Spans.Cars.First();
        // von Hand hinein und wieder heraus
        rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.Dirt, 20));
        rig.Anna.SpanDo(SpanAct.Load, car.Id);
        rig.Until(() => Aboard() == 20 && rig.Anna.Inventory[0].IsEmpty && car.Cargo.Any(c => c.Count == 20), "von Hand beladen");
        rig.Anna.SpanDo(SpanAct.TakeCar, car.Id);
        rig.Until(() => rig.Said.Any(t => t.Contains("nicht leer")), "voll bleibt er hängen");
        rig.Anna.SpanDo(SpanAct.Load, car.Id);
        rig.Until(() => Aboard() == 0 && rig.Anna.Count(BlockIds.Dirt) == 20, "und entladen");

        // durch den Trichter in den Korb
        rig.Server.PutInContainerForTest(from, 0, new ItemStack(BlockIds.Stone, 5));
        rig.Until(() => Aboard() == 5, "der Trichter füllt den Korb");
        Assert.True(rig.Server.LooseItemCount(BlockIds.Stone) == 0, "nichts fällt daneben");
        rig.Anna.SpanDo(SpanAct.SendCar, pos: f.Offset(0, 3, 0));
        Assert.Eventually(() => D(rig.Server) > CableCar.Stop, rig.Pump, "er fährt von Hand", 15000);
        Assert.Eventually(() => Box(into, BlockIds.Stone) == 5, rig.Pump, "drüben leert ihn der Trichter in die Kiste", 60000);
        Assert.True(Aboard() == 0, "der Korb ist leer");
        // ist der Korb fort, bleibt alles im Trichter, statt herauszufallen
        rig.Server.PutInContainerForTest(from, 0, new ItemStack(BlockIds.Stone, 4));
        for (int i = 0; i < 60; i++) { rig.Pump(); Thread.Sleep(10); }
        Assert.True(rig.Server.LooseItemCount(BlockIds.Stone) == 0 && Box(from, BlockIds.Stone) == 4, "er wartet auf den Korb");
    });

    [Test]
    public static void OnAShaftItShuttlesAndGoesOnWithoutChunks() => SmokeTests.In(dir =>
    {
        BlockPos f;
        double d, length;
        using (var rig = new SmokeTests.Rig(dir))
        {
            Build(rig, SpanIds.Basket, power: true, up: 3);
            f = rig.Feet;
            length = rig.Anna.World.Spans.LineFrom(rig.Anna.World.Spans.Cars.First().Home)!.Length - CableCar.Stop;
            rig.Until(() => D(rig.Server) > CableCar.Stop + 1, "von selbst los");
            // alle fort: Die Chunks gehen, der Korb kommt trotzdem an
            var away = new Vec3d(f.X + 900, 120, f.Z + 0.5);
            rig.Anna.SendChat(FormattableString.Invariant($"/tp {away.X} {away.Y} {away.Z}"));
            Assert.Eventually(() => !rig.Server.IsLoadedForTest(f.Offset(2, 0, 0)) && D(rig.Server) is var now && (now == CableCar.Stop || now == length), rig.Pump, "ohne Chunks an einer Station", 60000);
            d = D(rig.Server);
            for (int i = 0; i < 40; i++) { rig.Pump(); Thread.Sleep(10); }
            Assert.True(D(rig.Server) == d, "dort wartet er, bis jemand kommt");
        }
        using var server = new GameServer(MechanicsTests.Options(dir));
        server.Start();
        using var client = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        Assert.Eventually(() => client.World.Spans.Cars.Count == 1 && client.World.Spans.Cables.Count == 1, () => client.Poll(_ => { }), "gespeichert", 15000);
        Assert.True(client.World.Spans.Cars.First() is { Kind: CarKind.Basket } car && Math.Abs(car.D - d) < 0.01, "an ihrer Stelle");
    });

    [Test]
    public static void WithoutASupportEverythingComesDownSafely() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        var (drive, turn) = Build(rig);
        // ohne Gondel am falschen Seil: erklärt, was fehlt
        rig.Hold("Anna", rig.Anna, new ItemStack(SpanIds.Gondola, 1));
        rig.Server.SetBlocks((rig.Feet.Offset(2, 1, 8), BlockIds.Stone));
        rig.Anna.SpanDo(SpanAct.HangCar, pos: drive);
        rig.Until(() => rig.Said.Any(t => t.Contains("auf der Strecke im Weg")), "ein Block auf der Strecke");
        rig.Server.SetBlocks((rig.Feet.Offset(2, 1, 8), BlockIds.Air));
        rig.Anna.SpanDo(SpanAct.HangCar, pos: drive);
        rig.Until(() => rig.Anna.World.Spans.Cars.Count == 1, "hängt");
        var car = rig.Anna.World.Spans.Cars.First();
        var before = rig.Server.PositionForTest("Anna")!.Value;
        rig.Anna.SpanDo(SpanAct.Board, car.Id);
        rig.Until(() => rig.Anna.CarSeatOf(rig.Anna.PlayerId) is not null, "sitzt");
        rig.Anna.SpanDo(SpanAct.SendCar, car.Id);
        rig.Until(() => D(rig.Server) > 2, "von Hand geht es auch");
        // ein Block mitten auf der Strecke hält sie an, weg damit, und es geht weiter
        rig.Server.SetBlocks((rig.Feet.Offset(2, 1, 8), BlockIds.Stone));
        rig.Until(() => rig.Said.Any(t => t.Contains("Die Seilbahn steht")), "sie hält davor");
        double stood = D(rig.Server);
        Assert.True(stood < 7.4, $"vor dem Block ({stood:0.0})");
        rig.Server.SetBlocks((rig.Feet.Offset(2, 1, 8), BlockIds.Air));
        rig.Until(() => D(rig.Server) > stood + 0.5, "und fährt weiter");
        rig.Server.SetBlocks((turn, BlockIds.Air));
        rig.Until(() => rig.Anna.World.Spans.Cables.Count == 0 && rig.Anna.World.Spans.Cars.Count == 0, "alles herunter");
        rig.Until(() => rig.Server.LooseItemCount(SpanIds.Gondola) == 1 && rig.Server.LooseItemCount(SpanIds.SteelRope) == Cable.Cost(rig.Server.SpansForTest(_ => (double)Long)), "liegt an der Station");
        rig.Until(() => rig.Server.PositionForTest("Anna") is { } p && Math.Abs(p.Y - rig.Feet.Y) < 0.1, $"Anna steht auf dem Boden (eingestiegen bei {before})");
    });
}
