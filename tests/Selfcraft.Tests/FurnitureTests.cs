using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Möbel: Formen und Körper, Setzen und Zusammenwachsen, Bezüge, Sitzen und Aufstehen, was auf Tischen steht.</summary>
public static class FurnitureTests
{
    private static readonly ushort[] Seats = [Furniture.Stump, Furniture.Stump + 1, Furniture.Tripod, Furniture.Bench, Furniture.Chair, Furniture.Armchair, Furniture.TubeChair, Furniture.OfficeChair];
    private static readonly ushort[] Tables = [Furniture.StoneTable, Furniture.SideTable, Furniture.WoodTable, Furniture.SteelTable, Furniture.Desk];

    /// <summary>Leere Welt mit einem Steinboden bei y = 9 rings um (8, 10, 8).</summary>
    private static ChunkMap Floor()
    {
        var world = new ChunkMap();
        world.PutChunk(new Chunk(new ChunkPos(0, 0, 0)));
        for (int x = 0; x < 16; x++)
        for (int z = 0; z < 16; z++) world.SetBlock(new BlockPos(x, 9, z), BlockIds.Stone);
        return world;
    }

    private static readonly BlockPos At = new(8, 10, 8);

    /// <summary>Anna auf einem Steinboden, frei in der Luft.</summary>
    private static Rig OnFloor()
    {
        var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(-1, 9) from z in Enumerable.Range(-2, 6) select (rig.At(x, -1, z), BlockIds.Stone)]);
        return rig;
    }

    // ---------------- Tabelle, Rezepte, Formen ----------------

    [Test]
    public static void EveryPieceIsMadeAndExplained()
    {
        Assert.Equal(Seats.Length - 1 + Tables.Length, Furniture.Kinds.Length, "alle Möbel sind Sitz oder Tisch");
        foreach (var k in Furniture.Kinds)
        {
            var recipes = Recipes.All.Where(r => r.Output.Id == k.First).ToList();
            Assert.Equal(1, recipes.Count, $"{k.Name}: ein Rezept");
            Assert.True(recipes[0].Id is >= 2400 and < 2450, $"{k.Name}: Rezeptnummer aus dem Bereich der Möbel");
            Assert.True(FurnitureItems.Help(k.First).Length > 20, $"{k.Name}: Kurztext");
            Assert.True(BlockRegistry.Get(k.First).NeedsSupport, $"{k.Name}: steht auf festem Grund");
        }
    }

    /// <summary>In der Hand zeigt jede Kennung ihr eigenes Möbel von vorn: gleich, wie herum es stand, aber mit seinem Bezug.</summary>
    [Test]
    public static void HeldPiecesLookTheSameFromEveryFacing()
    {
        foreach (var k in Furniture.Kinds.Where(k => k.Faced))
            for (int id = k.First; id < k.First + k.States; id++)
            {
                var held = Models.Item((ushort)id);
                Assert.True(held.Indices.Count > 0, $"{k.Name} {id - k.First}: hat eine Form");
                Assert.True(held.Layers.SequenceEqual(Models.Item(Modern.FacingBase((ushort)id)).Layers), $"{k.Name} {id - k.First}: wie in der ersten Richtung");
            }
        Assert.True(!Models.Item(Furniture.Chair).Layers.SequenceEqual(Models.Item(Furniture.Chair + 4).Layers), "ein anderer Bezug sieht anders aus");
    }

    [Test]
    public static void BodiesFollowTheShape()
    {
        var world = Floor();
        foreach (var def in BlockRegistry.All.Where(d => Furniture.Is(d.Id)))
        {
            var parts = Models.Block(def.Id)!;
            world.SetBlock(At, def.Id);
            var boxes = Furniture.Boxes(world, At, def.Id);
            float top = parts.Where(p => p.RotX == 0 && p.RotZ == 0).Max(p => p.Y1), body = boxes.Max(b => b.Y1);
            Assert.True(top <= body + 1.1f, $"{def.Key}: die Form ({top}) ragt nicht über den Körper ({body})");
            foreach (var p in parts)
                Assert.True(p.X0 > -1.5f && p.Z0 > -1.5f && p.X1 < 17.5f && p.Z1 < 17.5f && p.Y0 > -0.6f && p.Y1 < 17, $"{def.Key}: Teil bleibt beim Block");
            if (Furniture.SeatOf(def.Id) is { } seat)
                Assert.True(boxes.Any(b => b.X0 <= 6 && b.X1 >= 10 && b.Z0 <= 6 && b.Z1 >= 10 && System.Math.Abs(b.Y1 - seat.Height) <= 1), $"{def.Key}: die Sitzfläche ist fest");
            world.SetBlock(At, BlockIds.Air);
        }
    }

    [Test]
    public static void NobodyWalksThroughAChair()
    {
        var world = Floor();
        world.SetBlock(At, Furniture.Chair);
        Assert.True(PlayerBody.Collides(world, new Vec3d(8.5, 10, 8.5)), "im Stuhl ist kein Platz");
        Assert.True(!PlayerBody.Collides(world, new Vec3d(8.5, 10, 7.79)), "davor steht man, ohne an Luft zu stoßen");
        Assert.True(!Chiseled.SolidIn(world, 8, 10, 8, 8.2, 10.6, 8.2, 8.8, 10.95, 8.6), "über dem Sitz ist Luft");
        Assert.True(Chiseled.SolidIn(world, 8, 10, 8, 8.2, 10.6, 8.8, 8.8, 10.95, 8.9), "hinten ist die Lehne");
    }

    // ---------------- Setzen und Zusammenwachsen ----------------

    [Test]
    public static void ChairsFaceThePlayerOrTheTable()
    {
        var world = Floor();
        for (int look = 0; look < 4; look++)
            Assert.Equal((ushort)(Furniture.Chair + (look + 2 & 3)), Furniture.Placed(world, At, Furniture.Chair, look), $"Blick {look}: der Stuhl schaut zum Spieler");
        world.SetBlock(At.Offset(1, 0, 0), Furniture.WoodTable);
        for (int look = 0; look < 4; look++)
            Assert.Equal((ushort)(Furniture.Chair + 1), Furniture.Placed(world, At, Furniture.Chair, look), $"Blick {look}: der Tisch steht im Osten");
        Assert.Equal((ushort)(Furniture.Desk + 2), Furniture.Placed(world, At, Furniture.Desk, 0), "ein Schreibtisch zeigt seine Schubladen immer dem Spieler");
        Assert.Equal((ushort)(Furniture.Bench + 1), Furniture.Placed(world, At, Furniture.Bench, 0), "die Bank steht längs vor dem Tisch");
    }

    [Test]
    public static void BenchesJoinEndToEnd()
    {
        var world = Floor();
        ushort bench = Furniture.Placed(world, At, Furniture.Bench, 0);
        Assert.Equal(Furniture.Bench, bench, "quer zum Blick nach Norden liegt sie längs X");
        world.SetBlock(At, bench);
        var next = At.Offset(1, 0, 0);
        Assert.Equal(bench, Furniture.Placed(world, next, Furniture.Bench, 1), "daneben setzt sie die Reihe fort, wohin man auch schaut");
        world.SetBlock(next, bench);
        world.SetBlock(At.Offset(0, 0, 1), bench);
        int Mask(BlockPos p) => Furniture.Mask(world.GetBlock(p), (x, y, z) => world.GetBlock(p.Offset(x, y, z)));
        Assert.Equal(Furniture.JoinEast, Mask(At), "nur der Länge nach, nicht mit der Bank dahinter");
        Assert.Equal(Furniture.JoinWest, Mask(next), "von der anderen Seite ebenso");
        world.SetBlock(next, (ushort)(bench + 1));
        Assert.Equal(0, Mask(At), "eine Bank in der anderen Richtung gehört nicht dazu");
    }

    [Test]
    public static void LongTablesHaveLegsOnlyAtTheCorners()
    {
        foreach (ushort table in (ushort[])[Furniture.WoodTable, Furniture.SteelTable])
        {
            var world = Floor();
            for (int x = 0; x < 4; x++)
            for (int z = 0; z < 2; z++) world.SetBlock(At.Offset(x, 0, z), table);
            int legs = 0;
            for (int x = 0; x < 4; x++)
            for (int z = 0; z < 2; z++)
            {
                var p = At.Offset(x, 0, z);
                var boxes = Furniture.Boxes(world, p, table);
                legs += boxes.Count(b => b.Y0 == 0);
                Assert.True(boxes.Any(b => b is { X0: 0, Z0: 0, X1: 16, Z1: 16, Y1: 16 }), "die Platte läuft durch");
            }
            Assert.Equal(4, legs, $"{BlockRegistry.Get(table).Name}: acht Tische, vier Beine");
            // andere Tische gehören nicht dazu
            world.SetBlock(At.Offset(4, 0, 0), table == Furniture.WoodTable ? Furniture.SteelTable : Furniture.WoodTable);
            Assert.Equal(1, Furniture.Boxes(world, At.Offset(3, 0, 0), table).Count(b => b.Y0 == 0), "Holz und Stahl wachsen nicht zusammen");
        }
    }

    [Test]
    public static void TheSecondTableTurnsTheFirst()
    {
        using var rig = OnFloor();
        rig.Hold(Furniture.WoodTable, 4);
        // der Blick geht nach Osten: ein einzelner Tisch liegt quer dazu, längs Z
        rig.Place(rig.At(2), Top, Furniture.WoodTable + 1, "der erste Tisch");
        rig.Place(rig.At(3), Top, Furniture.WoodTable, "der zweite Tisch legt die Tafel längs X");
        Assert.Eventually(() => rig.Block(rig.At(2)) == Furniture.WoodTable, rig.Pump, "der erste dreht seine Bohlen mit");
    }

    private const int Top = 2; // Oberseite des Bodens

    // ---------------- Bezüge ----------------

    [Test]
    public static void NewCoversGiveTheOldOneBack()
    {
        using var rig = OnFloor();
        ushort red = ItemIds.LinenOf(Dye.Red), blue = ItemIds.LinenOf(Dye.Blue);
        var p = rig.At(2);
        rig.Build((p, Furniture.Chair + 3));
        rig.Hold(red, 3);
        rig.Client.UseBlock(p);
        ushort inRed = (ushort)(Furniture.Chair + 3 + 4 * (1 + (int)Dye.Red)), inBlue = (ushort)(Furniture.Chair + 3 + 4 * (1 + (int)Dye.Blue));
        Assert.Eventually(() => rig.Block(p) == inRed, rig.Pump, "rot bezogen, die Richtung bleibt");
        Assert.Equal(2, rig.Settled(red), "ein Leinen steckt im Stuhl");
        rig.Hold(blue, 1);
        rig.Client.UseBlock(p);
        Assert.Eventually(() => rig.Block(p) == inBlue, rig.Pump, "blau bezogen");
        Assert.Equal(1, rig.Settled(red), "das rote kommt zurück");
        Assert.Equal(0, rig.Settled(blue), "das blaue steckt im Stuhl");
        Assert.True(rig.Client.OwnSeat is null, "beziehen setzt nicht hin");
        rig.Client.RequestBreak(p);
        Assert.Eventually(() => rig.Total(blue) == 1 && rig.Total(Furniture.Chair) == 1, rig.Pump, "Stuhl und Bezug kommen beide zurück");
    }

    [Test]
    public static void AHideCoversTheStump()
    {
        using var rig = OnFloor();
        var p = rig.At(2);
        rig.Build((p, Furniture.Stump));
        rig.Hold(ItemIds.Hide, 2);
        rig.Client.UseBlock(p);
        Assert.Eventually(() => rig.Block(p) == Furniture.Stump + 1, rig.Pump, "das Fell liegt darauf");
        Assert.Equal(1, rig.Settled(ItemIds.Hide), "ein Fell ist weg");
        rig.Client.UseBlock(p);
        Assert.Eventually(() => rig.Client.OwnSeat?.At == p, rig.Pump, "auf ein zweites Fell setzt man sich einfach");
        Assert.Equal(1, rig.Settled(ItemIds.Hide), "und behält es");
    }

    // ---------------- Sitzen ----------------

    [Test]
    public static void SittingFollowsTheFurniture()
    {
        var world = Floor();
        for (int f = 0; f < 4; f++)
            Assert.Equal(f, Furniture.SitFacing(world, At, (ushort)(Furniture.Armchair + f), f + 1), "im Sessel schaut man nach vorn");
        Assert.Equal(3, Furniture.SitFacing(world, At, Furniture.Stump, 3), "auf dem Hocker bleibt der Blick");
        Assert.Equal(2, Furniture.SitFacing(world, At, Furniture.Bench, 2), "auf der Bank längs X schaut man nach Süden oder Norden");
        Assert.Equal(0, Furniture.SitFacing(world, At, Furniture.Bench, 1), "nie der Länge nach");
        world.SetBlock(At.Offset(0, 0, 1), Furniture.WoodTable);
        Assert.Equal(2, Furniture.SitFacing(world, At, Furniture.Bench, 0), "zum Tisch");
        foreach (ushort id in Seats)
        {
            var seat = Furniture.SeatOf(id)!;
            float hip = SitMotion.HipHeight(seat);
            Assert.True(hip > seat.Height / 16 && hip < seat.Height / 16 + 0.15f, $"{BlockRegistry.Get(id).Name}: die Hüfte ist gleich über dem Sitz");
            Assert.True(SitMotion.EyeDrop(seat) is > 0.1f and < 0.4f, $"{BlockRegistry.Get(id).Name}: die Augen sind tiefer");
            Assert.True(seat.Recovery > 1, $"{BlockRegistry.Get(id).Name}: Sitzen hilft");
        }
    }

    [Test]
    public static void SittingNeedsHeadroom()
    {
        var world = Floor();
        var seat = Furniture.SeatOf(Furniture.Chair)!;
        Assert.True(Furniture.HasHeadroom(world, At, seat, 0), "unter freiem Himmel");
        world.SetBlock(At.Offset(0, 1, 0), BlockIds.Stone);
        Assert.True(!Furniture.HasHeadroom(world, At, seat, 0), "nicht unter einem Block");
        world.SetBlock(At.Offset(0, 1, 0), Lamps.WallTorch(BlockIds.Torch, 0));
        Assert.True(Furniture.HasHeadroom(world, At, seat, 0), "eine Fackel stört nicht");
        world.SetBlock(At.Offset(0, 1, 0), BlockIds.Air);
        world.SetBlock(At.Offset(0, 2, 0), BlockIds.Stone);
        Assert.True(Furniture.HasHeadroom(world, At, seat, 0), "zwei Blöcke hoch genügt");
    }

    [Test]
    public static void StandingUpFindsAFreePlace()
    {
        var world = Floor();
        Vec3d Stand(int facing, int wish) => Furniture.StandSpot(world, At, facing, wish) ?? throw new Exception("kein Platz");
        void Is(Vec3d want, Vec3d got, string what) => Assert.True((want - got).Length < 0.01, $"{what}: {got} statt {want}");
        Is(new Vec3d(8.5, 10, 7.5), Stand(0, -1), "nach vorn");
        Is(new Vec3d(9.5, 10, 8.5), Stand(0, 1), "dahin, wohin man will");
        world.SetBlock(At.Offset(1, 0, 0), BlockIds.Stone);
        world.SetBlock(At.Offset(1, 1, 0), BlockIds.Stone);
        Is(new Vec3d(8.5, 10, 7.5), Stand(0, 1), "dort ist eine Wand, also nach vorn");
        // vorn ein Halbblock, darüber niedrig ein Dach: dort kann man nicht stehen
        ushort slab = Shapes.Slab(0);
        world.SetBlock(At.Offset(0, 0, -1), slab);
        double high = Bodies.Boxes(world, At.Offset(0, 0, -1), slab).Max(b => b.Y1) / 16.0;
        Is(new Vec3d(8.5, 10 + high, 7.5), Stand(0, -1), "auf den Halbblock vor dem Stuhl, so hoch er ist");
        world.SetBlock(At.Offset(0, 2, -1), BlockIds.Stone);
        Is(new Vec3d(7.5, 10, 8.5), Stand(0, -1), "zwischen Halbblock und Decke ist es zu niedrig, links ist frei");
        // links ein Loch, hinten Wasser: es bleibt der Platz über Eck
        for (int y = 5; y <= 9; y++) world.SetBlock(new BlockPos(7, y, 8), BlockIds.Air);
        world.SetBlock(At.Offset(0, 0, 1), BlockIds.Water);
        Assert.True(Stand(0, -1) is var corner && !PlayerBody.Collides(world, corner) && PlayerBody.Collides(world, corner with { Y = corner.Y - 0.1 })
                    && System.Math.Abs(corner.X - 8.5) == 1 && System.Math.Abs(corner.Z - 8.5) == 1, "über Eck, auf festem Grund");
    }

    /// <summary>Der Stuhl steht in der Dachschräge: Wo sie zu niedrig ist, steht man nicht auf, und nirgends mit dem Kopf im Dach.</summary>
    [Test]
    public static void StandingUpUnderARoof()
    {
        // Das Dach steigt nach Osten an: über dem Platz westlich des Stuhls hängt es einen Block hoch, darüber und östlich immer einen höher
        foreach (var kind in Enum.GetValues<RoofKind>())
        {
            var world = Floor();
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++) world.SetBlock(At.Offset(x, 2 + x, z), Roofs.Slope(kind, 1));
            foreach (int wish in (int[])[3, 0, 1, 2])
            {
                var spot = Furniture.StandSpot(world, At, 1, wish);
                Assert.True(spot is { } s && !PlayerBody.Collides(world, s) && s.Y < At.Y + 0.01 && s.X > At.X, $"{kind}, Wunsch {wish}: {spot}");
            }
        }
    }

    [Test]
    public static void StandingUpNeverPassesAWall()
    {
        var world = Floor();
        // ringsum Mauern, dahinter frei: es bleibt nur das Möbel selbst
        world.SetBlock(At, Furniture.Stump);
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
            if (x != 0 || z != 0)
                for (int y = 0; y <= 2; y++) world.SetBlock(At.Offset(x, y, z), BlockIds.Stone);
        var spot = Furniture.StandSpot(world, At, 0, 2)!.Value;
        Assert.True(spot.ToBlockPos() == At && !PlayerBody.Collides(world, spot), $"im Schacht steht man auf dem Hocker: {spot}");
        world.SetBlock(At.Offset(0, 2, 0), BlockIds.Stone);
        Assert.True(Furniture.StandSpot(world, At, 0, 2) is null, "ist auch darüber zu, gibt es keinen Platz");
    }

    [Test]
    public static void TheSitMessageSurvivesTheTrip()
    {
        foreach (var m in new SitMsg[] { new(7, true, new BlockPos(-3, 100, 12), 2), new(1, false, default, SitMsg.Anywhere) })
            Assert.Equal(m, (SitMsg)Protocol.Decode(Protocol.Encode(m).AsSpan(4)), "gepackt und gelesen");
    }

    [Test]
    public static void ThePlayerSitsLooksAndStandsUp()
    {
        using var rig = OnFloor();
        var p = rig.At(2);
        rig.Build((p, Furniture.Chair + 3), (rig.At(2, 0, 2), Furniture.Tripod));
        rig.Hold(BlockIds.Planks, 5);
        rig.Client.UseBlock(p);
        Assert.Eventually(() => rig.Client.OwnSeat == (p, 3), rig.Pump, "sitzt, auch mit Brettern in der Hand");
        var feet = Furniture.SitFeet(p, Furniture.SeatOf(Furniture.Chair)!, 3);
        Vec3d Where() => rig.Server.PositionForTest("Anna") ?? default;
        Assert.Eventually(() => (Where() - feet).Length < 0.01, rig.Pump, "der Server kennt den Platz");
        // laufen kann man im Sitzen nicht
        rig.Client.SendMove(rig.At(6).Center, 0, 0);
        Assert.True(!Moves(rig, () => (Where() - feet).Length > 0.01), "der Platz bestimmt, wo man ist");
        // auf den Hocker daneben
        rig.Client.UseBlock(rig.At(2, 0, 2));
        Assert.Eventually(() => rig.Client.OwnSeat?.At == rig.At(2, 0, 2), rig.Pump, "wechselt den Platz");
        rig.Client.StandUp(0);
        Assert.Eventually(() => rig.Client.OwnSeat is null, rig.Pump, "steht auf");
        var spot = rig.At(2, 0, 1);
        Assert.Eventually(() => (Where() - new Vec3d(spot.X + 0.5, spot.Y, spot.Z + 0.5)).Length < 0.01, rig.Pump, "im Norden des Hockers, wie gewünscht");
        rig.Client.SendMove(rig.At(4).Center with { Y = rig.O.Y }, 0, 0);
        Assert.Eventually(() => (Where() - rig.At(4).Center with { Y = rig.O.Y }).Length < 0.01, rig.Pump, "und kann wieder gehen");
    }

    [Test]
    public static void TheStoneBenchIsASeat()
    {
        using var rig = OnFloor();
        var p = rig.At(2);
        rig.Build((p, Graves.Bench(0)), (rig.At(2, 0, 1), Graves.Bench(0)));
        rig.Stand();
        rig.Client.UseBlock(p);
        Assert.Eventually(() => rig.Client.OwnSeat?.At == p, rig.Pump, "sitzt auf der Steinbank");
        rig.Client.StandUp(SitMsg.Anywhere);
        Assert.Eventually(() => rig.Client.OwnSeat is null, rig.Pump, "steht wieder auf");
    }

    /// <summary>Tritt das in einer halben Sekunde ein?</summary>
    private static bool Moves(Rig rig, Func<bool> happened)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < 0.5)
        {
            rig.Pump();
            if (happened()) return true;
            Thread.Sleep(10);
        }
        return false;
    }

    /// <summary>Ohne Möbel auf den Boden (G): Alle sehen es, auch wer später kommt; Laufen, ein Hieb und Weggehen beenden es.</summary>
    [Test]
    public static void ThePlayerSitsOnTheGroundAndOthersSeeIt()
    {
        using var rig = OnFloor();
        var here = rig.At(2).Center with { Y = rig.O.Y };
        rig.Client.SendMove(here, 0, 0);
        Assert.Eventually(() => rig.Server.PositionForTest("Anna") is { } at && (at - here).Length < 0.01, rig.Pump, "Anna steht da");
        rig.Client.SitDown();
        Assert.Eventually(() => rig.Client.OnFloor, rig.Pump, "sitzt auf dem Boden");
        Assert.True(rig.Client.OwnSeat is null, "auf keinem Möbel");
        using var bert = GameClient.Connect("127.0.0.1", rig.Server.Port, "Bert", TimeSpan.FromSeconds(10));
        void Both() { rig.Pump(); bert.Poll(_ => { }); }
        Assert.Eventually(() => bert.FloorSitters.Contains(rig.Client.PlayerId), Both, "wer später kommt, sieht Anna sitzen");
        rig.Client.SendMove(here + new Vec3d(0.2, 0, 0), 1, 0);
        Assert.True(!Moves(rig, () => !rig.Client.OnFloor), "ein Zucken und umsehen: sie sitzt noch");
        rig.Client.SendMove(here + new Vec3d(1.5, 0, 0), 1, 0);
        Assert.Eventually(() => !rig.Client.OnFloor && bert.FloorSitters.Count == 0, Both, "wer losläuft, ist aufgestanden");
        rig.Client.SitDown();
        Assert.Eventually(() => bert.FloorSitters.Contains(rig.Client.PlayerId), Both, "sitzt wieder");
        rig.Client.StandUp(SitMsg.Anywhere);
        Assert.Eventually(() => !rig.Client.OnFloor && bert.FloorSitters.Count == 0, Both, "und steht auf, wann sie will");
        rig.Client.SitDown();
        Assert.Eventually(() => rig.Client.OnFloor, rig.Pump, "sitzt");
        rig.Server.AttackPlayerForTest("Anna", 1, rig.At(1).Center);
        Assert.Eventually(() => !rig.Client.OnFloor && bert.FloorSitters.Count == 0, Both, "ein Hieb: sie springt auf");
        bert.SitDown();
        Assert.Eventually(() => rig.Client.FloorSitters.Contains(bert.PlayerId), Both, "jetzt sitzt Bert");
        bert.Dispose();
        Assert.Eventually(() => rig.Client.FloorSitters.Count == 0, rig.Pump, "geht er, ist er weg");
    }

    [Test]
    public static void OneSeatOnePlayer()
    {
        using var rig = OnFloor();
        var p = rig.At(2);
        rig.Build((p, Furniture.Chair + 3));
        rig.Hold(BlockIds.Planks, 1);
        rig.Client.UseBlock(p);
        Assert.Eventually(() => rig.Client.OwnSeat is not null, rig.Pump, "Anna sitzt");
        var chats = new List<string>();
        using var bert = GameClient.Connect("127.0.0.1", rig.Server.Port, "Bert", TimeSpan.FromSeconds(10));
        void Both() { rig.Pump(); bert.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); }); }
        Assert.Eventually(() => bert.Seated.TryGetValue(rig.Client.PlayerId, out var seen) && seen == (p, 3), Both, "wer später kommt, sieht Anna sitzen");
        bert.SendMove(rig.At(3).Center with { Y = rig.O.Y }, 0, 0);
        Assert.Eventually(() => rig.Server.PositionForTest("Bert") is { } at && (at - rig.At(3).Center).Length < 1, Both, "Bert steht daneben");
        bert.UseBlock(p);
        Assert.Eventually(() => chats.Contains("Hier sitzt schon jemand."), Both, "der Platz ist belegt");
        Assert.True(bert.OwnSeat is null && rig.Client.OwnSeat is not null, "Anna sitzt noch, Bert nicht");
        rig.Client.StandUp(SitMsg.Anywhere);
        Assert.Eventually(() => bert.Seated.Count == 0, Both, "Bert sieht sie aufstehen");
        bert.UseBlock(p);
        Assert.Eventually(() => rig.Client.Seated.ContainsKey(bert.PlayerId), Both, "jetzt sitzt Bert, und Anna sieht es");
        bert.Dispose();
        Assert.Eventually(() => rig.Client.Seated.Count == 0, rig.Pump, "geht er, ist der Platz frei");
    }

    [Test]
    public static void BlowsAndBrokenChairsEndTheRest()
    {
        using var rig = OnFloor();
        var p = rig.At(2);
        rig.Build((p, Furniture.Chair + 3));
        rig.Hold(BlockIds.Planks, 1);
        void Sit()
        {
            rig.Client.UseBlock(p);
            Assert.Eventually(() => rig.Client.OwnSeat is not null, rig.Pump, "sitzt");
        }
        Sit();
        float before = rig.Client.Stats!.Health;
        rig.Server.AttackPlayerForTest("Anna", 1, rig.At(1).Center);
        Assert.Eventually(() => rig.Client.OwnSeat is null, rig.Pump, "ein Hieb: sie springt auf");
        Assert.Eventually(() => rig.Client.Stats!.Health < before - 0.5f, rig.Pump, "der Hieb zählt");
        Sit();
        float health = rig.Client.Stats!.Health;
        rig.Server.SetBlocks([(p, BlockIds.Air)]);
        Assert.Eventually(() => rig.Client.OwnSeat is null, rig.Pump, "der Stuhl ist weg: sie steht");
        Assert.True(!Moves(rig, () => rig.Client.Stats!.Health < health - 0.2f), "kein Fallschaden");
    }

    [Test]
    public static void SavingWhileSeatedPutsThePlayerBesideTheChair()
    {
        using var rig = OnFloor();
        var p = rig.At(2);
        rig.Build((p, Furniture.Chair + 3));
        rig.Hold(BlockIds.Planks, 1);
        rig.Client.UseBlock(p);
        Assert.Eventually(() => rig.Client.OwnSeat is not null, rig.Pump, "sitzt");
        rig.Client.Dispose();
        Assert.Eventually(() => rig.Server.PositionForTest("Anna") is null, () => { }, "Anna ist gegangen");
        using var again = GameClient.Connect("127.0.0.1", rig.Server.Port, "Anna", TimeSpan.FromSeconds(10));
        Assert.True((again.StartPosition - new Vec3d(p.X - 0.5, p.Y, p.Z + 0.5)).Length < 0.01, $"kommt vor dem Stuhl wieder, nicht darin: {again.StartPosition}");
        Assert.True(again.OwnSeat is null, "und steht");
    }

    /// <summary>Ein anderer oder sie selbst baut den Stuhl unter ihr ab: Sie steht frei auf dem Boden, unverletzt, kann loslaufen, und nichts geht verloren.</summary>
    [Test]
    public static void TheChairIsTakenAwayUnderTheSitter()
    {
        using var rig = OnFloor();
        var p = rig.At(2);
        using var bert = GameClient.Connect("127.0.0.1", rig.Server.Port, "Bert", TimeSpan.FromSeconds(10));
        void Both() { rig.Pump(); bert.Poll(_ => { }); }
        void Sit()
        {
            rig.Hold(BlockIds.Planks, 1);
            rig.Client.UseBlock(p);
            Assert.Eventually(() => rig.Client.OwnSeat?.At == p, Both, "sitzt");
        }
        Vec3d Stands(string what)
        {
            Assert.Eventually(() => rig.Client.OwnSeat is null && rig.Block(p) != Furniture.Chair + 3, Both, $"{what}: sie sitzt nicht mehr");
            var at = rig.Server.PositionForTest("Anna")!.Value;
            Assert.True(!PlayerBody.Collides(rig.Client.World, at), $"{what}: frei, nicht in einem Block ({at})");
            Assert.True(PlayerBody.Collides(rig.Client.World, at with { Y = at.Y - 0.05 }), $"{what}: auf festem Grund ({at})");
            return at;
        }

        // Bert baut ihn ab
        rig.Build((p, Furniture.Chair + 3));
        bert.SendMove(rig.At(4).Center with { Y = rig.O.Y }, 0, 0);
        Assert.Eventually(() => rig.Server.PositionForTest("Bert") is { } b && (b - rig.At(4).Center).Length < 1 && bert.World.GetBlock(p) == Furniture.Chair + 3, Both, "Bert steht daneben");
        Sit();
        float health = rig.Client.Stats!.Health;
        bert.RequestBreak(p);
        var at = Stands("Bert baut ab");
        var step = at + new Vec3d(0, 0, 0.3);
        rig.Client.SendMove(step, 0, 0);
        Assert.Eventually(() => (rig.Server.PositionForTest("Anna")!.Value - step).Length < 0.01, Both, "und kann loslaufen");
        Assert.True(!Moves(rig, () => rig.Client.Stats!.Health < health - 0.2f), "kein Fallschaden");
        Assert.Eventually(() => rig.Total(Furniture.Chair) + bert.Inventory.CountOf(Furniture.Chair) == 1, Both, "der Stuhl ist als Gegenstand da, genau einmal");

        // sie selbst baut ihn ab
        rig.Build((p, Furniture.Chair + 3));
        Sit();
        rig.Client.RequestBreak(p);
        Stands("selbst abgebaut");

        // ringsum zugemauert, auch wo sie herkam: sie steht, wo der Stuhl war
        rig.Build((p, Furniture.Chair + 3));
        Sit();
        var wall = from x in Enumerable.Range(-1, 3) from z in Enumerable.Range(-1, 3) from y in Enumerable.Range(0, 2) where (x, z) != (0, 0) select (p.Offset(x, y, z), BlockIds.Stone);
        rig.Build([.. wall, (rig.At(0), BlockIds.Stone), (rig.At(0, 1), BlockIds.Stone)]);
        rig.Server.SetBlocks([(p, BlockIds.Air)]);
        var inside = Stands("eingemauert");
        Assert.True((inside - new Vec3d(p.X + 0.5, p.Y, p.Z + 0.5)).Length < 0.01, $"im Feld des Stuhls: {inside}");
    }

    /// <summary>Ist der Sitz weg und nirgends Platz, bleibt sie, wo sie ist, ohne dass in jedem Takt eine Absage kommt; wird es frei, steht sie auf.</summary>
    [Test]
    public static void NoPlaceToStandIsNoChatter()
    {
        using var rig = OnFloor();
        var p = rig.At(2);
        rig.Build((p, Furniture.Chair + 3));
        rig.Hold(BlockIds.Planks, 1);
        rig.Client.UseBlock(p);
        Assert.Eventually(() => rig.Client.OwnSeat?.At == p, rig.Pump, "sitzt");
        var around = from x in Enumerable.Range(-1, 3) from z in Enumerable.Range(-1, 3) from y in Enumerable.Range(0, 4) select (p.Offset(x, y, z), BlockIds.Stone);
        rig.Build([.. around, (rig.At(0), BlockIds.Stone), (rig.At(0, 1), BlockIds.Stone)]);
        rig.Chats.Clear();
        Assert.True(!Moves(rig, () => rig.Client.OwnSeat is null), "nirgends Platz: sie bleibt");
        Assert.Equal(0, rig.Chats.Count, $"und der Chat bleibt still: {rig.Chats.FirstOrDefault()}");
        rig.Build((rig.At(1), BlockIds.Air), (rig.At(1, 1), BlockIds.Air));
        Assert.True(!Moves(rig, () => rig.Client.OwnSeat is null), "nebenan ist frei, aber dazwischen steht noch Stein: nicht durch die Wand");
        rig.Build((p, BlockIds.Air), (p.Offset(0, 1, 0), BlockIds.Air));
        Assert.Eventually(() => rig.Client.OwnSeat is null, rig.Pump, "jetzt ist der Weg frei: sie steht auf");
        Assert.True(!PlayerBody.Collides(rig.Client.World, rig.Server.PositionForTest("Anna")!.Value), "und steht frei");
    }

    /// <summary>Das Spiel wird beendet, während Anna sitzt, und aus dem Spielstand neu geladen.</summary>
    [Test]
    public static void SavingWhileSeatedAndLoadingAgain()
    {
        string dir = MechanicsTests.TempDir();
        ushort chair = Furniture.Chair + 3 + 4 * (1 + (int)Dye.Red);
        BlockPos p = default;
        try
        {
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var o = MechanicsTests.Area(a, Pump);
                p = o.Offset(2, 0, 2);
                server.SetBlocks([.. from x in Enumerable.Range(-1, 6) from z in Enumerable.Range(0, 5) select (o.Offset(x, -1, z), BlockIds.Stone), (p, chair)]);
                Assert.Eventually(() => a.World.GetBlock(p) == chair, Pump, "der Stuhl steht");
                a.SendMove(new Vec3d(o.X + 0.5, o.Y, p.Z + 0.5), 0, 0);
                a.UseBlock(p);
                Assert.Eventually(() => a.OwnSeat?.At == p, Pump, "sitzt");
                server.Dispose(); // Anna sitzt noch, während gespeichert wird
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => new[] { 0, -2 }.All(x => a.World.HasChunk(p.Offset(x, 0, 0).Chunk) && a.World.HasChunk(p.Offset(x, -1, 0).Chunk)), Pump, "die Welt ist geladen");
                Assert.Equal(chair, a.World.GetBlock(p), "der Stuhl steht noch da, mit seinem Bezug");
                Assert.True((a.StartPosition - new Vec3d(p.X - 0.5, p.Y, p.Z + 0.5)).Length < 0.01, $"sie steht vor dem Stuhl: {a.StartPosition}");
                Assert.True(!PlayerBody.Collides(a.World, a.StartPosition) && PlayerBody.Collides(a.World, a.StartPosition with { Y = a.StartPosition.Y - 0.05 }), "frei und auf festem Grund");
                Assert.True(a.OwnSeat is null && a.Seated.Count == 0, "niemand gilt mehr als sitzend");
                a.UseBlock(p);
                Assert.Eventually(() => a.OwnSeat?.At == p, Pump, "der Platz ist frei: sie setzt sich wieder");
            }
        }
        finally { try { Directory.Delete(dir, recursive: true); } catch { /* egal */ } }
    }

    [Test]
    public static void RestingHeals()
    {
        // dieselbe Rechnung wie auf dem Server: Erholung und Hunger gehen in den Lebenstakt ein
        (float Health, float Satiety) After(double hunger, double recovery, bool hurt = true)
        {
            var v = new Vitals(new WorldSettings());
            var hits = new List<(float, DamageCause)>();
            if (hurt) v.Hurt(8, DamageCause.Creature, hits);
            for (int i = 0; i < 20 * 60; i++) v.Tick(0.05, new VitalsInput(0, false, 18, 37, false, hunger, recovery), hits);
            return (v.Health, v.Satiety);
        }
        var stands = After(1, 1);
        var sits = After(Furniture.SitHunger, Furniture.SeatOf(Furniture.Armchair)!.Recovery);
        Assert.True(sits.Health > stands.Health, $"im Sessel heilt man schneller: {sits.Health} gegen {stands.Health}");
        // Heilen kostet selbst Sättigung, deshalb zählt der Hunger ohne Wunde
        float rested = After(Furniture.SitHunger, 1, hurt: false).Satiety, stood = After(1, 1, hurt: false).Satiety;
        Assert.True(rested > stood, $"und zehrt weniger: {rested} gegen {stood}");
    }

    // ---------------- Tische ----------------

    [Test]
    public static void TablesCarryWhatNeedsAFloor()
    {
        var world = Floor();
        foreach (ushort table in Tables)
        {
            world.SetBlock(At, table);
            Assert.True(Chiseled.Supports(world, At) && Bodies.TopFull(world, At, table), $"{BlockRegistry.Get(table).Name}: trägt Kerze, Lampe und Topf");
            Assert.Equal(table is Furniture.SteelTable ? SoundGround.Metal : table is Furniture.StoneTable ? SoundGround.Stone : SoundGround.Wood, Sounds.Ground(table), $"{BlockRegistry.Get(table).Name}: klingt nach dem, woraus es ist");
        }
        foreach (ushort seat in Seats)
        {
            world.SetBlock(At, seat);
            Assert.True(!Chiseled.Supports(world, At), $"{BlockRegistry.Get(seat).Name}: ist kein Tisch");
        }
        using var rig = OnFloor();
        var p = rig.At(2);
        rig.Build((p, Furniture.WoodTable));
        rig.Hold(BlockIds.Torch, 1);
        rig.Place(p.Offset(0, 1, 0), Top, BlockIds.Torch, "eine Fackel auf dem Tisch");
        // eine Kerze, eine Lampe und ein Brotbrett auf den Nachbartischen
        ushort candle = Lamps.ByKey("candle").First;
        (BlockPos At, ushort Item)[] more = [(rig.At(3), candle), (rig.At(4), BlockIds.OilLamp), (rig.At(5), BlockIds.BreadBoard)];
        rig.Build([.. more.Select(m => (m.At, Furniture.SteelTable))]);
        foreach (var m in more)
        {
            rig.Hold(m.Item, 1);
            rig.Client.RequestPlace(m.At.Offset(0, 1, 0), Top);
            Assert.Eventually(() => rig.Block(m.At.Offset(0, 1, 0)) != BlockIds.Air, rig.Pump, $"{ItemRegistry.Get(m.Item).Name} auf dem Tisch");
        }
        rig.Client.RequestBreak(p);
        Assert.Eventually(() => rig.Block(p.Offset(0, 1, 0)) == BlockIds.Air, rig.Pump, "ohne Tisch fällt die Fackel");
        Assert.Eventually(() => rig.Total(BlockIds.Torch) == 1 && rig.Total(Furniture.WoodTable) == 1, rig.Pump, "nichts geht verloren");
        // fällt der Boden unter dem Tisch, fällt beides
        Grip.Pickaxe(rig.Server, rig.Client, rig.Pump);
        rig.Client.RequestBreak(rig.At(3, -1));
        Assert.Eventually(() => rig.Block(rig.At(3)) == BlockIds.Air && rig.Block(rig.At(3, 1)) == BlockIds.Air, rig.Pump, "ohne Boden fallen Tisch und Kerze");
        Assert.Eventually(() => rig.Total(candle) == 1 && rig.Total(Furniture.SteelTable) == 1, rig.Pump, "auch davon geht nichts verloren");
    }

    [Test]
    public static void SmallThingsAreStoredOnTheTable()
    {
        using var rig = OnFloor();
        ushort pot = Enumerable.Range(1, 4000).Select(i => (ushort)i).First(i => ItemRegistry.Exists(i) && FireRules.GroundLayout(i).Spots == 4);
        foreach (ushort table in Tables)
        {
            var p = rig.At(2);
            rig.Build((p.Offset(0, 1, 0), BlockIds.Air), (p, table));
            rig.Hold(pot, 2);
            rig.Client.UseBlock(p, sneak: true);
            Assert.Eventually(() => rig.Block(p.Offset(0, 1, 0)) == BlockIds.GroundStorage, rig.Pump, $"{BlockRegistry.Get(table).Name}: abgestellt");
            rig.Client.UseBlock(p.Offset(0, 1, 0), sneak: true);
            Assert.Eventually(() => rig.Server.ContainerSlotsForTest(p.Offset(0, 1, 0)).Count(s => s.Id == pot) == 2, rig.Pump, "ein zweites daneben");
            rig.Client.RequestBreak(p);
            Assert.Eventually(() => rig.Block(p.Offset(0, 1, 0)) == BlockIds.Air && rig.Block(p) == BlockIds.GroundStorage, rig.Pump, "ohne Tisch rutscht die Ablage auf den Boden");
            Assert.Equal(2, rig.Server.ContainerSlotsForTest(p).Count(s => s.Id == pot), "mit beidem darauf");
            Assert.True(rig.Client.OwnSeat is null, "auf Tischen sitzt man nicht");
        }
        rig.Build((rig.At(2), Furniture.WoodTable));
        rig.Hold(ItemIds.DryGrass, 2);
        rig.Client.UseBlock(rig.At(2), sneak: true);
        Assert.True(!Moves(rig, () => rig.Block(rig.At(2, 1)) != BlockIds.Air), "auf dem Tisch beginnt keine Feuerstelle");
    }

    [Test]
    public static void TheDeskKeepsThings()
    {
        using var rig = OnFloor();
        var p = rig.At(2);
        rig.Build((p, Furniture.Desk + 3));
        Assert.Equal(Furniture.DeskSlots, ContainerRules.SlotCount(ContainerKind.Desk), "neun Fächer");
        rig.Hold(ItemIds.Stick, 5);
        rig.Client.UseBlock(p);
        Assert.Eventually(() => rig.Client.Container is { Kind: ContainerKind.Desk } open && open.Pos == p, rig.Pump, "die Schubladen gehen auf");
        rig.Server.PutInContainerForTest(p, 8, new ItemStack(ItemIds.Stick, 7));
        Assert.Eventually(() => rig.Server.ContainerSlotsForTest(p)[8].Count == 7, rig.Pump, "das letzte Fach nimmt etwas auf");
        rig.Client.RequestBreak(p);
        Assert.Eventually(() => rig.Total(Furniture.Desk) == 1 && rig.Total(ItemIds.Stick) == 12, rig.Pump, "beim Abbauen fällt der Inhalt heraus");
    }

    [Test]
    public static void WoodenFurnitureBurnsStoneAndSteelDoNot()
    {
        foreach (var k in Furniture.Kinds)
        {
            bool wood = k.First is not (Furniture.StoneTable or Furniture.TubeChair or Furniture.OfficeChair or Furniture.SteelTable);
            Assert.Equal(wood, Blazes.BurnSeconds(k.First) > 0, $"{k.Name}: brennt");
        }
    }
}
