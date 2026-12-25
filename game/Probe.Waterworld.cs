using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Die Wasserwelt, wie sie in der echten Welt entsteht, Bilder in <c>wasser_*.png</c>: See, Teich, ruhiger Fluss, Bach, kühles und warmes Meer,
/// jeweils vom Ufer oder von oben, tauchend am Tag und in der Dämmerung. Dazu die Bilder je Sekunde unter Wasser. Beim Bauen genügt ein Teil: die
/// Umgebungsvariable WASSER_TEIL nennt die Gewässer (see, teich, fluss, bach, meer, warm), leer heißt alle.
/// </summary>
public partial class Probe
{
    private async Task WaterworldLook(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        await Seconds(0.5);

        string only = OS.GetEnvironment("WASSER_TEIL");
        bool Part(string name) => only.Length == 0 || only.Split(',').Contains(name);
        int warm = ProbeScenery.Latitude(server.Climate, hx, hz, 24);
        if (Part("see")) await Dive(s, "See", "see", WaterSite(gen, hx, hz, (x, z, g) => !gen.IsRiver(x, z) && g.Water > WorldConstants.SeaLevel, 4, 6));
        if (Part("teich")) await Dive(s, "Teich", "teich", WaterSite(gen, hx, hz, (x, z, g) => !gen.IsRiver(x, z) && g.Water > WorldConstants.SeaLevel, 2, 3));
        if (Part("fluss")) await Dive(s, "Fluss", "fluss", WaterSite(gen, hx, hz, (x, z, g) => gen.IsRiver(x, z) && gen.RiverAt(x, z) is { Fast: false, Half: > 6 } r && r.Edge < -r.Half * 0.5, 3, 6));
        if (Part("bach")) await Dive(s, "Bach", "bach", WaterSite(gen, hx, hz, (x, z, g) => gen.IsRiver(x, z) && gen.RiverAt(x, z) is { Fast: true, Half: > 1.8 } r && r.Edge < -r.Half * 0.5, 1, 3));
        if (Part("meer")) await Dive(s, "kühles Meer", "meer", WaterSite(gen, hx, hz, (x, z, g) => OpenSea(gen, x, z, g), 5, 9));
        if (Part("warm")) await Dive(s, "warmes Meer", "warm", WaterSite(gen, hx, warm, (x, z, g) => OpenSea(gen, x, z, g) && Corals(gen, x, z, g) >= 40, 5, 9));

        s.Client.SendChat("/zeit 12");
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }

    private static bool OpenSea(TerrainGenerator gen, int x, int z, Ground g) =>
        g.Water == WorldConstants.SeaLevel && !gen.IsRiver(x, z) && Enumerable.Range(0, 8).All(i => gen.GroundAt(x + (int)(Math.Cos(i * Math.Tau / 8) * 40), z + (int)(Math.Sin(i * Math.Tau / 8) * 40)).Flooded);

    /// <summary>So viele Korallen stehen in diesem Chunk auf dem Grund: Das warme Meer zeigt sich am Riff.</summary>
    private static int Corals(TerrainGenerator gen, int x, int z, Ground g)
    {
        var chunk = gen.Generate(new ChunkPos(x >> 5, (g.Height + 1) >> 5, z >> 5));
        int n = 0;
        for (int i = 0; i < 32; i++)
        for (int j = 0; j < 32; j++)
        for (int y = 0; y < 32; y++)
            if (Waterlife.IsCoral(chunk.Get(i, y, j))) n++;
        return n;
    }

    /// <summary>Wo am meisten wächst: die Richtung mit den meisten Korallen in drei bis zwölf Blöcken; null, wenn dort keine stehen.</summary>
    private static double? ReefWay(GameSession s, BlockPos at)
    {
        var world = s.Client.World;
        var count = new int[16];
        for (int dx = -12; dx <= 12; dx++)
        for (int dz = -12; dz <= 12; dz++)
        {
            if (dx * dx + dz * dz is < 9 or > 144) continue;
            int way = (int)Math.Round((Math.Atan2(dz, dx) + Math.Tau) / Math.Tau * 16) % 16;
            for (int y = at.Y - 12; y < at.Y; y++)
                if (Waterlife.IsCoral(world.GetBlock(at.X + dx, y, at.Z + dz)))
                    for (int k = -1; k <= 1; k++) count[(way + k + 16) % 16]++;
        }
        int most = count.Max();
        return most == 0 ? null : Array.IndexOf(count, most) * Math.Tau / 16;
    }

