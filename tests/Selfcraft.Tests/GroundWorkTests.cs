using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Am Boden Liegendes mit dem Werkzeug bearbeiten: Klumpen zerschlagen, Fisch zerlegen, Brot schneiden, Haut schaben.</summary>
public static class GroundWorkTests
{
    private static ItemStack S(ushort id, int n = 1) => new(id, n);

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    /// <summary>Jeder Handgriff steht im Nachschlagewerk und im Rezeptbuch der Fertiger, aber nicht mehr im Raster.</summary>
    [Test]
    public static void EveryTaskIsDoneInTheWorldAndNotInTheGrid()
    {
        Assert.Equal(GroundWork.All.Count, GroundWork.All.Select(t => t.Recipe).Distinct().Count(), "jede Rezeptnummer einmal");
        foreach (var t in GroundWork.All)
        {
            string name = $"{Name(t.Input)} {t.Verb}";
            Assert.True(GroundPiles.IsGoods(t.Input), $"{name}: lässt sich hinlegen");
            Assert.True(Recipes.Get(t.Recipe) is null && !Recipes.All.Any(r => r.Output.Id == t.Output.Id && r.Inputs.Contains(t.Input)), $"{name}: nicht im Raster");
            Assert.True(CraftBook.For(t.Output.Id).Any(r => r.Recipe.Id == t.Recipe && r.Count == t.Output.Count && r.Recipe.Tool == t.Tool && r.Needs.Length == (t.Held == 0 ? 1 : 3) && r.Back == (t.Keeps ? t.Input : 0) && r.Needs.Any(n => n.Amount == 1 && n.Variants.Contains(t.Input))), $"{name}: der Fertiger kann es");
            if (t.Held != 0)
            {
                Assert.True(ItemCatalog.ProcessesUsing(t.Held).Any(p => p.Output == t.Output.Id && p.InputCount == t.HeldCount && p.Needs == t.Input && p.Extra == t.Added && p.ExtraCount == t.AddedCount && p.Verb == t.Verb), $"{name}: steht im Nachschlagewerk");
                Assert.True(GroundWork.Of(S(t.Held, t.HeldCount), S(t.Input)) == t && GroundWork.Of(S(t.Held, t.HeldCount - 1), S(t.Input)) is null && GroundWork.Of(ItemStack.Empty, S(t.Input)) is null, $"{name}: nur mit genug in der Hand");
                Assert.True(t.Strokes(null) > 1 && t.Pause(null) is >= 0.2 and <= 0.6, $"{name}: Tempo");
                continue;
            }
            ushort page = OreLumps.Is(t.Input) ? OreLumps.InGrade(t.Input, OreGrade.Medium) : CrystalOres.KindOf(t.Input) is { } c ? CrystalOres.Of(c.Kind, OreGrade.Medium) : t.Input;
            Assert.True(ItemCatalog.ProcessesUsing(page).Any(p => p.Output == t.Output.Id && p.Verb == t.Verb && p.StationName.EndsWith("Boden") && Recipes.Serves(S(p.Needs), t.Tool)), $"{name}: steht im Nachschlagewerk");
            foreach (var tool in ItemRegistry.All.Where(d => Recipes.Serves(S(d.Id), t.Tool)))
            {
                Assert.True(GroundWork.Of(S(tool.Id), S(t.Input)) == t, $"{name} mit {tool.Name}");
                double all = t.Strokes(tool.Tool!) * t.Pause(tool.Tool!);
                Assert.True(t.Strokes(tool.Tool!) >= 1 && t.Pause(tool.Tool!) is >= 0.2 and <= 0.6 && all <= Tanning.ScrapeSeconds + 0.01, $"{name} mit {tool.Name}: {all:0.0} s");
            }
            Assert.True(GroundWork.Of(ItemStack.Empty, S(t.Input)) is null && GroundWork.Of(S(ItemIds.FlintShovel), S(t.Input)) is null, $"{name}: nicht ohne das Werkzeug");
        }
        double Stack(ushort hammer) => GroundWork.For(ItemIds.ZincLump)!.Strokes(ItemRegistry.Tool(hammer)!) * GroundWork.For(ItemIds.ZincLump)!.Pause(ItemRegistry.Tool(hammer)!) * 64;
        double wood = Stack(ItemIds.WoodMallet), iron = Stack(Metals.Tool(Metal.Iron, MetalTool.Hammer));
        Assert.True(wood < 60 && iron < wood * 0.5, $"ein ganzer Stapel Klumpen: {wood:0} s mit dem Holzklöpfel, {iron:0} s mit Eisen");
        Assert.Equal(Tanning.ScrapeSeconds, GroundWork.For(ItemIds.SoakedHide)!.Strokes(ItemRegistry.Tool(ItemIds.FlintKnife)!) * GroundWork.For(ItemIds.SoakedHide)!.Pause(ItemRegistry.Tool(ItemIds.FlintKnife)!), "Schaben dauert so lange wie abgemacht");
    }

