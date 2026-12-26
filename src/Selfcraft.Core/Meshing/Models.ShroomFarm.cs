using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Körper der Pilzzucht: Brut und ihr Steintopf, Strohbeet, Pilzkasten und was in den Kerben des Stamms steckt.</summary>
public static partial class Models
{
    private static int Sf(int k) => ShroomTiles.Tile(k);

    /// <summary>Die Gegenstände der Zucht in der Hand, im Fach und am Boden (<see cref="ItemForm"/>).</summary>
    private static List<ModelBox>? BuildShroomFarm(ushort id) => id switch
    {
        ItemIds.Spawn => MfFit(SpawnLump(), 9.5f),
        _ when GrowBags.Is(id) => GrowBagBody(new ItemStack(id, 1)),
        _ => null,
    };

    // ---------------- Zuchtsack ----------------

    /// <summary>So hoch ist der Sack samt dem zugebundenen Ende (Pixel); in der Hand und im Fach liegt seine Mitte in der des Blocks.</summary>
    private const float BagHigh = 9.2f;

    /// <summary>
    /// Wo die Pilze aus dem Sack brechen: Stelle, Neigung nach vorn und zur Seite. Erst vorn, dann an den Seiten, zuletzt oben. Zwei Schlitze liegen mindestens <see cref="BagRoom"/> × 2
    /// auseinander, damit sich die Hüte nicht durchdringen.
    /// </summary>
    private static readonly (float X, float Y, float Z, float Fore, float Side)[] BagSlits =
    [
        (6.4f, 3.9f, 10.3f, 44, 0), (9.6f, 1.5f, 10.3f, 48, 0), (6.5f, 0.9f, 10.3f, 48, 0), (9.5f, 4.5f, 10.2f, 42, 0), (11.0f, 2.6f, 7.4f, 0, -46), (5.0f, 2.2f, 7.4f, 0, 46),
        (7.7f, 6.1f, 9.2f, 30, 0), (11.0f, 4.9f, 8.4f, 0, -40),
    ];

    /// <summary>So groß darf ein Hut am Sack sein (halber Durchmesser), und so weit darf ein Pilz reichen, ehe er im Regal den Nachbarsack oder das Brett darüber berührt (Pixel).</summary>
    private const float BagRoom = 1.45f, BagAside = 4.7f, BagAhead = 15.6f, BagAbove = 11.5f;