    /// <summary>Die nächste Stelle im Wasser, die passt und zwischen <paramref name="least"/> und <paramref name="most"/> Blöcke tief ist.</summary>
    private static BlockPos? WaterSite(TerrainGenerator gen, int cx, int cz, Func<int, int, Ground, bool> fits, int least, int most)
    {
        for (int far = 0; far <= 6000; far += 12)
        for (int k = 0, n = Math.Max(1, far / 4); k < n; k++)
        {
            double a = k * Math.Tau / n;
            int x = cx + (int)(Math.Cos(a) * far), z = cz + (int)(Math.Sin(a) * far);
            var g = gen.GroundAt(x, z);
            if (g.Flooded && g.Water - g.Height >= least && g.Water - g.Height <= most && fits(x, z, g)) return new BlockPos(x, g.Water, z);
        }
        return null;
    }

    /// <summary>
    /// Dorthin, wo das Wasser am weitesten offen ist: die Richtung, in der die nächsten Blöcke am längsten geflutet sind, mit der Sonne eher im Rücken.
    /// </summary>
    private static double OpenWay(TerrainGenerator gen, BlockPos at, double eye)
    {
        double best = -1, way = 0;
        for (int k = 0; k < 16; k++)
        {
            double a = k * Math.Tau / 16;
            int far = 0;
            while (far < 26 && gen.GroundAt(at.X + (int)(Math.Cos(a) * far), at.Z + (int)(Math.Sin(a) * far)) is { Flooded: true } g && g.Height < eye - 0.6 && g.Water == at.Y) far++;
            if (far > best) (best, way) = (far, a);
        }
        return way;
    }

    private async Task Dive(GameSession s, string what, string shot, BlockPos? site)
    {
        if (site is not { } at)
        {
            Fail($"Wasserwelt: {what} nicht gefunden");
            return;
        }
        var gen = s.Server!.Generator;
        var g = gen.GroundAt(at.X, at.Z);
        int depth = g.Water - g.Height;
        Note($"Wasserwelt, {what}: ({at.X}, {at.Z}), {depth} tief, {s.Server.Climate.MeanTemperature(at.X, at.Z):0} Grad");
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat($"/tp {at.X + 0.5} {at.Y + 1.2} {at.Z + 0.5}".Replace(',', '.'));
        int cx = at.X >> 5, cz = at.Z >> 5;
        bool Near() => Enumerable.Range(-4, 9).All(i => Enumerable.Range(-4, 9).All(j => i * i + j * j > 16 || s.Client.World.HasChunk(new ChunkPos(cx + i, 3, cz + j))));
        for (double waited = 0; waited < 40 && !Near(); waited += 0.5) await Seconds(0.5);

        // Augenhöhe: im tiefen Wasser gut einen Block über dem Grund, im flachen so tief es geht
        double eye = Math.Min(g.Height + 1 + Math.Max(0.6, Math.Min(2.2, depth * 0.45)), at.Y + 0.4), way = ReefWay(s, at) ?? OpenWay(gen, at, eye);
        var ahead = new Vec3d(Math.Cos(way), 0, Math.Sin(way));
        var middle = new Vec3d(at.X + 0.5, 0, at.Z + 0.5);
        var body = middle with { Y = eye - 1.62 };
        await Still(s, middle - ahead * 3 + new Vec3d(0, at.Y + 1.9, 0), middle + ahead * 6 + new Vec3d(0, at.Y - 1, 0), 8);
        Shot($"wasser_{shot}_oben");
        await Still(s, body, middle + ahead * 9 + new Vec3d(0, eye - 1.1, 0), 5);
        Shot($"wasser_{shot}_tag");
        int frames = 0;
        double from = Time.GetTicksMsec();
        for (double t = 0; t < 3; t += GetProcessDeltaTime())
        {
            LookFrom(s, body, middle + ahead * 9 + new Vec3d(0, eye - 1.1, 0));
            s.Player.Body.Velocity = Vec3d.Zero;
            frames++;
            await Frame();
        }
        Note($"Wasserwelt, {what}: {frames * 1000 / (Time.GetTicksMsec() - from):0} Bilder je Sekunde unter Wasser");
        var side = new Vec3d(-ahead.Z, 0, ahead.X);
        await Still(s, body, middle + side * 5 + new Vec3d(0, eye - 1.9, 0), 1.5);
        Shot($"wasser_{shot}_grund");
        await Still(s, body, middle + ahead * 6 + new Vec3d(0, eye + 3.2, 0), 1);
        Shot($"wasser_{shot}_hoch");
        s.Client.SendChat("/zeit 19.5");
        await Still(s, body, middle + ahead * 9 + new Vec3d(0, eye - 1.1, 0), 4);
        Shot($"wasser_{shot}_abend");
    }
}
