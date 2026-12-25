using System;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

/// <summary>Tiere im Meer: der Blas des Wals, das Schnauben an der Fläche, die Tintenwolke der Krake.</summary>
public partial class ParticleRenderer
{
    /// <summary>Eine Säule aus Tropfen und feinem Nebel, gut drei Blöcke hoch.</summary>
    public void OnWhaleBlow(Vec3d at)
    {
        var (sky, block) = LightAt((at + new Vec3d(0, 0.8, 0)).ToBlockPos());
        for (int i = 0; i < 90; i++)
        {
            float a = R(0, MathF.Tau), wide = R(0, 0.75f), up = R(5, 9.5f);
            byte tint = (byte)_rng.Next(212, 240);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Drop, R = tint, G = (byte)(tint + 8), B = 255, SkyLight = sky, BlockLight = block,
                X = at.X + MathF.Cos(a) * 0.12f, Y = at.Y + 0.1f, Z = at.Z + MathF.Sin(a) * 0.12f,
                Vx = MathF.Cos(a) * wide, Vy = up, Vz = MathF.Sin(a) * wide, Life = R(1.2f, 2.4f), Size = R(0.05f, 0.11f), Angle = R(0, MathF.Tau),
            });
        }
        Mist(at, 26, 3.4f, 0.75f, (232, 240, 248), 1.6f, sky, block);
        Ripples.Add(at, 1.6f);
    }

    /// <summary>Delfin, Robbe oder Schildkröte atmet aus: ein kleiner Sprühstoß.</summary>
    public void OnSeaBreath(Vec3d at)
    {
        var (sky, block) = LightAt((at + new Vec3d(0, 0.5, 0)).ToBlockPos());
        _sim.SpawnLight = (sky, block);
        _sim.Splash(at.X, at.Y, at.Z, 0.12f);
        Mist(at, 6, 0.9f, 0.24f, (232, 240, 248), 0.7f, sky, block);
        Ripples.Add(at, 0.6f);
    }

    /// <summary>Tinte: eine dunkle Wolke, die sich im Wasser ausbreitet und langsam verzieht.</summary>
    public void OnInk(Vec3d at)
    {
        var (sky, block) = LightAt(at.ToBlockPos());
        for (int i = 0; i < 34; i++)
        {
            float a = R(0, MathF.Tau), speed = R(0.2f, 1.5f);
            byte tint = (byte)_rng.Next(14, 34);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Dust, R = tint, G = tint, B = (byte)(tint + 10), SkyLight = sky, BlockLight = block,
                X = at.X + R(-0.15f, 0.15f), Y = at.Y + R(-0.1f, 0.25f), Z = at.Z + R(-0.15f, 0.15f),
                Vx = MathF.Cos(a) * speed, Vy = R(-0.3f, 0.8f), Vz = MathF.Sin(a) * speed,
                Life = R(2, 4.5f), Size = R(0.3f, 0.75f), Angle = R(0, MathF.Tau), Spin = R(-0.6f, 0.6f), Phase = R(0, MathF.Tau),
            });
        }
    }

    private void Mist(Vec3d at, int count, float high, float size, (byte R, byte G, byte B) color, float life, byte sky, byte block)
    {
        for (int i = 0; i < count; i++)
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Dust, R = color.R, G = color.G, B = color.B, SkyLight = sky, BlockLight = block,
                X = at.X + R(-0.2f, 0.2f), Y = at.Y + 0.2f + R(0, high * 0.6f), Z = at.Z + R(-0.2f, 0.2f),
                Vx = R(-0.4f, 0.4f), Vy = R(0.3f, 1) * high, Vz = R(-0.4f, 0.4f),
                Life = R(0.5f, 1) * life, Size = R(0.5f, 1) * size, Angle = R(0, MathF.Tau), Spin = R(-1, 1), Phase = R(0, MathF.Tau),
            });
    }
}
