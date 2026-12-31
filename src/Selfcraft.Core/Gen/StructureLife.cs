using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Bewohner der Bauwerke: die Regeln dafür, wer an einer Markierung (<see cref="MarkerKind.Spawn"/>) erscheint. Der Server
/// (<c>GameServer.StructureLife.cs</c>) prüft alle <see cref="CheckTicks"/> Takte, was um jeden Spieler steht, und fragt hier nach; hier gibt es
/// nur Zahlen und reine Funktionen, damit sich alles ohne Welt prüfen lässt. Nichts wird gespeichert: wer erscheint, folgt allein aus Nähe,
/// Licht, Tageszeit und Zufall. Alle Zahlen sind vorläufig, von Claude gesetzt.
/// </summary>
public static class StructureLife
{
    /// <summary>Wie oft ein Spieler geprüft wird: alle vier Sekunden.</summary>
    public const int CheckTicks = 4 * GameServer.TicksPerSecond;

    /// <summary>Eine Markierung zählt nur, wenn sie so weit vom Spieler liegt (nicht vor der Nase, nicht außer Sicht).</summary>
    public const double MinDistance = 16, MaxDistance = 48;

    /// <summary>Höchstens so viele Bewohner (Monster und Raubtiere) im Umkreis von <see cref="CrowdRadius"/> Blöcken um die Markierung.</summary>
    public const int MaxResidents = 2;

    public const double CrowdRadius = 24;

    /// <summary>Wahrscheinlichkeit je Markierung und Prüfung; je Spieler und Prüfung erscheint höchstens einer.</summary>
    public const double Chance = 0.15;

    /// <summary>Bis zu diesem Licht (Himmel oder Feuer, 0 bis 15) ist es dunkel; wo das Feuerlicht heller ist, erscheint niemand.</summary>
    public const int DarkLight = 6;

    /// <summary>Ab diesem Himmelslicht gilt die Markierung als im Freien (wie bei den Schlickgängern, die darunter im Tageslicht zerfallen).</summary>
    public const int OpenSky = 12;

    /// <summary>Bis zu dieser Tageshelligkeit ist es Nacht genug für Schlickgänger (darüber zerfallen sie).</summary>
    public const double NightDaylight = 0.45;

    /// <summary>Wo Wölfe möglich sind, ist es nachts jeder zweite Bewohner.</summary>
    public const double WolfShare = 0.5;

    /// <summary>Vor dem Spieler, in diesem halben Winkel (Grad) zur Blickrichtung, erscheint nichts: man soll es nicht aus dem Nichts auftauchen sehen.</summary>
    public const double FrontHalfAngle = 35;

    private static readonly double FrontCosine = System.Math.Cos(FrontHalfAngle * System.Math.PI / 180);

    /// <summary>Welche Arten ein Bauwerk beherbergt.</summary>
    public readonly record struct Residents(bool Crawlers, bool Mudwalkers, bool Wolves)
    {
        public static Residents None => default;
    }

    /// <summary>
    /// Wer in diesem Bauwerk wohnen kann: im Dunkeln überall Klüftlinge, im Freien nachts Schlickgänger, in Steinzeit- und Kupferbauwerken
    /// auch Wölfe (im Freien); das Hügelgrab hat nur Klüftlinge (erkannt am Namen oder Schlüssel: „Grab“, „barrow“, „tomb“).
    /// </summary>
    public static Residents For(StructureDef def)
    {
        if (IsGrave(def)) return new Residents(Crawlers: true, Mudwalkers: false, Wolves: false);
        return new Residents(Crawlers: true, Mudwalkers: true, Wolves: def.Epoch is Epoch.Stone or Epoch.Copper);
    }

    /// <summary>Ein Grab (Hügelgrab, Grabkammer), kein Graben: am Namen oder Schlüssel erkannt.</summary>
    public static bool IsGrave(StructureDef def)
    {
        string text = (def.Key + " " + def.Name).ToLowerInvariant().Replace("graben", "");
        return text.Contains("grab") || text.Contains("gräb") || text.Contains("barrow") || text.Contains("tomb");
    }

