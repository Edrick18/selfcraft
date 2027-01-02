using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Stämme hinlegen und dort zerlegen, wo sie liegen: Blöcke, Formen, Regeln und das Hacken auf dem Server.</summary>
public static class LogWorkTests
{
    private static readonly ushort[] Logs = [.. Trees.All.Where(t => t.Placed != 0).Select(t => t.Log).Distinct()];

    /// <summary>Jedes Holz liegt in beiden Achsen, sonst wie sein aufrechter Stamm, und gehört überall zu ihm.</summary>
    [Test]
    public static void EveryWoodLiesDown()
    {
        Assert.Equal(LaidLogs.WoodCount, Logs.Length, "Hölzer mit gesetztem Stamm");
        Assert.True(LaidLogs.End <= 12350, "im eigenen Nummernbereich");
        foreach (ushort log in Logs)
        {
            ushort up = Trees.Placed(log);
            var stands = BlockRegistry.Get(up);
            Assert.Equal(up, LaidLogs.Laid(log, LaidLogs.Upright), $"{stands.Name}: aufrecht wie bisher");
            foreach (int axis in (int[])[LaidLogs.AlongX, LaidLogs.AlongZ])
            {
                ushort id = LaidLogs.Laid(log, axis);
                var def = BlockRegistry.Get(id);
                Assert.True(def.Id == id && LaidLogs.Is(id) && LaidLogs.Lies(id) && LaidLogs.AxisOf(id) == axis && LaidLogs.LogOf(id) == log, $"{def.Name}: Kennung {id}");
                Assert.True(def.Hardness == stands.Hardness && def.Material == stands.Material && def.Drop == log && def.Render == RenderKind.Opaque && def.Solid
                    && def.LightEmission == stands.LightEmission && BlockRegistry.IsOpaque(id), $"{def.Name}: wie der aufrechte Stamm");
                Assert.True(Trees.IsPlacedLog(id) && Trees.IsAnyLog(id) && !Trees.IsLog(id) && Trees.PlanksOf(id) == Trees.PlanksOf(log), $"{def.Name}: gesetzter Stamm seines Holzes");
                Assert.True(Selfcraft.Core.Help.Lexicon.ItemFor(id) == log && !ItemCatalog.Listed.Any(d => d.Id == id), $"{def.Name}: im Lexikon der Stamm");
                Assert.Equal(Blazes.BurnSeconds(up), Blazes.BurnSeconds(id), $"{def.Name}: brennt gleich lang");
                Assert.True(Chiseled.CanChisel(id) && Chiseled.Of(id) == id + 1 && Chiseled.MaterialOf((ushort)(id + 1)) == id && LaidLogs.Lies((ushort)(id + 1)), $"{def.Name}: lässt sich meißeln");
                // Jahresringe an den Enden, Rinde ringsum, ihre Maserung längs
                int end = axis == LaidLogs.AlongX ? 2 : 4;
                for (int f = 0; f < 6; f++)
                {
                    var (tile, turn) = LaidLogs.Face(id, f);
                    bool ring = f / 2 == end / 2;
                    Assert.Equal(ring ? stands.TileTop : stands.TileSide, tile, $"{def.Name}: Seite {f}");
                    if (!ring) Assert.Equal(axis == LaidLogs.AlongZ && f < 2 ? 0 : 1, turn, $"{def.Name}: Maserung der Seite {f}");
                }
                Assert.True(def.TileTop == stands.TileSide, $"{def.Name}: von oben sieht man Rinde (Karte und Ferne)");
            }
            for (int axis = 0; axis < 3; axis++)
            {
                ushort rest = LaidLogs.Worked(LaidLogs.Laid(log, axis));
                Assert.True(LaidLogs.IsWorked(rest) && LaidLogs.AxisOf(rest) == axis && LaidLogs.LogOf(rest) == log && LaidLogs.Whole(rest) == LaidLogs.Laid(log, axis), $"Rest von {log}, Achse {axis}");
                Assert.True(Chiseled.Is(rest) && !Chiseled.CanChisel(rest) && Trees.IsPlacedLog(rest) && BlockRegistry.Get(rest).Drop == BlockIds.Air, $"Rest von {log}: eigene Ausbeute");
            }
        }
        Assert.Equal(BlockRegistry.All.Count(d => d.Id != 0), BlockRegistry.All.Where(d => d.Id != 0).Select(d => d.Key).Distinct().Count(), "jeder Block hat seinen Schlüssel");
    }

    /// <summary>Der Stamm weicht beim Sägen unter dem Fadenkreuz weg: Wer durch seinen Platz schaut, bleibt an ihm, außer es steht etwas davor.</summary>
    [Test]
    public static void TheLogStaysAimedAtWhileItShrinks()
    {
        Vec3d eye = new(0.2, 1.6, 2), look = new Vec3d(0, -0.5, -1).Normalized();
        BlockPos log = new(0, 0, 0), ground = new(0, -1, -2), front = new(0, 0, 1);
        Assert.Equal(log, LogWork.Keep(eye, look, log, 5, new RayHit(ground, 0, 1, 0, 3.6))!.Value.Block, "der Boden dahinter zählt nicht");
        Assert.Equal(log, LogWork.Keep(eye, look, log, 5, null)!.Value.Block, "und nichts dahinter auch nicht");
        Assert.Equal(front, LogWork.Keep(eye, look, log, 5, new RayHit(front, 0, 0, 1, 0.5))!.Value.Block, "was davor steht, schon");
        Assert.True(LogWork.Keep(eye, look, log, 0.5, null) is null && LogWork.Keep(eye, new Vec3d(1, 0, 0), log, 5, null) is null, "nicht außer Reichweite und nicht beim Wegsehen");
    }

