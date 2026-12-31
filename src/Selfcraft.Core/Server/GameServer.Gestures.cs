using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;

namespace Selfcraft.Core.Server;

/// <summary>Gesten: Der Server sagt allen in der Nähe, wer gerade welche macht, und beendet sie, wenn er losläuft, zuschlägt oder arbeitet.</summary>
public sealed partial class GameServer
{
    /// <summary>Kann er gerade eine machen? Wer liegt, tot ist, nur zuschaut oder die Hände am Steuer hat, nicht.</summary>
    private static bool MayGesture(PlayerSession s) => !s.Dead && s.SleepPos is null && !Spectating(s) && !(s.Carried && Steers(s));

    /// <summary>Hat er etwas zu lenken? Mitfahrer im Boot und hinten im Sattel haben die Hände frei.</summary>
    private static bool Steers(PlayerSession s) => !(s.Boat is not null && s.Seat != 0 || s.Mounted != 0 && s.Behind);

    private string GestureCommand(PlayerSession s, string wish)
    {
        if (Gestures.Find(wish) is not { } info) return $"Gesten: {string.Join(", ", Gestures.All.Select(g => g.Name))}";
        return MayGesture(s) ? DoGesture(s, info.Gesture) ? "" : "Nicht so schnell." : "Das geht hier gerade nicht.";
    }

    private bool DoGesture(PlayerSession s, Gesture gesture)
    {
        if (gesture == Gesture.None) { EndGesture(s); return true; }
        if (Gestures.Of(gesture) is not { } info || !MayGesture(s) || !s.Together.Gestures.Take(_tickCount)) return false;
        (s.Together.Gesture, s.Together.GestureAt) = (gesture, s.Position);
        s.Together.GestureEnds = _tickCount + (long)(info.Seconds * TicksPerSecond);
        ShowGesture(s, gesture);
        return true;
    }

    private void ShowGesture(PlayerSession s, Gesture gesture)
    {
        var msg = new PlayerGestureMsg(s.Id, gesture, s.Pitch);
        foreach (var p in _players.Values)
            if (p == s || (p.Position - s.Position).Length <= Gestures.Range) p.Conn.Send(msg);
    }

    private void EndGesture(PlayerSession s)
    {
        if (s.Together.Gesture == Gesture.None) return;
        s.Together.Gesture = Gesture.None;
        ShowGesture(s, Gesture.None);
    }

    private void TickGesture(PlayerSession s)
    {
        var t = s.Together;
        if (t.Gesture == Gesture.None) return;
        if (_tickCount >= t.GestureEnds) { t.Gesture = Gesture.None; return; } // die Bewegung läuft bei jedem von selbst aus
        double dx = s.Position.X - t.GestureAt.X, dz = s.Position.Z - t.GestureAt.Z;
        if (!MayGesture(s) || !s.Carried && dx * dx + dz * dz > Gestures.Slack * Gestures.Slack) EndGesture(s);
    }

    private void EndGestureFor(PlayerSession s, IMessage msg)
    {
        if (s.Together.Gesture != Gesture.None && (IsUse(msg) || msg is BreakBlockMsg or AttackMsg or ShootMsg or GunActMsg or HandworkMsg or AnvilHitMsg or HammerStrikeMsg
            or ChiselMsg or CastMsg or DrillTurnMsg or EatMsg or DropItemMsg or SwapHandsMsg)) EndGesture(s);
    }

    /// <summary>Für Tests: Was dieser Spieler gerade zeigt.</summary>
    public Gesture GestureForTest(string name)
    {
        var gesture = Gesture.None;
        RunOnTick(() => gesture = FindPlayer(name)?.Together.Gesture ?? Gesture.None);
        return gesture;
    }
}
