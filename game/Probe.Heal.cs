using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Book = Selfcraft.Core.Help.Lexicon;

namespace Selfcraft.Game;

/// <summary>
/// Heilmittel: alle Gegenstände mit Wirkung (<see cref="ItemDef.Heal"/>) liegen im Inventar (<c>heilmittel_inventar</c>), der Hovertext jedes einzelnen muss
/// sagen, was es heilt, der des Leinenverbands wird fotografiert (<c>heilmittel_hover_leinenverband</c>); H mit der Maus darauf schlägt den Artikel
/// „Heilmittel und Verarzten“ auf (<c>heilmittel_lexikon_artikel</c>, <c>_2</c>, <c>_3</c> beim Blättern, dazu die Seite des Verbands). Dann wird der Spieler
/// verletzt und wendet zwei Leinenverbände an (Pause beachten): das Leben muss steigen, die Heilung über Zeit ankommen, der Verband verbraucht sein und das
/// Zeichen an der Lebensleiste erscheinen und am Ende wieder verschwinden (<c>heilmittel_hud_vorher</c>, <c>_waehrend</c>, <c>_nachher</c>); bei vollem Leben darf
/// nichts zu sehen sein. Zuletzt zeigt die Hand die Anwendung: je Art (Kauen mit Schafgarbe, Trinken, Verband, Salbe, Umschlag) bei 0,2, 0,5 und 0,8 der Bewegung
/// (<c>heilmittel_hand_&lt;Schlüssel&gt;_20</c>, <c>_50</c>, <c>_80</c>, bei Verband, Salbe und Umschlag mit dem linken Unterarm), dazu bei diesen dreien mit
/// <c>TreatTarget = 1</c> die Hand nach vorn zu einem anderen Spieler (<c>_anderer</c>); die übrigen Heilmittel einmal bei 0,5. Der Verbandskasten hat seine eigene
/// Haltung (<see cref="UseStyle.Kit"/>): links am Griff vor der Brust, rechts am Deckel, bei 0,2, 0,5 und 0,8 und bei einem anderen Spieler
/// (<c>heilmittel_hand_first_aid_kit_20</c> …, <c>_anderer</c>); das rote Kreuz muss frei bleiben. Danach liegen alle Heilmittel (und der Teetopf) als echte
/// Formen am Boden vor der Kamera (<c>heilmittel_boden</c>, kurz danach <c>heilmittel_boden_2</c> von einer anderen Drehung der Gegenstände). Danach wird aufgeräumt.
/// </summary>
public partial class Probe
{
    private async Task HealingLook(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var book = s.LexiconScreen;
        var window = s.InventoryScreen;
        var heals = ItemRegistry.All.Where(d => d.Heal is not null).ToList();
        if (heals.Count == 0)
        {
            Note("Heilmittel: keine Gegenstände mit Wirkung, nichts zu fotografieren");
            return;
        }

        void Press(Key key)
        {
            foreach (bool down in new[] { true, false })
                Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down });
        }

        // heller Tag, Leben voll, nichts in den Händen, Blick geradeaus
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Player.OffShown == 0, 3, "Nebenhand leer");
        client.SendChat("/heilen");
        client.SendChat("/wetter klar");
        client.SendChat("/zeit 12");
        s.Player.Body.Pitch = -0.2;
        await Until(() => client.Stats is { } st && st.Health >= st.MaxHealth - 0.01f && st.Regen < 0.05f, 5, "Leben voll");

        // ---------- alle Heilmittel im Inventar, Hovertexte ----------
        var room = Room(s);
        int placed = Math.Min(heals.Count, room.Length);
        for (int i = 0; i < placed; i++) server.SetSlotForTest("Probe", room[i], new ItemStack(heals[i].Id, Math.Min(heals[i].MaxStack, 4)));
        await Until(() => Enumerable.Range(0, placed).All(i => client.Inventory[room[i]].Id == heals[i].Id), 5, "alle Heilmittel im Inventar");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        Shot("heilmittel_inventar");
        if (placed < heals.Count) Note($"Heilmittel: {heals.Count - placed} passen nicht ins Inventar und fehlen auf dem Bild");

        foreach (var d in heals.Take(placed))
        {
            var at = window.SlotCenterForProbe(d.Id);
            if (at is null)
            {
                Fail($"Heilmittel {d.Name}: in keinem Feld des Inventars zu sehen");
                continue;
            }
            window.ProbeMouse = at;
            await Until(() => window.TooltipForProbe.StartsWith(d.Name + " (", StringComparison.Ordinal), 3, $"Hovertext zu {d.Name}");
            string tip = window.TooltipForProbe;
            if (!tip.Contains("heilt")) Fail($"Hovertext {d.Name} sagt nicht, was es heilt: {tip}");
            if (!window.GetViewport().GetVisibleRect().Grow(1).Encloses(window.TooltipRectForProbe)) Fail($"Hovertext {d.Name} ragt aus dem Bild: {window.TooltipRectForProbe}");
            if (d.Id == ItemIds.LinenBandage)
            {
                await Seconds(0.3);
                Shot("heilmittel_hover_leinenverband");
            }
        }

        // ---------- H mit der Maus auf einem Heilmittel: der Artikel ----------
        window.ProbeMouse = window.SlotCenterForProbe(ItemIds.LinenBandage);
        await Until(() => window.HoveredItem == ItemIds.LinenBandage, 3, "Maus über dem Leinenverband");
        Press(Key.H);
        await Until(() => book.IsOpen, 3, "Lexikon mit H auf dem Leinenverband");
        await Seconds(0.5);
        if (book.PageId != "guide:heilen") Fail($"Lexikon: H auf dem Leinenverband führt zu {book.PageId ?? "keiner Seite"} statt zu guide:heilen");
        if (book.PartsShown < 1 || book.EntriesShown == 0) Fail($"Lexikon, Heilmittel: leer ({book.PartsShown} Bausteine, {book.EntriesShown} Einträge)");
        if (book.Overflow() is { } problem) Fail($"Lexikon, Heilmittel: {problem}");
        Shot("heilmittel_lexikon_artikel");
        for (int k = 2; k <= 3; k++)
        {
            book.ScrollForProbe(620);
            await Seconds(0.3);
            Shot($"heilmittel_lexikon_artikel_{k}");
        }
        book.ShowPage(Book.ItemPageId(ItemIds.LinenBandage));
        await Seconds(0.4);
        if (book.Overflow() is { } problem2) Fail($"Lexikon, Seite des Leinenverbands: {problem2}");
        Shot("heilmittel_lexikon_leinenverband");
        Press(Key.Escape);
        await Until(() => !book.IsOpen, 3, "Lexikon mit Esc schließen");
        window.ProbeMouse = null;
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        // ---------- Verarzten: Leben, Heilung über Zeit, Verband verbraucht, Zeichen an der Leiste ----------
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.LinenBandage, 3));
        // erst warten, bis das Inventar vom Server da ist: es trägt auch das gewählte Fach des Servers (von den Schritten davor, etwa 2) und überschriebe die eigene Wahl
        await Until(() => client.Inventory[0].Id == ItemIds.LinenBandage && client.Inventory.CountOf(ItemIds.LinenBandage) == 3, 3, "Leinenverband im Fach");
        client.SelectSlot(0);
        for (double waited = 0; waited < 3 && !(s.Player.HeldShown == ItemIds.LinenBandage && client.Inventory.CountOf(ItemIds.LinenBandage) == 3); waited += 0.1) await Seconds(0.1);
        if (s.Player.HeldShown != ItemIds.LinenBandage || client.Inventory.CountOf(ItemIds.LinenBandage) != 3)
            Fail($"Leinenverband in der Hand: nach 3 s nicht erfüllt (gehalten {s.Player.HeldShown}, im Inventar {client.Inventory.CountOf(ItemIds.LinenBandage)}, Fach {client.Inventory.Selected}, " +
                 $"Fach 0 = {client.Inventory[0].Id}×{client.Inventory[0].Count})");
        await Seconds(0.5);
        if (s.Hud.HealingShown) Fail("Heilmittel: das Zeichen an der Lebensleiste steht bei vollem Leben");
        client.Eat();
        await Seconds(0.4);
        if (client.Inventory.CountOf(ItemIds.LinenBandage) != 3) Fail("Heilmittel: bei vollem Leben wurde der Verband verbraucht");
        if (s.Hud.HealingShown) Fail("Heilmittel: das Zeichen an der Lebensleiste steht, obwohl nichts angewendet wurde");

        server.SetHealthForTest("Probe", 5);
        await Until(() => client.Stats is { Health: < 5.6f, Regen: < 0.05f }, 3, "verletzt, nichts steht aus");
        float before = client.Stats!.Health;
        await Seconds(0.4);
        if (s.Hud.HealingShown) Fail("Heilmittel: das Zeichen steht vor der Anwendung");
        Shot("heilmittel_hud_vorher");

        client.Eat();
        await Until(() => client.Inventory.CountOf(ItemIds.LinenBandage) == 2, 3, "ein Verband verbraucht");
        await Until(() => client.Stats is { Regen: > 0.5f } st && st.Health >= before + 2.9f, 3, "drei Leben sofort, Rest steht aus");
        float pool = client.Stats!.Regen;
        await Until(() => s.Hud.HealingShown, 3, "Zeichen an der Lebensleiste");
        var sign = s.Hud.HealingSignRect;
        if (sign.Size.X < 4 || sign.Size.Y < 4 || !GetViewport().GetVisibleRect().Grow(1).Encloses(sign)) Fail($"Heilmittel: das Zeichen liegt nicht im Bild: {sign}");
        await Seconds(0.9);
        Shot("heilmittel_hud_waehrend");

        await Seconds(0.2); // die Pause zwischen zwei Anwendungen (0,8 s) ist um
        client.Eat();
        await Until(() => client.Inventory.CountOf(ItemIds.LinenBandage) == 1, 3, "zweiter Verband verbraucht");
        await Until(() => client.Stats is { } st2 && st2.Regen > pool - 0.3f && st2.Regen > 2.5f, 3, "zweite Anwendung häuft sich");
        await Seconds(1.4);
        Shot("heilmittel_hud_waehrend_zwei");

        await Until(() => client.Stats is { Regen: < 0.05f }, 20, "Heilung zu Ende");
        await Seconds(0.4);
        if (s.Hud.HealingShown) Fail("Heilmittel: das Zeichen steht, obwohl die Heilung zu Ende ist");
        var after = client.Stats!;
        float expect = Math.Min(after.MaxHealth, before + 3 + 3 + 4) - 1;
        if (after.Health < expect) Fail($"Heilmittel: nach zwei Verbänden Leben {after.Health:0.0}, erwartet mindestens {expect:0.0}");
        Shot("heilmittel_hud_nachher");
        Note($"Heilmittel: Leben {before:0.0} → {after.Health:0.0} mit zwei Leinenverbänden, Rest nach der ersten Anwendung {pool:0.0}");

        // ---------- die Hand: je Art der Anwendung an mehreren Stellen der Bewegung, bei Verband, Salbe und Umschlag auch bei einem anderen Spieler ----------
        // Gefordert (Bild 1600 × 900): der Gegenstand ganz im Bild, etwa zwischen 45 und 80 % der Höhe, höchstens ein Fünftel breit; Trinken in der Bildmitte
        // unten, Verband mit Hand und Unterarm, Umschlag auf dem Arm, bei einem anderen Spieler die Hand nach vorn auf Brusthöhe ohne eigenen Unterarm.
        server.ClearInventoryForTest("Probe");
        var picks = new List<(ItemDef Def, UseStyle Style, bool Forced, bool Main)>();
        foreach (var style in Enum.GetValues<UseStyle>())
        {
            if (heals.FirstOrDefault(h => UseMotion.HandStyleOf(h) == style) is { } d0) picks.Add((d0, style, false, true));
            // gekaut wird von den Heilmitteln der Welt keines: die Bewegung wird mit Schafgarbe in der Hand erzwungen
            else if (style == UseStyle.Eat && ItemRegistry.Exists(ItemIds.HerbYarrow)) picks.Add((ItemRegistry.Get(ItemIds.HerbYarrow), style, true, true));
        }
        // alle übrigen Heilmittel einmal in der Mitte der Bewegung, damit man auch ihr Bild in der Hand sieht
        foreach (var d1 in heals)
            if (picks.All(x => x.Def.Id != d1.Id)) picks.Add((d1, UseMotion.HandStyleOf(d1), false, false));

        var player = s.Player;
        foreach (var (d, style, forced, main) in picks)
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(d.Id, 1));
            await Until(() => client.Inventory[0].Id == d.Id, 3, $"{d.Name} im Fach");
            client.SelectSlot(0);
            await Until(() => player.HeldShown == d.Id, 3, $"{d.Name} in der Hand");
            await Seconds(0.6);
            bool forearm = UseMotion.ShowsForearm(style) || style == UseStyle.Kit; // beim Kasten ist es der linke Arm am Griff
            player.UseStyleForTest = forced ? style : null;
            foreach (float progress in main ? new[] { 0.2f, 0.5f, 0.8f } : new[] { 0.5f })
            {
                player.UseAtForTest = progress;
                await Until(() => player.UseShown > 0.95f && player.UseOtherShown < 0.02f, 3, $"Hand mit {d.Name} in der Haltung des Anwendens");
                await Seconds(0.25);
                if (player.ForearmShown != forearm) Fail($"Heilmittel {d.Name} ({style}): linker {(style == UseStyle.Kit ? "Arm am Griff" : "Unterarm")} {(forearm ? "fehlt" : "steht im Bild")}");
                Shot($"heilmittel_hand_{d.Key}_{(int)Math.Round(progress * 100)}");
            }
            // bei einem anderen Spieler (Zielen auf andere): Hand nach vorn, kein eigener Unterarm
            if (main && style is UseStyle.Wrap or UseStyle.Smear or UseStyle.Press or UseStyle.Kit)
            {
                // der Kasten wird dann zur Seite gehalten (linker Arm bleibt im Bild), alles andere ohne eigenen Unterarm
                bool armStays = style == UseStyle.Kit;
                player.TreatTarget = 1;
                player.UseOnOtherForTest = true;
                player.UseAtForTest = 0.5f;
                await Until(() => player.UseShown > 0.95f && player.UseOtherShown > 0.95f && player.ForearmShown == armStays, 3, $"Hand mit {d.Name} bei einem anderen Spieler");
                await Seconds(0.25);
                if (player.ForearmShown != armStays) Fail($"Heilmittel {d.Name} ({style}): bei einem anderen Spieler {(armStays ? "fehlt der Arm am Kasten" : "steht der eigene Unterarm im Bild")}");
                Shot($"heilmittel_hand_{d.Key}_anderer");
                player.TreatTarget = -1;
                player.UseOnOtherForTest = null;
            }
            player.UseAtForTest = null;
            player.UseStyleForTest = null;
            await Until(() => player.UseShown < 0.02f && !player.ForearmShown, 3, $"Hand nach {d.Name} wieder in Ruhe");
        }

        // ---------- alle Heilmittel als echte Formen am Boden ----------
        // Gefordert: jedes als kleine Form aus seinem Stoff zu erkennen (Leinenrolle mit losem Ende, Honig, Wachsring, Päckchen, Blechkasten mit rotem Kreuz,
        // Becher mit Spiegel, Tonschale, Bündel mit Dolde und Ähre), keines als ausgestanztes Bild; nichts schwebt, nichts steckt im Boden.
        var homeAt = s.Player.Body.Position;
        double homeYaw = s.Player.Body.Yaw;
        var feet = homeAt.ToBlockPos();
        var clear = new List<(BlockPos, ushort)>();
        for (int a = -6; a <= 1; a++)
        for (int sd = -4; sd <= 4; sd++)
        {
            clear.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) clear.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        await Seconds(0.3);
        var lying = Models.HealingFormIds.Where(ItemRegistry.Exists).ToList();
        var spots = new List<(ushort Id, Vec3d At)>();
        for (int i = 0; i < lying.Count; i++)
        {
            int row = i < 7 ? 0 : 1, col = row == 0 ? i : i - 7;
            // zwei Reihen hintereinander, die hintere um eine halbe Teilung versetzt; so überdeckt keiner den anderen
            var at = new Vec3d(feet.X - 2.2 - row * 0.8, feet.Y + 0.2, feet.Z + 0.5 - 1.8 + col * 0.6 + row * 0.3);
            spots.Add((lying[i], at));
            server.DropItemForTest(at, new ItemStack(lying[i], 1));
        }
        await Until(() => lying.All(id => client.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == id)), 3, "Heilmittel liegen am Boden");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X)
        s.Player.Body.Pitch = -0.6;
        await Seconds(1.4);
        Shot("heilmittel_boden");
        await Seconds(1.3);
        Shot("heilmittel_boden_2");
        Note($"Heilmittel am Boden: {string.Join(", ", lying.Select(id => $"{ItemRegistry.Get(id).Name} {Models.LookOf(id)}"))}");

        // einsammeln, damit nichts später im Weg liegt oder ins Inventar der nächsten Schritte gerät
        foreach (var (_, at) in spots)
        {
            s.Player.Body.Position = new Vec3d(at.X, feet.Y, at.Z);
            await Seconds(0.15);
        }
        for (double waited = 0; waited < 3 && lying.Any(id => client.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == id)); waited += 0.2) await Seconds(0.2);
        s.Player.Body.Position = homeAt;
        s.Player.Body.Yaw = homeYaw;

        // ---------- aufräumen ----------
        server.ClearInventoryForTest("Probe");
        client.SendChat("/heilen");
        s.Player.Body.Pitch = 0;
        await Seconds(0.4);
        Note($"Heilmittel: {heals.Count} Gegenstände im Inventar, Hovertexte, Artikel, Verarzten, Zeichen und Hand geprüft");
    }
}
