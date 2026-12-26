using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Tests;

/// <summary>
/// Klänge der Tiere und Monster werden wirklich ausgelöst: drohen, zuschlagen, sterben, laufen, rufen. Den Bienenstich prüfen die HiveServerTests,
/// die Leine der Harpune die OutfitTests, die Henne auf dem Nest die FarmingTests.
/// </summary>
public static class CreatureNoiseTests
{
    private static ClientEntity Animal(int id, EntityKind kind, byte variant, Vec3d at) => new(id, kind, at, 0, variant, 1);

    // ---------------- drohen, zuschlagen, sterben (Server) ----------------

    [Test]
    public static void WolfAndBearGrowlBeforeTheyStrike() => MonsterLightTests.Run(h =>
    {
        foreach (var (kind, growl, strike) in new[] { (EntityKind.Wolf, Sound.WolfGrowl, Sound.WolfBite), (EntityKind.Bear, Sound.BearGrowl, Sound.BearSwipe) })
        {
            string who = Creatures.Get(kind).Name;
            int id = h.Spawn(kind, 4.5, 0);
            h.Server.SetFedForTest(id, 0.1); // ein satter Bär droht und täuscht meist nur an
            h.Until(() => h.A.Entities.ContainsKey(id), who);
            h.Server.SetHealthForTest("Anna", 100);
            h.Until(() => h.Hurts > 0, $"{who} greift an");
            h.Until(() => h.Times(strike) > 0, $"{who}: der Schlag ist zu hören");
            int first = h.Heard.FindIndex(s => s.Sound == growl), bite = h.Heard.FindIndex(s => s.Sound == strike);
            Assert.True(first >= 0 && first < bite, $"{who} droht vor dem ersten Schlag ({first}, {bite})");
            Assert.True(h.Times(strike) <= h.Strikes, $"{who}: je Schlag höchstens ein Klang ({h.Times(strike)} zu {h.Strikes})");
            Assert.True(h.Heard.All(s => s.Sound != Sound.MonsterStrike), $"{who} ist kein Monster");
            h.Clear();
        }
    });

    /// <summary>Ein Rudel knurrt nacheinander, nicht im Chor.</summary>
    [Test]
    public static void APackTakesTurnsGrowling() => MonsterLightTests.Run(h =>
    {
        for (int i = 0; i < 5; i++) h.Spawn(EntityKind.Wolf, 5.5, i * 1.5 - 3);
        h.Until(() => h.Times(Sound.WolfGrowl) > 0, "der erste knurrt");
        h.Server.SetHealthForTest("Anna", 100);
        h.Watch(3, () => { });
        int growls = h.Times(Sound.WolfGrowl);
        Assert.True(growls is >= 1 and <= 3, $"in drei Sekunden knurren höchstens drei von fünf ({growls})");
        h.Clear();
    });

    [Test]
    public static void MonstersStrikeAndDieAudibly() => MonsterLightTests.Run(h =>
    {
        foreach (var kind in new[] { EntityKind.Mudwalker, EntityKind.Crawler, EntityKind.Scurrier })
        {
            string who = Creatures.Get(kind).Name;
            h.Hold(0);
            int id = h.Spawn(kind, 5, 0);
            h.Until(() => h.Times(Sound.MonsterStrike) > 0, $"{who}: der Schlag ist zu hören");
            Assert.Equal(0, h.Times(Sound.MonsterDie), $"{who} lebt noch");
            Fell(h, id, who, Sound.MonsterDie);
            h.Clear();
        }
        foreach (var kind in new[] { EntityKind.Spitter, EntityKind.Hulk })
        {
            Fell(h, h.Spawn(kind, 3, 0), Creatures.Get(kind).Name, Sound.MonsterDie);
            Assert.Equal(0, h.Times(Sound.MonsterStrike), "Dornspucker und Erzrücken haben eigene Klänge");
            h.Clear();
        }
    });

    /// <summary>Schlägt alle 1,2 Sekunden zu, bis <paramref name="done"/>.</summary>
    private static void Beat(MonsterLightTests.Hall h, int id, Func<bool> done, string what)
    {
        var next = DateTime.MinValue;
        h.Until(() =>
        {
            if (done()) return true;
            if (DateTime.UtcNow < next) return false;
            next = DateTime.UtcNow.AddSeconds(1.2);
            h.Server.SetHealthForTest("Anna", 100);
            h.Server.MoveAnimalForTest(id, h.At(1.5, 0));
            h.A.Attack(id);
            return false;
        }, what, 30000);
    }

