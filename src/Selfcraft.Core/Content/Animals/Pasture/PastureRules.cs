using Selfcraft.Core.Entities;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Animals;

/// <summary>
/// Was Draht- und Weidezäune tun, in Zahlen (alle vorläufig, Entwurf von Claude). Das Verhalten der Tiere steht in GameServer.Pasture.cs.
///
/// <para><b>Spannung:</b> Ein Weidezaungerät versorgt alle Litze, die an ihm zusammenhängt, auch über geschlossene Torgriffe. Je länger der Zaun und je mehr
/// Gras an der Litze, desto weniger bleibt (<see cref="KiloVolts"/>); unter <see cref="HoldVolts"/> hält er keine Tiere mehr.</para>
///
/// <para><b>Lernen:</b> Jeder Schlag bleibt einem Tier im Gedächtnis. Ab <see cref="Respect"/> hält es Abstand, auch wenn der Strom ausfällt; nach ein paar
/// Berührungen ohne Schlag oder nach vielen Tagen vergisst es das.</para>
/// </summary>
public static class PastureRules
{
    // ---------------- Strom ----------------

    /// <summary>So viel steht gleich am Gerät an, und ab so viel hält die Litze Tiere (Kilovolt).</summary>
    public const double FullVolts = 8, HoldVolts = 2.8;

    /// <summary>Bei so vielen Feldern Litze bleibt ohne Bewuchs die Hälfte, und weiter als so viele versorgt ein Gerät nicht.</summary>
    public const int HalfLength = 450, MostFields = 640;

    /// <summary>So viel zehrt jedes Feld, an dem Gras oder Laub die Litze berührt (Anteil an der vollen Spannung), bei Regen das Doppelte.</summary>
    public const double Leak = 0.012, WetLeak = 2;

    /// <summary>Auf nassem Boden trifft der Schlag so viel stärker.</summary>
    public const double WetShock = 1.25;

    /// <summary>Verbrauch des Geräts am Netz oder Akku (Watt): weniger als eine Lampe.</summary>
    public const double Watts = 2;

    /// <summary>Solargerät: So viele Spielstunden läuft es aus seinem eigenen Akku, und so viele Stunden volle Sonne füllen ihn ganz.</summary>
    public const double SolarHours = 66, SunHours = 9;

    /// <summary>So viele Sekunden liegen zwischen zwei Impulsen; so oft tickt das Gerät.</summary>
    public const double Pulse = 1.3;

    /// <summary>Spannung auf der Litze (Kilovolt) bei so vielen Feldern, von denen so viele zugewachsen sind.</summary>
    public static double KiloVolts(int fields, int grown, bool wet) => fields == 0 ? FullVolts : FullVolts / (1 + fields / (double)HalfLength + grown * Leak * (wet ? WetLeak : 1));

    /// <summary>Gibt ein Gerät daneben diesem Block Strom? Nur der Litze, nicht dem Torgriff.</summary>
    public static bool Feeds(ushort id, int dir) => dir is 0 or 1 or 4 or 5 && PastureIds.IsFence(id) && PastureIds.HasStrand(id);

    /// <summary>Berührt dieser Nachbar die Litze? Hohes Gras, Kraut, Feldfrüchte und Laub, nicht die kurze Grasnarbe.</summary>
    public static bool Touches(ushort id) => id != BlockIds.Air && BlockRegistry.Get(id) is { } def
        && (def.Render == RenderKind.Plant && !DeadWood.Is(id) || def.Material == BlockMaterial.Leaves);

    // ---------------- Tiere ----------------

    /// <summary>Ein Schlag kostet ein Tier so viel Leben, aber nie das letzte; danach flieht es so lange (Sekunden), und erst nach der Pause trifft der nächste.</summary>
    public const float ShockDamage = 0.5f, LeaveHealth = 1;
    public const double ShockFlees = 2.4, ShockPause = 1.2;

    /// <summary>So viel lernt es je Schlag (höchstens 1), so viel verlernt es je Berührung ohne Schlag, und in so vielen Tagen vergisst es alles.</summary>
    public const double LessonPerShock = 0.5, LessonPerTouch = 0.25, LessonDays = 12;

    /// <summary>Ab so viel Erfahrung hält es Abstand von jeder Litze; so weit (Blöcke).</summary>
    public const double Respect = 0.4, Distance = 1.1;

    /// <summary>So oft je Sekunde prüft ein Tier, das Abstand hält und doch hinüber will, ob der Zaun noch beißt.</summary>
    public const double ProbesPerSecond = 0.02;

