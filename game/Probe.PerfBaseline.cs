using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Probe PerfBaseline: die wiederholbare Leistungsmessung, mit der man vorher und nachher vergleicht. Sie stellt die Werte des Spielers nur im Speicher ein
/// (Sichtweite 16, Fernland 8192, Sichtfeld 100, FXAA, zwei Scheinwerfer, ganzer Bildschirm) und misst jede Lage einmal ohne VSync (Reserve) und einmal mit
/// (Bildabstände). Welche Lagen: SELFCRAFT_PERF (laden,wiese,wald,berg,kueste,hof,nacht,flug,lang; Vorgabe alle außer lang), Dauer je Messung
/// SELFCRAFT_PERF_SEK (15), Langlauf SELFCRAFT_PERF_LANG Minuten (10), SELFCRAFT_PERF_SCHIRM=haupt legt das Fenster auf den Hauptbildschirm.
/// Zeilen mit „PERF;“ sind zum Nebeneinanderlegen.
/// </summary>
public partial class Probe
{
    private const string PerfFolder = "probe"; // nur in diesem Ordner: festes Wetter und fester Startpunkt

    private record struct PerfFrame(double Ms, double Script, double Draw, double Cpu, double Setup, double Gpu, double Pause, int Gen0, int Gen2,
        int Shown, double Upload, double Sight, int Tiles, double Far, double Mb, double At, double Map, int Compiles);

    private double _perfFrameStart, _perfPre, _perfScript, _perfDraw;

    private void PerfPreDraw()
    {
        _perfPre = Time.GetTicksUsec();
        _perfScript = (_perfPre - _perfFrameStart) / 1000.0;
    }

    private void PerfPostDraw() => _perfDraw = (Time.GetTicksUsec() - _perfPre) / 1000.0;

