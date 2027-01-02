using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

// Was volle Regale kosten: eine Wand aus hundert Stück, immer dieselbe Kamera. Nur auf Wunsch
public partial class Probe
{
    private async Task PerfShelves(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 10, 5);
        BlockPos At(int x, int up) => new(cx + x, y + up, cz);
        var wall = (from x in Enumerable.Range(-10, 20) from up in Enumerable.Range(0, 5) select At(x, up)).ToList();
        ushort[] goods = [ItemIds.Bread, ItemIds.Cup, ItemIds.Cheese, ItemIds.CookingPot, ItemIds.Carrot, ItemIds.Leather, ItemIds.CookedMeat, ItemIds.BucketMilk, BlockIds.OilLamp, ItemIds.Honeycomb, BlockIds.Planks];
        await ClutterSet(s, [.. wall.Select(p => (p, Shelves.Board))], "Regale");
        int n = 0;
        foreach (var p in wall)
            for (int slot = 0; slot < 8; slot++)
            {
                ushort item = goods[n++ % goods.Length];
                server.PutInContainerForTest(p, slot, new ItemStack(item, 1 + n % Shelves.PerPlace(ContainerKind.Shelf, item)));
            }
        await Until(() => wall.All(p => s.Client.Displays.ContainsKey(p) && s.DisplayView.PartsAt(p) > 0), 20, "alles eingeräumt");
        s.Client.SendChat("/zeit 11");
        var eye = new Vec3d(cx + 0.01, y + 0.01, cz + 8.5);
        await RuinsStand(s, eye);
        LookFrom(s, eye, new Vec3d(cx + 0.01, y + 2.3, cz));
        await Seconds(4);
        Shot("kammer");

        await Measure("acht Stücke wie früher");
        // bis nichts Kleines mehr hineingeht
        ushort[] small = [ItemIds.Cup, ItemIds.Bread, ItemIds.FlintSpear, ItemIds.Carrot];
        foreach (var p in wall)
            for (int i = 0; i < small.Length * 6; i++) server.PutOnShelfForTest(p, new ItemStack(small[i % small.Length], 4), ShelfSpot.At(i % 2, 2 + i % 5 * 3, 4, 0));
        await Seconds(4);
        int pieces = wall.Sum(p => s.Client.Displays[p].Count(x => !x.IsEmpty));
        Shot("kammer_voll");
        await Measure($"vollgestellt, im Mittel {pieces / 100.0:0.0} Stücke");

        async Task Measure(string what)
        {
            var view = GetViewport().GetViewportRid();
            RenderingServer.ViewportSetMeasureRenderTime(view, true);
            var sync = DisplayServer.WindowGetVsyncMode();
            int limit = Engine.MaxFps;
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // sonst misst man nur den Bildschirm
            Engine.MaxFps = 0;
            try
            {
                await Seconds(2);
                var with = new List<FrameLoad>();
                var without = new List<FrameLoad>();
                for (int round = 0; round < 10; round++)
                    foreach (bool shown in (bool[])[true, false])
                    {
                        s.DisplayView.Visible = shown;
                        await Seconds(0.3);
                        (shown ? with : without).Add(await MeasureLoad(view, 1.5));
                    }
                s.DisplayView.Visible = true;
                string Mid(List<FrameLoad> all)
                {
                    double M(Func<FrameLoad, double> of) => all.Select(of).Order().ElementAt(all.Count / 2);
                    return $"{1000 / M(l => l.Middle):0} Bilder/s, Bild {M(l => l.Middle):0.000} ms, CPU {M(l => l.Cpu):0.000} ms, GPU {M(l => l.Gpu):0.000} ms, {M(l => l.Calls):0} Aufrufe, {M(l => l.Seen) / 1e3:0} Tsd. Dreiecke";
                }
                Note($"100 volle Regale, {what}: {Mid(with)}");
                Note($"dieselben ohne Waren: {Mid(without)}");
            }
            finally
            {
                DisplayServer.WindowSetVsyncMode(sync);
                Engine.MaxFps = limit;
                RenderingServer.ViewportSetMeasureRenderTime(view, false);
            }

            double Cost(int rounds, Action work)
            {
                var times = new List<double>();
                for (int i = 0; i < rounds; i++)
                {
                    long from = Stopwatch.GetTimestamp();
                    work();
                    times.Add(Stopwatch.GetElapsedTime(from).TotalMilliseconds);
                }
                return times.Order().ElementAt(rounds / 2);
            }
            int corners = 0;
            double waren = Cost(25, () =>
            {
                corners = 0;
                foreach (var p in wall)
                {
                    var m = new MeshData();
                    EmitShelfForPerf(s, m, p);
                    corners += m.VertexCount;
                }
            });
            var pos = At(0, 2).Chunk;
            double land = Cost(25, () => ChunkMesher.Build(pos, ChunkMesher.Region(s.Client.World, pos), s.Client.World, ChunkMesher.StageNear));
            Note($"Aufbau: Waren aller 100 Regale {waren:0.00} ms ({corners} Ecken), ein Stück Welt mit den Regalen {land:0.00} ms");
        }
    }

    private static void EmitShelfForPerf(GameSession s, MeshData m, BlockPos p) =>
        Models.EmitShelved(m, s.Client.World.GetBlock(p), s.Client.Displays[p], 1, 0, s.Client.Guns, s.Client.ShelfSpots.GetValueOrDefault(p));
}
