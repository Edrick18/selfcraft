using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Animals: Geweihe über das Jahr, Heilen, Verbinden, Streicheln und das Reittier, das erst zusammenbricht.</summary>
public static class AnimalCareTests
{
    private const EntityKind Deer = EntityKind.Deer;

    private static double Month(double month) => (month - 1) / 12; // 1 = 1. Januar

    // ---------------- Geweih: Regeln ----------------

    /// <summary>Wo ein Rezept Geweih will, geht jedes, und jedes dieser Rezepte lässt sich auch einlegen.</summary>
    [Test]
    public static void EveryAntlerFitsEveryAntlerRecipe()
    {
        var wanting = Recipes.All.Where(r => r.Inputs.Contains(ItemIds.Antler)).ToArray();
        Assert.True(wanting.Any(r => r.Output.Id == ItemIds.HornPlates), "Hornplatten entstehen aus Geweih");
        foreach (var r in wanting)
        {
            Assert.Equal(r.Inputs.Length + r.Tools.Length, r.Cells.Length, $"Rezept {r.Id}: Felder");
            foreach (ushort id in AntlerGrowth.Items) Assert.True(Recipes.Accepts(ItemIds.Antler, id), $"Rezept {r.Id} nimmt {ItemRegistry.Get(id).Name}");
        }
    }

    [Test]
    public static void AntlersFollowTheYearOfTheModel()
    {
        byte Red(double month) => AntlerGrowth.StageAt(Deer, Breeds.RedDeer, Month(month));
        byte Moose(double month) => AntlerGrowth.StageAt(Deer, Breeds.Moose, Month(month));
        Assert.Equal(AntlerGrowth.Buds, Red(7.1), "Hirsch im Juli: Kolben");
        Assert.Equal(AntlerGrowth.Half, Red(9), "im September halb");
        Assert.Equal(AntlerGrowth.Velvet, Red(12), "im Dezember fast fertig, noch im Bast");
        Assert.Equal(AntlerGrowth.Full, Red(2), "im Februar fertig");
        Assert.Equal(AntlerGrowth.None, Red(5), "im Mai kahl");
        Assert.True(AntlerGrowth.Shedding(Deer, Breeds.RedDeer, Month(3.7)) is > 0 and < 1 && AntlerGrowth.Shedding(Deer, Breeds.RedDeer, Month(3)) is null, "Mitte März beginnt das Abwerfen");
        Assert.Equal(AntlerGrowth.Buds, Moose(4.1), "Elch ab April");
        Assert.Equal(AntlerGrowth.Full, Moose(10), "im Oktober fertig");
        Assert.Equal(AntlerGrowth.None, Moose(3), "im März kahl");
        Assert.Equal(AntlerGrowth.Full, AntlerGrowth.StageAt(Deer, Breeds.RedDeer, null), "ohne Jahreszeiten immer fertig");

        Assert.True(AntlerGrowth.Grows(Deer, Breeds.Reindeer, Livestock.Female) && !AntlerGrowth.Grows(Deer, Breeds.RedDeer, Livestock.Female), "Weibchen nur beim Rentier");
        Assert.True(!AntlerGrowth.Grows(Deer, Breeds.WaterDeer, Livestock.Male) && !AntlerGrowth.Grows(Deer, Breeds.RedDeer, Livestock.Baby) && !AntlerGrowth.Grows(EntityKind.Goat, 0, Livestock.Male), "Wasserreh, Kalb und Bock nicht");

        // abgeworfen bleibt abgeworfen, bis das nächste wächst
        double shed = Month(3.6);
        Assert.Equal(AntlerGrowth.Full, AntlerGrowth.Next(AntlerGrowth.Full, Deer, Breeds.RedDeer, shed, false), "noch dran");
        Assert.Equal(AntlerGrowth.None, AntlerGrowth.Next(AntlerGrowth.Full, Deer, Breeds.RedDeer, shed, true), "fällt");
        Assert.Equal(AntlerGrowth.None, AntlerGrowth.Next(AntlerGrowth.None, Deer, Breeds.RedDeer, shed, false), "wächst nicht im selben Monat nach");
        Assert.Equal(AntlerGrowth.Buds, AntlerGrowth.Next(AntlerGrowth.None, Deer, Breeds.RedDeer, Month(7.1), false), "im Juli wieder");
        for (byte stage = 0; stage <= AntlerGrowth.Full; stage++) Assert.Equal(stage, BeastMarks.Antlers(BeastMarks.Of(BeastLook.Pack(3, Mood.Rest) | BeastMarks.Pack(BeastMarks.With(stage) | BeastMarks.Hurt))), "Stufe übers Netz");
    }

