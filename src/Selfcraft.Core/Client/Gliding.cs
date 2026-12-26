using Selfcraft.Core.Math;

namespace Selfcraft.Core.Client;

/// <summary>
/// Für ein Wesen, dessen Lage der Server nur in Abständen meldet (Tiere zehnmal je Sekunde, Mitspieler bis zu zwanzigmal): Sein Bild gleitet mit gleichem Tempo
/// zur letzten Meldung und ist dort, kurz nachdem die nächste fällig war. Wer stattdessen jedes Bild einen Anteil des Rests nachzieht, ruckt mit jeder Meldung an
/// und wird bis zur nächsten langsamer.
/// </summary>
/// <param name="expected">So weit (s) liegen die Meldungen gewöhnlich auseinander; danach wird gemessen.</param>
public sealed class Gliding(double expected)
{
    /// <summary>So viel länger als bis zur nächsten Meldung dauert der Weg: Kommt sie etwas später, steht das Bild nicht.</summary>
    private const double Reserve = 1.15;

    /// <summary>Kam so lange (s) nichts, stand das Wesen: Diese Pause sagt nichts darüber, wie oft gemeldet wird.</summary>
    private const double Stood = 0.6;

    private const double Shortest = 0.03, Longest = 0.6;

    private Vec3d _to;
    private float _yaw;
    private double _gap = expected, _since = Stood, _left;

    /// <summary>Einmal je Bild: welchen Anteil des restlichen Wegs (und der restlichen Drehung) das Bild jetzt geht, 1: Es ist da.</summary>
    /// <param name="to">Die zuletzt gemeldete Lage.</param>
    /// <param name="yaw">Die zuletzt gemeldete Blickrichtung.</param>
    public double Step(Vec3d to, float yaw, double dt)
    {
        _since += dt;
        if (to != _to || yaw != _yaw)
        {
            if (_since < Stood) _gap += (_since - _gap) * 0.25;
            (_to, _yaw, _since) = (to, yaw, 0);
            _left = System.Math.Clamp(_gap * Reserve, Shortest, Longest);
        }
        if (_left <= dt)
        {
            _left = 0;
            return 1;
        }
        double share = dt / _left;
        _left -= dt;
        return share;
    }
}
