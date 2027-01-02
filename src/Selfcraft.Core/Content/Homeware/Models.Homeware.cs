using Selfcraft.Core.Math;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Home = Selfcraft.Core.Content.HomePack;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle des Pakets Homeware. Bei Blickrichtung 0 gebaut: vorn ist +Z (zum Betrachter), die Wand steht bei −Z; dann gedreht. Maße in Pixeln.</summary>
public static partial class Models
{
    /// <summary>Feste Form eines Blocks; null, wenn sie von den Nachbarn abhängt (<see cref="HomewareForm"/>).</summary>
    internal static IReadOnlyList<ModelBox>? HomeBlock(ushort id)
    {
        if (!HomeIds.Is(id)) return null;
        var shape = Hangings.Is(id) ? HangingCell(Hangings.Of(id), Hangings.CellOf(id))
            : HomeIds.IsCarpet(id) ? CarpetCell(Carpets.Of(id), Carpets.CellOf(id))
            : HomeIds.IsCushion(id) ? CushionShape(HomeIds.CushionCloth(id))
            : HomeIds.IsPouf(id) ? PoufShape(id - HomeIds.Pouf)
            : HomeIds.IsFlowerBox(id) ? FlowerBoxShape(HomeIds.BoxWood(id)) : null;
        return shape is null ? null : Hangings.Is(id) || HomeIds.IsCarpet(id) ? PictureTurn(shape, HomeIds.Facing(id)) : WreckQuarter(shape, HomeIds.Facing(id));
    }

    /// <summary>
    /// Dreht wie <see cref="WreckQuarter"/>, aber die Kacheln wandern mit. Dort liegen sie immer nach der Welt: Ein Bild an der Süd- oder Westwand stünde in jeder
    /// Zelle spiegelverkehrt, ein großer Teppich zerfiele in verdrehte Stücke.
    /// </summary>
    private static List<ModelBox> PictureTurn(List<ModelBox> list, int turns) =>
        (turns & 3) == 0 ? list : [.. list.Select(b => Moved(b, 0, -90 * (turns & 3), 0, 8, 8, 8))];

    /// <summary>Form nach den Nachbarn (<see cref="HomeShapes.Mask"/>).</summary>
    internal static IReadOnlyList<ModelBox> HomewareForm(ushort id, int mask) =>
        HomeIds.IsRailing(id) ? RailingForm(id, mask)
        : HomeIds.IsDiamond(id) ? WovenRug(HomeIds.DyeOf(id), true, Home.Tile(Home.TileDiamond + (int)HomeIds.DyeOf(id)), mask)
        : HomeIds.IsRunner(id) ? RunnerForm(id, mask)
        : HomeIds.IsCurtain(id) ? WreckQuarter(CurtainShape(HomeIds.CurtainCloth(id), HomeIds.IsDrawn(id), mask), HomeIds.Facing(id))
        : WreckQuarter(ShutterShape(id, mask), HomeIds.Facing(id));

    /// <summary>Form in Hand, Fach und am Boden; null nimmt die des Blocks.</summary>
    internal static IReadOnlyList<ModelBox>? HomeItem(ushort id)
    {
        if (HomeIds.IsBlanket(id)) return FoldedCloth(Home.Tile(Home.TileBlanket + id - HomeIds.Blanket));
        if (HomeIds.IsRope(id)) return RopeCoil(id - HomeIds.Rope);
        if (!HomeIds.Is(id)) return null;
        if (Hangings.Is(id)) return HangingItem(Hangings.Of(id));
        if (HomeIds.IsCarpet(id))
        {
            var d = Carpets.Of(id);
            int middle = Home.Tile(Home.TileCarpet + d.Tile + d.Wide / 2);
            return HomeRoll(middle, 0.25f);
        }
        if (HomeIds.IsDiamond(id)) return HomeRoll(Home.Tile(Home.TileDiamond + (int)HomeIds.DyeOf(id)), 0);
        if (HomeIds.IsRunner(id)) return HomeRoll(Home.Tile(Home.TileRunner + (int)HomeIds.DyeOf(id)), 0, 2.2f);
        var l = new List<ModelBox>();
        if (HomeIds.IsCurtain(id)) Place(l, CurtainShape(HomeIds.CurtainCloth(id), false, 0), 0, 0, 6.8f, 1);
        else if (HomeIds.IsShutter(id)) Place(l, ShutterShape(id, 0), 0, 0, 7.3f, 1);
        else if (HomeIds.IsRailing(id)) Place(l, RailingForm(HomeIds.RailingId(HomeIds.RailingStuff(id), 1), 0), 0, 0, 6.8f, 1);
        else if (HomeIds.IsFlowerBox(id)) Place(l, FlowerBoxShape(HomeIds.BoxWood(id)), 0, -3, 4.6f, 1);
        else return null;
        return l;
    }

    // ---------------- Teppiche ----------------