    [Test]
    public static void EveryAntleredBreedHasItsOwnAntlers()
    {
        var bearers = Breeds.Of(Deer).Where(b => !b.Antlerless).Select(b => (Deer, b.Id)).Append((EntityKind.Wapiti, (byte)0)).ToList();
        Assert.Equal(bearers.Count, AntlerGrowth.All.Length, "jede Rasse steht in der Liste");
        Assert.Equal(AntlerGrowth.All.Length, AntlerGrowth.Items.Distinct().Count(), "jede hat ihren Gegenstand");
        foreach (var (kind, breed) in bearers)
        {
            ushort item = AntlerGrowth.ItemOf(kind, breed);
            Assert.True(item != 0 && ItemRegistry.Exists(item), $"{kind} {breed}: Geweih");
            var form = item == ItemIds.Antler ? Models.AntlerForm(item) : Models.ItemForm(item);
            Assert.True(form is { Count: >= 4 }, $"{ItemRegistry.Get(item).Name}: Form");
            foreach (var b in form!) Assert.True(b.X1 > b.X0 && b.Y1 > b.Y0 && b.Z1 > b.Z0, "kein leerer Quader");
            Assert.True(Recipes.Accepts(ItemIds.Antler, item) && Recipes.Variants(ItemIds.Antler).Contains(item), "gilt als Geweih im Rezept");
            Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, item) is { OutputCount: >= 1 and <= 4 } meal && meal.Output == ItemIds.BoneMeal, "die Mühle macht Knochenmehl daraus");
            Assert.True(TrophyIds.Mountable(item), "hängt an der Halterung");
            var loot = Remains.Loot(Breeds.Def(kind, breed), Livestock.Male, 0.6, new Random(1), breed: breed);
            Assert.Equal(1, loot.Count(i => i.Id == item), "aus dem Kadaver");
            Assert.Equal(0, Remains.Loot(Breeds.Def(kind, breed), Livestock.Male, 0.6, new Random(1), breed: breed, antlers: AntlerGrowth.Velvet).Count(i => AntlerGrowth.Is(i.Id)), "im Bast noch nicht");
        }
        Assert.True(AntlerGrowth.All.Single(a => a.Breed == Breeds.Moose).Meal > AntlerGrowth.All.Single(a => a.Breed == Breeds.Pudu).Meal, "große geben mehr Mehl");
    }

    /// <summary>Ein Quader der Figur, als gedrehter <see cref="ModelBox"/> gezeichnet, hat dieselben Ecken.</summary>
    [Test]
    public static void TurnedBoxesKeepTheShapeOfTheFigure()
    {
        var rng = new Random(7);
        for (int i = 0; i < 40; i++)
        {
            var q = Quaternion.CreateFromYawPitchRoll((float)rng.NextDouble() * 6, (float)rng.NextDouble() * 6, (float)rng.NextDouble() * 6);
            Vector3 at = new(8, 5, 7), x = Vector3.Transform(new(1.5f, 0, 0), q), y = Vector3.Transform(new(0, 0.7f, 0), q), z = Vector3.Transform(new(0, 0, 0.4f), q);
            var mesh = new MeshData();
            Models.Emit(mesh, [Models.Turned(at, x, y, z, 0)], 0, 0, 0, 1, 0);
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                var corner = (at + sx * x + sy * y + sz * z) / 16;
                double near = Enumerable.Range(0, mesh.VertexCount).Min(v => (new Vector3(mesh.Positions[v * 3], mesh.Positions[v * 3 + 1], mesh.Positions[v * 3 + 2]) - corner).Length());
                Assert.True(near < 0.002, $"Ecke fehlt um {near:0.000}");
            }
        }
    }

    [Test]
    public static void GrowingAntlersAreSeenOnTheSameAnimal()
    {
        foreach (var (kind, breed, _, _, name, _) in AntlerGrowth.All)
        {
            var bald = AnimalFigures.WithoutAntlers(kind, Livestock.Male, breed)!;
            var full = AnimalFigures.Of(kind, Livestock.Male, breed)!;
            Assert.True(bald.Positions.Length < full.Positions.Length, $"{name}: ohne Geweih weniger Flächen");
            Assert.Equal(full.Joints.Length, bald.Joints.Length, "dasselbe Gerüst");
            float before = 0;
            for (byte stage = AntlerGrowth.Buds; stage <= AntlerGrowth.Full; stage++)
            {
                var sprouts = AnimalFigures.AntlersFor(kind, Livestock.Male, breed, stage)!;
                Assert.True(sprouts.Positions.Length > 0 && sprouts.Parts.All(p => p == Joint.Head), $"{name} Stufe {stage}: nur Teile am Kopf");
                Assert.Equal(full.Scale, sprouts.Scale, "gleiche Größe wie das Tier");
                float size = sprouts.Positions.Max(p => p.Y) - sprouts.Positions.Min(p => p.Y);
                Assert.True(size > before, $"{name}: Stufe {stage} ist größer als die davor ({size:0.00} > {before:0.00})");
                before = size;
            }
        }
        Assert.True(ReferenceEquals(AnimalFigures.WithoutAntlers(EntityKind.Goat, 0, 0), AnimalFigures.Of(EntityKind.Goat, 0)), "wer kein Geweih hat, bleibt, wie er ist");
    }

    // ---------------- Auf dem Server ----------------

    private static WorldSettings WithSeasons => new() { Seasons = true };

    private static void SetMonth(BagServerTests.Game g, double month) => g.Server.SetTotalDaysForTest((2 + Month(month)) * 12 * new WorldSettings().DaysPerMonth + 0.5);

    [Test]
    public static void AStagShedsOnceAndTheAntlersLieOnTheGround()
    {
        string dir = MechanicsTests.TempDir();
        ushort item = AntlerGrowth.ItemOf(Deer, Breeds.RedDeer);
        try
        {
            using (var g = new BagServerTests.Game(dir, WithSeasons))
            {
                g.B = g.Join("Bea");
                SetMonth(g, 2);
                int stag = g.Server.SpawnAnimalForTest(Deer, Livestock.Male, g.Feet.Offset(2, 0, 2).Center, generation: 5, breed: Breeds.RedDeer);
                g.Wait(() => g.Server.CareForTest(stag) is { Antlers: AntlerGrowth.Full }, "im Februar fertig");
                g.Wait(() => g.A.Entities.TryGetValue(stag, out var e) && e.Antlers == AntlerGrowth.Full && g.B!.Entities.TryGetValue(stag, out var f) && f.Antlers == AntlerGrowth.Full, "beide sehen es");
                SetMonth(g, 5);
                g.Wait(() => g.Server.CareForTest(stag) is { Antlers: AntlerGrowth.None }, "im Mai kahl");
                g.Wait(() => g.A.Entities[stag].Antlers == AntlerGrowth.None && g.B!.Entities[stag].Antlers == AntlerGrowth.None, "beide sehen es ohne");
                g.Wait(() => g.Everywhere(item) == 1, "genau ein Geweih ist gefallen");
                g.Idle(2500);
                Assert.Equal(1, g.Everywhere(item), "kein zweites");
                SetMonth(g, 9);
                g.Wait(() => g.A.Entities[stag].Antlers == AntlerGrowth.Half, "im September wächst das nächste");
                g.Server.SaveForTest();
            }
            using (var g = new BagServerTests.Game(dir, WithSeasons))
            {
                g.Wait(() => g.Server.AnimalsOfKindForTest(Deer).Length == 1, "wieder da");
                int stag = g.Server.AnimalsOfKindForTest(Deer)[0];
                Assert.Equal(AntlerGrowth.Half, g.Server.CareForTest(stag)!.Value.Antlers, "das Geweih steht im Spielstand");
                g.Server.KillForTest(stag);
                g.Wait(() => g.A.Entities.Values.Any(e => e.Kind == EntityKind.Carcass && e.Antlers == AntlerGrowth.Half), "der Kadaver trägt es, wie es war");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void WoundsHealWithTimeFasterForTameAndFed()
    {
        Assert.True(Care.PerHour(false, 0.6, false) == Care.HealPerHour && Care.PerHour(true, 0.6, false) > Care.PerHour(false, 0.6, false)
            && Care.PerHour(true, 0.9, false) > Care.PerHour(true, 0.6, false) && Care.PerHour(true, 0.9, true) > Care.PerHour(true, 0.9, false) && Care.PerHour(false, 0.1, false) < Care.HealPerHour, "Reihenfolge");
        using var g = new BagServerTests.Game(settings: new WorldSettings { DayLengthMinutes = 2 });
        int wild = g.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, g.Feet.Offset(3, 0, 3).Center);
        int tame = g.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, g.Feet.Offset(-3, 0, 3).Center, generation: 10);
        g.Server.SetBeastHealthForTest(wild, 4);
        g.Server.SetBeastHealthForTest(tame, 4);
        g.Wait(() => g.A.Entities.TryGetValue(tame, out var e) && (e.Marks & BeastMarks.Hurt) != 0 && (e.Marks & BeastMarks.Tame) != 0, "man sieht die Wunde");
        g.Wait(() => g.Server.CareForTest(tame)!.Value.Health > 6, "das zahme erholt sich", 20000);
        float slow = g.Server.CareForTest(wild)!.Value.Health - 4, fast = g.Server.CareForTest(tame)!.Value.Health - 4;
        Assert.True(slow > 0.5f && fast > slow * 1.25f, $"zahm {fast:0.0}, wild {slow:0.0}");
        g.Server.SetBeastHealthForTest(tame, 500);
        g.Wait(() => g.Server.CareForTest(tame) is { } c && c.Health >= c.Full && (g.A.Entities[tame].Marks & BeastMarks.Hurt) == 0, "gesund: das Zeichen ist weg");
    }

    [Test]
    public static void ABandageHelpsATameAnimalButNoWildOne()
    {
        using var g = new BagServerTests.Game();
        int cow = g.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, g.Feet.Offset(1, 0, 1).Center, generation: 10);
        int wild = g.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, g.Feet.Offset(-1, 0, 1).Center);
        g.Set(0, new ItemStack(ItemIds.LinenBandage, 5));
        g.A.SelectSlot(0);
        g.Wait(() => g.A.Entities.ContainsKey(cow) && g.A.Entities.ContainsKey(wild), "Tiere da");
        g.A.TreatBeast(cow);
        g.Idle();
        Assert.Equal(5, g.A.Inventory[0].Count, "ein gesundes Tier braucht keinen");
        g.Server.SetBeastHealthForTest(cow, 3);
        g.Server.SetBeastHealthForTest(wild, 3);
        g.Server.MoveAnimalForTest(wild, g.Feet.Offset(-1, 0, 1).Center);
        g.A.TreatBeast(wild);
        g.Idle();
        Assert.Equal(5, g.A.Inventory[0].Count, "ein wildes lässt sich nicht verbinden");
        g.Server.MoveAnimalForTest(cow, g.Feet.Offset(1, 0, 1).Center);
        g.A.TreatBeast(cow);
        g.Wait(() => g.A.Inventory[0].Count == 4, "ein Verband ist weg");
        var heal = Healing.Of(ItemIds.LinenBandage)!;
        g.Wait(() => g.Server.CareForTest(cow)!.Value.Health >= 3 + heal.Total * 0.95f, "er wirkt", 60000);
        g.A.TreatBeast(-7); // gefälscht
        g.Idle(200);
        Assert.Equal(4, g.A.Inventory[0].Count, "unbekanntes Tier: nichts verbraucht");
    }

    [Test]
    public static void TameAnimalsLikeToBeStroked()
    {
        using var g = new BagServerTests.Game();
        g.B = g.Join("Bea");
        int sheep = g.Server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, g.Feet.Offset(1, 0, 1).Center, generation: 1);
        int wild = g.Server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, g.Feet.Offset(-1, 0, 1).Center);
        g.Wait(() => g.A.Entities.ContainsKey(sheep) && g.A.Entities.ContainsKey(wild) && g.B!.Entities.ContainsKey(sheep), "Tiere da");
        g.A.UseEntity(wild);
        g.Idle();
        Assert.True(g.Server.CareForTest(wild) is { Petted: false } && g.A.Petted.Count == 0, "ein wildes nicht");
        g.Server.MoveAnimalForTest(sheep, g.Feet.Offset(1, 0, 1).Center);
        g.A.UseEntity(sheep);
        g.Wait(() => g.A.Petted.Count == 1 && g.B!.Petted.Count == 1, "beide sehen, wie es das genießt");
        Assert.True(g.Server.CareForTest(sheep) is { Petted: true }, "es hilft einen Tag lang");
        g.A.UseEntity(sheep);
        g.Idle(300);
        Assert.Equal(1, g.A.Petted.Count, "erst ausgenießen");
    }

    [Test]
    public static void AMountCollapsesBeforeItDiesAndCanBeSaved()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var g = new BagServerTests.Game(dir))
            {
                int elk = g.Server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Male, g.Feet.Offset(1, 0, 1).Center);
                g.Server.MakeMountForTest(elk, Tack.Saddle | Tack.Bridle | Tack.Tamed);
                g.Wait(() => g.A.MountStates.ContainsKey(elk), "Reittier");
                g.A.SelectSlot(5);
                g.A.UseMount(elk, false);
                g.Wait(() => g.A.MountId == elk, "aufgesessen");
                g.Server.SetBeastHealthForTest(elk, 0, deadly: true);
                g.Wait(() => g.A.MountId == 0, "es wirft den Reiter ab");
                Assert.True(g.Server.CareForTest(elk) is { Down: true, Health: > 0 }, "es liegt, aber es lebt");
                g.Wait(() => (g.A.Entities[elk].Marks & BeastMarks.Down) != 0, "man sieht es liegen");
                Assert.True(g.Server.MountForTest(elk)!.Value.Tack.HasFlag(Tack.Saddle), "der Sattel bleibt drauf");
                g.A.UseMount(elk, false);
                g.Idle();
                Assert.Equal(0, g.A.MountId, "liegend reitet man es nicht");
                g.Server.SaveForTest();
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.Server.AnimalsOfKindForTest(EntityKind.Wapiti).Length == 1, "wieder da");
                int elk = g.Server.AnimalsOfKindForTest(EntityKind.Wapiti)[0];
                Assert.True(g.Server.CareForTest(elk) is { Down: true }, "es liegt auch nach dem Laden");
                g.Wait(() => g.A.Entities.ContainsKey(elk), "zu sehen");
                g.Server.MoveAnimalForTest(elk, g.Feet.Offset(1, 0, 1).Center);
                g.Set(0, new ItemStack(ItemIds.SterileBandage, 9));
                g.A.SelectSlot(0);
                for (int i = 0; i < 8 && g.Server.CareForTest(elk)!.Value.Down; i++) { g.A.TreatBeast(elk); g.Idle(1500); }
                g.Wait(() => g.Server.CareForTest(elk) is { Down: false }, "verbunden steht es wieder auf", 30000);
                g.Server.SetBeastHealthForTest(elk, 0, deadly: true);
                g.Idle(2500);
                g.Server.SetBeastHealthForTest(elk, 0, deadly: true);
                g.Wait(() => g.Server.CareForTest(elk) is null, "ein Schlag auf das liegende tötet es");
                g.Wait(() => g.Everywhere(Tacks.Saddle) == 1 && g.Everywhere(Tacks.Bridle) == 1, "das Sattelzeug liegt einmal da");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void ADownedMountDiesAfterADayWithoutHelp()
    {
        using var g = new BagServerTests.Game();
        int elk = g.Server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Male, g.Feet.Offset(2, 0, 2).Center);
        g.Server.MakeMountForTest(elk, Tack.Tamed);
        g.Server.SetBeastHealthForTest(elk, 0, deadly: true);
        g.Server.PassDaysForTest(0.5);
        g.Idle(300);
        Assert.True(g.Server.CareForTest(elk) is { Down: true }, "nach einem halben Tag lebt es noch");
        g.Server.PassDaysForTest(0.6);
        g.Wait(() => g.Server.CareForTest(elk) is null, "nach einem Tag nicht mehr");
    }
}
