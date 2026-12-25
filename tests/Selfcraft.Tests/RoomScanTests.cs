using System;
using System.Collections.Generic;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wer still steht, tastet den Raum seltener ab, hört eine Änderung aber genauso schnell wie einer, der geht: nach einer flotten Runde.</summary>
public static class RoomScanTests
{
    private const double Frame = 1 / 144.0;

    /// <summary>So lange braucht das Ohr im Gehen für jede Richtung, und länger darf es auch nach Stillstand nicht dauern.</summary>
    private const double Round = Acoustics.Rays / RoomScan.PerSecond + 1.5 * Frame;

    /// <summary>Wiese mit allem, was dazukommt; <see cref="Loaded"/> sagt, ob es die Welt schon gibt.</summary>
    private sealed class Place : IBlockAccess
    {
        public Dictionary<(int, int, int), ushort> Also { get; } = new();
        public Func<int, int, int, bool> Loaded { get; set; } = (_, _, _) => true;
        public ushort GetBlock(int x, int y, int z) => !Loaded(x, y, z) ? BlockIds.Air : Also.TryGetValue((x, y, z), out ushort id) ? id : y < 0 ? BlockIds.Grass : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => Loaded(x, y, z);
    }

    private static readonly Vec3d Ear = new(0.5, 1.62, 0.5);

    /// <summary>Ein Haus aus Brettern, Wände im Abstand <paramref name="wide"/>, mit einer Türöffnung.</summary>
    private static void House(Place place, int wide)
    {
        for (int x = -wide; x <= wide; x++)
        for (int z = -wide; z <= wide; z++)
        for (int y = 0; y <= 4; y++)
            if ((Math.Abs(x) == wide || Math.Abs(z) == wide || y == 4) && !(x == wide && z == 0 && y < 2)) place.Also[(x, y, z)] = BlockIds.Planks;
    }

    /// <summary>
    /// Steht zehn Sekunden still, ändert dann die Welt und zählt, nach wie vielen Sekunden jede Richtung das Neue hört. <paramref name="change"/> gibt
    /// die geänderten Blöcke zurück; so viele auf einmal, wie der Server schickt.
    /// </summary>
    private static double Until(Place place, bool deaf, Vec3d ear, Func<Place, IEnumerable<BlockPos>> change)
    {
        var scan = new RoomScan { Deaf = deaf };
        for (double t = 0; t < 10; t += Frame) scan.Step(place, ear, Frame);
        Assert.True(scan.Calm && scan.Outdated(place) == 0, "nach zehn Sekunden ist Ruhe und alles gehört");
        foreach (var at in change(place)) scan.Stir(at);
        Assert.True(scan.Outdated(place) > 0, "die Änderung ist zu hören, sonst prüft der Test nichts");
        for (int frames = 1; frames < 2000; frames++)
        {
            scan.Step(place, ear, Frame);
            if (scan.Outdated(place) == 0) return frames * Frame;
        }
        return double.PositiveInfinity;
    }

    private static IEnumerable<BlockPos> Set(Place place, ushort id, params (int X, int Y, int Z)[] blocks)
    {
        foreach (var (x, y, z) in blocks)
        {
            place.Also[(x, y, z)] = id;
            yield return new BlockPos(x, y, z);
        }
    }

    [Test]
    public static void StandingStillHearsChangesAsFastAsEver()
    {
        (string What, Action<Place> Before, Func<Place, IEnumerable<BlockPos>> Change)[] cases =
        [
            ("Tür fällt zu", p => House(p, 4), p => Set(p, BlockIds.Planks, (4, 0, 0), (4, 1, 0))),
            ("Wand wird abgerissen", p => House(p, 4), p => Set(p, BlockIds.Air, (-4, 0, 0), (-4, 1, 0), (-4, 2, 0), (-4, 1, 1))),
            ("Sand fällt vor die Tür", p => { House(p, 4); p.Also[(5, 6, 0)] = p.Also[(5, 5, 0)] = BlockIds.Sand; },
                p => [.. Set(p, BlockIds.Air, (5, 6, 0), (5, 5, 0)), .. Set(p, BlockIds.Sand, (5, 0, 0), (5, 1, 0))]),
            ("Dach übers Haus", _ => { }, p =>
            {
                var roof = new List<(int, int, int)>();
                for (int x = -6; x <= 6; x++) for (int z = -6; z <= 6; z++) roof.Add((x, 5, z));
                return Set(p, BlockIds.Planks, [.. roof]);
            }),
            ("Mauer 28 Blöcke weiter", _ => { }, p =>
            {
                var wall = new List<(int, int, int)>();
                for (int y = 0; y <= 12; y++) for (int z = -12; z <= 12; z++) wall.Add((28, y, z));
                return Set(p, BlockIds.Granite, [.. wall]);
            }),
            ("Dach hoch über dem Vorplatz", p => House(p, 4), p =>
            {
                var roof = new List<(int, int, int)>();
                for (int x = 5; x <= 14; x++) for (int z = -8; z <= 8; z++) roof.Add((x, 19, z));
                return Set(p, BlockIds.Granite, [.. roof]);
            }),
        ];
        foreach (var (what, before, change) in cases)
        {
            double Time(bool deaf)
            {
                var place = new Place();
                before(place);
                return Until(place, deaf, Ear, change);
            }
            double now = Time(false), asleep = Time(true);
            Assert.True(now <= Round, $"{what}: nach {now:0.000} s gehört, eine flotte Runde dauert {Round:0.000} s");
            Assert.True(asleep > 2, $"{what}: ohne Wecken wären es nur {asleep:0.0} s, der Test merkte eine Verspätung nicht");
        }
    }

