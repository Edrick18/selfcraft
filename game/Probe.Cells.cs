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
/// Moderne, denkendes Lager: ein Lagerplatz vor einer Wand mit Laufwerken, Fertigern, Lagerbrett, Funkbrett und Ladestation. Bilder der
/// Geräte bei Tag und Nacht, an und aus, und aller Fenster; geprüft wird, dass ein Auftrag aus dem Fenster fertig wird, das Portal dabei
/// fährt und das Handterminal das Lager öffnet.
/// </summary>
public partial class Probe
{
    private async Task CellsLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.8)
        {
            Look(from, to);
            await Seconds(wait);
            Shot(name);
        }
        async Task Expect(Func<bool> ok, double seconds, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!ok() && DateTime.UtcNow < end) await Seconds(0.2);
            if (!ok()) Fail($"{what} (nach {seconds} s)");
        }
        async Task SetHour(int hour)
        {
            s.Client.SendChat("/zeit " + hour);
            await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - hour) < 1.0 || Math.Abs(s.Client.Calendar.HourOfDay - hour) > 23, 4, $"es ist {hour} Uhr");
        }
        ItemStack S(ushort id, int count = 1, int data = 0, int extra = 0) => new(id, count, data, extra);

        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 50);
        await SetHour(12);

        // ---------------- Lagerplatz unter freiem Himmel vor einer Wand ----------------
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -14; x <= 14; x++)
        for (int z = -14; z <= 14; z++)
        {
            b[P(x, -2, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 12; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        for (int x = -6; x <= 4; x++)
        {
            for (int z = -4; z <= -2; z++) b[P(x, -1, z)] = BlockIds.Planks;
            for (int y = 0; y <= 2; y++) b[P(x, y, -5)] = BlockIds.Planks;
        }
        // Von links: Ladestation, Funkbrett, Lagerbrett, zwei Laufwerke unter Truhen, zwei Fertiger, Akku; weitere Akkus liegen im Boden darunter
        BlockPos charger = P(-5, 0, -4), radio = P(-4, 0, -4), board = P(-3, 0, -4), drive = P(-2, 0, -4), drive2 = P(-1, 0, -4), crafter = P(0, 0, -4), crafter2 = P(1, 0, -4),
            battery = P(2, 0, -4), chest = P(-2, 1, -4);
        BlockPos[] batteries = [battery, .. Enumerable.Range(-5, 7).Where(x => x != -3).Select(x => P(x, -1, -4))];
        foreach (var p in batteries) b[p] = BlockIds.Battery;
        b[drive] = b[drive2] = Cells.Drive;
        b[crafter] = b[crafter2] = Cells.Crafter;
        b[charger] = BlockIds.Charger;
        b[radio] = BlockIds.RadioBoard;
        b[board] = BlockIds.Terminal4;
        b[chest] = b[P(-1, 1, -4)] = BlockIds.Chest;
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => At(board) != BlockIds.Air && Cells.IsDrive(At(drive)) && Cells.IsCrafter(At(crafter)), 8, "Lagerplatz steht");
        void Charge(double share = 1) { foreach (var p in batteries) server.SetBatteryForTest(p, share); }
        Charge();
        await Expect(() => new[] { drive, drive2, crafter, crafter2 }.All(p => Modern.IsOn(At(p))), 6, "Laufwerke oder Fertiger haben keinen Strom");

        // ---------------- Zellen: leer, angefangen, halb voll, voll ----------------
        // eine angefangene Zelle zieht aus dem zweiten Laufwerk ins erste um
        server.PutInContainerForTest(drive2, 0, S(ItemIds.StorageCell));
        await Expect(() => server.ContainerSlotsForTest(drive2)[0].Extra > 0, 4, "die Zelle bekommt keine Kennung");
        server.StoreForTest(drive2, S(ItemIds.Coil, 9));
        server.StoreForTest(drive2, S(ItemIds.Leather, 40));
        await Seconds(1.5);
        var begun = server.ContainerSlotsForTest(drive2)[0];
        server.PutInContainerForTest(drive2, 0, ItemStack.Empty);
        for (int i = 0; i < 8; i++) server.PutInContainerForTest(drive, i, i == 5 ? begun : S(ItemIds.StorageCell));
        for (int i = 0; i < 3; i++) server.PutInContainerForTest(drive2, i, S(ItemIds.StorageCell));
        await Expect(() => server.ContainerSlotsForTest(drive2)[2].Extra > 0 && server.ContainerSlotsForTest(drive)[7].Extra > 0, 4, "Zellen bekommen keine Kennung");
        server.StoreForTest(drive, S(BlockIds.Stone, 4096));
        ushort birch = Trees.LogOf(TreeKind.Birch);
        foreach (var (id, n) in new (ushort, int)[]
                 {
                     (birch, 300), (Trees.LogOf(TreeKind.Oak), 420), (ItemIds.Bone, 90), (ItemIds.IronPlate, 80), (ItemIds.SteelPlate, 60), (ItemIds.CopperWire, 200), (ItemIds.Glass, 64),
                     (ItemIds.ControlBoard, 12), (ItemIds.Chip, 24), (ItemIds.CircuitBoard, 20), (ItemIds.Coal, 700), (ItemIds.FlaxFibers, 130), (ItemIds.Stick, 240), (BlockIds.Dirt, 500),
                 })
            if (n > 0) server.StoreForTest(drive, S(id, n));
        server.PutInContainerForTest(chest, 0, S(ItemIds.FlintAxe, 1, 12));
        server.PutInContainerForTest(chest, 1, S(ItemIds.FlintKnife, 1, 4));
        server.PutInContainerForTest(charger, 0, S(ItemIds.HandTerminal, 1, 300));
        await Seconds(1.2);
        var lamps = server.ContainerSlotsForTest(drive).Select(Cells.LevelOf).ToArray();
        Note($"Lämpchen der Zellen: {string.Join(" ", lamps)}");
        if (!lamps.Contains(3) || !lamps.Contains(2) || !lamps.Contains(1) || !lamps.Contains(0)) Fail("nicht jeder Füllstand kommt vor");

        await Picture("lager_01_platz", V(-1.2, 0, 0.6), V(-1.6, 0.6, -4));
        await Picture("lager_02_laufwerk", V(-1.5, 0, -2.1), V(-1.5, 0.5, -4));
        await Picture("lager_03_laufwerk_nah", V(-2, 0, -2.7), V(-2, 0.6, -3.6));

        // ---------------- Fertiger bei der Arbeit ----------------
        Note($"Rechenzeit des Lagers: höchstens {server.LongestCellsTickForTest():0.0} ms in einem Takt (Aufbau)");
        server.OrderForTest(crafter, BlockIds.Chest, 40);
        await Expect(() => server.BusyCraftersForTest() == 2, 6, "nicht beide Fertiger arbeiten");
        var seen = new HashSet<Vector3>();
        Look(V(0.5, 0, -2.0), V(0.5, 0.55, -4));
        for (int i = 0; i < 24; i++)
        {
            await Seconds(0.12);
            if (s.CrafterView.HeadAt(crafter) is { } head) seen.Add(head);
            if (i is 8 or 14) Shot($"lager_04_fertiger_{(i == 8 ? "a" : "b")}");
        }
        if (seen.Count < 8) Fail($"das Portal des Fertigers fährt nicht ({seen.Count} Stellungen)");
        if (s.CrafterView.PiecesAt(crafter) + s.CrafterView.PiecesAt(crafter2) == 0) Fail("auf der Werkplatte liegt nichts");
        await Picture("lager_05_fertiger_nah", V(0.6, 0, -2.6), V(0.1, 0.6, -4));

        // ---------------- Fenster ----------------
        async Task Window(BlockPos p, ContainerKind kind, string name)
        {
            s.Client.UseBlock(p);
            await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { } c && c.Kind == kind && c.Pos == p, 4, $"Fenster: {name}");
            await Seconds(0.9);
            Note($"{name}: {s.Client.Container!.Info.Replace("\n", " / ")}, Maßstab {s.InventoryScreen.FrameForProbe.Scale:0.00}");
            Shot($"lager_fenster_{name}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        await Window(crafter, ContainerKind.Crafter, "fertiger");
        await Window(drive, ContainerKind.CellDrive, "laufwerk");

        for (int i = 9; i < 14; i++) server.SetSlotForTest("Probe", i, S(ItemIds.Stick, 10 * (i - 8)));
        var size = DisplayServer.WindowGetSize();
        DisplayServer.WindowSetSize(new Vector2I(1280, 720));
        await Seconds(0.5);
        s.Client.UseBlock(board);
        await Until(() => s.Client.Terminal is not null && s.InventoryScreen.IsOpen, 4, "Lagerfenster");
        await Expect(() => s.Client.Crafting is { Cells: 11, Crafters: 2 }, 3, "Zellen und Fertiger im Lagerfenster");
        await Seconds(0.8);
        // Das Lagerfenster ist seit jeher breiter als der Platz neben der Gegenstandsliste und wird kleiner gezeichnet; „Herstellbar“ darf es nicht noch kleiner machen
        float Fits(string what)
        {
            var (rect, scale) = s.InventoryScreen.FrameForProbe;
            var view = GetViewport().GetVisibleRect().Size;
            Note($"{what}: Bild {view.X:0} × {view.Y:0}, Fenster {rect.Position:0} bis {rect.End:0}, Maßstab {scale:0.00}");
            if (rect.Position.X < 0 || rect.Position.Y < 0 || rect.End.X > view.X || rect.End.Y > view.Y) Fail($"{what} ragt aus dem Bild");
            return scale;
        }
        float stockScale = Fits("Lagerfenster „Vorrätig“");
        Shot("lager_fenster_vorraetig");
        Note($"Rechenzeit des Lagers: höchstens {server.LongestCellsTickForTest():0.0} ms in einem Takt (zwei Fertiger, ein Auftrag)");
        s.InventoryScreen.ShowCraftable(true);
        await Expect(() => s.Client.Craftable is { Length: > 20 }, 5, "die Liste „Herstellbar“ kommt nicht");
        Note($"Rechenzeit des Lagers: höchstens {server.LongestCellsTickForTest():0.0} ms in einem Takt (Liste „Herstellbar“)");
        await Seconds(1);
        s.Client.Craft(CraftAction.Order, Cells.Drive, 3);
        s.Client.Craft(CraftAction.Order, ItemIds.HandTerminal, 2);
        s.Client.Craft(CraftAction.Keep, ItemIds.WaxSheet, 48);
        s.InventoryScreen.SelectCraft(BlockIds.StoragePipe, 8);
        await Expect(() => s.InventoryScreen.CraftingForProbe is { Crafts: true, Orders: >= 3 }, 4, "Aufträge fehlen in der Liste");
        await Expect(() => s.Client.Crafting is { Asked: BlockIds.StoragePipe, Most: > 0 }, 4, "Antwort, wie viele gehen");
        await Seconds(1.5);
        if (Fits("Lagerfenster „Herstellbar“") < stockScale - 0.01f) Fail("„Herstellbar“ macht das Fenster kleiner");
        Shot("lager_fenster_herstellbar");
        s.InventoryScreen.SendOrder(CraftAction.Order);
        await Expect(() => s.Client.Crafting.Orders.Any(o => o.Item == BlockIds.StoragePipe), 3, "Auftrag aus dem Fenster kommt nicht an");
        foreach (var o in s.Client.Crafting.Orders) Note($"Auftrag: {ItemRegistry.Get(o.Item).Name} {o.Have}/{o.Wanted} {(o.Keep ? "Vorrat " : "")}{o.Info}");
        s.InventoryScreen.SearchTerminalForProbe("hand");
        await Seconds(0.8);
        Shot("lager_fenster_suche");
        s.InventoryScreen.SearchTerminalForProbe("");
        DisplayServer.WindowSetSize(size);
        await Seconds(0.6);
        Shot("lager_fenster_herstellbar_gross");
        s.SetInventoryOpen(false);
        await Seconds(0.4);
        Charge();
        Note($"Rechenzeit des Lagers: höchstens {server.LongestCellsTickForTest():0.0} ms in einem Takt; {server.StateForTest("Probe")}");
        await Expect(() => server.StoredForTest(board, BlockIds.StoragePipe) >= 8, 90, "der Auftrag aus dem Fenster wird nicht fertig");
        foreach (var o in server.OrdersForTest()) Note($"noch offen: {ItemRegistry.Get(o.Item).Name} {o.Done}/{o.Wanted} {o.Info}");
        Note($"Rechenzeit des Lagers: höchstens {server.LongestCellsTickForTest():0.0} ms in einem Takt; {server.StateForTest("Probe")}");

        // ---------------- in der Hand und am Boden ----------------
        server.ClearInventoryForTest("Probe");
        ushort[] hand = [ItemIds.HandTerminal, ItemIds.StorageCell, Cells.Drive, Cells.Crafter];
        for (int i = 0; i < hand.Length; i++) server.SetSlotForTest("Probe", i, S(hand[i]));
        await Until(() => s.Client.Inventory[3].Id == Cells.Crafter, 4, "Geräte im Gepäck");
        Look(V(0, 0, 7), V(0, 1.2, -4));
        for (int i = 0; i < hand.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.8);
            Shot($"lager_hand_{i + 1}");
        }

        // Handterminal: aus der Ferne ans Funkbrett
        Charge();
        s.Client.SelectSlot(0);
        await Seconds(0.3);
        s.Client.OpenHandTerminal();
        await Expect(() => s.Client.Terminal is { Entries.Length: > 10 } && s.InventoryScreen.IsOpen, 5, "Handterminal öffnet das Lager nicht");
        if (s.InventoryScreen.CraftingForProbe.Crafts) Fail("ein neu geöffnetes Lager zeigt nicht zuerst den Vorrat");
        await Seconds(1.2);
        Shot("lager_fenster_handterminal");
        await Expect(() => s.Client.Inventory[0].Data > 0, 4, "Handterminal verbraucht keine Ladung");
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        // ---------------- von hinten, bei Nacht, ohne Strom ----------------
        server.SetBlocks([.. from x in Enumerable.Range(-6, 11) from y in Enumerable.Range(0, 3) select (P(x, y, -5), BlockIds.Air)]);
        await Picture("lager_06_rueckseite", V(-0.6, 0, -6.6), V(-0.6, 0.5, -4));
        Charge();
        await SetHour(0);
        await Picture("lager_07_nacht", V(-0.8, 0, -1), V(-0.8, 0.5, -4), 1.2);
        await SetHour(12);
        Charge(0);
        await Expect(() => !Modern.IsOn(At(drive)) && !Modern.IsOn(At(crafter)), 6, "ohne Strom gehen die Geräte nicht aus");
        await Picture("lager_08_ohne_strom", V(-0.8, 0, -1), V(-0.8, 0.5, -4), 1.2);
        if (server.OrdersForTest().Length == 0) Fail("die Aufträge sind weg");
        server.ClearInventoryForTest("Probe");
        // ohne Fertiger verfallen die Aufträge: Der nächste Lauf fängt sauber an
        server.SetBlocks((crafter, BlockIds.Air), (crafter2, BlockIds.Air));
        await Expect(() => server.OrdersForTest().Length == 0, 6, "Aufträge ohne Fertiger bleiben liegen");
    }
}
