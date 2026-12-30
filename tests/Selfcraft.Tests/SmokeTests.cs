using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bronzezeit: Räuchern. Gestell, Glut darunter, Dach drüber; je dichter der Raum, desto schneller.</summary>
public static class SmokeTests
{
    // ---------------- Regeln ----------------

    [Test]
    public static void SmokedKeepsLongerThanFriedAndHamKeepsLongest()
    {
        double year = 12 * new WorldSettings().DaysPerMonth;
        static double Days(ushort id) => Farming.ShelfLifeDays(id);
        void Rising(params ushort[] ids)
        {
            for (int i = 1; i < ids.Length; i++)
                Assert.True(Days(ids[i]) > Days(ids[i - 1]) * 1.2, $"{ItemRegistry.Get(ids[i]).Name} ({Days(ids[i]):0.#} Tage) hält klar länger als {ItemRegistry.Get(ids[i - 1]).Name} ({Days(ids[i - 1]):0.#})");
        }
        Rising(ItemIds.RawMeat, ItemIds.CookedMeat, ItemIds.SmokedMeat, ItemIds.SmokedHam);
        Rising(ItemIds.RawPoultry, ItemIds.CookedPoultry, ItemIds.SmokedPoultry);
        // Geräuchertes hält wie in Vintage Story (fishfillet-smoked) so lang wie Gepökeltes; darüber steht nur, was beides ist
        Rising(ItemIds.RawFillet, ItemIds.FriedFillet, ItemIds.SmokedFish, ItemIds.SmokedHam);
        Rising(ItemIds.Cheese, ItemIds.SmokedCheese);
        Assert.True(Days(ItemIds.SmokedHam) > year, $"Schinken hält über ein Spieljahr ({year} Tage)");
        foreach (ushort smoked in (ushort[])[ItemIds.SmokedMeat, ItemIds.SmokedPoultry, ItemIds.SmokedFish])
            Assert.True(Farming.Perish(smoked) == (8760, 4380, 1), $"{ItemRegistry.Get(smoked).Name}: 8760 Stunden frisch, 4380 am Verderben");
        foreach (ushort cured in (ushort[])[ItemIds.CuredMeat, ItemIds.CuredPoultry, ItemIds.CuredBushmeat, ItemIds.CuredFish])
            Assert.True(Farming.Perish(cured) == (8760, 4380, 1), $"{ItemRegistry.Get(cured).Name}: 8760 Stunden frisch, 4380 am Verderben");
        Assert.True(Farming.Perish(ItemIds.SmokedHam) == (10920, 5460, 1), "gepökelt und geräuchert: 10920 und 5460 Stunden");
        Assert.Equal(Larder.SmokedCheeseTimes * Days(ItemIds.Cheese), Days(ItemIds.SmokedCheese), "Käse");
        Rising(ItemIds.CuredMeat, ItemIds.SmokedHam);
        foreach (var job in Larder.SmokeJobs)
        {
            Assert.True(ItemRegistry.Get(job.Smoked).Food is { Satiety: > 0 } && job.Hours > 0, $"{ItemRegistry.Get(job.Raw).Name}: wird im Rauch zu etwas Essbarem");
            Assert.True(Larder.JobFor(job.Smoked) is null, "Geräuchertes hängt man nicht noch einmal auf");
        }
        foreach (var fish in Fishes.All) Assert.True(Larder.JobFor(fish.Item) is { Hours: Larder.FishHours } && Larder.HookLimit(fish.Item) == 1, fish.Name + ": ein ganzer Fisch je Haken");
    }

