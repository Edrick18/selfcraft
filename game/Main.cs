using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Selfcraft.Game.Pad;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Wurzel des Spiels: wechselt zwischen Hauptmenü und laufender Welt.</summary>
public partial class Main : Node
{
    private MainMenu? _menu;
    private GameSession? _session;

    private static string? _savesOverride;

    /// <summary>Ordner der Spielstände. Der Probelauf nutzt einen eigenen Ordner, damit echte Welten unberührt bleiben.</summary>
    public static string SavesDirectory => _savesOverride ?? ProjectSettings.GlobalizePath("user://saves");

    /// <summary>Ordner der Karten, je Welt einer. Der Probelauf hat auch dafür einen eigenen.</summary>
    public static string MapsDirectory => _savesOverride is { } saves ? Path.Combine(Path.GetDirectoryName(saves)!, "maps") : ProjectSettings.GlobalizePath("user://maps");

    /// <summary>Ordner der Bauvorlagen, gemeinsam für alle Welten. Der Probelauf hat auch dafür einen eigenen.</summary>
    public static string TemplatesDirectory => _savesOverride is { } saves ? Path.Combine(Path.GetDirectoryName(saves)!, "templates") : ProjectSettings.GlobalizePath("user://templates");

    /// <summary>Wer die Portfreigabe im Router anlegt. Der Probelauf setzt eine Attrappe: Er fasst nie einen echten Router an.</summary>
    public static Func<IRouter> Router { get; private set; } = () => new UpnpRouter();

    /// <summary>Wo eine geöffnete Welt lauscht. Der Probelauf bleibt auf diesem Rechner, auf einem freien Anschluss.</summary>
    public static IPAddress NetworkAddress { get; private set; } = IPAddress.Any;

    public static int NetworkPort { get; private set; } = Protocol.DefaultPort;

    /// <summary>Legt einen Ordner in den Papierkorb. Der Probelauf setzt eine Attrappe: Er wirft nichts in den Papierkorb des Nutzers.</summary>
    public static Func<string, Error> Trash { get; private set; } = path => OS.MoveToTrash(path);
    /// <summary>Wo eine geöffnete Welt auf Fragen aus dem Heimnetz hört, und wohin die Suche ruft. Der Probelauf ruft nichts ins Heimnetz.</summary>
    public static int BeaconPort { get; private set; } = LanSearch.Port;

    public static Func<IReadOnlyList<IPEndPoint>> LanTargets { get; set; } = () => LanSearch.Everywhere();

    public GameSession? Session => _session;

    /// <summary>Das Hauptmenü, solange keine Welt läuft.</summary>
    public MainMenu? Menu => _menu;

