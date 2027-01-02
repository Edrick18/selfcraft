using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Zeichen vor einem Eintrag der Info-Tafel (gemalt in Painting/BoardSigns.cs); <see cref="None"/> heißt ohne Zeichen.</summary>
public enum BoardSign : byte
{
    None, Date, Clock, Spring, Summer, Autumn, Winter, Outdoors, Room, Cellar, Greenhouse, Thermometer,
    Clear, Cloudy, Rain, Snow, Storm, Wind, Felt, Body, Drunk, Refreshed, Hail, Haze, Fog, Sandstorm, Washed,
}

/// <summary>Ein Zeichen mit kurzem deutschem Text.</summary>
public readonly record struct BoardItem(BoardSign Sign, string Text);

/// <summary>
/// Was auf der Info-Tafel steht: Datum, Uhrzeit und Jahreszeit, drinnen oder draußen, die Luft, Wetter und Wind, und was der Körper davon merkt.
/// Gerechnet wird nichts neu: Temperaturen und Raum kommen vom Server (<see cref="PlayerStatsMsg"/>), Wetter und Wind hat das Spiel schon.
/// </summary>
public static class InfoBoard
{
    /// <summary>Ab so viel Niederschlag steht Regen oder Schnee da.</summary>
    private const float Wet = 0.05f;

    /// <summary>Ab so viel Grad Unterschied zwischen drinnen und draußen steht da, wodurch der Raum am meisten Wärme verliert.</summary>
    private const double LossFrom = 2;

    /// <summary>Ab hier beginnt je eine Windstärke: leichter, mäßiger, starker Wind, Sturm.</summary>
    private static readonly double[] WindSteps = [Winds.Calm, 0.7, 1.15, 1.55];

    private static readonly string[] WindNames = ["windstill", "leichter Wind", "mäßiger Wind", "starker Wind", "Sturm"];

    /// <summary>So weit muss der Wind über eine Grenze hinaus, ehe sich das Wort ändert; sonst flackerte es mit den Böen.</summary>
    private const double WindSlack = 0.06;

    /// <summary>Stufe des Winds von 0 (Flaute) bis 4; <paramref name="last"/> ist die zuletzt gezeigte, −1 für keine.</summary>
    public static int WindLevel(double strength, int last = -1)
    {
        static int At(double s) => WindSteps.Count(step => s >= step);
        if (last < 0) return At(strength);
        if (At(strength - WindSlack) > last) return At(strength - WindSlack);
        if (At(strength + WindSlack) < last) return At(strength + WindSlack);
        return last;
    }

    public static string WindName(int level) => WindNames[System.Math.Clamp(level, 0, WindNames.Length - 1)];

    public static BoardItem Sky(WeatherState w) =>
        w.Hailing ? new(BoardSign.Hail, "Hagel")
        : w.Thunder && w.Precipitation > Wet ? new(BoardSign.Storm, "Gewitter")
        : w.Precipitation > Wet ? w.Snow ? new(BoardSign.Snow, "Schneefall") : new(BoardSign.Rain, "Regen")
        : w.Sandstorm ? new(BoardSign.Sandstorm, "Sandsturm")
        : w.Foggy ? new(BoardSign.Fog, "Nebel")
        : w.Overcast > 0.5f ? new(BoardSign.Cloudy, "Bewölkt")
        : w.Haze >= Weather.HazeFrom ? new(BoardSign.Haze, "Dunst")
        : new(BoardSign.Clear, "Klar");

    private static BoardItem Place(RoomKind place) => place switch
    {
        RoomKind.Room => new(BoardSign.Room, "Raum"),
        RoomKind.Cellar => new(BoardSign.Cellar, "Keller"),
        RoomKind.Greenhouse => new(BoardSign.Greenhouse, "Gewächshaus"),
        _ => new(BoardSign.Outdoors, "Draußen"),
    };

    private static BoardSign SeasonSign(Season s) => s switch
    {
        Season.Spring => BoardSign.Spring,
        Season.Summer => BoardSign.Summer,
        Season.Autumn => BoardSign.Autumn,
        _ => BoardSign.Winter,
    };

    /// <summary>Ganze Grad, mit richtigem Minuszeichen und ohne „−0“.</summary>
    private static string Whole(double t) => $"{System.Math.Round(t) + 0.0:0}".Replace('-', '−');

