using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fuchs, Waschbär, Hyäne, Gazelle und Wapiti (Paket Wildlife): in allen Tabellen, Beute, Fallen, Vorkommen, und was aus dem Reiten wird.</summary>
public static class NewAnimalsTests
{
    private const ushort Carrot = ItemIds.Carrot;

    private static readonly EntityKind[] New = [EntityKind.Fox, EntityKind.Raccoon, EntityKind.Hyena, EntityKind.Gazelle, EntityKind.Wapiti];

    [Test]
    public static void TheFiveAreInAllTables()
    {
        foreach (var kind in New)
        {
            var def = Creatures.Get(kind);
            Assert.True(NewAnimals.Is(kind) && Livestock.Is(kind) && Temper.Of(kind, 0) is not null, $"{def.Name}: Nachwuchs und Wesen");
            Assert.True(NewAnimals.Named(def.Name.ToLowerInvariant()) is { } named && named.Kind == kind, $"{def.Name}: /tier kennt ihn");
            Assert.True(Sounds.Call(kind) is { } call && Sounds.CallEvery(kind) > 0 && Sounds.CallPitch(kind, Livestock.Female) > 0, $"{def.Name}: ruft");
            var herd = Livestock.Herd(kind, new Random(3));
            Assert.True(herd.Count > 0, $"{def.Name}: eine Herde");
            for (byte v = 0; v < AnimalFigures.Variants(kind); v++) Assert.True(AnimalFigures.Of(kind, v) is not null, $"{def.Name} {v}: Figur");
        }
    }

    [Test]
    public static void TheyHuntAndAreHunted()
    {
        bool Takes(EntityKind hunter, EntityKind prey, byte variant) => Hunger.Takes(hunter, 0, prey, variant, 0);
        Assert.True(Takes(EntityKind.Fox, EntityKind.Hare, Livestock.Female) && Takes(EntityKind.Fox, EntityKind.Chicken, 0), "der Fuchs holt Hasen und Hühner");
        Assert.True(!Takes(EntityKind.Fox, EntityKind.Gazelle, Livestock.Female) && !Takes(EntityKind.Fox, EntityKind.Sheep, Livestock.Female), "aber nichts Großes");
        Assert.True(Takes(EntityKind.Hyena, EntityKind.Gazelle, Livestock.Female) && Takes(EntityKind.Hyena, EntityKind.Goat, Livestock.Female), "Hyänen jagen Gazellen und Ziegen");
        Assert.True(Takes(EntityKind.Wolf, EntityKind.Wapiti, Livestock.Female), "Wölfe auch den Wapiti");
    }

    [Test]
    public static void TrapsTakeTheSmallAndTheYoung()
    {
        int Prey(EntityKind kind, byte variant) => Traps.PreyOf(kind, 0, variant);
        Assert.Equal(12, Prey(EntityKind.Fox, Livestock.Female), "Fuchs, auch ausgewachsen");
        Assert.Equal(13, Prey(EntityKind.Fox, Livestock.Baby), "Fuchswelpe");
        Assert.Equal(14, Prey(EntityKind.Raccoon, Livestock.BabyFemale), "Waschbärjunges");
        Assert.Equal(15, Prey(EntityKind.Hyena, Livestock.Baby), "Hyänenwelpe");
        Assert.Equal(16, Prey(EntityKind.Gazelle, Livestock.Baby), "Gazellenkitz");
        Assert.Equal(17, Prey(EntityKind.Wapiti, Livestock.Baby), "Wapitikalb");
        foreach (var kind in New.Where(k => k != EntityKind.Fox)) Assert.Equal(-1, Prey(kind, Livestock.Female), $"{kind}: ausgewachsen nicht");
        Assert.True(Traps.Chances(EntityKind.Wapiti, 0, Livestock.Baby, TrapKind.Crate) is { Catch: > 0.3 }, "die Kastenfalle holt das Wapitikalb");
        Assert.True(Traps.Chances(EntityKind.Hyena, 0, Livestock.Female, TrapKind.Basket) is { Catch: 0, Break: > 0.5 }, "eine Hyäne zerlegt den Korb");
        for (int i = 12; i <= 17; i++)
            foreach (var trap in new[] { TrapKind.Basket, TrapKind.Crate }.Where(t => Traps.Prey[i].In(t).Catch > 0))
            {
                ushort full = Traps.FullOf(trap, i);
                Assert.True(BlockRegistry.Exists(full) && Selfcraft.Core.Meshing.Models.Block(full) is { Count: > 0 }, $"volle Falle {i} {trap}");
            }
    }