    public override void _Ready()
    {
        // Im Programm stehen alle Texte deutsch, auch auf einem englischen Rechner; ins Englische bringt sie erst Lang.Say, Zahlen eingeschlossen
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        GetWindow().Title = "Selfcraft"; // sonst hängt Godot „(DEBUG)“ an
        ProcessMode = ProcessModeEnum.Always; // Einstellungen, Vollbild und Bildschirmfoto gehen auch in der Pause
        GetTree().AutoAcceptQuit = false; // das Fenster schließt erst, wenn die Welt gespeichert ist (_Notification)
        AddChild(new Touch()); // Bedienklänge, vor allen Fenstern: So hört sie jeden Knopf kommen
        _ = UiFont.Prepare(); // dauert etwa 0,1 s und läuft neben dem Start her
        Selfcraft.Core.Client.KeyTexts.Layout = KeyMap.Label; // Tastennamen wie auf der Tastatur des Spielers
        _ = GameSettings.Binds; // und die Belegungen, die auch das Lexikon nennt
        _ = GameSettings.PadBinds;
        AddChild(new PadDriver(this)); // Gamepad (game/pad/)
        // Probelauf: Godot ... -- --probe=<Ordner für Fotos und Testwelt> [--join=host:port]
        string? probeDir = null, join = null, only = null;
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--probe=")) probeDir = arg["--probe=".Length..];
            else if (arg.StartsWith("--join=")) join = arg["--join=".Length..];
            else if (arg.StartsWith("--only=")) only = arg["--only=".Length..];
        }
        if (probeDir is not null)
        {
            // Der Probelauf nimmt dem Spieler am Rechner weder Maus noch Tastatur weg: kein Fokus, keine eingefangene Maus,
            // und das Fenster steht auf einem anderen als dem Hauptbildschirm (sofern es einen gibt)
            MouseCapture.Virtual = true;
            // und er öffnet nichts nach außen: Router-Attrappe (Probe.Together.cs), nur 127.0.0.1
            (Router, NetworkAddress, NetworkPort) = (() => new Probe.PretendRouter(), IPAddress.Loopback, 0);
            Trash = Probe.PretendTrash; // Probe.Safety.cs
            (BeaconPort, LanTargets) = (0, () => []);
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.NoFocus, true);
            MoveToSecondScreen();
            _savesOverride = Path.Combine(probeDir, "saves");
            Screenshots.FolderOverride = Path.Combine(probeDir, "fotos"); // nie in die Bilder des Nutzers
            GameSettings.ReadOnly = true; // der Probelauf ändert die Einstellungen des Spielers nicht
            GameSettings.UseDefaults();
            // Mit „Horizon“ unter den Schritten sieht der ganze Lauf 16 Chunks weit (auch andere: -Only SightLook,Horizon)
            if (only?.Contains("Horizon", StringComparison.OrdinalIgnoreCase) == true) GameSettings.Set(GameOptions.ViewDistance, 16);
            // Ebenso das Fernland: Die anderen Schritte vergleichen Bilder ohne, sie messen auch die Zeit
            if (only?.Contains("FarLand", StringComparison.OrdinalIgnoreCase) != true) GameSettings.Set(GameOptions.FarLand, 0);
            GameSettings.MiniMapShown = false; // die anderen Schritte fotografieren ohne kleine Karte, WorldMap schaltet sie selbst ein
            Directory.CreateDirectory(SavesDirectory);
            AddChild(new Probe(this, probeDir, join) { Only = only?.Split(',', StringSplitOptions.RemoveEmptyEntries) });
            return;
        }

        Directory.CreateDirectory(SavesDirectory);
        OptionApply.Step(GetWindow(), double.PositiveInfinity); // vor dem ersten Bild
        ShowMenu(null);
        PipelineCache.Trim(ProjectSettings.GlobalizePath("user://vulkan"));
    }

    /// <summary>Vollbild und Bildschirmfoto gelten überall, auch im Hauptmenü; ein Fenster, das auf eine Taste wartet, kommt vorher dran.</summary>
    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !KeyMap.IsPress(e)) return;
        if (KeyMap.Pressed(GameAction.Fullscreen, e)) GameSettings.ToggleFullscreen();
        else if (KeyMap.Pressed(GameAction.BigScreenshot, e)) Screenshots.Take(this, doubled: true);
        else if (KeyMap.Pressed(GameAction.Screenshot, e)) Screenshots.Take(this, doubled: false);
        else return;
        GetViewport().SetInputAsHandled();
    }

    private RealDelta _clock;

    public override void _Process(double delta)
    {
        double real = _clock.Of(delta);
        OptionApply.Step(GetWindow(), real);
        GameSettings.SaveOptions(real);
        FinishJoin(); // Main.Join.cs
    }

    public override void _ExitTree() => GameSettings.SaveOptions(0, now: true);

    /// <summary>Fenster auf den ersten Bildschirm legen, der nicht der Hauptbildschirm ist, oben links mit etwas Rand.</summary>
    private static void MoveToSecondScreen()
    {
        int primary = DisplayServer.GetPrimaryScreen();
        for (int i = 0; i < DisplayServer.GetScreenCount(); i++)
        {
            if (i == primary) continue;
            var at = DisplayServer.ScreenGetPosition(i) + new Vector2I(40, 60);
            if (DisplayServer.WindowGetCurrentScreen() == i) return; // schon dort (start.ps1 -Probe legt es gleich dorthin)
            DisplayServer.WindowSetPosition(at);
            return;
        }
    }

    public void ShowMenu(string? message)
    {
        _session?.QueueFree();
        _session = null;
        MouseCapture.Release();

        _menu = new MainMenu(this);
        AddChild(_menu);
        if (message is not null) _menu.ShowMessage(message);
    }

    private ClientIdentity? _identity;

    /// <summary>Der geheime Schlüssel dieses Spiels für Spielernamen (Content/Protection); liegt neben den Einstellungen und wird nie verschickt.</summary>
    private ClientIdentity Identity() => _identity ??= ClientIdentity.LoadOrCreate(ProjectSettings.GlobalizePath("user://identity.key"));

    /// <summary>Startet eine eigene Welt mit unsichtbarem Server auf diesem Rechner.</summary>
    /// <remarks><paramref name="settings"/> gelten nur für eine neue Welt; eine bestehende behält ihre.</remarks>
    public void StartLocal(string worldFolder, string worldName, long? seed, string playerName, WorldSettings? settings = null)
    {
        GameServer? server = null;
        try
        {
            bool probe = worldFolder == "probe"; // Probelauf: Wetter nur auf Befehl, damit die Fotos gleich bleiben
            server = new GameServer(new ServerOptions
            {
                WorldDirectory = Path.Combine(SavesDirectory, worldFolder),
                WorldName = worldName,
                Seed = seed,
                Port = 0,
                BindAddress = IPAddress.Loopback,
                NetworkAddress = NetworkAddress,
                BeaconPort = BeaconPort,
                ViewDistance = ViewRange.Max, // jeder wählt selbst, wie weit er sieht
                Admins = [playerName],
                LocalPlayer = playerName, // wer die Welt führt, darf seinen Namen immer neu an sich binden
                NaturalWeather = !probe,
                ScatterSpawns = !probe,
                Settings = settings,
                Backups = GameSettings.Options.Int(GameOptions.Backups),
                BackupInterval = TimeSpan.FromMinutes(GameSettings.Options[GameOptions.BackupEvery]),
            });
            server.Start();
            var client = GameClient.Connect("127.0.0.1", server.Port, playerName, TimeSpan.FromSeconds(10), GameSettings.Look,
                identity: probe ? null : Identity()); // der Probelauf schreibt nichts in den Spielordner
            EnterWorld(client, server);
        }
        catch (Exception e)
        {
            server?.Stop();
            _menu?.ShowMessage("Welt konnte nicht gestartet werden: " + e.Message);
        }
    }

    private void EnterWorld(GameClient client, GameServer? server)
    {
        _menu?.QueueFree();
        _menu = null;
        _session = new GameSession(this, client, server);
        AddChild(_session);
    }

    public override void _Notification(int what)
    {
        if (what != NotificationWMCloseRequest || _session?.MayLeave() == false || _menu?.Working == true) return;
        _session?.Shutdown();
        GetTree().Quit();
    }
}
