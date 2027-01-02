using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Die drei Nährstoffe im Acker, wie in Vintage Story.</summary>
public enum Nutrient : byte
{
    Nitrogen,
    Phosphorus,
    Potassium,
}

/// <summary>Nährstoffe eines Ackers, je 0 bis <see cref="Nutrients.MaxOf"/>.</summary>
public readonly record struct SoilNutrients(double N, double P, double K)
{
    public double this[Nutrient n] => n switch
    {
        Nutrient.Nitrogen => N,
        Nutrient.Phosphorus => P,
        _ => K,
    };

    public SoilNutrients With(Nutrient n, double value) => n switch
    {
        Nutrient.Nitrogen => this with { N = value },
        Nutrient.Phosphorus => this with { P = value },
        _ => this with { K = value },
    };
}

/// <summary>
/// Regeln der Nährstoffe wie in Vintage Story (BEFarmland): Ein frischer Acker hat bei allen drei Werten die Fruchtbarkeit seines
/// Bodens, das ist sein natürliches Niveau (5, 25, 50, 65 oder 80). Je Schritt (<see cref="Farming.StepHours"/> Spielstunden)
/// erholt er sich um <see cref="RecoveryPerStep"/> bis dorthin; den Nährstoff der Pflanze darauf nur zu einem Drittel, unter
/// einer reifen Pflanze und bei Frost gar nicht. Jede Wachstumsstufe zehrt vom Hauptnährstoff der Pflanze.
/// Mittel wirken langsam: Sie kommen erst in einen Vorrat (bis <see cref="MaxPending"/>), aus dem je Schritt
/// <see cref="ReleasePerStep"/> in den Boden geht; ist er leer, sinkt, was über dem Niveau liegt, um <see cref="FadePerStep"/>.
/// </summary>
public static class Nutrients
{
    public const int Count = 3;
    public const double Max = 100;

    /// <summary>So viel trägt Pflanzerde höchstens (Vorgabe des Nutzers: 150 % von selbst, mit Dünger bis 200 %).</summary>
    public const double MadeMax = 200;

    /// <summary>Höchster Wert je Nährstoff auf diesem Acker.</summary>
    public static double MaxOf(ushort farmlandId) => farmlandId == BlockIds.PlantingField ? MadeMax : Max;

    public const double RecoveryPerStep = 0.25;
    public const double ReleasePerStep = 0.25;
    public const double FadePerStep = 0.05;
    public const double MaxPending = 150;

    /// <summary>Pottasche hebt das natürliche Kalium eines Ackers einmalig um so viel.</summary>
    public const double PotashNaturalBonus = 15;

    public static readonly string[] Names = ["Stickstoff", "Phosphor", "Kalium"];
    public static readonly string[] Letters = ["N", "P", "K"];
    public static IReadOnlyList<Nutrient> All { get; } = [Nutrient.Nitrogen, Nutrient.Phosphorus, Nutrient.Potassium];

    /// <summary>Natürliches Niveau eines Ackers: seine Fruchtbarkeit in Prozent (5, 25, 50, 65 oder 80, Pflanzerde 150). Unter Beerensträuchern gilt es für jeden Boden, in dem etwas wurzelt.</summary>
    public static double Natural(ushort farmlandId) => Soil.GroundTier(farmlandId) is var tier and >= 0 ? Soil.Percent(tier) : Soil.Fertility(farmlandId) * 100;

    /// <summary>Frisch gehackter Acker: alle drei auf dem natürlichen Niveau.</summary>
    public static SoilNutrients Fresh(ushort farmlandId)
    {
        double v = Natural(farmlandId);
        return new SoilNutrients(v, v, v);
    }

    /// <summary>
    /// Ein Schritt Erholung bis zum natürlichen Niveau (<paramref name="natural"/>, je Nährstoff). <paramref name="growing"/> ist
    /// der Hauptnährstoff einer unreifen Pflanze darauf, oder null; unter einer reifen Pflanze erholt sich nichts.
    /// </summary>
    public static SoilNutrients RecoverStep(SoilNutrients s, SoilNutrients natural, Nutrient? growing, bool ripe)
    {
        if (ripe) return s;
        foreach (var n in All)
        {
            double rate = n == growing ? RecoveryPerStep / 3 : RecoveryPerStep;
            if (s[n] < natural[n]) s = s.With(n, System.Math.Min(natural[n], s[n] + rate));
        }
        return s;
    }

