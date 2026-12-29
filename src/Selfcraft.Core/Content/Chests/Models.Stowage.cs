using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Paket Chests (11): große Truhe (zwei Blöcke, ein langer Kasten), Kiste (Bretterkiste mit Eckpfosten, offen oder zu, vorn das Schild)
/// und Formenständer (an der Wand, die Formen stehen aufrecht nebeneinander). Alles für Richtung Norden gebaut (vorn +Z) und gedreht.
/// </summary>
public static partial class Models
{
    /// <summary>Körper eines Blocks von hier, oder null.</summary>
    internal static IReadOnlyList<ModelBox>? StowageBlock(ushort id)
    {
        if (!Stowage.Is(id)) return null;
        var shape = Stowage.IsLargeChest(id) ? LargeChestHalf(Stowage.IsRight(id)) : Stowage.IsCrate(id) ? CrateShape(Stowage.IsCrateOpen(id)) : RackShape();
        return TurnBoxes(Stowage.Facing(id), shape);
    }

    // ---------------- Große Truhe ----------------

    /// <summary>Die ganze Truhe, x von 0 bis 32: wie die Truhe, nur länger, mit drei Bändern und dem Schloss in der Mitte.</summary>
    private static List<ModelBox> LargeChestShape()
    {
        int side = BlockRegistry.TileChestSide, lid = BlockRegistry.TileChestTop, iron = BlockRegistry.TileStoreIron, brass = BlockRegistry.TileBrass;
        var l = new List<ModelBox>
        {
            new(1.4f, 0.6f, 2.4f, 30.6f, 9, 13.6f, side, TopTile: BlockRegistry.TilePlanks),
            new(1, 0, 2, 2.4f, 9.2f, 3.4f, iron), new(29.6f, 0, 2, 31, 9.2f, 3.4f, iron),
            new(1, 0, 12.6f, 2.4f, 9.2f, 14, iron), new(29.6f, 0, 12.6f, 31, 9.2f, 14, iron),
            new(1.1f, 0.2f, 2.1f, 30.9f, 1.3f, 13.9f, iron),
            new(1, 8.8f, 2, 31, 10, 14, iron),
            new(1.3f, 10, 2.3f, 30.7f, 11.6f, 13.7f, side, TopTile: lid),
            new(1.3f, 11.6f, 3.2f, 30.7f, 12.8f, 12.8f, side, TopTile: lid),
            new(1.3f, 12.8f, 4.8f, 30.7f, 13.7f, 11.2f, side, TopTile: lid),
        };
        foreach (float x in (float[])[5, 15.4f, 25.8f])
        {
            l.Add(new(x, 1.3f, 2.1f, x + 1.2f, 8.8f, 13.9f, iron));
            l.Add(new(x, 10, 2, x + 1.2f, 11.9f, 14, iron));
            l.Add(new(x, 11.9f, 2.9f, x + 1.2f, 13.1f, 13.1f, iron));
            l.Add(new(x, 13.1f, 4.5f, x + 1.2f, 14, 11.5f, iron));
            l.Add(new(x - 0.4f, 8.6f, 1.2f, x + 1.6f, 10.6f, 2.4f, iron));
        }
        l.Add(new(14.3f, 5.8f, 13.5f, 17.7f, 9.4f, 14.4f, brass));
        l.Add(new(15.3f, 8.2f, 14, 16.7f, 11.2f, 14.8f, iron));
        l.Add(new(15.6f, 6.4f, 14.2f, 16.4f, 7.6f, 14.7f, iron));
        foreach (float x in (float[])[0.9f, 30])
        {
            l.Add(new(x, 5.2f, 5.2f, x + 1.1f, 7.2f, 6.2f, iron));
            l.Add(new(x, 5.2f, 9.8f, x + 1.1f, 7.2f, 10.8f, iron));
        }
        l.Add(new(0.3f, 5.6f, 5.6f, 1.2f, 6.6f, 10.4f, iron));
        l.Add(new(30.8f, 5.6f, 5.6f, 31.7f, 6.6f, 10.4f, iron));
        return l;
    }

    private static List<ModelBox> LargeChestHalf(bool right)
    {
        float from = right ? 16 : 0, to = from + 16;
        return [.. LargeChestShape().Where(b => b.X1 > from && b.X0 < to)
            .Select(b => b with { X0 = System.Math.Max(b.X0, from) - from, X1 = System.Math.Min(b.X1, to) - from })];
    }

    /// <summary>Die ganze Truhe als Gegenstand: auf die Hälfte verkleinert, damit sie in ein Fach passt.</summary>
    internal static IReadOnlyList<ModelBox> LargeChestItem => field ??= MakeLargeChestItem();

