using Selfcraft.Core.Content;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Spinnennetz (Vintage Story „spiderweb“): kein Widerstand für den Körper, aber wer darin steckt, kommt nur noch mit einem Viertel Tempo voran.</summary>
public static class Cobwebs
{
    /// <summary>Vintage Story: walkspeedmultiplier 0,25.</summary>
    public const double Slow = 0.25;

    /// <summary>Stecken Füße oder Kopf eines Wesens an dieser Stelle in einem Netz?</summary>
    public static bool Caught(IBlockAccess world, Vec3d feet)
    {
        int x = (int)System.Math.Floor(feet.X), z = (int)System.Math.Floor(feet.Z);
        return world.GetBlock(x, (int)System.Math.Floor(feet.Y + 0.01), z) == JoineryIds.Cobweb
            || world.GetBlock(x, (int)System.Math.Floor(feet.Y + 1.2), z) == JoineryIds.Cobweb;
    }
}
