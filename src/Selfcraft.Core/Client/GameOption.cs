namespace Selfcraft.Core.Client;

/// <summary>Die Reiter des Einstellungsfensters.</summary>
public enum OptionTab : byte
{
    Graphics, // Grafik
    Display,  // Anzeige
    Sound,    // Ton
    Controls, // Steuerung
    Keys,     // Tasten (KeyActions, nicht GameOptions)
}

public static class OptionTabs
{
    public static string NameOf(OptionTab tab) => tab switch
    {
        OptionTab.Graphics => "Grafik",
        OptionTab.Display => "Anzeige",
        OptionTab.Sound => "Ton",
        OptionTab.Controls => "Steuerung",
        OptionTab.Keys => "Tasten",
        _ => tab.ToString(),
    };
}

/// <summary>Wie stark eine Einstellung auf die Bildrate drückt.</summary>
public enum FrameCost : byte { None, Low, Medium, High }

/// <summary>Eine wählbare Stufe: was dasteht und die Zahl dahinter, die auch in der Datei steht.</summary>
public sealed record OptionStep(string Text, double Value);

/// <summary>
/// Eine Einstellung des Spielers auf seinem Rechner. Das Einstellungsfenster, die Datei und die Voreinstellungen lesen alle <see cref="GameOptions.All"/>,
/// damit es jede nur einmal gibt. <paramref name="section"/> und <paramref name="key"/> sind ihr Platz in settings.cfg.
/// </summary>
public sealed class GameOption(string section, string key, OptionTab tab, string heading, string name, string hint, OptionStep[] steps, double normal, FrameCost cost)
{
    public string Section { get; } = section;
    public string Key { get; } = key;
    public OptionTab Tab { get; } = tab;

    /// <summary>Überschrift im Reiter, unter der sie steht.</summary>
    public string Heading { get; } = heading;
    public string Name { get; } = name;

    /// <summary>Was sie bewirkt; steht neben der Liste, sobald man sie überfährt.</summary>
    public string Hint { get; } = hint;

    /// <summary>Alle Stufen, die kleinste Zahl zuerst.</summary>
    public OptionStep[] Steps { get; } = steps;
    public double Default { get; } = normal;
    public FrameCost Cost { get; } = cost;

    /// <summary>Bewirkt gerade etwas; sonst steht sie blass da.</summary>
    public Func<OptionValues, bool> Applies { get; private set; } = _ => true;

    /// <summary>Wie sie in älteren Dateien hieß und was die Zahl dort heute bedeutet.</summary>
    public (string Key, Func<double, double> Translate)? Former { get; private set; }

    internal GameOption When(Func<OptionValues, bool> applies)
    {
        Applies = applies;
        return this;
    }

    internal GameOption Formerly(string key, Func<double, double> translate)
    {
        Former = (key, translate);
        return this;
    }

    public bool IsSwitch => ReferenceEquals(Steps, GameOptions.OnOff);

    /// <summary>So viele Stufen, dass ein Schieberegler besser ist als Pfeile.</summary>
    public bool IsScale => Steps.Length > 9;

    /// <summary>Die Nummer der Stufe, die am nächsten an <paramref name="value"/> liegt; Unsinn aus der Datei wird zur Vorgabe.</summary>
    public int Nearest(double value)
    {
        if (!double.IsFinite(value)) value = Default;
        int best = 0;
        for (int i = 1; i < Steps.Length; i++)
            if (System.Math.Abs(Steps[i].Value - value) < System.Math.Abs(Steps[best].Value - value)) best = i;
        return best;
    }

    public override string ToString() => $"{Section}/{Key}";
}
