using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using S = Selfcraft.Core.Content.LeisureShapes;
using T = Selfcraft.Core.Content.LeisureTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle des Pakets Leisure: Glasbecken und was hineinkommt, Schneemann, Eisfiguren, Feuerwerk.</summary>
public static partial class Models
{
    // ---------------- Glasbecken ----------------

    /// <summary>Dicke von Boden und Rahmen eines Glasbeckens (Pixel).</summary>
    public const float TankBase = 1.2f, TankBar = 1.1f;

    private static int TankFrame(int frame) => frame switch { 0 => Ls(T.Iron), 1 => Ck(Clutter.TileBrass), _ => Ck(Clutter.TileOak) };

    /// <summary>
    /// Glasbecken: Rahmenleisten nur an den Kanten der ganzen Gruppe, Scheiben an ihren Außenseiten, unten ein Boden, oben offen. Wasser, Kies und Bewohner zeichnet das
    /// Spiel (TankRenderer).
    /// </summary>
    private static void TankShape(List<ModelBox> l, int frame, int mask)
    {
        int bar = TankFrame(frame), glass = Glazing.Tile(Glazing.TileClear);
        bool Open(int side) => (mask >> side & 1) != 0;
        for (int e = 0; e < S.Edges.Length; e++)
        {
            var (a, b) = S.Edges[e];
            if (Open(a) != Open(b) || Open(a) && (mask >> e + S.EdgeShift & 1) != 0) continue; // die Scheibe läuft durch, oder innen ist alles offen
            Span<float> lo = [0, 0, 0], hi = [16, 16, 16];
            foreach (int side in (int[])[a, b])
                if ((side & 1) == 0) lo[side >> 1] = 16 - TankBar;
                else hi[side >> 1] = TankBar;
            l.Add(LsBox(lo[0], lo[1], lo[2], hi[0], hi[1], hi[2], bar) with { Grain = frame == 2 ? 3 - (a >> 1) - (b >> 1) : -1 });
        }
        if (!Open(3)) l.Add(LsBox(0, 0, 0, 16, TankBase, 16, bar));
        for (int side = 0; side < 6; side++)
        {
            if (Open(side) || side is 2 or 3) continue;
            bool x = side < 2, far = (side & 1) == 0;
            float at = far ? 15.35f : 0.35f;
            int hide = 0b11 | (x ? 0b1100 : 0b110000); // nur die beiden großen Flächen
            l.Add(x ? new(at, 0, 0, at + 0.3f, 16, 16, glass, Hide: hide) : new(0, 0, at, 16, 16, at + 0.3f, glass, Hide: hide));
        }
    }

