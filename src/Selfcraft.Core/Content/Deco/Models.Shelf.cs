using System.Collections.Generic;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Bücher- und Schriftrollenregal: Gerüst aus Holz und der Inhalt Platz für Platz. Gebaut mit dem Rücken nach Norden, dann gedreht.
public static partial class Models
{
    internal static IReadOnlyList<ModelBox> DecoShelfForm(ushort id) =>
        FurnitureTurn(DecoShelf.FacingOf(id), DecoShelf.IsRack(id) ? RackForm() : BookShelfForm(DecoShelf.TypeOf(id)));

    private static List<ModelBox> BookShelfForm(int type)
    {
        const int wood = Shelves.TilePlank, dark = Shelves.TileDark, end = Shelves.TileEnd;
        const float depth = DecoShelf.BookDepth;
        var l = new List<ModelBox>
        {
            Timber(0, 0, 0, 1, 16, depth, wood, end, 1, 0), // Wangen
            Timber(15, 0, 0, 16, 16, depth, wood, end, 1, 1),
            Timber(1, 15, 0, 15, 16, depth, wood, end, 0, 2), // Deckel und Boden
            Timber(1, 0, 0, 15, 1, depth, wood, end, 0, 3),
            Timber(1, 1, 0, 15, 15, 0.8f, dark, -1, 0, 4), // Rückwand
        };
        bool rows = DecoShelf.TwoRows(type);
        if (rows) l.Add(Timber(1, 7.6f, 0.8f, 15, 8.4f, depth - 0.6f, wood, end, 0, 5));
        if (!DecoShelf.Divided(type)) return l;
        if (rows)
        {
            l.Add(Timber(7.6f, 1, 0.8f, 8.4f, 7.6f, depth - 0.8f, wood, end, 1, 6));
            l.Add(Timber(7.6f, 8.4f, 0.8f, 8.4f, 15, depth - 0.8f, wood, end, 1, 7));
        }
        else l.Add(Timber(7.6f, 1, 0.8f, 8.4f, 15, depth - 0.8f, wood, end, 1, 6));
        return l;
    }

    private static List<ModelBox> RackForm()
    {
        const int wood = Shelves.TilePlank, end = Shelves.TileEnd;
        const float thick = 0.8f, depth = DecoShelf.RackDepth, diagonal = 16 * 1.41421356f;
        var l = new List<ModelBox>();
        // ein schräges Brett um seine Mitte; die eine Richtung einen Hauch kürzer, sonst flimmern die Stirnseiten an den Kreuzungen
        void Board(float cx, float cy, float length, float turn, float inset, int piece) =>
            l.Add(Timber(cx - (length - thick) / 2, cy - thick / 2, inset, cx + (length - thick) / 2, cy + thick / 2, depth - inset, wood, end, 0, piece)
                with { RotZ = turn, Ox = cx, Oy = cy, Oz = depth / 2 });
        Board(8, 8, diagonal, 45, 0, 0);
        Board(12, 4, diagonal / 2, 45, 0, 1);
        Board(4, 12, diagonal / 2, 45, 0, 2);
        Board(4, 4, diagonal / 2, -45, 0.06f, 3);
        Board(8, 8, diagonal, -45, 0.06f, 4);
        Board(12, 12, diagonal / 2, -45, 0.06f, 5);
        return l;
    }

