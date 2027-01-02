using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Regal und Schrank aus Teilen frei einräumen (Schritt „ShelfSpace“, Bilder <c>regal_…</c>): gemischte Regale aus der Nähe, dann mit echten Klicks und Tasten stellen, drehen und nehmen.</summary>
public partial class Probe
{
    private async Task ShelfSpace(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 9, 4);
        BlockPos At(int x, int up = 0) => new(cx + x, y + up, cz);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        ushort Hung(ushort item) => item; // Rücken nach Norden, an der Wand
        await ClutterSet(s, [.. from x in Enumerable.Range(-8, 3) from up in Enumerable.Range(0, 3) select (At(x, up), Hung(Shelves.Board)), // Küche
            .. from x in Enumerable.Range(-4, 2) from up in Enumerable.Range(0, 2) select (At(x, up), Hung(Shelves.Board)), // Vorrat
            (At(-1), Cabinets.Make(2, CabinetPart.Bottom, 0, CabinetDoors.Glass)), (At(-1, 1), Cabinets.Make(2, CabinetPart.Top, 0, CabinetDoors.Glass)),
            (At(0), Cabinets.Make(2, CabinetPart.Bottom, 0, CabinetDoors.GlassOpen)), (At(0, 1), Cabinets.Make(2, CabinetPart.Top, 0, CabinetDoors.GlassOpen)),
            .. from x in Enumerable.Range(2, 2) select (At(x, 1), Hung(Shelves.Branch)), .. from x in Enumerable.Range(2, 2) select (At(x), (ushort)(Shelves.Branch + 4)), // große Stücke
            (At(5, 1), Hung(Shelves.Board)), (At(7), (ushort)(Shelves.Board + 4))], "Möbel");

        void Put(BlockPos at, ushort item, int count, int board, double x, double z, int turn = 0) => PutStack(at, new ItemStack(item, count), board, x, z, turn);
        void PutStack(BlockPos at, ItemStack goods, int board, double x, double z, int turn = 0)
        {
            if (server.PutOnShelfForTest(at, goods, ShelfSpot.At(board, x, z, turn)) == 0) Note($"{ItemRegistry.Get(goods.Id).Name}: kein Platz auf Boden {board} bei {x}, {z} in {at}");
        }

        // Küchenregal: jeder Boden ein wenig anders
        foreach (var (k, up) in from k in Enumerable.Range(0, 3) from up in Enumerable.Range(0, 3) select (k, up))
        {
            var at = At(-8 + k, up);
            int n = k + up * 3;
            Put(at, ItemIds.CookingPot, 1, 1, 3 + n % 3, 4, n * 3);
            Put(at, ItemIds.Loaf, 1 + n % 4, 1, 8 + n % 2, 4, n % 5 - 2 & 15);
            Put(at, ItemIds.Cup, 1, 1, 13, 3 + n % 3);
            Put(at, ItemIds.Bowl, 1, 0, 3, 4);
            Put(at, ItemIds.Cheese, 1 + n % 3, 0, 7, 5, 1);
            Put(at, ItemIds.Carrot, 4, 0, 10.5, 3, 14);
            Put(at, n % 2 == 0 ? ItemIds.BucketMilk : BlockIds.OilLamp, 1, 0, 14, 5);
            Put(at, ItemIds.Egg, 2, 0, 10, 7);
        }
        // Vorrat: Gläser dicht an dicht
        ItemStack[] jars = [PvJar(PreserveIds.JarClosed, CanState.Good, PvBerries), PvJar(PreserveIds.JarClosed, CanState.Good, PvCarrots), PvJar(PreserveIds.JarClosed, CanState.Good, PvMixed), PvJar(PreserveIds.CanSealed, CanState.Good, PvBerries)];
        foreach (var (k, up) in from k in Enumerable.Range(0, 2) from up in Enumerable.Range(0, 2) select (k, up))
            for (int i = 0; i < Shelves.ShelfMost; i++) server.PutOnShelfForTest(At(-4 + k, up), jars[(i + k + up) % jars.Length].WithCount(2), ShelfSpot.At(i % 2, 1 + i / 2 * 3, 4, 0));
        // Schrank mit Glastüren: gemischt, auch gedreht, bis an die Türen
        foreach (var (x, up) in from x in Enumerable.Range(-1, 2) from up in Enumerable.Range(0, 2) select (x, up))
        {
            var at = At(x, up);
            Put(at, WritingIds.BookOf(Dye.Red), 1, 1, 3, 8, 1);
            Put(at, ItemIds.Cup, 1, 1, 8, 8);
            Put(at, ItemIds.Cup, 1, 1, 8, 4);
            Put(at, ItemIds.Honeycomb, 3, 1, 12.5, 5, 2);
            Put(at, ItemIds.CookingPot, 1, 0, 4, 5, 4);
            Put(at, ItemIds.Leather, 4, 0, 9, 5);
            Put(at, ItemIds.GoldIngot, 4, 0, 13, 7, 3);
        }
        // große Stücke
        ushort shield = ItemRegistry.All.First(d => ItemRegistry.Shield(d.Id) is not null).Id;
        ushort[] big = [ItemIds.FlintAxe, ItemIds.FlintSpear, shield, BlockIds.Chest, BlockIds.Planks, BlockIds.Stone, ItemIds.FlintShovel, BlockIds.Vessel];
        int b = 0;
        foreach (var (x, up) in from up in Enumerable.Range(0, 2) from x in Enumerable.Range(2, 2) select (x, up))
            foreach (int board in (int[])[1, 0])
                foreach (double px in (double[])[3, 6.5, 10, 13.5]) Put(At(x, up), big[b++ % big.Length], 1, board, px, 4, b % 3 == 0 ? 1 : 0);
        // gedreht: dasselbe Ding in acht Richtungen
        for (int i = 0; i < 8; i++) Put(At(7), ItemIds.FlintAxe, 1, i < 4 ? 1 : 0, 3 + i % 4 * 3.4, 4, i * 2);