    /// <summary>Eine Zelle eines Bildteppichs: der Körper mit dem Bild, an den Schmalseiten Fransen (der kleine hat sie vorn und hinten, die breiten links und rechts).</summary>
    private static List<ModelBox> CarpetCell(CarpetDef d, (int Col, int Row) at)
    {
        const float fringe = 1.5f;
        int tile = Home.Tile(Home.TileCarpet + d.Tile + at.Row * d.Wide + at.Col), tassels = DT(Decor.TileFringe);
        bool wide = d.Wide > 1, left = at.Col == 0, right = at.Col == d.Wide - 1, back = at.Row == 0, front = at.Row == d.Deep - 1;
        float x0 = wide && left ? fringe : 0, x1 = wide && right ? 16 - fringe : 16, z0 = !wide && back ? fringe : 0, z1 = !wide && front ? 16 - fringe : 16;
        var l = new List<ModelBox> { new(x0, 0, z0, x1, 1, z1, tile, Hide: (left ? 0 : 16) | (right ? 0 : 32) | (back ? 0 : 4) | (front ? 0 : 8)) };
        if (wide)
        {
            if (left) l.Add(new(0, 0, 0, fringe, 0.55f, 16, tassels, Hide: TopOnly, Grain: 2));
            if (right) l.Add(new(16 - fringe, 0, 0, 16, 0.55f, 16, tassels, Hide: TopOnly, Grain: 2));
        }
        else
        {
            if (back) l.Add(new(0, 0, 0, 16, 0.55f, fringe, tassels, Hide: TopOnly));
            if (front) l.Add(new(0, 0, 16 - fringe, 16, 0.55f, 16, tassels, Hide: TopOnly));
        }
        return l;
    }

    private static List<ModelBox> RunnerForm(ushort id, int mask)
    {
        const float side = 2, fringe = 1.5f;
        int tile = Home.Tile(Home.TileRunner + (int)HomeIds.DyeOf(id)), tassels = DT(Decor.TileFringe);
        bool start = (mask & HomeShapes.Start) != 0, end = (mask & HomeShapes.End) != 0;
        var l = new List<ModelBox> { new(side, 0, start ? 0 : fringe, 16 - side, 1, end ? 16 : 16 - fringe, tile, Hide: (start ? 4 : 0) | (end ? 8 : 0)) };
        if (!start) l.Add(new(side, 0, 0, 16 - side, 0.55f, fringe, tassels, Hide: TopOnly));
        if (!end) l.Add(new(side, 0, 16 - fringe, 16 - side, 0.55f, 16, tassels, Hide: TopOnly));
        return HomeIds.AlongX(id) ? PictureTurn(l, 3) : l; // Norden wird Westen
    }

    /// <summary>Zusammengerollt wie die einfarbigen (<see cref="RugRoll"/>), ein Stück liegt offen davor.</summary>
    private static List<ModelBox> HomeRoll(int tile, float shift, float inset = 0)
    {
        var l = new List<ModelBox>();
        const float y = 8.2f, z = 5.6f, r = 2.9f, flat = r * 0.4142f;
        float a = 1 + inset, b = 15 - inset;
        int back = DT(Decor.TileFringe);
        for (int i = 0; i < 4; i++) l.Add(new(a + i * 0.03f, y - r, z - flat, b - i * 0.03f, y + r, z + flat, tile, RotX: i * 45, Oy: y, Oz: z, Dv: shift + i * 0.25f));
        for (int i = 0; i < 2; i++)
        {
            l.Add(new(a - 0.1f + i * 0.04f, y - 1.9f, z - 1.9f, b + 0.1f - i * 0.04f, y + 1.9f, z + 1.9f, back, RotX: i * 45, Oy: y, Oz: z, Dv: 0.3f));
            l.Add(new(a - 0.22f + i * 0.04f, y - 1.05f, z - 1.05f, b + 0.22f - i * 0.04f, y + 1.05f, z + 1.05f, tile, RotX: i * 45, Oy: y, Oz: z));
        }
        l.Add(new(a, y - r, z, b, y - r + 0.8f, 14.4f, tile, Dv: 1.6f / 16));
        l.Add(new(a, y - r, 14.4f, b, y - r + 0.4f, 15.9f, back, Hide: 0b111100, Dv: 0.1f / 16));
        return l;
    }

    // ---------------- Vorhang ----------------

