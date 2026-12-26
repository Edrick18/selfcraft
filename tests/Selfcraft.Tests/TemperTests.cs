using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wesen der Tiere als reine Regeln (<see cref="Temper"/>), dazu Rassen, Hunger und Stürze: alles ohne Server.</summary>
public static class TemperTests
{
    private static readonly TemperDef Brown = Temper.Of(EntityKind.Bear, Breeds.Brown)!, Black = Temper.Of(EntityKind.Bear, Breeds.Black)!, Polar = Temper.Of(EntityKind.Bear, Breeds.Polar)!;

    private const double Step = 0.25;

    /// <summary>
    /// Spielt eine Lage durch: alle Viertelsekunden eine Entscheidung wie auf dem Server. <paramref name="at"/> liefert die Lage zur Zeit t. Das Tier selbst
    /// bewegt sich dabei nicht, außer beim Scheinangriff: Nach einer Sekunde steht es davor.
    /// </summary>
    private static List<Act> Play(TemperDef who, double seconds, Func<double, Situation> at, double roll = 0.99, Act now = Act.Ignore)
    {
        var acts = new List<Act>();
        double since = 0;
        bool bluffed = false;
        for (double t = 0; t < seconds; t += Step)
        {
            var s = at(t) with { Since = since, Bluffed = bluffed };
            if (now == Act.Bluff && since >= 1) s = s with { Distance = Temper.BluffStop };
            var next = Temper.Next(who, s, now, roll);
            since = next == now ? since + Step : 0;
            bluffed |= next == Act.Bluff;
            now = next;
            acts.Add(now);
        }
        return acts;
    }

    private static List<Act> Stand(TemperDef who, Situation s, double seconds = 8, double roll = 0.99) => Play(who, seconds, _ => s, roll);

    private static string Text(IEnumerable<Act> acts)
    {
        var line = new List<Act>();
        foreach (var a in acts) if (line.Count == 0 || line[^1] != a) line.Add(a);
        return string.Join(" → ", line);
    }

    private static void Never(List<Act> acts, string what, params Act[] banned) => Assert.True(!acts.Any(banned.Contains), $"{what}: {Text(acts)}");

    private static readonly Situation Full = new() { Fed = 0.9 }, Hungry = new() { Fed = 0.1 };

    /// <summary>Das Beispiel aus dem Auftrag: Eine Braunbärin geht Menschen aus dem Weg, außer sie hat Hunger oder Junge.</summary>
    [Test]
    public static void ABrownBearAvoidsPeopleUnlessHungryOrWithYoung()
    {
        foreach (double far in new[] { 8.0, 12, 17 })
        {
            var calm = Stand(Brown, Full with { Distance = far });
            Assert.True(calm[0] == Act.Watch && calm[^1] == Act.Avoid, $"satt und allein auf {far} Blöcke: schaut her und geht ({Text(calm)})");
            Never(calm, $"satt und allein auf {far} Blöcke", Act.Attack, Act.Bluff, Act.Threaten, Act.Stalk);
        }
        // Junge: Wer ihnen näher als 10 Blöcke kommt, wird angegriffen, auch wenn die Mutter weiter weg steht
        var mother = Stand(Brown, Full with { Distance = 15, YoungDistance = 6 });
        Assert.True(mother.Contains(Act.Attack), $"zu nah an den Jungen ({Text(mother)})");
        Assert.True(mother.IndexOf(Act.Threaten) is var warned && warned >= 0 && warned < mother.IndexOf(Act.Attack), $"sie warnt kurz ({Text(mother)})");
        Never(mother, "bei den Jungen", Act.Bluff);
        Never(Stand(Brown, Full with { Distance = 15, YoungDistance = 15 }), "weit genug von den Jungen", Act.Attack, Act.Threaten);
        // Hunger: Sie kommt näher und greift an
        Assert.True(Stand(Brown, Hungry with { Distance = 16 }).All(a => a == Act.Stalk), "hungrig kommt sie näher");
        var starved = Stand(Brown, Hungry with { Distance = 9 });
        Assert.True(starved[0] == Act.Threaten && starved[^1] == Act.Attack, $"hungrig greift sie an ({Text(starved)})");
    }

