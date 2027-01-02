using System.Collections.Concurrent;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using MfMetal = Selfcraft.Core.Items.Metal;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Töpferware sieht überall aus wie das Werkstück, aus dem sie kommt: Am Boden, auf dem Feuer, als Block, in der Hand und im Gepäck steht derselbe Körper,
/// gebaut aus den Würfeln der Vorlage (<see cref="Workpieces.Single"/>), ein Würfel ist ein Pixel. Rohes hat genau diese Würfel; Gebranntes hat einen
/// dünneren Rand, Griffe, Füllung und dunkles Inneres, aber dieselben Maße.
/// </summary>
public static partial class Models
{
    /// <summary>Gebranntes hat am offenen Rand eine so viel dünnere Wand (Pixel): So sieht man, was darin ist.</summary>
    private const float FiredRim = 0.4f;

    /// <summary>Aus den Würfeln einer Vorlage: Maße, Kästen um die Mitte (Boden bei 0) und der Hohlraum je Schicht.</summary>
    private sealed class Ware
    {
        public required int Wide, Deep, High;

        /// <summary>Kästen des Körpers; <see cref="ModelBox.Tile"/> ist die Schicht, in der sie beginnen.</summary>
        public required List<ModelBox> Raw, Fired;

        /// <summary>Kästen des Hohlraums, unten beginnend; seitlich so weit wie die Wände des Gebrannten.</summary>
        public required List<ModelBox> Hollow;

        /// <summary>Der Körper aus dieser Kachel, oder aus einer je Schicht.</summary>
        public IEnumerable<ModelBox> Body(bool raw, Func<int, int> tile, int top = -1) =>
            (raw ? Raw : Fired).Select(b => b with { Tile = tile(b.Tile), TopTile = top });
    }

    private static readonly ConcurrentDictionary<int, Ware> Wares = new();

    /// <summary>Der Körper zu diesem ungebrannten Stück (oder Lehmbackofen).</summary>
    private static Ware WareOf(ushort raw)
    {
        var r = Workpieces.Making(raw).First();
        return Wares.GetOrAdd(r.Id, _ => BuildWare(r));
    }

    /// <summary>Das ungebrannte Stück zu gebrannter, gefüllter oder ungebrannter Töpferware, 0 für alles andere.</summary>
    public static ushort RawWare(ushort id) => Clays.Base(id) switch
    {
        ItemIds.RawBowl or ItemIds.Bowl => ItemIds.RawBowl,
        ItemIds.RawCookingPot or ItemIds.CookingPot or ItemIds.HerbTeaPot => ItemIds.RawCookingPot,
        ItemIds.RawCrock or ItemIds.Crock => ItemIds.RawCrock,
        _ when Stowage.RawWare(id) is var jug and not 0 => jug, // Paket Chests
        _ when Content.WaterCans.RawWare(id) is var can and not 0 => can, // Paket Water
        ItemIds.RawCrucible or ItemIds.Crucible or ItemIds.CrucibleMolten => ItemIds.RawCrucible,
        ItemIds.RawCup or ItemIds.Cup or ItemIds.HerbTea or MeadowItems.ChamomileTea or MeadowItems.MintTea or MeadowItems.CoughTea => ItemIds.RawCup,
        ItemIds.RawOilLamp or ItemIds.OilLampEmpty or BlockIds.OilLamp => ItemIds.RawOilLamp,
        ItemIds.RawFlowerPot or Decor.FlowerPot => ItemIds.RawFlowerPot,
        ItemIds.RawFlowerBowl or Decor.FlowerBowl => ItemIds.RawFlowerBowl,
        ItemIds.RawVessel or BlockIds.Vessel => ItemIds.RawVessel,
        _ when Metals.IsRawMold(id) => id,
        _ when Metals.MoldOf(id) is { } shape => Metals.RawMold(shape),
        _ when Cooking.IsBowlMeal(id) => ItemIds.RawBowl,
        _ when Cooking.IsPotMeal(id) => ItemIds.RawCookingPot,
        _ when Cooking.IsCrockMeal(id) || SpawnItems.IsCrock(id) => ItemIds.RawCrock,
        _ when Content.PantryIds.IsCup(id) => ItemIds.RawCup, // Paket Pantry
        _ when Drinks.ByCup(id) is not null || HealingTinctures.TopTileOfCup(id) >= 0 => ItemIds.RawCup,
        _ => 0,
    };