    /// <summary>
    /// Ein Zuchtsack: ein praller Beutel aus Folie, durch die man die Füllung und später das Geflecht sieht. Frisch gefüllt steht er offen, danach ist er oben zusammengerafft und
    /// zugebunden. Steht ein Schub, brechen die Pilze durch Schlitze.
    /// </summary>
    private static List<ModelBox> GrowBagBody(ItemStack bag)
    {
        const float up = 8 - BagHigh / 2;
        bool straw = GrowBags.IsStraw(bag.Id), raw = GrowBags.IsRaw(bag.Id);
        int wall = Sf(ShroomTiles.Bag(straw, GrowBags.WebOf(bag))), film = Sf(ShroomTiles.Film), cord = Shelves.Tile(Shelves.TileCord);
        var list = new List<ModelBox>
        {
            new(5.2f, up, 5.8f, 10.8f, up + 5.3f, 10.2f, wall),
            new(4.9f, up + 0.6f, 6.3f, 11.1f, up + 4.6f, 9.7f, wall, Du: 3, Dv: 1),
            new(5.8f, up + 0.4f, 5.45f, 10.2f, up + 4.8f, 10.55f, wall, Du: 5, Dv: 4),
            new(5.7f, up + 5.3f, 6.2f, 10.3f, up + 5.9f, 9.8f, wall, Du: 7, Dv: 2),
        };
        if (raw) // offen: Der Rand der Folie steht hoch, darin liegt die Füllung
        {
            foreach (var (x0, z0, x1, z1, tilt, side, high) in new[]
                     { (5.5f, 6.1f, 10.5f, 6.3f, -10f, 0f, 2.8f), (5.5f, 9.7f, 10.5f, 9.9f, 15f, 0f, 1.9f), (5.6f, 6.1f, 5.8f, 9.9f, 0f, 12f, 2.2f), (10.2f, 6.1f, 10.4f, 9.9f, 0f, -9f, 2.5f) })
                list.Add(new(x0, up + 5.7f, z0, x1, up + 5.7f + high, z1, film, RotX: tilt, RotZ: side, Ox: (x0 + x1) / 2, Oy: up + 5.7f, Oz: (z0 + z1) / 2));
        }
        else
        {
            float neck = up + 7;
            list.Add(new(6.5f, up + 5.9f, 6.9f, 9.5f, up + 6.4f, 9.1f, wall, Du: 9, Dv: 6));
            list.Add(new(7.4f, up + 6.4f, 7.45f, 8.6f, neck + 0.3f, 8.55f, film));
            list.Add(new(7.15f, neck - 0.3f, 7.2f, 8.85f, neck + 0.12f, 8.8f, cord));
            list.Add(new(8.5f, neck - 1.3f, 8.75f, 8.8f, neck, 9.0f, cord, RotX: -22, RotZ: 10, Ox: 8.65f, Oy: neck, Oz: 8.8f)); // ein Ende der Schnur hängt herunter
            for (int n = 0; n < 8; n++) // Falten laufen von den Schultern zur Schnur zusammen
            {
                float len = 2.3f + n % 3 * 0.25f;
                list.Add(new(7.72f, neck - len, 7.85f, 8.28f, neck - 0.3f, 8.15f, n % 2 == 0 ? film : wall, RotX: -62 - n % 3 * 3, RotY: n * 45 + n % 3 * 7, Ox: 8, Oy: neck, Oz: 8, Du: n * 2));
            }
            for (int n = 0; n < 9; n++) // darüber steht die Folie als krause Rosette auseinander: außen sechs Zipfel, innen drei steilere
            {
                bool inner = n >= 6;
                float len = inner ? BagHigh - 7 - n % 2 * 0.3f : 1.75f + n * 7 % 4 * 0.2f, half = inner ? 0.6f : 0.72f + n % 3 * 0.14f, lean = inner ? 9 + n % 3 * 5 : 30 + n * 5 % 4 * 5;
                list.Add(new(8 - half, neck, 7.95f, 8 + half, neck + len, 8.15f, film, RotX: lean, RotY: n * (inner ? 120 : 60) + n * 11 % 23, Ox: 8, Oy: neck, Oz: 8, Du: n * 3, Dv: n));
            }
        }
        if (GrowBags.FruitsIn(bag) is not (> 0 and var fruits) || SpawnItems.KindOf(bag) is not { } kind) return list;
        for (int n = 0; n < fruits; n++)
        {
            int own = n;
            float U(int k) => (float)Gen.Hashing.Unit(14057, own, k, kind.Index);
            var (x, y, z, fore, side) = BagSlits[n % BagSlits.Length];
            // was waagerecht wächst, hängt auch nach unten: Es bleibt über dem nächsten darunter
            bool hangs = GrowsFromWall(ShroomLooks.Of(kind).Shape);
            if (hangs) y += 0.5f;
            list.Add(new(x - 0.5f, up + y - 0.7f, z - 0.5f, x + 0.5f, up + y + 0.7f, z + 0.42f, Sf(ShroomTiles.Fuzz), Du: n)); // am Schlitz quillt das Geflecht heraus
            var at = new ShroomAt(x, up + y, z, System.Math.Min(0.8f, BagRoom / ShroomLooks.Of(kind).Cap) * (0.85f + U(0) * 0.15f), (U(1) - 0.5f) * 24, fore, side, true);
            list.AddRange(FruitWithin(kind, at, U, hangs, c => MathF.Max(MathF.Max(c.X > x ? (c.X - x) / (8 + BagAside - x) : (x - c.X) / (x - 8 + BagAside),
                hangs ? MathF.Abs(c.Y - at.Y) / 1.4f : c.Y < at.Y ? (at.Y - c.Y) / (at.Y - up) : (c.Y - at.Y) / (up + BagAbove - at.Y)), (c.Z - z) / (BagAhead - z))));
        }
        return list;
    }

