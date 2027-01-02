using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;
using P = Selfcraft.Core.Content.PantryIds;
using T = Selfcraft.Core.Content.PantryTiles;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Pantry (39): Kaffee, Kakao und Schokolade, Zucker und Bonbons, Essig. Kennungen in <see cref="PantryIds"/>, Zahlen in <see cref="PantryRules"/>, Wachstum in
/// <see cref="PantryPlants"/>, was ein Gerät zeigt in <see cref="PantryLook"/>. Texte und Lexikon: PantryPack.Texts.cs.
/// </summary>
public sealed partial class PantryPack : ContentPack
{
    public override ContentId Id => ContentId.Pantry;

    public override ushort FirstItem => P.FirstItem;
    public override ushort FirstBlock => P.First;
    public override int FirstRecipe => P.FirstRecipe;
    public override int FirstProbe => P.FirstProbe;
    public override int ItemSpan => P.EndItem - P.FirstItem;
    public override int BlockSpan => P.End - P.First;
    public override int RecipeSpan => P.RecipeCount;

    public override int TileCount => T.Count;
    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => TextureAtlas.PantryTexel(index, x, y);

    // ---------------- Gegenstände ----------------

    private static ItemDef Thing(ushort id, string key, string name, int tile, float food = 0, FoodGroup group = FoodGroup.Fruit) =>
        new(id, key, name, T.Tile(tile), food > 0 ? new FoodInfo(food, group) : null);

