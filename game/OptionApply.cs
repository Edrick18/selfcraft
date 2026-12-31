using System;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Game.Audio;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Bringt die Einstellungen an Godot, soweit sie das ganze Programm betreffen: Fenster, Bildrate, 3D-Bild, Größe der Oberfläche, Ton, Teilchen. Was zur Welt
/// gehört, holen sich <see cref="SkyController"/>, <see cref="GameSession"/> und der Spieler selbst. <see cref="Main"/> ruft das je Bild auf; getan wird nur
/// etwas, wenn sich etwas geändert hat.
/// </summary>
public static class OptionApply
{
    /// <summary>Fenster und Größe der Oberfläche folgen erst nach so viel Ruhe (Sekunden): Sonst sprängen die Pfeile beim Durchschalten unter der Maus weg.</summary>
    private const double Settling = 0.4;

    private static OptionValues _done = new(), _placed = new(); // Vorgabe: So startet das Programm schon
    private static int _version;
    private static double _ui = 1, _resting;

    /// <param name="delta">Seit dem letzten Bild; unendlich: alles gleich (beim Start).</param>
    public static void Step(Window window, double delta)
    {
        if (_version != GameSettings.Version)
        {
            _version = GameSettings.Version;
            var before = _done;
            var now = _done = GameSettings.Options.Copy();
            bool Changed(params GameOption[] options) => options.Any(o => before[o] != now[o]);
            if (Changed(GameOptions.Language)) Speech.Use(window, GameSettings.Language);
            if (Changed(GameOptions.WindowMode, GameOptions.WindowSize, GameOptions.Screen, GameOptions.UiScale)) _resting = 0;
            if (Changed(GameOptions.VSync)) DisplayServer.WindowSetVsyncMode(Sync(now.Int(GameOptions.VSync)));
            if (Changed(GameOptions.MaxFps)) Engine.MaxFps = MaxFps(now);
            if (Changed(GameOptions.RenderScale, GameOptions.Upscaler, GameOptions.Sharpness, GameOptions.Antialiasing)) Picture(window, now);
            if (Changed(GameOptions.FogLight)) FogCells(now.Int(GameOptions.FogLight));
            if (Changed(GameOptions.Particles)) Puffs.Thin(window.GetTree(), now.Float(GameOptions.Particles));
            if (Changed([.. GameOptions.All.Where(o => o.Section == "audio")])) AudioBuses.Apply();
            if (Changed(ComfortOptions.ColorAid, ComfortOptions.ColorAidStrength)) ColorAid.Apply(window, now); // ui/ColorAid.cs
        }
        AudioOutput.Step(delta); // audio/AudioOutput.cs
        _resting += delta;
        if (_resting >= Settling && _placed != _done)
        {
            var before = _placed;
            _placed = _done;
            if (new[] { GameOptions.WindowMode, GameOptions.WindowSize, GameOptions.Screen }.Any(o => before[o] != _placed[o])) Place(window, _placed, before);
        }
        // auch wenn jemand am Fenster zieht: Die Oberfläche muss immer hineinpassen
        double ui = GameOptions.FittingUi(_placed[GameOptions.UiScale], window.Size.X, window.Size.Y);
        if (ui == _ui) return;
        _ui = ui;
        window.ContentScaleFactor = (float)ui;
    }

    /// <summary>Wie groß die Oberfläche gerade wirklich ist.</summary>
    public static double UiScale => _ui;

    public static int MaxFps(OptionValues v) => v.Step(GameOptions.MaxFps) == GameOptions.MaxFps.Steps[^1] ? 0 : v.Int(GameOptions.MaxFps);

    private static DisplayServer.VSyncMode Sync(int mode) => mode switch
    {
        GameOptions.VSyncOff => DisplayServer.VSyncMode.Disabled,
        GameOptions.VSyncAdaptive => DisplayServer.VSyncMode.Adaptive,
        _ => DisplayServer.VSyncMode.Enabled,
    };

