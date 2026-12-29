using System.Net;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Walzwerk: Programme und Metalle, Beschicken von Hand und durch Maschinen, Kraft, Ablauf, Auswerfen, Steckenbleiben, Speichern.</summary>
public static class RollingTests
{
    private const int In = ContainerRules.MachineInSlot, Out = ContainerRules.MachineOutSlot;
    private static readonly ushort Copper = Metals.Ingot(Metal.Copper), Bronze = Metals.Ingot(Metal.Bronze), Iron = Metals.Ingot(Metal.Iron), Steel = Metals.Ingot(Metal.Steel);

    private static ItemStack Hot(ushort id, double t = 1200, int count = 1) => Heat.With(new ItemStack(id, count), t);

    // ---------------- Regeln ----------------

    [Test]
    public static void NumbersStay()
    {
        Assert.True(Rolling.Mill == BlockIds.RollingFrom && Rolling.MillTop == Rolling.Mill + 4 && Rolling.MillEnd == Rolling.Mill + 8, "Kennungen stehen in Spielständen");
        Assert.Equal(150, (int)ContainerKind.RollingMill, "Behälterart");
        Assert.True((int)RollProgram.Sheet == 0 && (int)RollProgram.Rail == 1 && (int)RollProgram.BoilerPlate == 2 && (int)RollProgram.Tube == 3 && (int)RollProgram.Rod == 4, "Programme stehen im Behälter");
        Assert.Equal(5, Rolling.Programs.Length, "fünf Programme");
        for (int f = 0; f < 4; f++)
        {
            ushort low = (ushort)(Rolling.Mill + f), top = (ushort)(Rolling.MillTop + f);
            Assert.True(Rolling.IsMill(low) && Rolling.IsMill(top) && Rolling.IsTop(top) && !Rolling.IsTop(low), $"Hälften {f}");
            Assert.True(Facings.Of(low) == f && Facings.Of(top) == f && Modern.ItemOf(low) == Rolling.Mill && Modern.ItemOf(top) == Rolling.Mill, $"Richtung und Gegenstand {f}");
            Assert.True(ContainerRules.KindOf(low) == ContainerKind.RollingMill && ContainerRules.KindOf(top) == ContainerKind.RollingMill, $"Behälter {f}");
            Assert.True(BlockRegistry.IsSolid(low) && BlockRegistry.IsSolid(top), $"fest {f}");
            // die Welle geht quer zum Walzgut durch die untere Hälfte
            int across = PowerNet.HammerShaftDir(low), along = PowerNet.FacingDir(f);
            Assert.True(across / 2 != along / 2, $"Welle quer {f}");
            for (int d = 0; d < 6; d++)
            {
                Assert.Equal(d / 2 == across / 2, PowerNet.HasPort(low, d), $"Anschluss {f}/{d}");
                Assert.True(!PowerNet.HasPort(top, d), $"oben keine Welle {f}/{d}");
            }
            Assert.True(Mechanics.IsMechanical(low) && !Mechanics.IsMechanical(top) && Mechanics.IsTicked(low), $"hängt an der Welle {f}");
        }
        Assert.True(Mechanics.Demand(Rolling.Mill) == 10 && Mechanics.SteamEnginePower == 24, "zehn Kraft von den vierundzwanzig einer Dampfmaschine");
    }

    [Test]
    public static void EachProgramWithEachMetal()
    {
        void Gives(RollProgram p, ushort bar, int bars, ushort output, int count)
        {
            var r = Rolling.RecipeFor(p, bar);
            Assert.True(r is not null && r.Input == bar && r.InputCount == bars && r.Output == output && r.OutputCount == count, $"{p} aus {ItemRegistry.Get(bar).Name}: {r}");
        }
        Gives(RollProgram.Sheet, Copper, 1, ItemIds.CopperPlate, 1);
        Gives(RollProgram.Sheet, Bronze, 1, Forging.Plate(Metal.Bronze), 1);
        Gives(RollProgram.Sheet, Iron, 1, ItemIds.IronPlate, 1);
        Gives(RollProgram.Sheet, Steel, 1, Forging.Plate(Metal.Steel), 1);
        ushort bismuth = Metals.Ingot(Metal.BismuthBronze);
        Gives(RollProgram.Sheet, bismuth, 1, Forging.Plate(Metal.BismuthBronze), 1);
        Gives(RollProgram.Sheet, ItemIds.StainlessIngot, 1, ItemIds.StainlessSheet, 1);
        foreach (ushort bar in (ushort[])[Iron, Steel])
        {
            Gives(RollProgram.Rail, bar, 1, ItemIds.RailProfile, 2);
            Gives(RollProgram.BoilerPlate, bar, 2, ItemIds.BoilerPlate, 1);
            Gives(RollProgram.Tube, bar, 1, ItemIds.SteelTube, 2);
        }
        foreach (var p in (RollProgram[])[RollProgram.Rail, RollProgram.BoilerPlate, RollProgram.Tube])
            Assert.True(Rolling.RecipeFor(p, Copper) is null && Rolling.RecipeFor(p, Bronze) is null && Rolling.RecipeFor(p, bismuth) is null && Rolling.RecipeFor(p, ItemIds.StainlessIngot) is null, $"{p} nur aus Eisen und Stahl");
        ushort tin = Metals.Ingot(Metal.Tin), gold = Metals.Ingot(Metal.Gold);
        Assert.True(Rolling.Programs.All(p => Rolling.RecipeFor(p, tin) is null && Rolling.RecipeFor(p, gold) is null && Rolling.RecipeFor(p, ItemIds.Bloom) is null), "sonst nichts");
        Gives(RollProgram.Sheet, ItemIds.BrassIngot, 1, ItemIds.BrassSheet, 1);
        Gives(RollProgram.Rod, Steel, 1, ItemIds.SteelRod, Rolling.RodsPerIngot);
        Assert.True(Rolling.RecipeFor(RollProgram.Rod, Iron) is null, "Stangen nur aus Stahl");
        Assert.Equal(14, Rolling.Recipes.Count, "alle Rezepte");
        // Der Lohn: Der Amboss braucht für dasselbe Blech zwei Barren
        Assert.True(Rolling.SheetMetals.All(m => Forging.For(Metals.Ingot(m)).Single(r => r.Output.Id == Forging.Plate(m)).Ingots == 2 * Rolling.SheetsPerIngot), "halb so viel Metall wie am Amboss");
    }