    /// <summary>Zeigt dieser Gegenstand den Ton, aus dem er ist, und gibt es ihn deshalb in allen Farben (<see cref="Clays"/>)? Becher nicht: Die kennt Vintage Story nicht.</summary>
    internal static bool ShowsClay(ushort id) => RawWare(id) is not (0 or ItemIds.RawCup) || Content.KilnIds.IsRawWare(id) || id == ItemIds.WoundSalve || IceCream.IsMix(id) || IceCream.IsIce(id);

    /// <summary>Ungebrannte Töpferware.</summary>
    internal static bool IsRawClay(ushort id) => RawWare(id) == id && id != 0 || Content.KilnIds.IsRawWare(id);

    /// <summary>Dieselben Quader in der Tonfarbe dieses Stapels.</summary>
    private static IEnumerable<ModelBox> Toned(IEnumerable<ModelBox> boxes, ItemStack s) =>
        CoffeeIn(s) ? CoffeePot(boxes, s) // Paket Pantry
        : Content.Cookware.Of(s) is { } pot ? CookwareBoxes(pot, FillingOf(s.Id)) // Topf aus Metall: eigener Körper (Content/Variants)
        : Content.TinCups.IsFull(s) ? TinCupBoxes(s.Id) // Blechbecher mit Getränk (Content/Preserves)
        : Clays.HueOf(s) is var hue && hue == ClayHue.Plain ? boxes : WareTiles.Retile([.. boxes], (int)hue);

    /// <summary>Dasselbe Netz mit getauschten Kacheln.</summary>
    private static MeshData Relayered(MeshData from, Func<int, int> tile)
    {
        var m = new MeshData();
        m.Positions.AddRange(from.Positions);
        m.Normals.AddRange(from.Normals);
        m.Uvs.AddRange(from.Uvs);
        m.Layers.AddRange(from.Layers.Select(l => (float)tile((int)l)));
        m.Tints.AddRange(from.Tints);
        m.Shades.AddRange(from.Shades);
        m.SkyLight.AddRange(from.SkyLight);
        m.BlockLight.AddRange(from.BlockLight);
        m.Cool.AddRange(from.Cool);
        m.Steady.AddRange(from.Steady);
        m.Stain.AddRange(from.Stain);
        m.Wind.AddRange(from.Wind);
        m.Covers.AddRange(from.Covers);
        m.Indices.AddRange(from.Indices);
        return m;
    }

    private static readonly ConcurrentDictionary<(ushort, ClayHue), MeshData> ToneCache = new();

    /// <summary>
    /// Ein Stück Töpferware in voller Größe um die Mitte, Boden y = 0, mit allem, was darin ist; null, wenn es keine ist.
    /// </summary>
    public static List<ModelBox>? Clayware(ushort id)
    {
        if (Content.Cookware.Of(new ItemStack(id, 1)) is { } metal) return CookwareBoxes(metal, null);
        ushort shape = RawWare(id);
        if (shape == 0) return null;
        if (Clays.Of(id) is var style and > 0) return [.. WareTiles.Retile(Clayware(Clays.Base(id))!, style)];
        bool raw = shape == id;
        var ware = WareOf(shape);
        int clay = raw ? BlockRegistry.TileClay : BlockRegistry.TileFiredClay;
        var list = new List<ModelBox>();
        switch (shape)
        {
            case ItemIds.RawCrock:
                CrockWare(list, ware, id, raw);
                return list;
            case ItemIds.RawVessel when !raw:
                VesselWare(list, ware);
                return list;
            case ItemIds.RawCrucible when !raw:
                clay = VT(VesselForms.CrucibleClay);
                break;
            case ItemIds.RawFlowerPot when !raw:
                list.AddRange(ware.Body(false, _ => DT(Decor.TilePot), DT(Decor.TilePotPlain)));
                Inside(list, ware, DT(Decor.TilePotPlain));
                return list;
            case ItemIds.RawFlowerBowl when !raw:
                list.AddRange(ware.Body(false, _ => DT(Decor.TileBowl), DT(Decor.TileBowlPlain)));
                Inside(list, ware, DT(Decor.TileBowlPlain));
                return list;
        }
        list.AddRange(ware.Body(raw, _ => clay));
        if (raw) return list;
        switch (shape)
        {
            case ItemIds.RawCookingPot: // zwei Ösen am Bauch
                foreach (int side in (int[])[-1, 1])
                    list.Add(new(-1.1f, 3, side < 0 ? -3.95f : 3.5f, 1.1f, 4.3f, side < 0 ? -3.5f : 3.95f, clay));
                break;
            case Stowage.RawJug when id is Stowage.JugFull or ItemIds.JugJuice or ItemIds.JugWine: // Paket Chests: ein Holzstopfen im Ausguss
                list.Add(new(-1.8f, 8.6f, -1.3f, 0.8f, 10.8f, 1.3f, BlockRegistry.TilePlanks));
                if (id == ItemIds.JugJuice) list.Add(new(-2.9f, 7.6f, -2.4f, 1.9f, 9, 2.4f, BlockRegistry.TileJuiceTop0)); // ein Band in Saftfarbe
                if (id == ItemIds.JugWine) // Gegorenes: mit Schnur verschnürt und versiegelt
                {
                    list.Add(new(-2.9f, 7.6f, -2.4f, 1.9f, 9, 2.4f, BlockRegistry.TileRope));
                    list.Add(new(-1.3f, 10.8f, -0.9f, 0.3f, 11.4f, 0.9f, BlockRegistry.TileCharred));
                }
                break;
            case Stowage.RawJug when id == Stowage.JugMilk: // über die Milch ist ein Tuch gebunden
                list.Add(new(-3.3f, 9, -2.8f, 2.3f, 9.8f, 2.8f, BlockRegistry.TileLinen));
                list.Add(new(-2.9f, 8, -2.4f, 1.9f, 9, 2.4f, BlockRegistry.TileRope));
                break;
            case ItemIds.RawCrucible: // die Lippe zum Gießen
                list.Add(new(-0.5f, 6.1f, 1.5f, 0.5f, 6.9f, 2.3f, clay));
                break;
            case ItemIds.RawOilLamp when id == BlockIds.OilLamp: // der Docht in der Schnauze
                list.Add(new(-0.3f, 2.9f, LampNose - 0.3f, 0.3f, LampWick, LampNose + 0.3f, BlockRegistry.TileCharred));
                break;
        }
        if (FillingOf(id) is var (tile, level)) Fill(list, ware, tile, level);
        else Inside(list, ware, VT(VesselForms.InsideFired));
        return list;
    }

