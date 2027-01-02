using System.Net;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Marker auf der Karte (Taste N, Markerfenster, Tod) und die Erzproben darauf: die Regeln für sich und am laufenden Server.</summary>
public static class MapMarkTests
{
    private const int C = WorldConstants.WorldCenter;

    // ---------------- Regeln ohne Server ----------------

    [Test]
    public static void NamesAreCleanAndShort()
    {
        Assert.Equal("Zinn hinten", MarkRules.CleanName("  Zinn \n\t hinten "), "Rand und Umbrüche");
        Assert.Equal(MapMark.MaxName, MarkRules.CleanName(new string('ä', 200)).Length, "gekürzt");
        Assert.Equal(MapMark.MaxName - 1, MarkRules.CleanName(new string('x', MapMark.MaxName - 1) + "\U0001F600").Length, "kein halbes Zeichen am Ende");
        Assert.Equal("ab", MarkRules.CleanName("a\uD83Db\0"), "halbes Zeichen und Null fallen weg");
        Assert.Equal("", MarkRules.CleanName(null), "leer");
        Assert.Equal(Enum.GetValues<MarkIcon>().Length, MarkRules.Icons.Length, "jedes Zeichen hat Name und Farbe");
        Assert.True(MarkRules.Icons.All(i => MarkRules.Colors.Any(c => c.Rgb == i.Rgb)), "jede gewöhnliche Farbe steht auch zur Auswahl");
        Assert.True(!MarkRules.Choices.Contains(MarkIcon.Death), "das Zeichen „Tod“ setzt nur das Spiel");
    }

    [Test]
    public static void ALookedAtBlockNamesTheMark()
    {
        MarkLook Of(ushort id) => MarkRules.OfBlock(id) ?? throw new InvalidOperationException($"{BlockRegistry.Get(id).Name} gibt keinen Marker");
        for (int k = 0; k < Ores.Kinds; k++)
        foreach (var grade in Enum.GetValues<OreGrade>())
        {
            var ore = Of(Ores.Block(k, grade));
            Assert.Equal(new MarkLook(BlockRegistry.Get(Ores.Block(k, OreGrade.Medium)).Name, MarkIcon.Ore, OreScan.Kinds[OreScan.KindOf(Ores.Block(k, grade))].Rgb), ore, $"Erz {k}, {grade}");
        }
        Assert.Equal("Kupferkies", Of(BlockIds.LooseCopper).Name, "loser Brocken verrät dasselbe Erz");
        Assert.Equal("Golderz", Of(Glazing.GoldVein).Name, "Gold");
        Assert.Equal(new MarkLook(MarkRules.HomeName, MarkIcon.Home, MarkRules.ColorOf(MarkIcon.Home)), Of(BlockIds.HeatBed), "Bett");
        Assert.Equal(MarkIcon.Chest, Of(BlockIds.Chest).Icon, "Truhe");
        Assert.Equal("Wasser", Of(BlockIds.Water).Name, "Wasser");
        foreach (var def in BlockRegistry.All)
            if (MarkRules.OfBlock(def.Id) is { Icon: MarkIcon.Chest } chest) Assert.True(!chest.Name.Contains('('), def.Name + ": ohne Zustand im Namen");
        Assert.True(Of(BlockIds.Log) is { Icon: MarkIcon.Tree, Name.Length: > 0 }, "Baum");
        foreach (ushort id in (ushort[])[BlockIds.Air, BlockIds.Stone, BlockIds.Sand, BlockIds.Planks, BlockIds.Torch])
            Assert.True(MarkRules.OfBlock(id) is null, $"{id}: nichts Besonderes");
        foreach (var def in BlockRegistry.All)
            if (MarkRules.OfBlock(def.Id) is { } look) Assert.True(look.Name.Length > 0 && MarkRules.CleanName(look.Name) == look.Name, def.Name + ": Name passt auf den Marker");
    }

    [Test]
    public static void FindsAndPlantsKeepTheirName()
    {
        void Is(ushort id, string name, MarkIcon icon, string color)
        {
            var look = MarkRules.OfBlock(id);
            Assert.True(look == new MarkLook(name, icon, MarkRules.Colors.First(c => c.Name == color).Rgb), $"{BlockRegistry.Get(id).Name}: {name}, {icon}, {color} erwartet, ist {look}");
        }
        var names = ShroomLoreTests.AsInTable;
        using (ShroomLore.Enter(names))
        {
            Is(BlockIds.Mushroom0, "Steinpilz", MarkIcon.Mushroom, "Braun");
            Is(BlockIds.Mushroom0 + 1, "Fliegenpilz", MarkIcon.Mushroom, "Braun"); // was er tut, weiß noch niemand
        }
        using (ShroomLore.Enter(ShroomLore.Told(names.NameNumbers, [(0, default), (1, new(6.5f, 0)), (2, new(0, 0.4f))])))
        {
            Is(BlockIds.Mushroom0, "Steinpilz", MarkIcon.Mushroom, "Braun");
            Is(BlockIds.Mushroom0 + 1, "Fliegenpilz", MarkIcon.Mushroom, "Rot"); // als giftig bekannt: er warnt
            Is(Mushrooms.All[2].Id, "Pfifferling", MarkIcon.Mushroom, "Rot"); // als berauschend bekannt
        }
        Is(BlockIds.GlowShroom, "Leuchtpilz", MarkIcon.Mushroom, "Türkis");
        Is(HealingHerbs.LavenderBlock, "Lavendel", MarkIcon.Flower, "Violett");
        Is(HealingHerbs.YarrowBlock, "Schafgarbe", MarkIcon.Flower, "Rosa");
        Is(BlockIds.WaterLilyBloom, "Seerose", MarkIcon.Flower, "Weiß");
        Is(BlockIds.YellowLily, "Teichrose", MarkIcon.Flower, "Gelb");
        Is(BlockIds.ReefRock, "Korallenriff", MarkIcon.Water, "Rosa");
        Is(BlockIds.Coral0, "Korallenriff", MarkIcon.Water, "Rosa");
        Is(BlockIds.Vent, "Warmer Schlot", MarkIcon.Water, "Orange");
        Is(BlockIds.ReedInWater, "Schilf", MarkIcon.Reed, "Grün");
        Is(BlockIds.BerryBushRipe, "Beerenstrauch", MarkIcon.Berry, "Rot");
        foreach (var kind in BerryBushes.Kinds) Is(BerryBushes.BlockOf(kind, BushStage.Dormant), kind.Bush, MarkIcon.Berry, kind.Mark);
        Is(BlockIds.GrapeVineRipe, "Weinrebe", MarkIcon.Berry, "Violett");
        Is(BlockIds.PricklyPear, "Feigenkaktus", MarkIcon.Berry, "Orange");
        Is(BlockIds.Clay, "Blauer Ton", MarkIcon.Ground, "Blau");
        Is(BlockIds.RedClay, "Roter Ton", MarkIcon.Ground, "Orange");
        Is(MoreEarth.FireClay, "Feuertonerde", MarkIcon.Ground, "Weiß");
        Is(Soil.Grass(4), "Fruchtbarer Boden (80 %)", MarkIcon.Ground, "Schwarz");
        Is(BlockIds.WildHive + 2, "Wilder Bienenstock", MarkIcon.Hive, "Gelb");
        Is(BlockIds.SkepFull + 1, "Bienenkorb", MarkIcon.Hive, "Orange");
        Is(BlockIds.AmethystHanging, "Amethystkristalle", MarkIcon.Ore, "Violett");
        Is(BlockIds.FlintVein, "Feuersteinader", MarkIcon.Ore, "Grau");
        Assert.Equal("Eiche", MarkRules.OfBlock(BlockIds.BranchyLeaves)?.Name, "auch verzweigtes Laub gehört zur Eiche");
        Assert.Equal("Birke", MarkRules.OfBlock(Nature.Branchy(TreeKind.Birch))?.Name, "und bei jeder anderen Art zu ihr");
        foreach (var crop in Farming.Crops) Assert.Equal(new MarkLook(crop.Name, MarkIcon.Field, MarkRules.ColorOf(MarkIcon.Field)), MarkRules.OfBlock(crop.RipeStage), crop.Name + " wild wie gesät");
        Assert.Equal("Kürbis", MarkRules.OfBlock(Pumpkins.FruitRipe)?.Name, "der Kürbis am Boden");
        Assert.True(MarkRules.OfEntity(EntityKind.Boat, 0) is { Icon: MarkIcon.Boat, Name: var boat } && boat == Boats.Get((BoatKind)0).Name, "Boot");
    }

