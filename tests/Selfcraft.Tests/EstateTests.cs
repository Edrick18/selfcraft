using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Moderne, „Hof von allein“: Ernte-Portal, Klimagerät, Gewächshaus und Pflanzerde.</summary>
public static partial class EstateTests
{
    /// <summary>Steht in den Tests für Glas: hält einen Raum dicht und lässt Licht durch.</summary>
    private const ushort Pane = BlockIds.WattleFence;

    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public Func<BlockPos, bool> Known = _ => true;
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => Known(new BlockPos(x, y, z));
        public void Set(BlockPos p, ushort id) => Map[p] = id;
    }

    private static readonly BlockPos Core = new(10, 40, -3);

    /// <summary>Zwei Schienenreihen mit einem Schaltkasten in Reihe 0; die Reihen laufen von <paramref name="first"/> bis <paramref name="last"/>.</summary>
    private static Blocks Rails(int facing, int width, int first, int last)
    {
        var w = new Blocks();
        for (int row = first; row <= last; row++)
            foreach (int column in (int[])[-1, width])
                w.Set(Estate.At(Core, facing, row, column), (ushort)(BlockIds.FieldRail + (facing & 1) * 4));
        w.Set(Core, (ushort)(BlockIds.FieldGantry + facing));
        return w;
    }

    // ---------------- Schienen und Feld ----------------

    [Test]
    public static void GantryFindsWidthAndEnds()
    {
        for (int facing = 0; facing < 4; facing++)
            for (int width = 1; width <= 11; width++)
            {
                var w = Rails(facing, width, -2, 7);
                var f = Estate.FieldAt(w, Core, facing, out var fault);
                bool fits = width is >= Estate.MinWidth and <= Estate.MaxWidth;
                Assert.Equal(fits, f is not null, $"Richtung {facing}, {width} Felder dazwischen");
                if (f is not { } field)
                {
                    Assert.Equal(GantryFault.NoFarRail, fault, "ohne zweite Schiene");
                    continue;
                }
                Assert.True(field is { First: -2, Last: 7, Rows: 10, Obstructed: false } && field.Width == width, $"Feld {field}");
                Assert.Equal(Core, field.At(0, -1), "der Schaltkasten liegt auf der eigenen Schiene");
                var stores = field.Stores().ToList();
                Assert.True(stores.Count == 4 && stores.All(s => w.GetBlock(s.Pos.X, s.Pos.Y, s.Pos.Z) == BlockIds.Air)
                            && stores.All(s => w.Map.ContainsKey(field.At(s.Row, s.Column))), "Abladestellen liegen hinter den Schienenenden");
            }
        // Die kürzere Seite bestimmt, und was nicht geladen ist, zählt als Ende
        var uneven = Rails(2, 5, 0, 9);
        uneven.Map.Remove(Estate.At(Core, 2, 6, 5));
        Assert.Equal(5, Estate.FieldAt(uneven, Core, 2, out _)!.Value.Last, "bis zur Lücke gegenüber");
        var edge = Rails(1, 4, 0, 9);
        edge.Known = p => p.Z < Core.Z + 4;
        Assert.Equal(3, Estate.FieldAt(edge, Core, 1, out _)!.Value.Last, "bis zum Rand des Geladenen");
    }

    [Test]
    public static void GantryLeavesRoomBelow()
    {
        Assert.True(Estate.ClearHeight >= 2 && Estate.Height > Estate.ClearHeight, "zwei Blöcke bleiben frei");
        // Zaun, Rohr oder Beregner zwischen den Pflanzen stören nicht, eine Decke in Höhe des Querträgers schon
        var w = Rails(0, 5, 0, 8);
        w.Set(Estate.At(Core, 0, 3, 2), BlockIds.Stone);
        w.Set(Estate.At(Core, 0, 3, 2).Offset(0, 1, 0), BlockIds.Stone);
        Assert.True(Estate.FieldAt(w, Core, 0, out _) is { Last: 8, Obstructed: false }, "zwei Blöcke hoch zwischen den Schienen geht");
        w.Set(Estate.At(Core, 0, 5, 2).Offset(0, 2, 0), BlockIds.Stone);
        Assert.True(Estate.FieldAt(w, Core, 0, out _) is { Last: 4, Obstructed: true }, "in Höhe des Querträgers nicht");
        w.Set(Estate.At(Core, 0, 2, 5).Offset(0, 1, 0), BlockIds.Stone);
        Assert.True(Estate.FieldAt(w, Core, 0, out _) is { Last: 1 }, "über den Schienen fahren die Beine");
        w.Set(Core.Offset(0, 3, 0), BlockIds.Stone);
        Assert.True(Estate.FieldAt(w, Core, 0, out var fault) is null && fault == GantryFault.Blocked, "schon am Schaltkasten kein Platz");
    }

    [Test]
    public static void RailsJoinAndCarryPower()
    {
        var w = Rails(0, 4, 1, 3); // Achse X: Reihen 1 bis 3, dazu der Schaltkasten in Reihe 0
        var end = Estate.At(Core, 0, 3, -1);
        ushort id = Estate.Rail(w, end, 0);
        Assert.True(Estate.HasStop(id, far: true) && !Estate.HasStop(id, far: false), "Prellbock nur am freien Ende");
        Assert.True(Estate.Rail(w, Estate.At(Core, 0, 1, -1), 0) is var first && !Estate.HasStop(first, true) && !Estate.HasStop(first, false), "am Schaltkasten geht die Schiene weiter");
        Assert.Equal(0, Estate.RailAxisFor(w, end.Offset(1, 0, 0), look: 0), "verlängert die Reihe, auch quer dazu geblickt");
        Assert.Equal(1, Estate.RailAxisFor(w, end.Offset(4, 0, 0), look: 0), "frei: in Blickrichtung (Norden, also längs Z)");
        Assert.True(Estate.Occupied(w, end, 0) && Estate.Occupied(w, Estate.At(Core, 0, 2, 4), 2), "ein Portal je Schienenpaar, auch gegenüber");
        Assert.True(Enumerable.Range(0, 8).All(i => Electrics.Conducts((ushort)(BlockIds.FieldRail + i)) && !Electrics.IsDevice((ushort)(BlockIds.FieldRail + i))), "Schienen leiten");
        Assert.True(Electrics.IsDevice(BlockIds.FieldGantry) && !Electrics.Conducts(BlockIds.FieldGantry), "das Portal ist ein Gerät");
        Assert.True(!BlockRegistry.IsSolid(BlockIds.FieldRail) && BlockRegistry.Get(BlockIds.FieldRail).NeedsSupport, "über Schienen geht man hinweg, sie liegen auf festem Grund");
    }

    // ---------------- Bewegung ----------------

    [Test]
    public static void GantryMovesWithArmRaised()
    {
        var pose = new GantryPose(0, 0, 1);
        var target = new GantryPose(4, 3, 1);
        double seconds = 0;
        const double dt = 0.05;
        while (pose != target && seconds < 30)
        {
            var next = Estate.Step(pose, target, dt);
            bool drives = next.Along != pose.Along || next.Across != pose.Across;
            Assert.True(!drives || pose.Arm == 0 && next.Arm == 0, "gefahren wird nur mit gehobenem Arm");
            Assert.True(System.Math.Abs(next.Along - pose.Along) <= Estate.DriveSpeed * dt + 1e-9 && System.Math.Abs(next.Across - pose.Across) <= Estate.TrolleySpeed * dt + 1e-9
                        && System.Math.Abs(next.Arm - pose.Arm) <= Estate.ArmSpeed * dt + 1e-9, "nicht schneller als erlaubt");
            pose = next;
            seconds += dt;
        }
        double want = 2 / Estate.ArmSpeed + 4 / Estate.DriveSpeed;
        Assert.True(pose == target && System.Math.Abs(seconds - want) < 0.3, $"kommt genau an, nach {seconds:0.0} statt {want:0.0} s");
    }

    [Test]
    public static void GantryViewFollowsSmoothly()
    {
        var state = new GantryMsg(Core, 0, 5, new GantryPose(0, 0, 0), new GantryPose(6, 2, 1), true);
        var view = new GantryView(state);
        for (int i = 0; i < 60; i++) view.Step(1 / 60.0);
        Assert.True(System.Math.Abs(view.Shown.Along - Estate.DriveSpeed) < 0.05, "fährt ohne neue Meldung weiter");
        var before = view.Shown;
        view.Apply(state with { Pose = new GantryPose(1.2, 2, 0) });
        Assert.True(System.Math.Abs(view.Shown.Along - before.Along) < 1e-9, "eine Berichtigung springt nicht");
        for (int i = 0; i < 120; i++) view.Step(1 / 60.0);
        Assert.True(System.Math.Abs(view.Shown.Along - view.Pose.Along) < 0.01, "und ist bald ausgeglichen");
        view.Apply(state with { Pose = view.Pose, Moving = false });
        var held = view.Pose;
        view.Step(1);
        Assert.Equal(held, view.Pose, "ohne Strom steht es");

        using var ms = new MemoryStream(Protocol.Encode(state));
        using var r = new BinaryReader(ms);
        r.ReadInt32();
        Assert.Equal(state, (GantryMsg)Protocol.Read((MessageType)r.ReadByte(), r), "Nachricht hin und zurück");
    }

    // ---------------- Vorrat ----------------

    [Test]
    public static void GantryStores()
    {
        var c = new BlockContainer(default, ContainerKind.Gantry);
        Assert.True(ContainerRules.Accepts(ContainerKind.Gantry, 0, ItemIds.WheatSeeds) && !ContainerRules.Accepts(ContainerKind.Gantry, 0, ItemIds.Wheat)
                    && ContainerRules.Accepts(ContainerKind.Gantry, Estate.SeedSlots, ItemIds.Fertilizer) && !ContainerRules.Accepts(ContainerKind.Gantry, Estate.HarvestFrom, ItemIds.WheatSeeds), "was wohin darf");
        Assert.True(ContainerRules.OutputSlots(ContainerKind.Gantry).SequenceEqual(Enumerable.Range(Estate.HarvestFrom, Estate.HarvestSlots)), "Greifer nehmen nur die Ernte");
        // Samen füllen erst den Vorrat, der Rest kommt zur Ernte
        Assert.True(Estate.Stow(c.Slots, new ItemStack(ItemIds.WheatSeeds, 64)).IsEmpty && c.Slots[0].Count == 64, "Samen in den Vorrat");
        Assert.True(Estate.Stow(c.Slots, new ItemStack(ItemIds.WheatSeeds, 5)).IsEmpty && c.Slots[1].IsEmpty && c.Slots[Estate.HarvestFrom].Count == 5, "eine Sorte belegt nur ein Feld");
        Assert.True(Estate.Stow(c.Slots, new ItemStack(ItemIds.Wheat, 6)).IsEmpty && c.Slots[Estate.HarvestFrom + 1].Id == ItemIds.Wheat, "Korn zur Ernte");
        Assert.True(Estate.FitsHarvest(c.Slots, Estate.Yields(Farming.Wheat)), "Platz ist da");
        for (int i = Estate.HarvestFrom + 1; i < Estate.GantrySlots; i++) c.Slots[i] = new ItemStack(ItemIds.StoneChunk, 64);
        Assert.True(!Estate.FitsHarvest(c.Slots, Estate.Yields(Farming.Wheat)), "kein Platz für das Korn");
        // Was Yields nennt, deckt jede Ernte ab
        var rng = new Random(5);
        foreach (var crop in Farming.Crops)
            for (int i = 0; i < 200; i++)
                foreach (var drop in BlockDrops.Roll(crop.RipeStage, null, rng))
                    Assert.True(Estate.Yields(crop).Contains(drop.Id) && drop.Count <= 18, $"{crop.Name}: {drop.Count} × {ItemRegistry.Get(drop.Id).Name}");
    }

    [Test]
    public static void GantryFertilizesOnlyWhatIsMissing()
    {
        var poor = new SoilNutrients(20, 60, 60);
        Assert.True(Estate.Needs(poor, default, Nutrient.Nitrogen, ItemIds.Fertilizer) && Estate.Needs(poor, default, Nutrient.Nitrogen, ItemIds.Manure), "Stickstoff fehlt");
        Assert.True(!Estate.Needs(poor, default, Nutrient.Nitrogen, ItemIds.Potash), "Kalium hilft dem Dinkel nicht");
        Assert.True(!Estate.Needs(poor, default, Nutrient.Potassium, ItemIds.Potash), "Kalium ist genug da");
        Assert.True(!Estate.Needs(poor, new SoilNutrients(40, 0, 0), Nutrient.Nitrogen, ItemIds.Fertilizer), "was schon im Boden wirkt, zählt mit");
        Assert.True(!Estate.Needs(poor, new SoilNutrients(0, Nutrients.MaxPending, 0), Nutrient.Nitrogen, ItemIds.Fertilizer), "nichts verschwenden");
    }

    // ---------------- Klima ----------------

    [Test]
    public static void ClimateNumbers()
    {
        Assert.True(Estate.ClimateWatts(20, 20, 75, 1) == Estate.ClimateIdleWatts, "nichts zu tun");
        double last = 0;
        for (int target = 20; target >= Estate.MinTarget; target--)
        {
            double w = Estate.ClimateWatts(20, target, 75, 1);
            Assert.True(w >= last && w <= Estate.ClimateMaxWatts, $"{target} °C braucht {w:0} W");
            last = w;
        }
        Assert.True(Estate.ClimateWatts(15, 5, 27, 1) < Estate.ClimateWatts(15, 5, 200, 1), "große Räume brauchen mehr");
        Assert.True(Estate.ClimateWatts(0, 28, 2744, 1) <= Estate.ClimateMaxWatts + 1e-9 && Estate.ClimateGoal(0, 28, 2744, 1) < 10, "der größte Raum ist einem Gerät zu viel");
        Assert.True(Estate.ClimateGoal(0, 28, 2744, 4) > 25, "vier schaffen ihn");
        Assert.True(Estate.ClimateWatts(-10, 20, 75, 2) < Estate.ClimateWatts(-10, 20, 75, 1), "zwei teilen sich die Arbeit");
        Assert.Equal(-10.0, Estate.ClimateGoal(-10, 20, 75, 0), "ohne Strom wie von selbst");
        for (int i = 0; i < 32; i++)
        {
            ushort id = (ushort)(BlockIds.ClimateUnit + i);
            Assert.Equal(id, Estate.ClimateBlock(Modern.FacingOf(id), Estate.Standing(id), Estate.Heats(id), Modern.IsOn(id)), "Zustand hin und zurück");
            Assert.Equal(!Estate.Standing(id), Electrics.NeedsHold(id), "nur an der Wand braucht es Halt");
        }
    }

    /// <summary>Hohler Quader: innen Luft, außen <paramref name="wall"/>, oben <paramref name="roof"/>.</summary>
    private static IEnumerable<(BlockPos Pos, ushort Id)> Hall(BlockPos o, int sx, int sy, int sz, ushort wall, ushort roof)
    {
        for (int y = -1; y <= sy; y++)
            for (int z = -1; z <= sz; z++)
                for (int x = -1; x <= sx; x++)
                    yield return (o.Offset(x, y, z), y == sy ? roof : x < 0 || z < 0 || x == sx || z == sz || y < 0 ? wall : BlockIds.Air);
    }

    [Test]
    public static void GreenhouseNeedsGlassAbove()
    {
        static HashSet<BlockPos> Cells(Blocks w)
        {
            var cells = new HashSet<BlockPos>();
            Assert.True(Rooms.Find(w, Core, cells).IsRoom, "ein Raum");
            return cells;
        }
        bool Glass(ushort id) => id == Pane;
        var w = new Blocks();
        foreach (var (p, id) in Hall(Core, 4, 3, 4, BlockIds.Granite, Pane)) w.Set(p, id);
        Assert.True(Estate.IsGreenhouse(w, Cells(w), Glass), "Dach ganz aus Glas");
        for (int i = 0; i < 7; i++) w.Set(Core.Offset(i % 4, 3, i / 4), BlockIds.Granite);
        Assert.True(Estate.IsGreenhouse(w, Cells(w), Glass), "neun von sechzehn");
        w.Set(Core.Offset(3, 3, 1), BlockIds.Granite);
        Assert.True(!Estate.IsGreenhouse(w, Cells(w), Glass), "die Hälfte reicht nicht");
        foreach (var (p, id) in Hall(Core, 4, 3, 4, BlockIds.Granite, Pane)) w.Set(p, id);
        for (int i = 0; i < 16; i++) w.Set(Core.Offset(i % 4, 9, i / 4), BlockIds.Granite);
        Assert.True(!Estate.IsGreenhouse(w, Cells(w), Glass), "unter einem Felsen scheint keine Sonne hinein");
        Assert.True(!Estate.IsGreenhouse(w, Cells(w), _ => false), "ohne Glas keins");
    }

    // ---------------- Pflanzerde ----------------

    [Test]
    public static void PlantingSoilIsRicherThanAnyGround()
    {
        ushort soil = Soil.Dirt(Soil.MadeTier), field = Soil.Farmland(Soil.MadeTier);
        Assert.True(soil == BlockIds.PlantingSoil && field == BlockIds.PlantingField && Soil.GroundTier(soil) == Soil.MadeTier && Soil.CanTill(soil) && !Soil.CanTill(field), "eigene Stufe");
        Assert.True(Soil.Percent(Soil.MadeTier) == 150 && Nutrients.Natural(field) == 150 && Nutrients.MaxOf(field) == 200 && Nutrients.MaxOf(Soil.Farmland(4)) == 100, "150 %, mit Dünger bis 200 %");
        Assert.Equal(Soil.Grass(4), Soil.Grass(Soil.MadeTier), "Gras wächst darauf keins");
        Assert.True(!Recipes.Accepts(Recipes.AnySoil, soil) && !Recipes.Variants(Recipes.AnySoil).Contains(soil), "nicht als beliebige Erde verbauen");

        // Dünger hebt über 100, aber nicht über 200; danach sinkt es wieder auf 150
        var natural = new SoilNutrients(150, 150, 150);
        var (values, pending) = (natural, new SoilNutrients(120, 0, 0));
        for (int i = 0; i < 600; i++) (values, pending) = Nutrients.ReleaseStep(values, pending, natural, Nutrients.MaxOf(field));
        Assert.True(values.N <= 200 && pending.N == 0 && values.N > 180, $"nach dem Düngen {values.N:0.0}");
        for (int i = 0; i < 2000; i++) (values, pending) = Nutrients.ReleaseStep(values, pending, natural, Nutrients.MaxOf(field));
        Assert.Equal(150.0, values.N, "zurück auf 150");

        double before = 0;
        for (int level = 0; level <= 260; level += 5)
        {
            double now = Farming.NutrientFactor(level);
            Assert.True(now >= before, $"Nährstoff {level} wächst nicht langsamer als weniger");
            before = now;
        }
        Assert.True(System.Math.Abs(Farming.NutrientFactor(100) - 1.1) < 1e-9 && System.Math.Abs(Farming.NutrientFactor(150) - 1.3) < 1e-9 && System.Math.Abs(Farming.NutrientFactor(200) - 1.5) < 1e-9, "Wachstum bei 100, 150 und 200");
    }

    [Test]
    public static void EverythingCanBeMadeAndRead()
    {
        foreach (ushort id in (ushort[])[BlockIds.FieldRail, BlockIds.FieldGantry, BlockIds.ClimateUnit, BlockIds.PlantingSoil])
        {
            Assert.True(Recipes.All.Any(r => r.Output.Id == id), $"{ItemRegistry.Get(id).Name}: ein Rezept");
            Assert.True(Modern.Help(id).Length > 0, $"{ItemRegistry.Get(id).Name}: ein Kurztext");
        }
        foreach (ushort id in (ushort[])[BlockIds.FieldGantry, BlockIds.ClimateUnit])
            Assert.True(Recipes.All.First(r => r.Output.Id == id).Inputs.Count(i => i == ItemIds.ControlBoard) == 1, "je eine Steuerplatine");
        foreach (string title in (string[])["Ernte-Portal", "Klimagerät und Räume", "Gewächshaus", "Pflanzerde"])
            Assert.True(Lexicon.Pages.Any(p => p.Title == title), $"Artikel „{title}“");
    }

    [Test]
    public static void ModelsFitTheirPlace()
    {
        // Jeder Zustand jedes Blocks lässt sich ins Bild des Chunks bauen
        foreach (var kind in Estate.Kinds)
            for (ushort id = kind.First; id < kind.First + kind.States; id++)
            {
                var map = new ChunkMap();
                for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++) map.PutChunk(new Chunk(new ChunkPos(0, cy, 0), BlockIds.Air));
                map.SetBlock(new BlockPos(8, 40, 8), id);
                for (int d = 0; d < 6; d++) map.SetBlock(PowerNet.Step(new BlockPos(8, 40, 8), d), Cables.Make(Cables.Kinds[d % Cables.Kinds.Length], d)); // Kabel von allen Seiten
                var mesh = ChunkMesher.Build(map, new ChunkPos(0, 1, 0)).Opaque;
                Assert.True(mesh.VertexCount > 0, $"{BlockRegistry.Get(id).Name} ({id}) hat ein Bild");
            }
        // Schiene, Schaltkasten und Klimagerät bleiben in ihrem Block
        foreach (ushort first in (ushort[])[BlockIds.FieldRail, BlockIds.FieldGantry, BlockIds.ClimateUnit])
            for (ushort id = first; id < first + (first == BlockIds.ClimateUnit ? 32 : 8); id++)
            {
                var (x0, y0, z0, x1, y1, z1) = Models.Bounds(Models.Block(id)!);
                Assert.True(x0 > -0.02 && y0 > -0.02 && z0 > -0.02 && x1 < 1.02 && y1 < 1.02 && z1 < 1.02, $"{id}: {x0:0.00} | {y0:0.00} | {z0:0.00} bis {x1:0.00} | {y1:0.00} | {z1:0.00}");
            }
        // Das Portal lässt Spieler hindurch, der gehobene Greifer bleibt über zwei Blöcken, gesenkt kommt er bis zu den Pflanzen
        float raised = (Models.GantryJawY + Models.GantryJaw(1).Min(b => Models.Bounds([b]).Y0) * 16) / 16;
        Assert.True(raised >= Estate.ClearHeight && raised - Models.GantryArmTravel / 16 is > 0 and < 0.4f, $"Greifer unten auf {raised:0.00}");
        for (int width = Estate.MinWidth; width <= Estate.MaxWidth; width++)
        {
            var bridge = Models.GantryBridge(width, on: true);
            var (x0, _, z0, x1, y1, z1) = Models.Bounds(bridge);
            Assert.True(x0 > -0.5 && x1 < 0.5 && y1 <= Estate.Height && z1 < 0.5 && z0 > -(width + 1.5), $"{width} Felder: das Portal ragt nicht über seine Reihe hinaus ({x0:0.00} bis {x1:0.00}, {z0:0.00} bis {z1:0.00}, hoch {y1:0.00})");
            foreach (var b in bridge)
                if (Models.Bounds([b]) is var part && part.Z1 < -0.5 && part.Z0 > -(width + 0.5)) Assert.True(part.Y0 >= Estate.ClearHeight, "über dem Feld bleiben zwei Blöcke frei");
        }
    }

    /// <summary>Was das Spiel selbst bewegt, sieht der allgemeine Flimmertest nicht: Brücke, Laufkatze, Arm, Greifer, Räder und Lüfterrad.</summary>
    [Test]
    public static void MovingPartsDoNotFlicker()
    {
        var parts = new List<(string Name, IReadOnlyList<ModelBox> Boxes)>
        {
            ("Rad", Models.GantryWheel), ("Laufkatze", Models.GantryTrolley), ("Arm außen", Models.GantryArmOuter), ("Arm innen", Models.GantryArmInner),
            ("Greifer links", Models.GantryJaw(-1)), ("Greifer rechts", Models.GantryJaw(1)),
            ("Lüfter an der Wand", Models.ClimateFan(BlockIds.ClimateUnit)), ("Lüfter im Standgerät", Models.ClimateFan(BlockIds.ClimateUnit + 16)),
            ("Schiene in der Hand", Models.ModernItem(BlockIds.FieldRail)), ("Portal in der Hand", Models.ModernItem(BlockIds.FieldGantry)), ("Gerät in der Hand", Models.ModernItem(BlockIds.ClimateUnit)),
        };
        for (int width = Estate.MinWidth; width <= Estate.MaxWidth; width++)
            foreach (bool on in (bool[])[false, true]) parts.Add(($"Brücke {width} {(on ? "an" : "aus")}", Models.GantryBridge(width, on)));
        var found = new List<string>();
        foreach (var (name, boxes) in parts)
        {
            var m = new MeshData();
            Models.Emit(m, boxes, 0, 0, 0, 1, 0);
            string Label(int q) => boxes[q / 6] is var b ? $"#{q / 6} ({b.X0:0.##} {b.Y0:0.##} {b.Z0:0.##} bis {b.X1:0.##} {b.Y1:0.##} {b.Z1:0.##})" : "";
            found.AddRange(FlickerTests.Pairs(m, [.. Enumerable.Range(0, boxes.Count * 6).Select(Label)]).Select(hit => $"{name}: {hit}"));
        }
        Assert.True(found.Count == 0, $"{found.Count} Paare flimmernder Flächen\n{string.Join('\n', found.Take(12))}");
    }

    // ---------------- Im Spiel ----------------

    internal sealed class Game : IDisposable // auch für EarthenTests
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos At;
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null, double fireSpeed = 1)
        {
            _keep = dir is not null;
            _dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = fireSpeed,
            });
            Server.AirTemperatureForTest = 15;
            Server.GlassForTest = id => id == Pane;
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            At = MechanicsTests.Area(Anna, Pump);
        }

        public void Pump() => Anna.Poll(_ => { });

        /// <summary>Wartet höchstens so viele Servertakte.</summary>
        public bool Within(int ticks, Func<bool> condition)
        {
            long end = Server.TickForTest + ticks;
            while (true)
            {
                Pump();
                if (condition()) return true;
                if (Server.TickForTest >= end) return false;
                Thread.Sleep(5);
            }
        }

        public void Ticks(int ticks) => Within(ticks, () => false);

        public void Build(params (BlockPos Pos, ushort Id)[] parts)
        {
            Assert.True(Within(400, () => parts.All(p => Anna.World.HasChunk(p.Pos.Chunk))), "Chunks geladen");
            Server.SetBlocks(parts);
            // ein Gerät am Strom oder Wasser kann schon angesprungen sein, bevor Anna es sieht: dieselbe Art in derselben Richtung zählt
            bool Stands(ushort seen, ushort id) => seen == id || Modern.KindAt(id) is not null && Modern.ItemOf(seen) == Modern.ItemOf(id) && Modern.FacingOf(seen) == Modern.FacingOf(id);
            Assert.True(Within(200, () => Stands(Anna.World.GetBlock(parts[^1].Pos), parts[^1].Id)), $"gebaut: {parts[^1].Id}, Anna sieht {Anna.World.GetBlock(parts[^1].Pos)}, Server hat {Block(parts[^1].Pos)}");
        }

        public ushort Block(BlockPos p) => Anna.World.GetBlock(p);
        public ItemStack[] Slots(BlockPos p) => Server.ContainerSlotsForTest(p);
        public int In(BlockPos p, ushort id) => Slots(p).Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count);
        public void Put(BlockPos p, int slot, ushort id, int count) => Server.PutInContainerForTest(p, slot, new ItemStack(id, count));
        public string Info(BlockPos p) => Server.FurnaceInfoForTest(p) ?? "";

        public void Hold(ushort item, int count)
        {
            Server.SetSlotForTest("Anna", 0, new ItemStack(item, count));
            Anna.SelectSlot(0);
            Assert.True(Within(200, () => Anna.Inventory[0].Id == item && Anna.Inventory[0].Count == count), "in der Hand");
        }

        public void Stand(BlockPos feet, double yaw = 0)
        {
            var to = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
            Anna.SendChat(FormattableString.Invariant($"/tp {to.X} {to.Y} {to.Z}"));
            Assert.True(Within(200, () => Server.PositionForTest("Anna") is { } p && (p - to).Length < 0.01), "steht dort");
            Anna.SendMove(to, (float)yaw, 0);
            Ticks(3);
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    /// <summary>
    /// Ein Feld mit Portal: Schienen längs X, das Feld nach Norden, <paramref name="width"/> Felder breit, <paramref name="rows"/> Reihen lang.
    /// Der Akku steht an der zweiten Schiene (bei einer Reihe am Schaltkasten), der Strom kommt also über die Schiene; am Ende der eigenen Schiene steht eine Truhe.
    /// </summary>
    private sealed class Farm(Game g, int width, int rows)
    {
        public readonly BlockPos Core = g.At.Offset(-1, 1, 7);
        public BlockPos Chest => Estate.At(Core, 0, rows, -1);
        public BlockPos Battery => Estate.At(Core, 0, System.Math.Min(1, rows - 1), -2);
        public BlockPos Plant(int row, int column) => Estate.At(Core, 0, row, column);

        public void Build(ushort plant, ushort soil, double charge = 1, bool chest = true)
        {
            var parts = new List<(BlockPos, ushort)>();
            for (int row = -1; row <= rows + 1; row++)
                for (int column = -3; column <= width + 1; column++)
                {
                    bool inner = row >= 0 && row < rows && column >= 0 && column < width;
                    parts.Add((Plant(row, column).Offset(0, -1, 0), inner ? soil : BlockIds.Stone));
                    for (int y = 1; y < Estate.Height; y++) parts.Add((Plant(row, column).Offset(0, y, 0), BlockIds.Air));
                    parts.Add((Plant(row, column), inner ? plant : BlockIds.Air));
                }
            for (int row = 0; row < rows; row++)
                foreach (int column in (int[])[-1, width]) parts.Add((Plant(row, column), BlockIds.FieldRail));
            parts.Add((Battery, BlockIds.Battery));
            if (chest) parts.Add((Chest, BlockIds.Chest));
            parts.Add((Core, BlockIds.FieldGantry));
            g.Build([.. parts]);
            g.Server.SetBatteryForTest(Battery, charge);
        }

        public int Count(ushort id) => Enumerable.Range(0, rows).Sum(row => Enumerable.Range(0, width).Count(column => g.Block(Plant(row, column)) == id));
        public GantryPose Pose => g.Server.GantryForTest(Core)?.Pose ?? default;
    }

    [Test]
    public static void GantryHarvestsSowsAndDelivers()
    {
        using var g = new Game();
        var farm = new Farm(g, 3, 2);
        farm.Build(Farming.Wheat.RipeStage, Soil.Farmland(2));
        g.Put(farm.Core, 0, ItemIds.WheatSeeds, 10);
        Assert.True(g.Within(20 * 40, () => farm.Count(Farming.Wheat.FirstStage) == 6), $"alles geerntet und nachgesät ({farm.Count(Farming.Wheat.FirstStage)} von 6): {g.Info(farm.Core)}");
        Assert.True(g.Info(farm.Core).Contains("3 × 2 Felder"), g.Info(farm.Core));
        Assert.True(g.Within(20 * 15, () => g.In(farm.Chest, ItemIds.Wheat) >= 6 * 5 && g.In(farm.Core, ItemIds.Wheat) == 0),
            $"die Ernte liegt in der Truhe ({g.In(farm.Chest, ItemIds.Wheat)} Korn): {g.Info(farm.Core)}");
        int wheat = g.In(farm.Chest, ItemIds.Wheat);
        Assert.True(wheat <= 6 * 7, $"so viel wie von Hand: {wheat} Korn aus 6 Pflanzen");
        Assert.True(g.In(farm.Core, ItemIds.WheatSeeds) is >= 4 and <= 16, "Samen bleiben im Vorrat");
        Assert.True(g.Within(20 * 5, () => g.Info(farm.Core).Contains("Bereit") && g.Server.GridAt(farm.Core) is { Want: Estate.IdleWatts }), $"danach steht es: {g.Info(farm.Core)}");
        Assert.True(g.Anna.Gantries.TryGetValue(farm.Core, out var view) && view.State.Width == 3, "das Spiel kennt das Portal");

        // Wer später kommt, sieht es auch; abgebaut verschwindet es und gibt seinen Vorrat heraus
        using var bert = GameClient.Connect("127.0.0.1", g.Server.Port, "Bert", TimeSpan.FromSeconds(10));
        Assert.True(g.Within(100, () => { bert.Poll(_ => { }); return bert.Gantries.ContainsKey(farm.Core); }), "der Neue sieht das Portal");
        g.Stand(Estate.At(farm.Core, 0, 1, -3));
        g.Anna.RequestBreak(farm.Core);
        Assert.True(g.Within(100, () => g.Anna.Gantries.Count == 0 && g.Server.GantryForTest(farm.Core) is null), "abgebaut ist es weg");
        Assert.True(g.Within(100, () => g.Server.LooseItemCount(ItemIds.WheatSeeds) + g.Anna.Inventory.CountOf(ItemIds.WheatSeeds) >= 4), "der Vorrat fällt heraus");
        Assert.True(Estate.HasStop(g.Block(farm.Plant(1, -1)), far: false), "die Schiene endet jetzt dort");
    }

    [Test]
    public static void GantryWaitsWithoutPowerSeedOrRoom()
    {
        using var g = new Game();
        var farm = new Farm(g, 3, 1);
        farm.Build(Farming.Carrot.RipeStage, Soil.Farmland(2), charge: 0, chest: false);
        g.Ticks(60);
        Assert.True(farm.Pose == default && farm.Count(Farming.Carrot.RipeStage) == 3, "ohne Strom steht es");
        Assert.True(g.Info(farm.Core).Contains("Zu wenig Strom"), g.Info(farm.Core));

        // Volle Erntefelder: Die Pflanzen bleiben stehen, nichts fällt auf den Boden
        for (int i = Estate.HarvestFrom; i < Estate.GantrySlots; i++) g.Put(farm.Core, i, ItemIds.StoneChunk, 64);
        g.Server.SetBatteryForTest(farm.Battery, 1);
        g.Ticks(80);
        Assert.True(farm.Count(Farming.Carrot.RipeStage) == 3 && g.Info(farm.Core).Contains("Ernte voll"), $"kein Platz: {g.Info(farm.Core)}");

        // Truhe dazu: erst abladen, dann ernten; ohne Saatgut säen nur, was die Ernte selbst hergab
        g.Build((farm.Chest, BlockIds.Chest));
        Assert.True(g.Within(20 * 30, () => farm.Count(Farming.Carrot.RipeStage) == 0), $"nach dem Abladen geht es weiter: {g.Info(farm.Core)}");
        Assert.True(g.In(farm.Chest, ItemIds.StoneChunk) > 0, "abgeladen");
        for (int slot = 0; slot < Estate.SeedSlots; slot++) g.Server.PutInContainerForTest(farm.Core, slot, ItemStack.Empty);
        g.Build((farm.Plant(0, 0), BlockIds.Air), (farm.Plant(0, 1), BlockIds.DeadCrop), (farm.Plant(0, 2), BlockIds.TallGrass));
        Assert.True(g.Within(20 * 15, () => g.Info(farm.Core).Contains("Kein Saatgut für Möhren")), g.Info(farm.Core));
        Assert.True(g.Block(farm.Plant(0, 0)) == BlockIds.Air && g.Block(farm.Plant(0, 1)) == BlockIds.DeadCrop, "ohne Saatgut bleibt alles, wie es ist");
        g.Put(farm.Core, 2, ItemIds.CarrotSeeds, 3);
        Assert.True(g.Within(20 * 20, () => farm.Count(Farming.Carrot.FirstStage) == 3), $"es weiß noch, was dort wuchs: {g.Info(farm.Core)}");
        Assert.True(g.In(farm.Core, ItemIds.CarrotSeeds) == 0, "drei Samen verbraucht");

        // Kälte: Der Greifer sät nicht in den Frost, nimmt Reifes aber noch mit
        g.Server.AirTemperatureForTest = -20;
        g.Put(farm.Core, 0, ItemIds.CarrotSeeds, 5);
        g.Build((farm.Plant(0, 1), Farming.Carrot.RipeStage));
        Assert.True(g.Within(20 * 15, () => g.Block(farm.Plant(0, 1)) == BlockIds.Air), "Reifes wird auch im Frost geerntet");
        g.Ticks(60);
        Assert.True(g.Block(farm.Plant(0, 1)) == BlockIds.Air && g.In(farm.Core, ItemIds.CarrotSeeds) >= 5, "gesät wird dann nicht");
    }

    [Test]
    public static void GantryFertilizesAndPicksPumpkins()
    {
        using var g = new Game();
        var farm = new Farm(g, 3, 1);
        farm.Build(Farming.Flax.FirstStage, Soil.Farmland(1));
        g.Build((farm.Plant(0, 1), Pumpkins.FruitRipe));
        g.Put(farm.Core, Estate.SeedSlots, ItemIds.Potash, 8);
        g.Put(farm.Core, Estate.SeedSlots + 1, ItemIds.BoneMeal, 8); // hilft Flachs nicht
        Assert.True(g.Within(20 * 20, () => g.In(farm.Chest, ItemIds.Pumpkin) == 1), $"Kürbis in der Truhe: {g.Info(farm.Core)}");
        Assert.True(g.Within(20 * 15, () => g.In(farm.Core, ItemIds.Potash) == 6), $"je Flachspflanze einmal Pottasche ({g.In(farm.Core, ItemIds.Potash)} übrig)");
        g.Ticks(60);
        Assert.True(g.In(farm.Core, ItemIds.Potash) == 6 && g.In(farm.Core, ItemIds.BoneMeal) == 8, "mehr braucht der Boden nicht");
        Assert.True(g.Server.SoilDetailsAt(farm.Plant(0, 0).Offset(0, -1, 0)) is { Pending.K: > 50 }, "das Mittel wirkt langsam, wie von Hand");
    }

    [Test]
    public static void GantryResumesAfterRestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos core;
            GantryPose left;
            int done;
            using (var g = new Game(dir))
            {
                var farm = new Farm(g, 3, 3);
                core = farm.Core;
                farm.Build(Farming.Wheat.RipeStage, Soil.Farmland(2));
                g.Put(core, 0, ItemIds.WheatSeeds, 20);
                Assert.True(g.Within(20 * 40, () => farm.Pose is { Along: > 0.3 and < 1.9 } p && p.Along != System.Math.Round(p.Along)), "unterwegs zwischen zwei Reihen");
                // Die Schiene gegenüber liegt schon im nächsten Chunk; ist er kurz nicht geladen, wartet das Portal, wo es steht
                Assert.True(g.Server.GantryAtTheEdgeForTest(core) is { } edge && edge.Before.Along > 0.2 && edge.After == edge.Before, "an der Ladegrenze springt es nicht zurück");
                g.Server.Stop();
                left = default;
                done = 0;
            }
            using (var g = new Game(dir))
            {
                var farm = new Farm(g, 3, 3);
                // Stelle und Feld aus demselben Takt: Auf einem vollen Rechner läuft es bis zur nächsten Zeile sonst ein ganzes Stück weiter
                Assert.True(g.Within(200, () =>
                {
                    if (g.Server.GantryForTest(core) is not { Field: not null } found) return false;
                    left = found.Pose;
                    return true;
                }), "das Portal ist wieder da");
                done = farm.Count(Farming.Wheat.FirstStage);
                Assert.True(left.Along > 0.2, $"es steht, wo es war, nicht wieder am Anfang ({left})");
                Assert.True(done is >= 1 and < 9, $"mitten in der Arbeit ({done} von 9)");
                Assert.True(g.Within(20 * 50, () => farm.Count(Farming.Wheat.FirstStage) == 9), $"und macht weiter: {g.Info(core)}");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void PlacingByHand()
    {
        using var g = new Game();
        var o = g.At.Offset(0, 0, 4);
        var parts = new List<(BlockPos, ushort)>();
        for (int z = -7; z <= 3; z++)
            for (int x = -3; x <= 5; x++)
                for (int y = 0; y <= 5; y++) parts.Add((o.Offset(x, y, z), y == 0 ? BlockIds.Stone : BlockIds.Air));
        g.Build([.. parts]);
        BlockPos Near(int x) => o.Offset(x, 1, 0);
        BlockPos Far(int x) => o.Offset(x, 1, -4);
        const double east = -System.Math.PI / 2;
        void Place(BlockPos p, int face = 2)
        {
            g.Anna.RequestPlace(p, face);
            g.Ticks(4);
        }
        g.Stand(o.Offset(0, 1, -2), east);
        g.Hold(BlockIds.FieldRail, 20);
        foreach (int x in (int[])[0, 1, 2]) { Place(Near(x)); Place(Far(x)); }
        Assert.True(Enumerable.Range(0, 3).All(x => Estate.RailAxis(g.Block(Near(x))) == 0 && Estate.RailAxis(g.Block(Far(x))) == 0), "Schienen längs der Blickrichtung");
        Assert.True(Estate.HasStop(g.Block(Near(2)), true) && !Estate.HasStop(g.Block(Near(1)), true), "Prellbock nur am Ende");
        g.Hold(BlockIds.FieldGantry, 3);
        Place(o.Offset(-2, 1, -2));
        Assert.Equal(BlockIds.Air, g.Block(o.Offset(-2, 1, -2)), "ohne Schiene kein Portal");
        g.Anna.UseBlock(Near(0));
        g.Ticks(4);
        Assert.Equal((ushort)BlockIds.FieldGantry, g.Block(Near(0)), "auf der Schiene, zum Feld nach Norden");
        Assert.True(g.Anna.Inventory.CountOf(BlockIds.FieldRail) == 1, "das Stück Schiene kommt zurück");
        g.Anna.UseBlock(Far(2));
        Place(Near(3));
        Assert.True(g.Anna.Inventory.CountOf(BlockIds.FieldGantry) == 2 && Estate.IsRail(g.Block(Far(2))) && g.Block(Near(3)) == BlockIds.Air, "nur eines je Schienenpaar");

        // Klimagerät: an die angeklickte Wand, sonst auf den Boden
        g.Build((o.Offset(3, 1, -2), BlockIds.Stone), (o.Offset(3, 2, -2), BlockIds.Stone));
        g.Hold(BlockIds.ClimateUnit, 5);
        g.Anna.RequestPlace(o.Offset(2, 2, -2), 1);
        g.Ticks(4);
        Assert.Equal(Estate.ClimateBlock(1, false, false, false), Off(g.Block(o.Offset(2, 2, -2))), "hängt an der Wand im Osten");
        g.Anna.RequestPlace(o.Offset(2, 1, -1), 2);
        g.Ticks(4);
        Assert.True(Estate.Standing(g.Block(o.Offset(2, 1, -1))), "steht am Boden");
        g.Build((o.Offset(3, 2, -2), BlockIds.Air));
        g.Stand(o.Offset(1, 1, -2), east);
        g.Build((o.Offset(3, 2, -2), BlockIds.Stone));
        g.Anna.RequestBreak(o.Offset(3, 2, -2));
        Assert.True(g.Within(60, () => g.Block(o.Offset(2, 2, -2)) == BlockIds.Air), "ohne Wand fällt es herunter");
        Assert.True(Estate.IsClimateUnit(g.Block(o.Offset(2, 1, -1))), "das stehende bleibt");
    }

    /// <summary>Dieselbe Kennung im Zustand „kühlt, aus“.</summary>
    private static ushort Off(ushort id) => Estate.ClimateBlock(Modern.FacingOf(id), Estate.Standing(id), false, false);

    /// <summary>Raum aus Granit mit einem Klimagerät und einer Tür nach Süden; <paramref name="roof"/> deckt ihn.</summary>
    internal static (BlockPos Room, BlockPos Unit, BlockPos Door) Chamber(Game g, ushort roof, double charge)
    {
        var o = g.At.Offset(0, 1, 2);
        var unit = o.Offset(0, 0, 0);
        var door = o.Offset(2, 0, 5);
        g.Build([.. Hall(o, 5, 3, 5, BlockIds.Granite, roof), (unit.Offset(-1, 0, 0), BlockIds.CableDuct), (unit.Offset(-2, 0, 0), BlockIds.Battery),
            (door, Doors.Make(BlockIds.WoodDoor, 2, false, false)), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 2, false, true)),
            (unit, Estate.ClimateBlock(0, standing: true, heats: false, on: false))]);
        g.Server.SetBatteryForTest(unit.Offset(-2, 0, 0), charge);
        return (o, unit, door);
    }

    [Test]
    public static void ClimateUnitCoolsHeatsAndUsesPower()
    {
        using var g = new Game(fireSpeed: 10);
        g.Server.AirTemperatureForTest = 22;
        var (o, unit, door) = Chamber(g, BlockIds.Granite, 1);
        Assert.True(g.Within(60, () => g.Server.ClimateAtForTest(o) is { IsRoom: true, Units: 1, Greenhouse: false }), "ein Raum mit einem Gerät");

        // Kühlraum: über das Fenster eingestellt
        g.Stand(o.Offset(1, 0, 1));
        g.Anna.UseBlock(unit);
        Assert.True(g.Within(60, () => g.Anna.Container is { Kind: ContainerKind.Climate }), "Fenster offen");
        g.Anna.ContainerSetting(SettingKey.ClimateTarget, -40);
        Assert.True(g.Within(60, () => g.Anna.Container is { Setting: Estate.MinTarget }), "nicht kälter als erlaubt");
        g.Anna.ContainerSetting(SettingKey.ClimateTarget, -5);
        var chest = o.Offset(3, 0, 0);
        g.Build((chest, BlockIds.Chest));
        Assert.True(g.Within(20 * 20, () => System.Math.Abs(g.Server.ClimateAtForTest(o).Air + 5) < 0.1), $"kühlt auf −5 °C: {g.Info(unit)}");
        ushort on = g.Block(unit);
        Assert.True(Modern.IsOn(on) && !Estate.Heats(on), "Lüfter läuft, Lämpchen blau");
        Assert.True(g.Server.StoreClimateAt(chest) is { Rate: var rate, Temperature: < -4 } && rate < Farming.PerishRate(Farming.CellarTemperature), "in der Truhe hält es länger als im Keller");
        double cold = g.Server.GridAt(unit)!.Value.Want;
        Assert.True(cold is > 30 and <= Estate.ClimateMaxWatts, $"Verbrauch {cold:0} W");
        Assert.True(g.Within(100, () => g.Server.BodyForTest("Anna") is { InRoom: true, Felt: < 0 }), "im Kühlraum friert man");
        Assert.True(g.Info(unit).Contains("−5 °C") && g.Info(unit).Contains("draußen 22 °C"), g.Info(unit));

        // Offene Tür: Die Kälte geht verloren, das Gerät ruht
        g.Build((door, Doors.Make(BlockIds.WoodDoor, 2, true, false)), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 2, true, true)));
        Assert.True(g.Within(20 * 8, () => g.Info(unit).Contains("Kein geschlossener Raum") && !Modern.IsOn(g.Block(unit))), $"Tür offen: {g.Info(unit)}");
        Assert.True(g.Within(20 * 8, () => g.Server.StoreClimateAt(chest)!.Value.Temperature is >= 22 and < 24), "wieder wie draußen, dazu das Licht durch die Tür");
        g.Build((door, Doors.Make(BlockIds.WoodDoor, 2, false, false)), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 2, false, true)));

        // Winter: dasselbe Gerät heizt
        g.Server.AirTemperatureForTest = -15;
        g.Anna.ContainerSetting(SettingKey.ClimateTarget, 21);
        Assert.True(g.Within(20 * 30, () => System.Math.Abs(g.Server.ClimateAtForTest(o).Air - 21) < 0.1), $"heizt auf 21 °C: {g.Info(unit)}");
        Assert.True(Modern.IsOn(g.Block(unit)) && Estate.Heats(g.Block(unit)), "Lämpchen orange");
        Assert.True(g.Within(100, () => g.Server.BodyForTest("Anna") is { Felt: > 18 }), "ein warmes Haus");

        // Strom weg: Es hält noch eine Weile und kühlt langsam aus
        g.Server.SetBatteryForTest(unit.Offset(-2, 0, 0), 0);
        g.Ticks(40);
        double soon = g.Server.ClimateAtForTest(o).Air;
        Assert.True(soon is > 10 and <= 21 && !Modern.IsOn(g.Block(unit)), $"nach zwei Sekunden noch {soon:0.0} °C");
        Assert.True(g.Within(20 * 60, () => g.Server.ClimateAtForTest(o).Air < soon - 5), "dann wird es kalt");
    }

    [Test]
    public static void ClimateSurvivesRestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos o;
            using (var g = new Game(dir, fireSpeed: 10))
            {
                (o, var unit, _) = Chamber(g, BlockIds.Granite, 1);
                g.Server.SetContainerSettingForTest(unit, 0, 0);
                g.Ticks(20);
                g.Stand(o.Offset(1, 0, 1));
                g.Anna.UseBlock(unit);
                Assert.True(g.Within(60, () => g.Anna.Container is { Kind: ContainerKind.Climate }), "Fenster offen");
                g.Anna.ContainerSetting(SettingKey.ClimateTarget, 0);
                Assert.True(g.Within(20 * 20, () => System.Math.Abs(g.Server.ClimateAtForTest(o).Air) < 0.1), "auf 0 °C");
                g.Server.SetBatteryForTest(unit.Offset(-2, 0, 0), 0);
                g.Server.Stop();
            }
            using (var g = new Game(dir, fireSpeed: 0.01))
            {
                g.Ticks(20);
                Assert.True(g.Within(100, () => g.Server.ClimateAtForTest(o) is { IsRoom: true, Units: 1 } r && r.Air < 3), $"noch kalt nach dem Laden ({g.Server.ClimateAtForTest(o)})");
                Assert.True(g.Info(o).Contains("Raum") && g.Slots(o).Length == 1, g.Info(o));
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void GreenhouseGrowsInWinter()
    {
        using var g = new Game(fireSpeed: 10);
        const double winter = -9;
        g.Server.AirTemperatureForTest = winter;
        var (o, unit, _) = Chamber(g, Pane, 0);
        // Ein Beet mit Wasser daneben, dasselbe draußen
        BlockPos inside = o.Offset(2, -1, 2), outside = o.Offset(-4, -1, 2);
        g.Build((outside.Offset(1, -1, 0), BlockIds.Stone), (outside.Offset(0, -1, 0), BlockIds.Stone), (outside.Offset(2, 0, 0), BlockIds.Stone), (outside.Offset(1, 0, 1), BlockIds.Stone), (outside.Offset(1, 0, -1), BlockIds.Stone),
            (inside.Offset(1, -1, 0), BlockIds.Stone), (inside.Offset(1, 0, 0), BlockIds.Water), (inside, Soil.Farmland(4)),
            (outside.Offset(1, 0, 0), BlockIds.Water), (outside, Soil.Farmland(4)));
        g.Build((inside.Offset(0, 1, 0), Farming.Wheat.FirstStage), (outside.Offset(0, 1, 0), Farming.Wheat.FirstStage));

        // Glas allein: fünf Grad wärmer
        Assert.True(g.Within(100, () => g.Server.ClimateAtForTest(o) is { Greenhouse: true } r && System.Math.Abs(r.Plant - (winter + Estate.GreenhouseWarmth)) < 0.6), $"unter Glas {g.Server.ClimateAtForTest(o)}");
        Assert.True(System.Math.Abs(g.Server.ClimateAtForTest(outside.Offset(0, 1, 0)).Plant - winter) < 1e-6, "draußen wie das Wetter");

        // Mit Strom hält das Gerät 20 °C, und der Dinkel wächst, während er draußen erfriert
        g.Server.SetBatteryForTest(unit.Offset(-2, 0, 0), 1);
        Assert.True(g.Within(20 * 20, () => g.Server.ClimateAtForTest(o).Plant > 19.5), $"geheizt: {g.Info(unit)}");
        Assert.True(g.Info(unit).Contains("Gewächshaus"), g.Info(unit));
        g.Server.AdvanceFarmlandForTest(inside, 24 * 20, winter);
        g.Server.AdvanceFarmlandForTest(outside, 24 * 20, winter);
        Assert.True(g.Within(60, () => g.Block(outside.Offset(0, 1, 0)) == BlockIds.DeadCrop), "draußen erfroren");
        Assert.True(Farming.CropOf(g.Block(inside.Offset(0, 1, 0))) == Farming.Wheat && g.Block(inside.Offset(0, 1, 0)) > Farming.Wheat.FirstStage, "im Gewächshaus gewachsen");
        Assert.True(g.Server.SoilDetailsAt(inside) is { Damage: 0 }, "ohne Schaden");
    }

    [Test]
    public static void PlantingSoilOnTheField()
    {
        using var g = new Game();
        var o = g.At.Offset(0, 0, 4);
        g.Build((o.Offset(0, 0, -1), BlockIds.Stone), (o.Offset(1, 0, 0), BlockIds.Stone), (o, BlockIds.PlantingSoil));
        g.Stand(o.Offset(0, 1, -1));
        g.Hold(ItemIds.FlintHoe, 1);
        g.Anna.UseBlock(o);
        Assert.True(g.Within(60, () => g.Block(o) == BlockIds.PlantingField), "gehackt wird Pflanzerde zu ihrem eigenen Acker");
        Assert.True(g.Server.SoilNutrientsAt(o) is { N: 150, P: 150, K: 150 }, $"frisch mit 150: {g.Server.SoilNutrientsAt(o)}");
        g.Hold(ItemIds.Fertilizer, 5);
        for (int i = 0; i < 3; i++) g.Anna.UseBlock(o);
        Assert.True(g.Within(60, () => g.Server.SoilDetailsAt(o) is { Pending.N: 120 }), "drei Gaben Kompost");
        g.Server.AdvanceFarmlandForTest(o, Farming.StepHours * 400, 15);
        Assert.True(g.Server.SoilNutrientsAt(o) is { N: > 185 and <= 200 }, $"gedüngt {g.Server.SoilNutrientsAt(o)}");
    }
}