    [Test]
    public static void ABlackBearFleesWhereABrownBearFights()
    {
        foreach (double far in new[] { 5.0, 9, 13 })
        {
            var full = Stand(Black, Full with { Distance = far });
            Assert.True(full[^1] == Act.Flee, $"satt auf {far} Blöcke ({Text(full)})");
            Never(full, $"satt auf {far} Blöcke", Act.Attack, Act.Bluff, Act.Threaten);
            var hungry = Stand(Black, Hungry with { Distance = far });
            Assert.True(hungry[^1] == Act.Flee, $"hungrig auf {far} Blöcke ({Text(hungry)})");
        }
        // Mit Jungen droht sie viel und greift selten an: neun von zehn Mal ist es nur Schein
        var mother = Stand(Black, Full with { Distance = 9, YoungDistance = 8 }, roll: 0.5);
        Assert.True(mother.Contains(Act.Threaten) && mother.Contains(Act.Bluff), $"droht und täuscht an ({Text(mother)})");
        Never(mother, "Mutter", Act.Attack);
        Assert.True(Stand(Black, Full with { Distance = 9, YoungDistance = 8 }, roll: 0.95).Contains(Act.Attack), "selten ist es ernst");
        // In die Enge getrieben droht auch er
        Assert.True(Stand(Black, Full with { Distance = 4, Cornered = true })[0] == Act.Threaten, "wer nicht wegkann, droht");
        Assert.True(Black.Bluffs > Brown.Bluffs && Brown.Bluffs > 0.5, "meist ist es nur Schein, beim Schwarzbären noch öfter");
    }

    /// <summary>Für den Eisbären ist ein Mensch Beute. Sein Biss tötet, deshalb droht er vor jedem Angriff zwei Sekunden.</summary>
    [Test]
    public static void APolarBearHuntsPeople()
    {
        var alone = Full with { Fed = 0.6 };
        Assert.True(Stand(Polar, alone with { Distance = 20 }).All(a => a == Act.Stalk), "pirscht sich an");
        Assert.True(Stand(Polar, Hungry with { Distance = 28 }).All(a => a == Act.Stalk), "hungrig schon auf 28 Blöcke");
        var hit = Full with { Distance = 3, Hit = true };
        foreach (var (what, s) in new[] { ("halb satt", alone with { Distance = 8 }), ("hungrig", Hungry with { Distance = 15 }), ("getroffen", hit), ("hungrig, bei den Jungen", Hungry with { Distance = 18, YoungDistance = 13 }) })
        {
            var acts = Stand(Polar, s);
            Assert.True(Text(acts) == "Threaten → Attack" && System.Math.Abs(acts.IndexOf(Act.Attack) * Step - Polar.ThreatSeconds) < 0.3, $"{what}: droht zwei Sekunden und greift an ({Text(acts)})");
        }
        Assert.True(Stand(Polar, alone with { Distance = 28 })[0] == Act.Ignore, "nicht hungrig bemerkt er auf 28 Blöcke niemanden");
        // Wer beim ersten Drohen losrennt, ist weg, bevor er angreift
        foreach (var s in new[] { Hungry with { Distance = 15 }, alone with { Distance = 8 } })
            Never(Play(Polar, 6, t => s with { Distance = s.Distance + 5 * System.Math.Max(0, t - 0.5), Closing = -5, Pace = Pace.Run }), "nach einer halben Sekunde weggerannt", Act.Attack);
        Assert.True(Temper.Next(Polar, Hungry with { Distance = 15 }, Act.Attack, 0) == Act.Attack && Temper.Next(Polar, Hungry with { Distance = 17 }, Act.Attack, 0) != Act.Attack, "er folgt so weit wie die anderen Bären");
    }

