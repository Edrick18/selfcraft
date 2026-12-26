using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Behälter wie in Vintage Story: Legenest, Futtertrog, Pochwerk, Lehmbackofen und Rennofen ohne Fenster, mit echten Mausklicks gefüllt und geleert, dazu
/// die Esse mit Umschalt. Von jedem ein Bild mit dem Infofeld, leer, gefüllt und brennend. Am Ende die Fenster mit den neuen Felderzahlen.
/// </summary>
public partial class Probe
{
    private async Task HandFedLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        static ItemStack I(ushort id, int count = 1) => new(id, count);
        ItemStack[] In(BlockPos p) => server.ContainerSlotsForTest(p) ?? [];
        string Look() => s.Hud.LookAtText.Replace("\n", " / ");

        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        // ---------------- Aufbau: unten Nester, Tröge und Pochwerk, daneben die Öfen auf einer Bank, damit man in die Öffnung sieht ----------------
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 24; x++)
        for (int z = -8; z <= 8; z++)
        {
            for (int y = -3; y <= -2; y++) b[P(x, y, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = z is >= -5 and <= -2 ? BlockIds.Planks : Soil.Grass(2);
            for (int y = 0; y <= 8; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        BlockPos nest = P(-12, 0, -4), nestEmpty = P(-13, 0, -4), mill = P(-4, 0, -4), forge = P(-1, 0, -4);
        BlockPos[] troughs = [P(-10, 0, -4), P(-9, 0, -4), P(-8, 0, -4), P(-7, 0, -4)];
        BlockPos[] ovens = [P(2, 1, -4), P(4, 1, -4), P(6, 1, -4)], furnaces = [P(9, 1, -4), P(11, 1, -4), P(13, 1, -4), P(15, 1, -4)];
        for (int x = 1; x <= 16; x++) b[P(x, 0, -4)] = BlockIds.BrickWall;
        b[nest] = b[nestEmpty] = BlockIds.Henbox;
        foreach (var t in troughs) b[t] = BlockIds.Trough;
        b[mill] = BlockIds.StampMill;
        b[mill.Offset(0, 1, 0)] = BlockIds.StampMillTop;
        b[forge] = BlockIds.Forge;
        foreach (var o in ovens) b[o] = BlockIds.ClayOven; // Öffnung nach Süden
        foreach (var f in furnaces) b[f] = BlockIds.Bloomery;
        foreach (var f in furnaces.Skip(1)) b[f.Offset(0, 1, 0)] = BlockIds.BloomeryChimney; // der erste steht ohne Kamin da
        BlockPos chest = P(18, 0, -4), cupboard = P(20, 0, -4), hopper = P(22, 0, -4), cabinet = P(24, 0, -4);
        b[chest] = BlockIds.Chest;
        b[cupboard] = Shelves.Cupboard;
        b[hopper] = BlockIds.Hopper;
        b[cabinet] = BlockIds.IceCabinet;
        b[cabinet.Offset(0, 1, 0)] = BlockIds.IceCabinetTop;
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => s.Client.World.GetBlock(cabinet) == BlockIds.IceCabinet && s.Client.World.GetBlock(nest) == BlockIds.Henbox, 10, "alles steht");
        await Seconds(1);

        async Task At(BlockPos p, double back = 1.75, double up = 0.45)
        {
            LookFrom(s, new Vec3d(p.X + 0.5, feet.Y, p.Z + 0.5 + back), new Vec3d(p.X + 0.5, p.Y + up, p.Z + 0.62));
            await Seconds(0.45);
        }
        void Press(Key key, bool down) => Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, ShiftPressed = down && key == Key.Shift, CtrlPressed = down && key == Key.Ctrl, Pressed = down });
        async Task Click(bool ctrl = false, bool shift = false, double hold = 0.06)
        {
            if (shift) Press(Key.Shift, true);
            if (ctrl) Press(Key.Ctrl, true);
            await Seconds(0.12);
            RightMouse(true);
            await Seconds(hold);
            RightMouse(false);
            await Seconds(0.12);
            if (ctrl) Press(Key.Ctrl, false);
            if (shift) Press(Key.Shift, false);
            await Seconds(0.1);
        }
        async Task Hold(ItemStack stack)
        {
            server.ClearInventoryForTest("Probe");
            if (!stack.IsEmpty) server.SetSlotForTest("Probe", 0, stack);
            s.Client.SelectSlot(0);
            await Until(() => s.Client.Inventory[0].Id == stack.Id && s.Client.Inventory[0].Count == stack.Count && s.Client.Inventory.Selected == 0, 3, "in der Hand");
            await Seconds(0.65); // so lange nimmt die leere Hand nach dem Hineinlegen nichts heraus
        }
        // Bild mit Infofeld; die Zeile muss alles davon nennen
        async Task See(string name, BlockPos p, params string[] says)
        {
            await At(p);
            await Seconds(0.5);
            string line = Look();
            Note($"{name}: {line}");
            foreach (string part in says)
                if (!line.Contains(part)) Fail($"{name}: Im Infofeld fehlt „{part}“");
            Shot("behaelter_" + name);
        }
        Task Near(string name, BlockPos p, double back = 1.1, double height = 0.55, float fov = 40) => Closeup(s,
            () => (s.Renderer.ToLocal(new Vec3d(p.X + 0.5, p.Y + height + 0.35, p.Z + 1 + back)), s.Renderer.ToLocal(new Vec3d(p.X + 0.5, p.Y + height - 0.15, p.Z + 0.6))), "behaelter_" + name, fov);
        void NoWindow(string what)
        {
            if (s.Client.Container is not null) Fail($"{what} öffnet ein Fenster");
        }

        // ---------------- Legenest ----------------
        await See("01_nest_leer", nestEmpty, "Leer");
        await At(nest);
        await Hold(I(ItemIds.FertileEgg, 1));
        await Click();
        await Hold(I(ItemIds.Egg, 4));
        await Click(ctrl: true);
        await Until(() => In(nest).Sum(x => x.Count) == 3 && s.Client.Inventory[0].Count == 2, 3, "drei Eier liegen im Nest, zwei bleiben in der Hand");
        NoWindow("Das Legenest");
        await See("02_nest_eier", nest, "3 Eier, davon 1 befruchtet");
        await Near("02_nest_eier_nah", nest, 0.4, 0.5);
        await Hold(I(ItemIds.Stick, 3));
        await Click();
        await Until(() => In(nest).All(x => x.IsEmpty) && s.Client.Inventory.CountOf(ItemIds.Egg) == 2, 3, "ein Rechtsklick nimmt alle Eier");

        // ---------------- Futtertrog in vier Ständen ----------------
        await At(troughs[1]);
        await Hold(I(ItemIds.Wheat, 2));
        await Click(hold: 0.7); // gehalten legt die Taste weiter nach
        await Until(() => In(troughs[1])[0].Count == 2, 3, "zwei Portionen durch Halten");
        await At(troughs[2]);
        await Hold(I(ItemIds.Wheat, 13));
        await Click(ctrl: true);
        await At(troughs[3]);
        await Click();
        await Click(ctrl: true);
        await Until(() => In(troughs[2])[0].Count == 5 && In(troughs[3])[0].Count == 6, 3, "mit Strg fünf Portionen");
        await Click(ctrl: true);
        await Until(() => In(troughs[3])[0].Count == Chickens.TroughPortions && s.Client.Inventory[0].IsEmpty, 3, "acht Portionen, dann ist er voll");
        NoWindow("Der Trog");
        await See("03_trog_leer", troughs[0], "Leer");
        await See("04_trog_zwei", troughs[1], "2 von 8 Portionen");
        await See("05_trog_fuenf", troughs[2], "5 von 8 Portionen");
        await See("06_trog_voll", troughs[3], "8 von 8 Portionen");
        await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(troughs[1].X + 1, feet.Y + 1.7, troughs[1].Z + 2.9)), s.Renderer.ToLocal(new Vec3d(troughs[1].X + 1, feet.Y + 0.3, troughs[1].Z + 0.5))), "behaelter_07_troege_nah", 50);
        await At(troughs[2]);
        await Hold(ItemStack.Empty);
        await Click();
        await Until(() => In(troughs[2])[0].IsEmpty && s.Client.Inventory.CountOf(ItemIds.Wheat) == 5, 3, "die leere Hand nimmt das Futter heraus");

        // ---------------- Pochwerk ----------------
        await At(mill);
        await Hold(I(ItemIds.Bone, 12));
        await Click();
        await Click(ctrl: true);
        await Until(() => In(mill)[ContainerRules.MachineInSlot].Count == 6, 3, "sechs Knochen im Trog des Pochwerks");
        server.PutInContainerForTest(mill, ContainerRules.MachineOutSlot, I(ItemIds.BoneMeal, 4));
        await Seconds(0.4);
        NoWindow("Das Pochwerk");
        await See("08_pochwerk", mill, "Im Trog: 6", "Fertig: 4");
        await Near("08_pochwerk_nah", mill, 0.7, 0.6, 45);
        await Hold(ItemStack.Empty);
        await At(mill);
        await Click();
        await Until(() => s.Client.Inventory.CountOf(ItemIds.BoneMeal) == 4 && In(mill)[ContainerRules.MachineInSlot].Count == 6, 3, "die leere Hand nimmt zuerst das Mehl");

        // ---------------- Lehmbackofen: leer, gefüllt, brennend, in der Nachhitze ----------------
        await See("09_backofen_leer", ovens[0], "Leer", "Öffnung nach Süden");
        foreach (var oven in ovens.Skip(1))
        {
            await At(oven);
            await Hold(I(ItemIds.Firewood, 6));
            await Click();
            await Click(ctrl: true);
            await Until(() => In(oven)[Baking.FuelSlot].Count == Baking.MaxWood, 3, "sechs Scheite");
            await Hold(I(ItemIds.Dough, 3));
            await Click(hold: 0.7);
            await Hold(I(ItemIds.RawPie));
            await Click();
            await Until(() => In(oven).Skip(Baking.FirstSlot).All(x => !x.IsEmpty), 3, "vier Backplätze belegt");
        }
        NoWindow("Der Backofen");
        await See("10_backofen_gefuellt", ovens[1], "Feuerholz: 6 von 6", "Roh: 3");
        await Near("10_backofen_gefuellt_nah", ovens[1], 0.75, 0.3);
        await At(ovens[2]);
        await Hold(I(BlockIds.Torch));
        RightMouse(true);
        await Seconds(Selfcraft.Core.Server.GameServer.IgniteSeconds(BlockIds.ClayOven) + 0.6);
        RightMouse(false);
        await Until(() => Facings.Base(s.Client.World.GetBlock(ovens[2])) == BlockIds.ClayOvenLit, 3, "der Ofen brennt");
        await Seconds(4);
        await See("11_backofen_brennt", ovens[2], "Das Feuer heizt", "Feuerholz: 5 von 6");
        await Near("11_backofen_brennt_nah", ovens[2], 0.75, 0.3);
        for (int i = 0; i < 2; i++) server.PutInContainerForTest(ovens[1], Baking.FirstSlot + i, new ItemStack(ItemIds.Dough, 1, 0, Baking.Done / 100 * 92));
        server.HeatOvenForTest(ovens[1], 80);
        await Until(() => In(ovens[1]).Count(x => x.Id == ItemIds.Loaf) == 2, 12, "zwei Laibe sind fertig, der Rest backt noch");
        await See("12_backofen_nachhitze", ovens[1], "Die Nachhitze backt", "Fertig: 2", "Backt:");
        await Near("12_backofen_nachhitze_nah", ovens[1], 0.75, 0.3);
        await Hold(ItemStack.Empty);
        await At(ovens[1]);
        await Click();
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Loaf) == 1, 3, "die leere Hand nimmt einen Laib");

        // ---------------- Rennofen: ohne Kamin, gefüllt, brennend, mit Luppen ----------------
        await See("13_rennofen_ohne_kamin", furnaces[0], "Kein Kamin auf dem Ofen.");
        await See("14_rennofen_leer", furnaces[1], "Leer");
        foreach (var furnace in furnaces.Skip(1).Take(2))
        {
            await At(furnace);
            for (int n = 0; n < 2; n++)
            {
                await Hold(I(ItemIds.IronOreChunk, 60));
                await Click(ctrl: true, hold: 3.4); // gehalten: alle Viertelsekunden fünf Brocken
                await Until(() => s.Client.Inventory[0].Count < 60, 3, "Erz im Rennofen");
            }
            await Hold(I(ItemIds.Charcoal, 9));
            await Click(ctrl: true);
            await Click();
            await Click();
            await Until(() => In(furnace)[ContainerRules.FuelSlot].Count == HearthView.FullCoal && s.Client.Inventory[0].Count == 3, 3, "sechs Holzkohle, mehr nimmt er nicht");
        }
        int ore = In(furnaces[1])[ContainerRules.InputSlot].Count + In(furnaces[1])[3].Count + In(furnaces[1])[4].Count;
        Note($"Rennofen: {ore} Brocken von Hand");
        NoWindow("Der Rennofen");
        await See("15_rennofen_gefuellt", furnaces[1], $"Eisenerz: {ore} von 120", "Holzkohle: 6 von 6");
        await Near("15_rennofen_gefuellt_nah", furnaces[1], 0.6, 0.45);
        server.PutInContainerForTest(furnaces[0], ContainerRules.InputSlot, I(ItemIds.IronOreChunk, 45));
        server.PutInContainerForTest(furnaces[0], ContainerRules.FuelSlot, I(ItemIds.Charcoal, 2));
        await Seconds(0.4);
        await See("15_rennofen_wenig", furnaces[0], "Eisenerz: 45 von 120", "Holzkohle: 2 von 6", "Kein Kamin auf dem Ofen.");
        await Near("15_rennofen_wenig_nah", furnaces[0], 0.6, 0.45);
        foreach (var (name, kind, count, coals) in new[] { ("brauneisen", ItemIds.LimoniteChunk, 60, 3), ("magneteisen", ItemIds.MagnetiteChunk, 120, 6) })
        {
            server.PutInContainerForTest(furnaces[3], ContainerRules.InputSlot, I(kind, count));
            server.PutInContainerForTest(furnaces[3], ContainerRules.FuelSlot, I(ItemIds.Charcoal, coals));
            await Seconds(0.4);
            await See("15_rennofen_" + name, furnaces[3], $"Eisenerz: {count} von 120");
            await Near($"15_rennofen_{name}_nah", furnaces[3], 0.6, 0.45);
        }
        server.PutInContainerForTest(furnaces[3], ContainerRules.InputSlot, ItemStack.Empty);
        server.PutInContainerForTest(furnaces[3], ContainerRules.FuelSlot, ItemStack.Empty);
        await At(furnaces[2]);
        await HoldIgnite(s, furnaces[2]);
        await Until(() => s.Client.World.GetBlock(furnaces[2]) == BlockIds.BloomeryLit, 3, "der Rennofen brennt");
        await See("16_rennofen_brennt", furnaces[2], "Brennt: ", "Luppen, noch ");
        await Near("16_rennofen_brennt_nah", furnaces[2], 0.6, 0.45);
        server.PutInContainerForTest(furnaces[3], ContainerRules.OutputSlot, Heat.With(I(ItemIds.Bloom, 3), 1000));
        await Seconds(0.4);
        await See("17_rennofen_luppen", furnaces[3], "Fertig: 3 Luppen, glühend");
        await Near("17_rennofen_luppen_nah", furnaces[3], 0.6, 0.45);
        server.PutInContainerForTest(furnaces[3], ContainerRules.InputSlot, I(ItemIds.LimoniteChunk, 60)); // neues Erz, ehe die Luppen heraus sind
        await Seconds(0.4);
        await Near("17_rennofen_beides_nah", furnaces[3], 0.6, 0.45);
        await Hold(ItemStack.Empty);
        server.SetOffHandForTest("Probe", I(ItemIds.SteelTongs));
        await At(furnaces[3]);
        await Click();
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Bloom) == 3, 3, "mit der Zange in der Nebenhand kommen die Luppen heraus");

        // ---------------- Esse mit Umschalt ----------------
        await At(forge);
        await Hold(I(ItemIds.Charcoal, 8));
        await Click(ctrl: true, shift: true);
        await Hold(I(Metals.Ingot(Metal.Iron)));
        await Click(shift: true);
        await Until(() => In(forge)[ContainerRules.FuelSlot].Count == HandFed.Many && !In(forge)[ContainerRules.ForgeHeatSlot].IsEmpty, 3, "Holzkohle und Barren mit Umschalt in der Esse");
        NoWindow("Umschalt und Rechtsklick auf die Esse");
        await See("18_esse_beschickt", forge, "Eisenbarren: 20 °C", $"Holzkohle: {HandFed.Many}");
        await HoldIgnite(s, forge);
        await Until(() => s.Client.World.GetBlock(forge) == BlockIds.ForgeLit, 3, "die Esse brennt");
        server.SetFireTemperatureForTest(forge, 1200);
        await Seconds(4);
        await See("18_esse_brennt", forge, "Das Feuer brennt: ", "Spielstunden", "Eisenbarren: ", "Holzkohle: ");
        await Hold(ItemStack.Empty); // leert auch die Nebenhand
        server.SetOffHandForTest("Probe", I(ItemIds.SteelTongs));
        await Until(() => s.Client.OffHand.Id == ItemIds.SteelTongs, 3, "Zange in der Nebenhand");
        await At(forge);
        await Click(shift: true);
        await Until(() => s.Client.Inventory.CountOf(Metals.Ingot(Metal.Iron)) == 1, 3, "mit der Zange in der Nebenhand kommt der Barren heraus");
        server.ClearInventoryForTest("Probe"); // Zange und heißer Barren zugleich, sonst verbrennt sie sich

        // ---------------- Übersicht und die Fenster mit den neuen Felderzahlen ----------------
        LookFrom(s, new Vec3d(feet.X + 8, feet.Y, feet.Z + 4), new Vec3d(feet.X + 8, feet.Y + 1.2, feet.Z - 4));
        await Seconds(0.8);
        Shot("behaelter_19_oefen");
        foreach (var (at, kind, name, slots) in new[]
                 {
                     (chest, ContainerKind.Chest, "20_truhe", 16), (cupboard, ContainerKind.Cupboard, "21_schrank", 16),
                     (hopper, ContainerKind.Hopper, "22_trichter", 4), (cabinet, ContainerKind.IceCabinet, "23_eisschrank", 37),
                 })
        {
            for (int i = 0; i < 3; i++) server.PutInContainerForTest(at, i, I(i == 0 ? ItemIds.Wheat : i == 1 ? ItemIds.Stick : ItemIds.Bone, 6 + i));
            await Hold(ItemStack.Empty);
            await At(at, 1.9);
            await Click();
            await Until(() => s.Client.Container?.Kind == kind, 3, $"{name} offen");
            if (s.Client.Container!.Slots.Length != slots) Fail($"{name}: {s.Client.Container.Slots.Length} Felder statt {slots}");
            await Seconds(0.8);
            Shot("behaelter_" + name);
            float end = s.InventoryScreen.FrameForProbe.Rect.End.Y, vitals = s.Hud.VitalsTopForProbe;
            Note($"{name}: Fenster bis {end:0}, Leben und Sättigung ab {vitals:0}");
            if (end > vitals) Fail($"{name}: Das Fenster verdeckt Leben und Sättigung ({end:0} statt höchstens {vitals:0})");
            s.SetInventoryOpen(false);
            await Seconds(0.4);
        }
        server.ClearInventoryForTest("Probe");
    }
}
