using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Bauen und Einrichten, Gruppe „Schmuck“: Teppiche wachsen zusammen, Bilder blättern, Pflanzen stehen im Topf, Behänge werden länger.</summary>
public static class DecorTests
{
    // angeklickte Seiten des Nachbarn (PowerNet.Dirs)
    private const int WestSide = 1, Top = 2;

    /// <summary>Nachbarn aus einer Liste, alles andere ist Luft.</summary>
    private static Func<int, int, int, ushort> Near(params (int X, int Y, int Z, ushort Id)[] blocks) =>
        (x, y, z) => blocks.FirstOrDefault(b => (b.X, b.Y, b.Z) == (x, y, z)).Id;

    private static int Count(IReadOnlyList<ModelBox> parts, int tile) => parts.Count(p => p.Tile == Decor.Tile(tile));

    // ---------------- Teppiche ----------------

    [Test]
    public static void RugsGrowTogether()
    {
        ushort red = Decor.RugOf(Dye.Red), blue = Decor.RugOf(Dye.Blue);
        Assert.Equal(0, Decor.Mask(red, Near((1, 0, 0, blue), (0, 0, 1, Decor.StrawMat))), "andere Teppiche schließen nicht an");
        Assert.Equal(1 | 16, Decor.Mask(red, Near((1, 0, 0, red), (0, 0, 1, red))), "Osten und Süden");

        // Bordüre und Fransen nur außen
        int edge = Decor.TileRugEdge + (int)Dye.Red / 2;
        int Strips(int mask) => Count(Models.Connected(red, mask), edge) - 1; // ohne den Körper darunter
        Assert.Equal(8, Strips(0), "allein: vier Ränder, vier Ecken");
        Assert.Equal(2, Count(Models.Connected(red, 0), Decor.TileFringe), "Fransen an zwei Enden");
        Assert.Equal(6, Strips(1 | 16), "zwei freie Ränder mit den drei Ecken daran, dazu das Eckstück innen");
        Assert.Equal(1, Models.Connected(red, 0b110011 | Decor.EastSouth | Decor.WestSouth | Decor.EastNorth | Decor.WestNorth).Count, "ganz innen nur das Feld");
        Assert.Equal(0, Count(Models.Connected(red, 0b110011), Decor.TileFringe), "innen keine Fransen");
    }

    [Test]
    public static void RugsRunOnUnderFurniture()
    {
        ushort red = Decor.RugOf(Dye.Red);
        Assert.Equal(red, Decor.RugAt(Near((0, 0, 0, BlockIds.Chest), (1, 0, 0, red), (0, 0, 1, red)), 0, 0), "an zwei Seiten Teppich: er läuft unter der Truhe weiter");
        Assert.Equal(BlockIds.Air, Decor.RugAt(Near((0, 0, 0, BlockIds.Chest), (1, 0, 0, red)), 0, 0), "eine Truhe daneben steht nicht darauf");
        Assert.Equal(BlockIds.Air, Decor.RugAt(Near((0, 0, 0, BlockIds.Stone), (1, 0, 0, red), (0, 0, 1, red)), 0, 0), "unter einem vollen Block sieht man nichts");
        Assert.Equal(BlockIds.Air, Decor.RugAt(Near((1, 0, 0, red), (-1, 0, 0, red)), 0, 0), "ein Loch bleibt ein Loch");
        Assert.Equal(1 | Decor.EastSouth, Decor.Mask(red, Near((1, 0, 0, BlockIds.Chest), (2, 0, 0, red), (1, 0, 1, red))), "der Teppich davor hat zur Truhe hin keine Bordüre");
    }

    [Test]
    public static void RugsAreSoft()
    {
        foreach (var k in Decor.Kinds.Where(k => Decor.IsRug(k.First)))
            for (int i = 0; i < k.States; i++)
            {
                ushort id = (ushort)(k.First + i);
                var def = BlockRegistry.Get(id);
                Assert.True(!def.Solid && def.Replaceable && def.NeedsSupport, $"{k.Name}: man läuft darüber, er macht Platz und braucht Boden");
                Assert.Equal(SoundGround.Cloth, Sounds.Ground(id), k.Name + ": klingt weich");
                Assert.True(Blazes.Burnable(id), k.Name + ": brennt");
                Assert.True(!Weather.Buries(id), k.Name + ": Schnee deckt ihn nicht für immer zu");
            }
        Assert.True(Sounds.Info(Sound.StepCloth).Range <= Sounds.Info(Sound.StepWood).Range / 2, "der Schritt ist nur halb so weit zu hören");
        var world = new ChunkMap();
        world.PutChunk(new Chunk(new ChunkPos(0, 0, 0)));
        world.SetBlock(new BlockPos(3, 4, 3), BlockIds.Stone);
        world.SetBlock(new BlockPos(3, 5, 3), Decor.FurRug);
        Assert.Equal(SoundGround.Cloth, Sounds.Underfoot(world, new Vec3d(3.5, 5, 3.5)).Ground, "auf dem Fell geht man leise");
    }

