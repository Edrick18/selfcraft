using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Regal und Schrank aus Teilen frei einräumen: Stellen, Anstoßen, Drehen, Nehmen, alte Stände.</summary>
public static class ShelfSpaceTests
{
    private const int WestSide = 1;

    private static Func<ItemStack, ShelfSize> Sizes(bool cabinet) => s => Models.ShelfSizeOf(s, cabinet, null);

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    /// <summary>Jede Form, die ein Regal oder Schrankteil annehmen kann.</summary>
    private static IEnumerable<(ushort Id, int Mask, bool Cabinet, string Name)> Forms()
    {
        foreach (ushort first in (ushort[])[Shelves.Branch, Shelves.Board])
            foreach (int stand in (int[])[0, 4])
                for (int mask = 0; mask < 16; mask++) yield return ((ushort)(first + stand), mask, false, $"{Name(first)}{(stand > 0 ? " stehend" : "")}, Nachbarn {mask}");
        for (int p = 0; p < Cabinets.Parts; p++) yield return (Cabinets.Make(0, (CabinetPart)p), 0, true, $"{(CabinetPart)p}");
    }

    private static IEnumerable<ItemStack> Goods() => ItemRegistry.All.Where(d => Shelves.Fits(ContainerKind.Shelf, d.Id)).Select(d => new ItemStack(d.Id, 1));

    /// <summary>Ein Regal im Kopf: dieselben Schritte wie am Server, ohne ihn.</summary>
    private sealed class Rack(ushort id, int mask = 0)
    {
        public readonly bool Cabinet = Cabinets.Is(id);
        public readonly ShelfFrame Frame = Models.ShelfFrame(id, mask);
        public readonly ItemStack[] Slots = new ItemStack[Shelves.ShelfMost];
        public readonly int[] Spots = new int[Shelves.ShelfMost];

        public List<ShelfPiece> Pieces => ShelfRules.Pieces(Slots, Spots, Sizes(Cabinet));

        public ShelfPlan? Put(ItemStack held, ShelfSpot want, int aimed = -1, bool many = false)
        {
            if (ShelfRules.Put(Frame, Slots, Pieces, held, aimed, want, many, Cabinet, Sizes(Cabinet)) is not { } plan) return null;
            Slots[plan.Slot] = plan.Stacks ? Slots[plan.Slot].WithCount(Slots[plan.Slot].Count + plan.Count) : held.WithCount(plan.Count);
            foreach (var p in plan.Moved) Spots[p.Slot] = p.Spot.Pack();
            return plan;
        }

        /// <summary>Steht alles auf einem Boden, nichts ineinander und nichts im Holz?</summary>
        public void Check(string what)
        {
            var all = Pieces;
            Assert.Equal(Slots.Count(s => !s.IsEmpty), all.Count, $"{what}: jedes Stück hat seine Lage");
            foreach (var p in all) Assert.True(Frame.Free(p.Size, p.Spot, all, p.Slot), $"{what}: {Name(Slots[p.Slot].Id)} auf Feld {p.Slot} steht frei ({p.Spot}, {p.Size})");
        }
    }

    // ---------------- Größen und Raum ----------------

    [Test]
    public static void SizesComeFromWhatIsSeen()
    {
        foreach (bool cabinet in (bool[])[false, true])
            foreach (var one in Goods())
                foreach (int count in (int[])[1, Shelves.PerPlace(ContainerKind.Shelf, one.Id)])
                {
                    var s = one.WithCount(count);
                    var size = Models.ShelfSizeOf(s, cabinet, null);
                    var m = new MeshData();
                    Models.EmitShelved(m, cabinet ? Cabinets.Make(0, CabinetPart.Middle) : Shelves.Board, [s], 1, 0);
                    (float Low, float High) Along(int axis) => (Enumerable.Range(0, m.VertexCount).Min(i => m.Positions[i * 3 + axis]) * 16, Enumerable.Range(0, m.VertexCount).Max(i => m.Positions[i * 3 + axis]) * 16);
                    var ((x0, x1), (y0, y1), (z0, z1)) = (Along(0), Along(1), Along(2));
                    var at = ShelfRules.OldPlace(0, cabinet);
                    float top = cabinet ? Cabinets.HighBoard : Shelves.HighBoard;
                    Assert.True(x0 > at.Px - size.Wide / 2 - 0.02f && x1 < at.Px + size.Wide / 2 + 0.02f && z0 > at.Pz - size.Deep / 2 - 0.02f && z1 < at.Pz + size.Deep / 2 + 0.02f
                        && y0 > top - 0.05f && y1 < top + size.High + 0.02f, $"{Name(s.Id)} × {count}: das Gezeigte liegt in seinem Kasten ({x0:0.##}–{x1:0.##}, {y0:0.##}–{y1:0.##}, {z0:0.##}–{z1:0.##}; {size})");
                    if (!GrowBags.Is(s.Id)) Assert.True(x1 - x0 > size.Wide - 0.05f && z1 - z0 > size.Deep - 0.05f, $"{Name(s.Id)}: und der Kasten ist nicht größer als nötig");
                    Assert.True(size.Wide <= 3.36f && size.Deep <= (cabinet ? 6.41f : 5.61f) && size.High <= (cabinet ? 5.11f : 5.76f), $"{Name(s.Id)}: klein genug für einen alten Platz ({size})");
                }
    }

