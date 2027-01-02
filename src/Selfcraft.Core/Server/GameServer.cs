using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

public sealed class ServerOptions
{
    /// <summary>Ordner des Spielstands. Gibt es ihn noch nicht, entsteht eine neue Welt.</summary>
    public required string WorldDirectory { get; init; }

    /// <summary>Name einer neuen Welt.</summary>
    public string WorldName { get; init; } = "Neue Welt";

    /// <summary>Startzahl einer neuen Welt. Leer = zufällig.</summary>
    public long? Seed { get; init; }

    /// <summary>Einstellungen einer neuen Welt.</summary>
    public WorldSettings? Settings { get; init; }

    /// <summary>Anschluss. 0 = ein freier wird gewählt.</summary>
    public int Port { get; init; } = Protocol.DefaultPort;

    /// <summary>Loopback = nur dieser Rechner, Any = auch andere Rechner.</summary>
    public IPAddress BindAddress { get; init; } = IPAddress.Any;

    /// <summary>Auf welcher Adresse <see cref="GameServer.OpenToNetwork"/> lauscht; Tests und Probelauf bleiben auf diesem Rechner.</summary>
    public IPAddress NetworkAddress { get; init; } = IPAddress.Any;

    /// <summary>Passwort zum Beitreten; leer = keins.</summary>
    public string? Password { get; init; }

