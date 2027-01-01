using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Was über einem Block der Wasserwelt kommt: dieselbe Pflanze, Wasser oder schon die Luft über der Fläche. <see cref="Canopy"/>: Wasser, aber gleich
/// darüber die Luft; dort legen sich die obersten Blätter des Tangs unter die Fläche.
/// </summary>
public enum WaterlifeEnd : byte { Free, Continues, Surface, Canopy }

/// <summary>
/// Modelle der Wasserwelt (<see cref="Waterlife"/>). Kräuter sind gekreuzte Flächen mit gemalten Blättern, Tiere, Korallen und Holz kleine Quader.
/// Hohe Pflanzen bestehen aus Stücken von einem Block, die an derselben Stelle übereinander stehen; was in der Strömung wächst, liegt in ihre Richtung.
/// </summary>
public static partial class Models
{
    /// <summary>So viele Abwandlungen gibt es je Block; der Mesher wählt nach der Stelle in der Welt.</summary>
    public const int WaterlifeVariants = 8;

    private const int WaterlifeEnds = 4;

    private static readonly Dictionary<int, IReadOnlyList<ModelBox>> WaterlifeCache = new();

    /// <summary>So viele Abwandlungen hat diese Art; Krustenkorallen tragen in ihren auch Wuchs und Farbe.</summary>
    public static int VariantsOf(ushort id) => id == BlockIds.WallCoral ? 24 : id is BlockIds.SoftCoral or BlockIds.Duckweed or BlockIds.TableCoral ? 12 : WaterlifeVariants;

    private static IReadOnlyList<ModelBox>? WaterlifeBlock(ushort id) => Waterlife.Is(id) || Waterlife.IsAfloat(id) ? WaterlifeForm(id, 0, WaterlifeEnd.Free) : null;

    /// <summary>Modell eines Blocks der Wasserwelt, je Abwandlung und Ende einmal gebaut.</summary>
    public static IReadOnlyList<ModelBox> WaterlifeForm(ushort id, int variant, WaterlifeEnd end)
    {
        if (Waterlife.Emerges(id)) { } // Surface: im Wasser, der Fuß steht einen Block tiefer
        else if (!Waterlife.IsTall(id) && Modern.ItemOf(id) != BlockIds.Crowfoot) end = WaterlifeEnd.Free;
        else if (Waterlife.IsTall(id) && end == WaterlifeEnd.Surface || end == WaterlifeEnd.Canopy && id is not (BlockIds.Kelp or BlockIds.ThongWeed)) end = WaterlifeEnd.Free;
        int key = (id * 32 + variant) * WaterlifeEnds + (int)end;
        lock (Lock)
        {
            if (!WaterlifeCache.TryGetValue(key, out var built)) WaterlifeCache[key] = built = Separate(WaterlifeShape(id, variant, end));
            return built;
        }
    }