    [Test]
    public static void TheEightOldPlacesAreGoodInEveryShelf()
    {
        // das größte Ding, das es geben kann: Steht es auf allen acht Plätzen frei, tut es jedes andere auch
        foreach (var (id, mask, cabinet, name) in Forms())
        {
            var frame = Models.ShelfFrame(id, mask);
            var big = cabinet ? new ShelfSize(3.35f, 6.4f, 5.1f) : new ShelfSize(3.35f, 5.6f, 5.75f);
            var all = Enumerable.Range(0, Shelves.ShelfPlaces).Select(i => new ShelfPiece(i, ShelfRules.OldPlace(i, cabinet), big)).ToList();
            foreach (var p in all) Assert.True(frame.Nearest(big, p.Spot, all, p.Slot, 1) is { } spot && spot.X == p.Spot.X, $"{name}: Platz {p.Slot} ist frei, höchstens einen Pixel weiter vorn"); // an der Strebe vorbei
        }
    }

    [Test]
    public static void WoodStandsInTheWay()
    {
        foreach (var (id, mask, cabinet, name) in Forms())
        {
            var frame = Models.ShelfFrame(id, mask);
            var cup = new ShelfSize(1, 1, 2);
            bool left = (mask & Shelves.Left) != 0;
            var edge = new ShelfSpot(1, 4, 32, 0); // die Mitte einen halben Pixel vor dem Rand
            bool free = frame.Stands(cup, edge);
            Assert.Equal(left && !(Shelves.IsStanding(id) && frame.ClearAt(1, 0.4f, 4) < 2), free, $"{name}: ohne Wange darf ein Stück bis an den Rand");
            Assert.True(!frame.Stands(cup, edge with { X = 3 }), $"{name}: nie darüber hinaus");
            Assert.True(!frame.Stands(cup, new ShelfSpot(0, 64, 4, 0)) && !frame.Stands(new(3, 3, 9), new ShelfSpot(0, 64, 32, 0)), $"{name}: weder in die Wand noch durch den Boden darüber");
        }
    }

    // ---------------- Stellen ----------------

    [Test]
    public static void StandsExactlyWhereOneAims()
    {
        var rack = new Rack(Shelves.Board);
        foreach (var (x, z, turn) in ((int, int, int)[])[(3, 3, 0), (8, 5, 3), (13, 3, 8)])
        {
            var want = ShelfSpot.At(1, x, z, turn);
            Assert.Equal(want, rack.Put(new ItemStack(ItemIds.Cup, 1), want)!.Spot, $"Becher bei {x}, {z}, Drehung {turn}");
        }
        rack.Check("drei Becher");
        // zu nah an einem anderen: daneben, nicht hinein
        var near = rack.Put(new ItemStack(ItemIds.Cup, 1), ShelfSpot.At(1, 4, 3, 0))!.Spot;
        Assert.True(near.Board == 1 && near.Z > 6 * 8, $"rückt an die nächste freie Stelle ({near})");
        rack.Check("vier Becher");
    }

