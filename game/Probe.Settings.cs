using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Probe Settings (knapp drei Minuten): das Einstellungsfenster in beiden Menüs und bei mehreren Bildgrößen, jede Einstellung einmal umgestellt und an Godot
/// nachgelesen. Probe SettingsLevels (gut eine Minute) und SettingsLevelsFar (bis vier Minuten, vor allem Warten auf fernes Land): je Qualitätsstufe ein Bild
/// derselben Stelle an der Küste samt Bildrate. Gespeichert wird nichts (<see cref="GameSettings.ReadOnly"/>).
/// </summary>
public partial class Probe
{
    // ---------------- Fenster ----------------

    /// <summary>Vor der Welt: aus dem Hauptmenü, mit Maus und Tastatur bedient, in drei Bildgrößen.</summary>
    private async Task SettingsMenu()
    {
        var menu = _main.Menu ?? throw new Exception("kein Hauptmenü");
        await Until(() => menu.Scene.IsShown, 20, "die Kulisse steht");
        var window = GetWindow();
        var whole = window.Size;
        foreach (var size in new Vector2I[] { new(1280, 720), new(1024, 600) })
        {
            window.Size = size;
            await Seconds(0.4);
            InView(menu.Board, $"Hauptmenü {size.X}x{size.Y}");
            Shot($"einst_00_hauptmenue_{size.X}x{size.Y}");
        }
        window.Size = whole;
        await Seconds(0.3);
        await Click(Below<Button>(menu.Board).First(b => b.Text == "Einstellungen"));
        var screen = menu.OpenSettings();
        await Seconds(1);
        await EveryTab(screen, "menue");

        // Maus: Reiter, Pfeil, Regler, Schalter; das Rad rollt nur
        await Click(screen.TabButton(OptionTab.Graphics));
        var shadows = screen.Row(GameOptions.Shadows);
        await Click(shadows.Handles.Less);
        if (GameSettings.Shadows != GameOptions.HighShadows - 1) Fail($"Klick auf ◀: Schatten stehen auf {GameSettings.Shadows}");
        if (screen.QualityRow.At != -1) Fail("Nach einer einzelnen Änderung steht oben nicht „Eigene“");
        // Wo der Mauszeiger steht, fragt Godot bei einem Fenster das System; hier bleibt nur, den Eintritt selbst zu melden und zu prüfen, dass kein Knopf ihn schluckt
        shadows.EmitSignal(Control.SignalName.MouseEntered);
        if (!screen.Explanation.StartsWith("Schatten:")) Fail($"Überfahren zeigt die falsche Erklärung: {screen.Explanation}");
        foreach (var part in Below<Control>(shadows).Append(screen.Row(GameOptions.Fov).Handles.More).Append(screen.Row(GameOptions.AutoKnap).Handles.More))
            if (part.MouseFilter == Control.MouseFilterEnum.Stop) Fail($"Über {part.GetType().Name} verliert die Zeile die Maus");
        Shot("einst_05_eigene");
        await Click(screen.QualityRow.Handles.More);
        if (QualityPresets.Match(GameSettings.Options) != QualityPresets.Default) Fail("Von „Eigene“ geht es nicht zuerst zur nächstliegenden Stufe");
        await Click(screen.QualityRow.Handles.Less);
        if (QualityPresets.NameOf(GameSettings.Options) != "Mittel") Fail($"◀ an der Qualitätsstufe: {QualityPresets.NameOf(GameSettings.Options)}");
        await Click(screen.ResetButton);
        if (QualityPresets.NameOf(GameSettings.Options) != "Hoch") Fail("„Zurücksetzen“ stellt nicht auf „Hoch“");
        await Click(screen.TabButton(OptionTab.Display));
        await Click(screen.Row(GameOptions.Fov).Handles.More);
        if (GameSettings.Options[GameOptions.Fov] != 80) Fail($"Klick mitten auf den Regler: Sichtfeld {GameSettings.Options[GameOptions.Fov]} statt 80");
        var wheelOver = screen.Row(GameOptions.Fov).Handles.More.GetGlobalRect().GetCenter();
        int rolled = screen.Scroll.ScrollVertical;
        for (int i = 0; i < 3; i++)
        {
            MapMouse(wheelOver, MouseButton.WheelDown);
            MapMouse(wheelOver, MouseButton.WheelDown, false);
            await Seconds(0.1);
        }
        if (GameSettings.Options[GameOptions.Fov] != 80) Fail("Das Mausrad verstellt den Regler");
        if (screen.Scroll.ScrollVertical <= rolled) Fail("Das Mausrad rollt die Liste nicht, wenn es über einem Regler steht");
        await Click(screen.TabButton(OptionTab.Controls));
        await Click(screen.Row(GameOptions.AutoKnap).Handles.More);
        if (!GameSettings.AutoKnap) Fail("Klick auf den Schalter wirkt nicht");
        await Click(screen.ResetButton);
        if (GameSettings.AutoKnap) Fail("„Zurücksetzen“ lässt den Schalter an");

        // Tastatur
        foreach (string action in new[] { "ui_left", "ui_right", "ui_up", "ui_down", "ui_accept" })
        foreach (var key in InputMap.ActionGetEvents(action)) key.Device = -1;
        screen.ShowTab(OptionTab.Sound);
        await Seconds(0.1);
        screen.Row(GameOptions.MasterVolume).GrabFocus();
        MapKeyPress(Key.Left);
        await Seconds(0.1);
        MapKeyPress(Key.Down);
        await Seconds(0.1);
        MapKeyPress(Key.Left);
        await Seconds(0.1);
        if (GameSettings.Volume != 0.75f || GameSettings.NatureVolume != 0.95f) Fail($"Tasten: Lautstärke {GameSettings.Volume}, Natur {GameSettings.NatureVolume} statt 0,75 und 0,95");
        Shot("einst_06_tastatur");

        // „Bild ansehen“ nimmt das Fenster weg, ein Klick bringt es zurück; Esc schließt es
        await Click(screen.PeekButton);
        if (!screen.Peeking || screen.Frame.IsVisibleInTree()) Fail("„Bild ansehen“ nimmt das Fenster nicht weg");
        Shot("einst_07_bild_ansehen");
        MapMouse(new Vector2(300, 300), MouseButton.Left);
        MapMouse(new Vector2(300, 300), MouseButton.Left, false);
        await Seconds(0.2);
        if (screen.Peeking) Fail("Ein Klick bringt das Fenster nicht zurück");

        foreach (var (size, ui) in new (Vector2I, double)[] { (new(1280, 720), 1), (new(1024, 600), 1), (new(1600, 900), 2), (new(1920, 1080), 1.5) })
        {
            window.Size = size;
            GameSettings.Set(GameOptions.UiScale, ui);
            await Seconds(0.8);
            double fits = Math.Min(ui, Math.Max(1, Math.Min(size.X / 1280.0, size.Y / 720.0)));
            if (Math.Abs(window.ContentScaleFactor - fits) > 0.001) Fail($"{size}: Oberfläche {window.ContentScaleFactor} statt {fits:0.###}");
            await EveryTab(screen, $"{size.X}x{size.Y}_{ui * 100:0}");
        }
        window.Size = whole;
        Defaults();
        await Seconds(0.6);
        MapKeyPress(Key.Escape);
        await Seconds(0.2);
        if (IsInstanceValid(screen) && screen.Visible) Fail("Esc schließt die Einstellungen nicht");
        if (!menu.Board.IsVisibleInTree()) Fail("Nach den Einstellungen fehlt das Hauptmenü");
    }

