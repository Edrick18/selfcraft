using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Gamepad, zweiter Teil (Schritt „PadWindows“): Truhe, Suche, Charakter, Schild, Feuerstein klopfen, Makros und Reiten, dazu kleine und große Oberfläche.</summary>
public partial class Probe
{
    private async Task PadWindows(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var player = s.Player;
        var screen = s.InventoryScreen;
        Defaults();
        GameSettings.ResetPadBindings();
        var feet = await BuildingSite(s);
        s.SetInventoryOpen(false);
        MouseCapture.Capture();
        Vec3d Eye(double x, double z) => new(feet.X + 0.5 + x, feet.Y, feet.Z + 0.5 + z);
        Vec3d Aim(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);

        // ---- Truhe: öffnen, hineinschieben, mit dem rechten Stick einzeln, aufräumen
        var chest = feet.Offset(0, 0, -3);
        server.SetBlocks([(chest, BlockIds.Chest)]);
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Flint, 12));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Bread, 3));
        await Until(() => client.World.GetBlock(chest) == BlockIds.Chest && client.Inventory[1].Id == ItemIds.Bread, 5, "Truhe steht");
        client.SelectSlot(5);
        LookFrom(s, Eye(0, -1), Aim(0, 0.4, -3));
        await Seconds(0.5);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => screen.IsOpen && client.Container is not null, 4, "LT öffnet die Truhe");
        await Seconds(0.6);
        Vector2 Slot(int i) => screen.InventorySlotCenterForProbe(i);
        int InChest(ushort id) => client.Container?.Slots.Where(x => x.Id == id).Sum(x => x.Count) ?? 0;
        await PadPoint(Slot(1), "Brot");
        await PadHit(JoyButton.Y);
        await Until(() => InChest(ItemIds.Bread) == 3, 3, "Y schiebt das Brot in die Truhe");
        await PadPoint(Slot(0), "Feuerstein");
        PadAxis(JoyAxis.RightY, -1);
        await Seconds(0.12);
        PadAxis(JoyAxis.RightY, 0);
        await Seconds(0.4);
        int moved = InChest(ItemIds.Flint);
        Note($"Rechter Stick über dem Feld: {moved} Feuersteine in der Truhe");
        if (moved is < 1 or > 6) Fail("Der rechte Stick schiebt nicht einzeln in die Truhe");
        await PadPoint(screen.ContainerSlotCenterForProbe(0), "Truhenfeld");
        await PadHit(JoyButton.RightStick);
        await Seconds(0.3);
        Shot("padf_01_truhe");
        for (int i = 0; i < 12 && Pad.Pointer.Y < Slot(0).Y - 5; i++) await PadHit(JoyButton.DpadDown);
        if (Pad.Pointer.Y < Slot(0).Y - 5) Fail($"Das Steuerkreuz kommt nicht von der Truhe bis zur Leiste ({Pad.Pointer})");
        await PadHit(JoyButton.B);
        await Seconds(0.4);
        if (screen.IsOpen || !MouseCapture.Captured) Fail("B schließt die Truhe nicht");

        // ---- Suche in der Gegenstandsliste
        await PadHit(JoyButton.Y);
        await Until(() => screen.IsOpen, 3, "Inventar");
        await Seconds(0.4);
        var search = Below<LineEdit>(screen).First(l => l.IsVisibleInTree());
        await PadClickOn(search);
        await Seconds(0.2);
        if (!Pad.Keyboard.IsOpen) Fail("Die Suche öffnet keine Tastatur");
        await PadSpell("beil");
        Shot("padf_02_suche");
        if (search.Text != "beil") Fail($"In der Suche steht „{search.Text}“");
        await PadHit(JoyButton.Start);
        await Seconds(0.2);
        if (Pad.Keyboard.IsOpen || !screen.IsOpen) Fail("Fertig schließt nicht nur die Tastatur");
        await PadHit(JoyButton.B);
        await Seconds(0.3);
        await PadHit(JoyButton.DpadRight);
        await Seconds(0.6);
        if (!screen.IsOpen) Fail("Kreuz rechts öffnet das Charakterfenster nicht");
        Shot("padf_03_charakter");
        await PadHit(JoyButton.B);
        await Seconds(0.4);
        if (!MouseCapture.Captured) Fail("B schließt das Charakterfenster nicht");

        // ---- Schild: vier Zeilen, „Fertig“ geht zur nächsten
        server.SetBlocks([(feet.Offset(0, 0, -3), BlockIds.Air), (feet.Offset(0, 1, -4), BlockIds.Stone)]);
        var over = feet.Offset(0, 1, -3);
        await HandTo(s, 0, new ItemStack(Shelves.Sign, 2));
        client.RequestPlace(over, 4);
        await Until(() => s.SignWindow.IsOpen, 4, "das Schild hängt, das Fenster ist offen");
        await Seconds(0.3);
        if (!Pad.Keyboard.IsOpen) Fail("Am Schild fehlt die Tastatur");
        await PadSpell("moor");
        await PadHit(JoyButton.Start);
        await PadSpell("hof");
        await Seconds(0.2);
        Shot("padf_04_schild");
        for (int i = 0; i < Signs.Lines && s.SignWindow.IsOpen; i++) await PadHit(JoyButton.Start);
        await Until(() => !s.SignWindow.IsOpen && s.SignView.TextAt(over)?.TrimEnd('\n') == "moor\nhof", 3, "es steht auf dem Schild");
        await Seconds(0.3);

        // ---- Feuerstein: hinlegen, Vorlage wählen, mit RT klopfen
        var ground = feet.Offset(0, -1, -2);
        var work = ground.Offset(0, 1, 0);
        await HandTo(s, 0, new ItemStack(ItemIds.Flint, 3));
        LookFrom(s, Eye(0, -0.6), Aim(0, 0, -2));
        await Seconds(0.5);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => s.WorkScreen.IsOpen && client.Workpieces.ContainsKey(work), 5, "Stein liegt, Vorlagen offen");
        await Seconds(0.4);
        Shot("padf_05_vorlagen");
        await PadHit(JoyButton.DpadRight);
        await PadHit(JoyButton.A);
        await Until(() => !s.WorkScreen.IsOpen && client.Workpieces.TryGetValue(work, out var w) && w.Recipe != 0, 4, "A wählt eine Vorlage");
        await Seconds(0.3);
        if (!MouseCapture.Captured) Fail("Nach der Vorlage geht es nicht weiter");

        // ---- Makros: Name und mehrere Befehlszeilen
        await PadHit(JoyButton.Y, JoyButton.RightShoulder);
        await Seconds(0.4);
        var macros = s.MacroScreen;
        if (!macros.IsOpen) Fail("RB und Y öffnen die Makros nicht");
        await PadClickOn(Below<Button>(macros).First(b => b.Text == "Neues Makro"));
        await Seconds(0.3);
        if (Pad.Keyboard.IsOpen) await PadSpell("hilfe");
        await PadHit(JoyButton.Start);
        await PadClickOn(macros.PartsForTest.Commands);
        await Seconds(0.2);
        if (!Pad.Keyboard.IsOpen) Fail("Im Befehlsfeld fehlt die Tastatur");
        await PadSpell(".hilfe");
        Shot("padf_06_makros");
        await PadHit(JoyButton.Start);
        await PadHit(JoyButton.B);
        await Seconds(0.4);
        if (GameSettings.Macros.FirstOrDefault() is not { Name: "hilfe", Commands: ".hilfe" }) Fail($"Makro: „{GameSettings.Macros.FirstOrDefault()?.Name}“, „{GameSettings.Macros.FirstOrDefault()?.Commands}“");
        if (macros.IsOpen || !MouseCapture.Captured) Fail("B schließt die Makros nicht");

        // ---- Reiten
        server.ClearInventoryForTest("Probe");
        int deer = server.SpawnAnimalForTest(EntityKind.Wapiti, 0, Aim(4, 0, -4));
        server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle | Tack.Bags | Tack.Tamed);
        await Until(() => client.Entities.ContainsKey(deer), 5, "das Reittier ist zu sehen");
        var beast = server.AnimalPositionForTest(deer)!.Value;
        player.Body.Position = beast + new Vec3d(0, 0, 2.2);
        await Seconds(0.5);
        LookAt(s, server.AnimalPositionForTest(deer)!.Value + new Vec3d(0, 1, 0));
        await Seconds(0.3);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => client.MountId == deer, 5, "LT sitzt auf");
        await Seconds(0.8);
        var start = client.MountBody.Position;
        PadAxis(JoyAxis.LeftY, -1);
        await Seconds(1.2);
        Shot("padf_07_reiten");
        PadAxis(JoyAxis.LeftY, 0);
        double way = (client.MountBody.Position - start).Length;
        Note($"Reiten: {way:0.00} Blöcke in 1,2 Sekunden");
        if (way < 1) Fail("Der linke Stick lässt das Reittier nicht laufen");
        await Seconds(0.8);
        await PadHit(JoyButton.B);
        await Until(() => client.MountId == 0, 4, "B steigt ab");
        await Seconds(0.3);
        if (KeyMap.Held(GameAction.Sneak)) Fail("Nach dem Absteigen bleibt das Schleichen an");

        // ---- Fenster „Aktionen“ und Tastatur in anderen Größen
        var window = GetWindow();
        var whole = window.Size;
        foreach (var (size, ui) in new (Vector2I, double)[] { (new(1280, 720), 1), (new(1024, 600), 1), (new(1920, 1080), 1.5) })
        {
            window.Size = size;
            GameSettings.Set(GameOptions.UiScale, ui);
            await Seconds(0.8);
            PadButtonNow(JoyButton.Back, true);
            await Seconds(0.6);
            PadButtonNow(JoyButton.Back, false);
            await Seconds(0.4);
            if (!s.PadActions.IsOpen) Fail($"„Aktionen“ geht bei {size} nicht auf");
            foreach (var label in Below<Button>(s.PadActions)) Whole(label, $"Aktionen {size}");
            Shot($"padf_08_aktionen_{size.X}x{size.Y}");
            for (int i = 0; i < 30; i++) await PadHit(JoyButton.DpadDown);
            var last = s.PadActions.ButtonOf(GameAction.BigScreenshot)!;
            if (!GetViewport().GetVisibleRect().Encloses(last.GetGlobalRect())) Fail($"{size}: Das Steuerkreuz rollt nicht bis ans Ende der Aktionen");
            await PadHit(JoyButton.B);
            await Seconds(0.3);
            await PadHit(JoyButton.X, JoyButton.RightShoulder);
            await Seconds(0.3);
            await PadAxisTap();
            Shot($"padf_09_tastatur_{size.X}x{size.Y}");
            if (!GetViewport().GetVisibleRect().Encloses(Pad.Keyboard.Board)) Fail($"{size}: Die Tastatur ragt aus dem Bild ({Pad.Keyboard.Board})");
            await PadHit(JoyButton.B);
            await Seconds(0.3);
            if (s.Hud.ChatOpen) Fail("B schließt den Chat nicht");
        }
        window.Size = whole;
        GameSettings.Macros.Clear();
        Defaults();
        await Seconds(0.5);
    }

    /// <summary>LT kurz: die Zeichenseite der Bildschirmtastatur.</summary>
    private Task PadAxisTap() => PadTrigger(JoyAxis.TriggerLeft);
}
