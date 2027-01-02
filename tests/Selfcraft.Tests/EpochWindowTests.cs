using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fenster je Epoche (<see cref="EpochWindows"/>): die Regel für Wärme und Zugluft, Öffnen, Setzen, Nachbarn, Licht und Auskunft.</summary>
public static class EpochWindowTests
{
    private static readonly ushort[] All = [.. Enumerable.Range(EpochWindows.First, EpochWindows.End - EpochWindows.First).Select(i => (ushort)i)];

    private static string Name(ushort id) => $"{BlockRegistry.Get(id).Name} ({id})";

    // ---------------- Kennungen und Werte ----------------

    [Test]
    public static void KindsAndPositions()
    {
        Assert.Equal(6 + 2 * EpochWindows.Woods + EpochWindows.Colours - 1, EpochWindows.Items.Count(), "fünf einzelne, zwölf Hölzer zweimal, drei Farben");
        foreach (ushort id in All)
        {
            Assert.True(BlockRegistry.Exists(id) && EpochWindows.ItemOf(EpochWindows.ItemOf(id)) == EpochWindows.ItemOf(id), $"{id}");
            Assert.Equal(id, EpochWindows.Make(EpochWindows.KindOf(id), EpochWindows.SortOf(id), EpochWindows.Facing(id), EpochWindows.IsBullseye(id) ? 0 : EpochWindows.Position(id)), Name(id));
            Assert.True(Glazing.IsGlazed(id) && Glazing.IsOpen(id) == EpochWindows.IsOpen(id) && Glazing.Facing(id) == EpochWindows.Facing(id), Name(id));
            Assert.Equal(!EpochWindows.IsOpen(id), Rooms.IsWall(id), $"{Name(id)}: schließt den Raum, wenn es zu ist");
            Assert.Equal(!EpochWindows.IsOpen(id) && !EpochWindows.IsMembrane(id), Glazing.IsGlass(id), $"{Name(id)}: Glas");
            Assert.Equal(EpochWindows.IsOpen(id), Thermal.Shuts(id), $"{Name(id)}: offen ist es eine Öffnung, kein Loch");
            if (!EpochWindows.Opens(id)) continue;
            int states = EpochWindows.IsInsulated(id) ? 3 : 2;
            ushort next = id;
            for (int i = 0; i < states; i++)
            {
                next = EpochWindows.Next(next);
                Assert.True(EpochWindows.ItemOf(next) == EpochWindows.ItemOf(id) && EpochWindows.Facing(next) == EpochWindows.Facing(id) && next == id == (i == states - 1), $"{Name(id)}: Klick {i + 1}");
            }
        }
    }

    [Test]
    public static void OlderWindowsLeakMore()
    {
        ushort[] order = [EpochWindows.Linen, EpochWindows.Parchment, EpochWindows.Horn, EpochWindows.Bullseye, Glazing.Pane, EpochWindows.Roof, EpochWindows.Box, EpochWindows.Insulated];
        for (int i = 1; i < order.Length; i++)
        {
            double older = EpochWindows.Heat(order[i - 1]) + EpochWindows.Leak(order[i - 1]), newer = EpochWindows.Heat(order[i]) + EpochWindows.Leak(order[i]);
            Assert.True(newer < older - 0.09, $"{Name(order[i])} hält besser als {Name(order[i - 1])}: {newer:0.00} gegen {older:0.00}");
        }
        foreach (ushort glass in (ushort[])[Glazing.Block, Glazing.Pane, Glazing.Lattice, Glazing.Casement, LeadedGlass.Block(0), GlazeIds.QuartzGlass])
            Assert.True(EpochWindows.Heat(glass) == Thermal.Wall && EpochWindows.Leak(glass) == 0, $"{Name(glass)}: das Glas von früher hält wie eine Wand, so wie immer");
        double shutter = EpochWindows.ShutterHeat + EpochWindows.ShutterLeak;
        Assert.True(shutter > EpochWindows.Heat(EpochWindows.Linen) + EpochWindows.Leak(EpochWindows.Linen) && shutter < EpochWindows.TiltedWeight && EpochWindows.TiltedWeight < Thermal.OpenWindow,
            "Laden, gekippt, offen: immer schlechter");
        Assert.True(System.Math.Abs(EpochWindows.Behind(Thermal.Wall, Thermal.Wall) - Thermal.DoubleWall) < 0.01, "zwei einfache Lagen geben die doppelte Wand");
        Assert.True(EpochWindows.Draft(0) is > 0 and < 0.5 && EpochWindows.Draft(Winds.MeanForce) == 1 && EpochWindows.Draft(1) is > 2 and < 4, "Zug mit dem Wind");
    }

