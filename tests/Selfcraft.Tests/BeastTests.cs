using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Tiere am Server: drohen vor dem Angriff, Mutter und Junge, Jagd und Fressen, Stürze und Kanten, Rassen im Netz und im Spielstand. Gerechnet wird mit
/// angehaltenem Server (<see cref="GameServer.HoldForTest"/>): Minuten Spielzeit dauern Sekunden, und nichts hängt am Tempo des Rechners.
/// </summary>
public static class BeastTests
{
    /// <summary>Eine flache, offene Fläche um Anna, am Mittag; innen 2 × <see cref="Half"/> + 1 Blöcke breit.</summary>
    internal sealed class Field(GameServer server, GameClient client, BlockPos feet)
    {
        public const int Half = 40;
        public GameServer Server => server;
        public GameClient A => client;
        public BlockPos Feet => feet;
        public Vec3d Person { get; private set; }

        /// <summary>Anna ist unverletzt.</summary>
        public bool Unhurt => server.HealthForTest("Anna") > Whole - 0.5f;

        public float Whole { get; private set; }

        public void Heal()
        {
            server.SetHealthForTest("Anna", 100); // höchstens das volle Leben
            Whole = server.HealthForTest("Anna");
        }

        public Vec3d At(double dx, double dz, double up = 0) => new(feet.X + 0.5 + dx, feet.Y + up, feet.Z + 0.5 + dz);

        public int Put(EntityKind kind, byte variant, double dx, double dz, byte breed = 0, double fed = 0.6, int herd = 0, int generation = 0)
        {
            int id = server.SpawnAnimalForTest(kind, variant, At(dx, dz), generation, herd, breed);
            server.SetFedForTest(id, fed);
            return id;
        }

        public void Walk(Vec3d to, bool sneaking = false)
        {
            Person = to;
            server.WalkForTest("Anna", to, sneaking);
        }

        /// <summary>So viele Sekunden Spielzeit, Takt für Takt; <paramref name="each"/> bekommt die Zeit und beendet mit <c>true</c>.</summary>
        public double Run(double seconds, Func<double, bool>? each = null)
        {
            for (int i = 0; i < seconds * GameServer.TicksPerSecond; i++)
            {
                if (each?.Invoke(i / (double)GameServer.TicksPerSecond) == true) return i / (double)GameServer.TicksPerSecond;
                server.StepForTest();
            }
            return seconds;
        }

        public (Act Act, Mood Mood, double Fed, byte Breed, int Prey, float Health, Vec3d At) Beast(int id) => server.BeastForTest(id) ?? throw new Exception("das Tier ist fort");

        public bool Lives(int id) => server.BeastForTest(id) is not null;

        public double Far(int id) => Flat(Beast(id).At - Person);

        public double Between(int a, int b) => Flat(Beast(a).At - Beast(b).At);

        private static double Flat(Vec3d d) => System.Math.Sqrt(d.X * d.X + d.Z * d.Z);

        /// <summary>Leeres Feld, Anna gesund in der Mitte.</summary>
        public void Clear()
        {
            server.RemoveCreaturesNearForTest(At(0, 0), 200);
            Heal();
            Walk(At(0, 0));
            Run(1.5); // bis sie laut Server steht
        }
    }

    internal static void Run(Action<Field> body, WorldSettings? settings = null)
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 3, Admins = ["Anna"], SpawnCreatures = false,
                Settings = settings ?? new WorldSettings(),
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            const int Edge = Field.Half + 1;
            Assert.Eventually(() => new[] { -Edge, 0, Edge }.All(dx => new[] { -Edge, 0, Edge }.All(dz => a.World.HasChunk(feet.Offset(dx, 0, dz).Chunk))), () => a.Poll(_ => { }), "Land ringsum", 60000);
            server.HoldForTest(() =>
            {
                server.SetTimeOfDayForTest(12);
                server.FillForTest(feet.Offset(-Edge, -1, -Edge), feet.Offset(Edge, 7, Edge), BlockIds.Stone);
                server.FillForTest(feet.Offset(-Field.Half, 0, -Field.Half), feet.Offset(Field.Half, 24, Field.Half), BlockIds.Air);
                var field = new Field(server, a, feet);
                field.Clear();
                body(field);
            });
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    private static string Text(IEnumerable<Act> acts)
    {
        var line = new List<Act>();
        foreach (var a in acts) if (line.Count == 0 || line[^1] != a) line.Add(a);
        return string.Join(" → ", line);
    }

    /// <summary>Beobachtet ein Tier und schreibt mit, was es tut.</summary>
    private static List<Act> Observe(Field f, int id, double seconds, Action<double>? each = null)
    {
        var acts = new List<Act>();
        f.Run(seconds, t => { each?.Invoke(t); acts.Add(f.Beast(id).Act); return false; });
        return acts;
    }

    // ---------------- Bären und Menschen ----------------

    [Test]
    public static void ABearThreatensBeforeItCharges() => Run(f =>
    {
        int bluffs = 0, serious = 0;
        for (int round = 0; round < 24; round++)
        {
            f.Clear();
            int bear = f.Put(EntityKind.Bear, Livestock.Male, 6, 0);
            var acts = Observe(f, bear, 4.5);
            int threat = acts.IndexOf(Act.Threaten), rush = acts.FindIndex(a => a is Act.Bluff or Act.Attack);
            Assert.True(threat >= 0 && rush > threat, $"erst drohen, dann rennen ({Text(acts)})");
            double warned = (rush - threat) / (double)GameServer.TicksPerSecond;
            Assert.True(warned is > 1.7 and < 2.6, $"er droht {warned:0.0} s");
            if (acts[rush] == Act.Bluff) bluffs++; else serious++;
        }
        // Er täuscht zu 70 % nur an (Bluffs, geprüft in TemperTests): 12 zu 12 gäbe es da in jedem dreißigsten Lauf, weniger als 8 von 24 in einem von 23 000
        Assert.True(bluffs >= 8 && serious > 0, $"beides kommt vor ({bluffs} zu {serious})");
    });