    /// <summary>
    /// Was draußen wächst oder im Boden liegt und trotzdem nur „Marker n“ heißt, mit dem Grund. Kommt ein neuer solcher Block ins Spiel, scheitert
    /// der Test darunter: Dann bekommt er einen Namen in <see cref="MarkRules.OfBlock"/> oder hier eine Zeile.
    /// </summary>
    private static readonly (string Why, ushort[] Ids)[] Unnamed =
    [
        ("Gras und Kraut steht überall", [BlockIds.TallGrass, BlockIds.TallGrassCut, BlockIds.SavannaGrass, BlockIds.DryGrassTuft, BlockIds.SilverGrass, BlockIds.CottonGrass, BlockIds.Lichen, BlockIds.Pondweed, BlockIds.Sedge, BlockIds.WaterPlantain]),
        ("schwimmt in Teppichen auf Teichen und auf dem Meer", [BlockIds.Duckweed, BlockIds.WaterSoldier, BlockIds.Sargassum]),
        ("Unterholz gibt nichts her oder nur Stöcke und selten eine Beere", [BlockIds.Fern, BlockIds.Shrub, BlockIds.BigLeaf, BlockIds.Vine, BlockIds.DryShrub, BlockIds.DwarfShrub,
            Selfcraft.Core.Content.JoineryIds.CinnamonFern, Selfcraft.Core.Content.JoineryIds.DeerFern, Selfcraft.Core.Content.JoineryIds.HartsTongue]), // die Farne nimmt man nur zur Zierde mit
        ("Zierpflanzen der Einsturztrichter: gefunden ist der Trichter", [SinkPlants.Maidenhair, SinkPlants.Honesty]),
        ("Kakteen ohne Frucht stehen in der ganzen Wüste", [BlockIds.CactusStem, BlockIds.CactusArms, BlockIds.CactusTop, BlockIds.OrganCactus, BlockIds.BarrelCactus, Selfcraft.Core.Content.FloraIds.SilverTorch]),
        ("Zierpflanzen und Ranken der Tropen stehen in großen Flecken", [Selfcraft.Core.Content.FloraIds.TallFern,
            .. Run(Selfcraft.Core.Content.FloraIds.Croton0, Selfcraft.Core.Content.FloraIds.CrotonColours), .. Run(Selfcraft.Core.Content.FloraIds.WildVine, 4)]),
        ("Waldboden liegt unter jedem Wald, getrocknete Bündel hat jemand aufgehängt", [.. BlockRegistry.All.Where(d => Meadow.IsFloor(d.Id) || Meadow.IsBundle(d.Id) && !Meadow.IsFreshBundle(d.Id)).Select(d => d.Id)]),
        ("Flechten hängen in ganzen Wäldern, altes Heu liegt nur in Ruinen", [BlockIds.BeardLichen, BlockIds.LaceLichen, .. Run(BlockIds.OldHay, 3)]),
        ("Gletschereis bedeckt ganze Berge", [Selfcraft.Core.Content.FloraIds.GlacierIce, Selfcraft.Core.Content.FloraIds.PackedGlacierIce]),
        ("gewöhnlicher Boden, auch der mit 65 %: er bedeckt ein Drittel des Landes", [.. Enumerable.Range(0, MarkRules.RichTier).SelectMany(t => (ushort[])[Soil.Dirt(t), Soil.Grass(t)]),
            BlockIds.Sand, BlockIds.Gravel, .. Run(BlockIds.StonySand, 6), BlockIds.Molehill,
            .. Run(MoreSands.Sand(0), MoreSands.Count), .. Run(MoreSands.Gravel(0), MoreSands.Count), MoreEarth.MuddyGravel]),
        ("Böden und Mauersteine der Ruinen: gefunden ist die Ruine", [.. Run(MoreEarth.Dirty(0, 0), MoreEarth.DirtyCount), MoreEarth.SludgyGravel, MoreEarth.TrampledEarth, MoreEarth.BonySoil, .. Run(MoreEarth.Skull(0), MoreEarth.SkullRocks.Length)]),
        ("Fallen in verschütteten Anlagen: die Karte soll sie nicht verraten", [Selfcraft.Core.Content.Explore.ExploreIds.BrittleFloor]),
        ("angewehter Sand kommt mit dem Sandsturm und wird weggekehrt", [Selfcraft.Core.Content.SkyIds.Drift, Selfcraft.Core.Content.SkyIds.DeepDrift]),
        ("Schnee und Eis kommen und gehen", [BlockIds.SnowLayer, BlockIds.Firn, BlockIds.Ice, BlockIds.SnowyIce,
            .. Run(SnowLayers.From, SnowLayers.SnowBlock - SnowLayers.From + 1)]), // Schichten und Schneeblock (Paket Weather)
        ("früher Raseneisenerz, jetzt nur noch Erde", [BlockIds.OldBogIron]),
        ("ganze Schichten und Berge, kein Fundort", [.. Rocks.All, Selfcraft.Core.Content.OreIds.Chert, Selfcraft.Core.Content.OreIds.Phyllite, Selfcraft.Core.Content.OreIds.Peridotite,
            Selfcraft.Core.Content.OreIds.Suevite, Selfcraft.Core.Content.OreIds.RedMarble, Selfcraft.Core.Content.OreIds.GreenMarble, MoreRocks.Shale, MoreRocks.Scoria]),
        ("lose Steine, Stöcke und Muscheln liegen überall", [.. Run(MoreRocks.Rubble(0), MoreRocks.Count), .. Run(MoreRocks.Loose(0), MoreRocks.Count), BlockIds.LooseFlint, BlockIds.LooseStones, BlockIds.LooseSticks, .. Run(BlockIds.Rubble0, BlockIds.WildRocks), .. Run(Rocks.Rubble0, Rocks.Grouped - Rocks.Old), .. Run(Rocks.Loose0 + 1, Rocks.Grouped - 1), .. Run(Selfcraft.Core.Content.StoneRocks.Rubble0, 2), .. Run(Selfcraft.Core.Content.StoneRocks.Loose0, 2), .. Run(BlockIds.BrushPile, 5)]),
        ("Findlinge und Totholz schmücken die Landschaft und geben, was der Fels und der Baum daneben auch geben", [.. Run(MoreRocks.Erratic(0, false), 2 * MoreRocks.Count), .. Run(BlockIds.Erratic0, 2 * BlockIds.WildRocks), .. Run(Rocks.Erratic0, Rocks.Rubble0 - Rocks.Erratic0), .. Run(Selfcraft.Core.Content.StoneRocks.Erratic0, 4), .. Run(BlockIds.FallenLog0, BlockIds.BrushPile - BlockIds.FallenLog0)]),
        ("Tropfsteine, Glühwürmchen und Spinnennetze: der Marker heißt dort „Höhle“", [.. Run(BlockIds.CaveFrom, BlockIds.GlowThreads - BlockIds.CaveFrom + 1), Selfcraft.Core.Content.JoineryIds.Cobweb]),
        ("selbst gesetzt, gebaut oder verdorben", [BlockIds.Sapling, BlockIds.TreeSeedling, .. Run(BlockIds.TreeSproutFrom, TreeSeeds.SaplingKinds + TreeSeeds.Seeded), BlockIds.DeadCrop, BlockIds.KilnGrass, BlockIds.CharcoalPile, .. Run(BlockIds.CharcoalLayer, Charring.Layers), BlockIds.DaubWattleRaw, BlockIds.DaubWattleCracked, BlockIds.FurnaceHatch]), // die Ofenklappe ist nur noch in alten Bauten
        ("selbst aufgestellte Fallen, auch beködert, kaputt oder mit Fang", [.. Selfcraft.Core.Content.Riding.Traps.All.Select(t => Selfcraft.Core.Content.Riding.Traps.Block(t.Trap, t.State))]),
        ("liegende Heuballen: man baut den aufrechten und legt ihn beim Setzen um", [Selfcraft.Core.Content.TrophyIds.HayNs, Selfcraft.Core.Content.TrophyIds.HayWe]),
        ("verrostete Metallplatten stecken nur in Ruinenmauern: gefunden ist die Ruine", [.. Run(BlockIds.CorrodedFrom, Corroded.Count)]),
        ("Schiffsblech und alter Ton stecken nur in Wracks und Tempeln: gefunden ist das Bauwerk", [Selfcraft.Core.Content.RelicIds.RustPlate, Selfcraft.Core.Content.RelicIds.GrownPlate, Selfcraft.Core.Content.RelicIds.Terracotta]),
        ("Lehmputzblöcke in Blau und Rosa entstehen nur im Fass", [Selfcraft.Core.Content.DecoDaubIds.Of(Selfcraft.Core.Content.DaubColor.Blue),
            Selfcraft.Core.Content.DecoDaubIds.Of(Selfcraft.Core.Content.DaubColor.Pink)]),
    ];

