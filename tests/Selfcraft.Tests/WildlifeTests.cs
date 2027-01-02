using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wilde Tiere je Klimazone: auf welchem Boden sie erscheinen, welche Arten und wie viele (<see cref="Wildlife"/>).</summary>
public static class WildlifeTests
{
    private const int C = WorldConstants.WorldCenter, Sea = WorldConstants.SeaLevel;
    private const long Seed = 4711;

    private static EntityKind[] KindsOf(ClimateZone zone) => [.. Wildlife.Of(zone).Kinds.Select(k => k.Kind)];

    // ---------------- Regeln ohne Welt ----------------

    [Test]
    public static void EveryNaturalGroundCarriesAnimals()
    {
        foreach (var zone in Enum.GetValues<ClimateZone>())
        {
            foreach (ushort ground in Enumerable.Range(0, Soil.Tiers).Select(Soil.Grass).Concat(
                         [BlockIds.HeathSoil, BlockIds.MossGround, BlockIds.LichenGround, BlockIds.DryTurf, BlockIds.CrackedEarth, BlockIds.Firn]))
                Assert.True(Wildlife.LivesOn(ground, zone), $"{zone}: Tiere auf {BlockRegistry.Get(ground).Name}");
            foreach (ushort ground in new[] { BlockIds.Ice, BlockIds.SnowyIce, BlockIds.Water, BlockIds.Air, BlockIds.Planks, BlockIds.Stone, BlockIds.Sandstone,
                         BlockIds.Leaves, BlockIds.CactusTop, Soil.Dirt(2), Soil.Farmland(2) })
                Assert.True(!Wildlife.LivesOn(ground, zone), $"{zone}: nichts auf {BlockRegistry.Get(ground).Name}");
            bool dry = zone is ClimateZone.Savanna or ClimateZone.Desert or ClimateZone.Heath;
            Assert.True(Wildlife.LivesOn(BlockIds.Sand, zone) == dry && Wildlife.LivesOn(BlockIds.StonySand, zone) == dry, $"{zone}: Sand nur im trockenen Land");
            Assert.True(Wildlife.LivesOn(BlockIds.Gravel, zone) == (zone == ClimateZone.Tundra), $"{zone}: Kies nur in der Tundra");
        }
    }

    [Test]
    public static void TemperateLandKeepsItsAnimals()
    {
        var fauna = Wildlife.Of(ClimateZone.Temperate);
        Assert.True(fauna.Cap == GameServer.AnimalsPerPlayer && fauna.Chance == 1, "gemäßigt: so viele Tiere wie immer");
        for (double mean = -20; mean <= 34; mean += 0.5)
        for (double rain = 0; rain <= 1; rain += 0.1)
        foreach (int y in new[] { Sea, Sea + 20, Sea + 70, Sea + 120 })
        {
            // die Gewichte vor den Klimazonen
            var before = new List<(EntityKind, double)> { (EntityKind.Hare, 30), (EntityKind.Deer, 16) };
            if (mean > 4) before.Add((EntityKind.Chicken, 14));
            if (mean is >= 0 and <= 20 || Breeds.HotWetWood(mean, rain, y)) before.Add((EntityKind.Pig, 12)); // Pinselohrschwein im Regenwald
            if (mean is >= -10 and <= 20) before.Add((EntityKind.Sheep, 10));
            if (Livestock.GoatFits(mean, rain, y)) before.Add((EntityKind.Goat, 10));
            before.Add((EntityKind.Wolf, mean < 8 ? 9 : 4));
            before.Add((EntityKind.Bear, 3));
            if (mean is >= -10 and <= 30) before.Add((EntityKind.Cattle, 5)); // seit der Bronzezeit, die übrigen Gewichte sind geblieben
            // dazugekommen (Paket Wildlife)
            foreach (var (kind, weight) in new[] { (EntityKind.Fox, 4.0), (EntityKind.Raccoon, 3.0), (EntityKind.Wapiti, 4.0) })
                if (Selfcraft.Core.Content.NewAnimals.Fits(kind, mean, rain, y)) before.Add((kind, weight));
            Assert.True(Wildlife.Weights(fauna, mean, rain, y).SequenceEqual(before), $"gemäßigt bei {mean} °C, Regen {rain:0.0}, Höhe {y}: Gewichte wie bisher");
        }
    }

