using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Flora: Tropenpflanzen (Baumfarn, Hochfarn, Kroton, Rafflesie), Wüste (Saguaro, Silberkerze, Kuhschädel, Gerippe), Muscheln am Strand, wilde Ranken,
/// Papyrus und Gletschereis. Vorbild: Vintage Story. Nur Blöcke; die Saguarofrucht steht beim Obstgarten (Content/Orchard).
/// </summary>
public sealed partial class FloraPack : ContentPack
{
    public override ContentId Id => ContentId.Flora;

    public override int TileCount => FloraArt.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => FloraArt.Texel(index, x, y);

    private static readonly (string Key, string Name)[] Crotons =
    [
        ("crimson_brown", "Karmin, Braun, Grün"), ("crimson_green", "Karmin, Grün"), ("crimson_orange", "Karmin, Orange"), ("darkgreen_gold", "Dunkelgrün, Gold"),
        ("darkgreen_crimson", "Dunkelgrün, Gold, Karmin"), ("green_orange", "Grün, Orange"), ("lemon", "Zitronengrün"), ("lemon_crimson", "Zitronengrün, Karmin"),
    ];

    private static readonly (string Key, string Name)[] ShellForms =
    [
        ("scallop", "Kammmuschel"), ("sundial", "Sonnenuhrschnecke"), ("turritella", "Turmschnecke"), ("clam", "Venusmuschel"), ("conch", "Flügelschnecke"),
        ("starfish", "Seestern"), ("volute", "Walzenschnecke"),
    ];

    private static readonly (string Key, string Name)[] ShellColours =
    [
        ("latte", "milchbraun"), ("plain", "weiß"), ("seafoam", "meergrün"), ("purple", "violett"), ("cinnamon", "zimtbraun"), ("turquoise", "türkis"),
    ];

