using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Salz und Gepökeltes
public static partial class Models
{
    private static int LrTile(int k) => Larder.TileOf(k);

    private static IReadOnlyList<ModelBox>? SaltBlock(ushort id) => Larder.IsSaltPan(id) ? SaltPan(id, -16) : null;

    private static IReadOnlyList<ModelBox>? SaltItem(ushort id) => id switch
    {
        ItemIds.Salt => SaltHeap(),
        ItemIds.SaltLump => SaltLump(),
        ItemIds.BrineLiquid => DropForm(id),
        ItemIds.BucketBrine => BucketForm(id),
        ItemIds.CuredMeat => FdCentre(CuredMeat()),
        ItemIds.CuredFish => FdCentre(CuredFish()),
        ItemIds.PickledVegetables => FdCentre(Crock(kraut: false)),
        ItemIds.Sauerkraut => FdCentre(Crock(kraut: true)),
        _ when Larder.IsSaltPan(id) => FdCentre(SaltPan(id, -7)), // halbe Beine: so bleibt sie in der Hand etwa einen Block groß, und der Boden liegt über der Faust
        _ => null,
    };

    // ---------------- Salz und Steinsalz ----------------

    /// <summary>Ein Häufchen Salz; obenauf ein paar grobe Würfel, wie Salz kristallisiert.</summary>
    private static List<ModelBox> SaltHeap()
    {
        var l = new List<ModelBox>();
        int salt = LrTile(Larder.TileSalt);
        MfHeap(l, 331, 8, 8, 5, 4.6f, 5, salt);
        foreach (var (x, y, z, s, turn) in new[] { (6.4f, 7.9f, 9.4f, 1.5f, 24f), (9.8f, 7.2f, 9.2f, 1.7f, -18f), (8.2f, 9.2f, 7.4f, 1.3f, 40f), (10.6f, 6f, 6.4f, 1.3f, 12f), (5f, 6.2f, 7.4f, 1.2f, -30f),
                     (12.6f, 5f, 10.2f, 1.4f, 32f), (4f, 5f, 11.4f, 1.1f, -12f) })
            l.Add(SaltCube(x, y, z, s, turn));
        return l;
    }

    private static ModelBox SaltCube(float x, float y, float z, float s, float turn) =>
        new(x - s / 2, y, z - s / 2, x + s / 2, y + s, z + s / 2, LrTile(Larder.TileSalt), RotX: turn * 0.3f, RotY: turn, Ox: x, Oy: y, Oz: z);

    /// <summary>Steinsalzbrocken: ein kantiger rosa Klotz mit abgesprungenen Ecken und ein Splitter daneben.</summary>
    private static List<ModelBox> SaltLump()
    {
        var l = new List<ModelBox>();
        int pink = LrTile(Larder.TileSaltLump), rock = LrTile(Larder.TileRockSalt);
        // Steinsalz bricht in Würfel und Platten: gerade Kanten, wenig verdreht
        l.Add(new(4.4f, 4.4f, 5f, 10.4f, 9.6f, 10.6f, pink, RotY: 14, Ox: 8, Oz: 8));
        l.Add(new(5.6f, 5f, 4f, 12.2f, 8.4f, 9.4f, rock, RotY: 14, Ox: 8, Oz: 8));
        l.Add(new(5.2f, 9f, 6f, 8.8f, 11f, 9.8f, pink, RotX: -4, RotY: 26, RotZ: 6, Ox: 7, Oy: 9, Oz: 8));
        l.Add(new(3.6f, 4.4f, 8.4f, 6.8f, 7.4f, 12f, pink, RotY: -10, Ox: 5, Oz: 10));
        l.Add(new(11.2f, 4.4f, 9.6f, 13.6f, 6.4f, 12f, pink, RotY: 38, Ox: 12.4f, Oz: 10.8f));
        return l;
    }

    // ---------------- Siedepfanne ----------------

    /// <summary>Boden der Pfanne (Oberseite) und wie hoch das Wasser darin höchstens steht.</summary>
    private const float BoilFloor = 1, BoilFull = 3.9f;

