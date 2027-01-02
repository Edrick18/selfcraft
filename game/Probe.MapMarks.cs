using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Maps;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Marker und Erzproben: Taste N an Erz, Truhe und freiem Feld, kleine Karte mit angehefteten Markern am Rand, große Karte mit Fenster und
/// Liste, dazu die Erzproben auf beiden Karten, mit allen Erzen und mit einem. Alles über Tasten und Mausklicks wie im Spiel.
/// </summary>
public partial class Probe
{
    private async Task MapMarks(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        foreach (var old in s.Client.Marks.ToArray()) { s.Client.RemoveMark(old); await Seconds(0.3); }
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -9; x <= 9; x++)
        for (int z = -9; z <= 5; z++)
        {
            b[feet.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 6; y++) b[feet.Offset(x, y, z)] = z <= -5 && y <= 4 && x is >= -7 and <= 1 ? BlockIds.Granite : BlockIds.Air;
        }
        foreach (var (x, y) in ((int, int)[])[(-2, 1), (-3, 1), (-3, 2), (-2, 2), (-4, 1)]) b[feet.Offset(x, y, -5)] = Ores.Block(0, OreGrade.Rich);
        b[feet.Offset(3, 0, -4)] = BlockIds.Chest;
        for (int i = 0; i < Finds.Length; i++) b[FindSpot(feet, i)] = Finds[i].Block;
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(3, 0, -4)) == BlockIds.Chest, 10, "die Wand steht");

        await MarksByKey(s, feet);
        await MarksOnMiniMap(s, feet);
        await MarksOnBigMap(s, feet);
        await SamplesOnMap(s, feet);
        server.ClearInventoryForTest("Probe");
    }

    /// <summary>Was in einer Reihe auf der Wiese steht und mit der Taste N seinen eigenen Marker bekommt.</summary>
    private static (ushort Block, string Name, MarkIcon Icon)[] Finds =>
    [
        (BlockIds.Mushroom0, Mushrooms.All[0].Name, MarkIcon.Mushroom), (BlockIds.Mushroom0 + 1, Mushrooms.All[1].Name, MarkIcon.Mushroom), // in jeder Welt ein anderer
        (HealingHerbs.LavenderBlock, "Lavendel", MarkIcon.Flower),
        (BlockIds.BerryBushRipe, "Beerenstrauch", MarkIcon.Berry), (BlockIds.Reed, "Schilf", MarkIcon.Reed), (BlockIds.WildHive, "Wilder Bienenstock", MarkIcon.Hive),
        (BlockIds.RedClay, "Roter Ton", MarkIcon.Ground),
    ];

    private static BlockPos FindSpot(BlockPos feet, int i) => feet.Offset(-8 + 2 * i, Finds[i].Block == BlockIds.RedClay ? -1 : 0, 4);

    private static MapMark? MarkNamed(GameSession s, string name) => s.Client.Marks.FirstOrDefault(m => m.Name == name);

    private async Task MarksByKey(GameSession s, BlockPos feet)
    {
        LookFrom(s, Spot(feet, -1.5, 0, -2.2), Spot(feet, -2, 1.5, -4.5));
        await Seconds(0.5);
        int clicks = s.Audio.PlayedCount(Sound.MarkSet);
        await Tap(Key.N);
        await Until(() => MarkNamed(s, "Kupferkies") is { Icon: MarkIcon.Ore }, 3, "N am Erz");
        await Until(() => s.Audio.PlayedCount(Sound.MarkSet) > clicks, 2, "der Marker ist zu hören");
        Shot("marker_1_taste_n_erz"); // auf dem Bildschirm darf nichts dazugekommen sein
        int count = s.Client.Marks.Count;
        await Tap(Key.N);
        await Seconds(0.6);
        if (s.Client.Marks.Count != count) Fail("ein zweites N am selben Erz legt noch einen Marker an");
        LookFrom(s, Spot(feet, 2.4, 0, -1.8), Spot(feet, 3, 0.4, -4));
        await Seconds(0.4);
        await Tap(Key.N);
        await Until(() => s.Client.Marks.Any(m => m.Icon == MarkIcon.Chest), 3, "N an der Truhe");
        LookFrom(s, Spot(feet, 6, 0, 2), Spot(feet, 8, 9, 9));
        await Seconds(0.4);
        await Tap(Key.N);
        await Until(() => MarkNamed(s, "Marker 1") is { Icon: MarkIcon.Pin }, 3, "N in den Himmel: der eigene Ort");
        for (int i = 0; i < Finds.Length; i++)
        {
            int dx = -8 + 2 * i;
            LookFrom(s, Spot(feet, dx, 0, 2), Spot(feet, dx, Finds[i].Block == BlockIds.RedClay ? -0.05 : 0.2, 4));
            await Seconds(0.4);
            await Tap(Key.N);
            await Until(() => MarkNamed(s, Finds[i].Name) is { } m && m.Icon == Finds[i].Icon, 3, $"N an „{Finds[i].Name}“");
        }
        LookFrom(s, Spot(feet, -3, 0, -1), Spot(feet, -3, 0.2, 4));
        await Seconds(0.4);
        Shot("marker_0_funde");
        Note("Taste N: " + string.Join(", ", s.Client.Marks.Select(m => $"{m.Name} ({m.Icon})")));
    }

    private async Task Mark(GameSession s, BlockPos feet, int dx, int dz, string name, MarkIcon icon, bool pinned = false, int color = -1)
    {
        s.Client.AddMark(feet.X + dx, feet.Y, feet.Z + dz, name, color < 0 ? MarkRules.ColorOf(icon) : MarkRules.Colors[color].Rgb, icon, pinned);
        await Until(() => MarkNamed(s, name) is not null, 3, $"Marker „{name}“");
        await Seconds(0.2);
    }

    private async Task MarksOnMiniMap(GameSession s, BlockPos feet)
    {
        await Mark(s, feet, 40, -400, "Zuhause", MarkIcon.Home, true);
        await Mark(s, feet, 900, 60, "Alte Burg", MarkIcon.Ruin, true);
        await Mark(s, feet, -300, 280, "Tropfsteinhöhle hinter dem großen See", MarkIcon.Cave, true);
        await Mark(s, feet, -30, -25, "Birkenwald", MarkIcon.Tree);
        await Mark(s, feet, 35, 30, "Angelstelle", MarkIcon.Water);
        bool shown = s.MiniMap.Shown;
        s.MiniMap.Shown = true;
        LookFrom(s, Spot(feet, 0, 0, 1), Spot(feet, 0, 1.6, -9));
        await Seconds(0.8);
        Shot("marker_2_kleine_karte");
        s.MiniMap.Shown = shown;
        await Mark(s, feet, -90, 60, "Schafweide", MarkIcon.Animal);
        await Mark(s, feet, 120, -80, "Bärenhöhle", MarkIcon.Danger);
        await Mark(s, feet, -140, -90, "Weizen", MarkIcon.Field);
        await Mark(s, feet, 70, 110, "Zinn", MarkIcon.Ore, false, 9);
        await Mark(s, feet, 160, 40, "Birnbaum", MarkIcon.Tree, false, 2);
        // die Funde stehen dicht beieinander; hier noch einmal weit verstreut, damit man ihre Zeichen auf der großen Karte sieht
        for (int i = 0; i < Finds.Length; i++)
        {
            var look = MarkRules.OfBlock(Finds[i].Block)!.Value;
            s.Client.AddMark(feet.X - 150 + i * 45, feet.Y, feet.Z - 130 + i % 2 * 25, look.Name + " 2", look.Rgb, look.Icon, false);
            await Seconds(0.4);
        }
        await Mark(s, feet, -60, 130, "Mein Boot", MarkIcon.Boat);
    }

    /// <summary>Maus bewegen und klicken, in Bildschirmkoordinaten.</summary>
    private async Task MouseAt(Vector2 at, MouseButton button = MouseButton.None)
    {
        Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at });
        await Seconds(0.15);
        if (button == MouseButton.None) return;
        foreach (bool down in (bool[])[true, false])
        {
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = down });
            await Seconds(0.08);
        }
        await Seconds(0.15);
    }

    private Task ClickOn(Control c, MouseButton button = MouseButton.Left) => MouseAt(c.GetGlobalRect().GetCenter(), button);

    private static IEnumerable<T> Below<T>(Node n) where T : Node => n.GetChildren().SelectMany(c => (c is T t ? new[] { t } : []).Concat(Below<T>(c)));

    private async Task TypeText(string text)
    {
        foreach (char c in text)
            foreach (bool down in (bool[])[true, false])
                Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, Unicode = c, Pressed = down });
        await Seconds(0.2);
    }

    /// <summary>Wo ein Ort der Welt auf dem Bildschirm liegt.</summary>
    private static Vector2 OnMap(GameSession s, double x, double z) => s.MapScreen.MapFieldForTest.GlobalPosition + s.MapScreen.View.ToScreen(x, z);

    private async Task MarksOnBigMap(GameSession s, BlockPos feet)
    {
        var map = s.MapScreen;
        await Tap(Key.M);
        await Until(() => map.IsOpen, 3, "M öffnet die Karte");
        map.SetZoom(MapRules.StartZoom); // sonst gilt der zuletzt eingestellte, und die Klicks unten gehen neben die Karte
        await Seconds(0.8);
        Shot("marker_3_grosse_karte");
        if (map.MarkListForTest.Rows.Count != s.Client.Marks.Count) Fail("die Liste zeigt nicht alle Marker");
        if (!map.MarkListForTest.Rows.Select(r => r.Distance).SequenceEqual(map.MarkListForTest.Rows.Select(r => r.Distance).Order())) Fail("die Liste ist nicht nach Nähe sortiert");

        // Maus darüber zeigt den Namen
        var tree = MarkNamed(s, "Birkenwald")!;
        await MouseAt(OnMap(s, tree.X + 0.5, tree.Z + 0.5));
        if (MapMarkPainter.Big.Hover != tree.Id) Fail("die Maus über dem Marker hebt ihn nicht hervor");
        Shot("marker_4_name");

        // Rechtsklick auf eine freie Stelle
        await MouseAt(OnMap(s, feet.X + 80, feet.Z - 40), MouseButton.Right);
        await Until(() => map.MarkWindowForTest is not null, 2, "das Markerfenster geht auf");
        await TypeText("Wolfsbau");
        await ClickOn(Below<Button>(map.MarkWindowForTest!).First(x => x.TooltipText == "Gefahr"));
        await ClickOn(Below<Button>(map.MarkWindowForTest!).First(x => x.TooltipText == "Violett"));
        await Seconds(0.2);
        Shot("marker_5_fenster_neu");
        // Enter nimmt ein Textfeld als eingebaute Aktion an, und die gilt nur für die Tastatur, nicht für das Gerät des Probelaufs
        int keyboard = InputMap.ActionGetEvents("ui_text_submit")[0].Device;
        foreach (bool down in (bool[])[true, false])
            Input.ParseInputEvent(new InputEventKey { Device = keyboard, PhysicalKeycode = Key.Enter, Keycode = Key.Enter, Pressed = down });
        await Until(() => MarkNamed(s, "Wolfsbau") is not null, 3, "der neue Marker");
        var made = MarkNamed(s, "Wolfsbau")!;
        if (made.Icon != MarkIcon.Danger || made.Rgb != MarkRules.Colors.First(c => c.Name == "Violett").Rgb || Math.Abs(made.X - feet.X - 80) > 1 || Math.Abs(made.Z - feet.Z + 40) > 1)
            Fail($"der neue Marker stimmt nicht: {made}");
        if (map.MarkWindowForTest is not null) Fail("Enter schließt das Fenster nicht");

        // Rechtsklick auf den Marker: anheften, dann löschen
        await MouseAt(OnMap(s, made.X + 0.5, made.Z + 0.5), MouseButton.Right);
        await Until(() => map.MarkWindowForTest is not null, 2, "das Fenster zum Bearbeiten");
        await ClickOn(Below<Button>(map.MarkWindowForTest!).First(x => x.ToggleMode));
        Shot("marker_6_fenster_bearbeiten");
        await ClickOn(Below<Button>(map.MarkWindowForTest!).First(x => x.Text == "Fertig"));
        await Until(() => MarkNamed(s, "Wolfsbau") is { Pinned: true }, 3, "angeheftet");
        await MouseAt(OnMap(s, made.X + 0.5, made.Z + 0.5), MouseButton.Right);
        await Tap(Key.Escape);
        await Seconds(0.2);
        if (map.MarkWindowForTest is not null || !map.IsOpen) Fail("Esc schließt erst das Fenster, dann die Karte");
        await MouseAt(OnMap(s, made.X + 0.5, made.Z + 0.5), MouseButton.Right);
        await ClickOn(Below<Button>(map.MarkWindowForTest!).First(x => x.Text == "Löschen"));
        await Until(() => MarkNamed(s, "Wolfsbau") is null, 3, "gelöscht");

        // Suchen und hinspringen
        await ClickOn(map.MarkSearchForTest);
        string wanted = InTongue("birn", "pear"); // Gesucht wird, was in der Liste steht: „Birnbaum“ heißt dort „Pear tree“
        await TypeText(wanted);
        await Seconds(0.3);
        if (map.MarkListForTest.Rows.Count != 1) Fail($"Suche „{wanted}“: {map.MarkListForTest.Rows.Count} Treffer");
        var far = map.MarkListForTest.Rows[0].Mark;
        await MouseAt(map.MarkListForTest.GlobalPosition + new Vector2(60, 14), MouseButton.Left);
        await Seconds(0.3);
        if (Math.Abs(map.View.CenterX - far.X) > 2 || Math.Abs(map.View.CenterZ - far.Z) > 2) Fail("der Klick in der Liste springt nicht hin");
        Shot("marker_7_suche");
        await ClickOn(map.MarkListButtonForTest);
        await Seconds(0.3);
        Shot("marker_8_liste_zu");
        await ClickOn(map.MarkListButtonForTest);
        await Tap(Key.Escape);
        await Until(() => !map.IsOpen, 3, "Esc schließt die Karte");
    }

    private async Task SamplesOnMap(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, 1), Spot(feet, 0, 1.2, -9));
        server.ClearInventoryForTest("Probe"); // was eine frühere Stufe liegen ließ, ist inzwischen aufgesammelt; die umgehängten Taschen bleiben
        await Until(() => s.Client.OffHand is not { IsEmpty: false } && Enumerable.Range(0, s.Client.Inventory.Size).All(i => s.Client.Inventory[i].IsEmpty || s.Client.Inventory.IsBagSlot(i)), 3, "für die Proben sind die Taschen leer");

        // Proben um ein Kupferlager im Nordosten und ein Zinnlager im Süden, zwei davon mit Bohrkern
        (double X, double Z, int Kind)[] lodes = [(95, -60, 0), (-40, 75, 1), (-120, -50, 3)];
        int n = 0;
        for (int gz = -3; gz <= 3; gz++)
        for (int gx = -4; gx <= 4; gx++)
        {
            double x = gx * 34 + (gz & 1) * 13 + gx * gz % 3 * 4, z = gz * 29 + gx * 7 % 5 * 3;
            var levels = new byte[OreScan.Kinds.Length];
            foreach (var (lx, lz, kind) in lodes) levels[kind] = Math.Max(levels[kind], OreTraces.LevelAt(Math.Sqrt((x - lx) * (x - lx) + (z - lz) * (z - lz)) - 7));
            if (gx < -1) levels[OreScan.Saltpeter] = 2;
            server.RecordSampleForTest("Probe", new OreSample(n++ % 5 == 0 ? SampleSource.Pan : SampleSource.Hammer, feet.X + (int)x, feet.Z + (int)z, levels));
        }
        byte[] core = [.. Enumerable.Repeat(OreTraces.Unknown, OreScan.Kinds.Length)], none = [.. core];
        core[0] = 5;
        (none[0], none[1]) = (0, 4);
        byte[] deep = new byte[core.Length];
        deep[0] = 23;
        server.RecordSampleForTest("Probe", new OreSample(SampleSource.Core, feet.X + 95, feet.Z - 60, core, deep));
        deep = [0, 41, 0, 0, 0, 0, 0];
        server.RecordSampleForTest("Probe", new OreSample(SampleSource.Core, feet.X - 28, feet.Z + 68, none, deep));
        // zwei gleich starke Erze an einer Stelle: ein geteilter Punkt
        byte[] both = new byte[core.Length];
        (both[0], both[1]) = (3, 3);
        server.RecordSampleForTest("Probe", new OreSample(SampleSource.Hammer, feet.X + 62, feet.Z + 4, both));
        await Until(() => s.Client.Samples.Count >= n, 5, "die Proben kommen an");
        if (s.Audio.PlayedCount(Sound.MapScribble) == 0) Fail("das Eintragen ist nicht zu hören");

        bool shown = s.MiniMap.Shown;
        s.MiniMap.Shown = true;
        await Seconds(0.6);
        if (!MapMarkPainter.Big.Samples) Fail("die Erzproben sind nicht von Anfang an eingeschaltet");
        Shot("erzproben_1_kleine_karte");

        var map = s.MapScreen;
        await Tap(Key.M);
        await Until(() => map.IsOpen, 3, "M öffnet die Karte");
        await Seconds(0.8);
        Shot("erzproben_2_alle_erze");
        await MouseAt(OnMap(s, feet.X + 95.5, feet.Z - 59.5));
        if (MapMarkPainter.Big.HoverSample is null) Fail("die Maus über der Probe zeigt nichts");
        Shot("erzproben_3_name");
        await ClickOn(map.OreButtonForTest(0));
        await MouseAt(new Vector2(5, 5));
        Shot("erzproben_4_kupfer");
        await ClickOn(map.OreButtonForTest(1));
        await MouseAt(new Vector2(5, 5));
        Shot("erzproben_5_zinn");
        await ClickOn(map.OreButtonForTest(-1));

        // in einem kleinen Fenster bleibt die Karte frei: die Liste zu, die Erze als Punkte in einer Reihe
        int window = GameSettings.MapWindow;
        GameSettings.MapWindow = MapRules.MinWindow;
        await Seconds(0.5);
        Shot("erzproben_7_kleines_fenster");
        if (map.MarkListForTest.IsVisibleInTree()) Fail("kleines Fenster: Die Liste nimmt der Karte den Platz");
        if (map.OreButtonForTest(OreScan.Kinds.Length - 1).GlobalPosition.Y > map.OreButtonForTest(-1).GlobalPosition.Y + 1) Fail("kleines Fenster: Die Erze stehen in mehreren Reihen");
        GameSettings.MapWindow = window;
        await Seconds(0.5);
        if (!map.MarkListForTest.IsVisibleInTree() || map.OreButtonForTest(0).Text == "") Fail("im großen Fenster kommen Liste und Namen nicht zurück");

        // der Knopf schaltet sie auf beiden Karten aus und merkt es sich
        await ClickOn(map.SamplesButtonForTest);
        if (MapMarkPainter.Big.Samples || GameSettings.MapSamples) Fail("der Knopf „Erzproben“ schaltet sie nicht aus");
        await Tap(Key.M);
        await Until(() => !map.IsOpen, 3, "M schließt die Karte");
        await Seconds(0.3);
        Shot("erzproben_6_aus");
        await Tap(Key.M);
        await Until(() => map.IsOpen, 3, "M öffnet sie wieder");
        if (MapMarkPainter.Big.Samples) Fail("der Knopf hat vergessen, dass er aus ist");
        await ClickOn(map.SamplesButtonForTest);
        if (!MapMarkPainter.Big.Samples || !GameSettings.MapSamples) Fail("der Knopf „Erzproben“ schaltet sie nicht wieder ein");
        await Tap(Key.Escape);
        await Until(() => !map.IsOpen, 3, "Esc schließt die Karte");
        s.MiniMap.Shown = shown;

        s.OpenLexicon("guide:marker");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:marker", 3, "Lexikon: Marker und Erzproben");
        for (int page = 1; page <= 6; page++)
        {
            await Seconds(0.4);
            Shot($"lexikon_{page}");
            if (!s.LexiconScreen.ScrollForProbe(560)) break;
        }
        if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
        s.CloseLexicon();
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        Note($"Marker {s.Client.Marks.Count}, Proben {s.Client.Samples.Count}");
    }
}