    /// <summary>
    /// Ob in dieser Welt überhaupt Bewohner erscheinen: nicht bei „Monster aus“ und nicht in den Gnadentagen am Anfang
    /// (<paramref name="daysSinceStart"/> gegen <paramref name="graceDays"/>), wie bei allen Monstern.
    /// </summary>
    public static bool Enabled(CreatureHostility hostility, double daysSinceStart, int graceDays) =>
        hostility != CreatureHostility.Off && daysSinceStart >= graceDays;

    /// <summary>Liegt die Markierung im richtigen Abstand zum Spieler?</summary>
    public static bool InRange(double distance) => distance >= MinDistance && distance <= MaxDistance;

    /// <summary>
    /// Liegt die Markierung direkt vor dem Spieler (im Sichtfeld, <see cref="FrontHalfAngle"/> nach beiden Seiten)? Blickrichtung wie im
    /// Spiel: (−sin Gier, −cos Gier). Die Höhe zählt nicht, Wände auch nicht (billig geprüft).
    /// </summary>
    public static bool InFront(Vec3d player, double yaw, double markerX, double markerZ)
    {
        double dx = markerX - player.X, dz = markerZ - player.Z, far = System.Math.Sqrt(dx * dx + dz * dz);
        if (far < 0.01) return true;
        return (-System.Math.Sin(yaw) * dx - System.Math.Cos(yaw) * dz) / far > FrontCosine;
    }

    /// <summary>
    /// Wer an einer Markierung erscheint, oder nichts. <paramref name="sky"/> und <paramref name="block"/> sind Himmels- und Blocklicht (0 bis 15,
    /// die Abfrage des Spiels), <paramref name="daylight"/> die Tageshelligkeit (0 Nacht bis 1 Mittag), <paramref name="roll"/> ein Wurf von 0 bis 1
    /// (nur für die Wahl zwischen Wolf und Schlickgänger).
    /// <list type="bullet">
    /// <item>Feuerlicht über <see cref="DarkLight"/>: niemand. Wo eine Fackel brennt, ist es sicher.</item>
    /// <item>Dunkel (Licht höchstens <see cref="DarkLight"/>): Klüftling, bei Tag wie bei Nacht.</item>
    /// <item>Dämmerig (nicht dunkel, aber nicht im Freien): niemand.</item>
    /// <item>Im Freien: nachts Schlickgänger, in Lagern der Stein- und Kupferzeit auch Wölfe (nachts jeder zweite, bei Tag nur sie); bei Tag sonst niemand.</item>
    /// </list>
    /// </summary>
    public static EntityKind? PickKind(Residents who, int sky, int block, double daylight, double roll)
    {
        if (block > DarkLight) return null;
        if (sky <= DarkLight) return who.Crawlers ? EntityKind.Crawler : null;
        if (sky < OpenSky) return null;
        bool night = daylight <= NightDaylight;
        if (who.Wolves && (!night || roll < WolfShare)) return EntityKind.Wolf;
        return night && who.Mudwalkers ? EntityKind.Mudwalker : null;
    }

    /// <summary>
    /// Ist noch Platz für diesen Bewohner? An der Markierung höchstens <see cref="MaxResidents"/> Bewohner im Umkreis; sonst gelten die
    /// Grenzen der Kreaturen im Spiel (Monster und Raubtiere je Spieler im Umkreis von 96 Blöcken, wie beim gewöhnlichen Erscheinen).
    /// </summary>
    public static bool HasRoom(EntityKind kind, int residentsNearMarker, int monstersAroundPlayer, int huntersAroundPlayer, int mostMonsters = GameServer.MonstersPerPlayer)
    {
        if (residentsNearMarker >= MaxResidents) return false;
        return Creatures.Get(kind).Category == CreatureCategory.Monster
            ? monstersAroundPlayer < mostMonsters
            : huntersAroundPlayer < Hunger.MostHunters;
    }
}
