using System.Net;
using Selfcraft.Core.Server;

namespace Selfcraft.Tests;

/// <summary>Vorlagen für neue Welten: gültig, vergleichbar, und was gewählt ist, steht auch nach dem Laden noch da.</summary>
public static class WorldPresetTests
{
    private static string TempWorld() => Path.Combine(Path.GetTempPath(), "selfcraft-regeln-" + Guid.NewGuid().ToString("N")[..8]);

    /// <summary>Jede Regel auf einer anderen Stufe als der Vorgabe.</summary>
    private static WorldSettings Everything()
    {
        var settings = new WorldSettings();
        foreach (var rule in WorldRules.All) rule.Set(settings, rule.Choices.Last(c => c != rule.Default).Value);
        return settings;
    }

    private static string[] Differs(WorldSettings a, WorldSettings b) =>
        [.. typeof(WorldSettings).GetProperties().Where(p => !Equals(p.GetValue(a), p.GetValue(b))).Select(p => p.Name)];

    [Test]
    public static void EveryRuleStandsInTheListOnce()
    {
        Assert.Equal(WorldRules.All.Length, WorldRules.All.Select(r => r.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "Schlüssel doppelt");
        Assert.Equal(WorldRules.All.Length, WorldRules.All.Select(r => r.Name).Distinct().Count(), "Namen doppelt");
        var taken = new HashSet<string>();
        foreach (var rule in WorldRules.All)
        {
            Assert.True(rule.Choices.Length >= 2, $"{rule.Key}: nichts zu wählen");
            Assert.Equal(rule.Choices.Length, rule.Choices.Select(c => c.Text).Distinct(StringComparer.OrdinalIgnoreCase).Count(), $"{rule.Key}: zwei Stufen heißen gleich");
            foreach (var choice in rule.Choices)
            {
                var settings = new WorldSettings();
                rule.Set(settings, choice.Value);
                Assert.Equal(choice, rule.Chosen(settings), $"{rule.Key}: gewählte Stufe");
                var fields = Differs(new WorldSettings(), settings);
                Assert.Equal(choice == rule.Default ? 0 : 1, fields.Length, $"{rule.Key} auf „{choice.Text}“ ändert {string.Join(", ", fields)}");
                if (fields.Length == 1 && choice == rule.Choices.Last(c => c != rule.Default))
                    Assert.True(taken.Add(fields[0]), $"{fields[0]} gehört zu zwei Regeln");
            }
        }
        foreach (var group in Enum.GetValues<RuleGroup>())
        {
            Assert.True(RuleGroups.NameOf(group) != group.ToString(), $"{group} hat keine Überschrift");
            Assert.True(WorldRules.All.Any(r => r.Group == group), $"{group} ist leer");
        }
    }

    [Test]
    public static void PresetsChangeExactlyWhatTheySay()
    {
        Assert.Equal(0, WorldPresets.All[0].Changes.Length, "Die erste Vorlage ist die Vorgabe");
        Assert.Equal(WorldPresets.All.Length, WorldPresets.All.Select(p => p.Key).Distinct().Count(), "Vorlagen doppelt");
        foreach (var preset in WorldPresets.All)
        {
            var settings = preset.Create();
            Assert.Equal(preset.Changes.Length, preset.Changes.Select(c => c.Rule).Distinct().Count(), $"{preset.Name}: Regel doppelt");
            foreach (var (key, value) in preset.Changes)
            {
                var rule = WorldRules.Find(key);
                Assert.True(rule is not null, $"{preset.Name}: Regel {key} gibt es nicht");
                Assert.True(rule!.Choices.Any(c => c.Value == value), $"{preset.Name}: {key} hat keine Stufe {value}");
                Assert.True(value != rule.Default.Value, $"{preset.Name}: {key} steht schon auf der Vorgabe");
                Assert.True(rule.Applies(settings), $"{preset.Name}: {key} bewirkt mit den anderen Regeln nichts");
                Assert.True(WorldPresets.Telling.Contains(rule), $"{key} fehlt im Vergleich");
            }
            Assert.True(WorldPresets.Changed(settings).Select(r => r.Key).Order().SequenceEqual(preset.Changes.Select(c => c.Rule).Order()), $"{preset.Name}: andere Regeln geändert");
        }
        var cosy = WorldPresets.All.Single(p => p.Key == "gemuetlich").Create();
        Assert.Equal(DeathPenalty.KeepAll, cosy.DeathPenalty, "Gemütlich: nichts geht verloren");
        Assert.True(cosy.CreatureHostility != CreatureHostility.Aggressive, "Gemütlich: niemand greift an");
        var wild = WorldPresets.All.Single(p => p.Key == "wildnis").Create();
        Assert.True(wild.HealthRegenSpeed < 1 && wild.CreatureStrength > 1 && wild.FoodSpoilSpeed > 1, "Wildnis: härter als die Vorgabe");
    }

    [Test]
    public static void ResetAndCopy()
    {
        var all = Everything();
        Assert.Equal(WorldRules.All.Length, WorldPresets.Changed(all).Count(), "geänderte Regeln");
        var copy = WorldPresets.Copy(all);
        Assert.True(WorldPresets.Same(all, copy), "Die Abschrift hat dieselben Regeln");
        WorldPresets.Reset(WorldRules.Find("hunger")!, copy);
        Assert.Equal(1f, copy.HungerSpeed, "eine Regel zurückgesetzt");
        Assert.Equal(WorldRules.All.Length - 1, WorldPresets.Changed(copy).Count(), "alle anderen bleiben");
        Assert.True(WorldPresets.Changed(all).Any(r => r.Key == "hunger"), "Das Vorbild bleibt, wie es war");
        WorldPresets.Reset(all);
        Assert.Equal(0, Differs(new WorldSettings(), all).Length, "Nach dem Zurücksetzen bleibt etwas übrig: " + string.Join(", ", Differs(new WorldSettings(), all)));
    }

    [Test]
    public static void ANewWorldKeepsItsRules()
    {
        string dir = TempWorld();
        try
        {
            var chosen = Everything();
            var sets = WorldPresets.All.Select(p => p.Create()).Append(chosen).ToList();
            foreach (var settings in sets)
            {
                var storage = new WorldStorage(Path.Combine(dir, "nur-datei"));
                storage.SaveInfo(new WorldInfo { Settings = settings });
                var loaded = storage.LoadInfo()!.Settings;
                Assert.Equal(0, Differs(settings, loaded).Length, "gespeichert und geladen: " + string.Join(", ", Differs(settings, loaded)));
            }

            // dasselbe über den Server: beim Erstellen übernommen, beim zweiten Start (ohne Angabe) aus der Datei
            for (int round = 1; round <= 2; round++)
            {
                using var server = new GameServer(new ServerOptions
                {
                    WorldDirectory = Path.Combine(dir, "welt"), WorldName = "Regeln", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                    ViewDistance = 2, SpawnCreatures = false, Settings = round == 1 ? WorldPresets.Copy(chosen) : null,
                });
                server.Start();
                Assert.True(WorldPresets.Same(chosen, server.Info.Settings), $"Start {round}: Die Welt hat andere Regeln als gewählt");
            }
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
