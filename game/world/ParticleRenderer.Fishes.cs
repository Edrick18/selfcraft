using Selfcraft.Core.Math;

namespace Selfcraft.Game.World;

/// <summary>Fische an der Oberfläche: Tropfen und Ringe (<see cref="Ripples"/>).</summary>
public partial class ParticleRenderer
{
    /// <summary>Ein springender Fisch durchbricht die Fläche.</summary>
    public void OnFishSplash(Vec3d at, float force)
    {
        _sim.SpawnLight = LightAt((at + new Vec3d(0, 0.5, 0)).ToBlockPos());
        _sim.Splash(at.X, at.Y, at.Z, force);
        Ripples.Add(at, 0.5f + force);
    }

    /// <summary>Ein Fisch schnappt an der Fläche: Ringe, sonst nichts.</summary>
    public void OnFishRing(Vec3d at) => Ripples.Add(at, 0.7f);
}