    /// <summary>Satt beißt er niemanden, der ihm beim Drohen nicht noch näher kommt, auch die Bärin mit Jungen nicht.</summary>
    [Test]
    public static void AFullPolarBearOnlyBitesWhoKeepsComing()
    {
        Never(Stand(Polar, Full with { Distance = 8 }), "satt lässt er einen gehen", Act.Attack, Act.Stalk, Act.Threaten);
        foreach (var (what, near) in new[] { ("allein", Full with { Distance = 4 }), ("mit Jungen", Full with { Distance = 18, YoungDistance = 13 }) })
        {
            foreach (double pace in new[] { 0, 1.6, 4.3, 6.2 })
            {
                var away = Play(Polar, 20, t => near with { Distance = near.Distance + pace * t, YoungDistance = near.YoungDistance + pace * t, Closing = -pace, Pace = pace > 5 ? Pace.Run : pace > 0 ? Pace.Walk : Pace.Still });
                Assert.True(away[0] == Act.Threaten, $"{what}: droht ({Text(away)})");
                Never(away, $"{what}: wer mit {pace} Blöcken je Sekunde zurückgeht", Act.Attack, Act.Bluff);
            }
            var comes = Stand(Polar, near with { Closing = 1.6, Pace = Pace.Walk });
            Assert.True(comes[0] == Act.Threaten && System.Math.Abs(comes.IndexOf(Act.Attack) * Step - Polar.ThreatSeconds) < 0.3, $"{what}: wer trotzdem näher kommt, wird gebissen, zwei Sekunden nach dem ersten Drohen ({Text(comes)})");
        }
    }

    /// <summary>Man sieht es kommen: zu nahe heißt erst drohen, dann rennt er los, meist nur zum Schein.</summary>
    [Test]
    public static void ThreatComesFirstAndMostChargesAreBluffs()
    {
        var near = Full with { Distance = 6 };
        foreach (double roll in new[] { 0.0, 0.69, 0.71, 0.99 })
        {
            var acts = Stand(Brown, near, 6, roll);
            int threat = acts.IndexOf(Act.Threaten), rush = acts.FindIndex(a => a is Act.Bluff or Act.Attack);
            Assert.True(threat == 0 && System.Math.Abs((rush - threat) * Step - Brown.ThreatSeconds) < 0.3, $"zwei Sekunden Drohen ({Text(acts)})");
            Assert.True(acts[rush] == (roll < Brown.Bluffs ? Act.Bluff : Act.Attack), $"bei {roll} ({Text(acts)})");
        }
        // Wer nach dem Scheinangriff ruhig stehen bleibt, vor dem weicht er zurück
        var held = Stand(Brown, near, 9, 0);
        Assert.Equal("Threaten → Bluff → Threaten → Avoid", Text(held), "stehen bleiben");
        // Wer dann noch näher kommt, wird angegriffen; wer rennt, auch
        Situation Late(double t, Situation then) => t < 5 ? near : then;
        Assert.True(Play(Brown, 8, t => Late(t, near with { Distance = 4, Closing = 1.5, Pace = Pace.Walk }), 0).Contains(Act.Attack), "nach dem Scheinangriff noch näher");
        Assert.True(Play(Brown, 8, t => Late(t, near with { Distance = 9, Closing = -5, Pace = Pace.Run }), 0).Contains(Act.Attack), "nach dem Scheinangriff weggerannt");
    }