    /// <summary>So lange darf eine Anmeldung samt Passwort dauern.</summary>
    public TimeSpan HandshakeTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>So lange wartet die Absage nach einem falschen Passwort.</summary>
    public TimeSpan FailDelay { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>So weit darf ein Spieler höchstens sehen, in Chunks (waagerecht, Radius); jeder wählt selbst, wie viel er davon nimmt.</summary>
    public int ViewDistance { get; init; } = 6;

    /// <summary>So weit (Blöcke) schickt der Server Fernland, die grobe Oberfläche hinter den Chunks; 0 schaltet es ab.</summary>
    public int FarDistance { get; init; } = FarLand.MaxDistance;

    public int MaxPlayers { get; init; } = 16;

    /// <summary>Wer die Welt selbst führt (Spiel allein oder geöffnet): Von diesem Rechner aus darf er seinen Namen neu an sich binden.</summary>
    public string? LocalPlayer { get; init; }

    /// <summary>Die Rolle neuer Spieler (Vintage Story: DefaultRoleCode).</summary>
    public Content.PlayerRole DefaultRole { get; init; } = Content.PlayerRole.Player;

    /// <summary>So viel Land darf ein Spieler beanspruchen (Blöcke) und in so vielen Gebieten.</summary>
    public int ClaimAllowance { get; init; } = 3 * 32 * 32 * 32;

    public int ClaimMaxAreas { get; init; } = 3;

    /// <summary>Können Spieler einander verletzen, solange /pvp nichts anderes sagt? (Vintage Story: an.)</summary>
    public bool Pvp { get; init; } = true;

    public TimeSpan AutosaveInterval { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>Spieler, die Befehle wie /zeit und /gib benutzen dürfen (Groß- und Kleinschreibung egal).</summary>
    public IReadOnlyList<string> Admins { get; init; } = [];

    /// <summary>Tiere und Monster erscheinen von selbst (für Tests abschaltbar; /tier geht immer).</summary>
    public bool SpawnCreatures { get; init; } = true;

    /// <summary>Wie schnell Feuer brennen, braten und brennen (1 = normal; Tests beschleunigen).</summary>
    public double FireSpeed { get; init; } = 1;

    /// <summary>Für Tests: Anzünden ohne Haltezeit, und der Feuerbohrer gelingt immer.</summary>
    public bool QuickIgnite { get; init; }

    /// <summary>Wie schnell Kadaver verwesen und Knochen zerfallen (1 = normal; Tests beschleunigen).</summary>
    public double DecaySpeed { get; init; } = 1;

    /// <summary>Zufallstakte je Chunk und Takt (Pflanzen wachsen); Tests erhöhen das.</summary>
    public int RandomTicksPerChunk { get; init; } = 3;

    /// <summary>
    /// Grafik-Plan, Teil 9: Wetter nach Klima und Zeit. Spiel und eigenständiger Server schalten es ein; in Tests und im Probelauf bleibt es
    /// klar, damit sie gleich ablaufen (erzwungenes Wetter mit /wetter geht immer).
    /// </summary>
    public bool NaturalWeather { get; init; }

    /// <summary>Darf ein Unbekannter nach Name, Spielerzahl, Version und Passwort fragen (Serverliste)?</summary>
    public bool AnswersQueries { get; init; } = true;

    /// <summary>Auf diesem Anschluss (UDP) antwortet eine offene Welt, wenn jemand im Heimnetz sucht; null: gar nicht, 0: ein freier.</summary>
    public int? BeaconPort { get; init; }

    /// <summary>
    /// Regel „Startkreis“ (<see cref="WorldSettings.SpawnRadius"/>): Spiel und eigenständiger Server schalten sie ein; in Tests und im Probelauf
    /// wacht jeder am Startpunkt auf, damit sie gleich ablaufen.
    /// </summary>
    public bool ScatterSpawns { get; init; }

    /// <summary>So viele Sicherungen bleiben je Welt (<see cref="WorldBackups"/>), und so oft kommt in einer langen Sitzung eine dazu.</summary>
    public int Backups { get; init; } = WorldBackups.DefaultCount;

    public TimeSpan BackupInterval { get; init; } = WorldBackups.DefaultInterval;
}

/// <summary>
/// Der Spielserver. Läuft als eigener Server (Selfcraft.Server) oder unsichtbar im Spiel beim Spielen allein.
/// Alle Spielregeln werden hier geprüft; die Spiele zeigen nur an und schicken Wünsche.
/// </summary>
public sealed partial class GameServer : IDisposable
{
    public const int TicksPerSecond = 20;
    public const double ReachDistance = 6.0;
    private static readonly Regex NamePattern = new(@"^[A-Za-z0-9_-]{1,16}\z", RegexOptions.Compiled); // \z: $ ließe einen Zeilenumbruch am Ende durch

    private readonly ServerOptions _options;
    private readonly List<TcpListener> _listeners = new();
    private readonly ConcurrentQueue<(Action Action, ManualResetEventSlim? Done)> _commands = new();
    private readonly Dictionary<int, PlayerSession> _players = new();
    private Thread? _tickThread;
    private volatile bool _running;
    private ServerWorld _world = null!;
    private WorldInfo _info = null!;
    private int _nextPlayerId = 1;
    private DateTime _lastAutosave;
    private DateTime _lastUnload;
    private DateTime _lastTimeSync;
    private GameCalendar _calendar = null!;

    public GameServer(ServerOptions options)
    {
        _options = options;
    }

    public event Action<string>? Log;

    /// <summary>Anschluss des ersten Zugangs (nach <see cref="Start"/>).</summary>
    public int Port { get; private set; }

    public WorldInfo Info => _info;

    public bool IsRunning => _running;

    /// <summary>Namen der Spieler, die gerade da sind.</summary>
    public string[] OnlinePlayers { get; private set; } = [];

    /// <summary>Mittlere Dauer eines Server-Takts in Millisekunden.</summary>
    public double AverageTickMs { get; private set; }

    /// <summary>Spielzeit in Spieltagen (nur zum Anzeigen, ändert sich laufend).</summary>
    public double TotalDays { get; private set; }

    /// <summary>Führt einen Befehl wie im Chat aus, mit allen Rechten (Konsole des Servers). Gibt die Antwort zurück.</summary>
    public string RunCommand(string line)
    {
        if (!_running) return "Server läuft nicht.";
        string reply = "";
        using var done = new ManualResetEventSlim();
        _commands.Enqueue((() => reply = Command(null, true, line.TrimStart('/')), done));
        done.Wait(TimeSpan.FromSeconds(10));
        return reply;
    }

    public void Start()
    {
        if (_running) throw new InvalidOperationException("Server läuft bereits");
        HoldWorld(LoadOrCreateWorld); // GameServer.Safety.cs
        MixShrooms(); // GameServer.ShroomLore.cs

        SetPassword(_options.Password);
        try { Port = AddListener(_options.BindAddress, _options.Port); }
        catch
        {
            ReleaseWorld(); // der Anschluss ist belegt
            throw;
        }
        if (_options.LocalPlayer is null) LightBeacon(_options.BindAddress, Port); // eigener Server: von Anfang an offen (GameServer.Status.cs)
        _running = true;
        _lastAutosave = _lastUnload = _lastTimeSync = DateTime.UtcNow;
        // Vor allem anderen: Entsteht viel Land auf einmal, sind alle Kerne belegt, und ein Takt von 3 ms wartete sonst bis zu 200 ms auf seinen
        _tickThread = new Thread(TickLoop) { IsBackground = true, Name = "Selfcraft Server", Priority = ThreadPriority.AboveNormal };
        _tickThread.Start();
        Write($"Welt „{_info.Name}“ läuft auf Anschluss {Port}.");
    }

    /// <summary>Speichert alles. Wartet, bis der Server-Thread fertig ist.</summary>
    public void Save()
    {
        if (!_running) return;
        using var done = new ManualResetEventSlim();
        _commands.Enqueue((SaveNow, done));
        done.Wait(TimeSpan.FromSeconds(30));
        _world.Storage.Drain(TimeSpan.FromSeconds(30));
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        _beacon?.Dispose();
        using var names = ShroomLore.Enter(_shrooms.Blind); // was unten noch zurückgelegt wird, meldet dieser Faden und nicht der Takt
        foreach (var l in _listeners)
        {
            try { l.Stop(); } catch { /* egal */ }
        }
        _tickThread?.Join(TimeSpan.FromSeconds(10));
        _far?.Dispose();
        while (_commands.TryDequeue(out var cmd)) cmd.Done?.Set();
        FinishLeaves();
        FinishLifts();
        FinishAllFalls();

        // Erst alle Pakete, dann gespeichert: ein Paket gibt vielleicht beiden Seiten eines Handels etwas zurück
        foreach (var s in _players.Values.ToList()) LeaveContent(s);
        foreach (var s in _players.Values.ToList())
        {
            // Wie beim Verlassen (RemovePlayer): Raster und Mauszeiger stehen nicht im Spielstand. Beim Beenden hört der Takt meist auf,
            // bevor er die Trennung sieht. Was nicht ins Inventar passt, liegt danach in der Welt und wird von SaveNow mitgespeichert.
            StopAngling(s);
            ReturnGrid(s);
            ReturnCursor(s);
            QuitBoatForSave(s);
            LeaveWagon(s);
            LeaveCar(s, forced: true); // Gondel (Content/Spans)
            SavePlayer(s);
            s.Conn.Close("Server beendet");
        }
        _players.Clear();
        DropArrivals(); // GameServer.Access.cs
        FinishFarBuilt();
        LookIntoAllPens(); // GameServer.Pens.cs
        SaveNow();
        Write(ReleaseWorld() ? "Server beendet, Welt gespeichert." : $"Server beendet, aber nicht alles ist gespeichert: {SaveTrouble}");
    }

    public void Dispose() => Stop();

    // ---------------- Start ----------------

    private void LoadOrCreateWorld()
    {
        var storage = new WorldStorage(_options.WorldDirectory) { Log = Write };
        var info = storage.LoadInfo();
        if (info is null)
        {
            long seed = _options.Seed ?? Random.Shared.NextInt64();
            info = new WorldInfo
            {
                Name = _options.WorldName,
                Seed = seed,
                Settings = _options.Settings ?? new WorldSettings(),
            };
            // das Klima hängt am Startpunkt, das Land am Klima: erst mit der Weltmitte suchen, dann mit dem Klima der gefundenen Stelle prüfen
            // (meist dieselbe) und die Höhe mit dem endgültigen rechnen
            TerrainGenerator Ground(int spawnZ) => new(seed)
                { MeanTemperature = new Climate(seed, info.Settings, spawnZ).MeanTemperature, Options = WorldGenOptions.From(info.Settings) };
            var spawn = Ground(WorldConstants.WorldCenter).FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
            spawn = Ground(spawn.Z).FindSpawn(spawn.X, spawn.Z);
            info.SpawnX = spawn.X; info.SpawnY = Ground(spawn.Z).SurfaceHeight(spawn.X, spawn.Z) + 1; info.SpawnZ = spawn.Z;
            storage.SaveInfo(info);
            Write($"Neue Welt „{info.Name}“ erstellt (Startzahl {seed}).");
        }
        _info = info;
        _calendar = new GameCalendar(info.Settings.DayLengthMinutes, info.Settings.DaysPerMonth) { Seasons = info.Settings.Seasons, HeldMonth = info.Settings.HeldMonth };
        _calendar.TotalDays = info.TotalDays > 0 ? info.TotalDays : _calendar.StartTime;
        TotalDays = _calendar.TotalDays;
        _climate = new Climate(info.Seed, info.Settings, info.SpawnZ);
        _shroomCalendars = new(() => new GameCalendar(_calendar.DayLengthMinutes, _calendar.DaysPerMonth));
        var generator = new TerrainGenerator(info.Seed)
            { MeanTemperature = _climate.MeanTemperature, Options = WorldGenOptions.From(info.Settings), Start = (info.SpawnX, info.SpawnZ), MushroomsNow = MushroomsNow };
        _world = new ServerWorld(generator, storage, Write) { ChunkAdded = ChunkArrived, Restored = RefreshMushrooms, InlayLost = InlayLost, RugLost = RugLost, Seasons = info.Settings.SeasonalWeather(), Shares = _options.LocalPlayer is not null };
        _world.WindSource = WindForceAt;
        _entities.Bags = _bags;
        _entities.LoadItems(storage.LoadItems());
        LoadContainers(storage);
        LoadArmorBook(storage);
        LoadGuns(storage);
        LoadStorage(storage);
        LoadSmithing(storage);
        LoadWorkpieces(storage);
        LoadBlockTimers(storage);
        LoadWires(storage);
        LoadOrders(storage); // vor den Paketen: Die laufenden Maschinen (Paket Steel) suchen ihren Auftrag
        ConnectPictures(); // Paket Writing: Bilder liegen als eigene Dateien im Ordner der Welt
        LoadContentWorld(storage.LoadContent()); // Inhaltspakete
        LoadAnimals(storage);
        LoadSoil(storage);
        LoadBushes(storage); // GameServer.Berries.cs
        LoadPumpkins(storage);
        LoadMycelia(storage);
        LoadGantries(storage);
        LoadRoomTemperatures(storage.LoadRooms());
        LoadDrills(storage);
        _fishStock.Load(storage.LoadFishStock());
        LoadFarBuilt(storage);
    }

    private int AddListener(IPAddress address, int port)
    {
        var listener = new TcpListener(address, port);
        listener.Start();
        lock (_listeners) _listeners.Add(listener);
        var thread = new Thread(() => AcceptLoop(listener)) { IsBackground = true, Name = "Selfcraft Annehmen" };
        thread.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    // ---------------- Takt ----------------

    /// <summary>Längster Takt seit der letzten Frage (<see cref="StateForTest"/>).</summary>
    private double _slowestTickMs;

    /// <summary>So viele Takte in Folge hinkt der Server schon hinterher; nach einem Stocken holt er sie Schlag auf Schlag nach.</summary>
    private int _lateTicks;

    private void TickLoop()
    {
        using var names = ShroomLore.Enter(_shrooms.Blind); // alles, was der Server schreibt, nennt die Pilze dieser Welt, aber nie ihre Wirkung
        var sw = Stopwatch.StartNew();
        var interval = TimeSpan.FromSeconds(1.0 / TicksPerSecond);
        var next = sw.Elapsed;
        while (_running)
        {
            var start = sw.Elapsed;
            _lateTicks = start - next > interval ? _lateTicks + 1 : 0;
            try
            {
                Tick();
            }
            catch (Exception e)
            {
                Write("Fehler im Server-Takt: " + e);
                // Ein Fehler, der in jedem Takt wiederkommt, darf nicht auch noch das Speichern verhindern
                try { Upkeep(); }
                catch (Exception again) { Write("Fehler im Server-Takt: " + again); }
            }
            double ms = (sw.Elapsed - start).TotalMilliseconds;
            AverageTickMs = AverageTickMs * 0.95 + ms * 0.05;
            if (ms > _slowestTickMs) _slowestTickMs = ms;

            next += interval;
            var wait = next - sw.Elapsed;
            if (wait > TimeSpan.Zero) Thread.Sleep(wait);
            else if (wait < -TimeSpan.FromSeconds(1)) next = sw.Elapsed; // nicht hinterherhetzen
        }
    }

    private void Tick()
    {
        _tickStart = System.Diagnostics.Stopwatch.GetTimestamp();
        while (_commands.TryDequeue(out var cmd))
        {
            try { cmd.Action(); }
            finally { cmd.Done?.Set(); }
        }

        if (HoldsStill()) // Pause (GameServer.Safety.cs)
        {
            TickPaused();
            return;
        }
        AdvanceCalendar();
        TotalDays = _calendar.TotalDays;
        _world.Tide = Tides.Now(_calendar, _info.Settings);

        _world.Integrate();
        TickSeasons();
        HearPlayers();
        TickFarLand();
        TickFarBuilt();
        TickHeld();
        TickWorn();
        TickBandLinks();
        TickWires();
        TickSurvival();
        TickHealth();
        TickContainers();
        TickStorage();
        TickTaps(); // Content/Pipeline
        TickPost();
        TickWater();
        TickMechanics();
        TickLeaves();
        TickLadders();
        TickFalling();
        TickLifts();
        SettleBigGates(); // große Holztore: kein Teil bleibt allein stehen (GameServer.BigGates.cs)
        TickModern();
        TickContent(); // Inhaltspakete (GameServer.Content.cs)
        TickDisplays();
        if (_tickCount % 40 == 0) TickSpoilage();
        TickMarks();
        TickTogether(); // Ping, Gesten, Marker der Gruppen (GameServer.Together.cs)
        if (_workTick % TicksPerSecond == 0) { TickHeat(); DouseFires(); TickBlazes(); BurnWhoStandsInFire(); }
        TickScorch(); // Heißes ohne Zange (GameServer.Tongs.cs)
        foreach (var s in _players.Values) RefillBroken(s); // im Takt zerbrochenes Werkzeug (GameServer.Comfort.cs)
        if (_tickCount % TicksPerSecond == 0) { TickBlockTimers(); TickBushes(); TickFarmland(); TickPumpkins(); TickWeather(); }
        TickMycelia(); // GameServer.Mushrooms.cs
        CatchUpWork(); // schlafen alle: Öfen und Maschinen holen den Zeitraffer nach (GameServer.SleepWork.cs)
        FaultForTest?.Invoke(null, null);
        Upkeep();
    }

    /// <summary>Was nach jedem Takt fällig sein kann: die Uhrzeit melden, Chunks entladen, speichern.</summary>
    private void Upkeep()
    {
        var now = DateTime.UtcNow;
        if (now - _lastTimeSync > TimeSpan.FromSeconds(5))
        {
            _lastTimeSync = now;
            var time = new TimeMsg(_calendar.TotalDays, (float)_pace);
            foreach (var s in _players.Values) s.Conn.Send(time);
        }
        if (now - _lastUnload > TimeSpan.FromSeconds(5))
        {
            _lastUnload = now;
            const int spare = 2;
            bool Unused(ChunkPos p) => !_awakeColumns.Contains((p.X, p.Z)) && !_players.Values.Any(s =>
                System.Math.Abs(p.X - s.ChunkX) <= s.View + spare && System.Math.Abs(p.Z - s.ChunkZ) <= s.View + spare);
            FinishFalls(Unused);
            _world.UnloadWhere(p => Unused(p) && !FarWaitsFor(p) && !BuildHolds(p));
        }
        if (now - _lastAutosave > _options.AutosaveInterval)
        {
            _lastAutosave = now;
            SaveNow();
            BackupIfDue(); // GameServer.Safety.cs
        }
        OnlinePlayers = _players.Values.Select(p => p.Name).ToArray();
    }

    /// <summary>Wer anklopft und was die Spieler geschickt haben; auch in der Pause.</summary>
    private void HearPlayers()
    {
        AcceptNewConnections();
        HandleHandshakes();
        foreach (var s in _players.Values.ToList())
        {
            if (!_players.ContainsKey(s.Id)) continue; // eben von einem anderen hinausgeworfen (/kick)
            if (s.Conn.IsClosed)
            {
                RemovePlayer(s, s.Conn.CloseReason ?? "Verbindung getrennt");
                continue;
            }
            int handled = 0;
            while (handled++ < 200 && s.Conn.TryReceive(out var msg))
            {
                try
                {
                    FaultForTest?.Invoke(s.Name, msg);
                    HandleWithRefill(s, msg); // GameServer.Comfort.cs
                    if (msg is not MoveMsg) Scorch(s); // was er dabei Heißes genommen hat (GameServer.Tongs.cs)
                }
                catch (Exception e) // trifft nur diese eine Nachricht, nicht den Takt aller anderen
                {
                    _builder = null;
                    if (s.Faults++ < 20) Write($"Fehler bei {msg.Type} von {s.Name}: {e}");
                }
            }
            StreamChunks(s);
        }
    }

    /// <summary>Version, Name und Passwort sind geprüft (GameServer.Access.cs).</summary>
    private void Join(Connection conn, HelloMsg hello, string? key = null)
    {
        string? error = null;
        // Wessen Leitung abriss, der steht hier noch, bis das Netz es merkt (bis zu einer Minute). Zeigt er seinen Ausweis, tritt er an seine eigene Stelle.
        var before = _players.Values.FirstOrDefault(p => p.Name.Equals(hello.PlayerName, StringComparison.OrdinalIgnoreCase));
        if (before is not null && !(key is not null && GoneSilent(before)))
            error = "Ein Spieler mit diesem Namen ist schon da";
        else if (before is null && _players.Count >= _options.MaxPlayers)
            error = "Server ist voll";
        else error = ProtectionRefusal(hello.PlayerName, key); // Sperre und Gästeliste (Content/Protection)

        if (error is not null)
        {
            Refuse(conn, error);
            return;
        }
        if (before is not null) Kick(before, "Deine Leitung war abgerissen, und du bist neu beigetreten.");
        conn.Trust(); // ab jetzt darf das Spiel alles schicken, was ein Spiel schickt

        bool admin = RoleOfName(hello.PlayerName) == Content.PlayerRole.Admin;
        var s = new PlayerSession(_nextPlayerId++, hello.PlayerName, conn, _info.Settings) { IsAdmin = admin, Look = hello.Look, JoinedAt = _tickCount, View = ViewRange.Grant(ViewRange.Start, _options.ViewDistance) };
        List<ItemStack> homeless = []; // was im gespeicherten Stand keinen Platz mehr findet
        AttachBags(s); // GameServer.Bags.cs
        PlayerData? saved;
        try { saved = _world.Storage.LoadPlayer(s.Name); }
        catch (WorldFileBusyException e) // als Neuer beitreten hieße, den alten Stand zu überschreiben
        {
            Refuse(conn, e.Message);
            return;
        }
        if (saved is not null)
        {
            s.Position = new Vec3d(saved.X, saved.Y, saved.Z);
            s.Yaw = saved.Yaw;
            s.Pitch = saved.Pitch;
            homeless.AddRange(saved.ApplyTo(s.Inventory, s.Vitals));
            homeless.AddRange(saved.ApplyArmor(s.Armor, s.Inventory));
            s.OffHand = saved.LoadOffHand();
            s.Marks.Load(saved.Marks, saved.Samples);
            if (saved.Bed is { Length: 3 } bed) s.SpawnBed = new BlockPos(bed[0], bed[1], bed[2]);
            s.Deaths = saved.Deaths;
            s.Tiredness = saved.Tiredness ?? 0;
            LoadTasted(s, saved.Tasted);
            if (s.Vitals.IsDead && LivesLeft(s) == 0) (s.Dead, s.DeathText) = (true, $"{s.Name} ist tot."); // bleibt es, bis ihm jemand ein Leben gibt
            else if (s.Vitals.IsDead)
            {
                // Als Toter abgemeldet: gleich am Startpunkt (oder am Bett) wiederbeleben.
                s.Vitals.Respawn();
                s.Position = RespawnPoint(s);
            }
        }
        else
        {
            s.Position = ScatteredSpawn();
        }
        s.LastTickPosition = s.Position;
        s.TiredAt = _calendar.TotalDays; // die Zeit, die er fort war, macht nicht müde
        foreach (var stack in homeless) SpawnDroppedItem(s.Position + new Vec3d(0, 0.5, 0), stack, Vec3d.Zero, 2);
        var feet = s.Position.ToBlockPos();
        s.Temperature = s.Outside = s.Inside = (float)_climate.Temperature(feet.X, feet.Y, feet.Z, _calendar);

        conn.Send(new WelcomeMsg(s.Id, _info.Name, s.Position, s.Yaw, s.Pitch, _options.ViewDistance,
            _calendar.TotalDays, admin, MapKey(), _info.Settings with { }, _options.FarDistance));
        SendShrooms(s); // darauf wartet das Spiel, bevor es die Welt zeigt
        SendArmorBook(s); // vor dem Inventar: es kann zusammengebaute Stücke enthalten
        SendGuns(s); // ebenso umgebaute Waffen
        SendInventory(s);
        SendStats(s);
        if (s.Dead) SendDeath(s);
        SendWorkpieces(s);
        SendDisplays(s);
        SendSigns(s);
        SendWires(s);
        SendDrills(s);
        SendWorksRates(s);
        SendSmoke(s);
        SendDrying(s);
        foreach (var other in _players.Values)
        {
            conn.Send(new PlayerJoinedMsg(other.Id, other.Name, other.Position, other.Yaw, other.Pitch, other.Look));
            conn.Send(new PlayerHeldMsg(other.Id, other.HeldSent.Main, other.HeldSent.Off, other.HeldSent.Blocking, other.HeldSent.Look, other.HeldSent.OffLook));
            conn.Send(new PlayerWornMsg(other.Id, other.WornSent, other.BuildsSent));
            conn.Send(new PlayerBagsMsg(other.Id, other.BagsSent));
            conn.Send(new PlayerHealthMsg(other.Id, other.HealthSent)); // wie voll sein Leben ist, damit der Neue nur Verletzte als Ziel nimmt
            if (other.SleepPos is not null) conn.Send(new PlayerSleepMsg(other.Id, true, (byte)other.SleepFacing)); // wer schon schläft, liegt auch für den Neuen
            if (other.Chair is { } chair) conn.Send(new SitMsg(other.Id, true, chair.At, (byte)chair.Facing));
            if (other.FloorSeat is not null) conn.Send(new SitMsg(other.Id, true, default, SitMsg.Anywhere));
            other.Conn.Send(new PlayerJoinedMsg(s.Id, s.Name, s.Position, s.Yaw, s.Pitch, s.Look));
        }
        _players.Add(s.Id, s);
        if (key is not null) BindIdentity(s, key); // beim Anmelden schon ausgewiesen (Content/Protection)
        BeginRecord(s, saved?.Record); // GameServer.Record.cs
        JoinContent(s, saved?.Content); // erst jetzt findet ein Paket den Spieler
        FillStarts(); // für den nächsten, der neu dazukommt oder ohne Bett stirbt (GameServer.StartPlaces.cs)
        if (saved?.Aboard == true) ReturnAboard(s);
        Write($"{s.Name} ist beigetreten ({conn.RemoteAddress}).");
        Broadcast(ChatKind.System, $"{s.Name} ist beigetreten.");
    }

    /// <summary>Wer etwas an- oder ausgezogen hat, wird allen anderen gemeldet.</summary>
    private void TickWorn()
    {
        TickBags(); // GameServer.Bags.cs
        foreach (var s in _players.Values)
        {
            var worn = s.WornSent;
            bool same = true;
            for (int i = 0; i < worn.Length; i++) same &= worn[i] == (s.Dead ? (ushort)0 : Outfit.WornId(s.Armor[i]));
            for (int i = 0; i < s.BuildsSent.Length; i++) same &= s.BuildsSent[i] == (s.Dead || s.Armor[i].IsEmpty ? 0 : s.Armor[i].Extra);
            if (same) continue;
            s.WornSent = [.. s.Armor.Select(a => s.Dead ? (ushort)0 : Outfit.WornId(a))];
            s.BuildsSent = [.. s.Armor.Take(ArmorRules.ArmorSlots).Select(a => s.Dead || a.IsEmpty ? 0 : a.Extra)];
            foreach (var other in _players.Values)
                if (other.Id != s.Id) other.Conn.Send(new PlayerWornMsg(s.Id, s.WornSent, s.BuildsSent));
        }
    }

    /// <summary>Wer etwas anderes in Haupt- oder Nebenhand hat als zuletzt gemeldet oder anfängt oder aufhört zu blocken, wird allen anderen gemeldet (auch nach dem Beitreten).</summary>
    private void TickHeld()
    {
        foreach (var s in _players.Values)
        {
            ushort main = s.Dead || s.Inventory.SelectedStack.IsEmpty ? (ushort)0 : s.Inventory.SelectedStack.Id;
            ushort off = s.Dead || s.OffHand.IsEmpty ? (ushort)0 : s.OffHand.Id;
            bool blocking = BlockingShield(s) is not null;
            int look = main == 0 ? 0 : HeldLook.Extra(s.Inventory.SelectedStack), offLook = off == 0 ? 0 : HeldLook.Extra(s.OffHand);
            if ((main, off, blocking, look, offLook) == s.HeldSent) continue;
            s.HeldSent = (main, off, blocking, look, offLook);
            foreach (var other in _players.Values)
                if (other.Id != s.Id) other.Conn.Send(new PlayerHeldMsg(s.Id, main, off, blocking, look, offLook));
        }
    }

    private void RemovePlayer(PlayerSession s, string reason)
    {
        LeaveContent(s); // Inhaltspakete: vor allem anderen, was zurückgelegt und gespeichert wird
        _players.Remove(s.Id);
        if (s.Far is { } far) _far!.Leave(far);
        StopAngling(s);
        ReturnGrid(s);
        ReturnCursor(s);
        QuitBoatForSave(s);
        LeaveWagon(s);
        LeaveCar(s, forced: true); // Gondel (Content/Spans)
        SaveContentOnLeave();
        SavePlayer(s);
        SaveIfBagsMoved();
        s.Conn.Drop(reason); // nicht warten: Hängt seine Leitung, stünde sonst der Takt für alle still
        foreach (var other in _players.Values) other.Conn.Send(new PlayerLeftMsg(s.Id));
        Write($"{s.Name} hat die Welt verlassen ({reason}).");
        Broadcast(ChatKind.System, $"{s.Name} hat die Welt verlassen.");
    }

    // ---------------- Nachrichten ----------------

    private void Handle(PlayerSession s, IMessage msg)
    {
        if (VisitorKeptFrom(s, msg)) return; // Content/Protection
        EndGestureFor(s, msg); // wer zuschlägt oder arbeitet, winkt nicht weiter (GameServer.Gestures.cs)
        switch (msg)
        {
            case MoveMsg m:
                HandleMove(s, m);
                break;
            case BreakBlockMsg b:
                BreakAndCount(s, b.Pos); // GameServer.Record.cs
                break;
            case PlaceBlockMsg p:
                _builder = s;
                PlaceAndCount(s, p); // GameServer.Record.cs
                _builder = null;
                break;
            case SwapHandsMsg:
                HandleSwapHands(s);
                break;
            case SelectSlotMsg sel:
                s.Inventory.Select(sel.Slot);
                break;
            case ChatSendMsg chat:
                HandleChat(s, Content.ChatText.Clean(chat.Text)); // eine Zeile, keine Steuerzeichen
                break;
            case EditSignMsg sign:
                HandleEditSign(s, sign);
                break;
            case UseBlockMsg use:
                (s.UseSpot, s.UseMany, s.UseFace, s.UseFine) = (use.Spot, use.Many, use.Face, use.Fine);
                HandleUse(s, use.Pos, use.Sneak);
                break;
            case EatMsg eat:
                HandleEat(s, eat.Slot);
                break;
            case HealOtherMsg healOther:
                HandleHealOther(s, healOther.PlayerId, healOther.Slot);
                break;
            case RespawnMsg:
                HandleRespawn(s);
                break;
            case ViewDistanceMsg view:
                s.View = ViewRange.Grant(view.Chunks, _options.ViewDistance);
                s.WantedCenter = null; // neu ausrechnen, was er braucht und was nicht mehr
                break;
            case FarWishMsg far:
                HandleFarWish(s, far); // GameServer.FarLand.cs
                break;
            case ClimateMapWishMsg climate:
                HandleClimateMapWish(s, climate); // GameServer.ClimateMap.cs
                break;
            case WakeUpMsg:
                HandleWakeUp(s);
                break;
            case DropItemMsg drop:
                HandleDrop(s, drop);
                break;
            case OpenBesideMsg beside:
                HandleOpenBeside(s, beside); // GameServer.Windows.cs
                break;
            case CloseSideMsg side:
                CloseSide(s, side.Window);
                break;
            case AttackMsg attack:
                HandleAttack(s, attack.EntityId);
                break;
            case GunActMsg act:
                HandleGun(s, act);
                break;
            case BenchMsg bench:
                HandleBench(s, bench);
                break;
            case GunPartMsg part:
                HandleGunPart(s, part);
                break;
            case ShootMsg shoot:
                HandleShoot(s, shoot);
                break;
            case TendBushMsg bush:
                HandleTendBush(s, bush.Pos, bush.Finish);
                break;
            case ButcherMsg butcher:
                HandleButcher(s, butcher.EntityId, butcher.Finish);
                break;
            case GrindMsg grind:
                HandleGrind(s, grind);
                break;
            case HandworkMsg work:
                HandleWork(s, work); // GameServer.LogWork.cs
                break;
            case AttachToPipeMsg attach:
                HandleAttach(s, attach.Pos, attach.Face, attach.Slot);
                break;
            case ChiselMsg chisel:
                HandleChisel(s, chisel);
                break;
            case IgniteMsg ignite:
                HandleIgnite(s, ignite);
                break;
            case PanMsg pan:
                HandlePan(s, pan.Finish);
                break;
            case WorkActionMsg work:
                HandleWorkAction(s, work);
                break;
            case SmithActionMsg smith:
                HandleSmithAction(s, smith);
                break;
            case InspectSoilMsg inspect:
                HandleInspectSoil(s, inspect.Pos);
                break;
            case AskRecordMsg:
                SendRecord(s); // GameServer.Record.cs
                break;
            case InspectShroomsMsg inspect:
                HandleInspectShrooms(s, inspect.Pos); // GameServer.ShroomFarm.Growth.cs
                break;
            case ScanMsg scan:
                HandleScan(s, scan.Yaw, scan.Pitch);
                break;
            case HammerStrikeMsg strike:
                HandleHammer(s, strike);
                break;
            case BoatMoveMsg boat:
                HandleBoatMove(s, boat);
                break;
            case BoatActMsg act:
                HandleBoatAct(s, act.Act);
                break;
            case WagonActMsg wagon:
                HandleWagonAct(s, wagon);
                break;
            case SitMsg sit:
                if (sit.Sitting) { if (sit.Facing == SitMsg.Anywhere) SitOnFloor(s); } // auf ein Möbel setzt man sich mit dem Rechtsklick
                else if (s.FloorSeat is not null) LeaveFloor(s);
                else StandUp(s, sit.Facing);
                break;
            case DrillTurnMsg turn:
                HandleDrillTurn(s, turn);
                break;
            case DrillActMsg drillAct:
                HandleDrillAct(s, drillAct);
                break;
            case CastMsg cast:
                HandleCast(s, cast);
                break;
            case ReelMsg reel:
                HandleReel(s, reel.Input);
                break;
            case QuickMarkMsg quick:
                HandleQuickMark(s, quick);
                break;
            case EditMarkMsg edit:
                HandleEditMark(s, edit);
                break;
            case PongMsg or PlayerListAskMsg or GestureMsg or ShareMarkMsg or AnswerMarkMsg or EditGroupMarkMsg:
                HandleTogether(s, msg); // GameServer.Together.cs
                break;
            case HeadlampMsg:
                ToggleHeadlamp(s);
                break;
            case UseEntityMsg use:
                HandleUseEntity(s, use.EntityId, use.Shift);
                break;
            case ClickSlotMsg click:
                HandleClick(s, click);
                break;
            case SpreadSlotsMsg spread:
                HandleSpread(s, spread);
                break;
            case FillRecipeMsg fill:
                HandleFillRecipe(s, fill.RecipeId, fill.Many);
                break;
            case RepeatRecipeMsg again:
                HandleRepeatRecipe(s, again); // GameServer.Comfort.cs
                break;
            case PickBlockMsg pick:
                HandlePickBlock(s, pick);
                break;
            case ComfortSettingsMsg comfort:
                s.Refill = comfort.Refill;
                break;
            case ContainerActionMsg tidy:
                HandleContainerAction(s, tidy); // GameServer.Tidying.cs
                break;
            case SortMsg sort:
                HandleSort(s, sort);
                break;
            case ContentMsg own:
                HandleContent(s, own); // GameServer.Content.cs
                break;
            case CloseInventoryMsg:
                HandleCloseInventory(s);
                break;
            case ContainerSettingMsg setting:
                HandleContainerSetting(s, setting);
                break;
            case ControlEditMsg edit:
                HandleControlEdit(s, edit);
                break;
            case SolderMsg solder:
                HandleSolder(s, solder);
                break;
            case AnvilHitMsg hit:
                HandleAnvilHit(s, hit.Pos);
                break;
            case TerminalClickMsg tc:
                HandleTerminalClick(s, tc);
                break;
            case TerminalStoreAllMsg:
                HandleTerminalStoreAll(s);
                break;
            case CraftActionMsg craft:
                HandleCraftAction(s, craft);
                break;
            case HandTerminalMsg:
                OpenHandTerminal(s);
                break;
            case TerminalPinMsg pin:
                HandleTerminalPin(s, pin.ItemId);
                break;
            default:
                Write($"{s.Name}: unerwartete Nachricht {msg.Type}");
                break;
        }
    }

    private void HandleMove(PlayerSession s, MoveMsg m)
    {
        if (s.Dead) return;
        if (s.SleepPos is not null) { s.Yaw = m.Yaw; s.Pitch = m.Pitch; return; } // wer schläft, liegt
        s.Sneaking = m.Sneak;
        if (s.Carried) { s.Yaw = m.Yaw; s.Pitch = m.Pitch; return; } // im Boot und auf der Lorenbahn bestimmt der Platz, wo man ist (SeatPlayer, SeatInWagon)
        if (s.Chair is not null) m = m with { Position = s.Position }; // auf einem Möbel auch, nur umsehen kann man sich
        if (s.FloorSeat is { } floor && (m.Position - floor).Length > FloorSlack) LeaveFloor(s);
        // Grobe Prüfung gegen Sprünge durch die Welt; feine Prüfung folgt später. Wer im Kreativmodus fliegt, kommt weiter.
        if ((m.Position - s.Position).Length > (Untouchable(s) ? 200 : 40) || m.Position.Y < -64 || m.Position.Y > 512 || BeyondEdge(m.Position))
        {
            s.Conn.Send(new TeleportMsg(s.Position));
            return;
        }
        s.Position = m.Position;
        s.Yaw = m.Yaw;
        s.Pitch = m.Pitch;
        TrackFall(s);
        foreach (var other in _players.Values)
        {
            if (other.Id != s.Id) other.Conn.Send(new PlayerMovedMsg(s.Id, s.Position, s.Yaw, s.Pitch));
        }
    }

    /// <summary>
    /// In Reichweite und Sicht, und darf er dort etwas anrühren? Händlerlager sind geschützt (Content/Trade), Land und Schlösser auch (Content/Protection);
    /// nur ansehen: <see cref="InRange"/>.
    /// </summary>
    private bool InReach(PlayerSession s, BlockPos pos) => InRange(s, pos) && InSight(s, pos) && !TradeForbids(s, pos) && MayTouch(s, pos, Content.ClaimRight.All, locks: true);

    /// <summary>Rechtsklick und Behälter öffnen: Es reicht das Recht, etwas zu benutzen (Vintage Story: use).</summary>
    private bool InReachUse(PlayerSession s, BlockPos pos) => InRange(s, pos) && InSight(s, pos) && !TradeForbids(s, pos) && MayTouch(s, pos, UseNeeds(pos), locks: true);

    /// <summary>Abbauen: ein Schloss hält nicht vom Schlagen ab, nur die Verstärkung nimmt die Schläge auf.</summary>
    private bool InReachBreak(PlayerSession s, BlockPos pos) => InRange(s, pos) && InSight(s, pos) && !TradeForbids(s, pos) && MayTouch(s, pos, Content.ClaimRight.All, locks: false);

    private bool InRange(PlayerSession s, BlockPos pos)
    {
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        return (pos.Center - eye).Length <= ReachDistance + 0.9;
    }

    private void HandleBreak(PlayerSession s, BlockPos pos)
    {
        ushort current = _world.GetBlock(pos);
        var def = BlockRegistry.Get(current);
        bool ok = !s.Dead && WorldConstants.IsInsideHeight(pos.Y) && _world.HasChunk(pos.Chunk)
                  && current != BlockIds.Air && def.Breakable && InReachBreak(s, pos)
                  && (Creative(s) || BlockDrops.CanHarvest(def, ItemRegistry.Tool(s.Inventory.SelectedStack))); // falsches oder zu schwaches Werkzeug prallt ab
        if (!ok)
        {
            s.Conn.Send(new BlockChangedMsg(pos, current));
            return;
        }
        if (ProtectionBreak(s, pos, current)) return; // verstärkt: ein Punkt weg, der Block bleibt (Content/Protection)
        if (Creative(s))
        {
            BreakCreative(s, pos, current); // Content/Modes/GameServer.Modes.cs
            return;
        }

        // Teil an der Leitung (Lagerbrett, Lagerzugang, Lagermelder): erst kommt das Teil ab, die Leitung bleibt
        if (StorageParts.Is(current))
        {
            DropContainerContents(pos); // Einstellungen von Lagerzugang und Lagermelder, offene Fenster schließen
            _world.SetByPlayer(pos, BlockIds.StoragePipe);
            BroadcastBlock(pos, BlockIds.StoragePipe);
            DropFromBlock(pos, new ItemStack(StorageParts.ItemOf(current), 1));
            EmitSound(Sound.BreakWood, pos.Center);
            return;
        }

        if (Charring.IsCoal(current)) // Lage für Lage von oben (GameServer.Charring.cs)
        {
            DigCharcoal(s, pos);
            return;
        }
        if (ShovelInsteadOfBreaking(s, pos, current)) return; // Paket Weather: die Schneeschaufel schiebt den Schnee

        EmitSound(Sounds.Broken(current, ItemRegistry.Tool(s.Inventory.SelectedStack)), pos.Center);

        // An einem gewachsenen Stamm fällt der Baum ab hier
        var tool = ItemRegistry.Tool(s.Inventory.SelectedStack);
        if (Trees.Fells(current, tool) && FellTree(s, pos))
        {
            SawNeighbors(s, pos);
            return;
        }
        var drill = DrillDirection(s, pos, current); // solange der Block noch steht: seine getroffene Seite gibt die Richtung
        var late = EpochAhead(s, pos, current); // ebenso für die Akkugeräte (Content/Epochs)
        bool robbed = Facings.Base(current) is BlockIds.WildHive or BlockIds.SkepFull || current == BlockIds.BeeSwarm || HiveHasBees(pos, current);

        // Schleichen bricht den Felsblock ganz heraus, sonst zerfällt er in Brocken (BlockDrops.Crumbles)
        ushort whole = s.Sneaking || CutsWhole(s, current) ? BlockDrops.RockOf(current) : (ushort)0;
        ushort left = TakeBlock(pos, current, tool, gives: whole == 0);
        if (whole != 0) DropFromBlock(pos, new ItemStack(whole, 1));
        DigWorm(pos, current); // Köder zum Angeln
        if (tool is not null && BlockDrops.WearsBreaking(tool.Kind)) WearSelected(s); // jeder Block, auch mit dem falschen Werkzeug
        if (left == BlockIds.Construct) return; // der Rahmen trägt weiter, was auf dem Block steht
        if (drill is { } ahead) DrillOn(s, pos, current, ahead);
        EpochWork(s, pos, current, tool, late); // Akkugeräte (Content/Epochs)
        if (tool?.Form == ToolForm.Machete && !s.Sneaking) Slash(s, pos, current); // Content/Late
        // Werkzeug-Varianten: die Sichel schneidet nur eine, die Sense mäht weiter
        if (tool?.Kind == ToolKind.Scythe && tool.Form is not (ToolForm.Sickle or ToolForm.Brushcutter) && Mowable(current)) Mow(s, pos, current, tool);
        if (tool?.Form == ToolForm.BroadShovel && def.Material == BlockMaterial.Soil) DigBeside(s, pos, tool);
        if (tool?.Kind == ToolItems.ShearsKind) ShearLeaves(s, pos, current); // Paket Tools
        if (CutGrass(pos, current, tool)) return; // Stummel bleibt stehen und wächst nach
        if (CutCattail(pos, current)) return; // ebenso (GameServer.Stuffs.cs)
        if (CutPapyrus(pos, current)) return; // Paket Flora
        if (CutTule(pos, current)) return; // Gruppe Natur
        if (Trees.IsAnyLog(current)) { QueueLeafDecay(pos); DropHives(pos); }
        if (robbed) DisturbBees(s, Hives.Is(current) ? Hives.Foot(pos, current) : pos); // Getränke, Teil 5
        DropVinesBelow(pos); // Lianen fallen mit ihrem Halt (Vintage Story)

        DropStanding(pos, current);
    }

    /// <summary>
    /// Der gemeinsame Abbauweg von Hand und Sprengung: <paramref name="current"/> an <paramref name="pos"/> kommt weg, mit allem, was daran hängt (andere
    /// Hälfte, Leitung, Lampe, Bett). Was darin lag oder daran steckte, fällt immer heraus; was der Block selbst hergibt, nur mit <paramref name="gives"/>.
    /// Zurück kommt, was an seiner Stelle bleibt.
    /// </summary>
    private ushort TakeBlock(BlockPos pos, ushort current, ToolInfo? tool, bool gives = true)
    {
        var cut = _world.ShapeAt(pos);
        var rest = LaidLogs.IsWorked(current) ? cut : null; // wie viel vom Stamm noch da ist, steht in seiner Form
        bool grownIn = ShroomLogs.Is(current) && IsSealedLog(pos);
        ushort left = LeftBehind(pos, current); // Eis über Wasser wird wieder Wasser, hinter einer Verkleidung steht der Rahmen
        left = ForageLeft(pos, current, left); // ein Termitenhügel bleibt ausgeräumt stehen (Content/Forage)
        int label = StowageLabelAt(pos, current); // Paket Chests: vor dem Ausräumen
        int strokes = BellowsStrokes(pos, current); // Gruppe Metall: ein benutzter Blasebalg bleibt benutzt
        if (FurnishIds.IsTreasure(current)) ContainerAt(pos); // Paket Furnish: auch die ungeöffnete Truhe lässt ihre Beute fallen
        _world.SetByPlayer(pos, left);
        BroadcastBlock(pos, left);
        DropContainerContents(pos);
        DropRuinChestLoot(pos, current); // eine ungeöffnete alte Truhe lässt ihre Beute fallen
        ushort gateItem = BigGateItem(pos, current); // solange das Tor noch ganz steht
        RemoveDoorPartner(pos, current);
        RemovePole(pos, current);
        ModernRemoved(pos, current);
        RemoveLampPartner(pos, current);
        if (Sleeping.Is(current)) BedRemoved(pos, current);

        // Was der Block hergibt, fällt zu Boden und wird beim Darüberlaufen aufgesammelt (bei Türen gibt die untere Hälfte die Tür).
        ushort dropFrom = gateItem != BlockIds.Air ? gateItem // jedes Feld eines großen Tors gibt das eine Tor
            : Doors.IsDoor(current) && Doors.IsUpper(current) ? Doors.Make(Doors.Base(current), 0, false, false)
            : ArmorStands.Is(current) ? BlockIds.ArmorStand : MoreCuts.PartLeft(current, cut) is var part and not 0 ? part : current; // von einer gemeißelten Treppe bleibt die Treppe
        if (gives)
            foreach (var drop in RollHarvest(pos, dropFrom, tool, ToolForms.CropYield(tool))) DropFromBlock(pos, WornBellows(StowageDrop(drop, label), strokes)); // GameServer.Pollination.cs
        if (LaidLogs.IsWorked(current)) foreach (var piece in LogWork.Rest(current, rest)) DropFromBlock(pos, piece);
        if (ShroomLogs.Is(current)) DropFromBlock(pos, ShroomLogs.Rest(current, grownIn));
        foreach (var extra in RotorExtraDrops(current)) DropFromBlock(pos, extra);
        DropCandles(pos, current); // Radleuchter
        return left;
    }

    /// <summary>Was auf dem entfernten Block stand (Fackel, Pflanze, Bett), fällt mit; <paramref name="was"/> ist der Block, der weg ist.</summary>
    private void DropStanding(BlockPos pos, ushort was)
    {
        DropCactusAbove(pos);
        DropFloraAround(pos); // Paket Flora: wilde Ranken
        DropLichenBelow(pos);
        DropBundleBelow(pos); // Gruppe Wiese
        DropElevatorParts(pos);
        LetLean(pos);
        if (DropWaterlifeAbove(pos)) return; // im Wasser bleibt Wasser zurück
        var above = pos.Offset(0, 1, 0);
        if (SettleGoods(above)) return; // was am Boden lag, rutscht nach (GameServer.GroundPiles.cs)
        var aboveDef = BlockRegistry.Get(_world.GetBlock(above));
        if (aboveDef.NeedsSupport)
        {
            _world.SetByPlayer(above, BlockIds.Air);
            BroadcastBlock(above, BlockIds.Air);
            DropContainerContents(above);
            RemoveDoorPartner(above, aboveDef.Id);
            RemovePole(above, aboveDef.Id);
            ModernRemoved(above, aboveDef.Id);
            RemoveLampPartner(above, aboveDef.Id);
            if (Sleeping.Is(aboveDef.Id)) BedRemoved(above, aboveDef.Id); // ein Bett auf dem Block: der andere Teil geht mit
            foreach (var drop in Farming.CropOf(aboveDef.Id) is not null ? RollCropDrops(above, aboveDef.Id, Soil.IsFarmland(was))
                         : BlockDrops.Roll(aboveDef.Id, null, _rng))
                DropFromBlock(above, drop);
            if (SnowLayers.Is(aboveDef.Id) && _underSnow.Remove(above, out var plant)) // was der Schnee zugedeckt hatte, fällt auch
                foreach (var drop in Farming.CropOf(plant) is not null ? RollCropDrops(above, plant, Soil.IsFarmland(was)) : BlockDrops.Roll(plant, null, _rng))
                    DropFromBlock(above, drop);
            if (Charring.IsCoal(aboveDef.Id)) DropUnsupportedAbove(above);
        }
    }

    /// <summary>
    /// Die Breitschaufel nimmt beim Graben die Blöcke links und rechts mit (nur Erde, Sand, Kies, Ton und Schnee; was darauf steht, fällt).
    /// Jeder kostet einen Punkt Haltbarkeit.
    /// </summary>
    private void DigBeside(PlayerSession s, BlockPos hit, ToolInfo tool)
    {
        foreach (var p in Beside(s, hit))
        {
            if (ItemRegistry.Tool(s.Inventory.SelectedStack.Id)?.Form != ToolForm.BroadShovel) return; // zerbrochen
            ushort id = _world.GetBlock(p);
            var def = BlockRegistry.Get(id);
            if (def.Material != BlockMaterial.Soil || !def.Breakable || def.NeedsSupport && !SnowLayers.Is(id)
                || !ClaimAllows(s, p, Content.ClaimRight.All) || Reinforced(p)) continue;
            ushort left = LeftBehind(p, id);
            _world.SetByPlayer(p, left);
            BroadcastBlock(p, left);
            DropContainerContents(p);
            foreach (var drop in BlockDrops.Roll(id, tool, _rng)) DropFromBlock(p, drop);
            WearSelected(s);
            if (left == BlockIds.Construct) continue;
            DropStanding(p, id);
        }
    }

    /// <summary>Wird eine Hälfte einer Tür oder eines Rüstungsständers entfernt, verschwindet die andere mit (ohne eigenen Fund).</summary>
    private void RemoveDoorPartner(BlockPos pos, ushort removed)
    {
        if (ArmorStands.Is(removed)) RemoveStandPartner(pos, removed);
        if (BigGates.Is(removed)) RemoveBigGate(pos, removed);
        RemoveFurnishPartner(pos, removed); // Paket Furnish: großer Trog, Puppe, Bilder
        RemoveHomePartner(pos, removed); // Paket Homeware: Bildteppiche, Läden
        RemoveHousePartner(pos, removed); // Paket House: Wanne, Dusche, Standuhr, hohe Lampen
        RemoveSteelPartner(pos, removed); // Paket Steel: Lagerbock und Konverter
        RemoveGardenPartner(pos, removed); // Paket Garden: Brunnen, Sonnenschirm
        RemoveLeisurePartner(pos, removed); // Paket Leisure: Schneemann, Glasbecken
        RemovePantryPartner(pos, removed); // Paket Pantry: Rohr, Kakaobaum, Kessel auf dem Feuer
        RemoveWoolPartner(pos, removed); // Paket Wool: Webstühle und Maschinen
        RemoveKilnPartner(pos, removed); // Paket Kiln: Glasmacherofen
        RemoveMusicPartner(pos, removed); // Paket Music: Harfe, Klavier, Glocke mit Seil
        DyeingRemoved(pos, removed); // Paket Dyeing: die Leine nebenan bekommt ihren Pfosten wieder
        RemoveStudioPartner(pos, removed); // Paket Writing: Kamera, Presse, Rahmen
        if (!Doors.IsDoor(removed)) return;
        var other = pos.Offset(0, Doors.PartnerOffset(removed), 0);
        if (!Doors.IsDoor(_world.GetBlock(other))) return;
        _world.SetByPlayer(other, BlockIds.Air);
        BroadcastBlock(other, BlockIds.Air);
    }

    /// <summary>Tür setzen: braucht zwei freie Blöcke übereinander, das Türblatt kommt auf die Seite, von der man schaut (<see cref="Doors.Box"/>).</summary>
    private bool PlaceDoor(PlayerSession s, BlockPos pos, byte slot)
    {
        ushort id = s.Inventory[slot].Id;
        var top = pos.Offset(0, 1, 0);
        int facing = Doors.FacingFromYaw(s.Yaw);
        id = SliderFor(pos, id, facing); // Paket Garden: zwei Schiebetüren nebeneinander gehen auseinander
        ushort lower = Doors.Make(id, facing, false, false), upper = Doors.Make(id, facing, false, true);
        if (!WorldConstants.IsInsideHeight(top.Y) || !BlockRegistry.GivesWay(_world.GetBlock(top))
            || !Chiseled.Supports(_world, pos.Offset(0, -1, 0)) || InLeaf(pos, lower) || InLeaf(top, upper))
            return false;
        s.Inventory.TakeOne(slot);
        _world.SetByPlayer(pos, lower);
        BroadcastBlock(pos, lower);
        _world.SetByPlayer(top, upper);
        BroadcastBlock(top, upper);
        PairSlider(pos);
        return true;
    }

    /// <summary>Tür von Hand benutzen; die einfache Tür fällt dabei manchmal aus den Angeln (Vintage Story, 8 %).</summary>
    private void UseDoor(PlayerSession s, BlockPos pos, ushort id)
    {
        if (Doors.Base(id) != BlockIds.CrudeDoor || _rng.NextDouble() >= _crudeFallChance)
        {
            ToggleDoor(pos, id);
            DoorByHand(pos, !Doors.IsOpen(id)); // der Türantrieb lässt sie vorerst so
            return;
        }
        _world.SetByPlayer(pos, BlockIds.Air);
        BroadcastBlock(pos, BlockIds.Air);
        EmitSound(Sound.BreakWood, pos.Center);
        RemoveDoorPartner(pos, id);
        DropFromBlock(Doors.IsUpper(id) ? pos.Offset(0, -1, 0) : pos, new ItemStack(BlockIds.CrudeDoor, 1));
        s.Conn.Send(new ChatMsg(ChatKind.Reply, "Die einfache Tür ist aus den Angeln gefallen."));
    }

    /// <summary>Stünde ein Spieler im Blatt dieser Türhälfte?</summary>
    private bool InLeaf(BlockPos pos, ushort door) => _players.Values.Any(p => !Spectating(p) && Doors.LeafTouches(door, pos, p.Position));

    private double _crudeFallChance = Doors.CrudeFallChance;

    /// <summary>Für Tests: wie oft die einfache Tür aus den Angeln fällt (0 = nie, 1 = immer).</summary>
    public void SetCrudeDoorFallChanceForTest(double chance) => RunOnTick(() => _crudeFallChance = chance);

    /// <summary>Rechtsklick auf eine Tür: beide Hälften gehen auf oder zu.</summary>
    private void ToggleDoor(BlockPos pos, ushort id, bool alone = false)
    {
        bool open = !Doors.IsOpen(id);
        var other = pos.Offset(0, Doors.PartnerOffset(id), 0);
        ushort otherId = _world.GetBlock(other);
        ushort now = Doors.Make(Doors.Base(id), Doors.Facing(id), open, Doors.IsUpper(id));
        if (!open && (InLeaf(pos, now) || InLeaf(other, now))) return; // niemanden einklemmen; wer hinter dem Blatt steht, ist nicht im Weg
        _world.SetByPlayer(pos, now);
        BroadcastBlock(pos, now);
        bool iron = Doors.Base(id) is BlockIds.IronDoor or Content.JoineryIds.BarDoor or FurnishIds.WindowDoor or GardenIds.SteelGlassDoor;
        if (GardenIds.IsSlider(id)) { if (!alone) EmitSound(Sound.GateRattle, pos.Center, 0.55f, open ? 1.35f : 1.2f); } // Rollen in der Schiene
        else EmitSound(iron ? open ? Sound.IronDoorOpen : Sound.IronDoorClose : open ? Sound.DoorOpen : Sound.DoorClose, pos.Center);
        if (Doors.IsDoor(otherId))
        {
            ushort otherNow = Doors.Make(Doors.Base(otherId), Doors.Facing(otherId), open, Doors.IsUpper(otherId));
            _world.SetByPlayer(other, otherNow);
            BroadcastBlock(other, otherNow);
        }
        if (!alone && SliderPartner(pos, now) is { } beside && Doors.IsOpen(_world.GetBlock(beside)) != open) ToggleDoor(beside, _world.GetBlock(beside), alone: true); // Paket Garden
    }

    /// <summary>
    /// Lagerbrett, Lagerzugang oder Lagermelder an die Seite einer Lagerleitung setzen: die Leitung wird zur Leitung mit diesem Teil
    /// (<see cref="StorageParts"/>).
    /// </summary>
    private void HandleAttach(PlayerSession s, BlockPos pos, int face, byte slot)
    {
        ushort current = _world.GetBlock(pos);
        var stack = slot < Inventory.FirstContent ? s.Inventory[slot] : ItemStack.Empty;
        if (s.Dead || !StorageParts.Attachable(stack.Id) || face is < 0 or > 5 || current != BlockIds.StoragePipe || !InReach(s, pos))
        {
            s.Conn.Send(new BlockChangedMsg(pos, current));
            SendInventory(s);
            return;
        }
        s.Inventory.TakeOne(slot);
        ushort now = StorageParts.MakeFor(stack.Id, face);
        _world.SetByPlayer(pos, now);
        BroadcastBlock(pos, now);
        EmitSound(Sound.PlaceWood, pos.Center);
        SendInventory(s);
    }

    private void HandlePlace(PlayerSession s, BlockPos pos, byte slot, byte face, PlaceSpot spot)
    {
        if (KeptOffClaims(s, pos, () => HandlePlace(s, pos, slot, face, spot))) return; // Content/Protection
        ushort current = _world.GetBlock(pos);
        s.UseSpot = spot;
        if (slot < Inventory.FirstContent && SurfaceOver(pos, s.Inventory[slot].Id) is { } surface)
        {
            s.Conn.Send(new BlockChangedMsg(pos, current));
            (pos, current) = (surface, BlockIds.Air);
        }
        if (PlaceRailingInto(s, pos, current, slot, face, spot)) return; // Paket Homeware: noch eine Seite Geländer
        if (PlaceInto(s, pos, current, slot, face, spot)) return; // zweiter Halbblock in denselben Block (GameServer.Shapes.cs)
        if (current == BlockIds.Construct)
        {
            FillConstruct(s, pos, slot);
            return;
        }
        bool ok = !s.Dead && slot < Inventory.FirstContent && WorldConstants.IsInsideHeight(pos.Y) && _world.HasChunk(pos.Chunk)
                  && BlockRegistry.GivesWay(current) && InReach(s, pos) && (HasNeighbor(pos) || FloatsHere(s.Inventory[slot].Id, pos) || Waterlife.IsAfloat(s.Inventory[slot].Id) || Nature.Swims(s.Inventory[slot].Id));

        var stack = ok ? s.Inventory[slot] : ItemStack.Empty;
        ok = ok && !stack.IsEmpty && BlockRegistry.Exists(stack.Id) && BlockRegistry.Get(stack.Id).Render != RenderKind.Invisible;
        ok = ok && !ElevatorIn(pos) && !SpanIn(pos); // nichts in die Plattform eines Aufzugs, eine Brücke oder eine Klappe hinein
        ok = ok && (Shapes.Is(stack.Id) || Bulk.FindsPlace(stack.Id) || Fences.IsPart(stack.Id) || !SomeoneIn(pos, MachineFacings.Placed(stack.Id, Doors.FacingFromYaw(s.Yaw)))); // Treppe, Halbblock: PlaceShape; Lampen suchen erst ihren Platz
        // In einem Zaun steht niemand, auch nicht in dem Feld, das ein Zaun daneben jetzt bekommt
        ushort asPlaced = ok && Gates.IsFenceGate(stack.Id) ? Gates.Place(_world, pos, stack.Id, Doors.FacingFromYaw(s.Yaw), face) : stack.Id;
        ok = ok && !_players.Values.Any(p => !Spectating(p) && Fences.WouldTouch(_world, pos, asPlaced, p.Position));
        // Die Destille steht auf der Feuerstelle (die kein voller Block ist) und nur dort
        bool still = ok && (stack.Id == BlockIds.Still || Larder.IsSaltPan(stack.Id) || DyeingIds.IsKettle(stack.Id) || PreserveIds.IsKettle(stack.Id)); // ebenso Siedepfanne und Einkochkessel und der Färbekessel
        bool light = ok && (stack.Id is BlockIds.Torch or BlockIds.TorchUnlit || Lamps.IsOil(stack.Id) || Lamps.Is(stack.Id) || TorchHolders.Is(stack.Id)); // sucht sich Boden, Wand oder Decke
        ok = ok && (still || light || FloatsHere(stack.Id, pos) || Content.TimberworkPack.IsBanner(stack.Id) || HomeIds.IsRailing(stack.Id) || HouseIds.Is(stack.Id) || !BlockRegistry.Get(stack.Id).NeedsSupport || Chiseled.Supports(_world, pos.Offset(0, -1, 0)) || Waterlife.Is(stack.Id) || Waterlife.IsAfloat(stack.Id) || Nature.Swims(stack.Id) || Rails.Is(stack.Id) && Rails.Carries(_world, pos.Offset(0, -1, 0)));
        ok = ok && (!DyeItems.IsPicked(stack.Id) && !Content.WildFlowers.Is(stack.Id) && !SinkPlants.Is(stack.Id) || Soil.CanPlant(_world.GetBlock(pos.Offset(0, -1, 0)))); // gepflückte Blumen wachsen nur auf Erde und Gras
        ok = ok && (!TreeSeeds.IsSapling(stack.Id) || Soil.CanPlant(_world.GetBlock(pos.Offset(0, -1, 0)))); // Setzlinge ebenso
        ok = ok && (stack.Id != Content.FloraIds.Papyrus || !BlockRegistry.IsLiquid(current)); // Paket Flora: im Wasser stünde er in einem trockenen Loch
        if (ok && still && !StillStand.Carries(stack.Id, _world.GetBlock(pos.Offset(0, -1, 0))))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, stack.Id == BlockIds.Still ? "Die Destille gehört auf eine Feuerstelle oder einen Kochherd."
                : DyeingIds.IsKettle(stack.Id) ? "Der Färbekessel gehört auf eine Feuerstelle oder einen Kochherd."
                : PreserveIds.IsKettle(stack.Id) ? "Der Kessel gehört auf eine Feuerstelle oder einen Kochherd."
                : $"Die {ContainerRules.Title(ContainerRules.KindOf(stack.Id))} gehört auf eine Feuerstelle."));
            ok = false;
        }
        if (ok && (BlockRegistry.IsSolid(stack.Id) || Doors.IsDoor(stack.Id) || Sleeping.Of(stack.Id) is not null) && BandHeadroomRefusal(pos) is { } noRoom)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, noRoom)); // Stufe 4: über einer Förderband-Schräge bleibt der Raum für den Fahrenden frei
            ok = false;
        }
        if (!ok)
        {
            s.Conn.Send(new BlockChangedMsg(pos, current));
            SendInventory(s);
            return;
        }

        if (StorageParts.Attachable(stack.Id)) // Lagerbrett, Lagerzugang, Lagermelder kommen an eine Leitung (HandleAttach), nicht als eigener Block
        {
            s.Conn.Send(new BlockChangedMsg(pos, current));
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{BlockRegistry.Get(stack.Id).Name} kommt an die Seite einer Lagerleitung."));
            SendInventory(s);
            return;
        }
        if (Doors.IsDoor(stack.Id))
        {
            if (PlaceDoor(s, pos, slot)) EmitPlaced(pos, stack.Id);
            else s.Conn.Send(new BlockChangedMsg(pos, current));
            SendInventory(s);
            return;
        }
        if (BigGates.Is(stack.Id))
        {
            if (PlaceBigGate(s, pos, slot) is { } noGate)
            {
                s.Conn.Send(new BlockChangedMsg(pos, current));
                s.Conn.Send(new ChatMsg(ChatKind.Reply, noGate));
            }
            SendInventory(s);
            return;
        }
        if (Gates.Is(stack.Id))
        {
            if (PlaceGate(s, pos, slot, face) is { } why)
            {
                s.Conn.Send(new BlockChangedMsg(pos, current));
                s.Conn.Send(new ChatMsg(ChatKind.Reply, why));
            }
            SendInventory(s);
            return;
        }
        if (ArmorStands.Is(stack.Id))
        {
            if (PlaceArmorStand(s, pos, slot)) EmitPlaced(pos, stack.Id);
            else
            {
                s.Conn.Send(new BlockChangedMsg(pos, current));
                s.Conn.Send(new ChatMsg(ChatKind.Reply, "Der Rüstungsständer braucht zwei freie Blöcke übereinander."));
            }
            SendInventory(s);
            return;
        }
        // Die Hängematte sucht sich selbst zwei Wände
        if (Sleeping.Of(stack.Id) is { Hanging: true })
        {
            if (PlaceHammock(s, pos, slot)) EmitPlaced(pos, stack.Id);
            else
            {
                s.Conn.Send(new BlockChangedMsg(pos, current));
                s.Conn.Send(new ChatMsg(ChatKind.Reply, "Eine Hängematte braucht zwei freie Blöcke zwischen zwei festen Wänden, höchstens drei Blöcke über Boden oder Wasser."));
            }
            SendInventory(s);
            return;
        }
        // Bett und Schlafsack sind zwei Blöcke lang: das Kopfteil kommt in Blickrichtung dahinter und braucht ebenso Platz und festen Grund
        if (Sleeping.Of(stack.Id) is { HeadFirst: not 0 } sleeper && !CanPlaceBedHead(pos, Doors.FacingFromYaw(s.Yaw), sleeper.OtherLevel != 0, stack.Id))
        {
            var (bx, bz) = Facings.Dir(Doors.FacingFromYaw(s.Yaw));
            s.Conn.Send(new BlockChangedMsg(pos, current));
            s.Conn.Send(new ChatMsg(ChatKind.Reply, BandHeadroomRefusal(pos.Offset(bx, 0, bz))
                ?? (sleeper.OtherLevel != 0 ? "Ein Stockbett braucht zwei freie Blöcke hintereinander auf festem Grund, und darüber auch." : "Das braucht zwei freie Blöcke hintereinander auf festem Grund.")));
            SendInventory(s);
            return;
        }
        // Leitern kommen an eine Wand oder an die Leiter darunter bzw. darüber
        int? rungFacing = null;
        if (Ladders.Is(stack.Id))
        {
            rungFacing = LadderFacingFor(pos, Ladders.KindOf(stack.Id), Doors.FacingFromYaw(s.Yaw));
            if (rungFacing is null)
            {
                s.Conn.Send(new BlockChangedMsg(pos, current));
                s.Conn.Send(new ChatMsg(ChatKind.Reply, LadderRefusal(Ladders.KindOf(stack.Id))));
                SendInventory(s);
                return;
            }
        }
        // Fackeln und Lampen: an die angeklickte Seite, sonst auf den Boden, an eine Wand oder an die Decke
        ushort? lit = null;
        if (light)
        {
            lit = LightPlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), face);
            if (lit is null)
            {
                s.Conn.Send(new BlockChangedMsg(pos, current));
                s.Conn.Send(new ChatMsg(ChatKind.Reply, Lamps.Refusal(stack.Id)));
                SendInventory(s);
                return;
            }
        }
        // Kabel, Schalter, Türantrieb und elektrische Lampen: an die angeklickte Fläche, sonst wo Halt ist
        if (Meadow.PlacesItself(stack.Id) || DyeingIds.PlacesItself(stack.Id) || RelicIds.PlacesItself(stack.Id) || PipeIds.IsPost(stack.Id) || HouseIds.Is(stack.Id) || Electrics.Is(stack.Id) || Modern.Is(stack.Id) || Built.Is(stack.Id) || Stowage.PlacesItself(stack.Id) || FurnishIds.PlacesItself(stack.Id) || HomeIds.PlacesItself(stack.Id) || Cabinets.Is(stack.Id) || GardenIds.PlacesItself(stack.Id) || TrophyIds.IsMount(stack.Id) || Content.Wool.WoolIds.Is(stack.Id) || TimberworkPack.Places(stack.Id) || LeadedGlass.Is(stack.Id) || EpochWindows.Is(stack.Id) || Content.FloraIds.IsWildVine(stack.Id) || Nature.PlacesItself(stack.Id) || SteelIds.PlacesItself(stack.Id) || LeisureIds.PlacesItself(stack.Id) || KilnIds.IsWorks(stack.Id) || MusicIds.Is(stack.Id) || PantryIds.Is(stack.Id) || StudioIds.Is(stack.Id) || SkyIds.IsStarMap(stack.Id) || GameIds.Is(stack.Id))
        {
            string refusal;
            lit = HouseIds.Is(stack.Id) ? HousePlaceFor(s, pos, stack.Id, face, out refusal) // Paket House
                : StudioIds.Is(stack.Id) ? StudioPlaceFor(s, pos, stack.Id, face, out refusal) // Paket Writing: Kamera, Presse, Rahmen
                : Content.Wool.WoolIds.Is(stack.Id) ? WoolPlaceFor(s, pos, stack.Id, out refusal) // Paket Wool
                : TimberworkPack.Places(stack.Id) ? TimberPlaceFor(s, pos, stack.Id, face, out refusal) // Paket Timberwork
                : LeadedGlass.Is(stack.Id) ? LeadedPlaceFor(s, pos, stack.Id, face, out refusal)
                : EpochWindows.Is(stack.Id) ? WindowPlaceFor(s, pos, stack.Id, out refusal) // Paket Handcraft: Fenster je Epoche
                : Content.FloraIds.IsWildVine(stack.Id) ? VinePlaceFor(pos, Doors.FacingFromYaw(s.Yaw), face, out refusal) // Paket Flora
                : Meadow.PlacesItself(stack.Id) ? MeadowPlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), out refusal)
                : Nature.PlacesItself(stack.Id) ? NaturePlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), out refusal)
                : Stowage.PlacesItself(stack.Id) ? StowagePlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), face, out refusal) // Paket Chests
                : FurnishIds.PlacesItself(stack.Id) ? FurnishPlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), face, out refusal) // Paket Furnish
                : HomeIds.PlacesItself(stack.Id) ? HomePlaceFor(s, pos, stack.Id, face, out refusal) // Paket Homeware
                : Cabinets.Is(stack.Id) ? CabinetPlaceFor(s, pos, stack.Id, face, out refusal) // Paket Handcraft
                : GardenIds.PlacesItself(stack.Id) ? GardenPlaceFor(s, pos, stack.Id, face, out refusal) // Paket Garden
                : SteelIds.PlacesItself(stack.Id) ? SteelPlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), out refusal) // Paket Steel
                : LeisureIds.PlacesItself(stack.Id) ? LeisurePlaceFor(s, pos, stack.Id, face, out refusal) // Paket Leisure
                : KilnIds.IsWorks(stack.Id) ? KilnPlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), out refusal) // Paket Kiln
                : MusicIds.Is(stack.Id) ? MusicPlaceFor(s, pos, stack.Id, out refusal) // Paket Music
                : PantryIds.Is(stack.Id) ? PantryPlaceFor(s, pos, stack.Id, out refusal) // Paket Pantry
                : GameIds.Is(stack.Id) ? GamePlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), out refusal) // Paket Games
                : DyeingIds.PlacesItself(stack.Id) ? DyeingPlaceFor(s, pos, stack.Id, out refusal) // Paket Dyeing
                : PipeIds.IsPost(stack.Id) ? PipePlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), face, out refusal) // Paket Pipeline
                : SkyIds.IsStarMap(stack.Id) ? StarMapPlaceFor(pos, Doors.FacingFromYaw(s.Yaw), face, out refusal) // Paket Weather
                : TrophyIds.IsMount(stack.Id) ? TrophyPlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), face, out refusal) // Paket Deko
                : RelicIds.PlacesItself(stack.Id) ? RelicPlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), face, out refusal) // Paket Relics
                : Shapes.Is(stack.Id) ? PlaceShape(s, pos, stack.Id, Doors.FacingFromYaw(s.Yaw), face, spot, out refusal)
                : Roofs.Is(stack.Id) ? PlaceRoof(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), face, spot, out refusal)
                : Modern.Is(stack.Id) ? ModernPlaceFor(s, pos, stack.Id, Doors.FacingFromYaw(s.Yaw), face, out refusal)
                : ElectricPlaceFor(pos, stack.Id, Doors.FacingFromYaw(s.Yaw), face, out refusal);
            if (lit is null)
            {
                s.Conn.Send(new BlockChangedMsg(pos, current));
                if (refusal.Length > 0) s.Conn.Send(new ChatMsg(ChatKind.Reply, refusal));
                SendInventory(s);
                return;
            }
        }
        if (lit is { } stands && !Shapes.Is(stands) && SomeoneIn(pos, stands)) // eine stehende Lampe oder ein Schild auf dem Pfosten hält auf, an der Wand nicht
        {
            s.Conn.Send(new BlockChangedMsg(pos, current));
            SendInventory(s);
            return;
        }
        if (rungFacing is { } side && SomeoneIn(pos, Ladders.MakeFrom(stack.Id, side)))
        {
            s.Conn.Send(new BlockChangedMsg(pos, current));
            SendInventory(s);
            return;
        }
        if (ClutterCrowded(s, pos, stack.Id, face)) // große Stücke brauchen auch nebenan Platz (GameServer.Clutter.cs)
        {
            s.Conn.Send(new BlockChangedMsg(pos, current));
            SendInventory(s);
            return;
        }
        ushort id = s.Inventory.TakeOne(slot);
        _placingWood = stack.Extra; // Beuten merken sich ihre Holzart (GameServer.Hives.cs)
        if (lit is { } placed) id = placed;
        id = MoreCrystals.Placed(id, face == 3); // Kristalle hängen an der Decke
        id = Nature.HayPlaced(TrophyIds.HayPlaced(id, face), face); // Paket Deko: Heuballen an eine Seite gesetzt liegen, altes Heu ebenso
        id = LaidLogs.CanLay(id) ? LaidLogs.Laid(id, LaidLogs.AxisFor(face, s.Sneaking, s.Yaw)) : MoreWoods.CanLay(id) ? MoreWoods.Placed(id, LaidLogs.AxisFor(face, s.Sneaking, s.Yaw)) : Trees.Placed(id); // gesetzte Stämme gehören zu keinem Baum, mit Umschalt liegen sie
        if (CarvedLogs.Is(id)) id = (ushort)(id + LaidLogs.AxisFor(face, s.Sneaking, s.Yaw)); // geschnitzte Stämme ebenso
        if (Facings.Has(id) && !DyeingIds.PlacesItself(id) && !RelicIds.PlacesItself(id) && !PipeIds.IsPost(id) && !Electrics.NeedsHold(id) && !Modern.Is(id) && !Stowage.PlacesItself(id) && !FurnishIds.PlacesItself(id) && !HomeIds.PlacesItself(id) && !Cabinets.Is(id) && !HouseIds.Is(id) && !GardenIds.PlacesItself(id) && !Content.Wool.WoolIds.Is(id) && !StudioIds.Is(id) && !SteelIds.PlacesItself(id) && !LeisureIds.PlacesItself(id) && !KilnIds.IsWorks(id) && !MusicIds.Is(id) && !PantryIds.Is(id) && !GameIds.Is(id) && !SkyIds.IsStarMap(id) && !TrophyIds.IsMount(id) && !Content.FloraIds.IsWildVine(id)) id = Facings.Make(Facings.Base(id), Doors.FacingFromYaw(s.Yaw)); // zeigt vom Spieler weg
        if (Clutter.Is(id)) id = ClutterPlaced(s, id, face); // Ruinen-Zierat für die Wand: mit dem Rücken an die angeklickte Seite
        if (Electrics.HasShaft(id)) id = Electrics.PlaceShaft(_world, pos, id, Doors.FacingFromYaw(s.Yaw)); // Welle zu Rad, Achse oder Dampfmaschine
        if (PowerNet.BackDriven(id)) id = PowerNet.MachineFor(_world, pos, Facings.Base(id), Doors.FacingFromYaw(s.Yaw)); // Rückseite zur Achse
        if (PowerNet.IsHammer(id)) id = PowerNet.HammerFor(_world, pos, Doors.FacingFromYaw(s.Yaw)); // Teil 4: Kopf zum Amboss
        if (Facings.Base(id) == BlockIds.Pump) id = WaterNet.PumpFor(_world, pos, Doors.FacingFromYaw(s.Yaw)); // Schritt 6, Teil 4: Auslauf zum Rohr
        if (Metalwork.IsBellows(id)) id = PowerNet.BellowsFor(_world, pos, Doors.FacingFromYaw(s.Yaw), Facings.Base(id)); // Teil 5: Düse zum Feuer
        if (Anvils.Is(id)) id = Anvils.Rotated(id, Doors.FacingFromYaw(s.Yaw)); // Amboss quer zum Blick, Horn nach rechts
        if (Rotors.Is(id)) // Achse in Blickrichtung; vom kleinen Wasserrad steht erst die Nabe (Vintage Story)
            id = Rotors.Make(Rotors.State(id) with { Axis = Rotors.AxisFromFacing(Doors.FacingFromYaw(s.Yaw)), Level = id == BlockIds.WaterWheel ? 1 : Rotors.State(id).Level });
        if (PowerNet.IsAxle(id)) id = PowerNet.AxleFor(s.Yaw, s.Pitch); // Achse liegt in Blickrichtung, steil nach oben oder unten senkrecht
        if (PowerNet.IsGear(id)) id = PowerNet.GearFor(_world, pos, s.Yaw, s.Pitch); // Winkelgetriebe greift in die Nachbarn
        if (ToolItems.IsWheel(id)) id = ToolItems.WheelFor(s.Yaw); // Paket Tools: Schleifrad, Welle in Blickrichtung
        if (PowerNet.IsBrake(id)) id = PowerNet.Brake(PowerNet.FlatAxis(s.Yaw), false); // Bremse und Übertragung liegen in Blickrichtung
        if (PowerNet.IsTransmission(id)) id = PowerNet.TransmissionFor(_world, pos, PowerNet.Transmission(PowerNet.FlatAxis(s.Yaw), false));
        if (Paths.IsWood(id)) id = Paths.Turned(id, Doors.FacingFromYaw(s.Yaw)); // Paket Weather: die Bohlen quer zum Blick
        if (rungFacing is { } wall) id = Ladders.MakeFrom(id, wall);
        // Paket Flora: gesetzt ist Papyrus erst der Wurzelstock. Gleich ausgewachsen gäbe Setzen, Schneiden, Ausgraben endlos Halme
        if (id == Content.FloraIds.Papyrus) id = Content.FloraIds.PapyrusCut;
        _world.SetByPlayer(pos, id);
        RememberBeam(pos, id); // für die Brechstange
        BroadcastBlock(pos, id);
        EmitPlaced(pos, id);
        PlaceBedHead(pos, id);
        PlaceLampTop(pos, id);
        PlaceElectricLampTop(pos, id);
        RaisePole(pos, id);
        ModernPlaced(s, pos, id);
        SteelPlaced(pos, id); // Paket Steel
        KilnPlaced(pos, id); // Paket Kiln
        PipePlaced(pos, id); // Paket Pipeline
        MusicPlaced(pos, id); // Paket Music
        LeisurePlaced(pos, id); // Paket Leisure
        PantryPlaced(pos, id, stack); // Paket Pantry
        DyeingPlaced(pos, id); // Paket Dyeing
        StowageLabel(pos, stack); // Paket Chests: die Kiste behält ihr Schild
        BellowsPlaced(pos, stack); // GameServer.Bellows.cs
        if (Meadow.IsFreshBundle(id)) StartBlockTimer(pos, id, BundleHours(pos));
        else if (TimerHours(id) is var hours and > 0) StartBlockTimer(pos, id, hours); // Fackel brennt 48 Spielstunden, Setzling wächst in 14 ± 4 Tagen
        SendInventory(s);
    }

    /// <summary>Steht jemand dort, wo dieser Block hinsoll, und hielte er ihn auf?</summary>
    private bool SomeoneIn(BlockPos pos, ushort id) => _players.Values.Any(p => !Spectating(p) && PlayerBody.InWayOf(p.Position, pos, id));

    /// <summary>Blöcke können nur an andere Blöcke angesetzt werden (auch an Leitungen, Truhen, Öfen), nicht frei in die Luft.</summary>
    private bool HasNeighbor(BlockPos p)
    {
        ReadOnlySpan<(int, int, int)> dirs = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
        foreach (var (dx, dy, dz) in dirs)
        {
            ushort n = _world.GetBlock(p.X + dx, p.Y + dy, p.Z + dz);
            if (n != BlockIds.Air && !BlockRegistry.Get(n).Replaceable && !BlockRegistry.IsLiquid(n)) return true;
        }
        return false;
    }

    private void BroadcastBlock(BlockPos pos, ushort id)
    {
        SpansBlockChanged(pos, id); // Brücken, Seilbahnen, Wurfhaken
        ForgetHolderTimer(pos, id);
        ProtectionBlockChanged(pos, id); // weg ist weg, auch die Verstärkung
        ScheduleWater(pos);
        ForgetSoil(pos, id);
        ForgetUnderSnow(pos, id); // Paket Weather
        BushChanged(pos, id);
        OrchardChanged(pos, id);
        PantryChanged(pos, id); // Paket Pantry: Kaffee, Rohr, Kakao
        MyceliumBlockChanged(pos, id);
        TrackActive(pos, id);
        ClimateBlockChanged(pos, id);
        RadioBlockChanged(id);
        CheckWires(pos, id);
        HomeBlockChanged(pos, id); // Paket Homeware: Seile, Bildteppiche
        HandcraftBlockChanged(pos, id); // Paket Handcraft: freie Stützbalken
        HouseBlockChanged(pos, id); // Paket House: laufendes Wasser, Halt
        FishesBlockChanged(pos, id);
        if (id == BlockIds.Henbox || MachineFacings.Base(id) == BlockIds.Trough || FurnishIds.IsLargeTrough(id) && !FurnishIds.IsTroughRight(id)) ContainerAt(pos); // Hühner suchen Nest und Trog unter den Behältern
        if (Bees.IsSkep(id)) ContainerAt(pos); // Getränke, Teil 5: der Korb wird getaktet, sobald er steht
        if (_catchingUp) _lateBlocks.Add(pos); // gemeldet wird, was am Ende des Takts dasteht
        else if (!_quietBuild) SendBlock(pos, id); // Bauwerkzeuge schicken den ganzen Chunk (Content/Modes/BuildTools)
        if (Mechanics.IsMechanical(id)) ResnapGears(pos);
        if (PowerNet.IsClutch(id) || id == BlockIds.Air) UpdateTransmissions(pos);
        QueueLadderChecks(pos);
        if (!_quietBuild) QueueFallChecks(pos, id); // Sand und Kies (GameServer.Falling.cs)
        ScheduleLava(pos); // Content/Modes
        TrackRod(pos, id);
    }

    private void SendBlock(BlockPos pos, ushort id)
    {
        var msg = new BlockChangedMsg(pos, id);
        var cp = pos.Chunk;
        foreach (var p in _players.Values)
        {
            if (p.Sent.Contains(cp)) p.Conn.Send(msg);
        }
    }

    private void Broadcast(ChatKind kind, string text)
    {
        var msg = new ChatMsg(kind, text);
        foreach (var p in _players.Values) p.Conn.Send(msg);
    }

    // ---------------- Chat und Befehle ----------------

    private void HandleChat(PlayerSession s, string text)
    {
        if (text.Length == 0) return;
        if (text.StartsWith('/'))
        {
            string reply = Command(s, s.IsAdmin, text[1..]);
            if (reply.Length > 0) s.Conn.Send(new ChatMsg(ChatKind.Reply, reply));
            return;
        }
        Write($"<{s.Name}> {text}");
        Broadcast(ChatKind.Player, $"<{s.Name}> {text}");
    }

    /// <summary>Führt einen Befehl aus. <paramref name="sender"/> ist null, wenn er von der Konsole kommt.</summary>
    private string Command(PlayerSession? sender, bool admin, string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "";
        string cmd = parts[0].ToLowerInvariant();
        if (IsProtectionCommand(cmd)) return ProtectionCommand(sender, parts, line);
        if (IsTogetherCommand(cmd)) return TogetherCommand(sender, cmd, line); // GameServer.Together.cs
        switch (cmd)
        {
            case "hilfe":
            case "help":
                sender?.Conn.Send(new ChatMsg(ChatKind.Reply, ProtectionHelp));
                return admin
                    ? "Befehle: /wer, /zeit, /zeit <Stunde> oder /zeit tag|mittag|abend|nacht, /gib <Ding> [Anzahl] [Spieler], /heilen [Spieler], /satt [Wert] [Spieler], /schaden <Menge> [Spieler], /tier <Art> [Anzahl], /tp <x> <y> <z> [Spieler], /regel [Name] [Stufe], /leben [Zahl] [Spieler], /karte an|aus oder /karte farbig|pergament, /feuer an|aus, /sag <Text>, /gamemode kreativ|überleben|zuschauen [Spieler], /bau"
                    : "Befehle: /wer, /zeit, /temperatur, /regel [Name], /leben, /karte, /feuer, /rezepte";
            case "gamemode":
            case "gm":
            case "spielmodus":
                return ModeCommand(sender, admin, parts); // Content/Modes/GameServer.Modes.cs
            case "bau":
            case "we":
                return BuildCommand(sender, parts); // Content/Modes/BuildTools
            case "wer":
            case "list":
                return _players.Count == 0 ? "Niemand ist da." : $"{_players.Count} Spieler: {string.Join(", ", _players.Values.Select(p => p.Name))}";
            case "zeit":
            case "time":
            {
                if (parts.Length == 1 && _info.Settings.Tides) return TimeAndTide(); // Content/Weather/GameServer.Tides.cs
                if (parts.Length == 1)
                    return $"{_calendar.DayOfMonth}. {_calendar.MonthName}, Jahr {_calendar.Year}, {_calendar.ClockText} Uhr ({GameCalendar.SeasonName(_calendar.Season)})";
                if (!admin) return "Dazu fehlen dir die Rechte.";
                double hour = ParseHour(parts[1]);
                if (hour < 0) return "Uhrzeit 0 bis 23 oder tag, mittag, abend, nacht.";
                SetTimeOfDay(hour);
                return $"Es ist jetzt {_calendar.ClockText} Uhr.";
            }
            case "wetter":
            case "weather":
                if (!admin) return "Dazu fehlen dir die Rechte.";
                return WeatherCommand(parts);
            case "regel":
            case "regeln":
            case "rule":
            case "rules":
                return RuleCommand(admin, parts);
            case "leben":
            case "lives":
                return LivesCommand(sender, admin, parts);
            case "karte":
            case "map":
                return MapCommand(admin, parts);
            case "feuer":
            case "fire":
                return FireCommand(admin, parts);
            case "monat":
            case "month":
            {
                // Grafik-Plan, Teil 4: zum Ansehen der Jahreszeiten; springt vorwärts auf den Ersten des Monats, Uhrzeit bleibt
                if (!admin) return "Dazu fehlen dir die Rechte.";
                if (parts.Length < 2 || !int.TryParse(parts[1], out int month) || month is < 1 or > 12) return "So geht es: /monat 1 bis 12";
                double hourPart = _calendar.TotalDays - System.Math.Floor(_calendar.TotalDays);
                int target = (month - 1) * _calendar.DaysPerMonth;
                int day = _calendar.Day - _calendar.DayOfYear + target;
                if (day <= _calendar.Day) day += _calendar.DaysPerYear;
                _calendar.TotalDays = day + hourPart;
                TotalDays = _calendar.TotalDays;
                var time = new TimeMsg(_calendar.TotalDays, (float)_pace);
                foreach (var p in _players.Values) p.Conn.Send(time);
                return $"Es ist jetzt der {_calendar.DayOfMonth}. {_calendar.MonthName}.";
            }
            case "gib":
            case "give":
            {
                if (!admin) return "Dazu fehlen dir die Rechte.";
                if (parts.Length < 2) return "So geht es: /gib <Ding> [Anzahl] [Spieler]";
                var def = ItemRegistry.Find(parts[1], parts[0].Equals("give", StringComparison.OrdinalIgnoreCase));
                if (def is null) return $"„{parts[1]}“ kenne ich nicht.";
                int count = parts.Length > 2 && int.TryParse(parts[2], out int c) ? System.Math.Clamp(c, 1, 64 * 9) : 1;
                var target = parts.Length > 3
                    ? _players.Values.FirstOrDefault(p => p.Name.Equals(parts[3], StringComparison.OrdinalIgnoreCase))
                    : sender;
                if (target is null)
                    return parts.Length > 3 ? $"{parts[3]} ist nicht da." : "Wem? An der Konsole so: gib <Ding> <Anzahl> <Spieler>";
                int rest = target.Inventory.Add(def.Id, count);
                SendInventory(target);
                Write($"{target.Name} bekommt {count - rest} × {def.Name}.");
                return rest == 0 ? $"{target.Name} bekommt {count} × {def.Name}." : $"{target.Name} bekommt {count - rest} × {def.Name}, mehr passt nicht.";
            }
            case "heilen":
            case "heal":
            {
                if (!admin) return "Dazu fehlen dir die Rechte.";
                var target = parts.Length > 1 ? FindPlayer(parts[1]) : sender;
                if (target is null) return "Wen?";
                if (target.Dead) return $"{target.Name} ist tot.";
                target.Vitals.Health = target.Vitals.MaxHealth;
                target.Vitals.Air = target.Vitals.MaxAir;
                SendStats(target);
                return $"{target.Name} ist geheilt.";
            }
            case "satt":
            case "feed":
            {
                if (!admin) return "Dazu fehlen dir die Rechte.";
                float value = Vitals.MaxSatiety;
                int next = 1;
                if (parts.Length > 1 && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                {
                    value = System.Math.Clamp(v, 0, Vitals.MaxSatiety);
                    next = 2;
                }
                var target = parts.Length > next ? FindPlayer(parts[next]) : sender;
                if (target is null) return "Wen?";
                target.Vitals.Satiety = value;
                SendStats(target);
                return $"Sättigung von {target.Name}: {value:0}.";
            }
            case "schaden":
            case "damage":
            {
                if (!admin) return "Dazu fehlen dir die Rechte.";
                if (parts.Length < 2 || !float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float amount))
                    return "So geht es: /schaden <Menge> [Spieler]";
                var target = parts.Length > 2 ? FindPlayer(parts[2]) : sender;
                if (target is null) return "Wen?";
                HurtPlayer(target, amount, DamageCause.Command);
                return "";
            }
            case "tp":
            {
                if (!admin) return "Dazu fehlen dir die Rechte.";
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                if (parts.Length < 4
                    || !double.TryParse(parts[1], System.Globalization.NumberStyles.Float, inv, out double x)
                    || !double.TryParse(parts[2], System.Globalization.NumberStyles.Float, inv, out double y)
                    || !double.TryParse(parts[3], System.Globalization.NumberStyles.Float, inv, out double z))
                    return "So geht es: /tp <x> <y> <z> [Spieler]";
                if (y < -64 || y > 512) return "Die Höhe muss zwischen -64 und 512 liegen.";
                var target = parts.Length > 4 ? FindPlayer(parts[4]) : sender;
                if (target is null) return "Wen?";
                QuitSeat(target);
                target.Position = new Vec3d(x, y, z);
                target.FallStartY = null; // sonst zählt der Höhenunterschied des Versetzens als Sturz
                target.Conn.Send(new TeleportMsg(target.Position));
                return $"{target.Name} ist jetzt bei {x:0} {y:0} {z:0}.";
            }
            case "auktion":
            case "auction": return AuctionCommand(parts, admin); // Content/Trade
            case "rezepte":
            case "recipes":
                return "Rezepte: " + string.Join("; ", Recipes.All.Select(r =>
                    $"{(r.Output.Count > 1 ? r.Output.Count + " × " : "")}{ItemRegistry.Get(r.Output.Id).Name} aus {r.InputText}"));
            case "temperatur":
            case "temp":
            {
                if (sender is null) return "Nur im Spiel.";
                var b = sender.Position.ToBlockPos();
                return $"{sender.Temperature:0.0} °C hier (Jahresmittel {_climate.MeanTemperature(b.X, b.Z):0} °C).";
            }
            case "tier":
            case "spawn":
            {
                if (!admin) return "Dazu fehlen dir die Rechte.";
                if (sender is null) return "Nur im Spiel.";
                // Hühner: „huhn“ oder „henne“, „hahn“, „küken“; Vintage-Treue 7: Keiler, Bache, Frischling, Widder, Mutterschaf, Lamm; Rassen (Breeds)
                byte breed = 0;
                (EntityKind Kind, byte Variant)? named = parts.Length > 1 ? parts[1].ToLowerInvariant() switch
                {
                    "bär" or "baer" or "bear" or "braunbär" or "braunbaer" or "brown-bear" => (EntityKind.Bear, Livestock.Male),
                    "bärin" or "baerin" or "braunbärin" or "she-bear" => (EntityKind.Bear, Livestock.Female),
                    "jungbär" or "jungbaer" or "cub" => (EntityKind.Bear, Livestock.BabyFemale),
                    "schwarzbär" or "schwarzbaer" or "black-bear" => Of(Breeds.Black, Livestock.Male),
                    "schwarzbärin" or "black-she-bear" => Of(Breeds.Black, Livestock.Female),
                    "eisbär" or "eisbaer" or "polar-bear" => Of(Breeds.Polar, Livestock.Male),
                    "eisbärin" or "polar-she-bear" => Of(Breeds.Polar, Livestock.Female),
                    "huhn" or "henne" or "chicken" or "hen" => (EntityKind.Chicken, Chickens.Hen),
                    "hahn" or "rooster" => (EntityKind.Chicken, Chickens.Rooster),
                    "küken" or "kueken" or "chick" => (EntityKind.Chicken, Chickens.Chick),
                    "keiler" or "boar" => (EntityKind.Pig, Livestock.Male),
                    "bache" or "sow" or "schwein" or "wildschwein" or "pig" => (EntityKind.Pig, Livestock.Female),
                    "frischling" or "piglet" => (EntityKind.Pig, Livestock.BabyFemale),
                    "widder" or "ram" => (EntityKind.Sheep, Livestock.Male),
                    "mutterschaf" or "schaf" or "wildschaf" or "sheep" or "ewe" => (EntityKind.Sheep, Livestock.Female),
                    "lamm" or "lamb" => (EntityKind.Sheep, Livestock.BabyFemale),
                    "hirsch" or "stag" or "rothirsch" => Deer(Breeds.RedDeer, Livestock.Male),
                    "hirschkuh" or "hind" => Deer(Breeds.RedDeer, Livestock.Female),
                    "hirschkalb" => Deer(Breeds.RedDeer, Livestock.BabyFemale),
                    "elch" or "moose" => Deer(Breeds.Moose, Livestock.Male),
                    "elchkuh" => Deer(Breeds.Moose, Livestock.Female),
                    "elchkalb" => Deer(Breeds.Moose, Livestock.BabyFemale),
                    "rentier" or "reindeer" => Deer(Breeds.Reindeer, Livestock.Female),
                    "rentierbulle" => Deer(Breeds.Reindeer, Livestock.Male),
                    "rentierkalb" => Deer(Breeds.Reindeer, Livestock.BabyFemale),
                    "rehbock" or "roebuck" => (EntityKind.Deer, Livestock.Male),
                    // Vintage-Treue 8, Teil 2
                    "reh" or "deer" => (EntityKind.Deer, Livestock.Female),
                    "kitz" or "fawn" => (EntityKind.Deer, Livestock.BabyFemale),
                    "ziege" or "goat" or "geiß" or "geiss" => (EntityKind.Goat, Livestock.Female),
                    "bock" or "billy" => (EntityKind.Goat, Livestock.Male),
                    "zicklein" or "kid" => (EntityKind.Goat, Livestock.BabyFemale),
                    "kuh" or "rind" or "auerochse" or "cow" => (EntityKind.Cattle, Livestock.Female),
                    "stier" or "bulle" or "bull" => (EntityKind.Cattle, Livestock.Male),
                    "kalb" or "calf" => (EntityKind.Cattle, Livestock.BabyFemale),
                    "wolf" or "grauwolf" => (EntityKind.Wolf, Livestock.Male),
                    "polarwolf" => Wolf(Breeds.White, Livestock.Male),
                    "polarwölfin" or "polarwoelfin" => Wolf(Breeds.White, Livestock.Female),
                    "steppenwolf" => Wolf(Breeds.Steppe, Livestock.Male),
                    "steppenwölfin" or "steppenwoelfin" => Wolf(Breeds.Steppe, Livestock.Female),
                    "wölfin" or "woelfin" or "she-wolf" => (EntityKind.Wolf, Livestock.Female),
                    "welpe" or "pup" => (EntityKind.Wolf, Livestock.BabyFemale),
                    var other => Content.NewAnimals.Named(other) ?? Pets.Named(other) ?? ByName(other), // neue Tiere und die übrigen Rassen nach ihrem Namen
                } : null;
                (EntityKind, byte)? ByName(string name)
                {
                    if (Breeds.Find(name) is not { } found) return null;
                    breed = found.Breed;
                    return (found.Kind, found.Variant);
                }
                (EntityKind, byte) Of(byte bear, byte variant) { breed = bear; return (EntityKind.Bear, variant); }
                (EntityKind, byte) Deer(byte which, byte variant) { breed = which; return (EntityKind.Deer, variant); }
                (EntityKind, byte) Wolf(byte which, byte variant) { breed = which; return (EntityKind.Wolf, variant); }
                var kind = named is { } nk ? Creatures.Get(nk.Kind) : parts.Length > 1 ? Creatures.Find(parts[1]) : null;
                if (kind is null) return "Arten: " + string.Join(", ", Creatures.All.Select(c => c.Name)) + ", Hahn, Küken, Keiler, Bache, Frischling, Widder, Lamm, Rehbock, Kitz, Rothirsch, Hirschkuh, Elch, Elchkuh, Rentier, Bock, Zicklein, Wölfin, Welpe, Polarwolf, Steppenwolf, Bärin, Jungbär, Schwarzbär, Schwarzbärin, Eisbär, Eisbärin, Warzenschwein, Dickhornwidder, Dickhornschaf, Alpensteinbock, Steingeiß, Schraubenbock, Schraubengeiß, Schneeziege, Wisent, Wisentbulle, Bison, Bisonbulle, Schneehase, Wildkaninchen, Pandabär, Sonnenbär, Polarfuchs, Moschusochse, Goldtakin, Pinselohrschwein, Weißwedelhirsch, RoterSpießhirsch, Sumpfhirsch, Wasserreh, Pudu, Taruka, Axishirsch, Südandenhirsch, Damhirsch, Kaphase. Mit „familie“ dahinter kommt eine Bärin mit Jungen";
                int count = parts.Length > 2 && int.TryParse(parts[2], out int n) ? System.Math.Clamp(n, 1, 20) : 1;
                bool family = kind.Kind == EntityKind.Bear && parts.Length > 2 && parts[2].ToLowerInvariant() is "familie" or "family";
                double yaw = sender.Yaw, ahead = kind.Kind == EntityKind.Bear ? 16 : 4; // ein Bär erscheint nicht vor der Nase
                var at = sender.Position + new Vec3d(-System.Math.Sin(yaw) * ahead, 0.5, -System.Math.Cos(yaw) * ahead);
                if (ahead > 4 && Surface((int)System.Math.Floor(at.X), (int)System.Math.Floor(at.Z), (int)at.Y) is { } ground) at = at with { Y = ground + 0.1 };
                if (family)
                {
                    foreach (var e in SpawnHerd(EntityKind.Bear, at, members: [Livestock.Female, Livestock.Baby, Livestock.BabyFemale], breed: breed)) e.Brain!.Beast.Fed = Hunger.Gathers(EntityKind.Bear, breed) ? 1 : 0.7;
                    return $"{Breeds.Name(EntityKind.Bear, breed, Livestock.Female)} mit zwei Jungen.";
                }
                for (int i = 0; i < count; i++)
                {
                    var spot = at + new Vec3d(_rng.NextDouble() - 0.5, 0, _rng.NextDouble() - 0.5);
                    // nicht in einer Stufe oder Wand erscheinen: bis zu zwei Blöcke höher eine freie Stelle suchen
                    var box = new EntityBody(kind.HalfWidth, kind.Height);
                    for (int up = 0; up < 8 && box.Collides(_world, spot); up++) spot += new Vec3d(0, 0.25, 0);
                    if (named is { } v) SpawnAnimal(v.Kind, v.Variant, 0, spot, WildNutrition(spot), 0, breed).Brain!.Beast.Fed = Hunger.Gathers(v.Kind, breed) ? 1 : WildHunger();
                    else _entities.SpawnCreature(kind, spot, (float)(_rng.NextDouble() * System.Math.Tau), WildNutrition(spot));
                }
                return $"{count} × {(named is { } vv ? Breeds.Name(vv.Kind, breed, vv.Variant) : kind.Name)}.";
            }
            case "sag":
            case "say":
                if (!admin) return "Dazu fehlen dir die Rechte.";
                Broadcast(ChatKind.System, string.Join(" ", parts.Skip(1)));
                return "";
            default:
                return $"Unbekannter Befehl /{cmd}. /hilfe zeigt alle.";
        }
    }

    private static double ParseHour(string text)
    {
        switch (text.ToLowerInvariant())
        {
            case "tag": case "day": case "morgen": case "morning": return 7;
            case "mittag": case "noon": return 12;
            case "abend": case "evening": return 19;
            case "nacht": case "night": return 23;
        }
        if (double.TryParse(text.Replace(",", "."), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double v) && v >= 0 && v < 24)
            return v;
        return -1;
    }

    private void SetTimeOfDay(double hour)
    {
        _calendar.TotalDays += _calendar.DaysUntilHour(hour);
        TotalDays = _calendar.TotalDays;
        var time = new TimeMsg(_calendar.TotalDays, (float)_pace);
        foreach (var p in _players.Values) p.Conn.Send(time);
        Write($"Zeit auf {_calendar.ClockText} Uhr gestellt.");
    }

    private PlayerSession? FindPlayer(string name) =>
        _players.Values.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static void SendInventory(PlayerSession s) =>
        s.Conn.Send(new InventoryUpdateMsg(s.Inventory.Snapshot(), (byte)s.Inventory.Selected, s.Cursor, (ItemStack[])s.Grid.Clone(),
            (ItemStack[])s.Armor.Clone(), s.OffHand) { Layout = s.Inventory.Layout });

    // ---------------- Chunks verteilen ----------------

    /// <summary>So viele Chunks bekommt ein Spieler höchstens je Takt.</summary>
    public const int ChunksPerTick = 48;

    /// <summary>
    /// So viele beim Beitritt, solange er allein ist: dann steht das erste Land in etwa der halben Zeit. Mit Mitspielern bleibt es bei
    /// <see cref="ChunksPerTick"/>, denn gepackt und verschickt wird im Servertakt, und für sie soll nichts stocken.
    /// </summary>
    public const int JoinChunksPerTick = 200;

    /// <summary>
    /// Frühestens und spätestens nach so vielen Takten ist der Beitritt vorbei: Sein Wunsch nach der Sichtweite muss erst ankommen, und wer
    /// gleich losfliegt, dem fehlt immer etwas.
    /// </summary>
    private const int JoinLeast = 2 * TicksPerSecond, JoinMost = 20 * TicksPerSecond;

    /// <summary>Für Tests: die meisten Chunks, die seit der letzten Frage in einem Takt an diesen Spieler gingen.</summary>
    public int MostChunksInTickForTest(string name)
    {
        int most = 0;
        RunOnTick(() =>
        {
            if (FindPlayer(name) is { } s) (most, s.MostStreamed) = (s.MostStreamed, 0);
        });
        return most;
    }

    private void StreamChunks(PlayerSession s)
    {
        int r = s.View;
        var center = s.Position.ToBlockPos().Chunk;
        if (s.WantedCenter != (center.X, center.Z))
        {
            s.WantedCenter = (center.X, center.Z);
            s.Wanted.Clear();
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (dx * dx + dz * dz > r * r + r) continue;
                for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
                    s.Wanted.Add(new ChunkPos(center.X + dx, cy, center.Z + dz));
            }
            int pcy = center.Y;
            s.Wanted.Sort((a, b) =>
            {
                int da = (a.X - center.X) * (a.X - center.X) + (a.Z - center.Z) * (a.Z - center.Z);
                int db = (b.X - center.X) * (b.X - center.X) + (b.Z - center.Z) * (b.Z - center.Z);
                if (da != db) return da.CompareTo(db);
                int ha = System.Math.Abs(a.Y - pcy), hb = System.Math.Abs(b.Y - pcy);
                return ha != hb ? ha.CompareTo(hb) : a.Y.CompareTo(b.Y); // erst der Boden, dann der Himmel
            });

            // Zu weit entfernte Chunks beim Spieler abmelden.
            var drop = s.Sent.Where(p => System.Math.Abs(p.X - center.X) > r + 1 || System.Math.Abs(p.Z - center.Z) > r + 1).ToList();
            foreach (var p in drop)
            {
                s.Sent.Remove(p);
                s.Conn.Send(new ChunkUnloadMsg(p));
            }
        }
        s.ChunkX = center.X;
        s.ChunkZ = center.Z;

        // Beim Beitritt darf es mehr sein: bis alles einmal da war, und nur allein.
        long joined = _tickCount - s.JoinedAt;
        if (joined >= JoinMost) s.Joining = false;
        int most = s.Joining && _players.Count == 1 ? JoinChunksPerTick : ChunksPerTick, budget = most;
        bool complete = true;
        foreach (var p in s.Wanted)
        {
            if (s.Sent.Contains(p)) continue;
            if (budget <= 0 || s.Conn.PendingSends > 256 || s.Conn.Clogged)
            {
                complete = false;
                break;
            }
            var chunk = _world.GetChunk(p);
            if (chunk is null)
            {
                complete = false;
                if (!_world.Request(p)) break;
                continue;
            }
            if (chunk.Season is { Settled: false }) // Eis und Firn warten noch auf die Chunks darüber
            {
                complete = false;
                continue;
            }
            chunk.Climate ??= ClimateOfColumn(p.X, p.Z);
            s.Conn.Send(new ChunkDataMsg(chunk) { Packed = _world.Packed(chunk) });
            s.Sent.Add(p);
            budget--;
        }
        if (complete && joined >= JoinLeast) s.Joining = false;
        s.MostStreamed = System.Math.Max(s.MostStreamed, most - budget);
    }

    // ---------------- Speichern ----------------

    private void SaveNow()
    {
        try
        {
            FinishFalls(); // was in der Luft ist, steht sonst in keinem Spielstand
            SweepBags();
            _info.LastPlayed = DateTime.UtcNow;
            _info.TotalDays = _calendar.TotalDays;
            _world.Storage.SaveInfo(_info);
            int n = _world.SaveDirty();
            LandAllCases();
            _world.Storage.SaveItems(_entities.SaveItems());
            SaveAllContainers();
            SaveArmorBookIfChanged();
            SaveGunsIfChanged();
            SaveDrillsIfChanged();
            _world.Storage.SaveStorage(SaveStorage());
            _world.Storage.SaveSmithing(SaveSmithing());
            _world.Storage.SaveWorkpieces(SaveWorkpieces());
            _world.Storage.SaveBlockTimers(SaveBlockTimers());
            _world.Storage.SaveWires(SaveWires());
            _world.Storage.SaveOrders(SaveOrders());
            _world.Storage.SaveAnimals(SaveAnimals());
            _world.Storage.SaveSoil(SaveSoil());
            _world.Storage.SaveBushes(SaveBushes());
            _world.Storage.SavePumpkins(SavePumpkins());
            _world.Storage.SaveMycelia(SaveMycelia());
            _world.Storage.SaveGantries(SaveGantries());
            _world.Storage.SaveRooms(SaveRoomTemperatures());
            _world.Storage.SaveFishStock(_fishStock.Save(_calendar.TotalDays));
            _world.Storage.SaveContent(SaveContentWorld());
            SaveFarBuilt();
            foreach (var s in _players.Values) SavePlayer(s);
            _bags.Changed = false;
            _saveError = null;
            if (n > 0) Write($"Gespeichert ({n} Chunks).");
        }
        catch (Exception e)
        {
            _saveError = e.Message;
            Write("Speichern fehlgeschlagen: " + e.Message);
        }
    }

    /// <summary>
    /// Der Stand der Inhaltspakete zur Welt, zusammen mit jedem, der geht: Sonst steht nach einem Absturz vor dem nächsten Speichern etwa eine gekaufte Ware
    /// noch zum Kauf, obwohl der Käufer sie schon mitgenommen hat.
    /// </summary>
    private void SaveContentOnLeave()
    {
        try { _world.Storage.SaveContent(SaveContentWorld()); }
        catch (Exception e) { Write("Speichern fehlgeschlagen: " + e.Message); }
    }

    private void SavePlayer(PlayerSession s)
    {
        try
        {
            SaveArmorBookIfChanged(); // der Stand kann auf neue Stücke verweisen
            SaveGunsIfChanged();
            SaveCellsIfChanged();
            SaveDrillsIfChanged();
            var data = PlayerData.From(StandingPlace(s), s.Yaw, s.Pitch, s.Inventory, s.Vitals);
            Carried(data, s); // Content/Modes/GameServer.Modes.cs
            data.Bed = s.SpawnBed is { } bed ? [bed.X, bed.Y, bed.Z] : null;
            (data.Marks, data.Samples) = ([.. s.Marks.Marks], [.. s.Marks.Samples]);
            data.Deaths = s.Deaths;
            data.Tiredness = s.Tiredness;
            data.Tasted = SaveTasted(s);
            data.Content = SaveContentPlayer(s);
            data.Aboard = s.Boat is not null || s.Aboard ? true : null;
            KeepSurvival(s, data);
            data.Record = s.Record;
            _world.Storage.SavePlayer(s.Name, data);
        }
        catch (Exception e)
        {
            Write($"Spieler {s.Name} konnte nicht gespeichert werden: {e.Message}");
        }
    }

    private void Write(string text) => Log?.Invoke(text);

    private sealed class PlayerSession(int id, string name, Connection conn, WorldSettings settings)
    {
        /// <summary>Aussehen der Figur, wie das Spiel des Spielers es beim Anmelden schickt.</summary>
        public ulong Look { get; init; }

        /// <summary>Nachrichten von ihm, an denen der Server scheiterte.</summary>
        public int Faults { get; set; }

        /// <summary>Seine Wünsche nach Fernland, null vor dem ersten (GameServer.FarLand.cs).</summary>
        public FarDesk.Seat? Far { get; set; }

        // Überleben
        public Vitals Vitals { get; } = new(settings);
        public bool Dead { get; set; }

        /// <summary>Wie oft die angebrochene Schleifscheibe oder Bohrkrone schon geschnitten hat (GameServer.EpochTools.cs).</summary>
        public Dictionary<ushort, int> SpareUses { get; } = [];

        /// <summary>Stand er beim Abmelden auf der Plattform eines Aufzugs?</summary>
        public bool RodeElevator { get; set; }

        /// <summary>Spielmodus, Flugart und Tempo (Content/Modes/GameServer.Modes.cs).</summary>
        public ModeState Mode { get; } = new();

        /// <summary>Der letzte gute Stand jedes Inhaltspakets zu ihm, nach Kurzname (GameServer.Content.cs).</summary>
        public Dictionary<string, System.Text.Json.JsonElement> PackData { get; set; } = new(StringComparer.Ordinal);

        /// <summary>Tode, die nach der Regel „Leben“ zählen (weniger als null: ein Admin hat Leben dazugegeben), und woran er zuletzt starb.</summary>
        public int Deaths { get; set; }

        /// <summary>Die Pilzarten, die er schon gegessen hat (<see cref="Mushroom.Index"/>).</summary>
        public HashSet<int> Tasted { get; } = [];

        /// <summary>Was er darum von den Pilzen weiß (GameServer.ShroomLore.cs).</summary>
        public ShroomLore Shrooms { get; set; } = ShroomLore.None;
        public string DeathText { get; set; } = "";

        /// <summary>Schlafen: der Block, auf dem der Spieler liegt, und was er kann; sonst null.</summary>
        public BlockPos? SleepPos { get; set; }
        public SleepSpot? SleepSpot { get; set; }

        /// <summary>Wohin das Kopfende des Schlafplatzes zeigt (Richtung 0 bis 3), und wann der nächste Atemzug zu hören ist.</summary>
        public int SleepFacing { get; set; }
        public double SlumberTimer { get; set; }

        /// <summary>Das Bett, an dem der Spieler nach dem Tod wieder aufsteht; null: am Anfang der Welt.</summary>
        public BlockPos? SpawnBed { get; set; }

        /// <summary>Wie müde er ist (0 bis <see cref="World.Sleeping.MostTired"/>), und bis zu welcher Spielzeit das gerechnet ist.</summary>
        public float Tiredness { get; set; }
        public double TiredAt { get; set; }
        public double SleepSince { get; set; }

        /// <summary>Grafik-Plan, Teil 9: zuletzt gesendetes Wetter.</summary>
        public WeatherMsg? SentWeather { get; set; }

        /// <summary>Seine Klimakarte wartet oder wird gerade gerechnet (GameServer.ClimateMap.cs); weitere Wünsche gelten so lange nicht.</summary>
        public volatile bool ClimateMapBusy;

        /// <summary>So viele Wünsche nach Klimakarten sind noch frei, und wann der letzte kam (GameServer.ClimateMap.cs).</summary>
        public double ClimateMapAllowance { get; set; } = ClimateMapBurst;
        public long ClimateMapWished { get; set; }
        public float Temperature { get; set; }
        public double TemperatureTimer { get; set; }

        /// <summary>Angesammelte Minuten, die Essen im Gepäck bei Kälte länger hält (GameServer.Farming.cs).</summary>
        public double ColdSpoilCarry { get; set; }
        public double Felt { get; set; } = 20;

        /// <summary>Für die Info-Tafel: Luft draußen, Luft in seinem Raum und was für einer (GameServer.Life.cs).</summary>
        public float Outside { get; set; }
        public float Inside { get; set; }
        public RoomKind Place { get; set; }

        /// <summary>Wodurch sein Raum nach draußen am meisten Wärme verliert, und welcher Anteil das ist (GameServer.Thermal.cs).</summary>
        public Content.HeatLoss Loss { get; set; }
        public float LossShare { get; set; }

        /// <summary>Steckt der Kopf im Rauch? Dazu die Unterseite des Rauchs im Raum als Höhe in der Welt (0: keiner) und die Zeit bis zum nächsten Husten.</summary>
        public bool InSmoke { get; set; }
        public double SmokeBottom { get; set; }
        public double CoughTimer { get; set; }

        /// <summary>So viele Sekunden atmet er schon Sand (Content/Weather/GameServer.Sandstorm.cs).</summary>
        public double SandBreath { get; set; }
        public bool NearHeat { get; set; }
        public bool InRoom { get; set; }
        public double Speed { get; set; }
        public Vec3d LastTickPosition { get; set; }
        public double? FallStartY { get; set; }
        public double EatCooldown { get; set; }
        public double AttackCooldown { get; set; }
        public long PickupHeard { get; set; } = -100; // in diesem Takt klang es zuletzt beim Aufsammeln

        /// <summary>Wann (Sekunden Serverzeit) ihn zuletzt ein Angriff verletzt hat: Danach ist er kurz unverwundbar (<see cref="Entities.Combat.GraceSeconds"/>).</summary>
        public double HurtAt { get; set; } = double.NegativeInfinity;

        /// <summary>Jagd: womit gerade gespannt oder ausgeholt wird (0 = nichts), und seit welchem Schritt.</summary>
        public ushort DrawItem { get; set; }
        public long DrawSince { get; set; }

        /// <summary>Wie ruhig er beim Zielen ist: Gehen und Rennen klingen nach.</summary>
        public Aiming Aim { get; } = new();

        /// <summary>Was die Rüstung kostet; fragen über <c>BurdenOf</c> in GameServer.Survival.</summary>
        public BurdenMemo ArmorCost { get; } = new();
        public double StatsTimer { get; set; }
        public HashSet<int> KnownEntities { get; } = new();

        // Inventarfenster: Herstellraster und was am Mauszeiger hängt
        public ItemStack[] Grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
        public ItemStack Cursor = ItemStack.Empty;

        /// <summary>Angezogene Rüstung: Kopf, Brust, Beine, Füße.</summary>
        public ItemStack[] Armor = Enumerable.Repeat(ItemStack.Empty, ArmorRules.Slots).ToArray();

        /// <summary>Amboss-Umbau, Teil B: Nebenhand (Zange, Fackel …) und wann zuletzt vor glühendem Metall gewarnt wurde.</summary>
        public ItemStack OffHand = ItemStack.Empty;
        public double BurnHintAt = -10;

        /// <summary>Bandverbinder: die Bandrolle, die der Spieler als Anfang gemerkt hat (nur solange er den Verbinder hält), sonst null.</summary>
        public BlockPos? BandStart { get; set; }
        public BlockPos? WireStart { get; set; } // Freileitung: das Ende, von dem der Spieler gerade spannt

        /// <summary>Geöffneter Block mit Inhalt (Feuerstelle, Brenngrube, Gefäß).</summary>
        public BlockPos? OpenContainer;

        /// <summary>Welche Stelle des Blocks der Rechtsklick meint, der gerade behandelt wird (Platz im Regal).</summary>
        public PlaceSpot UseSpot { get; set; } = PlaceSpot.None;

        /// <summary>Was der Rechtsklick im Regal genau meint (<see cref="ShelfClick"/>), 0 = keine Angabe.</summary>
        public int UseFine { get; set; }

        /// <summary>Beim letzten Rechtsklick war Strg gedrückt (vom Haufen viele auf einmal), und so heißt die angeklickte Seite des Blocks.</summary>
        public bool UseMany { get; set; }

        public byte UseFace { get; set; } = Net.UseBlockMsg.NoFace;

        /// <summary>Behälter ohne Fenster, in den er zuletzt etwas gelegt hat, und wann (GameServer.HandFed.cs).</summary>
        public (BlockPos Pos, double At) Fed = (default, -10);

        /// <summary>Kadaver, dessen Ausbeute-Fenster offen ist.</summary>
        public int? OpenLoot;

        /// <summary>Weitere offene Behälter neben dem Hauptfenster, und in welchem der Spieler zuletzt geklickt hat (GameServer.Windows.cs).</summary>
        public readonly SideWindow[] Sides = new SideWindow[SideWindows.Max];
        public SlotArea LastWindow = SlotArea.Container;
        public bool OpensBeside;

        /// <summary>Komfort (GameServer.Comfort.cs): ob nachgerückt wird, das im Takt zerbrochene Werkzeug, das letzte Rezept und der letzte Umschalt-Klick.</summary>
        public bool Refill = true;
        public (int Slot, ItemStack Stack)? Broken;
        public ushort? LastRecipe;
        public (SlotArea Area, int Slot, ItemStack Stack) LastQuick;

        /// <summary>Offenes Lagerbrett und was zuletzt davon geschickt wurde.</summary>
        public BlockPos? OpenTerminal;
        public TerminalMsg? LastTerminal;
        public CraftView Crafting = new(); // was das offene Lagerfenster an Aufträgen zeigt (GameServer.Cells.Terminal.cs)

        /// <summary>Kadaver, an dem gerade ausgenommen wird, und seit wann (Sekunden Serverzeit).</summary>
        public int ButcherTarget = -1;
        public double ButcherStart;

        /// <summary>Beerenstrauch, an dem gerade gepflückt oder geschnitten wird, und seit wann.</summary>
        public BlockPos? BushTarget;
        public bool BushCut;
        public double BushStart;

        /// <summary>Raubtiere um ihn: wann das letzte fort war und ob neue kommen (GameServer.Packs.cs).</summary>
        public readonly PackWatch Pack = new();

        /// <summary>Werkstück (Feuerstein klopfen, Ton formen) und die Unterlage, auf der es liegt.</summary>

        /// <summary>Amboss, an dem der Spieler gerade schmiedet (Fenster offen), und wann zuletzt ein Hinweis kam.</summary>
        public BlockPos? SmithAt;
        public double SmithHintAt = -10;

        /// <summary>Tonformen: wann zuletzt der Ton in der Hand fehlte.</summary>
        public double NoClayAt = -10;
        public double AutoWorkAt; // ab dann ist der nächste Schlag „von selbst“ fällig (AutoWork)
        public int ChiselBlows; // Umbau Schritt 7: Schläge mit dem Meißel (jeder dritte nutzt den Hammer ab)

        /// <summary>So viele Blöcke sind mit dem Schälchen Farbe in der Hand schon gestrichen (GameServer.Masonry.cs).</summary>
        public int PaintStrokes;

        /// <summary>Holzstampfer: der Block, an dem gestampft wird, wie viele Schläge er schon hat und ab welchem Takt der nächste zählt. Wird nicht gespeichert.</summary>
        public (BlockPos Pos, int Blows, long ReadyAt) Ramming;

        /// <summary>Ab welchem Takt der nächste Schlag auf etwas zählt, das in der Welt liegt (Stamm, Stück am Boden). Wird nicht gespeichert.</summary>
        public long WorkReadyAt;

        /// <summary>Ab welchem Takt er wieder hört, dass der Boden unter einem Klumpen zu weich ist. Wird nicht gespeichert.</summary>
        public long WorkRefusedAt;

        /// <summary>Seit wann die Waschpfanne geschwenkt wird (Sekunden Serverzeit), null = gerade nicht.</summary>
        public double? PanStart;

        /// <summary>Wo und seit wann (Sekunden Serverzeit) mit Feuerbohrer oder Fackel angezündet wird.</summary>
        public (BlockPos Pos, double Time)? IgniteStart;

        public int Id { get; } = id;
        public string Name { get; } = name;
        public Connection Conn { get; } = conn;
        public Vec3d Position { get; set; }
        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public Inventory Inventory { get; } = new();

        /// <summary>Zuletzt allen anderen gemeldet: Haupt- und Nebenhand (<see cref="TickHeld"/>).</summary>
        public (ushort Main, ushort Off, bool Blocking, int Look, int OffLook) HeldSent { get; set; }
        public ushort[] WornSent { get; set; } = new ushort[ArmorRules.Slots];
        public int[] BuildsSent { get; set; } = new int[ArmorRules.ArmorSlots];
        public ushort[] BagsSent { get; set; } = new ushort[Inventory.BagSlots];

        /// <summary>Zuletzt allen anderen gemeldet: wie voll das Leben ist (255 = voll, 0 = tot) und in welchem Schritt (<see cref="TickHealth"/>).</summary>
        public byte HealthSent { get; set; } = HealingOthers.FullFraction;
        public long HealthSentTick { get; set; }

        /// <summary>Umschalt ist gehalten, so wie mit der letzten Bewegung gemeldet.</summary>
        public bool Sneaking { get; set; }

        /// <summary>Das Boot, in dem der Spieler sitzt, und auf welchem Platz; <see cref="Aboard"/>: Er geht gerade und sitzt beim Wiederkommen wieder darin.</summary>
        public ServerEntity? Boat { get; set; }
        public int Seat { get; set; }
        public bool Aboard { get; set; }
        public PlayerMovedMsg? SeatSent { get; set; }

        /// <summary>Lore oder Grubenlok, in der er sitzt (GameServer.Wagons.cs).</summary>
        public ServerEntity? Wagon { get; set; }

        /// <summary>Trägt ihn ein Fahrzeug? Dann bestimmt sein Platz, wo er ist.</summary>
        public bool Carried => Boat is not null || Wagon is not null || Car is not null || Balloon is not null || Mounted != 0;

        /// <summary>Gondel der Seilbahn, in der er sitzt, sein Platz, und wo er eingestiegen ist (Content/Spans).</summary>
        public Content.CableCar? Car { get; set; }
        public int CarSeat { get; set; }
        public Vec3d CarFrom { get; set; }

        /// <summary>Der Heißluftballon, in dessen Korb er steht, und sein Platz; <see cref="AloftBack"/>: Er geht gerade und kommt dorthin zurück (Content/Travel).</summary>
        public Content.Balloon? Balloon { get; set; }
        public int BalloonSeat { get; set; }
        public (int Id, int Seat)? AloftBack { get; set; }

        /// <summary>Das Reittier, auf dem er sitzt (Content/Riding), 0: keines; <see cref="Behind"/>: hinten auf dem Sozius-Sitz.</summary>
        public int Mounted { get; set; }
        public bool Behind { get; set; }

        /// <summary>Wo der Spieler auf dem Boden sitzt, null: Er sitzt dort nicht (GameServer.Furniture.cs).</summary>
        public Vec3d? FloorSeat { get; set; }

        /// <summary>Das Möbel, auf dem der Spieler sitzt, und wohin er dort schaut; davor stand er bei <see cref="SatFrom"/> (GameServer.Furniture.cs).</summary>
        public (BlockPos At, int Facing)? Chair { get; set; }
        public Vec3d SatFrom { get; set; }
        public MarkBook Marks { get; } = new(); // Marker und Erzproben (GameServer.Marks.cs)
        public TogetherState Together { get; } = new(); // Ping, Geste, Privatnachrichten, angebotene Marker (GameServer.Together.cs)
        public bool IsAdmin { get; set; } // eine Rolle kann sich im Spiel ändern
        public HashSet<ChunkPos> Sent { get; } = new();
        public List<ChunkPos> Wanted { get; } = new();
        public (int X, int Z)? WantedCenter { get; set; }
        public int View { get; set; } // so viele Chunks weit bekommt er das Land
        public long JoinedAt { get; init; }
        public bool Joining { get; set; } = true; // das erste Land ist noch unterwegs (StreamChunks)
        public int MostStreamed { get; set; } // die meisten Chunks in einem Takt, zum Prüfen
        public int ChunkX { get; set; }
        public int ChunkZ { get; set; }
        public Players.PlayerRecord Record { get; set; } = new(); // Statistik (GameServer.Record.cs)
    }
}