    /// <summary>Es fällt unter der Axt, und man hört es genau einmal vergehen.</summary>
    private static void Fell(MonsterLightTests.Hall h, int id, string who, Sound end)
    {
        h.Hold(ToolForms.Of(Metal.Steel, ToolForm.GreatAxe));
        h.Until(() => h.A.Entities.ContainsKey(id), who);
        Beat(h, id, () => !h.A.Entities.ContainsKey(id), $"{who} fällt");
        h.Until(() => h.Times(end) > 0, $"{who}: das Ende ist zu hören");
        h.Watch(0.3, () => { });
        Assert.Equal(1, h.Times(end), $"{who} stirbt nur einmal");
    }

    [Test]
    public static void WolfAndBearDieAudibly() => MonsterLightTests.Run(h =>
    {
        foreach (var (kind, end) in new[] { (EntityKind.Wolf, Sound.WolfDie), (EntityKind.Bear, Sound.BearDie) })
        {
            Fell(h, h.Spawn(kind, 3, 0), Creatures.Get(kind).Name, end);
            Assert.Equal(0, h.Times(Sound.MonsterDie), "nur Monster vergehen wie Monster");
            h.Clear();
        }
    });

    /// <summary>Jeder Treffer, den es überlebt, lässt es klagen; der tödliche nicht, da ist nur sein Ende zu hören (oder nichts, wenn die Art still stirbt).</summary>
    [Test]
    public static void TheLastBlowDrawsNoCry() => MonsterLightTests.Run(h =>
    {
        foreach (var (kind, cry, end) in new[] { (EntityKind.Wolf, Sound.WolfHurt, Sound.WolfDie), (EntityKind.Pig, Sound.PigHurt, Sound.None) })
        {
            string who = Creatures.Get(kind).Name;
            h.Hold(0);
            int id = h.Spawn(kind, 2, 0);
            h.Until(() => h.A.Entities.ContainsKey(id), who);
            Beat(h, id, () => h.Blows > 0, $"{who}: die Faust trifft");
            h.Until(() => h.Times(cry) > 0, $"{who} klagt nach dem ersten Treffer");
            Assert.True(h.A.Entities.ContainsKey(id), $"{who} lebt noch");
            h.Hold(ToolForms.Of(Metal.Steel, ToolForm.GreatAxe));
            Beat(h, id, () => !h.A.Entities.ContainsKey(id), $"{who} fällt");
            h.Watch(0.5, () => { });
            Assert.Equal(h.Blows - 1, h.Times(cry), $"{who}: bei {h.Blows} Treffern klagt es nur beim letzten nicht");
            if (end != Sound.None) Assert.Equal(1, h.Times(end), $"{who}: das Ende ist zu hören");
            Assert.Equal(h.Blows, h.Times(Sound.Hit) + h.Times(Sound.HitBlade) + h.Times(Sound.HitBlunt), $"{who}: jeder Treffer klatscht genau einmal");
            h.Clear();
        }
    });

    /// <summary>Ein Treffer ist ein Schlagklang nach der Waffe und höchstens eine Klage; beides schickt der Server, das Spiel legt nichts dazu.</summary>
    [Test]
    public static void OneBlowIsOneStrikeAndAtMostOneCry() => MonsterLightTests.Run(h =>
    {
        foreach (var (held, strike, what) in new[]
        {
            ((ushort)0, Sound.Hit, "Faust"), (Metals.Tool(Metal.Iron, MetalTool.Sword), Sound.HitBlade, "Schwert"), (ToolForms.Of(Metal.Iron, ToolForm.Mace), Sound.HitBlunt, "Streitkolben"),
        })
        {
            h.Hold(held);
            int id = h.Spawn(EntityKind.Cattle, 2, 0);
            h.Until(() => h.A.Entities.ContainsKey(id), what);
            Beat(h, id, () => h.Blows > 0, $"{what} trifft");
            h.Watch(0.5, () => { });
            Assert.Equal(h.Blows, h.Times(strike), $"{what}: je Treffer ein Schlagklang"); // ist der Rechner langsam, sind es zwei Treffer
            Assert.Equal(h.Blows, h.Times(Sound.Hit) + h.Times(Sound.HitBlade) + h.Times(Sound.HitBlunt), $"{what}: kein zweiter Schlagklang");
            Assert.True(h.Times(CreatureNoise.Cry(EntityKind.Cattle, Livestock.Female).Sound) <= h.Blows, $"{what}: je Treffer höchstens eine Klage");
            h.Clear();
        }
    });

