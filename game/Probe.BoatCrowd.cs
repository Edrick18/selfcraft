using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Was viele Boote kosten: dieselbe Stelle und Blickrichtung ohne Boote und mit 24 (<c>BOOT_TEIL=viele</c>). Die Boote stehen auf dem Server und
/// laufen im Spiel ganz den gewöhnlichen Weg; nur die Meldungen über die fahrenden schreibt die Probe selbst.
/// </summary>
public partial class Probe
{
    private const int BayWide = 38, BayNorth = -62, BaySouth = -2, BayDeep = 3;
    private const double CrowdHear = 0.05; // so oft meldet ein Fahrer sein Boot (GameClient.BoatSendEvery)

    /// <summary>Ein Boot des Hafens; <see cref="Radius"/> 0: Es liegt still, sonst fährt es im Kreis um <see cref="Middle"/>.</summary>
    private sealed record CrowdBoat(BoatKind Kind, Vec3d Middle, double Yaw, double Radius)
    {
        public int Id { get; set; }
    }

    private sealed record Load(double Mean, double Slow, double Boats, double Cpu, double Gpu, double Calls, double Garbage)
    {
        public override string ToString() => $"Bild {Mean:0.00} ms, langsamstes Prozent {Slow:0.00} ms, Bootscode {Boats:0.000} ms, Zeichnen CPU {Cpu:0.00} ms, GPU {Gpu:0.00} ms, "
            + $"{Calls:0} Zeichenaufrufe, {Garbage / 1024:0.0} kB Speicher je Bild";
    }

    private async Task ManyBoats(GameSession s, BlockPos feet)
    {
        await DigBay(s, feet);
        s.Player.Teleport(Spot(feet, 0, 0, 1));
        var camera = new Camera3D { Fov = 62, Near = 0.05f, Far = 600 };
        s.AddChild(camera);
        camera.Current = true;
        camera.LookAtFromPosition(s.Renderer.ToLocal(Spot(feet, 0, 7, 3)), s.Renderer.ToLocal(Spot(feet, 0, 0, -24)), Vector3.Up);
        await Seconds(4);

        CrowdBoat[] fleet =
        [
            .. new[] { (-12, -13), (13, -14), (-24, -28), (25, -30), (-9, -42), (12, -45) }.Select((p, i) => new CrowdBoat(BoatKind.Trawler, Spot(feet, p.Item1, 0, p.Item2), i, 5)),
            .. new[] { (0, -22), (-30, -43), (32, -43), (0, -53), (-21, -53), (22, -54) }.Select((p, i) => new CrowdBoat(BoatKind.Trawler, Spot(feet, p.Item1, 0, p.Item2), i * 1.1, 0)),
            .. new[] { (0, -8), (-6, -28), (8, -30), (-18, -38), (22, -20), (2, -36) }.Select((p, i) => new CrowdBoat(BoatKind.RowBoat, Spot(feet, p.Item1, 0, p.Item2), i, 2.6)),
            .. new[] { (-6, -6), (7, -7), (-16, -21), (15, -24), (-14, -48), (17, -38) }.Select((p, i) => new CrowdBoat(BoatKind.RowBoat, Spot(feet, p.Item1, 0, p.Item2), i * 0.9, 0)),
        ];
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // sonst misst man nur den Bildschirm
        var empty = new List<Load>();
        var full = new List<Load>();
        for (int round = 0; round < 3; round++) // abwechselnd, damit ein langsamer Rechner beide gleich trifft
        {
            empty.Add(await Weigh(s, [], 5));
            Note($"Ohne Boote {round + 1}: {empty[^1]}");
            if (round == 0) Shot("boot_viele_0_ohne");
            foreach (var b in fleet) b.Id = s.Server!.SpawnBoatForTest(b.Kind, b.Middle, b.Yaw);
            await Until(() => fleet.All(b => s.Client.Boats.ContainsKey(b.Id)), 5, "alle Boote sind in Sicht");
            await Weigh(s, fleet, 6); // Segel setzen, Kielwasser ziehen
            full.Add(await Weigh(s, fleet, 5));
            Note($"Mit {fleet.Length} Booten {round + 1}: {full[^1]}");
            if (round == 0) Shot("boot_viele_1_mit");
            foreach (var b in fleet) s.Server!.RemoveBoatForTest(b.Id);
            await Until(() => s.Client.Boats.Count == 0, 5, "alle Boote sind weg");
            await Seconds(0.5);
        }
        DisplayServer.WindowSetVsyncMode(sync);
        RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        static double Middle(List<Load> all, Func<Load, double> of) => all.Select(of).Order().ElementAt(all.Count / 2);
        double Cost(Func<Load, double> of) => Middle(full, of) - Middle(empty, of);
        Note($"Kosten von {fleet.Length} Booten je Bild: {Cost(l => l.Mean):0.00} ms (langsamstes Prozent {Cost(l => l.Slow):0.00} ms), davon Bootscode {Cost(l => l.Boats):0.000} ms, "
            + $"Zeichnen CPU {Cost(l => l.Cpu):0.00} ms, GPU {Cost(l => l.Gpu):0.00} ms, {Cost(l => l.Calls):0} Zeichenaufrufe, {Cost(l => l.Garbage) / 1024:0.0} kB");
        camera.QueueFree();
        s.Player.GetChildren().OfType<Camera3D>().First().Current = true;
    }