    // ---------------- Räume ----------------

    /// <summary>Eine Stube 5 × 3 × 5 aus Brettern; in die Nordwand kommen vier Öffnungen auf Augenhöhe.</summary>
    private static (BlockPos Mid, BlockPos[] Gaps) Cabin(EstateTests.Game g)
    {
        var o = g.At.Offset(0, 1, 3);
        var parts = new List<(BlockPos, ushort)>();
        for (int y = -1; y <= 4; y++)
        for (int z = -3; z <= 7; z++)
        for (int x = -3; x <= 7; x++)
        {
            bool inside = x is >= 0 and < 5 && z is >= 0 and < 5 && y is >= 0 and < 3, shell = x is >= -1 and <= 5 && z is >= -1 and <= 5 && y is >= -1 and <= 3;
            parts.Add((o.Offset(x, y, z), !inside && shell ? BlockIds.Planks : BlockIds.Air));
        }
        g.Build([.. parts]);
        return (o.Offset(2, 1, 2), [.. Enumerable.Range(0, 4).Select(i => o.Offset(i, 1, -1))]);
    }

    [Test]
    public static void RoomsLoseWhatTheirWindowsLose()
    {
        using var g = new EstateTests.Game();
        var (mid, gaps) = Cabin(g);
        (double Leaks, double Shut, HeatLoss Worst, double Share) Loss()
        {
            g.Ticks(4);
            return g.Server.RoomLossForTest(mid) ?? (-1, -1, HeatLoss.None, 0);
        }
        void Fill(ushort id) => g.Build([.. gaps.Select(p => (p, id))]);
        var bare = Loss();
        Assert.True(bare is { Leaks: 0, Shut: > 50, Worst: HeatLoss.Walls or HeatLoss.Roof }, $"ohne Fenster: {bare}");
        // das Glas von früher ändert nichts
        Fill(Glazing.Lattice);
        var glass = Loss();
        Assert.True(glass.Leaks == 0 && System.Math.Abs(glass.Shut - bare.Shut) < 1e-9, $"Sprossenfenster wie eine Wand: {glass}, Wand {bare}");
        foreach (ushort item in EpochWindows.Items.Where(i => EpochWindows.AxisOf(i) >= 0))
        {
            if (EpochWindows.SortOf(item) > 0) continue;
            Fill(item);
            var got = Loss();
            double heat = bare.Shut + 4 * (EpochWindows.Heat(item) - Thermal.Wall);
            Assert.True(System.Math.Abs(got.Shut - heat) < 1e-6 && System.Math.Abs(got.Leaks - 4 * EpochWindows.Leak(item)) < 1e-6, $"{Name(item)}: {got}, erwartet {heat:0.00}");
            // spürbar, aber auch mit den schlechtesten bleibt die Stube bewohnbar: höchstens die Hälfte mehr Verlust
            Assert.True(got.Shut + got.Leaks < bare.Shut * 1.5, $"{Name(item)}: {got.Shut + got.Leaks:0} statt {bare.Shut:0}");
            if (!EpochWindows.Opens(item)) continue;
            ushort open = EpochWindows.Next(item);
            g.Build((gaps[0], open));
            Assert.True(g.Server.ClimateAtForTest(mid).IsRoom, $"{Name(item)} offen: weiter ein Raum");
            Assert.True(g.Within(60, () => g.Server.RoomFacesForTest(mid) is { } f && System.Math.Abs(f.Air - EpochWindows.OpenWeight(open)) < 1e-6), $"{Name(open)}: {g.Server.RoomFacesForTest(mid)}");
            if (!EpochWindows.IsTilted(open)) Assert.Equal(HeatLoss.OpenWindow, Loss().Worst, $"{Name(open)}: das offene Fenster kostet am meisten");
        }
        // ein Loch ist kein Raum
        g.Build((gaps[0], BlockIds.Air));
        Assert.True(g.Within(60, () => !g.Server.ClimateAtForTest(mid).IsRoom), "ein Loch in der Wand: drinnen wie draußen");
    }

