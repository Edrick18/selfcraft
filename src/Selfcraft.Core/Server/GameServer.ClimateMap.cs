using System.Collections.Concurrent;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Wetter in der Ferne: Der Client nennt, wie weit er sieht, der Server rechnet im Hintergrund eine grobe Klimakarte um ihn und schickt sie
/// (<see cref="ClimateMap"/>). Daraus rechnet das Spiel, wo es weit weg regnet; Klima und Höhe wie bei <see cref="WeatherAt"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Weiter als so viele Blöcke reicht keine Klimakarte, auch wenn der Server mehr Fernland zeigt.</summary>
    public const int ClimateMapReach = 8192;

    /// <summary>
    /// So viele Karten darf ein Spieler kurz nacheinander wünschen, danach gibt es eine je Sekunde: Gefälschte Wünsche kosten so weder Rechenzeit
    /// noch füllen sie die Leitung.
    /// </summary>
    public const int ClimateMapBurst = 4;

    /// <summary>So viele gerechnete Punkte bleiben liegen, danach beginnt der Speicher von vorn.</summary>
    private const int ClimatePointsKept = 200_000;

    private readonly ConcurrentDictionary<(int Step, int X, int Z), (byte Mean, byte Rain, byte Height)> _climatePoints = new();

    /// <summary>Wünsche aller Spieler; ein einziger Thread mit wenig Vorrang rechnet sie nacheinander (auch das Schloss dafür).</summary>
    private readonly Queue<(PlayerSession Session, int X, int Z, int Reach)> _climateWishes = new();
    private bool _climateWorking;

    /// <summary>Für den Probelauf: so lange (Millisekunden) hat die letzte Klimakarte gerechnet, im Hintergrund.</summary>
    public double ClimateMapMillisForTest { get; private set; }

    private void HandleClimateMapWish(PlayerSession s, ClimateMapWishMsg wish)
    {
        if (_options.FarDistance <= 0 || wish.Reach <= 0 || s.ClimateMapBusy) return;
        long now = Environment.TickCount64;
        s.ClimateMapAllowance = System.Math.Min(ClimateMapBurst, s.ClimateMapAllowance + (now - s.ClimateMapWished) / 1000.0);
        s.ClimateMapWished = now;
        if (s.ClimateMapAllowance < 1) return; // das Spiel fragt von selbst noch einmal
        s.ClimateMapAllowance--;
        int reach = System.Math.Clamp(wish.Reach, 256, System.Math.Min(System.Math.Max(256, _options.FarDistance), ClimateMapReach));
        var at = s.Position.ToBlockPos();
        s.ClimateMapBusy = true;
        lock (_climateWishes)
        {
            _climateWishes.Enqueue((s, at.X, at.Z, reach));
            if (_climateWorking) return;
            _climateWorking = true;
        }
        // Nicht im Thread-Vorrat: Dort entstehen die Chunks, und die erste Karte rechnet Sekunden
        new Thread(MakeClimateMaps) { IsBackground = true, Name = "Selfcraft Klimakarte", Priority = ThreadPriority.BelowNormal }.Start();
    }

    private void MakeClimateMaps()
    {
        while (true)
        {
            (PlayerSession Session, int X, int Z, int Reach) job;
            lock (_climateWishes)
                if (!_climateWishes.TryDequeue(out job))
                {
                    _climateWorking = false;
                    return;
                }
            var (s, x, z, reach) = job;
            try
            {
                if (s.Conn.IsClosed) continue;
                if (_climatePoints.Count > ClimatePointsKept) _climatePoints.Clear();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var map = ClimateMap.Around(x, z, reach, ClimatePoint);
                ClimateMapMillisForTest = watch.Elapsed.TotalMilliseconds;
                s.Conn.Send(new ClimateMapMsg(map));
            }
            catch (Exception e)
            {
                Write($"Klimakarte um {x} {z} ging nicht: {e.Message}");
            }
            finally
            {
                s.ClimateMapBusy = false;
            }
        }
    }

    /// <summary>Ein Punkt der Karte: dasselbe Regen-Klima wie <see cref="ClimateOfColumn"/> an dieser Säule.</summary>
    private (byte Mean, byte Rain, byte Height) ClimatePoint(int step, int x, int z) => _climatePoints.GetOrAdd((step, x, z), static (key, server) =>
    {
        var gen = server.FarGenerator;
        int height = gen.SurfaceHeight(key.X, key.Z);
        return ClimateMap.Pack(server._climate.MeanTemperature(key.X, key.Z), gen.Rain(key.X, key.Z, height), height);
    }, this);
}
