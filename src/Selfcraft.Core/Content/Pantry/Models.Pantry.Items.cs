using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using House = Selfcraft.Core.Content.HousePack;
using T = Selfcraft.Core.Content.PantryTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Die losen Dinge des Pakets Pantry in Hand, Fach und am Boden, um die Blockmitte gebaut. Maße in Pixeln.</summary>
public static partial class Models
{
    internal static IReadOnlyList<ModelBox>? PantryThing(ushort id)
    {
        var l = new List<ModelBox>();
        switch (id)
        {
            case PantryIds.Cherries:
                foreach (var (x, y, z, r) in ((float, float, float, float)[])[(5, 1.5f, 6.4f, 1.6f), (8.2f, 1.45f, 5.2f, 1.5f), (11.2f, 1.5f, 6.8f, 1.6f), (6.6f, 1.5f, 9.6f, 1.55f), (10, 1.5f, 9.8f, 1.6f), (7, 4, 7.2f, 1.5f), (9.8f, 4, 7.9f, 1.5f), (8.3f, 6.2f, 7.5f, 1.4f)])
                {
                    PnBerry(l, x, y, z, r, Pn(T.CherryRed), x * 20);
                    l.Add(LsTurned(x, y + r * 0.97f, z, r * 0.24f, 0.16f, r * 0.24f, Pn(T.Bark)));
                }
                PnLeaf(l, 9, 6.6f, 8, 6.5f, 3, 24, 60, 22, Pn(T.CoffeeLeaf), 3);
                PnLeaf(l, 7.6f, 6.4f, 7.6f, 5.6f, 2.6f, 18, 220, 24, Pn(T.CoffeeLeaf), 3);
                break;
            case PantryIds.WashedBeans: BeanHeap(l, T.WetBeans); break;
            case PantryIds.GreenCoffee: BeanHeap(l, T.Beans); break;
            case >= PantryIds.RoastLight and <= PantryIds.RoastDark: BeanHeap(l, T.Beans + 1 + id - PantryIds.RoastLight); break;
            case PantryIds.Burnt: BeanHeap(l, T.Beans + 4); break;
            case PantryIds.Fermented: BeanHeap(l, T.WetBeans, 1.25f, T.CocoaRaw); break;
            case PantryIds.CocoaBeans: BeanHeap(l, T.CocoaRaw, 1.25f); break;
            case PantryIds.RoastedCocoa: BeanHeap(l, T.CocoaRoast, 1.25f); break;
            case >= PantryIds.GroundLight and <= PantryIds.GroundDark:
                MfHeap(l, 31 + id, 8, 8, 0, 5.4f, 6, Pn(T.Powder + id - PantryIds.GroundLight), 0.85f);
                l.Add(LsTurned(10.4f, 3.4f, 9.4f, 1.3f, 0.3f, 1.7f, PnWood, rx: -18, ry: 35)); // ein Holzlöffel steckt darin
                PnRod(l, 11.2f, 3.9f, 10.6f, 14.4f, 7.4f, 14.2f, 0.4f, PnWood);
                break;
            case PantryIds.Grounds: // ausgeklopfter Presskuchen, an einer Seite zerbröselt
                PnDisc(l, 7.6f, 7.8f, 4.4f, 0, 1.8f, Pn(T.Powder + 2));
                PnDisc(l, 7.6f, 7.8f, 3.9f, 1.75f, 2.2f, Pn(T.Powder + 2));
                MfHeap(l, 91, 12, 10.6f, 0, 2.3f, 2, Pn(T.Powder + 2), 0.7f);
                break;
            case PantryIds.Pod: LyingPod(l); break;
            case PantryIds.CocoaMass: // in Brocken gebrochene Masse
                l.Add(LsTurned(6.8f, 1.7f, 7.4f, 3.9f, 1.7f, 3.3f, Pn(T.Dark), ry: 12));
                l.Add(LsTurned(6.4f, 3.5f, 7, 3, 0.45f, 2.5f, Pn(T.Dark), ry: 20, rz: 4));
                l.Add(LsTurned(11.8f, 1.2f, 9.8f, 1.7f, 1.2f, 2, Pn(T.Dark), ry: 48, rx: 8));
                l.Add(LsTurned(8.6f, 0.9f, 12.2f, 1.4f, 0.9f, 1.1f, Pn(T.Dark), ry: -24));
                break;
            case PantryIds.BarDark: ChocolateBar(l, T.Dark, Ck(Clutter.TileRust)); break;
            case PantryIds.BarMilk: ChocolateBar(l, T.MilkChoc, Hs(House.TileTowel)); break;
            case >= PantryIds.PralineNut and <= PantryIds.PralinePlain:
                int filling = id == PantryIds.PralinePlain ? 0 : id - PantryIds.PralineNut + 1;
                foreach (var (x, z) in ((float, float)[])[(5, 5.2f), (10.8f, 4.9f), (5.4f, 10.8f), (11.1f, 10.9f)])
                {
                    for (int i = 0; i < 10; i++) l.Add(new(x - 0.75f, 0, z + 1.95f, x + 0.75f, 1.5f, z + 2.12f, Pn(T.Filter), RotX: 14, RotY: i * 36, Ox: x, Oy: 0, Oz: z)); // gefälteltes Papier
                    SteamRound(l, 1, 0.2f, 2.3f, x, z, 1.95f, Pn(T.Dark));
                    SteamRound(l, 1, 2.3f, 2.85f, x, z, 1.35f, Pn(T.Dark));
                    if (filling > 0) Topping(l, x, 3, z, filling);
                    else l.Add(LsTurned(x, 2.9f, z, 0.9f, 0.14f, 0.2f, Pn(T.MilkChoc), ry: 35));
                }
                break;
            case PantryIds.MoltenDark or PantryIds.MoltenMilk: // in einem Blatt Papier zerlaufen
                int soft = Pn(id == PantryIds.MoltenDark ? T.Dark : T.MilkChoc);
                l.Add(LsTurned(8, 0.25f, 8, 6.4f, 0.15f, 5.2f, Pn(T.Filter), ry: 8));
                PnDisc(l, 7.6f, 8, 3.9f, 0.35f, 1, soft);
                PnDisc(l, 10.4f, 9.2f, 2.3f, 0.34f, 0.85f, soft);
                l.Add(LsTurned(7, 1.2f, 7.4f, 2.2f, 0.45f, 1.5f, soft, ry: 24, rz: 5));
                break;
            case PantryIds.CaneStalk:
                foreach (var (x, y, turn, len) in ((float, float, float, float)[])[(5.4f, 1.1f, 3, 15), (8, 1.15f, -2, 14), (10.6f, 1.1f, 1, 15.4f), (6.8f, 3, 2, 14.4f), (9.4f, 3, -3, 14.6f)])
                {
                    var part = new List<ModelBox>();
                    SteamRound(part, 1, -len / 2, len / 2, 0, 0, 1.1f, Pn(T.CaneStem));
                    SteamRound(part, 1, len / 2 - 0.05f, len / 2 + 0.12f, 0, 0, 0.9f, Pn(T.Pulp));
                    l.AddRange(Tipped(part, 90, turn, 0, 0, 0, 0, x, y, 8));
                }
                foreach (float z in (float[])[4.6f, 11.4f])
                {
                    l.Add(LsBox(4, 1.9f, z, 12, 2.3f, z + 0.6f, Ck(Clutter.TileRope)));
                    l.Add(LsTurned(8, 4.3f, z + 0.3f, 2.9f, 0.2f, 0.35f, Ck(Clutter.TileRope)));
                    foreach (int side in (int[])[-1, 1]) l.Add(LsTurned(8 + side * 3.6f, 2.6f, z + 0.3f, 0.2f, 1.9f, 0.34f, Ck(Clutter.TileRope), rz: side * 24));
                }
                break;
            case PantryIds.SugarBeet:
            {
                var part = new List<ModelBox>();
                PnTurned(part, 0, 0, Pn(T.BeetRoot), (-7.6f, 0.3f), (-5.4f, 0.9f), (-3, 2), (-0.6f, 3.2f), (1.8f, 3.9f), (3.4f, 3.6f), (4.4f, 2.5f));
                for (int i = 0; i < 6; i++) PnLeaf(part, 0, 4.2f, 0, 3.6f + i % 3, 1.5f, 66 - i % 2 * 18, i * 60, 16, Pn(T.BeetLeaf), 2);
                l.AddRange(Tipped(part, 0, 0, -62, 0, 0, 0, 8.4f, 4.2f, 8));
                break;
            }
            case PantryIds.BeetSeeds: // knubbelige Samenknäuel
                MfHeap(l, 61, 8, 8, 0, 3.2f, 2, Pn(T.Bark), 0.6f);
                for (int i = 0; i < 12; i++) PnBerry(l, 8 + MathF.Cos(i * 2.4f) * (0.6f + i * 0.32f), 1.3f - i * 0.05f, 8 + MathF.Sin(i * 2.4f) * (0.6f + i * 0.32f), 0.62f, Pn(T.Bark), i * 23);
                break;
            case PantryIds.Sugar:
                MfHeap(l, 51, 8, 8, 0, 5.2f, 6, Pn(T.Sugar), 0.85f);
                for (int i = 0; i < 10; i++) l.Add(LsTurned(8 + MathF.Cos(i * 2.4f) * (2 + i * 0.35f), 3.6f - i * 0.28f, 8 + MathF.Sin(i * 2.4f) * (2 + i * 0.35f), 0.42f, 0.42f, 0.42f, Pn(T.Sugar), rx: i * 37, ry: i * 51));
                break;
            case PantryIds.SugarLoaf: // der Kegel, unten in blaues Papier geschlagen
                PnTurned(l, 8, 8, Pn(T.Loaf), (0.2f, 4.15f), (3, 3.85f), (11.6f, 1.95f), (13.5f, 1.3f), (14.4f, 0.5f));
                PnWall(l, 8, 8, 0.25f, Hs(House.TileRim), (0, 4.45f), (3.2f, 4.15f), (5, 3.8f));
                l.Add(LsTurned(8, 2.6f, 8, 4.4f, 0.16f, 1.84f, Ck(Clutter.TileRope)));
                l.Add(LsTurned(8, 2.6f, 8, 1.84f, 0.16f, 4.4f, Ck(Clutter.TileRope)));
                break;
            case PantryIds.Caramels: Candies(l, T.Amber); break;
            case PantryIds.HerbCandy: Candies(l, T.HerbSweet); break;
            case PantryIds.FruitCandy: Candies(l, T.RedSweet); break;
            case PantryIds.CandiedFruit:
                foreach (var (x, y, z, r) in ((float, float, float, float)[])[(5.2f, 1.6f, 6, 1.7f), (9, 1.5f, 5, 1.6f), (11.6f, 1.6f, 8.4f, 1.7f), (7.4f, 1.6f, 9.8f, 1.7f), (8.4f, 4, 7.4f, 1.6f)]) PnBerry(l, x, y, z, r, Pn(T.Crust), x * 31);
                l.Add(LsTurned(11, 0.9f, 11.8f, 2, 0.5f, 1, Pn(T.Crust), ry: 30));
                l.Add(LsTurned(4.4f, 0.9f, 10.6f, 2, 0.5f, 0.9f, Pn(T.Amber), ry: -50));
                break;
            case PantryIds.VinegarPickles: PickleJar(l); break;
            case PantryIds.Salad: SaladBowl(l); break;
            default: return null;
        }
        return SeparateThin(FdCentre(l));
    }

