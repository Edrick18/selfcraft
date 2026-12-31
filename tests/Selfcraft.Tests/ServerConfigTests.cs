using System.Net;
using Selfcraft.Core.Content;
using Selfcraft.Core.Language;
using Selfcraft.Core.Server;

namespace Selfcraft.Tests;

/// <summary>Die Datei des eigenen Servers: Sie enthält jede Regel, liest sich selbst wieder, meldet Falsches und lässt an einer bestehenden Welt nur, was auch im Spiel geht.</summary>
public static class ServerConfigTests
{
    private static ServerConfig WithRules(string rules, string more = "") => ServerConfig.Read($"{{ {more} \"Rules\": {{ {rules} }} }}");

    [Test]
    public static void TheFreshFileNamesEveryRuleAndReadsBack()
    {
        foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
        {
            var before = Lang.Current;
            Lang.Use(language);
            try
            {
                string text = new ServerConfig().Write();
                foreach (var rule in WorldRules.All)
                {
                    Assert.True(text.Contains($"\"{Lang.Say(rule.Key)}\": \"\""), $"{language}: {rule.Key} steht darin");
                    Assert.True(text.Contains(Lang.Say(rule.Name) + ". " + Lang.Say(rule.Hint)), $"{language}: {rule.Key} ist erklärt");
                }
                foreach (var preset in WorldPresets.All) Assert.True(text.Contains(Lang.Say(preset.Hint)), $"{language}: Vorlage {preset.Name}");
                var read = ServerConfig.Read(text);
                Assert.Equal("", string.Join(" / ", read.Problems), $"{language}: nichts zu melden");
                Assert.True(read.Broken is null && !read.IsOld && !read.RulesDoubtful, $"{language}: in Ordnung");
                Assert.True(read.NewWorld() == new WorldSettings(), $"{language}: die Vorgaben der Welterstellung");
                Assert.Equal(text, read.Write(), $"{language}: gelesen und geschrieben dasselbe");

                var own = new ServerConfig { WorldName = "Dorf \"Süd\"", Password = "a\\b\"c", Seed = -7, MaxPlayers = 3, Admins = ["Anna", "Bert"], DefaultRole = PlayerRole.Visitor, Pvp = false, Preset = WorldPresets.All[2] };
                foreach (var rule in WorldRules.All) own.Rules[rule] = rule.Choices.Last(c => c != rule.Default);
                var again = ServerConfig.Read(own.Write());
                Assert.Equal("", string.Join(" / ", again.Problems), $"{language}: eigene Werte");
                Assert.True((again.WorldName, again.Password, again.Seed, again.MaxPlayers, again.DefaultRole, again.Pvp, again.Preset.Key) == ("Dorf \"Süd\"", "a\\b\"c", -7L, 3, PlayerRole.Visitor, false, "wildnis"), $"{language}: alles kommt zurück");
                Assert.True(again.Admins.SequenceEqual(own.Admins) && again.Rules.Count == WorldRules.All.Length && again.Rules.All(r => own.Rules[r.Key] == r.Value), $"{language}: auch jede Regel");
            }
            finally { Lang.Use(before); }
        }
    }

    /// <summary>In Dateien von früher steht nur eine Stärke; sie galt für Tiere und Monster. Steht die der Monster da, auch leer, gilt sie für sich.</summary>
    [Test]
    public static void AnOldFileMeansTheMonstersToo()
    {
        var monsters = WorldRules.Find("monsterstaerke")!;
        var old = WithRules("\"staerke\": \"× 2\"");
        Assert.True(old.Problems.Count == 0 && old.Rules.TryGetValue(monsters, out var both) && Convert.ToDouble(both.Value) == 2, "die Monster schlagen mit doppelter Kraft zu wie bisher");
        Assert.True(!WithRules("\"staerke\": \"× 2\", \"monsterstaerke\": \"\"").Rules.ContainsKey(monsters), "leer heißt wie in der Vorlage");
        Assert.Equal(1.0, Convert.ToDouble(monsters.Get(WithRules("\"staerke\": \"× 2\", \"monsterstaerke\": \"× 1\"").NewWorld())), "jede für sich");
    }

    [Test]
    public static void PresetsAndSingleRulesWorkTogether()
    {
        var c = WithRules("\"hunger\": \"× 2\", \"feuer\": true, \"karte\": \"aus\", \"tageslaenge\": 24, \"erz\": \"\"", "\"Preset\": \"Gemütlich\",");
        Assert.Equal("", string.Join(" / ", c.Problems), "alles verstanden");
        var world = c.NewWorld();
        Assert.True(world is { HungerSpeed: 2, FireSpread: true, AllowMap: false, DayLengthMinutes: 24, OreDepositRate: 1 }, "einzeln gewählt geht vor");
        Assert.True(world.CreatureHostility == CreatureHostility.Passive && world.HealthRegenSpeed == 1.5f, "der Rest kommt aus der Vorlage");
        Assert.True(ServerConfig.Read("{ \"Preset\": \"cozy\" }").Problems.Count == 0 || Phrasebook.English.Say("gemuetlich") != "cozy", "auch auf Englisch");
    }

