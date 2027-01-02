using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;

namespace Selfcraft.Core.World;

/// <summary>Wie ein Marker heißt und aussieht, den die Taste N setzt.</summary>
public readonly record struct MarkLook(string Name, MarkIcon Icon, int Rgb);

/// <summary>
/// Regeln der Marker auf der Karte: Farben und Zeichen zur Auswahl, gültige Namen, und wie ein Marker heißt, den man mit der Taste N auf etwas
/// setzt. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static class MarkRules
{
    /// <summary>So nah beieinander (Blöcke) setzt die Taste N nicht zweimal dasselbe: Auf der Karte lägen die Marker übereinander.</summary>
    public const double SamePlace = 3;

    /// <summary>Bis zu dieser Entfernung vom Auge gilt die Taste N dem, was man anschaut.</summary>
    public const double Reach = 6;

    /// <summary>So viele Änderungen nimmt der Server auf einmal an, und so viele kommen je Sekunde dazu.</summary>
    public const double Burst = 10, PerSecond = 4;

    /// <summary>So tief unter der Oberfläche (Blöcke) und ohne freien Himmel gilt ein Ort als Höhle.</summary>
    public const int CaveDepth = 5;

    public const string DeathName = "Hier gestorben", HomeName = "Zuhause", CaveName = "Höhle", PlainName = "Marker";

    /// <summary>Farben zur Auswahl, auf Pergament und auf der farbigen Karte gut zu sehen.</summary>
    public static readonly (string Name, int Rgb)[] Colors =
    [
        ("Rot", 0xD8392B), ("Orange", 0xEF8A2A), ("Gelb", 0xF6D23A), ("Grün", 0x57B038), ("Türkis", 0x2FB5A5), ("Blau", 0x3C7FD9),
        ("Violett", 0x9A5BD0), ("Rosa", 0xEE7FB4), ("Braun", 0x9C6236), ("Weiß", 0xF4EFE2), ("Grau", 0x8D9096), ("Schwarz", 0x34333A),
    ];

    /// <summary>Name und gewöhnliche Farbe jedes Zeichens, in der Reihenfolge von <see cref="MarkIcon"/>.</summary>
    public static readonly (string Name, int Rgb)[] Icons =
    [
        ("Nadel", 0xD8392B), ("Zuhause", 0x3C7FD9), ("Höhle", 0x8D9096), ("Erz", 0xEF8A2A), ("Baum", 0x57B038), ("Wasser", 0x2FB5A5),
        ("Tier", 0x9C6236), ("Gefahr", 0xD8392B), ("Ruine", 0x9A5BD0), ("Truhe", 0xF6D23A), ("Feld", 0xF6D23A), ("Tod", 0xF4EFE2),
        ("Pilz", 0x9C6236), ("Blume", 0xEE7FB4), ("Schilf", 0x57B038), ("Beeren", 0xD8392B), ("Boden", 0x9C6236), ("Bienen", 0xF6D23A), ("Boot", 0x3C7FD9),
    ];

    /// <summary>Zeichen, die man selbst wählen darf: alle außer dem, das das Spiel beim Tod setzt.</summary>
    public static IEnumerable<MarkIcon> Choices => Enum.GetValues<MarkIcon>().Where(i => i != MarkIcon.Death);

    public static int ColorOf(MarkIcon icon) => Icons[(int)icon].Rgb;

    private static MarkLook Look(string name, MarkIcon icon) => new(name, icon, ColorOf(icon));

    /// <summary>Der Block unter seinem eigenen Namen, in einer der <see cref="Colors"/> (ohne Angabe: die gewöhnliche des Zeichens).</summary>
    private static MarkLook Own(ushort id, MarkIcon icon, string? color = null) =>
        new(BlockRegistry.Get(id).Name, icon, color is null ? ColorOf(icon) : Colors.First(c => c.Name == color).Rgb);

    /// <summary>Ein Name, wie er gespeichert werden darf: ohne Steuerzeichen, ohne Rand, höchstens <see cref="MapMark.MaxName"/> Zeichen.</summary>
    public static string CleanName(string? name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        var text = new System.Text.StringBuilder();
        foreach (var rune in name.EnumerateRunes())
        {
            if (rune == System.Text.Rune.ReplacementChar) continue; // halbe Zeichen
            string piece = System.Text.Rune.IsControl(rune) || System.Text.Rune.IsWhiteSpace(rune) ? " " : rune.ToString();
            if (piece == " " && (text.Length == 0 || text[^1] == ' ')) continue;
            if (text.Length + piece.Length > MapMark.MaxName) break;
            text.Append(piece);
        }
        return text.ToString().TrimEnd();
    }

    /// <summary>
    /// Welchen Block die Taste N meint: den angeschauten. Schaut man durch Wasser auf gewöhnlichen Grund, ist das Wasser gemeint. Null: nichts in Reichweite.
    /// </summary>
    public static BlockPos? Aim(IBlockAccess world, Vec3d eye, Vec3d look)
    {
        var hit = VoxelRaycast.Cast(world, eye, look, Reach, VoxelRaycast.IsSelectable, fit: true);
        if (hit is { } h && OfBlock(world.GetBlock(h.Block.X, h.Block.Y, h.Block.Z)) is not null) return h.Block;
        var water = VoxelRaycast.Cast(world, eye, look, Reach, BlockRegistry.IsLiquid);
        return water is { } w && (hit is null || w.Distance < hit.Value.Distance) ? w.Block : hit?.Block;
    }

    /// <summary>
    /// Name und Zeichen für einen Block, den man wiederfinden will: was etwas hergibt und nicht überall steht, dazu alle Pilze und Blumen. Null bei
    /// allem anderen (Gras, lose Steine, gewöhnlicher Boden und Fels, Wände). Was draußen steht und trotzdem keinen Namen bekommt, listet
    /// MapMarkTests mit dem Grund auf.
    /// </summary>
    public static MarkLook? OfBlock(ushort id)
    {
        if (id == BlockIds.Air) return null;
        ushort vein = Minerals.OreOfLoose(id) is var from and not 0 ? from : id; // lose Brocken stehen für das Lager darunter
        int ore = OreScan.KindOf(vein);
        if (ore >= 0) return new MarkLook(OreName(ore, vein), MarkIcon.Ore, OreScan.Kinds[ore].Rgb);
        if (id == Glazing.QuartzVein) return Own(id, MarkIcon.Ore, "Weiß"); // darin steckt manchmal Gold
        // Paket Ores: Erze und seltene Funde unter ihrem Namen; die übrigen neuen Gesteine sind ganze Schichten
        if (Content.OreIds.IsOreBlock(id) || id is Content.OreIds.BauxiteRock or Content.OreIds.Kimberlite or Content.OreIds.ObsidianRock) return Own(Content.GradedOres.BaseOf(id), MarkIcon.Ore);
        if (id == Content.OreIds.LooseObsidian) return Own(Content.OreIds.ObsidianRock, MarkIcon.Ore);
        // Paket Forage: Termitenhügel und Bambusschösslinge
        if (Content.Forage.ForageIds.IsMound(id)) return Look(BlockRegistry.Get(Content.Forage.ForageIds.Mound(false, false)).Name, MarkIcon.Hive);
        if (Content.Forage.ForageIds.IsShoot(id)) return Own(id, MarkIcon.Reed, "Grün");
        // Paket Flora: Saguaro (trägt Früchte), Rafflesie (selten) und Papyrus (wächst nach)
        if (Content.FloraIds.IsSaguaro(id)) return Own(Content.FloraIds.SaguaroStem, MarkIcon.Berry, "Rot");
        if (id is Content.FloraIds.Rafflesia or Content.FloraIds.RafflesiaBrown) return Own(Content.FloraIds.Rafflesia, MarkIcon.Flower, "Rot");
        if (id is Content.FloraIds.Papyrus or Content.FloraIds.PapyrusInWater or Content.FloraIds.PapyrusCut or Content.FloraIds.PapyrusCutInWater)
            return Own(Content.FloraIds.Papyrus, MarkIcon.Reed, "Grün");
        if (Nature.IsTule(id) || id == BlockIds.TuleRoot) return Own(BlockIds.Tule, MarkIcon.Reed, "Grün"); // gibt Dachstroh
        // Paket Orchard: ein Obstbaum heißt wie sein Baum
        if (Content.Orchard.FruitTrees.IsPart(id)) return Look(Content.Orchard.FruitTrees.Of(Content.Orchard.FruitTrees.KindOf(id)).Tree, MarkIcon.Tree);
        // Paket Pantry: Kaffee, Zuckerrohr und Kakao heißen in jeder Stufe gleich
        if (Content.PantryIds.PlantOf(id) is { } grows)
            return new MarkLook(Content.PantryPlants.NameOf(grows), grows switch { Content.PantryPlant.Coffee => MarkIcon.Berry, Content.PantryPlant.Cane => MarkIcon.Reed, _ => MarkIcon.Tree },
                Colors.First(c => c.Name == (grows switch { Content.PantryPlant.Coffee => "Rot", Content.PantryPlant.Cane => "Grün", _ => "Orange" })).Rgb);
        if (MoreCrystals.Is(id)) return Own(MoreCrystals.ItemOf(id), MarkIcon.Ore, MoreCrystals.TypeOf(id) switch { MoreCrystals.Rose => "Rosa", MoreCrystals.Smoky => "Grau", MoreCrystals.Quartz => "Weiß", MoreCrystals.Olivine => "Grün", _ => "Violett" });
        if (BlockIds.IsCrystal(id)) return Own(id, MarkIcon.Ore, Content.GlazeIds.IsRoseCrystal(id) ? "Rosa" : Content.GlazeIds.IsCrystal(id) ? "Grau"
            : id is BlockIds.Quartz or BlockIds.QuartzHanging ? "Weiß" : "Violett");
        if (Content.RelicIds.IsFossil(id)) return new MarkLook("Fossilien", MarkIcon.Ore, Colors.First(c => c.Name == "Weiß").Rgb); // Paket Relics
        if (id == BlockIds.FlintVein) return Own(id, MarkIcon.Ore, "Grau");
        if (Sleeping.Is(id)) return Look(HomeName, MarkIcon.Home);
        if (ContainerRules.IsVariant(ContainerRules.KindOf(id)) || ContainerRules.KindOf(id) is ContainerKind.Chest or ContainerKind.Vessel or ContainerKind.ReedBasket or ContainerKind.Barrel or ContainerKind.InputChest or ContainerKind.OutputChest or ContainerKind.Fridge or ContainerKind.Cupboard
            or ContainerKind.Freezer or ContainerKind.Tank or ContainerKind.IceChest or ContainerKind.IceCabinet or ContainerKind.LargeChest or ContainerKind.Crate or ContainerKind.TreasureChest or ContainerKind.HouseCabinet or ContainerKind.HouseSmallCabinet)
            return Look(BlockRegistry.Get(id).Name.Split(" (")[0], MarkIcon.Chest); // „Kühlschrank (kühlt)“: Der Zustand gehört nicht in den Namen
        if (Angling.IsTrap(id)) return Look(BlockRegistry.Get(BlockIds.FishTrap).Name, MarkIcon.Water);
        // Paket Chemistry: Borax und Alaun, der lose Brocken steht für das Lager darunter
        if (id is Content.Chemistry.ChemistryBlocks.BoraxOre or Content.Chemistry.ChemistryBlocks.LooseBorax) return Own(Content.Chemistry.ChemistryBlocks.BoraxOre, MarkIcon.Ore);
        if (id is Content.Chemistry.ChemistryBlocks.AlumOre or Content.Chemistry.ChemistryBlocks.LooseAlum) return Own(Content.Chemistry.ChemistryBlocks.AlumOre, MarkIcon.Ore);
        if (Waterlife.IsReefRock(id) || Waterlife.IsCoral(id)) return new MarkLook("Korallenriff", MarkIcon.Water, Colors.First(c => c.Name == "Rosa").Rgb);
        if (id is BlockIds.Vent or BlockIds.VentStone) return new MarkLook(BlockRegistry.Get(BlockIds.Vent).Name, MarkIcon.Water, Colors.First(c => c.Name == "Orange").Rgb);
        // Paket Modes: das Becken einer heißen Quelle samt Sinter und Bakterienmatte am Rand
        if (id is Content.Modes.ModeBlocks.HotWater or Content.Modes.ModeBlocks.Sinter or Content.Modes.ModeBlocks.Mat || Nature.IsMat(id))
            return new MarkLook("Heiße Quelle", MarkIcon.Water, Colors.First(c => c.Name == "Orange").Rgb);
        if (BlockRegistry.IsLiquid(id)) return Look(BlockRegistry.Get(BlockIds.Water).Name, MarkIcon.Water);
        id = Nature.PlainLeaves(id); // verzweigtes Laub heißt wie sein Baum
        if (Trees.IsLog(id) || Trees.IsLeaves(id)) return Look(Trees.DefOf(id)?.Name ?? "Baum", MarkIcon.Tree); // gesetzte Stämme sind eine Wand
        if (Farming.CropOf(id) is { } crop) return Look(crop.Name, MarkIcon.Field);
        if (Pumpkins.IsFruit(id) || Pumpkins.IsVine(id)) return Look(Farming.Pumpkin.Name, MarkIcon.Field);
        if (Soil.IsFarmland(id)) return Look("Acker", MarkIcon.Field);
        if (id is BlockIds.BerryBush or BlockIds.BerryBushRipe) return Own(BlockIds.BerryBush, MarkIcon.Berry);
        if (BerryBushes.KindOf(id) is { } bush) return new MarkLook(bush.Bush, MarkIcon.Berry, Colors.First(c => c.Name == bush.Mark).Rgb); // so heißt und leuchtet er wie seine Beeren
        if (id is BlockIds.GrapeVine or BlockIds.GrapeVineRipe) return Own(BlockIds.GrapeVine, MarkIcon.Berry, "Violett");
        if (id == BlockIds.PricklyPear) return Own(id, MarkIcon.Berry, "Orange"); // seine Früchte sind das Obst der Wüste
        if (Facings.Base(id) is BlockIds.WildHive) return Own(BlockIds.WildHive, MarkIcon.Hive);
        if (Bees.IsSkep(id)) return Own(BlockIds.Skep, MarkIcon.Hive, "Orange");
        if (Hives.Is(id) || AutoHives.Is(id)) return Own(Modern.ItemOf(id), MarkIcon.Hive, "Orange");
        if (id == BlockIds.BeeSwarm) return Own(id, MarkIcon.Hive);
        if (Mushrooms.Of(id) is { } shroom) return Own(shroom.Id, MarkIcon.Mushroom, ShroomLore.Here.Effect(shroom) is { } e && (e.Toxic || e.Heady) ? "Rot" : "Braun"); // Rot warnt vor dem, was man als giftig oder berauschend kennt
        if (id == BlockIds.GlowShroom) return Own(id, MarkIcon.Mushroom, "Türkis");
        if (FlowerColor(id) is { } color) return Own(id == BlockIds.WaterLilyBloom ? BlockIds.WaterLily : id, MarkIcon.Flower, color);
        if (WildStuffs.IsCutCattail(id)) id = BlockIds.Cattail;
        if (BlockIds.IsReed(id)) return Own(id, MarkIcon.Reed);
        if (id == BlockIds.Clay) return Own(id, MarkIcon.Ground, "Blau");
        if (id == BlockIds.RedClay) return Own(id, MarkIcon.Ground, "Orange");
        if (id == MoreEarth.FireClay) return Own(id, MarkIcon.Ground, "Weiß");
        if (BlockIds.IsPeat(id)) return Own(BlockIds.Peat, MarkIcon.Ground, "Braun");
        if (Soil.Tier(id) == RichTier) return new MarkLook($"Fruchtbarer Boden ({Soil.Percent(RichTier)} %)", MarkIcon.Ground, Colors.First(c => c.Name == "Schwarz").Rgb);
        return null;
    }

    /// <summary>Nur die beste Stufe des gewachsenen Bodens ist einen Marker wert: Sie liegt in kleinen Flecken auf etwa 3 % des Landes, die zweitbeste auf gut 30 %.</summary>
    public const int RichTier = Soil.Tiers - 1;

    /// <summary>Farbe des Markers für eine Blume, wie sie auf der Wiese aussieht; null, wenn der Block keine ist.</summary>
    private static string? FlowerColor(ushort id) => id switch
    {
        BlockIds.Flower0 => "Rot",          // Mohn
        BlockIds.Flower0 + 1 => "Blau",     // Kornblume
        BlockIds.Flower0 + 2 => "Weiß",     // Margerite
        BlockIds.Flower0 + 3 => "Gelb",     // Hahnenfuß
        HealingHerbs.LavenderBlock => "Violett",
        HealingHerbs.YarrowBlock => "Rosa", // Schafgarbe: weiß wie die Margerite, als Heilkraut soll man sie unterscheiden
        BlockIds.Heather => "Violett",
        BlockIds.Broom => "Gelb",
        BlockIds.Bromeliad => "Rosa",
        BlockIds.WaterLily or BlockIds.WaterLilyBloom => "Weiß",
        BlockIds.YellowLily => "Gelb",
        _ => Content.WildFlowers.Of(id)?.MapColor,
    };

    /// <summary>Name eines Erzes ohne seine Güte und ohne „(im Gestein)“: Der Marker steht für das ganze Lager. Malachit heißt Malachit, nicht Kupfererz.</summary>
    private static string OreName(int kind, ushort id) =>
        BlockRegistry.Get(kind < Ores.Kinds ? Ores.Block(kind, OreGrade.Medium, Minerals.VariantOf(id))
            : Ores.Of(id) is var (late, _) ? Ores.Block(late, OreGrade.Medium, Minerals.VariantOf(id)) : Content.GradedOres.BaseOf(id)).Name.Split(" (")[0];

    /// <summary>Name und Zeichen für ein Tier, Monster, Boot oder einen Karren; null, wenn dort nichts steht, das man sich merkt.</summary>
    public static MarkLook? OfEntity(EntityKind kind, ushort item)
    {
        if (kind == EntityKind.Boat) return item < Boats.All.Length ? Look(Boats.Get((BoatKind)item).Name, MarkIcon.Boat) : null;
        if (kind == EntityKind.Cart) return Look(ItemRegistry.Get(ItemIds.Cart).Name, MarkIcon.Pin);
        if (Creatures.IsWagon(kind)) return Look(Wagons.Get(kind == EntityKind.MineLoco ? WagonKind.Loco : WagonKind.Cart).Name, MarkIcon.Pin);
        if (!Creatures.IsCreature(kind) || Creatures.TryGet(kind) is not { } def) return null;
        return Look(def.Name, def.Category == CreatureCategory.Passive ? MarkIcon.Animal : MarkIcon.Danger);
    }

    private static readonly Lazy<HashSet<string>> Given = new(() =>
    [
        DeathName, HomeName, CaveName, .. Content.Trade.TraderLists.MarkNames, Content.Trade.TraderLists.TreasureMark, Content.Explore.ExploreIds.MarkName, .. BlockRegistry.All.Where(b => b is not null).Select(b => OfBlock(b.Id)?.Name).OfType<string>(),
        .. Enum.GetValues<EntityKind>().SelectMany(k => Enumerable.Range(0, k == EntityKind.Boat ? Boats.All.Length : 1).Select(i => OfEntity(k, (ushort)i)?.Name)).OfType<string>(),
    ]);

    /// <summary>Vergibt das Spiel diesen Namen selbst („Hier gestorben“, „Kupferkies“, „Marker 7“)?</summary>
    public static bool IsGiven(string name) => Given.Value.Contains(name) || name.StartsWith(PlainName + " ", StringComparison.Ordinal) && int.TryParse(name.AsSpan(PlainName.Length + 1), out _);

    /// <summary>„Marker 7“: eins mehr als die höchste Nummer, die es unter <paramref name="marks"/> schon gibt.</summary>
    public static MarkLook Plain(IEnumerable<MapMark> marks)
    {
        int last = 0;
        foreach (var m in marks)
            if (m.Name.StartsWith(PlainName + " ", StringComparison.Ordinal) && int.TryParse(m.Name.AsSpan(PlainName.Length + 1), out int n) && n < 1_000_000)
                last = System.Math.Max(last, n);
        return Look($"{PlainName} {last + 1}", MarkIcon.Pin);
    }
}
