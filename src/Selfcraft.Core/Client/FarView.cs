using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>
/// Buchführung über das Fernland, das zu sehen ist: welche Kacheln gerade da sein sollen, was noch fehlt, was neu zu bauen ist und wann ein Stück das andere
/// ablöst. Dabei gilt immer: Kein Loch und nichts doppelt. Eine alte Kachel bleibt, bis alles fertig ist, was an ihre Stelle tritt, und jede Säule Land zeigt
/// entweder das Fernland oder der echte Chunk, nie beide. Gezeichnet wird anderswo; hier steht nur, was wann.
/// </summary>
/// <typeparam name="T">Das fertige Netz einer Kachel.</typeparam>
public sealed class FarView<T> where T : class
{
    /// <summary>So weit (Blöcke) muss sich der Spieler bewegen, bis neu ausgewählt wird: Wer auf einer Grenze hin und her geht, löst nichts aus.</summary>
    public const int Step = 32;

    /// <summary>So viele Kacheln, die gerade nicht gebraucht werden, bleiben für den Rückweg liegen.</summary>
    public const int Kept = 192;

    /// <summary>
    /// Ein Auftrag, das Netz einer Kachel zu bauen. <paramref name="Real"/> nennt die Säulen, die echtes Land zeigen (null: keine), <paramref name="Sides"/> die
    /// Seiten, die man von hier aus sehen kann (<see cref="FarMesher.SidesSeen"/>).
    /// </summary>
    public sealed record Order(FarKey Key, FarTile Tile, bool[]? Real, int Coat, int Sides);

    /// <summary>
    /// So weit (Blöcke) darf der Spieler sich bewegen, bis einem Netz eine Seite fehlen könnte, und so weit reicht ein neues. Das zweite ist größer, damit nicht
    /// jede Auswahl neu baut.
    /// </summary>
    private const int SideSlack = Step + 48, SideReach = 192;

    private sealed record Piece(T Mesh, Order Made)
    {
        public bool[]? Real => Made.Real;
    }

    private readonly Dictionary<FarKey, FarTile> _tiles = new();
    private readonly Dictionary<FarKey, Piece> _shown = new(), _ready = new();
    private readonly HashSet<FarKey> _wanted = new(), _stale = new(), _dirty = new();
    private readonly Dictionary<FarKey, Order> _building = new();
    private readonly List<FarKey> _missing = new();
    private List<FarKey> _order = new();
    private (int X, int Z, int Distance, int Sharpness) _aim;
    private bool _missingChanged, _settle;
    private int _coat;

    // Säulen aus Chunks: welche ihrer Chunks da sind (ein Bit je Höhe), welche Säulen fertig gebaut sind, welche der Server zurücknahm, deren Netze aber noch stehen
    private readonly Dictionary<(int X, int Z), int> _chunks = new();
    private readonly HashSet<(int X, int Z)> _whole = new(), _coming = new(), _leaving = new(), _held = new();

    /// <summary>Rechteck um alle fertigen Säulen: Nur darin lohnt es, die Säulen einer Kachel einzeln anzusehen. Gilt, solange <see cref="_boxStale"/> falsch ist.</summary>
    private (int X0, int Z0, int X1, int Z1) _box;
    private bool _boxStale = true;

    // Nach einer neuen Auswahl: was noch daraufhin anzusehen ist, ob sein Netz passt, und wie weit das gediehen ist
    private readonly List<FarKey> _check = new();
    private int _checked;

    /// <summary>So viel Arbeit (angesehene Säulen, je Kachel mindestens <see cref="CheckLeast"/>) tut ein Bild nach einer neuen Auswahl.</summary>
    private const int CheckBudget = 4096, CheckLeast = 32;

    /// <summary>Alles, was sein soll, fehlt oder veraltet ist, das Nächste zuerst. Dieselbe Liste bei jedem Aufruf.</summary>
    public IReadOnlyList<FarKey> Missing
    {
        get
        {
            if (!_missingChanged) return _missing;
            _missingChanged = false;
            _missing.Clear();
            foreach (var key in _order)
                if (!_tiles.ContainsKey(key) || _stale.Contains(key)) _missing.Add(key);
            return _missing;
        }
    }

    /// <summary>Säulen mit Chunks, die noch nicht fertig sind.</summary>
    public IReadOnlyCollection<(int X, int Z)> Coming => _coming;

    /// <summary>Zeigt hier das Fernland das Land? Dann bleiben die Netze der Chunks so lange unsichtbar.</summary>
    public bool Holds((int X, int Z) column) => _held.Contains(column);

    public int ShownCount => _shown.Count;
    public int WantedCount => _wanted.Count;

