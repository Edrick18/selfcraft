using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Töpferscheibe (Paket Kiln): Regeln, Geschick, Antriebe, Ton und Stück auf dem Server.</summary>
public static class PotteryWheelTests
{
    private static Rig OnFloor()
    {
        var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        rig.Build([.. from x in Enumerable.Range(-2, 10) from z in Enumerable.Range(-3, 7) select (rig.At(x, -1, z), BlockIds.Stone),
            .. from x in Enumerable.Range(-1, 8) from y in Enumerable.Range(0, 4) from z in Enumerable.Range(-2, 5) select (rig.At(x, y, z), BlockIds.Air)]);
        return rig;
    }

    private static int Form(ushort raw) => PotteryWheel.FormOf(raw);

    private static int Form(WareForm form) => PotteryWheel.FormOf(KilnIds.RawWare(form));

    /// <summary>Annas Blick, <paramref name="off"/> Pixel über dem Ziel.</summary>
    private static void Look(Rig rig, BlockPos wheel, double off = 0)
    {
        var at = new Vec3d(rig.O.X + 0.5, rig.O.Y, rig.O.Z + 0.5);
        var eye = at + new Vec3d(-wheel.X, PlayerBody.EyeHeight - wheel.Y, -wheel.Z);
        var view = PotteryWheel.View(rig.Client.Displays.GetValueOrDefault(wheel)) ?? new WheelView(0, WheelPhase.Center, 0, 0, false, WorkKind.Clay);
        var to = PotteryWheel.Target(PotteryWheel.Forms[view.Form], view.Phase, view.Progress, eye) - eye;
        double flat = Math.Sqrt(to.X * to.X + to.Z * to.Z);
        rig.Client.SendMove(at, (float)Math.Atan2(-to.X, -to.Z), (float)Math.Atan2(to.Y + off / 16, flat));
    }

    private static void Work(Rig rig, BlockPos wheel, Func<bool> until, string what, double off = 0)
    {
        Assert.Eventually(() =>
        {
            Look(rig, wheel, off);
            rig.Client.Grind(wheel);
            return until();
        }, rig.Pump, what);
    }

    // ---------------- Regeln ----------------

    [Test]
    public static void ThePlayerSeesTheRingWhereTheServerWantsTheHand()
    {
        for (int form = 0; form < PotteryWheel.Forms.Length; form++)
            foreach (var phase in new[] { WheelPhase.Center, WheelPhase.Open, WheelPhase.Pull })
                for (int i = 0; i < 3000; i++)
                {
                    double progress = i / 3000.0;
                    var seen = PotteryWheel.View(PotteryWheel.Marker(new WheelView(form, phase, progress, 0, true, WorkKind.Clay)))!.Value;
                    var (a, b) = (PotteryWheel.Ring(PotteryWheel.Forms[form], phase, progress), PotteryWheel.Ring(PotteryWheel.Forms[form], phase, seen.Progress));
                    Assert.True(Math.Abs(a.Y - b.Y) < 0.01 && Math.Abs(a.R - b.R) < 0.01, $"{form} {phase} {progress}: {a} und {b}");
                }
    }

    [Test]
    public static void EveryRoundVesselIsFasterThanByHandAndNothingIsCheaper()
    {
        foreach (var f in PotteryWheel.Forms)
        {
            int form = Form(f.Raw);
            string name = ItemRegistry.Get(f.Raw).Name;
            double wheel = PotteryWheel.Seconds(form), hand = PotteryWheel.HandSeconds(f.Raw);
            Assert.True(f.Only ? hand == 0 : hand > wheel, $"{name}: von selbst {hand:0.0} s, Scheibe {wheel:0.0} s");
            if (!f.Only) Assert.Equal(Workpieces.Making(f.Raw).First(r => r.Output.Count == 1).Cost, PotteryWheel.Clay(f), name + ": gleich viel Ton wie von Hand");
            Assert.True(f.Line[0] == (0, 0) && f.Line.Zip(f.Line.Skip(1)).All(p => p.Second.Y >= p.First.Y) && f.Widest < 7 && f.Height <= 14, name + ": Linie steigt und passt auf den Kopf");
        }
        Assert.True(Enum.GetValues<WareForm>().All(w => Form(w) >= 0 && PotteryWheel.Forms[Form(w)].Only), "die eigenen Formen gibt es nur von der Scheibe");
        // jede spätere Scheibe ist schneller und ruhiger
        var order = new[] { KilnPart.BronzeWheel, KilnPart.IronWheel, KilnPart.BeltWheel, KilnPart.MotorWheel }.Select(PotteryWheel.Pace).ToArray();
        Assert.True(order.Zip(order.Skip(1)).All(p => p.Second.Speed > p.First.Speed && p.Second.Ease > p.First.Ease), "jede Scheibe ist besser als die davor");
        Assert.True(Workpieces.All.All(r => r.Output.Id != 0) && Form(ItemIds.RawBrick) < 0, "Eckiges bleibt beim Formen von Hand");
    }