    [Test]
    public static void ClickingOnFillsAShelfAsFarAsBefore()
    {
        // wer immer auf dieselbe Stelle klickt, bringt von jedem Ding mindestens so viel unter wie auf den acht alten Plätzen
        var seen = new HashSet<(ShelfSize, ShelfSize, int)>();
        foreach (var (id, mask, cabinet, name) in Forms().Where(f => f.Mask is 0 or Shelves.Left or Shelves.Left + Shelves.Right))
        {
            seen.Clear();
            foreach (var one in Goods())
            {
                int per = Shelves.PerPlace(ContainerKind.Shelf, one.Id);
                if (!seen.Add((Models.ShelfSizeOf(one, cabinet, null), Models.ShelfSizeOf(one.WithCount(per), cabinet, null), per))) continue; // gleich groß, gleiches Ergebnis
                foreach (int x in (int[])[3, 8])
                {
                    var rack = new Rack(id, mask);
                    var want = ShelfSpot.At(1, x, 4, 0);
                    int put = 0;
                    while (put < Shelves.ShelfMost * per)
                    {
                        var at = rack.Pieces.Where(p => p.Spot.Board == 1 && System.Math.Abs(p.Spot.Px - x) < p.Size.Wide / 2).Select(p => (int?)p.Slot).FirstOrDefault() ?? -1; // das Stück im Blick
                        if (rack.Put(one, want, at) is null) break;
                        put++;
                    }
                    Assert.True(put >= Shelves.ShelfPlaces * per, $"{name}, {Name(one.Id)} bei {x}: {put} statt {Shelves.ShelfPlaces * per}; " + string.Join("; ", rack.Pieces.Select(p => $"{p.Spot.Board} {p.Spot.Px} {p.Spot.Pz} × {rack.Slots[p.Slot].Count} ({p.Size.Wide:0.00} {p.Size.Deep:0.00} {p.Size.High:0.00})")));
                    rack.Check($"{name}, {Name(one.Id)}");
                }
            }
        }
    }

    [Test]
    public static void AFullShelfTakesNothingMore()
    {
        var rack = new Rack(Shelves.Board);
        var cup = new ItemStack(ItemIds.Cup, 1);
        int n = 0;
        while (rack.Put(cup, ShelfSpot.At(n % 2, 1 + n / 2 % 4 * 4, n / 8 * 9, 0)) is not null) Assert.True(++n <= Shelves.ShelfMost, "es hört einmal auf");
        Assert.Equal(Shelves.ShelfMost, n, "so viele Becher, wie ein Regal höchstens nimmt");
        Assert.True(Shelves.ShelfMost < ContainerRules.ChestSlots, "weniger als die Fächer der Truhe");
        rack.Check("volles Regal");
    }

    [Test]
    public static void SmallGoodsStackOnTheSamePiece()
    {
        var rack = new Rack(Shelves.Board);
        var loaf = new ItemStack(ItemIds.Loaf, 20);
        var first = rack.Put(loaf, ShelfSpot.At(1, 6, 4, 0))!;
        for (int i = 1; i < Shelves.SmallGoods; i++) Assert.Equal(first.Slot, rack.Put(loaf, ShelfSpot.At(1, 6, 4, 0), first.Slot)!.Slot, $"Brot {i + 1} kommt auf denselben Stapel");
        var next = rack.Put(loaf, ShelfSpot.At(1, 6, 4, 0), first.Slot)!;
        Assert.True(!next.Stacks && next.Slot != first.Slot, "der Stapel ist voll: daneben beginnt ein neuer");
        Assert.Equal(next.Slot, rack.Put(loaf, ShelfSpot.At(1, 6, 4, 0), first.Slot)!.Slot, "und der füllt sich als Nächstes");
        Assert.Equal(Shelves.SmallGoods, rack.Put(loaf, ShelfSpot.At(0, 6, 4, 0), many: true)!.Count, "mit Umschalt so viele, wie passen");
        Assert.True(rack.Put(new ItemStack(ItemIds.Cheese, 1), ShelfSpot.At(1, 6, 4, 0), first.Slot) is { Stacks: false }, "anderes stapelt nicht darauf");
        rack.Check("Brot und Käse");
    }

    // ---------------- Drehen ----------------

    [Test]
    public static void TurnsWhereThereIsRoom()
    {
        var rack = new Rack(Shelves.Board);
        var spear = new ItemStack(ItemIds.FlintSpear, 1);
        rack.Put(spear, ShelfSpot.At(1, 8, 4, 0));
        for (int i = 1; i <= ShelfSpot.Turns; i++)
        {
            var now = rack.Pieces[0];
            var turned = ShelfRules.Turn(rack.Frame, rack.Pieces, now, back: false)!.Value;
            Assert.Equal(now.Spot.Turn + 1 & 15, turned.Turn, "allein auf dem Boden geht jede Drehung");
            rack.Spots[now.Slot] = turned.Pack();
            rack.Check($"Drehung {i}");
        }
        Assert.Equal(15, ShelfRules.Turn(rack.Frame, rack.Pieces, rack.Pieces[0], back: true)!.Value.Turn, "und zurück");
        // was gedreht im Weg steht, sieht man dem gezeigten Netz an
        foreach (int turn in (int[])[2, 4, 7])
        {
            var size = Models.ShelfSizeOf(spear, false, null);
            var spot = new ShelfSpot(1, 64, 32, turn);
            var m = new MeshData();
            Models.EmitShelved(m, Shelves.Board, [spear], 1, 0, null, [spot.Pack()]);
            var (ex, ez) = size.Reach(turn);
            var (s, c) = ShelfSize.Turned(turn);
            for (int i = 0; i < m.VertexCount; i++)
            {
                float dx = m.Positions[i * 3] * 16 - 8, dz = m.Positions[i * 3 + 2] * 16 - 4;
                Assert.True(MathF.Abs(dx) < ex + 0.02f && MathF.Abs(dz) < ez + 0.02f, "im gedrehten Umriss");
                Assert.True(MathF.Abs(dx * c - dz * s) < size.Wide / 2 + 0.02f && MathF.Abs(dx * s + dz * c) < size.Deep / 2 + 0.02f, $"Drehung {turn}: das Netz dreht sich wie sein Rechteck");
            }
        }
    }