    private static IEnumerable<ushort> Run(int first, int count) => Enumerable.Range(first, count).Select(i => (ushort)i);

    [Test]
    public static void EveryWildFindHasANameOrAReason()
    {
        var made = Recipes.All.Select(r => r.Output.Id).ToHashSet();
        var reasons = Unnamed.SelectMany(u => u.Ids).ToHashSet();
        bool Built(ushort id) => made.Contains(id) || made.Contains(Facings.Base(id)) || made.Contains(Modern.ItemOf(id)) || made.Contains(Selfcraft.Core.Content.TimberworkPack.ItemOf(id)) || Selfcraft.Core.Content.HomeIds.Is(id) || Selfcraft.Core.Content.HandIds.Is(id) || Selfcraft.Core.Content.HouseIds.Is(id) || Selfcraft.Core.Content.SnuffedLamps.Is(id) || ElectricLamps.IsSwitchedOff(id) || Selfcraft.Core.Content.GardenIds.Is(id) || Selfcraft.Core.Content.LeisureIds.Is(id) || Selfcraft.Core.Content.FurnishIds.Is(id) && made.Contains(Selfcraft.Core.Content.FurnishIds.ItemOf(id)) || Shapes.Is(id) || Roofs.Is(id) || Chiseled.Is(id) || ContainerRules.KindOf(id) != ContainerKind.None; // auch jede Drehung und jede Maschine in Betrieb
        bool Wild(BlockDef d) => !Built(d.Id) && (d.Material is BlockMaterial.Plant or BlockMaterial.Leaves or BlockMaterial.Soil || d.Render == RenderKind.Plant
            || BlockIds.IsWildOnly(d.Id) || BlockRegistry.IsLoose(d.Id)
            || d.Material == BlockMaterial.Stone && d.Render == RenderKind.Opaque);
        var open = BlockRegistry.All.Where(d => Wild(d) && MarkRules.OfBlock(d.Id) is null && !reasons.Contains(d.Id)).ToList();
        Assert.True(open.Count == 0, "ohne Namen und ohne Grund: " + string.Join(", ", open.Select(d => $"{d.Name} ({d.Id})")));
        foreach (ushort id in reasons) Assert.True(MarkRules.OfBlock(id) is null, $"{BlockRegistry.Get(id).Name} hat einen Namen und braucht keinen Grund mehr");
    }

    [Test]
    public static void ThePlainNumberCountsOn()
    {
        var book = new MarkBook();
        Assert.Equal("Marker 1", MarkRules.Plain(book.Marks).Name, "der erste");
        book.Add(new BlockPos(C, 80, C), "Marker 6", 0, MarkIcon.Pin, false);
        book.Add(new BlockPos(C, 80, C), "Marker drei", 0, MarkIcon.Pin, false);
        Assert.Equal("Marker 7", MarkRules.Plain(book.Marks).Name, "nach dem höchsten geht es weiter");
    }

