using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Rüstungs-Baukasten, Inhalt: Rezepte, Kettenringe und Plättchen am Amboss, frühere Rüstung, Nachschlagewerk und Symbole.</summary>
public static class ArmorContentTests
{
    private static readonly ushort[] Parts = [.. Enumerable.Range(0, ArmorParts.Count).Select(ArmorParts.IdAt)];
    private static readonly ushort[] Rings = [.. ArmorParts.Metals_.Select(ArmorParts.ChainRings)];
    private static readonly ushort[] Platelets = [.. ArmorParts.Metals_.Select(ArmorParts.Platelets)];
    private static readonly ushort[] Whole = [ItemIds.HeadArmor, ItemIds.BodyArmor, ItemIds.LegArmor];

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static bool IsArmorRecipe(Recipe r) => ArmorParts.IsPart(r.Output.Id) || r.Output.Id is ItemIds.SewingKit or BlockIds.ArmorStand;

    /// <summary>Alle Lagen eines Rezepts im Raster: verschoben und gespiegelt (ohne Form nur oben links).</summary>
    private static IEnumerable<ItemStack[]> Grids(Recipe r, int stack)
    {
        var cells = r.Cells;
        foreach (bool mirror in r.Shape is null ? new[] { false } : [false, true])
        {
            var shaped = cells.Select(c => mirror ? c / 3 * 3 + (2 - c % 3) : c).ToArray();
            int minR = shaped.Min(c => c / 3), minC = shaped.Min(c => c % 3), maxR = shaped.Max(c => c / 3), maxC = shaped.Max(c => c % 3);
            for (int dr = -minR; dr + maxR < 3; dr++)
            for (int dc = -minC; dc + maxC < 3; dc++)
            {
                var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
                for (int i = 0; i < r.Inputs.Length; i++)
                    grid[shaped[i] + dr * 3 + dc] = new ItemStack(r.Inputs[i], System.Math.Max(stack, r.Amount(i)));
                if (r.Tool != ToolKind.None) grid[shaped[^1] + dr * 3 + dc] = new ItemStack(Recipes.ExampleTool(r.Tool), 1);
                yield return grid;
                if (r.Shape is null) yield break;
            }
        }
    }

    [Test]
    public static void ArmorRecipesCollideWithNothing()
    {
        Recipes.CheckDistinct();
        foreach (var r in Recipes.All)
        foreach (int stack in new[] { 1, 64 }) // auch mit ganzen Stapeln in den Feldern
        foreach (var grid in Grids(r, stack))
        {
            var got = Recipes.Match(grid);
            if (IsArmorRecipe(r)) Assert.Equal(r.Id, got?.Id ?? -1, $"Raster von {Name(r.Output.Id)} (Rezept {r.Id})");
            else Assert.True(got is null || !IsArmorRecipe(got), $"Rezept {r.Id} ergäbe {Name(got?.Output.Id ?? 0)}");
        }
    }

    /// <summary>Was das Rezept eines Teils insgesamt verbraucht.</summary>
    private static string Cost(ushort part)
    {
        var r = Recipes.All.Single(x => x.Output.Id == part);
        return Text(Enumerable.Range(0, r.Inputs.Length).Select(i => (r.Inputs[i], r.Amount(i))));
    }

    private static string Text(IEnumerable<(ushort Item, int Count)> items) =>
        string.Join(", ", items.GroupBy(x => x.Item).OrderBy(g => g.Key).Select(g => $"{g.Sum(x => x.Count)} × {Name(g.Key)}"));