    private static List<ModelBox> MakeLargeChestItem()
    {
        var list = new List<ModelBox>();
        Place(list, LargeChestShape(), 0, 4.5f, 4, 0.5f);
        return list;
    }

    // ---------------- Kiste ----------------

    private static int CrateTile(int k) => ContentPacks.Of(ContentId.Chests).FirstTile + k;

    /// <summary>Bretterkiste: Boden, vier Wände, Eckpfosten und Leisten; zu trägt sie den Deckel.</summary>
    private static List<ModelBox> CrateShape(bool open)
    {
        int side = CrateTile(ChestsPack.TileCrateSide), board = CrateTile(ChestsPack.TileCrateLid), inside = CrateTile(ChestsPack.TileCrateInside);
        var l = new List<ModelBox>
        {
            new(0.6f, 0, 0.6f, 15.4f, 1.5f, 15.4f, board, TopTile: inside),
            new(0.6f, 1.5f, 13.8f, 15.4f, 14.4f, 15.4f, side), new(0.6f, 1.5f, 0.6f, 15.4f, 14.4f, 2.2f, side),
            new(0.6f, 1.5f, 2.2f, 2.2f, 14.4f, 13.8f, side), new(13.8f, 1.5f, 2.2f, 15.4f, 14.4f, 13.8f, side),
        };
        foreach (float x in (float[])[0, 13.8f])
        foreach (float z in (float[])[0, 13.8f])
            l.Add(new(x, 0, z, x + 2.2f, 16, z + 2.2f, board));
        foreach (float y in (float[])[0.4f, 12.6f]) // Leisten ringsum, unten und oben
        {
            l.Add(new(2.2f, y, 15, 13.8f, y + 2, 16, board));
            l.Add(new(2.2f, y, 0, 13.8f, y + 2, 1, board));
            l.Add(new(0, y, 2.2f, 1, y + 2, 13.8f, board));
            l.Add(new(15, y, 2.2f, 16, y + 2, 13.8f, board));
        }
        if (!open)
        {
            l.Add(new(1, 14.4f, 1, 15, 15.6f, 15, board));
            foreach (float z in (float[])[4, 10.5f]) l.Add(new(2, 15.6f, z, 14, 16, z + 1.5f, side)); // Querleisten auf dem Deckel
        }
        return l;
    }

    // ---------------- Formenständer ----------------

    private static List<ModelBox> RackShape()
    {
        int board = BlockRegistry.TilePlanks, dark = CrateTile(ChestsPack.TileCrateLid);
        var l = new List<ModelBox>
        {
            new(0, 2.5f, 0, 16, 4, 1.2f, board), new(0, 9, 0, 16, 10.5f, 1.2f, board), // zwei Leisten an der Wand
            new(1, 1, 2, 15, 2, 3.2f, board), new(1, 1, 7.6f, 15, 2, 8.8f, board),     // darauf stehen die Formen
        };
        foreach (float x in (float[])[0, 15])
        {
            l.Add(new(x, 0, 0, x + 1, 4, 9, dark));
            l.Add(new(x, 4, 0, x + 1, 12, 3, dark));
        }
        for (int i = 1; i < Stowage.RackSlots; i++)
        {
            float x = 1 + 2.8f * i;
            l.Add(new(x - 0.25f, 2, 7.9f, x + 0.25f, 4.5f, 8.5f, dark));
        }
        return l;
    }

    // ---------------- Was darin ist ----------------

    private static void StowageShown(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        var shown = new List<ModelBox>();
        if (Stowage.IsRack(block))
        {
            for (int i = 0; i < items.Count && i < Stowage.RackSlots; i++)
                if (!items[i].IsEmpty) Upright(shown, items[i].Id, 1 + 2.8f * (i + 0.5f));
        }
        else if (Stowage.IsCrate(block) && items.Count >= 2)
        {
            if (Stowage.IsCrateOpen(block) && !items[0].IsEmpty) CrateHeap(shown, items[0]);
            if (!items[1].IsEmpty) CrateLabel(shown, items[1]);
        }
        if (shown.Count > 0) list.AddRange(TurnBoxes(Stowage.Facing(block), shown));
    }

    /// <summary>Der Körper eines Gegenstands, wie er gerade ist, oder null.</summary>
    private static IReadOnlyList<ModelBox>? BodyOf(ushort id) =>
        Tool(id) ?? Shield(id) ?? ItemForm(id) ?? (BlockRegistry.Exists(id) && LookOf(id) == ItemLook.Model ? Block(id) : null);

