using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Schusswaffen: Funken von Pfanne und Mündung, Splitter und Staub, wo ein Geschoss einschlägt (der Block bleibt ganz).</summary>
public partial class ParticleRenderer
{
    public void OnPanLit(Vec3d at)
    {
        _sim.SpawnLight = (15, 15);
        _sim.SolderSparks(at.X, at.Y, at.Z, 6);
    }

    public void OnMuzzle(Vec3d at, Vec3d ahead)
    {
        for (int i = 0; i < 6; i++)
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Spark, R = 255, G = (byte)R(150, 220), B = 90, SkyLight = 15, BlockLight = 15, X = at.X, Y = at.Y, Z = at.Z,
                Vx = (float)ahead.X * R(3, 9) + R(-1.2f, 1.2f), Vy = (float)ahead.Y * R(3, 9) + R(-0.8f, 1.4f), Vz = (float)ahead.Z * R(3, 9) + R(-1.2f, 1.2f),
                Life = R(0.12f, 0.4f), Size = R(0.012f, 0.03f),
            });
    }

    /// <summary>Späne und Funken an der Waffenbank: was gerade bearbeitet wird und womit.</summary>
    public void OnBenchWork(Vec3d at, BenchTool tool, ItemStack work, GunBook guns)
    {
        var light = LightAt(at.ToBlockPos().Offset(0, 1, 0));
        _sim.SpawnLight = light;
        if (tool == BenchTool.Hammer) { _sim.SolderSparks(at.X, at.Y, at.Z, 2); return; }
        var tiles = Models.Item(work, guns).Layers;
        if (work.IsEmpty || tiles.Count == 0) return;
        var (r, g, b) = TextureAtlas.AverageColor((int)tiles[0]);
        for (int i = 0; i < 3; i++)
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Chip, R = r, G = g, B = b, SkyLight = light.Item1, BlockLight = light.Item2, X = at.X + R(-0.03f, 0.03f), Y = at.Y, Z = at.Z + R(-0.03f, 0.03f),
                Vx = R(-0.7f, 0.7f), Vy = R(0.4f, 1.3f), Vz = R(-0.7f, 0.7f), Life = R(0.5f, 0.9f), Size = R(0.012f, 0.032f), Angle = R(0, 6.28f), Spin = R(-8, 8), Phase = R(0, 6.28f),
            });
    }

    /// <summary><paramref name="block"/> 0: ein Tier oder Monster.</summary>
    public void OnBulletHit(Vec3d at, ushort block)
    {
        var light = LightAt(at.ToBlockPos());
        var colors = block == 0 ? [((byte)150, (byte)120, (byte)96), ((byte)112, (byte)84, (byte)66)] : ParticleSim.BlockColors(block);
        if (colors.Count == 0) return;
        // das Licht im getroffenen Block selbst ist schwarz
        if (block != 0)
            foreach (var (x, y, z) in ((int, int, int)[])[(0, 1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)])
                if (LightAt(at.ToBlockPos().Offset(x, y, z)) is var near && near.Item1 + near.Item2 > light.Item1 + light.Item2) light = near;
        for (int i = 0; i < 14; i++)
        {
            var (r, g, b) = colors[i % colors.Count];
            bool dust = i >= 9;
            _sim.Add(new Particle
            {
                Kind = dust ? ParticleKind.Dust : ParticleKind.Chip, R = r, G = g, B = b, SkyLight = light.Item1, BlockLight = light.Item2,
                X = at.X + R(-0.05f, 0.05f), Y = at.Y + R(-0.05f, 0.05f), Z = at.Z + R(-0.05f, 0.05f),
                Vx = dust ? R(-0.4f, 0.4f) : R(-1.8f, 1.8f), Vy = dust ? R(0.1f, 0.6f) : R(0.4f, 2.4f), Vz = dust ? R(-0.4f, 0.4f) : R(-1.8f, 1.8f),
                Life = dust ? R(0.6f, 1.2f) : R(0.7f, 1.4f), Size = dust ? R(0.14f, 0.26f) : R(0.025f, 0.06f), Angle = R(0, 6.28f), Spin = R(-8, 8), Phase = R(0, 6.28f),
            });
        }
    }
}
