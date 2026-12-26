using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 7, Teil 3: Wildschwein und Wildschaf mit Herde und Nachwuchs wie in Vintage Story.</summary>
public static class LivestockTests
{
    [Test]
    public static void LivestockValuesFollowVintageStory()
    {
        var pig = Livestock.Of(EntityKind.Pig)!;
        var sheep = Livestock.Of(EntityKind.Sheep)!;
        Assert.True(pig is { PregnancyDays: 25, LitterMin: 2, LitterMax: 6, GrowHours: 168, PortionsToMultiply: 10, CooldownDaysMin: 6, CooldownDaysMax: 11 },
            "Wildschwein: 25 Tage, 2–6 Frischlinge, 168 h, 10 Portionen, Pause 6–11 Tage");
        Assert.True(sheep is { PregnancyDays: 20, LitterMin: 1, LitterMax: 1, GrowHours: 336, PortionsToMultiply: 10, CooldownDaysMin: 4, CooldownDaysMax: 11 },
            "Wildschaf: 20 Tage, ein Lamm, 336 h, 10 Portionen, Pause 4–11 Tage");
        foreach (var (kind, there) in new[] { (EntityKind.Pig, 15), (EntityKind.Sheep, 19), (EntityKind.Goat, 19) })
            Assert.True(Creatures.Get(kind) is var d && System.Math.Abs(d.Health - there * (1 - d.Armor)) <= 0.5, $"{kind}: in Vintage Story {there} Leben ohne Rüstung, hier so viel weniger, wie das Fell abhält ({d.Health})");
        Assert.True(Creatures.Get(EntityKind.Pig).Drops.Any(d => d is { Item: ItemIds.RawMeat, Avg: 9, Var: 1.5 }), "Wildschwein 9 ± 1,5 Fleisch");

        // Futter nach Nahrungsgruppe, Pastinaken nie; in den Trog kein Fleisch
        Assert.True(new[] { ItemIds.Wheat, ItemIds.Carrot, ItemIds.Berries, ItemIds.RawMeat }.All(i => Livestock.Eats(EntityKind.Pig, i)), "Schwein frisst Getreide, Gemüse, Obst, Fleisch");
        Assert.True(Livestock.Eats(EntityKind.Sheep, ItemIds.Wheat) && Livestock.Eats(EntityKind.Sheep, ItemIds.Carrot), "Schaf frisst Getreide und Gemüse");
        Assert.True(!Livestock.Eats(EntityKind.Sheep, ItemIds.RawMeat) && !Livestock.Eats(EntityKind.Sheep, ItemIds.Berries), "Schaf kein Fleisch, kein Obst");
        Assert.True(!Livestock.Eats(EntityKind.Pig, ItemIds.Parsnip) && !Livestock.Eats(EntityKind.Sheep, ItemIds.Parsnip), "keine Pastinaken");
        Assert.True(ContainerRules.Accepts(ContainerKind.Trough, 0, ItemIds.Carrot) && !ContainerRules.Accepts(ContainerKind.Trough, 0, ItemIds.RawMeat),
            "Trog nimmt Möhren, kein Fleisch");

        // Herden: genau ein Männchen, dazu Weibchen und Junge
        var rng = new Random(11);
        for (int i = 0; i < 300; i++)
        {
            var p = Livestock.Herd(EntityKind.Pig, rng);
            Assert.True(p.Count(v => v == Livestock.Male) == 1 && p.Count(v => v == Livestock.Female) is >= 1 and <= 2 && p.Count(Livestock.IsYoung) <= 3, "Rotte");
            var s = Livestock.Herd(EntityKind.Sheep, rng);
            Assert.True(s.Count(v => v == Livestock.Male) == 1 && s.Count(v => v == Livestock.Female) is >= 1 and <= 3 && s.Count(Livestock.IsYoung) <= 3, "Schafherde");
            var d = Livestock.Herd(EntityKind.Deer, rng);
            Assert.True(d.Count(v => v == Livestock.Male) == 1 && d.Count(v => v == Livestock.Female) is >= 1 and <= 3 && d.Count(Livestock.IsYoung) <= 2, "Rudel mit Hirsch und Kitzen");
            var c = Livestock.Herd(EntityKind.Chicken, rng);
            Assert.True(c.Count(v => v == Chickens.Rooster) == 1 && c.Count(v => v == Chickens.Hen) is >= 2 and <= 4, "Hühnerschar mit Hahn");
        }
        Assert.Equal("Keiler", Livestock.Name(EntityKind.Pig, Livestock.Male), "Name");
        Assert.Equal("Lamm", Livestock.Name(EntityKind.Sheep, Livestock.BabyFemale), "Name");
        Assert.Equal("Hirsch", Livestock.Name(EntityKind.Deer, Livestock.Male), "Name");
    }

