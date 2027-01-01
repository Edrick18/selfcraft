using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Kochherde je Epoche: die Leiter (je Stufe eine Fähigkeit), Kennungen, Rezepte, Felder und Speichern; am Server Anzünden, Kochen,
/// Schöpfen, Wetter, Wärme im Haus, Bratenwender und Dampfherd, Neustart, alte Spielstände und dass nichts verloren geht oder sich
/// verdoppelt.
/// </summary>
public static class StoveTests
{
    [Test]
    public static void TableBlocksAndRecipes()
    {
        var ids = new List<int>();
        foreach (var kind in Stoves.Kinds)
        {
            for (int n = 0; n < kind.Variants; n++)
            {
                ushort id = (ushort)(kind.First + n);
                ids.Add(id);
                bool lit = n >= kind.Variants / 2;
                int facing = n % (kind.Variants / 2);
                var def = BlockRegistry.Get(id);
                Assert.True(Stoves.Of(id) == kind && Stoves.Make(kind, lit, facing) == id && Stoves.IsLit(id) == lit, $"{kind.Name} {n}: Tabelle");
                Assert.True(Stoves.Cold(id) == Stoves.Make(kind, false, facing) && Stoves.Lit(id) == Stoves.Make(kind, true, facing), $"{kind.Name} {n}: kalt und brennend");
                Assert.True(Facings.Has(id) == kind.Faced && Facings.Of(id) == facing && (!kind.Faced || Facings.Make(Facings.Base(id), facing) == id), $"{kind.Name} {n}: Richtung");
                Assert.True(def.Drop == kind.First && def.NeedsSupport && def.Interactable && (def.LightEmission > 0) == (lit && kind.HasFire), $"{kind.Name} {n}: Block");
                Assert.True(ContainerRules.KindOf(id) == ContainerKind.Stove, $"{kind.Name} {n}: Behälter");
                Assert.Equal(n == 0, ItemCatalog.Listed.Any(d => d.Id == id), $"{kind.Name} {n}: im Verzeichnis");
                var boxes = Models.Block(id);
                Assert.True(boxes is { Count: > 0 } && boxes.All(b => b.X0 >= -0.01 && b.X1 <= 16.01 && b.Y0 >= -0.01 && b.Y1 <= 16.01 && b.Z0 >= -0.01 && b.Z1 <= 16.01),
                    $"{kind.Name} {n}: Modell bleibt im Block");
            }
            var icon = TextureAtlas.BuildGridRgba(BlockRegistry.Get(kind.First).ItemTile);
            Assert.True(Enumerable.Range(0, icon.Length / 4).Count(i => icon[i * 4 + 3] >= 128) > 15, $"{kind.Name}: Symbol");
            Assert.True(Models.Item(kind.First).VertexCount > 0 && ItemCatalog.Source(kind.First).Contains("Rechtsklick"), $"{kind.Name}: Gegenstand mit Erklärung");
            var recipes = Recipes.All.Where(r => r.Output.Id == kind.First).ToArray();
            // der Elektroherd steht bei den Rezepten der Epoche Strom, der Induktionsherd beim Paket Epochs
            Assert.True(recipes.Length == 1 && recipes[0].Id == (kind.Key == Stoves.InductionKey ? 50022 : kind.Electric ? 1219 : 771 + 2 * kind.Index) && recipes[0].Inputs.All(ItemRegistry.Exists)
                && Enumerable.Range(0, recipes[0].Inputs.Length).All(i => recipes[0].Amount(i) <= ItemRegistry.MaxStack(recipes[0].Inputs[i])), $"{kind.Name}: Rezept");
        }
        Recipes.CheckDistinct();
        // die ersten fünf lückenlos in der ersten Reihe, der Elektroherd lückenlos bei den Strom-Blöcken in der zweiten
        Assert.True(ids.SequenceEqual(Enumerable.Range(BlockIds.StoveFrom, BlockIds.StoveEnd - BlockIds.StoveFrom).Concat(Enumerable.Range(BlockIds.ElectricStove, 8)).Concat(Enumerable.Range(Selfcraft.Core.Content.EpochIds.Induction, 8)))
            && BlockIds.StoveEnd <= ItemIds.FirstItem, "die Herd-Kennungen sind lückenlos");

        // Die Leiter: je Epoche ein Herd, jeder behält, was der vorige kann
        Assert.True(Stoves.Kinds.Select(k => k.Epoch).SequenceEqual([1, 2, 3, 4, 5, 6, 7]), "sieben Stufen");
        Assert.True(Stoves.Kinds.All(k => k.FuelLasts == 2 && k.Servings == 6 && k.CookSpeed == (k.Key == Stoves.InductionKey ? 2 : 1)), "gleiches Tempo bis auf den Induktionsherd, Brennstoff doppelt so lang");
        Assert.True(Stoves.Kinds.Select(k => k.Pots).SequenceEqual([1, 2, 2, 2, 2, 2, 2]), "zwei Töpfe ab Bronze");
        Assert.True(Stoves.Kinds.Select(k => k.Closed).SequenceEqual([false, false, true, true, true, true, true]), "geschlossen ab Eisen");
        Assert.True(Stoves.Kinds.Select(k => k.HeatsHouse).SequenceEqual([false, false, true, true, true, true, true]), "Haus ab Eisen");
        Assert.True(Stoves.Kinds.Select(k => k.Automatic).SequenceEqual([false, false, false, true, true, true, true]), "von allein ab Mechanik");
        Assert.True(Stoves.Kinds.Select(k => k.NeedsShaft).SequenceEqual([false, false, false, true, false, false, false]), "Welle nur am Bratenwender");
        Assert.True(Stoves.Kinds.Select(k => k.Steam).SequenceEqual([false, false, false, false, true, false, false]), "Dampf in der Industrie");
        Assert.True(Stoves.Kinds.Select(k => k.Electric).SequenceEqual([false, false, false, false, false, true, true]), "Strom zuletzt");
        Assert.True(Stoves.Kinds.All(k => k.HasFire == (k.Epoch <= 4)), "eigenes Feuer bis zur Mechanik");

        var jack = Stove("jack_range");
        Assert.True(PowerNet.Ports(jack) == (1 << 5 | 1 << 0 | 1 << 1) && Mechanics.IsMechanical(jack) && Mechanics.Demand(jack) == 2 && Mechanics.IsTicked(jack),
            "Bratenwender nach Norden: Kraft hinten und an den Seiten, nicht vorn");
        var steam = Stove("kitchen_range", 3);
        Assert.True(WaterNet.Ports(steam) == 1 << 1 && Mechanics.IsWaterNode(steam) && Mechanics.IsTicked(steam) && !Mechanics.IsMechanical(steam),
            "Dampfherd nach Westen: Stutzen hinten");
        Assert.True(BlockRegistry.PipeConnects(BlockIds.WaterPipe, steam, 0) && !BlockRegistry.PipeConnects(BlockIds.WaterPipe, steam, 1), "das Rohr zeichnet dorthin einen Arm");
        foreach (var key in new[] { "clay_hearth", "twin_hearth", "brick_stove" })
            Assert.True(!Mechanics.IsTicked(Stove(key)) && PowerNet.Ports(Stove(key)) == 0 && WaterNet.Ports(Stove(key)) == 0, $"{key}: ohne Anschlüsse");
    }

    [Test]
    public static void SlotsTakeWhatTheStationHas()
    {
        static BlockContainer Make(string key) => new(default, ContainerKind.Stove) { Station = Stoves.ByKey(key) };

        var brick = Make("brick_stove");
        Assert.True(brick.Slots.Length == 14 && !brick.AcceptsHere(Stoves.UnusedSlot, ItemIds.RawMeat), "14 Felder, Feld 3 bleibt leer");
        Assert.True(!brick.AcceptsHere(Stoves.ContentFirstA, ItemIds.Carrot), "ohne Topf kein Inhalt");
        foreach (var kind in Stoves.Kinds)
        {
            var c = new BlockContainer(default, ContainerKind.Stove) { Station = kind };
            foreach (ushort raw in new[] { ItemIds.Dough, ItemIds.RawPie, ItemIds.RawCake, ItemIds.SoakedGrain, ItemIds.Crucible })
                Assert.True(Enumerable.Range(0, c.Slots.Length).All(i => i == Stoves.FuelSlot || !c.AcceptsHere(i, raw)),
                    $"{kind.Name}: {ItemRegistry.Get(raw).Name} kommt nicht auf den Herd");
            Assert.Equal(kind.HasFire, c.AcceptsHere(Stoves.FuelSlot, ItemIds.Coal), $"{kind.Name}: Brennstoff");
            Assert.Equal(!kind.HasFire, ContainerRules.SlotHidden(ContainerKind.Stove, Stoves.FuelSlot, kind), $"{kind.Name}: Brennstofffeld versteckt");
            Assert.Equal(6, c.LimitOf(Stoves.ContentFirstA, ItemIds.Carrot), $"{kind.Name}: sechs Portionen");
        }
        Assert.True(brick.Insert(S(ItemIds.CookingPot, 4)).Count == 2 && brick.Slots[Stoves.PotInputA].Count == 1 && brick.Slots[Stoves.PotInputB].Count == 1,
            "je Kochstelle ein Topf");
        Assert.True(brick.Insert(S(ItemIds.Carrot, 20)).Count == 0 && brick.Slots[Stoves.ContentFirstA].Count == 6 && brick.Slots[Stoves.ContentFirstA + 2].Count == 6
            && brick.Slots[Stoves.ContentFirstA + 3].IsEmpty && brick.Slots[Stoves.ContentFirstB].Count == 2, "Zutaten in den Topf, 6 je Feld; der Rest geht in den zweiten");
        brick.Slots[Stoves.ContentFirstB] = ItemStack.Empty;
        Assert.True(brick.VesselLocked(Stoves.PotInputA) && !brick.VesselLocked(Stoves.PotInputB), "nur der gefüllte Topf steht fest");
        brick.Slots[Stoves.ContentFirstB] = S(ItemIds.Carrot);
        Assert.True(brick.VesselLocked(Stoves.PotInputB), "auch der zweite");
        var cursor = ItemStack.Empty;
        brick.Click(Stoves.PotInputB, ref cursor, false);
        Assert.True(cursor.IsEmpty && brick.Slots[Stoves.PotInputB].Id == ItemIds.CookingPot, "Klick nimmt ihn nicht");

        var clay = Make("clay_hearth");
        Assert.True(!clay.AcceptsHere(Stoves.PotInputB, ItemIds.CookingPot) && clay.AcceptsHere(Stoves.PotInputA, ItemIds.RawMeat), "ein Topf");
        Assert.True(ContainerRules.SlotHidden(ContainerKind.Stove, Stoves.PotInputB, clay.Station)
            && !ContainerRules.SlotHidden(ContainerKind.Stove, Stoves.PotInputA, clay.Station), "versteckt, was fehlt");
        Assert.Equal(1, ContainerRules.SlotLimit(ContainerKind.Campfire, ItemIds.CookingPot, ContainerRules.InputSlot), "auch an der Feuerstelle ein Topf");
    }

