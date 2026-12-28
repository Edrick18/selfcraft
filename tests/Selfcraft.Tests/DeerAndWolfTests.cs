using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Rassen der Hirsche und Wölfe: erst die reinen Regeln (<see cref="Temper"/>, <see cref="Breeds"/>), dann dieselben Tiere am Server auf dem flachen Feld aus
/// <see cref="BeastTests"/>.
/// </summary>
public static class DeerAndWolfTests
{
    private const double Step = 0.25;

    private static TemperDef Who(EntityKind kind, byte breed, byte variant = Livestock.Female, bool rut = false) => Temper.Of(kind, breed, variant, rut)!;

    private static readonly TemperDef Roe = Who(EntityKind.Deer, Breeds.Roe), Hind = Who(EntityKind.Deer, Breeds.RedDeer), Stag = Who(EntityKind.Deer, Breeds.RedDeer, Livestock.Male),
        Rutting = Who(EntityKind.Deer, Breeds.RedDeer, Livestock.Male, rut: true), Reindeer = Who(EntityKind.Deer, Breeds.Reindeer), Moose = Who(EntityKind.Deer, Breeds.Moose, Livestock.Male),
        MooseCow = Who(EntityKind.Deer, Breeds.Moose), White = Who(EntityKind.Wolf, Breeds.White), Steppe = Who(EntityKind.Wolf, Breeds.Steppe);

    private static readonly Situation Calm = new() { Fed = 1, Pace = Pace.Walk };

    /// <summary>Spielt eine Lage durch, alle Viertelsekunden eine Entscheidung; das Tier rührt sich dabei nicht.</summary>
    private static List<Act> Play(TemperDef who, double seconds, Func<double, Situation> at, Act now = Act.Ignore, double roll = 0.99)
    {
        var acts = new List<Act>();
        double since = 0;
        for (double t = 0; t < seconds; t += Step)
        {
            var next = Temper.Next(who, at(t) with { Since = since }, now, roll);
            since = next == now ? since + Step : 0;
            acts.Add(now = next);
        }
        return acts;
    }

    private static List<Act> Stand(TemperDef who, double far, double seconds = 8) => Play(who, seconds, _ => Calm with { Distance = far, Pace = Pace.Still });

    private static string Text(IEnumerable<Act> acts)
    {
        var line = new List<Act>();
        foreach (var a in acts) if (line.Count == 0 || line[^1] != a) line.Add(a);
        return string.Join(" → ", line);
    }

    private static void Never(List<Act> acts, string what, params Act[] banned) => Assert.True(!acts.Any(banned.Contains), $"{what}: {Text(acts)}");

    // ---------------- Regeln ----------------

    [Test]
    public static void DeerFleeAsFarAsTheirBreedDoes()
    {
        foreach (var (name, who, flees, until) in new[] { ("Reh", Roe, 9.0, 26.0), ("Hirschkuh", Hind, 20, 32), ("Rothirsch", Stag, 20, 32), ("Rentier", Reindeer, 20, 32) })
        {
            Assert.True(Temper.Next(who, Calm with { Distance = flees - 0.1 }, Act.Watch, 0) == Act.Flee && Temper.Next(who, Calm with { Distance = flees + 0.1 }, Act.Watch, 0) == Act.Watch, $"{name}: flieht ab {flees}");
            Assert.True(Temper.Next(who, Calm with { Distance = flees * 0.5 + 0.1, Pace = Pace.Sneak }, Act.Watch, 0) == Act.Watch, $"{name}: wer schleicht, kommt halb so nah heran");
            Assert.True(Temper.Next(who, Calm with { Distance = flees * 1.4, Pace = Pace.Run }, Act.Watch, 0) == Act.Flee, $"{name}: vor einem Rennenden flieht es früher");
            Assert.True(Temper.Next(who, Calm with { Distance = until - 1 }, Act.Flee, 0) == Act.Flee && Temper.Next(who, Calm with { Distance = until + 1 }, Act.Flee, 0) == Act.Watch, $"{name}: bis {until} Blöcke, dann sieht es zurück");
            var stands = Stand(who, flees + 2, 14);
            Assert.True(stands[0] == Act.Watch && stands.Contains(Act.Avoid), $"{name}: sieht her und geht langsam ({Text(stands)})");
            foreach (double far in new[] { 3.0, 8, 15, 22 }) Never(Stand(who, far, 20), $"{name} auf {far} Blöcke", Act.Attack, Act.Bluff, Act.Threaten, Act.Stalk, Act.Approach);
        }
        Assert.True(Roe.Bounds && !Hind.Bounds && Reindeer.Follows && !Roe.Follows, "das Reh springt, Rentiere folgen ihrem Leittier");
    }

