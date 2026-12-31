using System;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

/// <summary>Teilchen der Monster: Krümel, wenn eines fällt, der Staubring unter dem Erzrücken, Fetzen beim Schuss des Dornspuckers.</summary>
public partial class ParticleRenderer
{
    private static readonly (byte R, byte G, byte B)[] Mud = [(53, 45, 39), (30, 26, 23), (87, 80, 74), (74, 81, 69)], Shards = [(80, 82, 95), (94, 88, 85), (138, 140, 152), (42, 43, 54)],
        Husks = [(62, 66, 44), (88, 78, 54), (40, 44, 34), (176, 162, 124)], Soot = [(34, 32, 36), (22, 21, 25), (58, 54, 58), (214, 212, 204)],
        Ore = [(70, 68, 72), (122, 66, 44), (148, 84, 52), (30, 29, 32)];

    /// <summary>Farben der Krümel, und ob sie trocken sind: Trockenes staubt und springt weg, Schlamm klatscht zu Boden.</summary>
    private static ((byte R, byte G, byte B)[] Colors, bool Dry) CrumbsOf(EntityKind kind) => kind switch
    {
        EntityKind.Crawler => (Shards, true),
        EntityKind.Spitter => (Husks, true),
        EntityKind.Scurrier => (Soot, true),
        EntityKind.Hulk => (Ore, true),
        >= EntityKind.Bogmaw and <= EntityKind.Urnback => RegionalCrumbs(kind), // ParticleRenderer.NewMonsters.cs
        _ => (Mud, false),
    };

    /// <summary>Ein Monster stirbt: Schlamm klatscht vom Schlickgänger zu Boden, von den anderen springen Splitter, Hüllen oder Kruste ab.</summary>
    public void OnMonsterFell(EntityKind kind, Vec3d at)
    {
        var (colors, dry) = CrumbsOf(kind);
        var def = Creatures.Get(kind);
        var light = LightAt((at + new Vec3d(0, 0.3, 0)).ToBlockPos());
        float wide = (float)def.HalfWidth, high = (float)def.Height;
        for (int i = 0; i < (kind == EntityKind.Hulk ? 46 : 22); i++)
        {
            bool dust = dry && i % 5 == 0; // nasser Schlamm staubt nicht
            var (r, g, b) = colors[_rng.Next(colors.Length)];
            _sim.Add(new Particle
            {
                Kind = dust ? ParticleKind.Dust : ParticleKind.Chip, R = r, G = g, B = b, SkyLight = light.Item1, BlockLight = light.Item2,
                X = at.X + R(-wide, wide), Y = at.Y + R(0.3f, 0.9f) * high, Z = at.Z + R(-wide, wide),
                Vx = R(-1.3f, 1.3f), Vy = dust ? 0.2f : dry ? R(0.8f, 2.8f) : R(-0.3f, 1.4f), Vz = R(-1.3f, 1.3f),
                Life = dust ? R(0.8f, 1.4f) : R(1.4f, 2.4f), Size = dust ? R(0.2f, 0.35f) : R(0.04f, 0.085f), Angle = R(0, MathF.Tau), Spin = R(-6, 6), Phase = R(0, MathF.Tau),
            });
        }
    }

    /// <summary>Der Erzrücken schlägt auf: Ein Ring aus Staub läuft über den Boden, so weit das Beben reicht, und Steinchen springen hoch.</summary>
    public void OnQuake(Vec3d at)
    {
        var light = LightAt((at + new Vec3d(0, 0.4, 0)).ToBlockPos());
        float reach = (float)Creatures.Get(EntityKind.Hulk).AttackRange;
        const int Puffs = 44;
        for (int i = 0; i < Puffs; i++)
        {
            float a = (i + R(-0.4f, 0.4f)) / Puffs * MathF.Tau, life = R(0.7f, 1.1f), from = R(0.5f, 1.1f);
            byte grey = (byte)_rng.Next(96, 132);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Dust, R = grey, G = (byte)(grey - 5), B = (byte)(grey - 12), SkyLight = light.Item1, BlockLight = light.Item2,
                X = at.X + MathF.Cos(a) * from, Y = at.Y + R(0.02f, 0.18f), Z = at.Z + MathF.Sin(a) * from,
                Vx = MathF.Cos(a) * reach * 1.5f, Vy = R(0.1f, 0.4f), Vz = MathF.Sin(a) * reach * 1.5f,
                Life = life, Size = R(0.3f, 0.55f), Angle = R(0, MathF.Tau), Spin = R(-1, 1), Phase = R(0, MathF.Tau),
            });
        }
        for (int i = 0; i < 26; i++)
        {
            float a = R(0, MathF.Tau), d = R(0.6f, reach);
            var (r, g, b) = Ore[i % 3 == 0 ? 3 : 0];
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Chip, R = r, G = g, B = b, SkyLight = light.Item1, BlockLight = light.Item2,
                X = at.X + MathF.Cos(a) * d, Y = at.Y + 0.05, Z = at.Z + MathF.Sin(a) * d, Vx = R(-0.5f, 0.5f), Vy = R(1.6f, 3.4f), Vz = R(-0.5f, 0.5f),
                Life = R(0.9f, 1.5f), Size = R(0.04f, 0.08f), Angle = R(0, MathF.Tau), Spin = R(-8, 8), Phase = R(0, MathF.Tau),
            });
        }
    }

    /// <summary>Der Dorn fliegt los oder vergeht: Fetzen der Hülle wirbeln auf.</summary>
    public void OnThornHusks(Vec3d at, int count)
    {
        var light = LightAt(at.ToBlockPos());
        for (int i = 0; i < count; i++)
        {
            var (r, g, b) = Husks[_rng.Next(Husks.Length)];
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Chip, R = r, G = g, B = b, SkyLight = light.Item1, BlockLight = light.Item2,
                X = at.X + R(-0.12f, 0.12f), Y = at.Y + R(-0.12f, 0.12f), Z = at.Z + R(-0.12f, 0.12f), Vx = R(-1.1f, 1.1f), Vy = R(0.2f, 1.6f), Vz = R(-1.1f, 1.1f),
                Life = R(0.7f, 1.3f), Size = R(0.035f, 0.07f), Angle = R(0, MathF.Tau), Spin = R(-6, 6), Phase = R(0, MathF.Tau),
            });
        }
    }
}
