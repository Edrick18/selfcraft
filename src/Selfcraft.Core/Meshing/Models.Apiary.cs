using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Formen der Imkerei (<see cref="Apiary"/>), Maße in Pixeln. Die Kleidung steht bei der übrigen (Models.FormsArmorWear.cs).</summary>
public static partial class Models
{
    private static int Ap(int k) => Apiary.Tile(k);

    /// <summary>Die Kachel mit flüssigem Honig dieser Sorte; <paramref name="meadow"/> für den gewöhnlichen.</summary>
    private static int HoneyTile(int sort, int meadow) => sort is > 0 and < Honey.Kinds ? Ap(Apiary.TileHoney0 + sort - 1) : meadow;

    /// <summary>Wie <see cref="LiquidTile(ushort)"/>, Honig in der Farbe seiner Sorte.</summary>
    private static int LiquidTile(ItemStack s) => HoneyTile(Honey.SortOf(s), LiquidTile(s.Id));

    /// <summary>Wabe, Eimer oder Tropfen einer Honigsorte: dieselbe Form in ihrer Farbe.</summary>
    private static List<ModelBox> HoneyForm(ushort item, int sort)
    {
        var form = item switch { ItemIds.Honeycomb => FdCentre(FoodHoneycomb()), ItemIds.BucketHoney => BucketForm(item), _ => DropForm(item) };
        int comb = FoodParts.Tile(FoodParts.CombFace), drip = FoodParts.Tile(FoodParts.HoneyDrip), liquid = LiquidTile(ItemIds.HoneyLiquid);
        int Swap(int tile) => tile == comb ? Ap(Apiary.TileComb0 + sort - 1) : tile == drip || tile == liquid ? HoneyTile(sort, tile) : tile;
        return [.. form.Select(b => b with { Tile = Swap(b.Tile), EndTile = Swap(b.EndTile), TopTile = Swap(b.TopTile) })];
    }

    private static IReadOnlyList<ModelBox>? ApiaryBlock(ushort id) =>
        id == BlockIds.BeeSwarm ? SwarmForm() : AutoHives.Is(id) ? Facing(Modern.FacingOf(id), AutoHiveBody(Modern.IsOn(id))) : null;

    /// <summary>Das leere Wachstuch, zweimal gefaltet; eine Ecke ist umgeschlagen.</summary>
    private static List<ModelBox> WaxClothForm()
    {
        int cloth = Ap(Apiary.TileWaxCloth), fold = Ap(Apiary.TileWaxFold);
        return
        [
            new(2, 0, 2.2f, 14, 0.8f, 13.8f, fold, TopTile: cloth), new(2.3f, 0.8f, 2, 13.8f, 1.6f, 13.5f, fold, TopTile: cloth), new(2.1f, 1.6f, 2.3f, 13.9f, 2.3f, 13.7f, fold, TopTile: cloth),
            new(13.7f, 0.1f, 2.4f, 14.2f, 2.2f, 13.6f, cloth), // der Bug der Falte
            new(8.6f, 2.3f, 8.4f, 13.7f, 2.8f, 13.5f, fold, RotX: 3, RotY: 4, Ox: 11, Oy: 2.4f, Oz: 11),
        ];
    }

