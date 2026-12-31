using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Moderne, Gruppe „Chips und Sonne“: Silizium und Platinen, Lötplatz, Lötautomat, Solarzelle.</summary>
public static class ChipsTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    /// <summary>Ein Server mit Anna darin, die Bausteine stehen in der Luft über ihrem Startplatz.</summary>
    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos At;
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null)
        {
            _keep = dir is not null;
            _dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 30,
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            At = MechanicsTests.Area(Anna, Pump);
        }

        /// <summary>Hört jede Nachricht einzeln mit, auch wenn mehrere auf einmal ankommen (für Zustände, die nur kurz dauern).</summary>
        public Action? Heard;

        public void Pump() => Anna.Poll(_ => Heard?.Invoke());

        /// <summary>
        /// Wartet höchstens so viele Sekunden, gezählt in Takten des Servers: Ist der Rechner ausgelastet, dauert es länger, aber es geschieht
        /// gleich viel. Nur ein Server, der gar nicht mehr läuft, fällt nach der Uhr auf.
        /// </summary>
        public void Wait(Func<bool> condition, string what, int seconds = 30)
        {
            long until = Server.TickForTest + seconds * GameServer.TicksPerSecond;
            bool ok = false;
            Assert.Eventually(() => (ok = condition()) || Server.TickForTest >= until, Pump, $"{what}: der Server steht", 600_000);
            Assert.True(ok, $"{what} (nach {seconds} s im Spiel nicht erfüllt)");
        }

        /// <summary>So viele Takte des Servers abwarten.</summary>
        public void Ticks(int n)
        {
            long until = Server.TickForTest + n;
            Assert.Eventually(() => Server.TickForTest >= until, Pump, $"{n} Takte: der Server steht", 600_000);
        }

        public BlockPos Place(int dx, int dy, int dz, ushort id)
        {
            var pos = At.Offset(dx, dy, dz);
            Server.SetBlocks((pos, id));
            Wait(() => Anna.World.GetBlock(pos) != BlockIds.Air, "aufgestellt");
            return pos;
        }

        public BlockPos Battery(int dx, int dy, int dz, double share = 1)
        {
            var pos = Place(dx, dy, dz, BlockIds.Battery);
            Server.SetBatteryForTest(pos, share);
            return pos;
        }

        /// <summary>Anna hierhin stellen, auf Glas.</summary>
        public void Stand(BlockPos feet)
        {
            Server.SetBlocks((feet.Offset(0, -1, 0), BlockIds.Planks));
            var to = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
            Anna.SendChat(FormattableString.Invariant($"/tp {to.X} {to.Y} {to.Z}"));
            Wait(() => Server.PositionForTest("Anna") is { } p && (p - to).Length < 0.01, "steht dort");
        }

        public ushort Block(BlockPos pos) => Anna.World.GetBlock(pos);
        public ItemStack[] Slots(BlockPos pos) => Server.ContainerSlotsForTest(pos);
        public void Put(BlockPos pos, int slot, ItemStack stack) => Server.PutInContainerForTest(pos, slot, stack);
        public int In(BlockPos pos, ushort id) => Slots(pos).Where(x => !x.IsEmpty && x.Id == id).Sum(x => x.Count);
        public string Info(BlockPos pos) => Server.FurnaceInfoForTest(pos) ?? "";
        public int Has(ushort id) => Enumerable.Range(0, Anna.Inventory.Size).Select(i => Anna.Inventory[i]).Where(x => !x.IsEmpty && x.Id == id).Sum(x => x.Count);

        public void Hold(ItemStack stack)
        {
            Server.SetSlotForTest("Anna", 0, stack);
            Anna.SelectSlot(0);
            Wait(() => Assert.Placed(Anna.Inventory[0], stack), "in der Hand");
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    // ---------------- Werkstoffe ----------------

    [Test]
    public static void MaterialChainHasEveryStep()
    {
        var silicon = Mechanics.RecipeFor(ContainerKind.ElectricFurnace, ItemIds.Quartz);
        Assert.True(silicon is { Output: ItemIds.Silicon, InputCount: 1, Extra: ItemIds.Coke, ExtraCount: 1 }, "Quarz und Koks geben Silizium");
        Assert.True(Mechanics.RecipeFor(ContainerKind.Sawmill, ItemIds.Silicon) is { Output: ItemIds.SiliconWafer, OutputCount: > 1 }, "aus einem Stück werden mehrere Scheiben");
        Assert.True(Mechanics.RecipeFor(ContainerKind.WireDrawer, ItemIds.GoldIngot) is { Output: ItemIds.GoldWire, OutputCount: ChipsItems.WirePerGold }, "Golddraht aus Goldbarren");
        foreach (ushort id in (ushort[])[ItemIds.Chip, ItemIds.CircuitBoard])
            Assert.True(Recipes.All.Any(r => r.Output.Id == id), $"{ItemRegistry.Get(id).Name}: Rezept im Raster");
    }

    [Test]
    public static void SecondIngredientHasItsOwnSlot()
    {
        const ContainerKind kind = ContainerKind.ElectricFurnace;
        const int input = ContainerRules.MachineInSlot, output = ContainerRules.MachineOutSlot, extra = ContainerRules.MachineExtraSlot;
        Assert.True(ContainerRules.Accepts(kind, input, ItemIds.Quartz) && !ContainerRules.Accepts(kind, extra, ItemIds.Quartz), "Quarz in den Eingang");
        Assert.True(ContainerRules.Accepts(kind, extra, ItemIds.Coke) && !ContainerRules.Accepts(kind, input, ItemIds.Coke) && !ContainerRules.Accepts(kind, output, ItemIds.Coke), "Koks in die Zugabe");
        Assert.True(!ContainerRules.Accepts(kind, extra, ItemIds.Coal) && ContainerRules.OutputSlots(kind).SequenceEqual([output]), "sonst nichts, und heraus kommt nur das Fertige");
        Assert.Equal(2, ContainerRules.SlotCount(ContainerKind.Sawmill), "die anderen Maschinen bleiben, wie sie sind");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.Silicon).Any(p => p.Input == ItemIds.Quartz && p.Extra == ItemIds.Coke && p.ExtraCount == 1), "Nachschlagen: beide Zutaten");
        Assert.True(ItemCatalog.ProcessesUsing(ItemIds.Coke).Any(p => p.Output == ItemIds.Silicon), "Nachschlagen: wofür man Koks braucht");
    }

    [Test]
    public static void FurnaceMeltsQuartzWithCoke()
    {
        using var g = new Game();
        var at = g.Place(0, 0, 0, BlockIds.ElectricFurnace);
        g.Battery(1, 0, 0);
        g.Put(at, ContainerRules.MachineInSlot, S(ItemIds.Quartz, 2));
        g.Ticks(30);
        g.Wait(() => g.Info(at).StartsWith("Wartet: 0 von 1 Koks"), "ohne Koks wartet er");
        Assert.Equal(2, g.In(at, ItemIds.Quartz), "ohne Koks bleibt der Quarz liegen");
        // Der Trichter darüber legt beide Zutaten in ihr Feld
        var hopper = g.Place(0, 1, 0, BlockIds.Hopper);
        g.Put(hopper, 0, S(ItemIds.Coke, 1));
        g.Wait(() => g.Slots(at)[ContainerRules.MachineExtraSlot] is { Id: ItemIds.Coke } || g.In(at, ItemIds.Silicon) > 0, "Koks kommt in die Zugabe");
        g.Wait(() => g.In(at, ItemIds.Silicon) == 1, "Silizium fertig", 90);
        Assert.True(g.In(at, ItemIds.Quartz) == 1 && g.In(at, ItemIds.Coke) == 0, "ein Quarz und ein Koks verbraucht");
        // ein gewöhnliches Rezept braucht das Feld nicht
        g.Put(at, ContainerRules.MachineInSlot, S(ItemIds.PigIron, 1));
        g.Put(at, ContainerRules.MachineOutSlot, ItemStack.Empty);
        g.Wait(() => g.In(at, Metals.Ingot(Metal.Iron)) == 1, "Eisen ohne Zugabe", 90);
    }

    // ---------------- Löten ----------------

    private static int PadSpot(int pad) => Soldering.Spot(Soldering.Pads[pad].U + Soldering.PadSize / 2, Soldering.Pads[pad].V + Soldering.PadSize / 2);

    [Test]
    public static void SolderingRules()
    {
        Assert.True(Soldering.PointsPerIngot >= 2 * Soldering.PointsPerBoard, "ein Zinnbarren reicht für mehrere Platinen");
        for (int a = 0; a < Soldering.Pads.Length; a++)
        {
            var (u, v) = Soldering.Pads[a];
            Assert.True(u >= 0 && v >= 0 && u + Soldering.PadSize <= Soldering.Width && v + Soldering.PadSize <= Soldering.Depth, "auf der Platine");
            Assert.True(!Soldering.OnChip(u, v) && !Soldering.OnChip(u + Soldering.PadSize - 1, v + Soldering.PadSize - 1), "nicht unter dem Chip");
            Assert.Equal(a, Soldering.PadAt(u + 2, v + 2), "jede Stelle ist einzeln zu treffen");
        }
        var job = new SolderJob();
        Assert.Equal(SolderTouch.Joint, job.Touch(PadSpot(0)), "auf die Stelle: ein Punkt");
        Assert.Equal(SolderTouch.None, job.Touch(PadSpot(0)), "noch einmal: nichts");
        Assert.Equal(SolderTouch.None, job.Touch(Soldering.Spot(10, 16)), "auf dem Chip haftet nichts");
        int beside = Soldering.Spot(23, 32);
        Assert.Equal(SolderTouch.Blob, job.Touch(beside), "daneben: ein Klecks");
        Assert.True(job.Done == 1 && job.Blobs.Count == 1 && !job.Ready, "gezählt");
        var back = SolderJob.Unpack(job.Pack());
        Assert.True(back.Joints == job.Joints && back.Blobs.SequenceEqual(job.Blobs), "gespeichert und geladen gleich");
        Assert.Equal(SolderTouch.Cleared, job.Touch(beside + 1), "der Klecks geht wieder ab");
        Assert.Equal(SolderTouch.Blob, job.Burn(PadSpot(0)), "zu lange gedrückt: der Punkt läuft auseinander");
        Assert.True(job.Done == 0 && job.Blobs.Count == 1, "die Stelle ist wieder offen, darauf ein Klecks");
        job.Touch(PadSpot(0));
        for (int i = 0; i < Soldering.Pads.Length; i++) Assert.Equal(SolderTouch.Joint, job.Touch(PadSpot(i)), $"Stelle {i}");
        Assert.True(job.Ready && job.Joints == Soldering.AllPads, "fertig");
    }

    /// <summary>Der Blick trifft genau den Punkt, der dort gezeichnet ist, in jeder Richtung des Tisches.</summary>
    [Test]
    public static void TheEyeFindsEveryPad()
    {
        var table = new BlockPos(-7, 64, 12);
        for (int facing = 0; facing < 4; facing++)
            for (int pad = 0; pad < Soldering.Pads.Length; pad++)
            {
                var (lx, lz) = Soldering.PadCenter(pad);
                var (x, z) = Anvils.Turn(facing, lx, lz);
                var (ex, ez) = Anvils.Turn(facing, 8, 30); // das Auge steht vor dem Tisch
                var eye = new Vec3d(table.X + ex / 16.0, table.Y + 1.6, table.Z + ez / 16.0);
                var target = new Vec3d(table.X + x / 16.0, table.Y + (Soldering.TableTop + Soldering.BoardThick) / 16.0, table.Z + z / 16.0);
                int spot = Soldering.Pick(table, facing, eye, target - eye);
                Assert.True(spot >= 0 && Soldering.PadAt(Soldering.At(spot).U, Soldering.At(spot).V) == pad, $"Richtung {facing}, Stelle {pad}");
            }
        Assert.Equal(-1, Soldering.Pick(table, 0, new Vec3d(-6.5, 66, 13.9), new Vec3d(0, -1, 0)), "daneben ist nichts");
    }

    [Test]
    public static void SolderingByHand()
    {
        using var g = new Game();
        var at = g.Place(0, 0, 0, BlockIds.SolderTable);
        g.Stand(g.At.Offset(0, 0, 2));
        ushort tin = Metals.Ingot(Metal.Tin);
        SolderView? Seen() => g.Anna.Solders.GetValueOrDefault(at);
        void Press(int spot)
        {
            g.Anna.Solder(at, spot, true);
            g.Anna.Solder(at, spot, false);
        }
        g.Hold(S(ItemIds.Chip, 3));
        g.Anna.UseBlock(at);
        g.Ticks(5);
        Assert.Equal(0, g.In(at, ItemIds.Chip), "ohne Platine liegen keine Chips auf");
        g.Hold(S(ItemIds.CircuitBoard, 2));
        g.Anna.UseBlock(at);
        g.Anna.UseBlock(at);
        g.Wait(() => Seen() is { Board: ItemIds.CircuitBoard, Chips: 0 }, "die Platine liegt auf dem Tisch");
        g.Hold(S(ItemIds.Chip, 3));
        for (int i = 0; i < 3; i++) g.Anna.UseBlock(at);
        g.Wait(() => Seen() is { Open: true }, "beide Chips liegen darauf");
        g.Hold(S(tin, 1));
        g.Anna.UseBlock(at);
        g.Wait(() => Seen() is { Points: Soldering.PointsPerIngot }, "Zinn auf der Rolle");
        Assert.True(g.In(at, ItemIds.CircuitBoard) == 1 && g.In(at, ItemIds.Chip) == Soldering.ChipsPerBoard, "nur so viel, wie auf eine Platine gehört");

        Press(PadSpot(0));
        g.Ticks(10);
        Assert.Equal(0, Seen()!.Job.Done, "ohne Strom ist der Kolben kalt");
        g.Battery(1, 0, 0);
        g.Wait(() => Modern.IsOn(g.Block(at)), "der Lötplatz hat Strom");
        Assert.Equal(Chips.SolderTableWatts, g.Server.GridAt(at)?.Want, "so viel braucht er");
        bool ironOut = false;
        g.Heard = () => ironOut |= Chips.IronOut(g.Block(at));
        Press(PadSpot(0));
        g.Wait(() => Seen()!.Job.Done == 1, "ein Punkt");
        g.Wait(() => ironOut, "der Kolben ist aus dem Ständer");
        Assert.Equal(Soldering.PointsPerIngot - 1, Seen()!.Points, "ein wenig Zinn verbraucht");

        // zu lange auf derselben Stelle: der Punkt läuft auseinander
        int most = 0;
        g.Heard = () => most = System.Math.Max(most, Seen()!.Job.Done);
        g.Anna.Solder(at, PadSpot(1), true);
        g.Wait(() => Seen()!.Job is { Done: 1, Blobs.Count: 1 }, "zu lange gedrückt: ein Klecks");
        Assert.Equal(2, most, "erst war es ein zweiter Punkt");
        g.Heard = null;
        g.Anna.Solder(at, PadSpot(1), false);
        Press(PadSpot(1));
        g.Wait(() => Seen()!.Job.Blobs.Count == 0, "der Klecks ist ab");
        for (int i = 1; i < Soldering.Pads.Length; i++) Press(PadSpot(i));
        g.Wait(() => Seen() is { Board: ItemIds.ControlBoard }, "die Steuerplatine ist fertig");
        Assert.True(g.In(at, ItemIds.Chip) == 0 && Seen()!.Points == Soldering.PointsPerIngot - Soldering.PointsPerBoard - 1, "Chips verlötet, das übrige Zinn bleibt");

        g.Hold(S(ItemIds.CircuitBoard, 1));
        g.Anna.UseBlock(at);
        g.Wait(() => g.Has(ItemIds.ControlBoard) == 1 && Seen() is { Board: ItemIds.CircuitBoard }, "abgenommen, gleich liegt die nächste da");
        g.Hold(ItemStack.Empty);
        g.Anna.UseBlock(at);
        g.Wait(() => g.Has(ItemIds.CircuitBoard) == 1 && Seen() is { Board: 0 }, "eine unberührte Platine kommt zurück");
        g.Wait(() => !Chips.IronOut(g.Block(at)), "der Kolben steckt wieder im Ständer");
    }

    /// <summary>Eine halb gelötete Platine übersteht das Speichern, wer später kommt, sieht sie auch.</summary>
    [Test]
    public static void TheHalfSolderedBoardIsSaved()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            using (var g = new Game(dir))
            {
                at = g.Place(0, 0, 0, BlockIds.SolderTable);
                g.Battery(1, 0, 0);
                g.Stand(g.At.Offset(0, 0, 2));
                g.Put(at, Soldering.BoardSlot, S(ItemIds.CircuitBoard));
                g.Put(at, Soldering.ChipSlot, S(ItemIds.Chip, Soldering.ChipsPerBoard));
                g.Put(at, Soldering.TinSlot, S(Metals.Ingot(Metal.Tin)));
                g.Wait(() => Modern.IsOn(g.Block(at)), "Strom");
                foreach (int spot in (int[])[PadSpot(3), PadSpot(9), Soldering.Spot(23, 32)])
                {
                    g.Anna.Solder(at, spot, true);
                    g.Anna.Solder(at, spot, false);
                }
                g.Wait(() => g.Anna.Solders.GetValueOrDefault(at) is { Job: { Done: 2, Blobs.Count: 1 } }, "zwei Punkte und ein Klecks");
            }
            using (var g = new Game(dir))
                g.Wait(() => g.Anna.Solders.GetValueOrDefault(at) is { Open: true, Job: { Done: 2, Blobs.Count: 1 } } v && v.Job.Has(3) && v.Job.Has(9)
                    && v.Points == Soldering.PointsPerIngot - 2 * Soldering.PointsPerJoint - Soldering.PointsPerBlob, "nach dem Laden wie vorher");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    // ---------------- Lötautomat ----------------

    [Test]
    public static void TheRobotSoldersByItself()
    {
        using var g = new Game();
        var at = g.Place(0, 0, 0, BlockIds.SolderRobot);
        var hopper = g.Place(0, 1, 0, BlockIds.Hopper);
        var below = g.Place(0, -1, 0, BlockIds.Hopper);
        g.Battery(1, 0, 0);
        ushort tin = Metals.Ingot(Metal.Tin);
        g.Put(hopper, 0, S(ItemIds.CircuitBoard, 2));
        g.Put(hopper, 1, S(ItemIds.Chip, 4));
        g.Put(hopper, 2, S(tin, 1));
        g.Put(hopper, 3, S(BlockIds.Dirt, 1));
        g.Wait(() => g.In(below, ItemIds.ControlBoard) == 2, "zwei Steuerplatinen, der Trichter darunter nimmt nur sie", 90);
        Assert.True(g.Slots(at).All(x => x.IsEmpty) && g.In(hopper, BlockIds.Dirt) == 1, "alles verbraucht, Fremdes bleibt draußen");
        g.Wait(() => g.Info(at).Split('\n')[0] == "Wartet: keine Platine", "wartet, der Rest Zinn bleibt darin");
        g.Put(at, Soldering.BoardSlot, S(ItemIds.CircuitBoard, 1));
        g.Put(at, Soldering.ChipSlot, S(ItemIds.Chip, 1));
        g.Ticks(20);
        g.Wait(() => g.Info(at).Split('\n')[0] == "Wartet: 1 von 2 Chips", "sagt, was fehlt");
        g.Wait(() => !Modern.IsOn(g.Block(at)) && g.Server.GridAt(at)?.Want == 0, "und braucht so lange keinen Strom");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.ControlBoard).Count() == 2, "Nachschlagen: von Hand und im Automaten");
        Assert.True(Recipes.All.First(r => r.Output.Id == BlockIds.SolderRobot).Inputs.Contains(ItemIds.ControlBoard)
                    && !Recipes.All.First(r => r.Output.Id == BlockIds.SolderTable).Inputs.Contains(ItemIds.ControlBoard), "der Automat kommt nach dem Löten von Hand");
    }

    // ---------------- Solarzelle ----------------

    [Test]
    public static void SolarPowerFollowsSunAndWeather()
    {
        static double At(double hour, double year, double cloud = 0, double rain = 0, bool snowed = false, bool sky = true)
        {
            var c = new GameCalendar(20, 9);
            c.TotalDays = System.Math.Floor(year * c.DaysPerYear) + hour / 24;
            return Chips.SolarWatts(c.SunElevation, cloud, rain, snowed, sky);
        }
        double noon = At(12, 0.53);
        Assert.True(noon is > 57 and <= Chips.SolarMaxWatts, $"Mittag im Sommer: fast alles ({noon:0})");
        Assert.True(At(12, 0.03) is var winter && winter > 0.3 * noon && winter < 0.65 * noon, $"Mittag im Winter: etwa die Hälfte ({At(12, 0.03):0})");
        Assert.True(At(9, 0.53) < noon && At(7, 0.53) < At(9, 0.53) && At(0, 0.53) == 0 && At(22, 0.53) == 0, "morgens weniger, nachts nichts");
        Assert.True(At(12, 0.53, cloud: 1) is var grey && grey < 0.4 * noon && grey > 0.2 * noon, "Wolken nehmen das meiste");
        Assert.True(At(12, 0.53, 1, 1) < grey, "Regen noch mehr");
        Assert.True(At(12, 0.53, snowed: true) == 0 && At(12, 0.53, sky: false) == 0, "unter Schnee und unter Dach nichts");
    }

    [Test]
    public static void SnowComesAndGoesByRule()
    {
        WeatherState clear = new(0, false, false, 0), rain = new(1, false, false, 1), snow = new(1, true, false, 1), flurry = new(0.3f, true, false, 1);
        double heavy = Chips.SnowChance(false, snow, -5, true);
        Assert.True(heavy > 0 && Chips.SnowChance(false, flurry, -5, true) is var light && light > 0 && light < heavy, "Schneefall deckt zu, dichter schneller");
        Assert.True(Chips.SnowChance(false, clear, -5, true) == 0 && Chips.SnowChance(false, rain, 8, true) == 0, "klar oder Regen: nichts");
        Assert.True(Chips.SnowChance(false, snow, -5, false) == 0, "unter einem Dach nichts");
        Assert.True(Chips.SnowChance(true, clear, 10, true) > 0 && Chips.SnowChance(true, clear, 10, false) > 0, "Tauwetter macht frei");
        Assert.True(Chips.SnowChance(true, clear, -5, true) == 0 && Chips.SnowChance(true, clear, Weather.MeltAbove, true) == 0, "bei Frost bleibt der Schnee, auch ohne Schneefall");
        Assert.True(Chips.SnowChance(true, snow, -5, true) == 0, "und mehr als zugeschneit wird sie nicht");
    }

    [Test]
    public static void ThePanelFeedsTheGridUnlessSnowed()
    {
        using var g = new Game();
        g.Anna.SendChat("/zeit 12");
        g.Anna.SendChat("/wetter klar");
        var at = g.Place(0, 0, 0, BlockIds.SolarPanel);
        g.Place(1, -1, 0, BlockIds.Stone);
        var lamp = g.Place(1, 0, 0, ElectricLamps.Kinds[0].First);
        g.Wait(() => g.Server.GridAt(at) is { Net.Made: > 20 } && Electrics.IsOn(g.Block(lamp)), "mittags brennt eine Lampe daran");
        Assert.True(g.Server.GridAt(at)!.Value.Net.Made <= Chips.SolarMaxWatts, "nie mehr als voll");
        var roof = g.Place(0, 3, 0, BlockIds.Stone);
        g.Wait(() => g.Server.GridAt(at)?.Net.Made == 0, "unter einem Dach nichts");
        g.Server.SetBlocks((roof, BlockIds.Air));
        g.Wait(() => g.Server.GridAt(at)?.Net.Made > 20, "wieder frei");
        // Schneefall legt sich darauf, die Hand wischt ihn ab
        g.Server.PanelRollForTest = 0;
        g.Server.AirTemperatureForTest = -5;
        g.Ticks(2 * GameServer.TicksPerSecond);
        Assert.True(!Chips.IsSnowed(g.Block(at)), "Frost allein bringt keinen Schnee");
        g.Anna.SendChat("/wetter regen");
        g.Wait(() => Chips.IsSnowed(g.Block(at)), "schneit zu", 5);
        g.Wait(() => g.Server.GridAt(at)?.Net.Made == 0, "verschneit gibt sie nichts");
        g.Anna.SendChat("/wetter klar");
        g.Stand(g.At.Offset(0, 0, 2));
        g.Hold(ItemStack.Empty);
        g.Anna.UseBlock(at);
        g.Wait(() => !Chips.IsSnowed(g.Block(at)) && g.Server.GridAt(at)?.Net.Made > 20, "abgewischt");
        // liegt noch welcher, wenn es taut, wird sie von selbst frei
        g.Server.SetBlocks((at, Chips.WithSnow(BlockIds.SolarPanel, true)));
        g.Wait(() => Chips.IsSnowed(g.Block(at)), "verschneit hingestellt");
        g.Ticks(2 * GameServer.TicksPerSecond);
        Assert.True(Chips.IsSnowed(g.Block(at)), "bei Frost bleibt er liegen");
        g.Server.AirTemperatureForTest = 10;
        g.Wait(() => !Chips.IsSnowed(g.Block(at)), "taut ab", 5);
    }

    [Test]
    public static void APanelFieldNeedsOneCable()
    {
        // Vier Platten hintereinander, nur die erste am Kabel; eine fünfte steht für sich
        var land = new Land();
        var panels = new Dictionary<BlockPos, double>();
        for (int i = 0; i < 4; i++) panels[new BlockPos(-1 - i, 100, 0)] = 50;
        panels[new BlockPos(-3, 100, 5)] = 50;
        foreach (var p in panels.Keys) land.Set[p] = BlockIds.SolarPanel;
        land.Set[new BlockPos(0, 100, 0)] = Cables.Make(Cables.Kinds[Cables.Early - 1], 3);
        BlockPos load = new(1, 100, 0);
        land.Set[load] = BlockIds.Fridge;
        var fields = PowerGrid.SolarFields(land, panels).ToList();
        Assert.True(fields.Count == 2 && fields.Any(f => f.Watts == 200) && fields.Any(f => f.Watts == 50), "zwei Felder");
        // welche Platte für das Feld steht, ist egal
        for (int i = 0; i < 4; i++)
        {
            var flow = PowerGrid.Solve(land, PowerGrid.Component(land, load, []), [new(new BlockPos(-1 - i, 100, 0), 200)], [new GridLoad(load, 1000)]);
            Assert.True(System.Math.Abs(flow.Got[load] - 200 * (1 - Cables.Kinds[Cables.Early - 1].Loss)) < 0.01, $"alles kommt an ({flow.Got[load]:0.##} W)");
        }
    }

    // ---------------- Umspanner ----------------

    /// <summary>Blöcke und Drähte im Speicher.</summary>
    private sealed class Land : IBlockAccess, IWireAccess
    {
        public readonly Dictionary<BlockPos, ushort> Set = new();
        public readonly WireMap Wires = new();
        public ushort GetBlock(int x, int y, int z) => Set.GetValueOrDefault(new BlockPos(x, y, z), y < 100 ? BlockIds.Stone : BlockIds.Air);
        public bool IsLoaded(int x, int y, int z) => true;
        public IReadOnlyList<Wire> WiresAt(BlockPos p) => Wires.At(p);

        /// <summary>Mast, auf Wunsch mit Umspanner dahinter (in z eins weiter); gibt den Kopf.</summary>
        public BlockPos Pole(int x, int z = 0, bool transformer = false)
        {
            for (int i = 0; i < Overheads.PoleHeight; i++) Set[new BlockPos(x, 100 + i, z)] = Overheads.PoleAt(i, 1);
            if (transformer) Set[new BlockPos(x, 100, z + 1)] = BlockIds.Transformer;
            return new BlockPos(x, 100 + Overheads.PoleHeight - 1, z);
        }

        public void Span(params BlockPos[] heads)
        {
            for (int i = 0; i + 1 < heads.Length; i++)
                Wires.Add(Wire.Of(heads[i], GetBlock(heads[i].X, heads[i].Y, heads[i].Z), heads[i + 1], GetBlock(heads[i + 1].X, heads[i + 1].Y, heads[i + 1].Z)));
        }

        public GridFlow Flow(BlockPos source, params (BlockPos At, double Watts)[] loads) =>
            PowerGrid.Solve(this, PowerGrid.Component(this, source, []), [new(source, 99_999)], [.. loads.Select(l => new GridLoad(l.At, l.Watts))]);
    }

    [Test]
    public static void TwoTransformersMakeTheLineLossless()
    {
        // Quelle – Umspanner – Mast ~ drei Zwischenmasten ~ Mast – Umspanner – Verbraucher, alles ohne Kabel, damit nur die Leitung zählt
        foreach (var (near, far) in ((bool, bool)[])[(false, false), (true, false), (false, true), (true, true)])
        {
            var land = new Land();
            var heads = Enumerable.Range(0, 5).Select(i => land.Pole(i * 30, transformer: i == 0 && near || i == 4 && far)).ToArray();
            land.Span(heads);
            BlockPos source = new(0, 100, near ? 2 : 1), load = new(120, 100, far ? 2 : 1);
            land.Set[source] = BlockIds.Battery;
            land.Set[load] = BlockIds.Fridge;
            var flow = land.Flow(source, (load, 1000));
            Assert.True(System.Math.Abs(flow.Got[load] - 1000) < 0.01, "kommt an");
            bool both = near && far;
            Assert.True(both ? flow.Lost < 0.01 : System.Math.Abs(flow.Given[source] * (1 - Overheads.Loss(120)) - 1000) < 0.01,
                $"Umspanner {near}/{far}: {flow.Lost:0.##} W verloren");
            Assert.Equal(both, flow.High is not null, "Hochspannung nur zwischen zweien");
            double most = land.Flow(source, (load, 99_999)).Given[source];
            Assert.True(System.Math.Abs(most - (both ? Overheads.HighWatts : Overheads.MaxWatts)) < 0.01, $"trägt höchstens {most:0} W");
            Assert.True(!both || heads.All(h => flow.High!.Has(h)) && flow.High!.Has(new BlockPos(0, 100, 1)), "über alle Zwischenmasten");
        }
    }

    [Test]
    public static void ABranchWithoutTransformerStaysAnOrdinaryLine()
    {
        var land = new Land();
        BlockPos a = land.Pole(0, transformer: true), mid = land.Pole(30), b = land.Pole(60, transformer: true), side = land.Pole(30, 30);
        land.Span(a, mid, b);
        land.Span(mid, side);
        BlockPos source = new(0, 100, 2), far = new(60, 100, 2), branch = new(30, 100, 31);
        land.Set[source] = BlockIds.Battery;
        land.Set[far] = land.Set[branch] = BlockIds.Fridge;
        var flow = land.Flow(source, (far, 1000), (branch, 1000));
        Assert.True(flow.High!.Joins(a, mid) && flow.High.Joins(mid, b) && !flow.High.Has(side) && !flow.High.Joins(mid, side), "nur der Weg von Umspanner zu Umspanner");
        Assert.True(System.Math.Abs(flow.Lost - 1000 * (1 / (1 - Overheads.Loss(30)) - 1)) < 0.01, $"nur der Abzweig verliert ({flow.Lost:0.##} W)");
        Assert.True(System.Math.Abs(land.Flow(source, (branch, 99_999)).Given[source] - Overheads.MaxWatts) < 0.01, "der Abzweig trägt, was jede Freileitung trägt");
        var full = land.Flow(source, (far, 3500), (branch, 99_999));
        Assert.True(System.Math.Abs(full.Carried[mid] - Overheads.HighWatts) < 0.01 && System.Math.Abs(full.Carried[side] - 1500) < 0.01, "der Mast am Abzweig trägt beides zusammen");
        // Zwei Umspanner am selben Mast sind keine Leitung
        var one = new Land();
        BlockPos p = one.Pole(0, transformer: true), q = one.Pole(30);
        one.Set[new BlockPos(1, 100, 0)] = BlockIds.Transformer;
        one.Span(p, q);
        Assert.True(HighLine.Find(one, PowerGrid.Component(one, p, [])) is null, "beide an einem Ende: nichts");
        // Drei Enden mit Umspannern: alle Zweige sind Hochspannung
        land.Set[new BlockPos(30, 100, 31)] = BlockIds.Transformer;
        Assert.True(HighLine.Find(land, PowerGrid.Component(land, a, [])) is { } three && three.Joins(mid, side) && three.Joins(a, mid) && three.Joins(mid, b), "drei Enden");
    }

    /// <summary>5000 W sind auch zu nutzen: mehrere Starkstromkabel am Umspanner, und das größte Netz bleibt schnell gerechnet.</summary>
    [Test]
    public static void SeveralCablesUseTheWholeLine()
    {
        var land = new Land();
        ushort heavy = Cables.Kinds[Cables.Early - 1].First;
        BlockPos a = land.Pole(0, transformer: true), b = land.Pole(30, transformer: true), source = new(0, 100, 2);
        land.Span(a, b);
        land.Set[source] = BlockIds.Battery;
        var loads = new List<(BlockPos, double)>();
        foreach (var (dx, dy, dz) in ((int, int, int)[])[(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, 0, 1)]) // vorn, links, rechts und obenauf
        {
            var cable = new BlockPos(30 + dx, 100 + dy, 1 + dz);
            var end = new BlockPos(30 + 2 * dx, 100 + 2 * dy, 1 + 2 * dz);
            land.Set[cable] = heavy;
            land.Set[end] = BlockIds.Fridge;
            loads.Add((end, 99_999));
        }
        land.Set[new BlockPos(30, 100, -1)] = heavy; // das fünfte Kabel kommt an den Fuß des Mastes
        land.Set[new BlockPos(30, 100, -2)] = BlockIds.Fridge;
        loads.Add((new BlockPos(30, 100, -2), 99_999));
        var flow = land.Flow(source, [.. loads]);
        Assert.True(System.Math.Abs(flow.Given[source] - Overheads.HighWatts) < 0.01, $"{flow.Given[source]:0} W kommen durch");
        Assert.True(loads.All(l => flow.Got.GetValueOrDefault(l.Item1) > 0.98 * Cables.MaxWatts(heavy)), "jedes Kabel bringt, was es trägt");

        var big = new Land();
        var heads = new List<BlockPos>();
        for (int i = 0; i < PowerGrid.MaxNodes / Overheads.PoleHeight - 4; i++) heads.Add(big.Pole(i * 3, transformer: i is 0 or 500 or 800));
        big.Span([.. heads]);
        var net = PowerGrid.Component(big, heads[0], []);
        // der schnellste von 20 Läufen: was andere Programme dem Rechner gerade nehmen, zählt nicht
        double each = double.MaxValue;
        for (int i = 0; i < 20; i++)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Assert.True(HighLine.Find(big, net) is not null, "gefunden");
            each = System.Math.Min(each, watch.Elapsed.TotalMilliseconds);
        }
        Assert.True(net.Count > 4000 && each < 60, $"{net.Count} Blöcke in {each:0.0} ms");
    }

    [Test]
    public static void TransformersLightUpWhenTheLineIsComplete()
    {
        using var g = new Game();
        BlockPos t1 = g.At.Offset(1, 0, 0), p1 = g.At.Offset(2, 0, 0), p2 = g.At.Offset(10, 0, 0), t2 = g.At.Offset(11, 0, 0);
        g.Server.SetBlocks([.. Enumerable.Range(0, 13).Select(x => (g.At.Offset(x, -1, 0), BlockIds.Stone))]);
        foreach (var p in (BlockPos[])[p1, p2])
            g.Server.SetBlocks([.. Enumerable.Range(0, Overheads.PoleHeight).Select(i => (p.Offset(0, i, 0), Overheads.PoleAt(i, 1)))]);
        g.Place(1, 0, 0, BlockIds.Transformer);
        g.Place(11, 0, 0, BlockIds.Transformer);
        g.Battery(0, 0, 0);
        var lamp = g.Place(12, 0, 0, ElectricLamps.Kinds[0].First);
        BlockPos h1 = p1.Offset(0, 4, 0), h2 = p2.Offset(0, 4, 0);
        g.Ticks(20);
        Assert.True(!Modern.IsOn(g.Block(t1)) && !Electrics.IsOn(g.Block(lamp)), "ohne Leitung aus");
        Assert.True(g.Server.SetWireForTest(h1, h2) is null, "gespannt");
        g.Wait(() => Modern.IsOn(g.Block(t1)) && Modern.IsOn(g.Block(t2)) && Electrics.IsOn(g.Block(lamp)), "beide melden Hochspannung, die Lampe brennt");
        g.Server.SetBlocks((h2, BlockIds.Air));
        g.Wait(() => !Modern.IsOn(g.Block(t1)) && !Modern.IsOn(g.Block(t2)), "Leitung ab: beide aus");
    }
}
