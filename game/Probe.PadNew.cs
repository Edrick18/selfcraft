using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>
/// Gamepad, dritter Teil (Schritt „PadNew“, Bilder <c>padn_…</c>): alles, was seit 0.40 dazukam, nur mit eingespeisten Joypad-Ereignissen. Fernrohr, Sternkarte, Kamera und
/// Sucher, Foto beschriften, Album, Holzschnitt, Fluchtstab mit dem Fenster „Bauen“, Hängebrücke, Gondel, Wurfhaken, Hund mit Halsband und Pfeife, Schneemann und Feuerwerk.
/// </summary>
public partial class Probe
{
    private async Task PadNew(GameSession s)
    {
        Defaults();
        GameSettings.ResetPadBindings();
        GameSettings.HintsShown = true;
        foreach (var (name, part) in new (string, Func<GameSession, Task>)[]
                 { ("Himmel", PadSky), ("Kamera", PadCameraWork), ("Album", PadAlbum), ("Bauen", PadBuild), ("Seile", PadSpans), ("Hund", PadDog), ("Freizeit", PadLeisure) })
        {
            var from = DateTime.UtcNow;
            try { await part(s); }
            catch (Exception e) { Fail($"{name}: {e.Message}"); Shot($"padn_zz_{name}"); }
            foreach (var axis in new[] { JoyAxis.LeftX, JoyAxis.LeftY, JoyAxis.RightX, JoyAxis.RightY, JoyAxis.TriggerLeft, JoyAxis.TriggerRight }) PadAxis(axis, 0);
            foreach (var button in new[] { JoyButton.A, JoyButton.B, JoyButton.LeftStick, JoyButton.LeftShoulder, JoyButton.RightShoulder }) PadButtonNow(button, false);
            await Seconds(0.3);
            for (int i = 0; i < 4 && !MouseCapture.Captured; i++) await PadHit(JoyButton.B);
            if (!MouseCapture.Captured) { Fail($"{name}: Mit B kommt man nicht zurück in die Welt"); MouseCapture.Capture(); }
            if (KeyMap.Held(GameAction.Sneak)) await PadHit(JoyButton.B);
            s.Client.SendChat("/gamemode überleben");
            Note($"{name}: {(DateTime.UtcNow - from).TotalSeconds:0} s");
        }
        GameSettings.HintsShown = false;
    }

    /// <summary>Ab jetzt gilt das Gamepad: einmal beide Schultern, das tut nichts.</summary>
    private async Task PadWake() => await PadHit(JoyButton.LeftShoulder, JoyButton.RightShoulder);

    private async Task PadHolds(GameSession s, int slot, ItemStack stack)
    {
        await HandTo(s, slot, stack);
        await PadWake();
        await Seconds(0.2);
    }

