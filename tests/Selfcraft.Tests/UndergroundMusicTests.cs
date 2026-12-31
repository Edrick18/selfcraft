using System.Globalization;
using System.Text.RegularExpressions;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Musik unter der Erde: woran das Spiel erkennt, dass man unten ist, welches Stück dort kommt, der weiche Übergang und die Noten der drei Stücke.</summary>
public static class UndergroundMusicTests
{
    private const double Frame = 0.1;

    private static Outdoors Noon(double rain = 0) => Outdoors.At(new GameCalendar(48, 9) { TotalDays = 49 + 13 / 24.0 }, 18, rain, 0);

    // ---------------- Wo man steht ----------------

    /// <summary>Ein Berg bis zur Höhe <paramref name="top"/>, darin ein Raum um (16, floor, 16), dessen Wände aus <paramref name="wall"/> sind.</summary>
    private static ChunkMap Rock(int floor, int top, ushort wall)
    {
        var world = new ChunkMap();
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
        {
            var chunk = new Chunk(new ChunkPos(0, cy, 0));
            for (int y = 0; y < 32; y++)
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 32; x++)
            {
                int wy = cy * 32 + y, off = System.Math.Max(System.Math.Abs(x - 16), System.Math.Abs(z - 16));
                bool inside = off <= 4 && wy >= floor && wy < floor + 4, shell = off <= 5 && wy >= floor - 1 && wy <= floor + 4;
                if (inside || wy > top) continue;
                chunk.Set(x, y, z, shell ? wall : wy > top - 3 ? BlockIds.Dirt : BlockIds.Granite);
            }
            world.PutChunk(chunk);
        }
        return world;
    }

    [Test]
    public static void OnlyRockOverheadCountsAsUnderground()
    {
        int sea = WorldConstants.SeaLevel;
        var head = new BlockPos(16, sea - 19, 16);
        Assert.Equal(Below.Cave, Underground.Of(Rock(sea - 20, sea + 5, BlockIds.Granite), head, 0), "Höhle im Granit");
        Assert.Equal(Below.Halls, Underground.Of(Rock(sea - 20, sea + 5, Masonry.Ashlar(0)), head, 0), "Quader ringsum");
        Assert.Equal(Below.Halls, Underground.Of(Rock(sea - 20, sea + 5, BlockIds.DryStoneWall), head, 0), "Trockenmauer ringsum");
        Assert.Equal(Below.Deep, Underground.Of(Rock(20, sea + 5, BlockIds.Granite), new BlockPos(16, 21, 16), 0), "tief im Berg");
        Assert.Equal(Below.None, Underground.Of(Rock(sea - 20, sea + 5, BlockIds.Granite), head, 0.6), "im Höhleneingang hört man noch draußen");
        Assert.Equal(Below.None, Underground.Of(Rock(sea, sea + 5, Masonry.Ashlar(0)), new BlockPos(16, sea + 1, 16), 0), "ein Steinhaus mit dickem Dach ist kein Berg");
        Assert.Equal(Below.None, Underground.Of(Rock(sea, sea + 200 - sea, BlockIds.Planks), new BlockPos(16, 230, 16), 0), "im Freien");
        // Ein Schacht genau über dem Kopf ändert nichts
        var world = Rock(sea - 20, sea + 5, BlockIds.Granite);
        for (int y = sea - 16; y <= sea + 5; y++) world.GetChunk(new BlockPos(16, y, 16).Chunk)!.Set(16, y & 31, 16, BlockIds.Air);
        Assert.Equal(Below.Cave, Underground.Of(world, head, 0.05), "unter dem eigenen Schacht");
    }

    // ---------------- Auswahl ----------------

    [Test]
    public static void BelowNeitherRainNorHourCounts()
    {
        foreach (double rain in new[] { 0, 0.8 })
        {
            Assert.Equal(Tune.Cave, Music.Choose(Noon(rain), 0, 0, null, Below.Cave)!.Value, "Höhle");
            Assert.Equal(Tune.Halls, Music.Choose(Noon(rain), 0, 0, null, Below.Halls)!.Value, "Anlage");
            Assert.Equal(Tune.Deep, Music.Choose(Noon(rain), 0, 0, null, Below.Deep)!.Value, "Tiefe");
        }
        foreach (var below in new[] { Below.Cave, Below.Halls, Below.Deep })
        foreach (var last in Enum.GetValues<Tune>())
            Assert.True(Music.Choose(Noon(), 0, 0, last, below) is { } tune && Music.IsBelow(tune) && tune != last, $"{below} nach {last}");
    }

    // ---------------- Übergang ----------------

    private static Conductor Playing(int seed, Below below)
    {
        var c = new Conductor(new Random(seed));
        for (double t = 0; t < Conductor.SettleSeconds + 1; t += Frame) c.Step(Frame, true, false, Noon(), 0, 1, below);
        c.HurryForTest();
        c.Step(Frame, true, false, Noon(), 0, 1, below);
        Assert.True(c.Playing is not null && c.Part == 1, "es spielt");
        return c;
    }

    [Test]
    public static void GoingBelowBlendsSoftlyAndBack()
    {
        var c = Playing(1, Below.None);
        var above = c.Playing!.Value;
        double waited = 0;
        for (; c.Leaving is null && waited < 60; waited += Frame) c.Step(Frame, true, false, Noon(), 0, 0, Below.Halls);
        Assert.True(waited is >= 9.8 and <= 10.3, $"erst wenn man unten bleibt: {waited:0.0} s");
        Assert.Equal(Tune.Halls, c.Playing!.Value, "das neue Stück");
        Assert.Equal(above, c.Leaving!.Value, "das alte klingt noch");
        double took = 0, part = c.Part, old = c.LeavingPart;
        for (; c.Leaving is not null; took += Frame)
        {
            c.Step(Frame, true, false, Noon(), 0, 0, Below.Halls);
            Assert.True(c.Part >= part && c.Part - part < 0.05 && c.LeavingPart <= old && old - c.LeavingPart < 0.05, "ohne Sprung");
            Assert.True(c.Part + c.LeavingPart > 0.95, "dazwischen kein Loch");
            (part, old) = (c.Part, c.LeavingPart);
        }
        Assert.True(took is >= 7 and <= 9 && c.Part > 0.95, $"übergeblendet in {took:0.0} s");

        // gleich wieder hinauf: weich aus und eine ganze Pause, sonst hörte die Musik beim Pendeln nie auf
        for (double t = 0; t < 30 && c.Playing is not null; t += Frame) c.Step(Frame, true, false, Noon(), 0, 1);
        Assert.True(c.Playing is null && c.Leaving is null && c.Pause >= Conductor.ShortestPause - 0.2, $"danach Stille, {c.Pause:0} s");

        // nach der Stille von unten nach oben ebenso
        var up = Playing(2, Below.Cave);
        Assert.Equal(Tune.Cave, up.Playing!.Value, "unten");
        for (double t = 0; t < 11; t += Frame) up.Step(Frame, true, false, Noon(), 0, 1);
        Assert.True(up.Leaving == Tune.Cave && !Music.IsBelow(up.Playing!.Value), $"oben {up.Playing}, dabei geht {up.Leaving}");
    }

    [Test]
    public static void AShortLookIntoACaveChangesNothing()
    {
        var c = Playing(3, Below.None);
        var was = c.Playing;
        for (int i = 0; i < 20; i++)
        {
            for (double t = 0; t < 6; t += Frame) c.Step(Frame, true, false, Noon(), 0, 0, Below.Cave);
            for (double t = 0; t < 2; t += Frame) c.Step(Frame, true, false, Noon(), 0, 1);
        }
        Assert.True(c.Playing == was && c.Leaving is null && c.Part == 1, "es spielt einfach weiter");
    }

    [Test]
    public static void BelowThePieceComesSoonButNotAtOnce()
    {
        for (int seed = 0; seed < 30; seed++)
        {
            var c = new Conductor(new Random(seed));
            double at = 0;
            for (; c.Playing is null; at += Frame) c.Step(Frame, true, false, Noon(), 0, 0, at < 100 ? Below.None : Below.Cave);
            Assert.True(at is >= Conductor.FirstAfter - 0.2 and < 185, $"Welt {seed}: nach {at:0} s, nie vor drei Minuten");
            c.Ended();
            // lange still oben, dann hinunter: bald, aber nicht sofort
            var d = new Conductor(new Random(seed));
            d.HurryForTest();
            d.Step(Frame, true, false, Noon(), 0, 1);
            d.Ended();
            for (double t = 0; t < 200; t += Frame) d.Step(Frame, true, false, Noon(), 0, 1);
            double soon = 0;
            for (; d.Playing is null; soon += Frame) d.Step(Frame, true, false, Noon(), 0, 0, Below.Cave);
            Assert.True(soon is >= Conductor.SettleSeconds + Conductor.SoonAfter - 0.5 and <= Conductor.SettleSeconds + Conductor.SoonUntil + 0.5 && d.Playing == Tune.Cave, $"Welt {seed}: nach {soon:0} s {d.Playing}");
        }
    }

    [Test]
    public static void DangerAndTheVolumeKnobStopBothVoices()
    {
        Conductor Blending()
        {
            var c = Playing(4, Below.None);
            while (c.Leaving is null) c.Step(Frame, true, false, Noon(), 0, 0, Below.Cave);
            for (int i = 0; i < 30; i++) c.Step(Frame, true, false, Noon(), 0, 0, Below.Cave);
            return c;
        }
        var off = Blending();
        off.Step(Frame, false, false, Noon(), 0, 0, Below.Cave);
        Assert.True(off.Playing is null && off.Leaving is null, "auf null sind beide still");
        var hurt = Blending();
        hurt.Threaten();
        for (double t = 0; t < 5.5; t += Frame) hurt.Step(Frame, true, false, Noon(), 0, 0, Below.Cave);
        Assert.True(hurt.Playing is null && hurt.Leaving is null, "Gefahr blendet beide aus");
    }

    // ---------------- Noten ----------------

    /// <summary>Die drei Stücke im Notentext: jeder Ton aus der Leiter, jeder Takt voll, tief und mit viel Ruhe.</summary>
    [Test]
    public static void TheScoresStayInTheirScale()
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Selfcraft.sln"))) root = Path.GetDirectoryName(root) ?? throw new Exception("Selfcraft.sln nicht gefunden");
        string all = File.ReadAllText(Path.Combine(root, "music", "quellen", "rechner", "stuecke.py")).Replace("\r\n", "\n");
        foreach (var (number, title) in new[] { (7, "Tropfstein"), (8, "Alte Stufen"), (9, "Unter dem Berg") })
        {
            var piece = Regex.Match(all, $@"\n{number}:dict\(titel=""{title}"".*?leiter=""([^""]+)"",takt=(\d+),takte=(\d+)(.*?)\]\)\)[,\n]", RegexOptions.Singleline);
            Assert.True(piece.Success, $"{title} fehlt");
            var scale = piece.Groups[1].Value.Split(' ').ToHashSet();
            int beats = int.Parse(piece.Groups[2].Value), bars = int.Parse(piece.Groups[3].Value), notes = 0;
            foreach (Match part in Regex.Matches(piece.Groups[4].Value, @"\((\d+),""([^""]+)""\)"))
            {
                int bar = int.Parse(part.Groups[1].Value);
                foreach (string text in part.Groups[2].Value.Split('|'))
                {
                    double sum = 0;
                    foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w[0] != '{'))
                    {
                        var (tones, length) = (word.Split(':')[0], word.Split(':')[1].TrimEnd('~', '!', '\'', '^', '*', '%'));
                        sum += double.Parse(length, CultureInfo.InvariantCulture);
                        if (tones == "r") continue;
                        foreach (string tone in tones.Trim('[', ']').Split(','))
                        {
                            notes++;
                            if (!part.Value.Contains("D2:1 {") && !part.Value.Contains("} D2:4")) // die Trommel hat keine Tonhöhe
                                Assert.True(scale.Contains(tone[..^1]), $"{title}, Takt {bar}: {tone} gehört nicht in die Leiter");
                        }
                    }
                    Assert.True(System.Math.Abs(sum - beats) < 1e-6, $"{title}, Takt {bar}: {sum} statt {beats} Schläge");
                    Assert.True(bar <= bars, $"{title}: Takt {bar} von {bars}");
                    bar++;
                }
            }
            Assert.True(notes is > 60 and < 260, $"{title}: {notes} Töne");
        }
    }
}