    [Test]
    public static void NewFieldsSurviveSavingAndSending()
    {
        var c = new BlockContainer(default, ContainerKind.Stove) { Progress = 0.25, Progress2 = 0.5, Timer = 30, Spill = [new(ItemIds.Dough, 1)] };
        c.Memory[0] = new StoveMemory(0, [S(ItemIds.Carrot, 3), S(ItemIds.Onion, 3), ItemStack.Empty, ItemStack.Empty]);
        c.Memory[1] = new StoveMemory(ItemIds.RawMeat, []);
        var loaded = SavedContainer.From(c).ToContainer()!;
        Assert.True(loaded.Kind == ContainerKind.Stove && loaded.Progress == 0.25 && loaded.Progress2 == 0.5 && loaded.Timer == 30, "gespeichert und geladen");
        Assert.True(loaded.Memory[0] is { Roast: 0 } a && a.Recipe.SequenceEqual(c.Memory[0]!.Recipe) && loaded.Memory[1] is { Roast: ItemIds.RawMeat },
            "das Gemerkte");
        Assert.True(loaded.Spill is [{ Id: ItemIds.Dough, Count: 1 }], "noch nicht Herausgefallenes");

        var gauges = new ContainerGauges(HeatState.Embers, 120, Progress2: 0.5f);
        using var bytes = new MemoryStream();
        using (var w = new BinaryWriter(bytes, System.Text.Encoding.UTF8, leaveOpen: true)) gauges.Write(w);
        bytes.Position = 0;
        Assert.True(ContainerGauges.Read(new BinaryReader(bytes)) == gauges && bytes.Position == bytes.Length, "Anzeigen über die Leitung");
    }

    [Test]
    public static void OldIdsBecomeTodaysStoves()
    {
        Assert.True(Stoves.Retired(954) == Stove("jack_range", 2) && Stoves.Retired(956) == Stove("jack_range", 0) && Stoves.Retired(961) == Stove("brick_stove")
            && Stoves.Retired(969) == Stove("kitchen_range", 3) && Stoves.Retired(970) is null && Stoves.Retired(914) is null, "gestrichene Kennungen");
        foreach (var (old, key) in new (ushort, string)[] { (916, "clay_hearth"), (924, "twin_hearth"), (926, "twin_hearth"), (934, "brick_stove"), (936, "brick_stove"),
                     (944, "jack_range"), (952, "jack_range"), (960, "brick_stove"), (962, "kitchen_range") })
        {
            var stack = ItemRegistry.Upgrade(new ItemStack(old, 2));
            Assert.True(ItemRegistry.Known(old) && stack.Id == Stoves.ByKey(key).First && stack.Count == 2, $"alter Gegenstand {old} → {key}");
        }
        foreach (var kind in Stoves.Kinds) Assert.Equal(kind.First, Stoves.UpgradeItem(kind.First), $"{kind.Name} bleibt");

        // Ein gespeicherter Chunk mit einer gestrichenen Kennung: aus dem Herd wird kein Stein
        var chunk = new Chunk(new ChunkPos(0, 0, 0));
        chunk.Set(1, 2, 3, 960);
        chunk.Set(4, 2, 3, BlockIds.Stone);
        var back = Chunk.Deserialize(chunk.Pos, chunk.Serialize());
        Assert.Equal(Stove("brick_stove"), back.Get(1, 2, 3), "Kanonenofen wird zum Gemauerten Herd");

        // Ein Behälter mit 20 Feldern lädt ohne Verlust: Was nicht mehr passt, wartet aufs Herausfallen
        var saved = SavedContainer.From(new BlockContainer(default, ContainerKind.Stove));
        while (saved.Slots.Count < 20) saved.Slots.Add(new SavedContainer.SavedStack());
        saved.Slots[14] = new() { Id = ItemIds.Dough, Count = 1 };
        saved.Slots[19] = new() { Id = ItemIds.Malt, Count = 16 };
        var loaded = saved.ToContainer()!;
        Assert.True(loaded.Slots.Length == 14 && loaded.Spill is [{ Id: ItemIds.Dough }, { Id: ItemIds.Malt, Count: 16 }], "Felder 14 bis 19");
    }

    // ---------------- Am Server ----------------

    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ushort Stove(string key, int facing = 0, bool lit = false) => Stoves.Make(Stoves.ByKey(key), lit, facing);

