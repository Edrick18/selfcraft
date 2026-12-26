using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Zwei Fehler, die vor dem Einmischen gefunden wurden: eine überschriebene volle Falle und Sturzschaden beim Galopp bergab.</summary>
public static class RidingSafetyTests
{
    private static void Hold(BagServerTests.Game game, int slot, ItemStack stack)
    {
        game.A.SelectSlot(slot);
        game.Set(slot, stack);
    }

    [Test]
    public static void SecondFullTrapOnTheSameSpotKeepsTheFirstAnimal()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        var first = game.Feet.Offset(3, 0, 0);
        var second = game.Feet.Offset(-3, 0, 0);
        server.SetBlocks((first, Traps.EmptyOf(TrapKind.Crate)), (second, Traps.EmptyOf(TrapKind.Crate)));
        game.Wait(() => game.Block(first) == Traps.EmptyOf(TrapKind.Crate) && game.Block(second) == Traps.EmptyOf(TrapKind.Crate), "Fallen");
        ushort full = Traps.FullOf(TrapKind.Crate, Traps.FawnOfRed);
        server.CatchForTest(first, server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Baby, game.Feet.Offset(4, 0, 1).Center, breed: Breeds.RedDeer));
        server.CatchForTest(second, server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Baby, game.Feet.Offset(-4, 0, 1).Center, breed: Breeds.RedDeer));
        game.Wait(() => game.Block(first) == full && game.Block(second) == full, "beide zu");
        int one = server.SnareForTest(first)!.Value.Prisoner, two = server.SnareForTest(second)!.Value.Prisoner;

        Hold(game, 1, ItemStack.Empty);
        game.A.UseBlock(second);
        game.Wait(() => game.Block(second) == BlockIds.Air && Enumerable.Range(0, Inventory.HotbarSize).Any(i => game.A.Inventory[i].Id == full), "zweite in der Hand");
        game.A.SelectSlot(Enumerable.Range(0, Inventory.HotbarSize).First(i => game.A.Inventory[i].Id == full));
        game.Idle();
        game.A.SendContent(new PlaceTrapMsg(first, 0)); // auf die Stelle, an der schon die erste steht
        game.Idle(800);
        Assert.Equal(one, server.SnareForTest(first)!.Value.Prisoner, $"die erste Falle behält ihr Tier (Nummer {one}, die in der Hand hat {two})");
    }

    [Test]
    public static void GallopDownNormalStepsCostsNoHealth()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        const int run = 2, length = 36; // eine Stufe je zwei Blöcke: ein gewöhnlicher Hang
        var blocks = new List<(BlockPos, ushort)>();
        for (int dz = -length; dz < -6; dz++)
        {
            int drop = (-dz - 6 + run - 1) / run;
            for (int dx = -5; dx <= 5; dx++)
            {
                blocks.Add((game.Feet.Offset(dx, -1 - drop, dz), BlockIds.Planks));
                for (int dy = -drop; dy <= 4; dy++) blocks.Add((game.Feet.Offset(dx, dy, dz), BlockIds.Air));
            }
        }
        game.Wait(() => blocks.All(b => game.A.World.HasChunk(b.Item1.Chunk)), "Chunks der Bahn");
        server.SetBlocks([.. blocks]);
        game.Wait(() => blocks.All(b => game.Block(b.Item1) == b.Item2), "Hang steht");

        var results = new List<string>();
        float worst = 0;
        for (int ride = 0; ride < 3; ride++)
        {
            server.RunCommand($"/tp {game.Feet.X} {game.Feet.Y} {game.Feet.Z} Anna");
            game.Idle(500);
            int deer = server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Female, game.Feet.Offset(0, 0, -2).Center, breed: Breeds.RedDeer);
            server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle | Tack.Tamed);
            Hold(game, 8, ItemStack.Empty);
            game.A.UseMount(deer, false);
            game.Wait(() => game.A.MountId == deer, "aufgesessen");
            float before = server.AnimalForTest(deer)!.Value.Health;
            game.A.MountBody.Yaw = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double last = 0;
            while (clock.ElapsedMilliseconds < 6000 && game.A.MountBody.Position.Z > game.Feet.Z - (length - 4))
            {
                game.Pump();
                Thread.Sleep(10);
                double now = clock.Elapsed.TotalSeconds;
                game.A.Ride(new MountInput(1, 0, true, false), now - last);
                last = now;
            }
            for (int i = 0; i < 60; i++) { game.Pump(); Thread.Sleep(10); game.A.Ride(new MountInput(0, 0, false, false), 0.016); }
            var after = server.AnimalForTest(deer);
            float lost = before - (after?.Health ?? 0);
            worst = System.Math.Max(worst, lost);
            results.Add($"Ritt {ride + 1}: {before:0.0} -> {after?.Health:0.0} Leben, unten bei {game.A.MountBody.Position.Y - game.Feet.Y:0.0} Blöcken");
            server.KillForTest(deer);
            game.Wait(() => game.A.MountId == 0, "abgestiegen");
        }
        Assert.True(worst < 0.01f, string.Join(" | ", results));
    }
}
