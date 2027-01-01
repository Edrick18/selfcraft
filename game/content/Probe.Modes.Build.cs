using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Probelauf zu den Bauwerkzeugen und zum Schadensprotokoll, mit echten Tasten und Klicks.</summary>
public partial class Probe
{
    private const int BuildShots = 11350;

    private static void BuildKey(Key key, bool down, bool ctrl = false) => Input.ParseInputEvent(new InputEventKey
    {
        Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down, CtrlPressed = ctrl && key != Key.Ctrl,
    });

    private async Task BuildMouse(MouseButton button, bool ctrl = false, double hold = 0.06)
    {
        foreach (bool down in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = button, Pressed = down, CtrlPressed = ctrl });
            await Seconds(down ? hold : 0.15);
        }
    }

    private async Task<BlockPos> BuildSite(GameSession s)
    {
        s.Client.SendChat("/gamemode überleben");
        var feet = await Paddock(s, 20, 8, 34);
        s.Client.SendChat("/gamemode kreativ");
        await Until(() => s.Client.Creative, 3, "Kreativmodus");
        s.Client.SetFly(FlyMode.Fly, s.Client.FlySpeed); // sonst fiele, wer von oben schaut
        await HandTo(s, 0, new ItemStack(PoleItems.Pole, 1));
        await Until(() => s.Player.HoldsPole && s.Client.Build.May, 3, "Fluchtstab in der Hand");
        return feet;
    }

    private async Task BuildIdle(GameSession s, string what)
    {
        await Seconds(0.15);
        await Until(() => s.Client.Build.Progress < 0, 20, what);
    }

    /// <summary>Auswahl mit beiden Maustasten, Seite verschieben, Haus kopieren und gedreht einfügen, Kugel, Zylinder, Pinsel, zurück.</summary>
    private async Task BauLook(GameSession s)
    {
        var (client, server, pole) = (s.Client, s.Server!, s.Player.Pole);
        var feet = await BuildSite(s);
        BlockPos At(int x, int up, int z) => feet.Offset(x, up, z);
        void Look(double fx, double fy, double fz, double tx, double ty, double tz) => LookFrom(s, Spot(feet, fx, fy, fz), Spot(feet, tx, ty, tz));
        ushort Block(BlockPos p) => client.World.GetBlock(p);

        // der Stab selbst: in der Hand, am Boden, im Gepäck
        s.Hud.Visible = false;
        Look(0, 0, 0, 0, 1.2, 8);
        await Seconds(0.5);
        Shot($"{BuildShots}_stab_in_der_hand");
        s.Hud.Visible = true;
        server.DropItemForTest(Spot(feet, 0, 0.3, 2.2), new ItemStack(PoleItems.Pole, 1), 60);
        await Seconds(1);
        s.Hud.Visible = false;
        await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, 0.6, 1.1, 1.2)), s.Renderer.ToLocal(Spot(feet, 0, 0.2, 2.2))), $"{BuildShots + 1}_stab_am_boden", 45, 0.5);
        s.Hud.Visible = true;

        // ein kleines Haus: Wände mit Tür, Fenster, Truhe, Bett, Schild, Treppendach
        ushort foot = BlockRegistry.All.First(d => Sleeping.IsFoot(d.Id) && Sleeping.Partner(default, d.Id) is { Pos: { X: 0, Z: -1 } }).Id;
        var bed = At(1, 0, 11);
        var head = Sleeping.Partner(bed, foot)!.Value;
        ushort door = Doors.Make(BlockIds.WoodDoor, 2, false, false);
        var house = new Dictionary<BlockPos, ushort>();
        for (int x = -2; x <= 2; x++)
        for (int z = 8; z <= 12; z++)
        for (int y = 0; y <= 3; y++)
            if (x is -2 or 2 || z is 8 or 12) house[At(x, y, z)] = y == 0 ? BlockIds.Granite : BlockIds.Planks;
        for (int x = -3; x <= 3; x++)
        for (int z = 7; z <= 13; z++)
        {
            int up = Math.Min(Math.Min(z - 7, 13 - z), 2);
            house[At(x, 4 + up, z)] = z == 10 ? BlockIds.Planks : Shapes.Stair(0, z < 10 ? 2 : 0);
        }
        house[At(-2, 1, 10)] = house[At(2, 1, 10)] = Glazing.Block;
        house[At(0, 0, 8)] = door;
        house[At(0, 1, 8)] = (ushort)(door + 8);
        house[bed] = foot;
        house[head.Pos] = head.Id;
        house[At(-1, 0, 11)] = BlockIds.Chest;
        server.SetBlocks([.. house.Select(p => (p.Key, p.Value))]);
        server.PutInContainerForTest(At(-1, 0, 11), 0, new ItemStack(ItemIds.Flint, 9));
        await Until(() => house.All(p => Block(p.Key) == p.Value), 8, "das Haus steht");

        // Ecken mit links und rechts, dazu die Seiten nachschieben
        Look(-7, 2.5, 3, -2.5, 0, 7.6);
        pole.Mode = PoleMode.Select;
        LookFrom(s, Spot(feet, -6, 0, 3), Spot(feet, -2, 0.5, 8));
        await Seconds(0.3);
        await BuildMouse(MouseButton.Left);
        await Until(() => client.Build.First is not null, 3, "erste Ecke");
        LookFrom(s, Spot(feet, 6, 6, 3), Spot(feet, 2, 4.3, 7.6));
        await Seconds(0.3);
        await BuildMouse(MouseButton.Right);
        await Until(() => client.Build.Box is { SizeX: > 1 }, 3, "zweite Ecke");
        Shot($"{BuildShots + 2}_zwei_ecken");
        client.SendContent(new BuildMsg(BuildAct.First, At(-3, 0, 7)));
        client.SendContent(new BuildMsg(BuildAct.Second, At(3, 6, 12)));
        await Until(() => client.Build.Box is { SizeX: 7, SizeY: 7, SizeZ: 6 }, 3, "Auswahl um das Haus");
        Look(-8, 7, 17.5, 0, 1.5, 11);
        await Seconds(0.3);
        BuildKey(Key.Ctrl, true);
        await Seconds(0.3);
        if (s.Player.PoleSide != 4) Fail($"angeschaut ist Seite {s.Player.PoleSide} statt Süden");
        Shot($"{BuildShots + 3}_seite");
        int slot = client.Inventory.Selected;
        await BuildMouse(MouseButton.WheelUp, ctrl: true);
        await Until(() => client.Build.Box is { SizeZ: 7 }, 3, "Strg und Mausrad schiebt die Seite hinaus");
        BuildKey(Key.Ctrl, false);
        if (client.Inventory.Selected != slot) Fail("das Mausrad hat auch den Platz gewechselt");
        await Seconds(0.4);
        if (s.BuildView.SizeText != "7 × 7 × 7") Fail($"am Rahmen steht „{s.BuildView.SizeText}“");
        Shot($"{BuildShots + 4}_rahmen");

        // kopieren, drehen, blass ansehen, einfügen
        client.SendContent(new BuildMsg(BuildAct.Copy));
        await Until(() => client.Clip is { SizeX: 7 }, 5, "Zwischenablage");
        pole.Mode = PoleMode.Paste;
        await Seconds(0.2);
        await BuildMouse(MouseButton.Left);
        await BuildIdle(s, "gedreht");
        Look(1, 5, 9, 11, 0, 17);
        LookFrom(s, Spot(feet, 2, 7.5, 24), Spot(feet, 11, 0, 17));
        await Until(() => s.BuildView.Ghost is { Shown: true, Ready: true }, 5, "Vorschau");
        await Seconds(0.5);
        Shot($"{BuildShots + 5}_vorschau");
        var corner = s.Player.PastePlace(7, 7)!.Value;
        await BuildMouse(MouseButton.Right);
        await BuildIdle(s, "eingefügt");
        var turned = corner.Offset(7 - 1 - 1, 0, 3);
        await Until(() => Doors.IsDoor(Block(turned)), 5, "die Tür schaut nach Osten");
        pole.Mode = PoleMode.Select;
        LookFrom(s, Spot(feet, 18, 5.5, 22), Spot(feet, 10, 1.5, 16));
        await Seconds(1);
        Shot($"{BuildShots + 6}_gedreht_eingefuegt");
        var chest = corner.Offset(2, 0, 2);
        var goods = server.ContainerSlotsForTest(chest);
        if (goods is null || !goods.Any(i => i.Id == ItemIds.Flint && i.Count == 9)) Fail($"die Truhe im zweiten Haus hat keinen Inhalt ({Block(chest)})");

        // Kugel und Zylinder mit Vorschau
        (pole.Mode, pole.Radius, pole.Hollow, pole.Block) = (PoleMode.Ball, 4, false, Glazing.Block);
        LookFrom(s, Spot(feet, -4, 6, 16), Spot(feet, -12, 0, 24));
        await Until(() => s.BuildView.Ghost is { Shown: true, Ready: true }, 5, "Vorschau der Kugel");
        await Seconds(0.5);
        Shot($"{BuildShots + 7}_kugel_vorschau");
        pole.Block = BlockIds.Granite;
        await BuildMouse(MouseButton.Right);
        await BuildIdle(s, "Kugel");
        (pole.Mode, pole.Radius, pole.Height, pole.Hollow, pole.Block) = (PoleMode.Cylinder, 3, 7, true, BlockIds.Planks);
        LookFrom(s, Spot(feet, -2, 6, 20), Spot(feet, 0, 0, 28));
        await Seconds(0.4);
        BuildKey(Key.Ctrl, true);
        await Seconds(0.1);
        await BuildMouse(MouseButton.WheelUp, ctrl: true);
        BuildKey(Key.Ctrl, false);
        if (pole.Radius != 4) Fail($"Strg und Mausrad: Radius {pole.Radius}");
        await BuildMouse(MouseButton.Right);
        await BuildIdle(s, "Zylinder");
        LookFrom(s, Spot(feet, 2, 9, 13), Spot(feet, -6, 1, 27));
        await Seconds(0.8);
        Shot($"{BuildShots + 8}_kugel_und_zylinder");

        // der Pinsel hebt eine Kuppe an, gehalten weiter
        (pole.Mode, pole.Brush, pole.BrushRadius, pole.Strength) = (PoleMode.Brush, BrushKind.Raise, 4, 2);
        LookFrom(s, Spot(feet, -6, 4, 2), Spot(feet, -13, 0, 6));
        await Seconds(0.3);
        Shot($"{BuildShots + 9}_pinsel");
        int Top() => Enumerable.Range(0, 12).Last(y => Block(At(-13, y - 1, 6)) != BlockIds.Air) - 1;
        int low = Top();
        await BuildMouse(MouseButton.Right, hold: 1.2);
        await BuildIdle(s, "Pinsel");
        await Seconds(0.5);
        Note($"Pinsel: von {low} auf {Top()}");
        if (Top() < low + 2) Fail("gehalten malt der Pinsel nicht weiter");
        Shot($"{BuildShots + 10}_kuppe");

        // alles zurück
        for (int i = 0; i < 20 && client.Build.Undo.Length > 0; i++)
        {
            client.SendContent(new BuildMsg(BuildAct.Undo));
            await BuildIdle(s, "zurück");
            await Seconds(0.1);
        }
        await Seconds(0.5);
        if (Block(turned) != BlockIds.Air || Top() != low) Fail("nach dem Zurücknehmen ist die Wiese nicht wie vorher");
        if (Block(At(0, 0, 8)) != door) Fail("das erste Haus hat sich verändert");

        // ein großer Bereich: Bildrate und Takt bleiben, Licht und Ferne stimmen danach
        client.SendContent(new BuildMsg(BuildAct.First, At(-45, 12, -45)));
        client.SendContent(new BuildMsg(BuildAct.Second, At(45, 20, 45)));
        await Until(() => client.Build.Box is { SizeX: 91 }, 3, "großer Bereich");
        client.SendContent(new BuildMsg(BuildAct.Fill, Block: BlockIds.Stone));
        LookFrom(s, Spot(feet, 0, 0, -6), Spot(feet, 0, 5, 10));
        await Until(() => client.Build.Progress > 20, 10, "Fortschritt");
        Shot($"{BuildShots + 11}_grosser_bereich");
        await BuildIdle(s, "großer Bereich");
        await Seconds(2);
        Shot($"{BuildShots + 12}_darunter_dunkel");
        client.SendContent(new BuildMsg(BuildAct.Undo));
        await BuildIdle(s, "großer Bereich zurück");
        await Seconds(2);
        Shot($"{BuildShots + 13}_wieder_hell");
        client.SendContent(new BuildMsg(BuildAct.Deselect));
        client.SendChat("/gamemode überleben");
        await Until(() => !client.Creative, 3, "Überleben");
        await Seconds(0.5);
    }

    /// <summary>Alle Reiter des Fensters in drei Größen, Stoff suchen und wählen, Vorlagen, Lexikon, Schadensprotokoll.</summary>
    private async Task BauFenster(GameSession s)
    {
        var (client, server, pole) = (s.Client, s.Server!, s.Player.Pole);
        string folder = Main.TemplatesDirectory;
        if (Directory.Exists(folder)) Directory.Delete(folder, true); // im Ordner des Probelaufs
        var feet = await BuildSite(s);
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 0, 8));
        var window = s.BuildWindow;
        pole.Mode = PoleMode.Select;
        client.SendContent(new BuildMsg(BuildAct.First, feet.Offset(-4, 0, 8)));
        client.SendContent(new BuildMsg(BuildAct.Second, feet.Offset(4, 3, 12)));
        await Until(() => client.Build.Box is { SizeX: 9 }, 3, "Auswahl");
        await Tap(Key.F);
        await Until(() => window.IsOpen, 2, "F öffnet das Fenster");

        // Stoff suchen und wählen, füllen, kopieren
        await Click(Visible<Button>(window, b => b.GetParent() is HBoxContainer && b.GetChildCount() > 0, "Stoff"));
        await Until(() => window.Picking, 2, "Liste der Stoffe");
        await Seconds(0.3);
        Shot($"{BuildShots + 20}_stoffe");
        window.SearchForTest.Text = "granit";
        window.SearchForTest.EmitSignal(LineEdit.SignalName.TextChanged, "granit");
        await Seconds(0.3);
        Shot($"{BuildShots + 21}_suche");
        window.SearchForTest.EmitSignal(LineEdit.SignalName.TextSubmitted, "granit");
        await Until(() => !window.Picking && pole.Block != BlockIds.Stone, 2, "Stoff gewählt");
        await Seconds(0.3); // das Fenster rückt noch zurecht
        await PressButton(window, "Füllen");
        await Until(() => client.World.GetBlock(feet.Offset(0, 1, 10)) == pole.Block, 5, "gefüllt");
        await PressButton(window, "Kopieren");
        await Until(() => client.Clip is not null, 5, "kopiert");

        // Vorlagen: speichern, nachfragen, laden, löschen; eine kaputte Datei steht dabei, lässt sich aber nicht laden
        window.ShowTab(5);
        await Seconds(0.2);
        window.NameForTest.Text = "Kleine Mauer";
        await PressButton(window, "Auswahl speichern");
        await Until(() => s.Templates.Store.Has("Kleine Mauer"), 5, "gespeichert");
        File.WriteAllBytes(Path.Combine(folder, "Kaputt" + TemplateStore.Ending), [1, 2, 3, 4]);
        window.ListFiles();
        await PressButton(window, "Zwischenablage speichern");
        await Seconds(0.2);
        Shot($"{BuildShots + 22}_vorlagen");
        Visible<Button>(window, b => b.Text == "Überschreiben?", "Nachfrage");
        await PressButton(window, "Überschreiben?");
        await Seconds(0.3);

        // alle Reiter in drei Größen
        var main = GetWindow();
        var whole = main.Size;
        foreach (var (size, ui, name) in new[] { (new Vector2I(1920, 1080), 1f, ""), (new Vector2I(1280, 720), 1f, "_720"), (new Vector2I(1280, 720), 1.4f, "_720_gross") })
        {
            (main.Size, main.ContentScaleFactor) = (size, ui);
            await Seconds(0.3);
            for (int tab = 0; tab < 6; tab++)
            {
                window.ShowTab(tab);
                await Seconds(0.25);
                var frame = window.FrameForTest.GetGlobalRect();
                if (!GetViewport().GetVisibleRect().Encloses(frame)) Fail($"Reiter {tab}{name} ragt hinaus: {frame} in {GetViewport().GetVisibleRect()}");
                Shot($"{BuildShots + 23 + tab}_reiter{name}");
            }
        }
        (main.Size, main.ContentScaleFactor) = (whole, 1);
        await Seconds(0.3);

        window.ShowTab(5);
        await Seconds(0.2);
        await PressButton(window, "Löschen");
        await Seconds(0.2);
        await PressButton(window, "Wirklich löschen?");
        await Until(() => s.Templates.Store.List().Count == 1, 3, "gelöscht");
        await Tap(Key.Escape);
        await Until(() => !window.IsOpen, 2, "Esc schließt");

        foreach (var (page, shot) in new[] { ("guide:bereiche", 30), ("guide:schadensprotokoll", 31) })
        {
            s.LexiconScreen.Open(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, page);
            await Seconds(0.5);
            if (s.LexiconScreen.Overflow() is { } over) Fail($"{page}: {over}");
            Shot($"{BuildShots + shot}_lexikon");
            s.LexiconScreen.Close();
        }
        s.SetInventoryOpen(true);
        await Seconds(0.3);
        s.InventoryScreen.SetSearch("fluchtstab");
        await Seconds(0.5);
        Shot($"{BuildShots + 32}_kreativinventar");
        s.InventoryScreen.SetSearch("");
        s.SetInventoryOpen(false);
        await DamageTab(s, feet);
    }

    /// <summary>Sturz, Wolf und eigener Schlag stehen im Reiter „Schaden“; von selbst geht nichts auf.</summary>
    private async Task DamageTab(GameSession s, BlockPos feet)
    {
        var (client, server) = (s.Client, s.Server!);
        client.SendChat("/gamemode überleben");
        await Until(() => !client.Creative, 3, "Überleben");
        int before = client.DamageLog.Lines.Count;
        server.HurtPlayerForTest("Probe", 3);
        await HandTo(s, 0, new ItemStack(ToolMaterials.Id(Metal.Iron, MaterialPart.Sword), 1));
        int wolf = -1;
        bool Told(bool mine) => client.DamageLog.Lines.Skip(before).Any(l => l.Hit.Mine == mine && l.Hit.Who.Length > 0);
        for (int i = 0; i < 600 && !(Told(true) && Told(false)); i++)
        {
            if (i % 60 == 0 || Told(true) && !client.Entities.ContainsKey(wolf) && i % 10 == 0) wolf = server.SpawnWildForTest(EntityKind.Wolf, Spot(feet, 0, 0, 2)); // der letzte ist geflohen oder tot
            server.SetHealthForTest("Probe", 15);
            if (client.Entities.TryGetValue(wolf, out var it)) LookAt(s, it.Position + new Vec3d(0, 0.5, 0));
            if (i % 8 == 0 && Told(true)) client.Attack(wolf); // erst beißen lassen; der Wolf springt umher, darum ohne Zielen
            await Seconds(0.05);
        }
        foreach (string line in client.DamageLog.Lines.Select(l => l.Text)) Note("  " + line);
        await Until(() => client.DamageLog.Lines.Count > before + 2 && Told(true) && Told(false), 2, "Treffer im Protokoll");
        if (s.Hud.DamageShown || s.Hud.ChatTabsForTest[1].IsVisibleInTree()) Fail("das Protokoll zeigt sich von selbst");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        await Tap(Key.T);
        await Until(() => s.Hud.ChatOpen, 2, "T öffnet den Chat");
        await Seconds(0.3);
        Shot($"{BuildShots + 33}_chat_allgemein");
        foreach (var key in InputMap.ActionGetEvents("ui_focus_next")) key.Device = -1; // sonst zählt nur die echte Tastatur
        BuildKey(Key.Tab, true, ctrl: true);
        await Frame();
        BuildKey(Key.Tab, false, ctrl: true);
        await Until(() => s.Hud.DamageShown && s.Hud.DamageWindow.Length > 1, 2, "Strg und Tab zeigt den Schaden");
        await Seconds(0.3);
        Shot($"{BuildShots + 34}_chat_schaden");
        var main = GetWindow();
        var whole = main.Size;
        (main.Size, main.ContentScaleFactor) = (new Vector2I(1280, 720), 1.4f);
        await Seconds(0.4);
        Shot($"{BuildShots + 35}_chat_schaden_720_gross");
        var tab = s.Hud.ChatTabsForTest[1].GetGlobalRect();
        if (!GetViewport().GetVisibleRect().Encloses(tab)) Fail($"der Reiter ragt hinaus: {tab}");
        (main.Size, main.ContentScaleFactor) = (whole, 1);
        await Seconds(0.3);
        await Click(s.Hud.ChatTabsForTest[0]);
        await Until(() => !s.Hud.DamageShown, 2, "ein Klick wechselt zurück");
        await Tap(Key.Escape);
        await Until(() => !s.Hud.ChatOpen, 2, "Chat zu");
    }
}
