using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Hohes Gras an festen Stellen, für den Vergleich zweier Stände: Die Stellen hängen nur an der Welterzeugung, und Wind, Wolken, Tiere und Anzeigen sind aus.
/// Eine dichte Wiese aus 1,5 bis 40 Blöcken, von oben, gegen die Morgensonne und in zwei Jahreszeiten, dazu Steppe, Wald und der Übergang zur Ferne.
/// </summary>
public partial class Probe
{
    private Task GrassLook(GameSession s) => OnTheMeadow(s, async (camera, home) =>
    {
        var gen = s.Server!.Generator;
        if (Grassland(gen, home, (x, z) => !gen.IsSteppe(x, z), 400) is not { } meadow) { Fail("Gras: keine Wiese gefunden"); return; }
        await Go(meadow, "Wiese");
        foreach (var (name, away, up) in new[] { ("nah", 1.5, 1.3), ("5", 5, 1.7), ("15", 15, 2.5), ("40", 40, 6) }) await Take(meadow, "wiese_" + name, away, up, 11);
        await Take(meadow, "wiese_oben", 0.6, 9, 11);
        await Take(meadow, "wiese_schraeg", 9, 9, 11);
        await Take(meadow, "wiese_morgen", 5, 1.7, 7, sunward: true);
        await GrassPrice(s, meadow, camera);
        foreach (var (month, name) in new[] { (10, "herbst"), (1, "winter") })
        {
            s.Client.SendChat("/monat " + month);
            await Seconds(3); // die Färbung wird alle 2 s nachgezogen
            await Until(() => s.Server.PendingSeasonChunks == 0, 40, "Eis und Schnee auf dem Stand des Monats");
            await AllBuilt(s, "Gras, " + name);
            await Take(meadow, "wiese_" + name, 5, 1.7, 11);
            await Take(meadow, "ferne_" + name, 0, 25, 11, ahead: 150);
        }
        s.Client.SendChat("/monat 5");
        await Seconds(3);
        if (Grassland(gen, home, gen.IsSteppe, 6000) is { } steppe)
        {
            await Go(steppe, "Steppe");
            await Take(steppe, "steppe_5", 5, 1.7, 11);
            await Take(steppe, "steppe_15", 15, 2.5, 11);
            await Take(steppe, "steppe_fern", 30, 35, 11, ahead: 150);
        }
        else Fail("Gras: keine Steppe gefunden");
        if (Crowded(gen, (int)home.X, (int)home.Z) is { } wood)
        {
            var floor = new Vec3d(wood.X + 0.5, gen.SurfaceHeight(wood.X, wood.Z) + 1, wood.Z + 0.5);
            await Go(floor, "Wald");
            if (Clearing(s, floor) is { } tuft) await Take(tuft, "wald_5", 4, 1.7, 11);
            else Fail("Gras: im Wald steht kein Büschel frei");
        }
        // Über die Wiese in die Ferne: Ab 128 Blöcken stehen einfache Netze, ab 256 malt der Boden das Gras
        await Go(meadow, "Ferne");
        await Take(meadow, "ferne_flach", 60, 14, 11, ahead: 200);
        await Take(meadow, "ferne_hoch", 60, 45, 11, ahead: 200);
        await Take(meadow, "ferne_mai", 0, 25, 11, ahead: 150); // die Netze wechseln so weit vom Spieler weg, also von dort gesehen

        async Task Go(Vec3d to, string what)
        {
            double load = await ReachPlace(s, to);
            await AllBuilt(s, "Gras, " + what);
            Note($"== Gras, {what}: ({to.X:0}, {to.Y:0}, {to.Z:0}), {Tufts(s, to)} Büschel in 8 Blöcken Umkreis, alles da nach {load:0} s");
        }

        // Aus dieser Entfernung und Höhe über dem Boden auf die Mitte der Wiese, immer aus Süden; gegen die Morgensonne aus Westen
        async Task Take(Vec3d at, string name, double away, double up, int hour, bool sunward = false, double ahead = 0)
        {
            var stand = at + (sunward ? new Vec3d(-away, 0, 0) : new Vec3d(0, 0, away));
            stand = stand with { Y = Math.Max(at.Y, gen.SurfaceHeight((int)Math.Floor(stand.X), (int)Math.Floor(stand.Z)) + 1) + up };
            var to = at + (sunward ? new Vec3d(ahead, 0.6, 0) : new Vec3d(0, 0.4, -ahead));
            Aim(s, camera, stand, to);
            s.Client.SendChat("/zeit " + hour);
            await Seconds(1.5);
            Shot("gras_" + name);
        }
    });

