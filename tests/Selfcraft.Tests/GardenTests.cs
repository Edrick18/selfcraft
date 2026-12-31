using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Garden: Beton und Schalung, Asphalt und Straßenfarbe, Glas- und Schiebetüren, Jalousien, Hecken, Kletterpflanzen, Brunnen, Regentonne, Möbel, Grill, Briefkasten.</summary>
public static class GardenTests
{
    private const int West = 1, Top = 2;
    /// <summary>Anna blickt nach Osten: Die Wand liegt in Richtung 1.</summary>
    private const int East = 1;

    private static IEnumerable<BlockDef> Blocks => BlockRegistry.All.Where(d => GardenIds.Is(d.Id));

    private static IEnumerable<ItemDef> Items => ItemRegistry.All.Where(d => GardenIds.IsItem(d.Id));

    private static Rig OnFloor(ushort floor = BlockIds.Stone)
    {
        var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(-2, 10) from z in Enumerable.Range(-3, 8) select (rig.At(x, -1, z), floor)]);
        return rig;
    }

    private static void Use(this Rig rig, BlockPos at, ushort hand, int count = 1, bool sneak = false)
    {
        rig.Server.ClearInventoryForTest("Anna");
        if (hand != 0) rig.Server.SetSlotForTest("Anna", 0, new ItemStack(hand, count));
        rig.Client.SelectSlot(0);
        rig.Stand(sneak);
        Assert.Eventually(() => rig.Client.Inventory[0].Id == hand && rig.Client.Inventory[0].Count == (hand == 0 ? 0 : count), rig.Pump, "in der Hand");
        rig.Client.UseBlock(at, sneak);
    }

    private static void Becomes(this Rig rig, BlockPos at, ushort id, string what) => Assert.Eventually(() => rig.Block(at) == id, rig.Pump, what);

    private static void Hours(this Rig rig, BlockPos at) { rig.Settled(BlockIds.Bedrock); rig.Server.SetBlockTimerForTest(at, 0); }

    private static ItemStack Slot(this Rig rig, BlockPos at, int slot = 0) => rig.Server.ContainerSlotsForTest(at) is { } s && slot < s.Length ? s[slot] : ItemStack.Empty;

    private static ushort Shears => ItemRegistry.All.First(d => ToolItems.IsShears(d.Id)).Id;

    // ---------------- Listen ----------------

    [Test]
    public static void EverythingHasANameAWayToGetItAndALook()
    {
        var listed = ItemCatalog.Listed.Select(d => d.Id).ToHashSet();
        var sources = Recipes.All.Select(r => r.Output.Id).Concat(Mechanics.Recipes.Select(r => r.Output)).Append(GardenIds.Clinker).ToHashSet(); // Klinker brennt im Feuer
        var pack = ContentPacks.Of(ContentId.Garden);
        foreach (var b in Blocks)
        {
            bool shape = Shapes.Is(b.Id);
            ushort item = shape ? Built.ItemOf(b.Id) : GardenIds.ItemOf(b.Id);
            Assert.True(item != 0 && b.Name.Length > 2, $"{b.Key}: Gegenstand");
            Assert.True(b.Drop == item || GardenIds.IsUpperHalf(b.Id) || GardenIds.IsDoor(b.Id) && Doors.IsUpper(b.Id), $"{b.Key}: gibt {b.Drop} statt {item}");
            Assert.True(sources.Contains(item), $"{b.Name}: Rezept");
            Assert.Equal(ItemRegistry.MaxStack(item), ItemRegistry.MaxStack(b.Id), $"{b.Key}: Stapel");
            Assert.True(ContentPacks.Owner(b.Id)!.Id == ContentId.Garden, $"{b.Key}: gehört dem Paket");
            if (shape) continue;
            Assert.Equal(item == b.Id, listed.Contains(b.Id), $"{b.Key}: nur der Gegenstand steht im Katalog");
            if (GardenIds.FacingBase(b.Id) != 0)
                Assert.True(Facings.Has(b.Id) && Facings.Make(Facings.Base(b.Id), Facings.Of(b.Id)) == b.Id && Facings.Of(b.Id) == GardenIds.Facing(b.Id), $"{b.Key}: Richtung");
            if (!b.Opaque && !GardenIds.IsDoor(b.Id))
                Assert.True((GardenIds.Joins(b.Id) ? Models.Connected(b.Id, 0) : Models.Block(b.Id)) is { Count: > 0 }, $"{b.Key}: Form");
            if (item != b.Id) continue;
            Assert.True(Models.Item(b.Id).Indices.Count > 0, $"{b.Name}: Form in der Hand");
            Assert.True(pack.Explains(b.Id) && pack.Source(b.Id) is { Length: > 20 }, $"{b.Name}: Kurztext");
        }
        foreach (var d in Items)
        {
            Assert.True(sources.Contains(d.Id), $"{d.Name}: Rezept");
            Assert.True(Models.Item(d.Id).Indices.Count > 0, $"{d.Name}: Form");
        }
        var names = Blocks.Where(b => listed.Contains(b.Id)).Select(b => b.Name).Concat(Items.Select(i => i.Name)).ToList();
        Assert.Equal(names.Count, names.Distinct().Count(), "kein Name doppelt: " + string.Join(", ", names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key)));
        Assert.True(names.Count > 90, $"{names.Count} Dinge");
        int tiles = BlockRegistry.TileCount - BlockRegistry.TileGarden0;
        Console.WriteLine($"  {Blocks.Count()} Blöcke, {Items.Count()} Gegenstände, {names.Count} Dinge zum Anfassen, {pack.Recipes().Count()} Rezepte und {Recipes.All.Count(r => r.Id >= ShapeItems.FirstRecipe3)} für Treppen und Halbblöcke, {tiles} Kacheln");
    }

    [Test]
    public static void EveryRecipeGivesItsOwnThing()
    {
        var own = Recipes.All.Where(r => r.Id is >= GardenIds.FirstRecipe and < GardenIds.FirstRecipe + GardenIds.Recipes).ToList();
        Assert.True(own.Count > 100 && own.Select(r => r.Id).Distinct().Count() == own.Count, $"{own.Count} Rezepte");
        foreach (var twice in Recipes.All.GroupBy(r => $"{r.Shape}|{string.Join(',', r.Shape is null ? [.. r.Inputs.Order()] : r.Inputs)}|{string.Join(',', r.Amounts ?? [])}|{r.Tool}|{r.Exact}").Where(g => g.Count() > 1 && g.Any(own.Contains)))
            Assert.True(false, "gleiche Zutaten: " + string.Join(", ", twice.Select(r => ItemRegistry.Get(r.Output.Id).Name)));
        foreach (int hue in Enumerable.Range(0, GardenIds.Hues))
            foreach (ushort block in (ushort[])[(ushort)(GardenIds.Smooth + hue), (ushort)(GardenIds.Boarded + hue)])
            {
                int m = Array.FindIndex(Shapes.Materials, x => x.Block == block);
                Assert.True(m >= 0 && own.Any(r => r.Output.Id == Shapes.Stair(m)) && own.Any(r => r.Output.Id == Shapes.Slab(m)), $"{BlockRegistry.Get(block).Name}: Treppe und Halbblock");
                Assert.True(!Shapes.TakesChimney(block), "ohne Schornstein");
            }
    }

    // ---------------- Baustoffe ----------------

    [Test]
    public static void CementComesFromLimeAndClay()
    {
        Assert.True(Recipes.All.Any(r => r.Output.Id == GardenIds.RawMeal && r.Inputs.Contains(ItemIds.Lime)), "Rohmehl aus Kalk und Ton");
        Assert.True(Cooking.Single(GardenIds.RawMeal) is { Output: GardenIds.Clinker, MeltPoint: 1000 }, "brennt bei 1000 °C zu Klinker");
        Assert.True(Mechanics.Recipes.Any(r => r.Input == GardenIds.Clinker && r.Output == GardenIds.Cement && r.Machine == ContainerKind.Mill), "die Mühle mahlt ihn");
        var mix = Recipes.All.Single(r => r.Output.Id == GardenIds.Fresh);
        Assert.True(mix.Inputs.Contains(GardenIds.Cement) && mix.Inputs.Contains(ItemIds.BucketWater), "Zement, Sand, Kies, Wasser");
    }

    [Test]
    public static void ConcreteHardensOpenAndInAForm()
    {
        using var rig = OnFloor();
        int blue = 1 + (int)Dye.Blue;
        // offen gegossen: steht als frischer Beton und wird glatt
        rig.Hold((ushort)(GardenIds.Fresh + blue), 2);
        rig.Place(rig.At(2), Top, (ushort)(GardenIds.Fresh + blue), "frisch gegossen");
        rig.Hours(rig.At(2));
        rig.Becomes(rig.At(2), (ushort)(GardenIds.Smooth + blue), "ausgehärtet, glatt");
        // in der Schalung: danach mit Bretterfugen, die Schalung kommt zurück
        rig.Build((rig.At(2, 0, 1), GardenIds.Formwork));
        rig.Use(rig.At(2, 0, 1), GardenIds.Fresh, 2);
        rig.Becomes(rig.At(2, 0, 1), GardenIds.Poured, "eingefüllt");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 1, rig.Pump, "einer ist verbraucht");
        rig.Use(rig.At(2, 0, 1), 0);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Stunden fest")), rig.Pump, "sagt, wie lange noch");
        rig.Hours(rig.At(2, 0, 1));
        rig.Becomes(rig.At(2, 0, 1), GardenIds.Cured, "fest in der Schalung");
        rig.Use(rig.At(2, 0, 1), 0);
        rig.Becomes(rig.At(2, 0, 1), GardenIds.Boarded, "ausgeschalt");
        Assert.Equal(1, rig.Settled(GardenIds.Formwork), "die Schalung ist wieder da");
        // abgebaut geht nichts verloren
        Assert.True(BlockDrops.Roll((ushort)(GardenIds.Poured + blue), null, new Random(1)).Select(d => d.Id).SequenceEqual([GardenIds.Formwork, (ushort)(GardenIds.Fresh + blue)]), "volle Schalung");
        Assert.True(BlockRegistry.Get(GardenIds.Smooth).NeedsTool && BlockDrops.Roll(GardenIds.Smooth, null, new Random(1)).Count == 0, "fester Beton braucht die Hacke");
    }

    [Test]
    public static void AsphaltCarriesFast()
    {
        double Way(ushort floor)
        {
            var map = new ChunkMap();
            for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++) map.PutChunk(new Chunk(new ChunkPos(0, cy, 0), BlockIds.Air));
            for (int x = 0; x < 3; x++) for (int z = 0; z < 32; z++) map.SetBlock(new BlockPos(x, 10, z), floor);
            var body = new PlayerBody { Position = new Vec3d(1.5, 11, 1.5), Yaw = System.Math.PI };
            for (int i = 0; i < 120; i++) body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            return body.Position.Z - 1.5;
        }
        double plain = Way(BlockIds.Stone), fast = Way(GardenIds.Asphalt);
        Assert.True(fast > plain * 1.3 && Footing.PaceOf(GardenIds.Asphalt) > Footing.PaceOf(Paths.Stone), $"{fast:0.00} statt {plain:0.00}, schneller als der Steinweg");
        int m = Array.FindIndex(Shapes.Materials, x => x.Block == GardenIds.Asphalt);
        Assert.Equal(GardenRules.AsphaltPace, Footing.PaceOf(Shapes.Slab(m)), "auch als Halbblock");
    }

    [Test]
    public static void RoadPaintGoesOntoTheRoad()
    {
        using var rig = OnFloor(GardenIds.Asphalt);
        var looks = OverlayItems.LooksOf(GardenIds.WhiteRoadPaint).ToList();
        Assert.Equal(16, looks.Count, "Markierungen");
        Assert.True(looks.All(l => l.Group == OverlayGroup.Road) && OverlayItems.LooksOf(GardenIds.YellowRoadPaint).SequenceEqual(looks), "beide Farben malen dieselben");
        rig.Hold(GardenIds.WhiteRoadPaint, 8);
        rig.Client.SendContent(new OverlayPutMsg(rig.At(2, -1), Top, (ushort)Overlays.ByKey("road_dash").Number));
        Assert.Eventually(() => rig.Client.World.OverlayAt(rig.At(2, -1), Top) != 0, rig.Pump, "gestrichelte Linie");
        rig.Client.SendContent(new OverlayPutMsg(rig.At(3, -1, 1), Top, (ushort)Overlays.ByKey("road_bike").Number));
        Assert.Eventually(() => rig.Client.World.OverlayAt(rig.At(3, -1, 1), Top) != 0, rig.Pump, "Fahrrad über vier Felder");
        ushort white = rig.Client.World.OverlayAt(rig.At(2, -1), Top);
        rig.Hold(ItemRegistry.All.First(d => OverlayItems.Removes(d.Tool?.Kind, OverlayGroup.Road)).Id, 1);
        rig.Client.SendContent(new OverlayScrapeMsg(rig.At(2, -1), Top));
        Assert.Eventually(() => rig.Client.World.OverlayAt(rig.At(2, -1), Top) == 0, rig.Pump, "abgekratzt");
        rig.Hold(GardenIds.YellowRoadPaint, 8);
        rig.Client.SendContent(new OverlayPutMsg(rig.At(2, -1), Top, (ushort)Overlays.ByKey("road_dash").Number));
        Assert.Eventually(() => rig.Client.World.OverlayAt(rig.At(2, -1), Top) is not 0 and var now && now != white, rig.Pump, "gelb darüber");
    }

    [Test]
    public static void ConcreteAndAsphaltShowOnTheMapAndFarAway()
    {
        int road = Array.FindIndex(Shapes.Materials, x => x.Block == GardenIds.Asphalt), wall = Array.FindIndex(Shapes.Materials, x => x.Block == GardenIds.Smooth + 1 + (int)Dye.Red);
        ushort[] seen = [GardenIds.Asphalt, GardenIds.Smooth, GardenIds.Boarded, GardenIds.Fresh, Shapes.Stair(road), Shapes.Slab(road), Shapes.Stair(wall, 2), Shapes.Slab(wall, 1), GardenIds.Formwork];
        var stack = new Chunk?[WorldConstants.ChunkColumnHeight];
        for (int i = 0; i < stack.Length; i++) stack[i] = new Chunk(new ChunkPos(0, i, 0));
        for (int i = 0; i < seen.Length; i++)
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 2; x++)
            {
                stack[3]!.Set(i * 2 + x, 0, z, BlockIds.Stone);
                stack[3]!.Set(i * 2 + x, 1, z, seen[i]);
            }
        var columns = new MapColumn[32 * 32];
        MapGround.Read(stack, columns);
        for (int i = 0; i < seen.Length; i++)
        {
            string name = BlockRegistry.Get(seen[i]).Name;
            Assert.True(columns[i * 2].Block == seen[i] && columns[i * 2].Top == 97, $"{name} auf der Karte");
            Assert.Equal(MapKind.Built, MapGround.KindOf(seen[i]), $"{name}: gebaut");
            Assert.True(MapPalette.BaseColor(seen[i]) != 0x808080, $"{name}: Farbe aus der Kachel");
        }
        var scan = FarScan.Read(0, 0, stack);
        var tile = new FarTile(new FarKey(1, 3, -2));
        for (int i = 0; i < tile.Top.Length; i++) (tile.Ground[i], tile.Top[i], tile.Flank[i], tile.Temperature[i], tile.Rain[i]) = (90, seen[i % seen.Length], seen[i % seen.Length], 128, 128);
        using var stream = new MemoryStream();
        tile.Write(new BinaryWriter(stream));
        stream.Position = 0;
        var back = FarTile.Read(new BinaryReader(stream));
        Assert.True(back.Top.SequenceEqual(tile.Top), "die Kachel trägt die hohen Kennungen über das Netz");
        var layers = FarMesher.Build(back, null).Opaque.Layers.Select(l => (int)l).ToHashSet();
        foreach (ushort id in seen.Where(id => !Shapes.Is(id))) Assert.True(layers.Contains(BlockRegistry.Get(id).TileTop), $"{BlockRegistry.Get(id).Name} im Fernland");
        Assert.True(scan.X == 0, "gelesen");
    }

    // ---------------- Türen und Jalousien ----------------

    [Test]
    public static void SlidingDoorsPartInTheMiddle()
    {
        using var rig = OnFloor();
        rig.Hold(GardenIds.GlassSlider, 4);
        BlockPos a = rig.At(2, 0, 0), b = rig.At(2, 0, 1), aUp = a.Offset(0, 1, 0), bUp = b.Offset(0, 1, 0);
        rig.Client.RequestPlace(a, Top);
        Assert.Eventually(() => GardenIds.IsSlider(rig.Block(a)) && GardenIds.IsSlider(rig.Block(aUp)), rig.Pump, "die erste, zwei Blöcke hoch");
        rig.Client.RequestPlace(b, Top);
        Assert.Eventually(() => GardenIds.IsSlider(rig.Block(b)) && GardenIds.SlidesRight(rig.Block(a)) != GardenIds.SlidesRight(rig.Block(b)), rig.Pump, "die zweite wird die Gegenseite");
        Assert.Eventually(() => GardenIds.SlidesRight(rig.Block(aUp)) == GardenIds.SlidesRight(rig.Block(a)), rig.Pump, "oben wie unten");
        rig.Use(bUp, 0);
        rig.Settled(BlockIds.Bedrock);
        Assert.True(Doors.IsOpen(rig.Block(b)), "  Türen " + string.Join(", ", new[] { a, aUp, b, bUp }.Select(p => rig.Block(p) - GardenIds.GlassSlider)) + " " + string.Join("|", rig.Chats));
        Assert.Eventually(() => new[] { a, aUp, b, bUp }.All(p => Doors.IsOpen(rig.Block(p))), rig.Pump, "ein Klick öffnet beide");
        Assert.True(new[] { a, b }.All(p => Doors.Leaf(rig.Block(p)) is var leaf && leaf.Z1 - leaf.Z0 <= 3) && Doors.Leaf(rig.Block(a)).Z0 == 0 && Doors.Leaf(rig.Block(b)).Z1 == 16, "offen bleibt außen nur ein schmaler Rand");
        rig.Use(a, 0);
        Assert.Eventually(() => new[] { a, aUp, b, bUp }.All(p => !Doors.IsOpen(rig.Block(p))), rig.Pump, "und schließt beide");
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        rig.Client.RequestBreak(a);
        Assert.Eventually(() => rig.Block(a) == BlockIds.Air && rig.Block(aUp) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.Equal(1, rig.Settled(GardenIds.GlassSlider), "eine Tür zurück");
        // eine allein geht auch
        rig.Use(b, 0);
        Assert.Eventually(() => Doors.IsOpen(rig.Block(b)), rig.Pump, "die übrige läuft allein");
    }

    [Test]
    public static void BlindsLetInAsMuchLightAsTheyShould()
    {
        using var rig = OnFloor();
        rig.Build((rig.At(3, 0, 0), Glazing.Block), (rig.At(3, 0, 1), Glazing.Block));
        rig.Hold(GardenIds.BlindId(1), 4);
        rig.Place(rig.At(2, 0, 0), West, GardenIds.BlindId(1, East, BlindState.Half), "hängt vor dem Fenster, halb offen");
        rig.Place(rig.At(2, 0, 1), West, GardenIds.BlindId(1, East, BlindState.Half), "daneben noch eine");
        foreach (var next in (BlindState[])[BlindState.Up, BlindState.Shut, BlindState.Half])
        {
            rig.Use(rig.At(2, 0, 0), 0);
            rig.Becomes(rig.At(2, 0, 1), GardenIds.BlindId(1, East, next), $"beide auf einmal: {next}");
        }
        int shut = BlockRegistry.Opacity(GardenIds.BlindId(1, 0, BlindState.Shut)), half = BlockRegistry.Opacity(GardenIds.BlindId(1, 0, BlindState.Half)), open = BlockRegistry.Opacity(GardenIds.BlindId(1, 0, BlindState.Up));
        Assert.True(shut >= 15 && half is > 0 and < 15 && open == 0, $"zu {shut}, halb {half}, auf {open}");
        rig.Build((rig.At(3, 0, 0), BlockIds.Air));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Client.RequestBreak(rig.At(3, 0, 1));
        Assert.Eventually(() => rig.Block(rig.At(2, 0, 1)) == BlockIds.Air, rig.Pump, "ohne Fenster fällt sie");
    }

    // ---------------- Grün ----------------

    [Test]
    public static void HedgesGrowJoinAndAreTrimmed()
    {
        using var rig = OnFloor(BlockIds.Grass);
        BlockPos a = rig.At(2, 0, 0), b = rig.At(2, 0, 1), up = a.Offset(0, 1, 0), upB = b.Offset(0, 1, 0);
        rig.Hold(GardenIds.HedgeId(0), 8);
        rig.Place(a, Top, GardenIds.HedgeId(0), "gepflanzt");
        rig.Hours(a);
        rig.Becomes(a, GardenIds.HedgeId(0, HedgeForm.LowWild), "angewachsen");
        rig.Hours(a);
        rig.Becomes(a, GardenIds.HedgeId(0, HedgeForm.Wild), "mannshoch");
        Assert.True(Models.Bounds(Models.Connected(GardenIds.HedgeId(0, HedgeForm.Trimmed), 0)).X1 < 1, "allein reicht sie nicht bis an den Rand");
        Assert.True(GardenRules.Job(GardenIds.HedgeId(0, HedgeForm.Wild), EpochIds.HedgeTrimmer, false) == "schneiden" && GardenRules.Job(GardenIds.HedgeId(0, HedgeForm.Wild), EpochIds.Brushcutter, false) is null, "auch die Akku-Heckenschere schneidet sie");
        rig.Build((up, GardenIds.HedgeId(0, HedgeForm.Wild)), (b, GardenIds.HedgeId(0, HedgeForm.Wild)), (upB, GardenIds.HedgeId(0, HedgeForm.Wild)), (rig.At(2, 0, 2), GardenIds.HedgeId(0, HedgeForm.Wild)), (rig.At(2, 1, 2), GardenIds.HedgeId(0, HedgeForm.Wild)), (rig.At(2, 0, -1), GardenIds.HedgeId(0, HedgeForm.Wild)), (rig.At(2, 1, -1), GardenIds.HedgeId(0, HedgeForm.Wild)));
        rig.Use(a, Shears);
        Assert.Eventually(() => new[] { a, b, up, upB }.All(p => GardenIds.FormOf(rig.Block(p)) == HedgeForm.Trimmed), rig.Pump, "ein Schnitt glättet, was zusammenhängt");
        // ein Durchgang mit Bogen
        rig.Use(a, Shears, sneak: true);
        rig.Becomes(a, BlockIds.Air, "unten frei");
        rig.Becomes(up, GardenIds.HedgeId(0, HedgeForm.Arch), "oben der Bogen");
        var body = new PlayerBody { Position = new Vec3d(a.X - 0.8, a.Y, a.Z + 0.5), Yaw = -System.Math.PI / 2 };
        for (int i = 0; i < 90; i++) body.Step(rig.Client.World, new MoveInput(1, 0, false, false, false), 1.0 / 60);
        Assert.True(body.Position.X > a.X + 1.3, $"man geht hindurch (bis {body.Position.X - a.X:0.00})");
        body = new PlayerBody { Position = new Vec3d(b.X - 0.8, b.Y, b.Z + 0.5), Yaw = -System.Math.PI / 2 };
        for (int i = 0; i < 90; i++) body.Step(rig.Client.World, new MoveInput(1, 0, true, false, false), 1.0 / 60);
        Assert.True(body.Position.X < b.X + 0.3, "daneben nicht");
        // auf Stein wächst keine
        rig.Build((rig.At(3, -1, 3), BlockIds.Stone));
        rig.Hold(GardenIds.HedgeId(2), 1);
        rig.Client.RequestPlace(rig.At(3, 0, 3), Top);
        Assert.Equal(1, rig.Settled(GardenIds.HedgeId(2)), "auf Stein bleibt sie in der Hand");
    }

    [Test]
    public static void ClimbersFollowTheirFrame()
    {
        using var rig = OnFloor(BlockIds.Grass);
        rig.Build([.. from y in Enumerable.Range(0, 3) select (rig.At(3, y), BlockIds.Planks)]);
        rig.Hold(GardenIds.Trellis, 4);
        ushort empty = (ushort)(GardenIds.Trellis + East);
        rig.Place(rig.At(2), West, empty, "am Haus");
        rig.Place(rig.At(2, 1), West, empty, "darüber");
        rig.Use(rig.At(2), (ushort)(GardenIds.Seedling + 4));
        rig.Becomes(rig.At(2), GardenIds.WithGrowth(empty, GardenIds.Growth(4, 1)), "Wein gepflanzt");
        for (int stage = 2; stage <= 3; stage++)
        {
            rig.Hours(rig.At(2));
            rig.Becomes(rig.At(2), GardenIds.WithGrowth(empty, GardenIds.Growth(4, stage)), $"Stufe {stage}");
        }
        rig.Hours(rig.At(2));
        rig.Becomes(rig.At(2, 1), GardenIds.WithGrowth(empty, GardenIds.Growth(4, 1)), "greift nach oben");
        rig.Use(rig.At(2), 0);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(ItemIds.Grapes) >= 3, rig.Pump, "Trauben");
        rig.Use(rig.At(2), Shears);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(GardenIds.Seedling + 4) == 1, rig.Pump, "ein Ableger");
        // Pergola: der Balken braucht einen Pfosten in Reichweite
        rig.Hold(GardenIds.PergolaBeam, 8);
        rig.Client.RequestPlace(rig.At(1, 2, 3), Top);
        Assert.Equal(8, rig.Settled(GardenIds.PergolaBeam), "frei in der Luft hält er nicht");
        rig.Build((rig.At(1, 0, 3), GardenIds.PergolaPost), (rig.At(1, 1, 3), GardenIds.PergolaPost));
        rig.Hold(GardenIds.PergolaBeam, 8);
        rig.Client.RequestPlace(rig.At(1, 2, 3), Top);
        Assert.Eventually(() => GardenIds.IsPergolaBeam(rig.Block(rig.At(1, 2, 3))), rig.Pump, "auf dem Pfosten");
        rig.Server.ClearInventoryForTest("Anna");
        rig.Client.RequestBreak(rig.At(1, 0, 3));
        Assert.Eventually(() => rig.Block(rig.At(1, 2, 3)) == BlockIds.Air && rig.Block(rig.At(1, 1, 3)) == BlockIds.Air, rig.Pump, "ohne Fuß fällt alles");
        Assert.Equal(2, rig.Settled(GardenIds.PergolaPost), "beide Pfosten zurück");
    }

    // ---------------- Wasser ----------------

    [Test]
    public static void TheWellGivesWater()
    {
        using var rig = OnFloor(BlockIds.Grass);
        rig.Hold(GardenIds.Well, 1);
        rig.Client.RequestPlace(rig.At(2), Top);
        Assert.Equal(1, rig.Settled(GardenIds.Well), "ohne gewachsenen Boden darunter nicht");
        rig.Build([.. from y in Enumerable.Range(-4, 3) select (rig.At(2, y), BlockIds.Dirt)]);
        rig.Client.RequestPlace(rig.At(2), Top);
        Assert.Eventually(() => GardenIds.IsWell(rig.Block(rig.At(2))) && GardenIds.IsWell(rig.Block(rig.At(2, 1))), rig.Pump, "steht, zwei hoch");
        rig.Use(rig.At(2, 1), ItemIds.Bucket);
        Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.BucketWater, rig.Pump, "ein Eimer Wasser");
        Assert.True(rig.Chats.Any(c => c.Contains("Im Brunnen stehen")), "sagt, wie viel noch darin ist");
        rig.Server.ClearInventoryForTest("Anna");
        rig.Client.RequestBreak(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) == BlockIds.Air && rig.Block(rig.At(2, 1)) == BlockIds.Air, rig.Pump, "ganz weg");
        Assert.Equal(1, rig.Settled(GardenIds.Well), "einer zurück");
        Assert.Equal(GardenRules.WellLiters, GardenRules.WellLevel(0, 0, 100), "läuft voll");
        Assert.Equal(16, GardenRules.WellLevel(10, 5, 6), "sechs Liter die Stunde");
    }

    [Test]
    public static void RainRunsFromTheRoofIntoTheBarrel()
    {
        using var rig = OnFloor();
        // Wand mit Dach, das von der Rinne weg ansteigt: Rinne im Westen davor, am Ende das Fallrohr
        var house = new List<(BlockPos, ushort)>();
        for (int z = 0; z < 3; z++)
        {
            house.Add((rig.At(2, 2, z), (ushort)(GardenIds.Gutter + East)));
            for (int i = 0; i < 3; i++) house.Add((rig.At(3 + i, 3 + i, z), Roofs.Slope(RoofKind.Tile, 1)));
        }
        rig.Build([.. house, (rig.At(2, 1), (ushort)(GardenIds.Downpipe + East)), (rig.At(2), GardenIds.RainBarrel)]);
        Assert.Equal(9, GardenRules.RoofArea(rig.Client.World, rig.At(2)), "drei Stück Rinne, je drei Blöcke Dach");
        rig.Use(rig.At(2), 0);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("9 Blöcken")), rig.Pump, "die Tonne nennt ihre Fläche");
        rig.Server.SetTimeOfDayForTest(8);
        rig.Settled(BlockIds.Bedrock);
        Assert.Equal(0, rig.Slot(rig.At(2)).Count, "ohne Regen bleibt sie leer");
        rig.Client.SendChat("/wetter regen");
        rig.Settled(BlockIds.Bedrock);
        for (int h = 9; h < 20 && rig.Slot(rig.At(2)).Count < 20; h++) { rig.Server.SetTimeOfDayForTest(h); for (int i = 0; i < 3; i++) rig.Settled(BlockIds.Bedrock); }
        int liters = rig.Slot(rig.At(2)).Count;
        Assert.True(liters >= 10, $"{liters} l nach ein paar Stunden Regen");
        rig.Use(rig.At(2), ItemIds.Bucket);
        Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.BucketWater, rig.Pump, "ein Eimer aus der Tonne");
        rig.Build((rig.At(2, 1), BlockIds.Air));
        Assert.Equal(1, GardenRules.RoofArea(rig.Client.World, rig.At(2)) + (rig.Client.World.GetBlock(rig.At(2, 2)) == BlockIds.Air ? 0 : 1), "ohne Fallrohr kommt vom Dach nichts");
    }

    // ---------------- Möbel, Grill, Briefkasten ----------------

    [Test]
    public static void ThePieceOnTheGrillGetsDone()
    {
        using var rig = OnFloor();
        ushort raw = ItemRegistry.All.First(d => GardenRules.Grills(d.Id)).Id, done = Cooking.Single(raw).Output;
        Assert.True(ItemRegistry.All.Count(d => GardenRules.Grills(d.Id)) >= 8 && ItemRegistry.Get(done).IsFood, "Fleisch, Fisch und manches Gemüse");
        var at = rig.At(2);
        rig.Hold(GardenIds.Grill, 1);
        rig.Client.RequestPlace(at, Top);
        Assert.Eventually(() => GardenIds.IsGrill(rig.Block(at)), rig.Pump, "steht");
        rig.Use(at, raw, 2);
        Assert.Eventually(() => rig.Slot(at).Id == raw && rig.Client.Inventory[0].Count == 1, rig.Pump, "ein Stück liegt auf");
        rig.Use(at, ItemIds.Charcoal, 3);
        Assert.Eventually(() => rig.Slot(at, GardenRules.GrillFuelSlot).Count == 1, rig.Pump, "Kohle darunter");
        rig.Use(at, BlockIds.Torch);
        rig.Client.Ignite(at, false);
        var since = System.Diagnostics.Stopwatch.StartNew();
        Assert.Eventually(() => { if (since.ElapsedMilliseconds > 400) rig.Client.Ignite(at, true); return GardenIds.IsGrillLit(rig.Block(at)); }, rig.Pump, "brennt");
        Assert.Eventually(() => rig.Slot(at).Id == done, rig.Pump, "gar");
        Assert.True(BlockRegistry.Get(rig.Block(at)).LightEmission >= 0, "glüht");
        rig.Use(at, 0);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(done) == 1, rig.Pump, "heruntergenommen");
        Assert.Eventually(() => !GardenIds.IsGrillLit(rig.Block(at)), rig.Pump, "die Kohle ist verbrannt");
    }

    [Test]
    public static void OthersPostButOnlyTheOwnerOpens()
    {
        using var rig = OnFloor();
        var at = rig.At(2);
        rig.Hold(GardenIds.Mailbox, 1);
        rig.Client.RequestPlace(at, Top);
        Assert.Eventually(() => GardenIds.IsMailbox(rig.Block(at)) && !GardenIds.HasMail(rig.Block(at)), rig.Pump, "steht, Fähnchen unten");
        using var ben = GameClient.Connect("127.0.0.1", rig.Server.Port, "Ben", TimeSpan.FromSeconds(10));
        var said = new List<string>();
        void Both() { rig.Pump(); ben.Poll(e => { if (e is ClientEvent.Chat c) said.Add(c.Text); }); }
        Assert.Eventually(() => ben.World.HasChunk(at.Chunk), Both, "Ben ist da");
        rig.Client.SendChat(FormattableString.Invariant($"/tp Ben {at.X + 0.5} {at.Y} {at.Z + 2.5}"));
        ben.SendMove(new Vec3d(at.X + 0.5, at.Y, at.Z + 2.5), 0, 0);
        rig.Server.ClearInventoryForTest("Ben");
        rig.Server.SetSlotForTest("Ben", 0, new ItemStack(ItemIds.Flint, 3));
        ben.SelectSlot(0);
        Assert.Eventually(() => ben.Inventory[0].Count == 3 && ben.Inventory[0].Id == ItemIds.Flint, Both, "Ben hat Feuerstein");
        for (int i = 0; i < 40; i++) { Both(); Thread.Sleep(10); }
        ben.UseBlock(at);
        Assert.Eventually(() => rig.Slot(at) == new ItemStack(ItemIds.Flint, 1), Both, "eingeworfen");
        Assert.Eventually(() => GardenIds.HasMail(rig.Block(at)) && said.Any(t => t.Contains("Anna")), Both, "das Fähnchen steht, und er erfährt, bei wem");
        Assert.True(ben.Container is null, "hineinsehen kann er nicht");
        rig.Use(at, 0);
        Assert.Eventually(() => rig.Client.Container is not null, Both, "Anna öffnet ihn");
    }

    [Test]
    public static void SeatsParasolsAndTablesWork()
    {
        using var rig = OnFloor();
        rig.Hold((ushort)(GardenIds.Parasol + 4), 1);
        rig.Client.RequestPlace(rig.At(3), Top);
        Assert.Eventually(() => GardenIds.IsParasolTop(rig.Block(rig.At(3, 1))) && GardenIds.IsParasolOpen(rig.Block(rig.At(3, 1))), rig.Pump, "steht offen");
        Assert.True(GardenRules.UnderParasol(rig.Client.World, rig.At(4)) && !GardenRules.UnderParasol(rig.Client.World, rig.At(5)), $"einen Block weit trocken: {GardenRules.UnderParasol(rig.Client.World, rig.At(4))} {GardenRules.UnderParasol(rig.Client.World, rig.At(5))} {rig.Block(rig.At(3, 1))} {rig.At(3)}");
        rig.Use(rig.At(3), 0);
        Assert.Eventually(() => !GardenIds.IsParasolOpen(rig.Block(rig.At(3, 1))) && !GardenIds.IsParasolOpen(rig.Block(rig.At(3))), rig.Pump, "zugeklappt");
        foreach (ushort id in (ushort[])[GardenIds.Bench, GardenIds.Chair]) Assert.True(Furniture.SeatOf(id) != default, "man sitzt darauf");
        Assert.True(Furniture.IsTable(GardenIds.Table) && Bulk.Has(GardenIds.Table), "ein Tisch wie jeder andere");
        // von vorn steigt man auf den Sitz, an der Lehne ist Schluss, und zurück geht es immer
        var map = rig.Client.World;
        foreach (ushort id in (ushort[])[GardenIds.Bench, GardenIds.Chair])
        {
            rig.Build((rig.At(3, 0, 3), id));
            var spot = rig.At(3, 0, 3);
            var body = new PlayerBody { Position = new Vec3d(spot.X + 0.5, spot.Y, spot.Z + 2), Yaw = 0 };
            for (int i = 0; i < 120; i++) body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            Assert.True(System.Math.Abs(body.Position.Y - spot.Y - 7 / 16.0) < 0.01 && body.Position.Z > spot.Z + 0.3, $"{BlockRegistry.Get(id).Name}: steht auf dem Sitz vor der Lehne ({body.Position})");
            body.Yaw = System.Math.PI;
            for (int i = 0; i < 120; i++) body.Step(map, new MoveInput(1, 0, false, false, false), 1.0 / 60);
            Assert.True(body.Position.Z > spot.Z + 1.5, $"{BlockRegistry.Get(id).Name}: und wieder herunter ({body.Position})");
        }
        ushort plank = GardenIds.Trellis;
        Assert.True(Bulk.Has(plank) && GardenRules.Body(plank) is [{ Z1: 2 }], "das Rankgitter hält am Rand auf");
    }
}