    [Test]
    public static void ASteadyHandRunsThroughAndAWobblyOneOnlyLosesTime()
    {
        int form = Form(ItemIds.RawVessel);
        static (double Seconds, int Sags) Run(int form, Func<double, double> off)
        {
            var (phase, progress, wobble, t, sags) = (WheelPhase.Center, 0.0, 0.0, 0.0, 0);
            for (; phase != WheelPhase.Done && t < 600; t += 0.05)
            {
                (phase, progress, wobble, bool sagged) = PotteryWheel.Step(form, phase, progress, wobble, 0.05, 1, 1, off(t));
                if (sagged) sags++;
                Assert.True(progress is >= 0 and <= 1 && wobble is >= 0 and < 1, $"{phase} {progress} {wobble}");
            }
            return (t, sags);
        }
        var steady = Run(form, _ => 0);
        Assert.True(steady.Sags == 0 && Math.Abs(steady.Seconds - PotteryWheel.Seconds(form)) < 0.5, $"ruhig: {steady}");
        var shaky = Run(form, t => t % 5 < 1.5 ? 6 : 0);
        Assert.True(shaky.Sags == 0 && shaky.Seconds > steady.Seconds, $"kurz abgerutscht kostet nur die Zeit: {shaky}");
        var bad = Run(form, t => t % 8 < 2.8 ? 9 : 0);
        Assert.True(bad.Sags > 0 && bad.Seconds < 200, $"länger daneben: es sackt, wird aber fertig: {bad}");
        Assert.True(Run(form, _ => 9).Seconds >= 599, "ganz daneben entsteht nichts");
        Assert.True(PotteryWheel.Quality(3, 1.5) > PotteryWheel.Quality(3, 1), "ein ruhigerer Antrieb verzeiht mehr");
        // das Gefäß wächst beim Hochziehen sichtbar
        var f = PotteryWheel.Forms[form];
        Assert.True(PotteryWheel.HeightAt(f, WheelPhase.Pull, 1) > 2 * PotteryWheel.HeightAt(f, WheelPhase.Open, 1) && PotteryWheel.HeightAt(f, WheelPhase.Done, 1) == f.Height, "wächst hoch");
    }

    [Test]
    public static void MarkerAndMessagesSurviveTheWire()
    {
        foreach (var clay in new[] { WorkKind.Clay, WorkKind.RedClay, WorkKind.FireClay })
            for (int form = 0; form < PotteryWheel.Forms.Length; form++)
            {
                var v = new WheelView(form, WheelPhase.Pull, 0.5, 0.6, true, clay);
                Assert.Equal<WheelView?>(v, PotteryWheel.View(PotteryWheel.Marker(v)), "Anzeige");
            }
        Assert.True(PotteryWheel.View(null) is null && PotteryWheel.View([]) is null, "nichts gezeigt");
        foreach (IMessage m in new IMessage[] { new WheelFormMsg(new BlockPos(3, -4, 9000), 7), new GlassHandMsg(true, new BlockPos(-3, 4, 1)), new GlassHandMsg(false, null), new PipeFormMsg(6) })
            Assert.Equal(m, Protocol.Decode(Protocol.Encode(m).AsSpan(4)), "Nachricht hin und zurück");
    }

    // ---------------- Auf dem Server ----------------

