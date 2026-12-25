using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Gruppe „Gefäße und Flüssigkeiten“ statt ausgestanzter Bilder (die Verteilung auf die Gruppen und der Zwischenspeicher stehen in <c>Models.ItemForms.cs</c>,
/// die Kacheln in <c>TextureAtlas.FormsVessel.cs</c>). Gebaut wird in Pixeln von der Blockecke (Mitte 8 | 8 | 8), die Vorderseite zeigt nach +Z.
/// <list type="bullet">
/// <item>Becher (leer, ungebrannt, mit Saft, Wein, Bier, Wodka, Met): der Tonbecher (<see cref="OpenCup"/>, achteckig mit Henkel, 7,2 Pixel breit und 8 hoch, geteilt mit den Bechern der Heilmittel) mit dem Spiegel des Getränks.</item>
/// <item>Schüsseln, Töpfe, Tiegel, Waschpfannen, Öllampen und das Vorratsgefäß: gestufte, achteckige Körper aus Ton oder Holz mit hohlem Rand; wer etwas enthält (Eintopf, Brei, Rührei,
/// Metall, Sand, Kies), zeigt es im Rand, wer leer ist, zeigt das dunkle Innere; heiße Mahlzeiten dampfen.</item>
/// <item>Gussformen: eine Tonplatte mit der Form des Werkstücks wirklich hineingeschnitten (Zelle für Zelle nach der Zeichnung des Symbols, <see cref="TextureAtlas.MoldCell"/>), roh grau, gebrannt rot.</item>
/// <item>Holzeimer: Dauben im Achteck mit Reifen, Bügel aus Zwirn und der Flüssigkeit im Mund; die Liter selbst (Zwischenstufen in Fass und Destille) sind Tropfen aus ihrem Stoff.</item>
/// </list>
/// </summary>
public static partial class Models
{
    /// <summary>Die Gegenstände dieser Gruppe, die eine eigene Form haben (für Tests und den Probeschritt am Boden).</summary>
    public static readonly IReadOnlyList<ushort> VesselFormIds = VesselIds();

    private static List<ushort> VesselIds()
    {
        var ids = new List<ushort>
        {
            ItemIds.RawVessel, ItemIds.RawCup, ItemIds.Cup, ItemIds.RawBowl, ItemIds.Bowl, ItemIds.RawCookingPot, ItemIds.CookingPot,
            ItemIds.RawCrucible, ItemIds.Crucible, ItemIds.CrucibleMolten, ItemIds.RawWashPan, ItemIds.WashPan, ItemIds.WashPanSand, ItemIds.WashPanGravel,
            ItemIds.RawOilLamp, ItemIds.OilLampEmpty,
            ItemIds.Bucket, ItemIds.BucketWater, ItemIds.BucketSlakedLime, ItemIds.BucketMilk, ItemIds.BucketTan, ItemIds.BucketLimeWater, ItemIds.BucketWeakTan,
            ItemIds.WaterLiquid, ItemIds.SlakedLime, ItemIds.MilkLiquid, ItemIds.TanLiquid, ItemIds.LimeWater, ItemIds.WeakTan,
        };
        for (int i = 0; i < 4; i++)
        {
            ids.Add((ushort)(ItemIds.PotMeal0 + i));
            ids.Add((ushort)(ItemIds.BowlMeal0 + i));
        }
        foreach (var d in Drinks.All)
        {
            ids.Add(d.Liquid);
            ids.Add(d.Bucket);
            if (d.Cup != 0) ids.Add(d.Cup);
        }
        foreach (var b in HealingTinctures.All) // ihre Becher haben schon Formen (Models.Healing.cs)
        {
            ids.Add(b.Liquid);
            ids.Add(b.Bucket);
        }
        foreach (var shape in Enum.GetValues<MoldShape>())
        {
            ids.Add(Metals.RawMold(shape));
            ids.Add(Metals.Mold(shape));
        }
        return ids;
    }

    private static List<ModelBox>? BuildVessel(ushort id)
    {
        if (id == ItemIds.RawVessel) return StorageJar();
        if (id is ItemIds.RawCup or ItemIds.Cup || Drinks.ByCup(id) is not null) return CupForm(id);
        if (id is ItemIds.RawBowl or ItemIds.Bowl || Cooking.IsBowlMeal(id)) return BowlForm(id);
        if (id is ItemIds.RawCookingPot or ItemIds.CookingPot or >= ItemIds.PotMeal0 and < ItemIds.PotMeal0 + 4 or ItemIds.PotSoup or ItemIds.PotJam) return PotForm(id);
        if (id is ItemIds.RawCrucible or ItemIds.Crucible or ItemIds.CrucibleMolten) return CrucibleForm(id);
        if (id is ItemIds.RawWashPan or ItemIds.WashPan or ItemIds.WashPanSand or ItemIds.WashPanGravel) return PanForm(id);
        if (id is ItemIds.RawOilLamp or ItemIds.OilLampEmpty) return LampForm(id);
        if (Metals.IsRawMold(id) || Metals.MoldOf(id) is not null) return MoldForm(id);
        if (Barrels.IsBucket(id)) return BucketForm(id);
        if (Barrels.IsLiquid(id)) return DropForm(id);
        return null;
    }

    private static int VT(int k) => VesselForms.Tile(k);

    /// <summary>
    /// Die Kachel mit dem Spiegel dieser Flüssigkeit (Liter im Fass oder Eimer damit): Säfte, Weine, Würze, Bier, Wodka, Honig und Met in der Reihenfolge von <see cref="Drinks.All"/>,
    /// dazu Wasser, Löschkalk, Milch, Gerbbrühe und die Tinkturen (Kräutertinktur und Heiltrank wie im Becher, <c>Models.Healing.cs</c>); −1, wenn es keine Flüssigkeit ist.
    /// </summary>
    private static int LiquidTile(ushort id)
    {
        if (id is ItemIds.WaterLiquid or ItemIds.BucketWater) return VT(VesselForms.Water);
        if (id is ItemIds.SlakedLime or ItemIds.BucketSlakedLime) return VT(VesselForms.Lime);
        if (id is ItemIds.MilkLiquid or ItemIds.BucketMilk) return VT(VesselForms.Milk);
        if (id is ItemIds.TanLiquid or ItemIds.BucketTan) return VT(VesselForms.Tan);
        if (id is ItemIds.LimeWater or ItemIds.BucketLimeWater) return VT(VesselForms.LimeWater);
        if (id is ItemIds.WeakTan or ItemIds.BucketWeakTan) return VT(VesselForms.WeakTan);
        if (id is ItemIds.BrineLiquid or ItemIds.BucketBrine) return LrTile(Larder.TileBrine);
        if (DyeItems.KindOf(id) is DyeItemKind.Bath or DyeItemKind.Bucket) return Dyes.TileOf(Dyes.TileBath0, DyeItems.DyeIn(id)); // Färbebad
        if (id is ItemIds.LinseedOil or ItemIds.BucketLinseedOil) return StuffParts.Tile(StuffParts.LinseedOil);
        if ((Drinks.ByLiquid(id) ?? Drinks.ByBucket(id)) is { } drink) return VT(VesselForms.GrapeJuice + System.Array.IndexOf(Drinks.All, drink));
        if ((HealingTinctures.ByLiquid(id) ?? HealingTinctures.ByBucket(id)) is { } brew)
            return brew.Index switch
            {
                0 => HealingParts.Tile(HealingParts.TinctureSurface),
                1 => VT(VesselForms.HoneyTincture),
                _ => HealingParts.Tile(HealingParts.DraughtSurface),
            };
        return -1;
    }

    /// <summary>Der Spiegel in Fass und Eimer: wie <see cref="LiquidTile"/>, nur Wasser ist ruhig und ohne Glanzfleck, damit man es nicht für Eis hält (<see cref="IceVessels"/>).</summary>
    private static int SurfaceTile(ushort id) => id is ItemIds.WaterLiquid or ItemIds.BucketWater ? Ib(Icebox.TileWater) : LiquidTile(id);

    // ---------------- Bausteine ----------------

    /// <summary>
    /// Ein achteckiger Klotz um die Mitte (8 | 8): Abstand der Seiten von der Mitte <paramref name="r"/>. Vier Quader legen sich wie ein Stern übereinander
    /// (zwei gerade, zwei um 45° gedreht) und ergeben genau das regelmäßige Achteck. Jeder sitzt um 0,08 Pixel tiefer als der vorige: so fallen ihre Deckel und
    /// Böden nicht zusammen (das Trennen gegen Flimmern, <see cref="Separate(IReadOnlyList{ModelBox})"/>, müsste die Quader sonst von oben und unten dünner schneiden).
    /// Der Deckel stuft sich so in drei kaum sichtbaren Stufen, der Boden ragt bis zu 0,24 Pixel in das Stück darunter.
    /// </summary>
    private static void Octa(List<ModelBox> list, float r, float y0, float y1, int tile, int top = -1)
    {
        float w = 0.4142f * r;
        const float step = 0.08f; // etwas mehr als die Toleranz des Trennens (0,07), dann gelten die Flächen nicht mehr als zusammenfallend
        list.Add(new(8 - r, y0, 8 - w, 8 + r, y1, 8 + w, tile, TopTile: top));
        list.Add(new(8 - w, y0 - step, 8 - r, 8 + w, y1 - step, 8 + r, tile, TopTile: top));
        list.Add(new(8 - r, y0 - 2 * step, 8 - w, 8 + r, y1 - 2 * step, 8 + w, tile, RotY: 45, Ox: 8, Oz: 8, TopTile: top));
        list.Add(new(8 - w, y0 - 3 * step, 8 - r, 8 + w, y1 - 3 * step, 8 + r, tile, RotY: 45, Ox: 8, Oz: 8, TopTile: top));
    }

    /// <summary>Ein achteckiger Ring (Rand eines Gefäßes) aus acht Wänden der Dicke <paramref name="t"/>: vier gerade, vier um 45° gedrehte; außen reicht er <paramref name="r"/> von der Mitte.</summary>
    private static void Ring(List<ModelBox> list, float r, float t, float y0, float y1, int tile, int top = -1)
    {
        float s = 0.4142f * r + 0.3f * t; // halbe Länge einer Wand, an den Ecken mit etwas Überstand
        list.Add(new(8 - s, y0, 8 + r - t, 8 + s, y1, 8 + r, tile, TopTile: top));
        list.Add(new(8 - s, y0, 8 - r, 8 + s, y1, 8 - r + t, tile, TopTile: top));
        list.Add(new(8 + r - t, y0, 8 - s, 8 + r, y1, 8 + s, tile, TopTile: top));
        list.Add(new(8 - r, y0, 8 - s, 8 - r + t, y1, 8 + s, tile, TopTile: top));
        float d = (r - t / 2) / 1.4142f; // Abstand der Mitte einer schrägen Wand von der Mitte, je Achse
        foreach (var (sx, sz, turn) in new[] { (1, 1, 45f), (-1, -1, 45f), (-1, 1, -45f), (1, -1, -45f) })
        {
            float cx = 8 + sx * d, cz = 8 + sz * d;
            list.Add(new(cx - s, y0, cz - t / 2, cx + s, y1, cz + t / 2, tile, RotY: turn, Ox: cx, Oz: cz, TopTile: top));
        }
    }

    /// <summary>Ein runder Körper aus einem Quadrat und seinem um 45° gedrehten Zwilling (halbe Breite <paramref name="h"/>): für kleine, weiche Stücke wie den Tropfen.</summary>
    private static void Round(List<ModelBox> list, float h, float y0, float y1, int tile)
    {
        list.Add(new(8 - h, y0, 8 - h, 8 + h, y1, 8 + h, tile));
        list.Add(new(8 - h, y0, 8 - h, 8 + h, y1, 8 + h, tile, RotY: 45, Ox: 8, Oz: 8));
    }

    /// <summary>Zwei Fäden Dampf, im Zickzack nach oben, über dem hinteren Rand (nicht vor dem Spiegel); <paramref name="top"/> ist die Oberkante des Gefäßes.</summary>
    private static void Steam(List<ModelBox> list, float top)
    {
        int foil = HealingParts.Tile(HealingParts.Foil);
        foreach (float x in new[] { 6.2f, 9.2f })
            for (int i = 0; i < 3; i++)
                list.Add(new ModelBox(x + (i % 2) * 0.7f, top + 0.4f + i * 0.75f, 5.4f, x + 0.9f + (i % 2) * 0.7f, top + 1.0f + i * 0.75f, 6.4f, foil));
    }

    // ---------------- Becher ----------------

    /// <summary>Höhe der Becher in Pixel (von 4 bis 12), Oberkante des Rands, Spiegel eines vollen Bechers und Spiegel mit Schaumkrone.</summary>
    internal const float CupTop = 12.0f, CupFull = 11.3f, CupFoam = 11.75f;

    /// <summary>
    /// Der Tonbecher, den die Gefäße und die Heilmittel teilen: achteckig wie Schüssel und Topf, unten schmaler (Fuß 5,0, Bauch 6,0 und 6,8, Rand 7,2 Pixel breit), ein dünner Rand
    /// aus acht Wänden (0,5 Pixel), ein Henkel an der rechten Seite (+X) aus einem Steg und zwei Stützen. Der Spiegel (<paramref name="fillTile"/>, bis <paramref name="fillTop"/>) steht weit
    /// offen knapp unter dem Rand, damit man ihn auch aus schrägem Blick und beim Trinken sieht. Höhe 8 Pixel (4 bis 12), mit Henkel 8,3 Pixel breit.
    /// </summary>
    internal static void OpenCup(List<ModelBox> list, int fillTile, int clay, float fillTop)
    {
        Octa(list, 2.5f, 4.0f, 5.2f, clay);
        Octa(list, 3.0f, 5.2f, 6.8f, clay);
        Octa(list, 3.4f, 6.8f, 8.7f, clay); // reicht bis in den Rand hinein, damit zwischen Bauch und Rand keine Fuge den Spiegel durchscheinen lässt
        Ring(list, 3.6f, 0.5f, 8.4f, CupTop, clay, clay);
        Octa(list, 3.15f, 8.0f, fillTop, fillTile); // beginnt im Bauch darunter: dort verdeckt, fällt mit keiner Fläche des Rands zusammen
        // Henkel: Steg außen, zwei Stützen schmaler und kürzer als er (keine gemeinsamen Flächen), die in der Wand enden
        list.Add(new(11.95f, 7.4f, 7.3f, 12.65f, 10.9f, 8.7f, clay));
        list.Add(new(11.3f, 10.0f, 7.4f, 12.3f, 10.7f, 8.6f, clay));
        list.Add(new(11.0f, 7.6f, 7.4f, 12.3f, 8.3f, 8.6f, clay));
    }

    /// <summary>
    /// Der Becher der Gefäße (<see cref="OpenCup"/>), gebrannt oder roh; leer mit dunklem Boden tief im Becher, sonst mit dem Spiegel seines Getränks (Bier mit Schaumkrone bis an den Rand).
    /// </summary>
    private static List<ModelBox> CupForm(ushort id)
    {
        bool raw = id == ItemIds.RawCup;
        var drink = Drinks.ByCup(id);
        int inside = VT(raw ? VesselForms.InsideRaw : VesselForms.InsideFired);
        int surface = drink is null ? inside : VT(VesselForms.GrapeJuice + System.Array.IndexOf(Drinks.All, drink));
        float fill = drink is null ? CupTop - 1.6f : drink.Liquid == ItemIds.BeerLiquid ? CupFoam : CupFull;
        var list = new List<ModelBox>();
        OpenCup(list, surface, raw ? BlockRegistry.TileClay : BlockRegistry.TileFiredClay, fill);
        return list;
    }

    // ---------------- Schüssel und Kochtopf ----------------

    /// <summary>Schüssel: schmaler Fuß, gestufter Bauch, Rand als hohler Ring; Eintopf, Brei oder Rührei füllen sie bis kurz unter den Rand und dampfen, leer zeigt sie den dunklen Boden.</summary>
    private static List<ModelBox> BowlForm(ushort id)
    {
        bool raw = id == ItemIds.RawBowl;
        int clay = raw ? BlockRegistry.TileClay : BlockRegistry.TileFiredClay;
        bool meal = Cooking.IsBowlMeal(id);
        int content = meal ? MealSurface(Cooking.MealOf(id)) : VT(raw ? VesselForms.InsideRaw : VesselForms.InsideFired);
        var list = new List<ModelBox>();
        Octa(list, 2.4f, 5.9f, 6.7f, clay);
        Octa(list, 4.0f, 6.7f, 7.9f, clay);
        Octa(list, 5.0f, 7.9f, 9.1f, clay);
        Ring(list, 5.6f, 0.9f, 9.1f, 10.3f, clay, clay);
        Octa(list, 4.9f, 8.7f, meal ? 9.9f : 9.5f, content); // beginnt im Bauch darunter: dort ist es verdeckt und fällt mit keiner Fläche des Rands zusammen
        if (meal && Cooking.MealOf(id) != MealKind.Jam) Steam(list, 10.3f); // Marmelade isst man kalt
        return list;
    }

    /// <summary>Kochtopf: bauchiger Körper mit hohlem Hals und zwei Henkeln; Eintopf, Brei, Rührei oder Heilkräutertee darin dampfen, sonst ist der Boden dunkel.</summary>
    private static List<ModelBox> PotForm(ushort id)
    {
        bool raw = id == ItemIds.RawCookingPot;
        int clay = raw ? BlockRegistry.TileClay : BlockRegistry.TileFiredClay;
        bool tea = id == ItemIds.HerbTeaPot, meal = Cooking.IsPotMeal(id);
        int content = tea ? HealingParts.Tile(HealingParts.TeaSurface) : meal ? MealSurface(Cooking.MealOf(id)) : VT(raw ? VesselForms.InsideRaw : VesselForms.InsideFired);
        var list = new List<ModelBox>();
        Octa(list, 3.2f, 3.6f, 4.4f, clay);
        Octa(list, 4.0f, 4.4f, 6.2f, clay);
        Octa(list, 4.6f, 6.2f, 9.0f, clay);
        Ring(list, 4.2f, 0.8f, 9.0f, 11.0f, clay, clay);
        Octa(list, 3.5f, 8.6f, meal ? 10.2f : 9.5f, content);
        foreach (int side in new[] { -1, 1 }) // zwei Henkel: oben ein Steg, außen ein Pfosten, unten ein Steg
        {
            float a = 8 + side * 4.4f, b = 8 + side * 5.9f, post = 8 + side * 5.1f;
            list.Add(new(System.Math.Min(a, b), 9.0f, 7.2f, System.Math.Max(a, b), 9.8f, 8.8f, clay));
            list.Add(new(System.Math.Min(post, b), 6.8f, 7.2f, System.Math.Max(post, b), 9.8f, 8.8f, clay));
            list.Add(new(System.Math.Min(a, b), 6.8f, 7.2f, System.Math.Max(a, b), 7.6f, 8.8f, clay));
        }
        if (meal) Steam(list, 11.0f);
        return list;
    }

    // ---------------- Tiegel ----------------

    /// <summary>Tiegel: ein sich nach oben weitender Napf aus rußigem Ton mit hohlem Rand und einer Schnauze vorn zum Gießen; mit Metall glüht der Spiegel.</summary>
    private static List<ModelBox> CrucibleForm(ushort id)
    {
        bool raw = id == ItemIds.RawCrucible;
        int clay = raw ? BlockRegistry.TileClay : VT(VesselForms.CrucibleClay);
        int inside = VT(raw ? VesselForms.InsideRaw : VesselForms.InsideFired);
        var list = new List<ModelBox>();
        Octa(list, 2.4f, 4.9f, 5.7f, clay);
        Octa(list, 3.2f, 5.7f, 7.7f, clay);
        Octa(list, 3.8f, 7.7f, 9.5f, clay);
        Ring(list, 4.0f, 0.9f, 9.5f, 11.1f, clay, clay);
        Octa(list, 3.3f, 9.1f, id == ItemIds.CrucibleMolten ? 10.4f : 9.9f, id == ItemIds.CrucibleMolten ? BlockRegistry.TileOvMolten : inside);
        list.Add(new(7.0f, 9.0f, 11.6f, 9.0f, 10.9f, 13.3f, clay)); // die Schnauze
        return list;
    }

    // ---------------- Waschpfanne ----------------

    /// <summary>Höhe des Bodens in der leeren Waschpfanne (Pixel); darauf liegen die schweren Körner (<see cref="PanGrains"/>).</summary>
    private const float PanFloor = 8.4f;

    /// <summary>Waschpfanne: breit und flach mit schräger Wand; die ungebrannte aus Ton, die Pfanne aus Holz, gefüllt mit einem Haufen Sand oder Kies.</summary>
    private static List<ModelBox> PanForm(ushort id)
    {
        bool raw = id == ItemIds.RawWashPan;
        int wall = raw ? BlockRegistry.TileClay : BlockRegistry.TilePlanks;
        int inside = VT(raw ? VesselForms.InsideRaw : VesselForms.InsideWood);
        int fill = id == ItemIds.WashPanSand ? BlockRegistry.TileSand : id == ItemIds.WashPanGravel ? BlockRegistry.TileGravel : -1;
        var list = new List<ModelBox>();
        Octa(list, 4.2f, 6.9f, 7.9f, wall);
        Ring(list, 5.1f, 0.9f, 7.9f, 8.9f, wall, wall);
        Ring(list, 6.0f, 0.9f, 8.9f, 9.7f, wall, wall);
        if (fill < 0) Octa(list, 4.1f, 7.2f, PanFloor, inside);
        else // ein Haufen in der Mitte, zwei Stufen aus Quadern (ein Achteck hätte an den Nähten gemalte Flecken zerschnitten)
        {
            list.Add(new(4.5f, 7.9f, 4.5f, 11.5f, 8.7f, 11.5f, fill));
            list.Add(new(5.8f, 8.7f, 5.8f, 10.2f, 9.3f, 10.2f, fill));
        }
        return list;
    }

    // ---------------- Öllampe ----------------

    /// <summary>Öllampe aus Ton: flache Schale mit Rand, vorn eine Schnauze für den Docht (mit dunklem Loch), hinten ein Henkelring; das Öl fehlt (die leere Lampe zeigt den dunklen Grund).</summary>
    private static List<ModelBox> LampForm(ushort id)
    {
        bool raw = id == ItemIds.RawOilLamp;
        int clay = raw ? BlockRegistry.TileClay : BlockRegistry.TileFiredClay;
        int inside = VT(raw ? VesselForms.InsideRaw : VesselForms.InsideFired);
        var list = new List<ModelBox>();
        Octa(list, 2.4f, 5.6f, 6.4f, clay);
        Octa(list, 4.0f, 6.4f, 8.0f, clay);
        Ring(list, 4.4f, 0.8f, 8.0f, 9.0f, clay, clay);
        Octa(list, 3.8f, 7.6f, 8.4f, inside);
        list.Add(new(7.0f, 7.4f, 12.0f, 9.0f, 9.0f, 14.2f, clay));         // Schnauze
        list.Add(new(7.5f, 9.0f, 12.6f, 8.5f, 9.45f, 13.8f, inside));       // das Loch für den Docht
        list.Add(new(7.2f, 8.2f, 1.6f, 8.8f, 9.0f, 3.6f, clay));           // Henkel hinten: oben ein Steg, außen ein Pfosten, unten ein Steg
        list.Add(new(7.2f, 6.4f, 1.6f, 8.8f, 9.0f, 2.4f, clay));
        list.Add(new(7.2f, 6.4f, 1.6f, 8.8f, 7.2f, 3.6f, clay));
        return list;
    }

    // ---------------- Vorratsgefäß ----------------

    /// <summary>Das ungebrannte Vorratsgefäß: ein hoher, bauchiger Krug aus rohem Ton mit hohlem Hals, zwei Henkelösen an der Schulter und dunklem Grund im Hals.</summary>
    private static List<ModelBox> StorageJar()
    {
        int clay = BlockRegistry.TileClay;
        var list = new List<ModelBox>();
        Octa(list, 3.0f, 1.6f, 2.8f, clay);
        Octa(list, 4.4f, 2.8f, 4.8f, clay);
        Octa(list, 5.4f, 4.8f, 8.8f, clay);
        Octa(list, 4.6f, 8.8f, 10.4f, clay);
        Ring(list, 3.6f, 1.0f, 10.4f, 12.8f, clay, clay);
        Octa(list, 3.0f, 10.0f, 10.8f, VT(VesselForms.InsideRaw));
        list.Add(new(2.2f, 8.0f, 7.3f, 3.6f, 9.8f, 8.7f, clay));
        list.Add(new(12.4f, 8.0f, 7.3f, 13.8f, 9.8f, 8.7f, clay));
        return list;
    }

    // ---------------- Eimer ----------------

    /// <summary>
    /// Holzeimer: Dauben im Achteck, die untere Hälfte etwas schmaler, Reifen aus Eisen (auf die Kachel gemalt, <see cref="VesselForms.BucketWood"/>), zwei Ösen und ein Bügel aus Zwirn;
    /// die Flüssigkeit steht knapp unter dem Rand, der leere Eimer zeigt dunkles Holz.
    /// </summary>
    private static List<ModelBox> BucketForm(ushort id)
    {
        int wood = VT(VesselForms.BucketWood), rim = VT(VesselForms.BucketRim);
        int liquid = SurfaceTile(id);
        var list = new List<ModelBox>();
        Octa(list, 4.2f, 3.0f, 6.2f, wood, rim);
        Octa(list, 4.8f, 6.2f, 8.0f, wood, rim);
        Ring(list, 4.8f, 0.9f, 8.0f, 10.4f, wood, rim);
        Octa(list, 4.0f, 7.4f, liquid >= 0 ? 9.6f : 8.4f, liquid >= 0 ? liquid : VT(VesselForms.InsideWood));
        int iron = HealingParts.Tile(HealingParts.IronDark), twine = HealingParts.Tile(HealingParts.Twine);
        list.Add(new(2.7f, 9.0f, 7.3f, 3.5f, 10.2f, 8.7f, iron));          // die Ösen
        list.Add(new(12.5f, 9.0f, 7.3f, 13.3f, 10.2f, 8.7f, iron));
        list.Add(new(2.9f, 10.2f, 7.5f, 3.5f, 13.0f, 8.5f, twine));        // der Bügel: zwei Beine und ein Bogen darüber
        list.Add(new(12.5f, 10.2f, 7.5f, 13.1f, 13.0f, 8.5f, twine));
        list.Add(new(2.9f, 12.6f, 7.5f, 13.1f, 13.4f, 8.5f, twine));
        return list;
    }

    // ---------------- Liter ----------------

    /// <summary>Ein Liter einer Flüssigkeit (Zwischenstufe in Fass und Destille): ein Tropfen aus fünf Lagen, unten rund und oben spitz, ganz aus dem Spiegel seiner Flüssigkeit.</summary>
    private static List<ModelBox> DropForm(ushort id)
    {
        int tile = LiquidTile(id);
        var list = new List<ModelBox>();
        (float H, float Y0, float Y1)[] layers = [(1.2f, 3.8f, 4.8f), (1.7f, 4.8f, 5.8f), (2.0f, 5.8f, 6.8f), (2.05f, 6.8f, 7.8f), (1.75f, 7.8f, 8.8f), (1.35f, 8.8f, 9.8f), (0.9f, 9.8f, 10.8f), (0.5f, 10.8f, 11.8f)];
        foreach (var (h, y0, y1) in layers) Round(list, h, y0, y1, tile);
        return list;
    }

    // ---------------- Gussformen ----------------

    /// <summary>Welche Form zu einer Gussform gehört (roh oder gebrannt).</summary>
    private static MoldShape MoldShapeOf(ushort id)
    {
        if (Metals.MoldOf(id) is { } fired) return fired;
        foreach (var shape in Enum.GetValues<MoldShape>())
            if (Metals.RawMold(shape) == id) return shape;
        return MoldShape.Ingot;
    }

    /// <summary>
    /// Gussform: eine Platte aus Ton (14 mal 11 Pixel), in die das Werkstück wirklich hineingeschnitten ist. Die Wände rund um den Hohlraum sind Quader, Zelle für Zelle nach der Zeichnung des
    /// Symbols (<see cref="TextureAtlas.MoldCell"/>, zu Rechtecken zusammengefasst), der Grund des Hohlraums ist dunkel. Roh grau (<see cref="BlockRegistry.TileClay"/>), gebrannt rot.
    /// </summary>
    private static List<ModelBox> MoldForm(ushort id)
    {
        bool raw = Metals.IsRawMold(id);
        var shape = MoldShapeOf(id);
        int clay = raw ? BlockRegistry.TileClay : BlockRegistry.TileFiredClay;
        int inside = VT(raw ? VesselForms.InsideRaw : VesselForms.InsideFired);
        const int x0 = 1, x1 = 14, y0 = 3, y1 = 13; // die Zellen der Zeichnung des Symbols
        const float baseY0 = 6.7f, baseY1 = 7.9f, floorY0 = 7.6f, floorY1 = 8.2f, topY = 9.3f;
        var list = new List<ModelBox> { new(x0, baseY0, y0 - 0.5f, x1 + 1, baseY1, y1 + 0.5f, clay) };

        // Hohlraum und seine Umrandung
        var hole = new bool[16, 16];
        int hx0 = 99, hx1 = -1, hy0 = 99, hy1 = -1;
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
            if (hole[x, y] = TextureAtlas.MoldCell(shape, x, y))
            {
                hx0 = System.Math.Min(hx0, x); hx1 = System.Math.Max(hx1, x); hy0 = System.Math.Min(hy0, y); hy1 = System.Math.Max(hy1, y);
            }
        // der Grund reicht ein Stück unter die Wände (dort ist er verdeckt), aber nicht bis an den Rand der Platte: seine Flächen fallen so mit keiner Wand zusammen
        if (hx1 >= 0)
            list.Add(new(System.Math.Max(x0 + 0.3f, hx0 - 0.5f), floorY0, System.Math.Max(y0 - 0.2f, hy0 - 1.0f), System.Math.Min(x1 + 0.7f, hx1 + 1.5f), floorY1,
                System.Math.Min(y1 + 0.2f, hy1 + 1.0f), inside));

        // die Wände: je Zeile die Läufe ohne Hohlraum, gleiche Läufe untereinander zu einem Quader
        var open = new Dictionary<(int, int), int>(); // Lauf (von, bis) -> Zeile, in der er anfing
        for (int y = y0; y <= y1 + 1; y++)
        {
            var runs = new List<(int From, int To)>();
            if (y <= y1)
                for (int x = x0; x <= x1 + 1; x++)
                {
                    int start = x;
                    while (x <= x1 && !hole[x, y]) x++;
                    if (x > start) runs.Add((start, x)); // [start, x)
                }
            foreach (var (key, began) in open.ToList())
                if (!runs.Contains(key))
                {
                    list.Add(new(key.Item1, baseY1, began - 0.5f, key.Item2, topY, y - 0.5f, clay, TopTile: clay));
                    open.Remove(key);
                }
            foreach (var run in runs) open.TryAdd(run, y);
        }
        return Shrunk(list, 0.86f); // 14 Pixel Breite wären mehr als ein Gegenstand sonst misst (etwa 12)
    }

    /// <summary>Alle Quader (ohne Drehung) um die Mitte des Blocks (8 | 8 | 8) auf den Maßstab <paramref name="s"/> bringen.</summary>
    private static List<ModelBox> Shrunk(List<ModelBox> list, float s)
    {
        static float Sc(float v, float s) => 8 + (v - 8) * s;
        return list.Select(b => b with { X0 = Sc(b.X0, s), Y0 = Sc(b.Y0, s), Z0 = Sc(b.Z0, s), X1 = Sc(b.X1, s), Y1 = Sc(b.Y1, s), Z1 = Sc(b.Z1, s) }).ToList();
    }
}
