using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Nimmt die Wünsche nach Fernland an und verteilt sie auf eigene Threads: reihum über die Spieler, für jeden das nächste Land zuerst. Jeder Wunsch endet mit
/// einer Antwort (<see cref="FarTileMsg"/> oder <see cref="FarRefuseMsg"/>), oder das Spiel hat ihn selbst zurückgenommen. Fertige Kacheln bleiben gepackt
/// liegen, damit Umkehren und ein zweiter Spieler nichts kosten.
/// </summary>
/// <param name="make">Erzeugt eine Kachel, wird von mehreren Threads zugleich gerufen.</param>
/// <param name="limit">So weit (Blöcke) reicht das Fernland dieses Servers.</param>
/// <param name="jobs">So viele Kacheln entstehen höchstens zugleich.</param>
public sealed class FarDesk(Func<FarKey, FarTile> make, int limit, int jobs, Action<string> log) : IDisposable
{
    /// <summary>
    /// So viel weiter (Blöcke) nimmt der Server Wünsche an, als er zeigt: Das Spiel weiß von seinem Spieler etwas früher, wo er steht, und am Rand gälte ein
    /// Wunsch sonst mal als erlaubt und mal nicht.
    /// </summary>
    public const int Slack = 128;

    /// <summary>So viele Bytes fertiger Kacheln bleiben liegen; bei 8192 Blöcken Weite braucht ein Spieler etwa vier Millionen.</summary>
    public const long MostKept = 48L << 20;

    /// <summary>Wartet so viel auf den Weg zum Spiel, ruht sein Fernland: Die Chunks um den Spieler gehen über dieselbe Leitung.</summary>
    private const int LineFull = 24;

    /// <summary>Ein Spieler mit seinen offenen Wünschen.</summary>
    /// <param name="send">Schickt ihm eine Nachricht, von jedem Thread aus.</param>
    /// <param name="pending">So viele Nachrichten warten noch auf den Weg zu ihm.</param>
    public sealed class Seat(Action<IMessage> send, Func<int> pending)
    {
        internal readonly List<FarKey> Open = [];
        internal int X, Z;
        internal bool Gone;
        internal void Send(IMessage msg) => send(msg);
        internal bool Ready => Open.Count > 0 && pending() < LineFull;
    }

    private sealed class Work(FarKey key, int stand, Seat first)
    {
        public readonly FarKey Key = key;
        public readonly int Stand = stand;
        public readonly List<Seat> For = [first];
        public bool Old; // das Land hat sich geändert, während die Kachel entstand
    }

    private sealed record Kept(FarKey Key, byte[] Packed);

    private readonly Lock _lock = new();
    private readonly List<Seat> _seats = [];
    private readonly List<Work> _works = []; // was gerade entsteht, höchstens so viele wie Threads
    private readonly Dictionary<FarKey, LinkedListNode<Kept>> _kept = [];
    private readonly LinkedList<Kept> _byUse = new(); // zuletzt gebrauchte vorn
    private int _running, _turn, _stand;
    private long _keptBytes;
    private bool _closed;

    /// <summary>So viele Kacheln sind schon entstanden (zum Messen).</summary>
    public int Made { get; private set; }

    public Seat Enter(Action<IMessage> send, Func<int> pending)
    {
        var seat = new Seat(send, pending);
        lock (_lock) _seats.Add(seat);
        return seat;
    }

    public void Leave(Seat seat)
    {
        lock (_lock)
        {
            seat.Gone = true;
            seat.Open.Clear();
            _seats.Remove(seat);
            foreach (var w in _works) w.For.Remove(seat);
        }
    }

    /// <summary>Wo der Spieler steht. Einmal je Takt; weckt auch Threads, wenn seine Leitung wieder frei ist.</summary>
    public void Move(Seat seat, int x, int z)
    {
        lock (_lock)
        {
            (seat.X, seat.Z) = (x, z);
            if (seat.Open.Count > 0) Start();
        }
    }

    /// <summary>
    /// Nimmt Wünsche an und andere zurück. Was zu weit weg liegt, für seine Entfernung zu fein ist oder zu viel wird, lehnt der Server gleich ab; so bestimmt
    /// allein der Ort des Spielers, wie viele verschiedene Kacheln er verlangen kann.
    /// </summary>
    public void Wish(Seat seat, IReadOnlyList<FarKey> keys, IReadOnlyList<FarKey> drop)
    {
        List<FarKey>? refused = null;
        lock (_lock)
        {
            if (seat.Gone) return;
            if (drop.Count > 0)
            {
                var gone = new HashSet<FarKey>(drop);
                seat.Open.RemoveAll(gone.Contains);
                foreach (var w in _works)
                    if (gone.Contains(w.Key)) w.For.Remove(seat);
            }
            foreach (var key in keys)
            {
                if (seat.Open.Contains(key) || _works.Any(w => w.Key == key && !w.Old && w.For.Contains(seat))) continue; // die Antwort kommt schon
                if (seat.Open.Count < FarWishMsg.MostOpen && Allowed(seat, key)) seat.Open.Add(key);
                else (refused ??= []).Add(key);
            }
            Start();
        }
        if (refused is not null) seat.Send(new FarRefuseMsg(refused));
    }