    /// <summary>So hoch steht ein voller Becher, und mit Schaumkrone (Pixel über dem Boden).</summary>
    private const float CupFull = 4.7f, CupFoam = 4.95f;

    /// <summary>So weit vor der Mitte sitzt die Schnauze der Öllampe, und so hoch endet ihr Docht; dort brennt die Flamme (Pixel).</summary>
    public const float LampNose = 3, LampWick = 3.6f;

    /// <summary>Was darin ist: die Kachel seines Spiegels und wie hoch er steht (Pixel über dem Boden).</summary>
    private static (int Tile, float Level)? FillingOf(ushort id)
    {
        if (id == BlockIds.OilLamp) return (FoodParts.Tile(FoodParts.Tallow), 1.7f);
        if (id == ItemIds.CrucibleMolten) return (BlockRegistry.TileOvMolten, 6.7f);
        if (id == ItemIds.HerbTeaPot) return (HealingParts.Tile(HealingParts.TeaSurface), 5.6f);
        if (id == Content.WaterCans.Full) return (VT(VesselForms.Water), 6.6f); // Paket Water: Wasser steht bis unter den Rand
        if (Cooking.IsPotMeal(id)) return (MealSurface(Cooking.MealOf(id)), 5.6f);
        if (Cooking.IsBowlMeal(id)) return (MealSurface(Cooking.MealOf(id)), 1.75f);
        if (MeadowItems.IsTeaCup(id)) return (ItemRegistry.Get(id).Tile, CupFull);
        if (Content.PantryIds.IsCup(id)) return (CupTile(id), CupFull); // Paket Pantry
        if (id == ItemIds.HerbTea) return (HealingParts.Tile(HealingParts.TeaSurface), CupFull);
        if (id == ItemIds.Tincture) return (HealingParts.Tile(HealingParts.TinctureSurface), CupFull);
        if (id == ItemIds.HealingDraught) return (HealingParts.Tile(HealingParts.DraughtSurface), CupFull);
        if (Drinks.ByCup(id) is { } drink) return (VesselForms.DrinkSurface(drink), drink.Liquid == ItemIds.BeerLiquid || Content.GrainBrews.Foams(drink.Liquid) ? CupFoam : CupFull);
        if (HealingTinctures.TopTileOfCup(id) is var surface and >= 0) return (surface, CupFull);
        return null;
    }

