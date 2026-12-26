using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wesen von Schwein, Schaf, Ziege, Rind und Hase, erst als reine Regeln (<see cref="Temper"/>), dann am Server.</summary>
public static class GrazerTests
{
    private const double Step = 0.25;

    private static TemperDef Who(EntityKind kind, byte breed, byte variant = Livestock.Female, bool rut = false) => Temper.Of(kind, breed, variant, rut)!;

    private static readonly Situation Calm = new() { Pace = Pace.Walk };

    /// <summary>Alle Viertelsekunden eine Entscheidung wie auf dem Server; das Tier selbst bewegt sich dabei nicht.</summary>
    private static List<Act> Stand(TemperDef who, Situation s, double seconds = 10, Act now = Act.Ignore)
    {
        var acts = new List<Act>();
        double since = 60;
        for (double t = 0; t < seconds; t += Step)
        {
            var next = Temper.Next(who, s with { Since = since }, now, 0.5);
            since = next == now ? since + Step : 0;
            acts.Add(now = next);
        }
        return acts;
    }

    private static List<Act> Stand(TemperDef who, double far, double seconds = 10) => Stand(who, Calm with { Distance = far }, seconds);

    private static string Text(IEnumerable<Act> acts)
    {
        var line = new List<Act>();
        foreach (var a in acts) if (line.Count == 0 || line[^1] != a) line.Add(a);
        return string.Join(" → ", line);
    }

    private static void Never(List<Act> acts, string what, params Act[] banned) => Assert.True(!acts.Any(banned.Contains), $"{what}: {Text(acts)}");

    /// <summary>Droht so lange, wie es sein Wesen sagt, und greift dann an.</summary>
    private static void Charges(TemperDef who, Situation s, double after, string what)
    {
        var acts = Stand(who, s, after + 2);
        Assert.True(Text(acts) == "Threaten → Attack" && System.Math.Abs(acts.IndexOf(Act.Attack) * Step - after) < 0.5, $"{what}: droht {after} Sekunden und greift an ({Text(acts)})");
    }

    [Test]
    public static void BoarsGoOutOfTheWayAndWarthogsRun()
    {
        TemperDef sow = Who(EntityKind.Pig, Breeds.Boar), boar = Who(EntityKind.Pig, Breeds.Boar, Livestock.Male), wart = Who(EntityKind.Pig, Breeds.Warthog);
        foreach (var (name, who) in new[] { ("Bache", sow), ("Keiler", boar) })
        {
            var trots = Stand(who, 12);
            Assert.True(trots[0] == Act.Watch && trots[^1] == Act.Avoid, $"{name}: sieht her und trabt aus dem Weg ({Text(trots)})");
            Never(trots, name, Act.Flee, Act.Threaten, Act.Attack);
            var far = Stand(who, 15.5, 20);
            Assert.True(far.Count(a => a == Act.Ignore) > far.Count / 2 && !far.Contains(Act.Avoid), $"{name}: weiter weg wühlt es weiter ({Text(far)})");
        }
        Assert.True(Stand(sow, 5)[^1] == Act.Flee, "vor der Nase rennt die Bache");
        Charges(sow, Calm with { Distance = 10, YoungDistance = 6 }, Temper.MotherWarns, "Bache mit Frischlingen");
        Charges(boar, Calm with { Distance = 3.5 }, boar.ThreatSeconds, "Keiler");
        Never(Stand(boar, 6, 20), "Keiler auf 6 Blöcke", Act.Attack);
        Charges(sow, Calm with { Distance = 3, Cornered = true }, sow.ThreatSeconds, "Bache in der Enge");

        Assert.True(Stand(wart, 15)[^1] == Act.Flee && wart.FleesTo > sow.FleesTo, "das Warzenschwein rennt früh und weit");
        Never(Stand(wart, 4), "solange es wegkann", Act.Threaten, Act.Attack);
        Charges(wart, Calm with { Distance = 5, Cornered = true }, wart.ThreatSeconds, "Warzenschwein in der Enge");
        Assert.True(Text(Stand(wart, Calm with { Distance = 5, Cornered = true }, 4, Act.Flee)) == "Threaten → Attack", "auch mitten auf der Flucht");
        Assert.True(Stand(wart, Calm with { Distance = 12, Cornered = true }, 6, Act.Flee)[^1] is Act.Watch or Act.Avoid, "kommt es nicht weg, rennt es nicht ewig gegen den Zaun");
    }