    /// <summary>In diesen Kacheln hat sich das Land geändert: Fertige zählen nicht mehr. Gibt den Stand zurück, den die <see cref="FarStaleMsg"/> nennt.</summary>
    public int Stale(IEnumerable<FarKey> keys)
    {
        lock (_lock)
        {
            _stand++;
            foreach (var key in keys)
            {
                if (_kept.TryGetValue(key, out var node)) Forget(node);
                foreach (var w in _works) w.Old |= w.Key == key;
            }
            return _stand;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _closed = true;
            foreach (var s in _seats) s.Open.Clear();
        }
    }

    private bool Allowed(Seat seat, FarKey key) =>
        key.Level < FarLand.Levels && key.Away(seat.X, seat.Z) <= System.Math.Min(limit, FarLand.NeededUntil(key.Level)) + Slack;

    /// <summary>Weckt Threads, solange Arbeit wartet. Sie haben wenig Vorrang: Takt und Chunks gehen vor.</summary>
    private void Start()
    {
        if (_closed) return;
        int waiting = 0;
        foreach (var s in _seats)
            if (s.Ready) waiting += s.Open.Count;
        for (; _running < System.Math.Min(jobs, waiting); _running++)
            new Thread(Run) { IsBackground = true, Name = "Selfcraft Fernland", Priority = ThreadPriority.BelowNormal }.Start();
    }

    private void Run()
    {
        while (true)
        {
            Seat seat;
            Work? work = null;
            byte[]? packed;
            List<FarKey>? refused;
            int stand;
            lock (_lock)
            {
                if (_closed || Next() is not { } next) { _running--; return; }
                seat = next;
                refused = TooFar(seat);
                if (refused is not null) (stand, packed) = (0, null);
                else
                {
                    var key = TakeNearest(seat);
                    stand = _stand;
                    packed = Recall(key);
                    if (packed is null)
                    {
                        if (_works.Find(w => w.Key == key && !w.Old) is { } same) { same.For.Add(seat); continue; } // entsteht gerade für einen anderen
                        _works.Add(work = new Work(key, stand, seat));
                    }
                }
            }
            if (refused is not null) seat.Send(new FarRefuseMsg(refused));
            else if (work is null) seat.Send(new FarPackedMsg(packed!, stand));
            else Make(work);
        }
    }

    private void Make(Work work)
    {
        byte[]? packed = null;
        try { packed = FarPackedMsg.Pack(make(work.Key)); }
        catch (Exception e) { log($"Fernland {work.Key} konnte nicht erzeugt werden: {e.Message}"); }
        Seat[] seats;
        lock (_lock)
        {
            seats = [.. work.For];
            _works.Remove(work);
            if (packed is not null)
            {
                Made++;
                if (!work.Old) Keep(work.Key, packed);
            }
        }
        foreach (var s in seats) s.Send(packed is null ? new FarRefuseMsg([work.Key]) : new FarPackedMsg(packed, work.Stand));
    }

    /// <summary>Der nächste Spieler an der Reihe, der etwas will und dessen Leitung frei ist.</summary>
    private Seat? Next()
    {
        for (int i = 0; i < _seats.Count; i++)
        {
            var seat = _seats[(_turn + i) % _seats.Count];
            if (!seat.Ready) continue;
            _turn = (_turn + i + 1) % _seats.Count;
            return seat;
        }
        return null;
    }

    /// <summary>Wünsche, die der Spieler inzwischen hinter sich gelassen hat: heraus damit, null ohne solche.</summary>
    private List<FarKey>? TooFar(Seat seat)
    {
        List<FarKey>? found = null;
        for (int i = seat.Open.Count - 1; i >= 0; i--)
        {
            if (Allowed(seat, seat.Open[i])) continue;
            (found ??= []).Add(seat.Open[i]);
            seat.Open.RemoveAt(i);
        }
        return found;
    }

    private static FarKey TakeNearest(Seat seat)
    {
        int best = 0, away = int.MaxValue;
        for (int i = 0; i < seat.Open.Count; i++)
            if (seat.Open[i].Away(seat.X, seat.Z) is var d && d < away) (best, away) = (i, d);
        var key = seat.Open[best];
        seat.Open.RemoveAt(best);
        return key;
    }

    private byte[]? Recall(FarKey key)
    {
        if (!_kept.TryGetValue(key, out var node)) return null;
        _byUse.Remove(node);
        _byUse.AddFirst(node);
        return node.Value.Packed;
    }

    private void Keep(FarKey key, byte[] packed)
    {
        if (_kept.TryGetValue(key, out var old)) Forget(old);
        _kept[key] = _byUse.AddFirst(new Kept(key, packed));
        _keptBytes += packed.Length;
        while (_keptBytes > MostKept && _byUse.Last is { } last) Forget(last);
    }

    private void Forget(LinkedListNode<Kept> node)
    {
        _byUse.Remove(node);
        _kept.Remove(node.Value.Key);
        _keptBytes -= node.Value.Packed.Length;
    }
}
