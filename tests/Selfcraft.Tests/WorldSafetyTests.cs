using System.Reflection;
using System.Text;
using System.Text.Json;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Spielstand auf der Platte: unlesbare Dateien, Sicherungen, Wiederherstellen, Abstürze und volle Platte mittendrin, Kopieren und Umbenennen.</summary>
public static class WorldSafetyTests
{
    private const long Seed = 4711;

    internal static void InFolder(Action<string> body)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Directory.CreateDirectory(dir);
            body(dir);
        }
        finally
        {
            WorldFiles.StepForTest = null;
            WorldFiles.NoLinksForTest = false;
            try { Directory.Delete(dir, true); } catch { /* egal */ }
        }
    }

    /// <summary>Eine Welt mit jeder Datei, die es gibt; <paramref name="stand"/> steht in jeder, damit man die Stände unterscheidet.</summary>
    private static WorldStorage Build(string world, int stand)
    {
        var s = new WorldStorage(world);
        s.SaveInfo(new WorldInfo { Name = "Stand " + stand, Seed = Seed, Created = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), LastPlayed = new DateTime(2026, 1, stand, 0, 0, 0, DateTimeKind.Utc) });
        foreach (var save in Saves()) save.Invoke(s, [Filled(save.GetParameters()[0].ParameterType, stand)]);
        for (int x = 0; x < 3; x++)
        {
            var chunk = new Chunk(new ChunkPos(x, 1, 0));
            for (int i = 0; i < 200; i++) chunk.Set(i % 32, i / 32, x, (ushort)(i % 2 + 1));
            if (x == 0) chunk.Set(5, 20, 5, (ushort)(stand + 1)); // nur dieser ändert sich
            if (x == 0 || !File.Exists(Path.Combine(world, "chunks", $"{x}.1.0.chunk"))) s.SaveChunk(chunk); // das Spiel schreibt nur Geändertes
        }
        s.SaveChunk(new Chunk(new ChunkPos(9, 1, 0)));
        s.SavePlayer("Anna", new PlayerData { X = stand, Y = 70 });
        s.SaveFar(1, 2, Far(stand));
        return s;
    }

    private static byte[] Far(int stand)
    {
        var far = new FarBuilt();
        far.Put(32, 64, [.. Enumerable.Range(0, 40).Select(i => new BuiltCell((byte)i, (byte)stand, 1, 0, 0, 3, 3, 0))], [], []);
        return far.TakeDirty().Single().Data;
    }

    /// <summary>Alle Speicher-Methoden mit einer Liste oder einem Satz Daten; was dazukommt, prüft der Test von selbst mit.</summary>
    private static IEnumerable<MethodInfo> Saves() => typeof(WorldStorage).GetMethods(BindingFlags.Public | BindingFlags.Instance)
        .Where(m => m.Name.StartsWith("Save", StringComparison.Ordinal) && m.GetParameters().Length == 1 && m.Name is not ("SaveInfo" or "SaveChunk"));

    private static IEnumerable<MethodInfo> Loads() => typeof(WorldStorage).GetMethods(BindingFlags.Public | BindingFlags.Instance)
        .Where(m => m.Name.StartsWith("Load", StringComparison.Ordinal) && m.GetParameters().Length == 0 && m.Name != "LoadInfo");

    private static object Filled(Type type, int stand)
    {
        if (type == typeof(Dictionary<string, JsonElement>)) return new Dictionary<string, JsonElement> { ["probe"] = JsonSerializer.SerializeToElement(stand) };
        if (type == typeof(List<double[]>)) return new List<double[]> { new double[] { stand, 1, 2, 3 } };
        var made = Activator.CreateInstance(type)!;
        if (made is System.Collections.IList list)
            for (int i = 0; i < stand; i++) list.Add(Activator.CreateInstance(type.GetGenericArguments()[0])); // je Stand verschieden viele
        return made;
    }

    private static void LoadAll(string world)
    {
        var s = new WorldStorage(world);
        s.LoadInfo();
        foreach (var load in Loads()) load.Invoke(s, []);
        for (int x = 0; x < 3; x++) s.LoadChunk(new ChunkPos(x, 1, 0));
        s.LoadChunk(new ChunkPos(9, 1, 0));
        s.LoadPlayer("Anna");
        try { s.LoadFar(1, 2); } catch (InvalidDataException) { }
    }

    /// <summary>Der Inhalt einer Welt oder Sicherung, ohne das Beiwerk der Sicherungen.</summary>
    private static Dictionary<string, string> Content(string folder) => WorldFiles.Of(folder)
        .Where(f => f.Key is not ("stand.json" or WorldFiles.Lineage))
        .ToDictionary(f => f.Key, f => Convert.ToHexString(File.ReadAllBytes(f.Value.FullName)));

    private static bool Same(Dictionary<string, string> a, Dictionary<string, string> b) => a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var v) && v == kv.Value);

    private static readonly (string Name, Func<byte[], byte[]> Break)[] Damages =
    [
        ("leer", _ => []),
        ("abgeschnitten", d => d[..(d.Length / 2)]),
        ("Müll", d => [.. Enumerable.Range(0, System.Math.Max(40, d.Length)).Select(i => (byte)(i * 73 + 19))]),
        ("Nullen", d => new byte[System.Math.Max(4, d.Length)]),
    ];

    private static void InWorld(int stand, Action<string> body) => InFolder(dir =>
    {
        string world = Path.Combine(dir, "welt");
        Build(world, stand);
        body(world);
    });

    // ---------------- Unlesbare Dateien ----------------

    [Test]
    public static void Jede_kaputte_Datei_kommt_aus_der_Sicherung() => InWorld(3, world =>
    {
        WorldBackups.Create(world, BackupReason.Opened);
        var good = Content(world);
        Assert.True(good.Count >= 24, $"jede Dateiart ist da ({good.Count})");
        Assert.Equal(Saves().Count(), Loads().Count(), "zu jeder Datei gibt es Laden und Speichern");
        foreach (string file in good.Keys)
            foreach (var (name, damage) in Damages)
            {
                string path = Path.Combine(world, file);
                byte[] broken = damage(File.ReadAllBytes(path));
                File.WriteAllBytes(path + ".neu", broken); // wie das Spiel: ersetzen, nie hineinschreiben
                File.Move(path + ".neu", path, true);
                int kept = Kept(world, broken);
                LoadAll(world);
                Assert.True(Same(good, Content(world)), $"{file}, {name}: steht wieder so da wie in der Sicherung");
                Assert.Equal(kept + 1, Kept(world, broken), $"{file}, {name}: das Kaputte ist aufgehoben");
                var note = WorldStorage.NotesOf(world)[^1];
                Assert.True(note.File == file.Replace('\\', '/') && note.From is not null, $"{file}, {name}: gemeldet ist {note.File}");
            }
    });

    private static int Kept(string world, byte[] data)
    {
        string folder = Path.Combine(world, WorldFiles.Broken);
        return Directory.Exists(folder) ? Directory.GetFiles(folder).Count(f => Path.GetFileName(f) != "meldungen.json" && File.ReadAllBytes(f).AsSpan().SequenceEqual(data)) : 0;
    }

    [Test]
    public static void Ohne_Sicherung_wird_Kaputtes_beiseitegelegt_und_nie_ueberschrieben() => InWorld(3, world =>
    {
        foreach (string file in Content(world).Keys.Where(f => f != "world.json"))
        {
            string path = Path.Combine(world, file);
            byte[] broken = Encoding.UTF8.GetBytes("kaputt " + file);
            File.WriteAllBytes(path, broken);
            LoadAll(world);
            Assert.True(!File.Exists(path), $"{file}: weg vom alten Platz");
            Build(world, 5); // das nächste Speichern
            Assert.Equal(1, Kept(world, broken), $"{file}: das Kaputte gibt es noch");
        }
    });

    [Test]
    public static void Ohne_Grunddaten_entsteht_keine_neue_Welt() => InWorld(3, world =>
    {
        string path = Path.Combine(world, "world.json");
        foreach (string text in new[] { "", "{", "null", "{}" })
        {
            File.WriteAllText(path, text);
            var before = Content(world);
            Throws<InvalidDataException>(() => new WorldStorage(world).LoadInfo(), $"„{text}“ ohne Sicherung");
            Throws<InvalidDataException>(() => new GameServer(new ServerOptions { WorldDirectory = world, Port = 0, BindAddress = System.Net.IPAddress.Loopback }).Start(), "der Server startet nicht");
            Assert.True(Same(before, Content(world)), "nichts ist verändert");
        }
        File.Delete(path);
        Throws<InvalidDataException>(() => new WorldStorage(world).LoadInfo(), "world.json fehlt, Gelände ist da");
        Assert.True(WorldEntry.Look(world) is { Damaged: true, Info: null }, "die Liste zeigt sie als beschädigt");

        Build(world, 3);
        WorldBackups.Create(world, BackupReason.Opened);
        File.Delete(path);
        Assert.True(WorldEntry.Look(world) is { Damaged: true, Info.Name: "Stand 3" } && !File.Exists(path), "Ansehen verändert nichts");
        Assert.Equal(Seed, new WorldStorage(world).LoadInfo()!.Seed, "Startzahl aus der Sicherung");
    });

    [Test]
    public static void Die_juengste_lesbare_Sicherung_gilt() => InWorld(1, world =>
    {
        var old = WorldBackups.Create(world, BackupReason.Opened)!;
        Build(world, 2);
        var young = WorldBackups.Create(world, BackupReason.Running)!;
        File.WriteAllText(Path.Combine(world, "items.json"), "[");
        Assert.Equal(2, new WorldStorage(world).LoadItems().Count, "aus der jüngeren");
        File.WriteAllText(Path.Combine(young.Directory, "items.json"), "[");
        File.WriteAllText(Path.Combine(world, "items.json"), "[");
        var s = new WorldStorage(world);
        Assert.Equal(1, s.LoadItems().Count, "aus der älteren, wenn die jüngere selbst kaputt ist");
        Assert.True(System.Math.Abs((s.Notes.Single().From!.Value - old.Time).TotalSeconds) < 1, "und so steht es in der Meldung");
        Assert.True(SafetyTexts.Of(s.Notes).Contains(SafetyTexts.Time(old.Time)), "lesbar mit Datum");
    });

    [Test]
    public static void Festgehaltene_Datei_gilt_nicht_als_kaputt() => InWorld(3, world =>
    {
        WorldBackups.Create(world, BackupReason.Opened);
        var s = new WorldStorage(world);
        using (new FileStream(Path.Combine(world, "items.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Throws<WorldFileBusyException>(() => s.LoadItems(), "jemand hält sie fest");
        Assert.Equal(3, s.LoadItems().Count, "danach ganz gewöhnlich");
        Assert.Equal(0, s.Notes.Length, "nichts zu melden");
    });

    // ---------------- Sicherungen ----------------

    [Test]
    public static void Sicherung_bleibt_wie_sie_war_und_teilt_unveraendertes_Land()
    {
        foreach (bool links in new[] { true, false })
            InWorld(1, world =>
            {
                WorldFiles.NoLinksForTest = !links;
                var first = Content(world);
                var a = WorldBackups.Create(world, BackupReason.Opened)!;
                Assert.Equal(links, a.Linked, "verknüpft");
                Build(world, 2);
                var second = Content(world);
                var b = WorldBackups.Create(world, BackupReason.Running)!;
                Build(world, 3);
                Assert.True(Same(first, Content(a.Directory)), "die erste ist unverändert");
                Assert.True(Same(second, Content(b.Directory)), "die zweite ist unverändert");
                Assert.True(!Same(first, second), "beide Stände unterscheiden sich");
                var size = WorldEntry.Measure(world);
                long full = WorldFiles.Of(a.Directory).Sum(f => f.Value.Length) + WorldFiles.Of(b.Directory).Sum(f => f.Value.Length);
                Assert.True(links ? size.Backups < full : size.Backups == full, $"Größe {size.Backups} von {full}");
            });
    }

    [Test]
    public static void Kaputtes_kommt_nicht_in_die_Sicherung() => InWorld(2, world =>
    {
        WorldBackups.Create(world, BackupReason.Opened);
        string items = File.ReadAllText(Path.Combine(world, "items.json"));
        File.WriteAllText(Path.Combine(world, "items.json"), "Schrott");
        var b = WorldBackups.Create(world, BackupReason.Running)!;
        Assert.Equal(items, File.ReadAllText(Path.Combine(b.Directory, "items.json")), "an seiner Stelle steht die letzte gute Fassung");
        Assert.Equal("Schrott", File.ReadAllText(Path.Combine(world, "items.json")), "der Stand selbst bleibt, bis ihn jemand lädt");
    });

    [Test]
    public static void Ausduennen_behaelt_juengste_aelteste_und_weit_gestreute() => InFolder(dir =>
    {
        var now = new DateTime(2026, 6, 30, 12, 0, 0, DateTimeKind.Utc);
        List<WorldBackup> all = [];
        for (int hour = 24 * 30; hour >= 0; hour--) // ein Monat, jede Stunde eine
        {
            var time = now.AddHours(-hour);
            all.Insert(0, new WorldBackup(time.ToString("s"), time, hour == 5 ? BackupReason.BeforeRestore : BackupReason.Running, 1, true));
            while (all.Count > 10) all.Remove(WorldBackups.Needless(all, time, [])!);
        }
        Assert.Equal(now, all[0].Time, "die jüngste");
        Assert.True((now - all[^1].Time).TotalDays > 25, $"die älteste ist {(now - all[^1].Time).TotalDays:0.0} Tage alt");
        Assert.True(all.Count(b => now - b.Time < TimeSpan.FromHours(12)) >= 3, "mehrere von heute");
        Assert.True(all.Count(b => (now - b.Time).TotalDays is > 1 and < 20) >= 2, "einige dazwischen: " + string.Join(", ", all.Select(b => $"{(now - b.Time).TotalHours:0}")));
        Assert.True(all.Any(b => b.Reason == BackupReason.BeforeRestore), "der Stand vor dem Wiederherstellen bleibt");
    });

    // ---------------- Wiederherstellen ----------------

    [Test]
    public static void Wiederherstellen_und_wieder_zurueck() => InWorld(1, world =>
    {
        var first = Content(world);
        var a = WorldBackups.Create(world, BackupReason.Opened)!;
        Build(world, 2);
        new WorldStorage(world).SavePlayer("Bert", new PlayerData()); // gibt es in der Sicherung nicht
        var second = Content(world);
        var before = WorldBackups.Restore(world, a);
        Assert.True(Same(first, Content(world)), "der alte Stand steht da, Bert ist weg");
        Assert.True(Same(second, Content(before.Directory)), "der ersetzte ist gesichert");
        Assert.True(!WorldBackups.IsRestoring(world), "fertig");

        // Kaputtes kommt jetzt aus der Vorgeschichte dieses Stands, nicht aus dem verworfenen
        File.WriteAllText(Path.Combine(world, "items.json"), "");
        Assert.Equal(1, new WorldStorage(world).LoadItems().Count, "aus dem passenden Stand");

        WorldBackups.Restore(world, before);
        Assert.True(Same(second, Content(world)), "und wieder vor");
        Build(world, 4);
        Assert.True(Same(second, Content(before.Directory)), "Weiterspielen verändert die Sicherung nicht");
    });

    [Test]
    public static void Absturz_bei_jedem_Schritt_der_Sicherung() => InWorld(1, world =>
    {
        WorldBackups.Create(world, BackupReason.Opened);
        Build(world, 2);
        var now = Content(world);
        int steps = CrashEverywhere(world, () => WorldBackups.Create(world, BackupReason.Running), step =>
        {
            Assert.True(Same(now, Content(world)), $"Schritt {step}: der Stand ist unberührt");
            Assert.Equal(1, WorldBackups.List(world).Count, $"Schritt {step}: keine halbe Sicherung");
        });
        Assert.True(steps > 20, $"{steps} Schritte");
        Assert.True(Same(now, Content(WorldBackups.List(world)[0].Directory)), "ungestört entsteht sie ganz");

        // so sieht es nach einem Stromausfall aus: Niemand hat aufgeräumt
        string part = Path.Combine(world, WorldFiles.Backups, "2026-01-01_00-00-00" + WorldFiles.Part);
        Directory.CreateDirectory(part);
        File.WriteAllText(Path.Combine(part, "world.json"), "{");
        File.WriteAllText(Path.Combine(world, "items.json" + WorldFiles.Temp), "[halb");
        Assert.Equal(2, WorldBackups.List(world).Count, "Angefangenes zählt nicht");
        WorldBackups.Clean(world);
        Assert.True(!Directory.Exists(part), "und kommt weg");
        Assert.Equal(2, new WorldStorage(world).LoadItems().Count, "eine halbe Hilfsdatei stört nicht");
    });

    [Test]
    public static void Absturz_bei_jedem_Schritt_des_Wiederherstellens() => InFolder(dir =>
    {
        string world = Path.Combine(dir, "welt");
        Dictionary<string, string> first = [], second = [];
        WorldBackup a = null!;
        void Fresh()
        {
            if (Directory.Exists(world)) Directory.Delete(world, true);
            Build(world, 1);
            first = Content(world);
            a = WorldBackups.Create(world, BackupReason.Opened)!;
            Build(world, 2);
            new WorldStorage(world).SavePlayer("Bert", new PlayerData());
            second = Content(world);
        }
        Fresh();
        int old = 0, done = 0;
        CrashEverywhere(world, () => WorldBackups.Restore(world, a), step =>
        {
            bool begun = WorldBackups.IsRestoring(world);
            if (begun) CrashEverywhere(world, () => WorldBackups.FinishRestore(world), _ => { }, most: 5); // stürzt auch beim Fortsetzen ab
            WorldBackups.FinishRestore(world);
            var now = Content(world);
            Assert.True(Same(begun ? first : second, now), $"Schritt {step}: ganz der eine oder ganz der andere Stand");
            Assert.True(!begun || WorldBackups.List(world).Any(b => b.Reason == BackupReason.BeforeRestore && Same(second, Content(b.Directory))), $"Schritt {step}: der ersetzte Stand ist gesichert");
            if (begun) done++;
            else old++;
            Fresh();
        });
        Assert.True(old > 20 && done > 20, $"Abstürze davor {old}, mittendrin {done}");
    });

    /// <summary>Führt <paramref name="act"/> immer wieder aus und lässt es beim ersten, zweiten, dritten … Schritt auf der Platte abbrechen, bis es durchläuft.</summary>
    private static int CrashEverywhere(string world, Action act, Action<int> after, int most = int.MaxValue)
    {
        for (int n = 0; n < most; n++)
        {
            int left = n;
            bool crashed = false;
            WorldFiles.StepForTest = path =>
            {
                if (!path.StartsWith(world, StringComparison.OrdinalIgnoreCase) || crashed || left-- > 0) return;
                crashed = true;
                throw new IOException("Absturz", unchecked((int)0x80070070));
            };
            try { act(); }
            catch (IOException) when (crashed) { }
            WorldFiles.StepForTest = null;
            if (!crashed) return n;
            after(n);
        }
        return most;
    }

    [Test]
    public static void Kaputte_Sicherung_laesst_sich_nicht_einspielen() => InWorld(1, world =>
    {
        var a = WorldBackups.Create(world, BackupReason.Opened)!;
        Build(world, 2);
        var now = Content(world);
        File.Delete(Path.Combine(a.Directory, "items.json"));
        Throws<InvalidDataException>(() => WorldBackups.Restore(world, a), "unvollständig");
        File.WriteAllText(Path.Combine(a.Directory, "world.json"), "");
        Throws<InvalidDataException>(() => WorldBackups.Restore(world, a), "ohne Grunddaten");
        Assert.True(Same(now, Content(world)), "der Stand ist unberührt");
        using (WorldLock.Take(world))
            Throws<WorldBusyException>(() => WorldBackups.Restore(world, a), "die Welt ist offen");
    });

    // ---------------- Schreiben im Hintergrund ----------------

    [Test]
    public static void Volle_Platte_verliert_nichts() => InWorld(1, world =>
    {
        var before = Content(world);
        var s = new WorldStorage(world);
        List<string> log = [];
        s.Log = line => { lock (log) log.Add(line); };
        s.WriteBehind();
        WorldFiles.StepForTest = path =>
        {
            if (path.StartsWith(world, StringComparison.OrdinalIgnoreCase)) throw new IOException("voll", unchecked((int)0x80070070));
        };
        var chunk = new Chunk(new ChunkPos(0, 1, 0));
        chunk.Set(1, 1, 1, 77);
        s.SaveChunk(chunk);
        s.SavePlayer("Anna", new PlayerData { X = 99 });
        s.SavePlayer("Neu", new PlayerData { X = 5 });
        Assert.True(!s.Drain(TimeSpan.FromSeconds(10)), "es fehlt noch etwas");
        Assert.Equal("Die Platte ist voll.", s.Trouble, "und es sagt, warum");
        Assert.True(Same(before, Content(world)), "auf der Platte steht der alte Stand, heil");
        Assert.Equal((ushort)77, s.LoadChunk(new ChunkPos(0, 1, 0))!.Get(1, 1, 1), "gelesen wird der neue");
        Assert.True(s.LoadPlayer("Neu") is { X: 5 } && s.LoadPlayer("Anna") is { X: 99 }, "auch die Spieler");
        s.Backup(BackupReason.Running, 5);
        s.Drain(TimeSpan.FromSeconds(10));
        Assert.Equal(0, WorldBackups.List(world).Count, "solange gibt es keine Sicherung");

        WorldFiles.StepForTest = null;
        Assert.True(s.Drain(TimeSpan.FromSeconds(10)) && s.Trouble is null, "mit Platz kommt alles nach");
        Assert.True(s.Close(TimeSpan.FromSeconds(10)), "geschlossen");
        Assert.Equal((ushort)77, new WorldStorage(world).LoadChunk(new ChunkPos(0, 1, 0))!.Get(1, 1, 1), "steht auf der Platte");
        lock (log) Assert.True(log.Count(l => l.Contains("Platte ist voll")) == 1 && log.Any(l => l.Contains("wieder gespeichert")), "Protokoll: " + string.Join(" | ", log));
    });

    [Test]
    public static void Sicherung_enthaelt_genau_was_davor_gespeichert_war() => InWorld(1, world =>
    {
        var s = new WorldStorage(world);
        s.WriteBehind();
        for (int i = 1; i <= 5; i++)
        {
            s.SavePlayer("Anna", new PlayerData { X = i * 10 });
            s.Backup(BackupReason.Running, 50);
            s.SavePlayer("Anna", new PlayerData { X = i * 10 + 1 });
        }
        Assert.True(s.Close(TimeSpan.FromSeconds(30)) || s.Trouble is null, "geschlossen");
        var stands = WorldBackups.List(world).Select(b => JsonSerializer.Deserialize<PlayerData>(File.ReadAllText(Path.Combine(b.Directory, "players", "anna.json")))!.X).ToList();
        Assert.True(stands.All(x => x % 10 == 0), "nie der Stand danach: " + string.Join(", ", stands));
        Assert.True(new WorldStorage(world).LoadPlayer("Anna") is { X: 51 }, "das Letzte steht auf der Platte");
    });

    // ---------------- Weltliste ----------------

    [Test]
    public static void Geaendertes_mit_gleicher_Zeit_und_Laenge_kommt_in_die_Sicherung() => InWorld(1, world =>
    {
        string path = Path.Combine(world, "players", "Anna.json");
        if (!File.Exists(path)) path = Directory.GetFiles(Path.Combine(world, "players")).Single();
        var time = File.GetLastWriteTimeUtc(path);
        long length = new FileInfo(path).Length;
        WorldBackups.Create(world, BackupReason.Opened);
        new WorldStorage(world).SavePlayer("Anna", new PlayerData { X = 2, Y = 70 });
        File.SetLastWriteTimeUtc(path, time); // wie auf einer Platte, die Zeiten nur auf zwei Sekunden genau führt
        Assert.Equal(length, new FileInfo(path).Length, "gleich lang");
        var second = WorldBackups.Create(world, BackupReason.Running)!;
        Assert.Equal(2.0, new WorldStorage(second.Directory).LoadPlayer("Anna")!.X, "die Sicherung hat den neuen Stand");
    });

    [Test]
    public static void Wer_hinaus_will_wartet_nicht_auf_die_Sicherung() => InWorld(1, world =>
    {
        var s = new WorldStorage(world);
        s.WriteBehind();
        using var inside = new ManualResetEventSlim();
        WorldFiles.StepForTest = path =>
        {
            if (!path.Contains(WorldFiles.Backups, StringComparison.Ordinal)) return;
            inside.Set();
            SpinWait.SpinUntil(() => s.Hurry, 20000); // eine sehr langsame Platte
        };
        s.Backup(BackupReason.Running, 10);
        Assert.True(inside.Wait(10000), "die Sicherung läuft");
        s.SavePlayer("Anna", new PlayerData { X = 77, Y = 70 });
        s.Hurry = true;
        Assert.True(s.Drain(TimeSpan.FromSeconds(10)), "alles ist gespeichert");
        Assert.Equal(0, WorldBackups.List(world).Count, "die Sicherung brach ab");
        Assert.Equal(77.0, new WorldStorage(world).LoadPlayer("Anna")!.X, "der Stand steht auf der Platte");
        WorldFiles.StepForTest = null;
        s.Hurry = false; // er blieb doch
        s.Backup(BackupReason.Running, 10);
        Assert.True(s.Drain(TimeSpan.FromSeconds(30)), "die nächste läuft durch");
        Assert.Equal(1, WorldBackups.List(world).Count, "und steht da");
        s.Close(TimeSpan.FromSeconds(10));
    });

    [Test]
    public static void Umbenennen_und_Kopieren() => InWorld(2, world =>
    {
        WorldBackups.Create(world, BackupReason.Opened);
        string path = Path.Combine(world, "world.json");
        File.WriteAllText(path, File.ReadAllText(path).Insert(1, "\"AusDerZukunft\": 7,"));
        string key = new WorldStorage(world).LoadInfo()!.MapKey();
        WorldEntry.Rename(world, "  Seehof ");
        var info = new WorldStorage(world).LoadInfo()!;
        Assert.True(info.Name == "Seehof" && info.Seed == Seed && info.MapKey() == key, "nur der Name ist neu");
        Assert.True(File.ReadAllText(path).Contains("AusDerZukunft"), "Unbekanntes bleibt");
        Throws<ArgumentException>(() => WorldEntry.Rename(world, " "), "leerer Name");

        var before = Content(world);
        string target = Path.Combine(Path.GetDirectoryName(world)!, "zweite");
        var copy = WorldEntry.Copy(world, target, "Seehof 2");
        Assert.True(copy.Name == "Seehof 2" && copy.Seed == Seed && copy.MapKey() != key, "eigene Karte, gleiches Land");
        Assert.True(Same(before, Content(world)), "das Vorbild ist unberührt");
        Assert.Equal(0, WorldBackups.List(target).Count, "ohne Sicherungen");
        before.Remove("world.json");
        var made = Content(target);
        made.Remove("world.json");
        Assert.True(Same(before, made), "sonst gleich");
        Build(target, 5);
        Assert.Equal(2, new WorldStorage(world).LoadItems().Count, "die Kopie hängt nicht am Vorbild");
        Assert.Equal(2, WorldEntry.All(Path.GetDirectoryName(world)!).Count, "beide stehen in der Liste");

        string third = Path.Combine(Path.GetDirectoryName(world)!, "dritte");
        CrashEverywhere(third, () => WorldEntry.Copy(world, third, "Drei"), step =>
            Assert.True(!Directory.Exists(third) && WorldEntry.All(Path.GetDirectoryName(world)!).Count == 2, $"Schritt {step}: keine halbe Kopie"));
        Assert.Equal("Seehof 3", WorldEntry.FreeName("Seehof", ["seehof", "Seehof 2"]), "freier Name");
    });

    [Test]
    public static void Papierkorb_wird_vorher_geprueft()
    {
        if (!OperatingSystem.IsWindows()) return;
        Assert.Equal("Dieses Laufwerk hat keinen Papierkorb.", RecycleBin.Refusal(@"\\server\freigabe\welt", 1), "Netzlaufwerk");
    }

    internal static void Throws<T>(Action act, string what) where T : Exception
    {
        try { act(); }
        catch (T) { return; }
        throw new Exception($"{what}: Hier hätte {typeof(T).Name} kommen müssen");
    }
}