    /// <summary>Was ein Hieb oder Schnitt übrig lässt, ist an der Form zu zählen, und sie wird nur kleiner.</summary>
    [Test]
    public static void TheRestShowsHowMuchIsLeft()
    {
        foreach (int axis in (int[])[0, 1, 2])
        foreach (var (dx, dz) in ((double, double)[])[(1, 0.2), (-1, 0.2), (0.2, 1), (0.2, -1)])
        foreach (int share in (int[])[1, 3, 4])
        {
            byte[]? shape = null;
            for (int left = LaidLogs.Parts - share; left > 0; left -= share)
            {
                var now = LaidLogs.Next(shape, axis, left, share == 1, dx, dz);
                Assert.Equal(left, LaidLogs.Left(now), $"Achse {axis}, je {share}: {left} Zwölftel an der Form abzulesen");
                if (shape is not null)
                {
                    int grown = Enumerable.Range(0, Chiseled.Bytes).Sum(i => System.Numerics.BitOperations.PopCount((uint)(now[i] & ~shape[i])));
                    Assert.True(grown == 0 && Chiseled.Count(now) < Chiseled.Count(shape), $"Achse {axis}, je {share}, noch {left}: {grown} Würfel wären nachgewachsen");
                }
                // steht der Spieler inzwischen anderswo, geht es trotzdem dort weiter, wo schon etwas fehlt
                shape = now;
                Assert.Equal(left, LaidLogs.Left(LaidLogs.Next(shape, axis, left, share == 1, -dx, -dz)), "von der anderen Seite");
            }
        }
        Assert.Equal(LaidLogs.Parts, LaidLogs.Left(null), "ein ganzer Stamm");
    }

    /// <summary>Vier Scheite je Stamm, drei bei Kapok, Purpurherz und Ebenholz; besseres Werkzeug ist schneller; der Weg steht im Nachschlagewerk und bei den Fertigern.</summary>
    [Test]
    public static void FirewoodPerLog()
    {
        var axe = new ItemStack(ItemIds.StoneAxe, 1);
        foreach (ushort log in Logs)
        {
            int want = log is BlockIds.KapokLog or BlockIds.PurpleheartLog or BlockIds.EbonyLog ? 3 : 4, hits = 0, got = 0;
            var cut = LogWork.Of(axe, log);
            Assert.True(cut is { Sawn: false, Product: ItemIds.Firewood }, "das Beil spaltet");
            for (int left = LaidLogs.Parts; left > 0; hits++)
            {
                (left, var drops) = LogWork.Strike(cut!.Value, log, left);
                got += drops.Sum(d => d.Count);
                // wer jetzt aufhört und den Rest abbaut, bekommt zusammen genau dasselbe
                if (left > 0) Assert.Equal(want, got + LogWork.Rest(LaidLogs.Worked(Trees.Placed(log)), LaidLogs.Rest(LaidLogs.Upright, left, false, 0)).Sum(d => d.Count), $"{log}: Rest nach {hits + 1} Hieben");
            }
            Assert.True(hits == want && got == want, $"{BlockRegistry.Get(log).Name}: {got} Scheite in {hits} Hieben");
            Assert.True(CraftBook.For(ItemIds.Firewood).Any(r => r.Count == want && r.Recipe.Tool == ToolKind.Axe && r.Needs[0].Variants.Contains(log)), $"{BlockRegistry.Get(log).Name}: der Fertiger spaltet ihn auch");
            Assert.True(ItemCatalog.ProcessesUsing(log).Any(p => p.Output == ItemIds.Firewood && p.OutputCount == want && p.StationName == "Am Stamm" && p.Verb == "spalten"), "steht im Nachschlagewerk");
        }
        Assert.True(!Recipes.All.Any(r => r.Output.Id == ItemIds.Firewood && !r.Inputs.Contains(MoreWoods.ThinCypress) && !r.Inputs.Any(Selfcraft.Core.Content.RelicIds.IsStuff)) && Recipes.Get(91) is null,
            "nicht mehr im Raster, nur der dünne Zypressenstamm und altes Holz aus Wracks");
        Assert.True(LogWork.Of(new ItemStack(ItemIds.StoneKnife, 1), BlockIds.Log) is null && LogWork.Of(ItemStack.Empty, BlockIds.Log) is null, "nur mit dem Beil");

        double Log(ushort id) => LogWork.Pause(ItemRegistry.Tool(id)!) * LogWork.Firewood(BlockIds.Log);
        double stone = Log(ItemIds.StoneAxe), copper = Log(Metals.Tool(Metal.Copper, MetalTool.Axe)), iron = Log(Metals.Tool(Metal.Iron, MetalTool.Axe)), steel = Log(Metals.Tool(Metal.Steel, MetalTool.Axe));
        Assert.True(stone is > 2 and < 3 && copper < stone && iron < copper && steel < iron && steel < stone * 0.65, $"Sekunden je Stamm: Stein {stone:0.0}, Kupfer {copper:0.0}, Eisen {iron:0.0}, Stahl {steel:0.0}");
    }