    [Test]
    public static void HardwoodSmokesBestAndLogsLastLonger()
    {
        ushort oak = Trees.LogOf(TreeKind.Oak), pine = Trees.LogOf(TreeKind.Pine);
        Assert.True(Larder.SmokeQuality(oak) > Larder.SmokeQuality(ItemIds.Firewood) && Larder.SmokeQuality(ItemIds.Firewood) > Larder.SmokeQuality(pine), "Laubholz vor Feuerholz vor Nadelholz");
        Assert.Equal(4 * Larder.SmolderHours(ItemIds.Firewood), Larder.SmolderHours(oak), "ein Stamm hält so lang wie die vier Feuerholz daraus");
        Assert.Equal(0d, Larder.SmolderHours(ItemIds.Coal), "Kohle raucht nicht");
        foreach (ushort wood in (ushort[])[oak, pine, ItemIds.Firewood])
            Assert.Equal(Larder.PanHours, Larder.PanLimit(wood) * Larder.SmolderHours(wood), "volle Pfanne");
        Assert.True(Larder.PanHours >= Larder.MeatHours * Larder.SpaceFactor(SmokeSpace.Open), "eine volle Pfanne reicht auch im Freien für Fleisch");
        int last = 0;
        for (double share = 0; share < 1; share += 0.05)
        {
            int stage = Larder.StageOf(share);
            Assert.True(stage >= last && stage < Larder.SmokeStages - 1, "wird nur dunkler, das dunkelste erst fertig");
            last = stage;
        }
        Assert.Equal(Larder.SmokeStages - 1, Larder.StageOf(1), "fertig");
    }

    [Test]
    public static void RackFindsWhatItHangsOn()
    {
        var at = new BlockPos(0, 5, 0);
        RackHold? Hold(int axis, params (int X, int Y, int Z, ushort Id)[] around)
        {
            var w = new Space();
            foreach (var (x, y, z, id) in around) w[(x, 5 + y, z)] = id;
            return Larder.HoldFor(w, at, axis);
        }
        ushort s = BlockIds.Stone;
        Assert.Equal(RackHold.Hangs, Hold(0, (0, 1, 0, s), (0, -1, 0, BlockIds.SmokePan)), "unter der Decke");
        Assert.Equal(RackHold.Straddles, Hold(0, (0, -1, 0, BlockIds.SmokePanLit), (0, -2, 0, s)), "über der Pfanne");
        Assert.Equal(RackHold.Stands, Hold(0, (0, -1, 0, s)), "am Boden");
        Assert.Equal(RackHold.Walls, Hold(0, (-1, 0, 0, s), (1, 0, 0, s)), "zwischen zwei Wänden");
        Assert.Equal(null, Hold(1, (-1, 0, 0, s), (1, 0, 0, s)), "quer dazu nicht");
        Assert.Equal(RackHold.Straddles, Hold(0, (0, -2, 0, s)), "lange Beine über einer Lücke");
        Assert.Equal(null, Hold(0), "nicht in der Luft");
        foreach (int axis in (int[])[0, 1])
            foreach (var hold in Enum.GetValues<RackHold>())
                Assert.True(Larder.IsRack(Larder.Rack(axis, hold)) && Larder.RackAxis(Larder.Rack(axis, hold)) == axis && Larder.RackHoldOf(Larder.Rack(axis, hold)) == hold, "Kennung hin und zurück");
    }

    [Test]
    public static void MessageAndMemorySurvive()
    {
        foreach (var sent in (SmokeStateMsg[])[new(new BlockPos(3, -7, 900), new SmokeView(SmokeStand.Smoking, SmokeSpace.Roofed, 300, 3)), new(new BlockPos(1, 2, 3), null)])
        {
            var bytes = new MemoryStream();
            using (var w = new BinaryWriter(bytes, System.Text.Encoding.UTF8, leaveOpen: true)) sent.Write(w);
            bytes.Position = 0;
            using var r = new BinaryReader(bytes);
            Assert.Equal(sent, SmokeStateMsg.Read(r), "Meldung");
        }
        var state = new SmokeState { Pan = new BlockPos(-4, 60, 9), SeenSmoke = 12.5, SeenHours = 11, Space = SmokeSpace.Closed };
        (state.Hours[2], state.Raw[2]) = (7.25, new ItemStack(ItemIds.RawFillet, 3));
        var back = SmokeState.Unpack(state.Pack());
        Assert.True(back.Pan == state.Pan && back.SeenSmoke == 12.5 && back.SeenHours == 11 && back.Space == SmokeSpace.Closed && back.Hours[2] == 7.25 && back.Raw[2] == state.Raw[2], "gemerkt");
        Assert.True(SmokeState.Unpack([1, 2, double.NaN]).Hours.All(h => h == 0), "Unsinn im Spielstand schadet nicht");
        Assert.Equal("Räuchert, noch 8 Stunden", Larder.SmokeText(new SmokeView(SmokeStand.Smoking, SmokeSpace.Closed, 8)), "Text");
        Assert.Equal("Kein Rauch", Larder.SmokeText(new SmokeView(SmokeStand.NoSmoke)), "Text");
    }