    private static List<ModelBox> WaterlifeShape(ushort id, int variant, WaterlifeEnd end)
    {
        ushort kind = Modern.ItemOf(id);
        float U(int part, int k) => (float)Gen.Hashing.Unit(7700 + kind, variant, part, k);
        // In der Strömung liegen die Pflanzen in ihre Richtung, in schneller flacher
        int stream = Waterlife.StreamOf(id);
        float down = stream < 0 ? 0 : 90 - (stream & Streams.Directions - 1) * 360f / Streams.Directions, lie = stream < 0 ? 0 : stream >= Streams.Directions ? 70 : 54;
        var l = new List<ModelBox>();
        if (Content.SkyIds.IsFlotsam(id)) // Funde im Watt (Content/Weather/Models.Himmel.cs)
        {
            FlotsamShape(l, id, variant, U);
            return l;
        }
        if (Nature.IsWet(id))
        {
            NatureShape(l, id, variant, end, U);
            return l;
        }
        switch (kind)
        {
            case BlockIds.TallPondweed: Stems(l, Waterlife.TilePondweed, Waterlife.TilePondweedTip, 2, 5.4f, end, U); break;
            case BlockIds.Hornwort: Stems(l, Waterlife.TileHornwort, Waterlife.TileHornwort, 2, 5.6f, end, U); break;
            case BlockIds.Kelp: KelpPart(l, end, U); break;
            case BlockIds.Waterweed: Tufts(l, Waterlife.TileWaterweed, 3, 5.2f, 8, 13, 10, U); break;
            case BlockIds.Stonewort: Tufts(l, Waterlife.TileStonewort, 4, 5, 5, 8, 14, U); break;
            case BlockIds.Eelgrass: Tufts(l, Waterlife.TileEelgrass, 3, 5.6f, 11, 17, 12, U); break;
            case BlockIds.Bladderwrack: Tufts(l, Waterlife.TileWrack, 2, 6, 9, 14, 16, U); break;
            case BlockIds.RedAlgae: Tufts(l, Waterlife.TileRedAlgae, 3, 4.2f, 5, 9, 16, U); break;
            case BlockIds.Crowfoot:
                Flowing(l, Waterlife.TileCrowfoot, 3, 5.4f, stream < 0 ? 15 : 26, down, lie + 6, U);
                if (end == WaterlifeEnd.Surface) Blooms(l, U);
                break;
            case BlockIds.RiverGrass: Flowing(l, Waterlife.TileRiverGrass, 3, 5, stream < 0 ? 15 : 24, down, lie, U); break;
            case BlockIds.WaterMoss:
                for (int i = 0; i < 2; i++) MossyStone(l, 4.5f + 7 * i + U(i, 0) * 2 - 1, 4 + U(i, 1) * 8, 2.4f + U(i, 2) * 1.4f, 1.6f + U(i, 3) * 1.8f, U(i, 4) * 90);
                Flowing(l, Waterlife.TileWaterMoss, 4, 3.6f, 7, down, lie * 0.9f, U);
                break;
            case BlockIds.Sponge: Tubes(l, U); break;
            case BlockIds.SeaAnemone: Anemone(l, U); break;
            case BlockIds.MusselBed: Mussels(l, Waterlife.TileMussel, 11, 5.6f, U); break;
            case BlockIds.RiverMussels: Mussels(l, Waterlife.TileRiverMussel, 4, 5, U); break;
            case BlockIds.WaterSnails: Snails(l, 2 + variant % 2, U); break;
            case BlockIds.Starfish: Star(l, U); break;
            case BlockIds.SeaUrchin: Urchin(l, U); break;
            case BlockIds.SunkenBranch: Branch(l, U); break;
            case BlockIds.SunkenLog: SunkenLog(l, id != kind, U); break;
            case >= BlockIds.WallCoral when !Waterlife.LivesInStreams(kind): LaterShape(l, kind, variant, end, U); break;
            default: Coral(l, Waterlife.FormOf(kind), Waterlife.Tile(Waterlife.TileCoral0 + kind - BlockIds.Coral0), U); break;
        }
        return l;
    }

    /// <summary>Eine Kachel der Gruppe nach ihrer Nummer darin; größere Zahlen sind schon Kacheln des Atlas (<see cref="Nature.Tile"/>).</summary>
    private static int WaterTile(int tile) => tile < Modern.GroupTiles ? Waterlife.Tile(tile) : tile;

    /// <summary>Büschel: zwei gekreuzte Flächen mit gemalten Halmen, um den Fuß geneigt.</summary>
    private static ModelBox Weed(int tile, float x, float z, float y0, float y1, float half, float lean, float turn) =>
        new(x - half, y0, z - half, x + half, y1, z + half, WaterTile(tile), RotX: lean, RotY: turn, Ox: x, Oy: y0, Oz: z, Cross: true);

    /// <summary>Unterseite von etwas, das im Grund steckt: Man sieht sie nie, sie kostete nur Flächen.</summary>
    private static int Buried(float foot) => foot < 0.7f ? 2 : 0;

    /// <summary>Für <see cref="ModelBox.Hide"/>: nur die Oberseite, etwa die Öffnung einer Röhre; der Rest steckt im Körper darum.</summary>
    private const int OnlyTop = 0b111110;