    /// <summary>
    /// Ein Pilz der Zucht, so groß wie gewünscht, aber nicht größer als sein Platz: <paramref name="share"/> sagt für jede Ecke, welchen Teil des Wegs vom Fuß bis an die Grenze sie nimmt.
    /// Alle Körper wachsen von ihrem Fuß aus, darum genügt es, sie im selben Verhältnis zu verkleinern.
    /// </summary>
    /// <param name="wall">Er wächst aus einer Wand, nicht nach oben.</param>
    private static List<ModelBox> FruitWithin(Mushroom kind, ShroomAt at, Func<int, float> u, bool wall, Func<(float X, float Y, float Z), float> share)
    {
        var look = ShroomLooks.Of(kind);
        var list = new List<ModelBox>();
        for (int tries = 0; tries < 5; tries++)
        {
            list.Clear();
            if (wall)
            {
                BarkFruit(list, kind, look, at, u);
                if (look.Shape == ShroomShape.Shelves) BarkFruit(list, kind, look, at with { X = at.X + (u(8) < 0.5f ? 0.5f : -0.5f) * at.S, Y = at.Y + 2.4f * at.S, S = at.S * 0.7f }, k => u(k + 9)); // darüber ein kleinerer Fächer
            }
            else if (look.Shape == ShroomShape.Shelves) ShroomTuft(list, kind, look, at, u);
            else Shroom(list, kind, look, at, k => u(20 + k));
            float far = list.Max(b => System.Math.Max(FaceOf(b, 0, 4, 0).Corners.Max(share), FaceOf(b, 1, 4, 0).Corners.Max(share)));
            if (far <= 1) break;
            at = at with { S = at.S / far * 0.99f }; // dünne Teile schrumpfen nicht ganz mit, darum ein weiterer Blick
        }
        return list;
    }

    private static bool GrowsFromWall(ShroomShape shape) => shape is ShroomShape.Shelves or ShroomShape.Hoof or ShroomShape.Tongue or ShroomShape.Beard;

    /// <summary>
    /// Arten, die waagerecht aus einer Wand wachsen (<see cref="GrowsFromWall"/>), mit demselben Körper wie an der Rinde: aus der Vorderseite des Sacks oder, wo der Platz zur Seite geneigt ist,
    /// aus dieser. Unten bleibt unten.
    /// </summary>
    private static void BarkFruit(List<ModelBox> list, Mushroom kind, ShroomLook look, ShroomAt a, Func<int, float> u)
    {
        var bark = new List<ModelBox>();
        OnBark(bark, kind, look, 1, (part, k) => u(40 + part * 7 + k), far: false);
        var (x0, y0, _, x1, y1, _) = Bounds(bark);
        float k = a.S, dx = a.X - (x0 + x1) * 8 * k, dy = a.Y - (y0 + y1) * 8 * k, dz = a.Z;
        foreach (var b in bark)
        {
            float zoom = b.Zoom / k; // die Kachel schrumpft und wandert mit, wie bei ShroomBunch
            var small = b with
            {
                X0 = b.X0 * k + dx, X1 = b.X1 * k + dx, Y0 = b.Y0 * k + dy, Y1 = b.Y1 * k + dy, Z0 = b.Z0 * k + dz, Z1 = b.Z1 * k + dz, Ox = b.Ox * k + dx, Oy = b.Oy * k + dy, Oz = b.Oz * k + dz,
                Zoom = zoom, Du = b.Du - zoom * dx / 16, Dv = b.Dv - zoom * dz / 16, SideV = b.SideV + b.Zoom - zoom + zoom * (dy + dz) / 16,
            };
            list.Add(a.LeanZ == 0 ? small : small with { RotX = 0, RotY = a.LeanZ < 0 ? 90 : -90, RotZ = 0, Ox = a.X, Oy = a.Y, Oz = a.Z });
        }
    }

    /// <summary>Der beimpfte Sack nach seinem Zustand (<see cref="GrowBags.Look"/>), im selben Maß wie der ohne Pilze.</summary>
    private static MeshData GrowBagMesh(ItemStack bag)
    {
        var m = new MeshData();
        Emit(m, Separate(GrowBagBody(bag)), -0.5f, -0.5f, -0.5f, 1, 0);
        return m;
    }

    // ---------------- Brut ----------------

