using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Content.Forage;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Forage (12): Käse, Insekten, Bambus. Baulisten: items.md 5.3–5.6. Wie in Vintage Story gibt es gewachsten Käse, Blauschimmel aus der kalten, dunklen
/// Höhle, Larven in morschen Stämmen, Termiten in Hügeln im warmen, trockenen Land und Schösslinge und Gerät aus Bambus. Ausführliches in Content/Forage/.
/// </summary>
public sealed class ForagePack : ContentPack
{
    public override ContentId Id => ContentId.Forage;

    public override int TileCount => ForageArt.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => ForageArt.Texel(index, x, y);

    // ---------------- Gegenstände und Blöcke ----------------

    public override IEnumerable<ItemDef> Items()
    {
        int t = FirstTile;
        yield return new(ForageIds.Grubs, "forage_grubs", "Larven", t + ForageArt.GrubsIcon, Food: new FoodInfo(60, FoodGroup.Protein));
        yield return new(ForageIds.Termites, "forage_termites", "Termiten", t + ForageArt.TermitesIcon, Food: new FoodInfo(60, FoodGroup.Protein));
        yield return new(ForageIds.BambooShootFood, "forage_bamboo_shoots", "Bambussprossen", t + ForageArt.ShootFoodIcon, Food: new FoodInfo(100, FoodGroup.Vegetable));
        yield return new(ForageIds.WaxedRawCheese, "forage_waxed_raw_cheese", "Gewachster Käselaib, roh", t + ForageArt.WaxedRawIcon);
        yield return new(ForageIds.WaxedCheese, "forage_waxed_cheese", "Gewachster Käselaib", t + ForageArt.WaxedIcon);
        yield return new(ForageIds.BlueCheese, "forage_blue_cheese", "Blauschimmelkäse", t + ForageArt.BlueIcon, Food: new FoodInfo(200, FoodGroup.Dairy));
        yield return new(ForageIds.Conehat, "forage_conehat", "Bambushut", t + ForageArt.ConehatIcon, Armor: new ArmorInfo(ArmorPiece.Helmet, 0, 100, Warmth: 1, Cooling: 8));
        yield return new(ForageIds.LargeConehat, "forage_large_conehat", "Großer Bambushut", t + ForageArt.LargeConehatIcon,
            Armor: new ArmorInfo(ArmorPiece.Helmet, 0, 100, Warmth: 1, Cooling: 8));
        yield return new(ForageIds.StinkDough, "forage_stink_dough", "Stinkköder aus Teig", t + ForageArt.StinkDoughIcon);
        yield return new(ForageIds.StinkMeat, "forage_stink_meat", "Stinkköder aus Fleisch", t + ForageArt.StinkMeatIcon);
        yield return new(ForageIds.StinkPoultry, "forage_stink_poultry", "Stinkköder aus Geflügel", t + ForageArt.StinkPoultryIcon);
        yield return new(ForageIds.StinkBushmeat, "forage_stink_bushmeat", "Stinkköder aus Raubtierfleisch", t + ForageArt.StinkBushmeatIcon);
        yield return new(ForageIds.StinkFish, "forage_stink_fish", "Stinkköder aus Fisch", t + ForageArt.StinkFishIcon);
    }

