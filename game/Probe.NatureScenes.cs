using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Die freie Natur an festen Stellen, für den Vergleich zweier Stände: Hänge, Felswände, Boden, Halme, Blumen, Stufenseiten und Kristalle. Gebaut wird
/// nur ein Gestell für die Kristalle und eine kleine Wiese, beide hoch über dem Land; Wind, Wolken, Tiere und Anzeigen sind aus.
/// </summary>
public partial class Probe
{
    /// <summary>Ein Standpunkt: Spalte, Augen über dem Boden, Blick (0 = nach Norden, π/2 = nach Westen) und Neigung.</summary>
    private readonly record struct NatureSpot(string Name, int X, int Z, double Up, double Yaw, double Pitch, int Month = 5, double Hour = 11);

    private static readonly NatureSpot[] NatureSpots =
    [
        new("berge", 512125, 512002, 1.7, 0.79, 0.08),                          // g33
        new("berge_hoch", 512125, 512002, 14, 0.79, -0.15),
        new("berge_abend", 512125, 512002, 1.7, 0.79, 0.08, Hour: 17.6),
        new("berge_herbst", 512125, 512002, 1.7, 0.79, 0.08, Month: 10),
        new("berge_winter", 512125, 512002, 1.7, 0.79, 0.08, Month: 1),
        new("felswand", 512127, 512028, 1.7, 1.57, 0.12),                       // g34
        new("felswand_hoch", 512127, 512028, 16, 1.57, -0.05),
        new("felswand_morgen", 512127, 512028, 1.7, 1.57, 0.12, Hour: 7.5),
        new("blumen", 512101, 512072, 1.7, -2.36, -0.3),                        // g40
        new("blumen_weit", 512101, 512072, 6, -2.36, -0.3),
        new("start", 511927, 512030, 1.7, 2.4 + Math.PI, -0.1),                 // g1
        new("start_ufer", 511927, 512030, 1.7, 2.4, -0.15),                     // g2
        new("wald", 512471, 511053, 1.7, 0.6, -0.2),                            // g31
        new("wald_herbst", 512471, 511053, 1.7, 0.6, -0.2, Month: 10),
        new("steppe", 511447, 515053, 1.7, 0.6, -0.12),                         // g17
        new("regenwald", 510167, 527053, 1.7, 0.6, -0.12),                      // g18
        new("tundra", 514135, 495053, 1.7, 0.6, -0.12),                         // g19
        new("tundra_sommer", 514135, 495053, 5, 0.6, -0.2, Month: 7),
    ];

    private Task NatureScenes(GameSession s) => OnTheMeadow(s, async (camera, home) =>
    {
        int month = 5;
        (int X, int Z)? last = null;
        foreach (var spot in NatureSpots)
        {
            if (spot.Month != month)
            {
                s.Client.SendChat("/monat " + spot.Month);
                month = spot.Month;
                await Seconds(3); // die Färbung wird alle 2 s nachgezogen
            }
            if (last != (spot.X, spot.Z))
            {
                double load = await ReachPlace(s, NatureFeet(s, spot));
                Note($"== Natur, {spot.Name}: ({spot.X}, {NatureFeet(s, spot).Y:0}, {spot.Z}), da nach {load:0} s");
                last = (spot.X, spot.Z);
            }
            await Until(() => s.Server!.PendingSeasonChunks == 0, 40, "Eis und Schnee auf dem Stand des Monats");
            await AllBuilt(s, "Natur, " + spot.Name);
            s.Client.SendChat("/zeit " + spot.Hour.ToString(System.Globalization.CultureInfo.InvariantCulture));
            await NatureShot(s, camera, NatureFeet(s, spot) + new Vec3d(0, spot.Up, 0), spot.Yaw, spot.Pitch, spot.Name);
        }
        s.Client.SendChat("/monat 5");
        s.Client.SendChat("/zeit 11");
        await Seconds(3);
        await NatureStage(s, camera);
        await NatureClose(s, camera);
        await NatureCrystals(s, camera);
    });

    private static Vec3d NatureFeet(GameSession s, NatureSpot spot) => new(spot.X + 0.5, s.Server!.Generator.SurfaceHeight(spot.X, spot.Z) + 1, spot.Z + 0.5);

    private async Task NatureShot(GameSession s, Camera3D camera, Vec3d eye, double yaw, double pitch, string name)
    {
        double flat = Math.Cos(pitch);
        Aim(s, camera, eye, eye + new Vec3d(-Math.Sin(yaw) * flat, Math.Sin(pitch), -Math.Cos(yaw) * flat));
        await Seconds(1.5);
        Shot("natur_" + name);
    }