    /// <summary>Eine Portion Brut: ein auseinandergezupfter Klumpen aus verfilzten Halmen, weiß durchwachsen; einzelne Halme stehen heraus.</summary>
    private static List<ModelBox> SpawnLump()
    {
        int lump = Sf(ShroomTiles.SpawnLump), fuzz = Sf(ShroomTiles.Fuzz), straw = Sf(ShroomTiles.Straw);
        var list = new List<ModelBox>();
        foreach (var (x, y, z, w, h, d, turn, tile) in new[]
        {
            (0f, 0.4f, 0f, 7.4f, 2.6f, 4.8f, 12f, lump), (0f, 0f, 0f, 5.6f, 3.6f, 6.0f, 12f, lump), (-1.0f, 2.6f, 0.2f, 4.8f, 2.0f, 3.8f, -24f, lump), (-0.8f, 2.8f, 0f, 3.4f, 2.4f, 4.6f, -24f, fuzz),
            (2.9f, 0.3f, 1.3f, 2.8f, 2.3f, 2.6f, 38f, fuzz), (-3.3f, 0.1f, -1.4f, 2.6f, 2.0f, 2.8f, -30f, fuzz),
        })
            list.Add(MfR(x - w / 2, y, z - d / 2, x + w / 2, y + h, z + d / 2, tile, 0, turn, 0, x, y, z));
        foreach (var (x, y, z, turn, lean, len) in new[] { (3.4f, 2.0f, -1.0f, 20f, 14f, 3.2f), (-4.0f, 2.2f, 1.2f, 160f, 18f, 3.0f), (0.4f, 1.2f, 3.0f, -80f, 8f, 2.6f), (-0.6f, 4.4f, -0.8f, 70f, 34f, 2.6f), (1.4f, 1.0f, -3.0f, 100f, 6f, 2.4f) })
            list.Add(MfR(x, y - 0.28f, z - 0.28f, x + len, y + 0.28f, z + 0.28f, straw, 0, turn, lean, x, y, z));
        return list;
    }

    // ---------------- Strohbeet und Pilzkasten ----------------

    private static List<ModelBox>? ShroomFarmBlock(ushort id) => ShroomBeds.IsBed(id) ? StrawBed(id) : id == BlockIds.ShroomBox ? ShroomBoxFrame() : null;

    /// <summary>
    /// Das Strohbeet: ausgebreitete Lagen, jede etwas anders hingelegt, mit Halmen, die an den Rändern herausstehen. Ist Brut darin, liegen weiße Bröckchen obenauf, später überzieht das
    /// Geflecht erst fein, dann dicht das Stroh.
    /// </summary>
    private static List<ModelBox> StrawBed(ushort id)
    {
        int stage = ShroomBeds.StageOf(id);
        var (web, wet) = ShroomBeds.LookOf(id);
        var (top, side) = ShroomTiles.Bed(web, wet);
        float U(int n, int k) => (float)Gen.Hashing.Unit(14030, n, k, 11);
        var list = new List<ModelBox>();
        const float step = ShroomBeds.BedStep;
        for (int s = 0; s < stage; s++) // jede Lage zwei Gaben, leicht gegeneinander verdreht: So bekommt kein Rand eine gerade Kante
        {
            float inset = 0.7f + s * 0.4f, turn = (U(s, 0) - 0.5f) * 4;
            list.Add(new(inset, s * step, inset + 0.5f, 16 - inset, (s + 1) * step, 15.5f - inset, side, RotY: turn, Ox: 8, Oz: 8, TopTile: top, Du: s * 5, Dv: s * 3));
            list.Add(new(inset + 0.9f, s * step + 0.3f, inset + 0.1f, 15.1f - inset, (s + 1) * step + 0.25f, 15.9f - inset, side, RotY: turn - 2 - U(s, 1) * 3, Ox: 8, Oz: 8, TopTile: top, Du: s * 7 + 3, Dv: s * 5 + 2));
        }
        float high = stage * step + 0.25f;
        for (int n = 0; n < 16; n++) // Halme, die obenauf liegen, manche mit einem Ende in der Luft
        {
            float x = 2.4f + U(n, 2) * 11.2f, z = 2.4f + U(n, 3) * 11.2f, len = 2 + U(n, 4) * 2.4f;
            list.Add(new(x - len, high - 0.1f, z - 0.17f, x + len, high + 0.24f, z + 0.17f, side, RotY: U(n, 5) * 180, RotZ: (U(n, 6) - 0.4f) * 14, Ox: x, Oy: high, Oz: z, Dv: n * 1.7f));
        }
        for (int n = 0; n < 8 + stage * 3; n++) // und an den Rändern
        {
            float at = 1.5f + U(n, 7) * 13, y = 0.2f + U(n, 8) * (high - 0.4f), len = 2.4f + U(n, 9) * 1.7f, turn = (n & 3) * 90 + (U(n, 10) - 0.5f) * 70;
            var (x, z) = (n & 3) switch { 0 => (13.3f, at), 1 => (at, 2.7f), 2 => (2.7f, at), _ => (at, 13.3f) };
            float hang = y < 0.8f ? 0 : -6 - U(n, 12) * 22;
            list.Add(new(x, y, z - 0.17f, x + len, y + 0.34f, z + 0.17f, side, RotY: turn, RotZ: hang, Ox: x, Oy: y, Oz: z));
        }
        if (web == 1) Crumbs(list, high, 11, 6.2f);
        if (web == 3) // dicht: Das Geflecht wölbt sich in kleinen Flocken
            for (int n = 0; n < 8; n++)
                WebFleck(list, 2.8f + U(n, 13) * 10.4f, high, 2.8f + U(n, 14) * 10.4f, 0.9f + U(n, 15) * 0.8f, n, 1);
        return list;
    }