    /// <summary>Was der Körper von Kälte oder Hitze merkt, leer, solange nichts: je nach Stufe der Unterkühlung oder des Hitzschlags.</summary>
    public static string BodyState(PlayerStatsMsg st, WorldSettings rules)
    {
        float body = st.BodyTemperature;
        double comfort = Vitals.ComfortMinFor(rules);
        bool cooling = st.Felt < comfort - Vitals.HarmBeyond, heating = st.Felt > Vitals.ComfortMax + Vitals.HarmBeyond;
        if (body < Vitals.NormalBodyTemperature - 0.05f)
            return st.Felt >= comfort ? "wärmt sich" : Vitals.ColdStage(body) switch { 0 => "kühlt aus", 1 => "friert", 2 => "unterkühlt", 3 => "stark unterkühlt", _ => "lebensgefährlich unterkühlt" };
        if (body > Vitals.NormalBodyTemperature + 0.05f)
            return st.Felt <= Vitals.ComfortMax ? "kühlt ab" : Vitals.HeatStage(body) switch { 0 => "wird heiß", 1 => "schwitzt", 2 => "überhitzt", 3 => "stark überhitzt", _ => "Hitzschlag" };
        return cooling ? "kühlt aus" : heating ? "wird heiß" : "";
    }

    /// <summary>Wie berauscht man ist (Getränke, Teil 2), leer, wenn nüchtern.</summary>
    public static string DrunkWord(float drunk) => drunk < 0.01f ? "" : drunk < 0.3f ? "angeheitert" : drunk < 0.65f ? "beschwipst" : "betrunken";

    /// <summary>Die Zeilen von oben nach unten. Ohne <paramref name="st"/> (noch nichts vom Server) fehlt, was den Spieler selbst betrifft.</summary>
    /// <param name="wind">Stufe des Winds (<see cref="WindLevel"/>).</param>
    public static List<BoardItem[]> Rows(GameCalendar cal, PlayerStatsMsg? st, WorldSettings rules, WeatherState weather, int wind)
    {
        List<BoardItem[]> rows =
        [
            [new(BoardSign.Date, $"{cal.DayOfMonth}. {cal.MonthName}, Jahr {cal.Year}")],
            [new(BoardSign.Clock, cal.ClockText), new(SeasonSign(cal.Season), GameCalendar.SeasonName(cal.Season))],
        ];
        if (st is not null)
        {
            rows.Add([Place(st.Place)]);
            var outside = new BoardItem(BoardSign.Thermometer, $"Außen {Whole(st.Outside)} °C");
            rows.Add(st.Place == RoomKind.Outdoors ? [outside] : [outside, new(BoardSign.None, $"Innen {Whole(st.Inside)} °C")]);
            // wodurch der Raum am meisten Wärme verliert, solange drinnen andere Luft ist als draußen
            if (st.Place != RoomKind.Outdoors && st.Loss != Content.HeatLoss.None && System.Math.Abs(st.Inside - st.Outside) >= LossFrom)
                rows.Add([new(BoardSign.None, $"Größter Verlust: {Content.EpochWindows.LossName(st.Loss)} ({st.LossShare * 100:0} %)")]);
        }
        rows.Add([Sky(weather), new(BoardSign.Wind, WindName(wind))]);
        if (st is null) return rows;

        // Gefühlt nur, wenn es etwas Neues sagt: weder die Zahl, die schon dasteht, noch die Luft, mit der der Körper rechnet
        string body = BodyState(st, rules), felt = Whole(st.Felt);
        if (body.Length > 0 || felt != Whole(st.Place == RoomKind.Outdoors ? st.Outside : st.Inside) && felt != Whole(st.Temperature))
            rows.Add([new(BoardSign.Felt, $"Gefühlt {felt} °C")]);
        if (body.Length > 0) rows.Add([new(BoardSign.Body, $"Körper {st.BodyTemperature:0.0} °C ({body})")]);

        List<BoardItem> state = [];
        if (DrunkWord(st.Drunk) is { Length: > 0 } drunk) state.Add(new(BoardSign.Drunk, drunk));
        if (st.Refreshed > 0) state.Add(new(BoardSign.Refreshed, "erfrischt"));
        if (st.Washed > 0) state.Add(new(BoardSign.Washed, "frisch gewaschen"));
        if (state.Count > 0) rows.Add([.. state]);
        return rows;
    }
}