    /// <summary>
    /// Stange mit Ringen, daran das Tuch in Falten. Offen ist es am äußeren Ende der Reihe zusammengeschoben und unten mit einer Kordel gerafft; in der Mitte
    /// einer Reihe bleibt nur die Stange.
    /// </summary>
    private static List<ModelBox> CurtainShape(int cloth, bool open, int mask)
    {
        bool left = (mask & HomeShapes.Left) == 0, right = (mask & HomeShapes.Right) == 0, top = (mask & HomeShapes.Above) == 0, bottom = (mask & HomeShapes.Below) == 0;
        int tile = cloth < HomeIds.Cloths ? Home.Tile(Home.TileCurtain + cloth) : DyeingTiles.Silk((byte)(cloth - HomeIds.Cloths)), rod = Ck(Clutter.TileDark), brass = Ck(Clutter.TileBrass), cord = Ck(Clutter.TileRope);
        var l = new List<ModelBox>();
        const float mid = 1.55f; // so weit vor der Wand hängt das Tuch
        float high = top ? 14.5f : 16;
        if (top)
        {
            l.Add(new(left ? 0.5f : 0, 14.7f, mid - 0.45f, right ? 15.5f : 16, 15.6f, mid + 0.45f, rod, Grain: 0, Hide: (left ? 0 : 16) | (right ? 0 : 32)));
            foreach (var (on, x) in ((bool, float)[])[(left, 0), (right, 15)])
            {
                if (!on) continue;
                l.Add(new(x, 14.5f, mid - 0.65f, x + 1, 15.8f, mid + 0.65f, brass)); // Endknauf
                float at = x == 0 ? 1.5f : 13.9f;
                l.Add(new(at, 14.4f, 0, at + 0.6f, 15.9f, mid + 0.55f, brass));       // Halter an der Wand
            }
        }

        // eine Falte: von x0 bis x1, auf der Höhe y0 bis y1; tief wechselt mit k
        void Fold(float x0, float x1, float y0, float y1, float z0, float z1, float du)
        {
            // die unteren drei Pixel der Kachel sind der Saum: ihn zeigt nur das Ende des Tuchs, sonst geht dort das Muster von oben weiter
            const float hem = 3;
            int inner = (y1 >= 16 ? 1 : 0) | (y0 <= 0 && !bottom ? 2 : 0);
            if (y0 >= hem || bottom) l.Add(new(x0, y0, z0, x1, y1, z1, tile, Du: du, Hide: inner));
            else
            {
                l.Add(new(x0, hem, z0, x1, y1, z1, tile, Du: du, Hide: inner | 2));
                l.Add(new(x0, y0, z0, x1, hem, z1, tile, Du: du, Dv: -13f / 16, Hide: inner | 1));
            }
        }

        if (!open)
        {
            for (int k = 0; k < 8; k++)
            {
                float z = k % 2 == 0 ? mid - 0.95f : mid - 0.15f, y0 = bottom ? k % 2 == 0 ? 0.35f : 0.15f : 0;
                Fold(k * 2, k * 2 + 2, y0, high, z, z + 0.95f, 0);
                if (top && k % 2 == 1) l.Add(new(k * 2 + 0.6f, 14.3f, mid - 0.7f, k * 2 + 1.3f, 15.85f, mid + 0.7f, brass)); // Ringe
            }
            return l;
        }
        foreach (bool mirror in (bool[])[false, true])
        {
            if (mirror ? !right : !left) continue;
            float X(float x) => mirror ? 16 - x : x;
            void Side(float a, float b, float y0, float y1, float z0, float z1, float du) => Fold(MathF.Min(X(a), X(b)), MathF.Max(X(a), X(b)), y0, y1, z0, z1, du);
            for (int k = 0; k < 5; k++) // fünf dichte Falten
            {
                float z = k % 2 == 0 ? 0.35f : 1.25f, deep = 1.5f;
                if (!bottom) { Side(k * 0.95f + 0.2f, k * 0.95f + 1.15f, 0, high, z, z + deep, k * 0.13f); continue; }
                Side(k * 0.95f + 0.2f, k * 0.95f + 1.15f, 9.4f, high, z, z + deep, k * 0.13f);
                Side(k * 0.72f + 0.2f, k * 0.72f + 0.92f, 7.4f, 9.4f, z * 0.75f + 0.2f, z * 0.75f + 1.5f, k * 0.13f); // die Taille
                Side(k * 0.88f + 0.2f, k * 0.88f + 1.08f, k % 2 == 0 ? 0.35f : 0.15f, 7.4f, z, z + deep - 0.1f, k * 0.13f);
            }
            if (top) for (int k = 0; k < 3; k++) { float a = X(k * 1.7f + 1.2f); l.Add(new(a - 0.3f, 14.3f, mid - 0.7f, a + 0.3f, 15.85f, mid + 0.7f, brass)); }
            if (bottom)
            {
                l.Add(new(MathF.Min(X(0.1f), X(4)), 8, 0.1f, MathF.Max(X(0.1f), X(4)), 8.9f, 2.85f, cord, Grain: 0)); // Kordel mit Quaste
                float q = X(3.1f);
                l.Add(new(q - 0.4f, 6.6f, 2.85f, q + 0.4f, 8.4f, 3.45f, cord));
                l.Add(new(q - 0.6f, 5.2f, 2.75f, q + 0.6f, 6.7f, 3.55f, cord, Dv: 0.4f));
            }
        }
        return l;
    }

    // ---------------- Kissen und Hocker ----------------

    /// <summary>Quadrat, dessen Oberseite die ganze Kachel zeigt.</summary>
    private static ModelBox Pad(float a, float b, float y0, float y1, int tile, int hide = 0)
    {
        float zoom = 16 / (b - a);
        return new(a, y0, a, b, y1, b, tile, Zoom: zoom, Du: -a / 16 * zoom, Dv: -a / 16 * zoom, Hide: hide);
    }

    private static List<ModelBox> CushionShape(int cloth)
    {
        int tile = cloth < HomeIds.Cloths ? Home.Tile(Home.TileCushion + cloth) : DyeingTiles.Silk((byte)(cloth - HomeIds.Cloths)), cord = Ck(Clutter.TileRope);
        var l = new List<ModelBox>
        {
            Pad(2.6f, 13.4f, 0, 0.9f, tile), Pad(2, 14, 0.9f, 2.5f, tile), Pad(2.8f, 13.2f, 2.5f, 3.2f, tile), Pad(4, 12, 3.2f, 3.6f, tile) with { Zoom = 16 / 12f, Du = -2 / 12f, Dv = -2 / 12f },
        };
        l[2] = l[2] with { Zoom = 16 / 12f, Du = -2 / 12f, Dv = -2 / 12f }; // die Wölbung setzt das Bild der Fläche darunter fort
        foreach (float x in (float[])[1.3f, 13.7f])
        foreach (float z in (float[])[1.3f, 13.7f])
        {
            l.Add(new(x, 0.9f, z, x + 1, 1.9f, z + 1, cord));                                   // Quasten
            float ox = x < 8 ? -0.8f : 0.8f, oz = z < 8 ? -0.8f : 0.8f;
            l.Add(new(x + ox, 0, z + oz, x + ox + 1, 1, z + oz + 1, cord, Dv: 0.4f));
        }
        return l;
    }