    /// <summary>Ein Server mit Anna darin; die Welt liegt in einem eigenen Ordner, der am Ende verschwindet.</summary>
    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos Feet;
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null)
        {
            _keep = dir is not null;
            _dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 30, QuickIgnite = true,
            });
            Server.Start();
            Server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Wait(() => Anna.World.HasChunk(Feet.Chunk), "Chunk");
            TestSite.ClearSky(Server, Anna, Feet, Pump);
        }

        public void Pump() => Anna.Poll(_ => { });

        public void Wait(Func<bool> condition, string what, int ms = 30000) => Assert.Eventually(condition, Pump, what, ms);

        /// <summary>Eine Weile laufen lassen (für „es passiert nichts“).</summary>
        public void Idle(int ms = 1500)
        {
            Thread.Sleep(ms);
            Pump();
        }

        /// <summary>Den Block auf festen Stein setzen (was vorher dort stand, verschwindet).</summary>
        public BlockPos Place(int dx, int dz, ushort id)
        {
            var pos = Feet.Offset(dx, 0, dz);
            Server.SetBlocks((pos.Offset(0, -1, 0), BlockIds.Stone), (pos, BlockIds.Air));
            Server.SetBlocks((pos, id));
            Wait(() => Anna.World.GetBlock(pos) == id, "aufgestellt");
            return pos;
        }

        /// <summary>Truhe mit diesem Inhalt.</summary>
        public BlockPos Chest(int dx, int dz, params ItemStack[] content)
        {
            var pos = Place(dx, dz, BlockIds.Chest);
            for (int i = 0; i < content.Length; i++) Put(pos, i, content[i]);
            return pos;
        }

        /// <summary>
        /// Brennende Dampfmaschine mit Wasser westlich daneben: Ihre Welle geht nach Osten, ihr Rohrstutzen nach Süden.
        /// </summary>
        public BlockPos Engine(int dx, int dz)
        {
            var engine = Place(dx, dz, Facings.Make(BlockIds.SteamEngine, 1));
            var water = engine.Offset(-1, 0, 0);
            Server.SetBlocks((water.Offset(0, -1, 0), BlockIds.Stone), (water.Offset(-1, 0, 0), BlockIds.Stone),
                (water.Offset(0, 0, -1), BlockIds.Stone), (water.Offset(0, 0, 1), BlockIds.Stone), (water, BlockIds.Water));
            Put(engine, ContainerRules.FuelSlot, S(ItemIds.Coal, 60));
            Server.LightForTest(engine);
            Wait(() => Block(engine) == Facings.Make(BlockIds.SteamEngineLit, 1), "Dampfmaschine brennt");
            return engine;
        }

        /// <summary>
        /// Ohne Feuer in einem Zug kochen oder braten, was man auf Kochstelle A stellt (so merkt sich ein Herd mit Automatik das
        /// Gericht), danach ist er wieder kalt.
        /// </summary>
        public void Learn(BlockPos stove, ItemStack garen, params ItemStack[] content)
        {
            Put(stove, Stoves.PotInputA, garen);
            for (int i = 0; i < content.Length; i++) Put(stove, Stoves.ContentFirstA + i, content[i]);
            Server.SetFurnaceTemperatureForTest(stove, 500);
            Server.SetProgressForTest(stove, 0.999);
            Wait(() => !Slots(stove)[Stoves.PotOutputA].IsEmpty, "selbst gekocht");
            Server.SetFurnaceTemperatureForTest(stove, 20);
        }

        public ushort Block(BlockPos pos) => Anna.World.GetBlock(pos);
        public ItemStack[] Slots(BlockPos pos) => Server.ContainerSlotsForTest(pos);
        public void Put(BlockPos pos, int slot, ItemStack stack) => Server.PutInContainerForTest(pos, slot, stack);
        public (bool Lit, double Timer, double Temperature, double Progress, double Progress2, double BurnLeft) State(BlockPos pos) =>
            Server.StoveForTest(pos) ?? throw new Exception("kein Herd");
        public (bool Running, string Waiting, StoveMemory? A, StoveMemory? B) Range(BlockPos pos) =>
            Server.StoveRangeForTest(pos) ?? throw new Exception("kein Herd mit Automatik");

        /// <summary>So viele Stück davon liegen in diesem Behälter.</summary>
        public int In(BlockPos pos, ushort id) => Slots(pos).Where(x => !x.IsEmpty && x.Id == id).Sum(x => x.Count);

        /// <summary>Etwas in Schnellleistenfeld <paramref name="slot"/> legen und in die Hand nehmen.</summary>
        public void Hold(ItemStack stack, int slot = 0)
        {
            Server.SetSlotForTest("Anna", slot, stack);
            Anna.SelectSlot(slot);
            // ohne Haltbarkeitsstempel vergleichen: Den setzt der Server bei Verderblichem womöglich, bevor der Spieler hier nachsieht
            Wait(() => Anna.Inventory[slot] is var got && got.Id == stack.Id && got.Count == stack.Count, "in der Hand");
        }

        public ContainerMsg Open(BlockPos pos)
        {
            Server.SetSlotForTest("Anna", 8, ItemStack.Empty);
            Anna.SelectSlot(8);
            Anna.UseBlock(pos);
            Wait(() => Anna.Container is { } c && c.Pos == pos, "Fenster offen");
            return Anna.Container!;
        }

        /// <summary>So viele Stück davon gibt es: im Inventar, am Mauszeiger, lose herum und in den genannten Behältern.</summary>
        public int Count(ushort id, params BlockPos[] containers) =>
            Server.LooseItemCount(id) + Anna.Inventory.CountOf(id) + (Anna.Cursor.Id == id ? Anna.Cursor.Count : 0)
            + containers.Sum(p => In(p, id));

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (_keep) return;
            try { Directory.Delete(_dir, recursive: true); } catch { /* egal */ }
        }
    }

    private static readonly ushort VegetableStew = Cooking.PotMeal(MealKind.VegetableStew);

    [Test]
    public static void EveryFireStoveLightsStaysAStoveAndKeepsEmbers()
    {
        using var g = new Game();
        var placed = new List<(StoveKind Kind, BlockPos Pos, int Facing)>();
        for (int i = 0; i < Stoves.Kinds.Length; i++)
        {
            var kind = Stoves.Kinds[i];
            if (!kind.HasFire) continue; // ohne eigenes Feuer: Dampfherd (siehe SteamStove…) und Elektroherd
            int facing = i % 4;
            var pos = g.Place(2 + i % 2, i - 2, Stoves.Make(kind, false, facing));
            bool byHand = i % 3 == 0;
            if (byHand)
            {
                // ohne Brennstoff passiert nichts
                g.Hold(S(ItemIds.FireDrill));
                g.Anna.Ignite(pos, false);
                g.Anna.Ignite(pos, true);
                g.Idle(150);
                Assert.True(g.Block(pos) == Stoves.Make(kind, false, facing) && !g.State(pos).Lit, $"{kind.Name}: ohne Brennstoff bleibt er aus");
            }
            g.Put(pos, Stoves.FuelSlot, S(ItemIds.DryGrass, 2));
            if (byHand)
            {
                g.Anna.Ignite(pos, false);
                g.Anna.Ignite(pos, true);
            }
            else g.Server.LightForTest(pos);
            var lit = Stoves.Make(kind, true, facing);
            g.Wait(() => g.Block(pos) == lit, $"{kind.Name}: brennt und bleibt ein Herd, gleiche Richtung");
            g.Wait(() => g.State(pos).Lit && g.Slots(pos)[Stoves.FuelSlot] is { Id: ItemIds.DryGrass, Count: 1 }, $"{kind.Name}: ein Stück verbrennt");
            Assert.True(GameServer.IsHeatSource(lit) && !GameServer.IsHeatSource(Stoves.Cold(lit)), $"{kind.Name}: wärmt nur brennend (am Block)");
            Assert.True(GameServer.LightsTorch(lit) && !GameServer.LightsTorch(Stoves.Cold(lit)), $"{kind.Name}: daran zündet man Fackeln an");
            Assert.True(GameServer.IgniteSecondsWith(lit, ItemIds.FireDrill) == 0 && GameServer.IgniteSecondsWith(Stoves.Cold(lit), ItemIds.FireDrill) > 0,
                $"{kind.Name}: anzünden nur, wenn er aus ist");
            placed.Add((kind, pos, facing));
        }
        foreach (var (kind, pos, facing) in placed)
        {
            g.Wait(() => g.Block(pos) == Stoves.Make(kind, false, facing) && g.State(pos) is { Lit: false, Timer: > 0 }, $"{kind.Name}: ausgebrannt, Glut", 60000);
            Assert.True(g.Slots(pos)[Stoves.FuelSlot].IsEmpty, $"{kind.Name}: Brennstoff verbraucht");
        }
        // Umschalt + Rechtsklick auf die Glut: der neue Brennstoff fängt von selbst Feuer
        var (last, at, dir) = placed[^1];
        g.Hold(S(ItemIds.Firewood, 2));
        g.Anna.UseBlock(at, sneak: true);
        g.Wait(() => g.Block(at) == Stoves.Make(last, true, dir) && g.Anna.Inventory[0].Count == 1, "Feuerholz auf der Glut fängt Feuer");
    }

    [Test]
    public static void ClayHearthSavesFuelAndTheTwinHearthCooksTwoPotsOnIt()
    {
        using var g = new Game();
        var fire = g.Place(2, 0, BlockIds.Campfire);
        var clay = g.Place(-2, 0, Stove("clay_hearth"));
        var twin = g.Place(0, 2, Stove("twin_hearth"));
        foreach (var (pos, input, first) in new[] { (fire, ContainerRules.InputSlot, Casting.ContentFirst), (clay, Stoves.PotInputA, Stoves.ContentFirstA),
                     (twin, Stoves.PotInputA, Stoves.ContentFirstA) })
        {
            g.Put(pos, ContainerRules.FuelSlot, S(ItemIds.Firewood, 40));
            g.Put(pos, input, S(ItemIds.CookingPot));
            g.Put(pos, first, S(ItemIds.RawMeat, 6));
            g.Put(pos, first + 1, S(ItemIds.RawMeat, 6));
            g.Put(pos, first + 2, S(ItemIds.Carrot, 6));
            g.Put(pos, first + 3, S(ItemIds.Onion, 6));
        }
        g.Put(twin, Stoves.PotInputB, S(ItemIds.CookingPot));
        g.Put(twin, Stoves.ContentFirstB, S(ItemIds.Egg));
        g.Put(twin, Stoves.ContentFirstB + 1, S(ItemIds.Egg));
        g.Server.LightForTest(fire);
        g.Server.LightForTest(clay);
        g.Server.LightForTest(twin);

        ItemStack[] now = [];
        g.Wait(() => (now = g.Slots(twin))[Stoves.PotOutputB].Id == Cooking.PotMeal(MealKind.ScrambledEggs), "Topf B: Rührei");
        Assert.True(now[Stoves.PotOutputA].IsEmpty && now[Stoves.ContentFirstA].Count == 6 && now[Stoves.PotInputB].IsEmpty, "Topf A kocht noch für sich");

        ushort stew = Cooking.PotMeal(MealKind.MeatStew);
        g.Wait(() => g.Slots(fire)[ContainerRules.OutputSlot].Id == stew && g.Slots(clay)[Stoves.PotOutputA].Id == stew && g.Slots(twin)[Stoves.PotOutputA].Id == stew,
            "dreimal Eintopf", 60000);
        int Used(BlockPos pos) => 40 - g.Slots(pos)[ContainerRules.FuelSlot].Count;
        int wood = Used(fire), clayWood = Used(clay), twinWood = Used(twin);
        Assert.True(clayWood < wood && twinWood <= clayWood + 1, $"Holz: Feuerstelle {wood}, Lehmherd {clayWood}, Zweilochherd mit zwei Töpfen {twinWood}");
    }

    [Test]
    public static void ServingFromBothPots()
    {
        using var g = new Game();
        var stove = g.Place(2, 0, Stove("brick_stove", 3));
        g.Put(stove, Stoves.PotOutputA, Cooking.PackPot(MealKind.MeatStew, 1, 10_000_000));
        g.Put(stove, Stoves.PotInputB, Cooking.PackPot(MealKind.Porridge, 2, 10_000_000));
        g.Hold(S(ItemIds.Bowl, 5));
        g.Anna.UseBlock(stove);
        g.Wait(() => g.Anna.Inventory.CountOf(Cooking.BowlMeal(MealKind.MeatStew)) == 1, "erst aus Topf A");
        Assert.True(g.Slots(stove)[Stoves.PotOutputA].Id == ItemIds.CookingPot, "leer geschöpft bleibt der Kochtopf");
        g.Anna.UseBlock(stove);
        g.Anna.UseBlock(stove);
        g.Wait(() => g.Anna.Inventory.CountOf(Cooking.BowlMeal(MealKind.Porridge)) == 2, "dann zweimal aus Topf B");
        Assert.True(g.Slots(stove)[Stoves.PotInputB].Id == ItemIds.CookingPot && g.Anna.Inventory.CountOf(ItemIds.Bowl) == 2, "drei Schüsseln gefüllt");
        g.Anna.UseBlock(stove); // nichts mehr zu schöpfen: das Fenster geht auf
        g.Wait(() => g.Anna.Container?.Pos == stove, "Fenster statt Schöpfen");
        Assert.Equal(2, g.Anna.Inventory.CountOf(ItemIds.Bowl), "keine Schüssel weg");
        g.Anna.CloseInventory();

        // Volles Inventar: die Mahlzeit fällt heraus, statt verloren zu gehen
        g.Put(stove, Stoves.PotOutputB, Cooking.PackPot(MealKind.VegetableStew, 3, 10_000_000));
        foreach (int i in Luggage.Slots(g.Anna.Inventory).Skip(1)) g.Server.SetSlotForTest("Anna", i, S(BlockIds.Stone, 64));
        g.Hold(S(ItemIds.Bowl, 2));
        g.Anna.UseBlock(stove);
        ushort bowl = Cooking.BowlMeal(MealKind.VegetableStew);
        g.Wait(() => g.Server.LooseItemCount(bowl) == 1 && g.Anna.Inventory[0] is { Id: ItemIds.Bowl, Count: 1 }, "die Schüssel liegt am Herd");
        Assert.Equal(2, Cooking.Servings(g.Slots(stove)[Stoves.PotOutputB]), "eine Portion weniger");

        // Umschalt + Klick auf das Ergebnis bei vollem Inventar: es bleibt im Herd
        g.Server.SetSlotForTest("Anna", 0, S(BlockIds.Stone, 64));
        g.Server.SetSlotForTest("Anna", 8, S(BlockIds.Stone, 64));
        g.Anna.SelectSlot(8);
        g.Anna.UseBlock(stove);
        g.Wait(() => g.Anna.Container?.Pos == stove && g.Anna.Inventory[0].Id == BlockIds.Stone, "offen, Inventar voll");
        g.Anna.ClickSlot(SlotArea.Container, Stoves.PotOutputB, 2);
        g.Anna.ClickSlot(SlotArea.Container, Stoves.PotOutputA, 0); // Antwort abwarten: der leere Topf kommt an den Mauszeiger
        g.Wait(() => g.Anna.Cursor.Id == ItemIds.CookingPot, "Topf am Mauszeiger");
        Assert.True(Cooking.Servings(g.Slots(stove)[Stoves.PotOutputB]) == 2, "die Mahlzeit ist noch da");
    }

    [Test]
    public static void FeedingFromOutsideAndShiftClickPutThingsWhereTheyBelong()
    {
        using var g = new Game();
        var stove = g.Place(2, 0, Stove("brick_stove", 1));

        // Umschalt+Klick: je Kochstelle ein Topf; Teig nimmt der Herd nicht
        g.Open(stove);
        g.Server.SetSlotForTest("Anna", 1, S(ItemIds.CookingPot, 4));
        g.Server.SetSlotForTest("Anna", 2, S(ItemIds.Dough, 2));
        g.Wait(() => g.Anna.Inventory[1].Count == 4 && g.Anna.Inventory[2].Count == 2, "im Inventar");
        g.Anna.ClickSlot(SlotArea.Inventory, 2, 2);
        g.Anna.ClickSlot(SlotArea.Inventory, 1, 2);
        g.Wait(() => g.Anna.Inventory[1].Count == 2, "zwei Töpfe hinein");
        var s = g.Slots(stove);
        Assert.True(s[Stoves.PotInputA] is { Id: ItemIds.CookingPot, Count: 1 } && s[Stoves.PotInputB] is { Id: ItemIds.CookingPot, Count: 1 }, "je ein Topf");
        Assert.True(g.Count(ItemIds.Dough, stove) == 2 && g.In(stove, ItemIds.Dough) == 0, "der Teig bleibt beim Spieler");
        g.Anna.CloseInventory();

        // Umschalt + Rechtsklick: weder Teig noch Keimkorn
        g.Put(stove, Stoves.PotInputA, ItemStack.Empty);
        foreach (ushort raw in new[] { ItemIds.Dough, ItemIds.SoakedGrain, ItemIds.RawPie, ItemIds.RawCake })
        {
            g.Hold(S(raw));
            g.Anna.UseBlock(stove, sneak: true);
            g.Idle(150);
            Assert.True(g.In(stove, raw) == 0 && g.Anna.Inventory[0].Id == raw, $"{ItemRegistry.Get(raw).Name} bleibt in der Hand");
        }

        // Bratgut in die erste freie Kochstelle (in B steht ein Topf), gleiches dazu; Brennstoff ins Feuerfach
        g.Hold(S(ItemIds.RawMeat, 2));
        g.Anna.UseBlock(stove, sneak: true);
        g.Anna.UseBlock(stove, sneak: true);
        g.Wait(() => g.Slots(stove)[Stoves.PotInputA] is { Id: ItemIds.RawMeat, Count: 2 } && g.Anna.Inventory[0].IsEmpty, "Fleisch in A");
        g.Hold(S(ItemIds.RawPoultry, 2));
        g.Anna.UseBlock(stove, sneak: true);
        g.Hold(S(ItemIds.Firewood, 2), 1);
        g.Anna.UseBlock(stove, sneak: true);
        g.Wait(() => g.Slots(stove)[Stoves.FuelSlot] is { Id: ItemIds.Firewood, Count: 1 } && g.Anna.Inventory[1].Count == 1, "Holz drin");
        Assert.True(g.Anna.Inventory[0].Count == 2 && g.Slots(stove)[Stoves.PotInputA].Count == 2, "für Geflügel ist kein Platz: es bleibt in der Hand");

        // Der Dampfherd nimmt keinen Brennstoff
        var steam = g.Place(-2, 0, Stove("kitchen_range"));
        g.Hold(S(ItemIds.Coal, 2));
        g.Anna.UseBlock(steam, sneak: true);
        g.Idle(150);
        Assert.True(g.In(steam, ItemIds.Coal) == 0 && g.Anna.Inventory[0].Count == 2, "die Kohle bleibt in der Hand");
    }

    [Test]
    public static void SpreadingKeepsEveryPieceAndRespectsTheStation()
    {
        using var g = new Game();
        var stove = g.Place(2, 0, Stove("brick_stove"));
        g.Put(stove, Stoves.PotInputA, S(ItemIds.CookingPot));
        g.Put(stove, Stoves.PotInputB, S(ItemIds.CookingPot));
        g.Open(stove);
        g.Server.SetSlotForTest("Anna", 1, S(ItemIds.Carrot, 40));
        g.Wait(() => g.Anna.Inventory[1].Count == 40, "Möhren");
        g.Anna.ClickSlot(SlotArea.Inventory, 1, 0);
        g.Wait(() => g.Anna.Cursor.Count == 40, "am Mauszeiger");
        g.Anna.SpreadSlots(false, [(SlotArea.Container, Stoves.ContentFirstA), (SlotArea.Container, Stoves.ContentFirstB), (SlotArea.Container, Stoves.UnusedSlot)]);
        g.Wait(() => g.Slots(stove)[Stoves.ContentFirstB].Count == 6 && g.Anna.Cursor.Count == 28, "in jedem Topffeld höchstens sechs");
        Assert.True(g.Slots(stove)[Stoves.ContentFirstA].Count == 6 && g.Slots(stove)[Stoves.UnusedSlot].IsEmpty, "nur in passende Felder");
        Assert.Equal(40, g.Count(ItemIds.Carrot, stove), "nichts verloren, nichts doppelt");

        // Ein gefüllter Topf bleibt stehen, der leere lässt sich nehmen
        g.Anna.ClickSlot(SlotArea.Inventory, 1, 0); // Rest ablegen
        g.Anna.ClickSlot(SlotArea.Container, Stoves.PotInputA, 2);
        g.Anna.ClickSlot(SlotArea.Container, Stoves.PotInputB, 0);
        g.Anna.ClickSlot(SlotArea.Container, Stoves.ContentFirstB, 2);
        g.Anna.ClickSlot(SlotArea.Container, Stoves.PotInputB, 2);
        g.Wait(() => g.Slots(stove)[Stoves.PotInputB].IsEmpty, "der geleerte Topf B geht heraus");
        Assert.True(g.Slots(stove)[Stoves.PotInputA].Id == ItemIds.CookingPot && g.Slots(stove)[Stoves.ContentFirstA].Count == 6, "Topf A steht mit Inhalt");
        // der Herd ist der Stand am Server, das Inventar der beim Spieler: der Topf ist erst nach der nächsten Nachricht dort
        g.Wait(() => g.Count(ItemIds.Carrot, stove) == 40 && g.Count(ItemIds.CookingPot, stove) == 2, "alles noch da");
    }

    [Test]
    public static void InsertNeverLosesOrDoublesOnAnyStove()
    {
        ushort[] items =
        [
            ItemIds.Firewood, ItemIds.CookingPot, ItemIds.Carrot, ItemIds.RawMeat, ItemIds.Dough, ItemIds.Loaf, ItemIds.SoakedGrain, ItemIds.RawPie,
            ItemIds.Wheat, ItemIds.BucketMilk, ItemIds.Crucible, ItemIds.Bowl, BlockIds.Stone,
        ];
        foreach (var kind in Stoves.Kinds)
        {
            var c = new BlockContainer(default, ContainerKind.Stove) { Station = kind };
            var put = new Dictionary<ushort, int>();
            var back = new Dictionary<ushort, int>();
            foreach (ushort id in items.Concat(items).Concat(items))
            {
                int n = ItemRegistry.MaxStack(id);
                put[id] = put.GetValueOrDefault(id) + n;
                back[id] = back.GetValueOrDefault(id) + c.Insert(S(id, n)).Count;
            }
            foreach (ushort id in put.Keys)
                Assert.Equal(put[id], back[id] + c.CountOf(id), $"{kind.Name}: {ItemRegistry.Get(id).Name}");
            for (int i = 0; i < c.Slots.Length; i++)
                Assert.True(c.Slots[i].IsEmpty || Stoves.UsesSlot(kind, i) && c.Slots[i].Count <= c.LimitOf(i, c.Slots[i].Id), $"{kind.Name}: Feld {i}");
        }
    }

    [Test]
    public static void ShiftClickLeavesACookablePotAloneAndFillsTheOther()
    {
        var c = new BlockContainer(default, ContainerKind.Stove) { Station = Stoves.ByKey("twin_hearth")! };
        c.Slots[Stoves.PotInputA] = S(ItemIds.CookingPot);
        c.Slots[Stoves.PotInputB] = S(ItemIds.CookingPot);
        c.Slots[Stoves.ContentFirstA] = S(ItemIds.RawMeat, 2);
        c.Slots[Stoves.ContentFirstA + 1] = S(ItemIds.RawMeat, 2);

        Assert.Equal(0, c.Insert(S(ItemIds.Carrot, 5)).Count, "fünf Möhren passen");
        Assert.True(c.Slots[Stoves.ContentFirstA + 2].IsEmpty && c.Slots[Stoves.ContentFirstB] == S(ItemIds.Carrot, 5),
            "sie machen Topf A nicht unkochbar, sondern gehen in Topf B");
        Assert.Equal(0, c.Insert(S(ItemIds.Onion, 2)).Count, "zwei Zwiebeln passen");
        Assert.True(c.Slots[Stoves.ContentFirstA + 2] == S(ItemIds.Onion, 2), "passende Zutat bleibt in Topf A");
    }

    [Test]
    public static void AnUnloadedStoveNoLongerKeepsFoodFresh()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = System.Net.IPAddress.Loopback,
                ViewDistance = 2, SpawnCreatures = false, Settings = new WorldSettings { FoodSpoilSpeed = 50000 },
            });
            server.Start();
            var stove = new BlockPos(server.Info.SpawnX + 3, server.Info.SpawnY, server.Info.SpawnZ);
            ushort block = Stove("twin_hearth");
            ItemStack[] Slots() => server.ContainerSlotsForTest(stove);
            Assert.Eventually(() => Slots() is { Length: > 0 } s && s[Stoves.ContentFirstA].Id == ItemIds.Wheat, () =>
            {
                server.SetBlocks((stove.Offset(0, -1, 0), BlockIds.Stone), (stove, block));
                server.PutInContainerForTest(stove, Stoves.ContentFirstA, S(ItemIds.Wheat, 4));
                server.SetFurnaceTemperatureForTest(stove, 500);
            }, "Körner im heißen Herd");

            // Ohne Spieler entlädt der Server den Chunk; die Temperatur steht dann still
            Assert.Eventually(() => Slots().Length == 0, () => Thread.Sleep(100), "Chunk entladen", 30000);
            Thread.Sleep(12000);
            server.SetBlocks((stove, block));
            Assert.Eventually(() => Slots() is { Length: > 0 } s && s[Stoves.ContentFirstA].Id == ItemIds.Rot, () => Thread.Sleep(100),
                "in der Zwischenzeit verdorben");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void StacksOfPotsFromOldSavesLoseNothing()
    {
        using var g = new Game();
        var fire = g.Place(2, 0, BlockIds.Campfire);
        var stove = g.Place(-2, 0, Stove("twin_hearth", 2));
        foreach (var (pos, input, first) in new[] { (fire, ContainerRules.InputSlot, Casting.ContentFirst), (stove, Stoves.PotInputB, Stoves.ContentFirstB) })
        {
            g.Put(pos, ContainerRules.FuelSlot, S(ItemIds.Firewood, 30));
            g.Put(pos, input, S(ItemIds.CookingPot, 4)); // früher passte der ganze Stapel hinein
            g.Put(pos, first, S(ItemIds.Carrot, 2));
            g.Put(pos, first + 1, S(ItemIds.Onion, 2));
            g.Server.LightForTest(pos);
        }
        g.Wait(() => Cooking.IsPotMeal(g.Slots(fire)[ContainerRules.OutputSlot].Id) && Cooking.IsPotMeal(g.Slots(stove)[Stoves.PotOutputB].Id), "gekocht", 60000);
        Assert.True(g.Slots(fire)[ContainerRules.InputSlot] is { Id: ItemIds.CookingPot, Count: 3 }, "Feuerstelle: drei Töpfe bleiben");
        Assert.True(g.Slots(stove)[Stoves.PotInputB] is { Id: ItemIds.CookingPot, Count: 3 }, "Herd: drei Töpfe bleiben");
    }

    [Test]
    public static void RainPutsOutOnlyOpenStovesAndClosedEmbersStayWarm()
    {
        using var g = new Game();
        BlockPos Outside(int dx, int dz, ushort id)
        {
            var spot = g.Feet.Offset(dx, 0, dz);
            var ground = new BlockPos(spot.X, Weather.CoverY(g.Anna.World, spot.X, spot.Z), spot.Z);
            var pos = ground.Offset(0, 1, 0);
            g.Server.SetBlocks((ground, BlockIds.Stone), (pos, id));
            g.Wait(() => g.Block(pos) == id, "draußen aufgestellt");
            return pos;
        }
        var twin = Outside(3, 2, Stove("twin_hearth"));
        var closed = Outside(-3, 0, Stove("brick_stove", 2));
        var hearth = Outside(3, -2, Stove("clay_hearth", 2));
        foreach (var pos in new[] { twin, closed, hearth })
        {
            g.Put(pos, Stoves.FuelSlot, S(ItemIds.Coal, 60));
            g.Server.LightForTest(pos);
        }
        g.Server.WeatherForce = WeatherForce.Rain;
        g.Wait(() => g.Block(twin) == Stove("twin_hearth") && g.Block(hearth) == Stove("clay_hearth", 2), "Regen löscht die offenen Herde, die Richtung bleibt", 60000);
        foreach (var pos in new[] { twin, hearth })
            Assert.True(g.State(pos) is { Lit: false, Timer: <= 0 } && g.Slots(pos)[Stoves.FuelSlot].Count > 0, "gelöscht: keine Glut, der Brennstoff bleibt");
        g.Idle(2500);
        Assert.True(g.State(closed).Lit && g.Block(closed) == Stove("brick_stove", 2, lit: true), "der geschlossene Herd brennt weiter");
        g.Server.WeatherForce = WeatherForce.Clear;

        // Glut: geschlossen bleiben 90 °C (nichts verdirbt), offen kühlt er aus
        var hot = g.Place(0, 2, Stove("jack_range"));
        var open = g.Place(0, -2, Stove("clay_hearth"));
        foreach (var pos in new[] { hot, open })
        {
            g.Put(pos, Stoves.FuelSlot, S(ItemIds.DryGrass));
            g.Server.LightForTest(pos);
        }
        g.Wait(() => g.State(hot) is { Lit: false, Timer: > 0 } && g.State(open) is { Lit: false, Timer: > 0 }, "beide nur noch Glut", 60000);
        g.Server.SetFurnaceTemperatureForTest(hot, 30);
        g.Server.SetFurnaceTemperatureForTest(open, 500);
        g.Wait(() => g.State(hot).Temperature > 85, "die Glut hält den geschlossenen warm");
        g.Wait(() => g.State(open).Temperature < 75, "der offene kühlt aus");
        Assert.True(g.State(hot) is { Temperature: > 75 and <= Stoves.EmberTemperature + 1, Timer: > 0 }, "90 °C");
    }

    [Test]
    public static void EmbersWarmThePlayer()
    {
        using var g = new Game();
        var stove = g.Place(2, 0, Stove("clay_hearth"));
        g.Idle(1200);
        Assert.True(g.Server.BodyForTest("Anna") is { NearHeat: false }, "kalt wärmt nichts");
        g.Server.SetProgressForTest(stove, 0, timer: 100_000);
        g.Wait(() => g.Server.BodyForTest("Anna") is { NearHeat: true }, "die Glut wärmt, auch wenn man sie nicht sieht");
        g.Server.SetProgressForTest(stove, 0, timer: 0);
        g.Wait(() => g.Server.BodyForTest("Anna") is { NearHeat: false }, "erloschen");
    }

    [Test]
    public static void FromTheIronAgeTheStoveWarmsTheWholeHouse()
    {
        using var g = new Game();
        var feet = g.Feet;
        // Ein langes Haus: innen 13 × 3 × 2, der Spieler am einen Ende, der Herd am anderen (weiter als jede Feuerwärme reicht)
        var house = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 12; x++)
        for (int y = -1; y <= 2; y++)
        for (int z = -2; z <= 2; z++)
            house.Add((feet.Offset(x, y, z), x is -2 or 12 || y is -1 or 2 || z is -2 or 2 ? BlockIds.Stone : BlockIds.Air));
        g.Server.SetBlocks([.. house]);
        g.Server.AirTemperatureForTest = -20;
        var far = feet.Offset(11, 0, 0);
        void Set(ushort id)
        {
            g.Server.SetBlocks((far, BlockIds.Air));
            g.Server.SetBlocks((far, id));
            g.Wait(() => g.Block(far) == id, "Herd am Ende");
        }
        void Embers(double seconds) => g.Server.SetProgressForTest(far, 0, timer: seconds);
        (float Body, double Felt, bool NearHeat, bool InRoom) Me() => g.Server.BodyForTest("Anna")!.Value;

        Set(Stove("brick_stove"));
        g.Wait(() => Me() is { InRoom: true, NearHeat: false }, "im Haus, der Herd ist kalt");
        Embers(100_000);
        g.Wait(() => Me() is { NearHeat: true, Felt: > -18 }, "die Glut am anderen Ende wärmt das ganze Haus");
        Embers(0);
        g.Wait(() => Me() is { NearHeat: false }, "erloschen");

        foreach (var key in new[] { "clay_hearth", "twin_hearth" })
        {
            Set(Stove(key));
            Embers(100_000);
            g.Idle(1500);
            Assert.True(Me() is { InRoom: true, NearHeat: false }, $"{key}: wärmt nur in der Nähe");
        }

        Set(Stove("jack_range"));
        Embers(100_000);
        g.Wait(() => Me().NearHeat, "der Bratenwender heizt auch das Haus");
        g.Server.SetBlocks([.. from x in Enumerable.Range(-1, 6) from z in Enumerable.Range(-1, 3) select (feet.Offset(x, 2, z), BlockIds.Air)]); // gut ein Drittel des Dachs weg: kein Raum mehr
        g.Wait(() => Me() is { InRoom: false, NearHeat: false }, "im offenen Haus wirkt er nur nah");
    }

    [Test]
    public static void JackRangeCooksByItselfFromTheChestAndWaitsForWhatIsMissing()
    {
        using var g = new Game();
        var range = g.Place(4, 0, Stove("jack_range")); // nach Norden: Kraft von hinten und den Seiten
        var chest = g.Chest(5, 0, S(ItemIds.CookingPot, 3), S(ItemIds.Carrot, 4), S(ItemIds.Onion, 5), S(ItemIds.Coal, 5));
        // Ohne Welle ein Herd von Hand
        g.Learn(range, S(ItemIds.CookingPot), S(ItemIds.Carrot, 2), S(ItemIds.Onion, 2));
        g.Idle();
        Assert.True(!g.Range(range).Running && g.Slots(range)[Stoves.PotOutputA].Id == VegetableStew && g.In(chest, VegetableStew) == 0
                    && g.In(chest, ItemIds.Carrot) == 4 && g.In(chest, ItemIds.Coal) == 5 && g.Range(range).A is { Roast: 0 }, "ohne Kraft bleibt alles, wo es ist");
        Assert.True(g.Open(range).Info.Contains("ohne Kraft"), "und das Fenster sagt es");
        g.Anna.CloseInventory();

        g.Engine(3, 0);
        // Fertiges in die Kiste, Topf und Zutaten heraus, Brennstoff dazu; kalt ist er, der Spieler zündet einmal an
        g.Wait(() => g.Slots(range) is var s && s[Stoves.PotInputA].Id == ItemIds.CookingPot && s[Stoves.ContentFirstA] is { Id: ItemIds.Carrot, Count: 2 }
                     && s[Stoves.ContentFirstA + 1] is { Id: ItemIds.Onion, Count: 2 } && s[Stoves.FuelSlot] is { Id: ItemIds.Coal, Count: 1 }, "nachgelegt");
        Assert.True(g.In(chest, VegetableStew) == 1 && g.In(chest, ItemIds.CookingPot) == 2 && g.In(chest, ItemIds.Carrot) == 2 && g.In(chest, ItemIds.Coal) == 4,
            "aus der Kiste genommen");
        Assert.True(g.Range(range).Running && !g.State(range).Lit, "kalt wartet er aufs Anzünden");
        g.Server.LightForTest(range);
        g.Wait(() => g.In(chest, VegetableStew) == 3 && g.Range(range).Waiting.Contains(ItemRegistry.Get(ItemIds.Carrot).Name), "drei Eintöpfe, dann fehlen Möhren", 60000);
        var now = g.Slots(range);
        Assert.True(now[Stoves.PotInputA].IsEmpty && now[Stoves.PotOutputA].IsEmpty && Enumerable.Range(Stoves.ContentFirstA, 4).All(i => now[i].IsEmpty),
            "nichts halb eingelegt");
        Assert.True(g.In(chest, ItemIds.CookingPot) == 1 && g.In(chest, ItemIds.Carrot) == 0 && g.In(chest, ItemIds.Onion) == 1, "Rest in der Kiste");

        // Ohne Arbeit holt er keinen Brennstoff mehr
        int coal = g.In(chest, ItemIds.Coal);
        g.Idle(2000);
        Assert.Equal(coal, g.In(chest, ItemIds.Coal), "die Kohle bleibt");

        g.Put(chest, 10, S(ItemIds.Carrot, 2));
        g.Put(chest, 11, S(ItemIds.Onion, 1));
        g.Wait(() => g.In(chest, VegetableStew) == 4 && g.Range(range).Waiting.Contains("Kochtopf"), "weiter, bis kein Topf mehr da ist", 60000);
        Assert.True(g.In(chest, ItemIds.Carrot) == 0 && g.In(chest, ItemIds.Onion) == 0 && g.Count(VegetableStew, chest, range) == 4
                    && g.Count(ItemIds.CookingPot, chest, range) == 0, "nichts verloren, nichts doppelt");
    }

    [Test]
    public static void JackRangeCooksJamAndTakesOnlyItsShareOfTheHoney()
    {
        using var g = new Game();
        var range = g.Place(4, 0, Stove("jack_range"));
        ushort jam = Cooking.PotMeal(MealKind.Jam);
        // im Eimer unter dem Topf ist nach dem ersten Mal zu wenig, in der Kiste steht ein voller
        g.Learn(range, S(ItemIds.CookingPot), S(ItemIds.Berries, 4), S(ItemIds.Grapes, 4), Barrels.Bucket(ItemIds.HoneyLiquid, 3));
        Assert.True(g.Slots(range)[Stoves.PotOutputA].Id == jam && g.Slots(range)[Stoves.ContentFirstA + 2] is { Id: ItemIds.BucketHoney, Data: 1 }, "vier Portionen brauchen zwei Liter");
        var chest = g.Chest(5, 0, S(ItemIds.CookingPot, 2), S(ItemIds.Berries, 4), S(ItemIds.Grapes, 4), Barrels.Bucket(ItemIds.HoneyLiquid, 10), S(ItemIds.Coal, 5));
        g.Engine(3, 0);
        g.Wait(() => g.Slots(range)[Stoves.ContentFirstA + 2] is { Id: ItemIds.BucketHoney, Data: 10 }, "voller Eimer aus der Kiste");
        g.Server.LightForTest(range);
        g.Wait(() => g.In(chest, jam) == 2, "zweimal Marmelade", 60000);
        Assert.True(g.Slots(range).Concat(g.Slots(chest)).Where(x => x.Id == ItemIds.BucketHoney).Sum(x => x.Data) == 9, "zwei Liter verbraucht, neun übrig");
    }

    [Test]
    public static void JackRangeWaitsWhileTheChestIsFull()
    {
        using var g = new Game();
        var range = g.Place(4, 0, Stove("jack_range"));
        g.Learn(range, S(ItemIds.CookingPot), S(ItemIds.Carrot, 2), S(ItemIds.Onion, 2));
        int size = ContainerRules.SlotCount(ContainerKind.Chest);
        var chest = g.Chest(5, 0, [S(ItemIds.CookingPot), S(ItemIds.Carrot, 2), S(ItemIds.Onion, 2), .. Enumerable.Repeat(S(BlockIds.Stone, 64), size - 3)]);
        g.Engine(3, 0);
        g.Wait(() => g.Range(range).Waiting.Contains("kein Platz"), "die Kiste ist voll");
        g.Idle();
        Assert.True(g.Slots(range)[Stoves.PotOutputA].Id == VegetableStew && g.Slots(range)[Stoves.PotInputA].IsEmpty, "der volle Topf bleibt im Herd");
        Assert.True(g.In(chest, ItemIds.CookingPot) == 1 && g.In(chest, ItemIds.Carrot) == 2 && g.In(chest, ItemIds.Onion) == 2, "die Kiste ist unberührt");

        g.Put(chest, 3, ItemStack.Empty);
        g.Wait(() => g.Slots(range)[Stoves.PotInputA].Id == ItemIds.CookingPot, "ein Feld frei: Topf hinein, Zutaten heraus");
        Assert.True(g.In(chest, VegetableStew) == 1 && g.In(chest, ItemIds.Carrot) == 0 && g.In(chest, ItemIds.Onion) == 0 && g.In(chest, BlockIds.Stone) == 64 * (size - 4),
            "getauscht");
    }

    [Test]
    public static void TakingThePotOrTheRoastMakesTheRangeForget()
    {
        using var g = new Game();
        var range = g.Place(4, 0, Stove("jack_range"));
        g.Learn(range, S(ItemIds.CookingPot), S(ItemIds.Carrot, 2), S(ItemIds.Onion, 2));
        var chest = g.Chest(5, 0, S(ItemIds.CookingPot, 2), S(ItemIds.Carrot, 4), S(ItemIds.Onion, 4));
        g.Engine(3, 0);
        g.Wait(() => g.Slots(range)[Stoves.PotInputA].Id == ItemIds.CookingPot, "nachgelegt");

        g.Open(range);
        g.Anna.ClickSlot(SlotArea.Container, Stoves.ContentFirstA, 2);
        g.Anna.ClickSlot(SlotArea.Container, Stoves.ContentFirstA + 1, 2);
        g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.Onion) == 2, "Zutaten genommen");
        Assert.True(g.Range(range).A is not null, "Zutaten nehmen allein vergisst nichts");
        g.Anna.ClickSlot(SlotArea.Container, Stoves.PotInputA, 2);
        g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.CookingPot) == 1, "Topf genommen");
        Assert.True(g.Range(range).A is null, "vergessen");
        g.Idle();
        Assert.True(g.Slots(range)[Stoves.PotInputA].IsEmpty && g.In(chest, ItemIds.CookingPot) == 1 && g.In(chest, ItemIds.Carrot) == 2, "er legt nichts mehr nach");
        Assert.True(g.Count(ItemIds.CookingPot, chest, range) == 2 && g.Count(ItemIds.Carrot, chest, range) == 4 && g.Count(VegetableStew, chest, range) == 1,
            "nichts verloren, nichts doppelt");
        g.Anna.CloseInventory();

        // Bratgut ebenso
        var second = g.Place(4, -3, Stove("jack_range"));
        g.Learn(second, S(ItemIds.RawMeat));
        var meat = g.Chest(5, -3, S(ItemIds.RawMeat, 5));
        g.Engine(3, -3);
        g.Wait(() => g.Slots(second)[Stoves.PotInputA] is { Id: ItemIds.RawMeat, Count: 5 }, "Bratgut nachgelegt");
        g.Open(second);
        g.Anna.ClickSlot(SlotArea.Container, Stoves.PotInputA, 1); // die Hälfte
        g.Wait(() => g.Anna.Cursor.Id == ItemIds.RawMeat, "genommen");
        Assert.True(g.Range(second).A is null, "vergessen");
        Assert.Equal(5, g.Count(ItemIds.RawMeat, meat, second), "nichts verloren");
    }

    [Test]
    public static void JackRangeRoastsAndFeedsItselfFromTheChest()
    {
        using var g = new Game();
        var range = g.Place(4, 0, Stove("jack_range"));
        var chest = g.Chest(5, 0, S(ItemIds.RawMeat, 10), S(ItemIds.Coal, 5));
        g.Engine(3, 0);
        g.Put(range, Stoves.PotInputA, S(ItemIds.RawMeat, 2)); // der Spieler legt einmal auf
        g.Wait(() => g.Slots(range)[Stoves.FuelSlot].Id == ItemIds.Coal, "Brennstoff aus der Kiste");
        g.Server.LightForTest(range);
        ushort cooked = Cooking.Single(ItemIds.RawMeat).Output;
        g.Wait(() => g.In(chest, cooked) == 12, "alles gebraten und in die Kiste gelegt", 60000);
        Assert.True(g.In(chest, ItemIds.RawMeat) == 0 && g.Count(ItemIds.RawMeat, chest, range) == 0 && g.Count(cooked, chest, range) == 12, "nichts verloren, nichts doppelt");
        g.Wait(() => g.Range(range).Waiting.Contains(ItemRegistry.Get(ItemIds.RawMeat).Name), "das Fleisch ist aufgebraucht");
    }

    [Test]
    public static void HoneyBucketStaysWhileItHasEnoughAndIsSwappedThen()
    {
        using var g = new Game();
        var range = g.Place(4, 0, Stove("jack_range"));
        var honey = Barrels.Bucket(ItemIds.HoneyLiquid, 2);
        g.Learn(range, S(ItemIds.CookingPot), S(ItemIds.Flour, 2), S(ItemIds.Flour, 2), honey);
        Assert.Equal(1, Barrels.LitersIn(g.Slots(range)[Stoves.ContentFirstA + 2]), "ein Liter für zwei Portionen, aufgerundet");
        var chest = g.Chest(5, 0, S(ItemIds.CookingPot, 3), S(ItemIds.Flour, 8), Barrels.Bucket(ItemIds.HoneyLiquid, 5), S(ItemIds.Coal, 5));
        g.Engine(3, 0);
        g.Wait(() => g.Slots(range)[Stoves.FuelSlot].Id == ItemIds.Coal, "Brennstoff");
        g.Server.LightForTest(range);
        ushort porridge = Cooking.PotMeal(MealKind.Porridge);
        g.Wait(() => g.In(chest, porridge) == 3 && g.Range(range).Waiting.Contains(ItemRegistry.Get(ItemIds.Flour).Name), "drei Breie, dann fehlt Mehl", 60000);
        int Liters(BlockPos pos) => g.Slots(pos).Where(x => x.Id == ItemIds.BucketHoney).Sum(Barrels.LitersIn);
        Assert.True(Liters(chest) + Liters(range) == 4 && g.In(chest, ItemIds.BucketHoney) + g.In(range, ItemIds.BucketHoney) == 1
                    && g.In(chest, ItemIds.Bucket) + g.In(range, ItemIds.Bucket) == 1,
            $"Honig: {Liters(chest)} l in der Kiste, {Liters(range)} l am Herd");
    }

    [Test]
    public static void SteamStoveHasNoFireOfItsOwnAndCooksOnSteam()
    {
        using var g = new Game();
        var steam = g.Place(4, 1, Stove("kitchen_range")); // nach Norden: Stutzen an der Nordseite
        var cold = Stove("kitchen_range");
        var lit = Stove("kitchen_range", lit: true);
        Assert.True(GameServer.IgniteSecondsWith(cold, ItemIds.FireDrill) == 0 && !GameServer.LightsTorch(lit), "kein Anzünden, keine Fackel daran");
        g.Server.LightForTest(steam);
        g.Idle();
        Assert.True(g.Block(steam) == cold && !g.State(steam).Lit && !g.Range(steam).Running, "ohne Dampf kalt");
        Assert.True(g.Open(steam).Info.Contains("kein Dampf"), "und das Fenster sagt es");
        g.Anna.CloseInventory();

        // Direkt am Rohrstutzen der Maschine, die Zutaten kommen aus der Kiste
        g.Learn(steam, S(ItemIds.CookingPot), S(ItemIds.Carrot, 2), S(ItemIds.Onion, 2));
        var chest = g.Chest(5, 1, S(ItemIds.CookingPot, 2), S(ItemIds.Carrot, 4), S(ItemIds.Onion, 4));
        var engine = g.Engine(4, 0);
        g.Wait(() => g.Block(steam) == lit && g.State(steam).Lit, "unter Dampf");
        g.Wait(() => g.In(chest, VegetableStew) == 3, "kocht von allein, ganz ohne Brennstoff", 60000);
        Assert.True(g.State(steam).Temperature > 140 && g.State(steam).Timer <= 0 && g.State(steam).BurnLeft <= 0, "150 °C, kein Feuer");
        Assert.True(g.Count(VegetableStew, chest, steam) == 3 && g.Count(ItemIds.Carrot, chest, steam) == 0 && g.Count(ItemIds.CookingPot, chest, steam) == 0,
            "nichts verloren, nichts doppelt");

        // Ohne Wasser an der Maschine kein Dampf
        var water = engine.Offset(-1, 0, 0);
        g.Server.SetBlocks((water, BlockIds.Stone));
        g.Wait(() => g.Block(steam) == cold && !g.State(steam).Lit, "ohne Wasser kalt");
        g.Server.SetBlocks((water, BlockIds.Water));
        g.Wait(() => g.Block(steam) == lit, "wieder Dampf");
        g.Server.SetBlocks((engine, BlockIds.Air));
        g.Wait(() => g.Block(steam) == cold, "ohne Maschine kalt");
    }

    [Test]
    public static void SteamStoveRoastsWhatNeedsExactlyItsHeat()
    {
        using var g = new Game();
        var steam = g.Place(4, 1, Stove("kitchen_range"));
        g.Put(steam, Stoves.PotInputA, S(ItemIds.RawMeat, 2)); // braucht genau 150 °C
        g.Engine(4, 0);
        ushort cooked = Cooking.Single(ItemIds.RawMeat).Output;
        g.Wait(() => g.Slots(steam)[Stoves.PotOutputA] is { Count: 2 } done && done.Id == cooked, "unter Dampf gebraten", 60000);
    }

    /// <summary>Pilzzucht: Der Dampf macht Zuchtsäcke keimfrei; von außen nimmt sie nur der Dampfherd.</summary>
    [Test]
    public static void SteamStoveMakesGrowBagsSterile()
    {
        using var g = new Game();
        var steam = g.Place(4, 1, Stove("kitchen_range"));
        g.Put(steam, Stoves.PotInputA, S(ItemIds.GrowBagRaw, 2));
        g.Put(steam, Stoves.PotInputB, S(ItemIds.GrowBagRaw + 1));
        g.Engine(4, 0);
        g.Wait(() => g.Slots(steam)[Stoves.PotOutputA] == S(ItemIds.GrowBag, 2) && g.Slots(steam)[Stoves.PotOutputB] == S(ItemIds.GrowBag + 1), "beide Sorten gedämpft", 60000);
    }

    [Test]
    public static void JackRangeFetchesFuelThatIsHotEnoughForFlint()
    {
        using var g = new Game();
        var range = g.Place(4, 0, Stove("jack_range"));
        var chest = g.Chest(5, 0, S(ItemIds.Flint, 3), S(ItemIds.Firewood, 5));
        g.Engine(3, 0);
        g.Put(range, Stoves.PotInputA, S(ItemIds.Flint));
        g.Wait(() => g.Range(range).Waiting.Contains("Kohle"), "Holz wird dafür nicht heiß genug");
        Assert.True(g.Slots(range)[Stoves.FuelSlot].IsEmpty && g.In(chest, ItemIds.Firewood) == 5, "und wird nicht verheizt");
        g.Put(chest, 9, S(ItemIds.Coal, 2));
        g.Wait(() => g.Slots(range)[Stoves.FuelSlot].Id == ItemIds.Coal, "Kohle geholt");
    }

    [Test]
    public static void SteamStoveGetsSteamThroughPipesAtItsBackOnly()
    {
        using var g = new Game();
        var pipe = g.Place(4, 1, BlockIds.WaterPipe);
        g.Place(4, 2, BlockIds.WaterPipe);
        var right = g.Place(5, 2, Stove("kitchen_range", 3)); // nach Westen: der Stutzen zum Rohr
        var wrong = g.Place(5, 1, Stove("kitchen_range", 1)); // nach Osten: der Stutzen weg vom Rohr
        g.Engine(4, 0);
        g.Wait(() => g.Block(right) == Stove("kitchen_range", 3, lit: true), "Dampf über zwei Rohre");
        Assert.True(g.Block(wrong) == Stove("kitchen_range", 1) && !g.State(wrong).Lit, "nur von hinten");
        g.Server.SetBlocks((pipe, BlockIds.Air));
        g.Wait(() => g.Block(right) == Stove("kitchen_range", 3) && !g.State(right).Lit, "Rohr weg, Dampf weg");
    }

    [Test]
    public static void RestartKeepsBothPotsAndEmbers()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos stove;
            ItemStack[] before;
            double timer;
            using (var g = new Game(dir))
            {
                stove = g.Place(2, 0, Stove("twin_hearth", 2));
                g.Put(stove, Stoves.PotInputA, S(ItemIds.CookingPot));
                g.Put(stove, Stoves.ContentFirstA, S(ItemIds.Carrot, 3));
                g.Put(stove, Stoves.ContentFirstA + 1, S(ItemIds.Onion, 3));
                g.Put(stove, Stoves.PotInputB, S(ItemIds.CookingPot));
                g.Put(stove, Stoves.ContentFirstB, S(ItemIds.Egg, 2));
                g.Put(stove, Stoves.ContentFirstB + 1, S(ItemIds.Egg, 2));
                // Glut ohne Brennstoff: 90 °C, zu kalt zum Kochen, also bleibt alles stehen
                g.Server.SetProgressForTest(stove, 0.4, timer: 100_000, progress2: 0.6);
                g.Server.SetFurnaceTemperatureForTest(stove, 90);
                g.Wait(() => g.Slots(stove).All(s => s.IsEmpty || !Farming.IsPerishable(s.Id) || Farming.IsStamped(s)), "die Zutaten haben ihre Frist");
                before = g.Slots(stove);
                timer = g.State(stove).Timer;
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => ContainerRules.KindOf(g.Block(stove)) == ContainerKind.Stove, "Herd nach dem Neustart geladen");
                Assert.Equal(Stove("twin_hearth", 2), g.Block(stove), "derselbe Herd, gleiche Richtung");
                var state = g.State(stove);
                Assert.True(state is { Lit: false, Progress: 0.4, Progress2: 0.6 } && state.Timer > 0 && state.Timer <= timer, "Fortschritte und Glut");
                // Die Frist rückt alle zwei Sekunden weiter, solange der Herd warm ist: Sie bleibt bis auf ein paar Spielstunden, alles andere genau
                Assert.True(g.Slots(stove).Zip(before).All(p => p.First with { Data = 0 } == p.Second with { Data = 0 } && System.Math.Abs(p.First.Data - p.Second.Data) < Farming.MinutesPerDay), "Inhalt");

                g.Put(stove, Stoves.FuelSlot, S(ItemIds.Coal, 5));
                g.Wait(() => g.State(stove).Lit, "die Glut zündet neuen Brennstoff");
                g.Wait(() => g.Slots(stove) is var s && Cooking.IsPotMeal(s[Stoves.PotOutputA].Id) && Cooking.IsPotMeal(s[Stoves.PotOutputB].Id), "alles wird fertig", 60000);
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void LitStoveWithoutStateGoesColdWhenLoaded()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos stove;
            using (var g = new Game(dir)) stove = g.Place(2, 0, Stove("brick_stove", lit: true)); // so kommt eine Welt von früher daher
            using (var g = new Game(dir)) g.Wait(() => g.Block(stove) == Stove("brick_stove"), "beim Laden aus");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void RestartKeepsWhatTheRangeRemembers()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos range, chest;
            using (var g = new Game(dir))
            {
                range = g.Place(4, 0, Stove("jack_range"));
                g.Learn(range, S(ItemIds.CookingPot), S(ItemIds.Carrot, 2), S(ItemIds.Onion, 2));
                chest = g.Chest(5, 0, S(ItemIds.CookingPot), S(ItemIds.Carrot, 2));
                g.Engine(3, 0);
                g.Wait(() => g.Range(range).Waiting.Contains(ItemRegistry.Get(ItemIds.Onion).Name), "die Zwiebeln fehlen");
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => ContainerRules.KindOf(g.Block(range)) == ContainerKind.Stove, "Herd geladen");
                Assert.True(g.Range(range).A is { Roast: 0 } memory && memory.Recipe[0] is { Id: ItemIds.Carrot, Count: 2 }
                            && memory.Recipe[1] is { Id: ItemIds.Onion, Count: 2 }, "gemerkt");
                g.Put(chest, 10, S(ItemIds.Onion, 2)); // ein freies Feld: vorn liegt der Eintopf
                g.Wait(() => g.Slots(range)[Stoves.PotInputA].Id == ItemIds.CookingPot, "nach dem Neustart legt er nach", 60000);
                Assert.True(g.In(chest, VegetableStew) == 1 && g.In(chest, ItemIds.Carrot) == 0 && g.In(chest, ItemIds.Onion) == 0, "aus der Kiste");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void OldSaveWithBakingSlotsDropsWhatNoLongerFits()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos stove;
            using (var g = new Game(dir))
            {
                stove = g.Place(2, 0, Stove("clay_hearth"));
                g.Put(stove, Stoves.ContentFirstA, S(ItemIds.Carrot, 2));
                g.Put(stove, Stoves.FuelSlot, S(ItemIds.Coal, 3));
            }
            // Den Spielstand so umschreiben, wie ein Herd mit Backplätzen ihn gespeichert hätte
            var storage = new WorldStorage(dir);
            var saved = storage.LoadContainers();
            var entry = saved.Single(x => (ContainerKind)x.Kind == ContainerKind.Stove);
            while (entry.Slots.Count < 20) entry.Slots.Add(new SavedContainer.SavedStack());
            entry.Slots[Stoves.PotInputA] = new() { Id = ItemIds.Dough, Count = 1 };
            entry.Slots[Stoves.PotInputB] = new() { Id = ItemIds.RawPoultry, Count = 2 }; // der Lehmherd hat keinen zweiten Topf
            entry.Slots[14] = new() { Id = ItemIds.Loaf, Count = 1 };
            entry.Slots[19] = new() { Id = ItemIds.Malt, Count = 16 };
            storage.SaveContainers(saved);
            using (var g = new Game(dir))
            {
                (ushort Id, int Count)[] dropped = [(ItemIds.Dough, 1), (ItemIds.RawPoultry, 2), (ItemIds.Loaf, 1), (ItemIds.Malt, 16)];
                g.Wait(() => dropped.All(d => g.Count(d.Id) == d.Count), "was nicht passt, liegt vor dem Herd");
                Assert.Equal(Stove("clay_hearth"), g.Block(stove), "der Herd steht noch");
                var s = g.Slots(stove);
                Assert.True(s[Stoves.ContentFirstA] is { Id: ItemIds.Carrot, Count: 2 } && s[Stoves.FuelSlot] is { Id: ItemIds.Coal, Count: 3 }
                            && s[Stoves.PotInputA].IsEmpty && s[Stoves.PotInputB].IsEmpty, "der Rest bleibt darin");
                g.Idle(500);
                Assert.True(dropped.All(d => g.Count(d.Id, stove) == d.Count), "und zwar einmal");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void BreakingAStoveDropsEveryPiece()
    {
        using var g = new Game();
        var stove = g.Place(2, 0, Stove("jack_range", 3));
        (int Slot, ItemStack Stack)[] fill =
        [
            (Stoves.FuelSlot, S(ItemIds.Firewood, 7)), (Stoves.PotInputA, S(ItemIds.CookingPot)), (Stoves.ContentFirstA, S(ItemIds.Carrot, 6)),
            (Stoves.ContentFirstA + 3, S(ItemIds.Onion, 6)), (Stoves.PotOutputA, S(ItemIds.CookedMeat, 3)), (Stoves.PotInputB, S(ItemIds.RawPoultry, 5)),
            (Stoves.PotOutputB, Cooking.PackPot(MealKind.Porridge, 4, 10_000_000)),
        ];
        foreach (var (slot, stack) in fill) g.Put(stove, slot, stack);
        g.Open(stove);
        g.Anna.RequestBreak(stove);
        g.Wait(() => g.Block(stove) == BlockIds.Air && g.Anna.Container is null, "abgebaut, Fenster zu");
        foreach (var (slot, stack) in fill)
            g.Wait(() => g.Count(stack.Id) == stack.Count, $"Feld {slot}: {ItemRegistry.Get(stack.Id).Name} {stack.Count}-mal", 5000);
        g.Wait(() => g.Count(Stoves.ByKey("jack_range").First) == 1, "der Herd selbst, einmal");

        // Brennend und ohne Boden darunter: Herd und Inhalt fallen genauso heraus
        var second = g.Place(-2, 0, Stove("clay_hearth", 1));
        g.Put(second, Stoves.FuelSlot, S(ItemIds.Coal, 3));
        g.Server.LightForTest(second);
        g.Wait(() => g.Block(second) == Stove("clay_hearth", 1, lit: true), "brennt");
        Grip.Pickaxe(g.Server, g.Anna, g.Pump);
        g.Anna.RequestBreak(second.Offset(0, -1, 0));
        g.Wait(() => g.Block(second) == BlockIds.Air, "der Herd fällt mit");
        g.Wait(() => g.Count(ItemIds.Coal) == 2 && g.Count(Stoves.ByKey("clay_hearth").First) == 1, "alles liegt da", 5000);
    }

    [Test]
    public static void ShownInTheWorldAndInTheWindow()
    {
        using var g = new Game();
        var stove = g.Place(2, 0, Stove("brick_stove"));
        Assert.True(!g.Server.ShownForTest.ContainsKey(stove), "leer zeigt er nichts");
        g.Put(stove, Stoves.PotInputA, S(ItemIds.RawMeat, 3));
        g.Put(stove, Stoves.PotOutputB, Cooking.PackPot(MealKind.MeatStew, 2, 10_000_000));
        g.Wait(() => g.Server.ShownForTest.TryGetValue(stove, out var v) && v.Length == Stoves.DisplayLength && !v[Stoves.DisplayPotB].IsEmpty, "gezeigt");
        var shown = g.Server.ShownForTest[stove];
        Assert.True(shown.Length == 2 && shown[Stoves.DisplayPotA] is { Id: ItemIds.RawMeat, Count: 1 } && shown[Stoves.DisplayPotB].Id == Cooking.PotMeal(MealKind.MeatStew),
            "Stück in A, Topf in B");

        var window = g.Open(stove);
        Assert.True(window is { Kind: ContainerKind.Stove, Gauges.Heat: HeatState.Out } && window.Slots.Length == 14 && window.Info.Contains("Rohes Fleisch")
                    && !window.Info.Contains("nzünden"), $"Zeile: {window.Info}");
        // ein Fortschritt bleibt nur, solange in seiner Kochstelle etwas steht
        g.Put(stove, Stoves.PotOutputB, ItemStack.Empty);
        g.Put(stove, Stoves.PotInputB, S(ItemIds.RawPoultry));
        g.Server.SetProgressForTest(stove, 0.25, timer: 100_000, progress2: 0.75);
        g.Wait(() => g.Anna.Container is { Progress: 0.25f, Gauges: { Progress2: 0.75f, Heat: HeatState.Embers } } c
                     && c.Info.Contains("Spielstunden Glut"), "Balken beider Töpfe und Glut");
        g.Anna.CloseInventory();

        for (int i = 0; i < Stoves.SlotCount; i++) g.Put(stove, i, ItemStack.Empty);
        g.Wait(() => !g.Server.ShownForTest.ContainsKey(stove), "wieder nichts zu sehen");
    }
}
