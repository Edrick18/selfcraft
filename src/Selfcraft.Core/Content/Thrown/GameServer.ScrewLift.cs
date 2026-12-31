using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Die Archimedische Schraube (<see cref="ScrewLift"/>): ein Griff je Förderzeit, zuerst abgeben, dann von unten nachholen.</summary>
public sealed partial class GameServer
{
    private void TickScrewLift(BlockPos pos, ushort id)
    {
        if (ContainerAt(pos) is not { } c) return;
        double step = (double)MechanicsInterval / TicksPerSecond / Mechanics.TransferSeconds;
        c.Progress = System.Math.Min(1, c.Progress + WorksRate(pos) * step);
        if (c.Progress < 1) return;
        bool moved = ScrewPush(pos, id, c);
        moved |= ScrewPull(pos, c);
        if (!moved) return;
        c.Progress = 0;
        UpdateViewers(c);
    }

    /// <summary>Nach oben; was dort nicht hingeht, nimmt der Anschluss (nicht zurück auf ein Band oder eine Rutsche, die zur Schraube führen).</summary>
    private bool ScrewPush(BlockPos pos, ushort id, BlockContainer c)
    {
        var st = c.Slots[0];
        if (st.IsEmpty) return false;
        var one = st.WithCount(1);
        bool gone = Deliver(pos.Offset(0, 1, 0), one, false, pos).IsEmpty;
        if (!gone && ScrewLift.IsPorted(id))
        {
            var side = ScrewLift.PortCell(id, pos);
            if (!Feeds(side, pos)) gone = Deliver(side, one, true, pos).IsEmpty;
        }
        if (!gone) return false;
        c.Slots[0] = st.WithCount(st.Count - 1);
        return true;
    }

    /// <summary>Läuft dort ein Band oder eine Rutsche auf <paramref name="into"/> zu?</summary>
    private bool Feeds(BlockPos cell, BlockPos into)
    {
        ushort id = _world.GetBlock(cell);
        return (Belt.IsLane(id) || Chutes.Is(id)) && Step(cell, Facings.Of(id)) == into;
    }

    /// <summary>Von unten: aus einem Behälter (eine Schraube dort schiebt selbst) oder was in der Zelle darunter liegt.</summary>
    private bool ScrewPull(BlockPos pos, BlockContainer c)
    {
        if (!c.Slots[0].IsEmpty) return false;
        var below = pos.Offset(0, -1, 0);
        ushort under = _world.GetBlock(below);
        if (ScrewLift.Is(under)) return false;
        if (ContainerRules.KindOf(under) != ContainerKind.None && !Belt.IsLane(under) && !Chutes.Is(under))
        {
            if (ContainerAt(below) is not { } src || !MachineMayReach(pos, src.Pos)) return false;
            foreach (int i in OutputsOf(src))
            {
                var st = src.Slots[i];
                if (st.IsEmpty || !c.CanInsert(HandedOut(src, st).WithCount(1))) continue;
                c.Insert(HandedOut(src, st).WithCount(1));
                src.Slots[i] = st.WithCount(st.Count - 1);
                AfterTaking(src);
                return true;
            }
            return false;
        }
        if (!MachineMayReach(pos, below)) return false;
        if (UnloadWagon(below, st => c.CanInsert(st.WithCount(1)) && c.Insert(st.WithCount(1)).IsEmpty)) return true;
        foreach (var e in _entities.All.ToList())
        {
            if (e.Kind != EntityKind.Item || e.Removed || e.InChute || e.PickupDelay > 0.3 || !Lies(e, below) && !LiesOnBelt(e, below)) continue;
            if (!c.CanInsert(e.Item.WithCount(1))) continue;
            c.Insert(e.Item.WithCount(1));
            if (e.Item.Count <= 1) _entities.Remove(e);
            else e.Item = e.Item.WithCount(e.Item.Count - 1);
            return true;
        }
        return false;
    }
}
