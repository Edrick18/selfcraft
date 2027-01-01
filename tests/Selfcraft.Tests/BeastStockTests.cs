using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Raubtiere rotten nichts aus: Nach drei Spieltagen mit einem Rudel vor der Tür leben noch mindestens 70 % der Beutetiere, die ohne Raubtiere lebten.
/// Dazu, was das Verhalten an Rechenzeit kostet.
/// </summary>
public static class BeastStockTests
{
    private const int Days = 3, Fills = 5;

    /// <summary>Weidetiere am Anfang (Mittel aus <see cref="Fills"/> Würfen) und im Mittel des letzten Tags, davon Beute von Wolf und Bär; Räuber im Mittel aller Tage, Jagden, Gerissene und Abgestürzte; am letzten Tag weiter als 96 Blöcke weg.</summary>
    private sealed record Stock(double First, double Last, double FirstPrey, double Prey, double Hunters, int Hunts, int Torn, int Fallen, double Outside);

    /// <summary>
    /// Eine Welt mit ihren eigenen Tieren; der Spieler steht still. Mit Raubtieren steht jeden Morgen, an dem keines mehr da ist, ein hungriges Rudel
    /// vor der Tür, denn von selbst kommt in manchen Welten keines. <paramref name="daily"/> bekommt am Ende jedes Tags eine Zeile mit den Werten des Tags.
    /// </summary>
    private static Stock Live(StartingClimate climate, long seed, int days, bool hunters, Action<string>? daily = null)
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = seed, ViewDistance = 6, Admins = ["Anna"], SpawnCreatures = true,
                Settings = new WorldSettings { StartingClimate = climate, CreatureHostility = CreatureHostility.Off, HungerSpeed = 0 },
            });
            server.KeepPredatorsAwayForTest = true;
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => new[] { -80, 0, 80 }.All(dx => new[] { -80, 0, 80 }.All(dz => a.World.HasChunk(feet.Offset(dx, 0, dz).Chunk))), () => a.Poll(_ => { }), "Land ringsum", 60000);
            Stock stock = null!;
            double first = 0, firstPrey = 0;
            double allWolves = 0;
            // Der Takt lässt sich nur fünf Minuten am Stück anhalten: jeden Tag einzeln
            for (int day = 1; day <= days; day++)
            {
                double prey = 0, grazers = 0, wolves = 0, outside = 0, ms = 0, worst = 0;
                int counts = 0, most = 0, present = 0;
                server.HoldForTest(() =>
                {
                    if (day == 1)
                    {
                        // Das Land füllt sich, dann kommt das Rudel dorthin, wo schon ein Tier steht. Wie viele Herden dabei kommen, ist gewürfelt: Als Anfang
                        // zählt deshalb, was dieses Land im Mittel trägt, nicht der eine Wurf, mit dem es losgeht
                        for (int fill = 0; fill < Fills; fill++)
                        {
                            if (fill > 0) server.RemoveCreaturesNearForTest(a.StartPosition, 400);
                            server.SpawnAnimalsForTest(900);
                            var c = server.CensusForTest();
                            (firstPrey, first) = (firstPrey + c.Prey / (double)Fills, first + c.Grazers / (double)Fills);
                        }
                    }
                    // Hungrig zieht ein Rudel weiter, und dann kommt manchmal tagelang keines: Wie viele Räuber eine Welt sah, war Glückssache
                    if (hunters && server.CensusForTest().Hunters == 0)
                    {
                        server.KeepPredatorsAwayForTest = false;
                        var spot = Land(server, a.StartPosition) is [var grazer, ..] ? grazer + new Vec3d(3, 1, 0) : a.StartPosition + new Vec3d(30, 2, 0);
                        foreach (int id in server.SpawnHerdForTest(EntityKind.Wolf, spot, [Livestock.Male, Livestock.Female, Livestock.Female])) server.SetFedForTest(id, 0.1);
                    }
                    int ticks = (int)(server.SecondsPerDayForTest * GameServer.TicksPerSecond);
                    for (int i = 0; i < ticks; i++)
                    {
                        server.StepForTest();
                        (ms, worst) = (ms + server.LandAnimalMsForTest, System.Math.Max(worst, server.LandAnimalMsForTest));
                        if (i % 200 != 0) continue;
                        a.Poll(_ => { }); // sonst staut sich, was der Server schickt
                        Assert.True(server.HealthForTest("Anna") > 0, "Anna lebt, um Tote erscheinen keine Tiere");
                        server.SetHealthForTest("Anna", 100); // drei Tage im Freien: sie verhungert und erfriert nicht
                        server.SetBodyTemperatureForTest("Anna", 37); // auch im Eisland ohne Kleidung
                        var c = server.CensusForTest();
                        (prey, grazers, wolves, counts, most) = (prey + c.Prey, grazers + c.Grazers, wolves + c.Hunters, counts + 1, System.Math.Max(most, c.Grazers + c.Hunters));
                        if (c.Hunters > 0) present++;
                        outside += Land(server, a.StartPosition).Count(p => Flat(p - a.StartPosition) > 96);
                    }
                    var end = server.CensusForTest();
                    allWolves += wolves / counts;
                    stock = new(first, grazers / counts, firstPrey, prey / counts, allWolves / day, end.Hunts, end.Torn, end.Fallen, outside / counts);
                    daily?.Invoke($"Tag {day}: Weidetiere {grazers / counts:0.0} ({outside / counts:0.0} jenseits von 96 Blöcken), davon Beute {prey / counts:0.0}, Räuber {wolves / counts:0.0} (da in {100 * present / counts} % der Zeit), "
                        + $"zusammen höchstens {most}; bisher {end.Packs} neue Gruppen, {end.Hunts} Jagden, {end.Torn} gerissen, {end.Fallen} abgestürzt; {ms / ticks:0.000} ms je Takt, schlechtester {worst:0.0}");
                });
                a.Poll(_ => { });
            }
            return stock;
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    private static double Flat(Vec3d d) => System.Math.Sqrt(d.X * d.X + d.Z * d.Z);

    /// <summary>Wo die Weidetiere an Land stehen.</summary>
    private static List<Vec3d> Land(GameServer server, Vec3d around) => [.. server.CreaturesNearForTest(around, 400)
        .Where(c => Creatures.Get(c.Kind).Category == CreatureCategory.Passive && !WaterCreatures.Is(c.Kind)).Select(c => c.At)];

    /// <summary>
    /// Fünf Welten, jede verglichen mit ihrem eigenen Anfang: Ohne Raubtiere bleibt der Bestand etwa so (<see cref="WithoutHuntersTheStockStays"/>).
    /// Welche Herden kommen, würfelt jede Welt selbst; zwei verschiedene gegeneinander zu halten, mäße vor allem das.
    /// Je Welt streut die Beute um ein Viertel. Liegt das Mittel knapp über oder unter der Grenze, entscheiden deshalb erst fünf weitere Welten,
    /// zusammen mit den ersten: So fällt die Prüfung nicht mehr durch Pech durch, und ein echter Schwund rutscht seltener durch als mit drei Welten.
    /// </summary>
    private static void Compare(StartingClimate climate, params long[] seeds)
    {
        const double Least = 0.7, Clear = 0.8;
        static double Prey(Stock[] w) => w.Sum(x => x.Prey) / w.Sum(x => x.FirstPrey);
        static double All(Stock[] w) => w.Sum(x => x.Last) / w.Sum(x => x.First);
        Stock[] Worlds(long[] which)
        {
            var found = new Stock[which.Length];
            Parallel.For(0, which.Length, i => found[i] = Live(climate, which[i], Days, true));
            return found;
        }
        var stock = Worlds(seeds);
        if (Prey(stock) < Clear || All(stock) < Clear)
        {
            Console.WriteLine($"  {climate}: knapp mit {Prey(stock):P0} der Beute und {All(stock):P0} aller Weidetiere, fünf Welten mehr");
            long[] more = [.. seeds.Select(s => s + 5000)];
            (stock, seeds) = ([.. stock, .. Worlds(more)], [.. seeds, .. more]);
        }
        for (int i = 0; i < seeds.Length; i++)
            Console.WriteLine($"  {climate}, Welt {seeds[i]}: Weidetiere {stock[i].Last:0.0} von {stock[i].First:0.0}, davon Beute {stock[i].Prey:0.0} von {stock[i].FirstPrey:0.0}, Räuber {stock[i].Hunters:0.0}, "
                + $"{stock[i].Torn} gerissen in {stock[i].Hunts} Jagden, {stock[i].Fallen} abgestürzt");
        double prey = Prey(stock), all = All(stock);
        Console.WriteLine($"  Bestand {climate}: Beute {prey:P0}, alle Weidetiere {all:P0}");
        // Ein Rudel oder eine Herde auf der Flucht verlässt manchmal das Land um den Spieler: Geprüft wird über alle Welten
        // Räuber zählen über alle Tage und Welten: im Mittel mindestens einer
        Assert.True(stock.Average(w => w.First) >= 4 && stock.Average(w => w.Hunters) >= 1 && stock.Average(w => w.Hunts) >= 1,
            $"genug Weidetiere ({stock.Sum(w => w.First):0.0}), Räuber ({stock.Sum(w => w.Hunters):0.0}) und Jagden ({stock.Sum(w => w.Hunts)})");
        Assert.True(prey >= Least && all >= Least, $"nach {Days} Tagen leben noch {prey:P0} der Beute und {all:P0} aller Weidetiere");
    }

    /// <summary>
    /// Der Bestand wächst nicht, obwohl Tiere abwandern und neue Herden kommen: Was weiter weg ist, als es zählt, gibt es nicht mehr. Zählten sie
    /// bis 96 Blöcke und verschwanden erst ab 128, waren es nach neun Tagen bis zu 254 % des Anfangs; zählten sie bis 128, stand in Warm 816 nach acht Tagen
    /// kein Tier mehr in Sicht.
    /// </summary>
    [Test]
    public static void WithoutHuntersTheStockStays()
    {
        var alone = Live(StartingClimate.Temperate, 4711, 1, false);
        Console.WriteLine($"  Bestand ohne Räuber: Weidetiere {alone.Last:0.0} von {alone.First:0.0}, {alone.Outside:0.00} jenseits von 96 Blöcken, {alone.Fallen} abgestürzt");
        Assert.True(alone.Hunters == 0 && alone.Last >= 0.7 * alone.First && alone.Last <= GameServer.AnimalsPerPlayer + 6, $"{alone.Last:0.0} von {alone.First:0.0}"); // die letzte Herde darf über die Grenze ragen
        Assert.True(alone.Outside < 0.1, $"{alone.Outside:0.00} leben weiter weg, als sie zählen");
    }

    [Test]
    public static void PreySurvivesInTemperateLand() => Compare(StartingClimate.Temperate, 4711, 4712, 4713, 4714, 4715);

    [Test]
    public static void PreySurvivesInWarmLand() => Compare(StartingClimate.Warm, 815, 816, 817, 818, 819);

    [Test]
    public static void PreySurvivesInCoolLand() => Compare(StartingClimate.Cool, 2024, 2025, 2026, 2027, 2028);

    [Test]
    public static void PreySurvivesInIcyLand() => Compare(StartingClimate.Icy, 99, 100, 101, 102, 103);

    /// <summary>
    /// Keiler, Bachen und Auerochsen reißt und vertreibt kein Rudel. Kämen sie neben ihm nach wie sonst, nähmen sie der Beute mit jedem Tag mehr Plätze weg:
    /// im kühlen Land sank sie in fünf Tagen von 12 auf 10 Tiere, ohne Raubtiere blieb sie bei 12 (<see cref="Hunger.OnlyPrey"/>).
    /// </summary>
    [Test]
    public static void BesideAPackOnlyPreyFillsTheGaps()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 6, Admins = ["Anna"], SpawnCreatures = true,
                Settings = new WorldSettings { CreatureHostility = CreatureHostility.Off, HungerSpeed = 0 },
            });
            server.KeepPredatorsAwayForTest = true;
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => new[] { -64, 0, 64 }.All(dx => new[] { -64, 0, 64 }.All(dz => a.World.HasChunk(feet.Offset(dx, 0, dz).Chunk))), () => a.Poll(_ => { }), "Land ringsum", 60000);
            int Filled(bool pack)
            {
                int defiant = 0;
                for (int round = 0; round < (pack ? 12 : 90) && (pack || defiant == 0); round++) // ohne Raubtier genügt der erste, der kommt
                {
                    server.RemoveCreaturesNearForTest(a.StartPosition, 400);
                    var own = Enumerable.Range(0, 4).Select(i => server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, a.StartPosition + new Vec3d(4 + i, 1, 4))).ToHashSet();
                    server.KeepPredatorsAwayForTest = !pack;
                    if (pack) server.SpawnAnimalForTest(EntityKind.Wolf, Livestock.Male, a.StartPosition + new Vec3d(-20, 1, 0));
                    server.SpawnAnimalsForTest(300);
                    var c = server.CensusForTest();
                    Assert.True(c.Grazers > own.Count + 4, $"das Land füllt sich ({c.Grazers})");
                    defiant += new[] { EntityKind.Pig, EntityKind.Cattle }.SelectMany(k => server.AnimalsOfKindForTest(k)).Count(id => !own.Contains(id) && server.AnimalForTest(id) is { } it && Livestock.IsAdult(it.Variant));
                }
                return defiant;
            }
            (int alone, int beside) = (0, 0);
            server.HoldForTest(() => (alone, beside) = (Filled(false), Filled(true)));
            Console.WriteLine($"  Neben vier Auerochsen kommen {alone} Wehrhafte nach, mit einem Wolf in zwölf Anläufen {beside}");
            Assert.True(alone > 0 && beside == 0, $"ohne Raubtier {alone}, mit Raubtier {beside}");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    /// <summary>
    /// Pendelt sich der Bestand ein, oder wächst er immer weiter? Eine lange Messung, nur auf Wunsch: Die Umgebungsvariable <c>SELFCRAFT_BESTAND</c> nennt
    /// die Spieltage. Gezählt wird im ganzen geladenen Land. Eine Welt läuft zum Vergleich auch ohne Raubtiere.
    /// </summary>
    [Test]
    public static void StockOverManyDays()
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("SELFCRAFT_BESTAND"), out int days)) return;
        (StartingClimate Climate, long Seed, bool Hunters)[] worlds =
            [(StartingClimate.Warm, 816, true), (StartingClimate.Warm, 817, true), (StartingClimate.Icy, 99, true), (StartingClimate.Warm, 816, false)];
        Parallel.ForEach(worlds, w => Live(w.Climate, w.Seed, days, w.Hunters, line => Console.WriteLine($"  Bestand {w.Climate}, Welt {w.Seed}{(w.Hunters ? "" : " ohne Räuber")}, {line}")));
    }

    private static readonly string[] Names = ["Anna", "Bert", "Cleo", "Dora"];

    /// <summary>
    /// Vier Spieler im selben Land; <paramref name="apart"/>: so viele Blöcke auseinander (0: an einem Ort). <paramref name="body"/> läuft im angehaltenen
    /// Takt und bekommt, was zwischendurch zu tun ist, damit sich bei den Spielern nichts staut.
    /// </summary>
    private static void WithFour(int apart, Action<GameServer, Vec3d[], Action> body)
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 5, Admins = ["Anna"], SpawnCreatures = true,
                Settings = new WorldSettings { CreatureHostility = CreatureHostility.Passive, GraceDays = 30 },
            });
            server.Start();
            GameClient[] players = [.. Names.Select(n => GameClient.Connect("127.0.0.1", server.Port, n, TimeSpan.FromSeconds(10)))];
            void Poll() { foreach (var p in players) p.Poll(_ => { }); }
            var home = players[0].StartPosition;
            var at = new Vec3d[4];
            for (int i = 0; i < 4; i++)
            {
                int x = (int)home.X + (i & 1) * apart, z = (int)home.Z + (i >> 1) * apart;
                var g = server.Generator.GroundAt(x, z);
                at[i] = new Vec3d(x + 0.5, System.Math.Max(g.Water, g.Height) + 1.5, z + 0.5);
                server.RunCommand(FormattableString.Invariant($"/tp {at[i].X:0.00} {at[i].Y:0.00} {at[i].Z:0.00} {Names[i]}"));
            }
            Assert.Eventually(() => Enumerable.Range(0, 4).All(i => new[] { -64, 0, 64 }.All(dx => new[] { -64, 0, 64 }.All(dz => players[i].World.HasChunk((at[i] + new Vec3d(dx, 0, dz)).ToBlockPos().Chunk)))),
                Poll, "Land um alle vier", 90000);
            server.HoldForTest(() =>
            {
                server.PassDaysForTest(1); // am ersten halben Tag einer Welt kommen noch keine Raubtiere
                body(server, at, Poll);
            });
            foreach (var p in players) p.Dispose();
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    /// <summary>Alles von vorn: Mit den Herden kommen Raubtiere nur in neu betretenem Land, also gehen alle erst fort und dann zurück.</summary>
    private static void Refill(GameServer server, Vec3d[] at)
    {
        for (int i = 0; i < 4; i++) server.WalkForTest(Names[i], at[i] + new Vec3d(200, 0, 0));
        server.SpawnAnimalsForTest(1);
        for (int i = 0; i < 4; i++) server.WalkForTest(Names[i], at[i]);
        foreach (var p in at) server.RemoveCreaturesNearForTest(p, 300);
        server.SpawnAnimalsForTest(900);
    }

    /// <summary>Landtiere (ohne Monster) und Raubtiere in dem Umkreis, in dem sie für einen Spieler zählen.</summary>
    private static (int All, int Hunters) Around(GameServer server, Vec3d p)
    {
        var near = server.CreaturesNearForTest(p, 400).Where(c => Creatures.Get(c.Kind).Category != CreatureCategory.Monster && !WaterCreatures.Is(c.Kind)
            && (c.At - p) is var d && System.Math.Sqrt(d.X * d.X + d.Z * d.Z) <= 96).ToList();
        return (near.Count, near.Count(c => c.Kind is EntityKind.Wolf or EntityKind.Bear));
    }

    /// <summary>Vier Spieler an einem Ort teilen sich ein Rudel und eine Herde: Es werden nicht mehr Tiere als bei einem.</summary>
    [Test]
    public static void PlayersTogetherShareOnePack() => WithFour(0, (server, at, poll) =>
    {
        int most = 0, all = 0, seen = 0;
        for (int round = 0; round < 25; round++)
        {
            Refill(server, at);
            poll();
            var (animals, hunters) = Around(server, at[0]);
            (most, all, seen) = (System.Math.Max(most, hunters), System.Math.Max(all, animals), seen + (hunters > 0 ? 1 : 0));
        }
        Console.WriteLine($"  Bestand vier an einem Ort: höchstens {all} Tiere, davon höchstens {most} Raubtiere (in {seen} von 25 Runden)");
        Assert.True(seen > 0 && most <= Hunger.MostHunters, $"höchstens {Hunger.MostHunters} Raubtiere, Junge mitgezählt ({most})");
        Assert.True(all <= GameServer.AnimalsPerPlayer + 6 + Hunger.MostHunters, $"zusammen {all}"); // die letzte Herde darf wie bisher über die Grenze ragen
    });

    /// <summary>
    /// Vier Spieler weit auseinander: wie viele Tiere um jeden leben und was sie kosten, nach den alten Regeln (Raubtiere in derselben Obergrenze, kein
    /// Hunger, keine Jagd) und nach den neuen. Höchstens 0,3 ms je Takt mehr.
    /// </summary>
    [Test]
    public static void FourPlayersApartCostLittle() => WithFour(400, (server, at, poll) =>
    {
        var counts = new List<int>[] { [], [] };
        var hunters = new List<int>[] { [], [] };
        var land = new List<double>[] { [], [] };
        var tick = new List<double>[] { [], [] };
        for (int round = 0; round < 10; round++)
        {
            int now = round % 2;
            server.InstinctsForTest = now == 1;
            Refill(server, at);
            for (int i = 0; i < 1400; i++)
            {
                double ms = server.StepForTest();
                if (i % 100 == 0) poll();
                if (i < 200 || round < 2) continue; // erst einschwingen und warmlaufen
                tick[now].Add(ms);
                land[now].Add(server.LandAnimalMsForTest);
                if (i % 200 == 0)
                    foreach (var p in at) { var (all, wild) = Around(server, p); counts[now].Add(all); hunters[now].Add(wild); }
            }
        }
        for (int k = 0; k < 2; k++)
        {
            var sorted = land[k].Order().ToList();
            Console.WriteLine($"  Bestand vier getrennt, {(k == 0 ? "alte" : "neue")} Regeln: {counts[k].Average():0.0} Tiere je Spieler, höchstens {counts[k].Max()}, davon Raubtiere {hunters[k].Average():0.0}, höchstens {hunters[k].Max()}; "
                + $"Landtiere {sorted.Average():0.000} ms je Takt, 99 % unter {sorted[sorted.Count * 99 / 100]:0.000}, schlechtester {sorted[^1]:0.000}; ganzer Takt {tick[k].Average():0.000} ms, schlechtester {tick[k].Max():0.00}");
        }
        double more = land[1].Average() - land[0].Average();
        Assert.True(more < 0.3, $"{more:0.000} ms je Takt mehr");
        Assert.True(hunters[1].Max() <= Hunger.MostHunters && counts[1].Max() <= GameServer.AnimalsPerPlayer + 6 + Hunger.MostHunters, $"höchstens {counts[1].Max()} Tiere, {hunters[1].Max()} Raubtiere");
    });

    /// <summary>Vierzig Tiere, darunter zehn hungrige Räuber mit Junge führender Bärin: höchstens 0,3 ms je Takt mehr als ohne Verhalten; gemessen wird nur, was die Landtiere brauchen.</summary>
    [Test]
    public static void ThinkingIsCheap() => BeastTests.Run(f =>
    {
        double Measure(bool instincts)
        {
            f.Server.InstinctsForTest = instincts;
            f.Clear();
            f.Walk(f.At(-30, -30));
            var rng = new Random(5);
            void Add(EntityKind kind, byte variant, double fed, int herd) => f.Put(kind, variant, rng.NextDouble() * 60 - 25, rng.NextDouble() * 60 - 25, fed: fed, herd: herd);
            for (int i = 0; i < 6; i++) Add(EntityKind.Wolf, Livestock.Male, 0.15, 1 + i / 3);
            for (int i = 0; i < 2; i++) Add(EntityKind.Bear, Livestock.Male, 0.15, 0);
            Add(EntityKind.Bear, Livestock.Female, 0.15, 9);
            Add(EntityKind.Bear, Livestock.Baby, 0.15, 9);
            for (int i = 0; i < 10; i++) Add(EntityKind.Sheep, i % 3 == 0 ? Livestock.Baby : Livestock.Female, 1, 20 + i / 5);
            for (int i = 0; i < 10; i++) Add(EntityKind.Deer, Livestock.Female, 1, 30 + i / 5);
            for (int i = 0; i < 10; i++) Add(EntityKind.Hare, 0, 1, 0);
            var ms = new List<double>();
            f.Run(40, _ => { ms.Add(f.Server.LandAnimalMsForTest); return false; });
            ms.Sort();
            return ms.Take(ms.Count * 9 / 10).Average(); // ohne die Ausreißer des Rechners
        }
        Measure(true); // warmlaufen
        Measure(false);
        double with = 0, without = 0;
        for (int round = 0; round < 4; round++) (with, without) = (with + Measure(true) / 4, without + Measure(false) / 4);
        Console.WriteLine($"  40 Tiere: {with:0.000} ms je Takt mit Verhalten, {without:0.000} ohne");
        Assert.True(with - without < 0.3, $"{with:0.000} statt {without:0.000} ms je Takt");
    });
}