    // ---------------- Auf dem Server ----------------

    /// <summary>Ein Platz mit freiem Himmel, Anna in der Mitte (Admin), auf Wunsch Bernd daneben.</summary>
    internal sealed class Rig : IDisposable // auch für DryingTests
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly GameClient? Bernd;
        public readonly List<string> Said = [];
        public readonly BlockPos Feet;

        public Rig(string dir, bool two = false, double fire = 1, bool weather = false)
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = fire, NaturalWeather = weather,
            });
            Server.Start();
            Server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            if (two) Bernd = GameClient.Connect("127.0.0.1", Server.Port, "Bernd", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Until(() => Anna.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            TestSite.ClearSky(Server, Anna, Feet, Pump);
        }

        public void Pump()
        {
            Anna.Poll(e => { if (e is ClientEvent.Chat c) Said.Add(c.Text); });
            Bernd?.Poll(_ => { });
        }

        public void Until(Func<bool> done, string what) => Assert.Eventually(done, Pump, what, 15000);

        /// <summary>Freier Platz: Boden aus Stein, darüber zwölf Blöcke Luft.</summary>
        public void Clear()
        {
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 4; dx++)
            for (int dy = -1; dy <= 11; dy++) blocks.Add((Feet.Offset(dx, dy, dz), dy < 0 ? BlockIds.Stone : BlockIds.Air));
            Server.SetBlocks([.. blocks]);
        }

        /// <summary>
        /// Pfanne am Boden, Gestell darüber, alles um (<paramref name="dx"/>, <paramref name="dz"/>): im Freien, nur mit Dach oder ringsum zu.
        /// </summary>
        public (BlockPos Pan, BlockPos Rack) Smoker(int dx, int dz, SmokeSpace space)
        {
            var pan = Feet.Offset(dx, 0, dz);
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                if (space != SmokeSpace.Open) blocks.Add((pan.Offset(x, 2, z), BlockIds.Planks));
                if (space == SmokeSpace.Closed && (x, z) != (0, 0)) blocks.AddRange([(pan.Offset(x, 0, z), BlockIds.Planks), (pan.Offset(x, 1, z), BlockIds.Planks)]);
            }
            blocks.Add((pan, BlockIds.SmokePan));
            blocks.Add((pan.Offset(0, 1, 0), Larder.Rack(0, space == SmokeSpace.Open ? RackHold.Straddles : RackHold.Hangs)));
            Server.SetBlocks([.. blocks]);
            return (pan, pan.Offset(0, 1, 0));
        }

        public void Hold(string name, GameClient who, ItemStack stack)
        {
            Server.SetSlotForTest(name, 0, stack);
            who.SelectSlot(0);
            Until(() => who.Inventory[0].Id == stack.Id && who.Inventory[0].Count == stack.Count, "in der Hand");
        }

        public void Hang(BlockPos rack, ItemStack stack)
        {
            Hold("Anna", Anna, stack);
            int before = Hanging(rack);
            Anna.UseBlock(rack, sneak: true);
            Until(() => Hanging(rack) == before + stack.Count, "hängt");
        }

        public void Light(BlockPos pan, ItemStack wood)
        {
            Hold("Anna", Anna, wood);
            Anna.UseBlock(pan, sneak: true);
            Until(() => Hanging(pan) == wood.Count, "Holz liegt darin");
            Hold("Anna", Anna, new ItemStack(BlockIds.Torch, 1));
            Anna.Ignite(pan, finish: false);
            Anna.Ignite(pan, finish: true);
            Until(() => Anna.World.GetBlock(pan) == BlockIds.SmokePanLit, "schwelt");
        }

        public int Hanging(BlockPos rack) => Server.SmokeForTest(rack)?.Slots.Sum(s => s.IsEmpty ? 0 : s.Count) ?? 0;
        public ItemStack[] Slots(BlockPos at) => Server.SmokeForTest(at)!.Value.Slots;
        public double[] Hours(BlockPos at) => Server.SmokeForTest(at)!.Value.Hours;
        public SmokeView View(BlockPos at) => Server.SmokeForTest(at)!.Value.View;

        public void Dispose()
        {
            Anna.Dispose();
            Bernd?.Dispose();
            Server.Dispose();
        }
    }

    internal static void In(Action<string> run)
    {
        string dir = MechanicsTests.TempDir();
        try { run(dir); }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    private static void Near(double expected, double actual, string what) => Assert.True(System.Math.Abs(expected - actual) < 0.4, $"{what}: {actual:0.00} statt {expected:0.00}");

    /// <summary>
    /// Was ein hellgrauer Block bei diesem Licht zurückwirft (linear, mittags, ohne direkte Sonne): dieselben Kurven und Farben wie im Shader der Blöcke
    /// (BlockMaterials: <c>shade_sky</c>, <c>block_light</c>), die auch der Rauch benutzt.
    /// </summary>
    private static (double R, double G, double B) Grey(double sky, double torch)
    {
        static double Smooth(double a, double b, double v)
        {
            double t = System.Math.Clamp((v - a) / (b - a), 0, 1);
            return t * t * (3 - 2 * t);
        }
        double falloff = 2.6 + (0.3 - 2.6) * Smooth(0.62, 0.92, sky);
        double s = System.Math.Max((0.025 + 0.975 * System.Math.Pow(sky, 1.35)) * System.Math.Pow(sky, falloff), 0.015) * (1 - SunShare), t = 0.025 + 0.975 * System.Math.Pow(torch, 2.8);
        return (System.Math.Max(0.8 * s, t), System.Math.Max(0.9 * s, 0.8 * t), System.Math.Max(1.14 * s, 0.56 * t));
    }

    private const double SunShare = 0.76; // SkyController.SunShare

    /// <summary>Der Rauch bekommt an jeder Stelle unter der Decke dasselbe Licht wie ein hellgrauer Block dort, in Stärke und Farbe.</summary>
    [Test]
    public static void SmokeIsLitLikeTheWallsBesideIt()
    {
        foreach (bool door in (bool[])[true, false])
            foreach (bool torch in (bool[])[true, false])
            {
                // Kammer 3 × 3 × 3 auf einer Platte, die Pfanne schwelt hinten; durch eine Holztür fällt Tageslicht
                var map = LightTests.Floor();
                var mid = new BlockPos(8, 101, 8);
                for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                for (int y = 0; y <= 3; y++)
                    if (x is -2 or 2 || z is -2 or 2 || y == 3) map.SetBlock(mid.Offset(x, y, z), BlockIds.Planks);
                if (door)
                    for (int y = 0; y < 2; y++) map.SetBlock(mid.Offset(0, y, 2), Doors.Make(BlockIds.WoodDoor, 0, false, y == 1));
                var pan = mid.Offset(0, 0, -1);
                map.SetBlock(pan, BlockIds.SmokePanLit);
                if (torch) map.SetBlock(mid.Offset(-1, 1, 1), BlockIds.TorchWall);
                var cells = new List<BlockPos>();
                for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    cells.Add(mid.Offset(x, 2, z));
                var light = SmokeLight.Of(map, pan, cells);
                double all = 0, allStone = 0;
                foreach (var c in cells)
                {
                    var (sky, block) = LightRegion.At(map, c.X, c.Y, c.Z);
                    float px = c.X - pan.X + 0.5f, pz = c.Z - pan.Z + 0.5f;
                    var smoke = Grey(light.SkyAt(px, pz), light.TorchAt(px, pz));
                    var stone = Grey(sky / 15.0, block / 15.0);
                    string where = $"{(door ? "mit" : "ohne")} Tür, {(torch ? "mit" : "ohne")} Fackel, Feld {c.X - mid.X} | {c.Z - mid.Z}: Himmel {sky}, Block {block}, Rauch {smoke.R:0.000} {smoke.G:0.000} {smoke.B:0.000}, Stein {stone.R:0.000} {stone.G:0.000} {stone.B:0.000}";
                    double sum = smoke.R + smoke.G + smoke.B, stoneSum = stone.R + stone.G + stone.B, tint = smoke.R / smoke.B / (stone.R / stone.B);
                    Assert.True(sum / stoneSum is > 0.65 and < 1.35, "so hell wie der Stein daneben: " + where);
                    Assert.True(tint is > 0.75 and < 1.33, "Rot zu Blau wie beim Stein daneben: " + where);
                    (all, allStone) = (all + sum, allStone + stoneSum);
                }
                Assert.True(all / allStone is > 0.85 and < 1.1, $"im Mittel so hell wie die Wände: {all / allStone:0.00}");
                if (!door) Assert.Equal(0f, light.SkyAt(1.5f, 1.5f), "ohne Tür kein Himmelslicht im Rauch");
            }
    }

    [Test]
    public static void ClosedChamberIsTwiceAsFastAsOpenSky() => In(dir =>
    {
        using var rig = new Rig(dir);
        rig.Clear();
        var closed = rig.Smoker(3, 0, SmokeSpace.Closed);
        var roofed = rig.Smoker(-1, -3, SmokeSpace.Roofed);
        var open = rig.Smoker(-1, 3, SmokeSpace.Open);
        foreach (var (pan, rack) in ((BlockPos, BlockPos)[])[closed, roofed, open])
        {
            rig.Hang(rack, new ItemStack(ItemIds.RawMeat, 1));
            rig.Hang(rack, new ItemStack(ItemIds.RawFillet, 2));
            rig.Light(pan, new ItemStack(ItemIds.Firewood, 12));
        }
        rig.Server.AgeSmokeForTest(6);
        Near(6, rig.Hours(closed.Rack)[0], "geschlossene Kammer");
        Near(4, rig.Hours(roofed.Rack)[0], "nur ein Dach");
        Near(3, rig.Hours(open.Rack)[0], "freier Himmel");
        Assert.Equal(new SmokeView(SmokeStand.Smoking, SmokeSpace.Closed, 6), rig.View(closed.Rack), "die Filets sind als Nächstes fertig");
        rig.Until(() => rig.Anna.Smoke.GetValueOrDefault(open.Rack) is { Stand: SmokeStand.Smoking, Space: SmokeSpace.Open, Hours: 18 }, "Anna sieht: im Freien noch 18 Stunden");
        rig.Until(() => rig.Anna.Displays.GetValueOrDefault(closed.Rack) is { } d && Larder.HangingStage(d[1]) == 2 && Larder.HangingStage(d[0]) == 1, "die Filets sind schon dunkler als das Fleisch");

        rig.Server.AgeSmokeForTest(6.5); // 12,5
        Assert.True(rig.Slots(closed.Rack)[1] is { Id: ItemIds.SmokedFish, Count: 2 } && rig.Slots(open.Rack)[1].Id == ItemIds.RawFillet, "Fisch ist in der Kammer fertig, im Freien nicht");
        Assert.Equal(1, rig.View(closed.Rack).Done, "ein Haken fertig");
        rig.Server.AgeSmokeForTest(12); // 24,5
        Assert.True(rig.Slots(closed.Rack)[0].Id == ItemIds.SmokedMeat && rig.Slots(roofed.Rack)[0].Id == ItemIds.RawMeat && rig.Slots(open.Rack)[0].Id == ItemIds.RawMeat, "Fleisch ist in der Kammer fertig");
        Assert.Equal(ItemIds.SmokedFish, rig.Slots(open.Rack)[1].Id, "Fisch jetzt auch im Freien");
        Assert.Equal(SmokeStand.Done, rig.View(closed.Rack).Stand, "alles fertig");
        rig.Server.AgeSmokeForTest(23); // 47,5
        Assert.True(rig.Slots(roofed.Rack)[0].Id == ItemIds.SmokedMeat && rig.Slots(open.Rack)[0].Id == ItemIds.RawMeat, "unter dem Dach nach anderthalbmal so langer Zeit");
        rig.Until(() => rig.Anna.Displays.GetValueOrDefault(closed.Rack) is { } d && d[0].Id == ItemIds.RawMeat && Larder.HangingStage(d[0]) == Larder.SmokeStages - 1, "fertig ist es am dunkelsten");

        // Mit leerer Hand abnehmen: je Klick ein Haken
        rig.Hold("Anna", rig.Anna, ItemStack.Empty);
        rig.Anna.UseBlock(closed.Rack);
        rig.Until(() => rig.Hanging(closed.Rack) == 2 && rig.Anna.Inventory.CountOf(ItemIds.SmokedMeat) == 1, "Räucherfleisch in der Hand");
        // Bricht man die Kammer auf, ist es nur noch ein Dach
        rig.Hang(closed.Rack, new ItemStack(ItemIds.RawMeat, 1));
        rig.Server.SetBlocks((closed.Pan.Offset(-1, 0, 0), BlockIds.Air), (closed.Pan.Offset(-1, 1, 0), BlockIds.Air));
        rig.Server.AgeSmokeForTest(0);
        Assert.Equal(SmokeSpace.Roofed, rig.View(closed.Rack).Space, "offene Wand");
    });

    [Test]
    public static void WithoutSmokeNothingHappens() => In(dir =>
    {
        using var rig = new Rig(dir);
        rig.Clear();
        var (pan, rack) = rig.Smoker(3, 0, SmokeSpace.Closed);
        rig.Hang(rack, new ItemStack(ItemIds.RawMeat, 2));
        Assert.Equal(SmokeStand.NoSmoke, rig.View(rack).Stand, "die Pfanne ist kalt");
        rig.Server.AgeSmokeForTest(10);
        Assert.Equal(0d, rig.Hours(rack)[0], "ohne Rauch steht der Fortschritt");

        // Ohne Holz geht sie nicht an
        rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.Torch, 1));
        rig.Anna.Ignite(pan, finish: false);
        rig.Anna.Ignite(pan, finish: true);
        rig.Until(() => rig.Said.Any(t => t.Contains("kein Holz")), "sagt, was fehlt");
        Assert.Equal(BlockIds.SmokePan, rig.Anna.World.GetBlock(pan), "bleibt aus");

        // Ein Scheit schwelt vier Stunden, danach geht nichts mehr weiter, und das Rohe altert wieder
        rig.Light(pan, new ItemStack(ItemIds.Firewood, 1));
        int stamp = rig.Slots(rack)[0].Data;
        rig.Server.AgeSmokeForTest(9);
        Near(Larder.SmolderHours(ItemIds.Firewood), rig.Hours(rack)[0], "so lang, wie das Holz reichte");
        rig.Until(() => rig.Anna.World.GetBlock(pan) == BlockIds.SmokePan, "die Pfanne ist aus");
        Assert.Equal(SmokeStand.NoSmoke, rig.View(rack).Stand, "kein Rauch");
        Assert.True(stamp <= 1 || rig.Slots(rack)[0].Data < stamp - 60, "fünf Stunden ohne Rauch zählen fürs Verderben");
        rig.Server.AgeSmokeForTest(5);
        Near(Larder.SmolderHours(ItemIds.Firewood), rig.Hours(rack)[0], "bleibt stehen");

        // Nadelholz braucht länger, Laubholz ist schneller
        double before = rig.Hours(rack)[0];
        rig.Light(pan, new ItemStack(Trees.LogOf(TreeKind.Pine), 1));
        rig.Server.AgeSmokeForTest(5);
        Near(before + 5 * Larder.SmokeQuality(Trees.LogOf(TreeKind.Pine)), rig.Hours(rack)[0], "Kiefer");

        // Eine Feuerstelle darunter ist heiß, macht aber keinen Rauch
        rig.Server.SetBlocks((pan, BlockIds.CampfireLit));
        rig.Server.AgeSmokeForTest(0);
        Assert.Equal(SmokeStand.TooHot, rig.View(rack).Stand, "zu heiß");
        rig.Server.SetBlocks((pan, BlockIds.Air), (rack, BlockIds.Air));
        rig.Until(() => !rig.Anna.Smoke.ContainsKey(pan) && !rig.Anna.Smoke.ContainsKey(rack), "abgeräumt, kein Text mehr");
    });

    [Test]
    public static void RainPutsOutOnlyTheOpenPan() => In(dir =>
    {
        using var rig = new Rig(dir, fire: 1000); // so löscht der erste Guss
        rig.Clear();
        var roofed = rig.Smoker(-1, -3, SmokeSpace.Roofed);
        var open = rig.Smoker(-1, 3, SmokeSpace.Open);
        rig.Light(roofed.Pan, new ItemStack(ItemIds.Firewood, 3));
        rig.Light(open.Pan, new ItemStack(ItemIds.Firewood, 3));
        rig.Anna.SendChat("/wetter regen");
        rig.Until(() => rig.Anna.World.GetBlock(open.Pan) == BlockIds.SmokePan, "der Regen löscht die offene Pfanne");
        Assert.Equal(2, rig.Slots(open.Pan)[0].Count, "das Holz darin bleibt");
        Assert.True(rig.View(roofed.Pan).Stand == SmokeStand.PanLit, "unter dem Dach schwelt es weiter");
    });

    [Test]
    public static void TwoPlayersShareARackAndBreakingReturnsEverything() => In(dir =>
    {
        using var rig = new Rig(dir, two: true);
        rig.Clear();
        var bernd = rig.Bernd!;
        bernd.SendMove(rig.Feet.Center, 0, 0);
        var pan = rig.Feet.Offset(2, 0, 0);
        var rack = pan.Offset(0, 1, 0);

        // Von Hand gesetzt: erst die Pfanne, das Gestell stellt sich darüber
        rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.SmokePan, 1));
        rig.Anna.RequestPlace(pan);
        rig.Until(() => rig.Anna.World.GetBlock(pan) == BlockIds.SmokePan, "Pfanne steht");
        rig.Hold("Anna", rig.Anna, new ItemStack(BlockIds.SmokeRack, 1));
        rig.Server.SetBlocks((rack.Offset(0, 2, 1), BlockIds.Stone));
        rig.Anna.RequestPlace(rack.Offset(0, 2, 0));
        rig.Until(() => rig.Said.Any(t => t.Contains("Räuchergestell braucht")), "an einer einzelnen Wand hält es nicht");
        rig.Server.SetBlocks((rack.Offset(0, 2, 1), BlockIds.Air));
        rig.Anna.RequestPlace(rack);
        rig.Until(() => Larder.IsRack(rig.Anna.World.GetBlock(rack)) && Larder.RackHoldOf(rig.Anna.World.GetBlock(rack)) == RackHold.Straddles, "Gestell steht über der Pfanne");
        rig.Light(pan, new ItemStack(ItemIds.Firewood, 3));

        // Beide hängen gleichzeitig auf, Klick um Klick
        rig.Hold("Anna", rig.Anna, new ItemStack(ItemIds.RawMeat, 8));
        rig.Hold("Bernd", bernd, new ItemStack(ItemIds.RawMeat, 12));
        for (int i = 0; i < 12; i++)
        {
            rig.Anna.UseBlock(rack);
            bernd.UseBlock(rack);
        }
        rig.Until(() => rig.Hanging(rack) == Larder.Hooks * Larder.PerHook, "voll");
        rig.Until(() => rig.Anna.Inventory[0].Count + bernd.Inventory[0].Count == 20 - Larder.Hooks * Larder.PerHook, "keines doppelt, keines weg");
        Assert.True(rig.Slots(rack).All(s => s is { Id: ItemIds.RawMeat, Count: Larder.PerHook }), "vier an jedem Haken");
        rig.Until(() => rig.Anna.Smoke.TryGetValue(rack, out var x) && bernd.Smoke.TryGetValue(rack, out var y) && x == y && x.Stand == SmokeStand.Smoking, "beide lesen dasselbe");

        // Beide nehmen gleichzeitig ab: jeder Haken nur einmal
        rig.Hold("Anna", rig.Anna, ItemStack.Empty);
        rig.Hold("Bernd", bernd, ItemStack.Empty);
        rig.Anna.UseBlock(rack);
        bernd.UseBlock(rack);
        rig.Until(() => rig.Hanging(rack) == 8, "zwei Haken leer");
        rig.Until(() => rig.Anna.Inventory.CountOf(ItemIds.RawMeat) == 4 && bernd.Inventory.CountOf(ItemIds.RawMeat) == 4, "jeder hat vier");

        // Ein Haken wird fertig, dann abbauen: alles kommt heraus, auch das Holz
        rig.Hang(rack, new ItemStack(ItemIds.RawFillet, 3));
        int All(ushort id) => rig.Server.LooseItemCount(id) + rig.Anna.Inventory.CountOf(id) + bernd.Inventory.CountOf(id);
        int meat = All(ItemIds.RawMeat), wood = rig.Slots(pan)[0].Count;
        Assert.True(wood is 1 or 2, "ein Scheit schwelt, der Rest liegt da");
        rig.Anna.RequestBreak(rack);
        rig.Anna.RequestBreak(pan);
        rig.Until(() => rig.Anna.World.GetBlock(rack) == BlockIds.Air && rig.Anna.World.GetBlock(pan) == BlockIds.Air, "abgebaut");
        rig.Until(() => All(ItemIds.RawMeat) == meat + 8 && All(ItemIds.RawFillet) == 3 && All(ItemIds.Firewood) == wood && All(BlockIds.SmokeRack) == 1 && All(BlockIds.SmokePan) == 1, "alles wieder da");
    });

    /// <summary>Ohne Decke sucht sich das Gestell einen anderen Halt; gibt es keinen, fällt es samt dem, was daran hängt.</summary>
    [Test]
    public static void WithoutAnyHoldTheRackFallsWithItsMeat() => In(dir =>
    {
        using var rig = new Rig(dir);
        rig.Clear();
        BlockPos high = rig.Feet.Offset(2, 3, 0), low = rig.Feet.Offset(-2, 0, 0);
        rig.Server.SetBlocks((high.Offset(0, 1, 0), BlockIds.Planks), (high, Larder.Rack(0, RackHold.Hangs)), (low.Offset(0, 1, 0), BlockIds.Planks), (low, Larder.Rack(0, RackHold.Hangs)));
        rig.Until(() => Larder.IsRack(rig.Anna.World.GetBlock(low)), "beide hängen");
        rig.Hang(high, new ItemStack(ItemIds.RawMeat, 4));
        rig.Hang(low, new ItemStack(ItemIds.RawMeat, 3));

        rig.Server.SetBlocks((high.Offset(0, 1, 0), BlockIds.Air), (low.Offset(0, 1, 0), BlockIds.Air));
        rig.Until(() => rig.Anna.World.GetBlock(high) == BlockIds.Air, "das hohe fällt");
        rig.Until(() => rig.Anna.World.GetBlock(low) == Larder.Rack(0, RackHold.Stands), "das niedrige steht jetzt auf dem Boden");
        int All(ushort id) => rig.Server.LooseItemCount(id) + rig.Anna.Inventory.CountOf(id);
        rig.Until(() => All(ItemIds.RawMeat) == 4 && All(BlockIds.SmokeRack) == 1, "Gestell und Fleisch liegen da");
        Assert.True(rig.Hanging(low) == 3, "am anderen hängt noch alles");
    });

    [Test]
    public static void SmokingGoesOnAfterSavingInTheMiddle() => In(dir =>
    {
        BlockPos pan, rack;
        ItemStack fish = new(Fishes.Get(FishKind.Pike).Item, 1, 0, FishItems.Big);
        using (var rig = new Rig(dir))
        {
            rig.Clear();
            (pan, rack) = rig.Smoker(3, 0, SmokeSpace.Closed);
            rig.Hang(rack, new ItemStack(ItemIds.Cheese, 3));
            rig.Hang(rack, fish);
            rig.Light(pan, new ItemStack(ItemIds.Firewood, 5));
            rig.Server.AgeSmokeForTest(7);
            Near(7, rig.Hours(rack)[0], "mittendrin");
        }
        using (var rig = new Rig(dir))
        {
            rig.Until(() => rig.Server.SmokeForTest(rack) is not null, "Gestell geladen");
            Near(7, rig.Hours(rack)[0], "Käse nach dem Laden");
            Near(7, rig.Hours(rack)[1], "Fisch nach dem Laden");
            Assert.True(rig.Slots(rack)[0] is { Id: ItemIds.Cheese, Count: 3 } && rig.Slots(rack)[1].Extra == FishItems.Big, "Stücke wie vorher");
            rig.Until(() => rig.Anna.Smoke.GetValueOrDefault(rack) is { Stand: SmokeStand.Smoking, Hours: 5 }, "der Text ist nach dem Beitritt da");
            rig.Server.AgeSmokeForTest(5.5);
            Assert.True(rig.Slots(rack)[0] is { Id: ItemIds.SmokedCheese, Count: 3 }, "Käse fertig");
            Assert.True(rig.Slots(rack)[1].Id == ItemIds.SmokedFish && rig.Slots(rack)[1].Count == FishItems.FilletsOf(fish) && FishItems.FilletsOf(fish) > 1, "aus einem großen Fisch werden mehrere Stücke");
            rig.Until(() => rig.Anna.Displays.GetValueOrDefault(rack) is { } d && d[1].Id == fish.Id && Larder.HangingStage(d[1]) == Larder.SmokeStages - 1, "am Haken sieht er weiter aus wie ein Hecht, nur dunkel");
        }
    });

    private sealed class Space : Dictionary<(int, int, int), ushort>, IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => TryGetValue((x, y, z), out var id) ? id : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }
}