    /// <summary>Eine Weile laufen lassen, die fahrenden Boote melden und je Bild messen.</summary>
    private async Task<Load> Weigh(GameSession s, CrowdBoat[] fleet, double seconds)
    {
        var viewport = GetViewport().GetViewportRid();
        var times = new List<double>();
        double cpu = 0, gpu = 0, calls = 0, elapsed = 0, hear = 0, boats = s.BoatSeconds;
        long garbage = GC.GetAllocatedBytesForCurrentThread();
        ulong last = Time.GetTicksUsec();
        while (elapsed < seconds)
        {
            await Frame();
            ulong now = Time.GetTicksUsec();
            double dt = (now - last) / 1e6;
            last = now;
            times.Add(dt * 1000);
            elapsed += dt;
            cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport) + RenderingServer.GetFrameSetupTimeCpu();
            gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
            calls += RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
            if ((hear -= dt) > 0) continue;
            hear = CrowdHear;
            foreach (var b in fleet)
                if (b.Radius > 0 && s.Client.Boats.TryGetValue(b.Id, out var view)) Hear(b, view, now / 1e6);
        }
        int n = times.Count;
        times.Sort();
        return new Load(times.Average(), times.Skip(n - Math.Max(1, n / 100)).Average(), (s.BoatSeconds - boats) * 1000 / n, cpu / n, gpu / n, calls / n,
            (GC.GetAllocatedBytesForCurrentThread() - garbage) / (double)n);
    }

    /// <summary>Was sein Fahrer jetzt melden würde: Es fährt links herum im Kreis, unter Segel oder im Takt der Riemen.</summary>
    private static void Hear(CrowdBoat b, Core.Client.BoatView view, double now)
    {
        double speed = view.Def.Speed * 0.8, spin = speed / b.Radius, yaw = b.Yaw + now * spin;
        if ((view.Flags & BoatFlags.Sail) == 0) view.Apply(new BoatStateMsg(b.Id, BoatFlags.Sail, (byte)view.Step, (ushort)view.Added, 1, 1, 0, [int.MaxValue]));
        var at = b.Middle + new Vec3d(Math.Cos(yaw) * b.Radius, 0, -Math.Sin(yaw) * b.Radius) with { Y = 0 };
        view.Hear(new BoatMoveMsg(b.Id, at with { Y = view.Position.Y }, (float)Math.IEEERemainder(yaw, 2 * Math.PI), (float)speed, 0, (float)spin,
            view.Def.Drive == BoatDrive.Oars ? (float)Math.Max(0.001, (now / BoatBody.StrokeSeconds + b.Yaw) % 1) : 0, -0.4f));
    }

    /// <summary>Eine Bucht, groß genug für 24 Boote im Blick.</summary>
    private async Task DigBay(GameSession s, BlockPos feet)
    {
        for (int z0 = BayNorth - 3; z0 <= 6; z0 += 6)
        {
            var b = new List<(BlockPos, ushort)>();
            for (int z = z0; z < Math.Min(z0 + 6, 7); z++)
            for (int x = -BayWide - 3; x <= BayWide + 3; x++)
            {
                bool wet = Math.Abs(x) <= BayWide && z is >= BayNorth and <= BaySouth;
                b.Add((feet.Offset(x, -BayDeep - 1, z), BlockIds.Sand));
                for (int y = -BayDeep; y <= -1; y++) b.Add((feet.Offset(x, y, z), wet ? BlockIds.Water : y == -1 ? Soil.Grass(2) : BlockIds.Dirt));
                for (int y = 0; y <= 11; y++) b.Add((feet.Offset(x, y, z), BlockIds.Air));
            }
            s.Server!.SetBlocks([.. b]);
            await Seconds(0.3);
        }
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, -1, BayNorth)) == BlockIds.Water && s.Client.World.GetBlock(feet.Offset(0, -1, BaySouth)) == BlockIds.Water, 20, "die Bucht steht");
        await Seconds(3);
    }
}
