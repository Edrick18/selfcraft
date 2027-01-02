using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Die Vorlagen beim Tonformen, Steinschlagen und Schmieden haben die Maße von Vintage Story: Grundfläche, Schichten und Würfelzahl (höchstens 5 %
/// daneben), hängen zusammen und liegen in der Mitte des Felds.
/// </summary>
public static class TemplateTests
{
    /// <summary>Stück, wie viele auf einmal, Grundfläche und Würfel je Schicht.</summary>
    private static readonly (ushort Item, int Count, int Wide, int Deep, int[] Layers)[] Clay =
    [
        (ItemIds.RawBowl, 1, 5, 5, [25, 16]),
        (ItemIds.RawCookingPot, 1, 7, 7, [49, 24, 24, 24, 24, 16]),
        (ItemIds.RawCrock, 1, 5, 5, [9, 16, 16, 16, 16, 25, 1]),
        (ItemIds.RawCrucible, 1, 5, 5, [25, 16, 16, 16, 16, 16, 8]),
        (ItemIds.RawFlowerPot, 1, 6, 6, [36, 20, 20, 20, 20, 20, 20]),
        (ItemIds.RawOilLamp, 1, 5, 7, [26, 20, 1]),
        (ItemIds.RawVessel, 1, 12, 12, [64, 96, 76, 44, 44, 44, 44, 44, 44, 44, 76, 60, 48, 96, 64, 16]),
        (BlockIds.ClayOven, 1, 16, 16, [256, 90, 90, 90, 90, 90, 94, 98, 106, 110, 154, 164, 188, 104, 12, 12]),
        (ItemIds.RawAnvilMold, 1, 12, 16, [152, 80, 80, 68, 32, 22, 52, 120, 48, 48, 48]),
        (Metals.RawMold(MoldShape.Ingot), 1, 9, 5, [45, 24, 24]),
        (Metals.RawMold(MoldShape.Pickaxe), 1, 14, 14, [196, 166]),
        (Metals.RawMold(MoldShape.Axe), 1, 14, 14, [196, 138]),
        (Metals.RawMold(MoldShape.Shovel), 1, 14, 14, [196, 142]),
        (Metals.RawMold(MoldShape.Hoe), 1, 14, 14, [196, 172]),
        (Metals.RawMold(MoldShape.Sword), 1, 14, 14, [196, 153]),
        (Metals.RawMold(MoldShape.Hammer), 1, 14, 14, [196, 152]),
        (Metals.RawMold(MoldShape.Platelets), 1, 13, 13, [169, 88]),
        (Metals.RawMold(MoldShape.ProspectingPick), 1, 14, 14, [196, 173]),
        (Metals.RawMold(MoldShape.HelveHead), 1, 10, 10, [100, 54, 54]),
        (ItemIds.RawBowl, 4, 13, 13, [100, 64]),
        (ItemIds.RawCookingPot, 4, 15, 15, [196, 96, 96, 96, 96, 64]),
        (ItemIds.RawCrock, 4, 13, 13, [36, 64, 64, 64, 64, 100, 4]),
        (ItemIds.RawCrucible, 4, 13, 13, [100, 64, 64, 64, 64, 32]),
        (ItemIds.RawFlowerPot, 4, 14, 14, [144, 80, 80, 80, 80, 80, 80]),
        (Metals.RawMold(MoldShape.Ingot), 2, 9, 13, [90, 48, 48]),
    ];

    /// <summary>Drei Stücke sind selbst entworfen; vom Vorbild haben sie Feld, Schichten und so viele Würfel (5 % hin oder her).</summary>
    private static readonly (ushort Item, int Cells)[] OwnShape = [(ItemIds.RawVessel, 924), (BlockIds.ClayOven, 1748), (ItemIds.RawAnvilMold, 750)];

    private static readonly (FlintHead Head, int Wide, int Deep, int Cells)[] Heads =
        [(FlintHead.Blade, 3, 10, 23), (FlintHead.Axe, 9, 9, 52), (FlintHead.Shovel, 10, 10, 72), (FlintHead.Hoe, 5, 4, 12), (FlintHead.Spear, 5, 10, 34)];

    /// <summary>Eigene Stücke ohne Vorbild: So viel Ton kosteten sie vorher, und dabei bleibt es (ein Zehntel hin oder her, auf ganze Klumpen).</summary>
    private static readonly (ushort Item, int Cells)[] Own =
    [
        (Selfcraft.Core.Content.MusicIds.RawOcarina, 73), (Selfcraft.Core.Content.MusicIds.RawBellMold, 568), // Paket Music
        (ItemIds.RawCup, 60), (ItemIds.RawFlowerBowl, 228), (Selfcraft.Core.Content.GlazeIds.RawTileBlue, 168), (Selfcraft.Core.Content.GlazeIds.RawTileFire, 168), (Metals.RawMold(MoldShape.Pot), 444), (Metals.RawMold(MoldShape.Gear), 412),
        (Metals.RawMold(MoldShape.Pipe), 324), (Metals.RawMold(MoldShape.Pane), 218), (Metals.RawMold(MoldShape.Ball), 224), (Metals.RawMold(MoldShape.Knife), 273), (ItemIds.RawRoofTile, 128),
        (Selfcraft.Core.Content.DecoRoofIds.RawFire, 128), // dieselbe Vorlage, aus Feuerton geformt
        (Stowage.RawJug, 180), // selbst geformt, mit Henkel und Ausguss; so viele Würfel wie der Krug in Vintage Story
        (Selfcraft.Core.Content.WaterCans.Raw, 233), // selbst geformt, mit Tülle und Henkel (Paket Water)
        (Metals.RawMold(MoldShape.GeoHammer), 354), // Vintage Story hat keine Form für den Geologenhammer: Platte wie die Werkzeugformen
    ];

    private static bool Near(int is_, int should) => System.Math.Abs(is_ - should) * 20 <= should;

    private static int InLayer(WorkRecipe r, int layer) => r.Cells.Skip(layer * 256).Take(256).Count(c => c);

    private static (int X0, int Y0, int X1, int Y1) Bounds(WorkRecipe r)
    {
        var at = Enumerable.Range(0, r.Cells.Length).Where(i => r.Cells[i]).Select(i => (X: i % 16, Y: i / 16 % 16)).ToArray();
        return (at.Min(c => c.X), at.Min(c => c.Y), at.Max(c => c.X), at.Max(c => c.Y));
    }

    [Test]
    public static void ClayHasTheMeasuresOfVintageStory()
    {
        foreach (var (item, count, wide, deep, layers) in Clay)
        {
            var r = Workpieces.Making(item).Single(r => r.Output.Count == count);
            var (x0, y0, x1, y1) = Bounds(r);
            string name = $"{r.Name} × {count}";
            Assert.True(x1 - x0 + 1 == wide && y1 - y0 + 1 == deep && r.Layers == layers.Length, $"{name}: {x1 - x0 + 1} × {y1 - y0 + 1} × {r.Layers} statt {wide} × {deep} × {layers.Length}");
            Assert.True(Near(r.CellCount, layers.Sum()), $"{name}: {r.CellCount} statt {layers.Sum()} Würfel");
            for (int l = 0; l < layers.Length; l++)
                Assert.True(System.Math.Abs(InLayer(r, l) - layers[l]) <= System.Math.Max(2, layers[l] / 12), $"{name}: Schicht {l + 1} hat {InLayer(r, l)} statt {layers[l]} Würfel");
            if (OwnShape.FirstOrDefault(o => o.Item == item) is { Item: > 0 } own) Assert.True(Near(r.CellCount, own.Cells), $"{name}: {r.CellCount} statt {own.Cells} Würfel");
            Assert.Equal((r.CellCount + Workpieces.VoxelsPerClay - 1) / Workpieces.VoxelsPerClay, r.Cost, $"{name}: 25 Würfel je Klumpen");
        }
    }

    [Test]
    public static void OwnClayCostsWhatItDid()
    {
        foreach (var (item, cells) in Own)
        {
            var r = Workpieces.Making(item).Single();
            Assert.True(System.Math.Abs(r.CellCount - cells) * 10 <= cells, $"{r.Name}: {r.CellCount} statt {cells} Würfel");
        }
        foreach (var r in Workpieces.All.Where(r => Workpieces.IsClay(r.Kind)))
            Assert.True(Clay.Any(c => c.Item == r.Output.Id && c.Count == r.Output.Count) || Own.Any(o => o.Item == r.Output.Id), $"{r.Name}: ohne Maß in diesem Test");
    }

    [Test]
    public static void StoneHeadsHaveTheirOwnShapesAndTheCellCountOfVintageStory()
    {
        foreach (var kind in Workpieces.All.Select(r => r.Kind).Distinct().Where(k => Workpieces.IsKnapping(k) && !Workpieces.IsCarving(k)))
        foreach (var r in Workpieces.For(kind))
        {
            var (x0, y0, x1, y1) = Bounds(r);
            var (wide, deep, cells) = r.Output.Count > 1 ? (10, 10, 36) : Heads.Select(h => (h.Wide, h.Deep, h.Cells)).Single(h => h.Wide == x1 - x0 + 1 && h.Deep == y1 - y0 + 1);
            Assert.True(x1 - x0 + 1 == wide && y1 - y0 + 1 == deep && r.CellCount == cells, $"{r.Name}: {x1 - x0 + 1} × {y1 - y0 + 1}, {r.CellCount} Würfel");
            for (int i = 0; i < 256; i++) Assert.True(!r.Cells[i] || Workpieces.SlabCell(i % 16, i / 16), $"{r.Name}: passt in die Platte, die man hinlegt");
        }
    }

    /// <summary>Was das Vorbild auch schmiedet: Grundfläche, Höhe und Würfel.</summary>
    private static (ushort Item, int Wide, int Deep, int High, int Cells)[] ForgedOf(ToolMaterial m) =>
    [
        (ToolMaterials.Id(m.Metal, MaterialPart.Ingot), 7, 3, 2, 42), (ToolMaterials.Id(m.Metal, MaterialPart.Plate), 9, 9, 1, 81),
        (Metals.Tool(m.Metal, MetalTool.Pickaxe), 14, 3, 1, 24), (Metals.Tool(m.Metal, MetalTool.Axe), 9, 5, 1, 37), (Metals.Tool(m.Metal, MetalTool.Shovel), 7, 6, 1, 36),
        (Metals.Tool(m.Metal, MetalTool.Hoe), 10, 3, 2, 35), (Metals.Tool(m.Metal, MetalTool.Knife), 11, 2, 1, 17), (Metals.Tool(m.Metal, MetalTool.Sword), 14, 3, 1, 30),
        (Metals.Tool(m.Metal, MetalTool.Hammer), 5, 4, 2, 40), (Metals.Scythe(m.Metal), 15, 3, 1, 22), (Tongs.Of(m.Metal), 13, 5, 1, 30), (Chisels.Of(m.Metal), 10, 3, 1, 16),
        (ToolForms.Of(m.Metal, ToolForm.Cleaver), 12, 4, 1, 36), (Hunting.Arrowhead(m.Metal), 8, 8, 1, 27), (Boards.BladeOf(m.Metal), 15, 2, 1, 22), (Nails.Of(m.Metal), 8, 6, 1, 36),
        (ArmorParts.ChainRings(m.Metal), 9, 9, 1, 58), (ProspectItems.HammerOf(m.Metal), 9, 3, 1, 16),
        m.Metal == Metal.Copper ? (Hunting.SpearOf(m.Metal), 10, 5, 1, 32) : (Hunting.SpearOf(m.Metal), 12, 5, 2, 37),
    ];

    /// <summary>
    /// Geschmiedetes hat die Maße des Vorbilds, wo es dort dasselbe Stück gibt. Dazu gilt für jede Vorlage: Sie liegt in der Mitte, hängt zusammen (bei mehreren
    /// Stück sind es genauso viele gleiche Teile) und füllt höchstens die Barren, die sie kostet.
    /// </summary>
    [Test]
    public static void ForgedPiecesHaveTheMeasuresOfVintageStory()
    {
        var all = Forging.All.ToArray();
        foreach (var m in ToolMaterials.All)
        foreach (var (item, wide, deep, high, cells) in ForgedOf(m))
        {
            if (all.FirstOrDefault(r => r.Output.Id == item) is not { } r) continue; // nicht jeder Stoff wird zu allem geschmiedet
            var (x0, y0, x1, y1, top, sum) = Field(r);
            Assert.True(x1 - x0 + 1 == wide && y1 - y0 + 1 == deep && top == high, $"{r.Name}: {x1 - x0 + 1} × {y1 - y0 + 1} × {top} statt {wide} × {deep} × {high}");
            Assert.True(Near(sum, cells), $"{r.Name}: {sum} statt {cells} Würfel");
        }
        foreach (var (item, _, _, _, _) in ForgedOf(ToolMaterials.All.First(m => m.Metal == Metal.Iron))) Assert.True(all.Any(r => r.Output.Id == item), $"{ItemRegistry.Get(item).Name}: ohne Vorlage");
        foreach (var r in all)
        {
            var (x0, y0, x1, y1, _, sum) = Field(r);
            Assert.True(System.Math.Abs(x0 - (15 - x1)) <= 1 && System.Math.Abs(y0 - (15 - y1)) <= 1, $"{r.Name}: liegt in der Mitte ({x0}…{x1}, {y0}…{y1})");
            Assert.True(r.Ingots == 0 || sum <= r.Ingots * Forging.VoxelsPerIngot, $"{r.Name}: {sum} Würfel aus {r.Ingots} Barren");
            var parts = Pieces(r.Heights);
            Assert.True(parts.Count == 1 || parts.Count == r.Output.Count && parts.Distinct().Count() == 1, $"{r.Name}: {parts.Count} Teile für {r.Output.Count} Stück ({string.Join(", ", parts)})");
        }
    }

    private static (int X0, int Y0, int X1, int Y1, int Top, int Sum) Field(SmithRecipe r)
    {
        var at = Enumerable.Range(0, 256).Where(i => r.Heights[i] > 0).ToArray();
        return (at.Min(i => i % 16), at.Min(i => i / 16), at.Max(i => i % 16), at.Max(i => i / 16), at.Max(i => r.Heights[i]), at.Sum(i => r.Heights[i]));
    }

    /// <summary>Wie viele Felder jedes Teil hat, über Seiten und Ecken verbunden.</summary>
    private static List<int> Pieces(byte[] heights)
    {
        var left = Enumerable.Range(0, 256).Where(i => heights[i] > 0).Select(i => (X: i % 16, Y: i / 16)).ToHashSet();
        var sizes = new List<int>();
        while (left.Count > 0)
        {
            var open = new Stack<(int X, int Y)>([left.First()]);
            left.Remove(open.Peek());
            int size = 0;
            while (open.TryPop(out var c))
            {
                size++;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (left.Remove((c.X + dx, c.Y + dy))) open.Push((c.X + dx, c.Y + dy));
            }
            sizes.Add(size);
        }
        return sizes;
    }

    /// <summary>
    /// Ein Stück darf unterwegs nicht auseinanderfallen: Alles hängt über Flächen oder wenigstens Kanten zusammen (Hälse sitzen einen Würfel weiter innen auf
    /// der Wand). Kommen mehrere aus einer Vorlage, sind es genauso viele Teile, alle gleich groß, und keines berührt das andere.
    /// </summary>
    [Test]
    public static void EveryTemplateHangsTogetherAndLiesInTheMiddle()
    {
        foreach (var r in Workpieces.All)
        {
            var (x0, y0, x1, y1) = Bounds(r);
            Assert.True(System.Math.Abs(x0 - (15 - x1)) <= 1 && System.Math.Abs(y0 - (15 - y1)) <= 1, $"{r.Name}: liegt in der Mitte ({x0}…{x1}, {y0}…{y1})");
            Assert.True(InLayer(r, 0) > 0 && InLayer(r, r.Layers - 1) > 0, $"{r.Name}: keine leere Schicht unten oder oben");
            var parts = Parts(r);
            // Dachziegel liegen auch einzeln da; nur die Hülse einer Pfeilspitze ist kleiner als ihr Blatt
            Assert.True(parts.Count == r.Output.Count, $"{r.Name}: {parts.Count} Teile für {r.Output.Count} Stück");
            Assert.True(parts.Distinct().Count() == 1, $"{r.Name}: gleich große Teile ({string.Join(", ", parts)})");
        }
    }

    /// <summary>Wie viele Würfel jedes Teil hat; Nachbarn sind auch über eine Kante verbunden.</summary>
    private static List<int> Parts(WorkRecipe r)
    {
        var left = new HashSet<(int X, int Y, int L)>(Enumerable.Range(0, r.Cells.Length).Where(i => r.Cells[i]).Select(i => (i % 16, i / 16 % 16, i / 256)));
        var sizes = new List<int>();
        while (left.Count > 0)
        {
            var open = new Stack<(int X, int Y, int L)>([left.First()]);
            left.Remove(open.Peek());
            int size = 0;
            while (open.TryPop(out var c))
            {
                size++;
                for (int dl = -1; dl <= 1; dl++)
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (System.Math.Abs(dx) + System.Math.Abs(dy) + System.Math.Abs(dl) is 1 or 2 && (dl != 0 || dx == 0 || dy == 0) && left.Remove((c.X + dx, c.Y + dy, c.L + dl)))
                        open.Push((c.X + dx, c.Y + dy, c.L + dl));
            }
            sizes.Add(size);
        }
        return sizes;
    }

    /// <summary>Die Nummern stehen in Spielständen und Nachrichten: Die alten bleiben, die neuen liegen ab 60000 und kommen heil über das Netz.</summary>
    [Test]
    public static void NumbersStayAndTravel()
    {
        Assert.True(Workpieces.Making(ItemIds.RawVessel).Single().Id == 5 && Workpieces.Making(ItemIds.RawCookingPot).First().Id == 17 && Workpieces.Making(ItemIds.RawCup).Single().Id == 29, "bestehende Nummern unverändert");
        var sets = Workpieces.All.Where(r => r.Id >= 60000).ToArray();
        Assert.Equal(6, sets.Length, "vier auf einmal von fünf Gefäßen, dazu zwei Barrenformen");
        Assert.Equal(Workpieces.All.Count(), Workpieces.All.Select(r => r.Id).Distinct().Count(), "keine Nummer doppelt");
        foreach (var r in Workpieces.All)
        {
            var sent = Through(new WorkActionMsg(WorkActionKind.Select, new(1, 2, 3), r.Id), WorkActionMsg.Read);
            Assert.True(sent.A == r.Id && sent.Pos == new Core.Math.BlockPos(1, 2, 3), $"{r.Name}: gewählt wird {sent.A} statt {r.Id}");
            var w = new Workpiece { Kind = r.Kind };
            w.Begin(r);
            var state = Through(new WorkpieceMsg(new(1, 2, 3), r.Kind, r.Id, w.Pack()), WorkpieceMsg.Read);
            Assert.True(state.Recipe == r.Id && state.Cells.SequenceEqual(w.Pack()), $"{r.Name}: das Werkstück kommt an");
        }
        Assert.Equal(-1, Through(new WorkpieceMsg(new(1, 2, 3), WorkKind.Clay, -1, []), WorkpieceMsg.Read).Recipe, "noch keine gewählt");
        Assert.Equal(-1, Through(new WorkActionMsg(WorkActionKind.Remove, new(1, 2, 3), -1), WorkActionMsg.Read).A, "andere Handgriffe bleiben, wie sie sind");
    }

    /// <summary>Angefangene Werkstücke aus alten Ständen: Hatte die Vorlage damals mehr oder weniger Schichten, laden sie trotzdem, und man kann weiterarbeiten.</summary>
    [Test]
    public static void OldPiecesWithOtherLayersStillLoad()
    {
        foreach (var r in Workpieces.All)
        foreach (int layers in new[] { 1, r.Layers, 24 })
        {
            var w = Workpiece.Unpack(r.Kind, r.Id, [.. Enumerable.Repeat((byte)0xFF, layers * 32)]);
            Assert.True(w.Recipe == r.Id && w.Layers == r.Layers && w.Cells.Length == r.Cells.Length && w.Cells.Count(c => c) == System.Math.Min(layers, r.Layers) * 256,
                $"{r.Name}: {layers} alte Schichten, geladen {w.Layers}");
        }
        Assert.Equal(-1, Workpiece.Unpack(WorkKind.Clay, 59999, new byte[64]).Recipe, "unbekannte Vorlage: das Stück hat wieder keine");
    }

    private static T Through<T>(T message, Func<BinaryReader, T> read) where T : IMessage
    {
        using var stream = new MemoryStream();
        message.Write(new BinaryWriter(stream));
        stream.Position = 0;
        var back = read(new BinaryReader(stream));
        Assert.Equal(stream.Length, stream.Position, "ganz gelesen");
        return back;
    }
}
