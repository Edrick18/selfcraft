using System;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Fische (<see cref="FishRig"/>) unter den Dingen, die der Server meldet.</summary>
public partial class EntityRenderer
{
    /// <summary>Ein springender Fisch durchbricht hier die Wasserfläche, mit dieser Wucht (0 bis 1).</summary>
    public event Action<Vec3d, float>? FishSplashed;

    /// <summary>Die Größe steht im Feld für die Anzahl, in Hundertsteln.</summary>
    private static Visual FishVisual(ClientEntity e)
    {
        var rig = new FishRig((FishKind)Math.Min(e.ItemId, Fishes.All.Length - 1), Math.Clamp(e.Count, 20, 300) / 100f);
        return new Visual(rig.Node, false) { Fish = rig };
    }

    private void SwimFish(int id, Visual v, ClientEntity e, Vec3d before, double delta, float distance)
    {
        double dt = Math.Max(delta, 1e-4), dx = v.Current.X - before.X, dz = v.Current.Z - before.Z;
        double turn = Math.IEEERemainder(e.Yaw - v.Yaw, Math.Tau) * 12; // um so viel hinkt das Bild der Drehung nach (_Process)
        double? depth = Waters.SurfaceAt(_client.World, v.Current.X, v.Current.Y, v.Current.Z, 0, 0) is { } top ? Math.Max(0.02, top - v.Current.Y) : null;
        float splash = v.Fish!.Animate(Math.Sqrt(dx * dx + dz * dz) / dt, (v.Current.Y - before.Y) / dt, turn, depth, delta, _time, id, distance);
        if (splash > 0) FishSplashed?.Invoke(v.Current with { Y = v.Current.Y + depth ?? 0 }, splash);
    }

    /// <summary>
    /// Im freien Wasser ändert sich das Licht nur mit der Tiefe: Ein Fisch lässt es erst neu suchen, wenn er zwei Blöcke höher oder tiefer oder vier
    /// weiter ist. Es sind viele, und jede Suche kostet.
    /// </summary>
    private static bool LitAlike(BlockPos at, BlockPos lit, bool known) =>
        known && Math.Abs(at.Y - lit.Y) < 2 && Math.Abs(at.X - lit.X) < 4 && Math.Abs(at.Z - lit.Z) < 4;

    /// <summary>Für den Probelauf: Springt dieser Fisch gerade?</summary>
    public bool IsJumping(int id) => _visuals.TryGetValue(id, out var v) && v.Fish is { Jumping: true };
}