    [Test]
    public static void SheepAndGoatsKeepTheirDistance()
    {
        TemperDef mouflon = Who(EntityKind.Sheep, Breeds.Mouflon), bighorn = Who(EntityKind.Sheep, Breeds.Bighorn), ram = Who(EntityKind.Sheep, Breeds.Bighorn, Livestock.Male), rutting = Who(EntityKind.Sheep, Breeds.Bighorn, Livestock.Male, rut: true);
        Assert.True(Stand(mouflon, 12)[^1] == Act.Avoid && Stand(mouflon, 8)[^1] == Act.Flee, "Mufflon: geht ab 14 aus dem Weg, flieht ab 9");
        Assert.True(Stand(bighorn, 8)[^1] == Act.Avoid && Stand(bighorn, 6)[^1] == Act.Flee, "das Dickhornschaf lässt einen näher heran");
        Assert.True(mouflon.Uphill && bighorn.Climbs == 2 && !Who(EntityKind.Pig, Breeds.Boar).Uphill, "Wildschafe fliehen bergauf");
        Charges(rutting, Calm with { Distance = 4.5 }, 2, "Dickhornwidder in der Brunft");
        Never(Stand(rutting, 7, 20), "auf 7 Blöcke droht er nur", Act.Attack, Act.Flee);
        Never(Stand(ram, 4.5), "sonst flieht er", Act.Attack, Act.Threaten);
        Assert.True(rutting.Spars && !ram.Spars && ReferenceEquals(Who(EntityKind.Sheep, Breeds.Bighorn, Livestock.Female, rut: true), bighorn), "nur Widder, nur in der Brunft");
        Assert.True(Breeds.Rut(EntityKind.Sheep, 0.85) && !Breeds.Rut(EntityKind.Sheep, 0.5) && !Breeds.Rut(EntityKind.Deer, 0.85) && Breeds.Rut(EntityKind.Deer, 0.75), "Wildschafe im Herbst länger als Hirsche");

        TemperDef goat = Who(EntityKind.Goat, Breeds.PlainGoat), ibex = Who(EntityKind.Goat, Breeds.AlpineIbex), nubian = Who(EntityKind.Goat, Breeds.NubianIbex), snow = Who(EntityKind.Goat, Breeds.SnowGoat);
        Assert.True(Stand(goat, 11)[^1] == Act.Flee && Stand(goat, 13)[^1] != Act.Flee && Stand(nubian, 15)[^1] == Act.Flee, "Ziegen fliehen ab 12, der Nubische Steinbock ab 16 Blöcken");
        Assert.True(ibex.Climbs == 3 && ibex.Uphill && goat.Climbs == 1, "Steinböcke klettern drei Stufen");
        Assert.True(Stand(snow, 11)[^1] == Act.Avoid, "die Schneeziege geht langsam");
        Charges(snow, Calm with { Distance = 3.5 }, 2, "Schneeziege");
        Never(Stand(snow, 6, 20), "auf 6 Blöcke droht sie nur", Act.Attack, Act.Flee);
    }

    [Test]
    public static void CattleStandByTheirCalves()
    {
        TemperDef cow = Who(EntityKind.Cattle, Breeds.Aurochs), bull = Who(EntityKind.Cattle, Breeds.Aurochs, Livestock.Male), wisent = Who(EntityKind.Cattle, Breeds.Wisent), bison = Who(EntityKind.Cattle, Breeds.Bison), bisonBull = Who(EntityKind.Cattle, Breeds.Bison, Livestock.Male);
        Assert.True(Stand(cow, 6)[^1] == Act.Avoid && Stand(cow, 2)[^1] == Act.Flee, "Auerochsenkuh ohne Kalb: geht aus dem Weg");
        Assert.True(Stand(cow, Calm with { Distance = 11, YoungDistance = 9 }).All(a => a == Act.Guard), "mit Kälbern bleibt sie bei ihnen");
        Charges(cow, Calm with { Distance = 5, YoungDistance = 4 }, Temper.MotherWarns, "zu nah am Kalb");
        Charges(bull, Calm with { Distance = 4.5 }, 2, "Stier");
        Assert.True(Stand(bull, 8)[0] == Act.Threaten, "er droht ab 9 Blöcken");
        Never(Stand(bull, 8, 20), "Stier auf 8 Blöcke", Act.Attack, Act.Flee);
        Charges(wisent, Calm with { Distance = 3.5 }, 5, "Wisent: droht lange");
        Assert.True(Stand(wisent, 12)[^1] == Act.Avoid, "und weicht vorher aus");
        Assert.True(Stand(bison, 8)[^1] == Act.Flee && bison.Stampedes && bison.Follows, "Bisons rennen davon, alle zusammen");
        Charges(bisonBull, Calm with { Distance = 4.5 }, 2, "Bisonbulle");
    }

