using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Server;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Startbildschirm: die Kulisse in mehreren Bildgrößen und an verschiedenen Stellen der Kamerafahrt, alle Seiten des Menüs, in eine Welt hinein und zurück.</summary>
public partial class Probe
{
    private async Task StartScreen()
    {
        var menu = _main.Menu ?? throw new Exception("kein Hauptmenü");
        await Until(() => menu.Scene.IsShown, 20, "die Kulisse steht");
        Note($"Kulisse steht nach {menu.Scene.LoadSeconds:0.00} s");
        var window = GetWindow();
        var whole = window.Size;
        await Seconds(1);

        async Task Page(string name, Control inside, params Vector2I[] sizes)
        {
            foreach (var size in sizes)
            {
                window.Size = size;
                await Seconds(0.5);
                InView(inside, $"{name} {size.X}x{size.Y}");
                var (left, right) = menu.Scene.Sign.Span(menu.Scene.Camera);
                if (menu.Scene.Sign.IsVisibleInTree() && (left < 0 || right > size.X * 0.98f)) Fail($"{name} {size.X}x{size.Y}: Das Gerüst reicht von {left:0} bis {right:0}, rechts bleibt keine Luft");
                Shot($"start_{name}_{size.X}x{size.Y}");
            }
        }

        Vector2I small = new(1024, 600), usual = new(1280, 720), full = new(1920, 1080), tall = new(1680, 1050), wide = new(2560, 1080), large = new(2560, 1440);
        menu.Scene.Clock = 0;
        await Page("01_start", menu.Board, usual, full, tall, wide, small, large);
        foreach (int seconds in new[] { 24, 72 }) // die beiden Enden der Fahrt
        {
            menu.Scene.Clock = seconds;
            await Page($"02_fahrt{seconds}", menu.Board, full);
        }
        menu.Scene.Clock = 8;
        window.Size = full;
        await StartOpening(menu);
        await StartPages(menu, Page, small, usual, full);
        window.Size = whole;
        await StartCost(menu);
        await StartThereAndBack();
        window.Size = whole;
    }

    private async Task StartPages(MainMenu menu, Func<string, Control, Vector2I[], Task> page, Vector2I small, Vector2I usual, Vector2I full)
    {
        // viele Welten: Die Liste muss rollen (im Ordner des Probelaufs)
        string[] names = ["Neue Welt", "Seehof", "Die lange Reise zum Kupferberg und zurück", "Steinzeit mit Anna", "Test 3", "Winterlager", "Moor", "Bergwerk", "Ohne Monster", "Karawane", "Insel", "Alte Mühle", "Schmiede", "Zweiter Versuch"];
        for (int i = 0; i < names.Length; i++)
        {
            string dir = Path.Combine(Main.SavesDirectory, $"liste_{i}");
            Directory.CreateDirectory(dir);
            new WorldStorage(dir).SaveInfo(new WorldInfo { Name = names[i], Seed = i, LastPlayed = new DateTime(2026, 12, 20, 19, 30, 0, DateTimeKind.Utc).AddHours(-31 * i) });
        }
        menu.ShowLoadWorld();
        await page("03_laden", menu.Board, [usual, full, small]);
        var scroll = Below<ScrollContainer>(menu.Board).First();
        if (scroll.GetVScrollBar().MaxValue <= scroll.Size.Y) Fail("Welt laden: Die Liste rollt nicht, obwohl sie länger als das Bild ist");
        scroll.ScrollVertical = 9999;
        await Seconds(0.2);
        Shot("start_03_laden_unten");
        menu.ShowMessage("Welt konnte nicht gestartet werden: Die Datei wird von einem anderen Prozess verwendet.");
        await page("03_laden_meldung", menu.Board, [usual, small]);
        for (int i = 0; i < names.Length; i++) Directory.Delete(Path.Combine(Main.SavesDirectory, $"liste_{i}"), true);

        menu.ShowJoin();
        var servers = menu.Servers!.Frame;
        await page("04_mehrspieler", servers, [usual, full]);
        menu.ShowMessage("Beitreten fehlgeschlagen: Verbindung zu spielwiese.example.org:42424 fehlgeschlagen: die Gegenseite hat aufgelegt");
        await page("05_meldung", servers, [usual, full, small]);

        // nur mit der Tastatur: Esc zurück, ein Brett tiefer, Enter
        await Keystroke(Key.Escape);
        if (Below<Button>(menu.Board).Count() != 6) Fail("Esc führt nicht zur Startseite zurück");
        await Keystroke(Key.Down);
        Shot("start_06_tastatur");
        await Keystroke(Key.Enter);
        if (!Below<Button>(menu.Board).Any(b => b.Text == "Zurück")) Fail("Pfeil und Enter öffnen „Welt laden“ nicht");
        await Keystroke(Key.Escape);

        // ein ungültiger Name hält auf und sagt, warum
        var name = Below<LineEdit>(menu.Board).First();
        string mine = name.Text;
        name.Text = "zwei Wörter";
        await Click(Below<Button>(menu.Board).First());
        if (GetViewport().GuiGetFocusOwner() != name) Fail("Ungültiger Name: Der Fokus steht nicht im Namensfeld");
        await page("07_name", menu.Board, [usual]);
        name.Text = mine;
        await Click(Below<Button>(menu.Board).First());
        var world = menu.ShowNewWorld(); // ist schon offen
        await page("08_neue_welt", world.Frame, [usual, full]);
        world.ChooseOwn();
        world.Set(WorldRules.All[0], WorldRules.All[0].Choices[1]);
        world.Choose(WorldPresets.All[2]);
        world.ShowMessage(MainMenu.NameRule);
        await page("08_neue_welt_meldung", world.Frame, [small]);
        world.Close();
        var figure = menu.OpenCharacter();
        await page("09_charakter", figure.Frame, [small, usual, full]);
        figure.Finish(false);
        await Seconds(0.2);
        InView(menu.Board, "nach dem Figur-Editor");
    }

