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
public sealed class OresPack : ContentPack
{
    public override ContentId Id => ContentId.Ores;

    public const int RawRecipe = 11200, WallRecipe = 11203;

    public override int TileCount => OreTiles.Count;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) =>
        index >= OreTiles.PickIcon0 ? Meshing.TextureAtlas.OrePickIcon(FirstTile + index, x, y) : OreTiles.Texel(index, x, y);

    // ---------------- Gegenstände ----------------

    /// <summary>Kennung, Name und Fundort der Brocken in der Reihenfolge der Kennungen (ab <see cref="OreIds.SilverNugget"/>).</summary>
    private static readonly (string Key, string Name, string Source)[] Chunks =
    [
        ("silver_nugget", "Silberbrocken", "Aus Quarz mit Silber und aus silberhaltigem Bleiglanz tief im Fels. 20 Brocken geben im Tiegel einen Silberbarren."),
        ("pentlandite", "Pentlandit", "Aus Nickelerz tief in Andesit, Granit, Basalt und Peridotit. 20 Brocken geben einen Nickelbarren."),
        ("ilmenite", "Ilmenit", "Schwarzes Titaneisen aus Andesit, Granit, Basalt, Peridotit, Phyllit, Schiefer und Kimberlit; braucht den Stahlpickel. Für Schamottesteine der dritten Stufe."),
        ("rhodochrosite", "Rhodochrosit", "Rosa Manganerz in Tonstein, Sandstein, Kreide, Kalkstein, Konglomerat, Phyllit und Schiefer. Bisher ohne Verwendung."),
        ("cinnabar", "Zinnober", "Rotes Quecksilbererz tief in Andesit, Granit, Basalt, Peridotit, Phyllit und Schiefer. Gibt roten Farbstoff."),
        ("lapis", "Lapislazuli", "Blauer Stein in Kalkstein und Marmor. Gibt blauen Farbstoff."),
        ("olivine", "Olivin", "Aus grünen Körnern in Peridotit. Für Schamottesteine der zweiten und dritten Stufe."),
        ("bauxite", "Bauxit", "Aus Bauxitgestein, das dicht unter der Oberfläche in Kalkstein-, Tonstein- und Sandsteinland liegt. Für Schamottesteine."),
        ("sylvite", "Sylvin", "Kalisalz in Kalkstein, Sandstein, Tonstein, Kreide und Konglomerat. Im Kochtopf mit Wasser wird Pottasche daraus."),
        ("graphite", "Graphit", "Aus Phyllit, Schiefer und Marmor. Bisher ohne Verwendung."),
        ("corundum", "Korund", "Harte Kristalle in Marmor, Peridotit, Phyllit und Schiefer. Bisher ohne Verwendung."),
        ("fluorite", "Flussspat", "Violette Würfel in Sedimentgestein. Bisher ohne Verwendung."),
        ("diamond", "Diamant", "Ganz selten in Kimberlit, der in engen Schloten tief in die Erde führt; braucht den Eisenpickel. Bisher ohne Verwendung."),
        ("emerald", "Smaragd", "Selten in Basalt, Peridotit, Tonstein, Kalkstein, Phyllit und Schiefer; braucht den Eisenpickel. Bisher ohne Verwendung."),
        ("peridot", "Peridot", "Klare grüne Kristalle aus Peridotit. Bisher ohne Verwendung."),
        ("meteor_chunk", "Meteoreisenbrocken", "Aus Meteoriten in seltenen Einschlagkratern; braucht den Eisenpickel. 2 Brocken geben im Rennofen einen Meteoreisenbarren."),
    ];

    private static readonly string[] IngotSources =
    [
        "Aus 20 Pentlanditbrocken im Tiegel gegossen.",
        "Legierung im Tiegel: Silber und Gold, je 40 bis 60 %. Bisher ohne Verwendung.",
        "Legierung im Tiegel: 65 bis 75 % Kupfer und 25 bis 35 % Nickel. Bisher ohne Verwendung.",
        "Legierung im Tiegel: 8 bis 12 % Kupfer und 88 bis 92 % Blei. Bisher ohne Verwendung.",
        "Legierung im Tiegel: 40 bis 50 % Silber und 50 bis 60 % Zinn. Bisher ohne Verwendung.",
        "Legierung im Tiegel: Blei und Zinn, je 45 bis 55 %. Bisher ohne Verwendung.",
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
        foreach (var m in OreIds.PickMetals)
        {
            var metal = ToolMaterials.Get(m);
            yield return new ItemDef(OreIds.Pick(m), $"{metal.Key}_prospecting_pick", $"Prospektierhacke aus {metal.Name}",
                FirstTile + OreTiles.PickIcon0 + System.Array.IndexOf(OreIds.PickMetals, m),
                Tool: new ToolInfo(OreIds.ProspectingPick, metal.Mining.Pick * 0.6f, OreMetals.PickDurability(m), metal.Damage * 0.35f, Tier: metal.Tier)); // bricht Fels langsamer als die Spitzhacke (Vintage Story: etwa 0,6)
        }
    }

    // ---------------- Blöcke ----------------

    private BlockDef Rock(ushort id, string key, string name, int tile, float hardness, ushort drop, int minTier = BlockRegistry.RockTier) =>
        new(id, key, name, RenderKind.Opaque, true, hardness, drop, FirstTile + OreTiles.Rock0 + tile, FirstTile + OreTiles.Rock0 + tile, FirstTile + OreTiles.Rock0 + tile)
            { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = minTier };

    private BlockDef Ore(ushort id, string key, string name, int tile, float hardness, int minTier) =>
        new(id, key, name, RenderKind.Opaque, true, hardness, BlockIds.Air, FirstTile + OreTiles.Ore0 + tile, FirstTile + OreTiles.Ore0 + tile, FirstTile + OreTiles.Ore0 + tile)
            { Material = BlockMaterial.Stone, NeedsTool = true, MinTier = minTier };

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

        yield return new BlockDef(OreIds.LooseObsidian, "loose_obsidian", "Loser Obsidian", RenderKind.Pebble, false, 0.05f, OreIds.ObsidianChunk,
            FirstTile + OreTiles.Rock0 + 8, FirstTile + OreTiles.Rock0 + 8, FirstTile + OreTiles.Rock0 + 8) { NeedsSupport = true, ItemTile = FirstTile + OreTiles.Rock0 + 8 };

        for (int tier = 1; tier <= OreIds.RefractoryTiers; tier++)
        {
            int t = FirstTile + OreTiles.Wall0 + tier - 1;
            yield return new BlockDef(OreIds.Wall(tier), $"refractory_wall_{tier}", $"Schamottemauer (Stufe {tier})", RenderKind.Opaque, true, 2.4f, OreIds.Wall(tier), t, t, t)
                { Material = BlockMaterial.Stone };
        }
    }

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
    }

    /// <summary>Köpfe aus Obsidian stapeln wie die aus Feuerstein, Bleche der neuen Metalle wie alle Bleche.</summary>
    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (4, [.. Enumerable.Range((int)StoneAgePart.Blade, (int)StoneAgePart.Arrowhead - (int)StoneAgePart.Blade).Select(p => StoneAgeMaterials.Id(StoneAgeStuff.Obsidian, (StoneAgePart)p))]),
        (8, [.. ToolMaterials.Added.Select(m => Forging.Plate(m.Metal))]),
    ];

    public override IEnumerable<ushort> WholeStacks()
    {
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
    }

    // ---------------- Erklärungen ----------------

    public override string? Source(ushort id)
    {
        if (id >= OreIds.SilverNugget && id <= OreIds.MeteorChunk) return Chunks[id - OreIds.SilverNugget].Source;
        int plain = System.Array.FindIndex(OreMetals.Plain, p => p.Item == id);
        if (plain >= 0) return IngotSources[plain];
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
            OreIds.NickelOre => Source(OreIds.NickelNugget),
            OreIds.IlmeniteOre => Source(OreIds.Ilmenite),
            OreIds.RhodochrositeOre => Source(OreIds.Rhodochrosite),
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

    public override bool Explains(ushort id) => OreIds.PickMetal(id) is not null || OreIds.WallTier(id) > 0
        || OreIds.IsOreBlock(id) || id is OreIds.BauxiteRock or OreIds.ObsidianRock or OreIds.LooseObsidian; // diese Blöcke geben beim Abbauen nur ihre Brocken

    public override string? Uses(ushort id) => id switch
    {
        ItemIds.FireClay or ItemIds.Quartz => "Mit Bauxit und dem anderen im Herstellraster: Schamottesteine.",
        ItemIds.Mortar => "Vier Schamottesteine und Mörtel geben zwei Schamottemauern.",
        _ => null,
    };

    // ---------------- Gießen ----------------

    public override IEnumerable<ProcessRecipe> Processes()
    {
        ushort mold = Metals.Mold(MoldShape.Ingot);
        string how = $"Tiegel in Feuerstelle oder Esse, {Casting.UnitsPerIngot} Einheiten in die Barrenform gießen. ";
        ProcessRecipe Cast(ushort input, int count, ushort output, string note) => new(ContainerKind.Casting, input, output, count, 1, mold, how + note);
        yield return Cast(OreIds.SilverNugget, 20, Metals.Ingot(Metal.Silver), $"Silber schmilzt ab {Heat.MeltPoint(Metal.Silver):0} °C.");
        yield return Cast(OreIds.NickelNugget, 20, OreIds.NickelIngot, $"Nickel schmilzt erst ab {Heat.MeltPoint(Metal.Nickel):0} °C, also mit Holzkohle und Gebläse.");
        yield return new ProcessRecipe(ContainerKind.Bloomery, OreIds.MeteorChunk, Metals.Ingot(Metal.MeteoricIron), OreMetals.MeteorPerIngot, 1, BlockIds.BloomeryChimney,
            $"Meteoreisen kommt nicht in den Tiegel, sondern in den Rennofen mit Kamin: je Barren {OreMetals.MeteorPerIngot} Brocken und ein Stück Holzkohle, höchstens {Smithing.MaxBlooms} je Brand.");
        yield return Cast(ItemIds.CopperNugget, 16, Metals.Ingot(Metal.BlackBronze), "Schwarzbronze: 16 Kupfer, 2 Silber, 2 Gold (68 bis 84 % Kupfer, 8 bis 16 % Silber und Gold).");
        yield return Cast(OreIds.SilverNugget, 10, OreIds.ElectrumIngot, "Elektrum: 10 Silber und 10 Gold.");
        yield return Cast(OreIds.NickelNugget, 6, OreIds.CupronickelIngot, "Kupfernickel: 14 Kupfer und 6 Nickel.");
        yield return Cast(ItemIds.Galena, 18, OreIds.MolybdochalkosIngot, "Molybdochalkos: 2 Kupfer und 18 Blei.");
        yield return Cast(OreIds.SilverNugget, 9, OreIds.SilverSolder, "Silberlot: 9 Silber und 11 Zinn.");
        yield return Cast(ItemIds.Cassiterite, 10, OreIds.LeadSolder, "Weichlot: 10 Blei und 10 Zinn.");
        yield return new ProcessRecipe(ContainerKind.Campfire, OreIds.Sylvite, ItemIds.Potash, Cooking.AshPerPotash, 1, ItemIds.CookingPot,
            $"Kochtopf ins Feld „Garen“ stellen, Sylvin und einen Eimer Wasser dazu: {Cooking.AshPerPotash} Sylvin und ein Liter geben eine Pottasche.");
    }

    // ---------------- Lexikon ----------------

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:erze-tief", Lexicon.Metals, "Silber, Nickel und die seltenen Minerale",
            LexiconPart.Text("Tiefer im Fels und in besonderen Gesteinen liegt mehr als Kupfer, Zinn und Eisen. Jedes hat seine Lieblingsgesteine, und die besten "
                + "brauchen einen harten Pickel."),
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
            LexiconPart.List("Zinnober gibt roten, Lapislazuli blauen Farbstoff.", "Sylvin kocht man wie Holzasche zu Pottasche.",
                "Olivin, Ilmenit und Bauxit gehören in Schamottesteine."),
            LexiconPart.Heading("Obsidian"),
            LexiconPart.Text("In Basalt nahe der Oberfläche liegt vulkanisches Glas. Man klopft es wie Feuerstein."),
            LexiconPart.Show(OreIds.ObsidianChunk, StoneAgeMaterials.Id(StoneAgeStuff.Obsidian, StoneAgePart.Knife)),
            LexiconPart.See("guide:legierungen", "guide:schamotte", "guide:prospektierhacke"));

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
            LexiconPart.Show(Metals.Ingot(Metal.BlackBronze), OreIds.ElectrumIngot, OreIds.CupronickelIngot, OreIds.MolybdochalkosIngot, OreIds.SilverSolder, OreIds.LeadSolder));

        yield return new LexiconPage("guide:schamotte", Lexicon.Metals, "Schamottesteine",
            LexiconPart.Text("Schamottesteine gibt es in drei Stufen. Sie bilden Mauern, die überall gelten, wo Feuerziegelmauern verlangt werden."),
            LexiconPart.List("Stufe 1: Feuerton, Quarz, Bauxit.", "Stufe 2: dazu Olivin.", "Stufe 3: dazu Olivin und Ilmenit."),
            LexiconPart.Text("Steht ein Zementations- oder Hochofen ganz aus Schamotte, hält sein Brennstoff 10, 20 oder 30 % länger; die schwächste Wand zählt."),
            LexiconPart.Recipes(OreIds.RawRefractory(1), OreIds.RawRefractory(2), OreIds.RawRefractory(3), OreIds.Wall(1)));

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
