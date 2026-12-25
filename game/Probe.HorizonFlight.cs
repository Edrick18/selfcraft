using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Das ferne Land in Bewegung, Sichtweite 16: Über Wiese und Hochland fliegt eine Kamera 96 Blöcke geradeaus und wieder zurück, so dass viele Netze die Stufe
/// wechseln, erst mit der mittleren Stufe bis zum Horizont („alt“), dann auf genau denselben Punkten mit der gröbsten („neu“). Wolken, Wind und Tiere sind aus.
/// Betrachtet wird nur Land in 256 bis 400 Blöcken Entfernung:
/// Flimmern ist, wie weit ein Bildpunkt vom Mittel aus dem Bild davor und dem danach abweicht; gleichmäßiges Vorbeiziehen zählt so kaum.
/// Umspringen ist, wie stark sich ein Feld von 48 mal 48 Punkten von einem Bild zum nächsten ändert, abzüglich derselben Änderung im alten Flug.
/// Danach dieselbe Strecke ohne Bilder: Bildzeiten und wie viele Netze je Sekunde neu gebaut werden.
/// </summary>
public partial class Probe
{
    /// <summary>Strecke, Schritt von Bild zu Bild (Blöcke) und Tempo beim Messen der Bildzeit (Blöcke je Sekunde).</summary>
    private const double FlightWay = 96, FlightStep = 0.5, FlightPace = 16;

    private const int FlightNear = 256, FlightFar = 400;

    /// <summary>Ein Feld sind vier mal vier Zellen von zwölf Punkten.</summary>
    private const int FlightCell = 12, FlightField = 4;

    /// <summary>So viel unruhiger als vorher darf die Ferne höchstens sein; und so weit darf ein Feld beim Wechsel der Stufe springen (Mittel der drei Farben, 0–1).</summary>
    private const double FlightRestless = 1.15, FlightJump = 0.01;

    private async Task HorizonFlight(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        var (clouds, sway) = (GameSettings.Options[GameOptions.Clouds], GameSettings.Options[GameOptions.Sway]);
        GameSettings.Set(GameOptions.Clouds, 0);
        GameSettings.Set(GameOptions.Sway, 0);
        var animals = Find<EntityRenderer>(s);
        animals.Visible = false;
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        layers.ForEach(l => l.Visible = false);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var eye = s.Player.GetChildren().OfType<Camera3D>().First();
        var camera = new Camera3D { Fov = eye.Fov, Near = eye.Near, Far = eye.Far };
        s.AddChild(camera);
        try
        {
            await FlyOver(s, camera, "Wiese", "wiese", new Vec3d(home.X, home.Y + 45, home.Z), 0.8, -0.2, sway: false);
            if (Highland(gen, home) is { } high) await FlyOver(s, camera, "Hochland", "hochland", high.At, high.Yaw, -0.2, sway: true);
            else Fail("Flug: kein Hochland gefunden");
        }
        finally
        {
            s.Renderer.CoarsestForTest = ChunkMesher.StageHorizon;
            eye.Current = true;
            camera.QueueFree();
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            layers.ForEach(l => l.Visible = true);
            animals.Visible = true;
            GameSettings.Set(GameOptions.Clouds, clouds);
            GameSettings.Set(GameOptions.Sway, sway);
        }
        await ReachPlace(s, home);
    }

    /// <summary>Was ein Flug ergab: je Bild und Zelle die mittlere Farbe, je Zelle die Summe der Unruhe, und die Kosten auf derselben Strecke.</summary>
    private sealed class FlightLog(int frames, int cells)
    {
        public readonly Vector3[][] Colors = new Vector3[frames][];
        public readonly double[] Restless = new double[cells];
        public readonly int[] Counted = new int[cells];
        public (float Jump, int Frame, Vector2I At, float Same) Worst;
        public Image? Before, After;
    }

