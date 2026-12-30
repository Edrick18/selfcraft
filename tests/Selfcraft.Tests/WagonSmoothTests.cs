using System.Diagnostics;
using Selfcraft.Core.Client;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Gleitet ein Zug im Bild, auch wenn der Server einmal nachhinkt oder das Spiel ein langes Bild hat? Gemessen wird das Tempo, das man sieht, Bild für Bild:
/// Der Zug fährt an und bremst mit höchstens 4 Blöcken je Sekunde², alles darüber ist ein Ruck.
/// </summary>
public static class WagonSmoothTests
{
    /// <summary>So rasch ändert sich das Tempo im Bild höchstens (Blöcke je Sekunde²); sanft genug, dass man es nicht als Sprung sieht.</summary>
    private const double Gentle = 12;

    /// <param name="frame">Vor jedem Bild, mit der Zeit seit dem Losfahren: hier stockt der Server oder das Spiel.</param>
    private static (double Jolt, double Slowest, double Off) Drive(string what, Action<WagonServerTests.Game, double> frame)
    {
        using var g = new WagonServerTests.Game();
        g.Line(-4, 24);
        int loco = g.Put(WagonKind.Loco, -2), cart = 0;
        g.Server.SetLeverForTest(loco, 1);
        var w = g.A.Wagons[loco];
        var clock = Stopwatch.StartNew();
        double last = 0, started = -1, before = 0, jolt = 0, slowest = 9, off = 0;
        bool fast = false;
        while (clock.Elapsed.TotalSeconds < 14)
        {
            Thread.Sleep(8);
            if (started >= 0) frame(g, clock.Elapsed.TotalSeconds - started);
            double now = clock.Elapsed.TotalSeconds, dt = now - last;
            last = now;
            g.A.AdvanceTime(dt);
            g.A.Poll(_ => { });
            g.A.GlideWagons(dt);
            if (started < 0 && w.Speed > 0.5) started = now;
            if (started < 0) { before = w.Speed; continue; }
            fast |= w.Speed > 5.5;
            if (System.Math.Abs(w.Speed - before) - Gentle * dt is var bump && bump > jolt) (jolt, cart) = (bump, (int)((now - started) * 1000));
            if (fast && now - started < 4.4) slowest = System.Math.Min(slowest, w.Speed); // bis dahin fährt er in der Ebene mit vollem Tempo
            before = w.Speed;
            if (now - started > 5) break;
        }
        for (int i = 0; i < 40; i++) { Thread.Sleep(10); g.A.Poll(_ => { }); g.A.GlideWagons(0.01); }
        off = (g.Info(loco).Position - w.Position).Length;
        Console.WriteLine($"  {what}: größter Ruck {jolt:0.00} Blöcke/s (nach {cart} ms), langsamstes Tempo bei voller Fahrt {slowest:0.0}, danach {off:0.00} Blöcke neben dem Server");
        Assert.True(fast, "der Zug kommt auf Tempo");
        return (jolt, slowest, off);
    }

    private static void Stay((double Jolt, double Slowest, double Off) seen)
    {
        Assert.True(seen.Jolt < 0.6, $"kein Ruck ({seen.Jolt:0.00} Blöcke/s in einem Bild)");
        Assert.True(seen.Slowest > 3, $"er wird auch nicht kurz viel langsamer ({seen.Slowest:0.0} Blöcke/s bei voller Fahrt)");
        Assert.True(seen.Off < 0.6, $"der Zug steht, wo der Server ihn hat ({seen.Off:0.00} daneben)");
    }

    [Test]
    public static void ATrainGlidesWhenNothingStalls() => Stay(Drive("ruhig", (_, _) => { }));

    [Test]
    public static void ATrainGlidesWhileTheServerStalls()
    {
        double next = 1.7;
        Stay(Drive("Server stockt", (g, at) =>
        {
            if (at < next) return;
            next += 0.7;
            var server = g.Server;
            Task.Run(() => server.HoldForTest(() => Thread.Sleep(320))); // etwa beim Sichern oder wenn viele Chunks auf einmal entstehen
        }));
    }

    [Test]
    public static void ATrainGlidesOverALongFrame()
    {
        double next = 1.7;
        Stay(Drive("Spiel stockt", (_, at) =>
        {
            if (at < next) return;
            next += 0.7;
            Thread.Sleep(200); // ein langes Bild, währenddessen kommen Meldungen an
        }));
    }
}
