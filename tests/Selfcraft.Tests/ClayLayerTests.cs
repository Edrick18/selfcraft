using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Ton formen Schicht für Schicht wie in Vintage Story: Gearbeitet wird nur in der markierten Schicht und gesetzt nur im Rechteck um ihre Vorlage.
/// Dazu „von selbst“: Jede Vorlage wird fertig, kostet so viel wie von Hand und geht nicht schneller.
/// </summary>
public static class ClayLayerTests
{
    private const int N = Workpieces.Size;

    /// <summary>Wer die rechte Taste von Hand hält, setzt alle so viele Sekunden einen Strich (PlayerController.PlaceRepeat).</summary>
    private const double HandSeconds = 0.22;

    private static readonly WorkRecipe[] Forms = [.. Workpieces.All.Where(r => Workpieces.IsClay(r.Kind))];

    private static Workpiece Fresh(WorkRecipe r)
    {
        var w = new Workpiece { Kind = r.Kind };
        w.Begin(r);
        return w;
    }

    private static IEnumerable<(int X, int Y)> Field => Enumerable.Range(0, N * N).Select(i => (i % N, i / N));

    /// <summary>Alles, was in der aktuellen Schicht fehlt oder zu viel ist, Würfel für Würfel richten.</summary>
    private static WorkResult Fix(Workpiece w)
    {
        int layer = w.CurrentLayer();
        var result = WorkResult.Nothing;
        foreach (var (x, y) in Field)
            if (w.At(x, y, layer) != w.Template!.At(x, y, layer)) result = w.Apply(w.Template.At(x, y, layer), x, y, layer, 1);
        return result;
    }

    [Test]
    public static void OnlyTheMarkedLayerCanBeWorked()
    {
        Assert.True(Forms.Length > 20, $"{Forms.Length} Vorlagen aus Ton");
        foreach (var r in Forms)
        {
            var w = Fresh(r);
            for (int layer = 0; layer < r.Layers; layer++)
            {
                Assert.Equal(layer, w.CurrentLayer(), $"{r.Name}: markierte Schicht");
                string before = Convert.ToHexString(w.Pack());
                for (int other = -1; other <= r.Layers; other++)
                {
                    if (other == layer) continue;
                    foreach (var (x, y) in Field)
                        Assert.True(w.Apply(true, x, y, other, 3) == WorkResult.Nothing && w.Apply(false, x, y, other, 3) == WorkResult.Nothing && w.CountToSet(x, y, other, 3) == 0,
                            $"{r.Name}: Schicht {other} ist zu, gearbeitet wird in {layer}");
                    Assert.True(w.CopyLayerBelow(other) == WorkResult.Nothing && w.CountToCopy(other) == 0, $"{r.Name}: auch übernehmen geht nur in Schicht {layer}, nicht in {other}");
                }
                Assert.Equal(before, Convert.ToHexString(w.Pack()), $"{r.Name}: kein Würfel hat sich bewegt");
                Fix(w);
            }
            Assert.True(w.Matches(), $"{r.Name}: Schicht für Schicht fertig");
        }
    }

    [Test]
    public static void ClayStaysInTheRectangleOfTheLayer()
    {
        foreach (var r in Forms)
        {
            var w = Fresh(r);
            for (int layer = 0; layer < r.Layers; layer++)
            {
                var cells = Field.Where(c => r.At(c.X, c.Y, layer)).ToList();
                var area = r.Area(layer);
                Assert.Equal(new CellArea(cells.Min(c => c.X), cells.Min(c => c.Y), cells.Max(c => c.X), cells.Max(c => c.Y)), area, $"{r.Name}: Rechteck um Schicht {layer}");
                // Jeder Pinsel überall: Außerhalb des Rechtecks bleibt es leer, und gezählt wird genau, was gesetzt wird
                for (int brush = 1; brush <= Workpieces.MaxBrush; brush++)
                    foreach (var (x, y) in Field)
                    {
                        var trial = Workpiece.Unpack(w.Kind, r.Id, w.Pack());
                        int count = trial.CountToSet(x, y, layer, brush), before = trial.FilledCount;
                        trial.Apply(true, x, y, layer, brush);
                        Assert.Equal(count, trial.FilledCount - before, $"{r.Name}: Pinsel {brush} bei {x}/{y}");
                        Assert.True(Field.All(c => area.Has(c.X, c.Y) || !trial.At(c.X, c.Y, layer)), $"{r.Name}: Pinsel {brush} bei {x}/{y} setzt neben das Rechteck");
                    }
                Fix(w);
            }
        }
    }

