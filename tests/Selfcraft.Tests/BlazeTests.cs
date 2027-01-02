using System.Net;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Client;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.SleepWorkTests.Game;

namespace Selfcraft.Tests;

/// <summary>Übergreifendes Feuer (Blazes.cs, GameServer.Blazes.cs): was brennt, wie weit es wandert, wie man es löscht und womit es anfängt.</summary>
public static class BlazeTests
{
    private static ushort At(Game g, BlockPos p) => g.Anna.World.GetBlock(p);

    /// <summary>Sofort weiterrechnen, bis kein Feuer mehr brennt (höchstens <paramref name="seconds"/> Sekunden Spielzeit).</summary>
    private static void BurnOut(Game g, int seconds = 400)
    {
        Seconds(g, seconds, () => g.Server.BlazeCountForTest == 0);
        Assert.Equal(0, g.Server.BlazeCountForTest, "nichts brennt mehr");
    }

    private static void Seconds(Game g, double seconds, Func<bool>? until = null) => g.Server.HoldForTest(() =>
    {
        for (int i = 0; i < seconds * 20 && until?.Invoke() != true; i++) g.Server.StepForTest();
    });

    private static Game Clear()
    {
        var g = new Game(wildfire: true);
        g.Anna.SendChat("/wetter klar");
        return g;
    }

