using System;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

// Fallender Sand und Kies: Körner und Staub in der Farbe des Materials
public partial class ParticleRenderer
{
    private const double MostSandPuffs = 14, SandPuffsPerSecond = 32; // rutscht viel auf einmal, stauben nicht alle
    private double _sandPuffs = MostSandPuffs;

    private bool SandPuff(BlockPos at, Vec3d viewer)
    {
        if ((at.Center - viewer).Length > 40 || _sandPuffs < 1) return false;
        _sandPuffs--;
        return true;
    }

    /// <summary>Ein Block löst sich: An seinen unteren Kanten rieselt es heraus.</summary>
    public void OnSandLoosened(BlockPos at, ushort id, (byte Sky, byte Block) light, Vec3d viewer)
    {
        if (!SandPuff(at, viewer)) return;
        bool gravel = MoreSands.IsGravel(id);
        for (int i = 0; i < (gravel ? 7 : 12); i++)
        {
            var (x, z, outX, outZ) = Rim();
            _sim.Add(Grain(ParticleKind.Chip, id, light) with
            {
                X = at.X + x, Y = at.Y + R(0, 0.25f), Z = at.Z + z, Vx = outX * R(0.1f, 0.5f), Vy = R(-0.4f, 0.4f), Vz = outZ * R(0.1f, 0.5f),
                Life = R(0.8f, 1.5f), Size = gravel ? R(0.04f, 0.085f) : R(0.02f, 0.045f),
            });
        }
        for (int i = 0; i < 3; i++)
        {
            var (x, z, outX, outZ) = Rim();
            _sim.Add(Grain(ParticleKind.Dust, id, light) with
            {
                X = at.X + x, Y = at.Y + R(0, 0.4f), Z = at.Z + z, Vx = outX * R(0.1f, 0.3f), Vy = R(-0.2f, 0.15f), Vz = outZ * R(0.1f, 0.3f),
                Life = R(0.6f, 1.1f), Size = R(0.2f, 0.34f),
            });
        }
    }

    /// <summary>Ein Block kommt auf: Staub quillt ringsum an der Unterkante hervor, Körner springen weg. Im Wasser staubt nichts.</summary>
    public void OnSandLanded(BlockPos at, ushort id, (byte Sky, byte Block) light, Vec3d viewer)
    {
        if (!SandPuff(at, viewer)) return;
        bool gravel = MoreSands.IsGravel(id), wet = BlockRegistry.IsLiquid(_client.World.GetBlock(at.Offset(0, 1, 0)));
        for (int i = 0; i < (gravel ? 10 : 8); i++)
        {
            var (x, z, outX, outZ) = Rim();
            _sim.Add(Grain(ParticleKind.Chip, id, light) with
            {
                X = at.X + x, Y = at.Y + R(0.05f, 0.3f), Z = at.Z + z, Vx = outX * R(0.5f, 1.6f), Vy = R(0.4f, 1.8f), Vz = outZ * R(0.5f, 1.6f),
                Life = R(0.9f, 1.8f), Size = gravel ? R(0.04f, 0.085f) : R(0.02f, 0.045f),
            });
        }
        for (int i = 0; !wet && i < (gravel ? 8 : 13); i++)
        {
            var (x, z, outX, outZ) = Rim();
            _sim.Add(Grain(ParticleKind.Dust, id, light) with
            {
                X = at.X + x, Y = at.Y + R(0.05f, 0.25f), Z = at.Z + z, Vx = outX * R(0.4f, 1.1f), Vy = R(0.1f, 0.5f), Vz = outZ * R(0.4f, 1.1f),
                Life = R(0.8f, 1.6f), Size = R(0.32f, 0.62f),
            });
        }
    }

    /// <summary>Eine zufällige Stelle am Rand des Blocks (von oben gesehen) und die Richtung hinaus.</summary>
    private (float X, float Z, float OutX, float OutZ) Rim()
    {
        float along = R(0.05f, 0.95f);
        return _rng.Next(4) switch
        {
            0 => (-0.03f, along, -1, R(-0.3f, 0.3f)),
            1 => (1.03f, along, 1, R(-0.3f, 0.3f)),
            2 => (along, -0.03f, R(-0.3f, 0.3f), -1),
            _ => (along, 1.03f, R(-0.3f, 0.3f), 1),
        };
    }

    private Particle Grain(ParticleKind kind, ushort id, (byte Sky, byte Block) light)
    {
        var colors = ColorsOf(id);
        var (r, g, b) = colors.Count > 0 ? colors[_rng.Next(colors.Count)] : ((byte)200, (byte)180, (byte)140);
        return new Particle
        {
            Kind = kind, R = r, G = g, B = b, SkyLight = light.Sky, BlockLight = light.Block, Angle = R(0, MathF.Tau), Spin = R(-5, 5), Phase = R(0, MathF.Tau),
        };
    }
}