    private static void BeanHeap(List<ModelBox> l, int tile, float size = 1, int mixed = -1)
    {
        MfHeap(l, 17 + tile, 8, 8, 0, 5, 4, Pn(tile), 0.9f);
        for (int i = 0; i < 17; i++) // einzelne Bohnen obenauf und am Rand
        {
            float d = 0.4f + MathF.Sqrt(i) * 1.36f, y = MathF.Max(0.45f, 4.1f - d * 0.72f);
            Bean(l, 8 + MathF.Cos(i * 2.4f) * d, y, 8 + MathF.Sin(i * 2.4f) * d, 0.95f * size, i * 67, Pn(mixed >= 0 && i % 3 == 0 ? mixed : tile));
        }
    }

    private static void LyingPod(List<ModelBox> l)
    {
        var part = new List<ModelBox>();
        PodShape(part, 0, 7, 0, 2, Pn(T.PodRipe), 0);
        PnRod(part, 0, 6.8f, 0, 0.5f, 8.6f, 0, 0.45f, Pn(T.Bark));
        l.AddRange(Tipped(part, 84, 32, 0, 0, 0, 0, 7, 4, 7));
    }

    private static void ChocolateBar(List<ModelBox> l, int tile, int wrap)
    {
        l.Add(LsBox(3.6f, 0.3f, 1.4f, 12.4f, 1.1f, 14.6f, Pn(tile)));
        for (int r = 0; r < 6; r++)
        for (int c = 0; c < 3; c++) l.Add(LsBox(3.9f + c * 2.8f, 1, 1.7f + r * 2.16f, 6.5f + c * 2.8f, 1.6f, 3.6f + r * 2.16f, Pn(tile)));
        l.Add(LsBox(3.3f, 0, 7.6f, 12.7f, 1.85f, 14.9f, wrap));
        l.Add(LsBox(3.45f, 0.1f, 6.9f, 12.55f, 1.75f, 7.7f, Pn(T.Steel))); // Stanniol schaut vor
        l.Add(LsTurned(8, 1.9f, 11.2f, 3, 0.08f, 1.6f, Pn(T.Filter)));
    }