    /// <summary>Gemeint ist das Stück unter dem Fadenkreuz, sonst das nächste, an dem etwas zu tun ist.</summary>
    [Test]
    public static void TheCrosshairPicksThePiece()
    {
        ItemStack knife = S(ItemIds.FlintKnife), fish = S(Fishes.ItemOf(FishKind.Perch));
        ItemStack[] four = [fish, fish, fish, fish];
        Assert.True(GroundWork.Aim(four, knife, 0.2, 0.2) == 0 && GroundWork.Aim(four, knife, 0.8, 0.2) == 1 && GroundWork.Aim(four, knife, 0.2, 0.8) == 2 && GroundWork.Aim(four, knife, 0.9, 0.9) == 3, "die vier Viertel");
        ItemStack[] some = [S(ItemIds.RawFillet), ItemStack.Empty, fish, S(ItemIds.FishBones), new GroundWork.Progress(2, fish.Id, 1, 4).Pack()];
        Assert.Equal(2, GroundWork.Aim(some, knife, 0.9, 0.1), "weiter mit dem nächsten Fisch");
        Assert.Equal(-1, GroundWork.Aim(some, S(ItemIds.WoodMallet), 0.2, 0.8), "nichts für den Hammer");
        var read = GroundWork.Progress.Read(some)!.Value;
        Assert.True(read == new GroundWork.Progress(2, fish.Id, 1, 4) && read.Fits(some) && GroundWork.Progress.Read(four) is null, "der Stand reist hinter den vier Feldern mit");
        Assert.Equal(3, BlockInfo.OnGround(some)!.Value.State.Split(", ").Length, "er zählt beim Anschauen nicht als viertes Stück");
    }