    /// <summary>
    /// Eingewickeltes Essen: das Tuch ringsum hochgeschlagen, hinten übergelegt und mit einer Schnur gebunden; vorn schaut heraus, was darin ist. Kennt das Bild den
    /// Inhalt nicht (<paramref name="look"/> 0), ist es ganz eingeschlagen.
    /// </summary>
    internal static List<ModelBox> WrappedForm(ushort id, int look)
    {
        int cloth = Ap(Apiary.TileWaxCloth), fold = Ap(Apiary.TileWaxFold), cord = BlockRegistry.TileRope;
        ushort food = Wrapping.WholeIn(id) is not 0 and var own ? own : look > 0 && look <= Wrapping.Seen.Length ? Wrapping.Seen[look - 1] : (ushort)0;
        var form = food == 0 ? null : ItemForm(food) ?? ModernItemForm(food);
        const float a = 2.6f, b = 13.4f, high = 5.2f;
        var l = new List<ModelBox>
        {
            new(a, 0, a, b, 0.7f, b, cloth),
            new(a, 0.3f, a, a + 0.6f, high, b, cloth, TopTile: fold, RotZ: 5, Ox: a, Oz: 8), new(b - 0.6f, 0.3f, a, b, high, b, cloth, TopTile: fold, RotZ: -5, Ox: b, Oz: 8),
            new(a, 0.3f, a, b, high, a + 0.6f, cloth, TopTile: fold, RotX: -5, Ox: 8, Oz: a), new(a, 0.3f, b - 0.6f, b, high - 0.9f, b, cloth, TopTile: fold, RotX: 5, Ox: 8, Oz: b),
        };
        // die vier Zipfel an den Ecken
        foreach (var (x, z, turn) in new[] { (a, a, 45f), (b, a, -45f), (a, b, -45f), (b, b, 45f) })
            l.Add(new(x - 1.1f, 1.6f, z - 0.3f, x + 1.1f, high + 0.4f, z + 0.3f, fold, RotY: -turn, Ox: x, Oz: z));
        // Schnur ringsum mit Schleife vorn
        const float y = 2.3f, o = 0.22f;
        l.Add(new(a - o, y, a - o, b + o, y + 0.5f, a + 0.1f, cord));
        l.Add(new(a - o, y, b - 0.1f, b + o, y + 0.5f, b + o, cord));
        l.Add(new(a - o, y, a, a + 0.1f, y + 0.5f, b, cord));
        l.Add(new(b - 0.1f, y, a, b + o, y + 0.5f, b, cord));
        l.Add(new(7.5f, y - 0.3f, b, 8.5f, y + 0.8f, b + 0.7f, cord));
        foreach (int side in new[] { -1, 1 })
        {
            l.Add(new(8 + side * 1.6f - 1.2f, y + 0.1f, b + 0.15f, 8 + side * 1.6f + 1.2f, y + 0.9f, b + 0.5f, cord, RotZ: side * 22, Ox: 8, Oy: y));
            l.Add(new(8 + side * 0.7f - 0.2f, y - 1.9f, b + 0.15f, 8 + side * 0.7f + 0.2f, y, b + 0.45f, cord, RotZ: side * 14, Ox: 8, Oy: y));
        }
        if (form is { Count: > 0 })
        {
            // das Essen selbst, auf seine breiteste Seite gelegt und so groß, dass es das Tuch füllt
            var (x0, y0, z0, x1, y1, z1) = Bounds([.. form]);
            float w = (x1 - x0) * 16, h = (y1 - y0) * 16, d = (z1 - z0) * 16, k = MathF.Min(9.2f / MathF.Max(w, d), 7.4f / MathF.Max(h, 0.1f));
            Place(l, form, 8 - (x0 + x1) * 8 * k, MathF.Max(0.8f, high + 1.3f - h * k) - y0 * 16 * k, 8 - (z0 + z1) * 8 * k, k);
            l.Add(new(a + 0.3f, high - 0.1f, a + 0.1f, b - 0.3f, high + 0.4f, 6, cloth, RotX: 9, Ox: 8, Oy: high, Oz: a)); // hinten übergelegt
        }
        else
        {
            l.Add(new(a + 0.2f, high - 0.5f, a + 0.2f, b - 0.2f, high + 0.1f, b - 0.2f, cloth, TopTile: cloth));
            l.Add(new(a + 0.6f, high, 5.2f, b - 0.6f, high + 0.5f, b - 0.6f, fold, TopTile: cloth, RotX: 2, Ox: 8, Oy: high, Oz: 8));
            l.Add(new(5.4f, high + 0.4f, 6.4f, 10.6f, high + 0.9f, 11.6f, fold, TopTile: cloth, RotY: 45, Ox: 8, Oz: 9));
        }
        return l;
    }

    private static IReadOnlyList<ModelBox>? ApiaryItem(ushort id) =>
        id == ItemIds.Smoker ? SmokerForm() : id == ItemIds.WaxCloth ? WaxClothForm() : Wrapping.Is(id) ? WrappedForm(id, 0) : AutoHives.Is(id) ? AutoHiveItem() : ApiaryBlock(id) ?? ItemForm(id);

