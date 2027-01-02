using Selfcraft.Core.Entities;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>
/// Die Seiten zu Gegenständen und Blöcken: eine je Eintrag der Liste (<see cref="ItemCatalog.Listed"/>), ganz aus den Spieldaten
/// (Werte, Beschreibung, Fundort, Herstellung, Verwendung, Artikel dazu). Dazu, welche Seite zu einem Block gehört, und die Suche.
/// </summary>
public static partial class Lexicon
{
    private static HashSet<ushort>? _listed;

    private static HashSet<ushort> Listed => _listed ??= ItemCatalog.Listed.Select(d => d.Id).ToHashSet();

    private static IEnumerable<LexiconPage> ItemPages() => ItemCatalog.Listed.Select(ItemPage);

    private static LexiconPage ItemPage(ItemDef d)
    {
        if (RuinChests.Is(d.Id)) return RuinChestPage(d); // Alte Truhe: eigene Seite mit der Beute je Epoche (RuinChestPage.cs)
        var parts = new List<LexiconPart>();
        var values = Values(d);
        if (values.Count > 0) parts.Add(LexiconPart.Table(["Eigenschaft|Wert", .. values]));

        string source = ItemCatalog.Source(d.Id);
        bool explains = ItemCatalog.Explains(d.Id);
        var about = ItemCatalog.OtherUses(d.Id).Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(l => !InTable(d, l)).ToList();
        if (d.Heal is not null && !Farming.IsPerishable(d.Id)) about.Add(HealKeeps(d.Id)); // warum es sich hält (Guides.HealSpoil.cs)
        if (explains && source.Length > 0) about.Insert(0, source);
        if (about.Count > 0) parts.AddRange([LexiconPart.Heading("Beschreibung"), LexiconPart.List([.. about])]);
        if (!explains && source.Length > 0) parts.AddRange([LexiconPart.Heading("Fundort und Gewinnung"), LexiconPart.Text(source)]);
        if (ItemCatalog.RecipesFor(d.Id).Any() || ItemCatalog.ProcessesFor(d.Id).Any())
            parts.AddRange([LexiconPart.Heading("Herstellung"), LexiconPart.Recipes(Shapes.Is(d.Id) ? ShapeItems.Examples(d.Id) : [d.Id])]);
        if (GunItems.Of(d.Id) is not null) parts.AddRange([LexiconPart.Heading("Reihenfolge der Fertigung"), LexiconPart.List(GunMaking(d.Id))]);
        if (ItemCatalog.RecipesUsing(d.Id).Any() || ItemCatalog.ProcessesUsing(d.Id).Any())
            parts.AddRange([LexiconPart.Heading("Verwendet für"), LexiconPart.Uses(d.Id)]);
        string[] see = GuidesNaming(d);
        if (see.Length > 0) parts.AddRange([LexiconPart.Heading("Siehe auch"), LexiconPart.See(see)]);
        string title = d.Id == BlockIds.CoalOre ? d.Name + " (im Gestein)" : ItemCatalog.EntryName(d.Id); // der Block heißt wie das, was er gibt
        ushort[] family = [.. ItemCatalog.Family(d.Id)];
        return new LexiconPage(ItemPageId(d.Id), Things, title, parts, family.Length > 0 ? family : [d.Id]);
    }