    /// <summary>In der Brunft und beim Elch: Wer beim Drohen geht, dem passiert nichts; wer stehen bleibt oder näher kommt, wird gestoßen.</summary>
    [Test]
    public static void MooseAndRuttingStagsHoldTheirGround()
    {
        foreach (var (name, who, near) in new[] { ("Elch", Moose, 8.0), ("Elchkuh", MooseCow, 8), ("Hirsch in der Brunft", Rutting, 9) })
        {
            var close = Stand(who, 4.5);
            Assert.True(close[0] == Act.Threaten && System.Math.Abs(close.IndexOf(Act.Attack) * Step - who.ThreatSeconds) < 0.3, $"{name}: droht zwei Sekunden und greift an ({Text(close)})");
            var wary = Stand(who, near - 1, 12);
            Assert.True(wary[0] == Act.Threaten && wary.Contains(Act.Avoid), $"{name}: auf {near - 1} Blöcke droht er nur und geht ({Text(wary)})");
            Never(wary, name, Act.Attack);
            var leaves = Play(who, 8, t => t < 1 ? Calm with { Distance = 4.5 } : Calm with { Distance = 4.5 + (t - 1) * 1.6, Closing = -1.6, Pace = Pace.Sneak });
            Never(leaves, $"{name}: langsam zurück", Act.Attack);
            var charge = Play(who, 12, _ => Calm with { Distance = 3 }, Act.Attack);
            Assert.True(System.Math.Abs(charge.FindIndex(a => a != Act.Attack) * Step - Temper.ChargeSeconds) < 0.3, $"{name}: rennt nicht lange hinterher ({Text(charge)})");
        }
        foreach (double far in new[] { 9.0, 12, 18 })
        {
            var grazing = Stand(Moose, far, 40);
            Never(grazing, $"Elch auf {far} Blöcke", Act.Flee, Act.Attack, Act.Threaten, Act.Avoid);
            Assert.True(grazing.Contains(Act.Watch) && grazing.Count(a => a == Act.Ignore) > grazing.Count / 2, $"er sieht her und grast weiter ({Text(grazing)})");
        }
        var mother = Play(MooseCow, 4, _ => Calm with { Distance = 12, YoungDistance = 7 });
        Assert.True(mother[0] == Act.Threaten && mother.IndexOf(Act.Attack) * Step is > 0.7 and < 1.3, $"zu nah am Kalb: Sie warnt nur kurz ({Text(mother)})");
        Never(Play(MooseCow, 20, _ => Calm with { Distance = 12, YoungDistance = 14 }), "weit genug vom Kalb", Act.Attack, Act.Threaten);
    }

    [Test]
    public static void HitDeerFightOrFleeByBreed()
    {
        Assert.True(!Temper.StandsAndFights(Roe, 1, false, 0.999) && !Temper.StandsAndFights(Hind, 1, false, 0.999) && !Temper.StandsAndFights(Reindeer, 1, false, 0.999), "Reh, Hirschkuh und Rentierkuh fliehen immer");
        Assert.True(!Temper.StandsAndFights(Stag, 1, false, 0.49) && Temper.StandsAndFights(Stag, 1, false, 0.51), "der Rothirsch wehrt sich jedes zweite Mal");
        Assert.True(Temper.StandsAndFights(Moose, 1, false, 0.06) && !Temper.StandsAndFights(MooseCow, 1, false, 0.49) && Temper.StandsAndFights(MooseCow, 1, true, 0), "der Elchbulle fast immer, die Kuh jedes zweite Mal, mit Kalb immer");
        Assert.True(!Temper.StandsAndFights(Moose, 0.39, false, 0.99), "unter 40 % Leben flieht auch er");
        Assert.True(Who(EntityKind.Deer, Breeds.RedDeer, Livestock.Female, rut: true).ChargesAt == 0 && Rutting.ChargesAt > 0, "Brunft: nur der Hirsch");
        Assert.True(Breeds.Rut(0.75) && !Breeds.Rut(0.6) && !Breeds.Rut(0.9), "Mitte September bis Ende Oktober");
        foreach (var who in new[] { Moose, MooseCow, Rutting })
        {
            Never(Play(who, 12, _ => Calm with { Distance = 3, YoungDistance = 3, Rule = CreatureHostility.Passive }), "friedlich", Act.Attack);
            Never(Play(who, 12, _ => Calm with { Distance = 3, YoungDistance = 3, Rule = CreatureHostility.Off }), "nur friedliche Tiere", Act.Attack, Act.Threaten);
        }
    }

