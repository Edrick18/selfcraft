using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Net;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Bauen und Deko: Bücherregal und Schriftrollenregal, Satteldecken, Schmuck.</summary>
public static class DecoShelfTests
{
    private const int Types = 5; // vier Bücherregale, dahinter das Schriftrollenregal

    private static IEnumerable<ushort> All => Enumerable.Range(0, Types * 4).Select(i => (ushort)(DecoShelf.BookShelf0 + i));

    /// <summary>Wohin der Blick zeigt, wenn er im Bauplan auf (x, y) der Vorderseite liegt, in der Welt.</summary>
    private static PlaceSpot Spot(ushort block, float x, float y)
    {
        float px = x, pz = (DecoShelf.IsRack(block) ? DecoShelf.RackDepth : DecoShelf.BookDepth) - 0.5f;
        for (int i = 0; i < DecoShelf.FacingOf(block); i++) (px, pz) = (16 - pz, px);
        static byte P(float v) => (byte)System.Math.Clamp((int)v, 0, 15);
        return new PlaceSpot(P(px), P(y), P(pz));
    }

    private static PlaceSpot On(ushort block, int slot)
    {
        var (x, y) = DecoShelf.Middle(block, slot);
        return Spot(block, x, y);
    }

    [Test]
    public static void ShelvesAreWoodAndTurnWithTheirFacing()
    {
        foreach (ushort id in All)
        {
            var d = BlockRegistry.Get(id);
            Assert.True(d.Solid && d.Interactable && d.Material == BlockMaterial.Wood && !d.NeedsTool && !d.Opaque, $"{d.Name} ({id}): Holz, fest, durchsichtig");
            Assert.True(Blazes.Burnable(id), $"{d.Name}: Holz brennt");
            Assert.Equal(DecoShelf.BaseOf(id), d.Drop, "kommt als Grundform zurück");
            Assert.Equal(DecoShelf.IsRack(id) ? ContainerKind.ScrollRack : ContainerKind.BookShelf, ContainerRules.KindOf(id), "Behälter");
            Assert.True(Facings.Has(id) && Facings.Base(id) == DecoShelf.BaseOf(id) && Facings.Of(id) == DecoShelf.FacingOf(id), "Richtung");
            Assert.True(Bodies.Is(id) && Bodies.Boxes(null!, default, id)[0] == DecoShelf.Box(id), "halbtief für Körper und Blick");
        }
        Assert.Equal(DecoShelf.BookPlaces, ContainerRules.SlotCount(ContainerKind.BookShelf), "Plätze im Bücherregal");
        Assert.Equal(DecoShelf.RackPlaces, ContainerRules.SlotCount(ContainerKind.ScrollRack), "Fächer im Gitter");
        // Vintage Story: eine oder zwei Reihen zu sieben, die Mittelwand nimmt je Reihe einen Platz weg
        foreach (var (type, room) in new[] { (0, 7), (1, 6), (2, 14), (3, 12) }) Assert.Equal(room, DecoShelf.Room(DecoShelf.BookShelf(type)), $"Bauart {type}");
        Assert.Equal(12, DecoShelf.Room(DecoShelf.ScrollRack0), "zwölf Fächer");
    }

    [Test]
    public static void RecipesAreThereAndDistinct()
    {
        var made = Recipes.All.Where(r => r.Id is >= 14150 and <= 14154).OrderBy(r => r.Id).ToArray();
        Assert.Equal(5, made.Length, "fünf Rezepte");
        Assert.True(made.Select(r => r.Output.Id).SequenceEqual([.. Enumerable.Range(0, 4).Select(DecoShelf.BookShelf), DecoShelf.ScrollRack0]), "je ein Stück");
        Assert.True(made.Select(r => r.Shape).Distinct().Count() == 5, "jede Form anders");
        Assert.Equal(8, made[0].Inputs.Length, "Ring aus acht Brettern");
        Assert.True(made[4].Inputs.Count(i => i == Recipes.AnyNails) == 1 && made[4].Inputs.Count(i => i == Recipes.AnyBoard) == 5, "fünf Bretter, ein Bund Nägel");
    }