    [Test]
    public static void KindsAndDensityFitTheZone()
    {
        foreach (var zone in new[] { ClimateZone.Desert, ClimateZone.Tundra, ClimateZone.Firn })
            Assert.True(!KindsOf(zone).Contains(EntityKind.Chicken) && !KindsOf(zone).Contains(EntityKind.Pig), $"{zone}: keine Hühner und Schweine");
        Assert.True(KindsOf(ClimateZone.Desert).Order().SequenceEqual([EntityKind.Hare, EntityKind.Goat]), "Wüste: Hase und Ziege");
        Assert.True(KindsOf(ClimateZone.Firn).Order().SequenceEqual([EntityKind.Hare, EntityKind.Wolf, EntityKind.Bear]), "Firn: Hase, Wolf, Bär");
        foreach (var kind in new[] { EntityKind.Hare, EntityKind.Sheep, EntityKind.Deer, EntityKind.Wolf, EntityKind.Bear })
            Assert.True(KindsOf(ClimateZone.Tundra).Contains(kind), $"Tundra: {kind}");
        foreach (var kind in new[] { EntityKind.Deer, EntityKind.Hare, EntityKind.Goat, EntityKind.Sheep })
            Assert.True(KindsOf(ClimateZone.Savanna).Contains(kind) && KindsOf(ClimateZone.Heath).Contains(kind), $"Savanne und Heide: {kind}");

        // Dichte: über Obergrenze und Wahrscheinlichkeit, von der Savanne bis zum Firn immer dünner
        var order = new[] { Wildlife.Of(ClimateZone.Savanna), Wildlife.Of(ClimateZone.Heath), Wildlife.Of(ClimateZone.Tundra), Wildlife.Of(ClimateZone.Savanna, oasis: true),
            Wildlife.Of(ClimateZone.Desert), Wildlife.Of(ClimateZone.Firn) };
        foreach (var (more, less) in order.Zip(order.Skip(1)))
            Assert.True(more.Cap > less.Cap && more.Chance >= less.Chance, $"Dichte nimmt ab ({more.Cap} und {less.Cap})");

        // Temperaturgrenzen aus Vintage Story gelten in jeder Zone
        bool Has(ClimateZone zone, EntityKind kind, double mean, double rain = 0.2, int y = Sea + 10) => Wildlife.Weights(Wildlife.Of(zone), mean, rain, y).Any(w => w.Kind == kind);
        Assert.True(Has(ClimateZone.Savanna, EntityKind.Sheep, 18) && !Has(ClimateZone.Savanna, EntityKind.Sheep, 25), "Wildschafe nur bis 20 °C");
        Assert.True(Has(ClimateZone.Tundra, EntityKind.Sheep, -8) && !Has(ClimateZone.Tundra, EntityKind.Sheep, -12), "Wildschafe nur ab −10 °C");
        Assert.True(Has(ClimateZone.Desert, EntityKind.Goat, 27, 0.05) && !Has(ClimateZone.Desert, EntityKind.Goat, 16, 0.05), "Wüste: Ziegen, wo eine Rasse passt");
        double Wolves(double mean) => Wildlife.Weights(Wildlife.Of(ClimateZone.Heath), mean, 0.2, Sea + 10).First(w => w.Kind == EntityKind.Wolf).Weight;
        Assert.True(Wolves(6) > Wolves(12) * 2, "in der Kälte mehr Wölfe");
        Assert.True(Wildlife.Pick([], 0.5) is null, "wo nichts lebt, erscheint nichts");
        Assert.True(Wildlife.Pick([(EntityKind.Hare, 1), (EntityKind.Goat, 3)], 0.2) == EntityKind.Hare && Wildlife.Pick([(EntityKind.Hare, 1), (EntityKind.Goat, 3)], 0.3) == EntityKind.Goat
            && Wildlife.Pick([(EntityKind.Hare, 1), (EntityKind.Goat, 3)], 1) == EntityKind.Goat, "Wahl nach Gewicht");
    }