        await Seconds(1.5);
        await FurnishShot(s, Eye(-4, 2.2, 6.6), Eye(-3.6, 1.2, 0), "regal_alles", 74, 1);
        await FurnishShot(s, Eye(-6.5, 1.9, 3), Eye(-6.5, 1.5, 0), "regal_kueche", 56);
        await FurnishShot(s, Eye(-7.1, 1.75, 1.5), Eye(-7.2, 1.35, 0.2), "regal_kueche_nah", 50);
        await FurnishShot(s, Eye(-5.9, 2.4, 1.2), Eye(-6.3, 2.2, 0.2), "regal_kueche_seite", 56);
        await FurnishShot(s, Eye(-3, 1.6, 2), Eye(-3, 1, 0.2), "regal_vorrat", 56);
        await FurnishShot(s, Eye(-0.5, 1.5, 2.2), Eye(0, 1, 0.3), "schrank_glas", 52);
        await FurnishShot(s, Eye(-0.9, 1.9, 1.5), Eye(-0.5, 1.5, 0.3), "schrank_glas_nah", 46);
        await FurnishShot(s, Eye(3, 1.7, 2), Eye(3, 1, 0.2), "regal_gross", 58);
        await FurnishShot(s, Eye(2.9, 0.75, 1.1), Eye(2.6, 0.45, 0.2), "regal_gross_nah", 60);
        await FurnishShot(s, Eye(7.5, 1.3, 1.9), Eye(7.5, 0.5, 0.25), "regal_gedreht", 46);

