using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Göpel (Bronzezeit): Das Tier geht wirklich im Kreis, seine Kraft kommt in der Mühle an, und ohne Futter, Platz oder Tier steht alles.</summary>
public static class GinTests
{
    /// <summary>
    /// Server mit Anna auf einer Plattform in der Luft. Der Göpel steht in der Mitte; seine Welle geht oben hinaus, läuft als Achse nach Osten über den
    /// Laufkreis hinweg und treibt dort eine Steinmühle.
    /// </summary>
    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos Foot;
        public readonly string Dir;
        public readonly List<string> Said = [];
        public bool Keep;

        public Game(string? dir = null, BlockPos? foot = null, float dayMinutes = 48)
        {
            Dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = Dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"],
                SpawnCreatures = false, Settings = new WorldSettings { DayLengthMinutes = dayMinutes },
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Foot = foot ?? MechanicsTests.Area(Anna, Pump);
            Until(() => Anna.World.HasChunk(Foot.Offset(-6, 0, -6).Chunk) && Anna.World.HasChunk(Foot.Offset(7, 3, 6).Chunk) && Anna.World.HasChunk(Foot.Offset(0, -3, 0).Chunk), "geladen");
        }

        public BlockPos Mill => Foot.Offset(5, 1, 0);

        public void Pump() => Anna.Poll(e => { if (e is ClientEvent.Chat c) Said.Add(c.Text); });

        public void Until(Func<bool> done, string what) => Assert.Eventually(done, Pump, what, 20000);

        /// <summary>So viele Sekunden im Spiel ohne Pause durchrechnen.</summary>
        public void Run(double seconds, Action? each = null)
        {
            Server.HoldForTest(() =>
            {
                for (int i = 0; i < seconds * GameServer.TicksPerSecond; i++)
                {
                    Server.StepForTest();
                    each?.Invoke();
                }
            });
            Pump();
        }

        public void Build(bool mill = true)
        {
            var b = new Dictionary<BlockPos, ushort>();
            for (int z = -5; z <= 5; z++)
            for (int x = -5; x <= 6; x++)
            {
                b[Foot.Offset(x, -1, z)] = BlockIds.Stone;
                for (int y = 0; y <= 4; y++) b[Foot.Offset(x, y, z)] = BlockIds.Air;
            }
            b[Foot] = BlockIds.Gin;
            b[Foot.Offset(0, 1, 0)] = BlockIds.GinTop;
            if (mill)
            {
                b[Foot.Offset(0, 2, 0)] = PowerNet.Gear(3, 0);
                for (int x = 1; x <= 4; x++) b[Foot.Offset(x, 2, 0)] = BlockIds.Axle;
                b[Foot.Offset(5, 2, 0)] = PowerNet.Gear(1, 3);
                b[Mill] = BlockIds.Millstone;
                b[Foot.Offset(5, 0, 0)] = BlockIds.Stone;
            }
            Server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
            Until(() => Anna.World.GetBlock(Foot) == BlockIds.Gin && Anna.World.GetBlock(Foot.Offset(5, 0, 0)) == (mill ? BlockIds.Stone : BlockIds.Air), "der Göpel steht");
        }

        public void Set(BlockPos at, ushort id)
        {
            Server.SetBlocks((at, id));
            Until(() => Anna.World.GetBlock(at) == id, $"{BlockRegistry.Get(id).Name} steht");
        }

        /// <summary>Ein zahmes Tier neben dem Kreis, satt bis obenhin.</summary>
        public int Animal(EntityKind kind = EntityKind.Cattle, byte variant = Livestock.Female, double portions = 10, double x = 0, double z = 4)
        {
            int id = Server.SpawnAnimalForTest(kind, variant, new Vec3d(Foot.X + 0.5 + x, Foot.Y, Foot.Z + 0.5 + z), 3);
            Server.SetLivestockForTest(id, portions);
            Server.HarnessForTest(id);
            return id;
        }

