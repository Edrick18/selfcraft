using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Fenster wie im Vorbild, bedient mit Maus und Tasten: mehrere Behälter zugleich offen, verschieben, weitergehen, Rad, Zahlentaste, Wegwerfen neben dem
/// Fenster, und dass sie sich beim Weggehen schließen. Danach Dinge und Haufen am Boden (Schritt „PilesLook“).
/// </summary>
public partial class Probe
{
    private static void PressKeyDown(Key key, bool down) =>
        Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down });

    private Vector2 OnScreen(GameSession s, Vec3d at) => GetViewport().GetCamera3D().UnprojectPosition(s.Renderer.ToLocal(at));

    /// <summary>Freier ebener Platz aus Dielen und Gras, gutes Wetter, leeres Gepäck.</summary>
    private async Task<BlockPos> CleanGround(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var b = new List<(BlockPos, ushort)>();
        for (int x = -14; x <= 14; x++)
        for (int z = -16; z <= 8; z++)
        {
            for (int y = -4; y <= -2; y++) b.Add((feet.Offset(x, y, z), BlockIds.Granite));
            b.Add((feet.Offset(x, -1, z), z is >= -8 and <= -3 ? BlockIds.Planks : Soil.Grass(2)));
            for (int y = 0; y <= 8; y++) b.Add((feet.Offset(x, y, z), BlockIds.Air));
        }
        server.SetBlocks([.. b]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, -1, -5)) == BlockIds.Planks, 10, "der Boden liegt");
        await Seconds(1);
        return feet;
    }

    private async Task WindowsLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await CleanGround(s);
        var ui = s.InventoryScreen;
        static ItemStack I(ushort id, int count = 1) => new(id, count);
        server.WearBagForTest("Probe", 0, ItemIds.Backpack, I(ItemIds.Flint, 9), I(ItemIds.DryGrass, 20));
        server.SetSlotForTest("Probe", 0, I(ItemIds.FlintAxe));
        server.SetSlotForTest("Probe", 1, I(ItemIds.Stick, 12));
        server.SetSlotForTest("Probe", 2, I(ItemIds.Bread, 3));
        var chests = new[] { feet.Offset(-3, 0, -4), feet.Offset(0, 0, -4), feet.Offset(3, 0, -4) };
        var bag = feet.Offset(-2, 0, -3);
        server.SetBlocks([.. chests.Select(p => (p, BlockIds.Chest)), (bag, Facings.Make(Bags.All.First(b => b.Id == ItemIds.LinenBag).Block, 0))]);
        await Until(() => s.Client.World.GetBlock(bag) != BlockIds.Air, 5, "Truhen stehen");
        for (int c = 0; c < chests.Length; c++)
            foreach (var (stack, i) in Listed(9 + 3 * c).Reverse().Select((x, i) => (x, i))) server.PutInContainerForTest(chests[c], i * 2, stack);
        server.PutInContainerForTest(bag, 0, I(ItemIds.Berries, 7));
        LookFrom(s, Spot(feet, 0, 0, -0.6), Spot(feet, 0, 0.4, -4));
        await Seconds(0.6);

        // Inventar auf, dann eine Truhe anklicken, die neben dem Fenster zu sehen ist
        await Tap(Key.E);
        await Until(() => ui.IsOpen, 2, "Inventar offen");
        for (double turn = 0; turn < 3; turn += 0.2)
        {
            LookFrom(s, Spot(feet, 0, 0, -0.6), Spot(feet, turn, 0.4, -4));
            await Seconds(0.1);
            var spot = OnScreen(s, chests[0].Center);
            if (spot.X > 20 && !ui.FrameForProbe.Rect.Grow(12).HasPoint(spot)) break;
        }
        await MouseAt(OnScreen(s, chests[0].Center), MouseButton.Right);
        await Until(() => ui.SidesForProbe.Count == 1, 3, "erste Truhe daneben");
        await Seconds(0.4);
        CheckWindow("eine Truhe daneben", ui);
        Shot("fenster_01_eine_daneben");
        BlockPos[] all = [.. chests, bag];
        BlockPos[] Shut() => [.. all.Where(p => !s.Client.Sides.Any(c => c is not null && c.Pos == p))];
        s.Client.OpenBeside(Shut()[0]);
        await Until(() => ui.SidesForProbe.Count == 2, 3, "zweiter Behälter daneben");
        await Seconds(0.4);
        CheckWindow("zwei daneben", ui);
        Shot("fenster_01_zwei_daneben");
        foreach (var p in Shut()) s.Client.OpenBeside(p);
        await Until(() => ui.SidesForProbe.Count == 4, 3, "vier Behälter daneben");
        await Seconds(0.5);
        CheckWindow("vier daneben", ui);
        Shot("fenster_02_vier_daneben");
        var rects = ui.SidesForProbe;
        for (int i = 0; i < rects.Count; i++)
        for (int j = i + 1; j < rects.Count; j++)
            if (rects[i].Rect.Grow(-2).Intersects(rects[j].Rect)) Note($"  Fenster {i} ({rects[i].Rect}) und {j} ({rects[j].Rect}) überdecken sich");

        // am Titelbrett ziehen
        var before = ui.SidesForProbe[3].Rect;
        var grip = before.Position + new Vector2(70, 28);
        var middle = GetViewport().GetVisibleRect().Size / 2;
        var pull = new Vector2(before.GetCenter().X > middle.X ? -260 : 260, before.GetCenter().Y > middle.Y ? -90 : 90);
        await Drag(grip, grip + pull);
        var after = ui.SidesForProbe[3].Rect;
        if ((after.Position - before.Position - pull).Length() > 40) Fail($"Fenster gezogen von {before.Position} nach {after.Position}");
        Shot("fenster_03_verschoben");
        foreach (var c in s.Client.Sides.Skip(2).ToList()) s.Client.OpenBeside(c!.Pos);
        await Until(() => ui.SidesForProbe.Count == 2, 3, "noch zwei Behälter daneben");
        ui.MoveForProbe(0, new Vector2(8, 8));
        ui.MoveForProbe(1, new Vector2(8, 460));
        await Seconds(0.4);
        Shot("fenster_03_zwei_versetzt");

        // Rad über einem Feld: ein Stück in das Nebenfenster und zurück
        await MouseAt(ui.InventorySlotCenterForProbe(1), MouseButton.WheelUp);
        await Until(() => s.Client.Inventory[1].Count is 11 or 10, 2, "das Rad schiebt ein Stück");
        // Zahlentaste tauscht mit der Schnellleiste
        ui.ProbeMouse = ui.InventorySlotCenterForProbe(Inventory.FirstContent); // der echte Mauszeiger gehört dem Nutzer
        await Seconds(0.2);
        await Tap(Key.Key4);
        await Until(() => s.Client.Inventory[3].Id == ItemIds.Flint, 2, "Taste 4 legt den Feuerstein in das vierte Feld");
        ui.ProbeMouse = null;
        // Klick neben alle Fenster wirft weg, was am Mauszeiger hängt
        await MouseAt(ui.InventorySlotCenterForProbe(2), MouseButton.Left);
        await Until(() => s.Client.Cursor.Id == ItemIds.Bread, 2, "Brot am Mauszeiger");
        var free = FreeSpot(ui);
        await MouseAt(free, MouseButton.Left);
        await Until(() => s.Client.Cursor.IsEmpty && s.Client.Entities.Values.Any(e => e.ItemId == ItemIds.Bread), 2, "Brot liegt vor den Füßen");

        // weitergehen: ein Stück zurück, alles bleibt offen; weit weg schließt es sich
        double z = s.Player.WorldPosition.Z;
        PressKeyDown(Key.S, true);
        await Seconds(0.5);
        PressKeyDown(Key.S, false);
        await Seconds(0.3);
        double gone = s.Player.WorldPosition.Z - z;
        if (gone < 0.7) Fail($"bei offenem Fenster nur {gone:0.00} Blöcke gegangen");
        if (!ui.IsOpen || ui.SidesForProbe.Count != 2) Fail($"nach dem Schritt sind {ui.SidesForProbe.Count} Fenster offen");
        PressKeyDown(Key.S, true);
        await Seconds(2.2);
        PressKeyDown(Key.S, false);
        await Until(() => ui.SidesForProbe.Count == 0, 3, "Fenster beim Weggehen zu");
        await Seconds(0.3);
        Shot("fenster_04_weggegangen");
        s.SetInventoryOpen(false);

        // Station im großen Fenster, Truhe daneben; dazu das große verschoben, in zwei Bildgrößen
        LookFrom(s, Spot(feet, 0, 0, -0.6), Spot(feet, 0, 0.4, -4));
        server.SetBlocks([(chests[1], Stoves.Make(Stoves.Kinds[0], false))]);
        await Until(() => s.Client.World.GetBlock(chests[1]) != BlockIds.Chest, 3, "der Herd steht");
        await Seconds(0.3);
        s.Client.UseBlock(chests[1]);
        await Until(() => ui.IsOpen && s.Client.Container is not null, 3, "Herd offen");
        s.Client.OpenBeside(chests[0]);
        s.Client.OpenBeside(chests[2]);
        await Until(() => ui.SidesForProbe.Count == 2, 3, "zwei Truhen neben dem Herd");
        var window = GetWindow();
        var whole = window.Size;
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await Seconds(0.7);
            CheckWindow($"Herd und zwei Truhen {size.X}", ui);
            Shot($"fenster_05_herd_{size.X}");
        }
        window.Size = whole;
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        if (ui.SidesForProbe.Count != 0 || s.Client.Sides.Any(c => c is not null)) Fail("Nebenfenster bleiben nach dem Schließen offen");
        server.SetBlocks([.. chests.Select(p => (p, BlockIds.Air)), (bag, BlockIds.Air)]);
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
    }

    /// <summary>Das Umbaufenster der Waffen mit Teilen und Magazinen in Taschen: ohne Tasche, mit vieren und mit dem größten Gepäck in zwei Bildgrößen.</summary>
    private async Task RefitLook(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        static ItemStack I(ushort id, int count = 1) => new(id, count);
        static ItemStack Mag(ushort id, ushort round, int count) => Magazines.With(new ItemStack(id, 1), round, count);
        const ushort soft = ItemIds.ShortCase + 1, hard = ItemIds.ShortCase + 2;
        server.SetSlotForTest("Probe", 0, GunState.WithLoad(server.GunForTest(ItemIds.AssaultRifle, I(ItemIds.AssaultMag)), soft, 17));
        server.SetSlotForTest("Probe", 1, I(ItemIds.AssaultBarrel0));
        server.SetSlotForTest("Probe", 9, I(soft, 40));
        s.Client.SelectSlot(0);
        async Task Open(string shot)
        {
            s.Player.RequestRefitForProbe();
            await Until(() => s.GunWindow.IsOpen, 3, "das Umbaufenster ist offen");
            await Seconds(0.8);
            Shot(shot);
        }
        await Seconds(0.6);
        await Open("umbau_01_ohne_tasche");
        s.GunWindow.RequestClose();
        server.WearBagForTest("Probe", 0, ItemIds.Basket, I(ItemIds.RedDot), Mag(ItemIds.AssaultDrum, hard, 44));
        server.WearBagForTest("Probe", 1, ItemIds.LinenBag, I(ItemIds.Silencer), Mag(ItemIds.AssaultMag, hard, 29), I(ItemIds.Bread, 3));
        server.WearBagForTest("Probe", 2, ItemIds.Quiver, I(ItemIds.FlintArrow, 12));
        server.WearBagForTest("Probe", 3, ItemIds.ToolBelt, I(ItemIds.FlintAxe));
        await Until(() => s.Client.Inventory.Size == Inventory.FirstContent + 24, 3, "vier Taschen");
        await Open("umbau_02_vier_taschen");
        s.GunWindow.Fit(Inventory.FirstContent + 1);
        await Until(() => GunState.Loaded(s.Client.Inventory[0]) == (hard, 44), 3, "das Trommelmagazin aus dem Korb sitzt, mit Inhalt");
        s.GunWindow.Fit(Inventory.FirstContent);
        await Seconds(0.6);
        if (!Room(s).Any(i => s.Client.Inventory[i] == Mag(ItemIds.AssaultMag, soft, 17))) Fail("das alte Magazin ist nicht mit seinen 17 Patronen im Gepäck");
        Shot("umbau_03_umgebaut");
        s.GunWindow.RequestClose();
        for (int i = 0; i < Inventory.BagSlots; i++) server.WearBagForTest("Probe", i, ItemIds.SyntheticPack, I(ItemIds.RedDot), Mag(ItemIds.AssaultMag, soft, 5 * i + 5), I(ItemIds.Stick, 9));
        await Until(() => s.Client.Inventory.Size == Inventory.FirstContent + Inventory.BagSlots * Bags.MostSlots, 3, "größtes Gepäck");
        var window = GetWindow();
        var whole = window.Size;
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await Seconds(0.5);
            await Open($"umbau_04_groesstes_gepaeck_{size.X}");
            s.GunWindow.RequestClose();
        }
        window.Size = whole;
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
    }

    /// <summary>Eine Stelle im Bild, an der kein Fenster und keine Liste ist.</summary>
    private Vector2 FreeSpot(Ui.InventoryScreen ui)
    {
        var (frame, _) = ui.FrameForProbe;
        var taken = ui.SidesForProbe.Select(w => w.Rect).Append(frame).ToList();
        var view = GetViewport().GetVisibleRect().Size;
        for (float y = view.Y - 6; y > 6; y -= 12)
        for (float x = 6; x < ui.ListLeftForProbe - 10; x += 12)
            if (!taken.Exists(r => r.Grow(6).HasPoint(new Vector2(x, y)))) return new Vector2(x, y);
        Fail("kein freier Platz neben den Fenstern");
        return Vector2.Zero;
    }

    /// <summary>Mit gedrückter linker Taste ziehen.</summary>
    private async Task Drag(Vector2 from, Vector2 to)
    {
        await MouseAt(from);
        void Button(Vector2 at, bool down) => Input.ParseInputEvent(new InputEventMouseButton
        {
            Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down,
        });
        Button(from, true);
        await Seconds(0.08);
        for (int i = 1; i <= 4; i++) await MouseAt(from.Lerp(to, i / 4f));
        Button(to, false);
        await Seconds(0.2);
    }

    // ---------------- Dinge und Haufen am Boden ----------------

    private async Task PilesLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await CleanGround(s);
        ushort copper = Metals.Ingot(Metal.Copper), bronze = Metals.Ingot(Metal.Bronze);
        ItemStack[][] groups =
        [
            [new(ItemIds.FlintAxe, 1), new(ItemIds.Bread, 1), new(ItemIds.FlintKnife, 1), new(ItemIds.Berries, 1)],
            [new(ItemIds.Bowl, 1), new(ItemIds.HerbTea, 1), new(ItemIds.Stick, 1), new(ItemIds.LinenShirt, 1)],
            [new(ItemIds.CopperNugget, 1), new(ItemIds.StoneChunk, 1), new(ItemIds.ReedStalk, 1), new(ItemIds.FlintArrow, 1)],
            [new(copper, 5)], [new(copper, 30)], [new(copper, 64)], [new(bronze, 64)], [new(ItemIds.Charcoal, 6)], [new(ItemIds.Charcoal, 20)], [new(ItemIds.Coke, 32)],
        ];
        BlockPos At(int i) => i < 5 ? feet.Offset(-4 + 2 * i, 0, -4) : feet.Offset(-4 + 2 * (i - 5), 0, -6);
        server.SetBlocks([.. groups.Select((g, i) => (At(i), GroundPiles.BlockFor(g)))]);
        await Until(() => s.Client.World.GetBlock(At(groups.Length - 1)) != BlockIds.Air, 5, "alles liegt");
        for (int i = 0; i < groups.Length; i++)
            for (int k = 0; k < groups[i].Length; k++) server.PutInContainerForTest(At(i), k, groups[i][k]);
        await Seconds(1);
        s.Hud.Visible = false;
        LookFrom(s, Spot(feet, 0, 0.6, 0), Spot(feet, 0, 0.1, -5));
        await Seconds(0.7);
        Shot("boden_01_alle");
        for (int i = 0; i < groups.Length; i++)
        {
            var at = At(i).Center;
            await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(0.5, 1.0, 1.3)), s.Renderer.ToLocal(at + new Vec3d(0, -0.25, 0))), $"boden_02_nah_{i + 1:00}", 42, 0.3);
        }
        s.Hud.Visible = true;
        server.SetBlocks([.. groups.Select((_, i) => (At(i), BlockIds.Air))]);
        await Seconds(0.5);

        // mit Tasten und Maus: hinlegen, dazulegen, einzeln und auf einmal aufnehmen
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(copper, 5));
        s.Client.SelectSlot(0);
        var spot = feet.Offset(0, 0, -3);
        LookFrom(s, Spot(feet, 0, 0, -1), Spot(feet, 0, 0, -3));
        await Seconds(0.4);
        async Task Click(bool sneak)
        {
            if (sneak) Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, ShiftPressed = true, Pressed = true });
            await Seconds(0.2);
            RightMouse(true);
            await Seconds(0.06);
            RightMouse(false);
            await Seconds(0.15);
            if (sneak) PressKeyDown(Key.Shift, false);
            await Seconds(0.1);
        }
        for (int i = 0; i < 3; i++) await Click(sneak: true);
        await Until(() => s.Client.Inventory[0].Count == 2 && s.Client.World.GetBlock(spot) == GroundPiles.From, 3, "drei Barren liegen");
        await Seconds(0.3);
        Shot("boden_03_hingelegt");
        await Click(sneak: false);
        await Until(() => s.Client.Inventory[0].Count == 3, 3, "einen genommen");
        s.Client.SelectSlot(5);
        await Click(sneak: true);
        await Until(() => s.Client.World.GetBlock(spot) == BlockIds.Air && s.Client.Inventory.CountOf(copper) == 5, 3, "der Rest auf einmal");
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
    }
}
