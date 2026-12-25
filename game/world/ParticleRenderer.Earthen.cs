using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Der Holzstampfer trifft: Krümel in den Farben der Erde fliegen von der getroffenen Seite, dazu etwas Staub.</summary>
public partial class ParticleRenderer
{
    private const int EarthCrumbs = 9, EarthDust = 7;

    /// <summary><paramref name="at"/> ist die Stelle des Schlags, wie der Server sie mit dem Klang meldet (<see cref="Prospecting.HitPoint"/>).</summary>
    public void OnEarthRammed(Vec3d at)
    {
        var (block, nx, ny, nz) = Prospecting.HitBlock(at);
        var colors = ParticleSim.BlockColors(_client.World.GetBlock(block));
        _sim.SpawnLight = LightAt(block.Offset(nx, ny, nz));
        _sim.Chips(block, nx, ny, nz, colors, EarthCrumbs, dusty: false);
        _sim.Chips(block, nx, ny, nz, colors, EarthDust, dusty: true);
    }
}