    /// <summary>
    /// Eine gebaute Wiese mit drei Stufen, festem Bewuchs und einem Streifen Erde und Kies, hoch über dem Land: Block für Block in jedem Stand gleich, darum lassen sich
    /// hier Farben und Körnung zweier Stände vergleichen, auch wenn sich das Gelände geändert hat.
    /// </summary>
    private async Task NatureStage(GameSession s, Camera3D camera)
    {
        await ReachPlace(s, NatureFeet(s, new NatureSpot("Gestell", 512101, 512072, 0, 0, 0)));
        int x0 = 512085, z0 = 512060, y0 = s.Server!.Generator.SurfaceHeight(x0 + 8, z0 + 8) + 40;
        var build = new List<(BlockPos, ushort)>();
        for (int x = 0; x < 16; x++)
        for (int z = 0; z < 16; z++)
        {
            int top = z < 3 ? 3 : z < 6 ? 2 : z < 9 ? 1 : 0;
            bool patch = top == 0 && x >= 11 && z >= 11;
            if (patch) build.Add((new BlockPos(x0 + x, y0 - 1, z0 + z), BlockIds.Stone)); // sonst fiele der Kies
            for (int y = 0; y < top; y++) build.Add((new BlockPos(x0 + x, y0 + y, z0 + z), BlockIds.Dirt));
            build.Add((new BlockPos(x0 + x, y0 + top, z0 + z), !patch ? BlockIds.Grass : x < 13 ? BlockIds.Dirt : BlockIds.Gravel));
            if (top > 0 && x is > 4 and < 8 || patch || top == 0 && z > 9) continue; // vor der Mitte frei: dort sieht man die Stufen und den Boden
            ushort plant = ((x * 7 + z * 13) % 11) switch
            {
                0 or 1 or 2 or 3 => BlockIds.TallGrass,
                4 => (ushort)(BlockIds.Flower0 + (x + z) % 6),
                5 => x % 2 == 0 ? BlockIds.Shrub : BlockIds.Fern,
                _ => BlockIds.Air,
            };
            if (plant != BlockIds.Air) build.Add((new BlockPos(x0 + x, y0 + top + 1, z0 + z), plant));
        }
        for (int i = 0; i < 6; i++) build.Add((new BlockPos(x0 + 1 + i, y0 + 1, z0 + 13), (ushort)(BlockIds.Flower0 + i)));
        for (int i = 0; i < 3; i++) build.Add((new BlockPos(x0 + 8 + i, y0 + 1, z0 + 13), BlockIds.TallGrass));
        s.Server.SetBlocks([.. build]);
        await Until(() => s.Client.World.GetBlock(new BlockPos(x0 + 8, y0 + 1, z0 + 13)) == BlockIds.TallGrass, 8, "Wiesengestell steht");
        await AllBuilt(s, "Wiesengestell");
        var at = new Vec3d(x0, y0 + 1, z0);
        await See("weit", new Vec3d(8, 0.5, 7), new Vec3d(8, 5.5, 18.5));
        await See("stufe", new Vec3d(6.5, 0.6, 9), new Vec3d(6.8, 1.5, 11.6));
        await See("boden", new Vec3d(8.5, 0, 11), new Vec3d(8.5, 1.7, 12.2));
        await See("rand", new Vec3d(12, 0, 12.5), new Vec3d(10.2, 2.2, 14.6));
        await See("blumen", new Vec3d(4, 0.45, 13.5), new Vec3d(4, 1.1, 16));
        await See("halme", new Vec3d(9.5, 0.45, 13.5), new Vec3d(9.5, 0.9, 15.3));

        async Task See(string name, Vec3d to, Vec3d from)
        {
            Aim(s, camera, at + from, at + to);
            await Seconds(1.5);
            Shot("natur_gestell_" + name);
        }
    }

