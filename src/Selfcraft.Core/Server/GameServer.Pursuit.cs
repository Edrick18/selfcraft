using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Server;

/// <summary>
/// Wie weit und wie lange Wolf und Bär Menschen folgen, nach <c>seekentity</c> in Vintage Story (Zahlen in <see cref="Hunger"/>). Wer rennt, wird sie los, und
/// wer auf einem Felsen sitzt, wird nicht ewig belagert.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Wen der Wolf jagt: den nächsten Menschen, den er in seiner Reichweite sieht oder ganz nah wittert. Satt lässt er alle in Ruhe, die ihm nicht vor das Maul
    /// laufen. <paramref name="now"/>: hinter dem ist er schon her.
    /// </summary>
    private PlayerSession? SeekPerson(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession? now, bool seeks)
    {
        var m = b.Beast;
        var pos = e.Body.Position;
        bool angry = b.FightTime > 0;
        if (DecidesNow(e)) m.PersonRange = Hunger.PersonRange(e.Kind, AirAt(pos));
        double range = angry ? m.PersonRange * Hunger.Angry : m.Fed > Hunger.Full ? StrikeReach(def) : m.PersonRange;
        if (now is not null && HorizontalDistance(now.Position, pos) > range) now = null;
        if (now is not null && Tires(e, b, now)) return null;
        if (now is not null || !seeks || !DecidesNow(e)) return now;

        double best = range;
        foreach (var s in _players.Values)
        {
            if (Unseen(s) || Leaves(m, s)) continue;
            double far = (s.Position - pos).Length;
            if (far > best || far > range * (s.Sneaking ? Hunger.Sneaking : 1)) continue;
            if (far > Hunger.Scent && !SeesTarget(pos + new Vec3d(0, def.Height * 0.85, 0), s)) continue;
            (best, now) = (far, s);
        }
        if (now is null) return null;
        StartChase(m);
        b.NoiseWait = 0; // man hört es, bevor es rennt
        return now;
    }

    private static void StartChase(BeastMind m) => (m.ChasedFor, m.Balked, m.Circled, m.CircleTo) = (0, 0, 0, null);

    /// <summary>Lässt es diesen Spieler gerade in Ruhe?</summary>
    private bool Leaves(BeastMind m, PlayerSession s) => m.Left == s.Id && Clock < m.LeaveUntil;

    /// <summary>Gibt es die Verfolgung nach dieser Zeit auf?</summary>
    private bool Tires(ServerEntity e, CreatureBrain b, PlayerSession from)
    {
        if ((b.Beast.ChasedFor += Dt) < Hunger.ChaseSeconds) return false;
        GiveUp(b, from);
        return true;
    }

    /// <summary>Es läuft ein Stück davon und lässt diesen Spieler eine Weile in Ruhe.</summary>
    private void GiveUp(CreatureBrain b, PlayerSession from)
    {
        var m = b.Beast;
        StartChase(m);
        (m.Left, m.LeaveUntil, m.Foe) = (from.Id, Clock + Hunger.HuntRest, null);
        (b.TargetPlayer, b.FightTime, b.FleeTime, b.FleeFrom) = (null, 0, Hunger.LeavesFor, from.Position);
    }

    /// <summary>Verfolgt einen Menschen. Kommt es nicht an ihn heran, versucht es das von woanders und gibt schließlich auf. Gibt das Tempo zurück.</summary>
    private double Hound(ServerEntity e, CreatureDef def, CreatureBrain b, PlayerSession target, ref double wishX, ref double wishZ)
    {
        var m = b.Beast;
        var pos = e.Body.Position;
        double run = Hunger.AfterPeople(def);
        if (m.CircleTo is { } to)
        {
            double dx = to.X - pos.X, dz = to.Z - pos.Z, far = System.Math.Sqrt(dx * dx + dz * dz);
            if (far > 1 && (m.CircleFor -= Dt) > 0)
            {
                (wishX, wishZ) = (dx / far, dz / far);
                Face(e, dx, dz);
                return run;
            }
            m.CircleTo = null;
        }
        double speed = System.Math.Min(run, Chase(e, def, b, target, ref wishX, ref wishZ));
        var v = e.Body.Velocity;
        bool under = HorizontalDistance(target.Position, pos) <= StrikeReach(def), stands = speed > 0 && System.Math.Sqrt(v.X * v.X + v.Z * v.Z) < speed * 0.25;
        m.Balked = b.Swing <= 0 && b.Stun <= 0 && (under || stands) && !InBiteReach(e, def, target) ? m.Balked + Dt : 0;
        if (m.Balked < Hunger.BalkSeconds) return speed;
        m.Balked = 0;
        if (++m.Circled > Hunger.Circles)
        {
            GiveUp(b, target);
            return 0;
        }
        double turn = _rng.NextDouble() * System.Math.Tau, off = Hunger.CircleNear + _rng.NextDouble() * (Hunger.CircleFar - Hunger.CircleNear);
        (m.CircleTo, m.CircleFor) = (target.Position + new Vec3d(System.Math.Cos(turn) * off, 0, System.Math.Sin(turn) * off), 2 * Hunger.CircleFar / run);
        return speed;
    }

    /// <summary>Ein Biss hat gesessen: Es bleibt dran. Wer daran gestorben ist, macht satt, wie dort (<c>saturated</c>).</summary>
    private static void NoteBite(CreatureBrain b, PlayerSession bitten)
    {
        StartChase(b.Beast);
        if (bitten.Dead) b.Beast.Fed = System.Math.Max(b.Beast.Fed, Hunger.Sated);
    }

    private double AirAt(Vec3d pos)
    {
        var at = pos.ToBlockPos();
        return AirTemperatureForTest ?? _climate.Temperature(at.X, at.Y, at.Z, _calendar);
    }
}