    [Test]
    public static void AimingPicksThePlaceUnderTheCrosshair()
    {
        foreach (ushort id in All)
        for (int slot = 0; slot < (DecoShelf.IsRack(id) ? DecoShelf.RackPlaces : DecoShelf.BookPlaces); slot++)
        {
            if (!DecoShelf.Enabled(id, slot)) continue;
            Assert.Equal(slot, DecoShelf.Nearest(id, On(id, slot), _ => true), $"{BlockRegistry.Get(id).Name}, Richtung {DecoShelf.FacingOf(id)}, Platz {slot}");
        }
        // ist er belegt, gilt der nächste
        ushort plain = DecoShelf.BookShelf0;
        Assert.Equal(1, DecoShelf.Nearest(plain, On(plain, 0), i => i != 0), "der Nachbar");
        Assert.Equal(-1, DecoShelf.Nearest(plain, On(plain, 0), _ => false), "keiner frei");
    }

    [Test]
    public static void ShapesAndContentsStayInTheBlock()
    {
        foreach (ushort id in All)
        {
            var box = DecoShelf.Box(id);
            foreach (var p in Models.Block(id)!.Where(p => p.RotX == 0 && p.RotY == 0 && p.RotZ == 0))
                Assert.True(p.X0 >= box.X0 - 0.01f && p.X1 <= box.X1 + 0.01f && p.Z0 >= box.Z0 - 0.01f && p.Z1 <= box.Z1 + 0.01f && p.Y0 >= -0.01f && p.Y1 <= 16.01f,
                    $"{BlockRegistry.Get(id).Name} ({DecoShelf.FacingOf(id)}): Teil {p.X0:0.##},{p.Y0:0.##},{p.Z0:0.##}–{p.X1:0.##},{p.Y1:0.##},{p.Z1:0.##}");

            int places = DecoShelf.IsRack(id) ? DecoShelf.RackPlaces : DecoShelf.BookPlaces;
            ushort item = DecoShelf.IsRack(id) ? WritingIds.Parchment : WritingIds.Book;
            var full = Enumerable.Range(0, places).Select(i => DecoShelf.Enabled(id, i) ? new ItemStack(item, 1) : ItemStack.Empty).ToArray();
            var shown = Models.Shown(id, full);
            Assert.True(shown.Count >= DecoShelf.Room(id) * 4, "je Ding mehrere Teile");
            foreach (var p in shown)
                Assert.True(p.X0 >= -2 && p.X1 <= 18 && p.Z0 >= -2 && p.Z1 <= 18 && p.Y0 >= -0.6f && p.Y1 <= 16.6f, "der Inhalt bleibt im Block");
            Assert.Equal(0, Models.Shown(id, [.. Enumerable.Repeat(ItemStack.Empty, places)]).Count, "leer zeigt nichts");
        }
    }

    [Test]
    public static void ScrollsShowTheirWinding()
    {
        // die Stirnplättchen liegen vor der Rolle; zu dicht davor rückt das Trennen gegen Flimmern sie dahinter
        foreach (ushort id in All.Where(DecoShelf.IsRack))
        {
            var one = Enumerable.Range(0, DecoShelf.RackPlaces).Select(i => i == 0 ? new ItemStack(WritingIds.Parchment, 1) : ItemStack.Empty).ToArray();
            var shown = Models.Shown(id, one);
            float Front(ModelBox p) => DecoShelf.FacingOf(id) switch { 0 => p.Z1, 1 => -p.X0, 2 => -p.Z0, _ => p.X1 };
            var caps = shown.Where(p => p.Hide != 0).ToList();
            Assert.Equal(2, caps.Count, "zwei Stirnplättchen");
            Assert.True(caps.All(c => Front(c) > shown.Where(p => p.Hide == 0).Max(Front) + 0.05f), $"Richtung {DecoShelf.FacingOf(id)}: Wickelung vorn");
        }
    }

