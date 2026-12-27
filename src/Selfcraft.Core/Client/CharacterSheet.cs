using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;

namespace Selfcraft.Core.Client;

/// <summary>Eine Zeile der Körperwerte: Name und Wert, beide deutsch.</summary>
public readonly record struct SheetRow(string Name, string Value);

/// <summary>
/// Die Körperwerte im Charakterfenster (Taste C) nach dem Vorbild von Vintage Story. Hier steht nur, was im Spiel wirklich wirkt: Leben, Sättigung,
/// Körperwärme und die fünf Nährstoffgruppen vom Server, Wundheilung und Hunger als Faktor, mit dem der Server rechnet, und was die Rüstung am
/// Tempo und am Zielen nimmt. Ohne Godot, damit es sich testen lässt.
/// </summary>
public static class CharacterSheet
{
    /// <summary>Solange noch nichts vom Server da ist.</summary>
    public const string Unknown = "–";

    /// <summary>Die Gruppen in der Reihenfolge, in der sie im Fenster stehen (wie in Vintage Story).</summary>
    public static readonly FoodGroup[] Groups = [FoodGroup.Fruit, FoodGroup.Vegetable, FoodGroup.Grain, FoodGroup.Protein, FoodGroup.Dairy];

    public static string Percent(double factor) => $"{System.Math.Round(factor * 100) + 0.0:0} %";

    /// <summary>So schnell geht man noch, 1 = ohne Rüstung. Dieselbe Grenze wie in <see cref="Physics.PlayerBody"/>: höchstens halb so schnell.</summary>
    public static double WalkFactor(Burden armor) => 1 - System.Math.Clamp(armor.Walk, 0, 0.5);

    /// <summary>Der Zuschlag aufs Zielen, der nach der Rüstung bleibt (<see cref="Aiming.Best"/>).</summary>
    public static double AimFactor(Burden armor) => System.Math.Max(0, 1 - armor.Aim);

    /// <summary>So schnell geht das Fadenkreuz beim Spannen noch zusammen (<see cref="Aiming.Of"/>).</summary>
    public static double AimSpeedFactor(Burden armor) => System.Math.Max(0, 1 - armor.AimPace);

    /// <summary>
    /// So viel länger hält man in dieser Rüstung beim Verbinden, 1 = ohne Rüstung (<see cref="Healing.UseSeconds"/>). Gerechnet mit dem mittleren
    /// Heilmittel wie im Lexikon; bei schnelleren wirkt die Rüstung etwas stärker, bei langsameren schwächer.
    /// </summary>
    public static double BandageFactor(Burden armor)
    {
        var all = ItemRegistry.All.Where(d => d.Heal is not null).OrderBy(d => d.Heal!.UseSeconds).ToList();
        var usual = all[all.Count / 2].Heal!;
        return Healing.UseSeconds(usual, armor.Heal) / Healing.UseSeconds(usual);
    }

    /// <summary>Von welcher bis zu welcher Temperatur man sich mit dem, was man trägt, wohlfühlt.</summary>
    public static string ComfortText((double Min, double Max)? comfort) =>
        comfort is { } c ? $"{System.Math.Round(c.Min) + 0.0:0} bis {System.Math.Round(c.Max) + 0.0:0} °C".Replace('-', '−') : Unknown;

    /// <param name="walk">Faktor der Figurenklasse aufs Lauftempo (Content/Classes).</param>
    public static SheetRow[] Body(PlayerStatsMsg? st, Burden armor, (double Min, double Max)? comfort = null, double walk = 1) =>
    [
        new("Leben", st is null ? Unknown : $"{st.Health:0.0} / {st.MaxHealth:0.0}"),
        new("Sättigung", st is null ? Unknown : $"{st.Satiety:0} / {Vitals.MaxSatiety:0}"),
        new("Körpertemperatur", st is null ? Unknown : $"{st.BodyTemperature:0.0} °C"),
        new("Nässe", st is null ? Unknown : WetRules.Word(st.Wetness)),
        new("Wohlfühlbereich", ComfortText(comfort)),
        new("Lauftempo", Percent(WalkFactor(armor) * walk * (1 - Vitals.TemperatureSlowdown(st?.BodyTemperature ?? Vitals.NormalBodyTemperature).Walk))),
        new("Wundheilung", st is null ? Unknown : Percent(st.Healing)),
        new("Verbandsdauer", Percent(BandageFactor(armor))),
        new("Hungerrate", st is null ? Unknown : Percent(st.HungerRate)),
    ];

    /// <summary>Bogen, Armbrust und Wurfspeer; Schusswaffen streuen für sich, die Rüstung ändert daran nichts.</summary>
    public static SheetRow[] Ranged(Burden armor) =>
    [
        new("Treffsicherheit", Percent(AimFactor(armor))),
        new("Zieltempo", Percent(AimSpeedFactor(armor))),
    ];

    /// <summary>Wie voll diese Gruppe ist, 0 bis 1.</summary>
    public static float Nutrient(PlayerStatsMsg? st, FoodGroup group) =>
        st is null || (int)group >= st.Nutrients.Length ? 0 : System.Math.Clamp(st.Nutrients[(int)group] / Vitals.MaxNutrient, 0, 1);

    /// <summary>
    /// Wie oft es an einem Ort regnet oder schneit, nach dem Klima seiner Säule (0 trocken bis 1 nass). Nach <see cref="Weather.Threshold"/> ist das
    /// zwischen rund 12 % und 37 % der Zeit.
    /// </summary>
    public static string RainWord(double rain01) => rain01 switch
    {
        < 0.15 => "sehr selten",
        < 0.4 => "selten",
        < 0.65 => "gelegentlich",
        < 0.85 => "häufig",
        _ => "sehr häufig",
    };

    /// <summary>Unter den Werten: Datum, Lufttemperatur draußen und wie oft es hier regnet. Was noch nicht bekannt ist, fehlt.</summary>
    public static string[] Footer(GameCalendar cal, PlayerStatsMsg? st, double? rain01)
    {
        var parts = new List<string> { $"{cal.DayOfMonth}. {cal.MonthName}, Jahr {cal.Year}" };
        if (st is not null) parts.Add($"Außen {System.Math.Round(st.Outside) + 0.0:0} °C".Replace('-', '−'));
        if (rain01 is { } rain) parts.Add($"Regen: {RainWord(rain)}");
        return [.. parts];
    }
}
