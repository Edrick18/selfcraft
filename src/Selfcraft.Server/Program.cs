using System.Globalization;
using System.Net;
using System.Text.Json;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;

namespace Selfcraft.ServerApp;

/// <summary>Einstellungen des eigenen Servers, gespeichert in serverconfig.json neben dem Programm-Ordner.</summary>
public sealed class ServerConfig
{
    public string WorldName { get; set; } = "Welt";
    public string WorldFolder { get; set; } = "worlds/Welt";
    public long? Seed { get; set; }
    public int Port { get; set; } = Protocol.DefaultPort;
    public string BindAddress { get; set; } = "0.0.0.0";
    public int MaxPlayers { get; set; } = 16;

    /// <summary>Passwort zum Beitreten; leer = keins. Es steht hier im Klartext, über das Netz geht es nie.</summary>
    public string Password { get; set; } = "";

    /// <summary>So viele Chunks weit darf ein Spieler höchstens sehen.</summary>
    public int ViewDistance { get; set; } = 12;
    public int AutosaveSeconds { get; set; } = 60;

    /// <summary>Namen der Spieler, die Befehle wie /zeit und /gib benutzen dürfen.</summary>
    public List<string> Admins { get; set; } = new();

    /// <summary>Die Rolle neuer Spieler: visitor, limited, player, moderator oder admin.</summary>
    public string DefaultRole { get; set; } = "player";

    /// <summary>So viel Land darf ein Spieler beanspruchen (Blöcke) und in so vielen Gebieten.</summary>
    public int ClaimAllowance { get; set; } = 3 * 32 * 32 * 32;

    public int ClaimMaxAreas { get; set; } = 3;

    /// <summary>Können Spieler einander verletzen? (/pvp an|aus ändert es im Spiel.)</summary>
    public bool Pvp { get; set; } = true;
}

public static class Program
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>In die Konsole, in der Sprache des Rechners.</summary>
    private static void Say(string line, string before = "") => Console.WriteLine(before + Lang.Say(line));

    public static int Main(string[] args)
    {
        // Der Server schreibt deutsch; was hier in der Konsole steht, liest man in der Sprache des Rechners
        Lang.Use(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? GameLanguage.German : GameLanguage.English);
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        string dataDir = args.Length > 0 ? args[0] : Path.Combine(Environment.CurrentDirectory, "server-data");
        Directory.CreateDirectory(dataDir);
        string configPath = Path.Combine(dataDir, "serverconfig.json");

        ServerConfig config;
        if (File.Exists(configPath))
        {
            config = JsonSerializer.Deserialize<ServerConfig>(File.ReadAllText(configPath)) ?? new ServerConfig();
        }
        else
        {
            config = new ServerConfig();
            File.WriteAllText(configPath, JsonSerializer.Serialize(config, Json));
            Say($"Neue Einstellungsdatei angelegt: {configPath}");
        }

        if (!IPAddress.TryParse(config.BindAddress, out var bind))
        {
            Say($"BindAddress „{config.BindAddress}“ ist keine gültige Adresse.");
            return 1;
        }

        var server = new GameServer(new ServerOptions
        {
            WorldDirectory = Path.Combine(dataDir, config.WorldFolder),
            WorldName = config.WorldName,
            Seed = config.Seed,
            Port = config.Port,
            BindAddress = bind,
            MaxPlayers = config.MaxPlayers,
            Password = config.Password,
            ViewDistance = config.ViewDistance,
            AutosaveInterval = TimeSpan.FromSeconds(System.Math.Max(10, config.AutosaveSeconds)),
            Admins = config.Admins,
            DefaultRole = Enum.TryParse<Selfcraft.Core.Content.PlayerRole>(config.DefaultRole, ignoreCase: true, out var role) ? role : Selfcraft.Core.Content.PlayerRole.Player,
            ClaimAllowance = config.ClaimAllowance,
            ClaimMaxAreas = config.ClaimMaxAreas,
            Pvp = config.Pvp,
            NaturalWeather = true,
            ScatterSpawns = true,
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
        if (server.HasPassword) Say("Zum Beitreten braucht es das Passwort aus serverconfig.json.");
        else if (!IPAddress.IsLoopback(bind)) Say("Ohne Passwort kann jeder beitreten, der den Server erreicht. „Password“ in serverconfig.json setzt eins.");

        var stopped = new ManualResetEventSlim();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stopped.Set();
        };

        Say("Befehle: list, save, status, stop, help, außerdem zeit, gib, sag, kick, ban, unban, whitelist");
        var input = new Thread(() =>
        {
            while (!stopped.IsSet)
            {
                string? line = Console.ReadLine();
                if (line is null) { Thread.Sleep(200); continue; }
                string trimmed = line.Trim();
                switch (trimmed.ToLowerInvariant())
                {
                    case "stop":
                        stopped.Set();
                        break;
                    case "save":
                        server.Save();
                        Say("Gespeichert.");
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
                        Say("zeit [Stunde|tag|nacht] = Uhrzeit zeigen oder stellen, gib <Ding> <Anzahl> <Spieler>, sag <Text> = an alle");
                        Say("kick <Spieler>, ban <Spieler> [Dauer] [Grund], unban <Spieler>, banlist, whitelist on|off|add|remove, spieler <Name> rolle <Rolle>, name frei <Spieler>, pvp an|aus");
                        break;
                    default:
                        string reply = server.RunCommand(trimmed);
                        if (reply.Length > 0) Say(reply);
                        break;
                }
            }
        }) { IsBackground = true };
        input.Start();

        stopped.Wait();
        server.Stop();
        return 0;
    }
}
