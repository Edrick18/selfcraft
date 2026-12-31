using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Players;

/// <summary>Ein Abschnitt der Seite „Statistik“: Überschrift und Zeilen aus Name und Wert (deutsch, übersetzt wird beim Zeigen).</summary>
public sealed record RecordPart(string Title, IReadOnlyList<(string Name, string Value)> Rows);

/// <summary>Schreibt einen <see cref="PlayerRecord"/> als Seite. Was noch nie vorkam (keine Tode, nie im Boot), steht nicht da; Epochen stehen alle.</summary>
public static class RecordPage
{
    public static IReadOnlyList<RecordPart> Of(PlayerRecord r, GameCalendar calendar)
    {
        var parts = new List<RecordPart>
        {
            new("Überblick",
            [
                ("Spielzeit", Duration(r.Seconds)), ("Spieltage", $"{r.Days:0.0}"), ("Abgebaute Blöcke", $"{r.Broken:N0}"), ("Gesetzte Blöcke", $"{r.Placed:N0}"),
                ("Hergestellte Dinge", $"{r.Made:N0}"), ("Geerntete Pflanzen", $"{r.Harvested:N0}"), ("Gefangene Fische", $"{r.Fish:N0}"),
            ]),
            new("Epochen", [.. Enum.GetValues<Epoch>().Select(e => (RuinChests.EpochName(e), Reached(r, e, calendar)))]),
        };
        var ways = Enum.GetValues<TravelWay>().Where(w => r.Way(w) >= 1).Select(w => (NameOf(w), Blocks(r.Way(w)))).ToList();
        if (ways.Count > 0) parts.Add(new("Zurückgelegt", ways));
        // Arten, die es heute nicht mehr gibt, bleiben gespeichert, stehen aber nicht da
        var kills = r.Kills.Select(k => (Def: Enum.TryParse<EntityKind>(k.Key, out var kind) ? Creatures.TryGet(kind) : null, k.Value)).Where(k => k.Def is not null)
            .OrderByDescending(k => k.Value).ThenBy(k => k.Def!.Name, StringComparer.Ordinal).ToLookup(k => k.Def!.Category == CreatureCategory.Monster, k => (k.Def!.Name, $"{k.Value:N0}"));
        if (kills[false].Any()) parts.Add(new("Erlegte Tiere", [.. kills[false]]));
        if (kills[true].Any()) parts.Add(new("Erlegte Monster", [.. kills[true]]));
        var deaths = r.Deaths.OrderByDescending(d => d.Value).Select(d => (Vitals.CauseText(Enum.TryParse<DamageCause>(d.Key, out var cause) ? cause : DamageCause.Command), $"{d.Value:N0}")).ToList();
        if (deaths.Count > 0) parts.Add(new("Tode", deaths));
        return parts;
    }

    public static string NameOf(TravelWay way) => way switch
    {
        TravelWay.Walk => "Gegangen",
        TravelWay.Run => "Gerannt",
        TravelWay.Sneak => "Geschlichen",
        TravelWay.Swim => "Geschwommen",
        TravelWay.Boat => "Im Boot",
        TravelWay.Rail => "Auf Schienen",
        TravelWay.Ride => "Geritten",
        _ => "Geflogen",
    };

    private static string Blocks(double way) => $"{System.Math.Floor(way):N0} Blöcke";

    public static string Duration(double seconds)
    {
        long minutes = (long)(seconds / 60);
        return minutes < 60 ? $"{minutes} Min." : $"{minutes / 60:N0} Std. {minutes % 60} Min.";
    }

    private static string Reached(PlayerRecord r, Epoch epoch, GameCalendar calendar)
    {
        if (r.Reached(epoch) is not { } mark) return "noch nicht";
        string day = DayText(mark.Day, calendar);
        return mark.Seconds < 60 ? day : $"{day}, nach {Duration(mark.Seconds)}";
    }

    /// <summary>„3. Mai, Jahr 1“.</summary>
    public static string DayText(double day, GameCalendar calendar)
    {
        var then = new GameCalendar(calendar.DayLengthMinutes, calendar.DaysPerMonth) { TotalDays = day };
        return $"{then.DayOfMonth}. {then.MonthName}, Jahr {then.Year}";
    }
}