    [Test]
    public static void CopyingFillsTheLayerButNotBesideIt()
    {
        int same = 0, cut = 0;
        foreach (var r in Forms)
        {
            var w = Fresh(r);
            for (int layer = 0; layer < r.Layers; layer++)
            {
                if (layer > 0)
                {
                    var area = r.Area(layer);
                    bool alike = Field.All(c => r.At(c.X, c.Y, layer) == r.At(c.X, c.Y, layer - 1));
                    for (int count; (count = w.CountToCopy(layer)) > 0;)
                    {
                        int before = w.FilledCount;
                        var result = w.CopyLayerBelow(layer);
                        Assert.True(count <= Workpiece.CopiesPerClick && result != WorkResult.Nothing && w.FilledCount - before == count, $"{r.Name}: Schicht {layer}, ein Klick setzt {count} Würfel");
                    }
                    Assert.Equal(WorkResult.Nothing, w.CopyLayerBelow(layer), $"{r.Name}: Schicht {layer}, nichts mehr zu übernehmen");
                    Assert.True(w.CurrentLayer() > layer || Field.All(c => w.At(c.X, c.Y, layer) == (w.At(c.X, c.Y, layer - 1) && area.Has(c.X, c.Y))), $"{r.Name}: Schicht {layer} ist genau die darunter, soweit sie ins Rechteck passt");
                    if (alike) Assert.True(w.CurrentLayer() > layer || w.Matches(), $"{r.Name}: Schicht {layer} gleicht der darunter und stimmt sofort");
                    if (alike) same++;
                    if (Field.Any(c => w.At(c.X, c.Y, layer - 1) && !area.Has(c.X, c.Y))) cut++;
                }
                if (w.CurrentLayer() == layer) Fix(w);
            }
            Assert.True(w.Matches(), $"{r.Name}: fertig");
        }
        Assert.True(same > 0 && cut > 0, $"{same} gleiche Schichten, {cut} mit einem schmaleren Rechteck als die darunter");
    }

    /// <summary>Ein angefangenes Stück von früher, als man in jeder Schicht setzen konnte: überall Falsches, auch weit oben und neben der Form. Es wird trotzdem fertig.</summary>
    private static Workpiece Messy(WorkRecipe r, int seed)
    {
        var rnd = new Random(seed);
        var w = Fresh(r);
        for (int i = 0; i < w.Cells.Length; i++) w.Cells[i] = rnd.Next(3) == 0;
        return w;
    }

    [Test]
    public static void OldPiecesWithClayHigherUpCanBeFinished()
    {
        foreach (var r in Forms)
        {
            var w = Messy(r, r.Id);
            var result = WorkResult.Nothing;
            for (int i = 0; i < r.Layers && !w.Matches(); i++) result = Fix(w);
            Assert.Equal(WorkResult.Done, result, $"{r.Name}: von Hand");

            w = Messy(r, r.Id + 7);
            int left = w.Wrong();
            while (AutoWork.NextStroke(w) is { } s)
            {
                result = w.Apply(s.Add, s.X, s.Y, s.Layer, s.Brush);
                Assert.True(result is WorkResult.Changed or WorkResult.Done && w.Wrong() < left, $"{r.Name}: {s} bringt nichts ({left} falsch)");
                left = w.Wrong();
            }
            Assert.True(result == WorkResult.Done && left == 0, $"{r.Name}: von selbst");
        }
    }

