using System;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

/// <summary>Der Rauch aus dem Rauchgerät: dichte helle Wölkchen, die den Stock umhüllen und langsam aufsteigen.</summary>
public partial class ParticleRenderer
{
    /// <summary>Ein Volk ist eingeräuchert, <paramref name="at"/> ist die Mitte seines Blocks.</summary>
    public void OnBeeSmoke(Vec3d at)
    {
        var (sky, block) = LightAt(at.ToBlockPos());
        for (int i = 0; i < 46; i++)
        {
            float way = MathF.Tau * R(0, 1), out_ = R(0.35f, 0.62f);
            byte grey = (byte)_rng.Next(188, 232);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Dust, R = grey, G = grey, B = (byte)(grey - 6), SkyLight = sky, BlockLight = block,
                X = at.X + MathF.Cos(way) * out_, Y = at.Y + R(-0.45f, 0.35f), Z = at.Z + MathF.Sin(way) * out_,
                Vx = MathF.Cos(way) * R(-0.1f, 0.35f), Vy = R(0.15f, 0.7f), Vz = MathF.Sin(way) * R(-0.1f, 0.35f),
                Life = R(1.2f, 2.8f), Size = R(0.14f, 0.36f), Angle = R(0, MathF.Tau), Spin = R(-0.8f, 0.8f), Phase = R(0, MathF.Tau),
            });
        }
    }
}
