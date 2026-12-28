using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Beim Tonformen lässt sich nur bezahlter Ton setzen, übrige ganze Klumpen kommen zurück; eine geladene Armbrust, die als Zutat
/// verbaut wird, gibt ihren Bolzen zurück.
/// </summary>
public static class ClayLossTests
{
    /// <summary>Messerform aus blauem Ton: zwei Schichten, die untere 140 Würfel, die obere hat den Hohlraum (18).</summary>
    private static WorkRecipe Brick => Workpieces.Making(Metals.RawMold(MoldShape.Knife)).Single();

    private static int InTemplate(int layer) => Enumerable.Range(0, 256).Count(i => Brick.At(i % 16, i / 16, layer));

    private static ushort Made => Metals.RawMold(MoldShape.Knife);

    [Test]
    public static void CopyingALayerUsesOnlyPaidClay() => Form(7, (server, a, spot, pump) =>
    {
        AddTemplate(a, spot, 0);
        Assert.Eventually(() => Placed(a, spot, 0) == 140 && a.Inventory.CountOf(ItemIds.ClayBall) == 1, pump, "unterste Schicht aus sechs Klumpen");
        a.WorkAction(spot, WorkActionKind.CopyLayer, c: 1);
        Assert.Eventually(() => Placed(a, spot, 1) == 4, pump, "je Klick 4 Würfel");
        Assert.Equal(1, a.Inventory.CountOf(ItemIds.ClayBall), "sie lagen noch bereit");
        // Weiter geklickt: die 10 übrigen und 25 aus dem letzten Klumpen, mehr gibt es nicht
        for (int i = 0; i < 9; i++) a.WorkAction(spot, WorkActionKind.CopyLayer, c: 1);
        Assert.Eventually(() => Placed(a, spot, 1) == 35 && a.Inventory.CountOf(ItemIds.ClayBall) == 0, pump, "nur bezahlte Würfel übertragen");
        Assert.Equal(0, server.WorkpieceAt(spot)!.ClayVoxels, "nichts liegt mehr bereit");
        a.RequestBreak(spot);
        Assert.Eventually(() => !a.Workpieces.ContainsKey(spot) && AllClay(a) == 7, pump, "genau die bezahlten sieben Klumpen zurück");
    });

    [Test]
    public static void OneBallIsNeverMoreThanTwentyFiveVoxels() => Form(1, (_, a, spot, pump) =>
    {
        foreach (var (x, y) in new[] { (2, 4), (5, 4), (2, 10) }) a.WorkAction(spot, WorkActionKind.Add, x, y, 0, 3);
        Assert.Eventually(() => Placed(a, spot, 0) >= 25, pump, "drei Pinselstriche");
        Assert.Equal(25, Placed(a, spot, 0), "ein Klumpen gibt 25 Würfel, nicht 27");
        a.RequestBreak(spot);
        Assert.Eventually(() => !a.Workpieces.ContainsKey(spot) && AllClay(a) == 1, pump, "der eine Klumpen zurück");
    });

    [Test]
    public static void SpareClayComesBackWhenThePieceIsDone() => Form(14, (_, a, spot, pump) =>
    {
        // In der letzten Schicht den Hohlraum mit 18 Würfeln füllen, die Vorlage füllen und das Überzählige wieder wegnehmen
        var extra = Enumerable.Range(0, 256).Select(i => (X: i % 16, Y: i / 16)).Where(c => !Brick.At(c.X, c.Y, 1) && Brick.Area(1).Has(c.X, c.Y)).ToList();
        AddTemplate(a, spot, 0);
        foreach (var (x, y) in extra) a.WorkAction(spot, WorkActionKind.Add, x, y, 1, 1);
        AddTemplate(a, spot, 1);
        Assert.Eventually(() => Placed(a, spot, 0) == 140 && Placed(a, spot, 1) == InTemplate(1) + extra.Count && a.Inventory.CountOf(ItemIds.ClayBall) == 2, pump, "zwölf Klumpen verbaut");
        foreach (var (x, y) in extra) a.WorkAction(spot, WorkActionKind.Remove, x, y, 1, 1);
        Assert.Eventually(() => !a.Workpieces.ContainsKey(spot) && a.Inventory.CountOf(Made) == 1, pump, "Messerform fertig");
        Assert.Equal(14 - Brick.Cost, a.Inventory.CountOf(ItemIds.ClayBall), "der ganze Klumpen aus dem Überzähligen kommt zurück");
    });