    [Test]
    public static void TeleportsAndArrivingChunksAreHeardAtOnce()
    {
        // versetzt: in einem Schritt alles neu
        var place = new Place();
        for (int x = 96; x <= 104; x++) for (int z = -4; z <= 4; z++) for (int y = 0; y <= 4; y++)
            if (x is 96 or 104 || Math.Abs(z) == 4 || y == 4) place.Also[(x, y, z)] = BlockIds.Granite;
        var scan = new RoomScan();
        Assert.True(scan.Step(place, Ear, Frame) && scan.Outdated(place) == 0, "gleich beim ersten Mal alles");
        for (double t = 0; t < 5; t += Frame) scan.Step(place, Ear, Frame);
        Assert.True(scan.Step(place, new Vec3d(100.5, 1.62, 0.5), Frame) && scan.Outdated(place) == 0, "nach einem Sprung sofort alles");

        // Die Welt lädt noch: Lange nach der Ankunft treffen die Stücke ringsum eins nach dem anderen ein
        const int Size = WorldConstants.ChunkSize;
        var there = new HashSet<(int, int, int)>();
        var late = new Place { Loaded = (x, y, z) => there.Contains((x >> WorldConstants.ChunkShift, y >> WorldConstants.ChunkShift, z >> WorldConstants.ChunkShift)) };
        House(late, 9);
        scan = new RoomScan();
        for (double t = 0; t < 10; t += Frame) scan.Step(late, Ear, Frame);
        Assert.True(scan.Calm, "solange nichts kommt, ist Ruhe");
        int heard = 0;
        for (int x = -1; x <= 0; x++) for (int z = -1; z <= 0; z++) for (int y = -1; y <= 0; y++)
        {
            there.Add((x, y, z));
            scan.Stir(new ChunkPos(x, y, z));
            if (scan.Outdated(late) > 0) heard++;
            for (double t = 0; t < Round; t += Frame) scan.Step(late, Ear, Frame);
            Assert.True(scan.Outdated(late) == 0, $"Stück ({x}, {y}, {z}) ist nach einer flotten Runde gehört");
            for (double t = 0; t < 4; t += Frame) scan.Step(late, Ear, Frame);
        }
        Assert.True(heard >= 4, $"nur {heard} Stücke änderten etwas, der Test prüft zu wenig (Kante {Size})");
    }

    [Test]
    public static void OnlyWhatRaysCanReachWakes()
    {
        var place = new Place();
        var scan = new RoomScan();
        for (double t = 0; t < 5; t += Frame) scan.Step(place, Ear, Frame);
        int wakes = scan.Wakes;
        scan.Stir(new BlockPos(40, 0, 0));
        scan.Stir(new BlockPos(0, -40, 0));
        scan.Stir(new ChunkPos(9, 0, 0));
        Assert.True(scan.Calm && scan.Wakes == wakes, "was kein Strahl erreicht, weckt nicht");
        scan.Stir(new BlockPos(31, 0, 0));
        Assert.True(!scan.Calm && scan.Wakes == wakes + 1, "am Rand der Reichweite weckt es");
        for (double t = 0; t < 1; t += Frame) scan.Step(place, Ear, Frame);
        Assert.True(scan.Calm, "nach einer Runde ist wieder Ruhe");
        scan.Step(place, Ear + new Vec3d(0.1, 0, 0), Frame);
        Assert.True(!scan.Calm, "ein kleiner Schritt weckt");
    }
}
