using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Epochs, was ohne Server zu prüfen ist: Wege zu jedem Gegenstand, Gummiband, Induktionsherd, Rüstungen, moderne Kleidung, Formen und Texte.</summary>
public static class EpochsTests
{
    private static ushort[] Items => [.. Enumerable.Range(EpochIds.FirstItem, VariantIds.FirstItem - EpochIds.FirstItem).Select(i => (ushort)i).Where(ItemRegistry.Exists)];

    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    [Test]
    public static void EveryItemHasAWayAndAText()
    {
        Assert.Equal(EpochIds.Materials + EpochIds.Tools + EpochIds.ArmorCount + 30, Items.Length, "20 Werkstoffe, 6 Geräte, 27 Rüstungsteile, 30 Kleider");
        ushort[] fired = [EpochPack.Fired(EpochIds.RawCrucible), .. Items.Select(id => EpochPack.Fire(id)?.Output ?? 0)];
        foreach (ushort id in (ushort[])[.. Items, EpochIds.RubberBelt, EpochIds.RubberRoller, EpochIds.Induction])
        {
            bool way = Recipes.All.Any(r => r.Output.Id == id) || Mechanics.Recipes.Any(r => r.Output == id) || Barrels.All.Any(b => b.Output == id) || fired.Contains(id);
            Assert.True(way, $"{ItemRegistry.Get(id).Name}: kein Weg dorthin");
            Assert.True(Lexicon.Pages.Any(p => !p.Id.StartsWith("item:") && (p.About.Contains(id) || p.Parts.Any(part => part.Ids.Contains(id)))), $"{ItemRegistry.Get(id).Name}: auf keiner Seite des Lexikons");
        }
        foreach (ushort id in Items.Where(i => i < EpochIds.Spade)) Assert.True(new EpochPack().Uses(id) is not null || Recipes.All.Any(r => r.Inputs.Contains(id)) || EpochPack.Fire(id) is not null
            || EpochPack.Fired(id) != 0 || Mechanics.Recipes.Any(r => r.Input == id), $"{ItemRegistry.Get(id).Name}: zu nichts nütze");
    }

    [Test]
    public static void RareMineralsAreUsed()
    {
        foreach (ushort ore in (ushort[])[OreIds.Diamond, OreIds.Corundum, OreIds.Graphite, OreIds.Fluorite, OreIds.Rhodochrosite, OreIds.Peridot, OreIds.SilverSolder])
        {
            Assert.True(Recipes.All.Any(r => r.Inputs.Contains(ore)) || Mechanics.Recipes.Any(r => r.Input == ore || r.Extra == ore), $"{ItemRegistry.Get(ore).Name} wird gebraucht");
            Assert.True(!ItemCatalog.OtherUses(ore).Contains("ohne Verwendung"), $"{ItemRegistry.Get(ore).Name}: der Text stimmt nicht mehr");
        }
        Assert.True(Soldering.PointsOf(OreIds.LeadSolder) > 0, "Weichlot lötet");
    }

    [Test]
    public static void RubberComesFromVinesAndTheFire()
    {
        Assert.Equal(EpochIds.RawRubber, Barrels.All.First(b => b.Item == ItemIds.VineStrand && b.Liquid == ItemIds.WaterLiquid).Output, "Lianen im Wasserfass");
        Assert.Equal(EpochIds.Rubber, Cooking.Single(EpochIds.RubberMix).Output, "die Mischung vulkanisiert über dem Feuer");
        Assert.True(Cooking.Single(EpochIds.FilledCrucible).MeltPoint > 1200, "Tiegelstahl braucht große Hitze");
    }

