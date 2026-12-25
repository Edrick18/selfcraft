using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Gruppe „Nahrung“ statt ausgestanzter Bilder: Fleisch und Geflügel mit Knochen, Eier, Gemüse und Obst (Möhre, Zwiebel, Rübe, Kohl, Kürbis, Ananas …),
/// Körner als Häufchen, Mehl im Säckchen, Teig, Brot (Fladen, Laib, Scheibe, belegt), Pasteten und Kuchen (ganz und als Stück), Quark und Käse, Trauben, Honigwabe.
/// Die Verteilung auf die Gruppen und der Zwischenspeicher stehen in <c>Models.ItemForms.cs</c>, die Kacheln malen <c>TextureAtlas.FormsFood*.cs</c> (<see cref="FoodParts"/>).
/// <para>Gebaut wird in Pixeln von der Blockecke (16 je Block), die Vorderseite zeigt nach +Z (siehe <c>Models.Healing.cs</c> als Muster); am Ende wird jede Form auf die
/// Mitte des Blocks (8 | 8 | 8) geschoben, damit sie am Boden um sich selbst dreht und in der Hand mittig sitzt. Alle Hilfen tragen die Vorsilbe <c>Fd</c>,
/// damit sie sich nicht mit denen der anderen Gruppen beißen (alles liegt in <see cref="Models"/>).</para>
/// </summary>
public static partial class Models
{
    /// <summary>Die Gegenstände dieser Gruppe, die eine eigene Form haben (für Tests und den Probeschritt am Boden).</summary>
    public static IReadOnlyList<ushort> FoodFormIds { get; } =
    [
        ItemIds.RawMeat, ItemIds.CookedMeat, ItemIds.RawPoultry, ItemIds.CookedPoultry, ItemIds.Egg, ItemIds.FertileEgg, ItemIds.CookedEgg, ItemIds.Tallow,
        ItemIds.Berries, ItemIds.Grapes, ItemIds.Carrot, ItemIds.Parsnip, ItemIds.Onion, ItemIds.Turnip, ItemIds.Cabbage, ItemIds.Fennel, ItemIds.Licorice,
        ItemIds.Soybean, ItemIds.Peanut, ItemIds.CassavaRaw, ItemIds.CassavaSoaked, ItemIds.Cassava,
        ItemIds.Pineapple, ItemIds.PineappleSlice, ItemIds.PineappleSeeds, ItemIds.Pumpkin, ItemIds.PumpkinSlice,
        ItemIds.Wheat, ItemIds.RoastedGrain, ItemIds.Rye, ItemIds.Amaranth, ItemIds.Rice, ItemIds.Sunflower, ItemIds.FlaxGrain, ItemIds.SoakedGrain, ItemIds.Malt,
        ItemIds.Flour, ItemIds.Dough, ItemIds.Bread, ItemIds.Loaf, ItemIds.BreadSlice, ItemIds.Sandwich, ItemIds.OpenBread,
        ItemIds.RawPie, ItemIds.Pie, ItemIds.PieSlice, ItemIds.RawCake, ItemIds.Cake, ItemIds.CakeSlice,
        ItemIds.Quark, ItemIds.CheeseYoung, ItemIds.Cheese, ItemIds.Honeycomb,
    ];