    public override IEnumerable<BlockDef> Blocks()
    {
        int t = FirstTile;
        yield return Shoot(ForageIds.ShootGreen, "forage_shoot_green", "Grüner Bambusschössling", t + ForageArt.ShootGreenSkin);
        yield return Shoot(ForageIds.ShootBrown, "forage_shoot_brown", "Brauner Bambusschössling", t + ForageArt.ShootBrownSkin);
        yield return Rotten(ForageIds.RottenLogX, "forage_rotten_log_x", "Morscher Stamm", (0, 0, 3, 16, 8, 13));
        yield return Rotten(ForageIds.RottenLogZ, "forage_rotten_log_z", "Morscher Stamm", (3, 0, 0, 13, 8, 16));
        yield return Rotten(ForageIds.RottenStump, "forage_rotten_stump", "Morscher Baumstumpf", (3, 0, 3, 13, 12, 13));
        foreach (bool sandy in new[] { false, true })
        foreach (bool harvested in new[] { false, true })
        foreach (bool large in new[] { false, true })
        {
            int tile = t + (sandy ? ForageArt.MoundSand : ForageArt.MoundRed);
            string name = harvested ? large ? "Großer ausgeräumter Termitenhügel" : "Ausgeräumter Termitenhügel"
                : large ? "Großer Termitenhügel" : "Termitenhügel";
            string key = $"forage_mound_{(sandy ? "sand" : "red")}_{(large ? "large" : "medium")}{(harvested ? "_harvested" : "")}";
            (byte, byte, byte, byte, byte, byte) box = large ? ((byte)1, (byte)0, (byte)1, (byte)15, (byte)(harvested ? 8 : 16), (byte)15)
                : ((byte)2, (byte)0, (byte)2, (byte)14, (byte)(harvested ? 6 : 11), (byte)14);
            yield return new BlockDef(ForageIds.Mound(sandy, large, harvested), key, name, RenderKind.Model, true, large ? 1.6f : 1f, BlockIds.Air, tile, tile, tile)
            { Material = BlockMaterial.Soil, NeedsSupport = true, Box = box, ItemTile = tile };
        }

        BlockDef Shoot(ushort id, string key, string name, int skin) =>
            new(id, key, name, RenderKind.Model, false, 0.15f, id, skin, skin, skin)
            { Material = BlockMaterial.Plant, NeedsSupport = true, Box = (5, 0, 5, 11, 11, 11), ItemTile = t + ForageArt.ShootIcon };

        BlockDef Rotten(ushort id, string key, string name, (byte, byte, byte, byte, byte, byte) box) =>
            new(id, key, name, RenderKind.Model, true, 1.2f, BlockIds.Air, t + ForageArt.RottenBark, t + ForageArt.RottenBark, t + ForageArt.RottenBark)
            { Material = BlockMaterial.Wood, NeedsSupport = true, Box = box, ItemTile = t + ForageArt.RottenBark };
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => ForageModels.Block(id, FirstTile);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => ForageModels.Item(id, FirstTile);

    // ---------------- Rezepte, Stapel, Haltbarkeit ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        ushort stake = ItemIds.BambooStakes, rope = ItemIds.Rope, stick = ItemIds.Stick;
        int no = FirstRecipe;
        // Schössling mit dem Messer zu Sprossen (Vintage Story: Messer und Schössling ergeben zwei)
        yield return new Recipe(no++, new ItemStack(ForageIds.BambooShootFood, 2), [ForageIds.ShootGreen], ToolKind.Knife);
        yield return new Recipe(no++, new ItemStack(ForageIds.BambooShootFood, 2), [ForageIds.ShootBrown], ToolKind.Knife);
        // Bambus statt Holz: Floß, Angelrute, Bogenrohling, Holzschild (Vintage Story: Bambusfloß, Angel, Recurve-Rohling, Flechtschild)
        yield return new Recipe(no++, new ItemStack(ItemIds.Raft, 1), [stake, rope, stake, stake, rope, stake, stake, rope, stake])
        { Shape = "###/###/###", Amounts = [3, 1, 3, 3, 1, 3, 3, 1, 3] };
        yield return new Recipe(no++, new ItemStack(ItemIds.StickRod, 1), [stake, stake, ItemIds.Cordage, stake, ItemIds.Bone])
        { Shape = "__#/_##/#_#", Amounts = [1, 1, 3, 1, 1] };
        yield return new Recipe(no++, new ItemStack(ItemIds.BowStave, 1), [stake, stake], ToolKind.Saw) { Shape = "T/#/#" };
        yield return new Recipe(no++, new ItemStack(Shields.Of(null, ShieldSize.Buckler), 1), [stick, stick, stick, stake, stake, stake, stick, stick, stick])
        { Shape = "###/###/###" };
        // Bambushüte (Vintage Story: ein Stab und ein Messer, groß drei Stäbe)
        yield return new Recipe(no++, new ItemStack(ForageIds.Conehat, 1), [stake], ToolKind.Knife);
        yield return new Recipe(no++, new ItemStack(ForageIds.LargeConehat, 1), [stake, stake, stake], ToolKind.Knife) { Shape = "###/_T_" };
        // Käse mit Wachs, und der reife Laib wird aufgeschnitten
        yield return new Recipe(no++, new ItemStack(ForageIds.WaxedRawCheese, 1), [ItemIds.CheeseYoung, ItemIds.Beeswax]) { Shape = "##", Amounts = [4, 1] };
        yield return new Recipe(no, new ItemStack(ItemIds.Cheese, 4), [ForageIds.WaxedCheese], ToolKind.Knife);
    }

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
        [(4, [ForageIds.WaxedRawCheese, ForageIds.WaxedCheese]), (16, [ForageIds.BlueCheese])];