    [Test]
    public static void APolarWolfIsCuriousAndHuntsInItsPack()
    {
        // Es kommt aus 16 Blöcken heran, sieht von 8 aus zu und geht
        double far = 16;
        var now = Act.Ignore;
        double since = 0, nearest = far;
        var acts = new List<Act>();
        for (double t = 0; t < 30; t += Step)
        {
            var next = Temper.Next(White, Calm with { Distance = far, Since = since, Pace = Pace.Still, Left = acts.Count(a => a == Act.Avoid) > 40 }, now, 0.5);
            since = next == now ? since + Step : 0;
            acts.Add(now = next);
            far += now == Act.Approach ? -0.6 : now == Act.Avoid ? 0.6 : 0;
            nearest = System.Math.Min(nearest, far);
        }
        Assert.Equal("Watch → Approach → Watch → Avoid → Ignore", Text(acts), "der neugierige Polarwolf");
        Assert.True(nearest is > 7 and <= 8, $"bis auf {nearest:0.0} Blöcke");
        Assert.True(Temper.Next(White, Calm with { Distance = 4 }, Act.Watch, 0) == Act.Avoid && Temper.Next(White, Calm with { Distance = 9, Closing = 4, Pace = Pace.Run }, Act.Watch, 0) == Act.Avoid, "wer auf ihn zugeht oder rennt, vertreibt ihn");

        var hungry = Play(White, 6, _ => Calm with { Distance = 10, Fed = 0.1 });
        Assert.True(Text(hungry) == "Threaten → Attack" && System.Math.Abs(hungry.IndexOf(Act.Attack) * Step - 1.5) < 0.3, $"hungrig droht er und greift an ({Text(hungry)})");
        Assert.True(Temper.Next(White, Calm with { Distance = 18, Fed = 0.1 }, Act.Ignore, 0) == Act.Stalk, "hungrig kommt er heran");
        Assert.True(Play(White, 6, _ => Calm with { Distance = 10, Fed = 0.5, Pack = true }).Contains(Act.Attack), "rennt das Rudel los, macht auch ein halb satter mit");
        Never(Play(White, 6, _ => Calm with { Distance = 10, Fed = 0.95, Pack = true }), "ein satter nicht", Act.Attack);
        Assert.True(Play(White, 6, _ => Calm with { Distance = 12, YoungDistance = 5 }).Contains(Act.Attack), "Welpen verteidigt er");
    }

    [Test]
    public static void ASteppeWolfFleesAndTakesSmallPrey()
    {
        foreach (double fed in new[] { 1.0, 0.5, 0.05 })
        foreach (double far in new[] { 3.0, 8, 15, 21 })
        {
            var acts = Play(Steppe, 10, _ => Calm with { Distance = far, Fed = fed });
            Assert.True(acts[^1] == Act.Flee, $"flieht auf {far} Blöcke, Hunger {fed} ({Text(acts)})");
            Never(acts, $"auf {far} Blöcke", Act.Attack, Act.Bluff, Act.Threaten);
        }
        bool Takes(byte wolf, EntityKind prey, byte variant, byte breed = 0) => Hunger.Takes(EntityKind.Wolf, wolf, prey, variant, breed);
        Assert.True(Takes(Breeds.Steppe, EntityKind.Hare, 0) && Takes(Breeds.Steppe, EntityKind.Chicken, 0) && Takes(Breeds.Steppe, EntityKind.Sheep, Livestock.Baby) && Takes(Breeds.Steppe, EntityKind.Cattle, Livestock.Baby), "Hase, Huhn und Junge");
        Assert.True(!Takes(Breeds.Steppe, EntityKind.Sheep, Livestock.Female) && !Takes(Breeds.Steppe, EntityKind.Deer, Livestock.Female), "kein Schaf, kein Reh");
        Assert.True(Takes(Breeds.Grey, EntityKind.Deer, Livestock.Male, Breeds.RedDeer) && Takes(Breeds.White, EntityKind.Deer, Livestock.Female, Breeds.Reindeer), "Grau- und Polarwolf jagen Hirsch und Rentier");
        foreach (byte wolf in new[] { Breeds.Grey, Breeds.White })
            Assert.True(!Takes(wolf, EntityKind.Deer, Livestock.Female, Breeds.Moose) && Takes(wolf, EntityKind.Deer, Livestock.Baby, Breeds.Moose), "vom Elch nur das Kalb");
        Assert.True(Temper.Of(EntityKind.Wolf, Breeds.Grey) is null, "der Grauwolf bleibt, wie er ist");
    }