    /// <summary>Jeder Reiter im Bild; keine Zeile zu breit, keine Erklärung zu lang.</summary>
    private async Task EveryTab(SettingsScreen screen, string end)
    {
        foreach (var tab in Enum.GetValues<OptionTab>())
        {
            screen.ShowTab(tab);
            await Seconds(0.25);
            InView(screen.Frame, $"{OptionTabs.NameOf(tab)} {end}");
            Shot($"einst_01_{(int)tab}_{tab}_{end}");
            var room = screen.Frame.Size;
            foreach (var option in GameOptions.All.Where(o => o.Tab == tab))
            {
                var row = screen.Row(option);
                row.GrabFocus();
                await Frame();
                if (!screen.Explanation.StartsWith(option.Name + ":")) Fail($"{option.Name}: Mit der Tastatur erreicht, steht rechts „{screen.Explanation}“");
                if (screen.Frame.Size != room) Fail($"{option.Name} {end}: Die Erklärung macht das Fenster größer ({room} → {screen.Frame.Size})");
                if (row.GetGlobalRect().End.X > screen.Scroll.GetGlobalRect().End.X + 0.5f) Fail($"{option.Name} {end}: Die Zeile ist breiter als die Liste");
                float wide = row.Handles.More.GetGlobalRect().End.X;
                for (int i = 0; i < option.Steps.Length; i++)
                {
                    row.Show(i);
                    await Frame();
                    if (Math.Abs(row.Handles.More.GetGlobalRect().End.X - wide) > 0.5f) Fail($"{option.Name} {end}: „{option.Steps[i].Text}“ schiebt die Zeile auseinander");
                    if (option.IsScale) i += Math.Max(0, option.Steps.Length / 8);
                }
            }
            screen.ShowTab(tab);
            await Frame();
        }
    }

    // ---------------- Im Spiel ----------------

    private async Task Settings(GameSession s)
    {
        s.SetInventoryOpen(false);
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        var home = s.Player.WorldPosition;
        Defaults();
        await Seconds(0.5);

        s.SetPaused(true);
        var pause = Below<Button>(s.Pause).First(b => b.Text == "Einstellungen");
        await Seconds(0.3);
        Shot("einst_10_pausenmenue");
        await Click(pause);
        var screen = s.Pause.OpenSettings();
        await Seconds(1);
        await EveryTab(screen, "pause");
        foreach (var option in GameOptions.All)
        {
            // jede Zeile einen Schritt und zurück; das Fenster selbst folgt erst nach einer Pause, bleibt hier also stehen
            var row = screen.Row(option);
            int at = row.At, by = at == 0 ? 1 : -1;
            row.Step(by);
            await Frame();
            if (row.At != at + by || GameSettings.Options[option] != option.Steps[at + by].Value) Fail($"{option.Name}: Die Zeile stellt nichts um");
            row.Step(-by);
            await Frame();
            if (row.At != at || GameSettings.Options[option] != option.Steps[at].Value) Fail($"{option.Name}: zurück geht es nicht");
        }
        await Click(screen.PeekButton);
        Shot("einst_11_bild_ansehen");
        MapKeyPress(Key.Escape);
        await Seconds(0.2);
        if (screen.Peeking || !screen.Visible) Fail("Esc beim Bildansehen: zurück zum Fenster, nicht ganz hinaus");
        MapKeyPress(Key.Escape);
        await Seconds(0.2);
        if (IsInstanceValid(screen) && screen.Visible || !pause.IsVisibleInTree()) Fail("Esc führt nicht zum Pausenmenü zurück");
        s.SetPaused(false);
        if (Only is not null && Want("English")) return; // was die Einstellungen bewirken, hängt nicht an der Sprache

        Part("Werte");
        await Values(s, home);
        Part("Blicke");
        await Looks(s, home);
        Part("Stufen");
        await EveryLevel(s);

        void Part(string name) => Note($"== {name}");
    }

