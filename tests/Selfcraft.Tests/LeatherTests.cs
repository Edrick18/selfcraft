using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Rüstungs-Baukasten Schritt 3: Leder gerben, die Lederteile (Rezepte, Flicken, Symbole) und die Artikel zu Schadensarten und Rüstung.</summary>
public static class LeatherTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    // ---------------- Gerben im Fass ----------------

    [Test]
    public static void TanningTakesTwoStepsInTheBarrel()
    {
        // Gerbbrühe: Wasser und Eichensamen, für das ganze Wasser oder gar nicht
        Assert.True(Barrels.For(ItemIds.WaterLiquid, ItemIds.OakSeed) is { ItemsPerLiter: Tanning.AcornsPerLiter, OutLiquid: ItemIds.TanLiquid }, "Brühe aus Wasser und Eicheln");
        Assert.True(Barrels.For(ItemIds.TanLiquid, ItemIds.Hide) is { ItemsPerLiter: Tanning.HidesPerLiter, OutItem: ItemIds.Leather, OutPerLiter: Tanning.HidesPerLiter }, "Leder aus Rohfell in Brühe");
        Assert.True(Barrels.For(ItemIds.WaterLiquid, ItemIds.Hide) is null, "Rohfell allein in Wasser wird nichts");
        Assert.True(Barrels.For(ItemIds.TanLiquid, ItemIds.OakSeed) is null, "Eicheln in Brühe auch nicht");

        int acorns = Tanning.AcornsPerLiter, hides = Tanning.HidesPerLiter;
        ItemStack[] barrel = [S(ItemIds.OakSeed, acorns * 8 - 1), ItemStack.Empty, S(ItemIds.WaterLiquid, 8)];
        Assert.True(!Barrels.Mix(barrel), $"{acorns * 8 - 1} Eicheln reichen nicht für 8 Liter");
        barrel[Barrels.InputSlot] = S(ItemIds.OakSeed, acorns * 8 + 3);
        Assert.True(Barrels.Mix(barrel) && barrel[Barrels.LiquidSlot] == S(ItemIds.TanLiquid, 8) && barrel[Barrels.InputSlot] == S(ItemIds.OakSeed, 3), "8 l Gerbbrühe, 3 Eicheln übrig");

        // Rohfell: je Liter Brühe so viele Felle, der Rest bleibt
        barrel[Barrels.InputSlot] = S(ItemIds.Hide, 3 * hides);
        Assert.True(Barrels.Mix(barrel) && barrel[Barrels.OutputSlot] == S(ItemIds.Leather, 3 * hides) && barrel[Barrels.LiquidSlot] == S(ItemIds.TanLiquid, 5)
                    && barrel[Barrels.InputSlot].IsEmpty, "3 l Brühe verbraucht, 5 l bleiben");
        barrel[Barrels.InputSlot] = S(ItemIds.Hide, 7 * hides);
        Assert.True(Barrels.Mix(barrel) && barrel[Barrels.OutputSlot] == S(ItemIds.Leather, 8 * hides) && barrel[Barrels.LiquidSlot].IsEmpty
                    && barrel[Barrels.InputSlot] == S(ItemIds.Hide, 2 * hides), "5 l Brühe verbraucht, 2 l Felle übrig");

        // ein belegtes Ergebnisfeld mit etwas anderem blockiert
        ItemStack[] blocked = [S(ItemIds.Hide, 2), S(ItemIds.Quark, 1), S(ItemIds.TanLiquid, 4)];
        Assert.True(!Barrels.Mix(blocked), "Ergebnisfeld belegt");
        Assert.True(Barrels.IsIngredient(ItemIds.OakSeed) && Barrels.IsIngredient(ItemIds.Hide), "Eicheln und Rohfell kommen ins Zutatenfeld");
        Assert.True(ContainerRules.Accepts(ContainerKind.Barrel, Barrels.InputSlot, ItemIds.Hide) && ContainerRules.Accepts(ContainerKind.Barrel, Barrels.InputSlot, ItemIds.OakSeed),
            "das Fenster nimmt beides an");
    }

    [Test]
    public static void TanLiquidTravelsInTheBucketLikeTheOtherLiquids()
    {
        var full = Barrels.Bucket(ItemIds.TanLiquid, 7);
        Assert.True(full is { Id: ItemIds.BucketTan, Data: 7 } && Barrels.LiquidIn(full.Id) == ItemIds.TanLiquid && Barrels.LitersIn(full) == 7, "Eimer mit 7 l");
        Assert.True(Barrels.IsLiquid(ItemIds.TanLiquid) && Barrels.IsBucket(ItemIds.BucketTan) && Barrels.LiquidName(ItemIds.TanLiquid) == "Gerbbrühe", "Flüssigkeit und Name");
        Assert.True(!ItemCatalog.Listed.Any(d => d.Id is ItemIds.TanLiquid or ItemIds.BucketTan), "Flüssigkeit und Eimer stehen nicht in der Liste");
        Assert.Equal(ItemIds.Leather, Lexicon.ItemFor(ItemIds.BucketTan), "die Hilfe zum Eimer führt zum Leder");

        // ins leere Fass gießen, nicht ins Wasser; mit dem leeren Eimer wieder herausschöpfen
        ItemStack[] empty = [ItemStack.Empty, ItemStack.Empty, ItemStack.Empty];
        Assert.True(Barrels.UseBucket(empty, full) is { Id: ItemIds.Bucket } && empty[Barrels.LiquidSlot] == S(ItemIds.TanLiquid, 7), "Brühe ins leere Fass");
        ItemStack[] water = [ItemStack.Empty, ItemStack.Empty, S(ItemIds.WaterLiquid, 5)];
        Assert.True(Barrels.UseBucket(water, full) is null, "Brühe mischt sich nicht mit Wasser");
        Assert.True(Barrels.UseBucket(empty, S(ItemIds.Bucket)) is { Id: ItemIds.BucketTan, Data: 7 } && empty[Barrels.LiquidSlot].IsEmpty, "Brühe herausgeschöpft");
    }

    [Test]
    public static void LeatherIsInTheBookWithItsWayOfMaking()
    {
        Assert.True(ItemCatalog.Listed.Any(d => d.Id == ItemIds.Leather) && Name(ItemIds.Leather) == "Leder", "Leder steht im Nachschlagewerk");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.Leather).Any(p => p.Station == ContainerKind.Barrel && p.Input == ItemIds.Hide && p.Verb == "gerben"
                                                                          && p.Note.Contains("Gerbbrühe")), "Gerben im Fass");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.TanLiquid).Any(p => p.Station == ContainerKind.Barrel && p.Input == ItemIds.OakSeed && p.Verb == "ansetzen"
                                                                         && p.Note.Contains("Wasser")), "Gerbbrühe im Fass");
        Assert.True(ItemCatalog.Source(ItemIds.Leather).Contains("Eichensamen") && ItemCatalog.Source(ItemIds.Leather).Contains("Rohfell"), "So stellt man es her");
        Assert.Equal("guide:gerben", Lexicon.HelpFor(ItemIds.Leather), "Hilfe zum Leder");
        Assert.True(ItemCatalog.OtherUses(ItemIds.Leather).Contains("Flicken am Rüstungsständer") && ItemCatalog.OtherUses(ItemIds.Leather).Contains("Lederteile"), "zum Flicken");

        var page = Lexicon.Find(Lexicon.ItemPageId(ItemIds.Leather))!;
        Assert.True(page.Parts.Any(p => p.Kind == PartKind.Recipes) && page.Parts.Any(p => p.Kind == PartKind.Uses), "Herstellung und Verwendung");
        var guide = Lexicon.Find("guide:gerben")!;
        Assert.True(guide.Parts.Any(p => p.Kind == PartKind.Table && p.Lines.Any(l => l.StartsWith("Rohfell gerben|", StringComparison.Ordinal)))
                    && guide.Parts.Any(p => p.Kind == PartKind.Recipes && p.Ids.Contains(ItemIds.Leather)), "Artikel mit Tabelle und Verfahren");
        Assert.True(Lexicon.Search("Gerben").Any(p => p.Id == "guide:gerben") && Lexicon.Search("schadensarten").Any(p => p.Id == "guide:schaden"), "beide Artikel lassen sich suchen");
    }

    /// <summary>Von Eicheln und Wasser bis zum Leder, über Eimer, Fass und Netz.</summary>
    [Test]
    public static void FromAcornsAndHidesToLeatherOnTheServer()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var barrel = feet.Offset(2, 0, 0);
            server.SetBlocks((barrel.Offset(0, -1, 0), BlockIds.Stone), (barrel, BlockIds.Barrel));
            Assert.Eventually(() => a.World.GetBlock(barrel) == BlockIds.Barrel, Pump, "Fass");

            void Hold(ItemStack stack)
            {
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, stack);
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count && a.Inventory[0].Data == stack.Data, Pump, "in der Hand");
            }
            (ItemStack Input, ItemStack Output, ItemStack Liquid) Barrel() => server.BarrelForTest(barrel)!.Value;

            // Wasser hinein, Eicheln dazu: Gerbbrühe
            Hold(Barrels.Bucket(ItemIds.WaterLiquid, 10));
            a.UseBlock(barrel, false);
            Assert.Eventually(() => Barrel().Liquid == S(ItemIds.WaterLiquid, 10), Pump, "Wasser im Fass");
            server.PutInContainerForTest(barrel, Barrels.InputSlot, S(ItemIds.OakSeed, Tanning.AcornsPerLiter * 10));
            Assert.Eventually(() => Barrel() is { Liquid: { Id: ItemIds.TanLiquid, Count: 10 }, Input.IsEmpty: true }, Pump, "Gerbbrühe");

            // Rohfell hinein: Leder
            server.PutInContainerForTest(barrel, Barrels.InputSlot, S(ItemIds.Hide, 6 * Tanning.HidesPerLiter));
            Assert.Eventually(() => Barrel() is { Output: { Id: ItemIds.Leather } out6, Liquid: { Id: ItemIds.TanLiquid, Count: 4 } } && out6.Count == 6 * Tanning.HidesPerLiter, Pump, "Leder");

            // die Brühe, die übrig ist, im Eimer herausschöpfen und im Fass wieder ausgießen
            Hold(S(ItemIds.Bucket));
            a.UseBlock(barrel, false);
            Assert.Eventually(() => a.Inventory[0] is { Id: ItemIds.BucketTan, Data: 4 } && Barrel().Liquid.IsEmpty, Pump, "Eimer mit 4 l Gerbbrühe");
            a.UseBlock(barrel, false);
            Assert.Eventually(() => a.Inventory[0].Id == ItemIds.Bucket && Barrel().Liquid == S(ItemIds.TanLiquid, 4), Pump, "wieder im Fass");

            // das Wasser lässt sich dann nicht dazugießen
            Hold(Barrels.Bucket(ItemIds.WaterLiquid, 3));
            a.UseBlock(barrel, false);
            Thread.Sleep(250);
            Assert.True(Barrel().Liquid == S(ItemIds.TanLiquid, 4) && a.Inventory[0].Id == ItemIds.BucketWater, "kein Wasser in Gerbbrühe");
        }
        finally { Directory.Delete(dir, true); }
    }

    // ---------------- Die Lederteile ----------------

    [Test]
    public static void EveryLeatherPartIsCraftableMendableAndHasItsPlace()
    {
        int[] hides = [2, 4, 2, 1, 1, 3, 1, 2]; // Kopf, Brust, Schultern, Oberarme, Unterarme, Oberschenkel, Knie, Unterschenkel
        int totalLeather = 0, totalCord = 0;
        for (int s = 0; s < ArmorParts.BodySpots; s++)
        {
            var spot = (ArmorSpot)s;
            ushort part = ArmorParts.Id(spot, ArmorForm.Leather, ArmorStuff.Leather);
            var r = Recipes.All.Single(x => x.Output.Id == part);
            Assert.Equal(1010 + s, r.Id, $"{Name(part)}: Rezeptnummer");
            Assert.Equal(hides[s], Tanning.LeatherFor(spot), $"{Name(part)}: Leder laut Tabelle");
            int leather = Enumerable.Range(0, r.Inputs.Length).Where(i => r.Inputs[i] == ItemIds.Leather).Sum(r.Amount);
            int cord = Enumerable.Range(0, r.Inputs.Length).Where(i => r.Inputs[i] == ItemIds.Cordage).Sum(r.Amount);
            Assert.True(leather == hides[s] && cord == 2 && r.Inputs.Length == 3 && r.Shape is not null, $"{Name(part)}: {hides[s]} Leder und Zwirn in zwei Feldern ({r.InputText})");
            totalLeather += leather;
            totalCord += cord;

            // im Raster: genau diese Lage ergibt genau dieses Teil
            var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
            for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = S(r.Inputs[i], r.Amount(i));
            Assert.Equal(r.Id, Recipes.Match(grid)?.Id ?? -1, $"{Name(part)}: im Raster");
            int skin = Array.IndexOf(r.Inputs, ItemIds.Leather);
            if (hides[s] > 1)
            {
                grid[r.SlotOf(skin)] = S(ItemIds.Leather, hides[s] - 1);
                Assert.True(Recipes.Match(grid)?.Id != r.Id, $"{Name(part)}: zu wenig Leder");
            }

            // flicken: Leder, ein Stück gibt die halbe Haltbarkeit zurück
            var info = ArmorParts.Info(part)!;
            Assert.Equal(ItemIds.Leather, ArmorParts.RepairItem(info), $"{Name(part)}: geflickt wird mit Leder");
            var worn = S(part) with { Data = info.Durability };
            Assert.Equal(2, ArmorParts.RepairUnits(worn), $"{Name(part)}: kaputt braucht zwei Stück Leder");
            Assert.Equal(0, ArmorParts.Repaired(worn, 2).Data, $"{Name(part)}: danach ganz");
            Assert.Equal(info.Durability - (info.Durability + 1) / 2, ArmorParts.Repaired(worn, 1).Data, $"{Name(part)}: ein Stück: halb");
        }
        Assert.True(totalLeather == 16 && totalCord == 16, $"voller Satz: {totalLeather} Leder und {totalCord} Zwirn");
        var cost = ArmorParts.RepairCost([S(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Leather, ArmorStuff.Leather)) with { Data = 1 },
            S(ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Leather, ArmorStuff.Leather)) with { Data = 100 }]);
        Assert.True(cost.Count == 1 && cost[ItemIds.Leather] == 3, "Flickmaterial: Leder");
        Recipes.CheckDistinct();
    }

    [Test]
    public static void LeatherPartsAndTheirMaterialHaveIcons()
    {
        var icons = new HashSet<string>();
        ushort[] things = [ItemIds.Leather, ItemIds.TanLiquid, ItemIds.BucketTan,
            .. Enumerable.Range(0, ArmorParts.BodySpots).Select(s => ArmorParts.Id((ArmorSpot)s, ArmorForm.Leather, ArmorStuff.Leather))];
        foreach (ushort id in things)
        {
            int tile = ItemRegistry.Get(id).Tile;
            var small = TextureAtlas.BuildGridRgba(tile);
            var fine = TextureAtlas.BuildTileRgba(tile);
            int Solid(byte[] rgba) => Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] >= 128);
            Assert.True(Solid(small) >= 25 && Solid(fine) >= 100 && Solid(fine) < 900, $"{Name(id)}: Bild mit Umriss ({Solid(small)}, {Solid(fine)})");
            Assert.True(icons.Add(Convert.ToBase64String(fine)), $"{Name(id)}: eigenes Bild");
            Assert.True(tile >= BlockRegistry.TileArmorPart0 && tile < BlockRegistry.TileCount, $"{Name(id)}: Kachel liegt in der Tabelle");
        }
        // Leder ist braun (Rot vor Grün vor Blau), nicht grau wie Metall: im Mittel über die gezeichneten Punkte
        foreach (ushort id in things.Skip(3))
        {
            var fine = TextureAtlas.BuildTileRgba(ItemRegistry.Get(id).Tile);
            long r = 0, g = 0, b = 0, n = 0;
            for (int i = 0; i < fine.Length; i += 4)
                if (fine[i + 3] >= 128) { r += fine[i]; g += fine[i + 1]; b += fine[i + 2]; n++; }
            Assert.True(r / n > g / n + 12 && g / n > b / n + 10, $"{Name(id)}: braun statt grau ({r / n}, {g / n}, {b / n})");
        }
    }

    // ---------------- Nachschlagewerk ----------------

    [Test]
    public static void ItemPagesNameDamageTypesAndProtectionPerType()
    {
        IReadOnlyList<string> Rows(ushort id) => Lexicon.Find(Lexicon.ItemPageId(id))!.Parts.First(p => p.Kind == PartKind.Table).Lines;
        Assert.True(Rows(ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Sword, Form: ToolForm.Standard, Tier: 4 }).Id).Contains("Schadensart|Hieb"), "Schwert: Hieb");
        Assert.True(Rows(ItemRegistry.All.First(d => d.Tool is { Form: ToolForm.Mace }).Id).Contains("Schadensart|Wucht"), "Streitkolben: Wucht");
        Assert.True(Rows(ItemRegistry.All.First(d => d.Tool is { Form: ToolForm.WarPick }).Id).Contains("Schadensart|Stich"), "Rabenschnabel: Stich");
        Assert.True(Rows(ItemRegistry.All.First(d => d.Tool is { Kind: ToolKind.Spear, Form: ToolForm.Standard }).Id).Contains("Schadensart|Stich"), "Speer: Stich");
        Assert.True(!Rows(ItemIds.Leather).Any(l => l.StartsWith("Schadensart", StringComparison.Ordinal)), "Leder ist keine Waffe");

        foreach (int s in Enumerable.Range(0, ArmorParts.BodySpots))
        {
            var spot = (ArmorSpot)s;
            ushort part = ArmorParts.Id(spot, ArmorForm.Leather, ArmorStuff.Leather);
            var rows = Rows(part);
            ItemStack[] alone = [S(part)];
            var zone = ArmorParts.Zone(spot);
            foreach (var type in DamageTypes.All)
                Assert.True(rows.Contains($"Schutz gegen {DamageTypes.Name(type)}|{ArmorParts.PieceProtection(alone, zone, type) * 100:0.#} %"),
                    $"{Name(part)}: Schutz gegen {DamageTypes.Name(type)} ({string.Join(", ", rows)})");
            Assert.True(rows.Contains("Material|Leder") && rows.Contains("Bauart|Leder") && rows.Contains("Braucht darunter|Polster")
                        && rows.Contains($"Flicken mit|{Name(ItemIds.Leather)}"), $"{Name(part)}: {string.Join(", ", rows)}");
            Assert.True(ItemCatalog.Source(part).Contains("Hiebe") && ItemCatalog.Source(part).Contains("Wucht") && ItemCatalog.Source(part).Contains("Stiche"),
                $"{Name(part)}: Beschreibung nennt, wogegen es hält: {ItemCatalog.Source(part)}");
        }
        Assert.True(Rows(ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Bone)).All(l => !l.StartsWith("Schutz gegen", StringComparison.Ordinal)), "Zier schützt nicht");
    }

    [Test]
    public static void ArmorGuideTablesCoverEveryFormAndLeather()
    {
        var guide = Lexicon.Find("guide:ruestung")!;
        var tables = guide.Parts.Where(p => p.Kind == PartKind.Table).ToList();
        foreach (var table in tables)
            Assert.True(table.Lines.All(l => l.Split('|').Length == table.Lines[0].Split('|').Length), $"Spalten: {table.Lines[0]}");

        var resist = tables.Single(t => t.Lines[0] == "Bauart hält gegen|Hieb|Stich|Wucht").Lines.Skip(1).ToArray();
        ArmorForm[] forms = [ArmorForm.Padding, ArmorForm.Chain, ArmorForm.Plate, ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine, ArmorForm.Leather];
        Assert.Equal(forms.Length, resist.Length, "eine Zeile je Bauart");
        foreach (var (form, line) in forms.Zip(resist))
            Assert.Equal($"{ArmorParts.FormName(form)}|" + string.Join("|", DamageTypes.All.Select(t => $"{ArmorParts.Resist(form, t) * 100:0} %")), line, "Zeile " + ArmorParts.FormName(form));

        var cost = tables.Single(t => t.Lines[0] == "Stelle|Leder|Zwirn").Lines;
        Assert.True(cost.Contains("Brust|4|2") && cost.Contains("Voller Satz|16|16") && cost.Count == 1 + ArmorParts.BodySpots + 1, string.Join(", ", cost));
        Assert.True(guide.Parts.Any(p => p.Kind == PartKind.Recipes && p.Ids.Contains(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Leather, ArmorStuff.Leather))), "Rezepte der Lederteile");
        Assert.True(guide.Parts.Any(p => p.Kind == PartKind.See && p.Lines.Contains("guide:gerben") && p.Lines.Contains("guide:schaden")), "Verweise auf Gerben und Schadensarten");
        // die Tabelle der Materialien rechnet nicht mit Metall, wo keines ist
        Assert.True(!tables.Single(t => t.Lines[0].StartsWith("Material|", StringComparison.Ordinal)).Lines.Any(l => l.StartsWith("Leder|", StringComparison.Ordinal)),
            "Leder gehört nicht in die Tabelle der Materialien");
    }

    [Test]
    public static void DamageGuideListsWeaponsCreaturesAndAdvice()
    {
        var guide = Lexicon.Find("guide:schaden")!;
        var tables = guide.Parts.Where(p => p.Kind == PartKind.Table).ToList();
        foreach (var table in tables)
            Assert.True(table.Lines.All(l => l.Split('|').Length == table.Lines[0].Split('|').Length), $"Spalten: {table.Lines[0]}");

        // Tiere: eine Zeile je Art, mit Angriff und Rüstung gegen jede Schadensart (aus den Werten der Tiere)
        var foes = tables.Single(t => t.Lines[0].StartsWith("Tier|", StringComparison.Ordinal)).Lines;
        Assert.Equal(Creatures.All.Count + 1, foes.Count, "eine Zeile je Tier");
        foreach (var c in Creatures.All)
        {
            string line = foes.Single(l => l.StartsWith(c.Name + "|", StringComparison.Ordinal));
            var cells = line.Split('|');
            Assert.Equal(c.Damage > 0 ? DamageTypes.Name(c.Attack) : "greift nicht an", cells[1], $"{c.Name}: Angriffsart");
            for (int t = 0; t < DamageTypes.Count; t++)
            {
                float a = c.ArmorAgainst(DamageTypes.All[t]);
                Assert.Equal(a > 0 ? $"{a * 100:0} %" : "–", cells[3 + t], $"{c.Name}: Rüstung gegen {DamageTypes.Name(DamageTypes.All[t])}");
            }
        }

        // Rat: je Bauart, wogegen sie schwach ist; Kette: stechen oder wuchten
        var advice = tables.Single(t => t.Lines[0].StartsWith("Wer das trägt|", StringComparison.Ordinal)).Lines;
        Assert.Equal(7 + 1, advice.Count, "eine Zeile je Bauart");
        Assert.True(advice.Contains("Kette|stechen oder wuchten|hauen"), "gegen Kette: stechen oder wuchten (" + string.Join(", ", advice) + ")");
        Assert.True(advice.Any(l => l.StartsWith("Platte|wuchten|", StringComparison.Ordinal)) && advice.Any(l => l.StartsWith("Leder|stechen|", StringComparison.Ordinal)), "Platte und Leder");

        // Waffen nach Art: jede Zeile nennt genau die Waffen, die DamageTypes.Of dazu sagt
        string Line(string start) => guide.Parts.Where(p => p.Kind == PartKind.List).SelectMany(p => p.Lines).Single(l => l.StartsWith(start, StringComparison.Ordinal));
        foreach (var d in ItemRegistry.All.Where(d => d.Tool is not null && Lexicon.WeaponName(d.Tool!) is not null))
        {
            var type = DamageTypes.Of(d.Tool);
            foreach (var other in DamageTypes.All)
                Assert.True(Line(DamageTypes.Name(other) + ": ").Split(". ")[0].Contains(Lexicon.WeaponName(d.Tool!)!, StringComparison.Ordinal) == (other == type),
                    $"{d.Name} ({Lexicon.WeaponName(d.Tool!)}) steht unter {DamageTypes.Name(type)}, nicht anders");
        }
        foreach (var d in ItemRegistry.All.Where(d => d.Tool is { Kind: ToolKind.Sword or ToolKind.Spear }))
            Assert.True(Lexicon.WeaponName(d.Tool!) is not null, $"{d.Name}: Name der Waffenart");
        Assert.True(Line("Geschosse").Contains("Hieb: Jagdpfeile mit Breitspitze") && Line("Geschosse").Contains("Stich: Pfeile"), "Geschosse: " + Line("Geschosse"));
        Assert.True(Line("Wucht: ").Contains("Faust"), "die Faust wuchtet");
    }
}
