using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>
/// Wo die Kamera im Fotomodus stehen darf. Sie bleibt in der Nähe der eigenen Augen und geht durch nichts Festes. Sind andere in der Welt, muss sie von den Augen aus
/// zudem frei zu sehen sein und bleibt näher: So zeigt sie nichts, was man nicht auch mit ein paar Schritten sähe, und späht nicht um Ecken in fremde Häuser.
/// </summary>
public static class PhotoCamera
{
    /// <summary>So weit weg von den Augen (Blöcke), allein in der Welt und mit anderen.</summary>
    public const double FarAlone = 32, FarTogether = 12;

    /// <summary>So viel Platz braucht die Linse ringsum.</summary>
    public const double Room = 0.2;

    private const double Stride = 0.1; // in so kleinen Schritten, dass keine dünne Wand übersprungen wird

    public static double Reach(bool alone) => alone ? FarAlone : FarTogether;

    /// <summary>Darf die Kamera dort stehen?</summary>
    public static bool Fits(IBlockAccess world, Vec3d eye, Vec3d at, bool alone)
    {
        var way = at - eye;
        double far = way.Length;
        if (far > Reach(alone)) return false;
        if (far < 0.01) return true; // in den Augen steht man immer
        if (!Free(world, at)) return false;
        return alone || VoxelRaycast.Cast(world, eye, way, far, BlockRegistry.IsSolid) is null;
    }

    private static bool Free(IBlockAccess world, Vec3d at)
    {
        var low = new Vec3d(at.X - Room, at.Y - Room, at.Z - Room).ToBlockPos();
        var high = new Vec3d(at.X + Room, at.Y + Room, at.Z + Room).ToBlockPos();
        for (int y = low.Y; y <= high.Y; y++)
        for (int z = low.Z; z <= high.Z; z++)
        for (int x = low.X; x <= high.X; x++)
            if (BlockRegistry.IsSolid(world.GetBlock(x, y, z))) return false;
        return true;
    }

    /// <summary>Die Kamera um <paramref name="by"/> weiter. An Wänden und an der Grenze gleitet sie entlang, statt hängen zu bleiben.</summary>
    public static Vec3d Move(IBlockAccess world, Vec3d eye, Vec3d from, Vec3d by, bool alone)
    {
        int strides = (int)System.Math.Ceiling(by.Length / Stride);
        var at = from;
        for (int i = 0; i < strides; i++)
        {
            var step = by * (1.0 / strides);
            if (Fits(world, eye, at + step, alone)) { at += step; continue; }
            bool slid = false;
            foreach (var part in (ReadOnlySpan<Vec3d>)[new(step.X, 0, 0), new(0, step.Y, 0), new(0, 0, step.Z)])
                if (part.Length > 1e-9 && Fits(world, eye, at + part, alone)) (at, slid) = (at + part, true);
            if (!slid) break;
        }
        return at;
    }

    /// <summary>
    /// Wo sie jetzt noch stehen darf: Der Spieler treibt im Boot weiter, jemand baut eine Wand davor, ein Zweiter betritt die Welt. Passt der Platz nicht mehr, rückt
    /// sie von den Augen aus so weit in seine Richtung, wie es geht.
    /// </summary>
    public static Vec3d Hold(IBlockAccess world, Vec3d eye, Vec3d wish, bool alone) => Fits(world, eye, wish, alone) ? wish : Move(world, eye, eye, wish - eye, alone);

    /// <summary>Wohin gescrollt oder geschoben: Blickwinkel in Grad, von Fernglas bis Weitwinkel.</summary>
    public const float NarrowFov = 15, WideFov = 110;

    // ---------------- Farbstimmungen ----------------

    /// <param name="Color">Sättigung (1: wie im Spiel).</param>
    /// <param name="Contrast">Kontrast (1: wie im Spiel).</param>
    /// <param name="Warmth">−1 kühl bis 1 warm.</param>
    public sealed record Mood(string Name, float Color = 1, float Contrast = 1, float Warmth = 0, float Sepia = 0);

    public static readonly Mood[] Moods =
    [
        new("wie im Spiel"), new("warm", 1.05f, 1, 0.6f), new("kühl", 0.95f, 1, -0.6f), new("kräftig", 1.35f, 1.12f), new("blass", 0.6f, 0.92f),
        new("alt", 0.25f, 1, 0, 0.8f), new("schwarz-weiß", 0, 1.1f),
    ];
}