    [Test]
    public static void BackingOffSlowlyIsRewardedAndRunningIsNot()
    {
        // Eine Sekunde Drohen, dann geht er rückwärts oder rennt
        Situation Leave(double t, double speed, Pace pace) =>
            t < 1 ? Full with { Distance = 6 } : Full with { Distance = 6 + (t - 1) * speed, Closing = -speed, Pace = pace };
        foreach (var (speed, pace) in new[] { (1.6, Pace.Sneak), (4.3, Pace.Walk) })
        {
            var slow = Play(Brown, 8, t => Leave(t, speed, pace));
            Never(slow, $"Rückzug mit {speed} Blöcken je Sekunde", Act.Attack, Act.Bluff);
            Assert.True(slow.Contains(Act.Avoid) || slow[^1] == Act.Ignore, $"er geht seiner Wege ({Text(slow)})");
        }
        Assert.True(Play(Brown, 8, t => Leave(t, 6.2, Pace.Run)).Contains(Act.Attack), "wegrennen löst die Verfolgung aus");
        Never(Play(Black, 8, t => Leave(t, 6.2, Pace.Run)), "der Schwarzbär verfolgt niemanden", Act.Attack);
        // Die Verfolgung endet, wenn der Mensch weit genug weg ist; die Mutter gibt erst 20 Blöcke von den Jungen auf
        Assert.True(Temper.Next(Brown, Full with { Distance = 13 }, Act.Attack, 0) == Act.Attack && Temper.Next(Brown, Full with { Distance = 15 }, Act.Attack, 0) == Act.Watch, "bis 14 Blöcke");
        Assert.True(Temper.Next(Brown, Full with { Distance = 16, YoungDistance = 19 }, Act.Attack, 0) == Act.Attack
            && Temper.Next(Brown, Full with { Distance = 16, YoungDistance = 21 }, Act.Attack, 0) != Act.Attack, "Mutter: bis 20 Blöcke von den Jungen");
    }

    [Test]
    public static void SneakingRunningCoverAndMeatChangeHowFarItNotices()
    {
        bool Notices(TemperDef who, Situation s) => Temper.Next(who, s, Act.Ignore, 0) != Act.Ignore;
        foreach (var who in new[] { Brown, Black, Polar })
        {
            foreach (var (pace, factor) in new[] { (Pace.Walk, 1.0), (Pace.Sneak, 0.5), (Pace.Run, 1.5) })
            {
                double edge = who.Notice * factor;
                Assert.True(Notices(who, Full with { Pace = pace, Distance = edge - 0.1 }) && !Notices(who, Full with { Pace = pace, Distance = edge + 0.1 }), $"{Breeds.Of(who.Kind, who.Breed)!.Name}, {pace}: bis {edge}");
            }
            Assert.True(!Notices(who, Full with { Distance = who.Notice * 0.6, Seen = false }), "hinter einem Fels nur halb so weit");
            Assert.True(Temper.Next(who, Full with { Distance = 4, Seen = false }, Act.Ignore, 0) is Act.Watch or Act.Avoid or Act.Flee, "durch die Wand droht und jagt niemand");
        }
        var hungry = Hungry with { Distance = 22 };
        Assert.True(!Notices(Brown, hungry) && Temper.Next(Brown, hungry with { Meat = true }, Act.Ignore, 0) == Act.Stalk, "rohes Fleisch in der Hand lockt ihn von weiter her");
        Assert.True(!Notices(Brown, Full with { Distance = 22, Meat = true }), "einen satten lockt es nicht");
        // Der Schwarzbär wagt sich nur nachts heran und lässt sich vertreiben
        var night = Hungry with { Distance = 12, Meat = true, Night = true };
        Assert.True(Temper.Next(Black, night, Act.Ignore, 0) == Act.Stalk && Temper.Next(Black, night with { Distance = 8 }, Act.Stalk, 0) == Act.Watch, "nachts kommt er bis 9 Blöcke heran");
        Assert.True(Stand(Black, night with { Closing = 2, Pace = Pace.Walk })[^1] == Act.Flee && Stand(Black, night with { Night = false })[^1] == Act.Flee, "wer auf ihn zugeht, vertreibt ihn; am Tag kommt er nicht");
    }