    /// <summary>Den Hohlraum bis zu dieser Höhe füllen. Der Spiegel ist wenigstens so dick wie <see cref="Thinnest"/>, notfalls reicht er etwas in den Boden.</summary>
    private static void Fill(List<ModelBox> list, Ware ware, int tile, float level)
    {
        foreach (var b in ware.Hollow)
            if (b.Y0 < level) list.Add(b with { Y0 = MathF.Min(b.Y0, MathF.Min(b.Y1, level) - Thinnest), Y1 = MathF.Min(b.Y1, level), Tile = tile, TopTile = tile });
    }

    /// <summary>Dünnere Scheiben flimmern aus der Ferne (Pixel).</summary>
    private const float Thinnest = 0.6f;

    /// <summary>Nur die Füllung eines gebrannten Stücks, um die Mitte.</summary>
    private static List<ModelBox> Filling(ushort id, int tile, float level)
    {
        var list = new List<ModelBox>();
        Fill(list, WareOf(RawWare(id)), tile, level);
        return list;
    }

    /// <summary>Leer und gebrannt ist der Grund dunkel.</summary>
    private static void Inside(List<ModelBox> list, Ware ware, int tile)
    {
        if (ware.Hollow.Count == 0) return;
        float floor = ware.Hollow.Min(b => b.Y0);
        foreach (var b in ware.Hollow)
            if (b.Y0 == floor) list.Add(b with { Y0 = floor + 0.15f - Thinnest, Y1 = floor + 0.15f, Tile = tile, TopTile = tile });
    }

    /// <summary>
    /// Steintopf: graues Steinzeug, oben und am Deckel braun glasiert. Gefüllt trägt er vorn ein Schildchen in der Farbe des Inhalts, versiegelt quillt unter
    /// dem Deckel das Wachs hervor. Offen mit Pilzbrut steht er ohne Deckel da (<see cref="SpawnCrockPiece(ItemStack)"/>).
    /// </summary>
    private static void CrockWare(List<ModelBox> list, Ware ware, ushort id, bool raw)
    {
        if (id is ItemIds.SpawnCrock or ItemIds.SpawnCrockGrown)
        {
            list.AddRange(SpawnCrockPiece(id == ItemIds.SpawnCrockGrown, ShroomFarm.GrassPerCrock, wet: true, kind: true));
            return;
        }
        int body = raw ? BlockRegistry.TileClay : Meals.TileOf(Meals.TileStoneware), glaze = raw ? BlockRegistry.TileClay : Meals.TileOf(Meals.TileGlaze);
        list.AddRange(ware.Body(raw, l => l is 5 ? glaze : body, -1));
        if (raw) return;
        list.Add(new(-2.6f, 3.2f, -2.6f, 2.6f, 4.9f, 2.6f, glaze)); // bis hierher ist er in die Glasur getaucht
        if (Cooking.IsSealed(id) || id == ItemIds.SpawnCrockSealed)
        {
            int wax = Meals.TileOf(Meals.TileSeal);
            list.Add(new(-2.7f, 4.8f, -2.7f, 2.7f, 5.25f, 2.7f, wax));
            foreach (var (x, z, down) in ((float, float, float)[])[(-1.1f, 2.5f, 1.1f), (1.3f, 2.5f, 0.7f), (2.5f, -0.6f, 0.9f), (-2.5f, 0.8f, 1.2f), (0.4f, -2.5f, 0.8f)])
                list.Add(new(x - 0.3f, 4.9f - down, z - 0.3f, x + 0.3f, 4.95f, z + 0.3f, wax)); // Tropfen
        }
        if (Cooking.IsCrockMeal(id)) CrockLabel(list, 0, 2.1f, 2.5f, 0.8f, MealSurface(Cooking.MealOf(id)));
        else if (id == ItemIds.SpawnCrockSealed) CrockLabel(list, 0, 2.1f, 2.5f, 0.8f, Sf(ShroomTiles.Fuzz)); // Pilzbrut (Models.ShroomFarm.cs)
    }

    /// <summary>Vorratsgefäß: der Bauch aus dunklerem Ton, um den Hals eine Schnur, die den Deckel hält.</summary>
    private static void VesselWare(List<ModelBox> list, Ware ware)
    {
        var def = BlockRegistry.Get(BlockIds.Vessel);
        list.AddRange(ware.Body(raw: true, _ => def.TileSide, def.TileTop));
        list.Add(new(-4.35f, 12.15f, -4.35f, 4.35f, 12.85f, 4.35f, BlockRegistry.TileRope)); // um den Hals
    }

    // ---------------- Am Boden und auf dem Feuer ----------------

