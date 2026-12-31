using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Content.Herdbook;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Herdbook: Hühner, Waschbären, Hyänen, Gazellen, Wapitis und Hausschafe nach Rassen; ihre Felle, Eier und Trophäen; die Stimmen der Bären.</summary>
public static class HerdbookTests
{
    private static readonly (EntityKind Kind, int Count)[] Bred =
        [(EntityKind.Chicken, 5), (EntityKind.Raccoon, 3), (EntityKind.Hyena, 3), (EntityKind.Gazelle, 3), (EntityKind.Wapiti, 3), (EntityKind.Sheep, 6)];

    private static byte[] At(EntityKind kind, double mean, double rain, int up, ClimateZone zone, bool coast = false) =>
        [.. Enumerable.Range(0, 101).Select(i => Breeds.PickAt(kind, new Place(mean, rain, WorldConstants.SeaLevel + up, zone) { Coast = coast }, false, i / 100.0)).OfType<byte>().Distinct().Order()];

    private static List<ItemStack> Loot(EntityKind kind, byte variant, byte breed) => Remains.Loot(Breeds.Def(kind, breed), variant, 0.8, new Random(4), breed: breed);

    // ---------------- Rassen ----------------

    [Test]
    public static void EveryBreedLivesInItsClimate()
    {
        foreach (var (kind, count) in Bred) Assert.Equal(count, Breeds.Count(kind), $"{kind}: so viele Rassen");
        void Only(EntityKind kind, byte breed, byte[] there, byte[] elsewhere) =>
            Assert.True(there.Contains(breed) && !elsewhere.Contains(breed), $"{Breeds.Of(kind, breed)!.Name}: dort [{string.Join(", ", there)}], anderswo [{string.Join(", ", elsewhere)}]");

        Only(EntityKind.Chicken, Breeds.Leghorn, At(EntityKind.Chicken, 18, 0.4, 8, ClimateZone.Temperate), At(EntityKind.Chicken, 4, 0.4, 8, ClimateZone.Temperate));
        Only(EntityKind.Chicken, Breeds.Brahma, At(EntityKind.Chicken, 4, 0.4, 8, ClimateZone.Temperate), At(EntityKind.Chicken, 18, 0.4, 8, ClimateZone.Temperate));
        Only(EntityKind.Chicken, Breeds.Silkie, At(EntityKind.Chicken, 20, 0.7, 8, ClimateZone.Temperate), At(EntityKind.Chicken, 20, 0.4, 8, ClimateZone.Temperate));
        Only(EntityKind.Chicken, Breeds.Araucana, At(EntityKind.Chicken, 10, 0.5, 30, ClimateZone.Temperate), At(EntityKind.Chicken, 10, 0.5, 8, ClimateZone.Temperate));
        Only(EntityKind.Raccoon, Breeds.CrabEater, At(EntityKind.Raccoon, 24, 0.8, 5, ClimateZone.Temperate), At(EntityKind.Raccoon, 8, 0.6, 5, ClimateZone.Temperate));
        Only(EntityKind.Raccoon, Breeds.Cozumel, At(EntityKind.Raccoon, 24, 0.8, 5, ClimateZone.Temperate, coast: true), At(EntityKind.Raccoon, 24, 0.8, 5, ClimateZone.Temperate));
        Only(EntityKind.Hyena, Breeds.Striped, At(EntityKind.Hyena, 26, 0.3, 5, ClimateZone.Savanna), At(EntityKind.Hyena, 26, 0.5, 5, ClimateZone.Savanna));
        Only(EntityKind.Hyena, Breeds.BrownHyena, At(EntityKind.Hyena, 26, 0.5, 5, ClimateZone.Savanna, coast: true), At(EntityKind.Hyena, 26, 0.5, 5, ClimateZone.Savanna));
        Only(EntityKind.Gazelle, Breeds.Dorcas, At(EntityKind.Gazelle, 26, 0.25, 5, ClimateZone.Savanna), At(EntityKind.Gazelle, 26, 0.5, 5, ClimateZone.Savanna));
        Only(EntityKind.Gazelle, Breeds.Dama, At(EntityKind.Gazelle, 26, 0.38, 5, ClimateZone.Savanna), At(EntityKind.Gazelle, 26, 0.5, 5, ClimateZone.Savanna));
        Only(EntityKind.Wapiti, Breeds.Roosevelt, At(EntityKind.Wapiti, 6, 0.7, 5, ClimateZone.Temperate), At(EntityKind.Wapiti, 6, 0.5, 5, ClimateZone.Temperate));
        Only(EntityKind.Wapiti, Breeds.Tule, At(EntityKind.Wapiti, 6, 0.35, 5, ClimateZone.Temperate), At(EntityKind.Wapiti, 6, 0.5, 5, ClimateZone.Temperate));
        Only(EntityKind.Sheep, Breeds.Merino, At(EntityKind.Sheep, 14, 0.35, 10, ClimateZone.Temperate), At(EntityKind.Sheep, 4, 0.35, 10, ClimateZone.Temperate));
        Only(EntityKind.Sheep, Breeds.HeathSheep, At(EntityKind.Sheep, 9, 0.5, 10, ClimateZone.Heath), At(EntityKind.Sheep, 9, 0.5, 10, ClimateZone.Temperate));
        Only(EntityKind.Sheep, Breeds.Karakul, At(EntityKind.Sheep, 22, 0.2, 10, ClimateZone.Savanna), At(EntityKind.Sheep, 9, 0.5, 10, ClimateZone.Temperate));
        Only(EntityKind.Sheep, Breeds.FoxSheep, At(EntityKind.Sheep, 8, 0.65, 20, ClimateZone.Temperate), At(EntityKind.Sheep, 20, 0.65, 20, ClimateZone.Temperate));
    }

