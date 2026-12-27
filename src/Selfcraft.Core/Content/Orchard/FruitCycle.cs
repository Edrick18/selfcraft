using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Orchard;

/// <summary>Stand eines Asts im Jahr: was er tut, wie lange noch (Spielstunden), die gesammelten Kältestunden, das Blütenjahr (immergrün) und der wievielte Durchgang.</summary>
public struct FruitState
{
    public FruitStage Stage;
    public float Left, Chill;
    public int Year, Round;
}

/// <summary>
/// Das Wetter eines Schritts für einen Baum: Luft mit Tagesgang, die Luft eines strengen Winters (danach zählt die Kälte, auch in Welten mit milden Wintern), das Tagesmittel,
/// Jahresanteil und gezählte Jahre, und ob es Jahreszeiten gibt.
/// </summary>
public readonly record struct FruitWeather(double Air, double Cold, double Day, double YearFraction, double Years, bool Seasons);

/// <summary>
/// Der Jahreslauf der Obstbäume wie in Vintage Story: Laubwerfende halten Winterruhe, treiben im Frühjahr aus und blühen nur, wenn sie genug Kälte bekamen; dann junge
/// Früchte, reife Früchte, die irgendwann fallen. Immergrüne blühen einmal im Jahr zu ihrer Zeit und werden in Kälte nur kahl. Unter ihrer Frostgrenze sterben die Äste.
/// Kältestunden zählen in der Heimat einer Sorte an ihrem eigenen Winter, damit sie dort jedes Jahr tragen.
/// </summary>
public static class FruitCycle
{
    /// <summary>So im Jahr blühen Laubwerfende, wenn es keine Jahreszeiten gibt, und so war der erste Frühling der Welt.</summary>
    private const double PlainBlossom = 0.27;

    private static double Roll(ulong dice, int round, int k) => Hashing.Unit((long)dice, round, k, 29);

    /// <summary>Um den Mittelwert gehäuft, höchstens um <paramref name="var"/> daneben.</summary>
    private static double Spread(double avg, double var, ulong dice, int round, int k) =>
        System.Math.Max(1, avg + var * (2 * Roll(dice, round, k) - 1) * Roll(dice, round, k + 1));

    public static double BloomHours(ulong dice, int round) => (FruitTrees.FlowerDays + FruitTrees.FlowerVar * (2 * Roll(dice, round, 1) - 1)) * 24;

    public static double FruitHours(FruitVariety v, ulong dice, int round) => Spread(v.FruitDays, v.FruitVar, dice, round, 2) * 24;

    public static double RipeHours(FruitVariety v, ulong dice, int round) => Spread(v.RipeDays, v.RipeVar, dice, round, 4) * 24;

    public static double GrowHours(ulong dice, int step) => (FruitTrees.GrowDays + FruitTrees.GrowVar * (2 * Roll(dice, step, 6) - 1)) * 24;

    public static double ChillNeed(ulong dice) => FruitTrees.ColdHours + FruitTrees.ColdHoursVar * (2 * Roll(dice, 0, 7) - 1);

    /// <summary>Ist dieses Klima die Heimat der Sorte (nicht wärmer als wo sie wild wächst)?</summary>
    private static bool Home(FruitVariety v, double mean) => mean <= v.MaxTemperature + 1;

    /// <summary>Unter dieser Temperatur (strenger Winter) zählt die Stunde als Kälte.</summary>
    public static double ColdBelow(FruitVariety v, double mean) =>
        Home(v, mean) ? System.Math.Max(v.ColdBelow, mean - Climate.SeasonalAmplitude(mean) + 1) : v.ColdBelow;

    /// <summary>Unter dieser Temperatur geht er im Herbst und Winter in die Ruhe.</summary>
    public static double DormantBelow(FruitVariety v, ulong dice, double mean)
    {
        double own = v.EnterDormancy + v.EnterVar * (2 * Roll(dice, 0, 8) - 1);
        return Home(v, mean) ? System.Math.Max(own, mean - Climate.SeasonalAmplitude(mean) * 0.6 - 2) : own;
    }

    /// <summary>Ab dieser Temperatur treibt er im Frühjahr aus.</summary>
    public static double WakeAbove(ulong dice, double mean) => System.Math.Min(19 + 5 * (2 * Roll(dice, 0, 9) - 1), mean + 6);

    /// <summary>Ein ausgewachsener wilder Baum am Anfang: so weit in seinem Jahr, wie es die Jahreszeit sagt.</summary>
    public static FruitState Start(FruitVariety v, ulong dice, double yearFraction, double years, int daysPerYear, bool seasons)
    {
        double at = v.Evergreen ? v.BlossomAt : PlainBlossom;
        var s = new FruitState { Stage = FruitStage.Leaves, Year = (int)System.Math.Floor(years - at) };
        double since = (years - at - s.Year) * daysPerYear * 24;
        double bloom = BloomHours(dice, 0), fruit = FruitHours(v, dice, 0), ripe = RipeHours(v, dice, 0);
        if (since < bloom) (s.Stage, s.Left) = (FruitStage.Blossom, (float)(bloom - since));
        else if (since < bloom + fruit) (s.Stage, s.Left) = (FruitStage.Unripe, (float)(bloom + fruit - since));
        else if (since < bloom + fruit + ripe) (s.Stage, s.Left) = (FruitStage.Ripe, (float)(bloom + fruit + ripe - since));
        return s;
    }