    [Test]
    public static void ClayIsThrownByHoldingTheKeyAndTakenOff()
    {
        using var rig = OnFloor();
        var wheel = rig.At(2);
        rig.Hold(KilnIds.Item(KilnPart.BronzeWheel), 1);
        rig.Client.RequestPlace(wheel, 2);
        Assert.Eventually(() => KilnIds.IsPart(rig.Block(wheel), KilnPart.BronzeWheel), rig.Pump, "steht");
        int cup = Form(ItemIds.RawCup), need = PotteryWheel.Clay(PotteryWheel.Forms[cup]);
        rig.Hold(ItemIds.ClayBall, need - 1);
        rig.Client.SendContent(new WheelFormMsg(wheel, (byte)cup));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains($"{need} Klumpen")), rig.Pump, "zu wenig Ton");
        rig.Hold(ItemIds.ClayBall, need + 2);
        rig.Client.SendContent(new WheelFormMsg(wheel, (byte)cup));
        Assert.Eventually(() => rig.Client.Inventory.CountOf(ItemIds.ClayBall) == 2 && PotteryWheel.View(rig.Client.Displays.GetValueOrDefault(wheel)) is { Phase: WheelPhase.Center, Turns: false }, rig.Pump, "Ton liegt auf");
        Work(rig, wheel, () => PotteryWheel.View(rig.Client.Displays.GetValueOrDefault(wheel)) is { Turns: true, Phase: WheelPhase.Pull }, "zentriert und geöffnet");
        Work(rig, wheel, () => rig.Server.WheelForTest(wheel) is { Phase: WheelPhase.Done, Out.Id: ItemIds.RawCup, Clay.IsEmpty: true }, "fertig gedreht");
        rig.Client.UseBlock(wheel);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(ItemIds.RawCup) == 1 && rig.Server.WheelForTest(wheel) is { Form: -1 }, rig.Pump, "abgenommen, die Scheibe ist frei");
    }

    [Test]
    public static void SlippingSagsAndTheClayIsNeverLost()
    {
        using var rig = OnFloor();
        var wheel = rig.At(2);
        rig.Server.BuildKilnForTest(wheel, KilnPart.BronzeWheel, 3);
        rig.Hold(0, 0);
        int vessel = Form(ItemIds.RawVessel), clay = PotteryWheel.Clay(PotteryWheel.Forms[vessel]);
        rig.Server.SetWheelForTest(wheel, vessel, WheelPhase.Pull, 0.9);
        Assert.Eventually(() => rig.Client.Displays.ContainsKey(wheel), rig.Pump, "Anzeige");
        Work(rig, wheel, () => rig.Server.WheelForTest(wheel) is { Progress: < 0.6 }, "weit daneben sackt es zurück", 12);
        var now = rig.Server.WheelForTest(wheel)!.Value;
        Assert.True(now.Phase == WheelPhase.Pull && now.Clay.Count == clay, $"nur ein Teil des Handgriffs ist weg ({now})");
        double before = now.Progress;
        for (var until = DateTime.Now.AddSeconds(1.2); DateTime.Now < until; Thread.Sleep(30)) rig.Pump();
        Assert.True(Math.Abs(rig.Server.WheelForTest(wheel)!.Value.Progress - before) < 0.2, "losgelassen wartet das Stück");

        rig.Client.UseBlock(wheel, sneak: true);
        Assert.Eventually(() => rig.Total(ItemIds.ClayBall) == clay && rig.Server.WheelForTest(wheel) is { Form: -1 }, rig.Pump, "Umschalt nimmt den Ton ganz zurück");

        rig.Server.SetWheelForTest(wheel, vessel, WheelPhase.Open, 0.5);
        int had = rig.Total(ItemIds.ClayBall);
        rig.Client.RequestBreak(wheel);
        Assert.Eventually(() => rig.Block(wheel) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.Equal(had + clay, rig.Settled(ItemIds.ClayBall), "der Ton fällt heraus");
        Assert.Equal(1, rig.Total(KilnIds.Item(KilnPart.BronzeWheel)), "und die Scheibe");
    }

    [Test]
    public static void ClayKeepsItsColorAndFireClayMakesOnlyWhatTheWheelAloneMakes()
    {
        using var rig = OnFloor();
        var wheel = rig.At(2);
        rig.Server.BuildKilnForTest(wheel, KilnPart.IronWheel, 3);
        ushort red = Workpieces.Material(WorkKind.RedClay), fire = Workpieces.Material(WorkKind.FireClay);
        int belly = Form(WareForm.BellyVase);
        rig.Hold(fire, 20);
        rig.Client.SendContent(new WheelFormMsg(wheel, (byte)Form(ItemIds.RawBowl)));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("anderer Ton")), rig.Pump, "Feuerton gibt keine Schüssel");
        rig.Hold(red, 20);
        rig.Client.SendContent(new WheelFormMsg(wheel, (byte)belly));
        Assert.Eventually(() => rig.Server.WheelForTest(wheel) is { } w && w.Form == belly && w.Clay.Id == red, rig.Pump, "roter Ton");
        var made = PotteryWheel.Made(belly, WorkKind.RedClay);
        ushort fired = KilnIds.Fired(made.Id);
        Assert.True(Clays.HueOf(made) == ClayHue.Earth && fired == KilnIds.Ware(WareForm.BellyVase) && FireRules.Fired(made.Id) == fired, "Farbe und Brand");
        foreach (var clay in new[] { WorkKind.Clay, WorkKind.RedClay, WorkKind.FireClay })
            foreach (var f in PotteryWheel.Forms.Where(f => PotteryWheel.Takes(f, clay)))
                Assert.True(!PotteryWheel.Made(Form(f.Raw), clay).IsEmpty, $"{clay} {f.Raw}");
    }

    [Test]
    public static void TheBeltNeedsAShaftAndTheMotorCurrent()
    {
        using var rig = OnFloor();
        var wheel = rig.At(3);
        int bowl = Form(ItemIds.RawBowl);
        rig.Hold(0, 0);
        foreach (var part in new[] { KilnPart.BeltWheel, KilnPart.MotorWheel })
        {
            rig.Build((rig.At(3), BlockIds.Air), (rig.At(3, 0, 1), BlockIds.Air), (rig.At(3, 0, -1), BlockIds.Air));
            rig.Server.BuildKilnForTest(wheel, part, 1); // Rückseite nach Osten, Anna steht davor
            rig.Server.SetWheelForTest(wheel, bowl, WheelPhase.Center, 0);
            Assert.Eventually(() => KilnIds.IsPart(rig.Block(wheel), part) && rig.Client.Displays.ContainsKey(wheel), rig.Pump, "steht");
            for (var until = DateTime.Now.AddSeconds(0.8); DateTime.Now < until; Thread.Sleep(50)) { Look(rig, wheel); rig.Client.Grind(wheel); rig.Pump(); }
            Assert.Equal(0.0, rig.Server.WheelForTest(wheel)!.Value.Progress, $"{part}: ohne Antrieb steht sie");
            if (part == KilnPart.BeltWheel)
            {
                // die Riemenscheibe sitzt links, hier im Norden: ein Windrad daneben auf derselben Achse
                rig.Build([.. from x in Enumerable.Range(1, 5) from y in Enumerable.Range(-2, 5) select (rig.At(x, y, -1), BlockIds.Air)]);
                rig.Build((rig.At(3, 0, -1), Rotors.Make(RotorKind.WindSmall, 1, 2)));
                Assert.Eventually(() => rig.Server.PowerAt(wheel) is { Supply: > 0 }, rig.Pump, "die Welle treibt an");
            }
            else
            {
                rig.Build((rig.At(3, 0, 1), BlockIds.Battery));
                rig.Server.SetBatteryForTest(rig.At(3, 0, 1), 1);
            }
            Work(rig, wheel, () => rig.Server.WheelForTest(wheel) is { Out.Id: ItemIds.RawBowl }, $"{part}: mit Antrieb entsteht die Schüssel");
        }
    }

    [Test]
    public static void AHalfThrownPotSurvivesARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var options = MechanicsTests.Options(dir);
            BlockPos wheel = default, kiln = default, lehr = default;
            int amphora = Form(WareForm.SmallAmphora);
            using (var server = new GameServer(options))
            {
                server.Start();
                using var a = Selfcraft.Core.Client.GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var o = MechanicsTests.Area(a, Pump);
                (wheel, kiln, lehr) = (o.Offset(2, 0, 0), o.Offset(4, 0, 0), o.Offset(6, 0, 0));
                server.BuildKilnForTest(wheel, KilnPart.IronWheel, 2);
                server.BuildKilnForTest(kiln, KilnPart.GlassFurnace, 2);
                server.BuildKilnForTest(lehr, KilnPart.Lehr, 2);
                server.SetWheelForTest(wheel, amphora, WheelPhase.Pull, 0.4, 0.2, WorkKind.RedClay);
                server.SetKilnForTest(kiln, 1200, 9, 3);
                server.SetKilnForTest(lehr, 500, 0, 0, true, new ItemStack(ItemIds.Charcoal, 4), KilnIds.Piece(BlownForm.Jug, 4) with { Data = 80 });
                Assert.Eventually(() => a.World.GetBlock(lehr) != BlockIds.Air && a.Displays.ContainsKey(lehr), Pump, "steht");
            }
            using (var server = new GameServer(options))
            {
                server.Start();
                using var a = Selfcraft.Core.Client.GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.HasChunk(wheel.Chunk) && PotteryWheel.View(a.Displays.GetValueOrDefault(wheel)) is not null && a.Displays.ContainsKey(lehr), Pump, "wieder da");
                var w = server.WheelForTest(wheel)!.Value;
                Assert.True(w.Form == amphora && w.Phase == WheelPhase.Pull && Math.Abs(w.Progress - 0.4) < 1e-6 && w.Clay.Id == Workpieces.Material(WorkKind.RedClay), $"Scheibe: {w}");
                var f = server.KilnForTest(kiln)!.Value;
                Assert.True(f is { Units: 9, Color: 3, Lit: true } && f.Temperature > 1000 && KilnIds.IsTop(a.World.GetBlock(kiln.Offset(0, 1, 0))), $"Hafen: {f}");
                var l = server.KilnForTest(lehr)!.Value;
                Assert.True(l.Lit && l.Slots[1] is { Id: KilnIds.Jug, Hue: 4 } p && p.Data is > 40 and <= 80, $"Kühlofen: {l}");
            }
        }
        finally { try { Directory.Delete(dir, true); } catch { /* egal */ } }
    }

    // ---------------- Bilder und Formen ----------------

    [Test]
    public static void EveryStateHasItsOwnFineShape()
    {
        for (int i = 0; i < PotteryWheel.Forms.Length; i++)
        {
            var f = PotteryWheel.Forms[i];
            string name = ItemRegistry.Get(f.Raw).Name;
            float last = 0;
            foreach (var (phase, step) in new[] { (WheelPhase.Center, 0), (WheelPhase.Open, 15), (WheelPhase.Pull, 6), (WheelPhase.Pull, 20), (WheelPhase.Done, 0) })
            {
                var boxes = Models.ThrownClay(i, phase, step, WorkKind.Clay);
                Assert.True(boxes.Count >= 8, $"{name} {phase} {step}: {boxes.Count} Teile");
                if (phase is WheelPhase.Pull or WheelPhase.Done) { float top = Models.Bounds(boxes).Y1; Assert.True(top > last, $"{name} wächst ({last} → {top})"); last = top; }
            }
        }
        foreach (var part in new[] { KilnPart.BronzeWheel, KilnPart.IronWheel, KilnPart.BeltWheel, KilnPart.MotorWheel })
        {
            Assert.True(Models.WheelMoves(part) is { Count: > 0 } moves && moves.Any(m => m.Axis == 1), $"{part}: der Kopf dreht sich");
            for (int facing = 0; facing < 4; facing++) Assert.True(Models.KilnBlock(KilnIds.Make(part, 0, facing)) is { Count: > 10 }, $"{part}: Gestell");
        }
        Assert.Equal(1 << PowerNet.FacingDir(3), KilnIds.Ports(KilnIds.Make(KilnPart.BeltWheel, 0, 0)), "Welle links");
    }
}
