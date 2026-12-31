using System.Numerics;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Segelboot und Floß frei beladen: Bänke, Truhen, Körbe, Schilde und Tiere an Bord. Nichts davon geht verloren oder verdoppelt sich.</summary>
public static class BoatFitTests
{
    private const ushort Seat = AnimalIds.BoatSeat, Post = AnimalIds.TiePost, Chest = BlockIds.Chest, Basket = BlockIds.ReedBasket;

    private static ushort Shield => ItemRegistry.All.First(d => ItemRegistry.Shield(d.Id) is not null).Id;

    /// <summary>Ein Stück Ausbau an seinem Stellplatz, im Rahmen des Boots.</summary>
    internal static IReadOnlyList<ModelBox> Standing(BoatKind kind, int slot, ushort item) => Models.BoatFitting(kind, slot, item);

    // ---------------- Hilfen ----------------

    private static ushort[] Items(BoatServerTests.Game g, int boat) => g.Server.FitForTest(boat)!.Value.Items;

    /// <summary>So viele davon gibt es in der ganzen Welt: Taschen, am Boden, in Truhen und auf den Stellplätzen der Boote.</summary>
    private static int InWorld(BoatServerTests.Game g, ushort id)
    {
        int n = 0;
        g.Server.HoldForTest(() =>
        {
            n = g.Server.CountForTest(id);
            foreach (var b in g.Server.BoatsForTest())
            {
                var fit = g.Server.FitForTest(b.Id)!.Value;
                n += fit.Items.Count(x => x == id) + fit.Shields.Count(x => x == id);
                for (int i = 0; i < fit.Items.Length; i++) n += g.Server.CargoForTest(b.Id, i).Where(x => !x.IsEmpty && x.Id == id).Sum(x => x.Count);
            }
        });
        return n;
    }

    private static void Click(BoatServerTests.Game g, int boat, int slot, bool sneak = false, GameClient? who = null) => (who ?? g.A).UseBoatSlot(boat, slot, sneak);

    private static void EmptyHand(BoatServerTests.Game g, GameClient? who = null) => (who ?? g.A).SelectSlot(8);

    /// <summary>Ein Segelboot mit dem Heck am Südufer, daneben Anna.</summary>
    private static int Sail(BoatServerTests.Game g)
    {
        int id = g.Spawn(BoatKind.SailBoat, 0, -5.6);
        g.Stand();
        g.Until(() => g.A.BoatFits.ContainsKey(id), "der Ausbau ist bekannt");
        return id;
    }

    // ---------------- Regeln und Formen ----------------

    [Test]
    public static void EverySeatHasItsSlotAndEverySlotItsSeat()
    {
        var sail = Boats.Get(BoatKind.SailBoat);
        var seats = Enumerable.Range(0, BoatFittings.Slots(BoatKind.SailBoat)).Select(s => BoatFittings.SeatOf(BoatKind.SailBoat, s)).ToArray();
        Assert.Equal(seats.Length, seats.Distinct().Count(), "jeder Stellplatz ein eigener Sitz");
        for (int slot = 0; slot < seats.Length; slot++)
        {
            Assert.Equal(slot, BoatFittings.SlotOfSeat(BoatKind.SailBoat, seats[slot]), "hin und zurück");
            Assert.True((sail.Place(seats[slot]) - BoatFittings.SlotAt(BoatKind.SailBoat, slot)).Length < 0.01, $"Platz {seats[slot]} steht auf Stellplatz {slot}");
        }
        Assert.Equal(-1, BoatFittings.SlotOfSeat(BoatKind.SailBoat, 0), "das Steuer ist fest");
        foreach (var kind in Enum.GetValues<BoatKind>().Where(k => k is not (BoatKind.SailBoat or BoatKind.Raft))) Assert.Equal(0, BoatFittings.Slots(kind), kind.ToString());

        foreach (ushort id in new[] { Seat, Post, Chest, Basket, Stowage.Crate }) Assert.True(BoatFittings.Fits(BoatKind.SailBoat, 2, id), ItemRegistry.Get(id).Name);
        foreach (ushort id in new ushort[] { ItemIds.Stick, BlockIds.Stone, ItemIds.Rope, 0 }) Assert.True(!BoatFittings.Fits(BoatKind.SailBoat, 2, id), "gehört nicht an Bord");
        Assert.True(!BoatFittings.Fits(BoatKind.SailBoat, 0, Post) && !BoatFittings.Fits(BoatKind.SailBoat, 4, Post), "hinter dem letzten Stellplatz ist kein Platz für ein Tier");
        Assert.True(BoatFittings.Fits(BoatKind.Raft, 0, Basket) && BoatFittings.Fits(BoatKind.Raft, 1, Basket) && !BoatFittings.Fits(BoatKind.Raft, 2, Basket) && !BoatFittings.Fits(BoatKind.Raft, 0, Chest), "das Floß trägt zwei Körbe");
        Assert.Equal(1, BoatFittings.RowsFor(EntityKind.Goat, Livestock.Female), "Ziege");
        Assert.Equal(2, BoatFittings.RowsFor(EntityKind.Wapiti, Livestock.Female), "Wapiti");
        Assert.Equal(0, BoatFittings.RowsFor(EntityKind.Wolf, Livestock.Female), "ein Wolf kommt nicht mit");
    }