    [Test]
    public static void HaresHideAndRabbitsRunEarly()
    {
        TemperDef hare = Who(EntityKind.Hare, Breeds.FieldHare), snow = Who(EntityKind.Hare, Breeds.SnowHare), rabbit = Who(EntityKind.Hare, Breeds.Rabbit);
        foreach (var who in new[] { hare, snow })
        {
            var hides = Stand(who, 6, 15);
            Assert.True(hides.All(a => a == Act.Watch) && who.Hides, $"er drückt sich ({Text(hides)})");
            Assert.True(Stand(who, 2.5)[^1] == Act.Flee, "bis man fast auf ihn tritt");
            Never(Stand(who, Calm with { Distance = 2.5, Pace = Pace.Sneak }), "wer schleicht, kommt an ihn heran", Act.Flee);
        }
        Assert.True(Stand(rabbit, 8)[^1] == Act.Flee && rabbit.FleesTo < hare.FleesTo && !rabbit.Hides && rabbit.Zigzags && hare.Zigzags, "das Kaninchen flieht früh und nicht weit, beide schlagen Haken");
    }

    /// <summary>Im Pferch gewöhnen sie sich an Menschen, und zu hingelegtem Futter kommen sie, solange niemand rennt.</summary>
    [Test]
    public static void PensAndFoodMakeThemBolder()
    {
        TemperDef sow = Who(EntityKind.Pig, Breeds.Boar), sheep = Who(EntityKind.Sheep, Breeds.Mouflon), boar = Who(EntityKind.Pig, Breeds.Boar, Livestock.Male);
        foreach (var who in new[] { sow, sheep })
        {
            Never(Stand(who, Calm with { Distance = 8, Penned = true }, 20), "im Pferch auf 8 Blöcke", Act.Avoid, Act.Flee);
            Assert.True(Stand(who, Calm with { Distance = 5, Tempted = true }).All(a => a == Act.Ignore), "beim Futter bleibt es");
            Assert.True(Stand(who, Calm with { Distance = 5, Tempted = true, Pace = Pace.Run })[^1] == Act.Flee, "rennt jemand, flieht es auch vom Futter");
        }
        Assert.True(Stand(boar, Calm with { Distance = 3, Tempted = true })[0] == Act.Threaten, "dem Keiler darf man trotzdem nicht zu nahe kommen");
    }

    [Test]
    public static void TheWorldRuleHoldsForAll()
    {
        foreach (var b in Breeds.All)
            foreach (byte variant in new[] { Livestock.Male, Livestock.Female })
                foreach (bool rut in new[] { false, true })
                {
                    if (Temper.Of(b.Kind, b.Id, variant, rut) is not { Grazer: true } who) continue;
                    foreach (double far in new[] { 2.0, 4, 8, 12 })
                        foreach (bool cornered in new[] { false, true })
                        {
                            var s = Calm with { Distance = far, YoungDistance = far, Cornered = cornered };
                            Never(Stand(who, s with { Rule = CreatureHostility.Passive }, 20), $"{b.Female}, friedlich", Act.Attack, Act.Stalk, Act.Approach);
                            Never(Stand(who, s with { Rule = CreatureHostility.Off }, 20), $"{b.Female}, nur friedliche Tiere", Act.Attack, Act.Threaten);
                        }
                    Assert.True(Stand(who, 40).All(a => a == Act.Ignore), $"{b.Female}: weit weg kümmert es niemand");
                }
        // Getroffen wehren sie sich so oft wie bisher; nur das Warzenschwein flieht fast immer
        foreach (var b in Breeds.All.Where(b => b.Kind is EntityKind.Pig or EntityKind.Sheep or EntityKind.Goat or EntityKind.Cattle))
            foreach (byte variant in new[] { Livestock.Male, Livestock.Female })
                Assert.True(b.Kind == EntityKind.Pig && b.Id == Breeds.Warthog || System.Math.Abs(1 - Who(b.Kind, b.Id, variant).FleesWhenHit - Livestock.FightChance(b.Kind, variant)) < 1e-6, $"{Breeds.Name(b.Kind, b.Id, variant)}: wehrt sich so oft wie bisher");
    }

