using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Das Lexikon: Seiten zu Gegenständen, Verweise, Suche und welche Seite zu welchem Block gehört.</summary>
public static class LexiconTests
{
    /// <summary>Blöcke ohne Gegenstand, die <see cref="Lexicon.ItemFor"/> trotzdem liefert (die Artikel führen sie unter About).</summary>
    private static readonly ushort[] Sites = [BlockIds.Campfire, BlockIds.PitKiln, BlockIds.FirewoodPile, .. Wrecks.Kinds];

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    [Test]
    public static void EveryListedItemHasAPage()
    {
        foreach (var d in ItemCatalog.Listed)
        {
            var page = Lexicon.Find(Lexicon.ItemPageId(d.Id));
            Assert.True(page is not null, $"{d.Name}: keine Seite");
            Assert.True(page!.Title.StartsWith(ItemCatalog.EntryName(d.Id), StringComparison.Ordinal) && page.Category == Lexicon.Things && page.About.Contains(d.Id), $"{d.Name}: Titel, Kategorie oder About");
        }
    }

    [Test]
    public static void PagesAreUniqueValidAndNotEmpty()
    {
        using var here = Core.World.ShroomLore.Enter(Core.World.ShroomLore.Of(3)); // erst in einer Welt haben die Pilze Namen
        var twice = Lexicon.Pages.GroupBy(p => p.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(twice.Count == 0, $"Kennung doppelt: {string.Join(", ", twice)}");
        var same = Lexicon.Pages.Where(p => p.Category == Lexicon.Things).GroupBy(p => p.Title).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(same.Count == 0, $"Titel doppelt: {string.Join(", ", same)}");
        foreach (var page in Lexicon.Pages)
        {
            Assert.True(Lexicon.Categories.Contains(page.Category), $"{page.Id}: unbekannte Kategorie „{page.Category}“");
            Assert.True(page.Title.Length > 0 && page.Parts.Count > 0, $"{page.Id}: leer");
            foreach (var part in page.Parts)
            {
                bool full = part.Kind switch
                {
                    PartKind.Items => part.Ids.Count > 0,
                    PartKind.Recipes => part.Ids.Any(i => ItemCatalog.RecipesFor(i).Any() || ItemCatalog.ProcessesFor(i).Any()),
                    PartKind.Uses => part.Ids.Any(i => ItemCatalog.RecipesUsing(i).Any() || ItemCatalog.ProcessesUsing(i).Any()),
                    _ => part.Lines.Count > 0 && part.Lines.All(l => l.Trim().Length > 0),
                };
                Assert.True(full, $"{page.Id}: leerer Baustein {part.Kind}");
            }
        }
    }

    /// <summary>Im Artikel über den Kampf steht zu jedem Gegner, was er lässt: Monster und kleine Wassertiere ihre Beute mit den Mengen aus dem Spiel, andere Tiere einen Kadaver.</summary>
    [Test]
    public static void FoeTableShowsTheLoot()
    {
        var rows = Lexicon.Find("guide:kampf")!.Parts.Single(p => p.Kind == PartKind.Table && p.Lines[0].StartsWith("Gegner|", StringComparison.Ordinal)).Lines;
        Assert.True(rows[0].EndsWith("|Beute", StringComparison.Ordinal), rows[0]);
        foreach (var c in Creatures.All.Where(c => c.Damage > 0))
        {
            string row = rows.Single(r => r.StartsWith(c.Name + "|", StringComparison.Ordinal)), loot = row[(row.LastIndexOf('|') + 1)..];
            Assert.Equal(!Remains.LeavesCarcass(c) ? string.Join(", ", c.Drops.Select(d => $"{Name(d.Item)} ({d.Often})")) : "Kadaver", loot, c.Name);
            Assert.True(loot.Length > 0, $"{c.Name}: keine Beute");
        }
    }

    [Test]
    public static void EveryLinkAndItemResolves()
    {
        var bad = new List<string>();
        bool Known(ushort id)
        {
            ushort item = Lexicon.ItemFor(id);
            return Sites.Contains(item) || item != 0 && Lexicon.Find(Lexicon.ItemPageId(item)) is not null;
        }
        void Check(string page, IEnumerable<ushort> ids)
        {
            foreach (ushort id in ids)
                if (!ItemRegistry.Exists(id) || !Known(id)) bad.Add($"{page}: {(ItemRegistry.Exists(id) ? Name(id) : "?")} ({id})");
        }

        foreach (var page in Lexicon.Pages)
        {
            // About zeigt nichts an, darum genügt es, dass es den Block oder Gegenstand gibt (auch welke Pflanze oder Werkstück)
            bad.AddRange(page.About.Where(id => !ItemRegistry.Exists(id)).Select(id => $"{page.Id}: About {id}"));
            foreach (var part in page.Parts)
            {
                if (part.Kind == PartKind.See)
                    bad.AddRange(part.Lines.Where(l => Lexicon.Find(l) is null).Select(l => $"{page.Id}: Verweis auf {l}"));
                Check(page.Id, part.Ids);
            }
        }
        // was die Rezeptkarten der Gegenstandsseiten zeigen
        // (alte Metallstiefel haben keine Seite mehr, nur noch das Rezept, das sie zerlegt)
        foreach (var r in Recipes.All) Check($"Rezept {r.Id}", new[] { r.Output.Id }.Concat(r.Inputs.Where(i => !ArmorRules.IsOldMetalBoots(i))));
        foreach (var p in ItemCatalog.Processes())
            Check($"{p.StationName} {Name(p.Output)}", new[] { p.Input, p.Output, p.Needs, p.Fuel, p.StationBlock }.Where(i => i != 0));
        Assert.True(bad.Count == 0, $"{bad.Count} Verweise ins Leere: {string.Join("; ", bad.Distinct().Take(20))}");
    }

    [Test]
    public static void SearchFindsByTitleTextAndUmlauts()
    {
        foreach (var d in ItemCatalog.Listed)
        {
            string own = ItemCatalog.EntryName(d.Id); // Treppen und Halbblöcke: ein Eintrag für alle Baustoffe
            var hits = Lexicon.Search(own.ToUpperInvariant());
            Assert.True(hits.Count > 0 && string.Equals(hits[0].Title, own, StringComparison.OrdinalIgnoreCase),
                $"Suche „{own}“: erster Treffer {(hits.Count > 0 ? hits[0].Title : "keiner")}");
        }
        string millstone = Lexicon.ItemPageId(BlockIds.Millstone), name = Name(BlockIds.Millstone);
        Assert.True(name.Contains('ü'), $"{name}: für die Umlautprobe");
        foreach (string typed in new[] { name, name.Replace("ü", "ue"), name.Replace("ü", "u"), $"  {name.ToUpperInvariant()} " })
            Assert.True(Lexicon.Search(typed).Any(p => p.Id == millstone), $"Suche „{typed}“ findet den {name}");
        Assert.True(Lexicon.Search("nebenhand").Any(p => p.Id == Lexicon.ItemPageId(Chisels.Of(Metal.Copper))), "Suche im Text");
        Assert.True(Lexicon.Search("   ").Count == 0 && Lexicon.Search("xyzzy").Count == 0, "nichts gesucht, nichts gefunden");
    }

    /// <summary>Das Spiel lässt die Seiten nebenbei schreiben. Kommen dabei neue Regeln, gelten danach überall die neuen.</summary>
    [Test]
    public static void NewRulesCountWhilePagesAreBeingWritten()
    {
        var before = Lexicon.Rules;
        try
        {
            Lexicon.Rules = before with { ToolDurability = 3 };
            string three = Text();
            Lexicon.Rules = before with { ToolDurability = 2 };
            string two = Text();
            Assert.True(three != two, "die Regel steht auf den Seiten");
            Lexicon.Rules = before with { ToolDurability = 3 };
            var aside = Task.Run(() => Lexicon.Search("a"));
            Thread.Sleep(5);
            Lexicon.Rules = before with { ToolDurability = 2 };
            aside.Wait();
            Assert.Equal(two, Text(), "Seiten nach der neuen Regel");
            Assert.True(Lexicon.Search("a").All(p => ReferenceEquals(p, Lexicon.Find(p.Id))), "die Suche findet dieselben Seiten");
        }
        finally { Lexicon.Rules = before; }

        static string Text() => string.Join('\n', Lexicon.Pages.SelectMany(p => p.Parts).SelectMany(p => p.Lines));
    }

    [Test]
    public static void BlocksBelongToTheirItemPage()
    {
        foreach (int id in BlockRegistry.All.Select(d => (int)d.Id))
        {
            ushort item = Lexicon.ItemFor((ushort)id);
            Assert.True(item == 0 || Sites.Contains(item) || ItemCatalog.Listed.Any(d => d.Id == item), $"Block {id}: {item} hat keine Seite");
        }
        var stove = Stoves.Kinds.First(k => k.Faced);
        (ushort Block, ushort Item)[] cases =
        [
            (BlockIds.CampfireLit, BlockIds.Campfire),
            (BlockIds.FirepitBuild, BlockIds.Campfire),
            (BlockIds.PitKilnLit, BlockIds.PitKiln),
            (BlockIds.CharcoalPitLit, BlockIds.FirewoodPile),
            (Soil.Farmland(2), Soil.Dirt(2)),
            ((ushort)(BlockIds.ClayOvenLit + 2), BlockIds.ClayOven),
            ((ushort)(BlockIds.FruitPressDown + 1), BlockIds.FruitPress),
            (Stoves.Make(stove, true), stove.First),
            (Lamps.WallTorch(BlockIds.Torch, 1), BlockIds.Torch),
            (BlockIds.BerryBushRipe, ItemIds.Berries),
            (BerryBushes.BlockOf(BerryBushes.Kinds[0], BushStage.Dormant), ItemIds.Berries),
            (BerryBushes.BlockOf(BerryBushes.Kinds[4], BushStage.Ripe, BushHealth.Lush), BerryItems.BerryOf(BerryBushes.Kinds[4])),
            (BlockIds.LooseFlint, ItemIds.Flint),
            (BlockIds.PumpkinVine0, ItemIds.Pumpkin),
            (BlockIds.PoorCopperOre, BlockIds.CopperOre),
            (BlockIds.DaubWattleRaw, BlockIds.WattleDaub),
            (Anvils.Make(Anvils.Copper, 2), Anvils.Make(Anvils.Copper, 0)),
            (BlockIds.Stone, BlockIds.Stone),
            (BlockIds.Air, 0),
            (BlockIds.Water, 0),
        ];
        foreach (var (block, item) in cases) Assert.Equal(item, Lexicon.ItemFor(block), $"Block {block}");
        Assert.Equal(Lexicon.HelpFor(BlockIds.CopperOre), Lexicon.HelpFor(BlockIds.RichCopperOre), "andere Güte, gleiche Hilfe");
    }

    [Test]
    public static void ProcessCardsNameTheirStationAndFuel()
    {
        (ContainerKind Kind, ushort Block)[] stations =
        [
            (ContainerKind.Barrel, BlockIds.Barrel), (ContainerKind.FruitPress, BlockIds.FruitPress), (ContainerKind.Still, BlockIds.Still),
            (ContainerKind.FirewoodPile, BlockIds.FirewoodPile),
        ];
        foreach (var (kind, block) in stations)
        {
            var all = ItemCatalog.Processes().Where(p => p.Station == kind).ToList();
            Assert.True(all.Count > 0 && all.All(p => p.StationBlock == block && p.Verb != "braten" && p.Fuel == 0), $"{kind}: Block und Verb");
        }
        foreach (var p in ItemCatalog.Processes())
        {
            ushort fuel = p.Station switch
            {
                ContainerKind.Oven or ContainerKind.SmokeRack => ItemIds.Firewood,
                ContainerKind.Anvil or ContainerKind.Bloomery or ContainerKind.Finery => ItemIds.Charcoal,
                ContainerKind.Casting => p.Input == ItemIds.Cassiterite ? (ushort)0 : ItemIds.Charcoal, // Zinn schmilzt über Holzfeuer
                _ => 0,
            };
            if (p.Station != ContainerKind.Casting || p.Input is ItemIds.Cassiterite or ItemIds.CopperNugget or ItemIds.PigIron)
                Assert.Equal(fuel, p.Fuel, $"Brennstoff für {Name(p.Output)} ({p.StationName})");
        }
        var knife = Recipes.All.First(r => r.Tool == ToolKind.Knife);
        Assert.True(ItemCatalog.RecipesUsing(ItemIds.FlintKnife).Contains(knife), "das Messer steht bei seinen Rezepten");
        Assert.True(ItemCatalog.ProcessesUsing(ItemIds.Cup).Any(p => p.Station == ContainerKind.Barrel), "der Becher steht bei den Getränken");
        Assert.True(ItemCatalog.ProcessesUsing(Metals.Tool(Metal.Iron, MetalTool.Hammer)).Any(p => p.Station == ContainerKind.Anvil),
            "jeder Schmiedehammer steht bei den Amboss-Arbeiten");
        Assert.True(Lexicon.Mentions("Ein Ei, roh.", "Ei") && !Lexicon.Mentions("Eisen und Eimer", "Ei"), "Namen nur als ganze Wörter");
    }

    /// <summary>Jede Werkstätte, an der etwas entsteht (und die Esse), braucht einen Artikel, der sie unter About führt.</summary>
    [Test]
    public static void EveryStationHasAGuide()
    {
        var missing = ItemCatalog.Processes().Select(p => p.StationBlock).Append(BlockIds.Forge).Distinct()
            .Where(b => b != BlockIds.Air && !Lexicon.Guides.Any(g => g.About.Contains(b)))
            .Select(b => $"{Name(b)} ({b})").ToList();
        Assert.True(missing.Count == 0, $"ohne Artikel: {string.Join(", ", missing)}");
    }

    /// <summary>Auf der Seite jeder Schusswaffe stehen Epoche, Bauart, Maschinen und die Fertigung der Reihe nach; kein Bauteil fehlt, und am Ende steht die Waffenbank.</summary>
    [Test]
    public static void GunPagesTellHowTheyAreMade()
    {
        foreach (var gun in GunItems.All)
        {
            var page = Lexicon.Find(Lexicon.ItemPageId(gun.Item))!;
            var values = page.Parts.First(p => p.Kind == PartKind.Table).Lines;
            Assert.True(values.Contains($"Epoche|{RuinChests.EpochName(gun.Epoch)}"), $"{gun.Name}: die Epoche");
            Assert.True(values.Any(l => l.StartsWith("Bauart|")) && values.Any(l => l.StartsWith("Munition|")), $"{gun.Name}: Bauart und Munition");
            Assert.Equal(gun.Case != 0, values.Any(l => l.StartsWith("Maschinen|")), $"{gun.Name}: Maschinen erst ab der Industrie");
            int at = page.Parts.ToList().FindIndex(p => p.Kind == PartKind.Heading && p.Lines[0] == "Reihenfolge der Fertigung");
            Assert.True(at >= 0, $"{gun.Name}: die Reihenfolge der Fertigung");
            var lines = page.Parts[at + 1].Lines;
            var plan = WeaponBench.For(gun.Item)!;
            foreach (var part in plan.Parts) Assert.Equal(1, lines.SkipLast(1).Count(l => l[(l.IndexOf(": ") + 2)..].Split(", ").Contains(Recipes.IngredientName(part.Item))), $"{gun.Name}: {Recipes.IngredientName(part.Item)} steht einmal da");
            foreach (var step in plan.Steps) Assert.True(lines[^1].Contains(step.Name), $"{gun.Name}: zuletzt „{step.Name}“");
        }
    }
}
