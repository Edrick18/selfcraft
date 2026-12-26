using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Felderzahlen der Lager wie in Vintage Story (Truhe 16, Trichter 4). Was in alten Spielständen in Feldern lag, die es nicht mehr gibt, wartet im Behälter,
/// rückt nach und geht auf keinem Weg verloren.
/// </summary>
public static class StoreSizeTests
{
    private const int OldChest = 27, OldCart = 18;

    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    /// <summary>So viele Beile, jedes anders abgenutzt: Sie stapeln nicht, und jedes ist zu erkennen.</summary>
    private static ItemStack[] Axes(int count) => [.. Enumerable.Range(1, count).Select(i => S(ItemIds.FlintAxe, 1, i))];

    private static int[] Worn(IEnumerable<ItemStack> stacks) => [.. stacks.Where(s => !s.IsEmpty && s.Id == ItemIds.FlintAxe).Select(s => s.Data).Order()];

    private static bool All(IEnumerable<ItemStack> stacks, int count) => Worn(stacks).SequenceEqual(Enumerable.Range(1, count));

    private static List<SavedContainer.SavedStack> Saved(IEnumerable<ItemStack> stacks) =>
        [.. stacks.Select(s => new SavedContainer.SavedStack { Id = s.IsEmpty ? (ushort)0 : s.Id, Count = s.Count, Data = s.Data, Extra = s.Extra })];

    // ---------------- Zahlen ----------------

    [Test]
    public static void StoresHaveTheSizesOfVintageStory()
    {
        foreach (var (kind, slots) in new[]
                 {
                     (ContainerKind.Chest, 16), (ContainerKind.InputChest, 16), (ContainerKind.OutputChest, 16), (ContainerKind.Hopper, 4), (ContainerKind.ReedBasket, 8), (ContainerKind.Vessel, 12),
                     (ContainerKind.Fridge, 16), (ContainerKind.Cart, 16), (ContainerKind.MineCart, 16), (ContainerKind.Freezer, 36), (ContainerKind.Cupboard, 16),
                     (ContainerKind.IceChest, 16 + 1), (ContainerKind.IceCabinet, 36 + 1), // dazu das Eisfach
                 })
        {
            Assert.Equal(slots, ContainerRules.SlotCount(kind), ContainerRules.Title(kind));
            Assert.True(ContainerRules.OutputSlots(kind).All(i => i < slots), $"{kind}: Greifer greift nur in vorhandene Felder");
        }
        Assert.Equal(16, Loot.Slots, "eine alte Truhe ist so groß wie jede andere");
        Assert.True(Boats.All.Where(b => b.Storage > 0).All(b => b.Storage <= 36) && Boats.All.Single(b => b.Kind == BoatKind.Trawler).Storage == 16 && Boats.All.Single(b => b.Kind == BoatKind.Steamer).Storage == 36,
            "Kutter wie eine Truhe, Dampfboot wie zwei");
        // Vintage Story: Vorratsgefäß und Truhe nehmen alles, auch leere Taschen, gefüllte nicht
        foreach (var kind in new[] { ContainerKind.Chest, ContainerKind.Vessel, ContainerKind.ReedBasket })
        {
            var store = new BlockContainer(default, kind);
            Assert.True(store.CanInsert(S(BlockIds.Dirt)) && store.CanInsert(S(ItemIds.Basket)), $"{kind}: Erde und leerer Korb");
        }
    }

    [Test]
    public static void WindowsShowFullRows()
    {
        Assert.True(WindowSpots.SideColumns(16) == 4 && WindowSpots.SideColumns(36) == 9 && WindowSpots.SideColumns(8) == 4 && WindowSpots.SideColumns(1) == 1, "daneben: Truhe vier Spalten, 36 Felder neun");
        foreach (var (slots, columns) in new[] { (16, 8), (36, 9), (12, 6), (9, 9), (8, 8), (4, 10) })
            Assert.Equal(columns, WindowSpots.MainColumns(slots, 10), $"{slots} Felder im großen Fenster");
    }

    // ---------------- Nichts geht verloren ----------------

