using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Language;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Model = Selfcraft.Game.Player.PlayerModel;

namespace Selfcraft.Game;

/// <summary>
/// Rüstungs-Baukasten: Ständer setzen, Teile von Hand und im Fenster aufstecken, alle drei Zonen verbinden, anziehen, Werte prüfen,
/// die Figur von vorn und hinten und ein Mitspieler damit, dann ein Stück wieder zerlegen.
/// </summary>
public partial class Probe
{
    private async Task ArmorStandLook(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var window = s.InventoryScreen;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        var post = feet.Offset(0, 0, -2); // hier steht der Ständer
        ArmorPiece[] zones = [ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs];

        await ArmorStage(s, feet);

        // Kopf: Fellhaube und Stahl; Körper: Leinen und Eisen; Beine: Leinen und Bronze
        ushort Part(ArmorSpot spot, ArmorLayer layer) => ArmorParts.Id(spot,
            layer switch { ArmorLayer.Padding => ArmorForm.Padding, ArmorLayer.Chain => ArmorForm.Chain, _ => ArmorForm.Plate }, ArmorParts.Zone(spot) switch
        {
            ArmorPiece.Helmet => layer == ArmorLayer.Padding ? ArmorStuff.Fur : ArmorStuff.Steel,
            ArmorPiece.Chest => layer == ArmorLayer.Padding ? ArmorStuff.Linen : ArmorStuff.Iron,
            _ => layer == ArmorLayer.Padding ? ArmorStuff.Linen : ArmorStuff.Bronze,
        });
        var all = Enumerable.Range(0, ArmorParts.BodySpots * ArmorParts.Layers) // ohne Visier und Zier
            .Select(i => Part(ArmorParts.SpotOfSlot(i), ArmorParts.LayerOfSlot(i))).ToArray();
        int chestPadding = ArmorParts.Slot(ArmorSpot.Chest, ArmorLayer.Padding), chestChain = ArmorParts.Slot(ArmorSpot.Chest, ArmorLayer.Chain),
            chestPlate = ArmorParts.Slot(ArmorSpot.Chest, ArmorLayer.Outer), thighPadding = ArmorParts.Slot(ArmorSpot.Thighs, ArmorLayer.Padding),
            thighChain = ArmorParts.Slot(ArmorSpot.Thighs, ArmorLayer.Chain), thighPlate = ArmorParts.Slot(ArmorSpot.Thighs, ArmorLayer.Outer);

        // Schnellleiste: Ständer, drei Brustteile und eine Schenkelplatte zum Aufstecken von Hand; Feld 8 bleibt leer
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.ArmorStand, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(all[chestPadding], 1));
        server.SetSlotForTest("Probe", 2, new ItemStack(all[chestChain], 1));
        server.SetSlotForTest("Probe", 3, new ItemStack(all[chestPlate], 1));
        server.SetSlotForTest("Probe", 4, new ItemStack(all[thighPlate], 1));
        int packed = Inventory.FirstContent;
        for (int i = 0; i < all.Length; i++)
            if (i != chestPadding && i != chestChain && i != chestPlate && i != thighPlate)
                server.SetSlotForTest("Probe", packed++, new ItemStack(all[i], 1));
        await Until(() => client.Inventory[0].Id == BlockIds.ArmorStand && client.Inventory[packed - 1].Id != 0, 5, "Teile im Inventar");

        ItemStack[] On() => server.ContainerSlotsForTest(post);
        ushort OnSlot(int slot) => On() is var slots && slot < slots.Length ? slots[slot].Id : (ushort)0;
        int InventorySlotOf(ushort id) => SlotWith(client, id);
        ItemStack[] Shown() => client.Container is { } c ? c.Slots : [];

        async Task ShotOfStand(string name)
        {
            s.SetInventoryOpen(false);
            LookFrom(s, new Vec3d(post.X + 1.3, feet.Y, post.Z + 2.1), new Vec3d(post.X + 0.5, feet.Y + 0.95, post.Z + 0.5));
            await Seconds(1);
            Shot(name);
        }

        // ---------------- setzen ----------------
        await PlaceStand(s, post);

        // ---------------- von Hand ----------------
        async Task ByHand(int hotbar)
        {
            s.SetInventoryOpen(false);
            s.Player.Body.Position = home;
            client.SelectSlot(hotbar);
            await Seconds(0.3);
            await AimAt(s, post, 8, 8, 8);
            await RightClickOnce(sneak: false);
        }