    [Test]
    public static void OnlyHotIngotsThatFitTheProgram()
    {
        RollFeed Feed(RollProgram p, ItemStack bar, ItemStack inside = default, ItemStack ready = default, double progress = 0) => Rolling.Feed(p, inside, ready, progress, bar);
        foreach (var m in Rolling.SheetMetals)
        {
            ushort bar = Metals.Ingot(m);
            double from = Forging.WorkableFrom(m);
            Assert.Equal(RollFeed.Lay, Feed(RollProgram.Sheet, Hot(bar, from + 1)), $"{m} gerade heiß genug");
            Assert.Equal(RollFeed.TooCold, Feed(RollProgram.Sheet, Hot(bar, from - 1)), $"{m} knapp zu kalt");
            Assert.Equal(RollFeed.TooCold, Feed(RollProgram.Sheet, new ItemStack(bar, 5)), $"{m} kalt");
        }
        Assert.Equal(RollFeed.WrongMetal, Feed(RollProgram.Rail, Hot(Copper, 800)), "keine Schiene aus Kupfer");
        Assert.Equal(RollFeed.WrongMetal, Feed(RollProgram.Sheet, Hot(Metals.Ingot(Metal.Tin), 200)), "kein Zinnblech");
        Assert.Equal(RollFeed.NoIngot, Feed(RollProgram.Sheet, Hot(ItemIds.Bloom)), "keine Luppe");
        Assert.Equal(RollFeed.NoIngot, Feed(RollProgram.Sheet, Hot(ItemIds.IronPlate)), "kein Blech");
        Assert.Equal(RollFeed.NoIngot, Feed(RollProgram.Sheet, ItemStack.Empty), "nichts");
        Assert.Equal(RollFeed.Busy, Feed(RollProgram.Sheet, Hot(Iron), Hot(Iron)), "ein Barren reicht fürs Blech");
        Assert.Equal(RollFeed.Lay, Feed(RollProgram.BoilerPlate, Hot(Iron), Hot(Iron)), "das Kesselblech braucht zwei");
        Assert.Equal(RollFeed.Busy, Feed(RollProgram.BoilerPlate, Hot(Steel), Hot(Iron)), "nicht Stahl auf Eisen");
        Assert.Equal(RollFeed.Busy, Feed(RollProgram.BoilerPlate, Hot(Iron), Hot(Iron, 1200, 2)), "keinen dritten");
        Assert.Equal(RollFeed.Busy, Feed(RollProgram.Sheet, Hot(Iron), default, Hot(ItemIds.IronPlate)), "Fertiges liegt noch darin");

        var two = Rolling.Lay(Hot(Iron, 1200), Hot(Iron, 1000));
        Assert.True(two.Count == 2 && Heat.Of(two) == 1100, $"zwei Barren gleichen sich aus ({two})");
        // ein kalter Barren im Kesselblech wird vom heißen mitgewärmt
        Assert.Equal(RollState.Waiting, Rolling.State(RollProgram.BoilerPlate, Hot(Iron), default), "wartet auf den zweiten");
        Assert.Equal(RollState.Works, Rolling.State(RollProgram.BoilerPlate, two, default), "beide da");
        Assert.Equal(RollState.TooCold, Rolling.State(RollProgram.Sheet, Hot(Iron, 700), default), "abgekühlt");
        Assert.Equal(RollState.Blocked, Rolling.State(RollProgram.Sheet, default, Hot(ItemIds.IronPlate)), "fertig");
        Assert.Equal(RollState.Empty, Rolling.State(RollProgram.Sheet, default, default), "leer");

        // Handrad: reihum, aber nicht mit einem angefangenen oder unpassenden Stück
        Assert.True(Rolling.Next(RollProgram.Sheet) == RollProgram.Rail && Rolling.Next(RollProgram.Tube) == RollProgram.Rod && Rolling.Next(RollProgram.Rod) == RollProgram.Sheet, "reihum");
        Assert.True(Rolling.MaySwitch(RollProgram.Rail, default, default, 0) && Rolling.MaySwitch(RollProgram.Tube, Hot(Iron), default, 0), "leer oder mit passendem Barren");
        Assert.True(!Rolling.MaySwitch(RollProgram.Rail, Hot(Copper), default, 0) && !Rolling.MaySwitch(RollProgram.Tube, two, default, 0)
                    && !Rolling.MaySwitch(RollProgram.Rail, Hot(Iron), default, 0.2) && !Rolling.MaySwitch(RollProgram.Rail, default, Hot(ItemIds.IronPlate), 0), "sonst nicht");
        Assert.True(Rolling.ProgramOf(-3) == RollProgram.Sheet && Rolling.ProgramOf(99) == RollProgram.Sheet && Rolling.ProgramOf(2) == RollProgram.BoilerPlate, "fremde Einstellung");
    }