    [Test]
    public static void RubberBeltIsFasterAndLonger()
    {
        var world = new Dictionary<BlockPos, ushort>();
        for (int x = 0; x < BeltKind.Rubber.MaxLane + 5; x++)
        {
            world[new BlockPos(x, 0, 0)] = Facings.Make(x == 0 ? EpochIds.RubberRoller : EpochIds.RubberBelt, 1);
            world[new BlockPos(x, 0, 2)] = Facings.Make(x == 0 ? BlockIds.BeltRoller : BlockIds.Conveyor, 1);
        }
        var w = new Map(world);
        Assert.Equal(BeltKind.Rubber.MaxLane, Belt.Lane(w, new BlockPos(0, 0, 0)).Count, "Bahn aus Gummi");
        Assert.Equal(BeltKind.Wood.MaxLane, Belt.Lane(w, new BlockPos(0, 0, 2)).Count, "Bahn aus Holz");
        Assert.Equal(2 * BeltKind.Wood.MaxLane, BeltKind.Rubber.MaxLane, "doppelt so lang");
        var speeds = Belt.LaneSpeeds(w, [(new BlockPos(0, 0, 0), 1.5f), (new BlockPos(0, 0, 2), 1.5f)]);
        Assert.Equal(2 * speeds[new BlockPos(3, 0, 2)], speeds[new BlockPos(3, 0, 0)], "bei gleicher Drehzahl doppelt so schnell");
        // Gummi an Holz: zwei Bahnen
        world[new BlockPos(3, 0, 2)] = Facings.Make(EpochIds.RubberBelt, 1);
        Assert.Equal(3, Belt.Lane(w, new BlockPos(0, 0, 2)).Count, "Holz endet am Gummi");
        // der Bandverbinder zieht nur zwischen gleichen Rollen
        world.Clear();
        world[new BlockPos(0, 0, 0)] = Facings.Make(EpochIds.RubberRoller, 1);
        world[new BlockPos(5, 0, 0)] = Facings.Make(BlockIds.BeltRoller, 1);
        Assert.Equal(BandLink.Reason.Kinds, BandLink.Plan(w, new BlockPos(0, 0, 0), new BlockPos(5, 0, 0), 64).Why, "Holz und Stahl passen nicht");
    }

    private sealed class Map(Dictionary<BlockPos, ushort> blocks) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => blocks.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void InductionBeatsTheElectricStove()
    {
        StoveKind old = Stoves.Of(BlockIds.ElectricStove)!, now = Stoves.Of(EpochIds.Induction)!;
        Assert.True(now.Epoch == old.Epoch + 1 && now.CookSpeed > old.CookSpeed && now.PantryReach > old.PantryReach, "eine Epoche weiter: schneller und mit größerer Reichweite");
        Assert.True(now.WattsPerPot / now.CookSpeed <= old.WattsPerPot / old.CookSpeed * 1.35, "je Gericht kaum mehr Strom");
        Assert.True(Stoves.Of(EpochIds.InductionOn) == now, "an und aus sind derselbe Herd");
    }

    // ---------------- Rüstung ----------------

