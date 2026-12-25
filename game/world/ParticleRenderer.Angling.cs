using System;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

/// <summary>Spritzer, wo der Schwimmer aufschlägt, der Fisch zieht oder aus dem Wasser kommt.</summary>
public partial class ParticleRenderer
{
    /// <summary>So viele Tropfen springen an dieser Stelle der Wasserfläche hoch; <paramref name="power"/> 1 ist ein kleiner Platsch.</summary>
    public void OnSplash(Vec3d at, int drops, float power)
    {
        var (sky, block) = LightAt((at + new Vec3d(0, 0.3, 0)).ToBlockPos());
        for (int i = 0; i < drops; i++)
        {
            float way = R(0, MathF.Tau), speed = R(0.25f, 0.95f) * power;
            byte tint = (byte)_rng.Next(206, 246);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Drop, R = (byte)(tint - 30), G = (byte)(tint - 8), B = tint, SkyLight = sky, BlockLight = block,
                X = at.X + MathF.Cos(way) * 0.1, Y = at.Y + 0.04, Z = at.Z + MathF.Sin(way) * 0.1,
                Vx = MathF.Cos(way) * speed, Vy = R(1.1f, 2.6f) * MathF.Sqrt(power), Vz = MathF.Sin(way) * speed,
                Life = R(0.35f, 0.8f), Size = R(0.035f, 0.075f), Angle = R(0, MathF.Tau), Spin = R(-2, 2), Phase = R(0, MathF.Tau),
            });
        }
    }
}
