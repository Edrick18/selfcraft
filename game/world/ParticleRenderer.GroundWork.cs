using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Arbeit an etwas, das in der Welt liegt: Beim Hacken springen Späne in der Farbe des frischen Holzes vom Stamm, vom Klumpen unter dem Hammer Splitter.
/// </summary>
public partial class ParticleRenderer
{
    private const int WoodChips = 14, SawDust = 7, PieceChips = 12;

    public void OnLogSplit(BlockPos pos, ushort worked, Vec3d viewer)
    {
        if ((pos.Center - viewer).Length > 40) return;
        _sim.SpawnLight = LightAt(pos.Offset(0, 1, 0));
        bool dust = _client.World.ShapeAt(pos) is { } shape && LaidLogs.IsSawn(shape, LaidLogs.AxisOf(worked)); // Sägen gibt bei jedem Brett nur ein wenig Mehl
        _sim.Burst(pos, ParticleSim.WoodColors(worked), dust ? SawDust : WoodChips, dusty: dust);
    }

    /// <summary>Der Hammer trifft ein Stück am Boden (<see cref="GroundWork.Spot"/>). Falsch, wenn dort nichts liegt: Dann war es der Fels selbst.</summary>
    public bool OnPieceStruck(Vec3d at)
    {
        var pos = at.ToBlockPos();
        if (!_client.Displays.TryGetValue(pos, out var lying)) return false;
        ushort struck = 0;
        double nearest = double.MaxValue;
        for (int i = 0; i < lying.Length && i < ContainerRules.GroundSlots; i++)
            if (!lying[i].IsEmpty && (GroundWork.Spot(pos, lying, i) - at).Length is var far && far < nearest) (struck, nearest) = (lying[i].Id, far);
        if (struck == 0) return false;
        var colors = ParticleSim.ItemColors(struck);
        _sim.SpawnLight = LightAt(pos);
        for (int i = 0; i < PieceChips && colors.Count > 0; i++)
        {
            var (z, x) = System.MathF.SinCos(i * System.MathF.Tau / PieceChips);
            _sim.Flake(at.X + x * 0.08, at.Y + 0.05, at.Z + z * 0.08, x, z, colors[i % colors.Count]);
        }
        return true;
    }
}