    [Test]
    public static void RandomClutterNeverTouches()
    {
        var random = new Random(4711);
        var goods = Goods().ToList();
        var forms = Forms().ToList();
        for (int round = 0; round < 400; round++)
        {
            var (id, mask, _, name) = forms[random.Next(forms.Count)];
            var rack = new Rack(id, mask);
            for (int n = 0; n < 24; n++)
            {
                var pieces = rack.Pieces;
                if (pieces.Count > 0 && random.Next(4) == 0)
                {
                    var p = pieces[random.Next(pieces.Count)];
                    if (random.Next(3) == 0) (rack.Slots[p.Slot], rack.Spots[p.Slot]) = (default, 0);
                    else if (ShelfRules.Turn(rack.Frame, pieces, p, random.Next(2) == 0) is { } turned) rack.Spots[p.Slot] = turned.Pack();
                }
                else rack.Put(goods[random.Next(goods.Count)].WithCount(1 + random.Next(4)), ShelfSpot.At(random.Next(2), random.Next(17), random.Next(11), random.Next(16)), many: random.Next(2) == 0);
                rack.Check($"{name}, Runde {round}");
            }
        }
    }

    // ---------------- Blick ----------------

    [Test]
    public static void TheLookFindsThePieceBehindASmallOne()
    {
        var at = new BlockPos(10, 100, -4);
        for (int f = 0; f < 4; f++)
            foreach (ushort id in (ushort[])[(ushort)(Shelves.Board + f), Cabinets.Make(0, CabinetPart.Middle, f)])
            {
                var rack = new Rack(id);
                var cup = rack.Put(new ItemStack(ItemIds.Cup, 1), new ShelfSpot(1, 64, 48, 0))!;
                var pot = rack.Put(new ItemStack(ItemIds.FlintSpear, 1), new ShelfSpot(1, 48, 16, 0))!;
                float top = rack.Frame.Top(1);
                Vec3d World(double x, double y, double z)
                {
                    var (wx, wz) = (x / 16 - 0.5, z / 16 - 0.5);
                    for (int k = 0; k < f; k++) (wx, wz) = (-wz, wx);
                    return new Vec3d(at.X + 0.5 + wx, at.Y + y / 16, at.Z + 0.5 + wz);
                }
                (int Slot, ShelfSpot Spot) Look(Vec3d eye, Vec3d to) => ShelfRules.Look(rack.Frame, rack.Pieces, at, f, eye, to - eye);
                var eye = World(8, top + 10, 40);
                Assert.True(pot.Spot.Pz < 3 && cup.Spot.Pz > 5, $"Speer hinten, Becher vorn ({pot}, {cup})");
                Assert.Equal(cup.Slot, Look(eye, World(8, top + cup.Size.High / 2, cup.Spot.Pz)).Slot, "der Becher vorn");
                Assert.Equal(pot.Slot, Look(eye, World(pot.Spot.Px - pot.Size.Wide / 2 + 0.3, top + 0.3, pot.Spot.Pz)).Slot, "am Becher vorbei der Speer dahinter");
                var (none, floor) = Look(eye, World(2, top, 5));
                Assert.True(none < 0 && floor.Board == 1 && System.Math.Abs(floor.Px - 2) <= 0.51 && System.Math.Abs(floor.Pz - 5) <= 0.51, $"die Stelle auf dem oberen Boden ({floor})");
                var low = rack.Frame.Top(0);
                var (_, under) = Look(World(8, low + 4, 40), World(12, low, 6));
                Assert.True(under.Board == 0 && System.Math.Abs(under.Px - 12) <= 0.51, $"die Stelle auf dem unteren ({under})");
                var (_, wall) = Look(World(12, top + 2, 40), World(12, top + 2, 0));
                Assert.True(wall.Board == 1 && wall.Z <= 8, $"auf die Rückwand geschaut: hinten ({wall})");
                Assert.Equal(1, Look(World(5, top - 0.5, 40), World(5, top - 0.5, 0)).Spot.Board, "die Vorderkante gehört zu ihrem Boden");
            }
    }