    /// <summary>Der Scheinangriff hält vor dem Menschen; wer stehen bleibt, bleibt heil, und der Bär geht.</summary>
    [Test]
    public static void StandingStillThroughABluffWorks() => Run(f =>
    {
        int seen = 0;
        for (int round = 0; round < 30 && seen < 6; round++)
        {
            f.Clear();
            int bear = f.Put(EntityKind.Bear, Livestock.Male, 6, 0);
            double nearest = 100;
            var acts = new List<Act>();
            f.Run(14, _ =>
            {
                acts.Add(f.Beast(bear).Act);
                nearest = System.Math.Min(nearest, f.Far(bear));
                return acts[^1] == Act.Attack; // im Ernst: nicht bis zum bitteren Ende zusehen
            });
            if (!acts.Contains(Act.Bluff)) continue;
            seen++;
            Assert.True(!acts.Contains(Act.Attack), $"kein Angriff ({Text(acts)})");
            Assert.True(nearest is > 1.9 and < 3.4, $"er hält kurz davor ({nearest:0.0} Blöcke)");
            Assert.True(acts[^1] is Act.Avoid or Act.Ignore or Act.Watch && f.Far(bear) > 5, $"danach geht er ({Text(acts)}, {f.Far(bear):0.0} Blöcke)");
            Assert.True(f.Unhurt, "Anna ist heil");
        }
        Assert.True(seen >= 6, $"genug Scheinangriffe gesehen ({seen})");
    });

    [Test]
    public static void BackingOffIsRewardedRunningAwayIsNot() => Run(f =>
    {
        for (int round = 0; round < 12; round++)
        {
            bool runs = round % 2 == 1;
            f.Clear();
            int bear = f.Put(EntityKind.Bear, Livestock.Male, 6, 0);
            double speed = runs ? 6.2 : 1.6;
            var acts = Observe(f, bear, 7, t => { if (t > 1) f.Walk(f.At(-System.Math.Min(35, (t - 1) * speed), 0), sneaking: !runs); });
            Assert.True(acts.Contains(Act.Threaten), $"er droht ({Text(acts)})");
            if (runs) Assert.True(acts.Contains(Act.Attack), $"wegrennen löst die Verfolgung aus ({Text(acts)})");
            else Assert.True(!acts.Contains(Act.Attack) && !acts.Contains(Act.Bluff) && f.Unhurt, $"langsam zurück: nichts passiert ({Text(acts)})");
        }
    });

    [Test]
    public static void AMotherStandsBetweenPeopleAndHerYoung() => Run(f =>
    {
        // Weit weg geht sie mit den Jungen davon, ohne zu drohen
        int mother = f.Put(EntityKind.Bear, Livestock.Female, 20, 0, herd: 5), cub = f.Put(EntityKind.Bear, Livestock.Baby, 19, 2, herd: 5);
        var calm = Observe(f, mother, 12);
        Assert.True(calm.Contains(Act.Avoid) && !calm.Any(a => a is Act.Threaten or Act.Bluff or Act.Attack), $"sie meidet Anna ({Text(calm)})");
        Assert.True(f.Far(mother) > 24 && f.Between(mother, cub) < 6, $"und nimmt das Junge mit ({f.Far(mother):0} Blöcke, {f.Between(mother, cub):0.0} auseinander)");

        // Zu nah am Jungen: Es läuft hinter sie, sie warnt kurz und greift an
        f.Clear();
        mother = f.Put(EntityKind.Bear, Livestock.Female, 14, 0, herd: 6);
        cub = f.Put(EntityKind.Bear, Livestock.Baby, 8, 0, herd: 6);
        var acts = Observe(f, mother, 1);
        double cubGap = f.Far(cub), motherGap = f.Far(mother);
        acts.AddRange(Observe(f, mother, 5));
        Assert.True(acts.IndexOf(Act.Threaten) is >= 0 and var warned && acts.IndexOf(Act.Attack) > warned && !acts.Contains(Act.Bluff), $"sie warnt und meint es ernst ({Text(acts)})");
        Assert.True(!f.Unhurt && f.Far(mother) < 4, $"sie erreicht Anna ({f.Far(mother):0.0} Blöcke)");
        Assert.True(cubGap > 8.5 && f.Far(cub) > f.Far(mother) + 2, $"das Junge läuft weg von Anna hinter die Mutter (nach 1 s {cubGap:0.0}, sie {motherGap:0.0}; am Ende {f.Far(cub):0.0})");

        // Erst zwanzig Blöcke von den Jungen entfernt lässt sie ab
        f.Heal();
        f.Walk(f.At(-34, 0));
        f.Run(6);
        Assert.True(f.Beast(mother).Act != Act.Attack, "weit weg ist es vorbei");
    });

