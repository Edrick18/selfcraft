using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Öfen und Maschinen im Zeitraffer: Schlafen alle, kommt in der Nacht alles so weit voran wie in derselben Spielzeit im Wachen. Jeder
/// Vergleich baut dieselbe Anlage zweimal auf, lässt dieselben Spielstunden vergehen (die Takte rechnet der Server ohne Pause,
/// <see cref="GameServer.HoldForTest"/>) und stellt die Ergebnisse nebeneinander.
/// </summary>
public static class SleepWorkTests
{
    /// <summary>Server, Anna (und auf Wunsch Bert), ein ebener Hof aus Stein um <see cref="Feet"/> und ein Bett am Rand.</summary>
    internal sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly GameClient? Bert;
        public readonly BlockPos Feet;
        private readonly string _dir = MechanicsTests.TempDir();

        /// <param name="wildfire">Greift Feuer über? Sonst nicht: Funken der Brenngruben sollen keine Messung stören.</param>
        public Game(bool second = false, bool wildfire = false)
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"],
                SpawnCreatures = false, QuickIgnite = true,
            });
            Server.Start();
            Server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
            Server.Info.Settings.FireSpread = wildfire;
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            if (second) Bert = GameClient.Connect("127.0.0.1", Server.Port, "Bert", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Wait(() => Anna.World.HasChunk(Feet.Chunk) && Anna.World.HasChunk(P(16, 14, 16).Chunk) && Anna.World.HasChunk(P(-4, 14, -8).Chunk), "Chunks");
            TestSite.ClearSky(Server, Anna, Feet, Pump);
            var ground = new List<(BlockPos, ushort)>();
            for (int z = -7; z <= 7; z++)
            for (int x = -5; x <= 14; x++)
            {
                ground.Add((P(x, -3, z), BlockIds.Stone));
                ground.Add((P(x, -2, z), BlockIds.Stone));
                ground.Add((P(x, -1, z), BlockIds.Stone));
                for (int y = 0; y <= 7; y++) ground.Add((P(x, y, z), BlockIds.Air));
            }
            Build([.. ground]);
            Server.AirTemperatureForTest = 10;
            SleepTests.Put(Server, Anna, P(-4, 0, -3), BlockIds.StrawBed, 1, Pump);
            if (second) SleepTests.Put(Server, Anna, P(-4, 0, -1), BlockIds.StrawBed, 1, Pump);
        }

        public BlockPos P(int x, int y, int z) => Feet.Offset(x, y, z);

        public void Pump() { Anna.Poll(_ => { }); Bert?.Poll(_ => { }); }

        public void Wait(Func<bool> ready, string what) => Assert.Eventually(ready, Pump, what);

        public void Build(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            var last = blocks[^1];
            Wait(() => Anna.World.GetBlock(last.Pos) == last.Id, $"{BlockRegistry.Get(last.Id).Name} steht");
        }

        public void Put(BlockPos pos, int slot, ushort item, int count) => Server.PutInContainerForTest(pos, slot, new ItemStack(item, count));

        public ItemStack[] Slots(BlockPos pos) => Server.ContainerSlotsForTest(pos);

        public int Count(BlockPos pos, ushort item) => Slots(pos).Where(s => !s.IsEmpty && s.Id == item).Sum(s => s.Count);

        public double Progress(BlockPos pos) => Server.ProgressForTest(pos);

        /// <summary>Es ist 22 Uhr; <paramref name="asleep"/>: Anna liegt im Bett, und der Zeitraffer läuft.</summary>
        public void Evening(bool asleep)
        {
            Server.SetTimeOfDayForTest(22);
            if (!asleep) return;
            Wait(() => Anna.Calendar.HourOfDay is > 21.9 and < 22.5, "es ist Abend");
            Anna.UseBlock(P(-4, 0, -3));
            Wait(() => Server.IsSleepingForTest("Anna") && Server.TimeRate == Sleeping.TimeScale, "Anna schläft, Zeitraffer");
        }

        /// <summary>So viele Spielstunden ohne Pause rechnen (nur in <see cref="GameServer.HoldForTest"/>); gibt die Dauer jedes Takts zurück (ms).</summary>
        public List<double> Pass(double hours, bool asleep)
        {
            var took = new List<double>();
            double end = Server.TotalDays + hours / 24;
            while (Server.TotalDays < end)
            {
                took.Add(Server.StepForTest());
                Assert.True(Server.TimeRate == (asleep ? Sleeping.TimeScale : 1), asleep ? "der Zeitraffer läuft durch" : "kein Zeitraffer");
            }
            return took;
        }

        public void Dispose()
        {
            Anna.Dispose();
            Bert?.Dispose();
            Server.Dispose();
            MechanicsTests.Cleanup(_dir);
        }
    }

    /// <summary>
    /// Dieselbe Anlage einmal im Wachen, einmal im Schlaf: <paramref name="build"/> baut sie, <paramref name="start"/> setzt sie in Gang,
    /// nach <paramref name="hours"/> Spielstunden liest <paramref name="read"/> das Ergebnis.
    /// </summary>
    private static (T Awake, T Asleep) Night<T>(double hours, Action<Game> build, Action<Game> start, Func<Game, T> read)
    {
        T Run(bool asleep)
        {
            using var g = new Game();
            build(g);
            g.Evening(asleep);
            T result = default!;
            g.Server.HoldForTest(() =>
            {
                start(g);
                g.Pass(hours, asleep);
                result = read(g);
            });
            return result;
        }
        return (Run(false), Run(true));
    }

    /// <summary>Gleich bis auf <paramref name="share"/> (Anteil) oder <paramref name="slack"/> (Stück).</summary>
    private static void Same(double awake, double asleep, string what, double share = 0.02, double slack = 0)
    {
        Assert.True(awake > 0, $"{what}: im Wachen ist überhaupt etwas geschehen ({awake:0.####})");
        Assert.True(System.Math.Abs(asleep - awake) <= System.Math.Max(awake * share, slack), $"{what}: im Schlaf so weit wie im Wachen ({asleep:0.####} statt {awake:0.####})");
    }

    // ---------------- Feuer ----------------

    [Test]
    public static void KilnAndCharcoalPileBurnThroughTheNight()
    {
        var kiln = (Game g) => g.P(0, -1, 0);
        var pile = (Game g) => g.P(4, -2, 0);
        var top = (Game g) => g.P(4, -1, 0); // die Feuerstelle auf dem Meiler, darüber ein Stein
        const double hours = 5;
        var (awake, asleep) = Night(hours, g =>
        {
            g.Build((kiln(g), BlockIds.PitKiln), (pile(g), BlockIds.FirewoodPile), (top(g), BlockIds.Campfire), (top(g).Offset(0, 1, 0), BlockIds.Stone));
            for (int i = 0; i < 4; i++) g.Put(kiln(g), i, ItemIds.RawBowl, 1);
            g.Put(kiln(g), ContainerRules.KilnFuelSlot, ItemIds.Firewood, FireRules.KilnFuel);
            g.Put(pile(g), 0, ItemIds.Firewood, FireRules.PileMax);
            g.Put(top(g), ContainerRules.FuelSlot, ItemIds.Firewood, FireRules.FirepitWood);
        }, g =>
        {
            g.Server.IgniteForTest(kiln(g));
            g.Server.IgniteForTest(top(g));
        }, g => (Kiln: g.Progress(kiln(g)), Pile: g.Progress(pile(g))));
        Same(awake.Kiln, asleep.Kiln, "Brenngrube");
        Same(asleep.Kiln, hours / FireRules.KilnHours(ItemIds.Firewood), "Brenngrube nach dem Kalender");
        Same(awake.Pile, asleep.Pile, "Meiler", 0.03);
    }

    [Test]
    public static void KilnLitInTheEveningIsDoneInTheMorning()
    {
        using var g = new Game();
        var kiln = g.P(0, -1, 0);
        g.Build((kiln, BlockIds.PitKiln));
        for (int i = 0; i < 4; i++) g.Put(kiln, i, ItemIds.RawBowl, 1);
        g.Put(kiln, ContainerRules.KilnFuelSlot, ItemIds.Charcoal, FireRules.KilnFuel); // Holzkohle: 10 Spielstunden
        g.Evening(true);
        g.Server.HoldForTest(() =>
        {
            g.Server.IgniteForTest(kiln);
            g.Server.SetProgressForTest(kiln, 0.5);
            g.Pass(4.9, true);
            Assert.True(g.Slots(kiln).Count(s => s.Id == ItemIds.RawBowl) == 4, "nach 4,9 Stunden noch roh");
            g.Pass(0.2, true);
            Assert.True(g.Slots(kiln).Count(s => s.Id == ItemIds.Bowl) == 4, "nach fünf Stunden Schlaf gebrannt");
        });
        g.Wait(() => g.Anna.World.GetBlock(kiln) == BlockIds.GroundStorage, "der Client sieht die fertige Töpferware");
    }

    /// <summary>Die Minute zum Abdecken ist echte Zeit, auch im Schlaf; ein schon abgedeckter Meiler muss sie nicht abwarten.</summary>
    [Test]
    public static void TimeToCoverThePileStaysReal()
    {
        using var g = new Game();
        BlockPos open = g.P(0, 0, 0), covered = g.P(4, -2, 0);
        g.Build((open, BlockIds.FirewoodPile), (open.Offset(0, 1, 0), BlockIds.Campfire), (covered, BlockIds.FirewoodPile),
            (covered.Offset(0, 1, 0), BlockIds.Campfire), (covered.Offset(0, 2, 0), BlockIds.Stone));
        foreach (var fire in new[] { open.Offset(0, 1, 0), covered.Offset(0, 1, 0) }) g.Put(fire, ContainerRules.FuelSlot, ItemIds.Firewood, FireRules.FirepitWood);
        g.Put(open, 0, ItemIds.Firewood, FireRules.PileMax);
        g.Put(covered, 0, ItemIds.Firewood, FireRules.PileMax);
        g.Evening(true);
        g.Server.SetCatchUpBudgetForTest(double.PositiveInfinity);
        g.Server.HoldForTest(() =>
        {
            g.Server.IgniteForTest(open.Offset(0, 1, 0));
            g.Server.IgniteForTest(covered.Offset(0, 1, 0));
            int ticks = (int)(FireRules.CoverSeconds * GameServer.TicksPerSecond);
            for (int i = 0; i < ticks - 20; i++) g.Server.StepForTest();
            Assert.True(g.Count(open, ItemIds.Firewood) == FireRules.PileMax, "nach 59 Sekunden liegt der offene Stapel noch da");
            Assert.True(g.Progress(covered) > 0.2 || g.Slots(covered).Length == 0, $"der abgedeckte glimmt schon oder ist fertig ({g.Progress(covered):0.00})");
            for (int i = 0; i < 40; i++) g.Server.StepForTest();
            Assert.True(g.Slots(open).Length == 0, "nach 61 Sekunden ist er verbrannt");
        });
    }

    [Test]
    public static void FurnacesWorkAndBurnFuel()
    {
        ushort iron = Metals.Ingot(Metal.Iron);
        var box = (Game g) => g.P(9, 0, 0);
        var fire = (Game g) => g.P(0, 0, 0);
        var forge = (Game g) => g.P(4, 0, 0);
        var range = (Game g) => g.P(0, 0, 4);
        var (awake, asleep) = Night(5, g =>
        {
            var c = box(g);
            var blocks = new List<(BlockPos, ushort)> { (c, BlockIds.CementationFurnace) };
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
            {
                if (x != 0 || z != 0) blocks.Add((c.Offset(x, 0, z), x == -1 && z == 0 ? BlockIds.FurnaceHatch : BlockIds.FireBrickWall));
                blocks.Add((c.Offset(x, 1, z), BlockIds.FireBrickWall));
            }
            g.Build([.. blocks]);
            g.Build((fire(g), BlockIds.Campfire), (forge(g), BlockIds.Forge), (range(g), BlockIds.ClayOven));
        }, g =>
        {
            var c = box(g);
            g.Put(c, ContainerRules.FuelSlot, ItemIds.Charcoal, 60);
            g.Put(c, ContainerRules.CementPackSlot, ItemIds.Charcoal, 10);
            for (int i = 0; i < ContainerRules.CementIronSlots; i++) g.Put(c, ContainerRules.CementIronFirst + i, iron, 1);
            g.Server.IgniteForTest(c.Offset(-1, 0, 0));
            g.Server.SetCementationForTest(c, 1200, 0.5);
            g.Put(fire(g), ContainerRules.FuelSlot, ItemIds.Charcoal, 40);
            g.Put(fire(g), ContainerRules.InputSlot, ItemIds.RawMeat, 30);
            g.Server.IgniteForTest(fire(g));
            g.Put(forge(g), ContainerRules.FuelSlot, ItemIds.Charcoal, 40);
            g.Server.IgniteForTest(forge(g));
            g.Put(range(g), ContainerRules.FuelSlot, ItemIds.Firewood, 6);
            g.Server.LightForTest(range(g));
        }, g => (
            Steel: g.Progress(box(g)) - 0.5, BoxFuel: 60 - g.Count(box(g), ItemIds.Charcoal) + 10,
            FireFuel: 40 - g.Count(fire(g), ItemIds.Charcoal), Meat: g.Count(fire(g), ItemIds.CookedMeat),
            ForgeFuel: 40 - g.Count(forge(g), ItemIds.Charcoal), Oven: g.Server.TemperatureOfForTest(range(g))));
        Same(awake.Steel, asleep.Steel, "Zementierkiste");
        Same(asleep.Steel, 5 / Smithing.CementHours, "Zementierkiste nach dem Kalender");
        Same(awake.BoxFuel, asleep.BoxFuel, "Brennstoff der Zementierkiste", slack: 1);
        Same(awake.FireFuel, asleep.FireFuel, "Brennstoff der Feuerstelle", slack: 1);
        Same(awake.Meat, asleep.Meat, "gebratenes Fleisch", slack: 1);
        Same(awake.ForgeFuel, asleep.ForgeFuel, "Brennstoff der Esse", slack: 1);
        Same(awake.Oven, asleep.Oven, "Temperatur des Backofens");
    }

    // ---------------- Maschinen ----------------

    /// <summary>
    /// So viele Stück sind im Mittel lose unterwegs. Auf dem Band rücken sie zusammen und gehen gemeinsam in die Truhe, die Zahl pendelt darum im Schlaf wie im
    /// Wachen alle knapp drei Sekunden zwischen 4 und 10; ein einzelner Blick sagt nichts, zwei ganze Umläufe schon.
    /// </summary>
    private static double OnTheWay(Game g, ushort item)
    {
        const int looks = 120;
        double sum = 0;
        for (int i = 0; i < looks; i++)
        {
            sum += g.Server.LooseItemCount(item);
            g.Server.StepForTest();
        }
        return sum / looks;
    }

    /// <summary>
    /// Truhe → Trichter → Mühle an einem Wasserrad; Truhe → Trichter → Sägewerk → Trichter → Truhe an einem zweiten; Truhe → Trichter →
    /// Rutsche → Förderband → Truhe am Windrad. Es darf nichts verschluckt werden und nichts liegen bleiben.
    /// </summary>
    [Test]
    public static void MillSawAndBeltRunThroughTheNight()
    {
        ushort log = Trees.LogOf(TreeKind.Oak), planks = Boards.OfLog(log);
        var mill = (Game g) => g.P(2, 2, -2);
        var saw = (Game g) => g.P(8, 2, -2);
        var belt = (Game g) => g.P(3, 5, 4);
        const double hours = 1.8;
        var (awake, asleep) = Night(hours, g =>
        {
            var m = mill(g);
            MechanicsTests.Stream(g.Server, m.Offset(-2, -1, 0));
            g.Build((m.Offset(-1, -1, 0), BlockIds.Axle), (m.Offset(0, -1, 0), PowerNet.Gear(1, 2)), (m, BlockIds.Millstone), (m.Offset(0, 1, 0), BlockIds.Hopper), (m.Offset(0, 2, 0), BlockIds.Chest));
            var s = saw(g);
            MechanicsTests.Stream(g.Server, s.Offset(-2, 0, 0));
            g.Build((s.Offset(-1, 0, 0), BlockIds.Axle), (s, MachineFacings.Make(BlockIds.Sawmill, 3)), (s.Offset(0, 1, 0), BlockIds.Hopper), (s.Offset(0, 2, 0), BlockIds.Chest),
                (s.Offset(0, -1, 0), BlockIds.Hopper), (s.Offset(0, -2, 0), BlockIds.Chest));
            var b = belt(g);
            g.Build((b.Offset(2, -3, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)), (b, BlockIds.Chest), (b.Offset(0, -1, 0), BlockIds.Hopper), (b.Offset(0, -2, 0), (ushort)(BlockIds.Chute + 1)),
                (b.Offset(1, -3, 0), (ushort)(BlockIds.Conveyor + 1)), (b.Offset(2, -3, 0), (ushort)(BlockIds.BeltRoller + 1)), (b.Offset(3, -3, 0), BlockIds.Chest));
            Assert.Eventually(() => g.Server.PowerAt(m).Supply > 0 && g.Server.PowerAt(s).Supply > 0 && g.Server.PowerAt(b.Offset(2, -3, 0)).Supply > 0, g.Pump, "Räder drehen");
        }, g =>
        {
            g.Put(mill(g).Offset(0, 2, 0), 0, ItemIds.Wheat, 64);
            for (int i = 0; i < 3; i++) g.Put(saw(g).Offset(0, 2, 0), i, log, 64);
            for (int i = 0; i < ContainerRules.ChestSlots; i++) g.Put(belt(g), i, ItemIds.Flint, 64);
        }, g => (Flour: g.Count(mill(g), ItemIds.Flour), Planks: g.Count(saw(g).Offset(0, -2, 0), planks),
            Flint: g.Count(belt(g).Offset(3, -3, 0), ItemIds.Flint), Left: g.Count(belt(g), ItemIds.Flint) + g.Count(belt(g).Offset(0, -1, 0), ItemIds.Flint),
            Way: g.Server.LooseItemCount(ItemIds.Flint), Traffic: OnTheWay(g, ItemIds.Flint)));
        Same(awake.Flour, asleep.Flour, "Mehl", slack: 1);
        Assert.True(asleep.Flour > hours * 120 / 4 * 0.95, $"die Mühle mahlt die ganze Zeit ({asleep.Flour})");
        Same(awake.Planks, asleep.Planks, "Bretter", slack: 6);
        Same(awake.Flint, asleep.Flint, "Feuerstein über Rutsche und Band", slack: 3);
        Assert.Equal(ContainerRules.ChestSlots * 64, asleep.Flint + asleep.Left + asleep.Way, "nichts geht verloren");
        Assert.True(System.Math.Abs(asleep.Traffic - awake.Traffic) <= 1, $"nichts staut sich (im Mittel {asleep.Traffic:0.0} lose, im Wachen {awake.Traffic:0.0})");
    }

    [Test]
    public static void SteamAndBatteriesRunThroughTheNight()
    {
        // Akku mit vier Kühlschränken; leerer Akku am Dampfgenerator; Dampfmaschine mit Steinkohle; Elektroofen am vollen Akku
        var full = (Game g) => g.P(2, 0, -2);
        var empty = (Game g) => g.P(8, 0, -2);
        var engine = (Game g) => g.P(6, 0, -2);
        var melting = (Game g) => g.P(4, 0, 3);
        var (awake, asleep) = Night(4, g =>
        {
            var f = full(g);
            g.Build((f, BlockIds.Battery), (f.Offset(1, 0, 0), BlockIds.Fridge), (f.Offset(-1, 0, 0), BlockIds.Fridge), (f.Offset(0, 0, 1), BlockIds.Fridge), (f.Offset(0, 0, -1), BlockIds.Fridge));
            var e = engine(g);
            g.Build((e, Facings.Make(BlockIds.SteamEngine, 1)), (e.Offset(0, -1, 0), BlockIds.Water), (e.Offset(1, 0, 0), Facings.Make(BlockIds.SteamGenerator, 3)), (empty(g), BlockIds.Battery));
            g.Build((melting(g), BlockIds.Battery), (melting(g).Offset(1, 0, 0), BlockIds.ElectricFurnace));
        }, g =>
        {
            g.Server.SetBatteryForTest(full(g), 1);
            g.Server.SetBatteryForTest(empty(g), 0);
            g.Server.SetBatteryForTest(melting(g), 1);
            g.Put(engine(g), ContainerRules.FuelSlot, ItemIds.Coal, 40);
            g.Server.IgniteForTest(engine(g));
            g.Put(melting(g).Offset(1, 0, 0), ContainerRules.MachineInSlot, ItemIds.PigIron, 60);
        }, g => (Given: 1 - g.Server.BatteryAt(full(g)), Loaded: g.Server.BatteryAt(empty(g)), Coal: 40 - g.Count(engine(g), ItemIds.Coal),
            Iron: g.Count(melting(g).Offset(1, 0, 0), Metals.Ingot(Metal.Iron))));
        Same(awake.Given, asleep.Given, "Akku gibt an Kühlschränke ab");
        Same(awake.Loaded, asleep.Loaded, "Akku lädt am Dampfgenerator");
        Same(awake.Coal, asleep.Coal, "Kohle der Dampfmaschine", slack: 1);
        Same(awake.Iron, asleep.Iron, "Eisen aus dem Elektroofen", slack: 1);
    }

    [Test]
    public static void HensHatchThroughTheNight()
    {
        var (awake, asleep) = Night(3, g =>
        {
            var nest = g.P(4, 0, 0);
            g.Build((nest, BlockIds.Henbox), (nest.Offset(1, 0, 0), BlockIds.Stone), (nest.Offset(-1, 0, 0), BlockIds.Stone), (nest.Offset(0, 0, -1), BlockIds.Stone), (nest.Offset(0, 0, 1), BlockIds.Stone));
            for (int i = 0; i < g.Slots(nest).Length; i++) g.Put(nest, i, ItemIds.FertileEgg, 1);
            int hen = g.Server.SpawnChickenForTest(nest.Center, Chickens.Hen);
            g.Server.SetChickenForTest(hen, portions: 2, layInHours: 1000);
            Assert.Eventually(() => g.Server.NestProgress(nest) > 0, g.Pump, "die Henne brütet", 30000);
        }, g => g.Server.SetNestProgressForTest(g.P(4, 0, 0), 1), g => g.Server.NestProgress(g.P(4, 0, 0)) - 1);
        Same(awake, asleep, "Brüten", 0.03);
        Same(asleep, 3 / 24.0, "Brüten nach dem Kalender", 0.03);
    }

    /// <summary>Ein Boot unter Dampf verheizt auch nachts seinen Vorrat.</summary>
    [Test]
    public static void BoatBoilersBurnThroughTheNight()
    {
        int steamer = 0;
        var (awake, asleep) = Night(1, _ => { }, g =>
        {
            steamer = g.Server.SpawnBoatForTest(BoatKind.Steamer, g.P(8, 0, 2).Center, 0);
            g.Server.SetBoatFuelForTest(steamer, 1, steam: 1);
        }, g => BoatEngine.Room(Boats.Get(BoatKind.Steamer)) - g.Server.BoatEngineForTest(steamer)!.Fuel);
        Same(awake, asleep, "Brennstoff im Kessel des Dampfboots");
    }

    // ---------------- Schwacher Rechner ----------------

    /// <summary>
    /// Schafft der Server nicht alle Schritte, geht die Nacht langsamer voran, aber Kalender, Öfen, Brennstoff und Brüten bleiben gleichauf:
    /// Hier darf er je Takt nur einen Schritt nachrechnen, dann wieder alle.
    /// </summary>
    [Test]
    public static void SlowComputerMakesTheNightLongerNotEmptier()
    {
        using var g = new Game();
        BlockPos kiln = g.P(0, -1, 0), fire = g.P(4, 0, 0);
        g.Build((kiln, BlockIds.PitKiln), (fire, BlockIds.Campfire));
        g.Put(kiln, 0, ItemIds.RawBowl, 1);
        g.Put(kiln, ContainerRules.KilnFuelSlot, ItemIds.Firewood, FireRules.KilnFuel);
        g.Put(fire, ContainerRules.FuelSlot, ItemIds.Charcoal, 40);
        g.Evening(true);
        (double Kiln, double Coal) Hour(out int ticks)
        {
            double kilnBefore = g.Progress(kiln), coalBefore = g.Count(fire, ItemIds.Charcoal);
            ticks = g.Pass(1, true).Count;
            return (g.Progress(kiln) - kilnBefore, coalBefore - g.Count(fire, ItemIds.Charcoal));
        }
        double hour = 1 / FireRules.KilnHours(ItemIds.Firewood);
        g.Server.HoldForTest(() =>
        {
            g.Server.SetCatchUpBudgetForTest(0);
            g.Server.IgniteForTest(kiln);
            g.Server.IgniteForTest(fire);
            var slow = Hour(out int slowTicks);
            Assert.True(System.Math.Abs(slowTicks - 1200) < 5, $"zwei Arbeitstakte je Takt: die Stunde dauert eine halbe Minute und mehr ({slowTicks} Takte)");
            Same(hour, slow.Kiln, "Brenngrube auf dem schwachen Rechner");
            g.Server.SetCatchUpBudgetForTest(double.PositiveInfinity);
            var fast = Hour(out int fastTicks);
            Assert.True(System.Math.Abs(fastTicks - 100) < 5, $"danach wieder das volle Tempo, ohne etwas nachzuholen ({fastTicks} Takte)");
            Same(hour, fast.Kiln, "Brenngrube danach");
            Same(slow.Coal, fast.Coal, "Brennstoff der Feuerstelle", slack: 1);
            g.Server.SetCatchUpBudgetForTest(0);
        });
        g.Wait(() => g.Anna.TimeRate == 2, "das Spiel erfährt das wirkliche Tempo");
    }

    // ---------------- Was nicht mitläuft ----------------

    [Test]
    public static void OneAwakeMeansNoTimelapse()
    {
        using var g = new Game(second: true);
        var kiln = g.P(0, -1, 0);
        g.Build((kiln, BlockIds.PitKiln));
        g.Put(kiln, 0, ItemIds.RawBowl, 1);
        g.Put(kiln, ContainerRules.KilnFuelSlot, ItemIds.Firewood, FireRules.KilnFuel);
        g.Server.SetTimeOfDayForTest(22);
        g.Wait(() => g.Anna.Calendar.HourOfDay is > 21.9 and < 22.5, "es ist Abend");
        g.Anna.UseBlock(g.P(-4, 0, -3));
        g.Wait(() => g.Server.IsSleepingForTest("Anna"), "Anna schläft");
        double Tick()
        {
            double from = g.Progress(kiln);
            g.Server.StepForTest();
            return g.Progress(kiln) - from;
        }
        g.Server.SetCatchUpBudgetForTest(double.PositiveInfinity);
        double one = 0;
        g.Server.HoldForTest(() =>
        {
            g.Server.IgniteForTest(kiln);
            Assert.True(g.Server.TimeRate == 1, "Bert ist wach: kein Zeitraffer");
            g.Server.StepForTest();
            one = Tick();
            Same(1.0 / GameServer.TicksPerSecond / (FireRules.KilnHours(ItemIds.Firewood) * 120), one, "ein Takt der Brenngrube");
        });
        g.Bert!.UseBlock(g.P(-4, 0, -1));
        g.Wait(() => g.Server.IsSleepingForTest("Bert") && g.Server.TimeRate == Sleeping.TimeScale, "jetzt schlafen beide");
        g.Server.HoldForTest(() => Same(one * Sleeping.TimeScale, Tick(), "im Zeitraffer 24-mal so viel je Takt"));
        g.Bert.WakeUp();
        g.Wait(() => !g.Server.IsSleepingForTest("Bert") && g.Server.TimeRate == 1, "Bert steht auf");
        g.Server.HoldForTest(() => Same(one, Tick(), "wieder ein Takt je Takt"));
    }

    /// <summary>Lose Gegenstände verschwinden nach echter Zeit: Die Nacht räumt den Hof nicht leer.</summary>
    [Test]
    public static void LooseItemsDoNotVanishFaster()
    {
        using var g = new Game();
        g.Server.DropItemForTest(g.P(8, 0, 4).Center, new ItemStack(ItemIds.Flint, 7)); // weit weg von Anna
        g.Evening(true);
        g.Server.HoldForTest(() =>
        {
            g.Pass(6, true); // 30 echte Sekunden, 12 Minuten Spielzeit
            Assert.Equal(7, g.Server.LooseItemCount(ItemIds.Flint), "der Feuerstein liegt noch da");
        });
    }

    /// <summary>Regen löscht offenes Feuer je Spielsekunde mit derselben Wahrscheinlichkeit wie im Wachen.</summary>
    [Test]
    public static void RainPutsFiresOutAsFastAsAwake()
    {
        const double hours = 0.5;
        var (awake, asleep) = Night(hours, g =>
        {
            g.Build([.. Fires(g).Select(p => (p, BlockIds.Campfire))]);
            foreach (var p in Fires(g)) g.Put(p, ContainerRules.FuelSlot, ItemIds.Charcoal, 30);
            g.Server.WeatherForce = WeatherForce.Rain;
        }, g => { foreach (var p in Fires(g)) g.Server.IgniteForTest(p); }, g => Fires(g).Count(p => g.Server.CampfireLitForTest(p)));
        // Eine Minute: danach brennt noch rund die Hälfte (gewürfelt); ohne Zeitraffer wäre im Schlaf fast nichts gelöscht
        const int all = 12 * 9;
        Assert.True(awake < all * 0.75 && asleep < all * 0.75, $"im Wachen löscht der Regen spürbar ({awake} von {all} brennen noch, im Schlaf {asleep})");
        Assert.True(System.Math.Abs(awake - asleep) < all * 0.25, $"im Schlaf ebenso ({asleep} statt {awake} von {all} brennen noch)");

        static IEnumerable<BlockPos> Fires(Game g)
        {
            for (int z = -2; z <= 6; z++)
            for (int x = 2; x <= 13; x++) yield return g.P(x, 0, z);
        }
    }

    // ---------------- Last und Netzverkehr ----------------

    /// <summary>
    /// Rund 300 laufende Teile (Öfen, Mühlen, Trichter, Bänder, Strom): Auch im Zeitraffer bleibt der Takt unter 50 ms, und zum Schläfer
    /// geht nicht das 24-Fache über die Leitung. Die Zahlen kommen in die Datei aus SELFCRAFT_MESSUNG.
    /// </summary>
    [Test]
    public static void ThreeHundredPartsStayWithinTheTick()
    {
        using var g = new Game();
        int parts = Works(g);
        Assert.True(parts >= 300, $"genug laufende Teile ({parts})");
        (double Mean, double Most, double Max, double Messages, double Bytes) Measure(double hours, bool asleep)
        {
            g.Pass(0.1, asleep);
            var before = g.Server.SentForTest("Anna");
            var took = g.Pass(hours, asleep);
            var after = g.Server.SentForTest("Anna");
            double seconds = took.Count / (double)GameServer.TicksPerSecond;
            took.Sort();
            var m = (took.Average(), took[(int)(took.Count * 0.95)], took[^1], (after.Messages - before.Messages) / seconds, (after.Bytes - before.Bytes) / seconds);
            string line = $"{parts} Teile, {(asleep ? "schlafend" : "wach")}: {took.Count} Takte, Mittel {m.Item1:0.00} ms, 95 % unter {m.Item2:0.0} ms, 99 % unter {took[(int)(took.Count * 0.99)]:0.0} ms, längster {m.Item3:0.0} ms, "
                          + $"{m.Item4:0} Nachrichten/s, {m.Item5 / 1024:0.0} KiB/s";
            Console.WriteLine("  " + line);
            if (Environment.GetEnvironmentVariable("SELFCRAFT_MESSUNG") is { Length: > 0 } file) File.AppendAllText(file, line + Environment.NewLine);
            return m;
        }
        (double Mean, double Most, double Max, double Messages, double Bytes) awake = default, asleep = default;
        g.Evening(false);
        g.Server.HoldForTest(() => awake = Measure(0.4, false));
        g.Evening(true);
        g.Server.HoldForTest(() => asleep = Measure(2, true)); // zwei Stunden: so lange haben alle Mühlen Platz für Mehl
        // Allein gemessen bleibt auch der längste Takt darunter; neben anderen Testläufen stört der Rechner einzelne Takte
        Assert.True(asleep.Most < 50, $"95 von 100 Takten unter 50 ms ({asleep.Most:0.0} ms)");
        Assert.True(asleep.Mean < 25, $"im Mittel weit darunter ({asleep.Mean:0.0} ms)");
        Assert.True(asleep.Messages < awake.Messages * 4 + 40, $"nicht 24-mal so viele Nachrichten ({asleep.Messages:0} statt {awake.Messages:0} je Sekunde)");
    }

    /// <summary>
    /// Die Anlage für die Messung: 36 Feuerstellen, 27 Brenngruben, 16 Straßen aus Dampfmaschine, vier Mühlen mit Trichtern und einem Band
    /// mit Fracht, zwölf Akkus mit Kühlschränken und Elektroofen. Gibt die Zahl der laufenden Teile zurück; Truhen und Achsen zählen nicht.
    /// </summary>
    private static int Works(Game g)
    {
        int parts = 0;
        var blocks = new List<(BlockPos Pos, ushort Id)>();
        var fires = new List<BlockPos>();
        var kilns = new List<BlockPos>();
        var fill = new List<(BlockPos Pos, int Slot, ushort Item, int Count)>();
        var lit = new List<BlockPos>();
        void Part(BlockPos p, ushort id) { blocks.Add((p, id)); parts++; }

        for (int z = 1; z <= 7; z += 2)
        for (int x = -4; x <= 13; x += 2) { Part(g.P(x, 0, z), BlockIds.Campfire); fires.Add(g.P(x, 0, z)); }
        for (int z = 2; z <= 6; z += 2)
        for (int x = -4; x <= 13; x += 2) { Part(g.P(x, -1, z), BlockIds.PitKiln); kilns.Add(g.P(x, -1, z)); }
        // Straßen über dem Hof, eine je Lage und Reihe
        for (int row = 0; row < 16; row++)
        {
            var o = g.P(-4, 10 + row / 4 * 5, -5 + row % 4 * 4);
            var engine = o;
            Part(engine, Facings.Make(BlockIds.SteamEngine, 1));
            blocks.Add((engine.Offset(0, 0, -1), BlockIds.Stone));
            blocks.Add((engine.Offset(0, 1, 0), BlockIds.Water));
            foreach (var side in new[] { (1, 1, 0), (-1, 1, 0), (0, 1, 1), (0, 1, -1) }) blocks.Add((engine.Offset(side.Item1, side.Item2, side.Item3), BlockIds.Stone));
            lit.Add(engine);
            fill.Add((engine, ContainerRules.FuelSlot, ItemIds.Coal, 60));
            for (int i = 0; i < 5; i++)
            {
                // Verteiler mit Achse dazwischen, darauf je eine Mühle, darüber Trichter und Truhe
                int x = 1 + i * 2;
                blocks.Add((o.Offset(x, 0, 0), BlockIds.Distributor));
                if (i < 4) blocks.Add((o.Offset(x + 1, 0, 0), BlockIds.Axle));
                if (i == 0) continue; // über der ersten Stelle steht die Mauer um das Wasser
                Part(o.Offset(x, 1, 0), BlockIds.Millstone);
                Part(o.Offset(x, 2, 0), BlockIds.Hopper);
                blocks.Add((o.Offset(x, 3, 0), BlockIds.Chest));
                for (int s = 0; s < 4; s++) fill.Add((o.Offset(x, 3, 0), s, ItemIds.Wheat, 64));
            }
            // Am Ende der Welle ein Band nach Süden: Truhe, Trichter, Rutsche, Band, Rolle, Truhe
            var roller = o.Offset(11, 0, 0);
            blocks.Add((o.Offset(10, 0, 0), BlockIds.Axle));
            Part(roller, (ushort)(BlockIds.BeltRoller + 2));
            Part(roller.Offset(0, 0, -1), (ushort)(BlockIds.Conveyor + 2));
            Part(roller.Offset(0, 1, -2), (ushort)(BlockIds.Chute + 2));
            Part(roller.Offset(0, 2, -2), BlockIds.Hopper);
            blocks.Add((roller.Offset(0, 3, -2), BlockIds.Chest));
            for (int s = 0; s < 15; s++) fill.Add((roller.Offset(0, 3, -2), s, ItemIds.Flint, 64));
            blocks.Add((roller.Offset(0, 0, 1), BlockIds.Chest));
        }
        // Strom: Akku, Kühlschränke, Elektroofen
        for (int i = 0; i < 12; i++)
        {
            var b = g.P(-3 + i % 6 * 3, 4 + i / 6 * 3, -3);
            Part(b, BlockIds.Battery);
            Part(b.Offset(1, 0, 0), BlockIds.Fridge);
            Part(b.Offset(0, 1, 0), BlockIds.Fridge);
            Part(b.Offset(0, 0, 1), BlockIds.ElectricFurnace);
            fill.Add((b.Offset(0, 0, 1), ContainerRules.MachineInSlot, ItemIds.PigIron, 60));
        }
        g.Build([.. blocks]);
        g.Server.HoldForTest(() =>
        {
            foreach (var p in fires)
            {
                g.Put(p, ContainerRules.FuelSlot, ItemIds.Coal, 60);
                g.Put(p, ContainerRules.InputSlot, ItemIds.RawMeat, 60);
                g.Server.IgniteForTest(p);
            }
            foreach (var p in kilns)
            {
                g.Put(p, 0, ItemIds.RawBowl, 1);
                g.Put(p, ContainerRules.KilnFuelSlot, ItemIds.Firewood, FireRules.KilnFuel);
                g.Server.IgniteForTest(p);
            }
            foreach (var (p, slot, item, count) in fill) g.Put(p, slot, item, count);
            foreach (var p in lit) g.Server.IgniteForTest(p);
            for (int i = 0; i < 12; i++) g.Server.SetBatteryForTest(g.P(-3 + i % 6 * 3, 4 + i / 6 * 3, -3), 1);
        });
        g.Server.HoldForTest(() => { for (int i = 0; i < 60; i++) g.Server.StepForTest(); });
        return parts;
    }
}
