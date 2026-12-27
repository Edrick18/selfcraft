using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>
/// Die Tasten aus Vintage Story (Schritt „NewKeys“, Bilder <c>neu_…</c>): Kamera von außen und von oben, Hinsetzen, Oberfläche und Anzeigen, Chat und eigene
/// Befehle, Makros, freier Mauszeiger mit Alt, Rennen per Antippen, Bildschirmfoto und Vollbild.
/// </summary>
public partial class Probe
{
    /// <summary>Eine Taste samt dem Zeichen, das sie schreibt.</summary>
    private static void KeyDown(Key key, bool pressed, char sign = '\0', bool shift = false) => Godot.Input.ParseInputEvent(
        new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = pressed, Unicode = pressed ? sign : 0, ShiftPressed = shift });

    private async Task KeyHit(Key key, char sign = '\0', bool shift = false)
    {
        KeyDown(key, true, sign, shift);
        await Seconds(0.06);
        KeyDown(key, false, '\0', shift);
        await Seconds(0.1);
    }

    /// <summary>Die Eingabetaste am Textfeld: Godots eingebaute Aktion hört nur auf ihr eigenes Gerät.</summary>
    private async Task EnterHit()
    {
        int keyboard = InputMap.ActionGetEvents("ui_text_submit")[0].Device;
        foreach (bool down in new[] { true, false })
        {
            Godot.Input.ParseInputEvent(new InputEventKey { Device = keyboard, PhysicalKeycode = Key.Enter, Keycode = Key.Enter, Pressed = down });
            await Seconds(0.1);
        }
    }

    private async Task CtrlHit(Key key)
    {
        HoldKey(Key.Ctrl, true);
        await Seconds(0.05);
        await KeyHit(key);
        HoldKey(Key.Ctrl, false);
        await Seconds(0.1);
    }

    private async Task Spell(string text)
    {
        foreach (char c in text) await KeyHit(c == '.' ? Key.Period : (Key)char.ToUpperInvariant(c), c);
    }

    private async Task NewKeys(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var player = s.Player;
        Defaults();
        var feet = await BuildingSite(s);
        var middle = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.SetInventoryOpen(false);
        MouseCapture.Capture();
        ushort Block(BlockPos p) => client.World.GetBlock(p);

        void Stand(double pitch)
        {
            player.Teleport(middle);
            player.Body.Yaw = 0;
            player.Body.Pitch = pitch;
        }

        Vector2 OnScreen(double x, double y, double z) => GetViewport().GetCamera3D().UnprojectPosition(s.Renderer.ToLocal(new Vec3d(x, y, z)));
        double FromHead() => (player.ViewPosition - player.Body.Eye).Length;

        foreach (var piece in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs })
            server.SetArmorForTest("Probe", (int)piece, Metals.Armor(Metal.Copper, piece));
        await HandTo(s, 0, new ItemStack(ItemIds.FlintAxe, 1));

        // ---- Von außen: hinter der Figur, mit + und − näher und weiter
        Stand(-0.15);
        await Seconds(0.5);
        await KeyHit(Key.F5);
        if (player.View != CameraView.Outside) Fail("F5 schaltet nicht nach außen");
        await Seconds(1.2);
        double usual = FromHead();
        Note($"Kamera außen: {usual:0.00} Blöcke hinter dem Kopf");
        if (usual < 3) Fail($"Außen steht die Kamera nur {usual:0.00} Blöcke weg");
        Shot("neu_01_aussen");
        await KeyHit(Key.Bracketright, '+');
        await KeyHit(Key.Bracketright, '+');
        await Seconds(0.2);
        double near = FromHead();
        await KeyHit(Key.Slash, '-');
        await KeyHit(Key.Slash, '-');
        await KeyHit(Key.Slash, '-');
        await Seconds(0.2);
        double wide = FromHead();
        Note($"Zoom: {near:0.00} mit +, {wide:0.00} mit −");
        if (near > usual - 0.6 || wide < usual + 0.3) Fail("+ und − stellen die Kamera nicht");

        // ---- Eine Wand im Rücken: Die Kamera bleibt davor
        var wall = new List<(BlockPos, ushort)>();
        for (int x = -4; x <= 4; x++)
        for (int y = 0; y <= 5; y++) wall.Add((feet.Offset(x, y, 2), BlockIds.Stone));
        server.SetBlocks([.. wall]);
        await Until(() => Block(feet.Offset(0, 1, 2)) == BlockIds.Stone, 5, "Wand steht");
        await Seconds(1);
        var lens = player.ViewPosition;
        Note($"Vor der Wand: Kamera {FromHead():0.00} Blöcke vom Kopf, z = {lens.Z - feet.Z:0.00}");
        if (BlockRegistry.IsSolid(Block(lens.ToBlockPos())) || lens.Z > feet.Z + 2) Fail("Die Kamera steht in oder hinter der Wand");
        Shot("neu_02_vor_der_wand");
        server.SetBlocks([.. wall.Select(w => (w.Item1, BlockIds.Air))]);
        await Until(() => Block(feet.Offset(0, 1, 2)) == BlockIds.Air, 5, "Wand weg");

        // ---- Zielen und Abbauen von außen: getroffen wird, was in der Bildmitte steht
        Stand(-0.6);
        await Seconds(1);
        var centre = GetViewport().GetVisibleRect().Size / 2;
        var camera = GetViewport().GetCamera3D();
        var from = camera.ProjectRayOrigin(centre);
        var way = camera.ProjectRayNormal(centre);
        var origin = s.Renderer.Origin;
        var seen = VoxelRaycast.Cast(client.World, new Vec3d(from.X + origin.X, from.Y + origin.Y, from.Z + origin.Z), new Vec3d(way.X, way.Y, way.Z), 30, VoxelRaycast.IsSelectable);
        if (player.Target is not { } aimed || seen is not { } middleHit) Fail("Außen wird nichts anvisiert");
        else
        {
            if (aimed.Block != middleHit.Block) Fail($"Außen: anvisiert {aimed.Block}, in der Bildmitte {middleHit.Block}");
            Shot("neu_03_aussen_zielen");
            LeftButton(true);
            await Until(() => Block(aimed.Block) == BlockIds.Air, 20, "von außen abgebaut");
            LeftButton(false);
        }

        // ---- Von oben
        await KeyHit(Key.F5);
        if (player.View != CameraView.Overhead) Fail("F5 schaltet nicht nach oben");
        Stand(-0.55);
        await Seconds(1.2);
        Note($"Von oben: {FromHead():0.00} Blöcke, Kreuz bei {player.CrossAt}");
        if (player.CrossAt is null) Fail("Von oben fehlt das Fadenkreuz am Ziel");
        Shot("neu_04_von_oben");
        await KeyHit(Key.F5);
        if (player.View != CameraView.First) Fail("F5 kommt nicht zurück");

        // ---- Hinsetzen (G), von außen ansehen, Loslaufen steht auf
        Stand(-0.2);
        await Seconds(0.6);
        double high = player.ViewPosition.Y;
        await KeyHit(Key.G);
        await Until(() => client.OnFloor, 3, "sitzt auf dem Boden");
        await Seconds(1);
        Note($"Sitzen: Augen {high - player.ViewPosition.Y:0.00} Blöcke tiefer");
        if (high - player.ViewPosition.Y < 0.4) Fail("Beim Sitzen bleiben die Augen oben");
        Shot("neu_05_sitzt_ich");
        await KeyHit(Key.F5);
        await Seconds(1.2);
        Shot("neu_06_sitzt_aussen");
        HoldKey(Key.W, true);
        await Seconds(0.4);
        HoldKey(Key.W, false);
        await Until(() => !client.OnFloor, 3, "Laufen steht auf");
        await Seconds(0.6);
        Shot("neu_07_steht_aussen");
        await KeyHit(Key.F5);
        await KeyHit(Key.F5);
        if (player.View != CameraView.First) Fail("zurück in die Ich-Ansicht");

        // ---- Rennen per Antippen
        GameSettings.Set(GameOptions.SprintToggle, 1);
        async Task<double> Walk(bool tap)
        {
            Stand(0);
            await Seconds(0.6);
            var start = player.WorldPosition;
            HoldKey(Key.W, true);
            if (tap) await KeyHit(Key.Ctrl);
            await Seconds(1.2);
            var gone = (player.WorldPosition - start).Length;
            HoldKey(Key.W, false);
            await Seconds(0.4);
            return gone;
        }
        double run = await Walk(true), walk = await Walk(false);
        Note($"Antippen: mit Tipp {run:0.00}, ohne {walk:0.00} Blöcke");
        if (run < walk * 1.12) Fail("Ein Tipp auf Rennen wirkt nicht, oder das Rennen endet nicht mit dem Stehenbleiben");
        GameSettings.Set(GameOptions.SprintToggle, 0);

        // ---- Oberfläche aus (F4), Anzeigen (Strg+V, Strg+N, Strg+B, Strg+F3)
        Stand(-0.6);
        await Seconds(0.6);
        await KeyHit(Key.F4);
        await Seconds(0.3);
        if (s.Hud.Visible) Fail("F4 blendet nichts aus");
        Shot("neu_08_ohne_oberflaeche");
        await KeyHit(Key.F4);
        await Seconds(0.3);
        if (!s.Hud.Visible) Fail("F4 blendet nicht wieder ein");
        if (s.Hud.HintText.Length > 0) Fail($"Bedienhinweise sind ab Werk aus, gezeigt: {s.Hud.HintText}");
        await CtrlHit(Key.V);
        await CtrlHit(Key.N);
        await Seconds(0.5);
        Note($"Koordinaten: {s.Hud.PlaceText.Replace('\n', ' ')} | Hinweise: {s.Hud.HintText.Replace('\n', ' ')}");
        if (!s.Hud.PlaceText.Contains($"X {feet.X}") || s.Hud.HintText.Length == 0) Fail("Koordinaten oder Bedienhinweise fehlen");
        if (s.Hud.LookAtText.Length == 0) Fail("Die Blockinfo fehlt schon vor dem Ausschalten");
        Shot("neu_09_anzeigen");
        await CtrlHit(Key.B);
        await Seconds(0.3);
        if (s.Hud.LookAtText.Length > 0) Fail("Strg+B blendet die Blockinfo nicht aus");
        await CtrlHit(Key.B);
        await CtrlHit(Key.V);
        await CtrlHit(Key.N);
        await Seconds(0.3);
        if (s.Hud.PlaceText.Length > 0 || s.Hud.HintText.Length > 0 || s.Hud.LookAtText.Length == 0) Fail("Die Anzeigen kehren nicht in die Vorgabe zurück");
        bool debug = s.Hud.DebugVisible;
        await CtrlHit(Key.F3);
        if (s.Hud.DebugVisible == debug) Fail("Strg+F3 schaltet die Anzeigedaten nicht");
        await CtrlHit(Key.F3);

        // ---- Chat: Tab auf und zu, „/“ und „.“, eigene Befehle
        await KeyHit(Key.Tab);
        if (!s.Hud.ChatOpen) Fail("Tab öffnet den Chat nicht");
        await KeyHit(Key.Tab);
        if (s.Hud.ChatOpen) Fail("Tab schließt den Chat nicht");
        client.SelectSlot(0);
        HoldKey(Key.Shift, true);
        await KeyHit(Key.Key7, '/', shift: true); // deutsche Tastatur
        HoldKey(Key.Shift, false);
        await Seconds(0.2);
        if (s.Hud.ChatTyped != "/") Fail($"„/“ öffnet den Chat mit „{s.Hud.ChatTyped}“");
        if (client.Inventory.Selected != 0) Fail("„/“ wählt den siebten Leistenplatz mit");
        MapKeyPress(Key.Escape);
        await Seconds(0.3);
        await KeyHit(Key.Period, '.');
        if (s.Hud.ChatTyped != ".") Fail($"„.“ öffnet den Chat mit „{s.Hud.ChatTyped}“");
        await Spell("leeren");
        await EnterHit();
        await Seconds(0.3);
        if (s.Hud.ChatCount != 0 || s.Hud.ChatOpen) Fail($".leeren: {s.Hud.ChatCount} Zeilen, Chat {(s.Hud.ChatOpen ? "offen" : "zu")}");
        await KeyHit(Key.Period, '.');
        await Spell("hilfe");
        await EnterHit();
        await Until(() => s.Hud.ChatCount >= 4, 3, ".hilfe antwortet");
        await Seconds(0.3);
        Shot("neu_10_hilfe");

        // ---- Makros
        await CtrlHit(Key.M);
        await Seconds(0.4);
        var screen = s.MacroScreen;
        if (!screen.IsOpen) Fail("Strg+M öffnet das Fenster nicht");
        await Click(Below<Button>(screen).First(b => b.Atr(b.Text) == Lang.Say("Neues Makro")));
        await Spell("Hilfe");
        var (name, key, commands, _, _) = screen.PartsForTest;
        await Click(key);
        await KeyHit(Key.P);
        await Click(commands);
        await Spell(".hilfe");
        await Seconds(0.3);
        Shot("neu_11_makros");
        var made = GameSettings.Macros.FirstOrDefault();
        Note($"Makro: {made?.Name} | {made?.Key} | {made?.Commands}");
        if (made is not { Name: "Hilfe", Commands: ".hilfe" } || made.Bind != KeyBind.Key((int)Key.P)) Fail("Das Makro ist nicht, wie getippt");
        MapKeyPress(Key.Escape);
        await Seconds(0.4);
        if (screen.IsOpen || !MouseCapture.Captured) Fail("Esc schließt das Makrofenster nicht sauber");
        s.Hud.ClearChat();
        await KeyHit(Key.P);
        await Until(() => s.Hud.ChatCount >= 4, 3, "die Taste führt das Makro aus");
        GameSettings.Macros.Clear();

        // ---- Freier Mauszeiger: zielen, abbauen, setzen, Leiste, Karte
        await HandTo(s, 0, new ItemStack(ItemIds.FlintAxe, 1));
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.Flint, 5));
        Stand(-0.65);
        await Seconds(0.8);
        var (yaw, pitch) = (player.Body.Yaw, player.Body.Pitch);
        HoldKey(Key.Alt, true);
        await Seconds(0.3);
        if (!player.Pointing || MouseCapture.Captured) Fail("Alt gibt die Maus nicht frei");
        var side = feet.Offset(2, -1, -3);
        var spot = OnScreen(side.X + 0.5, side.Y + 1, side.Z + 0.5);
        MapMouse(spot);
        await Seconds(0.4);
        Note($"Zeiger bei {spot}: anvisiert {player.Target?.Block}, gemeint {side}");
        if (player.Target?.Block != side) Fail("Der Zeiger zielt nicht auf den Block darunter");
        if (s.Hud.CrossShown) Fail("Das Fadenkreuz bleibt neben dem Zeiger stehen");
        Shot("neu_12_zeiger");
        MapMouse(spot, MouseButton.Left);
        await Until(() => Block(side) == BlockIds.Air, 20, "mit dem Zeiger abgebaut");
        MapMouse(spot, MouseButton.Left, false);
        await Seconds(0.3);
        if (System.Math.Abs(player.Body.Yaw - yaw) > 0.001 || System.Math.Abs(player.Body.Pitch - pitch) > 0.001) Fail("Die Kamera steht nicht still");

        var slot = s.Hud.SlotCenter(2);
        await PushMouse(MouseButton.Left, slot);
        await Until(() => client.Inventory.Selected == 2, 3, "Klick wählt das Feld");
        await PushMouse(MouseButton.Left, slot);
        await Until(() => client.Cursor.Id == ItemIds.Flint, 3, "Klick auf das gewählte Feld nimmt den Stapel");
        MapMouse(s.Hud.SlotCenter(5));
        await Seconds(0.3);
        if (!s.Hud.TakenShown) Fail("Der Stapel hängt nicht am Zeiger");
        Shot("neu_13_stapel_am_zeiger");
        await PushMouse(MouseButton.Left, s.Hud.SlotCenter(5));
        await Until(() => client.Inventory[5].Id == ItemIds.Flint && client.Cursor.IsEmpty, 3, "abgelegt");
        await PushMouse(MouseButton.Left, s.Hud.SlotCenter(5));
        await Until(() => client.Inventory.Selected == 5, 3, "Feld 6 gewählt");
        await PushMouse(MouseButton.Left, s.Hud.SlotCenter(5));
        await Until(() => client.Cursor.Id == ItemIds.Flint, 3, "wieder am Zeiger");
        HoldKey(Key.Alt, false);
        await Until(() => !player.Pointing && client.Cursor.IsEmpty && client.Inventory[5].Id == ItemIds.Flint, 3, "Alt los: Maus gefangen, Stapel zurück");
        if (!MouseCapture.Captured) Fail("Alt los fängt die Maus nicht");

        s.MiniMap.Shown = true; // ab Werk aus
        await Until(() => s.MiniMap.Place.HasArea(), 5, "die kleine Karte steht da");
        HoldKey(Key.Alt, true);
        await Seconds(0.3);
        await PushMouse(MouseButton.Left, s.MiniMap.Place.GetCenter());
        await Seconds(0.4);
        if (!s.MapScreen.IsOpen) Fail("Klick auf die kleine Karte öffnet die große nicht");
        Shot("neu_14_karte");
        HoldKey(Key.Alt, false);
        await Seconds(0.2);
        if (s.MapScreen.IsOpen) MapKeyPress(Key.Escape);
        await Seconds(0.5);
        if (s.MapScreen.IsOpen || !MouseCapture.Captured) Fail("Nach der Karte ist die Maus nicht wieder gefangen");
        s.MiniMap.Shown = false;

        // ---- Nicht durch Wände: Von außen läuft der Strahl des Zeigers seitlich an einer Wand vorbei, das Ziel dahinter sehen die Augen nicht
        var screened = new List<(BlockPos, ushort)>();
        for (int z = -4; z <= 4; z++)
        for (int y = 0; y <= 3; y++) screened.Add((feet.Offset(-1, y, z), BlockIds.Stone));
        server.SetBlocks([.. screened]);
        await Until(() => Block(feet.Offset(-1, 1, 0)) == BlockIds.Stone, 5, "Wand zur Seite steht");
        Stand(-0.3);
        await KeyHit(Key.F5);
        await Seconds(1.2);
        var behind = feet.Offset(-3, -1, 0);
        HoldKey(Key.Alt, true);
        await Seconds(0.3);
        var hidden = OnScreen(behind.X + 0.5, behind.Y + 1, behind.Z + 0.5);
        MapMouse(hidden);
        await Seconds(0.4);
        Note($"Hinter der Wand: Zeiger bei {hidden}, anvisiert {player.Target?.Block}, dahinter läge {behind}");
        if (!GetViewport().GetVisibleRect().HasPoint(hidden)) Fail("Die Stelle hinter der Wand liegt nicht im Bild, die Prüfung sagt nichts");
        if (player.Target is { } through && through.Block.X < feet.X - 1) Fail("Der Zeiger reicht durch die Wand");
        Shot("neu_17_nicht_durch_die_wand");
        HoldKey(Key.Alt, false);
        await Seconds(0.3);
        await KeyHit(Key.F5);
        await KeyHit(Key.F5);
        if (player.View != CameraView.First) Fail("zurück in die Ich-Ansicht (nach der Wand)");
        server.SetBlocks([.. screened.Select(w => (w.Item1, BlockIds.Air))]);
        await Until(() => Block(feet.Offset(-1, 1, 0)) == BlockIds.Air, 5, "Wand zur Seite weg");

        // ---- Klopfen mit dem Zeiger: einzelne Würfel anklicken und mit gehaltener Taste darüberziehen
        var work = feet.Offset(0, 0, -2);
        var ground = work.Offset(0, -1, 0);
        await HandTo(s, 0, new ItemStack(ItemIds.Flint, 3));
        LookFrom(s, new Vec3d(work.X + 0.5, feet.Y, work.Z + 1.9), new Vec3d(work.X + 0.5, work.Y, work.Z + 0.5));
        await Seconds(0.5);
        client.UseBlock(ground);
        await Until(() => s.WorkScreen.IsOpen && client.Workpieces.ContainsKey(work), 5, "Stein liegt, Vorlagen offen");
        var axe = Workpieces.Making(ItemRegistry.Head(FlintHead.Axe)).Single();
        s.WorkScreen.Choose(axe.Id);
        Workpiece? Stone() => client.Workpieces.TryGetValue(work, out var w) ? w : null;
        await Until(() => Stone()?.Recipe == axe.Id && !s.WorkScreen.IsOpen, 3, "Beilkopf gewählt");
        await Seconds(0.6);
        HoldKey(Key.Alt, true);
        await Seconds(0.3);
        Vector2 Cube(int x, int y) => OnScreen(work.X + (x + 0.5) / Workpieces.Size, work.Y + 0.9 / Workpieces.Size, work.Z + (y + 0.5) / Workpieces.Size);
        for (int i = 0; i < 2 && Stone() is { } now && AutoWork.NextChip(now) is var (x, y); i++)
        {
            var at = Cube(x, y);
            MapMouse(at);
            await Seconds(0.4);
            Note($"Würfel {x},{y}: Zeiger bei {at}, getroffen {player.WorkTarget?.X},{player.WorkTarget?.Y}");
            if (player.WorkTarget is not { } hit || hit.X != x || hit.Y != y) Fail("Der Zeiger trifft nicht den Würfel darunter");
            if (i == 0) Shot("neu_15_klopfen_mit_zeiger");
            MapMouse(at, MouseButton.Left);
            await Seconds(0.08);
            MapMouse(at, MouseButton.Left, false);
            await Until(() => Stone() is not { } after || !after.At(x, y, 0), 3, $"Würfel {x},{y} ist ab");
            await Seconds(0.3);
        }
        int before = Stone()?.FilledCount ?? 0;
        if (Stone() is { } rest && AutoWork.NextChip(rest) is var (startX, startY))
        {
            MapMouse(Cube(startX, startY));
            await Seconds(0.2);
            MapMouse(Cube(startX, startY), MouseButton.Left);
            for (int i = 0; i < 6 && Stone() is { } now && AutoWork.NextChip(now) is var (x, y); i++)
            {
                MapMouse(Cube(x, y));
                await Seconds(0.45);
            }
            MapMouse(centre, MouseButton.Left, false);
        }
        int after6 = Stone()?.FilledCount ?? 0;
        Note($"Ziehen mit gehaltener Taste: {before} → {after6} Würfel");
        if (after6 > before - 3) Fail("Mit gehaltener Taste klopft das Ziehen nicht weiter");
        Shot("neu_16_klopfen_gezogen");
        HoldKey(Key.Alt, false);
        await Seconds(0.3);

        // ---- Bildschirmfoto, groß in doppelter Auflösung; Vollbild (nur auf einem zweiten Bildschirm)
        await KeyHit(Key.F12);
        await Until(() => File.Exists(Screenshots.Last), 10, "Bildschirmfoto");
        string first = Screenshots.Last;
        using var small = Image.LoadFromFile(first);
        await CtrlHit(Key.F12);
        await Until(() => Screenshots.Last != first && File.Exists(Screenshots.Last), 15, "großes Bildschirmfoto");
        using var big = Image.LoadFromFile(Screenshots.Last);
        Note($"Foto {small.GetWidth()} × {small.GetHeight()}, groß {big.GetWidth()} × {big.GetHeight()}: {Screenshots.Last}");
        if (big.GetWidth() != small.GetWidth() * 2 || big.GetHeight() != small.GetHeight() * 2) Fail("Strg+F12 ist nicht doppelt so groß");

        var window = GetWindow();
        if (window.CurrentScreen == DisplayServer.GetPrimaryScreen()) Note("F11 nicht geprüft: nur ein Bildschirm");
        else
        {
            var mode = window.Mode;
            await KeyHit(Key.F11);
            await Seconds(1.2);
            if (window.Mode != Window.ModeEnum.Fullscreen) Fail($"F11: {window.Mode} statt Vollbild");
            await KeyHit(Key.F11);
            await Seconds(1.2);
            if (window.Mode != mode) Fail($"F11 zurück: {window.Mode} statt {mode}");
        }
        Defaults();
    }
}