    /// <summary>
    /// Siedepfanne: eine flache Wanne aus vier genieteten Blechen mit umgeschlagenem Rand und zwei Griffen, unten verrußt. Vier schräge Beine
    /// stehen ab <paramref name="foot"/> neben dem Feuer.
    /// </summary>
    private static List<ModelBox> SaltPan(ushort id, float foot)
    {
        int metal = LrTile(Modern.ItemOf(id) == Larder.BronzePan ? Larder.TilePanBronze : Larder.TilePanCopper), soot = LrTile(Larder.TilePanSoot);
        var l = new List<ModelBox>
        {
            new(1.6f, 0, 1.6f, 14.4f, 0.5f, 14.4f, soot),
            new(1.2f, 0.5f, 1.2f, 14.8f, BoilFloor, 14.8f, metal),
            // Wände, nach oben eine Stufe weiter
            new(1.2f, BoilFloor, 0.9f, 14.8f, 2.8f, 1.6f, metal), new(1.2f, BoilFloor, 14.4f, 14.8f, 2.8f, 15.1f, metal),
            new(0.9f, BoilFloor, 0.9f, 1.6f, 2.8f, 15.1f, metal), new(14.4f, BoilFloor, 0.9f, 15.1f, 2.8f, 15.1f, metal),
            new(0.6f, 2.8f, 0.5f, 15.4f, 4.4f, 1.2f, metal), new(0.6f, 2.8f, 14.8f, 15.4f, 4.4f, 15.5f, metal),
            new(0.5f, 2.8f, 0.5f, 1.2f, 4.4f, 15.5f, metal), new(14.8f, 2.8f, 0.5f, 15.5f, 4.4f, 15.5f, metal),
            // umgeschlagener Rand
            new(0.1f, 4.2f, 0.1f, 15.9f, 4.9f, 1.3f, metal), new(0.1f, 4.2f, 14.7f, 15.9f, 4.9f, 15.9f, metal),
            new(0.1f, 4.2f, 1.3f, 1.3f, 4.9f, 14.7f, metal), new(14.7f, 4.2f, 1.3f, 15.9f, 4.9f, 14.7f, metal),
            // Griffe an zwei Seiten, stehend
            new(-0.1f, 4.9f, 5.6f, 0.7f, 6.6f, 6.4f, metal), new(-0.1f, 4.9f, 9.6f, 0.7f, 6.6f, 10.4f, metal), new(-0.1f, 6.2f, 6.4f, 0.7f, 7, 9.6f, metal),
            new(15.3f, 4.9f, 5.6f, 16.1f, 6.6f, 6.4f, metal), new(15.3f, 4.9f, 9.6f, 16.1f, 6.6f, 10.4f, metal), new(15.3f, 6.2f, 6.4f, 16.1f, 7, 9.6f, metal),
        };
        // Nietnaht: Die Bleche stoßen in der Mitte der Seiten zusammen
        foreach (float a in new[] { 7.1f, 8.4f })
        foreach (float y in new[] { 1.4f, 3.3f })
        {
            float low = y < 2.8f ? 0.75f : 0.35f;
            l.Add(new(a, y, low, a + 0.5f, y + 0.5f, 1.4f, metal));
            l.Add(new(a, y, 14.6f, a + 0.5f, y + 0.5f, 16 - low, metal));
        }
        // Beine: oben am Boden der Pfanne, unten etwas nach außen
        foreach (var (x, z) in new[] { (2f, 2f), (14f, 2f), (2f, 14f), (14f, 14f) })
        {
            float sx = x < 8 ? -1 : 1, sz = z < 8 ? -1 : 1, tilt = foot < -8 ? 4 : 8;
            l.Add(new(x - 0.6f, foot + 0.05f, z - 0.6f, x + 0.6f, 0.4f, z + 0.6f, foot < -8 ? soot : metal, RotX: -sz * tilt, RotZ: sx * tilt, Ox: x, Oy: 0.4f, Oz: z));
        }
        return l;
    }