    /// <summary>Braucht ein solches Stück den ganzen Block? Auch gebrannt, wenn die Grube es noch nicht hergegeben hat.</summary>
    private static bool StandsAlone(ushort id) => FireRules.GroundLayout(id).Spots == 1 || RawWare(id) is > 0 and var raw && WareOf(raw).Wide > 9;

    /// <summary>
    /// Topf oder Tiegel auf der Feuerstelle: Er steht auf den Spitzen der Scheite, über der Glut auf den verkohlten Resten. In einem leeren Topf sieht man die Spitzen
    /// nicht, sein Grund liegt dann höher.
    /// </summary>
    private static void OnCampfire(List<ModelBox> list, ushort block, ItemStack it)
    {
        ushort id = it.Id;
        bool embers = block == BlockIds.CampfireEmbers;
        var pot = Clayware(id)!;
        if (!embers && FillingOf(id) is null && RawWare(id) != 0) Fill(pot, WareOf(RawWare(id)), VT(VesselForms.InsideFired), 3.4f);
        Place(list, Toned(pot, it), 8, embers ? 3 : 9, 8, 1);
    }

    // ---------------- In der Hand und im Gepäck ----------------

    /// <summary>Töpferware in der Hand: dasselbe Stück um die Blockmitte, Kleines anderthalbmal so groß, Großes auf die Breite eines Gegenstands gebracht.</summary>
    private static List<ModelBox>? WareInHand(ushort id)
    {
        if (RawWare(id) == 0 || Clayware(id) is not { } boxes) return null;
        var ware = WareOf(RawWare(id));
        float s = HandScale(ware.Wide, ware.Deep, ware.High);
        var list = new List<ModelBox>();
        Place(list, boxes, 8, 8 - ware.High * s / 2, 8, s);
        if (Cooking.IsMeal(id) && !Cooking.IsCrockMeal(id) && Cooking.MealOf(id) is not (MealKind.Jam or MealKind.Compote)) Steam(list, 8 + ware.High * s / 2); // Marmelade isst man kalt
        return list;
    }

    /// <summary>Oberkante des Bechers in der Hand (Pixel) und seines Inhalts.</summary>
    private const float HandCupTop = 8 + 2.5f * HandWare, HandCupFull = 8 + (CupFull - 2.5f) * HandWare;

    /// <summary>Töpferware als Block oder im Block: in voller Größe in der Mitte.</summary>
    /// <summary>Wo die Öllampe an der Wand (Richtung Norden) und unter der Decke sitzt (Pixel).</summary>
    private const float OilWallY = 5, OilWallZ = 3.5f, OilHungY = 7;

    /// <summary>Öllampe an der Wand auf einem Brettchen oder unter der Decke an zwei Schnüren.</summary>
    private static ModelBox[] OilMounted(ushort id)
    {
        var (mount, facing) = Lamps.OilPlacement(id);
        var list = new List<ModelBox>();
        var lamp = Clayware(BlockIds.OilLamp)!;
        if (mount == Mount.Ceiling)
        {
            Place(list, lamp, 8, OilHungY, 8, 1);
            foreach (float x in (float[])[5.2f, 10.4f]) list.Add(new(x, OilHungY + 2, 7.8f, x + 0.4f, 16, 8.2f, BlockRegistry.TileRope));
            return [.. list];
        }
        Place(list, lamp, 8, OilWallY, OilWallZ, 1);
        list.Add(new(5.5f, OilWallY - 1, 0, 10.5f, OilWallY, 6, BlockRegistry.TilePlanks)); // das Brettchen und seine Stütze
        list.Add(new(7.3f, OilWallY - 4, 0, 8.7f, OilWallY - 1, 1.2f, BlockRegistry.TilePlanks));
        return TurnBoxes(facing, list);
    }

    /// <summary>Die Flamme auf dem Docht der angebrachten Öllampe.</summary>
    public static FireSpot OilFlame(ushort id)
    {
        var (mount, facing) = Lamps.OilPlacement(id);
        var (x, z) = mount == Mount.Ceiling ? (8f, 8 + LampNose) : Anvils.Turn(facing, 8, OilWallZ + LampNose);
        return new FireSpot(FireLook.Flame, x, (mount == Mount.Ceiling ? OilHungY : OilWallY) + LampWick, z, 1.6f, 3, false);
    }

    private static List<ModelBox> WareInBlock(ushort id)
    {
        var list = new List<ModelBox>();
        Place(list, Clayware(id)!, 8, 0, 8, 1);
        return list;
    }

