using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Zusammen spielen: Schritt „ServerList“ (Serverliste im Hauptmenü mit eigenen Servern auf 127.0.0.1) und Schritt „Company“ (Spielerliste, Gesten,
/// Privatnachrichten und geteilte Marker mit zwei Gästen). Nichts davon verlässt den Rechner.
/// </summary>
public partial class Probe
{
    private static readonly (Vector2I Size, double Ui)[] CompanySizes = [(new(1280, 720), 1), (new(1024, 600), 1), (new(1920, 1080), 1.5)];

    /// <summary>Fotos in kleinen Fenstern und mit größerer Oberfläche; das Gezeigte muss jedes Mal ganz im Bild liegen.</summary>
    private async Task InAllSizes(string name, Func<Control?> what)
    {
        var window = GetWindow();
        var size = window.Size;
        double ui = GameSettings.Options[GameOptions.UiScale];
        foreach (var (at, scale) in CompanySizes)
        {
            window.Size = at;
            GameSettings.Set(GameOptions.UiScale, scale);
            await Seconds(0.6);
            if (what() is { } shown) InView(shown, $"{name} bei {at.X} × {at.Y}, Oberfläche {scale:0.0}");
            Shot($"{name}_{at.X}{(scale > 1 ? "_gross" : "")}");
        }
        window.Size = size;
        GameSettings.Set(GameOptions.UiScale, ui);
        await Seconds(0.5);
    }

    private static void Write(LineEdit into, string text)
    {
        into.Text = text;
        into.EmitSignal(LineEdit.SignalName.TextChanged, text);
    }

    // ---------------- Serverliste ----------------

    private async Task ServerList()
    {
        GameServer Open(string folder, string name, string password, int players, int? beacon)
        {
            var server = new GameServer(new ServerOptions
            {
                WorldDirectory = Path.Combine(Main.SavesDirectory, folder), WorldName = name, Seed = 20261438, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 3,
                MaxPlayers = players, Password = password, BeaconPort = beacon,
            });
            server.Start();
            return server;
        }
        using var village = Open("dorf", "Das Dorf am Fluss", "", 16, 0);
        using var castle = Open("burg", "Burg der langen Namen und noch längeren Abende", TogetherWord, 8, null);
        using var guest = GameClient.Connect("127.0.0.1", village.Port, "Bernd", TimeSpan.FromSeconds(10));
        Main.LanTargets = () => [new IPEndPoint(IPAddress.Loopback, village.BeaconPort)];
        int silent;
        using (var free = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0))
        {
            free.Start();
            silent = ((IPEndPoint)free.LocalEndpoint).Port;
        }

        var menu = _main.Menu ?? throw new Exception("kein Hauptmenü");
        await Until(() => menu.Scene.IsShown, 20, "die Kulisse steht");
        await Seconds(0.8);
        menu.ShowJoin();
        var list = menu.Servers ?? throw new Exception("keine Serverliste");
        await Seconds(0.1);
        Shot("server_01_sucht");
        await Until(() => !list.IsAsking, 8, "Suche fertig");
        await Seconds(0.3);
        Shot("server_02_nur_heimnetz");
        Expect(list.Shown.SequenceEqual(list.Shown.Where(r => !r.Saved)) && list.Shown.Count() == 1, "nur die offene Welt im Heimnetz steht da");
        Expect(list.Shown.First() is { Name: "Das Dorf am Fluss", Answer: { SameVersion: true, Status: { Players: 1, MaxPlayers: 16, HasPassword: false } } }, "mit richtigen Angaben");

        LineEdit Field(string hint) => Visible<LineEdit>(list, e => e.PlaceholderText.StartsWith(hint, StringComparison.Ordinal), hint);
        async Task Add(string name, string address)
        {
            await PressButton(list, "Hinzufügen");
            Write(Field("wie die Adresse"), name);
            Write(Field("z. B."), address);
            await PressButton(list, "Speichern");
        }
        // die gewählte Welt im Heimnetz schlägt sich selbst vor
        await Click(Below<Button>(list).First(b => b.ToggleMode && b.IsVisibleInTree()));
        await PressButton(list, "Hinzufügen");
        await Seconds(0.2);
        Expect(Field("wie die Adresse").Text == "Das Dorf am Fluss" && Field("z. B.").Text == $"127.0.0.1:{village.Port}" || Field("z. B.").Text.Length == 0, "der Vorschlag passt zur gewählten Zeile");
        Write(Field("z. B."), "das ist: keine");
        await PressButton(list, "Speichern");
        await Seconds(0.2);
        Shot("server_03_falsche_adresse");
        Expect(GameSettings.Servers.Count == 0, "eine falsche Adresse wird nicht gespeichert");
        await PressButton(list, "Abbrechen");
        await Add("Burg", $"127.0.0.1:{castle.Port}");
        await Add("Niemand zu Hause", $"127.0.0.1:{silent}");
        await Add("", $"localhost:{village.Port}");
        await Until(() => list.Shown.Where(r => r.Saved).All(r => r.Answer.Reach != ServerReach.Asking), 8, "alle Antworten da");
        await Seconds(0.3);
        Note("Serverliste: " + string.Join("; ", list.Shown.Select(r => $"{r.Name} | {r.Address} | {r.Answer.Reach} {r.Answer.Status?.Players}/{r.Answer.Status?.MaxPlayers} {r.Answer.PingMs} ms")));
        Shot("server_04_liste");
        Expect(list.Shown.Where(r => r.Saved).Select(r => r.Answer.Reach).SequenceEqual([ServerReach.Online, ServerReach.Unreachable, ServerReach.Online]), "Erreichbarkeit der drei Einträge");
        Expect(list.Shown.First().Answer.Status is { HasPassword: true, MaxPlayers: 8 }, "die Burg verlangt ein Passwort");
        await InAllSizes("server_05", () => list.Frame);

        // ändern, löschen mit Rückfrage
        var burg = Below<Button>(list).First(b => b.ToggleMode && b.IsVisibleInTree());
        await Click(burg);
        await PressButton(list, "Ändern");
        await Seconds(0.2);
        Shot("server_06_aendern");
        InView(list.Frame, "Serverliste beim Ändern");
        Write(Field("wie die Adresse"), "Alte Burg");
        await PressButton(list, "Speichern");
        Expect(GameSettings.Servers[0].Name == "Alte Burg", "umbenannt");
        await Click(Below<Button>(list).Where(b => b.ToggleMode && b.IsVisibleInTree()).ElementAt(1));
        await PressButton(list, "Löschen");
        await Seconds(0.2);
        Shot("server_07_wirklich");
        Expect(GameSettings.Servers.Count == 3, "der erste Druck löscht noch nichts");
        await PressButton(list, "Wirklich?");
        Expect(GameSettings.Servers.Count == 2 && GameSettings.Servers.All(e => e.Name != "Niemand zu Hause"), "gelöscht");

        // nicht erreichbar: Meldung, die Seite bleibt bedienbar
        Write(Field("Adresse"), $"127.0.0.1:{silent}");
        await PressButton(list, "Beitreten");
        await Seconds(0.15);
        Shot("server_08_verbinde");
        await Until(() => Below<Label>(list).Any(l => l.IsVisibleInTree() && l.Text.StartsWith("Beitreten fehlgeschlagen", StringComparison.Ordinal)), 15, "Fehlschlag gemeldet");
        Shot("server_09_fehlgeschlagen");
        Expect(_main.Session is null, "keine Welt");

        // Burg: Passwortfrage, und zurück zur Liste
        await Click(Below<Button>(list).First(b => b.ToggleMode && b.IsVisibleInTree()));
        await PressButton(list, "Beitreten");
        await Until(() => Below<LineEdit>(menu).Any(e => e.Secret && e.IsVisibleInTree()), 10, "Passwortfrage");
        await Seconds(0.3);
        Shot("server_10_passwort");
        await PressButton(menu, "Zurück");
        await Seconds(0.3);
        list = menu.Servers ?? throw new Exception("nach der Passwortfrage keine Serverliste");
        Expect(list.Shown.First(r => r.Saved).Name == "Alte Burg", "die Liste ist wieder da");
        MapKeyPress(Key.Escape);
        await Seconds(0.4);
        Expect(menu.Servers is null, "Esc schließt die Liste");
        Shot("server_11_menue");

        // Doppelklick tritt bei
        menu.ShowJoin();
        list = menu.Servers!;
        await Until(() => !list.IsAsking, 8, "Suche fertig");
        var row = Below<Button>(list).Last(b => b.ToggleMode && b.IsVisibleInTree());
        var at = row.GetGlobalTransformWithCanvas() * (row.Size / 2);
        foreach (bool down in (bool[])[true, false])
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down, DoubleClick = down });
        await Until(() => _main.Session is not null, 10, "Doppelklick tritt bei");
        var s = _main.Session!;
        await Until(() => s.Loaded, 60, "fremde Welt geladen");
        s.SetPaused(true);
        await Seconds(0.3);
        await PressButton(s.Pause, "Speichern und zum Hauptmenü");
        await Seconds(0.5);
        Main.LanTargets = () => [];
    }

    // ---------------- mit zwei Gästen ----------------

    private async Task Company(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        var area = new Dictionary<BlockPos, ushort>();
        for (int x = -8; x <= 8; x++)
        for (int z = -8; z <= 6; z++)
        {
            area[feet.Offset(x, -1, z)] = BlockIds.Planks;
            for (int up = 0; up <= 5; up++) area[feet.Offset(x, up, z)] = z == -6 && up < 5 ? BlockIds.Stone : BlockIds.Air;
        }
        s.SetInventoryOpen(false);
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(stand, 40);
        server.SetBlocks([.. area.Select(p => (p.Key, p.Value))]);
        s.Player.Body.Position = stand;
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (0, -0.05);

        using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10),
            default(Appearance).With(Feature.Build, (int)BodyBuild.Slim).With(Feature.Hair, (int)HairStyle.Braid).With(Feature.HairColor, 6));
        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10), default(Appearance).With(Feature.Beard, (int)BeardStyle.Full).With(Feature.HairColor, 1));
        var heard = new List<ClientEvent>();
        void Poll()
        {
            anna.Poll(e => { if (e is ClientEvent.PrivateChat or ClientEvent.Chat) heard.Add(e); });
            bernd.Poll(_ => { });
        }
        GetTree().ProcessFrame += Poll;
        try
        {
            await Until(() => s.Others.Count == 2, 8, "beide Gäste sind zu sehen");
            async Task Walk(GameClient who, Vec3d to, double yaw)
            {
                var from = who.StartPosition;
                int steps = 10 + (int)Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Z - from.Z) * (to.Z - from.Z));
                for (int k = 1; k <= steps; k++)
                {
                    who.SendMove(from + (to - from) * (k / (double)steps), (float)yaw, 0);
                    await Seconds(0.05);
                }
            }
            await Walk(anna, new Vec3d(feet.X - 0.4, feet.Y, feet.Z - 2.2), Math.PI);
            await Walk(bernd, new Vec3d(feet.X + 1.4, feet.Y, feet.Z - 2.2), Math.PI);
            server.SetSlotForTest("Bernd", 0, new ItemStack(BlockIds.Torch, 1));
            await Until(() => bernd.Inventory[0].Id == BlockIds.Torch, 4, "Bernd hat die Fackel");
            bernd.SelectSlot(0);
            await Seconds(1);

            await PlayerListShots(s, anna);
            await GestureShots(s, anna, bernd);
            await WhisperShots(s, anna, heard);
            await SharedMarkShots(s, anna, bernd, feet);
        }
        finally { GetTree().ProcessFrame -= Poll; }
    }


    private async Task PlayerListShots(GameSession s, GameClient anna)
    {
        s.Client.SendChat("/gruppe create Dorf");
        s.Client.SendChat("/gruppe invite Dorf Anna");
        await Seconds(0.5);
        anna.SendChat("/gruppe annehmen Dorf");
        await Seconds(0.6);
        HoldKey(Key.P, true);
        await Until(() => s.PlayerListView.Frame.IsVisibleInTree(), 3, "P zeigt die Spielerliste");
        await Seconds(1.6);
        Shot("runde_01_spielerliste");
        var list = s.Client.PlayerList!;
        Note("Spielerliste: " + string.Join("; ", list.Rows.Select(r => $"{r.Name} {r.Role} [{string.Join(", ", r.Groups)}] {r.Ping} ms")));
        Expect(list.Rows.Length == 3 && list.Rows.Single(r => r.Name == "Anna").Groups.SequenceEqual(["Dorf"]) && list.Rows.Single(r => r.Name == "Bernd").Groups.Length == 0, "Gruppen in der Spielerliste");
        await InAllSizes("runde_02_spielerliste", () => s.PlayerListView.Frame);
        HoldKey(Key.P, false);
        await Seconds(0.2);
        Expect(!s.PlayerListView.Frame.IsVisibleInTree(), "losgelassen ist die Liste weg");
    }

    private async Task GestureShots(GameSession s, GameClient anna, GameClient bernd)
    {
        // Rad: halten, zeigen, loslassen
        var wheel = s.GestureWheel;
        Vector2 On(Gesture g) => wheel.Plate(g).GetGlobalTransformWithCanvas() * (wheel.Plate(g).Size / 2);
        HoldKey(Key.J, true);
        await Until(() => wheel.IsOpen, 2, "J öffnet das Rad");
        await Seconds(0.3);
        Shot("runde_03_rad");
        MapMouse(On(Gesture.Cheer));
        await Seconds(1);
        Shot("runde_04_rad_jubeln");
        await InAllSizes("runde_05_rad", () => wheel.Wheel);
        while (s.Player.View != CameraView.Outside) s.Player.CycleView();
        MapMouse(On(Gesture.Wave));
        await Seconds(0.1);
        HoldKey(Key.J, false);
        await Until(() => s.Mirror.GestureShown(s.Client.PlayerId).Gesture == Gesture.Wave, 3, "losgelassen winkt die eigene Figur");
        Expect(!wheel.IsOpen, "das Rad ist zu");
        await Seconds(1);
        Shot("runde_06_selbst_winken");
        // Loslaufen beendet sie
        Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.S, Keycode = Key.S, Pressed = true });
        await Seconds(0.45);
        Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.S, Keycode = Key.S, Pressed = false });
        await Until(() => s.Mirror.GestureShown(s.Client.PlayerId).Gesture == Gesture.None, 1, "Laufen beendet die Geste");
        // angetippt bleibt es offen, Ziffer wählt
        HoldKey(Key.J, true);
        await Seconds(0.05);
        HoldKey(Key.J, false);
        await Seconds(0.4);
        Expect(wheel.IsOpen, "angetippt bleibt das Rad offen");
        MapKeyPress(Key.Key8);
        await Until(() => s.Mirror.GestureShown(s.Client.PlayerId).Gesture == Gesture.Bow, 3, "8 verbeugt sich");
        await Seconds(1);
        Shot("runde_07_selbst_verbeugen");
        await Seconds(2);
        s.Client.SendChat("/geste nicken");
        await Until(() => s.Mirror.GestureShown(s.Client.PlayerId).Gesture == Gesture.Nod, 3, "/geste nicken");
        while (s.Player.View != CameraView.First) s.Player.CycleView();

        // alle neun an beiden Gästen, je vier Augenblicke auf einem Bogen: links Anna mit leeren Händen, rechts Bernd mit Fackel
        s.Player.Body.Position = new Vec3d(GuestsMiddle(s).X, s.Player.Body.Position.Y, GuestsMiddle(s).Z + 2.3);
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (0, -0.28);
        s.Hud.Visible = false;
        await Seconds(0.6);
        foreach (string side in (string[])["vorn", "seite", "sitzend"])
        {
            if (side == "sitzend")
            {
                // Anna sitzt am Boden, Bernd trägt ein langes Gewehr
                var middle = GuestsMiddle(s);
                anna.SitDown();
                s.Server!.SetSlotForTest("Bernd", 0, new ItemStack(ItemIds.FlintRifle, 1));
                await Until(() => s.Client.FloorSitters.Contains(anna.PlayerId) && s.Others.HeldShown(bernd.PlayerId).Main == ItemIds.FlintRifle, 4, "Anna sitzt, Bernd trägt das Gewehr");
                s.Player.Body.Position = new Vec3d(middle.X, s.Player.Body.Position.Y, middle.Z + 2.6);
                s.Player.Body.Yaw = 0;
                await Seconds(1);
                Shot("runde_07b_sitzend_und_gewehr");
            }
            if (side == "seite")
            {
                var middle = GuestsMiddle(s);
                s.Player.Body.Position = new Vec3d(middle.X - 2.6, s.Player.Body.Position.Y, middle.Z + 1.2);
                s.Player.Body.Yaw = -1.1;
                await Seconds(0.4);
            }
            foreach (var g in Gestures.All)
            {
                Image? sheet = null;
                anna.DoGesture(g.Gesture);
                bernd.DoGesture(g.Gesture);
                await Until(() => s.Others.GestureShown(anna.PlayerId).Gesture == g.Gesture && s.Others.GestureShown(bernd.PlayerId).Gesture == g.Gesture, 3, "Geste " + g.Name);
                var began = DateTime.UtcNow;
                for (int k = 0; k < 4; k++)
                {
                    double at = g.Seconds * new[] { 0.12, 0.35, 0.6, 0.85 }[k];
                    while ((DateTime.UtcNow - began).TotalSeconds < at) await Frame();
                    var img = GetViewport().GetTexture().GetImage();
                    int wide = img.GetWidth() / 2, x = img.GetWidth() / 4;
                    sheet ??= Image.CreateEmpty(wide * 2, img.GetHeight() * 2, false, img.GetFormat());
                    sheet.BlitRect(img, new Rect2I(x, 0, wide, img.GetHeight()), new Vector2I(k % 2 * wide, k / 2 * img.GetHeight()));
                }
                sheet!.SavePng(Path.Combine(_dir, $"geste_{side}_{(int)g.Gesture}_{g.Gesture}.png"));
                await Until(() => s.Others.GestureShown(anna.PlayerId).Gesture == Gesture.None, 4, g.Name + " ist zu Ende");
                await Seconds(0.75); // der Server lässt nicht schneller hintereinander
            }
        }
        s.Hud.Visible = true;
    }

    private static Vec3d GuestsMiddle(GameSession s)
    {
        var feet = s.Others.Shown.Select(p => p.At).ToList();
        return new Vec3d(feet.Average(p => p.X), feet[0].Y, feet.Average(p => p.Z));
    }

    private async Task WhisperShots(GameSession s, GameClient anna, List<ClientEvent> heard)
    {
        heard.Clear();
        s.Client.SendChat("/pm Anna Treffen wir uns an der Mühle?");
        await Until(() => heard.OfType<ClientEvent.PrivateChat>().Any(c => c is { Name: "Probe", Mine: false }), 3, "Anna liest die Privatnachricht");
        anna.SendChat("/r Ja, nach dem Essen.");
        await Seconds(0.6);
        s.Hud.OpenChat("");
        await Seconds(0.4);
        Shot("runde_08_privat");
        s.Hud.CloseChat();
    }

    private async Task SharedMarkShots(GameSession s, GameClient anna, GameClient bernd, BlockPos feet)
    {
        var map = s.MapScreen;
        // Anna schickt zwei und teilt einen auf Dauer, Bernd schickt einen
        void Put(GameClient who, int x, int z, MarkIcon icon, int color, string name) => who.AddMark(feet.X + x, feet.Y, feet.Z + z, name, MarkRules.Colors[color].Rgb, icon, false);
        Put(anna, 40, -30, MarkIcon.Pin, 1, "Roter Ton");
        Put(anna, -50, 20, MarkIcon.Ore, 2, "Kupfer am Hang");
        Put(anna, 20, 45, MarkIcon.Home, 3, "Annas Haus");
        Put(bernd, -30, -40, MarkIcon.Cave, 4, "Bärenhöhle");
        await Until(() => anna.Marks.Count == 3 && bernd.Marks.Count == 1, 4, "die Gäste haben Marker");
        anna.ShareMark(anna.Marks.First(m => m.Name == "Roter Ton"), MarkShare.Player, "Probe");
        anna.ShareMark(anna.Marks.First(m => m.Name == "Kupfer am Hang"), MarkShare.Group, "Dorf");
        anna.ShareMark(anna.Marks.First(m => m.Name == "Annas Haus"), MarkShare.GroupForGood, "Dorf");
        bernd.ShareMark(bernd.Marks[0], MarkShare.Player, "Probe");
        await Until(() => s.Client.MarkOffers.Count == 3 && s.Client.GroupMarks.Count == 1, 4, "drei Angebote und ein Gruppenmarker");
        await Tap(Key.M);
        await Until(() => map.IsOpen, 3, "M öffnet die Karte");
        map.SetZoom(Core.Maps.MapRules.StartZoom);
        await Seconds(0.8);
        Shot("runde_09_angebote");
        await InAllSizes("runde_10_angebote", () => null);
        int before = s.Client.Marks.Count;
        await PressButton(map.OffersForTest, "Behalten");
        await Until(() => s.Client.MarkOffers.Count == 2 && s.Client.Marks.Count == before + 1, 3, "behalten");
        await PressButton(map.OffersForTest, "Ablehnen");
        await Until(() => s.Client.MarkOffers.Count == 1 && s.Client.Marks.Count == before + 1, 3, "abgelehnt");

        // das Fenster des Gruppenmarkers
        var house = s.Client.GroupMarks[0].Mark;
        await MouseAt(OnMap(s, house.X + 0.5, house.Z + 0.5));
        await Seconds(0.3);
        Shot("runde_11_gruppenmarker_name");
        await MouseAt(OnMap(s, house.X + 0.5, house.Z + 0.5), MouseButton.Right);
        await Until(() => map.SharedMarkCardForTest is not null, 2, "das Fenster des Gruppenmarkers");
        await Seconds(0.2);
        Shot("runde_12_gruppenmarker_fenster");
        InView(map.SharedMarkCardForTest!, "Fenster des Gruppenmarkers");
        await PressButton(map.SharedMarkCardForTest!, "Ändern"); // die Gruppe leitet, wer sie gegründet hat
        await Until(() => map.MarkWindowForTest is not null, 2, "Ändern öffnet das Markerfenster");
        await Seconds(0.2);
        Shot("runde_13_gruppenmarker_aendern");
        Write(Visible<LineEdit>(map.MarkWindowForTest!, _ => true, "Name"), "Annas neues Haus");
        await PressButton(map.MarkWindowForTest!, "Fertig");
        await Until(() => s.Client.GroupMarks.Any(g => g.Mark.Name == "Annas neues Haus"), 3, "geändert");
        await Until(() => anna.GroupMarks.Any(g => g.Mark.Name == "Annas neues Haus"), 3, "Anna sieht die Änderung");

        // den eigenen Marker teilen
        var own = s.Client.Marks.First(m => m.Name is "Roter Ton" or "Kupfer am Hang" or "Bärenhöhle");
        await MouseAt(OnMap(s, own.X + 0.5, own.Z + 0.5), MouseButton.Right);
        await Until(() => map.MarkWindowForTest is { ReceiverForTest: { ItemCount: > 0 } to } && to.IsVisibleInTree(), 4, "die Zeile zum Teilen");
        await Seconds(0.2);
        var pick = map.MarkWindowForTest!.ReceiverForTest;
        Note("Empfänger: " + string.Join("; ", Enumerable.Range(0, pick.ItemCount).Select(pick.GetItemText)));
        InView(map.MarkWindowForTest!, "Markerfenster mit Teilen");
        Shot("runde_14_teilen");
        pick.ShowPopup();
        await Seconds(0.3);
        Shot("runde_15_teilen_auswahl");
        pick.GetPopup().Hide();
        pick.Select(1);
        await PressButton(map.MarkWindowForTest!, "Teilen");
        await Until(() => bernd.MarkOffers.Any(o => o.From == "Probe"), 3, "Bernd bekommt das Angebot");
        await Until(() => map.MarkWindowForTest is null, 2, "nach dem Teilen ist das Fenster zu");
        await Tap(Key.Escape);
        await Seconds(0.4);
        Expect(!map.IsOpen, "Esc schließt die Karte");
        Shot("runde_16_danach");
    }
}