    /// <summary>Boden, Halme, Blumen und Stufen aus ein bis vier Blöcken Entfernung, rings um die Blumenwiese.</summary>
    private async Task NatureClose(GameSession s, Camera3D camera)
    {
        var gen = s.Server!.Generator;
        var world = s.Client.World;
        const int cx = 512101, cz = 512072;
        await ReachPlace(s, new Vec3d(cx + 0.5, gen.SurfaceHeight(cx, cz) + 1, cz + 0.5));
        await AllBuilt(s, "Natur, nah");
        int Top(int x, int z) => gen.SurfaceHeight(x, z);
        ushort On(int x, int z) => world.GetBlock(new BlockPos(x, Top(x, z) + 1, z));
        bool Grass(int x, int z) => BlockIds.IsSward(world.GetBlock(new BlockPos(x, Top(x, z), z)));
        var near = Enumerable.Range(-40, 81).SelectMany(x => Enumerable.Range(-40, 81).Select(z => (X: cx + x, Z: cz + z)))
            .OrderBy(p => (p.X - cx) * (p.X - cx) + (p.Z - cz) * (p.Z - cz)).ToList();

        // freie Rasenfläche, fast von oben
        if (near.Where(p => Enumerable.Range(-1, 3).All(i => Enumerable.Range(-1, 3).All(j => Grass(p.X + i, p.Z + j) && Top(p.X + i, p.Z + j) == Top(p.X, p.Z))))
                .Select(p => ((int X, int Z)?)p).OrderBy(p => Enumerable.Range(0, 9).Count(i => On(p!.Value.X + i % 3 - 1, p.Value.Z + i / 3 - 1) != BlockIds.Air)).FirstOrDefault() is { } turf)
            await From(turf, 1.6, 2.2, "boden_nah", 0);
        else Fail("Natur: kein Rasen");
        foreach (int rise in new[] { 1, 2 })
        {
            // Stufe nach Norden, davor drei Blöcke eben, in der Mitte frei
            var step = near.Where(p => Enumerable.Range(-1, 3).All(i => Grass(p.X + i, p.Z) && Top(p.X + i, p.Z) == Top(p.X, p.Z)
                    && Enumerable.Range(1, 3).All(j => Top(p.X + i, p.Z + j) == Top(p.X, p.Z) - rise)) && !gen.HasTree(p.X, p.Z + 3, Top(p.X, p.Z + 3)))
                .Select(p => ((int X, int Z)?)p).FirstOrDefault();
            if (step is { } at) await From(at, 3.2, 0.9, $"stufe_{rise}", -0.6);
            else Note($"Natur: keine Stufe von {rise}");
        }
        foreach (var (what, name) in new (Func<ushort, bool>, string)[] { (id => id == BlockIds.TallGrass, "halm"), (id => id >= BlockIds.Flower0 && id < BlockIds.Flower0 + 4, "blume"), (id => id == BlockIds.Flower0 + 4 || id == BlockIds.Flower0 + 5, "blume_2"), (id => id == BlockIds.Shrub, "busch") })
        {
            var plant = near.Where(p => what(On(p.X, p.Z)) && Top(p.X, p.Z + 1) <= Top(p.X, p.Z) && Top(p.X, p.Z + 2) <= Top(p.X, p.Z) && !what(On(p.X, p.Z + 1)) && On(p.X, p.Z + 2) != BlockIds.Shrub)
                .Select(p => ((int X, int Z)?)p).FirstOrDefault();
            if (plant is { } at) await From(at, 1.8, 0.9, name, 0.35);
            else Note($"Natur: kein {name}");
        }

        async Task From((int X, int Z) at, double away, double up, string name, double aim)
        {
            var to = new Vec3d(at.X + 0.5, Top(at.X, at.Z) + 1 + aim, at.Z + 0.5);
            Aim(s, camera, to + new Vec3d(0.3, up, away), to);
            await Seconds(1.2);
            Shot("natur_nah_" + name);
            Note($"Natur, {name}: ({at.X}, {Top(at.X, at.Z)}, {at.Z})");
        }
    }