    // ---------------- Rassen ----------------

    [Test]
    public static void BreedsHaveTheirOwnBodiesAndNames()
    {
        CreatureDef Def(byte breed) => Breeds.Def(EntityKind.Deer, breed);
        var (roe, red, moose, rein) = (Def(Breeds.Roe), Def(Breeds.RedDeer), Def(Breeds.Moose), Def(Breeds.Reindeer));
        Assert.True(roe.Height < rein.Height && rein.Height < red.Height && red.Height < moose.Height && moose.Height < 2, $"Reh {roe.Height:0.00}, Rentier {rein.Height:0.00}, Rothirsch {red.Height:0.00}, Elch {moose.Height:0.00}");
        // Vintage Story: Leben 30, 21 und 21 mal 0,95 (Fell), Schaden 12, 12 und 10, die Kühe drei Viertel davon
        Assert.True(System.Math.Abs(red.Health - 28.5) < 0.01 && System.Math.Abs(moose.Health - 20) < 0.01 && System.Math.Abs(rein.Health - 20) < 0.01, "Leben");
        Assert.True(red.Damage == 12 && moose.Damage == 12 && rein.Damage == 10 && moose.FemaleDamage == 0.75f, "Schaden");
        Assert.True(moose.RunSpeed < 6.4 && red.RunSpeed > 8 && moose.ChaseSpeed == 4.5, "der Elch ist langsamer als die anderen");
        Assert.True(Falls.Factor(EntityKind.Deer, Breeds.Moose) > Falls.Factor(EntityKind.Deer, Breeds.RedDeer) && System.Math.Abs(Falls.Damage(EntityKind.Deer, 10, Breeds.Moose) - 4.225f) < 1e-4, "der schwere Elch fällt härter");
        var (grey, steppe) = (Breeds.Def(EntityKind.Wolf, Breeds.Grey), Breeds.Def(EntityKind.Wolf, Breeds.Steppe));
        Assert.True(ReferenceEquals(grey, Creatures.Get(EntityKind.Wolf)) && steppe.Damage == 6 && steppe.Health < grey.Health && Hunger.AfterPeople(steppe) == Hunger.AfterPeople(grey), "Steppenwolf");
        foreach (var (kind, breed, variant, name) in new[]
                 {
                     (EntityKind.Deer, Breeds.Roe, Livestock.Female, "Reh"), (EntityKind.Deer, Breeds.Roe, Livestock.Male, "Rehbock"), (EntityKind.Deer, Breeds.RedDeer, Livestock.Female, "Hirschkuh"),
                     (EntityKind.Deer, Breeds.Moose, Livestock.Baby, "Elchkalb"), (EntityKind.Deer, Breeds.Reindeer, Livestock.Male, "Rentierbulle"), (EntityKind.Wolf, Breeds.White, Livestock.Female, "Polarwölfin"),
                 })
            Assert.Equal(name, Breeds.Name(kind, breed, variant), "Name");
        Assert.True(rein.Name == "Rentier" && roe.Name == "Reh", "die Art heißt nach allen, nicht nach dem Bullen");
        bool Antlers(byte breed, byte variant) => Remains.Loot(Def(breed), variant, 0.6, new Random(5)).Any(i => i.Id == ItemIds.Antler);
        Assert.True(Antlers(Breeds.Reindeer, Livestock.Female) && !Antlers(Breeds.RedDeer, Livestock.Female) && Antlers(Breeds.Moose, Livestock.Male), "ein Geweih trägt bei den Rentieren auch die Kuh");
    }