    /// <summary>Die Zeilen der Wertetabelle („Name|Wert“).</summary>
    private static List<string> Values(ItemDef d)
    {
        var rows = new List<string>();
        void Row(string name, string value) => rows.Add($"{name}|{value}");

        Row("Stapel", d.MaxStack > 1 ? $"bis {d.MaxStack}" : "nicht stapelbar");
        if (!d.Key.EndsWith("_liquid")) Row("Im Wasser", WaterWeight.Of(d.Id) switch { WaterBehavior.Floats => "schwimmt", WaterBehavior.Sinks => "geht unter", _ => "sinkt langsam" });
        rows.AddRange(GunRows(d.Id)); // Schusswaffen, ihre Teile und Patronen (Guides.Guns.Making.cs)
        if (d.Food is { } food)
        {
            // Bei Mahlzeiten, belegtem Brot und Pastete steht die Menge im Stück selbst
            if (Sandwiches.IsBreadFood(d.Id) || Cooking.IsMeal(d.Id) || d.Id == ItemIds.PieSlice) Row("Sättigung", "je nach Zutaten");
            else
            {
                Row("Sättigung", food.Satiety > 0 ? $"+{food.Satiety:0}" : "roh nicht essbar");
                if (Drinks.ByCup(d.Id) is not { NoNutrition: true }) Row("Nährstoffgruppe", ItemRegistry.FoodGroupNames[(int)food.Group]);
            }
        }
        if (Mushrooms.Of(d.Id) is { } shroom)
        {
            var effect = ShroomLore.Here.Effect(shroom);
            if (effect is null) Row("Wirkung", "unbekannt");
            if (effect is { Toxic: true } toxic) Row("Gift", $"nimmt {toxic.Harm:0.#} Leben in {Mushrooms.EffectSeconds:0} s");
            if (effect is { Heady: true } heady) Row("Rausch", $"{System.Math.Min(1, heady.High) * 100:0} %");
        }
        if (Farming.ShelfLifeDays(d.Id) is var days and > 0 && !Wrapping.Is(d.Id) && !Content.PreserveIds.IsFilled(d.Id)) Row("Hält sich", $"{days:0.#} Spieltage (kühl gelagert länger)");
        else if (d.Heal is not null) Row("Hält sich", "verdirbt nicht"); // Heilmittel, das sich hält: der Grund steht unter „Beschreibung“ (HealKeeps)
        if (d.Tool is { Kind: not (ToolKind.Mold or ToolKind.Pan) } tool)
        {
            if (tool.Kind is ToolKind.Pickaxe or ToolKind.Axe or ToolKind.Shovel or ToolKind.Hammer or ToolKind.Saw) Row("Stufe", $"{tool.Tier}");
            if (tool.Kind is ToolKind.Pickaxe or ToolKind.Axe or ToolKind.Shovel or ToolKind.Knife or ToolKind.Scythe or ToolKind.Saw && tool.Speed != 1)
                Row("Abbautempo", $"× {tool.Speed:0.##}");
            if (tool.Damage > ItemRegistry.FistDamage) Row("Schaden", $"{tool.Damage:0.##}");
            if (tool.Damage > ItemRegistry.FistDamage && tool.Kind is not (ToolKind.Bow or ToolKind.Crossbow))
                Row("Schadensart", DamageTypes.Name(DamageTypes.Of(tool)));
            if (tool.Damage > ItemRegistry.FistDamage && tool.Kind is not (ToolKind.Bow or ToolKind.Crossbow))
            {
                Row("Schadensstufe", $"{tool.Blow.Level}");
                Row("Reichweite im Kampf", $"{tool.Blow.Reach:0.##} Blöcke");
                Row("Ein Schwung", $"{tool.Blow.Seconds:0.##} s, trifft nach {tool.Blow.Hit:0.##} s");
            }
            if (Shields.NeedsBothHands(d.Id)) Row("Hände", "braucht beide");
        }
        if (d.Heal is { } heal)
        {
            // Heilmittel: was es bringt, wie lange man es anwendet (der Artikel „Heilmittel und Verarzten“ erklärt, wie)
            if (heal.Instant > 0) Row("Heilt sofort", $"{heal.Instant:0.#} Leben");
            if (heal.Over > 0) Row("Heilt über Zeit", $"{heal.Over:0.#} Leben in {heal.Seconds:0} s");
            Row("Dauer der Anwendung", $"{heal.UseSeconds:0.#} s");
            if (heal.Warmth > 0) Row("Wärmt um", $"{heal.Warmth:0.#} °C");
            if (heal.Alcohol > 0) Row("Rausch", $"{heal.Alcohol * 100:0} von 100 (Wein {Drinks.FermentedAlcohol * 100:0}, Wodka {Drinks.DistilledAlcohol * 100:0})");
            if (heal.Uses > 1) Row("Anwendungen", $"{heal.Uses}");
            if (heal.Leftover != 0 && ItemRegistry.Exists(heal.Leftover)) Row("Bleibt übrig", ItemRegistry.Get(heal.Leftover).Name);
            Row("Epoche", RuinChests.EpochName(heal.Epoch));
        }
        if (Hunting.LauncherOf(d.Id) is { Gun: null, Powered: false } bow)
        {
            Row("Schaden", $"{bow.Power:0.##}, dazu der Zuschlag des Geschosses");
            Row("Beste Genauigkeit", $"{Aiming.Best(bow.Accuracy) * 100:0.#} %");
        }
        if (Hunting.ProjectileOf(d.Id) is { } shot && d.Tool is null)
        {
            Row("Schaden", Hunting.AddsToBow(shot.Kind) ? $"{Hunting.Signed(shot.Shot.Damage)} zum Bogen oder zur Armbrust" : $"{shot.Shot.Damage:0.##}");
            Row("Schadensstufe", $"{shot.Shot.Level}");
            Row("Schadensart", DamageTypes.Name(DamageTypes.Of(shot.Kind)));
        }
        if (d.Armor is { } armor)
        {
            if (armor.Protection > 0) Row("Schutz", $"{armor.Protection * 100:0} %");
            if (armor.Warmth > 0) Row("Wärme", $"+{armor.Warmth:0.#} °C");
            if (ArmorRules.SlotOf(d.Id) is var slot and >= 0) Row("Feld", ArmorRules.SlotName(slot));
        }
        if (d.Part is { } part)
        {
            // Rüstungs-Baukasten: was dieses eine Teil an seiner Stelle abhält und was es seinen Träger kostet
            ItemStack[] alone = [new(d.Id, 1)];
            var zone = ArmorParts.Zone(part.Spot);
            Row("Stelle", $"{ArmorParts.SpotName(part.Spot)} ({ArmorRules.SlotName((int)zone)})");
            Row("Bauart", ArmorParts.FormName(part.Form));
            if (!ArmorParts.OnHelm(part.Spot)) Row("Schicht", ArmorParts.LayerName(part.Layer));
            Row("Material", ArmorParts.StuffName(part.Stuff));
            // was auf dem Ständer mindestens darunter stecken muss (ArmorParts.CanPlace)
            if (ArmorParts.OnHelm(part.Spot)) Row("Braucht darunter", "einen Helm");
            else if (ArmorParts.OverMail(part.Form, part.Spot)) Row("Braucht darunter", "Polster und Kette");
            else if (part.Form != ArmorForm.Padding && ArmorParts.NeedsPadding(part.Form)) Row("Braucht darunter", "Polster");
            if (part.Form == ArmorForm.Visor) Row("Schutz", ArmorText.VisorText);
            else if (part.Form != ArmorForm.Crest)
            {
                var guard = ArmorParts.GuardOf(part.Form, part.Stuff);
                Row("Schutz an dieser Stelle", $"{guard.Share * 100:0.#} %");
                foreach (var type in DamageTypes.All) // jede Bauart hält die drei Arten verschieden aus
                    Row($"Schutz gegen {DamageTypes.Name(type)}", $"{ArmorText.OfPart(part)[type] * 100:0.#} %");
                Row("Abzug", $"{guard.Flat:0.##} Schaden je Treffer");
                Row("Schutzstufe", $"{guard.Level}");
            }
            if (ArmorParts.PieceWarmth(alone, zone) is var warm and > 0) Row("Wärme", $"+{warm:0.#} °C");
            if (ArmorParts.PieceLoad(alone, zone) is var load and > 0) Row("Bremst um", $"{load * 100:0.#} %");
            if (ArmorParts.RepairItem(part) is var mend and > 0) Row("Flicken mit", ItemRegistry.Get(mend).Name);
        }
        if (d.Shield is { } shield)
        {
            Row("Fängt ab", $"{shield.Flat:0.#} Schaden je Schlag");
            Row("Fängt vom Geschoss ab", $"{shield.FlatShot:0.#} Schaden");
            if (shield.Walk < 1) Row("Tempo beim Blocken", $"{shield.Walk * 100:0} %");
        }
        if (ElectricItems.IsPowered(d.Id)) // zerbricht nicht, wird leer
        {
            Row("Ladung", OutfitItems.ChargeText(d.Id) ?? (d.Tool is null ? $"{(d.Durability - 1) / 60} min in Betrieb" : $"{d.Durability} Schläge"));
            Row("Leer aufladen", $"{d.Durability / ElectricItems.ChargePerSecond:0} s bei vollem Strom");
        }
        else if (d.Durability > 0 && d.Heal is null && d.Tool?.Kind is not ToolKind.Pan && d.Part?.Form != ArmorForm.Crest) // Zier nutzt sich nicht ab; Anwendungen stehen oben
            Row("Haltbarkeit", $"{WearRules.Lasts(d.Durability)}");
        if (Hardening.MetalOf(d.Id) is { } metal && d.Tool is { } hardens)
            Row("Gehärtet", $"mit Feuerton hält {WearRules.Lasts(Hardening.ToolIn(hardens, metal, 0, 1).Durability)}, ohne Ton {Hardening.Gain(metal) * 100:0} % schärfer");
        return rows;
    }