    /// <summary>
    /// Sein Biss tötet ohne Rüstung: Um den Start einer gemäßigten Welt darf nirgends ein Eisbär leben, auch nicht auf den verschneiten Gipfeln, die es dort
    /// gibt, am Meer oder im Winter. Im eisigen Land lebt er.
    /// </summary>
    [Test]
    public static void NoPolarBearNearATemperateStart()
    {
        foreach (long seed in new long[] { 1, 14 }) // beide mit hohen Bergen
        {
            var (snowy, polar) = SnowNearTheStart(seed, StartingClimate.Temperate);
            Assert.True(snowy.Count >= 40 && snowy.All(p => p.AboveSea > 40), $"Saat {seed}: verschneite Gipfel in der Nähe des Starts ({snowy.Count})");
            Assert.Equal(0, polar, $"Saat {seed}: Stellen für einen Eisbären, höchster Firn {snowy.Max(p => p.AboveSea)} Blöcke über dem Meer");
        }
        var (_, icy) = SnowNearTheStart(1, StartingClimate.Icy);
        Assert.True(icy > 20, $"im eisigen Land lebt er ({icy} Stellen)");
    }

    /// <summary>Alle Stellen mit Firn oder Tundra bis 1000 Blöcke um den Start einer neuen Welt (Raster 40), und an wie vielen davon ein Eisbär erscheinen kann.</summary>
    private static (List<Place> Snowy, int Polar) SnowNearTheStart(long seed, StartingClimate climate)
    {
        const int Center = WorldConstants.WorldCenter;
        var settings = new WorldSettings { StartingClimate = climate };
        // wie der Server eine neue Welt anlegt
        TerrainGenerator Ground(int spawnZ) => new(seed) { MeanTemperature = new Climate(seed, settings, spawnZ).MeanTemperature, Options = WorldGenOptions.From(settings) };
        var spawn = Ground(Center).FindSpawn(Center, Center);
        spawn = Ground(spawn.Z).FindSpawn(spawn.X, spawn.Z);
        var (gen, air) = (Ground(spawn.Z), new Climate(seed, settings, spawn.Z));
        var snowy = new List<Place>();
        for (int x = spawn.X - 1000; x <= spawn.X + 1000; x += 40)
            for (int z = spawn.Z - 1000; z <= spawn.Z + 1000; z += 40)
                if (gen.ZoneAt(x, z) is var zone and (ClimateZone.Firn or ClimateZone.Tundra))
                    snowy.Add(new Place(air.MeanTemperature(x, z), 0.6, gen.SurfaceHeight(x, z) + 1, zone, Coast: true));
        return (snowy, snowy.Count(p => new[] { 0, 0.5, 1 }.Any(roll => new[] { false, true }.Any(winter => Breeds.PickAt(EntityKind.Bear, p, winter, roll) == Breeds.Polar))));
    }

    /// <summary>Fleisch am Boden geht vor: Wer es fallen lässt und Abstand hält, kommt davon.</summary>
    [Test]
    public static void FoodOnTheGroundDistractsTheHungry()
    {
        var bait = Hungry with { Distance = 9, Food = true };
        Assert.True(Temper.Next(Brown, bait, Act.Stalk, 0) == Act.Ignore && Temper.Next(Polar, bait with { Distance = 12 }, Act.Stalk, 0) == Act.Ignore, "geht lieber ans Futter");
        Assert.True(Temper.Next(Brown, bait with { Distance = 5 }, Act.Ignore, 0) == Act.Threaten, "am Futter duldet er niemanden");
        Assert.True(Temper.Next(Black, bait with { Night = true }, Act.Ignore, 0) == Act.Ignore && Temper.Next(Black, bait, Act.Watch, 0) != Act.Ignore, "der Schwarzbär frisst nachts, am Tag flieht er");
        Assert.True(Temper.Next(Black, bait with { Night = true, Closing = 2, Pace = Pace.Walk }, Act.Ignore, 0) != Act.Ignore, "und lässt das Futter, wenn man auf ihn zugeht");
    }

