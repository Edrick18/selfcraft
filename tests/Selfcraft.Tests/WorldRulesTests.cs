using System.Net;
using System.Reflection;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Dieser Test zeigt die Wirkung einer Regel aus <see cref="WorldRules.All"/> an mindestens zwei Stufen.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class RuleAttribute(string key) : Attribute
{
    public string Key { get; } = key;
}

/// <summary>
/// Regeln der Welt: Jede tut, was ihr Name sagt. Eine neue Regel in <see cref="WorldRules.All"/> braucht hier einen Test mit
/// <see cref="RuleAttribute"/>, sonst schlägt <see cref="EveryRuleHasATestOfItsEffect"/> fehl.
/// </summary>
public static class WorldRulesTests
{
    /// <summary>Wird anderswo geprüft: „sand“ in FallingTests, „maeuse“ in MouseTests.</summary>
    private static readonly string[] TestedElsewhere = ["sand", "maeuse"];

    [Test]
    public static void EveryRuleHasATestOfItsEffect()
    {
        var tested = typeof(WorldRulesTests).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.GetCustomAttribute<TestAttribute>() is not null)
            .SelectMany(m => m.GetCustomAttributes<RuleAttribute>()).Select(r => r.Key).ToHashSet();
        var without = WorldRules.All.Select(r => r.Key).Except(tested).Except(TestedElsewhere).ToList();
        Assert.True(without.Count == 0, "Regeln ohne Test ihrer Wirkung: " + string.Join(", ", without));
        var gone = tested.Concat(TestedElsewhere).Except(WorldRules.All.Select(r => r.Key)).ToList();
        Assert.True(gone.Count == 0, "Test für eine Regel, die es nicht gibt: " + string.Join(", ", gone));
    }

    // ---------------- Hilfen ----------------

    /// <summary>Anna auf ebenem Steinboden in einer Welt mit diesen Regeln.</summary>
    private sealed class Field : IDisposable
    {
        private readonly string _dir;
        private readonly bool _keep;
        public GameServer Server { get; }
        public GameClient A { get; }
        public BlockPos Feet { get; }
        public List<ClientEvent> Events { get; } = [];
        public WorldSettings Rules => A.Rules;

        public Field(WorldSettings? settings = null, string? dir = null, bool scatter = false, bool floor = true, string name = "Anna")
        {
            _keep = dir is not null;
            _dir = dir ?? TempFolder();
            Server = Start(_dir, settings, scatter);
            A = Join(name);
            Feet = A.StartPosition.ToBlockPos();
            Until(() => A.World.HasChunk(Feet.Chunk), "Chunk am Start");
            if (!floor) return;
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 8; dx++)
            {
                blocks.Add((Feet.Offset(dx, -1, dz), BlockIds.Stone));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((Feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            var chunks = blocks.Select(b => b.Item1.Chunk).Distinct().ToList();
            Until(() => chunks.All(A.World.HasChunk), "Chunks");
            Server.SetBlocks([.. blocks]);
            Until(() => blocks.All(b => A.World.GetBlock(b.Item1) == b.Item2), "Boden steht");
            Server.AirTemperatureForTest = 15;
        }

        public GameClient Join(string name) => GameClient.Connect("127.0.0.1", Server.Port, name, TimeSpan.FromSeconds(20));

        public void Pump() => A.Poll(Events.Add);
        public void Until(Func<bool> done, string what, int timeoutMs = 20000) => Assert.Eventually(done, Pump, what, timeoutMs);

        /// <summary>Eine Regel umstellen, bis Annas Spiel davon weiß.</summary>
        public void Change(string key, double value)
        {
            Server.ChangeRuleForTest(key, value);
            Until(() => System.Math.Abs(WorldRules.Find(key)!.Get(A.Rules) - value) < 1e-6, $"{key} ist {value}");
        }

        /// <summary>Schickt einen Befehl und gibt die Antwort zurück.</summary>
        public string Say(string text)
        {
            Events.Clear();
            A.SendChat(text);
            string? answer = null;
            Until(() => (answer = Events.OfType<ClientEvent.Chat>().FirstOrDefault(c => c.Kind == ChatKind.Reply)?.Text) is not null, "Antwort auf " + text);
            return answer!;
        }

        public void Steps(double seconds, Func<bool>? until = null) => Server.HoldForTest(() =>
        {
            for (int i = 0; i < seconds * 20 && until?.Invoke() != true; i++) Server.StepForTest();
        });

        public void Dispose()
        {
            A.Dispose();
            Server.Dispose();
            if (!_keep) Remove(_dir);
        }
    }

    private static string TempFolder() => Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);

    private static void Remove(string dir)
    {
        try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
    }

    private static GameServer Start(string dir, WorldSettings? settings, bool scatter = false)
    {
        var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
            Admins = ["Anna"], SpawnCreatures = false, ScatterSpawns = scatter, Settings = settings ?? new WorldSettings(),
        });
        server.Start();
        server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
        return server;
    }

    private static WorldSettings With(string key, double value)
    {
        var s = new WorldSettings();
        WorldRules.Find(key)!.Set(s, value);
        return s;
    }

    private static Vitals VitalsOf(string key, double value) => new(With(key, value));

    private static void Live(Vitals v, double seconds, VitalsInput input, List<(float, DamageCause)>? damage = null)
    {
        for (int i = 0; i < seconds * 10; i++) v.Tick(0.1, input, damage ?? []);
    }

    // ---------------- Liste, Befehl, Nachricht, Spielstand ----------------

    [Test]
    public static void KeysAndDefaultsAreSound()
    {
        Assert.Equal(WorldRules.All.Length, WorldRules.All.Select(r => r.Key).Distinct().Count(), "jeder Schlüssel nur einmal");
        var defaults = new WorldSettings();
        foreach (var r in WorldRules.All)
        {
            Assert.True(r.Key.All(c => c is >= 'a' and <= 'z'), $"{r.Key}: nur einfache Kleinbuchstaben");
            Assert.True(r.Choices.Any(c => System.Math.Abs(c.Value - r.Get(defaults)) < 1e-6), $"{r.Name}: Die Vorgabe {r.Get(defaults)} steht zur Wahl");
            Assert.Equal(r.Choices.Length, r.Choices.Select(c => c.Text.ToLowerInvariant()).Distinct().Count(), $"{r.Name}: jede Stufe heißt anders");
            foreach (var c in r.Choices)
            {
                var s = new WorldSettings();
                r.Set(s, c.Value);
                Assert.True(r.Chosen(s) == c, $"{r.Name}: {c.Text} kommt zurück");
                Assert.True(r.Match(c.Text) == c && r.Match(" " + c.Text.ToUpperInvariant() + " ") == c, $"{r.Name}: „{c.Text}“ wird verstanden");
            }
        }
    }

    [Test]
    public static void TypedLevelsAreUnderstood()
    {
        string? Of(string key, string wish) => WorldRules.Find(key)!.Match(wish)?.Text;
        foreach (string wish in new[] { "× 1,5", "×1,5", "x1.5", "1,5", "1.5" }) Assert.Equal("× 1,5", Of("heilung", wish), $"heilung „{wish}“");
        foreach (string wish in new[] { "an", "AN", "on", "ja", "1" }) Assert.Equal("An", Of("sand", wish), $"sand „{wish}“");
        foreach (string wish in new[] { "aus", "Aus", "off", "nein", "0" }) Assert.Equal("Aus", Of("sand", wish), $"sand „{wish}“");
        Assert.Equal("aus", Of("verderben", "0"), "Verderben 0");
        Assert.Equal("20 Minuten", Of("liegezeit", "20"), "die Zahl im Text geht vor");
        Assert.Equal("20 Minuten", Of("liegezeit", "1200"), "auch die Zahl dahinter");
        Assert.Equal("nichts geht verloren", Of("tod", "nichts"), "der Anfang reicht");
        Assert.Equal("unbegrenzt", Of("leben", "unbegrenzt"), "unbegrenzt");
        Assert.Equal("3", Of("leben", "3"), "drei Leben");
        foreach (string wish in new[] { "", "viel", "1,3", "k", "aus dem Haus" }) Assert.Equal(null, Of("hunger", wish), $"hunger „{wish}“ gibt es nicht");
    }

    /// <summary>So schickt es die Seite „Welt“ im Pausenmenü: /regel, der Schlüssel und der Text der Stufe, wie er dasteht.</summary>
    [Test]
    public static void EveryLiveLevelCanBeSetByItsText()
    {
        using var f = new Field(floor: false);
        int count = 0;
        foreach (var rule in WorldRules.All.Where(r => r.Live))
            foreach (var choice in rule.Choices.OrderBy(c => c == rule.Chosen(new WorldSettings()))) // die Vorgabe zuletzt, damit jede Stufe etwas ändert
            {
                Assert.Equal($"{rule.Name}: {choice.Text}.", f.Say($"/regel {rule.Key} {choice.Text}"), $"/regel {rule.Key} {choice.Text}");
                f.Until(() => rule.Chosen(f.Rules) == choice && System.Math.Abs(rule.Get(f.Rules) - choice.Value) < 1e-6, $"{rule.Name}: {choice.Text} kommt im Spiel an");
                count++;
            }
        Assert.True(f.Rules == new WorldSettings(), "am Ende ist alles wieder gewöhnlich");
        Console.WriteLine($"    {count} Stufen über ihren Text eingestellt");
    }

    [Test]
    public static void TheCommandTellsChangesAndRefuses()
    {
        string dir = TempFolder();
        try
        {
            using (var f = new Field(With("erz", 2), dir, floor: false))
            using (var bert = f.Join("Bert"))
            {
                Assert.True(bert.Rules.OreDepositRate == 2, "schon beim Beitreten kennt das Spiel alle Regeln");
                Assert.Equal("Anders als gewöhnlich: Erz (erz): × 2", f.Say("/regel"), "Abweichungen");
                Assert.True(f.Say("/regel hunger") is var h && h.Contains("Hunger: × 1.") && h.Contains("× 0,25 · × 0,5"), $"Stand und Stufen: {h}");
                Assert.True(f.Say("/regel erz").Contains("Steht fest"), "Erz steht fest");
                Assert.True(f.Say("/regel erz 3").Contains("steht fest"), "Erz lässt sich nicht mehr ändern");
                Assert.True(f.Say("/regel quatsch").Contains("gibt es nicht"), "unbekannte Regel");
                Assert.True(f.Say("/regel hunger viel").Contains("geht bei „Hunger“ nicht"), "unbekannte Stufe");

                // Gäste dürfen lesen, nicht ändern; was ein Admin ändert, erfahren alle
                var heard = new List<string>();
                void PumpB() => bert.Poll(e => { if (e is ClientEvent.Chat c) heard.Add(c.Text); });
                bert.SendChat("/regel hunger 2");
                Assert.Eventually(() => heard.Contains("Dazu fehlen dir die Rechte."), PumpB, "Gäste ändern nichts");
                Assert.Equal("Hunger: × 0,5.", f.Say("/regel HUNGER 0,5"), "Admins schon");
                Assert.Eventually(() => bert.Rules.HungerSpeed == 0.5f, PumpB, "Bert erfährt es");
                Assert.True(f.Say("/regel") is var all && all.Contains("Hunger (hunger): × 0,5") && all.Contains("Erz"), $"beide Abweichungen: {all}");
                Assert.True(f.Say("/karte aus") is not null, "/karte bleibt");
                Assert.Eventually(() => !bert.MapAllowed && !bert.Rules.AllowMap, PumpB, "und meldet die Regeln genauso");
            }
            using (var f = new Field(null, dir, floor: false))
                Assert.True(f.Rules is { HungerSpeed: 0.5f, OreDepositRate: 2, AllowMap: false }, "steht im Spielstand");
        }
        finally { Remove(dir); }
    }

    /// <summary>Eine Zeit lang gab es eine Einstellung für einstürzende Stollen; Spielstände damit laden weiter.</summary>
    [Test]
    public static void OldWorldsWithDroppedSettingsStillLoad()
    {
        string dir = TempFolder();
        try
        {
            using (var f = new Field(With("hunger", 1.5), dir, floor: false)) { }
            string path = Path.Combine(dir, "world.json"), text = File.ReadAllText(path);
            Assert.True(!text.Contains("CaveIns"), "die Einstellung ist weg");
            string old = text.Replace("\"HungerSpeed\"", "\"CaveIns\": true, \"HungerSpeed\"");
            Assert.True(old != text, "Feld eingesetzt");
            File.WriteAllText(path, old);
            using (var f = new Field(null, dir, floor: false)) Assert.Equal(1.5f, f.Rules.HungerSpeed, "die Welt lädt, ihre Regeln gelten");
        }
        finally { Remove(dir); }
    }

    [Test]
    public static void TheLexiconListsEveryLiveRule()
    {
        var page = Lexicon.Find("guide:regeln")!;
        string text = string.Join("\n", page.Parts.SelectMany(p => p.Lines));
        foreach (var r in WorldRules.All) Assert.True(text.Contains(r.Name), $"{r.Name} steht im Lexikon");
        Assert.True(!text.Contains("sturz", StringComparison.OrdinalIgnoreCase), "nichts von Einstürzen");
        try
        {
            string Guide() => string.Join("\n", Lexicon.Pages.SelectMany(p => p.Parts).SelectMany(p => p.Lines));
            string before = Guide();
            Lexicon.Rules = new WorldSettings { PlayerHealth = 30, ToolDurability = 2 };
            string after = Guide();
            Assert.True(before.Contains("Du hast 15 Leben") && after.Contains("Du hast 30 Leben"), "das Lexikon nennt die Zahlen dieser Welt");
            Assert.Equal("Kupferspitzhacke (596/600, Stufe 2)", ItemRegistry.Describe(new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Pickaxe), 1, 2)), "Anzeige bei doppelter Haltbarkeit");
        }
        finally { Lexicon.Rules = new WorldSettings(); }
    }

    // ---------------- Leben und Tod ----------------

    [Test, Rule("tod")]
    public static void DeathTakesWhatTheRuleSays()
    {
        using var f = new Field();
        ushort chest = Metals.Armor(Metal.Copper, ArmorPiece.Chest);
        int slot = ArmorRules.SlotOf(chest);
        foreach (var (level, hotbar, pack, armor) in new[]
                 {
                     (DeathPenalty.DropAll, false, false, false), (DeathPenalty.KeepHotbar, true, false, false),
                     (DeathPenalty.KeepEquipment, false, false, true), (DeathPenalty.KeepAll, true, true, true),
                 })
        {
            f.Change("tod", (int)level);
            f.Server.ClearInventoryForTest("Anna");
            f.Server.SetSlotForTest("Anna", 1, new ItemStack(BlockIds.Stone, 5));
            f.Server.WearBagForTest("Anna", 1, ItemIds.Basket, new ItemStack(BlockIds.Dirt, 5)); // die Taschen und was darin ist, gehören zusammen
            f.Server.SetArmorForTest("Anna", slot, chest);
            f.Until(() => f.A.Inventory[1].Id == BlockIds.Stone && f.A.Inventory.CountOf(BlockIds.Dirt) == 5 && f.A.Armor[slot].Id == chest, "Gepäck");
            f.Server.HurtPlayerForTest("Anna", 1000);
            f.Until(() => f.A.IsDead, "tot");
            f.Until(() => f.A.Inventory[1].IsEmpty != hotbar && f.A.Inventory.CountOf(BlockIds.Dirt) == (pack ? 5 : 0) && f.A.Inventory[Inventory.FirstBag + 1].IsEmpty != pack && f.A.Armor[slot].IsEmpty != armor, $"{level}: bleibt, was bleiben soll");
            f.A.Respawn();
            f.Until(() => !f.A.IsDead, "lebt wieder");
            // Liegengebliebenes nicht in die nächste Runde mitnehmen
            f.Change("liegezeit", 0);
            f.Until(() => !f.A.Entities.Values.Any(e => e.Kind == EntityKind.Item), "aufgeräumt");
            f.Change("liegezeit", 600);
        }
    }

    [Test, Rule("liegezeit")]
    public static void DroppedItemsLieAsLongAsTheRuleSays()
    {
        using var f = new Field();
        bool Lies() => f.A.Entities.Values.Any(e => e.Kind == EntityKind.Item);
        f.Server.DropItemForTest(f.Feet.Offset(7, 0, 3).Center, new ItemStack(BlockIds.Dirt, 1));
        f.Until(Lies, "liegt da");
        f.Steps(320);
        f.Pump();
        Assert.True(Lies(), "bei 10 Minuten liegt es nach gut 5 noch da");
        f.Change("liegezeit", 300);
        f.Until(() => !Lies(), "bei 5 Minuten ist es dann weg");
    }

    private static ClientEvent.Died? LastDeath(Field f) => f.Events.OfType<ClientEvent.Died>().LastOrDefault();

    private static void Kill(Field f, int left)
    {
        f.Events.Clear();
        f.Server.HurtPlayerForTest("Anna", 1000);
        f.Until(() => LastDeath(f) is not null && f.A.IsDead, "tot");
        Assert.Equal(left, LastDeath(f)!.Lives, "übrige Leben");
    }

    private static void StandUp(Field f)
    {
        f.A.Respawn();
        f.Until(() => !f.A.IsDead, "steht wieder auf");
    }

    [Test, Rule("leben")]
    public static void AfterTheLastLifeNobodyStandsUp()
    {
        string dir = TempFolder();
        try
        {
            using (var f = new Field(null, dir))
            {
                Kill(f, -1); // unbegrenzt: zählt nicht
                StandUp(f);
                Assert.True(f.Say("/leben").Contains("unbegrenzt"), "unbegrenzt");
                f.Change("leben", 2);
                Kill(f, 1);
                StandUp(f);
                Assert.True(f.Say("/leben") is var all && all.Contains("Anna 1"), $"Stand: {all}");
                Kill(f, 0);
                f.A.Respawn();
                f.Steps(3);
                f.Pump();
                Assert.True(f.A.IsDead, "nach dem letzten Leben bleibt man tot");
            }
            using (var f = new Field(null, dir, floor: false))
            {
                // auch nach dem Neustart, bis ein Admin wieder Leben gibt
                f.Until(() => LastDeath(f) is { Lives: 0 } && f.A.IsDead, "auch beim nächsten Beitritt");
                f.A.Respawn();
                f.Steps(2);
                f.Pump();
                Assert.True(f.A.IsDead, "bleibt tot");
                Assert.Equal("Anna hat jetzt 2 Leben.", f.Say("/leben 2"), "Leben geben");
                f.Until(() => LastDeath(f) is { Lives: 2 }, "der Todesbildschirm erfährt es");
                StandUp(f);
                Kill(f, 1);
                StandUp(f);
                Kill(f, 0);
                f.Events.Clear();
                f.Change("leben", 5); // mehr Leben für alle hilft auch dem, der schon keines mehr hatte
                f.Until(() => LastDeath(f) is { Lives: 3 }, "drei neue Leben");
                StandUp(f);
            }
        }
        finally { Remove(dir); }
    }

    [Test]
    public static void AdminsGiveLivesToAbsentPlayers()
    {
        using var f = new Field(With("leben", 1), floor: false);
        using (var bert = f.Join("Bert"))
        {
            Assert.Eventually(() => bert.Stats is not null, () => bert.Poll(_ => { }), "Bert ist da");
            f.Server.HurtPlayerForTest("Bert", 1000);
            Assert.Eventually(() => bert.IsDead, () => bert.Poll(_ => { }), "Bert ist tot");
            bert.SendChat("/leben 5");
            string said = "";
            Assert.Eventually(() => said.Contains("Rechte"), () => bert.Poll(e => said += e is ClientEvent.Chat c ? c.Text : ""), "Gäste geben sich keine Leben");
        }
        f.Until(() => f.Say("/leben") is var t && !t.Contains("Bert"), "Bert ist weg");
        Assert.True(f.Say("/leben 3 Niemand").Contains("war noch nie hier"), "unbekannt");
        Assert.True(f.Say("/leben 0 Bert").Contains("So geht es"), "null Leben gibt es nicht");
        Assert.Equal("Bert hat jetzt 3 Leben.", f.Say("/leben 3 Bert"), "auch wer nicht da ist");
        using var again = f.Join("Bert");
        Assert.Eventually(() => again.Stats is { Health: > 0 }, () => again.Poll(_ => { }), "Bert lebt wieder");
        Assert.True(!again.IsDead, "kein Todesbildschirm");
        Assert.True(f.Say("/leben").Contains("Bert 3"), "drei Leben");
    }

    [Test, Rule("lebenspunkte")]
    public static void MaxHealthFollowsTheRule()
    {
        using var f = new Field(floor: false);
        f.Until(() => f.A.Stats is { MaxHealth: 15, Health: 15 }, "gewöhnlich 15");
        f.Change("lebenspunkte", 30);
        f.Until(() => f.A.Stats is { MaxHealth: 30 }, "30");
        f.Change("lebenspunkte", 5);
        f.Until(() => f.A.Stats is { MaxHealth: 5, Health: <= 5 }, "5, und mehr hat dann auch niemand");
    }

    [Test, Rule("heilung")]
    public static void WoundsHealFasterOrSlower()
    {
        float Healed(double level)
        {
            var v = VitalsOf("heilung", level);
            v.Health = 5;
            Live(v, 60, new VitalsInput(0, false, 20));
            return v.Health - 5;
        }
        float slow = Healed(0.5), usual = Healed(1), fast = Healed(2);
        Assert.True(slow > 0 && System.Math.Abs(usual / slow - 2) < 0.1 && System.Math.Abs(fast / usual - 2) < 0.1, $"halb, gewöhnlich, doppelt: {slow:0.00}, {usual:0.00}, {fast:0.00}");
    }

    [Test, Rule("lauftempo")]
    public static void WalkingFollowsTheRule()
    {
        var world = new Flat();
        double Way(double level, bool sprint, bool sneak)
        {
            var body = new PlayerBody { Position = new Vec3d(0.5, 1, 0.5), Pace = WorldRules.WalkPace(With("lauftempo", level)) };
            for (int i = 0; i < 60; i++) body.Step(world, new MoveInput { Forward = 1, Sprint = sprint, Sneak = sneak }, 1 / 60.0);
            double from = body.Position.Z;
            for (int i = 0; i < 120; i++) body.Step(world, new MoveInput { Forward = 1, Sprint = sprint, Sneak = sneak }, 1 / 60.0);
            return (from - body.Position.Z) / 2;
        }
        Assert.Equal(1.0, WorldRules.WalkPace(new WorldSettings()), "gewöhnlich ist genau 1");
        foreach (var (sprint, sneak, speed) in new[] { (false, false, PlayerBody.WalkSpeed), (true, false, PlayerBody.SprintSpeed), (false, true, PlayerBody.SneakSpeed) })
        {
            double usual = Way(1.5, sprint, sneak), fast = Way(2, sprint, sneak), slow = Way(1.25, sprint, sneak);
            Assert.True(System.Math.Abs(usual - speed) < 0.02, $"gewöhnlich wie immer ({usual:0.00} statt {speed:0.00})");
            Assert.True(System.Math.Abs(fast / usual - 4 / 3.0) < 0.01 && System.Math.Abs(slow / usual - 5 / 6.0) < 0.01, $"langsam {slow:0.00}, gewöhnlich {usual:0.00}, sehr flink {fast:0.00}");
        }
        double Jump(double level)
        {
            var body = new PlayerBody { Position = new Vec3d(0.5, 1, 0.5), Pace = WorldRules.WalkPace(With("lauftempo", level)) };
            double top = 0;
            for (int i = 0; i < 90; i++)
            {
                body.Step(world, new MoveInput { Jump = i is > 5 and < 10 }, 1 / 60.0);
                top = System.Math.Max(top, body.Position.Y);
            }
            return top;
        }
        Assert.True(Jump(1.5) > 2 && Jump(1.5) == Jump(2), "gleich hoch gesprungen");
    }

    /// <summary>Ein Boden aus Stein bis Höhe 1, darüber Luft.</summary>
    private sealed class Flat : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y < 1 ? BlockIds.Stone : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test, Rule("atem")]
    public static void BreathLastsAsLongAsTheRuleSays()
    {
        int Drowns(double level)
        {
            var v = VitalsOf("atem", level);
            for (int s = 1; s < 300; s++)
            {
                var damage = new List<(float, DamageCause Cause)>();
                Live(v, 1, new VitalsInput(0, true, 20), damage);
                if (damage.Any(d => d.Cause == DamageCause.Drowning)) return s;
            }
            return 300;
        }
        int shortest = Drowns(20_000), usual = Drowns(40_000), longest = Drowns(120_000);
        Assert.True(shortest is >= 20 and <= 23 && usual is >= 40 and <= 43 && longest is >= 120 and <= 123, $"{shortest}, {usual} und {longest} Sekunden");
    }

    // ---------------- Zeit und Jahreszeiten ----------------

    [Test, Rule("tageslaenge")]
    public static void DaysPassAsLongAsTheRuleSays()
    {
        double Passed(double minutes)
        {
            using var f = new Field(With("tageslaenge", minutes), floor: false);
            double passed = 0;
            f.Server.HoldForTest(() =>
            {
                double before = f.Server.TotalDays;
                for (int i = 0; i < 1200; i++) f.Server.StepForTest();
                passed = f.Server.TotalDays - before;
            });
            return passed;
        }
        double fast = Passed(24), slow = Passed(96);
        Assert.True(System.Math.Abs(fast * 24 - 1) < 0.02 && System.Math.Abs(slow * 96 - 1) < 0.02, $"eine Minute sind {fast:0.0000} und {slow:0.0000} Tage");
    }

    [Test, Rule("monatslaenge")]
    public static void MonthsAreAsLongAsTheRuleSays()
    {
        int Months(double days)
        {
            using var f = new Field(With("monatslaenge", days), floor: false);
            int before = f.A.Calendar.Month;
            double total = f.A.Calendar.TotalDays;
            f.Server.PassDaysForTest(9);
            f.Until(() => f.A.Calendar.TotalDays > total + 8.5, "neun Tage später");
            return f.A.Calendar.Month - before;
        }
        Assert.Equal(3, Months(3), "bei drei Tagen je Monat sind es drei Monate");
        Assert.Equal(0, Months(30), "bei dreißig noch derselbe");
    }

    [Test, Rule("jahreszeiten")]
    public static void WithoutSeasonsItNeverGetsWinter()
    {
        (double Air, Season Season, double Noon) January(double level)
        {
            using var f = new Field(With("jahreszeiten", level), floor: false);
            f.Server.PassDaysForTest(8 * 9); // Mai bis Januar
            f.Server.SetTimeOfDayForTest(12);
            f.Until(() => f.A.Calendar.Month == 0 && System.Math.Abs(f.A.Calendar.HourOfDay - 12) < 1, "Januar, Mittag");
            Assert.True(f.Say("/zeit") is var t && t.Contains("Winter") == (level == 1), $"/zeit: {t}");
            return (f.Server.TemperatureForTest(f.Feet), f.A.Calendar.Season, f.A.Calendar.SunElevation);
        }
        var with = January(1);
        var without = January(0);
        Assert.True(with.Season == Season.Winter && without.Season == Season.Spring, "Winter nur mit Jahreszeiten");
        Assert.True(without.Air > with.Air + 7, $"und nur dann ist es kalt ({with.Air:0.0} und {without.Air:0.0} °C)");
        Assert.True(without.Noon > with.Noon + 0.2, $"die Sonne steht ohne sie höher ({with.Noon:0.00} und {without.Noon:0.00})");
    }

    [Test, Rule("festzeit")]
    public static void AFixedSeasonLastsAllYear()
    {
        (double Air, Season Season) InJanuary(double month)
        {
            var settings = With("jahreszeiten", 0);
            WorldRules.Find("festzeit")!.Set(settings, month);
            using var f = new Field(settings, floor: false);
            f.Server.PassDaysForTest(8 * 9); // Mai bis Januar
            f.Server.SetTimeOfDayForTest(12);
            f.Until(() => f.A.Calendar.Month == 0 && System.Math.Abs(f.A.Calendar.HourOfDay - 12) < 1, "Januar, Mittag");
            return (f.Server.TemperatureForTest(f.Feet), f.A.Calendar.Season);
        }
        var summer = InJanuary(6);
        var winter = InJanuary(0);
        Assert.True(summer.Season == Season.Summer && winter.Season == Season.Winter, $"auch im Januar {summer.Season} und {winter.Season}");
        Assert.True(summer.Air > winter.Air + 10, $"und so warm oder kalt ({summer.Air:0.0} und {winter.Air:0.0} °C)");
    }

    [Test, Rule("winter")]
    public static void HarshWintersAreColder()
    {
        double Coldest(double level, int month)
        {
            var climate = new Climate(4711, With("winter", level), 0);
            return climate.Temperature(0, WorldConstants.SeaLevel, 0, new GameCalendar(48, 9) { TotalDays = month * 9 + 4.5 });
        }
        Assert.True(Coldest(1, 0) < Coldest(0, 0) - 3, $"Januar hart {Coldest(1, 0):0.0} °C, mild {Coldest(0, 0):0.0} °C");
        Assert.True(System.Math.Abs(Coldest(1, 6) - Coldest(0, 6)) < 0.01, "der Sommer bleibt gleich");
    }

    [Test, Rule("gezeiten")]
    public static void WithoutTidesTheSeaStaysHigh()
    {
        (double Server, double Game, string Said) AtEbb(double level)
        {
            using var f = new Field(With("gezeiten", level), floor: false);
            int month = f.A.Calendar.DaysPerMonth;
            double ebb = Enumerable.Range(0, month * 200).Select(k => month * 2 + k / 200.0).MinBy(t => Tides.DropAt(t, month));
            f.Server.SetTotalDaysForTest(ebb);
            f.Until(() => Math.Abs(f.A.Calendar.TotalDays - ebb) < 0.01, "Niedrigwasser");
            f.A.AdvanceTime(0);
            return (f.Server.TideForTest.Drop, f.A.World.Tide.Drop, f.Say("/zeit"));
        }
        var with = AtEbb(1);
        var without = AtEbb(0);
        Assert.True(with.Server < -1.8 && Math.Abs(with.Server - with.Game) < 0.05, $"Ebbe bei Server {with.Server:0.00} und Spieler {with.Game:0.00}");
        Assert.True(without.Server == 0 && without.Game == 0, $"ohne bleibt das Meer stehen ({without.Server:0.00}, {without.Game:0.00})");
        Assert.True(with.Said.Contains("Nächste") && !without.Said.Contains("Nächste"), $"/zeit: {with.Said} und {without.Said}");
    }

    [Test, Rule("sandsturm")]
    public static void WithoutSandstormsTheDesertStaysClear()
    {
        int Storms(double level)
        {
            using var f = new Field(With("sandsturm", level), floor: false);
            f.Server.NaturalWeatherForTest = true;
            f.Server.RainClimateOverrideForTest = 0.1; f.Say("/zeit"); // ein Takt ist vorbei
            return Enumerable.Range(0, 2000).Count(k => f.Server.SkyForTest(f.Feet.X, f.Feet.Z, 40 + k * 0.1, 30).Sandstorm);
        }
        Assert.True(Storms(1) > 20, "mit der Regel stürmt es in trockenem Land immer wieder");
        Assert.Equal(0, Storms(0), "ohne nie");
    }

    // ---------------- Überleben und Werkzeug ----------------

    [Test, Rule("hunger")]
    public static void HungerFollowsTheRule()
    {
        float Used(double level)
        {
            var v = VitalsOf("hunger", level);
            float before = v.Satiety;
            Live(v, 60, new VitalsInput(0, false, 20));
            return before - v.Satiety;
        }
        float slow = Used(0.25), usual = Used(1), fast = Used(2);
        Assert.True(slow > 0 && System.Math.Abs(usual / slow - 4) < 0.2 && System.Math.Abs(fast / usual - 2) < 0.1, $"{slow:0.0}, {usual:0.0}, {fast:0.0} Sättigung in einer Minute");
    }

    [Test, Rule("verderben")]
    public static void FoodSpoilsAsTheRuleSays()
    {
        using var f = new Field();
        double Now() => f.A.Calendar.TotalDays * Farming.MinutesPerDay;
        double Left() => f.A.Inventory[0].Data - Now();
        f.Server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.HerbYarrow, 1));
        f.Until(() => f.A.Inventory[0].Data > 0, "bekommt seine Frist");
        double usual = Left();
        Assert.True(usual > Farming.MinutesPerDay, $"mehr als ein Tag ({usual:0} Minuten)");

        f.Change("verderben", 2);
        f.Until(() => Left() < usual * 0.6, "doppelt so schnell: die halbe Frist");
        Assert.True(Left() > usual * 0.4, $"und nicht weniger ({Left():0} von {usual:0} Minuten)");
        f.Server.SetSlotForTest("Anna", 1, new ItemStack(ItemIds.HerbYarrow, 1));
        f.Until(() => f.A.Inventory[1].Data > 0, "auch Neues");
        Assert.True(f.A.Inventory[1].Data - Now() < usual * 0.6, "hält nur noch halb so lang");

        f.Change("verderben", 0);
        f.Until(() => f.A.Inventory[0].Data == 0 && f.A.Inventory[1].Data == 0, "ohne Verderben gibt es keine Frist");
        f.Server.PassDaysForTest(100);
        f.Steps(10);
        f.Pump();
        Assert.True(f.A.Inventory[0].Id == ItemIds.HerbYarrow, "nach hundert Tagen noch gut");

        f.Change("verderben", 1);
        f.Until(() => f.A.Inventory[0].Data > 0, "wieder an: fängt frisch an");
        Assert.True(System.Math.Abs(Left() / usual - 1) < 0.1, $"mit der gewöhnlichen Frist ({Left():0} statt {usual:0} Minuten)");
        f.Server.PassDaysForTest(usual / Farming.MinutesPerDay + 1);
        f.Until(() => f.A.Inventory[0].Id != ItemIds.HerbYarrow, "und verdirbt");
    }

    [Test, Rule("haltbarkeit")]
    public static void ToolsAndArmorLastAsLongAsTheRuleSays()
    {
        Assert.Equal(7, WearRules.Points(7, 1, 0.99), "gewöhnlich genau so viele Punkte wie Benutzungen");
        foreach (double factor in new[] { 0.5, 1.5, 2, 4 })
        {
            double sum = 0;
            for (int i = 0; i < 1000; i++) sum += WearRules.Points(1, factor, (i + 0.5) / 1000);
            Assert.True(System.Math.Abs(sum / 1000 - 1 / factor) < 0.01, $"× {factor}: im Mittel {sum / 1000:0.00} Punkte je Benutzung");
        }

        using var f = new Field();
        ushort pick = Metals.Tool(Metal.Copper, MetalTool.Pickaxe);
        ushort leather = ItemRegistry.All.First(d => d.Armor is not null && d.Durability > 100 && ArmorRules.ZoneOf(d.Id) is null && ArmorRules.SlotOf(d.Id) >= 0).Id;
        int slot = ArmorRules.SlotOf(leather);
        var spots = Enumerable.Range(0, 40).Select(i => f.Feet.Offset(1 + i % 4, i / 4 % 2, -2 + i / 8)).ToList();
        (int Tool, int Armor) Used(double level)
        {
            f.Change("haltbarkeit", level);
            f.Server.SetSlotForTest("Anna", 0, new ItemStack(pick, 1, 0));
            f.Server.SetArmorForTest("Anna", slot, leather);
            f.Server.SetBlocks([.. spots.Select(p => (p, BlockIds.Granite))]);
            f.Until(() => f.A.Inventory[0] is { Data: 0 } s && s.Id == pick && f.A.Armor[slot] is { Data: 0 } a && a.Id == leather && spots.All(p => f.A.World.GetBlock(p) == BlockIds.Granite), "vierzig Blöcke Granit");
            f.A.SelectSlot(0);
            foreach (var p in spots)
            {
                f.A.RequestBreak(p);
                f.Until(() => f.A.World.GetBlock(p) == BlockIds.Air, "abgebaut");
                f.Server.SetHealthForTest("Anna", 15);
                f.Server.AttackPlayerForTest("Anna", Combat.GraceFrom / 2, f.Feet.Offset(3, 0, 0).Center, DamageType.Blunt); // zu wenig, um kurz unverwundbar zu machen: jeder zählt
            }
            f.Steps(0.5);
            f.Pump();
            return (f.A.Inventory[0].Data, f.A.Armor[slot].Data);
        }
        var usual = Used(1);
        Assert.Equal(40, usual.Tool, "gewöhnlich: ein Punkt je Block");
        Assert.True(usual.Armor > 0, $"und die Kleidung leidet mit ({usual.Armor})");
        var half = Used(0.5);
        Assert.Equal((80, usual.Armor * 2), half, "halbe Haltbarkeit: alles doppelt");
        var twice = Used(2);
        Assert.True(twice.Tool is > 6 and < 34 && twice.Armor < usual.Armor * 0.9, $"doppelte Haltbarkeit: etwa die Hälfte ({twice.Tool} und {twice.Armor})");
    }

    [Test, Rule("abbautempo")]
    public static void DiggingFollowsTheRule()
    {
        var pick = ItemRegistry.Tool(Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
        var axe = ItemRegistry.Tool(Metals.Tool(Metal.Copper, MetalTool.Axe));
        foreach (var (block, tool) in new[] { (BlockIds.Granite, pick), (BlockIds.Dirt, null), (BlockIds.Log, axe) })
        {
            var def = BlockRegistry.Get(block);
            double usual = BlockDrops.BreakSeconds(def, tool), half = BlockDrops.BreakSeconds(def, tool, 0.5), fast = BlockDrops.BreakSeconds(def, tool, 2);
            Assert.True(usual == BlockDrops.BreakSeconds(def, tool, new WorldSettings().ToolMiningSpeed), "gewöhnlich wie immer");
            Assert.True(System.Math.Abs(half - usual * 2) < 1e-9 && System.Math.Abs(fast - usual / 2) < 1e-9, $"{def.Name}: {half:0.00}, {usual:0.00}, {fast:0.00} Sekunden");
        }
    }

    [Test, Rule("setzlinge")]
    public static void SaplingsGrowAsTheRuleSays()
    {
        using var f = new Field();
        var at = f.Feet.Offset(3, 0, 0);
        double Left() => f.Server.BlockTimerHoursLeftForTest(at) ?? -1;
        f.Server.SetBlocks((at.Offset(0, -1, 0), Soil.Grass(2)), (at, BlockIds.Sapling));
        f.Until(() => f.A.World.GetBlock(at) == BlockIds.Sapling, "Setzling");
        f.Server.SetBlockTimerForTest(at, 200);
        double usual = Left();
        Assert.True(System.Math.Abs(usual - 200) < 1, $"noch {usual:0} Stunden");
        f.Change("setzlinge", 4);
        Assert.True(System.Math.Abs(Left() - 50) < 1, $"viermal so schnell: noch {Left():0} Stunden");
        f.Change("setzlinge", 0.5);
        Assert.True(System.Math.Abs(Left() - 400) < 3, $"halb so schnell: noch {Left():0} Stunden");

        // auch, was erst danach gepflanzt wird: gewöhnlich 10 bis 18 Tage
        double Planted(double level)
        {
            f.Change("setzlinge", level);
            f.Server.SetBlocks((at, BlockIds.Air));
            f.Server.SetSlotForTest("Anna", 0, new ItemStack(BlockIds.Sapling, 1));
            f.Until(() => f.A.World.GetBlock(at) == BlockIds.Air && f.A.Inventory[0].Id == BlockIds.Sapling, "Setzling in der Hand");
            f.A.SelectSlot(0);
            f.A.RequestPlace(at);
            f.Until(() => f.A.World.GetBlock(at) == BlockIds.Sapling, "gepflanzt");
            return Left() / 24;
        }
        double fast = Planted(4), slow = Planted(0.5);
        Assert.True(fast is >= 2.4 and <= 4.6 && slow is >= 19.5 and <= 36.5, $"neu gepflanzt: {fast:0.0} und {slow:0.0} Tage");
    }

    [Test, Rule("kaelte")]
    public static void ColdStartsLaterWithTheRule()
    {
        float Body(double level, double felt)
        {
            var v = VitalsOf("kaelte", level);
            Live(v, 60, new VitalsInput(0, false, felt));
            return v.BodyTemperature;
        }
        Assert.True(Body(0, -3) < Vitals.NormalBodyTemperature, "bei −3 °C kühlt man gewöhnlich aus");
        Assert.Equal(Vitals.NormalBodyTemperature, Body(10, -3), "mit 10 Grad mehr nicht");
        Assert.True(Body(10, -13) == Body(0, -3), "dafür bei −13 °C genauso");
    }

    [Test, Rule("kellerfelder")]
    public static void CropsUnderTheEarthGrowOnlyWithTheRule()
    {
        ushort Grown(double level)
        {
            using var f = new Field(With("kellerfelder", level));
            BlockPos field = f.Feet.Offset(3, -1, 0), plant = field.Offset(0, 1, 0);
            var blocks = new List<(BlockPos, ushort)> { (field, Soil.Farmland(2)), (plant, BlockIds.Carrot0), (field.Offset(1, 0, 0), BlockIds.Water) };
            for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dy = 1; dy <= 2; dy++)
                if (dy == 2 || dx != 0 || dz != 0) blocks.Add((field.Offset(dx, dy, dz), BlockIds.Stone));
            f.Server.SetBlocks([.. blocks]);
            f.Until(() => f.A.World.GetBlock(plant) == BlockIds.Carrot0 && f.A.World.GetBlock(plant.Offset(0, 1, 0)) == BlockIds.Stone, "Beet im Keller");
            f.Server.AdvanceFarmlandForTest(field, 20 * 24, temperature: 20); // eine Stufe dauert verschieden lang, zehn Tage reichten manchmal nicht
            return f.Server.BlockForTest(plant);
        }
        Assert.Equal(BlockIds.Carrot0, Grown(0), "ohne: Im Keller wächst nichts");
        Assert.True(Grown(1) > BlockIds.Carrot0, "mit: wächst auch dort");
    }

    // ---------------- Gefahren, Tiere und Monster ----------------

    [Test, Rule("feuer")]
    public static void FireSpreadsOnlyWithTheRule()
    {
        using var f = new Field();
        f.A.SendChat("/wetter klar");
        var grass = Enumerable.Range(0, 5).Select(i => f.Feet.Offset(2 + i, 0, 0)).ToList();
        void Plant()
        {
            f.Server.SetBlocks([.. grass.Select(p => (p.Offset(0, -1, 0), Soil.Grass(Soil.DefaultTier))), .. grass.Select(p => (p, BlockIds.TallGrass))]);
            f.Until(() => grass.All(p => f.A.World.GetBlock(p) == BlockIds.TallGrass), "fünf Halme");
        }
        Plant();
        f.Change("feuer", 0);
        f.Server.KindleForTest(grass[0]);
        f.Steps(10);
        Assert.Equal(0, f.Server.BlazeCountForTest, "ohne die Regel brennt nichts an");
        f.Change("feuer", 1);
        f.Server.KindleForTest(grass[0]);
        Assert.True(f.Server.BlazeCountForTest > 0, "mit ihr brennt es");
        f.Steps(60, () => f.Server.BlockForTest(grass[1]) != BlockIds.TallGrass);
        Assert.True(f.Server.BlockForTest(grass[1]) != BlockIds.TallGrass, "und greift auf den nächsten Halm über");
        Plant();
        f.Server.KindleForTest(grass[2]);
        f.Change("feuer", 0);
        Assert.Equal(0, f.Server.BlazeCountForTest, "ausgeschaltet erlischt es sofort");
    }

    [Test, Rule("kreaturen")]
    public static void CreaturesAttackOnlyWhenTheRuleSays()
    {
        using var f = new Field();
        f.Server.SetTimeOfDayForTest(23);
        int? Prey(double level)
        {
            f.Change("kreaturen", level);
            f.Server.SetHealthForTest("Anna", 15);
            int wolf = f.Server.SpawnWildForTest(EntityKind.Wolf, f.Feet.Offset(6, 0, 0).Center);
            f.Steps(8, () => f.Server.AnimalMoodForTest(wolf)?.Target is not null);
            int? target = f.Server.AnimalMoodForTest(wolf)?.Target;
            f.Server.RemoveCreatureForTest(wolf);
            return target;
        }
        Assert.True(Prey(0) is not null, "angriffslustig: Der Wolf geht auf Anna los");
        Assert.True(Prey(1) is null, "friedlich: nicht");
        Assert.True(Prey(2) is null, "keine Monster: auch nicht");

        f.Server.SetHealthForTest("Anna", 15);
        f.Change("kreaturen", 1);
        Assert.True(f.Server.SpawnMonsterForTest(EntityKind.Crawler, f.Feet.Offset(6, 0, 0).Center), "friedlich gibt es Monster");
        f.Until(() => f.A.Entities.Values.Any(e => e.Kind == EntityKind.Crawler), "eines steht da");
        f.Change("kreaturen", 2);
        f.Server.SpawnAnimalsForTest(1);
        Assert.True(f.Server.CreaturesNearForTest(f.Feet.Center, 60).All(c => c.Kind != EntityKind.Crawler), "keine Monster: Es verschwindet");
    }

    /// <summary>Friedlich fängt niemand an: Dann hält auch kein Wolf in der Nähe vom Schlafen ab, nur ein gereizter.</summary>
    [Test]
    public static void PeacefulPredatorsLetYouSleep()
    {
        using var f = new Field(With("kreaturen", 1));
        var bed = f.Feet.Offset(2, 0, 0);
        SleepTests.Put(f.Server, f.A, bed, BlockIds.StrawBag, 0, f.Pump);
        int wolf = f.Server.SpawnWildForTest(EntityKind.Wolf, f.Feet.Offset(6, 0, 2).Center);
        SleepTests.Sleep(f.Server, f.A, "Anna", bed, f.Pump);
        f.Steps(3);
        Assert.True(f.Server.IsSleepingForTest("Anna"), "schläft neben dem friedlichen Wolf");
        SleepTests.Wake(f.Server, f.A, "Anna", f.Pump);
        f.Until(() => f.A.Entities.ContainsKey(wolf), "der Wolf ist noch da");
        f.Change("kreaturen", 0);
        f.Server.SetTimeOfDayForTest(23);
        f.Events.Clear();
        f.A.UseBlock(bed);
        f.Until(() => f.Events.OfType<ClientEvent.Chat>().Any(c => c.Text.Contains("Wolf")), "angriffslustig hält er vom Schlafen ab");
    }

    [Test, Rule("staerke")]
    public static void AttacksHurtAsMuchAsTheRuleSays()
    {
        using var f = new Field();
        f.Server.SetTimeOfDayForTest(23);
        float Bite(double level)
        {
            f.Change("staerke", level);
            f.Server.SetHealthForTest("Anna", 15);
            f.Until(() => f.A.Stats!.Health > 14.9f, "gesund");
            f.Server.SpawnWildForTest(EntityKind.Wolf, f.Feet.Offset(2, 0, 0).Center);
            float after = 15;
            f.Until(() => (after = f.A.Stats!.Health) < 14.8f, "gebissen", 30000);
            f.Server.RemoveCreaturesNearForTest(f.Feet.Center, 30);
            return 15 - after;
        }
        float weak = Bite(0.5), usual = Bite(1);
        Assert.True(System.Math.Abs(usual / weak - 2) < 0.15, $"halb so stark {weak:0.00}, gewöhnlich {usual:0.00} Leben");
    }

    [Test, Rule("monsterstaerke")]
    public static void MonstersHurtAsMuchAsTheirOwnRuleSays()
    {
        using var f = new Field();
        f.Server.SetTimeOfDayForTest(23);
        float Bite(EntityKind kind)
        {
            f.Server.SetHealthForTest("Anna", 15);
            f.Until(() => f.A.Stats!.Health > 14.9f, "gesund");
            f.Server.SpawnWildForTest(kind, f.Feet.Offset(2, 0, 0).Center);
            float after = 15;
            f.Until(() => (after = f.A.Stats!.Health) < 14.8f, "gebissen", 30000);
            f.Server.RemoveCreaturesNearForTest(f.Feet.Center, 30);
            return 15 - after;
        }
        f.Change("monsterstaerke", 0.5);
        float weak = Bite(EntityKind.Crawler), wolf = Bite(EntityKind.Wolf);
        f.Change("monsterstaerke", 1.0);
        float usual = Bite(EntityKind.Crawler), same = Bite(EntityKind.Wolf);
        Assert.True(System.Math.Abs(usual / weak - 2) < 0.15, $"Klüftling: halb so stark {weak:0.00}, gewöhnlich {usual:0.00} Leben");
        Assert.True(System.Math.Abs(same - wolf) < 0.15, $"dem Wolf ist es gleich ({wolf:0.00} und {same:0.00})");
    }

    /// <summary>In Welten von früher galt eine Stufe für beide: Sie gilt weiter, bis eine von beiden geändert wird.</summary>
    [Test]
    public static void InOldWorldsMonstersKeepTheStrengthOfTheAnimals()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize<WorldSettings>("{\"CreatureStrength\":2}")!;
        var (animals, monsters) = (WorldRules.Find("staerke")!, WorldRules.Find("monsterstaerke")!);
        Assert.Equal(2.0, monsters.Get(old), "die Monster schlagen zu wie bisher");
        animals.Set(old, 0.5);
        Assert.True(animals.Get(old) == 0.5 && monsters.Get(old) == 2, "die Tiere zu schonen ändert an den Monstern nichts");
        monsters.Set(old, 1);
        Assert.True(animals.Get(old) == 0.5 && monsters.Get(old) == 1, "und umgekehrt");
        var again = System.Text.Json.JsonSerializer.Deserialize<WorldSettings>(System.Text.Json.JsonSerializer.Serialize(old))!;
        Assert.True(again == old, "gespeichert und geladen dasselbe");
    }

    [Test, Rule("monsterzahl")]
    public static void AsManyMonstersComeAsTheRuleSays()
    {
        int Monsters(double number)
        {
            using var f = new Field(With("monsterzahl", number));
            f.Server.PassDaysForTest(3);
            f.Server.SetTimeOfDayForTest(23.5);
            f.Server.SpawnAnimalsForTest(3000);
            return f.Server.CreaturesNearForTest(f.Feet.Center, 100).Count(c => Creatures.Get(c.Kind).Category == CreatureCategory.Monster);
        }
        int few = Monsters(0.5), many = Monsters(2);
        Assert.True(few > 0 && few <= GameServer.MonstersPerPlayer / 2 + 2 && many > few && many <= GameServer.MonstersPerPlayer * 2 + 2, $"halb so viele: {few}, doppelt so viele: {many}");
    }

    [Test, Rule("schonfrist")]
    public static void NoMonstersComeInTheGraceDays()
    {
        // StructureLifeTests prüft dasselbe an den Bauwerken; hier das freie Land bei Nacht
        int Monsters(double days, double passed)
        {
            using var f = new Field(With("schonfrist", days));
            f.Server.PassDaysForTest(passed);
            f.Server.SetTimeOfDayForTest(23.5);
            f.Server.SpawnAnimalsForTest(600);
            return f.Server.CreaturesNearForTest(f.Feet.Center, 100).Count(c => Creatures.Get(c.Kind).Category == CreatureCategory.Monster);
        }
        int without = Monsters(0, 2), within = Monsters(5, 2), after = Monsters(5, 7);
        Assert.True(without > 0 && within == 0 && after > 0, $"ohne Schonfrist {without}, mittendrin {within}, danach {after}");
    }

    // ---------------- Land und Bodenschätze ----------------

    [Test, Rule("startklima")]
    public static void TheStartLiesInTheChosenClimate()
    {
        double Mean(double level)
        {
            using var f = new Field(With("startklima", level), floor: false);
            return f.Server.MeanTemperatureForTest(f.Feet.X, f.Feet.Z);
        }
        double hot = Mean(0), usual = Mean(2), icy = Mean(4);
        Assert.True(hot > usual + 10 && usual > icy + 10, $"heiß {hot:0}, gemäßigt {usual:0}, eisig {icy:0} °C im Jahresmittel");
    }

    [Test, Rule("startkreis")]
    public static void PlayersWakeUpScatteredInTheCircle()
    {
        List<Vec3d> Starts(double level, bool scatter, int count)
        {
            var starts = new List<Vec3d>();
            using var f = new Field(With("startkreis", level), scatter: scatter, floor: false, name: "Anna");
            starts.Add(f.A.StartPosition);
            for (int i = 1; i < count; i++)
            {
                if (scatter && level > 0) f.Until(() => f.Server.StartPlacesForTest > 0, "die nächste Stelle liegt bereit", 60000);
                using var other = f.Join("Gast" + i);
                starts.Add(other.StartPosition);
                var feet = other.StartPosition.ToBlockPos();
                Assert.Eventually(() => other.World.HasChunk(feet.Chunk) && other.World.HasChunk(feet.Offset(0, -1, 0).Chunk), () => other.Poll(_ => { }), "Chunk am Start");
                ushort ground = other.World.GetBlock(feet.Offset(0, -1, 0));
                Assert.True(BlockRegistry.IsSolid(ground) && BlockRegistry.Get(ground).Material is not (BlockMaterial.Leaves or BlockMaterial.Wood), $"steht auf {BlockRegistry.Get(ground).Name}");
                Assert.True(!BlockRegistry.IsSolid(other.World.GetBlock(feet)) && !BlockRegistry.IsLiquid(other.World.GetBlock(feet)), "im Freien und im Trockenen");
            }
            // auch nach dem Tod ohne Bett
            if (scatter && level > 0) f.Until(() => f.Server.StartPlacesForTest > 0, "die nächste Stelle liegt bereit", 60000);
            f.Server.HurtPlayerForTest("Anna", 1000);
            f.Until(() => f.A.IsDead, "tot");
            f.Events.Clear();
            f.A.Respawn();
            f.Until(() => !f.A.IsDead, "lebt wieder");
            starts.Add(f.Server.PositionForTest("Anna")!.Value);
            return starts;
        }
        double Spread(List<Vec3d> at) => at.Max(a => at.Max(b => (new Vec3d(a.X, 0, a.Z) - new Vec3d(b.X, 0, b.Z)).Length));
        var usual = Starts(50, scatter: true, 7);
        Assert.True(Spread(usual) is > 10 and <= 101.5, $"50 Blöcke: höchstens {Spread(usual):0} auseinander");
        Assert.True(usual.Select(p => p.ToBlockPos()).Distinct().Count() >= usual.Count - 1, "jeder woanders");
        var wide = Starts(1000, scatter: true, 5);
        Assert.True(Spread(wide) is > 150 and <= 2001.5, $"1000 Blöcke: höchstens {Spread(wide):0} auseinander");
        Assert.True(Spread(Starts(0, scatter: true, 3)) < 0.01, "0: immer dieselbe Stelle");
        Assert.True(Spread(Starts(50, scatter: false, 3)) < 0.01, "Tests und Probelauf bekommen immer dieselbe Stelle");
        Console.WriteLine($"    50 Blöcke: bis {Spread(usual):0} auseinander, 1000 Blöcke: bis {Spread(wide):0}");
    }

    [Test, Rule("waerme")]
    public static void TheWorldIsWarmerOrColder()
    {
        double Mean(double level) => new Climate(4711, With("waerme", level), 0).MeanTemperature(300, 300);
        Assert.True(System.Math.Abs(Mean(0.5) + 10 - Mean(1)) < 0.01 && System.Math.Abs(Mean(1.25) - 5 - Mean(1)) < 0.01, $"{Mean(0.5):0.0}, {Mean(1):0.0}, {Mean(1.25):0.0} °C");
        // auch dort, wo es ohnehin friert: wärmer heißt überall wärmer
        double Icy(double level)
        {
            var s = With("waerme", level);
            s.StartingClimate = StartingClimate.Icy;
            return new Climate(4711, s, 0).MeanTemperature(300, 300);
        }
        Assert.True(Icy(1.5) > Icy(1) + 9, $"im Eis {Icy(1):0.0} und {Icy(1.5):0.0} °C");
    }

    private const int Middle = WorldConstants.DefaultWorldSize / 2;

    private static TerrainGenerator Land(string key, double level) => new(4711) { Options = WorldGenOptions.From(With(key, level)) };

    [Test, Rule("regen")]
    public static void RainMakesTheLandWetterOrDrier()
    {
        double Rain(double level)
        {
            var gen = Land("regen", level);
            double sum = 0;
            for (int i = 0; i < 400; i++) sum += gen.Rain(Middle + i % 20 * 200, Middle + i / 20 * 200, 120);
            return sum / 400;
        }
        double dry = Rain(0.5), usual = Rain(1), wet = Rain(1.5);
        Assert.True(dry < usual * 0.75 && wet > usual * 1.2, $"trocken {dry:0}, gewöhnlich {usual:0}, feucht {wet:0} von 255");
    }

    [Test, Rule("wald")]
    public static void ForestsAreThickerOrThinner()
    {
        // Gemessen am Land, das dichter Wald bedeckt: Die Zahl der Bäume sagt wenig, denn im dichten Wald stehen größere weiter auseinander
        int Woods(double level)
        {
            var gen = Land("wald", level);
            return Enumerable.Range(0, 900).Count(i => gen.WarmthAt(Middle + i % 30 * 263, Middle + i / 30 * 263) > 0.7);
        }
        int few = Woods(-1), usual = Woods(0), many = Woods(1);
        Assert.True(few < usual * 0.3 && many > usual * 1.3, $"dichter Wald: kaum {few}, gewöhnlich {usual}, überall {many} von 900 Stellen");
    }

    [Test, Rule("erz")]
    public static void TheGroundHoldsMoreOrLessOre()
    {
        int Deposits(double level) => Land("erz", level).DepositsNear(Middle, Middle, 1500).Count;
        int few = Deposits(0.5), usual = Deposits(1), many = Deposits(3);
        Assert.True(System.Math.Abs(few / (double)usual - 0.5) < 0.12 && System.Math.Abs(many / (double)usual - 3) < 0.4, $"{few}, {usual}, {many} Lagerstätten");
    }

    /// <summary>Lose Brocken dieser Art über flachen Lagerstätten nahe der Mitte.</summary>
    private static int Loose(TerrainGenerator gen, DepositKind kind, params ushort[] hints)
    {
        int found = 0;
        var spots = gen.DepositsNear(Middle, Middle, 2500).Where(d => d.Kind == kind && gen.SurfaceHeight(d.X, d.Z) - d.Y <= TerrainGenerator.HintDepth)
            .Select(d => (X: d.X >> 5, Z: d.Z >> 5)).Distinct().Take(12);
        foreach (var (cx, cz) in spots)
        {
            var heights = new HashSet<int>();
            for (int i = 0; i < 64; i++) heights.Add(gen.SurfaceHeight(cx * 32 + i % 8 * 4 + 2, cz * 32 + i / 8 * 4 + 2) + 1 >> 5);
            foreach (int cy in heights)
            {
                var chunk = gen.Generate(new ChunkPos(cx, cy, cz));
                for (int y = 0; y < 32; y++)
                for (int z = 0; z < 32; z++)
                for (int x = 0; x < 32; x++)
                    if (hints.Contains(chunk.Get(x, y, z))) found++;
            }
        }
        return found;
    }

    [Test, Rule("kupfer")]
    public static void CopperLiesAroundAsOftenAsTheRuleSays()
    {
        int Copper(double level) => Loose(Land("kupfer", level), DepositKind.Copper, BlockIds.LooseCopper, Minerals.LooseMalachite);
        int none = Copper(0), usual = Copper(0.12), often = Copper(0.5);
        Assert.True(none == 0 && usual > 0 && often > usual * 2.5, $"nie {none}, gewöhnlich {usual}, sehr oft {often} Kupferbrocken");
        int tin = Loose(Land("kupfer", 0), DepositKind.Tin, BlockIds.LooseTin), tinUsual = Loose(Land("kupfer", 0.12), DepositKind.Tin, BlockIds.LooseTin);
        Assert.Equal(tinUsual, tin, "am Zinn ändert das nichts");
    }

    [Test, Rule("zinn")]
    public static void TinLiesAroundAsOftenAsTheRuleSays()
    {
        int Tin(double level) => Loose(Land("zinn", level), DepositKind.Tin, BlockIds.LooseTin);
        int none = Tin(0), usual = Tin(0.007), often = Tin(0.05);
        Assert.True(none == 0 && usual > 0 && often > usual * 3, $"nie {none}, gewöhnlich {usual}, sehr oft {often} Zinnbrocken");
    }

    /// <summary>Mit den Vorgaben entsteht genau die Landschaft, die ein Generator ohne Regeln erzeugt.</summary>
    [Test]
    public static void DefaultRulesLeaveTheLandAsItIs()
    {
        Assert.Equal(new WorldGenOptions(Geology: new WorldSettings().GeologicActivity), WorldGenOptions.From(new WorldSettings()), "alle Faktoren genau 1, Erdwärme wie in VS");
        Assert.Equal(1.0, new WorldGenOptions().Loose(BlockIds.LooseCopper), "Kupfer");
        Assert.Equal(1.0, new WorldGenOptions().Loose(BlockIds.LooseIron), "Eisen");
        var options = new WorldGenOptions(LooseCopper: 3, LooseTin: 2);
        Assert.True(options.Loose(BlockIds.LooseCopper) == 3 && options.Loose(Minerals.LooseMalachite) == 3 && options.Loose(BlockIds.LooseTin) == 2, "die Regeln gelten für jede Sorte ihres Metalls");
        Assert.True(new[] { BlockIds.LooseIron, Minerals.LooseLimonite, Minerals.LooseMagnetite, Minerals.LooseZinc, Minerals.LooseBismuth, Minerals.LooseLignite }.All(id => options.Loose(id) == 1), "für die übrigen Erze gibt es keine Regel");
        // Lava und heiße Quellen kommen mit der Erdwärme dazu (eigener Test), sonst bleibt alles gleich
        TerrainGenerator plain = new(4711), ruled = new(4711) { Options = WorldGenOptions.From(new WorldSettings()) with { Geology = 0 } };
        for (int i = 0; i < 24; i++)
        {
            int cx = (Middle >> 5) + i % 6 * 7, cz = (Middle >> 5) + i / 6 * 7, cy = plain.SurfaceHeight(cx * 32 + 16, cz * 32 + 16) >> 5;
            Chunk a = plain.Generate(new ChunkPos(cx, cy, cz)), b = ruled.Generate(new ChunkPos(cx, cy, cz));
            for (int y = 0; y < 32; y++)
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 32; x++)
                Assert.True(a.Get(x, y, z) == b.Get(x, y, z), $"Chunk {cx} {cy} {cz}, Block {x} {y} {z}");
        }
    }

    // ---------------- Karte ----------------

    /// <summary>Was die Karte dann tut und lässt, prüfen MapTests und MapMarkTests; hier, dass jede Regel dort ankommt.</summary>
    [Test, Rule("karte"), Rule("kartenfarbe"), Rule("koordinaten")]
    public static void MapRulesReachTheGame()
    {
        using var f = new Field(floor: false);
        foreach (bool on in new[] { false, true })
        {
            f.Change("karte", on ? 1 : 0);
            Assert.True(f.A.MapAllowed == on, $"Karte erlaubt: {on}");
            f.Change("kartenfarbe", on ? 1 : 0);
            Assert.True(f.A.MapColor == on, $"in Farbe: {on}");
            f.Change("koordinaten", on ? 1 : 0);
            Assert.True(f.A.MapCoordinates == on, $"Koordinaten: {on}");
        }
    }

    [Test, Rule("landrecht")]
    public static void LandIsOnlyClaimedIfTheRuleSaysSo()
    {
        using var f = new Field(floor: false);
        f.Change("landrecht", 0);
        Assert.True(f.Say("/land claim new").Contains("abgeschaltet"), "aus: niemand beansprucht etwas");
        f.Change("landrecht", 1);
        Assert.True(!f.Say("/land claim new").Contains("abgeschaltet"), "an: es geht wieder");
    }

    // ---------------- Welteinstellungen aus Vintage Story (Paket Modes) ----------------

    [Test, Rule("spielmodus")]
    public static void NewPlayersStartInTheChosenGameMode()
    {
        foreach (double level in new[] { 1.0, 2 })
        {
            using var f = new Field(With("spielmodus", level), floor: false);
            f.Until(() => f.A.Stats is not null && f.A.Creative == (level == 2), level == 2 ? "kreativ" : "überleben");
            f.Steps(1);
            f.Pump();
            Assert.True(f.A.Creative == (level == 2), "und dabei bleibt es");
        }
    }

    [Test, Rule("schnee")]
    public static void SnowOnlyStaysIfTheRuleSaysSo()
    {
        foreach (double level in new[] { 0.0, 1 })
        {
            using var f = new Field(With("schnee", level));
            f.Server.AirTemperatureForTest = -5;
            f.Say("/wetter regen");
            f.Until(() => f.A.Weather is { Snowing: true }, "es schneit");
            BlockPos at = f.Feet.Offset(3, 0, 0), mark = f.Feet.Offset(4, 0, 0);
            f.Server.SetBlocks([.. Enumerable.Range(5, 40).Select(up => (at.Offset(0, up, 0), BlockIds.Air))]); // kein Laub darüber
            f.Server.SettleSnowForTest(f.Feet, 4);
            f.Server.SetBlocks((mark, BlockIds.Stone)); // danach: alles Schneien ist gerechnet
            f.Until(() => f.A.World.GetBlock(mark) == BlockIds.Stone, "gerechnet");
            Assert.Equal(level == 1 ? BlockIds.SnowLayer : BlockIds.Air, f.A.World.GetBlock(at), level == 1 ? "es liegt Schnee" : "nichts bleibt liegen");
        }
    }

    [Test, Rule("wasserquellen")]
    public static void WaterCanOnlyBeCarriedAwayIfTheRuleSaysSo()
    {
        foreach (double level in new[] { 0.0, 1 })
        {
            using var f = new Field(With("wasserquellen", level));
            var water = f.Feet.Offset(2, -1, 0);
            f.Server.SetBlocks((water, BlockIds.Water));
            f.Server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.Bucket, 1));
            f.A.SelectSlot(0);
            f.Until(() => f.A.World.GetBlock(water) == BlockIds.Water && f.A.Inventory[0].Id == ItemIds.Bucket, "Wasser und Eimer");
            f.A.UseBlock(water);
            f.Until(() => Barrels.LitersIn(f.A.Inventory[0]) == Barrels.BucketLiters, "geschöpft");
            f.Steps(1);
            f.Pump();
            f.Until(() => f.A.World.GetBlock(water) == (level == 1 ? BlockIds.Air : BlockIds.Water), level == 1 ? "die Quelle geht mit" : "die Quelle bleibt");
        }
    }

    [Test, Rule("meisseln")]
    public static void ChiselingCanBeTurnedOff()
    {
        ushort chisel = ItemRegistry.All.First(d => ItemRegistry.Tool(d.Id)?.Kind == ToolKind.Chisel).Id;
        ushort hammer = ItemRegistry.All.First(d => ItemRegistry.Tool(d.Id)?.Kind == ToolKind.Hammer).Id;
        foreach (double level in new[] { 0.0, 1 })
        {
            using var f = new Field(With("meisseln", level));
            var target = f.Feet.Offset(1, 1, 1);
            f.Server.SetBlocks((target, BlockIds.Stone));
            f.Server.SetSlotForTest("Anna", 0, new ItemStack(chisel, 1));
            f.Server.SetOffHandForTest("Anna", new ItemStack(hammer, 1));
            f.A.SelectSlot(0);
            f.Until(() => f.A.World.GetBlock(target) == BlockIds.Stone && f.A.Inventory[0].Id == chisel && f.A.OffHand.Id == hammer, "Stein, Meißel, Hammer");
            f.Events.Clear();
            f.A.Chisel(target, 3, 15, 3, 1);
            if (level == 1) f.Until(() => f.A.World.ShapeAt(target) is not null, "gemeißelt");
            else
            {
                f.Until(() => f.Events.OfType<ClientEvent.Chat>().Any(c => c.Text == "In dieser Welt wird nicht gemeißelt."), "er sagt, warum nicht");
                Assert.Equal(BlockIds.Stone, f.A.World.GetBlock(target), "der Stein bleibt");
            }
        }
    }

    [Test, Rule("nahsuche")]
    public static void TheNodeSearchReachesAsFarAsTheRuleSays()
    {
        foreach (double level in new[] { 4.0, 8 })
        {
            using var f = new Field(With("nahsuche", level));
            var rock = f.Feet.Offset(0, -1, 0);
            f.Server.SetBlocks((f.Feet.Offset(7, 0, 0), OreIds.SylviteOre));
            f.Server.SetSlotForTest("Anna", 0, new ItemStack(OreIds.Pick(Metal.Copper), 1));
            f.A.SelectSlot(0);
            f.Until(() => f.A.World.GetBlock(f.Feet.Offset(7, 0, 0)) == OreIds.SylviteOre && f.A.Inventory[0].Id == OreIds.Pick(Metal.Copper), "Erz und Hacke");
            f.Events.Clear();
            f.A.UseBlock(rock);
            f.Until(() => f.Events.OfType<ClientEvent.Chat>().Any(), "Antwort der Suche");
            f.Steps(0.5);
            f.Pump();
            Assert.Equal(level == 8, f.Events.OfType<ClientEvent.Chat>().Any(c => c.Text.Contains("Sylvin")), $"sieben Blöcke weit bei Reichweite {level}");
        }
        using var off = new Field(With("nahsuche", 0), floor: false);
        Assert.Equal(0, off.Rules.PropickNodeSearchRadius, "aus kommt im Spiel an");
    }

    [Test, Rule("auktion")]
    public static void TheAuctionHouseCanBeClosedByTheRule()
    {
        using var f = new Field(floor: false);
        Assert.True(f.Say("/auktion").StartsWith("Auktionshaus:"), "offen");
        f.Change("auktion", 0);
        Assert.Equal("Das Auktionshaus ist geschlossen.", f.Say("/auktion"), "geschlossen");
        f.Change("auktion", 1);
        Assert.True(f.Say("/auktion").StartsWith("Auktionshaus:"), "wieder offen");
    }

    [Test, Rule("blitzfeuer")]
    public static void LightningOnlyStartsFiresIfTheRuleSaysSo()
    {
        foreach (double level in new[] { 0.0, 1 })
        {
            using var f = new Field(With("blitzfeuer", level));
            var cube = new List<BlockPos>();
            for (int y = 0; y < 2; y++)
            for (int z = 2; z < 4; z++)
            for (int x = 6; x < 8; x++) cube.Add(f.Feet.Offset(x, y, z));
            f.Server.SetBlocks([.. cube.Select(p => (p, BlockIds.Log))]);
            f.Until(() => cube.All(p => f.A.World.GetBlock(p) == BlockIds.Log), "Stapel");
            int blazes = 0;
            for (int i = 0; i < 8 && blazes == 0; i++)
            {
                f.Server.StrikeForTest(f.Feet.X + 7, f.Feet.Z + 3);
                f.Server.HoldForTest(() => blazes = f.Server.BlazeCountForTest);
            }
            Assert.Equal(level == 1, blazes > 0, level == 1 ? "es brennt" : "nichts brennt");
        }
    }

    /// <summary>Ebene mit Boden bei 0 und Wasser darüber bis 2.</summary>
    private sealed class Pool : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y <= 0 ? BlockIds.Stone : y <= 2 ? BlockIds.Water : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test, Rule("tierschwimmen")]
    public static void AnimalsSwimAsFastAsTheRuleSays()
    {
        double Swum(double level)
        {
            var body = new EntityBody(0.4, 1) { Position = new Vec3d(0.5, 1.5, 0.5), Swimming = new SwimPace { Value = With("tierschwimmen", level).CreatureSwimSpeed } };
            for (int i = 0; i < 40; i++) body.Step(new Pool(), 1, 0, 2, false, 0.05);
            return body.Position.X - 0.5;
        }
        Assert.True(Swum(0.25) < Swum(1) * 0.4 && Swum(1.5) > Swum(1) * 1.3, $"sehr langsam {Swum(0.25):0.00}, gewöhnlich {Swum(1):0.00}, flink {Swum(1.5):0.00}");
        using var f = new Field(With("tierschwimmen", 0.5), floor: false);
        f.Until(() => f.Server.SwimPaceForTest == 0.5, "der Server nimmt es für seine Tiere");
    }

    private static bool NoLandAt(WorldSettings rules, int x, int z)
    {
        var chunk = new TerrainGenerator(4711) { Options = WorldGenOptions.From(rules) }.Generate(new ChunkPos(x >> 5, 1, z >> 5));
        for (int ly = 0; ly < 32; ly++)
        for (int lz = 0; lz < 32; lz++)
        for (int lx = 0; lx < 32; lx++)
            if (chunk.Get(lx, ly, lz) != BlockIds.Air) return false;
        return true;
    }

    [Test, Rule("weltbreite")]
    public static void BeyondTheEastAndWestEdgeThereIsNothing()
    {
        var narrow = With("weltbreite", 5120);
        Assert.True(NoLandAt(narrow, Middle + 4000, Middle) && !NoLandAt(narrow, Middle, Middle - 4000) && !NoLandAt(narrow, Middle, Middle), "nur Westen und Osten enden");
        Assert.True(!NoLandAt(new WorldSettings(), Middle + 4000, Middle), "in der gewöhnlichen Welt steht dort Land");
    }

    [Test, Rule("weltlaenge")]
    public static void BeyondTheNorthAndSouthEdgeThereIsNothing()
    {
        var narrow = With("weltlaenge", 5120);
        Assert.True(NoLandAt(narrow, Middle, Middle - 4000) && !NoLandAt(narrow, Middle + 4000, Middle) && !NoLandAt(narrow, Middle, Middle), "nur Norden und Süden enden");
    }

    [Test, Rule("weltrand")]
    public static void ABlockedEdgeKeepsPlayersIn()
    {
        foreach (double level in new[] { 0.0, 1 })
        {
            var rules = With("weltrand", level);
            WorldRules.Find("weltbreite")!.Set(rules, 5120);
            using var f = new Field(rules, floor: false);
            double edge = WorldConstants.WorldCenter + 2560;
            Vec3d At() => f.Server.PositionForTest("Anna")!.Value;
            f.Say($"/tp {(edge - 10).ToString(System.Globalization.CultureInfo.InvariantCulture)} 200 {WorldConstants.WorldCenter}");
            f.Until(() => At().X > edge - 11, "am Rand");
            f.A.SendMove(new Vec3d(edge + 10, 200, WorldConstants.WorldCenter), 0, 0);
            f.Steps(1);
            Assert.Equal(level == 0, At().X > edge, level == 0 ? "offen: hinaus" : "gesperrt: niemand kommt hinüber");
        }
    }

    [Test, Rule("weltbreite")]
    public static void NoOneStartsBeyondTheEdge()
    {
        var land = new TerrainGenerator(4711) { Options = WorldGenOptions.From(With("weltbreite", 5120)) };
        var spawn = land.FindSpawn(Middle + 3000, Middle);
        Assert.True(land.InWorld(spawn.X, spawn.Z), $"Start innerhalb der Welt ({spawn.X - Middle} von der Mitte)");
    }

    [Test, Rule("weltrand")]
    public static void WhoFallsOutOfTheWorldDies()
    {
        var rules = With("weltrand", 0);
        WorldRules.Find("weltbreite")!.Set(rules, 5120);
        using var f = new Field(rules, floor: false);
        double x = WorldConstants.WorldCenter + 2570;
        f.Say($"/tp {x.ToString(System.Globalization.CultureInfo.InvariantCulture)} 100 {WorldConstants.WorldCenter}");
        f.Until(() => f.Server.PositionForTest("Anna")!.Value.X > x - 1, "hinter dem Rand");
        foreach (int y in new[] { 70, 40, 10, -20, -45 })
        {
            f.A.SendMove(new Vec3d(x, y, WorldConstants.WorldCenter), 0, 0);
            f.Steps(0.2);
        }
        f.Until(() => f.Events.OfType<ClientEvent.Died>().Any(), "im Leeren ist es vorbei");
    }

    [Test, Rule("klimaverteilung")]
    public static void APatchworkClimateVariesAlongTheSameLatitude()
    {
        double Spread(double level)
        {
            var climate = new Climate(4711, With("klimaverteilung", level), Middle);
            var means = Enumerable.Range(0, 200).Select(i => climate.MeanTemperature(Middle + i * 700, Middle)).ToList();
            return means.Max() - means.Min();
        }
        Assert.True(Spread(1) > Spread(0) + 6, $"nach Breitengrad {Spread(0):0.0} Grad Unterschied, Flickenteppich {Spread(1):0.0}");
        var patchy = new Climate(4711, With("klimaverteilung", 1), Middle);
        Assert.True(System.Math.Abs(patchy.MeanTemperature(Middle, Middle) - 10) < 3, "am Start gilt das Startklima");
    }

    [Test, Rule("polabstand")]
    public static void ACloserPoleChangesTheClimateFaster()
    {
        double North(double level)
        {
            var climate = new Climate(4711, With("polabstand", level), Middle);
            return climate.MeanTemperature(Middle, Middle + 5000) - climate.MeanTemperature(Middle, Middle);
        }
        Assert.True(North(10_000) > North(50_000) + 10 && North(800_000) < 3, $"{North(10_000):0.0}, {North(50_000):0.0}, {North(800_000):0.0} Grad auf 5000 Blöcke");
    }

    [Test, Rule("erdwaerme")]
    public static void GeologicActivityBringsLavaAndHotSprings()
    {
        var calm = new TerrainGenerator(4711) { Options = WorldGenOptions.From(With("erdwaerme", 0)) };
        var hot = new TerrainGenerator(4711) { Options = WorldGenOptions.From(With("erdwaerme", 0.4)) };
        int cellX = 0, cellZ = 0;
        IReadOnlyList<TerrainGenerator.HotSpring> springs = [];
        int home = Middle / TerrainGenerator.HotCell;
        for (int r = 0; r < 12 && springs.Count == 0; r++)
        for (int dz = -r; dz <= r && springs.Count == 0; dz++)
        for (int dx = -r; dx <= r && springs.Count == 0; dx++)
        {
            (cellX, cellZ) = (home + dx, home + dz);
            springs = hot.SpringsOf(cellX, cellZ);
        }
        Assert.True(springs.Count > 0, "irgendwo liegen heiße Quellen");
        var s = springs[0];
        var pos = new ChunkPos(s.X >> 5, s.Y >> 5, s.Z >> 5);
        ushort With_(TerrainGenerator g) => g.Generate(pos).Get(s.X & 31, s.Y & 31, s.Z & 31);
        Assert.Equal(Core.Content.Modes.ModeBlocks.HotWater, With_(hot), "Thermalwasser im Becken");
        Assert.True(With_(calm) != Core.Content.Modes.ModeBlocks.HotWater, "ohne Erdwärme keines");
        Assert.True(calm.SpringsOf(cellX, cellZ).Count == 0 && hot.NearHotSpring(s.X, s.Z), "ohne Erdwärme keine Quellen");
        var region = hot.HotRegionIn(cellX, cellZ)!.Value;
        int Lava(TerrainGenerator g)
        {
            int n = 0;
            for (int cz = -2; cz <= 2; cz++)
            for (int cx = -2; cx <= 2; cx++)
            for (int cy = 0; cy < 2; cy++)
            {
                var chunk = g.Generate(new ChunkPos((region.X >> 5) + cx, cy, (region.Z >> 5) + cz));
                for (int y = 0; y < 32; y++)
                for (int z = 0; z < 32; z++)
                for (int x = 0; x < 32; x++)
                    if (chunk.Get(x, y, z) == Core.Content.Modes.ModeBlocks.Lava) n++;
            }
            return n;
        }
        int with = Lava(hot);
        Assert.True(with > 0 && Lava(calm) == 0, $"Lava tief in den Höhlen: {with} Blöcke, ohne Erdwärme keine");
    }

    [Test, Rule("landanteil"), Rule("meere"), Rule("gebirge")]
    public static void LandSeasAndMountainsFollowTheirRules()
    {
        TerrainGenerator Land(string key, double value) => new(4711) { Options = WorldGenOptions.From(With(key, value)) };
        (double Wet, int Shores, int High) Look(TerrainGenerator g, int rows = 24)
        {
            int wet = 0, shores = 0, high = 0, all = 0;
            for (int z = 0; z < rows; z++)
            {
                bool? was = null;
                for (int x = 0; x < 96; x++, all++)
                {
                    var at = g.GroundAt(Middle - 24000 + x * 500, Middle - 24000 + z * 48000 / rows);
                    if (at.Flooded) wet++;
                    if (was is { } w && w != at.Flooded) shores++;
                    was = at.Flooded;
                    if (at.Height > WorldConstants.SeaLevel + 30) high++;
                }
            }
            return ((double)wet / all, shores, high);
        }
        var usual = Look(Land("gebirge", 0));
        var (islands, land) = (Look(Land("landanteil", -1)), Look(Land("landanteil", 1)));
        Assert.True(islands.Wet > usual.Wet + 0.1 && land.Wet < usual.Wet - 0.1, $"nass: Inseln {islands.Wet:0.00}, gewöhnlich {usual.Wet:0.00}, fast nur Land {land.Wet:0.00}");
        var (small, wide) = (Look(Land("meere", 0.5), 96), Look(Land("meere", 2), 96)); // viele Reihen: 24 streuen zu sehr. Flüsse und Seen zählen mit, darum liegt das Verhältnis bei 1,27
        Assert.True(small.Shores > wide.Shores * 1.2, $"Küsten: klein {small.Shores}, weit {wide.Shores}");
        var (flat, many) = (Look(Land("gebirge", -1)), Look(Land("gebirge", 0.15)));
        Assert.True(flat.High < usual.High && many.High > usual.High, $"hohe Stellen: keine {flat.High}, gewöhnlich {usual.High}, häufig {many.High}");
    }

    [Test, Rule("landschaftsgroesse")]
    public static void LandscapesFollowTheirRule()
    {
        int Borders(double size)
        {
            var gen = new TerrainGenerator(4711) { Options = WorldGenOptions.From(With("landschaftsgroesse", size)) };
            int borders = 0;
            for (int row = 0; row < 16; row++)
                for (int x = 0; x < 400; x++)
                    if (gen.LandformAt(Middle + x * 50, Middle + row * 900).Kind != gen.LandformAt(Middle + x * 50 + 50, Middle + row * 900).Kind) borders++;
            return borders;
        }
        var (small, usual, large) = (Borders(0.5), Borders(1), Borders(2.5));
        Assert.True(small > usual * 1.3 && large < usual * 0.7, $"Grenzen zwischen Landschaften: klein {small}, gewöhnlich {usual}, sehr groß {large}");
    }
}