        foreach (var (hotbar, slot) in new[] { (1, chestPadding), (2, chestChain), (3, chestPlate) })
        {
            await ByHand(hotbar);
            await Until(() => OnSlot(slot) == all[slot] && client.Inventory[hotbar].IsEmpty, 3, $"von Hand: {ItemRegistry.Get(all[slot]).Name}");
        }
        await ByHand(4); // Schenkelplatte ohne Polster und Kette: bleibt in der Hand
        await Seconds(0.5);
        if (OnSlot(thighPlate) != 0 || client.Inventory[4].Id != all[thighPlate]) Fail("Ständer: Platte ohne Polster und Kette angenommen");
        await Until(() => client.Displays.TryGetValue(post, out var d) && d.Count(x => !x.IsEmpty) == 3, 3, "drei Teile am Ständer zu sehen");

        // ---------------- Fenster: Knöpfe, Markierungen, Zerlege-Feld ----------------
        Task OpenStand() => OpenStandWindow(s, post, home);
        Task Pick(ushort id) => PickUp(client, id);
        Task PutBack() => Stow(client);

        async Task Put(int slot)
        {
            await Pick(all[slot]);
            client.ClickSlot(SlotArea.Container, slot, 0);
            await Until(() => client.Cursor.IsEmpty && Shown()[slot].Id == all[slot], 3, $"im Fenster: {ItemRegistry.Get(all[slot]).Name}");
        }

        void Mark(int slot, string expected) => ExpectMark(window, slot, expected);

        void Buttons(bool head, bool body, bool legs, string when)
        {
            bool[] want = [head, body, legs];
            foreach (var zone in zones)
                if (window.CombineEnabledForProbe(zone) != want[(int)zone])
                    Fail($"Ständer, {when}: Knopf {ArmorRules.SlotName((int)zone)} {(want[(int)zone] ? "gesperrt" : "frei")}");
        }

        await OpenStand();
        if (window.StandFigure is null) Fail("Ständer: die Vorschau fehlt");
        Buttons(false, false, false, "ohne Nähzeug");
        int kitSlot = Inventory.FirstContent + 39;
        server.SetSlotForTest("Probe", kitSlot, new ItemStack(ItemIds.SewingKit, 1));
        await Until(() => client.Inventory[kitSlot].Id == ItemIds.SewingKit, 3, "Nähzeug im Inventar");
        Buttons(false, true, false, "nur die Brust steckt");
        Mark(chestPadding, "Covered");
        Mark(chestChain, "Covered");
        Mark(chestPlate, "None");

        // Name und Werte eines Teils unter der Maus
        window.ProbeMouse = window.ContainerSlotCenterForProbe(chestPlate);
        await Until(() => window.TooltipForProbe.Contains(Lang.Say("Brust · Platte"), StringComparison.OrdinalIgnoreCase), 3, "Text zur Brustplatte");
        foreach (var word in new[] { "Brustplatte aus Eisen", "Haltbarkeit", "Schutz", "langsamer" })
            if (!window.TooltipForProbe.Contains(Lang.Say(word), StringComparison.OrdinalIgnoreCase)) Fail($"Text eines Teils ohne „{word}“: {window.TooltipForProbe}");
        await Seconds(0.5);
        Shot("staender_1_text_teil");
        window.ProbeMouse = null;

        // ---------------- im Fenster: Körper und Kopf ----------------
        // innen zuerst: die Felder zählen je Stelle von Polster nach Platte
        foreach (int slot in Enumerable.Range(0, all.Length))
            if (ArmorParts.Zone(ArmorParts.SpotOfSlot(slot)) != ArmorPiece.Legs && OnSlot(slot) == 0)
                await Put(slot);
        Buttons(true, true, false, "Kopf und Körper stecken");
        await ShotOfStand("staender_2_welt_halb");
        await OpenStand();