    /// <summary>Was ein Tier jetzt noch weiß, wenn es an dem Tag so viel wusste.</summary>
    public static double Remembers(double lesson, double days) => System.Math.Max(0, lesson - System.Math.Max(0, days) / LessonDays);

    /// <summary>Dicke Wolle schützt: Ein Schaf spürt vom Schlag nur so viel.</summary>
    public const double Wool = 0.6;

    /// <summary>Stacheldraht: So viel kostet ein Kratzer, und so lange kratzt er danach nicht wieder (Sekunden).</summary>
    public const float BarbDamage = 1;
    public const double BarbPause = 3;

    /// <summary>Ein Raubtier, das sich am Stacheldraht gekratzt hat, lässt so lange davon ab (Sekunden); mit dieser Wahrscheinlichkeit zwängt es sich stattdessen hindurch.</summary>
    public const double BarbLeast = 20, BarbMost = 40, BarbThrough = 1.0 / 6, BarbSqueeze = 6;

    /// <summary>Kleine Tiere schlüpfen zwischen Spanndrähten und Stacheldrähten hindurch: Huhn, Hase, Fuchs, Hund, der dünne Reiher.</summary>
    public static bool IsSmall(EntityKind kind, double halfWidth, double height) =>
        kind == EntityKind.Heron || Creatures.Get(kind).Category != CreatureCategory.Monster && halfWidth <= 0.27 && height <= 0.79;

    /// <summary>Noch kleinere laufen unter der untersten Litze durch: Hase, Katze, Maus, Ente. Huhn und Fuchs stoßen schon daran.</summary>
    public static bool RunsUnder(EntityKind kind, double halfWidth, double height) => IsSmall(kind, halfWidth, height) && height <= 0.5;

    /// <summary>Raubtiere kommen zwischen glatten Spanndrähten hindurch, außer dem Bären.</summary>
    public static bool Squeezes(EntityKind kind, double halfWidth) => (Creatures.Get(kind).Category == CreatureCategory.Predator || kind == EntityKind.Dog) && halfWidth <= 0.42;

    // ---------------- Blick und Geschosse ----------------

    /// <summary>Nur ein paar Drähte: Man sieht, hört und schießt hindurch. Maschendraht nicht, seine Maschen fangen Pfeile und Kugeln.</summary>
    public static bool IsSparse(ushort id) => PastureIds.IsWired(id) && PastureIds.WireOf(id) != WireKind.Mesh;

    /// <summary>Hält der Block einen Pfeil, eine Kugel oder die Spucke eines Monsters auf?</summary>
    public static bool StopsShots(ushort id) => BlockRegistry.IsSolid(id) && !IsSparse(id);

    // ---------------- Menschen ----------------

    /// <summary>Litze unter Strom und Stacheldraht: höchstens ein halber Punkt, nie das letzte Leben, und danach eine Weile nichts (Sekunden).</summary>
    public const float PlayerDamage = 0.5f;
    public const double PlayerPause = 1.5;

    /// <summary>So hoch (Blöcke) hält die Litze einen Spieler auf; mit einem Sprung kommt er hinüber.</summary>
    public const double StrandReach = 1.05;

    // ---------------- Anzeige ----------------

    /// <summary>Was ein Rechtsklick mit diesem Gegenstand hier tut, sonst null.</summary>
    public static string? Job(ushort block, ushort held, bool sneak) => block switch
    {
        _ when PastureIds.IsDevice(block) => sneak ? "aus und ein" : "ablesen",
        _ when HangsSign(block, held) => "Schild anhängen",
        _ when PastureIds.IsGate(block) && PastureIds.HasStrand(block) => World.Gates.IsOpen(block) ? "einhängen" : "aushängen",
        _ => null,
    };

    /// <summary>Hängt dieser Gegenstand als Warnschild an diesen Zaun?</summary>
    public static bool HangsSign(ushort block, ushort held) => held == PastureIds.Sign && PastureIds.IsFence(block) && PastureIds.HasStrand(block) && !PastureIds.IsSigned(block);

    public static string Volts(double kv) => $"{kv:0.0} kV";

    /// <summary>Die Antwort auf den Rechtsklick; <paramref name="store"/> ist der Stand des eigenen Akkus oder leer.</summary>
    public static string Report(double kv, int fields, int grown, bool wet, string store = "")
    {
        if (fields == 0) return $"Keine Litze am Gerät.{store}";
        string more = store;
        if (wet && grown > 0) more = $" Der Regen verdoppelt den Verlust.{more}";
        if (kv < HoldVolts) more = $" Zu schwach, um Tiere zu halten.{more}";
        return $"{Volts(kv)}. Länge der Litze: {fields}, davon zugewachsen: {grown}.{more}";
    }
}