    [Test]
    public static void ShuttersCloseHolesAndHelpWindows()
    {
        using var g = new EstateTests.Game();
        var (mid, gaps) = Cabin(g);
        var gap = gaps[1];
        var outside = gap.Offset(0, 0, -1);
        double Walls() => g.Server.RoomLossForTest(mid) is { } l ? l.Shut + l.Leaks : -1;
        double bare = Walls();
        // außen vor dem Loch hängt ein Laden, er zeigt nach Süden zur Wand
        ushort shut = HomeIds.ShutterId(0, 2), open = HomeIds.ShutterId(0, 2, open: true);
        g.Build((gap, BlockIds.Air), (outside, shut));
        Assert.True(g.Within(60, () => g.Server.ClimateAtForTest(mid).IsRoom), "ein geschlossener Laden macht das Loch zu");
        g.Ticks(4);
        var loss = g.Server.RoomLossForTest(mid)!.Value;
        Assert.True(System.Math.Abs(loss.Leaks - EpochWindows.ShutterLeak) < 1e-6 && g.Server.RoomFacesForTest(mid)!.Value.Air == 0, $"durch die Ritzen zieht es: {loss}");
        g.Build((outside, open));
        Assert.True(g.Within(60, () => g.Server.RoomFacesForTest(mid) is { Air: Thermal.OpenWindow }), $"offener Laden vor dem Loch: {g.Server.RoomFacesForTest(mid)}");
        g.Build((outside, BlockIds.Air));
        Assert.True(g.Within(60, () => !g.Server.ClimateAtForTest(mid).IsRoom), "ohne Laden ein Loch");
        // ebenso innen
        g.Build((gap.Offset(0, 0, 1), HomeIds.ShutterId(0, 0)));
        Assert.True(g.Within(60, () => g.Server.ClimateAtForTest(mid).IsRoom), "auch von innen");
        g.Build((gap.Offset(0, 0, 1), BlockIds.Air), (gap, EpochWindows.Linen));
        g.Ticks(4);
        double linen = Walls();
        // vor einem Fenster hilft er, außen wie innen, und der Vorhang auch
        g.Build((outside, shut));
        g.Ticks(4);
        double covered = Walls();
        Assert.True(System.Math.Abs(covered - (linen - 4 * 0.4 - 4 * 0.5)) < 1e-6, $"Laden vor Leinen: {covered:0.00}, ohne {linen:0.00}, Wand {bare:0.00}");
        g.Build((outside, open));
        g.Ticks(4);
        Assert.True(System.Math.Abs(Walls() - linen) < 1e-6, "offen hilft er nicht");
        g.Build((outside, BlockIds.Air), (gap.Offset(0, 0, 1), HomeIds.CurtainId(0, 0)));
        g.Ticks(4);
        bool drawn = HomeIds.IsDrawn(HomeIds.CurtainId(0, 0));
        Assert.True(drawn ? Walls() == linen : Walls() < linen - 1, $"Vorhang: {Walls():0.00} statt {linen:0.00}");
        // ein offenes Fenster hinter geschlossenem Laden
        g.Build((gap.Offset(0, 0, 1), BlockIds.Air), (gap, (ushort)(EpochWindows.Linen + 4)), (outside, shut));
        g.Ticks(4);
        Assert.True(g.Server.RoomFacesForTest(mid) is { Air: 0 } && g.Server.RoomLossForTest(mid)!.Value.Leaks == EpochWindows.ShutterLeak, "offenes Fenster, Laden zu: nur die Ritzen");
    }

    [Test]
    public static void RoofWindowsAreWindowsNotHoles()
    {
        using var g = new EstateTests.Game();
        var (mid, _) = Cabin(g);
        var roof = mid.Offset(0, 2, 0);
        double bare = g.Server.RoomLossForTest(mid)!.Value.Shut;
        g.Build((roof, EpochWindows.Flat));
        g.Ticks(4);
        var got = g.Server.RoomLossForTest(mid)!.Value;
        Assert.True(got.Shut < bare && got.Leaks == 0, $"Oberlicht hält besser als Bretter: {got.Shut:0.00} gegen {bare:0.00}");
        g.Build((roof, (ushort)(EpochWindows.Flat + 4)));
        Assert.True(g.Within(60, () => g.Server.ClimateAtForTest(mid).IsRoom && g.Server.RoomFacesForTest(mid) is { Air: Thermal.OpenWindow }), $"offen: {g.Server.RoomFacesForTest(mid)}");
        g.Server.SetRoomSmokeForTest(mid, 50);
        Assert.True(g.Within(60, () => g.Server.RoomSmokeForTest(mid) is { Smoke: 0 }), "der Rauch zieht durch das offene Oberlicht ab");
    }