    [Test]
    public static void TheHurtCryWithTheirOwnVoice()
    {
        foreach (var (kind, cry) in new[] { (EntityKind.Wolf, Sound.WolfHurt), (EntityKind.Pig, Sound.PigHurt), (EntityKind.Sheep, Sound.SheepHurt) })
        {
            var (grown, low) = CreatureNoise.Cry(kind, Livestock.Female);
            var (young, high) = CreatureNoise.Cry(kind, Livestock.BabyFemale);
            Assert.Equal(cry, grown, $"{kind} klagt mit eigener Stimme");
            Assert.Equal(cry, young, $"{kind}: das Junge auch");
            Assert.True(high > low * 1.1f && low >= 0.85f && high <= 1.18f, $"{kind}: das Junge heller, aber nicht verbogen ({low:0.00}, {high:0.00})");
        }
        foreach (byte hen in new[] { Chickens.Hen, Chickens.Rooster }) Assert.Equal(Sound.ChickenHurt, CreatureNoise.Cry(EntityKind.Chicken, hen).Sound, "Henne und Hahn");
        Assert.Equal(Sound.BearGrowl, CreatureNoise.Cry(EntityKind.Bear, 0).Sound, "der Bär brummt auf");
        Assert.Equal(Sound.CallGoat, CreatureNoise.Cry(EntityKind.Goat, Livestock.Female).Sound, "die Ziege behält ihren Ruf");
        foreach (var kind in new[] { EntityKind.Sheep, EntityKind.Pig, EntityKind.Chicken, EntityKind.Deer })
            Assert.Equal(Sound.None, CreatureNoise.Dying(kind, 0).Sound, $"{kind} stirbt still");
    }

    [Test]
    public static void TheHitFallsIntoTheStrikeSound()
    {
        foreach (var kind in new[] { EntityKind.Wolf, EntityKind.Bear, EntityKind.Mudwalker, EntityKind.Crawler, EntityKind.Scurrier })
            Assert.True(CreatureNoise.Strike(kind).Sound != Sound.None, $"{kind} schlägt hörbar zu");
        foreach (var def in Creatures.All.Where(c => c.Category == CreatureCategory.Monster))
            Assert.True(CreatureNoise.DyingPitch(def.Kind) is > 0.6f and < 1.6f, def.Name);
    }

    [Test]
    public static void EqualSoundsKeepTheirDistance()
    {
        var spacing = new SoundSpacing();
        var here = new Vec3d(0, 0, 0);
        Assert.True(spacing.Allow(Sound.WolfGrowl, here, 1, 2, 10), "der erste");
        Assert.True(!spacing.Allow(Sound.WolfGrowl, here + new Vec3d(5, 0, 0), 2, 2, 10), "gleich daneben zu früh");
        Assert.True(spacing.Allow(Sound.BearGrowl, here, 2, 2, 10), "ein anderer Klang stört nicht");
        Assert.True(spacing.Allow(Sound.WolfGrowl, here + new Vec3d(30, 0, 0), 2, 2, 10), "weit weg darf es");
        Assert.True(spacing.Allow(Sound.WolfGrowl, here, 3.1, 2, 10), "nach der Pause wieder");
    }

    // ---------------- Schritte ----------------

    /// <summary>Lässt Tiere <paramref name="seconds"/> lang mit <paramref name="speed"/> laufen, 60 Bilder je Sekunde, und sammelt, was man hört.</summary>
    private static List<(double Time, int Id, Sound Sound, float Gain, float Pitch)> Walk(IReadOnlyList<(EntityKind Kind, byte Variant, double Distance)> herd, double speed, double seconds)
    {
        var steps = new AnimalSteps();
        var heard = new List<(double, int, Sound, float, float)>();
        var phase = new double[herd.Count];
        for (int i = 0; i < herd.Count; i++) phase[i] = i * 0.37;
        for (int f = 0; f < seconds * 60; f++)
            for (int i = 0; i < herd.Count; i++)
            {
                var figure = AnimalFigures.Of(herd[i].Kind, herd[i].Variant)!;
                double own = speed / figure.Scale, before = phase[i];
                phase[i] += AnimalMotion.Advance(figure.Gait, own, 1 / 60.0);
                if (AnimalMotion.Footfalls(figure.Gait, before, phase[i], own) > 0
                    && steps.Fall(i, herd[i].Kind, herd[i].Variant, AnimalMotion.Run(own), herd[i].Distance, f / 60.0) is { } s) heard.Add((f / 60.0, i, s.Sound, s.Gain, s.Pitch));
            }
        return heard;
    }

