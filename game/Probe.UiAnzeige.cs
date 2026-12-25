using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Anzeige im Spiel und Pausenmenü (Schritt „UiAnzeige“): Leisten, Angeschautes, Chat, Erznotiz, kleine Karte, Schleier, Todesbildschirm, Laden und alle Seiten
/// des Pausenmenüs in zwei Bildgrößen, dazu vor Himmel, Schnee und Nacht. Gemessen wird, wie lange das Öffnen und das Ändern der Balken braucht.
/// </summary>
public partial class Probe
{
    private async Task UiAnzeige(GameSession s)
    {
        var server = s.Server!;
        var window = GetWindow();
        var whole = window.Size;
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter klar");
        s.SetInventoryOpen(false);

        // Schnellleiste mit allem, was darin vorkommt: abgenutzt, heiß, gestapelt, leer
        (string Name, int Count, double Worn)[] row = [("Kupferspitzhacke", 1, 0.15), ("Feuersteinbeil", 1, 0.55), ("Fackel", 24, 0), ("Eichenbretter", 64, 0), ("Fladenbrot", 4, 0), ("", 0, 0), ("Langbogen", 1, 0.9), ("Eisenbarren", 5, 0), ("Leinenverband", 3, 0)];
        for (int i = 0; i < row.Length; i++)
        {
            ushort id = ItemNamed(row[i].Name);
            var stack = id == 0 ? default : new ItemStack(id, row[i].Count);
            if (row[i].Worn > 0 && ItemRegistry.Tool(id)?.Durability is { } lasts) stack = stack with { Data = (int)(lasts * row[i].Worn) };
            if (row[i].Name == "Eisenbarren") stack = Heat.With(stack, 900);
            server.SetSlotForTest("Probe", i, stack);
        }
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.WoodTongs, 1));
        await Seconds(1);
        s.Client.SelectSlot(2);
        await Seconds(0.5);

        // Schnee auf der Wiese links, damit helle Schrift auch vor Weiß geprüft ist
        var feet = s.Player.WorldPosition.ToBlockPos();
        double yaw = s.Player.Body.Yaw;
        var stats = s.Client.Stats!;

        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await Seconds(0.6);
            string end = $"_{size.X}";
            s.Player.Body.Pitch = -0.05;
            await Seconds(0.3);
            s.Hud.ShowItemName("Fackel");
            await Seconds(0.2);
            Shot("a01_leisten" + end);

            // Von hier an steht die Sitzung still: Sie schriebe sonst jedes Bild ihre eigenen Werte in die Anzeige
            s.SetProcess(false);
            await HudStates(s, end, stats);
            await HudVeils(s, end);
            s.SetProcess(true);
            await Seconds(0.3);
            await HudMap(s, end);
            await PausePages(s, end);
        }

        // Text über Himmel, Schnee und Nacht
        window.Size = RuleScreens[0];
        await Seconds(0.5);
        void Talk()
        {
            s.Hud.AddChat(ChatKind.Player, "Birk: Am Fluss liegt Feuerstein, ich nehme den Karren mit.");
            s.Hud.AddChat(ChatKind.System, "Birk ist der Welt beigetreten.");
            s.Hud.AddChat(ChatKind.Reply, "Uhrzeit: 11:00.");
            s.Hud.ShowItemName("Kupferspitzhacke");
        }
        s.Player.Body.Pitch = 0.75;
        Talk();
        await Seconds(0.4);
        Shot("a20_himmel_1280");
        var snow = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int dz = -9; dz <= 9; dz++)
        for (int dx = -9; dx <= 9; dx++) snow.Add((feet.Offset(dx, 0, dz), BlockIds.SnowLayer));
        server.SetBlocks([.. snow]);
        s.Player.Body.Pitch = -0.9;
        await Seconds(1.2);
        Talk();
        await Seconds(0.2);
        Shot("a21_schnee_1280");
        server.SetBlocks([.. snow.Select(b => (b.Item1, BlockIds.Air))]);
        s.Client.SendChat("/zeit 0");
        s.Player.Body.Pitch = -0.05;
        await Seconds(1.5);
        Talk();
        await Seconds(0.3);
        Shot("a22_nacht_1280");
        s.Client.SendChat("/zeit 11");

        window.Size = whole;
        s.Player.Body.Yaw = yaw;
        await Seconds(0.5);
    }

    /// <summary>Werte, die im Spiel nur nacheinander vorkommen: unter Wasser, Heilung, Angeschautes mit einer bis vielen Zeilen, Chat mit und ohne Eingabe, Erznotiz.</summary>
    private async Task HudStates(GameSession s, string end, PlayerStatsMsg stats)
    {
        var hud = s.Hud;
        void Look(string name, string need = "", bool missing = false, string state = "", string item = "Eichenstamm") =>
            hud.SetLookAt(name, BlockMaterials.Icon(ItemNamed(item)), need, missing, state);

        hud.SetVitals(stats with { Health = 6.4f, Satiety = 312, Air = stats.MaxAir * 0.45f, Regen = 3 });
        hud.SetBreakProgress(0.6);
        Look("Reicher Kupferkies in Granit", "Braucht Spitzhacke aus Bronze", true, item: "Kupferkies");
        await Seconds(1.1); // das Zeichen der Heilung ist jetzt am hellsten
        Shot("a02_luft_heilung_werkzeug_fehlt" + end);

        hud.SetVitals(stats with { Health = 0.6f, Satiety = 20, Air = stats.MaxAir, Regen = 0 });
        hud.SetBreakProgress(0);
        Look("Acker (Lehmboden)", state: "Trocken\nGerste, Stufe 3 von 7", item: "Flachsfasern");
        hud.SetLookNutrients(new SoilNutrients(62, 18, 91), 45, 22);
        hud.DebugVisible = true;
        hud.SetDebugText("120 Bilder/s\nPosition (511927,50, 128,00, 512030,50)\nAm Boden ja\nChunks geladen 1800, sichtbar 335, wartend 0\nTageslicht 1,00, Frühling");
        await Seconds(0.2);
        Shot("a03_acker_fast_tot" + end);
        hud.DebugVisible = false;
        hud.SetLookNutrients(null, 0);

        Look("Eiche", item: "Eichenstamm");
        hud.SetVitals(stats with { Health = stats.MaxHealth, Satiety = 1500, Air = stats.MaxAir, Regen = 0 });
        hud.AddChat(ChatKind.System, "Birk ist der Welt beigetreten.");
        hud.AddChat(ChatKind.Player, "Birk: Hallo! Am Fluss liegt Feuerstein, ich bringe gleich einen ganzen Karren davon mit und baue daneben einen Rennofen aus Lehm und Stein.");
        hud.AddChat(ChatKind.Player, "Probe: Gut.");
        hud.AddChat(ChatKind.Reply, "Lauftempo: gewöhnlich.");
        for (int k = 0; k < 5; k++) hud.AddChat(k % 2 == 0 ? ChatKind.Player : ChatKind.System, k % 2 == 0 ? $"Birk: Noch {5 - k} Fuhren." : "Probe ist zu tief gefallen.");
        hud.OpenChat("Bring bitte auch Lehm mit");
        await Seconds(0.3);
        Shot("a04_chat_offen" + end);
        hud.SetVitals(stats with { Air = stats.MaxAir * 0.8f });
        await Seconds(0.2);
        Shot("a05_chat_unter_wasser" + end);
        hud.CloseChat();
        hud.SetVitals(stats);

        // Der Zettel zum Geologenhammer: eine Probe, dann ein Ergebnis mit allen Erzen
        var at = s.Player.WorldPosition;
        s.OreNote.Show(new HammerStateMsg([at.ToBlockPos()], false, []));
        s.OreNote.Step(1, true, at);
        await Seconds(0.1);
        Shot("a06_erznotiz_eine_probe" + end);
        s.OreNote.Show(new HammerStateMsg([.. Enumerable.Repeat(at.ToBlockPos(), Prospecting.HammerSamples)], false, [5, 1, 3, 2, 4, 1, 2, 1]));
        s.OreNote.Step(1, true, at);
        await Seconds(0.1);
        Shot("a07_erznotiz_ergebnis" + end);
        s.OreNote.Show(new HammerStateMsg([], false, []));
        for (int k = 0; k < 3; k++) s.OreNote.Step(1, false, at);

        // Ein Balken, der sich jedes Bild ändert: Gemalt wird dabei nichts
        var before = PaintedBox.Work;
        var (mean, most) = await Frames(120, k => hud.SetVitals(stats with { Health = stats.MaxHealth * (1 - k / 120f), Satiety = 1500 * k / 120f }));
        Note($"  Balken{end}: 120 Bilder mit neuem Stand, im Mittel {mean:0.0} ms, längstes {most:0.0} ms, dabei {PaintedBox.Work.Painted - before.Painted} Flächen gemalt");
        if (PaintedBox.Work.Painted != before.Painted) Fail("Die Balken malen bei jeder Änderung neu");
        hud.SetVitals(stats);
    }

    private async Task HudVeils(GameSession s, string end)
    {
        var hud = s.Hud;
        hud.SetLookAt(null);
        hud.FlashHurt(6);
        await Frame();
        await Frame();
        Shot("a08_schmerz" + end);
        await Seconds(0.5);
        hud.SetSleeping(true, "Du schläfst … 22:14 Uhr");
        await Seconds(1.9);
        Shot("a09_schlaf" + end);
        hud.SetSleeping(false);
        await Seconds(0.8);

        hud.ShowDeath("Probe wurde von einem Wolf gerissen.", -1, DeathPenalty.DropAll);
        await Seconds(0.3);
        Shot("a10_tod" + end);
        hud.ShowDeath("Probe ist zu tief gefallen.", 1, DeathPenalty.KeepHotbar);
        await Seconds(0.3);
        Shot("a11_tod_noch_ein_leben" + end);
        hud.ShowDeath("Probe ist an einer Rauchvergiftung im eigenen Räucherhaus gestorben.", 0, DeathPenalty.KeepAll);
        hud.OpenChat("/leben Probe 3");
        await Seconds(0.3);
        Shot("a12_tod_letztes_leben_chat" + end);
        hud.CloseChat();
        hud.HideDeath();

        var before = PaintedBox.Work;
        hud.SetLoading(true);
        await Seconds(0.2);
        Note($"  Laden{end}: {PaintedBox.Work.Painted - before.Painted} Flächen in {PaintedBox.Work.Milliseconds - before.Milliseconds:0.0} ms gemalt");
        Shot("a13_laden" + end);
        hud.SetLoading(false);
        await Seconds(0.2);
    }

    private async Task HudMap(GameSession s, string end)
    {
        GameSettings.MiniMapShown = true;
        await Seconds(1);
        Shot("a14_kleine_karte" + end);
        s.MiniMap.ComeForward();
        await Seconds(0.3);
        Shot("a15_kleine_karte_verstellen" + end);
        GameSettings.MiniMapShown = false;
        await Seconds(0.2);
    }

    private async Task PausePages(GameSession s, string end)
    {
        var pause = s.Pause;
        async Task Open(string what, Action open, Action close)
        {
            for (int round = 1; round <= 2; round++)
            {
                var before = PaintedBox.Work;
                var (_, most) = await Frames(6, k => { if (k == 0) open(); });
                Note($"  {what}{end}, {round}. Öffnen: längstes Bild {most:0.0} ms, {PaintedBox.Work.Painted - before.Painted} Flächen in {PaintedBox.Work.Milliseconds - before.Milliseconds:0.0} ms gemalt");
                close();
                await Seconds(0.1);
            }
        }
        await Open("Pause", () => s.SetPaused(true), () => s.SetPaused(false));
        s.SetPaused(true);
        MapMouse(new Vector2(3, 3));
        await Seconds(0.3);
        Shot("b01_pause" + end);
        var buttons = pause.FindChildren("*", nameof(Button), true, false).OfType<Button>().Where(b => b.IsVisibleInTree()).ToArray();
        var work = PaintedBox.Work;
        var (mean, longest) = await Frames(buttons.Length * 8, k => { if (k % 4 == 0) MapMouse(buttons[k / 4 % buttons.Length].GetGlobalRect().GetCenter()); });
        Note($"  Pause{end}, Überfahren: im Mittel {mean:0.0} ms, längstes Bild {longest:0.0} ms, {PaintedBox.Work.Painted - work.Painted} Flächen in {PaintedBox.Work.Milliseconds - work.Milliseconds:0.0} ms gemalt");
        MapMouse(buttons[1].GetGlobalRect().GetCenter());
        pause.MarkAlreadyOpen("Offen: 192.168.178.21:42420 oder 10.147.20.3:42420");
        await Seconds(0.3);
        Shot("b02_pause_offen" + end);
        InView(pause.FindChildren("*", nameof(PanelContainer), true, false).OfType<PanelContainer>().First(p => p.IsVisibleInTree()), "Pausenmenü" + end);
        pause.MarkAlreadyOpen("");

        await Open("Seite Karte", pause.ShowMapPage, () => pause.Back());
        int mini = GameSettings.MiniMapSize;
        GameSettings.MiniMapShown = true;
        GameSettings.MiniMapSize = MapRules.MaxMiniSize;
        pause.ShowMapPage();
        await Seconds(0.8);
        Shot("b03_karte" + end);
        var page = pause.FindChildren("*", nameof(PanelContainer), true, false).OfType<PanelContainer>().First(p => p.IsVisibleInTree());
        if (page.GetGlobalRect().Grow(12).Intersects(s.MiniMap.Place)) Fail($"Seite „Karte“{end}: Die kleine Karte {s.MiniMap.Place} liegt auf dem Rahmen {page.GetGlobalRect()}");
        GameSettings.MiniMapSize = mini;
        GameSettings.MiniMapShown = false;
        pause.Back();
        var allowed = pause.MapAllowed;
        pause.MapAllowed = () => false;
        pause.ShowMapPage();
        await Seconds(0.3);
        Shot("b04_karte_verboten" + end);
        pause.Back();
        pause.MapAllowed = allowed;

        await Open("Seite Welt", pause.ShowWorldPage, () => pause.Back());
        var rules = pause.Rules;
        var shown = WorldPresets.All[2].Create();
        shown.AllowMap = false;
        shown.DaysPerMonth = 12;
        pause.Rules = () => shown;
        pause.ShowWorldPage();
        foreach (var group in new[] { RuleGroup.Player, RuleGroup.Map, RuleGroup.Land })
        {
            pause.RuleList.ShowGroup(group);
            await Seconds(0.2);
            var line = pause.RuleList.Rows.Where(r => r.Rule.Group == group).Skip(1).First();
            MapMouse(line.GetGlobalRect().Position + new Vector2(200, 20));
            if (group == RuleGroup.Player) pause.RuleList.Rows.First(r => r.IsVisibleInTree() && r.Usable).GrabFocus();
            await Seconds(0.2);
            Shot($"b05_welt_{group}{end}");
            InView(pause.WorldPage, $"Seite „Welt“{end}");
        }
        pause.Rules = rules;
        pause.Back();
        s.SetPaused(false);
        await Seconds(0.2);
    }

    /// <summary>So viele Bilder lang etwas tun; im Mittel und längstens so viele Millisekunden je Bild.</summary>
    private async Task<(double Mean, double Longest)> Frames(int count, Action<int> each)
    {
        double total = 0, longest = 0;
        for (int k = 0; k < count; k++)
        {
            long start = Stopwatch.GetTimestamp();
            each(k);
            await Frame();
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            (total, longest) = (total + ms, Math.Max(longest, ms));
        }
        return (total / count, longest);
    }
}