    private static float HandScale(int wide, int deep, int high) => MathF.Min(HandWare, 12f / System.Math.Max(wide, System.Math.Max(deep, high)));

    /// <summary>So viel größer hält man kleine Gefäße in der Hand.</summary>
    private const float HandWare = 1.6f;

    // ---------------- Gussform mit Metall ----------------

    /// <summary>
    /// Gebrannte Gussform am Boden (um die Mitte, Boden y = 0) und das Metall darin: heiß glüht es, erstarrt zeigt es seine Farbe. Aufbau der Einträge siehe
    /// <c>GameServer.CastShown</c>.
    /// </summary>
    private static List<ModelBox> MoldContents(IReadOnlyList<ItemStack> items)
    {
        ushort mold = items[0].Id;
        List<ModelBox> list = [.. Toned(Clayware(mold)!, items[0])];
        if (items.Count < 2 || Casting.MetalOf(Metals.MoldOf(mold)!.Value, items[1].Id) is not { } metal) return list;
        var ware = WareOf(RawWare(mold));
        list.RemoveAll(b => b.Tile == WareTiles.Clay(VT(VesselForms.InsideFired), (int)Clays.HueOf(items[0])));
        int glow = Heat.GlowStep(Heat.Of(items[1]));
        Fill(list, ware, glow > 0 ? GlowTile(glow) : MetalFace(metal), 1 + items[1].Count * (ware.High - 1.15f) / Casting.FullForm);
        return list;
    }

    /// <summary>Wie das erstarrte Metall aussieht.</summary>
    private static int MetalFace(MfMetal m) => m switch
    {
        MfMetal.Tin => MfTile(MaterialFormParts.TinSurface),
        MfMetal.CastIron => MfTile(MaterialFormParts.CastIron),
        MfMetal.Gold => GT(Glazing.TileGold),
        MfMetal.Glass => GT(Glazing.TileRim),
        MfMetal.Stainless => St(Stainless.TileIngot),
        MfMetal.Lead => Gt(WeaponBench.TileLead),
        MfMetal.Brass => Mt(MachineTools.TileBrassIngot),
        _ when Content.OreMetals.IsIngotOnly(m) => Content.OreTiles.EdgeTileOf(m),
        _ => ToolMaterials.EdgeTile(m), // frisch gegossen ist es blank, und so hebt es sich vom Ton ab
    };

    // ---------------- Von Würfeln zu Kästen ----------------

    /// <summary>Oben offene Gefäße; ihr Rand ist gebrannt dünner. Gussformen und der Ofen behalten ihre Wände, sonst passte der Guss nicht mehr hinein.</summary>
    private static bool IsOpenVessel(ushort raw) =>
        raw is ItemIds.RawBowl or ItemIds.RawCookingPot or ItemIds.RawCrucible or ItemIds.RawCup or ItemIds.RawFlowerPot or ItemIds.RawFlowerBowl;