    private static List<ModelBox>? BuildFood(ushort id)
    {
        var list = id switch
        {
            ItemIds.RawMeat => FoodMeat(false),
            ItemIds.CookedMeat => FoodMeat(true),
            ItemIds.RawPoultry => FoodBird(false),
            ItemIds.CookedPoultry => FoodBird(true),
            ItemIds.Egg => FoodEgg(false),
            ItemIds.FertileEgg => FoodEgg(true),
            ItemIds.CookedEgg => FoodFriedEgg(),
            ItemIds.Tallow => FoodTallow(),
            ItemIds.Berries => FoodBerries(),
            ItemIds.Grapes => FoodGrapes(),
            ItemIds.Carrot => FoodRoot(false),
            ItemIds.Parsnip => FoodRoot(true),
            ItemIds.Onion => FoodOnion(),
            ItemIds.Turnip => FoodTurnip(),
            ItemIds.Cabbage => FoodCabbage(),
            ItemIds.Fennel => FoodFennel(),
            ItemIds.Licorice => FoodLicorice(),
            ItemIds.Soybean => FoodSoybeans(),
            ItemIds.Peanut => FoodPeanuts(),
            ItemIds.CassavaRaw => FoodCassava(FoodParts.CassavaBark, 1f),
            ItemIds.CassavaSoaked => FoodCassava(FoodParts.CassavaSoaked, 1f),
            ItemIds.Cassava => FoodCassava(FoodParts.CassavaWhite, 0.82f),
            ItemIds.Pineapple => FoodPineapple(),
            ItemIds.PineappleSlice => FoodPineappleRing(),
            ItemIds.PineappleSeeds => FoodPineappleCrown(),
            ItemIds.Pumpkin => FoodPumpkin(),
            ItemIds.PumpkinSlice => FoodPumpkinPiece(),
            ItemIds.Wheat => FoodHeap(FoodParts.GrainSpelt, 0),
            ItemIds.RoastedGrain => FoodHeap(FoodParts.GrainRoasted, 0),
            ItemIds.Rye => FoodHeap(FoodParts.GrainRye, 0),
            ItemIds.Amaranth => FoodHeap(FoodParts.GrainAmaranth, 0),
            ItemIds.Rice => FoodHeap(FoodParts.GrainRice, 0),
            ItemIds.Sunflower => FoodHeap(FoodParts.GrainSunflower, 0),
            ItemIds.FlaxGrain => FoodHeap(FoodParts.GrainFlax, 0),
            ItemIds.SoakedGrain => FoodHeap(FoodParts.GrainSoaked, 1),
            ItemIds.Malt => FoodHeap(FoodParts.GrainMalt, 0),
            ItemIds.Flour => FoodFlourSack(),
            ItemIds.Dough => FoodDough(),
            ItemIds.Bread => FoodFlatbread(),
            ItemIds.Loaf => FoodLoaf(),
            ItemIds.BreadSlice => FoodBreadSlice(),
            ItemIds.Sandwich => FoodSandwich(),
            ItemIds.OpenBread => FoodOpenBread(),
            ItemIds.RawPie => FoodPie(false),
            ItemIds.Pie => FoodPie(true),
            ItemIds.PieSlice => FoodWedge(false),
            ItemIds.RawCake => FoodCake(false),
            ItemIds.Cake => FoodCake(true),
            ItemIds.CakeSlice => FoodWedge(true),
            ItemIds.Quark => FoodQuark(),
            ItemIds.CheeseYoung => FoodCheeseCloth(),
            ItemIds.Cheese => FoodCheeseWheel(),
            ItemIds.Honeycomb => FoodHoneycomb(),
            _ => null,
        };
        return list is null ? null : FdCentre(list);
    }

    // ---------------- Hilfen ----------------

    /// <summary>Ein Quader aus einer Kachel der Nahrung (<paramref name="part"/> aus <see cref="FoodParts"/>); <paramref name="end"/> für die Stirnflächen, <paramref name="top"/> für oben und unten.</summary>
    private static ModelBox FdB(float x0, float y0, float z0, float x1, float y1, float z1, int part, int end = -1, int top = -1) =>
        new(x0, y0, z0, x1, y1, z1, FoodParts.Tile(part), end < 0 ? -1 : FoodParts.Tile(end), TopTile: top < 0 ? -1 : FoodParts.Tile(top));

    /// <summary>Ein Quader, um (<paramref name="ox"/>, <paramref name="oy"/>, <paramref name="oz"/>) gedreht (erst um X, dann Y, dann Z, in Grad).</summary>
    private static ModelBox FdR(float x0, float y0, float z0, float x1, float y1, float z1, int part, float rx, float ry, float rz, float ox, float oy, float oz, int end = -1, int top = -1) =>
        new(x0, y0, z0, x1, y1, z1, FoodParts.Tile(part), end < 0 ? -1 : FoodParts.Tile(end), rx, ry, rz, ox, oy, oz, TopTile: top < 0 ? -1 : FoodParts.Tile(top));

    /// <summary>Quader um eine Mitte mit halben Kantenlängen.</summary>
    private static ModelBox FdM(float cx, float cy, float cz, float hx, float hy, float hz, int part, int end = -1, int top = -1) =>
        FdB(cx - hx, cy - hy, cz - hz, cx + hx, cy + hy, cz + hz, part, end, top);

    /// <summary>
    /// Ein gerundeter Körper aus gestapelten Quadern, von <paramref name="y0"/> nach oben um (<paramref name="cx"/>, <paramref name="cz"/>): je Lage Höhe und halbe Breite in X und Z.
    /// </summary>
    private static void FdStack(List<ModelBox> into, float cx, float cz, float y0, int part, int end, int top, params (float H, float Hx, float Hz)[] layers)
    {
        float y = y0;
        foreach (var (h, hx, hz) in layers)
        {
            into.Add(FdB(cx - hx, y, cz - hz, cx + hx, y + h, cz + hz, part, end, top));
            y += h;
        }
    }