    /// <summary>Kristalle am Tag auf Granit, dann dieselben in einer Kammer im Dunkeln mit einer Fackel, zuletzt ein gewachsenes Nest.</summary>
    private async Task NatureCrystals(GameSession s, Camera3D camera)
    {
        var gen = s.Server!.Generator;
        int x0 = 512101, z0 = 512100, y0 = gen.SurfaceHeight(x0, z0) + 30;
        ushort[] kinds = [BlockIds.Quartz, BlockIds.Amethyst, MoreCrystals.Id(MoreCrystals.Quartz, MoreCrystals.Large, false), MoreCrystals.Id(MoreCrystals.Rose, MoreCrystals.Big, false),
            MoreCrystals.Id(MoreCrystals.Smoky, MoreCrystals.Large, false), MoreCrystals.Id(MoreCrystals.Olivine, MoreCrystals.Cluster, false), MoreCrystals.Id(MoreCrystals.Amethyst, MoreCrystals.Large, false)];
        var room = new List<(BlockPos, ushort)>();
        for (int i = 0; i < 7; i++)
        for (int j = -2; j <= 2; j++) room.Add((new BlockPos(x0 + i, y0, z0 + j), BlockIds.Granite));
        for (int i = 0; i < 7; i++) room.Add((new BlockPos(x0 + i, y0 + 1, z0), kinds[i]));
        for (int i = 0; i < 7; i++)
        for (int j = 1; j <= 3; j++) room.Add((new BlockPos(x0 + i, y0 + j, z0 - 2), BlockIds.Granite));
        s.Server.SetBlocks([.. room]);
        await Until(() => s.Client.World.GetBlock(new BlockPos(x0 + 6, y0 + 1, z0)) == kinds[6], 8, "Kristalle stehen");
        await AllBuilt(s, "Kristalle");
        var mid = new Vec3d(x0 + 3.5, y0 + 1.4, z0 + 0.5);
        await See("kristalle_tag", mid, mid + new Vec3d(0, 0.9, 3.6));
        await See("kristalle_nah", mid + new Vec3d(-1, 0, 0), mid + new Vec3d(-1.4, 0.5, 1.7));
        var dark = new List<(BlockPos, ushort)>();
        for (int i = -1; i <= 7; i++)
        for (int j = -2; j <= 6; j++)
        for (int up = 0; up <= 4; up++)
            if (i is -1 or 7 || j is -2 or 6 || up is 0 or 4) dark.Add((new BlockPos(x0 + i, y0 + up, z0 + j), BlockIds.Granite));
        dark.Add((new BlockPos(x0 + 5, y0 + 1, z0 + 2), BlockIds.Torch));
        s.Server.SetBlocks([.. dark]);
        await Seconds(2);
        await AllBuilt(s, "Kristalle im Dunkeln");
        await See("kristalle_fackel", mid, mid + new Vec3d(0, 0.9, 3.6));

        var nest = new Vec3d(511479.5, 35.5, 511414.5); // g43: dort wachsen 85 im Chunk
        await ReachPlace(s, nest + new Vec3d(0, 0.5, 0));
        await AllBuilt(s, "Kristallnest");
        var feet = nest.ToBlockPos();
        foreach (var (dx, dz) in new[] { (3, 0), (-3, 0), (0, 3), (0, -3), (3, 3), (-3, -3), (3, -3), (-3, 3) })
        {
            if (!Enumerable.Range(1, 3).All(k => Enumerable.Range(1, 2).All(up => s.Client.World.GetBlock(feet.Offset(dx * k / 3, up, dz * k / 3)) == BlockIds.Air))) continue;
            var eye = nest + new Vec3d(dx, 1.6, dz);
            // die Fackel seitlich neben der Blicklinie, sonst steht sie vor der Kamera
            var (ux, uz) = (Math.Sign(dx), Math.Sign(dz));
            var torch = new[] { (-uz, ux), (uz, -ux), (ux - uz, uz + ux), (ux + uz, uz - ux) }.SelectMany(p => new[] { 1, 0, 2 }.Select(up => feet.Offset(p.Item1, up, p.Item2)))
                .Where(p => s.Client.World.GetBlock(p) == BlockIds.Air).Select(p => (BlockPos?)p).FirstOrDefault() ?? eye.ToBlockPos();
            s.Server.SetBlocks([(torch, BlockIds.Torch)]);
            await Seconds(1.5);
            await AllBuilt(s, "Fackel am Nest");
            await See("kristallnest", nest + new Vec3d(0, 0.3, 0), eye + new Vec3d(dx * 0.1, 0.35, dz * 0.1));
            return;
        }
        Note("Natur: am Kristallnest ist kein Platz");

        async Task See(string name, Vec3d to, Vec3d from)
        {
            Aim(s, camera, from, to);
            await Seconds(1.5);
            Shot("natur_" + name);
        }
    }

    /// <summary>Was ein Bild an fünf festen Stellen der Natur kostet, zweimal hintereinander, damit man die Streuung sieht.</summary>
    private Task PerfNature(GameSession s) => OnTheMeadow(s, async (camera, home) =>
    {
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        try
        {
            foreach (string name in new[] { "berge", "felswand", "blumen", "wald", "steppe" })
            {
                var spot = NatureSpots.First(p => p.Name == name);
                await ReachPlace(s, NatureFeet(s, spot));
                await AllBuilt(s, "Messung, " + name);
                s.Client.SendChat("/zeit 11");
                await NatureShot(s, camera, NatureFeet(s, spot) + new Vec3d(0, spot.Up, 0), spot.Yaw, spot.Pitch, "mess_" + name);
                DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
                Engine.MaxFps = 0;
                await MeasureLoad(viewport, 1);
                for (int i = 0; i < 8; i++) Note($"Messung {name,-9} {await MeasureLoad(viewport, 2)}");
                DisplayServer.WindowSetVsyncMode(sync);
                Engine.MaxFps = limit;
            }
        }
        finally
        {
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
    });
}
