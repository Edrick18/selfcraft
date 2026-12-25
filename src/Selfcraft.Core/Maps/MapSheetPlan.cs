namespace Selfcraft.Core.Maps;

/// <summary>
/// Bestellt die Kartenbilder bei <see cref="MapStore"/>: was gebraucht wird und fehlt oder veraltet ist, das Wichtigste zuerst. Wie frisch ein Bild
/// ist, sagt allein sein eigener Stand (<see cref="MapSheet.Stamp"/>), nicht der Augenblick der Bestellung: Unterwegs kann sich seine Kachel ändern.
/// </summary>
public sealed class MapSheetPlan(MapStore store)
{
    /// <summary>So viele Bilder (je etwa 0,65 MB) bleiben mindestens liegen; braucht ein großer Bildschirm mehr, werden es mehr.</summary>
    public const int Kept = 48;

    private sealed class Entry
    {
        public int Stamp;     // Stand der Kacheln in diesem Bild
        public int Seen = -1; // bis zu diesem Stand der Karte ist geprüft, dass es noch stimmt
        public double Built;
        public long Used;
    }

    private readonly Dictionary<SheetKey, Entry> _entries = new();
    private readonly Queue<MapSheet> _ready = new();
    private readonly List<(double Rank, SheetKey Key)> _wanted = [];
    private double _time;
    private long _frame;
    private bool _open;

    /// <summary>Ist alles, was zuletzt gebraucht wurde, gebaut und auf dem neuesten Stand (für den Probelauf)?</summary>
    public bool Complete => !_open && _ready.Count == 0;

    /// <summary>Dieses Bild gibt es gleich zu sehen, kleiner Rang zuerst. Ab <see cref="Ahead"/> nur vorsorglich, für das Ziehen.</summary>
    public void Want(SheetKey key, double rank) => _wanted.Add((rank, key));

    public const double Ahead = 1e6;

    /// <summary>
    /// Je Bild des Spiels einmal, nachdem alles genannt ist: liefert höchstens <paramref name="most"/> fertige Bilder und bestellt, was noch fehlt.
    /// <paramref name="drop"/> bekommt die Bilder, die niemand mehr braucht.
    /// </summary>
    public List<MapSheet> Step(double delta, int most, Action<SheetKey> drop)
    {
        _time += delta;
        _frame++;
        while (store.TryTake(out var sheet)) _ready.Enqueue(sheet);
        var done = new List<MapSheet>();
        while (done.Count < most && _ready.TryDequeue(out var sheet))
        {
            if (!_entries.TryGetValue(sheet.Key, out var entry)) _entries[sheet.Key] = entry = new Entry { Used = _frame };
            (entry.Stamp, entry.Built, entry.Seen) = (sheet.Stamp, _time, -1);
            done.Add(sheet);
        }

        var orders = new List<SheetKey>();
        _open = false;
        foreach (var (rank, key) in _wanted.OrderBy(w => w.Rank))
        {
            var entry = _entries.GetValueOrDefault(key);
            if (entry is not null)
            {
                entry.Used = _frame;
                if (entry.Seen == store.Version) continue;
                if (store.StampOf(key) == entry.Stamp)
                {
                    entry.Seen = store.Version;
                    continue;
                }
                // Beim Laufen kommt ständig etwas dazu: ein Bild nicht öfter als einmal je Sekunde neu bauen, grobe noch seltener
                if (_time - entry.Built < (key.Level < 2 ? 1 : 3)) continue;
            }
            if (rank < Ahead) _open = true;
            if (_ready.Any(r => r.Key == key) || store.Waits(key)) continue;
            orders.Add(key);
        }
        store.Order(orders);

        int keep = System.Math.Max(Kept, _wanted.Count + 8);
        if (_entries.Count > keep * 2)
            foreach (var (key, _) in _entries.Where(e => e.Value.Used < _frame).OrderBy(e => e.Value.Used).Take(_entries.Count - keep).ToList())
            {
                _entries.Remove(key);
                drop(key);
            }
        _wanted.Clear();
        return done;
    }
}