    // ---------------- Nachrichten und Spielstand ----------------

    [Test]
    public static void SpotsTravelAndAreSaved()
    {
        foreach (var spot in (ShelfSpot[])[new(0, 0, 0, 0), new(1, 128, 127, 15), new(1, 23, 34, 7)])
        {
            Assert.Equal(spot, ShelfSpot.Unpack(spot.Pack())!.Value, "Lage");
            foreach (var deed in (ShelfDeed[])[ShelfDeed.Use, ShelfDeed.Turn, ShelfDeed.TurnBack])
                foreach (int slot in (int[])[-1, 0, Shelves.ShelfMost - 1]) Assert.Equal(new ShelfClick(spot, slot, deed), ShelfClick.Unpack(new ShelfClick(spot, slot, deed).Pack())!.Value, "Klick");
        }
        Assert.True(ShelfClick.Unpack(0) is null && ShelfSpot.Unpack(0) is null && ShelfSpot.Unpack(new ShelfSpot(0, 200, 3, 0).Pack()) is null && ShelfClick.Unpack(-1) is null, "Unsinn zählt nicht");

        T Again<T>(T sent, Func<BinaryReader, T> read) where T : IMessage
        {
            var bytes = new MemoryStream();
            using (var w = new BinaryWriter(bytes, System.Text.Encoding.UTF8, leaveOpen: true)) sent.Write(w);
            bytes.Position = 0;
            using var r = new BinaryReader(bytes);
            var got = read(r);
            Assert.Equal(bytes.Length, bytes.Position, "ganz gelesen");
            return got;
        }
        var click = new UseBlockMsg(new BlockPos(1, 2, 3), true, Fine: new ShelfClick(new(1, 23, 34, 7), 5, ShelfDeed.Use).Pack(), Spot: PlaceSpot.None);
        Assert.Equal(click, Again(click, UseBlockMsg.Read), "Klick");
        int a = new ShelfSpot(1, 23, 34, 7).Pack(), b = new ShelfSpot(0, 90, 20, 0).Pack();
        var shown = Again(new DisplayMsg(default, [new(ItemIds.Cup, 1), default, new(ItemIds.Loaf, 3)], [a, 0, b]), DisplayMsg.Read);
        Assert.True(shown.Spots!.SequenceEqual([a, 0, b]) && shown.Items[2].Count == 3, "Anzeige mit Lagen");
        Assert.True(Again(new DisplayMsg(default, [new(ItemIds.Cup, 1)]), DisplayMsg.Read).Spots is null, "Anzeige ohne");

        var c = new BlockContainer(new BlockPos(1, 2, 3), ContainerKind.Shelf) { Spots = new int[Shelves.ShelfMost] };
        (c.Slots[2], c.Spots[2], c.Slots[^1], c.Spots[^1]) = (new ItemStack(ItemIds.Cup, 1), a, new ItemStack(ItemIds.Loaf, 2), b);
        var saved = System.Text.Json.JsonSerializer.Deserialize<SavedContainer>(System.Text.Json.JsonSerializer.Serialize(SavedContainer.From(c)))!;
        var back = saved.ToContainer()!;
        Assert.True(back.Spots!.SequenceEqual(c.Spots) && back.Slots[^1].Count == 2, "Speichern und Laden erhält jede Lage");
    }

    [Test]
    public static void OldWorldsKeepTheirPlaces()
    {
        var goods = Goods().ToList();
        var random = new Random(99);
        foreach (var (id, mask, cabinet, name) in Forms())
            for (int round = 0; round < 12; round++)
            {
                // so stand es im alten Stand: acht Felder, keine Lagen
                var old = new SavedContainer { Kind = (byte)ContainerKind.Shelf };
                for (int i = 0; i < 8; i++)
                {
                    var g = goods[random.Next(goods.Count)];
                    old.Slots.Add(new() { Id = g.Id, Count = 1 + random.Next(Shelves.PerPlace(ContainerKind.Shelf, g.Id)) });
                }
                var c = old.ToContainer()!;
                Assert.Equal(Shelves.ShelfMost, c.Slots.Length, "die neuen Felder sind da");
                var spots = new int[c.Slots.Length];
                Assert.Equal(0, ShelfRules.Settle(Models.ShelfFrame(id, mask), c.Slots, spots, cabinet, Sizes(cabinet)).Count, $"{name}: nichts geht verloren");
                for (int i = 0; i < 8; i++)
                {
                    var (was, now) = (ShelfRules.OldPlace(i, cabinet), ShelfSpot.Unpack(spots[i])!.Value);
                    Assert.True(now.Board == was.Board && now.Turn == 0 && now.X == was.X && System.Math.Abs(now.Z - was.Z) <= 8, $"{name}: Feld {i} ({Name(c.Slots[i].Id)}) steht, wo es stand ({was}, {now})");
                }
            }
    }