    /// <summary>
    /// Ein Schritt der Mittel: aus dem Vorrat <paramref name="pending"/> gehen je Nährstoff bis <see cref="ReleasePerStep"/> in den
    /// Boden (höchstens bis <paramref name="max"/>); ist der Vorrat leer, sinkt, was über dem natürlichen Niveau liegt.
    /// </summary>
    public static (SoilNutrients Soil, SoilNutrients Pending) ReleaseStep(SoilNutrients s, SoilNutrients pending, SoilNutrients natural, double max = Max)
    {
        foreach (var n in All)
        {
            if (pending[n] > 0)
            {
                double take = System.Math.Min(ReleasePerStep, pending[n]);
                pending = pending.With(n, pending[n] - take);
                s = s.With(n, System.Math.Min(max, s[n] + take));
            }
            else if (s[n] > natural[n]) s = s.With(n, System.Math.Max(natural[n], s[n] - FadePerStep));
        }
        return (s, pending);
    }

    /// <summary>Eine Wachstumsstufe zehrt so viel vom Hauptnährstoff.</summary>
    public static SoilNutrients Consume(SoilNutrients s, Nutrient main, double amount) => s.With(main, System.Math.Max(0, s[main] - amount));

    /// <summary>
    /// Was ein Mittel auf dem Acker auffüllt, oder null, wenn der Gegenstand kein Mittel ist. Vintage Story: Knochenmehl
    /// N 3 P 30, Salpeter N 13 K 44, Pottasche K 60, Kompost N 40 P 8 K 8. Mist, Holzasche, Phosphorit und Thomasmehl gibt es dort nicht (vorläufig);
    /// das Thomasmehl aus der Schlacke liegt zwischen Knochenmehl und Phosphorit.
    /// </summary>
    public static (Nutrient Nutrient, double Amount)[]? Effect(ushort itemId) => itemId switch
    {
        ItemIds.BoneMeal => [(Nutrient.Nitrogen, 3), (Nutrient.Phosphorus, 30)],
        ItemIds.Saltpeter => [(Nutrient.Nitrogen, 13), (Nutrient.Potassium, 44)],
        ItemIds.Potash => [(Nutrient.Potassium, 60)],
        ItemIds.Fertilizer => [(Nutrient.Nitrogen, 40), (Nutrient.Phosphorus, 8), (Nutrient.Potassium, 8)],
        ItemIds.Manure => [(Nutrient.Nitrogen, 20)],
        ItemIds.WoodAsh => [(Nutrient.Potassium, 20)],
        ItemIds.Phosphorite => [(Nutrient.Phosphorus, 50)],
        ItemIds.ThomasMeal => [(Nutrient.Phosphorus, 40)],
        ItemIds.Compost => [(Nutrient.Nitrogen, 40), (Nutrient.Phosphorus, 8), (Nutrient.Potassium, 8)],
        BlockIds.Kelp or BlockIds.Bladderwrack or BlockIds.SugarKelp or BlockIds.ThongWeed or BlockIds.Sargassum => [(Nutrient.Nitrogen, WaterlifeItems.KelpNitrogen), (Nutrient.Potassium, WaterlifeItems.KelpPotassium)],
        BlockIds.Duckweed or BlockIds.WaterSoldier => [(Nutrient.Nitrogen, WaterlifeItems.PondNitrogen)],
        Content.PantryIds.Grounds => [(Nutrient.Nitrogen, 6), (Nutrient.Potassium, 2)], // Paket Pantry: Kaffeesatz (vorläufig)
        _ => null,
    };

    public static bool IsFertilizer(ushort itemId) => Effect(itemId) is not null;

    /// <summary>Mittel in den Vorrat, höchstens bis <see cref="MaxPending"/>. Null, wenn es nichts ändern würde (Vorrat voll).</summary>
    public static SoilNutrients? Apply(SoilNutrients pending, ushort itemId)
    {
        if (Effect(itemId) is not { } effect) return null;
        bool any = false;
        foreach (var (n, amount) in effect)
        {
            if (pending[n] >= MaxPending) continue;
            pending = pending.With(n, System.Math.Min(MaxPending, pending[n] + amount));
            any = true;
        }
        return any ? pending : null;
    }

    /// <summary>Was das Mittel auffüllt, etwa „Phosphor +30“ oder „Stickstoff +40, Phosphor +8, Kalium +8“; leer, wenn keins.</summary>
    public static string EffectText(ushort itemId)
    {
        if (Effect(itemId) is not { } effect) return "";
        if (effect.Length == Count && effect.All(e => e.Amount == effect[0].Amount))
            return $"{string.Join(", ", Names)} je +{effect[0].Amount:0}";
        return string.Join(", ", effect.Select(e => $"{Names[(int)e.Nutrient]} +{e.Amount:0}"))
            + (itemId == ItemIds.Potash ? $", einmal je Acker natürliches Kalium +{PotashNaturalBonus:0}" : "");
    }

    /// <summary>Kurz für die Anzeige, etwa „N 40 · P 50 · K 50“.</summary>
    public static string ShortText(SoilNutrients s) =>
        string.Join(" · ", All.Select(n => $"{Letters[(int)n]} {s[n]:0}"));
}