    /// <summary>Zielt man von außen auf die Mitte dessen, was dort steht, trifft man genau diesen Stellplatz, und jeden Schild von seiner Seite.</summary>
    [Test]
    public static void TheCrosshairFindsEverySlotAndShield()
    {
        foreach (var kind in new[] { BoatKind.SailBoat, BoatKind.Raft })
            for (int slot = 0; slot < BoatFittings.Slots(kind); slot++)
            {
                var at = BoatFittings.SlotAt(kind, slot) + new Vec3d(0, 0.06, 0);
                var eye = at + new Vec3d(at.X < 0 ? -0.5 : 0.5, 2, 0);
                Assert.Equal(slot, BoatFittings.Aim(kind, eye, (at - eye) * (1 / (at - eye).Length), 5, _ => 0.12), $"{kind}, Stellplatz {slot}");
            }
        for (int i = 0; i < BoatFittings.Shields; i++)
        {
            var (at, turn) = BoatFittings.ShieldAt(i);
            var outward = new Vec3d(System.Math.Sin(turn), 0, System.Math.Cos(turn));
            Assert.True(outward.X * at.X > 0, "der Schild zeigt nach außen");
            var eye = at + outward * 2;
            Assert.Equal(BoatFittings.ShieldCode + i, BoatFittings.Aim(BoatKind.SailBoat, eye, outward * -1, 5, _ => 0.12), $"Schild {i}");
        }
    }

