using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Niemand sitzt fest, niemand stürzt ohne Vorwarnung in die Tiefe: geprüft an fertigen Chunks rund um Stellen, an denen die Welt vorher
/// Gruben ohne Ausweg oder senkrechte Röhren hatte (gefunden beim Vermessen von 54 km² mit vier Startzahlen).
/// </summary>
public static class WildsSafetyTests
{
    private const int S = WorldConstants.ChunkSize, H = WorldConstants.WorldHeight;

    /// <summary>So tief darf man beim Gehen in einer Höhle höchstens fallen (Blöcke).</summary>
    private const int MostFall = 12;

    private static readonly (int X, int Z)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Erzeuger wie im Spiel: mit Klima, Welteinstellungen und dem Startpunkt der Startzahl.</summary>
    private static TerrainGenerator Gen(long seed)
    {
        var settings = new WorldSettings();
        var (x, z) = Starts[seed];
        return new TerrainGenerator(seed) { MeanTemperature = new Climate(seed, settings, z).MeanTemperature, Options = WorldGenOptions.From(settings), Start = (x, z) };
    }

    private static readonly Dictionary<long, (int X, int Z)> Starts = new()
    {
        [4711] = (512101, 512243), [20261202] = (512000, 512384), [20261438] = (511927, 512030), [1200474843721639755] = (512000, 512000),
    };

    /// <summary>Ein Stück fertige Welt, ganz geladen: zum Nachsehen, wo man stehen, gehen und fallen kann.</summary>
    private sealed class Place
    {
        private const byte Solid = 1, Liquid = 2, Leaves = 4;
        private readonly byte[] _cells;
        private readonly int _x0, _z0, _low, _high;

        public TerrainGenerator Gen { get; }
        public int Side { get; }

        /// <summary>Lädt <paramref name="chunks"/> × <paramref name="chunks"/> Chunk-Säulen ab dieser Ecke zwischen zwei Höhen.</summary>
        public Place(TerrainGenerator gen, int x0, int z0, int chunks, int low, int high)
        {
            (Gen, _x0, _z0, Side) = (gen, x0, z0, chunks * S);
            (_low, _high) = (System.Math.Max(0, low >> 5) * S, System.Math.Min(H, (high >> 5) * S + S));
            _cells = new byte[Side * Side * (_high - _low)];
            int layers = (_high - _low) / S;
            Parallel.For(0, chunks * chunks * layers, i =>
            {
                int cx = i % chunks, cz = i / chunks % chunks, cy = i / (chunks * chunks);
                var chunk = gen.Generate(new ChunkPos((x0 >> 5) + cx, (_low >> 5) + cy, (z0 >> 5) + cz));
                for (int y = 0; y < S; y++)
                for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    ushort id = chunk.Get(x, y, z);
                    _cells[At(cx * S + x, _low + cy * S + y, cz * S + z)] = (byte)((BlockRegistry.IsSolid(id) ? Solid : 0)
                        | (BlockRegistry.IsLiquid(id) ? Liquid : 0) | (Trees.IsLeaves(id) ? Leaves : 0));
                }
            });
        }

        public (int X, int Z) World(int x, int z) => (_x0 + x, _z0 + z);
        public int Low => _low;
        public int High => _high;
        public int Ground(int x, int z) => Gen.FinishedGroundAt(_x0 + x, _z0 + z).Height;

        private int At(int x, int y, int z) => ((y - _low) * Side + z) * Side + x;
        private bool Has(int x, int y, int z, byte what) => y >= _low && y < _high && (_cells[At(x, y, z)] & what) != 0;

        /// <summary>Platz für den Körper; Laub zählt mit, das reißt man mit bloßen Händen weg.</summary>
        private bool IsFree(int x, int y, int z) => y >= _low && (y >= _high || (_cells[At(x, y, z)] & (Solid | Leaves)) != Solid);

        public bool IsWet(int x, int y, int z) => Has(x, y, z, Liquid);

        /// <summary>Steht man hier auf festem Boden, oder schwimmt man an der Oberfläche?</summary>
        public bool CanBe(int x, int y, int z) => IsFree(x, y, z) && IsFree(x, y + 1, z) && (IsWet(x, y, z) ? !IsWet(x, y + 1, z) : Has(x, y - 1, z, Solid));

