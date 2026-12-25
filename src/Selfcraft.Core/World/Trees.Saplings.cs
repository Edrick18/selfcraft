using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Was ein gepflanzter Baum mit einer Stelle machen darf.</summary>
public enum TreeRoom : byte
{
    /// <summary>Hier steht etwas (Bau, Wasser, fremdes Holz) oder die Welt ist zu Ende.</summary>
    None,

    /// <summary>Laub eines Nachbarn: Der Stamm schiebt sich hindurch, Äste und Laub nicht.</summary>
    Trunk,

    /// <summary>Luft oder etwas, das man beim Bauen ersetzt (hohes Gras, Blumen, Schnee).</summary>
    Any,
}

/// <summary>
/// Der Platz um einen gepflanzten Baum, alles relativ zum untersten Stammblock: wie hoch der Boden liegt (wie in <see cref="Trees.Shape(TreePlan,
/// Func{int, int, int, double}, Func{int, int, int}?)"/>), was wo frei ist, und in welchen Säulen eine Wurzel liegen darf.
/// </summary>
public sealed record TreeSite(Func<int, int, int> Ground, Func<int, int, int, TreeRoom> Room, Func<int, int, bool> Rootable);

/// <summary>Aus dem Setzling wird ein Baum seiner Art wie im Wald, nur dass er sich nach dem richtet, was der Spieler daneben gebaut hat.</summary>
public static partial class Trees
{
    /// <summary>Wuchs eines gepflanzten Baums: vom jungen bis zum gewöhnlichen, nie ein Riese und nie auf 2 × 2 Säulen (vorläufig).</summary>
    public const double PlantedMin = 0.2, PlantedMax = 0.55;

    /// <summary>
    /// So viele Bäume probiert ein Setzling durch, jeden kleiner als den davor, die zweite Hälfte so klein wie möglich (vorläufig). Der letzte hat
    /// die gerade mittlere Form mit dem kürzesten Stamm: Er passt überall, wo früher die kleine Kugeleiche Platz hatte.
    /// </summary>
    private const int PlantedTries = 12, PlantedTrunk = 4;

    /// <summary>Ist von einem Baum mindestens so viel da, stören ihn Mauer und Dach nicht; sonst wächst lieber ein kleinerer (vorläufig).</summary>
    private const double PlantedWhole = 0.85;

    /// <summary>
    /// Der Baum der Art <paramref name="kind"/>, der aus einem Setzling an dieser Stelle wächst, erst das Holz, dann das Laub. Sein Stamm braucht freie
    /// Bahn, Äste und Laub nehmen nur Luft und Gras ein, Wurzeln liegen nur auf gewachsenem Boden. Null, wenn kein Baum Platz hat oder ringsum etwas nicht geladen ist.
    /// <paramref name="taken"/> hält weitere Stellen frei (Spieler).
    /// </summary>
    public static List<(BlockPos Pos, ushort Id)>? Planted(IBlockAccess world, BlockPos foot, ulong dice, Func<BlockPos, bool>? taken = null, TreeKind kind = TreeKind.Oak)
    {
        bool Firm(int x, int y, int z)
        {
            ushort id = world.GetBlock(foot.X + x, foot.Y + y, foot.Z + z);
            return BlockRegistry.IsSolid(id) && !IsLog(id) && !IsLeaves(id);
        }
        int Ground(int x, int z)
        {
            int y = 0;
            while (Firm(x, y, z)) y++;
            while (y >= -MaxBelow && !Firm(x, y - 1, z)) y--;
            return y >= -MaxBelow ? y : NoGround;
        }
        TreeRoom Room(int x, int y, int z)
        {
            var p = foot.Offset(x, y, z);
            if (!WorldConstants.IsInsideHeight(p.Y) || taken?.Invoke(p) == true) return TreeRoom.None;
            ushort id = world.GetBlock(p.X, p.Y, p.Z);
            if (IsLeaves(id)) return TreeRoom.Trunk;
            return p == foot || BlockRegistry.IsFreeOnLand(id) ? TreeRoom.Any : TreeRoom.None;
        }
        var site = new TreeSite(Ground, Room, (x, z) => Ground(x, z) is var g and not NoGround && Soil.CanTill(world.GetBlock(foot.X + x, foot.Y + g - 1, foot.Z + z)));
        var open = site with { Room = (_, _, _) => TreeRoom.Any, Rootable = (_, _) => true };

        double size = PlantedMin + (PlantedMax - PlantedMin) * Hashing.Unit((long)dice, 0, 0, 0), best = 0;
        List<(int Dx, int Dy, int Dz, ushort Id)>? tree = null;
        for (int i = 0; i < PlantedTries && best < PlantedWhole; i++)
        {
            var plan = new TreePlan(kind, size * System.Math.Max(0, 1 - 2.0 * i / PlantedTries), Hashing.Hash((long)dice, 1, i, 0));
            for (int k = 1; k < PlantedTries && TrunkWidth(plan) > 1; k++) plan = plan with { Dice = Hashing.Hash((long)dice, 1, i, k) }; // Mammutbaum und Kapok werden früh dick
            var traits = i < PlantedTries - 1 ? new Traits(plan) : new Traits(plan.Kind, PlantedTrunk, plan.Dice);
            if (traits.Width > 1) continue;
            if (!Surrounded(world, foot, traits.Trunk + MaxAboveTop)) return null;
            double Coin(int x, int y, int z) => Hashing.Unit((long)plan.Dice, x, y, z);
            var grown = TreeBuilder.Build(plan.Kind, traits, Coin, site.Ground, site);
            if (grown.Count == 0) continue;
            double whole = (double)grown.Count / TreeBuilder.Build(plan.Kind, traits, Coin, open.Ground, open).Count;
            if (whole > best) (tree, best) = (grown, whole);
        }
        return tree?.OrderBy(b => IsLog(b.Id) ? 0 : 1).Select(b => (foot.Offset(b.Dx, b.Dy, b.Dz), b.Id)).ToList();
    }

    /// <summary>Ist alles geladen, wohin ein Baum dieser Höhe reicht oder schaut?</summary>
    private static bool Surrounded(IBlockAccess world, BlockPos foot, int height)
    {
        const int r = MaxReach + 1, s = WorldConstants.ChunkSize;
        ChunkPos a = foot.Offset(-r, -System.Math.Min(foot.Y, MaxBelow + 1), -r).Chunk;
        ChunkPos b = new BlockPos(foot.X + r, System.Math.Min(foot.Y + height, WorldConstants.WorldHeight - 1), foot.Z + r).Chunk;
        for (int x = a.X; x <= b.X; x++)
        for (int y = a.Y; y <= b.Y; y++)
        for (int z = a.Z; z <= b.Z; z++)
            if (!world.IsLoaded(x * s, y * s, z * s)) return false;
        return true;
    }
}
