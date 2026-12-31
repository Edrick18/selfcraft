using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket House: Küche, Bad, Wohnen und Lampen. Listen und Formen, Setzen und Abbauen, Wasser, Strom, Waschmaschine, Kamin, Schalten von Hand.</summary>
public static class HouseTests
{
    private const int Top = 2, Bottom = 3;
    /// <summary>Anna blickt nach Osten: Die Wand liegt in Richtung 1.</summary>
    private const int East = 1;

    private static IEnumerable<BlockDef> Blocks => Enumerable.Range(HouseIds.First, HouseIds.EndKinds - HouseIds.First).Select(i => BlockRegistry.Get((ushort)i));

    private static ushort Of(HousePart part, int style = 0, int facing = 0, int phase = 0, int half = 0, int mount = 0) => HouseIds.Make(part, style, facing, phase, half, mount);

    private static Rig OnFloor()
    {
        var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        rig.Build([.. from x in Enumerable.Range(-2, 12) from z in Enumerable.Range(-4, 9) select (rig.At(x, -1, z), BlockIds.Stone)]);
        return rig;
    }

    private static void Ticks(Rig rig, int n)
    {
        long until = rig.Server.TickForTest + n;
        Assert.Eventually(() => rig.Server.TickForTest >= until, rig.Pump, $"{n} Takte");
    }

    private static bool Said(Rig rig, string part) => rig.Chats.Any(c => c.Contains(part));

    /// <summary>Becken, Pumpe mit Windrotor (60 l/min) und Rohre am Boden nach Osten bis Feld 5.</summary>
    private static BlockPos Water(Rig rig)
    {
        rig.Build([.. Enumerable.Range(-2, 7).Select(x => (rig.At(x, -1, -1), BlockIds.Air))]); // die Flügel reichen unter den Boden
        rig.Build((rig.At(0, -1, -3), BlockIds.Stone), (rig.At(-1, 0, -3), BlockIds.Stone), (rig.At(0, 0, -4), BlockIds.Stone), (rig.At(0, 0, -2), BlockIds.Stone), (rig.At(1, 0, -3), Facings.Make(BlockIds.Pump, 1)),
            (rig.At(1, 1, -3), PowerNet.Gear(3, 4)), (rig.At(1, 1, -2), BlockIds.AxleZ), (rig.At(1, 1, -1), Rotors.Make(RotorKind.WindSmall, 1, 2)), (rig.At(0, 0, -3), BlockIds.Water),
            (rig.At(2, 0, -3), BlockIds.WaterPipe), (rig.At(3, 0, -3), BlockIds.WaterPipe), (rig.At(4, 0, -3), BlockIds.WaterPipe));
        return rig.At(4, 1, -3);
    }

    private static void Connected(Rig rig, BlockPos at)
    {
        string? why = null;
        bool Wet() { why = $"{rig.Server.WaterAt(at)}, Pumpe {rig.Server.WaterAt(rig.At(1, 0, -3))}, Kraft {rig.Server.PowerAt(rig.At(1, 1, -3))}"; return rig.Server.WaterAt(at) is { Supply: > 0 }; }
        try { Assert.Eventually(Wet, rig.Pump, "am Wassernetz"); }
        catch (Exception e) { throw new Exception($"{e.Message}: {why}"); }
    }

    // ---------------- Listen ----------------

    [Test]
    public static void EverythingHasANameAWayToGetItAndALook()
    {
        var listed = ItemCatalog.Listed.Select(d => d.Id).ToHashSet();
        var made = Recipes.All.Select(r => r.Output.Id).ToHashSet();
        var pack = ContentPacks.Of(ContentId.House);
        var names = new HashSet<string>();
        foreach (var b in Blocks)
        {
            ushort item = HouseIds.ItemOf(b.Id);
            var s = HouseIds.Of(b.Id);
            Assert.Equal(b.Id, HouseIds.Make(s.Kind, s.Style, s.Facing, s.Phase, s.Half, s.MountNo), $"{b.Key}: Kennung hin und zurück");
            Assert.True(b.Drop == item && b.Name == BlockRegistry.Get(item).Name && b.Name.Length > 0, $"{b.Key}: gibt {b.Drop}, Gegenstand {item}");
            Assert.Equal(item == b.Id, listed.Contains(b.Id), $"{b.Key}: nur der Gegenstand steht im Katalog");
            Assert.True(ContentPacks.Owner(b.Id) == pack && b.Hardness > 0, $"{b.Key}: gehört dem Paket und lässt sich abbauen");
            Assert.Equal(ItemRegistry.MaxStack(item), ItemRegistry.MaxStack(b.Id), $"{b.Key}: Stapel");
            if (s.Kind.Faces == 4) Assert.True(Facings.Has(b.Id) && Facings.Of(b.Id) == s.Facing, $"{b.Key}: Richtung");
            Assert.True((HouseShapes.Joins(b.Id) ? Models.Connected(b.Id, 0) : Models.Block(b.Id)) is { Count: > 0 }, $"{b.Key}: Form");
            if (item != b.Id) continue;
            Assert.True(made.Contains(item), $"{b.Name}: Rezept");
            Assert.True(Models.Item(item).Indices.Count > 0, $"{b.Name}: Form in der Hand");
            Assert.True(pack.Explains(item) && pack.Source(item) is { Length: > 20 }, $"{b.Name}: Kurztext");
            Assert.True(names.Add(b.Name), $"{b.Name}: Name doppelt");
        }
        Assert.True(names.Count > 130, $"{names.Count} Gegenstände");
        Assert.True(made.Contains(HouseIds.RawCeramic) && FireRules.Fired(HouseIds.RawCeramic) == HouseIds.Ceramic && FireRules.KilnBatch(HouseIds.RawCeramic) == 12, "Keramik kommt aus der Brenngrube");
    }

