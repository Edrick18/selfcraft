using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Server;

/// <summary>Zwei Widder messen sich. Beide tragen dasselbe Stück; endet es für einen, endet es für beide.</summary>
internal sealed class Duel(ServerEntity left, ServerEntity right, double now)
{
    public ServerEntity Left { get; } = left;
    public ServerEntity Right { get; } = right;
    public Vec3d Middle { get; } = (left.Body.Position + right.Body.Position) * 0.5;
    public double Since { get; } = now;

    public double PhaseSince { get; set; } = now;
    public bool Charging { get; set; }
    public bool LeftReady { get; set; }
    public bool RightReady { get; set; }
    public double? ReadyAt { get; set; }
    public int Rounds { get; set; }
    public bool Over { get; set; }
}

/// <summary>
/// In der Brunft stoßen Dickhornwidder gegeneinander: Sie gehen auseinander, senken die Köpfe, nehmen Anlauf und prallen aufeinander, ein paar Mal. Verletzt
/// wird dabei keiner.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So nah müssen zwei Widder beieinander sein, so weit gehen sie zum Anlauf von der Mitte weg (Blöcke), und so oft prallen sie zusammen.</summary>
    private const double RivalRange = 14, RunUp = 3.5;
    private const int Clashes = 3;

    /// <summary>So lange stehen sie mit gesenktem Kopf voreinander, so lange dauert höchstens das Auseinandergehen, der Anlauf und das Ganze (Sekunden).</summary>
    private const double LowersHead = 1, StepsBack = 5, RunsAt = 2.5, DuelSeconds = 40;

    /// <summary>Wer sich schon misst, den stört kein ruhiger Zuschauer; anfangen will aber nur, wer niemanden beobachtet.</summary>
    private static bool Rams(BeastMind m) => m.Act == Act.Ignore || m.Act == Act.Watch && m.Duel is not null;

    /// <summary>Was ein Widder dabei tut, für einen Takt. Gibt das Tempo zurück, null: Er misst sich gerade mit keinem.</summary>
    private double? Spar(ServerEntity e, CreatureDef def, CreatureBrain b, ref double wishX, ref double wishZ)
    {
        var m = b.Beast;
        if (m.Duel is null)
        {
            // Zwei Uhren: Mit einer sperrten sich zwei, die einander gerade verpassten, abwechselnd weiter
            if (Clock < m.NextDuel || Clock < m.SeeksRival || !DecidesNow(e)) return null;
            if (RivalOf(e) is not { } found) { m.SeeksRival = Clock + 4; return null; }
            m.Duel = found.Brain!.Beast.Duel = new Duel(e, found, Clock);
            b.WanderTarget = found.Brain.WanderTarget = null;
        }
        var d = m.Duel;
        var rival = d.Left == e ? d.Right : d.Left;
        if (d.Over || rival.Removed || rival.Brain!.Beast.Duel != d || rival.Brain.FleeTime > 0 || !Rams(rival.Brain.Beast) || Clock - d.Since > DuelSeconds) { EndDuel(m); return null; }

        var pos = e.Body.Position;
        double dx = rival.Body.Position.X - pos.X, dz = rival.Body.Position.Z - pos.Z, gap = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        double touch = def.HalfWidth * 2 + 0.35;
        if (d.Charging)
        {
            Face(e, dx, dz);
            if (gap <= touch || Clock - d.PhaseSince > RunsAt)
            {
                Clash(d, gap <= touch);
                return 0;
            }
            if (b.SinceStrike > RunsAt && gap <= touch + 2 * def.RunSpeed * def.StrikeLead) ShowStrike(e, b);
            (wishX, wishZ) = (dx / gap, dz / gap);
            return def.RunSpeed;
        }

        // Rückwärts zum Anlauf: weg vom anderen, bis genug Platz ist
        SetMood(e, m, Mood.Threat);
        double off = HorizontalDistance(pos, d.Middle);
        bool ready = off >= RunUp || Clock - d.PhaseSince > StepsBack;
        if (d.Left == e) d.LeftReady = ready; else d.RightReady = ready;
        Face(e, dx, dz);
        if (d.LeftReady && d.RightReady)
        {
            d.ReadyAt ??= Clock;
            if (Clock - d.ReadyAt > LowersHead) (d.Charging, d.PhaseSince) = (true, Clock);
        }
        if (ready) return 0;
        (wishX, wishZ) = (-dx / gap, -dz / gap);
        return def.WalkSpeed;
    }

    /// <summary>Sie prallen zusammen und taumeln einen Schritt zurück.</summary>
    private void Clash(Duel d, bool met)
    {
        double dx = d.Right.Body.Position.X - d.Left.Body.Position.X, dz = d.Right.Body.Position.Z - d.Left.Body.Position.Z, gap = System.Math.Max(0.01, System.Math.Sqrt(dx * dx + dz * dz));
        if (met)
            foreach (var (ram, side) in ((ServerEntity, int)[])[(d.Left, -1), (d.Right, 1)])
            {
                ram.Body.Velocity = new Vec3d(dx / gap * 3 * side, ram.Body.Velocity.Y, dz / gap * 3 * side);
                ram.Brain!.Stun = 0.5;
            }
        (d.Charging, d.PhaseSince, d.LeftReady, d.RightReady, d.ReadyAt) = (false, Clock, false, false, null);
        if (++d.Rounds >= Clashes) d.Over = true;
        _toll.Clashes++;
    }

    private void EndDuel(BeastMind m)
    {
        if (m.Duel is { } d) d.Over = true;
        (m.Duel, m.NextDuel) = (null, Clock + 40 + _rng.NextDouble() * 80);
    }

    /// <summary>Ein anderer Widder in der Nähe, der auch gerade nichts vorhat, auf ebenem Boden.</summary>
    private ServerEntity? RivalOf(ServerEntity e)
    {
        var pos = e.Body.Position;
        foreach (var o in _entities.All)
        {
            if (o == e || o.Kind != e.Kind || o.Breed != e.Breed || o.Removed || o.Harnessed || o.Brain is not { FleeTime: <= 0, Stun: <= 0, Beast: { Act: Act.Ignore, Duel: null } } ob || Clock < ob.Beast.NextDuel) continue;
            double dx = o.Body.Position.X - pos.X, dz = o.Body.Position.Z - pos.Z, far = System.Math.Sqrt(dx * dx + dz * dz);
            if (far is > RivalRange or < 0.5 || System.Math.Abs(o.Body.Position.Y - pos.Y) > 1.2 || TemperOf(o) is not { Spars: true } || !LevelAhead(e, dx / far, dz / far, far)) continue;
            return o;
        }
        return null;
    }

    /// <summary>Für Tests und den Probelauf: So oft sind Widder zusammengeprallt.</summary>
    public int ClashesForTest
    {
        get
        {
            int n = 0;
            RunOnTick(() => n = _toll.Clashes);
            return n;
        }
    }
}
