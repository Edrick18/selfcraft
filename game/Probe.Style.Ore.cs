using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Vintage-Ton, Gestein und Boden: was der Schaustand nicht zeigt, nämlich Erze bei schwachem Fackellicht, Äcker neben dem Rasen, Fels und Wald in der Landschaft.</summary>
public partial class Probe
{
    private async Task StyleGround(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);

        // Äcker in allen Güten, dahinter Feldfrüchte
        var fields = BlockRegistry.All.Where(d => d.Name.StartsWith("Ackerboden (", StringComparison.Ordinal)).Take(5).ToArray();
        ushort[] crops = [BlockIds.Wheat0, BlockIds.Carrot0, BlockIds.Flax0, BlockIds.Rye0, BlockIds.Cabbage0];
        var b = new Dictionary<BlockPos, ushort>();
        for (int k = 0; k < fields.Length; k++)
        for (int x = 0; x < 2; x++)
        for (int z = 0; z < 5; z++)
        {
            b[P(-5 + k * 2 + x, -1, -4 - z)] = fields[k].Id;
            if (z >= 2) b[P(-5 + k * 2 + x, 0, -4 - z)] = (ushort)(crops[k] + Math.Min(3, z - 1));
        }
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Seconds(2);
        await BuildingShot(s, "stil_erz_acker", V(-0.5, 0.9, -0.8), V(-0.5, -0.4, -5.5));

        // dunkler Stollen aus Stein: eine lange Wand mit Erz in armer und mittlerer Güte, Fackeln weit auseinander
        b.Clear();
        string[] ores = ["Armer Kupferkies", "Armes Zinnerz", "Armer Hämatit", "Kupferkies", "Zinnerz", "Hämatit", "Steinkohle", "Salpetergestein", "Phosphoritgestein", "Golderz"];
        for (int x = -8; x <= 8; x++)
        for (int y = -1; y <= 5; y++)
        for (int z = -9; z <= 1; z++)
            b[P(x, y, z)] = Math.Abs(x) < 7 && y is >= 0 and < 4 && z is > -8 and < 0 ? BlockIds.Air : BlockIds.Stone;
        for (int k = 0; k < ores.Length; k++)
            if (BlockRegistry.All.FirstOrDefault(d => d.Name == ores[k]) is { } ore)
                foreach (int x in (int[])[0, 1]) b[P(-5 + k % 5 * 2 + x, k < 5 ? 2 : 0, -8)] = ore.Id;
        b[P(-6, 0, -3)] = b[P(6, 0, -3)] = b[P(0, 0, -2)] = BlockIds.Torch;
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        s.Client.SendChat("/zeit 23");
        await Seconds(2.5);
        await BuildingShot(s, "stil_erz_stollen", V(1, 0, -1.4), V(0, 1.4, -8));
        s.Client.SendChat("/zeit 11");
        server.SetBlocks([.. b.Select(p => (p.Key, BlockIds.Air))]);

        await Seconds(2);
        await BuildingShot(s, "stil_erz_berg", V(0, 2, 6), V(6, 12, -40));

        // Felswand in der Nähe, aus zwölf und aus sechs Blöcken Abstand
        if (Cliff(gen, feet.X, feet.Z) is { } wall)
        {
            Note($"Felswand: ({wall.Feet.X}, {wall.Feet.Y}, {wall.Feet.Z})");
            await TravelTo(s, wall, "Felswand", "stil_erz_fels");
            var (dx, dz) = (-Math.Sin(wall.Yaw), -Math.Cos(wall.Yaw));
            var from = s.Player.WorldPosition;
            int nx = (int)Math.Floor(from.X + dx * 5), nz = (int)Math.Floor(from.Z + dz * 5), ny = gen.SurfaceHeight(nx, nz) + 1;
            await BuildingShot(s, "stil_erz_fels_nah", new(nx + 0.5, ny + 0.1, nz + 0.5), new(nx + 0.5 + dx * 5, ny + 2.5, nz + 0.5 + dz * 5), 2);
        }
        else Note("Keine Felswand gefunden");
        foreach (var (at, what, name) in new[]
        {
            (ForestScenery.Edge(gen, feet.X, feet.Z), "Waldrand zur Wiese", "waldrand"), (ForestScenery.Floor(gen, feet.X, feet.Z, giant: false), "Waldboden", "waldboden"),
            (ProbeScenery.Overlook(gen, feet.X, feet.Z, 6000, (x, z) => gen.LandformAt(x, z) is var f && f.Kind == LandformKind.Rolling && f.Weight > 0.7, false, lift: 14), "Hügelland", "huegel"),
        })
            await TravelTo(s, at, what, "stil_erz_" + name);
        s.Client.SendChat($"/tp {feet.X + 0.5} {feet.Y + 0.2} {feet.Z + 0.5}".Replace(',', '.'));
        await Seconds(3);
    }

    /// <summary>Standpunkt zwölf Blöcke vor der nächsten Stelle, an der das Gelände auf vier Blöcken um mindestens zehn steigt.</summary>
    private static Viewpoint? Cliff(TerrainGenerator gen, int cx, int cz)
    {
        for (int r = 24; r < 400; r += 8)
        for (int k = 0; k < 24; k++)
        {
            int x = cx + (int)(Math.Cos(k * Math.Tau / 24) * r), z = cz + (int)(Math.Sin(k * Math.Tau / 24) * r), low = gen.SurfaceHeight(x, z);
            if (gen.GroundAt(x, z).Flooded || gen.Forest01(x, z) > 0.4) continue;
            for (int d = 0; d < 4; d++)
            {
                double yaw = d * Math.PI / 2;
                var (dx, dz) = (-(int)Math.Round(Math.Sin(yaw)), -(int)Math.Round(Math.Cos(yaw)));
                if (gen.SurfaceHeight(x + dx * 4, z + dz * 4) < low + 10 || Math.Abs(gen.SurfaceHeight(x - dx * 8, z - dz * 8) - low) > 3) continue;
                int fx = x - dx * 8, fz = z - dz * 8;
                return new Viewpoint(new BlockPos(fx, gen.SurfaceHeight(fx, fz) + 1, fz), yaw, 0.2);
            }
        }
        return null;
    }
}
