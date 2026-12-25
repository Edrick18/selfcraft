using System.Net;
using System.Text.Json;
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
    public int MaxPlayers { get; set; } = 8;

    /// <summary>So viele Chunks weit darf ein Spieler höchstens sehen.</summary>
    public int ViewDistance { get; set; } = 12;
    public int AutosaveSeconds { get; set; } = 60;

    /// <summary>Namen der Spieler, die Befehle wie /zeit und /gib benutzen dürfen.</summary>
    public List<string> Admins { get; set; } = new();
}

public static class Program
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static int Main(string[] args)
    {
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
            Console.WriteLine($"Neue Einstellungsdatei angelegt: {configPath}");
        }

        if (!IPAddress.TryParse(config.BindAddress, out var bind))
        {
            Console.WriteLine($"BindAddress „{config.BindAddress}“ ist keine gültige Adresse.");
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
            ViewDistance = config.ViewDistance,
            AutosaveInterval = TimeSpan.FromSeconds(System.Math.Max(10, config.AutosaveSeconds)),
            Admins = config.Admins,
            NaturalWeather = true,
            ScatterSpawns = true,
        });
        server.Log += line => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {line}");

        try
        {
            server.Start();
        }
        catch (Exception e)
        {
            Console.WriteLine("Server konnte nicht starten: " + e.Message);
            return 1;
        }

        var stopped = new ManualResetEventSlim();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stopped.Set();
        };

        Console.WriteLine("Befehle: list, save, status, stop, help, außerdem zeit, gib, sag");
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
                        Console.WriteLine("Gespeichert.");
                        break;
                    case "list":
                        var names = server.OnlinePlayers;
                        Console.WriteLine(names.Length == 0 ? "Niemand ist da." : $"{names.Length} Spieler: {string.Join(", ", names)}");
                        break;
                    case "status":
                        Console.WriteLine($"Takt: {server.AverageTickMs:0.0} ms, Spieler: {server.OnlinePlayers.Length}");
                        break;
                    case "help":
                    case "":
                        Console.WriteLine("list = Spieler anzeigen, save = speichern, status = Auslastung, stop = speichern und beenden");
                        Console.WriteLine("zeit [Stunde|tag|nacht] = Uhrzeit zeigen oder stellen, gib <Ding> <Anzahl> <Spieler>, sag <Text> = an alle");
                        break;
                    default:
                        string reply = server.RunCommand(trimmed);
                        if (reply.Length > 0) Console.WriteLine(reply);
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