    private static void Candies(List<ModelBox> l, int tile)
    {
        foreach (var (x, y, z, turn) in ((float, float, float, float)[])[(5, 1, 5.4f, 10), (8.6f, 1, 4.6f, 48), (11.6f, 1, 7, 80), (5.6f, 1, 9.4f, 130), (9.4f, 1, 10.6f, 24), (8, 2.9f, 7.4f, 64)])
        {
            l.Add(LsTurned(x, y, z, 1.35f, 1, 1.35f, Pn(tile), ry: turn));
            l.Add(LsTurned(x, y, z, 1.25f, 0.8f, 1.25f, Pn(tile), ry: turn + 45));
            if ((int)(x * 10) % 2 != 0) continue;
            foreach (int side in (int[])[-1, 1]) // jedes zweite ist in Papier gedreht
            {
                float a = (turn + 90) * MathF.PI / 180;
                l.Add(LsTurned(x + MathF.Sin(a) * side * 2, y, z + MathF.Cos(a) * side * 2, 0.9f, 0.5f, 0.8f, Pn(T.Filter), ry: turn));
            }
        }
    }

    /// <summary>Steinguttopf mit Gemüse in Essig, oben offen.</summary>
    private static void PickleJar(List<ModelBox> l)
    {
        int glass = PnGlass;
        PnPlate(l, 8, 8, 4.1f, 0, 0.5f, glass);
        PnWall(l, 8, 8, 0.3f, glass, (0.3f, 4.2f), (4, 4.3f), (8.2f, 4.2f), (9.6f, 3.6f));
        LsRing(l, 3.75f, 0.45f, 9.5f, 10.5f, 8, glass);
        PnDisc(l, 8, 8, 3.8f, 0.5f, 1.3f, Pn(T.Vinegar));
        int orange = Pn(T.PodRipe), pale = Pn(T.BeetRoot), green = Pn(T.YoungLeaf);
        for (int i = 0; i < 18; i++) // Möhrenscheiben, Zwiebelringe, Kohl und ein paar Kräuter, in Lagen
        {
            float y = 1.5f + i / 6 * 2.4f + i % 6 * 0.3f, a = i * 2.4f, d = i % 3 * 1.2f + 0.5f, x = 8 + MathF.Cos(a) * d, z = 8 + MathF.Sin(a) * d;
            l.Add(LsTurned(x, y, z, 1.2f, 0.35f, 1.2f, i % 3 == 0 ? orange : i % 3 == 1 ? pale : green, rx: i * 23 % 40 - 20, ry: i * 41));
        }
        PnDisc(l, 8, 8, 3.7f, 8.2f, 8.7f, Pn(T.Vinegar));
        l.Add(LsTurned(8, 10.1f, 8, 4.05f, 0.18f, 1.68f, Ck(Clutter.TileRope)));
        l.Add(LsTurned(8, 10.1f, 8, 1.68f, 0.18f, 4.05f, Ck(Clutter.TileRope)));
    }

