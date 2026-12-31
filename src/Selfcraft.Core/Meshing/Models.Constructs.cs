using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Konstruktionsblock: das Kabel in ihm und seine Form als Gegenstand. Der Rahmen selbst kommt aus dem Netz der gemeißelten Blöcke
/// (<see cref="Constructs.FrameShape"/>), damit er deren Kanten folgt.
/// </summary>
public static partial class Models
{
    private static readonly Dictionary<int, IReadOnlyList<ModelBox>> InWallCache = new();

    /// <summary>Zu welchen Seiten (Bits nach <see cref="PowerNet.Dirs"/>) ein Kabel im Rahmen verbunden ist, und wo davon außen ein Kabel ankommt.</summary>
    public static (int Links, int Outlets) InWallLinks(Func<int, int, int, ushort> at)
    {
        int links = 0, outlets = 0;
        for (int d = 0; d < 6; d++)
        {
            var (dx, dy, dz) = PowerNet.Dirs[d];
            ushort side = at(dx, dy, dz);
            if (!Electrics.Is(side) || !Electrics.HasSocket(side, PowerNet.Opposite(d))) continue;
            links |= 1 << d;
            if (Cables.Is(side)) outlets |= 1 << d;
        }
        return (links, outlets);
    }

    /// <summary>
    /// Das Kabel in der Mitte des Rahmens: vom Halter aus zu jeder verbundenen Seite, wo es genau auf den Nachbarn trifft. Im offenen
    /// Rahmen (<paramref name="open"/>) hält ein Querholz den Halter. <paramref name="outlets"/>: Seiten, an denen außen ein Kabel
    /// weitergeht; dort sitzt eine Tülle auf der Wand.
    /// </summary>
    public static IReadOnlyList<ModelBox> InWall(int kind, int links, int outlets, bool open, bool inside)
    {
        int key = kind | links << 2 | outlets << 8 | (open ? 1 << 14 : 0) | (inside ? 1 << 15 : 0);
        lock (Lock)
        {
            if (InWallCache.TryGetValue(key, out var cached)) return cached;
        }
        var built = Separate(InWallShape(kind, links, outlets, open, inside));
        lock (Lock) return InWallCache[key] = built;
    }

    private static List<ModelBox> InWallShape(int kind, int links, int outlets, bool open, bool inside)
    {
        var list = new List<ModelBox>();
        // Halter wie an der Wand: Keramik beim blanken Draht und beim umwickelten Kabel, eine Schelle beim Starkstrom. Knapp über dem Kabel,
        // damit es in einer Rille nicht darunter verschwindet
        float r = Strands[kind].Half, knob = r + (kind == 0 ? 1f : 0.55f);
        int holder = kind == 2 ? LineIron : kind == 3 ? Sl(Content.SteelTiles.SheathBand) : Electrics.TileCeramic;
        if (inside)
        {
            // Stücke bis zur Grenze zuerst; eine Achse mit beiden Seiten läuft durch, die übrigen beginnen am Halter
            for (int axis = 0; axis < 3; axis++)
            {
                bool hi = (links >> (2 * axis) & 1) != 0, lo = (links >> (2 * axis + 1) & 1) != 0;
                if (hi) Strand(list, new LineRun(axis, 8 + knob - 0.3f, 16, 8 + knob - 0.3f, 16, 8, 8, -1, true), kind);
                if (lo) Strand(list, new LineRun(axis, 0, 8 - knob + 0.3f, 0, 8 - knob + 0.3f, 8, 8, -1, true), kind);
            }
            list.Add(new ModelBox(8 - knob, 8 - knob, 8 - knob, 8 + knob, 8 + knob, 8 + knob, holder));
            if (open)
            {
                // Querholz auf der ersten freien Achse, am liebsten senkrecht
                int free = ((int[])[1, 0, 2]).FirstOrDefault(a => (links >> (2 * a) & 3) == 0, -1);
                if (free >= 0)
                {
                    int u = free == 0 ? 1 : 0, v = 3 - free - u;
                    const float w = 1.1f;
                    list.Add(LineBox(free, Constructs.Beam, 8 - knob, u, 8 - w, 8 + w, v, 8 - w, 8 + w, BlockRegistry.TilePlanks));
                    list.Add(LineBox(free, 8 + knob, 16 - Constructs.Beam, u, 8 - w, 8 + w, v, 8 - w, 8 + w, BlockRegistry.TilePlanks));
                }
            }
        }
        for (int d = 0; d < 6; d++)
            if ((outlets >> d & 1) != 0) list.Add(LineStud(d, r + 0.9f, -0.7f, 0, holder));
        return list;
    }

    internal static IReadOnlyList<ModelBox> ConstructIcon => ConstructFrame();

    /// <summary>Der offene Rahmen als Gegenstand und Symbol: zwölf Balken.</summary>
    private static List<ModelBox> ConstructFrame()
    {
        const float b = 2.5f, e = 16;
        int tile = BlockRegistry.TilePlanks;
        var list = new List<ModelBox>();
        foreach (float x in (float[])[0, e - b])
        foreach (float z in (float[])[0, e - b])
            list.Add(new ModelBox(x, 0, z, x + b, e, z + b, tile));
        foreach (float y in (float[])[0, e - b])
        foreach (float s in (float[])[0, e - b])
        {
            list.Add(new ModelBox(b, y, s, e - b, y + b, s + b, tile));
            list.Add(new ModelBox(s, y, b, s + b, y + b, e - b, tile));
        }
        return list;
    }
}