    [Test]
    public static void SurplusWaitsAndMovesUp()
    {
        foreach (var kind in new[] { ContainerKind.Chest, ContainerKind.InputChest, ContainerKind.OutputChest, ContainerKind.Hopper, ContainerKind.Fridge, ContainerKind.Cupboard })
        {
            int now = ContainerRules.SlotCount(kind);
            var c = SavedContainer.From(new BlockContainer(new BlockPos(1, 2, 3), kind, Axes(OldChest))).ToContainer()!;
            Assert.True(c.Slots.Length == now && c.Slots.All(s => !s.IsEmpty) && c.Spill!.Count == OldChest - now, $"{kind}: {now} Felder voll, der Rest wartet");
            Assert.True(!c.CanInsert(S(ItemIds.Flint)) && c.Insert(S(ItemIds.Flint, 5)).Count == 5, $"{kind}: überfüllt nimmt er nichts an");
            // zweimal gespeichert und geladen: noch immer alles da
            c = SavedContainer.From(SavedContainer.From(c).ToContainer()!).ToContainer()!;
            Assert.True(All(c.Slots.Concat(c.Spill!), OldChest), $"{kind}: nach dem Speichern");
            var taken = new List<ItemStack>();
            while (!c.IsEmpty)
            {
                int full = Array.FindIndex(c.Slots, s => !s.IsEmpty);
                taken.Add(c.Slots[full]);
                c.Slots[full] = ItemStack.Empty;
                c.TakeUpSpill();
                Assert.True(taken.Count <= OldChest, $"{kind}: nichts verdoppelt sich");
            }
            Assert.True(All(taken, OldChest) && c.Spill is null, $"{kind}: alle {OldChest} kommen heraus");
            Assert.True(c.CanInsert(S(ItemIds.Flint)), $"{kind}: leer nimmt er wieder an");
        }
        // Gleiches wird zusammengelegt, dann bleibt gar nichts übrig
        var merged = SavedContainer.From(new BlockContainer(default, ContainerKind.Chest, [.. Enumerable.Range(0, OldChest).Select(i => S(i % 2 == 0 ? ItemIds.Flint : ItemIds.Stick))])).ToContainer()!;
        Assert.True(merged.Spill is null && merged.CountOf(ItemIds.Flint) == 14 && merged.CountOf(ItemIds.Stick) == 13, "Reste auf gleichen Stapeln");
    }

    [Test]
    public static void TheIceStaysInItsCompartment()
    {
        foreach (var (kind, old) in new[] { (ContainerKind.IceChest, 12), (ContainerKind.IceCabinet, 20) })
        {
            ItemStack[] before = [.. Axes(old), S(ItemIds.IceLump, 9)];
            var saved = SavedContainer.From(new BlockContainer(default, kind, before));
            for (int round = 1; round <= 2; round++) // das zweite Mal schon mit den neuen Feldern
            {
                var c = saved.ToContainer()!;
                Assert.True(Icebox.HasIce(c) && c.Slots[Icebox.IceSlot(kind)].Count == 9 && c.CountOf(ItemIds.IceLump) == 9, $"{kind}, Laden {round}: Eis im Eisfach");
                Assert.True(All(c.Slots, old) && c.Spill is null, $"{kind}, Laden {round}: Vorräte unverändert");
                saved = SavedContainer.From(c);
            }
        }
    }