    private static List<ModelBox> PoufShape(int cloth)
    {
        int tile = Home.Tile(Home.TileCushion + cloth), wood = Ck(Clutter.TileDark), brass = Ck(Clutter.TileBrass);
        var l = new List<ModelBox>();
        foreach (float x in (float[])[1.8f, 12])
        foreach (float z in (float[])[1.8f, 12])
        {
            l.Add(new(x, 0.6f, z, x + 2.2f, 2, z + 2.2f, wood, Grain: 1));
            l.Add(new(x + 0.4f, 0, z + 0.4f, x + 1.8f, 0.6f, z + 1.8f, brass)); // Messingschuhe
        }
        l.Add(new(1.4f, 2, 1.4f, 14.6f, 3.2f, 14.6f, wood, Grain: 0));
        l.Add(Pad(1.2f, 14.8f, 3.2f, 6.8f, tile));
        l.Add(Pad(0.9f, 15.1f, 6.8f, 8.1f, tile));
        l.Add(Pad(1.8f, 14.2f, 8.1f, 8.8f, tile) with { Zoom = 16 / 14.2f, Du = -0.9f / 14.2f, Dv = -0.9f / 14.2f });
        for (int i = 0; i < 6; i++) // Ziernägel über der Zarge
        {
            float a = 2 + i * 2.3f;
            l.Add(new(a, 3.4f, 0.95f, a + 0.55f, 3.95f, 15.05f, brass));
            l.Add(new(0.95f, 3.4f, a, 15.05f, 3.95f, a + 0.55f, brass));
        }
        l.Add(new(7.4f, 8.75f, 7.4f, 8.6f, 9, 8.6f, brass));
        return l;
    }

    // ---------------- Geländer ----------------

    private static List<ModelBox> RailingForm(ushort id, int mask)
    {
        int stuff = HomeIds.RailingStuff(id), sides = HomeIds.RailingSides(id), climb = (mask >> 8 & 7) - 1;
        bool iron = stuff == HomeIds.IronRailing;
        var l = new List<ModelBox>();
        bool Has(int s) => (sides >> (s & 3) & 1) != 0;
        bool Joined(int s, int end) => (mask >> 2 * s + end & 1) != 0;
        // Endet an dieser Ecke etwas, oder treffen sich zwei Seiten? Ecke c liegt zwischen Seite c und c + 1 (Nordost, Südost, Südwest, Nordwest)
        var posts = new bool[4];
        for (int c = 0; c < 4; c++)
        {
            int a = c, b = c + 1 & 3; // Seite a trifft die Ecke mit ihrem Ende im Uhrzeigersinn, b mit dem anderen
            bool ends = Has(a) && !Joined(a, a is 0 or 1 ? 1 : 0) || Has(b) && !Joined(b, b is 0 or 1 ? 0 : 1);
            posts[c] = ends || Has(a) && Has(b);
        }
        for (int s = 0; s < 4; s++)
        {
            if (!Has(s)) continue;
            int turn = s + 1 & 3;
            // gebaut an der Westseite, längs Z; Norden ist die Ecke im Uhrzeigersinn
            bool north = posts[s], south = posts[s + 3 & 3];
            int rise = HomeShapes.Slopes(climb, s) ? (climb - turn & 3) == 0 ? 1 : -1 : 0; // 1: steigt nach Norden
            bool sunk = climb >= 0 && s == (climb + 2 & 3);                                // quer an der niedrigen Stufe: Der Boden liegt tiefer
            var part = new List<ModelBox>();
            RailingRun(part, iron, HomeRailTile(stuff), north, south, rise, sunk);
            l.AddRange(WreckQuarter(part, turn));
        }
        for (int c = 0; c < 4; c++)
        {
            if (!posts[c]) continue;
            // Höhe des Handlaufs und des Bodens an dieser Ecke
            float top = 15, floor = 0;
            if (climb >= 0)
            {
                bool high = c == climb || (c + 1 & 3) == climb; // die Ecke liegt an der hohen Seite
                if (!high)
                {
                    floor = -8;
                    if (Has(c) && HomeShapes.Slopes(climb, c) || Has(c + 1) && HomeShapes.Slopes(climb, c + 1 & 3)) top = Has(climb + 2) ? 15 : 0.6f;
                }
            }
            var post = new List<ModelBox>();
            RailingPost(post, iron, HomeRailTile(stuff), floor, top);
            l.AddRange(WreckQuarter(post, c + 1)); // gebaut in der Nordwestecke (Ecke 3)
        }
        return l;
    }

    private static int HomeRailTile(int stuff) => stuff == HomeIds.IronRailing ? BlockRegistry.TileGatePlate : HomeIds.WoodTile(stuff);

    private static void RailingPost(List<ModelBox> l, bool iron, int tile, float floor, float top)
    {
        int brass = Ck(Clutter.TileBrass);
        if (iron)
        {
            l.Add(new(0.5f, floor, 0.5f, 1.9f, top + 0.5f, 1.9f, tile, Grain: 1));
            l.Add(new(0.1f, floor, 0.1f, 2.3f, floor + 0.7f, 2.3f, tile));                  // Fußplatte
            l.Add(new(0.3f, top + 0.5f, 0.3f, 2.1f, top + 0.9f, 2.1f, tile));
            l.Add(new(0.45f, top + 0.9f, 0.45f, 1.95f, top + 2.3f, 1.95f, brass));         // Messingkugel aus zwei Kästen
            l.Add(new(0.7f, top + 0.75f, 0.7f, 1.7f, top + 2.55f, 1.7f, brass));
            return;
        }
        l.Add(new(0, floor, 0, 2.4f, top + 0.4f, 2.4f, tile, Grain: 1, Du: 0.3f));
        l.Add(new(0, top + 0.4f, 0, 2.4f, top + 0.9f, 2.4f, tile, Grain: 0, Dv: 0.4f));
        l.Add(new(0.35f, top + 0.9f, 0.35f, 2.05f, top + 1.6f, 2.05f, tile, Grain: 0, Dv: 0.2f)); // Kappe
        l.Add(new(0.75f, top + 1.6f, 0.75f, 1.65f, top + 2.1f, 1.65f, tile, Grain: 0));
    }

