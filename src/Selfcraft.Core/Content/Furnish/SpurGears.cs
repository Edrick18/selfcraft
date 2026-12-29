using Selfcraft.Core.Content;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Stirnrad (Vorbild Vintage Story): sitzt am Ende einer Welle und greift in jedes Stirnrad daneben, dessen Welle parallel dazu läuft. So reicht
/// es die Kraft an eine parallele Welle weiter, gleich schnell und andersherum gedreht.
/// </summary>
public static partial class PowerNet
{
    public static bool IsSpur(ushort id) => id is >= FurnishIds.SpurGear and < FurnishIds.SpurGear + 6;

    /// <summary>In welcher Richtung die Welle des Stirnrads sitzt.</summary>
    public static int SpurDir(ushort id) => id - FurnishIds.SpurGear;

    public static ushort Spur(int dir) => (ushort)(FurnishIds.SpurGear + dir);

    /// <summary>
    /// Greifen die beiden Stirnräder nebeneinander ineinander (<paramref name="dir"/> vom ersten zum zweiten)? Sie müssen in einer Ebene stehen; an welcher
    /// Seite ihre Welle sitzt, ist gleich.
    /// </summary>
    public static bool Meshes(ushort from, int dir, ushort to) =>
        IsSpur(from) && IsSpur(to) && AxisOf(SpurDir(from)) == AxisOf(SpurDir(to)) && AxisOf(dir) != AxisOf(SpurDir(from));

    /// <summary>Sind die Nachbarn verbunden: über eine Welle (<see cref="Links"/>) oder Zahn in Zahn (<see cref="Meshes"/>)?</summary>
    public static bool Joined(ushort from, int dir, ushort to) => Links(from, dir, to) || Meshes(from, dir, to);

    /// <summary>
    /// Ausrichtung beim Setzen: an die angeklickte Welle, sonst an eine Welle daneben (am liebsten so, dass es in ein Stirnrad greift), sonst wie das
    /// Stirnrad daneben, sonst in Blickrichtung. <paramref name="clicked"/>: Richtung zum angeklickten Block, −1 ohne.
    /// </summary>
    public static ushort SpurFor(IBlockAccess w, BlockPos pos, int clicked, int look)
    {
        bool Shaft(int d) => HasPort(Neighbor(w, pos, d), Opposite(d));
        bool Beside(int dir)
        {
            for (int d = 0; d < 6; d++)
                if (Meshes(Spur(dir), d, Neighbor(w, pos, d))) return true;
            return false;
        }
        if (clicked >= 0 && Shaft(clicked)) return Spur(clicked);
        for (int d = 0; d < 6; d++)
            if (Shaft(d) && Beside(d)) return Spur(d);
        for (int d = 0; d < 6; d++)
            if (Shaft(d)) return Spur(d);
        if (Beside(look)) return Spur(look);
        for (int d = 0; d < 6; d++)
            if (Beside(d)) return Spur(d);
        return Spur(look);
    }

    /// <summary>Ein Stirnrad ohne Welle und ohne Nachbarrad dreht sich zu der Welle, die jetzt neben ihm endet; sonst null.</summary>
    private static ushort? ResnapSpur(IBlockAccess w, BlockPos pos, ushort id)
    {
        if (LinkedPorts(w, pos, id) > 0) return null;
        ushort best = SpurFor(w, pos, -1, SpurDir(id));
        return best != id && LinkedPorts(w, pos, best) > 0 ? best : null;
    }

    /// <summary>
    /// Um wie viel (Bogenmaß) das Rad gegen seine Nachbarn verdreht gezeichnet wird: Jedes zweite Feld steht einen halben Zahn weiter, so greifen
    /// die Zähne in die Lücken.
    /// </summary>
    public static float SpurPhase(BlockPos pos) => ((pos.X + pos.Y + pos.Z) & 1) == 0 ? 0 : System.MathF.PI / SpurTeeth;

    public const int SpurTeeth = 16;
}