    /// <summary>Am Stück selbst sieht man, wie weit es ist: Jeder Schlag ändert das Bild, nichts ragt weit heraus, und innen ist es nicht hohl.</summary>
    [Test]
    public static void ThePieceShowsHowFarItIs()
    {
        foreach (ushort item in (ushort[])[ItemIds.ZincLump, CrystalOres.Of(0, OreGrade.Rich), Fishes.ItemOf(FishKind.Pike), ItemIds.Loaf, ItemIds.SoakedHide, ItemIds.Linen])
        {
            var task = GroundWork.For(item)!;
            int need = task.Strokes(ItemRegistry.Tool(task.Tool == ToolKind.Hammer ? ItemIds.WoodMallet : ItemIds.FlintKnife)!);
            MeshData Draw(int done, int slot)
            {
                var m = new MeshData();
                var shown = Enumerable.Repeat(ItemStack.Empty, ContainerRules.GroundSlots).ToArray();
                shown[slot] = S(item);
                Models.EmitGoods(m, done == 0 ? shown : [.. shown, new GroundWork.Progress(slot, item, done, need).Pack()], 1, 0);
                return m;
            }
            for (int slot = 0; slot < ContainerRules.GroundSlots; slot++)
            {
                var before = Draw(0, slot);
                for (int done = 1; done < need; done++)
                {
                    var now = Draw(done, slot);
                    string what = $"{Name(item)}, Feld {slot}, {done} von {need}";
                    Assert.True(!now.Positions.SequenceEqual(before.Positions), $"{what}: anders als davor");
                    for (int i = 0; i < now.VertexCount; i++)
                    {
                        float x = now.Positions[i * 3], y = now.Positions[i * 3 + 1], z = now.Positions[i * 3 + 2];
                        Assert.True(x is > -0.1f and < 1.1f && z is > -0.1f and < 1.1f && y is > -0.01f and < 0.8f, $"{what}: Ecke bei {x:0.00} {y:0.00} {z:0.00}");
                    }
                    Assert.True(now.Indices.Count % 3 == 0 && now.Indices.All(i => i >= 0 && i < now.VertexCount), $"{what}: ganze Dreiecke");
                    if (task.Grip != GroundGrip.Scrape) Assert.True(Closed(now), $"{what}: die Schnitte sind geschlossen");
                    before = now;
                }
            }
        }
    }

    /// <summary>
    /// Ein geschlossener Körper hat aus jeder Richtung gleich viel Vorder- wie Rückseite: Die Summe aller Flächen mal ihrer Richtung ist null. Ein offener
    /// Schnitt fehlt darin; etwas Luft, weil die Schnittfläche die Hülle nimmt.
    /// </summary>
    private static bool Closed(MeshData m)
    {
        double x = 0, z = 0, all = 0;
        for (int t = 0; t < m.Indices.Count; t += 3)
        {
            (double X, double Y, double Z) P(int k) => (m.Positions[m.Indices[t + k] * 3], m.Positions[m.Indices[t + k] * 3 + 1], m.Positions[m.Indices[t + k] * 3 + 2]);
            var (a, b, c) = (P(0), P(1), P(2));
            var (u, v) = ((X: b.X - a.X, Y: b.Y - a.Y, Z: b.Z - a.Z), (X: c.X - a.X, Y: c.Y - a.Y, Z: c.Z - a.Z));
            double nx = u.Y * v.Z - u.Z * v.Y, ny = u.Z * v.X - u.X * v.Z, nz = u.X * v.Y - u.Y * v.X;
            x += nx;
            z += nz;
            all += System.Math.Sqrt(nx * nx + ny * ny + nz * nz);
        }
        return System.Math.Abs(x) < all * 0.03 && System.Math.Abs(z) < all * 0.03;
    }