    [Test]
    public static void AurochsLiveOnGrasslandInSmallHerds()
    {
        double Share(ClimateZone zone, EntityKind kind, double mean, double rain = 0.4)
        {
            var all = Wildlife.Weights(Wildlife.Of(zone), mean, rain, Sea + 10);
            return all.Where(w => w.Kind == kind).Sum(w => w.Weight) / all.Sum(w => w.Weight);
        }
        foreach (var zone in new[] { ClimateZone.Desert, ClimateZone.Tundra, ClimateZone.Firn }) Assert.True(!KindsOf(zone).Contains(EntityKind.Cattle), $"{zone}: kein Rind");
        Assert.True(!Wildlife.Of(ClimateZone.Savanna, oasis: true).Kinds.Any(k => k.Kind == EntityKind.Cattle), "Flussufer in der Wüste: kein Rind");
        // Selten genug, dass Schaf und Schwein häufiger bleiben, und doch zu finden; in der Heide am seltensten
        double meadow = Share(ClimateZone.Temperate, EntityKind.Cattle, 12), savanna = Share(ClimateZone.Savanna, EntityKind.Cattle, 24), heath = Share(ClimateZone.Heath, EntityKind.Cattle, 10);
        Assert.True(meadow is > 0.03 and < 0.08 && savanna is > 0.05 and < 0.12 && heath is > 0.01 and < 0.04, $"Anteil der Herden: Wiese {meadow:P1}, Savanne {savanna:P1}, Heide {heath:P1}");
        Assert.True(Share(ClimateZone.Temperate, EntityKind.Sheep, 12) >= meadow * 1.8 && Share(ClimateZone.Temperate, EntityKind.Pig, 12) >= meadow * 1.8, "Schaf und Schwein bleiben häufiger");
        Assert.True(Share(ClimateZone.Savanna, EntityKind.Cattle, 32) == 0 && Share(ClimateZone.Temperate, EntityKind.Cattle, -12) == 0, "nicht in Gluthitze und Frost");

        var rng = new Random(8);
        for (int i = 0; i < 200; i++)
        {
            Assert.True(Wildlife.HerdOf(EntityKind.Cattle, ClimateZone.Heath, rng) is [Livestock.Male or Livestock.Female], "Heide: ein einzelnes erwachsenes Tier");
            Assert.True(Wildlife.HerdOf(EntityKind.Cattle, ClimateZone.Temperate, rng).Count is >= 2 and <= 6, "Wiese: kleine Herde");
            Assert.True(Wildlife.HerdOf(EntityKind.Sheep, ClimateZone.Heath, rng).Count >= 2, "Heide: Schafe weiter in Herden");
        }
    }

    // ---------------- In der erzeugten Welt ----------------

    /// <summary>Eine Welt mit dem Startklima; Anna darf sich versetzen, von selbst erscheint nichts.</summary>
    private sealed class Land : IDisposable
    {
        private readonly string _dir = MechanicsTests.TempDir();
        public GameServer Server { get; }
        public GameClient Player { get; }