    /// <summary>
    /// Eine Seite ohne ihre Pfosten: Handlauf, Fußleiste und vier Stäbe, die auch über die Blockgrenze gleich weit stehen. <paramref name="rise"/> 1 steigt nach
    /// Norden, −1 nach Süden; oben schließt der Handlauf an den des Absatzes an, unten an den am Boden.
    /// </summary>
    private static void RailingRun(List<ModelBox> l, bool iron, int tile, bool north, bool south, int rise, bool sunk)
    {
        float edge = iron ? 1.9f : 2.4f, z0 = north ? edge : 0, z1 = south ? 16 - edge : 16;
        int inner = (north ? 0 : 4) | (south ? 0 : 8);
        float Low(float z) => rise == 0 ? 0 : rise > 0 ? -z : z - 16; // so viel liegt die Schräge hier tiefer
        // eine Leiste von z0 bis z1, waagerecht oder schräg mit senkrecht geschnittenen Enden; y ist die Höhe über der Schräge
        void Bar(float x0, float x1, float y0, float y1, float dv)
        {
            if (rise == 0) { l.Add(new(x0, y0, z0, x1, y1, z1, tile, Grain: 2, Hide: inner, Dv: dv)); return; }
            const float root = 1.41421356f;
            float mz = (z0 + z1) / 2, my = (y0 + y1) / 2 + Low(mz), half = (z1 - z0) / 2 * root, thick = (y1 - y0) / 2 / root;
            // RotX hebt das nördliche oder südliche Ende; die Enden stehen danach wieder senkrecht
            l.Add(new(x0, my - thick, mz - half, x1, my + thick, mz + half, tile, Grain: 2, Dv: dv, RotX: rise * 45, Oy: my, Oz: mz, Lean0: -rise, Lean1: -rise));
        }
        if (iron)
        {
            Bar(0.35f, 2.05f, 14.1f, 14.9f, 0);
            Bar(0.7f, 1.7f, 12.3f, 12.9f, 0.3f);
            Bar(0.7f, 1.7f, 1.6f, 2.3f, 0.5f);
        }
        else
        {
            Bar(0, 2.4f, 13.5f, 15, 0);
            Bar(0.5f, 1.9f, 12.7f, 13.5f, 0.3f);
            Bar(0.4f, 2, 1.4f, 2.7f, 0.6f);
        }
        for (int i = 0; i < 4; i++)
        {
            float z = 2 + i * 4, drop = Low(z);
            if (north && i == 0 || south && i == 3) continue; // dort steht der Pfosten
            float bottom = 2 + drop, top = 13 + drop;
            if (iron)
            {
                l.Add(new(0.85f, bottom, z - 0.35f, 1.55f, top - 0.2f, z + 0.35f, tile, Grain: 1));
                l.Add(new(0.65f, 6.9f + drop, z - 0.6f, 1.75f, 8.1f + drop, z + 0.6f, tile));  // geschmiedeter Knoten
                if (rise == 0 && i < 3)
                {
                    float m = z + 2;                                                          // Raute zwischen den Stäben
                    foreach (var (dz, dy, turn) in new[] { (-0.75f, 0.75f, 45f), (0.75f, 0.75f, -45f), (-0.75f, -0.75f, -45f), (0.75f, -0.75f, 45f) })
                        l.Add(new(0.95f, 7.5f + dy - 1.05f, m + dz - 0.25f, 1.45f, 7.5f + dy + 1.05f, m + dz + 0.25f, tile, RotX: turn, Oy: 7.5f + dy, Oz: m + dz));
                }
                continue;
            }
            l.Add(new(0.7f, bottom, z - 0.5f, 1.7f, top, z + 0.5f, tile, Grain: 1, Du: i * 0.21f));
            l.Add(new(0.45f, 5.4f + drop, z - 0.75f, 1.95f, 8.2f + drop, z + 0.75f, tile, Grain: 1, Du: i * 0.21f)); // gedrechselter Bauch
            l.Add(new(0.35f, 8.9f + drop, z - 0.85f, 2.05f, 9.5f + drop, z + 0.85f, tile, Grain: 0, Dv: 0.4f));
            l.Add(new(0.35f, 4.2f + drop, z - 0.85f, 2.05f, 4.7f + drop, z + 0.85f, tile, Grain: 0, Dv: 0.1f));
        }
        if (sunk) // Füße bis auf die niedrige Stufe
            foreach (float z in (float[])[5, 11]) l.Add(new(0.6f, -8, z - 0.6f, 1.8f, 1.5f, z + 0.6f, tile, Grain: 1));
    }

    // ---------------- Fensterladen ----------------

