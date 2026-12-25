using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bogenbau: der Weg jedes Bogens und jeder Armbrust vom Stamm bis zum Schuss, Holzart und Sehne, Leim, Trocknen, Schnitzbock, Neubespannen.</summary>
public static class BowyerTests
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static ushort Tool(ToolKind kind) => ItemRegistry.All.First(d => d.Tool is { Tier: >= 2 } t && t.Kind == kind).Id;

    private static readonly ushort[] Strung = [.. Hunting.Launchers.Select(l => l.Item).Where(Bowyer.IsStrung)];

    private static int Wood(TreeKind kind) => (int)kind + 1;

    /// <summary>Alle Holzarten, die man an ihrem Stamm erkennt (der rotlaubige Ahorn hat den Stamm des Ahorns).</summary>
    private static readonly TreeKind[] Woods = [.. Enum.GetValues<TreeKind>().Where(k => GunWood.OfLog(Trees.LogOf(k)) == Wood(k))];

    // ---------------- Regeln ----------------

    [Test]
    public static void WoodAndStringChangeAShotALittle()
    {
        Assert.Equal(12, Strung.Length, "acht Bögen und vier Armbrüste mit Sehne");
        foreach (ushort item in Strung)
        {
            var plain = Hunting.LauncherOf(item)!;
            var bow = new ItemStack(item, 1);
            Assert.True(ReferenceEquals(Bowyer.Tuned(bow), plain) && ReferenceEquals(Bowyer.Tuned(bow, wet: true), plain) && Bowyer.Endurance(bow) == 1, $"{Name(item)}: ohne Holzart und mit Flachs genau die Werte der Tabelle");
            foreach (var kind in Enum.GetValues<TreeKind>())
            {
                var made = GunWood.With(bow, Wood(kind));
                var tuned = Bowyer.Tuned(made)!;
                double power = tuned.Power / plain.Power, speed = tuned.Speed / plain.Speed, lasts = Bowyer.Endurance(made);
                Assert.True(power is >= 0.849 and <= 1.151 && speed is >= 0.92 and <= 1.08 && lasts is >= 0.849 and <= 1.151, $"{Name(item)} aus {Trees.Name(kind)}: höchstens 15 % daneben ({power:0.00}, {speed:0.00}, {lasts:0.00})");
                Assert.True(tuned.Draw == plain.Draw && tuned.Magazine == plain.Magazine, "nur Kraft und Tempo");
            }
            var sinew = Bowyer.Strung(bow, true);
            double dry = Bowyer.Tuned(sinew)!.Speed, wet = Bowyer.Tuned(sinew, wet: true)!.Speed;
            Assert.True(dry > plain.Speed && wet < plain.Speed && Bowyer.Tuned(sinew)!.Power == plain.Power, $"{Name(item)}: Tiersehne ist trocken schneller, nass langsamer als Flachs");
        }
        double Long(TreeKind k) => Bowyer.WoodPower(BowKind.Long, Wood(k));
        Assert.True(System.Math.Abs(Long(TreeKind.Maple)) > System.Math.Abs(Bowyer.WoodPower(BowKind.Flat, Wood(TreeKind.Maple))), "beim Langbogen zählt das Holz am meisten");
        Assert.True(Long(TreeKind.Maple) > Long(TreeKind.Oak) && Long(TreeKind.Oak) > Long(TreeKind.Pine) && Long(TreeKind.Kapok) == -Bowyer.MostTrait, "biegsam vor hart vor weich, Kapok taugt kaum");
        Assert.True(Bowyer.Trait(TreeKind.Ebony).Endurance > Bowyer.Trait(TreeKind.Birch).Endurance, "hartes Holz hält länger");
        Assert.True(Bowyer.WoodPower(BowKind.SteelCrossbow, Wood(TreeKind.Kapok)) == 0, "ein Stahlbogen fragt nicht nach dem Holz");
        Assert.True(ReferenceEquals(Bowyer.Tuned(new ItemStack(ItemIds.AirHarpoon, 1)), Hunting.LauncherOf(ItemIds.AirHarpoon)) && Bowyer.Tuned(new ItemStack(ItemIds.FlintKnife, 1)) is null, "Geräte und Fremdes unverändert");
    }

    [Test]
    public static void StringAndWoodShareExtraWithTheLoad()
    {
        var bow = Bowyer.Strung(GunWood.With(new ItemStack(ItemIds.RepeatingCrossbow, 1, 7), Wood(TreeKind.Walnut)), true);
        var loaded = Hunting.WithLoad(bow, ItemIds.IronBolt, 4);
        Assert.True(Hunting.Loaded(loaded) == (ItemIds.IronBolt, 4) && GunWood.Kind(GunWood.Of(loaded)) == TreeKind.Walnut && Bowyer.HasSinew(loaded) && loaded.Data == 7, "Bolzen, Holzart, Sehne und Abnutzung nebeneinander");
        Assert.Equal(bow, Hunting.WithLoad(loaded, 0, 0), "leer geschossen wie zuvor");
        Assert.Equal(Wood(TreeKind.Walnut) << GunWood.Shift, HeldLook.Extra(loaded), "Mitspieler sehen nur das Holz");
        string text = ItemRegistry.Describe(loaded);
        Assert.True(text.StartsWith("Repetierarmbrust (Nussbaum, Tiersehne, ", StringComparison.Ordinal) || text.StartsWith($"{Name(ItemIds.RepeatingCrossbow)} ({Trees.Name(TreeKind.Walnut)}, Tiersehne, ", StringComparison.Ordinal), text);
        Assert.Equal($"{Name(ItemIds.LongStave)} ({Trees.Name(TreeKind.Maple)})", ItemRegistry.Describe(GunWood.With(new ItemStack(ItemIds.LongStave, 1), Wood(TreeKind.Maple))), "Stab");
        Assert.Equal(Name(ItemIds.LongStave), ItemRegistry.Describe(new ItemStack(ItemIds.LongStave, 1)), "ohne Holzart wie jeder Gegenstand");
    }

    [Test]
    public static void CarvingTemplatesLieInTheBillet()
    {
        var staves = Workpieces.For(WorkKind.Carving).ToList();
        Assert.True(staves.Select(r => r.Output.Id).SequenceEqual([ItemIds.ShapedStave, ItemIds.GreenFlatStave, ItemIds.GreenLongStave]) && staves.All(r => r.Id == r.Output.Id), "drei Stäbe, ihre Nummer ist die Kennung");
        Assert.True(staves.Select(r => r.Cost).SequenceEqual([1, 1, 2]), "der Langstab braucht zwei Stück");
        foreach (var r in staves)
        {
            var w = new Workpiece { Kind = WorkKind.Carving + (byte)Wood(TreeKind.Birch) };
            w.Begin(r);
            int waste = w.Wrong();
            Assert.True(waste is > 40 and < 140, $"{r.Name}: {waste} Späne");
            for (int y = 0; y < Workpieces.Size; y++)
            for (int x = 0; x < Workpieces.Size; x++)
                Assert.True(!r.At(x, y, 0) || w.At(x, y, 0), "die Vorlage liegt ganz im Scheit");
            // zusammenhängend: von einem Würfel aus erreicht man alle
            var cells = Enumerable.Range(0, 256).Select(i => (X: i % 16, Y: i / 16)).Where(c => r.At(c.X, c.Y, 0)).ToHashSet();
            var seen = new HashSet<(int, int)> { cells.First() };
            var open = new Queue<(int X, int Y)>(seen.Select(c => (c.Item1, c.Item2)));
            while (open.TryDequeue(out var c))
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (cells.Contains((c.X + dx, c.Y + dy)) && seen.Add((c.X + dx, c.Y + dy))) open.Enqueue((c.X + dx, c.Y + dy));
            Assert.Equal(cells.Count, seen.Count, $"{r.Name} ist ein Stück");
            var result = WorkResult.Nothing;
            while (AutoWork.NextChip(w) is var (ax, ay)) result = w.Apply(add: false, ax, ay, 0, 1);
            Assert.Equal(WorkResult.Done, result, $"{r.Name} von selbst fertig");
            var ruined = new Workpiece { Kind = WorkKind.Carving };
            ruined.Begin(r);
            Assert.True(ruined.Apply(add: false, cells.First().X, cells.First().Y, 0, 1) == WorkResult.Spared && ruined.At(cells.First().X, cells.First().Y, 0), "ein Schnitt in den Stab schadet ihm nicht");
        }
        foreach (var kind in Enum.GetValues<TreeKind>())
        {
            var held = GunWood.With(new ItemStack(ItemIds.BowStave, 1), Wood(kind));
            var work = Workpieces.KindFor(held);
            Assert.True(Workpieces.IsCarving(work) && Workpieces.Base(work) == WorkKind.Carving && Workpieces.Material(work) == ItemIds.BowStave && Workpieces.WithWood(new ItemStack(ItemIds.ShapedStave, 1), work) is var made
                        && GunWood.Kind(GunWood.Of(made)) == kind, $"{Trees.Name(kind)} bleibt beim Schnitzen erhalten");
        }
    }

    // ---------------- Der Weg jeder Waffe ----------------

    /// <summary>Baut einen Gegenstand aus Rohstoffen, Schritt für Schritt mit den echten Regeln; <paramref name="steps"/> schreibt den Weg mit.</summary>
    private static ItemStack Make(ushort item, int wood, List<string> steps)
    {
        ushort log = Trees.LogOf(GunWood.Kind(wood)!.Value);
        ItemStack Got(ushort want) => want == Recipes.AnyLog ? new ItemStack(log, 1) : Bowyer.CarriesWood(want) ? Make(want, wood, steps) : new ItemStack(want == Recipes.AnyGear ? ItemIds.Gear : want, 1);
        if (WeaponBench.For(item) is { } plan)
        {
            var laid = Enumerable.Repeat(ItemStack.Empty, plan.Parts.Length).ToArray();
            foreach (var part in plan.Parts)
            {
                var stack = Got(part.Item).WithCount(part.Count);
                int slot = WeaponBench.PlaceFor(plan, stack, laid);
                Assert.True(slot >= 0, $"{Name(item)}: {ItemRegistry.Describe(stack)} hat einen Platz");
                laid[slot] = stack.WithCount(laid[slot].Count + part.Count);
            }
            Assert.True(WeaponBench.Missing(plan, plan.Steps.Length - 1, laid) < 0, $"{Name(item)}: nichts fehlt");
            steps.Add($"Bank: {Name(item)}");
            return plan.Result(laid);
        }
        if (Workpieces.Making(item).FirstOrDefault(r => r.Kind == WorkKind.Carving) is { } carved)
        {
            steps.Add($"schnitzen: {Name(item)}");
            return Workpieces.WithWood(carved.Output, Workpieces.KindFor(Make(ItemIds.BowStave, wood, steps)));
        }
        if (Larder.DryJobs.FirstOrDefault(j => j.Dried == item) is { } job)
        {
            steps.Add($"trocknen: {Name(item)}");
            return Larder.Dried(Make(job.Raw, wood, steps));
        }
        var recipe = Recipes.All.Single(r => r.Output.Id == item);
        var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
        for (int i = 0; i < recipe.Inputs.Length; i++) grid[recipe.SlotOf(i)] = Got(recipe.Inputs[i]).WithCount(recipe.Amount(i));
        if (recipe.Tool != ToolKind.None) grid[recipe.ToolCell] = new ItemStack(Tool(recipe.Tool), 1);
        steps.Add($"Raster: {Name(item)}");
        var output = Recipes.Match(grid)?.Output ?? throw new Exception($"{Name(item)}: das Raster passt nicht");
        Assert.Equal(item, output.Id, "aus dem Raster");
        return output.WithCount(1);
    }

    [Test]
    public static void TheWoodOfTheFirstLogReachesEveryWeapon()
    {
        var ways = new HashSet<string>();
        foreach (ushort item in Strung)
        {
            foreach (var kind in Woods)
            {
                var steps = new List<string>();
                var made = Make(item, Wood(kind), steps);
                Assert.True(made.Id == item && GunWood.Kind(GunWood.Of(made)) == kind && made.Data == 0 && !Bowyer.HasSinew(made), $"{Name(item)} aus {Trees.Name(kind)}: {ItemRegistry.Describe(made)}");
                if (kind == TreeKind.Oak) Assert.True(ways.Add(string.Join(" > ", steps) + "/" + string.Join(", ", WeaponBench.For(item)?.Parts.Select(p => p.Item) ?? [])), $"{Name(item)} hat einen eigenen Weg");
            }
        }
        // mit Tiersehne bespannt
        var plan = WeaponBench.For(ItemIds.LongBow)!;
        var laid = plan.Parts.Select(p => p.Item == ItemIds.FlaxString ? new ItemStack(ItemIds.SinewString, 1) : p.Item == ItemIds.LongStave ? GunWood.With(new ItemStack(p.Item, 1), Wood(TreeKind.Maple)) : new ItemStack(p.Item, p.Count)).ToArray();
        Assert.True(plan.Parts.Zip(laid).All(x => plan.Accepts(System.Array.IndexOf(plan.Parts, x.First), x.Second.Id)) && Bowyer.HasSinew(plan.Result(laid)), "die Tiersehne passt auf denselben Platz und bleibt am Bogen");
        var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
        grid[0] = GunWood.With(new ItemStack(ItemIds.SeasonedStave, 1), Wood(TreeKind.Birch));
        grid[1] = new ItemStack(ItemIds.SinewString, 1);
        Assert.True(Recipes.Match(grid)?.Output is { Id: ItemIds.SimpleBow } simple && Bowyer.HasSinew(simple) && GunWood.Kind(GunWood.Of(simple)) == TreeKind.Birch, "der einfache Bogen auch aus dem trockenen Stab und mit Tiersehne");
        // zwei Stämme verschiedener Art: der obere zählt
        grid = [.. Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize)];
        var split = Recipes.All.Single(r => r.Output.Id == ItemIds.BowStave);
        (grid[split.SlotOf(0)], grid[split.SlotOf(1)], grid[split.ToolCell]) = (new ItemStack(BlockIds.BirchLog, 1), new ItemStack(BlockIds.PineLog, 1), new ItemStack(Tool(ToolKind.Axe), 1));
        Assert.True(Recipes.Match(grid)?.Output is { Count: Bowyer.StavesPerSplit } two && GunWood.Kind(GunWood.Of(two)) == TreeKind.Birch, "Bogenholz vom oberen Stamm");
    }

    [Test]
    public static void OldGridRecipesAreGone()
    {
        foreach (var l in Hunting.Launchers.Where(l => l.Gun is null))
        {
            bool simple = l.Item == ItemIds.SimpleBow;
            Assert.Equal(simple ? 1 : 0, Recipes.All.Count(r => r.Output.Id == l.Item), $"{Name(l.Item)}: Rezepte im Raster");
            Assert.True(simple == (WeaponBench.For(l.Item) is null), $"{Name(l.Item)}: Bauplan");
            if (WeaponBench.For(l.Item) is { } plan) Assert.True(plan.Epoch == l.Epoch && plan.Id == l.Item, $"{Name(l.Item)}: Epoche des Plans");
        }
        foreach (int id in (int[])[165, .. Enumerable.Range(168, 11), 1502, 1504]) Assert.True(Recipes.Get(id) is null, $"Rezept {id} ist weg und bleibt frei");
        foreach (var plan in Bowyer.Plans())
            Assert.True(plan.Seconds <= 12 + 5 * (int)plan.Epoch + 8, $"{Name(plan.Output)}: {plan.Seconds:0} s Arbeit passen zur Epoche");
    }

    /// <summary>Der früheste Weg zu jedem Gegenstand, für die Fehlermeldung.</summary>
    private static readonly Dictionary<ushort, string> Ways = [];

    /// <summary>Früheste Epoche, in der man an jeden Gegenstand kommt: über alle Rezepte, Vorgänge, Baupläne und Schmiedestücke, Metall ab seiner Epoche.</summary>
    private static Dictionary<ushort, int> FirstEpochs()
    {
        const int never = 99;
        var first = new Dictionary<ushort, int>();
        var ways = new List<(ushort Output, ushort[] Needs, ToolKind Tool, ContainerKind Station)>();
        ushort[] Any(ushort want) => want == 0 ? [] : [want];
        foreach (var r in Recipes.All) ways.Add((r.Output.Id, r.Inputs, r.Tool, ContainerKind.None));
        foreach (var p in ItemCatalog.Processes()) ways.Add((p.Output, [.. Any(p.Input), .. Any(p.Needs), .. Any(p.Extra)], ToolKind.None, p.Station));
        foreach (var plan in WeaponBench.Plans)
            ways.Add((plan.Output, [.. plan.Parts.Select(p => p.Item), .. plan.Steps.Any(s => s.Tool == BenchTool.Drill) ? Any(ItemIds.SpoonBit) : [], .. plan.Steps.Any(s => s.Tool == BenchTool.File) ? Any(ItemIds.GunFile) : [],
                plan.OnHorse ? BlockIds.CarvingHorse : BlockIds.WeaponBench], ToolKind.None, ContainerKind.None));
        foreach (var f in Forging.All) ways.Add((f.Output.Id, [ToolMaterials.Id(f.Metal, MaterialPart.Ingot)], ToolKind.None, ContainerKind.None));
        // die Bank steht schon oben mit allen Teilen; Zerlegen alter Rüstung und Werkzeuge zählt nicht als Weg zum Metall
        ways.RemoveAll(w => w.Station == ContainerKind.WeaponBench || w.Needs.Any(n => ItemRegistry.Exists(n) && ItemRegistry.Armor(n) is not null) && ToolMaterials.Of(w.Output) is not null);
        // was man auch findet oder erbeutet (Stöcke, Knochen), ist von Anfang an da, Metall, Werkzeug und Rüstung aus Beute nicht
        bool Found(ushort id) => Modern.GroupOf(id) is not (ModernGroup.Guns or ModernGroup.GunParts) && ItemCatalog.Source(id).Length > 0
                                 && ToolMaterials.Of(id) is null && Forging.All.All(f => f.Output.Id != id) && ItemRegistry.Armor(id) is null && ItemRegistry.Get(id).Tool is null;
        var made = ways.Select(w => w.Output).Where(o => !Found(o)).ToHashSet();
        int Of(ushort id) => first.TryGetValue(id, out int e) ? e : made.Contains(id) ? never : 0; // was niemand herstellt, findet man
        foreach (Metal metal in Enum.GetValues<Metal>())
            if (ToolMaterials.All.FirstOrDefault(m => m.Metal == metal) is { } m) first[ToolMaterials.Id(metal, MaterialPart.Ingot)] = (int)m.Epoch;
        var fixedMetal = first.Keys.ToHashSet();
        for (bool changed = true; changed;)
        {
            changed = false;
            foreach (var (output, needs, tool, station) in ways)
            {
                if (fixedMetal.Contains(output)) continue;
                int at = 0;
                foreach (ushort need in needs) at = System.Math.Max(at, Recipes.IsGroup(need) ? Recipes.Variants(need, false).Min(Of) : Of(need));
                if (tool != ToolKind.None) at = System.Math.Max(at, ItemRegistry.All.Where(d => d.Tool?.Kind == tool).Min(d => Of(d.Id)));
                var blocks = station == ContainerKind.None ? [] : BlockRegistry.All.Where(b => b is not null && ContainerRules.KindOf(b.Id) == station && ItemCatalog.Listed.Any(i => i.Id == b.Id)).Select(b => b!.Id).ToList();
                if (blocks.Count > 0) at = System.Math.Max(at, blocks.Min(Of));
                if (at >= Of(output)) continue;
                first[output] = at;
                Ways[output] = $"Epoche {at} aus {string.Join(", ", needs.Select(n => $"{Recipes.IngredientName(n)} ({(Recipes.IsGroup(n) ? Recipes.Variants(n, false).Min(Of) : Of(n))})"))} {(tool == ToolKind.None ? "" : tool)} {(station == ContainerKind.None ? "" : station)}";
                changed = true;
            }
        }
        foreach (ushort id in made) first.TryAdd(id, never);
        return first;
    }

    [Test]
    public static void EveryIngredientIsWithinReachOfItsEpoch()
    {
        var first = FirstEpochs();
        int At(ushort id) => Recipes.IsGroup(id) ? Recipes.Variants(id, false).Min(v => first.GetValueOrDefault(v)) : first.GetValueOrDefault(id);
        foreach (ushort id in (ushort[])[ItemIds.Cordage, ItemIds.BowStave, ItemIds.FlaxString, ItemIds.SimpleBow, BlockIds.CarvingHorse])
            Assert.True(At(id) == (int)Epoch.Stone, $"{Name(id)}: in der Steinzeit, nicht erst in Epoche {At(id)}");
        foreach (var (id, epoch) in new[] { (ItemIds.CopperPlate, Epoch.Copper), (BlockIds.WeaponBench, Epoch.Bronze), (ItemIds.BronzeNut, Epoch.Bronze), (ItemIds.IronProd, Epoch.Iron), (ItemIds.BowCam, Epoch.Industry) })
            Assert.Equal((int)epoch, At(id), $"die Rechnung unterscheidet die Epochen: {Name(id)} ({Ways.GetValueOrDefault(id)})");
        foreach (var plan in Bowyer.Plans())
        {
            foreach (var part in plan.Parts) Assert.True(At(part.Item) <= (int)plan.Epoch, $"{Name(plan.Output)} ({plan.Epoch}): {Recipes.IngredientName(part.Item)} gibt es erst in Epoche {At(part.Item)} ({Ways.GetValueOrDefault(part.Item)})");
            Assert.True(At(plan.Output) <= (int)plan.Epoch, $"{Name(plan.Output)}: erst in Epoche {At(plan.Output)} zu bauen");
        }
        Assert.True(At(ItemIds.HideGlue) <= (int)Epoch.Copper && At(ItemIds.Bucket) <= (int)Epoch.Copper && At(ItemIds.CookingPot) <= (int)Epoch.Copper, "Leim in der Kupferzeit");
    }

    // ---------------- Leim, Beute, Neubespannen, Bilder ----------------

    [Test]
    public static void HidesAndWaterBoilToGlue()
    {
        static ItemStack Water(int liters) => Barrels.Bucket(BlockIds.Water, liters);
        var two = Cooking.Evaluate([new ItemStack(ItemIds.Hide, 2), Water(3)], 4);
        Assert.True(two is { Meal: null, Servings: 2, Cooks: true } && two.Product == new ItemStack(ItemIds.HideGlue, 2 * Bowyer.GluePerHide) && two.Seconds is > 30 and < 90, $"zwei Felle, zwei Leim ({two})");
        Assert.True(!Cooking.Evaluate([new ItemStack(ItemIds.Hide, 2)], 4).Cooks && !Cooking.Evaluate([new ItemStack(ItemIds.Hide, 2), Water(1)], 4).Cooks
                    && !Cooking.Evaluate([new ItemStack(ItemIds.Hide, 5), Water(9)], 4).Cooks && !Cooking.Evaluate([new ItemStack(ItemIds.Hide, 1), new ItemStack(ItemIds.RawMeat, 1), Water(5)], 4).Cooks,
            "ohne Wasser, mit zu wenig, zu viele Felle oder mit Fleisch wird es nichts");
        Assert.True(Cooking.IsIngredient(ItemIds.Hide) && ItemCatalog.Processes().Any(p => p.Output == ItemIds.HideGlue && p.Input == ItemIds.Hide), "ins Feld und ins Lexikon");
    }

    [Test]
    public static void BigAnimalsGiveSinewAndHorn()
    {
        int Of(EntityKind kind, byte variant, ushort item) => Bowyer.Loot(kind, variant).Where(s => s.Id == item).Sum(s => s.Count);
        Assert.True(Of(EntityKind.Deer, Livestock.Female, ItemIds.RawSinew) == 2 && Of(EntityKind.Deer, Livestock.Male, ItemIds.HornPlates) == 0, "Reh: Sehnen, kein Horn (der Hirsch hat sein Geweih)");
        Assert.True(Of(EntityKind.Cattle, Livestock.Female, ItemIds.HornPlates) == 2 && Of(EntityKind.Goat, Livestock.Male, ItemIds.HornPlates) == 1 && Of(EntityKind.Goat, Livestock.Female, ItemIds.HornPlates) == 0, "Horn von Rind und Bock");
        Assert.True(!Bowyer.Loot(EntityKind.Cattle, Livestock.Baby).Any() && !Bowyer.Loot(EntityKind.Chicken, Livestock.Female).Any(), "nichts vom Kalb, nichts vom Huhn");
        foreach (var kind in Enum.GetValues<EntityKind>())
            foreach (byte variant in (byte[])[Livestock.Female, Livestock.Male])
                if (Bowyer.SinewOf(kind) > 0)
                {
                    var loot = Remains.Loot(Creatures.Get(kind), variant, 1, new Random(3));
                    Assert.True(loot.Count <= Remains.LootSlots && loot.Any(s => s.Id == ItemIds.RawSinew), $"{kind}: passt in den Kadaver");
                }
    }

    [Test]
    public static void ANewStringRepairsEveryBow()
    {
        foreach (ushort item in Strung)
        {
            var worn = Hunting.LauncherOf(item)!.Crossbow ? Hunting.WithLoad(GunWood.With(new ItemStack(item, 1, 40), Wood(TreeKind.Ebony)), ItemIds.IronBolt, 1) : GunWood.With(new ItemStack(item, 1, 40), Wood(TreeKind.Ebony));
            Assert.True(WeaponBench.Plan(-item) is { IsRepair: true } plan && WeaponBench.Worn(worn), $"{Name(item)}: lässt sich ausbessern");
            plan = WeaponBench.Plan(-item)!;
            foreach (ushort cord in (ushort[])[ItemIds.FlaxString, ItemIds.SinewString])
            {
                Assert.Equal(1, WeaponBench.PlaceFor(plan, new ItemStack(cord, 1), [worn, ItemStack.Empty]), "die Sehne daneben");
                var fixedBow = plan.Result([worn, new ItemStack(cord, 1)]);
                Assert.Equal(Bowyer.Strung(worn with { Data = 0 }, cord == ItemIds.SinewString), fixedBow, $"{Name(item)}: wieder ganz, Holz und Bolzen bleiben, die Sehne ist die neue");
            }
        }
        foreach (ushort item in (ushort[])[ItemIds.AirHarpoon, ItemIds.DartRifle, ItemIds.GluedLimbs, ItemIds.CrossbowTiller]) Assert.True(WeaponBench.Plan(-item) is null, $"{Name(item)}: nichts auszubessern");
        Assert.True(WeaponBench.Plan(-ItemIds.Musket) is { } gun && gun.Parts[1].Item == ItemIds.IronPlate, "Schusswaffen weiter mit Eisen");
    }

    [Test]
    public static void TheHorseTakesOnlyEarlyPlans()
    {
        var early = WeaponBench.Plans.Where(p => WeaponBench.Allows(BlockIds.CarvingHorse, p)).Select(p => p.Output).ToHashSet();
        Assert.True(early.SetEquals([ItemIds.FlatBow, ItemIds.CopperBow, ItemIds.BoneBow]), $"am Schnitzbock: {string.Join(", ", early.Select(Name))}");
        for (int f = 0; f < 4; f++)
        {
            ushort horse = (ushort)(BlockIds.CarvingHorse + f);
            Assert.True(WeaponBench.Is(horse) && WeaponBench.IsHorse(horse) && ContainerRules.KindOf(horse) == ContainerKind.WeaponBench && Models.Block(horse) is { Count: > 10 }, "Schnitzbock in jeder Richtung");
        }
        Assert.True(WeaponBench.Plans.All(p => WeaponBench.Allows(BlockIds.WeaponBench, p)) && !WeaponBench.IsHorse(BlockIds.WeaponBench), "die Waffenbank kann alles");
        Assert.True(WeaponBench.Allows(BlockIds.CarvingHorse, WeaponBench.Plan(-ItemIds.SimpleBow)!) && !WeaponBench.Allows(BlockIds.CarvingHorse, WeaponBench.Plan(-ItemIds.Crossbow)!), "neu bespannen: frühe Bögen auch am Schnitzbock");
    }

    [Test]
    public static void ThePickerShowsWhatTheBlockCanDo()
    {
        ItemStack simple = new(ItemIds.SimpleBow, 1, 30), cross = new(ItemIds.Crossbow, 1, 30);
        var horse = WeaponBench.PlansAt((ushort)(BlockIds.CarvingHorse + 1), ItemStack.Empty).ToList();
        Assert.True(horse.Select(p => p.Output).SequenceEqual([ItemIds.FlatBow, ItemIds.CopperBow, ItemIds.BoneBow]), "am Schnitzbock nur die frühen Bögen: " + string.Join(", ", horse.Select(p => Name(p.Output))));
        Assert.True(WeaponBench.PlansAt(BlockIds.WeaponBench, ItemStack.Empty).SequenceEqual(WeaponBench.Plans), "an der Waffenbank alle");
        Assert.True(WeaponBench.PlansAt(BlockIds.CarvingHorse, simple).First() is { IsRepair: true, Output: ItemIds.SimpleBow }, "der abgenutzte Bogen in der Hand steht vorn");
        Assert.True(!WeaponBench.PlansAt(BlockIds.CarvingHorse, cross).Any(p => p.IsRepair), "eine Armbrust bespannt man dort nicht");
        Assert.True(WeaponBench.PlansAt(BlockIds.WeaponBench, cross).First() is { IsRepair: true, Output: ItemIds.Crossbow }, "an der Waffenbank schon");
    }

    [Test]
    public static void TheWorkGrowsOnTheBench()
    {
        foreach (var plan in (BenchPlan[])[.. Bowyer.Plans(), .. Strung.Select(i => WeaponBench.Repair(i)!)])
        {
            ItemStack Part(int i) => (plan.Parts[i].Item is var id && GunWood.Carries(id) ? GunWood.With(new ItemStack(id, 1), Wood(TreeKind.Purpleheart)) : new ItemStack(id, 1)).WithCount(plan.Parts[i].Count);
            int planks = BlockRegistry.Get(Trees.Def(TreeKind.Purpleheart).Planks).TileSide;
            for (int step = 0; step < plan.Steps.Length; step++)
            for (int share = 0; share <= BenchView.Full; share += 4)
            {
                var laid = plan.Parts.Select((p, i) => p.Step <= step ? Part(i) : ItemStack.Empty).ToArray();
                string where = $"{Name(plan.Output)}, {plan.Steps[step].Name}, {share}/{BenchView.Full}";
                var scene = Models.SceneOf(new BenchView(plan.Id, step, share, true, laid), null);
                Assert.True(scene is not null && scene.Work.Count + scene.Loose.Count > 0 && scene.Scale is > 0.4f and < 1, where + ": es liegt etwas da");
                Assert.True(float.IsFinite(scene!.WorkAt) && MathF.Abs(scene.WorkAt - scene.Middle) * scene.Scale <= 8, where + ": die Hand arbeitet auf der Platte");
                Assert.True(scene.Loose.All(laid.Contains), where + ": lose liegt nur, was aufgelegt ist");
                bool thread = scene.Work.Any(IsString);
                if (Bowyer.IsStrung(plan.Output) && step < plan.Steps.Length - 1) Assert.True(!thread, where + ": noch ohne Sehne");
                if (Bowyer.IsStrung(plan.Output) && step == plan.Steps.Length - 1 && share == BenchView.Full) Assert.True(thread, where + ": bespannt");
                Assert.True(scene.Work.Where(IsString).All(Thin), where + ": die Sehne bleibt ein Faden");
                if (GunWood.Carries(plan.Output) && laid.Any(s => GunWood.Of(s) > 0) && scene.Work.Count > 0 && !(plan.Output == ItemIds.CompoundBow && share == 0 && step < 2))
                    Assert.True(scene.Work.Any(b => b.Tile == planks), where + ": in seinem Holz");
            }
        }
        // auch in der Hand: Wo die Sehne in der Ebene eines anderen Teils liegt, macht der Flimmerschutz sie dünner oder dicker
        foreach (ushort id in Strung)
            Assert.True(Models.Tool(id)!.Where(IsString).ToList() is { Count: 2 } halves && halves.All(Thin), Name(id) + ": die Sehne in der Hand ist ein Faden");

        static bool IsString(ModelBox b) => b.Tile == BlockRegistry.TileToolCord && b.X1 - b.X0 < 1 && b.Y1 - b.Y0 > 5;
        static bool Thin(ModelBox b) => MathF.Abs(b.X1 - b.X0 - 0.24f) < 0.01f && MathF.Abs(b.Z1 - b.Z0 - 0.24f) < 0.01f;
    }

    [Test]
    public static void TheNameLineKnowsTheLoad()
    {
        var bow = GunWood.With(new ItemStack(ItemIds.Crossbow, 1), Wood(TreeKind.Birch));
        var gun = new ItemStack(ItemIds.Musket, 1);
        Assert.Equal(0, Hunting.LoadSteps(bow), "leer, auch mit Holzart");
        Assert.True(Hunting.LoadSteps(Hunting.WithLoad(bow, ItemIds.IronBolt, 1)) > 0, "geladen");
        int[] steps = [Hunting.LoadSteps(gun), Hunting.LoadSteps(GunState.WithStage(gun, 1)), Hunting.LoadSteps(GunState.WithStage(gun, 2, ItemIds.LeadBall)), Hunting.LoadSteps(GunState.WithLoad(gun, ItemIds.LeadBall, 1))];
        Assert.True(steps.SequenceEqual(steps.Order()) && steps.Distinct().Count() == 4, "jeder Ladeschritt zählt mehr: " + string.Join(", ", steps));
        Assert.Equal(0, Hunting.LoadSteps(new ItemStack(ItemIds.LongBow, 1)), "ein Bogen ist nie geladen");
    }

    [Test]
    public static void OneSeesTheWood()
    {
        foreach (ushort item in (ushort[])[.. Bowyer.Ids.Where(Bowyer.CarriesWood), .. Strung])
        {
            var pictures = new HashSet<string>();
            foreach (var kind in (TreeKind[])[TreeKind.Birch, TreeKind.Walnut, TreeKind.Ebony, TreeKind.Purpleheart])
            {
                var stack = GunWood.With(new ItemStack(item, 1), Wood(kind));
                int wood = Models.WoodOf(stack), planks = BlockRegistry.Get(Trees.Def(kind).Planks).TileSide;
                var mesh = Models.Item(stack, null);
                Assert.True(!mesh.IsEmpty && mesh.Layers.Contains(planks), $"{Name(item)} aus {Trees.Name(kind)}: die Bretter dieser Art");
                Assert.True(ReferenceEquals(mesh, Models.Item(HeldLook.Of(stack), null)), $"{Name(item)} aus {Trees.Name(kind)}: Mitspieler sehen dasselbe");
                byte[] icon = BodyIcons.Is(item) ? BodyIcons.Render(stack, null) : TextureAtlas.WoodIcon(stack);
                Assert.True(pictures.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(icon))), $"{Name(item)} aus {Trees.Name(kind)}: eigenes Symbol");
                if (Hunting.LauncherOf(item) is { } l) Assert.True(Models.LauncherMesh(item, 1, l.Crossbow, true, wood).Layers.Contains(planks), $"{Name(item)}: auch gespannt");
            }
        }
        foreach (ushort item in Bowyer.Ids) Assert.True(!Models.Item(item).IsEmpty && BodyIcons.Is(item), $"{Name(item)}: eigene Form");
        Assert.Equal(0, Models.WoodOf(new ItemStack(ItemIds.LongBow, 1)), "ohne Holzart wie bisher");
    }

    // ---------------- Auf dem Server ----------------

    /// <summary>Anna auf einer freien Steinfläche, mit Bänken und Gestellen, und allem, was der Bogenbau braucht.</summary>
    private sealed class Yard : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos Feet;
        public readonly List<string> Said = [];

        public Yard(string dir, bool build = true)
        {
            Server = new GameServer(new ServerOptions { WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false });
            Server.Start();
            Server.NoShotBreakForTest = true;
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Until(() => Anna.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            if (!build) return;
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 12; dx++)
            for (int dy = -1; dy <= 5; dy++) blocks.Add((Feet.Offset(dx, dy, dz), dy < 0 ? BlockIds.Granite : BlockIds.Air));
            Server.SetBlocks([.. blocks]);
            Server.SetBlocks((Bench, BlockIds.WeaponBench), (Horse, BlockIds.CarvingHorse), (Rack, BlockIds.DryRack), (Chest, BlockIds.Chest));
            Until(() => Anna.World.GetBlock(Chest) == BlockIds.Chest && Anna.World.GetBlock(Bench) == BlockIds.WeaponBench && Larder.IsDryRack(Anna.World.GetBlock(Rack)), "Werkstatt steht");
            Server.AirTemperatureForTest = 20;
        }

        public BlockPos Bench => Feet.Offset(1, 0, 2);
        public BlockPos Horse => Feet.Offset(-1, 0, 2);
        public BlockPos Rack => Feet.Offset(0, 0, -2);
        public BlockPos Chest => Feet.Offset(-2, 0, 0);
        public BlockPos Floor => Feet.Offset(2, -1, 0);

        public void Pump() => Anna.Poll(e => { if (e is ClientEvent.Chat c) Said.Add(c.Text); });

        public void Until(Func<bool> done, string what, int ms = 15000) => Assert.Eventually(done, Pump, what, ms);

        public void Slot(int slot, ItemStack stack)
        {
            Server.SetSlotForTest("Anna", slot, stack);
            Until(() => Same(Anna.Inventory[slot], stack), $"{(stack.IsEmpty ? "leer" : Name(stack.Id))} im Feld");
        }

        /// <summary>Derselbe Stapel; Fett altert schon, während er zum Spieler unterwegs ist.</summary>
        private static bool Same(ItemStack a, ItemStack b) => a == b || Farming.IsPerishable(b.Id) && (a.Id, a.Count, a.Extra) == (b.Id, b.Count, b.Extra);

        public void Hold(ItemStack stack)
        {
            Anna.SelectSlot(0);
            Slot(0, stack);
            Until(() => Anna.Inventory.Selected == 0, "in der Hand");
        }

        /// <summary>Der erste Stapel davon im Gepäck; danach ist das Gepäck leer.</summary>
        public ItemStack Grab(ushort item, string what)
        {
            Until(() => Anna.Inventory.CountOf(item) > 0, what);
            var got = Anna.Inventory.Snapshot().First(s => s.Id == item);
            Server.ClearInventoryForTest("Anna");
            Until(() => Anna.Inventory.Snapshot().All(s => s.IsEmpty), "Gepäck leer");
            return got;
        }

        /// <summary>Im Raster herstellen, mit Umschalt-Klick ins Gepäck.</summary>
        public ItemStack Craft(ushort item, params ItemStack[] parts)
        {
            var recipe = Recipes.All.Single(r => r.Output.Id == item);
            for (int i = 0; i < parts.Length; i++) Slot(i + 1, parts[i]);
            Anna.FillRecipe(recipe.Id);
            Until(() => Anna.GridRecipe?.Output.Id == item, $"{Name(item)}: Zutaten im Raster");
            Anna.ClickSlot(SlotArea.Output, 0, 2);
            Until(() => Anna.Inventory.CountOf(item) >= recipe.Output.Count, $"{Name(item)} hergestellt");
            Anna.CloseInventory();
            Until(() => Anna.Grid.All(g => g.IsEmpty) && parts.All(p => ItemRegistry.Tool(p) is null || Anna.Inventory.CountOf(p.Id) == 1), "das Werkzeug ist zurück");
            return Grab(item, $"{Name(item)} im Gepäck");
        }

        /// <summary>Bogenholz auf den Boden legen und mit dem Messer schnitzen.</summary>
        public ItemStack Carve(ushort stave, ItemStack billets)
        {
            var at = Floor.Offset(0, 1, 0);
            Hold(billets);
            Anna.UseBlock(Floor);
            Until(() => Anna.Workpieces.ContainsKey(at), "Scheit liegt");
            Anna.WorkAction(at, WorkActionKind.Select, stave);
            Until(() => Anna.Workpieces[at].Recipe == stave, "Vorlage gewählt");
            Hold(new ItemStack(Tool(ToolKind.Knife), 1));
            var beat = System.Diagnostics.Stopwatch.StartNew();
            var w = Anna.Workpieces[at];
            Assert.Equal(GunWood.Of(billets), Workpieces.WoodOf(w.Kind), "Holzart am Werkstück");
            // bis auf ein paar Späne mit dem Messer in der Hand, Schnitt für Schnitt
            Until(() => !Anna.Workpieces.ContainsKey(at), () =>
            {
                if (beat.ElapsedMilliseconds < 25 || Anna.Workpieces.GetValueOrDefault(at) is not { } now || AutoWork.NextChip(now) is not var (x, y)) return;
                beat.Restart();
                Anna.WorkAction(at, WorkActionKind.Remove, x, y, 0, 1);
            }, $"{Name(stave)} geschnitzt", 60000);
            Until(() => Anna.Inventory[0].Data > 0, "das Messer ist benutzt");
            return Grab(stave, Name(stave));
        }

        private void Until(Func<bool> done, Action act, string what, int ms) => Assert.Eventually(done, () => { Pump(); act(); }, what, ms);

        /// <summary>Aufhängen, die Zeit vorstellen, abnehmen.</summary>
        public ItemStack Dry(ItemStack raw)
        {
            Hold(raw);
            Anna.UseBlock(Rack, sneak: true);
            Until(() => Server.DryForTest(Rack) is { } d && d.Slots.Any(s => s.Id == raw.Id), $"{Name(raw.Id)} hängt");
            Until(() => Anna.Displays.TryGetValue(Rack, out var v) && v.Any(s => s.Id == raw.Id && GunWood.Of(s) == GunWood.Of(raw)), "man sieht es hängen, in seinem Holz");
            ushort dried = Larder.DryJobFor(raw.Id)!.Dried;
            Server.SetDriedForTest(Rack, 1);
            Until(() => Server.DryForTest(Rack) is { } d && d.Slots.Any(s => s.Id == dried), $"{Name(dried)}: trocken");
            Hold(ItemStack.Empty);
            Anna.UseBlock(Rack);
            return Grab(dried, $"{Name(dried)} abgenommen");
        }

        public BenchView? View(BlockPos bench) => Anna.Benches.GetValueOrDefault(bench);

        /// <summary>Auf der Bank bauen; <paramref name="special"/> liegt statt gewöhnlicher Teile auf.</summary>
        public ItemStack Build(BlockPos bench, int planId, params ItemStack[] special)
        {
            var plan = WeaponBench.Plan(planId)!;
            if (plan.IsRepair) Hold(special[0]);
            Anna.Bench(BenchAction.Choose, bench, planId);
            Until(() => View(bench)?.Plan == planId, $"{Name(plan.Output)}: Plan");
            for (int i = plan.IsRepair ? 1 : 0; i < plan.Parts.Length; i++)
            {
                var part = plan.Parts[i];
                var own = special.FirstOrDefault(s => plan.Accepts(i, s.Id));
                var stack = own.IsEmpty ? new ItemStack(part.Item == Recipes.AnyGear ? ItemIds.Gear : part.Item == Recipes.AnyLog ? BlockIds.Log : part.Item, part.Count) : own;
                int before = View(bench)!.Laid.Sum(s => s.Count);
                Hold(stack);
                Anna.UseBlock(bench);
                Until(() => View(bench)!.Laid.Sum(s => s.Count) == before + part.Count, $"{Name(plan.Output)}: {Name(stack.Id)} liegt auf");
            }
            for (int step = 0; step < plan.Steps.Length; step++)
            {
                Hold(new ItemStack(plan.Steps[step].Tool switch { BenchTool.Knife => Tool(ToolKind.Knife), BenchTool.Hammer => Tool(ToolKind.Hammer), BenchTool.Drill => ItemIds.SpoonBit, _ => ItemIds.GunFile }, 1));
                Anna.Bench(BenchAction.Work, bench);
                int at = step;
                Until(() => View(bench) is { Working: true }, $"{Name(plan.Output)}: {plan.Steps[step].Name}");
                Server.SetProgressForTest(bench, 0.98);
                Until(() => View(bench) is null || View(bench)!.Step > at, $"{Name(plan.Output)}: {plan.Steps[step].Name} fertig");
                Anna.Bench(BenchAction.Rest, bench);
            }
            Until(() => View(bench) is null, "die Bank ist frei");
            return Grab(plan.Output, $"{Name(plan.Output)} fertig");
        }

        /// <summary>Ein Schuss nach Osten: das Geschoss fliegt, die Waffe ist einmal benutzt.</summary>
        public void Shoot(ItemStack weapon)
        {
            var launcher = Hunting.LauncherOf(weapon.Id)!;
            ushort ammo = Hunting.Projectiles.First(p => Hunting.Fits(launcher, p.Item)).Item;
            Hold(weapon);
            Slot(1, new ItemStack(ammo, 8));
            int Shots() => Anna.Entities.Values.Count(e => e.Kind == EntityKind.Projectile);
            int before = Shots();
            void Pull(double hold)
            {
                Anna.Shoot(false, -System.Math.PI / 2, 0.05);
                var until = DateTime.UtcNow.AddSeconds(hold);
                while (DateTime.UtcNow < until) { Pump(); Thread.Sleep(5); }
                Anna.Shoot(true, -System.Math.PI / 2, 0.05);
            }
            Pull(launcher.Draw + 0.15);
            if (launcher.Crossbow)
            {
                Until(() => Hunting.Loaded(Anna.Inventory[0]).Count > 0, $"{Name(weapon.Id)} geladen");
                Assert.True(GunWood.Of(Anna.Inventory[0]) == GunWood.Of(weapon) && Bowyer.HasSinew(Anna.Inventory[0]) == Bowyer.HasSinew(weapon), "Holz und Sehne auch geladen");
                Pull(0.05);
            }
            Until(() => Shots() > before, $"{Name(weapon.Id)} schießt");
            bool spares = Bowyer.Endurance(weapon) > 1; // zähes Holz spart ab und zu einen Punkt: ein einzelner Schuss darf dann spurlos bleiben
            Until(() => Anna.Inventory[0] is var used && used.Id == weapon.Id && (spares || used.Data > weapon.Data) && GunWood.Of(used) == GunWood.Of(weapon), $"{Name(weapon.Id)}: einmal benutzt, das Holz bleibt");
            Server.ClearInventoryForTest("Anna");
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
        }
    }

    private static void In(Action<string> body)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try { body(dir); }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    private static ItemStack Split(Yard y, ushort log) => y.Craft(ItemIds.BowStave, new ItemStack(log, 2), new ItemStack(Tool(ToolKind.Axe), 1));

    /// <summary>Steinzeit ganz ohne Bank: spalten, schnitzen, Sehne drehen, bespannen, schießen.</summary>
    [Test]
    public static void ASimpleBowFromLogToShot() => In(dir =>
    {
        using var y = new Yard(dir);
        var billets = Split(y, BlockIds.BirchLog);
        Assert.True(billets.Count == Bowyer.StavesPerSplit && GunWood.Kind(GunWood.Of(billets)) == TreeKind.Birch, "Bogenholz aus Birke");
        // ohne Messer geht es nicht, der Langstab braucht zwei gleiche Stücke
        var at = y.Floor.Offset(0, 1, 0);
        y.Hold(billets.WithCount(1));
        y.Slot(1, GunWood.With(new ItemStack(ItemIds.BowStave, 1), Wood(TreeKind.Oak)));
        y.Anna.UseBlock(y.Floor);
        y.Until(() => y.Anna.Workpieces.ContainsKey(at), "Scheit liegt");
        y.Anna.WorkAction(at, WorkActionKind.Select, ItemIds.GreenLongStave);
        y.Until(() => y.Said.Any(t => t.Contains("aus einer Holzart")), "Birke und Eiche geben keinen Langstab");
        Assert.True(y.Anna.Inventory.CountOf(ItemIds.BowStave) == 2, "nichts verbraucht");
        y.Anna.WorkAction(at, WorkActionKind.Select, ItemIds.ShapedStave);
        y.Until(() => y.Anna.Workpieces[at].Recipe == ItemIds.ShapedStave && y.Anna.Inventory[0].IsEmpty && y.Anna.Inventory[1].Count == 1, "das Stück Birke ist genommen, nicht die Eiche");
        int whole = y.Anna.Workpieces[at].FilledCount;
        y.Anna.WorkAction(at, WorkActionKind.Auto);
        y.Until(() => y.Said.Any(t => t.Contains("Messer")), "mit leerer Hand schnitzt man nicht");
        Assert.Equal(whole, y.Anna.Workpieces[at].FilledCount, "nichts geschehen");
        // abgebaut kommt das Holz zurück, mit seiner Art
        y.Anna.RequestBreak(at);
        y.Until(() => !y.Anna.Workpieces.ContainsKey(at), "aufgehoben");
        y.Anna.SendMove(at.Center + new Vec3d(0, -0.5, 0), 0, 0);
        y.Until(() => y.Anna.Inventory.Snapshot().Any(s => s.Id == ItemIds.BowStave && GunWood.Kind(GunWood.Of(s)) == TreeKind.Birch), "die Birke ist wieder da");
        y.Anna.SendMove(y.Feet.Center + new Vec3d(0, -0.5, 0), 0, 0);
        y.Server.ClearInventoryForTest("Anna");
        y.Until(() => y.Anna.Inventory.Snapshot().All(s => s.IsEmpty), "Gepäck leer");

        var stave = y.Carve(ItemIds.ShapedStave, billets.WithCount(1));
        Assert.Equal(TreeKind.Birch, GunWood.Kind(GunWood.Of(stave))!.Value, "der Stab ist aus Birke");
        var cord = y.Craft(ItemIds.FlaxString, new ItemStack(ItemIds.Cordage, 2));
        var bow = y.Craft(ItemIds.SimpleBow, stave, cord);
        Assert.Equal(GunWood.With(new ItemStack(ItemIds.SimpleBow, 1), Wood(TreeKind.Birch)), bow, "der Bogen auch");
        y.Shoot(bow);
    });

    /// <summary>Jede Waffe mit Sehne vom gespaltenen Stamm über Gestell und Bank bis zum Schuss, jede in einem anderen Holz, die Hälfte mit Tiersehne.</summary>
    [Test]
    public static void EveryBowAndCrossbowFromLogToShot() => In(dir =>
    {
        var kept = new List<ItemStack>();
        using (var y = new Yard(dir))
        {
            var kinds = Woods;
            int n = 0;
            foreach (ushort item in Strung.Where(i => i != ItemIds.SimpleBow))
            {
                var kind = kinds[n % kinds.Length];
                bool sinew = n++ % 2 == 1;
                var wood = Wood(kind);
                ItemStack Of(ushort id) => GunWood.With(new ItemStack(id, 1), wood);
                var plan = WeaponBench.For(item)!;
                var bench = plan.OnHorse ? y.Horse : y.Bench;
                var parts = new List<ItemStack> { y.Craft(sinew ? ItemIds.SinewString : ItemIds.FlaxString, new ItemStack(sinew ? ItemIds.RawSinew : ItemIds.Cordage, 2)) };
                if (plan.Parts.Any(p => p.Item == ItemIds.SeasonedStave)) parts.Add(y.Dry(Of(ItemIds.ShapedStave)));
                if (plan.Parts.Any(p => p.Item == ItemIds.FlatStave)) parts.Add(y.Dry(Of(ItemIds.GreenFlatStave)));
                if (plan.Parts.Any(p => p.Item == ItemIds.LongStave)) parts.Add(y.Dry(Of(ItemIds.GreenLongStave)));
                if (plan.Parts.Any(p => p.Item == ItemIds.CuredLimbs)) parts.Add(y.Dry(y.Build(y.Bench, ItemIds.GluedLimbs, y.Dry(Of(ItemIds.ShapedStave)))));
                if (plan.Parts.Any(p => p.Item == ItemIds.CrossbowTiller)) parts.Add(y.Build(y.Bench, ItemIds.CrossbowTiller, new ItemStack(Trees.LogOf(kind), 1)));
                var made = y.Build(bench, item, [.. parts]);
                Assert.Equal(Bowyer.Strung(Of(item), sinew), made, $"{Name(item)} aus {Trees.Name(kind)}");
                y.Shoot(made);
                kept.Add(made with { Data = 9 });
            }
            // in die Truhe, speichern
            for (int i = 0; i < kept.Count; i++) y.Server.PutInContainerForTest(y.Chest, i, kept[i]);
            y.Until(() => kept.Select((s, i) => (s, i)).All(k => y.Server.ContainerSlotsForTest(y.Chest)[k.i] == k.s), "in der Truhe");
            y.Server.SaveForTest();
        }
        using (var y = new Yard(dir, build: false))
        {
            var chest = y.Server.ContainerSlotsForTest(y.Chest);
            for (int i = 0; i < kept.Count; i++) Assert.Equal(kept[i], chest[i], "nach dem Laden wie zuvor");
            // neu bespannen: wieder ganz, das Holz bleibt
            var repaired = y.Build(y.Bench, -kept[^1].Id, kept[^1], new ItemStack(ItemIds.SinewString, 1));
            Assert.Equal(Bowyer.Strung(kept[^1] with { Data = 0 }, true), repaired, "neu bespannt");
        }
    });

    /// <summary>Am Schnitzstab vorbei: Der Schnitzbock weist Späteres ab, Pulverkuchen trocknet jetzt auch, im Regen verliert die Tiersehne.</summary>
    [Test]
    public static void HorseRackAndPotOnTheServer() => In(dir =>
    {
        using var y = new Yard(dir);
        y.Anna.Bench(BenchAction.Choose, y.Horse, ItemIds.Crossbow);
        y.Until(() => y.Said.Any(t => t.Contains("Waffenbank")), "die Armbrust braucht die Waffenbank");
        Assert.True(y.View(y.Horse) is null, "kein Plan");
        var mended = y.Build(y.Horse, -ItemIds.SimpleBow, GunWood.With(new ItemStack(ItemIds.SimpleBow, 1, 30), Wood(TreeKind.Larch)), new ItemStack(ItemIds.FlaxString, 1));
        Assert.Equal(GunWood.With(new ItemStack(ItemIds.SimpleBow, 1), Wood(TreeKind.Larch)), mended, "der einfache Bogen, neu bespannt am Schnitzbock");

        Assert.Equal(new ItemStack(ItemIds.DryPowder, 2), y.Dry(new ItemStack(ItemIds.DampPowder, 2)), "Pulverkuchen trocknet, ohne zu verderben");
        // von allein, nur durch die Zeit: drei Spieltage bei gutem Wetter
        y.Hold(GunWood.With(new ItemStack(ItemIds.ShapedStave, 2), Wood(TreeKind.Maple)));
        y.Anna.UseBlock(y.Rack, sneak: true);
        y.Until(() => y.Server.DryForTest(y.Rack) is { } d && d.Slots.Any(s => s.Id == ItemIds.ShapedStave), "hängt");
        y.Server.PassDaysForTest(1);
        y.Until(() => y.Server.DryForTest(y.Rack) is { } d && d.Slots.Any(s => s.Id == ItemIds.ShapedStave) && d.Hours.Max() > 3, "nach einem Tag noch feucht");
        y.Server.PassDaysForTest(4);
        y.Until(() => y.Server.DryForTest(y.Rack) is { } d && d.Slots.Any(s => s.Id == ItemIds.SeasonedStave && s.Data == 0 && GunWood.Kind(GunWood.Of(s)) == TreeKind.Maple), "nach fünf Tagen trocken, immer noch Ahorn");

        // Leim: Der Topf bleibt, der Eimer hat den Rest, eine zweite Ladung kommt dazu
        var fire = y.Feet.Offset(2, 0, -2);
        y.Server.SetBlocks((fire, BlockIds.Campfire));
        y.Until(() => y.Anna.World.GetBlock(fire) == BlockIds.Campfire, "Feuerstelle");
        y.Server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 20));
        y.Server.PutInContainerForTest(fire, ContainerRules.InputSlot, new ItemStack(ItemIds.CookingPot, 1));
        y.Server.PutInContainerForTest(fire, Casting.ContentFirst, new ItemStack(ItemIds.Hide, 2));
        y.Server.PutInContainerForTest(fire, Casting.ContentFirst + 1, Barrels.Bucket(BlockIds.Water, 5));
        y.Server.LightForTest(fire);
        void Boil(int glue) => Assert.Eventually(() => y.Server.ContainerSlotsForTest(fire)[ContainerRules.OutputSlot] == new ItemStack(ItemIds.HideGlue, glue), () =>
        {
            y.Pump();
            y.Server.SetFireTemperatureForTest(fire, 300);
            y.Server.SetProgressForTest(fire, 0.9999);
            Thread.Sleep(50);
        }, $"{glue} Leim");
        Boil(2 * Bowyer.GluePerHide);
        var slots = y.Server.ContainerSlotsForTest(fire);
        Assert.True(slots[ContainerRules.InputSlot].Id == ItemIds.CookingPot && slots[Casting.ContentFirst].IsEmpty && Barrels.LitersIn(slots[Casting.ContentFirst + 1]) == 3, "der Topf steht noch, zwei Liter sind weg");
        y.Server.PutInContainerForTest(fire, Casting.ContentFirst, new ItemStack(ItemIds.Hide, 1));
        Boil(3 * Bowyer.GluePerHide);
    });
}
