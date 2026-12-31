using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Pause und sicherer Spielstand.
///
/// <para><b>Pause:</b> Allein in der eigenen, nicht geöffneten Welt hält Esc sie an, wie in Vintage Story. Alle Uhren der Welt zählen Takte; angehalten rechnet
/// der Server keine, hört aber weiter zu: Regeln umstellen, Öffnen, Speichern und Beenden gehen, und Land lädt nach. Danach geht es im selben Takt weiter,
/// nichts wird nachgeholt.</para>
///
/// <para><b>Sicherungen:</b> beim Öffnen der Welt und in langen Sitzungen ab und zu, gleich nach dem Speichern (<see cref="WorldStorage.Backup"/>).</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Wurde die Welt eben erst geöffnet, gesichert und wieder geöffnet, braucht es nicht gleich noch eine Sicherung.</summary>
    private static readonly TimeSpan FreshBackup = TimeSpan.FromMinutes(5);

    private WorldLock? _held;
    private volatile bool _pauseWished, _paused;
    private bool _savedInPause;
    private long _backupTick;
    private volatile string? _saveError;

    // ---------------- Pause ----------------

    /// <summary>Steht die Welt gerade?</summary>
    public bool Paused => _paused;

    /// <summary>Der Spieler hat das Pausenmenü offen (oder nicht mehr). Angehalten wird nur, wenn er allein ist; kommt jemand dazu, läuft die Welt weiter.</summary>
    public void WishPause(bool paused) => _pauseWished = paused;

    private bool HoldsStill()
    {
        bool still = _pauseWished && NetworkPort == 0 && _options.LocalPlayer is { } owner
            && _players.Count == 1 && _players.Values.First() is var s && !s.Conn.IsClosed && s.Name.Equals(owner, StringComparison.OrdinalIgnoreCase);
        if (still && !_paused) _savedInPause = false;
        return _paused = still;
    }

    /// <summary>Ein Takt in der Pause: zuhören und Land schicken, keine Uhr rückt vor.</summary>
    private void TickPaused()
    {
        _world.Integrate();
        HearPlayers();
        TickFarLand();
        OnlinePlayers = _players.Values.Select(p => p.Name).ToArray();
        var now = DateTime.UtcNow;
        _lastUnload = _lastTimeSync = now;
        if (_savedInPause || now - _lastAutosave <= _options.AutosaveInterval) return;
        _savedInPause = true; // einmal, dann ändert sich nichts mehr
        _lastAutosave = now;
        SaveNow();
    }

    // ---------------- Öffnen und Schließen ----------------

    /// <summary>Nimmt die Welt in Beschlag, lädt sie und legt die Sicherung vom Anfang der Sitzung an.</summary>
    private void HoldWorld(Action load)
    {
        Directory.CreateDirectory(_options.WorldDirectory);
        _held = WorldLock.Take(_options.WorldDirectory);
        try
        {
            WorldBackups.FinishRestore(_options.WorldDirectory);
            bool old = WorldStorage.HoldsWorld(_options.WorldDirectory) || WorldStorage.Exists(_options.WorldDirectory);
            load();
            var storage = _world.Storage;
            storage.WriteBehind();
            _world.ChunkAdded += SpillLostStores;
            if (old && !(WorldBackups.List(storage.Directory).FirstOrDefault() is { } last && DateTime.UtcNow - last.Time < FreshBackup && last.Time <= DateTime.UtcNow))
                storage.Backup(BackupReason.Opened, _options.Backups);
        }
        catch
        {
            _held.Dispose();
            _held = null;
            throw;
        }
    }

    /// <summary>Alles auf die Platte und die Welt freigeben. Falsch: Es ließ sich nicht alles speichern.</summary>
    private bool ReleaseWorld()
    {
        bool whole = _world.Storage.Close(TimeSpan.FromMinutes(1)) && _saveError is null;
        if (!whole) _saveError ??= _world.Storage.Trouble ?? "Die Platte antwortet nicht.";
        _held?.Dispose();
        _held = null;
        return whole;
    }

    private const string Silent = "Der Server antwortet nicht.";

    /// <summary>Warum gerade nicht alles gespeichert ist; null: alles in Ordnung.</summary>
    public string? SaveTrouble => _saveError ?? (_world is null ? null : _world.Storage.Trouble);

    /// <summary>Speichert und wartet, bis alles auf der Platte ist. Gibt zurück, was dem im Weg steht. Wer die Welt verlassen will, fragt das zuerst.</summary>
    /// <param name="leaving">Eine laufende Sicherung hält nicht auf, sie bricht ab. Sonst wartet es auf sie.</param>
    public string? SaveOrSayWhy(bool leaving = false)
    {
        if (!_running) return null;
        var storage = _world.Storage;
        storage.Hurry = leaving;
        try
        {
            var done = new ManualResetEventSlim();
            _commands.Enqueue((SaveNow, done));
            if (!done.Wait(TimeSpan.FromSeconds(30))) return Silent;
            return storage.Drain(leaving ? TimeSpan.FromSeconds(30) : TimeSpan.FromMinutes(5)) ? _saveError : SaveTrouble ?? "Die Platte antwortet nicht.";
        }
        finally { storage.Hurry = false; }
    }

    // ---------------- Sicherungen ----------------

    /// <summary>Dateien, die in dieser Sitzung unlesbar waren.</summary>
    public StorageNote[] StorageNotes => _world is null ? [] : _world.Storage.Notes;

    /// <summary>Gewünschte Zahl und Abstand; null: wie beim Start angegeben.</summary>
    private volatile object? _backupWish;

    public (int Count, TimeSpan Interval) BackupPlan => _backupWish is (int count, TimeSpan interval) ? (count, interval) : (_options.Backups, _options.BackupInterval);

    /// <summary>Der Spieler hat es in den Einstellungen geändert.</summary>
    public void KeepBackups(int count, TimeSpan interval) => _backupWish = (count, interval);

    /// <summary>Gezählt wird gespielte Zeit: In der Pause und ohne Spieler ändert sich nichts, was man sichern müsste.</summary>
    private void BackupIfDue()
    {
        var (count, interval) = BackupPlan;
        if (interval <= TimeSpan.Zero || _tickCount - _backupTick < interval.TotalSeconds * TicksPerSecond) return;
        _backupTick = _tickCount;
        if (_players.Count == 0 && _idleBackup) return;
        _idleBackup = _players.Count == 0;
        _world.Storage.Backup(BackupReason.Running, count);
    }

    private bool _idleBackup; // die letzte Sicherung entstand schon ohne Spieler

    /// <summary>Speichert und sichert sofort (Konsole des Servers). Wartet, bis die Sicherung steht.</summary>
    public WorldBackup? BackupNow()
    {
        if (!_running) return null;
        var before = WorldBackups.List(_options.WorldDirectory).FirstOrDefault();
        RunOnTick(() =>
        {
            SaveNow();
            _world.Storage.Backup(BackupReason.Asked, BackupPlan.Count);
        });
        _world.Storage.Drain(TimeSpan.FromMinutes(5));
        return WorldBackups.List(_options.WorldDirectory).FirstOrDefault() is { } now && now.Directory != before?.Directory ? now : null;
    }

    /// <summary>
    /// Ein Chunk war unlesbar und ist älter oder neu entstanden: Kisten, die es darin nicht mehr gibt, geben ihren Inhalt her. Sonst verschwände er, sobald jemand
    /// nach dem Behälter sieht.
    /// </summary>
    private void SpillLostStores(Chunk chunk)
    {
        if (!_world.Storage.Rescued.TryRemove(chunk.Pos, out _)) return;
        foreach (var (pos, c) in _containers.Where(kv => kv.Key.Chunk.Equals(chunk.Pos)).ToList())
            if (ContainerRules.KindOf(_world.GetBlock(pos)) != c.Kind) DropContainerContents(pos);
    }

    /// <summary>Für Tests: Das Spiel ist abgestürzt. Nichts wird mehr gespeichert, die Welt ist frei.</summary>
    public void CrashForTest()
    {
        _running = false;
        lock (_listeners)
            foreach (var l in _listeners) l.Stop();
        _tickThread?.Join(TimeSpan.FromSeconds(10));
        _far?.Dispose();
        foreach (var s in _players.Values) s.Conn.Close("Absturz");
        _held?.Dispose();
        _held = null;
    }

    /// <summary>Für Tests: alles, was in der Pause stehen muss: Takte, Arbeitstakte, Spielzeit, Dinge mit ihren Stellen und der Inhalt der Behälter.</summary>
    public string ClocksForTest()
    {
        string state = "";
        RunOnTick(() => state = $"{_tickCount} {_workTick} {_calendar.TotalDays:R} "
            + string.Join(";", _entities.All.OrderBy(e => e.Id).Select(e => $"{e.Id}:{e.Body.Position}")) + " "
            + string.Join(";", _containers.OrderBy(c => c.Key.ToString(), StringComparer.Ordinal).Select(c => $"{c.Key}:{c.Value.Progress:R},{c.Value.BurnLeft:R},{c.Value.Temperature:R},{c.Value.Timer:R},{string.Join(",", c.Value.Slots)}")) + " "
            + string.Join(";", _players.Values.Select(p => $"{p.Name}:{p.Vitals.Satiety:R},{p.Vitals.BodyTemperature:R},{p.Tiredness:R}")));
        return state;
    }
}
