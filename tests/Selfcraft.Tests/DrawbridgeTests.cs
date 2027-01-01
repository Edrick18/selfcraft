using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Zugbrücke: Klappe, Ketten und Winde, Kurbeln von Hand und über die Welle, und dass sie niemanden einklemmt oder fallen lässt.</summary>
public static class DrawbridgeTests
{
    private const int Long = 5;

    private static Drawbridge Flap(int facing = 1, int width = 3, int length = Long) =>
        new(1, new(0, 39, 0), facing, width) { Planks = [.. Enumerable.Repeat((byte)1, width * length)] };

    // ---------------- Regeln ----------------

    [Test]
    public static void TheDeckIsWhereItLooks()
    {
        foreach (int f in Enumerable.Range(0, 4))
            foreach (double angle in (double[])[0, 0.4, 1, Drawbridge.Upright])
            {
                var flap = Flap(f);
                flap.Angle = angle;
                var rng = new Random(5 + f);
                for (int i = 0; i < 400; i++)
                {
                    // ein Punkt in der Klappe wird von einem kleinen Quader darum getroffen, ein Punkt deutlich darüber nicht
                    double along = 0.1 + rng.NextDouble() * (Long - 0.2), across = 0.1 + rng.NextDouble() * 2.8;
                    var on = flap.Point(along, Drawbridge.Thick / 2, across);
                    var off = flap.Point(along, Drawbridge.Thick + 0.12, across);
                    bool At(Vec3d p) => flap.Touches(p.X - 0.05, p.Y - 0.05, p.Z - 0.05, p.X + 0.05, p.Y + 0.05, p.Z + 0.05);
                    Assert.True(At(on) && !At(off), $"{f}, {angle:0.0}: {along:0.0} {across:0.0}");
                    Assert.True(flap.Swept().Contains(on.ToBlockPos()), $"{f}, {angle:0.0}: {on} gehört zu ihrem Weg");
                    var eye = flap.Point(along, 2, across);
                    Assert.True(flap.Hit(eye, (on - eye).Normalized(), 4) is var (at, cell) && Math.Abs(at - (2 - Drawbridge.Thick)) < 0.01 && cell == (int)along * 3 + (int)across, $"{f}, {angle:0.0}: im Blick");
                }
                var (dx, dz) = Facings.Dir(f);
                var tip = flap.Point(Long, 0, 1.5);
                Assert.True(angle != 0 || Math.Abs((tip.X - 0.5) * dx + (tip.Z - 0.5) * dz - Long - 0.5) < 2 && Math.Abs(tip.Y + Drawbridge.Thick - 40) < 1e-9, $"{f}: liegt bündig mit dem Ufer");
            }
    }

    [Test]
    public static void PulleysAreFoundAboveOrBesideBothEnds()
    {
        foreach (int f in Enumerable.Range(0, 4))
        {
            var flap = Flap(f);
            var set = new HashSet<BlockPos>();
            (BlockPos, BlockPos)? Find() => flap.FindPulleys(p => set.Contains(p) ? SpanIds.Pulley : BlockIds.Air);
            set.Add(flap.Cell(0).Offset(0, Long + 1, 0));
            Assert.True(Find() is null, $"{f}: eine reicht nicht");
            set.Add(flap.Cell(3).Offset(0, Long + 2, 0));
            Assert.True(Find() is { } two && two.Item1 == flap.Cell(0).Offset(0, Long + 1, 0) && two.Item2 == flap.Cell(3).Offset(0, Long + 2, 0), $"{f}: über dem einen Ende, neben dem anderen");
            set.Clear();
            set.Add(flap.Cell(0).Offset(0, Long, 0));
            set.Add(flap.Cell(2).Offset(0, Long, 0));
            Assert.True(Find() is null, $"{f}: zu niedrig, sie ginge nicht ganz auf");
        }
    }