    public static void Step(FruitVariety v, ulong dice, double mean, ref FruitState s, in FruitWeather w, double hours)
    {
        if (s.Stage == FruitStage.Dead) return;
        // Wie in Vintage Story zählt die Wärme des Tages ohne die kalte Nacht, und in der Winterruhe hält er 3 Grad mehr aus
        if (w.Day + (s.Stage == FruitStage.Dormant ? 3 : 0) < v.DieBelow)
        {
            s.Stage = FruitStage.Dead;
            return;
        }
        if (v.Evergreen || !w.Seasons)
        {
            int year = (int)System.Math.Floor(w.Years - (v.Evergreen ? v.BlossomAt : PlainBlossom));
            if (year != s.Year)
            {
                s.Year = year;
                s.Round++;
                (s.Stage, s.Left) = (FruitStage.Blossom, (float)BloomHours(dice, s.Round));
            }
            else Run(v, dice, ref s, hours);
            return;
        }
        if (w.Cold < ColdBelow(v, mean)) s.Chill += (float)hours;
        double f = w.YearFraction;
        if (s.Stage == FruitStage.Dormant)
        {
            // im Frühjahr, sobald es warm genug ist; spätestens zum Sommer
            if (!(f >= 0.1 && f < 0.5 && w.Air >= WakeAbove(dice, mean)) && !(f >= 0.5 && f < 0.6)) return;
            s.Round++;
            if (s.Chill >= ChillNeed(dice)) (s.Stage, s.Left) = (FruitStage.Blossom, (float)BloomHours(dice, s.Round));
            else (s.Stage, s.Left) = (FruitStage.Leaves, 0);
            s.Chill = 0;
        }
        else if ((f >= 0.6 || f < 0.15) && w.Air < DormantBelow(v, dice, mean)) (s.Stage, s.Left) = (FruitStage.Dormant, 0);
        else Run(v, dice, ref s, hours);
    }

    /// <summary>Blüte, junge Früchte und reife Früchte laufen ab.</summary>
    private static void Run(FruitVariety v, ulong dice, ref FruitState s, double hours)
    {
        if (s.Stage is not (FruitStage.Blossom or FruitStage.Unripe or FruitStage.Ripe)) return;
        s.Left -= (float)hours;
        if (s.Left > 0) return;
        if (s.Stage == FruitStage.Blossom) (s.Stage, s.Left) = (FruitStage.Unripe, (float)FruitHours(v, dice, s.Round));
        else if (s.Stage == FruitStage.Unripe) (s.Stage, s.Left) = (FruitStage.Ripe, (float)RipeHours(v, dice, s.Round));
        else (s.Stage, s.Left) = (FruitStage.Leaves, 0);
    }

    /// <summary>
    /// Das Wetter zum Zeitpunkt <paramref name="days"/> (Spieltage seit Weltbeginn) an einer Stelle mit diesem Jahresmittel in Höhe <paramref name="y"/>;
    /// <paramref name="warmer"/> ist, was ein Gewächshaus dazugibt. Kälte zählt immer nach dem strengen Winter, sonst bekäme ein gemäßigter Baum nie genug.
    /// </summary>
    public static FruitWeather Weather(double mean, int y, double days, int daysPerYear, bool seasons, bool harsh, double warmer = 0)
    {
        double f = days % daysPerYear / daysPerYear;
        double hour = (days - System.Math.Floor(days)) * 24, wave = SeasonFrost.WaveAt(f), sun = Climate.DayWave(hour), cooling = Climate.HeightCooling(y);
        double day = mean + (seasons ? SeasonFrost.Offset(mean, wave, harsh) : 0) - cooling + warmer;
        double cold = mean + (seasons ? wave * Climate.SeasonalAmplitude(mean) : 0) - cooling + sun + warmer;
        return new FruitWeather(day + sun, cold, day, f, days / daysPerYear, seasons);
    }

    /// <summary>
    /// Wie das Laub eines Asts aussieht. <paramref name="day"/> ist das Tagesmittel (immergrüne werden in Kälte kahl), <paramref name="picked"/>: an diesem Block ist schon
    /// geerntet, <paramref name="young"/>: noch zu klein zum Blühen.
    /// </summary>
    public static FruitForm Look(FruitVariety v, in FruitState s, double day, bool seasons, bool picked = false, bool young = false)
    {
        if (s.Stage == FruitStage.Dead) return FruitForm.Bare;
        if (s.Stage == FruitStage.Dormant && seasons && !v.Evergreen) return FruitForm.Bare;
        if (v.Evergreen && day < v.LooseLeaves) return FruitForm.Bare;
        if (young) return FruitForm.Leaves;
        return s.Stage switch
        {
            FruitStage.Blossom => FruitForm.Blossom,
            FruitStage.Unripe => FruitForm.Unripe,
            FruitStage.Ripe => picked ? FruitForm.Leaves : FruitForm.Ripe,
            _ => FruitForm.Leaves,
        };
    }
}