    [Test]
    public static void ANewCheekPushesAside()
    {
        // ohne Nachbarn kommt die Wange zurück: Was am Rand stand, rückt, nichts verschwindet
        var rack = new Rack(Shelves.Board, Shelves.Left | Shelves.Right);
        foreach (int x in (int[])[0, 4, 8, 12, 16]) rack.Put(new ItemStack(ItemIds.Cup, 1), ShelfSpot.At(1, x, 2, 0));
        rack.Check("mit Nachbarn");
        var alone = Models.ShelfFrame(Shelves.Board, 0);
        Assert.True(!alone.Stands(rack.Pieces[0].Size, rack.Pieces[0].Spot), "dort steht jetzt die Wange");
        Assert.Equal(0, ShelfRules.Settle(alone, rack.Slots, rack.Spots, false, Sizes(false)).Count, "alle finden Platz");
        var all = rack.Pieces;
        Assert.True(all.Count == 5 && all.All(p => alone.Free(p.Size, p.Spot, all, p.Slot)), "und stehen frei");
    }

    // ---------------- Auf dem Server ----------------

    private static (BlockPos At, ushort Id) Shelf(Rig rig, ushort item = Shelves.Board)
    {
        var (wall, at) = (rig.At(3), rig.At(2));
        rig.Build((wall, BlockIds.Stone), (wall.Offset(0, 1, 0), BlockIds.Stone));
        rig.Hold(item, 1);
        rig.Place(at, WestSide, (ushort)(item + 1), "das Regal hängt an der Wand");
        return (at, (ushort)(item + 1));
    }

    private static void Click(Rig rig, BlockPos at, ShelfSpot spot, int slot = -1, ShelfDeed deed = ShelfDeed.Use, bool sneak = false) =>
        rig.Client.UseBlock(at, sneak, fine: new ShelfClick(spot, slot, deed).Pack());

    private static void Wait(Rig rig)
    {
        for (var sw = System.Diagnostics.Stopwatch.StartNew(); sw.Elapsed.TotalSeconds < 0.7; Thread.Sleep(10)) rig.Pump();
    }

