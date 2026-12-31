using System.Diagnostics;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Messung der Welterzeugung, nur auf Wunsch (Umgebungsvariable <c>SELFCRAFT_LANDZEIT</c>): Zeit je Chunk über mehrere Gegenden und Startzahlen.</summary>
public static class LandSpeedTests
{
    [Test]
    public static void ChunkTimes()
    {
        if (Environment.GetEnvironmentVariable("SELFCRAFT_LANDZEIT") is not { Length: > 0 }) return;
        const int C = WorldConstants.WorldCenter / 32, side = 8, high = 7;
        long[] seeds = [1200474843721639755, 4711, 42];
        (int X, int Z)[] places = [(0, 0), (90, 40), (-120, 70), (60, -150), (-40, -90), (200, 160), (-230, -30), (20, 260)];
        Warm();
        double total = 0;
        int chunks = 0;
        foreach (long seed in seeds)
        {
            var gen = new TerrainGenerator(seed);
            double here = 0;
            foreach (var (px, pz) in places)
            {
                var cpu = Process.GetCurrentProcess();
                var from = cpu.TotalProcessorTime;
                for (int z = 0; z < side; z++)
                for (int x = 0; x < side; x++)
                for (int y = 0; y < high; y++)
                {
                    gen.Generate(new ChunkPos(C + px + x, y, C + pz + z));
                    chunks++;
                }
                cpu.Refresh();
                here += (cpu.TotalProcessorTime - from).TotalMilliseconds;
            }
            total += here;
            Console.WriteLine($"    {seed}: {here / (places.Length * side * side * high):F3} ms je Chunk");
        }
        Console.WriteLine($"    {chunks} Chunks, im Mittel {total / chunks:F3} ms Rechenzeit je Chunk");

        static void Warm()
        {
            var gen = new TerrainGenerator(7);
            for (int x = 0; x < 12; x++)
            for (int y = 0; y < high; y++)
                gen.Generate(new ChunkPos(C + x * 9, y, C + x * 5));
        }
    }
}