    [Test]
    public static void OnlyBooksAndScrollsFit()
    {
        foreach (ushort book in WritingIds.Books)
        {
            Assert.True(DecoShelf.Fits(ContainerKind.BookShelf, book), "Bücher ins Bücherregal");
            Assert.True(!DecoShelf.Fits(ContainerKind.ScrollRack, book), "nicht ins Gitter");
        }
        foreach (ushort scroll in new[] { WritingIds.Parchment, ExploreIds.TreasureMap, ExploreIds.GliderPlan })
            Assert.True(DecoShelf.Fits(ContainerKind.ScrollRack, scroll) && !DecoShelf.Fits(ContainerKind.BookShelf, scroll), "Rollen ins Gitter");
        Assert.True(!DecoShelf.Fits(ContainerKind.BookShelf, ItemIds.Stick), "sonst nichts");
    }

    [Test]
    public static void BooksGoInAndOutAndFallWithTheShelf()
    {
        using var rig = new Rig();
        var at = rig.At(2);
        ushort id = (ushort)(DecoShelf.BookShelf(2) + 1); // Vorderseite nach Westen, zu Anna
        rig.Build((at, id));
        ItemStack Slot(int i) => rig.Server.ContainerSlotsForTest(at)[i];
        ushort red = WritingIds.BookOf(Dye.Red);

        rig.Hold(red, 3);
        rig.Client.UseBlock(at, false, On(id, 2));
        Assert.Eventually(() => Slot(2).Id == red && Slot(2).Count == 1 && rig.Client.Inventory[0].Count == 2, rig.Pump, "ein Buch am angezielten Platz");
        rig.Client.UseBlock(at, false, On(id, 2));
        Assert.Eventually(() => rig.Server.ContainerSlotsForTest(at).Count(s => !s.IsEmpty) == 2 && !Slot(1).IsEmpty | !Slot(3).IsEmpty, rig.Pump, "ist er belegt, gleich daneben");
        rig.Client.UseBlock(at, false, On(id, 10));
        Assert.Eventually(() => Slot(10).Id == red && rig.Client.Inventory[0].IsEmpty, rig.Pump, "auch oben");
        Assert.Eventually(() => rig.Client.Displays.TryGetValue(at, out var shown) && shown.Count(s => !s.IsEmpty) == 3, rig.Pump, "alle sehen sie");

        rig.Client.UseBlock(at, false, On(id, 10)); // leere Hand nimmt genau das
        Assert.Eventually(() => Slot(10).IsEmpty && rig.Client.Inventory.CountOf(red) == 1, rig.Pump, "herausgenommen");

        rig.Hold(ItemIds.Stick, 1);
        rig.Client.UseBlock(at, false, On(id, 0));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("gehört hier nicht hin")), rig.Pump, "nur Bücher");
        Assert.Equal(2, rig.Server.ContainerSlotsForTest(at).Count(s => !s.IsEmpty), "nichts dazugekommen");

        rig.Server.ClearInventoryForTest("Anna");
        rig.Client.RequestBreak(at);
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.Eventually(() => rig.Total(red) == 2 && rig.Total(DecoShelf.BookShelf(2)) == 1, rig.Pump, "Bücher und Regal fallen heraus");
    }

    // ---------------- Satteldecken ----------------

    [Test]
    public static void BlanketsAreSewnAndHaveAPlaceOfTheirOwn()
    {
        Assert.Equal(10, DecoBlankets.Count, "neun aus Leinen, die Wolldecke aus Wollstoff oder vom Händler");
        for (int k = 0; k < DecoBlankets.Count; k++)
        {
            ushort id = DecoBlankets.Of(k);
            Assert.True(ItemRegistry.Exists(id) && ItemRegistry.MaxStack(id) == DecoBlankets.Stack, $"{ItemRegistry.Get(id).Name}: acht im Stapel");
            Assert.True(Models.ItemForm(id) is { Count: > 0 }, "mit Form");
            Assert.Equal((byte)(k + 1), DecoBlankets.Code(new ItemStack(id, 1)), "Zahl für die Leitung");
            Assert.True(Recipes.All.Any(r => r.Output.Id == id), $"{ItemRegistry.Get(id).Name}: lässt sich nähen");
            Assert.True(Tacks.Is(id) && Tacks.Fits(Mounts.BlanketSlot, id) && !Tacks.Fits(Mounts.SaddleSlot, id) && !Tacks.Fits(Mounts.BagsSlot, id), "nur ins eigene Feld");
            foreach (var kind in new[] { EntityKind.Wapiti, EntityKind.Deer })
                Assert.True(AnimalFigures.BlanketFor(kind, Livestock.Female, DecoBlankets.Code(new ItemStack(id, 1))) is not null, "Figur für jedes Reittier");
        }
        var recipes = Recipes.All.Where(r => r.Id is >= 14155 and <= 14163).ToArray();
        Assert.Equal(9, recipes.Length, "neun Rezepte");
        Assert.Equal(9, recipes.Select(r => $"{r.Shape}|{string.Join(',', r.Inputs)}|{r.Tool}").Distinct().Count(), "jedes anders");
        Assert.Equal((byte)0, DecoBlankets.Code(ItemStack.Empty), "keine Decke");
        Assert.True(DecoBlankets.ByCode(0) is null && DecoBlankets.ByCode(21) is null, "unbekannte Zahl zeigt nichts");
        Assert.True(Tacks.IsGearSlot(ContainerKind.SaddleBags, Mounts.BlanketSlot), "„Alles nehmen“ und Sortieren lassen sie liegen");
        Assert.Equal(Mounts.LeftHolder + 1, ContainerRules.SlotCount(ContainerKind.SaddleBags), "Decke, Medaillon, Sitz, Laterne und die Halter hinter der Ladung");
    }

    [Test]
    public static void ABlanketGoesOnATameMountAndComesOffInTheWindow()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var game = new BagServerTests.Game(dir))
            {
                var server = game.Server;
                int deer = server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Female, game.Feet.Offset(2, 0, -1).Center);
                server.MakeMountForTest(deer, Tack.Tamed);
                ushort blanket = DecoBlankets.Of(2);
                bool Worn(byte code) => game.A.MountBlankets.TryGetValue(deer, out var seen) && seen == code;
                game.A.SelectSlot(0);
                game.Set(0, new ItemStack(blanket, 1));
                game.A.UseMount(deer, false);
                game.Wait(() => game.A.Inventory[0].IsEmpty && Worn(3), "die Decke liegt, auch ohne Sattel");
                game.Set(0, new ItemStack(DecoBlankets.Of(0), 1));
                game.A.UseMount(deer, false);
                game.Idle();
                Assert.True(game.A.Inventory[0].Id == DecoBlankets.Of(0) && Worn(3), "eine trägt es schon");

                game.Set(0, new ItemStack(Tacks.Saddle, 1));
                game.A.UseMount(deer, false);
                game.Wait(() => game.A.MountStates.TryGetValue(deer, out var seen) && (seen.Tack & Tack.Saddle) != 0 && Worn(3), "Sattel darüber");

                game.Set(0, ItemStack.Empty);
                game.A.UseMount(deer, true);
                game.Wait(() => game.A.Container is { Kind: ContainerKind.SaddleBags } c && c.Slots[Mounts.BlanketSlot].Id == blanket, "im Fenster");
                game.A.ContainerAction(SlotArea.Container, ContainerAction.TakeAll);
                game.Idle();
                Assert.True(game.A.Container!.Slots[Mounts.BlanketSlot].Id == blanket && Worn(3), "„Alles nehmen“ lässt die Decke dran");
                server.SaveForTest();
            }
            using (var game = new BagServerTests.Game(dir))
            {
                var server = game.Server;
                game.Wait(() => server.AnimalsOfKindForTest(EntityKind.Wapiti).Length == 1, "wieder da");
                int deer = server.AnimalsOfKindForTest(EntityKind.Wapiti)[0];
                bool Worn(byte code) => game.A.MountBlankets.TryGetValue(deer, out var seen) && seen == code;
                game.Wait(() => Worn(3), "die Decke hat den Neustart überstanden");
                game.A.SelectSlot(0);
                game.Set(0, ItemStack.Empty);
                game.A.UseMount(deer, true);
                game.Wait(() => game.A.Container is { Kind: ContainerKind.SaddleBags }, "Fenster offen");
                game.A.ClickSlot(SlotArea.Container, Mounts.BlanketSlot, 2);
                game.Wait(() => Worn(0) && game.A.Inventory.CountOf(DecoBlankets.Of(2)) == 1, "abgenommen");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
    // ---------------- Schmuck ----------------

    [Test]
    public static void JewelleryIsMadeBoughtFoundAndTakenApart()
    {
        Assert.Equal(40, DecoJewels.Count, "vierzig Stücke");
        Assert.True(DecoJewels.First + DecoJewels.Count <= 24200, "im eigenen Bereich");
        var sold = TraderLists.All.SelectMany(t => t.Selling.Concat(t.Buying)).Select(w => w.Key).ToHashSet();
        var loot = DecoJewels.TreasureLoot.Concat(DecoJewels.SupplyLoot).Concat(DecoJewels.PanLoot).Select(f => f.Item).ToHashSet();
        foreach (var (j, k) in DecoJewels.All.Select((j, k) => (j, k)))
        {
            ushort id = DecoJewels.Of(k);
            Assert.True(ItemRegistry.Exists(id) && ItemRegistry.MaxStack(id) == 1, $"{j.Name}: einzeln");
            Assert.True(Models.ItemForm(id) is { Count: > 4 }, $"{j.Name}: mit Form");
            Assert.Equal(j.Craft, Recipes.All.Any(r => r.Output.Id == id), $"{j.Name}: Rezept");
            Assert.Equal(j.Sold, TraderLists.All.Any(t => t.Selling.Any(w => w.Key == j.Key)), $"{j.Name}: Händler verkauft");
            Assert.Equal(j.Found, loot.Contains(id), $"{j.Name}: Fund");
            Assert.True(j.Craft || j.Sold || j.Found || sold.Contains(j.Key), $"{j.Name}: irgendwoher");
            int slot = j.Place switch { JewelPlace.Neck => DecoJewels.NeckSlot, JewelPlace.Wrist => DecoJewels.WristSlot, _ => ArmorRules.ClothingFirst };
            Assert.True(ArmorRules.Fits(slot, id), $"{j.Name}: in seinem Feld");
            Assert.True(Enumerable.Range(0, ArmorRules.Slots).Count(i => ArmorRules.Fits(i, id)) == 1, $"{j.Name}: nur dort");
            Assert.True(ItemRegistry.Armor(id) is null, $"{j.Name}: kein Schutz");
        }
        Assert.Equal("Hals", ArmorRules.SlotName(DecoJewels.NeckSlot), "Name des Halsfelds");
        Assert.Equal("Handgelenk", ArmorRules.SlotName(DecoJewels.WristSlot), "Name des Armfelds");

        var recipes = Recipes.All.Where(r => r.Id is >= 14164 and <= 14199).ToArray();
        Assert.Equal(36, recipes.Length, "20 Armbänder, 8 Amulette, 8 zum Zerlegen");
        Assert.Equal(36, recipes.Select(r => $"{r.Shape}|{string.Join(',', r.Inputs)}|{r.Tool}").Distinct().Count(), "jedes anders");
        Assert.Equal(8, recipes.Count(r => r.Tool == ToolKind.Chisel && !DecoJewels.Is(r.Output.Id)), "der Meißel gibt Metall zurück");
    }

    [Test]
    public static void JewelleryIsWornAndSeen()
    {
        using var game = new BagServerTests.Game();
        var seen = new List<ClientEvent>();
        using var bernd = game.Join("Bernd");
        ushort[] worn = [DecoJewels.Of("pearl_necklace"), DecoJewels.Of("bracelet_seed_oak"), DecoJewels.Of("gold_coronet")];
        int[] slots = [DecoJewels.NeckSlot, DecoJewels.WristSlot, ArmorRules.ClothingFirst];
        for (int i = 0; i < 3; i++)
        {
            game.Set(i, new ItemStack(worn[i], 1));
            game.Click(i, 2); // Umschalt-Klick legt an
            int slot = slots[i];
            ushort id = worn[i];
            game.Wait(() => game.A.Armor[slot].Id == id, "angelegt");
        }
        bool BerndSees() => seen.OfType<ClientEvent.PlayerWorn>().LastOrDefault(e => e.Id == game.A.PlayerId) is { } w
            && w.Worn.Length == ArmorRules.Slots && slots.Select((s, i) => w.Worn[s] == worn[i]).All(x => x);
        Assert.Eventually(BerndSees, () => { game.Pump(); bernd.Poll(seen.Add); }, "Bernd sieht den Schmuck", 20000);
    }

}

