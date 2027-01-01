using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Taschen und Rucksäcke (<see cref="BagBlocks"/>): am Boden, in der Hand, im Fach und am Körper. Gebaut ist alles mit dem Rücken nach −Z (dort liegt
/// die Tasche am Träger an) und der Vorderseite nach +Z, mittig um x = 8 und z = 8, der Boden bei y = 0.
/// </summary>
public static partial class Models
{
    private static readonly Dictionary<(ushort Id, bool Worn), IReadOnlyList<ModelBox>> BagCache = new();

    private static int Bg(int k) => BagBlocks.Tile(k);

    private static ModelBox BB(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int top = -1) =>
        new(x0, y0, z0, x1, y1, z1, Bg(tile), TopTile: top < 0 ? -1 : Bg(top));

    /// <summary>Ein Stück, um seine eigene Mitte gekippt (Grad um X und Z).</summary>
    private static ModelBox Tilted(ModelBox b, float rx, float rz) =>
        b with { RotX = rx, RotZ = rz, Ox = (b.X0 + b.X1) / 2, Oy = (b.Y0 + b.Y1) / 2, Oz = (b.Z0 + b.Z1) / 2 };

    private static IReadOnlyList<ModelBox>? BagsBlock(ushort id) =>
        GroundPiles.Is(id) ? [] // was auf dem Haufen liegt, zeichnet EmitGoods
        : Bags.OfBlock(id) is { } b ? StoveTurn(Modern.FacingOf(id), BagForm(b.Id)) : null;

    private static IReadOnlyList<ModelBox>? BagsItem(ushort id) => id switch
    {
        ItemIds.ReedStalk => ReedForm,
        ItemIds.SyntheticFiber => FiberForm,
        _ when GroundPiles.Is(id) => PileSign,
        _ => Bags.Of(id) is { } b ? BagForm(b.Id) : null,
    };

    /// <summary>Die Tasche, wie sie an der Figur hängt (PlayerModel.Bags.cs): um die Blockmitte, ohne den lose liegenden Riemen.</summary>
    public static MeshData BagWorn(ushort id)
    {
        var m = new MeshData();
        Emit(m, BagForm(id, worn: true), -0.5f, -0.5f, -0.5f, 1, 0);
        return m;
    }

    /// <summary>Wie weit die Tasche an der Figur reicht, in Pixeln ab der Blockecke (gekippte Teile zählen, als stünden sie gerade).</summary>
    public static ((float X, float Y, float Z) Low, (float X, float Y, float Z) High) BagBounds(ushort id)
    {
        var form = BagForm(id, worn: true);
        return ((form.Min(b => b.X0), form.Min(b => b.Y0), form.Min(b => b.Z0)), (form.Max(b => b.X1), form.Max(b => b.Y1), form.Max(b => b.Z1)));
    }

    /// <summary>Die Form einer Tasche, die Vorderseite nach +Z; <paramref name="worn"/>: ohne den Trageriemen, der sonst lose darüber liegt.</summary>
    public static IReadOnlyList<ModelBox> BagForm(ushort id, bool worn = false)
    {
        lock (Lock)
        {
            if (BagCache.TryGetValue((id, worn), out var cached)) return cached;
            var l = new List<ModelBox>();
            switch (id)
            {
                case ItemIds.Basket: BasketShape(l); break;
                case ItemIds.HidePouch: PouchShape(l, worn); break;
                case ItemIds.LinenBag: SatchelShape(l, worn); break;
                case ItemIds.Backpack: BackpackShape(l); break;
                case ItemIds.SturdyBackpack: SturdyShape(l); break;
                case ItemIds.OreBag: OreBagShape(l, BagBlocks.TileLinen, BagBlocks.TileBrass); break;
                case ItemIds.SturdyOreBag: OreBagShape(l, BagBlocks.TileLeatherDark, BagBlocks.TileTube); break;
                case ItemIds.Quiver: QuiverShape(l); break;
                case ItemIds.ToolBelt: BeltShape(l); break;
                case ItemIds.HerbBag: HerbBagShape(l, worn); break;
                case ItemIds.PackFrame: FrameShape(l); break;
                case ItemIds.SyntheticPack: SyntheticShape(l); break;
                default: VariantBag(l, id, worn); break; // Content/Variants
            }
            return BagCache[(id, worn)] = Separate(l);
        }
    }

    /// <summary>Rundes Stück um die Hochachse aus drei Quadern.</summary>
    private static void BagDrum(List<ModelBox> l, float cx, float cz, float r, float y0, float y1, int tile, int top = -1)
    {
        l.Add(BB(cx - r, y0, cz - r * 0.45f, cx + r, y1, cz + r * 0.45f, tile, top));
        l.Add(BB(cx - r * 0.45f, y0, cz - r, cx + r * 0.45f, y1, cz + r, tile, top));
        l.Add(BB(cx - r * 0.78f, y0, cz - r * 0.78f, cx + r * 0.78f, y1, cz + r * 0.78f, tile, top));
    }

    /// <summary>Offener Rand um die Mitte: vier Seiten, dazwischen sieht man hinein.</summary>
    private static void Rim(List<ModelBox> l, float x0, float z0, float x1, float z1, float y0, float y1, float wall, int tile)
    {
        l.Add(BB(x0, y0, z0, x1, y1, z0 + wall, tile));
        l.Add(BB(x0, y0, z1 - wall, x1, y1, z1, tile));
        l.Add(BB(x0, y0, z0 + wall, x0 + wall, y1, z1 - wall, tile));
        l.Add(BB(x1 - wall, y0, z0 + wall, x1, y1, z1 - wall, tile));
    }

    /// <summary>Riemen mit Schnalle, der vorn herunterhängt.</summary>
    private static void Buckle(List<ModelBox> l, float x, float y0, float y1, float z, float wide = 1, int metal = BagBlocks.TileBrass, int strap = BagBlocks.TileStrap)
    {
        l.Add(BB(x - wide / 2, y0, z, x + wide / 2, y1, z + 0.3f, strap));
        float at = y0 + (y1 - y0) * 0.35f;
        l.Add(BB(x - wide / 2 - 0.25f, at, z, x + wide / 2 + 0.25f, at + 1.1f, z + 0.5f, metal));
        l.Add(BB(x - wide / 2 + 0.15f, at + 0.3f, z + 0.2f, x + wide / 2 - 0.15f, at + 0.8f, z + 0.62f, strap));
    }

    // ---------------- Steinzeit ----------------

    /// <summary>Handkorb: nach oben weiter, offen, mit einem Henkel quer darüber.</summary>
    private static void BasketShape(List<ModelBox> l)
    {
        const int weave = BagBlocks.TileWicker, rim = BagBlocks.TileWickerRim, inside = BagBlocks.TileInside;
        l.Add(BB(4.6f, 0, 5.4f, 11.4f, 0.8f, 10.6f, rim));
        l.Add(BB(4.1f, 0.6f, 4.9f, 11.9f, 2.6f, 11.1f, weave));
        l.Add(BB(3.7f, 2.4f, 4.5f, 12.3f, 3.6f, 11.5f, weave, inside));
        Rim(l, 3.3f, 4.1f, 12.7f, 11.9f, 3.4f, 5.8f, 0.7f, weave);
        Rim(l, 3f, 3.8f, 13f, 12.2f, 5.6f, 6.5f, 1.1f, rim);
        l.Add(BB(3.55f, 2.5f, 4.35f, 12.45f, 2.9f, 11.65f, rim));
        foreach (int side in (int[])[-1, 1])
        {
            float x = 8 + side * 4.55f;
            l.Add(BB(x - 0.4f, 3.5f, 7.3f, x + 0.4f, 9, 8.7f, rim));
            float bend = 8 + side * 3.55f;
            l.Add(Tilted(BB(bend - 0.4f, 8.3f, 7.35f, bend + 0.4f, 11.5f, 8.65f, rim), 0, side * 42));
        }
        l.Add(BB(5.3f, 10.6f, 7.3f, 10.7f, 11.4f, 8.7f, rim));
        l.Add(BB(6.6f, 10.45f, 7.15f, 9.4f, 11.55f, 8.85f, BagBlocks.TileReed)); // Griff, noch einmal umwickelt
    }

    /// <summary>Fellbeutel: bauchig, am Hals mit einer Schnur zugezogen, darüber der krause Rand.</summary>
    private static void PouchShape(List<ModelBox> l, bool worn)
    {
        const int fur = BagBlocks.TileFur, skin = BagBlocks.TileLeather, cord = BagBlocks.TileStrap;
        l.Add(BB(5, 0, 5.5f, 11, 1.2f, 10.5f, fur));
        l.Add(BB(4.1f, 0.8f, 4.9f, 11.9f, 5.2f, 11.2f, fur));
        l.Add(BB(3.7f, 1.6f, 5.6f, 12.3f, 4.4f, 10.4f, fur));
        l.Add(BB(5, 5, 5.5f, 11, 6.6f, 10.5f, fur));
        l.Add(BB(6.1f, 6.4f, 6.4f, 9.9f, 7.7f, 9.6f, skin));
        l.Add(BB(5.9f, 6.75f, 6.2f, 10.1f, 7.35f, 9.8f, cord));
        l.Add(BB(5.3f, 7.6f, 5.9f, 10.7f, 8.5f, 10.1f, fur, BagBlocks.TileInside));
        foreach (var (x, z) in new[] { (5.2f, 9.5f), (7.3f, 9.9f), (9.6f, 9.3f), (5.4f, 5.7f), (9.4f, 5.9f) }) l.Add(BB(x, 8.3f, z - 0.4f, x + 1.4f, 9.1f, z + 0.5f, skin)); // Falten
        l.Add(BB(6.4f, 2.2f, 11, 9.6f, 4.6f, 11.35f, skin)); // Flicken mit Knebel
        l.Add(BB(7.1f, 3.1f, 11.3f, 8.9f, 3.6f, 11.8f, BagBlocks.TileWood));
        foreach (float x in (float[])[9.8f, 10.6f]) l.Add(BB(x, 4.2f, 9.7f, x + 0.35f, 7, 10.15f, cord)); // die Enden der Schnur
        if (!worn) Loop(l, 3.9f, 4, 11.8f, 7.6f, cord);
    }

    /// <summary>Der Trageriemen, locker über der Tasche.</summary>
    private static void Loop(List<ModelBox> l, float half, float low, float high, float z, int tile, float wide = 1.1f)
    {
        foreach (int side in (int[])[-1, 1])
        {
            float x = 8 + side * half;
            l.Add(BB(x - 0.2f, low, z - wide / 2, x + 0.2f, high - 1.7f, z + wide / 2, tile));
            float bend = 8 + side * (half - 0.8f);
            l.Add(Tilted(BB(bend - 0.2f, high - 2.2f, z - wide / 2, bend + 0.2f, high + 0.1f, z + wide / 2, tile), 0, side * 45));
        }
        l.Add(BB(8 - half + 1.5f, high - 0.45f, z - wide / 2, 8 + half - 1.5f, high - 0.05f, z + wide / 2, tile));
    }

    // ---------------- Leinen und Leder ----------------

    /// <summary>Leinentasche: flach, mit einer Klappe, zwei Riemen und einem aufgenähten Fach.</summary>
    private static void SatchelShape(List<ModelBox> l, bool worn)
    {
        const int linen = BagBlocks.TileLinen, strap = BagBlocks.TileStrap;
        l.Add(BB(3.2f, 0, 5.8f, 12.8f, 8.2f, 10.2f, linen));
        l.Add(BB(2.9f, 0.7f, 6.4f, 13.1f, 7, 9.6f, linen));
        l.Add(BB(3.1f, 0, 5.7f, 12.9f, 0.9f, 10.35f, BagBlocks.TileSeam)); // Boden mit Leder besetzt
        l.Add(BB(3, 7.6f, 5.5f, 13, 8.7f, 10.7f, linen));
        l.Add(BB(3, 3.9f, 10.2f, 13, 8.2f, 10.75f, linen));
        l.Add(BB(2.9f, 3.4f, 10.15f, 13.1f, 4.1f, 10.9f, BagBlocks.TileSeam));
        l.Add(BB(6.2f, 1.1f, 10.1f, 9.8f, 3.2f, 10.7f, linen));
        foreach (float x in (float[])[4.9f, 11.1f]) Buckle(l, x, 1.6f, 8.6f, 10.8f);
        if (!worn) Loop(l, 4.9f, 5, 12.4f, 7.9f, strap, 1.5f);
    }

    /// <summary>Saatguttasche: grünes Tuch, vorn vier kleine Fächer mit Schildchen, auf der Klappe ein Blatt.</summary>
    private static void HerbBagShape(List<ModelBox> l, bool worn)
    {
        const int cloth = BagBlocks.TileCanvas, leaf = BagBlocks.TileReed;
        l.Add(BB(3.6f, 0, 6, 12.4f, 7.4f, 9.8f, cloth));
        l.Add(BB(3.5f, 0, 5.9f, 12.5f, 0.7f, 9.95f, BagBlocks.TileStrap));
        l.Add(BB(3.4f, 6.8f, 5.7f, 12.6f, 7.8f, 10.2f, cloth));
        l.Add(BB(3.4f, 4.5f, 9.8f, 12.6f, 7.3f, 10.3f, cloth));
        l.Add(BB(3.3f, 4.1f, 9.75f, 12.7f, 4.6f, 10.45f, BagBlocks.TileSeam));
        for (int i = 0; i < 4; i++)
        {
            float x = 3.9f + i * 2.1f;
            l.Add(BB(x, 0.5f, 9.7f, x + 1.9f, 3.4f, 10.7f, BagBlocks.TileLinen, BagBlocks.TileInside));
            l.Add(BB(x + 0.4f, 1.3f, 10.6f, x + 1.5f, 2.3f, 10.85f, i % 2 == 0 ? BagBlocks.TileWood : leaf));
        }
        // Halme schauen aus zwei Fächern
        l.Add(BB(4.6f, 3.2f, 10, 5, 4.9f, 10.6f, leaf));
        l.Add(BB(10.8f, 3.2f, 10.1f, 11.2f, 4.5f, 10.6f, leaf));
        // Blatt aus hellem Garn
        l.Add(BB(7.75f, 4.9f, 10.2f, 8.25f, 7, 10.5f, leaf));
        l.Add(Tilted(BB(6.6f, 5.5f, 10.2f, 7.9f, 6.1f, 10.5f, leaf), 0, -35));
        l.Add(Tilted(BB(8.1f, 5.9f, 10.2f, 9.4f, 6.5f, 10.5f, leaf), 0, 35));
        if (!worn) Loop(l, 4.4f, 4.4f, 11.6f, 7.9f, BagBlocks.TileStrap, 1);
    }

    /// <summary>Die beiden Schulterriemen am Rücken; am Körper laufen sie über die Schultern (PlayerModel.Bags.cs).</summary>
    private static void ShoulderStraps(List<ModelBox> l, float back, float low, float high, int tile)
    {
        foreach (float x in (float[])[5.4f, 10.6f]) l.Add(BB(x - 0.7f, low, back - 0.5f, x + 0.7f, high, back + 0.2f, tile));
    }

    /// <summary>Lederrucksack: ein Sack mit Klappe, einem Fach vorn und zwei an den Seiten.</summary>
    private static void BackpackShape(List<ModelBox> l)
    {
        const int hide = BagBlocks.TileLeather, dark = BagBlocks.TileLeatherDark;
        l.Add(BB(3.6f, 0, 5, 12.4f, 9.8f, 10.4f, hide));
        l.Add(BB(3.9f, 0.8f, 4.7f, 12.1f, 8.6f, 10.9f, hide));
        l.Add(BB(3.4f, 0, 4.9f, 12.6f, 1, 10.7f, dark));
        l.Add(BB(3.2f, 9.2f, 4.7f, 12.8f, 11, 11.1f, dark));
        l.Add(BB(3.8f, 10.8f, 5.3f, 12.2f, 11.7f, 10.5f, dark));
        l.Add(BB(3.3f, 6.7f, 10.7f, 12.7f, 9.6f, 11.4f, dark));
        l.Add(BB(5.2f, 1.2f, 10.7f, 10.8f, 4.9f, 12.2f, hide));
        l.Add(BB(5, 3.9f, 10.8f, 11, 5.3f, 12.5f, dark));
        l.Add(BB(7.6f, 3.4f, 12.3f, 8.4f, 4.4f, 12.8f, BagBlocks.TileWood));
        foreach (int side in (int[])[-1, 1])
        {
            float x = side < 0 ? 2.4f : 12.2f;
            l.Add(BB(x, 1, 6, x + 1.4f, 5.2f, 9.6f, hide));
            l.Add(BB(x - 0.1f, 4.5f, 5.8f, x + 1.5f, 5.7f, 9.8f, dark));
        }
        foreach (float x in (float[])[4.4f, 11.6f]) Buckle(l, x, 5, 9.4f, 11.3f, 0.9f);
        l.Add(BB(6.7f, 11.6f, 5.4f, 9.3f, 12.4f, 6, BagBlocks.TileStrap)); // Griff
        ShoulderStraps(l, 4.6f, 1.2f, 10, BagBlocks.TileStrap);
    }

    /// <summary>Fester Lederrucksack: größer und dunkler, mit Bronze an den Ecken und einer gerollten Decke oben darauf.</summary>
    private static void SturdyShape(List<ModelBox> l)
    {
        const int hide = BagBlocks.TileLeatherDark, seam = BagBlocks.TileSeam, metal = BagBlocks.TileBrass;
        l.Add(BB(3, 0, 4.4f, 13, 10.4f, 10.8f, hide));
        l.Add(BB(2.8f, 9.6f, 4.2f, 13.2f, 11.2f, 11.5f, seam));
        l.Add(BB(2.9f, 6.4f, 10.7f, 13.1f, 9.8f, 11.7f, seam));
        foreach (float y in (float[])[1.6f, 5.2f]) l.Add(BB(2.85f, y, 4.25f, 13.15f, y + 0.9f, 10.95f, BagBlocks.TileStrap)); // Bänder rundum
        foreach (float x in (float[])[2.7f, 11.9f])
        {
            l.Add(BB(x, -0.02f, 9.7f, x + 1.4f, 1.5f, 11.05f, metal));
            l.Add(BB(x, 9.8f, 10.6f, x + 1.4f, 11.3f, 11.75f, metal));
            l.Add(BB(x, -0.02f, 4.2f, x + 1.4f, 1.5f, 5.4f, metal));
        }
        l.Add(BB(4.2f, 0.9f, 10.7f, 7.7f, 5, 12.3f, hide));
        l.Add(BB(8.3f, 0.9f, 10.7f, 11.8f, 5, 12.3f, hide));
        l.Add(BB(4, 4, 10.75f, 7.9f, 5.4f, 12.6f, seam));
        l.Add(BB(8.1f, 4, 10.75f, 12, 5.4f, 12.6f, seam));
        foreach (float x in (float[])[5.95f, 10.05f]) Buckle(l, x, 3, 5.2f, 12.45f, 0.8f);
        foreach (float x in (float[])[4.6f, 11.4f]) Buckle(l, x, 5.6f, 10.2f, 11.6f);
        // die Decke
        const float cy = 13, cz = 7.6f;
        l.Add(BB(2, cy - 1.8f, cz - 0.9f, 14, cy + 1.8f, cz + 0.9f, BagBlocks.TileLinen));
        l.Add(BB(2, cy - 0.9f, cz - 1.8f, 14, cy + 0.9f, cz + 1.8f, BagBlocks.TileLinen));
        l.Add(BB(2.05f, cy - 1.4f, cz - 1.4f, 13.95f, cy + 1.4f, cz + 1.4f, BagBlocks.TileLinen));
        foreach (float x in (float[])[4, 11])
        {
            l.Add(BB(x, cy - 2, cz - 1.05f, x + 1, cy + 2, cz + 1.05f, BagBlocks.TileStrap));
            l.Add(BB(x, cy - 1.05f, cz - 2, x + 1, cy + 1.05f, cz + 2, BagBlocks.TileStrap));
            l.Add(BB(x, cy - 1.6f, cz - 1.6f, x + 1, cy + 1.6f, cz + 1.6f, BagBlocks.TileStrap));
        }
        ShoulderStraps(l, 4.1f, 1.2f, 10.6f, BagBlocks.TileStrap);
    }

    // ---------------- Für eine Sorte ----------------

    /// <summary>Erztasche: ein runder Eimer aus festem Stoff, der Boden und die Bänder aus Bronzeblech.</summary>
    private static void OreBagShape(List<ModelBox> l, int cloth, int bronze)
    {
        BagDrum(l, 8, 8, 4.7f, 0, 1.5f, bronze);
        BagDrum(l, 8, 8, 4.4f, 1.3f, 6.6f, cloth, BagBlocks.TileInside);
        Rim(l, 4.35f, 4.35f, 11.65f, 11.65f, 6.4f, 8, 0.8f, cloth);
        Rim(l, 4.1f, 4.1f, 11.9f, 11.9f, 7.7f, 8.5f, 1.2f, BagBlocks.TileSeam);
        foreach (float x in (float[])[4.9f, 10.2f]) l.Add(BB(x, 1.2f, 3.35f, x + 0.9f, 8.1f, 12.65f, bronze)); // Bänder
        foreach (float x in (float[])[5.1f, 10.4f])
            foreach (float y in (float[])[2.2f, 4.2f, 6.2f]) l.Add(BB(x, y, 12.5f, x + 0.5f, y + 0.5f, 12.85f, BagBlocks.TileCopper));
        // Haken für den Gürtel und ein kurzer Griff
        foreach (float x in (float[])[5.4f, 10.6f]) l.Add(BB(x - 0.5f, 7.6f, 3.7f, x + 0.5f, 10.2f, 4.3f, BagBlocks.TileStrap));
        l.Add(BB(4.9f, 9.7f, 3.6f, 11.1f, 10.6f, 4.4f, BagBlocks.TileStrap));
    }

    /// <summary>Köcher: eine Röhre aus Fell über einem Stock, oben und unten mit Leder gefasst; innen mit Gras gepolstert.</summary>
    private static void QuiverShape(List<ModelBox> l)
    {
        const int fur = BagBlocks.TileFur, hide = BagBlocks.TileLeather, cord = BagBlocks.TileStrap;
        BagDrum(l, 8, 8, 2.2f, 0, 1.6f, hide);
        BagDrum(l, 8, 8, 2.4f, 1.4f, 10.4f, fur, BagBlocks.TileReed);
        Rim(l, 5.7f, 5.7f, 10.3f, 10.3f, 10.2f, 12.6f, 0.6f, hide);
        Rim(l, 5.5f, 5.5f, 10.5f, 10.5f, 12, 12.8f, 0.9f, BagBlocks.TileSeam);
        l.Add(BB(6.5f, 10.3f, 6.6f, 7.1f, 11.6f, 7.2f, BagBlocks.TileReed));
        l.Add(BB(8.6f, 10.3f, 8.3f, 9.2f, 11.9f, 8.9f, BagBlocks.TileReed));
        l.Add(BB(10.2f, 0.4f, 7.6f, 11, 14, 8.4f, BagBlocks.TileWood));
        foreach (float y in (float[])[2.6f, 6, 9.4f]) l.Add(BB(5.5f, y, 5.5f, 11.2f, y + 0.6f, 10.5f, cord));
        l.Add(BB(7.5f, 2.8f, 5, 8.5f, 11, 5.6f, cord)); // der Riemen
        foreach (float x in (float[])[6.5f, 7.4f, 8.3f]) l.Add(BB(x, 4.2f, 10.3f, x + 0.35f, 6.2f, 10.6f, hide)); // Fransen
    }

    /// <summary>Werkzeuggürtel: im Bogen abgelegt, vorn die Schnalle, daran Schlaufen und eine kleine Tasche.</summary>
    private static void BeltShape(List<ModelBox> l)
    {
        const int hide = BagBlocks.TileLeather, seam = BagBlocks.TileSeam, copper = BagBlocks.TileCopper;
        const float y0 = 1.3f, y1 = 3.4f;
        l.Add(BB(3.4f, y0, 3.6f, 12.6f, y1, 4.3f, hide));
        l.Add(BB(3.4f, y0, 11.7f, 12.6f, y1, 12.4f, seam));
        l.Add(BB(2, y0, 5, 2.7f, y1, 11, hide));
        l.Add(BB(13.3f, y0, 5, 14, y1, 11, hide));
        foreach (var (x, z, turn) in new[] { (2.95f, 4.35f, 45f), (13.05f, 4.35f, -45f), (2.95f, 11.65f, -45f), (13.05f, 11.65f, 45f) })
            l.Add(new ModelBox(x - 1.1f, y0 + 0.02f, z - 0.35f, x + 1.1f, y1 - 0.02f, z + 0.35f, Bg(hide), RotY: turn, Ox: x, Oy: 2, Oz: z));
        l.Add(BB(6.6f, 1, 12.1f, 9.4f, 3.7f, 12.8f, copper)); // Schnalle
        l.Add(BB(7.2f, 1.6f, 12.5f, 8.8f, 3.1f, 13, BagBlocks.TileInside));
        l.Add(BB(7.8f, 1.5f, 12.7f, 8.2f, 3.2f, 13.15f, copper));
        // Tasche links, Schlaufen rechts, hinten die Scheide
        l.Add(BB(3.1f, 0, 12.2f, 5.9f, 3.9f, 13.8f, hide));
        l.Add(BB(2.9f, 2.4f, 12.3f, 6.1f, 4.3f, 14.1f, seam));
        l.Add(BB(4.2f, 2, 14, 4.8f, 2.8f, 14.35f, BagBlocks.TileBrass));
        foreach (float x in (float[])[10.1f, 11.7f]) Rim(l, x, 12.2f, x + 1.3f, 13.5f, 0.9f, 2.9f, 0.3f, BagBlocks.TileStrap);
        l.Add(BB(5.8f, 0, 2.4f, 8.2f, 4.1f, 3.8f, hide, BagBlocks.TileInside));
        l.Add(BB(10, 0.3f, 2.7f, 11.2f, 4, 3.8f, BagBlocks.TileStrap, BagBlocks.TileInside));
    }

    // ---------------- Industrie und Moderne ----------------

    /// <summary>Tragegestell: gebogenes Stahlrohr mit einem Brett aus Rohren unten, darauf ein großer Leinensack in Riemen.</summary>
    private static void FrameShape(List<ModelBox> l)
    {
        const int tube = BagBlocks.TileTube, linen = BagBlocks.TileLinen, strap = BagBlocks.TileStrap;
        foreach (float x in (float[])[3.2f, 12])
        {
            l.Add(BB(x, 0, 4.4f, x + 0.8f, 14.4f, 5.2f, tube));
            l.Add(BB(x, 1.2f, 5, x + 0.8f, 2, 11.4f, tube));
            l.Add(Tilted(BB(x + 0.05f, 1.1f, 10.9f, x + 0.75f, 4.2f, 11.6f, tube), 20, 0));
        }
        foreach (float y in (float[])[1.2f, 8, 14.2f]) l.Add(BB(3.2f, y, 4.45f, 12.8f, y + 0.8f, 5.15f, tube));
        l.Add(BB(3.2f, 1.2f, 10.8f, 12.8f, 2, 11.5f, tube));
        l.Add(BB(3.4f, 1.9f, 5.2f, 12.6f, 11, 10.7f, linen));
        l.Add(BB(3.9f, 2.4f, 5.3f, 12.1f, 10.2f, 11.2f, linen));
        l.Add(BB(3, 3, 5.7f, 13, 9.6f, 10.2f, linen));
        l.Add(BB(4.4f, 10.8f, 5.6f, 11.6f, 12.2f, 10.2f, linen));
        l.Add(BB(5.6f, 12, 6.5f, 10.4f, 13, 9.3f, linen)); // oben zugebunden
        l.Add(BB(5.4f, 11.9f, 6.3f, 10.6f, 12.4f, 9.5f, strap));
        foreach (float y in (float[])[4, 7.6f]) l.Add(BB(2.8f, y, 5.1f, 13.2f, y + 0.9f, 11.45f, strap));
        foreach (float y in (float[])[4, 7.6f]) l.Add(BB(7.4f, y - 0.2f, 11.3f, 8.8f, y + 1.1f, 11.75f, BagBlocks.TileTube));
        ShoulderStraps(l, 4.3f, 2, 13, strap);
    }

    /// <summary>Kunstfaserrucksack: beschichtetes Tuch, dunkler Boden, Gurte zum Zusammenziehen, ein Leuchtstreifen und Netze an den Seiten.</summary>
    private static void SyntheticShape(List<ModelBox> l)
    {
        const int cloth = BagBlocks.TileSynthetic, dark = BagBlocks.TileSyntheticDark, web = BagBlocks.TileWebbing, steel = BagBlocks.TileTube;
        l.Add(BB(3.4f, 0.3f, 4.8f, 12.6f, 11.4f, 10.2f, cloth));
        l.Add(BB(3, 2.4f, 5.2f, 13, 10.4f, 9.8f, cloth));
        l.Add(BB(3.2f, 0, 4.7f, 12.8f, 2.6f, 10.8f, dark));
        l.Add(BB(3.1f, 11.2f, 4.7f, 12.9f, 12.6f, 10.8f, dark));
        l.Add(BB(3.7f, 12.4f, 5.2f, 12.3f, 13.6f, 10.2f, cloth)); // Deckelfach
        l.Add(BB(3.9f, 12.8f, 10.1f, 12.1f, 13.1f, 10.4f, steel)); // sein Reißverschluss
        l.Add(BB(4.4f, 2.2f, 10.1f, 11.6f, 8.2f, 11.8f, cloth));
        l.Add(BB(4.8f, 7.9f, 10.1f, 11.2f, 8.9f, 11.4f, dark));
        l.Add(BB(4.3f, 6.3f, 11.6f, 11.7f, 6.6f, 12, steel));
        l.Add(BB(4.35f, 3.2f, 11.6f, 11.65f, 4, 11.95f, BagBlocks.TileReflect));
        foreach (float x in (float[])[4.7f, 11.3f])
        {
            l.Add(BB(x - 0.4f, 8.6f, 10.7f, x + 0.4f, 12.8f, 11.1f, web));
            l.Add(BB(x - 0.65f, 9.4f, 10.75f, x + 0.65f, 10.5f, 11.35f, dark));
        }
        foreach (float x in (float[])[2.1f, 12.6f])
        {
            l.Add(BB(x, 0.6f, 6, x + 1.3f, 4.2f, 9.2f, dark, BagBlocks.TileInside));
            l.Add(BB(x - 0.1f, 3.9f, 5.8f, x + 1.4f, 4.5f, 9.4f, web));
        }
        l.Add(BB(2.2f, 1.2f, 6.6f, 3.2f, 6.6f, 8.6f, BagBlocks.TileTube)); // Trinkflasche im linken Netz
        l.Add(BB(2.45f, 6.5f, 7, 3, 7.3f, 8.2f, dark));
        foreach (float y in (float[])[5.2f, 9]) l.Add(BB(2.85f, y, 5, 13.15f, y + 0.5f, 10.35f, web));
        l.Add(BB(6.8f, 13.4f, 5.2f, 9.2f, 14.2f, 5.7f, web));
        ShoulderStraps(l, 4.4f, 1.4f, 12, dark);
    }

    // ---------------- Rohstoffe ----------------

    /// <summary>Ein Bündel Schilfhalme, unten schräg geschnitten.</summary>
    private static IReadOnlyList<ModelBox> ReedForm => field ??= Separate(
    [
        Tilted(BB(6.2f, 0.4f, 7.2f, 7.1f, 15.2f, 8.1f, BagBlocks.TileReed), 3, 7), Tilted(BB(8.9f, 0.8f, 7.4f, 9.8f, 15.6f, 8.3f, BagBlocks.TileReed), -4, -8),
        BB(7.5f, 0, 7.5f, 8.5f, 14.6f, 8.5f, BagBlocks.TileReed), Tilted(BB(7, 0.6f, 8.4f, 7.9f, 13.8f, 9.3f, BagBlocks.TileReed), -6, 4),
        Tilted(BB(8.2f, 0.3f, 6.6f, 9, 13.2f, 7.4f, BagBlocks.TileReed), 6, -3), BB(6.5f, 6.4f, 6.5f, 9.6f, 7.2f, 9.4f, BagBlocks.TileWickerRim),
    ]);

    /// <summary>Garn aus Kunstfaser auf seiner Spule.</summary>
    private static IReadOnlyList<ModelBox> FiberForm => field ??= Separate(BuildFiber());

    private static List<ModelBox> BuildFiber()
    {
        var l = new List<ModelBox>();
        BagDrum(l, 8, 8, 4.4f, 1.6f, 2.8f, BagBlocks.TileSyntheticDark);
        BagDrum(l, 8, 8, 3.7f, 2.7f, 11.3f, BagBlocks.TileYarn);
        BagDrum(l, 8, 8, 4, 4.4f, 9.6f, BagBlocks.TileYarn);
        BagDrum(l, 8, 8, 4.4f, 11.2f, 12.4f, BagBlocks.TileSyntheticDark);
        BagDrum(l, 8, 8, 1.4f, 12.2f, 13.2f, BagBlocks.TileInside);
        l.Add(Tilted(BB(11.4f, 1.4f, 9.4f, 11.8f, 5.6f, 9.8f, BagBlocks.TileYarn), 0, 12));
        return l;
    }
}