    /// <summary>Im Spiel: hinlegen, Werkzeug, Schlag auf Schlag; das Ergebnis liegt da, jedes Stück nutzt das Werkzeug einmal ab.</summary>
    [Test]
    public static void WorkingInTheWorld()
    {
        using var g = new EstateTests.Game();
        g.Build([.. Enumerable.Range(-3, 7).SelectMany(x => Enumerable.Range(-3, 7).Select(z => (g.At.Offset(x, -1, z), x == 2 ? BlockIds.Dirt : BlockIds.Stone)))]);
        g.Stand(g.At);
        int Loose(ushort id) => g.Anna.Entities.Values.Where(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == id).Sum(e => e.Count) + g.Anna.Inventory.CountOf(id);
        ItemStack[] On(BlockPos p) => g.Server.ContainerSlotsForTest(p) ?? [];
        BlockPos Lay(int x, int z, params ItemStack[] items)
        {
            var at = g.At.Offset(x, 0, z);
            g.Server.SetBlocks([(at, BlockIds.GroundStorage)]);
            for (int i = 0; i < items.Length; i++) g.Server.PutInContainerForTest(at, i, items[i]);
            Assert.True(g.Within(60, () => g.Anna.Displays.TryGetValue(at, out var d) && d.Count(s => !s.IsEmpty) == items.Count(s => !s.IsEmpty)), $"{Name(items[0].Id)} liegt da");
            return at;
        }
        void Strike(BlockPos at, int slot, ushort item, int times)
        {
            var task = GroundWork.For(item)!;
            int pause = (int)System.Math.Ceiling(task.Pause(ItemRegistry.Tool(g.Anna.Inventory.SelectedStack)) * Selfcraft.Core.Server.GameServer.TicksPerSecond);
            for (int i = 0; i < times; i++)
            {
                g.Anna.Work(at, (byte)slot);
                g.Ticks(pause);
            }
        }

        // Fisch: vier Schnitte, dann liegen die Filets in seinem Feld und die Gräten daneben, so alt wie er
        ushort carp = Fishes.ItemOf(FishKind.Carp);
        var fish = new ItemStack(carp, 1, 50_000_000, FishItems.Huge);
        var table = Lay(0, -2, fish, S(ItemIds.Loaf));
        g.Hold(ItemIds.FlintKnife, 1);
        int cuts = GroundWork.For(carp)!.Strokes(ItemRegistry.Tool(ItemIds.FlintKnife)!);
        Strike(table, 0, carp, cuts - 1);
        Assert.True(On(table)[0].Id == carp && GroundWork.Progress.Read(g.Anna.Displays[table]) is { Slot: 0 } half && half.Done == cuts - 1 && half.Item == carp, "drei Schnitte: noch ganz, aber jeder sieht sie");
        Strike(table, 0, carp, 1);
        Assert.True(On(table)[0] == new ItemStack(ItemIds.RawFillet, FishItems.FilletsOf(fish), 50_000_000), $"Filets nach der Größe, mit seiner Frist: {On(table)[0]}");
        Assert.True(On(table).Count(s => s.Id == ItemIds.FishBones) == 1 && g.Anna.Inventory[0].Data == 1, "Gräten daneben, ein Punkt am Messer");

        // Brot im selben Block: Der Stand des Fischs zählt nicht mit
        int slices = GroundWork.For(ItemIds.Loaf)!.Strokes(ItemRegistry.Tool(ItemIds.FlintKnife)!);
        Strike(table, 1, ItemIds.Loaf, slices);
        Assert.True(On(table)[1] is { Id: ItemIds.BreadSlice, Count: Baking.SlicesPerLoaf } && g.Anna.Inventory[0].Data == 2, $"vier Scheiben am Platz des Laibs: {On(table)[1]}");
        Strike(table, 1, ItemIds.Loaf, 2);
        Assert.True(On(table)[1].Count == Baking.SlicesPerLoaf && g.Anna.Inventory[0].Data == 2, "an Scheiben gibt es nichts mehr zu schneiden");

        // Haut
        var hide = Lay(-2, -2, S(ItemIds.SoakedHide));
        Strike(hide, 0, ItemIds.SoakedHide, GroundWork.For(ItemIds.SoakedHide)!.Strokes(ItemRegistry.Tool(ItemIds.FlintKnife)!));
        Assert.Equal(S(ItemIds.ScrapedHide), On(hide)[0], "geschabt");

        // Käse: Das Leinen liegt da, der Quark ist in der Hand; vier gehen hinein, der fünfte bleibt. Dazu 2 Salz aus dem Gepäck, ohne sie zählt kein Zug
        var cloth = Lay(-1, -2, S(ItemIds.Linen));
        g.Hold(ItemIds.Quark, 5);
        int wrings = GroundWork.For(ItemIds.Linen)!.Strokes(null);
        g.Server.SetSlotForTest("Anna", 5, S(ItemIds.Salt, 1));
        Strike(cloth, 0, ItemIds.Linen, wrings);
        Assert.True(On(cloth)[0] == S(ItemIds.Linen) && On(cloth)[1].IsEmpty && g.Anna.Inventory.CountOf(ItemIds.Quark) == 5 && g.Anna.Inventory.CountOf(ItemIds.Salt) == 1, "mit einem Salz geschieht nichts");
        g.Server.SetSlotForTest("Anna", 5, S(ItemIds.Salt, 3));
        Strike(cloth, 0, ItemIds.Linen, wrings - 1);
        Assert.True(On(cloth)[0] == S(ItemIds.Linen) && g.Anna.Inventory[0].Count == 5, "vor dem letzten Zug ist noch nichts verbraucht");
        Strike(cloth, 0, ItemIds.Linen, 1);
        Assert.True(On(cloth)[1] == S(ItemIds.Linen) && g.Within(20, () => g.Anna.Inventory.CountOf(ItemIds.Salt) == 1), $"das Leinen liegt daneben, ein Salz übrig: {On(cloth)[1]}");
        Assert.True(On(cloth)[0] is { Id: ItemIds.CheeseYoung, Count: 4 } && g.Within(20, () => g.Anna.Inventory[0] is { Id: ItemIds.Quark, Count: 1 }), $"vier frische Käse, ein Quark übrig: {On(cloth)[0]}, {g.Anna.Inventory[0]}");

        // Klumpen: auf Erde nie, auf Stein springen die Brocken daneben, und der leere Platz verschwindet
        g.Hold(ItemIds.WoodMallet, 1);
        var soft = Lay(2, 0, S(ItemIds.ZincLump));
        Strike(soft, 0, ItemIds.ZincLump, 4);
        Assert.True(On(soft)[0] == S(ItemIds.ZincLump) && g.Anna.Inventory[0].Data == 0, "auf Erde gibt er nur nach");
        var hard = Lay(-1, 1, S(ItemIds.ZincLump), S(ItemIds.ZincLump));
        g.Anna.Work(hard, 0);
        g.Anna.Work(hard, 0);
        g.Anna.Work(hard, 0);
        g.Ticks(12);
        Assert.True(On(hard)[0].Id == ItemIds.ZincLump, "drei Schläge auf einmal zählen einmal");
        Strike(hard, 0, ItemIds.ZincLump, 1);
        Assert.True(g.Within(20, () => Loose(ItemIds.Sphalerite) == Minerals.LumpsPerBlock) && On(hard)[0] == S(ItemIds.ZincLump) && On(hard)[1].IsEmpty, $"{Loose(ItemIds.Sphalerite)} Brocken springen daneben");
        Strike(hard, 0, ItemIds.ZincLump, 2); // der zweite ist als Haufen in die Mitte gerückt
        Assert.True(g.Within(20, () => Loose(ItemIds.Sphalerite) == 2 * Minerals.LumpsPerBlock && g.Block(hard) == BlockIds.Air), "danach ist der Platz frei");
        Assert.Equal(2, g.Anna.Inventory[0].Data, "je Klumpen ein Punkt");

        // Zerbricht der Klöpfel mittendrin, bleibt der Rest liegen, wie er ist
        var last = Lay(-3, 1, S(ItemIds.ZincLump), S(ItemIds.ZincLump));
        g.Server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.WoodMallet, 1, ItemRegistry.Get(ItemIds.WoodMallet).Durability - 1));
        Assert.True(g.Within(60, () => g.Anna.Inventory[0].Data > 2), "ein Schlag noch");
        Strike(last, 0, ItemIds.ZincLump, 2);
        Assert.True(g.Within(20, () => g.Anna.Inventory[0].IsEmpty) && On(last)[0] == S(ItemIds.ZincLump) && On(last)[1].IsEmpty, "der Klöpfel zerbricht, der zweite Klumpen liegt noch da");
        Assert.True(GroundWork.OnFirmGround(g.Anna.World, hard) && !GroundWork.OnFirmGround(g.Anna.World, soft), "Stein ist hart, Erde nicht");

        // Vom Haufen kommt immer das oberste Stück dran, vom Turm der oberste Haufen (so hoch liegt Erz nur noch in älteren Welten)
        g.Hold(ItemIds.WoodMallet, 1);
        int before = Loose(ItemIds.Sphalerite), full = 64;
        var foot = Lay(-1, 3, S(ItemIds.ZincLump, full));
        g.Server.SetBlocks([(foot, (ushort)(GroundPiles.From + GroundPiles.Stages - 1)), (foot.Offset(0, 1, 0), BlockIds.GroundStorage)]);
        g.Server.PutInContainerForTest(foot, 0, S(ItemIds.ZincLump, full));
        g.Server.PutInContainerForTest(foot.Offset(0, 1, 0), 0, S(ItemIds.ZincLump, 2));
        Assert.True(g.Within(60, () => g.Anna.Displays.TryGetValue(foot.Offset(0, 1, 0), out var d) && d[0].Count == 2), "zwei Klumpen auf dem vollen Haufen");
        Strike(foot, 0, ItemIds.ZincLump, 1);
        Assert.True(GroundWork.Progress.Read(g.Anna.Displays[foot.Offset(0, 1, 0)]) is { Done: 1 } && GroundWork.Progress.Read(g.Anna.Displays[foot]) is null, "der Schlag trifft den obersten Haufen");
        Strike(foot, 0, ItemIds.ZincLump, 3);
        Assert.True(g.Within(20, () => g.Block(foot.Offset(0, 1, 0)) == BlockIds.Air && Loose(ItemIds.Sphalerite) == before + 2 * Minerals.LumpsPerBlock) && On(foot)[0].Count == full, "der obere ist weg, der untere noch ganz");
        Strike(foot, 0, ItemIds.ZincLump, 2);
        Assert.True(On(foot)[0] == S(ItemIds.ZincLump, full - 1), $"dann ist der untere dran: {On(foot)[0]}");

        // Käse auf einem Stapel Leinen: Das Tuch geht auf den Stapel zurück, der Käse fällt daneben
        var stack = Lay(-2, 3, S(ItemIds.Linen, 5));
        g.Hold(ItemIds.Quark, 4);
        g.Server.SetSlotForTest("Anna", 5, S(ItemIds.Salt, 2));
        Assert.True(g.Within(20, () => g.Anna.Inventory.CountOf(ItemIds.Salt) == 2), "Salz im Gepäck");
        Strike(stack, 0, ItemIds.Linen, wrings);
        Assert.True(g.Within(20, () => Loose(ItemIds.CheeseYoung) == 4) && On(stack)[0] == S(ItemIds.Linen, 5), $"fünf Tücher, vier Käse daneben: {On(stack)[0]}, {Loose(ItemIds.CheeseYoung)}");
    }

    /// <summary>Auf einem Haufen liegt nur das oberste Stück in Arbeit: Der Rest darunter bleibt, wie er ist, und nichts springt aus dem Block.</summary>
    [Test]
    public static void OnAHeapOnlyTheTopPieceIsWorkedOn()
    {
        foreach (var (item, count, size) in new[] { (ItemIds.ZincLump, 4, 0), (ItemIds.ZincLump, 37, 64), (ItemIds.Linen, 9, 18) }) // lose am Boden, geschüttet wie früher, gestapelt
        {
            MeshData Draw(params ItemStack[] items)
            {
                var m = new MeshData();
                Models.EmitGoods(m, items, 1, 0);
                return m;
            }
            ItemStack[] Heap(int n) => [S(item, n), ItemStack.Empty, ItemStack.Empty, ItemStack.Empty];
            var rest = Draw(Heap(count - 1));
            var now = Draw([.. Heap(count), new GroundWork.Progress(0, item, 1, 2).Pack()]);
            Assert.True(now.Positions.Take(rest.Positions.Count).SequenceEqual(rest.Positions) && now.VertexCount > rest.VertexCount, $"{Name(item)}: der Rest liegt da, darauf das Stück in Arbeit");
            float floor = Enumerable.Range(rest.VertexCount, now.VertexCount - rest.VertexCount).Min(i => now.Positions[i * 3 + 1]), top = now.Positions.Where((_, i) => i % 3 == 1).Max();
            Assert.True(floor > (size == 0 ? 0 : (count - 1f) / size) - 0.2f && top < 1.25f, $"{Name(item)}: es liegt oben auf, bei {floor:0.00} bis {top:0.00}");
        }
    }

    /// <summary>Waben über dem stehenden Eimer: drei geben einen Liter und ihr Wachs, die Sorte bleibt, und in Wasser oder Eis presst niemand.</summary>
    [Test]
    public static void CombsArePressedOverAPail()
    {
        ItemStack combs = Honey.With(S(ItemIds.Honeycomb, 7), Honey.Heath);
        Assert.True(CombPress.Can(combs, default, ice: false) && !CombPress.Can(S(ItemIds.Honeycomb, CombPress.Combs - 1), default, ice: false) && !CombPress.Can(combs, default, ice: true)
                    && !CombPress.Can(combs, S(ItemIds.WaterLiquid, 2), ice: false) && CombPress.Can(combs, S(ItemIds.HoneyLiquid, Barrels.BucketLiters - 1), ice: false)
                    && !CombPress.Can(combs, S(ItemIds.HoneyLiquid, Barrels.BucketLiters), ice: false), "leer oder Honig mit Platz, sonst nichts");
        Assert.True(CombPress.Processes().All(p => ItemCatalog.ProcessesUsing(ItemIds.Honeycomb).Any(q => q.Output == p.Output && q.Verb == "auspressen")), "im Nachschlagewerk");
        for (int done = 1; done < CombPress.Strokes; done++)
        {
            var boxes = Models.Shown(BlockIds.StandingBucket, [default, new GroundWork.Progress(0, ItemIds.Honeycomb, done, CombPress.Strokes).Pack()]);
            Assert.True(boxes.Count > 3 && boxes.All(b => b.Y1 <= 16 && b.Y0 >= 0), $"{done}. Druck: Waben und Honig zu sehen");
        }

        using var g = new EstateTests.Game();
        g.Build([.. Enumerable.Range(-2, 5).SelectMany(x => Enumerable.Range(-3, 5).Select(z => (g.At.Offset(x, -1, z), BlockIds.Stone))), (g.At.Offset(0, 0, -2), BlockIds.StandingBucket)]);
        g.Stand(g.At);
        var pail = g.At.Offset(0, 0, -2);
        g.Hold(ItemIds.Honeycomb, 1);
        g.Server.SetSlotForTest("Anna", 0, combs);
        Assert.True(g.Within(60, () => Assert.Placed(g.Anna.Inventory[0], combs)), "Heidewaben in der Hand");
        void Press(int times)
        {
            for (int i = 0; i < times; i++)
            {
                g.Anna.Work(pail, HandworkMsg.Block);
                g.Ticks((int)System.Math.Ceiling(CombPress.Pause * Selfcraft.Core.Server.GameServer.TicksPerSecond));
            }
        }
        ItemStack In() => g.Server.ContainerSlotsForTest(pail)![0];
        Press(CombPress.Strokes - 1);
        Assert.True(In().IsEmpty && g.Anna.Inventory[0].Count == 7 && g.Anna.Displays[pail].Length == 2, "noch läuft es nur, aber jeder sieht die Waben");
        Press(1);
        Assert.True(In() == Honey.With(S(ItemIds.HoneyLiquid, 1), Honey.Heath) && g.Within(20, () => g.Anna.Inventory[0].Count == 4 && g.Anna.Inventory.CountOf(ItemIds.Beeswax) == CombPress.Combs), $"ein Liter Heidehonig, drei Wachs: {In()}");
        Press(2 * CombPress.Strokes);
        Assert.True(In().Count == 2 && g.Within(20, () => g.Anna.Inventory.CountOf(ItemIds.Honeycomb) == 1 && g.Anna.Inventory.CountOf(ItemIds.Beeswax) == 2 * CombPress.Combs), "die letzte Wabe allein reicht nicht");
    }

    /// <summary>Kerzen kommen aus dem Kochtopf, nicht aus dem Raster.</summary>
    [Test]
    public static void CandlesAreMadeInThePot()
    {
        ushort candle = Lamps.ByKey("candle").First;
        Cooking.PotResult Pot(params ItemStack[] slots) => Cooking.Evaluate(slots);
        Assert.True(Pot(S(ItemIds.Beeswax, 3), S(ItemIds.FlaxFibers, 1)) is { Cooks: true, Meal: null } wax && wax.Product == S(candle), "drei Wachs und eine Faser");
        Assert.True(Pot(S(ItemIds.Tallow, 6), S(ItemIds.Tallow, 6), S(ItemIds.FlaxFibers, 6)) is { Cooks: true } full && full.Product == S(candle, 6), "zwölf Fett und sechs Fasern");
        Assert.True(!Pot(S(ItemIds.Beeswax, 3)).Cooks && !Pot(S(ItemIds.FlaxFibers, 1)).Cooks && !Pot(S(ItemIds.Beeswax, 2), S(ItemIds.FlaxFibers, 1)).Cooks && !Pot(S(ItemIds.Beeswax, 3), S(ItemIds.Tallow, 2), S(ItemIds.FlaxFibers, 1)).Cooks
                    && !Pot(S(ItemIds.Beeswax, 3), S(ItemIds.FlaxFibers, 1), S(ItemIds.Carrot, 1)).Cooks, "ohne Docht, ohne Wachs, mit zu wenig oder gemischt wird es nichts");
        Assert.True(Cooking.IsPotProduct(candle) && Cooking.IsIngredient(ItemIds.Beeswax) && Cooking.IsIngredient(ItemIds.Tallow) && Cooking.IsIngredient(ItemIds.FlaxFibers), "in den Topf hinein und neben ihm heraus");
        Assert.True(Recipes.Get(750) is null && Recipes.Get(751) is null && !Recipes.All.Any(r => r.Output.Id == candle), "nicht im Raster");
        Assert.True(ItemCatalog.ProcessesFor(candle).Count(p => p.Needs == ItemIds.CookingPot && p.Extra == ItemIds.FlaxFibers) == 2 && CraftBook.For(candle).Length == 2, "im Nachschlagewerk und im Fertiger");
    }

    /// <summary>Der Lehmbackofen wird am Boden geformt: Die Vorlage hat ein Loch vorn, trägt sich selbst und ist oben zu.</summary>
    [Test]
    public static void TheClayOvenIsShapedFromFireClay()
    {
        var oven = Workpieces.Making(BlockIds.ClayOven).Single();
        Assert.True(oven.Kind == WorkKind.FireClay && oven.Cost == 70 && Workpieces.Get(oven.Id) == oven && Workpieces.All.Count(r => r.Id == oven.Id) == 1, $"aus {oven.Cost} Feuerton");
        Assert.True(Recipes.Get(153) is null && !Recipes.All.Any(r => r.Output.Id == BlockIds.ClayOven), "nicht im Raster");
        Assert.True(!oven.At(7, 14, 2) && !oven.At(8, 13, 2) && oven.At(7, 1, 2) && !oven.At(7, 7, 3) && oven.At(7, 7, 0) && oven.At(5, 7, 13) && !oven.At(7, 3, 13), "vorn offen, innen hohl, Boden und Kuppel zu bis auf den Kamin");
        for (int l = 1; l < oven.Layers; l++)
            Assert.True(Enumerable.Range(0, 256).Any(i => oven.At(i % 16, i / 16, l) && oven.At(i % 16, i / 16, l - 1)), $"Schicht {l} liegt auf der darunter");
    }
}
