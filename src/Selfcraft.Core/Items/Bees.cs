using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Getränke, Teil 5: Bienen nach Vintage Story (Wiki „Beekeeping“). In warmen, feuchten Wäldern hängen wilde Bienenstöcke an Stämmen.
/// Ein leerer Bienenkorb in ihrer Nähe bekommt ein Volk, wenn dort genug Blumen stehen; ein bewohnter Korb sammelt Honig, bis er voll
/// ist. Beim Frost ruhen die Bienen, bei strengem Frost fangen sie von vorn an. Reichweite, Blumenzahlen, Tage bis zum Einzug und drei
/// Waben je Korb wie dort; die Zeit bis zum vollen Korb und die Stiche sind vorläufig von Claude.
/// </summary>
public static class Bees
{
    /// <summary>So weit reicht ein Volk: waagrecht und in der Höhe (Blöcke).</summary>
    public const int RangeH = 7, RangeV = 5;

    /// <summary>So viele Blumen braucht ein Volk, und so viele mehr je weiterem Volk in der Nähe.</summary>
    public const int MinFlowers = 5, FlowersPerColony = 3;

    /// <summary>So lange sammelt ein bewohnter Korb, bis er voll ist (Spielstunden ohne Frost).</summary>
    public const double FillHours = 168;

    /// <summary>Bei dieser Lufttemperatur und darunter ruhen die Bienen; bei der zweiten geht das Gesammelte verloren.</summary>
    public const double SleepTemperature = 0, ResetTemperature = -10;

    /// <summary>Waben aus einem vollen Korb und aus einem wilden Stock; so viele der 16 Schilfhalme kommen beim Ernten zurück (Vintage Story: im Mittel 6).</summary>
    public const int CombsPerSkep = 3, CombsPerHive = 3, ReedBackMin = 4, ReedBackMax = 8;

    /// <summary>Gestört stechen die Bienen mit dieser Chance, so viele Lebenspunkte weg.</summary>
    public const double StingChance = 0.5;
    public const float StingDamage = 2;

    /// <summary>
    /// Wer in eine offene Beute greift, zerstört nichts und reizt sie weniger: Chance je Rähmchen oder Wabe bei einem mittleren Volk. Ein schwaches sticht
    /// halb so oft, ein starkes anderthalbmal, ein sehr starkes doppelt so oft; Regen und Nacht machen sie je um die Hälfte gereizter.
    /// </summary>
    public const double TakeStingChance = 0.1, BadMoodFactor = 1.5;

    /// <summary>Chance auf einen Stich beim Griff in einen Stock dieser Stufe (<see cref="Colony.StrengthOf"/>).</summary>
    public static double TakeSting(int strength, bool rain, bool night) =>
        TakeStingChance * System.Math.Clamp(strength, 0, 4) / 2 * (rain ? BadMoodFactor : 1) * (night ? BadMoodFactor : 1);

    public static bool IsSkep(ushort id) => Facings.Base(id) is BlockIds.Skep or BlockIds.SkepBees or BlockIds.SkepFull;

    /// <summary>Lebt hier ein Volk (wilder Stock, bewohnter oder voller Korb, bewohnte Beute)?</summary>
    public static bool IsColony(ushort id) => Facings.Base(id) is BlockIds.WildHive or BlockIds.SkepBees or BlockIds.SkepFull || Hives.IsInhabited(id);

    /// <summary>Was Bienen Nektar gibt: die Blumen der Wiese, dazu Heidekraut und Ginster (auch in Vintage Story Blumen), sonst fände ein Korb in der Heide nichts.</summary>
    public static bool IsFlower(ushort id) =>
        id >= BlockIds.Flower0 && id < BlockIds.Flower0 + BlockIds.FlowerKinds || id is BlockIds.Heather or BlockIds.Broom
        || Content.WildFlowers.Of(id) is { Bees: true }; // Punkt 17

    /// <summary>So viele Blumen braucht ein Volk neben <paramref name="others"/> weiteren.</summary>
    public static int FlowersNeeded(int others) => MinFlowers + FlowersPerColony * System.Math.Max(0, others);

    /// <summary>So viele Tage dauert es, bis ein Volk in den leeren Korb zieht (Wiki: 10 − (F − 6 − 3X)/2, mindestens einer).</summary>
    public static double SwarmDays(int flowers, int others) =>
        System.Math.Max(1, 10 - System.Math.Clamp(flowers - 6 - FlowersPerColony * System.Math.Max(0, others), 0, 20) / 2.0);

    /// <summary>Zählt die Blumen und Völker rings um <paramref name="at"/> (ohne den Block selbst).</summary>
    public static (int Flowers, int Colonies) Around(Func<int, int, int, ushort> block, Math.BlockPos at)
    {
        int flowers = 0, colonies = 0;
        for (int dy = -RangeV; dy <= RangeV; dy++)
        for (int dz = -RangeH; dz <= RangeH; dz++)
        for (int dx = -RangeH; dx <= RangeH; dx++)
        {
            if (dx == 0 && dy == 0 && dz == 0) continue;
            ushort id = block(at.X + dx, at.Y + dy, at.Z + dz);
            if (IsFlower(id)) flowers++;
            else if (IsColony(id)) colonies++;
        }
        return (flowers, colonies);
    }
}
