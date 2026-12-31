using System;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

/// <summary>Teilchen der Monster der Gegenden: Krümel beim Tod, aufgeworfener Sand, Eissplitter unter dem Spieß und Scherben der Urne.</summary>
public partial class ParticleRenderer
{
    private static readonly (byte R, byte G, byte B)[] Peat = [(94, 122, 52), (59, 47, 36), (86, 70, 54), (147, 166, 75)], Sand = [(201, 164, 106), (230, 207, 156), (156, 91, 54)],
        Rime = [(214, 232, 242), (150, 196, 220), (52, 62, 88)], Bark = [(92, 72, 54), (62, 48, 38), (110, 140, 60), (176, 134, 84)], Slime = [(227, 207, 198), (201, 143, 141), (126, 224, 212)],
        Clay = [(178, 98, 58), (206, 128, 82), (46, 96, 106), (222, 206, 168)];

    private static ((byte R, byte G, byte B)[] Colors, bool Dry) RegionalCrumbs(EntityKind kind) => kind switch
    {
        EntityKind.Bogmaw => (Peat, false),
        EntityKind.Duneplow => (Sand, true),
        EntityKind.Rimestilt => (Rime, true),
        EntityKind.Stumpling => (Bark, true),
        EntityKind.Palegill => (Slime, false),
        _ => (Clay, true),
    };

    /// <summary>Was man zu einem Schlag oder Geräusch dieser Monster sieht; die Schläge treffen <see cref="Core.Figures.AnimalMotion.StrikeLead"/> nach dem Klang.</summary>
    public void OnMonsterSound(Sound sound, Vec3d at)
    {
        switch (sound)
        {
            case Sound.SandDig: Throw(Sand, at, 16, 0.5f, 1.8f, 0.35f); break;
            case Sound.PlowHeave: Throw(Sand, at, 34, 0.7f, 3.4f, 0.4f); break;
            case Sound.UrnCrack: Throw(Clay, at + new Vec3d(0, 0.4, 0), 18, 0.25f, 2.2f, 0.12f); break;
        }
    }

    private void Throw((byte R, byte G, byte B)[] colors, Vec3d at, int count, float wide, float up, float dusty)
    {
        var light = LightAt((at + new Vec3d(0, 0.4, 0)).ToBlockPos());
        for (int i = 0; i < count; i++)
        {
            bool dust = R(0, 1) < dusty;
            var (r, g, b) = colors[_rng.Next(colors.Length)];
            float a = R(0, MathF.Tau), d = wide * MathF.Sqrt(R(0, 1));
            _sim.Add(new Particle
            {
                Kind = dust ? ParticleKind.Dust : ParticleKind.Chip, R = r, G = g, B = b, SkyLight = light.Item1, BlockLight = light.Item2,
                X = at.X + MathF.Cos(a) * d, Y = at.Y + R(0.02f, 0.15f), Z = at.Z + MathF.Sin(a) * d,
                Vx = MathF.Cos(a) * R(0.2f, 1.4f), Vy = R(0.3f, 1) * up * (dust ? 0.4f : 1), Vz = MathF.Sin(a) * R(0.2f, 1.4f),
                Life = dust ? R(0.6f, 1.2f) : R(0.8f, 1.6f), Size = dust ? R(0.2f, 0.4f) : R(0.03f, 0.07f), Angle = R(0, MathF.Tau), Spin = R(-6, 6), Phase = R(0, MathF.Tau),
            });
        }
    }
}
