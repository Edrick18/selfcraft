using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Game.World;

/// <summary>Pochwerk: Unter dem Schuh spritzen Splitter von dem weg, was im Trog liegt, und eine kleine Wolke Staub steigt auf.</summary>
public partial class ParticleRenderer
{
    private const int StampChips = 6;

    /// <param name="at">Wo der Schuh aufschlägt.</param>
    /// <param name="item">Was gerade zerstoßen wird.</param>
    public void OnStamped(Vec3d at, ushort item)
    {
        var light = LightAt(at.ToBlockPos());
        var (r, g, b) = TextureAtlas.AverageColor(ItemRegistry.Get(item).Tile);
        for (int i = 0; i < StampChips; i++)
        {
            float shade = R(0.75f, 1.2f);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Chip, R = Tint(r, shade), G = Tint(g, shade), B = Tint(b, shade), SkyLight = light.Item1, BlockLight = light.Item2,
                X = at.X + R(-0.08f, 0.08f), Y = at.Y + 0.03, Z = at.Z + R(-0.08f, 0.08f), Vx = R(-0.8f, 0.8f), Vy = R(0.7f, 1.9f), Vz = R(-0.8f, 0.8f),
                Life = R(0.5f, 0.9f), Size = R(0.02f, 0.045f), Angle = R(0, 6.28f), Spin = R(-8, 8), Phase = R(0, 6.28f),
            });
        }
        for (int i = 0; i < 2; i++)
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Dust, R = Tint(r, 1.15f), G = Tint(g, 1.15f), B = Tint(b, 1.15f), SkyLight = light.Item1, BlockLight = light.Item2,
                X = at.X + R(-0.12f, 0.12f), Y = at.Y + 0.08, Z = at.Z + R(-0.12f, 0.12f), Vx = R(-0.2f, 0.2f), Vy = R(0.15f, 0.4f), Vz = R(-0.2f, 0.2f),
                Life = R(0.5f, 0.9f), Size = R(0.12f, 0.2f), Angle = R(0, 6.28f), Phase = R(0, 6.28f),
            });

        static byte Tint(byte c, float by) => (byte)System.Math.Clamp(c * by, 0, 255);
    }
}