    private static Ware BuildWare(WorkRecipe r)
    {
        var (wide, deep, high, cells) = Workpieces.Single(r);
        bool At(int x, int y, int l) => (uint)x < wide && (uint)y < deep && (uint)l < high && cells[(l * deep + y) * wide + x];
        // Hohl ist, was in seiner Schicht ringsum von Wand umgeben ist
        var hollow = new bool[cells.Length];
        for (int l = 0; l < high; l++)
        {
            var outside = new bool[(wide + 2) * (deep + 2)];
            var open = new Stack<(int X, int Y)>([(-1, -1)]);
            while (open.TryPop(out var c))
            {
                if (c.X < -1 || c.Y < -1 || c.X > wide || c.Y > deep || At(c.X, c.Y, l)) continue;
                ref bool seen = ref outside[(c.Y + 1) * (wide + 2) + c.X + 1];
                if (seen) continue;
                seen = true;
                open.Push((c.X - 1, c.Y));
                open.Push((c.X + 1, c.Y));
                open.Push((c.X, c.Y - 1));
                open.Push((c.X, c.Y + 1));
            }
            for (int y = 0; y < deep; y++)
            for (int x = 0; x < wide; x++)
                hollow[(l * deep + y) * wide + x] = !At(x, y, l) && !outside[(y + 1) * (wide + 2) + x + 1];
        }
        var raw = Boxes(cells, wide, deep, high);
        var inner = Boxes(hollow, wide, deep, high);
        // Der dünnere Rand: nur bei Gefäßen, deren oberste Schichten ein rechteckiger Ring sind, und nur dort. Darunter stünde sonst ein Spalt offen
        var fired = raw;
        if (IsOpenVessel(r.Output.Id) && Rim(hollow, wide, deep, high) is var (x0, y0, x1, y1, from))
        {
            fired = [.. raw.Where(b => b.Tile < from).Select(b => b with { Y1 = MathF.Min(b.Y1, from) })];
            float hx = wide / 2f, hz = deep / 2f, t = FiredRim;
            int bx0 = Enumerable.Range(0, wide).First(x => At(x, y0, from)), bx1 = Enumerable.Range(0, wide).Last(x => At(x, y0, from)) + 1;
            int by0 = Enumerable.Range(0, deep).First(y => At(x0, y, from)), by1 = Enumerable.Range(0, deep).Last(y => At(x0, y, from)) + 1;
            float ix0 = x0 - hx - t, ix1 = x1 - hx + t, iz0 = y0 - hz - t, iz1 = y1 - hz + t;
            fired.Add(new(bx0 - hx, from, by0 - hz, bx1 - hx, high, iz0, from));
            fired.Add(new(bx0 - hx, from, iz1, bx1 - hx, high, by1 - hz, from));
            fired.Add(new(bx0 - hx, from, iz0, ix0, high, iz1, from));
            fired.Add(new(ix1, from, iz0, bx1 - hx, high, iz1, from));
            inner = [.. inner.Where(b => b.Y0 < from).Select(b => b with { Y1 = MathF.Min(b.Y1, from) }), new(ix0, from, iz0, ix1, high, iz1, from)];
        }
        // flache Gussformen: um die Vertiefung steht der hochgedrückte Rand des Abdrucks; wo schon viele Mulden stehen (Kugeln), bliebe zu viel Kleinteiliges
        if (high <= 2 && Metals.IsRawMold(r.Output.Id) && MoldLip(cells, wide, deep, high).ToList() is var lip && raw.Count + lip.Count <= 70)
            raw = fired = [.. raw, .. lip];
        return new Ware { Wide = wide, Deep = deep, High = high, Raw = raw, Fired = fired, Hollow = inner };
    }

    /// <summary>
    /// Der Rand auf der Wand rings um die Vertiefung: an jeder Kante eines Wandfelds zur Vertiefung ein Streifen, an einspringenden Ecken ein
    /// Würfelchen. Die Feldmitte bleibt so hoch wie die Vorlage, und keine zwei Teile liegen aufeinander (sonst flimmern sie).
    /// </summary>
    private static IEnumerable<ModelBox> MoldLip(bool[] cells, int wide, int deep, int high)
    {
        int Filled(int x, int y)
        {
            if ((uint)x >= wide || (uint)y >= deep) return 0;
            int top = 0;
            for (int l = 0; l < high; l++) if (cells[(l * deep + y) * wide + x]) top = l + 1;
            return top;
        }
        bool Wall(int x, int y) => Filled(x, y) == high;
        bool Hole(int x, int y) => Filled(x, y) is > 0 and var f && f < high;
        float hx = wide / 2f, hz = deep / 2f;
        // breit und hoch genug, dass man ihn auch in der Hand sieht (0,42 Pixel), aber schmaler als ein halbes Feld
        float thick = System.MathF.Min(0.49f, 0.42f / HandScale(wide, deep, high));
        ModelBox Piece(float x0, float z0, float x1, float z1) => new(x0 - hx, high, z0 - hz, x1 - hx, high + thick, z1 - hz, high - 1);

        for (int y = 0; y < deep; y++)
        for (int side = -1; side <= 1; side += 2) // Streifen längs X, zusammenhängend: die Vertiefung liegt nördlich (−1) oder südlich (+1)
        for (int x = 0; x < wide; x++)
        {
            if (!(Wall(x, y) && Hole(x, y + side))) continue;
            int start = x;
            while (Wall(x + 1, y) && Hole(x + 1, y + side)) x++;
            float z = side < 0 ? y : y + 1 - thick;
            yield return Piece(start, z, x + 1, z + thick);
        }
        for (int y = 0; y < deep; y++)
        for (int x = 0; x < wide; x++)
        {
            if (!Wall(x, y)) continue;
            bool north = Hole(x, y - 1), south = Hole(x, y + 1);
            foreach (int side in (int[])[-1, 1]) // Streifen längs Z: um die Streifen längs X gekürzt
            {
                float from = north ? y + thick : y, to = south ? y + 1 - thick : y + 1;
                if (Hole(x + side, y) && to - from >= thick) yield return Piece(side < 0 ? x : x + 1 - thick, from, side < 0 ? x + thick : x + 1, to);
                foreach (int up in (int[])[-1, 1]) // nur übereck an der Vertiefung: ein Würfelchen schließt den Rand
                    if (Hole(x + side, y + up) && Wall(x + side, y) && Wall(x, y + up))
                        yield return Piece(side < 0 ? x : x + 1 - thick, up < 0 ? y : y + 1 - thick, side < 0 ? x + thick : x + 1, up < 0 ? y + thick : y + 1);
            }
        }
    }

