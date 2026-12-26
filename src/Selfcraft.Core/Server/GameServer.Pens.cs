using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Server;

/// <summary>
/// Wilde Tiere verschwinden, wenn niemand mehr in der Nähe ist, und machen neuen Platz. Eingesperrte bleiben, auch wenn sie noch nie jemand gefüttert
/// hat: Wer eines in seinen Pferch treibt, findet es dort wieder. Dafür sieht der Server reihum nach, höchstens bei einem Tier je Takt.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// So viele Sekunden behält ein wildes Weidetier seinen Platz, wenn es niemand mehr sieht, und so lange findet man jedes Tier wieder, das man getroffen
    /// hat. Vorbild ist Vintage Story, wo Weidetiere nach 300 s verschwinden; dort zählt aber Dunkelheit, hier die Sichtweite.
    /// </summary>
    public const double ForgetSeconds = 300;

    /// <summary>
    /// Achtet niemand mehr auf dieses Tier? Dann verschwindet es, wenn es nicht eingesperrt ist. Weidetiere müssen dafür nicht erst weit weg sein: Stünden
    /// sie tagelang außer Sicht, belegten sie alle Plätze, und vorn wäre die Weide leer. Raubtiere bleiben im Umkreis, sie haben eigene Plätze.
    /// </summary>
    private bool IsForgotten(ServerEntity e)
    {
        double far = double.PositiveInfinity;
        foreach (var s in _players.Values) far = System.Math.Min(far, HorizontalDistance(s.Position, e.Body.Position));
        if (e.Brain is not { } b || !IsLandAnimal(e.Def!)) return far >= DespawnDistance;
        var m = b.Beast;
        if (far <= EntityViewDistance) m.SeenAt = Clock;
        m.SeenAt ??= Clock;
        if (Clock - m.HitAt < ForgetSeconds) return false; // wer ein angeschossenes Reh sucht, soll es finden
        return far >= CountDistance || e.Def!.Category == CreatureCategory.Passive && b.FleeTime <= 0 && Clock - m.SeenAt >= ForgetSeconds;
    }

    /// <summary>Kommt ein Tier zu Fuß so viele Blöcke weit, ist es frei. Ein Pferch bis 24 × 24 Blöcke hält also überall, ein größerer nur, wer darin nicht am Rand steht.</summary>
    public const int PenReach = 24;

    /// <summary>So viele Takte gilt, was der letzte Blick ergab.</summary>
    private const int PenLookTicks = 10 * TicksPerSecond;

    /// <summary>Kommt ein Tier von hier ins Freie? Null: Das Land ringsum ist nicht geladen.</summary>
    private bool? OutOfPen(int x, int y, int z) => WayOut(x, y, z, PenReach, Falls.Painless); // GameServer.Straying.cs

    /// <summary>
    /// Es ist vergessen. Bleibt es vorerst? Solange sein Land geladen ist, entscheidet <see cref="LookIntoAPen"/>; danach gilt, was zuletzt
    /// zu sehen war, und wo noch nie jemand nachsah, wartet es, bis wieder jemand kommt.
    /// </summary>
    private bool StaysBehind(ServerEntity e)
    {
        if (e.Brain is not { } b || !IsLandAnimal(e.Def!)) return false;
        var (x, y, z) = e.Body.Position.ToBlockPos();
        if (!_world.IsLoaded(x, y, z)) return b.Beast.Penned != false;
        b.Beast.Leaving = b.Beast.Penned != true;
        return true;
    }

    /// <summary>Jeden Takt: Ist eines der wilden Tiere eingesperrt? Zuerst die, die sonst verschwänden, dann das, bei dem der letzte Blick am längsten her ist.</summary>
    private void LookIntoAPen()
    {
        ServerEntity? next = null;
        foreach (var e in _entities.All)
        {
            if (e.Removed || e.Def is not { } def || e.Brain is not { Tame: false, Beast: var m } || !IsLandAnimal(def)) continue;
            if (!m.Leaving && _tickCount - m.PenLook < PenLookTicks) continue;
            if (next?.Brain!.Beast is not { } first || (m.Leaving ? 0 : 1, m.PenLook).CompareTo((first.Leaving ? 0 : 1, first.PenLook)) < 0) next = e;
        }
        if (next is not null) LookIntoPen(next);
    }

    private void LookIntoPen(ServerEntity e)
    {
        var m = e.Brain!.Beast;
        var (x, y, z) = e.Body.Position.ToBlockPos();
        if (OutOfPen(x, y, z) is { } free) m.Penned = !free;
        m.PenLook = _tickCount;
        if (m.Leaving && m.Penned == false) _entities.Remove(e);
        m.Leaving = false;
    }

    /// <summary>Beim Beenden: Auch was eben erst in den Pferch kam, soll beim nächsten Mal noch da sein.</summary>
    private void LookIntoAllPens()
    {
        foreach (var e in _entities.All.ToList())
            if (e is { Removed: false, Def: { } def, Brain.Tame: false } && IsLandAnimal(def)) LookIntoPen(e);
    }

    // ---------------- Für Tests ----------------

    /// <summary>Gibt es dieses Tier noch, und gilt es als eingesperrt? Null: Es ist fort.</summary>
    public (bool? Penned, bool Tame)? PenOfForTest(int id, bool look = false)
    {
        (bool?, bool)? result = null;
        RunOnTick(() =>
        {
            if (_entities.Get(id) is not { Removed: false, Brain: { } b } e) return;
            if (look) LookIntoPen(e);
            result = (b.Beast.Penned, b.Tame);
        });
        return result;
    }

    public void MoveForTest(int id, Vec3d to) => RunOnTick(() =>
    {
        if (_entities.Get(id) is { } e) (e.Body.Position, e.Body.Velocity) = (to, default);
    });

    /// <summary>Ein Tier dieser Art im Umkreis; -1: Es steht keines dort.</summary>
    public int AnimalNearForTest(EntityKind kind, Vec3d at, double radius)
    {
        int id = -1;
        RunOnTick(() => id = _entities.All.FirstOrDefault(e => !e.Removed && e.Kind == kind && (e.Body.Position - at).Length <= radius)?.Id ?? -1);
        return id;
    }

    /// <summary>So viele wilde Tiere (keine Monster) leben gerade, und wie viele davon gelten als eingesperrt?</summary>
    public (int Free, int Penned) WildForTest()
    {
        int free = 0, penned = 0;
        RunOnTick(() =>
        {
            foreach (var e in _entities.All)
                if (e is { Removed: false, Def: { } def, Brain: { Tame: false } b } && IsLandAnimal(def)) { if (b.Beast.Penned == true) penned++; else free++; }
        });
        return (free, penned);
    }

    public bool? OutOfPenForTest(BlockPos at)
    {
        bool? result = null;
        RunOnTick(() => result = OutOfPen(at.X, at.Y, at.Z));
        return result;
    }

    /// <summary>Was ein Blick kostet (ms), wenn das Tier an dieser Stelle steht.</summary>
    public double PenLookMsForTest(BlockPos at)
    {
        double ms = 0;
        RunOnTick(() =>
        {
            for (int i = 0; i < 50; i++) OutOfPen(at.X, at.Y, at.Z); // warmlaufen
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < 100; i++) OutOfPen(at.X, at.Y, at.Z);
            ms = System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds / 100;
        });
        return ms;
    }
}