    [Test]
    public static void SmokeSeepsThroughOldWindows()
    {
        double seconds = 300, closed = RoomSmoke.After(60, 0, 0, 75, seconds), drafty = RoomSmoke.After(60, 0, 0, 75, seconds, 16 * EpochWindows.LeakSmoke);
        Assert.True(drafty < closed - 10, $"vier Leinenfenster: {drafty:0} statt {closed:0} Blöcke Rauch nach fünf Minuten");
        Assert.True(double.IsPositiveInfinity(RoomSmoke.SecondsTo(1.6, 25, 3, RoomSmoke.HearthRate, 1)) && RoomSmoke.After(0, RoomSmoke.HearthRate, 0, 75, 1e5, 16 * EpochWindows.LeakSmoke) > 20, "einen Schornstein ersetzen sie nicht");
    }

    [Test]
    public static void AClickOpensTheWholeWing()
    {
        using var g = new EstateTests.Game();
        var (mid, gaps) = Cabin(g);
        g.Stand(mid.Offset(0, -1, 0));
        g.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
        g.Anna.SelectSlot(0);
        ushort tall = EpochWindows.Make(WindowKind.Insulated, 1), linen = EpochWindows.Linen;
        var low = gaps[1].Offset(0, -1, 0);
        g.Build((low, tall), (gaps[1], tall), (gaps[2], tall), (gaps[3], linen), (gaps[3].Offset(0, -1, 0), linen));
        g.Anna.UseBlock(gaps[1]);
        Assert.True(g.Within(60, () => g.Block(gaps[1]) == tall + 4 && g.Block(low) == tall + 4), $"übereinander kippt es zusammen: {g.Block(gaps[1])}, {g.Block(low)}");
        Assert.Equal(tall, g.Block(gaps[2]), "das daneben bleibt zu");
        g.Anna.UseBlock(low);
        Assert.True(g.Within(60, () => g.Block(gaps[1]) == tall + 8 && g.Block(low) == tall + 8), "dann steht es offen");
        g.Anna.UseBlock(low);
        Assert.True(g.Within(60, () => g.Block(gaps[1]) == tall && g.Block(low) == tall), "und wieder zu");
        g.Anna.UseBlock(gaps[3]);
        Assert.True(g.Within(60, () => g.Block(gaps[3]) == linen + 4), "das Leinenfenster klappt auf");
        Assert.Equal(linen, g.Block(gaps[3].Offset(0, -1, 0)), "jede Klappe für sich");
    }

    // ---------------- Setzen und Nachbarn ----------------