    /// <summary>Die Nummer des Gefangenen steckt in der Block-ID voller Fallen und damit in Spielständen: Neue Beute kommt nur hinten dazu.</summary>
    [Test]
    public static void TrapPreyKeepsItsNumbers()
    {
        string[] order =
        [
            "Henne", "Hahn", "Küken", "Hase", "Zicklein", "Lamm", "Frischling", "Welpe", "Kitz", "Hirschkalb", "Rentierkalb", "Kalb",
            "Fuchs", "Fuchswelpe", "Waschbärjunges", "Hyänenwelpe", "Gazellenkitz", "Wapitikalb",
        ];
        Assert.True(Traps.Prey.Take(order.Length).Select(p => p.Name).SequenceEqual(order), "Reihenfolge der Fallenbeute geändert: nur hinten anfügen");
        Assert.Equal((ushort)15203, Traps.FullOf(TrapKind.Basket, 0), "erste volle Korbfalle");
        Assert.Equal((ushort)15270, Traps.FullOf(TrapKind.Crate, 17), "Wapitikalb in der Kastenfalle");
        Assert.True(Traps.FullFrom + Traps.Prey.Count <= Traps.PerTrap, "Platz in den Blockkennungen");
    }

    [Test]
    public static void EachLivesWhereItBelongs()
    {
        const int sea = WorldConstants.SeaLevel;
        bool At(EntityKind kind, double mean, double rain, int y = sea) => NewAnimals.Fits(kind, mean, rain, y);
        Assert.True(At(EntityKind.Fox, 8, 0.6) && At(EntityKind.Fox, -10, 0.4) && !At(EntityKind.Fox, 24, 0.6), "Fuchs im Kühlen und Milden");
        Assert.True(At(EntityKind.Raccoon, 10, 0.6) && !At(EntityKind.Raccoon, 10, 0.1) && !At(EntityKind.Raccoon, -10, 0.6), "Waschbär, wo es feucht und mild ist");
        Assert.True(At(EntityKind.Hyena, 22, 0.3) && !At(EntityKind.Hyena, 12, 0.3), "Hyäne nur im Heißen");
        Assert.True(At(EntityKind.Gazelle, 22, 0.3) && !At(EntityKind.Gazelle, 22, 0.8), "Gazelle im trockenen Heißen");
        Assert.True(At(EntityKind.Wapiti, 3, 0.5) && !At(EntityKind.Wapiti, 14, 0.5) && !At(EntityKind.Wapiti, 3, 0.05), "Wapiti im Kühlen");
        Assert.True(At(EntityKind.Wapiti, 9, 0.5, sea + 45) && !At(EntityKind.Wapiti, 9, 0.5), "im Milden erst in den Hügeln");
        var meadow = Wildlife.Weights(Wildlife.Of(ClimateZone.Temperate), 4, 0.6, sea).Select(w => w.Kind).ToList();
        Assert.True(meadow.Contains(EntityKind.Fox) && meadow.Contains(EntityKind.Wapiti) && meadow.Contains(EntityKind.Raccoon), "in der kühlen Wiese");
        var savanna = Wildlife.Weights(Wildlife.Of(ClimateZone.Savanna), 22, 0.3, sea).Select(w => w.Kind).ToList();
        Assert.True(savanna.Contains(EntityKind.Gazelle) && savanna.Contains(EntityKind.Hyena) && !savanna.Contains(EntityKind.Wapiti), "in der Savanne");
    }