    [Test]
    public static void TheGazeMeansACubeOfTheMarkedLayer()
    {
        // Von Hand mit einem Blick je Würfel: Wohin man auf die schimmernde Stelle schaut, dorthin kommt der Ton, von jeder Seite und auf jeder Höhe
        Vec3d[] eyes = [new(0.5, 1.62, 2.2), new(-1.3, 1.62, 0.2), new(0.4, 2.4, 0.6), new(2.1, 0.9, -0.8)];
        foreach (var r in Forms)
        foreach (var point in eyes)
        {
            var eye = point with { Y = System.Math.Max(point.Y, (r.Layers + 2.0) / N) }; // aus gleicher Höhe sähe man nur den vordersten Würfel der Schicht
            var w = Fresh(r);
            for (int guard = 0; !w.Matches() && guard < N * N * r.Layers; guard++)
            {
                int layer = w.CurrentLayer();
                var (x, y) = Field.First(c => r.At(c.X, c.Y, layer) && !w.At(c.X, c.Y, layer));
                var at = Workpieces.Aim(w, eye, new Vec3d((x + 0.5) / N, (layer + 1.0) / N, (y + 0.5) / N) - eye);
                Assert.True(at is { } a && a.X == x && a.Y == y && a.Layer == layer, $"{r.Name}: Blick auf {x}/{y} in Schicht {layer} meint {at}");
                Assert.True(w.Apply(true, at!.Value.X, at.Value.Y, at.Value.Layer, 1) is WorkResult.Changed or WorkResult.Done, $"{r.Name}: gesetzt");
            }
            Assert.True(w.Matches(), $"{r.Name}: fertig");
        }

        // Irgendwohin geschaut: Es ist immer die markierte Schicht, und wer den Würfel vor sich sieht, bekommt keinen anderen
        var pot = Workpieces.Making(ItemIds.RawCookingPot).Single(r => r.Output.Count == 1);
        var half = Fresh(pot);
        for (int l = 0; l < 3; l++) Fix(half);
        var rnd = new Random(5);
        int side = 0, floor = 0, seen = 0;
        for (int i = 0; i < 4000; i++)
        {
            var eye = eyes[i % eyes.Length];
            var dir = new Vec3d(rnd.NextDouble(), rnd.NextDouble() * 0.6, rnd.NextDouble()) - eye;
            var hit = Workpieces.Pick(half, eye, dir);
            var at = Workpieces.Aim(half, eye, dir);
            if (hit is not null) Assert.True(at is { Layer: 3 }, $"Blick auf {hit} meint {at}");
            if (hit is { Layer: < 3 and >= 0, Ny: 0 } && at is not null) side++;
            if (hit is { Floor: true } && at is not null) floor++;
            if (at is { } a && pot.At(a.X, a.Y, 3)) seen++;
        }
        Assert.True(side > 100 && floor > 100 && seen > 500, $"an der Wand {side}, am Boden {floor}, auf der Vorlage {seen}");

        // Außen an die Wand unter der Schicht geschaut: gemeint ist der Würfel darüber
        var low = Workpieces.Aim(half, new Vec3d(7.5 / N, 1.5 / N, 1.5), new Vec3d(0, 0, -1));
        Assert.True(low is { Layer: 3, X: 7 } && pot.At(7, low.Value.Y, 3), $"an der Wand entlang nach oben ({low})");
        // Ein Würfel, der in einem alten Stück schon höher liegt, steht nicht im Weg
        half.Cells[Workpieces.Index(3, 7, 4)] = true;
        var through = Workpieces.Aim(half, new Vec3d(3.5 / N, 1.6, 7.5 / N), new Vec3d(0, -1, 0));
        Assert.True(through is { X: 3, Y: 7, Layer: 3 }, $"durch die höhere Schicht hindurch ({through})");
        // Klopfen zielt wie bisher auf den getroffenen Würfel
        var stone = new Workpiece { Kind = WorkKind.Knapping };
        stone.Begin(Workpieces.For(WorkKind.Knapping).First());
        Assert.Equal(Workpieces.Pick(stone, eyes[0], new Vec3d(0.5, 0, 0.5) - eyes[0]), Workpieces.Aim(stone, eyes[0], new Vec3d(0.5, 0, 0.5) - eyes[0]), "Stein");
    }

