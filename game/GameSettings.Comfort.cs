using Selfcraft.Core.Client;

namespace Selfcraft.Game;

/// <summary>Einstellungen, Teil Bequemes: was als Text in der Datei steht und deshalb keine Zeile in <see cref="GameOptions"/> hat.</summary>
public static partial class GameSettings
{
    private static string? _outputDevice;

    /// <summary>Das Gerät, aus dem der Ton kommen soll, wie Godot es nennt; leer: das, was Windows vorgibt. Im Probelauf gilt nie, was der Spieler gewählt hat.</summary>
    public static string OutputDevice
    {
        get => _outputDevice ??= ReadOnly ? "" : (string)File.GetValue("audio", "output_device", "");
        set
        {
            if (value == OutputDevice) return;
            _outputDevice = value;
            Version++;
            if (ReadOnly) return;
            File.SetValue("audio", "output_device", value);
            Save();
        }
    }

    /// <summary>Angeheftete Rezepte einer Welt (<see cref="RecipePins.Write"/>); leer: keine.</summary>
    public static string PinsOf(string world) => ReadOnly ? "" : (string)File.GetValue("pins", world, "");

    public static void KeepPins(string world, string pins)
    {
        if (ReadOnly) return;
        if (pins.Length > 0) File.SetValue("pins", world, pins);
        else if (File.HasSectionKey("pins", world)) File.EraseSectionKey("pins", world);
        Save();
    }
}