    private static void SaladBowl(List<ModelBox> l)
    {
        int clay = BlockRegistry.TileFiredClay;
        PnPlate(l, 8, 8, 2.9f, 0, 0.7f, clay);
        PnWall(l, 8, 8, 0.6f, clay, (0.5f, 3), (1.6f, 4.2f), (2.8f, 5.2f), (4.2f, 5.8f));
        PnDisc(l, 8, 8, 4.9f, 2, 3.1f, Pn(T.CoffeeLeaf));
        for (int i = 0; i < 15; i++) PnLeaf(l, 8 + MathF.Cos(i * 2.4f) * i * 0.24f, 3.1f + (15 - i) * 0.08f, 8 + MathF.Sin(i * 2.4f) * i * 0.24f, 3.2f, 2.6f, 26, i * 137, 20, Pn(i % 3 == 0 ? T.YoungLeaf : T.BeetLeaf), 2);
        foreach (var (x, z) in ((float, float)[])[(6.2f, 7), (9.8f, 6.4f), (8.4f, 10), (5.6f, 9.8f), (11, 9)]) l.Add(LsTurned(x, 4.6f, z, 0.85f, 0.22f, 0.85f, Pn(T.PodRipe), rx: 18, ry: x * 40));
        for (int i = 0; i < 4; i++) l.Add(LsTurned(7 + i * 0.9f, 4.9f, 8.6f - i * 0.8f, 1, 0.14f, 0.24f, Pn(T.Blossom), ry: i * 47, rz: 12));
    }
}