        public void Fill(int count) => Server.PutInContainerForTest(Mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, count));

        public (GinState State, int Animal, bool OnRing, double Turn, float Shaft) Gin => Server.GinForTest(Foot)!.Value;

        public Vec3d At(int animal) => Server.DraftForTest(animal)!.Value.At;

        public (double Angle, double Radius) Polar(int animal) => Draft.GinPolar(Foot, At(animal));

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!Keep) MechanicsTests.Cleanup(Dir);
        }
    }

    private static double Apart(double a, double b) => System.Math.Abs(System.Math.IEEERemainder(a - b, System.Math.Tau));

    [Test]
    public static void EveryCellAnAnimalTouchesOnTheRingIsChecked()
    {
        // Das Feld, das der Laufkreis freihält, muss jedes Feld enthalten, das der breiteste Körper unterwegs berührt, und keines der Säule
        var seen = new HashSet<(int, int)>();
        double half = Creatures.Get(EntityKind.Cattle).HalfWidth;
        for (int i = 0; i < 3600; i++)
        {
            var at = Draft.GinSpot(new BlockPos(0, 0, 0), i * System.Math.Tau / 3600);
            for (int x = (int)System.Math.Floor(at.X - half); x <= (int)System.Math.Floor(at.X + half); x++)
            for (int z = (int)System.Math.Floor(at.Z - half); z <= (int)System.Math.Floor(at.Z + half); z++) seen.Add((x, z));
        }
        Assert.True(seen.All(c => System.Math.Max(System.Math.Abs(c.Item1), System.Math.Abs(c.Item2)) is 2 or Draft.GinReach), "nur die beiden äußeren Ringe des Platzes");
        Assert.Equal(Draft.GinSize * Draft.GinSize - 9, seen.Count, "und davon jedes Feld");

        // Unter dem Zugbaum hindurch: Er liegt über dem größten Tier
        foreach (var kind in new[] { EntityKind.Cattle, EntityKind.Goat, EntityKind.Sheep, EntityKind.Pig })
            Assert.True(Creatures.Get(kind).Height < 1.75, $"{kind} passt unter den Zugbaum");
    }

    [Test]
    public static void TheStateInTheBlockTellsForceAndSpeed()
    {
        for (int force = 1; force <= Draft.GinMaxForce; force++)
        {
            ushort id = Draft.GinBlock(GinState.Pulls, force);
            Assert.True(Draft.IsGinFoot(id) && Draft.GinForce(id) == force && Mechanics.IsSource(id) && Mechanics.IsTicked(id), $"Kraft {force} steht in der Kennung");
            Assert.Equal(BlockIds.Gin, Modern.ItemOf(id), "derselbe Gegenstand");
        }
        foreach (var state in new[] { GinState.Empty, GinState.Rests, GinState.Hungry, GinState.Braked })
            Assert.True(Draft.GinStateOf(Draft.GinBlock(state)) == state && Draft.GinForce(Draft.GinBlock(state)) == 0, $"{state} gibt keine Kraft");
        Assert.True(Draft.Strength(EntityKind.Cattle, Livestock.Male) <= Draft.GinMaxForce, "der Stier passt hinein");
        Assert.True(!Mechanics.IsSource(BlockIds.GinTop) && PowerNet.Links(BlockIds.Gin, 2, BlockIds.GinTop), "oben geht nur die Welle durch");
        for (int d = 0; d < 6; d++)
            Assert.True(PowerNet.HasPort(BlockIds.GinTop, d) == (d is 2 or 3), "ringsum läuft das Tier: Anschlüsse nur oben und unten");
    }

    [Test]
    public static void TheCowWalksTheRingAndTheMillGrinds()
    {
        using var g = new Game();
        g.Build();
        int cow = g.Animal();
        g.Fill(6);
        g.Run(1);
        Assert.True(g.Server.PowerAt(g.Mill) is { Supply: 0 } && g.Gin.State == GinState.Empty, "ohne Tier keine Kraft");

        g.Server.HitchForTest(cow, g.Foot);
        g.Run(4);
        Assert.True(g.Gin is { State: GinState.Pulls, OnRing: true } && g.Gin.Animal == cow, $"die Kuh zieht ({g.Gin})");
        int force = Draft.Strength(EntityKind.Cattle, Livestock.Female);
        Assert.True(g.Server.PowerAt(g.Mill) is { Ratio: 1 } p && p.Supply == force, $"ihre Kraft kommt in der Mühle an ({g.Server.PowerAt(g.Mill)})");

        // Schritt für Schritt: Sie bleibt auf dem Kreis, geht immer in dieselbe Richtung, und zwar so schnell, wie der Zugbaum sich dreht
        double last = 0, turned = 0, worstRadius = 0, worstStep = 0;
        bool first = true;
        g.Run(12, () =>
        {
            var (angle, radius) = g.Polar(cow);
            double step = first ? 0 : System.Math.IEEERemainder(angle - last, System.Math.Tau);
            if (!first) worstStep = System.Math.Max(worstStep, System.Math.Abs(step - g.Gin.Turn / GameServer.TicksPerSecond));
            (last, first) = (angle, false);
            turned += step;
            worstRadius = System.Math.Max(worstRadius, System.Math.Abs(radius - Draft.GinRadius));
        });
        Assert.True(worstRadius < 0.02 && worstStep < 0.002, $"genau auf dem Kreis (Abweichung {worstRadius:0.0000} Blöcke, {worstStep:0.00000} rad je Takt)");
        double full = Draft.GinPace / Draft.GinRadius * 12;
        Assert.True(System.Math.Abs(turned - full) < 0.1, $"zwölf Sekunden, {turned:0.00} rad statt {full:0.00}");
        Assert.True(turned > 0, "von oben gesehen rechtsherum");

        // Ist alles gemahlen, will niemand mehr Kraft: Das Tier bleibt stehen, die Welle auch
        g.Run(20);
        Assert.True(g.Server.ContainerSlotsForTest(g.Mill)[ContainerRules.MachineOutSlot] is { Id: ItemIds.Flour, Count: 6 }, "das Mehl ist fertig");
        g.Run(2);
        var still = g.At(cow);
        double fed = g.Server.AnimalForTest(cow)!.Value.Portions;
        g.Run(5);
        Assert.True(g.Gin is { State: GinState.Rests, Turn: 0, Shaft: 0 } && (g.At(cow) - still).Length < 0.01, $"es ruht ({g.Gin})");
        Assert.Equal(fed, g.Server.AnimalForTest(cow)!.Value.Portions, "Ruhen kostet nichts");
        g.Until(() => BlockInfo.StateText(g.Anna.World, g.Foot, g.Anna.World.GetBlock(g.Foot)).Contains("Ruht"), "beim Anschauen steht, dass es ruht");
        g.Fill(3);
        g.Run(3);
        Assert.True(g.Gin.State == GinState.Pulls, "neues Korn: es geht weiter");
    }

    [Test]
    public static void TheShaftAlsoLeavesThroughTheFloor()
    {
        using var g = new Game();
        g.Build(mill: false);
        var mill = g.Foot.Offset(0, -2, 0);
        g.Server.SetBlocks((g.Foot.Offset(0, -1, 0), BlockIds.AxleY), (mill, BlockIds.Millstone), (mill.Offset(0, -1, 0), BlockIds.Stone));
        g.Server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 4));
        int bull = g.Animal(variant: Livestock.Male);
        g.Server.HitchForTest(bull, g.Foot);
        g.Run(4);
        Assert.True(g.Server.PowerAt(mill) is { Ratio: 1 } p && p.Supply == Draft.Strength(EntityKind.Cattle, Livestock.Male), $"Kraft unter dem Boden ({g.Server.PowerAt(mill)})");
    }

    /// <summary>
    /// Das Tier geht immer rechtsherum, und die Welle dreht mit ihm, auch wenn eine zweite Quelle im Netz hängt und beim Zählen zuerst kommt: ein
    /// Windrad am selben Strang, einmal im Osten und einmal im Westen.
    /// </summary>
    [Test]
    public static void TheShaftFollowsTheAnimalWithASecondSource()
    {
        using var g = new Game();
        g.Build(mill: false);
        int against = 0;
        foreach (int side in (int[])[1, -1])
        {
            var wind = g.Foot.Offset(2 * side, 2, 0);
            g.Server.SetBlocks((g.Foot.Offset(-side, 2, 0), BlockIds.Air), (g.Foot.Offset(-2 * side, 2, 0), BlockIds.Air), (g.Foot.Offset(0, 2, 0), PowerNet.Gear(3, side > 0 ? 0 : 1)),
                (g.Foot.Offset(side, 2, 0), BlockIds.Axle), (wind, Rotors.Make(new RotorState(RotorKind.WindSmall, 0, 0))));
            g.Until(() => Rotors.Is(g.Anna.World.GetBlock(wind)) && g.Anna.World.GetBlock(g.Foot.Offset(-2 * side, 2, 0)) == BlockIds.Air, "das Windrad hängt am Strang");
            var all = PowerNet.Network(g.Anna.World, g.Foot, []);
            Assert.True(all.Contains(wind) && all.Contains(g.Foot), $"ein Netz aus {all.Count} Teilen");
            foreach (var start in all)
            {
                var net = PowerNet.Network(g.Anna.World, start, []);
                var turning = PowerNet.Turning(g.Anna.World, net);
                if (turning[g.Foot] < 0) against++;
                int mate = turning[g.Foot] * turning[wind];
                Draft.FollowGins(g.Anna.World, net, turning);
                Assert.True(turning[g.Foot] == 1 && turning[g.Foot] * turning[wind] == mate, $"gezählt ab {start}: Göpel {turning[g.Foot]}, Windrad {turning[wind]}");
            }
        }
        Assert.True(against > 0, "ohne die Regel liefe die Welle hier einmal gegen das Tier");
    }

    [Test]
    public static void HungryItStopsAndATroughBesideTheRingKeepsItGoing()
    {
        using var g = new Game(dayMinutes: 2); // eine Spielstunde dauert fünf Sekunden
        g.Build();
        g.Fill(64);
        int cow = g.Animal(portions: 1);
        g.Server.HitchForTest(cow, g.Foot);
        g.Run(3);
        Assert.True(g.Gin.State == GinState.Pulls, $"mit einer Portion im Bauch geht es los ({g.Gin})");
        g.Run(12);
        Assert.True(g.Gin.State == GinState.Hungry && g.Server.PowerAt(g.Mill).Supply == 0, $"dann ist es hungrig und steht ({g.Gin}, {g.Server.PowerAt(g.Mill)})");
        var still = g.At(cow);
        g.Run(3);
        Assert.True((g.At(cow) - still).Length < 0.01 && g.Gin.Shaft == 0, "Tier und Welle stehen");
        g.Until(() => BlockInfo.StateText(g.Anna.World, g.Foot, g.Anna.World.GetBlock(g.Foot)) == "Steht still: braucht Futter", "beim Anschauen steht der Grund");

        // Der Trog steht auf der anderen Seite des Kreises: Es weiß davon, geht hin und frisst im Vorbeigehen
        var side = new Vec3d(2 * (g.Foot.X + 0.5) - still.X, still.Y, 2 * (g.Foot.Z + 0.5) - still.Z);
        var trough = Enumerable.Range(-4, 9).SelectMany(x => Enumerable.Range(-4, 9).Select(z => g.Foot.Offset(x, 0, z)))
            .Where(p => System.Math.Max(System.Math.Abs(p.X - g.Foot.X), System.Math.Abs(p.Z - g.Foot.Z)) == 4).MinBy(p => (p.Center - side).Length);
        g.Set(trough, BlockIds.Trough);
        g.Server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Wheat, 40));
        g.Run(20);
        int left = g.Server.ContainerSlotsForTest(trough)[0].Count;
        Assert.True(g.Gin.State == GinState.Pulls && left < 40, $"es zieht wieder und hat gefressen ({g.Gin}, noch {left} im Trog)");

        // Verbrauch: 24 Spielstunden (zwei Minuten) an der Arbeit
        g.Fill(64);
        double per = Chickens.TroughPerPortion(ItemIds.Wheat);
        double before = g.Server.AnimalForTest(cow)!.Value.Portions + left / per;
        g.Run(120);
        double after = g.Server.AnimalForTest(cow)!.Value.Portions + g.Server.ContainerSlotsForTest(trough)[0].Count / per;
        Assert.True(System.Math.Abs(before - after - 24 * Draft.GinAppetite) < 1.5, $"ein Tag Arbeit kostet {before - after:0.0} Portionen");
        Assert.True(Chickens.TroughPortions / (24 * Draft.GinAppetite) > 0.5, "ein voller Trog reicht mehr als einen halben Tag");
    }

    [Test]
    public static void ABlockedRingStopsItAndTheLookSaysWhere()
    {
        using var g = new Game();
        g.Build();
        g.Fill(64);
        int cow = g.Animal();
        g.Server.HitchForTest(cow, g.Foot);
        g.Run(4);
        Assert.True(g.Gin.State == GinState.Pulls, "es zieht");
        string Look() => BlockInfo.StateText(g.Anna.World, g.Foot.Offset(0, 1, 0), g.Anna.World.GetBlock(g.Foot.Offset(0, 1, 0)));

        // Neben dem Weg (in der Mitte und außerhalb) stört nichts
        g.Set(g.Foot.Offset(1, 0, 1), BlockIds.Stone);
        g.Set(g.Foot.Offset(-4, 0, 0), BlockIds.Stone);
        g.Run(3);
        Assert.True(g.Gin.State == GinState.Pulls && Look() == "Gibt 5 Kraft", $"innen und außen ist Platz („{Look()}“)");

        foreach (var (at, id, what) in new[] { (new BlockPos(0, 0, 3), BlockIds.Stone, "im Weg"), (new BlockPos(1, 1, 0), BlockIds.Stone, "im Weg"), (new BlockPos(-2, -1, -2), BlockIds.Air, "Boden") })
        {
            var p = g.Foot.Offset(at.X, at.Y, at.Z);
            ushort was = g.Anna.World.GetBlock(p);
            g.Set(p, id);
            g.Run(2);
            var still = g.At(cow);
            g.Run(3);
            Assert.True(g.Gin.State == GinState.Rests && (g.At(cow) - still).Length < 0.05 && g.Server.PowerAt(g.Mill).Supply == 0, $"{what}: es steht ({g.Gin})");
            Assert.True(Look().Contains(what) && Look().Contains($"{p.X} {p.Y} {p.Z}"), $"beim Anschauen steht, wo: „{Look()}“");
            g.Set(p, was);
            g.Run(5);
            Assert.True(g.Gin.State == GinState.Pulls && g.Gin.Animal == cow, $"frei geräumt geht es weiter ({g.Gin})");
        }
    }

    [Test]
    public static void ItStaysHitchedThroughSavingAndLoading()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos foot;
        double angle;
        using (var g = new Game(dir) { Keep = true })
        {
            g.Build();
            g.Fill(64);
            foot = g.Foot;
            int cow = g.Animal();
            g.Server.HitchForTest(cow, foot);
            g.Run(8);
            Assert.True(g.Gin.State == GinState.Pulls, "es zieht");
            angle = g.Polar(cow).Angle;
        }
        using (var g = new Game(dir, foot))
        {
            g.Until(() => g.Gin is { State: GinState.Pulls, OnRing: true }, "nach dem Laden zieht es wieder");
            g.Run(1);
            int cow = g.Gin.Animal;
            Assert.True(g.Server.DraftForTest(cow) is { Harnessed: true, Work: DraftWork.Gin }, "dasselbe Tier");
            Assert.True(g.Server.PowerAt(g.Mill).Supply == Draft.Strength(EntityKind.Cattle, Livestock.Female), "die Kraft ist wieder da");
            Assert.True(System.Math.Abs(g.Polar(cow).Radius - Draft.GinRadius) < 0.05, "auf seinem Kreis");
        }
    }

    [Test]
    public static void ServerAndGameTurnAtTheSameSpeedAndTheSameWay()
    {
        using var g = new Game();
        g.Build();
        g.Fill(64);
        // Hinter der Mühle geht die Achse weiter: Mit einem zweiten Verbraucher ist ein Schaf überlastet und geht langsamer
        int sheep = g.Animal(EntityKind.Sheep);
        g.Server.HitchForTest(sheep, g.Foot);
        g.Run(5);
        Compare("Schaf an der Mühle", slower: true);
        double sheepTurn = g.Gin.Turn;
        Assert.True(sheepTurn > 0 && System.Math.Abs(sheepTurn - Draft.GinTurn(g.Gin.Shaft)) < 0.001, $"das Schaf geht, wie die Welle dreht ({g.Gin})");

        // Großes Zahnrad: vom Rand auf die Welle, die Mühle dahinter läuft langsamer, die Quelle gleich schnell
        g.Server.SetBlocks((g.Foot.Offset(4, 2, 0), PowerNet.Gear(1, 2)), (g.Foot.Offset(4, 3, 0), BlockIds.LargeGear));
        g.Until(() => g.Anna.World.GetBlock(g.Foot.Offset(4, 3, 0)) == BlockIds.LargeGear, "das große Zahnrad liegt");
        g.Run(2);
        Compare("mit großem Zahnrad", slower: false);

        // Bremse: Alles steht, und das Spiel weiß es auch
        g.Server.SetBlocks((g.Foot.Offset(4, 3, 0), BlockIds.Air), (g.Foot.Offset(4, 2, 0), BlockIds.Axle), (g.Foot.Offset(2, 2, 0), PowerNet.Brake(0, true)));
        g.Until(() => PowerNet.BrakeEngaged(g.Anna.World.GetBlock(g.Foot.Offset(2, 2, 0))), "die Bremse ist angezogen");
        g.Run(2);
        Assert.True(g.Gin is { State: GinState.Braked, Turn: 0, Shaft: 0 }, $"gebremst ({g.Gin})");
        g.Until(() => Draft.GinStateOf(g.Anna.World.GetBlock(g.Foot)) == GinState.Braked && SpeedInGame(0) == 0, "auch im Spiel steht es");
        g.Set(g.Foot.Offset(2, 2, 0), PowerNet.Brake(0, false));
        g.Run(2);
        Compare("Bremse gelöst", slower: true);

        void Compare(string what, bool slower)
        {
            g.Until(() => Draft.GinStateOf(g.Anna.World.GetBlock(g.Foot)) == GinState.Pulls, $"{what}: zieht auch im Spiel");
            float server = g.Gin.Shaft;
            Assert.True(slower ? server > 0 && server < Draft.GinSpin * 0.9f : System.Math.Abs(server - Draft.GinSpin) < 0.001f, $"{what}: Welle {server:0.000}");
            var net = PowerNet.Network(g.Anna.World, g.Foot, []);
            for (int start = 0; start < net.Count; start++) // von wo aus das Spiel das Netz zählt, darf nichts ändern
                Assert.True(System.Math.Abs(SpeedInGame(start) - server) < 0.0001f, $"{what}: Spiel {SpeedInGame(start):0.0000}, Server {server:0.0000}, gezählt ab {net[start]}");
            Assert.True(System.Math.Sign(g.Gin.Turn) == 1, $"{what}: das Tier geht mit der Welle");
        }

        // Drehzahl der Welle mit Vorzeichen, wie der Zeichner sie rechnet
        float SpeedInGame(int start)
        {
            var world = g.Anna.World;
            var all = PowerNet.Network(world, g.Foot, []);
            var net = PowerNet.Network(world, all[start % all.Count], []);
            var turning = PowerNet.Turning(world, net);
            WaterWheels.FollowStream(world, net, turning);
            Draft.FollowGins(world, net, turning);
            return PowerNet.Speeds(world, net)[g.Foot] * turning[g.Foot];
        }
    }

    [Test]
    public static void HitchingAndUnhitchingByHand()
    {
        using var g = new Game();
        g.Build(mill: false);
        g.Set(g.Foot, BlockIds.Air);
        g.Set(g.Foot.Offset(0, 1, 0), BlockIds.Air);
        var stand = new Vec3d(g.Foot.X + 0.5, g.Foot.Y, g.Foot.Z + 2.5);
        g.Anna.SendChat(FormattableString.Invariant($"/tp {stand.X} {stand.Y} {stand.Z}"));
        g.Until(() => g.Server.PositionForTest("Anna") is { } p && (p - stand).Length < 0.6, "Anna steht am Platz");

        // Aufstellen: zwei Blöcke hoch, und kein zweiter so nah, dass sich die Kreise schneiden
        Hold(new ItemStack(BlockIds.Gin, 2));
        g.Anna.RequestPlace(g.Foot);
        g.Until(() => g.Anna.World.GetBlock(g.Foot) == BlockIds.Gin && g.Anna.World.GetBlock(g.Foot.Offset(0, 1, 0)) == BlockIds.GinTop, "der Göpel steht, zwei Blöcke hoch");
        g.Anna.RequestPlace(g.Foot.Offset(3, 0, 1));
        g.Until(() => g.Said.Any(t => t.Contains($"{Draft.GinSize} × {Draft.GinSize}")), "zu nah an einem anderen");
        Assert.True(g.Anna.World.GetBlock(g.Foot.Offset(3, 0, 1)) == BlockIds.Air, "der zweite steht nicht");
        Hold(default);

        // Ohne Tier am Seil gibt es eine Antwort; mit Tier spannt der Klick es an
        g.Said.Clear();
        g.Anna.UseBlock(g.Foot);
        g.Until(() => g.Said.Any(t => t.Contains("Halfter")), "ohne Tier sagt er, was fehlt");
        int cow = g.Animal(z: 3), goat = g.Animal(EntityKind.Goat, z: 3.5, x: -1.5);
        g.Until(() => g.Anna.Entities.ContainsKey(cow) && g.Anna.Entities.ContainsKey(goat), "Tiere da");
        Lead(cow);
        g.Anna.UseBlock(g.Foot.Offset(0, 1, 0)); // auch oben am Zahnkranz
        g.Until(() => g.Anna.Entities.GetValueOrDefault(cow)?.Harness is { Work: DraftWork.Gin, LedBy: 0 }, "die Kuh ist angespannt, das Seil ist ab");
        g.Until(() => g.Gin.OnRing && g.Gin.Animal == cow, "sie geht von selbst an den Zugbaum");

        // Nur ein Tier: Der nächste Klick nimmt sie wieder ans Seil, die Ziege bleibt, wo sie ist
        g.Anna.UseEntity(cow);
        g.Until(() => g.Anna.Entities.GetValueOrDefault(cow)?.Harness is { Work: DraftWork.None, LedBy: > 0 } && g.Gin is { State: GinState.Empty, Animal: 0 }, "Rechtsklick auf das Tier spannt es ab");
        g.Anna.UseBlock(g.Foot);
        g.Until(() => g.Gin.Animal == cow, "wieder angespannt");
        g.Anna.UseBlock(g.Foot);
        g.Until(() => g.Gin.Animal == 0 && g.Anna.Entities.GetValueOrDefault(cow)?.Harness is { LedBy: > 0 }, "Rechtsklick auf den Göpel spannt es auch ab");
        g.Anna.UseEntity(cow); // stehen lassen
        g.Until(() => g.Anna.Entities.GetValueOrDefault(cow)?.Harness is { LedBy: 0 }, "die Kuh steht frei");
        Lead(goat);
        g.Anna.UseBlock(g.Foot);
        g.Until(() => g.Gin.Animal == goat, "jetzt zieht die Ziege");
        g.Server.HitchForTest(cow, g.Foot);
        g.Run(2);
        Assert.True(new[] { cow, goat }.Count(id => g.Server.DraftForTest(id) is { Work: DraftWork.Gin }) == 1, "zwei Tiere an einem Göpel gibt es nicht");

        // Stirbt es, ist der Göpel leer
        g.Server.RemoveCreatureForTest(g.Gin.Animal);
        g.Run(1);
        Assert.True(g.Gin is { State: GinState.Empty, Animal: 0 }, "nach dem Tod ist der Göpel leer");
        int last = new[] { cow, goat }.First(id => g.Server.DraftForTest(id) is not null);
        g.Server.HitchForTest(last, g.Foot);
        g.Run(3);
        Assert.True(g.Gin.Animal == last, "angespannt");

        // Umschalt am Tier nimmt das Halfter ganz ab
        g.Server.MoveAnimalForTest(last, stand);
        g.Anna.UseEntity(last, shift: true);
        g.Until(() => g.Gin.Animal == 0 && g.Server.DraftForTest(last) is { Harnessed: false, Work: DraftWork.None }, "ohne Halfter kein Göpel");
        g.Server.HitchForTest(last, g.Foot);
        g.Run(1);

        // Abbauen: beide Hälften gehen, ein Göpel kommt zurück, das Tier steht frei im Halfter
        g.Anna.RequestBreak(g.Foot.Offset(0, 1, 0));
        g.Until(() => g.Anna.World.GetBlock(g.Foot) == BlockIds.Air && g.Anna.World.GetBlock(g.Foot.Offset(0, 1, 0)) == BlockIds.Air, "abgebaut");
        g.Until(() => g.Server.DraftForTest(last) is { Harnessed: true, Work: DraftWork.None }, "das Tier ist los");
        int found = 0;
        g.Until(() => (found = g.Anna.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == BlockIds.Gin).Sum(e => e.Count) + g.Anna.Inventory.CountOf(BlockIds.Gin)) > 0, "er liegt da");
        g.Run(1);
        found = g.Anna.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == BlockIds.Gin).Sum(e => e.Count) + g.Anna.Inventory.CountOf(BlockIds.Gin);
        Assert.Equal(1, found, "genau einmal");

        void Hold(ItemStack stack)
        {
            g.Server.SetSlotForTest("Anna", 0, stack);
            g.Anna.SelectSlot(0);
            g.Until(() => g.Anna.Inventory[0].Id == stack.Id && g.Anna.Inventory[0].Count == stack.Count, "in der Hand");
        }

        void Lead(int id)
        {
            g.Anna.UseEntity(id);
            g.Until(() => g.Anna.Entities.GetValueOrDefault(id)?.Harness is { LedBy: > 0 }, "am Seil");
        }
    }

    [Test]
    public static void AnAnimalThatCannotReachTheRingIsLetGo()
    {
        using var g = new Game();
        g.Build(mill: false);
        for (int z = 3; z <= 5; z++) // eingemauert neben dem Platz
        for (int x = -2; x <= 0; x++)
            if ((x, z) != (-1, 4)) g.Server.SetBlocks((g.Foot.Offset(x, 0, z + 1), BlockIds.Stone), (g.Foot.Offset(x, 1, z + 1), BlockIds.Stone));
        int goat = g.Animal(EntityKind.Goat, x: -1, z: 5);
        g.Server.HitchForTest(goat, g.Foot);
        g.Run(3);
        Assert.True(g.Gin is { State: GinState.Rests, OnRing: false }, $"unterwegs gibt es keine Kraft ({g.Gin})");
        g.Run(8);
        Assert.True(g.Gin is { State: GinState.Empty, Animal: 0 } && g.Server.DraftForTest(goat) is { Harnessed: true, Work: DraftWork.None }, $"es ist wieder los ({g.Gin})");
    }
}