    /// <summary>Der Schwarm: eine Traube aus Bienen, die oben am Zweig hängt und unten spitz ausläuft; außen sitzen einzelne Bienen ab.</summary>
    private static List<ModelBox> SwarmForm()
    {
        int bees = Ap(Apiary.TileSwarm), bee = Hv(Hives.TileBee);
        var l = new List<ModelBox>();
        Octa(l, 1.5f, 14.6f, 16, bees);
        Octa(l, 2.9f, 12.6f, 14.8f, bees);
        Octa(l, 3.9f, 8.4f, 12.8f, bees);
        Octa(l, 3.2f, 6, 8.6f, bees);
        Octa(l, 2.2f, 4.2f, 6.2f, bees);
        Octa(l, 1.1f, 3, 4.4f, bees);
        foreach (var (x, y, z, turn) in new[] { (11.7f, 11.2f, 6.6f, 20f), (4.2f, 9.6f, 9.4f, -30f), (7.2f, 10.4f, 11.8f, 65f), (9.4f, 7.4f, 4.5f, 110f), (5.1f, 13.4f, 6.4f, 40f), (9.2f, 5.2f, 10.1f, 10f) })
            l.Add(MfR(x - 0.55f, y - 0.35f, z - 0.35f, x + 0.55f, y + 0.35f, z + 0.35f, bee, 0, turn, 0, x, y, z));
        return l;
    }

    /// <summary>
    /// Das Rauchgerät: ein Topf aus Blech mit zwei Reifen, oben ein kegeliger Deckel mit schräger, verrußter Tülle, vorn ein Haken, hinten der Blasebalg aus
    /// Leder zwischen zwei Brettchen.
    /// </summary>
    private static List<ModelBox> SmokerForm()
    {
        int tin = Hv(Hives.TileTin), iron = Hv(Hives.TileIron), wood = Hv(Hives.TileGrip), soot = Ap(Apiary.TileSoot), bellows = Ap(Apiary.TileBellows);
        var l = new List<ModelBox>();
        Octa(l, 2.9f, 1, 8.4f, tin);
        Octa(l, 3.15f, 1.3f, 2.1f, iron);
        Octa(l, 3.15f, 7.2f, 8, iron);
        // Deckel in drei Stufen, daraus die Tülle nach vorn oben
        Octa(l, 2.5f, 8.4f, 9.3f, tin);
        Octa(l, 1.9f, 9.3f, 10.1f, tin);
        l.Add(MfR(7, 9.4f, 7.3f, 9, 13.2f, 8.9f, tin, 0, 0, -38, 8, 9.8f, 8, soot, soot));
        l.Add(MfR(6.8f, 12.5f, 7.1f, 9.2f, 13, 9.1f, iron, 0, 0, -38, 8, 9.8f, 8));
        l.Add(new(7.6f, 8.6f, 10.4f, 8.4f, 9.2f, 11.4f, iron)); // Verschluss
        // Blasebalg: hinten am Topf ein Brettchen, das äußere steht schräg ab
        l.Add(new(4.1f, 1.6f, 5.9f, 4.7f, 8, 10.1f, wood, Grain: 1));
        l.Add(MfR(1.7f, 1.4f, 5.8f, 2.3f, 8.4f, 10.2f, wood, 0, 0, 9, 2, 1.4f, 8));
        for (int i = 0; i < 3; i++)
        {
            float x = 2.2f + i * 0.65f, wide = i == 1 ? 1.55f : 1.85f;
            l.Add(new(x, 1.8f + i * 0.05f, 8 - wide, x + 0.7f, 7.7f - i * 0.05f, 8 + wide, bellows));
        }
        l.Add(new(4.6f, 2.4f, 7.2f, 5.4f, 3.4f, 8.8f, iron)); // Düse zum Topf
        // Haken, mit dem es am Stock hängt
        l.Add(new(10.8f, 5.6f, 7.6f, 12.2f, 6.1f, 8.4f, iron));
        l.Add(new(11.7f, 3.2f, 7.6f, 12.2f, 5.7f, 8.4f, iron));
        return l;
    }
}
