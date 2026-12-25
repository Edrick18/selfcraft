using System.Diagnostics;
using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Karte: was sie sich merkt, wie sie es ablegt, was sie kostet und was die Welt erlaubt.</summary>
public static class MapTests
{
    private const int S = WorldConstants.ChunkSize;

    private static string TempFolder(string what) => Path.Combine(Path.GetTempPath(), $"selfcraft-karte-{what}-" + Guid.NewGuid().ToString("N")[..8]);

    /// <summary>Eine Chunk-Säule: Stein bis 100, darauf Erde und Gras (oberster Block 104), sonst Luft.</summary>
    private static ChunkMap Meadow(params (int Cx, int Cz)[] columns)
    {
        var world = new ChunkMap();
        foreach (var (cx, cz) in columns)
            for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
            {
                var chunk = new Chunk(new ChunkPos(cx, cy, cz), cy < 3 ? BlockIds.Stone : BlockIds.Air);
                if (cy == 3)
                    for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++)
                    for (int y = 0; y <= 104 - 96; y++) chunk.Set(x, y, z, y == 8 ? BlockIds.Grass : y > 4 ? BlockIds.Dirt : BlockIds.Stone);
                world.PutChunk(chunk);
            }
        return world;
    }

    private static MapColumn Look(ChunkMap world, int x, int z)
    {
        var layers = new Chunk?[WorldConstants.ChunkColumnHeight];
        for (int cy = 0; cy < layers.Length; cy++) layers[cy] = world.GetChunk(new ChunkPos(x >> 5, cy, z >> 5));
        var columns = new MapColumn[S * S];
        MapGround.Read(layers, columns);
        return columns[(z & 31) * S + (x & 31)];
    }

    // ---------------- Der oberste Block ----------------

    [Test]
    public static void TheMapShowsWhatIsSeenFromAbove()
    {
        var world = Meadow((0, 0));
        Assert.Equal(new MapColumn(BlockIds.Grass, 104, 104), Look(world, 3, 3), "Wiese");

        world.SetBlock(new BlockPos(3, 105, 3), BlockIds.TallGrass);
        world.SetBlock(new BlockPos(4, 105, 3), BlockIds.LooseStones);
        world.SetBlock(new BlockPos(5, 105, 3), BlockIds.Torch);
        for (int x = 3; x <= 5; x++) Assert.Equal(new MapColumn(BlockIds.Grass, 104, 104), Look(world, x, 3), "Halme, Steine und Fackeln zählen nicht");

        // Baum: oben Laub, darunter Stamm; der Boden unter der Krone bleibt bekannt
        for (int y = 105; y < 109; y++) world.SetBlock(new BlockPos(8, y, 8), BlockIds.Log);
        world.SetBlock(new BlockPos(8, 109, 8), BlockIds.Leaves);
        world.SetBlock(new BlockPos(9, 108, 8), BlockIds.PineLeaves);
        Assert.Equal(new MapColumn(BlockIds.Leaves, 109, 104), Look(world, 8, 8), "Krone über dem Stamm");
        Assert.Equal(MapKind.Leafy, MapGround.KindOf(Look(world, 8, 8).Block), "Laubwald");
        Assert.Equal(MapKind.Needles, MapGround.KindOf(Look(world, 9, 8).Block), "Nadelwald");

        // Dach: Gebautes verdeckt, was darunter liegt
        world.SetBlock(new BlockPos(12, 110, 12), BlockIds.Planks);
        Assert.Equal(new MapColumn(BlockIds.Planks, 110, 110), Look(world, 12, 12), "Dach");
        Assert.Equal(MapKind.Built, MapGround.KindOf(BlockIds.Planks), "Gebautes");

        // Schnee macht weiß, aber nicht höher; ein verschneiter Baum bleibt Wald
        world.SetBlock(new BlockPos(20, 105, 20), BlockIds.SnowLayer);
        world.SetBlock(new BlockPos(8, 110, 8), BlockIds.SnowLayer);
        var snow = Look(world, 20, 20);
        Assert.Equal(new MapColumn(BlockIds.Grass | MapGround.Snowy, 104, 104), snow, "Schnee auf der Wiese");
        Assert.Equal(MapKind.Snow, MapGround.KindOf(snow.Block), "Schnee");
        Assert.Equal(MapKind.Leafy, MapGround.KindOf(Look(world, 8, 8).Block), "verschneiter Baum");
    }

    [Test]
    public static void WaterHasADepthAndDeepWaterIsDarker()
    {
        var world = Meadow((0, 0));
        void Pond(int x, int depth)
        {
            for (int y = 104; y > 104 - depth; y--) world.SetBlock(new BlockPos(x, y, 5), BlockIds.Water);
        }
        Pond(1, 1);
        Pond(2, 12);
        Assert.Equal(new MapColumn(BlockIds.Water, 104, 103), Look(world, 1, 5), "flach");
        Assert.Equal(new MapColumn(BlockIds.Water, 104, 92), Look(world, 2, 5), "tief");
        int Light(int rgb) => (rgb >> 16) + (rgb >> 8 & 255) + (rgb & 255);
        int shallow = MapPalette.ColorOf(Look(world, 1, 5), 10, 0.5, 0), deep = MapPalette.ColorOf(Look(world, 2, 5), 10, 0.5, 0);
        Assert.True(Light(shallow) > Light(deep) + 120, $"flach {shallow:x6} heller als tief {deep:x6}");
        Assert.True((deep & 255) > (deep >> 16) + 40, $"tiefes Wasser ist blau ({deep:x6})");
        // Pflanzen im Wasser ändern den Spiegel nicht
        world.SetBlock(new BlockPos(1, 105, 5), BlockIds.TallGrass);
        Assert.Equal(new MapColumn(BlockIds.Water, 104, 103), Look(world, 1, 5), "Halm auf dem Wasser");
    }

    [Test]
    public static void CavesDoNotShowAndGrassTakesTheClimate()
    {
        var world = Meadow((0, 0));
        for (int y = 40; y < 60; y++) world.SetBlock(new BlockPos(6, y, 6), BlockIds.Air);
        Assert.Equal(new MapColumn(BlockIds.Grass, 104, 104), Look(world, 6, 6), "Höhle unter der Wiese");
        for (int y = 60; y <= 104; y++) world.SetBlock(new BlockPos(6, y, 6), BlockIds.Air);
        Assert.Equal(new MapColumn(BlockIds.Stone, 39, 39), Look(world, 6, 6), "offener Schacht bis auf seinen Grund");

        var grass = new MapColumn(BlockIds.Grass, 104, 104);
        // Roter Ton liegt in Flecken mitten in der Wiese: zu erkennen, ohne neben dem Grün zu schreien
        int clay = MapPalette.ColorOf(new MapColumn(BlockIds.RedClay, 104, 104), 10, 0.5, 0), redness = (clay >> 16) - (clay >> 8 & 255);
        Assert.True(redness is > 25 and < 55, $"roter Ton ist rötlich, aber gedämpft ({clay:x6})");
        int mild = MapPalette.ColorOf(grass, 10, 0.5, 0), steppe = MapPalette.ColorOf(grass, 24, 0.1, 0), jungle = MapPalette.ColorOf(grass, 27, 0.95, 0);
        Assert.True((steppe >> 16) > (mild >> 16) + 10, $"Steppe {steppe:x6} gelber als gemäßigt {mild:x6}");
        Assert.True((jungle >> 16) < (mild >> 16) - 10, $"Regenwald {jungle:x6} satter als gemäßigt {mild:x6}");
        Assert.True((mild >> 8 & 255) > (mild >> 16) && (mild >> 8 & 255) > (mild & 255), $"Gras ist grün ({mild:x6})");
    }

    // ---------------- Merken und Vergessen ----------------

    [Test]
    public static void OnlyWholeColumnsCountAndChangesShowUp()
    {
        string dir = TempFolder("aendern");
        try
        {
            using var store = new MapStore(dir);
            var world = Meadow((0, 0));
            world.RemoveChunk(new ChunkPos(0, 5, 0));
            Assert.True(!store.Learn(world, 0, 0), "oben fehlt noch ein Chunk: Er könnte ein Dach bringen");
            Assert.True(store.ColumnAt(3, 3) is null, "nichts erkundet");
            world.PutChunk(new Chunk(new ChunkPos(0, 5, 0)));
            Assert.True(store.Learn(world, 0, 0), "vollständig");
            Assert.Equal(BlockIds.Grass, store.ColumnAt(3, 3)!.Value.Block, "Wiese");
            Assert.True(store.ColumnAt(40, 3) is null, "der Nachbar-Chunk ist nicht erkundet");

            var key = new SheetKey(0, 0, 0);
            int stamp = store.StampOf(key);
            store.Learn(world, 0, 0);
            Assert.Equal(stamp, store.StampOf(key), "nichts Neues, das Bild bleibt gültig");

            var roof = new BlockPos(3, 110, 3);
            Assert.True(store.Concerns(roof), "über dem Boden: zu sehen");
            Assert.True(!store.Concerns(new BlockPos(3, 60, 3)), "Bergbau tief unter dem Boden: nicht zu sehen");
            Assert.True(store.Concerns(new BlockPos(3, 104, 3)), "der oberste Block selbst");
            world.SetBlock(roof, BlockIds.Planks);
            store.Learn(world, 0, 0);
            Assert.Equal(BlockIds.Planks, store.ColumnAt(3, 3)!.Value.Block, "gebaut");
            Assert.True(store.StampOf(key) != stamp, "das Bild ist veraltet");
            Assert.True(store.StampOf(new SheetKey(2, 0, 0)) != 0 && store.StampOf(new SheetKey(0, 5, 5)) == 0, "auch das grobe Bild, nicht das ferne");
            world.SetBlock(roof, BlockIds.Air);
            store.Learn(world, 0, 0);
            Assert.Equal(BlockIds.Grass, store.ColumnAt(3, 3)!.Value.Block, "wieder abgerissen");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void WhatWasExploredSurvivesARestart()
    {
        string dir = TempFolder("ablage");
        try
        {
            var world = Meadow((0, 0), (1, 0), (-1, -1));
            world.SetBlock(new BlockPos(9, 111, 9), BlockIds.Planks);
            world.SetBlock(new BlockPos(-5, 104, -5), BlockIds.Water);
            using (var store = new MapStore(dir))
            {
                store.Learn(world, 0, 0);
                store.Learn(world, -1, -1);
            }
            Assert.Equal(2, Directory.GetFiles(dir, "*.karte").Length, "je Kachel eine Datei");

            // zweite Sitzung: erkundet daneben, in derselben Kachel; das Alte darf dabei nicht verloren gehen
            using (var store = new MapStore(dir))
            {
                Assert.Equal(2, store.TilesOnDisk, "beim Öffnen gefunden");
                Assert.True(store.ColumnAt(9, 9) is null, "noch nichts geladen");
                store.Learn(world, 1, 0);
                store.WaitIdle();
                Assert.Equal(BlockIds.Planks, store.ColumnAt(9, 9)!.Value.Block, "das Alte kam dazu");
                Assert.Equal(BlockIds.Grass, store.ColumnAt(40, 9)!.Value.Block, "das Neue bleibt");
            }
            using (var store = new MapStore(dir))
            {
                var near = Build(store, new SheetKey(0, 0, 0));
                Assert.Equal(MapKind.Built, KindAt(near, 9, 9), "Bretter im Bild");
                Assert.Equal(MapKind.Land, KindAt(near, 40, 9), "Wiese im Bild");
                Assert.Equal(MapKind.Unknown, KindAt(near, 70, 9), "daneben unerkundet");
                Assert.Equal(MapKind.Water, KindAt(near, -5, -5), "der Rand zeigt die Nachbarkachel");
                Assert.Equal(new MapColumn(BlockIds.Planks, 111, 111), store.ColumnAt(9, 9), "Säule wie vorher");
                Assert.Equal(new MapColumn(BlockIds.Water, 104, 103), store.ColumnAt(-5, -5), "Wasser wie vorher");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void ABrokenFileCostsOnlyItsTile()
    {
        string dir = TempFolder("kaputt");
        try
        {
            var columns = Enumerable.Range(0, 5).Select(i => (i * 8, 0)).ToArray(); // fünf Kacheln nebeneinander
            var world = Meadow(columns);
            using (var store = new MapStore(dir))
                foreach (var (cx, cz) in columns) store.Learn(world, cx, cz);
            string File(int tile) => Path.Combine(dir, $"{tile}_0.karte");
            var whole = System.IO.File.ReadAllBytes(File(1));
            System.IO.File.WriteAllBytes(File(1), whole[..(whole.Length / 2)]); // abgeschnitten
            System.IO.File.WriteAllBytes(File(2), [.. Enumerable.Range(0, 500).Select(i => (byte)(i * 37))]); // Unsinn
            var flipped = System.IO.File.ReadAllBytes(File(3)); // ein falsches Byte, die Prüfsumme merkt es
            flipped[^1] ^= 0x55;
            System.IO.File.WriteAllBytes(File(3), flipped);
            System.IO.File.Delete(File(4));
            // ein falsches Byte an irgendeiner Stelle: entweder fällt es auf, oder es hat am Inhalt nichts geändert
            int noticed = 0;
            for (int at = 0; at < whole.Length; at += 7)
            {
                var bytes = (byte[])whole.Clone();
                bytes[at] ^= 0x55;
                try
                {
                    var tile = MapTile.Deserialize(1, 0, new MemoryStream(bytes));
                    Assert.True(tile.Explored == 1 && tile.At(256 + 5, 5) == new MapColumn(BlockIds.Grass, 104, 104), $"falsches Byte {at} blieb unbemerkt");
                }
                catch (Exception e) when (e is IOException or InvalidDataException) { noticed++; }
            }
            Assert.True(noticed > whole.Length / 7 / 3, $"{noticed} von {whole.Length / 7} falschen Bytes bemerkt");
            System.IO.File.WriteAllText(Path.Combine(dir, "liesmich.karte"), "kein Kachelname");

            using (var store = new MapStore(dir))
            {
                MapKind First(int tile) => KindAt(Build(store, new SheetKey(0, tile, 0)), tile * 256 + 5, 5);
                Assert.Equal(MapKind.Land, First(0), "die heile Kachel");
                for (int tile = 1; tile <= 4; tile++) Assert.Equal(MapKind.Unknown, First(tile), $"kaputte Kachel {tile} ist wieder unerkundet");
                Assert.Equal(3, store.Broken, "drei kaputte Dateien gemerkt");
                store.Learn(world, 8, 0); // noch einmal hingehen
            }
            using (var store = new MapStore(dir))
                Assert.Equal(MapKind.Land, KindAt(Build(store, new SheetKey(0, 1, 0)), 256 + 5, 5), "neu erkundet und wieder gespeichert");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void AFailedWriteIsTriedAgainAndNothingIsForgotten()
    {
        string dir = TempFolder("schreiben");
        try
        {
            // Wo die Datei hin soll, steht ein Ordner: Das Schreiben scheitert, bis er weg ist
            string blocked = Path.Combine(dir, "0_0.karte");
            Directory.CreateDirectory(blocked);
            var world = new HillWorld();
            MapColumn seen;
            using (var store = new MapStore(dir))
            {
                store.Learn(world, 0, 0);
                seen = store.ColumnAt(5, 5)!.Value;
                void Round(double seconds)
                {
                    store.Step(seconds);
                    for (int i = 0; i < MapStore.MaxTiles; i++) store.Step(0); // je Bild gehen nur wenige Kacheln hinaus
                    store.WaitIdle();
                }
                Round(MapStore.SaveSeconds);
                Assert.True(store.LastError is not null && store.FailedWrites == 1, $"der Fehler ist bemerkt ({store.FailedWrites}, {store.LastError})");
                Assert.Equal(1, store.Unsaved, "die Kachel gilt weiter als ungespeichert");
                Assert.Equal(0, store.TilesOnDisk, "und nicht als abgelegt");

                // gleich danach nicht noch einmal: der nächste Versuch hat Abstand
                Round(MapStore.SaveSeconds / 4);
                Assert.Equal(1, store.FailedWrites, "kein Dauerversuch");

                // so weit reisen, dass alte Kacheln aus dem Speicher müssen: Die ungespeicherte bleibt
                for (int tile = 1; tile <= MapStore.MaxTiles + 10; tile++) store.Learn(world, tile * MapTile.Chunks, 0);
                for (int i = 0; i < 3; i++) Round(MapStore.SaveSeconds);
                Assert.True(store.TilesInMemory <= MapStore.MaxTiles + 1, $"{store.TilesInMemory} Kacheln im Speicher");
                Assert.True(store.ColumnAt(MapTile.Size + 5, 5) is null, "eine gespeicherte alte Kachel ist gegangen");
                Assert.True(store.ColumnAt(5, 5) == seen, "die ungespeicherte ist noch da");
                Assert.True(store.FailedWrites >= 2, "inzwischen noch einmal versucht");

                Directory.Delete(blocked);
                Round(MapStore.MaxRetrySeconds);
                Round(MapStore.SaveSeconds);
                Assert.Equal(0, store.Unsaved, "jetzt gelingt es");
                Assert.True(File.Exists(blocked), "die Datei steht da");
            }
            using (var store = new MapStore(dir))
            {
                Build(store, new SheetKey(0, 0, 0));
                Assert.True(store.ColumnAt(5, 5) == seen, "und nach dem Neustart ist alles da");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void SavingAfterAJourneyIsSpreadOverManyFrames()
    {
        string dir = TempFolder("runde");
        try
        {
            using (var untouched = new MapStore(dir)) untouched.Step(MapStore.SaveSeconds);
            Assert.True(!Directory.Exists(dir), "wo nichts eingetragen wird, entsteht auch kein Ordner");

            var world = new HillWorld();
            using var store = new MapStore(dir);
            for (int tile = 0; tile < 20; tile++) store.Learn(world, tile * MapTile.Chunks, 0);
            store.Step(MapStore.SaveSeconds);
            store.WaitIdle();
            Assert.True(store.TilesOnDisk is >= 1 and <= 3, $"im ersten Bild nur wenige ({store.TilesOnDisk})");
            for (int i = 0; i < 20; i++) store.Step(0.01);
            store.WaitIdle();
            Assert.Equal(20, store.TilesOnDisk, "kurz darauf sind alle abgelegt");
            Assert.Equal(0, store.Unsaved, "und nichts steht mehr aus");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Test]
    public static void ALockedFileIsWrittenBeforeLeavingIfItOpensInTime()
    {
        string dir = TempFolder("gesperrt");
        try
        {
            var world = Meadow((0, 0), (1, 0));
            using (var store = new MapStore(dir)) store.Learn(world, 0, 0);
            string path = Path.Combine(dir, "0_0.karte");
            var store2 = new MapStore(dir);
            store2.Learn(world, 1, 0);
            store2.WaitIdle();
            Assert.True(store2.ColumnAt(5, 5) is not null && store2.ColumnAt(40, 5) is not null, "Altes und Neues beisammen");
            // ein Virenscanner etwa hält die Datei kurz fest, gerade beim Verlassen der Welt
            var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            var release = Task.Run(() => { Thread.Sleep(250); held.Dispose(); });
            store2.Dispose();
            release.Wait();
            Assert.True(store2.FailedWrites >= 1, "der erste Versuch ist gescheitert");
            using var store3 = new MapStore(dir);
            Build(store3, new SheetKey(0, 0, 0));
            Assert.True(store3.ColumnAt(5, 5) is not null && store3.ColumnAt(40, 5) is not null, "trotzdem gespeichert");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void AnyGarbageOnDiskStillLetsTheTileBeSavedAgain()
    {
        string dir = TempFolder("muell");
        try
        {
            var world = Meadow([.. Enumerable.Range(0, 40).Select(i => (i * 8, 0)), .. Enumerable.Range(0, 40).Select(i => (i * 8 + 1, 0))]);
            using (var store = new MapStore(dir))
                for (int i = 0; i < 40; i++) store.Learn(world, i * 8, 0);
            var rng = new Random(7);
            for (int i = 0; i < 40; i++)
            {
                string path = Path.Combine(dir, $"{i}_0.karte");
                var good = File.ReadAllBytes(path);
                byte[] bad;
                if (i < 10) rng.NextBytes(bad = new byte[rng.Next(1, 4000)]);                    // zufällige Bytes
                else if (i < 20) bad = good[..rng.Next(0, good.Length)];                          // abgeschnittenes Ende, auch ganz leer
                else if (i < 30) { bad = good; rng.NextBytes(bad.AsSpan(8, rng.Next(1, 200))); }  // richtiger Anfang, Unsinn dahinter
                else { bad = good; BitConverter.TryWriteBytes(bad.AsSpan(4), rng.Next(int.MinValue, int.MaxValue)); } // unsinnige Länge
                File.WriteAllBytes(path, bad);
            }
            // jede Kachel wieder betreten: Das Laden endet immer, und danach wird wieder gespeichert
            using (var store = new MapStore(dir))
            {
                for (int i = 0; i < 40; i++) store.Learn(world, i * 8 + 1, 0);
                store.WaitIdle();
                store.Step(MapStore.SaveSeconds);
                for (int i = 0; i < 40; i++) store.Step(0); // je Bild gehen nur wenige Kacheln hinaus
                store.WaitIdle();
                Assert.Equal(0, store.Unsaved, "keine Kachel wartet noch auf ihre alte Fassung");
            }
            using (var store = new MapStore(dir))
            {
                for (int i = 0; i < 40; i++) Build(store, new SheetKey(0, i, 0));
                for (int i = 0; i < 40; i++) Assert.True(store.ColumnAt(i * 256 + 40, 5) is not null, $"Kachel {i} ist wieder gespeichert");
                Assert.Equal(0, store.Broken, "und heil");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void AnUnexpectedErrorWhileLoadingDoesNotBlockTheTile()
    {
        string dir = TempFolder("ausnahme");
        try
        {
            var world = Meadow((0, 0), (1, 0));
            using (var store = new MapStore(dir)) store.Learn(world, 0, 0);
            using (var store = new MapStore(dir) { ReadFault = () => throw new OverflowException("verdrehte Datei") })
            {
                store.Learn(world, 1, 0);
                store.WaitIdle();
                Assert.Equal(1, store.Broken, "als kaputt gemerkt");
                store.Step(MapStore.SaveSeconds);
                store.WaitIdle();
                Assert.Equal(0, store.Unsaved, "und das neu Erkundete ist trotzdem gespeichert");
                Assert.True(Build(store, new SheetKey(0, 0, 0)).Empty == false, "auch Bilder gibt es noch");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void TheFolderNameOfAForeignServerStaysInside()
    {
        Assert.Equal("0123abcd", MapStore.FolderName("0123abcd"), "gewöhnliche Kennung");
        foreach (var evil in new[] { "../../saves", "..", "C:/Windows", "a/b", "", "con:" })
        {
            string name = MapStore.FolderName(evil);
            Assert.True(name.Length > 0 && name.All(char.IsAsciiLetterOrDigit), $"„{evil}“ → „{name}“");
        }
        Assert.True(MapStore.FolderName(new string('x', 5000)).Length <= 40, "Länge begrenzt");
    }

    // ---------------- Bilder ----------------

    private static MapSheet Build(MapStore store, SheetKey key)
    {
        store.Order([key]);
        store.WaitIdle();
        MapSheet? last = null;
        while (store.TryTake(out var sheet)) if (sheet.Key == key) last = sheet;
        Assert.True(last is not null, $"Bild {key} gebaut");
        return last!;
    }

    private static int PixelAt(MapSheet sheet, int wx, int wz)
    {
        int px = (wx - sheet.Key.X * sheet.Key.Span >> sheet.Key.Level) + MapSheet.Border, pz = (wz - sheet.Key.Z * sheet.Key.Span >> sheet.Key.Level) + MapSheet.Border;
        return (pz * MapSheet.Width + px) * 4;
    }

    private static MapKind KindAt(MapSheet sheet, int wx, int wz) => sheet.Empty ? MapKind.Unknown : (MapKind)(sheet.Pixels[PixelAt(sheet, wx, wz) + 2] >> 4);

    /// <summary>Ein Bild des Spiels: Diese Kartenbilder werden gebraucht; die neuesten Fassungen landen in <paramref name="shown"/>.</summary>
    private static void Frame(MapSheetPlan plan, Dictionary<SheetKey, MapSheet> shown, params SheetKey[] wanted)
    {
        for (int i = 0; i < wanted.Length; i++) plan.Want(wanted[i], i);
        foreach (var sheet in plan.Step(0.05, 2, key => shown.Remove(key))) shown[sheet.Key] = sheet;
    }

    /// <summary>Bilder des Spiels, bis alles auf dem neuesten Stand ist; erst nach vier Sekunden Spielzeit, dann darf jedes noch einmal neu gebaut werden.</summary>
    private static void Settle(MapStore store, MapSheetPlan plan, Dictionary<SheetKey, MapSheet> shown, params SheetKey[] wanted)
    {
        for (int i = 0; i < 400; i++)
        {
            store.Step(0.05);
            Frame(plan, shown, wanted);
            store.WaitIdle();
            if (i > 80 && plan.Complete) return;
        }
        Assert.True(false, "die Kartenbilder werden nie fertig");
    }

    [Test]
    public static void AChangeWhileTheSheetIsBuiltStillReachesTheMap()
    {
        string dir = TempFolder("unterdessen");
        try
        {
            using var read = new ManualResetEventSlim();
            using var go = new ManualResetEventSlim();
            var world = Meadow((0, 0));
            using var store = new MapStore(dir)
            {
                SheetRead = _ =>
                {
                    read.Set();
                    go.Wait(5000);
                },
            };
            var plan = new MapSheetPlan(store);
            var shown = new Dictionary<SheetKey, MapSheet>();
            var key = new SheetKey(0, 0, 0);
            store.Learn(world, 0, 0);
            Frame(plan, shown, key);
            Assert.True(read.Wait(5000), "der Arbeiter baut");

            // Das Bild hat die Kachel schon gelesen, da kommt ein Dach dazu. Das Spiel läuft unterdessen weiter und bestellt in jedem Bild neu
            for (int x = 0; x < 8; x++)
            for (int z = 0; z < 8; z++) world.SetBlock(new BlockPos(x, 108, z), BlockIds.Planks);
            store.Learn(world, 0, 0);
            for (int i = 0; i < 5; i++) Frame(plan, shown, key);
            go.Set();
            Settle(store, plan, shown, key);
            Assert.Equal(MapKind.Built, KindAt(shown[key], 3, 3), "das Dach steht auf der Karte");
            Assert.Equal(store.StampOf(key), shown[key].Stamp, "und das Bild trägt den neuesten Stand");
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Test]
    public static void ComingBackNeverShowsAHoleInTheOldMap()
    {
        string dir = TempFolder("rueckkehr");
        try
        {
            var world = Meadow((0, 0), (1, 0));
            using (var store = new MapStore(dir)) store.Learn(world, 0, 0);
            // Das Lesen der alten Fassung dauert; in der Zwischenzeit ist der zweite Chunk schon eingetragen
            using (var store = new MapStore(dir) { ReadFault = () => Thread.Sleep(80) })
            {
                var plan = new MapSheetPlan(store);
                var shown = new Dictionary<SheetKey, MapSheet>();
                var key = new SheetKey(0, 0, 0);
                store.Learn(world, 1, 0);
                Assert.True(store.Waits(key), "die alte Fassung ist unterwegs");
                for (int i = 0; i < 200 && shown.Count == 0; i++)
                {
                    store.Step(0.01);
                    Frame(plan, shown, key);
                    Thread.Sleep(5);
                }
                Assert.Equal(MapKind.Land, KindAt(shown[key], 5, 5), "das früher Erkundete ist im ersten Bild dabei");
                Assert.Equal(MapKind.Land, KindAt(shown[key], 40, 5), "das neue auch");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void AForgottenTileKeepsItsLastStateInTheCoarseMap()
    {
        string dir = TempFolder("uebersicht");
        try
        {
            var world = new HillWorld();
            using var store = new MapStore(dir);
            var plan = new MapSheetPlan(store);
            var shown = new Dictionary<SheetKey, MapSheet>();
            var key = new SheetKey(2, 0, 0);
            store.Learn(world, 0, 0);
            Settle(store, plan, shown, key); // auf die grobe Karte geschaut, die Übersicht der Kachel entsteht
            Assert.Equal(MapKind.Unknown, KindAt(shown[key], 200, 5), "dort war noch niemand");
            store.Learn(world, 6, 0);        // noch ein Stück derselben Kachel, dann weit weg
            for (int tile = 10; tile < 10 + MapStore.MaxTiles + 10; tile++) store.Learn(world, tile * MapTile.Chunks, 0);
            for (int i = 0; i < 3; i++)
            {
                store.Step(MapStore.SaveSeconds);
                for (int k = 0; k < MapStore.MaxTiles; k++) store.Step(0);
                store.WaitIdle();
            }
            Assert.True(store.ColumnAt(200, 5) is null, "die Kachel ist aus dem Speicher");
            Settle(store, plan, shown, key);
            Assert.True(KindAt(shown[key], 200, 5) != MapKind.Unknown, "das zuletzt Erkundete steht auch auf der groben Karte");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void SheetsMeetAtTheirEdgesInEveryLevel()
    {
        string dir = TempFolder("bilder");
        try
        {
            var world = new HillWorld();
            using var store = new MapStore(dir);
            for (int cz = -9; cz <= 9; cz++)
            for (int cx = -9; cx <= 9; cx++) store.Learn(world, cx, cz);
            for (int level = 0; level <= MapSheet.MaxLevel; level++)
            {
                var left = Build(store, new SheetKey(level, -1, 0));
                var right = Build(store, new SheetKey(level, 0, 0));
                Assert.True(!left.Empty && !right.Empty, $"Stufe {level}: beide zeigen etwas");
                // dieselben Stellen der Welt, einmal im Bild und einmal im Rand des Nachbarn: Höhe, Art und Farbe gleich
                int step = 1 << level, compared = 0;
                for (int z = 0; z < 200; z += step)
                for (int x = -4 * step; x < 4 * step; x += step)
                {
                    int a = PixelAt(left, x, z), b = PixelAt(right, x, z), half = MapSheet.Side * 4;
                    if (left.Pixels[a + 3] == 0) continue;
                    compared++;
                    Assert.Equal(left.Pixels[a], right.Pixels[b], $"Stufe {level}: Höhe bei {x},{z}");
                    Assert.Equal(left.Pixels[a + 2] >> 4, right.Pixels[b + 2] >> 4, $"Stufe {level}: Art bei {x},{z}");
                    for (int c = 0; c < 3; c++) Assert.Equal(left.Pixels[a + half + c], right.Pixels[b + half + c], $"Stufe {level}: Farbe bei {x},{z}");
                    int ga = left.Pixels[a + 1] * 16 + (left.Pixels[a + 2] & 15), gb = right.Pixels[b + 1] * 16 + (right.Pixels[b + 2] & 15);
                    Assert.True(System.Math.Abs(ga - gb) <= 1, $"Stufe {level}: geglättete Höhe bei {x},{z} ({ga} und {gb} Sechzehntel)");
                }
                Assert.True(compared > 50, $"Stufe {level}: {compared} Stellen verglichen");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void TheCoastIsWhereWaterMeetsLand()
    {
        string dir = TempFolder("kueste");
        try
        {
            var world = Meadow((0, 0), (1, 0));
            for (int z = 0; z < S; z++)
            for (int x = 20; x < 2 * S; x++) world.SetBlock(new BlockPos(x, 104, z), BlockIds.Water);
            using var store = new MapStore(dir);
            store.Learn(world, 0, 0);
            store.Learn(world, 1, 0);
            var sheet = Build(store, new SheetKey(0, 0, 0));
            int Coast(int x) => sheet.Pixels[PixelAt(sheet, x, 10) + MapSheet.Side * 4 + 3];
            Assert.True(Coast(19) is > 128 and < 136 && Coast(20) is < 128 and > 120, $"beiderseits der Küste ({Coast(19)}, {Coast(20)})");
            Assert.True(Coast(10) > Coast(15) && Coast(15) > Coast(19), "an Land steigt der Abstand");
            Assert.True(Coast(30) < Coast(25) && Coast(25) < Coast(20), "auf dem Wasser fällt er");
            Assert.True(Coast(0) >= 240, "der Rand des Erkundeten ist keine Küste");
            int Edge(int x) => sheet.Pixels[PixelAt(sheet, x, 10) + 3];
            Assert.True(Edge(0) < Edge(5) && Edge(5) < Edge(12), "Abstand zum Unerkundeten steigt nach innen");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void HighEdgesCatchTheLightAndSmallStepsHardlyDo()
    {
        string dir = TempFolder("licht");
        try
        {
            // Sand auf Höhe 105, ab x = 10 einen Block höher, ab x = 20 zwölf Blöcke höher, ab x = 28 wieder unten
            var world = Meadow((0, 0));
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
            for (int y = 105, top = x < 10 || x >= 28 ? 105 : x < 20 ? 106 : 118; y <= top; y++) world.SetBlock(new BlockPos(x, y, z), BlockIds.Sand);
            using var store = new MapStore(dir);
            store.Learn(world, 0, 0);
            var sheet = Build(store, new SheetKey(0, 0, 0));
            int Red(int x) => sheet.Pixels[PixelAt(sheet, x, 12) + MapSheet.Side * 4];
            int flat = Red(5);
            Assert.True(Red(10) > flat && Red(10) < flat * 1.05, $"eine Blockstufe ist nur angedeutet ({Red(10)} neben {flat})");
            Assert.True(Red(20) > flat * 1.1, $"die Kante zur Sonne ist hell ({Red(20)} neben {flat})");
            Assert.True(Red(28) < flat * 0.85, $"hinter der hohen Kante liegt Schatten ({Red(28)} neben {flat})");
            Assert.Equal(flat, Red(24), "auf der Fläche oben ist es wie unten");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void ZoomPicksTheRightLevel()
    {
        foreach (var (scale, level) in new[] { (8.0, 0), (1.0, 0), (0.99, 1), (0.5, 1), (0.49, 2), (0.25, 2), (0.125, 3), (MapRules.MinZoom, 4) })
            Assert.Equal(level, MapSheet.LevelFor(scale), $"Maßstab {scale}");
        for (double scale = MapRules.MinZoom; scale < 1; scale *= 1.01)
        {
            double pixels = scale * (1 << MapSheet.LevelFor(scale));
            Assert.True(pixels >= 0.999 && pixels < 2.001, $"Maßstab {scale}: ein Punkt des Bilds bedeckt {pixels} Bildpunkte");
        }
    }

    // ---------------- Laufzeit und Speicher ----------------

    /// <summary>Hügel mit Wald und Seen; 64 verschiedene Chunk-Säulen, die sich wiederholen, damit auch eine lange Reise in den Speicher passt.</summary>
    private sealed class HillWorld : IChunkSource
    {
        private readonly Chunk[] _chunks = new Chunk[64 * WorldConstants.ChunkColumnHeight];

        public HillWorld()
        {
            for (int c = 0; c < 64; c++)
            {
                var column = new Chunk[WorldConstants.ChunkColumnHeight];
                for (int cy = 0; cy < column.Length; cy++) column[cy] = new Chunk(new ChunkPos(c & 7, cy, c >> 3), cy < 3 ? BlockIds.Stone : BlockIds.Air);
                for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    double a = ((c & 7) * S + x) * System.Math.Tau / 256, b = ((c >> 3) * S + z) * System.Math.Tau / 256;
                    int height = (int)(108 + 9 * System.Math.Sin(a) + 7 * System.Math.Cos(2 * b) + 3 * System.Math.Sin(5 * a + 3 * b));
                    void Put(int y, ushort id) => column[y >> 5].Set(x, y & 31, z, id);
                    for (int y = 96; y <= height; y++) Put(y, y == height ? BlockIds.Grass : BlockIds.Dirt);
                    for (int y = height + 1; y <= 104; y++) Put(y, BlockIds.Water);
                    if (height > 110 && (x * 7 + z * 13) % 5 < 3) Put(height + 6, (c & 1) == 0 ? BlockIds.Leaves : BlockIds.PineLeaves);
                    else if (height > 104 && (x + z) % 3 == 0) Put(height + 1, BlockIds.TallGrass);
                }
                column.CopyTo(_chunks, c * column.Length);
            }
        }

        public Chunk? GetChunk(ChunkPos p) => _chunks[((p.Z & 7) * 8 + (p.X & 7)) * WorldConstants.ChunkColumnHeight + p.Y];
    }

    [Test]
    public static void ALongJourneyStaysSmallAndQuick()
    {
        string dir = TempFolder("reise");
        try
        {
            var world = new HillWorld();
            long before = GC.GetTotalMemory(true);
            var clock = Stopwatch.StartNew();
            double learn = 0, worst = 0, save = 0;
            int learned = 0;
            const int wide = 8, length = 640; // Sichtweite 8, 640 Chunks weit: gut 20 km
            using (var store = new MapStore(dir))
            {
                for (int cx = 0; cx < length; cx++)
                {
                    for (int cz = -wide; cz <= wide; cz++)
                    {
                        double start = clock.Elapsed.TotalMilliseconds;
                        Assert.True(store.Learn(world, cx, cz), "eingetragen");
                        double took = clock.Elapsed.TotalMilliseconds - start;
                        learn += took;
                        worst = System.Math.Max(worst, took);
                        learned++;
                    }
                    double at = clock.Elapsed.TotalMilliseconds;
                    store.Step(cx % 10 == 9 ? MapStore.SaveSeconds : 0); // alle zehn Chunks eine Speicherrunde
                    save = System.Math.Max(save, clock.Elapsed.TotalMilliseconds - at);
                    if (cx % 10 == 9) store.WaitIdle();
                }
                store.Flush();
                store.Step(MapStore.SaveSeconds);
                Assert.True(store.TilesInMemory <= MapStore.MaxTiles, $"{store.TilesInMemory} Kacheln im Speicher");
                long used = GC.GetTotalMemory(true) - before;
                long disk = Directory.GetFiles(dir).Sum(f => new FileInfo(f).Length);
                int tiles = Directory.GetFiles(dir).Length;
                Console.WriteLine($"     Karte, Reise über {length * S / 1000.0:0} km: {learned} Chunk-Säulen, je {learn / learned * 1000:0} µs (längste {worst:0.0} ms), "
                                  + $"Speicherrunde höchstens {save:0.0} ms, {used / 1e6:0.0} MB im Speicher, {tiles} Dateien mit {disk / 1e6:0.0} MB");
                Assert.True(used < 40e6, $"{used / 1e6:0.0} MB nach der Reise");
                Assert.True(disk < tiles * 120_000L, $"{disk / 1024 / tiles} KB je Kachel auf der Platte");
                Assert.True(learn / learned < 3, $"{learn / learned:0.00} ms je Chunk-Säule");

                // die ganze Reise auf einem Blick: grobe Bilder brauchen nur die Übersichten
                double t0 = clock.Elapsed.TotalMilliseconds;
                int sheets = 0;
                for (int x = 0; x * new SheetKey(4, 0, 0).Span < length * S; x++)
                for (int z = -1; z <= 0; z++, sheets++) Assert.True(!Build(store, new SheetKey(4, x, z)).Empty, $"Bild {x},{z}");
                double coarse = (clock.Elapsed.TotalMilliseconds - t0) / sheets;
                t0 = clock.Elapsed.TotalMilliseconds;
                for (int i = 0; i < 6; i++) Build(store, new SheetKey(0, i, 0));
                Console.WriteLine($"     Bild in der gröbsten Stufe {coarse:0} ms, in der feinsten {(clock.Elapsed.TotalMilliseconds - t0) / 6:0} ms, danach {store.BytesInMemory / 1e6:0.0} MB");
                Assert.True(store.BytesInMemory < 45e6, $"{store.BytesInMemory / 1e6:0.0} MB mit Übersichten");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void OldOrdersAreForgottenWhenTheMapMoves()
    {
        string dir = TempFolder("bestellung");
        try
        {
            var world = new HillWorld();
            using var store = new MapStore(dir);
            for (int cx = 0; cx < 8; cx++) store.Learn(world, cx, 0);
            store.Order([.. Enumerable.Range(0, 400).Select(i => new SheetKey(0, i % 2, i))]);
            store.Order([new SheetKey(1, 0, 0)]); // weitergezogen
            store.WaitIdle();
            var built = new List<SheetKey>();
            while (store.TryTake(out var sheet)) built.Add(sheet.Key);
            Assert.True(built.Contains(new SheetKey(1, 0, 0)), "das Gewünschte ist da");
            Assert.True(built.Count < 100, $"{built.Count} Bilder gebaut, die alte Bestellung ist verfallen");
        }
        finally { Directory.Delete(dir, true); }
    }

    // ---------------- Welt und Server ----------------

    private static GameServer StartServer(string dir, WorldSettings? settings = null) => Started(new GameServer(new ServerOptions
    {
        WorldDirectory = dir, WorldName = "Kartenwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"],
        SpawnCreatures = false, Settings = settings,
    }));

    private static GameServer Started(GameServer server)
    {
        server.Start();
        return server;
    }

    private static GameClient Join(GameServer server, string name) => GameClient.Connect("127.0.0.1", server.Port, name, TimeSpan.FromSeconds(10));

    private static bool Wait(Func<bool> done, params GameClient[] clients) => Wait(done, null, clients);

    private static bool Wait(Func<bool> done, Action<ClientEvent>? onEvent, params GameClient[] clients)
    {
        var until = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < until)
        {
            foreach (var c in clients) c.Poll(onEvent ?? (_ => { }));
            if (done()) return true;
            Thread.Sleep(10);
        }
        return false;
    }

    [Test]
    public static void TheWorldDecidesAboutTheMap()
    {
        string plain = TempFolder("welt"), chosen = TempFolder("welt2");
        try
        {
            using (var server = StartServer(plain))
            using (var a = Join(server, "Anna"))
                Assert.True(a.MapAllowed && !a.MapColor && a.MapCoordinates && a.MapKey.Length > 0, "Vorgabe wie in Vintage Story: an, Pergament, mit Koordinaten");
            using (var server = StartServer(chosen, new WorldSettings { AllowMap = false, ColorAccurateWorldMap = true, AllowCoordinateHud = false }))
            using (var a = Join(server, "Anna"))
                Assert.True(!a.MapAllowed && a.MapColor && !a.MapCoordinates, "wie beim Erstellen gewählt");
        }
        finally
        {
            if (Directory.Exists(plain)) Directory.Delete(plain, true);
            if (Directory.Exists(chosen)) Directory.Delete(chosen, true);
        }
    }

    [Test]
    public static void AdminsSwitchTheMapForEveryoneAndItIsKept()
    {
        string dir = TempFolder("befehl");
        try
        {
            using (var server = StartServer(dir))
            {
                using var a = Join(server, "Anna");
                using var b = Join(server, "Bernd");
                var said = new List<string>();
                int changed = 0;
                void Hear(ClientEvent e)
                {
                    if (e is ClientEvent.Chat chat) said.Add(chat.Text);
                    if (e is ClientEvent.RulesChanged) changed++;
                }
                b.SendChat("/karte aus");
                Assert.True(Wait(() => said.Any(t => t.Contains("Rechte")), Hear, a, b), "Bernd darf nicht");
                Assert.True(a.MapAllowed && b.MapAllowed, "und es ändert sich nichts");
                b.SendChat("/karte");
                Assert.True(Wait(() => said.Any(t => t.Contains("Karte ist an") && t.Contains("Pergament")), Hear, a, b), "aber fragen darf er");

                a.SendChat("/karte farbig");
                Assert.True(Wait(() => a.MapColor && b.MapColor, Hear, a, b), "farbig, sofort für beide");
                a.SendChat("/karte aus");
                Assert.True(Wait(() => !a.MapAllowed && !b.MapAllowed, Hear, a, b), "aus, sofort für beide");
                Assert.Equal(4, changed, "je Änderung eine Meldung an jeden");
                a.SendChat("/karte an");
                a.SendChat("/karte pergament");
                Assert.True(Wait(() => a.MapAllowed && b.MapAllowed && !a.MapColor && !b.MapColor, Hear, a, b), "wieder an und Pergament");
                said.Clear();
                a.SendChat("/karte bunt");
                Assert.True(Wait(() => said.Any(t => t.Contains("So geht es")), Hear, a, b), "Unsinn wird erklärt");
                said.Clear();
                a.SendChat("/hilfe");
                b.SendChat("/hilfe");
                Assert.True(Wait(() => said.Count(t => t.Contains("/karte")) == 2, Hear, a, b), "steht in /hilfe");
                a.SendChat("/karte farbig");
                Assert.True(Wait(() => a.MapColor, Hear, a, b), "farbig");
            }
            using (var server = StartServer(dir))
            using (var b = Join(server, "Bernd"))
                Assert.True(b.MapAllowed && b.MapColor, "nach dem Neustart noch farbig");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void AJoiningPlayerDrawsTheLandAroundHim()
    {
        string dir = TempFolder("beitritt"), maps = TempFolder("beitritt-karte");
        try
        {
            using var server = StartServer(dir);
            using var a = Join(server, "Anna");
            using var store = new MapStore(maps);
            var here = a.StartPosition.ToBlockPos();
            var c = here.Chunk;
            bool Known() => store.ColumnAt(here.X, here.Z) is not null;
            Assert.True(Wait(() => store.Learn(a.World, c.X, c.Z) && Known(), a), "die Säule des Spielers ist da");
            // gegen die Welt geprüft, Säule für Säule von oben
            int water = 0;
            for (int z = c.Z * S; z < (c.Z + 1) * S; z++)
            for (int x = c.X * S; x < (c.X + 1) * S; x++)
            {
                var seen = store.ColumnAt(x, z)!.Value;
                var def = BlockRegistry.Get((ushort)(seen.Block & ~MapGround.Snowy));
                Assert.Equal(def.Id, a.World.GetBlock(x, seen.Top, z), $"Säule {x},{z}");
                for (int y = seen.Top + 1; y < WorldConstants.WorldHeight; y++)
                    Assert.True(!BlockRegistry.IsOpaque(a.World.GetBlock(x, y, z)), $"Säule {x},{z}: darüber ist nichts Festes");
                if (MapGround.KindOf(seen.Block) == MapKind.Water) water++;
            }
            Console.WriteLine($"     Startsäule: {water} von {S * S} Wasser");
        }
        finally
        {
            Directory.Delete(dir, true);
            Directory.Delete(maps, true);
        }
    }
}