    /// <summary>Wo eine dieser Arten vorkommt, gibt es auch eine Rasse für den Ort.</summary>
    [Test]
    public static void NoPlaceIsWithoutABreed()
    {
        foreach (var zone in Enum.GetValues<ClimateZone>())
        for (double mean = -24; mean <= 34; mean += 2)
        for (double rain = 0; rain <= 1; rain += 0.1)
        foreach (int up in new[] { 0, 30, 60, 100 })
        foreach (var (kind, _) in Wildlife.Weights(Wildlife.Of(zone), mean, rain, WorldConstants.SeaLevel + up).Where(w => Bred.Any(b => b.Kind == w.Kind)))
            Assert.True(Breeds.PickAt(kind, new Place(mean, rain, WorldConstants.SeaLevel + up, zone), true, 0.5) is not null, $"{zone}, {mean} °C, Regen {rain:0.0}, {up}: {kind}");
    }

    [Test]
    public static void EveryBreedIsNamedBuiltAndBehavesDifferently()
    {
        foreach (var (kind, count) in Bred)
        {
            byte[] variants = kind == EntityKind.Chicken ? [Chickens.Hen, Chickens.Rooster, Chickens.Chick] : [Livestock.Female, Livestock.Male, Livestock.Baby];
            var names = new HashSet<string>();
            for (byte b = 0; b < count; b++)
            {
                foreach (byte v in variants) Assert.True(names.Add(Breeds.Name(kind, b, v)), $"{Breeds.Name(kind, b, v)}: kein Name doppelt");
                if (b == 0 || kind == EntityKind.Sheep && b == Breeds.Bighorn) continue; // das Dickhornschaf gibt es schon länger
                var (first, own) = (Breeds.Def(kind, 0), Breeds.Def(kind, b));
                Assert.True(own.Health != first.Health || own.RunSpeed != first.RunSpeed, $"{own.Name}: anderer Körper als {first.Name}");
                foreach (byte v in variants)
                    Assert.True(!AnimalFigures(kind, v, b).Pixels.SequenceEqual(AnimalFigures(kind, v, 0).Pixels), $"{Breeds.Name(kind, b, v)}: eigenes Fell");
                Assert.True(Temper.Of(kind, b) is { } mind && !mind.Equals(Temper.Of(kind, 0)), $"{own.Name}: eigenes Wesen");
            }
        }
        static Selfcraft.Core.Figures.Figure AnimalFigures(EntityKind kind, byte v, byte b) => Selfcraft.Core.Figures.AnimalFigures.Of(kind, v, b)!;
    }

    // ---------------- Hühner ----------------

    [Test]
    public static void HensDifferInEggsBroodingColdAndGrowth()
    {
        var all = Enumerable.Range(0, 5).Select(b => HenHabits.Of((byte)b)).ToArray();
        var (fowl, leghorn, brahma, silkie, araucana) = (all[0], all[1], all[2], all[3], all[4]);
        Assert.True(fowl is { LayRest: 1, Broody: 1, Hatching: 1, Growth: 1, LaysAbove: null, Frost: 0 }, "das Landhuhn bleibt, wie Hühner bisher waren");
        Assert.True(leghorn.LayRest == all.Min(h => h.LayRest) && silkie.LayRest == all.Max(h => h.LayRest), "Leghorn legt am meisten, das Seidenhuhn am wenigsten");
        Assert.True(silkie.Hatching == all.Max(h => h.Hatching) && brahma.Growth == all.Max(h => h.Growth), "das Seidenhuhn brütet am schnellsten, das Brahma wächst am längsten");
        Assert.True(brahma.Frost == all.Max(h => h.Frost) && leghorn.Frost == all.Min(h => h.Frost), "das Brahma steht im Schnee, das Leghorn friert");
        Assert.Equal(5, all.Select(h => h.Shell).Distinct().Count(), "fünf Eierfarben");
        Assert.Equal(5, all.Select(h => h.Egg).Distinct().Count(), "mit fünf Wörtern");

        int Days(HenHabits h) => Enumerable.Range(0, 400).Count(d => h.WantsToSit(17, d));
        Assert.Equal(0, Days(leghorn), "ein Leghorn brütet nie");
        Assert.Equal(400, Days(silkie), "ein Seidenhuhn immer");
        Assert.True(Days(brahma) is > 100 and < 180 && Days(araucana) is > 200 and < 280, $"Brahma {Days(brahma)}, Araucana {Days(araucana)} von 400 Tagen");
        Assert.True(!leghorn.WarmEnough(5) && leghorn.WarmEnough(6) && brahma.WarmEnough(-30) && !araucana.WarmEnough(-5), "ab wann sie legen");

        int Meat(byte breed) => Loot(EntityKind.Chicken, Chickens.Hen, breed).Where(s => s.Id is not ItemIds.Feather).Sum(s => s.Count);
        Assert.True(Meat(Breeds.Brahma) > Meat(Breeds.Fowl), $"ein Brahma gibt mehr Fleisch ({Meat(Breeds.Brahma)} zu {Meat(Breeds.Fowl)})");
    }