    [Test]
    public static void NoBodyFallsThroughOrGetsStuck()
    {
        foreach (int f in Enumerable.Range(0, 4))
        {
            var map = SpanSite.Empty();
            var flap = Flap(f);
            foreach (var c in flap.Row()) map.SetBlock(c, (ushort)(SpanIds.Hinge + f));
            map.Spans.Put(flap);
            var (dx, dz) = Facings.Dir(f);
            // liegend trägt sie, bis ans Ende
            var body = new PlayerBody { Position = flap.Point(-0.5, Drawbridge.Thick + 0.01, 1.5), Yaw = Math.Atan2(-dx, -dz) };
            for (int i = 0; i < 55; i++) body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            Assert.True(Math.Abs(body.Position.Y - 40) < 0.02 && flap.Local(body.Position).U > 2.5, $"{f}: geht darauf ({body.Position})");
            // Käme die Klappe trotz allem unter ihm hoch: Er wird gehoben oder rutscht weg, steckt aber nie darin und fällt nicht hindurch
            flap.Speed = Drawbridge.ShaftSpeed;
            for (int i = 0; i < 60 * 5; i++)
            {
                flap.Glide(1.0 / 60);
                body.Step(map, default, 1.0 / 60);
                Assert.True(!PlayerBody.Collides(map, body.Position), $"{f}: steckt bei {flap.Angle:0.00} fest ({body.Position})");
                Assert.True(body.Position.Y > 39.9 || flap.Local(body.Position).U < 0 || flap.Local(body.Position).U > 0.2, $"{f}: nicht hindurch");
            }
        }
    }

    [Test]
    public static void TheMessageCarriesTheFlap()
    {
        var flap = Flap(3, 2, 4);
        (flap.Angle, flap.Speed, flap.Chains) = (0.5, -0.1, (new(1, 2, 3), new(4, 5, 6), new(-7, 8, -9)));
        var got = SpanSite.Sent(FlapMsg.Of(flap)).Make();
        Assert.True((got.Id, got.Hinge, got.Facing, got.Width, got.Length, got.Chains) == (flap.Id, flap.Hinge, 3, 2, 4, flap.Chains) && Math.Abs(got.Angle - 0.5) < 1e-6 && Math.Abs(got.Speed + 0.1) < 1e-6, "Klappe");
        flap.Angle = Drawbridge.Upright;
        Assert.True(SpanSite.Sent(FlapMsg.Of(flap)).Make().Angle == Drawbridge.Upright, "ganz offen bleibt ganz offen");
    }

    // ---------------- Im Spiel ----------------

