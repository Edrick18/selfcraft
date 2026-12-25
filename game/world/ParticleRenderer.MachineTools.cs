using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

/// <summary>Werkzeugmaschinen: Vom Meißel und vom Fräser fallen Späne in der Farbe des Metalls (oder helle vom Holz).</summary>
public partial class ParticleRenderer
{
    /// <param name="at">Schneide des Werkzeugs.</param>
    /// <param name="away">Wohin die Späne fliegen.</param>
    /// <param name="blank">Der Rohling.</param>
    /// <param name="inside">Hinter dem Fenster des Fertigungszentrums: Dort fallen sie nur kurz.</param>
    public void OnChipped(Vec3d at, Vec3d away, ushort blank, bool inside)
    {
        var light = LightAt(at.ToBlockPos());
        var (r, g, b) = ChipColor(blank);
        for (int i = 0; i < 2; i++)
        {
            float shade = R(0.8f, 1.12f), speed = inside ? R(0.1f, 0.35f) : R(0.35f, 1.1f);
            _sim.Add(new Particle
            {
                Kind = ParticleKind.Chip, R = Lit(r, shade), G = Lit(g, shade), B = Lit(b, shade), SkyLight = light.Item1, BlockLight = inside ? (byte)System.Math.Max((int)light.Item2, 13) : light.Item2,
                X = at.X + R(-0.02f, 0.02f), Y = at.Y + R(0, 0.03f), Z = at.Z + R(-0.02f, 0.02f),
                Vx = (float)away.X * speed + R(-0.25f, 0.25f), Vy = (float)away.Y * speed + R(0.2f, inside ? 0.5f : 1.2f), Vz = (float)away.Z * speed + R(-0.25f, 0.25f),
                Life = inside ? R(0.15f, 0.3f) : R(0.5f, 1.1f), Size = R(0.014f, 0.03f), Angle = R(0, 6.28f), Spin = R(-14, 14), Phase = R(0, 6.28f),
            });
        }

        static byte Lit(int c, float shade) => (byte)System.Math.Clamp(c * shade, 0, 255);
    }

    private static (int R, int G, int B) ChipColor(ushort blank) => MachiningItems.SwarfOf(blank) switch
    {
        ItemIds.SwarfCopper => (206, 124, 82),
        ItemIds.SwarfBronze => (186, 136, 74),
        ItemIds.SwarfBrass => (212, 178, 92),
        ItemIds.SwarfCastIron => (88, 90, 94),
        0 => (208, 172, 120), // Holz
        _ => (176, 182, 190),
    };
}