    [Test]
    public static void HerdsDifferByBreed()
    {
        var rng = new Random(9);
        List<List<byte>> Many(EntityKind kind, byte breed) => [.. Enumerable.Range(0, 400).Select(_ => Livestock.Herd(kind, rng, breed))];
        int Cows(List<byte> h) => h.Count(v => v == Livestock.Female);
        int Bulls(List<byte> h) => h.Count(v => v == Livestock.Male);
        int Young(List<byte> h) => h.Count(Livestock.IsYoung);
        Assert.True(Many(EntityKind.Deer, Breeds.RedDeer).All(h => Bulls(h) == 1 && Cows(h) is 2 or 3 && Young(h) <= 2), "ein Rothirsch mit seinen Kühen");
        var moose = Many(EntityKind.Deer, Breeds.Moose);
        Assert.True(moose.All(h => h.Count(Livestock.IsAdult) == 1 && (Young(h) == 0 || Cows(h) == 1 && Young(h) <= 2)) && moose.Count(h => Young(h) > 0) is > 110 and < 210, "Elche allein oder eine Kuh mit Kalb");
        Assert.True(Many(EntityKind.Deer, Breeds.Reindeer).All(h => h.Count is >= 4 and <= 6 && Young(h) <= 1), "vier bis sechs Rentiere");
        var steppe = Many(EntityKind.Wolf, Breeds.Steppe);
        Assert.True(steppe.All(h => h.Count is 2 or 3 && Bulls(h) == 1 && Cows(h) == 1) && steppe.Count(h => h.Count == 3) is > 40 and < 130, "Steppenwölfe zu zweit, selten mit Welpen");
        Assert.True(Many(EntityKind.Wolf, Breeds.White).All(h => h.Count is >= 2 and <= 5), "Polarwölfe wie Grauwölfe");
    }

    [Test]
    public static void BreedsLiveWhereTheyBelong()
    {
        byte?[] At(EntityKind kind, double mean, double rain, int up, ClimateZone zone) =>
            [.. Enumerable.Range(0, 41).Select(i => Breeds.PickAt(kind, new Place(mean, rain, WorldConstants.SeaLevel + up, zone), false, i / 40.0)).Distinct().Order()];
        Assert.True(At(EntityKind.Deer, 10, 0.6, 5, ClimateZone.Temperate) is [Breeds.Roe, Breeds.RedDeer, Breeds.Whitetail, Breeds.Fallow], "gemäßigter Wald: Reh, Rothirsch, Weißwedel- und Damhirsch");
        Assert.True(At(EntityKind.Deer, 0, 0.6, 5, ClimateZone.Temperate) is [Breeds.RedDeer, Breeds.Moose, Breeds.Reindeer, Breeds.Whitetail, Breeds.Pudu, Breeds.Fallow],
            "Taiga: Elch, Rothirsch, selten Rentier, dazu Weißwedelhirsch, Pudu und Damhirsch");
        Assert.True(At(EntityKind.Deer, -8, 0.3, 5, ClimateZone.Tundra) is [Breeds.Reindeer], "trockene Tundra: Rentier");
        Assert.True(At(EntityKind.Deer, 24, 0.2, 5, ClimateZone.Savanna) is [Breeds.Roe, Breeds.Chital] && At(EntityKind.Deer, 10, 0.2, 5, ClimateZone.Heath) is [Breeds.Roe], "Savanne: Reh und Axishirsch, trockene Heide: Reh");
        Assert.True(At(EntityKind.Wolf, 10, 0.6, 5, ClimateZone.Temperate) is [Breeds.Grey] && At(EntityKind.Wolf, -3, 0.6, 60, ClimateZone.Tundra) is [Breeds.Grey], "Wald und Rand der Tundra: Grauwolf");
        Assert.True(At(EntityKind.Wolf, -9, 0.4, 5, ClimateZone.Tundra) is [Breeds.White] && At(EntityKind.Wolf, -14, 0.4, 5, ClimateZone.Firn) is [Breeds.White], "hoher Norden: Polarwolf");
        Assert.True(At(EntityKind.Wolf, 24, 0.2, 5, ClimateZone.Savanna) is [Breeds.Steppe] && At(EntityKind.Wolf, 9, 0.2, 5, ClimateZone.Heath) is [Breeds.Steppe], "Savanne und Heide: Steppenwolf");
        // Wo die Art lebt, lebt auch eine ihrer Rassen; sonst fehlten dort Tiere
        foreach (var (zone, from, to) in new[] { (ClimateZone.Temperate, -7.0, 32.0), (ClimateZone.Heath, -7, 17), (ClimateZone.Savanna, 12, 32), (ClimateZone.Tundra, -25, -2) })
        foreach (var kind in new[] { EntityKind.Deer, EntityKind.Wolf })
            for (double mean = from; mean <= to; mean += 0.5)
                for (double rain = 0; rain <= 1; rain += 0.1)
                    foreach (int up in new[] { 0, 20, 44, 59, 75 })
                        Assert.True(Breeds.PickAt(kind, new Place(mean, rain, WorldConstants.SeaLevel + up, zone), true, 0.5) is not null, $"{zone}, {mean} °C, Regen {rain:0.0}, {up} über dem Meer: {kind} hat dort eine Rasse");
    }

