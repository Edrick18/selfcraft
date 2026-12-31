using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;

namespace Selfcraft.ServerApp;

public static partial class Program
{
    /// <summary>In die Konsole, in der Sprache des Rechners.</summary>
    private static void Say(string line, string before = "") => Console.WriteLine(before + Lang.Say(line));

    /// <summary>Sitzt jemand davor? Sonst (als Dienst, umgeleitet) fragt der Server nichts und wartet auf nichts.</summary>
    private static bool SomeoneThere => !Console.IsInputRedirected && !Console.IsOutputRedirected && Environment.UserInteractive;

    public static int Main(string[] args)
    {
        // Der Server schreibt deutsch; was hier in der Konsole steht, liest man in der Sprache des Rechners
        Lang.Use(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? GameLanguage.German : GameLanguage.English);
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try { Console.OutputEncoding = Encoding.UTF8; } catch (IOException) { /* keine richtige Konsole */ }
        string dataDir = args.Length > 0 && !args[0].StartsWith("--", StringComparison.Ordinal) ? args[0] : Path.Combine(Environment.CurrentDirectory, "server-data");
        int code;
        try
        {
            code = Run(Path.GetFullPath(dataDir), args);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Say($"Mit dem Ordner {dataDir} geht es nicht: {e.Message}");
            code = 1;
        }
        // Doppelt angeklickt ginge das Fenster sonst zu, bevor jemand den Grund liest
        if (code != 0 && SomeoneThere) { Say("Eingabe schließt das Fenster."); Console.ReadLine(); }
        return code;
    }

    private static int Run(string dataDir, string[] args)
    {
        Directory.CreateDirectory(dataDir);
        var (config, isNew) = Load(dataDir);
        if (config is null) return 1;
        string world = Path.Combine(dataDir, config.WorldFolder);
        if (BackupTask(args, world, config.Backups) is { } done) // Program.Backups.cs
        {
            // im eigenen Fenster ginge die Antwort sonst mit ihm zu; bei einem Fehler wartet Main
            if (done == 0 && SomeoneThere) { Say("Eingabe schließt das Fenster."); Console.ReadLine(); }
            return done;
        }

        var bind = IPAddress.Parse(config.BindAddress);
        var server = new GameServer(new ServerOptions
        {
            WorldDirectory = world,
            WorldName = config.WorldName,
            Seed = config.Seed,
            Settings = config.NewWorld(),
            Port = config.Port,
            BindAddress = bind,
            MaxPlayers = config.MaxPlayers,
            Password = config.Password,
            AnswersQueries = config.AnswerQueries,
            BeaconPort = config.FindInHomeNetwork ? LanSearch.Port : null,
            ViewDistance = config.ViewDistance,
            AutosaveInterval = TimeSpan.FromSeconds(config.AutosaveSeconds),
            Admins = config.Admins,
            DefaultRole = config.DefaultRole,
            ClaimAllowance = config.ClaimAllowance,
            ClaimMaxAreas = config.ClaimMaxAreas,
            Pvp = config.Pvp,
            NaturalWeather = true,
            ScatterSpawns = true,
            Backups = config.Backups,
            BackupInterval = TimeSpan.FromMinutes(config.BackupMinutes),
        });
        server.Log += line => Say(line, $"[{DateTime.Now:HH:mm:ss}] ");

        try
        {
            server.Start();
        }
        catch (Exception e)
        {
            Say("Server konnte nicht starten: " + e.Message);
            return 1;
        }
        if (!isNew)
            foreach (string line in server.UseRules(config.Rules)) Say(line);
        if (server.HasPassword) Say("Zum Beitreten braucht es das Passwort aus serverconfig.json.");
        else if (!IPAddress.IsLoopback(bind)) Say("Ohne Passwort kann jeder beitreten, der den Server erreicht. „Password“ in serverconfig.json setzt eins.");

        var stopped = new ManualResetEventSlim();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stopped.Set();
        };
        // Fenster geschlossen oder Rechner heruntergefahren: Windows wartet nur, solange dieser Aufruf läuft
        using var closing = PosixSignalRegistration.Create(PosixSignal.SIGHUP, _ => server.Stop());
        using var ending = PosixSignalRegistration.Create(PosixSignal.SIGTERM, _ => server.Stop());

        Say("Befehle: list, save, backup, backups, status, stop, help, außerdem regel, zeit, gib, sag, kick, ban, unban, whitelist");
        var input = new Thread(() => Listen(server, world, stopped)) { IsBackground = true };
        input.Start();

