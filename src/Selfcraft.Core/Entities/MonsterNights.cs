using Selfcraft.Core.World;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Welches Monster wo und wann erscheint. Die ersten Nächte gehören dem Schlickgänger und dem Klüftling, danach kommen draußen erst der
/// Dornspucker und dann die Huscher dazu. Tief unter der Erde wohnt der Erzrücken (Tage und Anteile vorläufig, von Claude).
/// </summary>
public static class MonsterNights
{
    /// <summary>So viele Tage nach dem Start (und den Gnadentagen) kommen die ersten Dornspucker und Huscher.</summary>
    public const int SpitterDays = 4, ScurrierDays = 8;

    /// <summary>Anteil an dem, was nachts im Freien erscheint, und Anteil des Erzrückens in der Tiefe.</summary>
    public const double SpitterShare = 0.25, ScurrierShare = 0.15, HulkShare = 0.2;

    /// <summary>Anteil des Klüftlings in Höhlen bei Nacht; der Rest sind Schlickgänger. Am Tag gibt es dort nur Klüftlinge.</summary>
    public const double CrawlerShare = 0.7;

    /// <summary>In dieser Höhe und darunter erscheint der Erzrücken: 40 Blöcke unter dem Meeresspiegel.</summary>
    public const int HulkDepth = WorldConstants.SeaLevel - 40;

    /// <summary>So viele Huscher kommen zusammen.</summary>
    public const int PackSize = 3;

    /// <summary>
    /// Welches Monster an einer dunklen Stelle erscheint; null: keines. <paramref name="sky"/>: Himmelslicht (0 ist unter der Erde),
    /// <paramref name="days"/>: Tage seit dem Ende der Gnadentage, <paramref name="hulkNear"/>: Ein Erzrücken ist schon in der Nähe, es gibt
    /// nie zwei, <paramref name="roll"/>: Wurf von 0 bis 1.
    /// </summary>
    public static EntityKind? Pick(int sky, bool day, int y, double days, bool hulkNear, double roll)
    {
        if (sky == 0)
        {
            if (y <= HulkDepth)
            {
                if (roll < HulkShare) return hulkNear ? EntityKind.Crawler : EntityKind.Hulk;
                roll = (roll - HulkShare) / (1 - HulkShare);
            }
            return day || roll < CrawlerShare ? EntityKind.Crawler : EntityKind.Mudwalker;
        }
        if (day) return null; // am Tag nur in Höhlen: Schlickgänger, Dornspucker und Huscher vergehen im Tageslicht
        if (roll < SpitterShare) return days >= SpitterDays ? EntityKind.Spitter : EntityKind.Mudwalker;
        return roll < SpitterShare + ScurrierShare && days >= ScurrierDays ? EntityKind.Scurrier : EntityKind.Mudwalker;
    }
}
