using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Schlachten mit dem Hackmesser, und Waschbären und Bären, die Süßes vom Boden holen.</summary>
public static class SlaughterAndSweetsTests
{
    private static readonly ushort Cleaver = ToolForms.Of(Metal.Iron, ToolForm.Cleaver);

    /// <summary>Anna haut einmal zu. Gibt zurück, ob es dabei starb.</summary>
    private static bool Blow(BagServerTests.Game g, int id, ushort weapon)
    {
        g.A.SelectSlot(0);
        g.Set(0, new ItemStack(weapon, 1));
        g.Idle(1500); // ausgeholt ist wieder
        var at = new Vec3d(g.Feet.X + 2, g.Feet.Y, g.Feet.Z + 0.5);
        g.Server.MoveAnimalForTest(id, at);
        g.Wait(() => g.A.Entities.TryGetValue(id, out var e) && (e.Position - at).Length < 0.6, "steht vor Anna");
        g.A.Attack(id);
        g.Idle(500);
        return g.Server.AnimalForTest(id) is null;
    }

    private static int Put(BagServerTests.Game g, EntityKind kind, byte variant, int generation, double dx = 4, double dz = 3)
    {
        int id = g.Server.SpawnAnimalForTest(kind, variant, new Vec3d(g.Feet.X + dx, g.Feet.Y, g.Feet.Z + dz), generation, herd: 5);
        g.Server.SetFodderForTest(id, tame: generation > 0);
        return id;
    }

    [Test]
    public static void TheCleaverKillsTheThirdGenerationWithOneBlowAndTheHerdStays()
    {
        using var g = new BagServerTests.Game();
        int cow = Put(g, EntityKind.Cattle, Livestock.Female, 3), other = Put(g, EntityKind.Cattle, Livestock.Female, 3, -4, -3);
        Assert.True(Blow(g, cow, Cleaver), "ein Hieb");
        g.Wait(() => g.A.Entities.Values.Any(e => e.Kind == EntityKind.Carcass), "der Kadaver liegt da");
        Assert.True(g.Server.AnimalMoodForTest(other) is { Fleeing: false, Target: null }, "die andere Kuh bleibt ruhig");
        Assert.Equal(1, g.A.Inventory[0].Data, "ein Hieb nutzt das Messer ab");

        int hen = g.Server.SpawnChickenForTest(g.Feet.Offset(4, 0, 3).Center, Chickens.Hen, 3);
        g.Server.SetFodderForTest(hen, tame: true);
        Assert.True(Blow(g, hen, Cleaver), "auch ein Huhn");
    }

    [Test]
    public static void NothingElseDiesByAccident()
    {
        using var g = new BagServerTests.Game();
        int young = Put(g, EntityKind.Cattle, Livestock.Female, 2);
        Assert.True(!Blow(g, young, Cleaver), "zweite Generation");
        g.Server.RemoveCreatureForTest(young);
        int calf = Put(g, EntityKind.Cattle, Livestock.Baby, 4);
        Assert.True(!Blow(g, calf, Cleaver), "ein Kalb");
        g.Server.RemoveCreatureForTest(calf);
        int cow = Put(g, EntityKind.Cattle, Livestock.Female, 3);
        Assert.True(!Blow(g, cow, ToolForms.Of(Metal.Iron, ToolForm.Longsword)), "nur das Hackmesser");
        g.Server.RemoveCreatureForTest(cow);
        int ox = Put(g, EntityKind.Cattle, Livestock.Female, 3);
        g.Server.HarnessForTest(ox);
        Assert.True(!Blow(g, ox, Cleaver), "ein Zugtier am Halfter");
        g.Server.RemoveCreatureForTest(ox);
        int mount = Put(g, EntityKind.Wapiti, Livestock.Female, 3);
        g.Server.MakeMountForTest(mount, Tack.Saddle | Tack.Bridle | Tack.Tamed);
        Assert.True(!Blow(g, mount, Cleaver), "das Reittier");
    }

