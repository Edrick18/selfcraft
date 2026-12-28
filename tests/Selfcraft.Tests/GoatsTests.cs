using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 8, Teil 2: Ziege mit Herde, Nachwuchs und Milch; Wölfe mit Welpen; Rehe mit Kitzen.</summary>
public static class GoatsTests
{
    [Test]
    public static void GoatsWolvesAndDeerFollowVintageStory()
    {
        var goat = Livestock.Of(EntityKind.Goat)!;
        Assert.True(goat is { PregnancyDays: 20, LitterMin: 1, LitterMax: 1, CooldownDaysMin: 4, CooldownDaysMax: 11, PortionsToMultiply: 10, GrowHours: 336, BabyHealth: 10, Milkable: true },
            "Ziege: 20 Tage, ein Zicklein, Pause 4–11 Tage, 10 Portionen, 336 h, Zicklein 10 Leben, melkbar");
        Assert.True(Creatures.Get(EntityKind.Goat) is { Health: 17 } g && g.Drops.Any(d => d is { Item: ItemIds.RawMeat, Avg: 12, Var: 3 }), "Ziege 17 Leben (LivestockTests rechnet es nach), 12 ± 3 Fleisch");
        var wolf = Livestock.Of(EntityKind.Wolf)!;
        Assert.True(wolf is { PregnancyDays: 3, LitterMin: 1, LitterMax: 2, CooldownDaysMin: 6, CooldownDaysMax: 12, PortionsToMultiply: 3, GrowHours: 336, BabyHealth: 5, UsesTrough: false },
            "Wolf: 3 Tage, 1–2 Welpen, Pause 6–12 Tage, 3 Portionen, 336 h, Welpe 5 Leben, kein Trog");
        var deer = Livestock.Of(EntityKind.Deer)!;
        Assert.True(deer is { Breeds: false, GrowHours: 672, BabyHealth: 6 }, "Reh vermehrt sich nicht, Kitze wachsen in 672 h");

        // Futter
        Assert.True(Livestock.Eats(EntityKind.Goat, ItemIds.Carrot) && Livestock.Eats(EntityKind.Goat, ItemIds.Wheat), "Ziege frisst Gemüse und Getreide");
        Assert.True(!Livestock.Eats(EntityKind.Goat, ItemIds.RawMeat) && !Livestock.Eats(EntityKind.Goat, ItemIds.Parsnip), "Ziege kein Fleisch, keine Pastinake");
        Assert.True(Livestock.Eats(EntityKind.Wolf, ItemIds.RawMeat) && Livestock.Eats(EntityKind.Wolf, ItemIds.Egg) && !Livestock.Eats(EntityKind.Wolf, ItemIds.Carrot),
            "Wolf frisst Fleisch und Eier");
        Assert.True(!ContainerRules.Accepts(ContainerKind.Trough, 0, ItemIds.Egg), "Eier kommen nicht in den Trog");

        // Wehren nach Vintage Story
        Assert.True(Livestock.FightChance(EntityKind.Goat, Livestock.Male) == 0.5 && Livestock.FightChance(EntityKind.Goat, Livestock.Female) == 0, "Bock 50 %, Ziege nie");
        Assert.True(Livestock.FightChance(EntityKind.Pig, Livestock.Male) == 0.9 && Livestock.FightChance(EntityKind.Sheep, Livestock.Female) == 0.75, "Keiler 90 %, Mutterschaf 75 %");
        // Wer von den Hirschen sich wehrt, steht seit den Rassen in Temper: der Rothirsch zu 50 %, das Reh nie
        Assert.True(Livestock.FightChance(EntityKind.Deer, Livestock.Male) == 0 && Livestock.FightChance(EntityKind.Deer, Livestock.Baby) == 0, "Reh und Kitz nie");
        Assert.True(Temper.Of(EntityKind.Deer, Breeds.RedDeer, Livestock.Male, false) is { FleesWhenHit: 0.5 } && Temper.Of(EntityKind.Deer, Breeds.Roe, Livestock.Male, false) is { FleesWhenHit: 1 }, "Rothirsch 50 %, Rehbock nie");

        // Melken
        Assert.True(Livestock.MilkAggroChance(0) == 0.95 && System.Math.Abs(Livestock.MilkAggroChance(1) - 2 / 3.0) < 1e-9 && Livestock.MilkAggroChance(3) == 0,
            "unruhig beim Melken: 95 %, 66 %, ab Generation 3 nie");
        Assert.True(Livestock.Lactating(20 * 24) && !Livestock.Lactating(22 * 24) && !Livestock.Lactating(-1), "Milch bis 21 Tage nach dem Wurf");
        var milk = Barrels.Bucket(ItemIds.MilkLiquid, 10);
        Assert.True(milk is { Id: ItemIds.BucketMilk, Data: 10 } && Barrels.LiquidIn(milk.Id) == ItemIds.MilkLiquid, "Eimer mit 10 l Milch");
        var barrel = new ItemStack[Barrels.Slots];
        Array.Fill(barrel, ItemStack.Empty);
        Assert.True(Barrels.UseBucket(barrel, milk) is { Id: ItemIds.Bucket } && barrel[Barrels.LiquidSlot] is { Id: ItemIds.MilkLiquid, Count: 10 }, "Milch ins Fass gießen");

        // Klima nach den Rassen: warm, trocken und niedrig (Nubische Ziege), kalt im Gebirge (Alpensteinbock)
        Assert.True(Livestock.GoatFits(25, 0.2, 120), "warm und trocken knapp über dem Meer");
        Assert.True(!Livestock.GoatFits(25, 0.8, 120), "nicht im Regenwald");
        Assert.True(Livestock.GoatFits(-8, 0.5, 200) && !Livestock.GoatFits(-8, 0.5, 112), "kalt nur im Gebirge");
        Assert.True(Livestock.GoatFits(-20, 0.5, 112, "Moschusochse") && !Livestock.GoatFits(-5, 0.5, 112, "Moschusochse"), "Moschusochsen in der eisigen Ebene");
        Assert.True(System.Math.Abs(Livestock.RelativeHeight(WorldConstants.SeaLevel) - 1) < 1e-9 && Livestock.RelativeHeight(WorldConstants.WorldHeight) == 2, "Höhe wie in Vintage Story");

        // Herden: ein Männchen, Weibchen, Junge
        var rng = new Random(5);
        for (int i = 0; i < 300; i++)
        {
            var gh = Livestock.Herd(EntityKind.Goat, rng);
            Assert.True(gh.Count(v => v == Livestock.Male) == 1 && gh.Count(v => v == Livestock.Female) is >= 1 and <= 2 && gh.Count(Livestock.IsYoung) <= 2, "Ziegenherde");
            var wh = Livestock.Herd(EntityKind.Wolf, rng);
            Assert.True(wh.Count(v => v == Livestock.Male) == 1 && wh.Count(v => v == Livestock.Female) is >= 1 and <= 2 && wh.Count(Livestock.IsYoung) <= 2, "Rudel mit Welpen");
        }
        Assert.Equal("Bock", Livestock.Name(EntityKind.Goat, Livestock.Male), "Name");
        Assert.Equal("Zicklein", Livestock.Name(EntityKind.Goat, Livestock.Baby), "Name");
        Assert.Equal("Kitz", Livestock.Name(EntityKind.Deer, Livestock.BabyFemale), "Name");
        Assert.Equal("Reh", Livestock.Name(EntityKind.Deer, Livestock.Female), "Name");
        Assert.Equal("Welpe", Livestock.Name(EntityKind.Wolf, Livestock.Baby), "Name");
        Assert.Equal("Wölfin", Livestock.Name(EntityKind.Wolf, Livestock.Female), "Name");
    }