    /// <param name="sway">Danach noch über einer Chunkgrenze hin und her: Dabei darf nichts neu gebaut werden.</param>
    /// <param name="ways">Was verglichen wird und wie man es einstellt, zuerst der Maßstab; null: die mittlere Stufe gegen die gröbste.</param>
    /// <param name="near">Betrachtet wird Land ab so vielen Blöcken Entfernung …</param>
    /// <param name="far">… bis zu so vielen.</param>
    private async Task FlyOver(GameSession s, Camera3D camera, string what, string shot, Vec3d start, double yaw, double pitch, bool sway, (string Name, Func<Task> Set)[]? ways = null,
        int near = FlightNear, int far = FlightFar)
    {
        ways ??= [("alt", () => Stage(ChunkMesher.StageFar)), ("neu", () => Stage(ChunkMesher.StageHorizon))];
        Task Stage(int stage)
        {
            s.Renderer.CoarsestForTest = stage;
            return Task.CompletedTask;
        }
        var gen = s.Server!.Generator;
        var ahead = new Vec3d(-Math.Sin(yaw), 0, -Math.Cos(yaw));
        // Gleichbleibende Höhe, überall über dem Land (mit Bäumen)
        double top = Enumerable.Range(0, (int)FlightWay + 30).Max(i => (double)gen.SurfaceHeight((int)(start.X + ahead.X * i), (int)(start.Z + ahead.Z * i)));
        start = start with { Y = Math.Floor(Math.Max(start.Y, top + 22)) };
        var to = start + ahead * FlightWay;
        camera.Rotation = new Vector3((float)pitch, (float)yaw, 0);
        camera.Current = true;
        void Fly(double way)
        {
            var at = start + ahead * way;
            s.Player.Teleport(at);
            camera.Position = s.Renderer.ToLocal(at + new Vec3d(0, 5, 0)); // die Figur bleibt unter dem Bild
        }

        // Beide Enden besuchen: Das Land dazwischen soll schon da sein. An beiden steht die Figur auf einem Block
        double load = await ReachPlace(s, to) + await ReachPlace(s, start);
        Note($"== Flug, {what}: von ({start.X:0}, {start.Y:0}, {start.Z:0}) nach ({to.X:0}, {to.Z:0}), alles da nach {load:0} s");
        int steps = (int)(FlightWay / FlightStep), frames = 2 * steps;
        double Way(int frame) => (frame < steps ? frame : frames - frame) * FlightStep;

        Fly(0);
        var size = (await Picture()).GetSize();
        var (wide, high) = (size.X / FlightCell, size.Y / FlightCell);
        var bands = FarBands(s, camera, size, start + new Vec3d(0, 5, 0), ahead, steps, near, far);
        Note($"Flug, {what}: im Mittel {bands.Average(b => b.Count(on => on)) * 100.0 / (wide * high):0.0} % des Bilds zeigen Land in {near} bis {far} Blöcken");

        var logs = new List<(string Name, FlightLog Log)>();
        foreach (var (name, set) in ways)
        {
            await set();
            s.Client.SendChat("/zeit 11");
            await AllBuilt(s, $"Flug, {what}, {name}");
            var log = await Filmed(name, logs.Count > 0 ? logs[0].Log : null);
            logs.Add((name, log));
            await AllBuilt(s, $"Flug, {what}, {name}, zurück");
            await Timed(name);
            await AllBuilt(s, $"Flug, {what}, {name}, wieder zurück");
        }

        var old = logs[0].Log;
        double calm = Restless(old), rough = WorstField(old);
        Note($"Flug, {what}, Unruhe alt: im Mittel {calm:0.00000}, unruhigstes Feld {rough:0.00000}");
        foreach (var (name, log) in logs.Skip(1))
        {
            Note($"Flug, {what}, Unruhe {name}: im Mittel {Restless(log):0.00000} ({Restless(log) / calm * 100:0} % von alt), unruhigstes Feld {WorstField(log):0.00000} ({WorstField(log) / rough * 100:0} %)");
            var w = log.Worst;
            Note($"Flug, {what}, größter Sprung {name}: {w.Jump:0.0000} über den {w.Same:0.0000} im alten Flug, Bild {w.Frame}, bei ({w.At.X}, {w.At.Y})");
            if (Restless(log) > calm * FlightRestless || WorstField(log) > rough * FlightRestless) Fail($"Flug, {what}, {name}: Die Ferne flimmert stärker als vorher");
            if (w.Jump > FlightJump) Fail($"Flug, {what}, {name}: Der Wechsel der Stufe ist zu sehen");
            Keep(log.Before, $"flug_{shot}_{name}_sprung_vor");
            Keep(log.After, $"flug_{shot}_{name}_sprung_nach");
        }
        if (sway) await Hover();

        void Keep(Image? picture, string name)
        {
            if (picture is null) return;
            string path = System.IO.Path.Combine(_dir, name + ".png");
            if (picture.SavePng(path) == Error.Ok) Note("Foto " + path);
            else Fail($"Foto {path} ist beschädigt");
        }

        double Restless(FlightLog log) => log.Restless.Sum() / Math.Max(1, log.Counted.Sum());

        // Nur Felder, die lange genug in der Ferne lagen
        double WorstField(FlightLog log)
        {
            double most = 0;
            for (int y = 0; y + FlightField <= high; y++)
            for (int x = 0; x + FlightField <= wide; x++)
            {
                double sum = 0;
                int n = 0, least = int.MaxValue;
                foreach (int c in Cells(x, y))
                {
                    (sum, n, least) = (sum + log.Restless[c], n + log.Counted[c], Math.Min(least, log.Counted[c]));
                }
                if (least >= 60) most = Math.Max(most, sum / n);
            }
            return most;
        }

        IEnumerable<int> Cells(int x, int y)
        {
            for (int v = 0; v < FlightField; v++)
            for (int u = 0; u < FlightField; u++) yield return (y + v) * wide + x + u;
        }

        // Bild für Bild auf festen Punkten
        async Task<FlightLog> Filmed(string name, FlightLog? before)
        {
            var log = new FlightLog(frames, wide * high);
            byte[]? one = null, two = null;
            Image? last = null;
            Fly(0);
            for (int i = 0; i < 3; i++) await Frame();
            for (int k = 0; k < frames; k++)
            {
                Fly(Way(k));
                await Frame(); // zeichnet das Bild mit dieser Stellung
                var picture = GetViewport().GetTexture().GetImage();
                if (picture.GetFormat() != Image.Format.Rgb8) picture.Convert(Image.Format.Rgb8);
                byte[] now = picture.GetData();
                var band = bands[(int)(Way(k) / FlightStep) / BandEvery];
                log.Colors[k] = Look(one, two, now, band, log);
                if (before is not null && k > 0 && Leap(log.Colors[k - 1], log.Colors[k], before.Colors[k - 1], before.Colors[k], band) is var leap && leap.Jump > log.Worst.Jump)
                {
                    log.Worst = (leap.Jump, k, leap.At, leap.Same);
                    (log.Before, log.After) = (last, picture);
                }
                if (k % 48 == 0) Keep(picture, $"flug_{shot}_{name}_{k:000}");
                (one, two, last) = (two, now, picture);
            }
            return log;
        }

        // Mittlere Farbe je Zelle; dazu, wie weit jeder Punkt des mittleren Bilds vom Mittel seiner Nachbarn abweicht
        Vector3[] Look(byte[]? one, byte[]? two, byte[] now, bool[] band, FlightLog log)
        {
            var colors = new Vector3[wide * high];
            Parallel.For(0, high, cy =>
            {
                for (int cx = 0; cx < wide; cx++)
                {
                    int c = cy * wide + cx;
                    if (!band[c]) continue;
                    int r = 0, g = 0, b = 0, off = 0;
                    for (int v = 0; v < FlightCell; v++)
                    {
                        int i = ((cy * FlightCell + v) * size.X + cx * FlightCell) * 3;
                        for (int u = 0; u < FlightCell; u++, i += 3)
                        {
                            r += now[i];
                            g += now[i + 1];
                            b += now[i + 2];
                            if (one is null || two is null) continue;
                            off += Math.Abs(2 * two[i] - one[i] - now[i]) + Math.Abs(2 * two[i + 1] - one[i + 1] - now[i + 1]) + Math.Abs(2 * two[i + 2] - one[i + 2] - now[i + 2]);
                        }
                    }
                    const float all = FlightCell * FlightCell * 255f;
                    colors[c] = new Vector3(r / all, g / all, b / all);
                    if (one is null || two is null) continue;
                    log.Restless[c] += off / (all * 3 * 2);
                    log.Counted[c]++;
                }
            });
            return colors;
        }

        (float Jump, Vector2I At, float Same) Leap(Vector3[] a, Vector3[] b, Vector3[] oldA, Vector3[] oldB, bool[] band)
        {
            var best = (Jump: 0f, At: Vector2I.Zero, Same: 0f);
            for (int y = 0; y + FlightField <= high; y++)
            for (int x = 0; x + FlightField <= wide; x++)
            {
                Vector3 mine = default, same = default;
                bool all = true;
                for (int v = 0; v < FlightField && all; v++)
                for (int u = 0; u < FlightField; u++)
                {
                    int c = (y + v) * wide + x + u;
                    if (!band[c] || oldA[c] == default || oldB[c] == default || a[c] == default) { all = false; break; }
                    mine += b[c] - a[c];
                    same += oldB[c] - oldA[c];
                }
                if (!all) continue;
                (mine, same) = (mine / (FlightField * FlightField), same / (FlightField * FlightField));
                float jump = Size(mine) - Size(same);
                if (jump > best.Jump) best = (jump, new Vector2I((x * 2 + FlightField) * FlightCell / 2, (y * 2 + FlightField) * FlightCell / 2), Size(same));
            }
            return best;

            static float Size(Vector3 d) => (Math.Abs(d.X) + Math.Abs(d.Y) + Math.Abs(d.Z)) / 3;
        }

        // Dieselbe Strecke im Tempo einer schnellen Reise, ohne Bilder zu holen
        async Task Timed(string name)
        {
            var times = new List<double>();
            double way = 0, elapsed = 0;
            var (shown, changed) = (s.Renderer.ShownForTest, s.Renderer.RestagedForTest);
            ulong last = Time.GetTicksUsec();
            while (way < 2 * FlightWay)
            {
                await Frame();
                ulong now = Time.GetTicksUsec();
                double dt = (now - last) / 1e6;
                last = now;
                times.Add(dt * 1000);
                elapsed += dt;
                way += Math.Min(dt, 0.1) * FlightPace;
                Fly(way < FlightWay ? way : Math.Max(0, 2 * FlightWay - way));
            }
            (shown, changed) = (s.Renderer.ShownForTest - shown, s.Renderer.RestagedForTest - changed);
            times.Sort();
            Note($"Flug, {what}, {name}, {elapsed:0.0} s: {times.Count / elapsed:0} Bilder/s, Mitte {times[times.Count / 2]:0.0} ms, langsamstes Prozent {times.Skip(times.Count * 99 / 100).Average():0.0} ms, "
                + $"längstes {times[^1]:0.0} ms, über 16 ms {times.Count(t => t > 16)}; Netze {shown / elapsed:0.0} je Sekunde, davon Wechsel der Stufe {changed / elapsed:0.0}");
        }

        // Über einer Chunkgrenze hin und her, nur die Kamera: Nach dem ersten Mal darf kein Netz mehr die Stufe wechseln
        async Task Hover()
        {
            var middle = start with { X = Math.Floor(start.X / 32) * 32, Z = Math.Floor(start.Z / 32) * 32 + 16 };
            int first = 0, later = 0;
            for (int i = 0; i < 6; i++)
            {
                int before = s.Renderer.RestagedForTest;
                camera.Position = s.Renderer.ToLocal(middle + new Vec3d(i % 2 == 0 ? 3 : -3, 5, 0));
                await AllBuilt(s, $"Flug, {what}, an der Chunkgrenze");
                if (i < 2) first += s.Renderer.RestagedForTest - before;
                else later += s.Renderer.RestagedForTest - before;
            }
            Note($"Flug, {what}: sechsmal über dieselbe Chunkgrenze, Stufenwechsel anfangs {first}, danach {later}");
            if (later > 0) Fail($"Flug, {what}: An der Grenze springen {later} Netze hin und her");
        }
    }