    // ---------------- 3D-Bild ----------------

    private static void Picture(Viewport view, OptionValues v)
    {
        float scale = v.Float(GameOptions.RenderScale);
        int by = scale < 1 ? v.Int(GameOptions.Upscaler) : GameOptions.Bilinear;
        view.Scaling3DMode = by switch
        {
            GameOptions.Fsr1 => Viewport.Scaling3DModeEnum.Fsr,
            GameOptions.Fsr2 => Viewport.Scaling3DModeEnum.Fsr2,
            _ => Viewport.Scaling3DModeEnum.Bilinear,
        };
        view.Scaling3DScale = scale;
        view.FsrSharpness = 2 * (1 - v.Float(GameOptions.Sharpness)); // bei Godot ist 0 am schärfsten
        int smooth = v.Int(GameOptions.Antialiasing);
        view.ScreenSpaceAA = smooth switch
        {
            GameOptions.Fxaa => Viewport.ScreenSpaceAAEnum.Fxaa,
            GameOptions.Smaa => Viewport.ScreenSpaceAAEnum.Smaa,
            _ => Viewport.ScreenSpaceAAEnum.Disabled,
        };
        view.Msaa3D = smooth switch
        {
            GameOptions.Msaa2 => Viewport.Msaa.Msaa2X,
            GameOptions.Msaa4 => Viewport.Msaa.Msaa4X,
            _ => Viewport.Msaa.Disabled,
        };
        view.UseTaa = smooth == GameOptions.Taa && by != GameOptions.Fsr2; // FSR 2 glättet selbst über die Zeit
    }

    /// <summary>In so viele Zellen teilt Godot den nahen Dunst; 64 × 64 ist seine Vorgabe.</summary>
    private static void FogCells(int level)
    {
        var (across, deep) = level switch { 1 => (40, 40), 3 => (128, 96), _ => (64, 64) };
        RenderingServer.EnvironmentSetVolumetricFogVolumeSize(across, deep);
    }

    // ---------------- Fenster ----------------

    private static void Place(Window window, OptionValues now, OptionValues before)
    {
        int mode = now.Int(GameOptions.WindowMode), screen = now.Int(GameOptions.Screen) - 1;
        bool moves = now[GameOptions.Screen] != before[GameOptions.Screen];
        if (moves && screen < 0) screen = DisplayServer.GetPrimaryScreen();
        bool framed = mode <= GameOptions.Borderless;
        if (framed && window.Mode != Window.ModeEnum.Windowed) window.Mode = Window.ModeEnum.Windowed;
        if (moves && screen < DisplayServer.GetScreenCount())
        {
            if (window.Mode != Window.ModeEnum.Windowed) window.Mode = Window.ModeEnum.Windowed; // im Vollbild lässt es sich nicht verschieben
            window.CurrentScreen = screen;
        }
        if (framed)
        {
            window.Borderless = mode == GameOptions.Borderless;
            var room = DisplayServer.ScreenGetUsableRect(window.CurrentScreen);
            window.Size = Fitting(now.Int(GameOptions.WindowSize), room.Size);
            if (!MouseCapture.Virtual || moves) window.Position = room.Position + (room.Size - window.Size) / 2;
        }
        else window.Mode = mode == GameOptions.Exclusive ? Window.ModeEnum.ExclusiveFullscreen : Window.ModeEnum.Fullscreen;
    }

    /// <summary>Die gewünschte Fenstergröße, notfalls verkleinert, damit das ganze Fenster samt Titelleiste auf den Bildschirm passt.</summary>
    public static Vector2I Fitting(int height, Vector2I room)
    {
        const int title = 32;
        var size = new Vector2(GameOptions.WidthFor(height), height);
        float shrink = Math.Min(1, Math.Min(room.X / size.X, (room.Y - title) / size.Y));
        return (Vector2I)(size * shrink).Floor();
    }
}