    /// <summary>Steht die Zeile schon in der Wertetabelle?</summary>
    private static bool InTable(ItemDef d, string line) =>
        d.Food is not null && line.StartsWith("Essbar (+", StringComparison.Ordinal)
        || d.Tool is not null && line.StartsWith("Im Nahkampf:", StringComparison.Ordinal);

    /// <summary>Die Artikel, die den Gegenstand nennen: zuerst die über ihn, dann die ihn zeigen oder beim Namen nennen.</summary>
    private static string[] GuidesNaming(ItemDef d) => Guides.Where(p => p.About.Contains(d.Id))
        .Concat(Guides.Where(p => p.Parts.Any(x => x.Ids.Contains(d.Id) || x.Kind != PartKind.See && x.Lines.Any(l => Mentions(l, d.Name)))))
        .Select(p => p.Id).Distinct().ToArray();

    /// <summary>Kommt der Name als eigenes Wort vor („Ei“ nicht in „Eisen“)?</summary>
    public static bool Mentions(string text, string name)
    {
        for (int i = text.IndexOf(name, StringComparison.Ordinal); i >= 0; i = text.IndexOf(name, i + 1, StringComparison.Ordinal))
            if ((i == 0 || !char.IsLetter(text[i - 1])) && (i + name.Length == text.Length || !char.IsLetter(text[i + name.Length])))
                return true;
        return false;
    }