    [Test]
    public static void ThePieceGetsFlatterAndLongerAndLeavesAtTheBack()
    {
        Assert.True(RollMotion.Passes % 2 == 1 && RollMotion.Way(0) == 1 && RollMotion.Way(RollMotion.Passes - 1) == 1, "vorn hinein, hinten heraus");
        Assert.Equal(8.0, RollMotion.Seconds, "acht Sekunden bei voller Kraft");
        foreach (var p in Rolling.Programs)
        {
            for (int k = 0; k < RollMotion.Passes; k++)
            {
                var (a, b) = (RollMotion.Shape(p, k), RollMotion.Shape(p, k + 1));
                Assert.True(b.High < a.High && b.Long > a.Long, $"{p}, Stich {k + 1}: flacher und länger");
                Assert.Equal(b.High, RollMotion.Gap(p, k), $"{p}, Stich {k + 1}: der Spalt gibt die Dicke");
                // am Ende eines Stichs liegt das Stück dort, wo der nächste anfängt
                var end = RollMotion.Piece(p, k, 1).After;
                var next = RollMotion.Piece(p, k + 1, 0);
                var start = k + 1 >= RollMotion.Passes ? next.After : next.Before;
                Assert.True(Math.Abs(end.From - start.From) < 1e-4 && Math.Abs(end.To - start.To) < 1e-4, $"{p}, Stich {k + 1}: kein Sprung ({end} → {start})");
                var half = RollMotion.Piece(p, k, 0.5f);
                Assert.True(RollMotion.Way(k) > 0 ? half.Before.To == 0 && half.After.From == 0 : half.Before.From == 0 && half.After.To == 0, $"{p}, Stich {k + 1}: beide Teile stoßen im Spalt zusammen");
            }
            Assert.True(RollMotion.Piece(p, RollMotion.Passes, 1).After.From > 0, $"{p}: hinten heraus");
        }
        // Der Ablauf läuft vorwärts und trifft die Stiche
        for (int k = 0; k <= RollMotion.Passes; k++) Assert.Equal(k, RollMotion.PassAt(RollMotion.StartOf(k)), $"Stich {k} beginnt");
        Assert.True(RollMotion.StartOf(RollMotion.Passes + 1) == 1, "Ende");
        (int Pass, float Set, float Through) last = default;
        for (double t = 0; t <= 1; t += 0.002)
        {
            var now = RollMotion.At(t);
            Assert.True(now.Pass > last.Pass || now.Pass == last.Pass && now.Through >= last.Through && now.Set >= last.Set, $"rückwärts bei {t:0.000}");
            Assert.True(now.Through == 0 || now.Set >= 1, $"erst zustellen, dann walzen ({t:0.000})");
            last = now;
        }
        var view = new RollView(RollProgram.Tube, RollState.Blocked, 5, 2, 61);
        Assert.Equal(view, RollView.Unpack(view.Pack()), "Stand übers Netz");
        Assert.Equal(view, Rolling.View([Rolling.Marker(view), ItemStack.Empty]), "Stand im gezeigten Stapel");
        Assert.Equal(default, Rolling.View(null), "ohne Meldung leer, Programm Blech");
    }

    [Test]
    public static void LineSaysWhatItDoes()
    {
        string Line(RollState s, double speed = 1, int pass = 0, int bars = 1, RollProgram p = RollProgram.BoilerPlate) => Rolling.Line(new RollView(p, s, pass, bars, 24), speed);
        Assert.Equal("Kesselblech · 1 von 2 Barren", Line(RollState.Waiting), "wartet");
        Assert.Equal("Schiene · leer", Line(RollState.Empty, p: RollProgram.Rail), "leer");
        Assert.Equal("Blech · Stich 3 von 5", Line(RollState.Works, pass: 2, p: RollProgram.Sheet), "walzt");
        Assert.Equal("Rohr · zu kalt (600 °C)", Line(RollState.TooCold, p: RollProgram.Tube), "kalt");
        Assert.True(Line(RollState.Blocked).Contains("dahinter ist kein Platz"), "blockiert");
        Assert.True(Line(RollState.Empty, 0).Contains($"braucht {Rolling.Demand} Kraft") && !Line(RollState.Empty).Contains("Kraft"), "ohne Kraft");
    }

    [Test]
    public static void RecipeNeedsNothingRolled()
    {
        var r = Recipes.All.Single(r => r.Output.Id == Rolling.Mill);
        Assert.True(r.Id is >= 2500 and < 2550, $"Rezeptnummer {r.Id}");
        // Kein Kreis: keine Zutat ist ein Walzprodukt, und das Blech darin gibt es auch vom Amboss
        ushort[] needs = r.Inputs.Where(i => i != 0).Distinct().ToArray();
        Assert.True(!needs.Intersect(RollingItems.Ids).Any() && needs.Contains(ItemIds.IronPlate), "ohne Walzprodukte baubar");
        Assert.True(Forging.For(Iron).Any(s => s.Output.Id == ItemIds.IronPlate), "Eisenblech vom Amboss");
        foreach (ushort n in needs)
            Assert.True(CraftBook.For(n).Any() || ItemCatalog.ProcessesFor(n).Any(p => p.Station != ContainerKind.RollingMill), $"{ItemRegistry.Get(n).Name} gibt es ohne Walzwerk");

        // Nachschlagewerk: jedes Programm mit jedem Metall
        var processes = ItemCatalog.Processes().Where(p => p.Station == ContainerKind.RollingMill).ToList();
        Assert.Equal(Rolling.Recipes.Count, processes.Count, "alle Programme im Lexikon");
        foreach (var roll in Rolling.Recipes)
        {
            var p = processes.Single(p => p.Input == roll.Input && p.Output == roll.Output);
            Assert.True(p.InputCount == roll.InputCount && p.OutputCount == roll.OutputCount && p.StationBlock == Rolling.Mill && !p.NeedsFire && p.Verb == "walzen" && p.StationName == "Walzwerk"
                        && p.Note.Contains(Rolling.Name(roll.Program)), $"{roll}");
        }
        foreach (ushort id in RollingItems.Ids) Assert.True(RollingItems.Help(id).Contains("Walzwerk") && ItemCatalog.ProcessesFor(id).Count() == 2, $"{ItemRegistry.Get(id).Name}: aus Eisen und aus Stahl");
        Assert.True(RollingItems.Help(Rolling.Mill).Contains($"{Rolling.Demand} Kraft"), "Kurztext");
    }

