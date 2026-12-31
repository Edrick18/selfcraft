using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.EstateTests.Game;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Bauen mit Erde (<see cref="Earthen"/>): Stufen, Rezepte, Holzstampfer, Bauteile, und das Haus vom ersten Tag auf dem Server.</summary>
public static class EarthenTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static readonly ushort[] Blocks = [.. Earthen.Kinds.SelectMany(k => Enumerable.Range(k.First, k.Extra).Select(i => (ushort)i))];
    private static readonly ushort[] Materials = [Earthen.Packed, Earthen.PackedLight, Earthen.Rammed0, Earthen.RammedLight0, Earthen.LimeEarth, BlockIds.Cob];

    private static int Material(ushort block) => Array.FindIndex(Shapes.Materials, m => m.Block == block);

    private static Recipe? Crafted(params ushort[] cells) => Recipes.Match([.. Enumerable.Range(0, 9).Select(i => i < cells.Length && cells[i] != 0 ? S(cells[i]) : ItemStack.Empty)]);

    // ---------------- Regeln ----------------

    [Test]
    public static void NumbersStayWhereTheyAre()
    {
        // stehen im Spielstand: nie ändern
        Assert.True((int)ModernGroup.Earthen == 40 && BlockIds.EarthFrom == BlockIds.ModernFrom + 40 * 128 && ItemIds.WoodRammer == 3920 && (int)RoofKind.Earth == 6, "Gruppe, Gegenstand und Dach");
        Assert.True(Earthen.Packed == BlockIds.EarthFrom && Earthen.PackedLight == BlockIds.EarthFrom + 1 && Earthen.LimeEarth == BlockIds.EarthFrom + 2
            && Earthen.Rammed0 == BlockIds.EarthFrom + 8 && Earthen.RammedLight0 == BlockIds.EarthFrom + 16, "Blöcke");
        Assert.Equal(43, Material(Earthen.Packed), "Bauteile hängen hinten an");
        Assert.True(Materials.Select(Material).SequenceEqual(Enumerable.Range(43, 6)), "in dieser Reihenfolge");
        var own = Recipes.All.Where(r => r.Id is >= 3360 and < 3400).ToList();
        Assert.True(own.Count == 5 && own.All(r => Earthen.Is(r.Output.Id) || r.Output.Id == ItemIds.WoodRammer), $"Rezepte im eigenen Bereich ({own.Count})");
        Recipes.CheckDistinct();
    }

    [Test]
    public static void EachStepIsFirmerAndNoneIsSoil()
    {
        var shovel = ItemRegistry.Tool(ItemIds.FlintShovel);
        double Hand(ushort id) => BlockDrops.BreakSeconds(BlockRegistry.Get(id), null);
        ushort[] steps = [BlockIds.Dirt, Earthen.Packed, Earthen.Rammed0, Earthen.LimeEarth];
        for (int i = 1; i < steps.Length; i++) Assert.True(Hand(steps[i]) > Hand(steps[i - 1]) * 1.3, $"{BlockRegistry.Get(steps[i]).Name} hält klar länger als {BlockRegistry.Get(steps[i - 1]).Name}");
        Assert.True(Hand(Earthen.LimeEarth) > Hand(BlockIds.DryStoneWall), "Kalkerde hält von Hand länger als Bruchstein");
        foreach (ushort id in Blocks)
        {
            var def = BlockRegistry.Get(id);
            Assert.True(def is { Material: BlockMaterial.Soil, Render: RenderKind.Opaque, Solid: true, NeedsTool: false, Interactable: false }, $"{def.Name}: voller Block aus Erde");
            Assert.True(BlockDrops.BreakSeconds(def, shovel) < Hand(id) / 2, $"{def.Name}: Schaufel hilft");
            Assert.True(!Soil.CanTill(id) && !Soil.CanPlant(id) && Soil.Fertility(id) < 0, $"{def.Name}: darauf wächst nichts, auch kein Gras");
            Assert.True(!Falling.IsLoose(id) && !Blazes.Burnable(id) && Blazes.BurnSeconds(id) == 0, $"{def.Name}: fällt nicht, brennt nicht");
            Assert.True(Rooms.IsWall(id) && Rooms.IsCooling(id), $"{def.Name}: schließt den Raum, taugt für Keller");
            Assert.Equal(SoundGround.Dirt, Sounds.Ground(id), $"{def.Name}: klingt wie Erde");
            ushort item = Modern.ItemOf(id);
            for (int i = 0; i < 20; i++)
                Assert.True(BlockDrops.Roll(id, i % 2 == 0 ? null : shovel, new Random(i)) is [var got] && got == S(item), $"{def.Name}: gibt sich selbst zurück");
        }
    }

    [Test]
    public static void EverythingCanBeMadeAndLookedUp()
    {
        foreach (ushort id in Earthen.Kinds.Select(k => k.First).Append(ItemIds.WoodRammer))
        {
            string name = ItemRegistry.Get(id).Name;
            Assert.True(Recipes.All.Any(r => r.Output.Id == id) || ItemCatalog.ProcessesFor(id).Any(p => p.Station == ContainerKind.Barrel), $"{name}: lässt sich herstellen");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id) && Modern.Help(id).Length > 0 && ItemCatalog.Source(id).Length > 0, $"{name}: Kurztext");
            Assert.Equal("guide:erdbau", Lexicon.HelpFor(id) ?? "", $"{name}: Artikel");
        }
        ushort dirt = BlockIds.Dirt, sand = BlockIds.Sand, packed = Earthen.Packed, light = Earthen.PackedLight;
        Assert.True(Crafted(dirt, dirt, dirt, dirt, dirt, dirt) is { Tool: ToolKind.None } a && a.Output == S(packed, 6), "sechs Erde");
        Assert.True(Crafted(dirt, sand, dirt, dirt, sand, dirt)?.Output == S(light, 6), "vier Erde, zwei Sand");
        Assert.True(Crafted(packed, packed, packed, packed, packed, packed)?.Output == S(Earthen.Rammed0, 6), "gestampft");
        Assert.True(Crafted(light, light, light, light, light, light)?.Output == S(Earthen.RammedLight0, 6), "hell gestampft");
        Assert.True(Crafted(packed, light, packed, packed, light, packed) is null, "nicht gemischt");
        var barrel = Barrels.For(ItemIds.SlakedLime, Earthen.Rammed0);
        Assert.True(barrel is { OutItem: Earthen.LimeEarth } && barrel.OutPerLiter == barrel.ItemsPerLiter && Barrels.For(ItemIds.SlakedLime, Earthen.RammedLight0)?.OutItem == Earthen.LimeEarth, "Kalkerde im Fass, eins zu eins");
        Assert.True(Barrels.For(ItemIds.SlakedLime, packed) is null, "verdichtete Erde ist dafür zu locker");
        Assert.True(ItemCatalog.RecipesFor(packed).First().Inputs.All(i => i == Recipes.AnySoil) && ItemCatalog.RecipesFor(packed).Any(r => r.Inputs.All(Shapes.Is)), "zuerst das Rezept aus Erde, dahinter die Rückwege");
        var page = Lexicon.Find("guide:erdbau")!;
        Assert.True(Lexicon.Search("Erddach").Count > 0 && page.About.Contains(ItemIds.WoodRammer), "Lexikon");
    }

    [Test]
    public static void EveryPartExistsInEverySort()
    {
        foreach (ushort block in Materials)
        {
            int m = Material(block);
            string name = BlockRegistry.Get(block).Name;
            Assert.True(Shapes.TakesChimney(block) && Shapes.IsStair(Shapes.Stair(m, 2, true)) && Shapes.IsSlab(Shapes.Slab(m, 4)) && Shapes.IsChimney(Shapes.Chimney(m)), $"{name}: alle Bauteile");
            foreach (ushort part in new[] { Shapes.Stair(m), Shapes.Slab(m), Shapes.Chimney(m) })
            {
                Assert.True(Recipes.All.Any(r => r.Output.Id == part && r.Tool == ToolKind.None && r.Inputs.All(i => i == block)), $"{ItemRegistry.Get(part).Name}: ohne Werkzeug");
                Assert.True(Blazes.BurnSeconds(part) == 0 && BlockRegistry.Get(part) is { Material: BlockMaterial.Soil, NeedsTool: false }, $"{ItemRegistry.Get(part).Name}: wie der Block");
            }
            Assert.Equal(Shapes.Stair(m, 3, true), Shapes.Of(Shapes.Stair(0, 3, true), block), $"{name}: dasselbe Bauteil in derselben Lage");
        }
        // Platz in den Nummern der Rezepte und Kennungen
        Assert.True(Shapes.FirstCount <= Shapes.MaterialLimit && Shapes.ThirdFrom - Shapes.FirstCount <= Shapes.MoreLimit && Shapes.Materials.Length - Shapes.ThirdFrom <= Shapes.ThirdLimit && Recipes.All.Where(r => Shapes.Is(r.Output.Id) || r.Inputs.Any(Shapes.Is)).Select(r => r.Id).Distinct().Count()
            == Recipes.All.Count(r => Shapes.Is(r.Output.Id) || r.Inputs.Any(Shapes.Is)), "keine Nummer doppelt");
        Assert.True(Recipes.All.Where(r => (Shapes.IsChimney(r.Output.Id) || r.Inputs.Any(Shapes.IsChimney)) && r.Id < 14000) // Paket Deko: aus Ziegeln und Mörtel, mit eigenen Nummern
            .All(r => r.Id is >= 2900 and < 3028), "Schornsteine bleiben in 2900–3027");
        foreach (ushort roof in new[] { Roofs.Slope(RoofKind.Earth), Roofs.Ridge(RoofKind.Earth) })
            Assert.True(Recipes.All.Single(r => r.Output.Id == roof) is { Tool: ToolKind.None } r && r.Inputs.Distinct().Order().SequenceEqual(new[] { Earthen.Packed, ItemIds.Stick }.Order()), "Erddach aus Erde und Stöcken, ohne Werkzeug");
    }

    // ---------------- Muster und Bild ----------------

    [Test]
    public static void LayersTurnInACircle()
    {
        foreach (ushort first in new[] { Earthen.Rammed0, Earthen.RammedLight0 })
        {
            ushort id = first;
            var seen = new HashSet<ushort>();
            for (int i = 0; i < Earthen.Layers; i++)
            {
                Assert.True(Earthen.IsRammed(id) && (int)Earthen.LayersOf(id) == i && Earthen.With(first, (EarthLayers)i) == id && Modern.ItemOf(id) == first && seen.Add(id), $"Muster {i}");
                id = Earthen.Next(id);
            }
            Assert.Equal(first, id, "nach dem letzten kommt das erste");
        }
        Assert.True(Earthen.Reacts(Earthen.Rammed0, 0) && !Earthen.Reacts(Earthen.Rammed0, BlockIds.Dirt) && !Earthen.Reacts(Earthen.Packed, 0) && !Earthen.Reacts(BlockIds.Stone, 0), "nur gestampfte Erde und nur die leere Hand");
    }

    /// <summary>Die Lagen laufen von Block zu Block weiter: Am Rand passen alle Abwandlungen eines Musters aneinander, auch gespiegelt.</summary>
    [Test]
    public static void LayersMeetInEveryVariant()
    {
        const int size = TextureAtlas.TileSize;
        for (int k = Earthen.TileRammed; k < Earthen.TileVaried; k++)
        {
            int tile = Earthen.Tile(k);
            Assert.Equal(1, Earthen.Turns(tile) ?? -1, "Wände werden nur gespiegelt, nie gedreht");
            byte[][] looks = [.. new[] { tile, Earthen.Variant(tile, 1)!.Value, Earthen.Variant(tile, 2)!.Value }.Select(TextureAtlas.BuildTileRgba)];
            // Mittlere Helligkeit einer Zeile am Rand (der dritte von fünf Bildpunkten): So zählen die Lagen, nicht einzelne Steinchen
            double At(byte[] t, int y, bool right) => Enumerable.Range(0, 5).Select(i => (double)t[(y * size + (right ? size - 1 - i : i)) * 4 + 1]).Order().ElementAt(2);
            foreach (var a in looks)
                foreach (var b in looks)
                    foreach (var (ra, rb) in new[] { (true, false), (false, false), (true, true) })
                    {
                        double Off(int shift) => Enumerable.Range(0, size).Average(y => System.Math.Abs(At(a, y, ra) - At(b, (y + shift) % size, rb)));
                        double meet = Off(0), miss = new[] { 5, 11, 16, 21, 27 }.Average(Off);
                        Assert.True(meet < 0.8 * miss, $"Kachel {k}: die Lagen treffen sich ({meet:0.0}, verschoben {miss:0.0})");
                    }
            Assert.True(!looks[0].AsSpan().SequenceEqual(looks[1]) && !looks[1].AsSpan().SequenceEqual(looks[2]), $"Kachel {k}: die Abwandlungen sind verschieden");
        }
    }

    [Test]
    public static void SortsAreToldApartAtAGlance()
    {
        (double R, double G, double B) Mean(int tile)
        {
            var t = TextureAtlas.BuildTileRgba(tile);
            double Part(int c) => Enumerable.Range(0, t.Length / 4).Average(i => (double)t[i * 4 + c]);
            return (Part(0), Part(1), Part(2));
        }
        var looks = new[] { BlockIds.Dirt, Earthen.Packed, Earthen.PackedLight, Earthen.LimeEarth }.Select(id => (Id: id, Color: Mean(BlockRegistry.Get(id).TileSide))).ToArray();
        for (int i = 0; i < looks.Length; i++)
            for (int j = i + 1; j < looks.Length; j++)
            {
                var (a, b) = (looks[i].Color, looks[j].Color);
                double far = System.Math.Abs(a.R - b.R) + System.Math.Abs(a.G - b.G) + System.Math.Abs(a.B - b.B);
                Assert.True(far > 12, $"{BlockRegistry.Get(looks[i].Id).Name} und {BlockRegistry.Get(looks[j].Id).Name}: {far:0}");
            }
        // gestampft: die Zeilen sind verschieden hell (Lagen), verdichtet nicht
        double Bands(int tile)
        {
            var t = TextureAtlas.BuildTileRgba(tile);
            var rows = Enumerable.Range(0, 32).Select(y => Enumerable.Range(0, 32).Average(x => (double)t[(y * 32 + x) * 4 + 1])).ToArray();
            double mean = rows.Average();
            return System.Math.Sqrt(rows.Average(r => (r - mean) * (r - mean)));
        }
        for (int k = Earthen.TileRammed; k < Earthen.TileVaried; k++) Assert.True(Bands(Earthen.Tile(k)) > 1.5 * Bands(Earthen.Tile(Earthen.TilePacked)), $"Kachel {k}: man sieht die Lagen");
        var icons = Materials.Append(ItemIds.WoodRammer).Append(Roofs.Slope(RoofKind.Earth)).Append(Roofs.Slope(RoofKind.Thatch)).Select(BodyIcons.Image).ToArray();
        for (int i = 0; i < icons.Length; i++)
            for (int j = i + 1; j < icons.Length; j++) Assert.True(!icons[i].AsSpan().SequenceEqual(icons[j]), "jedes Symbol ist anders");
    }

    // ---------------- Holzstampfer ----------------

    [Test]
    public static void RammerKnowsWhatItCanRam()
    {
        Assert.Equal(Earthen.Packed, Earthen.Rammed(BlockIds.Dirt)!.Value, "Erde");
        Assert.Equal(Earthen.Packed, Earthen.Rammed(BlockIds.Grass)!.Value, "Grasboden");
        Assert.Equal(Earthen.Rammed0, Earthen.Rammed(Earthen.Packed)!.Value, "verdichtete Erde");
        Assert.Equal(Earthen.RammedLight0, Earthen.Rammed(Earthen.PackedLight)!.Value, "helle");
        foreach (ushort part in new[] { Shapes.Stair(Material(Earthen.Packed), 1, true), Shapes.Slab(Material(Earthen.Packed), 5), Shapes.Chimney(Material(Earthen.Packed)) })
        {
            ushort next = Earthen.Rammed(part)!.Value;
            Assert.True(Shapes.MaterialOf(next) == Earthen.Rammed0 && Shapes.Of(next, Earthen.Packed) == part, $"{BlockRegistry.Get(part).Name}: gleiche Form und Lage");
        }
        foreach (ushort id in new[] { Earthen.Rammed0, Earthen.LimeEarth, BlockIds.Stone, BlockIds.Sand, BlockIds.Cob, BlockIds.PlantingSoil, Soil.Farmland(2), Shapes.Stair(0), Shapes.Slab(Material(Earthen.Rammed0)), Roofs.Slope(RoofKind.Earth) })
            Assert.True(Earthen.Rammed(id) is null, $"{BlockRegistry.Get(id).Name}: hier hilft er nicht");
        Assert.Equal(SwingStyle.Ram, Motion.StyleOf(ToolKind.Rammer), "eigene Bewegung");
        Assert.True(Motion.Duration(SwingStyle.Ram) <= Earthen.BlowPause && Motion.HitSeconds(SwingStyle.Ram) < Earthen.BlowPause, "ein Schlag ist vorbei, bevor der nächste kommt");
        foreach (var s in new[] { Sound.EarthRam, Sound.EarthSet }) Assert.True(Synth.Render(s, 0).Any(v => System.Math.Abs(v) > 0.3), $"{s}: zu hören");
    }

    /// <summary>Am laufenden Server: Grasboden wird in sechs Schlägen gestampfte Erde, zu schnelle Schläge zählen nicht.</summary>
    [Test]
    public static void RammingHardensGroundAndWalls()
    {
        using var rig = new Rig();
        BlockPos ground = rig.At(2, -1), grass = rig.At(2), wall = rig.At(2, 1, 1), stair = rig.At(2, 0, -1), bed = rig.At(1, -1, 1), sprout = rig.At(1, 0, 1), field = rig.At(1, -1, -1);
        ushort step = Shapes.Stair(Material(Earthen.Packed), 1);
        rig.Build((ground, BlockIds.Grass), (grass, BlockIds.TallGrass), (rig.At(2, 0, 1), Earthen.With(Earthen.RammedLight0, EarthLayers.Wavy)), (wall, Earthen.PackedLight), (stair, step),
            (bed, BlockIds.Dirt), (sprout, BlockIds.Sapling), (field, Soil.Farmland(2)));
        rig.Hold(ItemIds.WoodRammer, 1);
        var heard = new List<Sound>();
        void Pump() => rig.Client.Poll(e => { if (e is ClientEvent.SoundPlayed p) heard.Add(p.Sound); });
        void Rest() { long end = rig.Server.TickForTest + (long)(Earthen.BlowPause * 20) + 1; Assert.Eventually(() => rig.Server.TickForTest >= end, Pump, "Pause"); }
        void Blows(BlockPos p, int n) { for (int i = 0; i < n; i++) { Rest(); rig.Client.UseBlock(p); } }

        Blows(ground, Earthen.BlowsPerStep - 1);
        Rest();
        Assert.True(rig.Block(ground) == BlockIds.Grass && rig.Block(grass) == BlockIds.TallGrass, "noch nicht fest");
        rig.Client.UseBlock(ground);
        Assert.Eventually(() => rig.Block(ground) == Earthen.Packed && rig.Block(grass) == BlockIds.Air, Pump, "verdichtet, das hohe Gras ist weg");
        Assert.Eventually(() => heard.Count(s => s == Sound.EarthRam) == Earthen.BlowsPerStep - 1 && heard.Count(s => s == Sound.EarthSet) == 1, Pump, "zwei Schläge und einer, der sitzt");
        Rest();
        for (int i = 0; i < 6; i++) rig.Client.UseBlock(ground); // sechs auf einmal zählen als einer
        Rest();
        Assert.Equal(Earthen.Packed, rig.Block(ground), "Hast hilft nicht");
        Blows(ground, Earthen.BlowsPerStep - 1);
        Assert.Eventually(() => Earthen.IsRammed(rig.Block(ground)), Pump, "gestampft");
        Assert.Eventually(() => rig.Client.Inventory[0].Data == 2 * Earthen.BlowsPerStep, Pump, "jeder Schlag nutzt den Stampfer einmal ab");

        // Wand im Stehen aufwerten: Sie nimmt das Muster der Nachbarn an
        Blows(wall, Earthen.BlowsPerStep);
        Assert.Eventually(() => rig.Block(wall) == Earthen.With(Earthen.RammedLight0, EarthLayers.Wavy), Pump, "helle Wand, gleiches Muster");
        Blows(stair, Earthen.BlowsPerStep);
        Assert.Eventually(() => rig.Block(stair) == Shapes.Stair(Material(Earthen.Rammed0), 1), Pump, "Treppe in derselben Lage");

        // Wechselt man den Block, fängt man von vorn an; unter Setzlingen und auf dem Acker geschieht nichts
        rig.Server.SetBlocks((ground, Earthen.Packed), (wall, Earthen.PackedLight));
        Assert.Eventually(() => rig.Block(ground) == Earthen.Packed && rig.Block(wall) == Earthen.PackedLight, Pump, "wieder locker");
        for (int i = 0; i < Earthen.BlowsPerStep; i++) { Blows(ground, 1); Blows(wall, 1); }
        Blows(bed, Earthen.BlowsPerStep);
        Blows(field, Earthen.BlowsPerStep);
        Rest();
        Assert.True(rig.Block(ground) == Earthen.Packed && rig.Block(wall) == Earthen.PackedLight, "abwechselnd wird nichts fest");
        Assert.True(rig.Block(bed) == BlockIds.Dirt && rig.Block(sprout) == BlockIds.Sapling && Soil.IsFarmland(rig.Block(field)), "Beet und Acker bleiben");
    }

    [Test]
    public static void PatternsTurnByHandAndCarryOver()
    {
        using var rig = new Rig();
        BlockPos wall = rig.At(2), next = rig.At(2, 1);
        rig.Build((rig.At(2, -1), BlockIds.Stone), (wall, Earthen.Rammed0), (next, BlockIds.Air));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "leere Hand");
        rig.Client.UseBlock(wall);
        Assert.Eventually(() => rig.Block(wall) == Earthen.With(Earthen.Rammed0, EarthLayers.Broad), rig.Pump, "nächstes Muster");
        rig.Client.UseBlock(wall);
        Assert.Eventually(() => rig.Block(wall) == Earthen.With(Earthen.Rammed0, EarthLayers.Wavy), rig.Pump, "und noch eins");
        rig.Hold(Earthen.RammedLight0, 2);
        rig.Place(next, 2, Earthen.With(Earthen.RammedLight0, EarthLayers.Wavy), "übernimmt das Muster der Wand darunter, bleibt aber hell");
        rig.Client.RequestBreak(next);
        Assert.Eventually(() => rig.Block(next) == BlockIds.Air && rig.Total(Earthen.RammedLight0) == 2, rig.Pump, "abgebaut ist es wieder derselbe Gegenstand");
    }

    [Test]
    public static void LimeEarthSoaksInTheBarrel()
    {
        using var rig = new Rig();
        var barrel = rig.At(2);
        rig.Build((rig.At(2, -1), BlockIds.Stone), (barrel, BlockIds.Barrel));
        rig.Server.SetSlotForTest("Anna", 0, Barrels.Bucket(ItemIds.SlakedLime, 10));
        rig.Client.SelectSlot(0);
        rig.Stand();
        Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.BucketSlakedLime, rig.Pump, "Eimer Löschkalk");
        rig.Client.UseBlock(barrel, false);
        Assert.Eventually(() => rig.Server.BarrelForTest(barrel)!.Value.Liquid == S(ItemIds.SlakedLime, 10), rig.Pump, "Löschkalk im Fass");
        rig.Server.PutInContainerForTest(barrel, Barrels.InputSlot, S(Earthen.Rammed0, 16));
        Assert.Eventually(() => rig.Server.BarrelForTest(barrel)!.Value is { Input.IsEmpty: true } b && b.Output == S(Earthen.LimeEarth, 16) && b.Liquid == S(ItemIds.SlakedLime, 2), rig.Pump, "sechzehn Blöcke für acht Liter");
    }

    // ---------------- Das Haus vom ersten Tag ----------------

    /// <summary>
    /// Nur Erde, Sand, Gras, Stöcke und Feuerstein im Gepäck, alles von Hand im Herstellraster auf dem Server gemacht: Wände in vier Sorten, Schornstein, Erddach. Der
    /// Raum ist zu, ein Feuer wärmt ihn, und der Schornstein nimmt den Rauch mit.
    /// </summary>
    [Test]
    public static void FirstDayHouseIsClosedWarmAndFreeOfSmoke()
    {
        using var g = new Game(fireSpeed: 10);
        g.Server.AirTemperatureForTest = -10;
        g.Server.ClearInventoryForTest("Anna");
        Assert.True(g.Within(200, () => g.Anna.Inventory.Snapshot().All(s => s.IsEmpty)), "leeres Gepäck");
        Luggage.Wear(g.Server, g.Anna, () => g.Ticks(1));
        (ushort Id, int Count)[] raw = [(BlockIds.Dirt, 56), (BlockIds.Sand, 2), (ItemIds.DryGrass, 5), (ItemIds.Stick, 15), (ItemIds.Flint, 1)];
        for (int i = 0; i < raw.Length; i++) g.Server.SetSlotForTest("Anna", Inventory.FirstContent + i, S(raw[i].Id, raw[i].Count));
        int Has(ushort id) => g.Anna.Inventory.CountOf(id);
        Assert.True(g.Within(200, () => raw.All(r => Has(r.Id) == r.Count)), "Rohstoffe vom ersten Tag");

        void Make(ushort output, int times)
        {
            var recipe = Recipes.All.First(r => r.Output.Id == output && r.Tool == ToolKind.None && r.Inputs.All(i => !Shapes.Is(i)));
            for (int i = 0; i < times; i++)
            {
                int before = Has(output);
                g.Anna.FillRecipe(recipe.Id);
                Assert.True(g.Within(200, () => g.Anna.GridRecipe?.Output.Id == output), $"{ItemRegistry.Get(output).Name}: Zutaten reichen");
                g.Anna.ClickSlot(SlotArea.Output, 0, 2);
                Assert.True(g.Within(200, () => Has(output) == before + recipe.Output.Count), $"{ItemRegistry.Get(output).Name}: gemacht");
            }
            g.Anna.CloseInventory(); // was das Raster nachgefüllt hat, kommt zurück
            g.Ticks(4);
        }
        ushort chimney = Shapes.Chimney(Material(Earthen.Packed)), slope = Roofs.Slope(RoofKind.Earth), ridge = Roofs.Ridge(RoofKind.Earth);
        Make(BlockIds.Cob, 1);
        Make(Earthen.PackedLight, 1);
        Make(Earthen.Packed, 8);
        Make(Earthen.Rammed0, 1);
        Make(chimney, 1);
        Make(slope, 4);
        Make(ridge, 1);
        Assert.True(Has(BlockIds.Dirt) == 0 && Has(BlockIds.Sand) == 0 && Has(ItemIds.Flint) == 1 && Has(ItemIds.Stick) == 0, "ohne Werkzeug, der Feuerstein ist noch da");

        // Grundriss 5 × 5, innen 3 × 3; das Dach steigt von vorn und hinten zum First in der Mitte
        var o = g.At.Offset(0, 1, 2);
        var left = new Dictionary<ushort, int>();
        ushort Take(params ushort[] any)
        {
            foreach (ushort id in any)
                if (left.GetValueOrDefault(id) < Has(id)) { left[id] = left.GetValueOrDefault(id) + 1; return id; }
            throw new Exception($"zu wenig {ItemRegistry.Get(any[0]).Name}");
        }
        var parts = new List<(BlockPos, ushort)>();
        for (int x = -1; x <= 3; x++)
            for (int z = -1; z <= 3; z++)
            {
                parts.Add((o.Offset(x, -1, z), BlockIds.Dirt)); // der Boden, wie er war
                bool wall = x is -1 or 3 || z is -1 or 3;
                for (int y = 0; y < 2; y++) parts.Add((o.Offset(x, y, z), wall ? Take(Earthen.Rammed0, BlockIds.Cob, Earthen.PackedLight, Earthen.Packed) : BlockIds.Air));
                if (x is -1 or 3) // Giebel
                    for (int y = 2; y < (z == 1 ? 4 : z is 0 or 2 ? 3 : 2); y++) parts.Add((o.Offset(x, y, z), Take(Earthen.Packed)));
                bool hole = x == 1 && z == 1;
                parts.Add((o.Offset(x, z is -1 or 3 ? 2 : z is 0 or 2 ? 3 : 4, z), z == 1 ? hole ? Take(chimney) : (ushort)(Take(ridge)) : (ushort)(Take(slope) + (z < 1 ? 2 : 0))));
                if (hole) parts.Add((o.Offset(x, 5, z), Take(chimney)));
            }
        BlockPos fire = o.Offset(1, 0, 1), middle = o.Offset(1, 1, 0);
        g.Build([.. parts, (fire, BlockIds.Campfire)]);
        g.Stand(o.Offset(0, 0, 0));

        (double Smoke, double Bottom, int Flues, int Smokers) Room() => g.Server.RoomSmokeForTest(middle) ?? (-1, 0, 0, 0);
        double Air() => g.Server.ClimateAtForTest(middle).Plant;
        int cells = g.Server.RoomCellsForTest(middle);
        Assert.True(cells is > 18 and < 60, $"ein geschlossener Raum ({cells} Zellen)");
        double cold = Air();
        g.Put(fire, ContainerRules.FuelSlot, ItemIds.Stick, 64);
        g.Put(fire, ContainerRules.FuelSlot, ItemIds.Charcoal, 64);
        g.Server.LightForTest(fire);
        Assert.True(g.Within(60, () => g.Block(fire) == BlockIds.CampfireLit), "das Feuer brennt");
        double want = Thermal.FireMax; // das kleine Haus heizt das Feuer bis an seine Grenze
        Assert.True(want > 10 && g.Within(20 * 40, () => System.Math.Abs(Air() - want) < 0.3), $"es wird warm: von {cold:0.0} auf {Air():0.0}, erwartet {want:0.0} °C");
        g.Ticks(20 * 15); // zweieinhalb Minuten Feuer
        Assert.True(Room() is { Smoke: 0, Flues: 1 }, $"der Schornstein zieht den Rauch ab: {Room()}");
        Assert.True(g.Server.BreathForTest("Anna") is { InSmoke: false }, "man atmet frei");

        // Gegenprobe: ein Block auf der Mündung, und der Rauch bleibt im Haus
        g.Build((o.Offset(1, 6, 1), Earthen.Packed));
        Assert.True(g.Within(20 * 30, () => Room() is { Flues: 0, Smoke: > 1 }), $"zugesetzt sammelt er sich: {Room()}");
    }
}
