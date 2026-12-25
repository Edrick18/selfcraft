using System;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

// Pflug: Erdkrumen
public partial class ParticleRenderer
{
    /// <summary>
    /// Vor der Schar bricht der Boden auf: Krumen und kleine Schollen fliegen niedrig zu beiden Seiten, hinter den Streichbrettern rollen sie aus.
    /// <paramref name="soil"/> ist der Boden dort (schon Acker oder noch Gras).
    /// </summary>
    public void OnSoilThrown(Vec3d at, double heading, ushort soil)
    {
        var colors = ColorsOf(Soil.Dirt(Soil.GroundTier(soil)));
        if (colors.Count == 0) return;
        var (sky, block) = LightAt((at + new Vec3d(0, 0.4, 0)).ToBlockPos());
        Vec3d ahead = Draft.Ahead(heading);
        for (int i = 0; i < 7; i++)
        {
            int side = i % 2 == 0 ? -1 : 1;
            float outward = R(0.5f, 1.7f), along = R(0.2f, 1.1f), from = R(0.12f, 0.42f), fore = R(-0.25f, 0.55f);
            var (r, g, b) = colors[_rng.Next(colors.Count)];
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Chip, R = r, G = g, B = b, SkyLight = sky, BlockLight = block,
                X = at.X + ahead.X * fore - ahead.Z * side * from, Y = at.Y + R(0, 0.12f), Z = at.Z + ahead.Z * fore + ahead.X * side * from,
                Vx = (float)(ahead.X * along - ahead.Z * side * outward), Vy = R(0.7f, 1.9f), Vz = (float)(ahead.Z * along + ahead.X * side * outward),
                Life = R(1.2f, 2.6f), Size = i < 2 ? R(0.06f, 0.1f) : R(0.025f, 0.055f), Angle = R(0, MathF.Tau), Spin = R(-7, 7), Phase = R(0, MathF.Tau),
            });
        }
    }
}
