using Godot;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Player;

// Mitspieler, der ein Tier am Halfter führt: Der Arm geht etwas nach vorn, das Seil endet in der Faust
public partial class RemotePlayers
{
    /// <summary>Wo die Faust dieses Spielers das Führseil hält (Weltkoordinaten). Solange jemand danach fragt, bleibt der Arm gehoben.</summary>
    public Vec3d? LeadHand(int id)
    {
        if (!_figures.TryGetValue(id, out var f)) return null;
        f.Main.Leads = 0.2;
        var at = f.Main.Fist;
        return new Vec3d(at.X + _renderer.Origin.X, at.Y + _renderer.Origin.Y, at.Z + _renderer.Origin.Z);
    }

    private sealed partial class Arm
    {
        /// <summary>So lange hält der Arm noch ein Führseil (Sekunden).</summary>
        public double Leads { get; set; }

        public Vector3 Fist => Shoulder.ToGlobal(Hand);
    }
}
