using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Language;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Server;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Hauptmenü, Teil Welten: die Liste, je Welt eine Seite mit Größe, Startzahl und allem, was man mit ihr tun kann, und ihre Sicherungen. Was dauert, läuft
/// im Hintergrund, und solange steht nur da, was geschieht.
/// </summary>
public partial class MainMenu
{
    private Task? _work;
    private Action? _afterWork;
    private Action<string>? _workFailed;
    private int _pageNumber; // steigt mit jeder Seite der Welten: Eine Größe, die zu spät fertig wird, gehört nirgends mehr hin

    // ---------------- Die Liste ----------------

    /// <summary>Alle Welten, die zuletzt gespielte oben. Auch für den Probelauf.</summary>
    public void ShowLoadWorld() => ShowWorlds(null);

    private void ShowWorlds(string? select)
    {
        Turn(ShowStart);
        _pageNumber++;
        var column = AddPanel("Welt laden");
        var worlds = WorldEntry.All(Main.SavesDirectory);
        Button? first = null;
        if (worlds.Count == 0) column.AddChild(Written(new Label { Text = "Noch keine Welten.", HorizontalAlignment = HorizontalAlignment.Center }, 17));
        else
        {
            var list = AddList(column);
            foreach (var world in worlds)
            {
                var line = new HBoxContainer();
                line.AddThemeConstantOverride("separation", 6);
                string when = world.Info is { } info ? SafetyTexts.Day(info.LastPlayed) : "";
                if (world.Damaged) when = Lang.Say("beschädigt") + (when.Length > 0 ? " · " + when : "");
                var (row, date) = WorldRow(world.Name, when);
                row.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                row.Pressed += () => Play(world);
                var more = new Button { Text = "Mehr" };
                more.Pressed += () => ShowWorld(world.Directory);
                line.AddChild(row);
                line.AddChild(Written(more, 16));
                list.AddChild(line);
                if (!world.Damaged) Measure(world.Directory, size => date.Text = when + " · " + WorldEntry.SizeText(size.World + size.Backups));
                if (first is null || world.Directory == select) first = row;
            }
        }
        var back = AddButton("Zurück", ShowStart);
        Hang(first ?? back);
        string saves = Main.SavesDirectory;
        Task.Run(() => WorldEntry.CleanCopies(saves));
    }

    private VBoxContainer AddList(VBoxContainer column)
    {
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(list);
        column.AddChild(scroll);
        _list = (scroll, list);
        return list;
    }

    private void Play(WorldEntry world)
    {
        if (TakeName(out var player)) _main.StartLocal(world.Folder, world.Name, null, player);
    }