    // ---------------- Welche Seite gehört zu einem Block? ----------------

    /// <summary>
    /// Zu welchem Gegenstand ein Block in der Welt gehört (für die Hilfe zum Blickziel): gedrehte, brennende und gewachsene Blöcke
    /// zu dem, was man dafür in der Hand hat. Feuerstelle, Brenngrube und Feuerholzstapel gibt es nicht als Gegenstand; sie bleiben
    /// (bzw. ihre Zustände werden) der Block, unter dem die Artikel sie führen. Auch Gegenstände gehen: Was in der Liste steht, bleibt.
    /// 0, wenn es nichts zu zeigen gibt.
    /// </summary>
    public static ushort ItemFor(ushort block)
    {
        if (!ItemRegistry.Exists(block)) return 0;
        if (Listed.Contains(block)) return block;
        ushort known = Canonical(block);
        if (Listed.Contains(known) || known is BlockIds.Campfire or BlockIds.PitKiln or BlockIds.FirewoodPile || Wrecks.Is(known)) return known;
        ushort drop = ItemRegistry.IsBlockId(block) ? BlockRegistry.Get(block).Drop : (ushort)0; // sonst: was er beim Abbauen gibt
        return Listed.Contains(drop) ? drop : (ushort)0;
    }

    private static ushort Canonical(ushort id)
    {
        if (WoodVariants.Of(id) > 0) return Canonical(WoodVariants.Oak(id)); // eine Seite für alle Hölzer
        if (Clays.Of(id) > 0) return Canonical(Clays.Base(id)); // und eine für alle Tonfarben
        if (Lanterns.Has(id)) return Lanterns.EntryOf(id); // und eine für alle Laternen, eine für die kleinen
        if (MoreSands.IsSand(id)) return BlockIds.Sand; // Sand und Kies: eine Seite für alle Gesteine
        if (MoreSands.IsCleanGravel(id)) return BlockIds.Gravel;
        if (!ItemRegistry.IsBlockId(id))
        {
            if (Forging.PieceMetal(id) is { } metal) return ToolMaterials.Id(metal, MaterialPart.Ingot); // angefangenes Schmiedestück: die Seite seines Barrens
            if (CrystalOres.KindOf(id) is var (crystal, _)) return CrystalOres.Of(crystal, OreGrade.Medium);
            if (OreLumps.Is(id)) return OreLumps.InGrade(id, OreGrade.Medium);
            return Liquid(id);
        }
        if (!Content.PipeIds.IsTap(id)) id = StorageParts.Base(id);
        if (RuinChests.Is(id)) return RuinChests.PageItem; // alle zwölf alten Truhen: eine Seite
        if (Wrecks.Is(id)) return Wrecks.First(id); // Trümmer: je Art ein Stück, sie stehen alle auf einer Seite (Guides.Wrecks.cs)
        if (Clutter.Is(id)) return Clutter.EntryOf(id); // Ruinen-Zierat: je Sorte eine Seite
        if (Chiseled.Is(id)) id = Chiseled.MaterialOf(id);

        // Baustellen und Zustände der Feuer am Boden
        if (id is BlockIds.CampfireLit or BlockIds.CampfireEmbers || Firepits.IsBuild(id) || id == BlockIds.PitFire || Blazes.Is(id)) return BlockIds.Campfire;
        if (id is BlockIds.PitKilnLit or BlockIds.KilnGrass or BlockIds.KilnSticks or BlockIds.GroundStorage) return BlockIds.PitKiln;
        if (id == BlockIds.CharcoalPile || Charring.IsCoal(id)) return ItemIds.Charcoal;
        if (GroundPiles.IsPlace(id)) return BlockIds.PitKiln; // wie alles Abgestellte
        if (id == BlockIds.CharcoalPitLit || Piles.Is(id)) return BlockIds.FirewoodPile;

        if (Soil.IsGrass(id) || Soil.IsFarmland(id)) return Soil.Dirt(Soil.Tier(id));
        if (DeadWood.Is(id)) return DeadWood.DryLog; // abgestorbene Bäume
        if (Meadow.IsFloor(id)) return Soil.Dirt(Meadow.FloorTier);
        if (Meadow.IsElevatorPart(id)) return Meadow.ElevatorItem(id);
        if (Anvils.Is(id)) return Anvils.Base(id);
        if (Content.FurnishIds.Is(id)) return Content.FurnishIds.ItemOf(id); // Paket Furnish
        if (Content.HomeIds.Is(id)) return Content.HomeIds.ItemOf(id); // Paket Homeware
        if (Content.HandIds.ItemOf(id) is var hand and not 0) return hand; // Paket Handcraft
        if (Content.HouseIds.Is(id)) return Content.HouseIds.ItemOf(id); // Paket House
        if (Content.SnuffedLamps.Is(id)) return ItemFor(Content.SnuffedLamps.Lit(id));
        if (Content.GardenIds.ItemOf(id) is var garden and not 0) return garden; // Paket Garden
        if (Content.EpochIds.Is(id)) return Content.EpochIds.ItemOf(id); // Paket Epochs
        if (Content.SteelIds.Is(id)) return Content.SteelIds.ItemOf(id); // Paket Steel
        if (Content.SpanIds.Is(id)) return Content.SpanIds.ItemOf(id); // Paket Spans
        if (Content.LeisureIds.Is(id)) return Content.LeisureIds.ItemOf(id); // Paket Leisure
        if (Content.KilnIds.Is(id)) return Content.KilnIds.ItemOf(id); // Paket Kiln
        if (Content.HearthIds.Is(id)) return Content.HearthIds.ItemOf(id); // Paket Hearth
        if (Content.MusicIds.Is(id)) return Content.MusicIds.ItemOf(id); // Paket Music
        if (Content.PantryIds.Is(id)) return Content.PantryIds.PageOf(id); // Paket Pantry
        if (Content.DyeingIds.PageOf(id) is var dyer and not 0) return dyer; // Paket Dyeing
        if (Content.PreserveIds.Is(id)) return Content.PreserveIds.ItemOf(id); // Paket Preserves
        if (Content.PipeIds.Is(id)) return Content.PipeIds.ItemOf(id); // Paket Pipeline
        if (Content.GameIds.Is(id)) return Content.GameIds.ItemOf(id); // Paket Games
        if (Content.RelicIds.Is(id)) return Content.RelicIds.ItemOf(id); // Paket Relics
        if (Content.StudioIds.ItemOf(id) is not 0 and var studio) return studio; // Paket Writing: Kamera, Presse, Rahmen
        if (Content.Animals.PetIds.Is(id)) return Content.Animals.PetIds.ItemOf(id); // Paket Animals
        if (Content.SkyIds.IsBlock(id)) return Content.SkyIds.ItemOf(id); // Paket Weather: Himmel
        if (Doors.IsDoor(id)) return Doors.Base(id);
        if (Fences.IsPart(id)) return ItemCatalog.EntryOf(id);
        if (Gates.Is(id)) return Gates.ItemOf(id);
        if (BigGates.Is(id)) return BigGates.Item(0, BigGates.IsHinge(id) ? BigGates.SizeOf(id) : GateSize.Square); // eine Seite je Größe, für alle Hölzer
        id = Content.GradedOres.BaseOf(id); // die Güten eines Erzes teilen sich eine Seite
        if (Minerals.VariantOf(id) is not OreVariant.Common and var variant) return Minerals.Block(variant, OreGrade.Medium); // Malachit, Limonit, Magnetit: eine Seite je Gestalt
        if (Rocks.IsWorldOnly(id)) return BlockRegistry.Get(id).Drop; // Findling: sein Gestein; Geröll und lose Steine: Steinbrocken
        if (Content.TrophyIds.IsLaidHay(id)) return Content.TrophyIds.Hay; // Paket Deko
        if (Nature.ItemOf(id) is var natural && natural != id) return natural;
        if (Modern.Is(id)) return Modern.ItemOf(id);
        if (Built.Is(id)) return ItemCatalog.EntryOf(id);
        if (ArmorStands.Is(id)) return BlockIds.ArmorStand;
        if (Rotors.Is(id)) return Rotors.ItemOf(id);
        if (Stowage.Is(id)) return Stowage.IsCrate(id) ? Stowage.Crate : Stowage.ItemOf(id); // Paket Chests
        if (PowerNet.IsAxle(id)) return BlockIds.Axle;
        if (PowerNet.IsGear(id)) return BlockIds.AngledGear;
        if (PowerNet.IsBrake(id)) return BlockIds.Brake;
        if (PowerNet.IsTransmission(id)) return BlockIds.Transmission;
        if (id == BlockIds.ClutchEngaged) return BlockIds.Clutch;
        if (Belt.IsSlope(id)) return Belt.KindOf(id)!.Belt;
        if (Sleeping.Of(id) is { } bed) return bed.Item;
        if (Lamps.IsWallTorch(id)) id = Lamps.TorchState(id);
        if (id == BlockIds.TorchBurnedOut) return BlockIds.Torch;
        if (Lamps.Of(id) is { } lamp) return lamp.First;
        if (Lamps.IsOilMounted(id)) return BlockIds.OilLamp;
        if (Stoves.Of(id) is { } stove) return stove.First;

        // Pflanzen, Loses, Bäume, Erze
        if (id is BlockIds.BerryBush or BlockIds.BerryBushRipe) return ItemIds.Berries;
        if (BerryBushes.KindOf(id) is { } bush) return BerryItems.BerryOf(bush);
        if (Pumpkins.IsVine(id) || Pumpkins.IsFruit(id)) return ItemIds.Pumpkin;
        if (Farming.CropOf(id) is { } crop)
            return crop == Farming.Wheat ? ItemIds.Wheat : crop == Farming.Flax ? ItemIds.FlaxFibers
                : crop == Farming.Pumpkin ? ItemIds.Pumpkin : crop.Produce;
        if (LaidLogs.IsPeeled(id)) return LaidLogs.ItemOf(id);
        if (Trees.IsPlacedLog(id) && Trees.DefOf(id) is { } tree) return tree.Log;
        if (Ores.Of(id) is var (ore, _)) return Ores.Block(ore, OreGrade.Medium);

        return Facings.Base(id) switch
        {
            BlockIds.ClayOvenLit or BlockIds.ClayOvenHot => BlockIds.ClayOven,
            BlockIds.FruitPressHalf or BlockIds.FruitPressDown => BlockIds.FruitPress,
            BlockIds.StillBoiling => BlockIds.Still,
            BlockIds.SkepFull => BlockIds.SkepBees,
            BlockIds.WildHive => ItemIds.Honeycomb,
            BlockIds.Vine => ItemIds.VineStrand,
            _ when WildStuffs.IsResinLog(id) => ItemIds.Resin,
            BlockIds.CattailCut or BlockIds.CattailCutInWater => ItemIds.CattailRoot,
            BlockIds.GrapeVineRipe => BlockIds.GrapeVine,
            _ when Content.Forage.ForageIds.IsMound(id) => Content.Forage.ForageIds.Termites,
            _ when Content.Forage.ForageIds.IsRotten(id) => Content.Forage.ForageIds.Grubs,
            BlockIds.TallGrass or BlockIds.TallGrassCut or BlockIds.SavannaGrass => ItemIds.DryGrass,
            BlockIds.LooseSticks => ItemIds.Stick,
            BlockIds.LooseFlint or BlockIds.FlintVein => ItemIds.Flint,
            BlockIds.LooseStones => ItemIds.StoneChunk,
            BlockIds.LooseCopper => ItemIds.CopperNugget,
            BlockIds.LooseTin => ItemIds.Cassiterite,
            BlockIds.LooseIron => ItemIds.IronOreChunk,
            BlockIds.Clay => ItemIds.ClayBall,
            BlockIds.RedClay => ItemIds.RedClayBall,
            MoreEarth.FireClay => ItemIds.FireClay,
            BlockIds.Peat or BlockIds.SparsePeat => ItemIds.PeatPiece,
            BlockIds.TreeSeedling or BlockIds.Sapling => ItemIds.OakSeed,
            _ when TreeSeeds.IsSeedling(id) || TreeSeeds.IsSapling(id) => TreeSeeds.SeedOf(TreeSeeds.KindOf(id)!.Value),
            _ when Nature.IsBranchy(id) => Nature.PlainLeaves(id),
            BlockIds.GreenBamboo or BlockIds.BrownBamboo => ItemIds.BambooStakes,
            BlockIds.MedCypressLog => MoreWoods.ThinCypress,
            BlockIds.Smelter or BlockIds.SmelterLit or BlockIds.CastingMold or BlockIds.CastingMoldHot => ItemIds.Crucible,
            BlockIds.DaubWattleRaw or BlockIds.DaubWattleCracked => BlockIds.WattleDaub,
            BlockIds.BloomeryLit => BlockIds.Bloomery,
            BlockIds.ForgeLit => BlockIds.Forge,
            BlockIds.CementationFurnaceLit => BlockIds.CementationFurnace,
            Content.OreIds.StoneCoffinLit => Content.OreIds.StoneCoffin,
            BlockIds.CokeOvenDoorLit or Content.OreIds.OpenHatch or Content.OreIds.OpenHatchLit => BlockIds.CokeOvenDoor,
            BlockIds.BlastFurnaceLit => BlockIds.BlastFurnace,
            BlockIds.BlastHearthLit => BlockIds.BlastHearth,
            BlockIds.FineryForgeLit => BlockIds.FineryForge,
            BlockIds.SteamEngineLit => BlockIds.SteamEngine,
            BlockIds.LeverOn => BlockIds.Lever,
            BlockIds.IrrigatorWet => BlockIds.Irrigator,
            BlockIds.StorageAlarmOn => BlockIds.StorageAlarm,
            var other => other,
        };
    }

