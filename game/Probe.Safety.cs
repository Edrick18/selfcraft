using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Schritt „Safety“: die Liste der Welten mit allem, was man mit einer Welt tun kann, in drei Bildgrößen und mit Maus und Tasten; danach die Pause in der
/// laufenden Welt: Bild, Uhren und Klänge stehen, Einstellungen wirken, geöffnet läuft sie weiter. Alles im Ordner des Probelaufs.
/// </summary>
public partial class Probe
{
    private static bool _trashFails;

    /// <summary>Statt des Papierkorbs von Windows ein Ordner des Probelaufs.</summary>
    public static Error PretendTrash(string path)
    {
        if (_trashFails) return Error.Failed;
        string bin = Path.Combine(Path.GetDirectoryName(Main.SavesDirectory)!, "papierkorb");
        Directory.CreateDirectory(bin);
        Directory.Move(path, Path.Combine(bin, Path.GetFileName(path) + "_" + Guid.NewGuid().ToString("N")[..6]));
        return Error.Ok;
    }

    private static string SafetyWorld(string folder, string name, int days, int backups)
    {
        string dir = Path.Combine(Main.SavesDirectory, folder);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var storage = new WorldStorage(dir);
        for (int i = 0; i <= backups; i++)
        {
            storage.SaveInfo(new WorldInfo { Name = name, Seed = 20261438 + days, Created = new DateTime(2026, 11, 1), LastPlayed = DateTime.UtcNow.AddDays(-days).AddHours(-(backups - i)) });
            for (int x = 0; x < 12; x++)
            {
                var chunk = new Chunk(new ChunkPos(x, i % 3, 0));
                for (int k = 0; k < 6000; k++) chunk.Set(k % 32, k / 1024, k / 32 % 32, (ushort)(1 + (k * 7 + x + i) % 5));
                storage.SaveChunk(chunk);
            }
            storage.SavePlayer("Probe", new PlayerData { X = i });
            if (i < backups) WorldBackups.Create(dir, i == 0 ? BackupReason.Opened : i == 3 ? BackupReason.BeforeRestore : BackupReason.Running);
        }
        return dir;
    }

    private async Task SafetyMenu()
    {
        var menu = _main.Menu ?? throw new Exception("kein Hauptmenü");
        await Until(() => menu.Scene.IsShown, 20, "die Kulisse steht");
        foreach (string old in Directory.GetDirectories(Main.SavesDirectory)) Directory.Delete(old, true); // im Ordner des Probelaufs
        string home = SafetyWorld("seehof", "Seehof", 0, 5), far = SafetyWorld("lang", "Die lange Reise zum Kupferberg und zurück", 3, 1), torn = SafetyWorld("moor", "Moor", 9, 2);
        File.Delete(Path.Combine(torn, "world.json"));
        File.WriteAllText(Path.Combine(torn, "world.json"), "");
        File.WriteAllText(Path.Combine(far, "items.json"), "[kaputt");
        var spoiled = new WorldStorage(far);
        spoiled.LoadItems(); // meldet und legt beiseite
        if (spoiled.Notes.Length != 1) Fail("die kaputte Datei ist nicht gemeldet");

        var window = GetWindow();
        var whole = window.Size;
        await Seconds(1);
        foreach (var (size, ui) in new[] { (new Vector2I(1280, 720), 1.0), (new Vector2I(1920, 1080), 1.0), (new Vector2I(1920, 1080), 1.5) })
        {
            window.Size = size;
            GameSettings.Set(GameOptions.UiScale, ui);
            await Seconds(1);
            string end = $"_{size.X}{(ui > 1 ? "_gross" : "")}";
            async Task See(string name)
            {
                await Seconds(0.6); // die Größen rechnet ein anderer Faden aus
                InView(menu.Board, name + end);
                Shot($"welten_{name}{end}");
            }
            menu.ShowLoadWorld();
            await See("1_liste");
            menu.ShowWorld(home);
            await See("2_welt");
            // ohne Maus: Mit größerer Oberfläche liegen deren Punkte woanders
            void Press(string text) => ArrowOf(menu.Board, text).EmitSignal(BaseButton.SignalName.Pressed);
            Press("Umbenennen");
            await See("3_umbenennen");
            await Keystroke(Key.Escape);
            Press("Wiederherstellen");
            await See("4_sicherungen");
            Below<ScrollContainer>(menu.Board).First().FindChildren("*", nameof(Button), true, false).OfType<Button>().First().EmitSignal(BaseButton.SignalName.Pressed);
            await See("5_zurueck_auf");
            await Keystroke(Key.Escape);
            await Keystroke(Key.Escape);
            Press("Löschen");
            await See("6_loeschen");
            await Keystroke(Key.Escape);
            menu.ShowWorld(torn);
            await See("7_beschaedigt");
            string told = Path.Combine(far, WorldFiles.Broken, "meldungen.json");
            File.WriteAllText(told, File.ReadAllText(told).Replace("\"Seen\":true", "\"Seen\":false"));
            menu.ShowWorld(far);
            await See("8_gemeldet");
            Press("Weiter");
            await See("8_gemeldet_danach");
        }
        GameSettings.Set(GameOptions.UiScale, 1);
        window.Size = whole;
        await Seconds(0.5);
        await SafetyDeeds(menu, home);
        foreach (string old in Directory.GetDirectories(Main.SavesDirectory)) Directory.Delete(old, true);
        menu.ShowLoadWorld();
        await Seconds(0.3);
        Shot("welten_9_keine");
        await Keystroke(Key.Escape);
    }

