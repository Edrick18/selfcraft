using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Neue Raubtiere ziehen zu, auch auf einer vollen Weide: selten genug, weit genug weg und nie in einen Pferch.</summary>
public static class PackTests
{
    /// <summary>Nach dem letzten Raubtier ist einen halben Tag Ruhe, dann dauert es im Mittel noch zwei; mehrere Spieler beieinander ändern daran nichts.</summary>
    [Test]
    public static void PacksTakeTheirTime()
    {
        const double step = 1.0 / 2400;
        foreach (int together in new[] { 1, 4 })
        {
            var rng = new Random(5);
            var after = new double[3000];
            for (int i = 0; i < after.Length; i++)
                for (double gone = step; after[i] == 0; gone += step)
                    for (int p = 0; p < together; p++)
                        if (Packs.Arrives(gone, step, together, rng.NextDouble())) after[i] = gone;
            Assert.True(after.Min() > Packs.QuietDays && after.Average() is > 2.35 and < 2.65, $"{together} Spieler: im Mittel {after.Average():0.00} Tage, frühestens {after.Min():0.00}");
        }
        // Wer die Nacht verschläft, fragt einmal für die ganze Zeit
        Assert.True(!Packs.Arrives(0.5, 0.4, 1, 0) && Packs.Arrives(0.9, 0.4, 1, 0.18) && !Packs.Arrives(0.9, 0.4, 1, 0.19), "eine verschlafene Nacht zählt mit");
    }

    /// <summary>
    /// In einer echten Welt mit voller Weide: Jedes Raubtier verschwindet, sobald es da ist. Gemessen wird, wann das nächste kommt. Das Mittel gilt über
    /// beide Welten: In einer allein sind es nur etwa 120 Gruppen, und der Zufall trüge es alle paar Dutzend Läufe über die Grenze.
    /// </summary>
    [Test]
    public static void PacksComeToAFullMeadow()
    {
        var waits = new System.Collections.Concurrent.ConcurrentBag<double>();
        Parallel.ForEach(new[] { (StartingClimate.Warm, 816L), (StartingClimate.Icy, 99L) }, w => InWorld(w.Item1, w.Item2, (server, _) =>
        {
            int grazers = server.SpawnAnimalsForTest(900).Count(a => Creatures.Get(a.Kind).Category == CreatureCategory.Passive);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var came = server.PacksForTest(300, 4);
            double mean = came.Average(c => c.After);
            Console.WriteLine($"  Bestand {w.Item1}, Welt {w.Item2}: {grazers} Weidetiere, {came.Length} Gruppen in 300 Tagen ({string.Join(", ", came.GroupBy(c => c.Kind).Select(g => $"{g.Key} {g.Count()}"))}), "
                + $"im Mittel nach {mean:0.00} Tagen, frühestens {came.Min(c => c.After):0.00}, spätestens {came.Max(c => c.After):0.0}; höchstens {came.Max(c => c.Count)} Tiere, mindestens {came.Min(c => c.Far):0} Blöcke entfernt; {sw.ElapsedMilliseconds} ms");
            foreach (var c in came) waits.Add(c.After);
            Assert.True(came.All(c => c.After > Packs.QuietDays), $"{w.Item1}: frühestens nach {came.Min(c => c.After):0.00} Tagen");
            Assert.True(came.All(c => c.Count <= Hunger.MostHunters && c.Far >= Packs.LeastDistance(c.Kind, c.Breed, 0)), "nie mehr als vier, und auch das nächste nie zu nah");
        }));
        Assert.True(waits.Count > 150 && waits.Average() is > 2 and < 3, $"{waits.Count} Gruppen, im Mittel nach {waits.Average():0.00} Tagen");
    }

