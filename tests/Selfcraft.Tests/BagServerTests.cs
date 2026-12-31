using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Taschen und Rucksäcke am laufenden Server: Umstecken, Wegwerfen, Abstellen, Tod, Trennen, Speichern. Überall gilt: Der Inhalt bleibt in der Tasche,
/// nichts geht verloren, nichts verdoppelt sich. Die Regeln des Inventars selbst prüft <see cref="BagTests"/>.
/// </summary>
public static class BagServerTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private const int B0 = Inventory.FirstBag, First = Inventory.FirstContent;

    internal sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient A;
        public GameClient? B;
        public readonly BlockPos Feet;
        public readonly List<ClientEvent> Events = [];
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null, WorldSettings? settings = null)
        {
            (_dir, _keep) = (dir ?? MechanicsTests.TempDir(), dir is not null);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 99, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
                Settings = settings,
            });
            Server.Start();
            A = Join("Anna");
            Feet = A.StartPosition.ToBlockPos();
            Wait(() => A.World.HasChunk(Feet.Chunk) && A.World.HasChunk(Feet.Offset(0, -1, 0).Chunk) && Server.PositionForTest("Anna") is not null, "Chunk"); // der Boden kann im Chunk darunter liegen
            Server.AirTemperatureForTest = 15;
            if (A.World.GetBlock(Feet.Offset(0, -1, 0)) == BlockIds.Planks) return; // eine geladene Welt steht schon
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -6; dz <= 6; dz++)
            for (int dx = -6; dx <= 6; dx++)
            {
                blocks.Add((Feet.Offset(dx, -1, dz), BlockIds.Planks));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((Feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            Wait(() => blocks.All(b => A.World.HasChunk(b.Item1.Chunk)), "Chunks");
            Server.SetBlocks([.. blocks]);
            Wait(() => blocks.All(b => Block(b.Item1) == b.Item2), "Boden steht");
        }

        public GameClient Join(string name) => GameClient.Connect("127.0.0.1", Server.Port, name, TimeSpan.FromSeconds(10));

        public void Pump()
        {
            A.Poll(Events.Add);
            B?.Poll(_ => { });
        }

        public void Wait(Func<bool> condition, string what, int ms = 15000) => Assert.Eventually(condition, Pump, what, ms);

        public void Idle(int ms = 400)
        {
            long end = Environment.TickCount64 + ms;
            while (Environment.TickCount64 < end) { Pump(); Thread.Sleep(10); }
        }

        public ushort Block(BlockPos pos) => A.World.GetBlock(pos);
        public void Click(int slot, int button = 0) => A.ClickSlot(SlotArea.Inventory, slot, button);

        public void Set(int slot, ItemStack stack)
        {
            Server.SetSlotForTest("Anna", slot, stack);
            Wait(() => Assert.Placed(A.Inventory[slot], stack), "im Feld");
        }

        public void Wear(int place, ushort bag, params ItemStack[] inside)
        {
            Server.WearBagForTest("Anna", place, bag, inside);
            Wait(() => A.Inventory[B0 + place].Id == bag, "Tasche steckt");
        }

        public void Fresh()
        {
            Server.ClearInventoryForTest("Anna");
            Wait(() => A.Inventory.Size == Inventory.DefaultSize && A.Inventory.Snapshot().All(s => s.IsEmpty) && A.Cursor.IsEmpty, "leeres Inventar");
        }

        public List<ClientEntity> Lying(ushort id) => A.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == id).ToList();

        /// <summary>So oft gibt es das: im Inventar, am Mauszeiger, liegend, in losen und in stehenden Taschen.</summary>
        public int Everywhere(ushort id, params BlockPos[] standing)
        {
            int n = 0;
            Server.HoldForTest(() => n = Server.CountForTest(id) + standing.Sum(p => Server.ContainerSlotsForTest(p).Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count))); // in einem Augenblick
            return n;
        }

        public void Dispose()
        {
            B?.Dispose();
            A.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    // ---------------- Umstecken ----------------

    [Test]
    public static void BagsMoveWithTheirContent()
    {
        using var g = new Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
        g.Wear(1, ItemIds.HidePouch, S(ItemIds.Flint, 7), S(ItemIds.Charcoal, 2));
        // Beutel heraus, der Korb bleibt; dann in den vierten Platz
        g.Click(B0 + 1);
        g.Wait(() => g.A.Cursor.Id == ItemIds.HidePouch && g.A.Cursor.Data == 2 && g.A.Inventory.Size == First + 3, "der volle Beutel am Mauszeiger");
        Assert.Equal(1, g.Server.LooseBagsForTest(), "eine Nummer vergeben");
        g.Click(B0 + 3);
        g.Wait(() => g.A.Cursor.IsEmpty && g.A.Inventory[B0 + 3].Id == ItemIds.HidePouch && g.A.Inventory[First + 3] == S(ItemIds.Flint, 7), "im vierten Platz, Inhalt dahinter");
        Assert.Equal(0, g.Server.LooseBagsForTest(), "Nummer wieder frei");
        // Volle gegen volle: jede behält ihres, auch wenn die neue kleiner ist
        g.Click(B0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "Korb am Mauszeiger");
        g.Click(B0 + 3);
        g.Wait(() => g.A.Cursor.Id == ItemIds.HidePouch && g.A.Inventory[B0 + 3].Id == ItemIds.Basket, "getauscht");
        Assert.True(g.A.Inventory.Size == First + 3 && g.A.Inventory[First] == S(ItemIds.Stick, 5) && g.A.Cursor.Data == 2, "im Korb die Stöcke, im Beutel zwei Stapel");
        g.Click(B0);
        g.Wait(() => g.A.Inventory[First] == S(ItemIds.Flint, 7) && g.A.Inventory[First + 1] == S(ItemIds.Charcoal, 2) && g.A.Inventory[First + 4] == S(ItemIds.Stick, 5), "alles da");
        Assert.True(g.Server.CountForTest(ItemIds.Flint) == 7 && g.Server.CountForTest(ItemIds.Stick) == 5, "nichts doppelt");
    }

    [Test]
    public static void OnlyADeliberateClickChangesABagSlot()
    {
        using var g = new Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket);
        g.Set(0, S(ItemIds.HidePouch));
        g.Click(0, 2); // Umschalt-Klick: in den Korb, nicht in den freien Taschenplatz
        g.Wait(() => g.A.Inventory[First].Id == ItemIds.HidePouch && g.A.Inventory[0].IsEmpty, "der leere Beutel liegt im Korb");
        g.Click(First, 2);
        g.Wait(() => g.A.Inventory[0].Id == ItemIds.HidePouch, "und wieder in der Schnellleiste");
        Assert.True(g.A.Inventory[B0 + 1].IsEmpty, "der Taschenplatz blieb frei");
        // Verteilen legt nie etwas in einen Taschenplatz
        g.Click(0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.HidePouch, "am Mauszeiger");
        g.A.SpreadSlots(true, [(SlotArea.Inventory, B0 + 1), (SlotArea.Inventory, 5)]);
        g.Wait(() => g.A.Inventory[5].Id == ItemIds.HidePouch, "nur ins gewöhnliche Feld");
        Assert.True(g.A.Inventory[B0 + 1].IsEmpty, "Taschenplatz frei");
        // Aufgesammelte und hergestellte Taschen bleiben ebenfalls gewöhnliche Dinge
        g.Server.DropItemForTest(g.A.StartPosition, S(ItemIds.Quiver));
        g.Wait(() => g.A.Inventory[0].Id == ItemIds.Quiver, "der leere Köcher kommt in die Schnellleiste");
        // Umschalt-Klick auf den Taschenplatz: eine leere geht heraus, eine volle bleibt
        g.Set(First, S(ItemIds.Charcoal));
        g.Click(B0, 2);
        g.Click(0, 2); // kommt danach an
        g.Wait(() => g.A.Inventory[First + 1].Id == ItemIds.Quiver, "zweiter Klick angekommen");
        Assert.True(g.A.Inventory[B0].Id == ItemIds.Basket && g.A.Inventory[First].Id == ItemIds.Charcoal, "der volle Korb blieb");
        g.Set(First, ItemStack.Empty);
        g.Set(First + 1, ItemStack.Empty);
        g.Click(B0, 2);
        g.Wait(() => g.A.Inventory[B0].IsEmpty && g.A.Inventory[0].Id == ItemIds.Basket && g.A.Inventory.Size == First, "der leere liegt in der Schnellleiste, nicht in sich selbst");
    }

    [Test]
    public static void ACountOfTheIngredientsSkipsWornBags()
    {
        using var g = new Game();
        g.Fresh();
        var recipe = Recipes.All.First(r => r.Output.Id == ItemIds.OreBag);
        for (int i = 0; i < 3; i++) g.Wear(i, ItemIds.PackFrame);
        g.Wear(3, ItemIds.LinenBag, S(ItemIds.Stick, 3));
        int slot = 0;
        foreach (var part in recipe.Inputs.Select((id, i) => (Id: id, N: recipe.Amount(i))).Where(x => x.Id != 0 && x.Id != ItemIds.LinenBag)) g.Set(slot++, S(part.Id, part.N));
        g.A.FillRecipe(recipe.Id);
        g.Idle();
        Assert.True(g.A.Grid.All(x => x.IsEmpty) && g.A.Inventory[B0 + 3].Id == ItemIds.LinenBag, "die getragene Tasche ist keine Zutat");
        g.Set(9, S(ItemIds.LinenBag));
        g.A.FillRecipe(recipe.Id);
        g.Wait(() => g.A.Grid.Any(x => x.Id == ItemIds.LinenBag), "die andere schon");
        Assert.True(g.A.Inventory[B0 + 3].Id == ItemIds.LinenBag && g.A.Inventory.CountOf(ItemIds.Stick) == 3, "der getragene mit seinem Inhalt unverändert");
        g.A.CloseInventory();
        g.Wait(() => g.A.Grid.All(x => x.IsEmpty), "Raster leer");
        Assert.Equal(1, g.A.Inventory.CountOf(ItemIds.LinenBag), "zurück im Gepäck");
    }

    // ---------------- Verschobene Feldnummern ----------------

    [Test]
    public static void ClicksOnAnOldLayoutDoNothing()
    {
        using var g = new Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
        g.Wear(1, ItemIds.HidePouch, S(ItemIds.Flint, 7), S(ItemIds.Charcoal, 2), S(ItemIds.Coal, 4));
        // Der Korb geht heraus; gleich darauf, bevor der neue Stand da ist, ein Klick auf das alte Feld des Feuersteins (heute stünde dort die Kohle … oder nichts)
        g.Click(B0);
        g.Click(First + 3);
        g.Click(First + 3, 2);
        g.A.SpreadSlots(true, [(SlotArea.Inventory, First + 3)]);
        g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "nur der Korb hängt am Mauszeiger");
        g.Idle();
        Assert.True(g.A.Cursor == g.A.Cursor with { Id = ItemIds.Basket } && g.A.Inventory[First] == S(ItemIds.Flint, 7) && g.A.Inventory[First + 1] == S(ItemIds.Charcoal, 2)
                    && g.A.Inventory[First + 2] == S(ItemIds.Coal, 4), "die Klicks auf den alten Stand trafen nichts");
        // Danach stimmt der Stand wieder: derselbe Klick auf die neue Nummer geht
        g.Click(B0);
        g.Wait(() => g.A.Cursor.IsEmpty && g.A.Inventory[First + 3] == S(ItemIds.Flint, 7), "Korb steckt wieder");
        g.Click(First + 3);
        g.Wait(() => g.A.Cursor == S(ItemIds.Flint, 7), "jetzt trifft er den Feuerstein");
        g.Click(First + 3);
        g.Wait(() => g.A.Cursor.IsEmpty, "abgelegt");
        // Wegwerfen ebenso; Schnellleiste und Taschenplätze behalten ihre Nummern und gehen immer
        g.Set(2, S(ItemIds.Stick, 3));
        g.Click(B0);
        g.Click(2, 2); // Umschalt-Klick aus der Schnellleiste, noch mit dem alten Stand
        g.Wait(() => g.A.Inventory[2].IsEmpty && g.A.Inventory.CountOf(ItemIds.Stick) == 3, "die Schnellleiste geht auch mit altem Stand");
    }

    [Test]
    public static void AGunPartFromAnOldLayoutStaysWhereItIs()
    {
        using var g = new Game();
        g.Fresh();
        g.Set(0, S(ItemIds.Musket));
        g.Wear(0, ItemIds.Basket);
        g.Wear(1, ItemIds.HidePouch, default, default, default, S(ItemIds.Bayonet));
        PartSlot muzzle = PartSlot.Muzzle;
        bool Fitted() => !g.A.Guns.Of(g.A.Inventory[0])![muzzle].IsEmpty;
        // Der Korb geht heraus. Die Nummer aus dem alten Stand meint ein leeres Feld, im neuen läge dort das Bajonett
        g.Click(B0);
        g.A.FitGunPart(0, muzzle, First + 3);
        g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "Korb am Mauszeiger");
        g.Idle();
        Assert.True(!Fitted() && g.A.Inventory[First + 3] == S(ItemIds.Bayonet), "nichts angebaut, was man nicht gemeint hat");
        g.A.FitGunPart(0, muzzle, First + 3);
        g.Wait(() => Fitted() && g.A.Inventory[First + 3].IsEmpty, "mit dem neuen Stand sitzt es");
        // Eine Waffe in der Tasche ebenso
        g.A.FitGunPart(0, muzzle, null);
        g.Wait(() => !Fitted() && g.Server.CountForTest(ItemIds.Bayonet) == 1, "wieder ab, genau eins");
    }

    [Test]
    public static void OnlyWhatIsAtHandIsEaten()
    {
        // Essen nennt das Feld aus der Hand: Es muss eines der Schnellleiste sein, sonst träfe eine wandernde Nummer etwas anderes
        using var g = new Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Bread, 3));
        g.Server.SetSatietyForTest("Anna", 200);
        g.A.SelectSlot(B0);
        g.Wait(() => g.A.Inventory.Selected == B0, "Taschenplatz gewählt");
        g.A.Eat();
        g.Idle();
        Assert.Equal(3, g.A.Inventory.CountOf(ItemIds.Bread), "aus der Tasche isst man nicht");
        g.A.SwapHands();
        g.Idle();
        Assert.True(g.A.OffHand.IsEmpty && g.A.Inventory[B0].Id == ItemIds.Basket, "und die Tasche kommt nicht in die Nebenhand");
    }

    // ---------------- Mauszeiger ----------------

    [Test]
    public static void ABagOnTheCursorGoesBackWithItsContent()
    {
        using var g = new Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
        g.Click(B0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "am Mauszeiger");
        g.A.CloseInventory();
        g.Wait(() => g.A.Cursor.IsEmpty && g.A.Inventory[B0].Id == ItemIds.Basket && g.A.Inventory[First] == S(ItemIds.Stick, 5), "Fenster zu: zurück in den Platz samt Inhalt");
        // Kein Platz mehr frei: Sie fällt voll vor die Füße
        for (int i = 1; i < 4; i++) g.Wear(i, ItemIds.HidePouch);
        g.Set(0, S(ItemIds.HidePouch));
        g.Click(0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.HidePouch, "leerer Beutel am Mauszeiger");
        g.Click(B0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.Basket && g.A.Cursor.Data == 1, "getauscht: der volle Korb am Mauszeiger");
        g.A.CloseInventory();
        g.Wait(() => g.A.Cursor.IsEmpty && g.Lying(ItemIds.Basket).Count == 1, "er liegt vor den Füßen");
        Assert.True(g.Server.CountForTest(ItemIds.Stick) == 5 && g.Server.LooseBagsForTest() == 1, "mit seinen Stöcken");
        g.Idle(1500);
        Assert.Equal(1, g.Lying(ItemIds.Basket).Count, "ohne freien Taschenplatz bleibt er liegen");
        g.Server.WearBagForTest("Anna", 2, 0);
        g.Wait(() => g.A.Inventory[B0 + 2].Id == ItemIds.Basket && g.A.Inventory.CountOf(ItemIds.Stick) == 5, "mit einem freien Platz nimmt sie ihn auf");
        Assert.Equal(0, g.Server.LooseBagsForTest(), "Nummer frei");
    }

    [Test]
    public static void ABagOnTheCursorSurvivesLeavingAndStopping()
    {
        foreach (bool leaveFirst in new[] { true, false })
        foreach (bool room in new[] { true, false })
        {
            string dir = MechanicsTests.TempDir();
            try
            {
                using (var g = new Game(dir))
                {
                    g.Fresh();
                    g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
                    for (int i = 1; i < 4; i++) if (!room) g.Wear(i, ItemIds.HidePouch);
                    g.Set(0, S(ItemIds.HidePouch));
                    g.Click(0);
                    g.Wait(() => !g.A.Cursor.IsEmpty, "Beutel am Mauszeiger");
                    g.Click(B0);
                    g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "voller Korb am Mauszeiger");
                    if (leaveFirst)
                    {
                        g.A.Dispose();
                        Assert.Eventually(() => g.Server.PositionForTest("Anna") is null, () => { }, "abgemeldet");
                    }
                    g.Server.Stop();
                }
                using (var g = new Game(dir))
                {
                    string how = $"{(leaveFirst ? "abgemeldet" : "Server beendet")}, {(room ? "Platz frei" : "alle Plätze belegt")}";
                    g.Wait(() => g.A.Inventory.Size > First, how + ": Taschen da");
                    if (!room) g.Server.WearBagForTest("Anna", 3, 0); // sie hebt ihn auf
                    g.Wait(() => g.A.Inventory.CountOf(ItemIds.Stick) == 5, how + ": der Inhalt ist noch da");
                    g.Idle();
                    Assert.Equal(5, g.Server.CountForTest(ItemIds.Stick), how + ": und nicht doppelt");
                    Assert.Equal(1, Enumerable.Range(0, g.A.Inventory.Size).Count(i => g.A.Inventory[i].Id == ItemIds.Basket) + g.Lying(ItemIds.Basket).Count, how + ": ein Korb");
                }
            }
            finally { MechanicsTests.Cleanup(dir); }
        }
    }

    // ---------------- Wegwerfen und Liegen ----------------

    [Test]
    public static void AThrownBagKeepsItsContentAndNeverVanishes()
    {
        using var g = new Game(settings: new WorldSettings());
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
        g.Wear(1, ItemIds.Basket, S(ItemIds.Stick, 5));
        for (int i = 2; i < 4; i++) g.Wear(i, ItemIds.HidePouch);
        g.A.SelectSlot(B0);
        g.A.Drop(false);
        g.Wait(() => g.Lying(ItemIds.Basket).Count == 1, "Korb weggeworfen");
        g.A.SelectSlot(B0 + 1);
        g.A.Drop(true);
        g.Wait(() => g.Lying(ItemIds.Basket).Count == 2, "beide liegen, auch mit gleichem Inhalt zu zweit");
        Assert.True(g.A.Inventory.Size == First + 8 && g.A.Inventory.CountOf(ItemIds.Stick) == 0, "ihre Felder sind fort");
        // Die übliche Zeit ist längst um: Leeres verschwindet, Volles nicht
        g.Server.WearBagForTest("Anna", 0, ItemIds.HidePouch);
        g.Server.WearBagForTest("Anna", 1, ItemIds.HidePouch);
        for (int i = 0; i < 10; i++) g.Server.SetSlotForTest("Anna", i, S(BlockIds.Stone, 64));
        g.Server.DropItemForTest(g.Feet.Offset(4, 0, 4).Center, S(ItemIds.Quiver));
        g.Wait(() => g.Lying(ItemIds.Quiver).Count == 1, "ein leerer Köcher liegt auch da");
        g.Server.ChangeRuleForTest("liegezeit", 0);
        g.Wait(() => g.Lying(ItemIds.Quiver).Count == 0, "der leere ist weg");
        Assert.True(g.Lying(ItemIds.Basket).Count == 2 && g.Server.CountForTest(ItemIds.Stick) == 10 && g.Server.LooseBagsForTest() == 2, "die vollen bleiben");
    }

    // ---------------- Abstellen ----------------

    /// <summary>Stellt die gewählte Tasche auf den Boden neben Anna und gibt ihre Stelle zurück.</summary>
    private static BlockPos Stand(Game g, int dx, int dz, ushort bag)
    {
        var at = g.Feet.Offset(dx, 0, dz);
        g.A.UseBlock(at.Offset(0, -1, 0), sneak: true);
        g.Wait(() => Bags.OfBlock(g.Block(at))?.Id == bag, "Tasche steht");
        return at;
    }

    [Test]
    public static void ASetDownBagIsAContainerAndComesBackFull()
    {
        using var g = new Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5), default, S(ItemIds.Charcoal, 2));
        g.Wear(1, ItemIds.OreBag, S(ItemIds.Flint, 9));
        g.A.SelectSlot(B0);
        // Ohne Umschalt und an einer Wand geschieht nichts
        g.A.UseBlock(g.Feet.Offset(1, -1, 0));
        g.Idle();
        Assert.True(g.Block(g.Feet.Offset(1, 0, 0)) == BlockIds.Air && g.A.Inventory[B0].Id == ItemIds.Basket, "ohne Umschalt nicht");
        var at = Stand(g, 1, 0, ItemIds.Basket);
        g.Wait(() => g.A.Inventory[B0].IsEmpty && g.A.Inventory.Size == First + 12 && g.A.Inventory[First] == S(ItemIds.Flint, 9), "der Platz ist frei, die Erztasche rückt nach");
        Assert.Equal(0, g.Server.LooseBagsForTest(), "sie braucht keine Nummer");
        // Öffnen, herausnehmen, hineinlegen
        g.A.SelectSlot(5);
        g.A.UseBlock(at);
        g.Wait(() => g.A.Container is { Kind: ContainerKind.Bag } c && c.Slots.Length == 3 && c.Slots[0] == S(ItemIds.Stick, 5) && c.Slots[2] == S(ItemIds.Charcoal, 2), "offen, mit drei Feldern");
        g.A.ClickSlot(SlotArea.Container, 0, 2);
        g.Wait(() => g.A.Container!.Slots[0].IsEmpty && g.A.Inventory.CountOf(ItemIds.Stick) == 5, "Stöcke heraus");
        // Eine volle Tasche passt nicht hinein, eine leere schon
        g.Click(B0 + 1);
        g.Wait(() => g.A.Cursor.Id == ItemIds.OreBag, "volle Erztasche am Mauszeiger");
        g.A.ClickSlot(SlotArea.Container, 0, 0);
        g.A.ClickSlot(SlotArea.Grid, 0, 0);
        g.A.ClickSlot(SlotArea.OffHand, 0, 0);
        g.Click(3);
        g.Click(3, 1);
        g.A.SpreadSlots(false, [(SlotArea.Grid, 1), (SlotArea.Container, 0), (SlotArea.Inventory, 4)]);
        g.Idle();
        Assert.True(g.A.Cursor.Id == ItemIds.OreBag && g.A.Container!.Slots[0].IsEmpty && g.A.Grid.All(x => x.IsEmpty) && g.A.OffHand.IsEmpty && g.A.Inventory[3].IsEmpty && g.A.Inventory[4].IsEmpty,
            "sie passt in keine Tasche, nicht ins Raster, nicht in die Nebenhand und in kein gewöhnliches Feld");
        g.Click(B0 + 1);
        g.Wait(() => g.A.Cursor.IsEmpty, "zurück im Platz");
        g.Click(B0 + 1, 2);
        g.Idle();
        Assert.True(g.A.Inventory[B0 + 1].Id == ItemIds.OreBag && g.A.Container!.Slots[0].IsEmpty, "Umschalt-Klick auf die volle Tasche tut auch nichts");
        g.A.CloseInventory();
        // Mit leerer Hand und Umschalt wieder aufnehmen
        Assert.True(g.A.Inventory.SelectedStack.IsEmpty, $"leere Hand: {g.A.Inventory.Selected} {g.A.Inventory.SelectedStack}");
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.Block(at) == BlockIds.Air, "aufgenommen");
        g.Wait(() => g.A.Inventory[B0].Id == ItemIds.Basket, "im ersten Platz");
        g.Wait(() => g.Block(at) == BlockIds.Air && g.A.Inventory[B0].Id == ItemIds.Basket && g.A.Inventory[First + 2] == S(ItemIds.Charcoal, 2), "aufgenommen, die Holzkohle ist darin");
        Assert.True(g.Server.CountForTest(ItemIds.Charcoal) == 2 && g.Server.CountForTest(ItemIds.Flint) == 9 && g.Server.LooseBagsForTest() == 0, "nichts doppelt, nichts verloren");
    }

    [Test]
    public static void WithoutAFreeBagSlotOnlyAnEmptyOneIsTakenUp()
    {
        using var g = new Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
        g.A.SelectSlot(B0);
        var full = Stand(g, 2, 0, ItemIds.Basket);
        g.Set(0, S(ItemIds.HidePouch));
        g.A.SelectSlot(0);
        var empty = Stand(g, 2, 2, ItemIds.HidePouch); // eine leere aus der Schnellleiste geht genauso
        g.Wait(() => g.A.Inventory[0].IsEmpty, "aus der Hand");
        for (int i = 0; i < 4; i++) g.Wear(i, ItemIds.Quiver);
        g.Events.Clear();
        g.A.UseBlock(full, sneak: true);
        g.Wait(() => g.Events.OfType<ClientEvent.Chat>().Any(), "Absage");
        Assert.True(Bags.OfBlock(g.Block(full)) is not null && g.Server.ContainerSlotsForTest(full)[0] == S(ItemIds.Stick, 5), "die volle bleibt stehen");
        g.A.UseBlock(empty, sneak: true);
        g.Wait(() => g.Block(empty) == BlockIds.Air && g.A.Inventory[0].Id == ItemIds.HidePouch, "die leere kommt in die Hand");
    }

    [Test]
    public static void ABrokenOrUnsupportedBagFallsAsOnePiece()
    {
        using var g = new Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
        g.Wear(1, ItemIds.HidePouch, S(ItemIds.Flint, 5));
        for (int i = 2; i < 4; i++) g.Wear(i, ItemIds.Quiver);
        g.A.SelectSlot(B0);
        var broken = Stand(g, 3, 0, ItemIds.Basket);
        g.A.SelectSlot(B0 + 1);
        var hanging = Stand(g, 3, 3, ItemIds.HidePouch);
        g.Server.WearBagForTest("Anna", 0, ItemIds.Quiver); // kein Platz frei: Sie sammelt nichts auf
        g.Server.WearBagForTest("Anna", 1, ItemIds.Quiver);
        g.A.RequestBreak(broken);
        g.Wait(() => g.Block(broken) == BlockIds.Air && g.Lying(ItemIds.Basket).Count == 1, "abgebaut liegt sie da");
        g.Server.SetBlocks((hanging.Offset(0, -1, 0), BlockIds.Dirt));
        g.Wait(() => g.Block(hanging.Offset(0, -1, 0)) == BlockIds.Dirt, "Erde darunter");
        g.A.RequestBreak(hanging.Offset(0, -1, 0));
        g.Wait(() => g.Block(hanging) == BlockIds.Air && g.Lying(ItemIds.HidePouch).Count == 1, "ohne Boden fällt sie");
        Assert.True(g.Lying(ItemIds.Stick).Count == 0 && g.Server.CountForTest(ItemIds.Stick) == 5 && g.Server.CountForTest(ItemIds.Flint) == 5 && g.Server.LooseBagsForTest() == 2, "mit allem darin, als ein Stück");
    }

    /// <summary>
    /// Eine stehende Tasche brennt nicht, weder von selbst noch durch die Flamme daneben. Verbrennt der Boden unter ihr, fällt sie als ein Stück, und
    /// liegenden Dingen tut das Feuer nichts.
    /// </summary>
    [Test]
    public static void FireNeverEatsABag()
    {
        using var g = new Game();
        g.Fresh();
        for (int i = 0; i < 4; i++) g.Wear(i, ItemIds.Quiver);
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
        g.A.SelectSlot(B0);
        var at = Stand(g, 3, 0, ItemIds.Basket);
        g.Wear(0, ItemIds.Quiver); // kein Platz frei: Sie sammelt nichts auf
        Assert.True(Bags.All.All(b => !Blazes.Burnable(b.Block)), "keine Tasche ist brennbar");
        g.Server.KindleForTest(at);
        g.Idle();
        Assert.True(Bags.OfBlock(g.Block(at)) is not null && g.Server.ContainerSlotsForTest(at)[0] == S(ItemIds.Stick, 5), "sie fängt kein Feuer");
        // Die Bretter darunter brennen
        var floor = at.Offset(0, -1, 0);
        g.Server.SetBlocks((floor.Offset(0, -1, 0), BlockIds.Stone), (floor.Offset(1, 0, 0), BlockIds.Air), (floor.Offset(-1, 0, 0), BlockIds.Air), (floor.Offset(0, 0, 1), BlockIds.Air), (floor.Offset(0, 0, -1), BlockIds.Air));
        g.Wait(() => g.Block(floor.Offset(1, 0, 0)) == BlockIds.Air, "Bretter frei");
        g.Server.HoldForTest(() =>
        {
            g.Server.KindleForTest(floor);
            for (int i = 0; i < 20 * 600 && g.Server.BlockForTest(floor) == BlockIds.Planks; i++) g.Server.StepForTest();
        });
        g.Wait(() => g.Block(floor) != BlockIds.Planks, "Brett verbrannt");
        g.Wait(() => g.Block(at) == BlockIds.Air && g.Lying(ItemIds.Basket).Count == 1, "die Tasche liegt");
        g.Server.BlazeAtForTest(g.Lying(ItemIds.Basket)[0].Position.ToBlockPos());
        g.Idle(1500);
        Assert.True(g.Lying(ItemIds.Basket).Count == 1 && g.Server.CountForTest(ItemIds.Basket) == 1 && g.Server.CountForTest(ItemIds.Stick) == 5 && g.Server.LooseBagsForTest() == 1, "auch in den Flammen: alles genau einmal");
    }

    [Test]
    public static void MachinesAndStoresLeaveAFullBagAlone()
    {
        using var g = new SleepWorkTests.Game();
        ItemStack[] sticks = [S(ItemIds.Stick, 5)];
        int Sticks() => g.Server.CountForTest(ItemIds.Stick);
        // Trichter über einer Truhe, die volle Tasche liegt auf ihm; daneben zur Probe eine leere
        var hopper = g.P(8, 1, -4);
        g.Build((hopper, BlockIds.Hopper), (hopper.Offset(0, -1, 0), BlockIds.Chest));
        g.Server.DropBagForTest(hopper.Center + new Vec3d(0, 0.8, 0), ItemIds.Basket, sticks);
        g.Server.DropItemForTest(hopper.Center + new Vec3d(0, 0.8, 0), S(ItemIds.HidePouch));
        // Band in eine Truhe, und ein Greifer, der von einer Rolle nimmt
        var b = g.P(3, 5, 4);
        var roller = b.Offset(2, 0, 0);
        g.Build((roller.Offset(0, 0, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)), (b, (ushort)(BlockIds.Conveyor + 1)), (b.Offset(1, 0, 0), (ushort)(BlockIds.Conveyor + 1)),
            (roller, (ushort)(BlockIds.BeltRoller + 1)), (b.Offset(3, 0, 0), BlockIds.Chest));
        var from = g.P(3, 5, -2);
        var grabber = from.Offset(1, 0, 0);
        g.Build((from, BlockIds.Stone), (from.Offset(0, 1, 0), BlockIds.Air), (grabber, (ushort)(BlockIds.Grabber + 1)), (from.Offset(2, 0, 0), BlockIds.Chest),
            (grabber.Offset(0, 1, 0), PowerNet.Gear(3, 4)), (grabber.Offset(0, 1, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)), (from, (ushort)(BlockIds.BeltRoller + 1)));
        g.Wait(() => g.Server.PowerAt(roller).Supply > 0 && g.Server.PowerAt(grabber).Supply > 0, "Kraft da");
        foreach (var at in new[] { b, from })
        {
            g.Server.DropBagForTest(at.Center + new Vec3d(0, 0.6, 0), ItemIds.Basket, sticks);
            g.Server.DropItemForTest(at.Center + new Vec3d(0, 0.6, 0), S(ItemIds.HidePouch));
        }
        BlockPos[] chests = [hopper.Offset(0, -1, 0), b.Offset(3, 0, 0), from.Offset(2, 0, 0)];
        g.Server.HoldForTest(() =>
        {
            for (int i = 0; i < 20 * 90 && chests.Any(c => g.Count(c, ItemIds.HidePouch) == 0); i++) g.Server.StepForTest();
            for (int i = 0; i < 200; i++) g.Server.StepForTest();
        });
        Assert.True(chests.All(c => g.Count(c, ItemIds.HidePouch) == 1), $"die leeren kommen an: {string.Join(" ", chests.Select(c => g.Count(c, ItemIds.HidePouch)))}");
        Assert.True(chests.Append(hopper).All(c => g.Count(c, ItemIds.Basket) == 0), "die vollen nimmt niemand an");
        Assert.True(g.Server.CountForTest(ItemIds.Basket) == 3 && Sticks() == 15 && g.Server.LooseBagsForTest() == 3, $"und sie sind noch da: {g.Server.CountForTest(ItemIds.Basket)} Taschen, {Sticks()} Stöcke");
        // Das Umsetzen von Block zu Block hat keine Nummer verwechselt
        Assert.True(g.Server.LooseInsideForTest().All(x => x[0] == S(ItemIds.Stick, 5)), "jede mit ihren fünf");
    }

    [Test]
    public static void TheStoreTakesNoFullBag()
    {
        using var g = new Game();
        g.Fresh();
        var board = g.Feet.Offset(0, 1, 2);
        var chest = board.Offset(1, 0, 0);
        g.Server.SetBlocks((board, BlockIds.Terminal1), (chest, BlockIds.Chest));
        g.Wait(() => g.Block(chest) == BlockIds.Chest && g.Block(board) == BlockIds.Terminal1, "Lager steht");
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
        g.Wear(1, ItemIds.OreBag, S(ItemIds.Flint, 7));
        g.Set(0, S(ItemIds.HidePouch));
        g.A.SelectSlot(5);
        g.A.UseBlock(board);
        g.Wait(() => g.A.Terminal is not null, "Lagerbrett offen");
        g.Click(B0, 2);
        g.Click(B0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "am Mauszeiger; Umschalt-Klick tat nichts");
        g.A.TerminalClick(0, 0, 0);
        g.A.TerminalClick(0, 0, 1);
        g.Click(0, 2); // die leere geht ins Lager
        g.Wait(() => g.Server.ContainerSlotsForTest(chest).Any(s => s.Id == ItemIds.HidePouch), "leerer Beutel eingelagert");
        Assert.True(g.A.Cursor.Id == ItemIds.Basket && g.Server.ContainerSlotsForTest(chest).All(s => s.Id != ItemIds.Basket), "die volle bleibt am Mauszeiger");
        g.Click(B0);
        g.Wait(() => g.A.Cursor.IsEmpty, "zurück");
        // „Alles einlagern“ nimmt, was in den Taschen ist, nicht die Taschen
        g.A.TerminalStoreAll();
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Stick) == 0 && g.A.Inventory.CountOf(ItemIds.Flint) == 0, "Inhalt eingelagert");
        Assert.True(g.A.Inventory[B0] == S(ItemIds.Basket) && g.A.Inventory[B0 + 1] == S(ItemIds.OreBag) && g.Everywhere(ItemIds.Stick, chest) == 5 && g.Everywhere(ItemIds.Flint, chest) == 7, "die Taschen bleiben, nichts fehlt");
    }

    [Test]
    public static void TwoPlayersAtOneBagGetItOnce()
    {
        using var g = new Game();
        g.B = g.Join("Ben");
        g.Wait(() => g.B.World.HasChunk(g.Feet.Chunk) && g.Server.PositionForTest("Ben") is not null, "Ben ist da");
        for (int round = 0; round < 4; round++)
        {
            g.Server.ClearInventoryForTest("Ben");
            g.Fresh();
            g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5), S(ItemIds.Charcoal, 1));
            g.A.SelectSlot(B0);
            var at = Stand(g, 1, 1, ItemIds.Basket);
            g.Wait(() => Bags.OfBlock(g.B.World.GetBlock(at)) is not null, "Ben sieht sie");
            g.A.SelectSlot(0);
            g.B.SelectSlot(0);
            // Ben hat sie offen, während Anna sie aufnimmt; seine Klicks danach treffen nichts mehr
            g.B.UseBlock(at);
            g.Wait(() => g.B.Container is not null, "Ben hat sie offen");
            if (round % 2 == 0) g.B.UseBlock(at, sneak: true);
            g.A.UseBlock(at, sneak: true);
            g.B.ClickSlot(SlotArea.Container, 0, 2);
            g.B.ClickSlot(SlotArea.Container, 1, 0);
            g.B.UseBlock(at, sneak: true);
            g.Wait(() => g.Block(at) == BlockIds.Air && g.B.Container is null, "sie ist weg und Bens Fenster zu");
            g.Idle();
            Assert.True(g.Server.CountForTest(ItemIds.Stick) == 5 && g.Server.CountForTest(ItemIds.Charcoal) == 1 && g.Server.CountForTest(ItemIds.Basket) == 1, $"Runde {round}: alles genau einmal");
        }
    }

    /// <summary>An der Figur sieht man die Taschen in den Plätzen: sofort, für den, der später kommt, und nach dem Tod keine mehr.</summary>
    [Test]
    public static void OthersSeeTheBagsOnTheBody()
    {
        using var g = new Game();
        g.Fresh();
        g.Wear(1, ItemIds.Backpack, S(ItemIds.Stick, 3));
        ushort[] seen = [];
        int told = 0;
        using var ben = g.Join("Ben");
        void Wait(Func<bool> done, string what) => Assert.Eventually(done, () =>
        {
            g.Pump();
            ben.Poll(e =>
            {
                if (e is ClientEvent.PlayerBags b && b.Id == g.A.PlayerId) (seen, told) = (b.Bags, told + 1);
            });
        }, what, 15000);
        Wait(() => seen.SequenceEqual(new ushort[] { 0, ItemIds.Backpack, 0, 0 }), "wer später kommt, sieht den Rucksack");
        g.Server.WearBagForTest("Anna", 3, ItemIds.Quiver);
        Wait(() => seen.SequenceEqual(new ushort[] { 0, ItemIds.Backpack, 0, ItemIds.Quiver }), "der Köcher kommt dazu");
        // Was in den Taschen geschieht, geht niemanden etwas an
        int before = told;
        g.Server.SetSlotForTest("Anna", First, S(ItemIds.Flint, 9));
        Wait(() => g.A.Inventory[First].Id == ItemIds.Flint, "etwas anderes im Rucksack");
        long end = Environment.TickCount64 + 300;
        Wait(() => Environment.TickCount64 > end, "Zeit");
        Assert.Equal(before, told, "Meldungen über die Taschen");
        g.Server.HurtPlayerForTest("Anna", 1000);
        Wait(() => seen.All(b => b == 0), "nach dem Tod liegen sie am Boden");
    }

    // ---------------- Aufsammeln ----------------

    [Test]
    public static void PickingUpSortsAndStopsWhenFull()
    {
        using var g = new Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket);
        g.Wear(1, ItemIds.OreBag);
        g.Wear(2, ItemIds.Quiver);
        void Drop(ItemStack s) => g.Server.DropItemForTest(g.A.StartPosition, s);
        Drop(S(ItemIds.StoneChunk, 9));
        Drop(S(ItemIds.FlintArrow, 4));
        Drop(S(ItemIds.Charcoal, 1));
        g.Wait(() => g.A.Inventory[First + 3].Id == ItemIds.StoneChunk && g.A.Inventory[First + 15].Id == ItemIds.FlintArrow && g.A.Inventory[0].Id == ItemIds.Charcoal, "jedes an seinem Ort");
        // Alles voll außer der Erztasche: Holz bleibt liegen, Stein kommt noch hinein
        foreach (int i in Enumerable.Range(0, 10).Concat(Enumerable.Range(First, 3))) g.Server.SetSlotForTest("Anna", i, S(BlockIds.Planks, 64));
        g.Wait(() => g.A.Inventory.CountOf(BlockIds.Planks) == 13 * 64, "voll");
        Drop(S(ItemIds.Stick, 6));
        Drop(S(ItemIds.Flint, 6));
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Flint) == 6, "Feuerstein in die Erztasche");
        g.Idle(800);
        Assert.True(g.A.Inventory.CountOf(ItemIds.Stick) == 0 && g.Server.CountForTest(ItemIds.Stick) == 6, "die Stöcke liegen noch, alle sechs");
    }

    // ---------------- Tod ----------------

    [Test]
    public static void DeathDropsWholeBags()
    {
        using var g = new Game();
        foreach (var penalty in Enum.GetValues<DeathPenalty>())
        {
            g.Server.ChangeRuleForTest("tod", (int)penalty);
            g.Wait(() => g.A.Rules.DeathPenalty == penalty, "Regel");
            g.Fresh();
            g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
            g.Wear(1, ItemIds.HidePouch);
            g.Wear(2, ItemIds.Basket, S(ItemIds.Flint, 3));
            g.Set(1, S(ItemIds.Charcoal, 2));
            // Eine volle hängt gerade am Mauszeiger
            g.Click(B0 + 2);
            g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "am Mauszeiger");
            g.Server.HurtPlayerForTest("Anna", 1000);
            g.Wait(() => g.A.IsDead, "tot");
            bool all = penalty == DeathPenalty.KeepAll, bar = all || penalty == DeathPenalty.KeepHotbar;
            g.Wait(() => g.A.Cursor.IsEmpty && g.Lying(ItemIds.Basket).Count == (all ? 0 : 2) && g.Lying(ItemIds.HidePouch).Count == (all ? 0 : 1), $"{penalty}: Taschen am Boden oder am Mann");
            Assert.Equal(all ? 0 : 2, g.Server.LooseBagsForTest(), $"{penalty}: Nummern");
            Assert.True(g.A.Inventory[1].IsEmpty != bar && g.Lying(ItemIds.Stick).Count + g.Lying(ItemIds.Flint).Count == 0, $"{penalty}: Schnellleiste; der Inhalt steckt in den Taschen");
            Assert.True(g.Server.CountForTest(ItemIds.Stick) == 5 && g.Server.CountForTest(ItemIds.Flint) == 3 && g.Server.CountForTest(ItemIds.Charcoal) == 2 && g.Server.CountForTest(ItemIds.Basket) == 2, $"{penalty}: alles genau einmal");
            if (all) Assert.True(g.A.Inventory.CountOf(ItemIds.Flint) == 3 && g.A.Inventory.CountOf(ItemIds.Stick) == 5, "nichts verlieren: auch die vom Mauszeiger steckt wieder");
            g.A.Respawn();
            g.Wait(() => !g.A.IsDead, "lebt wieder");
            if (all) continue;
            // Wer hingeht, bekommt die Taschen mit allem zurück
            g.Wait(() => g.A.Inventory.CountOf(ItemIds.Stick) == 5 && g.A.Inventory.CountOf(ItemIds.Flint) == 3 && g.Lying(ItemIds.HidePouch).Count == 0, $"{penalty}: wieder aufgesammelt");
        }
    }

    [Test]
    public static void DeathThenRestartKeepsEveryBag()
    {
        foreach (var penalty in new[] { DeathPenalty.DropAll, DeathPenalty.KeepHotbar, DeathPenalty.KeepAll })
        {
            string dir = MechanicsTests.TempDir();
            try
            {
                using (var g = new Game(dir))
                {
                    g.Server.ChangeRuleForTest("tod", (int)penalty);
                    g.Fresh();
                    g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
                    g.Wear(1, ItemIds.Basket, S(ItemIds.Flint, 3));
                    g.Click(B0 + 1);
                    g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "am Mauszeiger");
                    g.Server.HurtPlayerForTest("Anna", 1000);
                    g.Wait(() => g.A.IsDead, "tot");
                    g.Server.Stop(); // sie ist noch tot, die Taschen liegen
                }
                using (var g = new Game(dir))
                {
                    g.Idle(800);
                    if (g.A.IsDead) g.A.Respawn();
                    g.Wait(() => g.A.Inventory.CountOf(ItemIds.Stick) == 5 && g.A.Inventory.CountOf(ItemIds.Flint) == 3, $"{penalty}: beide wieder da");
                    g.Idle();
                    Assert.True(g.Server.CountForTest(ItemIds.Stick) == 5 && g.Server.CountForTest(ItemIds.Flint) == 3 && g.Server.CountForTest(ItemIds.Basket) == 2 && g.Server.LooseBagsForTest() == 0, $"{penalty}: genau einmal");
                }
            }
            finally { MechanicsTests.Cleanup(dir); }
        }
    }

    // ---------------- Speichern ----------------

    [Test]
    public static void EverythingIsSavedWhereItIs()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            using (var g = new Game(dir))
            {
                g.Fresh();
                g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
                g.Wear(1, ItemIds.OreBag, default, S(ItemIds.Flint, 3));
                g.Wear(2, ItemIds.HidePouch, S(ItemIds.Charcoal, 2), default, default, S(ItemIds.Coal, 1));
                g.Wear(3, ItemIds.PackFrame, S(BlockIds.Planks, 11));
                g.A.SelectSlot(B0 + 2);
                at = Stand(g, 3, 3, ItemIds.HidePouch);
                g.Wear(2, ItemIds.Quiver);
                g.Server.DropBagForTest(g.Feet.Offset(-5, 0, -5).Center, ItemIds.HerbBag, S(ItemIds.WheatSeeds, 8));
                g.Wait(() => g.Lying(ItemIds.HerbBag).Count == 1, "liegt da");
                g.A.SelectSlot(B0 + 1);
                g.Idle();
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => g.A.Inventory.Size == First + 3 + 12 + 10 + 10, "vier Taschen");
                Assert.True(g.A.Inventory[First] == S(ItemIds.Stick, 5) && g.A.Inventory[First + 4] == S(ItemIds.Flint, 3) && g.A.Inventory[First + 25] == S(BlockIds.Planks, 11), "jedes in seinem Feld");
                Assert.Equal(B0 + 1, g.A.Inventory.Selected, "der gewählte Taschenplatz");
                g.Wait(() => Bags.OfBlock(g.Block(at))?.Id == ItemIds.HidePouch, "die Tasche steht noch");
                var standing = g.Server.ContainerSlotsForTest(at);
                Assert.True(standing.Length == 4 && standing[0] == S(ItemIds.Charcoal, 2) && standing[3] == S(ItemIds.Coal), "die stehende");
                g.Wait(() => g.Lying(ItemIds.HerbBag).Count == 1, "die liegende");
                Assert.True(g.Server.CountForTest(ItemIds.WheatSeeds) == 8 && g.Server.LooseBagsForTest() == 1, "mit ihrem Inhalt");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    /// <summary>Der Rechner stürzt ab: Es zählt nur, was auf der Platte steht. Der Server läuft weiter, geladen wird eine Kopie seines Ordners.</summary>
    [Test]
    public static void ACrashNeitherDoublesNorLosesABag()
    {
        string dir = MechanicsTests.TempDir(), copy = MechanicsTests.TempDir();
        try
        {
            using var g = new Game(dir);
            g.B = g.Join("Ben");
            g.Wait(() => g.Server.PositionForTest("Ben") is not null, "Ben ist da");
            void Crash(string when, Action<Game> check)
            {
                MechanicsTests.Cleanup(copy);
                // zwischen zwei Takten: Geschrieben wird nur im Takt, halbe Dateien (*.tmp) gibt es dann keine
                g.Server.HoldForTest(() =>
                {
                    foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    {
                        string to = Path.Combine(copy, Path.GetRelativePath(dir, file));
                        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                        using var from = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var into = File.Create(to);
                        from.CopyTo(into);
                    }
                });
                using var after = new Game(copy);
                after.Wait(() => after.A.Inventory.Size >= First, when);
                after.Idle(1500);
                check(after);
            }

            g.Fresh();
            g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
            g.Click(B0);
            g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "am Mauszeiger");
            g.Server.SaveForTest();
            Crash("gespeichert mit der Tasche am Mauszeiger", x => Assert.Equal(5, x.Server.CountForTest(ItemIds.Stick), "sie ist da, einmal"));

            // Anna wirft sie weg, Ben hebt sie auf und geht: Beim Abmelden steht alles auf der Platte, nicht nur Ben
            g.Click(B0);
            g.Wait(() => g.A.Cursor.IsEmpty, "wieder im Platz");
            for (int i = 1; i < 4; i++) g.Wear(i, ItemIds.Quiver);
            g.Server.SaveForTest();
            var at = g.Feet.Offset(1, 0, 0);
            g.A.SelectSlot(B0);
            Stand(g, 1, 0, ItemIds.Basket);
            g.B.SelectSlot(0);
            g.B.UseBlock(at, sneak: true);
            g.Wait(() => g.B.Inventory[B0].Id == ItemIds.Basket, "Ben hat sie");
            g.B.Drop(true);
            g.B.ClickSlot(SlotArea.Inventory, B0, 0);
            g.Wait(() => g.B.Cursor.Id == ItemIds.Basket, "am Mauszeiger");
            g.B.Dispose();
            g.B = null;
            Assert.Eventually(() => g.Server.PositionForTest("Ben") is null, g.Pump, "Ben ist abgemeldet");
            Crash("nach dem Abmelden", x =>
            {
                Assert.Equal(0, x.Server.CountForTest(ItemIds.Stick), "Anna und die Welt haben sie nicht mehr");
                x.B = x.Join("Ben");
                x.Wait(() => x.B.Inventory.CountOf(ItemIds.Stick) == 5, "Ben hat sie");
                Assert.Equal(5, x.Server.CountForTest(ItemIds.Stick), "genau einmal");
            });
        }
        finally
        {
            MechanicsTests.Cleanup(dir);
            MechanicsTests.Cleanup(copy);
        }
    }

    [Test]
    public static void AnOldSaveLosesNothing()
    {
        // Ein Stand von früher: neun Felder Schnellleiste, 27 Rucksack
        var old = new PlayerData { X = 0, Y = 80, Z = 0, Selected = 3, Health = 15, Slots = [.. Enumerable.Range(0, 36).Select(i => new PlayerData.SlotData { Slot = i, Id = ItemRegistry.All.Where(d => !d.IsBlock && d.MaxStack == 64 && ItemRegistry.Upgrade(S(d.Id)) == S(d.Id)).ElementAt(i).Id, Count = i + 1 })] };
        var inv = new Inventory();
        var rest = old.ApplyTo(inv, new Vitals(new WorldSettings()));
        Assert.True(Enumerable.Range(0, 9).All(i => inv[i].Count == i + 1), "die Schnellleiste bleibt, wie sie war: " + string.Join(" ", inv.Snapshot()));
        Assert.True(inv[9].Count == 10 && Enumerable.Range(B0, 4).All(i => inv[i].IsEmpty) && inv.Selected == 3, "eines rückt in das zehnte Feld");
        Assert.Equal(26, rest.Count, "der Rest fällt vor die Füße");
        Assert.Equal(Enumerable.Range(1, 36).Sum(), Enumerable.Range(0, 10).Sum(i => inv[i].Count) + rest.Sum(s => s.Count), "kein Stück fehlt");
        // Und neu gespeichert kommt es genauso wieder
        inv.SwapBag(B0 + 2, S(ItemIds.Basket));
        inv.SetSlot(First + 1, S(ItemIds.Charcoal, 3));
        var back = new Inventory();
        Assert.Equal(0, PlayerData.From(new Vec3d(0, 0, 0), 0, 0, inv, new Vitals(new WorldSettings())).ApplyTo(back, new Vitals(new WorldSettings())).Count, "alles passt");
        Assert.True(back.Snapshot().SequenceEqual(inv.Snapshot()), "dasselbe Inventar");
    }

    [Test]
    public static void WhatNoLongerFitsLiesAtTheFeet()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var g = new Game(dir))
            {
                g.Fresh();
                g.Set(0, S(ItemIds.Stick, 5));
            }
            // Die Datei wird wieder zu einer von früher: ohne Kennzeichen, mit Stapeln im alten Rucksack
            string file = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Single(f => Path.GetFileName(f).Contains("anna", StringComparison.OrdinalIgnoreCase));
            var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;
            node["Layout"] = 0;
            var slots = node["Slots"]!.AsArray();
            for (int i = 1; i < 9; i++) slots.Add(System.Text.Json.JsonSerializer.SerializeToNode(new PlayerData.SlotData { Slot = i, Id = BlockIds.Planks, Count = 64 }));
            for (int i = 9; i < 36; i++) slots.Add(System.Text.Json.JsonSerializer.SerializeToNode(new PlayerData.SlotData { Slot = i, Id = ItemIds.Flint, Count = 64 }));
            File.WriteAllText(file, node.ToJsonString());
            using (var g = new Game(dir))
            {
                g.Wait(() => g.A.Inventory[0] == S(ItemIds.Stick, 5) && g.Lying(ItemIds.Flint).Count > 0, "die Schnellleiste und der Rest vor den Füßen");
                Assert.True(g.Server.CountForTest(ItemIds.Flint) == 27 * 64 && g.Server.CountForTest(BlockIds.Planks) == 8 * 64, "kein Stück fehlt");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    // ---------------- Zeit ----------------

    [Test]
    public static void BagsChangeNothingForFoodAndIce() // Vintage Story: eine Tasche gibt nur Platz
    {
        using var g = new Game();
        g.Fresh();
        g.Server.AirTemperatureForTest = 20;
        g.Idle(2500); // die Uhr des Verderbens hat gestellt
        var bread = S(ItemIds.Bread);
        var ice = S(ItemIds.IceLump, 8);
        var wrapped = Wrapping.Wrap(bread, S(ItemIds.WaxCloth));
        g.Set(0, bread);
        g.Wear(0, ItemIds.LinenBag, bread);
        g.Wear(1, ItemIds.HidePouch, default, ice);
        g.Wear(2, ItemIds.PackFrame, bread, ice);
        var at = g.Feet.Offset(4, 0, 4);
        g.Server.DropBagForTest(at.Center, ItemIds.LinenBag, bread, wrapped);
        g.Set(1, wrapped);
        g.Set(First + 1, wrapped);
        var standing = g.Feet.Offset(-4, 0, 4);
        g.Server.SetBlocks((standing, Bags.Of(ItemIds.LinenBag)!.Block));
        g.Wait(() => Bags.OfBlock(g.Block(standing)) is not null, "sie steht");
        g.Server.PutInContainerForTest(standing, 0, bread);
        g.Server.PutInContainerForTest(standing, 1, wrapped);
        g.Idle(2500); // jedes Brot hat seinen Verfallszeitpunkt
        g.Server.PassDaysForTest(10.0 / 24);
        g.Idle(2500);
        g.Set(9, S(ItemIds.Stick)); // schickt das ganze Inventar neu
        int Left(int slot) => g.A.Inventory[slot].Data; // Verfallszeitpunkt
        Assert.True(System.Math.Abs(Left(First) - Left(0)) < 5, $"in der Leinentasche wie in der Hand: {Left(0)}, {Left(First)}");
        Assert.True(System.Math.Abs(Left(First + 9) - Left(0)) < 5, "im Tragegestell wie in der Hand");
        double held = Melting.Left(g.A.Inventory[First + 10]), cool = Melting.Left(g.A.Inventory[First + 6]);
        Assert.True(held < 8 && System.Math.Abs(held - cool) < 0.3, $"im Fellbeutel schmilzt Eis wie überall: {held:0.0} und {cool:0.0} von 8");
        var lying = g.Server.LooseInsideForTest().Single();
        Assert.True(System.Math.Abs(lying[0].Data - Left(First)) < 5, "auch in einer liegenden");
        // Das Wachstuch spart 15 %: 90 von 600 Minuten, in der Tasche wie außerhalb
        var stood = g.Server.ContainerSlotsForTest(standing);
        double rate = Farming.PerishRate(20);
        Assert.True(System.Math.Abs(Left(1) - Left(0) - 90) < 40 && System.Math.Abs(Left(First + 1) - Left(First) - 90) < 40, $"im Wachstuch: {Left(1) - Left(0)}, {Left(First + 1) - Left(First)}");
        Assert.True(System.Math.Abs(lying[1].Data - lying[0].Data - 90) < 40, $"auch liegend: {lying[1].Data - lying[0].Data}");
        Assert.True(System.Math.Abs(stood[0].Data - Left(0) - 600 * (1 - rate)) < 60 && System.Math.Abs(stood[1].Data - stood[0].Data - 90 * rate) < 40,
            $"stehend zählt die Temperatur dazu: {stood[0].Data - Left(0)}, {stood[1].Data - stood[0].Data}");
    }

    [Test]
    public static void GlowingMetalInAPackNeedsTongs()
    {
        using var g = new Game();
        g.Fresh();
        ushort iron = Metals.Ingot(Metal.Iron);
        ItemStack Hot(double t) => Heat.With(S(iron), t);
        g.Server.SetOffHandForTest("Anna", S(ItemIds.SteelTongs));
        g.Wait(() => g.A.OffHand.Id == ItemIds.SteelTongs, "Zange in der Nebenhand");
        g.Wear(0, ItemIds.PackFrame);
        g.Server.PlaceForTest("Anna", (0, Hot(1100)), (First, Hot(1100)));
        g.Idle(6000);
        double open = Heat.Of(g.A.Inventory[0]), packed = Heat.Of(g.A.Inventory[First]);
        Assert.True(open < 1080 && System.Math.Abs(packed - open) < 5, $"im Tragegestell kühlt es wie in der Hand: {open:0} und {packed:0}");
        // Ganze Tasche heraus und wieder hinein: nichts geht verloren
        g.Click(B0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.PackFrame, "am Mauszeiger");
        g.Click(B0);
        g.Wait(() => g.A.Cursor.IsEmpty && g.A.Inventory[First].Id == iron, "steckt wieder");
        // Ohne Zange fällt das Heiße aus der Tasche, die Tasche bleibt
        g.Server.SetOffHandForTest("Anna", ItemStack.Empty);
        g.Wait(() => g.Lying(iron).Count > 0 && g.A.Inventory[0].IsEmpty && g.A.Inventory[First].IsEmpty, "beides liegt am Boden"); // gleich heiße Barren, die nah beieinander landen, werden ein Stapel
        Assert.True(g.A.Inventory[B0].Id == ItemIds.PackFrame && g.A.Inventory[First].IsEmpty && g.Server.CountForTest(iron) == 2, "das Gestell bleibt, zwei Barren");
    }

    [Test]
    public static void OldNumbersBecomeFree()
    {
        using var g = new Game();
        g.Fresh();
        for (int i = 0; i < 5; i++)
        {
            g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5));
            g.Click(B0);
            g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "am Mauszeiger");
            Assert.Equal(1, g.Server.LooseBagsForTest(), "eine Nummer");
            g.Click(B0);
            g.Wait(() => g.A.Cursor.IsEmpty && g.A.Inventory[B0].Id == ItemIds.Basket && g.A.Inventory[First] == S(ItemIds.Stick, 5), "wieder im Platz, mit Inhalt");
            Assert.Equal(0, g.Server.LooseBagsForTest(), "im Platz braucht sie keine");
            g.Click(B0);
            g.Wait(() => g.A.Cursor.Id == ItemIds.Basket, "noch einmal am Mauszeiger");
            Assert.Equal(1, g.Server.LooseBagsForTest(), "wieder eine");
            g.Fresh(); // die Tasche verschwindet, statt zurückzukommen
            Assert.Equal(0, g.Server.LooseBagsForTest(), "mit der Tasche ist auch die Nummer weg");
        }
    }
}