    public override IEnumerable<ItemDef> Items() =>
    [
        Thing(P.Cherries, "coffee_cherries", "Kaffeekirschen", T.CherryRed),
        Thing(P.WashedBeans, "washed_coffee_beans", "Gewaschene Kaffeebohnen", T.WetBeans),
        Thing(P.GreenCoffee, "green_coffee", "Rohkaffee", T.Beans),
        Thing(P.RoastLight, "coffee_light_roast", "Helle Kaffeebohnen", T.Beans + 1),
        Thing(P.RoastMedium, "coffee_medium_roast", "Braune Kaffeebohnen", T.Beans + 2),
        Thing(P.RoastDark, "coffee_dark_roast", "Dunkle Kaffeebohnen", T.Beans + 3),
        Thing(P.Burnt, "burnt_beans", "Verbrannte Bohnen", T.Beans + 4),
        Thing(P.GroundLight, "ground_coffee_light", "Helles Kaffeepulver", T.Powder),
        Thing(P.GroundMedium, "ground_coffee_medium", "Kaffeepulver", T.Powder + 1),
        Thing(P.GroundDark, "ground_coffee_dark", "Dunkles Kaffeepulver", T.Powder + 2),
        Thing(P.Grounds, "coffee_grounds", "Kaffeesatz", T.Powder + 2),
        .. PantryRules.Cups.Select(c => new ItemDef(c.Id, c.Key, c.Name, T.Tile(c.Id == P.CupMilk ? T.MilkCoffee : c.Id == P.CupChocolate ? T.Drink : T.Coffee), new FoodInfo(c.Satiety, c.Group))),
        Thing(P.Pod, "cocoa_pod", "Kakaofrucht", T.PodRipe),
        Thing(P.Fermented, "fermented_cocoa", "Vergorene Kakaobohnen", T.CocoaRaw),
        Thing(P.CocoaBeans, "cocoa_beans", "Kakaobohnen", T.CocoaRaw),
        Thing(P.RoastedCocoa, "roasted_cocoa", "Geröstete Kakaobohnen", T.CocoaRoast),
        Thing(P.CocoaMass, "cocoa_mass", "Kakaomasse", T.Dark),
        Thing(P.BarDark, "dark_chocolate", "Zartbitterschokolade", T.Dark, 200, FoodGroup.Fruit),
        Thing(P.BarMilk, "milk_chocolate", "Vollmilchschokolade", T.MilkChoc, 230, FoodGroup.Dairy),
        Thing(P.PralineNut, "nut_praline", "Nusspraline", T.MilkChoc, 110, FoodGroup.Protein),
        Thing(P.PralineFruit, "fruit_praline", "Fruchtpraline", T.Dark, 100, FoodGroup.Fruit),
        Thing(P.PralineCaramel, "caramel_praline", "Karamellpraline", T.MilkChoc, 120, FoodGroup.Dairy),
        Thing(P.PralinePlain, "plain_praline", "Schokopraline", T.Dark, 90, FoodGroup.Fruit),
        Thing(P.MoltenDark, "melted_dark_chocolate", "Geschmolzene Zartbitterschokolade", T.Dark, 100, FoodGroup.Fruit),
        Thing(P.MoltenMilk, "melted_milk_chocolate", "Geschmolzene Vollmilchschokolade", T.MilkChoc, 110, FoodGroup.Dairy),
        Thing(P.CaneStalk, "sugar_cane_stalk", "Zuckerrohr", T.CaneStem, PantryRules.CaneSatiety, FoodGroup.Fruit),
        Thing(P.SugarBeet, "sugar_beet", "Zuckerrübe", T.BeetRoot, 80, FoodGroup.Vegetable),
        Thing(P.BeetSeeds, "sugar_beet_seeds", "Zuckerrübensamen", T.BeetRoot),
        Thing(P.BucketSap, "bucket_sugar_juice", "Eimer mit Zuckersaft", T.Sap),
        Thing(P.SapLiquid, "sugar_juice_liquid", "Zuckersaft (Liter)", T.Sap),
        Thing(P.BucketSyrup, "bucket_sugar_syrup", "Eimer mit Zuckersirup", T.Syrup),
        Thing(P.SyrupLiquid, "sugar_syrup_liquid", "Zuckersirup (Liter)", T.Syrup),
        Thing(P.Sugar, "sugar", "Zucker", T.Sugar),
        Thing(P.SugarLoaf, "sugar_loaf", "Zuckerhut", T.Loaf),
        Thing(P.BucketMolasses, "bucket_molasses", "Eimer mit Melasse", T.Molasses),
        Thing(P.MolassesLiquid, "molasses_liquid", "Melasse (Liter)", T.Molasses),
        Thing(P.Caramels, "caramel_candy", "Karamellbonbons", T.Amber, 50, FoodGroup.Dairy),
        Thing(P.HerbCandy, "herb_candy", "Kräuterbonbons", T.HerbSweet, 40, FoodGroup.Vegetable),
        Thing(P.FruitCandy, "fruit_candy", "Fruchtbonbons", T.RedSweet, 45, FoodGroup.Fruit),
        Thing(P.CandiedFruit, "candied_fruit", "Kandierte Früchte", T.RedSweet, 130, FoodGroup.Fruit),
        Thing(P.BucketVinegar, "bucket_vinegar", "Eimer mit Essig", T.Vinegar),
        Thing(P.VinegarLiquid, "vinegar_liquid", "Essig (Liter)", T.Vinegar),
        Thing(P.VinegarPickles, "vinegar_pickles", "Essiggemüse", T.Vinegar, 130, FoodGroup.Vegetable),
        Thing(P.Salad, "salad", "Salat", T.BeetLeaf, 260, FoodGroup.Vegetable),
    ];

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => P.IsItem(id) ? Models.PantryThing(id) : null;

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.PantryBlock(id);

    // ---------------- Blöcke ----------------

    private static string State(int n) => n == 0 ? "" : $"_{n}";

    private static (byte, byte, byte, byte, byte, byte) Turned(int facing, int x0, int y0, int z0, int x1, int y1, int z1)
    {
        var (ax, az, bx, bz) = Anvils.TurnRect(facing, x0, z0, x1, z1);
        return ((byte)ax, (byte)y0, (byte)az, (byte)bx, (byte)y1, (byte)bz);
    }

    private static BlockDef Grows(int id, string key, string name, int tile, (byte, byte, byte, byte, byte, byte) box, float hardness = 0.1f, int drop = BlockIds.Air) =>
        new((ushort)id, key, name, RenderKind.Model, false, hardness, (ushort)drop, T.Tile(tile), T.Tile(tile), T.Tile(tile)) { Material = BlockMaterial.Plant, Box = box, NeedsSupport = true };

