using Selfcraft.Core.Entities;
using Selfcraft.Core.Time;

namespace Selfcraft.Core.Audio;

/// <summary>Die Stücke, benannt nach der Lage, zu der sie gehören; so heißen auch die Dateien in <c>music/</c>.</summary>
public enum Tune : byte { Morning, Noon, Evening, Night, Rain, Journey, Cave, Halls, Deep }

/// <summary>
/// Musik: welches Stück zur Lage passt, wie laut es ist und was es vertreibt. Reine Regeln über Kalender, Wetter und Umgebung; wann etwas erklingt,
/// führt <see cref="Conductor"/>. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class Music
{
    /// <summary>
    /// So laut ist jede Datei über das ganze Stück, und so laut kommt sie bei vollen Reglern an: LUFS nach BS.1770 mit beiden Spuren zusammen. In der
    /// Zählweise von <see cref="Sounds.Level"/> (Stereo wie Mono) sind beide Werte 3 niedriger: Die Musik liegt unter den eigenen Schritten.
    /// </summary>
    public const float Raw = -20, Level = -32;

    /// <summary>Lautstärke des Abspielers in dB; <paramref name="part"/> 1 ist voll, beim Ausblenden geht es gegen 0.</summary>
    public static float Db(double part) => part <= 0.01 ? -80 : Level - Raw + 2 * (float)Loudness.ToDb(part);

    public static string File(Tune tune) => $"{tune}.ogg";

    /// <summary>Unter dieser Sonnenhöhe ist Nacht (dann ist das Himmelslicht am dunkelsten), unter der zweiten am Nachmittag Abend.</summary>
    public const double NightBelow = -0.12, EveningBelow = 0.35;

    /// <summary>Bis zu dieser Stunde ist Morgen: Eine neue Welt beginnt um 8, und fünf Minuten später (halb elf) soll ihr erstes Stück noch das für den Morgen sein.</summary>
    public const double MorningUntil = 11;

    /// <summary>Ab diesem Niederschlag zählt es als Regen; ab diesem Anteil Laub ringsum als Wald; ab so viel Himmel als draußen.</summary>
    public const double Wet = 0.1, Wooded = 0.35, Open = 0.5;

    /// <summary>Der Winter zählt nur, wo es auch kühl ist (°C), nicht in den Tropen.</summary>
    public const double WinterBelow = 15;

    /// <summary>
    /// Das Stück zur Lage, aber nie das letzte noch einmal; null: Es passt gerade kein anderes, dann bleibt es still. <paramref name="woods"/> ist der
    /// Anteil Laub ringsum, <paramref name="open"/>, wie frei man unter dem Himmel steht (beide 0 bis 1). Unter der Erde zählen Tageszeit und Wetter nicht.
    /// </summary>
    public static Tune? Choose(Outdoors o, double woods, double open, Tune? last, Below below = Below.None)
    {
        if (below != Below.None)
        {
            var (here, other) = below switch { Below.Halls => (Tune.Halls, Tune.Deep), Below.Deep => (Tune.Deep, Tune.Cave), _ => (Tune.Cave, Tune.Deep) };
            return here != last ? here : other;
        }
        bool grey = o.Rain > Wet || o.Season == Season.Winter && o.Temperature < WinterBelow;
        if (grey && last != Tune.Rain) return Tune.Rain;
        var (first, second) = ByDay(o, woods, open > Open);
        return first != last ? first : second;
    }

    /// <summary>Ein Stück für unter der Erde?</summary>
    public static bool IsBelow(Tune tune) => tune is Tune.Cave or Tune.Halls or Tune.Deep;

    private static (Tune First, Tune? Second) ByDay(Outdoors o, double woods, bool sky)
    {
        if (o.Sun < NightBelow) return (Tune.Night, null);
        if (o.Hour < MorningUntil) return (Tune.Morning, sky ? Tune.Journey : null);
        if (o.Hour > 12 && o.Sun < EveningBelow) return (Tune.Evening, null);
        return sky && woods < Wooded ? (Tune.Journey, Tune.Noon) : (Tune.Noon, sky ? Tune.Journey : null);
    }

    // ---------------- Gefahr ----------------

    /// <summary>So nah (Blöcke) muss ein Angriff sein, damit er zählt.</summary>
    public const double ThreatReach = 24;

    /// <summary>Holt dieses Wesen aus, ist es ein Angriff. Wehrhafte Haustiere und springende Fische zählen nicht.</summary>
    public static bool Threatens(EntityKind kind) => Creatures.TryGet(kind)?.Category is CreatureCategory.Monster or CreatureCategory.Predator;

    /// <summary>Diese Klänge schickt der Server, sobald ein Raubtier jemanden aufs Korn nimmt oder ein Monster aus der Ferne angreift.</summary>
    public static bool Threatens(Sound sound) => sound is Sound.WolfGrowl or Sound.BearGrowl or >= Sound.BlackBearHuff and <= Sound.SunBearRoar or Sound.ThornSpit or Sound.HulkQuake;
}

