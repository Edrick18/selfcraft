using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.World;

/// <summary>
/// Geschnitzte Stämme: Mit dem Messer schneidet man in einen geschälten Stamm eines von zehn Mustern (Vintage Story: carvedlog, dort nur aus Akazie). Je Holz, Muster und
/// Achse ein Block; die Seite ist die des geschälten Stamms, das Muster liegt als Kachel darüber (<see cref="Cover"/>).
/// </summary>
public static class CarvedLogs
{
    public const ushort First = 48000;

    /// <summary>Die Muster. Nur anhängen; mehr als <see cref="Room"/> je Holz gibt es nicht.</summary>
    public static readonly (string Key, string Name)[] Names =
    [
        ("waves", "Wellen"), ("diamonds", "Rauten"), ("vine", "Ranke"), ("scales", "Fischschuppen"), ("braid", "Flechtband"), ("spiral", "Windung"), ("face", "Gesicht"), ("runes", "Kerbschrift"),
        ("foot", "Säulenfuß"), ("head", "Säulenkopf"),
    ];

    public const int Patterns = 10, Room = 16, Axes = 3;

    public const ushort End = First + LaidLogs.WoodCount * Room * Axes;

    public static ushort Id(int wood, int pattern, int axis = 0) => (ushort)(First + (wood * Room + pattern) * Axes + axis);

    public static bool Is(ushort id) => id is >= First and < End && PatternOf(id) < Patterns;

    public static int WoodOf(ushort id) => (id - First) / (Room * Axes);
    public static int PatternOf(ushort id) => (id - First) / Axes % Room;
    public static int AxisOf(ushort id) => (id - First) % Axes;

    /// <summary>Als Gegenstand steht er aufrecht.</summary>
    public static ushort ItemOf(ushort id) => (ushort)(id - AxisOf(id));

    /// <summary>Der geschälte Stamm (Gegenstand), aus dem er geschnitzt ist.</summary>
    public static ushort LogOf(ushort id) => LaidLogs.PeeledItems[WoodOf(id)];

    /// <summary>Lässt sich hier schnitzen: ein ganzer geschälter Stamm oder schon ein geschnitzter?</summary>
    public static bool CanCarve(ushort block) => Is(block) || LaidLogs.IsPeeled(block) && !LaidLogs.IsWorked(block);

    /// <summary>Was aus dem Stamm hier mit diesem Muster wird.</summary>
    public static ushort Carved(ushort block, int pattern)
    {
        int wood = Is(block) ? WoodOf(block) : System.Array.IndexOf(LaidLogs.PeeledItems, LaidLogs.ItemOf(block));
        return Id(wood, pattern, Is(block) ? AxisOf(block) : LaidLogs.AxisOf(block));
    }

    public static IEnumerable<ushort> Items => from w in Enumerable.Range(0, LaidLogs.WoodCount) from p in Enumerable.Range(0, Patterns) select Id(w, p);

    /// <param name="all">Die Blöcke davor: Kacheln, Härte und Name kommen vom geschälten Stamm.</param>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        var list = new List<BlockDef>(all);
        for (int wood = 0; wood < LaidLogs.WoodCount; wood++)
        {
            var log = all[LaidLogs.PeeledItems[wood]];
            string plain = log.Name["Geschälter ".Length..], key = log.Key;
            for (int pattern = 0; pattern < Patterns; pattern++)
            for (int axis = 0; axis < Axes; axis++)
            {
                ushort id = Id(wood, pattern, axis);
                while (list.Count < id) list.Add(gap);
                list.Add(log with
                {
                    Id = id, Key = $"carved_{Names[pattern].Key}_{key}" + (axis == 0 ? "" : axis == LaidLogs.AlongX ? "_x" : "_z"),
                    Name = $"Geschnitzter {plain}: {Names[pattern].Name}", Drop = Id(wood, pattern),
                });
            }
        }
        return [.. list];
    }

    /// <summary>Kachel und Vierteldrehung der Fläche f des Zeichners: Jahresringe an den Enden, sonst längs des Stamms.</summary>
    public static (int Tile, int Turn) Face(BlockDef def, int f)
    {
        int axis = AxisOf(def.Id);
        if (axis == LaidLogs.Upright) return (f < 2 ? def.TileTop : def.TileSide, 0);
        bool x = axis == LaidLogs.AlongX;
        return f >= 2 && f < 4 == x ? (def.TileTop, 0) : (def.TileSide, f >= 2 || x ? 1 : 0);
    }

    /// <summary>Kachel des Musters auf dieser Fläche, 0 an den Enden.</summary>
    public static int Cover(ushort id, int f)
    {
        int axis = AxisOf(id);
        bool end = axis == LaidLogs.Upright ? f < 2 : axis == LaidLogs.AlongX ? f is 2 or 3 : f is 4 or 5;
        return end ? 0 : PatternTile(PatternOf(id));
    }

    public static int PatternTile(int pattern) => BlockRegistry.TileOverlay0 + Overlays.CarvingTiles + pattern;
}