    /// <summary>
    /// Ein Flügel von der Angel (x = 0) bis <paramref name="wide"/>: Rahmen, oben schräge Lamellen, unten eine Füllung mit Raute, dazu Bänder und ein Riegel.
    /// Wo ein gleicher Laden darüber oder darunter steht, läuft der Rahmen durch.
    /// </summary>
    private static List<ModelBox> ShutterLeaf(int wood, float wide, bool above, bool below, float shift)
    {
        int tile = HomeIds.WoodTile(wood), iron = Ck(Clutter.TileIron);
        const float back = 0.15f, front = 1.35f;
        float s = wide > 10 ? 1.9f : 1.4f, top = above ? 16 : 14.4f, bottom = below ? 0 : 1.6f;
        var l = new List<ModelBox>
        {
            new(0.1f, 0, back, s, 16, front, tile, Grain: 1, Du: shift, Hide: (above ? 1 : 0) | (below ? 2 : 0)),
            new(wide - s, 0, back, wide - 0.1f, 16, front, tile, Grain: 1, Du: shift + 0.4f, Hide: (above ? 1 : 0) | (below ? 2 : 0)),
        };
        if (!above) l.Add(new(s, 14.4f, back, wide - s, 16, front, tile, Grain: 0, Dv: shift));
        if (!below) l.Add(new(s, 0, back, wide - s, 1.6f, front, tile, Grain: 0, Dv: shift + 0.3f));
        l.Add(new(s, 6.2f, back, wide - s, 7.6f, front, tile, Grain: 0, Dv: shift + 0.5f));
        int slats = 5;
        float pitch = (top - 7.6f) / slats;
        for (int i = 0; i < slats; i++) // Lamellen, vorn tiefer als hinten
        {
            float y = 7.6f + (i + 0.5f) * pitch, z = (back + front) / 2;
            l.Add(new(s, y - 0.95f, z - 0.16f, wide - s, y + 0.95f, z + 0.16f, tile, Grain: 0, Dv: shift + i * 0.17f, RotX: 35, Oy: y, Oz: z));
        }
        l.Add(new(s, bottom, 0.45f, wide - s, 6.2f, 0.95f, tile, Grain: 1, Du: shift + 0.6f));
        float cy = (bottom + 6.2f) / 2, cx = wide / 2, r = wide > 10 ? 1.25f : 0.9f;
        l.Add(new(cx - r, cy - r, 0.9f, cx + r, cy + r, 1.2f, tile, Grain: 0, Dv: 0.8f, RotZ: 45, Ox: cx, Oy: cy));
        foreach (float y in (float[])[2.4f, 12.8f]) // Bänder
        {
            l.Add(new(0, y, front - 0.05f, wide * 0.42f, y + 0.9f, front + 0.18f, iron, Grain: 0));
            l.Add(new(0, y - 0.3f, back, 0.5f, y + 1.2f, front + 0.3f, iron, Grain: 1));
        }
        l.Add(new(wide - s * 0.75f, 6.3f, front - 0.05f, wide - s * 0.75f + 0.6f, 7.5f, front + 0.45f, iron)); // Riegel
        return l;
    }

    private static List<ModelBox> ShutterShape(ushort id, int mask)
    {
        int wood = HomeIds.ShutterWood(id);
        var part = HomeIds.PartOf(id);
        bool open = HomeIds.IsShutterOpen(id), above = (mask & HomeShapes.Above) != 0, below = (mask & HomeShapes.Below) != 0;
        float wide = part == ShutterPart.Whole ? 8 : 16;
        var l = new List<ModelBox>();
        foreach (bool right in (bool[])[false, true])
        {
            if (part == (right ? ShutterPart.Left : ShutterPart.Right)) continue;
            var leaf = ShutterLeaf(wood, wide, above, below, right ? 0.37f : 0);
            bool flat = open && (mask & (right ? HomeShapes.Right : HomeShapes.Left)) == 0;
            // Der linke Flügel hängt bei x = 0 und zeigt nach +X; flach geöffnet liegt er gespiegelt daneben an der Wand. Rechts umgekehrt
            if (right != flat) leaf = [.. leaf.Select(b => b with { X0 = -b.X1, X1 = -b.X0, Ox = -b.Ox, RotZ = -b.RotZ, Hide = b.Hide & 15 })];
            float hinge = right ? 16 : 0;
            if (open && !flat) l.AddRange(leaf.Select(b => Moved(b, 0, right ? 90 : -90, 0, 0, 0, 0, hinge + (right ? -1.5f : 1.5f)))); // steht im rechten Winkel ab
            else l.AddRange(leaf.Select(b => b with { X0 = b.X0 + hinge, X1 = b.X1 + hinge, Ox = b.Ox + hinge }));
        }
        return l;
    }

    // ---------------- Blumenkasten ----------------

    private const float BoxSoil = 13.2f;

    private static List<ModelBox> FlowerBoxShape(int wood)
    {
        int tile = HomeIds.WoodTile(wood), iron = Ck(Clutter.TileIron), soil = DT(Decor.TileSoil);
        const float back = 0.2f, front = 6.6f;
        var l = new List<ModelBox>
        {
            new(0.6f, 8, back + 0.4f, 15.4f, 8.9f, front - 0.4f, tile, Grain: 0),               // Boden
            new(0.4f, 8, front - 0.9f, 15.6f, 11, front, tile, Grain: 0, Dv: 0.2f),             // vorn zwei Bretter mit einer Fuge
            new(0.4f, 11.25f, front - 0.85f, 15.6f, 14, front + 0.05f, tile, Grain: 0, Dv: 0.55f),
            new(0.4f, 8, back, 15.6f, 14, back + 0.8f, tile, Grain: 0, Dv: 0.7f),
            new(1.2f, 8.9f, back + 0.8f, 14.8f, BoxSoil, front - 0.85f, soil),
            new(0.1f, 13.6f, front - 1.1f, 15.9f, 14.5f, front + 0.35f, tile, Grain: 0, Dv: 0.35f), // Leiste
        };
        foreach (float x in (float[])[0.2f, 14.9f])
        {
            l.Add(new(x, 7.7f, back, x + 0.9f, 14.2f, front + 0.2f, tile, Grain: 1, Du: x * 0.03f));
            float m = x < 8 ? 2.6f : 12.6f;
            l.Add(new(m, 7.4f, 0, m + 0.8f, 8, front - 0.5f, iron, Grain: 2));                   // Träger: waagerecht, senkrecht und die Strebe
            l.Add(new(m, 3.4f, 0, m + 0.8f, 8, 0.6f, iron, Grain: 1));
            l.Add(new(m + 0.1f, 5.4f - 0.3f, -0.4f, m + 0.7f, 5.4f + 0.3f, 5.2f, iron, Grain: 2, RotX: -45, Oy: 5.6f, Oz: 2.4f));
        }
        foreach (float x in (float[])[4, 8, 12])
            l.Add(new(x - 0.7f, 10.4f, front - 0.02f, x + 0.7f, 11.8f, front + 0.3f, tile, Grain: 0, Dv: 0.85f, RotZ: 45, Ox: x, Oy: 11.1f)); // Rauten auf der Fuge
        return l;
    }