    /// <summary>Eine geladene Welt mit einer Truhe voller Beile aus der Zeit der 27 Felder.</summary>
    private static void WithOldChests(Action<BagServerTests.Game, BlockPos[]> act, params (BlockPos At, ushort Block)[] more)
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos[] chests;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                chests = [g.Feet.Offset(2, 0, 0)];
                g.Server.SetBlocks([(chests[0], BlockIds.Chest), .. more.Select(m => (chests[0].Offset(m.At.X, m.At.Y, m.At.Z), m.Block))]);
                g.Wait(() => g.Block(chests[0]) == BlockIds.Chest, "Truhe steht");
                g.Server.Stop();
            }
            new WorldStorage(dir).SaveContainers([SavedContainer.From(new BlockContainer(chests[0], ContainerKind.Chest, Axes(OldChest)))]);
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                g.Wait(() => g.Block(chests[0]) == BlockIds.Chest, "Truhe wieder da");
                act(g, chests);
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void TwoPlayersEmptyAnOldChestAndBreakIt() => WithOldChests((g, chests) =>
    {
        var chest = chests[0];
        g.B = g.Join("Bert");
        g.A.UseBlock(chest);
        g.B.UseBlock(chest);
        g.Wait(() => g.A.Container?.Pos == chest && g.B.Container?.Pos == chest, "beide sehen hinein");
        Assert.True(g.A.Container!.Slots.Length == 16 && g.A.Container.Slots.All(s => !s.IsEmpty), "16 Felder, alle voll");
        // Anna und Bert nehmen abwechselnd: Das Feld füllt sich wieder, beide sehen dasselbe
        for (int k = 0; k < 4; k++)
        {
            var who = k % 2 == 0 ? g.A : g.B!;
            int had = who.Inventory.CountOf(ItemIds.FlintAxe);
            who.ClickSlot(SlotArea.Container, 3, SlotButton.Quick);
            g.Wait(() => who.Inventory.CountOf(ItemIds.FlintAxe) == had + 1, $"Beil {k + 1} genommen");
        }
        g.Wait(() => g.A.Container!.Slots.SequenceEqual(g.B!.Container!.Slots) && g.A.Container.Slots.All(s => !s.IsEmpty), "nachgerückt, bei beiden");
        Assert.True(!g.A.Container!.Slots.Any(s => g.A.Inventory.Snapshot().Contains(s)), "nichts doppelt");
        // Umräumen im überfüllten Behälter: am Mauszeiger tauschen
        g.A.ClickSlot(SlotArea.Container, 0, SlotButton.Take);
        g.Wait(() => !g.A.Cursor.IsEmpty, "Beil am Mauszeiger");
        g.A.ClickSlot(SlotArea.Container, 5, SlotButton.Take);
        g.Idle(300);
        g.A.CloseInventory();
        g.B!.CloseInventory();
        g.Idle(300);
        ItemStack[] Everything() => [.. g.Server.StacksForTest(), .. g.Server.ContainerSlotsForTest(chest)];
        // 27 minus 4 Genommene minus das am Mauszeiger: 22, davon 16 in den Feldern
        Assert.True(Worn(Everything()).Length == OldChest - 6, "sechs warten noch");
        g.A.SelectSlot(9); // mit leerer Hand, sonst nutzt sich eines der Beile dabei ab
        g.A.RequestBreak(chest);
        g.Wait(() => g.Block(chest) == BlockIds.Air, "Truhe abgebaut");
        g.Wait(() => All(g.Server.StacksForTest(), OldChest), "alle 27 sind da: im Gepäck oder am Boden");
    });

    [Test]
    public static void AHopperDrainsAnOldChest() => WithOldChests((g, chests) =>
    {
        var target = chests[0].Offset(0, -2, 0);
        g.Wait(() => g.Block(target) == BlockIds.Chest, "Truhe darunter");
        // oben 27, unten Platz für 16, im Trichter 4: es bleiben 7
        ItemStack[] Each(BlockPos p) => g.Server.ContainerSlotsForTest(p);
        g.Wait(() => Worn(Each(target)).Length == 16 && Worn(Each(chests[0])).Length == 7 && Worn(Each(chests[0].Offset(0, -1, 0))).Length == 4, "umgelagert", 60000);
        Assert.True(All(Each(target).Concat(Each(chests[0])).Concat(Each(chests[0].Offset(0, -1, 0))), OldChest), "alle 27, keines doppelt");
    }, (new BlockPos(0, -1, 0), BlockIds.Hopper), (new BlockPos(0, -2, 0), BlockIds.Chest));

    [Test]
    public static void TheStorageBoardReachesEverythingInAnOldChest() => WithOldChests((g, chests) =>
    {
        var board = chests[0].Offset(1, 0, 0);
        g.A.UseBlock(board);
        g.Wait(() => g.A.Terminal is { Entries.Length: 16 }, "Lagerbrett zeigt, was in den Feldern liegt");
        var got = new List<ItemStack>();
        while (got.Count < OldChest)
        {
            var next = g.A.Terminal!.Entries.First(e => e.ItemId == ItemIds.FlintAxe && got.All(s => s.Data != e.Data));
            g.A.TerminalClick(next.ItemId, next.Data, 2, next.Extra);
            g.Wait(() => g.A.Inventory.CountOf(ItemIds.FlintAxe) == 1, $"Beil {got.Count + 1} aus dem Lager");
            got.Add(g.A.Inventory.Snapshot().First(s => s.Id == ItemIds.FlintAxe));
            int left = System.Math.Min(16, OldChest - got.Count);
            g.Server.ClearInventoryForTest("Anna");
            g.Wait(() => g.A.Inventory.CountOf(ItemIds.FlintAxe) == 0 && g.A.Terminal is { } t && t.Entries.Length == left, $"{left} Sorten zu sehen");
        }
        Assert.True(All(got, OldChest), "alle 27 kamen heraus");
    }, (new BlockPos(1, 0, 0), BlockIds.Terminal1));

    [Test]
    public static void AnOldChestDropsEverythingWhenBrokenAtOnce() => WithOldChests((g, chests) =>
    {
        g.A.RequestBreak(chests[0]); // ungeöffnet, elf Beile warten noch
        g.Wait(() => g.Block(chests[0]) == BlockIds.Air, "Truhe abgebaut");
        g.Wait(() => All(g.Server.StacksForTest(), OldChest), "alle 27 sind da");
        g.Idle();
        Assert.True(All(g.Server.StacksForTest(), OldChest), "und keines doppelt");
    });

    /// <summary>In jedem Feld der Lore liegt ein Stock, vier Beile aus der alten Zeit warten auf Platz: Gewicht und Haufen rechnen sie mit.</summary>
    [Test]
    public static void TheLorryWeighsWhatStillWaits()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos feet;
            using (var g = new BagServerTests.Game(dir))
            {
                feet = g.Feet;
                g.Server.Stop();
            }
            var load = Enumerable.Repeat(S(ItemIds.Stick), ContainerRules.CartSlots).Concat(Axes(4));
            new WorldStorage(dir).SaveAnimals([new() { Kind = (byte)EntityKind.MineCart, X = feet.X - 1.5, Y = feet.Y, Z = feet.Z + 0.5, Loot = Saved(load), Wagon = new SavedWagon { Kind = (byte)WagonKind.Cart, Train = -1 } }]);
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                g.Wait(() => g.A.Wagons.Count == 1, "Lore steht");
                double sticks = 1.0 / ItemRegistry.MaxStack(ItemIds.Stick), axes = 4.0 / ContainerRules.CartSlots;
                g.Wait(() => System.Math.Abs(g.A.Wagons.Values.First().Fill - sticks - axes) < 0.01, $"Füllung {sticks + axes:0.00}, die vier Beile zählen mit");
                Assert.Equal(ItemIds.Stick, g.A.Wagons.Values.First().Cargo, "obenauf liegt, wovon am meisten darin ist");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    /// <summary>Karren, Lore und Kutter mit 18 Beilen aus der alten Zeit: geöffnet, zweimal gespeichert, leer geräumt und aufgehoben.</summary>
    [Test]
    public static void CartsAndBoatsKeepTheirOldLoad()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos feet;
            using (var g = new BagServerTests.Game(dir))
            {
                feet = g.Feet;
                g.Server.Stop();
            }
            var storage = new WorldStorage(dir);
            SavedAnimal Load(EntityKind kind, int dx, int dz = 0) => new() { Kind = (byte)kind, X = feet.X + dx + 0.5, Y = feet.Y, Z = feet.Z + dz + 0.5, Loot = Saved(Axes(OldCart)) };
            var boat = Load(EntityKind.Boat, 0, 4);
            boat.Boat = new SavedBoat { Kind = (byte)BoatKind.Trawler, Step = Boats.Get(BoatKind.Trawler).Steps.Length };
            var lorry = Load(EntityKind.MineCart, -2);
            lorry.Wagon = new SavedWagon { Kind = (byte)WagonKind.Cart, Train = -1 };
            storage.SaveAnimals([Load(EntityKind.Cart, 2), lorry, boat]);
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                g.Wait(() => g.A.Entities.Values.Any(e => e.Kind == EntityKind.Cart), "Karren steht");
                int cart = g.A.Entities.Values.First(e => e.Kind == EntityKind.Cart).Id;
                g.A.OpenBeside(default, cart);
                g.Wait(() => g.A.Sides[0] is { Kind: ContainerKind.Cart, Slots.Length: 16 }, "Ladefläche offen");
                g.A.ClickSlot(SideWindows.Area(0), 0, SlotButton.Quick);
                g.Wait(() => g.A.Inventory.CountOf(ItemIds.FlintAxe) == 1 && g.A.Sides[0]!.Slots.All(s => !s.IsEmpty), "eins genommen, eins nachgerückt");
                Assert.True(!g.A.Sides[0]!.Slots.Contains(g.A.Inventory.Snapshot().First(s => s.Id == ItemIds.FlintAxe)), "nicht doppelt");
                g.Server.Stop();
            }
            var after = new WorldStorage(dir).LoadAnimals().Where(a => a.Loot is { Count: > 0 }).ToDictionary(a => (EntityKind)a.Kind, a => a.Loot!.Count(s => s.Id == ItemIds.FlintAxe));
            Assert.Equal(OldCart - 1, after[EntityKind.Cart], "Karren: alles außer dem Genommenen");
            Assert.Equal(OldCart, after[EntityKind.MineCart], "Lore: alles gespeichert");
            Assert.Equal(OldCart, after[EntityKind.Boat], "Kutter: alles gespeichert");
            // noch einmal geladen: ganz leer räumen, dann lassen sie sich aufheben, und nichts bleibt zurück
            using (var g = new BagServerTests.Game(dir))
            {
                foreach (var (kind, hold, count, item) in new[]
                         {
                             (EntityKind.Cart, ContainerKind.Cart, OldCart - 1, ItemIds.Cart), (EntityKind.MineCart, ContainerKind.MineCart, OldCart, Wagons.Get(WagonKind.Cart).Item),
                             (EntityKind.Boat, ContainerKind.BoatHold, OldCart, Boats.Get(BoatKind.Trawler).Item),
                         })
                {
                    g.Fresh();
                    g.Wait(() => g.A.Entities.Values.Any(e => e.Kind == kind), $"{kind} steht");
                    int id = g.A.Entities.Values.First(e => e.Kind == kind).Id;
                    g.A.OpenBeside(default, id);
                    g.Wait(() => g.A.Sides[0]?.Kind == hold, $"{kind}: offen");
                    var got = new List<ItemStack>();
                    while (got.Count < count)
                    {
                        int left = count - got.Count - 1;
                        g.A.ClickSlot(SideWindows.Area(0), Array.FindIndex(g.A.Sides[0]!.Slots, s => !s.IsEmpty), SlotButton.Quick);
                        g.Wait(() => g.A.Inventory.CountOf(ItemIds.FlintAxe) == 1 && g.A.Sides[0]!.Slots.Count(s => !s.IsEmpty) == System.Math.Min(16, left), $"{kind}: Beil {got.Count + 1} genommen");
                        got.Add(g.A.Inventory.Snapshot().First(s => s.Id == ItemIds.FlintAxe));
                        g.Fresh(); // ohne Tasche passen nur zehn ins Gepäck
                    }
                    Assert.Equal(count, Worn(got).Distinct().Count(), $"{kind}: jedes Beil nur einmal");
                    g.A.CloseSide(0);
                    g.Set(0, S(ItemIds.HandSaw0)); // zum Zerlegen des Kutters
                    g.A.SelectSlot(0);
                    g.A.Attack(id);
                    g.Wait(() => g.A.Entities.Values.All(e => e.Kind != kind) && g.Server.StacksForTest().Any(s => s.Id == item), $"{kind} aufgehoben");
                    Assert.Equal(0, Worn(g.Server.StacksForTest()).Length, $"{kind}: beim Aufheben fällt nichts mehr heraus");
                }
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