    /// <summary>Die Öffnung oben: ein Rechteck, das von der Schicht <c>From</c> bis oben gleich bleibt; null, wenn das Stück oben zu ist oder eine andere Öffnung hat.</summary>
    private static (int X0, int Y0, int X1, int Y1, int From)? Rim(bool[] hollow, int wide, int deep, int high)
    {
        (int X0, int Y0, int X1, int Y1)? Opening(int l)
        {
            int x0 = 99, y0 = 99, x1 = -1, y1 = -1, n = 0;
            for (int y = 0; y < deep; y++)
            for (int x = 0; x < wide; x++)
                if (hollow[(l * deep + y) * wide + x])
                    (x0, y0, x1, y1, n) = (System.Math.Min(x0, x), System.Math.Min(y0, y), System.Math.Max(x1, x + 1), System.Math.Max(y1, y + 1), n + 1);
            return n > 0 && n == (x1 - x0) * (y1 - y0) ? (x0, y0, x1, y1) : null;
        }
        if (Opening(high - 1) is not { } top) return null;
        int from = high - 1;
        while (from > 0 && Opening(from - 1) == top) from--;
        return (top.X0, top.Y0, top.X1, top.Y1, from);
    }

    /// <summary>
    /// Die gesetzten Würfel zu möglichst wenigen Kästen zusammengefasst, um die Mitte, Boden y = 0. <see cref="ModelBox.Tile"/> ist die unterste Schicht. Seiten, die ganz
    /// an anderen Würfeln liegen, werden nicht gezeichnet.
    /// </summary>
    internal static List<ModelBox> Boxes(bool[] cells, int wide, int deep, int high)
    {
        var list = new List<ModelBox>();
        var done = new bool[cells.Length];
        int I(int x, int y, int l) => (l * deep + y) * wide + x;
        bool Whole(int x0, int y0, int l0, int x1, int y1, int l1, bool fresh)
        {
            if (x0 < 0 || y0 < 0 || l0 < 0 || x1 > wide || y1 > deep || l1 > high) return false;
            for (int l = l0; l < l1; l++)
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                if (!cells[I(x, y, l)] || fresh && done[I(x, y, l)]) return false;
            return true;
        }
        // Übereinander nur, was in gleichen Schichten steht: So beginnt ein Deckel oder ein Hals immer mit eigenen Kästen und kann eine eigene Kachel haben
        bool Same(int a, int b) => b < high && cells.AsSpan(a * deep * wide, deep * wide).SequenceEqual(cells.AsSpan(b * deep * wide, deep * wide));
        for (int l = 0; l < high; l++)
        for (int y = 0; y < deep; y++)
        for (int x = 0; x < wide; x++)
        {
            if (!cells[I(x, y, l)] || done[I(x, y, l)]) continue;
            int x1 = x + 1, y1 = y + 1, l1 = l + 1;
            while (Whole(x1, y, l, x1 + 1, y1, l1, true)) x1++;
            while (Whole(x, y1, l, x1, y1 + 1, l1, true)) y1++;
            while (Same(l, l1)) l1++;
            for (int c = l; c < l1; c++)
            for (int b = y; b < y1; b++)
            for (int a = x; a < x1; a++)
                done[I(a, b, c)] = true;
            int hide = (Whole(x, y, l1, x1, y1, l1 + 1, false) ? 1 : 0) | (Whole(x, y, l - 1, x1, y1, l, false) ? 2 : 0) | (Whole(x, y - 1, l, x1, y, l1, false) ? 4 : 0)
                | (Whole(x, y1, l, x1, y1 + 1, l1, false) ? 8 : 0) | (Whole(x - 1, y, l, x, y1, l1, false) ? 16 : 0) | (Whole(x1, y, l, x1 + 1, y1, l1, false) ? 32 : 0);
            float hx = wide / 2f, hz = deep / 2f;
            list.Add(new(x - hx, l, y - hz, x1 - hx, l1, y1 - hz, l, Hide: hide));
        }
        return list;
    }
}
