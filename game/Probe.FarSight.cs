using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;

namespace Selfcraft.Game;

/// <summary>
/// Probe FarSight: dasselbe Bild je Sichtweite, um das Fernland mit dem echten Land zu vergleichen. Stellen und Werte wie in <c>PerfBaseline</c> (Wiese, Wald, Berg,
/// Flugstart), je vier Bilder ohne Anzeigen, Wolken, Wind und Tiere, aus Augenhöhe und von 35 Blöcken höher, vor und hinter sich (<c>sicht_Ort_Nr_Sicht.png</c>).
/// Dazu an jeder Stelle die Kosten je Bild (nur ohne VSync). SELFCRAFT_SICHT: Sichtweiten, mit Komma (Vorgabe 8); SELFCRAFT_PERF_SEK: Dauer je Messung;
/// SELFCRAFT_SICHT_NAH: nahe Ausschnitte, je „Ort,Drehung,Neigung,Sichtfeld“, mit Strichpunkt (<c>nah_Ort_Nr_Sicht.png</c>).
/// </summary>
public partial class Probe
{
    private async Task<GameSession> FarSight(GameSession s)
    {
        var sights = PerfEnv("SELFCRAFT_SICHT", "8").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToList();
        double seconds = double.Parse(PerfEnv("SELFCRAFT_PERF_SEK", "8"), CultureInfo.InvariantCulture);
        var viewport = GetViewport().GetViewportRid();
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        RenderingServer.FramePreDraw += PerfPreDraw;
        RenderingServer.FramePostDraw += PerfPostDraw;
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        try
        {
            s.SetInventoryOpen(false);
            await PerfSettings();
            GameSettings.Set(GameOptions.ViewDistance, sights[0]);
            PerfMachine();
            Note($"Feinheit der Ferne {GameSettings.Options[GameOptions.FarDetail]:0}");
            await PerfReady(s);
            var gen = s.Server!.Generator;
            var home = s.Player.WorldPosition;
            PerfClear(s, 10);
            var places = MeasuredPlaces(gen, home);
            places.Add(("Berg", Peak(gen, home, 3000), Math.PI + 0.4, -0.08));
            foreach (int sight in sights)
            {
                // Beim Wechsel der Sichtweite bleiben die geladenen Chunks stehen: erst weit weg, sonst sähe man an der neuen Stelle noch das alte echte Land
                GameSettings.Set(GameOptions.ViewDistance, sight);
                await PerfArrive(s, home + new Vec3d(-6000, 60, -6000), 0, 0, $"weit weg, Sichtweite {sight}");
                foreach (var (key, place) in new[] { ("wiese", "Wiese am Start"), ("wald", "Wald"), ("berg", "Berg"), ("flug", "") })
                {
                    var at = places.FirstOrDefault(p => p.Name == place);
                    if (key == "flug")
                    {
                        // der Anfang des Flugs der Leistungsmessung: 600 Blöcke östlich, 1500 südlich, 20 über dem Boden
                        double x = home.X + 600, z = home.Z + 1500;
                        at = ("Flug", new Vec3d(x, Math.Max(gen.SurfaceHeight((int)x, (int)z), Core.World.WorldConstants.SeaLevel) + 21, z), -Math.PI / 2, -0.15);
                    }
                    if (at.Name is null) continue;
                    PerfClear(s, 10);
                    await PerfArrive(s, at.At, at.Yaw, at.Pitch, $"{at.Name}, Sichtweite {sight}");
                    await FarSightPictures(s, key, at.At, at.Yaw, at.Pitch, sight);
                    double yaw = at.Yaw;
                    await PerfMeasure(s, viewport, $"{key}_{sight}", false, seconds, (dt, t) => s.Player.Body.Yaw = yaw + t / seconds * Math.PI * 2);
                    (s.Player.Body.Yaw, s.Player.Body.Pitch) = (at.Yaw, at.Pitch);
                }
            }
            GameSettings.Set(GameOptions.ViewDistance, sights[0]);
            await PerfArrive(s, home, 0, -0.1, "zurück");
        }
        finally
        {
            RenderingServer.FramePreDraw -= PerfPreDraw;
            RenderingServer.FramePostDraw -= PerfPostDraw;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            GetWindow().Mode = Window.ModeEnum.Windowed;
        }
        return s;
    }

    private async Task FarSightPictures(GameSession s, string place, Vec3d at, double yaw, double pitch, int sight)
    {
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        var animals = Find<World.EntityRenderer>(s);
        var (clouds, sway) = (GameSettings.Options[GameOptions.Clouds], GameSettings.Options[GameOptions.Sway]);
        var eye = s.Player.GetChildren().OfType<Camera3D>().First();
        var camera = new Camera3D { Fov = eye.Fov, Near = eye.Near, Far = eye.Far };
        s.AddChild(camera);
        GameSettings.Set(GameOptions.Clouds, 0);
        GameSettings.Set(GameOptions.Sway, 0);
        animals.Visible = false;
        layers.ForEach(l => l.Visible = false);
        async Task Take(string name, double up, double turn, double tilt, float fov)
        {
            camera.Current = true;
            camera.Fov = fov;
            camera.Position = s.Renderer.ToLocal(at + new Vec3d(0, up, 0));
            camera.Rotation = new Vector3((float)tilt, (float)(yaw + turn), 0);
            await Seconds(1.5);
            (await Picture()).SavePng(System.IO.Path.Combine(_dir, name + ".png"));
        }
        try
        {
            int n = 0;
            foreach (var (up, turn, tilt) in new[] { (1.62, 0.0, pitch), (1.62, Math.PI, pitch), (35.0, 0.0, -0.2), (35.0, Math.PI, -0.2) })
                await Take($"sicht_{place}_{n++}_{sight}", up, turn, tilt, eye.Fov);
            int m = 0;
            foreach (var spec in PerfEnv("SELFCRAFT_SICHT_NAH", "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(',')))
                if (spec[0] == place)
                    await Take($"nah_{place}_{m++}_{sight}", 35, double.Parse(spec[1], CultureInfo.InvariantCulture), double.Parse(spec[2], CultureInfo.InvariantCulture),
                        float.Parse(spec[3], CultureInfo.InvariantCulture));
        }
        finally
        {
            eye.Current = true;
            camera.QueueFree();
            animals.Visible = true;
            layers.ForEach(l => l.Visible = true);
            GameSettings.Set(GameOptions.Clouds, clouds);
            GameSettings.Set(GameOptions.Sway, sway);
        }
        Note($"Bilder {place}: Sichtweite {s.Client.ViewDistance} gewährt, {s.Renderer.MeshCount} Netze, {s.FarLand.ShownForTest} Kacheln, {s.FarLand.TrianglesForTest / 1e6:0.00} Mio. Ferndreiecke");
        await Seconds(1);
    }
}