    // ---------------- Am Server ----------------

    private static List<Act> Observe(BeastTests.Field f, int id, double seconds, Action<double>? each = null)
    {
        var acts = new List<Act>();
        f.Run(seconds, t => { each?.Invoke(t); acts.Add(f.Beast(id).Act); return false; });
        return acts;
    }

    /// <summary>Der Steinbock flieht eine drei Blöcke hohe Felswand hinauf, das Wildschwein nicht, und an einer Mauer kommt auch er nicht hoch.</summary>
    [Test]
    public static void IbexClimbWhereOthersCannot() => BeastTests.Run(f =>
    {
        double Up(EntityKind kind, byte breed, ushort wall)
        {
            f.Clear();
            f.Server.FillForTest(f.Feet.Offset(10, 0, -40), f.Feet.Offset(14, 2, 40), wall);
            f.Walk(f.At(-24, 0));
            int id = f.Put(kind, Livestock.Female, 5, 0, breed);
            Assert.True(f.Server.PenOfForTest(id, look: true)?.Penned == false, "es ist frei");
            double most = 0, ground = f.At(0, 0).Y;
            for (double t = 0; t < 8 && most < 2.9; t += 0.5)
            {
                f.Walk(f.Beast(id).At - new Vec3d(6, f.Beast(id).At.Y - ground, 0));
                f.Run(0.5, _ => { most = System.Math.Max(most, f.Beast(id).At.Y - ground); return false; });
            }
            return most;
        }
        double ibex = Up(EntityKind.Goat, Breeds.AlpineIbex, BlockIds.Stone), boar = Up(EntityKind.Pig, Breeds.Boar, BlockIds.Stone), walled = Up(EntityKind.Goat, Breeds.AlpineIbex, BlockIds.Planks);
        Assert.True(ibex >= 2.9 && boar < 1.6 && walled < 1.6, $"Steinbock {ibex:0.0} hoch, Wildschwein {boar:0.0}, Steinbock an der Bretterwand {walled:0.0}");
    });

    /// <summary>Auf der Flucht sucht das Mufflon den Hang.</summary>
    [Test]
    public static void MouflonsFleeUphill() => BeastTests.Run(f =>
    {
        for (int i = 0; i < 6; i++) f.Server.FillForTest(f.Feet.Offset(-40, i, 6 + i * 3), f.Feet.Offset(40, i, 40), BlockIds.Stone);
        double Climbed(EntityKind kind, byte breed)
        {
            double sum = 0;
            for (int round = 0; round < 4; round++)
            {
                f.Clear();
                f.Walk(f.At(-24, 0));
                f.Run(1);
                int id = f.Put(kind, Livestock.Female, -16, 1, breed);
                f.Run(6);
                sum += f.Beast(id).At.Y - f.At(0, 0).Y;
            }
            return sum / 4;
        }
        double mouflon = Climbed(EntityKind.Sheep, Breeds.Mouflon), rabbit = Climbed(EntityKind.Hare, Breeds.Rabbit);
        Assert.True(mouflon > 1.4 && mouflon > rabbit + 1, $"Mufflon {mouflon:0.0} Blöcke höher, Kaninchen {rabbit:0.0}");
    });