    [Test]
    public static void WindowsFaceOutAndJoin()
    {
        var w = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 2; cy <= 4; cy++) w.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), BlockIds.Air));
        var at = new BlockPos(5, 100, 5);
        foreach (var (look, eye) in new[] { (0, new Vec3d(5.5, 101, 8.5)), (1, new Vec3d(2.5, 101, 5.5)), (2, new Vec3d(5.5, 101, 2.5)), (3, new Vec3d(8.5, 101, 5.5)) })
            Assert.Equal((ushort)(EpochWindows.Linen + look), EpochWindows.Place(w, at, EpochWindows.Linen, look, eye), $"frei gesetzt zeigt es vom Spieler weg (Blick {look})");
        // in einer Wand längs X steht es in der Wand, auch schräg angesehen
        w.SetBlock(at.Offset(1, 0, 0), BlockIds.Stone);
        w.SetBlock(at.Offset(-1, 0, 0), BlockIds.Stone);
        Assert.Equal((ushort)EpochWindows.Linen, EpochWindows.Place(w, at, EpochWindows.Linen, 1, new Vec3d(4, 101, 7)), "in der Wand, nach außen");
        // neben dem offenen entsteht ein geschlossenes, über dem offenen Kastenfenster ein offenes
        ushort box = EpochWindows.Make(WindowKind.Box, 3, 2, 1);
        w.SetBlock(at, box);
        Assert.Equal(box, EpochWindows.Place(w, at.Offset(0, 1, 0), EpochWindows.ItemOf(box), 0, new Vec3d(5, 101, 8)), "darüber ein Flügel");
        Func<int, int, int, ushort> Near(ushort up, ushort east) => (x, y, z) => (x, y, z) == (0, 1, 0) ? up : (x, y, z) == (1, 0, 0) ? east : BlockIds.Air;
        ushort shut = EpochWindows.Make(WindowKind.Box, 3, 2);
        Assert.Equal(1 << 2 + Glazing.JoinShift | 1 << Glazing.JoinShift, EpochWindows.Mask(shut, Near(box, shut)), "offen oder zu gehört zusammen");
        Assert.Equal(0, EpochWindows.Mask(shut, Near(EpochWindows.Make(WindowKind.Box, 4, 2), EpochWindows.Make(WindowKind.Box, 3, 0))), "anderes Holz oder andere Richtung nicht");
        ushort roof = EpochWindows.Roof;
        Assert.True((Glazing.Mask(roof, (x, y, z) => (x, y, z) == (0, 1, -1) ? (ushort)(roof + 4) : BlockIds.Air) & Glazing.SlopeUp) != 0, "Dachfenster die Schräge hinauf");
    }

    /// <summary>Alle Formen mit allen Nachbarschaften: keine flimmernden Flächen, und keine ragt weit aus dem Block.</summary>
    [Test]
    public static void NothingFlickers()
    {
        var found = new List<string>();
        foreach (ushort id in All)
        {
            if (EpochWindows.SortOf(id) > (EpochWindows.IsInsulated(id) ? 2 : 0)) continue; // andere Hölzer sind dieselbe Form
            var seen = new HashSet<int>();
            for (int same = 0; same < 1 << 7; same++)
            {
                int mask = Models.ConnectMask(id, (x, y, z) =>
                {
                    for (int s = 0; s < 6; s++)
                        if (PowerNet.Dirs[s] is var d && (d.X, d.Y, d.Z) == (x, y, z)) return (same >> s & 1) != 0 ? id : BlockIds.Air;
                    if ((x, y, z) == (0, -2, 0)) return (same >> 6 & 1) != 0 ? id : BlockIds.Air;
                    return (same & 1) != 0 ? id : BlockIds.Air;
                });
                if (!seen.Add(mask)) continue;
                var boxes = Models.Connected(id, mask);
                var m = new MeshData();
                Models.Emit(m, boxes, 0, 0, 0, 1, 0);
                Assert.True(boxes.Count > 8, $"{Name(id)}: fein gebaut");
                foreach (var hit in FlickerTests.Pairs(m, [.. Enumerable.Range(0, m.VertexCount / 4).Select(q => $"Quader {q / 6}")])) found.Add($"{Name(id)}, Maske {mask}: {hit}");
                for (int v = 0; v < m.Positions.Count; v++)
                    Assert.True(m.Positions[v] is > -0.75f and < 1.6f, $"{Name(id)}, Maske {mask}: ragt bis {m.Positions[v]:0.00}");
            }
        }
        foreach (var g in found.GroupBy(f => f[..f.IndexOf(',')]).Take(40)) Console.WriteLine($"    {g.Count(),4} × {g.First()}");
        Assert.True(found.Count == 0, $"{found.Count} Paare flimmernder Flächen");
        foreach (ushort item in (ushort[])[.. EpochWindows.Items, HandIds.HornPane, HandIds.BullseyePane, HandIds.InsulatedPane])
            Assert.Equal(0, FlickerTests.Pairs(Models.Item(item), []).Count(), $"{ItemRegistry.Get(item).Name} in der Hand");
    }

    // ---------------- Licht ----------------

    /// <summary>Ein dunkler Gang aus Stein mit einem Fenster am Nordende.</summary>
    private static ChunkMap Gallery(ushort window)
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++)
        for (int cz = -1; cz <= 1; cz++)
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Stone : BlockIds.Air));
        for (int x = 2; x <= 8; x++)
        for (int y = 100; y <= 104; y++)
        for (int z = 4; z <= 16; z++)
            map.SetBlock(new BlockPos(x, y, z), x is 2 or 8 || y is 100 or 104 || z is 4 or 16 ? BlockIds.Stone : BlockIds.Air);
        map.SetBlock(new BlockPos(5, 102, 4), window);
        return map;
    }

    [Test]
    public static void OldPanesDimAndColourTheLight()
    {
        int Sky(ushort id) => LightRegion.At(Gallery(id), 5, 102, 7).Sky;
        int clear = Sky(Glazing.Pane);
        Assert.Equal(clear, Sky(EpochWindows.Insulated), "Isolierglas ist klar");
        Assert.Equal(clear, Sky(EpochWindows.Make(WindowKind.Box)), "Kastenfenster auch");
        Assert.True(Sky(EpochWindows.Linen) is > 3 and var linen && linen < Sky(EpochWindows.Horn) && Sky(EpochWindows.Horn) < Sky(EpochWindows.Bullseye) && Sky(EpochWindows.Bullseye) < clear, "Leinen, Horn, Butzen, Glas: immer heller");
        Assert.Equal(clear, Sky((ushort)(EpochWindows.Linen + 4)), "aufgeklappt fällt das volle Licht herein");

        var pos = new ChunkPos(0, 3, 0);
        MeshData Mesh(ushort id) => ChunkMesher.Build(Gallery(id), pos).Opaque;
        Assert.Equal(0, Mesh(Glazing.Pane).Stain.Count, "hinter klarem Glas keine Färbung, und das Fach fehlt ganz");
        foreach (var (id, sign) in new[] { (EpochWindows.Linen, 1), (EpochWindows.Horn, 1), (EpochWindows.Bullseye, -1) })
        {
            var m = Mesh(id);
            float[] inside = [.. Enumerable.Range(0, m.Stain.Count).Where(v => m.Positions[v * 3] is > 2.9f and < 8.1f && m.Positions[v * 3 + 1] == 5 && m.Positions[v * 3 + 2] is > 7 and < 11 && m.Normals[v * 3 + 1] == 1).Select(v => m.Stain[v] * sign)];
            Assert.True(inside.Length > 0 && inside.All(s => s > 0.9f), $"{Name(id)}: der Boden dahinter ist ganz gefärbt ({inside.Length}: {(inside.Length == 0 ? 0 : inside.Min()):0.00})");
            Assert.True(Enumerable.Range(0, m.Stain.Count).Where(v => m.Positions[v * 3 + 2] < 3.5f).All(v => MathF.Abs(m.Stain[v]) < 0.05f), $"{Name(id)}: draußen bleibt das Licht weiß");
        }
        // die Bespannung leuchtet innen so hell wie der Tag draußen, nicht wie der dunkle Gang
        var cloth = Mesh(EpochWindows.Linen);
        int skin = HandcraftPack.Tile(HandcraftPack.TileLinen);
        var back = Enumerable.Range(0, cloth.VertexCount).Where(v => (int)cloth.Layers[v] == skin && cloth.Normals[v * 3 + 2] > 0.9f).ToList();
        Assert.True(back.Count > 0 && back.All(v => cloth.SkyLight[v] > 0.7f), "das Leinen leuchtet durch");
    }

    // ---------------- Auskunft ----------------

    [Test]
    public static void LooksAndBoardTellHowGoodAWindowIs()
    {
        var w = new ChunkMap();
        for (int cy = 2; cy <= 4; cy++) w.PutChunk(new Chunk(new ChunkPos(0, cy, 0), BlockIds.Air));
        var at = new BlockPos(5, 100, 5);
        string Info(ushort id)
        {
            w.SetBlock(at, id);
            return EpochWindows.Info(w, at, id);
        }
        Assert.Equal("Zu · hält Wärme schlecht · zieht", Info(EpochWindows.Linen), "Leinen");
        Assert.Equal("Hält Wärme mäßig · fast dicht", Info(EpochWindows.Bullseye), "Butzen");
        Assert.Equal("Hält Wärme ordentlich · dicht", Info(Glazing.Lattice), "das Glas von früher steht in der Mitte");
        Assert.Equal("Zu · hält Wärme gut · dicht", Info(EpochWindows.Make(WindowKind.Box)), "Kastenfenster");
        Assert.Equal("Zu · hält Wärme sehr gut · dicht", Info(EpochWindows.Insulated), "Isolierglas");
        Assert.True(Info((ushort)(EpochWindows.Horn + 4)).StartsWith("Offen") && Info((ushort)(EpochWindows.Insulated + 4)).StartsWith("Gekippt"), "offen und gekippt");
        w.SetBlock(at.Offset(0, 0, -1), HomeIds.ShutterId(0, 2));
        Assert.True(Info(EpochWindows.Horn).Contains("mit Laden") && Info(EpochWindows.Horn).Contains("mäßig"), $"mit Laden besser: {Info(EpochWindows.Horn)}");

        var st = new PlayerStatsMsg(10, 15, 900, [1, 2, 3, 4, 5], 12, 40, 20, 37, 20, Loss: HeatLoss.Window, LossShare: 0.42f);
        Assert.True(Protocol.Decode(Protocol.Encode(st).AsSpan(4)) is PlayerStatsMsg back && back.Loss == HeatLoss.Window && MathF.Abs(back.LossShare - 0.42f) < 0.006f, "kommt heil an");
        foreach (var loss in Enum.GetValues<HeatLoss>()) Assert.Equal(loss == HeatLoss.None, EpochWindows.LossName(loss).Length == 0, $"{loss} hat einen Namen");
    }
}
