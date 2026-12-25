using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Bauen und Einrichten: Regal, Vitrine, Werkzeugwand, Schrank, Schild. Eine Vorratskammer mit vollen Regalen, bei Tag und bei Lampe, zuletzt
/// alles in der Hand und im Fach.
/// </summary>
public partial class Probe
{
    private async Task ShelvesLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        if (Only?.Contains("ShelvesHand") == true) { await ShelvesHand(s, feet); return; } // --only=ShelvesLook,ShelvesHand: nur die Handbilder
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.8) => BuildingShot(s, name, from, to, wait);
        ushort ByKey(string key) => ItemRegistry.All.First(d => d.Key == key).Id;
        void Fill(BlockPos p, params (ushort Item, int Count)[] goods)
        {
            for (int i = 0; i < goods.Length; i++)
                if (goods[i].Item != 0) server.PutInContainerForTest(p, i, new ItemStack(goods[i].Item, goods[i].Count));
        }

        // ---------------- Vorratskammer: innen x −8…−3, z −8…−4, nach Süden offen ----------------
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -9; x <= -2; x++)
        for (int z = -9; z <= -4; z++)
        {
            b[P(x, -1, z)] = BlockIds.Granite;
            b[P(x, 3, z)] = BlockIds.Planks;
            if (x is -9 or -2 || z == -9)
                for (int y = 0; y < 3; y++) b[P(x, y, z)] = BlockIds.WattleDaub;
        }
        // Rückwand: unten stehende, darüber hängende Bretterregale; links Steckregale
        for (int x = -7; x <= -4; x++)
        {
            b[P(x, 0, -8)] = (ushort)(Shelves.Board + 4);
            b[P(x, 1, -8)] = Shelves.Board;
        }
        for (int z = -7; z <= -6; z++) b[P(-8, 1, z)] = (ushort)(Shelves.Branch + 3);
        b[P(-8, 0, -5)] = (ushort)(Shelves.Branch + 7);
        b[P(-3, 1, -6)] = (ushort)(Shelves.Board + 1);
        b[P(-3, 0, -5)] = (ushort)(Shelves.Branch + 5);
        // drei Fackeln an den Wänden, sonst sieht man im Schatten nur die Hälfte
        b[P(-8, 2, -5)] = Lamps.WallTorch(BlockIds.Torch, 3);
        b[P(-3, 2, -7)] = Lamps.WallTorch(BlockIds.Torch, 1);
        b[P(-6, 2, -8)] = Lamps.WallTorch(BlockIds.Torch, 0);
        // ---------------- Werkstatt: innen x 3…8, z −12…−9, nach Süden offen ----------------
        for (int x = 2; x <= 9; x++)
        for (int z = -13; z <= -9; z++)
        {
            b[P(x, -1, z)] = BlockIds.Granite;
            b[P(x, 3, z)] = BlockIds.Planks;
            if (x is 2 or 9 || z == -13)
                for (int y = 0; y < 3; y++) b[P(x, y, z)] = z == -13 ? BlockIds.Granite : BlockIds.Planks;
        }
        for (int x = 4; x <= 6; x++) b[P(x, 1, -12)] = Shelves.ToolWall;
        b[P(5, 2, -12)] = Shelves.ToolWall;
        b[P(3, 1, -11)] = (ushort)(Shelves.ToolWall + 3);
        b[P(7, 2, -12)] = Lamps.WallTorch(BlockIds.Torch, 0);
        b[P(3, 2, -10)] = Lamps.WallTorch(BlockIds.Torch, 3);
        // Schilder: neben der Tür, über dem Vorrat, auf Pfosten gerade und schräg (das über der Tür setzt die Probe von Hand)
        b[P(2, 1, -8)] = Shelves.Sign;
        b[P(-5, 2, -8)] = Shelves.Sign;
        b[P(0, 0, -2)] = (ushort)(Shelves.Sign + 4);
        b[P(-2, 0, -2)] = (ushort)(Shelves.Sign + 5);
        b[P(2, 0, -2)] = (ushort)(Shelves.Sign + 4);
        // ---------------- Stube: innen x 11…15, z −8…−4 ----------------
        for (int x = 10; x <= 16; x++)
        for (int z = -9; z <= -4; z++)
        {
            b[P(x, -1, z)] = BlockIds.Planks;
            b[P(x, 3, z)] = BlockIds.Planks;
            if (x is 10 or 16 || z == -9)
                for (int y = 0; y < 3; y++) b[P(x, y, z)] = BlockIds.WattleDaub;
        }
        b[P(12, 0, -8)] = b[P(12, 1, -8)] = Shelves.Cupboard;
        b[P(13, 0, -8)] = Shelves.Cupboard;
        b[P(11, 0, -6)] = (ushort)(Shelves.Showcase + 3);
        b[P(14, 0, -5)] = Shelves.Showcase;
        b[P(15, 0, -5)] = Shelves.Showcase;
        b[P(14, 2, -8)] = Lamps.WallTorch(BlockIds.Torch, 0);
        b[P(11, 2, -5)] = Lamps.WallTorch(BlockIds.Torch, 3);
        // frei auf der Wiese: beide stehend, von hinten zu sehen
        b[P(3, 0, -4)] = (ushort)(Shelves.Board + 4);
        b[P(5, 0, -4)] = b[P(6, 0, -4)] = (ushort)(Shelves.Branch + 4);
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => At(P(-4, 1, -8)) == Shelves.Board && At(P(6, 0, -4)) == Shelves.Branch + 4, 10, "Regale stehen");
        await Seconds(0.6);
        await Picture("regal_00_leer", V(-5.5, 0, -3), V(-5.5, 1, -8));

        ushort crock = ItemIds.Crock, sealedCrock = ItemIds.SealedCrock0, bread = ItemIds.Loaf, cheese = ItemIds.Cheese, pot = ItemIds.CookingPot, bowl = ItemIds.Bowl;
        ushort copper = Metals.Ingot(Metal.Copper), iron = Metals.Ingot(Metal.Iron);
        Fill(P(-7, 1, -8), (crock, 1), (crock, 1), (sealedCrock, 1), (bread, 4), (bread, 3), (bread, 1));
        Fill(P(-6, 1, -8), (sealedCrock, 1), (sealedCrock, 1), (crock, 1), (cheese, 4), (cheese, 2), (ItemIds.SmokedCheese, 1));
        Fill(P(-5, 1, -8), (pot, 1), (bowl, 1), (ItemIds.CupMead, 1), (ItemIds.SmokedHam, 2), (ItemIds.Honeycomb, 4), (ItemIds.Egg, 4));
        Fill(P(-4, 1, -8), (BlockIds.OilLamp, 1), (BlockIds.Vessel, 1), (ItemIds.OilLampEmpty, 1), (copper, 4), (iron, 3), (ItemIds.GoldIngot, 1));
        Fill(P(-7, 0, -8), (ItemIds.Pumpkin, 1), (ItemIds.Pumpkin, 1), (ItemIds.Carrot, 4), (BlockIds.Barrel, 1), (BlockIds.Chest, 1), (BlockIds.Granite, 1));
        Fill(P(-6, 0, -8), (ItemIds.Wheat, 4), (ItemIds.Flour, 4), (ItemIds.Salt, 3), (BlockIds.Vessel, 1), (BlockIds.Vessel, 1), (0, 0));
        Fill(P(-5, 0, -8), (ItemIds.Brick, 4), (ItemIds.Linen, 4), (ItemIds.Cordage, 2), (ItemIds.Firewood, 4), (ItemIds.Stick, 4), (ItemIds.Charcoal, 4));
        Fill(P(-4, 0, -8), (ItemIds.Bucket, 1), (0, 0), (ItemIds.BucketWater, 1), (0, 0), (BlockIds.Torch, 1), (0, 0));
        Fill(P(6, 0, -4), (Lamps.ByKey("iron_lantern").First, 1), (BlockIds.OilLamp, 1), (Lamps.ByKey("candelabrum").First, 1), (Lamps.ByKey("candle").First, 1), (ItemIds.FlintAxe, 1), (0, 0));
        Fill(P(-8, 1, -7), (bowl, 1), (pot, 1), (crock, 1), (ItemIds.Berries, 4), (0, 0), (bread, 2));
        Fill(P(-8, 1, -6), (crock, 1), (0, 0), (bread, 1), (ItemIds.Flint, 4), (ItemIds.Bone, 3), (ItemIds.Hide, 2));
        Fill(P(-8, 0, -5), (cheese, 1), (crock, 1), (0, 0), (BlockIds.Vessel, 1), (0, 0), (ItemIds.Egg, 1));
        Fill(P(-3, 1, -6), (crock, 1), (crock, 1), (crock, 1), (bread, 4), (cheese, 4), (iron, 4));
        Fill(P(3, 0, -4), (crock, 1), (bread, 4), (pot, 1), (BlockIds.Vessel, 1), (0, 0), (cheese, 3));
        Fill(P(5, 0, -4), (bowl, 1), (0, 0), (crock, 1), (bread, 2), (ItemIds.Hide, 1), (0, 0));
        await Until(() => s.DisplayView.PartsAt(P(-7, 1, -8)) == 6 && s.DisplayView.PartsAt(P(5, 0, -4)) == 4, 4, "Waren sind zu sehen");
        await Seconds(0.4);

        await Picture("regal_01_kammer", V(-5.5, 0, -2.2), V(-5.5, 1, -8), 1);
        await Picture("regal_02_bretter_nah", V(-6, 0, -6.2), V(-6, 1.4, -8));
        await Picture("regal_03_bretter_rechts", V(-4.6, 0, -6.2), V(-4.6, 1.3, -8));
        await Picture("regal_04_unten", V(-5.5, 0, -6), V(-5.5, 0.4, -8));
        await Picture("regal_05_aeste", V(-6.2, 0, -5.6), V(-8, 1.2, -6.4));
        await Picture("regal_06_schraeg", V(-3.6, 0, -6.6), V(-7, 1.2, -8));
        await Picture("regal_07_frei", V(4.5, 0, -1.6), V(4.5, 0.4, -4));
        await Picture("regal_09_lampen_aus", V(5.9, 0, -2.6), V(5.9, 0.6, -4.2));
        await Picture("regal_08_frei_hinten", V(4.2, 0, -7), V(4.6, 0.4, -4));

        // ---------------- Werkstatt ----------------
        Fill(P(4, 1, -12), (ItemIds.FlintAxe, 1), (ByKey("bronze_pickaxe"), 1), (ItemIds.FlintKnife, 1), (ItemIds.FlintShovel, 1));
        Fill(P(5, 1, -12), (ByKey("iron_axe"), 1), (ByKey("iron_pickaxe"), 1), (ByKey("iron_hammer"), 1), (ByKey("iron_sword"), 1));
        Fill(P(6, 1, -12), (ByKey("steel_round_shield"), 1), (ByKey("wood_buckler"), 1), (ByKey("steel_halberd"), 1), (ByKey("flat_bow"), 1));
        Fill(P(5, 2, -12), (ByKey("bronze_tower_shield"), 1), (ByKey("bronze_axe"), 1), (ByKey("copper_mace"), 1), (ByKey("stick_rod"), 1));
        Fill(P(3, 1, -11), (ByKey("bronze_heavy_tongs"), 1), (0, 0), (0, 0), (ItemIds.FlintSpear, 1));
        await Until(() => s.DisplayView.PartsAt(P(5, 2, -12)) == 4, 4, "Werkzeug hängt");
        await Seconds(0.4);
        await Picture("werkstatt_01", V(5.4, 0, -8.6), V(5, 1.5, -12));
        await Picture("werkstatt_02_nah", V(4.6, 0, -10.2), V(4.6, 1.5, -12));
        await Picture("werkstatt_03_schilde", V(6, 0, -10.2), V(5.8, 1.9, -12));
        await Picture("werkstatt_04_seite", V(6.6, 0, -11), V(4, 1.5, -12.2));

        // ---------------- Stube ----------------
        Fill(P(13, 0, -8), (crock, 1), (bread, 9), (cheese, 5), (ItemIds.Linen, 12), (copper, 20), (iron, 8), (ItemIds.Egg, 3));
        Fill(P(12, 0, -8), (bowl, 4), (pot, 1), (ItemIds.Linen, 3));
        Fill(P(11, 0, -6), (ItemIds.GoldIngot, 1), (ByKey("steel_round_shield"), 1), (ItemIds.Quartz, 1), (Lamps.ByKey("candelabrum").First, 1));
        Fill(P(14, 0, -5), (0, 0), (0, 0), (ByKey("steel_sword"), 1), (0, 0));
        Fill(P(15, 0, -5), (BlockIds.Vessel, 1), (ItemIds.OilLampEmpty, 1), (0, 0), (ItemIds.GoldIngot, 1));
        await Until(() => s.DisplayView.PartsAt(P(11, 0, -6)) == 4, 4, "Vitrine ist gefüllt");
        await Seconds(0.4);
        await Picture("stube_01", V(13, 0, -2.6), V(13, 0.9, -8));
        await Picture("stube_02_schrank", V(12.6, 0, -5.4), V(12.5, 0.9, -8));
        await Picture("stube_03_vitrine", V(12.6, 0, -6.2), V(11, 0.6, -6));
        await Picture("stube_04_vitrinen", V(14.4, 0, -3.2), V(14.5, 0.6, -5));
        await Picture("stube_04b_vitrine_oben", V(12, 0, -7), V(11, 0.4, -6));
        s.Player.Teleport(V(13, 0, -6));
        await Seconds(0.3);
        s.Client.UseBlock(P(13, 0, -8));
        await Until(() => Modern.IsOn(At(P(13, 0, -8))) && s.DisplayView.PartsAt(P(13, 0, -8)) == 6, 4, "Schrank steht offen");
        await Seconds(0.5);
        Shot("stube_05_fenster");
        s.SetInventoryOpen(false);
        await Until(() => !Modern.IsOn(At(P(13, 0, -8))), 4, "Schrank ist wieder zu");
        // offen ohne Fenster davor, wie ihn ein Mitspieler sieht
        server.SetBlocks((P(12, 0, -8), (ushort)(Shelves.Cupboard + 4)), (P(13, 0, -8), (ushort)(Shelves.Cupboard + 4)));
        await Until(() => s.DisplayView.PartsAt(P(13, 0, -8)) == 6 && s.DisplayView.PartsAt(P(12, 0, -8)) == 3, 4, "Inhalt der offenen Schränke");
        await Picture("stube_06_offen", V(13.2, 0, -5.2), V(12.6, 0.6, -8));
        await Picture("stube_07_offen_seite", V(14.6, 0, -6.2), V(12.8, 0.6, -8));
        server.SetBlocks((P(12, 0, -8), Shelves.Cupboard), (P(13, 0, -8), Shelves.Cupboard));

        // ---------------- Schild: setzen, schreiben, abbrechen, lesen ----------------
        // Enter nimmt ein Textfeld als eingebaute Aktion an, und die gilt nur für die Tastatur, nicht für das Gerät des Probelaufs
        int keyboard = Godot.InputMap.ActionGetEvents("ui_text_submit")[0].Device;
        var over = P(5, 3, -8);
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(Shelves.Sign, 4));
        s.Client.SelectSlot(0);
        await Until(() => s.Client.Inventory[0].Id == Shelves.Sign, 3, "Schilder in der Hand");
        await BuildingShot(s, "schild_00_vorher", V(5, 0, -5.6), V(5, 3.5, -8.5));
        s.Client.RequestPlace(over, 4);
        await Until(() => s.SignWindow.IsOpen && At(over) == Shelves.Sign, 3, "das Schild hängt, das Fenster ist offen");
        await TypeText("Schmiede"); // mit dem e, das sonst das Inventar öffnet
        await Seconds(0.2);
        Shot("schild_01_fenster");
        await Tap(Godot.Key.E); // öffnet sonst das Inventar
        await Until(() => !s.InventoryScreen.IsOpen, 1, "beim Schreiben geht kein anderes Fenster auf");
        for (int i = 0; i < Signs.Lines; i++)
        {
            foreach (bool down in new[] { true, false })
                Godot.Input.ParseInputEvent(new Godot.InputEventKey { Device = keyboard, PhysicalKeycode = Godot.Key.Enter, Keycode = Godot.Key.Enter, Pressed = down });
            await Seconds(0.1);
        }
        await Until(() => !s.SignWindow.IsOpen && s.SignView.TextAt(over) == "Schmiede", 3, "Enter in der letzten Zeile: es steht auf dem Schild");
        s.Client.UseBlock(over);
        await Until(() => s.SignWindow.IsOpen, 3, "Rechtsklick öffnet es wieder");
        await TypeText(" weg");
        await Tap(Godot.Key.Escape);
        await Until(() => !s.SignWindow.IsOpen, 2, "Escape schließt");
        await Seconds(0.5);
        await Until(() => s.SignView.TextAt(over) == "Schmiede", 1, "Escape lässt den alten Text stehen");

        async Task Write(BlockPos p, Vec3d from, string text)
        {
            s.Player.Teleport(from);
            await Seconds(0.4);
            s.Client.EditSign(p, text);
            await Until(() => s.SignView.TextAt(p) == text, 3, $"Schild „{text.Replace('\n', ' ')}“");
        }
        await Write(P(2, 1, -8), V(2, 0, -6), "Werkzeug\nbitte zurück\nan die Wand!");
        await Write(P(-5, 2, -8), V(-5, 0, -6), "Käse");
        await Write(P(0, 0, -2), V(0, 0, 0), "WWWWWWWWWWWWWWWW\nDonaudampfschiff\nÄpfel, Öl, Übung\nvierte Zeile g");
        await Write(P(-2, 0, -2), V(-2, 0, 0), "Zum\nVorrat");
        await Write(P(2, 0, -2), V(2, 0, 0), "Zur Schmiede\ngeradeaus");
        server.ClearInventoryForTest("Probe");
        await Picture("schild_02_schmiede_nah", V(5, 0, -5.8), V(5, 3.4, -8.5));
        await Picture("schild_03_zehn_bloecke", V(5, 0, 1.8), V(5, 2.6, -8.5));
        await Picture("schild_04_tuer", V(2.6, 0, -6.4), V(2.1, 1.5, -8.5));
        await Picture("schild_05_pfosten", V(0, 0, 0.6), V(0, 0.7, -2));
        await Picture("schild_06_voll_nah", V(0, 0, -0.6), V(0, 0.65, -2));
        await Picture("schild_07_hinten", V(0.6, 0, -4), V(0, 0.6, -2));
        await Picture("schild_08_schraeg", V(-0.6, 0, -0.4), V(-2, 0.7, -2));

        // ---------------- Bei Lampenlicht ----------------
        s.Client.SendChat("/zeit 23");
        await Seconds(1.5);
        await Picture("nacht_01_kammer", V(-5.5, 0, -4.4), V(-5.5, 1.2, -8), 1);
        await Picture("nacht_02_werkstatt", V(5.4, 0, -8.8), V(5, 1.5, -12));
        await Picture("nacht_03_stube", V(13.4, 0, -3.8), V(12.4, 0.8, -8));
        await Picture("nacht_04_schild", V(-5, 0, -6.2), V(-5, 2.4, -8));
        await Picture("nacht_05_schmiede", V(5, 0, -5.8), V(5, 3, -8.5));
        s.Client.SendChat("/zeit 11");
        await Seconds(1);

        // ---------------- Hinstellen und nehmen, mit echten Klicks nach dem Blick ----------------
        var shelf = P(-4, 0, -8);
        int slot = Shelves.ShelfPlaces - 1;
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(cheese, 3));
        s.Client.SelectSlot(0);
        await Until(() => s.Client.Inventory[0].Id == cheese, 3, "Käse in der Hand");
        await BuildingShot(s, "regal_10_vorher", V(-4, 0, -6.6), V(-3.7, 0.22, -8.2));
        foreach (bool down in new[] { true, false })
            Godot.Input.ParseInputEvent(new Godot.InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = Godot.MouseButton.Right, Pressed = down });
        await Until(() => server.ContainerSlotsForTest(shelf)[slot].Id == cheese, 3, "der Käse steht unten rechts");
        await Seconds(0.5);
        Shot("regal_11_hingestellt");

        await ShelvesHand(s, feet);
    }

    /// <summary>Alle Ablagen in der eigenen Hand und im Fach, danach in der Hand eines Mitspielers.</summary>
    private async Task ShelvesHand(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        s.Player.Teleport(new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 6.5));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        ushort[] items = [Shelves.Branch, Shelves.Board, Shelves.ToolWall, Shelves.Cupboard, Shelves.Showcase, Shelves.Sign];
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 4));
        await Until(() => items.Select((id, i) => s.Client.Inventory[i].Id == id).All(ok => ok), 4, "Ablagen im Gepäck");
        for (int i = 0; i < items.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.7);
            Shot($"ablage_hand_{i + 1:00}");
        }
        server.ClearInventoryForTest("Probe");

        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            var spot = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 3.5);
            var from = bernd.StartPosition;
            // in kleinen Schritten hin (der Server lehnt große Sprünge ab), Blick zur Kamera (+Z)
            int steps = 10 + (int)Math.Sqrt((spot.X - from.X) * (spot.X - from.X) + (spot.Z - from.Z) * (spot.Z - from.Z));
            for (int k = 1; k <= steps; k++)
            {
                bernd.SendMove(from + (spot - from) * (k / (double)steps), MathF.PI, 0);
                await Seconds(0.05);
            }
            LookFrom(s, spot + new Vec3d(0.7, 0, 1.7), spot + new Vec3d(-0.2, 0.9, 0));
            bernd.SelectSlot(0);
            for (int i = 0; i < items.Length; i++)
            {
                ushort item = items[i];
                server.SetSlotForTest("Bernd", 0, new ItemStack(item, 1));
                await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == item, 4, "Bernd zeigt " + ItemRegistry.Get(item).Name);
                await Seconds(0.5);
                Shot($"ablage_mitspieler_{i + 1:00}");
            }
        }
        finally { GetTree().ProcessFrame -= PollBernd; }
    }
}
