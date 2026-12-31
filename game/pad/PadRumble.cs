using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.Pad;

/// <summary>
/// Rütteln des Gamepads. Nur solange mit ihm gespielt wird, so stark wie eingestellt, und immer kurz. Im Probelauf wird es nur mitgeschrieben.
/// </summary>
public static class PadRumble
{
    private static double _busy;
    private static float _force;

    public static int Device { get; set; }

    /// <summary>Was gerüttelt hätte: schwacher und starker Motor, Sekunden (für den Probelauf).</summary>
    public static List<(float Weak, float Strong, float Seconds)> Log { get; } = [];

    public static void Step(double delta) => _busy -= delta;

    public static void Shake(float weak, float strong, float seconds)
    {
        float level = GameSettings.Options.Float(GameOptions.PadRumble);
        if (!PadDriver.Active || level <= 0) return;
        // Ein schwacher Stoß löscht keinen starken, der noch läuft
        if (_busy > 0 && Math.Max(weak, strong) < _force) return;
        (_busy, _force) = (seconds, Math.Max(weak, strong));
        if (MouseCapture.Virtual) Log.Add((weak * level, strong * level, seconds));
        else Input.StartJoyVibration(Device, Math.Min(1, weak * level), Math.Min(1, strong * level), seconds);
    }
}