        stopped.Wait();
        server.Stop();
        return server.SaveTrouble is null ? 0 : 1;
    }

    // ---------------- Einstellungen ----------------

    /// <summary>Liest serverconfig.json oder legt sie an. Null: So kann der Server nicht starten, der Grund steht schon da.</summary>
    private static (ServerConfig? Config, bool IsNew) Load(string dataDir)
    {
        string path = Path.Combine(dataDir, ServerConfig.FileName);
        bool first = !File.Exists(path);
        if (first)
        {
            File.WriteAllText(path, new ServerConfig().Write());
            Say($"Neue Einstellungsdatei angelegt: {path}");
            if (SomeoneThere)
            {
                Say("Darin stehen Name, Passwort und alle Regeln der Welt. Viele Regeln stehen fest, sobald es die Welt gibt.");
                Say("Jetzt mit einem Editor ändern und speichern, dann hier die Eingabetaste drücken. Ohne Änderung gelten die Vorgaben.");
                Console.ReadLine();
            }
        }
        while (true)
        {
            var config = ServerConfig.Read(File.ReadAllText(path));
            foreach (string problem in config.Problems) Say(problem, "- ");
            if (config.Broken is { } broken) Say($"{ServerConfig.FileName} geht so nicht: {broken}");
            bool isNew = config.Broken is null && !Known(Path.Combine(dataDir, config.WorldFolder));
            if (config.Broken is null && !(isNew && config.RulesDoubtful))
            {
                if (config.IsOld) Renew(path, dataDir, config);
                return (config, isNew);
            }
            if (config.Broken is null) Say("Die Welt entsteht erst, wenn die Regeln stimmen: Vieles davon lässt sich später nicht mehr ändern.");
            if (!SomeoneThere) return (null, isNew);
            Say("Datei berichtigen und speichern, dann hier die Eingabetaste drücken.");
            if (Console.ReadLine() is null) return (null, isNew);
        }
    }

    /// <summary>Gibt es die Welt schon, auch wenn ihre Grunddaten gerade unlesbar sind und erst aus einer Sicherung kommen?</summary>
    private static bool Known(string world) => WorldStorage.HoldsWorld(world) || WorldStorage.Exists(world);

    /// <summary>Eine Datei von früher kennt die Regeln noch nicht: neu schreiben, die alten Werte bleiben, die alte Datei liegt daneben.</summary>
    private static void Renew(string path, string dataDir, ServerConfig config)
    {
        string old = Path.Combine(dataDir, "serverconfig.alt.json");
        if (File.Exists(old)) return;
        File.Copy(path, old);
        File.WriteAllText(path, config.Write());
        Say($"serverconfig.json kennt jetzt auch die Regeln der Welt. Die alte Fassung liegt daneben: {old}");
    }

    // ---------------- Konsole ----------------

    private static void Listen(GameServer server, string world, ManualResetEventSlim stopped)
    {
        while (!stopped.IsSet)
        {
            string? line = Console.ReadLine();
            if (line is null) return; // keine Eingabe mehr; der Server läuft weiter, bis ihn Strg+C oder das System beendet
            string trimmed = line.Trim();
            switch (trimmed.ToLowerInvariant())
            {
                case "stop":
                    if (MayStop(server)) stopped.Set(); // Program.Backups.cs
                    break;
                case "save":
                    Say(server.SaveOrSayWhy() is { } why ? "Speichern fehlgeschlagen: " + why : "Gespeichert.");
                    break;
                case "backup":
                case "backups":
                    BackupCommand(server, world, trimmed); // Program.Backups.cs
                    break;
                case "list":
                    var names = server.OnlinePlayers;
                    Say(names.Length == 0 ? "Niemand ist da." : $"{names.Length} Spieler: {string.Join(", ", names)}");
                    break;
                case "status":
                    Say($"Takt: {server.AverageTickMs:0.0} ms, Spieler: {server.OnlinePlayers.Length}");
                    break;
                case "help":
                case "":
                    Say("list = Spieler anzeigen, save = speichern, status = Auslastung, stop = speichern und beenden");
                    Say("backup = Welt jetzt sichern, backups = Sicherungen anzeigen; zurück geht es bei beendetem Server mit --wiederherstellen <Nummer>");
                    Say("zeit [Stunde|tag|nacht] = Uhrzeit zeigen oder stellen, gib <Ding> <Anzahl> <Spieler>, sag <Text> = an alle, regel [Name] [Stufe] = Regeln der Welt");
                    Say("kick <Spieler>, ban <Spieler> [Dauer] [Grund], unban <Spieler>, banlist, whitelist on|off|add|remove, spieler <Name> rolle <Rolle>, name frei <Spieler>, pvp an|aus");
                    break;
                default:
                    string reply = server.RunCommand(trimmed);
                    if (reply.Length > 0) Say(reply);
                    break;
            }
        }
    }
}