    /// <summary>
    /// Ein Fleck Geflecht, der sich aus der Fläche wölbt: viele kleine Flocken, in der Mitte dicht und hoch, zum Rand hin einzeln und flach, so dass nirgends eine Platte zu sehen ist.
    /// <paramref name="axis"/>: 0 X, 1 Y, 2 Z, wohin die Fläche zeigt; <paramref name="size"/> ist der halbe Durchmesser.
    /// </summary>
    private static void WebFleck(List<ModelBox> list, float x, float y, float z, float size, int seed, int axis, float toward = 1)
    {
        int within = 1 << (axis, toward > 0) switch { (0, true) => 4, (0, false) => 5, (1, true) => 1, (1, false) => 0, (_, true) => 2, _ => 3 }; // die Seite, mit der die Flocken aufliegen
        for (int i = 0; i < 13; i++)
        {
            float U(int k) => (float)Gen.Hashing.Unit(14061 + axis, seed * 16 + i, k, 15);
            float share = i / 12f, rad = i * 2.4f + U(0) * 0.8f, away = size * 1.25f * MathF.Sqrt(share), w = 0.26f + U(2) * 0.2f; // Goldener Winkel: gleichmäßig gestreut
            float a = MathF.Cos(rad) * away, b = MathF.Sin(rad) * away, lift = (0.12f + 0.5f * (1 - share) * (0.6f + U(3) * 0.4f) + U(7) * 0.2f) * toward, turn = U(4) * 90;
            var (px, py, pz) = axis switch { 0 => (x, y + a, z + b), 1 => (x + a, y, z + b), _ => (x + a, y + b, z) };
            // tief genug darin, dass Separate den Rücken einer Flocke in ganzen Schritten unter den der nächsten rücken kann
            float Lo(int k, float p) => k == axis ? p + System.Math.Min(-0.5f * toward, lift) : p - w;
            float Hi(int k, float p) => k == axis ? p + System.Math.Max(-0.5f * toward, lift) : p + w;
            list.Add(new(Lo(0, px), Lo(1, py), Lo(2, pz), Hi(0, px), Hi(1, py), Hi(2, pz), Sf(ShroomTiles.Fuzz), RotX: axis == 0 ? turn : 0, RotY: axis == 1 ? turn : 0, RotZ: axis == 2 ? turn : 0,
                Ox: px, Oy: py, Oz: pz, Hide: within, Du: U(5) * 8, Dv: U(6) * 8));
        }
    }

    /// <summary>Frisch eingestreute Brut: weiße Bröckchen, halb eingedrückt.</summary>
    private static void Crumbs(List<ModelBox> list, float y, int count, float reach)
    {
        for (int n = 0; n < count; n++)
        {
            float U(int k) => (float)Gen.Hashing.Unit(14041, n, k, 12);
            float x = 8 + (U(0) - 0.5f) * 2 * reach, z = 8 + (U(1) - 0.5f) * 2 * reach, w = 0.45f + U(2) * 0.45f;
            list.Add(new(x - w, y - 0.3f, z - w * 0.8f, x + w, y + 0.35f + U(3) * 0.4f, z + w * 0.8f, Sf(U(4) < 0.5f ? ShroomTiles.Fuzz : ShroomTiles.SpawnLump), RotY: U(5) * 90, Ox: x, Oy: y, Oz: z));
        }
    }

    /// <summary>Der leere Pilzkasten: vier Pfosten, je Seite zwei Bretter übereinander, ein Boden.</summary>
    private static List<ModelBox> ShroomBoxFrame()
    {
        int board = BlockRegistry.TilePlanks, end = BlockRegistry.TileLogTop;
        var list = new List<ModelBox> { new(1.2f, 0.3f, 1.2f, 14.8f, 1.1f, 14.8f, board) };
        foreach (float x in new[] { 0.3f, 14.0f })
        foreach (float z in new[] { 0.3f, 14.0f })
            list.Add(new(x, 0, z, x + 1.7f, 9, z + 1.7f, board, Grain: 1, Du: x + z, TopTile: end));
        for (int k = 0; k < 2; k++)
        {
            float y0 = 0.4f + k * 4.05f, y1 = y0 + 3.95f, o = k * 0.12f;
            list.Add(new(1.9f, y0, 0.55f + o, 14.1f, y1, 1.55f + o, board, Dv: k * 7));
            list.Add(new(1.9f, y0, 14.45f - o, 14.1f, y1, 15.45f - o, board, Dv: k * 7 + 3));
            list.Add(new(0.55f + o, y0, 1.9f, 1.55f + o, y1, 14.1f, board, Dv: k * 7 + 5));
            list.Add(new(14.45f - o, y0, 1.9f, 15.45f - o, y1, 14.1f, board, Dv: k * 7 + 9));
        }
        return list;
    }

