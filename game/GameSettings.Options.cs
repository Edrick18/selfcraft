using System;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;

namespace Selfcraft.Game;

/// <summary>
/// Einstellungen, Teil Tabelle: alles aus <see cref="GameOptions"/>. Wer davon abhängt, liest <see cref="Options"/> einfach jedes Mal oder vergleicht
/// <see cref="Version"/>; so hängt nichts an Ereignissen, die eine verlassene Welt festhielten.
/// </summary>
public static partial class GameSettings
{
    private const double SaveAfter = 1; // Sekunden Ruhe, bis eine Änderung in die Datei kommt

    private static OptionValues? _options;
    private static double _optionsUnsaved;

    /// <summary>Was gerade eingestellt ist; ändern nur über <see cref="Set"/>.</summary>
    public static OptionValues Options
    {
        get
        {
            if (_options is not null) return _options;
            _options = OptionValues.Read((section, key) =>
                !File.HasSectionKey(section, key) ? null : File.GetValue(section, key) is var v && v.VariantType == Godot.Variant.Type.Bool ? (bool)v ? 1 : 0 : v.AsDouble());
            // Beim allerersten Start die Sprache des Rechners; wer schon Einstellungen hat, liest deutsch weiter
            if (_new && !ReadOnly && Godot.OS.GetLocaleLanguage() != "de") Set(GameOptions.Language, (int)GameLanguage.English);
            return _options;
        }
    }

    /// <summary>Steigt mit jeder Änderung.</summary>
    public static int Version { get; private set; } = 1;

    public static void Set(GameOption option, double value)
    {
        double before = Options[option];
        Options[option] = value;
        double now = Options[option];
        if (now == before) return;
        if (option.IsSwitch) File.SetValue(option.Section, option.Key, now > 0);
        else if (now == Math.Floor(now) && option.Steps[0].Value == Math.Floor(option.Steps[0].Value)) File.SetValue(option.Section, option.Key, (long)now);
        else File.SetValue(option.Section, option.Key, now);
        _optionsUnsaved = SaveAfter;
        Version++;
    }

    public static void Reset(OptionTab tab)
    {
        foreach (var option in GameOptions.All)
            if (option.Tab == tab && option != GameOptions.Language) Set(option, option.Default);
        if (tab == OptionTab.Keys) ResetBindings();
        if (tab == OptionTab.Sound) OutputDevice = ""; // GameSettings.Comfort.cs
    }

    /// <summary>Eine Qualitätsstufe auf einmal einstellen.</summary>
    public static void SetQuality(int level)
    {
        foreach (var (option, values) in QualityPresets.Table) Set(option, values[level]);
    }

    /// <summary>Im Probelauf: überall die Vorgabe, damit die Bilder nicht davon abhängen, was der Spieler eingestellt hat.</summary>
    public static void UseDefaults()
    {
        _options = new OptionValues();
        _binds = new KeyBindings();
        _macros = [];
        KeyTexts.Use(_binds);
        KeyTexts.Use(_padBinds = new PadBindings());
        Version++;
    }

    /// <summary>Schreibt Geändertes, sobald eine Weile nichts mehr verstellt wurde; <paramref name="now"/> sofort (beim Beenden).</summary>
    public static void SaveOptions(double delta, bool now = false)
    {
        if (_optionsUnsaved <= 0) return;
        _optionsUnsaved -= delta;
        if (_optionsUnsaved > 0 && !now) return;
        _optionsUnsaved = 0;
        Save();
    }

    // ---------------- Was oft gebraucht wird ----------------

    public static bool SprintToggle => Options.On(GameOptions.SprintToggle);

    private static int _framedMode = GameOptions.Windowed;

    /// <summary>Vollbild an und aus (F11): zurück in das Fenster, das man davor hatte.</summary>
    public static void ToggleFullscreen()
    {
        int mode = Options.Int(GameOptions.WindowMode);
        if (mode <= GameOptions.Borderless) _framedMode = mode;
        Set(GameOptions.WindowMode, mode <= GameOptions.Borderless ? GameOptions.Fullscreen : _framedMode);
    }

    /// <summary>Anzeigen, die auch eine Taste schaltet: was man anschaut, die Koordinaten und die Bedienhinweise.</summary>
    public static bool LookInfoShown
    {
        get => Options.On(GameOptions.LookInfo);
        set => Set(GameOptions.LookInfo, value ? 1 : 0);
    }

    public static bool CoordinatesShown
    {
        get => Options.On(GameOptions.Coordinates);
        set => Set(GameOptions.Coordinates, value ? 1 : 0);
    }

    public static bool HintsShown
    {
        get => Options.On(GameOptions.Hints);
        set => Set(GameOptions.Hints, value ? 1 : 0);
    }

    public static GameLanguage Language => (GameLanguage)Options.Int(GameOptions.Language);

    public static float MouseSensitivity => Options.Float(GameOptions.MouseSpeed);

    /// <summary>So viele Chunks weit will der Spieler sehen; wie weit er sieht, sagt der Server (<see cref="GameClient.ViewDistance"/>).</summary>
    public static int ViewDistance => Options.Int(GameOptions.ViewDistance);

    /// <summary>Info-Tafel zeigen, und in welcher Ecke (<see cref="GameOptions.TopRight"/> und die anderen).</summary>
    public static bool InfoBoardShown => Options.On(GameOptions.InfoBoard);
    public static bool FpsShown => Options.On(GameOptions.FpsShown);
    public static int InfoBoardCorner => Options.Int(GameOptions.InfoCorner);

    /// <summary>Schattenstufe von 0 (aus) bis 5; <see cref="GameOptions.HighShadows"/> ist die Vorgabe.</summary>
    public static int Shadows
    {
        get => Options.Int(GameOptions.Shadows);
        set => Set(GameOptions.Shadows, value);
    }

    /// <summary>Lautstärken von 0 bis 1: alle Klänge, die Landschaft (Vögel, Wind, Regen, Wasser), die Bedienung (Fenster, Knöpfe, Inventar) und die Musik.</summary>
    public static float Volume => Options.Float(GameOptions.MasterVolume);
    public static float NatureVolume => Options.Float(GameOptions.NatureVolume);
    public static float HandlingVolume => Options.Float(GameOptions.HandlingVolume);
    public static float MusicVolume => Options.Float(GameOptions.MusicVolume);

    /// <summary>Klopfen, Formen und Schmieden von selbst: Taste halten statt Würfel für Würfel (auch F am Werkstück und am Amboss).</summary>
    public static bool AutoKnap
    {
        get => Options.On(GameOptions.AutoKnap);
        set => Set(GameOptions.AutoKnap, value ? 1 : 0);
    }

    public static bool AutoClay
    {
        get => Options.On(GameOptions.AutoClay);
        set => Set(GameOptions.AutoClay, value ? 1 : 0);
    }

    public static bool AutoSmith
    {
        get => Options.On(GameOptions.AutoSmith);
        set => Set(GameOptions.AutoSmith, value ? 1 : 0);
    }

    /// <summary>Geht in der Hand etwas aus, rückt Ersatz aus den Taschen nach (GameServer.Comfort.cs).</summary>
    public static bool AutoRefill
    {
        get => Options.On(GameOptions.AutoRefill);
        set => Set(GameOptions.AutoRefill, value ? 1 : 0);
    }
}