    /// <summary>Alles da und auf dem neuesten Stand?</summary>
    public bool Settled => Missing.Count == 0 && _building.Count == 0 && _ready.Count == 0 && _dirty.Count == 0 && _checked >= _check.Count && _wanted.SetEquals(_shown.Keys);

    // Was sich im letzten Settle geändert hat; der Zeichner übernimmt es im selben Bild
    public List<(FarKey Key, T Mesh)> Show { get; } = new();
    public List<(FarKey Key, T Mesh)> Hide { get; } = new();

    /// <summary>Netze, die niemand mehr sehen will, ehe sie zu sehen waren.</summary>
    public List<T> Wasted { get; } = new();

    /// <summary>Säulen, die jetzt anders gezeigt werden (<see cref="Holds"/>).</summary>
    public List<(int X, int Z)> Turned { get; } = new();

    /// <summary>Säulen ohne Chunks, deren alte Netze jetzt weg können.</summary>
    public List<(int X, int Z)> Gone { get; } = new();

    // ---------------- Auswahl ----------------

    /// <summary>
    /// Einmal je Bild, auch bei Entfernung 0: übernimmt, was angekommen und was veraltet ist (in dieser Reihenfolge), und nennt alles, was fehlt. Der Server meldet
    /// Änderungen auch, wenn die Fernsicht inzwischen aus ist; blieben sie liegen, wüchsen die Schlangen das ganze Spiel über.
    /// </summary>
    public void Follow(GameClient client, int x, int z, int distance, int sharpness)
    {
        Aim(x, z, System.Math.Min(distance, client.FarLimit), sharpness);
        while (client.FarArrived.TryDequeue(out var tile)) Take(tile);
        while (client.FarStale.TryDequeue(out var key)) Outdate(key);
        client.WishFarLand(Missing);
    }

    /// <summary>
    /// Sagt, wo der Spieler steht und wie weit er sieht. Entfernung 0 schaltet das Fernland aus. Einmal je Bild: Was nach einer neuen Auswahl neu zu bauen ist,
    /// stellt sich erst über die folgenden Bilder heraus, alles auf einmal hielte das Spiel an.
    /// </summary>
    public void Aim(int x, int z, int distance, int sharpness)
    {
        if (distance == _aim.Distance && sharpness == _aim.Sharpness && (distance == 0 || System.Math.Abs(x - _aim.X) < Step && System.Math.Abs(z - _aim.Z) < Step))
        {
            Check();
            return;
        }
        _aim = (x, z, distance, sharpness);
        _order = FarLand.Around(x, z, distance, sharpness);
        _wanted.Clear();
        _wanted.UnionWith(_order);
        foreach (var (key, piece) in _ready.ToList())
            if (!_wanted.Contains(key)) Waste(key, piece);
        _dirty.RemoveWhere(key => !_wanted.Contains(key) && !_shown.ContainsKey(key));
        _check.Clear();
        _checked = 0;
        _check.AddRange(_order);
        foreach (var key in _shown.Keys)
            if (!_wanted.Contains(key)) _check.Add(key);
        Trim();
        (_missingChanged, _settle) = (true, true);
    }

    /// <summary>Sieht sich ein Stück der Kacheln daraufhin an, ob ihr Netz noch passt, das Nächste zuerst.</summary>
    private void Check()
    {
        for (int budget = CheckBudget; _checked < _check.Count && budget > 0; _checked++)
        {
            var key = _check[_checked];
            // Ist sie inzwischen abgelöst, braucht sie nichts mehr
            if ((_wanted.Contains(key) || _shown.ContainsKey(key)) && Outdated(key)) _dirty.Add(key);
            var (x0, z0, x1, z1) = Within(key);
            budget -= CheckLeast + System.Math.Max(0, x1 - x0 + 1) * System.Math.Max(0, z1 - z0 + 1);
        }
    }

    private void Waste(FarKey key, Piece piece)
    {
        Wasted.Add(piece.Mesh);
        _ready.Remove(key);
    }

    /// <summary>Zu viel aufgehoben? Dann geht, was am weitesten weg ist.</summary>
    private void Trim()
    {
        var spare = _tiles.Keys.Where(k => !_wanted.Contains(k) && !_shown.ContainsKey(k)).ToList();
        if (_aim.Distance > 0 && spare.Count <= Kept) return;
        foreach (var key in spare.OrderBy(k => k.Away(_aim.X, _aim.Z)).Skip(_aim.Distance > 0 ? Kept : 0))
        {
            _tiles.Remove(key);
            _stale.Remove(key);
        }
    }

