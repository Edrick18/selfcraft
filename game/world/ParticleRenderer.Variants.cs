using System;
using Godot;
using Selfcraft.Core.Effects;

namespace Selfcraft.Game.World;

public partial class ParticleRenderer
{
    /// <summary>
    /// Schwengelpumpe: ein kurzer Strahl aus dem Auslauf, der bis auf die Platte <paramref name="fall"/> Blöcke tiefer fällt und dort liegen bleibt, bis er versickert.
    /// Die Tropfen bleiben im Feld der Pumpe, das für andere fest wäre; darum fallen sie wie Mehl in der Mühle.
    /// </summary>
    public void PumpWater(Vector3 at, float fall, (byte Sky, byte Block) light)
    {
        for (int i = 0; i < 3; i++)
        {
            var p = FromScene(at + new Vector3(R(-0.035f, 0.035f), R(-0.08f, 0), R(-0.035f, 0.035f)));
            byte tint = (byte)_rng.Next(196, 236);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Flour, R = (byte)(tint - 60), G = (byte)(tint - 18), B = tint, SkyLight = light.Sky, BlockLight = light.Block, X = p.X, Y = p.Y, Z = p.Z,
                Vx = R(-0.12f, 0.12f), Vy = R(-1.7f, -1.2f), Vz = R(-0.12f, 0.12f), Life = R(0.35f, 0.6f), Size = R(0.03f, 0.055f), Floor = p.Y - fall, Phase = R(0, MathF.Tau),
            });
        }
    }
}