    [Test]
    public static void RugsAreLaidSwappedAndComeBack()
    {
        using var rig = new Rig();
        ushort red = Decor.RugOf(Dye.Red), blue = Decor.RugOf(Dye.Blue);
        rig.Build([.. Enumerable.Range(-1, 5).SelectMany(x => new[] { (rig.At(x, -1), BlockIds.Planks), (rig.At(x, -1, 1), BlockIds.Planks) })]);
        rig.Hold(red, 5);
        rig.Place(rig.At(1), Top, (ushort)(red + 1), "Blick nach Osten: die Fransen vorn und hinten");
        rig.Build((rig.At(3), red));
        rig.Place(rig.At(2), Top, red, "neben einem liegenden richtet er sich nach dem ersten, den er findet");
        rig.Client.RequestPlace(rig.At(2), Top);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("schon so ein Teppich")), rig.Pump, "derselbe Teppich noch einmal: Absage");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 3, rig.Pump, "zwei verbraucht");

        rig.Hold(blue, 1);
        rig.Place(rig.At(2), Top, (ushort)(blue + 1), "eine andere Farbe tauscht ihn aus");
        Assert.Eventually(() => rig.Client.Inventory.CountOf(red) == 1, rig.Pump, "der rote kommt zurück");
        rig.Hold(BlockIds.Chest, 1);
        rig.Place(rig.At(1), Top, MachineFacings.Make(BlockIds.Chest, 1), "eine Truhe auf dem Teppich (sie dreht sich zum Spieler)");
        Assert.Eventually(() => rig.Client.Inventory.CountOf(red) == 1, rig.Pump, "auch hier kommt er zurück");

        // Boden weg: er fällt
        rig.Server.ClearInventoryForTest("Anna");
        rig.Client.RequestBreak(rig.At(3, -1));
        Assert.Eventually(() => rig.Block(rig.At(3)) == BlockIds.Air, rig.Pump, "ohne Boden fällt der Teppich", timeoutMs: 8000);
        Assert.Equal(1, rig.Settled(red), "und liegt da");
    }

    // ---------------- Bilder ----------------

    [Test]
    public static void EveryMotifIsItsOwnPainting()
    {
        var seen = new HashSet<string>();
        for (int m = 0; m < Decor.Motifs.Length; m++)
        {
            int column = Paintings.Column(m), width = Paintings.WidthOf(m);
            var dots = Enumerable.Range(0, width * Paintings.Height).Select(i => Paintings.At(column + i % width, i / width)).ToList();
            double Light((double R, double G, double B) c) => (c.R + c.G + c.B) / 3;
            Assert.True(dots.Max(Light) - dots.Min(Light) > 110, $"{Decor.Motifs[m].Name}: hell und dunkel genug, dass man etwas erkennt");
            Assert.True(seen.Add(string.Join(",", dots.Take(200).Select(d => (int)d.R))), $"{Decor.Motifs[m].Name}: gibt es nur einmal");
            ushort id = Decor.PictureOf(m);
            Assert.Equal(m, Decor.MotifOf(id), "Motiv und Kennung passen zusammen");
            Assert.Equal(m >= Decor.PictureCount, Decor.IsWidePicture(id), "die breiten stehen hinten");
            // in der Hand: vorn die Leinwand, hinten ein Brett, sonst sähe man durch den Rahmen
            var held = Selfcraft.Core.Meshing.Models.Item(id);
            foreach (int way in new[] { 1, -1 })
            {
                float Area(int i) // Fläche eines Dreiecks, von vorn gesehen
                {
                    int a = held.Indices[i] * 3, b = held.Indices[i + 1] * 3, c = held.Indices[i + 2] * 3;
                    var p = held.Positions;
                    return MathF.Abs((p[b] - p[a]) * (p[c + 1] - p[a + 1]) - (p[c] - p[a]) * (p[b + 1] - p[a + 1])) / 2;
                }
                float shown = Enumerable.Range(0, held.Indices.Count / 3).Where(i => held.Normals[held.Indices[i * 3] * 3 + 2] * way > 0.9f).Sum(i => Area(i * 3));
                float wide = held.Positions.Where((_, i) => i % 3 == 0).Max() - held.Positions.Where((_, i) => i % 3 == 0).Min();
                float high = held.Positions.Where((_, i) => i % 3 == 1).Max() - held.Positions.Where((_, i) => i % 3 == 1).Min();
                Assert.True(shown > wide * high * 0.85f, $"{Decor.Motifs[m].Name}: {(way > 0 ? "vorn" : "hinten")} offen, {shown:0.00} von {wide * high:0.00}");
            }
        }
        ushort at = (ushort)(Decor.PictureOf(0) + 3);
        for (int i = 0; i < Decor.PictureCount; i++) at = Decor.NextMotif(at);
        Assert.Equal((ushort)(Decor.PictureOf(0) + 3), at, "einmal ganz durchgeblättert, noch an derselben Wand");
        Assert.True(Paintings.Length <= (Modern.GroupTiles - Decor.TilePictures) * TextureAtlas.TileSize, "der Streifen passt auf die Kacheln");
    }

    [Test]
    public static void PicturesHangTurnAndFall()
    {
        using var rig = new Rig();
        for (int z = -2; z <= 2; z++) rig.Build((rig.At(3, 0, z), BlockIds.Planks), (rig.At(3, 1, z), BlockIds.Planks));
        ushort lake = Decor.PictureOf(0), winter = Decor.PictureOf(Decor.PictureCount);
        rig.Hold(lake, 1);
        rig.Place(rig.At(2, 1, -2), WestSide, (ushort)(lake + 1), "an der Wand im Osten");
        rig.Client.UseBlock(rig.At(2, 1, -2));
        Assert.Eventually(() => rig.Block(rig.At(2, 1, -2)) == Decor.PictureOf(1) + 1, rig.Pump, "leere Hand: das nächste Motiv");

        // breites Bild: links zuerst, rechts der Rest (Blick nach Osten: rechts ist Süden)
        rig.Hold(winter, 2);
        rig.Place(rig.At(2, 0, 0), WestSide, (ushort)(winter + 1), "die linke Hälfte");
        Assert.Eventually(() => rig.Block(rig.At(2, 0, 1)) == winter + 5, rig.Pump, "rechts daneben die andere");
        rig.Place(rig.At(2, 0, 2), WestSide, BlockIds.Air, "kein Platz für zwei");
        rig.Place(rig.At(2, 1, 2), WestSide, (ushort)(winter + 5), "rechts hört die Wand auf: es hängt nach links");
        Assert.Eventually(() => rig.Block(rig.At(2, 1, 1)) == winter + 1, rig.Pump, "dort die linke Hälfte");
        Assert.Eventually(() => rig.Client.Inventory.CountOf(winter) == 0, rig.Pump, "zwei verbraucht");
        Assert.Equal(BlockIds.Air, rig.Block(rig.At(2, 0, 2)), "wo kein Platz war, hängt nichts");
        rig.Client.UseBlock(rig.At(2, 0, 1));
        ushort herd = Decor.PictureOf(Decor.PictureCount + 1);
        Assert.Eventually(() => rig.Block(rig.At(2, 0, 0)) == herd + 1 && rig.Block(rig.At(2, 0, 1)) == herd + 5, rig.Pump, "beide Hälften blättern um");

        rig.Server.SetBlocks((rig.At(3, 0, 1), BlockIds.Air));
        Assert.Eventually(() => rig.Block(rig.At(2, 0, 0)) == BlockIds.Air && rig.Block(rig.At(2, 0, 1)) == BlockIds.Air, rig.Pump, "ohne Wand hinter einer Hälfte fällt es ganz");
        Assert.Equal(1, rig.Settled(herd), "als ein Bild");
    }

    // ---------------- Wandbehänge, Geweih, Kranz ----------------

    [Test]
    public static void HangingsJoinDownAndSideways()
    {
        ushort red = Decor.HangingOf(Dye.Red), blue = Decor.HangingOf(Dye.Blue);
        Assert.Equal(0, Decor.Mask(red, Near((0, 0, 1, red), (1, 0, 0, (ushort)(red + 1)))), "davor oder an einer anderen Wand gehört nicht dazu");
        Assert.Equal(Decor.HangUp | Decor.HangDown, Decor.Mask(red, Near((0, 1, 0, red), (0, -1, 0, red))), "darüber und darunter");
        Assert.Equal(Decor.HangRight | Decor.RodRight, Decor.Mask(red, Near((1, 0, 0, red))), "Nordwand: rechts ist Osten");
        Assert.Equal(Decor.HangLeft | Decor.RodLeft, Decor.Mask((ushort)(red + 2), Near((1, 0, 0, (ushort)(red + 2)))), "Südwand: Osten ist links");
        Assert.Equal(Decor.RodRight, Decor.Mask(red, Near((1, 0, 0, blue))), "eine andere Farbe teilt nur die Stange");
        Assert.Equal(Decor.RodRight, Decor.Mask(red, Near((1, 0, 0, red), (1, -1, 0, red))), "verschieden lange bleiben zwei");
        Assert.Equal(Decor.HangUp, Decor.Mask(red, Near((0, 1, 0, red), (1, 0, 0, blue))), "unter der Stange hat ein anderer daneben nichts zu sagen");
        foreach (var d in Dyes.All)
            for (int y = 0; y < Emblems.Height; y++)
                Assert.True(Enumerable.Range(0, Emblems.Width).All(x => Emblems.At(d, x, y) == Emblems.At(d, Emblems.Width - 1 - x, y)), $"{Dyes.Adjective(d)}: das Zeichen ist rechts wie links");
    }

    [Test]
    public static void HangingsGrowDownAndFallTogether()
    {
        using var rig = new Rig();
        ushort red = Decor.HangingOf(Dye.Red), east = (ushort)(red + 1);
        rig.Build((rig.At(3, 2), BlockIds.Planks), (rig.At(2, -1), BlockIds.Stone));
        rig.Hold(red, 5);
        rig.Place(rig.At(2, 2), WestSide, east, "an der Wand im Osten");
        rig.Client.UseBlock(rig.At(2, 2));
        Assert.Eventually(() => rig.Block(rig.At(2, 1)) == east, rig.Pump, "Rechtsklick mit demselben Behang: ein Stück länger, ohne Wand dahinter");
        rig.Client.UseBlock(rig.At(2, 2));
        Assert.Eventually(() => rig.Block(rig.At(2)) == east, rig.Pump, "und noch eins, bis zum Boden");
        rig.Client.UseBlock(rig.At(2, 1));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Darunter ist kein Platz")), rig.Pump, "weiter geht es nicht");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 2, rig.Pump, "drei verbraucht");
        rig.Server.ClearInventoryForTest("Anna");
        rig.Server.SetBlocks((rig.At(3, 2), BlockIds.Air));
        Assert.Eventually(() => rig.Block(rig.At(2, 2)) == BlockIds.Air && rig.Block(rig.At(2, 1)) == BlockIds.Air && rig.Block(rig.At(2)) == BlockIds.Air, rig.Pump, "ohne Wand fällt alles");
        Assert.Equal(3, rig.Settled(red), "drei Stücke");
    }

    [Test]
    public static void OnlyStagsCarryAntlers()
    {
        foreach (byte variant in new[] { Livestock.Male, Livestock.Female })
        {
            var loot = Remains.Loot(Creatures.Get(EntityKind.Deer), variant, 0.6, new Random(5));
            Assert.Equal(variant == Livestock.Male ? 1 : 0, loot.Where(i => i.Id == ItemIds.Antler).Sum(i => i.Count), Livestock.Name(EntityKind.Deer, variant));
        }
        Assert.True(Remains.Loot(Creatures.Get(EntityKind.Goat), Livestock.Male, 0.6, new Random(5)).All(i => i.Id != ItemIds.Antler), "ein Ziegenbock hat keines");
    }

    [Test]
    public static void ClothAndWoodBurnClayDoesNot()
    {
        foreach (ushort id in new[] { Decor.HangingOf(Dye.Green), Decor.PictureOf(0), Decor.PictureOf(9), Decor.Planter, Decor.Antlers, Decor.Wreath, Decor.StrawMat })
            Assert.True(Blazes.Burnable(id), BlockRegistry.Get(id).Name + ": brennt");
        Assert.True(!Blazes.Burnable(Decor.FlowerPot) && !Blazes.Burnable(Decor.FlowerBowl), "gebrannter Ton nicht");
        Assert.Equal(SoundGround.Cloth, Sounds.Ground(Decor.HangingOf(Dye.Green)), "Stoff klingt wie Stoff");
    }

    /// <summary>Stoff gehört zum Material der Pflanzen, damit er brennt; im Wind wiegen darf er sich nicht, die Stücke rissen auseinander.</summary>
    [Test]
    public static void ClothDoesNotSwayLikeGrass()
    {
        float Wind(ushort id)
        {
            var map = new ChunkMap();
            map.PutChunk(new Chunk(new ChunkPos(0, 0, 0)));
            map.SetBlock(new BlockPos(5, 5, 5), id);
            return ChunkMesher.Build(map, new ChunkPos(0, 0, 0)).Opaque.Wind.DefaultIfEmpty(0).Max();
        }
        Assert.True(Wind(BlockIds.TallGrass) > 0.5f, "Gras wiegt sich");
        foreach (ushort id in new[] { Decor.HangingOf(Dye.Red), Decor.RugOf(Dye.Red), Decor.FurRug, Decor.StrawMat, Decor.Wreath })
            Assert.Equal(0f, Wind(id), BlockRegistry.Get(id).Name + ": hält still");
    }

    /// <summary>Formen, die sich nach den Nachbarn richten, prüft <see cref="FlickerTests"/> nicht von selbst.</summary>
    [Test]
    public static void NothingFlickers()
    {
        var found = new List<string>();
        void Look(ushort id, int mask)
        {
            var m = new MeshData();
            var boxes = Models.Connected(id, mask);
            Models.Emit(m, boxes, 0, 0, 0, 1, 0);
            foreach (string hit in FlickerTests.Pairs(m, [.. Enumerable.Range(0, boxes.Count * 6).Select(q => $"#{q / 6}")])) found.Add($"{BlockRegistry.Get(id).Name}, Maske {mask}: {hit}");
        }
        for (int mask = 0; mask < 64; mask++) Look(Decor.HangingOf(Dye.Red), mask);
        for (int mask = 0; mask < 1024; mask++)
            if ((mask & 0b001100) == 0)
            {
                Look(Decor.Planter, mask);
                Look(Decor.RugOf(Dye.Blue), mask);
            }
        Assert.True(found.Count == 0, $"{found.Count} Paare, zuerst {string.Join("; ", found.Take(4))}");
    }

    // ---------------- Töpfe ----------------

    [Test]
    public static void PlantsStandInThePotAndFit()
    {
        var plants = BlockRegistry.All.Select(d => d.Id).Append(ItemIds.OakSeed).Concat(TreeSeedItems.Ids).Where(Decor.Pottable).ToList();
        foreach (ushort want in new ushort[] { BlockIds.Flower0, BlockIds.Flower0 + 5, BlockIds.Fern, BlockIds.Mushroom0, ItemIds.OakSeed, BlockIds.BarrelCactus })
            Assert.True(plants.Contains(want), $"{ItemRegistry.Get(want).Name}: passt in den Topf");
        Assert.True(!Decor.Pottable(BlockIds.TallGrass) && !Decor.Pottable(BlockIds.Stone) && !Decor.Pottable(0), "Gras, Stein und nichts nicht");
        Assert.Equal(ItemIds.OakSeed, Decor.PlantOf(BlockIds.TreeSeedling), "ein Keimling kommt als Samen in den Topf");
        foreach (ushort plant in plants)
        foreach (ushort pot in new[] { Decor.FlowerPot, Decor.FlowerBowl, Decor.Planter })
        {
            int room = ContainerRules.SlotCount(ContainerRules.KindOf(pot));
            for (int n = 1; n <= room; n++)
            {
                var shown = Models.Shown(pot, [.. Enumerable.Repeat(new ItemStack(plant, 1), n), .. Enumerable.Repeat(ItemStack.Empty, room - n)]);
                var (x0, y0, z0, x1, y1, z1) = Models.Bounds(shown);
                string what = $"{ItemRegistry.Get(plant).Name} in {BlockRegistry.Get(pot).Name}, {n} Stück";
                Assert.True(y1 * 16 > (pot == Decor.Planter ? 10.8 : pot == Decor.FlowerPot ? 7.8 : 5.8), what + ": schaut oben heraus");
                Assert.True(x0 > -0.12 && z0 > -0.12 && x1 < 1.12 && z1 < 1.12 && y1 < (pot == Decor.Planter ? 1.36 : 1.02), $"{what}: bleibt im Rahmen ({x0:0.00}…{x1:0.00}, {y1:0.00}, {z0:0.00}…{z1:0.00})");
            }
        }
    }

    [Test]
    public static void PlantersJoinToABox()
    {
        int posts = Models.Connected(Decor.Planter, 0).Count(p => p.TopTile >= 0);
        Assert.Equal(4, posts, "allein vier Pfosten");
        Assert.Equal(2, Models.Connected(Decor.Planter, Decor.Mask(Decor.Planter, Near((1, 0, 0, Decor.Planter)))).Count(p => p.TopTile >= 0), "am Ende einer Reihe zwei");
        Assert.Equal(0, Models.Connected(Decor.Planter, Decor.Mask(Decor.Planter, Near((1, 0, 0, Decor.Planter), (-1, 0, 0, Decor.Planter)))).Count(p => p.TopTile >= 0), "mitten in der Reihe keine");
        Assert.Equal(2, Models.Connected(Decor.Planter, Decor.Mask(Decor.Planter, Near((1, 0, 0, Decor.Planter), (0, 0, 1, Decor.Planter)))).Count(p => p.TopTile >= 0), "über Eck: außen einer, innen einer");
    }

    [Test]
    public static void PotsAreFormedAndFired()
    {
        foreach (var (raw, pot, spots) in new[] { (ItemIds.RawFlowerPot, Decor.FlowerPot, 4), (ItemIds.RawFlowerBowl, Decor.FlowerBowl, 1) }) // die Schale ist fast so breit wie ein Block
        {
            Assert.True(Workpieces.For(WorkKind.Clay).Any(w => w.Output.Id == raw) && Workpieces.For(WorkKind.RedClay).Any(w => w.Output.Id == raw), "aus blauem und rotem Ton");
            Assert.Equal(pot, FireRules.Fired(raw), "die Brenngrube macht ihn fertig");
            Assert.True(FireRules.GroundLayout(raw).Spots == spots, "vier Töpfe passen in die Grube, von den breiten Schalen eine");
        }
    }

    [Test]
    public static void PlantsGoInAndOut()
    {
        using var rig = new Rig();
        rig.Build((rig.At(1, -1), BlockIds.Dirt), (rig.At(2, -1), BlockIds.Dirt), (rig.At(1), Decor.Planter), (rig.At(2), BlockIds.Fern));
        ushort poppy = BlockIds.Flower0;
        rig.Hold(poppy, 5);
        for (int i = 1; i <= 3; i++)
        {
            rig.Client.UseBlock(rig.At(1));
            int left = 5 - i;
            Assert.Eventually(() => rig.Client.Inventory.CountOf(poppy) == left, rig.Pump, $"{i}. Mohn im Kübel");
        }
        rig.Client.UseBlock(rig.At(1));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("kein Platz mehr")), rig.Pump, "ein vierter passt nicht");
        Assert.Eventually(() => rig.Client.Displays.TryGetValue(rig.At(1), out var shown) && shown.Count(i => i.Id == poppy) == 3, rig.Pump, "alle drei sind zu sehen");
        rig.Client.SelectSlot(1);
        rig.Client.UseBlock(rig.At(1));
        Assert.Eventually(() => rig.Client.Inventory.CountOf(poppy) == 3, rig.Pump, "mit leerer Hand kommt einer heraus");

        // Topf über den Farn stülpen, Farn herausnehmen
        rig.Hold(Decor.FlowerPot, 1);
        rig.Client.UseBlock(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) == Decor.FlowerPot, rig.Pump, "der Topf steht an der Stelle des Farns");
        Assert.Eventually(() => rig.Client.Inventory.CountOf(Decor.FlowerPot) == 0, rig.Pump, "und ist aus der Hand");
        Assert.Equal(BlockIds.Fern, rig.Server.ContainerSlotsForTest(rig.At(2))[0].Id, "der Farn steckt darin");
        rig.Client.UseBlock(rig.At(2));
        Assert.Eventually(() => rig.Client.Inventory.CountOf(BlockIds.Fern) == 1, rig.Pump, "und lässt sich herausnehmen");

        // Kübel abgebaut: der Inhalt fällt heraus
        rig.Server.ClearInventoryForTest("Anna");
        rig.Client.RequestBreak(rig.At(1, -1));
        Assert.Eventually(() => rig.Block(rig.At(1)) == BlockIds.Air, rig.Pump, "ohne Boden fällt der Kübel", timeoutMs: 8000);
        Assert.Equal(1, rig.Settled(Decor.Planter), "der Kübel");
        Assert.Equal(2, rig.Settled(poppy), "und die zwei Blumen darin");
    }
}
