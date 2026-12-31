using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class SurvivalTests
{
    [Test]
    public static void ClimateFollowsLatitudeSeasonAndHeight()
    {
        var settings = new WorldSettings();
        var climate = new Climate(4711, settings, 0);
        Assert.True(climate.MeanTemperature(0, 20_000) > climate.MeanTemperature(0, -20_000) + 20, "nach Süden wärmer");
        double spawnMean = climate.MeanTemperature(0, 0);
        Assert.True(spawnMean > 5 && spawnMean < 15, $"Startklima gemäßigt ({spawnMean:0.0} °C)");

        var summer = new GameCalendar(48, 9) { TotalDays = 6 * 9 + 4.5 };   // Mitte Juli, Mittag
        var winter = new GameCalendar(48, 9) { TotalDays = 0 * 9 + 4.5 };   // Mitte Januar, Mittag
        int sea = WorldConstants.SeaLevel;
        double tSummer = climate.Temperature(0, sea + 5, 0, summer);
        double tWinter = climate.Temperature(0, sea + 5, 0, winter);
        Assert.True(tSummer > tWinter + 12, $"Sommer {tSummer:0} °C wärmer als Winter {tWinter:0} °C");
        Assert.True(tWinter < 3, $"Winter friert fast ({tWinter:0} °C)");
        double tMountain = climate.Temperature(0, sea + 110, 0, summer);
        Assert.True(tSummer - tMountain > 7, $"oben auf dem Berg kälter ({tMountain:0} °C)");
    }

    [Test]
    public static void VitalsHungerDamageAndFood()
    {
        var v = new Vitals(new WorldSettings());
        var damage = new List<(float Amount, DamageCause Cause)>();
        for (int i = 0; i < 100; i++) v.Tick(1, new VitalsInput(0, false, 20), damage);
        Assert.True(System.Math.Abs(v.Satiety - 1476) < 1, $"100 s in Ruhe kosten 24 Sättigung ({v.Satiety:0})");
        Assert.Equal(15f, v.Health, "volles Leben");

        // Laufen und Kälte zehren mehr.
        float before = v.Satiety;
        for (int i = 0; i < 100; i++) v.Tick(1, new VitalsInput(6, false, -15), damage);
        Assert.True(before - v.Satiety > 200, $"Rennen in der Kälte ({before - v.Satiety:0})");

        // Verhungern
        v.Satiety = 0;
        for (int i = 0; i < 21; i++) v.Tick(1, new VitalsInput(0, false, 20), damage);
        Assert.True(damage.Count(d => d.Cause == DamageCause.Hunger) == 3, "dreimal Hungerschaden in 21 s");

        // Fallen
        damage.Clear();
        v.Health = 15;
        v.Landed(3, false, damage);
        Assert.True(damage.Count == 0, "drei Blöcke tun nicht weh");
        v.Landed(10, true, damage);
        Assert.True(damage.Count == 0, "ins Wasser fallen tut nicht weh");
        v.Landed(10, false, damage);
        Assert.True(System.Math.Abs(v.Health - (15 - 6.5f)) < 0.01, $"zehn Blöcke tief ({v.Health:0.0})");
        v.Health = 15;
        v.Landed(18.4, false, damage);
        Assert.True(!v.IsDead, "18 Blöcke überlebt man gerade noch");
        v.Health = 15;
        v.Landed(18.5, false, damage);
        Assert.True(v.IsDead, "ab 18,5 Blöcken ist ein Sturz mit 15 Leben tödlich");
        v.Health = 15;

        // Ertrinken
        damage.Clear();
        v.Satiety = 1000;
        for (int i = 0; i < 45; i++) v.Tick(1, new VitalsInput(0, true, 20), damage);
        Assert.True(damage.Count(d => d.Cause == DamageCause.Drowning) >= 4, "nach 40 s ohne Luft ertrinkt man");

        // Essen
        var berries = ItemRegistry.Get(ItemIds.Berries).Food!;
        float sat = v.Satiety;
        Assert.True(v.Eat(berries), "Beeren essen");
        Assert.True(System.Math.Abs(v.Satiety - sat - 80) < 0.01, "Beeren sättigen um 80");
        foreach (ushort raw in new[] { ItemIds.RawMeat, ItemIds.RawPoultry, ItemIds.RawBushmeat })
            Assert.True(ItemRegistry.Get(raw) is { IsFood: false, Food.Group: FoodGroup.Protein } && ItemRegistry.Describe(new ItemStack(raw, 1)).Contains("erst garen"), $"{ItemRegistry.Get(raw).Name}: roh nicht essbar");
        Assert.True(ItemRegistry.Get(ItemIds.RawFillet) is { IsFood: true, Food.Satiety: 50 }, "rohen Fisch kann man essen (Vintage Story)");
        Assert.True(v.Nutrients[(int)FoodGroup.Fruit] >= 70, "Obst-Nährstoff steigt");
        Assert.True(v.MaxHealth > 15, "Nährstoffe erhöhen das Leben");
        v.Satiety = Vitals.MaxSatiety;
        float fruit = v.Nutrients[(int)FoodGroup.Fruit];
        Assert.True(v.Eat(berries) && v.Satiety == Vitals.MaxSatiety && v.Nutrients[(int)FoodGroup.Fruit] > fruit, "auch satt isst man, es zählt der Nährwert");

        v.Hurt(100, DamageCause.Command, damage);
        Assert.True(v.IsDead, "tot");
        v.Satiety = 10;
        v.Respawn();
        Assert.True(!v.IsDead && v.Satiety >= Vitals.RespawnSatiety, "wiederbelebt und halb satt");
    }

    [Test]
    public static void PickBerriesEatDieAndRecoverItems()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using (var server = Start(dir))
            using (var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10)))
            {
                var events = new List<ClientEvent>();
                void Pump() => a.Poll(events.Add);
                Assert.Eventually(() => a.Stats is not null, Pump, "Lebenswerte kommen an");
                Assert.True(a.Stats!.Health == 15 && a.Stats.Satiety > 1490, "neu: gesund und satt");

                // Reifen Beerenstrauch setzen und pflücken.
                a.SendChat("/gib berrybush_ripe 1");
                Assert.Eventually(() => a.Inventory[0].Id == BlockIds.BerryBushRipe, Pump, "Strauch im Inventar");
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && a.World.HasChunk(feet.Offset(0, -1, 0).Chunk), Pump, "Chunks am Startpunkt");
                var spot = feet.Offset(1, 0, 0);
                while (!BlockRegistry.IsOpaque(a.World.GetBlock(spot.Offset(0, -1, 0))) || !BlockRegistry.Get(a.World.GetBlock(spot)).Replaceable)
                    spot = spot.Offset(0, BlockRegistry.Get(a.World.GetBlock(spot)).Replaceable ? -1 : 1, 0);
                a.RequestPlace(spot);
                Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.BerryBushRipe, Pump, "Strauch steht");
                a.UseBlock(spot);
                Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.BerryBush, Pump, "Strauch ist abgeerntet");
                Assert.Eventually(() => a.Inventory[0].Id == ItemIds.Berries && a.Inventory[0].Count >= 2, Pump, "zwei bis vier Beeren");
                int berries = a.Inventory[0].Count;

                // Hungrig machen und essen.
                a.SendChat("/satt 500");
                Assert.Eventually(() => a.Stats!.Satiety < 501, Pump, "Sättigung auf 500 gesetzt");
                a.Eat();
                Assert.Eventually(() => a.Stats!.Satiety > 560 && a.Stats.Nutrients[(int)FoodGroup.Fruit] > 60, Pump, "gegessen");
                Assert.Eventually(() => a.Inventory[0].Count == berries - 1, Pump, "eine Beere weniger");

                // Sterben: alles fällt zu Boden.
                a.SendChat("/gib fackel 7");
                Assert.Eventually(() => a.Inventory.Snapshot().Any(s => s.Id == BlockIds.Torch), Pump, "Fackeln");
                a.SendChat("/schaden 100");
                Assert.Eventually(() => a.IsDead && events.Any(e => e is ClientEvent.Died), Pump, "gestorben");
                Assert.Eventually(() => a.Inventory.Snapshot().All(s => s.IsEmpty), Pump, "Inventar leer");
                Assert.Eventually(() => a.Entities.Values.Count(e => e.Kind == EntityKind.Item) >= 2, Pump, "Gegenstände liegen am Boden");
                Assert.Eventually(() => a.Entities.Values.Where(e => e.Kind == EntityKind.Item).All(e => System.Math.Abs(e.Position.Y - System.Math.Round(e.Position.Y)) < 0.05), Pump, "Gegenstände sind gelandet", 8000);

                // Wiederbeleben am Startpunkt: dort liegt alles und wird aufgesammelt.
                a.Respawn();
                Assert.Eventually(() => !a.IsDead, Pump, "wiederbelebt");
                Assert.Eventually(() => a.Inventory.Snapshot().Any(s => s.Id == BlockIds.Torch && s.Count == 7), Pump, "Fackeln wieder aufgesammelt");
                Assert.Eventually(() => a.Entities.Values.All(e => e.Kind != EntityKind.Item), Pump, "nichts liegt mehr herum"); // Schmetterlinge zählen nicht

                // Wegwerfen und beim Neustart behalten.
                a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == BlockIds.Torch));
                a.Drop(wholeStack: true);
                Assert.Eventually(() => a.Entities.Values.Any(e => e.Kind == EntityKind.Item), Pump, "Fackeln geworfen");
                a.SendChat("/satt 321");
                Assert.Eventually(() => a.Stats!.Satiety < 322, Pump, "Sättigung gesetzt");
            }

            using (var server = Start(dir))
            using (var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10)))
            {
                void Pump() => a.Poll(_ => { });
                // Sie liegen noch da oder sind gleich wieder aufgesammelt (Anna steht daneben).
                Assert.Eventually(() => a.Entities.Values.Any(e => e.Kind == EntityKind.Item) || a.Inventory.Snapshot().Any(s => s.Id == BlockIds.Torch && s.Count == 7), Pump,
                    "geworfene Fackeln sind nach dem Neustart noch da");
                Assert.Eventually(() => a.Stats is not null, Pump, "Lebenswerte nach Neustart");
                Assert.True(a.Stats!.Satiety is > 300 and < 322, $"Sättigung gespeichert ({a.Stats.Satiety:0})");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void WolfAttacksAndCanBeKilled()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = Start(dir);
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var events = new List<ClientEvent>();
            void Pump() => a.Poll(events.Add);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && a.Stats is not null, Pump, "angekommen");

            a.SendChat("/tier wolf");
            Assert.Eventually(() => a.Entities.Values.Any(e => e.Kind == EntityKind.Wolf), Pump, "ein Wolf erscheint");
            int wolf = a.Entities.Values.First(e => e.Kind == EntityKind.Wolf).Id;
            server.SetFedForTest(wolf, 0.1); // satt ließe er sie in Ruhe
            Assert.Eventually(() => events.Any(e => e is ClientEvent.Hurt { Cause: (byte)DamageCause.Creature }), Pump, "der Wolf beißt", 20000);
            Assert.Eventually(() => events.Any(e => e is ClientEvent.Knockback), Pump, "der Biss stößt zurück"); // eigene Nachricht gleich nach dem Schaden
            int strike = events.FindIndex(e => e is ClientEvent.EntityStrike x && x.Id == wolf), bite = events.FindIndex(e => e is ClientEvent.Hurt { Cause: (byte)DamageCause.Creature });
            Assert.True(strike >= 0 && strike < bite, $"der Wolf holt sichtbar aus, bevor er beißt (Meldung {strike}, Biss {bite})");

            // Mit den Fäusten erlegen (29 Treffer: Die Faust macht 0,5 Schaden, das Fell hält ein Zehntel ab), zwischendurch heilen: Zwei Bisse töten.
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int hits = 0;
            while (a.Entities.ContainsKey(wolf) && sw.Elapsed < TimeSpan.FromSeconds(40))
            {
                a.Attack(wolf);
                hits++;
                if (hits % 2 == 0) a.SendChat("/heilen");
                for (var pause = System.Diagnostics.Stopwatch.StartNew(); pause.ElapsedMilliseconds < 560; Thread.Sleep(10)) Pump(); // länger als die Unverwundbarkeit
            }
            Assert.True(!a.Entities.ContainsKey(wolf), $"Wolf erlegt ({hits} Schläge)");
            Assert.True(events.Count(e => e is ClientEvent.EntityHurt h && h.Id == wolf) >= 28, "jeder Treffer wird angezeigt");
            // Der Wolf bleibt als Kadaver liegen; Fleisch und Fell gibt es erst beim Ausnehmen mit dem Messer.
            Assert.Eventually(() => a.Entities.Values.Any(e => e.Kind == EntityKind.Carcass && e.ItemId == (ushort)EntityKind.Wolf), Pump, "Kadaver liegt da");
            int carcass = a.Entities.Values.First(e => e.Kind == EntityKind.Carcass).Id;
            Assert.True(!a.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.RawMeat), "ohne Ausnehmen kein Fleisch");
            a.UseEntity(carcass);
            Assert.Eventually(() => events.Any(e => e is ClientEvent.Chat c && c.Text.Contains("Messer")), Pump, "mit bloßen Händen geht es nicht");
            Assert.True(a.Entities.ContainsKey(carcass), "Kadaver noch da");

            a.SendChat("/gib flint_knife");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.FlintKnife) == 1, Pump, "Messer");
            a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.FlintKnife));
            Pump();

            // Zu kurz gehalten: der Server nimmt es nicht an.
            a.Butcher(carcass, false);
            a.Butcher(carcass, true);
            for (int i = 0; i < 25; i++) { Pump(); Thread.Sleep(20); }
            Assert.True(a.Container is null && a.Entities.TryGetValue(carcass, out var early) && !Remains.UnpackButchered(early.Count),
                "zu kurz gehalten: nicht ausgenommen");

            // Lange genug gehalten: das Fenster mit der Ausbeute geht auf.
            a.Butcher(carcass, false);
            var held = DateTime.UtcNow.AddSeconds(Remains.ButcherSeconds(EntityKind.Wolf) + 0.1);
            while (DateTime.UtcNow < held) { Pump(); Thread.Sleep(20); }
            a.Butcher(carcass, true);
            Assert.Eventually(() => a.Container is { Kind: ContainerKind.Carcass } c
                                    && c.Slots.Any(s => s.Id == ItemIds.RawBushmeat) && c.Slots.Any(s => s.Id == ItemIds.Hide), Pump, "Ausbeute-Fenster mit Fleisch und Fell");
            Assert.True(a.Container!.Label.StartsWith("Wolf, "), $"Titel nennt Tier und Ernährungszustand ({a.Container.Label})");
            Assert.Eventually(() => a.Entities.TryGetValue(carcass, out var c) && Remains.UnpackButchered(c.Count), Pump, "Kadaver gilt als ausgenommen");
            Assert.True(a.Inventory.Snapshot().First(s => s.Id == ItemIds.FlintKnife).Data == 1, "Messer nutzt sich ab");
            Assert.Equal(0, a.Inventory.CountOf(ItemIds.RawMeat), "noch nichts im Inventar");

            // Umschalt+Klick auf jedes Feld legt alles ins Inventar; leer: Fenster zu, Knochen bleiben liegen.
            var loot = a.Container.Slots.ToArray();
            for (int i = 0; i < loot.Length; i++)
                if (!loot[i].IsEmpty) a.ClickSlot(SlotArea.Container, i, 2);
            int meat = loot.Where(s => s.Id == ItemIds.RawMeat).Sum(s => s.Count);
            int hides = loot.Where(s => s.Id == ItemIds.Hide).Sum(s => s.Count);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.RawMeat) == meat && a.Inventory.CountOf(ItemIds.Hide) == hides, Pump, "Ausbeute im Inventar");
            Assert.Eventually(() => a.Container is null && !a.Entities.ContainsKey(carcass) && a.Entities.Values.Any(e => e.Kind == EntityKind.Bones),
                Pump, "Fenster zu, Knochen bleiben liegen");

            int bones = a.Entities.Values.First(e => e.Kind == EntityKind.Bones).Id;
            a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), s => s.IsEmpty));
            a.UseEntity(bones);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Bone) == Remains.BoneCount(EntityKind.Wolf), Pump, "Knochen aufgesammelt");
            Assert.Eventually(() => !a.Entities.ContainsKey(bones), Pump, "Knochen weg");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void AnimalsByDayMonstersAtNight()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = Start(dir, creatures: true);
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            Assert.Eventually(() => a.Entities.Values.Any(e => Creatures.IsCreature(e.Kind) && Creatures.Get(e.Kind).Category != CreatureCategory.Monster),
                Pump, "Tiere erscheinen am Tag", 30000);
            Assert.True(!a.Entities.Values.Any(e => e.Kind == EntityKind.Mudwalker), "keine Schlickgänger am hellen Tag");
            a.SendChat("/zeit nacht");
            Assert.Eventually(() => a.Entities.Values.Any(e => e.Kind == EntityKind.Mudwalker || e.Kind == EntityKind.Crawler),
                Pump, "nachts kommen Monster", 30000);
            int creatures = a.Entities.Values.Count(e => Creatures.IsCreature(e.Kind));
            Assert.True(creatures <= GameServer.AnimalsPerPlayer + Hunger.MorePrey(Hunger.MostHunters, GameServer.AnimalsPerPlayer) + Hunger.MostHunters + GameServer.MonstersPerPlayer + 4, $"nicht zu viele ({creatures})");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void ButcherYieldFollowsNutrition()
    {
        var deer = Creatures.Get(EntityKind.Deer);
        var rng = new Random(5);
        double Avg(CreatureDef def, ushort item, double nutrition) => Enumerable.Range(0, 3000)
            .Average(_ => Remains.RollDrops(def, nutrition, rng).Where(s => s.Id == item).Sum(s => s.Count));
        // Vintage Story: Gewicht 0,5 bis 1 wirkt auf Fleisch und Fett, nicht auf Fell und Federn
        double thin = Avg(deer, ItemIds.RawMeat, 0), fat = Avg(deer, ItemIds.RawMeat, 1);
        Assert.True(thin is > 2.3 and < 2.7 && fat is > 4.8 and < 5.2, $"Reh (wie Spießhirsch 5 ± 2): leicht {thin:0.00}, schwer {fat:0.00} Fleisch im Mittel");
        double hideThin = Avg(deer, ItemIds.Hide, 0), hideFat = Avg(deer, ItemIds.Hide, 1);
        Assert.True(Math.Abs(hideThin - hideFat) < 0.2 && hideFat is > 3.2 and < 3.6, $"Fell unabhängig vom Gewicht ({hideThin:0.00}, {hideFat:0.00})");
        var wolf = Creatures.Get(EntityKind.Wolf);
        Assert.True(Avg(wolf, ItemIds.Tallow, 1) is > 1.15 and < 1.35 && Avg(wolf, ItemIds.RawBushmeat, 1) is > 6.8 and < 7.2, "Wolf: 7 ± 1 Fleisch, 1,25 Fett");
        var chicken = Creatures.Get(EntityKind.Chicken);
        Assert.True(Avg(chicken, ItemIds.Feather, 0) is > 11.5 and < 12.5 && Avg(chicken, ItemIds.RawPoultry, 1) is > 1.65 and < 1.85,
            "Huhn: 12 ± 4 Federn, 1,75 Geflügel");
        Assert.True(Remains.ButcherSeconds(EntityKind.Bear) == 5 && Remains.ButcherSeconds(EntityKind.Chicken) == 5, "Ausnehmen dauert 5 Sekunden");
        Assert.True(Math.Abs(Remains.YieldFactor(Remains.NutritionForWeight(0.66)) - 0.66) < 1e-9, "Gewicht und Ernährungszustand passen zusammen");
        Assert.Equal("abgemagert", Remains.NutritionName(0.1), "Stufe 0");
        Assert.Equal("fett", Remains.NutritionName(0.9), "Stufe 3");
        int packed = Remains.Pack(0.63, true);
        Assert.True(Math.Abs(Remains.UnpackNutrition(packed) - 0.63) < 1e-9 && Remains.UnpackButchered(packed), "Ernährung und „ausgenommen“ gehen übers Netz");
        Assert.True(!Remains.UnpackButchered(Remains.Pack(1, false)), "nicht ausgenommen");
    }

    [Test]
    public static void RayHitsCreatureBox()
    {
        var eye = new Vec3d(0, 1.6, 0);
        var dir = new Vec3d(0, 0, -1);
        double? d = GameClient.RayBox(eye, dir, new Vec3d(-0.3, 0, -3.3), new Vec3d(0.3, 1.8, -2.7));
        Assert.True(d is { } v && System.Math.Abs(v - 2.7) < 1e-9, "trifft die Vorderseite");
        Assert.True(GameClient.RayBox(eye, dir, new Vec3d(1, 0, -3), new Vec3d(2, 1, -2)) is null, "daneben");
        Assert.True(GameClient.RayBox(eye, dir, new Vec3d(-1, 0, 2), new Vec3d(1, 2, 3)) is null, "hinter dem Auge");
    }

    /// <summary>
    /// Ein Tier, das halb in einer Stufe erscheint, schiebt sich nach oben frei und läuft los. Vorher steckte es für immer fest;
    /// daran hing, dass der Wolf in <see cref="WolfAttacksAndCanBeKilled"/> manchmal nie biss.
    /// </summary>
    [Test]
    public static void CreatureStuckInBlockGetsFree()
    {
        var world = new StepWorld();
        for (int x = -4; x <= 4; x++)
        for (int z = -4; z <= 4; z++)
        {
            world.Map[new BlockPos(x, 0, z)] = BlockIds.Stone;
            if (x >= 1) world.Map[new BlockPos(x, 1, z)] = BlockIds.Stone; // Stufe ab x = 1
        }
        var wolf = Creatures.Get(EntityKind.Wolf);
        var body = new EntityBody(wolf.HalfWidth, wolf.Height) { Position = new Vec3d(0.92, 1.5, 0.5) }; // ragt in die Stufe
        Assert.True(body.Collides(world, body.Position), "steckt anfangs in der Stufe");
        for (int i = 0; i < 40; i++) body.Step(world, 0, -1, wolf.RunSpeed, false, 1.0 / 20);
        Assert.True(!body.Collides(world, body.Position), "ist frei");
        Assert.True(body.Position.Z < -1.0, $"läuft los (z = {body.Position.Z:0.00})");
    }

    /// <summary>Wer mitten im Fallen versetzt wird, darf den Höhenunterschied des Versetzens nicht als Sturz bezahlen. Ein echter Sturz tut weiter weh.</summary>
    [Test]
    public static void TeleportWhileFallingIsNoFall()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = Start(dir);
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            void Until(Func<bool> done, string what) => Assert.Eventually(done, Pump, what, 20000);
            var feet = a.StartPosition.ToBlockPos();
            Until(() => a.World.HasChunk(feet.Chunk) && a.Stats is not null, "Welt und Werte da");
            server.FillForTest(feet.Offset(-1, 0, -1), feet.Offset(1, 14, 1), BlockIds.Air);
            server.FillForTest(feet.Offset(-1, -1, -1), feet.Offset(1, -1, 1), BlockIds.Stone);
            var ground = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
            var air = ground with { Y = ground.Y + 12 };
            float full = a.Stats!.MaxHealth;
            float Settled(string what) // zwei frische Meldungen abwarten: die erste kann noch unterwegs gewesen sein
            {
                for (int i = 0; i < 2; i++)
                {
                    var before = a.Stats;
                    Until(() => !ReferenceEquals(a.Stats, before), what);
                }
                return a.Stats!.Health;
            }

            a.SendMove(air, 0, 0);
            Until(() => server.PositionForTest("Anna") == air, "in der Luft");
            a.SendChat(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"/tp {ground.X} {ground.Y} {ground.Z}"));
            Until(() => server.PositionForTest("Anna") == ground, "versetzt");
            a.SendMove(ground, 0, 0);
            float after = Settled("Werte nach dem Versetzen");
            Assert.True(after > full - 0.01f, $"Versetzen tut nicht weh ({after} von {full})");

            a.SendMove(air, 0, 0);
            Until(() => server.PositionForTest("Anna") == air, "wieder in der Luft");
            a.SendMove(ground, 0, 0);
            Until(() => a.Stats!.Health < full - 5, "ein echter Sturz aus zwölf Blöcken tut weh");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    private sealed class StepWorld : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static GameServer Start(string dir, bool creatures = false)
    {
        var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir,
            WorldName = "Testwelt",
            Seed = 4711,
            Port = 0,
            BindAddress = IPAddress.Loopback,
            ViewDistance = 2,
            Admins = ["Anna"],
            SpawnCreatures = creatures,
        });
        server.Start();
        return server;
    }
}
