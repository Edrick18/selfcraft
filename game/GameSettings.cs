using Godot;

namespace Selfcraft.Game;

/// <summary>Einstellungen des Spielers auf diesem Rechner (user://settings.cfg). Alles, was im Einstellungsfenster steht: GameSettings.Options.cs.</summary>
public static partial class GameSettings
{
    private const string Path = "user://settings.cfg";
    private static ConfigFile? _file;

    /// <summary>Im Probelauf: Änderungen gelten nur im Speicher.</summary>
    public static bool ReadOnly { get; set; }

    private static void Save()
    {
        if (!ReadOnly) File.Save(Path);
    }

    private static ConfigFile File
    {
        get
        {
            if (_file is null)
            {
                _file = new ConfigFile();
                _file.Load(Path);
            }
            return _file;
        }
    }

    public static string PlayerName
    {
        get => (string)File.GetValue("player", "name", "Spieler");
        set { File.SetValue("player", "name", value); Save(); }
    }

    /// <summary>Aussehen der eigenen Figur (im Hauptmenü eingestellt).</summary>
    public static Selfcraft.Core.Players.Appearance Look
    {
        get => Selfcraft.Core.Players.Appearance.Parse((string)File.GetValue("player", "look", "0"));
        set { File.SetValue("player", "look", value.ToString()); Save(); }
    }

    public static string LastServer
    {
        get => (string)File.GetValue("multiplayer", "last_server", "127.0.0.1");
        set { File.SetValue("multiplayer", "last_server", value); Save(); }
    }
}