    private static ModelBox Lump(int tile, float x, float z, float y0, float y1, float wx, float wz, float turn, float tilt = 0, int top = -1) =>
        new(x - wx / 2, y0, z - wz / 2, x + wx / 2, y1, z + wz / 2, WaterTile(tile), RotX: tilt, RotY: turn, Ox: x, Oy: y0, Oz: z, TopTile: top < 0 ? -1 : WaterTile(top), Hide: Buried(y0));

    // ---------------- Kräuter und Algen ----------------

    private static void Tufts(List<ModelBox> l, int tile, int count, float half, float low, float high, float lean, Func<int, int, float> u)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (i + u(i, 0) * 0.6f) * MathF.Tau / count, far = count == 1 ? 0 : 2.2f + 1.8f * u(i, 1);
            l.Add(Weed(tile, 8 + MathF.Cos(a) * far, 8 + MathF.Sin(a) * far, -0.2f, low + (high - low) * u(i, 2), half * (0.85f + 0.3f * u(i, 3)), (u(i, 4) - 0.3f) * lean, u(i, 5) * 360));
        }
    }

    /// <summary>Stängel, die über mehrere Blöcke hinaufgehen: in jedem Stück an derselben Stelle, das oberste mit einer Spitze.</summary>
    private static void Stems(List<ModelBox> l, int tile, int tip, int count, float half, WaterlifeEnd end, Func<int, int, float> u)
    {
        for (int i = 0; i < count; i++)
        {
            float x = 8 + (u(i, 0) - 0.5f) * 3 + (i == 0 ? -3 : 3), z = 8 + (u(i, 1) - 0.5f) * 9, turn = u(i, 2) * 90;
            if (end == WaterlifeEnd.Continues) l.Add(Weed(tile, x, z, 0, 16, half, 0, turn));
            else l.Add(Weed(tip, x, z, 0, 10.5f + 4 * u(i, 3), half, 0, turn));
        }
    }

    /// <summary>Tang: ein zäher Stiel, von dem ringsum lange Blätter abstehen; oben laufen sie zusammen.</summary>
    private static void KelpPart(List<ModelBox> l, WaterlifeEnd end, Func<int, int, float> u)
    {
        float x = 8 + (u(0, 0) - 0.5f) * 6, z = 8 + (u(0, 1) - 0.5f) * 6, turn = u(0, 2) * 90;
        bool goes = end == WaterlifeEnd.Continues;
        l.Add(new ModelBox(x - 0.55f, 0, z - 0.55f, x + 0.55f, goes ? 16 : 9, z + 0.55f, Waterlife.Tile(Waterlife.TileKelpStem), RotY: turn, Ox: x, Oy: 0, Oz: z, Hide: goes ? 3 : 2));
        l.Add(Weed(goes ? Waterlife.TileKelp : Waterlife.TileKelpTip, x, z, 0, goes ? 16 : 15, 7, 0, turn));
        if (goes) l.Add(Weed(Waterlife.TileKelp, x, z, -4, 12, 5.8f, 0, turn + 45) with { Oy = 0 });
        if (end != WaterlifeEnd.Canopy) return;
        // Blätterdach: Vom Ende des Stiels treiben lange Blätter unter der Fläche nach allen Seiten, jedes auf eigener Höhe
        for (int i = 0; i < 4; i++)
        {
            float a = turn + i * 90 + 40 * u(3 + i, 0), y = 14.4f + 1.4f * i + u(3 + i, 1);
            l.Add(Weed(Waterlife.TileSugarKelp, x, z, y, y + 15 + 5 * u(3 + i, 2), 4.4f, 74 + 12 * u(3 + i, 3), a));
        }
    }

    /// <summary>Was in der Strömung liegt: lange Büschel, alle in dieselbe Richtung geneigt; in stehendem Wasser stehen sie auf.</summary>
    private static void Flowing(List<ModelBox> l, int tile, int count, float half, float length, float down, float lie, Func<int, int, float> u)
    {
        for (int i = 0; i < count; i++)
        {
            float x = 8 + (u(20 + i, 0) - 0.5f) * 9, z = 8 + (u(20 + i, 1) - 0.5f) * 9, long_ = length * (0.75f + 0.35f * u(20 + i, 2));
            bool still = lie < 20;
            l.Add(Weed(tile, x, z, -0.2f, long_, half, still ? (u(20 + i, 3) - 0.5f) * 14 : lie - 8 + 14 * u(20 + i, 3), still ? u(20 + i, 4) * 360 : down + (u(20 + i, 4) - 0.5f) * 26));
        }
    }

    /// <summary>Kleine weiße Blüten des Hahnenfußes, knapp über der Fläche.</summary>
    private static void Blooms(List<ModelBox> l, Func<int, int, float> u)
    {
        int tile = Waterlife.Tile(Waterlife.TileCrowfootBloom);
        for (int i = 0; i < 4; i++)
        {
            float x = 2.5f + 11 * u(40 + i, 0), z = 2.5f + 11 * u(40 + i, 1), y = 14.5f + 0.17f * i, turn = u(40 + i, 3) * 90; // jede Blüte auf eigener Höhe, sonst flimmern überlappende
            l.Add(new ModelBox(x - 0.9f, y, z - 0.3f, x + 0.9f, y + 0.25f, z + 0.3f, tile, RotY: turn, Ox: x, Oy: y, Oz: z));
            l.Add(new ModelBox(x - 0.3f, y + 0.08f, z - 0.9f, x + 0.3f, y + 0.5f, z + 0.9f, tile, RotY: turn, Ox: x, Oy: y, Oz: z));
        }
    }

    private static void MossyStone(List<ModelBox> l, float x, float z, float wide, float high, float turn) =>
        l.Add(Lump(Waterlife.TileMossStone, x, z, -0.5f, high, wide * 1.3f, wide, turn, 4));

    // ---------------- Tiere am Grund ----------------

    /// <summary>Schwamm: ein Bündel hohler Röhren, die äußeren kürzer und nach außen geneigt.</summary>
    private static void Tubes(List<ModelBox> l, Func<int, int, float> u)
    {
        int count = 4 + (int)(u(9, 0) * 3);
        for (int i = 0; i < count; i++)
        {
            float a = i * MathF.Tau / (count - 1) + u(9, 1) * 6, far = i == 0 ? 0 : 3.2f, x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far;
            float wide = 2.5f + 0.9f * u(i, 0), high = i == 0 ? 10 + 3 * u(i, 1) : 4.5f + 4.5f * u(i, 1);
            l.Add(Lump(Waterlife.TileSponge, x, z, -0.3f, high, wide, wide, a * 180 / MathF.PI, i == 0 ? 0 : 9));
            l.Add(Lump(Waterlife.TileSpongeInside, x, z, -0.3f, high + 0.06f, wide * 0.55f, wide * 0.55f, a * 180 / MathF.PI, i == 0 ? 0 : 9) with { Hide = OnlyTop });
        }
    }

    private static void Anemone(List<ModelBox> l, Func<int, int, float> u, int arms = Waterlife.TileAnemone, int footTile = Waterlife.TileAnemoneFoot)
    {
        int count = 1 + (int)(u(9, 0) * 2.6f);
        for (int i = 0; i < count; i++)
        {
            float x = count == 1 ? 8 : 5 + 5.5f * i % 11 + u(i, 0) * 2, z = count == 1 ? 8 : 4.5f + 7 * u(i, 1), size = count == 1 ? 1.25f : 0.8f + 0.3f * u(i, 2), foot = 2.6f * size;
            l.Add(Lump(footTile, x, z, -0.2f, foot, 3 * size, 3 * size, u(i, 3) * 90));
            l.Add(Lump(footTile, x, z, -0.2f, foot * 0.9f, 3 * size, 3 * size, u(i, 3) * 90 + 45));
            for (int k = 0; k < 2; k++) l.Add(Weed(arms, x, z, foot - 0.3f, foot + 5.2f * size, 2.9f * size, 0, u(i, 3) * 90 + k * 45));
        }
    }

    private static void Mussels(List<ModelBox> l, int tile, int count, float reach, Func<int, int, float> u)
    {
        for (int i = 0; i < count; i++)
        {
            // dicht um die Mitte, außen einzeln; halb im Grund, das spitze Ende unten
            float a = i * 2.4f + u(i, 0), far = reach * MathF.Sqrt((i + 0.3f) / count), x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, size = 0.8f + 0.5f * u(i, 1);
            float turn = u(i, 2) * 360, tilt = 18 + 34 * u(i, 3);
            l.Add(Lump(tile, x, z, -0.6f, 2.9f * size, 2.1f * size, 1.1f * size, turn, tilt));
            if (i < 4) l.Add(Lump(tile, x, z, -0.6f, 2.2f * size, 1.3f * size, 1.5f * size, turn, tilt)); // der Bauch, nur bei denen in der Mitte
        }
    }

    private static void Snails(List<ModelBox> l, int count, Func<int, int, float> u)
    {
        for (int i = 0; i < count; i++)
        {
            float x = 3.5f + 9 * u(i, 0), z = 3.5f + 9 * u(i, 1), turn = u(i, 2) * 360, size = 0.8f + 0.5f * u(i, 3);
            l.Add(Lump(Waterlife.TileAnemoneFoot, x, z, 0, 0.6f * size, 1.3f * size, 3.6f * size, turn));
            l.Add(Lump(Waterlife.TileSnail, x, z, 0.5f * size, 2.5f * size, 1.8f * size, 2.1f * size, turn, -12));
            l.Add(Lump(Waterlife.TileSnail, x, z, 1.1f * size, 3.1f * size, 1.1f * size, 1.2f * size, turn, -30));
        }
    }

    private static void Star(List<ModelBox> l, Func<int, int, float> u)
    {
        float x = 6 + 4 * u(0, 0), z = 6 + 4 * u(0, 1), size = 0.85f + 0.4f * u(0, 2), turn = u(0, 3) * 72;
        int tile = Waterlife.Tile(Waterlife.TileStarfish);
        for (int i = 0; i < 5; i++)
        {
            float bend = (u(i, 4) - 0.5f) * 14;
            l.Add(new ModelBox(x - 0.85f * size, 0, z, x + 0.85f * size, 1.1f * size, z + 2.6f * size, tile, RotY: turn + i * 72, Ox: x, Oy: 0, Oz: z, Hide: 6)); // ohne Unterseite und das Ende in der Mitte
            l.Add(new ModelBox(x - 0.55f * size, 0, z + 2.4f * size, x + 0.55f * size, 0.75f * size, z + 4.7f * size, tile, RotY: turn + i * 72 + bend, Ox: x, Oy: 0, Oz: z, Hide: 6));
        }
    }

    private static void Urchin(List<ModelBox> l, Func<int, int, float> u)
    {
        float x = 6 + 4 * u(0, 0), z = 6 + 4 * u(0, 1), size = 0.85f + 0.4f * u(0, 2), turn = u(0, 3) * 90, mid = 1.9f * size;
        for (int k = 0; k < 2; k++) l.Add(Lump(Waterlife.TileUrchin, x, z, 0.1f, 3.3f * size, 3.6f * size - 0.4f * k, 3.6f * size - 0.4f * k, turn + 45 * k));
        // die Stacheln: drei gekreuzte Scheiben um die Mitte
        float r = 4.4f * size;
        l.Add(new ModelBox(x - r * 0.72f, mid - r, z - r * 0.72f, x + r * 0.72f, mid + r, z + r * 0.72f, Waterlife.Tile(Waterlife.TileUrchinSpines), RotY: turn, Ox: x, Oy: mid, Oz: z, Cross: true));
        l.Add(new ModelBox(x - r * 0.72f, mid - r, z - r * 0.72f, x + r * 0.72f, mid + r, z + r * 0.72f, Waterlife.Tile(Waterlife.TileUrchinSpines), RotX: 62, RotY: turn + 45, Ox: x, Oy: mid, Oz: z, Cross: true));
    }

    // ---------------- Holz ----------------

    private static void Branch(List<ModelBox> l, Func<int, int, float> u)
    {
        float turn = u(0, 0) * 360;
        int tile = Waterlife.Tile(Waterlife.TileSunkenWood);
        // ein Ast, halb im Grund, mit zwei Zweigen, einer ragt auf
        l.Add(new ModelBox(-0.5f, 0.2f, 7, 16.5f, 2, 8.8f, tile, RotY: turn, RotZ: 0, Ox: 8, Oy: 1, Oz: 8, Grain: 0));
        l.Add(new ModelBox(9, 0.7f, 7.3f, 10.2f, 7 + 3 * u(0, 1), 8.5f, tile, RotX: 34, RotY: turn, Ox: 9.6f, Oy: 0.8f, Oz: 8));
        l.Add(new ModelBox(4, 0.6f, 2, 5.1f, 1.7f, 8, tile, RotX: 5, RotY: turn, Ox: 8, Oy: 1, Oz: 8));
    }

    /// <summary>Ein Stück des versunkenen Stamms: achteckig, etwas eingesunken; darauf Algen.</summary>
    private static void SunkenLog(List<ModelBox> l, bool alongZ, Func<int, int, float> u)
    {
        int tile = Waterlife.Tile(Waterlife.TileSunkenWood);
        void Beam(float w0, float w1, float y0, float y1) =>
            l.Add(alongZ ? new ModelBox(w0, y0, 0, w1, y1, 16, tile, Grain: 2) : new ModelBox(0, y0, w0, 16, y1, w1, tile, Grain: 0));
        Beam(4, 12, -1.5f, 10);
        Beam(2.4f, 13.6f, 0, 8.2f);
        for (int i = 0; i < 2; i++)
            l.Add(Weed(i == 0 ? Waterlife.TileWaterMoss : Waterlife.TileWaterweed, 5 + 6 * u(i, 0), 5 + 6 * u(i, 1), 9.6f, 13.5f + 2 * u(i, 2), 3.2f, (u(i, 3) - 0.5f) * 20, u(i, 4) * 360));
    }

    // ---------------- Korallen ----------------

    private static void Coral(List<ModelBox> l, CoralForm form, int tile, Func<int, int, float> u)
    {
        ModelBox Block(float x, float z, float y0, float y1, float wx, float wz, float turn, float tilt = 0) =>
            new(x - wx / 2, y0, z - wz / 2, x + wx / 2, y1, z + wz / 2, tile, RotX: tilt, RotY: turn, Ox: x, Oy: y0, Oz: z, Hide: Buried(y0));
        switch (form)
        {
            case CoralForm.Staghorn:
            {
                int count = 5 + (int)(u(0, 0) * 3);
                for (int i = 0; i < count; i++)
                {
                    float turn = i * 360f / count + u(i, 1) * 40, lean = i == 0 ? 6 : 24 + 26 * u(i, 2), high = 7 + 4.5f * u(i, 3), wide = 1.7f - 0.3f * u(i, 4);
                    float a = turn * MathF.PI / 180, x = 8 + MathF.Sin(a) * 1.2f, z = 8 + MathF.Cos(a) * 1.2f;
                    l.Add(Block(x, z, -0.4f, high, wide, wide, turn, lean));
                    // eine Gabel auf halber Höhe, etwas steiler als ihr Ast
                    float at = high * (0.4f + 0.2f * u(i, 5)), tilt = lean * MathF.PI / 180, bx = x + MathF.Sin(a) * MathF.Sin(tilt) * at, bz = z + MathF.Cos(a) * MathF.Sin(tilt) * at, by = MathF.Cos(tilt) * at - 0.4f;
                    l.Add(Block(bx, bz, by, by + 3.6f + 2 * u(i, 6), wide * 0.78f, wide * 0.78f, turn + 70 - 140 * MathF.Round(u(i, 7)), 26));
                }
                break;
            }
            case CoralForm.Brain:
            {
                float x = 7.5f + u(0, 0), z = 7.5f + u(0, 1), size = 0.8f + 0.35f * u(0, 2), turn = u(0, 3) * 90;
                l.Add(Block(x, z, -0.5f, 5.6f * size, 11 * size, 11 * size, turn));
                l.Add(Block(x, z, -0.5f, 7.6f * size, 8.6f * size, 8.6f * size, turn + 45));
                l.Add(Block(x, z, -0.5f, 8.7f * size, 6 * size, 6 * size, turn));
                l.Add(Block(x, z, 0.6f, 4.4f * size, 12 * size, 8 * size, turn + 45));
                break;
            }
            case CoralForm.Fan:
            {
                int count = 1 + (int)(u(0, 0) * 1.9f);
                for (int i = 0; i < count; i++)
                {
                    float x = 8 + (count == 1 ? 0 : i * 6 - 3), z = 7 + 2 * u(i, 1), high = 11 + 4.5f * u(i, 2), half = high * 0.48f;
                    l.Add(new ModelBox(x - half, -0.3f, z - 0.5f, x + half, high, z + 0.5f, tile, RotX: (u(i, 3) - 0.5f) * 14, RotY: u(i, 4) * 180, Ox: x, Oy: 0, Oz: z, Cross: true));
                }
                break;
            }
            default:
            {
                float turn = u(0, 0) * 360;
                l.Add(Block(8, 8, -0.4f, 7.5f, 2.6f, 2.6f, turn));
                for (int i = 0; i < 3; i++) // Teller übereinander, der oberste am breitesten
                {
                    float y = 2.6f + 2.7f * i + 0.6f * u(i, 1), wide = 7 + 2.1f * i + 1.4f * u(i, 2), a = turn + i * 130 * MathF.PI / 180, x = 8 + MathF.Cos(a) * 1.6f, z = 8 + MathF.Sin(a) * 1.6f;
                    l.Add(Block(x, z, y, y + 0.8f, wide, wide * 0.86f, turn + i * 38, 4));
                    l.Add(Block(x, z, y - 0.15f, y + 0.65f, wide * 0.82f, wide * 0.82f, turn + i * 38 + 45, 4));
                }
                break;
            }
        }
    }

    // ---------------- Gegenstände ----------------

    /// <summary>So weit ist der Fächer aus der Achse gedreht: Das Bild im Fach sieht die Dinge über Eck.</summary>
    private const float FanTurn = 45;

    private static IReadOnlyList<ModelBox>? WaterlifeItem(ushort id)
    {
        int T(int k) => Waterlife.Tile(k);
        switch (id)
        {
            case BlockIds.TallPondweed or BlockIds.Hornwort or BlockIds.Kelp: return WaterlifeForm(id, 1, WaterlifeEnd.Free);
            // Fächer in der Hand und im Fach: aufrecht und mit der Fläche zum Auge, der gewachsene stünde je nach Farbe fast auf der Kante
            case var fan when Waterlife.IsFirstCoral(fan) && Waterlife.FormOf(fan) == CoralForm.Fan:
                return Separate([new ModelBox(0.5f, 0, 7.5f, 15.5f, 15, 8.5f, BlockRegistry.Get(fan).TileSide, RotY: FanTurn, Ox: 8, Oy: 0, Oz: 8, Cross: true)]);
            case ItemIds.RawCrab: return Separate(CrabForm(T(Waterlife.TileCrab)));
            case ItemIds.CookedCrab: return Separate(CrabForm(T(Waterlife.TileCrabCooked)));
            case ItemIds.RawMussel or ItemIds.CookedMussel:
            {
                int meat = T(id == ItemIds.RawMussel ? Waterlife.TileMusselMeat : Waterlife.TileMusselCooked);
                var l = new List<ModelBox>();
                for (int i = 0; i < 3; i++)
                {
                    float x = 5 + 3.2f * i, z = i == 1 ? 9.6f : 6.4f, turn = 25 + i * 65;
                    l.Add(new ModelBox(x - 2.1f, 0, z - 1.3f, x + 2.1f, 1.6f, z + 1.3f, meat, RotY: turn, Ox: x, Oy: 0, Oz: z));
                    l.Add(new ModelBox(x - 1.4f, 0.1f, z - 1.8f, x + 1.4f, 2.1f, z + 1.8f, meat, RotY: turn, Ox: x, Oy: 0, Oz: z));
                }
                return Separate(l);
            }
            case ItemIds.DriedKelp:
            {
                var l = new List<ModelBox>();
                for (int i = 0; i < 4; i++) l.Add(new ModelBox(2.5f, 0.5f * i, 4 + 2 * i, 13.5f, 0.5f * i + 0.45f, 6.4f + 2 * i, T(Waterlife.TileKelpDry), RotY: -12 + 9 * i, Ox: 8, Oy: 0, Oz: 8, Grain: 0));
                return Separate(l);
            }
            case ItemIds.Jelly: // liegt flach, in der Mitte höher
            {
                int tile = T(Waterlife.TileJelly);
                return Separate([
                    new ModelBox(2.5f, 0, 4, 13.5f, 1.6f, 12, tile), new ModelBox(4, 0.1f, 2.5f, 12, 1.7f, 13.5f, tile), new ModelBox(5, 0.2f, 5.2f, 11, 3, 10.8f, tile, RotY: 12, Ox: 8, Oy: 0, Oz: 8),
                ]);
            }
            case ItemIds.FrogLegs or ItemIds.FriedFrogLegs:
            {
                int meat = T(id == ItemIds.FrogLegs ? Waterlife.TileFrogMeat : Waterlife.TileFrogFried);
                var l = new List<ModelBox>();
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = 8 + 2.6f * side;
                    l.Add(new ModelBox(x - 1.5f, 0, 2.5f, x + 1.5f, 2.4f, 8, meat, RotY: 14 * side, Ox: x, Oy: 0, Oz: 3));
                    l.Add(new ModelBox(x - 0.8f, 0.2f, 7.4f, x + 0.8f, 1.6f, 13, meat, RotY: -10 * side, Ox: x, Oy: 0, Oz: 7.4f));
                    l.Add(new ModelBox(x - 1.5f, 0, 12.2f, x + 1.5f, 0.7f, 14, meat, RotY: -10 * side, Ox: x, Oy: 0, Oz: 7.4f));
                }
                return Separate(l);
            }
            default: return null;
        }
    }

    /// <summary>Ein Krebs von oben, die Scheren nach vorn (+Z): für den Gegenstand und die Reuse.</summary>
    private static List<ModelBox> CrabForm(int tile)
    {
        var l = new List<ModelBox>
        {
            new(4.4f, 1, 5, 11.6f, 3.8f, 10.2f, tile),
            new(5.4f, 1.3f, 4.4f, 10.6f, 4.3f, 10.8f, tile),
        };
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 3; i++)
            {
                float z = 5.8f + 1.7f * i, x = 8 + 3.4f * side, turn = side * (12 - 14 * i);
                l.Add(side > 0 ? new ModelBox(x, 1.6f, z - 0.4f, x + 3.6f, 2.3f, z + 0.4f, tile, RotY: turn, RotZ: 14, Ox: x, Oy: 2, Oz: z)
                    : new ModelBox(x - 3.6f, 1.6f, z - 0.4f, x, 2.3f, z + 0.4f, tile, RotY: turn, RotZ: -14, Ox: x, Oy: 2, Oz: z));
            }
            float ax = 8 + 3 * side;
            l.Add(new ModelBox(ax - 0.6f, 1.6f, 10, ax + 0.6f, 2.8f, 13, tile, RotY: 24 * side, Ox: ax, Oy: 2, Oz: 10));
            l.Add(new ModelBox(ax + 1.1f * side - 1.2f, 1.3f, 12.3f, ax + 1.1f * side + 1.2f, 3.2f, 15.4f, tile, RotY: -14 * side, Ox: ax + 1.1f * side, Oy: 2, Oz: 12.3f));
            l.Add(new ModelBox(8 + 1.1f * side - 0.3f, 4, 10.4f, 8 + 1.1f * side + 0.3f, 5, 11, tile));
        }
        return l;
    }
}