    /// <summary>
    /// Dreht alle Quader ab <paramref name="from"/> zusammen um die Z-Achse durch (<paramref name="ox"/>, <paramref name="oy"/>, <paramref name="oz"/>). Quader, die schon gedreht sind,
    /// müssen um denselben Punkt gedreht sein (die Winkel addieren sich).
    /// </summary>
    private static void FdTilt(List<ModelBox> list, int from, float rz, float ox, float oy, float oz)
    {
        for (int i = from; i < list.Count; i++)
            list[i] = list[i] with { RotZ = list[i].RotZ + rz, Ox = ox, Oy = oy, Oz = oz };
    }

    /// <summary>Verschiebt die Form in die Mitte des Blocks (8 | 8 | 8), gerechnet an den gedrehten Ecken.</summary>
    private static List<ModelBox> FdCentre(List<ModelBox> list)
    {
        var (x0, y0, z0, x1, y1, z1) = Bounds(list); // Blöcke, ab der Ecke des Blocks
        float dx = 8 - (x0 + x1) * 8, dy = 8 - (y0 + y1) * 8, dz = 8 - (z0 + z1) * 8;
        for (int i = 0; i < list.Count; i++)
        {
            var b = list[i];
            list[i] = b with
            {
                X0 = b.X0 + dx, X1 = b.X1 + dx, Y0 = b.Y0 + dy, Y1 = b.Y1 + dy, Z0 = b.Z0 + dz, Z1 = b.Z1 + dz,
                Ox = b.Ox + dx, Oy = b.Oy + dy, Oz = b.Oz + dz,
            };
        }
        return list;
    }

    /// <summary>Ein achteckiger Teller (drei sich kreuzende Quader) von <paramref name="y0"/> bis <paramref name="y1"/> mit halber Breite <paramref name="r"/> um (8 | 8).</summary>
    private static void FdDisc(List<ModelBox> into, float r, float y0, float y1, int part, int end, int top)
    {
        into.Add(FdB(8 - r, y0, 8 - r * 0.56f, 8 + r, y1, 8 + r * 0.56f, part, end, top));
        into.Add(FdB(8 - r * 0.82f, y0, 8 - r * 0.82f, 8 + r * 0.82f, y1, 8 + r * 0.82f, part, end, top));
        into.Add(FdB(8 - r * 0.56f, y0, 8 - r, 8 + r * 0.56f, y1, 8 + r, part, end, top));
    }

    // ---------------- Fleisch ----------------

    /// <summary>
    /// Ein Stück Fleisch mit Knochen (Rippe): breit gewölbt, rechts ragt der Knochen mit seinem Gelenk heraus. Roh rot mit weißen Fettadern und einem Fettrand vorn,
    /// gebraten braun mit dunklen Röststreifen.
    /// </summary>
    private static List<ModelBox> FoodMeat(bool cooked)
    {
        int skin = cooked ? FoodParts.CookedMeat : FoodParts.RawMeat;
        var l = new List<ModelBox>
        {
            FdB(3f, 0, 5.4f, 11f, 3.8f, 10.6f, skin),
            FdB(4f, 0, 4.4f, 10f, 3.8f, 11.6f, skin),
            FdB(4f, 3.8f, 5.2f, 10f, 4.7f, 10.8f, skin),
            FdB(5f, 4.7f, 6.2f, 9f, 5.2f, 9.8f, skin),
            // der Knochen: Schaft und zwei Höcker am Gelenk
            FdB(10.8f, 1.1f, 7.1f, 12.8f, 2.7f, 8.9f, FoodParts.Bone),
            FdB(12.6f, 0.4f, 6.6f, 14f, 3.4f, 8f, FoodParts.Bone),
            FdB(12.6f, 0.4f, 8f, 14f, 3.4f, 9.4f, FoodParts.Bone),
        };
        if (!cooked) l.Add(FdB(4.2f, 2.0f, 11.6f, 9.8f, 3.8f, 12.3f, FoodParts.RawFat)); // der weiße Fettrand oben vorn
        else l.Add(FdB(4.2f, 2.0f, 11.6f, 9.8f, 3.8f, 12.1f, FoodParts.CookedInside)); // ausgelassener Fettrand, gebräunt
        return l;
    }

