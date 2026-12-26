using Selfcraft.Core.Items;
using Selfcraft.Core.Server;

namespace Selfcraft.Tests;

/// <summary>Hunger wie in Vintage Story: Grundwert, Bewegung, Kälte nur in harten Wintern, Pause nach dem Essen, Schläge, Verhungern.</summary>
public static class HungerTests
{
    private static double Lost(double speed, double temperature = 15, bool harshWinters = true, int seconds = 100)
    {
        var v = new Vitals(new WorldSettings { HarshWinters = harshWinters });
        var damage = new List<(float, DamageCause)>();
        float before = v.Satiety;
        for (int i = 0; i < seconds * 20; i++) v.Tick(0.05, new VitalsInput(speed, false, temperature, 15), damage);
        return before - v.Satiety;
    }

    private static void Near(double expected, double actual, string what) =>
        Assert.True(System.Math.Abs(expected - actual) < expected * 0.01 + 0.05, $"{what}: {actual:0.00} statt {expected:0.00}");

    [Test]
    public static void StandingWalkingAndSprintingCostAsInVintageStory()
    {
        Near(24, Lost(0), "stehen");
        Near(96, Lost(4.3), "gehen");
        Near(246, Lost(6.2), "rennen");
    }

    [Test]
    public static void OnlyHarshWinterAirCostsMore()
    {
        Near(24, Lost(0, temperature: 2), "an der Grenze");
        Near(30, Lost(0, temperature: -8), "strenger Frost");
        Near(30, Lost(0, temperature: -30), "höchstens ein Viertel mehr");
        Near(24, Lost(0, temperature: -8, harshWinters: false), "ohne harte Winter");
    }

    [Test]
    public static void AMealPausesHungerForAMoment()
    {
        var v = new Vitals(new WorldSettings()) { Satiety = 500 };
        var damage = new List<(float, DamageCause)>();
        Assert.True(v.Eat(200, new float[ItemRegistry.FoodGroupCount]), "gegessen");
        for (int i = 0; i < 40 * 20; i++) v.Tick(0.05, new VitalsInput(0, false, 15), damage);
        Near(700, v.Satiety, "die ersten 40 Sekunden nach dem Essen");
        for (int i = 0; i < 100 * 20; i++) v.Tick(0.05, new VitalsInput(0, false, 15), damage);
        Assert.True(v.Satiety is > 675 and < 678, $"danach zehrt es wieder ({v.Satiety:0.0})");
    }

    [Test]
    public static void ABlowCostsThreeSatiety()
    {
        var v = new Vitals(new WorldSettings());
        v.Exert(Vitals.AttackSatiety);
        Near(Vitals.MaxSatiety - 3, v.Satiety, "ein Schlag");
    }

    [Test]
    public static void StarvingHurtsEverySixSeconds()
    {
        var v = new Vitals(new WorldSettings()) { Satiety = 0 };
        var damage = new List<(float Amount, DamageCause Cause)>();
        float before = v.Health, taken = 0;
        for (int i = 0; i < 61 * 20; i++)
        {
            damage.Clear();
            v.Tick(0.05, new VitalsInput(0, false, 15), damage);
            taken += damage.Where(d => d.Cause == DamageCause.Hunger).Sum(d => d.Amount);
        }
        Near(1.25, taken, "zehnmal 0,125 in einer Minute");
        Near(before - 1.25, v.Health, "Leben");
    }
}
