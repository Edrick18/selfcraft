using Selfcraft.Core.Net;
using Selfcraft.Core.Server;

namespace Selfcraft.Core.Content.Modes;

/// <summary>Eine Zeile im Schadensprotokoll; was anhält (Hunger, Feuer), zählt sich in ihr hoch.</summary>
public sealed class DamageLine(DamageLogMsg first)
{
    public DamageLogMsg Hit { get; internal set; } = first;
    public int Times { get; internal set; } = 1;
    internal double Last;

    private const string AnyPlayer = "#";

    public string Text => Say(Hit.Who);

    /// <summary>In der Sprache des Spiels; ein Mitspieler, der „Wolf“ heißt, heißt auch auf Englisch so.</summary>
    public string Shown => Hit.IsPlayer ? Language.Lang.Say(Say(AnyPlayer)).Replace(AnyPlayer, Hit.Who) : Language.Lang.Say(Text);

    private string Say(string who)
    {
        string whom = who.Length > 0 ? who : DamageLog.NameOf(Hit.Cause);
        string what = Hit.Amount <= 0 ? $"{Number(Hit.Stopped)} Schaden, alles abgefangen"
            : Hit.Stopped >= 0.05f ? $"{Number(Hit.Amount)} Schaden, {Number(Hit.Stopped)} abgefangen" : $"{Number(Hit.Amount)} Schaden";
        string end = Hit.Killed ? Hit.Mine ? ", tödlich" : ", erledigt" : "";
        return Hit.Mine ? $"Erlitten ({whom}): {what}{end}" : $"Ausgeteilt ({whom}): {what}{end}";
    }

    private static string Number(float value) => value < 0.05f ? "unter 0,1" : value.ToString("0.#");
}

/// <summary>Das Schadensprotokoll eines Spielers, wie der Reiter „Damage log“ in Vintage Story.</summary>
public sealed class DamageLog
{
    public const int MaxLines = 300;

    /// <summary>Dasselbe innerhalb dieser Zeit (Sekunden) zählt in derselben Zeile weiter.</summary>
    private const double Together = 5;

    private readonly List<DamageLine> _lines = [];

    public IReadOnlyList<DamageLine> Lines => _lines;

    /// <summary>Ändert sich mit jeder Zeile.</summary>
    public int Version { get; private set; }

    /// <summary>
    /// Ein einzelner Schlag bekommt immer seine Zeile. Was ohne Gegenüber in jedem Takt ein wenig zehrt (Hunger, Kälte, Feuer, Atemnot), läuft in einer
    /// zusammen, sonst stünde nichts anderes mehr da.
    /// </summary>
    public void Add(DamageLogMsg m, double now)
    {
        Version++;
        if (Lasts(m) && _lines.LastOrDefault(l => now - l.Last <= Together && Lasts(l.Hit) && l.Hit.Cause == m.Cause && !l.Hit.Killed) is { } line)
        {
            line.Hit = m with { Amount = line.Hit.Amount + m.Amount, Stopped = line.Hit.Stopped + m.Stopped };
            line.Times++;
            line.Last = now;
            return;
        }
        _lines.Add(new DamageLine(m) { Last = now });
        if (_lines.Count > MaxLines) _lines.RemoveAt(0);
    }

    private static bool Lasts(DamageLogMsg m) => m.Mine && m.Who.Length == 0 && m.Cause is not (DamageCause.Creature or DamageCause.Player or DamageCause.Fall or DamageCause.Explosion or DamageCause.Lightning or DamageCause.Trap);

    /// <summary>Wodurch, in einem Wort.</summary>
    public static string NameOf(DamageCause cause) => cause switch
    {
        DamageCause.Fall => "Sturz",
        DamageCause.Hunger => "Hunger",
        DamageCause.Drowning => "Atemnot",
        DamageCause.Creature => "Tier oder Monster",
        DamageCause.Cold => "Kälte",
        DamageCause.Burn => "Glühendes Metall",
        DamageCause.Sting => "Bienen",
        DamageCause.Thorns => "Dornen",
        DamageCause.Fire => "Feuer",
        DamageCause.FallingSand => "Fallender Sand",
        DamageCause.Buried => "Verschüttet",
        DamageCause.Smoke => "Rauch",
        DamageCause.Poison => "Gift",
        DamageCause.Explosion => "Sprengung",
        DamageCause.Lava => "Lava",
        DamageCause.HotSpring => "Heiße Quelle",
        DamageCause.Lightning => "Blitz",
        DamageCause.Heatstroke => "Hitze",
        DamageCause.Trap => "Falle",
        DamageCause.Player => "Mitspieler",
        DamageCause.Hail => "Hagel",
        DamageCause.Sand => "Sandsturm",
        DamageCause.Barbs => "Stacheldraht",
        DamageCause.ElectricFence => "Weidezaun",
        _ => "Sonstiges",
    };
}