    // ---------------- Am Server ----------------

    private static List<Act> Observe(BeastTests.Field f, int id, double seconds, Action<double>? each = null)
    {
        var acts = new List<Act>();
        f.Run(seconds, t => { each?.Invoke(t); acts.Add(f.Beast(id).Act); return false; });
        return acts;
    }

    /// <summary>Ein Reh bleibt stehen und sieht her, bis Anna nahe ist; dann springt es davon, und die anderen laufen mit.</summary>
    [Test]
    public static void ARoeFreezesAndBoundsAwayWithItsHerd() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-20, 0));
        int roe = f.Put(EntityKind.Deer, Livestock.Female, -6, 0, herd: 41), other = f.Put(EntityKind.Deer, Livestock.Female, 0, 3, herd: 41);
        var still = Observe(f, roe, 3);
        Assert.True(Text(still).EndsWith("Watch") && f.Beast(roe).Mood == Mood.Alert, $"es sieht her ({Text(still)})");
        double top = 0, ground = f.Beast(roe).At.Y;
        var acts = Observe(f, roe, 6, t =>
        {
            f.Walk(f.At(-20 + System.Math.Min(6, t * 4.3), 0));
            top = System.Math.Max(top, f.Beast(roe).At.Y - ground);
        });
        Assert.True(acts.Contains(Act.Flee) && f.Far(roe) > 24, $"es flieht ({Text(acts)}, {f.Far(roe):0} Blöcke)");
        Assert.True(top is > 0.3 and < 0.9, $"in Sprüngen ({top:0.00} hoch)");
        Assert.True(f.Far(other) > 24, $"das andere läuft mit ({f.Far(other):0} Blöcke)");
    });

    /// <summary>Rentiere fliehen geschlossen, auch wenn sie vorher verstreut standen.</summary>
    [Test]
    public static void ReindeerFleeTogether() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-34, 0));
        int[] herd = [.. Enumerable.Range(0, 5).Select(i => f.Put(EntityKind.Deer, i == 0 ? Livestock.Male : Livestock.Female, -17 + i % 2 * 3, i * 5 - 10, Breeds.Reindeer, herd: 42))];
        double Spread() => herd.Max(a => herd.Max(b => f.Between(a, b)));
        double before = Spread();
        f.Run(5);
        Assert.True(herd.All(id => f.Far(id) > 28), $"alle sind geflohen ({string.Join(", ", herd.Select(id => $"{f.Far(id):0}"))} Blöcke)");
        Assert.True(Spread() < before * 0.75, $"und dabei zusammengerückt ({before:0.0} → {Spread():0.0} Blöcke)");
    });

    [Test]
    public static void AMooseChargesWhoStaysAndLetsTheOthersGo() => BeastTests.Run(f =>
    {
        // Wer stehen bleibt: drohen, rennen, stoßen, ablassen
        int moose = f.Put(EntityKind.Deer, Livestock.Male, 4.5, 0, Breeds.Moose);
        var acts = Observe(f, moose, 5);
        int threat = acts.IndexOf(Act.Threaten), rush = acts.IndexOf(Act.Attack);
        Assert.True(threat >= 0 && rush > threat && (rush - threat) / (double)GameServer.TicksPerSecond is > 1.7 and < 2.6, $"er droht zwei Sekunden ({Text(acts)})");
        double lost = f.Whole - f.Server.HealthForTest("Anna");
        Assert.True(lost > 8, $"und stößt hart zu ({lost:0.0} Leben)");
        acts.AddRange(Observe(f, moose, 8, _ => f.Heal()));
        Assert.True(acts.Skip(rush).Contains(Act.Avoid), $"dann lässt er ab ({Text(acts)})");

        // Wer langsam geht, bleibt heil
        f.Clear();
        moose = f.Put(EntityKind.Deer, Livestock.Male, 6.5, 0, Breeds.Moose);
        acts = Observe(f, moose, 8, t => { if (t > 0.8) f.Walk(f.At(-(t - 0.8) * 1.6, 0), sneaking: true); });
        Assert.True(acts.Contains(Act.Threaten) && !acts.Contains(Act.Attack) && f.Unhurt, $"langsam zurück: nichts passiert ({Text(acts)})");

        // Aus der Ferne kümmert ihn niemand
        f.Clear();
        moose = f.Put(EntityKind.Deer, Livestock.Male, 14, 0, Breeds.Moose);
        acts = Observe(f, moose, 6);
        Assert.True(!acts.Any(a => a is Act.Flee or Act.Avoid or Act.Attack), $"er bleibt ({Text(acts)})");

        // Die Kuh stellt sich vor das Kalb
        f.Clear();
        int cow = f.Put(EntityKind.Deer, Livestock.Female, 11, 0, Breeds.Moose, herd: 43);
        f.Put(EntityKind.Deer, Livestock.Baby, 7, 0, Breeds.Moose, herd: 43);
        acts = Observe(f, cow, 4);
        Assert.True(acts.Contains(Act.Threaten) && acts.Contains(Act.Attack), $"sie greift an ({Text(acts)})");
    });

    [Test]
    public static void APolarWolfComesCloserAndLeaves() => BeastTests.Run(f =>
    {
        int wolf = f.Put(EntityKind.Wolf, Livestock.Male, 17, 0, Breeds.White, fed: 0.9);
        double nearest = 100;
        var acts = Observe(f, wolf, 30, _ => nearest = System.Math.Min(nearest, f.Far(wolf)));
        Assert.True(acts.Contains(Act.Approach) && acts.Contains(Act.Avoid) && !acts.Any(a => a is Act.Attack or Act.Threaten or Act.Bluff), $"er kommt und geht ({Text(acts)})");
        Assert.True(nearest is > 6 and < 9, $"bis auf {nearest:0.0} Blöcke");
        Assert.True(f.Unhurt, "Anna ist heil");

        // Hungrig greift das ganze Rudel an, auch die, die selbst noch nicht hungrig sind
        f.Clear();
        int[] pack = [f.Put(EntityKind.Wolf, Livestock.Male, 11, 0, Breeds.White, fed: 0.1, herd: 44), f.Put(EntityKind.Wolf, Livestock.Female, 12, 3, Breeds.White, fed: 0.5, herd: 44)];
        var seen = new HashSet<int>();
        f.Run(8, _ =>
        {
            f.Heal();
            foreach (int id in pack) if (f.Beast(id).Act == Act.Attack) seen.Add(id);
            return seen.Count == 2;
        });
        Assert.Equal(2, seen.Count, "beide greifen an");
    });

    [Test]
    public static void SteppeWolvesFleeRestByDayAndLeaveSheepAlone() => BeastTests.Run(f =>
    {
        int wolf = f.Put(EntityKind.Wolf, Livestock.Male, 14, 0, Breeds.Steppe, fed: 0.1);
        double farthest = 0;
        var acts = Observe(f, wolf, 6, _ => farthest = System.Math.Max(farthest, f.Far(wolf)));
        Assert.True(acts.Contains(Act.Flee) && farthest > 24 && !acts.Any(a => a is Act.Attack or Act.Stalk), $"er flieht, auch hungrig ({Text(acts)}, {farthest:0} Blöcke)");

        // Am Tag ruht er, nachts jagt er: den Hasen, nicht das Schaf
        f.Clear();
        f.Walk(f.At(-39, -39));
        wolf = f.Put(EntityKind.Wolf, Livestock.Male, 20, 20, Breeds.Steppe, fed: 0.25);
        f.Run(4);
        Assert.True(f.Beast(wolf).Mood == Mood.Rest, $"am Mittag ruht er ({f.Beast(wolf).Mood})");
        f.Server.SetTimeOfDayForTest(23);
        int sheep = f.Put(EntityKind.Sheep, Livestock.Female, 15, 20), hare = f.Put(EntityKind.Hare, 0, 29, 20);
        int prey = -1;
        f.Run(8, _ => (prey = f.Beast(wolf).Prey) >= 0);
        f.Server.SetTimeOfDayForTest(12);
        Assert.True(prey == hare, $"er jagt den Hasen ({(prey == sheep ? "das Schaf" : prey == hare ? "den Hasen" : "nichts")})");
    });

    /// <summary>Ein Grauwolf greift keinen Elch an, wohl aber sein Kalb; der Elch flieht vor ihm nicht.</summary>
    [Test]
    public static void WolvesLeaveGrownMooseAlone() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-39, -39));
        int wolf = f.Put(EntityKind.Wolf, Livestock.Male, 10, 10, fed: 0.1), moose = f.Put(EntityKind.Deer, Livestock.Male, 20, 10, Breeds.Moose);
        bool fled = false;
        f.Run(8, _ => { fled |= f.Beast(moose).Act == Act.Flee; Assert.True(f.Beast(wolf).Prey < 0, "keine Beute"); return false; });
        Assert.True(!fled, "der Elch bleibt stehen");
        int calf = f.Put(EntityKind.Deer, Livestock.Baby, 20, 14, Breeds.Moose);
        f.Run(8, _ => f.Beast(wolf).Prey == calf);
        Assert.Equal(calf, f.Beast(wolf).Prey, "das Kalb jagt er");
    });

    /// <summary>
    /// Der Elch ist breiter als ein Block und fast zwei hoch. Zwischen Stämmen mit niedrigen Ästen und unter Vorsprüngen kommt er so weit herum wie ein Rind und
    /// bleibt nirgends hängen; durch ein zwei Blöcke breites und zwei hohes Tor rennt er hindurch.
    /// </summary>
    [Test]
    public static void AMooseDoesNotGetStuckInTheWoods() => BeastTests.Run(f =>
    {
        var rng = new Random(4);
        for (int x = -36; x <= 36; x += 5)
        for (int z = -36; z <= 36; z += 5)
        {
            var at = f.Feet.Offset(x + rng.Next(2), 0, z + rng.Next(2));
            f.Server.FillForTest(at, at.Offset(0, 5, 0), BlockIds.Log);
            f.Server.FillForTest(at.Offset(-1, 2, -1), at.Offset(1, 2, 1), BlockIds.Leaves); // unterste Äste zwei Blöcke hoch
            f.Server.FillForTest(at, at.Offset(0, 5, 0), BlockIds.Log);
        }
        f.Walk(f.At(-39, -39));
        double Roamed(EntityKind kind, byte breed, out double longest)
        {
            int[] ids = [.. Enumerable.Range(0, 8).Select(i => f.Put(kind, Livestock.Male, -14 + i % 4 * 10 + 3, -10 + i / 4 * 20 + 3, breed))];
            var last = ids.ToDictionary(id => id, id => f.Beast(id).At);
            var since = ids.ToDictionary(id => id, _ => 0.0);
            double way = 0, worst = 0;
            f.Run(240, t =>
            {
                if (t % 1 > 0.01) return false;
                foreach (int id in ids)
                {
                    var at = f.Beast(id).At;
                    double step = System.Math.Sqrt((at.X - last[id].X) * (at.X - last[id].X) + (at.Z - last[id].Z) * (at.Z - last[id].Z));
                    way += step;
                    if (step > 0.3) since[id] = t;
                    worst = System.Math.Max(worst, t - since[id]);
                    last[id] = at;
                }
                return false;
            });
            foreach (int id in ids) f.Server.RemoveCreatureForTest(id);
            longest = worst;
            return way / ids.Length;
        }
        double moose = Roamed(EntityKind.Deer, Breeds.Moose, out double stuck), cattle = Roamed(EntityKind.Cattle, 0, out double stood);
        Console.WriteLine($"  In vier Minuten: Elch {moose:0} Blöcke, längste Pause {stuck:0} s; Rind {cattle:0} Blöcke, {stood:0} s");
        Assert.True(moose > cattle * 0.7 && stuck < System.Math.Max(60, stood * 1.5), $"Elch {moose:0} Blöcke, längste Pause {stuck:0} s; Rind {cattle:0} Blöcke, {stood:0} s");

        f.Server.FillForTest(f.Feet.Offset(-36, 0, -36), f.Feet.Offset(37, 6, 37), BlockIds.Air);
        f.Server.FillForTest(f.Feet.Offset(2, 0, -20), f.Feet.Offset(2, 4, 20), BlockIds.Stone);
        f.Server.FillForTest(f.Feet.Offset(2, 0, -1), f.Feet.Offset(2, 1, 0), BlockIds.Air);
        f.Clear();
        f.Walk(f.At(-0.3, -0.5));
        f.Run(1);
        int charging = f.Put(EntityKind.Deer, Livestock.Male, 4.3, -0.5, Breeds.Moose);
        double hurt = f.Run(6, _ => !f.Unhurt);
        Assert.True(hurt < 6, $"er kommt durch das Tor (steht {f.Far(charging):0.0} Blöcke vor ihr)");
    });
}