    /// <summary>Kleine Dinge fürs Becken und die lebenden Tiere in der Hand.</summary>
    internal static IReadOnlyList<ModelBox>? LeisureThing(ushort id)
    {
        var l = new List<ModelBox>();
        int dark = Ck(Clutter.TileDark), iron = Ck(Clutter.TileIron), eye = MaterialFormParts.Tile(MaterialFormParts.Coal);
        if (LeisureIds.IsStar(id)) // Sternsatz: ein Päckchen gepresster Kugeln in buntem Papier, oben gedreht
        {
            int wrap = Ls(T.Wrap + id - LeisureIds.Star);
            LsBall(l, 8, 5, 8, 4.4f, wrap, 6);
            LsDisc(l, 8.7f, 9.9f, 1.5f, Ck(Clutter.TileRope));
            for (int i = 0; i < 4; i++) l.Add(new(7.2f, 9.6f, 7.4f, 8.8f, 13, 8.6f, wrap, RotX: 24, RotY: i * 90 + 20, Ox: 8, Oy: 9.6f, Oz: 8));
            return l;
        }
        switch (id)
        {
            case LeisureIds.Paper: // ein paar Bögen, der oberste wellt sich
                for (int i = 0; i < 4; i++) l.Add(LsTurned(8, 0.25f + i * 0.45f, 8, 5.6f, 0.16f, 7.4f, Ls(T.Paper), ry: i * 3 - 4));
                l.Add(LsTurned(12.4f, 2.2f, 8, 1.4f, 0.16f, 7.3f, Ls(T.Paper), ry: 5, rz: 20));
                return l;
            case LeisureIds.Tube: // drei Hülsen, gebunden
                foreach (var (x, y) in ((float, float)[])[(5.4f, 2.6f), (10.6f, 2.6f), (8, 7)])
                {
                    SteamRound(l, 2, 1, 15, x, y, 2.5f, Ls(T.Paper), iron);
                    SteamRound(l, 2, 0.9f, 15.1f, x, y, 1.5f, eye);
                }
                l.Add(LsTurned(8, 4.5f, 8, 5.9f, 0.3f, 0.5f, Ck(Clutter.TileRope)));
                return l;
            case LeisureIds.LiveFrog:
            {
                int skin = Ls(T.Frog), pale = Ck(Clutter.TileBone);
                l.Add(LsTurned(8, 4.6f, 7.4f, 3.4f, 2, 4.4f, skin, rx: -16));
                l.Add(LsTurned(8, 6, 11.6f, 3, 1.5f, 2.2f, skin));          // Kopf
                l.Add(LsTurned(8, 4.7f, 12, 2.7f, 0.8f, 2.1f, pale));       // Kehle
                foreach (int s in (int[])[-1, 1])
                {
                    l.Add(LsTurned(8 + s * 2, 7.9f, 11.8f, 0.95f, 0.95f, 0.95f, skin));
                    l.Add(LsTurned(8 + s * 2.6f, 8, 12.2f, 0.55f, 0.6f, 0.6f, eye));
                    l.Add(LsTurned(8 + s * 4, 3.4f, 5, 1.2f, 1.5f, 3.2f, skin, rx: 18, ry: s * 14)); // Schenkel
                    l.Add(LsTurned(8 + s * 5, 1.2f, 6, 0.8f, 0.7f, 2.9f, skin, ry: s * 32));
                    l.Add(LsTurned(8 + s * 5.9f, 0.5f, 8.8f, 1.6f, 0.35f, 1.3f, skin));
                    l.Add(LsTurned(8 + s * 3.4f, 2.4f, 10.9f, 0.7f, 2, 0.7f, skin, rz: s * 20));     // Vorderbeine
                    l.Add(LsTurned(8 + s * 4.2f, 0.45f, 11.6f, 1.1f, 0.35f, 1, skin));
                }
                return l;
            }
            case LeisureIds.LiveCrayfish:
            {
                int shell = Ls(T.Crayfish);
                l.Add(LsTurned(8, 3.2f, 9.4f, 1.9f, 1.5f, 3, shell));
                l.Add(LsTurned(8, 3.5f, 12.7f, 1.1f, 0.8f, 0.9f, shell));
                for (int i = 0; i < 4; i++) l.Add(LsTurned(8, 3 - i * 0.35f, 5.6f - i * 1.5f, 1.7f - i * 0.16f, 1.1f - i * 0.1f, 0.85f, shell, rx: 8 * i));
                for (int i = -1; i <= 1; i++) l.Add(LsTurned(8 + i * 1.4f, 1.6f, -0.5f, 0.9f, 0.25f, 1.2f, shell, ry: i * 26)); // Schwanzfächer
                foreach (int s in (int[])[-1, 1])
                {
                    for (int i = 0; i < 4; i++) l.Add(LsTurned(8 + s * 3.1f, 1.6f, 7.4f + i * 1.3f, 1.8f, 0.3f, 0.3f, shell, ry: s * (i - 1) * 10, rz: -s * 34));
                    l.Add(LsTurned(8 + s * 2.9f, 2.8f, 13.1f, 0.5f, 0.5f, 1.9f, shell, ry: s * 32));
                    l.Add(LsTurned(8 + s * 3.9f, 2.8f, 15.6f, 1, 0.75f, 1.6f, shell, ry: s * 8));    // Scheren
                    l.Add(LsTurned(8 + s * 3.2f, 2.8f, 17.3f, 0.35f, 0.5f, 1.1f, shell, ry: s * 10));
                    l.Add(LsTurned(8 + s * 4.4f, 2.8f, 17.3f, 0.35f, 0.5f, 1.1f, shell, ry: -s * 10));
                    l.Add(LsTurned(8 + s * 0.8f, 4.5f, 13, 0.3f, 0.35f, 0.3f, eye));
                    l.Add(LsTurned(8 + s * 1.5f, 4.4f, 15.6f, 0.13f, 0.13f, 2.9f, shell, rx: -14, ry: s * 16)); // Fühler
                }
                var whole = new List<ModelBox>();
                Place(whole, l, 1.2f, 0, 0.9f, 0.85f); // mit Fühlern und Schwanz nicht größer als ein Block
                return whole;
            }
            case LeisureIds.LiveCrab:
            {
                int shell = Ls(T.Crab);
                l.Add(LsTurned(8, 3, 8, 4, 1, 2.9f, shell));
                l.Add(LsTurned(8, 3.3f, 8.5f, 3.1f, 1.2f, 2.7f, shell));
                l.Add(LsTurned(8, 2, 8, 3.2f, 0.5f, 2.4f, Ck(Clutter.TileBone)));
                foreach (int s in (int[])[-1, 1])
                {
                    for (int i = 0; i < 4; i++)
                    {
                        l.Add(LsTurned(8 + s * 5.1f, 2.9f, 5.8f + i * 1.3f, 1.7f, 0.35f, 0.4f, shell, ry: s * (1.5f - i) * 14, rz: s * 24));
                        l.Add(LsTurned(8 + s * 7, 1.9f, 5.2f + i * 1.7f, 0.35f, 1.6f, 0.35f, shell, rz: s * 14));
                    }
                    l.Add(LsTurned(8 + s * 4.2f, 2.9f, 11.2f, 0.6f, 0.6f, 1.5f, shell, ry: s * 30));
                    l.Add(LsTurned(8 + s * 3.9f, 3, 13.1f, 1.3f, 1, 1.2f, shell, ry: -s * 24));
                    l.Add(LsTurned(8 + s * 3.3f, 3.3f, 14.7f, 0.4f, 0.4f, 1, shell, ry: -s * 30));
                    l.Add(LsTurned(8 + s * 1.3f, 4.6f, 10.9f, 0.3f, 0.7f, 0.3f, eye));
                }
                return l;
            }
            case LeisureIds.TankChest: // versunkene Truhe, einen Spalt offen, Gold blitzt heraus
            {
                int oak = Ck(Clutter.TileDark), gold = Ck(Clutter.TileGold);
                l.Add(LsBox(3, 0, 5, 13, 5, 12, oak));
                l.Add(LsBox(3.6f, 4.8f, 5.6f, 12.4f, 5.7f, 11.4f, gold));
                for (int i = 0; i < 5; i++) l.Add(LsTurned(4.6f + i * 1.7f, 5.8f, 8 + i % 3, 0.8f, 0.3f, 0.8f, gold, rx: 20 - i * 9, ry: i * 40));
                var lid = new List<ModelBox> { LsBox(3, 5.1f, 5, 13, 7, 12, oak), LsBox(3.1f, 7, 5.9f, 12.9f, 8.2f, 11.1f, oak) };
                foreach (float x in (float[])[4.1f, 11])
                {
                    l.Add(LsBox(x, -0.02f, 4.8f, x + 0.9f, 5.1f, 12.2f, Ck(Clutter.TileRust)));
                    lid.Add(LsBox(x, 5.1f, 4.8f, x + 0.9f, 8.4f, 12.2f, Ck(Clutter.TileRust)));
                }
                lid.Add(LsBox(7.2f, 4.3f, 11.9f, 8.8f, 6.2f, 12.5f, Ck(Clutter.TileBrass)));
                l.AddRange(lid.Select(b => b with { RotX = -34, Ox = 8, Oy = 5.1f, Oz = 5 }));
                foreach (var (x, z) in ((float, float)[])[(13.6f, 12.6f), (2.1f, 11), (11.5f, 13.6f)]) l.Add(LsTurned(x, 0.3f, z, 0.8f, 0.25f, 0.8f, gold, ry: x * 9));
                return l;
            }
            case LeisureIds.TankTower: // Ruine eines Türmchens, bemoost
            {
                int stone = Ck(Clutter.TileRubble), green = Ck(Clutter.TileGreens);
                l.Add(LsBox(2, 0, 2, 14, 1, 14, stone));
                LsRing(l, 5, 1.4f, 1, 9, 8, stone);
                LsRing(l, 5.5f, 1.9f, 9, 10.2f, 8, stone);
                for (int i = 0; i < 8; i++)
                    if (i is not (2 or 3)) l.Add(new(6.9f, 10.2f, 11.7f, 9.1f, 12.3f - i % 2 * 0.7f, 13.4f, stone, RotY: i * 45, Ox: 8, Oy: 0, Oz: 8)); // Zinnen, zwei fehlen
                l.Add(LsBox(6.4f, 1, 12.2f, 9.6f, 5.2f, 13.15f, eye)); // Tor
                l.Add(LsBox(5.7f, 1, 12.4f, 6.5f, 5.6f, 13.5f, stone));
                l.Add(LsBox(9.5f, 1, 12.4f, 10.3f, 5.6f, 13.5f, stone));
                l.Add(LsBox(5.7f, 5.1f, 12.4f, 10.3f, 6, 13.5f, stone));
                l.Add(LsTurned(13.2f, 1.3f, 3.4f, 1.5f, 1.2f, 1.3f, stone, ry: 30, rz: 18));
                l.Add(LsTurned(4.1f, 9.7f, 9.5f, 1.1f, 1.1f, 2.1f, green, ry: 12));
                l.Add(LsTurned(11.6f, 1.4f, 12.3f, 1.5f, 0.6f, 1.1f, green, ry: 30));
                return l;
            }
            case LeisureIds.TankRoot: // knorrige Wurzel
            {
                int wood = Ck(Clutter.TilePale), green = Ck(Clutter.TileGreens);
                l.Add(LsTurned(8, 3, 8, 1.8f, 3.2f, 1.8f, wood, rx: 14, rz: 20));
                l.Add(LsTurned(5.3f, 7.4f, 8.5f, 1.3f, 3, 1.3f, wood, rx: 8, rz: 34));
                l.Add(LsTurned(2.9f, 11, 9, 0.8f, 2.5f, 0.8f, wood, rz: 18));
                l.Add(LsTurned(5.6f, 11, 7.3f, 0.6f, 2.1f, 0.6f, wood, rx: -24, rz: -12));
                l.Add(LsTurned(10, 5.6f, 7, 1, 2.9f, 1, wood, rx: -18, rz: -42));
                l.Add(LsTurned(12.7f, 7.9f, 6.2f, 0.6f, 2, 0.6f, wood, rx: -10, rz: -58));
                foreach (var (x, z, turn) in ((float, float, float)[])[(11.5f, 10.5f, -40), (4, 11.5f, 48), (9, 3.9f, 96), (3.6f, 5, 140)])
                    l.Add(LsTurned(x, 1, z, 3.2f, 0.9f, 0.95f, wood, ry: turn, rz: 9));
                l.Add(LsTurned(6.9f, 5.5f, 9.4f, 1.6f, 1, 1.2f, green, rz: 28));
                l.Add(LsTurned(3.1f, 12.6f, 9, 1, 0.5f, 1, green));
                return l;
            }
            case LeisureIds.TankJar: // zerbrochene Amphore, liegt halb im Kies
            {
                int clay = Ck(Clutter.TileTerra), paint = Ck(Clutter.TilePainted);
                SteamRound(l, 0, 3, 5, 3.4f, 8, 2.3f, clay);
                SteamRound(l, 0, 5, 10, 3.6f, 8, 3.4f, paint, eye);
                SteamRound(l, 0, 10, 11.6f, 3.7f, 8, 2.6f, clay);
                SteamRound(l, 0, 11.6f, 13.6f, 3.8f, 8, 1.5f, clay);
                SteamRound(l, 0, 13.6f, 14.5f, 3.8f, 8, 2.1f, clay, eye);
                foreach (int s in (int[])[-1, 1])
                {
                    l.Add(LsTurned(11.9f, 3.8f, 8 + s * 2.9f, 1.9f, 0.4f, 0.4f, clay, ry: s * 20));
                    l.Add(LsTurned(13.6f, 3.8f, 8 + s * 2, 0.4f, 0.4f, 0.9f, clay));
                }
                l.Add(LsTurned(3.4f, 0.5f, 12.6f, 1.6f, 0.3f, 1.2f, clay, ry: 25, rz: 10));
                l.Add(LsTurned(6.6f, 0.4f, 13.4f, 0.9f, 0.3f, 1, paint, ry: -35));
                l.Add(LsTurned(1.5f, 1.2f, 6.6f, 1.1f, 0.3f, 1.6f, clay, rx: 30, ry: 60));
                return l;
            }
        }
        return null;
    }

