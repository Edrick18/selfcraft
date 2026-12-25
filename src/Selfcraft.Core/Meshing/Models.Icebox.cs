using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kühlen ohne Strom (<see cref="Icebox"/>): Eisklumpen und Schnee, der Eimer am Boden und das Eis in Fass und Eimer (<see cref="IceVessels"/>); Eistruhe und
/// Eisschrank stehen in Models.Icebox.Furniture.cs.
/// </summary>
public static partial class Models
{
    private static int Ib(int k) => Icebox.Tile(k);

    private static IReadOnlyList<ModelBox>? IceboxBlock(ushort id) =>
        id == BlockIds.StandingBucket ? StandingBucketForm() : Icebox.IsChest(id) ? IceboxLay(IceChestBody(), id) : Icebox.IsCabinet(id) ? IceboxLay(IceCabinetHalf(Icebox.IsCabinetTop(id)), id) : null;

    /// <summary>Form in der Hand, am Boden und im Fach, wenn sie anders ist als der Block.</summary>
    private static IReadOnlyList<ModelBox>? IceboxItem(ushort id) => id switch
    {
        ItemIds.IceLump => MfFit(LumpForm(), 9),
        ItemIds.Snow => MfFit(SnowForm(), 10),
        ItemIds.IceBucket => IceBucketForm(),
        _ when Icebox.Is(id) => WholeIcebox(Icebox.IsChest(id)),
        _ => null,
    };

    /// <summary>Ein abgeschlagener Eisklumpen: ein kantiges Stück, daran zwei kleinere, mit heller Bruchfläche oben.</summary>
    private static List<ModelBox> LumpForm()
    {
        int ice = Ib(Icebox.TileIce), broken = Ib(Icebox.TileIceBroken);
        return
        [
            MfR(3.4f, 0.4f, 4.2f, 11.4f, 6.8f, 10.8f, ice, 4, 18, -7, 7.4f, 3.6f, 7.5f, top: broken),
            MfR(8.2f, 0.2f, 5.6f, 13.2f, 4.6f, 11.8f, broken, -9, -24, 12, 10.7f, 2.4f, 8.7f, top: ice),
            MfR(5.2f, 4.6f, 5.4f, 9.4f, 8.6f, 9.4f, ice, 14, 41, 10, 7.3f, 6.6f, 7.4f, top: broken),
            MfR(3.0f, 0.1f, 8.6f, 6.8f, 3.2f, 12.6f, broken, 8, 33, -10, 4.9f, 1.6f, 10.6f),
        ];
    }

    /// <summary>Ein Häufchen lockerer Schnee mit ein paar Brocken.</summary>
    private static List<ModelBox> SnowForm()
    {
        var list = new List<ModelBox>();
        int snow = Ib(Icebox.TileSnow);
        Octa(list, 6.2f, 0.3f, 1.9f, snow);
        Octa(list, 4.9f, 1.9f, 3.6f, snow);
        list.Add(MfR(4.8f, 3.1f, 5.0f, 10.6f, 5.4f, 10.4f, snow, 5, 24, -6, 7.7f, 4.2f, 7.7f));
        list.Add(MfR(6.2f, 4.9f, 6.0f, 9.6f, 6.6f, 9.2f, snow, -8, 51, 7, 7.9f, 5.7f, 7.6f));
        list.Add(MfR(11.4f, 0.4f, 10.2f, 13.6f, 2.3f, 12.3f, snow, 9, 30, 6, 12.5f, 1.4f, 11.2f));
        return list;
    }

    // ---------------- Fass und Eimer mit Eis ----------------

    /// <summary>Innen im stehenden Eimer: Höhe des Bodens und des Rands.</summary>
    private const float PailFloor = 1.2f, PailBrim = 7.2f;

    /// <summary>
    /// Der Holzeimer (<see cref="BucketForm"/>) am Boden, innen hohl: man sieht, wie hoch Wasser und Eis stehen. Der Bügel liegt umgeklappt auf dem Rand.
    /// </summary>
    private static List<ModelBox> StandingBucketForm()
    {
        int wood = VT(VesselForms.BucketWood), rim = VT(VesselForms.BucketRim), iron = HealingParts.Tile(HealingParts.IronDark), twine = HealingParts.Tile(HealingParts.Twine);
        var list = new List<ModelBox>();
        Octa(list, 3.5f, 0.3f, PailFloor, VT(VesselForms.InsideWood));
        Ring(list, 4.2f, 0.9f, 0, 3.2f, wood, rim);
        Ring(list, 4.8f, 0.9f, 3.2f, PailBrim, wood, rim);
        const float hinge = 6.3f, bow = 5.3f, lie = 77; // so weit reicht der Bügel über die Ösen, und so weit ist er umgeklappt
        foreach (float x in new[] { 2.8f, 12.4f })
        {
            list.Add(new(x - 0.1f, hinge - 0.7f, 7.3f, x + 0.9f, hinge + 0.6f, 8.7f, iron));
            list.Add(new(x, hinge, 7.6f, x + 0.8f, hinge + bow, 8.4f, twine, RotX: lie, Oy: hinge, Oz: 8));
        }
        list.Add(new(2.8f, hinge + bow - 0.7f, 7.55f, 13.2f, hinge + bow + 0.1f, 8.45f, twine, RotX: lie, Oy: hinge, Oz: 8));
        return list;
    }