        /// <summary>Wohin man fällt, wenn man die Säule in dieser Höhe betritt; −1, wenn sie verstellt ist.</summary>
        public int Landing(int x, int y, int z)
        {
            if (!IsFree(x, y, z) || !IsFree(x, y + 1, z)) return -1;
            while (y > _low && !IsWet(x, y, z) && !Has(x, y - 1, z, Solid)) y--;
            return y;
        }

        /// <summary>Alle Schritte von einer Stelle: gehen und fallen, einen Block hinaufspringen, aus dem Wasser ans Ufer steigen.</summary>
        public IEnumerable<(int X, int Y, int Z)> Steps(int x, int y, int z)
        {
            if (Has(x, y - 1, z, Leaves)) yield return (x, Landing(x, y - 1, z), z);
            foreach (var (dx, dz) in Sides)
            {
                int a = x + dx, b = z + dz;
                if ((uint)a >= Side || (uint)b >= Side) continue;
                if (Landing(a, y, b) is >= 0 and var down) yield return (a, down, b);
                for (int up = 1; up <= (IsWet(x, y, z) ? 2 : 1); up++)
                {
                    bool clear = Has(a, y + up - 1, b, Solid) && IsFree(a, y + up, b) && IsFree(a, y + up + 1, b);
                    for (int k = 2; k <= up + 1; k++) clear &= IsFree(x, y + k, z);
                    if (clear) yield return (a, y + up, b);
                }
            }
        }
    }

    // ---------------- Gruben ----------------

    /// <summary>Ecken von Quadraten aus 3 × 3 Chunk-Säulen, in denen vorher mehrere Gruben ohne Ausweg lagen.</summary>
    private static readonly (long Seed, int X, int Z)[] PitPlaces =
    [
        (20261438, 503008, 492448), // sechs Kessel zwischen Tafelbergen
        (20261202, 520032, 512064), // sieben Kessel im Gebirge
        (1200474843721639755, 501248, 515488), // Simse am Steilhang, von Stämmen und Ästen verstellt
        (1200474843721639755, 505600, 532448), // Kessel in der Wüste, einer auf der Chunkgrenze
    ];

    /// <summary>Aus jeder Stelle am Boden unter freiem Himmel kommt man zu Fuß an den Rand des Ausschnitts.</summary>
    [Test]
    public static void EveryHollowHasAWayOut()
    {
        foreach (var at in PitPlaces)
        {
            var gen = Gen(at.Seed);
            var trapped = Trapped(gen, at.X, at.Z, 3);
            Assert.True(trapped.Count == 0, $"Startzahl {at.Seed}: aus {trapped.Count} Stellen kommt man nicht hinaus, etwa {trapped.FirstOrDefault()}");
        }
    }

    private static List<(int X, int Y, int Z)> Trapped(TerrainGenerator gen, int x0, int z0, int chunks)
    {
        int low = H, high = 0;
        for (int z = 0; z < chunks * S; z++)
        for (int x = 0; x < chunks * S; x++)
        {
            var g = gen.FinishedGroundAt(x0 + x, z0 + z);
            low = System.Math.Min(low, g.Height);
            high = System.Math.Max(high, System.Math.Max(g.Height, g.Water));
        }
        var place = new Place(gen, x0, z0, chunks, low - 8, high + 6);

        // rückwärts vom Rand: wer eine freie Stelle erreicht, ist selbst frei
        var from = new Dictionary<(int, int, int), List<(int, int, int)>>();
        var free = new HashSet<(int X, int Y, int Z)>();
        var open = new Stack<(int, int, int)>();
        for (int z = 0; z < place.Side; z++)
        for (int x = 0; x < place.Side; x++)
        for (int y = place.Low + 1; y < System.Math.Min(place.High, high + 6); y++)
        {
            if (!place.CanBe(x, y, z)) continue;
            foreach (var to in place.Steps(x, y, z)) (from.TryGetValue(to, out var list) ? list : from[to] = []).Add((x, y, z));
            if ((x == 0 || z == 0 || x == place.Side - 1 || z == place.Side - 1) && free.Add((x, y, z))) open.Push((x, y, z));
        }
        while (open.TryPop(out var at))
            foreach (var before in from.GetValueOrDefault(at) ?? [])
                if (free.Add(before)) open.Push(before);

        var trapped = new List<(int, int, int)>();
        for (int z = 0; z < place.Side; z++)
        for (int x = 0; x < place.Side; x++)
        {
            // Boden oder Wasserspiegel; was in den Kronen hängen bleibt, zählt nicht: dort steigt man durchs Laub hinunter
            int y = place.Ground(x, z) + 1;
            while (place.IsWet(x, y + 1, z)) y++;
            if (!place.CanBe(x, y, z) || free.Contains((x, y, z))) continue;
            var (wx, wz) = place.World(x, z);
            if (!gen.IsCaveMouth(wx, wz)) trapped.Add((wx, y, wz));
        }
        return trapped;
    }

    // ---------------- Stürze ----------------

    /// <summary>Ecken von Quadraten aus 3 × 3 Chunk-Säulen mit tiefen Röhren, Hallen und Schächten, und zwischen welchen Höhen sie liegen.</summary>
    private static readonly (long Seed, int X, int Z, int Low, int High)[] CavePlaces =
    [
        (20261438, 502752, 491840, 24, 165), // 66 Stürze, bis 33 Blöcke
        (20261202, 504704, 525632, 6, 115), // die tiefste Röhre: 65 Blöcke
        (4711, 511456, 509600, 6, 150), // Röhren, Schächte und Hallen nebeneinander, bis 48 Blöcke
    ];

    /// <summary>Wer in einer Höhle geht, fällt beim nächsten Schritt höchstens zwölf Blöcke tief, außer in Wasser.</summary>
    [Test]
    public static void NoStepInACaveEndsInADeepFall()
    {
        foreach (var at in CavePlaces)
        {
            var place = new Place(Gen(at.Seed), at.X, at.Z, 3, at.Low, at.High);
            int stands = 0;
            for (int z = 0; z < place.Side; z++)
            for (int x = 0; x < place.Side; x++)
            for (int y = System.Math.Max(6, place.Low + 1); y < System.Math.Min(place.High - 1, place.Ground(x, z)); y++)
            {
                if (!place.CanBe(x, y, z)) continue;
                stands++;
                foreach (var (dx, dz) in Sides)
                {
                    int a = x + dx, b = z + dz;
                    if ((uint)a >= place.Side || (uint)b >= place.Side || place.Landing(a, y, b) is not (>= 0 and var down) || place.IsWet(a, down, b)) continue;
                    var (wx, wz) = place.World(a, b);
                    Assert.True(y - down <= MostFall, $"Startzahl {at.Seed}: bei ({wx}, {y}, {wz}) geht es {y - down} Blöcke hinab");
                }
            }
            Assert.True(stands > 2000, $"Startzahl {at.Seed}: Höhlen bei ({at.X}, {at.Z}) ({stands} Stellen)");
        }
    }

    // ---------------- Gleichheit ----------------

    /// <summary>
    /// Stufen, Absätze und Schutt hängen nur von Startzahl und Ort ab: zwei Erzeuger liefern an den geprüften Stellen dieselben Chunks,
    /// auch wenn der zweite sie in umgekehrter Reihenfolge und ohne die Nachbarn vorher rechnet.
    /// </summary>
    [Test]
    public static void StepsAndLedgesDoNotDependOnTheOrder()
    {
        foreach (var at in new[] { PitPlaces[0], PitPlaces[^1] })
        {
            var places = new List<ChunkPos>();
            for (int y = 0; y < 6; y++)
            for (int z = 0; z < 2; z++)
            for (int x = 0; x < 2; x++) places.Add(new ChunkPos((at.X >> 5) + x, y, (at.Z >> 5) + z));
            var first = Gen(at.Seed);
            var chunks = places.Select(first.Generate).ToList();
            var second = Gen(at.Seed);
            for (int i = places.Count - 1; i >= 0; i--)
            {
                var again = second.Generate(places[i]);
                for (int y = 0; y < S; y++)
                for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                    Assert.Equal(chunks[i].Get(x, y, z), again.Get(x, y, z), $"Startzahl {at.Seed}, Chunk {places[i]}, Block {x} {y} {z}");
            }
        }
    }

    /// <summary>Am Startpunkt der Startzahl 20261438 läuft der Probelauf des Spiels: auf seiner Wiese liegt keine Stufe.</summary>
    [Test]
    public static void TheTestMeadowStaysAsItWas()
    {
        var gen = Gen(20261438);
        const int mx = 511927, mz = 512030, reach = 64;
        for (int z = mz - reach; z <= mz + reach; z++)
        for (int x = mx - reach; x <= mx + reach; x++)
            Assert.Equal(gen.GroundAt(x, z), gen.FinishedGroundAt(x, z), $"Boden bei ({x}, {z})");
        Assert.Equal(127, (int)gen.GroundAt(mx, mz).Height, "Höhe der Wiese");
    }
}