    [Test]
    public static void TheBookKeepsItsLimits()
    {
        var book = new MarkBook();
        for (int i = 0; i < MapMark.MaxPerPlayer; i++) Assert.True(book.Add(new BlockPos(C + i * 10, 80, C), "x", 0, MarkIcon.Pin, false) is not null, "Platz ist da");
        Assert.True(book.Add(new BlockPos(C, 80, C + 50), "x", 0, MarkIcon.Pin, false) is null, "einer zu viel");
        var (first, _) = book.Death(new BlockPos(C, 60, C + 9));
        Assert.True(first is { Name: MarkRules.DeathName, Icon: MarkIcon.Death, Pinned: true }, "der Tod wird trotzdem vermerkt");
        var (second, gone) = book.Death(new BlockPos(C, 61, C + 90));
        Assert.True(gone.SequenceEqual([first.Id]) && book.Marks.Count(m => m.Icon == MarkIcon.Death) == 1 && second.Id > first.Id, "nur der letzte bleibt");

        var one = book.Marks[0];
        Assert.True(book.Change(one.Id, "", -1, (MarkIcon)200, true) is { Name: "Nadel", Rgb: 0xFFFFFF, Icon: MarkIcon.Pin, Pinned: true } && book.Marks[0].X == one.X, "Unsinn wird berichtigt, der Ort bleibt");
        Assert.Equal(MarkIcon.Pin, book.Change(one.Id, "tot", 0, MarkIcon.Death, false)!.Icon, "das Zeichen „Tod“ kann man nicht wählen");
        Assert.True(book.Change(second.Id, "Grab", 5, MarkIcon.Death, false) is { Name: "Grab", Icon: MarkIcon.Death, Pinned: false }, "umbenennen und lösen geht");
        Assert.True(book.Change(99999, "x", 0, MarkIcon.Pin, false) is null && !book.Remove(99999), "unbekannte Nummer");
        Assert.True(book.Remove(one.Id) && book.Add(new BlockPos(-5, 80, C), "x", 0, MarkIcon.Pin, false) is null, "außerhalb der Welt");

        var copy = new MarkBook();
        copy.Load([.. book.Marks, book.Marks[3], null, new MapMark(0, C, 1, C, "x", 0, MarkIcon.Pin, false), new MapMark(77777, C, 9999, C, "\n", 0, (MarkIcon)99, false)], null);
        Assert.Equal(book.Marks.Count + 1, copy.Marks.Count, "doppelte Nummer, leerer Eintrag und Nummer 0 fallen weg");
        Assert.True(copy.Marks[^1] is { Name: "Nadel", Icon: MarkIcon.Pin, Y: WorldConstants.WorldHeight - 1 }, "der verdrehte ist berichtigt");
        Assert.Equal(77778, copy.Death(new BlockPos(C, 60, C)).Mark.Id, "neue Nummern schließen an");
    }

    private static byte[] Levels(params (int Kind, byte Level)[] some)
    {
        var levels = Enumerable.Repeat(OreTraces.Unknown, OreScan.Kinds.Length).ToArray();
        foreach (var (k, l) in some) levels[k] = l;
        return levels;
    }

    [Test]
    public static void ANewSampleReplacesTheOldOneThere()
    {
        var book = new MarkBook();
        book.Record(new OreSample(SampleSource.Hammer, C, C, Levels((0, 2), (1, 3), (2, 0))));
        book.Record(new OreSample(SampleSource.Hammer, C + 20, C, Levels((0, 1))));
        book.Record(new OreSample(SampleSource.Core, C + 1, C + 1, Levels((0, 5)), [14, 0, 0, 0, 0, 0, 0]));
        Assert.Equal(2, book.Samples.Count, "derselbe Ort, eine Probe");
        var now = book.Samples[^1];
        Assert.True(now is { Source: SampleSource.Core, X: C + 1 } && now.Levels[0] == 5 && now.Levels[1] == 3 && now.Levels[2] == 0 && now.Depths![0] == 14,
            "die neue gilt, und was der Bohrer nicht weiß, bleibt vom Hammer stehen");
        book.Record(new OreSample(SampleSource.Hammer, C, C, Levels((0, 0), (1, 1))));
        now = book.Samples[^1];
        Assert.True(now.Levels[0] == 0 && now.Levels[1] == 1 && (now.Depths is null || now.Depths[0] == 0), "ausgeräumt: auch die Tiefe gilt nicht mehr");

        for (int i = 0; i < Prospecting.MaxSamples + 5; i++) book.Record(new OreSample(SampleSource.Pan, C + 100 + i * 5, C, Levels((3, 2))));
        Assert.True(book.Samples.Count == Prospecting.MaxSamples && book.Samples[0].X == C + 100 + 5 * 5, "die ältesten fallen heraus");

        var copy = new MarkBook();
        copy.Load(null, [new OreSample(SampleSource.Pan, C, C, [2, 9]), null, new OreSample(SampleSource.Pan, C, C, null!), new OreSample((SampleSource)44, C, C + 9, [])]);
        Assert.True(copy.Samples.Count == 2 && copy.Samples[0].Levels.SequenceEqual(Levels((0, 2))), "kurze und falsche Stufen werden unbekannt");
    }

    /// <summary>Wunsch des Nutzers: Die Karte ist kein Gegenstand, sie steht oben rechts in der Ecke.</summary>
    [Test]
    public static void TheMapIsNoItem()
    {
        var named = ItemRegistry.All.Where(i => i.Name.Contains("karte", StringComparison.OrdinalIgnoreCase) || i.Name.Contains("zirkel", StringComparison.OrdinalIgnoreCase)
            || i.Key.Split('_').Any(w => w is "map" or "compass" or "compasses"))
            .Where(i => i.Id != Selfcraft.Core.Content.Explore.ExploreIds.TreasureMap) // die Schatzkarte ist eine Beute, nicht die Karte des Spielers
            .Where(i => i.Id != Selfcraft.Core.Content.StudioIds.Map && i.Id != Selfcraft.Core.Content.SkyIds.BlankChart && !Selfcraft.Core.Content.SkyIds.IsStarMap(i.Id)) // gedrucktes Blatt für die Wand und Karten vom Himmel
            .Where(i => !Clutter.Is(i.Id)) // Zierat: die Seekarten im Wrack und die Auslage des Händlers liest niemand
            .Where(i => Butterflies.SpeciesOf(i.Id) is null && !i.Name.StartsWith("Anstecker")); // „Landkärtchen“ (map butterfly, african map) sind Falterarten
        Assert.Equal("", string.Join(", ", named.Select(i => i.Name)), "kein Gegenstand heißt so");
        Assert.True(ItemRegistry.All.All(i => i.Id is < 2770 or > 2779), "2770–2779 sind frei");
        Assert.True(Recipes.All.All(r => r.Id is < 1750 or > 1759), "1750–1759 sind frei");
    }