    /// <summary>Jeden Knopf einmal wirklich benutzen.</summary>
    private async Task SafetyDeeds(MainMenu menu, string home)
    {
        int Worlds() => WorldEntry.All(Main.SavesDirectory).Count;
        menu.ShowLoadWorld();
        await Seconds(0.3);
        await Keystroke(Key.Right); // vom Namen auf „Mehr“
        await Keystroke(Key.Enter);
        await Until(() => menu.Board.FindChildren("*", nameof(Button), true, false).OfType<Button>().Any(b => b.Text == "Kopieren"), 3, "„Mehr“ geht mit den Tasten auf");

        await Click(ArrowOf(menu.Board, "Umbenennen"));
        await TypeText("Waldhof");
        await Click(ArrowOf(menu.Board, "Umbenennen"));
        await Until(() => WorldEntry.Look(home)?.Name == "Waldhof", 5, "umbenannt");
        await Until(() => !menu.Working, 5, "fertig");
        await Seconds(0.2);

        await Click(ArrowOf(menu.Board, "Kopieren"));
        await Click(ArrowOf(menu.Board, "Kopieren"));
        await Until(() => Worlds() == 4 && !menu.Working, 10, "kopiert");
        if (WorldEntry.All(Main.SavesDirectory).All(w => w.Name != "Waldhof 2")) Fail("die Kopie heißt nicht „Waldhof 2“");
        await Seconds(0.3);
        Shot("welten_10_kopie");

        menu.ShowBackups(home);
        await Seconds(0.2);
        var oldest = WorldBackups.List(home)[^1];
        Below<ScrollContainer>(menu.Board).First().FindChildren("*", nameof(Button), true, false).OfType<Button>().Last().EmitSignal(BaseButton.SignalName.Pressed);
        await Seconds(0.2);
        await Click(ArrowOf(menu.Board, "Wiederherstellen"));
        await Until(() => new WorldStorage(home).LoadPlayer("Probe") is { X: 0 } && !menu.Working, 10, "der älteste Stand steht da");
        await Seconds(0.3);
        Shot("welten_11_wiederhergestellt");
        await Keystroke(Key.Enter); // „Weiter“
        if (WorldBackups.List(home)[0].Reason != BackupReason.BeforeRestore || WorldEntry.Look(home)?.Name != "Seehof") Fail("der ersetzte Stand ist nicht gesichert oder der alte Name fehlt");

        _trashFails = true;
        await Click(ArrowOf(menu.Board, "Löschen"));
        await Click(ArrowOf(menu.Board, "In den Papierkorb"));
        await Until(() => !menu.Working, 10, "fertig");
        await Seconds(0.3);
        Shot("welten_12_papierkorb_geht_nicht");
        await Keystroke(Key.Enter);
        if (!Directory.Exists(home) || Worlds() != 4) Fail("ohne Papierkorb ist die Welt trotzdem weg");
        _trashFails = false;
        using (WorldLock.Take(home))
        {
            await Click(ArrowOf(menu.Board, "Löschen"));
            await Click(ArrowOf(menu.Board, "In den Papierkorb"));
            await Until(() => !menu.Working, 10, "fertig");
            await Seconds(0.3);
            Shot("welten_13_noch_offen");
            await Keystroke(Key.Enter);
            if (!Directory.Exists(home)) Fail("eine offene Welt ließ sich löschen");
        }
        await Click(ArrowOf(menu.Board, "Löschen"));
        await Click(ArrowOf(menu.Board, "In den Papierkorb"));
        await Until(() => Worlds() == 3 && !menu.Working, 10, "im Papierkorb");
    }

