namespace Selfcraft.Core.Server;

/// <summary>Eine Vorlage der Seite „Neue Welt“: was sie an der Vorgabe ändert (Schlüssel der Regel und Zahl der Stufe), alles andere bleibt.</summary>
public sealed record WorldPreset(string Key, string Name, string Hint, params (string Rule, double Value)[] Changes)
{
    /// <summary>Frische Einstellungen mit den Werten dieser Vorlage.</summary>
    public WorldSettings Create()
    {
        var settings = new WorldSettings();
        foreach (var (key, value) in Changes) WorldRules.Find(key)!.Set(settings, value);
        return settings;
    }
}

/// <summary>Die Vorlagen und was man mit den Regeln einer Welt im Ganzen tut: vergleichen, zurücksetzen, abschreiben.</summary>
public static class WorldPresets
{
    /// <summary>Zusammenstellung und Stufen vorläufig, von Claude gesetzt. Die erste ist die Vorgabe.</summary>
    public static readonly WorldPreset[] All =
    [
        new("vintage", "Vintage", "So ist das Spiel gedacht: Hunger, harte Winter und wilde Tiere."),
        new("gemuetlich", "Gemütlich", "In Ruhe bauen: Niemand greift an, und beim Tod geht nichts verloren.",
            ("tod", (int)DeathPenalty.KeepAll), ("heilung", 1.5), ("winter", 0), ("hunger", 0.5), ("verderben", 0.5), ("feuer", 0),
            ("kreaturen", (int)CreatureHostility.Passive)),
        new("wildnis", "Wildnis", "Härter: Tiere schlagen fester zu, Wunden heilen langsam, Vorräte halten kürzer.",
            ("lebenspunkte", 10), ("heilung", 0.5), ("hunger", 1.5), ("verderben", 1.5), ("staerke", 1.5), ("monsterstaerke", 1.5)),
    ];

    /// <summary>Die Regeln, die mindestens eine Vorlage ändert: An ihnen sieht man, worin sich die Vorlagen unterscheiden.</summary>
    public static readonly WorldRule[] Telling = [.. WorldRules.All.Where(r => All.Any(p => p.Changes.Any(c => c.Rule == r.Key)))];

    /// <summary>Die Regeln, die von der Vorgabe abweichen.</summary>
    public static IEnumerable<WorldRule> Changed(WorldSettings settings) => WorldRules.All.Where(r => !r.IsDefault(settings));

    public static void Reset(WorldRule rule, WorldSettings settings) => rule.Set(settings, rule.Get(WorldRules.Defaults));

    public static void Reset(WorldSettings settings)
    {
        foreach (var rule in WorldRules.All) Reset(rule, settings);
    }

    /// <summary>Gelten in beiden dieselben Regeln?</summary>
    public static bool Same(WorldSettings a, WorldSettings b) => WorldRules.All.All(r => r.Get(a) == r.Get(b));

    /// <summary>Eine eigene Abschrift, damit Änderungen daran das Vorbild in Ruhe lassen.</summary>
    public static WorldSettings Copy(WorldSettings from)
    {
        var copy = new WorldSettings();
        foreach (var rule in WorldRules.All) rule.Set(copy, rule.Get(from));
        return copy;
    }
}