        await ShelfHands(s, At(5, 1), Eye);
        await CabinetHands(s, At(-1, 1), Eye);
    }

    /// <summary>Schrank mit Glastüren: zu gibt es keinen Umriss, der Klick öffnet; offen stellt er hinein, und die leere Hand schließt an einer freien Stelle.</summary>
    private async Task CabinetHands(GameSession s, BlockPos cabinet, Func<double, double, double, Vec3d> eye)
    {
        var server = s.Server!;
        s.Hud.Visible = true;
        bool hints = GameSettings.HintsShown;
        GameSettings.Set(GameOptions.Hints, 1);
        var feet = eye(-0.5, 0.01, 2);
        await RuinsStand(s, feet);
        void Look(double px, double py, double pz) => LookFrom(s, feet, new Vec3d(cabinet.X + px / 16, cabinet.Y + py / 16, cabinet.Z + pz / 16));
        async Task Click()
        {
            GunMouse(MouseButton.Right, true);
            await Seconds(0.08);
            GunMouse(MouseButton.Right, false);
            await Seconds(0.6);
        }
        int Inside() => s.Client.Displays.TryGetValue(cabinet, out var x) ? x.Count(i => !i.IsEmpty) : 0;
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Loaf, 2));
        await Until(() => s.Client.Inventory[0].Id == ItemIds.Loaf, 5, "Brot in der Hand");
        Look(8, Cabinets.LowBoard + 1, 8.5);
        await Seconds(0.5);
        if (!Cabinets.IsShut(s.Client.World.GetBlock(cabinet)) || s.Player.ShelfGhostShown) Fail("durch geschlossene Türen zeigt sich ein Umriss");
        int had = Inside();
        await Click();
        if (Cabinets.IsShut(s.Client.World.GetBlock(cabinet)) || Inside() != had) Fail("der Klick hat die Türen nicht nur geöffnet");
        if (!s.Player.ShelfGhostShown) Fail("am offenen Schrank fehlt der Umriss");
        Shot("schrank_umriss");
        await Click();
        if (Inside() != had + 1) Fail("das Brot kam nicht in den Schrank");
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.Inventory[0].IsEmpty, 5, "leere Hand");
        bool found = false;
        for (double x = 1.5; x < 15 && !found; x += 0.5)
        {
            Look(x, Cabinets.LowBoard, 9.5);
            await Seconds(0.15);
            found = s.Player.ShelfAim is { Slot: < 0 };
        }
        if (!found) Fail("keine freie Stelle im Schrank");
        await Click();
        if (!Cabinets.IsShut(s.Client.World.GetBlock(cabinet)) || Inside() != had + 1) Fail("an der freien Stelle schließen die Türen nicht");
        Shot("schrank_zu");
        GameSettings.Set(GameOptions.Hints, hints ? 1 : 0);
        s.Hud.Visible = false;
    }

    /// <summary>Mit echten Klicks und Tasten: Umriss ansehen, drehen, stellen, nachdrehen, nehmen, danach dasselbe mit dem Gamepad.</summary>
    private async Task ShelfHands(GameSession s, BlockPos rack, Func<double, double, double, Vec3d> eye)
    {
        var server = s.Server!;
        s.Hud.Visible = true;
        bool hints = GameSettings.HintsShown;
        GameSettings.Set(GameOptions.Hints, 1);
        var feet = eye(5.5, 0.01, 1.9);
        await RuinsStand(s, feet);
        void Look(double px, double py, double pz) => LookFrom(s, feet, new Vec3d(rack.X + px / 16, rack.Y + py / 16, rack.Z + pz / 16));
        async Task Hold(ushort item, int count)
        {
            server.ClearInventoryForTest("Probe");
            if (item != 0) server.SetSlotForTest("Probe", 0, new ItemStack(item, count));
            await Until(() => s.Client.Inventory[0].Id == item, 5, "in der Hand");
            s.Client.SelectSlot(0);
            await Seconds(0.6);
        }
        async Task Click()
        {
            GunMouse(MouseButton.Right, true);
            await Seconds(0.08);
            GunMouse(MouseButton.Right, false);
            await Seconds(0.5);
        }
        List<(ushort Item, ShelfSpot Spot)> There() => !s.Client.Displays.TryGetValue(rack, out var items) || !s.Client.ShelfSpots.TryGetValue(rack, out var spots) ? []
            : [.. items.Select((x, i) => (x, i)).Where(p => !p.x.IsEmpty).Select(p => (p.x.Id, ShelfSpot.Unpack(spots[p.i])!.Value))];

        await Hold(ItemIds.CookingPot, 3);
        Look(5, Shelves.HighBoard, 4);
        await Seconds(0.5);
        if (!s.Player.ShelfGhostShown) Fail("kein Umriss vor dem Ablegen");
        Shot("regal_umriss");
        for (int i = 0; i < 3; i++)
        {
            await Tap(Key.F);
            await Seconds(0.15);
        }
        Shot("regal_umriss_gedreht");
        var want = s.Player.ShelfAim?.Plan?.Spot;
        await Click();
        if (want is null || !There().Contains((ItemIds.CookingPot, want.Value)) || want.Value.Turn != 3) Fail($"der Topf steht nicht, wo der Umriss war: {want}, da ist {string.Join(", ", There())}");
        // dieselbe Stelle noch einmal: daneben, dort, wo der Umriss hinrückt
        want = s.Player.ShelfAim?.Plan?.Spot;
        Shot("regal_umriss_daneben");
        await Click();
        if (want is null || !There().Contains((ItemIds.CookingPot, want.Value))) Fail($"der zweite Topf steht nicht, wo der Umriss war: {want}, da ist {string.Join(", ", There())}");
        Look(7, Shelves.LowBoard, 4);
        await Seconds(0.4);
        Shot("regal_umriss_unten");
        // zügig einräumen: immer auf dieselbe Stelle
        await Hold(ItemIds.Loaf, 20);
        Look(11, Shelves.LowBoard, 4);
        await Seconds(0.4);
        for (int i = 0; i < 9; i++) await Click();
        int loaves = s.Client.Displays[rack].Where(x => x.Id == ItemIds.Loaf).Sum(x => x.Count);
        if (loaves != 9) Fail($"neun Klicks, aber {loaves} Brote im Regal");
        Shot("regal_brot");
        // leere Hand: das Stück im Blick nachdrehen und nehmen
        await Hold(0, 0);
        var pot = There().First(p => p.Item == ItemIds.CookingPot).Spot;
        Look(pot.Px, Shelves.HighBoard + 1.4, pot.Pz);
        await Seconds(0.5);
        Shot("regal_stueck_im_blick");
        await Tap(Key.F);
        await Seconds(0.5);
        if (There().Any(p => p.Spot == pot)) Fail("der Topf hat sich nicht gedreht");
        Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, Keycode = Key.Shift, PhysicalKeycode = Key.Shift, Pressed = true });
        await Seconds(0.3);
        await Tap(Key.F);
        await Seconds(0.4);
        Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, Keycode = Key.Shift, PhysicalKeycode = Key.Shift, Pressed = false });
        await Seconds(0.3);
        if (!There().Any(p => p.Item == ItemIds.CookingPot && p.Spot.Turn == pot.Turn)) Fail("mit Umschalt dreht er sich nicht zurück");
        int before = There().Count;
        await Click();
        if (There().Count != before - 1 || s.Client.Inventory.CountOf(ItemIds.CookingPot) != 1) Fail("die leere Hand hat nicht genau einen Topf genommen");

        // das Längste, was der Umriss zu rechnen hat: ein großes Stück vor einem vollen Regal, in dem nichts mehr Platz findet
        await Hold(ItemIds.CookingPot, 1);
        var stood = feet;
        feet = eye(-3.4, 0.01, 1.9);
        await RuinsStand(s, feet);
        LookFrom(s, feet, eye(-3.4, 1.1, 0.3));
        await Seconds(0.3);
        if (s.Player.ShelfAim is not { Plan: null }) Fail("vor dem vollen Regal zeigt sich ein Umriss");
        double took = s.Player.TimeShelfPlan(200);
        Note($"ein Umriss ausgerechnet in {took:0.00} ms (volles Regal)");
        if (took > 2) Fail("der Umriss rechnet zu lange");
        feet = stood;
        await RuinsStand(s, feet);

        // Gamepad: derselbe Hinweis mit seinen Zeichen, Steuerkreuz hoch dreht
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.FlintAxe, 1));
        await Until(() => s.Client.Inventory[0].Id == ItemIds.FlintAxe, 5, "das Beil in der Hand");
        await PadHit(JoyButton.DpadUp);
        Look(6, Shelves.HighBoard, 4);
        await Seconds(0.5);
        int turn = s.Player.ShelfAim?.Plan?.Spot.Turn ?? -1;
        await PadHit(JoyButton.DpadUp);
        await Seconds(0.3);
        if (turn < 0 || s.Player.ShelfAim?.Plan?.Spot.Turn != (turn + 1 & 15)) Fail($"das Steuerkreuz dreht nicht: {turn}, danach {s.Player.ShelfAim?.Plan?.Spot.Turn}");
        Shot("regal_gamepad");
        int had = There().Count;
        await PadTrigger(JoyAxis.TriggerLeft);
        await Seconds(0.5);
        if (There().Count != had + 1) Fail("mit dem Gamepad kam das Beil nicht ins Regal");
        await Tap(Key.Shift); // wieder Tastatur

        // im kleinen Fenster und mit großer Oberfläche
        await Hold(ItemIds.Cup, 2);
        Look(6, Shelves.LowBoard, 5);
        await Tap(Key.F);
        await Tap(Key.F);
        await Seconds(0.4);
        var window = s.GetWindow();
        var (size, scale) = (window.Size, GameSettings.Options[GameOptions.UiScale]);
        foreach (var (small, ui) in new (Vector2I, double)[] { (new(1280, 720), 1), (new(1920, 1080), 1.5) })
        {
            window.Size = small;
            GameSettings.Set(GameOptions.UiScale, ui);
            await Seconds(1);
            Shot($"regal_umriss_{small.X}_{ui * 100:0}");
        }
        window.Size = size;
        GameSettings.Set(GameOptions.UiScale, scale);
        GameSettings.Set(GameOptions.Hints, hints ? 1 : 0);
        s.Hud.Visible = false;
    }
}
