using System.Net;

namespace Selfcraft.Core.Server;

/// <summary>
/// Bremst das Durchprobieren von Passwörtern, je Adresse: Die ersten Fehlversuche sind frei (Vertipper), danach wartet die Adresse, jedes Mal doppelt
/// so lange. Kommen von überall her viele zugleich, lassen die Absagen länger auf sich warten. Nur der Server-Takt fasst das an.
/// </summary>
public sealed class LoginGuard
{
    /// <summary>Mit dem so vielten falschen Passwort beginnt das Warten.</summary>
    public const int FreeTries = 5;

    public static readonly TimeSpan FirstLock = TimeSpan.FromSeconds(30), LongestLock = TimeSpan.FromMinutes(10);

    /// <summary>So lange ohne Fehlversuch, und die Adresse beginnt von vorn.</summary>
    public static readonly TimeSpan Forget = TimeSpan.FromMinutes(30);

    private const int Kept = 4096, Crowd = 30;

    private readonly Dictionary<IPAddress, (int Failures, DateTime Last, DateTime Until)> _from = new();
    private readonly Queue<DateTime> _lately = new(); // Fehlversuche aller Adressen in der letzten Minute

    public TimeSpan LockedFor(IPAddress from, DateTime now) =>
        _from.TryGetValue(from, out var seen) && seen.Until > now ? seen.Until - now : TimeSpan.Zero;

    public void Failed(IPAddress from, DateTime now)
    {
        bool known = _from.TryGetValue(from, out var seen);
        if (known && now - seen.Last > Forget) seen = default;
        // Das Verzeichnis wächst nicht ohne Ende: Ist es voll, geht der älteste Eintrag
        if (!known && _from.Count >= Kept) _from.Remove(_from.MinBy(e => e.Value.Last).Key);
        int failures = seen.Failures + 1;
        var wait = failures < FreeTries ? TimeSpan.Zero : FirstLock * (1 << System.Math.Min(failures - FreeTries, 10));
        _from[from] = (failures, now, now + (wait < LongestLock ? wait : LongestLock));
        _lately.Enqueue(now);
        Trim(now);
    }

    public void Succeeded(IPAddress from) => _from.Remove(from);

    /// <summary>Um so viel länger wartet eine Absage gerade (1 = gewöhnlich).</summary>
    public int Slowdown(DateTime now)
    {
        Trim(now);
        return _lately.Count > Crowd ? 3 : 1;
    }

    private void Trim(DateTime now)
    {
        while (_lately.Count > 0 && (now - _lately.Peek() > TimeSpan.FromMinutes(1) || _lately.Count > Kept)) _lately.Dequeue();
    }
}

/// <summary>
/// Wie viele Fremde zugleich angenommen, aber noch nicht angemeldet sein dürfen, zusammen und je Adresse. Jede Verbindung kostet zwei Fäden;
/// ohne Grenze legt ein Einzelner den Server damit lahm.
/// </summary>
public sealed class PendingSlots(int total, int perAddress)
{
    private readonly Dictionary<IPAddress, int> _from = new();
    private int _count;

    public bool TryEnter(IPAddress from)
    {
        lock (_from)
        {
            int mine = _from.GetValueOrDefault(from);
            if (_count >= total || mine >= perAddress) return false;
            _from[from] = mine + 1;
            _count++;
            return true;
        }
    }

    public void Leave(IPAddress from)
    {
        lock (_from)
        {
            if (!_from.TryGetValue(from, out int mine)) return;
            if (mine <= 1) _from.Remove(from);
            else _from[from] = mine - 1;
            _count--;
        }
    }
}
