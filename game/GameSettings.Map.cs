using Selfcraft.Core.Maps;

namespace Selfcraft.Game;

/// <summary>Einstellungen, Teil Karte: Größe und Zoom beider Karten. Geändert wird oft in kleinen Schritten, geschrieben erst danach.</summary>
public static partial class GameSettings
{
    private static double? _mapZoom, _miniZoom;
    private static int? _mapWindow, _miniSize;
    private static bool? _miniShown;
    private static double _mapUnsaved; // Sekunden bis zum Schreiben, 0 = nichts zu schreiben

    /// <summary>Zoom der großen Karte in Bildpunkten je Block.</summary>
    public static double MapZoom
    {
        get => _mapZoom ??= MapRules.ClampZoom((double)File.GetValue("map", "zoom", MapRules.StartZoom));
        set => Keep("zoom", (double)(_mapZoom = MapRules.ClampZoom(value)));
    }

    /// <summary>Größe des großen Kartenfensters in Prozent des Bildschirms.</summary>
    public static int MapWindow
    {
        get => _mapWindow ??= MapRules.ClampWindow((int)File.GetValue("map", "window", MapRules.StartWindow));
        set => Keep("window", (int)(_mapWindow = MapRules.ClampWindow(value)));
    }

    /// <summary>Zoom der kleinen Karte in Bildpunkten je Block.</summary>
    public static double MiniMapZoom
    {
        get => _miniZoom ??= MapRules.ClampMiniZoom((double)File.GetValue("map", "mini_zoom", MapRules.StartMiniZoom));
        set => Keep("mini_zoom", (double)(_miniZoom = MapRules.ClampMiniZoom(value)));
    }

    /// <summary>Kantenlänge der kleinen Karte in Bildpunkten.</summary>
    public static int MiniMapSize
    {
        get => _miniSize ??= MapRules.ClampMiniSize((int)File.GetValue("map", "mini_size", MapRules.StartMiniSize));
        set => Keep("mini_size", (int)(_miniSize = MapRules.ClampMiniSize(value)));
    }

    /// <summary>Ist die kleine Karte eingeschaltet (F6)? Wie in Vintage Story von Anfang an.</summary>
    public static bool MiniMapShown
    {
        get => _miniShown ??= (bool)File.GetValue("map", "mini_shown", true);
        set => Keep("mini_shown", (bool)(_miniShown = value));
    }

    private static void Keep(string key, Godot.Variant value)
    {
        File.SetValue("map", key, value);
        _mapUnsaved = 1.5;
    }

    /// <summary>Schreibt Geändertes, sobald eine Weile nichts mehr verstellt wurde; <paramref name="now"/> sofort (beim Verlassen der Welt).</summary>
    public static void SaveMap(double delta, bool now = false)
    {
        if (_mapUnsaved <= 0) return;
        _mapUnsaved -= delta;
        if (_mapUnsaved > 0 && !now) return;
        _mapUnsaved = 0;
        Save();
    }
}