    /// <summary>Flüssigkeiten und volle Eimer, die nicht in der Liste stehen: zum Becher davon, sonst zum Eimer oder Löschkalk.</summary>
    private static ushort Liquid(ushort id)
    {
        if (id is ItemIds.WaterLiquid or ItemIds.BucketWater or ItemIds.IceBucket or BlockIds.StandingBucket or ItemIds.MilkLiquid or ItemIds.BucketMilk) return ItemIds.Bucket;
        if (id == ItemIds.BucketSlakedLime) return ItemIds.SlakedLime;
        if (id is ItemIds.BrineLiquid or ItemIds.BucketBrine) return ItemIds.Salt; // Lake: zur Seite des Salzes
        if (id is ItemIds.TanLiquid or ItemIds.BucketTan) return ItemIds.Leather; // starke Gerbbrühe: zur Seite des Leders
        if (id is ItemIds.WeakTan or ItemIds.BucketWeakTan) return ItemIds.TannedHide;
        if (id is ItemIds.LimeWater or ItemIds.BucketLimeWater) return ItemIds.SoakedHide;
        if (Content.Chemistry.ChemistryItems.Redirect(id) is var made and not 0) return made; // Paket Chemistry
        if (DyeItems.KindOf(id) is DyeItemKind.Bath or DyeItemKind.Bucket) return ItemIds.LinenOf(DyeItems.DyeIn(id)); // Färbebad: zur Seite des Leinens
        if (Content.GlazeIds.IsPinkFluid(id)) return Content.GlazeIds.PinkLinen;
        if ((HealingTinctures.ByLiquid(id) ?? HealingTinctures.ByBucket(id)) is { } brew) return brew.Cup != 0 ? brew.Cup : ItemIds.HealingDraught; // Tinkturen: zur Seite des Bechers (die Honigtinktur zum Heiltrank)
        if (id is ItemIds.LinseedOil or ItemIds.BucketLinseedOil) return ItemIds.BucketLinseedOil;
        if (id is Content.Orchard.OrchardItems.OliveOil or Content.Orchard.OrchardItems.BucketOliveOil) return Content.Orchard.OrchardItems.BucketOliveOil;
        if (Content.PantryRules.IsLiquid(id) || Content.PantryRules.IsBucket(id)) return Drinks.ByLiquid(id)?.Bucket ?? id; // Paket Pantry: der Eimer steht für Saft, Sirup, Melasse und Essig
        if (id == Content.DyeingIds.Lye) return Content.DyeingIds.BucketLye; // Paket Dyeing ebenso
        if (id == Content.DyeingIds.SoapMass) return Content.DyeingIds.BucketSoap;
        if ((Drinks.ByLiquid(id) ?? Drinks.ByBucket(id)) is not { } drink) return id;
        if (drink.Cup != 0) return drink.Cup;
        return drink.Ferments != 0 && Drinks.ByLiquid(drink.Ferments) is { Cup: not 0 } ripe ? ripe.Cup : ItemIds.Bucket; // Würze, Honig
    }