    private static T Find<T>(Node top) where T : Node => AllBelow(top).OfType<T>().First();

    /// <summary>Jede Einstellung auf jede Stufe (bei Reglern auf einige) und an dem nachlesen, wovon sie abhängt.</summary>
    private async Task Values(GameSession s, Vec3d home)
    {
        var view = GetViewport();
        var window = GetWindow();
        var env = AllBelow(s).OfType<WorldEnvironment>().First(e => e.Environment.FogEnabled).Environment;
        var sun = Find<DirectionalLight3D>(s);
        var rays = Find<SunRays>(s);
        var corners = Find<CornerShade>(s);
        var sky = (ShaderMaterial)env.Sky.SkyMaterial;
        var camera = s.Player.Camera;
        var drops = AllBelow(s.Weather).OfType<MultiMeshInstance3D>().Select(m => m.Multimesh).MaxBy(m => m.InstanceCount)!;
        var puff = new CpuParticles3D { Amount = 20, Emitting = false };
        AddChild(puff);
        int cx = (int)Math.Floor(home.X) >> 5, cz = (int)Math.Floor(home.Z) >> 5;
        bool Land(int far) => Enumerable.Range(0, 8).Any(y => s.Client.World.HasChunk(new ChunkPos(cx + far, y, cz)));
        bool Loud(string bus, double v) => AudioServer.GetBusIndex(bus) is var i && (v == 0 ? AudioServer.IsBusMute(i) : !AudioServer.IsBusMute(i) && Near(AudioServer.GetBusVolumeDb(i), Mathf.LinearToDb(v)));
        float Water(string name) => BlockMaterials.Liquid.GetShaderParameter(name).AsSingle();
        bool Near(double a, double b) => Math.Abs(a - b) < 1e-3;

        // zwei Boote mit Scheinwerfer für die beweglichen Lichter: irgendwo nahe, es geht nur darum, dass sie leuchten
        int[] boats = [.. new[] { 6, 12 }.Select(z => s.Server!.SpawnBoatForTest(BoatKind.Electric, new Vec3d(home.X + z, home.Y + 1, home.Z + 8), 0))];
        await Until(() => boats.All(b => s.Client.Boats.ContainsKey(b)), 5, "zwei Boote stehen da");
        void Lamps()
        {
            foreach (int id in boats)
                if (s.Client.Boats.TryGetValue(id, out var b) && (b.Flags & BoatFlags.Lamp) == 0) b.Apply(new BoatStateMsg(id, BoatFlags.Lit | BoatFlags.Lamp, (byte)b.Step, (byte)b.Added, 1, 0.7f, 0, [int.MaxValue]));
        }

        var checks = new Dictionary<GameOption, Func<double, Task<bool>>>
        {
            [GameOptions.ViewDistance] = async v =>
            {
                double from = Time.GetTicksMsec();
                while (Time.GetTicksMsec() - from < 30000 && !(Land((int)v - 1) && !Land((int)v + 4))) await Seconds(0.1);
                Note($"  Sichtweite {v}: nach {(Time.GetTicksMsec() - from) / 1000:0.0} s ist das Land da und was zu weit weg ist fort");
                return s.Client.ViewDistance == v && Near(camera.Far, v * 32 * 1.1) && env.FogDepthEnd <= v * 32 && sun.DirectionalShadowMaxDistance <= v * 32 && Land((int)v - 1) && !Land((int)v + 4);
            },
            [GameOptions.FarLand] = async v =>
            {
                double from = Time.GetTicksMsec();
                while (Time.GetTicksMsec() - from < 60000 && !(s.FarLand.Settled && s.FarLand.ShownForTest > 0 == v > 0)) await Seconds(0.1);
                await Seconds(0.1);
                float end = (float)Math.Max(v, s.Client.ViewDistance * 32);
                Note($"  Fernsicht {v}: nach {(Time.GetTicksMsec() - from) / 1000:0.0} s fertig, {s.FarLand.ShownForTest} Kacheln");
                return s.FarLand.Settled && s.FarLand.ShownForTest > 0 == v > 0 && Math.Abs(camera.Far - end * 1.1f) < 0.1f && Math.Abs(env.FogDepthEnd - end * 0.95f) < 0.1f
                    && BlockMaterials.Opaque.GetShaderParameter("far_sight").AsSingle() > 0 == v > 0;
            },
            [GameOptions.FarDetail] = async v =>
            {
                GameSettings.Set(GameOptions.FarLand, 1024);
                await Frame();
                await Until(() => s.FarLand.Settled, 60, "Fernland vollständig");
                Note($"  Feinheit {v}: {s.FarLand.ShownForTest} Kacheln");
                var feet = s.Player.WorldPosition.ToBlockPos();
                return Math.Abs(s.FarLand.ShownForTest - Core.World.FarLand.Around(feet.X, feet.Z, 1024, (int)v).Count) <= 12; // ausgewählt wird nur alle paar Schritte
            },
            [GameOptions.RenderScale] = v => Now(Near(view.Scaling3DScale, v) && view.Scaling3DMode == (v < 1 ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear)),
            [GameOptions.Upscaler] = v => Now((int)view.Scaling3DMode == (int)v),
            [GameOptions.Sharpness] = v => Now(Near(view.FsrSharpness, 2 - 2 * v)),
            [GameOptions.Antialiasing] = v => Now(view.ScreenSpaceAA == (v == 1 ? Viewport.ScreenSpaceAAEnum.Fxaa : v == 2 ? Viewport.ScreenSpaceAAEnum.Smaa : Viewport.ScreenSpaceAAEnum.Disabled)
                && view.Msaa3D == (v == 3 ? Viewport.Msaa.Msaa2X : v == 4 ? Viewport.Msaa.Msaa4X : Viewport.Msaa.Disabled) && view.UseTaa == (v == 5)),
            [GameOptions.Shadows] = v => Now(sun.ShadowEnabled == v > 0 && (v == 0 || Near(sun.DirectionalShadowMaxDistance, RenderTuning.Shadow.Reach) && RenderTuning.Shadow.Reach > 0)
                && WorldRenderer.ShadowChunks == (v == 0 ? 0 : (RenderTuning.Shadow.Reach + 31) / 32 + 1)),
            [GameOptions.CornerShade] = v => Now(corners.Visible == v > 0),
            [GameOptions.Glow] = v => Now(env.GlowEnabled == v > 0 && (v == 0 || Near(env.GlowIntensity, v))),
            [GameOptions.FogLight] = v => Now(env.VolumetricFogEnabled == v > 0),
            [GameOptions.SunRays] = v => Now(rays.Samples == new[] { 0, 16, 36, 80 }[(int)v] && rays.Visible == v > 0),
            [GameOptions.Vignette] = v => Now(AllBelow(s).OfType<Vignette>().Single().Visible == v > 0),
            [GameOptions.MovingLights] = async v =>
            {
                for (int i = 0; i < 20; i++) { Lamps(); await Frame(); }
                bool Shines(string lamp) => BlockMaterials.Opaque.GetShaderParameter(lamp).AsVector4().W > 0;
                return Shines("boat_lamp0") == v > 0 && Shines("boat_lamp1") == v > 1;
            },
            [GameOptions.Reflection] = v => Now(Near(Water("reflect_steps"), v)),
            [GameOptions.Glint] = v => Now(Water("sun_glint") > 0 == v > 0),
            [GameOptions.Sway] = v => Now(Near(BlockMaterials.Opaque.GetShaderParameter("wind_strength").AsSingle(), BlockMaterials.WindVelocity.Length() / 12 * v) && BlockMaterials.WindVelocity.Length() > 0),
            [GameOptions.Particles] = async v =>
            {
                var late = new CpuParticles3D { Amount = 40, Emitting = false }; // eine Quelle, die erst danach dazukommt
                AddChild(late);
                await Frame();
                bool right = puff.Amount == Math.Max(1, Mathf.RoundToInt(20 * v)) && late.Amount == Math.Max(1, Mathf.RoundToInt(40 * v))
                    && (drops.VisibleInstanceCount == (int)(drops.InstanceCount * v) || v == 1 && drops.VisibleInstanceCount < 0);
                late.QueueFree();
                return right;
            },
            [GameOptions.Clouds] = v => Now(Math.Max(sky.GetShaderParameter("cloud_cover_here").AsSingle(), sky.GetShaderParameter("cirrus_cover").AsSingle()) > 0 == v > 0 && // an manchem Tag ziehen nur Schleierwolken
                 sky.GetShaderParameter("cloud_layers").AsInt32() == (v == 1 ? 3 : 5)),
            [GameOptions.Uploads] = v => Now(RenderTuning.UploadTime == v),
            [GameOptions.FarAnimals] = v => Now(RenderTuning.AnimalPause.Far == new[] { 0.2, 0.08, 0.02 }[(int)v]),
            [GameOptions.WindowMode] = async v =>
            {
                if (v > GameOptions.Borderless && window.CurrentScreen == DisplayServer.GetPrimaryScreen()) return Skip("Vollbild: nur auf dem zweiten Bildschirm, hier ist keiner");
                await Seconds(0.8);
                var room = DisplayServer.ScreenGetSize(window.CurrentScreen);
                return (int)v switch
                {
                    GameOptions.Windowed => window.Mode == Window.ModeEnum.Windowed && !window.Borderless,
                    GameOptions.Borderless => window.Mode == Window.ModeEnum.Windowed && window.Borderless,
                    GameOptions.Fullscreen => window.Mode == Window.ModeEnum.Fullscreen && window.Size.X == room.X,
                    _ => window.Mode == Window.ModeEnum.ExclusiveFullscreen && window.Size.X == room.X,
                };
            },
            [GameOptions.WindowSize] = async v =>
            {
                await Seconds(0.8);
                var fits = OptionApply.Fitting((int)v, DisplayServer.ScreenGetUsableRect(window.CurrentScreen).Size);
                Note($"  Fenstergröße {GameOptions.WidthFor((int)v)} × {v}: {window.Size.X} × {window.Size.Y}");
                return window.Size == fits && (v > 900 || window.Size.Y == v);
            },
            [GameOptions.Screen] = async v =>
            {
                // nie auf den Hauptbildschirm: Dort arbeitet jemand
                if ((int)v - 1 == DisplayServer.GetPrimaryScreen() || v == 0 || v > DisplayServer.GetScreenCount()) return true;
                await Seconds(0.8);
                return window.CurrentScreen == (int)v - 1;
            },
            [GameOptions.VSync] = v =>
            {
                var got = DisplayServer.WindowGetVsyncMode();
                Note($"  VSync {GameOptions.VSync.Steps[(int)v].Text}: {got}");
                return Now((int)got == (int)v);
            },
            [GameOptions.MaxFps] = async v =>
            {
                if (Engine.MaxFps != (v > 360 ? 0 : (int)v)) return false;
                if (v > 90) return true;
                double rate = 1000 / (await StartFrames(1)).Mean;
                Note($"  höchstens {v} Bilder/s: {rate:0.0} gemessen");
                return rate < v * 1.07 && rate > v * 0.8; // gemessen wird nur eine Sekunde: Bei 30 macht ein Bild mehr oder weniger schon 3 % aus, 31,5 kamen vor
            },
            [GameOptions.Fov] = v => Now(Near(camera.Fov, v)),
            [GameOptions.UiScale] = async v =>
            {
                await Seconds(0.6);
                return Near(window.ContentScaleFactor, GameOptions.FittingUi(v, window.Size.X, window.Size.Y));
            },
            [GameOptions.OutlineWidth] = v => Now(v > 0 == s.Player.Outline.Mesh is not null),
            [GameOptions.OutlineColor] = v => Now(s.Player.Outline.Mesh is { } m && m.SurfaceGetMaterial(0) is StandardMaterial3D look && (look.AlbedoColor.V > 0.5f) == v > 0),
            [GameOptions.Dizziness] = async v =>
            {
                float most = 0;
                for (int i = 0; i < 20; i++)
                {
                    s.Player.Tipsy = 1;
                    await Frame();
                    most = Math.Max(most, Math.Abs(camera.Rotation.Z));
                }
                s.Player.Tipsy = 0;
                return most > 0 == v > 0;
            },
            [GameOptions.Language] = v => Now(Lang.Current == GameLanguage.English == v > 0 && s.Pause.Atr("Einstellungen") == (v > 0 ? "Settings" : "Einstellungen")),
            [GameOptions.Brightness] = v => Now(Near(env.AdjustmentBrightness, v)),
            [GameOptions.Gamma] = v => Now(env.AdjustmentColorCorrection is not null == (v != 1)),
            [GameOptions.Contrast] = v => Now(Near(env.AdjustmentContrast, 1.06 * v)),
            [GameOptions.Saturation] = v => Now(v == 0 ? env.AdjustmentSaturation == 0 : Near(env.AdjustmentSaturation / v, 1.12) || env.AdjustmentSaturation / v is > 1 and < 1.5),
            [GameOptions.Sepia] = v => Now(env.AdjustmentColorCorrection is not null == v > 0),
            [GameOptions.MasterVolume] = v => Now(Loud("Master", v)),
            [GameOptions.NatureVolume] = v => Now(Loud("Natur", v)),
            [GameOptions.HandlingVolume] = v => Now(Loud("Bedienung", v)),
            [GameOptions.MusicVolume] = v => Now(Loud("Musik", v)),
            [ComfortOptions.WeatherVolume] = v => Now(Loud("Wetter", v) && Loud("Draußen", v)),
            [ComfortOptions.BeastVolume] = v => Now(Loud("Tiere", v)),
            [ComfortOptions.MachineVolume] = v => Now(Loud("Maschinen", v)),
            [ComfortOptions.WeaponVolume] = v => Now(Loud("Waffen", v)),
            [ComfortOptions.InstrumentVolume] = v => Now(Loud("Instrumente", v)),
            [ComfortOptions.StepVolume] = v => Now(Loud("Schritte", v)),
            [ComfortOptions.SoundTexts] = async v =>
            {
                s.Hud.Hear(Core.Audio.Sound.CallBear, s.Player.Body.Eye + new Vec3d(5, 0, 0));
                await Frame();
                return s.Hud.Cues.Count > 0 == v > 0;
            },
            [ComfortOptions.CrossShape] = v => Now(s.Hud.CrossForTest.Size == default == (v == ComfortOptions.CrossNone)),
            [ComfortOptions.CrossSize] = v => Now(Near(s.Hud.CrossForTest.Size.X, Ui.PaintedBox.Texture(Core.Painting.Glyphs.Cross(ComfortOptions.CrossPlus)!).GetWidth() * v)),
            [ComfortOptions.CrossColor] = v => Now(s.Hud.CrossForTest.Tint is var c && ComfortOptions.CrossColors[(int)v] is var (r, g, b) && Near(c.R, r) && Near(c.G, g) && Near(c.B, b)),
            [ComfortOptions.ColorAid] = v => Now(Ui.ColorAid.IsOn == v > 0),
            [ComfortOptions.ColorAidStrength] = async v =>
            {
                GameSettings.Set(ComfortOptions.ColorAid, ComfortOptions.GreenWeak);
                await Frame();
                return Near(Ui.ColorAid.Green.X, ColorAidMath.Matrix(ComfortOptions.GreenWeak, (float)v)[3]);
            },
            [ComfortOptions.InvertMouse] = async v =>
            {
                double pitch = s.Player.Body.Pitch;
                Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Relative = new Vector2(0, 40) });
                await Seconds(0.1);
                double by = s.Player.Body.Pitch - pitch;
                s.Player.Body.Pitch = pitch;
                return by > 0 == v > 0 && by != 0;
            },
            [ComfortOptions.SneakToggle] = async v =>
            {
                await Seconds(0.1);
                return s.Player.SneakOn is not null == v > 0;
            },
            [GameOptions.MouseSpeed] = async v =>
            {
                double yaw = s.Player.Body.Yaw;
                Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Relative = new Vector2(100, 0) });
                await Seconds(0.1);
                Note($"  Tempo der Maus {v}: gedreht {yaw - s.Player.Body.Yaw:0.0000}, erwartet {100 * v:0.0000}, von {yaw:0.0000}");
                return Near(yaw - s.Player.Body.Yaw, 100 * v);
            },
            [GameOptions.AutoKnap] = v => Now(s.Player.KnapAuto == v > 0),
            [GameOptions.AutoClay] = v => Now(s.Player.ClayMode == WorkMode.ClayAuto == v > 0),
            [GameOptions.AutoSmith] = v => Now(s.Player.SmithMode == SmithMode.Auto == v > 0),
        };
        AddShownChecks(checks, s);
        AddPadChecks(checks, s); // Probe.PadOptions.cs

        foreach (var option in GameOptions.All)
        {
            if (!checks.TryGetValue(option, out var check))
            {
                Fail($"{option.Name}: keine Prüfung");
                continue;
            }
            Defaults();
            if (option == GameOptions.Upscaler || option == GameOptions.Sharpness) GameSettings.Set(GameOptions.RenderScale, 0.5);
            if (option != GameOptions.FarLand) GameSettings.Set(GameOptions.FarLand, 0); // sonst geht der Dunst nicht mit der Sichtweite
            if (option == GameOptions.MaxFps) GameSettings.Set(GameOptions.VSync, GameOptions.VSyncOff);
            // beide Enden und die Mitte, wenn es viele Stufen sind; zuletzt die Vorgabe
            int last = option.Steps.Length - 1;
            int[] steps = option.IsScale && option != GameOptions.MaxFps ? [0, last / 2, last] : [.. Enumerable.Range(0, last + 1)];
            if (option == GameOptions.ViewDistance) steps = [0, 9]; // 2 Chunks: Da reichen auch die Schatten nicht weiter
            var wrong = new List<string>();
            foreach (int step in steps.Append(option.Nearest(option.Default)))
            {
                GameSettings.Set(option, option.Steps[step].Value);
                for (int i = 0; i < 4; i++) await Frame();
                if (!await check(option.Steps[step].Value)) wrong.Add(option.Steps[step].Text);
            }
            if (wrong.Count > 0) Fail($"{option.Name} kommt nicht an: {string.Join(", ", wrong)}");
            else Note($"{option.Name}: angekommen");
        }
        Defaults();
        puff.QueueFree();
        foreach (int id in boats) s.Server!.RemoveBoatForTest(id);
        await Seconds(0.6);

        static Task<bool> Now(bool right) => Task.FromResult(right);
        bool Skip(string why)
        {
            Note("  übersprungen, " + why);
            return true;
        }
    }

    /// <summary>Was die Anzeige zeigt, und was man per Antippen tut.</summary>
    private void AddShownChecks(Dictionary<GameOption, Func<double, Task<bool>>> checks, GameSession s)
    {
        // Etwas im Blick haben, ohne Fenster davor
        async Task Look()
        {
            s.Player.Body.Pitch = -0.9;
            await Seconds(0.3);
        }
        checks[GameOptions.FpsShown] = v => Task.FromResult(s.Hud.FpsSeen == v > 0);
        // Die Tafel richtet sich zweimal je Sekunde nach den Einstellungen
        async Task<bool> Soon(Func<bool> right)
        {
            for (int i = 0; i < 20 && !right(); i++) await Seconds(0.1);
            return right();
        }
        checks[GameOptions.Backups] = v => Task.FromResult(s.Server!.BackupPlan.Count == (int)v);
        checks[GameOptions.BackupEvery] = v => Task.FromResult(s.Server!.BackupPlan.Interval == TimeSpan.FromMinutes(v));
        checks[GameOptions.InfoBoard] = v => Soon(() => s.Hud.BoardText.Length > 0 == v > 0);
        checks[GameOptions.InfoCorner] = v => Soon(() =>
        {
            var middle = s.Hud.PlacesForTest().Board.GetCenter();
            var screen = GetViewport().GetVisibleRect().Size;
            bool right = v is GameOptions.TopRight or GameOptions.BottomRight, bottom = v is GameOptions.BottomRight or GameOptions.BottomLeft;
            return middle != default && middle.X > screen.X / 2 == right && middle.Y > screen.Y / 2 == bottom;
        });
        checks[GameOptions.LookInfo] = async v =>
        {
            await Look();
            return s.Hud.PlacesForTest().LookAt.HasArea() == v > 0;
        };
        checks[GameOptions.Coordinates] = async v =>
        {
            await Seconds(0.1);
            return s.Hud.PlaceText.Length > 0 == v > 0;
        };
        checks[GameOptions.Hints] = async v =>
        {
            await Look();
            return s.Hud.HintText.Length > 0 == v > 0;
        };
        checks[GameOptions.SprintToggle] = async v =>
        {
            await KeyHit(Key.Ctrl);
            await Seconds(0.1);
            bool on = s.Player.SprintOn;
            if (on) await KeyHit(Key.Ctrl); // wieder aus
            return on == v > 0;
        };
        checks[GameOptions.AutoRefill] = async v =>
        {
            await Seconds(0.3); // die Nachricht geht erst zum Server
            return s.Server!.RefillForTest("Probe") == v > 0;
        };
    }

    // ---------------- Bilder ----------------

    /// <summary>Was man sehen muss: eine kleine Baustelle auf der Wiese, dieselbe Stelle mit den Einstellungen, die das Bild verändern.</summary>
    private async Task Looks(GameSession s, Vec3d home)
    {
        var feet = home.ToBlockPos();
        var build = new List<(BlockPos, ushort)>();
        for (int x = -4; x <= 4; x++)
        for (int z = -9; z <= -1; z++)
        {
            build.Add((feet.Offset(x, -1, z), z < -3 ? BlockIds.Planks : BlockIds.Granite));
            for (int y = 0; y <= 4; y++)
            {
                bool wall = z == -9 && y < 4 || x == -4 && z < -4 && y < 3 || x == 2 && z == -8 && y < 2 || x is 3 or 4 && z == -8 && y == 0;
                build.Add((feet.Offset(x, y, z), wall ? y == 1 && z == -9 ? BlockIds.Planks : BlockIds.Granite : (ushort)0));
            }
        }
        build.Add((feet.Offset(-1, 0, -6), BlockIds.Anvil));
        build.Add((feet.Offset(1, 0, -5), BlockIds.Granite));
        s.Server!.SetBlocks([.. build]);
        s.Client.SendChat($"/tp {feet.X + 0.5} {feet.Y + 0.1} {feet.Z + 0.5}".Replace(',', '.'));
        s.Client.SendChat("/gib steinaxt");
        await Seconds(1.5);
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (0, -0.3);
        await Seconds(0.5);
        Image? plain = null;
        await Look("20_vorgabe");
        plain = Site();
        foreach (int level in new[] { 0, 2 }) await Look($"21_raumschatten_{level}", (GameOptions.CornerShade, level));
        await Look("20_vorgabe_wieder");
        if (Differs("zurück zur Vorgabe") > 0.6) Fail("Nach den Raumschatten sieht die Vorgabe anders aus als davor");
        for (int level = 0; level < GameOptions.Shadows.Steps.Length; level++) await Look($"22_schatten_{level}", (GameOptions.Shadows, level));
        await Look("23_gamma_hell", (GameOptions.Gamma, 1.5));
        await Look("23_gamma_dunkel", (GameOptions.Gamma, 0.7));
        await Look("23_sepia", (GameOptions.Sepia, 1));
        await Look("23_schwarzweiss", (GameOptions.Saturation, 0));
        await Look("23_kontrast", (GameOptions.Contrast, 1.4));
        await Look("23_heller", (GameOptions.Brightness, 1.3));
        foreach (int fov in new[] { 50, 90, 110 }) await Look($"24_sichtfeld_{fov}", (GameOptions.Fov, fov));
        await Look("25_aufloesung_25", (GameOptions.RenderScale, 0.25));
        await Look("25_aufloesung_50_einfach", (GameOptions.RenderScale, 0.5), (GameOptions.Upscaler, 0));
        await Look("25_aufloesung_50_fsr1", (GameOptions.RenderScale, 0.5));
        await Look("25_aufloesung_50_fsr2", (GameOptions.RenderScale, 0.5), (GameOptions.Upscaler, 2));
        await Look("25_aufloesung_200", (GameOptions.RenderScale, 2));
        for (int kind = 1; kind <= 5; kind++) await Look($"26_glaettung_{kind}", (GameOptions.Antialiasing, kind));

        // Rahmen am Block, ganz nah
        s.Player.Body.Yaw = -0.35;
        s.Player.Body.Pitch = -0.32;
        s.Client.SendChat($"/tp {feet.X + 0.5} {feet.Y + 0.1} {feet.Z - 1.5}".Replace(',', '.'));
        await Seconds(0.6);
        if (s.Player.Target is null) Fail("Kein Block im Blick, der Rahmen ist nicht zu sehen");
        foreach (var (width, color) in new[] { (0, 0), (1, 0), (2, 1), (4, 2), (4, 3), (4, 4) }) await Look($"27_rahmen_{width}_{color}", (GameOptions.OutlineWidth, width), (GameOptions.OutlineColor, color));

        // Himmel, Strahlen und Dunst am Abend, Blick zur Sonne; dann Regen
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        s.Client.SendChat("/zeit 17");
        await Seconds(1.5);
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (Math.PI / 2, 0.12);
        await Seconds(0.5);
        foreach (int level in new[] { 0, 1, 2, 3 }) await Look($"28_strahlen_{level}", (GameOptions.SunRays, level));
        foreach (int level in new[] { 0, 1, 2 }) await Look($"29_wolken_{level}", (GameOptions.Clouds, level));
        s.Client.SendChat("/zeit 10");
        s.Client.SendChat("/wetter regen");
        await Seconds(6);
        await Look("30_regen_voll");
        await Look("30_regen_wenig", (GameOptions.Particles, 0.1));
        await Look("30_regen_ohne_wolken", (GameOptions.Clouds, 0));
        s.Client.SendChat("/wetter klar");
        await Seconds(1);

        async Task Look(string name, params (GameOption Option, double Value)[] with)
        {
            Defaults();
            foreach (var (option, value) in with) GameSettings.Set(option, value);
            await Seconds(0.5);
            Shot("einst_" + name);
            // bei stehendem Blick auf die Baustelle muss man jede dieser Einstellungen sehen; ohne Änderung rückt nur die Sonne ein wenig (um 0,3)
            if (plain is null || with.Length == 0 || name[0] != '2' || name[1] > '6') return;
            double off = Differs(name);
            if (with[0].Option == GameOptions.Shadows && with[0].Value >= 3) return; // ab „mittel“ ist nur noch die Ferne anders
            if (off < (with[0].Option == GameOptions.Shadows || with[0].Option == GameOptions.CornerShade ? 0.4 : 0.7)) Fail($"{name}: im Bild ist nichts davon zu sehen ({off:0.00})");
        }

        // Boden, Wand und Amboss, ohne wehendes Gras, Himmel und Hand
        Image Site()
        {
            var img = GetViewport().GetTexture().GetImage();
            var part = img.GetRegion(new Rect2I(img.GetWidth() * 15 / 100, img.GetHeight() * 15 / 100, img.GetWidth() * 53 / 100, img.GetHeight() * 45 / 100));
            part.Convert(Image.Format.Rgb8);
            return part;
        }

        // Mittlerer Unterschied zur Vorgabe in 256steln
        double Differs(string what)
        {
            byte[] a = plain!.GetData(), b = Site().GetData();
            double off = 0, darker = 0;
            for (int i = 0; i < a.Length; i++) (off, darker) = (off + Math.Abs(a[i] - b[i]), darker + a[i] - b[i]);
            Note($"  {what}: Unterschied {off / a.Length:0.00}, dunkler um {darker / a.Length:0.00}");
            return off / a.Length;
        }
    }

    /// <summary>Kommt jede Qualitätsstufe als Ganzes an? Nur nachlesen, auf das Land wartet hier niemand.</summary>
    private async Task EveryLevel(GameSession s)
    {
        var view = GetViewport();
        var sun = Find<DirectionalLight3D>(s);
        var corners = Find<CornerShade>(s);
        for (int level = 0; level < QualityPresets.Names.Length; level++)
        {
            GameSettings.SetQuality(level);
            for (int i = 0; i < 4; i++) await Frame();
            double Want(GameOption option) => QualityPresets.Table.First(t => t.Option == option).Values[level];
            bool right = QualityPresets.Match(GameSettings.Options) == level && s.Client.ViewDistance == Want(GameOptions.ViewDistance)
                && Math.Abs(view.Scaling3DScale - Want(GameOptions.RenderScale)) < 1e-3 && corners.Visible == Want(GameOptions.CornerShade) > 0
                && sun.ShadowEnabled == Want(GameOptions.Shadows) > 0 && (!sun.ShadowEnabled || sun.DirectionalShadowMaxDistance == RenderTuning.ShadowAt((int)Want(GameOptions.Shadows)).Reach);
            if (right) Note($"Qualitätsstufe {QualityPresets.Names[level]}: angekommen");
            else Fail($"Qualitätsstufe {QualityPresets.Names[level]} kommt nicht an");
        }
        Defaults();
        await Seconds(0.3);
    }

    /// <summary>Von der Vorgabe abwärts; jede Stufe sieht weniger weit als die davor, gewartet wird also nur einmal.</summary>
    private Task SettingsLevels(GameSession s) => Levels(s, [4, 3, 2, 1, 0], 90);

    /// <summary>Die beiden Stufen über der Vorgabe: So weit draußen entsteht das Land erst.</summary>
    private Task SettingsLevelsFar(GameSession s) => Levels(s, [6, 5], 200);

    /// <summary>Vor der Küste, wo man weit sieht, in mehreren Qualitätsstufen: ein Bild und was es kostet, ohne Bremse durch den Bildschirm.</summary>
    /// <param name="longest">So lange (Sekunden) wird höchstens auf Land gewartet.</param>
    private async Task Levels(GameSession s, int[] levels, double longest)
    {
        var home = s.Player.WorldPosition;
        if (OpenCoast(s.Server!.Generator, (int)home.X, (int)home.Z) is not { } c)
        {
            Fail("keine Küste");
            return;
        }
        var at = new Vec3d(c.Beach.X + c.DirX * 25, WorldConstants.SeaLevel + 9, c.Beach.Z + c.DirZ * 25);
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        s.SetInventoryOpen(false);
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        foreach (int level in levels)
        {
            Defaults();
            GameSettings.SetQuality(level);
            GameSettings.Set(GameOptions.VSync, GameOptions.VSyncOff);
            await Seconds(0.2);
            double load = await ReachPlace(s, at, longest);
            for (; load < longest && s.Renderer.UnfinishedForTest > 0; load += 0.1) await Seconds(0.1);
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (Math.Atan2(c.DirX, c.DirZ) + 0.5, -0.16);
            await Seconds(1.5);
            var cost = await MeasureLoad(viewport, 2);
            Note($"kueste {QualityPresets.Names[level],-13} ({s.Client.ViewDistance * 32} Blöcke, {(load < longest ? $"da nach {load:0} s" : "noch nicht alles da")}) {cost}");
            await Hitches(s, $"kueste {QualityPresets.Names[level]}", 5, _ => { });
            Shot($"einst_40_kueste_{level}_{QualityPresets.Names[level].Replace(' ', '_')}");
        }
        Defaults();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        await ReachPlace(s, home);
    }
}
