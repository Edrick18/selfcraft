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
            Say($"    {seed}: {here / (places.Length * side * side * high):F3} ms je Chunk");
        }
        Say($"    {chunks} Chunks, im Mittel {total / chunks:F3} ms Rechenzeit je Chunk");

        static void Warm()
        {
            var gen = new TerrainGenerator(7);
            for (int x = 0; x < 12; x++)
            for (int y = 0; y < high; y++)
                gen.Generate(new ChunkPos(C + x * 9, y, C + x * 5));
        }
    }

    /// <summary>
    /// Fernland auf Wunsch: Rechenzeit und Netz je Kachel, einmal quer durchs Land und einmal dort, wo Überhänge, Brücken und Aquädukte stehen, und die Startplätze der
    /// Prüfwelten.
    /// </summary>
    [Test]
    public static void FarTileTimes()
    {
        if (Environment.GetEnvironmentVariable("SELFCRAFT_LANDZEIT") is not { Length: > 0 }) return;
        const int C = WorldConstants.WorldCenter;
        foreach (long seed in new long[] { 4711, 2025, 99, 20261438 })
        {
            var climate = new Climate(seed, new Core.Server.WorldSettings(), C);
            Say($"    Startplatz {seed}: {new TerrainGenerator(seed).FindSpawn(C, C)}, mit Klima {new TerrainGenerator(seed) { MeanTemperature = climate.MeanTemperature }.FindSpawn(C, C)}");
        }
        for (int level = 0; level <= 3; level++)
        foreach (bool built in new[] { false, true })
        {
            const long seed = 4711;
            var climate = new Climate(seed, new Core.Server.WorldSettings(), C);
            var gen = new TerrainGenerator(seed) { MeanTemperature = climate.MeanTemperature, Distant = true };
            int span = FarLand.SpanOf(level);
            var keys = built
                ? gen.OverhangsIn(C - 2500, C - 2500, C + 2500, C + 2500).Select(b => (b.X, b.Z)).Concat(gen.Structures.Sites!.SitesIn(C - 2500, C - 2500, C + 2500, C + 2500).Where(s => s.Kind is SiteKind.Bridge or SiteKind.Aqueduct).Select(s => (s.X, s.Z)))
                    .Select(p => new FarKey((byte)level, p.Item1 / span, p.Item2 / span)).Distinct().Take(40).ToArray()
                : [.. Enumerable.Range(0, 36).Select(i => new FarKey((byte)level, C / span + (i % 6 - 3) * 3, C / span + (i / 6 - 3) * 3))];
            foreach (var k in keys.Take(6)) gen.FarTileAt(k); // warmlaufen
            var fresh = new TerrainGenerator(seed) { MeanTemperature = climate.MeanTemperature, Distant = true };
            var thread = Stopwatch.StartNew();
            var cpu = Process.GetCurrentProcess().TotalProcessorTime;
            var tiles = keys.Select(k => fresh.FarTileAt(k)).ToList();
            double tile = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds;
            long bytes = 0, corners = 0;
            cpu = Process.GetCurrentProcess().TotalProcessorTime;
            foreach (var t in tiles) corners += Selfcraft.Core.Meshing.FarMesher.Build(t).Opaque.Indices.Count / 3;
            double mesh = (Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds;
            foreach (var t in tiles)
            {
                using var to = new MemoryStream();
                using var w = new BinaryWriter(to);
                t.Write(w);
                bytes += to.Length;
            }
            Say($"    Stufe {level}, {(built ? "mit Bögen und Brücken" : "quer durchs Land")}: {tiles.Count} Kacheln, {tile / tiles.Count:F2} ms je Kachel, Netz {mesh / tiles.Count:F2} ms, {corners / tiles.Count} Dreiecke, {bytes / tiles.Count} Bytes");
        }
    }

    /// <summary>Auf den Schirm und, wenn die Umgebungsvariable eine Datei nennt, auch dorthin: Von bestandenen Tests zeigen die Skripte sonst nichts.</summary>
    internal static void Say(string line)
    {
        Console.WriteLine(line);
        if (Environment.GetEnvironmentVariable("SELFCRAFT_LANDZEIT") is { } to && to.EndsWith(".txt")) File.AppendAllText(to, line + Environment.NewLine);
    }
}