    private static int PerfCompiles() => (int)(Performance.GetMonitor(Performance.Monitor.PipelineCompilationsCanvas) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsMesh)
        + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSurface) + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsDraw)
        + Performance.GetMonitor(Performance.Monitor.PipelineCompilationsSpecialization));

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    /// <summary>Kernsekunden, die alle Prozesse des Rechners bisher gearbeitet haben, und die dieses Spiels: Der Unterschied ist die Fremdlast.</summary>
    private static (double All, double Own) PerfBusy()
    {
        GetSystemTimes(out long idle, out long kernel, out long user);
        using var own = Process.GetCurrentProcess();
        return ((kernel + user - idle) / 1e7, own.TotalProcessorTime.TotalSeconds);
    }

    private static double PerfForeign((double All, double Own) from, double seconds)
    {
        var (all, own) = PerfBusy();
        return Math.Max(0, all - from.All - (own - from.Own)) / Math.Max(0.001, seconds);
    }

    private static string PerfEnv(string name, string normal) => System.Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : normal;

    private async Task<GameSession> PerfBaseline(GameSession s)
    {
        var wanted = PerfEnv("SELFCRAFT_PERF", "laden,wiese,wald,berg,kueste,hof,nacht,flug").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        double seconds = double.Parse(PerfEnv("SELFCRAFT_PERF_SEK", "15"), System.Globalization.CultureInfo.InvariantCulture);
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
            PerfMachine();
            if (wanted.Contains("laden")) s = await PerfLoading(s);
            else await PerfReady(s);
            var gen = s.Server!.Generator;
            var home = s.Player.WorldPosition;
            PerfClear(s, 10);
            var places = MeasuredPlaces(gen, home);
            places.Add(("Berg", Peak(gen, home, 3000), Math.PI + 0.4, -0.08));
            foreach (var (key, place) in new[] { ("wiese", "Wiese am Start"), ("wald", "Wald"), ("berg", "Berg"), ("kueste", "Küste") })
            {
                if (!wanted.Contains(key) || places.Where(p => p.Name == place).ToList() is not [var at, ..]) continue;
                PerfClear(s, 10);
                await PerfArrive(s, at.At, at.Yaw, at.Pitch, place);
                Shot("perf_" + key);
                double yaw = at.Yaw;
                await PerfBoth(s, viewport, key, seconds, (dt, t) => s.Player.Body.Yaw = yaw + t / seconds * Math.PI * 2);
                (s.Player.Body.Yaw, s.Player.Body.Pitch) = (at.Yaw, at.Pitch);
            }
            Vec3d? farm = null;
            if (wanted.Contains("hof") || wanted.Contains("nacht") || wanted.Contains("lang") || wanted.Contains("suche") || wanted.Contains("ursachen") && PerfEnv("SELFCRAFT_PERF_ORTE", "wiese,wald,berg,hof,hoehle").Contains("hof")) farm = await PerfFarm(s, home);
            if (farm is { } yard && wanted.Contains("hof"))
            {
                PerfClear(s, 10);
                await Seconds(2);
                Shot("perf_hof");
                await PerfBoth(s, viewport, "hof", seconds, (dt, t) => s.Player.Body.Yaw = Math.Sin(t / seconds * Math.PI * 2) * 0.7);
                s.Player.Body.Yaw = 0;
            }
            if (farm is { } hunt && wanted.Contains("suche")) await PerfHunt(s, hunt);
            if (farm is { } night && wanted.Contains("nacht")) await PerfNight(s, viewport, night, seconds);
            if (wanted.Contains("flug"))
            {
                PerfClear(s, 10);
                await PerfFlight(s, viewport, "flug", home, home.Z + 1500, seconds * 2, vsync: false);
                await PerfFlight(s, viewport, "flug", home, home.Z - 1500, seconds * 2, vsync: true);
                await PerfArrive(s, home, 0, -0.1, "zurück");
            }
            if (wanted.Contains("ursachen")) await PerfCauses(s, viewport, home, farm);
            if (wanted.Contains("tiere")) await PerfSmooth(s, home);
            if (wanted.Contains("lang")) await PerfLong(s, viewport, home, farm ?? home, double.Parse(PerfEnv("SELFCRAFT_PERF_LANG", "10"), System.Globalization.CultureInfo.InvariantCulture));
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

    /// <summary>Die Werte aus seiner settings.cfg, nur im Speicher (der Probelauf schreibt die Datei nie).</summary>
    private async Task PerfSettings()
    {
        if (!GameSettings.ReadOnly) throw new Exception("PerfBaseline darf nur im Probelauf laufen");
        GameSettings.Set(GameOptions.ViewDistance, 16);
        GameSettings.Set(GameOptions.FarLand, 8192);
        GameSettings.Set(GameOptions.Fov, 100);
        GameSettings.Set(GameOptions.Antialiasing, GameOptions.Fxaa);
        GameSettings.Set(GameOptions.MovingLights, 2);
        GameSettings.Set(GameOptions.MasterVolume, 0.2);
        GameSettings.MiniMapShown = true;
        GameSettings.Set(GameOptions.FpsShown, 1);
        // Gegenversuch: wie lange je Bild Netze hochgeladen werden dürfen (seine Vorgabe 2,5 ms)
        if (PerfEnv("SELFCRAFT_PERF_UPLOAD", "") is { Length: > 0 } upload) GameSettings.Set(GameOptions.Uploads, double.Parse(upload, System.Globalization.CultureInfo.InvariantCulture));
        if (PerfEnv("SELFCRAFT_PERF_SCHIRM", "") == "haupt") GetWindow().CurrentScreen = DisplayServer.GetPrimaryScreen();
        GameSettings.Set(GameOptions.WindowMode, GameOptions.Fullscreen);
        await Seconds(1.5);
    }

    private void PerfMachine()
    {
        var screens = string.Join("; ", Enumerable.Range(0, DisplayServer.GetScreenCount())
            .Select(i => $"{i}: {DisplayServer.ScreenGetSize(i)} {DisplayServer.ScreenGetRefreshRate(i):0} Hz{(i == DisplayServer.GetPrimaryScreen() ? " (Haupt)" : "")}"));
        Note($"PERF Rechner: {RenderingServer.GetVideoAdapterName()} {RenderingServer.GetVideoAdapterApiVersion()}, {System.Environment.ProcessorCount} Kerne, Schirme {screens}");
        Note($"PERF Fenster: {GetWindow().Size} auf Schirm {GetWindow().CurrentScreen}, Modus {GetWindow().Mode}, 3D {GetViewport().GetVisibleRect().Size}, optimiert: {Optimized(typeof(Chunk))} (Kern) {Optimized(typeof(Probe))} (Spiel), "
            + $"Sichtweite {GameSettings.ViewDistance}, Fernland {GameSettings.Options[GameOptions.FarLand]:0}, FOV {GameSettings.Options[GameOptions.Fov]:0}, Kantenglättung {GameSettings.Options[GameOptions.Antialiasing]:0}, "
            + $"Schatten {GameSettings.Shadows}, gcServer {System.Runtime.GCSettings.IsServerGC}, Latenz {System.Runtime.GCSettings.LatencyMode}");
    }

    private static void PerfClear(GameSession s, double hour)
    {
        foreach (string order in new[] { "/heilen", "/wetter klar", "/zeit " + hour.ToString(System.Globalization.CultureInfo.InvariantCulture) }) s.Client.SendChat(order);
    }

    /// <summary>Alle Säulen in Sichtweite um die Füße gebaut (verdeckte zählen als fertig).</summary>
    private static bool PerfAllThere(GameSession s, BlockPos feet)
    {
        int far = s.Client.ViewDistance, cx = feet.X >> 5, cz = feet.Z >> 5;
        for (int i = -far; i <= far; i++)
        for (int j = -far; j <= far; j++)
        {
            if (i * i + j * j > (far - 1) * (far - 1)) continue;
            for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++)
                if (!s.Renderer.IsMeshed(new ChunkPos(cx + i, y, cz + j))) return false;
        }
        return true;
    }

    /// <summary>Was wirklich belegt bleibt und wie lange ein volles Aufräumen das Spiel anhält.</summary>
    private void PerfMemory(string when)
    {
        long before = GC.GetGCMemoryInfo().HeapSizeBytes;
        var watch = Stopwatch.StartNew();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        double took = watch.Elapsed.TotalMilliseconds;
        using var process = Process.GetCurrentProcess();
        Note($"PERF Speicher {when}: .NET-Haufen {before / 1048576} MB, nach vollem Aufräumen {GC.GetTotalMemory(false) / 1048576} MB (Aufräumen {took:0} ms), Arbeitsspeicher {process.WorkingSet64 / 1048576} MB (privat {process.PrivateMemorySize64 / 1048576}), "
            + $"Grafik {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576} MB, Godot {Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576:0} MB");
    }

    /// <summary>Wie viel die Blockfelder der geladenen Chunks ausmachen: beim Spiel und beim Server, der im selben Prozess läuft.</summary>
    private void PerfCensus(GameSession s)
    {
        static string Of(ChunkMap map)
        {
            var all = map.All.ToList();
            int full = all.Count(c => !c.IsUniform);
            return $"{all.Count} Chunks, davon {full} mit eigenem Blockfeld ({full * (long)WorldConstants.ChunkVolume * 2 / 1048576} MB)";
        }
        var field = typeof(Selfcraft.Core.Server.GameServer).GetField("_world", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var server = s.Server is { } on && field?.GetValue(on) is ChunkMap map ? Of(map) : "nicht erreichbar";
        Note($"PERF Chunks: Spiel {Of(s.Client.World)}; Server {server}");
    }

    private async Task PerfReady(GameSession s)
    {
        ulong from = Time.GetTicksMsec();
        await Seconds(1);
        while (Time.GetTicksMsec() - from < 120000 && !(PerfAllThere(s, s.Player.WorldPosition.ToBlockPos()) && s.FarLand.Settled)) await Seconds(0.2);
        Note($"PERF bereit nach {(Time.GetTicksMsec() - from) / 1000.0:0.0} s: {s.Client.World.Count} Chunks, {s.Renderer.MeshCount} Netze, {s.FarLand.ShownForTest} Kacheln");
    }

    private async Task PerfArrive(GameSession s, Vec3d at, double yaw, double pitch, string what)
    {
        ulong from = Time.GetTicksMsec();
        var feet = at.ToBlockPos();
        if (s.Server!.Generator.SurfaceHeight(feet.X, feet.Z) + 4 < feet.Y) s.Server.SetBlocks([(feet.Offset(0, -1, 0), BlockIds.Granite)]);
        s.Client.SendChat($"/tp {at.X} {at.Y + 0.2} {at.Z}".Replace(',', '.'));
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
        await Seconds(0.5);
        while (Time.GetTicksMsec() - from < 120000 && !(PerfAllThere(s, feet) && s.FarLand.Settled)) await Seconds(0.2);
        double took = (Time.GetTicksMsec() - from) / 1000.0;
        await Seconds(2);
        Note($"PERF Ankunft {what}: alles da nach {took:0.0} s, {s.Renderer.MeshCount} Netze, {s.FarLand.ShownForTest} Kacheln, {s.FarLand.TrianglesForTest / 1e6:0.00} Mio. Ferndreiecke");
    }

    private async Task PerfBoth(GameSession s, Rid viewport, string key, double seconds, Action<double, double> move)
    {
        await PerfMeasure(s, viewport, key, false, seconds, move);
        Shot("fps_" + key); // noch ohne Begrenzung: die Anzeige zeigt die freie Bildrate
        await PerfMeasure(s, viewport, key, true, seconds, move);
    }

    private async Task PerfMeasure(GameSession s, Rid viewport, string key, bool vsync, double seconds, Action<double, double> move)
    {
        DisplayServer.WindowSetVsyncMode(vsync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var frames = new List<PerfFrame>(40000);
        // eingeschwungen: die ersten Bilder nach dem Umschalten zählen nicht
        ulong settle = Time.GetTicksUsec();
        while (Time.GetTicksUsec() - settle < 800_000)
        {
            await Frame();
            _perfFrameStart = Time.GetTicksUsec();
        }
        _perfFrameStart = Time.GetTicksUsec();
        await Frame();
        ulong last = Time.GetTicksUsec();
        _perfFrameStart = last;
        var pause = GC.GetTotalPauseDuration();
        int gen0 = GC.CollectionCount(0), gen1 = GC.CollectionCount(1), gen2 = GC.CollectionCount(2);
        var (p0, c0, c1, c2) = (pause, gen0, gen1, gen2);
        int shown = s.Renderer.ShownForTest, tiles = s.FarLand.BuiltForTest;
        double sight = s.Renderer.SightForTest.Cost, elapsed = 0;
        long allocated = GC.GetTotalAllocatedBytes(), allocatedStart = allocated;
        using var process = Process.GetCurrentProcess();
        var cpuTime = process.TotalProcessorTime;
        var load = PerfBusy();
        double calls = 0, shadowCalls = 0, prims = 0, shadowPrims = 0, objects = 0, maxPause = 0;
        s.Server?.StateForTest("Probe"); // längsten Takt zurücksetzen
        int compiles = PerfCompiles(), compilesFrom = compiles;
        using var garbage = PerfEnv("SELFCRAFT_PERF_GC", "") == "1" ? new PerfGcListener() : null;
        while (elapsed < seconds)
        {
            await Frame();
            ulong now = Time.GetTicksUsec();
            double ms = (now - last) / 1000.0;
            last = now;
            var p = GC.GetTotalPauseDuration();
            int g0 = GC.CollectionCount(0), g2 = GC.CollectionCount(2);
            long a = GC.GetTotalAllocatedBytes();
            double paused = (p - pause).TotalMilliseconds;
            maxPause = Math.Max(maxPause, paused);
            double newSight = s.Renderer.SightForTest.Cost;
            frames.Add(new PerfFrame(ms, _perfScript, _perfDraw,
                RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport), RenderingServer.GetFrameSetupTimeCpu(), RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport),
                paused, g0 - gen0, g2 - gen2, s.Renderer.ShownForTest - shown, s.Renderer.UpdateForTest, newSight != sight ? newSight : 0,
                s.FarLand.BuiltForTest - tiles, s.FarLand.UpdateForTest, (a - allocated) / 1048576.0, elapsed, s.MapMilliseconds, PerfCompiles() - compiles));
            (pause, gen0, gen2, shown, tiles, sight, allocated, compiles) = (p, g0, g2, s.Renderer.ShownForTest, s.FarLand.BuiltForTest, newSight, a, PerfCompiles());
            calls += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
            shadowCalls += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
            prims += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
            shadowPrims += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
            objects += RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame);
            elapsed += ms / 1000;
            _perfFrameStart = Time.GetTicksUsec();
            move(ms / 1000, elapsed);
        }
        double busy = (process.TotalProcessorTime - cpuTime).TotalSeconds / elapsed, foreign = PerfForeign(load, elapsed);
        PerfReport(s, key, vsync, frames, elapsed,
            (calls / frames.Count, shadowCalls / frames.Count, prims / frames.Count, shadowPrims / frames.Count, objects / frames.Count),
            ((GC.GetTotalPauseDuration() - p0).TotalMilliseconds, maxPause, GC.CollectionCount(0) - c0, GC.CollectionCount(1) - c1, GC.CollectionCount(2) - c2, (GC.GetTotalAllocatedBytes() - allocatedStart) / 1048576.0),
            busy, foreign);
        Note($"   Shader-/Pipeline-Übersetzungen: {PerfCompiles() - compilesFrom}; je Bild im Mittel Netze hochladen {frames.Average(f => f.Upload):0.00} ms (höchstens {frames.Max(f => f.Upload):0.0}), Fernland {frames.Average(f => f.Far):0.00} ms (höchstens {frames.Max(f => f.Far):0.0}), "
            + $"Karte {frames.Average(f => f.Map):0.00} ms (höchstens {frames.Max(f => f.Map):0.0}), alle drei zusammen höchstens {frames.Max(f => f.Upload + f.Far + f.Map):0.0} ms");
        garbage?.Report(Note, elapsed);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
    }

    private static double WorstShare(List<double> sorted, double share)
    {
        int n = Math.Max(1, (int)Math.Round(sorted.Count * share));
        return sorted.Skip(sorted.Count - n).Average();
    }

    private void PerfReport(GameSession s, string key, bool vsync, List<PerfFrame> frames, double elapsed,
        (double Calls, double ShadowCalls, double Prims, double ShadowPrims, double Objects) draw,
        (double Pause, double MaxPause, int G0, int G1, int G2, double Mb) gc, double busy, double foreign)
    {
        var sorted = frames.Select(f => f.Ms).OrderBy(x => x).ToList();
        double mean = sorted.Average(), fps = frames.Count / elapsed, p99 = WorstShare(sorted, 0.01), p999 = WorstShare(sorted, 0.001), max = sorted[^1];
        double refresh = DisplayServer.ScreenGetRefreshRate(DisplayServer.GetPrimaryScreen()), beat = refresh > 0 ? 1000 / refresh : 1000.0 / 144; // sein Schirm ist der Hauptschirm
        int over7 = sorted.Count(t => t > 7), over16 = sorted.Count(t => t > 16.7), missed = sorted.Count(t => t > beat * 1.5);
        string mode = vsync ? "vsync" : "frei";
        double Mean(Func<PerfFrame, double> f) => frames.Average(f);
        double Top(Func<PerfFrame, double> f) => frames.Max(f);
        using var process = Process.GetCurrentProcess();
        var heap = GC.GetGCMemoryInfo();
        double video = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576.0,
            textures = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed) / 1048576.0,
            buffers = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed) / 1048576.0;
        string ticks = s.Server is { } server ? $"Takt {server.AverageTickMs:0.00} ms im Mittel; {server.StateForTest("Probe").Split(", ").LastOrDefault()}" : "";
        Note($"== PERF {key} ({mode}): {frames.Count} Bilder in {elapsed:0.0} s, {fps:0} Bilder/s, Mittel {mean:0.00} ms, 1 % {p99:0.0} ms ({1000 / p99:0}/s), 0,1 % {p999:0.0} ms ({1000 / p999:0}/s), längstes {max:0.0} ms, "
            + $"über 7 ms {over7}, über 16 ms {over16}, verpasste Takte ({beat:0.0} ms) {missed}");
        Note($"   je Bild: Skripte {Mean(f => f.Script):0.00} ms (höchstens {Top(f => f.Script):0.0}), Zeichnen Hauptthread {Mean(f => f.Draw):0.00} ms (höchstens {Top(f => f.Draw):0.0}), Renderer CPU {Mean(f => f.Cpu):0.00} + Vorbereitung {Mean(f => f.Setup):0.00} ms, "
            + $"Grafikkarte {Mean(f => f.Gpu):0.00} ms (höchstens {Top(f => f.Gpu):0.0})");
        Note($"   Zeichenaufrufe {draw.Calls:0} + Schatten {draw.ShadowCalls:0}, Dreiecke {draw.Prims / 1e6:0.00} + Schatten {draw.ShadowPrims / 1e6:0.00} Mio., Objekte {draw.Objects:0}");
        Note($"   Speicher: Grafik {video:0} MB (Texturen {textures:0}, Puffer {buffers:0}), Arbeitsspeicher {process.WorkingSet64 / 1048576} MB (privat {process.PrivateMemorySize64 / 1048576}), .NET-Haufen {heap.HeapSizeBytes / 1048576} MB, "
            + $"Godot {Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576:0} MB, Knoten {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount):0}, Objekte {Performance.GetMonitor(Performance.Monitor.ObjectCount):0}, Ressourcen {Performance.GetMonitor(Performance.Monitor.ObjectResourceCount):0}");
        Note($"   GC: {gc.G0}/{gc.G1}/{gc.G2} Läufe (0/1/2), Pausen zusammen {gc.Pause:0.0} ms, längste je Bild {gc.MaxPause:0.0} ms, belegt {gc.Mb / elapsed:0.0} MB/s; Server {ticks}; {busy:0.0} Kerne belegt, Fremdlast {foreign:0.0} Kerne; "
            + $"Netze {s.Renderer.MeshCount}, Chunks {s.Client.World.Count}");
        var bad = frames.Where(f => f.Ms > Math.Max(vsync ? beat * 1.5 : 7, 2 * mean)).OrderByDescending(f => f.Ms).Take(6).ToList();
        foreach (var f in bad)
            Note($"   schlimm {f.Ms,6:0.0} ms bei {f.At,5:0.0} s: Skripte {f.Script:0.0}, Zeichnen {f.Draw:0.0}, Grafik {f.Gpu:0.0}, GC {f.Pause:0.0} ms ({f.Gen0}/{f.Gen2}), Netze {f.Shown} in {f.Upload:0.0} ms, Nachschau {f.Sight:0.0} ms, Fernland {f.Tiles} in {f.Far:0.0} ms, Karte {f.Map:0.0} ms, Übersetzungen {f.Compiles}, belegt {f.Mb:0.0} MB");
        var c = System.Globalization.CultureInfo.InvariantCulture;
        Note(string.Create(c, $"PERF;{key};{mode};{fps:0.0};{p99:0.00};{p999:0.00};{max:0.0};{over7};{over16};{missed};{Mean(f => f.Script):0.00};{Mean(f => f.Draw):0.00};{Mean(f => f.Gpu):0.00};{draw.Calls + draw.ShadowCalls:0};{(draw.Prims + draw.ShadowPrims) / 1e6:0.00};{video:0};{process.WorkingSet64 / 1048576};{gc.G0};{gc.G2};{gc.Pause:0.0};{foreign:0.0}"));
    }

    /// <summary>Vom Klick auf die Welt bis alles steht: erst eine neue Welt (erzeugt), dann dieselbe noch einmal (vom Datenträger).</summary>
    private async Task<GameSession> PerfLoading(GameSession s)
    {
        foreach (bool fresh in new[] { true, false })
        {
            s.SetProcess(false);
            s.Shutdown();
            _main.ShowMenu(null);
            await Seconds(2);
            string folder = Path.Combine(Main.SavesDirectory, PerfFolder);
            if (fresh && Directory.Exists(folder)) Directory.Delete(folder, true);
            var pause = GC.GetTotalPauseDuration();
            var load = PerfBusy();
            using var garbage = PerfEnv("SELFCRAFT_PERF_GC", "") == "1" ? new PerfGcListener() : null;
            var (g0, g1, g2) = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
            ulong start = Time.GetTicksUsec();
            _main.StartLocal(PerfFolder, "Probewelt", 20261438, "Probe");
            double blocked = (Time.GetTicksUsec() - start) / 1e6;
            s = _main.Session ?? throw new Exception("Welt wurde nicht gestartet");
            double walk = 0, arrived = 0, built = 0, far = 0, longest = 0, over16 = 0, over50 = 0, frames = 0;
            int r = GameSettings.ViewDistance, want = 0;
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
                if (dx * dx + dz * dz <= r * r + r) want += WorldConstants.ChunkColumnHeight;
            ulong last = Time.GetTicksUsec();
            while ((walk == 0 || built == 0 || far == 0) && Time.GetTicksUsec() - start < 180_000_000)
            {
                await Frame();
                ulong now = Time.GetTicksUsec();
                double ms = (now - last) / 1000.0;
                last = now;
                frames++;
                longest = Math.Max(longest, ms);
                if (ms > 16.7) over16++;
                if (ms > 50) over50++;
                double at = (now - start) / 1e6;
                if (walk == 0 && s.Loaded) walk = at;
                if (arrived == 0 && s.Client.World.Count >= want) arrived = at;
                if (built == 0 && s.Loaded && (int)frames % 10 == 0 && PerfAllThere(s, s.Player.WorldPosition.ToBlockPos())) built = at;
                if (far == 0 && built > 0 && s.FarLand.Settled) far = at;
            }
            Note($"== PERF Laden ({(fresh ? "neue Welt" : "bestehende Welt")}): Klick bis Rückkehr {blocked:0.00} s, begehbar nach {walk:0.00} s, alle {want} Chunks beim Spiel nach {arrived:0.00} s, ganze Sichtweite gebaut nach {built:0.00} s, Fernland vollständig nach {far:0.00} s; "
                + $"{frames:0} Bilder, längstes {longest:0} ms, über 16 ms {over16:0}, über 50 ms {over50:0}, GC-Pausen {(GC.GetTotalPauseDuration() - pause).TotalMilliseconds:0} ms; "
                + $"{s.Client.World.Count} Chunks, {s.Renderer.MeshCount} Netze, {s.FarLand.ShownForTest} Kacheln; Fremdlast {PerfForeign(load, (Time.GetTicksUsec() - start) / 1e6):0.0} Kerne");
            Note($"   GC beim Laden: {GC.CollectionCount(0) - g0}/{GC.CollectionCount(1) - g1}/{GC.CollectionCount(2) - g2} Läufe (0/1/2)");
            garbage?.Report(Note, (Time.GetTicksUsec() - start) / 1e6);
            PerfMemory($"nach dem Laden ({(fresh ? "neue" : "bestehende")} Welt)");
            PerfCensus(s);
            Note(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"PERF;laden_{(fresh ? "neu" : "alt")};{blocked:0.00};{walk:0.00};{arrived:0.00};{built:0.00};{far:0.00};{longest:0};{over16:0};{over50:0}"));
        }
        await Seconds(3);
        return s;
    }

    /// <summary>Flug nach Osten über Land, das noch niemand gesehen hat (30 Blöcke/s, 20 über dem Boden).</summary>
    private async Task PerfFlight(GameSession s, Rid viewport, string key, Vec3d home, double z, double seconds, bool vsync)
    {
        var gen = s.Server!.Generator;
        double x0 = home.X + 600, way = 0;
        double Height(double x) => Math.Max(gen.SurfaceHeight((int)x, (int)z), WorldConstants.SeaLevel) + 20;
        await PerfArrive(s, new Vec3d(x0, Height(x0) + 1, z), -Math.PI / 2, -0.15, $"Flugstart {(vsync ? "vsync" : "frei")}");
        int chunks = s.Client.World.Count, tiles = s.FarLand.BuiltForTest, shown = s.Renderer.ShownForTest;
        await PerfMeasure(s, viewport, key, vsync, seconds, (dt, t) =>
        {
            way += Math.Min(dt, 0.1) * 30;
            double x = x0 + way;
            s.Player.Teleport(new Vec3d(x, Height(x), z));
        });
        int missing = 0, far = s.Client.ViewDistance, cx = (int)(x0 + way) >> 5, cz = (int)z >> 5;
        for (int i = -far; i <= far; i++)
        for (int j = -far; j <= far; j++)
            if (i * i + j * j <= (far - 1) * (far - 1) && Enumerable.Range(0, WorldConstants.ChunkColumnHeight).Any(y => !s.Renderer.IsMeshed(new ChunkPos(cx + i, y, cz + j)))) missing++;
        Note($"   Flug: {way:0} Blöcke, {s.Renderer.ShownForTest - shown} Netze gezeigt, {s.FarLand.BuiltForTest - tiles} Fernkacheln, am Ende fehlen {missing} Säulen in Sicht (beim Start {chunks} Chunks, jetzt {s.Client.World.Count})");
    }

    /// <summary>Ein ausgebauter Hof auf einer Fläche neben dem Start: Maschinen, Bänder, Windräder, Kisten, Fässer, Feuer, Fackeln, Gehege mit Tieren, Ware am Boden.</summary>
    private async Task<Vec3d> PerfFarm(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        var gen = server.Generator;
        const int size = 48;
        int x0 = (int)home.X + 60, z0 = (int)home.Z - size / 2, y0 = 0;
        for (int x = x0; x < x0 + size; x += 4)
        for (int z = z0; z < z0 + size; z += 4) y0 = Math.Max(y0, gen.SurfaceHeight(x, z));
        y0 += 2; // Boden des Hofs
        BlockPos At(int x, int z, int up = 1) => new(x0 + x, y0 + up, z0 + z);
        var view = new Vec3d(x0 + size / 2 + 0.5, y0 + 13, z0 + size + 8.5);
        // auf das Gelände, nicht in die Luft: Der Hofboden entsteht erst nach dem Laden, ein Sturz aus der Höhe wäre tödlich
        s.Client.SendChat("/heilen");
        s.Client.SendChat($"/tp {x0 + size / 2} {gen.SurfaceHeight(x0 + size / 2, z0 + size / 2) + 2} {z0 + size / 2}");
        await Seconds(1);
        await Until(() => s.Server!.PositionForTest("Probe") is { } p && Math.Abs(p.X - (x0 + size / 2)) < 2 && PerfAllThere(s, new BlockPos(x0 + size / 2, y0, z0 + size / 2)), 120, "Hof geladen"); // um die Figur: am Rand fehlt sonst Nachbarn

        var stage = new List<(BlockPos, ushort)>();
        for (int x = -1; x <= size; x++)
        for (int z = -1; z <= size; z++)
        {
            stage.Add((At(x, z, -1), BlockIds.Granite));
            stage.Add((At(x, z, 0), BlockIds.Granite));
            for (int up = 1; up <= 14; up++) stage.Add((At(x, z, up), BlockIds.Air));
        }
        server.SetBlocks([.. stage]);
        await Seconds(2);

        var parts = new List<(BlockPos, ushort)>();
        var engines = new List<BlockPos>();
        var mills = new List<BlockPos>();
        // 16 Dampfmaschinen mit Achse, Winkelgetriebe und Handmühle
        for (int row = 0; row < 4; row++)
        for (int unit = 0; unit < 4; unit++)
        {
            int x = 4 + unit * 5, z = 2 + row * 3;
            parts.Add((At(x, z, 0), BlockIds.Water));
            parts.Add((At(x, z), Facings.Make(BlockIds.SteamEngine, 3)));
            parts.Add((At(x - 1, z), BlockIds.Axle));
            parts.Add((At(x - 2, z), PowerNet.Gear(0, 2)));
            parts.Add((At(x - 2, z, 2), BlockIds.Millstone));
            engines.Add(At(x, z));
            mills.Add(At(x - 2, z, 2));
        }
        // 4 Förderbänder, je 12 Felder, mit eigener Dampfmaschine
        var belts = new List<BlockPos>();
        for (int line = 0; line < 4; line++)
        {
            int z = 15 + line * 3;
            parts.Add((At(1, z - 1, 0), BlockIds.Water));
            parts.Add((At(1, z - 1), Facings.Make(BlockIds.SteamEngine, 2)));
            engines.Add(At(1, z - 1));
            parts.Add((At(1, z), Facings.Make(BlockIds.BeltRoller, 1)));
            for (int i = 2; i < 14; i++)
            {
                parts.Add((At(i, z), Facings.Make(BlockIds.Conveyor, 1)));
                belts.Add(At(i, z));
            }
        }
        // 6 Windrotoren auf Pfosten
        for (int i = 0; i < 6; i++)
        {
            int x = 24 + i * 4;
            parts.Add((At(x, 1, 6), Rotors.Make(RotorKind.WindSmall, 0, Rotors.SmallSailSets)));
            parts.Add((At(x + 1, 1, 6), BlockIds.Axle));
            for (int up = 1; up <= 5; up++) parts.Add((At(x + 1, 1, up), BlockIds.Planks));
        }
        // 60 Kisten und 20 Fässer
        var chests = new List<BlockPos>();
        for (int row = 0; row < 6; row++)
        for (int i = 0; i < 10; i++)
        {
            var at = At(24 + i * 2, 5 + row * 2);
            parts.Add((at, BlockIds.Chest));
            chests.Add(at);
        }
        for (int i = 0; i < 20; i++) parts.Add((At(24 + i, 18), BlockIds.Barrel));
        // 16 brennende Feuerstellen
        for (int i = 0; i < 16; i++) parts.Add((At(17 + i * 2, 22), BlockIds.CampfireLit));
        // Gehege: vier mit Brettzaun und Trog
        int[] sides = [0, 12, 24, 36, 47];
        for (int x = 0; x < size; x++)
        {
            parts.Add((At(x, 26), BlockIds.BoardFence));
            parts.Add((At(x, size - 1), BlockIds.BoardFence));
        }
        for (int z = 26; z < size; z++)
            foreach (int x in sides) parts.Add((At(x, z), BlockIds.BoardFence));
        for (int pen = 0; pen < 4; pen++) parts.Add((At(sides[pen] + 2, 28), BlockIds.Trough));
        // Fackeln: am Rand und in Reihen zwischen den Anlagen
        for (int i = 0; i < size; i += 2)
        {
            parts.Add((At(i, 24), BlockIds.Torch));
            parts.Add((At(i, 13), BlockIds.Torch));
        }
        for (int i = 2; i < size; i += 3)
        {
            parts.Add((At(0, i), BlockIds.Torch));
            parts.Add((At(size - 1, i), BlockIds.Torch));
            parts.Add((At(22, i % 24), BlockIds.Torch));
        }
        server.SetBlocks([.. parts]);
        await Seconds(2);
        foreach (var e in engines)
        {
            server.PutInContainerForTest(e, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 40));
            server.LightForTest(e);
        }
        foreach (var m in mills) server.PutInContainerForTest(m, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 64));
        for (int i = 0; i < chests.Count; i++) server.PutInContainerForTest(chests[i], i % 8, new ItemStack(i % 2 == 0 ? ItemIds.Coal : ItemIds.Wheat, 32));
        var rng = new Random(5);
        ushort[] goods = [ItemIds.Coal, ItemIds.Wheat, ItemIds.DryGrass, BlockIds.Planks, BlockIds.Torch];
        foreach (var b in belts)
            if (rng.Next(3) == 0) server.DropItemForTest(new Vec3d(b.X + 0.5, b.Y + 0.7, b.Z + 0.5), new ItemStack(goods[rng.Next(goods.Length)], 1));
        for (int i = 0; i < 120; i++)
            server.DropItemForTest(new Vec3d(x0 + 17 + rng.NextDouble() * 6, y0 + 1.5, z0 + 2 + rng.NextDouble() * 20), new ItemStack(goods[rng.Next(goods.Length)], 1 + rng.Next(4)));
        int animals = 0;
        (EntityKind Kind, int Count, int Pen)[] herds = [(EntityKind.Sheep, 24, 0), (EntityKind.Pig, 20, 1), (EntityKind.Cattle, 10, 2), (EntityKind.Goat, 10, 2), (EntityKind.Chicken, 30, 3)];
        foreach (var (kind, count, pen) in herds)
            for (int i = 0; i < count; i++)
            {
                var at = new Vec3d(x0 + sides[pen] + 1.5 + rng.NextDouble() * 9, y0 + 1.05, z0 + 29 + rng.NextDouble() * 16);
                int id = kind == EntityKind.Chicken ? server.SpawnChickenForTest(at, (byte)(i % 2), 3) : server.SpawnAnimalForTest(kind, (byte)(i % 2 == 0 ? Livestock.Female : Livestock.Male), at, generation: 3);
                if (id > 0) animals++;
            }
        await PerfArrive(s, view, 0, -0.32, "Hof");
        await Seconds(3);
        Note($"PERF Hof: {engines.Count} Dampfmaschinen, {belts.Count} Bänder, 6 Windräder, {chests.Count} Kisten, 20 Fässer, 16 Feuer, {animals} Tiere; gezeichnet: {s.RotorView.Count} Drehteile, {s.FireView.Burning.Count()} Feuer, {s.Entities.Count} Wesen und Dinge");
        return view;
    }

    /// <summary>Nacht am Hof mit Monstern; die Figur steht oben und wird geheilt.</summary>
    private async Task PerfNight(GameSession s, Rid viewport, Vec3d view, double seconds)
    {
        var server = s.Server!;
        PerfClear(s, 23);
        await PerfArrive(s, view, 0, -0.32, "Nacht");
        var rng = new Random(9);
        EntityKind[] kinds = [EntityKind.Mudwalker, EntityKind.Crawler, EntityKind.Spitter, EntityKind.Scurrier, EntityKind.Hulk];
        int born = 0;
        for (int i = 0; i < 60 && born < 36; i++)
        {
            var at = new Vec3d(view.X - 26 + rng.NextDouble() * 52, view.Y - 11, view.Z - 58 + rng.NextDouble() * 54);
            if (server.SpawnMonsterForTest(kinds[i % kinds.Length], at)) born++;
        }
        await Seconds(2);
        s.Client.SendChat("/heilen");
        Note($"PERF Nacht: {born} Monster gerufen, {s.Entities.Count} Wesen und Dinge sichtbar");
        Shot("perf_nacht");
        double heal = 0;
        await PerfBoth(s, viewport, "nacht", seconds, (dt, t) =>
        {
            s.Player.Body.Yaw = Math.Sin(t / seconds * Math.PI * 2) * 0.7;
            if ((heal += dt) < 1) return;
            heal = 0;
            s.Client.SendChat("/heilen");
        });
        server.RemoveCreaturesNearForTest(view, 96);
        PerfClear(s, 10);
        await Seconds(2);
    }

    /// <summary>Langlauf wie beim Spielen (VSync an): abwechselnd Hof, neues Land, Wiese und Wald, je Abschnitt ein Bericht und der Speicher.</summary>
    private async Task PerfLong(GameSession s, Rid viewport, Vec3d home, Vec3d farm, double minutes)
    {
        var gen = s.Server!.Generator;
        var places = MeasuredPlaces(gen, home);
        var wood = places.Where(p => p.Name == "Wald").Select(p => p.At).FirstOrDefault(home);
        PerfClear(s, 10);
        ulong start = Time.GetTicksMsec();
        using var process = Process.GetCurrentProcess();
        for (int part = 0; (Time.GetTicksMsec() - start) / 60000.0 < minutes; part++)
        {
            int round = part / 4;
            switch (part % 4)
            {
                case 0:
                    await PerfArrive(s, farm, 0, -0.32, "Hof (lang)");
                    await PerfMeasure(s, viewport, $"lang{part:00}_hof", true, 45, (dt, t) => s.Player.Body.Yaw = Math.Sin(t / 20 * Math.PI * 2) * 0.9);
                    break;
                case 1:
                    await PerfFlight(s, viewport, $"lang{part:00}_flug", home, home.Z + 2600 + round * 1400, 45, vsync: true);
                    break;
                case 2:
                    await PerfArrive(s, home, 0, -0.1, "Wiese (lang)");
                    await PerfMeasure(s, viewport, $"lang{part:00}_wiese", true, 45, (dt, t) => s.Player.Body.Yaw = t / 30 * Math.PI * 2);
                    break;
                default:
                    await PerfArrive(s, wood, 0.8, 0, "Wald (lang)");
                    await PerfMeasure(s, viewport, $"lang{part:00}_wald", true, 45, (dt, t) => s.Player.Body.Yaw = 0.8 + t / 30 * Math.PI * 2);
                    break;
            }
            s.Client.SendChat("/heilen");
            Note($"PERF;speicher;{(Time.GetTicksMsec() - start) / 60000.0:0.0} min;Arbeitsspeicher {process.WorkingSet64 / 1048576};privat {Privat()};Haufen {GC.GetTotalMemory(false) / 1048576};Grafik {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576};"
                + $"Godot {Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576:0};Knoten {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount):0};Verwaiste {Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount):0};Objekte {Performance.GetMonitor(Performance.Monitor.ObjectCount):0};"
                + $"Chunks {s.Client.World.Count};Netze {s.Renderer.MeshCount};GC2 {GC.CollectionCount(2)};Pause {GC.GetTotalPauseDuration().TotalMilliseconds:0} ms");
        }
        // Was davon bleibt wirklich belegt, und wie lange hält ein volles Aufräumen das Spiel an?
        var before = Stopwatch.StartNew();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Note($"PERF volles Aufräumen: {before.Elapsed.TotalMilliseconds:0} ms, danach Haufen {GC.GetTotalMemory(true) / 1048576} MB, Arbeitsspeicher {Privat()} MB privat");

        long Privat()
        {
            process.Refresh();
            return process.PrivateMemorySize64 / 1048576;
        }
    }

    // ---------------- Suche: welcher Teil der Sitzung die langen Skript-Zeiten macht ----------------

    private async Task PerfHunt(GameSession s, Vec3d view)
    {
        await PerfArrive(s, view, 0, -0.32, "Suche");
        await Seconds(3);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        async Task Try(string what, Action off, Action on)
        {
            off();
            await Seconds(0.5);
            double worst = 0, sum = 0;
            int frames = 0, slow = 0;
            await Frame();
            _perfFrameStart = Time.GetTicksUsec();
            ulong from = Time.GetTicksUsec();
            while (Time.GetTicksUsec() - from < 2_500_000)
            {
                await Frame();
                worst = Math.Max(worst, _perfScript);
                sum += _perfScript;
                frames++;
                if (_perfScript > 15) slow++;
                _perfFrameStart = Time.GetTicksUsec();
            }
            on();
            Note($"PERF Suche {what,-44} Skripte im Mittel {sum / Math.Max(1, frames):0.00} ms, höchstens {worst:0.0} ms, über 15 ms: {slow} in 2,5 s");
        }
        await Try("alles an", () => { }, () => { });
        await Try("nur Ablauf der Sitzung aus", () => s.SetProcess(false), () => s.SetProcess(true));
        foreach (var node in s.GetChildren().ToList())
        {
            var before = node.ProcessMode;
            if (before == ProcessModeEnum.Disabled) continue;
            await Try($"ohne {node.GetType().Name} {node.Name}", () => node.ProcessMode = ProcessModeEnum.Disabled, () => node.ProcessMode = before);
        }
        await Try("alles an, noch einmal", () => { }, () => { });
    }

    // ---------------- Ursachen: an festen Orten je ein Stück abschalten ----------------

    private record struct PerfQuickResult(double Fps, double Mean, double Worst, double Script, double Cpu, double Setup, double Gpu, double Calls, double ShadowCalls, double Prims, double ShadowPrims, double Foreign)
    {
        public override string ToString() => $"{Fps,5:0} Bilder/s {Mean,6:0.00} ms (1 % {Worst:0.0})  Skripte {Script:0.00}  Renderer {Cpu:0.00}+{Setup:0.00}  Grafik {Gpu:0.00} ms  Aufrufe {Calls:0}+{ShadowCalls:0}  Dreiecke {Prims / 1e6:0.00}+{ShadowPrims / 1e6:0.00} Mio.  fremd {Foreign:0.0}";
    }

    private async Task<PerfQuickResult> PerfQuick(GameSession s, Rid viewport, double seconds, double yaw, double sweep)
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        ulong settle = Time.GetTicksUsec();
        while (Time.GetTicksUsec() - settle < 700_000)
        {
            await Frame();
            _perfFrameStart = Time.GetTicksUsec();
        }
        var times = new List<double>(20000);
        double script = 0, cpu = 0, setup = 0, gpu = 0, calls = 0, shadowCalls = 0, prims = 0, shadowPrims = 0, elapsed = 0;
        var load = PerfBusy();
        ulong last = Time.GetTicksUsec();
        _perfFrameStart = last;
        s.Player.Body.Yaw = yaw - sweep;
        while (elapsed < seconds)
        {
            await Frame();
            ulong now = Time.GetTicksUsec();
            double ms = (now - last) / 1000.0;
            last = now;
            times.Add(ms);
            elapsed += ms / 1000;
            script += _perfScript;
            cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport);
            setup += RenderingServer.GetFrameSetupTimeCpu();
            gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
            calls += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
            shadowCalls += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
            prims += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
            shadowPrims += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
            s.Player.Body.Yaw = yaw - sweep + 2 * sweep * Math.Min(1, elapsed / seconds); // jede Fassung sieht dieselbe Fahrt
            _perfFrameStart = Time.GetTicksUsec();
        }
        s.Player.Body.Yaw = yaw;
        times.Sort();
        int n = times.Count;
        return new PerfQuickResult(n / elapsed, times.Average(), WorstShare(times, 0.01), script / n, cpu / n, setup / n, gpu / n, calls / n, shadowCalls / n, prims / n, shadowPrims / n, PerfForeign(load, elapsed));
    }

    private async Task PerfCauses(GameSession s, Rid viewport, Vec3d home, Vec3d? farm)
    {
        var gen = s.Server!.Generator;
        var orte = PerfEnv("SELFCRAFT_PERF_ORTE", "wiese,wald,berg,hof,hoehle").Split(',');
        var only = PerfEnv("SELFCRAFT_PERF_TEILE", "");
        double seconds = double.Parse(PerfEnv("SELFCRAFT_PERF_USEK", "5"), System.Globalization.CultureInfo.InvariantCulture);
        PerfClear(s, 10);
        var places = MeasuredPlaces(gen, home);
        places.Add(("Berg", Peak(gen, home, 3000), Math.PI + 0.4, -0.08));
        foreach (string ort in orte)
        {
            (Vec3d At, double Yaw, double Pitch) spot;
            switch (ort)
            {
                case "wiese": spot = (home, 2.4 + Math.PI, -0.1); break;
                case "wald" when places.FirstOrDefault(p => p.Name == "Wald") is { Name: not null } w: spot = (w.At, w.Yaw, w.Pitch); break;
                case "berg": var b = places.First(p => p.Name == "Berg"); spot = (b.At, b.Yaw, b.Pitch); break;
                case "hof" when farm is { } f: spot = (f, 0, -0.32); break;
                case "hoehle": spot = (await PerfCave(s, home), 0, -0.05); break;
                default: continue;
            }
            PerfClear(s, 10);
            await PerfArrive(s, spot.At, spot.Yaw, spot.Pitch, "Ursachen " + ort);
            Shot("perf_u_" + ort);
            var env = s.FindChildren("*", nameof(WorldEnvironment), true, false).OfType<WorldEnvironment>().First(e => e.Environment.FogEnabled).Environment;
            var sun = s.FindChildren("*", nameof(DirectionalLight3D), true, false).OfType<DirectionalLight3D>().First();
            var view = GetViewport();
            var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
            var hidden = new List<(MeshInstance3D Node, bool Visible)>();
            void Ring(int from, int to)
            {
                var eye = GetViewport().GetCamera3D().GlobalPosition;
                int ex = (int)Math.Floor((eye.X + s.Renderer.Origin.X) / 32), ez = (int)Math.Floor((eye.Z + s.Renderer.Origin.Z) / 32);
                hidden.Clear();
                foreach (var m in s.Renderer.GetChildren().OfType<MeshInstance3D>())
                {
                    int cx = (int)Math.Floor((m.Position.X + s.Renderer.Origin.X) / 32), cz = (int)Math.Floor((m.Position.Z + s.Renderer.Origin.Z) / 32);
                    int away = Math.Max(Math.Abs(cx - ex), Math.Abs(cz - ez));
                    if (away < from || away > to || !m.Visible) continue;
                    hidden.Add((m, m.Visible));
                    m.Visible = false;
                }
                Note($"   Ring {from} bis {to} Chunks: {hidden.Count} Netze sichtbar gewesen");
            }
            void Unring()
            {
                foreach (var (m, v) in hidden)
                    if (IsInstanceValid(m)) m.Visible = v;
            }
            var shadowMode = sun.DirectionalShadowMode;
            float shadowFar = sun.DirectionalShadowMaxDistance;
            int tufts = World.WorldRenderer.TuftShadows, shadowChunks = World.WorldRenderer.ShadowChunks;
            var variants = new List<(string Key, string Name, Action Off, Action On, bool Reload)>
            {
                ("fern", "ohne Fernland", () => GameSettings.Set(GameOptions.FarLand, 0), () => GameSettings.Set(GameOptions.FarLand, 8192), true),
                ("fernbild", "Fernland unsichtbar (nur Zeichnen weg)", () => s.FarLand.HiddenForTest = true, () => s.FarLand.HiddenForTest = false, false),
                ("schatten", "ohne Sonnenschatten", () => sun.ShadowEnabled = false, () => sun.ShadowEnabled = true, false),
                ("schatten64", "Schatten 2 Lagen, 64 weit", () => (sun.DirectionalShadowMode, sun.DirectionalShadowMaxDistance) = (DirectionalLight3D.ShadowMode.Parallel2Splits, 64),
                    () => (sun.DirectionalShadowMode, sun.DirectionalShadowMaxDistance) = (shadowMode, shadowFar), false),
                ("karte2048", "Schattenkarte 2048 statt 4096", () => RenderingServer.DirectionalShadowAtlasSetSize(2048, true), () => RenderingServer.DirectionalShadowAtlasSetSize(4096, true), false),
                ("halme", "ohne Grasschatten", () => World.WorldRenderer.TuftShadows = -1, () => World.WorldRenderer.TuftShadows = tufts, false),
                ("werfer2", "Schatten auch Verdecktes nur 2 Chunks", () => World.WorldRenderer.ShadowChunks = 2, () => World.WorldRenderer.ShadowChunks = shadowChunks, false),
                ("dunst", "ohne Licht im Dunst", () => World.SkyController.VolumeFog = false, () => World.SkyController.VolumeFog = true, false),
                ("leuchten", "ohne Leuchten", () => env.GlowEnabled = false, () => env.GlowEnabled = true, false),
                ("strahlen", "ohne Sonnenstrahlen", () => GameSettings.Set(GameOptions.SunRays, 0), () => GameSettings.Set(GameOptions.SunRays, 2), false),
                ("fxaa", "ohne FXAA", () => GameSettings.Set(GameOptions.Antialiasing, 0), () => GameSettings.Set(GameOptions.Antialiasing, GameOptions.Fxaa), false),
                ("halb", "3D halbe Auflösung", () => view.Scaling3DScale = 0.5f, () => view.Scaling3DScale = 1, false),
                ("fov75", "Sichtfeld 75", () => GameSettings.Set(GameOptions.Fov, 75), () => GameSettings.Set(GameOptions.Fov, 100), false),
                ("ringnah", "ohne Netze 0-3 Chunks", () => Ring(0, 3), Unring, false),
                ("ringmittel", "ohne Netze 4-7 Chunks", () => Ring(4, 7), Unring, false),
                ("ringfern", "ohne Netze ab 8 Chunks (Horizont)", () => Ring(8, 99), Unring, false),
                ("welt", "ohne Chunk-Netze", () => s.Renderer.Visible = false, () => s.Renderer.Visible = true, false),
                ("karteklein", "ohne kleine Karte", () => GameSettings.MiniMapShown = false, () => GameSettings.MiniMapShown = true, false),
                ("anzeigen", "ohne Anzeigen", () => layers.ForEach(l => l.Visible = false), () => layers.ForEach(l => l.Visible = true), false),
                ("tiere", "ohne Tiere und Dinge", () => (s.Entities.Visible, s.Entities.ProcessMode) = (false, ProcessModeEnum.Disabled), () => (s.Entities.Visible, s.Entities.ProcessMode) = (true, ProcessModeEnum.Inherit), false),
                ("drehteile", "ohne Drehteile", () => (s.RotorView.Visible, s.RotorView.ProcessMode) = (false, ProcessModeEnum.Disabled), () => (s.RotorView.Visible, s.RotorView.ProcessMode) = (true, ProcessModeEnum.Inherit), false),
                ("feuer", "ohne Feuer und Rauch", () => (s.FireView.Visible, s.FireView.ProcessMode) = (false, ProcessModeEnum.Disabled), () => (s.FireView.Visible, s.FireView.ProcessMode) = (true, ProcessModeEnum.Inherit), false),
                ("skripte", "ohne Spielcode (Sitzung steht)", () => s.ProcessMode = ProcessModeEnum.Disabled, () => s.ProcessMode = ProcessModeEnum.Inherit, false),
                ("sicht8", "Sichtweite 8", () => GameSettings.Set(GameOptions.ViewDistance, 8), () => GameSettings.Set(GameOptions.ViewDistance, 16), true),
            };
            async Task Ready()
            {
                ulong from = Time.GetTicksMsec();
                await Seconds(0.6);
                while (Time.GetTicksMsec() - from < 90000 && !(PerfAllThere(s, s.Player.WorldPosition.ToBlockPos()) && s.FarLand.Settled)) await Seconds(0.2);
                await Seconds(1.5);
            }
            await PerfQuick(s, viewport, 1.5, spot.Yaw, 0.6);
            Note($"== PERF Ursachen {ort}: {"alles",-42} {await PerfQuick(s, viewport, seconds, spot.Yaw, 0.6)}");
            foreach (var v in variants)
            {
                if (only.Length > 0 && !only.Split(',').Contains(v.Key)) continue;
                if (v.Key is "tiere" or "drehteile" or "feuer" && ort != "hof") continue;
                if (v.Key == "sicht8" && ort is "hoehle") continue;
                v.Off();
                if (v.Reload) await Ready();
                var result = await PerfQuick(s, viewport, seconds, spot.Yaw, 0.6);
                Note($"== PERF Ursachen {ort}: {v.Name,-42} {result}");
                v.On();
                if (v.Reload) await Ready();
            }
            Note($"== PERF Ursachen {ort}: {"alles noch einmal",-42} {await PerfQuick(s, viewport, seconds, spot.Yaw, 0.6)}");
        }
        await PerfArrive(s, home, 0, -0.1, "zurück");
    }

    /// <summary>Ein Raum tief unter der Wiese mit Fackeln: Dort scheint keine Sonne.</summary>
    private async Task<Vec3d> PerfCave(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        int x0 = (int)home.X - 40, z0 = (int)home.Z, y0 = server.Generator.SurfaceHeight(x0, z0) - 30;
        s.Client.SendChat($"/tp {x0} {server.Generator.SurfaceHeight(x0, z0) + 2} {z0}");
        await Seconds(1);
        await Until(() => PerfAllThere(s, new BlockPos(x0, y0, z0)), 120, "Höhle geladen");
        var parts = new List<(BlockPos, ushort)>();
        for (int x = -7; x <= 7; x++)
        for (int z = -7; z <= 7; z++)
        {
            parts.Add((new BlockPos(x0 + x, y0 - 1, z0 + z), BlockIds.Stone));
            for (int y = 0; y <= 5; y++) parts.Add((new BlockPos(x0 + x, y0 + y, z0 + z), BlockIds.Air));
        }
        server.SetBlocks([.. parts]);
        await Seconds(1);
        server.SetBlocks((new BlockPos(x0 - 6, y0, z0 - 6), BlockIds.Torch), (new BlockPos(x0 + 6, y0, z0 - 6), BlockIds.Torch), (new BlockPos(x0, y0, z0 - 6), BlockIds.Torch), (new BlockPos(x0 - 6, y0, z0 + 6), BlockIds.Torch));
        await Seconds(1);
        return new Vec3d(x0 + 0.5, y0, z0 + 5.5);
    }

    // ---------------- Wie gleichmäßig sich Tiere bewegen ----------------

    /// <summary>
    /// Ein Wesen läuft, der Server meldet es zwanzigmal je Sekunde: Hier steht, wie weit sein Bild je gezeichnetem Bild rückt. Gleichmäßig wäre ein Verhältnis
    /// von 1 zwischen den schnellsten und den langsamsten Bildern.
    /// </summary>
    private async Task PerfSmooth(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        PerfClear(s, 23);
        await PerfArrive(s, home, 0, -0.1, "Tiere");
        var rng = new Random(3);
        for (int i = 0; i < 8; i++) server.SpawnMonsterForTest(EntityKind.Mudwalker, home + new Vec3d(-12 + rng.NextDouble() * 24, 0.5, -14 - rng.NextDouble() * 6));
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Enabled);
        double heal = 0;
        var tracks = new Dictionary<ulong, List<(double Ms, double Step)>>();
        var last = new Dictionary<ulong, Vector3>();
        ulong then = Time.GetTicksUsec();
        double elapsed = 0;
        while (elapsed < 8)
        {
            await Frame();
            ulong now = Time.GetTicksUsec();
            double ms = (now - then) / 1000.0;
            then = now;
            elapsed += ms / 1000;
            if ((heal += ms) > 1000)
            {
                heal = 0;
                s.Client.SendChat("/heilen");
            }
            foreach (var node in s.Entities.GetChildren().OfType<Node3D>())
            {
                ulong id = node.GetInstanceId();
                if (last.TryGetValue(id, out var before))
                {
                    var d = node.Position - before;
                    if (!tracks.TryGetValue(id, out var track)) tracks[id] = track = [];
                    track.Add((ms, Math.Sqrt(d.X * d.X + d.Z * d.Z)));
                }
                last[id] = node.Position;
            }
        }
        var ratios = new List<(double Ratio, double Speed)>();
        foreach (var track in tracks.Values)
        {
            var speeds = track.Where(t => t.Ms > 2).Select(t => t.Step / t.Ms * 1000).Where(v => v > 0.3 && v < 30).OrderBy(v => v).ToList();
            if (speeds.Count < 300) continue;
            ratios.Add((speeds[speeds.Count * 9 / 10] / Math.Max(0.01, speeds[speeds.Count / 10]), speeds.Average()));
        }
        Note(ratios.Count == 0 ? "== PERF Tiere: keines lief lange genug"
            : $"== PERF Tiere: {ratios.Count} laufende Wesen, Tempo je Bild schwankt (schnellstes Zehntel / langsamstes Zehntel) im Mittel um {ratios.Average(r => r.Ratio):0.00}, bei {ratios.Average(r => r.Speed):0.0} Blöcken/s");
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        server.RemoveCreaturesNearForTest(home, 64);
        PerfClear(s, 10);
    }

    /// <summary>Was zuteilt und wie lange jedes Aufräumen anhält (nur mit SELFCRAFT_PERF_GC=1; kostet selbst etwas).</summary>
    private sealed class PerfGcListener : System.Diagnostics.Tracing.EventListener
    {
        private readonly object _lock = new();
        private readonly Dictionary<string, long> _types = new();
        private readonly List<(int Gen, int Reason, int Type, double Ms)> _runs = new();
        private DateTime _suspended;
        private (int Gen, int Reason, int Type) _now;

        protected override void OnEventSourceCreated(System.Diagnostics.Tracing.EventSource source)
        {
            if (source.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(source, System.Diagnostics.Tracing.EventLevel.Verbose, (System.Diagnostics.Tracing.EventKeywords)0x1);
        }

        protected override void OnEventWritten(System.Diagnostics.Tracing.EventWrittenEventArgs e)
        {
            if (_lock is null || e.EventName is not { } name || e.Payload is null || e.PayloadNames is null) return;
            object? Get(string key) => e.PayloadNames.IndexOf(key) is var i && i >= 0 ? e.Payload[i] : null;
            lock (_lock)
            {
                if (name.StartsWith("GCAllocationTick"))
                {
                    string type = Get("TypeName") as string ?? "?";
                    _types[type] = _types.GetValueOrDefault(type) + Convert.ToInt64(Get("AllocationAmount64") ?? 0);
                }
                else if (name.StartsWith("GCSuspendEEBegin")) _suspended = e.TimeStamp;
                else if (name.StartsWith("GCStart")) _now = (Convert.ToInt32(Get("Depth")), Convert.ToInt32(Get("Reason")), Convert.ToInt32(Get("Type")));
                else if (name.StartsWith("GCRestartEEEnd") && _suspended != default)
                {
                    _runs.Add((_now.Gen, _now.Reason, _now.Type, (e.TimeStamp - _suspended).TotalMilliseconds));
                    _suspended = default;
                }
            }
        }

        public void Report(Action<string> note, double seconds)
        {
            lock (_lock)
            {
                long all = _types.Values.Sum();
                note($"   GC-Spur: {all / 1048576.0 / seconds:0} MB/s zugeteilt, davon " + string.Join(", ", _types.OrderByDescending(t => t.Value).Take(9).Select(t => $"{t.Key} {100.0 * t.Value / Math.Max(1, all):0} %")));
                // Grund: 0 kleine Objekte voll, 1 verlangt, 4 große Objekte; Art: 0 alles angehalten, 1 nebenher, 2 kurz während eines nebenher laufenden
                foreach (var g in _runs.GroupBy(r => (r.Gen, r.Type)).OrderBy(g => g.Key))
                    note($"   GC-Läufe Generation {g.Key.Gen}, Art {g.Key.Type}: {g.Count()} mal, Halt im Mittel {g.Average(r => r.Ms):0.0} ms, höchstens {g.Max(r => r.Ms):0.0} ms, Gründe {string.Join("/", g.Select(r => r.Reason).Distinct())}");
            }
        }
    }
}
