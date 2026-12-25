using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Auskunft für die Erzsuche (<see cref="OreTraces"/>): was im Boden steckt, ohne die Welt dort zu laden.</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Erzfelder, deren Rand höchstens <paramref name="range"/> Blöcke von (x, z) entfernt ist.</summary>
    public IEnumerable<OreField> FieldsNear(int x, int z, int range)
    {
        for (int i = 0; i < FieldPlans.Length; i++)
            if (Uses(FieldPlans[i].Kind)) foreach (var f in FieldsIn(i, x, z, x, z, range + FieldRadius + BodyReach))
            {
                double dx = x - f.X, dz = z - f.Z, far = range + f.Radius;
                if (dx * dx + dz * dz <= far * far) yield return f;
            }
    }
}