    [Test]
    public static void AHitDecidesBetweenFightAndFlight()
    {
        Assert.True(Temper.StandsAndFights(Brown, 0.3, false, 0) && !Temper.StandsAndFights(Brown, 0.2, true, 0.99), "Braunbär: kämpft bis 25 % Leben");
        Assert.True(Temper.StandsAndFights(Polar, 0.2, false, 0) && !Temper.StandsAndFights(Polar, 0.1, false, 0.99), "Eisbär: bis 15 %");
        Assert.True(!Temper.StandsAndFights(Black, 0.9, false, 0.74) && Temper.StandsAndFights(Black, 0.9, false, 0.76), "Schwarzbär: drei von vier fliehen");
        foreach (var who in new[] { Brown, Black, Polar })
        {
            Assert.True(Temper.Next(who, Full with { Distance = 12, Hit = true, Health = 0.8 }, Act.Avoid, 0) == (who.Hunter ? Act.Threaten : Act.Attack), "getroffen greift er an, statt zu drohen; nur der Eisbär droht auch dann erst");
            Assert.True(Temper.Next(who, Full with { Distance = 12, Hit = true, Health = 0.1 }, Act.Attack, 0) == Act.Flee, "schwer verletzt gibt er auf");
            Assert.True(Temper.Next(who, Full with { Distance = 30, Hit = true }, Act.Attack, 0) == Act.Ignore, "auf 30 Blöcke verliert er einen");
        }
    }

    [Test]
    public static void TheWorldRuleDecidesWhoMayAttack()
    {
        Situation[] provoking = [Hungry with { Distance = 5 }, Full with { Distance = 4 }, Full with { Distance = 4, YoungDistance = 3 }, Full with { Distance = 4, Fed = 0.5, Cornered = true }];
        foreach (var who in new[] { Brown, Black, Polar })
        foreach (var s in provoking)
        foreach (double roll in new[] { 0.0, 0.99 })
        {
            Never(Stand(who, s with { Rule = CreatureHostility.Passive }, 12, roll), "friedlich", Act.Attack, Act.Bluff);
            Never(Stand(who, s with { Rule = CreatureHostility.Off }, 12, roll), "keine Angreifer", Act.Attack, Act.Bluff, Act.Threaten, Act.Stalk);
            Assert.True(Stand(who, s with { Rule = CreatureHostility.Passive, Hit = true }, 12, roll).Contains(Act.Attack), "wer ihn trifft, den greift er an");
            Assert.True(Temper.Next(who, s with { Rule = CreatureHostility.Passive, Hit = true }, who.Hunter ? Act.Attack : Act.Avoid, roll) == Act.Attack, "nach einem Treffer wehrt er sich auch dann");
            Assert.True(Temper.Next(who, s with { Rule = CreatureHostility.Off, Hit = true }, Act.Avoid, roll) == Act.Flee, "„nur friedliche Tiere“: auch getroffen flieht er");
        }
    }

    // ---------------- Rassen ----------------