    /// <summary>Ein Tastendruck, wie ihn ein Spieler macht.</summary>
    private async Task Keystroke(Key key)
    {
        foreach (bool down in new[] { true, false })
        {
            var e = new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down };
            if (key == Key.Escape) e.Device = MouseCapture.ProbeDevice; // Pfeile und Enter wertet Godot selbst aus, dort zählt nur die gewöhnliche Tastatur
            Input.ParseInputEvent(e);
            await Seconds(0.1);
        }
    }

    // ---------------- Kosten ----------------

    /// <summary>Das längste Bild beim Öffnen jeder Seite und beim Überfahren eines Bretts, beim ersten Mal (alles wird gemalt) und beim zweiten.</summary>
    private async Task StartOpening(MainMenu menu)
    {
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        await Seconds(0.5);
        for (int round = 1; round <= 2; round++)
        {
            var (count, painted) = (PaintedBox.Work.Painted, PaintedBox.Work.Milliseconds);
            string line = "";
            async Task Longest(string what, Action open)
            {
                ulong last = Time.GetTicksUsec(), worst = 0;
                open();
                for (int i = 0; i < 6; i++)
                {
                    await Frame();
                    ulong now = Time.GetTicksUsec();
                    (worst, last) = (Math.Max(worst, now - last), now);
                }
                line += $"{what} {worst / 1000.0:0.0} ms, ";
                await Seconds(0.2);
            }
            await Longest("Welt laden", menu.ShowLoadWorld);
            await Longest("Mehrspieler", menu.ShowJoin);
            NewWorldScreen? world = null;
            await Longest("Neue Welt", () => world = menu.ShowNewWorld());
            await Longest("eigene Regeln", () => world!.ChooseOwn());
            world!.Close();
            CharacterScreen? figure = null;
            await Longest("Charakter", () => figure = menu.OpenCharacter());
            figure!.Finish(false);
            await Seconds(0.2);
            await Longest("Überfahren", () => MapMouse(Below<Button>(menu.Board).First().GetGlobalRect().GetCenter()));
            Note($"Öffnen, Runde {round}: {line}{PaintedBox.Work.Painted - count} Flächen in {PaintedBox.Work.Milliseconds - painted:0} ms gemalt");
            await Keystroke(Key.Escape);
        }
        DisplayServer.WindowSetVsyncMode(sync);
        Engine.MaxFps = limit;
    }

    private static (double Video, double Memory, double Nodes) StartMemory()
    {
        for (int i = 0; i < 2; i++)
        {
            GC.Collect(2, GCCollectionMode.Aggressive, true, true); // gibt freien Speicher auch an Windows zurück
            GC.WaitForPendingFinalizers();
        }
        return (Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576, System.Environment.WorkingSet / 1048576.0, Performance.GetMonitor(Performance.Monitor.ObjectNodeCount));
    }

    private async Task<(double Mean, double Worst)> StartFrames(double seconds)
    {
        var end = Time.GetTicksUsec() + seconds * 1e6;
        ulong begin = Time.GetTicksUsec(), last = begin, worst = 0;
        int frames = 0;
        while (Time.GetTicksUsec() < end)
        {
            await Frame();
            ulong now = Time.GetTicksUsec();
            worst = Math.Max(worst, now - last);
            last = now;
            frames++;
        }
        return ((last - begin) / 1000.0 / frames, worst / 1000.0);
    }

    /// <summary>Bilder je Sekunde und Speicher mit und ohne Kulisse, ohne Bremse durch den Bildschirm.</summary>
    private async Task StartCost(MainMenu menu)
    {
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        await Seconds(1);
        var (mean, worst) = await StartFrames(4);
        var with = StartMemory();
        Note($"Mit Kulisse: {1000 / mean:0} Bilder/s, längstes Bild {worst:0.0} ms, Bildspeicher {with.Video:0} MB, Arbeitsspeicher {with.Memory:0} MB, {with.Nodes:0} Knoten");
        menu.Scene.QueueFree();
        menu.Board.Visible = false;
        await Seconds(1);
        (mean, worst) = await StartFrames(2);
        var without = StartMemory();
        Note($"Ohne Kulisse: {1000 / mean:0} Bilder/s, Bildspeicher {without.Video:0} MB, Arbeitsspeicher {without.Memory:0} MB, {without.Nodes:0} Knoten");
        DisplayServer.WindowSetVsyncMode(sync);
        Engine.MaxFps = limit;
        menu.QueueFree();
        _main.ShowMenu(null);
        await Until(() => _main.Menu!.Scene.IsShown, 20, "die Kulisse steht wieder");
        Note($"Zweites Mal: Kulisse steht nach {_main.Menu!.Scene.LoadSeconds:0.00} s");

        // jede Stufe der Schatten; danach öfter auf und zu, ob etwas liegen bleibt
        int shadows = GameSettings.Shadows;
        for (int level = 0; level < Core.Client.GameOptions.Shadows.Steps.Length; level++)
        {
            GameSettings.Shadows = level;
            await StartAgain();
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            Engine.MaxFps = 0;
            await Seconds(1.5);
            Note($"Schatten {level}: {1000 / (await StartFrames(2)).Mean:0} Bilder/s");
            Shot($"start_12_schatten_{level}");
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
        }
        GameSettings.Shadows = shadows;
        await StartAgain();
        // oft auf und zu: Nach dem Einschwingen darf nichts mehr wachsen
        const int rounds = 40, step = 10;
        var held = new System.Collections.Generic.List<(double Video, double Memory, double Heap, double Engine, double Nodes)>();
        for (int i = 0; i <= rounds; i++)
        {
            if (i % step == 0)
            {
                var now = StartMemory();
                held.Add((now.Video, now.Memory, GC.GetTotalMemory(false) / 1048576.0, Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576, now.Nodes));
                Note($"{i}-mal auf und zu: Bildspeicher {now.Video:0} MB, Arbeitsspeicher {now.Memory:0} MB, davon .NET {held[^1].Heap:0} MB und Godot {held[^1].Engine:0} MB, Knoten {now.Nodes:0}");
            }
            if (i < rounds) await StartAgain();
        }
        var (first, last) = (held[1], held[^1]);
        if (last.Nodes > first.Nodes || last.Video > first.Video + 20 || last.Heap > first.Heap + 20 || last.Engine > first.Engine + 20) Fail("Vom Startbildschirm bleibt etwas liegen");
    }

    private async Task StartAgain()
    {
        _main.Menu!.QueueFree();
        await Frame();
        _main.ShowMenu(null);
        await Until(() => _main.Menu!.Scene.IsShown, 20, "die Kulisse steht wieder");
        await Seconds(0.3);
    }

    /// <summary>In eine Welt hinein und zurück: In der Welt ist nichts mehr von der Kulisse da, danach steht sie wieder, und es bleibt kein Speicher liegen.</summary>
    private async Task StartThereAndBack()
    {
        string folder = Path.Combine(Main.SavesDirectory, "start_hin");
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        for (int round = 1; round <= 2; round++)
        {
            var before = StartMemory();
            var menu = _main.Menu!;
            var scene = menu.Scene;
            _main.StartLocal("start_hin", "Hin und zurück", 20261438, "Probe");
            var s = _main.Session ?? throw new Exception("Welt wurde nicht gestartet");
            await Seconds(0.5);
            if (IsInstanceValid(scene) || IsInstanceValid(menu)) Fail("In der Welt lebt die Kulisse noch");
            await Until(() => s.Loaded, 60, "die Welt ist geladen");
            await Seconds(1);
            Shot($"start_10_welt_{round}");
            s.SetProcess(false); // sonst meldet die Sitzung im selben Bild noch „Verbindung verloren“ und öffnet ein zweites Menü
            s.Shutdown();
            _main.ShowMenu("Die Verbindung zur Welt ist abgebrochen.");
            await Until(() => _main.Menu!.Scene.IsShown, 20, "die Kulisse steht nach der Rückkehr");
            await Seconds(1.5);
            Shot($"start_11_zurueck_{round}");
            InView(_main.Menu!.Board, "nach der Rückkehr");
            var after = StartMemory();
            Note($"Hin und zurück {round}: Kulisse nach {_main.Menu.Scene.LoadSeconds:0.00} s; Bildspeicher {before.Video:0} → {after.Video:0} MB, Arbeitsspeicher {before.Memory:0} → {after.Memory:0} MB, Knoten {before.Nodes:0} → {after.Nodes:0}");
        }
        Directory.Delete(folder, true);
    }
}