    private static int OnGround(Game g, ushort item) => g.Anna.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == item).Sum(e => e.Count);

    [Test]
    public static void PlantsLeavesAndWoodBurn()
    {
        foreach (ushort id in new[] { BlockIds.TallGrass, BlockIds.Log, BlockIds.Leaves, BlockIds.Planks, BlockIds.Chest, BlockIds.FirewoodPile, BlockIds.StrawBed })
            Assert.True(Blazes.Burnable(id), BlockRegistry.Get(id).Name + " brennt");
        foreach (ushort id in new[] { BlockIds.Air, BlockIds.Stone, BlockIds.Water, BlockIds.Campfire, BlockIds.CampfireLit, BlockIds.PitKiln, BlockIds.CharcoalPitLit, BlockIds.Torch,
                     BlockIds.WattleDaub, BlockIds.StoragePipe, BlockIds.InputChest, BlockIds.OutputChest, BlockIds.Construct, BlockIds.Sawmill, BlockIds.Lever })
            Assert.True(!Blazes.Burnable(id), BlockRegistry.Get(id).Name + " brennt nicht");
        foreach (var def in BlockRegistry.All.Where(d => Soil.IsGrass(d.Id) || Soil.IsFarmland(d.Id) || d.Id == Soil.Dirt(Soil.DefaultTier)))
            Assert.True(!Blazes.Burnable(def.Id), def.Name + " ist Erde und brennt nicht, nur was darauf wächst");
        Assert.True(Blazes.BurnsInPlace(BlockIds.TallGrass) && !Blazes.BurnsInPlace(BlockIds.Log), "Gras brennt auf der Stelle, am Stamm steht die Flamme daneben");
        for (int i = 0; i < Blazes.States; i++)
        {
            var id = (ushort)(BlockIds.Blaze + i);
            Assert.True(!Blazes.Burnable(id) && Flames.Of(id).Count == 1 && !BlockRegistry.Get(id).Solid && BlockRegistry.Get(id).Replaceable, $"Flamme {i}");
        }
    }

    /// <summary>
    /// Was als Holz, Pflanze oder Laub gilt und trotzdem nicht brennt. Kommt ein Holzblock dazu, brennt er von selbst; gehört er zu einer
    /// Anlage, die ein Grasbrand nicht fressen soll, kommt er in <see cref="Blazes"/> und hier in die Liste.
    /// </summary>
    [Test]
    public static void SparedWoodIsKnown()
    {
        string[] known =
        [
            "Achse", "Akku", "Annahmetruhe", "Ausgabetruhe", "Einfacher Blasebalg", "Kleiner Blasebalg", "Großer Blasebalg", "Blühende Seerose", "Bremse", "Brenngrube", "Brennende Brenngrube", "Brennende Feuerstelle", "Bronzeliege",
            "Erztasche", "Etagenbett", "Fallgatter", "Feigenkaktus", "Fellbeutel", "Feste Erztasche", "Fester Lederrucksack", "Feuerstelle", "Förderband", "Geschnittener Rohrkolben", "Glimmender Meiler", "Glut", "Großes Wasserrad", "Großes Zahnrad", "Göpel", "Handbohrer", "Handkorb", "Hebel",
            "Heizdeckenbett", "Holzrinne", "Holzrolle", "Kleines Wasserrad", "Konstruktionsblock", "Kugelkaktus", "Kunstfaserrucksack", "Kupplung", "Köcher", "Lagerbrett", "Lagerbuch", "Lagerkontor", "Lagerleitung",
            "Laichkraut", "Lederrucksack", "Lehmflechtwerk", "Leinentasche", "Lötplatz", "Orgelkaktus", "Pochwerk", "Reuse", "Rohrkolben", "Rutsche", "Saatguttasche", "Schilf", "Schleifrad", "Schöpfrad", "Seerose", "Stahlrohrbett", "Stromschalter",
            "Strommast", "Sägewerk", "Säulenkaktus", "Tragegestell", "Trichter", "Verstellbett", "Verteilergetriebe", "Wasserradnabe", "Werkzeuggürtel", "Windrotor", "Winkelgetriebe", "Übertragung",
            // Deko: Geweihhalterungen und Galionsfiguren bleiben bei einem Grasbrand stehen, samt Trophäe
            "Eckige Geweihhalterung", "Rautenförmige Geweihhalterung", "Schildförmige Geweihhalterung", "Bären-Galionsfigur", "Zahnrad-Galionsfigur", "Sirenen-Galionsfigur",
            "Schädel-Galionsfigur", "Wolfs-Galionsfigur",
            // Flora: saftige Kakteen wie die übrigen
            "Saguaro", "Blühender Saguaro", "Silberkerzenkaktus",
            "Stirnrad", "Aufzugswinde", "Brückenwinde", "Dreschmaschine", // wie die übrigen Teile der Wellen
            "Regentonne", // voll Wasser
            "Walkmühle", "Töpferscheibe mit Riemen", // wie die übrigen Maschinen an der Welle
            "Massagebett", "Luftmatratze", "Biwakzelt", "Leuchtfarbe", // wie die übrigen Betten ab Strom; die Farbe fällt mit ihrer Wand
            "Beschlagene Truhe", "Thermometer", // Eisen ringsum; eine Handbreit Holz an der Wand
            "Tragekiepe", "Botentasche", "Reisetasche", "Werkzeugtasche", // wie die übrigen Taschen: Was darin liegt, geht nicht verloren
            // Freizeit: Feuerwerk geht an der Lunte los, nicht im Grasbrand; das Windspiel hängt frei unter seiner Decke
            "Kugelrakete,", "Ringrakete,", "Palmenrakete,", "Trauerweide,", "Doppelkugel,", "Knisterrakete,", "Feuerfontäne,", "Römisches Licht,", "Feuerrad", "Böller", "Feuerwerksbatterie", "Zündschnur", "Windspiel",
            "Fassanschluss", "Flüssigkeitseinlass", "Flüssigkeitsauslass", // Paket Pipeline: wie die Lagerleitung, an der sie sitzen
            "Versunkene Kiste", "Leere versunkene Kiste", // Paket Relics: mit Wasser vollgesogen, im Wrack
        ];
        // was im Wasser wächst oder liegt oder darauf schwimmt (Waterlife), brennt nie, Pilze auch nicht
        bool Wet(ushort id) => Waterlife.Is(id) || Waterlife.IsAfloat(id) || Mushrooms.Is(id);
        Assert.True(BlockRegistry.All.All(d => !Wet(d.Id) || !Blazes.Burnable(d.Id)), "im Wasser brennt nichts, Pilze nirgends");
        var spared = BlockRegistry.All.Where(d => !Wet(d.Id) && d.Material is BlockMaterial.Wood or BlockMaterial.Plant or BlockMaterial.Leaves && !Blazes.Burnable(d.Id)).Select(d => d.Name).Distinct().ToList();
        var unknown = spared.Where(n => !known.Any(k => n == k || n.StartsWith(k + " "))).ToList();
        Assert.True(unknown.Count == 0, "brennt nicht, steht aber nicht in der Liste: " + string.Join(", ", unknown));
        var burning = known.Where(k => !spared.Any(n => n == k || n.StartsWith(k + " "))).ToList();
        Assert.True(burning.Count == 0, "steht in der Liste, brennt aber: " + string.Join(", ", burning));
    }

    [Test]
    public static void GrassBurnsAwayAndLeavesNothing()
    {
        using var g = Clear();
        BlockPos grass = g.P(3, 0, 0), ground = g.P(3, -1, 0);
        ushort soil = Soil.Grass(Soil.DefaultTier);
        g.Build((ground, soil), (grass, BlockIds.TallGrass));
        g.Server.KindleForTest(grass);
        g.Wait(() => At(g, grass) == BlockIds.Blaze, "Gras brennt an seiner Stelle");
        BurnOut(g);
        g.Wait(() => At(g, grass) == BlockIds.Air, "verbrannt");
        Assert.True(At(g, ground) == soil, "der Grasblock darunter bleibt, wie er ist");
        Assert.Equal(0, g.Anna.Entities.Values.Count(e => e.Kind == EntityKind.Item), "nichts bleibt liegen");
    }

    /// <summary>Zwei Schritte weit, nicht weiter; und die Flamme steht neben dem Holz, das danach weg ist.</summary>
    [Test]
    public static void FireStopsAtItsReach()
    {
        using var g = Clear();
        var row = Enumerable.Range(0, 9).Select(i => g.P(2 + i, 0, 2)).ToArray();
        g.Build([.. row.Select(p => (p, BlockIds.Planks))]);
        g.Server.KindleForTest(row[0], 2);
        g.Wait(() => At(g, row[0].Offset(0, 1, 0)) == Blazes.Beside(3), "die Flamme steht auf dem Brett");
        BurnOut(g);
        g.Wait(() => At(g, row[0]) == BlockIds.Air, "das erste Brett ist verbrannt");
        Assert.True(row.Skip(3).All(p => At(g, p) == BlockIds.Planks), "ab dem vierten bleibt alles stehen");
    }

    /// <summary>Ein ganzes Bretterfeld: Der Brand kommt voran, wird nie größer als erlaubt und hört von selbst auf.</summary>
    [Test]
    public static void BigFireSpreadsAndDies()
    {
        using var g = Clear();
        var field = (from x in Enumerable.Range(0, 14) from z in Enumerable.Range(-6, 13) select g.P(x, 0, z)).Where(p => p != g.Feet).ToArray();
        g.Build([.. field.Select(p => (p, BlockIds.Planks))]);
        foreach (var (x, z) in new[] { (6, 0), (2, -4), (2, 4), (11, -4), (11, 4) }) g.Server.KindleForTest(g.P(x, 0, z)); // eine einzelne Flamme stirbt manchmal gleich
        int most = 0, gone = 0;
        g.Server.HoldForTest(() =>
        {
            for (int i = 0; i < 20 * 600 && g.Server.BlazeCountForTest > 0; i++)
            {
                g.Server.StepForTest();
                most = System.Math.Max(most, g.Server.BlazeCountForTest);
            }
            gone = field.Count(p => g.Server.BlockForTest(p) == BlockIds.Air);
        });
        Assert.Equal(0, g.Server.BlazeCountForTest, "der Brand ist aus");
        Assert.True(most is > 5 and <= FireRules.MaxBlazes, $"höchstens {most} Flammen auf einmal");
        Assert.True(gone > 10, $"{gone} Bretter verbrannt");
    }

    [Test]
    public static void ChestSpillsAndFirewoodBurns()
    {
        using var g = Clear();
        BlockPos chest = g.P(3, 0, 0), pile = g.P(6, 0, 0);
        g.Build((chest, BlockIds.Chest), (pile, BlockIds.FirewoodPile));
        g.Put(chest, 0, ItemIds.Flint, 7);
        g.Put(pile, 0, ItemIds.Firewood, 32);
        g.Server.KindleForTest(chest, 0);
        g.Server.KindleForTest(pile, 0);
        BurnOut(g);
        g.Wait(() => At(g, chest) == BlockIds.Air && At(g, pile) == BlockIds.Air, "beide weg");
        g.Wait(() => OnGround(g, ItemIds.Flint) == 7, "der Inhalt der Truhe liegt am Boden");
        Assert.True(OnGround(g, BlockIds.Chest) == 0 && OnGround(g, ItemIds.Firewood) == 0, "Truhe und Feuerholz sind verbrannt");
    }

    [Test]
    public static void BedsDoorsAndTorchesGoClean()
    {
        using var g = Clear();
        BlockPos foot = g.P(-4, 0, -3), post = g.P(5, 0, 0);
        var bed = new[] { foot }.Concat(new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Select(d => foot.Offset(d.Item1, 0, d.Item2))).Where(p => Sleeping.Is(At(g, p))).ToArray();
        Assert.Equal(2, bed.Length, "das Strohbett liegt auf zwei Blöcken");
        g.Build((post, BlockIds.Planks), (post.Offset(0, 1, 0), BlockIds.Torch));
        g.Server.KindleForTest(foot, 0);
        g.Server.KindleForTest(post, 0);
        BurnOut(g);
        g.Wait(() => bed.All(p => At(g, p) == BlockIds.Air), "kein halbes Bett bleibt");
        g.Wait(() => At(g, post) == BlockIds.Air && At(g, post.Offset(0, 1, 0)) == BlockIds.Air && OnGround(g, BlockIds.Torch) == 1, "die Fackel auf dem Brett fällt herunter");
    }

    [Test]
    public static void RainAndWaterPutItOut()
    {
        using var g = Clear();
        BlockPos open = g.P(3, 0, -4), roofed = g.P(8, 0, 4), wet = g.P(12, 0, -4);
        g.Build((open, BlockIds.Log), (roofed, BlockIds.Log), (wet, BlockIds.Log), (roofed.Offset(0, 4, 0), BlockIds.Stone));
        g.Server.KindleForTest(open, 0);
        g.Server.KindleForTest(roofed, 0);
        g.Server.KindleForTest(wet, 0);
        Assert.Equal(3, g.Server.BlazeCountForTest, "drei Stämme brennen");
        g.Build((wet.Offset(1, 1, 0), BlockIds.Water));
        g.Wait(() => !Blazes.Is(At(g, wet.Offset(0, 1, 0))), "Wasser neben der Flamme löscht");
        g.Anna.SendChat("/wetter regen");
        g.Wait(() => !Blazes.Is(At(g, open.Offset(0, 1, 0))), "der Regen löscht im Freien");
        Assert.True(Blazes.Is(At(g, roofed.Offset(0, 1, 0))), "unter dem Dach brennt es weiter");
        Assert.True(At(g, open) == BlockIds.Log && At(g, wet) == BlockIds.Log, "gelöscht heißt: Das Holz bleibt");
        g.Server.KindleForTest(open, 0);
        Assert.Equal(1, g.Server.BlazeCountForTest, "im Regen fängt nichts Feuer");
    }

    [Test]
    public static void BucketHandAndEarthPutItOut()
    {
        using var g = Clear();
        BlockPos a = g.P(2, 0, 0), b = g.P(3, 0, 0), hit = g.P(2, 0, 2), cover = g.P(2, 0, -2);
        g.Build((a, BlockIds.Log), (b, BlockIds.Log), (hit, BlockIds.Log), (cover, BlockIds.Log));
        foreach (var p in new[] { hit, cover }) g.Server.KindleForTest(p, 0);
        g.Wait(() => Blazes.Is(At(g, hit.Offset(0, 1, 0))) && Blazes.Is(At(g, cover.Offset(0, 1, 0))), "zwei brennen");
        g.Anna.RequestBreak(hit.Offset(0, 1, 0));
        g.Wait(() => At(g, hit.Offset(0, 1, 0)) == BlockIds.Air, "ausgeschlagen");
        g.Build((cover.Offset(0, 1, 0), BlockIds.Dirt));
        g.Wait(() => g.Server.BlazeCountForTest == 0, "ausgeschlagen und zugedeckt");
        Assert.True(At(g, hit) == BlockIds.Log && At(g, cover) == BlockIds.Log && At(g, cover.Offset(0, 1, 0)) == BlockIds.Dirt, "das Holz bleibt");

        foreach (var p in new[] { a, b }) g.Server.KindleForTest(p, 0);
        g.Wait(() => Blazes.Is(At(g, a.Offset(0, 1, 0))) && Blazes.Is(At(g, b.Offset(0, 1, 0))), "zwei nebeneinander");
        g.Anna.SendChat("/gib bucket_water 1");
        g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.BucketWater) == 1, "Eimer Wasser");
        g.Anna.SelectSlot(Enumerable.Range(0, Inventory.HotbarSize).First(i => g.Anna.Inventory[i].Id == ItemIds.BucketWater));
        g.Anna.UseBlock(a);
        g.Wait(() => g.Server.BlazeCountForTest == 0 && !Blazes.Is(At(g, a.Offset(0, 1, 0))) && !Blazes.Is(At(g, b.Offset(0, 1, 0))), "ein Eimer löscht beide");
        g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.Bucket) == 1 && g.Anna.Inventory.CountOf(ItemIds.BucketWater) == 0, "der Eimer ist leer");
    }

    [Test]
    public static void WorldRuleTurnsItOff()
    {
        using var g = Clear();
        var log = g.P(3, 0, 0);
        g.Build((log, BlockIds.Log));
        g.Server.KindleForTest(log);
        g.Wait(() => Blazes.Is(At(g, log.Offset(0, 1, 0))), "brennt");
        g.Anna.SendChat("/feuer aus");
        g.Wait(() => At(g, log.Offset(0, 1, 0)) == BlockIds.Air, "aus löscht, was brennt");
        g.Server.KindleForTest(log);
        Assert.Equal(0, g.Server.BlazeCountForTest, "und nichts fängt mehr Feuer");
        Assert.True(!g.Server.Info.Settings.FireSpread, "steht in der Welt");
        g.Anna.SendChat("/feuer an");
        g.Wait(() => g.Server.Info.Settings.FireSpread, "wieder an");
        g.Server.KindleForTest(log);
        Assert.Equal(1, g.Server.BlazeCountForTest, "brennt wieder");
    }

    /// <summary>Funken der Brenngrube: 2 Blöcke zur Seite, 3 nach oben, weiter nicht.</summary>
    [Test]
    public static void KilnEmbersReachTwoAsideAndThreeUp()
    {
        using var g = Clear();
        var kiln = g.P(6, -1, 0);
        g.Build((kiln, BlockIds.PitKiln), (kiln.Offset(3, 1, 0), BlockIds.Planks), (kiln.Offset(0, 4, 0), BlockIds.Planks), (kiln.Offset(-3, 1, 3), BlockIds.TallGrass));
        for (int i = 0; i < 20; i++) g.Server.FlyEmbersForTest(kiln);
        Assert.Equal(0, g.Server.BlazeCountForTest, "drei zur Seite und vier nach oben ist weit genug weg");
        g.Build((kiln.Offset(2, 1, 0), BlockIds.Log));
        g.Server.FlyEmbersForTest(kiln);
        g.Wait(() => Blazes.Is(At(g, kiln.Offset(2, 2, 0))), "zwei zur Seite fängt Feuer");
        g.Server.KindleForTest(kiln);
        Assert.True(g.Server.BlockForTest(kiln) == BlockIds.PitKiln, "die Brenngrube selbst nie");
    }

    [Test]
    public static void OpenPileSetsItsNeighborsOnFire()
    {
        using var g = Clear();
        BlockPos pile = g.P(3, 0, 0), fire = g.P(3, 1, 0), wood = g.P(4, 0, 0);
        g.Build((pile, BlockIds.FirewoodPile), (fire, BlockIds.Campfire), (wood, BlockIds.Log));
        g.Put(pile, 0, ItemIds.Firewood, FireRules.PileMax);
        g.Put(fire, ContainerRules.FuelSlot, ItemIds.Firewood, FireRules.FirepitWood);
        g.Server.IgniteForTest(fire);
        g.Wait(() => At(g, pile) == BlockIds.CharcoalPitLit, "der Stapel glimmt");
        Assert.Equal(0, g.Server.BlazeCountForTest, "in der Minute zum Abdecken steckt er nichts an");
        g.Server.SetProgressForTest(pile, 0.5, timer: 0);
        g.Wait(() => At(g, pile) == BlockIds.Blaze && g.Server.BlazeCountForTest >= 2, "aus dem offenen Stapel schlagen Flammen, der Stamm daneben brennt");
        BurnOut(g);
        g.Wait(() => At(g, pile) == BlockIds.Air && At(g, wood) == BlockIds.Air, "beide verbrannt");
    }

    [Test]
    public static void SealedPitHarmsNothing()
    {
        using var g = Clear();
        BlockPos pile = g.P(3, -2, 0), fire = g.P(3, -1, 0), hut = g.P(3, 1, 0);
        g.Build((pile, BlockIds.FirewoodPile), (fire, BlockIds.Campfire), (hut, BlockIds.Planks));
        g.Put(pile, 0, ItemIds.Firewood, FireRules.PileMax);
        g.Put(fire, ContainerRules.FuelSlot, ItemIds.Firewood, FireRules.FirepitWood);
        g.Server.IgniteForTest(fire);
        g.Build((fire.Offset(0, 1, 0), BlockIds.Stone));
        g.Server.SetProgressForTest(pile, 0.5, timer: 0);
        Seconds(g, 30);
        g.Server.SetProgressForTest(pile, 0.9999, timer: 0);
        g.Wait(() => Charring.IsCoal(At(g, pile)), "Holzkohle");
        Assert.True(g.Server.BlazeCountForTest == 0 && At(g, hut) == BlockIds.Planks, "das Haus über dem dichten Meiler steht noch");
    }

    [Test]
    public static void FlamesHurtAndWake()
    {
        using var g = Clear();
        g.Build((g.Feet, BlockIds.TallGrass));
        g.Wait(() => g.Anna.Stats is not null, "Werte da");
        float before = g.Anna.Stats!.Health;
        g.Server.KindleForTest(g.Feet, 0);
        g.Wait(() => g.Anna.Stats!.Health <= before - FireRules.BlazeDamage + 0.01f, "in den Flammen verliert man Leben");
        Assert.True(Vitals.CauseText(DamageCause.Fire).Contains("Flammen"), "die Todesursache hat einen Text");
        BurnOut(g);

        var log = g.P(-1, 0, -3);
        g.Build((log, BlockIds.Log));
        g.Evening(asleep: true);
        g.Server.KindleForTest(log, 0);
        g.Wait(() => !g.Server.IsSleepingForTest("Anna"), "ein Brand in der Nähe weckt");
    }

    [Test]
    public static void ALitFirepitBurnsWhoWalksThroughIt()
    {
        Assert.True(!Bulk.Has(BlockIds.CampfireLit) && !Bulk.Has(BlockIds.Campfire), "durch die Feuerstelle läuft man hindurch");
        using var g = Clear();
        g.Wait(() => g.Anna.Stats is not null, "Werte da");
        g.Build((g.Feet, BlockIds.Campfire));
        float before = g.Anna.Stats!.Health;
        g.Build((g.Feet, BlockIds.CampfireLit));
        g.Wait(() => g.Anna.Stats!.Health <= before - FireRules.FirepitDamage + 0.01f, "in der brennenden verliert man Leben");
    }

    [Test]
    public static void AnimalsBurnToo()
    {
        using var g = Clear();
        var spot = g.P(6, 0, 0);
        int id = g.Server.SpawnAnimalForTest(EntityKind.Sheep, 0, spot.Center);
        float before = g.Server.AnimalForTest(id)!.Value.Health;
        g.Server.HoldForTest(() =>
        {
            g.Server.BlazeAtForTest(spot);
            for (int i = 0; i < 40; i++)
            {
                g.Server.MoveAnimalForTest(id, spot.Center);
                g.Server.StepForTest();
            }
        });
        Assert.True(g.Server.AnimalForTest(id) is not { } now || now.Health < before, "das Schaf hat sich verbrannt");
    }

    /// <summary>Flammen brennen nach einem Neustart weiter und bleiben nicht als Geister stehen.</summary>
    [Test]
    public static void FireSurvivesRestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            GameServer Open() => new(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            BlockPos log;
            using (var server = Open())
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                log = a.StartPosition.ToBlockPos().Offset(3, 3, 0);
                Assert.Eventually(() => a.World.HasChunk(log.Chunk), () => a.Poll(_ => { }), "Chunk da");
                a.SendChat("/wetter klar");
                server.SetBlocks([(log, BlockIds.Log), (log.Offset(0, 1, 0), BlockIds.Air)]);
                server.KindleForTest(log, 0);
                Assert.Equal(1, server.BlazeCountForTest, "brennt vor dem Speichern");
            }
            using (var server = Open())
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                Assert.Eventually(() => a.World.HasChunk(log.Chunk) && Blazes.Is(a.World.GetBlock(log.Offset(0, 1, 0))), () => a.Poll(_ => { }), "die Flamme steht noch");
                Assert.Equal(1, server.BlazeCountForTest, "und der Server weiß von ihr");
                server.HoldForTest(() => { for (int i = 0; i < 20 * 40 && server.BlazeCountForTest > 0; i++) server.StepForTest(); });
                Assert.True(server.BlockForTest(log) == BlockIds.Air && server.BlockForTest(log.Offset(0, 1, 0)) == BlockIds.Air, "zu Ende gebrannt");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