    /// <summary>Drei Scharniere am Westufer nach Osten, Rollen darüber, die Winde dahinter; fertig mit Klappe und Ketten.</summary>
    private static (Drawbridge Flap, BlockPos Winch) Build(SmokeTests.Rig rig)
    {
        SpanSite.Canyon(rig, Long + 1);
        var f = rig.Feet;
        BlockPos winch = f.Offset(-3, 0, -3);
        ushort hinge = SpanIds.Hinge + 1;
        rig.Server.SetBlocks([.. Enumerable.Range(-1, 3).Select(z => (f.Offset(0, -1, z), hinge)), (f.Offset(0, Long, -1), SpanIds.Pulley), (f.Offset(0, Long, 1), SpanIds.Pulley), (winch, SpanIds.Winch + 3)]);
        rig.Until(() => rig.Anna.World.GetBlock(winch) == SpanIds.Winch + 3, "Teile stehen");
        rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.Planks, 20));
        for (int k = 1; k <= Long; k++)
        {
            rig.Anna.SpanDo(SpanAct.ExtendFlap, pos: f.Offset(0, -1, 0), value: -1);
            rig.Until(() => rig.Anna.World.Spans.Flaps.FirstOrDefault()?.Length == k, $"Reihe {k}");
        }
        rig.Until(() => rig.Anna.Count(BlockIds.Planks) == 20 - 3 * Long, "drei Bretter je Reihe");
        rig.Hold("Anna", rig.Anna, new ItemStack(SpanIds.Chain, 16));
        rig.Anna.SpanDo(SpanAct.Tie, pos: winch);
        rig.Until(() => rig.Anna.SpanStart == winch, "Kette an der Winde");
        rig.Anna.SpanDo(SpanAct.Tie, pos: f.Offset(0, -1, 1));
        rig.Until(() => rig.Anna.World.Spans.Flaps.First().Connected && rig.Anna.Count(SpanIds.Chain) < 16, "Ketten hängen");
        return (rig.Anna.World.Spans.Flaps.First(), winch);
    }

    private static void Put(SmokeTests.Rig rig, GameClient who, string name, double x, double y, double z)
    {
        var at = new Vec3d(rig.Feet.X + 0.5 + x, rig.Feet.Y + y, rig.Feet.Z + 0.5 + z);
        who.SendMove(at, 0, 0);
        rig.Until(() => rig.Server.PositionForTest(name) is { } p && (p - at).Length < 0.01, "dort");
    }

    [Test]
    public static void HandsCrankItAndItWaitsForThoseInItsWay() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir, two: true);
        var (flap, winch) = Build(rig);
        var bernd = rig.Bernd!;
        Put(rig, rig.Anna, "Anna", -3, 0, 0);
        long next = 0;
        bool first = true;
        void Crank()
        {
            if (Environment.TickCount64 < next) return;
            next = Environment.TickCount64 + 250;
            rig.Anna.SpanDo(SpanAct.Crank, pos: winch, value: first ? 1 : 0);
            first = false;
        }
        double Angle() => rig.Server.SpansForTest(s => s.Flap(flap.Id)!.Angle);

        // Bernd steht darauf: Sie rührt sich nicht, und er erfährt nichts Schlimmes
        Put(rig, bernd, "Bernd", 3, 0, 0);
        rig.Until(() => { Crank(); return rig.Said.Any(t => t.Contains("Bernd ist der Klappe im Weg")); }, "sie wartet auf Bernd");
        Assert.True(Angle() == 0, "und bleibt liegen");
        // auch ein Tier hält sie auf
        Put(rig, bernd, "Bernd", Long + 4, 0, 0);
        int pig = rig.Server.SpawnAnimalForTest(EntityKind.Pig, 0, new(rig.Feet.X + 2.5, rig.Feet.Y + 0.05, rig.Feet.Z + 0.5), 8);
        rig.Until(() => { Crank(); return rig.Said.Any(t => t.Contains("Schwein ist der Klappe im Weg")) || Angle() > 0; }, "sie wartet auf das Schwein");
        rig.Server.RemoveCreatureForTest(pig);
        // frei: Sie geht auf, und losgelassen bleibt sie stehen
        rig.Until(() => { Crank(); return Angle() > 0.5; }, "sie geht hoch");
        double held = 0;
        rig.Until(() => rig.Server.SpansForTest(s => s.Flap(flap.Id)!.Speed) == 0 && (held = Angle()) > 0, "losgelassen steht sie");
        for (int i = 0; i < 30; i++) { rig.Pump(); Thread.Sleep(10); }
        Assert.True(Angle() == held && held < Drawbridge.Upright, "die Sperre hält");
        // der nächste Griff kurbelt zurück, der übernächste wieder hoch
        first = true;
        rig.Until(() => { Crank(); return Angle() < held - 0.05; }, "hinab");
        first = true;
        rig.Until(() => { Crank(); return Angle() == Drawbridge.Upright; }, "ganz oben");
        rig.Until(() => { rig.Anna.GlideSpans(0.02, []); bernd.GlideSpans(0.02, []); Thread.Sleep(5); return new[] { rig.Anna, bernd }.All(c => c.World.Spans.Flap(flap.Id) is { Angle: Drawbridge.Upright, Speed: 0 }); }, "bei beiden steht sie aufrecht");
        // aufrecht ist das Tor zu
        Assert.True(PlayerBody.Collides(rig.Anna.World, new(rig.Feet.X + 1.1, rig.Feet.Y + 0.1, rig.Feet.Z + 0.5)), "sie versperrt den Durchgang");
        Assert.True(rig.Server.PositionForTest("Bernd")!.Value.Y == rig.Feet.Y, "Bernd steht, wo er stand");

        // wo sie herunterkommt, steht jetzt Bernd: Sie wartet über ihm
        Put(rig, bernd, "Bernd", 4, 0, 0);
        rig.Said.Clear();
        first = true;
        rig.Until(() => { Crank(); return rig.Said.Any(t => t.Contains("Bernd ist der Klappe im Weg")); }, "sie wartet über Bernd");
        Assert.True(Angle() > 0.3, $"ohne ihn zu berühren ({Angle():0.00})");
        Put(rig, bernd, "Bernd", Long + 4, 0, 0);
        rig.Until(() => { Crank(); return Angle() == 0; }, "dann liegt sie wieder");
    });

    [Test]
    public static void AShaftLiftsItFasterWithOneClick() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        var (flap, winch) = Build(rig);
        // die Winde zeigt nach Westen: dort die Welle, daran ein Wasserrad
        rig.Server.SetBlocks([(winch.Offset(-1, 0, 0), BlockIds.Axle), .. Enumerable.Range(-3, 7).Select(z => (winch.Offset(-2, -1, z), BlockIds.Air))]); // eine Rinne im Ufer für das Rad
        MechanicsTests.Stream(rig.Server, winch.Offset(-2, 0, 0));
        rig.Until(() => rig.Server.PowerAt(winch).Supply > 0, "Kraft an der Winde");
        double idle = rig.Server.PowerAt(winch).Demand;
        Put(rig, rig.Anna, "Anna", -3, 0, 0);
        rig.Anna.SpanDo(SpanAct.Crank, pos: winch, value: 1);
        double most = 0, asked = 0;
        rig.Until(() =>
        {
            most = Math.Max(most, rig.Server.SpansForTest(s => s.Flap(flap.Id)!.Speed));
            asked = Math.Max(asked, rig.Server.PowerAt(winch).Demand);
            return rig.Server.SpansForTest(s => s.Flap(flap.Id)!.Angle) == Drawbridge.Upright;
        }, "ein Klick genügt");
        Assert.True(most > Drawbridge.HandSpeed * 1.3, $"schneller als von Hand ({most:0.00})");
        Assert.True(asked >= idle + SpanIds.Demand(SpanIds.Winch) - 0.01, $"dabei zieht sie Kraft ({idle} → {asked})");
        rig.Until(() => rig.Server.PowerAt(winch).Demand <= idle + 0.01, "oben nicht mehr");
    });

    [Test]
    public static void ItSurvivesARestartAndSinksWithoutChains() => SmokeTests.In(dir =>
    {
        BlockPos f;
        using (var rig = new SmokeTests.Rig(dir))
        {
            var (flap, _) = Build(rig);
            f = rig.Feet;
            rig.Server.SpansForTest(s => s.Flap(flap.Id)!.Angle = 1.1);
            // in ihren Weg setzt man nichts
            rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.Stone, 2));
            rig.Anna.RequestPlace(f.Offset(2, 2, 0));
            rig.Anna.RequestPlace(f.Offset(-1, 0, 3));
            rig.Until(() => rig.Anna.World.GetBlock(f.Offset(-1, 0, 3)) == BlockIds.Stone, "daneben schon");
            Assert.True(rig.Server.BlockForTest(f.Offset(2, 2, 0)) == BlockIds.Air, "nichts in ihren Weg");
        }
        using var server = new GameServer(MechanicsTests.Options(dir));
        server.Start();
        server.NoSightForTest = true;
        using var client = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        void Later(Func<bool> done, string what) => Assert.Eventually(done, () => client.Poll(_ => { }), what, 15000);
        Later(() => client.World.Spans.Flaps.Count == 1 && client.World.HasChunk(f.Chunk), "gespeichert");
        var again = client.World.Spans.Flaps.First();
        Assert.True(again is { Connected: true, Length: Long, Width: 3, Facing: 1 } && Math.Abs(again.Angle - 1.1) < 0.001, $"unverändert, bei {again.Angle:0.00}");
        // eine Rolle weg: Die Kette fällt, die Klappe sinkt hinab
        client.SendMove(new(f.X - 2.5, f.Y, f.Z + 0.5), 0, 0); // vom Scharnier weg
        server.SetBlocks((f.Offset(0, Long, 1), BlockIds.Air));
        Later(() => !client.World.Spans.Flaps.First().Connected, "Kette ab");
        Later(() => server.SpansForTest(s => s.Flaps.First().Angle) == 0, "sie liegt");
        Later(() => server.LooseItemCount(SpanIds.Chain) > 1, "die Kette liegt da");
        // ein Scharnier weg: die ganze Klappe
        server.SetBlocks((f.Offset(0, -1, 0), BlockIds.Air));
        Later(() => client.World.Spans.Flaps.Count == 0 && server.LooseItemCount(BlockIds.Planks) == 3 * Long, "die Bretter liegen da");
    });
}