    /// <summary>Was als Zierat in ein Glasbecken darf, aufrecht wie in der Welt: eigene Stücke, alles vom Grund der Gewässer, kleine Pflanzen, Pilze und Muscheln. Null: gehört nicht hinein.</summary>
    public static IReadOnlyList<ModelBox>? TankDecor(ushort id)
    {
        if (id is >= LeisureIds.TankChest and <= LeisureIds.TankJar) return LeisureThing(id);
        if (!BlockRegistry.Exists(id)) return null;
        if (Waterlife.Is(id)) return Waterlife.Emerges(id) ? null : WaterlifeForm(id, 1, WaterlifeEnd.Free);
        if (FloraIds.IsShell(id)) return ItemForm(id) ?? Block(id);
        bool plant = id == BlockIds.Fern || JoineryIds.IsNewFern(id) || id is BlockIds.BigLeaf or BlockIds.Bromeliad or BlockIds.BarrelCactus or (>= BlockIds.Flower0 and < BlockIds.Flower0 + BlockIds.FlowerKinds)
            || WildFlowers.Of(id) is not null || BlockIds.IsMushroom(id);
        return plant ? PlantShape(id) : null;
    }

    /// <summary>Ein Zierstück auf seinen Platz gestellt: höchstens so breit und hoch, Fuß auf <paramref name="y"/> (Pixel).</summary>
    public static IReadOnlyList<ModelBox> TankDecorAt(ushort id, float x, float y, float z, float wide, float high)
    {
        var l = new List<ModelBox>();
        if (TankDecor(id) is { } form) Stand(l, form, x, y, z, wide, high);
        return SeparateThin(l);
    }

    // ---------------- Schneemann ----------------

    private const int SnowLayers = 9;

    public static float BallRadius(int size) => Snowmen.Radius(size);

    /// <summary>Eine gerollte Kugel; sie zeichnet das Spiel (SnowmanRenderer), weil sie von Feld zu Feld rollt.</summary>
    public static IReadOnlyList<ModelBox> LeisureBall(ushort id) => LeisureBlock(id)!;

