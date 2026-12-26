using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Rüstungs-Baukasten Schritt 3, Schadensarten: drei Sätze (Kette aus Eisen, Brigantine aus Stahl, Leder, je mit Polster) am Ständer
/// verbinden und anziehen, mit gleich starken Angriffen aus Hieb, Stich und Wucht den Schutz je Art ablesen (die Reihenfolge muss
/// zur Bauart passen), dazu im Fenster die Zeilen, Hovertexte und Markierungen prüfen, auch auf dem kleinen Bildschirm.
/// </summary>
public partial class Probe
{
    private async Task ArmorTypesLook(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var window = s.InventoryScreen;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        var post = feet.Offset(0, 0, -2); // hier steht der Ständer
        var attacker = home + new Vec3d(2, 0, 0); // von hier kommen die Schläge (nur für Schilde wichtig, den hat niemand)
        const float strike = 10;
        ArmorPiece[] zones = [ArmorPiece.Helmet, ArmorPiece.Chest]; // Kopf und Brust genügen
        ArmorSpot[] spots = [ArmorSpot.Helm, ArmorSpot.Chest];
        int kitSlot = Inventory.FirstContent + 30, chestChain = ArmorParts.Slot(ArmorSpot.Chest, ArmorLayer.Chain),
            chestOuter = ArmorParts.Slot(ArmorSpot.Chest, ArmorLayer.Outer);

        // Der Spieler selbst trägt und wird geschlagen (wie im Schritt der Schilde): so zeigen Fenster und Lebensanzeige dasselbe
        await ArmorStage(s, feet);
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.ArmorStand, 1));
        await Until(() => client.Inventory[0].Id == BlockIds.ArmorStand, 3, "Ständer im Inventar");
        await PlaceStand(s, post);

        ItemStack[] Shown() => client.Container is { } c ? c.Slots : [];
        int SlotOfPart(ushort id) => ArmorParts.Info(id) is { } part ? ArmorParts.Slot(part.Spot, part.Layer) : -1;
        void Stock(ushort id) => server.PutInContainerForTest(post, SlotOfPart(id), new ItemStack(id, 1));
        void ClearStand()
        {
            for (int i = 0; i < ArmorParts.StandSlots; i++) server.PutInContainerForTest(post, i, ItemStack.Empty);
        }

        // Das Fenster liegt ganz im Bild und ist nicht zu stark verkleinert
        void Fits(string what, float least)
        {
            var (rect, scale) = window.FrameForProbe;
            var view = window.GetViewport().GetVisibleRect();
            Note($"{what}: Maßstab {scale:0.00} bei {view.Size.X:0} × {view.Size.Y:0}");
            if (!view.Grow(1).Encloses(rect) || scale < least)
                Fail($"{what} passt nicht: {rect.Size.X:0} × {rect.Size.Y:0} im Bild {view.Size.X:0} × {view.Size.Y:0}, Maßstab {scale:0.00}");
        }

        void Inside(string what, Rect2 rect)
        {
            var view = window.GetViewport().GetVisibleRect();
            if (rect.Size.X < 1 || rect.Size.Y < 1) Fail($"{what}: nicht zu sehen");
            else if (!view.Grow(1).Encloses(rect)) Fail($"{what} liegt nicht im Bild: {rect} bei {view.Size.X:0} × {view.Size.Y:0}");
        }

        // alle drei Arten stehen da, in der Reihenfolge Hieb, Stich, Wucht
        void HasTypes(string what, string text)
        {
            int last = -1;
            foreach (var type in DamageTypes.All)
            {
                int at = text.IndexOf(DamageTypes.Name(type), StringComparison.Ordinal);
                if (at < 0) Fail($"{what} ohne „{DamageTypes.Name(type)}“: {text}");
                else if (at < last) Fail($"{what}: „{DamageTypes.Name(type)}“ steht nicht nach der vorigen Art: {text}");
                last = Math.Max(last, at);
            }
        }

        async Task Hover(Vector2 at, string startsWith, string what)
        {
            window.ProbeMouse = at;
            await Until(() => window.TooltipForProbe.StartsWith(startsWith), 3, $"Text zu {what}");
            await Seconds(0.3);
            Inside($"Text zu {what}", window.TooltipRectForProbe);
        }

        async Task<float> Hurt(DamageType type)
        {
            // nur heilen, wenn nötig: ein „/heilen“ bei vollem Leben käme sonst erst nach dem Angriff beim Server an und höbe ihn wieder auf
            if (client.Stats is { } hurt && hurt.Health < hurt.MaxHealth - 0.01f)
            {
                client.SendChat("/heilen");
                await Until(() => client.Stats is { } st && st.Health >= st.MaxHealth - 0.01f, 3, "geheilt");
            }
            await Seconds(Combat.GraceSeconds + 0.1); // nach dem vorigen Angriff ist man kurz unverwundbar
            float before = client.Stats!.Health;
            server.LuckForTest = 0.3; // jeder Schlag geht auf die Brust: Die Beine sind bei diesen Sätzen nackt
            server.AttackPlayerForTest("Probe", strike, attacker, type);
            await Until(() => client.Stats!.Health < before - 0.01f, 3, $"Angriff mit {DamageTypes.Name(type)} kam an");
            server.LuckForTest = null;
            return before - client.Stats!.Health;
        }

        // je Satz: Bauart, Material, der Name des Körperstücks, was an den Schäden zu sehen sein muss (Schaden, nicht Schutz: kleiner ist besser)
        (string Key, ArmorForm Form, ArmorStuff Stuff, string Name, string Rule, Func<float[], bool> Holds)[] sets =
        [
            ("kette", ArmorForm.Chain, ArmorStuff.Iron, "Körperrüstung (Eisen, Kette)", "Kette: Hieb weniger Schaden als Stich",
                d => d[(int)DamageType.Slash] < d[(int)DamageType.Pierce]),
            ("brigantine", ArmorForm.Brigandine, ArmorStuff.Steel, "Körperrüstung (Stahl, Brigantine)", "Brigantine: Stich weniger Schaden als Hieb",
                d => d[(int)DamageType.Pierce] < d[(int)DamageType.Slash]),
            ("leder", ArmorForm.Leather, ArmorStuff.Leather, "Körperrüstung (Leder)", "Leder mit Polster: Wucht am wenigsten Schaden",
                d => d[(int)DamageType.Blunt] < d[(int)DamageType.Slash] && d[(int)DamageType.Blunt] < d[(int)DamageType.Pierce]),
        ];
        for (int n = 0; n < sets.Length; n++)
        {
            var set = sets[n];
            string shot = $"typen_{n + 1}_{set.Key}";
            ushort PaddingOf(ArmorSpot spot) => ArmorParts.Id(spot, ArmorForm.Padding, ArmorStuff.Linen);
            ushort MainOf(ArmorSpot spot) => ArmorParts.Id(spot, set.Form, set.Stuff);
            // beim Leder wird das Körperteil von Hand aufgesteckt: so zeigen die Markierungen, dass es nur Polster braucht, keine Kette
            bool byHand = set.Form == ArmorForm.Leather;
            ushort handPart = MainOf(ArmorSpot.Chest);

            // ---------------- am Ständer stecken ----------------
            s.SetInventoryOpen(false);
            ClearStand();
            foreach (var spot in spots)
            {
                Stock(PaddingOf(spot));
                if (!(byHand && spot == ArmorSpot.Chest)) Stock(MainOf(spot));
            }
            server.SetSlotForTest("Probe", kitSlot, new ItemStack(ItemIds.SewingKit, 1));
            if (byHand) server.SetSlotForTest("Probe", 0, new ItemStack(handPart, 1));
            await Until(() => client.Inventory[kitSlot].Id == ItemIds.SewingKit && (!byHand || client.Inventory[0].Id == handPart), 3,
                "Nähzeug und Teile im Inventar");
            await OpenStandWindow(s, post, home);
            window.ShowRecipeOf(0); // eine liegengebliebene Rezeptseite aus einem früheren Schritt machte das Fenster breiter
            if (byHand)
            {
                await PickUp(client, handPart);
                await Seconds(0.2);
                ExpectMark(window, chestOuter, "Fits"); // Leder braucht nur das Polster darunter
                ExpectMark(window, chestChain, "Other");
                client.ClickSlot(SlotArea.Container, chestOuter, 0);
                await Until(() => client.Cursor.IsEmpty && Shown().Length > chestOuter && Shown()[chestOuter].Id == handPart, 3,
                    $"im Fenster: {ItemRegistry.Get(handPart).Name}");
            }
            await Seconds(0.5);
            if (byHand) ExpectMark(window, ArmorParts.Slot(ArmorSpot.Chest, ArmorLayer.Padding), "Covered"); // das Polster liegt unter dem Leder

            // Zeilen am Ständer: stimmen mit dem überein, was der Server dort sieht
            await Until(() => window.StandTextForProbe == ArmorText.StandText(server.ContainerSlotsForTest(post)), 3, "Schutz am Ständer im Fenster");
            HasTypes($"{set.Key}: Schutz am Ständer", window.StandTextForProbe);
            Inside($"{set.Key}: Schutz am Ständer", window.StandTextRectForProbe);
            // und im Charakterfenster daneben: was der Spieler gerade trägt (beim ersten Satz noch nichts)
            s.SetCharacterOpen(true);
            await Seconds(0.3);
            var wornNow = ArmorText.Worn(client.Armor, client.Builds);
            foreach (var line in ArmorText.Lines(wornNow))
                if (!window.ArmorTextForProbe.Contains(line)) Fail($"{set.Key}: unter der Figur fehlt „{line}“: {window.ArmorTextForProbe}");
            Inside($"{set.Key}: Zeilen unter der Figur", window.ArmorTextRectForProbe);
            Shot(shot + "_charakter_am_staender");
            window.CloseCharacter();
            await Seconds(0.3);
            Fits("Ständer-Fenster", 0.85f);
            Shot(shot + "_fenster");

            // Hovertext über dem Körperteil: Hieb, Stich, Wucht
            string partName = ItemRegistry.Get(MainOf(ArmorSpot.Chest)).Name;
            int mainSlot = ArmorParts.Slot(ArmorSpot.Chest, ArmorParts.Info(MainOf(ArmorSpot.Chest))!.Layer); // die Kette sitzt nicht außen
            await Hover(window.ContainerSlotCenterForProbe(mainSlot), partName, partName);
            HasTypes($"{set.Key}: Text zu {partName}", window.TooltipForProbe);
            if (!window.TooltipForProbe.Contains("Schutz hier:")) Fail($"{set.Key}: Text zu {partName} ohne „Schutz hier:“: {window.TooltipForProbe}");
            if (window.TooltipForProbe.Contains("aus Leder")) Fail($"Lederteil heißt „aus Leder“: {window.TooltipForProbe}");
            Shot(shot + "_text_teil");
            window.ProbeMouse = null;

            // der kleine Bildschirm (wie in ArmorFormsLook): jetzt trägt der Spieler den vorigen Satz, am Ständer steckt der neue
            if (n == sets.Length - 1)
            {
                var size = DisplayServer.WindowGetSize();
                DisplayServer.WindowSetSize(new Vector2I(1024, 600));
                await Seconds(0.8);
                Fits("Ständer-Fenster, klein", 0.55f);
                Inside("Ständer-Fenster, klein: Schutz am Ständer", window.StandTextRectForProbe);
                Shot("typen_fenster_klein");
                s.SetCharacterOpen(true);
                await Seconds(0.3);
                if (!window.ArmorTextForProbe.Contains("Hieb") || !window.ArmorTextForProbe.Contains("Wucht"))
                    Fail($"Charakterfenster, klein: Zeilen ohne Hieb/Wucht: {window.ArmorTextForProbe}");
                Inside("Charakterfenster, klein: Zeilen unter der Figur", window.ArmorTextRectForProbe);
                Shot("typen_charakter_klein");
                window.CloseCharacter();
                DisplayServer.WindowSetSize(size);
                await Seconds(0.8);
            }

            // ---------------- verbinden ----------------
            foreach (var zone in zones)
            {
                ushort id = ArmorParts.AssembledId(zone);
                if (!window.PressCombineForProbe(zone)) Fail($"Verbinden gesperrt: {ArmorParts.ZoneName(zone)}");
                await Until(() => ArmorParts.PartsOfZone(Shown(), zone).Length == 0 && client.Cursor.Id == id, 3,
                    $"{ArmorParts.ZoneName(zone)} verbunden");
                await Stow(client);
            }

            // ---------------- anziehen: erst das Alte aus, dann das Neue an ----------------
            s.SetInventoryOpen(false);
            foreach (var zone in zones) server.SetArmorForTest("Probe", (int)zone, 0);
            await Until(() => client.Armor.All(a => a.IsEmpty), 3, "alte Rüstung abgelegt");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            foreach (var zone in zones)
            {
                ushort id = ArmorParts.AssembledId(zone);
                await PickUp(client, id);
                client.ClickSlot(SlotArea.Armor, (int)zone, 0);
                await Until(() => client.Armor[(int)zone].Id == id && client.Cursor.IsEmpty, 3, $"{ArmorParts.ZoneName(zone)} angezogen");
            }
            string name = ArmorUi.Name(client.Armor[(int)ArmorPiece.Chest], client.Builds);
            if (name != set.Name) Fail($"Name {name} statt {set.Name}");
            s.SetInventoryOpen(false);

            // ---------------- drei gleich starke Angriffe ----------------
            var damage = new float[DamageTypes.Count];
            foreach (var type in DamageTypes.All)
            {
                float expected = Combat.Through(strike, 0, ArmorRules.GuardAt(client.Armor, client.Builds, ArmorSpot.Chest, type));
                damage[(int)type] = await Hurt(type);
                if (MathF.Abs(damage[(int)type] - expected) > 0.06f)
                    Fail($"{set.Key}: {DamageTypes.Name(type)} richtete {damage[(int)type]:0.00} an statt {expected:0.00}");
            }
            Note($"{set.Key}: Schaden bei {strike}: Hieb {damage[0]:0.00}, Stich {damage[1]:0.00}, Wucht {damage[2]:0.00}");
            if (!set.Holds(damage)) Fail($"{set.Key}: {set.Rule} ({string.Join(", ", DamageTypes.All.Select(t => $"{DamageTypes.Name(t)} {damage[(int)t]:0.00}"))})");
            client.SendChat("/heilen");

            // ---------------- Inventar und Charakterfenster: Zeilen unter der Figur und Text zum Stück ----------------
            s.SetInventoryOpen(true);
            s.SetCharacterOpen(true);
            await Seconds(0.6);
            window.ShowRecipeOf(0);
            await Seconds(0.3);
            var worn = ArmorText.Worn(client.Armor, client.Builds);
            HasTypes($"{set.Key}: Zeilen neben der Figur", window.ArmorTextForProbe);
            foreach (var line in ArmorText.Lines(worn))
                if (!window.ArmorTextForProbe.Contains(line)) Fail($"{set.Key}: neben der Figur fehlt „{line}“: {window.ArmorTextForProbe}");
            Inside($"{set.Key}: Zeilen neben der Figur", window.ArmorTextRectForProbe);
            Note($"{set.Key}: Zeilen neben der Figur: {window.ArmorTextForProbe.Replace('\n', '|')}");
            await Hover(window.SlotCenterForProbe(ItemIds.BodyArmor) ?? throw new Exception("Körperrüstung in keinem Feld"), set.Name, set.Name);
            HasTypes($"{set.Key}: Text zur Körperrüstung", window.TooltipForProbe);
            string want = "Schutz: " + ArmorText.Compact(ArmorText.OfPiece(ArmorParts.Of(client.Armor[(int)ArmorPiece.Chest], client.Builds), ArmorPiece.Chest), "0.#");
            if (!window.TooltipForProbe.Contains(want)) Fail($"{set.Key}: Text zur Körperrüstung ohne „{want}“: {window.TooltipForProbe}");
            Shot(shot + "_text_stueck");
            window.ProbeMouse = null;
            await Seconds(0.2);
            Shot(shot + "_inventar");
        }

        // ---------------- das Inventar auf dem kleinen Bildschirm, mit dem Lederharnisch am Leib ----------------
        {
            var size = DisplayServer.WindowGetSize();
            DisplayServer.WindowSetSize(new Vector2I(1024, 600));
            await Seconds(0.8);
            Fits("Inventar, klein", 0.1f);
            if (!window.ArmorTextForProbe.Contains("Wucht")) Fail($"Inventar, klein: Zeilen unter der Figur ohne Wucht: {window.ArmorTextForProbe}");
            Inside("Inventar, klein: Zeilen unter der Figur", window.ArmorTextRectForProbe);
            Shot("typen_inventar_klein");
            DisplayServer.WindowSetSize(size);
            await Seconds(0.8);
        }

        // ---------------- die neuen Artikel im Lexikon: Schadensarten und Leder gerben ----------------
        s.SetInventoryOpen(false);
        foreach (var (guide, key) in new[] { ("guide:schaden", "schaden"), ("guide:gerben", "gerben") })
        {
            s.OpenLexicon(guide);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == guide, 3, $"Artikel {guide}");
            s.LexiconScreen.ScrollForProbe(-100_000); // er steht sonst dort, wo man ihn zuletzt verlassen hat
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } overflow) Fail($"Lexikon, {guide}: {overflow}");
            Shot($"typen_lexikon_{key}_1");
            for (int page = 2; page <= 8 && s.LexiconScreen.ScrollForProbe(560); page++)
            {
                await Seconds(0.3);
                Shot($"typen_lexikon_{key}_{page}");
            }
            foreach (bool down in new[] { true, false })
                Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Escape, Keycode = Key.Escape, Pressed = down });
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon schließt");
        }

        // ---------------- aufräumen ----------------
        window.ProbeMouse = null;
        s.SetInventoryOpen(false);
        ClearStand();
        server.SetBlocks((post.Offset(0, 1, 0), BlockIds.Air), (post, BlockIds.Air));
        server.ClearInventoryForTest("Probe");
        client.SendChat("/heilen");
        client.SelectSlot(0);
        s.Player.Body.Position = home;
    }
}