    /// <summary>Jede Henne legt Eier ihrer Farbe; befruchtet sind sie nur mit einem Hahn derselben Rasse, und aus jedem Ei schlüpft seine Rasse.</summary>
    [Test]
    public static void EggsCarryTheBreedAndHatchIt()
    {
        using var rig = Yard();
        var nest = rig.At(3, 0, 2);
        rig.Server.AirTemperatureForTest = 15;
        var trough = rig.At(3, 0, -1);
        rig.Build((nest, BlockIds.Henbox), (trough, BlockIds.Trough));
        rig.Server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Wheat, 8));
        Vec3d Spot(double x, double z) => new(rig.O.X + x, rig.O.Y, rig.O.Z + z);
        int hen = rig.Server.SpawnChickenForTest(Spot(2.5, 2.5), Chickens.Hen, breed: Breeds.Araucana);
        rig.Server.SetChickenForTest(hen, portions: 0);
        Assert.Eventually(() => rig.Server.ChickenInfo(hen) is { Tame: true }, rig.Pump, "am Trog wird sie zutraulich", timeoutMs: 40000);
        int rooster = rig.Server.SpawnChickenForTest(Spot(1.5, 1.5), Chickens.Rooster, breed: Breeds.Brahma);
        ItemStack[] Eggs() => [.. rig.Server.ContainerSlotsForTest(nest).Where(s => !s.IsEmpty)];
        void Lay(int want, string what)
        {
            rig.Server.SetChickenForTest(hen, portions: 4, layInHours: 0);
            Assert.Eventually(() => Eggs().Length == want, rig.Pump, what, timeoutMs: 40000);
        }
        Lay(1, "ein Ei");
        Assert.True(Eggs()[0] is { Id: ItemIds.Egg, Hue: Breeds.Araucana }, "neben einem Hahn anderer Rasse unbefruchtet, aber türkis");
        int own = rig.Server.SpawnChickenForTest(Spot(1.5, 2.5), Chickens.Rooster, breed: Breeds.Araucana);
        Lay(2, "zweites Ei");
        Assert.True(Eggs().Any(s => s is { Id: ItemIds.FertileEgg, Hue: Breeds.Araucana }), "mit einem Araucanahahn befruchtet");

        // Zu kalt: Sie legt nicht, und die Auskunft sagt es
        rig.Server.AirTemperatureForTest = -12;
        rig.Server.SetChickenForTest(hen, portions: 4, layInHours: 0);
        for (var until = DateTime.Now.AddSeconds(3); DateTime.Now < until; Thread.Sleep(30)) rig.Pump();
        Assert.Equal(2, Eggs().Length, "bei −12 °C legt eine Araucana nicht");

        // Ein fremdes Ei im Nest behält seine Rasse, gleich wer darauf sitzt
        rig.Server.AirTemperatureForTest = 15;
        foreach (int id in new[] { rooster, own }) rig.Server.MoveAnimalForTest(id, Spot(1.5, 0.5));
        for (int i = 0; i < 3; i++) rig.Server.PutInContainerForTest(nest, i, new ItemStack(ItemIds.FertileEgg, 1) { Hue = i == 0 ? Breeds.Silkie : i == 1 ? Breeds.Leghorn : (byte)0 });
        rig.Server.SetNestProgressForTest(nest, 4.99999);
        int silkie = rig.Server.SpawnChickenForTest(Spot(2.5, 1.5), Chickens.Hen, breed: Breeds.Silkie);
        rig.Server.SetChickenForTest(silkie, portions: 2, layInHours: 1000);
        byte[] Chicks() => [.. rig.Client.Entities.Values.Where(e => e.Kind == EntityKind.Chicken && e.ItemId == Chickens.Chick).Select(e => e.Breed).Order()];
        Assert.Eventually(() => Chicks().Length == 3, rig.Pump, "drei Küken", timeoutMs: 40000);
        Assert.True(Chicks() is [Breeds.Fowl, Breeds.Leghorn, Breeds.Silkie], "jedes von seiner Rasse: " + string.Join(", ", Chicks()));
    }

    /// <summary>Ein eingezäunter Hof aus Stein um Anna, damit kein Huhn wegläuft.</summary>
    private static Rig Yard()
    {
        var rig = new Rig();
        var parts = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 5; x++)
        for (int z = -2; z <= 5; z++)
        {
            parts.Add((rig.At(x, -1, z), BlockIds.Stone));
            for (int up = 0; up <= 3; up++) parts.Add((rig.At(x, up, z), (x is -2 or 5 || z is -2 or 5) && up <= 1 ? BlockIds.Stone : BlockIds.Air));
        }
        rig.Build([.. parts]);
        rig.Stand();
        return rig;
    }

    // ---------------- Felle und Eier ----------------

    [Test]
    public static void HidesAndEggsKeepTheirBreed()
    {
        for (int i = 0; i < BreedMarks.Coats.Length; i++)
        {
            var (kind, breed) = BreedMarks.Coats[i];
            string name = Breeds.Of(kind, breed)!.Name;
            var loot = Loot(kind, Livestock.Female, breed);
            var hide = loot.First(s => s.Id == ItemIds.Hide);
            Assert.True(BreedMarks.Of(hide) == (kind, breed), $"{name}: das Rohfell ist gekennzeichnet");
            Assert.True(ItemRegistry.Describe(hide).Contains($"({name})"), ItemRegistry.Describe(hide));
            var salted = BreedMarks.Crafted(new ItemStack(ChemistryItems.SaltedHide, 1), [new ItemStack(ItemIds.Salt, 1), hide]);
            Assert.True(BreedMarks.Of(salted) == (kind, breed), $"{name}: gesalzen dasselbe Fell");
            Assert.True(BreedMarks.Of(BreedMarks.Like(salted, new ItemStack(ItemIds.Leather, 1))) is null, "Leder ist Leder");
        }
        foreach (var kind in Bred.Select(b => b.Kind).Where(k => k != EntityKind.Chicken))
            Assert.Equal((byte)0, Loot(kind, Livestock.Male, 0).First(s => s.Id == ItemIds.Hide).Hue, $"{kind}: die erste Rasse gibt das gewohnte Fell");
        Assert.True(!new ItemStack(ItemIds.Hide, 1).SameKind(new ItemStack(ItemIds.Hide, 1) { Hue = 1 }), "verschiedene Felle stapeln nicht");
        Assert.True(BreedMarks.Of(new ItemStack(ItemIds.Hide, 1) { Hue = 200 }) is null && BreedMarks.Of(new ItemStack(ItemIds.Egg, 1) { Hue = 77 }) is null, "unbekannte Kennzeichen stören nicht");
        Assert.True(ItemRegistry.Describe(new ItemStack(ItemIds.Egg, 1) { Hue = Breeds.Silkie }).Contains("Seidenhuhn"), "das Ei nennt seine Henne");
        Assert.Equal(ItemRegistry.Get(ItemIds.Egg).Name, ItemRegistry.Describe(new ItemStack(ItemIds.Egg, 1)), "ein gewöhnliches Ei nicht");
    }

    [Test]
    public static void EveryMarkHasItsOwnLook()
    {
        // Bild für Bild: Die mittlere Abweichung zweier Kacheln muss man sehen können
        (double R, double G, double B)[] Tile(int k) => [.. Enumerable.Range(0, 32 * 32).Select(i => HerdbookTiles.Texel(k, i % 32, i / 32)).Select(c => ((double)c.R, (double)c.G, (double)c.B))];
        var tiles = Enumerable.Range(0, HerdbookTiles.Tones).Select(Tile).ToArray();
        for (int i = 0; i < tiles.Length; i++)
        for (int k = i + 1; k < tiles.Length; k++)
        {
            double off = tiles[i].Zip(tiles[k], (a, b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B)).Average();
            Assert.True(off > 12, $"Kachel {i} und {k} sehen fast gleich aus ({off:0.0})");
        }
        foreach (var s in BreedMarks.Coats.Select(c => BreedMarks.From(new ItemStack(ItemIds.Hide, 1), c.Kind, c.Breed)).Concat(Enumerable.Range(1, 4).Select(b => new ItemStack(ItemIds.Egg, 1) { Hue = (byte)b })))
            Assert.True(Models.Item(s, null) is { VertexCount: > 20 } own && !ReferenceEquals(own, Models.Item(new ItemStack(s.Id, 1), null)), ItemRegistry.Describe(s));
        foreach (ushort id in new[] { ItemIds.Hide, ItemIds.Egg })
            Assert.True(ReferenceEquals(Models.Item(new ItemStack(id, 1), null), Models.Item(id)), "ohne Rasse wie bisher");
    }

    // ---------------- Trophäen ----------------

    [Test]
    public static void ATrophyKnowsItsAnimal()
    {
        foreach (var (kind, count) in Bred)
        for (byte b = 0; b < count; b++)
        foreach (bool male in new[] { false, true })
        {
            var s = Trophies.Stack(Trophies.Stuffed, kind, b, male);
            byte variant = kind == EntityKind.Chicken ? male ? Chickens.Rooster : Chickens.Hen : male ? Livestock.Male : Livestock.Female;
            Assert.True(Trophies.Of(s) == (kind, b, variant), $"{Breeds.Name(kind, b, variant)}: {Trophies.Of(s)}");
            Assert.True(ItemRegistry.Describe(s).Contains(Breeds.Name(kind, b, variant)), ItemRegistry.Describe(s));
            Assert.True(TrophyIds.Mountable(s.Id), "hängt an der Wand");
        }
        Assert.True(Trophies.Of(new ItemStack(Trophies.Stuffed, 1)) is null && Trophies.Of(new ItemStack(Trophies.Stuffed, 1, 0, 1 << 20)) is null && Trophies.Of(new ItemStack(ItemIds.Hide, 1, 0, 5)) is null, "ohne Angabe keine");
        Assert.True(Models.Item(new ItemStack(Trophies.Stuffed, 1), null).VertexCount > 20, "auch die ohne Angabe hat einen Körper");
    }

    /// <summary>Jeder Kopf steht und hängt ohne Flimmern (Splitter bis anderthalb Pixel² wie bei den Fischen), bleibt bei der Halterung und ist schnell gebaut.</summary>
    [Test]
    public static void TrophiesAreCleanlyCarved()
    {
        var found = new List<string>();
        int most = 0;
        void Check(MeshData m, string what)
        {
            most = Math.Max(most, m.VertexCount);
            var hits = FlickerTests.Pairs(m, [.. Enumerable.Range(0, m.VertexCount / 4).Select(q => "#" + q)]).Where(h => Area(h) > 1.5f).ToList();
            if (hits.Count > 0) found.Add($"{what}: {hits.Count} Paare, z. B. {hits[0]}");
        }
        foreach (var (kind, count) in Bred)
        for (byte b = 0; b < count; b++)
        foreach (bool male in new[] { false, true })
        {
            var s = Trophies.Stack(Trophies.Stuffed, kind, b, male);
            string name = ItemRegistry.Describe(s);
            Check(Models.Item(s, null), name);
            var hung = Models.Shown(TrophyIds.MountOf(0), [s]);
            var m = new MeshData();
            Models.Emit(m, hung, -0.5f, -0.5f, -0.5f, 1, 0);
            Check(m, name + " an der Wand");
            Assert.True(hung.All(h => h.Z0 > -1 && h.Z1 < 19 && h.X0 > -3 && h.X1 < 19 && h.Y0 > -3 && h.Y1 < 19), name + ": ragt nicht in die Wand und nicht weit in den Raum");
        }
        Assert.True(found.Count == 0, $"{found.Count} flimmern: {string.Join("; ", found.Take(8))}");
        Assert.True(most < 9000, $"höchstens {most} Ecken");
        static float Area(string hit) => float.Parse(System.Text.RegularExpressions.Regex.Match(hit, "Fläche ([0-9]+([,.][0-9]+)?)").Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Geschoren sitzt das Geschirr eines Hausschafs enger als über dem vollen Vlies; bei allen anderen gibt es nur eins.</summary>
    [Test]
    public static void TheHarnessFitsTheShornSheepToo()
    {
        foreach (byte breed in new[] { Breeds.Merino, Breeds.HeathSheep, Breeds.Karakul, Breeds.FoxSheep })
        foreach (byte v in new[] { Livestock.Female, Livestock.Male })
        {
            var (wide, tight) = (AnimalFigures.CollarFor(EntityKind.Sheep, v, breed)!, AnimalFigures.CollarFor(EntityKind.Sheep, v, breed, shorn: true)!);
            Assert.True(tight.Ring.X < wide.Ring.X - 0.03f && tight.Figure.Joints.SequenceEqual(wide.Figure.Joints), $"{Breeds.Name(EntityKind.Sheep, breed, v)}: Ring {tight.Ring.X:0.00} statt {wide.Ring.X:0.00}");
            var (over, bare) = (Models.DraftHarness(AnimalFigures.UnderHarness(EntityKind.Sheep, v, breed, false)!, false), Models.DraftHarness(AnimalFigures.UnderHarness(EntityKind.Sheep, v, breed, true)!, false));
            Assert.True(bare.Ring.X < over.Ring.X - 0.03f, $"{Breeds.Name(EntityKind.Sheep, breed, v)}: Zuggeschirr {bare.Ring.X:0.00} statt {over.Ring.X:0.00}");
        }
        Assert.True(ReferenceEquals(AnimalFigures.CollarFor(EntityKind.Goat, Livestock.Male), AnimalFigures.CollarFor(EntityKind.Goat, Livestock.Male, 0, shorn: true)), "die Ziege hat nur eins");
        Assert.True(ReferenceEquals(AnimalFigures.CollarFor(EntityKind.Sheep, Livestock.Male), AnimalFigures.CollarFor(EntityKind.Sheep, Livestock.Male, 0, shorn: true)), "das Wildschaf auch");
    }

    [Test]
    public static void ATrophyCostsAHideAndTheHorns()
    {
        int Of(List<ItemStack> l, ushort id) => l.Where(s => s.Id == id).Sum(s => s.Count);
        foreach (var (kind, count) in Bred)
        for (byte b = 0; b < count; b++)
        {
            bool hen = kind == EntityKind.Chicken;
            byte male = hen ? Chickens.Rooster : Livestock.Male, young = hen ? Chickens.Chick : Livestock.Baby;
            var loot = Loot(kind, male, b);
            var taken = Trophies.Taken([.. loot], kind, b, male, 0, AntlerGrowth.Full)!;
            string name = Breeds.Name(kind, b, male);
            Assert.True(taken.Count(s => s.Id == Trophies.Raw) == 1 && Trophies.Of(taken[0]) == (kind, b, male), $"{name}: eine rohe Trophäe");
            if (hen) Assert.Equal(0, Of(taken, ItemIds.Feather), $"{name}: der Balg behält die Federn");
            else Assert.Equal(Of(loot, ItemIds.Hide) - 1, Of(taken, ItemIds.Hide), $"{name}: ein Fell weniger");
            Assert.True(!taken.Any(s => AntlerGrowth.Is(s.Id) || s.Id == ItemIds.HornPlates), $"{name}: Geweih und Hörner bleiben am Kopf");
            Assert.True(Trophies.Taken([.. loot], kind, b, male, 0.6, AntlerGrowth.Full) is null, $"{name}: angefressen keine");
            Assert.True(Trophies.Taken(Loot(kind, young, b), kind, b, young, 0, AntlerGrowth.Full) is null, $"{Breeds.Name(kind, b, young)}: zu jung");
        }
        Assert.True(Trophies.Taken(Loot(EntityKind.Wapiti, Livestock.Male, 0), EntityKind.Wapiti, 0, Livestock.Male, 0, AntlerGrowth.None) is null, "nach dem Abwurf keine Trophäe vom Hirsch");
        Assert.True(Trophies.Taken(Loot(EntityKind.Wolf, Livestock.Male, 0), EntityKind.Wolf, 0, Livestock.Male, 0, AntlerGrowth.Full) is null, "vom Wolf keine");
    }

    [Test]
    public static void BoraxKeepsTheTrophy()
    {
        var raw = Trophies.Stack(Trophies.Raw, EntityKind.Gazelle, Breeds.Dama, true);
        var slots = Enumerable.Repeat(ItemStack.Empty, 3).ToArray();
        (slots[Barrels.LiquidSlot], slots[Barrels.InputSlot]) = (new ItemStack(ChemistryItems.BoraxLiquid, 5), raw);
        Assert.True(Barrels.Convert(slots), "zieht im Fass");
        Assert.True(slots.Any(s => s == raw with { Id = Trophies.Stuffed }), "dasselbe Tier, nur haltbar: " + string.Join(", ", slots.Select(s => ItemRegistry.Describe(s))));
        Assert.True(Barrels.For(ChemistryItems.BoraxLiquid, Trophies.Raw) is { Hours: TrophyIds.TaxidermyHours }, "so lange wie ein Fisch");
        Assert.True(Farming.Perish(Trophies.Raw).FreshHours > 0 && Farming.Perish(Trophies.Stuffed).FreshHours == 0, "roh verdirbt sie, fertig nicht");
    }

    /// <summary>Mit dem Messer aufrecht wie immer, im Schleichen mit Trophäe; sie hängt danach an der Wand.</summary>
    [Test]
    public static void SneakingWithTheKnifeTakesTheTrophy()
    {
        using var rig = Yard();
        foreach (bool sneak in new[] { false, true })
        {
            rig.Hold(ItemIds.FlintKnife, 1);
            rig.Stand(sneak);
            rig.Server.SpawnRemainsForTest(EntityKind.Carcass, EntityKind.Hyena, new Vec3d(rig.O.X + 2, rig.O.Y, rig.O.Z + 0.5), Livestock.Male, breed: Breeds.Striped);
            ClientEntity? Body() => rig.Client.Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Carcass && !Remains.UnpackButchered(e.Count));
            Assert.Eventually(() => Body() is not null, rig.Pump, "Kadaver");
            int body = Body()!.Id;
            rig.Client.Butcher(body, false);
            for (var until = DateTime.Now.AddSeconds(Remains.ButcherSeconds(EntityKind.Hyena) + 0.2); DateTime.Now < until; Thread.Sleep(20)) rig.Pump();
            rig.Client.Butcher(body, true);
            Assert.Eventually(() => rig.Client.Container is { Kind: ContainerKind.Carcass }, rig.Pump, "Ausbeute");
            var got = rig.Client.Container!.Slots.Where(s => !s.IsEmpty).ToArray();
            Assert.Equal(sneak, got.Any(s => Trophies.Of(s) == (EntityKind.Hyena, Breeds.Striped, Livestock.Male)), $"{(sneak ? "im Schleichen" : "aufrecht")}: {string.Join(", ", got.Select(s => ItemRegistry.Describe(s)))}");
            if (!sneak) Assert.True(got.Any(s => BreedMarks.Of(s) == (EntityKind.Hyena, Breeds.Striped)), "aufrecht gibt es das gestreifte Fell");
            for (int i = 0; i < got.Length; i++) rig.Client.ClickSlot(SlotArea.Container, i, 2);
            Assert.Eventually(() => rig.Client.Container is null || rig.Client.Container.Slots.All(s => s.IsEmpty), rig.Pump, "ausgeräumt");
        }
    }

    // ---------------- Wolle ----------------

    [Test]
    public static void SheepBreedsDifferInAmountColorAndFineness()
    {
        int Clip(byte b) => Fleece.Yield(b, 0.8, 0, 1);
        byte[] home = [Breeds.Merino, Breeds.HeathSheep, Breeds.Karakul, Breeds.FoxSheep];
        Assert.True(home.All(b => Clip(Breeds.Merino) >= Clip(b)) && home.All(b => Clip(Breeds.HeathSheep) <= Clip(b)), "Merino gibt am meisten, die Heidschnucke am wenigsten: " + string.Join(", ", home.Select(Clip)));
        Assert.Equal(4, home.Select(b => Fleece.HueOf(b, true)).Distinct().Count(), "vier Farben");
        foreach (byte b in home)
        {
            Assert.True(Fleece.WearsWool(b, 0) && Fleece.IsWoolly(Fleece.LookOf(1, 0, b)), $"{Breeds.Of(EntityKind.Sheep, b)!.Name}: von Anfang an Wolle");
            Assert.Equal(Fleece.HueOf(b, false), Fleece.HueOf(b, true), "die Farbe bleibt über die Generationen");
        }
        Assert.True(!Fleece.WearsWool(Breeds.Mouflon, 0) && Fleece.WearsWool(Breeds.Mouflon, Fleece.WoollyGeneration), "das Mufflon erst nach zwei Generationen");
        Assert.True(Fleece.Of(Breeds.Merino).Grade == Fleece.Fine && Fleece.Of(Breeds.HeathSheep).Grade == Fleece.Coarse && Fleece.Of(Breeds.Karakul).Grade == Fleece.Coarse && Fleece.Of(Breeds.FoxSheep).Grade == Fleece.Medium, "Feinheit");
    }

    [Test]
    public static void FineWoolSpinsFurtherAndCoarseFeltsFaster()
    {
        ItemStack Wool(byte grade, int count = 32) => new(WoolIds.Roving, count, 0, grade);
        int Gives(WoolPart part, byte grade) => WoolWorks.StepFor(part, Wool(grade))!.Gives;
        foreach (var part in new[] { WoolPart.Wheel, WoolPart.SpinFrame })
            Assert.True(Gives(part, Fleece.Fine) > Gives(part, Fleece.Medium) && Gives(part, Fleece.Medium) > Gives(part, Fleece.Coarse) && Gives(part, Fleece.Coarse) > 0, $"{part}: fein mehr, grob weniger Garn");
        Assert.True(WoolWorks.StepFor(WoolPart.FullingMill, Wool(Fleece.Coarse))!.Need < WoolWorks.StepFor(WoolPart.FullingMill, Wool(Fleece.Medium))!.Need, "grobe verfilzt leichter");
        Assert.True(WoolWorks.Fits(WoolPart.Wheel, Wool(Fleece.Fine), Wool(Fleece.Fine, 1)) && !WoolWorks.Fits(WoolPart.Wheel, Wool(Fleece.Fine), Wool(Fleece.Coarse, 1)), "gemischt wird nicht");

        // Waschen und Kardieren behalten die Feinheit, Garn hat keine mehr
        var slots = Enumerable.Repeat(ItemStack.Empty, 3).ToArray();
        (slots[Barrels.LiquidSlot], slots[Barrels.InputSlot]) = (new ItemStack(ItemIds.WaterLiquid, 5), Fleece.Wool(Breeds.Merino, true, 8));
        Assert.True(Barrels.Convert(slots), "waschen");
        var washed = slots.First(s => s.Id == WoolIds.Washed);
        Assert.Equal(Fleece.Fine, Fleece.GradeOf(washed), "gewaschen noch fein");
        Assert.True(ItemRegistry.Describe(washed).Contains("fein"), ItemRegistry.Describe(washed));
        var yarn = WoolWorks.Made(WoolWorks.StepFor(WoolPart.Wheel, Wool(Fleece.Fine))!, Wool(Fleece.Fine) with { Hue = Fleece.Black }, 3);
        Assert.True(yarn is { Extra: 0, Hue: Fleece.Black, Count: 3 }, "Garn ist Garn, die Farbe bleibt");
        Assert.Equal(Fleece.Medium, Fleece.GradeOf(new ItemStack(WoolIds.RawWool, 1, 0, 99)), "unbekannte Feinheit gilt als mittel");
    }

    // ---------------- Stimmen und Zaumzeug ----------------

    [Test]
    public static void EveryBearHasItsOwnVoice()
    {
        int n = Breeds.Count(EntityKind.Bear);
        var growls = Enumerable.Range(0, n).Select(b => CreatureNoise.Growl(EntityKind.Bear, (byte)b)).ToArray();
        var calls = Enumerable.Range(0, n).Select(b => Sounds.Call(EntityKind.Bear, (byte)b)).ToArray();
        Assert.True(growls.Distinct().Count() == n && calls.Distinct().Count() == n && !growls.Intersect(calls).Any(), "so viele Stimmen wie Arten");
        Assert.True(growls[Breeds.Brown] == Sound.BearGrowl && calls[Breeds.Brown] == Sound.CallBear, "der Braunbär behält seine");
        for (byte b = 0; b < n; b++)
        {
            var (die, pitch) = CreatureNoise.Dying(EntityKind.Bear, Livestock.Male, b);
            Assert.True(die == Sound.BearDie && pitch is >= 0.85f and <= 1.18f, $"Rasse {b}: Gebrüll nur wenig verbogen ({pitch})");
            Assert.Equal(growls[b], CreatureNoise.Cry(EntityKind.Bear, Livestock.Male, b).Sound, "getroffen schreit er mit seiner Stimme");
            Assert.True(Music.Threatens(growls[b]) && SoundCaptions.IsDanger(growls[b]) && !Music.Threatens(calls[b]), $"Rasse {b}: Drohen ist Gefahr, Rufen nicht");
            Assert.True(SoundCaptions.Of(growls[b]) is { Length: > 5 } && SoundCaptions.Of(calls[b]) is { Length: >= 3 }, "mit Untertiteln");
            Assert.True(Sounds.Level(growls[b]) == Sounds.Level(Sound.BearGrowl) && Sounds.Level(calls[b]) == Sounds.Level(Sound.CallBear), "gleich laut wie der Braunbär");
        }
        Assert.Equal(n, growls.Select(g => SoundCaptions.Of(g)).Distinct().Count(), "jede heißt anders");
        foreach (var sound in growls.Concat(calls).Where(s => (int)s is >= 1660 and <= 1679))
        {
            var x = Synth.Render(sound, 0);
            double seconds = x.Length / (double)Synth.Rate;
            Assert.True(seconds is > 0.4 and < 3.5 && x.All(v => MathF.Abs(v) <= 1.0001f) && x.Max(MathF.Abs) > 0.05f, $"{sound}: {seconds:0.00} s");
            Assert.True(!x.SequenceEqual(Synth.Render(sound, 1)), $"{sound}: jedes Mal ein wenig anders");
        }
    }

    [Test]
    public static void SaddlesFitEveryWapiti()
    {
        double Back(byte breed) => Mounts.RiderFeet(new Vec3d(0, 0, 0), 0, EntityKind.Wapiti, Mounts.Shaped(Livestock.Male, breed), false).Y;
        Assert.True(Back(Breeds.Roosevelt) > Back(Breeds.Elk) && Back(Breeds.Elk) > Back(Breeds.Tule), $"{Back(Breeds.Roosevelt):0.00}, {Back(Breeds.Elk):0.00}, {Back(Breeds.Tule):0.00}");
        Assert.Equal(Livestock.Male, (byte)(Mounts.Shaped(Livestock.Male, Breeds.Tule) & 15), "Geschlecht bleibt lesbar");
    }

    // ---------------- Winter und alte Spielstände ----------------

    [Test]
    public static void ColdFeelsDifferentToEachHen()
    {
        double Eats(byte breed, double air) => Fodder.Chill(air + HenHabits.Of(breed).Frost);
        Assert.True(Eats(Breeds.Leghorn, -5) >= Eats(Breeds.Fowl, -5) && Eats(Breeds.Fowl, -5) >= Eats(Breeds.Brahma, -5) && Eats(Breeds.Leghorn, -5) > Eats(Breeds.Brahma, -5), "im Frost zehrt das Leghorn am meisten, das Brahma am wenigsten");
    }

    [Test]
    public static void OldSavesKeepTheirAnimals()
    {
        foreach (var (kind, count) in Bred)
            for (byte b = 0; b < count; b++) Assert.Equal(b, Breeds.Known(kind, b), $"{kind} {b}: bekannt");
        Assert.Equal((byte)0, Breeds.Known(EntityKind.Chicken, 99), "eine unbekannte Nummer im Spielstand wird zum Landhuhn");
        Assert.True(Breeds.Name(EntityKind.Chicken, 0, Chickens.Hen) == Chickens.Name(Chickens.Hen), "die Hennen alter Spielstände heißen wie bisher");
    }
}