    [Test]
    public static void BlackBearsRunAndPolarBearsHunt() => Run(f =>
    {
        int black = f.Put(EntityKind.Bear, Livestock.Male, 9, 0, Breeds.Black, fed: 0.1);
        double farthest = 0; // danach streift er wieder umher
        var acts = Observe(f, black, 6, _ => farthest = System.Math.Max(farthest, f.Far(black)));
        Assert.True(acts.Contains(Act.Flee) && farthest > 18 && !acts.Any(a => a is Act.Attack or Act.Bluff), $"der Schwarzbär flieht, auch hungrig ({Text(acts)}, {farthest:0} Blöcke)");

        f.Clear();
        int polar = f.Put(EntityKind.Bear, Livestock.Male, 22, 0, Breeds.Polar);
        double before = f.Far(polar);
        var stalk = Observe(f, polar, 3);
        Assert.True(stalk.Contains(Act.Stalk) && f.Far(polar) < before - 4 && f.Beast(polar).Mood == Mood.Stalk, $"der Eisbär schleicht heran ({Text(stalk)})");
        double threat = -1, bite = f.Run(20, t =>
        {
            if (threat < 0 && f.Beast(polar).Act == Act.Threaten) threat = t;
            return !f.Unhurt;
        });
        Assert.True(threat >= 0 && bite < 20 && bite - threat >= 2, $"droht und beißt erst danach (droht nach {threat:0.0} s, beißt nach {bite:0.0} s)");
    });

