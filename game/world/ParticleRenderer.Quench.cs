using System.Collections.Generic;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Heißes Metall im Wasser: Es brodelt, Tropfen springen, und eine weiße Dampfwolke steigt auf, je heißer, desto dichter.</summary>
public partial class ParticleRenderer
{
    private sealed class Steam
    {
        public Vec3d At;
        public (byte Sky, byte Block) Light;
        public float Strength, Left, Lasts, Puffs, Bubbles;
    }

    private const int MostSteams = 8;
    private readonly List<Steam> _steams = [];

    /// <summary>Für den Probelauf: wie viele Dampfwolken gerade aufsteigen.</summary>
    public int SteamClouds => _steams.Count;

    /// <param name="at">Wo das Stück ins Wasser taucht.</param>
    /// <param name="strength">Wie laut es zischt (0..1).</param>
    public void OnQuenched(Vec3d at, float strength)
    {
        if (_steams.Count >= MostSteams) _steams.RemoveAt(0);
        float lasts = 0.5f + 1.2f * strength;
        var steam = new Steam { At = at, Light = LightAt(at.ToBlockPos()), Strength = strength, Left = lasts, Lasts = lasts };
        _steams.Add(steam);
        for (int i = 0; i < 4 + (int)(10 * strength); i++) Puff(steam, 1.5f);
        for (int i = 0; i < 5 + (int)(16 * strength); i++) Hop(steam);
        if (BlockRegistry.IsLiquid(_client.World.GetBlock(at.ToBlockPos()))) Ripples.Add(at, 0.35f + 0.4f * strength);
    }

    private void StepSteam(float dt)
    {
        for (int i = _steams.Count - 1; i >= 0; i--)
        {
            var s = _steams[i];
            if ((s.Left -= dt) <= 0) { _steams.RemoveAt(i); continue; }
            float still = s.Left / s.Lasts; // es wird mit dem Metall schwächer
            s.Puffs += dt * (10 + 45 * s.Strength) * still;
            s.Bubbles += dt * (20 + 70 * s.Strength) * still;
            for (; s.Puffs >= 1; s.Puffs--) Puff(s, 1);
            for (; s.Bubbles >= 1; s.Bubbles--)
            {
                Bubble(s);
                if (R(0, 1) < 0.18f) Hop(s);
            }
        }
    }

    /// <summary>Ein Stück der Wolke: steigt auf und wird langsamer dünner.</summary>
    private void Puff(Steam s, float push)
    {
        byte white = (byte)R(222, 250);
        _sim.Add(new Particle
        {
            Kind = ParticleKind.Dust, R = white, G = white, B = (byte)System.Math.Min(255, white + 4), SkyLight = s.Light.Sky, BlockLight = s.Light.Block,
            X = s.At.X + R(-0.18f, 0.18f), Y = s.At.Y + R(0.05f, 0.2f), Z = s.At.Z + R(-0.18f, 0.18f),
            Vx = R(-0.22f, 0.22f) * push, Vy = R(0.55f, 1.25f) * push, Vz = R(-0.22f, 0.22f) * push,
            Life = R(1.1f, 2.3f), Size = R(0.16f, 0.36f), Angle = R(0, 6.28f), Phase = R(0, 6.28f),
        });
    }

    /// <summary>Eine Blase an der Oberfläche: klein, weiß und gleich wieder weg.</summary>
    private void Bubble(Steam s) => _sim.Add(new Particle
    {
        Kind = ParticleKind.Dust, R = 240, G = 248, B = 255, SkyLight = s.Light.Sky, BlockLight = s.Light.Block,
        X = s.At.X + R(-0.24f, 0.24f), Y = s.At.Y + R(-0.02f, 0.05f), Z = s.At.Z + R(-0.24f, 0.24f),
        Vy = R(0.02f, 0.12f), Life = R(0.18f, 0.4f), Size = R(0.03f, 0.065f), Phase = R(0, 6.28f),
    });

    /// <summary>Ein Tropfen, der aus dem brodelnden Wasser springt.</summary>
    private void Hop(Steam s)
    {
        float a = R(0, 6.28f), out_ = R(0.2f, 0.9f);
        _sim.Add(new Particle
        {
            Kind = ParticleKind.Drop, R = (byte)R(200, 235), G = (byte)R(225, 245), B = 255, SkyLight = s.Light.Sky, BlockLight = s.Light.Block,
            X = s.At.X + System.Math.Cos(a) * 0.12, Y = s.At.Y + 0.06, Z = s.At.Z + System.Math.Sin(a) * 0.12,
            Vx = System.MathF.Cos(a) * out_, Vy = R(1f, 2.2f) * (0.6f + 0.4f * s.Strength), Vz = System.MathF.Sin(a) * out_,
            Life = R(0.4f, 0.8f), Size = R(0.025f, 0.05f), Phase = R(0, 6.28f),
        });
    }
}