    [Test]
    public static void RestartGivesNoFreeClay()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos spot;
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                spot = LayClay(server, a, () => a.Poll(_ => { }), 1);
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                Assert.Equal(0, server.WorkpieceAt(spot)!.ClayVoxels, "Vorlage gewählt, aber noch nichts bezahlt");
            }

            // Stand von vor Vintage-Treue 1: ohne das Feld war der Ton schon beim Wählen bezahlt
            string path = Path.Combine(dir, "workpieces.json");
            var saved = JsonNode.Parse(File.ReadAllText(path))!;
            saved["Pieces"]![0]!.AsObject().Remove("ClayVoxels");
            File.WriteAllText(path, saved.ToJsonString());
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                Assert.Equal(Brick.Cost * Workpieces.VoxelsPerClay, server.WorkpieceAt(spot)!.ClayVoxels, "alter Stand: der Ton liegt bereit");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Angefangene Pfeilspitze von früher, als ein Stein nur eine große Form gab: Was der neuen Vorlage fehlt, ist nach dem Laden wieder da.</summary>
    [Test]
    public static void AnOldArrowheadCanStillBeFinished()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var server = new GameServer(MechanicsTests.Options(dir))) server.Start();
            var form = Workpieces.Making(ItemIds.FlintArrowhead).Single();
            var old = new Workpiece { Kind = WorkKind.Knapping };
            old.Begin(form);
            for (int i = 0; i < 256; i++) old.Cells[i] = Workpieces.ArrowheadCell(i % 16, i / 16) || i / 16 == 7;
            Assert.True(Enumerable.Range(0, 256).Any(i => form.Cells[i] && !old.Cells[i]), "der alten Form fehlt etwas");
            var storage = new WorldStorage(dir);
            storage.SaveWorkpieces(new SavedWorkpieces { Pieces = [new() { X = 3, Y = 80, Z = 3, Kind = (int)old.Kind, Recipe = form.Id, Cells = old.Pack(), ClayVoxels = 0 }] });
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                var w = server.WorkpieceAt(new BlockPos(3, 80, 3))!;
                Assert.True(Enumerable.Range(0, 256).All(i => w.Cells[i] == (old.Cells[i] || form.Cells[i])), "ergänzt, sonst unverändert");
                var result = WorkResult.Nothing;
                while (AutoWork.NextChip(w) is var (x, y)) result = w.Apply(add: false, x, y, 0, 1);
                Assert.Equal(WorkResult.Done, result, "und wird fertig");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Angefangene Schüssel von früher, als die Vorlage drei Schichten hatte: Sie beginnt leer, und aller Ton, der schon darin steckte, liegt wieder bereit.</summary>
    [Test]
    public static void AnOldBowlWithOtherLayersStartsEmptyAndKeepsItsClay()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var server = new GameServer(MechanicsTests.Options(dir))) server.Start();
            var form = Workpieces.Making(ItemIds.RawBowl).First();
            const int area = Workpieces.Size * Workpieces.Size;
            var cells = new byte[area * (form.Layers + 1) / 8];
            for (int i = 0; i < 40; i++) cells[(area * form.Layers + i) >> 3] |= (byte)(1 << (i & 7)); // 40 Würfel in der alten obersten Schicht
            cells[0] = 0b111; // drei Würfel ganz unten
            new WorldStorage(dir).SaveWorkpieces(new SavedWorkpieces { Pieces = [new() { X = 3, Y = 80, Z = 3, Kind = (int)WorkKind.Clay, Recipe = form.Id, Cells = cells, ClayVoxels = 5 }] });
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                var w = server.WorkpieceAt(new BlockPos(3, 80, 3))!;
                Assert.True(w.Layers == form.Layers && w.FilledCount == 0 && w.ClayVoxels == 48, $"{w.Layers} Schichten, {w.FilledCount} Würfel, {w.ClayVoxels} bereit");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    private static void Form(int balls, Action<GameServer, GameClient, BlockPos, Action> test)
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var spot = LayClay(server, a, Pump, balls);
            test(server, a, spot, Pump);
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Ton in die Hand, auf Granit legen und die Messerform wählen.</summary>
    private static BlockPos LayClay(GameServer server, GameClient a, Action pump, int balls)
    {
        var feet = a.StartPosition.ToBlockPos();
        Assert.Eventually(() => a.World.HasChunk(feet.Chunk), pump, "Chunk");
        var ground = feet.Offset(1, -1, 0);
        var spot = ground.Offset(0, 1, 0);
        server.SetBlocks((ground, BlockIds.Granite), (spot, BlockIds.Air));
        server.ClearInventoryForTest("Anna");
        server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.ClayBall, balls));
        a.SelectSlot(0);
        Assert.Eventually(() => a.World.GetBlock(ground) == BlockIds.Granite && a.Inventory.CountOf(ItemIds.ClayBall) == balls, pump, "Unterlage und Ton");
        a.UseBlock(ground);
        Assert.Eventually(() => a.Workpieces.ContainsKey(spot), pump, "Ton liegt am Boden");
        a.WorkAction(spot, WorkActionKind.Select, Brick.Id);
        Assert.Eventually(() => a.Workpieces.TryGetValue(spot, out var w) && w.Recipe == Brick.Id, pump, "Vorlage gewählt");
        return spot;
    }

    /// <summary>Alle Würfel der Vorlage in dieser Schicht einzeln setzen.</summary>
    private static void AddTemplate(GameClient a, BlockPos spot, int layer)
    {
        for (int y = 0; y < Workpieces.Size; y++)
        for (int x = 0; x < Workpieces.Size; x++)
            if (Brick.At(x, y, layer)) a.WorkAction(spot, WorkActionKind.Add, x, y, layer, 1);
    }

    private static int Placed(GameClient a, BlockPos spot, int layer) =>
        a.Workpieces.TryGetValue(spot, out var w) ? Enumerable.Range(0, 256).Count(i => w.At(i % 16, i / 16, layer)) : -1;

    /// <summary>Klumpen im Inventar und am Boden.</summary>
    private static int AllClay(GameClient a) => a.Inventory.CountOf(ItemIds.ClayBall)
        + a.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.ClayBall).Sum(e => e.Count);
}
