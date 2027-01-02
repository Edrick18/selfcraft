using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Wasserkessel, Röstpfanne, Espressokocher und Kupferkessel richten sich nach dem Block darunter.</summary>
public static class PantryShapes
{
    /// <summary>Darunter ist eine Feuerstelle: Das Gerät hängt in einem Dreifuß, dessen Beine neben dem Feuer auf dem Boden stehen.</summary>
    public const int OverFire = 1;

    public static int Mask(Func<int, int, int, ushort> near) => near(0, -1, 0) is BlockIds.Campfire or BlockIds.CampfireLit or BlockIds.CampfireEmbers ? OverFire : 0;

    /// <summary>Kleine Flammen auf den Kohlen in der Wanne unter der Rösttrommel, mit dem Gestell gedreht.</summary>
    public static IReadOnlyList<FireSpot> DrumFire(ushort id)
    {
        FireSpot At(float x, float z, float width, float height)
        {
            (x, z) = Anvils.Turn(PantryIds.Facing(id), x, z);
            return new(FireLook.Flame, x, 2.4f, z, width, height, false);
        }
        return [At(5.2f, 8.4f, 2.4f, 3.2f), At(8, 7.4f, 2.8f, 3.6f), At(10.8f, 8.5f, 2.4f, 3)];
    }
}