    /// <summary>Was vor dem Wapiti gezähmt wurde, bleibt Reittier; neue Rothirsche nehmen weder Sattel noch Futter zum Zähmen.</summary>
    [Test]
    public static void OldRedDeerMountsStayAndNewOnesCannotBeTamed()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        server.RunCommand($"/tp {game.Feet.X} {game.Feet.Y} {game.Feet.Z} Anna");

        int old = server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Female, game.Feet.Offset(2, 0, 0).Center, breed: Breeds.RedDeer);
        server.MakeMountForTest(old, Tack.Saddle | Tack.Bridle | Tack.Tamed);
        game.Set(8, ItemStack.Empty);
        game.A.SelectSlot(8);
        game.A.UseMount(old, false);
        game.Wait(() => game.A.MountId == old, "auf dem alten Rothirsch");
        game.A.LeaveMount();
        game.Wait(() => game.A.MountId == 0, "abgestiegen");

        int fresh = server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Female, game.Feet.Offset(-2, 0, 0).Center, breed: Breeds.RedDeer);
        game.Set(0, new ItemStack(Tacks.Saddle, 1));
        game.A.SelectSlot(0);
        game.A.UseMount(fresh, false);
        game.Idle(400);
        Assert.True(server.MountForTest(fresh) is null && game.A.Inventory[0].Id == Tacks.Saddle, "kein Sattel für neue Rothirsche");

        // ein Kalb, das vorher schon gefüttert war, darf noch groß werden
        int begun = server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Baby, game.Feet.Offset(0, 0, 6).Center, breed: Breeds.RedDeer);
        server.FeedCalfForTest(begun, Mounts.TamePortions - 1);
        var at = server.AnimalPositionForTest(begun)!.Value;
        server.DropItemForTest(at + new Vec3d(0.6, 0.2, 0), new ItemStack(Carrot, 1));
        game.Wait(() => server.MountForTest(begun) is not null, "das begonnene Kalb wird groß", 30000);
    }

    [Test]
    public static void AHungryFoxGoesForAHare()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        server.RunCommand("/zeit 0");
        server.RunCommand($"/tp {game.Feet.X} {game.Feet.Y} {game.Feet.Z + 30} Anna");
        int fox = server.SpawnAnimalForTest(EntityKind.Fox, Livestock.Female, game.Feet.Center);
        int hare = server.SpawnAnimalForTest(EntityKind.Hare, 0, game.Feet.Offset(7, 0, 0).Center);
        server.SetFedForTest(fox, 0.1);
        game.Wait(() => server.BeastForTest(hare) is null || server.BeastForTest(fox) is { } beast && beast.Prey == hare, "der Fuchs jagt den Hasen", 30000);
    }

    [Test]
    public static void ARaccoonEatsRipeBerriesAtNight()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        var spot = game.Feet.Offset(4, 0, 0);
        var kind = BerryBushes.Kinds[0];
        server.RunCommand("/zeit 0");
        server.FillForTest(spot.Offset(0, -1, 0), spot.Offset(0, -1, 0), Soil.Dirt(1));
        server.FillForTest(spot, spot, BerryBushes.BlockOf(kind, BushStage.Ripe, BushHealth.Healthy));
        server.SetBushForTest(spot, BushStage.Ripe, BushHealth.Healthy, BushTraits.None, true);
        server.RunCommand($"/tp {game.Feet.X} {game.Feet.Y} {game.Feet.Z + 30} Anna");
        server.SpawnAnimalForTest(EntityKind.Raccoon, Livestock.Female, game.Feet.Offset(7, 0, 1).Center);
        game.Wait(() => server.BushForTest(spot) is { State.Stage: not BushStage.Ripe }, "der Waschbär räumt den Strauch ab", 40000);
    }
}