    /// <summary>Eine Kachel ist angekommen.</summary>
    public void Take(FarTile tile)
    {
        var key = tile.Key;
        if (_aim.Distance == 0) return;
        _tiles[key] = tile;
        _stale.Remove(key);
        _missingChanged = true;
        if (_wanted.Contains(key) || _shown.ContainsKey(key)) _dirty.Add(key);
    }

    /// <summary>Dort hat jemand gebaut oder gefällt: neu anfragen, bis dahin bleibt zu sehen, was war.</summary>
    public void Outdate(FarKey key)
    {
        if (!_tiles.ContainsKey(key)) return;
        if (_wanted.Contains(key) || _shown.ContainsKey(key)) _stale.Add(key);
        else _tiles.Remove(key);
        _missingChanged = true;
    }

    /// <summary>Alles neu bauen, das Alte bleibt so lange stehen (neuer Tag: Schnee und Eis liegen anders).</summary>
    public void Repaint()
    {
        _coat++;
        foreach (var key in _order)
            if (_tiles.ContainsKey(key)) _dirty.Add(key);
        foreach (var key in _shown.Keys)
            if (_tiles.ContainsKey(key)) _dirty.Add(key);
    }

    // ---------------- Säulen aus Chunks ----------------

    private static FarKey KeyOf((int X, int Z) column, int level)
    {
        int shift = level + 2; // eine Kachel der Stufe 0 hat vier Säulen je Seite
        return new FarKey((byte)level, column.X >> shift, column.Z >> shift);
    }

    private const int Finest = 5; // ab dieser Stufe ist eine Zelle größer als eine Säule, dort wird nichts freigelassen

    private static int Spot(FarKey key, (int X, int Z) column)
    {
        int shift = key.Level + 2;
        return (column.Z - (key.Z << shift) << shift) + column.X - (key.X << shift);
    }

    private static bool Leaves(FarKey key, Piece piece, (int X, int Z) column) => piece.Real is { } real && real[Spot(key, column)];

    /// <summary>Die gezeigte Kachel über einer Säule.</summary>
    private (FarKey Key, Piece Piece)? Over((int X, int Z) column)
    {
        for (int level = 0; level < FarLand.Levels; level++)
        {
            var key = KeyOf(column, level);
            if (_shown.TryGetValue(key, out var piece)) return (key, piece);
        }
        return null;
    }

    private void Touch((int X, int Z) column)
    {
        for (int level = 0; level < Finest; level++)
        {
            var key = KeyOf(column, level);
            if (_tiles.ContainsKey(key) && (_wanted.Contains(key) || _shown.ContainsKey(key))) _dirty.Add(key);
        }
        _settle = true;
    }

    public void ChunkCame(ChunkPos pos)
    {
        var column = (pos.X, pos.Z);
        int here = _chunks.GetValueOrDefault(column);
        _chunks[column] = here | 1 << pos.Y;
        if (here > 0) return;
        _coming.Add(column);
        Judge(column);
    }

    /// <summary>Alle Chunks der Säule sind gebaut: Von jetzt an zeigt sie sich selbst, sobald die Kachel darüber ihr Platz macht.</summary>
    public void ColumnDone((int X, int Z) column)
    {
        if (!_coming.Remove(column)) return;
        _whole.Add(column);
        _boxStale = true;
        if (_leaving.Remove(column)) Gone.Add(column); // stand noch von vorhin da
        Touch(column);
        Judge(column);
    }

    /// <summary>Ein Chunk geht. Wahr: Sein Netz soll stehen bleiben, bis die Säule in <see cref="Gone"/> steht.</summary>
    public bool ChunkLeft(ChunkPos pos)
    {
        var column = (pos.X, pos.Z);
        int here = _chunks.GetValueOrDefault(column) & ~(1 << pos.Y);
        if (here > 0) _chunks[column] = here;
        else _chunks.Remove(column);
        if (_whole.Remove(column))
        {
            _boxStale = true;
            if (Over(column) is { } over && Leaves(over.Key, over.Piece, column)) _leaving.Add(column);
            if (here > 0) _coming.Add(column);
            Touch(column);
        }
        if (here == 0) _coming.Remove(column);
        Judge(column);
        return _leaving.Contains(column);
    }

    /// <summary>Nimmt <see cref="ColumnDone"/> zurück, die Säule wird wieder grob gezeigt (für die Probe).</summary>
    public void Reopen((int X, int Z) column)
    {
        if (!_whole.Remove(column)) return;
        _boxStale = true;
        _coming.Add(column);
        Touch(column);
        Judge(column);
    }

