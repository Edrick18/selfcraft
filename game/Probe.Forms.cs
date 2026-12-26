using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Rüstungs-Baukasten, die weiteren Bauarten: je ein voller Satz aus Schuppen, Lamellen und Brigantine mit Visier und Helmzier am
/// Ständer verbinden, anziehen, Werte und Texte prüfen und die Figur fotografieren; dann der Artikel im Lexikon und das Flicken.
/// </summary>
public partial class Probe
{
    private async Task ArmorFormsLook(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var window = s.InventoryScreen;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        var post = feet.Offset(0, 0, -2); // hier steht der Ständer
        var figureAt = new Vec3d(feet.X + 3.0, feet.Y, feet.Z - 1.5);
        ArmorPiece[] zones = [ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs];
        int visorSlot = ArmorParts.Slot(ArmorSpot.Visor, ArmorLayer.Outer), crestSlot = ArmorParts.Slot(ArmorSpot.Crest, ArmorLayer.Outer),
            helmPadding = ArmorParts.Slot(ArmorSpot.Helm, ArmorLayer.Padding), helmOuter = ArmorParts.Slot(ArmorSpot.Helm, ArmorLayer.Outer),
            kitSlot = Inventory.FirstContent + 30;

        await ArmorStage(s, feet);
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.ArmorStand, 1));
        await Until(() => client.Inventory[0].Id == BlockIds.ArmorStand, 3, "Ständer im Inventar");
        await PlaceStand(s, post);

        ItemStack[] Shown() => client.Container is { } c ? c.Slots : [];
        int SlotOfPart(ushort id) => ArmorParts.Info(id) is { } part ? ArmorParts.Slot(part.Spot, part.Layer) : -1;

        // Der Server legt Teile an ihren Platz; das Fenster muss dabei zu sein, es erfährt davon erst beim Öffnen
        void Stock(ushort id, int wear = 0) => server.PutInContainerForTest(post, SlotOfPart(id), new ItemStack(id, 1, wear));
        void ClearStand()
        {
            for (int i = 0; i < ArmorParts.StandSlots; i++) server.PutInContainerForTest(post, i, ItemStack.Empty);
        }

        void Fits(string what, float least)
        {
            var (rect, scale) = window.FrameForProbe;
            var view = window.GetViewport().GetVisibleRect();
            Note($"{what}: Maßstab {scale:0.00} bei {view.Size.X:0} × {view.Size.Y:0}");
            if (!view.Grow(1).Encloses(rect) || scale < least)
                Fail($"{what} passt nicht: {rect.Size.X:0} × {rect.Size.Y:0} im Bild {view.Size.X:0} × {view.Size.Y:0}");
        }

        // Text unter der Maus über einem angezogenen Stück: vollständig und ganz im Bild
        async Task PieceText(ArmorPiece zone, params string[] words)
        {
            string name = ArmorParts.ZoneName(zone);
            window.ProbeMouse = window.SlotCenterForProbe(ArmorParts.AssembledId(zone)) ?? throw new Exception($"{name} in keinem Feld");
            await Until(() => window.TooltipForProbe.StartsWith(name), 3, $"Text zur {name}");
            foreach (var word in words)
                if (!window.TooltipForProbe.Contains(word)) Fail($"Text der {name} ohne „{word}“: {window.TooltipForProbe}");
            await Seconds(0.3);
            if (!window.GetViewport().GetVisibleRect().Grow(1).Encloses(window.TooltipRectForProbe))
                Fail($"Text der {name} ragt aus dem Bild: {window.TooltipRectForProbe}");
        }

        // ---------------- je Bauart ein voller Satz ----------------
        (string Key, ArmorForm Form, ArmorStuff Metal, ArmorStuff Padding, ArmorStuff Crest)[] sets =
        [
            ("schuppen", ArmorForm.Scale, ArmorStuff.Bronze, ArmorStuff.Linen, ArmorStuff.Linen),
            ("lamellen", ArmorForm.Lamellar, ArmorStuff.Iron, ArmorStuff.Fur, ArmorStuff.Fur),
            ("brigantine", ArmorForm.Brigandine, ArmorStuff.Steel, ArmorStuff.Linen, ArmorStuff.Bone),
        ];
        for (int n = 0; n < sets.Length; n++)
        {
            var set = sets[n];
            string shot = $"formen_{n + 1}_{set.Key}";
            ushort[] body =
            [
                .. Enumerable.Range(0, ArmorParts.BodySpots).Select(i => (ArmorSpot)i).SelectMany(spot => new[]
                {
                    ArmorParts.Id(spot, ArmorForm.Padding, set.Padding), ArmorParts.Id(spot, ArmorForm.Chain, set.Metal),
                    ArmorParts.Id(spot, set.Form, set.Metal),
                }),
            ];
            ushort visor = ArmorParts.Id(ArmorSpot.Visor, ArmorForm.Visor, set.Metal),
                crest = ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, set.Crest);
            ushort[] all = [.. body, visor, crest];
            var helm = body.Where(id => ArmorParts.Info(id)!.Spot == ArmorSpot.Helm).ToArray();

            s.SetInventoryOpen(false);
            ClearStand();
            server.ClearInventoryForTest("Probe");
            await Until(() => client.Armor.All(a => a.IsEmpty), 3, "Rüstung abgelegt");
            foreach (var id in body.Except(helm)) Stock(id);
            server.SetSlotForTest("Probe", 0, new ItemStack(visor, 1));
            server.SetSlotForTest("Probe", 1, new ItemStack(crest, 1));
            server.SetSlotForTest("Probe", kitSlot, new ItemStack(ItemIds.SewingKit, 1));
            await Until(() => client.Inventory[0].Id == visor && client.Inventory[1].Id == crest && client.Inventory[kitSlot].Id == ItemIds.SewingKit,
                3, "Visier, Zier und Nähzeug im Inventar");

            if (n == 0) // ohne Helm sitzen Visier und Zier nirgends
            {
                await OpenStandWindow(s, post, home);
                await PickUp(client, visor);
                ExpectMark(window, visorSlot, "Blocked");
                ExpectMark(window, crestSlot, "Other");
                await Stow(client);
                s.SetInventoryOpen(false);
            }

            // Helm dazu, Visier und Zier im Fenster aufstecken
            foreach (var id in helm) Stock(id);
            await OpenStandWindow(s, post, home);
            foreach (var (id, slot) in new[] { (visor, visorSlot), (crest, crestSlot) })
            {
                await PickUp(client, id);
                ExpectMark(window, slot, "Fits");
                client.ClickSlot(SlotArea.Container, slot, 0);
                await Until(() => client.Cursor.IsEmpty && Shown().Length > slot && Shown()[slot].Id == id, 3,
                    $"im Fenster: {ItemRegistry.Get(id).Name}");
            }
            ExpectMark(window, helmPadding, "Covered");
            ExpectMark(window, helmOuter, "Covered");
            ExpectMark(window, visorSlot, "None");
            if (window.RepairEnabledForProbe) Fail($"{set.Key}: „Flicken“ frei, obwohl nichts abgenutzt ist");
            await Seconds(0.8);
            window.ShowRecipeOf(0); // eine liegengebliebene Rezeptseite aus einem früheren Schritt machte das Fenster breiter
            await Seconds(0.3);
            Fits("Ständer-Fenster", 0.85f);
            Shot(shot + "_fenster");

            if (n == 0)
            {
                var size = DisplayServer.WindowGetSize();
                DisplayServer.WindowSetSize(new Vector2I(1024, 600));
                await Seconds(0.8);
                Fits("Ständer-Fenster, klein", 0.55f);
                Shot("formen_fenster_klein");
                DisplayServer.WindowSetSize(size);
                await Seconds(0.8);
            }

            // ---------------- verbinden und anziehen ----------------
            foreach (var zone in zones)
            {
                ushort id = ArmorParts.AssembledId(zone);
                if (!window.PressCombineForProbe(zone)) Fail($"Verbinden gesperrt: {ArmorParts.ZoneName(zone)}");
                await Until(() => ArmorParts.PartsOfZone(Shown(), zone).Length == 0 && client.Cursor.Id == id, 3,
                    $"{ArmorParts.ZoneName(zone)} verbunden");
                await Stow(client);
            }
            s.SetInventoryOpen(false);
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            s.SetCharacterOpen(true);
            foreach (var zone in zones)
            {
                ushort id = ArmorParts.AssembledId(zone);
                await PickUp(client, id);
                client.ClickSlot(SlotArea.Armor, (int)zone, 0);
                await Until(() => client.Armor[(int)zone].Id == id && client.Cursor.IsEmpty, 3, $"{ArmorParts.ZoneName(zone)} angezogen");
            }

            // ---------------- Teile, Werte, Namen ----------------
            ItemStack[] OfZone(ArmorPiece zone) =>
                [.. all.Where(id => ArmorParts.Zone(ArmorParts.Info(id)!.Spot) == zone).Select(id => new ItemStack(id, 1))];
            var worn = ArmorRules.Parts(client.Armor, client.Builds);
            if (!worn.Select(p => p.Id).Order().SequenceEqual(all.Order()))
                Fail($"{set.Key}: angezogen sind {worn.Length} Teile, nicht die {all.Length} vom Ständer");
            float protection = zones.Sum(z => ArmorParts.PieceProtection(OfZone(z), z)),
                load = zones.Sum(z => ArmorParts.PieceLoad(OfZone(z), z)), warmth = zones.Sum(z => ArmorParts.PieceWarmth(OfZone(z), z));
            float gotProtection = ArmorRules.Protection(client.Armor, client.Builds), gotLoad = ArmorRules.Load(client.Armor, client.Builds),
                gotWarmth = ArmorRules.Warmth(client.Armor, client.Builds);
            Note($"{set.Key}: Schutz {gotProtection * 100:0.0} %, langsamer {gotLoad * 100:0.0} %, wärmt um {gotWarmth:0.0} °C");
            if (MathF.Abs(gotProtection - protection) > 0.001f) Fail($"{set.Key}: Schutz {gotProtection} statt {protection}");
            if (MathF.Abs(gotLoad - load) > 0.001f) Fail($"{set.Key}: langsamer {gotLoad} statt {load}");
            if (MathF.Abs(gotWarmth - warmth) > 0.01f) Fail($"{set.Key}: Wärme {gotWarmth} statt {warmth}");
            foreach (var zone in zones)
            {
                string name = ArmorUi.Name(client.Armor[(int)zone], client.Builds),
                    want = $"{ArmorParts.ZoneName(zone)} ({ArmorParts.StuffName(set.Metal)}, {ArmorParts.FormName(set.Form)})";
                if (name != want) Fail($"Name {name} statt {want}");
            }

            string Named(ushort id) => ItemRegistry.Get(id).Name;
            await PieceText(ArmorPiece.Helmet, Named(visor), Named(crest), Named(ArmorParts.Id(ArmorSpot.Helm, set.Form, set.Metal)),
                "Schutz", "langsamer", "wärmt um");
            Shot(shot + "_text_kopf");
            await PieceText(ArmorPiece.Chest, Named(ArmorParts.Id(ArmorSpot.Chest, set.Form, set.Metal)),
                Named(ArmorParts.Id(ArmorSpot.Forearms, ArmorForm.Padding, set.Padding)), "Schutz", "langsamer", "wärmt um");
            if (n == 0) Shot(shot + "_text_koerper");
            window.ProbeMouse = null;

            // ---------------- die Figur ----------------
            s.SetInventoryOpen(false);
            await FigureShots(s, figureAt, 2.4, 0.95, (shot + "_vorn", MathF.PI), (shot + "_hinten", 0f));
            await FigureShots(s, figureAt, 0.9, 1.65, (shot + "_kopf", MathF.PI + 0.6f));
        }

        // ---------------- der Artikel im Lexikon ----------------
        s.OpenLexicon("guide:ruestung");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:ruestung", 3, "Artikel zur Rüstung");
        s.LexiconScreen.ScrollForProbe(-100_000); // der Artikel war schon einmal offen und steht noch dort, wo man ihn verlassen hat
        await Seconds(0.6);
        if (s.LexiconScreen.Overflow() is { } overflow) Fail($"Lexikon, Rüstung bauen: {overflow}");
        Shot("formen_lexikon_1");
        for (int page = 2; page <= 12 && s.LexiconScreen.ScrollForProbe(560); page++)
        {
            await Seconds(0.3);
            Shot($"formen_lexikon_{page}");
        }
        foreach (bool down in new[] { true, false })
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Escape, Keycode = Key.Escape, Pressed = down });
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon schließt");

        // ---------------- flicken ----------------
        s.SetInventoryOpen(false);
        ClearStand();
        server.ClearInventoryForTest("Probe");
        await Until(() => client.Armor.All(a => a.IsEmpty) && client.Inventory[kitSlot].IsEmpty, 3, "Inventar geleert");

        // Abnutzung als Anteil der Haltbarkeit; ein Stück Material gibt die halbe zurück
        (ushort Id, float Worn, int Units)[] onStand =
        [
            (ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Fur), 0.5f, 1),
            (ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Scale, ArmorStuff.Iron), 0f, 0),
            (ArmorParts.Id(ArmorSpot.Visor, ArmorForm.Visor, ArmorStuff.Iron), 0.75f, 2),
            (ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Bone), 0f, 0),
            (ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Linen), 0.25f, 1),
            (ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Chain, ArmorStuff.Iron), 0.3f, 1),
            (ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Scale, ArmorStuff.Iron), 1f, 2), // zerbrochen
        ];
        foreach (var p in onStand) Stock(p.Id, (int)(p.Worn * ArmorParts.Info(p.Id)!.Durability));
        var damaged = onStand.Where(p => p.Units > 0).ToArray();
        var need = damaged.ToDictionary(p => ArmorParts.RepairItem(ArmorParts.Info(p.Id)!), p => p.Units);

        await OpenStandWindow(s, post, home);
        if (window.RepairEnabledForProbe) Fail("„Flicken“ ohne Nähzeug frei");
        foreach (var p in damaged)
            if (!window.ContainerWearForProbe(SlotOfPart(p.Id))) Fail($"Abnutzung nicht zu sehen: {ItemRegistry.Get(p.Id).Name}");
        window.ProbeMouse = window.RepairCenterForProbe;
        await Until(() => window.TooltipForProbe.StartsWith("Flicken"), 3, "Text am Knopf „Flicken“");
        if (!window.TooltipForProbe.Contains("Nähzeug fehlt") || !window.TooltipForProbe.Contains("du hast 0"))
            Fail($"„Flicken“ ohne Material: {window.TooltipForProbe}");

        // Nähzeug und von jedem Material eines mehr als nötig
        server.SetSlotForTest("Probe", kitSlot, new ItemStack(ItemIds.SewingKit, 1));
        int free = Inventory.FirstContent;
        foreach (var (item, units) in need) server.SetSlotForTest("Probe", free++, new ItemStack(item, units + 1));
        await Until(() => client.Inventory[kitSlot].Id == ItemIds.SewingKit && need.All(x => client.Inventory.CountOf(x.Key) > x.Value), 3,
            "Nähzeug und Material im Inventar");
        var had = need.Keys.ToDictionary(item => item, item => client.Inventory.CountOf(item));
        if (!window.RepairEnabledForProbe) Fail("„Flicken“ mit Nähzeug und abgenutzten Teilen gesperrt");
        await Until(() => !window.TooltipForProbe.Contains("Nähzeug fehlt"), 3, "Text mit Nähzeug");
        await Seconds(0.2);
        foreach (var (item, units) in need)
        {
            string line = $"{units} × {ItemRegistry.Get(item).Name} · du hast {had[item]}";
            if (!window.TooltipForProbe.Contains(line)) Fail($"Am Knopf „Flicken“ fehlt „{line}“: {window.TooltipForProbe}");
        }
        await Seconds(0.5);
        Shot("formen_flicken_1_text");
        window.ProbeMouse = null;

        if (!window.PressRepairForProbe()) Fail("„Flicken“ lässt sich nicht drücken");
        await Until(() => Shown() is var slots && damaged.All(p => slots.Length > SlotOfPart(p.Id) && slots[SlotOfPart(p.Id)].Data == 0), 3,
            "Flicken macht die Teile ganz");
        await Until(() => need.All(x => client.Inventory.CountOf(x.Key) == had[x.Key] - x.Value), 3, "Flicken verbraucht genau das Material");
        var after = server.ContainerSlotsForTest(post);
        foreach (var p in onStand)
            if (after[SlotOfPart(p.Id)] is var part && (part.Id != p.Id || part.Data != 0))
                Fail($"Nach dem Flicken am Ständer: {ItemRegistry.Get(p.Id).Name} fehlt oder ist noch abgenutzt ({part.Data})");
        foreach (var p in damaged)
            if (window.ContainerWearForProbe(SlotOfPart(p.Id))) Fail($"Balken noch da: {ItemRegistry.Get(p.Id).Name}");
        if (window.RepairEnabledForProbe) Fail("„Flicken“ nach dem Flicken noch frei");
        Note($"Nähzeug nach dem Flicken: Abnutzung {client.Inventory[kitSlot].Data}");
        await Seconds(0.8);
        Shot("formen_flicken_2_danach");

        // ---------------- aufräumen ----------------
        s.SetInventoryOpen(false);
        ClearStand();
        server.SetBlocks((post.Offset(0, 1, 0), BlockIds.Air), (post, BlockIds.Air));
        server.ClearInventoryForTest("Probe");
        client.SelectSlot(0);
        s.Player.Body.Position = home;
    }
}