    /// <summary>Was in der Zucht zu sehen ist und nicht schon zum Block gehört: die Füllung des Kastens, Brut und Wachs in den Kerben.</summary>
    private static void ShroomFarmContents(List<ModelBox> list, MyceliumHost host, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (host == MyceliumHost.Box)
        {
            ShroomBoxFill(list, items);
            FarmFruits(list, items, ShroomBeds.BoxSlots, 7.4f);
        }
        else if (host == MyceliumHost.StrawBed) FarmFruits(list, items, ShroomBeds.BedSlots, ShroomBeds.BedStages * ShroomBeds.BedStep);
        else NotchFill(list, block, items);
    }

    /// <summary>Die Pilze eines Schubs, mit demselben Körper wie in der Wildnis, nur einzeln und verschieden groß; Baumpilze wachsen als Büschel aus dem Stroh.</summary>
    private static void FarmFruits(List<ModelBox> list, IReadOnlyList<ItemStack> items, int slots, float high)
    {
        var all = ShroomBeds.FruitsIn(items, slots).ToList();
        foreach (var (kind, spot) in all) list.AddRange(FarmFruit(kind, spot, [.. all.Select(f => f.Spot)], high));
    }

    /// <summary>
    /// Ein Pilz auf Beet oder Kasten, wenn der Schub die Plätze <paramref name="taken"/> belegt: so groß wie in der Wildnis, solange er nicht über den Rand des Blocks oder in den nächsten ragt.
    /// </summary>
    public static IReadOnlyList<ModelBox> FarmFruit(Mushroom kind, int spot, IReadOnlyList<int> taken, float high)
    {
        float U(int k) => (float)Gen.Hashing.Unit(14051, spot, k, kind.Index);
        var (x, z) = ShroomBeds.Spots[spot];
        float room = System.Math.Min(System.Math.Min(x, 16 - x), System.Math.Min(z, 16 - z)) - 0.2f;
        foreach (int other in taken)
            if (other != spot) room = System.Math.Min(room, MathF.Sqrt((ShroomBeds.Spots[other].X - x) * (ShroomBeds.Spots[other].X - x) + (ShroomBeds.Spots[other].Z - z) * (ShroomBeds.Spots[other].Z - z)) / 2);
        float grown = 0.84f + U(0) * 0.16f; // keine zwei gleich groß
        var at = new ShroomAt(x, high, z, grown * 1.1f, U(1) * 360, (U(2) - 0.5f) * 10, (U(3) - 0.5f) * 10, room < 2.8f);
        return FruitWithin(kind, at, U, wall: false, c => MathF.Max(MathF.Sqrt((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z)) / room, (c.Y - high) / (15.8f - high)) / grown);
    }

    /// <summary>Ein Büschel Seitlinge: kurze Fächer auf einem gemeinsamen Fuß, die äußeren tiefer und größer.</summary>
    private static void ShroomTuft(List<ModelBox> list, Mushroom kind, ShroomLook look, in ShroomAt a, Func<int, float> u)
    {
        int cap = ShroomParts.Cap(kind), under = ShroomParts.Under(look.Under);
        float r = look.Cap * 0.8f;
        list.Add(ShroomBox(a, -r * 0.22f, -0.3f, -r * 0.22f, r * 0.22f, r * 0.6f, r * 0.22f, under, HideTop | HideFoot));
        for (int i = 0; i < 5; i++)
            Lobe(list, a, i * 72 + (u(i + 5) - 0.5f) * 26, 14 + look.Tilt * 0.6f + u(i + 10) * 14, r * (0.42f + 0.12f * (i % 2)), r * 0.05f, r * (0.8f + u(i + 15) * 0.2f), r * 0.4f, look.Dome, cap, under, r);
        Lobe(list, a, u(30) * 360, 46, r * 0.62f, r * 0.02f, r * 0.55f, r * 0.3f, look.Dome, cap, under, r);
    }