    [Test]
    public static void EveryAnimalWalksOnItsOwnFeet()
    {
        foreach (var (kind, variant, sound) in new[]
        {
            (EntityKind.Wolf, Livestock.Male, Sound.PawStep), (EntityKind.Deer, (byte)0, Sound.HoofStep), (EntityKind.Goat, Livestock.Female, Sound.HoofStep),
            (EntityKind.Sheep, Livestock.Female, Sound.HoofStep), (EntityKind.Pig, Livestock.Female, Sound.HoofStep), (EntityKind.Bear, (byte)0, Sound.HeavyStep),
            (EntityKind.Cattle, Livestock.Female, Sound.HeavyStep), (EntityKind.Cattle, Livestock.Baby, Sound.HoofStep), (EntityKind.Hulk, (byte)0, Sound.HeavyStep),
        })
        {
            var heard = Walk([(kind, variant, 3)], 1.4, 6);
            Assert.True(heard.Count is >= 6 and <= 26, $"{kind}: {heard.Count} Schritte in sechs Sekunden");
            Assert.True(heard.All(s => s.Sound == sound), $"{kind} klingt nach {sound}");
            for (int i = 1; i < heard.Count; i++) Assert.True(heard[i].Time - heard[i - 1].Time > 0.2, $"{kind}: zwei Schritte in {heard[i].Time - heard[i - 1].Time:0.00} s");
        }
        foreach (var kind in new[] { EntityKind.Hare, EntityKind.Chicken, EntityKind.Crawler, EntityKind.Mudwalker, EntityKind.Scurrier, EntityKind.Frog })
            Assert.True(Walk([(kind, 0, 1)], 1.4, 4).Count == 0, $"{kind} ist beim Laufen nicht zu hören");
    }

    [Test]
    public static void StandingStillIsSilentAndFarAwayToo()
    {
        Assert.Equal(0, Walk([(EntityKind.Bear, 0, 2)], 0, 5).Count, "im Stehen");
        foreach (var (kind, sound) in new[] { (EntityKind.Wolf, Sound.PawStep), (EntityKind.Deer, Sound.HoofStep), (EntityKind.Bear, Sound.HeavyStep) })
        {
            double range = Sounds.Info(sound).Range;
            Assert.True(range <= 20, $"{kind}: nur in der Nähe ({range})");
            Assert.True(Walk([(kind, 0, range * 0.8)], 1.4, 5).Count > 0, $"{kind} in Hörweite");
            Assert.Equal(0, Walk([(kind, 0, range + 1)], 1.4, 5).Count, $"{kind} außer Hörweite");
        }
    }

    /// <summary>Zwanzig Schafe im Galopp trappeln, sie rattern nicht; das nächste Tier hört man immer.</summary>
    [Test]
    public static void AHerdDoesNotRattle()
    {
        var herd = Enumerable.Range(0, 20).Select(i => (EntityKind.Sheep, Livestock.Female, i == 7 ? 1.5 : 6.0 + i * 0.3)).ToList();
        foreach (double speed in new[] { 1.2, 5.5 })
        {
            var heard = Walk(herd, speed, 8);
            Assert.True(heard.Count > 20, $"man hört sie laufen ({heard.Count})");
            Assert.True(heard.Count <= AnimalSteps.Most + 8 * AnimalSteps.PerSecond + 1, $"höchstens sieben Tritte je Sekunde ({heard.Count / 8.0:0.0})");
            for (int f = 0; f < 8 * 60; f++)
            {
                int within = heard.Count(s => s.Time >= f / 60.0 && s.Time < f / 60.0 + 0.1);
                Assert.True(within <= AnimalSteps.Most + 1, $"{within} Tritte in einer Zehntelsekunde");
            }
            Assert.True(heard.Average(s => s.Gain) < 0.85 * Walk([herd[7]], speed, 8).Average(s => s.Gain), "im Gedränge ist jeder Tritt leiser als der eines einzelnen Tiers");
            int near = heard.Count(s => s.Id == 7), other = Enumerable.Range(0, 20).Where(i => i != 7).Max(i => heard.Count(s => s.Id == i));
            Assert.True(near >= 5 && near >= other, $"das nächste Schaf geht nicht unter ({near} zu {other})");
        }
    }

    [Test]
    public static void YoungOnesStepLighter()
    {
        var (_, cow, low) = CreatureNoise.Step(EntityKind.Sheep, Livestock.Female);
        var (_, calf, high) = CreatureNoise.Step(EntityKind.Sheep, Livestock.Baby);
        Assert.True(calf < cow && high > low, "das Lamm tritt leiser und heller auf");
    }