    public override IEnumerable<BlockDef> Blocks()
    {
        int first = FirstTile;
        BlockDef Model(ushort id, string key, string name, float hardness, ushort drop, int tile, (byte, byte, byte, byte, byte, byte) box,
            BlockMaterial material = BlockMaterial.Plant, bool solid = false, bool support = true, bool interact = false, bool tool = false) =>
            new(id, key, name, RenderKind.Model, solid, hardness, drop, first + tile, first + tile, first + tile)
                { Material = material, NeedsSupport = support, Box = box, Interactable = interact, NeedsTool = tool };

        // Tropen
        yield return Model(FloraIds.TreeFernTrunk, "flora_tree_fern_trunk", "Baumfarnstamm", 1.2f, BlockIds.Air, FloraArt.TreeFernBark, (5, 0, 5, 11, 16, 11), BlockMaterial.Wood, solid: true);
        yield return Model(FloraIds.TreeFernCrownYoung, "flora_tree_fern_crown_young", "Junge Baumfarnkrone", 0.8f, BlockIds.Air, FloraArt.FrondInner, (4, 0, 4, 12, 13, 12), BlockMaterial.Wood);
        yield return Model(FloraIds.TreeFernCrown, "flora_tree_fern_crown", "Baumfarnkrone", 0.8f, BlockIds.Air, FloraArt.FrondInner, (3, 0, 3, 13, 14, 13), BlockMaterial.Wood);
        // Vintage Story (tallfern.json): nur mit dem Messer
        yield return Model(FloraIds.TallFern, "flora_tall_fern", "Hochfarn", 0.25f, FloraIds.TallFern, FloraArt.TallFrond, (2, 0, 2, 14, 16, 14), tool: true);
        yield return Model(FloraIds.Rafflesia, "flora_rafflesia", "Rafflesie", 0.5f, FloraIds.Rafflesia, FloraArt.RafflesiaPetal, (2, 0, 2, 14, 5, 14));
        yield return Model(FloraIds.RafflesiaBrown, "flora_rafflesia_brown", "Braune Rafflesie", 0.5f, FloraIds.RafflesiaBrown, FloraArt.RafflesiaPetal + 1, (2, 0, 2, 14, 5, 14));
        for (int c = 0; c < FloraIds.CrotonColours; c++)
            yield return Model(FloraIds.Croton(c), "flora_croton_" + Crotons[c].Key, $"Kroton ({Crotons[c].Name})", 0.5f, FloraIds.Croton(c), FloraArt.CrotonLeaf + c, (3, 0, 3, 13, 13, 13));

        // Wüste
        (ushort, string, string)[] saguaro =
        [
            (FloraIds.SaguaroStem, "flora_saguaro_stem", "Saguaro"), (FloraIds.SaguaroArms, "flora_saguaro_arms", "Saguaro"), (FloraIds.SaguaroTop, "flora_saguaro_top", "Saguaro"),
            (FloraIds.SaguaroBloom, "flora_saguaro_bloom", "Blühender Saguaro"), (FloraIds.SaguaroRipe, "flora_saguaro_ripe", "Saguaro mit Früchten"),
        ];
        foreach (var (id, key, name) in saguaro)
            yield return Model(id, key, name, 1.5f, BlockIds.Air, FloraArt.SaguaroSkin, (3, 0, 3, 13, (byte)(id is FloraIds.SaguaroStem or FloraIds.SaguaroArms ? 16 : 12), 13),
                solid: true, interact: id == FloraIds.SaguaroRipe);
        yield return Model(FloraIds.SilverTorch, "flora_silver_torch", "Silberkerzenkaktus", 0.4f, FloraIds.SilverTorch, FloraArt.SilverSkin, (4, 0, 4, 12, 14, 12), solid: true);
        for (int f = 0; f < 4; f++)
        {
            string turn = f == 0 ? "" : "_" + f;
            yield return Model((ushort)(FloraIds.CowSkull + f), "flora_cow_skull" + turn, "Kuhschädel", 0.3f, FloraIds.CowSkull, FloraArt.Bone, (2, 0, 2, 14, 8, 14), BlockMaterial.None);
            yield return Model((ushort)(FloraIds.Ribcage + f), "flora_ribcage" + turn, "Gerippe", 0.6f, BlockIds.Air, FloraArt.Bone, (2, 0, 2, 14, 9, 14), BlockMaterial.None);
        }

        // Muscheln: aufheben mit Rechtsklick
        for (int form = 0; form < FloraIds.ShellForms; form++)
        for (int colour = 0; colour < FloraIds.ShellColours; colour++)
        {
            ushort id = FloraIds.Shell((ShellForm)form, (ShellColour)colour);
            int tile = (ShellForm)form switch
            {
                ShellForm.Scallop => FloraArt.ShellFan, ShellForm.Clam => FloraArt.ShellOval, ShellForm.Starfish => FloraArt.ShellStar, ShellForm.Sundial => FloraArt.ShellSpiral,
                _ => FloraArt.ShellBand,
            } + colour;
            yield return Model(id, $"flora_shell_{ShellForms[form].Key}_{ShellColours[colour].Key}", $"{ShellForms[form].Name} ({ShellColours[colour].Name})", 0.15f, id, tile,
                (4, 0, 4, 12, (byte)(form == (int)ShellForm.Sundial ? 4 : 3), 12), BlockMaterial.None, interact: true);
        }

        // Wilde Ranken: die Wand liegt in Richtung der Nummer
        (byte, byte, byte, byte, byte, byte)[] walls = [(0, 0, 0, 16, 16, 2), (14, 0, 0, 16, 16, 16), (0, 0, 14, 16, 16, 16), (0, 0, 0, 2, 16, 16)];
        for (int f = 0; f < 4; f++)
            yield return Model((ushort)(FloraIds.WildVine + f), f == 0 ? "flora_wild_vine" : "flora_wild_vine_" + f, "Wilde Ranke", 0.25f, FloraIds.WildVine, FloraArt.VineLeaves,
                walls[f], support: false);

        // Papyrus: am Ufer und im flachen Wasser, der zweite Schnitt gibt die Pflanze
        yield return Model(FloraIds.Papyrus, "flora_papyrus", "Papyrus", 0.5f, BlockIds.Air, FloraArt.PapyrusStalk, (2, 0, 2, 14, 16, 14));
        yield return Model(FloraIds.PapyrusInWater, "flora_papyrus_water", "Papyrus", 0.5f, BlockIds.Air, FloraArt.PapyrusStalk, (2, 0, 2, 14, 16, 14));
        yield return Model(FloraIds.PapyrusCut, "flora_papyrus_cut", "Papyrusstoppeln", 0.5f, FloraIds.Papyrus, FloraArt.PapyrusStalk, (2, 0, 2, 14, 5, 14));
        yield return Model(FloraIds.PapyrusCutInWater, "flora_papyrus_cut_water", "Papyrusstoppeln", 0.5f, FloraIds.Papyrus, FloraArt.PapyrusStalk, (2, 0, 2, 14, 5, 14));

        // Gletschereis
        yield return Ice(FloraIds.GlacierIce, "flora_glacier_ice", "Gletschereis", first + FloraArt.Glacier, 1f);
        yield return Ice(FloraIds.PackedGlacierIce, "flora_packed_glacier_ice", "Verdichtetes Gletschereis", first + FloraArt.PackedGlacier, 1.5f);
    }

    private static BlockDef Ice(ushort id, string key, string name, int tile, float hardness) =>
        new(id, key, name, RenderKind.Opaque, true, hardness, id, tile, tile, tile) { Material = BlockMaterial.Stone, LightOpacity = 2 };

    public override IEnumerable<Recipe> Recipes()
    {
        // Vintage Story (rope.json): drei Ranken geben ein Seil
        yield return new Recipe(FirstRecipe, new ItemStack(ItemIds.Rope, 1), [FloraIds.WildVine, FloraIds.WildVine, FloraIds.WildVine]) { Shape = "###" };
    }

