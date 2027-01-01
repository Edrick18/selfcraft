using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>
/// Was ein Spiel von den Bildern weiß: Titel, Punkte, gedruckte Texte. Unbekanntes wird bestellt, wenn es jemand sehen will, in kleinen Paketen; das
/// Älteste wird vergessen, sobald es zu viele sind. Dazu die eigene Aufnahme, bis der Server sie haben will.
/// </summary>
public sealed class PictureBook(Action<ContentMsg> send)
{
    /// <summary>So viele Bilder bleiben im Speicher (rund 6 MB), so viele sind höchstens gleichzeitig bestellt, und so lange gilt eine Bestellung (Sekunden).</summary>
    public const int Most = 512, Ordered = 32;
    private const double Patience = 20;

    private sealed class Entry
    {
        public byte[]? Data;
        public bool Gone;
        public long Used;
    }

    private sealed class Order
    {
        public double Until;
        public byte[] Parts = [];
        public int Got;
    }

    private readonly Dictionary<int, Entry> _here = [];
    private readonly Dictionary<int, Order> _orders = [];
    private readonly HashSet<int> _wanted = [];
    private readonly Dictionary<int, SheetTextMsg?> _texts = [];
    private long _use;
    private double _now;

    /// <summary>Titel, Verfasser und Tag nach Nummer.</summary>
    public Dictionary<int, PictureHead> Heads { get; } = [];

    /// <summary>Die Bilder des Albums in der Hand, sobald es offen ist.</summary>
    public IReadOnlyList<AlbumPage> Album { get; private set; } = [];
    public event Action? AlbumChanged;

    /// <summary>Die Punkte eines Bilds, oder null, solange sie unterwegs sind; dann fragt das Spiel danach.</summary>
    public byte[]? Get(int id)
    {
        if (id == 0) return null;
        if (_here.TryGetValue(id, out var e))
        {
            e.Used = ++_use;
            return e.Data;
        }
        if (!_orders.ContainsKey(id)) _wanted.Add(id);
        return null;
    }

    /// <summary>Gibt es dieses Bild nicht mehr?</summary>
    public bool IsGone(int id) => id == 0 || _here.TryGetValue(id, out var e) && e.Gone;

    /// <summary>Ein gedruckter Text, oder null, solange er unterwegs ist.</summary>
    public SheetTextMsg? Text(int id)
    {
        if (_texts.TryGetValue(id, out var text)) return text;
        _texts[id] = null;
        send(new SheetTextMsg(id, "", "", ""));
        return null;
    }

    /// <summary>Jedes Bild des Spiels: bestellen, was fehlt.</summary>
    public void Update(double seconds)
    {
        _now += seconds;
        foreach (var (id, order) in _orders.ToList())
            if (_now > order.Until) _orders.Remove(id); // verloren gegangen: beim nächsten Hinsehen noch einmal
        if (_shot is { } shot && _now > shot.Until) _shot = null;
        int room = System.Math.Min(PictureWantMsg.Most, Ordered - _orders.Count);
        if (_wanted.Count == 0 || room <= 0) return;
        int[] ask = [.. _wanted.Take(room)];
        foreach (int id in ask)
        {
            _wanted.Remove(id);
            _orders[id] = new Order { Until = _now + Patience };
        }
        send(new PictureWantMsg(ask));
    }

    // ---------------- Eigene Aufnahme ----------------

    private sealed record Shot(byte[] Data, double Until);
    private Shot? _shot;

    /// <summary>Der Server hat geantwortet: Das Bild ist unterwegs (true) oder wird nichts.</summary>
    public event Action<bool>? Answered;

    /// <summary>Wartet gerade eine Aufnahme auf den Server?</summary>
    public bool Busy => _shot is not null;

    /// <summary>Auslösen: Das Bild (192 × 128, drei Bytes je Punkt) entsteht jetzt, geschickt wird es, sobald der Server es erlaubt.</summary>
    public bool Expose(PictureUse use, BlockPos pos, ReadOnlySpan<byte> rgb)
    {
        if (_shot is not null) return false;
        _shot = new Shot(PictureCodec.Encode(rgb), _now + 10);
        send(new PictureAskMsg(use, pos));
        return true;
    }

    /// <summary>Nur fragen, ohne Bild: Die leere Sofortbildkamera nimmt sich neuen Film.</summary>
    public void Reload() => send(new PictureAskMsg(PictureUse.Instant, default));

    // ---------------- Antworten ----------------

    internal void Apply(StudioMsg msg)
    {
        switch (msg)
        {
            case PictureHeadsMsg m:
                foreach (var (id, head) in m.Heads) Heads[id] = head;
                break;
            case PictureGoMsg m:
                var shot = _shot;
                _shot = null;
                if (m.Token != 0 && shot is not null)
                    for (int at = 0, part = 0; at < shot.Data.Length; at += PicturePartMsg.Size, part++)
                        send(new PicturePartMsg(m.Token, (byte)part, shot.Data[at..System.Math.Min(shot.Data.Length, at + PicturePartMsg.Size)]));
                Answered?.Invoke(m.Token != 0 && shot is not null);
                break;
            case PictureDataMsg m:
                Take(m);
                break;
            case SheetTextMsg m:
                _texts[m.Id] = m;
                break;
            case AlbumMsg m:
                Album = m.Pages;
                AlbumChanged?.Invoke();
                break;
        }
    }

    private void Take(PictureDataMsg m)
    {
        if (m.Parts == 0)
        {
            _orders.Remove(m.Id);
            Keep(m.Id, null);
            return;
        }
        if (!_orders.TryGetValue(m.Id, out var order) || m.Part != order.Got || m.Parts > PictureCodec.Bytes / PicturePartMsg.Size + 1) return;
        order.Parts = [.. order.Parts, .. m.Data];
        order.Until = _now + Patience;
        if (++order.Got < m.Parts) return;
        _orders.Remove(m.Id);
        Keep(m.Id, order.Parts);
    }

    private void Keep(int id, byte[]? data)
    {
        _wanted.Remove(id);
        _here[id] = new Entry { Data = data, Gone = data is null, Used = ++_use };
        if (_here.Count <= Most) return;
        foreach (var (old, _) in _here.OrderBy(e => e.Value.Used).Take(Most / 8).ToList()) _here.Remove(old);
    }
}