    [Test]
    public static void ByItselfEveryFormIsDoneForTheSameClayAndNotFaster()
    {
        foreach (var r in Forms)
        {
            var w = Fresh(r);
            int strokes = 0, bought = 0, stock = 0;
            var last = WorkResult.Nothing;
            while (AutoWork.NextStroke(w) is { } s)
            {
                int need = w.CountToSet(s.X, s.Y, s.Layer, s.Brush), before = w.FilledCount;
                while (stock < need) (stock, bought) = (stock + Workpieces.VoxelsPerClay, bought + 1);
                last = w.Apply(s.Add, s.X, s.Y, s.Layer, s.Brush, stock);
                stock -= w.FilledCount - before;
                Assert.True(s.Add && w.FilledCount - before == need && Field.All(c => !w.At(c.X, c.Y, s.Layer) || r.At(c.X, c.Y, s.Layer)), $"{r.Name}: {s} setzt nur, was fehlt");
                strokes++;
            }
            Assert.True(last == WorkResult.Done && AutoWork.NextStroke(w) is null, $"{r.Name}: {last}");
            Assert.Equal(r.Cost, bought, $"{r.Name}: Klumpen");

            // Die geübte Hand: jeder Strich mit dem passenden Pinsel, gleiche Schichten auf einmal übernommen, ohne eine Pause zum Zielen
            var hand = Fresh(r);
            int clicks = 0;
            for (; !hand.Matches(); clicks++)
            {
                int l = hand.CurrentLayer();
                var next = AutoWork.NextStroke(hand);
                if (l > 0 && Field.All(c => r.At(c.X, c.Y, l) == r.At(c.X, c.Y, l - 1))
                    && (next is not { } p || hand.CountToCopy(l) >= hand.CountToSet(p.X, p.Y, p.Layer, p.Brush))) hand.CopyLayerBelow(l);
                else if (next is { } s) hand.Apply(true, s.X, s.Y, s.Layer, s.Brush);
            }
            double alone = strokes * AutoWork.ClaySeconds, byHand = clicks * HandSeconds;
            Console.WriteLine($"    {r.Name}: {r.CellCount} Würfel, {r.Cost} Klumpen; von selbst {strokes} Striche in {alone:0.0} s, von Hand mindestens {clicks} in {byHand:0.0} s");
            Assert.True(alone > 1.2 * byHand, $"{r.Name}: von selbst {alone:0.0} s, von Hand {byHand:0.0} s");
        }
        Assert.True(AutoWork.NextStroke(new Workpiece { Kind = WorkKind.Clay }) is null, "ohne Vorlage geschieht nichts");
        var stone = new Workpiece { Kind = WorkKind.Knapping };
        stone.Begin(Workpieces.For(WorkKind.Knapping).First());
        Assert.True(AutoWork.NextStroke(stone) is null, "Stein wird geklopft, nicht geformt");
    }

    [Test]
    public static void TheServerKeepsToTheLayerAndFormsByItself()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var chats = new List<string>();
            void Pump() => a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            BlockPos ground = feet.Offset(1, -1, 0), spot = feet.Offset(1, 0, 0);
            server.SetBlocks((ground, BlockIds.Granite), (spot, BlockIds.Air));
            server.ClearInventoryForTest("Anna");
            void Hold(int balls)
            {
                server.SetSlotForTest("Anna", 0, balls > 0 ? new ItemStack(ItemIds.RedClayBall, balls) : ItemStack.Empty);
                a.SelectSlot(0);
                Assert.Eventually(() => a.World.GetBlock(ground) == BlockIds.Granite && a.Inventory.CountOf(ItemIds.RedClayBall) == balls, Pump, $"{balls} Klumpen in der Hand");
            }
            Workpiece? Piece() => a.Workpieces.GetValueOrDefault(spot);
            var lamp = Workpieces.Making(ItemIds.RawOilLamp).Single(r => r.Output.Count == 1); // ihr Boden hat freie Ecken im Rechteck
            Hold(lamp.Cost - 1);
            a.UseBlock(ground);
            Assert.Eventually(() => Piece() is { Kind: WorkKind.RedClay }, Pump, "roter Ton liegt am Boden");
            a.WorkAction(spot, WorkActionKind.Auto);
            a.WorkAction(spot, WorkActionKind.Select, lamp.Id);
            Assert.Eventually(() => Piece()?.Recipe == lamp.Id, Pump, "Öllampe gewählt");
            Thread.Sleep(100);
            Pump();
            Assert.Equal(0, Piece()!.FilledCount, "ohne Vorlage geschah nichts");