    // ---------------- Rufe ----------------

    private static List<(double Time, Sound Sound, float Pitch)> Listen(ClientEntity[] around, double hour, bool night, double seconds, Vec3d here = default, int seed = 5)
    {
        var voices = new CreatureVoices(new Random(seed));
        var heard = new List<(double, Sound, float)>();
        for (int f = 0; f < seconds * 10; f++)
            foreach (var (sound, _, _, pitch) in voices.Step(0.1, around, here, hour, night)) heard.Add((f / 10.0, sound, pitch));
        return heard;
    }

    [Test]
    public static void ChicksPeepAndHensCluck()
    {
        var chicks = Listen([Animal(1, EntityKind.Chicken, Chickens.Chick, new(3, 0, 0))], 12, false, 300);
        Assert.True(chicks.Count > 5 && chicks.All(s => s.Sound == Sound.ChickPeep), $"das Küken piepst ({chicks.Count})");
        var hens = Listen([Animal(1, EntityKind.Chicken, Chickens.Hen, new(3, 0, 0))], 6, false, 300);
        Assert.True(hens.Count > 5 && hens.All(s => s.Sound == Sound.CallChicken), "die Henne gackert, auch am Morgen");
        Assert.Equal(Sound.ChickPeep, CreatureNoise.Cry(EntityKind.Chicken, Chickens.Chick).Sound, "auch getroffen piepst es");
    }

    [Test]
    public static void TheRoosterCrowsInTheMorningAndNeverAtNight()
    {
        ClientEntity[] rooster = [Animal(1, EntityKind.Chicken, Chickens.Rooster, new(30, 0, 0))];
        int Crows(double hour, bool night) => Listen(rooster, hour, night, 1200).Count(s => s.Sound == Sound.RoosterCrow);
        int dawn = Crows(6, false), noon = Crows(13, false);
        Assert.True(dawn is > 30 and < 160, $"am Morgen oft ({dawn} in zwanzig Minuten)");
        Assert.True(noon < dawn / 4, $"mittags selten ({noon}, morgens {dawn})");
        Assert.Equal(0, Crows(1, true), "nachts nie");
        Assert.Equal(0, Listen([Animal(1, EntityKind.Chicken, Chickens.RoosterPoult, new(3, 0, 0))], 6, false, 600).Count(s => s.Sound == Sound.RoosterCrow), "der Junghahn kräht noch nicht");
    }

    [Test]
    public static void EveryAnimalKeepsItsOwnVoice()
    {
        var pitches = Enumerable.Range(1, 200).Select(CreatureVoices.Own).ToList();
        Assert.True(pitches.All(p => p is >= 0.92f and <= 1.081f) && pitches.Max() - pitches.Min() > 0.13f, "bis zu acht Prozent höher oder tiefer");
        Assert.True(Enumerable.Range(1, 199).All(id => System.Math.Abs(CreatureVoices.Own(id) - CreatureVoices.Own(id + 1)) > 0.02f), "Nachbarn klingen verschieden");
        var one = Listen([Animal(3, EntityKind.Sheep, Livestock.Female, new(3, 0, 0))], 12, false, 600);
        Assert.True(one.Count > 5 && one.All(s => s.Pitch == one[0].Pitch), "dasselbe Schaf behält seine Stimme");
    }

    /// <summary>Viele Tiere auf einmal reden nicht durcheinander, und wer zu weit weg ist, wird nicht gespielt.</summary>
    [Test]
    public static void AHerdDoesNotTalkAllAtOnce()
    {
        var yard = Enumerable.Range(0, 30).Select(i => Animal(i, EntityKind.Chicken, i % 3 == 0 ? Chickens.Chick : Chickens.Hen, new(i % 6, 0, i / 6))).ToArray();
        var heard = Listen(yard, 12, false, 120);
        foreach (var kind in heard.GroupBy(s => s.Sound))
        {
            var times = kind.Select(s => s.Time).ToList();
            for (int i = 1; i < times.Count; i++) Assert.True(times[i] - times[i - 1] >= 1.35, $"{kind.Key}: nach {times[i] - times[i - 1]:0.0} s schon wieder");
        }
        Assert.True(heard.Count is > 20 and < 60, $"weder still noch ein Dauerkonzert ({heard.Count} Rufe in zwei Minuten)");
        Assert.Equal(0, Listen(yard, 12, false, 120, new(80, 0, 0)).Count, "weit weg");
    }
}