/// <summary>
/// Führt durch Stille und Stücke. Stille ist die Regel: Das erste Stück kommt frühestens drei Minuten nach dem Betreten der Welt, danach liegen lange
/// Pausen dazwischen. Gefahr blendet aus, und es folgt eine neue Pause statt der Fortsetzung. Wer unter die Erde geht oder wieder herauskommt und dort bleibt,
/// hört das laufende Stück weich in eines übergehen, das dorthin passt; das nur einmal zwischen zwei Pausen, damit ständiges Hin und Her nicht zu Dauermusik wird.
/// </summary>
public sealed class Conductor(Random dice)
{
    /// <summary>Sekunden bis zum ersten Stück (mindestens, höchstens).</summary>
    public const double FirstAfter = 180, FirstUntil = 300;

    /// <summary>Sekunden zwischen zwei Stücken.</summary>
    public const double ShortestPause = 300, LongestPause = 720;

    /// <summary>So lange blendet ein Stück aus, und so lange muss Ruhe sein, bevor nach einer Gefahr eines beginnt.</summary>
    public const double FadeSeconds = 5, CalmSeconds = 30;

    /// <summary>So lange dauert der Übergang zwischen zwei Stücken, und so lange muss man unten (oder wieder oben) sein, damit es zählt.</summary>
    public const double BlendSeconds = 8, SettleSeconds = 10;

    /// <summary>Kommt man in der Stille unter die Erde, beginnt nach so vielen Sekunden das erste Stück, aber nie früher als <see cref="FirstAfter"/> nach dem letzten.</summary>
    public const double SoonAfter = 20, SoonUntil = 60;

    private Tune? _last;
    private bool _threatened, _fading, _under, _blended;
    private double _settling, _silent;

    /// <summary>Beim Übergang das alte Stück, das noch leiser wird, und wie laut es ist (wie <see cref="Part"/>).</summary>
    public Tune? Leaving { get; private set; }
    public double LeavingPart { get; private set; }

    /// <summary>Was gerade erklingt, auch noch beim Ausblenden.</summary>
    public Tune? Playing { get; private set; }

    /// <summary>1 voll, beim Ausblenden bis 0 (<see cref="Music.Db"/>).</summary>
    public double Part { get; private set; }

    /// <summary>So viele Sekunden bleibt es mindestens noch still.</summary>
    public double Pause { get; private set; } = Between(dice, FirstAfter, FirstUntil);

    private static double Between(Random dice, double from, double to) => from + dice.NextDouble() * (to - from);

    /// <summary>Ein Angriff: Er wirkt beim nächsten <see cref="Step"/>.</summary>
    public void Threaten() => _threatened = true;

    /// <summary><paramref name="on"/>: Der Regler steht nicht auf null. <paramref name="danger"/>: tot, getaucht oder unter einem Gewitter.</summary>
    public void Step(double seconds, bool on, bool danger, Outdoors o, double woods, double open, Below below = Below.None)
    {
        danger |= _threatened;
        _threatened = false;
        bool moved = Settle(seconds, below != Below.None);
        if (Leaving is not null && (!on || (LeavingPart -= seconds / (danger ? FadeSeconds : BlendSeconds)) <= 0)) (Leaving, LeavingPart) = (null, 0);
        if (Playing is null)
        {
            _silent += seconds;
            if (moved && _under) Pause = System.Math.Min(Pause, System.Math.Max(Between(dice, SoonAfter, SoonUntil), FirstAfter - _silent));
            Pause = System.Math.Max(Pause - seconds, danger ? CalmSeconds : 0);
            if (!on || Pause > 0 || Music.Choose(o, woods, open, _last, _under ? below : Below.None) is not { } next) return;
            (Playing, _last, Part, _fading) = (next, next, 1, false);
        }
        else if (!on) Ended();
        else if (_fading |= danger)
        {
            Part -= seconds / FadeSeconds;
            if (Part <= 0) Ended();
        }
        else
        {
            if (moved && Music.IsBelow(Playing.Value) != _under)
            {
                if (_blended || Music.Choose(o, woods, open, _last, _under ? below : Below.None) is not { } next) { _fading = true; return; }
                (Leaving, LeavingPart) = (Playing, Part);
                (Playing, _last, Part, _blended) = (next, next, 0, true);
            }
            Part = System.Math.Min(1, Part + seconds / BlendSeconds);
        }
    }

    /// <summary>True in dem Augenblick, in dem feststeht, dass man unter die Erde gegangen oder wieder heraufgekommen ist.</summary>
    private bool Settle(double seconds, bool under)
    {
        _settling = under == _under ? 0 : _settling + seconds;
        if (_settling < SettleSeconds) return false;
        (_under, _settling) = (under, 0);
        return true;
    }

    /// <summary>Das Stück ist aus: zu Ende gespielt, ausgeblendet oder abgeschaltet.</summary>
    public void Ended()
    {
        if (Playing is null) return;
        (Playing, Part, _blended, _silent) = (null, 0, false, 0);
        Pause = Between(dice, ShortestPause, LongestPause);
    }

    /// <summary>Für den Probelauf: die Stille abkürzen.</summary>
    public void HurryForTest() => Pause = 0;
}
