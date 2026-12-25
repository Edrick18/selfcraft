using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Ein Trichter direkt über dem Förderband: Was er abgibt, liegt auf dem Riemen und kommt vorn an.</summary>
public static class HopperBeltTests
{
    [Test] public static void HopperRightAboveTheBelt() => Run(0);
    [Test] public static void HopperRightAboveTheRoller() => Run(1);
    /// <summary>Eine Decke gleich über der Bahn: Das Band läuft auch durch einen Gang, der nur einen Block hoch ist.</summary>
    [Test] public static void BeltRunsUnderALowCeiling() => Run(2);

    private static void Run(int kind)
    {
        using var g = new SleepWorkTests.Game();
        var b = g.P(3, 5, 4);
        int over = kind == 1 ? 2 : 0;
        var hopper = b.Offset(over, 1, 0);
        var roller = b.Offset(2, 0, 0);
        g.Build((roller.Offset(0, 0, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)), (hopper, BlockIds.Hopper), (hopper.Offset(0, 1, 0), BlockIds.Chest),
            (b, (ushort)(BlockIds.Conveyor + 1)), (b.Offset(1, 0, 0), (ushort)(BlockIds.Conveyor + 1)), (roller, (ushort)(BlockIds.BeltRoller + 1)), (b.Offset(3, 0, 0), BlockIds.Chest));
        if (kind == 2) g.Build((b.Offset(1, 1, 0), BlockIds.Stone), (b.Offset(2, 1, 0), BlockIds.Stone));
        g.Wait(() => g.Server.PowerAt(roller).Supply > 0, "Rolle dreht");
        g.Put(hopper.Offset(0, 1, 0), 0, ItemIds.Flint, 6);
        int got = 0;
        g.Server.HoldForTest(() =>
        {
            for (int i = 0; i < 20 * 60 && got < 6; i++)
            {
                g.Server.StepForTest();
                if (i % 20 == 0) got = g.Count(b.Offset(3, 0, 0), ItemIds.Flint);
            }
        });
        Assert.Equal(6, got, "Feuersteine in der Truhe am Ende des Bands");
    }
}
