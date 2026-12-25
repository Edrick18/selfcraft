using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Drehbank, Hülsenpresse, Fräsmaschine und Fertigungszentrum am laufenden Server: Antrieb, Programm, Ergebnis, Stau, Anschluss, Speichern.</summary>
public static class MachineToolTests
{
    private const int Blank = MachineTools.BlankSlot, Part = MachineTools.PartSlot, Out = MachineTools.OutSlot, Swarf = MachineTools.SwarfSlot;
    private static readonly ushort Steel = Metals.Ingot(Metal.Steel);

    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    /// <summary>Server mit Anna, hoch über dem Start. Alles läuft zwanzigmal so schnell, der Strom in echter Zeit.</summary>
    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos At;
        public string LastChat = "";
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null, BlockPos? at = null)
        {
            _keep = dir is not null;
            _dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = 10,
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            At = at ?? MechanicsTests.Area(Anna, Pump);
            Wait(() => Anna.World.HasChunk(At.Chunk) && Anna.World.HasChunk(At.Offset(6, 3, 4).Chunk) && Anna.World.HasChunk(At.Offset(-3, -4, -4).Chunk), "geladen");
        }

        public void Pump() => Anna.Poll(e => { if (e is ClientEvent.Chat c) LastChat = c.Text; });

        public void Wait(Func<bool> condition, string what, double seconds = 20)
        {
            long until = Server.TickForTest + (long)(seconds * GameServer.TicksPerSecond);
            bool ok = false;
            Assert.Eventually(() => (ok = condition()) || Server.TickForTest >= until, Pump, $"{what}: der Server steht", 600_000);
            Assert.True(ok, $"{what} (nach {seconds} s im Spiel nicht erfüllt)");
        }

        public void Ticks(int n)
        {
            long until = Server.TickForTest + n;
            Assert.Eventually(() => Server.TickForTest >= until, Pump, $"{n} Takte: der Server steht", 600_000);
        }

        public void Set(params (BlockPos, ushort)[] blocks)
        {
            Server.SetBlocks(blocks);
            var (at, id) = blocks[^1];
            Wait(() => Anna.World.GetBlock(at) == id, "aufgebaut");
        }

        public ushort Block(BlockPos p) => Anna.World.GetBlock(p);

        public void Hand(ItemStack stack)
        {
            Server.SetSlotForTest("Anna", 0, stack);
            Anna.SelectSlot(0);
            Wait(() => Anna.Inventory[0].Id == stack.Id && Anna.Inventory[0].Count == stack.Count && Anna.Inventory.Selected == 0, "in der Hand");
        }

        public ItemStack Slot(BlockPos at, int slot) => Server.ContainerSlotsForTest(at) is { Length: > 0 } s ? s[slot] : ItemStack.Empty;
        public int Count(BlockPos at, ushort id) => Server.ContainerSlotsForTest(at).Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count);
        public int Have(ushort id) => Anna.Inventory.CountOf(id) + Server.LooseItemCount(id);
        public void Put(BlockPos at, int slot, ItemStack stack) => Server.PutInContainerForTest(at, slot, stack);
        public void Program(BlockPos at, int job) => Server.SetContainerSettingForTest(at, job, 0);
        public ToolView View(BlockPos at) => MachineTools.View(MachineTools.ToolOf(Block(at))!.Value, Anna.Displays.GetValueOrDefault(at));

        /// <summary>Eine ganze Maschine; <paramref name="facing"/>: von vorn nach hinten.</summary>
        public BlockPos Tool(MachineTool tool, BlockPos main, int facing)
        {
            Set([.. Enumerable.Range(0, MachineTools.Parts(tool)).Select(p => (MachineTools.PartPos(tool, main, facing, p), MachineTools.BlockFor(tool, facing, p)))]);
            Wait(() => Anna.Displays.ContainsKey(main), "sie zeigt ihren Stand");
            return main;
        }

        /// <summary>Boden vor der Maschine; Anna steht im Süden davor und schaut nach Norden.</summary>
        public void Floor(BlockPos main)
        {
            for (int x = -2; x <= 3; x++)
                for (int z = -1; z <= 3; z++) Server.SetBlocks((main.Offset(x, -1, z), BlockIds.Planks));
            var at = new Vec3d(main.X + 0.5, main.Y, main.Z + 2.5);
            Anna.SendChat(FormattableString.Invariant($"/tp {at.X} {at.Y} {at.Z}"));
            Wait(() => Server.PositionForTest("Anna") is { } p && (p - at).Length < 0.6, "Anna steht da");
            Anna.SendMove(at, Enumerable.Range(0, 4).Select(i => (float)(i * Math.PI / 2)).First(y => Doors.FacingFromYaw(y) == 0), 0);
            Ticks(4);
        }

        /// <summary>Dampfmaschine mit Wasser darunter, sie treibt nach Osten; brennt mit Kohle.</summary>
        public void Engine(BlockPos at)
        {
            Server.SetBlocks((at.Offset(-1, -1, 0), BlockIds.Stone), (at.Offset(1, -1, 0), BlockIds.Stone), (at.Offset(0, -1, -1), BlockIds.Stone), (at.Offset(0, -1, 1), BlockIds.Stone),
                (at.Offset(0, -2, 0), BlockIds.Stone), (at.Offset(0, -1, 0), BlockIds.Water));
            Set((at, Facings.Make(BlockIds.SteamEngine, 1)));
            Server.PutInContainerForTest(at, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 60));
            Server.LightForTest(at);
        }

        public void Battery(BlockPos at, double share = 1)
        {
            Set((at, BlockIds.Battery));
            Server.SetBatteryForTest(at, share);
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    // ---------------- Drehbank ----------------

    /// <summary>Welle links, Trichter oben hinein, Truhe rechts: ohne Kraft geschieht nichts, mit Kraft werden Stangen zu Schrauben.</summary>
    [Test]
    public static void TheLatheTurnsWhenTheShaftTurns()
    {
        using var g = new Game();
        var lathe = g.At.Offset(2, 0, 0);
        g.Tool(MachineTool.Lathe, lathe, 0);
        var chest = lathe.Offset(2, 0, 0);
        g.Set((lathe.Offset(0, 1, 0), BlockIds.Hopper), (chest, BlockIds.Chest));
        g.Program(lathe, 2);
        g.Put(lathe.Offset(0, 1, 0), 0, S(ItemIds.SteelRod, 6));
        g.Put(lathe.Offset(0, 1, 0), 1, S(Steel, 1));
        g.Wait(() => g.View(lathe) is { State: ToolState.Works, Job: 2, Speed: 0 }, "die Stange ist eingespannt, die Welle steht");
        g.Ticks(40);
        Assert.True(g.Server.ProgressForTest(lathe) == 0 && g.Slot(lathe, Out).IsEmpty, "ohne Kraft geschieht nichts");
        Assert.True(MachineTools.Line(MachineTool.Lathe, g.Anna.Displays[lathe], 0, g.Anna.WorksRate(lathe) > 0).Contains("die Welle steht"), "und es steht da");

        g.Engine(g.At);
        g.Set((g.At.Offset(1, 0, 0), BlockIds.Axle));
        g.Wait(() => g.Anna.WorksRate(lathe) > 0.95, "die Welle dreht");
        g.Wait(() => g.View(lathe) is { Speed: ToolView.SpeedSteps }, "volle Leistung");
        g.Wait(() => g.Server.PowerAt(lathe).Demand > MachineTools.LatheDemand - 0.01, "sie zieht ihre Kraft");
        g.Wait(() => g.Count(chest, ItemIds.Screws) == 6 * Machining.Job(2)!.Count, "alle Stangen sind Schrauben und liegen in der Truhe");
        g.Wait(() => g.Count(chest, ItemIds.SwarfSteel) == 6 * Machining.Job(2)!.Swarf, "die Späne auch");
        Assert.True(g.Count(lathe.Offset(0, 1, 0), Steel) == 1 && g.Slot(lathe, Blank).IsEmpty, "der Barren passt nicht zum Programm und bleibt im Trichter");
        g.Wait(() => g.View(lathe).State == ToolState.Empty && g.Server.PowerAt(lathe).Demand < 1, "leer zieht sie nichts");

        // die Welle fällt mitten im Stück aus: es bleibt, wie es ist
        g.Put(lathe, Blank, S(ItemIds.SteelRod));
        g.Wait(() => g.Server.ProgressForTest(lathe) is > 0.2 and < 0.8, "mitten im Stück");
        g.Set((g.At.Offset(1, 0, 0), BlockIds.Air));
        g.Wait(() => g.View(lathe).Speed == 0, "steht");
        double left = g.Server.ProgressForTest(lathe);
        g.Ticks(20);
        Assert.True(g.Server.ProgressForTest(lathe) == left && left > 0 && g.Slot(lathe, Blank).Count == 1, "die Stange bleibt halb gedreht eingespannt");
        g.Set((g.At.Offset(1, 0, 0), BlockIds.Axle));
        g.Wait(() => g.Count(chest, ItemIds.Screws) == 7 * Machining.Job(2)!.Count, "und wird fertig");
    }

    /// <summary>Von Hand: einlegen, mit Umschalt am Spindelstock ein Programm weiter, rechts herausnehmen.</summary>
    [Test]
    public static void ByHandAtTheLathe()
    {
        using var g = new Game();
        var lathe = g.At;
        var right = lathe.Offset(1, 0, 0);
        g.Tool(MachineTool.Lathe, lathe, 0);
        g.Floor(lathe);
        var all = Machining.For(MachineTool.Lathe);
        g.Hand(S(ItemIds.Bread));
        g.Anna.UseBlock(right);
        g.Wait(() => g.LastChat.Contains("fängt die Drehbank nichts an"), "Brot weist sie ab");
        g.Hand(S(ItemIds.SteelRod, 5));
        g.Anna.UseBlock(right);
        g.Wait(() => g.Slot(lathe, Blank) == S(ItemIds.SteelRod) && g.Anna.Inventory[0].Count == 4, "eine Stange, mehr braucht ein Stück nicht");
        g.Wait(() => g.View(lathe).Job == 2, "leer stellt sie sich auf das ein, was man ihr gibt");
        Assert.True(g.Anna.Container is null, "zum Einlegen geht kein Fenster auf");
        g.Anna.UseBlock(right, sneak: true);
        g.Wait(() => g.Slot(lathe, Blank).Count == 5 && g.Anna.Inventory[0].IsEmpty, "mit Umschalt den ganzen Stapel");
        g.Anna.UseBlock(lathe, sneak: true);
        g.Wait(() => g.View(lathe).Job == all.Where(j => j.Blank == ItemIds.SteelRod).ElementAt(1).Id, "das nächste, das auch aus Stangen wird");
        g.Anna.UseBlock(right);
        g.Wait(() => g.Anna.Inventory[0].Count == 5 && g.Slot(lathe, Blank).IsEmpty, "wieder heraus");
        g.Hand(S(ItemIds.Quartz));
        g.Anna.UseBlock(right);
        g.Wait(() => g.Slot(lathe, Blank) == S(ItemIds.Quartz) && g.View(lathe).Job == 148, "Quarz: sie schleift Linsen");
        g.Anna.UseBlock(lathe, sneak: true);
        g.Wait(() => g.LastChat.Contains("Erst herausnehmen"), "aus Quarz macht sie nichts anderes");
        g.Put(lathe, Blank, ItemStack.Empty);
        g.Hand(ItemStack.Empty);
        g.Program(lathe, 2);
        g.Anna.UseBlock(lathe, sneak: true);
        g.Wait(() => g.View(lathe).Job == all[2].Id, "das nächste Programm");
        g.Program(lathe, all[^1].Id);
        g.Ticks(4);
        g.Anna.UseBlock(lathe, sneak: true);
        g.Wait(() => g.View(lathe).Job == all[0].Id, "nach dem letzten wieder das erste");
        Assert.True(g.Anna.Container is null, "auch dabei kein Fenster");
        // Fertiges zuerst, dann die Späne, dann der Rohling
        g.Put(lathe, Blank, S(ItemIds.SteelRod, 2));
        g.Put(lathe, Out, S(ItemIds.Screws, 8));
        g.Put(lathe, Swarf, S(ItemIds.SwarfSteel, 2));
        foreach (var (id, count) in new[] { (ItemIds.Screws, 8), (ItemIds.SwarfSteel, 2), (ItemIds.SteelRod, 2) })
        {
            g.Anna.UseBlock(right);
            g.Wait(() => g.Anna.Inventory[0] == S(id, count), $"{ItemRegistry.Get(id).Name} in der Hand");
            g.Hand(ItemStack.Empty);
        }
    }

    // ---------------- Hülsenpresse ----------------

    /// <summary>Die Welle geht quer durch, hinten steht eine Truhe. Ist sie weg und die Ablage voll, hält die Presse an und verbraucht nichts.</summary>
    [Test]
    public static void ThePressStopsWhenItIsFull()
    {
        using var g = new Game();
        var press = g.At.Offset(2, 0, 0);
        g.Engine(g.At);
        g.Set((g.At.Offset(1, 0, 0), BlockIds.Axle));
        g.Tool(MachineTool.CasePress, press, 0);
        var job = Machining.Job(10)!;
        g.Program(press, 10);
        g.Put(press, Out, S(BlockIds.WaterPipe, ItemRegistry.MaxStack(BlockIds.WaterPipe) - job.Count));
        g.Put(press, Blank, S(ItemIds.CopperPlate, 5));
        g.Wait(() => g.View(press).State == ToolState.Full, "Ablage voll", 40);
        Assert.True(g.Slot(press, Blank).Count == 4 && g.Slot(press, Out).Count == ItemRegistry.MaxStack(BlockIds.WaterPipe), "ein Blech ging noch");
        g.Wait(() => g.Server.PowerAt(press).Demand < 1, "sie steht ohne Bedarf");
        g.Ticks(40);
        Assert.True(g.Slot(press, Blank).Count == 4 && g.Server.LooseItemCount(BlockIds.WaterPipe) == 0, "nichts verbraucht, nichts auf dem Boden");
        var chest = press.Offset(0, 0, -1);
        g.Set((chest, BlockIds.Chest));
        g.Wait(() => g.Count(chest, BlockIds.WaterPipe) == ItemRegistry.MaxStack(BlockIds.WaterPipe) + 4 * job.Count && g.Slot(press, Blank).IsEmpty, "hinten heraus, weiter geht es", 40);
        Assert.Equal(5 * job.Swarf, g.Count(chest, ItemIds.SwarfCopper) + g.Count(press, ItemIds.SwarfCopper), "Kupferspäne");
    }

    /// <summary>Drei Zutaten für Glühlampen; ein Wasserrad mit sechs Kraft treibt die Presse nur zu drei Vierteln.</summary>
    [Test]
    public static void BrassBecomesLampsOnAWeakWheel()
    {
        using var g = new Game();
        var press = g.At.Offset(2, 0, 0);
        MechanicsTests.Stream(g.Server, g.At);
        g.Set((g.At.Offset(1, 0, 0), BlockIds.Axle));
        g.Tool(MachineTool.CasePress, press, 0);
        var job = Machining.Job(11)!;
        g.Program(press, 11);
        g.Put(press, Blank, S(ItemIds.BrassSheet, 2));
        g.Wait(() => g.View(press).State == ToolState.Waiting, "Quarz und Draht fehlen");
        g.Put(press, Part, S(job.Parts[0].Item, 2));
        g.Put(press, Part + 1, S(job.Parts[1].Item, 2));
        g.Wait(() => g.View(press) is { State: ToolState.Works, Speed: 6 }, "drei Viertel der Leistung", 40);
        g.Wait(() => g.Slot(press, Out) is { Count: 8 } s && s.Id == job.Output, "acht Lampen", 60);
        Assert.True(g.Slot(press, Part).IsEmpty && g.Slot(press, Part + 1).IsEmpty && g.Slot(press, Swarf) == S(ItemIds.SwarfBrass, 2), "alles verbraucht, Messingspäne");
    }

    // ---------------- Fräsmaschine und Fertigungszentrum ----------------

    [Test]
    public static void TheMillNeedsPowerAndTakesItsProgramFromTheWindow()
    {
        using var g = new Game();
        var mill = g.At;
        g.Tool(MachineTool.MillingMachine, mill, 0);
        g.Floor(mill);
        g.Hand(ItemStack.Empty);
        g.Anna.UseBlock(mill.Offset(0, 1, 0));
        g.Wait(() => g.Anna.Container is { Kind: ContainerKind.MillingMachine } c && c.Pos == mill, "oben wie unten: dasselbe Fenster");
        g.Anna.ContainerSetting(SettingKey.MachineProgram, 22);
        g.Wait(() => g.View(mill).Job == 22, "Programm Stahlspitzhacke");
        g.Anna.ContainerSetting(SettingKey.MachineProgram, 2);
        g.Ticks(10);
        Assert.Equal(22, g.View(mill).Job, "drehen kann sie nicht");
        g.Put(mill, Blank, S(Steel, 3));
        g.Put(mill, Part, S(ItemIds.Stick, 4));
        g.Wait(() => g.View(mill).State == ToolState.Works, "bereit");
        g.Ticks(40);
        Assert.True(g.Server.ProgressForTest(mill) == 0 && !Modern.IsOn(g.Block(mill)) && g.Server.FurnaceInfoForTest(mill)!.Contains("kein Strom"), $"ohne Strom steht sie ({g.Server.FurnaceInfoForTest(mill)})");

        var battery = mill.Offset(1, 1, 0); // Kabel oben genügt
        g.Battery(battery);
        g.Wait(() => Modern.IsOn(g.Block(mill)) && Modern.IsOn(g.Block(mill.Offset(0, 1, 0))), "beide Hälften laufen");
        g.Wait(() => g.Server.ProgressForTest(mill) > 0.1, "es geht voran");
        g.Server.SetBatteryForTest(battery, 0);
        g.Wait(() => g.View(mill).Speed == 0 && !Modern.IsOn(g.Block(mill)), "Akku leer");
        double at = g.Server.ProgressForTest(mill);
        g.Ticks(30);
        Assert.True(at > 0 && g.Server.ProgressForTest(mill) == at, "das Werkstück bleibt, wie es ist");
        g.Server.SetBatteryForTest(battery, 1);
        g.Server.SetProgressForTest(mill, 0.95);
        g.Wait(() => g.Slot(mill, Out) == S(Metals.Tool(Metal.Steel, MetalTool.Pickaxe)), "eine Spitzhacke aus einem Barren");
        Assert.True(g.Slot(mill, Blank).Count == 2 && g.Slot(mill, Part).Count == 3 && g.Slot(mill, Swarf) == S(ItemIds.SwarfSteel, Machining.Job(22)!.Swarf), "ein Barren, ein Stiel, Späne");

        // Programm wechseln: Was nicht mehr passt, bekommt Anna zurück
        g.Anna.UseBlock(mill);
        g.Wait(() => g.Anna.Container is not null, "Fenster");
        g.Anna.ContainerSetting(SettingKey.MachineProgram, 20);
        g.Wait(() => g.Slot(mill, Blank).IsEmpty && g.Slot(mill, Part).IsEmpty && g.Have(Steel) == 2 && g.Have(ItemIds.Stick) == 3, "Barren und Stiele zurück");
        Assert.True(g.Server.ProgressForTest(mill) == 0 && !g.Slot(mill, Out).IsEmpty, "das Fertige liegt noch da");
    }

    [Test]
    public static void OnlyTheCenterMakesPrecisionPartsAndItSaves()
    {
        using var g = new Game();
        var c = g.At;
        g.Tool(MachineTool.MachiningCenter, c, 0);
        g.Wait(() => !Modern.IsOn(g.Block(c)), "dunkel");
        g.Battery(c.Offset(2, 0, 0)); // rechts, wo sie auch abgibt: am Kabel stört das nicht
        g.Wait(() => Enumerable.Range(0, 4).All(p => Modern.IsOn(g.Block(MachineTools.PartPos(MachineTool.MachiningCenter, c, 0, p)))), "Licht im ganzen Gehäuse, auch ohne Arbeit");
        Assert.True(g.Server.FurnaceInfoForTest(c)!.StartsWith("Leer"), g.Server.FurnaceInfoForTest(c)!);
        g.Program(c, 30);
        g.Put(c, Blank, S(ItemIds.SteelRod, 2));
        g.Wait(() => g.View(c).State == ToolState.Waiting && g.Server.FurnaceInfoForTest(c)!.Contains("Es fehlt: Messingblech"), "Messing fehlt");
        g.Put(c, Part, S(ItemIds.BrassSheet, 2));
        g.Wait(() => g.Server.FurnaceInfoForTest(c)!.Contains($"{MachineTools.CenterWatts:0} W"), "sie arbeitet und zieht ihren Strom");
        g.Server.SetProgressForTest(c, 0.97);
        g.Wait(() => g.Slot(c, Out) == S(ItemIds.PrecisionPart, 2), "zwei Präzisionsteile");

        // Schrauben: Je Stück bleiben zwei Fünftel der Stange übrig, nach dreien ist eine ganze gespart
        g.Server.SetContainerSettingForTest(c, 2, 0);
        foreach (int slot in (int[])[Part, Out, Swarf]) g.Put(c, slot, ItemStack.Empty);
        g.Put(c, Blank, S(ItemIds.SteelRod, 4));
        g.Wait(() => g.View(c).State == ToolState.Empty, "alle Stangen verbraucht", 60);
        Assert.Equal(5 * Machining.Job(2)!.Count, g.Slot(c, Out).Count, "aus vier Stangen fünfmal Schrauben");
    }

    // ---------------- Alle vier durch dieselben Fälle ----------------

    /// <summary>
    /// Jede Maschine mit Trichter: ohne Antrieb steht sie, mit Antrieb arbeitet sie, bis die Ablage voll ist, dann hält sie an, ohne etwas zu
    /// verbrauchen. Fällt der Antrieb mitten im Stück aus, bleibt es liegen, auch über einen Neustart; danach geht alles in die Truhe.
    /// </summary>
    [Test]
    public static void EveryMachineWaitsStopsAndGoesOn()
    {
        const int pieces = 4;
        string dir = MechanicsTests.TempDir();
        var jobs = new Dictionary<MachineTool, int> { [MachineTool.Lathe] = 2, [MachineTool.CasePress] = 10, [MachineTool.MillingMachine] = 20, [MachineTool.MachiningCenter] = 30 };
        try
        {
            var stands = new Dictionary<MachineTool, BlockPos>();
            BlockPos start;

            void Drive(Game g, MachineTool tool, bool on)
            {
                var at = stands[tool];
                if (MachineTools.IsElectric(tool)) g.Server.SetBatteryForTest(at.Offset(-1, 0, 0), on ? 1 : 0);
                else g.Set((at.Offset(-1, 0, 0), on ? BlockIds.Axle : BlockIds.Air));
            }
            BlockPos Hopper(MachineTool tool) => stands[tool].Offset(0, MachineTools.High(tool), 0);
            int Left(Game g, MachineTool tool, ushort item) => g.Count(stands[tool], item) + g.Count(Hopper(tool), item);

            using (var g = new Game(dir))
            {
                start = g.At;
                foreach (var (tool, number) in jobs)
                {
                    var job = Machining.Job(number)!;
                    var at = stands[tool] = g.At.Offset(2, 0, (int)tool * 5);
                    g.Wait(() => g.Anna.World.HasChunk(at.Offset(4, 3, 2).Chunk) && g.Anna.World.HasChunk(at.Offset(-4, -4, -2).Chunk), $"{tool}: geladen");
                    g.Tool(tool, at, 0);
                    g.Set((Hopper(tool), BlockIds.Hopper));
                    if (MachineTools.IsElectric(tool)) g.Battery(at.Offset(-1, 0, 0), 0);
                    else g.Engine(at.Offset(-2, 0, 0));
                    g.Program(at, number);
                    g.Put(at, Out, S(job.Output, ItemRegistry.MaxStack(job.Output) - job.Count)); // Platz für ein einziges Stück
                    g.Put(Hopper(tool), 0, S(job.Blank, pieces * job.BlankCount));
                    for (int k = 0; k < job.Parts.Length; k++) g.Put(Hopper(tool), k + 1, S(job.Parts[k].Item, pieces * job.Parts[k].Count));
                }
                foreach (var (tool, number) in jobs)
                    g.Wait(() => g.View(stands[tool]) is { State: ToolState.Works, Speed: 0 } v && v.Job == number, $"{tool}: der Trichter hat eingelegt, der Antrieb fehlt");
                g.Ticks(40);
                foreach (var (tool, number) in jobs)
                    Assert.True(g.Server.ProgressForTest(stands[tool]) == 0 && Left(g, tool, Machining.Job(number)!.Blank) == pieces, $"{tool}: ohne Antrieb geschieht nichts");

                foreach (var tool in jobs.Keys) Drive(g, tool, true);
                foreach (var tool in jobs.Keys) g.Wait(() => g.View(stands[tool]).State == ToolState.Full, $"{tool}: Ablage voll", 90);
                g.Ticks(40);
                foreach (var (tool, number) in jobs)
                {
                    var job = Machining.Job(number)!;
                    Assert.Equal(ItemRegistry.MaxStack(job.Output), g.Slot(stands[tool], Out).Count, $"{tool}: ein Stück ging noch hinein");
                    Assert.Equal(pieces - 1, Left(g, tool, job.Blank), $"{tool}: voll verbraucht sie keinen Rohling");
                    foreach (var p in job.Parts) Assert.Equal((pieces - 1) * p.Count, Left(g, tool, p.Item), $"{tool}: und keine Zutat");
                    Assert.Equal(0, g.Server.LooseItemCount(job.Output), $"{tool}: nichts auf dem Boden");
                    if (tool == MachineTool.MillingMachine) Assert.True(!Modern.IsOn(g.Block(stands[tool])), "die Fräse steht ohne Strombedarf");
                }

                foreach (var (tool, number) in jobs)
                {
                    Drive(g, tool, false);
                    g.Set((MachineTools.Outlet(stands[tool], g.Block(stands[tool])), BlockIds.Chest));
                }
                foreach (var tool in jobs.Keys)
                {
                    g.Wait(() => g.Slot(stands[tool], Out).IsEmpty && g.View(stands[tool]) is { State: ToolState.Works, Speed: 0 }, $"{tool}: die Truhe leert die Ablage, der Antrieb ist weg");
                    g.Server.SetProgressForTest(stands[tool], 0.5);
                }
                g.Ticks(40);
                foreach (var tool in jobs.Keys) Assert.Equal(0.5, g.Server.ProgressForTest(stands[tool]), $"{tool}: das halbe Stück bleibt eingespannt");
            }

            using (var g = new Game(dir, start))
            {
                foreach (var (tool, number) in jobs)
                {
                    g.Wait(() => MachineTools.ToolOf(g.Block(stands[tool])) == tool && g.View(stands[tool]) is { State: ToolState.Works, Speed: 0 } v && v.Job == number, $"{tool}: steht noch, mit seinem Programm");
                    Assert.True(Math.Abs(g.Server.ProgressForTest(stands[tool]) - 0.5) < 1e-6 && Left(g, tool, Machining.Job(number)!.Blank) == pieces - 1, $"{tool}: das halbe Stück ist gespeichert");
                    if (!MachineTools.IsElectric(tool))
                    {
                        g.Put(stands[tool].Offset(-2, 0, 0), ContainerRules.FuelSlot, S(ItemIds.Coal, 60));
                        g.Server.LightForTest(stands[tool].Offset(-2, 0, 0));
                    }
                    Drive(g, tool, true);
                }
                foreach (var (tool, number) in jobs)
                {
                    var job = Machining.Job(number)!;
                    var chest = MachineTools.Outlet(stands[tool], g.Block(stands[tool]));
                    g.Wait(() => g.Count(chest, job.Output) == ItemRegistry.MaxStack(job.Output) + (pieces - 1) * job.Count && g.View(stands[tool]).State == ToolState.Empty, $"{tool}: alles in der Truhe", 120);
                    g.Wait(() => g.Count(chest, Machining.SwarfOf(job.Blank)) + g.Count(stands[tool], Machining.SwarfOf(job.Blank)) == pieces * Machining.Swarf(tool, job), $"{tool}: Späne");
                    Assert.Equal(0, Left(g, tool, job.Blank), $"{tool}: alle Rohlinge verbraucht");
                }
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    /// <summary>Heißes wird nicht eingespannt: nicht von Hand, nicht im Fenster, und der Trichter hält es zurück, bis es kalt ist. Verloren geht nichts, geschenkt wird nichts.</summary>
    [Test]
    public static void HotStockWaitsUntilItIsCold()
    {
        using var g = new Game();
        BlockPos lathe = g.At, mill = g.At.Offset(3, 0, 0), hopper = lathe.Offset(0, 1, 0);
        ItemStack Hot(int n) => Heat.With(S(Steel, n), Tongs.HotFrom - 20); // so heiß, wie man es ohne Zange gerade noch hält
        g.Tool(MachineTool.Lathe, lathe, 0);
        g.Tool(MachineTool.MillingMachine, mill, 0);
        g.Floor(lathe);
        g.Set((hopper, BlockIds.Hopper));
        g.Program(lathe, 1);
        g.Program(mill, 22);
        g.Put(hopper, 0, Hot(2));
        g.Ticks(20);
        Assert.True(g.Count(hopper, Steel) == 2 && g.Slot(lathe, Blank).IsEmpty, "der Trichter wartet");

        g.Hand(Hot(3));
        g.Anna.UseBlock(lathe.Offset(1, 0, 0), sneak: true);
        g.Wait(() => g.LastChat == "Erst abkühlen lassen.", "von Hand");
        Assert.True(g.Slot(lathe, Blank).IsEmpty && g.Anna.Inventory[0] is { Count: 3, Data: > 0 }, "bleibt heiß in der Hand");

        g.Anna.UseBlock(mill);
        g.Wait(() => g.Anna.Container is { Kind: ContainerKind.MillingMachine }, "Fenster der Fräsmaschine");
        g.LastChat = "";
        g.Anna.ClickSlot(SlotArea.Inventory, 0, 2);
        g.Wait(() => g.LastChat == "Erst abkühlen lassen.", "mit Umschalt");
        g.LastChat = "";
        g.Anna.ClickSlot(SlotArea.Inventory, 0, 0);
        g.Anna.ClickSlot(SlotArea.Container, Blank, 0);
        g.Wait(() => g.LastChat == "Erst abkühlen lassen.", "am Mauszeiger");
        g.Anna.ClickSlot(SlotArea.Inventory, 0, 0);
        g.Wait(() => g.Anna.Inventory[0].Count == 3, "wieder im Gepäck");
        Assert.True(g.Slot(mill, Blank).IsEmpty, "nichts liegt in der Fräsmaschine");

        g.Wait(() => g.Slot(lathe, Blank) == S(Steel, 2) && g.Count(hopper, Steel) == 0, "kalt legt der Trichter sie ein", 60);
        g.Wait(() => g.Anna.Inventory[0] == S(Steel, 3), "auch im Gepäck ist es kalt", 60);
        g.Anna.UseBlock(lathe.Offset(1, 0, 0), sneak: true);
        g.Wait(() => g.Slot(lathe, Blank) == S(Steel, 5), "jetzt nimmt sie alle");
    }

    /// <summary>
    /// Das Programmfenster an der Welle: Es geht mit leerer Hand am Spindelstock und am Pressenkopf auf, sonst nirgends. Das Programm wählt man darin, was es nicht
    /// brauchen kann, kommt zurück, und Teile für genauere Maschinen nimmt es nicht an.
    /// </summary>
    [Test]
    public static void TheProgramWindowAtTheShaft()
    {
        using var g = new Game();
        var (lathe, press) = (g.At, g.At.Offset(3, 0, 0));
        g.Tool(MachineTool.Lathe, lathe, 0);
        g.Tool(MachineTool.CasePress, press, 0);
        g.Floor(lathe);
        g.Hand(ItemStack.Empty);
        g.Put(lathe, Blank, S(ItemIds.SteelRod, 3));
        g.Program(lathe, 2);
        g.Anna.UseBlock(lathe);
        g.Wait(() => g.Anna.Container is { Kind: ContainerKind.Lathe, Setting: 2 } c && c.Slots[Blank].Count == 3, "das Fenster der Drehbank");
        g.Wait(() => g.Anna.Container!.Info.StartsWith("Steht: die Welle dreht sich nicht"), "und warum sie steht");
        g.Anna.ContainerSetting(SettingKey.MachineProgram, 22); // Fräsmaschine
        g.Anna.ContainerSetting(SettingKey.MachineProgram, 11); // Hülsenpresse
        var finer = Machining.All.First(j => (j.Ops & MachiningOp.Turn) != 0 && j.Grade > MachiningGrade.Shaft);
        g.Anna.ContainerSetting(SettingKey.MachineProgram, finer.Id);
        g.Ticks(6);
        Assert.Equal(2, g.View(lathe).Job, $"weder Fräsen noch Pressen noch „{finer.Name}“");
        var rod = Machining.For(MachineTool.Lathe).Last(j => j.Blank == ItemIds.SteelRod);
        g.Anna.ContainerSetting(SettingKey.MachineProgram, rod.Id);
        g.Wait(() => g.Anna.Container is { } c && c.Setting == rod.Id && c.Slots[Blank].Count == 3, "ein anderes Teil aus derselben Stange");
        g.Anna.ContainerSetting(SettingKey.MachineProgram, 1);
        g.Wait(() => g.Slot(lathe, Blank).IsEmpty && g.Have(ItemIds.SteelRod) == 3, "ein Programm für Barren gibt die Stangen zurück");
        g.Wait(() => g.Anna.Container is { } c && c.Info.StartsWith("Leer"), "leer");

        g.Hand(S(ItemIds.SteelRod));
        g.Anna.CloseInventory();
        g.Wait(() => g.Anna.Container is null, "zu");
        g.Anna.UseBlock(lathe);
        g.Wait(() => g.Slot(lathe, Blank).Count == 1, "mit einem Rohling in der Hand legt derselbe Klick ein");
        Assert.True(g.Anna.Container is null, "ohne Fenster");
        g.Anna.UseBlock(press);
        g.Ticks(6);
        Assert.True(g.Anna.Container is null, "unten an der Presse nimmt man nur heraus");
        g.Anna.UseBlock(press.Offset(0, 1, 0));
        g.Wait(() => g.Anna.Container is { Kind: ContainerKind.CasePress } c && c.Pos == press, "oben am Kopf ihr Fenster");
        g.Anna.ContainerSetting(SettingKey.MachineProgram, 11);
        g.Wait(() => g.Anna.Container is { Setting: 11 } && g.View(press).Job == 11, "auch dort wählt man das Programm");
    }

    // ---------------- Hinstellen, Abbauen, Speichern ----------------

    [Test]
    public static void PlacedAndBrokenInOnePiece()
    {
        using var g = new Game();
        var at = g.At;
        g.Floor(at);
        foreach (var info in Machining.Tools)
        {
            var tool = info.Tool;
            g.Hand(S(MachineTools.Block(tool)));
            if (MachineTools.High(tool) == 2)
            {
                g.Set((at.Offset(0, 1, 0), BlockIds.Stone));
                g.Anna.RequestPlace(at);
                g.Wait(() => g.LastChat.Contains(info.Name) && g.LastChat.Contains("zwei freie Blöcke"), $"{info.Name}: es sagt, warum es nicht geht");
                g.Set((at.Offset(0, 1, 0), BlockIds.Air));
            }
            g.Anna.RequestPlace(at);
            var parts = Enumerable.Range(0, MachineTools.Parts(tool)).Select(p => MachineTools.PartPos(tool, at, 0, p)).ToArray();
            g.Wait(() => parts.Select((p, i) => MachineTools.IsPart(tool, 0, i, g.Block(p))).All(x => x), $"{info.Name} steht ganz");
            g.Wait(() => g.Anna.Inventory[0].IsEmpty, $"{info.Name}: verbraucht");
            var job = Machining.For(tool)[0];
            g.Put(at, Blank, S(job.Blank, 2));
            g.Put(at, Out, S(ItemIds.Bread, 1));
            int before = g.Have(job.Blank);
            g.Anna.RequestBreak(parts[^1]);
            g.Wait(() => parts.All(p => g.Block(p) == BlockIds.Air), $"{info.Name}: alles weg");
            g.Wait(() => g.Have(MachineTools.Block(tool)) == 1 && g.Have(job.Blank) == before + 2, $"{info.Name}: eine Maschine und ihr Inhalt");
            g.Ticks(10);
            Assert.Equal(1, g.Have(MachineTools.Block(tool)), $"{info.Name}: nicht zwei");
        }
    }

    [Test]
    public static void ProgramWorkAndRestSurviveARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos lathe, center;
            using (var g = new Game(dir))
            {
                lathe = g.Tool(MachineTool.Lathe, g.At, 1);
                center = g.Tool(MachineTool.MachiningCenter, g.At.Offset(3, 0, 0), 2);
                g.Server.SetContainerSettingForTest(lathe, 2, 0);
                g.Put(lathe, Blank, S(ItemIds.SteelRod, 4));
                g.Server.SetProgressForTest(lathe, 0.4);
                g.Server.SetContainerSettingForTest(center, 2, 80);
                g.Put(center, Blank, S(ItemIds.SteelRod, 2));
                g.Put(center, Out, S(ItemIds.Screws, 24));
                g.Put(center, Swarf, S(ItemIds.SwarfSteel, 3));
                g.Wait(() => g.View(lathe) is { State: ToolState.Works, Job: 2 } && g.View(center).Job == 2, "eingestellt");
            }
            using (var g = new Game(dir, lathe))
            {
                g.Wait(() => g.Block(lathe) == MachineTools.BlockFor(MachineTool.Lathe, 1, 0) && MachineTools.IsMain(g.Block(center)), "beide stehen noch");
                g.Wait(() => g.View(lathe) is { State: ToolState.Works, Job: 2 } && g.View(center).Job == 2, "Programme");
                Assert.True(Math.Abs(g.Server.ProgressForTest(lathe) - 0.4) < 1e-6 && g.Slot(lathe, Blank).Count == 4, "das angefangene Stück");
                Assert.True(g.Slot(center, Out) == S(ItemIds.Screws, 24) && g.Slot(center, Swarf) == S(ItemIds.SwarfSteel, 3), "Ablage");
                // der Rest vom Rohling zählt weiter: achtzig und vierzig Hundertstel sind eine ganze Stange, das zweite Stück kostet keine
                g.Battery(center.Offset(0, -1, 0));
                g.Wait(() => g.View(center).State == ToolState.Empty, "alle Stangen verbraucht", 60);
                Assert.Equal(24 + 3 * Machining.Job(2)!.Count, g.Slot(center, Out).Count, "aus zwei Stangen dreimal Schrauben");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