    /// <summary>
    /// Ein ganzer Vogel, auf dem Rücken gelegt wie ein Brathähnchen: rundlicher Rumpf mit hoher Brust vorn (+X), zwei angelegte Keulen mit hellen Knochenenden, die nach hinten zeigen,
    /// kleine Flügel an den Seiten und ein Bürzel. Roh blassrosa, gebraten goldbraun mit dunklen Kanten (Flügelspitzen, Bürzel, Hals, Unterseite).
    /// </summary>
    private static List<ModelBox> FoodBird(bool cooked)
    {
        int skin = cooked ? FoodParts.CookedPoultry : FoodParts.RawPoultry, edge = cooked ? FoodParts.PoultryCrisp : FoodParts.PoultryDeep;
        var l = new List<ModelBox>
        {
            // der Rumpf: unten schmal und dunkel, in der Mitte am breitesten, vorn zur Brust gewölbt
            FdB(4.6f, 1.2f, 5.4f, 12.0f, 2.6f, 10.6f, edge),
            FdB(4.0f, 2.6f, 4.6f, 12.6f, 4.2f, 11.4f, skin),
            FdB(4.4f, 4.2f, 5.0f, 12.4f, 5.6f, 11.0f, skin),
            FdB(6.6f, 5.6f, 5.8f, 12.2f, 6.6f, 10.2f, skin),
            FdB(8.4f, 6.6f, 6.6f, 12.0f, 7.2f, 9.4f, skin),
            // Hals (abgeschnitten) vorn, Bürzel hinten
            FdB(12.6f, 3.0f, 7.2f, 13.4f, 4.6f, 8.8f, edge),
            FdB(3.0f, 2.4f, 7.2f, 4.2f, 4.2f, 8.8f, edge),
        };
        foreach (bool far in new[] { false, true })
        {
            float Z(float z0, float z1, out float hi) { hi = far ? 16 - z0 : z1; return far ? 16 - z1 : z0; }
            // die Keule: Oberschenkel am Rumpf, Unterschenkel schmaler nach hinten, dann der helle Knochen mit Gelenkknopf
            float zl = Z(3.0f, 5.4f, out float zh);
            l.Add(FdB(5.6f, 0.8f, zl, 10.0f, 4.0f, zh, skin));
            zl = Z(3.8f, 5.0f, out zh);
            l.Add(FdB(3.2f, 1.2f, zl, 5.6f, 3.4f, zh, skin));
            zl = Z(4.1f, 4.7f, out zh);
            l.Add(FdB(1.6f, 1.9f, zl, 3.2f, 2.7f, zh, FoodParts.Bone));
            zl = Z(3.8f, 5.0f, out zh);
            l.Add(FdB(1.2f, 1.5f, zl, 2.0f, 3.1f, zh, FoodParts.Bone));
            // der Flügel: an die Seite gelegt, die Spitze dunkel
            zl = Z(3.2f, 5.0f, out zh);
            l.Add(FdB(6.4f, 4.4f, zl, 10.4f, 6.0f, zh, skin));
            zl = Z(3.6f, 4.6f, out zh);
            l.Add(FdB(5.2f, 4.6f, zl, 6.4f, 5.6f, zh, edge));
        }
        return l;
    }

    // ---------------- Eier ----------------

    /// <summary>Ein Ei: eiförmig aus acht Lagen (unten rund und breit, oben schmaler), leicht angelehnt, mit Punkten gesprenkelt; das befruchtete ist bräunlich und hat rote Flecken.</summary>
    private static List<ModelBox> FoodEgg(bool fertile)
    {
        var l = new List<ModelBox>();
        FdStack(l, 8, 8, 0, fertile ? FoodParts.EggFertile : FoodParts.EggShell, -1, -1,
            (0.7f, 1.5f, 1.5f), (0.9f, 2.3f, 2.3f), (1.1f, 2.8f, 2.8f), (2.4f, 3.0f, 3.0f), (1.1f, 2.8f, 2.8f), (0.9f, 2.4f, 2.4f), (0.7f, 1.8f, 1.8f), (0.4f, 1.0f, 1.0f));
        FdTilt(l, 0, 12, 8, 4, 8);
        return l;
    }

