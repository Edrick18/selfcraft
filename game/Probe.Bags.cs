using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Model = Selfcraft.Game.Player.PlayerModel;

namespace Selfcraft.Game;

/// <summary>
/// Taschen und Rucksäcke: Schnellleiste mit den vier Taschenplätzen, das Inventar ohne, mit leeren und mit vollen Taschen, alle Taschen am Boden und am
/// Körper (auch über Rüstung und Umhang und bei einem Mitspieler), dazu Hinstellen, Öffnen und Aufnehmen mit Tasten und Maus wie im Spiel.
/// </summary>
public partial class Probe
{
    /// <summary>Vier große Rucksäcke für den ganzen Probelauf: Viele Schritte legen mehr hin, als in die Schnellleiste passt.</summary>
    private static void WearPacks(GameSession s)
    {
        s.Server!.KeepBagsForTest = true;
        for (int i = 0; i < Inventory.BagSlots; i++) s.Server.WearBagForTest("Probe", i, ItemIds.PackFrame);
    }

    /// <summary>Die Felder, in die etwas passt: Schnellleiste und Inhalt der Taschen, ohne die Taschenplätze.</summary>
    private static int[] Room(GameSession s) => [.. Enumerable.Range(0, s.Client.Inventory.Size).Where(i => !s.Client.Inventory.IsBagSlot(i))];

