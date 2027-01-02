using Godot;

namespace Selfcraft.Game.World;

public partial class FireRenderer
{
    /// <summary>Feiner Dampf über Kessel, Kanne und Topf: steigt langsam auf und verfliegt. Wie dicht er ist, sagt <see cref="CpuParticles3D.Color"/>.</summary>
    internal static CpuParticles3D KitchenSteam()
    {
        var p = SteamCloud(16, 2.3, 1, 0.19f, 0.6f, 2f);
        (p.Direction, p.Spread, p.InitialVelocityMin, p.InitialVelocityMax) = (Vector3.Up, 12, 0.14f, 0.28f);
        (p.Gravity, p.DampingMin, p.DampingMax) = (new Vector3(0, 0.03f, 0), 0.02f, 0.06f);
        return p;
    }
}
