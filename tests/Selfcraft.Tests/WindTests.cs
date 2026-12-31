using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Der Wind: eine reine Funktion der Spielzeit, ruhig im Ziehen, und was ein Segel daraus macht.</summary>
public static class WindTests
{
    private const double DaySeconds = 1200;

    private static double Turned(double a, double b) => System.Math.Abs(System.Math.IEEERemainder(a - b, 2 * System.Math.PI));

    [Test]
    public static void SameTimeSameWind()
    {
        for (double d = 0; d < 40; d += 0.37)
            Assert.Equal(Winds.At(d, DaySeconds, 0.3), Winds.At(d, DaySeconds, 0.3), $"Tag {d:0.00}");
    }

    [Test]
    public static void WindDriftsSlowlyAndStaysInBounds()
    {
        const double second = 1 / DaySeconds;
        double most = 0, least = 9, fastestTurn = 0, fastestGust = 0;
        for (int i = 0; i < 40000; i++)
        {
            double d = 3 + i * second;
            Wind a = Winds.At(d, DaySeconds, 0), b = Winds.At(d + second, DaySeconds, 0);
            (most, least) = (System.Math.Max(most, a.Strength), System.Math.Min(least, a.Strength));
            fastestTurn = System.Math.Max(fastestTurn, Turned(a.Yaw, b.Yaw));
            fastestGust = System.Math.Max(fastestGust, System.Math.Abs(a.Strength - b.Strength));
        }
        Assert.True(least > 0 && most <= Winds.Most, $"Stärke zwischen {least:0.00} und {most:0.00}");
        Assert.True(least < Winds.Calm && most > 1.2, "in einem Monat gibt es Flaute und kräftigen Wind");
        Assert.True(fastestTurn < 0.03 && fastestGust < 0.15, $"in einer Sekunde dreht er um höchstens {fastestTurn:0.000} und ändert sich um höchstens {fastestGust:0.00}");
    }

    [Test]
    public static void DirectionChangesOverTheDays()
    {
        var yaws = Enumerable.Range(0, 60).Select(i => Winds.At(i * 0.5, DaySeconds, 0).Yaw).ToArray();
        Assert.True(yaws.Max(y => Turned(y, yaws[0])) > 1.2, "in einem Monat weht er auch aus ganz anderer Richtung");
        var (x, z) = new Wind(0, 1).Toward;
        Assert.True(System.Math.Abs(x) < 1e-9 && System.Math.Abs(z + 1) < 1e-9, "Richtung 0 weht nach Norden (−Z)");
        Assert.True(System.Math.Abs(new Wind(1.2, 1).From(1.2)) < 1e-9 && System.Math.Abs(System.Math.Abs(new Wind(0, 1).From(System.Math.PI)) - System.Math.PI) < 1e-9, "von hinten 0, von vorn π");
    }

    [Test]
    public static void RainBlowsHarder()
    {
        for (double d = 0; d < 30; d += 0.21)
        {
            Wind dry = Winds.At(d, DaySeconds, 0), wet = Winds.At(d, DaySeconds, 1);
            Assert.True(wet.Strength > dry.Strength && wet.Strength > 0.8, $"Tag {d:0.0}: bei Regen {wet.Strength:0.00} statt {dry.Strength:0.00}");
            Assert.True(Turned(dry.Yaw, wet.Yaw) < 1e-9, "aus derselben Richtung");
        }
    }