    /// <summary>Alle so vielen Schritte wird neu bestimmt, welche Zellen in der Ferne liegen.</summary>
    private const int BandEvery = 8;

    /// <summary>Je Abschnitt des Flugs: Zeigt die Mitte dieser Zelle Land in 256 bis 400 Blöcken (waagrecht, wie die Stufen zählen)? Seen und Meer zählen nicht, ihr Glitzern lebt von selbst.</summary>
    private static bool[][] FarBands(GameSession s, Camera3D camera, Vector2I size, Vec3d start, Vec3d ahead, int steps, int from, int to)
    {
        const int grid = 4;
        var gen = s.Server!.Generator;
        var heights = new Dictionary<(int, int), int>();
        var shown = camera.GetViewport().GetVisibleRect().Size;
        int wide = size.X / FlightCell, high = size.Y / FlightCell;
        var rays = new Vector3[wide * high];
        for (int i = 0; i < rays.Length; i++)
        {
            var at = new Vector2((i % wide + 0.5f) * FlightCell / size.X, (i / wide + 0.5f) * FlightCell / size.Y);
            var ray = camera.ProjectRayNormal(at * shown);
            rays[i] = ray / Math.Max(Math.Abs(ray.X), Math.Abs(ray.Z));
        }
        var bands = new bool[steps / BandEvery + 1][];
        for (int b = 0; b < bands.Length; b++)
        {
            var eye = start + ahead * (b * BandEvery * FlightStep);
            bands[b] = [.. rays.Select(ray =>
            {
                if (ray.Y >= 0) return false; // höher liegende Gipfel stehen vor dem Himmel, dort zählt jede Kante
                for (int far = grid; far <= to; far += Math.Max(grid, far / 128))
                {
                    int height = Height((int)Math.Floor((eye.X + ray.X * far) / grid), (int)Math.Floor((eye.Z + ray.Z * far) / grid));
                    if (eye.Y + ray.Y * far > Math.Max(height, WorldConstants.SeaLevel)) continue;
                    return far >= from && height > WorldConstants.SeaLevel;
                }
                return false;
            })];
        }
        return bands;

        int Height(int x, int z) => heights.TryGetValue((x, z), out int h) ? h : heights[(x, z)] = gen.SurfaceHeight(x * grid + grid / 2, z * grid + grid / 2);
    }
}
