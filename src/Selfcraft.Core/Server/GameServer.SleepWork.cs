using System.Diagnostics;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Server;

/// <summary>
/// Öfen und Maschinen im Zeitraffer: Schlafen alle, läuft der Kalender <see cref="Sleeping.TimeScale"/>-mal so schnell
/// (<see cref="AdvanceCalendar"/>). Damit dabei auch alles brennt, gart, mahlt, lädt und fördert, zählt neben den Takten des Servers der
/// Arbeitstakt <see cref="_workTick"/>: Wach laufen beide gleich, im Zeitraffer rechnet der Server am Ende jedes Takts die fehlenden
/// Arbeitstakte nach (<see cref="CatchUpWork"/>), und mit jedem rückt der Kalender um einen Takt vor.
///
/// <para><b>Viele kleine Schritte statt eines großen:</b> Jeder Arbeitstakt ist so lang wie im Wachen. Eine Mühle verschluckt so kein Korn,
/// Brennstoff brennt gleich lange, und Quelle, Verbraucher und Förderweg bleiben im Takt; kein Ofen muss vom Schlafen wissen.</para>
///
/// <para><b>Last:</b> Dauert ein Servertakt <see cref="CatchUpBudget"/>, hört das Nachrechnen auf. Schafft ein Rechner mit einer großen Fabrik
/// nicht alle Schritte, rückt auch der Kalender langsamer vor: Die Nacht dauert etwas länger, aber nichts geht verloren, und nichts
/// bleibt als Schuld für den nächsten Takt.</para>
///
/// <para><b>Was nicht mitläuft:</b> alles, was zu Leuten und Tieren gehört (Türen am Antrieb, Lötkolben, Anzünden, Angeln, Bewegung,
/// Verschwinden loser Gegenstände, Frist zum Abdecken des Meilers), und was ohnehin nach dem Kalender rechnet (Gärung, Fackeln, Acker,
/// Verderben, Bienen, Reusen).</para>
///
/// <para><b>Netz:</b> In den nachgerechneten Takten geht nichts hinaus. Geänderte Blöcke werden einmal je Takt mit ihrem Endstand
/// gemeldet, offene Fenster und Inventare viermal je Sekunde (<see cref="SendLate"/>).</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Takte, die Öfen und Maschinen gearbeitet haben; ihre Pausen, Abstände und „jede Sekunde“ zählen danach.</summary>
    private long _workTick;

    /// <summary>Arbeitszeit in Sekunden, wie <see cref="Now"/>.</summary>
    private double WorkNow => (double)_workTick / TicksPerSecond;

    /// <summary>Der Server rechnet gerade einen Arbeitstakt des Zeitraffers nach.</summary>
    private bool _catchingUp;

    /// <summary>Alle so viele Takte gehen im Zeitraffer Fenster und Inventare hinaus.</summary>
    private const int LateTicks = 5;

    private readonly HashSet<BlockPos> _lateBlocks = new(), _lateViewers = new();
    private readonly HashSet<PlayerSession> _lateInventories = new();

    /// <summary>Nur solange der Servertakt noch keine so vielen Millisekunden dauert, wird nachgerechnet; 50 hat er (vorläufig).</summary>
    private const double CatchUpBudget = 30;

    private double _catchUpBudget = CatchUpBudget;

    /// <summary>Wann der laufende Servertakt begann (<see cref="Stopwatch"/>).</summary>
    private long _tickStart;

    /// <summary>So viele Arbeitstakte hatte der letzte Servertakt: 1, im Zeitraffer bis zu <see cref="Sleeping.TimeScale"/>.</summary>
    private int _worked = 1;

    /// <summary>Mit diesem Tempo lief der Kalender in der letzten Sekunde wirklich; das erfahren die Spieler.</summary>
    private double _pace = 1;

    private (long Tick, long Work) _paceSince;

    /// <summary>Am Ende jedes Takts: die übrigen Arbeitstakte des Zeitraffers. Ist jemand wach, gibt es keine.</summary>
    private void CatchUpWork()
    {
        int more = (int)_timeRate - 1, done = 0;
        if (more > 0)
        {
            _catchingUp = true;
            try
            {
                do WorkTick();
                while (++done < more && Stopwatch.GetElapsedTime(_tickStart).TotalMilliseconds < _catchUpBudget);
            }
            finally { _catchingUp = false; }
            TotalDays = _calendar.TotalDays;
        }
        _worked = 1 + done;
        SendLate();
    }

    /// <summary>Jede Sekunde im Zeitraffer und bei jedem Wechsel: wie schnell der Kalender gerade läuft.</summary>
    private void MeasurePace(double rate)
    {
        long ticks = _tickCount - _paceSince.Tick;
        _pace = rate == _timeRate && ticks > 0 ? System.Math.Round((double)(_workTick - _paceSince.Work) / ticks) : rate;
        _paceSince = (_tickCount, _workTick);
    }

    /// <summary>Ein Arbeitstakt, in derselben Reihenfolge wie in <see cref="Tick"/>.</summary>
    private void WorkTick()
    {
        _workTick++;
        _calendar.TotalDays += _calendar.DaysPerSecond / TicksPerSecond;
        _entities.TickItems(Dt, _world, double.PositiveInfinity, ages: false);
        TickContainers();
        TickStorage();
        TickTaps(); // Content/Pipeline
        TickPost();
        TickMechanics();
        TickControls();
        TickGantries();
        TickCells();
        foreach (var e in _entities.All)
            if (e is { Removed: false, Boat: { Finished: true } ride }) TickEngine(e, ride); // Kessel und Lampen liegender Boote
        WorkWagons(); // Züge fahren und laden weiter (GameServer.Wagons.cs)
        if (_workTick % TicksPerSecond != 0) return;
        TickPanels();
        TickHeat();
        DouseFires();
        TickBlazes();
    }

    /// <summary>Was im Zeitraffer gesammelt wurde, hinausschicken: Blöcke sofort, Fenster und Inventare gebündelt.</summary>
    private void SendLate()
    {
        foreach (var pos in _lateBlocks) SendBlock(pos, _world.GetBlock(pos));
        _lateBlocks.Clear();
        if (_timeRate > 1 && _tickCount % LateTicks != 0) return;
        if (_lateViewers.Count > 0)
        {
            foreach (var s in _players.Values)
            {
                if (s.OpenContainer is { } pos && _lateViewers.Contains(pos) && ContainerAt(pos) is { } c) SendContainer(s, c);
                foreach (var at in s.Sides.Select(w => w.Block).OfType<BlockPos>().Where(_lateViewers.Contains))
                    if (ContainerAt(at) is { } side) UpdateSides(s, at, () => ContainerState(side));
            }
            _lateViewers.Clear();
        }
        foreach (var s in _lateInventories) SendInventory(s);
        _lateInventories.Clear();
    }

    // ---------------- Für Tests ----------------

    /// <summary>
    /// Für Tests: führt <paramref name="action"/> auf dem Server-Thread aus und hält ihn solange an. Darin wirken die übrigen Testhelfer
    /// (außer <see cref="SetBlocks"/>) sofort, und <see cref="StepForTest"/> rechnet Takte ohne Pause: So sind Stunden in Sekunden vorbei.
    /// </summary>
    public void HoldForTest(Action action)
    {
        Exception? failed = null;
        using var done = new ManualResetEventSlim();
        _commands.Enqueue((() => { try { action(); } catch (Exception e) { failed = e; } }, done));
        if (!done.Wait(TimeSpan.FromMinutes(5))) throw new TimeoutException("Der Server hat den Test nicht zu Ende gerechnet.");
        if (failed is not null) throw new InvalidOperationException("Im Server-Takt: " + failed.Message, failed);
    }

    /// <summary>Für Tests, nur in <see cref="HoldForTest"/>: einen Takt rechnen; gibt zurück, wie viele Millisekunden er gedauert hat.</summary>
    public double StepForTest()
    {
        if (Thread.CurrentThread != _tickThread) throw new InvalidOperationException("nur in HoldForTest");
        var sw = Stopwatch.StartNew();
        Tick();
        return sw.Elapsed.TotalMilliseconds;
    }

    /// <summary>Für Tests: ein anderes <see cref="CatchUpBudget"/> (0: der schwächste Rechner, ein Schritt je Takt); null: wie im Spiel.</summary>
    public void SetCatchUpBudgetForTest(double? milliseconds) => _catchUpBudget = milliseconds ?? CatchUpBudget;

    /// <summary>Für Tests: wie viele Nachrichten und Bytes der Server diesem Spieler bisher geschickt hat.</summary>
    public (long Messages, long Bytes) SentForTest(string name) =>
        _players.Values.FirstOrDefault(p => p.Name == name)?.Conn is { } c ? (c.SentMessages, c.SentBytes) : default;

    /// <summary>Für Tests: anzünden wie ein Spieler mit Feuerbohrer, ohne Halten und ohne Feuerbohrer.</summary>
    public void IgniteForTest(BlockPos pos) => RunOnTick(() => Ignite(_players.Values.First(), pos, _world.GetBlock(pos)));

    /// <summary>Für Tests: Fortschritt (0–1) in einem Block mit Inhalt, −1 ohne Inhalt.</summary>
    public double ProgressForTest(BlockPos pos)
    {
        double result = -1;
        RunOnTick(() => { if (ContainerAt(pos) is { } c) result = c.Progress; });
        return result;
    }

    /// <summary>Für Tests: Temperatur in einem Ofen (°C), 0 ohne Ofen.</summary>
    public double TemperatureOfForTest(BlockPos pos)
    {
        double result = 0;
        RunOnTick(() => { if (ContainerAt(pos) is { } c) result = c.Temperature; });
        return result;
    }
}
