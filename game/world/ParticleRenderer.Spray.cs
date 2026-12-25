using System;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Der Nebel des Sprühverbands (Gruppe „Ausrüstung“): Er breitet sich so weit aus, wie er auch anderen Spielern hilft.</summary>
public partial class ParticleRenderer
{
    private const int SprayPuffs = 54;

    /// <summary>Ein Sprühverband ist angewendet, <paramref name="at"/> ist die Brust des Behandelten: feine Wölkchen ziehen rundum nach außen.</summary>
    public void OnSpray(Vec3d at)
    {
        var (sky, block) = LightAt(at.ToBlockPos());
        for (int i = 0; i < SprayPuffs; i++)
        {
            float way = MathF.Tau * (i + R(0, 1)) / SprayPuffs, cos = MathF.Cos(way), sin = MathF.Sin(way);
            // Staub kommt etwa halb so viele Blöcke weit, wie er am Anfang je Sekunde fliegt (ParticleSim bremst ihn)
            float speed = R(0.5f, 2) * (float)Outfit.SprayRange;
            byte tint = (byte)_rng.Next(222, 246);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Dust, R = (byte)(tint - 14), G = tint, B = (byte)(tint + 6), SkyLight = sky, BlockLight = block,
                X = at.X + cos * 0.45, Y = at.Y + R(-0.7f, 0.15f), Z = at.Z + sin * 0.45,
                Vx = cos * speed, Vy = R(-0.5f, 0.4f), Vz = sin * speed,
                Life = R(0.9f, 1.9f), Size = R(0.16f, 0.42f), Angle = R(0, MathF.Tau), Spin = R(-1, 1), Phase = R(0, MathF.Tau),
            });
        }
    }
}
