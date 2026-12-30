using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Laternen aus allen Metallen und mit Futterblech, Schamotteroste, Werkzeug- und Bauernkrug.</summary>
public static class LanternTests
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    [Test]
    public static void EveryMetalAndLiningIsALanternOfItsOwn()
    {
        Assert.Equal(51, Lanterns.Kinds.Length, "13 Metalle mal 4, die Eisenlaterne gab es schon");
        var iron = Lamps.ByKey(LampKind.Lantern);
        Assert.Equal(52, Lanterns.SmallKinds.Length, "und ebenso viele kleine");
        Assert.Equal(104, Lanterns.Items.Concat(Lanterns.SmallItems).Select(Name).Distinct().Count(), "jede heißt anders");
        foreach (var kind in Lanterns.Kinds.Concat(Lanterns.SmallKinds))
        {
            ushort entry = kind.Small ? Lanterns.SmallItems.First() : iron.First;
            Assert.Equal(6, kind.Variants, $"{kind.Name}: stehend, vier Wände, Decke");
            for (int n = 0; n < kind.Variants; n++)
            {
                ushort id = (ushort)(kind.First + n);
                var def = BlockRegistry.Get(id);
                var (mount, facing, top) = Lamps.Placement(id);
                Assert.True(Lamps.Of(id) == kind && Lamps.Make(kind, mount, facing, top) == id && Lanterns.Is(id) && Tacks.IsLantern(id), $"{kind.Name} {n}: Tabelle");
                Assert.True(def.Name == kind.Name && def.Drop == kind.First && !def.Solid && def.NeedsSupport == (mount == Mount.Floor), $"{kind.Name} {n}: Block");
                Assert.Equal((kind.Lining == Lining.None ? LightRegion.MaxLight : LightRegion.MaxEmission) - (kind.Small ? 2 : 0), (int)def.LightEmission, $"{kind.Name} {n}: Licht");
                var boxes = Models.Block(id);
                Assert.True(boxes is { Count: > 0 } && boxes.All(b => b.X0 >= -0.01 && b.X1 <= 16.01 && b.Y0 >= -0.01 && b.Y1 <= 16.01 && b.Z0 >= -0.01 && b.Z1 <= 16.01), $"{kind.Name} {n}: Modell im Block");
                Assert.True(Flames.Of(id).Count == Flames.Of((ushort)(iron.First + n)).Count && Flames.Of(id).Count > 0, $"{kind.Name} {n}: Flamme");
                Assert.Equal(kind.First, PickBlock.Items(id).First(Selfcraft.Core.Content.Modes.CreativeItems.Offers), $"{kind.Name} {n}: Blockwahl");
            }
            Assert.Equal(ItemRegistry.MaxStack(iron.First), ItemRegistry.MaxStack(kind.First), $"{kind.Name}: Stapel");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == kind.First) == (kind.First == entry) && ItemCatalog.EntryOf(kind.First) == entry && ItemCatalog.Family(entry).Contains(kind.First), $"{kind.Name}: im Lexikon bei der eisernen");
            Assert.True(Selfcraft.Core.Content.Modes.CreativeItems.Offers(kind.First), $"{kind.Name}: im Kreativinventar");
        }
        Assert.Equal(13, Lanterns.Metals.Select(m => Lanterns.TileOf(m.Metal)).Distinct().Count(), "jedes Metall sieht anders aus");
        // mit Futter ist innen das andere Blech zu sehen
        foreach (var (metal, _, name, _) in Lanterns.Metals)
        foreach (bool small in (bool[])[false, true])
            Assert.Equal(4, Enum.GetValues<Lining>().Select(l => string.Join(",", Models.Block(Lanterns.Of(metal, l, small).First)!)).Distinct().Count(), $"{name}: jedes Futter anders");
        Assert.True(ItemCatalog.EntryName(Lanterns.SmallFirst) == "Kleine Laterne" && ItemCatalog.EntryName(iron.First) == "Laterne", "zwei Einträge");
        Assert.True(ItemCatalog.Source(Lanterns.SmallFirst).Contains("Licht 13"), "ihr Licht steht dabei");
    }

    [Test]
    public static void ItDependsOnWhichSheetLiesAbove()
    {
        foreach (var (body, lining, item) in new[] { (Metal.Silver, Lining.Gold, Metal.Gold), (Metal.Gold, Lining.Silver, Metal.Silver), (Metal.Electrum, Lining.Gold, Metal.Gold), (Metal.Gold, Lining.Electrum, Metal.Electrum) })
        {
            var grid = Enumerable.Repeat(ItemStack.Empty, 9).ToArray();
            grid[0] = grid[2] = new ItemStack(ItemIds.Quartz, 1);
            grid[1] = new ItemStack(Lamps.ByKey("candle").First, 1);
            var ((outer, a), (inner, c)) = (Lanterns.Sheet(body), Lanterns.Sheet(item));
            (grid[4], grid[7]) = (new ItemStack(outer, a), new ItemStack(inner, c));
            Assert.Equal(Lanterns.Of(body, lining, true).First, Recipes.Match(grid)?.Output.Id ?? 0, $"{body} mit {lining}");
        }
    }

    [Test]
    public static void TheSmallLanternIsSmallerInEveryPlace()
    {
        static (float W, float H) Size(ushort id)
        {
            var m = Models.Block(id)!;
            return (m.Max(b => b.X1) - m.Min(b => b.X0), m.Max(b => b.Y1) - m.Min(b => b.Y0));
        }
        foreach (var lining in Enum.GetValues<Lining>())
            for (int n = 0; n < 6; n++)
            {
                ushort small = (ushort)(Lanterns.Of(Metal.Copper, lining, true).First + n), large = (ushort)(Lanterns.Of(Metal.Copper, lining).First + n);
                var (s, l) = (Size(small), Size(large));
                Assert.True(s.W < l.W && s.H < l.H, $"{lining} {n}: kleiner");
                // Kasten und Flamme sitzen am Modell
                var (box, boxes) = (BlockRegistry.Get(small).Box, Models.Block(small)!);
                Assert.True(boxes.Min(b => b.X0) >= box.X0 - 0.01f && boxes.Max(b => b.X1) <= box.X1 + 0.01f && boxes.Min(b => b.Y0) >= box.Y0 - 0.01f && boxes.Max(b => b.Y1) <= box.Y1 + 0.01f
                    && boxes.Min(b => b.Z0) >= box.Z0 - 0.01f && boxes.Max(b => b.Z1) <= box.Z1 + 0.01f, $"{lining} {n}: im Kasten");
                var flame = Flames.Of(small).Single();
                Assert.True(flame.X > box.X0 && flame.X < box.X1 && flame.Z > box.Z0 && flame.Z < box.Z1 && flame.Y > box.Y0 && flame.Y < box.Y1, $"{lining} {n}: Flamme darin");
            }
        for (int f = 0; f < 4; f++)
        {
            ushort wall = Lamps.Make(Lanterns.Of(Metal.Gold, small: true), Mount.Wall, f);
            Assert.Equal(Lamps.Make(Lanterns.Of(Metal.Gold, Lining.Silver, true), Mount.Wall, f), Lanterns.Lined(wall, Lining.Silver) ?? 0, "ausgelegt bleibt sie klein und an ihrer Wand");
        }
        Assert.True(Lanterns.Lined(Lanterns.Of(Metal.Gold, Lining.Silver, true).First, Lining.Gold) is null, "das Futter bleibt darin");
    }

    [Test]
    public static void RecipesUseTheirOwnMetal()
    {
        foreach (var kind in Lanterns.Kinds.Concat(Lanterns.SmallKinds))
        {
            var recipes = Recipes.All.Where(r => r.Output.Id == kind.First).ToList();
            Assert.Equal(2, recipes.Count, $"{kind.Name}: mit Glas oder Quarz");
            var (sheet, count) = Lanterns.Sheet(kind.Metal!.Value);
            foreach (var r in recipes)
            {
                Assert.True((kind.Small ? r.Id is >= 43130 and < 43234 : r.Id is >= 43024 and < 43126) && r.Output.Count == 1, $"{kind.Name}: Nummer");
                int At(ushort id) => Enumerable.Range(0, r.Inputs.Length).Where(i => r.Inputs[i] == id).Sum(r.Amount);
                Assert.True(ItemRegistry.Exists(sheet) && At(sheet) >= count && At(Lamps.ByKey("candle").First) == 1, $"{kind.Name}: Blech und Kerze");
                Assert.Equal(kind.Small ? 2 : 4, At(Glazing.Pane) + At(ItemIds.Quartz), $"{kind.Name}: Scheiben");
                Assert.True(!kind.Small || r.Inputs.Length == (kind.Lining == Lining.None ? 4 : 5), $"{kind.Name}: keine Nägel");
                if (kind.Lining == Lining.None) continue;
                var (inside, lining) = Lanterns.Sheet(Lanterns.MetalOf(kind.Lining));
                Assert.True(r.Inputs[^1] == inside && r.Amount(r.Inputs.Length - 1) == lining, $"{kind.Name}: Futter");
            }
        }
        var ids = Recipes.All.Where(r => r.Id is >= 43000 and < 44000).Select(r => r.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count(), "jede Rezeptnummer einmal");
        // Laternen verschiedener Metalle stören sich nicht: Aus denselben Zutaten wird immer dieselbe
        foreach (var r in Recipes.All.Where(r => r.Id is >= 43024 and < 43234))
        {
            var grid = new ItemStack[9];
            for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(r.Inputs[i] == Recipes.AnyNails ? ItemIds.Nails0 : r.Inputs[i], r.Amount(i));
            Assert.Equal(r.Output.Id, Recipes.Match(grid)?.Output.Id ?? 0, $"{Name(r.Output.Id)}: im Raster");
        }
    }

    [Test]
    public static void ALiningReachesOneBlockFurther()
    {
        const int size = 40;
        foreach (var (lining, reach) in new[] { (Lining.None, 14), (Lining.Gold, 15) })
        {
            var map = new ChunkMap(); // ein dunkler Gang im Fels, 40 lang
            for (int cx = 0; cx < 2; cx++)
            for (int cy = 0; cy < 3; cy++)
            for (int cz = 0; cz < 2; cz++)
            {
                var chunk = new Chunk(new ChunkPos(cx, cy, cz));
                for (int x = 0; x < 32; x++)
                for (int y = 0; y < 32; y++)
                for (int z = 0; z < 32; z++)
                    if (!(cy == 0 && y == 16 && cz == 0 && z == 16)) chunk.Set(x, y, z, BlockIds.Stone);
                map.PutChunk(chunk);
            }
            var at = new BlockPos(20, 16, 16);
            map.SetBlock(at, Lanterns.Of(Metal.Copper, lining).First);
            var light = LightRegion.Compute(map, at.X - size / 2, 0, 0, size, 32, 32);
            Assert.Equal(LightRegion.MaxLight, light.BlockLightAt(at.X, at.Y, at.Z), $"{lining}: an der Laterne selbst höchstens 15");
            for (int d = 1; d <= 17; d++)
                Assert.Equal(System.Math.Max(0, reach + 1 - d), light.BlockLightAt(at.X + d, at.Y, at.Z), $"{lining}: {d} Blöcke weiter");
        }
    }

    [Test]
    public static void APlateLinesTheLanternWhereItHangs()
    {
        using var g = new BagServerTests.Game();
        g.B = g.Join("Bert");
        var at = g.Feet.Offset(1, 0, 0);
        ushort gold = Lanterns.Sheet(Metal.Gold).Item, silver = Lanterns.Sheet(Metal.Silver).Item, electrum = Lanterns.Sheet(Metal.Electrum).Item;
        var iron = Lamps.ByKey(LampKind.Lantern);
        ushort hung = Lamps.Make(iron, Mount.Ceiling);
        g.Server.SetBlocks((at.Offset(0, -1, 0), BlockIds.Planks), (at.Offset(0, 1, 0), BlockIds.Planks));
        g.Server.SetBlocks((at, hung));
        g.Wait(() => g.Block(at) == hung, "Laterne an der Decke");
        g.Set(0, new ItemStack(gold, 2));
        g.A.SelectSlot(0);
        g.A.UseBlock(at);
        ushort lined = Lamps.Make(Lanterns.Of(Metal.Iron, Lining.Gold), Mount.Ceiling);
        g.Wait(() => g.Block(at) == lined && g.B!.World.GetBlock(at) == lined, "ausgelegt, an derselben Stelle, auch für Bert");
        g.Wait(() => g.A.Inventory[0] == new ItemStack(gold, 1), "ein Blech weniger");
        g.Set(0, new ItemStack(silver, 1));
        g.A.UseBlock(at);
        g.Idle();
        Assert.True(g.Block(at) == lined && g.A.Inventory[0].Count == 1, "das Futter bleibt darin");

        ushort brass = Lanterns.Of(Metal.Brass).First;
        g.Server.SetBlocks((at, brass));
        g.Wait(() => g.Block(at) == brass, "Messinglaterne steht");
        g.Set(0, new ItemStack(electrum, 1));
        g.A.UseBlock(at);
        g.Idle();
        Assert.Equal(brass, g.Block(at), "ein Barren reicht nicht");
        g.Set(0, new ItemStack(electrum, 3));
        g.A.UseBlock(at);
        g.Wait(() => g.Block(at) == Lanterns.Of(Metal.Brass, Lining.Electrum).First && g.A.Inventory[0].Count == 1, "zwei schon");

        ushort little = Lamps.Make(Lanterns.Of(Metal.Copper, small: true), Mount.Ceiling);
        g.Server.SetBlocks((at, little));
        g.Wait(() => g.Block(at) == little, "kleine Kupferlaterne an der Decke");
        g.Set(0, new ItemStack(silver, 1));
        g.A.UseBlock(at);
        g.Wait(() => g.Block(at) == Lamps.Make(Lanterns.Of(Metal.Copper, Lining.Silver, true), Mount.Ceiling) && g.A.Inventory[0].IsEmpty, "auch die kleine");
        g.Server.SetBlocks((at, Lanterns.Of(Metal.Brass, Lining.Electrum).First));
        g.Wait(() => g.Block(at) == Lanterns.Of(Metal.Brass, Lining.Electrum).First, "wieder die große");
        g.Fresh();
        g.A.RequestBreak(at);
        g.Wait(() => g.A.Inventory.CountOf(Lanterns.Of(Metal.Brass, Lining.Electrum).First) == 1 || g.Server.LooseItemCount(Lanterns.Of(Metal.Brass, Lining.Electrum).First) == 1, "abgebaut behält sie das Futter");
    }

    // ---------------- Schamotteroste ----------------

    [Test]
    public static void RefractoryGratingsWorkLikeTheBrickOne()
    {
        Assert.True(Gratings.Is(OreIds.FireGrating) && Gratings.TierOf(OreIds.FireGrating) == 0 && !Gratings.Is(BlockIds.Stone), "der alte gilt weiter");
        for (int tier = 1; tier <= OreIds.RefractoryTiers; tier++)
        {
            ushort id = Gratings.Of(tier);
            var r = Recipes.All.Single(r => r.Output.Id == id);
            Assert.True(r.Output.Count == 3 && r.Inputs.Count(i => i == OreIds.Refractory(tier)) == 6 && r.Inputs.Contains(ItemIds.Mortar), $"{Name(id)}: Rezept");
            Assert.True(Gratings.Is(id) && Gratings.TierOf(id) == tier && BlockRegistry.Get(id).Drop == id && BlockRegistry.IsSolid(id), $"{Name(id)}: Block");
            Assert.True(ItemRegistry.MaxStack(id) == ItemRegistry.MaxStack(OreIds.FireGrating) && ItemCatalog.Source(id).Contains("Zementationsofen"), $"{Name(id)}: Stapel und Lexikon");
            Assert.Equal(Models.Block(OreIds.FireGrating)!.Count, Models.Block(id)!.Count, $"{Name(id)}: Form");
        }
        Assert.Equal(4, Enumerable.Range(0, 4).Select(t => Models.Block(Gratings.Of(t))![0]).Distinct().Count(), "vier verschiedene Farben");
        // auf einen Blick zu unterscheiden, nicht nur um Nuancen
        var tints = Enumerable.Range(0, 4).Select(t => TextureAtlas.AverageColor(Models.Block(Gratings.Of(t))![0].Tile)).ToArray();
        for (int a = 0; a < 4; a++)
        for (int b = 0; b < a; b++)
        {
            int apart = System.Math.Abs(tints[a].R - tints[b].R) + System.Math.Abs(tints[a].G - tints[b].G) + System.Math.Abs(tints[a].B - tints[b].B);
            Assert.True(apart > (b == 0 ? 35 : 60), // gegen den gewöhnlichen Feuerziegel hilft auch dessen anderes Muster
                 $"Rost {b} und {a}: {tints[b]} gegen {tints[a]}");
        }

        // Im Zementationsofen: gemischte Roste gelten, die schwächste Stufe zählt für die Kohle
        var world = new Dictionary<BlockPos, ushort>();
        var frame = new CoffinFurnace.Frame(new BlockPos(0, 64, 0), 0, 1);
        world[frame.Origin] = world[frame.Other] = OreIds.StoneCoffin;
        int n = 0;
        foreach (var (x, y, z, what) in CoffinFurnace.Layout)
            world[frame.At(x, y, z)] = what switch
            {
                CoffinFurnace.Cell.Wall => BlockIds.FireBrickWall,
                CoffinFurnace.Cell.Door => Doors.Make(BlockIds.IronDoor, 0, false, false),
                CoffinFurnace.Cell.DoorTop => Doors.Make(BlockIds.IronDoor, 0, false, true),
                CoffinFurnace.Cell.Grating => Gratings.Of(n++ % 4),
                CoffinFurnace.Cell.Lid => OreIds.StoneCoffinLid,
                _ => BlockIds.Air,
            };
        ushort At(BlockPos p) => world.GetValueOrDefault(p, BlockIds.Air);
        Assert.Equal(0, CoffinFurnace.Missing(At, frame).Total, "mit gemischten Rosten steht der Ofen");
        Assert.Equal(1.0, Selfcraft.Core.Server.GameServer.CoffinBonus(At, frame), "ein Feuerziegelrost dabei: nichts gespart");
        foreach (var (x, y, z, what) in CoffinFurnace.Layout)
            if (what == CoffinFurnace.Cell.Grating) world[frame.At(x, y, z)] = Gratings.Of(3);
        Assert.True(System.Math.Abs(Selfcraft.Core.Server.GameServer.CoffinBonus(At, frame) - 1.15) < 1e-9, "alle Stufe 3: 15 % länger");
        foreach (var (x, y, z, what) in CoffinFurnace.Layout)
            if (what == CoffinFurnace.Cell.Wall) world[frame.At(x, y, z)] = OreIds.Wall(2);
        Assert.True(System.Math.Abs(Selfcraft.Core.Server.GameServer.CoffinBonus(At, frame) - OreIds.FuelBonus(2) - 0.15) < 1e-9, "zusätzlich zu den Mauern");
    }

    // ---------------- Beutekrüge ----------------

    [Test]
    public static void ToolAndFarmJarsHoldToolsAndFarmGoods()
    {
        ushort tool = ExploreIds.Jar(JarKind.Tool), farm = ExploreIds.Jar(JarKind.Farm);
        Assert.True(ExploreIds.IsJar(tool) && ExploreIds.IsJar(farm) && !ExploreIds.IsVersetzer(farm) && Name(tool) == "Werkzeugkrug" && Name(farm) == "Bauernkrug", "zwei neue Krüge");
        Assert.Equal(7, Enum.GetValues<JarKind>().Select(k => string.Join(",", Models.Block(ExploreIds.Jar(k))!)).Distinct().Count(), "alle sieben sehen verschieden aus");
        var early = ExploreLoot.ItemsOf(JarKind.Tool, Epoch.Stone).ToHashSet();
        Assert.True(early.Contains(ItemIds.FlintAxe) && !early.Contains(ToolMaterials.Id(Metal.Copper, MaterialPart.Axe)), "nahe am Start nur Feuerstein");
        Assert.True(ExploreLoot.ItemsOf(JarKind.Tool, Epoch.Copper).Contains(ToolMaterials.Id(Metal.Copper, MaterialPart.Axe)), "weiter draußen auch Kupfer");
        int copper = 0, all = 0;
        for (int i = 0; i < 2000; i++)
            foreach (var s in ExploreLoot.Roll(JarKind.Tool, Epoch.Copper, 1, new BlockPos(i * 5, 30, i)))
            {
                all++;
                if (Name(s.Id).Contains("Kupfer")) copper++;
            }
        Assert.True(copper > 0 && copper < all / 3, $"Kupfer bleibt selten: {copper} von {all}");
        Assert.True(ExploreLoot.ItemsOf(JarKind.Farm, Epoch.Stone).Contains(ItemIds.CabbageSeeds), "Saat im Bauernkrug");
        var hunter = TraderLists.All.Single(t => t.Kind == TraderKind.TreasureHunter).Selling.Select(o => o.Item).ToHashSet();
        Assert.True(hunter.Contains(tool) && hunter.Contains(farm) && !hunter.Contains(ExploreIds.Jar(JarKind.Treasure)), "beim Schatzsucher wie in Vintage Story");
        // der Rohstoffhändler kauft sie an, die mit Vorräten teurer; die beiden besonderen Krüge aus der Tiefe nicht
        var dealer = TraderLists.Of(TraderKind.Commodities).Buying.Where(o => ExploreIds.IsJar(o.Item)).ToDictionary(o => ExploreIds.KindOf(o.Item));
        Assert.True(dealer.Count == 5 && !dealer.ContainsKey(JarKind.Treasure) && !dealer.ContainsKey(JarKind.Tech), "fünf Krüge");
        Assert.True(dealer.All(o => o.Value.Lot == 1 && o.Value.Stock == 4 && o.Value.Price == (o.Key == JarKind.Supply ? 11 : 9)), "Bedarf und Preis wie in Vintage Story");
        Assert.True(TraderLists.Of(TraderKind.SurvivalGoods).Buying.Count(o => Lanterns.IsSmall(o.Item)) == 4 && TraderLists.Of(TraderKind.Luxuries).Selling.Count(o => Lanterns.IsSmall(o.Item)) == 1, "kleine Laternen im Handel");
    }
}