    [Test]
    public static void BreedsFitTheirCountry()
    {
        const int Sea = WorldConstants.SeaLevel;
        byte?[] At(double mean, double rain, int up, ClimateZone zone, bool coast = false, bool winter = false) =>
            [.. new[] { 0, 0.2, 0.5, 0.8, 1 }.Select(roll => Breeds.PickAt(EntityKind.Bear, new Place(mean, rain, Sea + up, zone, coast), winter, roll)).Distinct()];
        Assert.True(At(12, 0.6, 5, ClimateZone.Temperate) is [Breeds.Black], "gemäßigter, feuchter Wald: Schwarzbär");
        Assert.True(At(2, 0.6, 5, ClimateZone.Temperate) is [Breeds.Brown] && At(-5, 0.5, 5, ClimateZone.Tundra) is [Breeds.Brown], "kühler Wald und Tundra: Braunbär");
        Assert.True(At(12, 0.6, 70, ClimateZone.Temperate) is [Breeds.Brown], "Gebirge: Braunbär");
        Assert.True(At(8, 0.6, 5, ClimateZone.Temperate).Order().SequenceEqual([Breeds.Brown, Breeds.Black]), "dazwischen beide");
        Assert.True(At(-14, 0.4, 20, ClimateZone.Firn) is [Breeds.Polar] && At(-9, 0.5, 3, ClimateZone.Tundra, coast: true).Contains(Breeds.Polar), "Firn und kalte Küste: Eisbär");
        Assert.True(!At(-9, 0.5, 3, ClimateZone.Tundra).Contains(Breeds.Polar), "im Binnenland der Tundra kein Eisbär");
        Assert.True(At(14, 0.2, 5, ClimateZone.Temperate) is [null] && At(28, 0.5, 5, ClimateZone.Savanna) is [null], "im trockenen und heißen Land kein Bär");
        // Winterruhe
        Assert.True(At(12, 0.6, 5, ClimateZone.Temperate, winter: true) is [null] && At(-5, 0.5, 5, ClimateZone.Tundra, winter: true) is [null], "im tiefen Winter ruhen Braun- und Schwarzbär");
        Assert.True(At(-14, 0.4, 20, ClimateZone.Firn, winter: true) is [Breeds.Polar], "der Eisbär nicht");
        Assert.True(Breeds.DeepWinter(0.05) && Breeds.DeepWinter(0.98) && !Breeds.DeepWinter(0.2) && !Breeds.DeepWinter(0.9), "Januar und Februar");
        Assert.True(Breeds.PickAt(EntityKind.Chicken, new Place(10, 0.5, Sea, ClimateZone.Temperate), true, 0.5) == 0, "eine Art ohne Rassen ist überall die bisherige");
    }

    [Test]
    public static void BreedsScaleTheValuesOfTheirKind()
    {
        var (brown, black, polar) = (Breeds.Def(EntityKind.Bear, Breeds.Brown), Breeds.Def(EntityKind.Bear, Breeds.Black), Breeds.Def(EntityKind.Bear, Breeds.Polar));
        Assert.True(ReferenceEquals(brown, Creatures.Get(EntityKind.Bear)), "der Braunbär ist der Bär von bisher");
        Assert.True(System.Math.Abs(black.Health - brown.Health * 0.69) < 0.01 && System.Math.Abs(black.Damage - brown.Damage * 0.83) < 0.01, "Schwarzbär, in Vintage Story 44 zu 64 Leben und 10 zu 12 Schaden");
        Assert.True(System.Math.Abs(polar.Health - brown.Health * 1.03) < 0.01 && System.Math.Abs(polar.Damage - brown.Damage * 1.33) < 0.01, "Eisbär, dort 66 und 16");
        Assert.True(black.Height < brown.Height && brown.Height < polar.Height, "Größe");
        Assert.True(Breeds.All.All(b => Temper.Of(b.Kind, b.Id) is not null == (b.Kind != EntityKind.Wolf || b.Id != Breeds.Grey)), "jede Rasse hat ihr Wesen; nur der Grauwolf jagt weiter nach GameServer.Pursuit.cs");
        Assert.True(ReferenceEquals(Breeds.Def(EntityKind.Bear, 77), brown) && Breeds.Known(EntityKind.Bear, 77) == 0, "eine unbekannte Nummer ist die bisherige Form");
        Assert.Equal("Schwarzbärin", Breeds.Name(EntityKind.Bear, Breeds.Black, Livestock.Female), "Name");
        Assert.Equal("Junger Eisbär", Breeds.Name(EntityKind.Bear, Breeds.Polar, Livestock.BabyFemale), "Name");
        Assert.Equal("Keiler", Breeds.Name(EntityKind.Pig, 0, Livestock.Male), "Name");
        var rng = new Random(3);
        var herds = Enumerable.Range(0, 400).Select(_ => Livestock.Herd(EntityKind.Bear, rng)).ToList();
        Assert.True(herds.All(h => h.Count(Livestock.IsAdult) == 1 && h.Count <= 3 && (h.Count == 1 || h[0] == Livestock.Female)), "ein Bär allein oder eine Bärin mit einem oder zwei Jungen");
        Assert.True(herds.Count(h => h.Count > 1) is > 120 and < 240 && herds.Any(h => h is [Livestock.Male]), "beides kommt vor");
    }

