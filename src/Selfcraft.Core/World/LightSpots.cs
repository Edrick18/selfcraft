using System.Runtime.CompilerServices;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Licht an festen Stellen, gemerkt, für Zeichner, die dieselben Stellen immer wieder fragen (Räder, Zeiger, Schilder …).
/// <see cref="LightRegion.At"/> rechnet jedes Mal einen Würfel mit 31 Blöcken Kante; bei über hundert Teilen zweimal je Sekunde
/// standen darum Bilder 40 ms lang. Hier wird nur neu gerechnet, wenn sich in Reichweite etwas geändert hat
/// (<see cref="Chunk.Changes"/>), und das nebenher: Bis <see cref="Step"/> das Ergebnis holt, gilt der alte Wert. Eine neue Stelle
/// und eine, an der jetzt ein anderer Block steht, werden sofort gerechnet. Die Werte sind genau die von <see cref="LightRegion.At"/>.
/// Nur vom Haupt-Thread aus benutzen.
/// </summary>
public sealed class LightSpots
{
    /// <summary>So oft (Sekunden) wird nachgesehen, ob sich in Reichweite etwas geändert hat; so lange nicht gefragt, wird eine Stelle vergessen.</summary>
    private const double LookEvery = 0.05, ForgetAfter = 10;

    /// <summary>So viele neue Stellen eines Feldes rechnet ein Bild einzeln, weitere aus einem gemeinsamen Ausschnitt.</summary>
    private const int Alone = 3;

    private const int Reach = LightRegion.Margin, Shift = WorldConstants.ChunkShift;

    private static readonly ConditionalWeakTable<ChunkMap, LightSpots> Worlds = new();

    public static LightSpots Of(ChunkMap world) => Worlds.GetValue(world, static w => new LightSpots(w));

    private sealed class Spot
    {
        public (int Sky, int Block) Light;
        public ushort Block;
        public double Asked;
    }

    /// <summary>Stand eines Chunks: welcher es ist und wie oft er geändert wurde.</summary>
    private readonly record struct State(Chunk? Chunk, int Changes);

    /// <summary>Alle Stellen einer Chunksäule auf einer Höhe: Sie werden zusammen geprüft und gerechnet.</summary>
    private sealed class Field
    {
        public readonly Dictionary<BlockPos, Spot> Spots = new();
        public State[] Seen = []; // so standen die Chunks in Reichweite, als zuletzt für alle gerechnet wurde
        public int New;           // neu gerechnete Stellen seit dem letzten Step
        public LightRegion? Shared;
        public State[] SharedSeen = [];
    }

    private readonly record struct Place(BlockPos Pos, Spot Spot, ushort Block);

    private sealed record Work(Field Field, ChunkSet Chunks, State[] Seen, Place[] Places)
    {
        public (int Sky, int Block)[] Light { get; } = new (int, int)[Places.Length];
    }

    private readonly ChunkMap _world;
    private readonly Dictionary<(int X, int Y, int Z), Field> _fields = new();
    private Task<List<Work>>? _job;
    private double _time, _look;

    private LightSpots(ChunkMap world) => _world = world;

    /// <summary>Zählt hoch, wenn nebenher ein anderer Wert herauskam: Dann lohnt es, gleich neu zu zeichnen.</summary>
    public int Version { get; private set; }

    /// <summary>Für Tests: wie viele Stellen gemerkt sind.</summary>
    public int Count => _fields.Values.Sum(f => f.Spots.Count);

    public (int Sky, int Block) At(int x, int y, int z)
    {
        if (y < 0 || y >= WorldConstants.WorldHeight) return LightRegion.At(_world, x, y, z); // ohne Rechnen
        var key = (X: x >> Shift, Y: y, Z: z >> Shift);
        if (!_fields.TryGetValue(key, out var field)) _fields[key] = field = new Field { Seen = Look(key) };
        var pos = new BlockPos(x, y, z);
        ushort block = _world.GetBlock(pos);
        if (!field.Spots.TryGetValue(pos, out var spot)) field.Spots[pos] = spot = new Spot();
        else if (spot.Block == block)
        {
            spot.Asked = _time;
            return spot.Light;
        }
        (spot.Block, spot.Asked, spot.Light) = (block, _time, Now(field, key, x, y, z));
        return spot.Light;
    }

    /// <summary>Einmal je Bild: fertige Ergebnisse holen und Geändertes neu rechnen lassen.</summary>
    public void Step(double delta)
    {
        _time += delta;
        foreach (var field in _fields.Values)
        {
            field.New = 0;
            field.Shared?.Recycle();
            field.Shared = null;
        }
        if (_job is { IsCompleted: true } done)
        {
            _job = null;
            if (done.IsCompletedSuccessfully)
                foreach (var work in done.Result) Take(work);
            else _fields.Clear(); // beim nächsten Fragen sofort gerechnet, dort zeigt sich dann auch der Fehler
        }
        _look -= delta;
        if (_job is not null || _look > 0) return;
        _look = LookEvery;
        List<Work>? stale = null;
        foreach (var (key, field) in _fields)
        {
            foreach (var (pos, spot) in field.Spots)
                if (_time - spot.Asked > ForgetAfter) field.Spots.Remove(pos);
            if (field.Spots.Count == 0) _fields.Remove(key);
            else if (!Same(field.Seen, key))
                (stale ??= []).Add(new Work(field, ChunkSet.Columns(_world, key.X, key.Z, 1), Look(key),
                    field.Spots.Select(s => new Place(s.Key, s.Value, _world.GetBlock(s.Key))).ToArray()));
        }
        if (stale is not null) _job = Task.Run(() => Compute(stale));
    }

