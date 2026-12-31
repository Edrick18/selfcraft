using System;
using System.Linq;
using Godot;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Aus welchem Gerät der Ton kommt (<see cref="GameSettings.OutputDevice"/>). Ist es abgezogen, spielt so lange, was Windows vorgibt; steckt man es wieder an,
/// geht der Ton von selbst zurück.
/// </summary>
public static class AudioOutput
{
    private const string Standard = "Default";
    private const double Every = 3; // Sekunden: Nach Geräten zu fragen ist nicht umsonst

    private static double _wait;
    private static int _version;

    public static string[] Devices => [.. AudioServer.GetOutputDeviceList().Where(d => d != Standard)];

    /// <summary>Ist das gewählte Gerät gerade nicht da?</summary>
    public static bool Missing => GameSettings.OutputDevice is { Length: > 0 } wish && !Devices.Contains(wish);

    public static void Step(double delta)
    {
        bool chosen = _version != GameSettings.Version;
        _version = GameSettings.Version;
        string wish = GameSettings.OutputDevice;
        if (wish.Length == 0)
        {
            if (chosen && AudioServer.OutputDevice != Standard) AudioServer.OutputDevice = Standard;
            return;
        }
        _wait -= double.IsFinite(delta) ? delta : Every;
        if (!chosen && _wait > 0) return;
        _wait = Every;
        string now = Array.IndexOf(Devices, wish) >= 0 ? wish : Standard;
        if (AudioServer.OutputDevice != now) AudioServer.OutputDevice = now;
    }
}