    private async Task BagsLook(GameSession s)
    {
        var server = s.Server!;
        string only = OS.GetEnvironment("TASCHEN_TEIL"); // beim Bauen nur ein Teil, leer: alles
        bool Part(string name) => only.Length == 0 || only.Contains(name);
        server.KeepBagsForTest = false;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -12; x <= 12; x++)
        for (int z = -12; z <= 8; z++)
        {
            for (int y = -4; y <= -2; y++) b[feet.Offset(x, y, z)] = BlockIds.Granite;
            b[feet.Offset(x, -1, z)] = z is >= -8 and <= -3 ? BlockIds.Planks : Soil.Grass(2);
            for (int y = 0; y <= 8; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
        }
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, -1, -5)) == BlockIds.Planks, 10, "der Boden liegt");
        await Seconds(1);

        if (Part("fenster")) await BagWindows(s, feet);
        if (Part("boden")) await BagsOnTheGround(s, feet);
        if (Part("körper")) await BagsOnTheBody(s, feet);
        if (Part("hand")) await BagsByHand(s, feet);
        if (Part("mitspieler")) await BagsOnOthers(s, feet);
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
    }

    // ---------------- Schnellleiste und Fenster ----------------

    private async Task BagWindows(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        static ItemStack I(ushort id, int count = 1, int data = 0) => new(id, count, data);
        LookFrom(s, Spot(feet, 0, 0, 4), Spot(feet, 0, 0.4, -5));
        await Seconds(0.6);
        Shot("taschen_01_leiste_ohne");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        if (s.InventoryScreen.BagSlotsShown != 0) Fail($"ohne Taschen sind {s.InventoryScreen.BagSlotsShown} Felder zu sehen");
        CheckWindow("ohne Taschen", s.InventoryScreen);
        Shot("taschen_02_fenster_ohne");

        // ein Korb und ein Beutel: der zweite Tag
        server.SetSlotForTest("Probe", 0, I(ItemIds.FlintAxe));
        server.SetSlotForTest("Probe", 1, I(ItemIds.FlintKnife));
        server.SetSlotForTest("Probe", 2, I(BlockIds.Torch, 6));
        server.SetSlotForTest("Probe", 3, I(ItemIds.Berries, 12));
        server.WearBagForTest("Probe", 0, ItemIds.Basket, I(ItemIds.Stick, 14), I(ItemIds.DryGrass, 30));
        server.WearBagForTest("Probe", 1, ItemIds.HidePouch, I(ItemIds.Flint, 9));
        await Until(() => s.Client.Inventory.Size == Inventory.FirstContent + 7, 4, "Korb und Beutel");
        await Seconds(0.6);
        if (s.InventoryScreen.BagSlotsShown != 7) Fail($"Korb und Beutel: {s.InventoryScreen.BagSlotsShown} statt 7 Felder zu sehen");
        CheckWindow("Korb und Beutel", s.InventoryScreen);
        Shot("taschen_03_fenster_korb_beutel");
        s.SetInventoryOpen(false);
        await Seconds(0.4);
        Shot("taschen_04_leiste_korb_beutel");

        // eingeschränkte Taschen neben einem Rucksack
        server.WearBagForTest("Probe", 0, ItemIds.OreBag, I(ItemIds.StoneChunk, 40), I(ItemIds.Flint, 22), I(ItemIds.CopperNugget, 17), I(ItemIds.Coal, 30));
        server.WearBagForTest("Probe", 1, ItemIds.Quiver, I(ItemIds.FlintArrow, 24), I(ItemIds.FlintArrow, 8));
        server.WearBagForTest("Probe", 2, ItemIds.ToolBelt, I(ItemIds.FlintAxe), I(ItemIds.FlintHoe));
        server.WearBagForTest("Probe", 3, ItemIds.HerbBag, I(ItemIds.WheatSeeds, 20), I(ItemIds.CarrotSeeds, 11), I(ItemIds.FlaxGrain, 9));
        await Until(() => s.Client.Inventory.Size == Inventory.FirstContent + 36, 4, "vier eingeschränkte Taschen");
        s.SetInventoryOpen(true);
        await Seconds(0.7);
        CheckWindow("eingeschränkte Taschen", s.InventoryScreen);
        Shot("taschen_05_fenster_eingeschraenkt");
        s.InventoryScreen.ProbeMouse = s.InventoryScreen.InventorySlotCenterForProbe(Inventory.FirstBag);
        await Seconds(0.4);
        if (!s.InventoryScreen.TooltipForProbe.Contains("4 von 12") && !s.InventoryScreen.TooltipForProbe.Contains("4 of 12")) Fail($"Kurztext der Erztasche: {s.InventoryScreen.TooltipForProbe}");
        Shot("taschen_06_kurztext");
        s.InventoryScreen.ProbeMouse = null;

        // so voll es geht: 48 Felder, jedes belegt
        var goods = Listed(48).ToArray();
        for (int i = 0; i < Inventory.BagSlots; i++) server.WearBagForTest("Probe", i, ItemIds.SyntheticPack, goods[(i * 12)..(i * 12 + 12)]);
        for (int i = 0; i < Inventory.HotbarSize; i++) server.SetSlotForTest("Probe", i, goods[i * 3] with { Count = 1 });
        await Until(() => s.Client.Inventory.Size == Inventory.FirstContent + 48 && !s.Client.Inventory[s.Client.Inventory.Size - 1].IsEmpty, 4, "alles voll");
        var window = GetWindow();
        var whole = window.Size;
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await Seconds(0.7);
            CheckWindow($"voll {size.X}", s.InventoryScreen);
            Shot($"taschen_07_fenster_voll_{size.X}");
        }
        window.Size = whole;
        s.SetInventoryOpen(false);
        await Seconds(0.5);
        Shot("taschen_08_leiste_voll");
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.Inventory.Size == Inventory.FirstContent, 4, "ohne Taschen");
    }

    /// <summary>So viele verschiedene stapelbare Dinge aus der Liste.</summary>
    private static IEnumerable<ItemStack> Listed(int count) =>
        ItemCatalog.Listed.Where(d => d.MaxStack >= 16 && !Farming.IsPerishable(d.Id) && d.Id is not (ItemIds.IceLump or ItemIds.Snow)).Where((_, i) => i % 5 == 0).Take(count).Select((d, i) => new ItemStack(d.Id, 2 + i * 7 % 14));

    // ---------------- Am Boden ----------------

    private async Task BagsOnTheGround(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        int count = Bags.All.Length;
        BlockPos At(int i) => i < 6 ? feet.Offset(-5 + 2 * i, 0, -5) : feet.Offset(-4 + 2 * (i - 6), 0, -7);
        server.SetBlocks([.. Bags.All.Select((bag, i) => (At(i), Facings.Make(bag.Block, 0)))]);
        await Until(() => Bags.OfBlock(s.Client.World.GetBlock(At(count - 1))) is not null, 5, "alle Taschen stehen");
        await Seconds(0.8);
        s.Hud.Visible = false;
        LookFrom(s, Spot(feet, 0, 0.4, -0.6), Spot(feet, 0, 0.2, -5.6));
        await Seconds(0.7);
        Shot("taschen_10_boden_alle");
        for (int i = 0; i < count; i++)
        {
            var at = new Vec3d(At(i).X + 0.5, feet.Y + 0.35, At(i).Z + 0.5);
            await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(0.75, 0.75, 1.35)), s.Renderer.ToLocal(at)), $"taschen_11_nah_{i + 1:00}_{Bags.All[i].Key}", 38, 0.3);
        }
        for (int i = 0; i < count; i++)
        {
            var at = new Vec3d(At(i).X + 0.5, feet.Y + 0.35, At(i).Z + 0.5);
            await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(-0.8, 0.7, -1.3)), s.Renderer.ToLocal(at)), $"taschen_12_hinten_{i + 1:00}_{Bags.All[i].Key}", 38, 0.15);
        }
        s.Hud.Visible = true;
        server.SetBlocks([.. Bags.All.Select((_, i) => (At(i), BlockIds.Air))]);
    }

    // ---------------- Am Körper ----------------

    private async Task BagsOnTheBody(GameSession s, BlockPos feet)
    {
        ushort[] none = new ushort[ArmorRules.Slots];
        ushort[] Dress(params ushort[] clothes)
        {
            var worn = new ushort[ArmorRules.Slots];
            for (int i = 0; i < clothes.Length; i++) worn[ArmorRules.ClothingFirst + i] = clothes[i];
            return worn;
        }
        var linen = Dress(ItemIds.LinenHood, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes);
        var fur = Dress(ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots);
        var grass = Dress(ItemIds.StrawHat, ItemIds.GrassCape, ItemIds.GrassSkirt, ItemIds.GrassSandals);
        static ItemStack Steel(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) => new(ArmorParts.Id(spot, form, stuff), 1);
        ItemStack[] plate = [Steel(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Iron), Steel(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Iron), Steel(ArmorSpot.Thighs, ArmorForm.Plate, ArmorStuff.Iron)];
        (string Name, ushort[] Worn, ItemStack[] Parts, ushort[] Bags)[] looks =
        [
            ("korb", linen, [], [ItemIds.Basket, 0, 0, 0]),
            ("beutel", none, [], [ItemIds.HidePouch, 0, 0, 0]),
            ("leinen", linen, [], [ItemIds.LinenBag, 0, 0, 0]),
            ("leder", linen, [], [ItemIds.Backpack, 0, 0, 0]),
            ("fest", linen, [], [ItemIds.SturdyBackpack, ItemIds.ToolBelt, 0, 0]),
            ("gestell", linen, [], [ItemIds.PackFrame, 0, 0, 0]),
            ("kunstfaser", linen, [], [ItemIds.SyntheticPack, 0, 0, 0]),
            ("erz", linen, [], [ItemIds.OreBag, ItemIds.HerbBag, 0, 0]),
            ("köcher", linen, [], [ItemIds.Quiver, 0, 0, 0]),
            ("alles", linen, [], [ItemIds.Backpack, ItemIds.Quiver, ItemIds.OreBag, ItemIds.LinenBag]),
            ("fell", fur, [], [ItemIds.SturdyBackpack, ItemIds.Quiver, ItemIds.Basket, ItemIds.ToolBelt]),
            ("gras", grass, [], [ItemIds.Basket, ItemIds.HidePouch, ItemIds.Quiver, 0]),
            ("platte", linen, plate, [ItemIds.PackFrame, ItemIds.ToolBelt, ItemIds.OreBag, ItemIds.HidePouch]),
            ("platte_köcher", linen, plate, [ItemIds.Quiver, ItemIds.LinenBag, 0, 0]),
        ];
        var middle = Spot(feet, 0, 0, -5);
        s.Hud.Visible = false;
        const int row = 5;
        for (int from = 0; from < looks.Length; from += row)
        {
            var figures = new List<Model>();
            var some = looks.Skip(from).Take(row).ToArray();
            for (int i = 0; i < some.Length; i++)
            {
                var look = default(Appearance).With(Feature.Build, i % 2).With(Feature.Hair, i).With(Feature.HairColor, i * 2);
                var figure = new Model(look) { Position = s.Renderer.ToLocal(middle + new Vec3d((i - (some.Length - 1) / 2.0) * 1.05, 0, 0)) };
                figure.SetWorn(some[i].Worn, some[i].Parts);
                figure.SetBags(some[i].Bags);
                s.AddChild(figure);
                figures.Add(figure);
            }
            foreach (var (side, turn) in new[] { ("vorn", MathF.PI + 0.45f), ("hinten", 0.5f), ("seite", MathF.PI / 2) })
            {
                foreach (var figure in figures) figure.Rotation = new Vector3(0, turn, 0);
                await Closeup(s, () => (s.Renderer.ToLocal(middle + new Vec3d(0, 1.45, 4.6)), s.Renderer.ToLocal(middle + new Vec3d(0, 0.95, 0))), $"taschen_20_koerper_{from / row + 1}_{side}", 42, 0.4);
            }
            foreach (var figure in figures) figure.QueueFree();
        }
        s.Hud.Visible = true;
    }

    // ---------------- Mit Tasten und Maus ----------------

    private async Task BagsByHand(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        void Hold(Key key, bool down, bool shift = false, bool ctrl = false) => Input.ParseInputEvent(new InputEventKey
        {
            Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down, ShiftPressed = shift, CtrlPressed = ctrl,
        });
        async Task RightClick(bool sneak)
        {
            if (sneak) Hold(Key.Shift, true, shift: true);
            await Seconds(0.2);
            RightMouse(true);
            await Seconds(0.06);
            RightMouse(false);
            await Seconds(0.1);
            if (sneak) Hold(Key.Shift, false);
        }
        async Task Digit(Key key, bool ctrl)
        {
            if (ctrl) Hold(Key.Ctrl, true, ctrl: true);
            Hold(key, true, ctrl: ctrl);
            await Seconds(0.05);
            Hold(key, false, ctrl: ctrl);
            if (ctrl) Hold(Key.Ctrl, false);
            await Seconds(0.2);
        }
        server.ClearInventoryForTest("Probe");
        server.WearBagForTest("Probe", 1, ItemIds.Backpack, new ItemStack(ItemIds.Flint, 9), new ItemStack(ItemIds.Stick, 20), new ItemStack(ItemIds.Bread, 3));
        await Until(() => s.Client.Inventory.Size == Inventory.FirstContent + 6, 4, "der Rucksack sitzt");
        var spot = feet.Offset(0, 0, -4);
        LookFrom(s, Spot(feet, 0, 0, -1.6), Spot(feet, 0, 0, -4));
        await Digit(Key.Key0, false);
        if (s.Client.Inventory.Selected != 9) Fail($"Taste 0 wählt Feld {s.Client.Inventory.Selected}");
        await Digit(Key.Key2, true);
        if (s.Client.Inventory.Selected != Inventory.FirstBag + 1) Fail($"Strg+2 wählt Feld {s.Client.Inventory.Selected}");
        await Seconds(0.7);
        Shot("taschen_30_in_der_hand");
        await RightClick(sneak: true);
        await Until(() => Bags.OfBlock(s.Client.World.GetBlock(spot))?.Id == ItemIds.Backpack, 3, "der Rucksack steht am Boden");
        await Until(() => s.Client.Inventory.Size == Inventory.FirstContent, 3, "seine Felder sind weg");
        await Seconds(0.6);
        Shot("taschen_31_abgestellt");
        LookFrom(s, Spot(feet, 0, 0, -2), Spot(feet, 0, 0.3, -4));
        await Seconds(0.3);
        await RightClick(sneak: false);
        await Until(() => s.Client.Container is { Kind: ContainerKind.Bag } && s.InventoryScreen.IsOpen, 3, "der Rucksack ist offen");
        await Seconds(0.6);
        CheckWindow("abgestellter Rucksack", s.InventoryScreen);
        Shot("taschen_32_offen");
        s.SetInventoryOpen(false);
        await Seconds(0.4);
        await Digit(Key.Key1, false);
        await RightClick(sneak: true);
        await Until(() => s.Client.World.GetBlock(spot) == BlockIds.Air, 3, "der Rucksack ist aufgenommen");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Stick) == 20 && s.Client.Inventory.CountOf(ItemIds.Flint) == 9 && s.Client.Inventory.CountOf(ItemIds.Bread) == 3, 3, "der Inhalt ist wieder da");

        // wegwerfen: Sie liegt samt Inhalt da und kommt beim Darüberlaufen zurück
        await Digit(Key.Key1, true);
        Hold(Key.Q, true);
        await Seconds(0.05);
        Hold(Key.Q, false);
        await Until(() => s.Client.Entities.Values.Any(e => e.ItemId == ItemIds.Backpack), 3, "der Rucksack liegt da");
        await Seconds(0.7);
        Shot("taschen_33_weggeworfen");
        var lying = s.Client.Entities.Values.First(e => e.ItemId == ItemIds.Backpack).Position;
        s.Player.Teleport(lying);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Stick) == 20, 6, "wieder aufgehoben");
        server.ClearInventoryForTest("Probe");
    }

    // ---------------- An einem Mitspieler ----------------

    private async Task BagsOnOthers(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void Poll() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += Poll;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                ushort[] worn = [ItemIds.Backpack, ItemIds.Quiver, ItemIds.Basket, ItemIds.HidePouch];
                for (int i = 0; i < worn.Length; i++) server.WearBagForTest("Bernd", i, worn[i]);
                var at = Spot(feet, 0, 0, -5);
                bernd.SendMove(at, 0, 0);
                int id = bernd.PlayerId;
                await Until(() => s.Others.BagsShown(id).SequenceEqual(worn), 5, "Bernds Taschen sind zu sehen");
                LookFrom(s, Spot(feet, 1.2, 0, -2.4), Spot(feet, 0, 1.0, -5));
                await Seconds(1);
                Shot("taschen_40_mitspieler");
                server.WearBagForTest("Bernd", 0, 0);
                await Until(() => s.Others.BagsShown(id) is [0, ..], 5, "der Rucksack ist abgelegt");
            }
            finally
            {
                GetTree().ProcessFrame -= Poll;
            }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist gegangen");
    }
}