    public override IEnumerable<ProcessRecipe> Processes() => [.. AllShells().Select(id => new ProcessRecipe(ContainerKind.Mill, id, ItemIds.Lime, 1, 2)), .. MeadowProcesses()];

    /// <summary>Jede Muschel gibt in der Handmühle 2 Kalk (Vintage Story: seashell.json).</summary>
    public static IEnumerable<MachineRecipe> MillRecipes() => AllShells().Select(id => new MachineRecipe(ContainerKind.Mill, id, ItemIds.Lime, 2, 4));

    private static IEnumerable<ushort> AllShells() => Enumerable.Range(FloraIds.Shell0, FloraIds.ShellForms * FloraIds.ShellColours).Select(i => (ushort)i);

    public override IEnumerable<ushort> WholeStacks() =>
    [
        FloraIds.TallFern, FloraIds.Rafflesia, FloraIds.RafflesiaBrown, .. Enumerable.Range(0, FloraIds.CrotonColours).Select(FloraIds.Croton), FloraIds.SilverTorch,
        FloraIds.CowSkull, .. AllShells(), FloraIds.WildVine, FloraIds.Papyrus, FloraIds.GlacierIce, FloraIds.PackedGlacierIce,
        .. NatureStacks(), .. MeadowStacks(), SinkPlants.Maidenhair, SinkPlants.Honesty,
    ];

    public override string? Source(ushort id)
    {
        if (!FloraIds.Is(id)) return SinkPlants.Help(id) ?? DeadWoodItems.Help(id) ?? MeadowItems.Help(id) ?? NatureItems.Help(id);
        if (FloraIds.IsCroton(id)) return "Im Unterholz feucht-heißer Wälder (25 bis 40 °C im Jahresmittel), in Flecken einer Farbe";
        if (FloraIds.IsShell(id))
        {
            var (form, colour) = FloraIds.ShellOf(id);
            bool rivers = form is ShellForm.Clam or ShellForm.Turritella && colour is ShellColour.Latte or ShellColour.Plain or ShellColour.Cinnamon;
            // jeder Satz ganz ausgeschrieben, sonst findet ihn die Übersetzung nicht
            return colour == ShellColour.Plain
                ? rivers ? "Am Meeresstrand, weiße auch an kühlen Küsten, und an Seen und Flüssen; Rechtsklick hebt sie auf"
                    : "Am Meeresstrand, weiße auch an kühlen Küsten; Rechtsklick hebt sie auf"
                : rivers ? "Am Meeresstrand warmer Küsten (ab 11 °C) und an Seen und Flüssen; Rechtsklick hebt sie auf"
                    : "Am Meeresstrand warmer Küsten (ab 11 °C); Rechtsklick hebt sie auf";
        }
        return id switch
        {
            FloraIds.TallFern => "In feucht-warmen Wäldern (ab 22 °C); nur mit dem Messer",
            FloraIds.Rafflesia or FloraIds.RafflesiaBrown => "Selten im dichten Urwald (ab 30 °C im Jahresmittel)",
            FloraIds.SilverTorch => "In der Wüste (ab 20 °C, trocken); er sticht",
            FloraIds.CowSkull => "Selten als Fund in der Wüste",
            FloraIds.WildVine => "An Stämmen und im Laub feuchter, warmer Wälder (ab 15 °C), in milden Gegenden unter Felskanten",
            FloraIds.Papyrus => "Die Stoppeln von abgeschnittenem Papyrus ausgraben; er wächst an warmen Ufern (ab 24 °C)",
            FloraIds.GlacierIce or FloraIds.PackedGlacierIce => "In sehr kalten Bergen (unter -12 °C im Jahresmittel), mit der Spitzhacke",
            _ => null,
        };
    }

    public override string? Uses(ushort id) =>
        FloraIds.IsShell(id) ? "Als Schmuck hinlegen oder in der Handmühle zu 2 Kalk mahlen"
        : id == FloraIds.WildVine ? "Drei nebeneinander geben ein Seil; an Wände hängen"
        : id == FloraIds.Papyrus ? "Ans Ufer setzen, dort treibt er erst aus; geschnitten gibt er Halme zum Flechten und wächst nach. Mit dem Messer im Herstellraster zerteilt gibt er eine Papyruswurzel zum Garen"
        : DeadWoodItems.UsesOf(id) ?? MeadowItems.UsesOf(id) ?? NatureItems.UsesOf(id);

    public override IEnumerable<LexiconPage> Pages() => [FloraPages.Plants(), FloraPages.Nature(), .. MeadowPages.All(), DeadWoodPages.Page()];

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => FloraIds.Is(id) ? Models.Flora(id, 0) : Nature.Is(id) ? Models.NatureForm(id, 0) : DeadWood.Is(id) ? Models.DeadWoodBlock(id) : Models.MeadowForm(id);

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => server.UseFlora(player, pos, block) || server.UseElevator(player, pos, block);
}
