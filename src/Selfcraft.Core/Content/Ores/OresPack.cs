using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Ores (6): Erze, Metalle und Gestein (Silber, Nickel, Meteoreisen und die übrigen Minerale, Legierungen, Edelsteine, Obsidian und fehlende
/// Gesteine, Schamottesteine in drei Stufen, Prospektierhacke mit Nahsuche). Bereiche in docs/BEREICHE.md, Kennungen in <see cref="OreIds"/>.
/// </summary>
public sealed partial class OresPack : ContentPack
{
    public override ContentId Id => ContentId.Ores;

    public const int RawRecipe = 11200, WallRecipe = 11203, CoffinRecipe = 11210, LidRecipe = 11214, GratingRecipe = 11218;

    /// <summary>Ab hier die Rüstung aus Wismutbronze (41 Rezepte), dann ihre drei Schilde und die Säge.</summary>
    public const int BismuthArmorRecipe = 11270, BismuthShieldRecipe = 11320, BismuthSawRecipe = 11323;

    /// <summary>Ab hier das Verschweißen der Ambosse aus Meteoreisen und Stahl (je mit Pottasche und mit Holzasche).</summary>
    public const int AnvilRecipe = 11330;

    /// <summary>Ab hier zum Bienenkorbofen: der Ziegel aus rotem Ton, sieben Mauern und die Ofentür (aus Eisen und aus Stahl).</summary>
    public const int KilnRecipe = 11340;

    private static readonly (string Key, string Brick, string Wall)[] Shades =
    [
        ("cream", "Ziegel (cremefarben)", "Ziegelmauer (cremefarben)"), ("gray", "Ziegel (grau)", "Ziegelmauer (grau)"), ("black", "Ziegel (schwarz)", "Ziegelmauer (schwarz)"),
        ("clinker", "Klinker", "Klinkermauer"), ("tan", "Ziegel (hellbraun)", "Ziegelmauer (hellbraun)"), ("orange", "Ziegel (orange)", "Ziegelmauer (orange)"),
        ("brown", "Ziegel (braun)", "Ziegelmauer (braun)"),
    ];

    public override int TileCount => OreTiles.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) =>
        index >= OreTiles.PickIcon0 && index < OreTiles.Graded0 ? Meshing.TextureAtlas.OrePickIcon(FirstTile + index, x, y)
        : index >= OreTiles.Kiln0 ? KilnTiles.Texel(index - OreTiles.Kiln0, x, y)
        : index >= OreTiles.Anvil0 ? Meshing.TextureAtlas.AnvilPart(Anvils.Kinds[Anvils.CoreKinds + (index - OreTiles.Anvil0) / 3].Metal, (index - OreTiles.Anvil0) % 3, x, y)
        : OreTiles.Texel(index, x, y);

    // ---------------- Gegenstände ----------------

    /// <summary>Kennung, Name und Fundort der Brocken in der Reihenfolge der Kennungen (ab <see cref="OreIds.SilverNugget"/>).</summary>
    private static readonly (string Key, string Name, string Source)[] Chunks =
    [
        ("silver_nugget", "Silberbrocken", "Aus zerschlagenen Klumpen von Quarz mit Silber und silberhaltigem Bleiglanz, beides tief im Fels. 20 Brocken geben im Tiegel einen Silberbarren."),
        ("pentlandite", "Pentlandit", "Aus zerschlagenen Klumpen von Nickelerz, tief in Andesit, Granit, Basalt und Peridotit. 20 Brocken geben einen Nickelbarren."),
        ("ilmenite", "Ilmenit", "Schwarzes Titaneisen. Seine zerschlagenen Klumpen kommen aus Andesit, Granit, Basalt, Peridotit, Phyllit, Schiefer und Kimberlit; braucht den Stahlpickel. Für Schamottesteine der dritten Stufe."),
        ("rhodochrosite", "Rhodochrosit", "Rosa Manganerz. Seine zerschlagenen Klumpen kommen aus Tonstein, Sandstein, Kreide, Kalkstein, Konglomerat, Phyllit und Schiefer. Sein Mangan macht Stahl im Graphittiegel zu Manganstahl."),
        ("cinnabar", "Zinnober", "Rotes Quecksilbererz tief in Andesit, Granit, Basalt, Peridotit, Phyllit und Schiefer. Gibt roten Farbstoff."),
        ("lapis", "Lapislazuli", "Blauer Stein in Kalkstein und Marmor. Gibt blauen Farbstoff."),
        ("olivine", "Olivin", "Aus grünen Körnern in Peridotit. Für Schamottesteine der zweiten und dritten Stufe."),
        ("bauxite", "Bauxit", "Aus Bauxitgestein, das dicht unter der Oberfläche in Kalkstein-, Tonstein- und Sandsteinland liegt. Für Schamottesteine."),
        ("sylvite", "Sylvin", "Kalisalz in Kalkstein, Sandstein, Tonstein, Kreide und Konglomerat. Im Kochtopf mit Wasser wird Pottasche daraus."),
        ("graphite", "Graphit", "Aus Phyllit, Schiefer und Marmor. Mit Feuerton wird er zum Graphittiegel für Tiegelstahl."),
        ("corundum", "Korund", "Harte Kristalle in Marmor, Peridotit, Phyllit und Schiefer. Im Pochwerk wird er zu Schleifkorn, für Schleifscheiben und Keramikplatten."),
        ("fluorite", "Flussspat", "Violette Würfel in Sedimentgestein. Gemahlen ist er Flussmittel für Tiegelstahl und zum Hartlöten."),
        ("diamond", "Diamant", "Ganz selten in Kimberlit, der in engen Schloten tief in die Erde führt; braucht den Eisenpickel. Härter ist nichts: für Bohrkronen und Trennscheiben."),
        ("emerald", "Smaragd", "Selten in Basalt, Peridotit, Tonstein, Kalkstein, Phyllit und Schiefer; braucht den Eisenpickel. Sitzt als grüner Stein in einer Brosche."),
        ("peridot", "Peridot", "Klare grüne Kristalle aus Peridotit. Färbt Glas im Elektroofen zu grünem Schweißglas."),
        ("meteor_chunk", "Meteoreisenbrocken", "Aus Meteoriten in seltenen Einschlagkratern; braucht den Eisenpickel. 2 Brocken geben im Rennofen einen Meteoreisenbarren."),
    ];

    private static readonly string[] IngotSources =
    [
        "Aus 20 Pentlanditbrocken im Tiegel gegossen.",
        "Legierung im Tiegel: Silber und Gold, je 40 bis 60 %. Für Laternen und ihr Futter, auch für genietete Blöcke.",
        "Legierung im Tiegel: 65 bis 75 % Kupfer und 25 bis 35 % Nickel. Für Metallblöcke und als Fühlerdraht im Induktionsherd.",
        "Legierung im Tiegel: 8 bis 12 % Kupfer und 88 bis 92 % Blei. Für Laternen, Möbel und genietete Blöcke.",
        "Legierung im Tiegel: 40 bis 50 % Silber und 50 bis 60 % Zinn. Hartlot, das Diamanten an Bohrkrone und Trennscheibe hält.",
        "Legierung im Tiegel: Blei und Zinn, je 45 bis 55 %. Lötet Steuerplatinen wie Zinn, ein Barren reicht länger.",
        "Zinkblende allein im Tiegel gegossen (20 Brocken).",
        "Wismutglanz allein im Tiegel gegossen (20 Brocken).",
    ];

    public override IEnumerable<ItemDef> Items()
    {
        for (int i = 0; i < Chunks.Length; i++)
            yield return new ItemDef((ushort)(OreIds.SilverNugget + i), Chunks[i].Key, Chunks[i].Name, FirstTile + OreTiles.Chunk0 + i);
        for (int i = 0; i < OreMetals.Plain.Length; i++)
        {
            var p = OreMetals.Plain[i];
            yield return new ItemDef(p.Item, p.Key + "_ingot", p.Name + "barren", FirstTile + OreTiles.Ingot0 + i);
        }
        for (int tier = 1; tier <= OreIds.RefractoryTiers; tier++)
        {
            yield return new ItemDef(OreIds.RawRefractory(tier), $"raw_refractory_{tier}", $"Roher Schamottestein (Stufe {tier})", FirstTile + OreTiles.Raw0 + tier - 1);
            yield return new ItemDef(OreIds.Refractory(tier), $"refractory_{tier}", $"Schamottestein (Stufe {tier})", FirstTile + OreTiles.Fired0 + tier - 1);
        }
        foreach (var def in ArmorParts.LaterMetalDefs()) yield return def; // Rüstung aus Wismutbronze
        foreach (var def in Shields.Defs(later: true)) yield return def;   // ihre Schilde
        foreach (var def in Boards.LaterSawDefs()) yield return def;       // Sägeblatt und Säge
        foreach (var m in OreIds.PickMetals)
        {
            var metal = ToolMaterials.Get(m);
            yield return new ItemDef(OreIds.Pick(m), $"{metal.Key}_prospecting_pick", $"Prospektierhacke aus {metal.Name}",
                FirstTile + OreTiles.PickIcon0 + System.Array.IndexOf(OreIds.PickMetals, m),
                Tool: new ToolInfo(OreIds.ProspectingPick, metal.Mining.Pick * 0.6f, OreMetals.PickDurability(m), OreMetals.PickDamage(m), Tier: metal.Tier)); // bricht Fels langsamer als die Spitzhacke (Vintage Story: etwa 0,6)
        }
        yield return new ItemDef(OreIds.IronAnvilBase, "iron_anvil_base", "Unterteil des Eisenambosses", BlockRegistry.TileIronPlate);
        yield return new ItemDef(OreIds.IronAnvilTop, "iron_anvil_top", "Oberteil des Eisenambosses", BlockRegistry.TileIronPlate);
        int meteor = ToolMaterials.SurfaceTile(Metal.MeteoricIron), steel = ToolMaterials.SurfaceTile(Metal.Steel);
        yield return new ItemDef(OreIds.MeteorAnvilBase, "meteoriciron_anvil_base", "Unterteil des Ambosses aus Meteoreisen", meteor);
        yield return new ItemDef(OreIds.MeteorAnvilTop, "meteoriciron_anvil_top", "Oberteil des Ambosses aus Meteoreisen", meteor);
        yield return new ItemDef(OreIds.SteelAnvilBase, "steel_anvil_base", "Unterteil des Stahlambosses", steel);
        yield return new ItemDef(OreIds.SteelAnvilTop, "steel_anvil_top", "Oberteil des Stahlambosses", steel);
        foreach (var m in OreIds.HelveMetals)
            yield return new ItemDef(OreIds.HelveHead(m), $"{ToolMaterials.Get(m).Key}_helve_head", $"Stielhammerkopf aus {ToolMaterials.Get(m).Name}", ToolMaterials.SurfaceTile(m));
        foreach (var shape in OreIds.MoldShapes) // ihr Bild zeichnet das Spiel aus dem Körper (Models.Clayware.cs)
        {
            string key = shape.ToString().ToLowerInvariant();
            yield return new ItemDef(Metals.RawMold(shape), "raw_mold_" + key, $"Ungebrannte Gussform ({Metals.ShapeName(shape)})", BlockRegistry.TileRawMold0);
            yield return new ItemDef(Metals.Mold(shape), "mold_" + key, $"Gussform ({Metals.ShapeName(shape)})", BlockRegistry.TileMold0);
        }
        yield return new ItemDef(OreIds.RawRedBrick, "raw_red_brick", "Ungebrannter Ziegel (roter Ton)", FirstTile + OreTiles.Kiln0 + KilnTiles.RawRed);
        for (int i = 0; i < Shades.Length; i++)
            yield return new ItemDef(OreIds.ColoredBricks[i], $"brick_{Shades[i].Key}", Shades[i].Brick, FirstTile + OreTiles.Kiln0 + KilnTiles.Brick0 + i);
        foreach (var lump in OreLumps.PackDefs()) yield return lump;
    }

    /// <summary>Schaden der Prospektierhacke wie in Vintage Story: so viel wie die Spitzhacke, nur beim Meteoreisen etwas weniger.</summary>

    // ---------------- Blöcke ----------------

    private BlockDef Rock(ushort id, string key, string name, int tile, float hardness, ushort drop, int minTier = BlockRegistry.RockTier) =>
        new(id, key, name, RenderKind.Opaque, true, hardness, drop, FirstTile + OreTiles.Rock0 + tile, FirstTile + OreTiles.Rock0 + tile, FirstTile + OreTiles.Rock0 + tile)
            { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = minTier };

    private BlockDef Ore(ushort id, string key, string name, int tile, float hardness, int minTier) =>
        new(id, key, name, RenderKind.Opaque, true, hardness, BlockIds.Air, FirstTile + OreTiles.Ore0 + tile, FirstTile + OreTiles.Ore0 + tile, FirstTile + OreTiles.Ore0 + tile)
            { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = minTier };

    /// <summary>Die Erze von <see cref="GradedOres"/> in den drei anderen Güten: dieselbe Härte, das Bild mit mehr oder weniger Erz.</summary>
    private IEnumerable<BlockDef> Graded()
    {
        (string Key, float Hardness, int Tier)[] stats =
        [
            ("zinc_ore", 3.2f, 2), ("bismuth_ore", 3.0f, 2), ("chromite_ore", Minerals.ChromiteHardness, Minerals.ChromiteTier), ("silver_quartz_ore", 4.0f, 3),
            ("silver_galena_ore", 3.5f, 2), ("nickel_ore", 4.5f, 4), ("ilmenite_ore", 5.0f, 5), ("rhodochrosite_ore", 3.5f, 4),
        ];
        foreach (ushort id in GradedOres.All)
        {
            var (medium, grade) = GradedOres.Of(id)!.Value;
            int at = System.Array.IndexOf(GradedOres.Medium, medium), slot = GradedOres.Slot(grade);
            var (key, hardness, tier) = stats[at];
            int tile = at < GradedOres.Lumped ? Minerals.Tile2(Minerals.Tile2Graded1 + at * 3 + slot) : FirstTile + OreTiles.Graded0 + (at - GradedOres.Lumped) * 3 + slot;
            yield return new BlockDef(id, $"{grade.ToString().ToLowerInvariant()}_{key}", GradedOres.Name(id), RenderKind.Opaque, true, hardness, BlockIds.Air, tile, tile, tile)
                { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = tier };
        }
    }

    public override IEnumerable<BlockDef> Blocks()
    {
        yield return Rock(OreIds.Chert, "chert", "Hornstein", 0, 2.2f, OreIds.Chert);
        yield return Rock(OreIds.Phyllite, "phyllite", "Phyllit", 1, 1.8f, OreIds.Phyllite);
        yield return Rock(OreIds.Peridotite, "peridotite", "Peridotit", 2, 2.6f, OreIds.Peridotite);
        yield return Rock(OreIds.BauxiteRock, "bauxite_rock", "Bauxitgestein", 3, 1.6f, OreIds.Bauxite);
        yield return Rock(OreIds.Kimberlite, "kimberlite", "Kimberlit", 4, 2.4f, OreIds.Kimberlite);
        yield return Rock(OreIds.Suevite, "suevite", "Suevit", 5, 2.2f, OreIds.Suevite);
        yield return Rock(OreIds.RedMarble, "red_marble", "Roter Marmor", 6, 2.0f, OreIds.RedMarble);
        yield return Rock(OreIds.GreenMarble, "green_marble", "Grüner Marmor", 7, 2.0f, OreIds.GreenMarble);
        yield return Rock(OreIds.ObsidianRock, "obsidian_rock", "Obsidianfels", 8, 2.8f, OreIds.ObsidianChunk);

        yield return Ore(OreIds.SilverQuartz, "silver_quartz_ore", "Quarz mit Silber", 0, 4.0f, 3);
        yield return Ore(OreIds.SilverGalena, "silver_galena_ore", "Silberhaltiger Bleiglanz", 1, 3.5f, 2);
        yield return Ore(OreIds.NickelOre, "nickel_ore", "Nickelerz", 2, 4.5f, 4);
        yield return Ore(OreIds.IlmeniteOre, "ilmenite_ore", "Ilmeniterz", 3, 5.0f, 5);
        yield return Ore(OreIds.RhodochrositeOre, "rhodochrosite_ore", "Rhodochrositgestein", 4, 3.5f, 4);
        yield return Ore(OreIds.CinnabarOre, "cinnabar_ore", "Zinnobererz", 5, 3.5f, 3);
        yield return Ore(OreIds.LapisOre, "lapis_ore", "Lapislazuligestein", 6, 3.0f, 2);
        yield return Ore(OreIds.OlivineOre, "olivine_ore", "Olivingestein", 7, 3.5f, 3);
        yield return Ore(OreIds.SylviteOre, "sylvite_ore", "Sylvingestein", 8, 2.5f, 2);
        yield return Ore(OreIds.GraphiteOre, "graphite_ore", "Graphitgestein", 9, 3.0f, 3);
        yield return Ore(OreIds.CorundumOre, "corundum_ore", "Korundgestein", 10, 4.0f, 2);
        yield return Ore(OreIds.FluoriteOre, "fluorite_ore", "Flussspatgestein", 11, 3.0f, 3);
        yield return Ore(OreIds.DiamondOre, "diamond_ore", "Diamantgestein", 12, 5.0f, 4);
        yield return Ore(OreIds.EmeraldOre, "emerald_ore", "Smaragdgestein", 13, 4.5f, 4);
        yield return Ore(OreIds.PeridotOre, "peridot_ore", "Peridotgestein", 14, 3.5f, 3);
        yield return Ore(OreIds.Meteorite, "meteorite", "Meteorit", 15, 6.0f, 4);
        foreach (var graded in Graded()) yield return graded;
        foreach (var part in CoffinBlocks()) yield return part;
        foreach (var part in KilnBlocks()) yield return part;
        foreach (var kind in Anvils.Kinds.Skip(Anvils.CoreKinds))
            for (int f = 0; f < 4; f++) yield return Anvils.Def((ushort)(kind.First + f), f);

        yield return new BlockDef(OreIds.LooseObsidian, "loose_obsidian", "Loser Obsidian", RenderKind.Pebble, false, 0.05f, OreIds.ObsidianChunk,
            FirstTile + OreTiles.Rock0 + 8, FirstTile + OreTiles.Rock0 + 8, FirstTile + OreTiles.Rock0 + 8) { NeedsSupport = true, ItemTile = FirstTile + OreTiles.Rock0 + 8 };

        for (int tier = 1; tier <= OreIds.RefractoryTiers; tier++)
        {
            int t = FirstTile + OreTiles.Wall0 + tier - 1;
            yield return new BlockDef(OreIds.Wall(tier), $"refractory_wall_{tier}", $"Schamottemauer (Stufe {tier})", RenderKind.Opaque, true, 2.4f, OreIds.Wall(tier), t, t, t)
                { Material = BlockMaterial.Stone };
        }
    }

    /// <summary>Die Teile des Zementationsofens (<see cref="CoffinFurnace"/>).</summary>
    private static IEnumerable<BlockDef> CoffinBlocks()
    {
        int stone = BlockRegistry.TileOvStone, brick = BlockRegistry.TileFireBrickFace;
        yield return new BlockDef(OreIds.StoneCoffin, "stone_coffin", "Steinsarg", RenderKind.Model, true, 3f, OreIds.StoneCoffin, stone, stone, stone)
            { Material = BlockMaterial.Stone, Interactable = true, ItemTile = stone };
        yield return new BlockDef(OreIds.StoneCoffinLit, "stone_coffin_lit", "Glühender Steinsarg", RenderKind.Model, true, 3f, OreIds.StoneCoffin, stone, stone, stone)
            { Material = BlockMaterial.Stone, Interactable = true, LightEmission = 10, ItemTile = stone };
        yield return new BlockDef(OreIds.StoneCoffinLid, "stone_coffin_lid", "Steinsargdeckel", RenderKind.Model, false, 2f, OreIds.StoneCoffinLid, stone, stone, stone)
            { Material = BlockMaterial.Stone, Interactable = true, Box = (0, 0, 0, 16, 5, 16), ItemTile = stone };
        yield return new BlockDef(OreIds.FireGrating, "fire_brick_grating", "Feuerziegelrost", RenderKind.Model, true, 1.8f, OreIds.FireGrating, brick, brick, brick)
            { Material = BlockMaterial.Stone, ItemTile = brick };
    }

    /// <summary>Die Teile des Bienenkorbofens (<see cref="BeehiveKiln"/>) und die Mauern aus seinen Ziegeln.</summary>
    private IEnumerable<BlockDef> KilnBlocks()
    {
        int door = FirstTile + OreTiles.Kiln0 + KilnTiles.DoorLow; // Splitter beim Abbauen; das Modell malt Models.KilnDoor.cs
        foreach (var def in BlockRegistry.DoorStates(OreIds.KilnDoor, "kiln_door", "Ofentür", door, FirstTile + OreTiles.Kiln0 + KilnTiles.Door, BlockMaterial.Stone, 3.5f))
            yield return def;
        int hatch = BlockRegistry.TileOvFire, icon = BlockRegistry.TileOvIcon0 + 7;
        yield return new BlockDef(OreIds.OpenHatch, "open_hatch", "Offene Ofenklappe", RenderKind.Opaque, true, 2.4f, BlockIds.CokeOvenDoor, hatch, hatch, hatch)
            { Interactable = true, Material = BlockMaterial.Stone, ItemTile = icon };
        yield return new BlockDef(OreIds.OpenHatchLit, "open_hatch_lit", "Glühende offene Ofenklappe", RenderKind.Opaque, true, 2.4f, BlockIds.CokeOvenDoor, hatch, hatch, hatch)
            { LightEmission = 8, Interactable = true, Material = BlockMaterial.Stone, ItemTile = icon };
        for (int i = 0; i < Shades.Length; i++)
        {
            int t = FirstTile + OreTiles.Kiln0 + KilnTiles.Wall0 + i;
            yield return new BlockDef(OreIds.BrickWall(i), $"brick_wall_{Shades[i].Key}", Shades[i].Wall, RenderKind.Opaque, true, 2.2f, OreIds.BrickWall(i), t, t, t)
                { Material = BlockMaterial.Stone };
        }
    }

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Metalwork.Is(id) ? Models.MetalworkBlock(id) : Models.CoffinBlock(id);

    public override IReadOnlyList<ModelBox>? ItemForm(ushort id) => Models.OreItemForm(id, FirstTile);

    // ---------------- Rezepte und Stapel ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        ushort clay = ItemIds.FireClay, quartz = ItemIds.Quartz, bauxite = OreIds.Bauxite;
        yield return new Recipe(RawRecipe, new ItemStack(OreIds.RawRefractory(1), 1), [clay, clay, quartz, bauxite]);
        yield return new Recipe(RawRecipe + 1, new ItemStack(OreIds.RawRefractory(2), 1), [clay, clay, quartz, bauxite, OreIds.Olivine]);
        yield return new Recipe(RawRecipe + 2, new ItemStack(OreIds.RawRefractory(3), 1), [clay, clay, quartz, bauxite, OreIds.Olivine, OreIds.Ilmenite]);
        for (int tier = 1; tier <= OreIds.RefractoryTiers; tier++)
        {
            ushort brick = OreIds.Refractory(tier);
            yield return new Recipe(WallRecipe + tier - 1, new ItemStack(OreIds.Wall(tier), 2), [brick, brick, brick, brick, brick, brick, brick, brick, ItemIds.Mortar]);
        }
        // Zementationsofen wie in Vintage Story: je Gesteinsart drei Blöcke für einen Sarg, ein Block und Kalk (Flussmittel) für den
        // Deckel, beides mit Hammer und Meißel; aus sechs Feuerziegeln und Mörtel drei Roste
        ushort[] rocks = [BlockIds.Granite, Rocks.Andesite, BlockIds.Basalt, OreIds.Peridotite];
        for (int i = 0; i < rocks.Length; i++)
        {
            yield return new Recipe(CoffinRecipe + i, new ItemStack(OreIds.StoneCoffin, 1), [rocks[i], rocks[i], rocks[i]], ToolKind.Hammer)
                { Shape = "_T_/#T#/_#_", More = [ToolKind.Chisel] };
            yield return new Recipe(LidRecipe + i, new ItemStack(OreIds.StoneCoffinLid, 1), [rocks[i], ItemIds.Lime], ToolKind.Hammer)
                { Shape = "_T_/_T_/_##", More = [ToolKind.Chisel] };
        }
        ushort fire = ItemIds.FireBrick;
        yield return new Recipe(GratingRecipe, new ItemStack(OreIds.FireGrating, 3), [fire, fire, fire, ItemIds.Mortar, fire, fire, fire])
            { Shape = "#_#/###/#_#" };
        foreach (var r in global::Selfcraft.Core.Items.Recipes.BismuthArmorRecipes(BismuthArmorRecipe)) yield return r;
        // Schilde wie bei den anderen Metallen: Bretter und Barren, der größere aus Blech
        ushort bar = Metals.Ingot(Metal.BismuthBronze), sheet = Forging.Plate(Metal.BismuthBronze), board = global::Selfcraft.Core.Items.Recipes.AnyBoard;
        Recipe Shield(int no, ShieldSize size, ushort part, int count) =>
            new(no, new ItemStack(Shields.Of(Metal.BismuthBronze, size), 1), [.. Enumerable.Repeat(part, count), bar, bar]);
        yield return Shield(BismuthShieldRecipe, ShieldSize.Buckler, board, 3);
        yield return Shield(BismuthShieldRecipe + 1, ShieldSize.Round, sheet, 2);
        yield return Shield(BismuthShieldRecipe + 2, ShieldSize.Tower, sheet, 4);
        yield return Boards.HandleSaw(BismuthSawRecipe, Metal.BismuthBronze);
        // Meteoreisen- und Stahlamboss: zwei Hälften mit Flussmittel und Hammer verschweißen wie beim Eisenamboss
        // Bienenkorbofen: roter Ton gibt eigene Rohlinge, aus den bunten Ziegeln werden Mauern wie aus den roten. Die Ofentür wie in
        // Vintage Story aus zwölf Feuerziegeln, zwei Stangen (bei uns Barren) und vier Sätzen Nägeln
        ushort red = ItemIds.RedClayBall;
        yield return new Recipe(KilnRecipe, new ItemStack(OreIds.RawRedBrick, 1), [red, red, red, red]) { Shape = "##/##", Exact = true };
        for (int i = 0; i < OreIds.ColoredBricks.Length; i++)
        {
            ushort c = OreIds.ColoredBricks[i];
            yield return new Recipe(KilnRecipe + 1 + i, new ItemStack(OreIds.BrickWall(i), 4), [c, c, c, c, c, c, c, c, ItemIds.Mortar]);
        }
        int doorRecipe = KilnRecipe + 8;
        foreach (var metal in new[] { Metal.Iron, Metal.Steel })
        {
            ushort ingot = Metals.Ingot(metal);
            yield return new Recipe(doorRecipe++, new ItemStack(OreIds.KilnDoor, 1), [fire, ingot, fire, Nails.Of(metal), fire, ingot])
                { Shape = "##/##/##", Amounts = [4, 1, 4, 4, 4, 1] };
        }
        int no = AnvilRecipe;
        foreach (var (anvil, lower, upper) in new[]
                 {
                     (OreIds.MeteorAnvil, OreIds.MeteorAnvilBase, OreIds.MeteorAnvilTop), (OreIds.SteelAnvil, OreIds.SteelAnvilBase, OreIds.SteelAnvilTop),
                 })
        {
            yield return new Recipe(no++, new ItemStack(anvil, 1), [lower, ItemIds.Potash, upper], ToolKind.Hammer);
            yield return new Recipe(no++, new ItemStack(anvil, 1), [lower, ItemIds.WoodAsh, ItemIds.WoodAsh, upper], ToolKind.Hammer);
        }
    }

    /// <summary>Köpfe aus Obsidian stapeln wie die aus Feuerstein, Bleche der neuen Metalle wie alle Bleche.</summary>
    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (4, [.. Enumerable.Range((int)StoneAgePart.Blade, (int)StoneAgePart.Arrowhead - (int)StoneAgePart.Blade).Select(p => StoneAgeMaterials.Id(StoneAgeStuff.Obsidian, (StoneAgePart)p))]),
        (8, [.. ToolMaterials.Added.Select(m => Forging.Plate(m.Metal)), OreIds.FireGrating]), // Roste wie in Vintage Story zu 8
        (1, [.. Anvils.Kinds.Skip(Anvils.CoreKinds).Select(k => k.First), OreIds.MeteorAnvilBase, OreIds.MeteorAnvilTop, OreIds.SteelAnvilBase, OreIds.SteelAnvilTop]),
        .. MetalRows(), // Gruppe Metall (OresPack.Metal.cs)
    ];

    public override IEnumerable<ushort> WholeStacks()
    {
        yield return OreIds.StoneCoffin; // Sarg und Deckel wie in Vintage Story zu 64
        yield return OreIds.StoneCoffinLid;
        yield return OreIds.Diamond; // rohe Edelsteine wie in Vintage Story (gem-rough.json) zu 64
        yield return OreIds.Emerald;
        yield return OreIds.Peridot;
        for (int i = 0; i < Chunks.Length; i++)
        {
            ushort id = (ushort)(OreIds.SilverNugget + i);
            if (id is not (OreIds.Diamond or OreIds.Emerald or OreIds.Peridot)) yield return id;
        }
        for (int tier = 1; tier <= OreIds.RefractoryTiers; tier++)
        {
            yield return OreIds.RawRefractory(tier);
            yield return OreIds.Refractory(tier);
        }
        yield return OreIds.ObsidianChunk;
        yield return StoneAgeMaterials.Id(StoneAgeStuff.Obsidian, StoneAgePart.Arrowhead);
        yield return StoneAgeMaterials.Id(StoneAgeStuff.Obsidian, StoneAgePart.Arrow);
        foreach (var m in ToolMaterials.Added)
            foreach (var part in (MaterialPart[])[MaterialPart.Arrowhead, MaterialPart.Arrow, MaterialPart.Broadhead, MaterialPart.Bolt])
                yield return ToolMaterials.Id(m.Metal, part);
        foreach (ushort id in MetalStacks()) yield return id;
    }

    // ---------------- Erklärungen ----------------

    public override string? Source(ushort id)
    {
        if (MetalSource(id) is { } metal) return metal;
        if (id >= OreIds.SilverNugget && id <= OreIds.MeteorChunk) return Chunks[id - OreIds.SilverNugget].Source;
        int plain = System.Array.FindIndex(OreMetals.Plain, p => p.Item == id);
        if (plain >= 0) return IngotSources[plain];
        if (OreIds.HelveMetal(id) is { } helve)
            return helve is Metal.Bronze or Metal.BismuthBronze or Metal.BlackBronze
                ? "In der Gussform (Stielhammerkopf) aus zwei Barren gegossen oder am Amboss aus zwei Barren geschmiedet. Er ist der Kopf des Hammerwerks"
                : "Am Amboss aus zwei Barren geschmiedet. Er ist der Kopf des Hammerwerks";
        if (Metals.IsRawMold(id)) return "Aus Ton geformt; in der Brenngrube gebrannt wird daraus die Gussform.";
        if (id == OreIds.RawRedBrick) return "Aus vier roten Tonklumpen im Raster. In der Brenngrube wird er rot, im Bienenkorbofen je nach offenen Klappen hellbraun, orange, rot oder braun.";
        if (OreIds.IsKilnBrick(id)) return "Aus dem Bienenkorbofen. Welcher Farbton entsteht, hängt am Ton und daran, wie viele Klappen beim Fertigwerden offen stehen.";
        if (OreIds.IsColoredWall(id)) return "Acht Ziegel desselben Farbtons und Mörtel geben vier Mauern.";
        if (BeehiveKiln.IsDoor(id)) return "Die Tür des Bienenkorbofens. Mit Umschalt + Rechtsklick sagt sie, wie es um den Ofen steht.";
        if (Metals.MoldOf(id) is not null) return "Gebrannt in der Brenngrube. Auf den Boden stellen und den Tiegel darüber ausgießen.";
        if (OreIds.PickMetal(id) is not null)
            return $"Am Amboss aus einem Barren geschmiedet. Rechtsklick auf Fels oder Erz sagt, wie viel Erz höchstens {OreSearch.Radius} Blöcke ringsum steckt; "
                + "die Hacke nutzt sich dabei ab.";
        for (int tier = 1; tier <= OreIds.RefractoryTiers; tier++)
        {
            if (id == OreIds.RawRefractory(tier))
                return "Aus Feuerton, Quarz und Bauxit (ab Stufe 2 Olivin, Stufe 3 auch Ilmenit) im Herstellraster; in der Brenngrube gebrannt.";
            if (id == OreIds.Refractory(tier)) return "Gebrannt in der Brenngrube. Vier Steine und Mörtel geben zwei Schamottemauern.";
            if (id == OreIds.Wall(tier))
                return $"Gilt wie eine Feuerziegelmauer; besteht ein Zementations- oder Hochofen ganz aus Schamotte, hält sein Brennstoff {10 * tier} % länger "
                    + "(die schwächste Stufe zählt).";
        }
        return id switch
        {
            OreIds.Chert => "Hartes Kieselgestein in Kalkstein und Kreide. Beim Abbauen bricht manchmal Feuerstein heraus.",
            OreIds.Phyllite => "Seidig glänzender Schiefer in den Bergen von Schiefer und Gneis.",
            OreIds.Peridotite => "Schweres grünes Gestein tief unter Basalt und Gneis. Hier liegen Olivin und Nickel.",
            OreIds.BauxiteRock => "Rotbraunes Gestein dicht unter der Oberfläche in Kalkstein-, Tonstein- und Sandsteinland. Gibt Bauxit.",
            OreIds.Kimberlite => "Blaugrünes Trümmergestein in seltenen, engen Schloten. Darin liegen Diamanten.",
            OreIds.Suevite => "Trümmerstein mit Glasfetzen; nur in Einschlagkratern.",
            OreIds.RedMarble or OreIds.GreenMarble => "Farbiger Marmor in Schiefer- und Marmorland.",
            OreIds.ObsidianRock or OreIds.LooseObsidian => "Vulkanisches Glas in Basalt nahe der Oberfläche, oft liegt es lose obenauf.",
            OreIds.ObsidianChunk => "Aus Obsidianfels oder lose an der Oberfläche über Basalt. Lässt sich wie Feuerstein klopfen und hält etwas länger.",
            OreIds.SilverQuartz or OreIds.SilverGalena => Source(OreIds.SilverNugget), // ein Erzblock: der Text seines Brockens
            OreIds.StoneCoffin => "Mit Hammer und Meißel aus drei Blöcken Andesit, Granit, Basalt oder Peridotit. Zwei nebeneinander sind das Herz des Zementationsofens.",
            OreIds.StoneCoffinLid => "Mit Hammer und Meißel aus einem Block Andesit, Granit, Basalt oder Peridotit und Kalk. Deckt den Steinsarg im Zementationsofen zu.",
            OreIds.FireGrating => "Aus sechs Feuerziegeln und Mörtel. Sechs Roste bilden den Boden des Zementationsofens, darunter liegt die Kohle.",
            OreIds.NickelOre => Source(OreIds.NickelNugget),
            OreIds.IlmeniteOre => Source(OreIds.Ilmenite),
            OreIds.RhodochrositeOre => Source(OreIds.Rhodochrosite),
            _ when OreLumps.Is(id) => MineralItems.Help(id),
            OreIds.CinnabarOre => Source(OreIds.Cinnabar),
            OreIds.LapisOre => Source(OreIds.Lapis),
            OreIds.OlivineOre => Source(OreIds.Olivine),
            OreIds.SylviteOre => Source(OreIds.Sylvite),
            OreIds.GraphiteOre => Source(OreIds.Graphite),
            OreIds.CorundumOre => Source(OreIds.Corundum),
            OreIds.FluoriteOre => Source(OreIds.Fluorite),
            OreIds.DiamondOre => Source(OreIds.Diamond),
            OreIds.EmeraldOre => Source(OreIds.Emerald),
            OreIds.PeridotOre => Source(OreIds.Peridot),
            OreIds.Meteorite => Source(OreIds.MeteorChunk),
            _ => null,
        };
    }

    public override bool Explains(ushort id) => MetalSource(id) is not null || OreIds.IsKilnBrick(id) || OreIds.IsColoredWall(id) || BeehiveKiln.IsDoor(id) || OreIds.PickMetal(id) is not null || OreIds.HelveMetal(id) is not null || Metals.MoldOf(id) is not null || Metals.IsRawMold(id)
        || OreIds.WallTier(id) > 0
        || OreIds.IsOreBlock(id) || GradedOres.Of(id) is { Grade: not OreGrade.Medium } || id is OreIds.BauxiteRock or OreIds.ObsidianRock or OreIds.LooseObsidian; // diese Blöcke geben beim Abbauen nur ihre Brocken

    public override string? Uses(ushort id) => id switch
    {
        ItemIds.FireClay or ItemIds.Quartz => "Mit Bauxit und dem anderen im Herstellraster: Schamottesteine.",
        ItemIds.Mortar => "Vier Schamottesteine und Mörtel geben zwei Schamottemauern.",
        _ => MetalUses(id),
    };

    // ---------------- Gießen ----------------

    public override IEnumerable<ProcessRecipe> Processes()
    {
        foreach (var process in MetalProcesses()) yield return process;
        ushort mold = Metals.Mold(MoldShape.Ingot);
        string how = $"Tiegel in Feuerstelle oder Esse, {Casting.UnitsPerIngot} Einheiten in die Barrenform gießen. ";
        ProcessRecipe Cast(ushort input, int count, ushort output, string note) => new(ContainerKind.Casting, input, output, count, 1, mold, how + note);
        yield return Cast(OreIds.SilverNugget, 20, Metals.Ingot(Metal.Silver), $"Silber schmilzt ab {Heat.MeltPoint(Metal.Silver):0} °C.");
        yield return Cast(ItemIds.Sphalerite, 20, OreIds.ZincIngot, $"Zink schmilzt schon bei {Heat.MeltPoint(Metal.Zinc):0} °C.");
        yield return Cast(ItemIds.Bismuthinite, 20, OreIds.BismuthIngot, $"Wismut schmilzt schon bei {Heat.MeltPoint(Metal.Bismuth):0} °C.");
        yield return Cast(OreIds.NickelNugget, 20, OreIds.NickelIngot, $"Nickel schmilzt erst ab {Heat.MeltPoint(Metal.Nickel):0} °C, also mit Holzkohle und Gebläse.");
        yield return new ProcessRecipe(ContainerKind.Bloomery, OreIds.MeteorChunk, Metals.Ingot(Metal.MeteoricIron), OreMetals.MeteorPerIngot, 1, BlockIds.BloomeryChimney,
            $"Meteoreisen kommt nicht in den Tiegel, sondern in den Rennofen mit Kamin: je Barren {OreMetals.MeteorPerIngot} Brocken und ein Stück Holzkohle, höchstens {Smithing.MaxBlooms} je Brand.");
        yield return Cast(ItemIds.CopperNugget, 16, Metals.Ingot(Metal.BlackBronze), "Schwarzbronze: 16 Kupfer, 2 Silber, 2 Gold (68 bis 84 % Kupfer, 8 bis 16 % Silber und Gold).");
        yield return Cast(OreIds.SilverNugget, 10, OreIds.ElectrumIngot, "Elektrum: 10 Silber und 10 Gold.");
        yield return Cast(OreIds.NickelNugget, 6, OreIds.CupronickelIngot, "Kupfernickel: 14 Kupfer und 6 Nickel.");
        yield return Cast(ItemIds.Galena, 18, OreIds.MolybdochalkosIngot, "Molybdochalkos: 2 Kupfer und 18 Blei.");
        yield return Cast(OreIds.SilverNugget, 9, OreIds.SilverSolder, "Silberlot: 9 Silber und 11 Zinn.");
        yield return Cast(ItemIds.Cassiterite, 10, OreIds.LeadSolder, "Weichlot: 10 Blei und 10 Zinn.");
        yield return new ProcessRecipe(ContainerKind.Campfire, OreIds.Sylvite, ItemIds.Potash, 1, Cooking.PotashPerSylvite, ItemIds.CookingPot,
            $"Kochtopf ins Feld „Garen“ stellen, Sylvin und einen Eimer Wasser dazu: ein Sylvin und {Cooking.PotashPerSylvite} Liter geben {Cooking.PotashPerSylvite} Pottaschen.");
        // Bienenkorbofen: Welcher Farbton herauskommt, sagt derselbe Aufruf wie beim Brennen
        for (int open = 0; open < OreIds.BlueClayBricks.Length; open++)
            foreach (ushort raw in new[] { ItemIds.RawBrick, OreIds.RawRedBrick })
                yield return new ProcessRecipe(ContainerKind.BeehiveKiln, raw, BeehiveKiln.Fired(raw, open),
                    Note: $"Rohe Ziegel innen abstellen, unter jeden Rost {BeehiveKiln.FuelPerSpot} Stück Brennstoff legen, anzünden und die Ofentür schließen. "
                          + $"Offene Ofenklappen beim Fertigwerden: {open}.");
        // Vorratsgefäß, Blumentopf und Blumenschale haben je Farbe eine eigene Kennung (World/Clays.cs)
        foreach (ushort raw in new[] { ItemIds.RawVessel, ItemIds.RawFlowerPot, ItemIds.RawFlowerBowl })
        {
            for (int open = 0; open < 4; open++)
                foreach (bool red in new[] { false, true })
                    if (red || open < 3) // aus blauem Ton wird es bei zwei und drei Klappen schwarz
                        yield return new ProcessRecipe(ContainerKind.BeehiveKiln, raw, Clays.In(FireRules.Fired(raw), (int)Clays.InBeehive(red, open)),
                            Note: $"Aus {(red ? "rotem" : "blauem")} Ton geformt, im Bienenkorbofen mit so vielen offenen Ofenklappen fertig geworden: {open}.");
            foreach (var hue in new[] { ClayHue.Earth, ClayHue.Fire })
                yield return new ProcessRecipe(ContainerKind.PitKiln, raw, Clays.In(FireRules.Fired(raw), (int)hue), Note: $"Aus {(hue == ClayHue.Fire ? "Feuerton" : "rotem Ton")} geformt und in der Brenngrube gebrannt.");
        }
    }

    // ---------------- Lexikon ----------------

    public override IEnumerable<LexiconPage> Pages()
    {
        foreach (var page in MetalPages()) yield return page;
        yield return new LexiconPage("guide:erze-tief", Lexicon.Metals, "Silber, Nickel und die seltenen Minerale",
            LexiconPart.Text("Tiefer im Fels und in besonderen Gesteinen liegt mehr als Kupfer, Zinn und Eisen. Jedes hat seine Lieblingsgesteine, und die besten "
                + "brauchen einen harten Pickel."),
            LexiconPart.Text("Silber, Nickel, Ilmenit und Rhodochrosit brechen wie Kupfer und Eisen als Klumpen heraus, in vier Güten. Auf harten Boden gelegt, "
                + "zerschlägt sie der Hammer zu 3, 4, 5 oder 7 Brocken; Silber im Quarz gibt 2 bis 5."),
            LexiconPart.Heading("Silber und Gold"),
            LexiconPart.Text("Silber steckt in Quarzadern und in silberhaltigem Bleiglanz. Daraus gießt man Werkzeug, Waffen und Münzsilber; mit Gold und Kupfer "
                + "wird Schwarzbronze daraus."),
            LexiconPart.Show(OreIds.SilverNugget, Metals.Ingot(Metal.Silver), Metals.Ingot(Metal.Gold), Metals.Ingot(Metal.BlackBronze)),
            LexiconPart.Heading("Meteoreisen"),
            LexiconPart.Text("Selten liegt irgendwo ein Krater mit Trümmerstein und in der Mitte ein paar Meteoritenblöcke. Im Rennofen geben zwei Brocken einen Barren, "
                + "der sich wie Eisen schmieden lässt und länger hält."),
            LexiconPart.Show(OreIds.MeteorChunk, Metals.Ingot(Metal.MeteoricIron)),
            LexiconPart.Heading("Minerale und Edelsteine"),
            LexiconPart.Show(OreIds.NickelNugget, OreIds.Ilmenite, OreIds.Rhodochrosite, OreIds.Cinnabar, OreIds.Lapis, OreIds.Olivine, OreIds.Sylvite,
                OreIds.Graphite, OreIds.Corundum, OreIds.Fluorite, OreIds.Diamond, OreIds.Emerald, OreIds.Peridot),
            LexiconPart.List("Zinnober gibt roten, Lapislazuli blauen Farbstoff.", "Aus Sylvin kocht man im Kochtopf Pottasche.",
                "Olivin, Ilmenit und Bauxit gehören in Schamottesteine."),
            LexiconPart.Heading("Obsidian"),
            LexiconPart.Text("In Basalt nahe der Oberfläche liegt vulkanisches Glas. Man klopft es wie Feuerstein."),
            LexiconPart.Show(OreIds.ObsidianChunk, StoneAgeMaterials.Id(StoneAgeStuff.Obsidian, StoneAgePart.Knife)),
            LexiconPart.See("guide:legierungen", "guide:seltene_metalle", "guide:schamotte", "guide:prospektierhacke"));

        yield return new LexiconPage("guide:legierungen", Lexicon.Metals, "Legierungen im Tiegel",
            LexiconPart.Text("Mehrere Metalle im Tiegel werden nur dann zu etwas, wenn die Anteile stimmen. Geschmolzen wird erst, wenn das heißeste Metall darin flüssig ist."),
            LexiconPart.Table("Legierung|Zutaten",
                "Schwarzbronze|68–84 % Kupfer, 8–16 % Silber, 8–16 % Gold",
                "Elektrum|40–60 % Silber, 40–60 % Gold",
                "Kupfernickel|65–75 % Kupfer, 25–35 % Nickel",
                "Molybdochalkos|8–12 % Kupfer, 88–92 % Blei",
                "Silberlot|40–50 % Silber, 50–60 % Zinn",
                "Weichlot|45–55 % Blei, 45–55 % Zinn"),
            LexiconPart.Text("Ein Brocken sind 5 Einheiten, ein Barren 100. Schwarzbronze ist das beste Werkzeug vor dem Eisen."),
            LexiconPart.Show(Metals.Ingot(Metal.BlackBronze), OreIds.ElectrumIngot, OreIds.CupronickelIngot, OreIds.MolybdochalkosIngot, OreIds.SilverSolder, OreIds.LeadSolder),
            LexiconPart.See("guide:seltene_metalle"));

        yield return new LexiconPage("guide:schamotte", Lexicon.Metals, "Schamottesteine",
            LexiconPart.Text("Schamottesteine gibt es in drei Stufen. Sie bilden Mauern, die überall gelten, wo Feuerziegelmauern verlangt werden."),
            LexiconPart.List("Stufe 1: Feuerton, Quarz, Bauxit.", "Stufe 2: dazu Olivin.", "Stufe 3: dazu Olivin und Ilmenit."),
            LexiconPart.Text("Aus sechs Steinen einer Stufe und Mörtel werden drei Schamotteroste. Sie gelten in Zementations- und Bienenkorbofen wie Feuerziegelroste; im Zementationsofen hält die Kohle damit 5, 10 oder 15 % länger."),
            LexiconPart.Text("Steht ein Zementations- oder Hochofen ganz aus Schamotte, hält sein Brennstoff 10, 20 oder 30 % länger; die schwächste Wand zählt."),
            LexiconPart.Recipes(OreIds.RawRefractory(1), OreIds.RawRefractory(2), OreIds.RawRefractory(3), OreIds.Wall(1), Gratings.Of(1), Gratings.Of(2), Gratings.Of(3)));

        yield return new LexiconPage("guide:prospektierhacke", Lexicon.Metals, "Die Prospektierhacke",
            LexiconPart.Text($"Ein Rechtsklick auf Fels oder Erz zählt alle Erzblöcke höchstens {OreSearch.Radius} Blöcke ringsum und nennt sie mit ihrer Menge: "
                + "Spuren, wenig, einiges, viel, sehr viel oder riesige Mengen."),
            LexiconPart.Text("So findet man die Ader neben dem Gang, ohne blind zu graben. Jede Suche nutzt die Hacke um eins ab."),
            LexiconPart.Text("Wie weit sie in einer Welt reicht, bestimmt die Welteinstellung „Nahsuche nach Erz“."),
            LexiconPart.Text("Fels und Erz bricht sie auch, wie eine Spitzhacke aus demselben Metall, nur langsamer."),
            LexiconPart.Recipes(OreIds.Pick(Metal.Copper)));
    }

    // ---------------- Server ----------------

    public override bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => !sneak && server.OreNodeSearch(player, pos, block);
}