    /// <summary>Kein Stück Ausbau flimmert, für sich und auf jedem Stellplatz am Rumpf; Bank, Truhe und Pfosten stecken nirgends in der Bordwand.</summary>
    [Test]
    public static void NoFittingFlickersOrSticksThroughTheHull()
    {
        var found = new List<string>();
        ushort[] all = [Seat, Post, Chest, Stowage.Crate, Basket];
        foreach (var kind in new[] { BoatKind.SailBoat, BoatKind.Raft })
        {
            var hull = Models.Boat(kind).Boxes(BoatMover.Hull);
            for (int slot = 0; slot < BoatFittings.Slots(kind); slot++)
                foreach (ushort id in all.Where(i => BoatFittings.Fits(kind, slot, i)))
                {
                    var m = new MeshData();
                    var labels = new List<string>();
                    Add(m, labels, Standing(kind, slot, id), "Stück");
                    int own = labels.Count;
                    Add(m, labels, hull, "Rumpf");
                    found.AddRange(FlickerTests.Pairs(m, labels, own).Select(h => $"{kind} {slot} {ItemRegistry.Get(id).Name}: {h}"));
                }
        }
        foreach (ushort id in new[] { Seat, Post })
        {
            var m = new MeshData();
            var labels = new List<string>();
            Add(m, labels, Models.BoatFittingItem(id)!, "Gegenstand");
            found.AddRange(FlickerTests.Pairs(m, labels).Select(h => $"{ItemRegistry.Get(id).Name}: {h}"));
        }
        Assert.True(found.Count == 0, $"{found.Count} Paare: {string.Join(" | ", found.GroupBy(f => f[..(f.IndexOf("Fläche") is > 0 and var k ? k : f.Length)].Split(' ', 3)[2]).Take(24).Select(g => $"{g.Count()}x {g.First()}"))}");
        // innerhalb der Bordwand
        for (int slot = 0; slot < BoatFittings.Slots(BoatKind.SailBoat); slot++)
            foreach (var b in Standing(BoatKind.SailBoat, slot, Seat))
            {
                float edge = System.Math.Max(System.Math.Abs(b.X0), System.Math.Abs(b.X1)), room = System.Math.Min(Models.SailBoatSide(b.Z0).X, Models.SailBoatSide(b.Z1).X);
                Assert.True(edge < room, $"Bank auf {slot} ragt {edge - room:0.0} px hinaus");
            }

        static void Add(MeshData m, List<string> labels, IEnumerable<ModelBox> boxes, string what)
        {
            int i = 0;
            foreach (var b in boxes)
            {
                int before = m.VertexCount / 4;
                Models.Emit(m, [b], 0, 0, 0, 1, 0);
                for (int q = m.VertexCount / 4 - before; q > 0; q--) labels.Add($"{what} #{i}");
                i++;
            }
        }
    }

    // ---------------- Stellen, Sitzen, Öffnen ----------------

    [Test]
    public static void SeatsAreTakenOutAndSetAndOnlyStandingOnesCarryAnyone()
    {
        using var g = new BoatServerTests.Game(second: true);
        int boat = Sail(g);
        Assert.True(Items(g, boat).Select((x, i) => (x, i)).All(p => p.x == (BoatFittings.FirstSeats.Contains(p.i) ? Seat : 0)), "vier Bänke zu Anfang");
        g.Stand(1, -1.6, g.B);
        g.Board(boat);
        var seen = new HashSet<int>();
        for (int i = 0; i < 6; i++)
        {
            seen.Add(g.A.Aboard!.Value.Seat);
            int now = g.A.Aboard.Value.Seat;
            g.A.BoatAction(BoatAct.NextSeat);
            g.Until(() => g.A.Aboard!.Value.Seat != now, "rückt weiter");
        }
        int[] open = [0, .. BoatFittings.FirstSeats.Select(s => BoatFittings.SeatOf(BoatKind.SailBoat, s)).Order()];
        Assert.True(seen.Order().SequenceEqual(open), $"nur auf Bänken: {string.Join(",", seen.Order())}");

        // Auf einer Bank, auf der jemand sitzt, geht nichts; eine freie kommt heraus, auch vom Sitz aus
        while (g.A.Aboard!.Value.Seat == 0) { g.A.BoatAction(BoatAct.NextSeat); g.Ticks(4); }
        int under = BoatFittings.SlotOfSeat(BoatKind.SailBoat, g.A.Aboard.Value.Seat), other = BoatFittings.FirstSeats.First(s => s != under);
        EmptyHand(g, g.B);
        Click(g, boat, under, true, g.B);
        g.Ticks(6);
        Assert.Equal(Seat, Items(g, boat)[under], "dort sitzt Anna");
        EmptyHand(g);
        Click(g, boat, other, true);
        g.Until(() => Items(g, boat)[other] == 0 && g.Count(Seat) == 1, "die freie Bank ist in der Tasche");
        Click(g, boat, other, true);
        g.Ticks(6);
        Assert.Equal(1, g.Count(Seat), "nur einmal");
        g.Until(() => g.B!.BoatFits[boat].Items[other] == 0, "Bernd sieht es auch");
        int slot = Enumerable.Range(0, 9).First(i => g.A.Inventory[i].Id == Seat);
        g.A.SelectSlot(slot);
        Click(g, boat, 0);
        g.Until(() => Items(g, boat)[0] == Seat && g.Count(Seat) == 0, "sie steht jetzt am Heck");
        Assert.Equal(BoatFittings.FirstSeats.Length, InWorld(g, Seat), "keine zu viel");
    }

