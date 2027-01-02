using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Gruppe „Gefäße und Flüssigkeiten“ statt ausgestanzter Bilder (die Verteilung auf die Gruppen und der Zwischenspeicher stehen in <c>Models.ItemForms.cs</c>,
/// die Kacheln in <c>TextureAtlas.FormsVessel.cs</c>). Gebaut wird in Pixeln von der Blockecke (Mitte 8 | 8 | 8), die Vorderseite zeigt nach +Z.
/// <list type="bullet">
/// <item>Töpferware (Becher, Schüsseln, Töpfe, Tiegel, Öllampen, Vorratsgefäß, Gussformen): der Körper des Werkstücks, aus dem sie kommt (<c>Models.Clayware.cs</c>); heiße
/// Mahlzeiten dampfen.</item>
/// <item>Waschpfannen: gestufte, achteckige Körper mit hohlem Rand, gefüllt mit Sand oder Kies.</item>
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
            ItemIds.RawCrucible, ItemIds.Crucible, ItemIds.CrucibleMolten, ItemIds.RawWashPan, ItemIds.WashPan, ItemIds.WashPanSand, ItemIds.WashPanGravel, ItemIds.WashPanBones,
            ItemIds.RawOilLamp, ItemIds.OilLampEmpty,
            ItemIds.Bucket, ItemIds.BucketWater, ItemIds.BucketSlakedLime, ItemIds.BucketMilk, ItemIds.BucketTan, ItemIds.BucketLimeWater, ItemIds.BucketWeakTan,
            ItemIds.WaterLiquid, ItemIds.SlakedLime, ItemIds.MilkLiquid, ItemIds.TanLiquid, ItemIds.LimeWater, ItemIds.WeakTan,
            Content.DyeingIds.Lye, Content.DyeingIds.BucketLye, Content.DyeingIds.SoapMass, Content.DyeingIds.BucketSoap, // Paket Dyeing
        };
        for (int i = 0; i < 4; i++)
        {
            ids.Add((ushort)(ItemIds.PotMeal0 + i));
            ids.Add((ushort)(ItemIds.BowlMeal0 + i));
        }
        for (int i = 0; i < Content.Chemistry.ChemistryItems.FluidCount; i++) // Paket Chemistry
        {
            ids.Add((ushort)(Content.Chemistry.ChemistryItems.AcidLiquid + i));
            ids.Add((ushort)(Content.Chemistry.ChemistryItems.BucketAcid + i));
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
        if (WareInHand(id) is { } ware) return ware; // Models.Clayware.cs
        if (id is BlockIds.CastingMold or BlockIds.CastingMoldHot) return WareInHand(Metals.Mold(MoldShape.Pickaxe)); // als Block sagt der Server, welche es ist
        if (id is ItemIds.RawWashPan or ItemIds.WashPan or ItemIds.WashPanSand or ItemIds.WashPanGravel or ItemIds.WashPanBones) return PanForm(id);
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
        if (Content.Chemistry.ChemistryItems.FluidOf(id) is >= 0 and var fluid) // Paket Chemistry
            return Content.ContentPacks.Of(Content.ContentId.Chemistry).FirstTile + Content.Chemistry.ChemistryTiles.Surface0 + fluid;
        if (id is Content.DyeingIds.Lye or Content.DyeingIds.BucketLye) return Content.DyeingTiles.Tile(Content.DyeingTiles.Lye); // Paket Dyeing
        if (id is Content.DyeingIds.SoapMass or Content.DyeingIds.BucketSoap) return Content.DyeingTiles.Tile(Content.DyeingTiles.SoapMass);
        if (id is ItemIds.BrineLiquid or ItemIds.BucketBrine) return LrTile(Larder.TileBrine);
        if (DyeItems.KindOf(id) is DyeItemKind.Bath or DyeItemKind.Bucket) return Dyes.TileOf(Dyes.TileBath0, DyeItems.DyeIn(id)); // Färbebad
        if (Content.GlazeIds.IsPinkFluid(id)) return Content.DecoPack.GlazeTile(GlazeTiles.PinkBath);
        if (id is ItemIds.LinseedOil or ItemIds.BucketLinseedOil) return StuffParts.Tile(StuffParts.LinseedOil);
        if ((Drinks.ByLiquid(id) ?? Drinks.ByBucket(id)) is { } drink) return VesselForms.DrinkSurface(drink);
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

    // ---------------- Waschpfanne ----------------

    /// <summary>Höhe des Bodens in der leeren Waschpfanne (Pixel); darauf liegen die schweren Körner (<see cref="PanGrains"/>).</summary>
    private const float PanFloor = 8.4f;

    /// <summary>Waschpfanne: breit und flach mit schräger Wand; die ungebrannte aus Ton, die Pfanne aus Holz, gefüllt mit einem Haufen Sand oder Kies.</summary>
    private static List<ModelBox> PanForm(ushort id)
    {
        bool raw = id == ItemIds.RawWashPan;
        int wall = raw ? BlockRegistry.TileClay : BlockRegistry.TilePlanks;
        int inside = VT(raw ? VesselForms.InsideRaw : VesselForms.InsideWood);
        int fill = id == ItemIds.WashPanSand ? BlockRegistry.TileSand : id == ItemIds.WashPanGravel ? BlockRegistry.TileGravel
            : id == ItemIds.WashPanBones ? BlockRegistry.Get(MoreEarth.BonySoil).TileTop : -1;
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
}