    private static void EmptyHand(Rig rig)
    {
        rig.Server.ClearInventoryForTest("Anna");
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "leere Hand");
    }

    [Test]
    public static void TheServerPutsTurnsAndGivesBack()
    {
        using var rig = new Rig();
        var (at, _) = Shelf(rig);
        int[] Spots() => rig.Client.ShelfSpots.GetValueOrDefault(at) ?? [];
        ItemStack[] Shown() => rig.Client.Displays.GetValueOrDefault(at) ?? [];
        bool Has(ShelfSpot spot, ushort item) => Spots().Select((b, i) => (b, i)).Any(p => p.b == spot.Pack() && Shown()[p.i].Id == item);

        rig.Hold(ItemIds.Cup, 4);
        ShelfSpot a = ShelfSpot.At(1, 5, 3, 2), b = ShelfSpot.At(0, 11, 5, 0);
        Click(rig, at, a);
        Click(rig, at, b);
        Assert.Eventually(() => Has(a, ItemIds.Cup) && Has(b, ItemIds.Cup), rig.Pump, "beide stehen genau dort, auch gedreht");
        Click(rig, at, b, deed: ShelfDeed.Turn);
        Assert.Eventually(() => Has(b with { Turn = 1 }, ItemIds.Cup), rig.Pump, "nachgedreht");
        // Unsinn aus der Leitung: kein Platz in der Wand, keine zweite Hülle an derselben Stelle
        rig.Client.UseBlock(at, false, fine: new ShelfSpot(1, 255, 127, 3).Pack());
        Click(rig, at, a);
        Assert.Eventually(() => Shown().Count(x => !x.IsEmpty) == 4, rig.Pump, "die beiden anderen stehen daneben");
        Wait(rig);
        var frame = Models.ShelfFrame(Shelves.Board, 0);
        var all = ShelfRules.Pieces(Shown(), Spots(), Sizes(false));
        Assert.True(all.All(p => frame.Free(p.Size, p.Spot, all, p.Slot)), "nichts steht ineinander");

        EmptyHand(rig);
        Click(rig, at, b, 0); // dort steht er nicht mehr so
        Wait(rig);
        Assert.Equal(0, rig.Client.Inventory.CountOf(ItemIds.Cup), "eine veraltete Lage nimmt nichts");
        Click(rig, at, b with { Turn = 1 }, 0);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(ItemIds.Cup) == 1, rig.Pump, "leere Hand nimmt genau dieses Stück");
        Click(rig, at, b with { Turn = 1 }, 0);
        Wait(rig);
        Assert.Equal(4, rig.Client.Inventory.CountOf(ItemIds.Cup) + rig.Server.ContainerSlotsForTest(at).Sum(x => x.Count), "zweimal nehmen verdoppelt nichts");
    }

    [Test]
    public static void TwoAtOnceLoseAndDoubleNothing()
    {
        using var rig = new Rig();
        var (at, _) = Shelf(rig);
        using var ben = GameClient.Connect("127.0.0.1", rig.Server.Port, "Ben", TimeSpan.FromSeconds(10));
        void Pump()
        {
            rig.Pump();
            ben.Poll(_ => { });
        }
        Assert.Eventually(() => ben.World.HasChunk(at.Chunk) && ben.ShelfSpots.Count == rig.Client.ShelfSpots.Count, Pump, "Ben ist da");
        rig.Stand();
        Assert.Eventually(() => rig.Server.PositionForTest("Ben") is not null, Pump, "und steht schon irgendwo");
        ben.SendMove(new Vec3d(rig.O.X + 0.5, rig.O.Y, rig.O.Z + 0.5), 0, 0);
        Assert.Eventually(() => rig.Server.PositionForTest("Ben") is { } p && (p - at.Center).Length < 3, Pump, "neben Anna");
        rig.Hold(ItemIds.Cup, 4);
        rig.Server.ClearInventoryForTest("Ben");
        rig.Server.SetSlotForTest("Ben", 0, new ItemStack(ItemIds.Cup, 4));
        Assert.Eventually(() => ben.Inventory[0].Count == 4, Pump, "Ben hält Becher");
        int There() => rig.Server.ContainerSlotsForTest(at).Sum(x => x.Count);
        var spot = ShelfSpot.At(1, 6, 4, 0);
        for (int i = 0; i < 4; i++) // beide auf dieselbe Stelle
        {
            Click(rig, at, spot);
            ben.UseBlock(at, fine: new ShelfClick(spot, -1, ShelfDeed.Use).Pack());
        }
        Assert.Eventually(() => There() + rig.Client.Inventory.CountOf(ItemIds.Cup) + ben.Inventory.CountOf(ItemIds.Cup) == 8 && There() == 8, Pump, $"acht Becher stehen im Regal");
        Assert.Eventually(() => rig.Client.ShelfSpots[at].SequenceEqual(ben.ShelfSpots[at]), Pump, "beide sehen dasselbe");
        var all = ShelfRules.Pieces(rig.Client.Displays[at], rig.Client.ShelfSpots[at], Sizes(false));
        Assert.True(all.Count == 8 && all.All(p => Models.ShelfFrame(Shelves.Board, 0).Free(p.Size, p.Spot, all, p.Slot)), "keiner steht im anderen");

        // beide greifen nach demselben Becher: Nur einer bekommt ihn
        foreach (var p in all.Take(4))
        {
            Click(rig, at, p.Spot, p.Slot);
            ben.UseBlock(at, fine: new ShelfClick(p.Spot, p.Slot, ShelfDeed.Use).Pack());
            // die Hand ist danach nicht mehr leer: für den nächsten Griff wieder auf ein leeres Feld
            Assert.Eventually(() => There() + rig.Client.Inventory.CountOf(ItemIds.Cup) + ben.Inventory.CountOf(ItemIds.Cup) == 8, Pump, "es bleiben acht");
        }
        for (var sw = System.Diagnostics.Stopwatch.StartNew(); sw.Elapsed.TotalSeconds < 1; Thread.Sleep(10)) Pump();
        Assert.Equal(8, There() + rig.Client.Inventory.CountOf(ItemIds.Cup) + ben.Inventory.CountOf(ItemIds.Cup), "am Ende sind es immer noch acht");
    }

    [Test]
    public static void AMouseLeavesTheRestWhereItStands() => BeastTests.Run(f =>
    {
        ushort grain = ItemRegistry.All.First(d => d.Food is { Group: FoodGroup.Grain } && GameServer.IsMouseFood(new ItemStack(d.Id, 2))).Id;
        f.Server.SetTimeOfDayForTest(0);
        var at = f.Feet.Offset(7, 0, 0);
        f.Server.FillForTest(at, at, (ushort)(Shelves.Board + 4));
        Assert.Equal(4, f.Server.PutOnShelfForTest(at, new ItemStack(grain, 4), ShelfSpot.At(0, 4, 4, 3)), "ein Häufchen Korn");
        Assert.Equal(1, f.Server.PutOnShelfForTest(at, new ItemStack(ItemIds.Cup, 1), ShelfSpot.At(1, 9, 5, 6)), "ein Becher");
        int[] before = f.Server.ShelfSpotsForTest(at);
        Assert.Equal(2, before.Count(x => x != 0), "zwei Lagen");
        int mouse = 0;
        for (int i = 0; i < 40 && mouse == 0; i++) mouse = f.Server.MouseForTest(f.A.PlayerId);
        Assert.True(mouse != 0, "sie kommt auch ans Regal");
        f.Run(200, _ => f.Server.MiceCountForTest() == 0);
        Assert.Equal(5 - Pets.GrainsPerMouse, f.Server.ContainerSlotsForTest(at).Sum(s => s.Count), "zwei Körner fehlen");
        Assert.True(f.Server.ShelfSpotsForTest(at).SequenceEqual(before), "was übrig ist, steht, wo es stand");
    });

    [Test]
    public static void BreakingAShelfDropsEverything()
    {
        using var rig = new Rig();
        var (at, _) = Shelf(rig);
        for (int i = 0; i < Shelves.ShelfMost; i++) rig.Server.PutInContainerForTest(at, i, new ItemStack(ItemIds.FlintSpear, 1)); // flach genug für drei Reihen
        Assert.Eventually(() => rig.Client.ShelfSpots.TryGetValue(at, out var s) && s.Count(x => x != 0) == Shelves.ShelfMost, rig.Pump, "alle haben einen Platz gefunden");
        rig.Client.SendMove(new Vec3d(rig.O.X - 3.5, rig.O.Y, rig.O.Z + 0.5), 0, 0);
        rig.Server.SetBlocks((rig.At(3), BlockIds.Air));
        Assert.Eventually(() => rig.Total(ItemIds.FlintSpear) == Shelves.ShelfMost && rig.Total(Shelves.Board) == 1, rig.Pump, "alles liegt am Boden");
        Assert.Eventually(() => !rig.Client.ShelfSpots.ContainsKey(at), rig.Pump, "und das Regal ist vergessen");
    }

    [Test]
    public static void BagsGrowWhereTheyStand()
    {
        using var rig = new Rig();
        var (at, _) = Shelf(rig, Shelves.Branch);
        var kind = Mushrooms.All.First(k => GrowBags.WhyNot(ItemIds.GrowBag, k) is null);
        rig.Server.PutInContainerForTest(at, 9, GrowBags.Plant(ItemIds.GrowBag, kind));
        rig.Server.PutInContainerForTest(at, 2, new ItemStack(ItemIds.Cup, 1));
        Assert.Eventually(() => rig.Client.ShelfSpots.TryGetValue(at, out var s) && s[9] != 0 && s[2] != 0, rig.Pump, "Sack und Becher stehen");
        int before = rig.Client.ShelfSpots[at][9];
        var young = Models.ShelfSizeOf(GrowBags.Plant(ItemIds.GrowBag, kind), false, null);
        Assert.True(young.High > 3 && young.Wide > 3, "er hat schon den Platz, den seine Pilze brauchen");
        Wait(rig);
        Assert.Equal(before, rig.Client.ShelfSpots[at][9], "er bleibt stehen");

        // ein volles Regal keimfreier Säcke: Wer sie dort beimpft, schiebt keinen hinunter
        var rack = new Rack(Shelves.Branch);
        int n = 0;
        while (rack.Put(new ItemStack(ItemIds.GrowBag, 1), ShelfSpot.At(1, 8, 4, 0)) is not null) n++;
        Assert.True(n >= Shelves.ShelfPlaces, $"{n} Säcke");
        int[] stood = [.. rack.Spots];
        for (int i = 0; i < rack.Slots.Length; i++) if (!rack.Slots[i].IsEmpty) rack.Slots[i] = GrowBags.Plant(ItemIds.GrowBag, kind);
        Assert.True(ShelfRules.Settle(rack.Frame, rack.Slots, rack.Spots, false, Sizes(false)).Count == 0 && rack.Spots.SequenceEqual(stood), "alle bleiben, wo sie stehen");
    }
}