    [Test]
    public static void EverythingIsCraftableAtTheChosenCost()
    {
        // je Stelle: Stoff fürs Polster; Ringe und Leder der Kette; Bleche; Plättchen der Schuppen; Plättchen und Felle der Lamellen; Bleche und
        // Leder der Brigantine; Leder der Lederrüstung
        int[] cloth = [3, 8, 1, 1, 1, 3, 1, 1], rings = [3, 5, 2, 2, 2, 3, 1, 2], under = [0, 8, 2, 2, 2, 4, 2, 2], plates = [3, 5, 1, 1, 1, 2, 1, 2];
        int[] scales = [8, 12, 4, 4, 4, 8, 4, 4], lamellae = [12, 20, 8, 8, 8, 12, 4, 4], pelts = [1, 1, 1, 1, 1, 2, 1, 1];
        int[] sheets = [2, 4, 1, 1, 1, 2, 1, 1], lining = [8, 8, 2, 2, 2, 4, 2, 2], hide = [7, 12, 4, 3, 3, 6, 2, 3];
        ushort cord = ItemIds.Cordage, linen = ItemIds.Linen, leather = ItemIds.Leather;
        // Holz und Bärenfell (Paket Kleidung) prüft ClothingTests, die späten Rüstungen EpochsTests
        foreach (ushort id in Parts.Where(i => ArmorParts.Info(i)! is not { Form: ArmorForm.Pelt or ArmorForm.Makeshift } and not { Stuff: ArmorStuff.Wood or ArmorStuff.Tailored } && !ArmorParts.IsLate(ArmorParts.Info(i)!.Stuff))) // Steppleinen: MetalworkTests
        {
            var part = ArmorParts.Info(id)!;
            var r = Recipes.All.Single(x => x.Output.Id == id);
            Assert.Equal(1, r.Output.Count, $"{Name(id)}: ein Teil");
            ushort cloths = part.Stuff switch { ArmorStuff.Fur => ItemIds.Hide, ArmorStuff.Bone => ItemIds.Bone, _ => linen };
            var metal = ArmorParts.MetalOf(part.Stuff);
            int s = (int)part.Spot;
            (ushort, int)[] want = part.Form switch
            {
                ArmorForm.Padding => [(cloths, cloth[s] * (part.Stuff == ArmorStuff.Fur ? Recipes.PeltsPerLinen : 1)), (cord, 2)],
                ArmorForm.Chain => under[s] == 0 ? [(ArmorParts.ChainRings(metal!.Value), rings[s])] : [(ArmorParts.ChainRings(metal!.Value), rings[s]), (leather, under[s])],
                ArmorForm.Plate => s == 0 ? [(Forging.Plate(metal!.Value), plates[s]), (leather, 2), (cord, 1)] : [(Forging.Plate(metal!.Value), plates[s]), (cord, 2)],
                ArmorForm.Scale => [(ArmorParts.Platelets(metal!.Value), scales[s]), s == 0 ? (leather, 2) : (linen, 1)],
                ArmorForm.Lamellar => [(ArmorParts.Platelets(metal!.Value), lamellae[s]), (ItemIds.Hide, pelts[s])],
                ArmorForm.Brigandine => [(Forging.Plate(metal!.Value), sheets[s]), (leather, lining[s])],
                // Leder: im einzelnen Feld das Leder, in den beiden anderen je ein Zwirn
                ArmorForm.Leather => [(ItemIds.Leather, hide[s]), (cord, 2)],
                ArmorForm.Visor => [(Forging.Plate(metal!.Value), 1), (cord, 1)],
                _ => [(cloths, 2), (cord, 2)],
            };
            Assert.Equal(Text(want), Cost(id), Name(id));
        }
        // Preise von Vintage Story (Entscheidung des Nutzers, 25.12.2026): Kopf, Körper, Beine, in Barren und Leder
        static string Zones(int[] a, int each = 1, int per = 1) => $"{a[0] * each / per}, {a[1..5].Sum() * each / per}, {a[5..].Sum() * each / per}";
        Assert.Equal(19, cloth.Sum(), "Polster: 19 Leinen");
        Assert.Equal("6, 22, 12", Zones(rings, Forging.IngotsPerChainRings), "Kette: 40 Barren");
        Assert.Equal("0, 14, 8", Zones(under), "Kette: 22 Leder");
        Assert.Equal("6, 16, 10", Zones(plates, 2), "Platte: 32 Barren");
        Assert.Equal("2, 6, 4", Zones(scales, 1, Forging.PlateletsPerIngot), "Schuppen: 12 Barren");
        Assert.Equal("3, 11, 5", Zones(lamellae, 1, Forging.PlateletsPerIngot), "Lamellen: 19 Barren");
        Assert.Equal("1, 4, 4", Zones(pelts), "Lamellen: 9 kleine Felle");
        Assert.Equal("4, 14, 8", Zones(sheets, 2), "Brigantine: 26 Barren");
        Assert.Equal("8, 14, 8", Zones(lining), "Brigantine: 30 Leder");
        Assert.Equal("7, 22, 11", Zones(hide), "Leder: 40");
        Assert.True(ArmorParts.Metals_.All(m => Forging.All.Single(r => r.Output.Id == Forging.Plate(m)).Ingots == 2), "ein Blech sind zwei Barren");
        Assert.True(Recipes.All.Single(r => r.Output.Id == ItemIds.SewingKit).Inputs.OrderBy(i => i).SequenceEqual(new[] { ItemIds.Stick, cord, cord, cord, cord }.OrderBy(i => i)), "Nähzeug: ein Stock und vier Zwirn (wie in Vintage Story)");
        Assert.True(Recipes.All.Single(r => r.Output.Id == BlockIds.ArmorStand).Inputs.All(i => i is Recipes.AnyBoard or ItemIds.DryGrass),
            "Ständer aus Brettern und Trockengras");
        Assert.True(!Recipes.All.Any(r => Whole.Contains(r.Output.Id)), "ganze Stücke entstehen nur am Ständer");
    }

