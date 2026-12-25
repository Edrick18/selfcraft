using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Probe FrameCost: was ein Bild kostet und wer es kostet. An jedem Ort läuft das Spiel erst ganz, dann je einmal ohne ein Stück davon; der
/// Unterschied ist dessen Preis. Dazu ein Flug über neues Land (Ruckler) und die Zeit, bis nach einem weiten Sprung alles zu sehen ist.
/// </summary>
public partial class Probe
{
    private readonly record struct FrameLoad(double Mean, double Middle, double Slow, double Cpu, double Gpu, double Calls, double Seen, double Shade, double Kb)
    {
        public override string ToString() => $"{1000 / Math.Max(0.001, Mean),5:0} Bilder/s  {Mean,6:0.00} ms (Mitte {Middle:0.00}, langsamstes Prozent {Slow:0.0})  Zeichnen CPU {Cpu:0.00} GPU {Gpu:0.00} ms  "
            + $"{Calls:0} Aufrufe  Dreiecke {Seen / 1e6:0.00} Mio. + Schatten {Shade / 1e6:0.00} Mio.  {Kb:0} kB";
    }

    private async Task FrameCost(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        s.SetInventoryOpen(false);
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // sonst misst man nur den Bildschirm
        Engine.MaxFps = 0;
        Note($"Fenster {GetViewport().GetVisibleRect().Size}, Sichtweite {s.Client.ViewDistance}, optimiert: {Optimized(typeof(Chunk))} (Kern) {Optimized(typeof(Probe))} (Spiel)");
        try
        {
            var places = MeasuredPlaces(gen, home);
            foreach (var (name, at, yaw, pitch) in places)
            {
                double load = await ReachPlace(s, at);
                (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
                await Seconds(1.5);
                Note($"== {name}: alles zu sehen nach {load:0.0} s, {s.Renderer.MeshCount} Netze");
                Shot("tempo_" + places.FindIndex(p => p.Name == name));
                await Compare(s, viewport);
            }
            await ReachPlace(s, home);
            await Hitches(s, "Ruckler im Stand", 8, _ => { });
            await Flight(s, home);
        }
        finally
        {
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        await ReachPlace(s, home);
    }

    /// <summary>Die vier Stellen, an denen die Bildrate gemessen wird (auch von HorizonLook): Wiese, Wald, von oben, Küste.</summary>
    private static List<(string Name, Vec3d At, double Yaw, double Pitch)> MeasuredPlaces(Core.Gen.TerrainGenerator gen, Vec3d home)
    {
        var places = new List<(string Name, Vec3d At, double Yaw, double Pitch)> { ("Wiese am Start", home, 2.4 + Math.PI, -0.1) };
        if (Crowded(gen, (int)home.X, (int)home.Z) is { } wood) places.Add(("Wald", new Vec3d(wood.X + 0.5, gen.SurfaceHeight(wood.X, wood.Z) + 1.2, wood.Z + 0.5), 0.8, 0));
        places.Add(("von oben", new Vec3d(home.X, home.Y + 45, home.Z), 0.8, -0.35));
        if (OpenCoast(gen, (int)home.X, (int)home.Z) is { } c)
            places.Add(("Küste", new Vec3d(c.Beach.X - c.DirX * 60, WorldConstants.SeaLevel + 40, c.Beach.Z - c.DirZ * 60), Math.Atan2(-c.DirX, -c.DirZ), -0.25));
        return places;
    }

    private static bool Optimized(Type type) =>
        !type.Assembly.GetCustomAttributes(typeof(System.Diagnostics.DebuggableAttribute), false).Cast<System.Diagnostics.DebuggableAttribute>().Any(a => a.IsJITOptimizerDisabled);

    /// <summary>Hinreisen; so viele Sekunden dauert es, bis alles in Sichtweite da und gebaut ist.</summary>
    private async Task<double> ReachPlace(GameSession s, Vec3d at, double longest = 60)
    {
        var feet = at.ToBlockPos();
        if (s.Server!.Generator.SurfaceHeight(feet.X, feet.Z) + 4 < feet.Y) s.Server.SetBlocks([(feet.Offset(0, -1, 0), BlockIds.Granite)]);
        ulong from = Time.GetTicksMsec();
        s.Client.SendChat($"/tp {at.X} {at.Y + 0.2} {at.Z}".Replace(',', '.'));
        int far = s.Client.ViewDistance, cx = feet.X >> 5, cz = feet.Z >> 5;
        bool There() => Enumerable.Range(-far, 2 * far + 1).All(i => Enumerable.Range(-far, 2 * far + 1).All(j =>
            i * i + j * j > (far - 1) * (far - 1) || Enumerable.Range(0, WorldConstants.ChunkColumnHeight).All(y => s.Renderer.IsMeshed(new ChunkPos(cx + i, y, cz + j)))));
        await Seconds(0.3);
        while (Time.GetTicksMsec() - from < longest * 1000 && !There()) await Seconds(0.1);
        return (Time.GetTicksMsec() - from) / 1000.0;
    }

    /// <summary>Eine Stelle nahebei, an der ringsum viele Bäume stehen.</summary>
    private static (int X, int Z)? Crowded(Core.Gen.TerrainGenerator gen, int x, int z)
    {
        (int X, int Z)? best = null;
        double most = 0;
        for (int dz = -640; dz <= 640; dz += 64)
        for (int dx = -640; dx <= 640; dx += 64)
        {
            int px = x + dx, pz = z + dz;
            if (gen.GroundAt(px, pz).Flooded || gen.GroundAt(px + 20, pz + 20).Flooded || gen.GroundAt(px - 20, pz - 20).Flooded) continue;
            double dense = gen.ForestFloor(px, pz);
            if (dense > most) (most, best) = (dense, (px, pz));
        }
        return best;
    }

    private async Task Compare(GameSession s, Rid viewport)
    {
        var env = s.FindChildren("*", nameof(WorldEnvironment), true, false).OfType<WorldEnvironment>().First(e => e.Environment.FogEnabled).Environment;
        var sun = s.FindChildren("*", nameof(DirectionalLight3D), true, false).OfType<DirectionalLight3D>().First();
        var rays = AllBelow(s).OfType<World.SunRays>().First();
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        var view = GetViewport();
        var under = Buried(s);
        var steps = new (string Name, Action Off, Action On)[]
        {
            ("ohne Schatten", () => sun.ShadowEnabled = false, () => sun.ShadowEnabled = true),
            ("Schatten in zwei Stufen, 64 weit", () => (sun.DirectionalShadowMode, sun.DirectionalShadowMaxDistance) = (DirectionalLight3D.ShadowMode.Parallel2Splits, 64),
                () => (sun.DirectionalShadowMode, sun.DirectionalShadowMaxDistance) = (DirectionalLight3D.ShadowMode.Parallel4Splits, 128)),
            ("ohne Volumennebel", () => World.SkyController.VolumeFog = false, () => World.SkyController.VolumeFog = true),
            ("ohne Leuchten", () => env.GlowEnabled = false, () => env.GlowEnabled = true),
            ("ohne Sonnenstrahlen", () => rays.Transparency = 1, () => rays.Transparency = 0),
            ("halbe Auflösung", () => view.Scaling3DScale = 0.5f, () => view.Scaling3DScale = 1),
            ($"ohne die {under.Count} Netze ganz unter der Erde", () => Show(under, false), () => Show(under, true)),
            ("ohne Welt", () => s.Renderer.Visible = false, () => s.Renderer.Visible = true),
            ("ohne Anzeigen", () => layers.ForEach(l => l.Visible = false), () => layers.ForEach(l => l.Visible = true)),
            ("ohne Spielcode", () => s.ProcessMode = ProcessModeEnum.Disabled, () => s.ProcessMode = ProcessModeEnum.Inherit),
        };
        await MeasureLoad(viewport, 0.7);
        var full = await MeasureLoad(viewport, 2);
        Note($"{"alles",-40} {full}");
        foreach (var (name, off, on) in steps)
        {
            off();
            await MeasureLoad(viewport, 0.35); // eingeschwungen
            var without = await MeasureLoad(viewport, 1);
            on();
            await MeasureLoad(viewport, 0.25);
            Note($"{name,-40} {without}");
        }
        Note($"{"alles noch einmal",-40} {await MeasureLoad(viewport, 1.5)}");
    }

    /// <summary>Ein Netz kann inzwischen durch ein neues ersetzt sein.</summary>
    private static void Show(List<MeshInstance3D> meshes, bool on)
    {
        foreach (var m in meshes)
            if (IsInstanceValid(m)) m.Visible = on;
    }

    private static IEnumerable<Node> AllBelow(Node top) => top.GetChildren(true).SelectMany(c => AllBelow(c).Prepend(c));

    /// <summary>Netze, über denen überall mindestens ein Block gewachsener Boden liegt: Höhlen und Schächte, von oben nie zu sehen.</summary>
    private static List<MeshInstance3D> Buried(GameSession s)
    {
        var gen = s.Server!.Generator;
        var low = new Dictionary<(int, int), int>();
        int Lowest(int cx, int cz)
        {
            if (low.TryGetValue((cx, cz), out int y)) return y;
            y = int.MaxValue;
            for (int z = 0; z <= 32; z += 4)
            for (int x = 0; x <= 32; x += 4) y = Math.Min(y, gen.SurfaceHeight(cx * 32 + x, cz * 32 + z));
            return low[(cx, cz)] = y;
        }
        return s.Renderer.GetChildren().OfType<MeshInstance3D>().Where(m =>
        {
            int x = (int)m.Position.X + s.Renderer.Origin.X, y = (int)m.Position.Y, z = (int)m.Position.Z + s.Renderer.Origin.Z;
            return y + 32 < Lowest(x >> 5, z >> 5);
        }).ToList();
    }

    private async Task<FrameLoad> MeasureLoad(Rid viewport, double seconds)
    {
        var times = new List<double>();
        double cpu = 0, gpu = 0, calls = 0, seen = 0, shade = 0, elapsed = 0;
        long garbage = GC.GetAllocatedBytesForCurrentThread();
        ulong last = Time.GetTicksUsec();
        while (elapsed < seconds)
        {
            await Frame();
            ulong now = Time.GetTicksUsec();
            times.Add((now - last) / 1000.0);
            elapsed += (now - last) / 1e6;
            last = now;
            cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport) + RenderingServer.GetFrameSetupTimeCpu();
            gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
            calls += RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
            seen += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
            shade += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
        }
        int n = times.Count;
        times.Sort();
        return new FrameLoad(times.Average(), times[n / 2], times.Skip(n - Math.Max(1, n / 100)).Average(), cpu / n, gpu / n, calls / n, seen / n, shade / n,
            (GC.GetAllocatedBytesForCurrentThread() - garbage) / 1024.0 / n);
    }

    /// <summary>Welche Bilder am längsten dauern und was in ihnen geschah: Aufräumen des Speichers, Netze hochladen, Nachschau, Spielcode.</summary>
    private async Task Hitches(GameSession s, string name, double seconds, Action<double> move)
    {
        var worst = new List<(double Ms, string What)>();
        double elapsed = 0;
        int frames = 0;
        var pause = GC.GetTotalPauseDuration();
        int[] gc = [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)];
        int shown = s.Renderer.ShownForTest, tiles = s.FarLand.BuiltForTest;
        double sight = s.Renderer.SightForTest.Cost;
        long bytes = GC.GetTotalAllocatedBytes();
        ulong last = Time.GetTicksUsec();
        while (elapsed < seconds)
        {
            await Frame();
            ulong now = Time.GetTicksUsec();
            double ms = (now - last) / 1000.0;
            last = now;
            elapsed += ms / 1000;
            frames++;
            var p = GC.GetTotalPauseDuration();
            int[] g = [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)];
            long b = GC.GetTotalAllocatedBytes();
            if (ms > 9)
                worst.Add((ms, $"{ms,6:0.0} ms bei {elapsed,5:0.00} s: Aufräumen {(p - pause).TotalMilliseconds:0.0} ms ({g[0] - gc[0]}/{g[1] - gc[1]}/{g[2] - gc[2]}), Netze {s.Renderer.ShownForTest - shown} in {s.Renderer.UpdateForTest:0.0} ms, "
                    + $"Nachschau {(s.Renderer.SightForTest.Cost != sight ? s.Renderer.SightForTest.Cost : 0):0.0} ms, Skripte {Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000:0.0} ms, "
                    + $"Fernland {s.FarLand.BuiltForTest - tiles} Kacheln in {s.FarLand.UpdateForTest:0.0} ms, {s.FarLand.TurningForTest} im Wechsel, "
                    + $"Physik {Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000:0.0} ms, belegt {(b - bytes) / 1048576.0:0.0} MB"));
            (pause, gc, shown, tiles, sight, bytes) = (p, g, s.Renderer.ShownForTest, s.FarLand.BuiltForTest, s.Renderer.SightForTest.Cost, b);
            move(ms / 1000);
            last = Time.GetTicksUsec();
        }
        Note($"== {name}: {frames / elapsed:0} Bilder/s, {worst.Count} Bilder über 9 ms");
        foreach (var (_, what) in worst.OrderByDescending(w => w.Ms).Take(14)) Note("   " + what);
    }

    /// <summary>Fünfzehn Sekunden über Land, das erst noch erzeugt und gebaut werden muss: wie oft hakt es?</summary>
    private async Task Flight(GameSession s, Vec3d home)
    {
        var gen = s.Server!.Generator;
        await ReachPlace(s, home);
        var times = new List<double>();
        double way = 0, elapsed = 0;
        int full = GC.CollectionCount(2), young = GC.CollectionCount(0);
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (-Math.PI / 2, -0.15); // nach Osten
        ulong last = Time.GetTicksUsec();
        while (elapsed < 15)
        {
            await Frame();
            ulong now = Time.GetTicksUsec();
            double dt = (now - last) / 1e6;
            last = now;
            times.Add(dt * 1000);
            elapsed += dt;
            way += Math.Min(dt, 0.1) * 12;
            double x = home.X + way;
            s.Player.Teleport(new Vec3d(x, Math.Max(gen.SurfaceHeight((int)x, (int)home.Z), WorldConstants.SeaLevel) + 14, home.Z));
        }
        way = 0;
        await ReachPlace(s, home.X > 0 ? new Vec3d(home.X, home.Y, home.Z + 600) : home);
        await Hitches(s, "Ruckler im Flug", 10, dt =>
        {
            way += Math.Min(dt, 0.1) * 12;
            double x = home.X + way, z = home.Z + 600;
            s.Player.Teleport(new Vec3d(x, Math.Max(gen.SurfaceHeight((int)x, (int)z), WorldConstants.SeaLevel) + 14, z));
        });
        times.Sort();
        Note($"== Flug, {way:0} Blöcke in {elapsed:0} s: {times.Count / elapsed:0} Bilder/s im Mittel, Mitte {times[times.Count / 2]:0.0} ms, langsamstes Prozent "
            + $"{times.Skip(times.Count * 99 / 100).Average():0.0} ms, längstes {times[^1]:0} ms, über 16 ms {times.Count(t => t > 16)}, über 33 ms {times.Count(t => t > 33)}, "
            + $"Aufräumen {GC.CollectionCount(0) - young} mal, davon voll {GC.CollectionCount(2) - full}");
    }
}
