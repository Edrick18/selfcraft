using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Messprogramm, zweiter Teil: was das Leben im Wasser kostet (Rechenzeit und Netz bei einem und bei vier Spielern) und wie lange man auf einen Biss wartet.</summary>
public static partial class WaterSurvey
{
    /// <summary>Eine Zeile Ergebnis; mit SELFCRAFT_GEWAESSER_DATEI auch dorthin, denn mt.sh zeigt nur rote Tests.</summary>
    private static void Say(string line)
    {
        Console.WriteLine(line);
        if (Environment.GetEnvironmentVariable("SELFCRAFT_GEWAESSER_DATEI") is { Length: > 0 } file) File.AppendAllText(file, line + Environment.NewLine);
    }

    private static GameServer Open(string dir, long seed) => new(new ServerOptions
    {
        WorldDirectory = dir, WorldName = "Gewässer", Port = 0, BindAddress = IPAddress.Loopback, Seed = seed, ViewDistance = 3, Admins = ["Anna"], SpawnCreatures = true,
        Settings = new WorldSettings { CreatureHostility = CreatureHostility.Off },
    });

    private static readonly string[] Names = ["Anna", "Bert", "Cleo", "Dora"];

    /// <summary>Vier Spieler verteilen sich so weit, dass jeder seine eigenen Fische hat.</summary>
    [Test]
    public static void CostAndTraffic()
    {
        if (Seeds == 0) return;
        foreach (var kind in new[] { Place.See, Place.Meer, Place.MeerWarm })
        foreach (int players in kind == Place.See ? (int[])[1] : [1, 4])
        {
            string dir = MechanicsTests.TempDir();
            using var server = Open(dir, SeedOf(0));
            server.Start();
            if (Find(server.Generator, server.Climate, kind) is not { } at) continue;
            GameClient[] clients = [.. Names.Take(players).Select(n => GameClient.Connect("127.0.0.1", server.Port, n, TimeSpan.FromSeconds(10)))];
            void Poll()
            {
                foreach (var c in clients) c.Poll(_ => { });
            }
            for (int i = 0; i < players; i++)
            {
                int x = at.X + (i & 1) * 140, z = at.Z + (i >> 1) * 140;
                var g = server.Generator.GroundAt(x, z);
                server.RunCommand(FormattableString.Invariant($"/tp {x + 0.5:0.00} {System.Math.Max(g.Water, g.Height) + 1.5:0.00} {z + 0.5:0.00} {Names[i]}"));
            }
            Assert.Eventually(() => clients.Select((c, i) => (C: c, X: at.X + (i & 1) * 140 >> 5, Z: at.Z + (i >> 1) * 140 >> 5)).All(p =>
                Enumerable.Range(-2, 5).All(i => Enumerable.Range(-2, 5).All(j => Enumerable.Range(0, 8).All(k => p.C.World.HasChunk(new ChunkPos(p.X + i, k, p.Z + j)))))), Poll, $"Chunks {kind}", 120000);
            for (int i = 0; i < 4; i++) { server.TickFishesForTest(600); Poll(); }
            server.WaterCreaturesForTest(90);
            // Eine halbe Minute echter Betrieb, danach zählt eine weitere
            void Run(double seconds)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (clock.Elapsed.TotalSeconds < seconds) { Poll(); Thread.Sleep(5); }
            }
            Run(5);
            server.FishCostForTest();
            server.WaterCreatureCostForTest();
            var sent = Names.Take(players).Select(n => server.SentForTest(n).Bytes).ToArray();
            const double Seconds = 20;
            Run(Seconds);
            double fish = server.FishCostForTest(), water = server.WaterCreatureCostForTest();
            double bytes = Names.Take(players).Select((n, i) => (double)(server.SentForTest(n).Bytes - sent[i])).Average() / Seconds;
            int fishes = server.FishesForTest().Length, creatures = server.WaterCreaturesForTest().Length;
            Say(FormattableString.Invariant($"      {kind}, {players} Spieler: {fishes} Fische {fish:0.000} ms je Takt, {creatures} Wassertiere {water:0.000} ms je Takt, {bytes / 1000:0.0} kB/s je Spieler"));
            foreach (var c in clients) c.Dispose();
            server.Dispose();
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    /// <summary>Wie lange es dauert, bis an Schwimmer, Senkblei und Blinker der erste Fisch anbeißen will, in jedem Gewässer mit frischem Leben.</summary>
    [Test]
    public static void TimeToBite()
    {
        if (Seeds == 0) return;
        const int Most = 2400, Rounds = 14;
        var all = new Dictionary<(Place, AnglingRig), (int Bites, long Ticks)>();
        for (int i = 0; i < System.Math.Min(4, Seeds); i++)
        {
            string dir = MechanicsTests.TempDir();
            using var server = Open(dir, SeedOf(i));
            server.Start();
            using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            foreach (var kind in Enum.GetValues<Place>())
            {
                if (Find(server.Generator, server.Climate, kind) is not { } at) continue;
                var g = server.Generator.GroundAt(at.X, at.Z);
                server.RunCommand(FormattableString.Invariant($"/tp {at.X + 0.5:0.00} {g.Water + 1.5:0.00} {at.Z + 0.5:0.00} Anna"));
                Assert.Eventually(() => Enumerable.Range(-2, 5).All(a => Enumerable.Range(-2, 5).All(b => Enumerable.Range(0, 8).All(k => anna.World.HasChunk(new ChunkPos((at.X >> 5) + a, k, (at.Z >> 5) + b))))),
                    () => anna.Poll(_ => { }), $"Chunks um {kind}", 60000);
                double top = g.Water + 0.88;
                foreach (var rig in Enum.GetValues<AnglingRig>())
                {
                    var bait = new Vec3d(at.X + 0.5, rig switch { AnglingRig.Float => top - System.Math.Min(0.7, (g.Water - g.Height) * 0.55), AnglingRig.Ground => g.Height + 1.2, _ => top - 1.2 }, at.Z + 0.5);
                    for (int round = 0; round < Rounds; round++)
                    {
                        server.RunCommand($"/zeit {(round % 7 < 5 ? 10 + round % 7 : round % 7 == 5 ? 18 : 23)}");
                        server.RemoveFishesForTest();
                        server.TickFishesForTest(1200);
                        int? took = server.FirstTakerForTest(rig, bait, rig == AnglingRig.Spinner ? BaitKind.Spinner : BaitKind.Worm, Most);
                        var (n, t) = all.GetValueOrDefault((kind, rig));
                        all[(kind, rig)] = (n + (took is null ? 0 : 1), t + (took ?? Most));
                        anna.Poll(_ => { });
                    }
                }
            }
            anna.Dispose();
            server.Dispose();
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
        Say("      Sekunden bis zum ersten Biss | " + string.Join(" | ", Enum.GetValues<AnglingRig>()));
        foreach (var place in Enum.GetValues<Place>())
            Say($"      {place,-9} | " + string.Join(" | ", Enum.GetValues<AnglingRig>().Select(r => all.GetValueOrDefault((place, r)) is { Ticks: > 0 } a ? FormattableString.Invariant($"{a.Ticks / 20.0 / System.Math.Max(1, a.Bites),6:0.0} ({a.Bites})") : "-")));
    }
}