    [Test]
    public static void TheHungryComeForMeatAndTheFullDoNot() => Run(f =>
    {
        f.Server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.RawMeat, 3));
        int hungry = f.Put(EntityKind.Bear, Livestock.Male, 25, 0, fed: 0.1);
        Observe(f, hungry, 4);
        Assert.True(f.Far(hungry) < 21, $"Fleisch in der Hand lockt den Hungrigen ({f.Far(hungry):0.0} Blöcke)");
        f.Clear();
        int full = f.Put(EntityKind.Bear, Livestock.Male, 25, 0, fed: 0.9);
        Assert.True(Observe(f, full, 4).All(a => a == Act.Ignore), "den Satten nicht");
        // Am Boden liegt es besser: Er frisst, statt anzugreifen
        f.Clear();
        f.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
        int eater = f.Put(EntityKind.Bear, Livestock.Male, 16, 0, fed: 0.1);
        f.Server.DropItemForTest(f.At(13, 0), new ItemStack(ItemIds.RawFillet, 8));
        var acts = Observe(f, eater, 14);
        Assert.True(!acts.Contains(Act.Attack) && f.Beast(eater).Fed > 0.9 && acts[^1] == Act.Avoid, $"er frisst sich satt und geht dann weg von ihr ({Text(acts)}, {f.Beast(eater).Fed:0.00})");
        Assert.True(f.Unhurt, "Anna ist heil");
        // Ist niemand da, legt er sich danach hin
        f.Clear();
        f.Walk(f.At(-38, -38));
        eater = f.Put(EntityKind.Bear, Livestock.Male, 16, 10, fed: 0.1);
        f.Server.DropItemForTest(f.At(13, 10), new ItemStack(ItemIds.RawFillet, 8));
        f.Run(16);
        Assert.True(f.Beast(eater).Fed > 0.9 && f.Beast(eater).Mood == Mood.Rest, $"satt und allein legt er sich hin ({f.Beast(eater).Fed:0.00}, {f.Beast(eater).Mood})");
    });

    [Test]
    public static void TheWorldRuleHoldsForBears()
    {
        foreach (var rule in new[] { CreatureHostility.Passive, CreatureHostility.Off })
            Run(f =>
            {
                foreach (byte breed in new[] { Breeds.Brown, Breeds.Black, Breeds.Polar })
                {
                    f.Clear();
                    int bear = f.Put(EntityKind.Bear, Livestock.Female, 5, 0, breed, fed: 0.05, herd: 9);
                    f.Put(EntityKind.Bear, Livestock.Baby, 5, 2, breed, herd: 9);
                    var acts = Observe(f, bear, 8);
                    Assert.True(!acts.Any(a => a is Act.Attack or Act.Bluff) && f.Unhurt, $"{rule}, {Breeds.Of(EntityKind.Bear, breed)!.Name}: greift nicht an ({Text(acts)})");
                    if (rule == CreatureHostility.Off) Assert.True(!acts.Contains(Act.Threaten), "nur friedliche Tiere: droht auch nicht");
                }
            }, new WorldSettings { CreatureHostility = rule });
    }

    // ---------------- Jagd ----------------

    /// <summary>Ein hungriger Wolf reißt ein Tier, frisst am Kadaver und ruht; solange etwas dran ist, kann ihn auch der Spieler ausnehmen.</summary>
    [Test]
    public static void HuntingFeedsAndLeavesACarcass() => Run(f =>
    {
        f.Walk(f.At(-38, -38));
        f.Run(1.5);
        int kills = 0;
        foreach (var (kind, variant) in new[] { (EntityKind.Hare, (byte)0), (EntityKind.Chicken, Chickens.Hen), (EntityKind.Sheep, Livestock.Female), (EntityKind.Goat, Livestock.Female), (EntityKind.Deer, Livestock.Baby) })
        for (int round = 0; round < 4; round++)
        {
            f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 200);
            foreach (var old in f.Server.RemainsForTest()) f.Server.RemoveCreatureForTest(old.Id);
            int prey = f.Put(kind, variant, 14, 0), wolf = f.Put(EntityKind.Wolf, Livestock.Male, 0, 0, fed: 0.15);
            double took = f.Run(45, _ => !f.Lives(prey));
            if (f.Lives(prey)) continue;
            kills++;
            var carcass = f.Server.RemainsForTest().SingleOrDefault(r => r.Kind == EntityKind.Carcass);
            Assert.True(carcass.Species == kind && carcass.Variant == variant && carcass.Eaten == 0, $"{kind}: Kadaver nach {took:0} s");
            f.Run(7);
            var gnawed = f.Server.RemainsForTest().Single();
            Assert.True(f.Beast(wolf).Fed > 0.25 && (gnawed.Kind == EntityKind.Bones || gnawed.Eaten > 0), $"{kind}: er frisst ({f.Beast(wolf).Fed:0.00}, {gnawed.Eaten:0.00})");
            if (kind is not (EntityKind.Hare or EntityKind.Chicken)) Assert.True(gnawed.Eaten < 0.7 && gnawed.Kind == EntityKind.Carcass, $"{kind}: es dauert, bis nichts mehr dran ist ({gnawed.Eaten:0.00})");
            f.Run(40);
            Assert.True(f.Beast(wolf).Fed > 0.45 && f.Beast(wolf).Prey < 0, $"{kind}: satt und ruhig ({f.Beast(wolf).Fed:0.00})");
        }
        Assert.True(kills >= 8, $"genug Jagden gesehen ({kills} von 20)");
    });

    /// <summary>Ein einzelner Wolf bekommt das Reh meist nicht, ein Schaf meist schon.</summary>
    [Test]
    public static void MostDeerGetAway() => Run(f =>
    {
        f.Walk(f.At(0, -39));
        f.Run(1.5);
        int Caught(EntityKind kind, byte variant)
        {
            int caught = 0;
            for (int round = 0; round < 40; round++)
            {
                f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 200);
                foreach (var old in f.Server.RemainsForTest()) f.Server.RemoveCreatureForTest(old.Id);
                int prey = f.Put(kind, variant, -20, 12), wolf = f.Put(EntityKind.Wolf, Livestock.Male, -38, 12, fed: 0.15); // davor 60 Blöcke freie Bahn
                bool began = false;
                f.Run(40, _ => { began |= f.Beast(wolf).Prey >= 0; return !f.Lives(prey) || began && f.Beast(wolf).Prey < 0; });
                if (!f.Lives(prey)) caught++;
            }
            return caught;
        }
        int deer = Caught(EntityKind.Deer, Livestock.Female), hare = Caught(EntityKind.Hare, 0), sheep = Caught(EntityKind.Sheep, Livestock.Female);
        Console.WriteLine($"  Von 40 Jagden eines Wolfs gelingen: Reh {deer}, Hase {hare}, Schaf {sheep}");
        Assert.True(deer is >= 5 and <= 24 && sheep > deer, $"Reh {deer}, Hase {hare}, Schaf {sheep} von 40");
    });

    [Test]
    public static void TheFullDoNotHuntAndOneHuntIsEnough() => Run(f =>
    {
        f.Walk(f.At(-38, -38));
        f.Run(1.5);
        int prey = f.Put(EntityKind.Sheep, Livestock.Female, 10, 0), wolf = f.Put(EntityKind.Wolf, Livestock.Male, 0, 0, fed: 0.6), bear = f.Put(EntityKind.Bear, Livestock.Male, 0, 8, fed: 0.6);
        f.Run(40, _ => { Assert.True(f.Beast(wolf).Prey < 0 && f.Beast(bear).Prey < 0, "satt jagt keiner"); return false; });
        Assert.True(f.Lives(prey), "das Schaf lebt");

        // Zwei fremde Wölfe und ein Bär, alle hungrig, und genug Beute für jeden: Es läuft immer nur eine Jagd
        f.Clear();
        f.Walk(f.At(-38, -38));
        int[] hunters = [f.Put(EntityKind.Wolf, Livestock.Male, 0, 0, fed: 0.1, herd: 21), f.Put(EntityKind.Wolf, Livestock.Male, 0, 12, fed: 0.1, herd: 22), f.Put(EntityKind.Bear, Livestock.Male, 0, -12, fed: 0.1)];
        for (int i = 0; i < 6; i++) f.Put(EntityKind.Hare, 0, 14, i * 5 - 12);
        int began = 0;
        double nearest = 1000;
        var hunting = new HashSet<int>();
        f.Run(60, _ =>
        {
            hunting.RemoveWhere(h => f.Beast(h).Prey < 0);
            foreach (int h in hunters)
                if (f.Beast(h).Prey >= 0 && !hunting.Contains(h))
                {
                    foreach (int other in hunting) nearest = System.Math.Min(nearest, f.Between(h, other));
                    hunting.Add(h);
                    began++;
                }
            return false;
        });
        Assert.True(began > 0 && nearest > Hunger.OneHunt - 1, $"{began} Jagden; neben einer laufenden beginnt keine zweite (nächste {nearest:0} Blöcke entfernt)");
    });

    /// <summary>Durch einen Zaun kommt kein Raubtier, und es beißt auch nicht hindurch: Jede Seite des Pferchs ist aus einer anderen Art Zaun.</summary>
    [Test]
    public static void AFenceKeepsHuntersOut() => Run(f =>
    {
        f.Walk(f.At(-38, -38));
        for (int d = -4; d <= 4; d++)
            foreach (var (x, z, fence) in new[] { (d, -4, BlockIds.StoneFence), (d, 4, BlockIds.IronFence), (-4, d, BlockIds.BoardFence), (4, d, BlockIds.WattleFence) })
                f.Server.FillForTest(f.Feet.Offset(x, 0, z), f.Feet.Offset(x, 0, z), fence);
        f.Server.FillForTest(f.Feet.Offset(4, 0, 0), f.Feet.Offset(4, 0, 0), BlockIds.FenceGate); // geschlossen
        int sheep = f.Put(EntityKind.Sheep, Livestock.Female, 0, 0, generation: 3), tame = f.Put(EntityKind.Goat, Livestock.Female, 1, 1, generation: 3);
        int wolf = f.Put(EntityKind.Wolf, Livestock.Male, 12, 0, fed: 0.05), bear = f.Put(EntityKind.Bear, Livestock.Male, -12, 0, fed: 0.05);
        f.Run(120);
        Assert.True(f.Beast(sheep).Health == Creatures.Get(EntityKind.Sheep).Health && f.Beast(tame).Health == Creatures.Get(EntityKind.Goat).Health, $"hinter dem Zaun passiert keinem etwas (Schaf {f.Beast(sheep).Health:0.0}, Ziege {f.Beast(tame).Health:0.0}, Wolf bei {f.Beast(wolf).At - f.At(0, 0)}, Bär bei {f.Beast(bear).At - f.At(0, 0)})");
        Assert.True(f.Server.AnimalForTest(sheep)!.Value.Tame && f.Server.AnimalForTest(tame)!.Value.Tame, "sie bleiben zahm");
        // Gegenprobe: Es lag am Zaun. Ohne ihn holen sie sich eines
        f.Server.FillForTest(f.Feet.Offset(-4, 0, -4), f.Feet.Offset(4, 0, 4), BlockIds.Air);
        foreach (int hunter in new[] { wolf, bear }) f.Server.SetFedForTest(hunter, 0.05);
        f.Run(120, _ => !f.Lives(sheep) || !f.Lives(tame));
        Assert.True(!f.Lives(sheep) || !f.Lives(tame), "ohne Zaun reißen sie ein Tier");
    });

    [Test]
    public static void TheYoungInheritTheirBreedAndTameStaysTame() => Run(f =>
    {
        int ewe = f.Put(EntityKind.Sheep, Livestock.Female, 5, 0, generation: 4);
        f.Server.SetLivestockForTest(ewe, pregnantInHours: 0);
        f.Run(1);
        var lamb = f.Server.AnimalsOfKindForTest(EntityKind.Sheep).Where(id => id != ewe).ToList();
        Assert.True(lamb.Count == 1 && f.Server.AnimalForTest(lamb[0])!.Value is { Tame: true, Generation: 5 } && f.Beast(lamb[0]).Breed == f.Beast(ewe).Breed, "das Lamm ist zahm und von derselben Rasse");
        // Ein ruhiger Wolf daneben schreckt zahme Tiere nicht, wilde schon
        int wild = f.Put(EntityKind.Goat, Livestock.Female, 3, 9.5);
        f.Put(EntityKind.Wolf, Livestock.Male, 3, 6, fed: 0.9);
        bool fled = false, shy = false;
        f.Run(4, _ => { fled |= f.Server.AnimalMoodForTest(ewe)!.Value.Fleeing; shy |= f.Server.AnimalMoodForTest(wild)!.Value.Fleeing; return false; });
        Assert.True(!fled && shy, $"das zahme Schaf bleibt, die wilde Ziege flieht ({fled}, {shy})");
    });

    // ---------------- Stürze ----------------

    [Test]
    public static void AnimalsFallLikePlayers() => Run(f =>
    {
        foreach (var (kind, factor) in new[] { (EntityKind.Cattle, 1.0), (EntityKind.Goat, 0.4), (EntityKind.Deer, 0.5), (EntityKind.Bear, 1.0), (EntityKind.Crawler, 0.0) })
        {
            f.Clear();
            f.Walk(f.At(-38, -38));
            int id = f.Server.SpawnWildForTest(kind, f.At(5, 5, 8));
            float whole = f.Beast(id).Health;
            f.Run(3);
            double lost = whole - f.Beast(id).Health, expected = (8 - Falls.Safe) * Vitals.FallDamagePerBlock * factor;
            Assert.True(System.Math.Abs(lost - expected) < 0.15, $"{kind}: acht Blöcke tief kosten {lost:0.00} statt {expected:0.00}");
        }
        // Aus dreieinhalb Blöcken nichts, ins Wasser auch nicht
        f.Clear();
        int low = f.Server.SpawnWildForTest(EntityKind.Cattle, f.At(5, 5, 3.4));
        f.Server.FillForTest(f.Feet.Offset(-12, -4, -12), f.Feet.Offset(-6, -1, -6), BlockIds.Water);
        int swims = f.Server.SpawnWildForTest(EntityKind.Cattle, f.At(-9, -9, 15));
        f.Run(4);
        Assert.True(f.Beast(low).Health == 30 && f.Beast(swims).Health == 30, $"{f.Beast(low).Health} und {f.Beast(swims).Health} von 30");
    });

    [Test]
    public static void MonstersThatFallLeaveNothingUnlessYouHitThem() => Run(f =>
    {
        int Loot() => f.Server.LyingForTest().Count(i => i.Item.Id is ItemIds.ClayBall or ItemIds.LimoniteChunk);
        f.Walk(f.At(20, 0));
        int faller = f.Server.SpawnWildForTest(EntityKind.Mudwalker, f.At(0, 0, 21));
        f.Run(4);
        Assert.True(!f.Lives(faller) && Loot() == 0, $"zu Tode gestürzt, ohne Beute ({Loot()})");
        int struck = f.Server.SpawnWildForTest(EntityKind.Mudwalker, f.At(0, 0, 21));
        f.Server.MarkHitForTest(struck);
        f.Run(4);
        Assert.True(!f.Lives(struck) && Loot() > 0, "vom Spieler getroffen und dann gestürzt: Beute");
    });

    [Test]
    public static void CalmAnimalsKeepAwayFromEdgesAndTheHurriedJumpOnlySoFar() => Run(f =>
    {
        // Ein Tafelberg, elf breit und sechs hoch
        f.Server.FillForTest(f.Feet.Offset(-5, 0, -5), f.Feet.Offset(5, 5, 5), BlockIds.Stone);
        f.Walk(f.At(30, 30));
        // Jäger und Beute getrennt: Auf der Flucht springt eine Ziege hier hinunter
        foreach (var kinds in new[] { new[] { EntityKind.Cattle, EntityKind.Deer, EntityKind.Pig, EntityKind.Goat, EntityKind.Hare }, [EntityKind.Wolf, EntityKind.Bear] })
        {
            f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 200);
            var herd = kinds.Select(k => (Kind: k, Id: f.Server.SpawnAnimalForTest(k, Livestock.Male, f.At(0, 0, 6)))).ToList();
            f.Run(90);
            var fell = herd.Where(a => f.Beast(a.Id).At.Y < f.Feet.Y + 5.5).ToList();
            Assert.True(fell.Count == 0, $"nach anderthalb Minuten stehen noch alle oben, außer {string.Join(", ", fell.Select(a => a.Kind))}");
        }
        // Die Scheuche läuft hinauf: Sechs Blöcke sind dem Reh zu tief, der Ziege nicht
        f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 200);
        int deer = f.Server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Female, f.At(0, 0, 6)), goat = f.Server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Female, f.At(1, 1, 6));
        double low = 100;
        f.Run(12, t =>
        {
            f.Walk(f.At(System.Math.Sin(t * 1.5) * 3.5, System.Math.Cos(t * 1.5) * 3.5, 6));
            low = System.Math.Min(low, f.Beast(deer).At.Y - f.Feet.Y);
            return false;
        });
        Assert.True(low > 5.5, $"das Reh springt nicht sechs Blöcke tief ({low:0.0})");
        Assert.True(f.Beast(goat).At.Y < f.Feet.Y + 1 && f.Beast(goat).Health > Creatures.Get(EntityKind.Goat).Health - 2, $"die Ziege schon ({f.Beast(goat).At.Y - f.Feet.Y:0.0} hoch, {f.Beast(goat).Health:0.0} Leben)");
    });

    /// <summary>Den Hang hinunter gejagt kommt jedes Tier mit höchstens ein paar Schrammen unten an, auch wenn es auf jeder Stufe einen oder zwei Blöcke hinuntergeht.</summary>
    [Test]
    public static void RunningDownhillHurtsNobody() => Run(f =>
    {
        foreach (int rise in new[] { 1, 2 })
        {
            const int Top = 16;
            f.Server.FillForTest(f.Feet.Offset(-39, 0, -8), f.Feet.Offset(39, 23, 8), BlockIds.Air);
            for (int step = 0; step * rise < Top; step++) f.Server.FillForTest(f.Feet.Offset(-30 + step, 0, -8), f.Feet.Offset(-30 + step, Top - 1 - step * rise, 8), BlockIds.Stone);
            f.Server.FillForTest(f.Feet.Offset(-39, 0, -8), f.Feet.Offset(-31, Top - 1, 8), BlockIds.Stone);
            foreach (var kind in new[] { EntityKind.Hare, EntityKind.Chicken, EntityKind.Deer, EntityKind.Sheep, EntityKind.Goat, EntityKind.Pig, EntityKind.Cattle, EntityKind.Wolf })
            {
                f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 200);
                byte variant = kind == EntityKind.Wolf ? Livestock.Baby : kind == EntityKind.Chicken ? Chickens.Hen : kind == EntityKind.Hare ? (byte)0 : Livestock.Female;
                int id = f.Server.SpawnAnimalForTest(kind, variant, f.At(-33, 0, Top));
                float whole = f.Beast(id).Health;
                f.Walk(f.At(-38, 0, Top));
                string way = "";
                double top = Top, last = whole;
                f.Run(14, t =>
                {
                    Assert.True(f.Lives(id), $"{kind}, Stufen von {rise}: stürzt zu Tode ({way})");
                    var b = f.Beast(id);
                    double x = b.At.X - f.At(0, 0).X, up = b.At.Y - f.Feet.Y;
                    if (b.Health < last) way += $" {t:0.0}s {x:0.0}/{up:0.0} nach {top:0.0}: {last:0.0}->{b.Health:0.0};";
                    if (up >= top - 0.05 || b.Health < last) top = up;
                    if (way.Length > 0 && b.Health < last) last = b.Health;
                    double by = System.Math.Min(20, x - 1.2), slope = System.Math.Clamp(Top - System.Math.Floor(by + 30) * rise, 0, Top);
                    f.Walk(f.At(by, b.At.Z - f.At(0, 0).Z + System.Math.Sin(t * 6) * 1.2, slope)); // rennt immer dicht dahinter hin und her, sonst beruhigt es sich
                    return false;
                });
                var now = f.Beast(id);
                Assert.True(now.At.Y < f.Feet.Y + Top - 6, $"{kind}, Stufen von {rise}: läuft hinunter ({now.At.Y - f.Feet.Y:0.0} von {Top}{way})");
                Assert.True(now.Health >= 0.9f * whole, $"{kind}, Stufen von {rise}: höchstens ein paar Schrammen ({now.Health:0.0} von {whole:0.0}{way})");
            }
        }
    });

    /// <summary>
    /// Am schnellen Fluss, acht breit und vier tief: Herde und Jäger, ein Bär, der Menschen ausweicht, ein satter Wolf und ein Junges im Wasser kommen alle
    /// wieder an Land, das Junge zur Mutter.
    /// </summary>
    [Test]
    public static void RiversCarryNobodyAway() => Run(f =>
    {
        const int From = 6, To = 13;
        f.Server.FillForTest(f.Feet.Offset(From - 1, -6, -Field.Half), f.Feet.Offset(To + 1, -1, Field.Half), BlockIds.Stone);
        f.Server.FillForTest(f.Feet.Offset(From, -4, -Field.Half), f.Feet.Offset(To, -1, Field.Half), Streams.Make(0, 1, fast: true));
        bool Dry(int id) => f.Beast(id).At is var at && at.Y > f.Feet.Y - 0.1 && at.X - f.Feet.X is < From + 0.5 or > To + 0.5;
        string Where(int id) => (f.Beast(id).At - f.At(0, 0)).ToString();

        // Vom Wolf ins Wasser gehetzt
        int swam = 0;
        for (int round = 0; round < 4; round++)
        {
            f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 200);
            foreach (var old in f.Server.RemainsForTest()) f.Server.RemoveCreatureForTest(old.Id);
            f.Walk(f.At(-39, 39));
            int ewe = f.Put(EntityKind.Sheep, Livestock.Female, 0, -20, herd: 31), lamb = f.Put(EntityKind.Sheep, Livestock.Baby, 1, -21, herd: 31), wolf = f.Put(EntityKind.Wolf, Livestock.Male, -14, -20, fed: 0.1);
            int[] all = [ewe, lamb, wolf];
            var wet = new HashSet<int>();
            f.Run(25, _ => { foreach (int id in all) if (f.Lives(id) && !Dry(id)) wet.Add(id); return false; });
            swam += wet.Count;
            f.Server.SetFedForTest(wolf, 0.9);
            f.Run(20);
            foreach (int id in all) if (f.Lives(id)) Assert.True(Dry(id), $"Runde {round}: nach der Jagd wieder an Land ({(id == wolf ? "Wolf" : id == ewe ? "Schaf" : "Lamm")} bei {Where(id)})");
        }
        Assert.True(swam > 0, "jemand war im Wasser");

        // Der Bär weicht Anna aus, hinter ihm der Fluss
        foreach (byte breed in new[] { Breeds.Brown, Breeds.Black })
        {
            f.Clear();
            f.Walk(f.At(-7, -20));
            int bear = f.Put(EntityKind.Bear, Livestock.Male, 3, -20, breed);
            var acts = Observe(f, bear, 30);
            Assert.True(!acts.Contains(Act.Attack) && f.Unhurt, $"{Breeds.Of(EntityKind.Bear, breed)!.Name}: weicht aus ({Text(acts)})");
            Assert.True(Dry(bear) && f.Far(bear) > 10, $"{Breeds.Of(EntityKind.Bear, breed)!.Name}: an Land und weiter weg ({Where(bear)}, {f.Far(bear):0} Blöcke)");
        }

        // Satt mitten im Fluss, und ein Junges, dessen Mutter am Ufer steht
        f.Clear();
        f.Walk(f.At(-39, 39));
        int full = f.Put(EntityKind.Wolf, Livestock.Male, 9, -30, fed: 0.99), mother = f.Put(EntityKind.Bear, Livestock.Female, 2, -10, herd: 32), cub = f.Put(EntityKind.Bear, Livestock.Baby, 9, -10, herd: 32);
        f.Run(90, _ => Dry(full) && Dry(cub) && Dry(mother) && f.Between(mother, cub) < 14); // wohin die Bärin schlendert, ist Zufall: Es zählt, dass alle ankommen, nicht wann
        Assert.True(Dry(full) && Dry(cub) && Dry(mother), $"Wolf {Where(full)}, Junges {Where(cub)}, Bärin {Where(mother)}");
        Assert.True(f.Between(mother, cub) < 14, $"das Junge findet zur Mutter ({f.Between(mother, cub):0.0} Blöcke)");
    });

    // ---------------- Netz und Spielstand ----------------

    /// <summary>
    /// Alle Arten einmal übers Netz und zurück: Rasse und Stimmung kommen an, und was andere Dinge im selben Feld melden (Glut, Schwimmer), bleibt
    /// unberührt.
    /// </summary>
    [Test]
    public static void EveryKindTravelsWithItsLooks()
    {
        foreach (var kind in Enum.GetValues<EntityKind>())
        {
            bool living = Creatures.TryGet(kind) is not null, beast = living || Remains.Is(kind), breeds = beast || kind == EntityKind.Butterfly; // beim Falter steht hier die Art
            for (int breed = 0; breed < 4; breed++)
                foreach (var mood in Enum.GetValues<Mood>())
                {
                    int look = breeds ? BeastLook.Pack((byte)breed, mood) : breed * 0x01000100 + (int)mood * 7;
                    var sent = new EntitySpawnMsg(77, kind, new Vec3d(1, 2, 3), 0.5f, 3, 129, look);
                    var got = (EntitySpawnMsg)Protocol.Decode(Protocol.Encode(sent)[4..]);
                    Assert.Equal(sent, got, $"{kind}");
                    var e = new ClientEntity(got.Id, got.Kind, got.Position, got.Yaw, got.ItemId, got.Count, got.Look);
                    Assert.True(e.Breed == (breeds ? breed : 0) && e.Mood == (living ? mood : Mood.Calm), $"{kind}: Rasse {e.Breed}, {e.Mood}");
                    if (!beast) Assert.True(HeldLook.Extra(e.Item) == HeldLook.Extra(HeldLook.Stack(3, look)), $"{kind}: das Aussehen des Gegenstands bleibt");
                }
            if (beast) Assert.Equal(new EntityMoodMsg(5, Mood.Threat), (EntityMoodMsg)Protocol.Decode(Protocol.Encode(new EntityMoodMsg(5, Mood.Threat))[4..]), "Stimmung");
        }
    }

    /// <summary>Dasselbe durch den echten Server: jede Art steht einmal da, dazu Kadaver und Knochen, ein Rind im Halfter und ein liegender Gegenstand.</summary>
    [Test]
    public static void TheServerReportsEveryKind()
    {
        var want = new Dictionary<int, (EntityKind Kind, byte Variant, byte Breed)>();
        int ox = -1;
        Run(f =>
        {
            int i = 0;
            Vec3d Spot() => f.At(-30 + i % 24 * 2.6, -30 + i++ / 24 * 2.6); // alle in Sichtweite: Dinge sieht man bis 64 Blöcke weit
            foreach (var def in Creatures.All)
                for (byte breed = 0; breed < Breeds.Count(def.Kind); breed++)
                    foreach (byte variant in Livestock.Is(def.Kind) ? new byte[] { 0, 1, 2, 3 } : [0])
                        want[f.Server.SpawnAnimalForTest(def.Kind, variant, Spot(), breed: breed)] = (def.Kind, variant, breed);
            ox = f.Server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Male, Spot(), generation: 5);
            f.Server.HarnessForTest(ox);
            foreach (var def in Creatures.All.Where(d => Remains.ValidSpecies(d.Kind)))
                for (byte breed = 0; breed < Breeds.Count(def.Kind); breed++) f.Server.SpawnRemainsForTest(EntityKind.Carcass, def.Kind, Spot(), Livestock.Male, breed: breed);
            var remains = f.Server.RemainsForTest();
            f.Run(0.3);
            f.A.Poll(_ => { });
            Assert.Eventually(() => want.Keys.All(f.A.Entities.ContainsKey) && f.A.Entities.ContainsKey(ox) && remains.All(r => f.A.Entities.ContainsKey(r.Id)), () => f.A.Poll(_ => { }), "alle gemeldet");
            foreach (var (id, (kind, variant, breed)) in want)
            {
                var e = f.A.Entities[id];
                Assert.True(e.Kind == kind && e.Breed == breed && e.ItemId == (Core.Figures.AnimalFigures.Variants(kind) > 1 ? variant : 0), $"{kind} {variant}, Rasse {breed}: angekommen als {e.Kind} {e.ItemId}, Rasse {e.Breed}");
            }
            foreach (var r in remains)
                Assert.True(f.A.Entities[r.Id] is var c && (EntityKind)c.ItemId == r.Species && c.Breed == r.Breed && Remains.UnpackVariant(c.Count) == r.Variant, $"Kadaver {r.Species}, Rasse {r.Breed}");
            Assert.True(f.A.Entities[ox] is { Breed: 0, Harness: not null }, "das Rind trägt sein Halfter");
        }, new WorldSettings { CreatureHostility = CreatureHostility.Passive });
    }

    /// <summary>Eine Sau auf dem Weg zu reifen Beeren bleibt scheu: Rennt jemand auf sie zu, läuft sie fort und frisst nicht im Vorbeilaufen.</summary>
    [Test]
    public static void BerriesDoNotMakeAnimalsTrusting() => Run(f =>
    {
        var spot = f.At(3, 0).ToBlockPos();
        var kind = BerryBushes.Kinds[0];
        f.Server.FillForTest(spot.Offset(0, -1, 0), spot.Offset(0, -1, 0), Soil.Dirt(1));
        f.Server.FillForTest(spot, spot, BerryBushes.BlockOf(kind, BushStage.Ripe, BushHealth.Healthy));
        f.Server.SetBushForTest(spot, BushStage.Ripe, BushHealth.Healthy, BushTraits.None, true);
        f.Walk(f.At(-14, 0)); // so weit weg, dass die Sau noch hingeht
        int sow = f.Put(EntityKind.Pig, Livestock.Female, 10, 0);
        double came = f.Run(20, _ => f.Far(sow) < 22);
        Assert.True(came < 20 && f.Server.BushGoalForTest(sow).Goal == spot, $"sie will an den Strauch ({f.Far(sow):0.0} Blöcke)");
        double start = f.Beast(sow).At.X, x = f.Person.X;
        f.Run(4.5, _ =>
        {
            if (f.Far(sow) > 1.5) f.Walk(new Vec3d(x += 6.0 / GameServer.TicksPerSecond, f.Person.Y, f.Person.Z));
            return false;
        });
        Assert.True(f.Beast(sow).At.X > start + 3, $"sie läuft fort ({f.Beast(sow).At.X - start:0.0} Blöcke)");
        Assert.True(f.Server.BushForTest(spot) is { State.Stage: BushStage.Ripe }, "die Beeren sind noch dran");
    });

    [Test]
    public static void MoodsReachTheGame() => Run(f =>
    {
        int bear = f.Put(EntityKind.Bear, Livestock.Male, 6, 0, Breeds.Brown);
        f.Run(1);
        Assert.True(f.Beast(bear).Mood == Mood.Threat, "er droht");
        Assert.Eventually(() => f.A.Entities.TryGetValue(bear, out var e) && e.Mood == Mood.Threat, () => f.A.Poll(_ => { }), "das Spiel sieht es");
    });

    /// <summary>Rasse und Hunger stehen im Spielstand; in einem alten fehlen sie, dann ist es die bisherige Form.</summary>
    [Test]
    public static void BreedsSurviveSavingAndOldWorldsLoad()
    {
        var kept = System.Text.Json.JsonSerializer.Deserialize<SavedAnimal>(System.Text.Json.JsonSerializer.Serialize(new SavedAnimal { Kind = 5, Breed = Breeds.Polar, Fed = 0.3, Eaten = 0.5 }))!;
        Assert.True(kept is { Breed: Breeds.Polar, Fed: 0.3, Eaten: 0.5 }, "gespeichert und gelesen");
        var old = System.Text.Json.JsonSerializer.Deserialize<SavedAnimal>("""{"Kind":4,"X":1,"Y":2,"Z":3,"Health":9,"Variant":1}""")!;
        Assert.True(old is { Breed: 0, Fed: null, Eaten: 0 }, "alter Spielstand");
    }
}