    /// <summary>Was im Kasten wächst: bis zu drei Pflanzen nebeneinander, eine allein in der Mitte.</summary>
    private static void FlowerBoxPlants(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        var plants = items.Where(i => !i.IsEmpty).Select(i => i.Id).ToList();
        if (plants.Count == 0) return;
        ReadOnlySpan<float> at = plants.Count switch { 1 => [8], 2 => [4.6f, 11.4f], _ => [3.4f, 8, 12.6f] };
        var l = new List<ModelBox>();
        for (int i = 0; i < plants.Count; i++)
            if (PlantShape(plants[i]) is { } shape) Stand(l, shape, at[i], BoxSoil, 3.3f + (i == 1 && plants.Count == 3 ? 0.5f : 0), 7 * Spread(plants[i]), 9.5f, BlockIds.IsMushroom(plants[i]) ? 4 : 0);
        list.AddRange(WreckQuarter(l, HomeIds.Facing(block)));
    }

    // ---------------- Satteldecke und Seil ----------------

    private static IReadOnlyList<ModelBox> FoldedCloth(int cloth) =>
    [
        new ModelBox(2.5f, 0, 3.5f, 13.5f, 1.4f, 12.5f, cloth),
        new ModelBox(2.8f, 1.4f, 3.8f, 13.2f, 2.6f, 12.2f, cloth, Du: 0.31f, Dv: 0.17f),
        new ModelBox(3.1f, 2.6f, 4.1f, 12.9f, 3.5f, 9.6f, cloth, Du: 0.57f, Dv: 0.43f),
    ];

    /// <summary>Dicke eines Trageseils (Pixel).</summary>
    public static float RopeThick(int kind) => kind switch { 0 => 1, 1 => 1.8f, _ => 3 };

    /// <summary>Ein gespanntes Trageseil samt Wicklung an beiden Enden; rot, wenn <paramref name="far"/>. Punkte relativ zu <paramref name="origin"/>.</summary>
    public static void EmitRope(MeshData m, Vec3d from, Vec3d to, BlockPos origin, Func<Vec3d, (float Sky, float Block)> light, int kind, bool far = false)
    {
        int tile = far ? BlockRegistry.TileRedClay : Ck(Clutter.TileRope);
        float half = RopeThick(kind) / 32;
        double length = System.Math.Max(1e-6, (to - from).Length), knot = System.Math.Min(half * 3.2, length / 3) / length;
        EmitWire(m, from, to, origin, light, tile, half, half, System.Math.Max(4, (int)System.Math.Ceiling(length * 2)), t => Rope.Point(from, to, t));
        foreach (double start in (double[])[0, 1 - knot]) // Knoten: ein dickeres Stück an jedem Ende
            EmitWire(m, from, to, origin, light, tile, half * 1.5f, half * 1.5f, 1, t => Rope.Point(from, to, start + knot * t));
    }

