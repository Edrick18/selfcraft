using System;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Teilchen der Boote (<see cref="BoatRig"/>): Tropfen vom Riemen und Gischt am Bug. Stellen im Rahmen der Szene. Das Licht bringt das Boot mit
/// (Himmel und Lampen, 0 bis 15): Es für jeden Tropfen an seiner Stelle zu suchen, dauert fast eine Millisekunde.
/// </summary>
public partial class ParticleRenderer
{
    private static ParticleRenderer? _boats;

    /// <summary>Hier melden sich die Boote; null, solange keine Welt gezeigt wird.</summary>
    public static ParticleRenderer? Boats
    {
        get => _boats is not null && IsInstanceValid(_boats) && _boats.IsInsideTree() ? _boats : null;
        set => _boats = value;
    }

    /// <summary>Sonst hielte das statische Feld die verlassene Welt mitsamt Server im Speicher.</summary>
    public override void _ExitTree()
    {
        if (_boats == this) _boats = null;
    }

    public bool Coin() => _rng.Next(2) == 0;

    private Vec3d FromScene(Vector3 at) => new(at.X + _renderer.Origin.X, at.Y + _renderer.Origin.Y, at.Z + _renderer.Origin.Z);

    private void WaterDrop(Vector3 at, Vector3 v, float size, float life, (byte Sky, byte Block) light)
    {
        var p = FromScene(at);
        byte tint = (byte)_rng.Next(196, 236);
        _sim.Add(new Particle
        {
            Kind = ParticleKind.Drop, R = (byte)(tint - 36), G = (byte)(tint - 6), B = tint, SkyLight = light.Sky, BlockLight = light.Block,
            X = p.X, Y = p.Y, Z = p.Z, Vx = v.X, Vy = v.Y, Vz = v.Z, Life = life, Size = size, Phase = R(0, MathF.Tau),
        });
    }

    /// <summary>Das Blatt taucht ein: eine Handvoll Spritzer nach oben und außen.</summary>
    public void OarDip(Vector3 at, Vector3 outward, (byte Sky, byte Block) light)
    {
        for (int i = 0; i < 16; i++)
            WaterDrop(at + new Vector3(R(-0.14f, 0.14f), 0.02f, R(-0.14f, 0.14f)), outward * R(-0.3f, 0.9f) + new Vector3(R(-0.5f, 0.5f), R(0.9f, 2.1f), R(-0.5f, 0.5f)), R(0.014f, 0.036f), 0.8f, light);
    }

    /// <summary>Tropfen, die vom gehobenen Blatt fallen.</summary>
    public void OarDrip(Vector3 at, Vector3 outward, (byte Sky, byte Block) light) =>
        WaterDrop(at + outward * R(-0.22f, 0.22f) + new Vector3(0, -0.03f, R(-0.06f, 0.06f)), new Vector3(R(-0.15f, 0.15f), R(-0.2f, 0.1f), R(-0.15f, 0.15f)), R(0.014f, 0.028f), 0.9f, light);

    /// <summary>Gischt: vom Bug schräg nach außen, sie fällt neben dem Boot zurück.</summary>
    public void BowSpray(Vector3 at, Vector3 outward, Vector3 ahead, float pace, (byte Sky, byte Block) light) =>
        WaterDrop(at + ahead * R(-0.25f, 0.25f), outward * R(0.8f, 1.9f) + ahead * (pace * R(0.35f, 0.7f)) + Vector3.Up * R(1, 1.2f + pace * 0.11f), R(0.015f, 0.04f), 0.9f, light);

    /// <summary>Was die Luft unter der Schürze eines Luftkissenboots hervorbläst: Wasserstaub oder Staub und Halme vom Boden.</summary>
    public void SkirtBlow(Vector3 at, Vector3 outward, Vector3 pace, ushort ground, (byte Sky, byte Block) light)
    {
        if (BlockRegistry.IsLiquid(ground))
        {
            WaterDrop(at, outward * R(1.2f, 2.8f) + pace * 0.4f + Vector3.Up * R(0.5f, 1.5f), R(0.014f, 0.034f), 0.8f, light);
            return;
        }
        var colors = ColorsOf(ground);
        if (colors.Count == 0) return;
        var (r, g, b) = colors[_rng.Next(colors.Count)];
        bool dust = ParticleSim.IsDusty(ground) || _rng.Next(3) > 0;
        var p = FromScene(at);
        var v = outward * R(1, 2.4f) + pace * 0.3f + Vector3.Up * R(0.25f, 0.9f);
        _sim.Add(new Particle
        {
            Kind = dust ? ParticleKind.Dust : ParticleKind.Chip, R = r, G = g, B = b, SkyLight = light.Sky, BlockLight = light.Block, X = p.X, Y = p.Y, Z = p.Z, Vx = v.X, Vy = v.Y, Vz = v.Z,
            Life = dust ? R(0.6f, 1.3f) : R(0.5f, 1), Size = dust ? R(0.05f, 0.11f) : R(0.018f, 0.035f), Angle = R(0, MathF.Tau), Spin = R(-6, 6), Phase = R(0, MathF.Tau),
        });
    }
}