            // ---- Eine andere Schicht und neben dem Rechteck: nichts gesetzt, kein Klumpen genommen; die unterste nimmt an
            a.WorkAction(spot, WorkActionKind.Add, 7, 7, 1, 3);
            a.WorkAction(spot, WorkActionKind.Add, 0, 0, 0, 1);
            a.WorkAction(spot, WorkActionKind.CopyLayer, c: 1);
            a.WorkAction(spot, WorkActionKind.CopyLayer, c: 0);
            Assert.Eventually(() => chats.Any(c => c.Contains("noch keine Schicht")), Pump, "übernehmen in der untersten: Er sagt, warum nicht");
            Assert.True(server.WorkpieceAt(spot) is { FilledCount: 0, ClayVoxels: 0 } && a.Inventory.CountOf(ItemIds.RedClayBall) == lamp.Cost - 1, "nichts gesetzt, kein Ton genommen");
            var (cx, cy) = Field.First(c => lamp.Area(0).Has(c.X, c.Y) && !lamp.At(c.X, c.Y, 0));
            a.WorkAction(spot, WorkActionKind.Add, cx, cy, 0, 1); // in der Ecke des Rechtecks: falsch, das nimmt „von selbst“ zuerst wieder weg
            Assert.Eventually(() => Piece()!.At(cx, cy, 0) && a.Inventory.CountOf(ItemIds.RedClayBall) == lamp.Cost - 2, Pump, "in der markierten Schicht geht es");

            // ---- Von selbst: viele Klicks auf einmal bringen nur einen Strich, gehalten geht es voran, bis der Ton aus ist
            for (int i = 0; i < 60; i++) a.WorkAction(spot, WorkActionKind.Auto);
            Assert.Eventually(() => !Piece()!.At(cx, cy, 0), Pump, "das Falsche ist weg");
            Thread.Sleep(200);
            Pump();
            Assert.True(Piece()!.FilledCount <= 18, $"sechzig Klicks auf einmal: {Piece()!.FilledCount} Würfel");
            void Until(Func<bool> done, int ms, string what)
            {
                var beat = System.Diagnostics.Stopwatch.StartNew();
                Assert.Eventually(done, () =>
                {
                    Pump();
                    if (beat.ElapsedMilliseconds < 100) return;
                    beat.Restart();
                    a.WorkAction(spot, WorkActionKind.Auto);
                }, what, ms);
            }
            int have = (lamp.Cost - 1) * Workpieces.VoxelsPerClay;
            int left = have - Piece()!.FilledCount; // mehr setzt er nicht, bis der Ton aus ist
            chats.Clear();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Until(() => chats.Any(c => c.Contains("mehr in der Hand")), 90000, "er sagt, dass der Ton aus ist");
            Assert.True(Piece()!.FilledCount == have && a.Inventory.CountOf(ItemIds.RedClayBall) == 0 && Piece()!.Wrong() == lamp.CellCount - have, $"jeder bezahlte Würfel sitzt richtig ({Piece()!.FilledCount} von {have})");
            Assert.True(watch.Elapsed.TotalSeconds > left / 9.0 * AutoWork.ClaySeconds, $"nicht zu schnell ({watch.Elapsed.TotalSeconds:0.0} s)");
            var more = System.Diagnostics.Stopwatch.StartNew();
            Until(() => more.ElapsedMilliseconds > 2500, 5000, "weiter gehalten");
            Assert.Equal(1, chats.Count(c => c.Contains("mehr in der Hand")), "und zwar einmal, nicht bei jedem Schlag");
            Hold(3);
            Until(() => Piece() is null, 60000, "mit neuem Ton wird die Öllampe fertig");
            Assert.Eventually(() => a.Inventory.CountOf(lamp.Output.Id) == 1, Pump, "Öllampe im Gepäck");
            Assert.Equal(2, a.Inventory.CountOf(ItemIds.RedClayBall), $"zusammen {lamp.Cost} Klumpen, so viele wie von Hand");
            Assert.True(a.World.GetBlock(ground) == BlockIds.Granite, "der Boden ist noch da");
        }
        finally { try { Directory.Delete(dir, true); } catch { /* egal */ } }
    }
}
