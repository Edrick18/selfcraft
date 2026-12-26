using Selfcraft.Core.Client;
using Selfcraft.Core.Math;

namespace Selfcraft.Tests;

/// <summary>Das Gleiten zwischen zwei Meldungen des Servers (<see cref="Gliding"/>).</summary>
public static class GlidingTests
{
    /// <summary>Ein Wesen läuft mit gleichem Tempo nach Osten, gemeldet alle <paramref name="every"/> Sekunden mit etwas Streuung, gezeichnet 144-mal je Sekunde.</summary>
    private static (List<double> Speeds, double Behind, Vec3d At, Vec3d To) Walk(double expected, double every, double jitter, int seed)
    {
        var glide = new Gliding(expected);
        var random = new Random(seed);
        const double frame = 1.0 / 144, pace = 4;
        Vec3d at = default, told = default;
        double time = 0, due = every, behind = 0;
        var speeds = new List<double>();
        int frames = 0;
        while (time < 10)
        {
            time += frame;
            if (time >= due && time < 8)
            {
                told = new Vec3d(pace * time, 0, 0);
                due += every + (random.NextDouble() * 2 - 1) * jitter;
            }
            var before = at;
            at += (told - at) * glide.Step(told, 0, frame);
            if (time is > 2 and < 7.5)
            {
                speeds.Add((at.X - before.X) / frame);
                behind += pace * time - at.X;
                frames++;
            }
        }
        return (speeds, behind / frames, at, told);
    }

    [Test]
    public static void TheFigureMovesAtAnEvenPace()
    {
        foreach (var (expected, every) in new[] { (0.1, 0.1), (0.05, 0.05), (0.1, 0.2), (0.1, 0.4), (0.1, 0.05) })
        for (int seed = 0; seed < 5; seed++)
        {
            var (speeds, behind, at, to) = Walk(expected, every, 0.008, seed);
            speeds.Sort();
            double slow = speeds[speeds.Count / 10], fast = speeds[speeds.Count * 9 / 10];
            Assert.True(slow > 2.8 && fast < 5.2 && fast / slow < 1.4, $"alle {every} s: zwischen {slow:0.00} und {fast:0.00} Blöcken/s statt 4");
            Assert.True(behind < 4 * every * 1.3, $"alle {every} s: {behind:0.00} Blöcke hinterher");
            Assert.Equal(to, at, "und steht am Ende genau dort, wo der Server es sah");
        }
    }

    [Test]
    public static void ItStandsUntilToldAndArrivesAfterAPause()
    {
        var glide = new Gliding(0.1);
        Assert.Equal(1.0, glide.Step(default, 0, 1), "nichts gemeldet: nichts zu tun");
        var to = new Vec3d(1, 0, 0);
        Vec3d at = default;
        int frames = 0;
        while (at != to && frames < 1000)
        {
            at += (to - at) * glide.Step(to, 0, 0.01);
            frames++;
        }
        Assert.True(frames is >= 11 and <= 13, $"nach einer Pause in gewohnter Zeit dort: {frames} Bilder zu 10 ms");
    }
}
