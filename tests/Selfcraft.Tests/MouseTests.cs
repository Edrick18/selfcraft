using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Mäuse: nur nachts, nur an offenem Getreide, wenige Körner und nie das letzte; Falle, Katze und Weltregel helfen.</summary>
public static class MouseTests
{
    private static ushort Grain => ItemRegistry.All.First(d => d.Food is { Group: FoodGroup.Grain } && GameServer.IsMouseFood(new ItemStack(d.Id, 2))).Id;

    /// <summary>Ein Schilfkorb mit Getreide sechs Blöcke vor Anna, mitten in der Nacht.</summary>
    private static BlockPos Store(BeastTests.Field f, int count, ushort block = BlockIds.ReedBasket)
    {
        f.Server.SetTimeOfDayForTest(0);
        var at = f.Feet.Offset(7, 0, 0);
        f.Server.FillForTest(at, at, block);
        f.Server.PutInContainerForTest(at, 0, new ItemStack(Grain, count));
        return at;
    }

    private static int Come(BeastTests.Field f, int tries = 40)
    {
        for (int i = 0; i < tries; i++)
            if (f.Server.MouseForTest(f.A.PlayerId) is > 0 and var id) return id;
        return 0;
    }

    [Test]
    public static void OnlyOpenStoresAreAtRisk()
    {
        foreach (var kind in new[] { ContainerKind.ReedBasket, ContainerKind.Crate, ContainerKind.Shelf, ContainerKind.Trough, ContainerKind.GroundStorage }) Assert.True(GameServer.IsOpenToMice(kind), $"{kind} steht offen");
        foreach (var kind in new[] { ContainerKind.Chest, ContainerKind.LargeChest, ContainerKind.Cupboard, ContainerKind.Barrel }) Assert.True(!GameServer.IsOpenToMice(kind), $"{kind} ist zu");
        Assert.True(!GameServer.IsMouseFood(new ItemStack(ItemIds.Stick, 5)) && !GameServer.IsMouseFood(ItemStack.Empty), "nur Getreide");
        Assert.True(Pets.MiceANight * Pets.GrainsPerMouse <= 8, "nie viel in einer Nacht");
    }

    [Test]
    public static void AMouseTakesTwoGrainsAndLeavesAgain() => BeastTests.Run(f =>
    {
        var at = Store(f, 20);
        int mouse = Come(f);
        Assert.True(mouse != 0, "sie kommt");
        int Left() => f.Server.ContainerSlotsForTest(at).Sum(s => s.Count);
        Assert.True(f.Run(40, _ => f.Between(mouse, mouse) == 0 && (f.Beast(mouse).At - at.Center).Length < 1.8) < 40, "zu sehen am Korb");
        Assert.Equal(20, Left(), "erst knabbert sie");
        f.Run(200, _ => f.Server.MiceCountForTest() == 0);
        Assert.Equal(20 - Pets.GrainsPerMouse, Left(), "genau zwei Körner");
        Assert.Equal(0, f.Server.MiceCountForTest(), "und fort ist sie");
        // mehr als vier kommen in einer Nacht nicht an denselben Ort
        int came = 1;
        for (int i = 0; i < 12; i++)
        {
            if (Come(f, 10) == 0) break;
            came++;
            f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 60);
            f.Run(0.2);
        }
        Assert.Equal(Pets.MiceANight, came, "Mäuse in einer Nacht");
    });

    [Test]
    public static void TheLastGrainChestsAndTheRuleStopThem()
    {
        BeastTests.Run(f =>
        {
            Store(f, 1);
            Assert.Equal(0, Come(f), "das letzte Korn bleibt");
            Store(f, 20, BlockIds.Chest);
            Assert.Equal(0, Come(f), "in der Truhe ist es sicher");
            // ein Keller: rundum Stein
            var at = Store(f, 20);
            f.Server.FillForTest(at.Offset(-2, -2, -2), at.Offset(2, 3, 2), BlockIds.Stone);
            f.Server.FillForTest(at.Offset(-1, 0, -1), at.Offset(1, 1, 1), BlockIds.Air);
            f.Server.FillForTest(at, at, BlockIds.ReedBasket);
            f.Server.PutInContainerForTest(at, 0, new ItemStack(Grain, 20));
            Assert.Equal(0, Come(f), "im Keller auch");
        });
        BeastTests.Run(f => { Store(f, 20); Assert.Equal(0, Come(f), "abgeschaltet"); }, new WorldSettings { Mice = false });
    }

    [Test]
    public static void TrapsCatchThem() => BeastTests.Run(f =>
    {
        var at = Store(f, 20);
        var trap = at.Offset(0, 0, 3);
        f.Server.FillForTest(trap, trap, PetIds.TrapSet);
        int mouse = Come(f);
        Assert.True(mouse != 0, "sie kommt");
        double took = f.Run(60, _ => f.Server.BlockForTest(trap) is >= PetIds.TrapFull and < PetIds.TrapEnd);
        Assert.True(took < 60, "die Falle schnappt zu");
        Assert.True(f.Server.MiceCountForTest() == 0 && f.Server.ContainerSlotsForTest(at).Sum(s => s.Count) == 20, "nichts fehlt");
    });

    [Test]
    public static void CatsKeepThemAwayAndCatchThem() => BeastTests.Run(f =>
    {
        Store(f, 20);
        int mouse = Come(f);
        int cat = f.Server.SpawnPetForTest(EntityKind.Cat, Breeds.TabbyCat, f.At(10, 3), "Anna", order: PetOrder.Stay);
        f.Server.TrainPetForTest(cat, p => p.Food = 1);
        double took = f.Run(60, _ => f.Server.MiceCountForTest() == 0);
        Assert.True(mouse != 0 && took < 60, "die Katze fängt sie");
        Assert.True(f.Beast(cat).Health > 0, "und ihr fehlt nichts");
        int came = 0;
        for (int night = 1; night <= 60; night++)
        {
            f.Server.SetTotalDaysForTest(20 + night);
            f.Server.TrainPetForTest(cat, p => p.TruceUntil = 0);
            if (f.Server.MouseForTest(f.A.PlayerId) == 0) continue;
            came++;
            f.Server.RemoveMiceForTest();
        }
        Assert.True(came is < 16, $"{came} von 60 trauen sich her"); // erwartet 6; mehr als 15 kommt in einem von 20 000 Läufen vor
    });
}