    /// <summary>Wer zeigt diese Säule?</summary>
    private void Judge((int X, int Z) column)
    {
        var over = Over(column);
        bool far = over is { } o && !Leaves(o.Key, o.Piece, column);
        if (_leaving.Contains(column) && (far || over is null))
        {
            _leaving.Remove(column);
            Gone.Add(column);
        }
        bool hold = _chunks.ContainsKey(column) && (far || _leaving.Contains(column));
        if (hold ? _held.Add(column) : _held.Remove(column)) Turned.Add(column);
    }

    // ---------------- Bauen ----------------

    /// <summary>Der nächste Auftrag, das Nächste zuerst; null, wenn gerade nichts zu bauen ist.</summary>
    public Order? Next()
    {
        if (_dirty.Count == 0) return null;
        foreach (var key in _order)
            if (_dirty.Contains(key) && !_building.ContainsKey(key)) return Start(key);
        foreach (var key in _dirty)
            if (!_building.ContainsKey(key)) return Start(key);
        return null;
    }

    private Order Start(FarKey key)
    {
        _dirty.Remove(key);
        return _building[key] = new Order(key, _tiles[key], RealIn(key), _coat, FarMesher.SidesSeen(key, _aim.X, _aim.Z, SideReach));
    }

    /// <summary>Die Säulen der Kachel, die im Rechteck der fertigen liegen; leer (erste hinter der letzten), wenn keine oder die Kachel zu grob ist.</summary>
    private (int X0, int Z0, int X1, int Z1) Within(FarKey key)
    {
        if (key.Level >= Finest || _whole.Count == 0) return (0, 0, -1, -1);
        if (_boxStale)
        {
            _boxStale = false;
            _box = (int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
            foreach (var (x, z) in _whole)
                _box = (System.Math.Min(_box.X0, x), System.Math.Min(_box.Z0, z), System.Math.Max(_box.X1, x), System.Math.Max(_box.Z1, z));
        }
        int columns = key.Span / WorldConstants.ChunkSize, left = key.X * columns, top = key.Z * columns;
        return (System.Math.Max(left, _box.X0), System.Math.Max(top, _box.Z0), System.Math.Min(left + columns - 1, _box.X1), System.Math.Min(top + columns - 1, _box.Z1));
    }

    private bool[]? RealIn(FarKey key)
    {
        var (x0, z0, x1, z1) = Within(key);
        if (x0 > x1 || z0 > z1) return null;
        int columns = key.Span / WorldConstants.ChunkSize, left = key.X * columns, top = key.Z * columns;
        bool[]? real = null;
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            if (_whole.Contains((x, z))) (real ??= new bool[columns * columns])[(z - top) * columns + x - left] = true;
        return real;
    }

    /// <summary>Ein Auftrag ist fertig; <paramref name="mesh"/> ist null, wenn er scheiterte.</summary>
    public void Finish(Order order, T? mesh)
    {
        var key = order.Key;
        _building.Remove(key);
        if (mesh is null) return;
        if (!_wanted.Contains(key) && !_shown.ContainsKey(key))
        {
            Wasted.Add(mesh);
            return;
        }
        if (_ready.TryGetValue(key, out var older)) Waste(key, older);
        _ready[key] = new Piece(mesh, order);
        _settle = true;
    }

    /// <summary>Gibt es Daten, aber noch kein Netz (auch keines in Arbeit), das zu ihnen und zu den Säulen passt, die gerade echt sind?</summary>
    private bool Outdated(FarKey key)
    {
        if (!_tiles.TryGetValue(key, out var tile)) return false;
        var last = _building.GetValueOrDefault(key) ?? (_ready.GetValueOrDefault(key) ?? _shown.GetValueOrDefault(key))?.Made;
        int seen = FarMesher.SidesSeen(key, _aim.X, _aim.Z, SideSlack);
        return last is null || last.Tile != tile || last.Coat != _coat || (last.Sides & seen) != seen || !(last.Real ?? []).AsSpan().SequenceEqual(RealIn(key) ?? []);
    }

    /// <summary>
    /// Darf dieses Netz jetzt erscheinen? Nicht, wenn es Platz für echtes Land lässt, das inzwischen fort ist, und nicht, wenn es Land verdeckte, das sich schon
    /// selbst zeigt.
    /// </summary>
    private bool Fits(FarKey key, Piece piece)
    {
        if (key.Level >= Finest) return true;
        if (piece.Real is not { } real)
        {
            // Ohne Lücke für echtes Land stört nur eine fertige Säule, die sich selbst zeigt; außerhalb ihres Rechtecks gibt es keine
            var (left, top, right, bottom) = Within(key);
            for (int z = top; z <= bottom; z++)
            for (int x = left; x <= right; x++)
                if (_whole.Contains((x, z)) && !_held.Contains((x, z))) return false;
            return true;
        }
        int columns = key.Span / WorldConstants.ChunkSize, x0 = key.X * columns, z0 = key.Z * columns;
        for (int z = 0; z < columns; z++)
        for (int x = 0; x < columns; x++)
        {
            var column = (x0 + x, z0 + z);
            if (real[z * columns + x] ? !_whole.Contains(column) && !_leaving.Contains(column) : _whole.Contains(column) && !_held.Contains(column)) return false;
        }
        return true;
    }

    // ---------------- Ablösen ----------------

    private readonly HashSet<FarKey> _waiting = new();
    private readonly List<FarKey> _step = new();

    /// <summary>Löst ab, was abgelöst werden kann, und füllt <see cref="Show"/>, <see cref="Hide"/>, <see cref="Turned"/>, <see cref="Gone"/>.</summary>
    public void Settle()
    {
        if (!_settle) return;
        _settle = false;
        _step.Clear();
        foreach (var (key, piece) in _ready)
            if (!Fits(key, piece)) _step.Add(key);
        foreach (var key in _step)
        {
            Waste(key, _ready[key]);
            if (_tiles.ContainsKey(key)) _dirty.Add(key);
        }

        // Dieselbe Kachel, neu gebaut
        bool changed = false;
        _step.Clear();
        foreach (var key in _ready.Keys)
            if (_shown.ContainsKey(key)) _step.Add(key);
        foreach (var key in _step)
        {
            Take(key);
            changed = true;
        }

        // Feiner statt gröber: erst wenn alle feinen da sind
        _waiting.Clear();
        foreach (var key in _order)
            if (!_shown.ContainsKey(key) && !_ready.ContainsKey(key) && Coarser(key) is { } above) _waiting.Add(above);
        _step.Clear();
        foreach (var key in _shown.Keys)
        {
            // Ist der Spieler gesprungen, stünde er sonst mitten in einer ganz groben Kachel
            if (_wanted.Contains(key) || _waiting.Contains(key) && !(key.Level >= Finest && key.Away(_aim.X, _aim.Z) < 512)) continue;
            // Gröber statt feiner: erst wenn die grobe da ist; ist hier gar nichts mehr gewünscht, gleich
            if (WantedAbove(key) is { } above && !_ready.ContainsKey(above) && !_shown.ContainsKey(above)) continue;
            _step.Add(key);
        }
        foreach (var key in _step)
        {
            var mesh = _shown[key].Mesh;
            int now = Show.FindIndex(s => s.Mesh == mesh);
            if (now < 0) Hide.Add((key, mesh));
            else
            {
                Show.RemoveAt(now); // kam und ging im selben Bild
                Wasted.Add(mesh);
            }
            _shown.Remove(key);
            _dirty.Remove(key);
            changed = true;
        }
        _step.Clear();
        foreach (var key in _ready.Keys)
            if (Coarser(key) is null && !FinerStays(key)) _step.Add(key);
        foreach (var key in _step)
        {
            Take(key);
            changed = true;
        }
        if (_aim.Distance == 0)
        {
            _tiles.Clear();
            _stale.Clear();
            _dirty.Clear();
        }
        if (!changed) return;
        foreach (var column in _chunks.Keys) Judge(column);
        if (_leaving.Count > 0)
            foreach (var column in _leaving.ToList()) Judge(column);

        void Take(FarKey key)
        {
            var piece = _ready[key];
            _ready.Remove(key);
            if (_shown.TryGetValue(key, out var old)) Hide.Add((key, old.Mesh));
            _shown[key] = piece;
            Show.Add((key, piece.Mesh));
        }
    }

    /// <summary>Die gezeigte gröbere Kachel über dieser.</summary>
    private FarKey? Coarser(FarKey key)
    {
        while (key.Level < FarLand.Levels - 1)
            if (_shown.ContainsKey(key = key.Parent)) return key;
        return null;
    }

    private FarKey? WantedAbove(FarKey key)
    {
        while (key.Level < FarLand.Levels - 1)
            if (_wanted.Contains(key = key.Parent)) return key;
        return null;
    }

    /// <summary>Steht unter dieser Kachel noch eine feinere, die nicht weichen kann?</summary>
    private bool FinerStays(FarKey key)
    {
        foreach (var other in _shown.Keys)
            if (other.Level < key.Level && other.X >> key.Level - other.Level == key.X && other.Z >> key.Level - other.Level == key.Z) return true;
        return false;
    }
}