    [Test]
    public static void WrongValuesAreNamedAndReplaced()
    {
        var c = ServerConfig.Read("""
            { // ein Kommentar
              "WorldName": 7, "Port": 99999, "MaxPlayers": "viele", "BindAddress": "zuhause", "Seed": 1.5, "Pvp": "ja", "Admins": "Anna", "DefaultRole": "7", "ViewDistance": -3,
              "WorldFolder": "a|b", "Pasword": "x", "Preset": "schwer", "Rules": { "hunger": "viel", "quatsch": "an", "tod": [1], "winter": "aus", },
            }
            """);
        Assert.True(c.Broken is null, "lesbar bleibt sie");
        var fresh = new ServerConfig();
        Assert.True((c.WorldName, c.Port, c.MaxPlayers, c.BindAddress, c.Seed, c.Pvp, c.DefaultRole, c.ViewDistance, c.WorldFolder) == (fresh.WorldName, fresh.Port, fresh.MaxPlayers, fresh.BindAddress, null, true, PlayerRole.Player, fresh.ViewDistance, fresh.WorldFolder), "es gelten die Vorgaben");
        foreach (string word in new[] { "WorldName", "Port", "MaxPlayers", "BindAddress", "Seed", "Pvp", "Admins", "DefaultRole", "ViewDistance", "WorldFolder", "Pasword", "Preset", "Hunger", "quatsch", "Beim Tod" })
            Assert.True(c.Problems.Any(p => p.Contains(word)), $"{word} wird gemeldet");
        Assert.Equal(15, c.Problems.Count, string.Join("\n", c.Problems));
        Assert.True(c.RulesDoubtful, "so entsteht keine neue Welt");
        Assert.True(c.Rules.Count == 1 && !c.NewWorld().HarshWinters, "was stimmt, gilt");
    }

    [Test]
    public static void AnUnreadableFileSaysWhere()
    {
        Assert.True(ServerConfig.Read("{\n \"Port\": 1\n \"Seed\": 2\n}").Broken!.Contains("Zeile 3"), "fehlendes Komma");
        foreach (string bad in new[] { "", "Unsinn", "[]", "7", "{ \"Rules\": ", new string('[', 5000) }) Assert.True(ServerConfig.Read(bad).Broken is not null, $"„{bad[..System.Math.Min(20, bad.Length)]}“");
        Assert.True(ServerConfig.Read("{ \"Password\": [1] }").Broken is not null, "mit einem unlesbaren Passwort startet er nicht offen");
        Assert.Equal("1234", ServerConfig.Read("{ \"Password\": 1234 }").Password, "eine Zahl ohne Anführungszeichen zählt");
    }

    [Test]
    public static void AFileFromBeforeStillCounts()
    {
        var c = ServerConfig.Read("""{ "WorldName": "Welt", "WorldFolder": "worlds/Welt", "Seed": null, "Port": 5000, "BindAddress": "0.0.0.0", "MaxPlayers": 4, "Password": "x", "ViewDistance": 12, "AutosaveSeconds": 60, "Admins": ["Anna"], "DefaultRole": "limited", "ClaimAllowance": 98304, "ClaimMaxAreas": 3, "Pvp": false }""");
        Assert.True(c is { IsOld: true, Broken: null, Port: 5000, MaxPlayers: 4, Password: "x", Pvp: false, DefaultRole: PlayerRole.Limited } && c.Problems.Count == 0 && c.Rules.Count == 0, "alle alten Werte");
    }

    [Test]
    public static void AnExistingWorldTakesOnlyWhatTheGameCanChange()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        GameServer Start(ServerConfig c)
        {
            var server = new GameServer(new ServerOptions { WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false, Settings = c.NewWorld() });
            server.Start();
            return server;
        }
        try
        {
            using (var server = Start(WithRules("\"erz\": \"× 2\", \"hunger\": \"× 0,5\"", "\"Preset\": \"wildnis\",")))
                Assert.True(server.RulesNow() is { OreDepositRate: 2, HungerSpeed: 0.5f, CreatureStrength: 1.5f }, "die neue Welt folgt der Datei");
            var later = WithRules("\"erz\": \"× 3\", \"hunger\": \"× 2\", \"karte\": \"an\"", "\"Preset\": \"gemuetlich\",");
            using (var server = Start(later))
            {
                var said = server.UseRules(later.Rules);
                Assert.True(server.RulesNow() is { OreDepositRate: 2, HungerSpeed: 2, CreatureStrength: 1.5f }, "Hunger ändert sich, Erz und Vorlage nicht mehr");
                Assert.True(said.Count == 2 && said.Any(s => s.Contains("Erz") && s.Contains("steht fest")) && said.Contains("Hunger: × 2."), string.Join(" / ", said));
                Assert.Equal(0, server.UseRules(later.Rules).Count(s => !s.Contains("steht fest")), "beim nächsten Mal ist nichts mehr zu tun");
            }
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }
}