    public override IEnumerable<BlockDef> Blocks()
    {
        (int H, int In)[] coffee = [(4, 6), (11, 3), (16, 1), (16, 1), (16, 1), (16, 1)];
        for (int n = 0; n < P.CoffeeStages; n++)
            yield return Grows(P.Coffee + n, $"coffee_bush{State(n)}", n == 0 ? "Kaffeekeimling" : n == P.CoffeeStages - 1 ? "Kaffeestrauch (reif)" : "Kaffeestrauch", n == P.CoffeeStages - 1 ? T.CherryRed : T.CoffeeLeaf,
                ((byte)coffee[n].In, 0, (byte)coffee[n].In, (byte)(16 - coffee[n].In), (byte)coffee[n].H, (byte)(16 - coffee[n].In)), n == 0 ? 0.05f : 0.5f);
        string[] cane = ["Zuckerrohrschoss", "Junges Zuckerrohr", "Zuckerrohr", "Zuckerrohr", "Zuckerrohr (reif)", "Zuckerrohrstoppel"];
        for (int n = 0; n < P.CaneForms; n++)
            yield return Grows(P.Cane + n, $"sugar_cane{State(n)}", cane[n], T.CaneStem, (2, 0, 2, 14, (byte)(n == 0 ? 7 : n == P.CaneForms - 1 ? 5 : 16), 14), n is 2 or 3 or 4 ? 0.3f : 0.05f);
        string[] cocoa = ["Kakaokeimling", "Kakaosetzling"];
        for (int n = 0; n < 2; n++)
            yield return Grows(P.Cocoa + n, $"cocoa_sapling{State(n)}", cocoa[n], T.CocoaLeaf, (4, 0, 4, 12, (byte)(n == 0 ? 7 : 15), 12));
        for (int n = 2; n < P.CocoaForms - 1; n++)
            yield return new((ushort)(P.Cocoa + n), $"cocoa_trunk{State(n - 2)}", n == 5 ? "Kakaobaum (reif)" : "Kakaobaum", RenderKind.Model, false, 1.2f, BlockIds.Air, T.Tile(T.Bark), T.Tile(T.Bark), T.Tile(T.Bark))
                { Material = BlockMaterial.Wood, Box = n == 5 ? ((byte)3, (byte)0, (byte)3, (byte)13, (byte)16, (byte)13) : ((byte)5, (byte)0, (byte)5, (byte)11, (byte)16, (byte)11) }; // reif reichen die Schoten weiter
        yield return new(P.CocoaLeaves, "cocoa_leaves", "Kakaolaub", RenderKind.Opaque, true, 0.3f, BlockIds.Air, T.Tile(T.Foliage), T.Tile(T.Foliage), T.Tile(T.Foliage))
            { LightOpacity = BlockDef.LeafOpacity, Material = BlockMaterial.Leaves };
        int[] beet = [3, 6, 9, 12, 14, 15];
        for (int n = 0; n < P.BeetStages; n++)
            yield return Grows(P.Beet + n, $"sugar_beet_plant_{n}", n == P.BeetStages - 1 ? "Zuckerrübe (reif)" : "Zuckerrübe", T.BeetLeaf, (2, 0, 2, 14, (byte)beet[n], 14), 0.05f);

        foreach (var (gear, key, hard, tile, box, material) in ((PantryGear, string, float, int, (int, int, int, int, int, int), BlockMaterial)[])
                 [
                     (PantryGear.Kettle, "kettle", 0.3f, T.Copper, (3, 0, 3, 15, 12, 13), BlockMaterial.None),
                     (PantryGear.RoastPan, "roasting_pan", 0.3f, T.Steel, (1, 0, 1, 16, 4, 15), BlockMaterial.None),
                     (PantryGear.Drum, "roasting_drum", 1, T.Steel, (0, 0, 1, 16, 14, 15), BlockMaterial.None),
                     (PantryGear.DrumLit, "roasting_drum_lit", 1, T.Steel, (0, 0, 1, 16, 14, 15), BlockMaterial.None),
                     (PantryGear.Jug, "filter_jug", 0.2f, T.Filter, (2, 0, 4, 12, 12, 12), BlockMaterial.None),
                     (PantryGear.Moka, "moka_pot", 0.2f, T.Steel, (2, 0, 4, 12, 13, 12), BlockMaterial.None),
                     (PantryGear.Brewer, "coffee_maker", 0.5f, T.Shell, (3, 0, 2, 13, 15, 14), BlockMaterial.None),
                     (PantryGear.BrewerOn, "coffee_maker_on", 0.5f, T.Shell, (3, 0, 2, 13, 15, 14), BlockMaterial.None),
                     (PantryGear.FermentBox, "ferment_box", 0.8f, T.CocoaLeaf, (1, 0, 1, 15, 12, 15), BlockMaterial.Wood),
                     (PantryGear.Cauldron, "copper_cauldron", 0.6f, T.Copper, (1, 0, 1, 15, 8, 15), BlockMaterial.None),
                     (PantryGear.BarMold, "chocolate_mold", 0.2f, T.Tin, (1, 0, 2, 15, 2, 14), BlockMaterial.None),
                     (PantryGear.BarMoldFull, "chocolate_mold_full", 0.2f, T.Tin, (1, 0, 2, 15, 2, 14), BlockMaterial.None),
                     (PantryGear.PralineMold, "praline_mold", 0.2f, T.Tin, (2, 0, 3, 14, 3, 13), BlockMaterial.None),
                     (PantryGear.PralineMoldFull, "praline_mold_full", 0.2f, T.Tin, (2, 0, 3, 14, 3, 13), BlockMaterial.None),
                     (PantryGear.LoafMold, "sugar_loaf_mold", 0.4f, T.Glaze, (3, 0, 3, 13, 14, 13), BlockMaterial.None),
                     (PantryGear.LoafMoldFull, "sugar_loaf_mold_full", 0.4f, T.Glaze, (3, 0, 3, 13, 14, 13), BlockMaterial.None),
                     (PantryGear.VinegarCrock, "vinegar_crock", 0.5f, T.Glaze, (1, 0, 1, 15, 12, 15), BlockMaterial.None),
                 ])
            for (int f = 0; f < 4; f++)
                yield return new(P.Make(gear, f), key + State(f), GearNames[(int)gear], P.IsCooker(P.Make(gear)) ? RenderKind.Pipe : RenderKind.Model, false, hard,
                    P.IsFullMold(P.Make(gear)) ? BlockIds.Air : P.ItemOf(P.Make(gear)), T.Tile(tile), T.Tile(tile), T.Tile(tile))
                {
                    Material = material, Interactable = true, Box = Turned(f, box.Item1, box.Item2, box.Item3, box.Item4, box.Item5, box.Item6), LightEmission = gear == PantryGear.DrumLit ? (byte)8 : (byte)0,
                };
    }