    /// <summary>Aufgeschossene Rolle: Achtecke übereinander, ein Ende hängt heraus, zwei Bunde halten sie.</summary>
    private static List<ModelBox> RopeCoil(int kind)
    {
        float t = RopeThick(kind) * 0.9f + 0.4f, y = t / 2;
        var l = new List<ModelBox>();
        int turns = kind switch { 0 => 5, 1 => 3, _ => 2 };
        for (int k = 0; k < turns; k++, y += t * 0.92f)
        {
            float r = 5.2f - (k % 2) * 0.35f, twist = k * 0.13f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathF.PI / 4 + twist, b = a + MathF.PI / 4;
                Rod3(l, 8 + MathF.Cos(a) * r, y + i % 2 * 0.02f, 8 + MathF.Sin(a) * r, 8 + MathF.Cos(b) * r, y + i % 2 * 0.02f, 8 + MathF.Sin(b) * r, t, Clutter.TileRope);
            }
        }
        Rod3(l, 13.2f, t / 2, 8, 14.6f, t / 2, 12.6f, t, Clutter.TileRope);
        foreach (float x in (float[])[8 - 5.2f, 8 + 5.2f]) l.Add(new(x - t * 0.75f, 0, 7.2f, x + t * 0.75f, y - t * 0.3f, 8.8f, Ck(Clutter.TilePale)));
        return l;
    }

    // ---------------- Schilde ----------------

    /// <summary>
    /// Rundschild mit Metallreif: vorn Bretter, Leder oder Farbe. Der Reif trägt Nieten, der Buckel sitzt auf einem Kragen; das Leder ist in vier Felder genäht und
    /// mit Nägeln besetzt, das blanke Holz halten zwei Metallbänder.
    /// </summary>
    private static List<ModelBox> HomeShield(ushort id)
    {
        float[] half = ShieldOutline(ShieldSize.Round, false);
        int rows = half.Length, cols = (int)(2 * half.Max()), face = HomeShields.FaceTile(id);
        var rim = HomeShields.Rims[HomeShields.RimOf(id)].Metal;
        int plate = ToolMaterials.SurfaceTile(rim), light = ToolMaterials.EdgeTile(rim), dark = BlockRegistry.TileLogSide, leather = BlockRegistry.TileToolLeather, cord = BlockRegistry.TileToolCord;
        bool skin = HomeShields.IsLeather(id), painted = HomeShields.IsPainted(id);
        int back = skin || painted ? HomeIds.WoodTile(0) : face;
        float Cx(int i) => -cols / 2f + i + 0.5f;
        float Cy(int j) => rows / 2f - j - 0.5f;
        bool Inside(int i, int j) => i >= 0 && i < cols && j >= 0 && j < rows && MathF.Abs(Cx(i)) < half[j];
        bool Rim(int i, int j) => Inside(i, j) && !(Inside(i - 1, j) && Inside(i + 1, j) && Inside(i, j - 1) && Inside(i, j + 1));

        var l = new List<ModelBox>();
        ShieldRuns(l, cols, rows, (i, j) =>
        {
            if (!Inside(i, j)) return null;
            float x = Cx(i), y = Cy(j), d = MathF.Sqrt(x * x + y * y);
            if (Rim(i, j)) return ((i * 5 + j * 3) % 4 == 0 ? light : plate, -0.7f, 0.9f);
            if (skin) return MathF.Abs(x) < 0.6f || MathF.Abs(y) < 0.6f ? (cord, -0.5f, 0.42f) : (face, -0.5f, d > 4.9f ? 0.5f : 0.62f);
            if (!painted && MathF.Abs(MathF.Abs(y) - 3) < 0.6f) return (plate, -0.5f, 0.78f);
            return (face, -0.5f, 0.5f);
        });
        if (painted) // das Bild über die ganze Scheibe
        {
            const float zoom = 16 / 13f;
            for (int k = 0; k < l.Count; k++) if (l[k].Tile == face) l[k] = l[k] with { Zoom = zoom, Du = 0.5f, Dv = -(1 - 6.5f / 16) * zoom };
        }
        else if (!skin) // senkrechte Bretter, jedes ein anderes Stück der Kachel, dazwischen eine Fuge
        {
            l.RemoveAll(b => b.Tile == face);
            foreach (var (x0, x1, n) in new[] { (-6.5f, -4, 0), (-4, -1.4f, 1), (-1.4f, 1.4f, 2), (1.4f, 4, 3), (4, 6.5f, 4) })
                for (int j = 0; j < rows; j++)
                {
                    float w = half[j], y1 = rows / 2f - j, a = MathF.Max(x0 + 0.12f, -w), b = MathF.Min(x1 - 0.12f, w);
                    if (b - a > 0.05f && !Rim(cols / 2, j) && MathF.Abs(MathF.Abs(Cy(j)) - 3) >= 0.6f)
                        l.Add(new(MathF.Max(a, -w + 1), y1 - 1, -0.5f, MathF.Min(b, w - 1), y1, 0.5f + n % 2 * 0.08f, face, Grain: 1, Du: n * 0.23f));
                }
            l.RemoveAll(b => b.X1 - b.X0 < 0.05f);
            l.Add(new(-5.4f, -5.4f, -0.45f, 5.4f, 5.4f, 0.3f, dark));
        }
        for (int j = 1; j < rows - 1; j++) // Rückseite: quer liegende Bretter
        {
            float w = half[j] - 1;
            if (w > 0.5f) l.Add(new(-w, rows / 2f - j - 1, -0.85f, w, rows / 2f - j, -0.5f, back, Grain: 0, Dv: j / 3 * 0.2f));
        }
        for (int i = 0; i < 8; i++) // Nieten: beim Leder die Nägel im Kreis, sonst auf dem Reif
        {
            float a = i * MathF.PI / 4 + (skin ? MathF.PI / 8 : 0), r = skin ? 4.3f : 5.7f, x = MathF.Cos(a) * r, y = MathF.Sin(a) * r;
            l.Add(new(x - 0.4f, y - 0.4f, 0.5f, x + 0.4f, y + 0.4f, skin ? 1.05f : 1.3f, light));
        }
        void Dome(float r, float z0, float z1, int tile)
        {
            l.Add(new(-r, -r * 0.55f, z0, r, r * 0.55f, z1, tile));
            l.Add(new(-r * 0.55f, -r, z0, r * 0.55f, r, z1 - 0.02f, tile));
            l.Add(new(-r * 0.8f, -r * 0.8f, z0, r * 0.8f, r * 0.8f, z1 - 0.04f, tile));
        }
        Dome(2.5f, 0.5f, 1.05f, plate);
        Dome(1.8f, 1.05f, 1.8f, light);
        Dome(1.05f, 1.8f, 2.35f, plate);
        l.Add(new(-2.5f, -0.6f, -2.3f, 2.5f, 0.6f, -1.6f, dark)); // Griff und Armriemen wie bei den anderen
        l.Add(new(-2.5f, -0.6f, -1.6f, -1.6f, 0.6f, -0.85f, dark));
        l.Add(new(1.6f, -0.6f, -1.6f, 2.5f, 0.6f, -0.85f, dark));
        l.Add(new(-3, 2, -1.5f, 3, 3.2f, -0.85f, leather));
        return l;
    }
}
