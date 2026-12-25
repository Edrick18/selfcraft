namespace Selfcraft.Core.Client;

/// <summary>Was gerade eingestellt ist. Es stehen immer nur Zahlen darin, die es als Stufe gibt; was niemand gewählt hat, ist die Vorgabe.</summary>
public sealed class OptionValues
{
    private readonly Dictionary<GameOption, double> _chosen = new();

    public double this[GameOption option]
    {
        get => _chosen.TryGetValue(option, out double value) ? value : option.Default;
        set => _chosen[option] = option.Steps[option.Nearest(value)].Value;
    }

    public int Int(GameOption option) => (int)this[option];
    public float Float(GameOption option) => (float)this[option];
    public bool On(GameOption option) => this[option] > 0;

    public OptionStep Step(GameOption option) => option.Steps[option.Nearest(this[option])];

    public bool IsDefault(GameOption option) => this[option] == option.Default;

    /// <summary>
    /// Liest alles aus der Datei. <paramref name="stored"/> gibt die Zahl zu Abschnitt und Schlüssel, null, wenn dort nichts steht. Kennt sie nur den alten
    /// Schlüssel, wird dessen Zahl übersetzt, so verliert niemand, was er eingestellt hat.
    /// </summary>
    public static OptionValues Read(Func<string, string, double?> stored)
    {
        var values = new OptionValues();
        foreach (var option in GameOptions.All)
            if (stored(option.Section, option.Key) is { } value) values[option] = value;
            else if (option.Former is { } former && stored(option.Section, former.Key) is { } old) values[option] = former.Translate(old);
        return values;
    }

    public OptionValues Copy()
    {
        var copy = new OptionValues();
        foreach (var (option, value) in _chosen) copy._chosen[option] = value;
        return copy;
    }
}