        // Beine: Polster stecken, dann mit Teilen am Mauszeiger die Markierungen ansehen
        await Put(thighPadding);
        await Pick(all[thighPlate]);
        Mark(thighPlate, "Blocked"); // ohne Kette
        Mark(ArmorParts.Slot(ArmorSpot.Shins, ArmorLayer.Outer), "Other");
        Mark(ArmorParts.WholeSlot, "Other");
        window.ProbeMouse = window.ContainerSlotCenterForProbe(thighPlate) + new Vector2(10, 6);
        await Seconds(0.8);
        Shot("staender_3_fenster_gesperrt");
        await PutBack();
        await Pick(all[thighChain]);
        Mark(thighChain, "Fits");
        window.ProbeMouse = window.ContainerSlotCenterForProbe(thighChain) + new Vector2(10, 6);
        await Seconds(0.8);
        Shot("staender_4_fenster_passt");
        await PutBack();
        window.ProbeMouse = null;
        foreach (int slot in Enumerable.Range(0, all.Length))
            if (OnSlot(slot) == 0)
                await Put(slot);
        Buttons(true, true, true, "voll");
        await Seconds(0.8);
        Note($"Rüstungsständer-Fenster: Maßstab {window.FrameForProbe.Scale:0.00}");
        Shot("staender_5_fenster_voll");
        await ShotOfStand("staender_6_welt_voll");