    /// <summary>
    /// Der Schneemann gehört dem Spiel (SnowmanRenderer), denn er schmilzt und trägt Fremdes. Als Block steht hier sein Rumpf für Umriss, Karte und Aufprall; der Mesher
    /// lässt ihn aus (<see cref="RenderKind.Rotor"/>).
    /// </summary>
    private static IReadOnlyList<ModelBox> SnowmanStandIn(bool top)
    {
        var l = new List<ModelBox>();
        foreach (var b in SnowmanShape(SnowmanLook.Plain with { Nose = false, Coal = 0, Arms = 0 }))
        {
            var part = top ? b with { Y0 = MathF.Max(0, b.Y0 - 16), Y1 = b.Y1 - 16, Oy = b.Oy - 16 } : b with { Y1 = MathF.Min(16, b.Y1) };
            if (part.Y1 - part.Y0 > 0.05f) l.Add(part);
        }
        return l;
    }

    /// <summary>Der ganze Schneemann ohne Hut und ohne das Ding im Arm; vorn ist +Z, die Füße stehen auf y = 0.</summary>
    public static IReadOnlyList<ModelBox> SnowmanShape(SnowmanLook look)
    {
        var l = new List<ModelBox>();
        var balls = Snowmen.Stack(look);
        int snow = Ls(T.Snow), coal = MaterialFormParts.Tile(MaterialFormParts.Coal), stick = Ck(Clutter.TileDark);
        float melt = (float)look.Melt;
        for (int i = 0; i < balls.Length; i++) LsBall(l, 8 + (i - 1) * melt * 0.7f, balls[i].Y, 8, balls[i].R, snow, SnowLayers);
        if (balls.Length == 0) return l;
        // Schneerest am Fuß: je wärmer, desto breiter
        float foot = balls[0].R * 0.9f + melt * 3.4f;
        LsDisc(l, 0, 0.6f + (1 - melt) * 0.5f, MathF.Min(foot, 7.9f), snow);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 1.3f + 0.5f;
            l.Add(LsTurned(8 + MathF.Cos(a) * foot * 0.86f, 0.5f, 8 + MathF.Sin(a) * foot * 0.86f, 1.2f, 0.7f, 1.1f, snow, ry: i * 31));
        }
        if (balls.Length < 3) return l;
        var (hy, hr) = balls[2];
        var (my, mr) = balls[1];
        var (ly, lr) = balls[0];
        float hx = 8 + melt * 0.7f, mx = 8;
        float Front(float r, float dy) => 8 + MathF.Max(LsBallFront(r, dy - 0.25f, SnowLayers), LsBallFront(r, dy + 0.25f, SnowLayers));
        void Coal(float x, float y, float z, float size, float turn) // ein Brocken, halb eingedrückt
        {
            l.Add(LsTurned(x, y, z, size, size * 0.92f, size * 0.8f, coal, rz: turn));
            l.Add(LsTurned(x, y, z + size * 0.25f, size * 0.72f, size * 0.7f, size * 0.8f, coal, rx: 12, rz: turn + 45));
        }
        if (look.Coal > 0)
            foreach (int s in (int[])[-1, 1]) Coal(hx + s * hr * 0.33f, hy + hr * 0.26f, Front(hr, hr * 0.26f) - 0.1f, 0.28f + hr * 0.055f, s * 8);
        if (look.Coal > 1)
            for (int i = -2; i <= 2; i++) // Mund: fünf Stückchen im Bogen
                Coal(hx + i * hr * 0.17f, hy - hr * (0.48f - i * i * 0.05f), Front(hr, -hr * (0.48f - i * i * 0.05f)) - 0.05f - MathF.Abs(i) * 0.1f, 0.25f, i * 25);
        if (look.Coal > 2)
        {
            Coal(mx, my + mr * 0.42f, Front(mr, mr * 0.42f) - 0.1f, 0.5f, 30);
            Coal(mx, my - mr * 0.2f, Front(mr, -mr * 0.2f) - 0.1f, 0.5f, 10);
            Coal(8 - melt * 0.7f, ly + lr * 0.35f, Front(lr, lr * 0.35f) - 0.1f, 0.55f, 50);
        }
        if (look.Nose) // Möhre, mit jeder Lage dünner; im Warmen hängt sie
        {
            int carrot = FoodParts.Tile(FoodParts.Carrot);
            float droop = 8 + melt * 46, z = Front(hr, 0) - 0.5f;
            for (int i = 0; i < 4; i++)
                l.Add(new(hx - 0.62f + i * 0.14f, hy - 0.62f + i * 0.14f, z + i * 1.05f, hx + 0.62f - i * 0.14f, hy + 0.62f - i * 0.14f, z + i * 1.05f + 1.15f, carrot,
                    RotX: droop, Ox: hx, Oy: hy, Oz: z));
        }
        for (int k = 0; k < look.Arms; k++) // Arme: ein Ast mit drei Zweigen
        {
            int s = k == 0 ? 1 : -1;
            float lift = 30 - melt * 62, ax = mx + s * mr * 0.86f, ay = my + mr * 0.25f;
            ModelBox Twig(float at, float length, float thick, float turn) // wächst am Ast in der Entfernung at heraus
            {
                float a = lift * MathF.PI / 180, x = ax + s * MathF.Cos(a) * at, y = ay + MathF.Sin(a) * at;
                return new(s > 0 ? x - thick : x - length, y - thick, 8 - thick, s > 0 ? x + length : x + thick, y + thick, 8 + thick, stick, RotZ: s * (lift + turn), Ox: x, Oy: y, Oz: 8, Grain: 0);
            }
            l.Add(Twig(-1.2f, 5, 0.4f, 0));
            l.Add(Twig(3.6f, 3.2f, 0.32f, 5));
            l.Add(Twig(6.4f, 2.3f, 0.22f, 28));
            l.Add(Twig(6.1f, 2.5f, 0.2f, -22));
            l.Add(Twig(3.1f, 2.4f, 0.22f, 42));
            l.Add(Twig(4.6f, 1.7f, 0.18f, -38));
        }
        if (look.Scarf != 0 && Wardrobe.Info(look.Scarf) is { } garb)
        {
            int one = Wardrobe.Tile(garb.Main), two = Wardrobe.Tile(garb.Second);
            float y = hy - hr * 0.82f, r = hr * 0.84f;
            for (int i = 0; i < 10; i++) // rund um den Hals, abwechselnd gestreift
            {
                float half = r * 0.36f;
                l.Add(new(hx - half, y - 0.85f, 8 + r - 0.5f, hx + half, y + 0.75f, 8 + r + 0.75f, i % 2 == 0 ? one : two, RotY: i * 36, Ox: hx, Oy: y, Oz: 8));
            }
            float fx = hx + r * 0.55f, fz = 8 + MathF.Max(r * 0.9f, mr * 0.72f);
            l.Add(LsTurned(fx, y - 0.2f, fz + 0.3f, 1, 1, 0.8f, one, rz: 12)); // Knoten
            for (int i = 0; i < 4; i++) // zwei Enden, geringelt, unten Fransen
            {
                l.Add(LsTurned(fx + 0.5f + i * 0.14f, y - 1.6f - i * 1.15f, fz + 0.65f + i * 0.1f, 0.85f, 0.62f, 0.25f, i % 2 == 0 ? two : one, rx: -8, rz: 6));
                if (i < 3) l.Add(LsTurned(fx - 0.9f - i * 0.1f, y - 1.5f - i * 1.1f, fz + 0.5f, 0.75f, 0.58f, 0.22f, i % 2 == 0 ? one : two, rx: -5, rz: -9));
            }
            for (int i = -1; i <= 1; i++) l.Add(LsTurned(fx + 0.98f + i * 0.5f, y - 5.9f, fz + 1, 0.12f, 0.5f, 0.12f, two));
        }
        return SeparateThin(l);
    }

    /// <summary>Hut auf dem Kopf: die Form des Dings, auf die Breite des Kopfs gebracht; dazu schief, wenn er taut. Null ohne Hut.</summary>
    public static IReadOnlyList<ModelBox>? SnowmanHat(SnowmanLook look)
    {
        var balls = Snowmen.Stack(look);
        if (balls.Length < 3 || look.Hat == 0 || ItemForm(look.Hat) is not { } form) return null;
        float x0 = 99, x1 = -99, y0 = 99, z0 = 99, z1 = -99;
        foreach (var b in form)
        {
            (x0, x1) = (MathF.Min(x0, b.X0), MathF.Max(x1, b.X1));
            (z0, z1) = (MathF.Min(z0, b.Z0), MathF.Max(z1, b.Z1));
            y0 = MathF.Min(y0, b.Y0);
        }
        var (hy, hr) = balls[2];
        bool brim = Wardrobe.Info(look.Hat) is { Cut: GarbCut.BroadHat or GarbCut.PointedHat };
        float scale = hr * (brim ? 3.1f : 2.16f) / MathF.Max(x1 - x0, z1 - z0), tilt = 5 + (float)look.Melt * 24, high = (form.Max(b => b.Y1) - y0) * scale;
        float at = MathF.Max(hy + hr * (brim ? 0.5f : 0.12f), hy + hr * (brim ? 1.5f : 1.32f) - high); // flache Hüte und Reifen sitzen oben auf
        // der Kopf endet dort, wo er so schmal ist wie der Hut innen, sonst steckte die Krone im Schnee; Helme und Hauben gehen darüber, nur ihre Wölbung zählt
        float middle = y0 + (form.Max(b => b.Y1) - y0) * 0.6f, crown = form.Where(b => b.Y0 <= middle && b.Y1 >= middle).Select(b => MathF.Max(MathF.Abs(b.X0 - (x0 + x1) / 2), MathF.Abs(b.X1 - (x0 + x1) / 2))).DefaultIfEmpty(9).Max() * scale;
        if (crown < hr) at = MathF.Max(at, hy + MathF.Sqrt(hr * hr - crown * crown) * 0.92f - (brim ? 0 : (middle - y0) * scale * 0.64f));
        if (Wardrobe.Info(look.Hat) is { Cut: GarbCut.Cowl }) // die Gugel umschließt den Kopf, ihr Kragen liegt auf den Schultern
        {
            scale *= hr * 1.2f / crown;
            at = hy + hr * 1.3f - (form.Max(b => b.Y1) - y0) * scale;
        }
        var l = new List<ModelBox>();
        Place(l, form, 8 + (float)look.Melt * 0.7f - (x0 + x1) / 2 * scale, at - y0 * scale, 8 - (z0 + z1) / 2 * scale, scale);
        return [.. l.Select(b => Moved(b, 0, 0, tilt, 8, hy, 8))];
    }

    /// <summary>Wo die rechte Hand ist (Pixel), für das Ding im Arm.</summary>
    public static (float X, float Y, float Z)? SnowmanHand(SnowmanLook look)
    {
        var balls = Snowmen.Stack(look);
        if (balls.Length < 3 || look.Arms == 0) return null;
        var (my, mr) = balls[1];
        float a = (30 - (float)look.Melt * 62) * MathF.PI / 180;
        return (8 + mr * 0.86f + MathF.Cos(a) * 5.4f, my + mr * 0.25f + MathF.Sin(a) * 5.4f, 8);
    }

    // ---------------- Eisfiguren ----------------

    /// <summary>Eisfigur auf ihrem Sockel; je Stufe sackt sie zusammen, und die Lache wird größer.</summary>
    private static void IceFigure(List<ModelBox> l, IceShape shape, int stage)
    {
        int ice = Ls(T.Ice);
        var f = new List<ModelBox>();
        void B(float cx, float cy, float cz, float hx, float hy, float hz, float rx = 0, float ry = 0, float rz = 0) => f.Add(LsTurned(cx, cy, cz, hx, hy, hz, ice, rx, ry, rz));
        switch (shape)
        {
            case IceShape.Swan: // schwimmt nach vorn, der Hals im Bogen, die Flügel halb gehoben
                B(8, 4.8f, 7.4f, 3.2f, 1.9f, 4.6f);
                B(8, 5.4f, 2.4f, 1.9f, 1.2f, 1.7f, rx: 28);
                B(8, 6.2f, 0.9f, 1, 0.6f, 1.2f, rx: 40);
                B(8, 5.4f, 11.6f, 2.2f, 1.6f, 1.3f, rx: -20);
                B(8, 7.6f, 13, 1.1f, 1.9f, 1.1f, rx: 16);
                B(8, 10.4f, 12.8f, 0.9f, 1.8f, 0.9f, rx: -14);
                B(8, 12.7f, 13.2f, 0.8f, 1.1f, 0.9f, rx: 20);
                B(8, 13.6f, 14.3f, 0.95f, 0.85f, 1.2f, rx: 8);
                B(8, 13.1f, 15.6f, 0.45f, 0.35f, 0.9f, rx: 16);
                foreach (int s in (int[])[-1, 1])
                    for (int i = 0; i < 5; i++) B(8 + s * (3.2f + i * 0.28f), 6.6f + i * 0.55f, 8.6f - i * 1.35f, 0.42f, 2 - i * 0.12f, 1.35f, rx: -18 - i * 7, rz: -s * 14);
                break;
            case IceShape.Bear: // steht aufrecht, die Tatzen vor der Brust
                B(8, 5.6f, 7.6f, 3.3f, 3.6f, 2.8f);
                B(8, 9.6f, 7.8f, 2.9f, 1.9f, 2.5f);
                B(8, 12.8f, 8.3f, 2.1f, 1.8f, 1.9f);
                B(8, 12.2f, 10.6f, 1, 0.9f, 1.1f);
                foreach (int s in (int[])[-1, 1])
                {
                    B(8 + s * 1.7f, 14.7f, 7.9f, 0.7f, 0.7f, 0.45f);
                    B(8 + s * 2.3f, 3, 8.4f, 1.6f, 1.7f, 2.2f);
                    B(8 + s * 2.4f, 2.1f, 10.7f, 1.3f, 0.8f, 1.5f);
                    B(8 + s * 3.4f, 9, 9.3f, 0.95f, 0.95f, 2.3f, rx: 26, ry: -s * 22);
                }
                break;
            case IceShape.Fish: // springt aus einer Welle
            {
                // der Leib folgt einem Bogen: hinten steil aus der Welle, vorn taucht der Kopf schon wieder ab
                float z = 3.9f, y = 4.6f;
                float[] tall1 = [0.75f, 1.05f, 1.55f, 1.95f, 2.1f, 1.95f, 1.6f, 1.05f];
                for (int i = 0; i < tall1.Length; i++)
                {
                    float turn = 74 - i * 13.5f, a = turn * MathF.PI / 180, step = 1.5f;
                    z += MathF.Cos(a) * step / 2;
                    y += MathF.Sin(a) * step / 2;
                    B(8, y, z, 0.35f + tall1[i] * 0.5f, tall1[i], step * 0.62f, rx: -turn);
                    B(8, y, z, 0.15f + tall1[i] * 0.62f, tall1[i] * 0.6f, step * 0.58f, rx: -turn);
                    void Fin(float off, float back, float hx, float hy, float hz, float tip, float side = 0) => // off: quer zum Leib nach oben, back: nach hinten
                        B(8 + side, y + MathF.Cos(a) * off - MathF.Sin(a) * back, z - MathF.Sin(a) * off - MathF.Cos(a) * back, hx, hy, hz, rx: -turn + tip, rz: side * 16);
                    if (i == 0)
                    {
                        Fin(1.1f, 1.5f, 0.3f, 0.55f, 1.5f, 38); // Schwanzflosse
                        Fin(-1.1f, 1.5f, 0.3f, 0.55f, 1.5f, -38);
                    }
                    if (i is 3 or 4 or 5) Fin(tall1[i] + 0.5f, 0.3f, 0.28f, 0.95f - (i - 3) * 0.2f, 0.75f, 24); // Rückenflosse
                    if (i == 2) Fin(-tall1[i] - 0.4f, 0.4f, 0.28f, 0.7f, 0.6f, -24);
                    if (i == 5) foreach (int s in (int[])[-1, 1]) Fin(-0.7f, 0.5f, 0.3f, 0.5f, 1.25f, -30, s * 1.75f);
                    if (i == 6) foreach (int s in (int[])[-1, 1]) Fin(0.5f, 0, 0.25f, 0.32f, 0.32f, 45, s * 1.15f); // Auge
                    if (i == 7) { Fin(0.45f, -0.95f, 0.7f, 0.35f, 0.6f, -6); Fin(-0.4f, -0.8f, 0.6f, 0.3f, 0.6f, 16); } // offenes Maul
                    z += MathF.Cos(a) * step / 2;
                    y += MathF.Sin(a) * step / 2;
                }
                for (int i = 0; i < 7; i++) // die Welle bricht ringsum
                {
                    float a = i * 51.4f, rad = a * MathF.PI / 180, r = 2.5f, h = 1.3f + i * 3 % 4 * 0.5f;
                    B(8 + MathF.Sin(rad) * r, 2 + h * 0.5f, 5 + MathF.Cos(rad) * r, 1.15f, h, 0.55f, rx: 14, ry: a);
                    B(8 + MathF.Sin(rad) * (r + 0.75f), 1.9f + h * 1.35f, 5 + MathF.Cos(rad) * (r + 0.75f), 0.8f, 0.4f, 0.75f, rx: 30, ry: a);
                }
            }
                break;
            default: // Kristallspitze aus sechs Zacken
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 60, r = i == 6 ? 0 : 2.7f, h = i == 6 ? 7 : 3.4f + i * 37 % 4 * 0.8f, tilt = i == 6 ? 0 : 13;
                    float x = 8 + MathF.Sin(a * MathF.PI / 180) * r, z = 8 + MathF.Cos(a * MathF.PI / 180) * r, w = i == 6 ? 1.5f : 1.05f;
                    f.Add(new(x - w, 1.4f, z - w, x + w, 1.4f + h * 1.5f, z + w, ice, RotX: tilt, RotY: a, Ox: x, Oy: 1.4f, Oz: z));
                    f.Add(new(x - w * 0.6f, 1.4f + h * 1.5f, z - w * 0.6f, x + w * 0.6f, 1.4f + h * 1.85f, z + w * 0.6f, ice, RotX: tilt, RotY: a, Ox: x, Oy: 1.4f, Oz: z));
                }
                break;
        }
        float tall = stage == 0 ? 1 : stage == 1 ? 0.74f : 0.42f, wide = stage == 0 ? 1 : stage == 1 ? 0.95f : 0.84f;
        l.Add(LsBox(2.6f, 0, 2.6f, 13.4f, 1.6f - stage * 0.35f, 13.4f, ice));
        if (stage == 0) l.Add(LsBox(3.3f, 1.6f, 3.3f, 12.7f, 2.2f, 12.7f, ice));
        foreach (var b in f) // eine schmelzende Figur wird kleiner und runder: Die feinen Teile verschwinden zuerst
        {
            if (stage > 0 && MathF.Min(b.X1 - b.X0, MathF.Min(b.Y1 - b.Y0, b.Z1 - b.Z0)) < stage * 0.85f) continue;
            float Flat(float v) => 8 + (v - 8) * wide;
            l.Add(b with { X0 = Flat(b.X0), X1 = Flat(b.X1), Ox = Flat(b.Ox), Z0 = Flat(b.Z0), Z1 = Flat(b.Z1), Oz = Flat(b.Oz), Y0 = b.Y0 * tall, Y1 = b.Y1 * tall, Oy = b.Oy * tall });
        }
        for (int i = 0; i < stage * 4; i++) // Schmelzwasser, angefroren
            l.Add(LsTurned(8 + MathF.Cos(i * 1.9f) * (5.3f + stage * 0.6f), 0.2f, 8 + MathF.Sin(i * 1.9f) * (5.3f + stage * 0.6f), 1.6f, 0.2f + i % 2 * 0.06f, 1.2f, ice, ry: i * 47));
    }

    // ---------------- Feuerwerk ----------------

    private static void FireworkShape(List<ModelBox> l, ushort id)
    {
        int cord = Ls(T.Cord), stick = Ck(Clutter.TilePale), paper = Ls(T.Paper);
        void Fuse(float x, float y, float z, float long1)
        {
            l.Add(LsTurned(x, y + long1 / 2, z, 0.22f, long1 / 2 + 0.2f, 0.22f, cord, rz: 16));
            l.Add(LsTurned(x - long1 * 0.36f, y + long1 * 1.15f, z, 0.2f, long1 * 0.3f, 0.2f, cord, rz: 52));
        }
        if (LeisureIds.IsRocket(id))
        {
            int wrap = Ls(T.Wrap + LeisureIds.ColorOf(id)), other = Ls(T.Wrap + (LeisureIds.ColorOf(id) + 3) % LeisureIds.Colors);
            l.Add(LsBox(7.6f, 0, 7.6f, 8.4f, 11.6f, 8.4f, stick)); // Leitstab
            float cx = 8, cz = 9.9f;
            void Tube(float y0, float y1, float r, int tile, float x = 8, float z = 9.9f) => SteamRound(l, 1, y0, y1, x, z, r, tile, top: paper);
            void Tip(float y, float r, int tile, float x = 8, float z = 9.9f)
            {
                for (int i = 0; i < 4; i++) SteamRound(l, 1, y + i * r * 0.5f, y + (i + 1) * r * 0.5f, x, z, r * (1.05f - i * 0.27f), tile);
            }
            switch (LeisureIds.ShapeOf(id))
            {
                case BurstShape.Ball:
                    Tube(4.5f, 11, 1.7f, wrap);
                    LsBall(l, cx, 12.6f, cz, 2.3f, wrap, 6);
                    break;
                case BurstShape.Ring:
                    Tube(4.5f, 12, 1.7f, wrap);
                    LsRing(l, 2.9f, 0.7f, 8.6f, 9.6f, 8, other, cx, cz);
                    Tip(12, 1.8f, other);
                    break;
                case BurstShape.Palm: // Leitflossen
                    Tube(4, 12, 1.6f, wrap);
                    for (int i = 0; i < 3; i++) l.Add(new(cx - 0.2f, 3.4f, cz + 1.2f, cx + 0.2f, 7, cz + 3.1f, Ls(T.Wrap + 3), RotY: i * 120 + 60, Ox: cx, Oy: 0, Oz: cz));
                    Tip(12, 1.7f, Ls(T.Wrap + 3));
                    break;
                case BurstShape.Willow: // lang und dick, oben stumpf
                    Tube(3.4f, 13.4f, 2.05f, wrap);
                    Tube(13.4f, 14, 1.5f, paper);
                    Tube(7.8f, 8.6f, 2.2f, cord);
                    break;
                case BurstShape.Double:
                    Tube(4.6f, 12, 1.35f, wrap, cx - 1.45f);
                    Tube(4.6f, 12, 1.35f, other, cx + 1.45f);
                    Tip(12, 1.4f, wrap, cx - 1.45f);
                    Tip(12, 1.4f, other, cx + 1.45f);
                    l.Add(LsBox(cx - 2.9f, 7.6f, cz - 0.9f, cx + 2.9f, 8.3f, cz + 1.5f, cord));
                    break;
                default: // Knister: kleine Körner rundum
                    Tube(4.5f, 12.4f, 1.6f, wrap);
                    for (int i = 0; i < 9; i++) l.Add(new(cx - 0.4f, 5.4f + i * 0.78f, cz + 1.4f, cx + 0.4f, 6.2f + i * 0.78f, cz + 2, other, RotY: i * 80, Ox: cx, Oy: 0, Oz: cz));
                    Tip(12.4f, 1.7f, wrap);
                    break;
            }
            foreach (float y in (float[])[5.4f, 9.9f]) l.Add(LsBox(7.3f, y, 7.3f, 8.7f, y + 0.5f, 9.2f, Ck(Clutter.TileRope))); // am Stab festgebunden
            l.Add(LsTurned(cx + 0.9f, 3.4f, cz + 0.6f, 0.22f, 1.3f, 0.22f, cord, rz: -24));
            return;
        }
        if (LeisureIds.IsFount(id)) // Vulkan: ein spitzer Kegel auf einer Scheibe
        {
            int wrap = Ls(T.Wrap + LeisureIds.ColorOf(id));
            LsDisc(l, 0, 0.8f, 5.2f, Ck(Clutter.TileDark));
            for (int i = 0; i < 7; i++) LsDisc(l, 0.8f + i * 1.3f, 2.1f + i * 1.3f, 4.3f - i * 0.45f, wrap, paper);
            LsDisc(l, 9.9f, 10.6f, 1.1f, paper, Ck(Clutter.TileAsh));
            Fuse(8, 10.4f, 8, 2.2f);
            return;
        }
        if (LeisureIds.IsCandle(id)) // römisches Licht: langes Rohr in einem Sandhäufchen
        {
            int wrap = Ls(T.Wrap + LeisureIds.ColorOf(id));
            LsDisc(l, 0, 0.7f, 3.6f, Ck(Clutter.TileStraw));
            LsDisc(l, 0.7f, 1.5f, 2.5f, Ck(Clutter.TileStraw));
            LsDisc(l, 0.3f, 13.6f, 1.55f, wrap);
            LsDisc(l, 13, 14, 1.8f, paper, Ck(Clutter.TileAsh));
            LsDisc(l, 3.4f, 4.1f, 1.75f, cord);
            Fuse(8, 13.8f, 8, 1.9f);
            return;
        }
        if (LeisureIds.IsWheel(id))
        {
            WheelBoard(l);
            if (id < LeisureIds.WheelLit) l.AddRange(FireWheel());
            return;
        }
        if (id == LeisureIds.Banger) // drei Kracher, die Schnüre zusammengedreht
        {
            foreach (var (x, z, h, c) in ((float, float, float, int)[])[(6.4f, 7, 5.6f, 0), (9.5f, 7.3f, 5.2f, 7), (7.9f, 9.8f, 5.9f, 0)])
            {
                SteamRound(l, 1, 0, h, x, z, 1.35f, Ls(T.Wrap + c), top: paper);
                l.Add(LsTurned(x + (8 - x) * 0.4f, h + 0.9f, z + (8 - z) * 0.4f, 0.2f, 1.1f, 0.2f, cord, rx: (8 - z) * 15, rz: (x - 8) * 15));
            }
            Fuse(8, 7, 8, 1.9f);
            return;
        }
        if (id == LeisureIds.Battery) // Kasten mit 25 Rohren
        {
            int box = Ck(Clutter.TileDark);
            l.Add(LsBox(2, 0, 2, 14, 7.6f, 14, box));
            l.Add(LsBox(1.7f, 1, 1.7f, 14.3f, 2, 14.3f, Ck(Clutter.TilePale)));
            l.Add(LsBox(1.7f, 5.9f, 1.7f, 14.3f, 6.9f, 14.3f, Ck(Clutter.TilePale)));
            l.Add(LsBox(4.4f, 2.4f, 13.9f, 11.6f, 5.5f, 14.2f, Ls(T.Wrap + 7)));
            for (int i = 0; i < 25; i++)
            {
                float x = 3.6f + i % 5 * 2.2f, z = 3.6f + i / 5 * 2.2f;
                SteamRound(l, 1, 7.4f, 8.6f + (i * 7 % 3) * 0.12f, x, z, 0.98f, Ls(T.Wrap + i * 5 % LeisureIds.Colors), top: Ck(Clutter.TileAsh));
            }
            l.Add(LsTurned(13.9f, 8.4f, 8, 0.22f, 1.3f, 0.22f, cord, rz: -30));
        }
    }

    /// <summary>Feuerrad, hinten: Brett an der Wand mit Nabe.</summary>
    private static void WheelBoard(List<ModelBox> l)
    {
        int wood = Ck(Clutter.TilePale), iron = Ck(Clutter.TileIron);
        l.Add(LsBox(6.7f, 0.6f, 0, 9.3f, 15.4f, 1, wood));
        l.Add(LsBox(4.2f, 6.9f, 0, 11.8f, 9.1f, 0.9f, wood));
        SteamRound(l, 2, 0.9f, 4.2f, 8, 8, 0.6f, iron);
        foreach (float y in (float[])[1.6f, 13.6f]) SteamRound(l, 2, 0.8f, 1.3f, 8, y, 0.5f, iron);
    }

    /// <summary>Das Rad selbst, um die Nabe (8, 8) vor der Wand; beim Brennen dreht es das Spiel.</summary>
    public static IReadOnlyList<ModelBox> FireWheel()
    {
        var l = new List<ModelBox>();
        int wood = Ck(Clutter.TileOak);
        for (int i = 0; i < 2; i++) l.Add(new(2.2f, 7.5f, 2.1f, 13.8f, 8.5f, 2.9f, wood, RotZ: i * 90 + 45, Ox: 8, Oy: 8, Oz: 2.5f, Grain: 0));
        for (int i = 0; i < 4; i++) // vier Treibhülsen, jede bläst gegen die Drehrichtung
        {
            var tube = new List<ModelBox>();
            SteamRound(tube, 0, 5.3f, 10.7f, 13.6f, 2.9f, 1.05f, Ls(T.Wrap + i * 3 % LeisureIds.Colors), Ck(Clutter.TileAsh));
            l.AddRange(tube.Select(b => Moved(b, 0, 0, i * 90 + 45, 8, 8, 2.5f)));
        }
        SteamRound(l, 2, 1.9f, 4.4f, 8, 8, 1.2f, Ck(Clutter.TileBrass));
        for (int i = 0; i < 8; i++) l.Add(new(7.8f, 12.1f, 2.6f, 8.2f, 12.5f, 3, Ls(T.Cord), RotZ: i * 45, Ox: 8, Oy: 8, Oz: 2.5f));
        return SeparateThin(l);
    }

    /// <summary>Zündschnur am Boden: zur Mitte und hinaus zu jedem Nachbarn, den sie erreicht; glimmt sie, ist sie schon halb Asche.</summary>
    private static void CordShape(List<ModelBox> l, int mask, bool lit)
    {
        int tile = lit ? Ck(Clutter.TileAsh) : Ls(T.Cord);
        int sides = mask & S.Around;
        if (sides == 0) sides = S.East | S.West;
        foreach (var (bit, turn) in ((int, int)[])[(S.East, 0), (S.North, 1), (S.West, 2), (S.South, 3)])
        {
            if ((sides & bit) == 0) continue;
            // leicht geschlängelt: drei Stücke
            var part = new List<ModelBox>
            {
                LsTurned(9.4f, 0.45f, 8 + 0.25f, 1.7f, 0.42f, 0.42f, tile, ry: -10), LsTurned(12.1f, 0.45f, 8.2f, 1.5f, 0.42f, 0.42f, tile, ry: 12), LsTurned(14.7f, 0.45f, 7.95f, 1.5f, 0.42f, 0.42f, tile, ry: -4),
            };
            l.AddRange(WreckQuarter(part, 4 - turn & 3));
        }
        l.Add(LsTurned(8, 0.5f, 8, 0.6f, 0.45f, 0.6f, tile, ry: 20));
    }

    private static void CordCoil(List<ModelBox> l)
    {
        int tile = Ls(T.Cord);
        for (int k = 0; k < 3; k++) LsRing(l, 5.4f - k * 0.35f, 0.9f, k * 0.95f, k * 0.95f + 0.9f, 10, tile);
        l.Add(LsTurned(13, 1.9f, 11, 0.42f, 0.42f, 2.2f, tile, rx: 20, ry: 30));
    }
}