    // ---------------- Hunger und Stürze ----------------

    [Test]
    public static void HungerGrowsInTwoDaysAndFasterInWinter()
    {
        Assert.True(Hunger.After(1, 1.9, false) > Hunger.Hungry && Hunger.After(1, 2.1, false) < Hunger.Hungry, "nach zwei Tagen hungrig");
        Assert.True(System.Math.Abs((1 - Hunger.After(1, 1, true)) / (1 - Hunger.After(1, 1, false)) - 1.5) < 1e-9 && Hunger.After(0.1, 9, true) == 0, "im Winter anderthalbmal so schnell, nie unter null");
        var rolls = Enumerable.Range(0, 101).Select(i => i / 100.0).ToList();
        double Share(bool lean) => rolls.Count(r => Hunger.AtStart(lean, r) < Hunger.Hungry) / 101.0;
        Assert.True(Share(true) > Share(false) * 2 && Share(false) is > 0.05 and < 0.25, $"beim Erscheinen hungrig: {Share(false):P0}, in der mageren Zeit {Share(true):P0}");
        Assert.True(Hunger.IsPrey(EntityKind.Hare, 0) && Hunger.IsPrey(EntityKind.Pig, Livestock.Baby) && !Hunger.IsPrey(EntityKind.Pig, Livestock.Male) && !Hunger.IsPrey(EntityKind.Cattle, Livestock.Female)
            && !Hunger.IsPrey(EntityKind.Bear, Livestock.Baby), "Beute");
        Assert.True(Hunger.Hunts(EntityKind.Wolf, Livestock.Male) && !Hunger.Hunts(EntityKind.Bear, Livestock.Baby) && !Hunger.Hunts(EntityKind.Deer, Livestock.Male), "Jäger");
        Assert.True(Hunger.Meal(EntityKind.Wolf, Hunger.MeatOf(Creatures.Get(EntityKind.Deer), Livestock.Female, 0.6)) > 1, "ein Reh macht einen Wolf satt");
        Assert.True(Hunger.Eats(Core.Items.ItemIds.RawMeat) && Hunger.Eats(Core.Items.ItemIds.RawFillet) && !Hunger.Eats(Core.Items.ItemIds.Carrot) && !Hunger.Eats(Core.Items.ItemIds.Peanut), "Fleisch und Fisch, keine Erdnuss");
    }

    [Test]
    public static void FallsHurtAnimalsByKind()
    {
        Assert.Equal(0f, Falls.Damage(EntityKind.Bear, 3.5), "bis dreieinhalb Blöcke tut es nicht weh");
        Assert.True(System.Math.Abs(Falls.Damage(EntityKind.Bear, 10) - 6.5f) < 1e-4, "je Block darüber ein Leben");
        Assert.True(System.Math.Abs(Falls.Damage(EntityKind.Goat, 10) - 2.6f) < 1e-4 && System.Math.Abs(Falls.Damage(EntityKind.Deer, 10) - 3.25f) < 1e-4, "Kletterer und Springer stecken es besser weg");
        Assert.True(Falls.Damage(EntityKind.Crawler, 60) == 0 && Falls.Damage(EntityKind.Scurrier, 60) == 0 && Falls.Damage(EntityKind.Mudwalker, 10) > 6, "Klüftling und Huscher nie, andere Monster schon");
        Assert.True(Falls.CalmDrop == 1 && Falls.MaxDrop(EntityKind.Deer, 10) == 5 && Falls.MaxDrop(EntityKind.Goat, 17) == 8, "Kanten");
        Assert.True(Falls.MaxDrop(EntityKind.Hare, 3) == 4 && Falls.MaxDrop(EntityKind.Hare, 0.5) == 3, "ein Hase springt nicht so tief, verletzt noch weniger");
    }
}