    /// <summary>Kompost und Mist stehen so hoch, wie viel davon darin ist; darauf Brut, dann die Deckerde, durch die später das Geflecht bricht.</summary>
    private static void ShroomBoxFill(List<ModelBox> list, IReadOnlyList<ItemStack> items)
    {
        if (items.Count < ShroomBeds.BoxSlots) return;
        int parts = items[ShroomBeds.BoxCompost].Count + items[ShroomBeds.BoxManure].Count;
        if (parts == 0) return;
        var (web, wet) = ShroomBeds.LookAt(items, ShroomBeds.BoxSlots);
        const float a = 1.4f, b = 14.6f;
        float high = 1 + 5.6f * parts / (ShroomFarm.CompostPerBox + ShroomFarm.ManurePerBox);
        bool earth = !items[ShroomBeds.BoxEarth].IsEmpty, spawn = !items[ShroomBeds.BoxSpawn].IsEmpty;
        int mix = Sf(wet ? ShroomTiles.Mix : ShroomTiles.MixDry);
        list.Add(new(a, 1, a, b, high, b, mix, TopTile: web > 1 && !earth ? Sf(ShroomTiles.MixWeb) : mix));
        if (spawn && !earth) Crumbs(list, high, 10, 5.6f);
        if (!earth) return;
        int soil = Sf((web > 1, wet) switch { (false, true) => ShroomTiles.Casing, (false, false) => ShroomTiles.CasingDry, (true, true) => ShroomTiles.CasingWeb, _ => ShroomTiles.CasingWebDry });
        list.Add(new(a, high, a, b, high + 0.9f, b, soil));
        if (web < 3) return;
        for (int n = 0; n < 6; n++) // Geflecht, das durch die Erde kommt
        {
            float U(int k) => (float)Gen.Hashing.Unit(14043, n, k, 13);
            WebFleck(list, 3 + U(0) * 10, high + 0.9f, 3 + U(1) * 10, 0.8f + U(2) * 0.8f, 40 + n, 1);
        }
    }