    private static bool IsCube(ushort id) => BlockRegistry.Exists(id) && LookOf(id) == ItemLook.Cube;

    private static (float X0, float Y0, float Z0, float X1, float Y1, float Z1) PixelBounds(IReadOnlyList<ModelBox> parts) =>
        (parts.Min(b => b.X0), parts.Min(b => b.Y0), parts.Min(b => b.Z0), parts.Max(b => b.X1), parts.Max(b => b.Y1), parts.Max(b => b.Z1));

    /// <summary>Ein Stück, höchstens <paramref name="size"/> Pixel groß, Boden y = 0, um die Mitte.</summary>
    private static List<ModelBox> Small(ushort id, float size)
    {
        var list = new List<ModelBox>();
        if (IsCube(id))
        {
            var def = BlockRegistry.Get(id);
            list.Add(new(-size / 2, 0, -size / 2, size / 2, size, size / 2, def.TileSide, TopTile: def.TileTop));
        }
        else if (BodyOf(id) is { Count: > 0 } body)
        {
            var (x0, y0, z0, x1, y1, z1) = PixelBounds(body);
            float s = size / System.Math.Max(x1 - x0, System.Math.Max(y1 - y0, z1 - z0));
            Place(list, body, -(x0 + x1) / 2 * s, -y0 * s, -(z0 + z1) / 2 * s, s);
        }
        else list.Add(Sprite(id, size));
        return list;
    }

    /// <summary>Offene Kiste: so hoch gefüllt, wie sie voll ist (1–8), obenauf vier Stück davon.</summary>
    private static void CrateHeap(List<ModelBox> list, ItemStack content)
    {
        float top = 1.5f + System.Math.Clamp(content.Count, 1, 8) * 1.6f, under = top - 4.5f;
        if (under > 1.5f)
        {
            int tile = IsCube(content.Id) ? BlockRegistry.Get(content.Id).TileSide : CrateTile(ChestsPack.TileCrateInside);
            list.Add(new(2.3f, 1.5f, 2.3f, 13.7f, under, 13.7f, tile));
        }
        var one = Small(content.Id, 5);
        foreach (var (x, z) in ((float, float)[])[(5.1f, 5.1f), (10.9f, 5.1f), (5.1f, 10.9f), (10.9f, 10.9f)])
            Place(list, Toned(one, content), x, System.Math.Max(1.5f, under), z, 1);
    }

    /// <summary>Das Schild vorn: Papier, und darauf in Kohle die Sorte (Data 1 am Leinen: noch leer).</summary>
    private static void CrateLabel(List<ModelBox> list, ItemStack label)
    {
        list.Add(new(3.5f, 4, 16, 12.5f, 13, 16.2f, CrateTile(ChestsPack.TileLabel)));
        if (label.Id == ItemIds.Linen && label.Data == 1) return;
        if (!ItemRegistry.Exists(label.Id)) return;
        int tile = IsCube(label.Id) ? BlockRegistry.Get(label.Id).TileSide : ItemRegistry.Get(label.Id).Tile;
        list.Add(new(4, 4.5f, 16.2f, 12, 12.5f, 16.3f, tile, Zoom: 2, Du: -0.5f, Dv: -0.4375f)); // die ganze Kachel auf 8 × 8 Pixel
    }

    /// <summary>Aufrecht in den Ständer: Die dünnste Seite zeigt nach den Nachbarn.</summary>
    private static void Upright(List<ModelBox> list, ushort id, float x)
    {
        if (BodyOf(id) is not { Count: > 0 } body) return;
        var (x0, y0, z0, x1, y1, z1) = PixelBounds(body);
        float dx = x1 - x0, dy = y1 - y0, dz = z1 - z0;
        var turned = body.Select(b => b with { RotX = 0, RotY = 0, RotZ = 0, Ox = 0, Oy = 0, Oz = 0 }).ToList();
        if (dy <= dx && dy <= dz)
            turned = [.. turned.Select(b => b with { X0 = b.Y0, X1 = b.Y1, Y0 = b.X0, Y1 = b.X1, TopTile = -1 })];
        else if (dz < dx)
            turned = [.. turned.Select(b => b with { X0 = b.Z0, X1 = b.Z1, Z0 = b.X0, Z1 = b.X1 })];
        (x0, y0, z0, x1, y1, z1) = PixelBounds(turned);
        float s = System.Math.Min(2.4f / (x1 - x0), System.Math.Min(9.5f / (y1 - y0), 7 / (z1 - z0)));
        Place(list, turned, x - (x0 + x1) / 2 * s, 2 - y0 * s, 4.9f - (z0 + z1) / 2 * s, s);
    }
}
