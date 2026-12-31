using System.Net;

namespace Selfcraft.Core.Net;

/// <summary>
/// Bremse für Auskünfte an Unbekannte: Jede Adresse hat ein paar frei und bekommt langsam neue dazu, und alle zusammen auch. Was darüber liegt, bleibt
/// ohne Antwort. So lässt sich der Server weder beschäftigen noch dazu bringen, andere mit Antworten zuzuschütten.
/// </summary>
public sealed class QueryGate(double burst = 10, double perSecond = 1, double totalBurst = 60, double totalPerSecond = 30)
{
    private const int Kept = 2048;

    private readonly object _lock = new();
    private readonly Dictionary<IPAddress, (double Left, DateTime At)> _from = new();
    private (double Left, DateTime At) _all = (totalBurst, DateTime.MinValue);

    /// <summary>So viele Adressen merkt sich die Bremse gerade.</summary>
    public int Known { get { lock (_lock) return _from.Count; } }

    public bool Allows(IPAddress from, DateTime now)
    {
        lock (_lock)
        {
            double mine = _from.TryGetValue(from, out var seen) ? Refill(seen, now, burst, perSecond) : burst;
            if (mine < 1) return false; // eine einzelne Adresse zehrt nicht am Vorrat aller, wenn ihr eigener leer ist
            double all = Refill(_all, now, totalBurst, totalPerSecond);
            if (all < 1) return false;
            if (_from.Count >= Kept && !_from.ContainsKey(from)) Forget(now);
            _from[from] = (mine - 1, now);
            _all = (all - 1, now);
            return true;
        }
    }

    private static double Refill((double Left, DateTime At) seen, DateTime now, double most, double rate) =>
        System.Math.Clamp(seen.Left + System.Math.Max(0, (now - seen.At).TotalSeconds) * rate, 0, most);

    /// <summary>Wer wieder alles frei hat, muss nicht im Gedächtnis bleiben; sonst geht der älteste.</summary>
    private void Forget(DateTime now)
    {
        foreach (var (ip, seen) in _from.ToList())
            if (Refill(seen, now, burst, perSecond) >= burst) _from.Remove(ip);
        if (_from.Count >= Kept) _from.Remove(_from.MinBy(e => e.Value.At).Key);
    }
}