        public Land(StartingClimate climate)
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = Seed, ViewDistance = 3, Admins = ["Anna"], SpawnCreatures = false,
                Settings = new WorldSettings { StartingClimate = climate, CreatureHostility = CreatureHostility.Off },
            });
            Server.Start();
            Player = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
        }

        public void Pump() => Player.Poll(_ => { });

        /// <summary>Anna dorthin versetzen und warten, bis das Land da ist, auf dem Tiere erscheinen (bis 64 Blöcke weit).</summary>
        public void Go(BlockPos feet)
        {
            string reply = Server.RunCommand($"/tp {feet.X} {feet.Y} {feet.Z} Anna");
            Assert.True(reply.Contains("ist jetzt bei"), $"versetzt nach {feet}: {reply}");
            Assert.Eventually(() => new[] { -64, -45, 0, 45, 64 }.All(dx => new[] { -64, -45, 0, 45, 64 }.All(dz => dx * dx + dz * dz > 64 * 64 || new[] { -40, 0, 40 }.All(dy =>
                Player.World.IsLoaded(feet.X + dx, feet.Y + dy, feet.Z + dz)))), Pump, "Land ringsum", 60000);
        }

        /// <summary>Runde für Runde neu besiedelt: alle Tiere nach <paramref name="seconds"/> Sekunden, von leerem Land aus.</summary>
        public List<(EntityKind Kind, Vec3d At, ushort Ground, byte Breed)[]> Rounds(int rounds, int seconds)
        {
            var all = new List<(EntityKind, Vec3d, ushort, byte)[]>();
            for (int i = 0; i < rounds; i++)
            {
                Server.RemoveCreaturesNearForTest(default, double.MaxValue);
                all.Add(Server.SpawnAnimalsForTest(seconds));
            }
            return all;
        }

        public void Dispose()
        {
            Player.Dispose();
            Server.Dispose();
            try { Directory.Delete(_dir, recursive: true); } catch { /* egal */ }
        }
    }

    /// <summary>Nächste Stelle zur Weltmitte, deren Umkreis <paramref name="fits"/> erfüllt (Füße über dem Boden).</summary>
    private static BlockPos Find(TerrainGenerator gen, string what, Func<int, int, bool> fits)
    {
        for (int r = 0; r < 90; r++)
        for (int k = 0; k < System.Math.Max(1, r * 6); k++)
        {
            double a = k * System.Math.PI * 2 / System.Math.Max(1, r * 6);
            int x = C + (int)(System.Math.Cos(a) * r * 80), z = C + (int)(System.Math.Sin(a) * r * 80);
            if (fits(x, z)) return new BlockPos(x, gen.SurfaceHeight(x, z) + 1, z);
        }
        throw new Exception($"keine Gegend gefunden: {what}");
    }

    /// <summary>Liegt der ganze Umkreis, in dem Tiere erscheinen, in der Zone und über dem Meer?</summary>
    private static bool Within(TerrainGenerator gen, ClimateZone zone, int x, int z)
    {
        for (int j = -3; j <= 3; j++)
        for (int i = -3; i <= 3; i++)
            if (gen.ZoneAt(x + i * 22, z + j * 22) != zone || gen.SurfaceHeight(x + i * 22, z + j * 22) <= Sea + 2) return false;
        return true;
    }

    private static string Text(IEnumerable<(EntityKind Kind, Vec3d At, ushort Ground, byte Breed)> animals) =>
        string.Join(", ", animals.GroupBy(a => (a.Kind, a.Ground)).Select(g => $"{g.Count()} {g.Key.Kind} auf {BlockRegistry.Get(g.Key.Ground).Name}"));

    /// <summary>Lebt die Art in einer Zone gleich nebenan? An ausgefransten Grenzen wechselt die Zone von Block zu Block, und Herden stehen darüber hinweg.</summary>
    private static bool BelongsTo(TerrainGenerator gen, EntityKind kind, Vec3d at)
    {
        for (int dz = -2; dz <= 2; dz++)
        for (int dx = -2; dx <= 2; dx++)
            if (KindsOf(gen.ZoneAt((int)System.Math.Floor(at.X) + dx, (int)System.Math.Floor(at.Z) + dz)).Contains(kind)) return true;
        return false;
    }

    private static void CheckZones(StartingClimate climate, params (ClimateZone Zone, ushort[] Grounds, double Least, double Most)[] zones)
    {
        using var land = new Land(climate);
        var gen = land.Server.Generator;
        foreach (var (zone, grounds, least, most) in zones)
        {
            land.Go(Find(gen, $"{zone}", (x, z) => Within(gen, zone, x, z)));
            var rounds = land.Rounds(40, 240);
            var all = rounds.SelectMany(r => r).ToList();
            double average = all.Count / (double)rounds.Count;
            Assert.True(average >= least && average <= most, $"{zone}: im Mittel {average:0.0} Tiere nach vier Minuten, erwartet {least} bis {most} ({Text(all)})");
            Assert.True(all.All(a => Wildlife.LivesOn(a.Ground, zone)), $"{zone}: nur auf gewachsenem Boden ({Text(all)})");
            Assert.True(all.All(a => BelongsTo(gen, a.Kind, a.At)), $"{zone}: nur Arten dieser Landschaft ({Text(all)})");
            foreach (ushort ground in grounds)
                Assert.True(all.Any(a => a.Ground == ground || ground == BlockIds.Sand && MoreSands.IsSand(a.Ground)), $"{zone}: auch auf {BlockRegistry.Get(ground).Name} ({Text(all)})");
        }
    }

    [Test]
    public static void MeadowAndHeathAreWellStocked() => CheckZones(StartingClimate.Temperate,
        (ClimateZone.Temperate, [], 13, 21),
        (ClimateZone.Heath, [BlockIds.HeathSoil, BlockIds.DryTurf], 10, 17));

    [Test]
    public static void SavannaIsFullAndDesertNearlyEmpty() => CheckZones(StartingClimate.Hot,
        (ClimateZone.Savanna, [BlockIds.DryTurf, BlockIds.CrackedEarth], 13, 21),
        (ClimateZone.Desert, [BlockIds.Sand, BlockIds.StonySand], 0.7, 5));

    [Test]
    public static void TundraIsThinAndFirnNearlyEmpty() => CheckZones(StartingClimate.Icy,
        (ClimateZone.Tundra, [BlockIds.MossGround, BlockIds.LichenGround], 5, 12),
        (ClimateZone.Firn, [BlockIds.Firn], 0.3, 4));

    /// <summary>In der erzeugten Heide stehen Auerochsen allein, und Schafe bleiben viel häufiger.</summary>
    [Test]
    public static void AurochsStandAloneInTheHeath()
    {
        using var land = new Land(StartingClimate.Temperate);
        var gen = land.Server.Generator;
        land.Go(Find(gen, "Heide", (x, z) => Within(gen, ClimateZone.Heath, x, z)));
        var rounds = land.Rounds(80, 60);
        var all = rounds.SelectMany(r => r).ToList();
        // Bisons ziehen auch hier als Herde; allein steht nur der Auerochse
        bool Aurochs((EntityKind Kind, Vec3d At, ushort Ground, byte Breed) a) => a.Kind == EntityKind.Cattle && a.Breed == Breeds.Aurochs;
        int cattle = all.Count(Aurochs), sheep = all.Count(a => a.Kind == EntityKind.Sheep);
        Assert.True(cattle > 0 && sheep > cattle * 3, $"Auerochsen, aber viel mehr Schafe ({Text(all)})");
        int groups = rounds.Count(r => r.Count(Aurochs) > 1), lone = rounds.Count(r => r.Count(Aurochs) == 1);
        Assert.True(lone > groups, $"{lone} Runden mit einem einzelnen Tier, {groups} mit mehreren");
    }

    [Test]
    public static void DesertRiversGatherItsAnimals()
    {
        using var land = new Land(StartingClimate.Hot);
        var gen = land.Server.Generator;
        var bank = Find(gen, "grünes Flussufer in der Wüste", (x, z) => Soil.IsGrass(gen.TopAt(x, z)) && Enumerable.Range(0, 8).Count(k => Wildlife.IsOasis(gen, x + (int)(System.Math.Cos(k * System.Math.PI / 4) * 32), z + (int)(System.Math.Sin(k * System.Math.PI / 4) * 32))) >= 4 && Wildlife.IsOasis(gen, x, z)); // so breit, dass dort auch Herden Platz haben
        var open = Find(gen, "offene Wüste", (x, z) => Within(gen, ClimateZone.Desert, x, z));
        Assert.True(!Wildlife.IsOasis(gen, open.X, open.Z), "offene Wüste ist kein Ufer");
        List<(EntityKind Kind, Vec3d At, ushort Ground, byte Breed)[]> Met(BlockPos at)
        {
            land.Go(at);
            return land.Rounds(40, 120);
        }
        var atBank = Met(bank);
        double many = atBank.Average(r => r.Length), few = Met(open).Average(r => r.Length);
        Assert.True(many > few * 1.2, $"am Ufer mehr Tiere als in der offenen Wüste ({many:0.0} und {few:0.0})");

        // auf dem Streifen selbst (nicht an seinem Rand) stehen nur die Tiere der Wüste, keine Savannenherden
        bool Inside(Vec3d at, int edge) => new[] { -edge, 0, edge }.All(dx => new[] { -edge, 0, edge }.All(dz => Wildlife.IsOasis(gen, (int)System.Math.Floor(at.X) + dx, (int)System.Math.Floor(at.Z) + dz)));
        var inside = atBank.SelectMany(r => r).Where(a => Inside(a.At, 2)).ToList();
        Assert.True(inside.Count > 10 && inside.All(a => a.Kind is EntityKind.Hare or EntityKind.Goat || !Inside(a.At, 6)), $"am Ufer Hasen und Ziegen, am Rand auch eine Herde von nebenan ({Text(inside)})");
    }

    [Test]
    public static void NothingOnPlanksStoneOrIce()
    {
        using var land = new Land(StartingClimate.Temperate);
        var feet = land.Player.StartPosition.ToBlockPos();
        land.Go(feet);
        // über dem ganzen Umkreis ein Dach: Bretter, Stein und Eis in Streifen
        var roof = new List<(BlockPos, ushort)>();
        int y = Enumerable.Range(-5, 11).SelectMany(i => Enumerable.Range(-5, 11).Select(j => land.Server.Generator.SurfaceHeight(feet.X + i * 13, feet.Z + j * 13))).Max() + 12;
        ushort[] stripes = [BlockIds.Planks, BlockIds.Stone, BlockIds.Ice, BlockIds.SnowyIce];
        for (int dz = -68; dz <= 68; dz++)
        for (int dx = -68; dx <= 68; dx++)
            roof.Add((new BlockPos(feet.X + dx, y, feet.Z + dz), stripes[((dx + 68) / 5) & 3]));
        land.Server.SetBlocks([.. roof]);
        land.Go(new BlockPos(feet.X, y + 1, feet.Z));
        var none = land.Rounds(1, 600)[0];
        Assert.True(none.Length == 0, $"auf Brettern, Stein und Eis erscheint nichts ({Text(none)})");

        // Ein Beet aus Gras im Dach: dort erscheinen Tiere, und keines aus der Herde steht daneben
        var bed = (from dz in Enumerable.Range(-4, 9) from dx in Enumerable.Range(36, 9) select (new BlockPos(feet.X + dx, y, feet.Z + dz), Soil.Grass(2))).ToArray();
        land.Server.SetBlocks(bed);
        var some = land.Rounds(6, 600).SelectMany(r => r).ToList();
        Assert.True(some.Count > 20 && some.All(a => Soil.IsGrass(a.Ground)), $"nur auf dem Gras ({Text(some)})");
    }

    /// <summary>
    /// Jeder Klimaboden für sich allein (ohne Grasflecken daneben) trägt Tiere, auch unter Schnee und niedrigen Pflanzen; Schnee auf Eis macht
    /// daraus keinen Boden.
    /// </summary>
    [Test]
    public static void EachClimateGroundAloneCarriesAnimals()
    {
        using var land = new Land(StartingClimate.Temperate);
        var feet = land.Player.StartPosition.ToBlockPos();
        land.Go(feet);
        int y = Enumerable.Range(-5, 11).SelectMany(i => Enumerable.Range(-5, 11).Select(j => land.Server.Generator.SurfaceHeight(feet.X + i * 13, feet.Z + j * 13))).Max() + 12;
        void Cover(ushort ground, ushort cover)
        {
            var all = new List<(BlockPos, ushort)>();
            for (int dz = -68; dz <= 68; dz++)
            for (int dx = -68; dx <= 68; dx++)
            {
                all.Add((new BlockPos(feet.X + dx, y, feet.Z + dz), ground));
                all.Add((new BlockPos(feet.X + dx, y + 1, feet.Z + dz), cover));
            }
            land.Server.SetBlocks([.. all]);
        }
        Cover(BlockIds.Ice, BlockIds.SnowLayer);
        land.Go(new BlockPos(feet.X, y + 1, feet.Z));
        Assert.True(land.Rounds(1, 300)[0] is { Length: 0 }, "auf verschneitem Eis nichts");
        foreach (var (ground, cover) in new[]
                 {
                     (BlockIds.HeathSoil, BlockIds.Heather), (BlockIds.MossGround, BlockIds.SnowLayer), (BlockIds.LichenGround, BlockIds.Lichen),
                     (BlockIds.DryTurf, BlockIds.SavannaGrass), (BlockIds.CrackedEarth, BlockIds.DryGrassTuft), (BlockIds.Firn, BlockIds.Air),
                 })
        {
            Cover(ground, cover);
            var some = land.Rounds(1, 300)[0];
            Assert.True(some.Length > 5 && some.All(a => a.Ground == ground), $"{BlockRegistry.Get(ground).Name}, darauf {BlockRegistry.Get(cover).Name} ({Text(some)})");
        }
    }
}