    [Test]
    public static void EveryRecipeGivesItsOwnThing()
    {
        var own = Recipes.All.Where(r => r.Id is >= HouseIds.FirstRecipe and < HouseIds.FirstRecipe + HouseIds.Recipes).ToList();
        Assert.Equal(own.Count, own.Select(r => r.Id).Distinct().Count(), "jede Nummer einmal");
        Assert.Equal(own.Count, own.Select(r => r.Output.Id).Distinct().Count(), "je Stück ein Rezept");
        foreach (var twice in Recipes.All.Where(r => r.Shape is not null).GroupBy(r => $"{r.Shape}|{string.Join(',', r.Inputs)}|{r.Tool}").Where(g => g.Count() > 1 && g.Any(own.Contains)))
            Assert.True(false, "gleiche Zutaten: " + string.Join(", ", twice.Select(r => ItemRegistry.Get(r.Output.Id).Name)));
        foreach (var r in own)
            Assert.True(r.Inputs.Where(i => i < Recipes.AnyBoard).All(i => ItemRegistry.Exists(i) || BlockRegistry.Exists(i)), $"{ItemRegistry.Get(r.Output.Id).Name}: Zutaten gibt es");
    }

    [Test]
    public static void EveryPictureOfItsOwn()
    {
        var seen = new Dictionary<int, int>();
        for (int t = BlockRegistry.TileHouse0; t < BlockRegistry.TileHouse0 + HousePack.AllTiles; t++)
        {
            var hash = new HashCode();
            int painted = 0;
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                var c = HousePack.OwnTexel(t, x, y) ?? throw new Exception($"Kachel {t - BlockRegistry.TileHouse0}: leer");
                hash.Add(c);
                if (c.A != 0) painted++;
            }
            Assert.True(painted > 200, $"Kachel {t - BlockRegistry.TileHouse0}: nur {painted} Punkte");
            Assert.True(seen.TryAdd(hash.ToHashCode(), t), $"Kachel {t - BlockRegistry.TileHouse0}: wie {seen.GetValueOrDefault(hash.ToHashCode()) - BlockRegistry.TileHouse0}");
        }
        Assert.True(HousePack.OwnTexel(BlockRegistry.TileHouse0 - 1, 0, 0) is null && HousePack.OwnTexel(BlockRegistry.TileHouse0 + HousePack.AllTiles, 0, 0) is null, "nur die eigenen");
    }

    // ---------------- Zusammenwachsen ----------------

    /// <summary>Jeder Zustand lässt sich als Welt bauen, mit Licht, Glühen und Kabelstummeln: je 64 Stück mit Abstand in einem Chunk über festem Boden.</summary>
    [Test]
    public static void EveryStateBuildsAsWorld()
    {
        var all = BlockRegistry.All.Select(d => d.Id).Where(i => i >= HouseIds.First && i < HouseIds.End).ToArray();
        for (int from = 0; from < all.Length; from += 64)
        {
            var map = new ChunkMap();
            for (int cx = -1; cx <= 1; cx++)
            for (int cz = -1; cz <= 1; cz++)
            for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Stone : BlockIds.Air));
            int size = WorldConstants.ChunkSize, y = 3 * size;
            for (int i = 0; i < 64 && from + i < all.Length; i++)
            {
                var p = new BlockPos(i % 4 * size / 4 + 2, y + i / 16 * size / 4 + 1, i / 4 % 4 * size / 4 + 2);
                map.SetBlock(p, all[from + i]);
                if (Electrics.Is(all[from + i])) for (int d = 0; d < 6; d++) map.SetBlock(PowerNet.Step(p, d), BlockIds.Battery); // Kabelstummel nach jeder Seite
            }
            Assert.True(ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque.VertexCount > 0, $"ab {BlockRegistry.Get(all[from]).Key}");
        }
    }

    [Test]
    public static void CountersAndSofasGrowTogether()
    {
        foreach (var part in (HousePart[])[HousePart.Base, HousePart.Sofa])
        {
            var map = new ChunkMap();
            for (int cx = -1; cx <= 0; cx++)
            for (int cz = -1; cz <= 0; cz++)
                map.PutChunk(new Chunk(new ChunkPos(cx, 0, cz), BlockIds.Air));
            ushort id = Of(part);
            int Mask() => Models.ConnectMask(id, (dx, dy, dz) => map.GetBlock(dx, 5 + dy, dz));
            map.SetBlock(new BlockPos(0, 5, 0), id);
            int alone = Mask();
            map.SetBlock(new BlockPos(1, 5, 0), Of(part, 1));
            int right = Mask();
            map.SetBlock(new BlockPos(-1, 5, 0), id);
            int both = Mask();
            map.SetBlock(new BlockPos(1, 5, 0), BlockIds.Air);
            int left = Mask();
            Assert.Equal(4, new[] { alone, right, both, left }.Distinct().Count(), $"{part}: allein, rechts, links, beide ({alone}, {right}, {left}, {both})");
            map.SetBlock(new BlockPos(1, 5, 0), Of(part, 0, 3)); // Rücken nach Westen oder Osten: um die Ecke
            map.SetBlock(new BlockPos(-1, 5, 0), BlockIds.Air);
            int turned = Mask();
            map.SetBlock(new BlockPos(1, 5, 0), Of(part, 0, 2)); // Rücken an Rücken gehört nicht zusammen
            Assert.Equal(alone, Mask(), $"{part}: verkehrt herum nebeneinander wächst nichts zusammen");
            map.SetBlock(new BlockPos(1, 5, 0), BlockIds.Air);
            map.SetBlock(new BlockPos(0, 5, 1), Of(part, 0, 1));
            int front = Mask();
            Assert.True(front != alone || turned != alone, $"{part}: über Eck wächst es zusammen");
            foreach (int mask in (int[])[alone, right, both, left, turned, front]) Assert.True(Models.Connected(id, mask) is { Count: > 5 }, $"{part}: Form {mask}");
        }
    }

    // ---------------- Setzen und Abbauen ----------------

    [Test]
    public static void PiecesOfSeveralBlocksStandAndGoTogether()
    {
        using var rig = OnFloor();
        foreach (var part in (HousePart[])[HousePart.Tub, HousePart.Shower, HousePart.TallClock, HousePart.ArcLamp, HousePart.LampPost])
        {
            ushort item = Of(part);
            var p = rig.At(3);
            rig.Hold(item, 1);
            rig.Place(p, Top, Of(part, facing: East), $"{part} steht");
            var group = HouseIds.Group(p, Of(part, facing: East)).ToList();
            Assert.Equal(HouseIds.Kind(part).Halves, group.Count, $"{part}: Teile");
            Assert.Eventually(() => group.All(g => rig.Block(g.Pos) == g.Id), rig.Pump, $"{part}: alle Teile stehen");
            Assert.Equal(0, rig.Settled(item), $"{part}: eines verbraucht");
            rig.Client.RequestBreak(group[^1].Pos);
            Assert.Eventually(() => group.All(g => rig.Block(g.Pos) == BlockIds.Air), rig.Pump, $"{part}: alle Teile sind weg");
            Assert.Equal(1, rig.Settled(item), $"{part}: eines kommt zurück");
        }
        // kein Platz: nichts wird gesetzt
        rig.Build((rig.At(3, 1), BlockIds.Stone));
        rig.Hold(Of(HousePart.Shower), 1);
        int before = rig.Settled(Of(HousePart.Shower));
        rig.Client.RequestPlace(rig.At(3), Top);
        Assert.Eventually(() => Said(rig, "zwei freie Blöcke übereinander"), rig.Pump, "Dusche unter einem Block: Hinweis");
        Assert.Equal(before, rig.Settled(Of(HousePart.Shower)), "und sie bleibt in der Hand");
    }

    [Test]
    public static void WhatHangsNeedsAWallAndFallsWithoutIt()
    {
        using var rig = OnFloor();
        BlockPos p = rig.At(3, 1), wall = rig.At(4, 1);
        rig.Hold(Of(HousePart.Mirror), 1);
        rig.Client.RequestPlace(rig.At(3), Top);
        Assert.Eventually(() => Said(rig, "eine feste Wand"), rig.Pump, "ohne Wand kein Spiegel");
        rig.Build((wall, BlockIds.Planks));
        foreach (var part in (HousePart[])[HousePart.WallCabinet, HousePart.Basin, HousePart.Mirror, HousePart.TowelRail, HousePart.CoatRack, HousePart.WallClock, HousePart.WallLight])
        {
            ushort item = Of(part);
            rig.Build((wall, BlockIds.Planks));
            rig.Hold(item, 1);
            rig.Place(p, 0, Of(part, facing: East), $"{part} hängt");
            rig.Client.RequestBreak(wall);
            Assert.Eventually(() => rig.Block(p) == BlockIds.Air, rig.Pump, $"{part}: ohne Wand fällt es");
            Assert.Equal(1, rig.Settled(item), $"{part}: eines liegt da");
        }
        // Leuchtröhre: unten an einen Block gesetzt hängt sie an der Decke
        rig.Build((rig.At(3, 2), BlockIds.Stone));
        rig.Hold(Of(HousePart.Tube), 1);
        rig.Place(p, Bottom, Of(HousePart.Tube, facing: East, mount: 0), "Leuchtröhre an der Decke");
    }

    [Test]
    public static void CabinetsKeepThingsAndGiveThemBack()
    {
        foreach (var (part, slots) in ((HousePart, int)[])[(HousePart.Base, 16), (HousePart.Drawers, 16), (HousePart.Dresser, 16), (HousePart.WallCabinet, 8), (HousePart.Nightstand, 8), (HousePart.Washer, 6)])
            Assert.Equal(slots, ContainerRules.SlotCount(ContainerRules.KindOf(Of(part))), $"{part}: Felder");
        Assert.Equal(ContainerKind.HouseSmallCabinet, ContainerRules.KindOf(Of(HousePart.Mirror, 2)), "Spiegelschrank hat Fächer");
        Assert.Equal(ContainerKind.None, ContainerRules.KindOf(Of(HousePart.Mirror)), "ein Spiegel nicht");
        using var rig = OnFloor();
        var p = rig.At(2);
        rig.Build((p, Of(HousePart.Drawers, facing: East)));
        rig.Server.PutInContainerForTest(p, 3, new ItemStack(ItemIds.Cup, 5));
        rig.Hold(ItemIds.Stick, 1);
        rig.Client.RequestBreak(p);
        Assert.Eventually(() => rig.Total(ItemIds.Cup) == 5 && rig.Total(Of(HousePart.Drawers)) == 1, rig.Pump, "Inhalt und Schrank kommen heraus");
    }

    // ---------------- Wasser ----------------

    [Test]
    public static void TheTapNeedsAPumpAndFillsVessels()
    {
        using var rig = OnFloor();
        var sink = rig.At(4, 0, -2); // das Rohr liegt dahinter
        ushort off = Of(HousePart.Sink, facing: 0), on = Of(HousePart.Sink, facing: 0, phase: 1);
        rig.Build((sink, off));
        rig.Hold(ItemIds.Bucket, 1);
        rig.Client.UseBlock(sink);
        Assert.Eventually(() => Said(rig, "Kein Wasser"), rig.Pump, "ohne Rohr kein Wasser");
        Water(rig);
        Connected(rig, sink);
        Ticks(rig, 25);
        Assert.True(rig.Server.WaterAt(sink) is { Got: 0 }, "zu: verbraucht nichts");
        rig.Client.UseBlock(sink);
        Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.BucketWater, rig.Pump, "Eimer voll");
        rig.Client.UseBlock(sink);
        Assert.Eventually(() => rig.Client.Inventory[0].Id == ItemIds.Bucket, rig.Pump, "in den Abfluss gegossen");
        rig.Hold(ItemIds.Cup, 1);
        rig.Client.UseBlock(sink);
        Assert.Eventually(() => Said(rig, "Becher Wasser"), rig.Pump, "getrunken");
        Assert.Equal(1, rig.Settled(ItemIds.Cup), "der Becher bleibt");

        rig.Hold(BlockIds.Air, 0);
        rig.Client.UseBlock(sink);
        Assert.Eventually(() => rig.Block(sink) == on && rig.Server.WaterAt(sink) is { Got: > 0 }, rig.Pump, "läuft und verbraucht Wasser");
        rig.Client.UseBlock(sink);
        Assert.Eventually(() => rig.Block(sink) == off, rig.Pump, "zugedreht");
        rig.Client.UseBlock(sink);
        Assert.Eventually(() => rig.Block(sink) == on, rig.Pump, "wieder auf");
        rig.Server.SetBlocks((rig.At(3, 0, -3), BlockIds.Air));
        Assert.Eventually(() => rig.Block(sink) == off, rig.Pump, "Rohr unterbrochen: Der Hahn geht zu");
    }

    [Test]
    public static void TheTubFillsAndWarms()
    {
        using var rig = OnFloor();
        BlockPos tap = rig.At(4, 0, -2), head = rig.At(5, 0, -2);
        ushort Tub(int half, int phase) => Of(HousePart.Tub, facing: 0, phase: phase, half: half);
        rig.Build((tap, Tub(0, 0)), (head, Tub(1, 0)));
        Water(rig);
        Connected(rig, tap);
        Ticks(rig, 25);
        rig.Hold(BlockIds.Air, 0);
        rig.Client.UseBlock(tap);
        Assert.Eventually(() => rig.Block(tap) == Tub(0, HouseIds.TubLevels) && rig.Block(head) == Tub(1, HouseIds.TubLevels), rig.Pump, "beide Hälften: Wasser läuft");
        Assert.Eventually(() => rig.Block(tap) == Tub(0, HouseIds.TubFull) && rig.Block(head) == Tub(1, HouseIds.TubFull), rig.Pump, "voll, der Hahn ist zu", 60000);

        rig.Server.AirTemperatureForTest = -10;
        Assert.Eventually(() => rig.Server.BodyForTest("Anna") is { Felt: < 5 }, rig.Pump, "draußen ist es kalt");
        rig.Client.SendMove(new Vec3d(head.X + 0.5, head.Y, head.Z + 1.5), 0, 0);
        rig.Client.UseBlock(head);
        Assert.Eventually(() => rig.Client.OwnSeat?.At == head, rig.Pump, "in der Wanne");
        Assert.Eventually(() => rig.Server.BodyForTest("Anna") is { Felt: >= GameServer.BathWarmth }, rig.Pump, "warm");
        Assert.Eventually(() => rig.Server.WetnessForTest("Anna") > 0.9f, rig.Pump, "und nass");

        rig.Client.UseBlock(tap, sneak: true);
        Assert.Eventually(() => rig.Block(tap) == Tub(0, 0) && rig.Block(head) == Tub(1, 0), rig.Pump, "Stöpsel gezogen: leer");
        Assert.Eventually(() => rig.Client.OwnSeat is null, rig.Pump, "in der leeren Wanne sitzt niemand");

        // ohne Leitung: drei Eimer
        rig.Hold(ItemIds.BucketWater, 1);
        rig.Client.UseBlock(tap);
        Assert.Eventually(() => rig.Block(tap) == Tub(0, 1) && rig.Client.Inventory[0].Id == ItemIds.Bucket, rig.Pump, "ein Eimer: eine Stufe");
    }

    [Test]
    public static void TheShowerWarmsAndTheTowelDries()
    {
        using var rig = OnFloor();
        BlockPos foot = rig.At(4, 0, -2), towel = rig.At(2, 1, 2);
        rig.Build((foot, Of(HousePart.Shower)), (foot.Offset(0, 1, 0), Of(HousePart.Shower, half: 1)), (rig.At(3, 1, 2), BlockIds.Stone), (towel, Of(HousePart.TowelRail, facing: East)));
        Water(rig);
        Connected(rig, foot);
        Ticks(rig, 25);
        rig.Hold(BlockIds.Air, 0);
        rig.Client.UseBlock(foot.Offset(0, 1, 0));
        Assert.Eventually(() => HouseIds.Runs(rig.Block(foot)) && HouseIds.Runs(rig.Block(foot.Offset(0, 1, 0))), rig.Pump, "läuft oben und unten");
        rig.Server.AirTemperatureForTest = 0;
        rig.Client.SendMove(new Vec3d(foot.X + 0.5, foot.Y + 0.1, foot.Z + 0.5), 0, 0);
        Assert.Eventually(() => rig.Server.BodyForTest("Anna") is { Felt: >= GameServer.ShowerWarmth }, rig.Pump, "warm unter der Dusche");
        Assert.Eventually(() => rig.Server.WetnessForTest("Anna") > 0.5f, rig.Pump, "nass");
        rig.Stand();
        rig.Client.UseBlock(towel);
        Assert.Eventually(() => rig.Server.WetnessForTest("Anna") < 0.02f, rig.Pump, "abgetrocknet");
    }

    [Test]
    public static void TheToiletFlushesByItself()
    {
        using var rig = OnFloor();
        var p = rig.At(4, 0, -2);
        rig.Build((p, Of(HousePart.Toilet)));
        Water(rig);
        Connected(rig, p);
        Ticks(rig, 25);
        rig.Hold(BlockIds.Air, 0);
        rig.Client.UseBlock(p, sneak: true);
        Assert.Eventually(() => HouseIds.Runs(rig.Block(p)), rig.Pump, "spült");
        Assert.Eventually(() => rig.Block(p) == Of(HousePart.Toilet), rig.Pump, "und hört von selbst auf");
        rig.Client.UseBlock(p);
        Assert.Eventually(() => rig.Client.OwnSeat?.At == p, rig.Pump, "hingesetzt");
    }

    // ---------------- Strom ----------------

    [Test]
    public static void DevicesNeedPowerAndSwitchByHand()
    {
        using var rig = OnFloor();
        BlockPos battery = rig.At(2), lamp = rig.At(3), radio = rig.At(2, 0, 1), fan = rig.At(2, 0, -1), post = rig.At(1);
        rig.Build((battery, BlockIds.Battery), (lamp, Of(HousePart.TableLamp)), (radio, Of(HousePart.Radio)), (fan, Of(HousePart.StandFan)),
            (post, Of(HousePart.LampPost)), (post.Offset(0, 1, 0), Of(HousePart.LampPost, half: 1)), (post.Offset(0, 2, 0), Of(HousePart.LampPost, half: 2)));
        Ticks(rig, 25);
        Assert.Equal(Of(HousePart.TableLamp), rig.Block(lamp), "ohne Strom dunkel");
        rig.Server.SetBatteryForTest(battery, 1);
        foreach (var (at, part, half) in ((BlockPos, HousePart, int)[])[(lamp, HousePart.TableLamp, 0), (radio, HousePart.Radio, 0), (fan, HousePart.StandFan, 0), (post, HousePart.LampPost, 0), (post.Offset(0, 2, 0), HousePart.LampPost, 2)])
            Assert.Eventually(() => rig.Block(at) == Of(part, phase: HouseIds.On, half: half), rig.Pump, $"{part}, Teil {half}: an");
        Assert.True(BlockRegistry.Get(rig.Block(post.Offset(0, 2, 0))).LightEmission == 15 && BlockRegistry.Get(rig.Block(post)).LightEmission == 0, "der Mast leuchtet oben");
        rig.Hold(ItemIds.Stick, 1); // auch mit etwas in der Hand
        rig.Client.UseBlock(lamp);
        Assert.Eventually(() => rig.Block(lamp) == Of(HousePart.TableLamp, phase: HouseIds.Off), rig.Pump, "von Hand aus");
        Ticks(rig, 25);
        Assert.True(rig.Block(lamp) == Of(HousePart.TableLamp, phase: HouseIds.Off) && rig.Server.GridAt(lamp) is { Want: 0 }, "bleibt aus und verbraucht nichts");
        rig.Client.UseBlock(lamp);
        Assert.Eventually(() => rig.Block(lamp) == Of(HousePart.TableLamp, phase: HouseIds.On), rig.Pump, "wieder an");
        rig.Client.UseBlock(post.Offset(0, 1, 0));
        Assert.Eventually(() => Enumerable.Range(0, 3).All(h => rig.Block(post.Offset(0, h, 0)) == Of(HousePart.LampPost, phase: HouseIds.Off, half: h)), rig.Pump, "Laternenmast: alle drei Teile aus");
        rig.Server.SetBatteryForTest(battery, 0);
        Assert.Eventually(() => rig.Block(radio) == Of(HousePart.Radio), rig.Pump, "Akku leer: Radio verstummt");
    }

    [Test]
    public static void ARowOfTubesNeedsOneCable()
    {
        using var rig = OnFloor();
        rig.Build([.. Enumerable.Range(2, 5).Select(x => (rig.At(x, 2), BlockIds.Stone)), (rig.At(1, 1), BlockIds.Battery), .. Enumerable.Range(2, 4).Select(x => (rig.At(x, 1), Of(HousePart.Tube, facing: 0)))]);
        rig.Server.SetBatteryForTest(rig.At(1, 1), 1);
        Assert.Eventually(() => Enumerable.Range(2, 4).All(x => rig.Block(rig.At(x, 1)) == Of(HousePart.Tube, phase: HouseIds.On)), rig.Pump, "alle vier leuchten");
        rig.Hold(BlockIds.Air, 0);
        rig.Client.UseBlock(rig.At(3, 1));
        Assert.Eventually(() => Enumerable.Range(2, 4).All(x => rig.Block(rig.At(x, 1)) == Of(HousePart.Tube, phase: HouseIds.Off)), rig.Pump, "ein Klick schaltet die Reihe aus");
    }

    [Test]
    public static void AFanCoolsWhenItIsHot()
    {
        using var rig = OnFloor();
        rig.Server.AirTemperatureForTest = 36;
        rig.Hold(BlockIds.Air, 0);
        Assert.Eventually(() => rig.Server.BodyForTest("Anna") is { Felt: > 30 }, rig.Pump, "heiß");
        double before = rig.Server.BodyForTest("Anna")!.Value.Felt;
        rig.Build((rig.At(3), BlockIds.Battery), (rig.At(2), Of(HousePart.StandFan)));
        rig.Server.SetBatteryForTest(rig.At(3), 1);
        Assert.Eventually(() => rig.Server.BodyForTest("Anna") is { } b && b.Felt <= before - GameServer.FanCooling + 0.5, rig.Pump, "der Ventilator kühlt");
    }

    [Test]
    public static void TheWasherTakesTheDyeOut()
    {
        ushort red = ItemIds.LinenOf(Dye.Red);
        Assert.True(Laundry.Washable(red) && Laundry.IsDyed(new ItemStack(red, 3)) && Laundry.Washed(new ItemStack(red, 3)) is { Id: ItemIds.MordantLinen, Count: 3 }, "Leinen wird wieder gebeizt");
        Assert.True(!Laundry.Washable(BlockIds.Dirt) && !Laundry.IsDyed(new ItemStack(ItemIds.Linen, 1)), "Erde gehört nicht hinein, Ungefärbtes bleibt");
        ushort shirt = ItemRegistry.All.Select(d => d.Id).First(Wardrobe.Carries);
        var dyed = new ItemStack(shirt, 1) { Hue = 1 };
        Assert.True(Laundry.IsDyed(dyed) && Laundry.Washed(dyed) is { Hue: 0 } plain && plain.Id == shirt, "Kleider verlieren ihre Farbe");

        using var rig = OnFloor();
        BlockPos p = rig.At(4, 0, -2), battery = rig.At(5, 0, -2);
        rig.Build((p, Of(HousePart.Washer)), (battery, BlockIds.Battery));
        rig.Server.SetBatteryForTest(battery, 1);
        Water(rig);
        Connected(rig, p);
        Ticks(rig, 25);
        Assert.True(rig.Server.GridAt(p) is { Want: 0 }, "leer will sie keinen Strom");
        rig.Server.PutInContainerForTest(p, 0, new ItemStack(red, 4));
        Assert.Eventually(() => HouseIds.Runs(rig.Block(p)), rig.Pump, "läuft an");
        Assert.Eventually(() => rig.Server.ContainerSlotsForTest(p)[0] is { Id: ItemIds.MordantLinen, Count: 4 }, rig.Pump, "gewaschen", 60000);
        Assert.Eventually(() => !HouseIds.Runs(rig.Block(p)), rig.Pump, "und steht wieder");
    }

    // ---------------- Wohnen ----------------

    [Test]
    public static void SofaClockPlateAndCoatRack()
    {
        using var rig = OnFloor();
        BlockPos sofa = rig.At(2), clock = rig.At(2, 1, 1), plate = rig.At(2, 0, -1), rack = rig.At(2, 1, -2);
        rig.Build((rig.At(3, 1, 1), BlockIds.Stone), (rig.At(3, 1, -2), BlockIds.Stone), (sofa, Of(HousePart.Sofa, facing: East)), (clock, Of(HousePart.WallClock, facing: East)),
            (plate, Of(HousePart.Crockery, HouseIds.WarePlate)), (rack, Of(HousePart.CoatRack, facing: East)));
        rig.Hold(ItemIds.Bread, 2);
        rig.Client.UseBlock(plate);
        Assert.Eventually(() => rig.Server.ContainerSlotsForTest(plate)[0] is { Id: ItemIds.Bread, Count: 1 }, rig.Pump, "ein Brot auf dem Teller");
        rig.Client.UseBlock(plate);
        Assert.Eventually(() => Said(rig, "kein Platz"), rig.Pump, "mehr passt nicht");
        rig.Client.UseBlock(rack);
        Assert.Eventually(() => Said(rig, "An die Haken"), rig.Pump, "Brot hängt niemand auf");
        ushort coat = ItemRegistry.All.Select(d => d.Id).First(Wardrobe.Carries);
        rig.Hold(coat, 1);
        rig.Client.UseBlock(rack);
        Assert.Eventually(() => rig.Server.ContainerSlotsForTest(rack)[0].Id == coat, rig.Pump, "Kleid am Haken");
        rig.Client.UseBlock(rack);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(coat) == 1, rig.Pump, "und wieder in der Hand");
        rig.Client.UseBlock(clock);
        Assert.Eventually(() => Said(rig, "Es ist "), rig.Pump, "die Uhr sagt die Zeit");
        rig.Client.UseBlock(sofa);
        Assert.Eventually(() => rig.Client.OwnSeat?.At == sofa, rig.Pump, "auf dem Sofa");
    }

    [Test]
    public static void ClocksShowTheTime()
    {
        double Hour(double h) => HouseMotions.Angle(Models.HouseMotion.HourHand, h, 0, false);
        double Minute(double h) => HouseMotions.Angle(Models.HouseMotion.MinuteHand, h, 0, false);
        Assert.True(Hour(0) == 0 && Hour(12) == 0 && Minute(12) == 0, "Mittag und Mitternacht: beide oben");
        Assert.True(Hour(3) == -90 && Hour(15) == -90 && Hour(18.5) == -195, "im Uhrzeigersinn, nachmittags wie vormittags");
        Assert.True(System.Math.Abs(Minute(9.25) + 90) < 1e-9, "Viertel nach neun");
        Assert.True(HouseMotions.Strikes(0) == 12 && HouseMotions.Strikes(1) == 1 && HouseMotions.Strikes(12.4) == 12 && HouseMotions.Strikes(17) == 5, "Schläge");
        for (double t = 0; t < 40; t += 0.05)
        {
            Assert.True(System.Math.Abs(HouseMotions.Angle(Models.HouseMotion.Pendulum, 0, t, false)) <= HouseMotions.Swing, "das Pendel bleibt im Kasten");
            double turn = HouseMotions.Angle(Models.HouseMotion.Drum, 0, t + 0.01, true) - HouseMotions.Angle(Models.HouseMotion.Drum, 0, t, true);
            Assert.True(System.Math.Abs(turn) < 5 || System.Math.Abs(turn) > 350, $"die Trommel springt nicht ({t:0.00}: {turn:0.0}°)");
        }
        foreach (var part in (HousePart[])[HousePart.WallClock, HousePart.TallClock, HousePart.CeilingFan, HousePart.StandFan, HousePart.Washer]) Assert.True(Models.HouseMoving(Of(part)).Count > 0, $"{part}: bewegt sich");
    }

    [Test]
    public static void TheFireplaceBurnsAndWarmsTheHouse()
    {
        for (int style = 0; style < 3; style++)
        {
            ushort cold = Of(HousePart.Fireplace, style), lit = Of(HousePart.Fireplace, style, phase: 1);
            Assert.True(Stoves.Of(cold) is { HeatsHouse: true } && Stoves.Of(lit) == Stoves.Of(cold) && Stoves.IsLit(lit) && !Stoves.IsLit(cold), $"Kamin {style}: ein Herd, der heizt");
            Assert.True(BlockRegistry.Get(lit).LightEmission == 14 && BlockRegistry.Get(cold).LightEmission == 0, "Feuerschein");
            Assert.True(Flames.Of(lit).Count > 0 && Flames.Of(cold).Count == 0, "Flammen");
        }
        using var rig = OnFloor();
        rig.Server.AirTemperatureForTest = -5;
        var p = rig.At(2);
        rig.Build((p, Of(HousePart.Fireplace, facing: East)));
        rig.Hold(BlockIds.Air, 0);
        rig.Server.PutInContainerForTest(p, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 8));
        rig.Server.LightForTest(p);
        Assert.Eventually(() => rig.Block(p) == Of(HousePart.Fireplace, facing: East, phase: 1), rig.Pump, "brennt");
        Assert.Eventually(() => rig.Server.BodyForTest("Anna") is { NearHeat: true }, rig.Pump, "und wärmt");
    }

    // ---------------- Lampen von früher ----------------

    [Test]
    public static void OldLampsSwitchWithTheEmptyHand()
    {
        using var rig = OnFloor();
        var candle = Lamps.ByKey("candle").First;
        var tall = Lamps.Kinds.First(k => k.Tall);
        ushort bulb = ElectricLamps.Kinds[0].First;
        BlockPos a = rig.At(2), b = rig.At(2, 0, 1), c = rig.At(2, 0, -1);
        rig.Build((a, candle), (b, tall.First), (b.Offset(0, 1, 0), (ushort)(tall.First + 1)), (c, BlockIds.OilLamp));
        rig.Hold(ItemIds.Stick, 1);
        rig.Client.UseBlock(a);
        Ticks(rig, 10);
        Assert.Equal(candle, rig.Block(a), "mit etwas in der Hand geschieht nichts");
        rig.Hold(BlockIds.Air, 0);
        foreach (var at in (BlockPos[])[a, b, c])
        {
            ushort lit = rig.Block(at);
            rig.Client.UseBlock(at);
            Assert.Eventually(() => rig.Block(at) == SnuffedLamps.Out(lit), rig.Pump, $"{BlockRegistry.Get(lit).Name}: aus");
            Assert.True(BlockRegistry.Get(rig.Block(at)).LightEmission == 0 && Flames.Of(rig.Block(at)).Count == 0, "dunkel, ohne Flamme");
        }
        Assert.Eventually(() => SnuffedLamps.Is(rig.Block(b.Offset(0, 1, 0))), rig.Pump, "auch der Kopf der hohen");
        rig.Client.UseBlock(a);
        Assert.Eventually(() => rig.Block(a) == candle, rig.Pump, "wieder angezündet");
        rig.Client.RequestBreak(c);
        Assert.Eventually(() => rig.Total(BlockIds.OilLamp) == 1, rig.Pump, "gelöscht abgebaut gibt dieselbe Lampe");
        for (int i = 0; i < SnuffedLamps.Count; i++)
        {
            ushort dark = (ushort)(HouseIds.Snuffed + i), lit = SnuffedLamps.Lit(dark);
            Assert.True(SnuffedLamps.Out(lit) == dark && BlockRegistry.Get(dark).Drop == BlockRegistry.Get(lit).Drop && Models.Block(dark) is { Count: > 0 }, $"{BlockRegistry.Get(lit).Key}: gelöscht");
        }

        BlockPos battery = rig.At(3, 0, 2), light = rig.At(2, 0, 2);
        rig.Build((battery, BlockIds.Battery), (light, bulb));
        rig.Server.SetBatteryForTest(battery, 1);
        Assert.Eventually(() => BlockRegistry.Get(rig.Block(light)).LightEmission > 0, rig.Pump, "Glühlampe an");
        rig.Client.UseBlock(light);
        Assert.Eventually(() => ElectricLamps.IsSwitchedOff(rig.Block(light)), rig.Pump, "Glühlampe von Hand aus");
        Ticks(rig, 25);
        Assert.True(ElectricLamps.IsSwitchedOff(rig.Block(light)) && !(rig.Server.GridAt(light) is { Want: > 0 }), "bleibt aus");
        rig.Client.UseBlock(light);
        Assert.Eventually(() => BlockRegistry.Get(rig.Block(light)).LightEmission > 0, rig.Pump, "und wieder an");
    }
}