    [Test]
    public static void RolledPiecesGlowAndCoolAndThenStack()
    {
        foreach (ushort id in (ushort[])[.. RollingItems.Ids, .. Rolling.SheetMetals.Select(Forging.Plate)])
        {
            Assert.True(RollingItems.IsRolled(id) && Heat.CarriesHeat(id), $"{ItemRegistry.Get(id).Name} trägt Hitze");
            var s = Hot(id, 1100);
            var bar = Hot(Iron, 1100);
            Heat.Cool(ref s, 10);
            Heat.Cool(ref bar, 10);
            Assert.True(Heat.Of(s) < Heat.Of(bar) - 50, "dünnes Blech wird schneller kalt als ein Barren");
            for (int i = 0; i < 60; i++) Heat.Cool(ref s, 5);
            Assert.Equal(new ItemStack(id, 1), s, "ganz kalt ist es ein gewöhnliches Stück");
        }
        Assert.True(!RollingItems.IsRolled(Iron) && !RollingItems.IsRolled(Forging.Plate(Metal.Tin)), "sonst nichts");

        ItemStack[] slots = [new(ItemIds.IronPlate, 3), Hot(ItemIds.IronPlate, 400), new(ItemIds.IronPlate, 1), new(ItemIds.RailProfile, 2), ItemStack.Empty, new(ItemIds.RailProfile, 2), new(ItemIds.Stick, 1), new(ItemIds.Stick, 1)];
        RollingItems.StackCooled(slots.Length, i => ref slots[i], (_, _) => 5);
        Assert.True(slots[0].Count == 4 && slots[2].IsEmpty && slots[1] == Hot(ItemIds.IronPlate, 400), "Kaltes rückt zusammen, Glühendes bleibt");
        Assert.True(slots[3].Count == 4 && slots[5].IsEmpty && slots[6].Count == 1 && slots[7].Count == 1, "nur Walzgut");
        slots = [new(ItemIds.IronPlate, 4), new(ItemIds.IronPlate, 3), new(ItemIds.IronPlate, 1)];
        RollingItems.StackCooled(slots.Length, i => ref slots[i], (_, _) => 5, keep: 2);
        Assert.True(slots[0].Count == 5 && slots[1].Count == 2 && slots[2].Count == 1, "bis das Feld voll ist, und die Hand bleibt");
    }

    [Test]
    public static void SoundsOfTheMill()
    {
        Assert.True(Sounds.Machine(Rolling.Mill) == Sound.LoopRolls && Sounds.Machine(Rolling.MillTop) == Sound.None, "Dauerlauf nur aus der unteren Hälfte");
        Assert.True(Sounds.Info(Sound.LoopRolls).Loop && !Sounds.Info(Sound.RollPass).Loop && Sounds.Info(Sound.RollPass).Variants > 1, "Stich ist ein einzelner Klang");
        Assert.True(Synth.Render(Sound.RollPass, 0).Length > Synth.Render(Sound.RollCold, 0).Length, "ein Stich dauert");
    }

    // ---------------- Im Spiel ----------------