    private static GameServer Server(string dir) => new(new ServerOptions
    {
        WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
        Admins = ["Anna"], SpawnCreatures = false,
    });

    /// <summary>Ebene Fläche aus Stein um den Spieler, auf Wunsch mit Pferch (Rand zwei Blöcke hoch) und Trog.</summary>
    private static void Flat(GameServer server, GameClient a, BlockPos feet, Action pump, int radius)
    {
        var blocks = new List<(BlockPos, ushort)>();
        for (int dz = -radius; dz <= radius; dz++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
            for (int dy = 0; dy <= 3; dy++) blocks.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
        }
        server.SetBlocks([.. blocks]);
        Assert.Eventually(() => a.World.GetBlock(feet.Offset(radius, -1, radius)) == BlockIds.Stone, pump, "ebene Fläche");
    }

    [Test]
    public static void GoatsBreedAndGiveMilk()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = Server(dir);
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            Flat(server, a, feet, Pump, 10);
            var trough = feet.Offset(6, 0, 0);
            server.SetBlocks([(trough, BlockIds.Trough)]);
            server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Carrot, 8));
            Assert.Eventually(() => a.World.GetBlock(trough) == BlockIds.Trough, Pump, "Trog");

            var pen = feet.Center + new Vec3d(4, 0, 0);
            int nanny = server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Female, pen, generation: 3);
            int billy = server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Male, pen + new Vec3d(1, 0, 1), generation: 3);
            server.SetLivestockForTest(nanny, portions: 9);

            // Eine Möhre aus dem Trog: trächtig für 20 Tage
            Assert.Eventually(() => server.AnimalForTest(nanny) is { PregnantHours: > 19 * 24, Portions: 0 }, Pump, "Ziege frisst und wird trächtig", timeoutMs: 30000);
            Assert.True(server.AnimalForTest(nanny)!.Value.PregnantHours <= 20 * 24 + 1, "Tragzeit 20 Tage");

            // Werfen: ein Zicklein, Generation 4, 10 Leben
            server.SetLivestockForTest(nanny, pregnantInHours: 0);
            Assert.Eventually(() => server.AnimalsOfKindForTest(EntityKind.Goat).Length == 3, Pump, "Zicklein geboren");
            int kid = server.AnimalsOfKindForTest(EntityKind.Goat).Single(id => id != nanny && id != billy);
            Assert.True(server.AnimalForTest(kid) is { Generation: 4, Health: 10 } k && Livestock.IsYoung(k.Variant), "ein Zicklein, Generation 4, 10 Leben");

            // Melken: leerer Eimer, 3 Sekunden halten, 10 Liter; einmal am Tag
            int sel = a.Inventory.Selected;
            server.SetSlotForTest("Anna", sel, new ItemStack(ItemIds.Bucket, 2));
            Assert.Eventually(() => a.Inventory[sel] is { Id: ItemIds.Bucket, Count: 2 }, Pump, "zwei leere Eimer");
            int MilkBuckets() => Enumerable.Range(0, a.Inventory.Size).Count(i => a.Inventory[i].Id == ItemIds.BucketMilk && Barrels.LitersIn(a.Inventory[i]) == 10);
            void Milk(int id)
            {
                server.MoveAnimalForTest(id, feet.Center + new Vec3d(1.5, 0, 0));
                Pump();
                a.Butcher(id, false);
                var until = DateTime.Now.AddSeconds(Livestock.MilkSeconds + 0.2);
                while (DateTime.Now < until) { server.MoveAnimalForTest(id, feet.Center + new Vec3d(1.5, 0, 0)); Pump(); Thread.Sleep(100); }
                a.Butcher(id, true);
            }
            Milk(nanny);
            Assert.Eventually(() => MilkBuckets() == 1 && a.Inventory[sel] is { Id: ItemIds.Bucket, Count: 1 }, Pump, "10 l Milch, ein Eimer bleibt leer");
            Milk(nanny);
            Thread.Sleep(500);
            Pump();
            Assert.True(MilkBuckets() == 1, "heute schon gemolken");
            Milk(billy);
            Thread.Sleep(500);
            Pump();
            Assert.True(MilkBuckets() == 1, "der Bock gibt keine Milch");

            // Eine wilde Ziege (Generation 0) wird fast immer unruhig und wehrt sich
            int wild = server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Female, feet.Center + new Vec3d(-3, 0, 0));
            server.SetLivestockForTest(wild, bornHoursAgo: 24);
            var lastTry = DateTime.MinValue;
            Assert.Eventually(() =>
            {
                if (server.AnimalMoodForTest(wild)?.Target == a.PlayerId) return true;
                if (DateTime.Now - lastTry > TimeSpan.FromSeconds(1))
                {
                    server.MoveAnimalForTest(wild, feet.Center + new Vec3d(-1.5, 0, 0));
                    a.Butcher(wild, false);
                    lastTry = DateTime.Now;
                }
                return false;
            }, Pump, "die wilde Ziege wehrt sich beim Melken");
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Test]
    public static void WolvesRaisePupsAndFawnsGrowUp()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = Server(dir);
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            Flat(server, a, feet, Pump, 12);
            // Wolfsgehege weit genug weg, dass die Wölfe die Spielerin nicht wittern (7 Blöcke)
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -3; dz <= 3; dz++)
            for (int dx = 8; dx <= 12; dx++)
                if (dx is 8 or 12 || dz is -3 or 3)
                    for (int dy = 0; dy <= 1; dy++) blocks.Add((feet.Offset(dx, dy, dz), BlockIds.Stone));
            server.SetBlocks([.. blocks]);
            Assert.Eventually(() => a.World.GetBlock(feet.Offset(12, 1, 3)) == BlockIds.Stone, Pump, "Gehege");

            var den = feet.Center + new Vec3d(10, 0, 0);
            // Fleisch zuerst hinlegen (wer nichts findet, schaut erst eine halbe Spielstunde später wieder); auch der Rüde frisst mit
            server.DropItemForTest(den + new Vec3d(0.5, 0.3, -1), new ItemStack(ItemIds.RawMeat, 3));
            Thread.Sleep(300);
            int she = server.SpawnAnimalForTest(EntityKind.Wolf, Livestock.Female, den);
            int he = server.SpawnAnimalForTest(EntityKind.Wolf, Livestock.Male, den + new Vec3d(0, 0, 1));
            server.SetLivestockForTest(she, portions: 2);

            // Ein Stück Fleisch vom Boden: 3 Portionen, der Rüde ist nah: trächtig für 3 Tage
            Assert.Eventually(() => server.AnimalForTest(she) is { PregnantHours: > 2 * 24, Portions: 0 }, Pump, "Wölfin frisst und wird trächtig", timeoutMs: 30000);
            Assert.True(server.AnimalForTest(she)!.Value.PregnantHours <= 3 * 24 + 1, "Tragzeit 3 Tage");
            server.SetLivestockForTest(she, pregnantInHours: 0);
            Assert.Eventually(() => server.AnimalsOfKindForTest(EntityKind.Wolf).Length >= 3, Pump, "Welpen geboren");
            Thread.Sleep(200);
            var pups = server.AnimalsOfKindForTest(EntityKind.Wolf).Where(id => id != she && id != he).ToList();
            Assert.True(pups.Count is >= 1 and <= 2, $"1 bis 2 Welpen ({pups.Count})");
            Assert.True(pups.All(id => server.AnimalForTest(id) is { Health: 5, Generation: 1 } p && Livestock.IsYoung(p.Variant)), "Welpen mit 5 Leben, Generation 1");

            // Ein Welpe jagt nicht; getroffen flieht er
            int pup = pups[0];
            server.MoveAnimalForTest(pup, feet.Center + new Vec3d(-1.5, 0, 0));
            Thread.Sleep(600);
            Assert.True(server.AnimalMoodForTest(pup) is { Target: null }, "der Welpe greift nicht an");
            var lastHit = DateTime.MinValue;
            Assert.Eventually(() =>
            {
                if (server.AnimalMoodForTest(pup) is { Fleeing: true, Target: null }) return true;
                if (DateTime.Now - lastHit > TimeSpan.FromSeconds(1))
                {
                    server.MoveAnimalForTest(pup, feet.Center + new Vec3d(-1.5, 0, 0));
                    a.Attack(pup);
                    lastHit = DateTime.Now;
                }
                return false;
            }, Pump, "der Welpe flieht");

            // Kitz: 6 Leben, wächst zum Reh heran; Rehe werden nicht trächtig
            int fawn = server.SpawnAnimalForTest(EntityKind.Deer, Livestock.BabyFemale, feet.Center + new Vec3d(-5, 0, 4));
            Assert.True(server.AnimalForTest(fawn) is { Health: 6 }, "Kitz mit 6 Leben");
            server.SetLivestockForTest(fawn, growInHours: 0);
            Assert.Eventually(() => server.AnimalForTest(fawn) is { Variant: Livestock.Female, Health: 10 }, Pump, "das Kitz wird ein Reh");
            int stag = server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Male, feet.Center + new Vec3d(-5, 0, 5));
            server.SetLivestockForTest(fawn, portions: 10);
            Thread.Sleep(800);
            Assert.True(server.AnimalForTest(fawn) is { PregnantHours: 0 } && stag > 0, "Rehe vermehren sich nicht");
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