    /// <summary>Der Inhalt: Buchrücken in den Farben ihrer Einbände, Rollen mit ihren Bändern.</summary>
    internal static void DecoShelfShown(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        var l = new List<ModelBox>();
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].IsEmpty || !DecoShelf.Enabled(block, i)) continue;
            if (DecoShelf.IsRack(block)) Scroll(l, i, items[i].Id);
            else Book(l, DecoShelf.TypeOf(block), i, items[i].Id);
        }
        int facing = DecoShelf.FacingOf(block), end = DecoTile(ShelfArt.RollEnd);
        foreach (var b in FurnitureTurn(facing, l)) list.Add(b.Tile == end ? Winding(b, facing) : b);
    }

    /// <summary>
    /// Die Stirn einer Rolle zeigt die ganze Wickelung: die Kachel mittig darauf, nur die beiden Enden. Erst nach dem Drehen, denn die
    /// Kachelkoordinaten zählen in der Welt.
    /// </summary>
    private static ModelBox Winding(ModelBox b, int facing)
    {
        bool sideways = (facing & 1) == 1;
        float across = sideways ? (b.Z0 + b.Z1) / 2 : (b.X0 + b.X1) / 2, up = (b.Y0 + b.Y1) / 2;
        float zoom = 16 / (b.Y1 - b.Y0);
        return b with
        {
            Hide = HideUp | HideDown | (sideways ? HideNorth | HideSouth : HideWest | HideEast),
            Zoom = zoom, Du = 0.5f - across / 16 * zoom, Dv = 0.5f - (1 - up / 16) * zoom,
        };
    }

    private static int DecoTile(int k) => DecoPack.ShelfTile(k);

    /// <summary>Die Satteldecke in der Hand und am Boden: zweimal gefaltet, obenauf die umgeschlagene Ecke.</summary>
    internal static IReadOnlyList<ModelBox> BlanketForm(int kind)
    {
        int cloth = DecoTile(ShelfArt.BlanketCloth0 + kind);
        return
        [
            new ModelBox(2.5f, 0, 3.5f, 13.5f, 1.4f, 12.5f, cloth),
            new ModelBox(2.8f, 1.4f, 3.8f, 13.2f, 2.6f, 12.2f, cloth, Du: 0.31f, Dv: 0.17f),
            new ModelBox(3.1f, 2.6f, 4.1f, 12.9f, 3.5f, 9.6f, cloth, Du: 0.57f, Dv: 0.43f),
        ];
    }

    private static void Book(List<ModelBox> l, int type, int slot, ushort item)
    {
        int row = slot / DecoShelf.BookColumns, column = slot % DecoShelf.BookColumns;
        float vary = ShelfArt.Noise(slot, type, 17), vary2 = ShelfArt.Noise(slot, type, 29);
        float x0 = 1 + column * 2 + 0.08f, x1 = x0 + 1.84f;
        float y0 = row == 0 ? 1 : 8.4f;
        // in einer hohen Reihe stehen hohe Bände, in zweien kleine; jeder etwas anders
        float height = DecoShelf.TwoRows(type) ? 5.2f + vary * 0.9f : 9.6f + vary * 2.4f;
        float front = 6.2f + vary2 * 0.9f;
        int cover = DecoTile(ShelfArt.Cover0 + (int)(WritingIds.CoverOf(item) ?? Dye.Brown));
        // Deckel und Rücken außen, dazwischen oben etwas zurückgesetzt der Schnitt
        l.Add(new ModelBox(x0, y0, 1.2f, x0 + 0.36f, y0 + height, front, cover, Du: vary, Dv: vary2));
        l.Add(new ModelBox(x1 - 0.36f, y0, 1.2f, x1, y0 + height, front, cover, Du: vary2, Dv: vary));
        l.Add(new ModelBox(x0 + 0.36f, y0, front - 0.6f, x1 - 0.36f, y0 + height - 0.04f, front - 0.02f, cover, Du: vary, Dv: vary));
        l.Add(new ModelBox(x0 + 0.36f, y0 + 0.02f, 1.5f, x1 - 0.36f, y0 + height - 0.35f, front - 0.6f, DecoTile(ShelfArt.Pages), Dv: vary));
        int gold = DecoTile(ShelfArt.Gold);
        foreach (float at in (float[])[0.16f, 0.74f])
            l.Add(new ModelBox(x0 + 0.14f, y0 + height * at, front - 0.02f, x1 - 0.14f, y0 + height * at + 0.42f, front + 0.1f, gold));
    }

    private static void Scroll(List<ModelBox> l, int slot, ushort item)
    {
        var (x, y) = DecoShelf.RackCells[slot];
        bool edge = x is 0 or 16 || y is 0 or 16;
        float side = edge ? 1.9f : 3.3f, half = side / 2;
        // Am Rand ist nur ein halbes Fach: die Rolle rückt hinein
        const float push = 1.45f;
        if (x == 0) x = push;
        else if (x == 16) x = 16 - push;
        if (y == 0) y = push;
        else if (y == 16) y = 16 - push;

        float vary = ShelfArt.Noise(slot, item, 41);
        float z0 = 0.8f + vary * 0.7f, z1 = DecoShelf.RackDepth + 0.2f + vary * 0.9f;
        int body = DecoTile(item == ExploreIds.TreasureMap ? ShelfArt.MapRoll : item == ExploreIds.GliderPlan ? ShelfArt.PlanRoll : ShelfArt.Roll);
        int ribbon = DecoTile(item == ExploreIds.TreasureMap ? ShelfArt.RibbonRed : item == ExploreIds.GliderPlan ? ShelfArt.RibbonBlue : ShelfArt.Band);
        int end = DecoTile(ShelfArt.RollEnd);

        // acht Kanten aus zwei Quadern, der zweite um 45 Grad und einen Hauch kürzer
        void Round(float h, float from, float to, int tile) => l.AddRange(
        [
            new ModelBox(x - h, y - h, from, x + h, y + h, to, tile, Dv: vary),
            new ModelBox(x - h, y - h, from + 0.04f, x + h, y + h, to - 0.04f, tile, RotZ: 45, Ox: x, Oy: y, Oz: from, Du: vary),
        ]);
        Round(half, z0, z1, body);
        float band = z1 - 3.2f;
        Round(half + 0.1f, band, band + 0.8f, ribbon);

        // eigene Plättchen für die Stirn (Winding legt die Kachel darauf); weiter auseinander als Separate als eine Ebene liest, sonst
        // rückt es sie hinter die Rolle
        float cap = half - 0.02f;
        l.Add(new ModelBox(x - cap, y - cap, z1 - 0.2f, x + cap, y + cap, z1 + 0.2f, end));
        l.Add(new ModelBox(x - cap, y - cap, z1 - 0.2f, x + cap, y + cap, z1 + 0.1f, end, RotZ: 45, Ox: x, Oy: y, Oz: z1));
    }
}
