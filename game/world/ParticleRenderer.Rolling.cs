using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

/// <summary>Walzwerk: Vom glühenden Stück platzt Zunder ab und rieselt in die Grube, am Spalt sprühen Funken, darüber steht dünner Rauch.</summary>
public partial class ParticleRenderer
{
    /// <summary>Das Stück fasst in den Walzen: eine Garbe Funken gegen die Laufrichtung.</summary>
    private const int BiteSparks = 22;

    /// <param name="gap">Mitte des Walzspalts auf der Walzlinie.</param>
    /// <param name="way">Wohin das Stück läuft.</param>
    /// <param name="half">Halbe Breite des Stücks (Blöcke).</param>
    /// <param name="heat">Seine Temperatur.</param>
    public void OnRolled(Vec3d gap, Vec3d way, float half, double heat)
    {
        var light = LightAt(gap.ToBlockPos());
        var across = new Vec3d(-way.Z, 0, way.X);
        for (int i = 0; i < 2; i++)
        {
            // Zunder: frisch noch rot, fällt neben der Walze hinunter
            float side = R(-half, half), back = R(0.02f, 0.3f);
            bool glows = R(0, 1) < 0.45f;
            var p = gap + across * side + way * back;
            _sim.Add(new Particle
            {
                Kind = glows ? ParticleKind.Spark : ParticleKind.Chip, R = glows ? (byte)235 : (byte)66, G = glows ? (byte)R(70, 130) : (byte)62, B = glows ? (byte)30 : (byte)68,
                SkyLight = light.Item1, BlockLight = light.Item2, X = p.X, Y = p.Y - 0.01, Z = p.Z,
                Vx = (float)(across.X * System.Math.Sign(side)) * R(0.1f, 0.5f), Vy = R(-0.3f, 0.35f), Vz = (float)(across.Z * System.Math.Sign(side)) * R(0.1f, 0.5f),
                Life = glows ? R(0.3f, 0.6f) : R(0.5f, 1f), Size = R(0.018f, 0.034f), Angle = R(0, 6.28f), Spin = R(-8, 8), Phase = R(0, 6.28f),
            });
        }
        Spit(gap, way, across, half);
        if (heat > 700 && R(0, 1) < 0.3f)
        {
            var p = gap + across * R(-half, half) + new Vec3d(0, 0.12, 0) + way * R(-0.15f, 0.3f);
            byte grey = (byte)R(120, 150);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Dust, R = grey, G = grey, B = (byte)(grey + 4), SkyLight = light.Item1, BlockLight = light.Item2, X = p.X, Y = p.Y, Z = p.Z,
                Vx = R(-0.06f, 0.06f), Vy = R(0.25f, 0.5f), Vz = R(-0.06f, 0.06f), Life = R(0.8f, 1.4f), Size = R(0.08f, 0.15f), Angle = R(0, 6.28f), Phase = R(0, 6.28f),
            });
        }
    }

    public void OnRollBite(Vec3d gap, Vec3d way, float half)
    {
        var across = new Vec3d(-way.Z, 0, way.X);
        for (int i = 0; i < BiteSparks; i++) Spit(gap, way, across, half);
    }

    private void Spit(Vec3d gap, Vec3d way, Vec3d across, float half)
    {
        var p = gap + across * R(-half, half) + new Vec3d(0, R(0.02f, 0.12f), 0) - way * 0.08;
        var v = way * (R(0, 1) < 0.7f ? -R(0.6f, 2.2f) : R(0.5f, 1.4f)) + across * R(-1.1f, 1.1f);
        _sim.Add(new Particle
        {
            Kind = ParticleKind.Spark, R = 255, G = (byte)R(150, 230), B = (byte)R(40, 110), X = p.X, Y = p.Y, Z = p.Z,
            Vx = (float)v.X, Vy = R(0.5f, 2.1f), Vz = (float)v.Z, Life = R(0.3f, 0.75f), Size = R(0.018f, 0.036f), Phase = R(0, 6.28f),
        });
    }
}