    [Test]
    public static void PigsEatFromTroughGetPregnantAndRaisePiglets()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        ServerOptions Options() => new()
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
            Admins = ["Anna"], SpawnCreatures = false,
        };
        try
        {
            int sow, boar;
            using (var server = new GameServer(Options()))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                // Pferch neben dem Spieler: Steinboden, Rand zwei Blöcke hoch, Trog mit Möhren
                var blocks = new List<(BlockPos, ushort)>();
                for (int dz = -5; dz <= 5; dz++)
                for (int dx = 3; dx <= 13; dx++)
                {
                    bool rim = dx is 3 or 13 || dz is -5 or 5;
                    blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
                    for (int dy = 0; dy <= 3; dy++) blocks.Add((feet.Offset(dx, dy, dz), rim && dy <= 1 ? BlockIds.Stone : BlockIds.Air));
                }
                var trough = feet.Offset(10, 0, 0);
                blocks.Add((trough, BlockIds.Trough));
                server.SetBlocks([.. blocks]);
                server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Carrot, 8));
                Assert.Eventually(() => a.World.GetBlock(trough) == BlockIds.Trough, Pump, "Pferch und Trog");

                var pen = feet.Center + new Vec3d(6, 0, 0);
                sow = server.SpawnAnimalForTest(EntityKind.Pig, Livestock.Female, pen);
                boar = server.SpawnAnimalForTest(EntityKind.Pig, Livestock.Male, pen + new Vec3d(1, 0, 1), generation: Livestock.PeacefulGeneration);
                server.SetLivestockForTest(sow, portions: 9);

                // Eine Möhre aus dem Trog: 10 Portionen, der Keiler ist nah: trächtig für 25 Tage
                Assert.Eventually(() => server.AnimalForTest(sow) is { PregnantHours: > 24 * 24, Portions: 0, Tame: true }, Pump, "Bache frisst und wird trächtig", timeoutMs: 30000);
                Assert.True(server.AnimalForTest(sow)!.Value.PregnantHours <= 25 * 24 + 1, "Tragzeit 25 Tage");

                // Ohne Keiler in der Nähe wird ein anderes Weibchen nicht trächtig (Schaf im selben Pferch ohne Widder)
                int ewe = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, pen + new Vec3d(-1, 0, -2));
                server.SetLivestockForTest(ewe, portions: 9);
                Assert.Eventually(() => server.AnimalForTest(ewe) is { Portions: 10 }, Pump, "Mutterschaf frisst sich satt", timeoutMs: 30000);
                Thread.Sleep(500);
                Assert.True(server.AnimalForTest(ewe) is { PregnantHours: 0 }, "ohne Widder nicht trächtig");

                // Werfen: 2–6 Frischlinge, Generation 1, zahm, in der Herde der Mutter
                server.SetLivestockForTest(sow, pregnantInHours: 0);
                Assert.Eventually(() => server.AnimalsOfKindForTest(EntityKind.Pig).Length > 2, Pump, "Frischlinge geboren");
                Thread.Sleep(200);
                var piglets = server.AnimalsOfKindForTest(EntityKind.Pig).Where(id => id != sow && id != boar).Select(id => (Id: id, A: server.AnimalForTest(id)!.Value)).ToList();
                Assert.True(piglets.Count is >= 2 and <= 6, $"2 bis 6 Frischlinge ({piglets.Count})");
                Assert.True(piglets.All(p => Livestock.IsYoung(p.A.Variant) && p.A.Generation == 1 && p.A.Tame && p.A.Health == 7), "jung, Generation 1, zahm, 7 Leben");
                Assert.True(server.AnimalForTest(sow) is { PregnantHours: 0 }, "nicht mehr trächtig");
                Assert.Eventually(() => a.Entities.TryGetValue(piglets[0].Id, out var pe) && Livestock.IsYoung((byte)pe.ItemId), Pump, "das Spiel sieht das Junge");
            }

            // Neustart: zahme Schweine bleiben mit Generation; ein Frischling wächst zum Erwachsenen seines Geschlechts
            using (var server = new GameServer(Options()))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => server.AnimalsOfKindForTest(EntityKind.Pig).Length >= 4, Pump, "Schweine nach dem Neustart");
                var young = server.AnimalsOfKindForTest(EntityKind.Pig).Select(id => (Id: id, A: server.AnimalForTest(id)!.Value)).Where(p => Livestock.IsYoung(p.A.Variant)).ToList();
                Assert.True(young.Count >= 2 && young.All(p => p.A.Generation == 1 && p.A.Health == 7), "Frischlinge mit Generation 1 gespeichert");
                var one = young[0];
                server.SetLivestockForTest(one.Id, growInHours: 0);
                byte grown = one.A.Variant == Livestock.Baby ? Livestock.Male : Livestock.Female;
                Assert.Eventually(() => server.AnimalForTest(one.Id) is { } g && g.Variant == grown && g.Health == Creatures.Get(EntityKind.Pig).Health, Pump, "erwachsen, Geschlecht bleibt, volles Leben");
            }
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    /// <summary>
    /// Ein Flechtzaun hält Tiere: für sie ist er 2 Blöcke hoch, ihr Sprung trägt sie nur bis etwa 1,55. Ein hungriges Schwein im Pferch will an
    /// den Weizen hinter dem Zaun und kommt nicht hinüber; erst mit einer Lücke im Zaun frisst es ihn.
    /// </summary>
    [Test]
    public static void FenceKeepsAnimalsIn()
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
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Ebener Steinboden, darauf ein Pferch aus Flechtzaun (dx 3 bis 9, dz -4 bis 4), nur einen Block hoch
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -6; dz <= 6; dz++)
            for (int dx = 2; dx <= 16; dx++)
            {
                bool rim = (dx is 3 or 9 && dz is >= -4 and <= 4) || (dz is -4 or 4 && dx is >= 3 and <= 9);
                blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
                for (int dy = 0; dy <= 3; dy++) blocks.Add((feet.Offset(dx, dy, dz), rim && dy == 0 ? BlockIds.WattleFence : BlockIds.Air));
            }
            server.SetBlocks([.. blocks]);
            Assert.Eventually(() => a.World.GetBlock(feet.Offset(9, 0, 0)) == BlockIds.WattleFence, Pump, "Pferch steht");

            // Das Schwein ist hungrig; der Weizen liegt drei Blöcke hinter dem Zaun und zuerst da (ein Tier ohne Futter in Sicht
            // sieht erst nach einer halben Spielstunde wieder nach)
            server.DropItemForTest(feet.Center + new Vec3d(12, 0.3, 0), new ItemStack(ItemIds.Wheat, 1));
            int pig = server.SpawnAnimalForTest(EntityKind.Pig, Livestock.Female, feet.Center + new Vec3d(6, 0, 0));
            double farthest = 0;
            var until = DateTime.UtcNow.AddSeconds(12);
            while (DateTime.UtcNow < until)
            {
                Pump();
                if (a.Entities.TryGetValue(pig, out var e)) farthest = Math.Max(farthest, e.Position.X - feet.X);
                Thread.Sleep(20);
            }
            Assert.True(server.LooseItemCount(ItemIds.Wheat) == 1, $"der Weizen hinter dem Zaun liegt noch (Schwein am weitesten bei x = {farthest:0.0}, Weizen {server.LooseItemCount(ItemIds.Wheat)})");
            Assert.True(farthest < 9.0, $"das Schwein bleibt im Pferch (am weitesten bei x = {farthest:0.0}, der Zaun steht bei 9)");

            // Mit einer Lücke kommt es hinaus und frisst: so war es zu erwarten, dass es hinaus will
            server.SetBlocks([(feet.Offset(9, 0, 0), BlockIds.Air)]);
            Assert.Eventually(() => server.LooseItemCount(ItemIds.Wheat) == 0, Pump, "durch die Lücke zum Weizen", timeoutMs: 25000);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Test]
    public static void HerdsStayTogetherAndDefendEachOther()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false,
                // Hirsch, Widder und Mutterschafe greifen gemeinsam an. Stirbt der Spieler, hat keines mehr ein Ziel,
                // und die Prüfung unten hängt. Geprüft wird nur, wer wen angreift oder flieht, also ohne Schaden.
                Settings = new WorldSettings { CreatureStrength = 0 },
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -12; dz <= 12; dz++)
            for (int dx = -12; dx <= 12; dx++)
            {
                blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
                for (int dy = 0; dy <= 3; dy++) blocks.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            server.SetBlocks([.. blocks]);
            Assert.Eventually(() => a.World.GetBlock(feet.Offset(12, -1, 12)) == BlockIds.Stone, Pump, "ebene Fläche");

            // Herden haben je eine eigene Kennung
            var deer = server.SpawnHerdForTest(EntityKind.Deer, feet.Center + new Vec3d(-3, 0, 0));
            var sheep = server.SpawnHerdForTest(EntityKind.Sheep, feet.Center + new Vec3d(3, 0, 0));
            var sheepHerd = sheep.Select(id => server.AnimalForTest(id)!.Value).ToList();
            var deerHerd = deer.Select(id => server.AnimalForTest(id)!.Value).ToList();
            Assert.True(sheepHerd.Select(h => h.Herd).Distinct().Count() == 1 && sheepHerd[0].Herd > 0, "eine Schafherde");
            Assert.True(deerHerd.Select(h => h.Herd).Distinct().Count() == 1 && deerHerd[0].Herd != sheepHerd[0].Herd, "eigene Rehherde");
            Assert.True(sheepHerd.Count(h => h.Variant == Livestock.Male) == 1 && sheepHerd.Any(h => h.Variant == Livestock.Female), "Widder und Mutterschafe");
            Assert.True(deerHerd.Count(h => h.Variant == Livestock.Male) == 1, "ein Hirsch im Rudel");
            Thread.Sleep(300);

            // Ein Reh getroffen: das ganze Rudel flieht, die Schafe merken nichts
            int doe = deer[deerHerd.FindIndex(h => h.Variant == Livestock.Female)];
            // Schlagen, bis der Treffer sitzt (das Reh läuft herum und ist manchmal außer Reichweite)
            var lastDoeHit = DateTime.MinValue;
            Assert.Eventually(() =>
            {
                if (server.AnimalMoodForTest(doe) is { Fleeing: true }) return true;
                if (DateTime.Now - lastDoeHit > TimeSpan.FromSeconds(1))
                {
                    server.MoveAnimalForTest(doe, feet.Center + new Vec3d(-1.5, 0, 0)); // in Reichweite stellen
                    a.Attack(doe);
                    lastDoeHit = DateTime.Now;
                }
                return false;
            }, Pump, "das Reh flieht");
            Pump();
            var doePos = a.Entities[doe].Position;
            var herd = deer.Where(id => a.Entities.TryGetValue(id, out var o) && (o.Position - doePos).Length < Livestock.AlarmRange - 1).ToList();
            // Vintage-Treue 8, Teil 2: Rehe und Kitze fliehen, der Hirsch wehrt sich mit 50 % (deer-adult.json)
            bool Stag(int id) => server.AnimalForTest(id) is { Variant: Livestock.Male };
            Assert.Eventually(() => herd.All(id => server.AnimalMoodForTest(id) is { Target: null, Fleeing: true }
                                                   || Stag(id) && server.AnimalMoodForTest(id)?.Target == a.PlayerId), Pump, "das Rudel flieht");
            Assert.True(sheep.All(id => server.AnimalMoodForTest(id) is { Target: null }), "die Schafherde bleibt ruhig");

            // Den Widder schlagen: die erwachsenen Schafe der Herde greifen an, Lämmer fliehen
            int ram = sheep[sheepHerd.FindIndex(h => h.Variant == Livestock.Male)];
            Thread.Sleep(500);
            // Schlagen, bis der Treffer sitzt (der Widder läuft herum); dann zählt die Herde in Hörweite (12 Blöcke)
            var lastHit = DateTime.MinValue;
            Assert.Eventually(() =>
            {
                if (server.AnimalMoodForTest(ram)?.Target == a.PlayerId) return true;
                if (DateTime.Now - lastHit > TimeSpan.FromSeconds(1))
                {
                    server.MoveAnimalForTest(ram, feet.Center + new Vec3d(1.5, 0, 0)); // in Reichweite stellen, ein Treffer genügt
                    a.Attack(ram);
                    lastHit = DateTime.Now;
                }
                return false;
            }, Pump, "der Widder wehrt sich");
            Pump();
            var ramPos = a.Entities[ram].Position;
            bool Near(int id) => a.Entities.TryGetValue(id, out var o) && (o.Position - ramPos).Length < Livestock.AlarmRange - 1;
            var ewes = sheep.Where(id => server.AnimalForTest(id) is { Variant: Livestock.Female } && Near(id)).ToList();
            Assert.True(ewes.Count >= 1, "Mutterschafe in Hörweite");
            // Vintage-Treue 8, Teil 2: ein Mutterschaf wehrt sich mit 75 % (sheep-adult.json), sonst flieht es
            Assert.Eventually(() => ewes.All(id => server.AnimalMoodForTest(id) is { } m && (m.Target == a.PlayerId || m.Fleeing)), Pump, "Mutterschafe wehren sich oder fliehen");
            foreach (int id in sheep.Where(id => Livestock.IsYoung(server.AnimalForTest(id)!.Value.Variant) && Near(id)))
                Assert.True(server.AnimalMoodForTest(id) is { Target: null, Fleeing: true }, "Lämmer fliehen");
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    /// <summary>
    /// Loses Futter hinter dem Zaun: Die Tiere stellten sich davor und rührten den vollen Trog nie an. Sie geben auf und fressen aus dem Trog;
    /// erreichbares Futter am Boden nehmen sie weiter zuerst.
    /// </summary>
    [Test]
    public static void FoodBehindAFenceDoesNotKeepAnimalsFromTheTrough()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft_fencefood_" + Guid.NewGuid().ToString("N"));
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Zwei Pferche nebeneinander: links ein Schwein, rechts ein Huhn; vor jedem Zaun liegt Futter, drinnen steht ein Trog
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -10; dz <= 10; dz++)
            for (int dx = -12; dx <= 12; dx++)
            {
                blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            var pens = new[] { feet.Offset(-7, 0, 0), feet.Offset(7, 0, 0) };
            foreach (var pen in pens)
            {
                for (int dz = -4; dz <= 4; dz++)
                for (int dx = -4; dx <= 4; dx++)
                    if (System.Math.Abs(dx) == 4 || System.Math.Abs(dz) == 4) blocks.Add((pen.Offset(dx, 0, dz), BlockIds.WattleFence));
                blocks.Add((pen.Offset(0, 0, -3), BlockIds.Trough));
            }
            server.SetBlocks([.. blocks]);
            Assert.Eventually(() => a.World.GetBlock(pens[1].Offset(0, 0, -3)) == BlockIds.Trough, Pump, "Pferche");
            server.PutInContainerForTest(pens[0].Offset(0, 0, -3), 0, new ItemStack(ItemIds.Carrot, 8));
            server.PutInContainerForTest(pens[1].Offset(0, 0, -3), 0, new ItemStack(ItemIds.Wheat, 8));
            server.DropItemForTest(pens[0].Offset(0, 0, 6).Center, new ItemStack(ItemIds.Carrot, 1));
            server.DropItemForTest(pens[1].Offset(0, 0, 6).Center, new ItemStack(ItemIds.Wheat, 1));

            int pig = server.SpawnAnimalForTest(EntityKind.Pig, Livestock.Female, pens[0].Center);
            server.SpawnChickenForTest(pens[1].Center, Chickens.Hen);
            Assert.Eventually(() => server.ContainerSlotsForTest(pens[0].Offset(0, 0, -3))[0].Count < 8, Pump, "das Schwein frisst aus dem Trog", 40000);
            Assert.Eventually(() => server.ContainerSlotsForTest(pens[1].Offset(0, 0, -3))[0].Count < 8, Pump, "das Huhn frisst aus dem Trog", 40000);
            Assert.True(server.AnimalForTest(pig) is { Portions: >= 1, Tame: true }, "das Schwein hat gefressen");

            // Eine Bache, die eben gefressen hat und auf neun Portionen gesetzt wird, frisst die zehnte gleich und wird trächtig (Probe, Herden)
            server.SpawnAnimalForTest(EntityKind.Pig, Livestock.Male, pens[0].Center);
            server.SetLivestockForTest(pig, portions: 9);
            Assert.Eventually(() => server.AnimalForTest(pig) is { PregnantHours: > 0 }, Pump, "die Bache wird trächtig", 20000);

            // Erreichbares Futter am Boden geht weiter vor: der Trog bleibt voll
            int before = server.ContainerSlotsForTest(pens[0].Offset(0, 0, -3))[0].Count;
            server.DropItemForTest(pens[0].Offset(2, 0, 2).Center, new ItemStack(ItemIds.Berries, 1));
            int second = server.SpawnAnimalForTest(EntityKind.Pig, Livestock.Female, pens[0].Offset(1, 0, 1).Center);
            Assert.Eventually(() => server.AnimalForTest(second) is { Portions: >= 1 }, Pump, "das zweite Schwein frisst", 20000);
            Assert.True(server.ContainerSlotsForTest(pens[0].Offset(0, 0, -3))[0].Count == before, "die Beeren am Boden kommen vor dem Trog");
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