    /// <summary>Wie weit hohes Gras Schatten wirft: dieselben Stellen mit wachsender Weite, dazu Bild und Bildzeit.</summary>
    private Task GrassShade(GameSession s) => OnTheMeadow(s, async (camera, home) =>
    {
        var gen = s.Server!.Generator;
        var places = new List<(string Name, Vec3d At, double Away, double Up, double Ahead)>();
        if (Grassland(gen, home, gen.IsSteppe, 6000) is { } steppe) places.Add(("steppe", steppe, 30, 35, 150));
        if (Grassland(gen, home, (x, z) => !gen.IsSteppe(x, z), 400) is { } meadow) places.Add(("wiese", meadow, 5, 1.7, 40));
        if (Crowded(gen, (int)home.X, (int)home.Z) is { } wood)
        {
            var floor = new Vec3d(wood.X + 0.5, gen.SurfaceHeight(wood.X, wood.Z) + 1, wood.Z + 0.5);
            places.Add(("wald", floor, 5, 1.7, 40));
            places.Add(("krone", floor, 30, 40, 60));
        }
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps, tufts = World.WorldRenderer.TuftShadows;
        try
        {
            foreach (var (name, at, away, up, ahead) in places)
            {
                await ReachPlace(s, at);
                await AllBuilt(s, "Schatten, " + name);
                s.Client.SendChat("/zeit 11");
                var stand = at + new Vec3d(0, 0, away);
                stand = stand with { Y = Math.Max(at.Y, gen.SurfaceHeight((int)Math.Floor(stand.X), (int)Math.Floor(stand.Z)) + 1) + up };
                Aim(s, camera, stand, at + new Vec3d(0, 0.4, -ahead));
                DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
                Engine.MaxFps = 0;
                foreach (int reach in new[] { 1, 3, 1, 3 }) // jede Weite zweimal: So viel schwankt die Messung
                {
                    World.WorldRenderer.TuftShadows = reach;
                    await MeasureLoad(viewport, 1);
                    Note($"Schatten, {name,-6} {reach} Chunks {await MeasureLoad(viewport, 3)}");
                    Shot($"schatten_{name}_{reach}");
                }
                DisplayServer.WindowSetVsyncMode(sync);
                Engine.MaxFps = limit;
            }
        }
        finally
        {
            World.WorldRenderer.TuftShadows = tufts;
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
    });

    /// <summary>Alles übrige Grasartige neben hohem Gras: je Bild links hohes Gras, dann je zwei mal zwei Blöcke einer Art; dahinter steigt die Wiese eine Stufe.</summary>
    private Task GrassKin(GameSession s) => OnTheMeadow(s, async (camera, home) =>
    {
        var server = s.Server!;
        if (Grassland(server.Generator, home, (x, z) => !server.Generator.IsSteppe(x, z), 400) is not { } meadow) { Fail("Gras: keine Wiese gefunden"); return; }
        await ReachPlace(s, meadow);
        var floor = (meadow + new Vec3d(0, 8, 0)).ToBlockPos();
        (string Name, ushort[] Kinds)[] groups =
        [
            ("duerr", [BlockIds.SavannaGrass, BlockIds.DryGrassTuft, BlockIds.SilverGrass]),
            ("ufer", [BlockIds.Reed, BlockIds.Cattail, BlockIds.CottonGrass]),
            ("getreide", [BlockIds.Wheat0 + 3, BlockIds.Rye0 + 3, BlockIds.Flax0 + 3]),
            ("wald", [BlockIds.Fern, BlockIds.TallGrassCut, BlockIds.Heather]),
        ];
        foreach (var (name, kinds) in groups)
        {
            var put = new List<(BlockPos, ushort)>();
            for (int x = -9; x <= 9; x++)
            for (int z = -8; z <= 7; z++)
            {
                int step = z < -3 ? 1 : 0;
                for (int y = 0; y <= 4; y++) put.Add((floor.Offset(x, y, z), y <= step ? BlockIds.Grass : BlockIds.Air));
            }
            ushort[] row = [BlockIds.TallGrass, .. kinds];
            for (int k = 0; k < row.Length; k++)
            for (int i = 0; i < 4; i++) put.Add((floor.Offset(-6 + k * 4 + i % 2, 1, -1 - i / 2), row[k]));
            server.SetBlocks([.. put]);
            await Until(() => s.Client.World.GetBlock(floor.Offset(6, 1, -1)) == row[^1], 5, "Gras, Verwandte: " + name);
            await AllBuilt(s, "Gras, Verwandte: " + name);
            var middle = new Vec3d(floor.X + 0.5, floor.Y + 1, floor.Z - 1);
            s.Client.SendChat("/zeit 11");
            foreach (var (look, away, up) in new[] { ("", 5.0, 1.6), ("_weit", 13.0, 3.0) })
            {
                Aim(s, camera, middle + new Vec3d(0, up, away), middle + new Vec3d(0, 0.5, 0));
                await Seconds(1.5);
                Shot("verwandt_" + name + look);
            }
            Note("Gras, Verwandte, " + name + ": " + string.Join(", ", row.Select(id => BlockRegistry.Get(id).Name)));
        }
    });

    /// <summary>Wind, Wolken, Tiere, Anzeigen und der Arm sind aus, und eine eigene Kamera steht bereit; danach ist alles wie vorher.</summary>
    private async Task OnTheMeadow(GameSession s, Func<Camera3D, Vec3d, Task> shots)
    {
        var home = s.Player.WorldPosition;
        ClearDay(s);
        var before = new[] { GameOptions.Clouds, GameOptions.Sway }.Select(o => (o, GameSettings.Options[o])).ToArray();
        foreach (var (o, _) in before) GameSettings.Set(o, 0);
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        var animals = Find<World.EntityRenderer>(s);
        var eye = s.Player.GetChildren().OfType<Camera3D>().First();
        var camera = new Camera3D { Fov = eye.Fov, Near = eye.Near, Far = eye.Far };
        s.AddChild(camera);
        try
        {
            layers.ForEach(l => l.Visible = false);
            animals.Visible = false;
            eye.Visible = false; // daran hängt der Arm, die Kamera daneben sähe ihn schweben
            await shots(camera, home);
        }
        finally
        {
            eye.Visible = true;
            eye.Current = true;
            camera.QueueFree();
            layers.ForEach(l => l.Visible = true);
            animals.Visible = true;
            foreach (var (o, value) in before) GameSettings.Set(o, value);
            s.Client.SendChat("/monat 5");
        }
        await ReachPlace(s, home);
    }

    private static void Aim(GameSession s, Camera3D camera, Vec3d stand, Vec3d to)
    {
        var look = to - stand;
        camera.Position = s.Renderer.ToLocal(stand);
        camera.Rotation = new Vector3((float)Math.Atan2(look.Y, Math.Sqrt(look.X * look.X + look.Z * look.Z)), (float)Math.Atan2(-look.X, -look.Z), 0);
        camera.Current = true;
    }

    /// <summary>Bildrate vor der Wiese und die Zeit, ihre Netze zu bauen.</summary>
    private async Task GrassPrice(GameSession s, Vec3d at, Camera3D camera)
    {
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        try
        {
            foreach (var (name, away, up, pitch) in new[] { ("in der Wiese", 5.0, 1.7, -0.1f), ("über der Wiese", 30.0, 20.0, -0.4f) })
            {
                camera.Position = s.Renderer.ToLocal(at + new Vec3d(0, up, away));
                camera.Rotation = new Vector3(pitch, 0, 0);
                await MeasureLoad(viewport, 0.7);
                Note($"Gras, {name,-15} {await MeasureLoad(viewport, 3)}");
            }
        }
        finally
        {
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        var chunk = at.ToBlockPos().Chunk;
        foreach (int stage in new[] { ChunkMesher.StageNear, ChunkMesher.StageFar, ChunkMesher.StageHorizon })
        {
            var region = ChunkMesher.Region(s.Client.World, chunk);
            var times = new List<double>();
            int triangles = 0, corners = 0;
            for (int i = 0; i < 40; i++)
            {
                ulong start = Time.GetTicksUsec();
                var mesh = ChunkMesher.Build(chunk, region, s.Client.World, stage).Opaque;
                times.Add((Time.GetTicksUsec() - start) / 1000.0);
                (triangles, corners) = (mesh.Indices.Count / 3, mesh.VertexCount);
            }
            times.Sort();
            Note($"Gras, Netzbau Stufe {stage}: {times[times.Count / 2]:0.00} ms (schnellstes {times[0]:0.00}), {triangles} Dreiecke, {corners} Ecken");
        }
    }

    /// <summary>Das nächste Büschel, vor dem nach Süden fünf Blöcke frei sind.</summary>
    private static Vec3d? Clearing(GameSession s, Vec3d at)
    {
        var feet = at.ToBlockPos();
        var world = s.Client.World;
        foreach (var (dx, dz) in Enumerable.Range(-24, 49).SelectMany(x => Enumerable.Range(-24, 49).Select(z => (x, z))).OrderBy(p => p.x * p.x + p.z * p.z))
        for (int dy = -8; dy <= 8; dy++)
        {
            var p = feet.Offset(dx, dy, dz);
            if (world.GetBlock(p) != BlockIds.TallGrass) continue;
            if (Enumerable.Range(1, 5).All(z => Enumerable.Range(0, 3).All(y => Enumerable.Range(-1, 3).All(x => BlockRegistry.Get(world.GetBlock(p.Offset(x, y, z))).Render is RenderKind.Invisible or RenderKind.Plant))))
                return new Vec3d(p.X + 0.5, p.Y, p.Z + 0.5);
        }
        return null;
    }

    private static int Tufts(GameSession s, Vec3d at)
    {
        var feet = at.ToBlockPos();
        int n = 0;
        for (int dz = -8; dz <= 8; dz++)
        for (int dx = -8; dx <= 8; dx++)
        for (int dy = -3; dy <= 3; dy++)
            if (s.Client.World.GetBlock(feet.Offset(dx, dy, dz)) == BlockIds.TallGrass) n++;
        return n;
    }

    /// <summary>Die Mitte des Chunks mit dem meisten hohen Gras weit und breit, eben und trocken.</summary>
    private static Vec3d? Grassland(TerrainGenerator gen, Vec3d home, Func<int, int, bool> fits, int radius)
    {
        Vec3d? best = null;
        double most = 0;
        int tried = 0;
        foreach (var (dx, dz) in Enumerable.Range(-radius / 48, radius / 48 * 2 + 1).SelectMany(i => Enumerable.Range(-radius / 48, radius / 48 * 2 + 1).Select(j => (i * 48, j * 48))).OrderBy(p => p.Item1 * p.Item1 + p.Item2 * p.Item2))
        {
            if (tried >= 90) break;
            int cx = ((int)home.X + dx) >> 5, cz = ((int)home.Z + dz) >> 5, x = cx * 32 + 16, z = cz * 32 + 16;
            if (!fits(x, z)) continue;
            var ground = gen.GroundAt(x, z);
            if (ground.Flooded) continue;
            var heights = Enumerable.Range(0, 81).Select(i => gen.GroundAt(cx * 32 + i % 9 * 4, cz * 32 + i / 9 * 4)).ToList();
            if (heights.Any(g => g.Flooded) || heights.Max(g => g.Height) - heights.Min(g => g.Height) > 5) continue;
            tried++;
            var chunk = gen.Generate(new BlockPos(x, ground.Height + 1, z).Chunk);
            double score = 0;
            for (int i = 0; i < 32 * 32; i++)
            for (int y = 0; y < 32; y++)
            {
                ushort id = chunk.Get(i & 31, y, i >> 5);
                if (id == BlockIds.TallGrass) score += Math.Max(Math.Abs((i & 31) - 16), Math.Abs((i >> 5) - 16)) < 8 ? 3 : 1;
                else if (Trees.IsLog(id)) score -= 8;
            }
            if (score > most) (most, best) = (score, new Vec3d(x + 0.5, ground.Height + 1, z + 0.5));
        }
        return best;
    }
}