    /// <summary>
    /// Was in der Pfanne ist: Meerwasser bis zur passenden Höhe, darin wächst vom Rand und vom Boden die Kruste; ist das Wasser fort, liegen
    /// Häufchen aus Salz auf dem Blech.
    /// </summary>
    private static void PanContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        int water = items.Count > Larder.PanWaterSlot ? items[Larder.PanWaterSlot].Count : 0, salt = items.Count > Larder.PanSaltSlot ? items[Larder.PanSaltSlot].Count : 0;
        int crust = LrTile(Larder.TileCrust), white = LrTile(Larder.TileSalt);
        float full = System.Math.Min(1, salt / 15f);
        if (salt > 0)
        {
            float top = BoilFloor + 0.15f + 0.85f * full;
            list.Add(new(1.6f, BoilFloor, 1.6f, 14.4f, top, 14.4f, crust));
            // Kruste am Rand, wo das Wasser stand
            float w = 0.5f + 0.7f * full, h = 2 + 0.7f * full;
            list.Add(new(1.6f, top, 1.6f, 14.4f, h, 1.6f + w, crust));
            list.Add(new(1.6f, top, 14.4f - w, 14.4f, h, 14.4f, crust));
            list.Add(new(1.6f, top, 1.6f + w, 1.6f + w, h, 14.4f - w, crust));
            list.Add(new(14.4f - w, top, 1.6f + w, 14.4f, h, 14.4f - w, crust));
            if (water == 0)
            {
                (float X, float Z, float R)[] heaps = [(5.4f, 6, 2.6f), (10.4f, 9.6f, 2.8f), (10.2f, 5, 1.9f), (5.6f, 10.8f, 2.1f)];
                for (int i = 0; i < heaps.Length && salt > i * 3; i++)
                    MfHeap(list, 340 + i, heaps[i].X, heaps[i].Z, top, heaps[i].R * (0.7f + 0.3f * full), 3, white, 0.5f);
            }
        }
        if (water <= 0) return;
        float level = BoilFloor + 0.3f + (BoilFull - BoilFloor - 0.3f) * System.Math.Min(1, water / (float)Larder.PanLiters(block));
        list.Add(new(1.65f, BoilFloor + 0.05f, 1.65f, 14.35f, System.Math.Min(level, 2.8f), 14.35f, LrTile(Larder.TileSeaWater)));
        if (level > 2.8f) list.Add(new(1.25f, 2.8f, 1.25f, 14.75f, level, 14.75f, LrTile(Larder.TileSeaWater)));
        if (!Modern.IsOn(block)) return;
        // Schaum und treibende Flocken, wo es wallt
        foreach (var (x, z, s, turn) in new[] { (4.2f, 5f, 1.8f, 20f), (9.6f, 4f, 1.3f, 50f), (11.6f, 8.8f, 2f, 10f), (6.4f, 11f, 1.6f, 35f), (8f, 7.6f, 1.2f, 62f) })
            list.Add(new(x - s / 2, level - 0.2f, z - s / 2, x + s / 2, level + 0.18f, z + s / 2, white, RotY: turn, Ox: x, Oz: z));
    }

    // ---------------- Gepökeltes ----------------

    /// <summary>Pökelfleisch: ein flach gepresstes, dunkles Stück mit heller Schwarte und Knochen, mit Schnur umbunden, Salzkörner in den Falten.</summary>
    private static List<ModelBox> CuredMeat()
    {
        int meat = LrTile(Larder.TileCuredMeat), fat = LrTile(Larder.TileCuredFat), twine = HealingParts.Tile(HealingParts.Twine);
        var l = new List<ModelBox>
        {
            new(2.6f, 0.9f, 4.4f, 11.4f, 3.6f, 11.6f, meat), new(3.6f, 0.9f, 3.6f, 10.6f, 3.4f, 12.4f, meat), new(3.6f, 3.6f, 5, 10.4f, 4.4f, 11, meat),
            new(2.8f, 0, 4.6f, 11.2f, 0.9f, 11.4f, fat), new(3.8f, 0.05f, 3.8f, 10.4f, 0.9f, 12.2f, fat), // Schwarte unten
            new(10.4f, 1.3f, 7.1f, 13, 2.7f, 8.9f, FoodParts.Tile(FoodParts.Bone)), new(12.8f, 0.8f, 6.7f, 13.9f, 3.2f, 9.3f, FoodParts.Tile(FoodParts.Bone)),
        };
        foreach (float x in new[] { 4.9f, 8.3f }) // zwei Schlingen
        {
            l.Add(new(x, -0.15f, 3.4f, x + 0.6f, 3.6f, 12.6f, twine));
            l.Add(new(x, 3.4f, 4.8f, x + 0.6f, 4.6f, 11.2f, twine));
        }
        l.Add(new(3.4f, 4.3f, 7.7f, 10.6f, 4.6f, 8.3f, twine));
        foreach (var (x, y, z, s, turn) in new[] { (6.7f, 4.3f, 6.4f, 0.8f, 20f), (9.6f, 4.2f, 9.6f, 0.9f, 48f), (4.2f, 4.2f, 9.8f, 0.7f, 10f), (7.3f, 4.3f, 10f, 0.6f, 70f), (3.1f, 3.4f, 6f, 0.7f, 35f), (10.6f, 3.3f, 5.6f, 0.7f, 5f) })
            l.Add(SaltCube(x, y, z, s, turn));
        return l;
    }

    /// <summary>Pökelfisch: aufgeklappt und steif getrocknet, die Schwanzflosse noch dran, weiß überkrustet.</summary>
    private static List<ModelBox> CuredFish()
    {
        int fish = LrTile(Larder.TileCuredFish), dark = FishTile(FishSkin);
        var l = new List<ModelBox>
        {
            // zwei Hälften, zur Mitte hin leicht gekippt
            new(1.6f, 0.6f, 4.6f, 5, 1.6f, 7.9f, fish, RotX: 9, Ox: 3, Oy: 0.6f, Oz: 7.9f), new(1.6f, 0.6f, 8.1f, 5, 1.6f, 11.4f, fish, RotX: -9, Ox: 3, Oy: 0.6f, Oz: 8.1f),
            new(5, 0.6f, 3.8f, 8.6f, 1.7f, 7.9f, fish, RotX: 9, Ox: 7, Oy: 0.6f, Oz: 7.9f), new(5, 0.6f, 8.1f, 8.6f, 1.7f, 12.2f, fish, RotX: -9, Ox: 7, Oy: 0.6f, Oz: 8.1f),
            new(8.6f, 0.6f, 4.9f, 11.2f, 1.6f, 7.9f, fish, RotX: 9, Ox: 10, Oy: 0.6f, Oz: 7.9f), new(8.6f, 0.6f, 8.1f, 11.2f, 1.6f, 11.1f, fish, RotX: -9, Ox: 10, Oy: 0.6f, Oz: 8.1f),
            new(11.2f, 0.6f, 6.4f, 13, 1.5f, 9.6f, fish),
            new(1.8f, 0.3f, 7.6f, 13, 1.2f, 8.4f, dark), // Mittelnaht
            new(12.8f, 0.7f, 7, 16.2f, 1.3f, 8.3f, dark, RotY: 24, Ox: 12.8f, Oz: 7.8f), new(12.8f, 0.7f, 7.7f, 16.2f, 1.3f, 9, dark, RotY: -24, Ox: 12.8f, Oz: 8.2f),
        };
        foreach (var (x, z, s, turn) in new[] { (3f, 6f, 0.8f, 18f), (6.4f, 5.4f, 1f, 40f), (7.2f, 10.4f, 0.8f, 12f), (4f, 9.6f, 0.9f, 60f), (9.8f, 6.6f, 0.7f, 25f), (9.6f, 9.4f, 0.9f, 80f), (11.8f, 8f, 0.6f, 33f) })
            l.Add(SaltCube(x, 1.7f, z, s, turn));
        return l;
    }

    /// <summary>
    /// Tontopf mit Eingelegtem: bauchig, mit Wulst und zwei Ösen. Sauerkraut quillt in hellen Fäden heraus; sonst schwimmen Möhrenscheiben,
    /// Zwiebeln und Rübenstücke in der Lake.
    /// </summary>
    private static List<ModelBox> Crock(bool kraut)
    {
        int clay = BlockRegistry.TileFiredClay;
        var l = new List<ModelBox>();
        Octa(l, 3.5f, 0.3f, 1.8f, clay);
        Octa(l, 4.6f, 1.8f, 6.6f, clay);
        Ring(l, 4.3f, 0.9f, 6.4f, 8.2f, clay);
        Ring(l, 4.8f, 1.3f, 8, 9, clay);
        foreach (int side in new[] { -1, 1 })
        {
            float a = side < 0 ? 2.5f : 12.3f, b = side < 0 ? 1.7f : 13.3f;
            l.Add(new(a, 5.6f, 7.3f, a + 1.2f, 6.4f, 8.7f, clay));
            l.Add(new(b, 4, 7.3f, b + 1, 6.4f, 8.7f, clay));
        }
        if (kraut)
        {
            int pale = LrTile(Larder.TileKraut);
            Octa(l, 3.5f, 6, 8.5f, pale);
            Octa(l, 2.4f, 8.4f, 9.3f, pale);
            foreach (var (x, y, z, len, ry, rz) in new[]
                     {
                         (8f, 9.1f, 7f, 4.4f, 20f, 6f), (7.2f, 9.2f, 8.8f, 3.8f, -35f, -8f), (8.8f, 9.4f, 8.4f, 3.4f, 72f, 5f), (6.4f, 8.8f, 7.4f, 3.6f, 58f, 12f),
                         (9.6f, 8.9f, 9.4f, 3.2f, -12f, -10f), (10.6f, 8.6f, 7f, 3.6f, 40f, -18f), (5.6f, 8.6f, 9.6f, 3.2f, 5f, 16f),
                     })
                l.Add(new(x - len / 2, y, z - 0.3f, x + len / 2, y + 0.55f, z + 0.3f, pale, RotY: ry, RotZ: rz, Ox: x, Oy: y, Oz: z));
            return l;
        }
        Octa(l, 3.5f, 6, 8.1f, LrTile(Larder.TileBrine));
        Pieces(l, 8.1f, 1);
        return l;
    }

    /// <summary>Möhrenscheiben, Zwiebelringe und Rübenstücke, die auf Höhe <paramref name="y"/> aus der Lake schauen.</summary>
    private static void Pieces(List<ModelBox> l, float y, float scale)
    {
        int carrot = FoodParts.Tile(FoodParts.Carrot), onion = FoodParts.Tile(FoodParts.Onion), turnip = FoodParts.Tile(FoodParts.TurnipWhite), purple = FoodParts.Tile(FoodParts.TurnipPurple);
        foreach (var (dx, dz, r, h, tile, tip, turn) in new[]
                 {
                     (-1.7f, -0.9f, 1.1f, 0.7f, carrot, 14f, 10f), (1.2f, -1.6f, 1f, 0.6f, carrot, -10f, 40f), (0.4f, 1.9f, 1.1f, 0.6f, carrot, 9f, 70f), (1.9f, 0.8f, 0.9f, 0.9f, onion, -14f, 25f),
                     (-0.2f, 0.1f, 1f, 1f, turnip, 8f, 33f), (-1.9f, 1.4f, 0.8f, 0.8f, purple, 12f, 55f), (-0.3f, -2.4f, 0.7f, 0.7f, onion, 6f, 15f),
                 })
        {
            float x = 8 + dx * scale, z = 8 + dz * scale, s = r * 0.85f;
            // zwei gekreuzte Quader geben eine runde Scheibe
            l.Add(new(x - s, y - 0.4f, z - s, x + s, y + h, z + s, tile, RotX: tip, RotY: turn, Ox: x, Oy: y, Oz: z));
            l.Add(new(x - s, y - 0.35f, z - s, x + s, y + h - 0.06f, z + s, tile, RotX: tip, RotY: turn + 45, Ox: x, Oy: y, Oz: z));
        }
    }

    // ---------------- Fass: oben offen, mit Inhalt ----------------

    /// <summary>Innen im Fass: Höhe des Bodens und des Rands, Halbmaße der Höhlung (ein Kreuz aus zwei Rechtecken wie die Dauben außen).</summary>
    private const float TubFloor = 8.6f, TubBrim = 13.6f, TubLong = 4.4f, TubShort = 2.56f;

    /// <summary>
    /// Wie <see cref="StoreRing"/>, aber hohl: Wände der Dicke <paramref name="t"/> um eine Höhlung, die innen überall gleich weit ist.
    /// </summary>
    private static void StoreTube(List<ModelBox> boxes, float r, float y0, float y1, int tile, int top = -1)
    {
        float s = r * 0.66f;
        const float a = TubLong, b = TubShort;
        boxes.Add(new(8 - s, y0, 8 - r, 8 + s, y1, 8 - a, tile, TopTile: top));
        boxes.Add(new(8 - s, y0, 8 + a, 8 + s, y1, 8 + r, tile, TopTile: top));
        boxes.Add(new(8 - r, y0, 8 - s, 8 - a, y1, 8 + s, tile, TopTile: top));
        boxes.Add(new(8 + a, y0, 8 - s, 8 + r, y1, 8 + s, tile, TopTile: top));
        foreach (var (x, z) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) // die vier Winkel
            boxes.Add(new(8 + (x < 0 ? -s : b), y0, 8 + (z < 0 ? -s : b), 8 + (x < 0 ? -b : s), y1, 8 + (z < 0 ? -b : s), tile, TopTile: top));
        foreach (var (x, z) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
        {
            if (a > s) // zwischen Winkel und Wand
            {
                boxes.Add(new(8 + (x < 0 ? -a : s), y0, 8 + (z < 0 ? -s : b), 8 + (x < 0 ? -s : a), y1, 8 + (z < 0 ? -b : s), tile, TopTile: top));
                boxes.Add(new(8 + (x < 0 ? -s : b), y0, 8 + (z < 0 ? -a : s), 8 + (x < 0 ? -b : s), y1, 8 + (z < 0 ? -s : a), tile, TopTile: top));
            }
        }
    }

    /// <summary>Eine Lage, die das Fass von Wand zu Wand füllt.</summary>
    private static void TubFill(List<ModelBox> list, float y0, float y1, int tile)
    {
        list.Add(new(8 - TubLong, y0, 8 - TubShort, 8 + TubLong, y1, 8 + TubShort, tile));
        list.Add(new(8 - TubShort, y0, 8 - TubLong, 8 + TubShort, y1, 8 + TubLong, tile));
    }

    /// <summary>
    /// Was im Fass zu sehen ist: Flüssigkeit bis zu ihrer Höhe; Fleisch und Fisch in Lagen mit Salz dazwischen; Gemüse in der Lake, beim Einlegen mit
    /// Brett und Stein beschwert; anderes als Häufchen auf dem Boden.
    /// </summary>
    private static void BarrelContents(List<ModelBox> list, IReadOnlyList<ItemStack> items)
    {
        if (items.Count <= Barrels.LiquidSlot) return;
        ItemStack raw = items[Barrels.InputSlot], done = items[Barrels.OutputSlot], tank = items[Barrels.LiquidSlot];
        var salt = items.Count > Larder.BarrelSaltSlot ? items[Larder.BarrelSaltSlot] : ItemStack.Empty;
        if (items.Count > Larder.BarrelMakingSlot + IceVessels.BucketSlots) // Eis und Schmelzwasser (Models.Icebox.cs)
        {
            IceInVessel(list, tank, items[Larder.BarrelMakingSlot + 1].Count, items[Larder.BarrelMakingSlot + 2].Count, Barrels.Liters, TubFloor, TubBrim, TubLong, 4.5f,
                (y0, y1, tile) => TubFill(list, y0, y1, tile));
            return;
        }
        float y = TubFloor;
        if (!tank.IsEmpty)
        {
            y = TubFloor + 0.4f + (TubBrim - TubFloor - 0.8f) * System.Math.Min(1, tank.Count / (float)Barrels.Liters);
            TubFill(list, TubFloor, y, SurfaceTile(tank.Id) is var tile and >= 0 ? tile : LrTile(Larder.TileBrine));
        }
        var stand = Larder.StandOf(items).Stand;
        if (IsLayered(raw.Id) || IsLayered(done.Id))
        {
            var layers = new List<(ushort Id, bool Salted)>(); // unten das Fertige
            foreach (var s in new[] { done, raw })
                for (int i = 0; IsLayered(s.Id) && i * 8 < s.Count && layers.Count < 5; i++) layers.Add((s.Id, s.Id != raw.Id || stand is CureStand.Runs or CureStand.Blocked));
            float at = tank.IsEmpty ? TubFloor : System.Math.Max(TubFloor, y - 1);
            for (int i = 0; i < layers.Count; i++) at = MeatLayer(list, layers[i].Id, layers[i].Salted, at, i);
            if (raw.IsEmpty || stand == CureStand.NeedsSalt) SaltRest(list, salt, at);
            return;
        }
        bool pickled = done.Id is ItemIds.PickledVegetables or ItemIds.Sauerkraut, pickling = Larder.CureOf(raw.Id) is not null;
        if (pickled || pickling)
        {
            var green = pickling ? raw : done;
            bool white = green.Id is ItemIds.Cabbage or ItemIds.Sauerkraut;
            // das Gemüse füllt das Fass nach seiner Menge; ringsum steht, wenn noch da, die Lake
            float top = System.Math.Max(y, TubFloor + 0.5f + 3.2f * System.Math.Min(1, green.Count / 32f));
            float rim = tank.IsEmpty ? 0 : 0.5f;
            int mass = white ? LrTile(Larder.TileKraut) : LrTile(Larder.TilePickles);
            list.Add(new(8 - TubLong + rim, TubFloor, 8 - TubShort + rim, 8 + TubLong - rim, top + 0.12f, 8 + TubShort - rim, mass));
            list.Add(new(8 - TubShort + rim, TubFloor, 8 - TubLong + rim, 8 + TubShort - rim, top + 0.12f, 8 + TubLong - rim, mass));
            if (white) KrautShreds(list, top + 0.1f, 1);
            else Pieces(list, top + 0.1f, 1.5f);
            if (stand is CureStand.Runs or CureStand.Blocked) Weight(list, top + 0.45f);
            return;
        }
        if (!raw.IsEmpty || !done.IsEmpty)
        {
            float at = tank.IsEmpty ? TubFloor : y - 0.6f;
            if (!raw.IsEmpty) Loose(list, raw, done.IsEmpty ? 8 : 6.2f, done.IsEmpty ? 8 : 7.4f, at);
            if (!done.IsEmpty) Loose(list, done, raw.IsEmpty ? 8 : 9.9f, raw.IsEmpty ? 8 : 8.8f, at);
        }
        SaltRest(list, salt, y);
    }

    /// <summary>Fleisch und Fisch liegen in Lagen im Fass.</summary>
    private static bool IsLayered(ushort id) => id is ItemIds.CuredMeat or ItemIds.CuredFish or ItemIds.CuredPoultry or ItemIds.CuredBushmeat || Larder.CureOf(id) is { Salt: > 0 };

    /// <summary>Eine Lage aus drei Stücken, jede gegen die vorige gedreht; gepökelt mit Salz darauf. Gibt die Höhe darüber zurück.</summary>
    private static float MeatLayer(List<ModelBox> list, ushort id, bool salted, float y, int n)
    {
        bool fish = id is ItemIds.RawFillet or ItemIds.CuredFish;
        int tile = id switch
        {
            ItemIds.RawFillet => FishTile(FishFlesh),
            ItemIds.CuredFish => LrTile(Larder.TileCuredFish),
            ItemIds.CuredMeat or ItemIds.CuredPoultry or ItemIds.CuredBushmeat => LrTile(Larder.TileCuredMeat),
            ItemIds.RawPoultry => FoodParts.Tile(FoodParts.RawPoultry),
            _ => LrTile(Larder.TileRawInTub),
        };
        int rind = id switch
        {
            ItemIds.CuredMeat or ItemIds.CuredPoultry or ItemIds.CuredBushmeat => LrTile(Larder.TileCuredFat),
            ItemIds.RawMeat => FoodParts.Tile(FoodParts.RawFat),
            _ => tile,
        };
        // Gepökeltes ist geschrumpft: flacher und etwas kürzer, vom Salz sind nur Reste übrig
        bool dry = id is ItemIds.CuredMeat or ItemIds.CuredFish or ItemIds.CuredPoultry or ItemIds.CuredBushmeat;
        float h = fish ? 0.8f : dry ? 0.9f : 1.15f, wide = dry ? 1.75f : 2, deep = dry ? 1.2f : 1.35f;
        for (int i = 0; i < 3; i++)
        {
            double a = (i * 120 + n * 47) * System.Math.PI / 180;
            float x = 8 + 2.05f * (float)System.Math.Cos(a), z = 8 + 2.05f * (float)System.Math.Sin(a), turn = i * 71 + n * 33, lift = i * 0.12f;
            list.Add(new(x - wide, y + lift, z - deep, x + wide, y + lift + h, z + deep, tile, RotY: turn, Ox: x, Oz: z));
            if (!fish) list.Add(new(x - wide + 0.1f, y + lift + 0.1f, z + deep, x + wide - 0.1f, y + lift + h - 0.15f, z + deep + 0.4f, rind, RotY: turn, Ox: x, Oz: z));
            if (!salted) continue;
            (float, float, float)[] grains = dry ? [(-0.9f, 0.4f, 0.45f), (0.7f, -0.5f, 0.55f)] : [(-1.1f, 0.4f, 0.7f), (0.5f, -0.6f, 0.9f), (1.3f, 0.5f, 0.6f), (-0.3f, 0.9f, 0.5f)];
            foreach (var (dx, dz, s) in grains)
                list.Add(new(x + dx - s / 2, y + lift + h - 0.1f, z + dz - s / 2, x + dx + s / 2, y + lift + h + 0.22f, z + dz + s / 2, LrTile(Larder.TileSalt), RotY: turn, Ox: x, Oz: z));
        }
        return y + h + 0.1f;
    }

    /// <summary>Salz, das im Fass noch auf etwas wartet: ein Häufchen, je mehr, desto breiter.</summary>
    private static void SaltRest(List<ModelBox> list, ItemStack salt, float y)
    {
        if (!salt.IsEmpty) MfHeap(list, 352, 8, 8, y, 1.4f + 1.8f * System.Math.Min(1, salt.Count / 40f), 2 + System.Math.Min(2, salt.Count / 16), LrTile(Larder.TileSalt), 0.6f);
    }

    /// <summary>Lose Krautfäden auf Höhe <paramref name="y"/>, kreuz und quer.</summary>
    private static void KrautShreds(List<ModelBox> list, float y, float scale)
    {
        int pale = LrTile(Larder.TileKraut);
        foreach (var (dx, dz, len, turn) in new[]
                 {
                     (-2f, -1.4f, 4f, 20f), (1.6f, -2f, 3.6f, 70f), (0.2f, 0.4f, 4.4f, -30f), (-1.6f, 1.8f, 3.6f, 50f), (2f, 1.6f, 3.4f, 5f), (0f, -3f, 3f, -12f), (0.4f, 3f, 3.4f, 18f),
                     (-3f, 0.3f, 2.4f, 80f), (3f, -0.2f, 2.4f, -65f),
                 })
        {
            float x = 8 + dx * scale, z = 8 + dz * scale, half = len * scale / 2;
            list.Add(new(x - half, y - 0.25f, z - 0.32f, x + half, y + 0.35f, z + 0.32f, pale, RotY: turn, RotZ: turn * 0.06f, Ox: x, Oy: y, Oz: z));
        }
    }

    /// <summary>Zwei Latten über Kreuz und ein Stein drücken das Gemüse unter die Lake.</summary>
    private static void Weight(List<ModelBox> list, float y)
    {
        int wood = BlockRegistry.TilePlanks, rock = BlockRegistry.TileStone;
        list.Add(new(4.4f, y, 7.2f, 11.6f, y + 0.5f, 8.8f, wood, RotY: 14, Ox: 8, Oz: 8));
        list.Add(new(7.2f, y + 0.45f, 4.4f, 8.8f, y + 0.95f, 11.6f, wood, RotY: 14, Ox: 8, Oz: 8));
        MfLump(list, 361, 8, y + 1.65f, 8, 1.6f, 0.9f, 1.4f, 3, rock, top: rock, spread: 0.4f);
    }

    /// <summary>Andere Zutaten und Ergebnisse (Kalk, Korn, Häute …) als kleines Stück in ihrer eigenen Form.</summary>
    private static void Loose(List<ModelBox> list, ItemStack s, float x, float z, float y)
    {
        if (BlockRegistry.Exists(s.Id))
        {
            int tile = BlockRegistry.Get(s.Id).TileTop;
            MfHeap(list, 371, x, z, y, 2.2f, 3, tile, 0.7f);
        }
        else if ((HealingForm(s.Id) ?? ItemForm(s.Id)) is { Count: > 0 } form) Place(list, Toned(form, s), x - 8 * 0.42f, y - 4.4f * 0.42f, z - 8 * 0.42f, 0.42f);
        else Place(list, [Sprite(s.Id, 5)], x, y, z, 1);
    }
}
