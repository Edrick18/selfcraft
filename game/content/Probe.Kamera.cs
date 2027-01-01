using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

// Paket Writing: Probelauf für Kamera, Dunkelkammer und Druck (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        /// <summary>Die Dinge, die Geräte aus der Nähe, zwei Aufnahmen wie ein Spieler, entwickeln, drucken, aufhängen, alle Fenster und das Lexikon.</summary>
        private async Task KameraLook(GameSession s)
        {
            var server = s.Server!;
            int first = StudioIds.FirstProbe;
            async Task Click(double held = 0.08)
            {
                RightMouse(true);
                await Seconds(held);
                RightMouse(false);
                await Seconds(0.1);
            }
            void LeftMouse(bool down) => Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Left, Pressed = down });
            void Wheel(bool up) => Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = up ? MouseButton.WheelUp : MouseButton.WheelDown, Pressed = true, Factor = 1 });
            void Swing(float x, float y) => Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Relative = new Vector2(x, y) });
            async Task Snap()
            {
                LeftMouse(true);
                await Seconds(0.06);
                LeftMouse(false);
            }
            void Press(Node window, string text)
            {
                var button = window.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == text && b.IsVisibleInTree() && !b.Disabled);
                if (button is null) Fail($"Knopf „{text}“ fehlt");
                else button.EmitSignal(BaseButton.SignalName.Pressed);
            }
            ItemStack Find(ushort id) => Enumerable.Range(0, s.Client.Inventory.Size).Select(i => s.Client.Inventory[i]).FirstOrDefault(i => i.Id == id);
            async Task Empty()
            {
                server.ClearInventoryForTest("Probe");
                server.SetOffHandForTest("Probe", ItemStack.Empty);
                await Until(() => Enumerable.Range(0, s.Client.Inventory.Size).All(i => i is >= Inventory.FirstBag and < Inventory.FirstBag + Inventory.BagSlots || s.Client.Inventory[i].IsEmpty), 5, "Gepäck leer"); // die Taschen selbst bleiben an
            }

            s.SetInventoryOpen(false);
            await Empty();
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 10");
            var feet = s.Player.WorldPosition.ToBlockPos();
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
            var ground = new List<(BlockPos, ushort)>();
            for (int x = -12; x <= 12; x++)
            for (int z = -14; z <= 9; z++)
            {
                ground.Add((feet.Offset(x, -1, z), BlockIds.Planks));
                for (int y = 0; y <= 7; y++) ground.Add((feet.Offset(x, y, z), BlockIds.Air));
            }
            // Ein kleines Haus als Motiv und eine Wand zum Aufhängen
            for (int x = -3; x <= 1; x++)
            for (int z = -12; z <= -9; z++)
            for (int y = 0; y <= 3; y++)
                if (x is -3 or 1 || z is -12 or -9 || y == 3) ground.Add((feet.Offset(x, y, z), y == 3 ? BlockIds.Stone : x == -1 && y < 2 && z == -9 ? BlockIds.Air : BlockIds.Planks));
            for (int x = -10; x <= 10; x++) for (int y = 0; y <= 5; y++) ground.Add((feet.Offset(x, y, 8), BlockIds.Stone));
            server.SetBlocks([.. ground]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(10, 5, 8)) == BlockIds.Stone, 15, "Boden steht");
            await Seconds(1.5);

            void Put(StudioPart part, BlockPos at, int facing) => server.SetBlocks([.. StudioIds.Group(at, StudioIds.Make(StudioIds.Kind(part), 0, 0, facing))]);

            // ---------------- Gepäck und Hand ----------------
            ushort[] goods = [.. Enumerable.Range(StudioIds.FirstItem, 22).Select(n => (ushort)n), .. StudioIds.Kinds.Select(k => k.First), .. Enumerable.Range(0, 9).Select(n => (ushort)(StudioIds.Frames + n * 4))];
            int Slot(int i) => i < Inventory.HotbarSize ? i : Inventory.FirstContent + i - Inventory.HotbarSize;
            int laid = Enumerable.Range(0, goods.Length).Count(i => Slot(i) < s.Client.Inventory.Size);
            if (laid < goods.Length) Note($"im Gepäck ist nur für {laid} von {goods.Length} Dingen Platz");
            for (int i = 0; i < laid; i++) server.SetSlotForTest("Probe", Slot(i), new ItemStack(goods[i], 1));
            await Until(() => !s.Client.Inventory[Slot(laid - 1)].IsEmpty, 4, "alles im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(1);
            Shot($"{first}_01_gepaeck");
            s.SetInventoryOpen(false);
            await Empty();
            LookFrom(s, Spot(feet, 0, 0, 1), Spot(feet, 0, 1.3, -5));
            foreach (ushort item in new[] { StudioIds.Item(StudioPart.PlateCamera), StudioIds.Item(StudioPart.ScrewPress), StudioIds.Item(StudioPart.RapidPress), StudioIds.Item(StudioPart.DarkTable), StudioIds.InstantCamera,
                StudioIds.Photo, StudioIds.Album, StudioIds.Woodcut, StudioIds.PrintInk, StudioIds.Type, StudioIds.Poster, StudioIds.Frame(0, 0), StudioIds.Frame(1, 2), StudioIds.Plate })
            {
                await HandTo(s, 0, new ItemStack(item, 1));
                Shot($"{first}_02_hand_{item}");
            }
            await Empty();

            // ---------------- Plattenkamera: setzen, Platte, Sucher, auslösen ----------------
            var camera = feet.Offset(0, 0, -1);
            LookFrom(s, Spot(feet, 0, 0, 1.2), Spot(feet, 0, 0, -1));
            await HandTo(s, 0, new ItemStack(StudioIds.Item(StudioPart.PlateCamera), 1));
            await Click();
            await Until(() => StudioIds.IsWorks(s.Client.World.GetBlock(camera), StudioPart.PlateCamera), 5, "die Kamera steht");
            LookFrom(s, Spot(feet, 0, 0, 1.2), Spot(feet, 0, 1.5, -1));
            await HandTo(s, 0, new ItemStack(StudioIds.Plate, 2));
            await Click();
            await Until(() => server.StudioSlotsForTest(camera)[StudioWorks.Work].Id == StudioIds.Plate, 5, "die Platte steckt");
            s.Client.SelectSlot(5);
            await Seconds(0.6);
            Shot($"{first}_03_kamera_steht");
            await Click();
            await Until(() => s.Finder.IsOpen, 4, "der Sucher geht auf");
            await Seconds(0.8);
            if (s.Hud.Visible) Fail("im Sucher ist die Anzeige noch da");
            await InAllSizes($"{first}_04_sucher", () => null);
            for (int i = 0; i < 4; i++) { Wheel(true); await Frame(); }
            Swing(-60, 25);
            await Seconds(0.4);
            Shot($"{first}_05_herangeholt");
            if (!s.Finder.OnTripod || s.Player.FinderFov > 45) Fail($"das Mausrad holt nicht heran: {s.Player.FinderFov:0}°");
            await Snap();
            await Until(() => server.StudioSlotsForTest(camera)[StudioWorks.Work].Id == StudioIds.Exposed, 10, "belichtet");
            await Until(() => !s.Finder.IsOpen && s.Hud.Visible, 4, "der Sucher geht zu");
            int taken = server.StudioSlotsForTest(camera)[StudioWorks.Work].Extra;
            await Click();
            await Until(() => Find(StudioIds.Exposed).Extra == taken, 4, "die Platte ist draußen");

            // ---------------- Sofortbildkamera ----------------
            await Empty();
            LookFrom(s, Spot(feet, 3, 0, 2), Spot(feet, -1, 1.6, -9));
            server.SetSlotForTest("Probe", 1, new ItemStack(StudioIds.InstantFilm, 1));
            await HandTo(s, 0, new ItemStack(StudioIds.InstantCamera, 1));
            await Click();
            await Until(() => s.Client.Inventory[0].Extra == StudioIds.FilmShots, 4, "Film eingelegt");
            await Seconds(1.1);
            await Click();
            await Until(() => s.Finder.IsOpen, 4, "der Sucher der kleinen Kamera");
            await Seconds(0.6);
            Shot($"{first}_06_sofort_sucher");
            await Snap();
            await Seconds(0.05);
            Shot($"{first}_06b_blende");
            await Until(() => Find(StudioIds.Photo).Extra != 0, 10, "das Foto kommt heraus");
            int photo = Find(StudioIds.Photo).Extra;
            await Click();
            await Until(() => !s.Finder.IsOpen, 3, "Rechtsklick geht zurück");
            await Seconds(0.3);
            if (s.Finder.IsOpen || s.PictureWindow.IsOpen) Fail("derselbe Klick öffnet gleich wieder etwas");

            // Das Foto groß, mit Titel
            server.SetOffHandForTest("Probe", new ItemStack(WritingIds.InkAndQuill, 1));
            await HandTo(s, 2, new ItemStack(StudioIds.Photo, 1, 0, photo));
            await Click();
            await Until(() => s.PictureWindow.IsOpen && s.PictureWindow.ForTest.Shown, 6, "das Foto groß");
            s.PictureWindow.ForTest.Write.Text = "Das Haus am Morgen";
            await InAllSizes($"{first}_07_foto", () => s.PictureWindow.Frame);
            Press(s.PictureWindow, "Beschriften");
            await Until(() => s.Client.Pictures.Heads.GetValueOrDefault(photo)?.Title == "Das Haus am Morgen", 4, "der Titel steht");
            server.SetOffHandForTest("Probe", ItemStack.Empty);

            // ---------------- Geräte aus der Nähe ----------------
            await Empty();
            var (table, screw, rapid) = (feet.Offset(-6, 0, -2), feet.Offset(-9, 0, -2), feet.Offset(5, 0, -2));
            Put(StudioPart.DarkTable, table, 0);
            Put(StudioPart.ScrewPress, screw, 0);
            Put(StudioPart.RapidPress, rapid, 0);
            await Until(() => StudioIds.IsWorks(s.Client.World.GetBlock(rapid.Offset(1, 1, 0))), 5, "Geräte stehen");
            int letter = server.AddBookForTest("Großer Markt", "Probe", "Am Sonntag beim alten Brunnen. Es gibt Brot, Käse, Werkzeug aus gutem Eisen und Felle für den Winter.\n\nWer etwas tauschen will, kommt früh.");
            server.SetStudioForTest(table, StudioWorks.Work, new ItemStack(StudioIds.Negative, 1, 0, taken));
            server.SetStudioForTest(table, StudioWorks.Paper, new ItemStack(StudioIds.PhotoPaper, 6));
            server.SetStudioForTest(table, StudioWorks.Ink, new ItemStack(StudioIds.Developer, 6));
            server.SetStudioForTest(table, StudioWorks.Extra, new ItemStack(StudioIds.Fixer, 6));
            server.SetStudioForTest(table, StudioWorks.Out, new ItemStack(StudioIds.Photo, 2, 0, taken));
            server.SetStudioForTest(screw, StudioWorks.Work, new ItemStack(WritingIds.Parchment, 1, 0, letter));
            server.SetStudioForTest(screw, StudioWorks.Paper, new ItemStack(WritingIds.Parchment, 12));
            server.SetStudioForTest(screw, StudioWorks.Ink, new ItemStack(StudioIds.PrintInk, 2));
            server.SetStudioForTest(screw, StudioWorks.Extra, new ItemStack(StudioIds.Type, 1));
            server.SetStudioForTest(rapid, StudioWorks.Work, new ItemStack(StudioIds.Photo, 1, 0, photo));
            server.SetStudioForTest(rapid, StudioWorks.Paper, new ItemStack(StudioIds.PosterPaper, 20));
            server.SetStudioForTest(rapid, StudioWorks.Ink, new ItemStack(StudioIds.PrintInk, 4) { Hue = (byte)((int)Dye.Blue + 1) });
            await Seconds(1.5);
            s.Hud.Visible = false;
            async Task Near(string name, Vec3d from, Vec3d to, float fov = 45) =>
                await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), $"{first}_{name}", fov, 0.8);
            await Near("10_kamera_vorn", Spot(feet, 1.4, 1.9, -3.2), Spot(feet, 0, 1, -1));
            await Near("10_kamera_hinten", Spot(feet, -1.3, 2, 0.9), Spot(feet, 0, 1, -1));
            await Near("11_tisch", Spot(feet, -5.5, 2.1, 0.2), Spot(feet, -5.5, 0.9, -2));
            await Near("11_tisch_seite", Spot(feet, -7.6, 1.9, -0.4), Spot(feet, -5.6, 0.9, -2));
            await Near("12_presse", Spot(feet, -8, 2.2, 0.6), Spot(feet, -9, 0.95, -2));
            await Near("12_presse_hinten", Spot(feet, -10.4, 2.2, -4.4), Spot(feet, -9, 0.95, -2));
            await Near("13_schnellpresse", Spot(feet, 4, 2.3, 1.1), Spot(feet, 5.5, 0.9, -2));
            await Near("13_schnellpresse_hinten", Spot(feet, 7.4, 2.3, -4.9), Spot(feet, 5.5, 0.9, -2));

            // ---------------- Drucken ----------------
            LookFrom(s, Spot(feet, -9, 0, 0), Spot(feet, -9, 0.9, -2));
            s.Client.SelectSlot(5);
            await Seconds(0.6);
            RightMouse(true);
            await Until(() => s.Studio.ShownAt(screw) > 0.25f, 15, "die Presse arbeitet");
            await Near("14_drucken_a", Spot(feet, -8, 2.2, 0.6), Spot(feet, -9, 0.95, -2));
            await Until(() => s.Studio.ShownAt(screw) is > 0.5f and < 0.8f, 30, "zugedreht");
            await Near("14_drucken_b", Spot(feet, -8, 2.2, 0.6), Spot(feet, -9, 0.95, -2));
            s.Hud.Visible = true;
            await Seconds(0.3);
            Shot($"{first}_14_drucken_hand");
            await Until(() => server.StudioSlotsForTest(screw)[StudioWorks.Out].Count >= 2, 60, "zwei Flugblätter");
            RightMouse(false);
            await Seconds(0.3);
            var hub = rapid.Offset(-1, 0, 0); // die Segel reichen zwei Felder weit, auch nach unten
            server.SetBlocks([.. from y in Enumerable.Range(-2, 5) from z in Enumerable.Range(-2, 5) where (y, z) != (0, 0) select (hub.Offset(0, y, z), BlockIds.Air), (hub, Rotors.Make(RotorKind.WindSmall, 0, 2))]);
            await Until(() => s.Studio.TurnsAt(rapid) > 0.5, 20, "die Walze dreht sich");
            s.Hud.Visible = false;
            await Near("15_schnell_a", Spot(feet, 4.6, 2.3, 0.9), Spot(feet, 5.5, 0.9, -2));
            await Seconds(0.6);
            await Near("15_schnell_b", Spot(feet, 4.6, 2.3, 0.9), Spot(feet, 5.5, 0.9, -2));
            await Until(() => server.StudioSlotsForTest(rapid)[StudioWorks.Out].Count >= 1, 90, "ein Plakat aus der Schnellpresse");
            var poster = server.StudioSlotsForTest(rapid)[StudioWorks.Out].WithCount(1);

            // ---------------- Dunkelkammer ----------------
            var walls = new List<(BlockPos, ushort)>();
            for (int x = -1; x <= 2; x++)
            for (int z = -1; z <= 2; z++)
            for (int y = 0; y <= 3; y++)
                if (x is -1 or 2 || z is -1 or 2 || y == 3) walls.Add((table.Offset(x, y, z), BlockIds.Stone));
            server.SetBlocks([.. walls]);
            await Until(() => walls.All(w => s.Client.World.GetBlock(w.Item1) == w.Item2), 5, "die Dunkelkammer steht");
            LookFrom(s, new Vec3d(table.X + 1, table.Y, table.Z + 1.55), new Vec3d(table.X + 1, table.Y + 0.95, table.Z + 0.4));
            s.Hud.Visible = true;
            await Seconds(1.2);
            int before = server.StudioSlotsForTest(table)[StudioWorks.Out].Count;
            RightMouse(true);
            await Until(() => s.Studio.ShownAt(table) > 0.45f, 20, "im Bad erscheint das Bild");
            Shot($"{first}_16_dunkelkammer");
            await Until(() => server.StudioSlotsForTest(table)[StudioWorks.Out].Count > before, 40, "ein Abzug hängt an der Leine");
            await Seconds(0.3);
            Shot($"{first}_16_dunkelkammer_b");
            RightMouse(false);
            LookFrom(s, Spot(feet, 0, 0, 4), Spot(feet, 0, 1.5, 7));
            await Seconds(0.5);

            // ---------------- An der Wand ----------------
            // Die Wand liegt im Süden: Rahmen und Blätter schauen nach Norden
            int cut = server.AddPictureForTest(PictureKind.Woodcut, PictureCodec.Trace(PictureCodec.Decode(server.PictureForTest(photo).Data!)), "Haus", "Probe");
            void Hang(ushort id, int x, int y, ItemStack what)
            {
                var main = feet.Offset(x, y, 7);
                server.SetBlocks([.. StudioIds.WallGroup(main, id)]);
                server.SetStudioForTest(main, 0, what);
            }
            const int south = 2;
            Hang(StudioIds.Frame(0, 0, south), 9, 3, new ItemStack(StudioIds.Photo, 1, 0, taken));
            Hang(StudioIds.Frame(1, 0, south), 9, 1, new ItemStack(StudioIds.Photo, 1, 0, photo));
            Hang(StudioIds.Frame(2, 1, south), 7, 2, new ItemStack(StudioIds.Photo, 1, 0, photo));
            Hang(StudioIds.Frame(1, 2, south), 4, 2, new ItemStack(StudioIds.Photo, 1, 0, photo));
            Hang(StudioIds.Sheet(StudioIds.SheetWide, south), 1, 3, new ItemStack(StudioIds.Print, 1, 0, cut) { Hue = (byte)((int)Dye.Red + 1) });
            Hang(StudioIds.Sheet(StudioIds.SheetTall, south), 1, 1, new ItemStack(StudioIds.Leaflet, 1, 0, letter));
            Hang(StudioIds.Sheet(StudioIds.PosterTall, south), -1, 1, new ItemStack(StudioIds.TextPoster, 1, 0, letter) { Hue = (byte)((int)Dye.Red + 1) });
            Hang(StudioIds.Sheet(StudioIds.PosterWide, south), -3, 2, poster);
            Hang(StudioIds.Frame(0, 1, south), -7, 2, ItemStack.Empty);
            Hang(StudioIds.Sheet(StudioIds.SheetWide, south), -10, 2, new ItemStack(StudioIds.Negative, 1, 0, taken));
            await Until(() => s.Studio.ShowsAt(feet.Offset(-3, 2, 7)) && s.Studio.ShowsAt(feet.Offset(-1, 1, 7)) && s.Studio.ShowsAt(feet.Offset(4, 2, 7)), 20, "Bilder und Texte hängen");
            s.Hud.Visible = false;
            await Near("20_wand", Spot(feet, 0, 2.4, -3.5), Spot(feet, 0, 2.5, 7), 75);
            await Near("21_rahmen", Spot(feet, 6.5, 2.8, 3.2), Spot(feet, 6.5, 2.8, 7), 55);
            await Near("22_blaetter", Spot(feet, 0.4, 2.5, 4.4), Spot(feet, 0.4, 2.5, 7), 60);
            await Near("23_plakat", Spot(feet, -4, 3, 4.2), Spot(feet, -4, 3, 7), 50);
            await Near("24_schraeg", Spot(feet, 8.6, 2.4, 5.6), Spot(feet, 5, 3, 7), 55);
            s.Hud.Visible = true;
            s.Client.SendChat("/zeit 23");
            await Seconds(2);
            LookFrom(s, Spot(feet, 5, 0, 4.4), Spot(feet, 5, 2.6, 7));
            await Seconds(1);
            Shot($"{first}_25_nachts");
            await HandTo(s, 0, new ItemStack(BlockIds.Torch, 1)); // mit der Fackel in der Hand
            await Seconds(0.5);
            Shot($"{first}_25_fackel");
            await Empty();
            s.Client.SendChat("/zeit 10");
            await Seconds(2);

            // Ein Rahmen in der Sonne: die Südwand des Hauses im Rücken der Kamera
            var sunny = feet.Offset(1, 1, -8);
            server.SetBlocks([.. StudioIds.WallGroup(sunny, StudioIds.Frame(0, 0, 0))]);
            server.SetStudioForTest(sunny, 0, new ItemStack(StudioIds.Photo, 1, 0, photo));
            await Until(() => s.Studio.ShowsAt(sunny), 10, "das Bild am Haus");
            await Near("26_sonne", Spot(feet, 2.4, 2, -6), Spot(feet, 1, 1.5, -8.5), 50);

            // Von der Wand ansehen, dann mit der Hand aufhängen wie ein Spieler
            await Empty();
            LookFrom(s, Spot(feet, 1, 0, 4.6), Spot(feet, 1, 1.5, 7));
            await Seconds(0.6);
            Shot($"{first}_26_blatt_vor_augen");
            await Click();
            await Until(() => s.PictureWindow.IsOpen && s.PictureWindow.ForTest.Shown, 4, "das Flugblatt zum Lesen");
            await InAllSizes($"{first}_27_lesen", () => s.PictureWindow.Frame);
            await Tap(Key.Escape);
            await Until(() => !s.PictureWindow.IsOpen, 3, "Escape schließt");
            await HandTo(s, 0, new ItemStack(StudioIds.Map, 1, 0, photo));
            LookFrom(s, Spot(feet, 3, 0, 5), Spot(feet, 3, 1.5, 8));
            await Seconds(0.3);
            PressKeyDown(Key.Shift, true);
            await Seconds(0.3);
            await Click();
            PressKeyDown(Key.Shift, false);
            await Until(() => StudioIds.IsSheet(s.Client.World.GetBlock(feet.Offset(3, 1, 7))) && s.Client.Inventory[0].IsEmpty, 4, "mit Umschalt angeheftet");

            // ---------------- Album, Holzstock, Karte ----------------
            LookFrom(s, Spot(feet, 0, 0, 1), Spot(feet, 0, 1.3, -5));
            await Empty();
            server.SetSlotForTest("Probe", 1, new ItemStack(StudioIds.Photo, 1, 0, photo));
            server.SetSlotForTest("Probe", 2, new ItemStack(StudioIds.Photo, 2, 0, taken));
            server.SetSlotForTest("Probe", 3, new ItemStack(StudioIds.Print, 1, 0, cut) { Hue = (byte)((int)Dye.Green + 1) });
            await HandTo(s, 0, new ItemStack(StudioIds.Album, 1));
            LookFrom(s, Spot(feet, 3, 0, 1), Spot(feet, 3, 2.3, -9));
            await Click();
            await Until(() => s.AlbumWindow.IsOpen && s.AlbumWindow.ForTest.Loose == 3, 4, "das Album liegt offen");
            s.Client.SendContent(new AlbumDoMsg(AlbumDeed.Glue, 1));
            s.Client.SendContent(new AlbumDoMsg(AlbumDeed.Glue, 2));
            await Until(() => s.AlbumWindow.ForTest is { Shown: 2, Loose: 2 }, 5, "zwei Bilder kleben");
            await InAllSizes($"{first}_30_album", () => s.AlbumWindow.Frame);
            s.Client.SendContent(new AlbumDoMsg(AlbumDeed.Glue, 3));
            await Until(() => s.AlbumWindow.ForTest is { At: 1, Shown: 1 }, 5, "das dritte auf der nächsten Seite");
            await Tap(Key.Escape);
            await Until(() => !s.AlbumWindow.IsOpen, 3, "zu");

            server.SetSlotForTest("Probe", 4, new ItemStack(ItemIds.FlintKnife, 1));
            await HandTo(s, 5, new ItemStack(StudioIds.WoodBlock, 1));
            await Click();
            await Until(() => s.WoodcutWindow.IsOpen, 4, "der Holzstock liegt unter dem Messer");
            await Seconds(0.3);
            var canvas = s.WoodcutWindow.ForTest.Canvas;
            var corner = canvas.GetGlobalRect().Position;
            async Task Stroke(Vector2 from, Vector2 to)
            {
                void Move(Vector2 at) => Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at });
                void Button(Vector2 at, bool down) => Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = down });
                Move(corner + from);
                await Frame();
                Button(corner + from, true);
                for (int i = 1; i <= 6; i++) { Move(corner + from.Lerp(to, i / 6f)); await Frame(); }
                Button(corner + to, false);
                await Frame();
            }
            await Stroke(new Vector2(60, 60), new Vector2(500, 300));
            await Stroke(new Vector2(500, 60), new Vector2(60, 300));
            if (!PictureCodec.IsCarved(s.WoodcutWindow.ForTest.Cut) || PictureCodec.CutAt(s.WoodcutWindow.ForTest.Cut, 10, 10)) Fail("der Strich schneidet nicht");
            await InAllSizes($"{first}_31_holzstock", () => s.WoodcutWindow.Frame);
            s.WoodcutWindow.ForTest.Title.Text = "Kreuz";
            Press(s.WoodcutWindow, "Fertig schneiden");
            await Until(() => Find(StudioIds.Woodcut).Extra != 0, 4, "der Holzschnitt ist fertig");

            await Empty();
            server.SetOffHandForTest("Probe", new ItemStack(WritingIds.InkAndQuill, 1));
            await HandTo(s, 0, new ItemStack(WritingIds.Parchment, 1));
            s.SetMapOpen(true);
            await Seconds(2.5);
            Shot($"{first}_32_karte_knopf");
            Press(s, "Zeichnen");
            await Until(() => Find(StudioIds.Map).Extra != 0, 15, "die Landkarte ist gezeichnet");
            s.SetMapOpen(false);
            await HandTo(s, 1, Find(StudioIds.Map));
            await Click();
            await Until(() => s.PictureWindow.IsOpen && s.PictureWindow.ForTest.Shown, 6, "die Landkarte groß");
            await Seconds(0.3);
            Shot($"{first}_33_landkarte");
            s.PictureWindow.RequestClose();

            // ---------------- Lexikon ----------------
            foreach (string page in (string[])["guide:fotografie", "guide:drucken"])
            {
                s.LexiconScreen.Open(page);
                await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, page);
                await Seconds(0.6);
                if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
                Shot($"{first}_40_lexikon_{page[6..]}");
            }
            s.LexiconScreen.Close();
            await Empty();
        }
    }
}