        // ---------------- der Artikel im Lexikon ----------------
        s.SetInventoryOpen(false);
        var help = Selfcraft.Core.Help.Lexicon.HelpFor(BlockIds.ArmorStand);
        if (help != "guide:ruestung") Fail($"„?“ am Ständer führt zu {help}");
        s.OpenLexicon(help);
        await Seconds(0.6);
        Shot("staender_lexikon_1");
        foreach (int page in new[] { 2, 3, 4 })
        {
            s.LexiconScreen.ScrollForProbe(620);
            await Seconds(0.3);
            Shot($"staender_lexikon_{page}");
        }
        foreach (bool down in new[] { true, false }) // über die Taste schließen: nur so wird das Fenster darunter wieder frei
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Escape, Keycode = Key.Escape, Pressed = down });
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon schließt");
        await Seconds(0.3);

        // ---------------- verbinden ----------------
        await OpenStand();
        var built = zones.ToDictionary(z => z, z => ArmorParts.PartsOfZone(Shown(), z));
        ItemStack Find(ushort id) =>
            client.Cursor.Id == id ? client.Cursor
            : InventorySlotOf(id) is var i && i >= 0 ? client.Inventory[i]
            : client.OffHand.Id == id ? client.OffHand
            : Shown() is var slots && slots.Length > ArmorParts.WholeSlot && slots[ArmorParts.WholeSlot].Id == id ? slots[ArmorParts.WholeSlot]
            : ItemStack.Empty;

        foreach (var zone in zones)
        {
            ushort id = ArmorParts.AssembledId(zone);
            if (!window.PressCombineForProbe(zone)) Fail($"Verbinden gesperrt: {ArmorParts.ZoneName(zone)}");
            await Until(() => ArmorParts.PartsOfZone(Shown(), zone).Length == 0 && !Find(id).IsEmpty, 3, $"{ArmorParts.ZoneName(zone)} verbunden");
            // wo der Server das Stück auch hinlegt, es kommt ins Inventar
            if (client.Cursor.IsEmpty && InventorySlotOf(id) < 0)
            {
                client.ClickSlot(SlotArea.Container, ArmorParts.WholeSlot, 0);
                await Until(() => client.Cursor.Id == id, 3, "Stück aus dem Zerlege-Feld nehmen");
            }
            if (client.Cursor.Id == id) await PutBack();
            await Until(() => InventorySlotOf(id) >= 0, 3, $"{ArmorParts.ZoneName(zone)} im Inventar");
        }
        Buttons(false, false, false, "nach dem Verbinden");
        if (client.Inventory[InventorySlotOf(ItemIds.SewingKit)].Data <= 0) Fail("Das Nähzeug nutzt sich beim Verbinden nicht ab");

        var names = new[] { "Kopfrüstung (Stahl)", "Körperrüstung (Eisen)", "Beinrüstung (Bronze)" };
        var icons = new[] { all[ArmorParts.Slot(ArmorSpot.Helm, ArmorLayer.Outer)], all[chestPlate], all[thighPlate] };
        foreach (var zone in zones)
        {
            var piece = Find(ArmorParts.AssembledId(zone));
            var parts = client.Builds.Get(piece.Extra) ?? [];
            if (!parts.Select(p => p.Id).Order().SequenceEqual(built[zone].Select(p => p.Id).Order()))
                Fail($"{ArmorParts.ZoneName(zone)}: {parts.Length} Teile im Stück statt {built[zone].Length}");
            if (ArmorUi.Name(piece, client.Builds) != names[(int)zone]) Fail($"Name {ArmorUi.Name(piece, client.Builds)} statt {names[(int)zone]}");
            if (ArmorUi.IconId(piece, client.Builds) != icons[(int)zone]) Fail($"{names[(int)zone]}: falsches Bild");
        }

        // ---------------- anziehen ----------------
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        s.SetInventoryOpen(true);
        s.SetCharacterOpen(true);
        foreach (var zone in zones)
        {
            ushort id = ArmorParts.AssembledId(zone);
            await Pick(id);
            client.ClickSlot(SlotArea.Armor, (int)zone, 0);
            await Until(() => client.Armor[(int)zone].Id == id && client.Cursor.IsEmpty, 3, $"{ArmorParts.ZoneName(zone)} angezogen");
        }
        float protection = zones.Sum(z => ArmorParts.PieceProtection(built[z], z));
        float shownProtection = ArmorRules.Protection(client.Armor, client.Builds);
        float load = ArmorRules.Load(client.Armor, client.Builds), warmth = ArmorRules.Warmth(client.Armor, client.Builds);
        Note($"Voll gerüstet: Schutz {shownProtection * 100:0.0} %, langsamer {load * 100:0.0} %, wärmt um {warmth:0.0} °C");
        if (ArmorRules.Parts(client.Armor, client.Builds).Length != all.Length) Fail("Angezogen fehlen Teile");
        if (MathF.Abs(shownProtection - protection) > 0.001f) Fail($"Schutz {shownProtection} statt {protection}");
        if (MathF.Abs(load - 0.42f) > 0.001f) Fail($"Langsamer {load} statt 0,42");
        if (MathF.Abs(warmth - 10.5f) > 0.01f) Fail($"Wärme {warmth} statt 10,5"); // seit Räume und Kleidung in Grad rechnen, dreimal so viel
        foreach (var line in new[] { $"Schutz {shownProtection * 100:0} %", $"wärmt um {warmth:0.#} °C" })
            if (!window.ArmorTextForProbe.Contains(line)) Fail($"Unter der Figur fehlt „{line}“: {window.ArmorTextForProbe}");
        // was die Rüstung kostet, steht in den Körperwerten daneben
        string walk = $"Lauftempo {Selfcraft.Core.Client.CharacterSheet.Percent(Selfcraft.Core.Client.CharacterSheet.WalkFactor(ArmorRules.BurdenOf(client.Armor, client.Builds)))}";
        await Until(() => window.SheetTextForProbe.Contains(walk), 2, $"Körperwerte mit „{walk}“");
        if (window.Figure is null) Fail("Charakterfenster: die Figur fehlt");
        await Seconds(0.8);
        Shot("staender_7_inventar_figur");

        window.ProbeMouse = window.SlotCenterForProbe(ItemIds.BodyArmor);
        await Until(() => window.TooltipForProbe.StartsWith(Lang.Say("Körperrüstung (Eisen)")), 3, "Text zur Körperrüstung");
        foreach (var word in new[] { "Brustplatte aus Eisen", "Wams aus Leinen", "Schutz", "langsamer", "wärmt um" })
            if (!window.TooltipForProbe.Contains(Lang.Say(word), StringComparison.OrdinalIgnoreCase)) Fail($"Text eines Stücks ohne „{word}“: {window.TooltipForProbe}");
        await Seconds(0.5);
        Shot("staender_8_text_stueck");
        window.ProbeMouse = null;
        s.SetInventoryOpen(false);

        // ein Treffer nutzt ein Teil ab; die Teile des Stücks kommen neu vom Server
        server.AttackPlayerForTest("Probe", 2, home + new Vec3d(0, 0, -1));
        await Until(() => ArmorRules.Parts(client.Armor, client.Builds).Any(p => p.Data > 0), 3, "ein Treffer nutzt ein Teil ab");
        client.SendChat("/heilen");

        // ---------------- die Figur von vorn und hinten ----------------
        ushort[] worn = [.. client.Armor.Select(a => a.IsEmpty ? (ushort)0 : a.Id)];
        var at = new Vec3d(feet.X + 3.0, feet.Y, feet.Z - 1.5);
        await FigureShots(s, at, 2.4, 0.95, ("staender_9_figur_vorn", MathF.PI), ("staender_10_figur_hinten", 0f));

        // ---------------- ein Mitspieler sieht es und trägt es ----------------
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            var seen = new Dictionary<int, ClientEvent.PlayerWorn>();
            void PollBernd() => bernd.Poll(e => { if (e is ClientEvent.PlayerWorn w) seen[w.Id] = w; });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                await Until(() => seen.TryGetValue(client.PlayerId, out var w)
                                  && w.Builds.SequenceEqual(client.Armor.Take(ArmorRules.ArmorSlots).Select(a => a.Extra))
                                  && w.Builds.All(h => bernd.Builds.Get(h) is not null), 5, "Bernd sieht Probes Rüstung samt Teilen");

                var from = bernd.StartPosition;
                int steps = 10 + (int)Math.Sqrt((at.X - from.X) * (at.X - from.X) + (at.Z - from.Z) * (at.Z - from.Z));
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (at - from) * (k / (double)steps), MathF.PI, 0);
                    await Seconds(0.05);
                }
                server.ClearInventoryForTest("Bernd"); // er kommt mit allem wieder, was er in früheren Schritten trug
                await Until(() => zones.All(z => bernd.Armor[(int)z].IsEmpty), 4, "Bernd ist ohne Rüstung");
                foreach (var zone in zones) server.SetSlotForTest("Bernd", (int)zone, client.Armor[(int)zone]);
                await Until(() => zones.All(z => bernd.Inventory[(int)z].Id == worn[(int)z]), 4, "Bernd hat die Stücke");
                foreach (var zone in zones) bernd.ClickSlot(SlotArea.Inventory, (int)zone, 2);
                await Until(() => s.Others.WornShown(bernd.PlayerId).Take(ArmorRules.ArmorSlots).SequenceEqual(worn.Take(ArmorRules.ArmorSlots)), 5,
                    "Bernd trägt die Rüstung");
                await Seconds(1);
                Shot("staender_11_mitspieler");
                server.ClearInventoryForTest("Bernd");
                await Seconds(0.3);
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");

        // ---------------- die Körperrüstung wieder zerlegen ----------------
        s.SetInventoryOpen(true);
        client.ClickSlot(SlotArea.Armor, (int)ArmorPiece.Chest, 2);
        await Until(() => client.Armor[(int)ArmorPiece.Chest].IsEmpty && InventorySlotOf(ItemIds.BodyArmor) >= 0, 3, "Körperrüstung ausgezogen");
        var before = client.Builds.Get(Find(ItemIds.BodyArmor).Extra) ?? [];
        await OpenStand();
        await Pick(ItemIds.BodyArmor);
        Mark(ArmorParts.WholeSlot, "Fits");
        window.ProbeMouse = window.ContainerSlotCenterForProbe(ArmorParts.WholeSlot) + new Vector2(10, 6);
        await Seconds(0.8);
        Shot("staender_12_zerlegen");
        window.ProbeMouse = null;
        client.ClickSlot(SlotArea.Container, ArmorParts.WholeSlot, 0);
        await Until(() => ArmorParts.PartsOfZone(Shown(), ArmorPiece.Chest).Length == before.Length && Find(ItemIds.BodyArmor).IsEmpty, 3,
            "Körperrüstung zerlegt");
        var after = ArmorParts.PartsOfZone(Shown(), ArmorPiece.Chest);
        if (!after.Select(p => (p.Id, p.Data)).Order().SequenceEqual(before.Select(p => (p.Id, p.Data)).Order()))
            Fail("Zerlegen: andere Teile oder Abnutzung als im Stück");
        if (ArmorRules.Parts(client.Armor, client.Builds).Length != all.Length - before.Length) Fail("Nach dem Zerlegen trägt die Figur falsche Teile");
        await Seconds(0.8);
        Shot("staender_13_zerlegt_fenster");
        await ShotOfStand("staender_14_zerlegt_welt");

        server.SetBlocks((post.Offset(0, 1, 0), BlockIds.Air), (post, BlockIds.Air));
        server.ClearInventoryForTest("Probe");
        client.SelectSlot(0);
        s.Player.Body.Position = home;
    }

    // ---------------- Gemeinsames der Schritte am Rüstungsständer ----------------

    /// <summary>Ebener Bretterboden mit einer Steinwand dahinter, heller Tag, leeres Inventar.</summary>
    private async Task ArmorStage(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        var area = new Dictionary<BlockPos, ushort>();
        for (int x = -7; x <= 7; x++)
        for (int z = -7; z <= 5; z++)
        {
            area[feet.Offset(x, -1, z)] = BlockIds.Planks;
            for (int up = 0; up <= 5; up++) area[feet.Offset(x, up, z)] = BlockIds.Air;
        }
        for (int x = -6; x <= 6; x++)
        for (int y = 0; y <= 4; y++)
            area[feet.Offset(x, y, -6)] = BlockIds.Stone;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 12");
        server.RemoveCreaturesNearForTest(home, 40);
        server.SetBlocks([.. area.Select(p => (p.Key, p.Value))]);
        s.Player.Body.Position = home;
        await Seconds(1.5);
    }

    /// <summary>Den Ständer aus dem ersten Feld der Schnellleiste vor sich stellen.</summary>
    private async Task PlaceStand(GameSession s, BlockPos post)
    {
        s.Client.SelectSlot(0);
        await AimAt(s, post.Offset(0, -1, 0), 8, 16, 8);
        await Seconds(0.3);
        await RightClickOnce(sneak: false);
        await Until(() => ArmorStands.Is(s.Client.World.GetBlock(post)) && ArmorStands.Is(s.Client.World.GetBlock(post.Offset(0, 1, 0))), 3,
            "Ständer steht, zwei Blöcke hoch");
    }

    /// <summary>Das Fenster des Ständers mit leerer Hand öffnen (Feld 8 der Schnellleiste).</summary>
    private async Task OpenStandWindow(GameSession s, BlockPos post, Vec3d home)
    {
        s.SetInventoryOpen(false);
        s.Player.Body.Position = home;
        s.Client.SelectSlot(8);
        await Seconds(0.3);
        await AimAt(s, post, 8, 8, 8);
        await RightClickOnce(sneak: false);
        await Until(() => s.Client.Container is { Kind: ContainerKind.ArmorStand } && s.InventoryScreen.IsOpen, 3, "Fenster des Rüstungsständers");
        await Seconds(0.3);
    }

    private static int SlotWith(GameClient client, ushort id) => Array.FindIndex(client.Inventory.Snapshot(), x => !x.IsEmpty && x.Id == id);

    /// <summary>Einen Gegenstand aus dem Inventar an den Mauszeiger nehmen.</summary>
    private async Task PickUp(GameClient client, ushort id)
    {
        int from = SlotWith(client, id);
        if (from < 0) throw new Exception($"{ItemRegistry.Get(id).Name} nicht im Inventar");
        client.ClickSlot(SlotArea.Inventory, from, 0);
        await Until(() => client.Cursor.Id == id, 3, $"{ItemRegistry.Get(id).Name} am Mauszeiger");
    }

    /// <summary>Was am Mauszeiger hängt, ins erste freie Feld legen.</summary>
    private async Task Stow(GameClient client)
    {
        client.ClickSlot(SlotArea.Inventory, Array.FindIndex(client.Inventory.Snapshot(), x => x.IsEmpty), 0);
        await Until(() => client.Cursor.IsEmpty, 3, "zurück ins Inventar");
    }

    private void ExpectMark(InventoryScreen window, int slot, string expected)
    {
        if (window.StandMarkForProbe(slot) is var mark && mark != expected)
            Fail($"Ständer, Feld {slot}: Markierung {mark} statt {expected}");
    }

    private static void LookFrom(GameSession s, Vec3d from, Vec3d to)
    {
        s.Player.Body.Position = from;
        double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
        s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
        s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
    }

    /// <summary>
    /// Eine Figur in der angezogenen Rüstung an diese Stelle stellen, von <paramref name="distance"/> Blöcken aus auf die Höhe
    /// <paramref name="height"/> schauen und sie in den genannten Drehungen fotografieren.
    /// </summary>
    private async Task FigureShots(GameSession s, Vec3d at, double distance, double height, params (string Name, float Turn)[] shots)
    {
        var client = s.Client;
        var figure = new Model(GameSettings.Look) { Position = s.Renderer.ToLocal(at) };
        figure.SetWorn([.. client.Armor.Select(a => a.IsEmpty ? (ushort)0 : a.Id)], ArmorRules.Parts(client.Armor, client.Builds));
        s.AddChild(figure);
        LookFrom(s, at + new Vec3d(0, 0, distance), at + new Vec3d(0, height, 0));
        foreach (var (name, turn) in shots)
        {
            figure.Rotation = new Vector3(0, turn, 0);
            await Seconds(0.8);
            Shot(name);
        }
        figure.QueueFree();
    }
}