    /// <summary>
    /// In jeder Kerbe steckt Brut bis knapp unter die Rinde; versiegelt sitzt ein Pfropfen aus Wachs darauf, der ein wenig übersteht. Ist der Stamm durchwachsen, tritt das Geflecht an den
    /// Schnittflächen weiß heraus.
    /// </summary>
    private static void NotchFill(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count < ShroomLogs.Slots || items[ShroomLogs.SpawnSlot].IsEmpty) return;
        bool closed = !items[ShroomLogs.SealSlot].IsEmpty;
        int axis = LaidLogs.AxisOf(ShroomLogs.Whole(block)), wax = Meals.TileOf(Meals.TileSeal), lump = Sf(ShroomTiles.SpawnLump);
        foreach (var notch in ShroomLogs.Notches)
        {
            var (x0, y0, z0, x1, y1, z1) = ShroomLogs.Hole(axis, notch);
            // aus der Kerbe heraus: nach oben oder von der Flanke weg
            var (ox, oy, oz) = notch.Side == 0 ? (0, 1, 0) : axis == LaidLogs.AlongX ? (0, 0, notch.Side == 1 ? -1 : 1) : (notch.Side == 1 ? -1 : 1, 0, 0);
            list.Add(Grown(-0.45f, 0.02f, lump));
            if (!closed) continue;
            list.Add(Grown(0.3f, 0.35f, wax) with { Du = notch.Along * 3 });
            list.Add(Grown(0.55f, -0.35f, wax) with { Du = notch.Along * 3 + 5 }); // in der Mitte dicker aufgestrichen

            ModelBox Grown(float up, float wide, int tile) => new(
                Lo(x0, ox, up, wide), Lo(y0, oy, up, wide), Lo(z0, oz, up, wide), Hi(x1, ox, up, wide), Hi(y1, oy, up, wide), Hi(z1, oz, up, wide), tile);
            static float Lo(int at, int o, float up, float wide) => at - (o < 0 ? up : o > 0 ? 0 : wide);
            static float Hi(int at, int o, float up, float wide) => at + (o > 0 ? up : o < 0 ? 0 : wide);
        }
        var (web, _) = ShroomBeds.LookAt(items, ShroomLogs.Slots);
        if (web < 2) return;
        for (int n = 0; n < (web == 2 ? 4 : 10); n++)
        {
            float U(int k) => (float)Gen.Hashing.Unit(14047, n, k, 14);
            float c = 3.2f + U(0) * 9.6f, y = 3.2f + U(1) * 9.6f, size = 0.8f + U(2) * 1.0f, end = (n & 1) * 16; // bleibt auf dem Holz
            if (axis == LaidLogs.AlongX) WebFleck(list, end, y, c, size, 80 + n, 0, end > 0 ? 1 : -1);
            else WebFleck(list, c, y, end, size, 80 + n, 2, end > 0 ? 1 : -1);
        }
    }

    // ---------------- Steintopf ----------------

    /// <summary>
    /// Der offene Steintopf mit Brut, in voller Größe um die Mitte: derselbe Topf wie sonst (<see cref="CrockWare"/>), ohne Deckel und innen hohl, damit man sieht, wie hoch das Stroh
    /// steht und ob es nass ist. Ohne Stroh liegt nur der Pilz auf dem Grund, durchwachsen quillt das Geflecht über den Rand.
    /// </summary>
    private static List<ModelBox> SpawnCrockPiece(ItemStack crock) =>
        SpawnCrockPiece(crock.Id == ItemIds.SpawnCrockGrown, SpawnItems.GrassIn(crock), SpawnItems.HasWater(crock), SpawnItems.KindOf(crock) is not null);

    private static List<ModelBox> SpawnCrockPiece(bool grown, int grass, bool wet, bool kind)
    {
        int body = Meals.TileOf(Meals.TileStoneware), glaze = Meals.TileOf(Meals.TileGlaze), dark = Meals.TileOf(Meals.TileCrockInside);
        if (grown) grass = ShroomFarm.GrassPerCrock;
        const float r = 2.5f, w = 0.7f, floor = 1.5f; // so breit wie die Vorlage und mit ihrem schmalen Fuß; Deckel und Knauf fehlen
        var list = new List<ModelBox> { new(-1.5f, 0, -1.5f, 1.5f, 1, 1.5f, body), new(-r + w, 1, -r + w, r - w, floor, r - w, dark) };
        foreach (var (y0, y1, o, tile) in new[] { (1f, 3.2f, r, body), (3.2f, 5f, r + 0.1f, glaze) }) // bis hierher ist er in die Glasur getaucht
        {
            float i = r - w;
            list.Add(new(-o, y0, -o, o, y1, -i, tile));
            list.Add(new(-o, y0, i, o, y1, o, tile));
            list.Add(new(-o, y0, -i, -i, y1, i, tile));
            list.Add(new(i, y0, -i, o, y1, i, tile));
        }
        float top = floor + grass * 0.4f;
        int fill = grown ? Sf(ShroomTiles.WebThick) : Sf(wet ? ShroomTiles.StrawWet : ShroomTiles.Straw);
        if (grass > 0) list.Add(new(-r + w, floor, -r + w, r - w, top, r - w, fill));
        else if (wet) list.Add(new(-r + w, floor, -r + w, r - w, floor + 0.7f, r - w, BlockRegistry.TileWater));
        if (grass > 0 && !grown) // Halme ragen heraus
            foreach (var (x, z, turn, lean) in new[] { (-1.2f, 0.9f, 30f, 38f), (0.8f, -1.1f, 200f, 30f), (0.3f, 1.2f, 100f, 24f) })
                list.Add(new(x, top - 0.3f, z - 0.16f, x + 2.0f, top + 0.05f, z + 0.16f, fill, RotY: turn, RotZ: lean, Ox: x, Oy: top - 0.2f, Oz: z));
        if (kind && !grown)
            foreach (var (x, z, s) in new[] { (-0.7f, -0.5f, 1.5f), (0.9f, 0.5f, 1.1f) }) // der zerrupfte Pilz: weiße Bröckchen
                list.Add(new(x - s / 2, top - 0.1f, z - s / 2, x + s / 2, top + 0.45f, z + s / 2, Sf(ShroomTiles.Fuzz), RotY: 25, Ox: x, Oy: top, Oz: z));
        if (grown)
            foreach (var (x, z, s, h) in new[] { (-0.9f, -0.7f, 2.0f, 1.0f), (1.0f, 0.2f, 1.7f, 0.8f), (-0.3f, 1.2f, 1.5f, 0.7f) })
                list.Add(new(x - s / 2, top - 0.2f, z - s / 2, x + s / 2, top + h, z + s / 2, Sf(ShroomTiles.Fuzz), RotY: s * 40, Ox: x, Oy: top, Oz: z));
        return list;
    }
}