    /// <summary>Für Tests: wartet, bis fertig gerechnet ist; der nächste <see cref="Step"/> übernimmt.</summary>
    public void Wait() => _job?.Wait();

    /// <summary>
    /// Breite des Ausschnitts um Stellen, die so weit (Blöcke) auseinanderliegen, in wenigen Stufen: Der Vorrat in <see cref="LightRegion"/> hebt Felder je Größe
    /// auf, mit jeder Größe eine eigene, wüchse er immer weiter. Breiter zu rechnen ändert an den Werten nichts.
    /// </summary>
    private static int Wide(int apart) => 2 * Reach + 1 + (apart == 0 ? 0 : apart < WorldConstants.ChunkSize / 2 ? WorldConstants.ChunkSize / 2 - 1 : WorldConstants.ChunkSize - 1);

    /// <summary>Läuft nebenher und liest nur die eingesammelten Chunks.</summary>
    private static List<Work> Compute(List<Work> all)
    {
        foreach (var work in all)
        {
            int x0 = work.Places.Min(p => p.Pos.X), x1 = work.Places.Max(p => p.Pos.X);
            int z0 = work.Places.Min(p => p.Pos.Z), z1 = work.Places.Max(p => p.Pos.Z), y = work.Places[0].Pos.Y;
            // alle auf einer Höhe: oben und unten endet der Ausschnitt wie bei einer einzelnen Stelle
            var light = LightRegion.Compute(work.Chunks, x0 - Reach, y - Reach, z0 - Reach, Wide(x1 - x0), 2 * Reach + 1, Wide(z1 - z0));
            for (int i = 0; i < work.Places.Length; i++)
            {
                var p = work.Places[i].Pos;
                work.Light[i] = (light.SkyAt(p.X, p.Y, p.Z), light.BlockLightAt(p.X, p.Y, p.Z));
            }
            light.Recycle();
        }
        return all;
    }

    private void Take(Work work)
    {
        work.Field.Seen = work.Seen;
        for (int i = 0; i < work.Places.Length; i++)
        {
            var (pos, spot, block) = work.Places[i];
            // steht dort inzwischen ein anderer Block, wird beim nächsten Fragen sofort gerechnet
            if (spot.Block != block || _world.GetBlock(pos) != block || spot.Light == work.Light[i]) continue;
            spot.Light = work.Light[i];
            Version++;
        }
    }

    /// <summary>Sofort rechnen. Kommen viele neue Stellen eines Feldes im selben Bild (ein Chunk ist angekommen), teilen sie sich einen Ausschnitt.</summary>
    private (int Sky, int Block) Now(Field field, (int X, int Y, int Z) key, int x, int y, int z)
    {
        if (++field.New <= Alone) return LightRegion.At(_world, x, y, z);
        if (field.Shared is null || !Same(field.SharedSeen, key))
        {
            const int size = WorldConstants.ChunkSize + 2 * Reach;
            field.Shared?.Recycle();
            field.SharedSeen = Look(key);
            field.Shared = LightRegion.Compute(_world, (key.X << Shift) - Reach, y - Reach, (key.Z << Shift) - Reach, size, 2 * Reach + 1, size);
        }
        return (field.Shared.SkyAt(x, y, z), field.Shared.BlockLightAt(x, y, z));
    }

    /// <summary>
    /// Alles, woraus das Licht eines Feldes folgt: die Chunksäulen ringsum (Licht reicht 15 Blöcke), von 15 Blöcken unter seiner Höhe
    /// bis ganz oben (Himmel).
    /// </summary>
    private State[] Look((int X, int Y, int Z) key)
    {
        int low = System.Math.Max(0, key.Y - Reach) >> Shift;
        var seen = new State[9 * (WorldConstants.ChunkColumnHeight - low)];
        for (int i = 0; i < seen.Length; i++) seen[i] = StateOf(key, low, i);
        return seen;
    }

    private bool Same(State[] seen, (int X, int Y, int Z) key)
    {
        int low = System.Math.Max(0, key.Y - Reach) >> Shift;
        for (int i = 0; i < seen.Length; i++)
            if (StateOf(key, low, i) != seen[i]) return false;
        return true;
    }

    private State StateOf((int X, int Y, int Z) key, int low, int i)
    {
        var c = _world.GetChunk(new ChunkPos(key.X + i % 3 - 1, low + i / 9, key.Z + i / 3 % 3 - 1));
        return new State(c, c?.Changes ?? 0);
    }
}
