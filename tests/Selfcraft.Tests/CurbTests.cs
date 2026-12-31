using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Das Zaumzeug mit Kandare: einmal vorwärts, und das Tier läuft weiter, bis man bremst.</summary>
public static class CurbTests
{
    [Test]
    public static void TheCurbKeepsGoingUntilItIsBraked()
    {
        var none = new MountInput(0, 0, false, false);
        var rein = new CurbRein();
        Assert.Equal(none, rein.Steer(none), "ohne Taste steht es");
        Assert.True(rein.Steer(none with { Forward = 1 }) is { Forward: 1, Fast: false }, "vorwärts");
        Assert.True(rein.Steer(none) is { Forward: 1, Fast: false }, "losgelassen trabt es weiter");
        Assert.True(rein.Steer(none with { Turn = 1, Jump = true }) is { Forward: 1, Turn: 1, Jump: true }, "lenken und springen geht dabei");
        Assert.True(rein.Steer(none with { Fast = true }) is { Fast: true } && rein.Steer(none with { Fast = true }) is { Fast: true } && rein.Steer(none) is { Forward: 1, Fast: true }, "ein Druck: Galopp");
        Assert.True(rein.Steer(none with { Fast = true }) is { Forward: 1, Fast: false } && rein.Steer(none) is { Forward: 1, Fast: false }, "noch einer: Trab");
        var back = none with { Forward = -1 };
        Assert.True(rein.Steer(back) is { Forward: 0 } && rein.Steer(back) is { Forward: 0 } && !rein.Going, "rückwärts bremst nur");
        Assert.True(rein.Steer(none) is { Forward: 0 }, "es steht");
        Assert.True(rein.Steer(back) is { Forward: -1 }, "erst der nächste Druck geht zurück");
        rein.Steer(none);
        rein.Steer(none with { Forward = 1, Fast = true });
        Assert.True(rein.Steer(none) is { Forward: 1, Fast: true }, "gleich im Galopp los");
        rein.Drop();
        Assert.Equal(none, rein.Steer(none), "abgestiegen: vergessen");
    }

    [Test]
    public static void TheCurbIsABridleOfItsOwn()
    {
        Assert.Equal(ContentId.Riding, ContentPacks.Owner(Curbs.Bridle)!.Id, "gehört zum Paket Reiten");
        Assert.Equal(1, ItemRegistry.MaxStack(Curbs.Bridle), "stapelt sich nicht");
        Assert.True(Tacks.Is(Curbs.Bridle) && Tacks.SlotFor(Curbs.Bridle) == Mounts.BridleSlot && Tacks.Fits(Mounts.BridleSlot, Curbs.Bridle) && Tacks.Fits(Mounts.BridleSlot, Tacks.Bridle), "beide passen in dasselbe Feld");
        Assert.Equal(Tack.Bridle | Tack.Curb, Tacks.Bit(Curbs.Bridle), "ein Zaumzeug mit Kandare");
        Assert.True((ushort)Tack.Curb == (int)Tack.Curb && Enum.GetValues<Tack>().Count(t => t == Tack.Curb) == 1, "passt ins Netz");
        var recipe = Recipes.All.Single(r => r.Id == Curbs.FirstRecipe);
        Assert.True(recipe.Output.Id == Curbs.Bridle && recipe.Inputs.Zip(recipe.Amounts!, (id, n) => (id, n)).Where(x => x.id == ItemIds.Leather).Sum(x => x.n) == 7, "sieben Leder");
        Assert.Equal(1, Recipes.All.Count(r => r.Id is >= 54000 and < 54100), "im eigenen Bereich");

        var bag = new Inventory();
        bag.SetSlot(0, new ItemStack(Tacks.Saddle, 1));
        Assert.True(!MountTrade.HasTack(bag), "nur ein Sattel");
        bag.SetSlot(1, new ItemStack(Curbs.Bridle, 1));
        Assert.True(MountTrade.HasTack(bag), "der Schatzsucher nimmt auch die Kandare");
    }

    [Test]
    public static void OnTheServerItTrotsOnAndThePlainBridleDoesNot()
    {
        foreach (bool curb in new[] { false, true })
        {
            using var g = new BagServerTests.Game();
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -28; dz < -6; dz++)
            for (int dx = -6; dx <= 6; dx++)
            {
                blocks.Add((g.Feet.Offset(dx, -1, dz), BlockIds.Planks));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((g.Feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            g.Wait(() => blocks.All(b => g.A.World.HasChunk(b.Item1.Chunk)), "Chunks der Bahn");
            g.Server.SetBlocks([.. blocks]);
            g.Wait(() => blocks.All(b => g.Block(b.Item1) == b.Item2), "Bahn steht");
            int deer = g.Server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Female, g.Feet.Offset(0, 0, -2).Center);
            g.Server.MakeMountForTest(deer, Tack.Saddle | Tack.Tamed);
            // Anlegen wie im Spiel
            g.A.SelectSlot(1);
            g.Set(1, new ItemStack(curb ? Curbs.Bridle : Tacks.Bridle, 1));
            g.A.UseMount(deer, false);
            g.Wait(() => g.A.MountStates.TryGetValue(deer, out var seen) && (seen.Tack & Tack.Bridle) != 0 && (seen.Tack & Tack.Curb) != 0 == curb && g.A.Inventory[1].IsEmpty, "angelegt");
            g.A.SelectSlot(8);
            g.Set(8, ItemStack.Empty);
            g.A.UseMount(deer, false);
            g.Wait(() => g.A.MountId == deer, "aufgesessen");
            g.A.MountBody.Yaw = 0;

            double Ride(MountInput input, int ms)
            {
                double from = g.A.MountBody.Position.Z;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (double last = 0; clock.ElapsedMilliseconds < ms;)
                {
                    g.Pump();
                    Thread.Sleep(10);
                    double now = clock.Elapsed.TotalSeconds;
                    g.A.Ride(input, now - last);
                    last = now;
                }
                return from - g.A.MountBody.Position.Z;
            }
            var none = new MountInput(0, 0, false, false);
            Ride(none with { Forward = 1 }, 300);
            Ride(none, 700);
            double coasts = Ride(none, 1000);
            if (!curb) { Assert.True(coasts < 0.5, $"das einfache Zaumzeug: Es steht ({coasts:0.0})"); continue; }
            Assert.True(coasts > 2, $"mit Kandare trabt es weiter ({coasts:0.0} Blöcke in einer Sekunde)");
            g.Wait(() => System.Math.Abs(g.Server.AnimalPositionForTest(deer)!.Value.Z - g.A.MountBody.Position.Z) < 1.5, "der Server folgt");
            Ride(none with { Forward = -1 }, 900);
            Assert.True(System.Math.Abs(Ride(none with { Forward = -1 }, 400)) < 0.2 && System.Math.Abs(Ride(none, 400)) < 0.2, "gebremst steht es");
            Ride(none with { Forward = 1 }, 200);
            g.A.LeaveMount();
            g.Wait(() => g.A.MountId == 0 && !g.A.Curb.Going, "abgestiegen: Der Zügel ist los");
        }
    }

    [Test]
    public static void TheAnimalWearsIt()
    {
        foreach (byte variant in new[] { Livestock.Female, Livestock.Male })
        {
            var plain = AnimalFigures.TackFor(EntityKind.Wapiti, variant, Tack.Bridle);
            var curb = AnimalFigures.TackFor(EntityKind.Wapiti, variant, Tack.Bridle | Tack.Curb);
            Assert.True(plain is not null && curb is not null && !ReferenceEquals(plain, curb), "zwei eigene Formen");
        }
    }
}