    [Test]
    public static void AChestAboardIsSharedByTwoAndComesOutOnlyEmpty()
    {
        using var g = new BoatServerTests.Game(second: true);
        int boat = Sail(g);
        g.Stand(1, -1.6, g.B);
        g.Hold(new ItemStack(Chest, 1));
        Click(g, boat, 1);
        g.Ticks(6);
        Assert.True(g.Count(Chest) == 1 && Items(g, boat)[1] == Seat, "der Platz ist besetzt");
        Click(g, boat, 0);
        g.Until(() => Items(g, boat)[0] == Chest && g.Count(Chest) == 0, "die Truhe steht");
        g.Hold(new ItemStack(Basket, 1), 1);
        Click(g, boat, 4);
        g.Until(() => Items(g, boat)[4] == Basket, "und ein Korb");

        g.Hold(new ItemStack(ItemIds.Stick, 20), 2);
        Click(g, boat, 0);
        g.Until(() => g.A.Container is { Kind: ContainerKind.Chest }, "Anna öffnet sie");
        Click(g, boat, 0, false, g.B);
        g.Until(() => g.B!.Container is { Kind: ContainerKind.Chest }, "Bernd auch");
        int size = g.Server.CargoForTest(boat, 0).Length;
        Assert.Equal(new BlockContainer(default, ContainerKind.Chest).Slots.Length, size, "so viele Felder wie an Land");
        g.A.ClickSlot(SlotArea.Inventory, 2, 2);
        g.Until(() => g.Server.CargoForTest(boat, 0).Any(x => x.Id == ItemIds.Stick && x.Count == 20), "die Stöcke liegen darin");
        g.Until(() => g.B!.Container!.Slots.Any(x => x.Id == ItemIds.Stick), "Bernd sieht sie");
        int at = System.Array.FindIndex(g.Server.CargoForTest(boat, 0), x => x.Id == ItemIds.Stick);
        // beide greifen im selben Augenblick zu
        g.A.ClickSlot(SlotArea.Container, at, 2);
        g.B!.ClickSlot(SlotArea.Container, at, 2);
        g.Until(() => g.Server.CargoForTest(boat, 0).All(x => x.IsEmpty), "leer");
        g.Ticks(6);
        Assert.Equal(20, InWorld(g, ItemIds.Stick), "zwanzig Stöcke, nicht vierzig");

        g.Server.SetFitForTest(boat, 0, new ItemStack(Chest, 1), new ItemStack(ItemIds.Stick, 3));
        EmptyHand(g);
        Click(g, boat, 0, true);
        g.Until(() => g.Heard("erst ausräumen"), "voll bleibt sie stehen");
        Assert.Equal(Chest, Items(g, boat)[0], "sie steht noch");
        // der Korb kommt leer heraus
        Click(g, boat, 4, true);
        g.Until(() => g.Count(Basket) == 1 && Items(g, boat)[4] == 0, "Korb zurück");
    }

