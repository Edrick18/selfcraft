using System.Net;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Schlafen: Schlafsäcke und Betten, nur nachts, Zeitraffer, Wärme, Hunger, was weckt, Wiedereinstieg am Bett.</summary>
public static class SleepTests
{
    /// <summary>Ein Server mit Anna (und auf Wunsch Bert) auf ebenem Steinboden; <paramref name="body"/> bekommt alles in die Hand.</summary>
    internal static void Run(bool second, Action<GameServer, GameClient, GameClient?, BlockPos, Action> body)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            using var b = second ? GameClient.Connect("127.0.0.1", server.Port, "Bert", TimeSpan.FromSeconds(10)) : null;
            void Pump() { a.Poll(_ => { }); b?.Poll(_ => { }); }
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 12; dx++)
            {
                blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
                for (int dy = 0; dy <= 3; dy++) blocks.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            server.SetBlocks([.. blocks]);
            Assert.Eventually(() => a.World.GetBlock(feet.Offset(12, 0, 4)) == BlockIds.Air && a.World.GetBlock(feet.Offset(0, -1, 0)) == BlockIds.Stone, Pump, "Boden steht");
            server.AirTemperatureForTest = 10;
            body(server, a, b, feet, Pump);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    /// <summary>Ein Schlafplatz an <paramref name="at"/>; ein Bett bekommt dazu das Kopfteil in Richtung <paramref name="facing"/>.</summary>
    internal static void Put(GameServer server, GameClient a, BlockPos at, ushort block, int facing, Action pump)
    {
        ushort id = Facings.Make(block, facing);
        server.SetBlockForTest(at, id);
        Assert.Eventually(() => a.World.GetBlock(at) == id, pump, "Schlafplatz steht");
        if (HeadAt(at, id) is { } head)
        {
            server.SetBlockForTest(head.Pos, head.Id);
            Assert.Eventually(() => a.World.GetBlock(head.Pos) == head.Id, pump, "Kopfteil steht");
        }
    }

    private static (BlockPos Pos, ushort Id)? HeadAt(BlockPos foot, ushort id) => Sleeping.Partner(foot, id);

    internal static void Sleep(GameServer server, GameClient a, string name, BlockPos at, Action pump)
    {
        server.SetTimeOfDayForTest(23);
        Assert.Eventually(() => server.TotalDays > 0 && a.Calendar.HourOfDay is > 22 and < 24.5 || a.Calendar.HourOfDay < 1, pump, "es ist Nacht");
        server.SetTirednessForTest(name, 12);
        a.UseBlock(at);
        Assert.Eventually(() => server.IsSleepingForTest(name) && a.Sleeping is not null, pump, "schläft");
    }

    internal static void Wake(GameServer server, GameClient a, string name, Action pump)
    {
        a.WakeUp();
        Assert.Eventually(() => !server.IsSleepingForTest(name) && a.Sleeping is null, pump, "steht auf");
    }

    [Test]
    public static void ValuesAndIdsAreConsistent()
    {
        var spots = Sleeping.Spots.Where(x => x.Epoch == 0).ToArray(); // die Betten je Epoche prüft BedEpochTests
        Assert.Equal(5, spots.Length, "fünf Schlafplätze der Steinzeit: drei Schlafsäcke, zwei Betten");
        for (int i = 0; i < spots.Length; i++)
        {
            var spot = spots[i];
            Assert.Equal((ushort)(BlockIds.StrawBag + 4 * i), spot.First, $"{spot.Name}: Kennungen folgen in Vierern");
            for (int f = 0; f < 4; f++)
            {
                ushort id = (ushort)(spot.First + f);
                Assert.True(Sleeping.Of(id) == spot && Sleeping.Base(id) == spot.First && Sleeping.Facing(id) == f, $"{spot.Name} {f}: Tabelle");
                Assert.True(Facings.Has(id) && Facings.Base(id) == spot.First && Facings.Of(id) == f, $"{spot.Name} {f}: Richtung");
                var def = BlockRegistry.Get(id);
                Assert.True(def.Render == RenderKind.Model && def.Interactable && def.NeedsSupport && def.Name == spot.Name, $"{spot.Name} {f}: Block");
                Assert.True(def.Drop == spot.First && !BlockRegistry.IsSolid(id), $"{spot.Name} {f}: gibt sich selbst, man geht hindurch");
                Assert.True(ItemRegistry.Exists(spot.First) && ItemCatalog.Listed.Any(d => d.Id == id) == (f == 0), $"{spot.Name} {f}: nur die erste Kennung ist ein Gegenstand");
            }
        }
        // Alle Schlafplätze haben ein Kopfteil mit eigenen vier Kennungen hinter allen Fußteilen; es ist kein Gegenstand und gibt das Ganze zurück
        foreach (var spot in spots)
            for (int f = 0; f < 4; f++)
            {
                ushort foot = (ushort)(spot.First + f), head = (ushort)(spot.HeadFirst + f);
                Assert.True(spot.HeadFirst >= BlockIds.StrawBedHead && Sleeping.IsHead(head) && !Sleeping.IsFoot(head) && Sleeping.IsFoot(foot) && !Sleeping.IsHead(foot), $"{spot.Name} {f}: Fuß und Kopf");
                Assert.True(Sleeping.Of(head) == spot && Sleeping.Base(head) == spot.HeadFirst && Sleeping.Facing(head) == f, $"{spot.Name} {f}: Kopfteil in der Tabelle");
                var def = BlockRegistry.Get(head);
                Assert.True(def.Render == RenderKind.Model && def.Interactable && def.NeedsSupport && def.Name == spot.Name && def.Drop == spot.First && !BlockRegistry.IsSolid(head), $"{spot.Name} {f}: Kopfteil-Block");
                Assert.True(!ItemCatalog.Listed.Any(d => d.Id == head), $"{spot.Name} {f}: das Kopfteil ist kein Gegenstand");
                var origin = new BlockPos(10, 70, 10);
                var (dx, dz) = Facings.Dir(f);
                Assert.True(Sleeping.Partner(origin, foot) == (origin.Offset(dx, 0, dz), head), $"{spot.Name} {f}: das Kopfteil liegt in Richtung {Facings.Name(f)}");
                Assert.True(Sleeping.Partner(origin.Offset(dx, 0, dz), head) == (origin, foot), $"{spot.Name} {f}: das Fußteil liegt dahinter");
            }
        Assert.True(spots.All(x => x.HeadFirst != 0 && Sleeping.Partner(new BlockPos(0, 0, 0), x.First) is not null), "Schlafsäcke und Betten sind zwei Blöcke lang");
        var bases = spots.SelectMany(x => new[] { (int)x.First, x.HeadFirst }).OrderBy(x => x).ToList();
        Assert.True(bases.Select((b, i) => b == BlockIds.StrawBag + 4 * i).All(ok => ok) && bases.Count == 10, "Fuß- und Kopfteile füllen die Kennungen 625 bis 664 ohne Lücke");
        Assert.True(Sleeping.Spots.Select(x => x.Surface).All(h => h is > 2 and < 12), "die Liegeflächen sind niedrig und liegen im Block");
        Assert.True(spots.Where(x => !x.SetsSpawn).Select(x => x.Surface).SequenceEqual(spots.Where(x => !x.SetsSpawn).Select(x => x.Surface).Order()), "je besser der Sack, desto dicker");
        Assert.True(BlockDrops.Roll((ushort)(BlockIds.FeatherBedHead + 3), null, new Random(1)).Single() is { Id: BlockIds.FeatherBed, Count: 1 }, "das Kopfteil gibt das ganze Bett");
        Assert.True(BlockDrops.Roll((ushort)(BlockIds.DownBagHead + 2), null, new Random(1)).Single() is { Id: BlockIds.DownBag, Count: 1 }, "das Kopfteil gibt den ganzen Schlafsack");
        Assert.True(!Sleeping.Is((ushort)(BlockIds.StrawBag - 1)) && !Sleeping.Is((ushort)(BlockIds.StrawBag + 40)), "die Grenzen stimmen");
        // wer mehr kostet, wärmt mehr und zehrt weniger; nur der Strohsack zerfällt, nur Betten setzen den Wiedereinstieg
        foreach (var (worse, better) in new[] { (0, 1), (1, 2), (3, 4), (2, 4) })
        {
            var w = spots[worse];
            var b = spots[better];
            Assert.True(b.Warmth >= w.Warmth && b.Hunger <= w.Hunger && (b.Warmth > w.Warmth || b.Hunger < w.Hunger), $"{b.Name} ist besser als {w.Name}");
        }
        Assert.True(spots[3].Warmth >= spots[1].Warmth && spots[3].Hunger <= spots[1].Hunger, "das einfache Bett ist mindestens so gut wie der Fellschlafsack");
        Assert.True(Sleeping.Spots.Count(s => !s.Reusable) == 1 && !spots[0].Reusable, "nur der Strohsack zerfällt");
        Assert.True(spots.Where(s => s.SetsSpawn).Select(s => s.Name).SequenceEqual(["Strohbett", "Federbett"]), "nur Betten merken sich den Wiedereinstieg");
        Assert.True(Sleeping.IsDark(0.1) && !Sleeping.IsDark(0.9), "Nacht und Tag");
        Assert.True(Sleeping.IsTired(8.5) && !Sleeping.IsTired(8), "müde erst über acht (Vintage Story)");
        Assert.True(Sleeping.ByKey("straw_bed").Efficiency == 0.58 && Sleeping.ByKey("box_bed").Efficiency == 0.71 && Sleeping.ByKey("spring_bed").Efficiency == 0.79,
            "Heulager, Holzbett und bestes Bett wie in Vintage Story");
        Assert.True(BlockDrops.Roll((ushort)(BlockIds.FurBag + 2), null, new Random(1)).Single() is { Id: BlockIds.FurBag, Count: 1 }, "der Sack kommt als Gegenstand zurück");
    }

    [Test]
    public static void RecipesAreCraftable()
    {
        (ushort Out, int[] Amounts)[] wanted =
        [
            (BlockIds.StrawBag, [6, 2]), (BlockIds.FurBag, [6, 2]), (BlockIds.DownBag, [8, 3, 2]), (BlockIds.StrawBed, [8, 8, 8]), (BlockIds.FeatherBed, [6, 8, 3]),
        ];
        foreach (var (output, amounts) in wanted)
        {
            var r = Recipes.All.Single(x => x.Output.Id == output);
            Assert.True(r.Output.Count == 1 && r.Inputs.Length == amounts.Length && r.Inputs.All(ItemRegistry.Exists), $"{ItemRegistry.Get(output).Name}: Zutaten gibt es");
            for (int i = 0; i < amounts.Length; i++) Assert.Equal(amounts[i], r.Amount(i), $"{ItemRegistry.Get(output).Name}: Menge {i}");
            Assert.True(r.Cells.Length == r.Inputs.Length, $"{ItemRegistry.Get(output).Name}: Form ergibt Felder");
        }
        Assert.Equal(Recipes.All.Count, Recipes.All.Select(r => r.Id).Distinct().Count(), "Rezeptnummern sind einmalig");
        // nur dieselbe Menge an einer Stelle schlägt an: weniger Stroh reicht nicht
        Assert.True(Recipes.All.Single(r => r.Output.Id == BlockIds.StrawBag).Inputs[0] == ItemIds.DryGrass, "Strohsack aus Trockengras");
    }

    [Test]
    public static void ModelsAndTilesAreComplete()
    {
        foreach (var spot in Sleeping.Spots.Where(x => x.Epoch == 0))
        {
            IReadOnlyList<ModelBox>? north = null;
            ushort[] parts = spot.HeadFirst == 0 ? [spot.First] : [spot.First, spot.HeadFirst];
            foreach (ushort part in parts)
            for (int f = 0; f < 4; f++)
            {
                var boxes = Models.Block((ushort)(part + f));
                Assert.True(boxes is { Count: >= 3 }, $"{spot.Name} {f}: hat ein Modell");
                foreach (var b in boxes!)
                {
                    Assert.True(b.X0 >= 0 && b.Y0 >= 0 && b.Z0 >= 0 && b.X1 <= 16 && b.Y1 <= 16 && b.Z1 <= 16 && b.X1 > b.X0 && b.Y1 > b.Y0 && b.Z1 > b.Z0,
                        $"{spot.Name} {f}: Box liegt im Block");
                    Assert.True(b.Tile >= 0 && b.Tile < BlockRegistry.TileCount, $"{spot.Name} {f}: Kachel");
                }
                if (f == 0 && part == spot.First) north = boxes;
                if (Sleeping.IsFoot((ushort)(part + f))) continue; // das Fußteil hat kein Kopfende
                // das Kopfende (das Kissen, die oberste Box) zeigt in die Richtung des Blocks
                var top = boxes.OrderByDescending(b => b.Y1).First();
                double cx = (top.X0 + top.X1) / 2, cz = (top.Z0 + top.Z1) / 2;
                Assert.True(f switch { 0 => cz < 8, 1 => cx > 8, 2 => cz > 8, _ => cx < 8 }, $"{spot.Name} {f}: Kopfende zeigt in Richtung {Facings.Name(f)}");
            }
            if (spot.HeadFirst != 0)
            {
                // ein Schlafplatz aus zwei Blöcken (nach Norden: Kopfteil im Norden, Fußteil südlich davon): der Körper läuft über die gemeinsame Kante,
                // bei Betten in Matratzenhöhe; die Liegefläche ist so hoch wie in der Tabelle
                var head = Models.Block(spot.HeadFirst)!;
                var foot = Models.Block(spot.First)!;
                float surface = spot.Surface;
                Assert.True(head.Any(b => b.Z1 == 16 && b.Y1 >= surface - 1) && foot.Any(b => b.Z0 == 0 && b.Y1 >= surface - 1), $"{spot.Name}: der Körper geht über die Kante beider Blöcke");
                Assert.True(head.Max(b => b.Y1) >= surface && foot.Max(b => b.Y1) >= surface, $"{spot.Name}: die Liegefläche ragt bis zur Höhe der Tabelle");
                if (spot.SetsSpawn) Assert.True(head.Any(b => b.Z0 <= 0.5f && b.Y1 >= 10), $"{spot.Name}: Kopfbrett am Kopfende");
                else Assert.True(foot.Any(b => b.Z1 > 14 && b.Z1 <= 16) && head.All(b => b.Z0 >= 1), $"{spot.Name}: Fußende abgerundet vor der Kante, Kapuze am Kopfende");
            }
            var item = BlockRegistry.Get(spot.First).ItemTile;
            Assert.True(Enumerable.Range(0, 256).Count(i => TextureAtlas.Pixel(item, i % 16, i / 16).A > 0) > 40, $"{spot.Name}: Symbol zeigt etwas");
            Assert.True(north!.Any(b => b.Tile == BlockRegistry.Get(spot.First).TileSide || b.Tile == BlockRegistry.TileQuilt || b.Tile == BlockRegistry.TileFurPelt), $"{spot.Name}: Stoff im Modell");
        }
        foreach (int tile in new[] { BlockRegistry.TileFurPelt, BlockRegistry.TileQuilt, BlockRegistry.TileStrawMat })
            Assert.True(Enumerable.Range(0, 256).All(i => TextureAtlas.Pixel(tile, i % 16, i / 16).A == 255), "Stoffkacheln sind ganz gefüllt");
    }

    [Test]
    public static void MessagesAndStorageRoundTrip()
    {
        foreach (IMessage m in new IMessage[] { new SleepMsg(true, new BlockPos(3, 70, -2), 2), new SleepMsg(false, new BlockPos(0, 0, 0), 0), new WakeUpMsg(), new TimeMsg(40.5, 24),
            new PlayerSleepMsg(7, true, 3), new PlayerSleepMsg(2, false, 0) })
        {
            var back = Protocol.Decode(Protocol.Encode(m).AsSpan(4));
            Assert.Equal(m, back, $"Nachricht {m.GetType().Name}");
        }
        Assert.Equal(1f, new TimeMsg(1).Rate, "ohne Angabe läuft die Zeit normal");

        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var storage = new WorldStorage(dir);
            storage.SavePlayer("Anna", new PlayerData { Bed = [5, 70, -9] });
            Assert.True(new WorldStorage(dir).LoadPlayer("Anna")!.Bed is [5, 70, -9], "das Bett bleibt gespeichert");
            storage.SavePlayer("Bert", new PlayerData());
            Assert.True(new WorldStorage(dir).LoadPlayer("Bert")!.Bed is null, "ohne Bett bleibt es leer");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Test]
    public static void SleepingCostsLessHunger()
    {
        var awake = new Vitals(new WorldSettings());
        var asleep = new Vitals(new WorldSettings());
        var list = new List<(float, DamageCause)>();
        float start = awake.Satiety;
        for (int i = 0; i < 2000; i++)
        {
            awake.Tick(0.05, new VitalsInput(0, false, 15, 15), list);
            asleep.Tick(0.05, new VitalsInput(0, false, 15, 15, false, 0.4), list);
        }
        double lostAwake = start - awake.Satiety, lostAsleep = start - asleep.Satiety;
        Assert.True(lostAwake > 20 && System.Math.Abs(lostAsleep / lostAwake - 0.4) < 0.02, $"im Schlaf zehrt man nur zu 40 % (wach {lostAwake:0.0}, schlafend {lostAsleep:0.0})");
    }

    [Test]
    public static void SleepsOnlyAtNightAndTimeRaces() => Run(false, (server, a, _, feet, pump) =>
    {
        var chats = new List<string>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); }); }
        var bag = feet.Offset(2, 0, 0);
        Put(server, a, bag, BlockIds.StrawBag, 1, Pump);

        server.SetTimeOfDayForTest(12);
        Assert.Eventually(() => a.Calendar.HourOfDay is > 11 and < 13, Pump, "Mittag");
        a.UseBlock(bag);
        Assert.Eventually(() => chats.Any(c => c.Contains("nicht müde")), Pump, "am Tag will man nicht schlafen");
        Assert.True(!server.IsSleepingForTest("Anna") && a.Sleeping is null, "am Tag schläft man nicht");

        Sleep(server, a, "Anna", bag, Pump);
        var bagHead = bag.Offset(1, 0, 0); // nach Osten: das Kopfteil liegt östlich, dort liegt man
        Assert.True(a.Sleeping is { } s && s.Pos == bagHead && s.Facing == 1, "der Client weiß, wo und wie man liegt (auf dem Kopfteil)");
        Assert.Eventually(() => server.TimeRate == Sleeping.TimeScale && a.TimeRate == Sleeping.TimeScale, Pump, "alle schlafen: Zeitraffer");
        double before = server.TotalDays;
        var until = DateTime.UtcNow.AddSeconds(1);
        while (DateTime.UtcNow < until) { Pump(); Thread.Sleep(20); }
        double passed = server.TotalDays - before;
        Assert.True(passed > a.Calendar.DaysPerSecond * 1.0 * 12, $"die Zeit läuft schneller ({passed / a.Calendar.DaysPerSecond:0.0} s Spielzeit in einer Sekunde)");
        Assert.True((server.PositionForTest("Anna")!.Value - new Vec3d(bagHead.X + 0.5, bagHead.Y, bagHead.Z + 0.5)).Length < 0.1, "man liegt auf dem Schlafplatz");

        Wake(server, a, "Anna", Pump);
        Assert.Eventually(() => server.TimeRate == 1 && a.TimeRate == 1, Pump, "wieder normale Zeit");
        Assert.True(a.World.GetBlock(bag) == Facings.Make(BlockIds.StrawBag, 1) && a.World.GetBlock(bagHead) == Facings.Make(BlockIds.StrawBagHead, 1), "kurz geschlafen: der Strohsack hält noch");
    });

    [Test]
    public static void StrawBagCrumblesOthersStay() => Run(false, (server, a, _, feet, pump) =>
    {
        var chats = new List<string>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); }); }
        foreach (var spot in Sleeping.Spots.Take(3))
        {
            var at = feet.Offset(2, 0, 0);
            Put(server, a, at, spot.First, 0, Pump);
            server.SetTimeOfDayForTest(4);
            Assert.Eventually(() => a.Calendar.HourOfDay is > 3.5 and < 5, Pump, "tief in der Nacht");
            a.UseBlock(at);
            Assert.Eventually(() => server.IsSleepingForTest("Anna"), Pump, $"{spot.Name}: schläft");
            server.PassDaysForTest(1.6 / 24); // eine gute Stunde und mehr
            Thread.Sleep(100);
            Wake(server, a, "Anna", Pump);
            if (!spot.Reusable)
            {
                var bagHead = at.Offset(0, 0, -1); // nach Norden
                Assert.Eventually(() => a.World.GetBlock(at) == BlockIds.Air && a.World.GetBlock(bagHead) == BlockIds.Air, Pump, $"{spot.Name}: zerfällt nach der Nacht, beide Teile");
                Assert.Eventually(() => chats.Any(c => c.Contains("zerfallen")), Pump, "ein Hinweis sagt es");
            }
            else
            {
                Thread.Sleep(300);
                Pump();
                Assert.True(Sleeping.Of(a.World.GetBlock(at)) == spot, $"{spot.Name}: bleibt liegen");
                // mit Linksklick nimmt man ihn wieder mit: er kommt als Gegenstand zurück
                a.RequestBreak(at);
                Assert.Eventually(() => server.LooseItemCount(spot.First) == 1, Pump, $"{spot.Name}: lässt sich mitnehmen");
            }
            server.SetBlockForTest(at, BlockIds.Air);
            Assert.Eventually(() => a.World.GetBlock(at) == BlockIds.Air, Pump, "aufgeräumt");
        }
    });

    [Test]
    public static void RestedWakesYou() => Run(false, (server, a, _, feet, pump) =>
    {
        var chats = new List<string>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); }); }
        var bag = feet.Offset(2, 0, 0);
        Put(server, a, bag, BlockIds.FurBag, 0, Pump);
        // auch bei Tag, wenn man müde genug ist
        server.SetTimeOfDayForTest(12);
        server.SetTirednessForTest("Anna", 9);
        a.UseBlock(bag);
        Assert.Eventually(() => server.IsSleepingForTest("Anna"), Pump, "schläft am Mittag");
        double fell = server.TotalDays;
        Assert.Eventually(() => !server.IsSleepingForTest("Anna") && a.Sleeping is null, Pump, "ausgeschlafen wacht man auf", 30000);
        double hours = (server.TotalDays - fell) * 24, expected = 9 * Sleeping.ByKey("fur_bag").Efficiency;
        Assert.True(System.Math.Abs(hours - expected) < 1.5, $"nach {hours:0.0} h statt etwa {expected:0.0} h");
        Assert.True(server.TirednessForTest("Anna") < 0.5, "nicht mehr müde");
        a.UseBlock(bag);
        Assert.Eventually(() => chats.Any(c => c.Contains("nicht müde")), Pump, "gleich wieder geht es nicht");
    });

    [Test]
    public static void WarmthComesFromTheSpot() => Run(false, (server, a, _, feet, pump) =>
    {
        server.AirTemperatureForTest = -12;
        var at = feet.Offset(2, 0, 0);
        foreach (var spot in Sleeping.Spots.Where(x => !x.Upper)) // die obere Liege prüft BedEpochTests
        {
            server.SetBodyTemperatureForTest("Anna", 37);
            // Hängematten brauchen an beiden Enden eine Wand
            (BlockPos Pos, ushort Id)[] walls = spot.Hanging ? [(at.Offset(0, 0, -1), BlockIds.Stone), (at.Offset(0, 0, 2), BlockIds.Stone)] : [];
            if (walls.Length > 0) server.SetBlocks(walls);
            Put(server, a, at, spot.First, 2, pump);
            Assert.Eventually(() => server.BodyForTest("Anna") is { } b && System.Math.Abs(b.Felt - -12) < 0.01, pump, "wach: die Luft zählt");
            // am Fußende des Truhenbetts geht die Truhe auf, geschlafen wird am Kopfteil
            Sleep(server, a, "Anna", spot.Storage > 0 ? Sleeping.Partner(at, Facings.Make(spot.First, 2))!.Value.Pos : at, pump);
            Assert.Eventually(() => server.BodyForTest("Anna") is { } b && System.Math.Abs(b.Felt - (-12 + spot.Warmth)) < 0.01, pump,
                $"{spot.Name}: wärmt um {spot.Warmth} Grad");
            Wake(server, a, "Anna", pump);
            Assert.Eventually(() => server.BodyForTest("Anna") is { } b && System.Math.Abs(b.Felt - -12) < 0.01, pump, "wieder wach: nur die Luft");
            server.SetBlockForTest(at, BlockIds.Air);
            Assert.Eventually(() => a.World.GetBlock(at) == BlockIds.Air, pump, "weg");
            if (walls.Length > 0) server.SetBlocks([.. walls.Select(w => (w.Pos, BlockIds.Air))]);
        }
    });

    [Test]
    public static void ColdAndHungerWakeYou() => Run(false, (server, a, _, feet, pump) =>
    {
        var chats = new List<string>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); }); }
        var at = feet.Offset(2, 0, 0);
        Put(server, a, at, BlockIds.FurBag, 0, Pump);
        server.SetTimeOfDayForTest(23);
        Assert.Eventually(() => a.Calendar.HourOfDay is > 22.5 or < 1, Pump, "Nacht");

        // mit leerem Magen kommt man nicht zur Ruhe
        server.SetSatietyForTest("Anna", 40);
        a.UseBlock(at);
        Assert.Eventually(() => chats.Any(c => c.Contains("leerem Magen")), Pump, "Hunger hält vom Einschlafen ab");
        Assert.True(!server.IsSleepingForTest("Anna"), "nicht eingeschlafen");

        // schläft man mit knappem Magen ein, weckt einen der Hunger
        server.SetSatietyForTest("Anna", 140);
        a.UseBlock(at);
        Assert.Eventually(() => server.IsSleepingForTest("Anna"), Pump, "eingeschlafen");
        Assert.Eventually(() => !server.IsSleepingForTest("Anna"), Pump, "der Hunger weckt", 20000);
        Assert.Eventually(() => chats.Any(c => c.Contains("Magen knurrt")), Pump, "Hinweis zum Hunger");
        Assert.True(server.SatietyForTest("Anna") < Sleeping.WakeHungry + 0.5f && server.SatietyForTest("Anna") > 0, "geweckt, bevor man verhungert");

        // zu kalt: mit unterkühltem Körper schläft man nicht ein, und eisige Luft weckt einen
        server.SetSatietyForTest("Anna", 1400);
        server.AirTemperatureForTest = -30;
        server.SetBodyTemperatureForTest("Anna", 33.5f);
        server.SetTirednessForTest("Anna", 12); // der Hunger weckte nach Stunden: wieder müde
        a.UseBlock(at);
        Assert.Eventually(() => chats.Any(c => c.Contains("zu kalt")), Pump, "Kälte hält vom Einschlafen ab");
        server.SetBodyTemperatureForTest("Anna", 34.3f);
        a.UseBlock(at);
        Assert.Eventually(() => server.IsSleepingForTest("Anna"), Pump, "eingeschlafen im Frost");
        Assert.Eventually(() => !server.IsSleepingForTest("Anna"), Pump, "die Kälte weckt", 20000);
        Assert.Eventually(() => chats.Any(c => c.Contains("frierst")), Pump, "Hinweis zur Kälte");
    });

    [Test]
    public static void DamageAndDangerWakeYou() => Run(false, (server, a, _, feet, pump) =>
    {
        var chats = new List<string>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); }); }
        var at = feet.Offset(2, 0, 0);
        Put(server, a, at, BlockIds.StrawBag, 0, Pump);

        // ein Wolf in der Nähe: kein Einschlafen
        int wolf = server.SpawnWildForTest(EntityKind.Wolf, feet.Offset(8, 0, 2).Center);
        server.SetTimeOfDayForTest(23);
        Assert.Eventually(() => a.Calendar.HourOfDay is > 22.5 or < 1, Pump, "Nacht");
        a.UseBlock(at);
        Assert.Eventually(() => chats.Any(c => c.Contains("Wolf")), Pump, "ein Wolf in der Nähe hält vom Schlafen ab");
        Assert.True(!server.IsSleepingForTest("Anna"), "nicht eingeschlafen");
        server.RemoveCreatureForTest(wolf);

        // Schaden weckt
        a.UseBlock(at);
        Assert.Eventually(() => server.IsSleepingForTest("Anna"), Pump, "schläft");
        server.HurtPlayerForTest("Anna", 0.5f);
        Assert.Eventually(() => !server.IsSleepingForTest("Anna") && a.Sleeping is null, Pump, "Schaden weckt");

        // ein Wolf, der heranschleicht, weckt
        a.UseBlock(at);
        Assert.Eventually(() => server.IsSleepingForTest("Anna"), Pump, "schläft wieder");
        server.SpawnWildForTest(EntityKind.Wolf, feet.Offset(8, 0, 2).Center);
        Assert.Eventually(() => !server.IsSleepingForTest("Anna"), Pump, "der Wolf weckt", 20000);
    });

    [Test]
    public static void ZeitrafferNeedsEveryone() => Run(true, (server, a, b, feet, pump) =>
    {
        var bagA = feet.Offset(2, 0, 0);
        var bagB = feet.Offset(2, 0, 2);
        Put(server, a, bagA, BlockIds.FurBag, 0, pump);
        Put(server, a, bagB, BlockIds.FurBag, 0, pump);
        Assert.Eventually(() => b!.World.GetBlock(bagB) != BlockIds.Air, pump, "Bert sieht seinen Schlafsack");
        Sleep(server, a, "Anna", bagA, pump);
        var until = DateTime.UtcNow.AddSeconds(0.6);
        while (DateTime.UtcNow < until) { pump(); Thread.Sleep(20); }
        Assert.True(server.TimeRate == 1 && a.TimeRate == 1, "schläft nur einer, läuft die Zeit normal");

        b!.UseBlock(bagB);
        Assert.Eventually(() => server.IsSleepingForTest("Bert"), pump, "Bert schläft auch");
        Assert.Eventually(() => server.TimeRate == Sleeping.TimeScale && a.TimeRate == Sleeping.TimeScale && b.TimeRate == Sleeping.TimeScale, pump, "beide schlafen: Zeitraffer");

        b.WakeUp();
        Assert.Eventually(() => !server.IsSleepingForTest("Bert") && server.TimeRate == 1, pump, "steht einer auf, ist es wieder normal");
        Assert.True(server.IsSleepingForTest("Anna"), "Anna schläft weiter");
    });

    [Test]
    public static void BedRemembersWhereYouRise() => Run(false, (server, a, _, feet, pump) =>
    {
        Vec3d? risen = null;
        var chats = new List<string>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.Teleported t) risen = t.Position; else if (e is ClientEvent.Chat c) chats.Add(c.Text); }); }
        var bed = feet.Offset(9, 0, 0);
        Put(server, a, bed, BlockIds.StrawBed, 1, Pump);
        Assert.True(server.SpawnBedForTest("Anna") is null, "zu Beginn gibt es kein Bett");
        a.SendMove(new Vec3d(bed.X - 0.5, bed.Y, bed.Z + 0.5), 0, 0); // zum Bett gehen
        Assert.Eventually(() => server.PositionForTest("Anna") is { } p && (p - bed.Center).Length < 3, Pump, "Anna steht am Bett");

        // ein Schlafsack setzt keinen Wiedereinstieg, ein Bett schon
        var head = bed.Offset(1, 0, 0); // nach Osten: das Kopfteil liegt östlich
        server.SetTimeOfDayForTest(23); // ausgeschlafen in der Nacht: man legt sich nicht hin, das Bett ist trotzdem gemerkt
        server.SetTirednessForTest("Anna", 0);
        a.UseBlock(bed);
        Assert.Eventually(() => server.SpawnBedForTest("Anna") == head && chats.Any(c => c.Contains("nicht müde")), Pump, "gemerkt, aber nicht müde");
        Assert.True(!server.IsSleepingForTest("Anna"), "wer ausgeschlafen ist, bleibt stehen");
        Sleep(server, a, "Anna", bed, Pump);
        Assert.Eventually(() => server.SpawnBedForTest("Anna") == head && server.PositionForTest("Anna") is { } lying && (lying - head.Center).Length < 0.6, Pump, "das Bett ist gemerkt, man liegt auf dem Kopfteil");
        Assert.Eventually(() => chats.Any(c => c.Contains("wieder auf")), Pump, "ein Hinweis sagt es");
        Wake(server, a, "Anna", Pump);

        // tot: man steht am Bett wieder auf, nicht am Anfang der Welt
        server.HurtPlayerForTest("Anna", 500);
        Assert.Eventually(() => a.IsDead, Pump, "tot");
        risen = null;
        a.Respawn();
        Assert.Eventually(() => risen is not null && !a.IsDead, Pump, "wieder auf");
        Assert.True((risen!.Value - bed.Center).Length < 2.6 && (risen.Value - a.StartPosition).Length > 5, $"am Bett aufgestanden ({risen})");

        // das Bett ist fort: man steht am Anfang der Welt auf und vergisst es
        server.SetBlockForTest(head, BlockIds.Air);
        Assert.Eventually(() => a.World.GetBlock(head) == BlockIds.Air, Pump, "Kopfteil fort");
        server.HurtPlayerForTest("Anna", 500);
        Assert.Eventually(() => a.IsDead, Pump, "wieder tot");
        risen = null;
        a.Respawn();
        Assert.Eventually(() => risen is not null && !a.IsDead, Pump, "wieder auf");
        Assert.True((risen!.Value - a.StartPosition).Length < 2 && server.SpawnBedForTest("Anna") is null, "ohne Bett am Anfang der Welt, und das Bett ist vergessen");
        Assert.Eventually(() => chats.Any(c => c.Contains("nicht mehr da")), Pump, "ein Hinweis sagt es");
    });

    [Test]
    public static void BreakingTheBedWakesAndForgets() => Run(true, (server, a, b, feet, pump) =>
    {
        var chats = new List<string>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); }); b!.Poll(_ => { }); }
        var bed = feet.Offset(2, 0, 0);
        Put(server, a, bed, BlockIds.FeatherBed, 0, Pump);
        Sleep(server, a, "Anna", bed, Pump);
        Assert.Eventually(() => b!.World.GetBlock(bed) != BlockIds.Air, Pump, "Bert sieht das Bett");
        b!.RequestBreak(bed);
        Assert.Eventually(() => !server.IsSleepingForTest("Anna"), Pump, "wer im Bett liegt, wacht auf, wenn es abgebaut wird");
        Assert.True(server.SpawnBedForTest("Anna") is null, "das Bett ist vergessen");
        Assert.Eventually(() => chats.Any(c => c.Contains("abgebaut")), Pump, "es steht im Chat");
        Assert.Eventually(() => server.LooseItemCount(BlockIds.FeatherBed) == 1, Pump, "das Bett liegt als Gegenstand da");
    });

    [Test]
    public static void BagsAreTwoBlocksLong() => Run(true, (server, a, b, feet, pump) =>
    {
        var chats = new List<string>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); }); b!.Poll(_ => { }); }
        a.SendChat("/gib down_bag 2");
        Assert.Eventually(() => a.Inventory.CountOf(BlockIds.DownBag) == 2, Pump, "zwei Daunenschlafsäcke bekommen");
        a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), x => x.Id == BlockIds.DownBag));
        a.SendMove(a.StartPosition, (float)(System.Math.PI * 1.5), 0); // Blick nach Osten
        Pump();

        // gesetzt: das Fußteil dort, wo man hinzeigt, das Kopfteil in Blickrichtung dahinter, beide für alle sichtbar
        var foot = feet.Offset(2, 0, -2);
        var head = foot.Offset(1, 0, 0);
        a.RequestPlace(foot);
        Assert.Eventually(() => a.World.GetBlock(foot) == Facings.Make(BlockIds.DownBag, 1) && a.World.GetBlock(head) == Facings.Make(BlockIds.DownBagHead, 1), Pump, "Fuß- und Kopfteil stehen");
        Assert.Eventually(() => b!.World.GetBlock(head) == Facings.Make(BlockIds.DownBagHead, 1), Pump, "Bert sieht beide Teile");
        Assert.Eventually(() => a.Inventory.CountOf(BlockIds.DownBag) == 1, Pump, "ein Schlafsack ist verbraucht, nicht zwei");

        // kein Platz für das Kopfteil: nichts wird gesetzt, der Schlafsack bleibt im Gepäck
        var tight = feet.Offset(2, 0, 2);
        server.SetBlockForTest(tight.Offset(1, 0, 0), BlockIds.Stone);
        Assert.Eventually(() => a.World.GetBlock(tight.Offset(1, 0, 0)) == BlockIds.Stone, Pump, "Stein im Weg");
        a.RequestPlace(tight);
        Assert.Eventually(() => chats.Any(c => c.Contains("zwei freie Blöcke")), Pump, "ein Hinweis sagt es");
        Assert.True(a.World.GetBlock(tight) == BlockIds.Air && a.Inventory.CountOf(BlockIds.DownBag) == 1, "nichts gesetzt, der Schlafsack bleibt im Gepäck");

        // am Kopfteil abgebaut: beide Teile gehen weg, und es kommt ein Schlafsack zurück
        b!.RequestBreak(head);
        Assert.Eventually(() => a.World.GetBlock(foot) == BlockIds.Air && a.World.GetBlock(head) == BlockIds.Air, Pump, "beide Teile sind weg");
        Assert.Eventually(() => server.LooseItemCount(BlockIds.DownBag) + a.Inventory.CountOf(BlockIds.DownBag) == 2, Pump, "ein Schlafsack kommt zurück");

        // am Fußteil abgebaut, alle drei Sorten: ebenso, nur einmal
        foreach (var (bag, number) in new[] { (BlockIds.StrawBag, 0), (BlockIds.FurBag, 3), (BlockIds.DownBag, 2) })
        {
            var foot2 = feet.Offset(3, 0, 3);
            Put(server, a, foot2, bag, number, Pump);
            var head2 = Sleeping.Partner(foot2, Facings.Make(bag, number))!.Value.Pos;
            Assert.True(a.World.GetBlock(head2) != BlockIds.Air, "das Kopfteil steht");
            int before = server.LooseItemCount(bag);
            b.RequestBreak(foot2);
            Assert.Eventually(() => a.World.GetBlock(foot2) == BlockIds.Air && a.World.GetBlock(head2) == BlockIds.Air, Pump, $"{ItemRegistry.Get(bag).Name}: beide Teile sind weg");
            Assert.Eventually(() => server.LooseItemCount(bag) == before + 1, Pump, $"{ItemRegistry.Get(bag).Name}: genau einer kommt zurück");
        }

        // fehlt der Boden unter dem Kopfteil, fällt der ganze Schlafsack heraus
        var foot3 = feet.Offset(3, 0, -3);
        Put(server, a, foot3, BlockIds.FurBag, 1, Pump);
        var head3 = foot3.Offset(1, 0, 0);
        int loose = server.LooseItemCount(BlockIds.FurBag);
        Grip.Pickaxe(server, b!, Pump, "Bert");
        b.RequestBreak(head3.Offset(0, -1, 0));
        Assert.Eventually(() => a.World.GetBlock(foot3) == BlockIds.Air && a.World.GetBlock(head3) == BlockIds.Air, Pump, "ohne Boden fällt der Schlafsack heraus");
        Assert.Eventually(() => server.LooseItemCount(BlockIds.FurBag) == loose + 1, Pump, "wieder genau einer als Gegenstand");
    });

    [Test]
    public static void OthersSeeYouLying() => Run(true, (server, a, b, feet, pump) =>
    {
        GameClient? late = null;
        void Pump() { pump(); late?.Poll(_ => { }); }
        var bed = feet.Offset(2, 0, 0);
        Put(server, a, bed, BlockIds.StrawBed, 1, Pump); // das Kopfende zeigt nach Osten
        Assert.True(b!.OthersSleeping.Count == 0 && a.OthersSleeping.Count == 0, "zu Beginn schläft niemand");

        Sleep(server, a, "Anna", bed, Pump);
        Assert.Eventually(() => b.OthersSleeping.TryGetValue(a.PlayerId, out int facing) && facing == 1, Pump, "Bert sieht Anna liegen, den Kopf nach Osten");
        Assert.True(!a.OthersSleeping.ContainsKey(a.PlayerId) && !a.OthersSleeping.ContainsKey(b.PlayerId), "Anna sieht sich nicht als Mitspielerin liegen und Bert schläft nicht");

        // wer später dazukommt, sieht sie auch liegen
        using var carl = GameClient.Connect("127.0.0.1", server.Port, "Carl", TimeSpan.FromSeconds(10));
        late = carl;
        Assert.Eventually(() => carl.OthersSleeping.TryGetValue(a.PlayerId, out int facing) && facing == 1 && carl.OthersSleeping.Count == 1, Pump, "Carl sieht Anna liegen");

        Wake(server, a, "Anna", Pump);
        Assert.Eventually(() => b.OthersSleeping.Count == 0 && carl.OthersSleeping.Count == 0, Pump, "Anna steht auf: niemand liegt mehr");

        // ein Spieler, der liegt und geht, lässt keine liegende Figur zurück
        var bag = feet.Offset(4, 0, 2);
        Put(server, a, bag, BlockIds.FurBag, 3, Pump); // Kopf nach Westen
        Assert.Eventually(() => carl.World.GetBlock(bag) != BlockIds.Air, Pump, "Carl sieht den Schlafsack");
        server.SetTirednessForTest("Carl", 12); // wer gerade dazukam, ist noch nicht müde
        carl.UseBlock(bag);
        Assert.Eventually(() => b.OthersSleeping.TryGetValue(carl.PlayerId, out int facing) && facing == 3, Pump, "Bert sieht Carl liegen, den Kopf nach Westen");
        late = null;
        carl.Dispose();
        Assert.Eventually(() => b.OthersSleeping.Count == 0 && a.OthersSleeping.Count == 0, Pump, "Carl ist gegangen, keine liegende Figur bleibt");
    });

    [Test]
    public static void SleepHasItsOwnSounds() => Run(true, (server, a, b, feet, pump) =>
    {
        var hearsA = new List<Sound>();
        var hearsB = new List<Sound>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.SoundPlayed s) hearsA.Add(s.Sound); }); b!.Poll(e => { if (e is ClientEvent.SoundPlayed s) hearsB.Add(s.Sound); }); }
        var bag = feet.Offset(2, 0, 0);
        Put(server, a, bag, BlockIds.FurBag, 0, Pump);

        // hinlegen: Rascheln und Einsinken, nicht der Schritt auf Laub; beide in der Nähe hören es
        Sleep(server, a, "Anna", bag, Pump);
        Assert.Eventually(() => hearsA.Contains(Sound.Lie) && hearsB.Contains(Sound.Lie), Pump, "das Hinlegen ist zu hören");
        Assert.True(!hearsA.Contains(Sound.StepLeaves), "kein geborgter Schritt mehr");
        // im Schlaf: ein ruhiger Atemzug alle paar Sekunden, auch Bert hört ihn, solange er nah ist
        Assert.Eventually(() => hearsA.Contains(Sound.Slumber) && hearsB.Contains(Sound.Slumber), Pump, "man hört Anna atmen", 20000);
        int breaths = hearsB.Count(x => x == Sound.Slumber);
        var until = DateTime.UtcNow.AddSeconds(6.5);
        while (DateTime.UtcNow < until) { Pump(); Thread.Sleep(20); }
        int more = hearsB.Count(x => x == Sound.Slumber) - breaths;
        Assert.True(more is >= 1 and <= 3, $"alle paar Sekunden ein Atemzug, nicht dauernd ({more} in gut 6 s)");

        // aufstehen mit einem Gähnen
        hearsA.Clear();
        hearsB.Clear();
        Wake(server, a, "Anna", Pump);
        Assert.Eventually(() => hearsA.Contains(Sound.Yawn) && hearsB.Contains(Sound.Yawn), Pump, "das Aufstehen klingt nach Gähnen");
        var quiet = DateTime.UtcNow.AddSeconds(0.8);
        while (DateTime.UtcNow < quiet) { Pump(); Thread.Sleep(20); }
        int slumbersAfter = hearsB.Count(x => x == Sound.Slumber);
        var more2 = DateTime.UtcNow.AddSeconds(6);
        while (DateTime.UtcNow < more2) { Pump(); Thread.Sleep(20); }
        Assert.Equal(slumbersAfter, hearsB.Count(x => x == Sound.Slumber), "wer wach ist, atmet nicht mehr im Schlafton");

        // wer aus dem Schlaf gerissen wird, gähnt nicht
        Sleep(server, a, "Anna", bag, Pump);
        Assert.Eventually(() => hearsA.Count(x => x == Sound.Lie) == 1, Pump, "wieder hingelegt");
        hearsA.Clear();
        hearsB.Clear();
        server.HurtPlayerForTest("Anna", 0.5f);
        Assert.Eventually(() => !server.IsSleepingForTest("Anna"), Pump, "Schaden weckt");
        var hurt = DateTime.UtcNow.AddSeconds(1);
        while (DateTime.UtcNow < hurt) { Pump(); Thread.Sleep(20); }
        Assert.True(!hearsA.Contains(Sound.Yawn) && !hearsB.Contains(Sound.Yawn), "wer hochschreckt, gähnt nicht");
    });

    [Test]
    public static void BedIsTwoBlocksLong() => Run(true, (server, a, b, feet, pump) =>
    {
        var chats = new List<string>();
        void Pump() { a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); }); b!.Poll(_ => { }); }
        a.SendChat("/gib straw_bed 2");
        Assert.Eventually(() => a.Inventory.CountOf(BlockIds.StrawBed) == 2, Pump, "zwei Strohbetten bekommen");
        a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), x => x.Id == BlockIds.StrawBed));
        a.SendMove(a.StartPosition, (float)(System.Math.PI * 1.5), 0); // Blick nach Osten
        Pump();

        // gesetzt: das Fußteil dort, wo man hinzeigt, das Kopfteil in Blickrichtung dahinter, beide für alle sichtbar
        var foot = feet.Offset(2, 0, -2);
        var head = foot.Offset(1, 0, 0);
        a.RequestPlace(foot);
        Assert.Eventually(() => a.World.GetBlock(foot) == Facings.Make(BlockIds.StrawBed, 1) && a.World.GetBlock(head) == Facings.Make(BlockIds.StrawBedHead, 1), Pump, "Fuß- und Kopfteil stehen");
        Assert.Eventually(() => b!.World.GetBlock(foot) == Facings.Make(BlockIds.StrawBed, 1) && b.World.GetBlock(head) == Facings.Make(BlockIds.StrawBedHead, 1), Pump, "Bert sieht beide Teile");
        Assert.Eventually(() => a.Inventory.CountOf(BlockIds.StrawBed) == 1, Pump, "ein Bett ist verbraucht, nicht zwei"); // das Gepäck kommt mit eigener Nachricht

        // kein Platz für das Kopfteil: nichts wird gesetzt, das Bett bleibt im Gepäck, ein Hinweis sagt warum
        var tight = feet.Offset(2, 0, 2);
        server.SetBlockForTest(tight.Offset(1, 0, 0), BlockIds.Stone);
        Assert.Eventually(() => a.World.GetBlock(tight.Offset(1, 0, 0)) == BlockIds.Stone, Pump, "Stein im Weg");
        a.RequestPlace(tight);
        Assert.Eventually(() => chats.Any(c => c.Contains("zwei freie Blöcke")), Pump, "ein Hinweis sagt es");
        Assert.True(a.World.GetBlock(tight) == BlockIds.Air && a.Inventory.CountOf(BlockIds.StrawBed) == 1, "nichts gesetzt, das Bett bleibt im Gepäck");

        // am Kopfteil abgebaut: beide Teile gehen weg, und es kommt ein Bett zurück
        b!.RequestBreak(head);
        Assert.Eventually(() => a.World.GetBlock(foot) == BlockIds.Air && a.World.GetBlock(head) == BlockIds.Air, Pump, "beide Teile sind weg");
        Assert.Eventually(() => server.LooseItemCount(BlockIds.StrawBed) + a.Inventory.CountOf(BlockIds.StrawBed) == 2, Pump, "ein Bett kommt zurück");

        // am Fußteil abgebaut: ebenso
        var foot2 = feet.Offset(3, 0, 3);
        Put(server, a, foot2, BlockIds.FeatherBed, 3, Pump);
        var head2 = foot2.Offset(-1, 0, 0);
        Assert.True(a.World.GetBlock(head2) == Facings.Make(BlockIds.FeatherBedHead, 3), "das Federbett liegt nach Westen");
        b.RequestBreak(foot2);
        Assert.Eventually(() => a.World.GetBlock(foot2) == BlockIds.Air && a.World.GetBlock(head2) == BlockIds.Air, Pump, "beide Teile sind weg");
        Assert.Eventually(() => server.LooseItemCount(BlockIds.FeatherBed) == 1, Pump, "ein Federbett kommt zurück");

        // fehlt der Boden unter einem Teil, fällt das ganze Bett heraus
        var foot3 = feet.Offset(3, 0, -3);
        Put(server, a, foot3, BlockIds.FeatherBed, 1, Pump);
        var head3 = foot3.Offset(1, 0, 0);
        Grip.Pickaxe(server, b!, Pump, "Bert");
        b.RequestBreak(head3.Offset(0, -1, 0));
        Assert.Eventually(() => a.World.GetBlock(foot3) == BlockIds.Air && a.World.GetBlock(head3) == BlockIds.Air, Pump, "ohne Boden fällt das Bett heraus");
        Assert.Eventually(() => server.LooseItemCount(BlockIds.FeatherBed) == 2, Pump, "wieder genau ein Bett als Gegenstand");
    });
}