    // ---------------- Am laufenden Server ----------------

    private sealed class Game : IDisposable
    {
        public readonly string Dir;
        public readonly GameServer Server;
        public readonly GameClient A;
        public readonly GameClient? B;
        public readonly BlockPos Feet;
        public readonly List<ClientEvent> Events = [];
        private readonly bool _keep;

        public Game(bool second = false, string? dir = null, bool keep = false, bool map = true)
        {
            (Dir, _keep) = (dir ?? MechanicsTests.TempDir(), keep);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = Dir, WorldName = "Testwelt", Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
                Settings = new WorldSettings { AllowMap = map },
            });
            Server.Start();
            A = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            if (second) B = GameClient.Connect("127.0.0.1", Server.Port, "Bernd", TimeSpan.FromSeconds(10));
            Feet = A.StartPosition.ToBlockPos();
            Until(() => A.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            if (dir is not null) return;
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -6; dz <= 6; dz++)
            for (int dx = -6; dx <= 6; dx++)
            {
                blocks.Add((Feet.Offset(dx, -1, dz), BlockIds.Stone));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((Feet.Offset(dx, dy, dz), System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) == 6 && dy < 2 ? BlockIds.Stone : BlockIds.Air));
            }
            Server.SetBlocks([.. blocks]);
            Until(() => A.World.GetBlock(Feet.Offset(6, 1, 6)) == BlockIds.Stone && A.World.GetBlock(Feet.Offset(0, 4, 0)) == BlockIds.Air, "Boden steht");
        }

        public void Until(Func<bool> condition, string what) => Assert.Eventually(condition, () => { A.Poll(Events.Add); B?.Poll(_ => { }); }, what, 20000);

        public void Ticks(int count)
        {
            long end = Server.TickForTest + count;
            Until(() => Server.TickForTest >= end, $"{count} Takte");
        }

        public void Set(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            Until(() => blocks.All(b => A.World.GetBlock(b.Pos) == b.Id), "Blöcke stehen");
        }

        public Vec3d Eye => Server.PositionForTest("Anna")!.Value + new Vec3d(0, PlayerBody.EyeHeight, 0);

        /// <summary>Taste N mit Blick auf die Mitte dieses Blocks; gibt den Marker zurück, der dazukommt.</summary>
        public MapMark Quick(BlockPos at) => Quick(at.Center - Eye);

        public MapMark Quick(Vec3d look)
        {
            var before = A.Marks.Select(m => m.Id).ToHashSet();
            A.QuickMark(Eye, look * (1 / look.Length));
            Until(() => A.Marks.Any(m => !before.Contains(m.Id)), $"ein neuer Marker in Richtung {look} (da sind {string.Join(", ", A.Marks)})");
            return A.Marks.Single(m => !before.Contains(m.Id));
        }

        public void Dispose()
        {
            A.Dispose();
            B?.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(Dir);
        }
    }

    /// <summary>Unbekannte Pilze sind alle braun. Zwei Arten nebeneinander bekommen trotzdem je einen Marker, dieselbe Art nur einen, auch umbenannt.</summary>
    [Test]
    public static void TwoUnknownMushroomsSideBySideGetTheirOwnMarks()
    {
        using var g = new Game();
        var (first, second, again) = (g.Feet.Offset(3, 1, 0), g.Feet.Offset(3, 1, 2), g.Feet.Offset(3, 1, -2));
        ushort one = Mushrooms.All[0].Id, two = Mushrooms.All[1].Id;
        g.Set((first.Offset(0, -1, 0), BlockIds.Grass), (second.Offset(0, -1, 0), BlockIds.Grass), (again.Offset(0, -1, 0), BlockIds.Grass), (first, one), (second, two), (again, one));
        var truth = g.Server.ShroomsForTest;
        // Pilze treffen nur unten: ihr Kasten ist 4 Sechzehntel hoch
        Vec3d Cap(BlockPos at) => new Vec3d(at.X + 0.5, at.Y + 0.12, at.Z + 0.5) - g.Eye;
        MapMark a = g.Quick(Cap(first)), b = g.Quick(Cap(second));
        Assert.True(a.Name == truth.Name(Mushrooms.All[0]) && b.Name == truth.Name(Mushrooms.All[1]) && a.Rgb == b.Rgb, $"zwei Arten, zwei Marker in derselben Farbe: {a}, {b}");
        void NoNew(BlockPos at, string what)
        {
            g.A.QuickMark(g.Eye, Cap(at) * (1 / Cap(at).Length));
            g.Ticks(6);
            Assert.Equal(2, g.A.Marks.Count, what);
        }
        NoNew(again, "dieselbe Art zwei Blöcke weiter: kein dritter");
        g.A.ChangeMark(a with { Name = "Gute Stelle" });
        g.Until(() => g.A.Marks.Any(m => m.Name == "Gute Stelle"), "umbenannt");
        NoNew(first, "am umbenannten auch nicht");
        NoNew(again, "und auch nicht daneben");
    }

    [Test]
    public static void OneKeyMarksWhatYouLookAt()
    {
        using var g = new Game();
        var (ore, chest, water) = (g.Feet.Offset(3, 1, 0), g.Feet.Offset(-3, 1, 0), g.Feet.Offset(0, -1, 3)); // das Wasser im Boden, damit es nicht wegläuft
        g.Set((ore, BlockIds.CopperOre), (chest, BlockIds.Chest), (water, BlockIds.Water), (water.Offset(0, 0, -1), BlockIds.Water),
            (water.Offset(0, -1, 0), BlockIds.Stone), (water.Offset(0, -1, -1), BlockIds.Stone));
        TestSite.Clear(g.Server, g.A, g.Feet.Offset(-1, 3, -1), g.Feet.Offset(1, 34, 1), () => g.A.Poll(g.Events.Add)); // beim Blick nach oben kein Baum
        g.Events.Clear();
        var mark = g.Quick(ore);
        Assert.True(mark is { Name: "Kupferkies", Icon: MarkIcon.Ore, Pinned: false } && (mark.X, mark.Y, mark.Z) == (ore.X, ore.Y, ore.Z) && mark.Rgb == OreScan.Kinds[0].Rgb, $"am Erz: {mark}");
        g.Until(() => g.Events.OfType<ClientEvent.SoundPlayed>().Any(e => e.Sound == Sound.MarkSet), "leise bestätigt");
        Assert.True(!g.Events.OfType<ClientEvent.Chat>().Any(), "kein Text dazu");

        g.A.QuickMark(g.Eye, (ore.Center - g.Eye) * (1 / (ore.Center - g.Eye).Length));
        g.Ticks(6);
        Assert.Equal(1, g.A.Marks.Count, "zweimal an derselben Stelle legt keinen zweiten an");
        g.Set((ore.Offset(0, 0, 1), BlockIds.CopperOre), (ore.Offset(0, 0, -1), BlockIds.IronOre));
        g.A.QuickMark(g.Eye, (ore.Offset(0, 0, 1).Center - g.Eye) * (1 / (ore.Offset(0, 0, 1).Center - g.Eye).Length));
        g.Ticks(6);
        Assert.Equal(1, g.A.Marks.Count, "der Nachbar im selben Lager auch nicht");
        Assert.Equal("Hämatit", g.Quick(ore.Offset(0, 0, -1)).Name, "ein anderes Erz daneben schon");

        Assert.True(g.Quick(chest) is { Icon: MarkIcon.Chest, Name: "Truhe" }, "Truhe");
        Assert.True(g.Quick(water) is { Icon: MarkIcon.Water, Name: "Wasser" }, "durchs Wasser geschaut: das Wasser");
        var sky = g.Quick(new Vec3d(0, 1, 0));
        Assert.True(sky is { Name: "Marker 1", Icon: MarkIcon.Pin } && (sky.X, sky.Y, sky.Z) == (g.Feet.X, g.Feet.Y, g.Feet.Z), $"nichts in Reichweite: der eigene Standort, {sky}");
        var floor = g.Quick(g.Feet.Offset(1, -1, -4));
        Assert.True(floor is { Name: "Marker 2" } && floor.Y == g.Feet.Y - 1 && floor.Z < g.Feet.Z - 1, $"gewöhnlicher Boden: dort, mit der nächsten Nummer, {floor}");
    }

    [Test]
    public static void AnimalsBedsAndCavesHaveTheirOwnSign()
    {
        using var g = new Game();
        var bed = Facings.Make(BlockIds.HeatBed, 0);
        var foot = g.Feet.Offset(3, 0, 0);
        var head = Sleeping.Partner(foot, bed)!.Value;
        g.Set((foot, bed), (head.Pos, head.Id));
        Assert.True(g.Quick(foot) is { Name: MarkRules.HomeName, Icon: MarkIcon.Home }, "Bett");

        // ein Schaf, dem man ins Auge sieht; es läuft, darum jedes Mal neu hinschauen
        g.A.SendChat("/tier schaf");
        g.Until(() => g.A.Entities.Count > 0, "Schaf da");
        int before = g.A.Marks.Count;
        for (int i = 0; i < 20 && g.A.Marks.Count == before; i++)
        {
            var look = g.A.Entities.Values.First().Position + new Vec3d(0, 0.5, 0) - g.Eye;
            g.A.QuickMark(g.Eye, look * (1 / look.Length));
            g.Ticks(8);
        }
        Assert.True(g.A.Marks[^1].Icon == MarkIcon.Animal && g.A.Marks[^1].Name.Contains("schaf", StringComparison.OrdinalIgnoreCase), $"Tier: {g.A.Marks[^1]}");

        // eine Kammer 20 Blöcke tiefer
        var cave = g.Feet.Offset(0, -20, 0);
        var blocks = new List<(BlockPos, ushort)>();
        for (int dx = -3; dx <= 3; dx++)
        for (int dz = -3; dz <= 3; dz++)
        for (int dy = -1; dy <= 3; dy++)
            blocks.Add((cave.Offset(dx, dy, dz), dy is -1 or 3 || System.Math.Abs(dx) == 3 || System.Math.Abs(dz) == 3 ? BlockIds.Stone : BlockIds.Air));
        g.Set([.. blocks]);
        g.A.SendChat($"/tp {cave.X} {cave.Y} {cave.Z}");
        g.Until(() => g.Server.PositionForTest("Anna") is { } p && System.Math.Abs(p.Y - cave.Y) < 1, "unten");
        Assert.True(g.Quick(cave.Offset(0, -1, -1)) is { Name: MarkRules.CaveName, Icon: MarkIcon.Cave }, "unter der Erde");
    }

    [Test]
    public static void MarksAreEditedSavedAndPrivate()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var g = new Game(second: true, keep: true, dir: null))
            {
                dir = g.Dir;
                g.A.AddMark(C + 100, 90, C - 50, "  Zinn \n hinten ", 0x9A5BD0, MarkIcon.Danger, true);
                g.A.AddMark(C - 7, 70, C, "", 0x57B038, MarkIcon.Tree, false);
                g.B!.AddMark(C, 64, C, "Bernds Truhe", 0xF6D23A, MarkIcon.Chest, false);
                g.Until(() => g.A.Marks.Count == 2 && g.B.Marks.Count == 1, "gesetzt");
                Assert.True(g.A.Marks[0] is { Name: "Zinn hinten", Rgb: 0x9A5BD0, Icon: MarkIcon.Danger, Pinned: true, X: C + 100, Y: 90, Z: C - 50 }, $"wie eingegeben: {g.A.Marks[0]}");
                Assert.Equal("Baum", g.A.Marks[1].Name, "ohne Namen heißt er wie sein Zeichen");
                Assert.True(g.B.Marks[0].Name == "Bernds Truhe" && g.A.Marks.All(m => m.Name != "Bernds Truhe"), "jeder sieht nur seine");

                int version = g.A.MarksVersion;
                g.A.ChangeMark(g.A.Marks[0] with { Name = "Zinn", Icon = MarkIcon.Ore, Rgb = 0xF4EFE2, Pinned = false, X = 5 });
                g.Until(() => g.A.Marks[0].Name == "Zinn", "geändert");
                Assert.True(g.A.Marks[0] is { Icon: MarkIcon.Ore, Rgb: 0xF4EFE2, Pinned: false, X: C + 100 } && g.A.MarksVersion > version, "alles außer dem Ort, und die Karte weiß es");
                g.B.RemoveMark(g.A.Marks[0]); // dieselbe Nummer hat bei Bernd dessen Truhe
                g.Until(() => g.B.Marks.Count == 0, "Bernd löscht seinen eigenen");
                g.A.RemoveMark(g.A.Marks[1]);
                g.Until(() => g.A.Marks.Count == 1, "gelöscht");
            }
            using var again = new Game(second: true, dir: dir, keep: true);
            again.Until(() => again.A.Marks.Count == 1, "nach dem Neustart wieder da");
            Assert.True(again.A.Marks[0] is { Name: "Zinn", Icon: MarkIcon.Ore, X: C + 100, Z: C - 50, Y: 90 }, $"unverändert: {again.A.Marks[0]}");
            again.Ticks(5);
            Assert.Equal(0, again.B!.Marks.Count, "Bernd hat keine");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void TooManyAtOnceAreIgnored()
    {
        using var g = new Game();
        for (int i = 0; i < 200; i++) g.A.AddMark(C + i * 10, 80, C, "Flut", 0, MarkIcon.Pin, false);
        g.Ticks(20);
        int came = g.A.Marks.Count;
        Assert.True(came >= (int)MarkRules.Burst && came <= MarkRules.Burst + MarkRules.PerSecond * 2, $"{came} von 200 auf einmal");
        g.A.AddMark(C, 80, C + 40, "danach", 0, MarkIcon.Pin, false);
        g.Until(() => g.A.Marks.Any(m => m.Name == "danach"), "wer sich mäßigt, kommt wieder dran");
    }

    [Test]
    public static void DeathLeavesAMark()
    {
        using var g = new Game();
        g.Ticks(5); // Willkommen und leere Listen sind da
        g.A.SendChat("/schaden 100");
        g.Until(() => g.A.IsDead && g.A.Marks.Count == 1, "Marker am Todesort");
        var first = g.A.Marks[0];
        Assert.True(first is { Name: MarkRules.DeathName, Icon: MarkIcon.Death, Pinned: true } && System.Math.Abs(first.X - g.Feet.X) <= 1 && System.Math.Abs(first.Z - g.Feet.Z) <= 1, $"dort, wo die Sachen liegen: {first}");
        g.A.AddMark(C, 80, C, "aus dem Jenseits", 0, MarkIcon.Pin, false);
        g.Ticks(5);
        Assert.Equal(1, g.A.Marks.Count, "Tote setzen keine Marker");
        g.A.Respawn();
        g.Until(() => !g.A.IsDead, "wieder da");
        g.A.SendChat($"/tp {g.Feet.X + 4} {g.Feet.Y} {g.Feet.Z + 4}");
        g.Until(() => g.Server.PositionForTest("Anna") is { } p && p.ToBlockPos().X == g.Feet.X + 4, "woanders");
        g.A.SendChat("/schaden 100");
        g.Until(() => g.A.IsDead && g.A.Marks is [{ } m] && m.Id != first.Id, "nur der letzte bleibt");
        Assert.Equal(g.Feet.X + 4, g.A.Marks[0].X, "am neuen Ort");
    }

    [Test]
    public static void WithoutTheMapThereAreNoMarks()
    {
        using var g = new Game();
        g.A.AddMark(C, 80, C, "vorher", 0, MarkIcon.Pin, false);
        g.Until(() => g.A.Marks.Count == 1, "gesetzt");
        g.Server.AllowMapForTest(false);
        g.Until(() => g.A.Marks.Count == 0, "die Welt verbietet die Karte: Marker verschwinden");
        g.A.AddMark(C, 80, C + 30, "heimlich", 0, MarkIcon.Pin, false);
        g.A.QuickMark(g.Eye, new Vec3d(0, 1, 0));
        g.A.SendChat("/schaden 100");
        g.Until(() => g.A.IsDead, "tot");
        g.Ticks(4);
        Assert.Equal(0, g.A.Marks.Count, "nichts davon geht");
        g.Server.AllowMapForTest(true);
        g.Until(() => g.A.Marks.Count == 1, "wieder erlaubt");
        Assert.Equal("vorher", g.A.Marks[0].Name, "nur der alte ist da, auch kein Todesmarker");
    }

    [Test]
    public static void AWorldWithoutMapRefusesFromTheStart()
    {
        using var g = new Game(map: false);
        Assert.True(!g.A.MapAllowed, "das Spiel weiß es");
        g.A.QuickMark(g.Eye, new Vec3d(0, 1, 0));
        g.A.AddMark(C, 80, C, "heimlich", 0, MarkIcon.Pin, false);
        g.Ticks(8);
        Assert.Equal(0, g.A.Marks.Count, "keine Marker");
    }

    /// <summary>Ein Punkt des Bilds: Farbe und Deckkraft.</summary>
    private static (int R, int G, int B, int A) At(byte[] p, int size, int x, int y) => (p[(y * size + x) * 4], p[(y * size + x) * 4 + 1], p[(y * size + x) * 4 + 2], p[(y * size + x) * 4 + 3]);

    [Test]
    public static void IconsHaveADarkRimAndStayApart()
    {
        foreach (int size in (int[])[20, 26, 36, 48]) // kleine Karte, große Karte, unter der Maus, Reserve
        {
            var drawn = new Dictionary<MarkIcon, byte[]>();
            foreach (var icon in Enum.GetValues<MarkIcon>())
            foreach (int rgb in (int[])[0xF2EEE2, 0x33333A]) // die hellste und die dunkelste Farbe
            {
                var p = drawn[icon] = MarkPaint.Icon(icon, rgb, size);
                Assert.Equal(size * size * 4, p.Length, "Bildgröße");
                int first = 0, rows = 0;
                for (int y = 0; y < size; y++)
                {
                    int x = 0;
                    while (x < size && At(p, size, x, y).A < 250) x++;
                    if (x == size) continue;
                    rows++;
                    int Sum(int px) => px < size && At(p, size, px, y) is { A: >= 250 } c ? c.R + c.G + c.B : 765;
                    if (Math.Min(Sum(x), Sum(x + 1)) < 330) first++; // einer der ersten zwei vollen Punkte von links gehört zum Rand
                }
                Assert.True(rows >= size * 0.6 && first >= rows * 0.9, $"{icon} in {size}: ringsum dunkel gefasst ({first} von {rows} Zeilen)");
                Assert.True(At(p, size, 0, 0).A < 60 && At(p, size, size - 1, 0).A < 60, $"{icon} in {size}: die Ecken bleiben frei");
            }
            foreach (var (a, pa) in drawn)
            foreach (var (b, pb) in drawn)
                if (a < b) Assert.True(Enumerable.Range(0, size * size).Count(i => Math.Abs(pa[i * 4 + 3] - pb[i * 4 + 3]) > 128 || Math.Abs(pa[i * 4] - pb[i * 4]) > 40) > size * size / 12, $"{a} und {b} in {size} sind verschieden");
        }
    }

    /// <summary>So viele Punkte des Bilds haben die Farbe dieses Erzes, gedämpft wie alles auf der Karte.</summary>
    private static int Colored(byte[] p, int kind)
    {
        int rgb = MarkPaint.Pigment(OreScan.Kinds[kind].Rgb);
        return Enumerable.Range(0, p.Length / 4).Count(i => p[i * 4 + 3] == 255
            && Math.Abs(p[i * 4] - (rgb >> 16 & 255)) + Math.Abs(p[i * 4 + 1] - (rgb >> 8 & 255)) + Math.Abs(p[i * 4 + 2] - (rgb & 255)) < 12);
    }

    private static int Full(byte[] p) => Enumerable.Range(0, p.Length / 4).Count(i => p[i * 4 + 3] == 255);

    [Test]
    public static void ASampleShowsItsStrongestOre()
    {
        int n = OreScan.Kinds.Length;
        foreach (int size in (int[])[14, 16, 24, 30]) // kleine Karte, große Karte in drei Zoomstufen
        {
            var ring = MarkPaint.Level(0, 0, size);
            Assert.True(MarkPaint.Sample(new byte[n], size).SequenceEqual(ring), "ganz ohne Spur: nur ein kleiner, leerer Ring");
            for (int k = 0; k < n; k++)
            {
                int seen = 0, alone = Full(ring);
                for (byte level = 1; level <= OreTraces.MaxLevel; level++)
                {
                    // ein zweites, schwächeres Erz ändert nichts: Es zählt das stärkste
                    var p = MarkPaint.Sample(Levels((k, level), ((k + 1) % n, (byte)(level - 1))), size);
                    Assert.True(Colored(p, k) > seen && Colored(p, (k + 1) % n) == 0, $"{OreScan.Kinds[k].Name}, Stufe {level} in {size}: Farbe des stärksten Erzes, und der Punkt wächst ({seen} auf {Colored(p, k)})");
                    seen = Colored(p, k);
                    int full = Full(MarkPaint.Level(k, level, size));
                    Assert.True(full >= alone && MarkPaint.LevelRgb(k, level) != MarkPaint.LevelRgb(k, (byte)(level - 1)), $"{OreScan.Kinds[k].Name} allein, Stufe {level} in {size}: größer und heller");
                    alone = full;
                }
            }
        }
        var both = MarkPaint.Sample(Levels((0, 3), (3, 3), (1, 2)), 30);
        int a = Colored(both, 0), b = Colored(both, 3);
        Assert.True(a > 20 && Math.Abs(a - b) <= a / 4 && Colored(both, 1) == 0, $"zwei gleich starke teilen sich den Punkt ({a} und {b})");
        Assert.Equal(MarkPaint.MaxShares, MarkPaint.Strongest([.. Enumerable.Repeat((byte)2, n)]).Length, "in mehr Stücke zerfällt er nicht");
        Assert.True(MarkPaint.Strongest(Levels((2, 1))) is [2] && MarkPaint.Strongest(Levels()).Length == 0, "was niemand weiß, zählt nicht");
    }

    [Test]
    public static void MutedColorsStayApart()
    {
        static double Apart(int a, int b) => Math.Sqrt(Enumerable.Range(0, 3).Sum(i => Math.Pow((a >> 8 * i & 255) - (b >> 8 * i & 255), 2)));
        foreach (var rgbs in (int[][])[[.. MarkRules.Colors.Select(c => c.Rgb)], [.. OreScan.Kinds.Select(k => k.Rgb)]])
            for (int i = 0; i < rgbs.Length; i++)
            for (int k = 0; k < i; k++)
                Assert.True(Apart(MarkPaint.Pigment(rgbs[i]), MarkPaint.Pigment(rgbs[k])) > 30, $"{rgbs[i]:x6} und {rgbs[k]:x6} sind auf der Karte noch zu unterscheiden ({Apart(MarkPaint.Pigment(rgbs[i]), MarkPaint.Pigment(rgbs[k])):0})");
    }

    [Test]
    public static void ArrowsPointWhereOneLooks()
    {
        const int size = 34;
        foreach (var (yaw, x, z) in new[] { (0.0, 0, -1), (Math.PI / 2, -1, 0), (Math.PI, 0, 1), (-Math.PI / 2, 1, 0), (5 * Math.PI / 2, -1, 0) }) // 0 schaut nach Norden, größer dreht nach links
        {
            var p = MarkPaint.Me(MarkPaint.TurnOf(yaw), 12, size);
            int Full(int way) => Enumerable.Range(0, 14).Count(k => At(p, size, size / 2 + way * x * k, size / 2 + way * z * k).A == 255);
            Assert.True(Full(1) > 9 && Full(-1) < 9, $"Blick {yaw:0.0}: die Spitze liegt vorn ({Full(1)} Punkte), hinten ist die Kerbe ({Full(-1)})");
        }
    }

    [Test]
    public static void ASampleGoesOnTheMapByItself()
    {
        string dir;
        using (var g = new Game(second: true, keep: true))
        {
            dir = g.Dir;
            g.Until(() => g.A.OffHand.IsEmpty && Enumerable.Range(0, g.A.Inventory.Size).All(i => g.A.Inventory[i].IsEmpty), "Anna hat nichts dabei");
            g.Events.Clear();
            var sample = new OreSample(SampleSource.Hammer, g.Feet.X, g.Feet.Z, Levels((0, 4), (1, 1)));
            g.Server.RecordSampleForTest("Anna", sample);
            g.Until(() => g.A.Samples.Count == 1, "eingetragen");
            Assert.True(g.A.Samples[0].Levels.SequenceEqual(sample.Levels) && g.A.Samples[0].X == g.Feet.X, "wie genommen");
            g.Until(() => g.Events.OfType<ClientEvent.SoundPlayed>().Any(e => e.Sound == Sound.MapScribble), "der Stift kratzt");
            g.Server.RecordSampleForTest("Anna", new OreSample(SampleSource.Core, g.Feet.X + 40, g.Feet.Z, Levels((2, 5)), [0, 0, 33, 0, 0, 0, 0]));
            g.Until(() => g.A.Samples.Count == 2, "die zweite daneben");
            Assert.Equal(0, g.B!.Samples.Count, "nur auf Annas Karte");
        }
        try
        {
            using var again = new Game(dir: dir, keep: true);
            again.Until(() => again.A.Samples.Count == 2, "nach dem Neustart noch da");
            Assert.True(again.A.Samples[1] is { Source: SampleSource.Core, Depths: { } d } && d[2] == 33 && again.A.Samples[0].Levels[0] == 4, "mit Stufe und Tiefe");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void WithoutTheMapSamplesWaitUnseen()
    {
        string dir;
        using (var g = new Game(map: false, keep: true))
        {
            dir = g.Dir;
            g.Events.Clear();
            g.Server.RecordSampleForTest("Anna", new OreSample(SampleSource.Hammer, C, C, Levels((0, 4))));
            g.Ticks(8);
            Assert.True(g.A.Samples.Count == 0 && !g.Events.OfType<ClientEvent.SoundPlayed>().Any(e => e.Sound == Sound.MapScribble), "nichts zu sehen und zu hören");
        }
        try
        {
            using var again = new Game(dir: dir, keep: true, map: false);
            again.Ticks(8);
            Assert.Equal(0, again.A.Samples.Count, "auch nach dem Neustart nicht");
            again.Server.AllowMapForTest(true);
            again.Until(() => again.A.Samples.Count == 1, "die Karte ist erlaubt: Die Probe ist da");
            Assert.True(again.A.Samples[0].X == C && again.A.Samples[0].Levels[0] == 4, "wie genommen");
            again.Server.AllowMapForTest(false);
            again.Until(() => again.A.Samples.Count == 0, "wieder verboten: Sie verschwindet");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