    /// <summary>Was im stehenden Eimer zu sehen ist (<see cref="IceVessels.Shown"/>).</summary>
    private static void PailContents(List<ModelBox> list, IReadOnlyList<ItemStack> items)
    {
        if (items.Count == 0) return;
        bool ice = items.Count > IceVessels.BucketSlots;
        if (!ice && items.Count > 1 && items[1].Id == ItemIds.Honeycomb) CombsOverPail(list, items[0], items[1].Count / (float)CombPress.Strokes);
        IceInVessel(list, items[0], ice ? items[1].Count : 0, ice ? items[2].Count : 0, IceVessels.Bucket.Size, PailFloor, PailBrim, 3.7f, 1.3f,
            (y0, y1, tile) => Octa(list, y1 > 3.3f ? 3.95f : 3.35f, y0, y1, tile));
    }

    /// <summary>Waben, die über dem Eimer ausgepresst werden (<see cref="CombPress"/>): Sie werden immer flacher, und der Honig läuft daraus herunter.</summary>
    private static void CombsOverPail(List<ModelBox> list, ItemStack inside, float done)
    {
        int comb = FoodParts.Tile(FoodParts.CombFace), honey = LiquidTile(inside.IsEmpty ? new ItemStack(ItemIds.HoneyLiquid, 1) : inside);
        float y = PailBrim + 0.6f, high = 3.2f - 2.2f * done;
        list.Add(new(5.2f, y, 5.6f, 10.8f, y + high, 10.4f, comb, RotY: 24, Ox: 8, Oz: 8));
        list.Add(new(5.6f, y + high + 0.05f, 6.0f, 10.4f, y + high * 1.6f, 10.0f, comb, RotY: -13, Ox: 8, Oz: 8));
        list.Add(new(7.6f, PailFloor, 7.7f, 8.3f, y, 8.4f, honey));
        list.Add(new(6.3f, y - 1.6f, 8.8f, 6.8f, y, 9.3f, honey));
        list.Add(new(9.3f, y - 1.1f, 6.7f, 9.8f, y, 7.2f, honey));
    }

    /// <summary>
    /// Flüssigkeit und Eis in einem Gefäß vom Boden bis zum Rand. Zusammen stehen sie so hoch, wie sie Platz brauchen. Zwischen vielen Klumpen steht das
    /// Schmelzwasser unten; haben sie genug davon, schwimmen sie darin.
    /// </summary>
    /// <param name="per">So viele Stück stehen für einen gezeichneten Klumpen.</param>
    /// <param name="fill">Füllt das Gefäß von einer Höhe bis zur anderen mit einer Kachel.</param>
    private static void IceInVessel(List<ModelBox> list, ItemStack liquid, int lumps, int snow, int size, float floor, float brim, float r, float per, Action<float, float, int> fill)
    {
        int liters = liquid.IsEmpty ? 0 : liquid.Count, all = System.Math.Min(size, liters + lumps + snow);
        float High(int n) => floor + 0.4f + (brim - floor - 0.8f) * n / size;
        float surface = liters > 0 ? High(System.Math.Min(all, 2 * liters)) : floor, top = High(all);
        if (liters > 0) fill(floor - 0.3f, surface, (Honey.Is(liquid.Id) ? LiquidTile(liquid) : SurfaceTile(liquid.Id)));
        if (lumps + snow == 0) return;
        bool piled = top - surface > 0.7f; // ein Haufen über dem Wasser, sonst einzelne Stücke darin
        int white = Ib(Icebox.TileSnow), ice = Ib(Icebox.TileIce), broken = Ib(Icebox.TileIceBroken);
        if (piled) fill(surface - 0.3f, top - 0.7f, snow > lumps ? white : broken);
        const int most = 9;
        int a = (int)MathF.Ceiling(lumps / per), b = (int)MathF.Ceiling(snow / per);
        if (a + b > most)
        {
            b = snow == 0 ? 0 : System.Math.Clamp(most * b / (a + b), 1, lumps == 0 ? most : most - 1);
            a = most - b;
        }
        for (int i = 0, n = a + b; i < n; i++) // im Kreis verteilt, jeder anders gekippt
        {
            bool isSnow = (i + 1) * b / n != i * b / n;
            float turn = i * 2.399f + 0.6f, far = n == 1 ? 0.8f : r * 0.74f * MathF.Sqrt((i + 0.35f) / n);
            float x = 8 + far * MathF.Cos(turn), z = 8 + far * MathF.Sin(turn), y = top - (piled ? 1.0f : 0.75f) + 0.05f * i;
            float w = 0.95f + 0.45f * MfRand(77, i, 2), d = 0.95f + 0.6f * MfRand(77, i, 1), h = (isSnow ? 1.15f : 1.5f) + 0.6f * MfRand(77, i, 3), tip = isSnow ? 14 : 30;
            list.Add(MfR(x - w, y, z - d, x + w, y + h, z + d, isSnow ? white : i % 2 == 0 ? broken : ice,
                (MfRand(77, i, 4) - 0.5f) * tip, MfRand(77, i, 5) * 90, (MfRand(77, i, 6) - 0.5f) * tip, x, y + h / 2, z, top: isSnow ? white : i % 3 == 0 ? ice : broken));
        }
    }

    /// <summary>Der Eimer mit Eis in der Hand: ein voller Eimer, in dem Klumpen schwimmen.</summary>
    private static List<ModelBox> IceBucketForm()
    {
        var list = BucketForm(ItemIds.BucketWater);
        IceInVessel(list, ItemStack.Empty, 7, 0, 7, 7.4f, 10.4f, 3.6f, 1, (_, _, _) => { }); // das Wasser zeichnet schon der Eimer
        return list;
    }
}