    // ---------------- Süßes ----------------

    [Test]
    public static void ARaccoonCollectsCombsAndBerriesAtNight()
    {
        using var g = new BagServerTests.Game();
        g.Server.RunCommand("/zeit 12");
        g.Server.RunCommand($"/tp {g.Feet.X} {g.Feet.Y} {g.Feet.Z + 30} Anna");
        g.Server.DropItemForTest(g.Feet.Offset(3, 0, 0).Center, new ItemStack(ItemIds.Honeycomb, 2), 1000);
        g.Server.SpawnAnimalForTest(EntityKind.Raccoon, Livestock.Female, g.Feet.Offset(-2, 0, 1).Center);
        g.Idle(4000);
        Assert.Equal(2, g.Server.CountForTest(ItemIds.Honeycomb), "am Tag nicht");
        g.Server.RunCommand("/zeit 0");
        g.Wait(() => g.Server.CountForTest(ItemIds.Honeycomb) == 1, "nachts holt er eine Wabe", 40000);
        g.Idle(3000);
        Assert.Equal(1, g.Server.CountForTest(ItemIds.Honeycomb), "dann ist er für Stunden satt");
        g.Server.DropItemForTest(g.Feet.Offset(-3, 0, -3).Center, new ItemStack(ItemIds.Berries, 1), 1000);
        g.Server.SpawnAnimalForTest(EntityKind.Raccoon, Livestock.Male, g.Feet.Offset(-4, 0, -2).Center);
        g.Wait(() => g.Server.CountForTest(ItemIds.Berries) == 0, "der nächste nimmt die Beere", 40000);
    }

    [Test]
    public static void HoneyLuresEveryBearButNotThroughAFence() => BeastTests.Run(f =>
    {
        foreach (var (breed, name) in new[] { (Breeds.Brown, "Braunbär"), (Breeds.Black, "Schwarzbär"), (Breeds.SunBear, "Sonnenbär") })
        {
            f.Clear();
            f.Walk(f.At(-38, -38));
            f.Server.DropItemForTest(f.At(20, 20), new ItemStack(ItemIds.BucketHoney, 1), 1000);
            int bear = f.Put(EntityKind.Bear, Livestock.Male, 32, 20, breed, fed: 1);
            f.Run(60, _ => f.Server.CountForTest(ItemIds.BucketHoney) == 0);
            Assert.Equal(0, f.Server.CountForTest(ItemIds.BucketHoney), $"{name}: auch satt frisst er den Honig");
            Assert.Equal(1, f.Server.CountForTest(ItemIds.Bucket), "der leere Eimer bleibt liegen");
            f.Server.DropItemForTest(f.At(22, 20), new ItemStack(ItemIds.Honeycomb, 1), 1000);
            f.Run(15);
            Assert.Equal(1, f.Server.CountForTest(ItemIds.Honeycomb), "den nächsten erst nach Stunden");
            f.Server.ClearItemsForTest();
            Assert.True(f.Lives(bear), "der Bär lebt");
        }

        // Hinter einem Zaun liegt er sicher
        f.Clear();
        f.Walk(f.At(-38, -38));
        for (int d = -3; d <= 3; d++)
            foreach (var at in new[] { (d, -3), (d, 3), (-3, d), (3, d) })
                f.Server.FillForTest(f.Feet.Offset(20 + at.Item1, 0, 20 + at.Item2), f.Feet.Offset(20 + at.Item1, 0, 20 + at.Item2), BlockIds.WattleFence);
        f.Server.DropItemForTest(f.At(20, 20), new ItemStack(ItemIds.Honeycomb, 1), 1000);
        f.Put(EntityKind.Bear, Livestock.Male, 28, 20, Breeds.Brown, fed: 1);
        f.Run(40);
        Assert.Equal(1, f.Server.CountForTest(ItemIds.Honeycomb), "der Zaun hält ihn ab");
    });
}
