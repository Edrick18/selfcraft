using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Torf in der Feuerstelle am Server: Wärme, Rauch im Raum und Glut.</summary>
public static partial class EstateTests
{
    [Test]
    public static void PeatSmokesMoreAndGlowsLonger()
    {
        using var g = new Game(fireSpeed: 10);
        var o = g.At.Offset(0, 1, 2);
        BlockPos fire = o, middle = o.Offset(2, 1, 2);
        g.Build([.. Hall(o, 5, 3, 5, BlockIds.Planks, BlockIds.Planks), (fire, BlockIds.Campfire), (o.Offset(2, 0, 5), Doors.Make(BlockIds.WoodDoor, 2, false, false)),
            (o.Offset(2, 1, 5), Doors.Make(BlockIds.WoodDoor, 2, false, true))]);
        g.Stand(o.Offset(3, 0, 3));

        // Rauch, der in derselben Zeit in den Raum kommt, von Feuerholz und von Torf
        double Filled(ushort fuel)
        {
            g.Put(fire, ContainerRules.FuelSlot, fuel, 8);
            g.Server.LightForTest(fire);
            Assert.True(g.Within(100, () => g.Server.RoomSmokeForTest(middle) is { Smoke: > 0 }), "es raucht");
            g.Server.SetRoomSmokeForTest(middle, 0);
            long from = g.Server.TickForTest;
            g.Ticks(120);
            return g.Server.RoomSmokeForTest(middle)!.Value.Smoke / (g.Server.TickForTest - from);
        }
        double wood = Filled(ItemIds.Firewood);
        g.Build((fire, BlockIds.Air));
        g.Build((fire, BlockIds.Campfire));
        double peat = Filled(ItemIds.PeatPiece);
        // durch die Ritzen zieht immer gleich viel ab, darum ist der Unterschied im Raum noch etwas größer als am Feuer
        Assert.True(peat > wood * 1.3 && peat < wood * 2.2, $"Torf {peat:0.000}, Feuerholz {wood:0.000} je Takt");
    }

    /// <summary>Kalk braucht 825 °C: Über Feuerholz bleibt er Kalk, über Torf wird er Branntkalk. Danach glimmt der Torf länger als Holz.</summary>
    [Test]
    public static void PeatBurnsLimeAndKeepsEmbers()
    {
        using var g = new Game(fireSpeed: 30);
        BlockPos wood = g.At.Offset(2, 1, 0), peat = g.At.Offset(-2, 1, 0);
        g.Build((wood.Offset(0, -1, 0), BlockIds.Granite), (peat.Offset(0, -1, 0), BlockIds.Granite), (wood, BlockIds.Campfire), (peat, BlockIds.Campfire));
        foreach (var (at, fuel) in new[] { (wood, ItemIds.Firewood), (peat, ItemIds.PeatPiece) })
        {
            g.Put(at, ContainerRules.FuelSlot, fuel, 16);
            g.Put(at, ContainerRules.InputSlot, ItemIds.Lime, 2);
            g.Server.LightForTest(at);
        }
        Assert.True(g.Within(2400, () => g.In(peat, ItemIds.Quicklime) > 0), $"Branntkalk über Torf: {g.Info(peat)}");
        Assert.True(g.In(wood, ItemIds.Quicklime) == 0, "über Feuerholz nicht");
        // Wann jede Stelle ausgebrannt ist und wann die Glut erlischt (das Feuer ohne Kalk darin brennt langsamer aus, darum jede für sich)
        BlockPos[] spots = [wood, peat];
        long[] burnt = new long[2], cold = new long[2];
        Assert.True(g.Within(8000, () =>
        {
            for (int i = 0; i < 2; i++)
            {
                if (burnt[i] == 0 && g.Block(spots[i]) == BlockIds.CampfireEmbers) burnt[i] = g.Server.TickForTest;
                if (burnt[i] > 0 && cold[i] == 0 && g.Block(spots[i]) == BlockIds.Campfire) cold[i] = g.Server.TickForTest;
            }
            return cold[0] > 0 && cold[1] > 0;
        }), $"beide brennen aus, glimmen und werden kalt: Holz {burnt[0]} bis {cold[0]}, Torf {burnt[1]} bis {cold[1]}");
        double woodGlow = cold[0] - burnt[0], peatGlow = cold[1] - burnt[1], times = Peat.EmberHours / FireRules.EmberHours;
        Assert.True(peatGlow > woodGlow * times * 0.7 && peatGlow < woodGlow * times * 1.4, $"Torf glimmt {times:0}-mal so lange wie Holz ({peatGlow:0} gegen {woodGlow:0} Takte)");
    }
}