    // ---------------- Suche ----------------

    private sealed record SearchEntry(LexiconPage Page, string[] Title, string[] Text);

    /// <summary>
    /// Seiten zu einem Suchtext, Groß- und Kleinschreibung egal, Umlaute auch als „ae“ oder „a“: erst die Seiten, deren Titel der
    /// Suchtext ist, dann die, deren Titel so anfängt, dann die mit allen Wörtern im Titel, dann die mit allen Wörtern in Titel oder Text.
    /// </summary>
    public static IReadOnlyList<LexiconPage> Search(string query)
    {
        var words = Fold(query, "ae", "oe", "ue").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];
        string whole = string.Join(' ', words);
        var book = Open();
        if (book.Keys != KeyTexts.Version) (book.Keys, book.Index, book.EnglishIndex) = (KeyTexts.Version, null, null); // Tasten umgelegt: andere Wörter auf den Seiten
        var index = Lang.Current == GameLanguage.English ? book.Written(ref book.EnglishIndex, Listed) : book.Written(ref book.Index, Listed);
        return index.Select(e => (e.Page, Rank: e.Title.Contains(whole) ? 0
                : e.Title.Any(t => t.StartsWith(whole, StringComparison.Ordinal)) ? 1
                : words.All(w => e.Title.Any(t => t.Contains(w, StringComparison.Ordinal))) ? 2
                : words.All(w => e.Text.Any(t => t.Contains(w, StringComparison.Ordinal))) ? 3 : 4))
            .Where(x => x.Rank < 4).OrderBy(x => x.Rank).Select(x => x.Page).ToList();

        static SearchEntry[] Listed() => [.. Pages.Select(p => new SearchEntry(p, Forms(Say(p, p.Title)), Forms(Say(p, p.Title) + " " + SearchText(p))))];
    }

    private static string[] Forms(string text) => [Fold(text, "ae", "oe", "ue"), Fold(text, "a", "o", "u")];

    private static string Fold(string text, string ae, string oe, string ue) =>
        text.ToLowerInvariant().Replace("ä", ae).Replace("ö", oe).Replace("ü", ue).Replace("ß", "ss");

    /// <summary>Was auf der Seite zu lesen ist: die Zeilen und die Namen der gezeigten Gegenstände, ohne die Verweise; dazu alle, für die eine Gegenstandsseite steht.</summary>
    private static string SearchText(LexiconPage page) => string.Join(' ', page.Parts.Where(x => x.Kind != PartKind.See)
        .SelectMany(x => x.Lines.Concat(Names(x.Ids))).Concat(page.Category == Things ? Names(page.About) : []).Select(t => Say(page, t)));

    private static IEnumerable<string> Names(IEnumerable<ushort> ids) => ids.Where(ItemRegistry.Exists).Select(id => ItemRegistry.Get(id).Name);
}