    // ---------------- Stapel ----------------

    private static ushort[] Gears(params PantryGear[] gears) => [.. gears.Select(g => P.Make(g))];

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (1, [P.BucketSap, P.BucketSyrup, P.BucketMolasses, P.BucketVinegar, P.Salad,
            .. Gears(PantryGear.Kettle, PantryGear.Jug, PantryGear.Moka, PantryGear.BarMoldFull, PantryGear.PralineMoldFull, PantryGear.LoafMoldFull)]), // ihr Inhalt steht im Stapel
        (4, Gears(PantryGear.RoastPan, PantryGear.Drum, PantryGear.Brewer, PantryGear.FermentBox, PantryGear.Cauldron, PantryGear.VinegarCrock)),
        (8, [.. Gears(PantryGear.BarMold, PantryGear.PralineMold, PantryGear.LoafMold), .. PantryRules.Cups.Select(c => c.Id), P.Pod]),
        (16, [P.SugarLoaf]),
        (32, [P.CaneStalk, P.BarDark, P.BarMilk, P.MoltenDark, P.MoltenMilk, P.VinegarPickles]),
    ];

    public override IEnumerable<ushort> WholeStacks() =>
    [
        P.Cherries, P.WashedBeans, P.GreenCoffee, P.RoastLight, P.RoastMedium, P.RoastDark, P.Burnt, P.GroundLight, P.GroundMedium, P.GroundDark, P.Grounds, P.Fermented, P.CocoaBeans, P.RoastedCocoa, P.CocoaMass,
        P.PralineNut, P.PralineFruit, P.PralineCaramel, P.PralinePlain, P.SugarBeet, P.BeetSeeds, P.Sugar, P.Caramels, P.HerbCandy, P.FruitCandy, P.CandiedFruit,
    ];

    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => PantryRules.Perish(id);

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        int no = FirstRecipe;
        Recipe R(ushort output, int count, string shape, ushort[] inputs, ToolKind tool = ToolKind.None, int[]? amounts = null) => new(no++, new ItemStack(output, count), inputs, tool) { Shape = shape, Amounts = amounts };
        Recipe Mixed(ushort output, int count, ushort[] inputs, ToolKind tool = ToolKind.None, int[]? amounts = null) => new(no++, new ItemStack(output, count), inputs, tool) { Amounts = amounts };
        ushort copper = ItemIds.CopperPlate, iron = ItemIds.IronPlate, steel = ItemIds.SteelPlate, sheet = ItemIds.StainlessSheet, glass = ItemIds.Glass, tin = Metals.Ingot(Metal.Tin), board = Grid.AnyBoard;

        // Geräte
        yield return R(P.Kettle, 1, "_#_/#T#/###", [ItemIds.Stick, copper, copper, copper, copper, copper], ToolKind.Hammer);
        yield return R(P.Cauldron, 1, "#T#/#_#/_#_", [copper, copper, copper, copper, copper], ToolKind.Hammer);
        yield return R(P.RoastPan, 1, "T_#/##_", [ItemIds.Stick, iron, iron], ToolKind.Hammer);
        yield return R(P.Drum, 1, "T#_/###/###", [board, iron, iron, iron, iron, Grid.AnyGear, iron], ToolKind.Hammer);
        yield return R(P.Jug, 1, "_#_/###/_#_", [ItemIds.Linen, glass, copper, glass, glass]);
        yield return R(P.Moka, 1, "T#_/_##/_#_", [steel, steel, board, steel], ToolKind.Hammer);
        yield return R(P.Brewer, 1, "###/###/###", [sheet, ItemIds.CopperWire, sheet, glass, ItemIds.Coil, EpochIds.Rubber, sheet, ItemIds.CopperWire, sheet]);
        yield return R(P.FermentBox, 1, "#_#/#_#/###", [board, board, board, board, board, Grid.AnyNails, board]);
        yield return R(P.BarMold, 2, "T#/##", [tin, iron, iron], ToolKind.Hammer);
        yield return R(P.PralineMold, 2, "T_#/##_", [tin, iron, iron], ToolKind.Chisel);
        yield return R(P.LoafMold, 1, "T#/_#", [Decor.FlowerPot, ItemIds.Bowl], ToolKind.Chisel);
        yield return R(P.VinegarCrock, 1, "#_/##", [Grid.AnyLinen, ItemIds.Crock, ItemIds.Cordage]);

        // Küche
        no = FirstRecipe + 30;
        yield return R(P.Sugar, PantryRules.SugarPerLoaf - 2, "T/#", [P.SugarLoaf], ToolKind.Hammer); // ohne Mühle zerschlagen, etwas geht verloren
        yield return Mixed(P.CupMilk, 1, [P.CupMild, ItemIds.BucketMilk]);
        yield return Mixed(P.CupMilk, 1, [P.CupCoffee, ItemIds.BucketMilk]);
        yield return Mixed(P.CupMilk, 1, [P.CupStrong, ItemIds.BucketMilk]);
        yield return Mixed(P.CupMilk, 1, [P.CupEspresso, ItemIds.BucketMilk]);
        foreach (ushort leaf in (ushort[])[ItemIds.Cabbage, ItemIds.Fennel])
        foreach (ushort root in (ushort[])[ItemIds.Carrot, ItemIds.Onion, ItemIds.Turnip])
            yield return Mixed(P.Salad, 1, [leaf, root, ItemIds.Bowl, P.BucketVinegar], ToolKind.Knife);

        // Eis mit Zucker statt Honig, alle Sorten mit Obst
        no = FirstRecipe + 50;
        for (int i = 0; i < IceCream.SortCount; i++)
            if (IceCream.Sorts[i] is { Fruit: not 0 } s)
                yield return R((ushort)(ItemIds.IceMix0 + i), 1, "##/##", [s.Fruit, P.Sugar, ItemIds.BucketMilk, ItemIds.Bowl], amounts: [s.FruitCount, s.Combs, 1, 1]);
    }

    /// <summary>Gerätenamen in der Reihenfolge von <see cref="PantryGear"/>; als Ort eines Vorgangs sagen sie auch, welcher Block es ist (<see cref="StationOf"/>).</summary>
    private static readonly string[] GearNames =
        ["Wasserkessel", "Röstpfanne", "Rösttrommel", "Brennende Rösttrommel", "Filterkanne", "Espressokocher", "Kaffeemaschine", "Kaffeemaschine (an)", "Gärkiste", "Kupferkessel", "Tafelform", "Gefüllte Tafelform",
            "Pralinenform", "Gefüllte Pralinenform", "Zuckerhutform", "Gefüllte Zuckerhutform", "Essigtopf"];

    internal static ushort StationOf(ProcessRecipe p) => P.Make((PantryGear)System.Math.Max(0, Array.IndexOf(GearNames, p.Place)));

    public override IEnumerable<ProcessRecipe> Processes()
    {
        const ContainerKind k = P.Kind;
        static ProcessRecipe In(PantryGear gear, string deed, ushort from, ushort to, int n, int count, string note, ushort needs = 0) =>
            new(k, from, to, n, count, needs, note, Place: GearNames[(int)gear], Deed: deed);
        string[] until = [.. PantryRules.PanRoast.Select(x => $"{x:0}")], slow = [.. PantryRules.DrumRoast.Select(x => $"{x:0}")];
        ushort[] roast = [P.RoastLight, P.RoastMedium, P.RoastDark];
        for (int i = 0; i < 3; i++)
            yield return In(PantryGear.RoastPan, "rösten", P.GreenCoffee, roast[i], 1, 1, $"Pfanne: nach {until[i]} bis {until[i + 1]} Sekunden auf dem Feuer. Trommel: nach {slow[i]} bis {slow[i + 1]} Sekunden drehen.");
        yield return In(PantryGear.RoastPan, "rösten", P.CocoaBeans, P.RoastedCocoa, 1, 1, $"Pfanne: nach {until[0]} bis {until[3]} Sekunden auf dem Feuer. Trommel: nach {slow[0]} bis {slow[3]} Sekunden drehen.");
        yield return In(PantryGear.Jug, "brühen", P.GroundLight, P.CupMild, 1, 1, "Ein Liter heißes Wasser aus dem Wasserkessel je Becher. Ebenso in der Kaffeemaschine.", ItemIds.Cup);
        yield return In(PantryGear.Jug, "brühen", P.GroundMedium, P.CupCoffee, 1, 1, "Ein Liter heißes Wasser aus dem Wasserkessel je Becher. Ebenso in der Kaffeemaschine.", ItemIds.Cup);
        yield return In(PantryGear.Jug, "brühen", P.GroundDark, P.CupStrong, 1, 1, "Ein Liter heißes Wasser aus dem Wasserkessel je Becher. Ebenso in der Kaffeemaschine.", ItemIds.Cup);
        yield return In(PantryGear.Jug, "ausklopfen", P.GroundMedium, P.Grounds, 1, 1, "Bleibt nach dem Brühen im Sieb.");
        yield return In(PantryGear.Moka, "brühen", P.GroundMedium, P.CupEspresso, 1, 1, "Jede Röstung geht. Ein Liter Wasser je Becher, auf Feuer oder Herd.", ItemIds.Cup);
        yield return In(PantryGear.FermentBox, "vergären", P.Pod, P.Fermented, 1, PantryRules.BeansPerPod, $"{PantryRules.FermentHours:0} Spielstunden über {PantryRules.FermentCold:0} °C. Wenden beschleunigt es.");
        yield return In(PantryGear.Cauldron, "rühren", P.CocoaMass, P.BarDark, PantryRules.MassPerPortion, PantryRules.BarsPerPortion, "Mit einem Zucker auf dem Feuer rühren, in die Tafelform gießen und kühl stellen.", P.BarMold);
        yield return In(PantryGear.Cauldron, "rühren", P.CocoaMass, P.BarMilk, PantryRules.MassPerPortion, PantryRules.BarsPerPortion, "Mit einem Zucker und einem Liter Milch rühren, in die Tafelform gießen und kühl stellen.", P.BarMold);
        foreach (var (praline, with) in ((ushort, string)[])[(P.PralinePlain, "ohne Füllung"), (P.PralineNut, "Erdnuss oder Walnuss eindrücken"), (P.PralineFruit, "Obst eindrücken"), (P.PralineCaramel, "ein Karamellbonbon eindrücken")])
            yield return In(PantryGear.Cauldron, "rühren", P.CocoaMass, praline, PantryRules.MassPerPortion, PantryRules.PralinesPerPortion, $"Wie Tafeln, aber in der Pralinenform: {with}.", P.PralineMold);
        yield return In(PantryGear.Cauldron, "rühren", P.CocoaMass, P.CupChocolate, 1, 1, "Je Becher eine Kakaomasse und ein Liter Milch, auf zwei Becher ein Zucker.", ItemIds.Cup);
        foreach (var (candy, part) in ((ushort, string)[])[(P.Caramels, "Butter"), (P.HerbCandy, "einem Kraut"), (P.FruitCandy, "Obst")])
            yield return In(PantryGear.Cauldron, "schmelzen", P.Sugar, candy, PantryRules.SugarPerCandy, PantryRules.CandiesPerPortion, $"Mit {part} schmelzen und in die Pralinenform gießen.", P.PralineMold);
        yield return In(PantryGear.Cauldron, "einkochen", P.BucketSap, P.BucketSyrup, 1, 1, $"Aus {PantryRules.SapPerBatch} Litern Saft werden {PantryRules.SyrupPerBatch} Liter Sirup.");
        yield return In(PantryGear.Cauldron, "einkochen", P.BucketSyrup, P.SugarLoaf, 1, 1, $"{PantryRules.SyrupPerBatch} Liter zu Zuckermasse kochen, in die Zuckerhutform gießen und {PantryRules.LoafHours:0} Spielstunden abtropfen lassen.", P.LoafMold);
        yield return In(PantryGear.LoafMold, "abtropfen", P.BucketSyrup, P.BucketMolasses, 1, 1, $"Je Zuckerhut {PantryRules.MolassesPerLoaf} Liter im Untersatz. Mit dem Eimer abgießen.", ItemIds.Bucket);
        foreach (var d in Drinks.All.Where(d => d.Bucket != 0 && PantryRules.Sours(d.Liquid)))
            yield return In(PantryGear.VinegarCrock, "säuern", d.Bucket, P.BucketVinegar, 1, 1, $"{PantryRules.VinegarHours:0} Spielstunden bei {PantryRules.VinegarWarm:0} °C. Mit Essigmutter doppelt so schnell.");
    }

    // ---------------- Server, Spielstand ----------------

    public override void Tick(GameServer server) => server.PantryTick();

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.PantryUse(player, pos, block, sneak);

    public override JsonNode? SaveWorld(GameServer server) => server.SavePantry();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadPantry(data);
}