    /// <summary>Der Feldhase liegt flach, bis Anna fast vor ihm steht, und rennt dann in Haken davon.</summary>
    [Test]
    public static void AHareHidesAndRunsInHooks() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-20, 0));
        int hare = f.Put(EntityKind.Hare, 0, -8, 0);
        f.Run(2);
        double near = 100;
        bool flat = false;
        var lay = f.Beast(hare).At;
        f.Run(8, t =>
        {
            f.Walk(f.At(-20 + System.Math.Min(14, t * 3), 0));
            var h = f.Beast(hare);
            if (h.Act == Act.Flee) return true;
            near = f.Far(hare);
            flat |= h.Mood == Mood.Stalk;
            return false;
        });
        Assert.True(f.Beast(hare).Act == Act.Flee && near < 4.5 && flat && (f.Beast(hare).At - lay).Length < 3, $"er liegt flach, bis sie {near:0.0} Blöcke vor ihm steht");
        // jede halbe Sekunde die Richtung, in die er rennt
        var last = f.Beast(hare).At;
        var ways = new List<double>();
        for (int i = 0; i < 8; i++)
        {
            f.Walk(f.Person + (f.Beast(hare).At - f.Person) * 0.45);
            f.Run(0.4);
            var at = f.Beast(hare).At;
            ways.Add(System.Math.Atan2(at.Z - last.Z, at.X - last.X));
            last = at;
        }
        int hooks = Enumerable.Range(1, ways.Count - 1).Count(i => System.Math.Abs(System.Math.IEEERemainder(ways[i] - ways[i - 1], System.Math.Tau)) > 0.4);
        Assert.True(hooks >= 2, $"er schlägt Haken ({hooks}; {string.Join(", ", ways.Select(w => $"{w:0.0}"))})");
    });

    /// <summary>Kommen Wölfe, stellen sich die Auerochsen um die Kälber, und die Wölfe holen keines.</summary>
    [Test]
    public static void AurochsRingTheirCalves() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-39, -39));
        int[] big = [.. Enumerable.Range(0, 5).Select(i => f.Put(EntityKind.Cattle, i == 0 ? Livestock.Male : Livestock.Female, 8 + i % 3 * 3, 8 + i / 3 * 4, Breeds.Aurochs, herd: 61))];
        int[] calves = [f.Put(EntityKind.Cattle, Livestock.Baby, 10, 10, Breeds.Aurochs, herd: 61), f.Put(EntityKind.Cattle, Livestock.BabyFemale, 12, 9, Breeds.Aurochs, herd: 61)];
        int[] wolves = [.. Enumerable.Range(0, 3).Select(i => f.Put(EntityKind.Wolf, i == 0 ? Livestock.Male : Livestock.Female, 27, 6 + i * 3, fed: 0.05, herd: 62))];
        int most = 0;
        bool hunted = false, fled = false;
        f.Run(45, _ =>
        {
            most = System.Math.Max(most, big.Count(id => f.Beast(id).Act == Act.Guard && f.Between(id, calves[0]) < 6));
            fled |= big.Any(id => f.Beast(id).Act == Act.Flee);
            hunted |= wolves.Any(id => f.Beast(id).Prey >= 0);
            return !calves.All(f.Lives);
        });
        Assert.True(hunted, "die Wölfe haben es versucht");
        Assert.True(most >= 4 && !fled, $"{most} von 5 stehen um die Kälber{(fled ? ", aber manche fliehen" : "")}");
        Assert.True(calves.All(f.Lives), "beide Kälber leben noch");
    });

    /// <summary>Erschrickt eine Bisonkuh, rennt die ganze Herde mit dem Bullen, und wer im Weg steht, wird umgestoßen.</summary>
    [Test]
    public static void BisonsStampede() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-30, 0));
        int[] herd = [.. Enumerable.Range(0, 6).Select(i => f.Put(EntityKind.Cattle, i == 5 ? Livestock.Male : Livestock.Female, -5 + i % 2 * 3, i * 4 - 10, Breeds.Bison, herd: 63))];
        f.Run(1);
        double shied = f.Run(9, t => { f.Walk(f.At(-30 + System.Math.Min(22, t * 4.3), 0)); return herd.Any(id => f.Beast(id).Act == Act.Flee); });
        f.Run(4.5);
        Assert.True(shied < 9 && herd.All(id => f.Far(id) > 24), $"nach {shied:0.0} s erschrickt eine, und alle rennen ({string.Join(", ", herd.Select(id => $"{f.Beast(id).Act} {f.Far(id):0}"))} Blöcke)");

        int hits = 0;
        for (int round = 0; round < 5 && hits == 0; round++)
        {
            f.Clear();
            f.Walk(f.At(12, 0));
            f.Run(1);
            herd = [.. Enumerable.Range(0, 6).Select(i => f.Put(EntityKind.Cattle, Livestock.Female, -6 + i % 2 * 2, (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2), Breeds.Bison, herd: 64))];
            for (int i = 0; i < 12 && f.Unhurt; i++)
            {
                f.Server.PanicForTest(herd.Select(id => (id, f.At(-20, 0))));
                f.Run(0.5, _ => !f.Unhurt);
            }
            if (!f.Unhurt) hits++;
        }
        double lost = f.Whole - f.Server.HealthForTest("Anna");
        Assert.True(hits > 0 && lost is > 1 and < 9, $"die Herde rennt Anna um ({lost:0.0} Leben)");
    });

    /// <summary>Im Herbst messen sich zwei Dickhornwidder, ohne sich zu verletzen; im Sommer nicht.</summary>
    [Test]
    public static void RamsClashInAutumn() => BeastTests.Run(f =>
    {
        int Clashes(double year, double watcher = -39)
        {
            f.Clear();
            f.Walk(f.At(watcher, watcher < -30 ? -39 : 11));
            double now = f.Server.TotalDays % 108;
            f.Server.PassDaysForTest(System.Math.Floor((year * 108 - now + 108) % 108));
            f.Server.SetTimeOfDayForTest(12);
            int before = f.Server.ClashesForTest;
            int[] rams = [f.Put(EntityKind.Sheep, Livestock.Male, 10, 10, Breeds.Bighorn, herd: 65), f.Put(EntityKind.Sheep, Livestock.Male, 15, 12, Breeds.Bighorn, herd: 65)];
            float whole = f.Beast(rams[0]).Health;
            f.Run(60);
            Assert.True(rams.All(id => f.Beast(id).Health >= whole), "keiner ist verletzt");
            return f.Server.ClashesForTest - before;
        }
        int summer = Clashes(0.5), autumn = Clashes(0.83), watched = Clashes(0.83, -1.5);
        Assert.True(summer == 0 && autumn >= 3, $"Stöße in einer Minute: Sommer {summer}, Herbst {autumn}");
        Assert.True(watched >= 3, $"wer ruhig zusieht, stört sie nicht: {watched} Stöße");
    });

    /// <summary>Eine Rotte liegt am Tag etwa die halbe Zeit, nachts ist sie auf den Beinen.</summary>
    [Test]
    public static void BoarsRestByDay() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-39, -39));
        int[] sounder = [f.Put(EntityKind.Pig, Livestock.Female, 10, 10, herd: 66), f.Put(EntityKind.Pig, Livestock.Female, 12, 11, herd: 66)];
        double Rests(double hour)
        {
            int rest = 0, all = 0;
            f.Server.SetTimeOfDayForTest(hour);
            f.Run(320, t =>
            {
                if (t % 5 > 0.01) return false;
                all++;
                if (f.Beast(sounder[0]).Mood == Mood.Rest) { rest++; Assert.True(f.Beast(sounder[1]).Mood == Mood.Rest || t % 150 < 6, "die Rotte liegt zusammen"); }
                return false;
            });
            return rest / (double)all;
        }
        double day = Rests(10), night = Rests(22.5);
        Assert.True(day is > 0.3 and < 0.7 && night < 0.05, $"am Tag {day:P0}, nachts {night:P0} der Zeit");
    });

    /// <summary>In einer Sackgasse kämpft das Warzenschwein; ein wildes Schwein im Pferch rennt nicht ewig gegen den Zaun.</summary>
    [Test]
    public static void ACorneredWarthogFights() => BeastTests.Run(f =>
    {
        f.Server.FillForTest(f.Feet.Offset(4, 0, -3), f.Feet.Offset(14, 3, 3), BlockIds.Planks);
        f.Server.FillForTest(f.Feet.Offset(4, 0, -1), f.Feet.Offset(12, 3, 1), BlockIds.Air);
        f.Walk(f.At(-12, 0));
        int wart = f.Put(EntityKind.Pig, Livestock.Male, 9, 0, Breeds.Warthog);
        var acts = Observe(f, wart, 14, t => { f.Heal(); f.Walk(f.At(-12 + System.Math.Min(18.5, t * 2.5), 0)); });
        int threat = acts.IndexOf(Act.Threaten), attack = acts.IndexOf(Act.Attack);
        Assert.True(acts.Contains(Act.Flee) && threat >= 0 && attack > threat, $"erst will es weg, dann droht es und greift an ({Text(acts)})");
    });
}