    /// <summary>Server mit Anna, hoch über dem Start. Alles brennt, walzt und kühlt zehnmal so schnell.</summary>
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
            Wait(() => Anna.World.HasChunk(At.Chunk) && Anna.World.HasChunk(At.Offset(9, 3, 4).Chunk) && Anna.World.HasChunk(At.Offset(-3, -4, -4).Chunk), "geladen");
        }

        public void Pump() => Anna.Poll(e => { if (e is ClientEvent.Chat c) LastChat = c.Text; });

        public void Wait(Func<bool> condition, string what, double seconds = 12)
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

        /// <summary>Anna steht dort und schaut in diese Richtung (0 Norden, 1 Osten, 2 Süden, 3 Westen).</summary>
        public void Stand(Vec3d at, int look)
        {
            Anna.SendChat(FormattableString.Invariant($"/tp {at.X} {at.Y} {at.Z}"));
            Wait(() => Server.PositionForTest("Anna") is { } p && (p - at).Length < 0.6, "Anna steht da");
            var yaw = Enumerable.Range(0, 4).Select(i => (float)(i * Math.PI / 2)).First(y => Doors.FacingFromYaw(y) == look);
            Anna.SendMove(at, yaw, 0);
            Ticks(4);
        }

        public ItemStack Slot(BlockPos at, int slot) => Server.ContainerSlotsForTest(at) is { Length: > 0 } s ? s[slot] : ItemStack.Empty;

        public int Count(BlockPos at, ushort id) => Server.ContainerSlotsForTest(at).Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count);

        public int Have(ushort id) => Anna.Inventory.CountOf(id) + Server.LooseItemCount(id);

        public RollView View(BlockPos mill) => Rolling.View(Anna.Displays.GetValueOrDefault(mill));

        /// <summary>Ein Walzwerk mit Boden davor; <paramref name="facing"/>: wohin es auswirft.</summary>
        public BlockPos Mill(BlockPos foot, int facing)
        {
            Set((foot, (ushort)(Rolling.Mill + facing)), (foot.Offset(0, 1, 0), (ushort)(Rolling.MillTop + facing)));
            return foot;
        }

        /// <summary>Boden, auf dem Anna vor dem Walzwerk steht (es wirft nach Süden aus, sie steht im Norden).</summary>
        public void Floor(BlockPos foot)
        {
            for (int x = -1; x <= 1; x++)
                for (int z = -3; z <= 3; z++) Server.SetBlocks((foot.Offset(x, -1, z), BlockIds.Planks));
            Stand(new Vec3d(foot.X + 0.5, foot.Y, foot.Z - 1.5), 2);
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

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    /// <summary>Truhe mit kalten Barren → Greifer → Esse → Greifer → Walzwerk → Band → Truhe voller Blech, ohne einen Handgriff.</summary>
    [Test]
    public static void ColdIngotsBecomeSheetWithoutAHand()
    {
        using var g = new Game();
        var o = g.At;
        BlockPos from = o, forge = o.Offset(2, 0, 0), mill = o.Offset(4, 0, 0), roller = o.Offset(5, 0, 0), to = o.Offset(7, 0, 0);
        ushort east = (ushort)(BlockIds.Grabber + 1);
        g.Engine(o.Offset(-1, 1, 0));
        g.Server.SetBlocks((from, BlockIds.Chest), (o.Offset(1, 0, 0), east), (forge, BlockIds.Forge), (o.Offset(3, 0, 0), east),
            (roller, (ushort)(BlockIds.BeltRoller + 1)), (o.Offset(6, 0, 0), (ushort)(BlockIds.Conveyor + 1)), (to, BlockIds.Chest),
            // eine Welle über der Straße, über jedem Greifer ein Verteiler, vom zweiten hinunter zum Walzwerk und weiter zur Bandrolle
            (o.Offset(0, 1, 0), BlockIds.Axle), (o.Offset(1, 1, 0), BlockIds.Distributor), (o.Offset(2, 1, 0), BlockIds.Axle), (o.Offset(3, 1, 0), BlockIds.Distributor),
            (o.Offset(3, 1, 1), PowerNet.Gear(3, 5)), (o.Offset(3, 0, 1), PowerNet.Gear(0, 2)), (o.Offset(4, 0, 1), BlockIds.Distributor), (o.Offset(5, 0, 1), PowerNet.Gear(1, 5)));
        g.Mill(mill, 1);
        g.Wait(() => g.Server.PowerAt(mill).Supply == Mechanics.SteamEnginePower && g.Server.PowerAt(roller).Ratio >= 1 && g.Server.PowerAt(o.Offset(1, 0, 0)).Ratio >= 1, "Kraft an der ganzen Straße");
        double idle = g.Server.PowerAt(mill).Demand;
        Assert.True(idle < Rolling.Demand, $"leer läuft das Walzwerk ohne Bedarf ({idle})");

        g.Server.PutInContainerForTest(forge, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 60));
        g.Server.LightForTest(forge);
        g.Server.PutInContainerForTest(from, 0, new ItemStack(Iron, 4));
        g.Wait(() => g.View(mill) is { State: RollState.Works } v && v.Temperature >= Forging.WorkableFrom(Metal.Iron), "der erste Barren wird glühend gewalzt", 60);
        g.Wait(() => g.Server.PowerAt(mill).Demand > idle + Rolling.Demand - 0.01, "dabei zieht es zehn Kraft", 60);
        g.Wait(() => g.View(mill).Pass >= 2, "Stich für Stich");
        g.Wait(() => g.Count(to, ItemIds.IronPlate) == 4, "vier Bleche in der Truhe", 120);
        Assert.True(g.Count(from, Iron) == 0 && g.Count(forge, Iron) == 0 && g.Slot(mill, In).IsEmpty && g.Slot(mill, Out).IsEmpty
                    && g.Server.LooseItemCount(Iron) == 0 && g.Server.LooseItemCount(ItemIds.IronPlate) == 0, "nichts übrig, nichts verdoppelt");
        g.Wait(() => g.Server.ContainerSlotsForTest(to).Count(s => !s.IsEmpty) == 1, "abgekühlt liegen sie auf einem Stapel", 60);
        g.Wait(() => g.View(mill).State == RollState.Empty, "leer");
    }

    /// <summary>Trichter oben hinein, Trichter hinten heraus: das Kesselblech wartet auf den zweiten Barren; ein Wasserrad allein ist zu schwach und walzt langsamer.</summary>
    [Test]
    public static void HoppersAndAWeakWaterWheel()
    {
        using var g = new Game();
        var wheel = g.At;
        var mill = wheel.Offset(2, 0, 0);
        MechanicsTests.Stream(g.Server, wheel);
        g.Server.SetBlocks((wheel.Offset(1, 0, 0), BlockIds.Axle));
        g.Mill(mill, 2);
        BlockPos above = mill.Offset(0, 2, 0), behind = mill.Offset(0, 0, 1);
        g.Set((above, BlockIds.Hopper), (behind, BlockIds.Chest));
        g.Server.SetContainerSettingForTest(mill, (int)RollProgram.BoilerPlate, 0);
        g.Wait(() => g.Server.PowerAt(mill).Supply == Rotors.SmallWaterMax, "das Wasserrad dreht", 30);

        g.Server.PutInContainerForTest(above, 0, new ItemStack(Steel, 1));
        g.Ticks(40);
        Assert.True(g.Slot(mill, In).IsEmpty && g.Count(above, Steel) == 1, "ein kalter Barren bleibt im Trichter");
        g.Server.PutInContainerForTest(above, 0, Hot(Steel, 1400));
        g.Wait(() => g.View(mill) is { State: RollState.Waiting, Bars: 1 }, "ein Barren wartet auf den zweiten");
        Assert.True(g.Server.PowerAt(mill).Demand < 1, "wartend braucht es nichts, nur die Achsen haben Widerstand");
        g.Server.PutInContainerForTest(above, 0, Hot(Steel, 1400, 2));
        g.Wait(() => g.View(mill).State == RollState.Works, "jetzt walzt es");
        g.Wait(() => g.Server.PowerAt(mill) is var p && Math.Abs(p.Ratio - Rotors.SmallWaterMax / (double)Rolling.Demand) < 0.01, "mit sechs von zehn Kraft");
        g.Wait(() => Math.Abs(g.Anna.WorksRate(mill) - 0.6) < 0.05, "und alle wissen es");
        g.Wait(() => g.Count(behind, ItemIds.BoilerPlate) == 1, "langsamer, aber fertig", 30);
        Assert.Equal(1, g.Count(mill, Steel) + g.Count(above, Steel), "ein Barren blieb übrig");
    }

    /// <summary>Von Hand: vorn hineinlegen, umstellen am Handrad, Kaltes wird abgewiesen; ohne Kraft kühlt das Stück ab und lässt sich herausnehmen.</summary>
    [Test]
    public static void ByHandStuckAndTakenOut()
    {
        using var g = new Game();
        var mill = g.At;
        var top = mill.Offset(0, 1, 0);
        g.Floor(mill);
        g.Mill(mill, 2);
        g.Wait(() => g.Anna.Displays.ContainsKey(mill), "gemeldet");

        g.Hand(new ItemStack(Iron, 3));
        g.Anna.UseBlock(mill);
        g.Wait(() => g.LastChat.Contains("Zu kalt"), "ein kalter Barren wird abgewiesen");
        Assert.True(g.Slot(mill, In).IsEmpty && g.Anna.Inventory[0].Count == 3 && g.Anna.Container is null, "er bleibt in der Hand, kein Fenster geht auf");
        g.Hand(new ItemStack(ItemIds.Stick, 1));
        g.Anna.UseBlock(mill);
        g.Wait(() => g.LastChat.Contains("nur glühende Barren"), "ein Stock auch");

        // Handrad: oben mit leerer Hand
        g.Hand(ItemStack.Empty);
        g.Anna.UseBlock(top);
        g.Wait(() => g.View(mill).Program == RollProgram.Rail, "Schiene");
        g.Server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange
        g.Hand(Hot(Copper, 900));
        g.Anna.UseBlock(mill);
        g.Wait(() => g.LastChat.Contains("Schiene gibt es nicht aus"), "keine Kupferschiene");

        g.Hand(Hot(Iron, 1500, 2));
        g.Anna.UseBlock(mill);
        g.Wait(() => g.Slot(mill, In).Count == 1 && g.Anna.Inventory[0].Count == 1, "ein Barren liegt vor den Walzen, einer bleibt in der Hand");
        g.Anna.UseBlock(mill);
        g.Wait(() => g.LastChat.Contains("liegt schon etwas"), "der zweite muss warten");
        g.Hand(ItemStack.Empty);
        Assert.Equal(RollState.Works, g.View(mill).State, "bereit, aber ohne Welle geht nichts voran");
        g.Wait(() => g.View(mill).State == RollState.TooCold, "ohne Kraft kühlt es ab", 40);
        Assert.True(g.Slot(mill, In).Count == 1 && g.Server.ProgressForTest(mill) == 0, "und bleibt liegen");
        g.Anna.UseBlock(top);
        g.Wait(() => g.View(mill).Program == RollProgram.BoilerPlate, "Kesselblech ginge auch");
        g.Anna.UseBlock(mill);
        g.Wait(() => g.Anna.Inventory[0].Id == Iron && g.Slot(mill, In).IsEmpty, "mit leerer Hand herausgenommen");

        // Ein angefangenes Stück verstellt das Handrad nicht
        g.Hand(Hot(Iron, 1500));
        g.Anna.UseBlock(mill);
        g.Wait(() => g.Slot(mill, In).Count == 1, "wieder eingelegt");
        g.Server.SetProgressForTest(mill, 0.3);
        g.Hand(ItemStack.Empty);
        g.Anna.UseBlock(top);
        g.Wait(() => g.LastChat.Contains("Erst das Stück"), "erst herausnehmen");
        Assert.Equal(RollProgram.BoilerPlate, g.View(mill).Program, "Programm unverändert");

        // Ohne Zange fällt Glühendes hin, auch das aus dem Walzwerk; mit der Zange in der Haupthand kommt es in die andere
        g.Set((mill.Offset(0, 0, 1), BlockIds.Stone)); // sonst wirft es das Fertige mit dem nächsten Takt hinten aus, ehe Anna zugreift
        g.Server.SetOffHandForTest("Anna", ItemStack.Empty);
        g.Server.PutInContainerForTest(mill, In, ItemStack.Empty);
        g.Server.PutInContainerForTest(mill, Out, Hot(ItemIds.RailProfile, 1000, 2));
        g.Wait(() => g.View(mill).State == RollState.Blocked, "das Fertige wartet vor der Wand");
        g.LastChat = "";
        g.Anna.UseBlock(mill);
        g.Wait(() => g.Slot(mill, Out).IsEmpty && g.Server.LyingForTest().Where(x => x.Item.Id == ItemIds.RailProfile).Sum(x => x.Item.Count) == 2, "mit bloßen Händen genommen und fallen gelassen");
        g.Wait(() => g.LastChat.Contains("Heiß! Du brauchst eine Zange."), "gesagt");
        Assert.Equal(2, g.Have(ItemIds.RailProfile), "nichts ging verloren, nichts wurde mehr");
        g.Server.ClearLyingForTest();
        g.Server.PutInContainerForTest(mill, Out, Hot(ItemIds.RailProfile, 1000, 2));
        g.Hand(new ItemStack(ItemIds.WoodTongs, 1));
        g.Anna.UseBlock(mill);
        g.Wait(() => g.Anna.OffHand is { Count: 2 } rails && rails.Id == ItemIds.RailProfile && g.Anna.Inventory[0].Id == ItemIds.WoodTongs, "mit der Zange herausgenommen, in die Nebenhand");
    }

    /// <summary>Hinten: freier Platz, eine Wand, dann wieder frei. Fertiges fällt vom Rollgang oder wartet zwischen den Walzen.</summary>
    [Test]
    public static void FallsOutTheBackOrWaitsForRoom()
    {
        using var g = new Game();
        var o = g.At;
        var mill = o.Offset(2, 0, 0);
        var behind = mill.Offset(0, 0, 1);
        g.Floor(mill);
        g.Set((o.Offset(1, 0, 0), BlockIds.Axle));
        g.Mill(mill, 2);
        g.Engine(o);
        g.Server.SetContainerSettingForTest(mill, (int)RollProgram.Tube, 0);
        g.Wait(() => g.Server.PowerAt(mill).Ratio >= 1, "Kraft");
        g.Stand(new Vec3d(mill.X + 0.5, mill.Y, mill.Z - 2.5), 2);
        g.Server.PutInContainerForTest(mill, In, Hot(Iron, 1500));
        g.Wait(() => g.Server.LooseItemCount(ItemIds.SteelTube) > 0, "zwei Rohre fallen hinten heraus");
        g.Ticks(20);
        var at = g.Server.LooseItemPositions(ItemIds.SteelTube)[0];
        Assert.True(at.Z > mill.Z + 1 && at.Z < mill.Z + 3.2 && Math.Abs(at.X - mill.X - 0.5) < 0.5, $"hinter dem Walzwerk ({at})");
        Assert.Equal(2, g.Have(ItemIds.SteelTube), "zwei Rohre aus einem Barren");

        g.Set((behind, BlockIds.Stone));
        g.Server.PutInContainerForTest(mill, In, Hot(Iron, 1500));
        g.Wait(() => g.View(mill).State == RollState.Blocked, "vor der Wand wartet das Fertige");
        Assert.True(g.Slot(mill, Out) is { Count: 2 } s && s.Id == ItemIds.SteelTube && Heat.Of(s) > 500, "zwei glühende Rohre zwischen den Walzen");
        g.Ticks(30);
        Assert.True(g.Slot(mill, Out).Count == 2 && g.Server.PowerAt(mill).Demand < 1, "es wartet ohne Bedarf");
        g.Set((behind, BlockIds.Air));
        g.Wait(() => g.Slot(mill, Out).IsEmpty && g.Have(ItemIds.SteelTube) == 4, "ist wieder frei, kommen sie heraus");

        // Abbauen: eine Hälfte nimmt die andere mit, der Barren fällt heraus
        g.Server.PutInContainerForTest(mill, In, Hot(Copper, 600));
        g.Anna.RequestBreak(mill.Offset(0, 1, 0));
        g.Wait(() => g.Block(mill) == BlockIds.Air && g.Block(mill.Offset(0, 1, 0)) == BlockIds.Air, "beide Hälften weg");
        g.Ticks(20);
        Assert.True(g.Have(Rolling.Mill) == 1 && g.Have(Copper) == 1, $"ein Walzwerk, ein Barren ({g.Have(Rolling.Mill)}, {g.Have(Copper)})");
    }

    [Test]
    public static void PlacingTurnsItToTheShaft()
    {
        using var g = new Game();
        var foot = g.At;
        g.Floor(foot);
        g.Stand(new Vec3d(foot.X + 0.5, foot.Y, foot.Z - 1.5), 2);
        g.Set((foot.Offset(0, 1, 0), BlockIds.Stone));
        g.Hand(new ItemStack(Rolling.Mill, 1));
        g.Anna.RequestPlace(foot);
        g.Wait(() => g.LastChat.Contains("zwei freie Blöcke"), "es sagt, warum es nicht geht");
        g.Set((foot.Offset(0, 1, 0), BlockIds.Air));
        g.Anna.RequestPlace(foot);
        g.Wait(() => g.Block(foot) == Rolling.Mill + 2 && g.Block(foot.Offset(0, 1, 0)) == Rolling.MillTop + 2, "man steht vorn, hinten kommt es heraus");
        Assert.True(g.Anna.Inventory[0].IsEmpty, "verbraucht");
        Assert.Equal(foot.Offset(0, 0, 1), Rolling.Outlet(foot, g.Block(foot)), "Ausgabe");
        Assert.Equal("Wirft nach Süden aus", Rolling.Info(g.Anna.World, foot, g.Block(foot)), "beim Anschauen");

        // Liegt vorn und hinten eine Welle, dreht es sich quer zu ihr
        var other = foot.Offset(0, 5, 0);
        g.Set((other.Offset(0, 0, 1), BlockIds.AxleZ));
        Assert.Equal((ushort)(Rolling.Mill + 3), Rolling.MillFor(g.Anna.World, other, 2), "zur Welle gedreht");
        g.Set((other.Offset(0, 0, 1), BlockIds.Axle));
        Assert.Equal((ushort)(Rolling.Mill + 2), Rolling.MillFor(g.Anna.World, other, 2), "diese Welle endet nicht hier");
    }

    // ---------------- Aussehen ----------------

    /// <summary>Umriss eines Quaders samt seiner Drehung.</summary>
    private static (float X0, float Y0, float Z0, float X1, float Y1, float Z1) Extent(ModelBox b)
    {
        var mesh = new MeshData();
        Models.Emit(mesh, [b], 0, 0, 0, 1, 0);
        var v = Enumerable.Range(0, mesh.Positions.Count / 3).Select(i => (X: mesh.Positions[i * 3] * 16, Y: mesh.Positions[i * 3 + 1] * 16, Z: mesh.Positions[i * 3 + 2] * 16)).ToList();
        return (v.Min(q => q.X), v.Min(q => q.Y), v.Min(q => q.Z), v.Max(q => q.X), v.Max(q => q.Y), v.Max(q => q.Z));
    }

    [Test]
    public static void ThePieceFitsBetweenTheRollers()
    {
        foreach (var program in Rolling.Programs)
        for (int pass = 0; pass <= RollMotion.Passes; pass++)
        for (int k = 0; k <= 10; k++)
        {
            string at = $"{program}, Stich {pass}, {k}/10";
            var boxes = Models.MillPiece(program, pass, k / 10f, 2);
            Assert.True(boxes.Count is > 0 and <= 6, at + $": {boxes.Count} Quader, das Spiel hält sechs bereit");
            Assert.True(boxes.All(b => b.X1 > b.X0 && b.Y1 > b.Y0 && b.Z1 > b.Z0), at + ": kein Quader ohne Dicke");
            Assert.True(boxes.All(b => b.X0 >= -4.6f && b.X1 <= 4.6f), at + ": passt zwischen die Ständer");
            Assert.True(boxes.Min(b => b.Y0) >= Models.MillLine - 0.05f, at + ": liegt auf dem Rollgang, nicht darin");
            float gap = RollMotion.Gap(program, pass);
            // was schon hindurch ist, ist höchstens so hoch wie der Spalt
            if (pass < RollMotion.Passes && k is > 0)
                Assert.True(boxes.Where(b => RollMotion.Way(pass) * (b.Z0 + b.Z1) > 0).All(b => b.Y1 <= Models.MillLine + gap + 0.05f), at + ": hinter den Walzen nicht dicker als der Spalt");
        }
        foreach (var program in Rolling.Programs)
        {
            var held = Models.MillPiece(program, RollMotion.Passes, RollMotion.Held(program), 2);
            Assert.True(held.Count > 0 && held.Max(b => b.Z1) <= 8, $"{program}: Wartendes steckt nicht in der Wand dahinter");
            float length = 0, high = float.MaxValue;
            for (int pass = 0; pass < RollMotion.Passes; pass++)
            {
                var boxes = Models.MillPiece(program, pass, 1, 2);
                float l = boxes.Max(b => b.Z1) - boxes.Min(b => b.Z0), h = boxes.Max(b => b.Y1) - Models.MillLine;
                Assert.True(l > length && h < high, $"{program}: jeder Stich macht es länger und flacher ({l} / {h})");
                (length, high) = (l, h);
            }
        }
    }

    [Test]
    public static void MovingPartsStayInsideTheTwoBlocks()
    {
        Assert.True(Enum.GetValues<MillMove>().All(m => Models.MillParts.Any(p => p.Move == m)), "jede Bewegung hat ihr Teil");
        foreach (var part in Models.MillParts)
        foreach (float gap in (float[])[0.7f, Models.MillOpen])
        for (int step = 0; step < 6; step++)
        {
            var (at, rx, ry) = Models.MillPlace(part, new MillPose(step * 0.35f, gap, step * 0.35f, step % 3 - 1, step % 4));
            Assert.True(rx == 0 || ry == 0, $"{part.Move} dreht um eine Achse");
            // Was sich um die Welle dreht, darf in jeder Stellung nur im eigenen Block kreisen
            foreach (var b in part.Boxes)
            {
                var e = Extent(b);
                float reachY = rx != 0 ? MathF.Max(MathF.Abs(e.Y0), MathF.Abs(e.Y1)) : 0, reachZ = rx != 0 ? MathF.Max(MathF.Abs(e.Z0), MathF.Abs(e.Z1)) : 0;
                float x0 = at.X + e.X0, x1 = at.X + e.X1, y0 = at.Y + (rx != 0 ? -reachY : e.Y0), y1 = at.Y + (rx != 0 ? reachY : e.Y1), z0 = at.Z + (rx != 0 ? -reachZ : e.Z0), z1 = at.Z + (rx != 0 ? reachZ : e.Z1);
                Assert.True(x0 >= -8.05f && x1 <= 8.05f && y0 >= -8.05f && y1 <= 24.05f && z0 >= -8.05f && z1 <= 8.05f, $"{part.Move} bei Spalt {gap}: {x0:0.0}..{x1:0.0} / {y0:0.0}..{y1:0.0} / {z0:0.0}..{z1:0.0}");
            }
        }
    }

    [Test]
    public static void ProgramPieceAndProgressSurviveARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos mill, empty;
            using (var g = new Game(dir))
            {
                mill = g.Mill(g.At, 2);
                empty = g.Mill(g.At.Offset(3, 0, 0), 1);
                g.Server.SetContainerSettingForTest(mill, (int)RollProgram.BoilerPlate, 0);
                g.Server.SetContainerSettingForTest(empty, (int)RollProgram.Tube, 0);
                g.Server.PutInContainerForTest(mill, In, Hot(Steel, 1500, 2));
                g.Server.SetProgressForTest(mill, RollMotion.StartOf(3) + 0.01);
                g.Wait(() => g.View(mill) is { State: RollState.Works, Pass: 3, Bars: 2 }, "mitten im vierten Stich");
            }
            using (var g = new Game(dir, mill))
            {
                g.Wait(() => g.Block(mill) == Rolling.Mill + 2 && g.Block(mill.Offset(0, 1, 0)) == Rolling.MillTop + 2 && g.Block(empty) == Rolling.Mill + 1, "beide stehen noch");
                g.Wait(() => g.View(mill) is { Program: RollProgram.BoilerPlate, Pass: 3, Bars: 2 } && g.View(empty).Program == RollProgram.Tube, "Programm, Stück und Stich sind gespeichert");
                Assert.True(Math.Abs(g.Server.ProgressForTest(mill) - RollMotion.StartOf(3) - 0.01) < 1e-6, "der Fortschritt auch");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