    /// <summary>Ein sichtbarer Knopf mit diesem deutschen Text; der Zeiger geht hin, A drückt ihn.</summary>
    private async Task PadPress(Node window, string text)
    {
        var button = window.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == text && b.IsVisibleInTree() && !b.Disabled) ?? throw new Exception($"Knopf „{text}“ fehlt");
        await PadClickOn(button);
    }

    /// <summary>Hinweise am Gamepad dürfen keine Taste und keine Maus nennen.</summary>
    private void PadHintsClean(GameSession s, string where)
    {
        string text = s.Hud.HintText.Replace('\n', '|');
        Note($"  Hinweise {where}: {text}");
        foreach (string word in new[] { "Umschalt", "Strg", "Mausrad", "Maustaste", "Rechtsklick", "Linksklick", "Leertaste" })
            if (text.Contains(word)) Fail($"Hinweise {where} nennen am Gamepad „{word}“: {text}");
    }

    // ---------------- Fernrohr und Sternkarte ----------------

    private async Task PadSky(GameSession s)
    {
        var (server, client, player) = (s.Server!, s.Client, s.Player);
        var feet = await BuildingSite(s);
        server.SetBlocks([(feet.Offset(0, 0, -2), SkyIds.Telescope)]);
        var cal = client.Calendar;
        await At(s, Math.Floor(cal.TotalDays) + 23.0 / 24);
        await PadHolds(s, 0, ItemStack.Empty);
        LookFrom(s, Spot(feet, 0, 0.05, -0.4), Spot(feet, 0, 0.7, -2));
        await Seconds(0.6);
        PadHintsClean(s, "am Fernrohr");
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => s.TelescopeScreen.IsOpen, 3, "LT öffnet das Fernrohr");
        await Seconds(0.5);
        if (!s.TelescopeScreen.IsOpen) Fail("Das Fernrohr geht gleich wieder zu");
        if (s.TelescopeScreen.Fov > 20.5f) Fail($"Der Trigger, der das Fernrohr öffnet, schiebt es gleich weiter weg ({s.TelescopeScreen.Fov:0}°)");
        double fov = s.TelescopeScreen.Fov, yaw = player.ScopeYaw;
        PadAxis(JoyAxis.TriggerRight, 1);
        await Seconds(0.5);
        PadAxis(JoyAxis.TriggerRight, 0);
        await Seconds(0.1);
        double near = s.TelescopeScreen.Fov;
        PadAxis(JoyAxis.TriggerLeft, 1);
        await Seconds(0.25);
        PadAxis(JoyAxis.TriggerLeft, 0);
        await Seconds(0.1);
        Note($"Fernrohr: {fov:0.0}° → {near:0.0}° → {s.TelescopeScreen.Fov:0.0}°");
        if (near >= fov - 1 || s.TelescopeScreen.Fov <= near + 0.5) Fail("RT und LT holen nicht heran und zurück");
        PadAxis(JoyAxis.RightX, 1);
        await Seconds(0.5);
        PadAxis(JoyAxis.RightX, 0);
        await Seconds(0.1);
        if (Math.Abs(player.ScopeYaw - yaw) < 0.02) Fail("Der rechte Stick schwenkt das Fernrohr nicht");
        Shot("padn_01_fernrohr");
        bool drawn = s.TelescopeScreen.Drawn;
        await PadHit(JoyButton.A);
        if (s.TelescopeScreen.Drawn == drawn) Fail("Am Gamepad lassen sich Linien und Namen im Fernrohr nicht umschalten");
        await PadHit(JoyButton.B);
        await Until(() => !s.TelescopeScreen.IsOpen, 3, "B beendet das Fernrohr");
        await Seconds(0.4);
        if (s.TelescopeScreen.IsOpen || KeyMap.Held(GameAction.Sneak)) Fail("Nach dem Fernrohr geht es wieder auf oder man schleicht");

        // Sternkarte zeichnen (LT halten) und ansehen
        LookFrom(s, Spot(feet, 2, 0.05, 1), Spot(feet, 2, 5, -6));
        await PadHolds(s, 0, new ItemStack(SkyIds.BlankChart, 1));
        PadAxis(JoyAxis.TriggerLeft, 1);
        await Until(() => Enumerable.Range(0, 10).Any(i => client.Inventory[i].Id == SkyIds.StarMap), 9, "mit gehaltenem LT entsteht die Sternkarte");
        PadAxis(JoyAxis.TriggerLeft, 0);
        await Seconds(0.3);
        await PadHolds(s, 0, new ItemStack(SkyIds.StarMap, 1));
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => s.StarChartScreen.IsOpen, 3, "LT öffnet die Sternkarte");
        await Seconds(0.4);
        var disc = s.StarChartScreen.DiscForTest.GetGlobalRect();
        string named = "";
        for (int i = 0; i < 14 && named.Length == 0; i++)
        {
            double a = i * 2.4;
            await PadPoint(disc.GetCenter() + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * (30 + i * 13), "Sternkarte");
            if (s.StarChartScreen.FigureForTest is >= 0 and var f) named = Selfcraft.Core.Time.Stars.Figures[f].Name;
        }
        Note($"Sternkarte: Der Zeiger nennt „{named}“");
        if (named.Length == 0) Fail("Der Zeiger nennt auf der Sternkarte kein Bild");
        Shot("padn_02_sternkarte");
        await PadHit(JoyButton.B);
        await Until(() => !s.StarChartScreen.IsOpen, 3, "B schließt die Sternkarte");
        await Until(() => MouseCapture.Captured, 2, "zurück in der Welt");
        ClearDay(s);
    }

    // ---------------- Kamera ----------------

    private ItemStack PadFind(GameSession s, ushort id) => Enumerable.Range(0, s.Client.Inventory.Size).Select(i => s.Client.Inventory[i]).FirstOrDefault(i => i.Id == id);

    private int _padPhoto;

    private async Task PadCameraWork(GameSession s)
    {
        var (server, client) = (s.Server!, s.Client);
        var feet = await BuildingSite(s);
        ClearDay(s);
        var camera = feet.Offset(0, 0, -2);
        server.SetBlocks([.. StudioIds.Group(camera, StudioIds.Make(StudioIds.Kind(StudioPart.PlateCamera), 0, 0, 0)), (feet.Offset(0, 0, -6), BlockIds.Stone), (feet.Offset(0, 1, -6), BlockIds.Planks)]);
        await Until(() => StudioIds.IsWorks(client.World.GetBlock(camera), StudioPart.PlateCamera), 5, "die Kamera steht");
        LookFrom(s, Spot(feet, 0, 0, 0.2), Spot(feet, 0, 1.5, -2));
        await PadHolds(s, 0, new ItemStack(StudioIds.Plate, 2));
        await Seconds(0.4);
        PadHintsClean(s, "an der Kamera");
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => server.StudioSlotsForTest(camera)[StudioWorks.Work].Id == StudioIds.Plate, 5, "LT steckt die Platte ein");
        await PadHolds(s, 0, ItemStack.Empty);
        await Seconds(0.4);
        PadHintsClean(s, $"an der geladenen Kamera (geduckt {KeyMap.Held(GameAction.Sneak)})");
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => s.Finder.IsOpen, 4, "LT öffnet den Sucher");
        await Seconds(0.6);
        if (!s.Finder.IsOpen) Fail("Der Sucher geht gleich wieder zu");
        float wide = s.Player.FinderFov;
        var gaze = GetViewport().GetCamera3D().GlobalBasis.Z;
        PadAxis(JoyAxis.LeftY, -1);
        await Seconds(0.5);
        PadAxis(JoyAxis.LeftY, 0);
        PadAxis(JoyAxis.RightX, 0.8f);
        await Seconds(0.2);
        PadAxis(JoyAxis.RightX, 0);
        await Seconds(0.2);
        Note($"Sucher: {wide:0}° → {s.Player.FinderFov:0}°, geschwenkt {Mathf.RadToDeg(gaze.AngleTo(GetViewport().GetCamera3D().GlobalBasis.Z)):0}°; {s.Finder.TextForTest.Replace('\n', '|')}");
        if (gaze.AngleTo(GetViewport().GetCamera3D().GlobalBasis.Z) < 0.02f) Fail("Der rechte Stick schwenkt den Sucher nicht");
        if (s.Player.FinderFov >= wide - 1) Fail("Der linke Stick holt im Sucher nicht heran");
        Shot("padn_10_sucher");
        await PadTrigger(JoyAxis.TriggerRight);
        await Until(() => server.StudioSlotsForTest(camera)[StudioWorks.Work].Id == StudioIds.Exposed, 10, "RT löst aus");
        await Until(() => !s.Finder.IsOpen && s.Hud.Visible, 4, "der Sucher geht zu");

        // Sofortbild aus der Hand, B geht zurück
        LookFrom(s, Spot(feet, 3, 0, 1), Spot(feet, 0, 1, -6));
        server.SetSlotForTest("Probe", 1, new ItemStack(StudioIds.InstantFilm, 1));
        await PadHolds(s, 0, new ItemStack(StudioIds.InstantCamera, 1));
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => client.Inventory[0].Extra == StudioIds.FilmShots, 4, "LT legt den Film ein");
        await Seconds(1.1);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => s.Finder.IsOpen, 4, "der Sucher der kleinen Kamera");
        await Seconds(0.5);
        await PadTrigger(JoyAxis.TriggerRight);
        await Until(() => PadFind(s, StudioIds.Photo).Extra != 0, 12, "das Foto kommt heraus");
        _padPhoto = PadFind(s, StudioIds.Photo).Extra;
        await PadHit(JoyButton.B);
        await Until(() => !s.Finder.IsOpen, 3, "B schließt den Sucher");
        await Seconds(0.3);
        if (s.Finder.IsOpen || KeyMap.Held(GameAction.Sneak)) Fail("Nach dem Sucher schleicht man oder er geht wieder auf");

        // Foto ansehen und mit der Bildschirmtastatur beschriften
        server.SetOffHandForTest("Probe", new ItemStack(WritingIds.InkAndQuill, 1));
        await PadHolds(s, 2, new ItemStack(StudioIds.Photo, 1, 0, _padPhoto));
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => s.PictureWindow.IsOpen && s.PictureWindow.ForTest.Shown, 6, "LT zeigt das Foto");
        await Seconds(0.4);
        if (!Pad.Keyboard.IsOpen) await PadClickOn(s.PictureWindow.ForTest.Write);
        await Seconds(0.2);
        if (!Pad.Keyboard.IsOpen) Fail("Zum Beschriften geht keine Tastatur auf");
        await PadSpell("hof");
        Shot("padn_11_foto_beschriften");
        await PadHit(JoyButton.Start);
        await Seconds(0.3);
        if (client.Pictures.Heads.GetValueOrDefault(_padPhoto)?.Title != "hof") await PadPress(s.PictureWindow, "Beschriften");
        await Until(() => client.Pictures.Heads.GetValueOrDefault(_padPhoto)?.Title == "hof", 4, "der Titel steht");
        await PadHit(JoyButton.B);
        await Until(() => !s.PictureWindow.IsOpen, 3, "B schließt das Foto");
        server.SetOffHandForTest("Probe", ItemStack.Empty);
    }

    private async Task PadAlbum(GameSession s)
    {
        var (server, client) = (s.Server!, s.Client);
        var feet = await BuildingSite(s);
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 2, -8));
        server.ClearInventoryForTest("Probe");
        for (int i = 1; i <= 3; i++) server.SetSlotForTest("Probe", i, new ItemStack(StudioIds.Photo, 1, 0, _padPhoto != 0 ? _padPhoto : server.AddPictureForTest(PictureKind.Instant, new byte[PictureCodec.Bytes], "Bild", "Probe")));
        await PadHolds(s, 0, new ItemStack(StudioIds.Album, 1));
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => s.AlbumWindow.IsOpen, 4, "LT öffnet das Album");
        await Seconds(0.6);
        int loose = s.AlbumWindow.ForTest.Loose;
        for (int i = 0; i < loose; i++)
        {
            var thumb = s.AlbumWindow.LooseForTest.First(t => t.IsVisibleInTree());
            await PadClickOn(thumb);
            await Until(() => s.AlbumWindow.ForTest.Loose < loose - i, 4, $"das Bild {i + 1} klebt");
            await Seconds(0.3);
        }
        int at = s.AlbumWindow.ForTest.At;
        await PadHit(JoyButton.LeftShoulder);
        await Seconds(0.3);
        int back = s.AlbumWindow.ForTest.At;
        await PadHit(JoyButton.RightShoulder);
        await Seconds(0.3);
        Note($"Album: lose {loose} → {s.AlbumWindow.ForTest.Loose}, Seite {at} → LB {back} → RB {s.AlbumWindow.ForTest.At}");
        if (back == at || s.AlbumWindow.ForTest.At != at) Fail("LB und RB blättern das Album nicht");
        Shot("padn_20_album");
        await PadHit(JoyButton.B);
        await Until(() => !s.AlbumWindow.IsOpen, 3, "B schließt das Album");

        // Holzstock: mit gehaltenem A und dem Stick schneiden, X macht es glatt
        server.SetSlotForTest("Probe", 4, new ItemStack(ItemIds.FlintKnife, 1));
        await PadHolds(s, 5, new ItemStack(StudioIds.WoodBlock, 1));
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => s.WoodcutWindow.IsOpen, 4, "LT legt den Holzstock unter das Messer");
        await Seconds(0.4);
        var canvas = s.WoodcutWindow.ForTest.Canvas.GetGlobalRect();
        int Cuts() { int n = 0; for (int y = 0; y < PictureCodec.CutHigh; y++) for (int x = 0; x < PictureCodec.CutWide; x++) if (!PictureCodec.CutAt(s.WoodcutWindow.ForTest.Cut, x, y)) n++; return n; }
        int whole = Cuts();
        async Task Drag(JoyButton button)
        {
            await PadPoint(canvas.Position + canvas.Size * 0.3f, "Holzstock");
            PadButtonNow(button, true);
            await Seconds(0.1);
            PadAxis(JoyAxis.LeftX, 0.7f);
            PadAxis(JoyAxis.LeftY, 0.25f);
            await Seconds(0.35);
            PadAxis(JoyAxis.LeftX, 0);
            PadAxis(JoyAxis.LeftY, 0);
            await Seconds(0.1);
            PadButtonNow(button, false);
            await Seconds(0.2);
        }
        await Drag(JoyButton.A);
        int carved = Math.Abs(Cuts() - whole);
        Shot("padn_21_holzstock");
        await Drag(JoyButton.X);
        int smooth = Math.Abs(Cuts() - whole);
        Note($"Holzstock: A schneidet {carved} Punkte, danach mit X noch {smooth}");
        if (carved < 20 || smooth >= carved) Fail("Mit A und X lässt sich der Holzstock nicht schneiden und glätten");
        await PadPress(s.WoodcutWindow, "Fertig schneiden");
        await Until(() => PadFind(s, StudioIds.Woodcut).Extra != 0, 4, "der Holzschnitt ist fertig");
    }

    // ---------------- Fluchtstab ----------------

    private async Task PadBuild(GameSession s)
    {
        var (client, pole) = (s.Client, s.Player.Pole);
        var feet = await BuildSite(s);
        await PadWake();
        pole.Mode = PoleMode.Select;
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, -3, -0.1, 8));
        await Seconds(0.4);
        PadHintsClean(s, "mit dem Fluchtstab");
        await PadTrigger(JoyAxis.TriggerRight);
        await Until(() => client.Build.First is not null, 3, "RT setzt die erste Ecke");
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 3, -0.1, 11));
        await Seconds(0.4);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => client.Build.Box is { SizeX: > 3 }, 3, "LT setzt die zweite Ecke");
        // Seite schieben: L3 halten und RB (am Gamepad die Plätze der Leiste)
        LookFrom(s, Spot(feet, 0, 3, 16), Spot(feet, 0, 0, 9));
        await Seconds(0.4);
        var box = client.Build.Box!.Value;
        int slot = client.Inventory.Selected;
        PadButtonNow(JoyButton.LeftStick, true);
        await Seconds(0.25);
        int side = s.Player.PoleSide;
        await PadHit(JoyButton.LeftShoulder);
        PadButtonNow(JoyButton.LeftStick, false);
        await Seconds(0.4);
        Note($"L3 und LB: Seite {side}, Auswahl {box.SizeX}×{box.SizeY}×{box.SizeZ} → {client.Build.Box?.SizeX}×{client.Build.Box?.SizeY}×{client.Build.Box?.SizeZ}, Platz {slot} → {client.Inventory.Selected}");
        if (client.Build.Box == box || client.Inventory.Selected != slot) Fail("Mit L3 und LB lässt sich die Seite der Auswahl nicht schieben");
        if (client.Inventory.Selected != slot) client.SelectSlot(slot);
        await Seconds(0.2);
        await PadHit(JoyButton.DpadUp);
        await Until(() => s.BuildWindow.IsOpen, 3, "Kreuz hoch öffnet das Fenster „Bauen“");
        await Seconds(0.4);
        Shot("padn_30_bauen");
        await PadPress(s.BuildWindow, "Füllen");
        await BuildIdle(s, "gefüllt");
        await PadPress(s.BuildWindow, "Kopieren");
        await Until(() => client.Clip is not null, 5, "kopiert");
        // Stoff suchen mit der Tastatur des Bildschirms
        await PadClickOn(Visible<Button>(s.BuildWindow, b => b.GetParent() is HBoxContainer && b.GetChildCount() > 0, "Stoff"));
        await Until(() => s.BuildWindow.Picking, 2, "Liste der Stoffe");
        await Seconds(0.3);
        if (!Pad.Keyboard.IsOpen) await PadClickOn(s.BuildWindow.SearchForTest);
        await Seconds(0.2);
        if (!Pad.Keyboard.IsOpen) Fail("Die Suche im Fenster „Bauen“ öffnet keine Tastatur");
        else
        {
            await PadSpell("granit");
            Shot("padn_31_stoffe");
            await PadHit(JoyButton.Start);
        }
        await Seconds(0.3);
        if (s.BuildWindow.Picking) await PadHit(JoyButton.B);
        await Until(() => !s.BuildWindow.Picking, 2, "zurück aus der Liste");
        Note($"Stoff nach der Suche: {BlockRegistry.Get(pole.Block).Name}");
        int tab = s.BuildWindow.Tab;
        await PadHit(JoyButton.RightShoulder);
        await Seconds(0.2);
        if (s.BuildWindow.Tab == tab) Fail("RB blättert im Fenster „Bauen“ nicht zum nächsten Reiter");
        await PadHit(JoyButton.B);
        await Until(() => !s.BuildWindow.IsOpen, 3, "B schließt „Bauen“");
    }

    // ---------------- Hängebrücke, Gondel, Wurfhaken ----------------

    private async Task PadSpans(GameSession s)
    {
        var (server, client, player) = (s.Server!, s.Client, s.Player);
        var feet = await SpanGorge(s, 4, 6);
        BlockPos[] posts = [feet.Offset(-5, 0, -4), feet.Offset(-5, 0, -2), feet.Offset(5, 0, -4), feet.Offset(5, 0, -2)];
        BlockPos drive = feet.Offset(-8, 2, 4), turn = feet.Offset(8, 2, 4);
        server.SetBlocks([.. posts.Select(p => (p, SpanIds.Post)), (drive, SpanIds.Drive + 2), (turn, SpanIds.Turn + 2),
            .. new[] { drive, turn }.SelectMany(p => new[] { (p.Offset(0, -1, 0), BlockIds.Stone), (p.Offset(0, -2, 0), BlockIds.Stone) })]);
        await Until(() => client.World.GetBlock(turn) == SpanIds.Turn + 2, 5, "Pfosten und Stationen");
        await PadHolds(s, 0, new ItemStack(SpanIds.RopeItem(0), 32));
        LookFrom(s, Spot(feet, -7, 0, -3), posts[0].Center);
        await Seconds(0.4);
        PadHintsClean(s, "am Pfosten");
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => client.SpanStart is not null, 3, "LT macht das Seil fest");
        LookFrom(s, Spot(feet, 7, 0, -3), posts[2].Center);
        await Seconds(0.4);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => client.World.Spans.Bridges.Count == 1, 4, "LT spannt die Brücke");
        await PadHolds(s, 0, new ItemStack(BlockIds.BirchPlanks, 40));
        LookFrom(s, Spot(feet, -4.6, 0, -3), Spot(feet, -2.3, -0.45, -3));
        await Seconds(0.4);
        PadHintsClean(s, "an der Brücke");
        await PadHit(JoyButton.B);
        await Seconds(0.2);
        if (!KeyMap.Held(GameAction.Sneak)) Fail("B schleicht nicht");
        PadHintsClean(s, "geduckt an der Brücke");
        await PadTrigger(JoyAxis.TriggerLeft);
        await PadHit(JoyButton.B);
        await Until(() => client.World.Spans.Bridges.First().Planks.All(p => p != 0), 4, "geduckt legt LT alle Bretter");
        Shot("padn_40_bruecke");

        await PadHolds(s, 0, new ItemStack(SpanIds.SteelRope, 24));
        LookFrom(s, Spot(feet, -8, 0, 7), drive.Center);
        await Seconds(0.4);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => client.SpanStart == drive, 3, "Stahlseil am Antrieb");
        LookFrom(s, Spot(feet, 8, 0, 7), turn.Center);
        await Seconds(0.4);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => client.World.Spans.Cables.Count == 1, 4, "das Seil hängt");
        await PadHolds(s, 0, new ItemStack(SpanIds.Gondola, 1));
        LookFrom(s, Spot(feet, -8, 0, 7), drive.Center);
        await Seconds(0.4);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => client.World.Spans.Cars.Count == 1, 4, "die Gondel hängt");
        await PadHolds(s, 0, ItemStack.Empty);
        var car = client.World.Spans.Cars.First();
        var line = client.World.Spans.LineFrom(car.Home) ?? throw new Exception("keine Strecke");
        LookFrom(s, car.Floor(line) + new Vec3d(0, feet.Y - car.Floor(line).Y, 2.2), car.Floor(line) + new Vec3d(0, 1, 0));
        await Seconds(0.5);
        PadHintsClean(s, "an der Gondel");
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => player.InGondola, 4, "LT steigt ein");
        await Seconds(0.5);
        PadHintsClean(s, "in der Gondel");
        Shot("padn_41_gondel");
        await PadHit(JoyButton.B);
        await Until(() => !player.InGondola, 4, "B steigt aus");
        await Seconds(0.3);
        if (KeyMap.Held(GameAction.Sneak)) { Note("nach dem Aussteigen schleicht man noch (B war angetippt)"); await PadHit(JoyButton.B); }

        // Wurfhaken
        await PadHolds(s, 0, new ItemStack(SpanIds.Grapple, 1));
        LookFrom(s, Spot(feet, 0, -5, -8), Spot(feet, 4, 1.3, -8));
        await Seconds(0.8);
        await PadTrigger(JoyAxis.TriggerLeft);
        await Until(() => client.World.Spans.Hooks.Count == 1, 5, "LT wirft den Haken");
    }

    // ---------------- Hund ----------------

    private async Task PadDog(GameSession s)
    {
        var (server, client) = (s.Server!, s.Client);
        var feet = await Paddock(s, 9, 9, 12);
        int dog = server.SpawnPetForTest(EntityKind.Dog, Breeds.HuntDog, Spot(feet, 0, 0, 2), "Probe");
        await Until(() => client.Entities.ContainsKey(dog), 5, "der Hund");
        async Task<bool> OnDog(Func<bool> done, bool sneak = false)
        {
            for (int go = 0; go < 8 && !done(); go++)
            {
                s.Player.Body.Position = Spot(feet, 0, 0, 0);
                server.MoveAnimalForTest(dog, Spot(feet, 0, 0, 1.9));
                await Seconds(0.3);
                LookAt(s, server.PositionForTest(dog)!.Value + new Vec3d(0, 0.3, 0));
                await Seconds(0.15);
                if (go == 0) PadHintsClean(s, sneak ? "geduckt am Hund" : "am Hund");
                await PadTrigger(JoyAxis.TriggerLeft);
                await Seconds(0.5);
            }
            return done();
        }
        await PadHolds(s, 0, new ItemStack(PetIds.Collar, 1) { Hue = 1 + (int)Dye.Red });
        if (!await OnDog(() => s.PetNameWindow is { IsOpen: true })) throw new Exception("LT legt kein Halsband an, das Namensfenster fehlt");
        await Seconds(0.4);
        if (!Pad.Keyboard.IsOpen) Fail("Im Namensfenster geht keine Tastatur auf");
        else
        {
            await PadSpell("bello");
            Shot("padn_50_hund");
            await PadHit(JoyButton.Start);
        }
        await Until(() => server.PetForTest(dog)!.Name.Equals("bello", StringComparison.OrdinalIgnoreCase), 5, "der Name kommt an");
        if (s.PetNameWindow!.IsOpen) await PadHit(JoyButton.B);
        await Until(() => MouseCapture.Captured, 3, "zurück in der Welt");
        await PadHolds(s, 0, ItemStack.Empty);
        bool stay = (server.PetForTest(dog)!.Order == PetOrder.Stay);
        await PadHit(JoyButton.B);
        if (!await OnDog(() => (server.PetForTest(dog)!.Order == PetOrder.Stay) != stay, sneak: true)) Fail("Geduckt sagt LT dem Hund nicht, dass er bleiben soll");
        await PadHit(JoyButton.B);
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 30);
    }

    // ---------------- Feuerwerk, Brunnen, Schneemann, Becken ----------------

    private async Task PadLeisure(GameSession s)
    {
        var (server, client) = (s.Server!, s.Client);
        var feet = await BuildingSite(s);
        ushort Rocket = LeisureIds.RocketOf(BurstShape.Willow, 2);
        var rocket = feet.Offset(0, 0, -3);
        server.SetBlocks([(rocket, Rocket)]);
        await Until(() => client.World.GetBlock(rocket) == Rocket, 4, "die Rakete steht");
        await PadHolds(s, 0, new ItemStack(BlockIds.Torch, 1));
        LookFrom(s, Spot(feet, 0, 0, -0.6), rocket.Center);
        await Seconds(0.4);
        PadHintsClean(s, "an der Rakete");
        if (!s.Hud.HintText.Contains(InTongue("anzünden", "light"))) Fail($"Mit der Fackel an der Rakete steht „{s.Hud.HintText}“ statt „anzünden“");
        PadAxis(JoyAxis.TriggerLeft, 1);
        bool flew = false;
        for (double t = 0; t < 12 && !flew; t += 0.1) { await Seconds(0.1); flew = client.World.GetBlock(rocket) == BlockIds.Air; if (t > 2) PadAxis(JoyAxis.TriggerLeft, 0); }
        if (!flew) Fail("Mit LT und der Fackel steigt keine Rakete");
    }
}