    [Test]
    public static void ShieldsHangOnTheSideAndCargoSurvivesSaving()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos feet;
        ushort shield = Shield;
        try
        {
            using (var g = new BoatServerTests.Game(dir: null, keep: true))
            {
                dir = g.Dir;
                feet = g.Feet;
                int boat = Sail(g);
                g.Hold(new ItemStack(shield, 1));
                Click(g, boat, BoatFittings.ShieldCode + 3);
                g.Until(() => g.Server.FitForTest(boat)!.Value.Shields[3] == shield && g.Count(shield) == 0, "der Schild hängt");
                g.Hold(new ItemStack(ItemIds.Stick, 1));
                Click(g, boat, BoatFittings.ShieldCode + 4);
                g.Ticks(5);
                Assert.Equal(0, g.Server.FitForTest(boat)!.Value.Shields[4], "ein Stock nicht");
                g.Server.SetFitForTest(boat, 0, new ItemStack(Chest, 1), new ItemStack(ItemIds.Flint, 7), ItemStack.Empty, new ItemStack(ItemIds.Stick, 9));
                g.Server.SetFitForTest(boat, 1, ItemStack.Empty);
                int raft = g.Spawn(BoatKind.Raft, 5, -12);
                g.Server.SetFitForTest(raft, 0, new ItemStack(Basket, 1), new ItemStack(ItemIds.Carrot, 4));
                g.Server.SetFitForTest(raft, 1, new ItemStack(Basket, 1), new ItemStack(ItemIds.Rope, 2));
                g.Server.SaveForTest();
            }
            using (var g = new BoatServerTests.Game(dir: dir, feet: feet))
            {
                g.Until(() => g.Server.BoatsForTest().Length == 2, "beide Boote sind wieder da");
                int boat = g.Server.BoatsForTest().Single(b => b.Kind == BoatKind.SailBoat).Id, raft = g.Server.BoatsForTest().Single(b => b.Kind == BoatKind.Raft).Id;
                var items = Items(g, boat);
                Assert.True(items[0] == Chest && items[1] == 0 && items[3] == Seat && items[5] == Seat && items[7] == Seat, $"der Ausbau steht: {string.Join(",", items)}");
                Assert.Equal(shield, g.Server.FitForTest(boat)!.Value.Shields[3], "der Schild hängt noch");
                var inside = g.Server.CargoForTest(boat, 0);
                Assert.True(inside[0] is { Id: ItemIds.Flint, Count: 7 } && inside[2] is { Id: ItemIds.Stick, Count: 9 }, "jedes Ding in seinem Feld");
                Assert.True(g.Server.CargoForTest(raft, 0)[0].Id == ItemIds.Carrot && g.Server.CargoForTest(raft, 1)[0].Id == ItemIds.Rope, "die Körbe auf dem Floß");
                Assert.Equal(7, InWorld(g, ItemIds.Flint), "nichts doppelt");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void ABasketOnTheRaftTakesThePassengersPlace()
    {
        using var g = new BoatServerTests.Game(second: true);
        int raft = g.Spawn(BoatKind.Raft, 0, -4.2);
        g.Stand();
        g.Stand(1, -1.6, g.B);
        g.Hold(new ItemStack(Basket, 2));
        Click(g, raft, 0);
        g.Until(() => Items(g, raft)[0] == Basket, "vorn");
        g.A.SelectSlot(Enumerable.Range(0, 9).First(i => g.A.Inventory[i].Id == Basket));
        Click(g, raft, 1);
        g.Until(() => Items(g, raft)[1] == Basket && g.Count(Basket) == 0, "hinten");
        EmptyHand(g);
        g.Board(raft);
        EmptyHand(g, g.B);
        g.B!.UseEntity(raft);
        g.Ticks(8);
        Assert.True(g.B.Aboard is null, "neben dem Korb ist kein Platz mehr");
        Click(g, raft, 0, true); // vom Steuer aus
        g.Until(() => g.Count(Basket) == 1, "Korb heraus");
        g.B.UseEntity(raft);
        g.Until(() => g.B.Aboard is not null, "jetzt fährt Bernd mit");
        g.A.SelectSlot(Enumerable.Range(0, 9).First(i => g.A.Inventory[i].Id == Basket));
        Click(g, raft, 0);
        g.Ticks(6);
        Assert.Equal(1, g.Count(Basket), "wo jemand sitzt, steht kein Korb");
    }

    // ---------------- Zerlegen ----------------

    [Test]
    public static void TakingTheBoatApartGivesEverythingBackOnce()
    {
        using var g = new BoatServerTests.Game();
        var def = Boats.Get(BoatKind.SailBoat);
        g.Stand();
        g.Hold(new ItemStack(def.Item, 1));
        g.A.UseBlock(g.Feet.Offset(0, -1, -5));
        g.Until(() => g.A.Boats.Count == 1, "der Kiel schwimmt");
        int boat = g.Boat().Id;
        for (int step = 0; step < def.Steps.Length; step++)
        {
            int left = def.Steps[step].Count;
            ushort part = def.Steps[step].Item == Recipes.AnyBoard ? ItemIds.Board0 : def.Steps[step].Item == Recipes.AnyLog ? BlockIds.Log : def.Steps[step].Item;
            while (left > 0)
            {
                int n = System.Math.Min(left, ItemRegistry.MaxStack(part));
                g.Hold(new ItemStack(part, n));
                g.A.UseEntity(boat);
                g.Until(() => g.A.Inventory[0].IsEmpty, $"Schritt {step}");
                left -= n;
            }
        }
        g.Until(() => g.A.Boats[boat].Finished, "fertig");
        Assert.Equal(4, Items(g, boat).Count(x => x == Seat), "vier Bänke aus seinen Brettern");
        int boards = def.Steps.Where(s => s.Item == Recipes.AnyBoard).Sum(s => s.Count);

        g.Server.ClearInventoryForTest("Anna");
        EmptyHand(g);
        Click(g, boat, 1, true);
        g.Until(() => g.Count(Seat) == 1, "eine Bank herausgenommen");
        g.Server.SetFitForTest(boat, 0, new ItemStack(Chest, 1), new ItemStack(ItemIds.Stick, 3));
        g.Server.SetShieldForTest(boat, 2, new ItemStack(Shield, 1));
        g.Hold(new ItemStack(ItemIds.CrankSaw, 1), 5);
        g.A.Attack(boat);
        g.Until(() => g.Heard("erst ausräumen"), "mit voller Truhe nicht");
        Assert.Equal(1, g.Server.BoatsForTest().Length, "es schwimmt noch");
        g.Server.SetFitForTest(boat, 0, new ItemStack(Chest, 1));
        g.A.Attack(boat);
        g.Until(() => g.Server.BoatsForTest().Length == 0, "zersägt");
        g.Until(() => InWorld(g, Chest) == 1 && InWorld(g, Shield) == 1 && InWorld(g, Seat) == 1, "Truhe, Schild und die eine Bank");
        g.Ticks(40);
        Assert.Equal(boards - BoatFittings.SeatBoards, InWorld(g, ItemIds.Board0), "die Bretter der herausgenommenen Bank stecken in ihr");
    }

    // ---------------- Tiere an Bord ----------------

    private static int Beast(BoatServerTests.Game g, EntityKind kind, double x, double z)
    {
        int id = g.Server.SpawnAnimalForTest(kind, Livestock.Female, new Vec3d(g.Feet.X + 0.5 + x, g.Feet.Y, g.Feet.Z + 0.5 + z), 3);
        g.Until(() => g.A.Entities.ContainsKey(id), "das Tier ist zu sehen");
        return id;
    }

    private static bool OnPost(BoatServerTests.Game g, int boat, int post, int beast) => g.Server.FitForTest(boat)!.Value.Tied[post] == beast;

    [Test]
    public static void LedByHalterOrByRopeAnimalsComeAboardAndLeaveAtTheShore()
    {
        using var g = new BoatServerTests.Game(second: true);
        int boat = Sail(g);
        g.Stand(1.5, -1.6, g.B);
        for (int i = 0; i < 8; i++) g.Server.SetFitForTest(boat, i, ItemStack.Empty);
        g.Server.SetFitForTest(boat, 1, new ItemStack(Post, 1));
        g.Server.SetFitForTest(boat, 6, new ItemStack(Post, 1));
        int goat = Beast(g, EntityKind.Goat, -1, 0);

        EmptyHand(g);
        Click(g, boat, 1);
        g.Until(() => g.Heard("Führ ein Tier am Halfter her"), "ohne Tier am Seil");
        g.Hold(new ItemStack(ItemIds.Halter, 1));
        g.A.UseEntity(goat);
        g.Until(() => g.Count(ItemIds.Halter) == 0, "Halfter an");
        EmptyHand(g);
        Click(g, boat, 1);
        g.Until(() => OnPost(g, boat, 1, goat), "die Ziege steht an Bord");
        var slot = Boats.ToWorld(g.Boat().Position, g.Boat().Yaw, BoatFittings.BeastAt(1, 1));
        Assert.True((g.Server.AnimalPositionForTest(goat)!.Value - slot).Length < 0.3, "hinter dem Pfosten");
        // dahinter lässt sich nichts mehr stellen, und der Pfosten bleibt stehen
        g.Hold(new ItemStack(Chest, 1), 2);
        Click(g, boat, 0);
        g.Ticks(5);
        Assert.Equal(0, Items(g, boat)[0], "dort steht das Tier");
        EmptyHand(g);
        Click(g, boat, 1, true);
        g.Ticks(5);
        Assert.Equal(Post, Items(g, boat)[1], "der Pfosten hält ein Tier");

        // das Reittier kommt mit einem Seil, braucht zwei Plätze, und Bernd bindet es nicht los
        int deer = Beast(g, EntityKind.Wapiti, 1, 1);
        g.Server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle | Tack.Tamed);
        g.Hold(new ItemStack(ItemIds.Rope, 1), 3);
        g.Server.SetFitForTest(boat, 4, new ItemStack(Seat, 1));
        Click(g, boat, 6);
        g.Until(() => g.Heard("zwei Stellplätze frei"), "der hintere ist besetzt");
        Assert.Equal(1, g.Count(ItemIds.Rope), "das Seil bleibt in der Hand");
        g.Server.SetFitForTest(boat, 4, ItemStack.Empty);
        Click(g, boat, 6);
        g.Until(() => OnPost(g, boat, 6, deer) && g.Count(ItemIds.Rope) == 0, "das Wapiti steht an Bord");
        Assert.Equal(1, g.Server.AnimalsOfKindForTest(EntityKind.Wapiti).Length, "eines");
        g.Until(() => g.B!.BoatFits[boat].Tied[6] == deer, "Bernd sieht es dort");

        // hinaus aufs Wasser: beide fahren mit, dort geht niemand von Bord
        g.Board(boat);
        g.WishA = new Selfcraft.Core.Physics.HelmWish(1, 0);
        g.Ticks(200, () =>
        {
            var b = g.Boat();
            var at = Boats.ToWorld(b.Position, b.Yaw, BoatFittings.BeastAt(6, 2));
            Assert.True((g.Server.AnimalPositionForTest(deer)!.Value - at).Length < 0.6, "das Tier macht jede Bewegung mit");
        });
        g.WishA = default;
        g.A.BoatAction(BoatAct.Leave);
        g.Until(() => g.A.Aboard is null, "ausgestiegen");
        g.Server.MoveBoatForTest(boat, g.On(0, -23));
        g.Stand(2.5, -23);
        EmptyHand(g);
        Click(g, boat, 6);
        g.Until(() => g.Heard("kein Ufer in der Nähe"), "mitten auf dem See nicht");
        Assert.True(OnPost(g, boat, 6, deer), "es bleibt an Bord");

        g.Server.MoveBoatForTest(boat, g.On(0, -5.6));
        g.Stand();
        Click(g, boat, 6);
        g.Until(() => !OnPost(g, boat, 6, deer) && g.Count(ItemIds.Rope) == 1, "am Ufer geht es an Land, das Seil kommt zurück");
        Click(g, boat, 1);
        g.Until(() => !OnPost(g, boat, 1, goat), "die Ziege auch");
        foreach (int id in new[] { deer, goat })
        {
            var at = g.Server.AnimalPositionForTest(id)!.Value;
            Assert.True(g.A.World.GetBlock(at.ToBlockPos()) == BlockIds.Air && at.Y >= g.Feet.Y - 0.6, $"auf festem Boden: {at}");
        }
    }

    [Test]
    public static void AnimalsAboardStayThroughSavingAndLeaving()
    {
        string dir = "";
        BlockPos feet;
        try
        {
            using (var g = new BoatServerTests.Game(keep: true))
            {
                (dir, feet) = (g.Dir, g.Feet);
                int boat = Sail(g);
                for (int i = 0; i < 8; i++) g.Server.SetFitForTest(boat, i, ItemStack.Empty);
                g.Server.SetFitForTest(boat, 2, new ItemStack(Post, 1));
                g.Server.SetFitForTest(boat, 7, new ItemStack(Post, 1));
                g.Server.SetFitForTest(boat, 5, new ItemStack(Post, 1));
                int deer = Beast(g, EntityKind.Wapiti, 0, 1), goat = Beast(g, EntityKind.Goat, 1, 1), sheep = Beast(g, EntityKind.Sheep, -1, 1);
                g.Server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle | Tack.Bags | Tack.Tamed);
                g.Server.MoorForTest(boat, 2, deer);
                g.Server.MoorForTest(boat, 7, goat);
                g.Server.MoorForTest(boat, 5, sheep);
                g.Server.MoveBoatForTest(boat, g.On(0, -20));
                g.Ticks(20);
                g.Server.SaveForTest();
            }
            for (int round = 0; round < 2; round++)
                using (var g = new BoatServerTests.Game(dir: dir, feet: feet, keep: true))
                {
                    g.Until(() => g.Server.BoatsForTest().Length == 1, "das Boot ist da");
                    int boat = g.Boat().Id;
                    int deer = g.Server.AnimalsOfKindForTest(EntityKind.Wapiti).Single(), goat = g.Server.AnimalsOfKindForTest(EntityKind.Goat).Single(), sheep = g.Server.AnimalsOfKindForTest(EntityKind.Sheep).Single();
                    Assert.True(OnPost(g, boat, 2, deer) && OnPost(g, boat, 7, goat) && OnPost(g, boat, 5, sheep), $"Runde {round}: jedes an seinem Pfosten");
                    Assert.True((g.Server.MountForTest(deer)!.Value.Tack & (Tack.Saddle | Tack.Bags)) == (Tack.Saddle | Tack.Bags), "mit Sattel und Taschen");
                    g.Ticks(20);
                    Assert.True((g.Server.AnimalPositionForTest(goat)!.Value - g.Boat().Position).Length < 3, "an Bord, nicht im Wasser");
                    g.Server.SaveForTest();
                }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void WhenTheBoatIsGoneAnimalsAndCargoAreStillThere()
    {
        using var g = new BoatServerTests.Game();
        int boat = Sail(g);
        for (int i = 0; i < 8; i++) g.Server.SetFitForTest(boat, i, ItemStack.Empty);
        g.Server.SetFitForTest(boat, 3, new ItemStack(Chest, 1), new ItemStack(ItemIds.Flint, 5));
        g.Server.SetFitForTest(boat, 1, new ItemStack(Post, 1));
        g.Server.SetFitForTest(boat, 5, new ItemStack(Post, 1));
        int goat = Beast(g, EntityKind.Goat, 0, 1), sheep = Beast(g, EntityKind.Sheep, 1, 1);
        g.Server.MoorForTest(boat, 1, goat);
        g.Server.MoorForTest(boat, 5, sheep);
        g.Hold(new ItemStack(ItemIds.CrankSaw, 1));
        g.A.Attack(boat);
        g.Until(() => g.Heard("noch ein Tier angebunden"), "mit Tieren an Bord wird nichts zersägt");
        // stirbt eines, ist sein Pfosten frei
        g.Server.KillForTest(sheep);
        g.Until(() => OnPost(g, boat, 5, 0), "der Pfosten ist frei");
        g.Server.RemoveBoatForTest(boat);
        g.Until(() => g.A.Boats.Count == 0, "das Boot ist weg");
        g.Until(() => InWorld(g, ItemIds.Flint) == 5 && InWorld(g, Chest) == 1 && InWorld(g, Post) == 2, "Ladung und Ausbau liegen da, einmal");
        g.Ticks(20);
        var at = g.Server.AnimalPositionForTest(goat)!.Value;
        Assert.True(g.Server.AnimalsOfKindForTest(EntityKind.Goat).Length == 1 && at.Y >= g.Feet.Y - 0.6, $"die Ziege steht am Ufer: {at}");
    }
}