    [Test]
    public static void EachLateArmorHasItsOwnAdvantage()
    {
        IReadOnlyList<ItemStack>[] Pieces(int set)
        {
            var (form, stuff) = ArmorParts.LateSets[set];
            return [[.. Enumerable.Range(0, ArmorParts.BodySpots).Select(i => S(ArmorParts.Id((ArmorSpot)i, form, stuff)))]];
        }
        for (int set = 0; set < 3; set++)
            for (int form = 0; form < 3; form++)
            {
                float cover = ArmorParts.CoverOf(Pieces(set), ArmorParts.LateSets[form].Form);
                Assert.True(set == form ? cover > 0.95f : cover == 0, $"Satz {set} deckt gegen {form}: {cover:0.00}");
            }
        Assert.Equal(ArmorForm.Splinter, ArmorParts.Against(DamageCause.Explosion)!.Value.Form, "Sprengung");
        Assert.Equal(ArmorForm.Splinter, ArmorParts.Against(DamageCause.FallingSand)!.Value.Form, "Steinschlag");
        Assert.Equal(ArmorForm.Welding, ArmorParts.Against(DamageCause.Lava)!.Value.Form, "Lava");
        Assert.True(ArmorParts.Against(DamageCause.Hunger) is null, "gegen Hunger hilft keine");
        // Ein verschlissenes Teil hilft nicht mehr
        ushort chest = ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Welding, ArmorStuff.SplitLeather);
        Assert.Equal(0f, ArmorParts.CoverOf([[S(chest, 1, ArmorParts.Info(chest)!.Durability)]], ArmorForm.Welding), "abgenutzt");
        // die Schutzweste bremst weniger als Stahl, der Schweißerschutz schützt weniger
        Assert.True(ArmorParts.LoadOf(ArmorForm.Ballistic) < ArmorParts.LoadOf(ArmorForm.Plate) / 2, "die Weste bremst kaum");
        Assert.True(ArmorParts.Protection(ArmorForm.Welding, ArmorStuff.SplitLeather) < ArmorParts.Protection(ArmorForm.Plate, ArmorStuff.Iron), "Leder ist kein Eisen");
        foreach (ushort id in Enumerable.Range(EpochIds.Armor, EpochIds.ArmorCount).Select(i => (ushort)i))
        {
            Assert.True(ArmorParts.Info(id) is { } p && ArmorParts.AdvantageText(p) is not null, $"{id}: Rüstungsteil ohne Vorteil");
            Assert.True(Recipes.All.Count(r => r.Output.Id == id) == 1, $"{ItemRegistry.Get(id).Name}: ein Rezept");
        }
    }

    // ---------------- Kleidung ----------------

    [Test]
    public static void ModernClothesFillTheWardrobe()
    {
        Assert.Equal(30, EpochClothes.All.Length, "Stücke");
        Assert.True(EpochClothes.All.All(g => g.Look != Fashion.None) && EpochClothes.All.Select(g => g.Look).Distinct().Count() == EpochClothes.All.Length, "jedes hat seinen eigenen Schnitt");
        foreach (var g in EpochClothes.All)
        {
            ushort id = Wardrobe.Of(g.Key);
            Assert.True(Wardrobe.Info(id) == g && ArmorRules.SlotOf(id) == g.Slot, $"{g.Key}: im falschen Feld");
            Assert.Equal((id, (Dye?)null), Wardrobe.FromLook(Wardrobe.LookOf(S(id))), $"{g.Key}: das Aussehen führt zurück");
            Assert.True(ItemRegistry.Get(id).Name.Length > 2 && Models.EpochForm(id) is { Count: > 2 }, $"{g.Key}: Form");
        }
        ushort shirt = Wardrobe.Of("t_shirt"), jeans = Wardrobe.Of("jeans");
        Assert.True(Wardrobe.Dyeable.Contains(shirt) && !Wardrobe.Dyeable.Contains(jeans), "T-Shirts färbt man, Jeans sind blau");
        var red = Wardrobe.Dyed(S(shirt), Dye.Red);
        Assert.Equal((shirt, (Dye?)Dye.Red), Wardrobe.FromLook(Wardrobe.LookOf(red)), "rotes T-Shirt");
        Assert.True(EpochClothes.Rain(Wardrobe.Info(Wardrobe.Of("rain_jacket"))!) > EpochClothes.Rain(Wardrobe.Info(Wardrobe.Of("pullover"))!), "die Regenjacke hält dicht");
        foreach (var (name, keys) in EpochClothes.Outfits)
            Assert.True(keys.Select(k => ArmorRules.SlotOf(Wardrobe.Of(k))).Distinct().Count() == keys.Length, $"{name}: zwei Stücke im selben Feld");
    }

    [Test]
    public static void NothingInThePackLooksLikeSomethingElse()
    {
        ushort[] all = [.. Items, EpochIds.RubberBelt, EpochIds.RubberRoller, EpochIds.Induction];
        var pictures = all.Select(id => (id, Text: Convert.ToHexString(BodyIcons.Render(id)))).ToList();
        foreach (var same in pictures.GroupBy(p => p.Text).Where(g => g.Count() > 1))
            Assert.True(false, "gleiches Symbol: " + string.Join(", ", same.Select(p => ItemRegistry.Get(p.id).Name)));
        foreach (var (id, text) in pictures) Assert.True(text.Any(c => c != '0'), $"{ItemRegistry.Get(id).Name}: leeres Symbol");
    }

    [Test]
    public static void FormsStayInTheBlockAndDoNotFlicker()
    {
        var bad = new List<string>();
        foreach (ushort id in (ushort[])[.. Items, EpochIds.RubberBelt, EpochIds.RubberRoller, EpochIds.Induction])
        {
            var m = Models.Item(id);
            string name = ItemRegistry.Get(id).Name;
            Assert.True(!m.IsEmpty && Models.ItemForm(id) is not { Count: < 3 }, $"{name}: ein Körper, kein Bild");
            var boxes = Models.ItemForm(id) ?? Models.Tool(id);
            var labels = Enumerable.Range(0, m.VertexCount / 4).Select(q => boxes is { } l && l.Count * 24 == m.VertexCount && l[q / 6] is var b
                ? FormattableString.Invariant($"#{q / 6} [{b.X0:0.00} {b.Y0:0.00} {b.Z0:0.00} – {b.X1:0.00} {b.Y1:0.00} {b.Z1:0.00}, Kachel {b.Tile - EpochTiles.Tile(0)}]") : $"#{q / 6}").ToList();
            var hits = FlickerTests.Pairs(m, labels).ToList();
            if (hits.Count > 0) bad.Add($"{name}: {string.Join("; ", hits.Take(3))}");
        }
        Assert.True(bad.Count == 0, "flimmernde Flächen: " + string.Join(" | ", bad));
    }
}
