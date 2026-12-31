using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class Models
{
    /// <summary>Oberkante des Korbbodens der Obstpresse und Oberkante der Korbwände.</summary>
    private const float PressFloor = 7, PressRim = 10.4f;

    /// <summary>Unterkante der Pressplatte: oben, halb zugedreht, unten.</summary>
    private static float PlateY(ushort block) => Facings.Base(block) switch
    {
        BlockIds.FruitPressHalf => 9.8f,
        BlockIds.FruitPressDown => 8.2f,
        _ => 11.4f,
    };

    /// <summary>
    /// Getränke: Obstpresse, nach Norden gebaut und mit dem Blick gedreht. Der Korb steht hinten auf vier Beinen, vor ihm unter dem Ausguss
    /// ist Platz für den Eimer; zwei Ständer tragen den Balken, durch den die Spindel mit dem Griff die Platte in den Korb drückt. Die
    /// Platte ist etwas kleiner als der Korb, so sieht man die Früchte am Rand. Die Spindel steht in der Blockmitte: Dort greift von oben eine Welle
    /// an, und der Griff dreht sich (<see cref="PressSpin"/>).
    /// </summary>
    private static ModelBox[] Press(ushort block)
    {
        int wood = BlockRegistry.TilePlanks, dark = BlockRegistry.TileLogSide;
        float plate = PlateY(block);
        return TurnBoxes(Facings.Of(block),
        [
            new(2, 0, 3, 4, 6, 5, dark), new(12, 0, 3, 14, 6, 5, dark), new(2, 0, 11, 4, 6, 13, dark), new(12, 0, 11, 14, 6, 13, dark),
            new(2, 6, 3, 14, PressFloor, 13, wood),
            // Korbwände mit einem Reifen ringsum
            new(2, PressFloor, 3, 14, PressRim, 4, wood), new(2, PressFloor, 12, 14, PressRim, 13, wood),
            new(2, PressFloor, 4, 3, PressRim, 12, wood), new(13, PressFloor, 4, 14, PressRim, 12, wood),
            new(1.7f, 8.2f, 2.7f, 14.3f, 9, 3, dark), new(1.7f, 8.2f, 13, 14.3f, 9, 13.3f, dark),
            new(1.7f, 8.2f, 3, 2, 9, 13, dark), new(14, 8.2f, 3, 14.3f, 9, 13, dark),
            new(7, 6, 13, 9, 6.8f, 14.6f, wood), // Ausguss
            // Ständer, Querbalken, Platte mit Leiste, Spindel
            new(0.2f, 0, 7, 1.7f, 14.6f, 9, dark), new(14.3f, 0, 7, 15.8f, 14.6f, 9, dark),
            new(1.7f, 13, 7, 14.3f, 14.6f, 9, dark),
            new(4, plate, 5, 12, plate + 1, 11, wood),
            new(4, plate + 1, 7.2f, 12, plate + 1.5f, 8.8f, dark),
            new(7.2f, plate + 1.5f, 7.2f, 8.8f, 13, 8.8f, dark),
        ]);
    }

    /// <summary>Kopf der Spindel über dem Balken mit dem Griff darin und einem Eisenring; er dreht sich mit der Hand oder mit der Welle von oben.</summary>
    private static IReadOnlyList<SpinPart>? PressSpin(ushort id) => !PowerNet.IsPress(id) ? null
        : [new SpinPart([
            new(-0.8f, -0.8f, 6.6f, 0.8f, 0.8f, 8, BlockRegistry.TileLogSide),
            new(-0.5f, -4.6f, 6.95f, 0.5f, 4.6f, 7.75f, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop),
            new(-1.05f, -1.05f, 6.62f, 1.05f, 1.05f, 6.92f, OvIron),
            new(-0.65f, -4.9f, 6.8f, 0.65f, -4.2f, 7.9f, OvIron), new(-0.65f, 4.2f, 6.8f, 0.65f, 4.9f, 7.9f, OvIron),
        ], 2)];

    /// <summary>Wo im Korb einzelne Früchte obenauf liegen: rings um die Platte.</summary>
    private static readonly (float X, float Z)[] PressSpots = [(3.9f, 4.9f), (8, 4.9f), (12.1f, 4.9f), (3.9f, 8), (12.1f, 8), (3.9f, 11.1f), (8, 11.1f), (12.1f, 11.1f)];

    /// <summary>Wie die Früchte im Korb aussehen.</summary>
    private static int FruitTile(ushort id) => id == ItemIds.Grapes ? BlockRegistry.TileGrapeSkin
        : id == ItemIds.Honeycomb ? BlockRegistry.TileHive : id == ItemIds.FlaxGrain ? StuffParts.Tile(StuffParts.Linseed)
        : Content.Orchard.OrchardArt.SkinOf(id) is var skin and >= 0 ? skin : Sandwiches.ToppingTile(id);

    /// <summary>Was in der Presse liegt: die Früchte im Korb und der Holzeimer darunter, mit dem Saft darin.</summary>
    private static void PressContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count < Drinks.Slots) return;
        var parts = new List<ModelBox>();
        var fruit = items[Drinks.FruitSlot];
        if (!fruit.IsEmpty)
        {
            int tile = FruitTile(fruit.Id);
            float plate = PlateY(block);
            float top = System.Math.Min(plate, PressFloor + 1 + 2.4f * fruit.Count / Drinks.PressFruit);
            parts.Add(new(3, PressFloor, 4, 13, top, 12, tile));
            float heap = System.Math.Min(top + 1, plate + 0.5f);
            foreach (var (x, z) in PressSpots) parts.Add(new(x - 0.9f, top, z - 0.9f, x + 0.9f, heap, z + 0.9f, tile));
        }
        var bucket = items[Drinks.BucketSlot];
        if (!bucket.IsEmpty) PressBucket(parts, Drinks.PressedLiters(bucket), Drinks.ByBucket(bucket.Id) is { } drink ? JuiceTop(drink) : -1);
        list.AddRange(TurnBoxes(Facings.Of(block), parts));
    }

    /// <summary>Holzeimer vorn unter dem Ausguss, so hoch gefüllt, wie Liter darin sind.</summary>
    private static void PressBucket(List<ModelBox> parts, int liters, int tile)
    {
        int wood = BlockRegistry.TilePlanks, hoop = BlockRegistry.TileCharred;
        parts.Add(new(5, 0, 9.5f, 11, 0.6f, 15.5f, wood));
        parts.Add(new(5, 0.6f, 9.5f, 11, 4.8f, 10.1f, wood));
        parts.Add(new(5, 0.6f, 14.9f, 11, 4.8f, 15.5f, wood));
        parts.Add(new(5, 0.6f, 10.1f, 5.6f, 4.8f, 14.9f, wood));
        parts.Add(new(10.4f, 0.6f, 10.1f, 11, 4.8f, 14.9f, wood));
        parts.Add(new(4.8f, 1.4f, 9.3f, 11.2f, 2.1f, 9.5f, hoop));
        parts.Add(new(4.8f, 1.4f, 15.5f, 11.2f, 2.1f, 15.7f, hoop));
        parts.Add(new(4.8f, 1.4f, 9.5f, 5, 2.1f, 15.5f, hoop));
        parts.Add(new(11, 1.4f, 9.5f, 11.2f, 2.1f, 15.5f, hoop));
        if (liters > 0 && tile >= 0) parts.Add(new(5.6f, 0.6f, 10.1f, 10.4f, 0.8f + 3.6f * liters / Barrels.BucketLiters, 14.9f, tile));
    }

    /// <summary>
    /// Destille (Teil 4), nach Norden gebaut und mit dem Blick gedreht: ein eisernes Gestell mit Beinen bis auf den Boden unter der
    /// Feuerstelle, darauf links der Kupferkessel mit Helm, rechts das Kühlfass; vorn führt ein Rohr hinunter in den Tonkrug, der vor
    /// dem Feuer auf dem Boden steht.
    /// </summary>
    private static ModelBox[] Still(ushort block) => TurnBoxes(Facings.Of(block), [.. StillStand(-16), .. StillBody(), .. StillReceiver()]);

    private static bool IsStill(ushort id) => id is >= BlockIds.Still and < BlockIds.StillBoiling + 4;

    /// <summary>So viel höher als am Boden hängt der Krug auf dem Herd.</summary>
    private const float StillJugUp = 8.4f;

    /// <summary>
    /// Auf einem Kochherd: Jedes Bein endet auf dem, was unter ihm ist (Platte, Sockel oder neben einem schmalen Herd der Boden), und der Krug steht vorn auf
    /// einem Eisenbrett, das am Gestell hängt. Null: Sie steht auf einer Feuerstelle.
    /// </summary>
    private static IReadOnlyList<ModelBox>? StillOnRange(ushort block, ushort below)
    {
        if (!World.StillStand.IsRange(below)) return null;
        const int iron = OvIron, copper = OvCopper;
        var l = new List<ModelBox>(StillStand(0).Skip(8).Concat(StillBody())); // ohne die acht Kästen der Beine
        foreach (var p in StillReceiver())
            if (p.Tile == OvTerra) l.Add(p with { Y0 = p.Y0 + StillJugUp, Y1 = p.Y1 + StillJugUp });
        l.Add(new(12.8f, 1.8f, 11, 13.8f, 2.8f, 18, copper));
        l.Add(new(12.8f, -10.6f + StillJugUp, 17, 13.8f, 1.8f, 18, copper));
        l.Add(new(12.4f, 2.8f, 12, 14.2f, 3.6f, 13, OvCopperDark));
        const float shelf = -16 + StillJugUp;
        l.Add(new(10.4f, shelf - 0.7f, 16.05f, 16.2f, shelf, 20.6f, OvPlate));
        foreach (float x in (float[])[10.4f, 15.7f])
        {
            l.Add(new(x, shelf, 16.05f, x + 0.5f, 1, 16.55f, iron)); // Bänder hinauf zum Gestell
            l.Add(new(x, 0.3f, 15.6f, x + 0.5f, 1, 16.05f, iron));
        }
        var all = new List<ModelBox>(TurnBoxes(Facings.Of(block), l));
        foreach (float x in (float[])[0.2f, 14.6f])
        foreach (float z in (float[])[0.2f, 14.6f])
        {
            float foot = StoveUnder(below, x, z, x + 1.2f, z + 1.2f) - 16;
            all.Add(new(x, foot, z, x + 1.2f, 1, z + 1.2f, iron));
            all.Add(new(x < 8 ? 0 : 14.2f, foot, z < 8 ? 0 : 14.2f, x < 8 ? 1.8f : 16, foot + 0.8f, z < 8 ? 1.8f : 16, OvPlate));
        }
        return Separate(all);
    }

    /// <summary>Wie hoch der Herd unter diesem Fleck reicht (Pixel über dem Boden), 0: daneben.</summary>
    private static float StoveUnder(ushort stove, float x0, float z0, float x1, float z1)
    {
        float top = 0;
        foreach (var b in Block(stove) ?? [])
            if (b.X0 < x1 - 0.05f && b.X1 > x0 + 0.05f && b.Z0 < z1 - 0.05f && b.Z1 > z0 + 0.05f) top = System.Math.Max(top, b.Y1);
        return System.Math.Min(top, 16);
    }

    /// <summary>Als Gegenstand in der Hand und am Boden: kurze Beine und ohne Krug, so bleibt sie etwa einen Block groß.</summary>
    private static ModelBox[] StillItem() => [.. StillStand(-3).Concat(StillBody()).Select(p => p with { Y0 = p.Y0 + 3, Y1 = p.Y1 + 3 })];

    /// <summary>Gestell: vier Beine ab <paramref name="foot"/> mit Füßen, ein Rahmen und zwei Stäbe unter dem Kessel.</summary>
    private static ModelBox[] StillStand(float foot)
    {
        const int iron = OvIron;
        return
        [
            new(0.2f, foot, 0.2f, 1.4f, 1, 1.4f, iron), new(14.6f, foot, 0.2f, 15.8f, 1, 1.4f, iron),
            new(0.2f, foot, 14.6f, 1.4f, 1, 15.8f, iron), new(14.6f, foot, 14.6f, 15.8f, 1, 15.8f, iron),
            new(0, foot, 0, 1.8f, foot + 0.8f, 1.8f, OvPlate), new(14.2f, foot, 0, 16, foot + 0.8f, 1.8f, OvPlate),
            new(0, foot, 14.2f, 1.8f, foot + 0.8f, 16, OvPlate), new(14.2f, foot, 14.2f, 16, foot + 0.8f, 16, OvPlate),
            new(1.4f, 0, 0.2f, 14.6f, 1, 1.4f, iron), new(1.4f, 0, 14.6f, 14.6f, 1, 15.8f, iron),
            new(0.2f, 0, 1.4f, 1.4f, 1, 14.6f, iron), new(14.6f, 0, 1.4f, 15.8f, 1, 14.6f, iron),
            new(1.4f, 0, 5, 14.6f, 0.8f, 6.2f, iron), new(1.4f, 0, 9.8f, 14.6f, 0.8f, 11, iron),
        ];
    }

    /// <summary>Kessel (Boden, Bauch mit Nietbändern, Schulter, Zwiebelhelm), Schwanenhals und Kühlfass mit Kühlschlange.</summary>
    private static ModelBox[] StillBody()
    {
        const int copper = OvCopper, dark = OvCopperDark;
        int wood = BlockRegistry.TileBarrelSide, hoop = OvIron;
        return
        [
            new(3.2f, 0.8f, 5.2f, 8.8f, 1.8f, 10.8f, dark),
            new(2.2f, 1.8f, 4.2f, 9.8f, 6.8f, 11.8f, copper), new(1.2f, 2.4f, 5, 10.8f, 6.2f, 11, copper),
            new(3, 2.4f, 3.2f, 9, 6.2f, 12.8f, copper),
            new(1, 4.2f, 4.8f, 11, 5.2f, 11.2f, dark), new(2.8f, 4.2f, 3, 9.2f, 5.2f, 13, dark),
            new(3.4f, 4.5f, 13, 3.9f, 4.9f, 13.15f, OvPlate), new(4.8f, 4.5f, 13, 5.3f, 4.9f, 13.15f, OvPlate),
            new(6.2f, 4.5f, 13, 6.7f, 4.9f, 13.15f, OvPlate), new(7.6f, 4.5f, 13, 8.1f, 4.9f, 13.15f, OvPlate),
            new(0.85f, 4.5f, 6, 1, 4.9f, 6.5f, OvPlate), new(0.85f, 4.5f, 9.5f, 1, 4.9f, 10, OvPlate),
            new(3, 6.8f, 5, 9, 7.8f, 11, copper),
            new(4.2f, 7.8f, 6.2f, 7.8f, 8.8f, 9.8f, dark),
            new(3.2f, 8.8f, 5.2f, 8.8f, 10.8f, 10.8f, copper), new(3.8f, 10.8f, 5.8f, 8.2f, 11.8f, 10.2f, copper),
            new(4.8f, 11.8f, 6.8f, 7.2f, 12.8f, 9.2f, copper), new(5.5f, 12.8f, 7.5f, 6.5f, 13.6f, 8.5f, dark),
            // Schwanenhals in Stufen ins Fass
            new(8.8f, 10.4f, 7.4f, 11.2f, 11.8f, 8.6f, copper), new(11.2f, 9.6f, 7.4f, 13.6f, 10.8f, 8.6f, copper),
            new(12.4f, 3, 7.4f, 13.6f, 9.6f, 8.6f, copper),
            // Fass aus Dauben mit zwei Eisenreifen und Kühlschlange
            new(11.2f, 1, 5, 15.8f, 1.8f, 11, wood), new(11.2f, 1.8f, 5, 15.8f, 9, 5.6f, wood), new(11.2f, 1.8f, 10.4f, 15.8f, 9, 11, wood),
            new(11.2f, 1.8f, 5.6f, 11.8f, 9, 10.4f, wood), new(15.2f, 1.8f, 5.6f, 15.8f, 9, 10.4f, wood),
            new(11, 2.6f, 4.8f, 16, 3.4f, 5, hoop), new(11, 2.6f, 11, 16, 3.4f, 11.2f, hoop), new(15.8f, 2.6f, 5, 16, 3.4f, 11, hoop),
            new(11, 7, 4.8f, 16, 7.8f, 5, hoop), new(11, 7, 11, 16, 7.8f, 11.2f, hoop), new(15.8f, 7, 5, 16, 7.8f, 11, hoop),
            new(12, 7.6f, 6.2f, 15, 8.2f, 6.8f, dark), new(12, 7.6f, 9.2f, 15, 8.2f, 9.8f, dark), new(14.4f, 7.6f, 6.8f, 15, 8.2f, 9.2f, dark),
        ];
    }

    /// <summary>Ablauf vorn aus dem Fass mit Hahn, hinunter in den Tonkrug.</summary>
    private static ModelBox[] StillReceiver()
    {
        const int copper = OvCopper, clay = OvTerra;
        return
        [
            new(12.8f, 1.8f, 11, 13.8f, 2.8f, 18, copper), new(12.8f, -10.6f, 17, 13.8f, 1.8f, 18, copper),
            new(12.4f, 2.8f, 12, 14.2f, 3.6f, 13, OvCopperDark),
            new(11, -16, 15.4f, 15.6f, -15.4f, 20, clay),
            new(11, -15.4f, 15.4f, 15.6f, -11.4f, 16, clay), new(11, -15.4f, 19.4f, 15.6f, -11.4f, 20, clay),
            new(11, -15.4f, 16, 11.6f, -11.4f, 19.4f, clay), new(15, -15.4f, 16, 15.6f, -11.4f, 19.4f, clay),
            new(10.2f, -14.6f, 17, 11, -13.8f, 18.4f, clay), new(10.2f, -14.6f, 17, 10.8f, -12.2f, 18.4f, clay),
            new(10.2f, -12.8f, 17, 11, -12, 18.4f, clay),
            // Wulstrand
            new(10.7f, -12, 15.1f, 15.9f, -11.2f, 15.5f, clay), new(10.7f, -12, 19.9f, 15.9f, -11.2f, 20.3f, clay),
            new(10.7f, -12, 15.5f, 11.1f, -11.2f, 19.9f, clay), new(15.5f, -12, 15.5f, 15.9f, -11.2f, 19.9f, clay),
        ];
    }

    /// <summary>Was in der Destille ist: Wasser oben im Kühlfass, der Brand im Krug.</summary>
    private static void StillContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count < Distilling.Slots) return;
        var parts = new List<ModelBox>();
        var cool = items[Distilling.CoolSlot];
        if (!cool.IsEmpty)
            parts.Add(new(11.8f, 1.8f, 5.6f, 15.2f, 2.4f + 6 * cool.Count / (float)Distilling.CoolLiters, 10.4f, BlockRegistry.TileStillWater));
        var spirit = items[Distilling.SpiritSlot];
        float up = items.Count > Distilling.Slots && World.StillStand.IsRange(items[Distilling.Slots].Id) ? StillJugUp : 0; // auf dem Herd hängt der Krug höher
        if (!spirit.IsEmpty && Drinks.ByLiquid(spirit.Id) is { } drink)
            parts.Add(new(11.6f, up - 15.4f, 16, 15, up - 15 + 3.4f * spirit.Count / Distilling.SpiritLiters, 19.4f, JuiceTop(drink)));
        list.AddRange(TurnBoxes(Facings.Of(block), parts));
    }

    /// <summary>Kachel der Flüssigkeitsoberfläche eines Getränks.</summary>
    private static int JuiceTop(Drinks.Drink drink) => drink.Surface >= 0 ? VesselForms.DrinkSurface(drink)
        : drink.Liquid == ItemIds.LinseedOil ? StuffParts.Tile(StuffParts.LinseedOil) : Drinks.Tile(drink, BlockRegistry.TileJuiceTop0, BlockRegistry.TileWineTop0, BlockRegistry.TileBrewTop0);

    /// <summary>Wo die Trauben an der Rebe hängen (oberes Ende jeder Traube).</summary>
    private static readonly (float X, float Y, float Z)[] GrapeSpots = [(8, 9.6f, 11.8f), (11.8f, 10.6f, 6.8f), (4.4f, 8.6f, 7), (8.4f, 10, 4.2f)];

    /// <summary>Weinrebe: Pfahl mit Querholz, Laub als gekreuzte Flächen, reif mit hängenden Trauben.</summary>
    private static ModelBox[] Vine(ushort block)
    {
        List<ModelBox> list =
        [
            new(7.2f, 0, 7.2f, 8.8f, 15, 8.8f, BlockRegistry.TileLogSide),
            new(3, 11, 7.6f, 13, 11.8f, 8.4f, BlockRegistry.TileLogSide),
            // zwei schräg gedrehte Kreuze: aus keiner Blickrichtung steht das Laub nur als Strich da
            new(1.5f, 4, 1.5f, 14.5f, 16, 14.5f, BlockRegistry.TileVineLeaf, RotY: 22.5f, Ox: 8, Oz: 8, Cross: true),
            new(3, 8, 3, 13, 16, 13, BlockRegistry.TileVineLeaf, RotY: -22.5f, Ox: 8, Oz: 8, Cross: true),
        ];
        if (block != BlockIds.GrapeVineRipe) return [.. list];
        foreach (var (x, y, z) in GrapeSpots)
        {
            list.Add(new(x - 1.4f, y - 1.6f, z - 1.4f, x + 1.4f, y, z + 1.4f, BlockRegistry.TileGrapeSkin));
            list.Add(new(x - 1, y - 3, z - 1, x + 1, y - 1.6f, z + 1, BlockRegistry.TileGrapeSkin));
            list.Add(new(x - 0.5f, y - 4.1f, z - 0.5f, x + 0.5f, y - 3, z + 0.5f, BlockRegistry.TileGrapeSkin));
        }
        return [.. list];
    }
}
