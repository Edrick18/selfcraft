using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Fernland: Bilder vom Berg, über dem Meer und im Wald, die Naht zum echten Land und was es kostet. Alle Schritte mit „FarLand“ im Namen laufen mit Fernsicht.</summary>
public partial class Probe
{
    private async Task FarLandLook(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        var peak = Peak(gen, home, 3000);
        Note($"Fernland: Berg bei {peak}, Fernsicht {s.FarLand.Distance}, Sichtweite {s.Client.ViewDistance}");
        double load = await ReachFar(s, peak);
        Note($"Fernland: vom Berg alles da nach {load:0.0} s, {s.FarLand.ShownForTest} Kacheln, {s.FarLand.TrianglesForTest / 1e6:0.00} Mio. Dreiecke");
        for (int i = 0; i < 4; i++) await FarShot(s, $"fernland_berg_{i}", i * Math.PI / 2 + 0.4, -0.08);
        await ReachPlace(s, home);
    }

    /// <summary>Was das Fernland kostet: Bildrate an den Stellen von <see cref="FrameCost"/> und vom Berg ohne und mit Fernsicht, dann Ruckler im Flug.</summary>
    private async Task FarLandCost(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        double wish = GameSettings.Options[GameOptions.FarLand];
        int sharp = World.FarRenderer.Sharpness;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        Note($"Fernland: Fenster {GetViewport().GetVisibleRect().Size}, Sichtweite {s.Client.ViewDistance}, optimiert: {Optimized(typeof(Chunk))} (Kern) {Optimized(typeof(Probe))} (Spiel)");
        try
        {
            var places = MeasuredPlaces(gen, home);
            places.Add(("Berg", Peak(gen, home, 3000), 2 * Math.PI / 2 + 0.4, -0.08));
            foreach (var (name, at, yaw, pitch) in places)
            {
                GameSettings.Set(GameOptions.FarLand, 0);
                await ReachPlace(s, at);
                (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
                await Until(() => s.Renderer.UnfinishedForTest == 0, 60, $"{name}: alles gebaut");
                await MeasureLoad(viewport, 1);
                string levels = "";
                var empty = new List<double>();
                var costs = new List<(string What, double Ms)>();
                foreach (var (distance, fine) in new[] { (0, sharp), (2048, sharp), (4096, sharp), (4096, 96), (4096, 64), (8192, sharp), (0, sharp) })
                {
                    World.FarRenderer.Sharpness = fine;
                    GameSettings.Set(GameOptions.FarLand, distance);
                    ulong from = Time.GetTicksMsec();
                    await Frame();
                    await Until(() => s.FarLand.Settled, 120, $"{name}, {distance}: Fernland vollständig");
                    double load = (Time.GetTicksMsec() - from) / 1000.0;
                    await MeasureLoad(viewport, 0.6);
                    var cost = await MeasureLoad(viewport, 1.5);
                    if (distance == 4096 && fine == sharp) levels = s.FarLand.LevelsForTest;
                    if (distance == 0) empty.Add(cost.Mean);
                    else costs.Add(($"{distance}/{fine}", cost.Mean));
                    Note($"{name}, Fernsicht {distance,4}/{fine,3} {cost}  da nach {load:0.0} s, {s.FarLand.ShownForTest} Kacheln, {s.FarLand.TrianglesForTest / 1e6:0.00} Mio.");
                }
                // Verglichen mit dem Mittel aus dem ersten und dem letzten Mal ohne
                Note("   " + levels);
                Note($"== {name}: ohne {1000 / empty.Average():0} Bilder/s; " + string.Join(", ", costs.Select(c => $"{c.What} {empty.Average() / c.Ms * 100:0} %")));
            }
            World.FarRenderer.Sharpness = sharp;
            // Zwei Streifen, jeder einmal ohne und einmal mit, in vertauschter Reihenfolge: So hebt sich auf, was am Land und am ersten Laden liegt
            foreach (var (strip, distance) in new[] { (0, 0), (0, 4096), (1, 4096), (1, 0) })
            {
                double z = home.Z + 300 + strip * 700, way = 0;
                GameSettings.Set(GameOptions.FarLand, distance);
                await ReachPlace(s, home with { X = home.X + 400 });
                await ReachPlace(s, home with { Z = z });
                await Until(() => s.FarLand.Settled, 120, "Fernland vollständig");
                (s.Player.Body.Yaw, s.Player.Body.Pitch) = (-Math.PI / 2, -0.15); // nach Osten
                int built = s.FarLand.BuiltForTest;
                await Hitches(s, $"Ruckler im Flug, Streifen {strip}, Fernsicht {distance}", 8, dt =>
                {
                    way += Math.Min(dt, 0.1) * 12;
                    double x = home.X + way;
                    s.Player.Teleport(new Vec3d(x, Math.Max(gen.SurfaceHeight((int)x, (int)z), WorldConstants.SeaLevel) + 14, z));
                });
                Note($"   {way:0} Blöcke, {s.FarLand.BuiltForTest - built} Kacheln neu gebaut, {s.FarLand.MissingForTest} fehlen noch");
            }
        }
        finally
        {
            World.FarRenderer.Sharpness = sharp;
            GameSettings.Set(GameOptions.FarLand, wish);
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        await ReachPlace(s, home);
    }

    /// <summary>
    /// Vom Berg, wo das Fernland am meisten kostet: Woran liegt es? Halbe Auflösung zeigt, was an den Bildpunkten hängt, ein ganz einfacher Stoff, was am Stoff,
    /// ausgeblendetes Fernland, was an der Verwaltung und der weiteren Kamera. Jede Zeile steht neben derselben ohne Fernland davor und danach.
    /// </summary>
    private async Task FarLandPeak(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        var before = new[] { GameOptions.FarLand, GameOptions.RenderScale, GameOptions.CornerShade, GameOptions.Antialiasing }.Select(o => (o, GameSettings.Options[o])).ToArray();
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        Material Plain(string code) => new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial;\n" + code } };
        var bare = Plain("render_mode unshaded, shadows_disabled; void fragment() { ALBEDO = vec3(0.2, 0.3, 0.25); }");
        // Als durchsichtig gemeldet, überspringt Godot den Vorlauf für die Tiefe: Was kostet der, und was spart er?
        var once = Plain("render_mode unshaded, shadows_disabled, depth_draw_always; void fragment() { ALBEDO = vec3(0.2, 0.3, 0.25); ALPHA = 1.0; }");
        var single = (ShaderMaterial)World.BlockMaterials.Far.Duplicate();
        single.Shader = new Shader { Code = single.Shader.Code.Replace("shadows_disabled;", "shadows_disabled, depth_draw_always;").Replace("leaf_l = leaf;", "leaf_l = leaf; ALPHA = 1.0;") };
        (once.RenderPriority, single.RenderPriority) = ((int)Material.RenderPriorityMin, (int)Material.RenderPriorityMin);
        try
        {
            await ReachFar(s, Peak(gen, home, 3000));
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (Math.PI + 0.4, -0.08);
            await Until(() => s.Renderer.UnfinishedForTest == 0, 60, "Berg: alles gebaut");
            await MeasureLoad(viewport, 1);
            var steps = new (string Name, double Far, Action Set)[]
            {
                ("gewohnt", 4096, () => { }),
                ("ausgeblendet", 4096, () => s.FarLand.HiddenForTest = true),
                ("leerer Stoff", 4096, () => s.FarLand.StuffForTest = bare),
                ("leerer Stoff ohne Vorlauf", 4096, () => s.FarLand.StuffForTest = once),
                ("gewohnt ohne Vorlauf", 4096, () => s.FarLand.StuffForTest = single),
                ("halbe Auflösung", 4096, () => GameSettings.Set(GameOptions.RenderScale, 0.5)),
            };
            for (int round = 0; round < 2; round++)
            foreach (var (name, far, set) in steps)
            {
                var got = new FrameLoad[3];
                for (int i = 0; i < 3; i++)
                {
                    foreach (var (o, v) in before) if (o != GameOptions.FarLand) GameSettings.Set(o, v);
                    s.FarLand.HiddenForTest = false;
                    GameSettings.Set(GameOptions.FarLand, i == 1 ? far : 0);
                    await Frame();
                    await Until(() => s.FarLand.Settled, 60, "Fernland vollständig");
                    s.FarLand.StuffForTest = null;
                    set();
                    await MeasureLoad(viewport, 0.4);
                    got[i] = await MeasureLoad(viewport, 1);
                }
                double plain = (got[0].Middle + got[2].Middle) / 2, gpu = (got[0].Gpu + got[2].Gpu) / 2, cpu = (got[0].Cpu + got[2].Cpu) / 2;
                Note($"Berg, {name,-26} ohne {plain:0.00} ms, mit {got[1].Middle:0.00} ms ({plain / got[1].Middle * 100:0} %), GPU {gpu:0.00} → {got[1].Gpu:0.00}, CPU {cpu:0.00} → {got[1].Cpu:0.00}, "
                    + $"Aufrufe {got[0].Calls:0} → {got[1].Calls:0}, Fernland im Spiel {s.FarLand.UpdateForTest:0.00} ms");
            }
        }
        finally
        {
            s.FarLand.HiddenForTest = false;
            foreach (var (o, v) in before) GameSettings.Set(o, v);
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        await ReachPlace(s, home);
    }

    /// <summary>
    /// Dieselbe Stelle zweimal: 16 Chunks echtes Land, dann nur 8 davon und dahinter Fernland. Verglichen wird wie beim Horizont (<see cref="Jump"/>,
    /// <see cref="Drift"/>): Was sich auch von selbst ändert, zählt nicht. Der Unterschied steht zehnfach verstärkt in einem eigenen Bild.
    /// </summary>
    private async Task FarLandSeam(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        var (sight, clouds, sway) = (GameSettings.Options[GameOptions.ViewDistance], GameSettings.Options[GameOptions.Clouds], GameSettings.Options[GameOptions.Sway]);
        GameSettings.Set(GameOptions.ViewDistance, 16);
        GameSettings.Set(GameOptions.Clouds, 0);
        GameSettings.Set(GameOptions.Sway, 0);
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        try
        {
            var places = MeasuredPlaces(gen, home).Where(p => p.Name != "Wald").ToList();
            var peak = Peak(gen, home, 3000);
            for (int i = 0; i < 3; i++) places.Add(($"Berg {i}", peak + new Vec3d(0, 12, 0), Math.PI / 2 * (i + 1) + 0.4, -0.2));
            int number = 0;
            foreach (var (name, at, yaw, pitch) in places)
            {
                await ReachFar(s, at);
                (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
                await Seconds(1);
                var here = at.ToBlockPos().Chunk;
                layers.ForEach(l => l.Visible = false);
                var (real, far, realAgain, farAgain) = (await Take(null), await Take(8), await Take(null), await Take(8));
                layers.ForEach(l => l.Visible = true);
                var (jump, spot) = Jump((real, realAgain), (far, farAgain));
                var (r, g, b) = Drift(far, real);
                Note($"Naht, {name}: stärkster Sprung {jump:0.000} bei ({spot.X}, {spot.Y}); anders {Changed(real, far) * 100:0.0} % der Felder, von selbst {Changed(real, realAgain) * 100:0.0} %; im Mittel ({r:+0.000;-0.000}, {g:+0.000;-0.000}, {b:+0.000;-0.000})");
                real.SavePng(System.IO.Path.Combine(_dir, $"naht_{number}_echt.png"));
                far.SavePng(System.IO.Path.Combine(_dir, $"naht_{number}_fern.png"));
                Difference(real, far).SavePng(System.IO.Path.Combine(_dir, $"naht_{number++}_anders.png"));

                async Task<Image> Take(int? chunks)
                {
                    s.FarLand.RealOnlyForTest = chunks is { } c ? (here.X, here.Z, c) : null;
                    await Frame();
                    await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 60, $"Naht, {name}: alles gebaut");
                    return await Picture();
                }
            }
        }
        finally
        {
            s.FarLand.RealOnlyForTest = null;
            layers.ForEach(l => l.Visible = true);
            GameSettings.Set(GameOptions.ViewDistance, sight);
            GameSettings.Set(GameOptions.Clouds, clouds);
            GameSettings.Set(GameOptions.Sway, sway);
        }
        await ReachPlace(s, home);
    }

    /// <summary>Unterschied zweier Bilder um ein mittleres Grau, zehnfach verstärkt und über vier Punkte gemittelt.</summary>
    private static Image Difference(Image a, Image b)
    {
        var (one, two) = ((Image)a.Duplicate(), (Image)b.Duplicate());
        int w = a.GetWidth() / 4, h = a.GetHeight() / 4;
        one.Resize(w, h, Image.Interpolation.Trilinear);
        two.Resize(w, h, Image.Interpolation.Trilinear);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Color p = one.GetPixel(x, y), q = two.GetPixel(x, y);
            one.SetPixel(x, y, new Color(Mathf.Clamp(0.5f + (q.R - p.R) * 10, 0, 1), Mathf.Clamp(0.5f + (q.G - p.G) * 10, 0, 1), Mathf.Clamp(0.5f + (q.B - p.B) * 10, 0, 1)));
        }
        return one;
    }

    /// <summary>Der höchste Punkt der Gegend.</summary>
    private static Vec3d Peak(TerrainGenerator gen, Vec3d home, int radius)
    {
        var best = (X: 0, Z: 0, Height: 0);
        for (int step = 128; step >= 4; step /= 4)
        {
            var (cx, cz, reach) = step == 128 ? ((int)home.X, (int)home.Z, radius) : (best.X, best.Z, step * 4);
            for (int z = cz - reach; z <= cz + reach; z += step)
            for (int x = cx - reach; x <= cx + reach; x += step)
                if (gen.GroundAt(x, z).Height is var h && h > best.Height) best = (x, z, h);
        }
        return new Vec3d(best.X + 0.5, gen.SurfaceHeight(best.X, best.Z) + 3, best.Z + 0.5);
    }

    /// <summary>Hinreisen und warten, bis auch das Fernland vollständig ist; so viele Sekunden dauert es.</summary>
    private async Task<double> ReachFar(GameSession s, Vec3d at)
    {
        ulong from = Time.GetTicksMsec();
        await ReachPlace(s, at);
        await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 120, "Fernland vollständig");
        return (Time.GetTicksMsec() - from) / 1000.0;
    }

    /// <summary>Ein Bild ohne Anzeige.</summary>
    private async Task FarShot(GameSession s, string name, double yaw, double pitch)
    {
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
        await Seconds(0.8);
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        layers.ForEach(l => l.Visible = false);
        for (int i = 0; i < 3; i++) await Frame();
        Shot(name);
        layers.ForEach(l => l.Visible = true);
    }
}
