using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Zugbrücken: Klappe aus Brettern, Ketten, Winde. Die Klappe schwenkt nur, solange niemand auf ihr oder in ihrem Weg ist; sonst wartet sie, bis er weg ist.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Was die Winde einer Klappe gerade will: wohin, zuletzt wohin, bis zu welchem Takt jemand kurbelt, und was die Spiele schon wissen.</summary>
    private sealed class FlapRun
    {
        public int Goal, Last = -1, Turned;
        public long CrankUntil;
        public double Sent;
        public long SentAt;
        public bool Warned;
    }

    private readonly Dictionary<int, FlapRun> _flapRuns = new();

    /// <summary>So lange (Takte) wirkt ein Griff an die Kurbel nach; die Taste wiederholt ihn.</summary>
    private const int CrankTicks = 14;

    private FlapRun RunOf(Drawbridge flap) => _flapRuns.TryGetValue(flap.Id, out var run) ? run : _flapRuns[flap.Id] = new FlapRun { Last = flap.Angle > 0 ? 1 : -1 };

    private void PutFlap(Drawbridge flap)
    {
        Spans.Put(flap);
        TellFlap(flap);
    }

    private void TellFlap(Drawbridge flap)
    {
        var run = RunOf(flap);
        (run.Sent, run.SentAt) = (flap.Speed, _tickCount);
        TellSpan(FlapMsg.Of(flap));
    }

    // ---------------- Bauen ----------------

    /// <summary>Alle Scharnierbalken, die mit diesem in einer Reihe liegen.</summary>
    private List<BlockPos> HingeRow(BlockPos pos, ushort id)
    {
        var (ax, az) = Facings.Dir(SpanIds.Facing(id)).X != 0 ? (0, 1) : (1, 0);
        var first = pos;
        while (_world.GetBlock(first.Offset(-ax, 0, -az)) == id && Spans.FlapAt(first.Offset(-ax, 0, -az)) is null) first = first.Offset(-ax, 0, -az);
        var row = new List<BlockPos>();
        for (var p = first; _world.GetBlock(p) == id && Spans.FlapAt(p) is null; p = p.Offset(ax, 0, az)) row.Add(p);
        return row;
    }

    /// <summary>Eine Reihe Bretter mehr an die Klappe; am Scharnier angesetzt entsteht sie. <paramref name="cell"/>: Gibt es dort schon eines aus anderem Holz, wird es getauscht.</summary>
    private void ExtendFlap(PlayerSession s, BlockPos hinge, int cell, ItemStack held)
    {
        int wood = held.IsEmpty ? -1 : SpanIds.PlankWood(held.Id);
        ushort id = _world.GetBlock(hinge);
        if (wood < 0 || !SpanIds.IsHinge(id)) return;
        var flap = Spans.FlapAt(hinge);
        if (!SpanInReach(s, flap is not null && cell >= 0 && cell < flap.Planks.Length ? flap.Point(cell / flap.Width + 0.5, 0, cell % flap.Width + 0.5) : hinge.Center)) return;
        if (flap is not null && cell >= 0 && cell < flap.Planks.Length && flap.Planks[cell] != wood + 1)
        {
            ushort old = HomeIds.PlanksOf(flap.Planks[cell] - 1);
            var changed = (byte[])flap.Planks.Clone();
            changed[cell] = (byte)(wood + 1);
            PaySpan(s, held.Id, 1);
            if (!Creative(s)) GiveOrDrop(s, new ItemStack(old, 1), s.Position, send: false);
            SendInventory(s);
            flap.Planks = changed;
            PutFlap(flap);
            EmitSound(Sound.PlaceWood, hinge.Center, 0.8f, 1.1f);
            return;
        }
        string? no = null;
        if (flap is null)
        {
            var row = HingeRow(hinge, id);
            if (row.Count > Drawbridge.MostWidth) no = $"Breiter als {Drawbridge.MostWidth} Blöcke trägt das Scharnier keine Klappe.";
            flap = new Drawbridge(_nextSpan, row[0], SpanIds.Facing(id), System.Math.Min(row.Count, Drawbridge.MostWidth));
        }
        int next = flap.Length;
        if (no is null && flap.Angle > 0) no = "Die Klappe muss liegen, wenn du sie verlängerst.";
        if (no is null && next >= Drawbridge.MostLength) no = $"Länger als {Drawbridge.MostLength} Blöcke wird die Klappe nicht.";
        if (no is null && !Creative(s) && Has(s, held.Id) < flap.Width) no = $"Eine Reihe braucht {flap.Width} Bretter.";
        if (no is null)
        {
            var (dx, dz) = flap.Dir;
            foreach (var c in flap.Row().Select(c => c.Offset(dx * (next + 1), 0, dz * (next + 1))))
            {
                if (!Loaded(c) || !BlockRegistry.GivesWay(_world.GetBlock(c)) || SpanIn(c)) { no = "Davor ist kein Platz für die Klappe."; break; }
                if (!MayTouch(s, c, ClaimRight.All, locks: false)) return;
            }
        }
        if (no is not null)
        {
            Reply(s, no);
            return;
        }
        byte[] longer = [.. flap.Planks, .. Enumerable.Repeat((byte)(wood + 1), flap.Width)];
        var trial = new Drawbridge(flap.Id, flap.Hinge, flap.Facing, flap.Width) { Planks = longer };
        if (SomeoneAt(trial, 0, 0, above: 0) is not null)
        {
            Reply(s, "Da steht jemand im Weg.");
            return;
        }
        if (flap.Id == _nextSpan) _nextSpan++;
        flap.Planks = longer;
        PaySpan(s, held.Id, flap.Width);
        SendInventory(s);
        if (flap.Chains is not null && flap.FindPulleys(p => _world.GetBlock(p)) is null) DropChains(flap, hinge); // länger geworden, als die Rollen hoch sitzen
        PutFlap(flap);
        EmitSound(Sound.PlaceWood, flap.Point(next + 0.5, 0, flap.Width / 2.0));
    }

    private void PryFlap(PlayerSession s, int id, int cell)
    {
        if (!Crowbars.Is(s.Inventory.SelectedStack.Id) || Spans.Flap(id) is not { } flap || cell < 0 || cell >= flap.Planks.Length) return;
        if (!SpanInReach(s, flap.Point(cell / flap.Width + 0.5, 0, cell % flap.Width + 0.5))) return;
        if (flap.Speed != 0 || SomeoneAt(flap, flap.Angle, flap.Angle, above: 0.3) is not null)
        {
            Reply(s, "Auf der Klappe steht noch jemand, oder sie bewegt sich.");
            return;
        }
        if (!Creative(s))
            foreach (var g in flap.Planks.Skip(flap.Planks.Length - flap.Width).GroupBy(p => p)) GiveOrDrop(s, new ItemStack(HomeIds.PlanksOf(g.Key - 1), g.Count()), s.Position, send: false);
        flap.Planks = flap.Planks[..^flap.Width];
        WearSelected(s);
        SendInventory(s);
        EmitSound(Sound.BreakWood, flap.Hinge.Center, 0.8f, 1.15f);
        if (flap.Length > 0) { PutFlap(flap); return; }
        if (flap.Chains is not null) DropChains(flap, flap.Hinge);
        RemoveFlap(flap);
    }

    private void RemoveFlap(Drawbridge flap)
    {
        Spans.RemoveFlap(flap.Id);
        _flapRuns.Remove(flap.Id);
        TellSpan(new SpanGoneMsg(SpanSort.Flap, flap.Id));
    }

    private bool HangChains(PlayerSession s, BlockPos winch, BlockPos hinge)
    {
        string? no = null;
        int cost = 0;
        (BlockPos Left, BlockPos Right) pulleys = default;
        if (Spans.FlapAt(hinge) is not { } flap) { Reply(s, "An diesem Scharnier hängt noch keine Klappe. Klicke mit Brettern darauf."); return false; }
        if (flap.Chains is not null) no = "An dieser Klappe hängen schon Ketten.";
        else if (Spans.FlapOfWinch(winch) is not null) no = "Diese Winde zieht schon eine andere Klappe.";
        else if (flap.FindPulleys(p => _world.GetBlock(p)) is not { } found) no = $"Über oder neben beiden Enden des Scharniers braucht es je eine Kettenrolle, wenigstens {flap.PulleyHeight} Blöcke höher.";
        else
        {
            pulleys = found;
            cost = flap.ChainCost(winch, found.Left, found.Right);
            if (System.Math.Min((found.Left.Center - winch.Center).Length, (found.Right.Center - winch.Center).Length) > Drawbridge.ChainReach) no = $"Die Winde steht zu weit weg: höchstens {Drawbridge.ChainReach:0} Blöcke von einer Kettenrolle.";
            else if (!Creative(s) && Has(s, SpanIds.Chain) < cost) no = $"So weit brauchst du {cost}× {ItemRegistry.Get(SpanIds.Chain).Name}.";
        }
        if (no is not null)
        {
            Reply(s, no);
            return false;
        }
        PaySpan(s, SpanIds.Chain, cost);
        SendInventory(s);
        flap.Chains = (winch, pulleys.Left, pulleys.Right);
        PutFlap(flap);
        EmitSound(Sound.SpanChain, winch.Center);
        return true;
    }

    private void DropChains(Drawbridge flap, BlockPos at)
    {
        if (flap.Chains is not var (winch, left, right)) return;
        DropFromBlock(at, new ItemStack(SpanIds.Chain, flap.ChainCost(winch, left, right)));
        flap.Chains = null;
        RunOf(flap).Goal = 0;
    }

    private void FlapBlockChanged(BlockPos pos, ushort id)
    {
        foreach (var flap in Spans.Flaps.ToList())
        {
            if (!SpanIds.IsHinge(id) && flap.Row().Contains(pos))
            {
                if (flap.Chains is not null) DropChains(flap, pos);
                foreach (var g in flap.Planks.GroupBy(p => p)) DropFromBlock(pos, new ItemStack(HomeIds.PlanksOf(g.Key - 1), g.Count()));
                RemoveFlap(flap);
                EmitSound(Sound.BreakWood, pos.Center);
            }
            else if (flap.Chains is var (winch, left, right) && (winch == pos && !SpanIds.IsWinch(id) || (left == pos || right == pos) && !SpanIds.IsPulley(id)))
            {
                DropChains(flap, pos);
                EmitSound(Sound.SpanChain, pos.Center, 1, 0.85f);
                TellFlap(flap);
            }
        }
    }

    // ---------------- Bewegen ----------------

    /// <summary>Hebel und Kurbel der Winde. Dreht sich die Welle, genügt ein Klick, ein zweiter hält an; sonst kurbelt, wer die Taste hält.</summary>
    private void CrankFlap(PlayerSession s, BlockPos winch, bool first)
    {
        if (!SpanIds.IsWinch(_world.GetBlock(winch)) || !InReachUse(s, winch)) return;
        if (Spans.FlapOfWinch(winch) is not { } flap)
        {
            if (first) Reply(s, "An dieser Winde hängt keine Klappe. Verbinde sie mit einer Kette: erst die Winde, dann das Scharnier anklicken.");
            return;
        }
        var run = RunOf(flap);
        bool shaft = ShaftAt(winch) > 0;
        if (first)
        {
            EmitSound(Sound.WagonLever, winch.Center, 0.8f);
            if (shaft && run.Goal != 0) { run.Goal = 0; return; }
            run.Goal = run.Last = flap.Angle <= 0 ? 1 : flap.Angle >= Drawbridge.Upright ? -1 : -run.Last;
            run.Warned = false;
        }
        run.CrankUntil = _tickCount + CrankTicks;
        run.Turned = s.Id;
    }

    /// <summary>Liegt an dieser Welle Kraft an? Ihr Angebot, auch wenn gerade nichts gebraucht wird.</summary>
    private int ShaftAt(BlockPos p) => _power.TryGetValue(p, out var net) ? net.Supply : 0;

    /// <summary>Braucht diese Winde gerade Kraft?</summary>
    private bool FlapWorks(BlockPos winch) => Spans.FlapOfWinch(winch) is { } flap && _flapRuns.TryGetValue(flap.Id, out var run) && run.Goal != 0;

    private void TickFlaps()
    {
        foreach (var flap in Spans.Flaps.ToList())
        {
            if (!Loaded(flap.Hinge)) continue;
            var run = RunOf(flap);
            double speed = 0;
            if (flap.Chains is not var (winch, _, _))
            {
                if (flap.Angle > 0) speed = -Drawbridge.FreeSpeed; // ohne Kette sinkt sie herunter
            }
            else if (run.Goal != 0)
            {
                bool shaft = ShaftAt(winch) > 0;
                if (!shaft && run.CrankUntil < _tickCount) run.Goal = 0; // losgelassen
                else speed = run.Goal * (shaft ? Drawbridge.ShaftSpeed * System.Math.Clamp(WorksRate(winch), 0, 1.25) : Drawbridge.HandSpeed);
            }
            bool ends = speed > 0 ? flap.Angle >= Drawbridge.Upright : speed < 0 && flap.Angle <= 0;
            if (ends)
            {
                (run.Goal, speed) = (0, 0);
                if (flap.Speed != 0) EmitSound(Sound.SpanFlap, flap.Point(flap.Length * 0.7, 0, flap.Width / 2.0), 1, flap.Angle > 0 ? 1.1f : 0.95f);
            }
            if (speed != 0)
            {
                double next = System.Math.Clamp(flap.Angle + speed * Dt, 0, Drawbridge.Upright), ahead = System.Math.Clamp(flap.Angle + speed * 0.25, 0, Drawbridge.Upright);
                if (SomeoneAt(flap, flap.Angle, ahead, above: 0.35) is { } who)
                {
                    if (!run.Warned && run.Turned != 0 && PlayerById(run.Turned) is { } turns) Reply(turns, $"{who} ist der Klappe im Weg. Sie wartet.");
                    run.Warned = true;
                    speed = 0;
                }
                else if (FlapWall(flap, next) is { } wall)
                {
                    if (PlayerById(run.Turned) is { } turns) Reply(turns, $"{BlockRegistry.Get(_world.GetBlock(wall)).Name} ist der Klappe im Weg.");
                    (run.Goal, speed) = (0, 0);
                }
                else
                {
                    run.Warned = false;
                    flap.Speed = speed;
                    flap.Glide(Dt);
                    if (_tickCount % 11 == 0) EmitSound(flap.Connected ? Sound.SpanChain : Sound.SpanCreak, (flap.Chains?.Left ?? flap.Hinge).Center, 0.7f, speed > 0 ? 1.05f : 0.95f);
                }
            }
            flap.Speed = speed;
            if (System.Math.Abs(run.Sent - speed) > 0.01 || speed != 0 && _tickCount - run.SentAt >= TicksPerSecond) TellFlap(flap);
        }
    }

    /// <summary>Wer auf der Klappe steht oder zwischen diesen Winkeln in ihren Weg käme: sein Name, sonst null.</summary>
    private string? SomeoneAt(Drawbridge flap, double from, double to, double above)
    {
        foreach (var p in _players.Values)
            if (!p.Dead && !Spectating(p) && !p.Carried && Hit(p.Position, PlayerBody.HalfWidth + 0.06, PlayerBody.Height)) return p.Name;
        foreach (var e in _entities.All)
            if (Weighs(e) && e.Kind != EntityKind.Item && Hit(e.Body.Position, e.Body.HalfWidth + 0.06, e.Body.Height)) return e.Def?.Name ?? "Etwas";
        return null;

        bool Hit(Vec3d feet, double half, double height)
        {
            if ((feet - flap.Hinge.Center).Length > flap.Length + flap.Width + height + 2) return false;
            for (int k = 0; k <= 4; k++)
                if (flap.Touches(feet.X - half, feet.Y - above, feet.Z - half, feet.X + half, feet.Y + height, feet.Z + half, from + (to - from) * k / 4)) return true;
            return false;
        }
    }

    /// <summary>Der feste Block, an den sie bei diesem Winkel stieße. Woran sie schon liegt, zählt nicht.</summary>
    private BlockPos? FlapWall(Drawbridge flap, double angle)
    {
        foreach (var p in flap.Swept())
            if (flap.In(p, angle) && !flap.In(p) && Loaded(p) && _world.GetBlock(p) is var id && (BlockRegistry.IsSolid(id) || Bulk.Has(id)) && !SpanIds.IsHinge(id)) return p;
        return null;
    }
}