    // ---------------- Pause ----------------

    private async Task SafetyPause(GameSession s)
    {
        var server = s.Server!;
        // Regen, Feuer und Tiere: viel, was sich bewegt
        s.Client.SendChat("/wetter regen");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.SetBlockForTest(feet.Offset(2, 0, -3), BlockIds.CampfireLit);
        for (int i = 0; i < 3; i++) server.SpawnAnimalForTest(Selfcraft.Core.Entities.EntityKind.Pig, 0, s.Player.WorldPosition + new Vec3d(i * 1.5 - 1, 0.5, -5));
        await Seconds(6);
        Shot("pause_1_vorher");
        var one = GetViewport().GetTexture().GetImage();
        await Seconds(1);
        int alive = Moved(one, GetViewport().GetTexture().GetImage());
        Note($"laufende Welt: nach 1 s {alive} Bildpunkte anders");
        if (alive < 5000) Fail("in der laufenden Welt bewegt sich zu wenig, der Vergleich taugt nichts");

        s.OpenLexicon(null);
        await Seconds(1);
        if (s.Frozen || server.Paused) Fail("das Lexikon hält die Welt an");
        s.CloseLexicon();
        s.SetInventoryOpen(true);
        await Seconds(1);
        if (s.Frozen || server.Paused) Fail("das Inventar hält die Welt an");
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        await Keystroke(Key.Escape);
        await Until(() => s.Frozen && server.Paused, 3, "Esc hält die Welt an");
        await Seconds(0.3);
        string clocks = server.ClocksForTest();
        double time = s.Client.Calendar.TotalDays;
        var before = GetViewport().GetTexture().GetImage();
        Shot("pause_2_angehalten");
        await Seconds(4);
        var after = GetViewport().GetTexture().GetImage();
        int moved = Moved(before, after);
        Note($"Pause: nach 4 s {moved} von {before.GetWidth() * before.GetHeight()} Bildpunkten anders");
        if (moved > 0) Shot("pause_2_vier_sekunden_spaeter");
        if (moved > 0) Fail($"Pause: {moved} Bildpunkte haben sich bewegt");
        if (server.ClocksForTest() != clocks) Fail("Pause: Uhren des Servers liefen");
        if (s.Client.Calendar.TotalDays != time) Fail("Pause: die Tageszeit lief");
        if (s.Audio.CanProcess() || s.Nature.CanProcess()) Fail("Pause: Klänge der Welt laufen weiter");
        if (!s.Tunes.CanProcess()) Fail("Pause: die Musik steht");

        // Einstellungen wirken sofort
        double fov = s.Player.Camera.Fov;
        GameSettings.Set(GameOptions.Fov, 95);
        GameSettings.Set(GameOptions.Brightness, 1.4);
        await Seconds(0.5);
        Shot("pause_3_sichtfeld");
        if (Math.Abs(s.Player.Camera.Fov - fov) < 5) Fail("Pause: das Sichtfeld ändert sich erst danach");
        GameSettings.Set(GameOptions.Fov, GameOptions.Fov.Default);
        GameSettings.Set(GameOptions.Brightness, 1);
        s.Client.SendChat("/regel karte aus");
        await Until(() => !s.Client.Rules.AllowMap, 3, "eine Regel gilt sofort");
        s.Client.SendChat("/regel karte an");
        await Until(() => s.Client.Rules.AllowMap, 3, "und wieder zurück");

        // Meldungen
        s.Pause.Warning = () => SafetyTexts.Of([
            new StorageNote { File = "containers.json", From = DateTime.UtcNow.AddHours(-1) }, new StorageNote { File = "chunks/1.2.3.chunk", From = DateTime.UtcNow.AddHours(-1) },
            new StorageNote { File = "chunks/1.2.4.chunk", From = DateTime.UtcNow.AddHours(-1) }, new StorageNote { File = "rooms.json" }]);
        s.Pause.TellUnsaved("Die Platte ist voll.");
        var window = GetWindow();
        var whole = window.Size;
        foreach (var (size, ui) in new[] { (new Vector2I(1280, 720), 1.0), (new Vector2I(1920, 1080), 1.5) })
        {
            window.Size = size;
            GameSettings.Set(GameOptions.UiScale, ui);
            await Seconds(1);
            InView(s.Pause.MainPage, $"Pausenmenü mit Meldungen {size.X}");
            InView(s.Pause.WarnBoard, $"Tafel mit Meldungen {size.X}");
            if (s.Pause.MainPage.GetGlobalRect().Intersects(s.Pause.WarnBoard.GetGlobalRect())) Fail("Die Meldungen liegen auf dem Menü");
            Shot($"pause_4_meldungen_{size.X}{(ui > 1 ? "_gross" : "")}");
        }
        GameSettings.Set(GameOptions.UiScale, 1);
        window.Size = whole;
        s.Pause.Warning = () => "";
        await Seconds(0.5);

        await Keystroke(Key.Escape);
        await Until(() => !s.Frozen && !server.Paused, 2, "Esc lässt sie weiterlaufen");
        if (Engine.TimeScale != 1 || GetTree().Paused) Fail("nach der Pause steht noch etwas");
        await Seconds(1);
        string later = server.ClocksForTest();
        long ran = long.Parse(later[..later.IndexOf(' ')]) - long.Parse(clocks[..clocks.IndexOf(' ')]);
        Note($"nach der Pause: {ran} Takte in etwa 1 s");
        if (ran is < 5 or > 80) Fail($"nach der Pause {ran} Takte: Da wurde etwas nachgeholt oder es steht");

        s.Client.SendChat("/wetter klar");
        await Seconds(0.5);
        s.Tunes.Conductor.HurryForTest();
        await Until(() => s.Tunes is { Sounding: true, At: > 1 }, 40, "ein Stück erklingt");
        s.SetPaused(true);
        await Until(() => s.Frozen, 3, "wieder angehalten");
        double at = s.Tunes.At;
        await Seconds(2);
        Note($"Musik in der Pause: {at:0.0} s → {s.Tunes.At:0.0} s");
        if (!s.Tunes.Sounding || s.Tunes.At < at + 1.5) Fail("Pause: das Musikstück bleibt stehen");
        server.OpenToNetwork(0);
        await Until(() => !s.Frozen && !server.Paused, 3, "geöffnet läuft sie weiter");
        Shot("pause_5_geoeffnet");
        s.SetPaused(false);
        await Seconds(0.5);
    }

    /// <summary>Bildpunkte, die sich sichtbar geändert haben. Der Dunst rauscht auch im stehenden Bild um einen Schritt von 255.</summary>
    private static int Moved(Image a, Image b)
    {
        const int noise = 3;
        a.Convert(Image.Format.Rgb8);
        b.Convert(Image.Format.Rgb8);
        byte[] x = a.GetData(), y = b.GetData();
        int n = 0;
        for (int i = 0; i + 2 < x.Length; i += 3)
            if (Math.Abs(x[i] - y[i]) > noise || Math.Abs(x[i + 1] - y[i + 1]) > noise || Math.Abs(x[i + 2] - y[i + 2]) > noise) n++;
        return n;
    }
}