    public override IEnumerable<ushort> WholeStacks() =>
    [
        ForageIds.StinkDough, ForageIds.StinkMeat, ForageIds.StinkPoultry, ForageIds.StinkBushmeat, ForageIds.StinkFish,
        ForageIds.Grubs, ForageIds.Termites, ForageIds.BambooShootFood, ForageIds.ShootGreen, ForageIds.ShootBrown,
        ForageIds.RottenLogX, ForageIds.RottenLogZ, ForageIds.RottenStump,
        .. Enumerable.Range(ForageIds.MoundFrom, ForageIds.MoundEnd - ForageIds.MoundFrom).Select(i => (ushort)i),
    ];

    public override (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => id switch
    {
        ForageIds.Grubs or ForageIds.Termites => (48, 18, 0.5),
        ForageIds.BambooShootFood => (96, 60, 0.55),
        ForageIds.WaxedCheese => (8640, 192, 0.5),
        ForageIds.BlueCheese => (5400, 192, 0.5),
        _ when StinkBait.Is(id) => (36, 24, 0.3), // Vintage Story (fishingbait)
        _ => null,
    };

    // ---------------- Texte ----------------

    /// <summary>Der reife Käse entsteht erst mit der Zeit: Sein Text sagt wie, nicht wo (ohne „Fundort“ davor).</summary>
    public override bool Explains(ushort id) => id is ForageIds.WaxedCheese or ForageIds.BlueCheese;

    public override string? Source(ushort id) => id switch
    {
        ForageIds.Grubs => "In morschen Stämmen und Baumstümpfen im Wald",
        ForageIds.Termites => "In Termitenhügeln im warmen, trockenen Land; ein großer Hügel gibt mehr",
        ForageIds.BambooShootFood => "Aus Bambusschösslingen, mit dem Messer geschnitten",
        ForageIds.ShootGreen or ForageIds.ShootBrown => "Wächst am Fuß von Bambushainen",
        ForageIds.WaxedRawCheese => "4 frische Käse, mit Bienenwachs überzogen; reift in einem Behälter im Keller 14 Tage",
        ForageIds.WaxedCheese => "Reift aus dem rohen gewachsten Laib im Keller; mit dem Messer zu 4 Käse schneiden",
        ForageIds.BlueCheese => "Frischer Käse reift 14 Tage in einem Behälter in einer dunklen, kalten, offenen Höhle",
        ForageIds.Conehat or ForageIds.LargeConehat => "Aus Bambusstangen mit dem Messer geflochten; hält den Regen fast ganz ab",
        ForageIds.RottenLogX or ForageIds.RottenLogZ or ForageIds.RottenStump => "Liegt im Wald; beim Abbauen kommen Larven heraus",
        ForageIds.StinkDough => $"Im Kochtopf: 1 l Wasser, 1 Fenchel oder Süßholz und 1 Teig je Portion ergeben {StinkBait.DoughYield} Köder",
        ForageIds.StinkMeat => $"Im Kochtopf: 1 l Wasser, 1 Fenchel oder Süßholz und 1 Fleisch (roh oder gebraten) je Portion ergeben {StinkBait.MeatYield} Köder",
        ForageIds.StinkPoultry => $"Im Kochtopf: 1 l Wasser, 1 Fenchel oder Süßholz und 1 Geflügel (roh oder gebraten) je Portion ergeben {StinkBait.PoultryYield} Köder",
        ForageIds.StinkBushmeat => $"Im Kochtopf: 1 l Wasser, 1 Fenchel oder Süßholz und 1 Raubtierfleisch (roh oder gebraten) je Portion ergeben {StinkBait.BushmeatYield} Köder",
        ForageIds.StinkFish => $"Im Kochtopf: 1 l Wasser, 1 Fenchel oder Süßholz und 1 Fischfilet (roh oder gebraten) je Portion ergeben {StinkBait.FishYield} Köder",
        _ when ForageIds.IsMound(id) => ForageIds.IsHarvested(id)
            ? "Ein ausgeräumter Hügel, er baut sich nach 108 Tagen wieder auf"
            : "Steht im warmen, trockenen Land; beim Abbauen kommen Termiten heraus",
        _ => null,
    };

    public override string? Uses(ushort id) => id switch
    {
        ItemIds.Fennel or ItemIds.Licorice => "Im Kochtopf mit Wasser und Teig, Fleisch oder Fisch zum Stinkköder",
        ItemIds.CheeseYoung => "Zu Blauschimmelkäse in einer dunklen, kalten, offenen Höhle, oder mit Bienenwachs zum gewachsten Laib",
        ItemIds.Beeswax => "Mit 4 frischen Käsen zum gewachsten Käselaib",
        ItemIds.BambooStakes => "Auch für Floß, Angelrute, Bogenrohling, Holzschild und Bambushüte",
        _ => null,
    };

    public override IEnumerable<ProcessRecipe> Processes()
    {
        (ushort Base, ushort Bait, int Yield)[] made =
        [
            (Breads.Doughs[0], ForageIds.StinkDough, StinkBait.DoughYield), (ItemIds.RawMeat, ForageIds.StinkMeat, StinkBait.MeatYield),
            (ItemIds.RawPoultry, ForageIds.StinkPoultry, StinkBait.PoultryYield), (ItemIds.RawBushmeat, ForageIds.StinkBushmeat, StinkBait.BushmeatYield),
            (ItemIds.RawFillet, ForageIds.StinkFish, StinkBait.FishYield),
        ];
        foreach (var (basis, bait, yield) in made)
            yield return new ProcessRecipe(ContainerKind.Campfire, basis, bait, 1, yield, ItemIds.CookingPot,
                $"Kochtopf ins Feld „Garen“ stellen, Grundstoff, ebenso viele Fenchel (oder Süßholz) und je Portion 1 l Wasser dazu. "
                + $"Kocht ab {Cooking.PotMinTemperature:0} °C, der Topf bleibt.", ItemIds.Fennel, 1);
    }

    public override IEnumerable<LexiconPage> Pages() =>
    [
        new LexiconPage("guide:kaese_insekten_bambus", Lexicon.Farm, "Käse, Insekten und Bambus",
            LexiconPart.Heading("Käse"),
            LexiconPart.Text("Frischer Käse reift in einem Behälter im Keller in 14 Tagen zu Käse. Wer ihn vorher mit Bienenwachs überzieht (4 Käse und "
                + "1 Wachs), bekommt einen gewachsten Laib, der doppelt so lange hält; das Messer schneidet ihn in 4 Käse. Ein alter Laib gibt dabei auch älteren Käse."),
            LexiconPart.Heading("Blauschimmel"),
            LexiconPart.Text("In einer offenen Höhle statt im Keller wird aus frischem Käse Blauschimmelkäse. Dazu braucht es drei Dinge:"),
            LexiconPart.List(
                "Der Behälter steht nicht in einem geschlossenen Raum, sondern in einem offenen Gang oder einer Höhle.",
                "Es ist dunkel: kaum Tageslicht. Lampen und Fackeln stören nicht.",
                "Es ist kalt, höchstens 8 °C. Im milden Land heißt das Winter, im kalten Norden das ganze Jahr."),
            LexiconPart.Heading("Larven und Termiten"),
            LexiconPart.Text("Morsche Stämme und Baumstümpfe liegen im Wald, darin stecken Larven. Termitenhügel stehen im warmen, trockenen Grasland. Beides "
                + "macht satt, verdirbt aber schon nach wenigen Tagen. Ein ausgeräumter Hügel baut sich in 108 Tagen wieder auf; unter 8 °C ruht "
                + "der Bau, bei Frost fängt er von vorn an."),
            LexiconPart.Heading("Stinkköder"),
            LexiconPart.Text($"Im Kochtopf mit 1 l Wasser, 1 Fenchel oder Süßholz und je Portion 1 Grundstoff: Teig und Fisch geben {StinkBait.DoughYield} Köder, "
                + $"Fleisch und Geflügel {StinkBait.MeatYield}, Raubtierfleisch {StinkBait.BushmeatYield}. Fische riechen ihn und nehmen ihn viel lieber als ihr Lieblingsfutter. "
                + "Aus Teig meiden ihn Hecht und Wels, der Thunfisch nimmt gar keinen. Er verdirbt nach wenigen Tagen."),
            LexiconPart.Heading("Bambus"),
            LexiconPart.Text("Neben Bambushainen wachsen Schösslinge; mit dem Messer geschnitten sind es Sprossen. Aus Bambusstangen werden Zäune, "
                + "Floß, Angelrute, Bogenrohling, Holzschild und Hüte, die den Regen abhalten."),
            LexiconPart.Show(ForageIds.BlueCheese, ForageIds.WaxedCheese, ForageIds.Grubs, ForageIds.Termites, ForageIds.StinkMeat, ForageIds.BambooShootFood, ForageIds.LargeConehat)),
    ];

    // ---------------- Server ----------------

    public override void Tick(GameServer server) => server.TickForage();

    public override JsonNode? SaveWorld(GameServer server) => server.SaveForage();

    public override void LoadWorld(GameServer server, JsonElement data) => server.LoadForage(data);
}