    /// <summary>In einer neuen Welt kommt einen halben Tag lang kein Raubtier, auch nicht mit den ersten Herden; danach füllen sie neu betretenes Land mit.</summary>
    [Test]
    public static void NoHuntersComeInTheFirstHalfDay() => InWorld(StartingClimate.Icy, 99, (server, a) =>
    {
        int Hunters(int rounds)
        {
            int found = 0;
            for (int i = 0; i < rounds; i++)
            {
                server.RemoveCreaturesNearForTest(default, double.MaxValue);
                found += server.SpawnAnimalsForTest(200).Count(e => Creatures.Get(e.Kind).Category == CreatureCategory.Predator);
            }
            return found;
        }
        int early = Hunters(20);
        server.PassDaysForTest(0.45);
        early += Hunters(20);
        server.PassDaysForTest(0.051); // knapp dahinter, sonst ist das erste Rudel manchmal schon da
        int stayed = Hunters(1); // wer noch am Anfang steht, wartet auf das erste Rudel
        server.WalkForTest("Anna", a.StartPosition + new Vec3d(97, 0, 0));
        int later = Hunters(20);
        Assert.True(early == 0 && stayed == 0 && later > 0, $"im ersten halben Tag {early}, danach am Anfang {stayed}, in neuem Land {later}");
    });

    /// <summary>Nicht neben dem Spieler, nicht im Lampenschein, nicht in einem Pferch, auch nicht bei offenem Tor; auf freiem Feld schon.</summary>
    [Test]
    public static void HuntersAppearNeitherInPensNorByLamplightNorTooClose() => BeastTests.Run(f =>
    {
        bool May(EntityKind kind, int x, int z, byte breed = 0) => f.Server.HunterMayAppearForTest(kind, f.Feet.Offset(x, 0, z), breed);
        void Set(int x, int z, ushort id) => f.Server.FillForTest(f.Feet.Offset(x, 0, z), f.Feet.Offset(x, 0, z), id);
        foreach (var (air, kind, breed, least) in new[] { (0, EntityKind.Wolf, (byte)0, 24), (-12, EntityKind.Wolf, (byte)0, 33), (0, EntityKind.Bear, Breeds.Black, 30), (0, EntityKind.Bear, Breeds.Brown, 32), (0, EntityKind.Bear, Breeds.Polar, 38) })
        {
            f.Server.AirTemperatureForTest = air;
            Assert.True(!May(kind, least - 1, 0, breed) && May(kind, least + 1, 0, breed), $"{kind} {breed} ab {least} Blöcken bei {air} °C");
            Assert.True(Packs.LeastDistance(kind, breed, air) == least && Temper.FarthestNotice(kind, breed, air) + 8 <= least, "immer weiter weg, als er einen bemerkt");
        }
        f.Server.AirTemperatureForTest = null;

        f.Walk(f.At(-38, -38));
        foreach (ushort fence in new[] { BlockIds.WattleFence, BlockIds.StoneFence })
        {
            for (int d = -9; d <= 9; d++)
                foreach (var (x, z) in new[] { (d, -9), (d, 9), (-9, d), (9, d) }) Set(x, z, fence);
            Assert.True(!May(EntityKind.Wolf, 0, 0) && !May(EntityKind.Wolf, 7, -6) && May(EntityKind.Wolf, 12, 0), "im Pferch nicht, davor schon");
        }
        Set(9, 0, BlockIds.FenceGate);
        Assert.True(!May(EntityKind.Wolf, 0, 0), "ein Tor macht ihn nicht auf");
        Set(9, 0, BlockIds.Air);
        Assert.True(May(EntityKind.Wolf, 0, 0), "mit einer Lücke ist es kein Pferch");

        Set(12, 0, BlockIds.Torch);
        f.Run(1);
        Assert.True(!May(EntityKind.Wolf, 14, 0) && May(EntityKind.Wolf, 30, 0), "im Schein einer Fackel nicht");
    });

    internal static void InWorld(StartingClimate climate, long seed, Action<GameServer, GameClient> body)
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = seed, ViewDistance = 5, Admins = ["Anna"], SpawnCreatures = true,
                Settings = new WorldSettings { StartingClimate = climate, CreatureHostility = CreatureHostility.Off, HungerSpeed = 0 },
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => new[] { -64, 0, 64 }.All(dx => new[] { -64, 0, 64 }.All(dz => a.World.HasChunk(feet.Offset(dx, 0, dz).Chunk))), () => a.Poll(_ => { }), "Land ringsum", 60000);
            server.HoldForTest(() => body(server, a));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }
}
