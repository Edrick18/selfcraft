using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Der Geologenhammer schlägt eine Probe ab: Splitter in den Farben des Gesteins springen von der getroffenen Seite, dazu etwas Staub.</summary>
public partial class ParticleRenderer
{
    private const int RockChips = 18, RockDust = 6;

    /// <summary><paramref name="at"/> ist die Stelle des Schlags, wie der Server sie mit dem Klang meldet (<see cref="Prospecting.HitPoint"/>).</summary>
    public void OnRockStruck(Vec3d at)
    {
        var (block, nx, ny, nz) = Prospecting.HitBlock(at);
        var colors = ParticleSim.BlockColors(_client.World.GetBlock(block));
        _sim.SpawnLight = LightAt(block.Offset(nx, ny, nz));
        _sim.Chips(block, nx, ny, nz, colors, RockChips, dusty: false);
        _sim.Chips(block, nx, ny, nz, colors, RockDust, dusty: true);
    }
}