    /// <summary>
    /// Wer mitten im Hacken aufhört, gewinnt und verliert nichts: Scheite und Rest sind zusammen immer genau ein Stamm. (Ein angefangener Stamm gab beim
    /// Abbauen einmal zusätzlich den ganzen Stamm zurück.)
    /// </summary>
    [Test]
    public static void StoppingHalfwayGivesNoMoreThanOneLog()
    {
        var begun = Enumerable.Range(LaidLogs.From, LaidLogs.End - LaidLogs.From).Concat(Enumerable.Range(LaidLogs.PlainFrom, LaidLogs.PlainEnd - LaidLogs.PlainFrom))
            .Select(i => (ushort)i).Where(LaidLogs.IsWorked).ToArray();
        Assert.Equal(3 * (LaidLogs.WoodCount + LaidLogs.BarkedCount + LaidLogs.PlainCount), begun.Length, "angefangene Stämme: jedes Holz in drei Richtungen, mit Rinde und geschält");
        foreach (ushort id in begun)
            Assert.True(BlockDrops.Roll(id, ItemRegistry.Tool(ItemIds.StoneAxe), new Random(1)).Count == 0, $"{id}: der Rest kommt aus der Form, nicht aus dem Block");

        using var g = new EstateTests.Game();
        g.Build([.. Enumerable.Range(-3, 7).SelectMany(x => Enumerable.Range(-3, 7).Select(z => (g.At.Offset(x, -1, z), BlockIds.Stone)))]);
        g.Stand(g.At);
        g.Hold(ItemIds.StoneAxe, 1);
        int Lying(ushort id) => g.Anna.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == id).Sum(e => e.Count) + g.Anna.Inventory.CountOf(id);
        int pause = (int)(LogWork.Pause(ItemRegistry.Tool(ItemIds.StoneAxe)!) * Selfcraft.Core.Server.GameServer.TicksPerSecond), total = 0;
        var at = g.At.Offset(0, 0, -2);
        foreach (ushort log in (ushort[])[BlockIds.WalnutLog, BlockIds.EbonyLog])
        foreach (ushort block in (ushort[])[Trees.Placed(log), LaidLogs.Laid(log, LaidLogs.AlongX)])
        for (int hits = 1; hits < LogWork.Firewood(log); hits++)
        {
            g.Server.SetBlocks([(at, block)]);
            Assert.True(g.Within(20, () => g.Block(at) == block), "der Stamm liegt da");
            for (int i = 0; i < hits; i++) { g.Anna.Work(at); g.Ticks(pause); }
            Assert.True(LaidLogs.IsWorked(g.Block(at)), $"nach {hits} Hieben steckt noch etwas darin");
            g.Anna.RequestBreak(at);
            total += LogWork.Firewood(log);
            Assert.True(g.Within(60, () => g.Block(at) == BlockIds.Air && Lying(ItemIds.Firewood) >= total), $"{BlockRegistry.Get(block).Name}, {hits} Hiebe: {Lying(ItemIds.Firewood)} von {total} Scheiten");
            g.Ticks(10);
            Assert.True(Lying(ItemIds.Firewood) == total && Lying(log) == 0, $"{BlockRegistry.Get(block).Name}, {hits} Hiebe: {Lying(ItemIds.Firewood)} statt {total} Scheite, {Lying(log)} Stämme zurück");
        }
    }

    /// <summary>Zwölf Bretter je Stamm mit jeder Säge, jedes Holz seine eigenen; auch hier geht nichts verloren. Im Raster gibt es keine Bretter aus Stämmen mehr.</summary>
    [Test]
    public static void BoardsPerLog()
    {
        var saw = new ItemStack(Boards.SawOf(Metal.Copper), 1);
        foreach (ushort log in Logs.Concat(LaidLogs.PeeledItems))
        {
            string name = ItemRegistry.Get(log).Name;
            ushort board = Boards.OfLog(log);
            foreach (ushort tool in (ushort[])[saw.Id, ItemIds.CrankSaw, ItemIds.Chainsaw])
                Assert.True(LogWork.Of(new ItemStack(tool, 1), log) is { Sawn: true, PerLog: Boards.PerLog } c && c.Product == board && board != 0, $"{name}: {ItemRegistry.Get(tool).Name} sägt Bretter");
            foreach (int axis in (int[])[0, 1, 2])
            {
                ushort worked = LaidLogs.Worked(LaidLogs.Laid(log, axis));
                byte[]? shape = null;
                int got = 0;
                for (int left = LaidLogs.Parts; left > 0;)
                {
                    (left, var drops) = LogWork.Strike(LogWork.Of(saw, log)!.Value, log, left);
                    Assert.True(drops.All(d => d.Id == board), $"{name}: nur eigene Bretter");
                    got += drops.Sum(d => d.Count);
                    if (left == 0) break;
                    shape = LaidLogs.Next(shape, axis, left, true, 1, 0.2);
                    Assert.True(LaidLogs.IsSawn(shape, axis) && LogWork.Rest(worked, shape).SequenceEqual([new ItemStack(board, Boards.PerLog - got)]), $"{name}, Achse {axis}: der Rest gibt die übrigen {Boards.PerLog - got} Bretter");
                }
                Assert.Equal(Boards.PerLog, got, $"{name}, Achse {axis}");

                // Ein gehackter Rest gibt nie Bretter her, sonst bräuchte man keine Säge
                var split = LogWork.Of(new ItemStack(ItemIds.StoneAxe, 1), log)!.Value;
                shape = null;
                for (int left = LaidLogs.Parts - split.Share; left > 0; left -= split.Share)
                {
                    shape = LaidLogs.Next(shape, axis, left, false, 1, 0.2);
                    Assert.True(!LaidLogs.IsSawn(shape, axis) && LogWork.Rest(worked, shape).SequenceEqual([new ItemStack(ItemIds.Firewood, left / split.Share)]), $"{name}, Achse {axis}, noch {left}: Scheite");
                }
            }
            // erst sägen, dann hacken: zusammen ein Stamm
            var (rest, first) = LogWork.Strike(LogWork.Of(saw, log)!.Value, log, LaidLogs.Parts);
            int parts = first.Sum(d => d.Count);
            var axe = LogWork.Of(new ItemStack(ItemIds.StoneAxe, 1), log)!.Value;
            while (rest > 0)
            {
                (rest, var drops) = LogWork.Strike(axe, log, rest);
                parts += drops.Sum(d => d.Id == ItemIds.Firewood ? d.Count * axe.Share : d.Count);
            }
            Assert.Equal(LaidLogs.Parts, parts, $"{name}: angesägt und dann gehackt");

            Assert.True(CraftBook.For(board).Any(r => r.Count == Boards.PerLog && r.Recipe.Tool == ToolKind.Saw && r.Needs[0].Variants.Contains(log)), $"{name}: der Fertiger sägt ihn auch");
            if (!LaidLogs.IsPeeled(log)) Assert.True(ItemCatalog.ProcessesUsing(log).Single(p => p.StationName == "Am Stamm" && p.Verb == "sägen") is var way && way.Output == board && way.OutputCount == Boards.PerLog, $"{name}: im Nachschlagewerk");
        }
        Assert.True(Recipes.Get(18) is null && !Recipes.All.Any(r => r.Inputs.Contains(Recipes.AnyLog) && (Trees.IsPlanks(r.Output.Id) || Boards.Is(r.Output.Id))), "nicht mehr im Raster");

        double Log(ushort id) => LogWork.Pause(ItemRegistry.Tool(id)!) * Boards.PerLog;
        double copper = Log(Boards.SawOf(Metal.Copper)), steel = Log(Boards.SawOf(Metal.Steel)), crank = Log(ItemIds.CrankSaw), chain = Log(ItemIds.Chainsaw);
        Assert.True(copper is > 3.5 and < 5 && steel < copper && crank < steel && chain < crank && chain > 1, $"Sekunden je Stamm: Kupfer {copper:0.0}, Stahl {steel:0.0}, Kurbel {crank:0.0}, Kette {chain:0.0}");
    }

    /// <summary>Schälen: jedes Holz, je Stamm einmal, Rinde geben nur Eiche und Akazie; der geschälte Stamm ist ein eigenes Ding und gibt sonst alles, was der andere gibt.</summary>
    [Test]
    public static void PeelingTheBark()
    {
        ItemStack knife = new(ItemIds.FlintKnife, 1);
        foreach (ushort log in Logs)
        {
            string name = ItemRegistry.Get(log).Name;
            bool bark = log is BlockIds.Log or BlockIds.AcaciaLog;
            foreach (int axis in (int[])[0, 1, 2])
            {
                ushort whole = LaidLogs.Laid(log, axis);
                Assert.True(LogWork.Peels(knife, whole, null), $"{name}, Achse {axis}: schälen");
                Assert.True(!LogWork.Peels(new ItemStack(ItemIds.StoneAxe, 1), whole, null) && !LogWork.Peels(ItemStack.Empty, whole, null), "nur mit dem Messer");
                Assert.Equal(bark, LaidLogs.HasBark(log), $"{name}: Rinde zum Gerben");
                ushort worked = LaidLogs.Worked(whole);
                foreach (double d in (double[])[-1, 1])
                {
                    byte[]? shape = null;
                    for (int stage = 1; ; stage++)
                    {
                        // unterwegs darf er auch von der anderen Seite weitermachen
                        var next = LaidLogs.NextPeel(shape, axis, stage % 2 == 0 ? -d : d, d);
                        if (next is null) { Assert.Equal(LaidLogs.PeelStrokes, stage, $"{name}, Achse {axis}: Züge"); break; }
                        Assert.True(LaidLogs.PeelStage(next) == stage && LaidLogs.Left(next) == LaidLogs.Parts && !LaidLogs.IsSawn(next, axis), $"{name}, Achse {axis}: Zug {stage}");
                        Assert.True(LogWork.Peels(knife, worked, next) && LogWork.Rest(worked, next).SequenceEqual([new ItemStack(log, 1)]), $"{name}: halb geschält ist er noch ein ganzer Stamm");
                        if (shape is not null) Assert.True(Enumerable.Range(0, Chiseled.Bytes).All(i => (next[i] & ~shape[i]) == 0) && Chiseled.Count(next) < Chiseled.Count(shape), "es wird immer weniger Rinde");
                        shape = next;
                    }
                }
                Assert.True(!LogWork.Peels(knife, worked, LaidLogs.Rest(axis, 9, false, 0)) && !LogWork.Peels(knife, worked, LaidLogs.Rest(axis, 11, true, 0)), $"{name}: angehackt oder angesägt nicht mehr");

                ushort item = LaidLogs.Peeled(log), bare = LaidLogs.Laid(item, axis), rest = LaidLogs.Worked(bare);
                var def = BlockRegistry.Get(bare);
                Assert.True(!LogWork.Peels(knife, bare, null) && !LogWork.Peels(knife, rest, null), $"{def.Name}: kein zweites Mal");
                Assert.True(LaidLogs.IsPeeled(bare) && LaidLogs.AxisOf(bare) == axis && LaidLogs.LogOf(bare) == log && LaidLogs.ItemOf(bare) == item && LaidLogs.Whole(rest) == bare && LaidLogs.IsWorked(rest) && !LaidLogs.IsWorked(bare), $"{def.Name}: Kennung {bare}");
                Assert.True(def.Drop == item && BlockRegistry.IsOpaque(bare) && Trees.IsPlacedLog(bare) && Trees.PlanksOf(bare) == Trees.PlanksOf(log) && !Chiseled.CanChisel(bare), $"{def.Name}: abgebaut kommt er geschält zurück, nie mit Rinde");
                Assert.True(Selfcraft.Core.Help.Lexicon.ItemFor(bare) == item && ItemCatalog.Listed.Any(d => d.Id == bare) == (bare == item), $"{def.Name}: eigene Seite im Lexikon");
                Assert.True(BlockDrops.Roll(rest, ItemRegistry.Tool(ItemIds.StoneAxe), new Random(1)).Count == 0, $"{def.Name}: sein Rest kommt aus der Form");
                Assert.True(LaidLogs.Inside(rest, 0) != LaidLogs.Inside(rest, 2) && Blazes.BurnSeconds(bare) == Blazes.BurnSeconds(whole), $"{def.Name}: Hirnholz und Mantel, brennt gleich lang");
            }
            ushort peeled = LaidLogs.Peeled(log);
            Assert.True(LogWork.Of(new ItemStack(ItemIds.StoneAxe, 1), peeled) == LogWork.Of(new ItemStack(ItemIds.StoneAxe, 1), log), $"{name}: geschält gleich viele Scheite");
            Assert.True(Recipes.Accepts(Recipes.AnyLog, peeled) && FireRules.FuelSeconds(peeled) == FireRules.FuelSeconds(log) && Heat.FuelTemperature(peeled) == Heat.FuelTemperature(log), $"{name}: geschält zählt er als Stamm");
            Assert.True(ItemCatalog.ProcessesUsing(log).Any(p => p.Output == (bark ? ItemIds.OakBark : peeled) && p.OutputCount == (bark ? Tanning.BarkPerLog : 1) && p.Verb == "schälen"), $"{name}: im Nachschlagewerk");
            Assert.True(ItemCatalog.ProcessesUsing(ItemIds.Chainsaw).Any(p => p.Verb == "sägen") && !ItemCatalog.ProcessesUsing(ItemIds.Chainsaw).Any(p => p.Verb == "spalten")
                && ItemCatalog.ProcessesUsing(Metals.Tool(Metal.Iron, MetalTool.Axe)).Any(p => p.Verb == "spalten") && ItemCatalog.ProcessesUsing(ItemIds.StoneKnife).Any(p => p.Verb == "schälen"), "auf der Seite jedes Werkzeugs");
            Assert.True(ItemCatalog.ProcessesUsing(peeled).Any(p => p.Output == ItemIds.Firewood) && ItemCatalog.Source(peeled).Contains("Messer"), $"{ItemRegistry.Get(peeled).Name}: Herkunft und Nutzen");
        }
        Assert.Equal(LaidLogs.WoodCount, LaidLogs.PeeledItems.Select(id => BlockRegistry.Get(id).TileSide).Distinct().Count(), "jedes Holz hat seine Farbe");
    }

    /// <summary>Sägen und Schälen im Spiel, auch der Wechsel des Werkzeugs mitten in der Arbeit.</summary>
    [Test]
    public static void SawingAndPeelingInTheWorld()
    {
        using var g = new EstateTests.Game();
        g.Build([.. Enumerable.Range(-3, 7).SelectMany(x => Enumerable.Range(-3, 7).Select(z => (g.At.Offset(x, -1, z), BlockIds.Stone)))]);
        g.Stand(g.At);
        int Lying(ushort id) => g.Anna.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == id).Sum(e => e.Count) + g.Anna.Inventory.CountOf(id);
        var at = g.At.Offset(0, 0, -2);
        void Work(int times, double pause)
        {
            for (int i = 0; i < times; i++) { g.Anna.Work(at); g.Ticks((int)System.Math.Ceiling(pause * Selfcraft.Core.Server.GameServer.TicksPerSecond)); }
        }
        void Put(ushort id)
        {
            g.Server.SetBlocks([(at, id)]);
            Assert.True(g.Within(20, () => g.Block(at) == id), "der Stamm liegt da");
        }

        // zwölf Bretter, ein Punkt Abnutzung
        ushort saw = Boards.SawOf(Metal.Copper), birch = Boards.OfLog(BlockIds.BirchLog), oak = Boards.OfLog(BlockIds.Log);
        double cut = LogWork.Pause(ItemRegistry.Tool(saw)!);
        Put(LaidLogs.Laid(BlockIds.BirchLog, LaidLogs.AlongX));
        g.Hold(saw, 1);
        Work(Boards.PerLog, cut);
        Assert.True(g.Within(30, () => g.Block(at) == BlockIds.Air && Lying(birch) == Boards.PerLog) && g.Anna.Inventory[0].Data == 1, $"{Lying(birch)} Bretter, Säge {g.Anna.Inventory[0].Data}");

        // schälen: sechs Züge, zwei Rinden, der Stamm liegt noch da
        Put(LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongZ));
        g.Hold(ItemIds.FlintKnife, 1);
        Work(LaidLogs.PeelStrokes - 1, LogWork.PeelPause);
        Assert.True(LaidLogs.PeelStage(g.Anna.World.ShapeAt(at)) == LaidLogs.PeelStrokes - 1 && Lying(ItemIds.OakBark) == 0 && g.Anna.Inventory[0].Data == 0, "ein Zug vor dem Ende: noch keine Rinde");
        Work(1, LogWork.PeelPause);
        ushort bare = LaidLogs.Laid(LaidLogs.Peeled(BlockIds.Log), LaidLogs.AlongZ);
        Assert.True(g.Within(20, () => g.Block(at) == bare && Lying(ItemIds.OakBark) == Tanning.BarkPerLog) && g.Anna.Inventory[0].Data == 1, $"{Lying(ItemIds.OakBark)} Rinde, {BlockRegistry.Get(g.Block(at)).Name}");
        Work(LaidLogs.PeelStrokes, LogWork.PeelPause);
        Assert.True(g.Block(at) == bare && Lying(ItemIds.OakBark) == Tanning.BarkPerLog, "ein zweites Mal gibt es nichts");

        // aufgehoben ist er ein geschälter Stamm, gesägt gibt er seine Bretter
        g.Hold(ItemIds.StoneAxe, 1);
        g.Anna.RequestBreak(at);
        Assert.True(g.Within(60, () => g.Block(at) == BlockIds.Air && Lying(LaidLogs.Peeled(BlockIds.Log)) == 1) && Lying(BlockIds.Log) == 0, $"geschält zurück: {BlockRegistry.Get(g.Block(at)).Name}, {Lying(LaidLogs.Peeled(BlockIds.Log))} geschält, {Lying(BlockIds.Log)} mit Rinde");
        Put(bare);
        g.Hold(saw, 1);
        Work(3, cut);
        Assert.True(LaidLogs.IsPeeled(g.Block(at)) && LaidLogs.Left(g.Anna.World.ShapeAt(at)) == 9, "drei Bretter ab, innen und außen hell");
        g.Anna.RequestBreak(at);
        Assert.True(g.Within(60, () => g.Block(at) == BlockIds.Air && Lying(oak) == Boards.PerLog), $"der Rest gibt den Rest: {Lying(oak)} Bretter");

        // halb geschält abgebaut: der ganze Stamm mit Rinde, sonst nichts; halb geschält gehackt: vier Scheite
        Put(BlockIds.LogPlaced);
        g.Hold(ItemIds.FlintKnife, 1);
        Work(3, LogWork.PeelPause);
        g.Hold(ItemIds.StoneAxe, 1);
        g.Anna.RequestBreak(at);
        Assert.True(g.Within(60, () => g.Block(at) == BlockIds.Air && Lying(BlockIds.Log) == 1) && Lying(ItemIds.OakBark) == Tanning.BarkPerLog, "halb geschält: der Stamm bleibt ganz");
        Put(BlockIds.LogPlaced);
        g.Hold(ItemIds.FlintKnife, 1);
        Work(2, LogWork.PeelPause);
        g.Hold(ItemIds.StoneAxe, 1);
        Work(LogWork.Firewood(BlockIds.Log), LogWork.Pause(ItemRegistry.Tool(ItemIds.StoneAxe)!));
        Assert.True(g.Within(30, () => g.Block(at) == BlockIds.Air && Lying(ItemIds.Firewood) == 4) && g.Anna.Inventory[0].Data == 1, $"angeschält und gehackt: {Lying(ItemIds.Firewood)} Scheite, Beil {g.Anna.Inventory[0].Data}");
    }

    private sealed class Space : IBlockAccess, IShapeAccess
    {
        public readonly Dictionary<(int, int, int), ushort> Blocks = [];
        public readonly Dictionary<BlockPos, byte[]> Shapes = [];
        public byte[]? ShapeAt(BlockPos p) => Shapes.GetValueOrDefault(p);
        public ushort GetBlock(int x, int y, int z) => Blocks.GetValueOrDefault((x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
    }

    /// <summary>
    /// Taste halten und stillstehen: Aus der Mitte wie vom Rand, von vorn, von der Seite und von oben bleibt der Stamm das Ziel, bis das letzte Brett oder
    /// Scheit ab ist, gleich wie er liegt. Gerechnet wird wie im Spiel, mit demselben Strahl.
    /// </summary>
    [Test]
    public static void HoldingStillFinishesTheLog()
    {
        BlockPos log = new(0, 0, 0);
        (string From, Vec3d Eye, Vec3d[] Aims)[] views =
        [
            ("von vorn", new(0.5, 1.6, 2.4), [new(0.5, 0.5, 1), new(0.03, 0.5, 1), new(0.97, 0.5, 1), new(0.5, 0.97, 1), new(0.5, 0.03, 1)]),
            ("von der Seite", new(2.4, 1.6, 0.5), [new(1, 0.5, 0.5), new(1, 0.5, 0.03), new(1, 0.5, 0.97)]),
            ("schräg", new(-1.2, 1.6, 2), [new(0.03, 0.5, 1), new(0.97, 0.9, 1), new(0.5, 1, 0.5)]),
            ("von oben", new(0.5, 2.7, 0.6), [new(0.5, 1, 0.5), new(0.03, 1, 0.5), new(0.97, 1, 0.5), new(0.5, 1, 0.03), new(0.5, 1, 0.97)]),
        ];
        int slipped = 0;
        foreach (ushort tool in (ushort[])[Boards.SawOf(Metal.Copper), ItemIds.StoneAxe])
            foreach (int axis in (int[])[LaidLogs.Upright, LaidLogs.AlongX, LaidLogs.AlongZ])
                foreach (var (from, eye, aims) in views)
                    foreach (var aim in aims)
                    {
                        string what = $"{ItemRegistry.Get(tool).Name}, Achse {axis}, {from} auf {aim}";
                        var w = new Space();
                        for (int x = -4; x <= 4; x++)
                            for (int z = -4; z <= 4; z++) w.Blocks[(x, -1, z)] = BlockIds.Stone;
                        ushort whole = LaidLogs.Laid(BlockIds.BirchLog, axis);
                        w.Blocks[(0, 0, 0)] = whole;
                        var cut = LogWork.Of(new ItemStack(tool, 1), BlockIds.BirchLog)!.Value;
                        var look = (aim - eye).Normalized();
                        int strokes = 0;
                        while (w.GetBlock(0, 0, 0) != BlockIds.Air)
                        {
                            var hit = VoxelRaycast.Cast(w, eye, look, 5, VoxelRaycast.IsSelectable);
                            if (strokes > 0)
                            {
                                if (hit?.Block != log) slipped++;
                                hit = LogWork.Keep(eye, look, log, 5, hit);
                            }
                            Assert.True(hit?.Block == log && LogWork.LogAt(w, log) == BlockIds.BirchLog, $"{what}: nach {strokes} Stück bleibt die Arbeit stehen");
                            var shape = w.ShapeAt(log);
                            int left = LogWork.Strike(cut, BlockIds.BirchLog, LaidLogs.Left(shape)).Left;
                            w.Blocks[(0, 0, 0)] = left == 0 ? BlockIds.Air : LaidLogs.Worked(whole);
                            if (left > 0) w.Shapes[log] = LaidLogs.Next(shape, axis, left, cut.Sawn, eye.X - 0.5, eye.Z - 0.5);
                            strokes++;
                        }
                        Assert.Equal(cut.PerLog, strokes, what);
                    }
        Assert.True(slipped > 20, $"ohne das Dranbleiben ginge der Blick oft daneben ({slipped})");
    }

    /// <summary>Kein stehender Baum, kein Holzhaus: Nur ein freier Stamm lässt sich zerlegen.</summary>
    [Test]
    public static void OnlyFreeLogsAreSplit()
    {
        var w = new Space();
        ushort At(params (int X, int Y, int Z, ushort Id)[] blocks)
        {
            w.Blocks.Clear();
            foreach (var b in blocks) w.Blocks[(b.X, b.Y, b.Z)] = b.Id;
            return LogWork.LogAt(w, new BlockPos(0, 0, 0));
        }
        ushort up = BlockIds.BirchLogPlaced, lying = LaidLogs.Laid(BlockIds.BirchLog, LaidLogs.AlongX), rest = LaidLogs.Worked(lying);
        Assert.Equal(BlockIds.BirchLog, At((0, 0, 0, up), (0, -1, 0, BlockIds.Stone)), "aufrecht und allein");
        Assert.Equal(BlockIds.BirchLog, At((0, 0, 0, lying), (1, 0, 0, lying), (0, -1, 0, lying)), "liegend, auch auf und neben anderen");
        Assert.Equal(BlockIds.BirchLog, At((0, 0, 0, rest), (0, -1, 0, up)), "ein angefangener Stamm");
        Assert.Equal(BlockIds.BirchLog, At((0, 0, 0, up), (1, 0, 0, rest)), "ein Rest daneben zählt nicht als Wand");
        Assert.Equal(BlockIds.BirchLog, At((0, 0, 0, up), (0, 1, 0, BlockIds.SnowLayer)), "Schnee darauf stört nicht");
        Assert.Equal(0, (int)At((0, 0, 0, up), (0, -1, 0, up)), "Pfosten aus zwei Stämmen");
        Assert.Equal(0, (int)At((0, 0, 0, up), (0, 0, 1, up)), "Wand aus Stämmen");
        Assert.Equal(0, (int)At((0, 0, 0, up), (0, 1, 0, BlockIds.Planks)), "er trägt etwas");
        Assert.Equal(0, (int)At((0, 0, 0, lying), (0, 1, 0, lying)), "ein anderer liegt darauf");
        Assert.Equal(0, (int)At((0, 0, 0, BlockIds.BirchLog)), "ein stehender Baum");
        Assert.Equal(0, (int)At((0, 0, 0, Chiseled.Of(lying))), "gemeißelt");
        Assert.Equal(0, (int)At((0, 0, 0, BlockIds.Planks)), "Bretter");
        foreach (bool mossy in (bool[])[false, true])
        {
            ushort fallen = BlockIds.FallenLogOf((int)TreeKind.Birch, true, mossy);
            Assert.True(At((0, 0, 0, fallen)) == BlockIds.BirchLog && LaidLogs.AxisOf(LogWork.Start(fallen)) == LaidLogs.AlongZ, "umgestürzter Stamm im Wald");
        }
    }

    /// <summary>Das Netz eines liegenden Stamms: Ringe an den Enden, sonst Rinde; ein angefangener zeigt innen frisches Holz.</summary>
    [Test]
    public static void LyingLogsAreDrawnLyingDown()
    {
        var world = new ChunkMap();
        var chunk = new Chunk(new ChunkPos(0, 4, 0), BlockIds.Air);
        world.PutChunk(chunk);
        var pos = new BlockPos(8, chunk.Pos.Y * WorldConstants.ChunkSize + 8, 8);
        var def = BlockRegistry.Get(BlockIds.Log);
        HashSet<int> Tiles(ushort id, byte[]? shape, int axis, int sign)
        {
            world.SetBlock(pos, id);
            world.SetShape(pos, shape);
            var mesh = ChunkMesher.Build(world, chunk.Pos).Opaque;
            var found = new HashSet<int>();
            for (int v = 0; v < mesh.Positions.Count / 3; v++)
                if (System.Math.Abs(mesh.Normals[3 * v + axis] - sign) < 0.01) found.Add(TileOf(mesh, v));
            return found;
        }
        foreach (int sign in (int[])[-1, 1])
        {
            Assert.True(Tiles(LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongX), null, 0, sign).SetEquals([def.TileTop]), "längs X: Ringe im Osten und Westen");
            Assert.True(Tiles(LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongX), null, 1, sign).SetEquals([def.TileSide]), "oben und unten Rinde");
            Assert.True(Tiles(LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongZ), null, 2, sign).SetEquals([def.TileTop]), "längs Z: Ringe im Norden und Süden");
        }
        ushort up = LaidLogs.Worked(BlockIds.LogPlaced);
        Assert.True(Tiles(up, LaidLogs.Rest(LaidLogs.Upright, 6, false, 0), 0, 1).SetEquals([LaidLogs.SplitTile(up)]), "gespalten: innen frisches Holz");
        Assert.True(Tiles(up, LaidLogs.Rest(LaidLogs.Upright, 6, false, 0), 0, -1).Contains(def.TileSide), "außen bleibt Rinde");
    }

    private static int TileOf(MeshData mesh, int v) => WallPanels.Plain((int)mesh.Layers[v]);

    /// <summary>Hinlegen und hacken im Spiel: ein Hieb je Scheit, eine Abnutzung je Stamm, der Rest bleibt liegen und geht beim Abbauen nicht verloren.</summary>
    [Test]
    public static void ChoppingInTheWorld()
    {
        using var g = new EstateTests.Game();
        var floor = new List<(BlockPos, ushort)>();
        for (int x = -3; x <= 3; x++)
        for (int z = -3; z <= 3; z++) floor.Add((g.At.Offset(x, -1, z), BlockIds.Stone));
        g.Build([.. floor]);
        g.Stand(g.At);
        int Lying(ushort id) => g.Anna.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == id).Sum(e => e.Count) + g.Anna.Inventory.CountOf(id);

        // Setzen: aufrecht, mit Umschalt längs zum Blick, an einer Wand von ihr weg
        BlockPos stands = g.At.Offset(2, 0, 0), lies = g.At.Offset(0, 0, -2), sticks = g.At.Offset(-2, 0, 1);
        void Place(BlockPos p, ushort log, int face, bool sneak, double yaw, ushort want, string what)
        {
            g.Hold(log, 5);
            g.Anna.SendMove(new Vec3d(g.At.X + 0.5, g.At.Y, g.At.Z + 0.5), (float)yaw, 0, sneak);
            g.Anna.RequestPlace(p, face);
            Assert.True(g.Within(100, () => g.Block(p) == want), $"{what}: {BlockRegistry.Get(g.Block(p)).Name}");
        }
        Place(stands, BlockIds.Log, 2, false, 0, BlockIds.LogPlaced, "auf dem Boden aufrecht");
        Place(lies, BlockIds.BirchLog, 2, true, 0, LaidLogs.Laid(BlockIds.BirchLog, LaidLogs.AlongZ), "mit Umschalt nach Norden längs Z");
        Place(sticks, BlockIds.KapokLog, 2, true, System.Math.PI / 2, LaidLogs.Laid(BlockIds.KapokLog, LaidLogs.AlongX), "mit Umschalt nach Westen längs X");
        g.Server.SetBlocks([(sticks, BlockIds.Air)]);
        Place(sticks, BlockIds.KapokLog, 0, false, 0, LaidLogs.Laid(BlockIds.KapokLog, LaidLogs.AlongX), "an einer Wand im Westen ragt er nach Osten");
        g.Stand(g.At);

        // Ohne Beil geschieht nichts
        g.Hold(ItemIds.WoodMallet, 1);
        g.Anna.Work(stands);
        g.Ticks(8);
        Assert.Equal(BlockIds.LogPlaced, g.Block(stands), "mit dem Klöpfel nicht");

        // Vier Hiebe, vier Scheite, eine Abnutzung
        g.Hold(ItemIds.StoneAxe, 1);
        int pause = (int)(LogWork.Pause(ItemRegistry.Tool(ItemIds.StoneAxe)!) * Selfcraft.Core.Server.GameServer.TicksPerSecond);
        void Blow(BlockPos p) { g.Anna.Work(p); g.Ticks(pause); }
        Blow(stands);
        Assert.True(g.Block(stands) == LaidLogs.Worked(BlockIds.LogPlaced) && LaidLogs.Left(g.Anna.World.ShapeAt(stands)) == 9, "ein Viertel ist ab");
        Assert.True(Lying(ItemIds.Firewood) == 1 && g.Anna.Inventory[0].Data == 1, $"ein Scheit, Beil {g.Anna.Inventory[0].Data} Punkt abgenutzt");
        g.Anna.Work(stands);
        g.Anna.Work(stands);
        g.Anna.Work(stands);
        g.Ticks(pause);
        Assert.Equal(6, LaidLogs.Left(g.Anna.World.ShapeAt(stands)), "drei Hiebe auf einmal zählen einmal");
        Blow(stands);
        Blow(stands);
        Assert.True(g.Within(20, () => g.Block(stands) == BlockIds.Air && Lying(ItemIds.Firewood) == 4) && g.Anna.Inventory[0].Data == 1, $"vier Scheite: {Lying(ItemIds.Firewood)}, Beil {g.Anna.Inventory[0].Data}");

        // Kapok gibt drei; angefangen und dann abgebaut kommt der Rest heraus
        Blow(sticks);
        Assert.Equal(8, LaidLogs.Left(g.Anna.World.ShapeAt(sticks)), "ein Drittel ist ab");
        g.Anna.RequestBreak(sticks);
        Assert.True(g.Within(40, () => g.Block(sticks) == BlockIds.Air && Lying(ItemIds.Firewood) == 7) && Lying(BlockIds.KapokLog) == 0, $"zusammen drei Scheite und kein Stamm zurück: {Lying(ItemIds.Firewood) - 4} Scheite, {Lying(BlockIds.KapokLog)} Stämme, {BlockRegistry.Get(g.Block(sticks)).Name}");

        // Ein ganzer liegender Stamm kommt als Stamm zurück
        g.Anna.RequestBreak(lies);
        Assert.True(g.Within(40, () => g.Block(lies) == BlockIds.Air && Lying(BlockIds.BirchLog) >= 1), "abgebaut wieder ein Stamm");
    }
}
