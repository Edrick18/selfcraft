using Selfcraft.Core.Items;

namespace Selfcraft.Core.Physics;

/// <summary>
/// Der Schwung im Kampf wie in Vintage Story: Ein Klick holt aus, getroffen wird erst nach <see cref="Items.Blow.Hit"/> Sekunden, und nach
/// <see cref="Items.Blow.Seconds"/> kann der nächste folgen. Loslassen bricht nichts ab, wer hält, schlägt weiter. Ein Klick mitten im Schwung geht
/// nicht verloren: Der nächste folgt gleich darauf. Wer etwas anderes in die Hand nimmt, bricht ab.
/// </summary>
public sealed class Swing
{
    private double _wait;
    private bool _queued, _armed, _struck;
    private ushort _pressed, _item;

    /// <summary>Der laufende Schlag, null in Ruhe.</summary>
    public Blow? Blow { get; private set; }

    /// <summary>So lange läuft er schon.</summary>
    public double Seconds { get; private set; }

    /// <summary>Ein Klick mit diesem Gegenstand.</summary>
    public void Press(ushort item)
    {
        _queued = _armed = true;
        _pressed = item;
    }

    /// <summary>Etwas anderes hat gerade zugeschlagen oder geschossen: So lange trifft nichts, der Klick wartet.</summary>
    public void Rest(double seconds) => _wait = System.Math.Max(_wait, seconds);

    public void Stop()
    {
        Blow = null;
        _queued = _armed = false;
    }

    /// <summary>
    /// Ein Bild weiter. <paramref name="held"/>: Die Taste ist gedrückt; <paramref name="aims"/>: Es gibt etwas zu schlagen (ein Tier) oder nichts
    /// anderes zu tun (Luft). Gehalten geht es nur dann weiter, sonst gehört die Taste dem Block. Fängt ein Schlag an, ist
    /// <c>Starts</c> gesetzt, im Moment des Treffers <c>Strikes</c>, genau einmal je Schlag, auch bei wenigen Bildern.
    /// </summary>
    public (bool Starts, bool Strikes) Tick(double dt, bool held, bool aims, ushort item, Blow blow)
    {
        _wait = System.Math.Max(0, _wait - dt);
        _armed &= held;
        if (item != _pressed) _queued = _armed = false;
        double over = 0;
        if (Blow is { } now)
        {
            if (item != _item) Blow = null;
            else
            {
                Seconds += dt;
                if (!_struck && Seconds >= now.Hit)
                {
                    _struck = true;
                    return (false, true);
                }
                if (Seconds < now.Seconds) return default;
                over = System.Math.Min(dt, Seconds - now.Seconds); // der Takt bleibt auch bei wenigen Bildern
                Blow = null;
            }
        }
        if (_wait > blow.Hit || !_queued && !(_armed && aims)) return default;
        (Blow, _item, Seconds, _queued, _struck) = (blow, item, over, false, false);
        return (true, false);
    }
}
