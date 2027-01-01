using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Animals;

/// <summary>
/// Wegsuche für Hund, Katze und Maus: Sie finden um Ecken, durch offene Türen, Treppen hinauf und die Katze auch auf Möbel. Gesucht wird über die Zellen, in denen der
/// Körper wirklich Platz hat; nach <see cref="Most"/> Zellen ist Schluss, dann geht es so nah wie möglich heran.
/// </summary>
public static class PetPath
{
    public const int Most = 420;

    /// <summary>Höhe, auf der der Körper in dieser Zelle steht, oder null: kein Platz oder kein Boden.</summary>
    public static double? Stand(IBlockAccess world, EntityBody body, int x, int y, int z)
    {
        if (!world.IsLoaded(x, y, z)) return null;
        var at = new Vec3d(x + 0.5, y, z + 0.5);
        if (!body.Collides(world, at))
            return BlockRegistry.IsLiquid(world.GetBlock(x, y, z)) ? y : body.Collides(world, at with { Y = y - 0.02 }) ? y : null;
        // ein niedriges Ding darin: eine Stufe, ein Bett, ein Körbchen
        for (int k = 1; k < 16; k++)
            if (!body.Collides(world, at with { Y = y + k / 16.0 })) return y + k / 16.0;
        return null;
    }

    /// <summary>
    /// Um so viel liegt die sichtbare Oberseite eines Möbels in der Mitte unter der ganzen Blockhöhe, auf der das Tier steht (der Deckel der Truhe
    /// endet tiefer). Die Anzeige setzt ein ruhendes Tier um so viel herunter, damit es nicht schwebt.
    /// </summary>
    public static double Sink(ushort id)
    {
        if (!BlockRegistry.Exists(id) || BlockRegistry.Get(id).Render != RenderKind.Model || Meshing.Models.Block(id) is not { } parts) return 0;
        float top = 0;
        foreach (var b in parts)
            if (b is { RotX: 0, RotY: 0, RotZ: 0, Cross: false, X0: <= 6, X1: >= 10, Z0: <= 6, Z1: >= 10 }) top = System.Math.Max(top, b.Y1);
        return top is > 10 and < 16 ? 1 - top / 16 : 0;
    }

    /// <summary>
    /// Der Weg von <paramref name="from"/> nach <paramref name="to"/>. <paramref name="leap"/>: so viele Blöcke springt es hinauf. <paramref name="shuns"/>: Zellen, die
    /// es meidet (Feuer). <paramref name="Reached"/>: Endet der Weg höchstens <paramref name="near"/> Blöcke vor dem Ziel?
    /// </summary>
    public static (Queue<Vec3d> Way, bool Reached) Find(IBlockAccess world, EntityBody body, Vec3d from, Vec3d to, double leap, double near = 1.2, Func<BlockPos, bool>? shuns = null)
    {
        var open = new PriorityQueue<BlockPos, double>();
        var came = new Dictionary<BlockPos, (BlockPos Before, double Cost, double Height)>();
        var start = (from + new Vec3d(0, 0.05, 0)).ToBlockPos();
        came[start] = (start, 0, from.Y);
        open.Enqueue(start, 0);
        var best = start;
        double nearest = Far(start, from.Y);
        var done = new HashSet<BlockPos>();
        while (open.TryDequeue(out var at, out _) && done.Count < Most)
        {
            if (!done.Add(at)) continue;
            var (_, cost, height) = came[at];
            double far = Far(at, height);
            if (far < nearest) (nearest, best) = (far, at);
            if (far <= System.Math.Min(near, 0.8)) break;
            for (int d = 0; d < 8; d++)
            {
                var (dx, dz) = Steps[d];
                bool slant = d >= 4;
                if (slant && (Stand(world, body, at.X + dx, at.Y, at.Z) is not { } a || Stand(world, body, at.X, at.Y, at.Z + dz) is not { } b || a != height || b != height)) continue;
                for (int up = (int)System.Math.Ceiling(leap); up >= -3; up--)
                {
                    if (slant && up != 0) continue;
                    var next = new BlockPos(at.X + dx, at.Y + up, at.Z + dz);
                    if (next.Y < 1 || done.Contains(next) || Stand(world, body, next.X, next.Y, next.Z) is not { } stands) continue;
                    double rise = stands - height;
                    if (rise > leap + 0.01 || rise > 0.3 && body.Collides(world, new Vec3d(at.X + 0.5, stands + 0.05, at.Z + 0.5))) continue; // kein Platz zum Springen
                    if (rise < -0.5 && body.Collides(world, new Vec3d(next.X + 0.5, height + 0.05, next.Z + 0.5))) continue;
                    if (shuns?.Invoke(next) == true) continue;
                    double way = cost + (slant ? 1.414 : 1) + (rise > 0.6 ? 0.8 * rise : rise < -0.6 ? -0.4 * rise : 0) + (BlockRegistry.IsLiquid(world.GetBlock(next.X, next.Y, next.Z)) ? 3 : 0);
                    if (came.TryGetValue(next, out var known) && known.Cost <= way) continue;
                    came[next] = (at, way, stands);
                    open.Enqueue(next, way + Far(next, stands));
                }
            }
        }
        var back = new Stack<Vec3d>();
        for (var at = best; at != start; at = came[at].Before) back.Push(new Vec3d(at.X + 0.5, came[at].Height, at.Z + 0.5));
        return (new Queue<Vec3d>(back), nearest <= near);

        double Far(BlockPos p, double height)
        {
            double dx = p.X + 0.5 - to.X, dy = (height - to.Y) * 1.5, dz = p.Z + 0.5 - to.Z;
            return System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    private static readonly (int X, int Z)[] Steps = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];
}