    /// <summary>Spiegelei: unregelmäßiger weißer Fladen mit knusprigem Rand und dem Dotter in der Mitte.</summary>
    private static List<ModelBox> FoodFriedEgg() =>
    [
        FdB(3.4f, 0, 5f, 12.6f, 1f, 11f, FoodParts.FriedEdge, top: FoodParts.FriedWhite),
        FdB(4.6f, 0, 3.8f, 11.4f, 0.9f, 12.2f, FoodParts.FriedEdge, top: FoodParts.FriedWhite),
        FdB(11.4f, 0, 6.6f, 13.6f, 0.8f, 9.6f, FoodParts.FriedEdge, top: FoodParts.FriedWhite),
        FdB(2.6f, 0, 6f, 4.6f, 0.8f, 8.8f, FoodParts.FriedEdge, top: FoodParts.FriedWhite),
        FdB(5.2f, 0, 11.6f, 8.8f, 0.7f, 12.8f, FoodParts.FriedEdge, top: FoodParts.FriedWhite),
        FdB(6.2f, 1f, 6.2f, 10.2f, 2.2f, 10f, FoodParts.EggYolk),
        FdB(6.8f, 2.2f, 6.8f, 9.6f, 3f, 9.4f, FoodParts.EggYolk),
    ];

    // ---------------- Fett ----------------

    /// <summary>Ein Klumpen Fett: weiß und wachsig, oben gewölbt und an einer Seite zerlaufen.</summary>
    private static List<ModelBox> FoodTallow() =>
    [
        FdB(3.5f, 0, 5f, 12.5f, 3.6f, 11f, FoodParts.Tallow),
        FdB(4.5f, 3.6f, 5.8f, 11f, 5f, 10.2f, FoodParts.Tallow),
        FdB(5.6f, 5f, 6.6f, 9.4f, 5.7f, 9.4f, FoodParts.Tallow),
        FdB(12.2f, 0, 6.4f, 14f, 2f, 9.6f, FoodParts.Tallow),
        FdB(4.8f, 0, 10.8f, 7.4f, 1.6f, 12.4f, FoodParts.Tallow),
    ];

    // ---------------- Mehl und Teig ----------------

    /// <summary>Ein Säckchen aus Sackleinen mit offener, umgeschlagener Öffnung, gebunden, darin ein Hügel weißes Mehl; vorn ist etwas verschüttet.</summary>
    private static List<ModelBox> FoodFlourSack() =>
    [
        FdB(4.2f, 0, 5.6f, 11.8f, 3f, 10.4f, FoodParts.Sackcloth),
        FdB(3.6f, 3f, 5.2f, 12.4f, 6.2f, 10.8f, FoodParts.Sackcloth),
        FdB(4.4f, 6.2f, 5.8f, 11.6f, 8f, 10.2f, FoodParts.Sackcloth),
        // der umgeschlagene Rand mit der Schnur
        FdB(4.8f, 8f, 6.4f, 11.2f, 9.4f, 9.6f, FoodParts.Sackcloth),
        FdB(4.5f, 7.4f, 6.1f, 11.5f, 8.2f, 9.9f, FoodParts.Twine),
        // das Mehl, das oben herausschaut
        FdB(5.4f, 9.4f, 6.8f, 10.6f, 10.2f, 9.2f, FoodParts.Flour),
        FdB(6.4f, 10.2f, 7.4f, 9.6f, 10.9f, 8.6f, FoodParts.Flour),
        // verschüttet am Boden
        FdB(5.6f, 0, 10.4f, 11.2f, 0.7f, 12.6f, FoodParts.Flour),
        FdB(7.2f, 0.7f, 10.8f, 9.6f, 1.2f, 12.0f, FoodParts.Flour),
    ];

    /// <summary>Ein Teigklumpen: weich, rund, mit einem Wulst an der Seite und Mehl obenauf.</summary>
    private static List<ModelBox> FoodDough() =>
    [
        FdB(3.6f, 0, 4.8f, 12.4f, 2.8f, 11.2f, FoodParts.Dough),
        FdB(4.4f, 2.8f, 5.4f, 11.6f, 5.2f, 10.6f, FoodParts.Dough),
        FdB(5.6f, 5.2f, 6.4f, 10.4f, 6.4f, 9.6f, FoodParts.Dough),
        FdB(11.4f, 0, 6f, 13.4f, 2f, 9f, FoodParts.Dough),
        FdB(6.4f, 6.4f, 7f, 9.6f, 6.9f, 9f, FoodParts.Flour),
        FdB(4.8f, 5.2f, 5.6f, 7f, 5.8f, 8f, FoodParts.Flour),
    ];
}
