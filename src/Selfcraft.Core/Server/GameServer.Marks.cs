using Selfcraft.Core.Audio;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Marker und Erzproben auf der Karte. Sie gehören dem Spieler (<see cref="MarkBook"/>), liegen in seinem Spielstand und gehen nur an ihn.
/// Verbietet die Welt die Karte, lassen sich keine Marker setzen; Proben werden weiter gespeichert, aber erst gezeigt, wenn sie wieder erlaubt ist.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Was ein Spieler zuletzt bekommen hat, und wie viele Änderungen er noch schicken darf.</summary>
    private sealed class MarkState
    {
        public bool? Allowed;
        public double Budget = MarkRules.Burst;
        public long BudgetTick;
    }

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<PlayerSession, MarkState> _markStates = new();

    /// <summary>Marker und Proben an jeden, der sie noch nicht hat: nach dem Beitreten, und sobald die Welt die Karte erlaubt oder verbietet (dann leer).</summary>
    private void TickMarks()
    {
        foreach (var s in _players.Values)
        {
            var state = _markStates.GetOrCreateValue(s);
            bool allowed = _info.Settings.AllowMap;
            if (state.Allowed == allowed) continue;
            state.Allowed = allowed;
            s.Conn.Send(new MarksMsg(allowed ? [.. s.Marks.Marks] : []));
            s.Conn.Send(new SamplesMsg(allowed ? [.. s.Marks.Samples] : []));
        }
    }

    /// <summary>Darf der Spieler jetzt an seinen Markern etwas ändern? Wer zu viel auf einmal schickt, wird überhört.</summary>
    private bool MayMark(PlayerSession s)
    {
        if (!_info.Settings.AllowMap || s.Dead) return false;
        var state = _markStates.GetOrCreateValue(s);
        state.Budget = System.Math.Min(MarkRules.Burst, state.Budget + (_tickCount - state.BudgetTick) * MarkRules.PerSecond / TicksPerSecond);
        state.BudgetTick = _tickCount;
        if (state.Budget < 1) return false;
        state.Budget--;
        return true;
    }

    private void HandleQuickMark(PlayerSession s, QuickMarkMsg msg)
    {
        if (!MayMark(s) || s.SleepPos is not null) return;
        var (at, look) = QuickTarget(s, msg);
        if (s.Marks.SameAt(at, look) is not null)
        {
            EmitSound(Sound.MarkSet, s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0), 0.35f, 0.8f, only: s); // leiser und dumpfer: Hier steckt schon einer
            return;
        }
        if (s.Marks.Add(at, look.Name, look.Rgb, look.Icon, pinned: false) is not { } mark) return;
        s.Conn.Send(new MarkChangedMsg(mark, false));
        EmitSound(Sound.MarkSet, s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0), only: s);
    }

    /// <summary>Wohin die Taste N den Marker setzt und wie er heißt. Was das Spiel behauptet, gilt nur, wenn es in Reichweite ist.</summary>
    private (BlockPos At, MarkLook Look) QuickTarget(PlayerSession s, QuickMarkMsg msg)
    {
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        if (msg.Entity != 0 && _entities.Get(msg.Entity) is { Removed: false } e && (e.Body.Position - eye).Length <= MarkRules.Reach + 3 // die Mitte eines Boots liegt weiter weg als sein Rand
            && MarkRules.OfEntity(e.Kind, e.Boat is { } boat ? (ushort)boat.Def.Kind : (ushort)0) is { } creature)
            return (e.Body.Position.ToBlockPos(), creature);
        var at = s.Position.ToBlockPos();
        if (msg.Block is { } b && WorldConstants.IsInsideHeight(b.Y) && _world.HasChunk(b.Chunk) && InReach(s, b))
        {
            using (ShroomLore.Enter(s.Shrooms)) // ein Pilz wird rot, wenn dieser Spieler weiß, dass er giftig ist
                if (MarkRules.OfBlock(_world.GetBlock(b)) is { } look) return (b, look);
            at = b;
        }
        return (at, PlaceLook(s, at));
    }

    /// <summary>Gewöhnlicher Boden: Es zählt die Umgebung (Bauwerk, Höhle), sonst bekommt der Marker eine Nummer.</summary>
    private MarkLook PlaceLook(PlayerSession s, BlockPos at)
    {
        foreach (var plan in _world.Generator.Structures.PlansNear(at.X, at.Z, 0))
            if (System.Math.Max(System.Math.Abs(at.X - plan.X), System.Math.Abs(at.Z - plan.Z)) <= plan.Def.Radius
                && at.Y >= plan.GroundY - plan.Def.Down - 1 && at.Y <= plan.GroundY + plan.Def.Up)
                return new MarkLook(plan.Def.Name, MarkIcon.Ruin, MarkRules.ColorOf(MarkIcon.Ruin));
        var feet = s.Position.ToBlockPos();
        if (feet.Y < _world.Generator.SurfaceHeight(feet.X, feet.Z) - MarkRules.CaveDepth && !OpenSky(feet.Offset(0, 1, 0)))
            return new MarkLook(MarkRules.CaveName, MarkIcon.Cave, MarkRules.ColorOf(MarkIcon.Cave));
        return MarkRules.Plain(s.Marks.Marks);
    }

    private void HandleEditMark(PlayerSession s, EditMarkMsg msg)
    {
        if (!MayMark(s)) return;
        var m = msg.Mark;
        switch (msg.Edit)
        {
            case MarkEdit.Add when s.Marks.Add(new BlockPos(m.X, m.Y, m.Z), m.Name, m.Rgb, m.Icon, m.Pinned) is { } added:
                s.Conn.Send(new MarkChangedMsg(added, false));
                break;
            case MarkEdit.Change when s.Marks.Change(m.Id, m.Name, m.Rgb, m.Icon, m.Pinned) is { } changed:
                s.Conn.Send(new MarkChangedMsg(changed, false));
                break;
            case MarkEdit.Remove when s.Marks.Remove(m.Id):
                s.Conn.Send(new MarkChangedMsg(m, true));
                break;
        }
    }

    /// <summary>Beim Tod: ein Marker, wo die Sachen liegen. Nur der letzte bleibt.</summary>
    private void MarkDeath(PlayerSession s)
    {
        if (!_info.Settings.AllowMap) return;
        var (mark, gone) = s.Marks.Death(s.Position.ToBlockPos());
        foreach (int id in gone) s.Conn.Send(new MarkChangedMsg(mark with { Id = id }, true));
        s.Conn.Send(new MarkChangedMsg(mark, false));
    }

    // ---------------- Erzproben ----------------

    /// <summary>Eine fertige Probe trägt sich von selbst in die Karte des Spielers ein; der Stift kratzt leise.</summary>
    partial void OnSample(PlayerSession s, OreSample sample)
    {
        s.Marks.Record(sample);
        if (!_info.Settings.AllowMap) return; // gespeichert ist sie; TickMarks schickt sie, sobald die Karte erlaubt ist
        s.Conn.Send(new SamplesMsg([.. s.Marks.Samples]));
        EmitSound(Sound.MapScribble, s.Position + new Vec3d(0, PlayerBody.EyeHeight - 0.4, 0), only: s);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Eine Probe, als hätte ein Mittel sie gerade fertig genommen.</summary>
    public void RecordSampleForTest(string name, OreSample sample) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s) RecordSample(s, sample);
    });

    /// <summary>Die Welt erlaubt oder verbietet die Karte, während sie läuft.</summary>
    public void AllowMapForTest(bool allowed) => RunOnTick(() => _info.Settings.AllowMap = allowed);
}
