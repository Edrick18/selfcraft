using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Karte: die Schalter beim Erstellen einer Welt, große und kleine Karte in beiden Aussehen, Bedienung mit Maus und Tasten, Laufzeit mit und ohne.
/// </summary>
public partial class Probe
{
    private static void MapKeyPress(Key key)
    {
        foreach (bool down in new[] { true, false })
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down });
    }

    /// <summary>Maus an dieser Stelle des Bildschirms: bewegen, und wenn verlangt eine Taste oder ein Rasten des Rads.</summary>
    private static void MapMouse(Vector2 at, MouseButton button = MouseButton.None, bool pressed = true) => Input.ParseInputEvent(button == MouseButton.None
        ? new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at }
        : new InputEventMouseButton { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = pressed });

    /// <summary>Vor der Welt: die Seite „Neue Welt“ und die Ladezeit mit und ohne Karte.</summary>
    private async Task WorldMapMenu()
    {
        var menu = _main.Menu ?? throw new Exception("kein Hauptmenü");
        var page = menu.ShowNewWorld();
        page.ChooseOwn();
        page.Rules.ShowGroup(RuleGroup.Map);
        await Seconds(0.6);
        Shot("karte_01_neue_welt");
        var rows = page.Rules.Rows.Where(r => r.Rule.Group == RuleGroup.Map).ToList();
        var boxes = rows.Select(r => r.Switch!).ToList();
        Note("Schalter: " + string.Join(", ", rows.Select(r => $"{r.Rule.Name} {r.Shown.Text}")));
        if (boxes.Count < 2 || !boxes[0].ButtonPressed || boxes[1].ButtonPressed) Fail("Neue Welt: Vorgabe ist Karte an, Farbe aus");
        boxes[1].ButtonPressed = true;
        boxes[0].ButtonPressed = false;
        await Seconds(0.3);
        if (!boxes[1].Disabled) Fail("Neue Welt: ohne Karte ist auch die Farbe nicht wählbar");
        Shot("karte_02_neue_welt_ohne");

        // Die erste Welt zählt nicht: Da übersetzt der Rechner noch Shader und Code. Danach abwechselnd, damit nicht die Reihenfolge misst
        bool first = true;
        foreach (bool map in new[] { true, true, false, true, false })
        {
            string folder = $"ladezeit_{(map ? "mit" : "ohne")}";
            if (Directory.Exists(Path.Combine(Main.SavesDirectory, folder))) Directory.Delete(Path.Combine(Main.SavesDirectory, folder), true);
            var start = Time.GetTicksMsec();
            _main.StartLocal(folder, "Ladezeit", 20261438, "Probe", new WorldSettings { AllowMap = map, ColorAccurateWorldMap = true });
            var s = _main.Session ?? throw new Exception("Welt wurde nicht gestartet");
            GameSettings.MiniMapShown = map;
            double loaded = 0, cost = 0, worst = 0, longest = 0;
            int frames = 0;
            int want = (from x in Enumerable.Range(-9, 19) from z in Enumerable.Range(-9, 19) where x * x + z * z <= s.Client.ViewDistance * (s.Client.ViewDistance + 1) select 1).Count() * WorldConstants.ChunkColumnHeight;
            ulong last = Time.GetTicksUsec();
            while ((!s.Loaded || s.Client.World.Count < want * 0.98 || s.MapWaiting > 0) && Time.GetTicksMsec() - start < 60000)
            {
                await Frame();
                ulong now = Time.GetTicksUsec();
                longest = Math.Max(longest, (now - last) / 1000.0);
                last = now;
                frames++;
                cost += s.MapMilliseconds;
                worst = Math.Max(worst, s.MapMilliseconds);
                if (loaded == 0 && s.Loaded) loaded = (Time.GetTicksMsec() - start) / 1000.0;
            }
            double all = (Time.GetTicksMsec() - start) / 1000.0;
            if (s.Client.MapAllowed != map) Fail("Die Welt hat ihre Karteneinstellung nicht bekommen");
            Note($"Laden {(map ? "mit" : "ohne")} Karte{(first ? " (Aufwärmen, zählt nicht)" : "")}: Welt begehbar nach {loaded:0.00} s, alle {s.Client.World.Count} Chunks nach {all:0.00} s, {frames} Bilder, längstes {longest:0} ms; "
                 + $"Karte zusammen {cost:0} ms, je Bild {cost / Math.Max(1, frames):0.00} ms im Mittel, höchstens {worst:0.0} ms");
            first = false;
            s.SetProcess(false); // sonst meldet die Sitzung im selben Bild noch „Verbindung verloren“ und öffnet ein zweites Menü
            var watch = Time.GetTicksUsec();
            s.Shutdown();
            Note($"  Verlassen in {(Time.GetTicksUsec() - watch) / 1000.0:0} ms, Kartenordner {(Directory.Exists(Path.Combine(Main.MapsDirectory, MapStore.FolderName(s.Client.MapKey))) ? "angelegt" : "nicht angelegt")}");
            _main.ShowMenu(null);
            await Seconds(0.5);
        }
        GameSettings.MiniMapShown = false;
    }

    private async Task WorldMap(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter klar");
        var home = s.Player.WorldPosition;

        // Eine Runde um den Start, damit es etwas zu sehen gibt: immer so weit, dass sich die geladenen Kreise berühren
        double cost = 0, worst = 0, pause = 0; // pause: so lange hielt das Aufräumen des Speichers alles an, im teuersten Bild
        var held = GC.GetTotalPauseDuration();
        (double Learn, double Store, double Sheets) parts = default;
        int frames = 0;
        async Task Arrive()
        {
            double waited = 0;
            while (waited < 12)
            {
                await Frame();
                waited += GetProcessDeltaTime();
                cost += s.MapMilliseconds;
                var now = GC.GetTotalPauseDuration();
                if (s.MapMilliseconds > worst) (worst, parts, pause) = (s.MapMilliseconds, s.MapCosts, (now - held).TotalMilliseconds);
                held = now;
                frames++;
                var c = s.Player.WorldPosition.ToBlockPos().Chunk;
                int here = 0;
                for (int x = -7; x <= 7; x++)
                for (int z = -7; z <= 7; z++)
                    if (x * x + z * z <= 49 && s.MapStore.ColumnAt((c.X + x) * 32 + 16, (c.Z + z) * 32 + 16) is not null) here++;
                if (here >= 140 && s.MapWaiting == 0) return;
            }
        }
        var way = new List<(int X, int Z)>();
        for (int x = -2; x <= 2; x++)
        for (int z = -1; z <= 1; z++) way.Add((x * 400, (x % 2 == 0 ? z : -z) * 400));
        foreach (var (x, z) in way)
        {
            // auf den Boden, nicht in die Luft: Wer von oben kommt, stürzt sich zu Tode
            int gx = (int)home.X + x, gz = (int)home.Z + z, ground = Math.Max(server.Generator.SurfaceHeight(gx, gz), server.Generator.WaterLevel(gx, gz));
            s.Client.SendChat(FormattableString.Invariant($"/tp {home.X + x:0.0} {ground + 1.1:0.0} {home.Z + z:0.0}"));
            await Until(() => Math.Abs(s.Player.WorldPosition.X - home.X - x) < 3 && Math.Abs(s.Player.WorldPosition.Z - home.Z - z) < 3, 5, $"bei {x},{z}");
            await Arrive();
            s.Client.SendChat("/heilen");
        }
        s.Client.SendChat(FormattableString.Invariant($"/tp {home.X:0.0} {home.Y + 0.2:0.0} {home.Z:0.0}"));
        await Until(() => (s.Player.WorldPosition - home).Length < 6, 5, "wieder zu Hause");
        await Arrive();
        await Seconds(2);
        if (s.Hud.DeathVisible) Fail("Karte: die Figur ist unterwegs gestorben");
        Note($"Erkundet: {s.MapStore.TilesInMemory} Kacheln, {s.MapStore.BytesInMemory / 1e6:0.0} MB; Karte je Bild {cost / frames:0.000} ms im Mittel, höchstens {worst:0.0} ms (davon Eintragen {parts.Learn:0.0}, Speichern {parts.Store:0.0}, Bilder {parts.Sheets:0.0}; Aufräumen des Speichers in diesem Bild {pause:0.0} ms)");

        // Ein kleines Dorf am Start: Gebautes kommt nach
        var feet = home.ToBlockPos();
        var houses = new List<(BlockPos, ushort)>();
        foreach (var (hx, hz, w, d) in new[] { (12, 6, 9, 7), (26, 4, 7, 7), (14, 20, 7, 10), (30, 17, 11, 8) })
            for (int x = 0; x < w; x++)
            for (int z = 0; z < d; z++) houses.Add((new BlockPos(feet.X + hx + x, feet.Y + 6 + Math.Min(z, d - 1 - z), feet.Z + hz + z), BlockIds.Planks));
        server.SetBlocks([.. houses]);
        await Until(() => MapGround.KindOf(s.MapStore.ColumnAt(feet.X + 14, feet.Z + 8)?.Block ?? 0) == MapKind.Built, 5, "Dächer stehen auf der Karte");

        async Task Sharp(string what)
        {
            double waited = 0;
            await Frame();
            await Frame();
            while (!s.MapSheets.Complete && waited < 15)
            {
                await Frame();
                waited += GetProcessDeltaTime();
            }
            if (!s.MapSheets.Complete) Fail($"{what}: Kartenbilder nach 15 s nicht fertig");
            await Seconds(0.3);
        }
        async Task Look(bool color)
        {
            s.Client.SendChat(color ? "/karte farbig" : "/karte pergament");
            await Until(() => s.Client.MapColor == color, 5, "Aussehen der Karte");
        }

        // Bedienung
        MapKeyPress(Key.M);
        await Until(() => s.MapScreen.IsOpen, 2, "M öffnet die Karte");
        foreach (bool color in new[] { false, true })
        {
            await Look(color);
            string look = color ? "farbig" : "pergament";
            foreach (var (zoom, name) in new[] { (4.0, "nah"), (2.0, "mitte"), (1.0, "weit"), (0.4, "fern") })
            {
                s.MapScreen.SetZoom(zoom);
                s.MapScreen.CenterOnMe();
                await Sharp(look + " " + name);
                Shot($"karte_1{(color ? 5 : 0)}_{look}_{name}");
            }
        }
        await Look(false);
        s.MapScreen.SetZoom(2);
        s.MapScreen.CenterOnMe();
        await Sharp("Bedienung");
        var field = s.MapScreen.Places.Field;
        var pointer = field.Position + field.Size * new Vector2(0.7f, 0.3f);
        MapMouse(pointer);
        await Seconds(0.1);
        Note("Unter der Maus: " + s.MapScreen.PlaceText);
        if (!s.MapScreen.PlaceText.StartsWith("X ")) Fail("Koordinaten unter der Maus fehlen");
        var before = s.MapScreen.View.ToWorld(pointer - field.Position);
        MapMouse(pointer, MouseButton.WheelUp);
        MapMouse(pointer, MouseButton.WheelUp);
        await Seconds(0.6);
        var after = s.MapScreen.View.ToWorld(pointer - field.Position);
        Note($"Mausrad: Maßstab {s.MapScreen.View.Scale:0.000}, Stelle unter der Maus {before.X:0.00}, {before.Z:0.00} → {after.X:0.00}, {after.Z:0.00}");
        if (Math.Abs(s.MapScreen.View.Scale - 2 * 1.25 * 1.25) > 0.01) Fail("Mausrad zoomt nicht um zwei Rasten");
        if (Math.Abs(before.X - after.X) + Math.Abs(before.Z - after.Z) > 0.1) Fail("Der Zoom hält die Stelle unter der Maus nicht fest");
        var view = s.MapScreen.View;
        MapMouse(pointer, MouseButton.Left);
        var to = pointer + new Vector2(-120, 60);
        Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Position = to, GlobalPosition = to, Relative = to - pointer, ButtonMask = MouseButtonMask.Left });
        await Seconds(0.1);
        MapMouse(to, MouseButton.Left, false);
        await Seconds(0.1);
        double moved = (s.MapScreen.View.CenterX - view.CenterX) * view.Scale;
        Note($"Ziehen um −120 Bildpunkte verschiebt die Mitte um {moved:0.0}");
        if (Math.Abs(moved - 120) > 1.5) Fail("Ziehen verschiebt die Karte nicht mit der Maus");
        Shot("karte_20_gezogen");

        // Ein Mitspieler: blauer Punkt mit Namen, auch auf der kleinen Karte
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist da");
                int bx = (int)home.X + 40, bz = (int)home.Z - 24;
                s.Client.SendChat(FormattableString.Invariant($"/tp {bx + 0.5:0.0} {server.Generator.SurfaceHeight(bx, bz) + 1.1:0.0} {bz + 0.5:0.0} Bernd"));
                await Until(() => server.PositionForTest("Bernd") is { } p && Math.Abs(p.X - bx) < 3 && Math.Abs(p.Z - bz) < 3, 5, "der Server hat Bernd versetzt");
                bernd.SendMove(server.PositionForTest("Bernd")!.Value, 0.6f, 0); // die anderen erfahren den Ort erst mit seiner nächsten Bewegung
                await Until(() => s.MapScreen.Others().Any(o => o.Name == "Bernd" && Math.Abs(o.At.X - bx) < 3 && Math.Abs(o.At.Z - bz) < 3), 5, "Bernd steht auf der Karte, wo er ist");
                GameSettings.MapWindow = 60;
                GameSettings.MiniMapShown = true;
                s.MapScreen.SetZoom(4);
                s.MapScreen.CenterOnMe();
                await Sharp("Mitspieler");
                Shot("karte_25_mitspieler");
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }
        await Until(() => !s.MapScreen.Others().Any(), 5, "Bernd ist wieder weg");
        s.MapScreen.SetZoom(3.125);

        // Fenster und kleine Karte
        GameSettings.MiniMapShown = true;
        foreach (var (percent, size, zoom, color) in new[] { (40, 160, 1.0, true), (60, 220, 1.0, false), (80, 220, 1.0, true), (100, 340, 2.0, false) })
        {
            GameSettings.MapWindow = percent;
            GameSettings.MiniMapSize = size;
            GameSettings.MiniMapZoom = zoom;
            await Look(color);
            s.MapScreen.FitWindow();
            await Seconds(0.2);
            s.MapScreen.CenterOnMe();
            await Sharp($"Fenster {percent} %");
            var (window, _) = s.MapScreen.Places;
            Note($"Fenster {percent} %: {window.Size.X:0} x {window.Size.Y:0} Bildpunkte, kleine Karte {s.MiniMap.Place}");
            if (s.MiniMap.Place.Intersects(window)) Fail($"Fenster {percent} %: Die kleine Karte liegt halb unter der großen");
            if (percent <= 60 != s.MiniMap.Place.HasArea()) Fail($"Fenster {percent} %: Die kleine Karte ist neben der großen {(percent <= 60 ? "nicht mehr" : "noch")} da");
            Shot($"karte_3_fenster_{percent}");
        }
        GameSettings.MapWindow = MapRules.StartWindow;
        s.MapScreen.ChangeMini(() => GameSettings.MiniMapSize = MapRules.StartMiniSize);
        await Seconds(0.3);
        if (!s.MiniMap.Place.HasArea()) Fail("Wird an der kleinen Karte gestellt, muss sie sich zeigen");
        Shot("karte_35_mini_verstellt");
        MapKeyPress(Key.Escape);
        await Until(() => !s.MapScreen.IsOpen, 2, "Esc schließt die Karte");

        // Die kleine Karte gehört in die Ecke, die Info-Tafel darunter, und das Angeschaute oben in der Mitte bleibt frei
        void Corner(string what, bool on)
        {
            var place = s.MiniMap.Place;
            var screen = s.GetViewport().GetVisibleRect();
            var (board, looked) = s.Hud.PlacesForTest();
            if (on != place.HasArea()) Fail($"{what}: kleine Karte {(on ? "fehlt" : "ist noch da")}");
            if (on && (place.Position.Y > 10 || screen.End.X - place.End.X > 10)) Fail($"{what}: Die kleine Karte liegt nicht in der Ecke ({place})");
            if (!on && board.Position.Y != 10) Fail($"{what}: Die Info-Tafel hängt nicht wieder oben ({board})");
            if (!screen.Encloses(board) || on && board.Position.Y < place.End.Y && board.End.X > place.Position.X) Fail($"{what}: Die Info-Tafel ({board}) hängt nicht frei unter oder (im kleinen Fenster) neben der kleinen Karte ({place})");
            if (looked.HasArea() && (looked.Intersects(place) || looked.Intersects(board) || !screen.Encloses(looked))) Fail($"{what}: Das Angeschaute ({looked}) steht nicht frei (kleine Karte {place}, Tafel {board})");
            Note($"{what}: kleine Karte {place}, Tafel {board}, Angeschautes {looked}, Bildschirm {screen.Size}");
        }
        GameSettings.MiniMapShown = false;
        s.Player.Body.Pitch = -0.7;
        await Seconds(0.4);
        Corner("ohne kleine Karte", false);
        MapKeyPress(Key.F6);
        await Seconds(0.2);
        if (!s.MiniMap.Place.HasArea()) Fail("F6 zeigt die kleine Karte nicht");
        foreach (var (size, zoom, color, name) in new[]
                 {
                     (MapRules.StartMiniSize, 1.0, false, "vorgabe"), (MapRules.MinMiniSize, 0.5, false, "klein_weit"), (MapRules.MinMiniSize, 2.0, true, "klein_nah"),
                     (MapRules.MaxMiniSize, 0.5, true, "gross_weit"), (MapRules.MaxMiniSize, 2.0, false, "gross_nah"),
                 })
        {
            GameSettings.MiniMapSize = size;
            GameSettings.MiniMapZoom = zoom;
            await Look(color);
            await Seconds(0.3);
            await Sharp("kleine Karte " + name);
            Shot($"karte_4_mini_{name}");
            Corner(name, true);
        }
        var whole = s.GetWindow().Size;
        foreach (var small in new[] { new Vector2I(1024, 600), new Vector2I(720, 480) })
        {
            s.GetWindow().Size = small;
            await Seconds(0.4);
            Corner($"Spielfenster {small.X} x {small.Y}", true);
            Shot($"karte_4_mini_spielfenster_{small.X}");
            s.SetMapOpen(true);
            await Seconds(0.3);
            var (window, _) = s.MapScreen.Places;
            Note($"  große Karte darin {window}");
            if (!s.GetViewport().GetVisibleRect().Encloses(window)) Fail($"Die große Karte ragt aus dem Spielfenster ({window})");
            Shot($"karte_4_gross_spielfenster_{small.X}");
            s.SetMapOpen(false);
        }
        s.GetWindow().Size = whole;
        await Seconds(0.4);
        MapKeyPress(Key.F6);
        await Seconds(0.2);
        Corner("F6 aus", false);
        GameSettings.MiniMapShown = true;
        s.Player.Body.Pitch = -0.1;
        GameSettings.MiniMapSize = MapRules.StartMiniSize;
        GameSettings.MiniMapZoom = MapRules.StartMiniZoom;

        // Pausenmenü
        await Look(false);
        s.SetPaused(true);
        s.Pause.ShowMapPage();
        await Seconds(0.4);
        await Sharp("Pausenmenü");
        Shot("karte_50_pause");
        MapKeyPress(Key.Escape);
        await Seconds(0.2);
        if (!s.Pause.Visible) Fail("Esc geht von der Seite „Karte“ erst zurück zum Pausenmenü");
        s.SetPaused(false);

        // Bildzeit
        GameSettings.MiniMapShown = false;
        await Seconds(1);
        await MeasureFps("Bildrate ohne Karte", 4, t => s.Player.Body.Yaw += t * 0.8);
        GameSettings.MiniMapShown = true;
        await Seconds(1);
        await MeasureFps("Bildrate mit kleiner Karte (Pergament)", 4, t => s.Player.Body.Yaw += t * 0.8);
        await Look(true);
        await Seconds(1);
        await MeasureFps("Bildrate mit kleiner Karte (farbig)", 4, t => s.Player.Body.Yaw += t * 0.8);
        GameSettings.MapWindow = 100;
        s.SetMapOpen(true);
        await Sharp("Bildrate");
        await MeasureFps("Bildrate mit großer Karte über das ganze Bild (farbig)", 4, _ => { });
        await Look(false);
        await Seconds(1);
        await MeasureFps("Bildrate mit großer Karte über das ganze Bild (Pergament)", 4, _ => { });
        double most = 0;
        parts = default;
        await MeasureFps("Bildrate beim Ziehen über die Karte", 4, t =>
        {
            var v = s.MapScreen.View;
            s.MapScreen.GoTo(v.CenterX + Math.Cos(Time.GetTicksMsec() / 700.0) * 900 * t, v.CenterZ + t * 200);
            if (s.MapMilliseconds > most) (most, parts) = (s.MapMilliseconds, s.MapCosts);
        });
        Note($"  dabei Karte im Spiel-Thread höchstens {most:0.0} ms (Eintragen {parts.Learn:0.0}, Speichern {parts.Store:0.0}, Bilder {parts.Sheets:0.0}), {s.MapSheets.Textures} Bilder auf der Grafikkarte ({s.MapSheets.Textures * (long)MapSheet.Width * MapSheet.Side * 4 / 1e6:0} MB)");
        s.MapScreen.SetZoom(MapRules.MinZoom);
        await Sharp("ganz weit draußen");
        Shot("karte_60_ganz_fern");
        GameSettings.MapWindow = MapRules.StartWindow;
        s.MapScreen.SetZoom(MapRules.StartZoom);

        // Verboten: Karte geht zu, M und F6 tun nichts, das Pausenmenü sagt warum
        s.Client.SendChat("/karte aus");
        await Until(() => !s.MapScreen.IsOpen, 3, "/karte aus schließt die große Karte");
        await Seconds(0.2);
        if (s.MiniMap.Place != default) Fail("/karte aus: die kleine Karte ist noch da");
        MapKeyPress(Key.M);
        await Seconds(0.2);
        if (s.MapScreen.IsOpen) Fail("M öffnet die Karte, obwohl die Welt sie verbietet");
        Corner("/karte aus", false);
        s.SetPaused(true);
        s.Pause.ShowMapPage();
        await Seconds(0.3);
        Shot("karte_51_pause_verboten");
        s.SetPaused(false);
        s.SetMapOpen(true);
        if (s.MapScreen.IsOpen) Fail("Die große Karte geht auf, obwohl die Welt sie verbietet");
        s.Client.SendChat("/karte an");
        await Until(() => s.Client.MapAllowed, 3, "/karte an");
        await Seconds(1);

        // Speichern und wieder laden
        var watch = Time.GetTicksUsec();
        s.MapStore.Flush();
        double flush = (Time.GetTicksUsec() - watch) / 1000.0;
        string dir = Path.Combine(Main.MapsDirectory, MapStore.FolderName(s.Client.MapKey));
        var files = Directory.GetFiles(dir);
        Note($"Gespeichert in {flush:0} ms: {files.Length} Kacheln, {files.Sum(f => new FileInfo(f).Length) / 1024.0:0} KB; ungespeichert {s.MapStore.Unsaved}, misslungen {s.MapStore.FailedWrites}, kaputt {s.MapStore.Broken}");
        if (s.MapStore.Unsaved > 0 || s.MapStore.LastError is not null) Fail("Karte nicht gespeichert: " + s.MapStore.LastError);
        GameSettings.MiniMapShown = false;
    }
}
