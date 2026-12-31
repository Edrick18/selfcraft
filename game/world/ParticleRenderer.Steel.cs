using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

/// <summary>Konverter und Puddelofen (Paket Steel): Funkengarbe aus der Mündung, brauner Rauch beim Überblasen, Spritzer aus flüssigem Eisen.</summary>
public partial class ParticleRenderer
{
    /// <param name="mouth">Mitte der Mündung.</param>
    /// <param name="way">Wohin sie zeigt.</param>
    /// <param name="count">So viele Funken.</param>
    /// <param name="brown">Das Eisen verbrennt: brauner Rauch.</param>
    public void OnConverterBlow(Vec3d mouth, Vec3d way, int count, bool brown)
    {
        var light = LightAt(mouth.ToBlockPos());
        for (int i = 0; i < count; i++)
        {
            float wide = R(0.4f, 2.4f), turn = R(0, 6.28f), up = R(4.5f, 8.5f);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Spark, R = 255, G = (byte)R(170, 245), B = (byte)R(70, 190), X = mouth.X + R(-0.12f, 0.12f), Y = mouth.Y + R(0, 0.2f), Z = mouth.Z + R(-0.12f, 0.12f),
                Vx = (float)way.X * up + wide * System.MathF.Cos(turn), Vy = (float)way.Y * up, Vz = (float)way.Z * up + wide * System.MathF.Sin(turn),
                Life = R(0.7f, 1.7f), Size = R(0.02f, 0.05f), Phase = R(0, 6.28f),
            });
        }
        for (int i = 0; i < (brown ? 2 : R(0, 1) < 0.2f ? 1 : 0); i++)
        {
            byte grey = (byte)R(95, 130);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Dust, R = brown ? (byte)R(110, 135) : grey, G = brown ? (byte)R(66, 84) : grey, B = brown ? (byte)R(34, 48) : (byte)(grey + 4), SkyLight = light.Item1, BlockLight = light.Item2,
                X = mouth.X + R(-0.2f, 0.2f), Y = mouth.Y + R(0.3f, 0.9f), Z = mouth.Z + R(-0.2f, 0.2f), Vx = R(-0.3f, 0.3f), Vy = R(1.4f, 2.6f), Vz = R(-0.3f, 0.3f),
                Life = R(1.4f, 2.8f), Size = R(0.18f, 0.36f) * (brown ? 1.5f : 1), Angle = R(0, 6.28f), Phase = R(0, 6.28f),
            });
        }
    }

    public void OnIronSpatter(Vec3d at, int count)
    {
        for (int i = 0; i < count; i++)
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Spark, R = 255, G = (byte)R(160, 230), B = (byte)R(50, 120), X = at.X + R(-0.05f, 0.05f), Y = at.Y, Z = at.Z + R(-0.05f, 0.05f),
                Vx = R(-0.7f, 0.7f), Vy = R(0.9f, 2.1f), Vz = R(-0.7f, 0.7f), Life = R(0.3f, 0.7f), Size = R(0.018f, 0.036f), Phase = R(0, 6.28f),
            });
    }
}
