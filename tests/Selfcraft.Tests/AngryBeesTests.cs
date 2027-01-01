using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Ein ausgeraubtes Volk jagt den Dieb: ohne Rauch, mit Rauch, in Imkerkleidung, im Wasser und mit einer Strohpuppe.</summary>
public static class AngryBeesTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    /// <summary>Ein voller Korb neben Anna, und sie baut ihn ab.</summary>
    private static void Rob(HiveServerTests.Game g, BlockPos at, Action? ready = null)
    {
        g.Server.RunCommand("/modus ueberleben Anna");
        g.Hold(default); // leert auch die Kleidung
        ready?.Invoke();
        g.Set((at, BlockIds.SkepFull));
        g.Anna.RequestBreak(at);
        g.Wait(() => g.Block(at) == BlockIds.Air, "der Korb ist fort");
    }

    private static HiveServerTests.Game Yard()
    {
        var g = new HiveServerTests.Game(flowers: 0);
        g.Server.HiveStingForTest = 1;
        g.Server.SetHealthForTest("Anna", 100);
        return g;
    }

    [Test]
    public static void ARobbedColonyHuntsTheThiefAndNobodyElse()
    {
        using var g = Yard();
        int sheep = g.Server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, g.P(3, 0, 2).Center, generation: 3);
        float whole = g.Server.AnimalForTest(sheep)!.Value.Health;
        Rob(g, g.At);
        Assert.True(g.Server.BeeMobsForTest() is [var bees] && bees.Thief == g.Anna.PlayerId, "ein Schwarm, hinter Anna her");
        g.Wait(() => g.Anna.Entities.Values.Any(e => e.Kind == ThrownKinds.BeeMob), "Anna sieht ihn");
        // Man schlägt nach ihm, aber die rechte Taste meint, was dahinter liegt: Sonst bekäme man vor dem Schwarm keine Tür auf (PlayerController.UpdateTarget)
        var seen = g.Anna.Entities.Values.First(e => e.Kind == ThrownKinds.BeeMob);
        var eye = seen.Position + new Selfcraft.Core.Math.Vec3d(0, 0.3, 2);
        var ahead = new Selfcraft.Core.Math.Vec3d(0, 0, -1);
        Assert.True(g.Anna.PickCreature(eye, ahead, 3)?.Id == seen.Id && g.Anna.PickCreature(eye, ahead, 3, swarm: false)?.Id != seen.Id, "ein Schlag trifft ihn, ein Rechtsklick geht hindurch");
        float before = g.Server.HealthForTest("Anna");
        g.Wait(() => g.Server.HealthForTest("Anna") < before - ThrownKinds.BeeSting * 1.5f, "er sticht wieder und wieder", 30);
        // Ein zweiter Raub macht keinen zweiten Schwarm
        Rob(g, g.P(2, 0, 1));
        Assert.Equal(1, g.Server.BeeMobsForTest().Length, "derselbe Schwarm");
        Assert.True(g.Server.AnimalForTest(sheep)!.Value.Health >= whole, "das Schaf lassen sie in Ruhe");
        // Ein Schlag vertreibt ihn
        g.Wait(() =>
        {
            if (g.Server.BeeMobsForTest() is not [var one]) return true;
            g.Anna.Attack(one.Id);
            Thread.Sleep(100);
            return false;
        }, "ein Schlag vertreibt ihn", 30);
    }

    [Test]
    public static void SmokeKeepsTheColonyAtHome()
    {
        using var g = Yard();
        g.Set((g.At, BlockIds.SkepFull));
        g.Hold(S(ItemIds.Smoker));
        g.Server.SetSlotForTest("Anna", 3, S(ItemIds.DryGrass, 2));
        g.Wait(() => g.Have(ItemIds.DryGrass) == 2, "Trockengras");
        g.Anna.UseBlock(g.At);
        g.Wait(() => g.Have(ItemIds.DryGrass) == 1, "geräuchert");
        g.Anna.RequestBreak(g.At);
        g.Wait(() => g.Block(g.At) == BlockIds.Air, "der Korb ist fort");
        Assert.Equal(0, g.Server.BeeMobsForTest().Length, "kein Schwarm");
    }

    [Test]
    public static void TheSuitHoldsTheHuntersOffAndWearsOncePerSwarm()
    {
        (int Slot, ushort Id)[] suit = [(ArmorRules.ClothingFirst, ItemIds.BeeHat), (ArmorRules.ClothingFirst + 1, ItemIds.BeeJacket), (ArmorRules.ClothingFirst + 2, ItemIds.BeeTrousers)];
        using var g = Yard();
        float before = g.Server.HealthForTest("Anna");
        Rob(g, g.At, () =>
        {
            foreach (var (slot, id) in suit) g.Server.SetArmorForTest("Anna", slot, id);
            g.Wait(() => suit.All(p => g.Anna.Armor[p.Slot].Id == p.Id), "angezogen");
        });
        g.Wait(() => suit.All(p => g.Anna.Armor[p.Slot].Data == 1), "der Schwarm ist da und kommt nicht durch", 30);
        for (long end = Environment.TickCount64 + 4000; Environment.TickCount64 < end; Thread.Sleep(20)) g.Pump();
        Assert.True(suit.All(p => g.Anna.Armor[p.Slot].Data == 1), "je Schwarm nur einmal abgenutzt");
        Assert.True(g.Server.HealthForTest("Anna") >= before - 0.01f, "kein Stich");
    }

    [Test]
    public static void InDeepWaterTheyLoseTheThiefButNotInAPuddle()
    {
        using var g = Yard();
        var pool = g.P(0, 0, -5);
        // Eine Rinne aus Brettern: hinten die Quelle, vorn läuft das Wasser flach aus
        var spring = pool.Offset(0, 0, -3);
        var blocks = new List<(BlockPos, ushort)>();
        for (int dx = -1; dx <= 1; dx++)
        for (int dz = -4; dz <= 1; dz++) blocks.Add((pool.Offset(dx, 0, dz), dx == 0 && dz is > -4 and < 1 ? BlockIds.Air : BlockIds.Planks));
        g.Set([.. blocks]);
        g.Server.SetBlocks((spring, BlockIds.Water));
        g.Wait(() => BlockRegistry.IsFlowingWater(g.Block(pool)), "das Wasser läuft bis vorn");
        Rob(g, g.At);
        g.WalkTo(pool);
        for (long end = Environment.TickCount64 + (long)(ThrownKinds.BeesForget * 1000) + 2000; Environment.TickCount64 < end; Thread.Sleep(20)) g.Pump();
        Assert.Equal(1, g.Server.BeeMobsForTest().Length, "im flachen Wasser: sie bleiben dran");
        g.WalkTo(spring);
        g.Wait(() => g.Server.BeeMobsForTest().Length == 0, "bis zur Hüfte im Wasser: sie geben auf", 25);
    }

    [Test]
    public static void AStrawDummyDrawsThemOff()
    {
        using var g = Yard();
        g.Hold(S(ThrownItems.StrawDummy));
        g.Anna.SendContent(new PlaceDummyMsg(g.P(3, -1, 0)));
        g.Wait(() => g.Anna.Entities.Values.Any(e => e.Kind == ThrownKinds.Dummy), "die Puppe steht");
        int dummy = g.Anna.Entities.Values.First(e => e.Kind == ThrownKinds.Dummy).Id;
        float straw = g.Server.DummyHealthForTest(dummy)!.Value;
        Rob(g, g.At);
        g.WalkTo(g.P(-6, 0, 0));
        float before = g.Server.HealthForTest("Anna");
        g.Wait(() => g.Server.DummyHealthForTest(dummy) < straw, "sie stechen die Puppe", 30);
        Assert.True(g.Server.HealthForTest("Anna") >= before - 0.01f, "und nicht Anna");
    }
}
