using System.Diagnostics;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Aufzug: Schacht und Haltepunkte, weiche Fahrt, wer mitfährt und dass niemand hindurchfällt oder zerdrückt wird.</summary>
public static class ElevatorTests
{
    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
        public void Fill(int x0, int y0, int z0, int x1, int y1, int z1, ushort id)
        {
            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++) Map[new(x, y, z)] = id;
        }
    }

    private const double Thick = Elevators.Thick;

    private static readonly ElevatorDeck North = new(0, 0, 0, 1);

    /// <summary>Umriss in Blöcken.</summary>
    private static (float X0, float Y0, float Z0, float X1, float Y1, float Z1) Bounds(IEnumerable<ModelBox> boxes)
    {
        var l = boxes.ToList();
        return (l.Min(b => b.X0) / 16, l.Min(b => b.Y0) / 16, l.Min(b => b.Z0) / 16, l.Max(b => b.X1) / 16, l.Max(b => b.Y1) / 16, l.Max(b => b.Z1) / 16);
    }

    /// <summary>Boden bei 0, Wand im Norden, Schiene von 0 bis <paramref name="rails"/> − 1, ein Stockwerk östlich des Schachts mit dem Boden bei 5.</summary>
    private static Blocks Shaft(int rails = 8)
    {
        var w = new Blocks();
        w.Fill(-4, -1, -4, 6, -1, 6, BlockIds.Stone);
        w.Fill(-3, 0, -1, 5, 12, -1, BlockIds.Stone);
        w.Fill(0, 0, 0, 0, rails - 1, 0, BlockIds.ElevatorRail);
        w.Fill(2, 4, 0, 4, 4, 3, BlockIds.Stone);
        return w;
    }

    // ---------------- Regeln ----------------

    [Test]
    public static void ThePlatformLiesBesideItsRail()
    {
        foreach (int f in Enumerable.Range(0, 4))
        foreach (int side in (int[])[-1, 1])
        {
            var d = new ElevatorDeck(10, 20, f, side);
            var (wx, wz) = Facings.Dir(f);
            Assert.True(d.Over(10.5, 20.5) && d.Over(10.5 - wx, 20.5 - wz) && !d.Over(10.5 + wx, 20.5 + wz), $"{f}/{side}: über der Schiene und davor, nicht in der Wand");
            var (ax, az) = Facings.Dir(f + 1);
            Assert.True(d.Over(10.5 + ax * side, 20.5 + az * side) && !d.Over(10.5 - ax * side, 20.5 - az * side), $"{f}/{side}: auf der richtigen Seite");
            // Modell und Regel meinen dieselben Felder: der Pfosten steht vor der Schiene
            var (x0, y0, z0, x1, y1, z1) = Bounds(Models.ElevatorPlatform(f, side));
            Assert.True(x1 - x0 is > 1.9f and <= 2.01f && z1 - z0 is > 1.9f and <= 2.01f && y0 >= 0 && y1 < 1.8f, $"{f}/{side}: zwei mal zwei ({x0:0.00} bis {x1:0.00}, {z0:0.00} bis {z1:0.00})");
            var post = Models.ElevatorPlatform(f, side).Where(b => b.Y1 > 20).ToList();
            double px = d.X0 + 0.5 + post.Average(b => b.X0 + b.X1) / 32, pz = d.Z0 + 0.5 + post.Average(b => b.Z0 + b.Z1) / 32;
            Assert.True(System.Math.Abs(px - d.Post.X) < 0.12 && System.Math.Abs(pz - d.Post.Z) < 0.12, $"{f}/{side}: Pfosten bei {px:0.00} {pz:0.00}, Regel {d.Post.X:0.00} {d.Post.Z:0.00}");
            // Blick von vorn auf die beiden Hebel und auf den Boden der Plattform
            var eye = new Vec3d(d.Post.X - wx * 1.2, 5 + Thick + 1.62, d.Post.Z - wz * 1.2);
            Vec3d To(double y) => new Vec3d(d.Post.X - eye.X, y - eye.Y, d.Post.Z - eye.Z) is var v ? v * (1 / v.Length) : default;
            Assert.True(Elevators.Aim(d, 5, eye, To(5 + Thick + 1.2), 5)?.Part == ElevatorPart.Up, $"{f}/{side}: oberer Hebel");
            Assert.True(Elevators.Aim(d, 5, eye, To(5 + Thick + 0.7), 5)?.Part == ElevatorPart.Down, $"{f}/{side}: unterer Hebel");
            Assert.True(Elevators.Aim(d, 5, eye, new(0, -1, 0), 5)?.Part == ElevatorPart.Deck && Elevators.Aim(d, 5, eye, new(0, 1, 0), 5) is null, $"{f}/{side}: Boden");
        }
    }

    [Test]
    public static void TheShaftLimitsTheWay()
    {
        var w = Shaft();
        Assert.True(Elevators.Rails(w, North, 0) == (0, 7) && Elevators.Range(w, North, 0) == (0, 8 - Thick), "bis bündig über die oberste Schiene");
        w.Map[new(1, 9, 1)] = BlockIds.Stone;
        Assert.True(Elevators.Range(w, North, 0) is (0, 7), "zwei Blöcke für die Köpfe bleiben frei");
        w.Map[new(1, 9, 1)] = BlockIds.Air;
        w.Map[new(1, 6, 1)] = BlockIds.Stone;
        Assert.True(Elevators.Range(w, North, 0) is { High: 4 }, "ein Block im Schacht hält sie auf");
        w.Map[new(1, 6, 1)] = BlockIds.Torch;
        Assert.True(Elevators.Range(w, North, 0) is { High: > 7 }, "eine Fackel nicht");
        w.Map[new(1, 2, 1)] = BlockIds.Stone;
        Assert.True(Elevators.Range(w, North, 5.5) is { Low: 3 }, "von oben her steht sie darüber");
        w.Map[new(0, 5, 0)] = BlockIds.Air;
        Assert.True(Elevators.Range(w, North, 5.5) is null && Elevators.Rails(w, North, 6) == (6, 7), "ohne Schiene kein Halt");
        w.Map[new(0, 5, 0)] = BlockIds.ElevatorRail + 1;
        Assert.True(Elevators.Rails(w, North, 0) == (0, 4), "eine quer gedrehte Schiene gehört nicht dazu");
    }

    [Test]
    public static void StopsAreFlushWithTheFloors()
    {
        var w = Shaft();
        Assert.True(Elevators.Stops(w, North, 0) is [0, 8 - Thick], "ohne Schalter nur die Enden");
        var call = new BlockPos(2, 6, 0);
        w.Map[call] = BlockIds.ElevatorSwitch;
        Assert.True(Elevators.Stops(w, North, 0) is [0, 5 - Thick, 8 - Thick], "bündig mit dem Stockwerk: " + string.Join(" ", Elevators.Stops(w, North, 0)));
        Assert.True(Elevators.CalledTo(w, North, 0, call) == 5 - Thick, "dorthin ruft der Schalter");
        w.Map[new(2, 1, 0)] = BlockIds.ElevatorSwitch;
        Assert.True(Elevators.CalledTo(w, North, 0, new(2, 1, 0)) == 0 && Elevators.Stops(w, North, 0).Count == 3, "unten liegt sie auf dem Grund");
        Assert.True(Elevators.CalledTo(w, North, 0, new(5, 1, 0)) is null && Elevators.CalledTo(w, North, 0, new(4, 1, 0)) == 0, "drei Felder weit");
        w.Map[new(2, 8, 0)] = BlockIds.ElevatorSwitch;
        w.Fill(2, 6, 0, 2, 6, 0, BlockIds.Stone);
        Assert.True(Elevators.Stops(w, North, 0) is [0, 7 - Thick], "ein Schalter nahe dem Ende ersetzt es: " + string.Join(" ", Elevators.Stops(w, North, 0)));
    }

    [Test]
    public static void TheRideStartsAndStopsSoftly()
    {
        foreach (double speed in (double[])[Elevators.HandSpeed, Elevators.FullSpeed, Elevators.SpeedAt(5)])
        foreach (double dt in (double[])[0.05, 1.0 / 60, 1.0 / 144])
        foreach (int way in (int[])[1, -1])
        {
            double y = 20, v = 0, target = 20 + 9.3 * way, last = 0, seconds = 0, most = 0;
            while (Elevators.Step(ref y, ref v, target, speed, dt))
            {
                Assert.True((target - y) * way >= 0, "nie über das Ziel hinaus");
                Assert.True(System.Math.Abs(v) <= speed + 1e-9, "nie zu schnell");
                if (v != 0) Assert.True(System.Math.Abs(v - last) <= Elevators.Accel * 4 * dt + 1e-9, "kein Ruck");
                last = v;
                most = System.Math.Max(most, System.Math.Abs(v));
                Assert.True((seconds += dt) < 40, "kommt an");
            }
            Assert.True(y == target && v == 0 && most > speed * 0.95, "genau am Ziel");
            Assert.True(seconds < 9.3 / speed + speed / Elevators.Accel + 1.2, $"Dauer {seconds:0.0} s bei {speed:0.0}");
        }
        Assert.True(Elevators.SpeedAt(0) == Elevators.HandSpeed && Elevators.SpeedAt(1) == Elevators.FullSpeed && Elevators.SpeedAt(9) < 4, "Tempo nach der Kraft");
    }

    [Test]
    public static void RailsCarryFourBlocksWithoutAWall()
    {
        var w = new Blocks();
        w.Map[new(0, 0, -1)] = BlockIds.Stone;
        w.Map[new(0, 0, 0)] = BlockIds.ElevatorRail;
        for (int y = 1; y <= 4; y++)
        {
            Assert.True(Elevators.Holds(w, new(0, y, 0), BlockIds.ElevatorRail, 0), $"{y} über der Wand");
            w.Map[new(0, y, 0)] = BlockIds.ElevatorRail;
        }
        Assert.True(!Elevators.Holds(w, new(0, 5, 0), BlockIds.ElevatorRail, 0), "die fünfte nicht mehr");
        Assert.True(!Elevators.Holds(w, new(0, 1, 0), BlockIds.ElevatorSwitch, 0), "ein Schalter braucht seine eigene Wand");
        Assert.True(!Elevators.Holds(w, new(0, 1, 0), BlockIds.ElevatorRail, 2), "auf der anderen Seite ist keine");
    }

    // ---------------- Mitfahren ----------------

    private static MovingDeck Deck(double y) => new() { X0 = 0, Z0 = 0, X1 = 2, Z1 = 2, Thick = Thick, Top = y + Thick };

    [Test]
    public static void WhoStandsOnItRidesAlong()
    {
        var w = Shaft();
        foreach (var (x, z) in ((double, double)[])[(1, 1), (0.31, 1.7), (1.95, 0.6), (1.7, 1.95)]) // auch am Rand, halb über der Kante
        foreach (double fps in (double[])[30, 60, 144])
        {
            var deck = Deck(0);
            var body = new PlayerBody { Position = new(x, 1, z), Decks = [deck] };
            for (int i = 0; i < 90; i++) body.Step(w, default, 1.0 / 60);
            Assert.True(body.OnDeck == deck && System.Math.Abs(body.Position.Y - Thick) < 0.01, $"steht darauf ({body.Position.Y:0.000})");
            foreach (double goal in (double[])[8 - Thick, 0])
            {
                double y = deck.Bottom, v = 0;
                while (Elevators.Step(ref y, ref v, goal, 3.2, 1 / fps))
                {
                    deck.Top = y + Thick;
                    for (double left = 1 / fps; left > 1e-9; left -= 1.0 / 60) body.Step(w, default, System.Math.Min(left, 1.0 / 60));
                    body.Step(w, default, 1e-5); // ein Rest von einem Bild
                    Assert.True(body.OnDeck == deck && System.Math.Abs(body.Position.Y - deck.Top) < 0.002 && System.Math.Abs(body.EyeLag) < 1e-3,
                        $"ohne Ruck bei {fps} Bildern an {x}|{z}: {body.Position.Y - deck.Top:0.0000}, Blick {body.EyeLag:0.0000}");
                    Assert.True(!PlayerBody.Collides(w, body.Position), "nie in der Wand");
                }
            }
        }
    }

    [Test]
    public static void OneWalksJumpsAndFallsOntoIt()
    {
        var w = Shaft();
        var deck = Deck(0);
        // vom Boden aus ohne Sprung hinauf
        var body = new PlayerBody { Position = new(1, 0, 4), Decks = [deck] };
        for (int i = 0; i < 60; i++) body.Step(w, new MoveInput(1, 0, false, false, false), 1.0 / 60);
        Assert.True(body.OnDeck == deck && body.Position.Z < 2, $"hinaufgegangen ({body.Position})");
        // Sprung während der Fahrt landet wieder darauf
        double y = 0, v = 0;
        bool flew = false;
        for (int i = 0; i < 200; i++)
        {
            Elevators.Step(ref y, ref v, 7, 2.5, 1.0 / 60);
            deck.Top = y + Thick;
            body.Step(w, new MoveInput(0, 0, i == 40, false, false), 1.0 / 60);
            flew |= body.OnDeck is null;
            Assert.True(body.Position.Y > deck.Top - 0.01, "nie hindurch");
        }
        Assert.True(flew && body.OnDeck == deck, "gesprungen und gelandet");
        // aus großer Höhe, die Plattform kommt entgegen
        body = new PlayerBody { Position = new(1, 40, 1), Decks = [deck] };
        (y, v, deck.Top) = (0, 0, Thick);
        for (int i = 0; i < 400; i++)
        {
            Elevators.Step(ref y, ref v, 7, 3.2, 1.0 / 60);
            deck.Top = y + Thick;
            body.Step(w, default, 1.0 / 60);
        }
        Assert.True(body.OnDeck == deck && System.Math.Abs(body.Position.Y - 7 - Thick) < 0.01, $"aufgefangen ({body.Position.Y:0.00})");
        // das Bild stockt, und sie ist auf einmal drei Blöcke höher oder tiefer
        foreach (double to in (double[])[4, 7, 1])
        {
            deck.Top = to + Thick;
            body.Step(w, default, 1.0 / 60);
            Assert.True(body.OnDeck == deck && System.Math.Abs(body.Position.Y - deck.Top) < 0.002, $"bleibt darauf, wenn es stockt ({body.Position.Y - deck.Top:0.00})");
        }
        // wer darunter gerät, steckt nicht fest
        deck.Top = 1 + Thick;
        body = new PlayerBody { Position = new(1, 0, 1), Decks = [deck] };
        for (int i = 0; i < 60; i++) body.Step(w, new MoveInput(-1, 0, false, false, false), 1.0 / 60);
        Assert.True(body.Position.Z > 2.5, $"kommt frei hinaus ({body.Position})");
    }

    [Test]
    public static void MountsAndAnimalsRideAlong()
    {
        var w = Shaft();
        var deck = Deck(0);
        var mount = new MountBody { Position = new(1, 0.5, 1), Decks = [deck] };
        double y = 0, v = 0;
        for (int i = 0; i < 60; i++) { mount.Step(w, default, 1.0 / 60); mount.RideDecks(w, 1.0 / 60); }
        while (Elevators.Step(ref y, ref v, 7, 3.2, 1.0 / 60))
        {
            deck.Top = y + Thick;
            mount.Step(w, default, 1.0 / 60);
            mount.RideDecks(w, 1.0 / 60);
            Assert.True(mount.OnGround && System.Math.Abs(mount.Position.Y - deck.Top) < 0.01, $"Reittier {mount.Position.Y - deck.Top:0.000}");
        }
        var animal = new EntityBody(0.4, 0.9) { Position = new(1, deck.Top, 1) };
        animal.Rest(animal.Position, deck);
        for (int i = 0; i < 40; i++)
        {
            animal.Step(w, 0, 0, 0, false, 0.05);
            Assert.True(animal.OnGround && System.Math.Abs(animal.Position.Y - deck.Top) < 0.001, "steht still auf ihr");
        }
        animal.LeaveDeck();
        for (int i = 0; i < 40; i++) animal.Step(w, 0, 0, 0, false, 0.05);
        Assert.True(animal.Position.Y < 0.01, "ohne sie fällt es");
    }

    // ---------------- Dinge ----------------

    [Test]
    public static void PartsRecipesAndMessages()
    {
        foreach (ushort item in (ushort[])[BlockIds.ElevatorRail, BlockIds.ElevatorSwitch, BlockIds.ElevatorWinch])
            for (int f = 0; f < 4; f++)
            {
                ushort id = (ushort)(item + f);
                Assert.True(Meadow.ElevatorItem(id) == item && Meadow.ElevatorFacing(id) == f && BlockRegistry.Get(id).Drop == item, $"{id}: gibt die erste Richtung");
                Assert.True(ItemCatalog.Listed.Any(d => d.Id == id) == (f == 0), $"{id}: einmal im Katalog");
                var (x0, y0, z0, x1, y1, z1) = Bounds(Models.MeadowForm(id)!);
                var b = BlockRegistry.Get(id).Box;
                if (item != BlockIds.ElevatorWinch)
                    Assert.True(x0 >= b.X0 / 16f - 0.06f && x1 <= b.X1 / 16f + 0.06f && z0 >= b.Z0 / 16f - 0.06f && z1 <= b.Z1 / 16f + 0.06f && y0 >= -0.01f && y1 <= 1.01f,
                        $"{id}: Form im Rahmen ({x0:0.00}–{x1:0.00}, {z0:0.00}–{z1:0.00})");
                else Assert.True(PowerNet.Ports(id) == 1 << PowerNet.FacingDir(f) && Models.Spinning(id).Count == 1, "Welle und Rad");
            }
        Assert.True(!Bulk.Has(BlockIds.ElevatorRail) && !BlockRegistry.IsSolid(BlockIds.ElevatorSwitch) && BlockRegistry.IsSolid(BlockIds.ElevatorWinch), "Schiene und Schalter sind kein Hindernis");
        foreach (ushort item in (ushort[])[BlockIds.ElevatorRail, BlockIds.ElevatorSwitch, BlockIds.ElevatorWinch, MeadowItems.ElevatorPlatform])
            Assert.True(Recipes.All.Any(r => r.Output.Id == item) && MeadowItems.Help(item) is { Length: > 20 }, $"{item}: Rezept und Text");
        var deck = new ElevatorDeck(-12, 70000, 3, -1);
        foreach (var msg in (ContentMsg[])[new ElevatorMsg(7, deck, 61.25, -0.5, 58, 2.5), new ElevatorGoneMsg(9), new ElevatorUseMsg(3, ElevatorPart.Down, true)])
            Assert.Equal((object)msg, Protocol.Decode(Protocol.Encode(msg).AsSpan(4)), msg.GetType().Name);
    }

    // ---------------- Im Spiel ----------------

    /// <summary>Ein Spieler mit eigenem Körper, wie das Spiel ihn führt.</summary>
    private sealed class Rider(GameClient client, Vec3d at)
    {
        public readonly PlayerBody Body = new() { Position = at };
        public MoveInput Input;
        public double WorstGap;
        public string Worst = "";
        private long _last = Stopwatch.GetTimestamp();

        public void Step()
        {
            double dt = System.Math.Min(0.1, Stopwatch.GetElapsedTime(_last).TotalSeconds);
            if (dt < 0.004) return;
            _last = Stopwatch.GetTimestamp();
            client.GlideElevators(dt);
            Body.Decks = client.DecksNear(Body.Position);
            bool rode = Body.OnDeck is not null;
            for (double left = dt; left > 1e-9; left -= 1.0 / 60) Body.Step(client.World, Input, System.Math.Min(left, 1.0 / 60));
            if (rode && Input == default)
            {
                double gap = Body.OnDeck is { } d ? System.Math.Abs(Body.Position.Y - d.Top) : 9;
                if (gap > WorstGap) (WorstGap, Worst) = (gap, $"{gap:0.000} bei {Body.Position}, Platte {(Body.Decks.Count > 0 ? Body.Decks[0].Top : 0):0.000}, Schritt {dt:0.000}, Fall {Body.Velocity.Y:0.00}");
            }
            client.SendMove(Body.Position, 0, 0);
        }
    }

    /// <summary>Ein Schacht um Annas Füße: Schiene in ihrem Feld, Stockwerk östlich auf Höhe 5, Schalter oben und unten.</summary>
    private static (BlockPos Rail, BlockPos Low, BlockPos High) Build(SmokeTests.Rig rig)
    {
        rig.Clear();
        var f = rig.Feet;
        var blocks = new List<(BlockPos, ushort)>();
        for (int x = -1; x <= 3; x++)
            for (int y = 0; y <= 9; y++) blocks.Add((f.Offset(x, y, -1), BlockIds.Stone));
        for (int y = 0; y <= 7; y++) blocks.Add((f.Offset(0, y, 0), BlockIds.ElevatorRail));
        for (int x = 2; x <= 3; x++)
            for (int z = 0; z <= 2; z++) blocks.Add((f.Offset(x, 4, z), BlockIds.Stone));
        BlockPos low = f.Offset(2, 1, 0), high = f.Offset(2, 6, 0);
        blocks.AddRange([(low, BlockIds.ElevatorSwitch), (high, BlockIds.ElevatorSwitch)]);
        rig.Server.SetBlocks([.. blocks]);
        rig.Until(() => rig.Anna.World.GetBlock(high) == BlockIds.ElevatorSwitch, "Schacht");
        return (f, low, high);
    }

    private static ElevatorView Hang(SmokeTests.Rig rig, BlockPos rail)
    {
        rig.Hold("Anna", rig.Anna, new ItemStack(MeadowItems.ElevatorPlatform, 1));
        rig.Anna.UseBlock(rail);
        rig.Until(() => rig.Anna.Lifts.Count == 1 && rig.Anna.Inventory[0].IsEmpty, "die Plattform hängt");
        return rig.Anna.Lifts.Values.First();
    }

    [Test]
    public static void ItCarriesPlayersAnimalsAndThings() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir, two: true);
        var (f, _, _) = Build(rig);
        var lift = Hang(rig, f);
        Assert.True(lift.Deck == new ElevatorDeck(f.X, f.Z, 0, 1) && lift.Y == f.Y, $"unten, auf der freien Seite ({lift.Deck}, {lift.Y})");
        var anna = new Rider(rig.Anna, new(f.X + 0.8, f.Y + 0.5, f.Z + 1.2));
        var bernd = new Rider(rig.Bernd!, new(f.X + 1.6, f.Y + 0.5, f.Z + 0.5));
        rig.Server.DropItemForTest(new(f.X + 0.4, f.Y + 0.6, f.Z + 1.7), new ItemStack(BlockIds.Stone, 3), 120); // niemand soll sie gleich einsammeln
        void Until(Func<bool> done, string what) => rig.Until(() => { anna.Step(); bernd.Step(); return done(); }, what);
        Until(() => anna.Body.OnDeck is not null && bernd.Body.OnDeck is not null, "beide stehen darauf");
        Until(() => rig.Server.ElevatorRidersForTest(f.X, f.Z) == 1, "die Steine auch");

        rig.Anna.PullElevator(lift.Id, ElevatorPart.Up);
        Until(() => lift.V > 0.4, "sie fährt an");
        double worst = 0;
        int pig = -1;
        rig.Until(() =>
        {
            anna.Step();
            bernd.Step();
            if (rig.Server.ElevatorForTest(f.X, f.Z) is { } now) worst = System.Math.Max(worst, System.Math.Abs(now.Y - lift.Y));
            // ein zahmes Schwein, es kommt erst in der Höhe dazu; ein wildes liefe vor den beiden davon und spränge auch hinunter
            if (pig < 0 && lift.Y > f.Y + 3.2) pig = rig.Server.SpawnAnimalForTest(EntityKind.Pig, 0, new(f.X + 1.2, lift.Body.Top + 0.3, f.Z + 1.2), 6);
            return lift.V == 0 && System.Math.Abs(lift.Y - (f.Y + 5 - Thick)) < 0.001;
        }, "hält bündig mit dem Stockwerk");
        Assert.True(worst < 0.4, $"Server und Spiel fahren gemeinsam (Abstand {worst:0.00})");
        Assert.True(anna.WorstGap < 0.01 && bernd.WorstGap < 0.01, $"beide bleiben darauf ({anna.WorstGap:0.000}, {bernd.WorstGap:0.000})");
        var home = rig.Server.PositionForTest("Bernd")!.Value;
        Until(() => System.Math.Abs(rig.Server.PositionForTest("Bernd")!.Value.Y - f.Y - 5) < 0.05, "auch für den Server oben");
        Until(() => rig.Server.AnimalPositionForTest(pig) is { } at && System.Math.Abs(at.Y - f.Y - 5) < 0.01, "das Schwein ist oben"); // es darf dabei hüpfen
        Assert.True(rig.Server.LooseItemPositions(BlockIds.Stone) is [var stone] && System.Math.Abs(stone.Y - f.Y - 5) < 0.05, "die Steine sind oben");
        Assert.True(rig.Bernd!.Lifts.Values.First() is { } same && same.Y == lift.Y, "beide Spiele zeigen dieselbe Stelle");
        Assert.True(rig.Anna.Stats is null || rig.Anna.Stats.Health >= rig.Anna.Stats.MaxHealth - 0.01f, "niemand nimmt Schaden");

        // wer aussteigt, ruft sie wieder hinab und bleibt darunter stehen: Sie wartet über seinem Kopf
        rig.Server.RemoveCreatureForTest(pig);
        anna.Input = default;
        bernd.Body.Position = new(f.X + 1.3, f.Y + 0.01, f.Z + 1);
        Until(() => rig.Server.PositionForTest("Bernd")!.Value.Y < f.Y + 0.1, "Bernd steht im Schacht");
        rig.Anna.PullElevator(lift.Id, ElevatorPart.Down);
        Until(() => lift.V < -0.3, "hinab");
        Until(() => lift.V == 0, "sie wartet");
        Assert.True(lift.Y > f.Y + 1.8 && lift.Y < f.Y + 2, $"über seinem Kopf ({lift.Y - f.Y:0.00})");
        bernd.Body.Position = new(f.X + 1.3, f.Y + 0.01, f.Z + 3);
        Until(() => lift.V == 0 && lift.Y == f.Y, "er geht weg, sie setzt auf");
        Assert.True(anna.Body.OnDeck is not null && anna.WorstGap < 0.01, "Anna fuhr mit");
    });

    [Test]
    public static void SwitchesRailsAndSaving() => SmokeTests.In(dir =>
    {
        BlockPos f, high;
        using (var rig = new SmokeTests.Rig(dir))
        {
            (f, _, high) = Build(rig);
            var anna = new Rider(rig.Anna, new(f.X + 1.4, f.Y + 0.01, f.Z + 1));
            void Until(Func<bool> done, string what) => rig.Until(() => { anna.Step(); return done(); }, what);
            rig.Anna.UseBlock(high);
            rig.Until(() => rig.Said.Any(t => t.Contains("gehört keine Plattform")), "ohne Plattform sagt der Schalter es");
            var lift = Hang(rig, f);
            rig.Hold("Anna", rig.Anna, new ItemStack(MeadowItems.ElevatorPlatform, 1));
            rig.Anna.UseBlock(f.Offset(0, 1, 0));
            rig.Until(() => rig.Said.Any(t => t.Contains("hängt schon eine Plattform")), "nur eine je Schiene");
            // Schiene verlängern: die Wand reicht bis 9, dann trägt sie sich noch vier weit
            rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.ElevatorRail, 3));
            rig.Anna.UseBlock(f.Offset(0, 4, 0));
            rig.Until(() => rig.Anna.World.GetBlock(f.Offset(0, 8, 0)) == BlockIds.ElevatorRail && rig.Anna.Inventory[0].Count == 2, "oben angesetzt");
            // in die Plattform setzt man nichts
            rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.Stone, 1));
            rig.Anna.RequestPlace(f.Offset(1, 0, 0));
            rig.Pump();
            Until(() => anna.Body.OnDeck is not null, "Anna steht darauf");
            Assert.True(rig.Anna.World.GetBlock(f.Offset(1, 0, 0)) == BlockIds.Air && rig.Anna.Inventory[0].Count == 1, "kein Block in der Plattform");
            rig.Anna.UseBlock(high);
            Until(() => lift.V > 0.3, "der Schalter ruft sie");
            // mitten in der Fahrt: Block in den Schacht, sie bleibt darunter stehen
            rig.Server.SetBlocks((f.Offset(1, 6, 1), BlockIds.Stone));
            Until(() => lift.V == 0 && lift.Y > f.Y + 3, "aufgehalten");
            Assert.True(lift.Y == f.Y + 4, $"mit Platz für den Kopf ({lift.Y - f.Y:0.00})");
            Until(() => rig.Said.Any(t => t.Contains("Schacht ist versperrt")), "und sagt warum");
            rig.Server.SetBlocks((f.Offset(1, 6, 1), BlockIds.Air));
            rig.Anna.UseBlock(high);
            Until(() => lift.V == 0 && lift.Y == f.Y + 5 - Thick, "oben");
            Until(() => System.Math.Abs(rig.Server.PositionForTest("Anna")!.Value.Y - f.Y - 5) < 0.02, "Anna auch");
        }
        using var server = new GameServer(MechanicsTests.Options(dir));
        server.Start();
        server.NoSightForTest = true;
        using var client = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        void Later(Func<bool> done, string what) => Assert.Eventually(done, () => client.Poll(_ => { }), what, 15000);
        Later(() => client.Lifts.Count == 1 && client.World.HasChunk(f.Chunk), "die Plattform ist gespeichert");
        Assert.True(client.Lifts.Values.First().Y == f.Y + 5 - Thick, "an ihrer Stelle");
        Later(() => server.PositionForTest("Anna") is { } p && System.Math.Abs(p.Y - f.Y - 5) < 0.1, "Anna steht wieder darauf");
        // die Schiene bei der Plattform weg: Sie fällt als Gegenstand
        client.RequestBreak(f.Offset(0, 4, 0));
        Later(() => client.Lifts.Count == 0, "ohne Schiene kein Aufzug");
        Later(() => server.LooseItemCount(MeadowItems.ElevatorPlatform) == 1, "sie liegt als Gegenstand da");
    });

    [Test]
    public static void TheWinchPullsFaster() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        var (f, _, _) = Build(rig);
        var lift = Hang(rig, f);
        var anna = new Rider(rig.Anna, new(f.X + 1.4, f.Y + 0.4, f.Z + 1));
        void Until(Func<bool> done, string what) => rig.Until(() => { anna.Step(); return done(); }, what);
        double Top(ElevatorPart way)
        {
            double most = 0;
            rig.Anna.PullElevator(lift.Id, way);
            Until(() => lift.V != 0, "fährt");
            Until(() => { most = System.Math.Max(most, System.Math.Abs(lift.V)); return lift.V == 0; }, "hält");
            return most;
        }
        double hand = Top(ElevatorPart.Up);
        Assert.True(hand is > 0.5 and < 0.62, $"von Hand {hand:0.00}");
        // Winde links neben der Schiene, die Welle nach Westen, an der Achse ein Wasserrad
        var winch = f.Offset(-1, 1, 0);
        rig.Server.SetBlocks((winch, BlockIds.ElevatorWinch + 3), (winch.Offset(-1, 0, 0), BlockIds.Axle));
        MechanicsTests.Stream(rig.Server, winch.Offset(-2, 0, 0));
        rig.Until(() => rig.Server.PowerAt(winch).Supply >= Elevators.Demand, "Kraft an der Winde");
        double idle = rig.Server.PowerAt(winch).Demand, busy = 0; // Welle und Lager bremsen immer ein wenig
        rig.Anna.PullElevator(lift.Id, ElevatorPart.Down);
        double fast = 0;
        Until(() => lift.V != 0, "fährt");
        Until(() =>
        {
            fast = System.Math.Max(fast, System.Math.Abs(lift.V));
            busy = System.Math.Max(busy, rig.Server.PowerAt(winch).Demand);
            return lift.V == 0;
        }, "hält");
        Assert.True(System.Math.Abs(busy - idle - Elevators.Demand) < 0.01, $"nur in Fahrt braucht sie Kraft ({idle:0.00}, {busy:0.00})");
        Assert.True(fast > 2.2, $"mit Winde {fast:0.00}");
        Assert.True(anna.WorstGap < 0.01, "auch schnell ohne Ruck: " + anna.Worst);
    });
}