    /// <summary>Ein Brett der Liste: oben der Name, darunter Angaben.</summary>
    private static (Button Row, Label Below) WorldRow(string name, string below)
    {
        var row = Speech.Own(new Button { TooltipText = name });
        var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        lines.AddThemeConstantOverride("separation", -4);
        lines.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 0);
        (lines.OffsetLeft, lines.OffsetRight) = (12, -12);
        var title = Speech.Own(new Label { Text = name, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis });
        var date = Speech.Own(new Label { Text = below, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis });
        date.AddThemeColorOverride("font_color", UiTheme.LightSoft);
        lines.AddChild(Written(title, 18));
        lines.AddChild(Written(date, 16));
        row.AddChild(lines);
        return (row, date);
    }

    /// <summary>Rechnet die Größe im Hintergrund aus und trägt sie ein, wenn die Seite noch steht.</summary>
    private async void Measure(string directory, Action<WorldSize> show)
    {
        int page = _pageNumber;
        await _measures.WaitAsync(); // eine nach der anderen: Große Welten haben Zehntausende Dateien
        try
        {
            if (page != _pageNumber) return;
            var size = await Task.Run(() => WorldEntry.Measure(directory));
            if (IsInstanceValid(this) && IsInsideTree() && page == _pageNumber) show(size);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* dann ohne Größe */ }
        finally { _measures.Release(); }
    }

    private readonly System.Threading.SemaphoreSlim _measures = new(1);

    // ---------------- Eine Welt ----------------

    /// <summary>Die Seite einer Welt. Auch für den Probelauf.</summary>
    public void ShowWorld(string directory) => ShowWorld(directory, told: false);

    private void ShowWorld(string directory, bool told)
    {
        if (WorldEntry.Look(directory) is not { } world)
        {
            ShowLoadWorld();
            return;
        }
        void Back() => ShowWorlds(directory);
        if (!told && WorldStorage.NotesOf(directory).Where(n => !n.Seen).ToList() is { Count: > 0 } notes)
        {
            ShowNotes(world, notes, Back);
            return;
        }
        Turn(Back);
        _pageNumber++;
        var column = AddPanel(world.Name, own: true);
        var facts = new GridContainer { Columns = 2 };
        facts.AddThemeConstantOverride("h_separation", 14);
        facts.AddThemeConstantOverride("v_separation", 2);
        column.AddChild(facts);
        Label Fact(string name, string value)
        {
            facts.AddChild(Written(new Label { Text = name }, 16));
            var label = Speech.Own(new Label { Text = value, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, MouseFilter = MouseFilterEnum.Pass, TooltipText = value });
            facts.AddChild(Written(label, 16));
            return label;
        }
        var backups = WorldBackups.List(directory);
        if (world.Damaged) Fact("Zustand", Lang.Say("beschädigt")).AddThemeColorOverride("font_color", UiTheme.WarnLight);
        if (world.Info is { } info)
        {
            Fact("Gespielt", SafetyTexts.Time(info.LastPlayed));
            Fact("Startzahl", info.Seed.ToString());
        }
        var size = Fact("Größe", "…");
        var saved = Fact("Sicherungen", backups.Count.ToString());
        Measure(directory, s =>
        {
            size.Text = WorldEntry.SizeText(s.World);
            if (backups.Count > 0) saved.Text = $"{backups.Count} (+ {WorldEntry.SizeText(s.Backups)})";
        });

        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 6);
        column.AddChild(grid);
        void Choice(string text, Action act, Container? into = null)
        {
            var b = new Button { Text = text, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40), ClipText = true };
            b.Pressed += act;
            (into ?? grid).AddChild(Written(b, 16));
        }
        Choice("Umbenennen", () => AskName(world, "Umbenennen", world.Name, name => Rename(world, name)));
        Choice("Kopieren", () => AskName(world, "Kopieren", FreeName(world.Name), name => CopyWorld(world, name)));
        Choice("Ordner öffnen", () =>
        {
            if (OS.ShellOpen(Path.GetFullPath(directory)) != Error.Ok) ShowMessage("Der Ordner lässt sich nicht öffnen.");
        });
        Choice("Löschen", () => AskDelete(world));
        Choice("Wiederherstellen", () => ShowBackups(directory), column);
        var play = AddButton("Spielen", () => Play(world));
        AddButton("Zurück", Back);
        Hang(play);
        _tellApart = () => ShowWorld(directory);
    }

    private Action? _tellApart; // auf der Seite einer Welt ist im kleinen Fenster kein Platz für eine Meldung: Sie bekommt eine eigene und führt hierher zurück

    private void Tell(string text, Action next)
    {
        Turn(next);
        _pageNumber++;
        Say(AddPanel("Welt"), text);
        Hang(AddButton("Weiter", next));
    }

    /// <summary>Was mit den Dateien dieser Welt war, einmal vor ihrer Seite.</summary>
    private void ShowNotes(WorldEntry world, List<StorageNote> notes, Action back)
    {
        Turn(back);
        _pageNumber++;
        var text = Speech.Own(Say(AddPanel(world.Name, own: true), SafetyTexts.Of(notes)));
        text.AddThemeColorOverride("font_color", UiTheme.WarnLight);
        Hang(AddButton("Weiter", () =>
        {
            WorldStorage.SeeNotes(world.Directory);
            ShowWorld(world.Directory, told: true);
        }));
    }

    private static Label Say(VBoxContainer column, string text)
    {
        var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(Written(label, 16));
        return label;
    }

    private static string FreeName(string name) => WorldEntry.FreeName(name, WorldEntry.All(Main.SavesDirectory).Select(w => w.Name));

    private void AskName(WorldEntry world, string title, string name, Action<string> act)
    {
        void Back() => ShowWorld(world.Directory);
        Turn(Back);
        _pageNumber++;
        var column = AddPanel(title);
        var field = new LineEdit { Text = name, MaxLength = WorldEntry.MaxName, CustomMinimumSize = new Vector2(0, 40) };
        void Send()
        {
            string wish = field.Text.Trim();
            if (wish.Length == 0) ShowMessage("Die Welt braucht einen Namen.");
            else act(wish);
        }
        field.TextSubmitted += _ => Send();
        column.AddChild(Written(field, 17));
        AddButton(title, Send);
        AddButton("Abbrechen", Back);
        Hang(field);
        field.SelectAll();
    }

    private void Rename(WorldEntry world, string name) =>
        Work("Die Welt wird umbenannt …", () => WorldEntry.Rename(world.Directory, name), () => ShowWorld(world.Directory), () => ShowWorld(world.Directory));

    private void CopyWorld(WorldEntry world, string name)
    {
        string target = Path.Combine(Main.SavesDirectory, UniqueFolder(name)), maps = Main.MapsDirectory;
        Work("Die Welt wird kopiert …", () =>
        {
            var made = WorldEntry.Copy(world.Directory, target, name);
            if (world.Info is not { } info) return;
            // die Karte dazu; ohne sie fehlte in der Kopie nur, was man schon gesehen hat
            string from = Path.Combine(maps, MapStore.FolderName(info.MapKey())), to = Path.Combine(maps, MapStore.FolderName(made.MapKey()));
            if (!Directory.Exists(from)) return;
            try
            {
                Directory.CreateDirectory(to);
                foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }, () => ShowWorld(target), () => ShowWorld(world.Directory));
    }

    private void AskDelete(WorldEntry world)
    {
        void Back() => ShowWorld(world.Directory);
        Turn(Back);
        _pageNumber++;
        var column = AddPanel("Löschen");
        Speech.Own(Say(column, Lang.Say($"Die Welt „{world.Name}“ mit allen Sicherungen in den Papierkorb legen?")));
        var no = AddButton("Abbrechen", Back);
        AddButton("In den Papierkorb", () => Delete(world));
        Hang(no);
    }

    private void Delete(WorldEntry world)
    {
        string path = Path.GetFullPath(world.Directory); // Windows verlangt hier umgekehrte Schrägstriche
        Work("Die Welt kommt in den Papierkorb …", () =>
        {
            WorldEntry.MustBeFree(path);
            if (RecycleBin.Refusal(path, WorldEntry.FullSize(path)) is { } why) throw new IOException(Lang.Say(why) + " " + Lang.Say("Es wurde nichts gelöscht."));
            var error = Main.Trash(path);
            if (error != Error.Ok || Directory.Exists(path)) throw new IOException(Lang.Say("Die Welt ließ sich nicht in den Papierkorb legen. Es wurde nichts gelöscht."));
        }, ShowLoadWorld, () => ShowWorld(world.Directory));
    }

    // ---------------- Sicherungen ----------------

    /// <summary>Die Stände einer Welt, der jüngste oben. Auch für den Probelauf.</summary>
    public void ShowBackups(string directory)
    {
        void Back() => ShowWorld(directory);
        Turn(Back);
        _pageNumber++;
        var column = AddPanel("Wiederherstellen");
        var backups = WorldBackups.List(directory);
        Button? first = null;
        if (backups.Count == 0) Say(column, "Noch keine Sicherungen. Die erste entsteht, wenn du die Welt das nächste Mal öffnest.");
        else
        {
            var list = AddList(column);
            foreach (var backup in backups)
            {
                var (row, _) = WorldRow(SafetyTexts.Time(backup.Time), Lang.Say(SafetyTexts.Reason(backup.Reason)));
                row.Pressed += () => AskRestore(directory, backup);
                list.AddChild(row);
                first ??= row;
            }
        }
        var back = AddButton("Zurück", Back);
        Hang(first ?? back);
    }

    private void AskRestore(string directory, WorldBackup backup)
    {
        void Back() => ShowBackups(directory);
        Turn(Back);
        _pageNumber++;
        var column = AddPanel("Wiederherstellen");
        Speech.Own(Say(column, Lang.Say($"Die Welt auf den Stand vom {SafetyTexts.Time(backup.Time)} zurückbringen?") + "\n" + Lang.Say("Der jetzige Stand wird vorher selbst gesichert.")));
        var no = AddButton("Abbrechen", Back);
        AddButton("Wiederherstellen", () => Work("Die Welt wird wiederhergestellt …",
            () => WorldBackups.Restore(directory, backup, GameSettings.Options.Int(Core.Client.GameOptions.Backups)), () =>
            {
                ShowWorld(directory);
                ShowMessage($"Die Welt steht wieder auf dem Stand vom {SafetyTexts.Time(backup.Time)}.");
            }, () => ShowWorld(directory)));
        Hang(no);
    }

    // ---------------- Was dauert ----------------

    /// <summary>Tut etwas im Hintergrund und zeigt danach <paramref name="done"/> oder, wenn es misslang, <paramref name="failed"/> mit der Meldung.</summary>
    private void Work(string what, Action act, Action done, Action failed)
    {
        if (_work is not null) return;
        Turn(null);
        _pageNumber++;
        Say(AddPanel("Einen Moment"), what);
        _page.AddChild(_slip);
        Arrange();
        _afterWork = done;
        _workFailed = why =>
        {
            failed();
            ShowMessage(why);
        };
        _work = Task.Run(act);
    }

    /// <summary>Läuft gerade etwas mit einer Welt? Dann bleibt das Spiel so lange offen.</summary>
    public bool Working => _work is { IsCompleted: false };

    private void FollowWork()
    {
        if (_work is not { IsCompleted: true } work) return;
        _work = null;
        if (work.Exception?.GetBaseException() is { } e) _workFailed!(WorldFiles.IsDiskFull(e) ? "Die Platte ist voll." : e.Message);
        else _afterWork!();
    }
}
