using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

// Paket Writing (13): Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void WritingSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.AddRange([("Schreiben", WritingLook), ("Kamera", KameraLook)]);

        /// <summary>Die Dinge in Hand und Gepäck, ein Buch schreiben, signieren und lesen, zwei Wegweiser beschriften und das Lexikon.</summary>
        private async Task WritingLook(GameSession s)
        {
            var server = s.Server!;
            int first = ContentPacks.Of(ContentId.Writing).FirstProbe;
            async Task Click()
            {
                RightMouse(true);
                await Seconds(0.08);
                RightMouse(false);
            }
            void Press(Node window, string text)
            {
                var button = window.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.Text == text && b.IsVisibleInTree() && !b.Disabled);
                if (button is null) Fail($"Knopf „{text}“ fehlt");
                else button.EmitSignal(BaseButton.SignalName.Pressed);
            }

            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            server.SetOffHandForTest("Probe", ItemStack.Empty);
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 11");
            var feet = s.Player.WorldPosition.ToBlockPos();
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
            var ground = new List<(BlockPos, ushort)>();
            for (int x = -10; x <= 10; x++)
            for (int z = -12; z <= 6; z++)
            {
                ground.Add((feet.Offset(x, -1, z), BlockIds.Planks));
                for (int y = 0; y <= 6; y++) ground.Add((feet.Offset(x, y, z), BlockIds.Air));
            }
            server.SetBlocks([.. ground]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(10, -1, 6)) == BlockIds.Planks, 10, "Boden steht");
            await Seconds(1);

            // Im Gepäck
            ushort[] all = [WritingIds.Sieve, WritingIds.Pulp, WritingIds.Parchment, WritingIds.InkAndQuill, WritingIds.Signpost, .. WritingIds.Books];
            for (int i = 0; i < all.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(all[i], all[i] == WritingIds.Pulp ? 4 : 1));
            await Until(() => s.Client.Inventory[all.Length - 1].Id == all[^1], 4, "alles im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"{first}_01_gepaeck");
            s.SetInventoryOpen(false);

            // In der Hand
            server.ClearInventoryForTest("Probe");
            LookFrom(s, Spot(feet, 0, 0, 1), Spot(feet, 0, 1.3, -5));
            foreach (var (name, item) in new[] { ("sieb", WritingIds.Sieve), ("tinte", WritingIds.InkAndQuill), ("brei", WritingIds.Pulp) })
            {
                await HandTo(s, 0, new ItemStack(item, 1));
                Shot($"{first}_02_hand_{name}");
            }

            // Ein Buch schreiben: Buch in die Hand, Tinte und Feder in die Nebenhand, Rechtsklick
            server.ClearInventoryForTest("Probe");
            server.SetOffHandForTest("Probe", new ItemStack(WritingIds.InkAndQuill, 1));
            await HandTo(s, 0, new ItemStack(WritingIds.BookOf(Dye.Red), 1));
            await Until(() => s.Client.OffHand.Id == WritingIds.InkAndQuill, 3, "Schreibzeug in der Nebenhand");
            Shot($"{first}_03_buch_und_feder");
            await Click();
            await Until(() => s.BookWindow?.IsOpen == true, 4, "das Buch geht auf");
            var book = s.BookWindow!;
            var frame = book.FindChildren("*", "PanelContainer", true, false).OfType<PanelContainer>().First();

            // Eine Seite nimmt nur, was auf ihr zu sehen ist
            var page = book.PartsForTest.Page;
            for (int i = 1; i <= 16; i++)
            {
                page.SetCaretLine(page.GetLineCount() - 1);
                page.SetCaretColumn(page.GetLine(page.GetLineCount() - 1).Length);
                page.InsertTextAtCaret($"{i}. Hinter der zweiten Eiche links, dann immer am Bach entlang, bis die Steine rot werden.\n");
                await Seconds(0.05);
            }
            await Seconds(0.4);
            if (page.GetTotalVisibleLineCount() > WritingText.PageLines || page.GetTotalVisibleLineCount() < WritingText.PageLines - 2 || page.GetVisibleLineCount() < WritingText.PageLines)
                Fail($"Seite: {page.GetTotalVisibleLineCount()} Zeilen geschrieben, {page.GetVisibleLineCount()} sichtbar, {WritingText.PageLines} erlaubt");
            Shot($"{first}_03b_volle_seite");
            page.Text = "";
            page.EmitSignal(TextEdit.SignalName.TextChanged);

            book.PartsForTest.Title.Text = "Wege ins Tal";
            book.PartsForTest.Page.Text = "Am dritten Tag fanden wir den Pass.\n\nHinter der zweiten Eiche links, dann immer am Bach entlang, bis die Steine rot werden. Dort liegt Kupfer offen.\n\nDie Nacht war kalt. Nehmt Felle mit.";
            book.PartsForTest.Page.EmitSignal(TextEdit.SignalName.TextChanged);
            await Seconds(0.5);
            Shot($"{first}_04_schreiben");
            Press(book, "▶");
            await Seconds(0.2);
            book.PartsForTest.Page.Text = "Die zweite Seite: Vorräte zählen, Feuer hüten.";
            book.PartsForTest.Page.EmitSignal(TextEdit.SignalName.TextChanged);
            Press(book, "Signieren");
            await Seconds(0.4);
            Shot($"{first}_05_nachfrage");
            Press(book, "Signieren");
            await Until(() => !book.IsOpen && s.Client.Inventory[0].Extra > 0, 4, "signiert");
            int id = s.Client.Inventory[0].Extra;
            await Until(() => server.BookForTest(id) is { Signed: true, Pages.Count: 2 } && s.Client.BookHeads.ContainsKey(id), 4, "Titel bekannt");
            server.SetOffHandForTest("Probe", ItemStack.Empty);
            s.Client.SelectSlot(1);
            await Seconds(0.3);
            s.Client.SelectSlot(0);
            await Seconds(0.5);
            Shot($"{first}_06_name_in_der_leiste");
            await Click();
            await Until(() => book.IsOpen && book.View is { Editable: false }, 4, "zum Lesen offen");
            await Seconds(0.4);
            Shot($"{first}_07_lesen");
            PressKeyDown(Key.Escape, true);
            PressKeyDown(Key.Escape, false);
            await Until(() => !book.IsOpen, 3, "Escape schließt");

            // Abschreiben: Schreibzeug in die Nebenhand, ein leeres Pergament ins Gepäck, beim Lesen übertragen; die Abschrift öffnen
            server.SetOffHandForTest("Probe", new ItemStack(WritingIds.InkAndQuill, 1));
            server.SetSlotForTest("Probe", 5, new ItemStack(WritingIds.Parchment, 1));
            await Until(() => s.Client.OffHand.Id == WritingIds.InkAndQuill && s.Client.Inventory[5].Id == WritingIds.Parchment, 3, "Pergament und Feder");
            await Click();
            await Until(() => book.IsOpen && book.View is { Editable: false }, 4, "Signiertes bleibt auch mit Feder zum Lesen");
            Press(book, "Abschreiben");
            int Copy() => Enumerable.Range(0, s.Client.Inventory.Size).FirstOrDefault(i => s.Client.Inventory[i] is { Id: WritingIds.Parchment, Extra: > 0 }, -1);
            await Until(() => Copy() >= 0, 4, "die Abschrift liegt im Gepäck");
            Press(book, "Fertig");
            await Until(() => !book.IsOpen, 3, "Fertig schließt");
            s.Client.SelectSlot(Copy());
            await Seconds(0.5);
            await Click();
            await Until(() => book.IsOpen && book.View is { Transcriber: "Probe", Pages.Count: 1 }, 4, "die Abschrift nennt den Abschreiber");
            await Seconds(0.4);
            if (frame.Size.Y > 700) Fail($"das Buchfenster ist {frame.Size.Y} hoch, bei 720 Zeilen Bild passt es nicht");
            Shot($"{first}_07b_abschrift");
            Press(book, "Fertig");
            await Until(() => !book.IsOpen, 3, "zu");

            // Wegweiser setzen und beschriften
            server.ClearInventoryForTest("Probe");
            var post = feet.Offset(0, 0, -5);
            LookFrom(s, Spot(feet, 0, 0, -2.6), Spot(feet, 0, 0, -5));
            await HandTo(s, 0, new ItemStack(WritingIds.Signpost, 2));
            await Click();
            await Until(() => WritingIds.IsFoot(s.Client.World.GetBlock(post)) && WritingIds.IsTop(s.Client.World.GetBlock(post.Offset(0, 1, 0))), 4, "der Pfosten steht");
            Shot($"{first}_08_pfosten");
            await HandTo(s, 1, new ItemStack(ItemIds.Charcoal, 20));
            LookFrom(s, Spot(feet, 0, 0, -2.6), Spot(feet, 0, 1.3, -5));
            await Seconds(0.3);
            PressKeyDown(Key.Shift, true);
            await Seconds(0.3);
            await Click();
            PressKeyDown(Key.Shift, false);
            await Until(() => s.SignpostWindow?.IsOpen == true, 4, "die Beschriftung geht auf");
            var sign = s.SignpostWindow!;
            string[] texts = ["Kupfergrube", "Zum Fluss", "Händlerlager", "Südwald", "Altes Gehöft", "", "Heimweg", "Weite Ebene 2 km"];
            for (int i = 0; i < texts.Length; i++) sign.Lines[i].Text = texts[i];
            await Seconds(0.4);
            Shot($"{first}_09_beschriften");
            Press(sign, "Fertig");
            await Until(() => !sign.IsOpen && s.SignpostView?.TextsAt(post).Count == 7, 5, "sieben Bretter mit Schrift");

            // Ein zweiter in Farbe
            var other = feet.Offset(4, 0, -5);
            LookFrom(s, Spot(feet, 4, 0, -2.6), Spot(feet, 4, 0, -5));
            s.Client.SelectSlot(0);
            await Seconds(0.5);
            await Click();
            await Until(() => WritingIds.IsFoot(s.Client.World.GetBlock(other)), 4, "der zweite steht");
            await HandTo(s, 2, new ItemStack(ItemIds.DyeOf(Dye.Red), 8));
            var red = SignpostData.Empty();
            red[0] = "Gefahr";
            red[2] = "Bärenhöhle";
            red[4] = "Sumpf";
            red[6] = "Sicher";
            s.Client.SendContent(new SignpostSaveMsg(other, red));
            await Until(() => s.SignpostView?.TextsAt(other).Count == 4, 5, "rote Schrift");
            server.ClearInventoryForTest("Probe");

            s.Hud.Visible = false;
            async Task Near(string name, Vec3d from, Vec3d to, float fov = 45) =>
                await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), $"{first}_{name}", fov, 0.8);
            await Near("10_von_sueden", Spot(feet, 0, 1.7, -2.2), Spot(feet, 0, 1.35, -5));
            await Near("11_von_osten", Spot(feet, 2.8, 1.7, -5), Spot(feet, 0, 1.35, -5));
            await Near("12_von_norden", Spot(feet, -0.6, 2, -8), Spot(feet, 0, 1.3, -5));
            await Near("13_beide", Spot(feet, 2, 2.6, 0.4), Spot(feet, 2, 1.1, -5), 60);
            await Near("14_farbe", Spot(feet, 4, 1.7, -2.4), Spot(feet, 4, 1.35, -5));
            s.Hud.Visible = true;

            // Lexikon
            s.LexiconScreen.Open("guide:schreiben");
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:schreiben", 3, "Lexikonseite");
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            Shot($"{first}_15_lexikon");
            s.LexiconScreen.Close();
            server.ClearInventoryForTest("Probe");
        }
    }
}
