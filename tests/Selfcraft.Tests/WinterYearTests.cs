using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Ein Spieljahr mit Vieh und Wild: Wie entwickeln sich Gewicht und Bestand? Lange Messungen, nur auf Wunsch (Umgebungsvariable <c>SELFCRAFT_JAHR</c>);
/// die Regeln selbst prüft <c>WinterStockTests</c>.
/// </summary>
public static class WinterYearTests
{
    private static bool Wanted => Environment.GetEnvironmentVariable("SELFCRAFT_JAHR") is { Length: > 0 };

    /// <summary>
    /// Vieh in zwei Pferchen, 56 Blöcke auseinander: einer mit einem Trog, der nie leer wird, der andere ohne Futter, dort dazu ein wildes Schaf. Der Tag hat
    /// vier Minuten statt 48, denn Gewicht und Hunger zählen nach Spielstunden.
    /// </summary>
    [Test]
    public static void WeightOverAYear()
    {
        if (!Wanted) return;
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 3, Admins = ["Anna"], SpawnCreatures = false,
                Settings = new WorldSettings { DayLengthMinutes = 4, HungerSpeed = 0, CreatureHostility = CreatureHostility.Off },
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => new[] { -40, 0, 40 }.All(dx => new[] { -40, 0, 40 }.All(dz => a.World.HasChunk(feet.Offset(dx, 0, dz).Chunk))), () => a.Poll(_ => { }), "Land ringsum", 60000);
            var full = feet.Offset(-28, 0, 0);
            var bare = feet.Offset(28, 0, 0);
            var ids = new List<(string Name, int Id)>();
            server.HoldForTest(() =>
            {
                foreach (var c in new[] { full, bare })
                {
                    server.FillForTest(c.Offset(-6, -1, -6), c.Offset(6, 2, 6), BlockIds.Stone);
                    server.FillForTest(c.Offset(-5, 0, -5), c.Offset(5, 20, 5), BlockIds.Air);
                }
                server.FillForTest(full, full, BlockIds.Trough);
                Vec3d In(BlockPos c, int dx, int dz) => c.Offset(dx, 0, dz).Center;
                ids.Add(("Schaf am Trog", server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, In(full, 2, 2), 1)));
                ids.Add(("Widder am Trog", server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Male, In(full, -2, 2), 1)));
                ids.Add(("Henne am Trog", server.SpawnAnimalForTest(EntityKind.Chicken, Chickens.Hen, In(full, 2, -2), 1)));
                ids.Add(("Schaf ohne Futter", server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, In(bare, 2, 2), 1)));
                ids.Add(("Henne ohne Futter", server.SpawnAnimalForTest(EntityKind.Chicken, Chickens.Hen, In(bare, 2, -2), 1)));
                ids.Add(("wildes Schaf im Pferch", server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Female, In(bare, -2, 2))));
                Assert.True(server.PenOfForTest(ids[^1].Id, look: true) is { Penned: true }, "das wilde Schaf gilt als eingesperrt");
            });
            Console.WriteLine("  Vieh|Luft °C|" + string.Join("|", ids.Select(i => i.Name)));
            for (int third = 0; third <= 36; third++)
            {
                string line = "";
                server.HoldForTest(() =>
                {
                    if (third > 0)
                        for (int day = 0; day < 3; day++)
                        {
                            server.PutInContainerForTest(full, 0, new ItemStack(ItemIds.Wheat, 16));
                            int ticks = (int)(server.SecondsPerDayForTest * GameServer.TicksPerSecond);
                            for (int i = 0; i < ticks; i++)
                            {
                                server.StepForTest();
                                if (i % 400 != 0) continue;
                                a.Poll(_ => { });
                                server.SetHealthForTest("Anna", 100);
                                server.SetBodyTemperatureForTest("Anna", 37);
                            }
                        }
                    line = string.Join("|", ids.Select(i => server.NutritionOf(i.Id) is { } n ? $"{n:0.00} {Remains.NutritionName(n)}" : "fort"));
                });
                if (third % 3 == 0) Console.WriteLine(FormattableString.Invariant($"  Vieh {Core.Time.GameCalendar.MonthNames[(36 + third * 3) / 9 % 12]} Tag {(36 + third * 3) % 9 + 1}|{server.StoreClimateAt(feet)!.Value.Temperature:0}|") + line);
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    /// <summary>Wild in jedem Monat: wie viele Tiere sich in frisch betretenem Land um einen Spieler einfinden und wie fett sie sind, aus drei Welten je zwölf Runden.</summary>
    [Test]
    public static void GameOverAYear()
    {
        if (!Wanted) return;
        long[] seeds = [4711, 4712, 4713];
        var count = new double[seeds.Length, 12];
        var fat = new double[seeds.Length, 12];
        Parallel.For(0, seeds.Length, w =>
        {
            string dir = MechanicsTests.TempDir();
            try
            {
                using var server = new GameServer(new ServerOptions
                {
                    WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = seeds[w], ViewDistance = 5, Admins = ["Anna"], SpawnCreatures = true,
                    Settings = new WorldSettings { CreatureHostility = CreatureHostility.Off, HungerSpeed = 0 },
                });
                server.KeepPredatorsAwayForTest = true;
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => new[] { -64, 0, 64 }.All(dx => new[] { -64, 0, 64 }.All(dz => a.World.HasChunk(feet.Offset(dx, 0, dz).Chunk))), () => a.Poll(_ => { }), "Land ringsum", 60000);
                for (int m = 0; m < 12; m++)
                {
                    int month = (4 + m) % 12;
                    server.HoldForTest(() =>
                    {
                        const int Rounds = 12;
                        for (int round = 0; round < Rounds; round++)
                        {
                            server.RemoveCreaturesNearForTest(a.StartPosition, 400);
                            server.SpawnAnimalsForTest(300);
                            count[w, month] += server.CensusForTest().Grazers / (double)Rounds;
                            fat[w, month] += server.GrazerNutritionForTest() is { Length: > 0 } land ? land.Average() / Rounds : 0;
                        }
                        server.PassDaysForTest(9);
                    });
                    a.Poll(_ => { });
                }
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
            }
        });
        for (int m = 0; m < 12; m++)
        {
            int month = (4 + m) % 12;
            double fed = Enumerable.Range(0, seeds.Length).Average(w => fat[w, month]);
            Console.WriteLine($"  Wild {Core.Time.GameCalendar.MonthNames[month]}: {Enumerable.Range(0, seeds.Length).Average(w => count[w, month]):0.0} Weidetiere, Zustand {fed:0.00} ({Remains.NutritionName((float)fed)}), Fleisch × {Remains.YieldFactor(fed):0.00}");
        }
    }
}