    /// <summary>Ein Windrotor mit fünf Segelsätzen auf freiem Feld in Meereshöhe, der Wind ist der der Welt.</summary>
    private sealed class Field(double wind) : IBlockAccess, IWindAccess
    {
        public double MillWind(int x, int z) => wind;
        public ushort GetBlock(int x, int y, int z) =>
            (x, y, z) == (0, WorldConstants.SeaLevel + 8, 0) ? Rotors.Make(RotorKind.WindSmall, 0, 5) : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void MillsTurnWithTheWindSpells()
    {
        // Windlagen wie in Vintage Story: Flaute, Brisen und Sturm, im Mittel etwa 0,31
        var all = Enumerable.Range(0, 4000).Select(i => Winds.Force((i + 0.5) * Winds.SpellDays)).ToArray();
        Assert.True(all.Distinct().Order().SequenceEqual([0, 0.15, 0.3, 0.6, 1]), $"die fünf Lagen ({string.Join(" ", all.Distinct().Order())})");
        Assert.True(System.Math.Abs(all.Average() - Winds.MeanForce) < 0.03, $"im Mittel {all.Average():0.00}");
        Assert.True(all.Count(f => f == 1) < all.Count(f => f == 0) / 2, "Sturm ist selten");

        Rotors.HeldWind = null;
        try
        {
            var hub = new BlockPos(0, WorldConstants.SeaLevel + 8, 0);
            int Power(double wind) => Rotors.Power(new Field(wind), hub, Rotors.Make(RotorKind.WindSmall, 0, 5));
            Assert.Equal(0, Power(0), "bei Flaute steht das Rad");
            Assert.Equal(15, Power(1), "Sturm: fünf Sätze zu je 3 Kraft");
            Assert.Equal(9, Power(0.6), "starke Brise");
        }
        finally { Rotors.HeldWind = 0.7; }
    }

    [Test]
    public static void SailsPullBestAcrossTheWind()
    {
        double At(double degrees, double strength = 1) => Winds.SailPush(degrees * System.Math.PI / 180, strength);
        Assert.True(At(75) > At(0) && At(75) > At(45) && At(90) > At(120), "am besten quer bis schräg von hinten");
        Assert.True(At(0) > 0.6 && At(180) < 0.05 && At(150) < 0.1, "vor dem Wind gut, gegen den Wind kaum");
        for (int a = 0; a <= 180; a += 3) Assert.True(System.Math.Abs(At(a) - At(-a)) < 1e-9, "links wie rechts");
        Assert.Equal(0.0, At(75, Winds.Calm), "bei Flaute hängt es schlaff");
        Assert.True(At(75, 1.6) > At(75) && At(75, Winds.Most) <= Winds.MostSail, "mehr Wind zieht mehr, aber nicht ohne Ende");
    }

    /// <summary>Offenes Wasser ohne Ufer, Fläche bei 10,88.</summary>
    private sealed class Sea : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y <= 5 ? BlockIds.Stone : y <= 10 ? BlockIds.Water : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    /// <summary>Tempo eines Segelboots nach einer Minute; der Kurs wird gehalten.</summary>
    private static double SailSpeed(BoatFlags flags, HelmWish wish, double windFrom, double strength)
    {
        var def = Boats.Get(BoatKind.SailBoat);
        var hull = new BoatBody(def) { Position = new Vec3d(0, 10.88 - def.Draft, 0) };
        var sea = new Sea();
        for (int i = 0; i < 3600; i++) hull.Step(sea, BoatHelm.Input(def, flags, hull.Yaw, wish, new Wind(windFrom * System.Math.PI / 180, strength)), 1 / 60.0);
        return hull.Speed;
    }

    [Test]
    public static void TheSailboatFollowsTheWind()
    {
        double table = Boats.Get(BoatKind.SailBoat).Speed;
        double across = SailSpeed(BoatFlags.Sail, default, 75, 1), behind = SailSpeed(BoatFlags.Sail, default, 0, 1), against = SailSpeed(BoatFlags.Sail, default, 180, 1);
        Assert.True(across > table * 0.9 && across < table * 1.1, $"quer zum Wind das Tempo der Tabelle, ohne Taste ({across:0.0})");
        Assert.True(behind < across && behind > table * 0.6, $"vor dem Wind etwas langsamer ({behind:0.0})");
        Assert.True(against < table * 0.1, $"gegen den Wind kaum ({against:0.0})");
        double reefed = SailSpeed(0, new HelmWish(1, 0), 75, 1), calm = SailSpeed(BoatFlags.Sail, new HelmWish(1, 0), 75, 0.1);
        Assert.True(reefed > 1 && reefed < table * 0.4 && System.Math.Abs(reefed - calm) < 0.1, $"gerefft und bei Flaute langsam von Hand ({reefed:0.0} und {calm:0.0})");
        Assert.True(System.Math.Abs(SailSpeed(0, default, 75, 1)) < 0.05, "gerefft und ohne Taste bleibt es liegen");
        Assert.True(SailSpeed(BoatFlags.Sail, default, 75, Winds.Most) <= BoatHelm.TopSpeed(Boats.Get(BoatKind.SailBoat)), "auch im Sturm nicht über dem Höchsttempo");
    }
}