    /// <summary>Visier, Helmzier und die neuen Bauarten liegen auch wirklich so im Raster.</summary>
    [Test]
    public static void NewPartsComeOutOfTheGrid()
    {
        var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
        ushort Made() => Recipes.Match(grid)?.Output.Id ?? 0;
        void Lay(params (int Slot, ushort Item, int Count)[] cells)
        {
            Array.Fill(grid, ItemStack.Empty);
            foreach (var c in cells) grid[c.Slot] = new ItemStack(c.Item, c.Count);
        }
        ushort iron = ArmorParts.Platelets(Metal.Iron), cord = ItemIds.Cordage;

        // Brust: oben an den Ecken zwei Felder, darunter in der Mitte das einzelne
        Lay((0, iron, 6), (2, iron, 6), (4, ItemIds.Linen, 1));
        Assert.Equal(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Scale, ArmorStuff.Iron), Made(), "Schuppenpanzer");
        Lay((0, iron, 5), (2, iron, 5), (3, iron, 5), (5, iron, 5), (4, ItemIds.Hide, 1)); // zwanzig Plättchen, je Feld höchstens acht
        Assert.Equal(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Lamellar, ArmorStuff.Iron), Made(), "Lamellenpanzer");
        Lay((0, ItemIds.Leather, 4), (2, ItemIds.Leather, 4), (4, ItemIds.IronPlate, 4));
        Assert.Equal(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Brigandine, ArmorStuff.Iron), Made(), "Brigantine");
        Lay((0, iron, 5), (2, iron, 5), (4, ItemIds.Linen, 1));
        Assert.Equal((ushort)0, Made(), "zu wenig Plättchen");
        // Plattenhelm: unten auf der einen Seite das Lederfutter, auf der anderen der Kinnriemen, egal, auf welcher; ohne Leder wird es keiner
        foreach (var (lining, strap) in new[] { (3, 5), (5, 3) })
        {
            Lay((1, ItemIds.IronPlate, 3), (lining, ItemIds.Leather, 2), (strap, cord, 1));
            Assert.Equal(ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Iron), Made(), "Plattenhelm");
        }
        Lay((1, ItemIds.IronPlate, 3), (3, cord, 1), (5, cord, 1));
        Assert.Equal((ushort)0, Made(), "Plattenhelm ohne Futter");
        // Kettenhemd: Leder am Kragen
        ushort ring = ArmorParts.ChainRings(Metal.Iron);
        Lay((0, ring, 1), (1, ItemIds.Leather, 8), (2, ring, 1), (3, ring, 1), (4, ring, 1), (5, ring, 1));
        Assert.Equal(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Chain, ArmorStuff.Iron), Made(), "Kettenhemd");

        Lay((1, ItemIds.BronzePlate, 1), (4, cord, 1));
        Assert.Equal(ArmorParts.Id(ArmorSpot.Visor, ArmorForm.Visor, ArmorStuff.Bronze), Made(), "Visier");
        foreach (var (stuff, material) in new[] { (ArmorStuff.Linen, ItemIds.Linen), (ArmorStuff.Fur, ItemIds.Hide), (ArmorStuff.Bone, ItemIds.Bone) })
        {
            Lay((1, material, 2), (3, cord, 1), (4, cord, 1));
            Assert.Equal(ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, stuff), Made(), $"Helmzier aus {ArmorParts.StuffName(stuff)}");
        }
    }

    [Test]
    public static void RingsComeFromTheAnvilAndTheTripHammer()
    {
        foreach (var m in ArmorParts.Metals_)
        {
            var r = Forging.For(Metals.Ingot(m)).Single(x => x.Output.Id == ArmorParts.ChainRings(m));
            Assert.True(r.Ingots == Forging.IngotsPerChainRings && r.Output.Count == 1 && TripHammers.Forges(r), $"{r.Name}: zwei Barren, auch im Hammerwerk");
            var piece = SmithPiece.Start(r, 7);
            foreach (var move in SmithSolver.Plan(piece))
                Assert.True(move.AddIngot ? piece.AddIngot() : piece.Apply(move.Mode, move.X, move.Y, move.Dir, move.Layer), $"{r.Name}: jeder Zug wirkt");
            Assert.True(piece.Matches(), $"{r.Name}: aus zwei Barren zu schmieden");
            Assert.True(ArmorParts.IsChainRings(r.Output.Id), "Kennung der Ringe");
        }
        Assert.True(!ArmorParts.IsChainRings(ItemIds.LegArmor) && !ArmorParts.IsChainRings(ItemIds.SewingKit), "Nachbarn sind keine Ringe");
    }

    [Test]
    public static void PlateletsComeFromTheAnvilAndTheTripHammer()
    {
        foreach (var m in ArmorParts.Metals_)
        {
            var r = Forging.For(Metals.Ingot(m)).Single(x => x.Output.Id == ArmorParts.Platelets(m));
            Assert.True(r.Ingots == 1 && r.Output.Count == 4 && r.Output.Count == Forging.PlateletsPerIngot && TripHammers.Forges(r),
                $"{r.Name}: ein Barren gibt vier Bund, auch im Hammerwerk");
            Assert.True(ArmorParts.IsPlatelets(r.Output.Id) && !ArmorParts.IsChainRings(r.Output.Id), "Kennung der Plättchen");
            var piece = SmithPiece.Start(r, 7);
            foreach (var move in SmithSolver.Plan(piece))
                Assert.True(move.AddIngot ? piece.AddIngot() : piece.Apply(move.Mode, move.X, move.Y, move.Dir, move.Layer), $"{r.Name}: jeder Zug wirkt");
            Assert.True(piece.Matches(), $"{r.Name}: aus dem Barren zu schmieden");
        }
        Assert.True(!ArmorParts.IsPlatelets(ItemIds.ArmorPart1) && !ArmorParts.IsPlatelets((ushort)(ItemIds.Platelets0 + 4)), "Nachbarn sind keine Plättchen");
    }

    [Test]
    public static void OldArmorStaysWearableButIsGone()
    {
        foreach (var m in ToolMaterials.Classic)
        foreach (var piece in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs })
        {
            ushort id = Metals.Armor(m, piece);
            Assert.True(ItemRegistry.Exists(id) && ArmorRules.SlotOf(id) == (int)piece, $"{Name(id)}: ladbar und anziehbar");
            Assert.True(ArmorParts.Of(new ItemStack(id, 1), null).Count > 0, $"{Name(id)}: zählt als voller Satz");
            Assert.True(!Recipes.All.Any(r => r.Output.Id == id), $"{Name(id)}: kein Rezept");
            Assert.True(!ItemCatalog.Listed.Any(d => d.Id == id), $"{Name(id)}: nicht im Katalog");
        }
    }

    [Test]
    public static void CatalogAndLexiconExplainTheNewThings()
    {
        foreach (ushort id in Parts.Concat(Rings).Concat(Platelets).Concat(Whole).Append(ItemIds.SewingKit).Append(BlockIds.ArmorStand))
        {
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{Name(id)}: im Katalog");
            Assert.True(ItemCatalog.Explains(id) && ItemCatalog.Source(id).Length > 0, $"{Name(id)}: Beschreibung");
            Assert.Equal("guide:ruestung", Lexicon.HelpFor(id), $"{Name(id)}: Hilfe");
        }
        foreach (ushort id in Whole)
        {
            string uses = ItemCatalog.OtherUses(id);
            Assert.True(uses.Contains("Rüstungsfeld") && !uses.Contains("Kleidung") && !uses.Contains("wärmt um"), $"{Name(id)}: {uses}");
        }
        IReadOnlyList<string> Rows(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) =>
            Lexicon.Find(Lexicon.ItemPageId(ArmorParts.Id(spot, form, stuff)))!.Parts.First(p => p.Kind == PartKind.Table).Lines;
        var rows = Rows(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Iron);
        Assert.True(rows.Contains("Bauart|Platte") && rows.Contains("Schicht|Außen") && rows.Contains("Braucht darunter|Polster und Kette")
                    && rows.Any(l => l.StartsWith("Bremst um|", StringComparison.Ordinal)), string.Join(", ", rows));
        rows = Rows(ArmorSpot.Chest, ArmorForm.Scale, ArmorStuff.Iron);
        Assert.True(rows.Contains("Bauart|Schuppen") && rows.Contains("Braucht darunter|Polster und Kette")
                    && rows.Contains($"Flicken mit|{Name(ArmorParts.Platelets(Metal.Iron))}"), string.Join(", ", rows));
        foreach (var (spot, form) in new[] { (ArmorSpot.Knees, ArmorForm.Scale), (ArmorSpot.Shoulders, ArmorForm.Plate), (ArmorSpot.Chest, ArmorForm.Lamellar), (ArmorSpot.Chest, ArmorForm.Brigandine) })
            Assert.True(Rows(spot, form, ArmorStuff.Iron).Contains("Braucht darunter|Polster"), $"{ArmorParts.PartName(spot, form)}: nur das Polster");
        Assert.True(ItemCatalog.Source(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Chain, ArmorStuff.Iron)).Contains("Platte und Schuppen"), "die Kette sagt, was auf ihr hält");
        rows = Rows(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Bone);
        Assert.True(rows.Contains("Braucht darunter|einen Helm") && !rows.Any(l => l.StartsWith("Haltbarkeit|", StringComparison.Ordinal)
                    || l.StartsWith("Flicken", StringComparison.Ordinal) || l.StartsWith("Schutz", StringComparison.Ordinal)), string.Join(", ", rows));
        foreach (ushort id in Rings.Concat(Platelets).Append(ItemIds.IronPlate).Append(ItemIds.Linen).Append(ItemIds.Hide))
            Assert.True(ItemCatalog.OtherUses(id).Contains("Flicken am Rüstungsständer"), $"{Name(id)}: zum Flicken");
        Assert.True(!ItemCatalog.OtherUses(ItemIds.Bone).Contains("Flicken"), "mit Knochen flickt man nichts");
    }

    /// <summary>Die Tabellen im Artikel kommen aus den Werten der Teile.</summary>
    [Test]
    public static void GuideTablesShowTheOuterForms()
    {
        var tables = Lexicon.Find("guide:ruestung")!.Parts.Where(p => p.Kind == PartKind.Table).ToList();
        foreach (var table in tables)
            Assert.True(table.Lines.All(l => l.Split('|').Length == table.Lines[0].Split('|').Length), $"Spalten: {table.Lines[0]}");
        var forms = tables.Single(t => t.Lines[0].StartsWith("Bauart|", StringComparison.Ordinal)).Lines.Skip(1).ToArray();
        Assert.Equal(ArmorParts.OuterForms.Length, forms.Length, "eine Zeile je Bauart");
        Assert.True(Lexicon.Find("guide:ruestung")!.Parts.Any(p => p.Lines.Any(l => l.Contains("Visier (") && l.Contains(
            $"{ArmorParts.PieceLoad([new ItemStack(ArmorParts.Id(ArmorSpot.Visor, ArmorForm.Visor, ArmorStuff.Steel), 1)], ArmorPiece.Helmet) * 100:0.#} %"))),
            "das Visier mit seinem Anteil am Körper");
        foreach (var (form, line) in ArmorParts.OuterForms.Zip(forms))
            Assert.True(line.StartsWith($"{ArmorParts.FormName(form)}|", StringComparison.Ordinal)
                        && line.Contains($"|{ArmorParts.LoadOf(form) * 100:0} %|")
                        && line.Contains($"{ArmorParts.Protection(form, ArmorStuff.Steel) * 100:0} %|"), line);
        var mixes = tables.Single(t => t.Lines[0].Contains("Schuppen: Plättchen")).Lines;
        Assert.True(mixes.Contains("Brust|12 + 1 Leinen|20 + 1 Rohfell|4 + 8 Leder") && mixes.Contains("Barren|12|19|26"), string.Join(", ", mixes));
        var costs = tables.Single(t => t.Lines[0].Contains("Kette: Bund")).Lines;
        Assert.True(costs.Contains("Kopf|3|3|3 + 2 Leder") && costs.Contains("Voller Satz|19|20 + 22 Leder|16 + 2 Leder") && costs.Contains("Barren|–|40|32"), string.Join(", ", costs));
    }

    [Test]
    public static void EveryNewThingHasItsOwnIcon()
    {
        var icons = new HashSet<string>();
        foreach (ushort id in Parts.Concat(Rings).Concat(Platelets).Concat(Whole).Append(ItemIds.SewingKit).Append(BlockIds.ArmorStand))
        {
            int tile = id == BlockIds.ArmorStand ? BlockRegistry.TileArmorStandItem : ItemRegistry.Get(id).Tile;
            var small = TextureAtlas.BuildGridRgba(tile);
            var fine = TextureAtlas.BuildTileRgba(tile);
            int Solid(byte[] rgba) => Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] >= 128);
            Assert.True(Solid(small) >= 30 && Solid(fine) >= 120 && Solid(fine) < 900, $"{Name(id)}: Bild mit Umriss ({Solid(small)}, {Solid(fine)})");
            Assert.True(icons.Add(Convert.ToBase64String(fine)), $"{Name(id)}: eigenes Bild");
        }
    }
}
