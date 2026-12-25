using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Räuchern: Das Gestell und die Pfanne sind Behälter ohne Fenster, gezählt wird nach dem Kalender wie bei der Reuse, also auch, während niemand in
/// der Nähe ist oder alle schlafen. Die Pfanne führt zwei Zähler, die nur wachsen: Rauch (<see cref="BlockContainer.Progress"/>, nach Holz gewichtet)
/// und Stunden (<see cref="BlockContainer.Progress2"/>). Jedes Gestell merkt sich, bis wohin es sie gesehen hat (<see cref="SmokeState"/>), und rechnet
/// sich den Rest an. So dürfen mehrere Gestelle über einer Pfanne hängen, und es ist gleich, wer zuerst geladen wird.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So oft (in Sekunden) zieht Rauch nach, und so oft sieht ein Gestell nach, ob Raum und Pfanne noch dieselben sind.</summary>
    private const int SmokeCheckSeconds = 2, SmokeLookSeconds = 8;

    /// <summary>Lücken im Rauch bis zu so vielen Spielstunden macht rohen Stücken nichts aus.</summary>
    private const double SmokeGapHours = 0.1;

    private readonly Dictionary<BlockPos, SmokeView> _smokeShown = new();
    private readonly HashSet<BlockPos> _smokeCells = new();

    // ---------------- Setzen ----------------

    private bool PlaceSmokeRack(BlockPos pos, ushort item, int look, ref ushort? id, ref string refusal)
    {
        if (!Larder.IsRack(item)) return false;
        int axis = look & 1; // die Stangen liegen quer zum Blick, alle vier Haken nebeneinander
        if (Larder.HoldFor(_world, pos, axis) is { } hold) id = Larder.Rack(axis, hold);
        else id = Larder.HoldFor(_world, pos, axis ^ 1) is { } turned ? Larder.Rack(axis ^ 1, turned) : null;
        refusal = "Das Räuchergestell braucht eine Decke, zwei Wände oder Boden, der höchstens einen Block tiefer liegt.";
        return true;
    }

    private void SmokePlaced(BlockPos pos, ushort id)
    {
        if (!Larder.IsRack(id) && !Larder.IsPan(id) || ContainerAt(pos) is not { } c) return;
        c.Timer = _calendar.TotalDays;
        if (Larder.IsPan(id))
            foreach (var rack in _containers.Values) // was darüber hängt, sieht gleich nach unten
                if (rack is { Kind: ContainerKind.SmokeRack, Smoke: { } s } && (rack.Pos.Center - pos.Center).Length < Rooms.MaxSize) s.LookedAt = -1;
        TickSmokeAt(c);
    }

    // ---------------- Takt ----------------

    private void TickSmoke()
    {
        if (_tickCount % (TicksPerSecond * SmokeCheckSeconds) != 0 || _containers.Count == 0 && _smokeShown.Count == 0) return;
        foreach (var c in _containers.Values.Where(c => c.Kind is ContainerKind.SmokeRack or ContainerKind.SmokePan).ToList())
        {
            if (!_world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z)) continue; // die Zeit läuft weiter, gezählt wird beim nächsten Mal
            if (ContainerRules.KindOf(_world.GetBlock(c.Pos)) == c.Kind) TickSmokeAt(c);
            else _containers.Remove(c.Pos);
        }
        foreach (var pos in _smokeShown.Keys.Where(p => !_containers.ContainsKey(p)).ToList())
        {
            _smokeShown.Remove(pos);
            SendToAll(new SmokeStateMsg(pos, null));
        }
    }

    private void TickSmokeAt(BlockContainer c)
    {
        if (c.Kind == ContainerKind.SmokePan) TickPan(c);
        else TickRack(c);
    }

    /// <summary>Spielstunden seit dem letzten Mal.</summary>
    private double SmokeHoursSince(BlockContainer c)
    {
        double now = _calendar.TotalDays, hours = c.Timer <= 0 ? 0 : System.Math.Max(0, (now - c.Timer) * 24);
        c.Timer = now;
        return hours;
    }

    // ---------------- Pfanne ----------------

    /// <summary>Ein Stück Holz nach dem anderen verschwelt; ist keines mehr da, geht sie aus.</summary>
    private void TickPan(BlockContainer c)
    {
        double hours = SmokeHoursSince(c);
        while (c.Lit && hours > 0)
        {
            double burn = System.Math.Min(hours, c.BurnLeft);
            c.Progress += burn * Larder.SmokeQuality(c.BurningFuel);
            c.Progress2 += burn;
            c.BurnLeft -= burn;
            hours -= burn;
            if (c.BurnLeft <= 1e-6 && !FeedPan(c)) PutOutPan(c);
        }
        ShowSmoke(c);
    }

    private static bool FeedPan(BlockContainer c)
    {
        var wood = c.Slots[0];
        if (wood.IsEmpty || Larder.SmolderHours(wood.Id) is not (> 0 and var hours)) return false;
        c.Slots[0] = wood.WithCount(wood.Count - 1);
        c.BurningFuel = wood.Id;
        c.BurnLeft = c.BurnTotal = hours;
        return true;
    }

    /// <summary>Aus: verschwelt, oder der Regen hat sie gelöscht. Was an Holz noch daneben liegt, bleibt.</summary>
    private void PutOutPan(BlockContainer c)
    {
        c.Lit = false;
        c.BurnLeft = c.BurnTotal = 0;
        c.BurningFuel = 0;
        SetSmokeBlock(c.Pos, BlockIds.SmokePan);
        ShowSmoke(c);
    }

    private void IgnitePan(PlayerSession s, BlockContainer c)
    {
        TickPan(c);
        if (c.Lit) return;
        if (!FeedPan(c))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "In der Räucherpfanne liegt kein Holz."));
            return;
        }
        c.Lit = true;
        SetSmokeBlock(c.Pos, BlockIds.SmokePanLit);
        ShowSmoke(c);
    }

    private void SetSmokeBlock(BlockPos pos, ushort id)
    {
        if (_world.GetBlock(pos) == id) return;
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    }

    private BlockContainer? PanAt(BlockPos pos) => Larder.IsPan(_world.GetBlock(pos)) && ContainerAt(pos) is { Kind: ContainerKind.SmokePan } c ? c : null;

    // ---------------- Gestell ----------------

    private void TickRack(BlockContainer c)
    {
        var smoke = c.Smoke ??= new SmokeState();
        if (smoke.Pan is { } at && !_world.IsLoaded(at.X, at.Y, at.Z)) return; // die Pfanne fehlt noch: später alles auf einmal
        double hours = SmokeHoursSince(c), smoky = 0;
        var pan = smoke.Pan is { } p ? PanAt(p) : null;
        if (pan is not null)
        {
            TickPan(pan);
            double gained = pan.Progress - smoke.SeenSmoke, burned = pan.Progress2 - smoke.SeenHours;
            // weniger als beim letzten Mal: Dort steht inzwischen eine andere Pfanne
            if (gained > 0 && burned > 0)
            {
                smoky = burned;
                SmokePieces(c, smoke, gained / Larder.SpaceFactor(smoke.Space));
            }
            (smoke.SeenSmoke, smoke.SeenHours) = (pan.Progress, pan.Progress2);
        }
        if (c.Lit && hours - smoky > SmokeGapHours) AgeWithoutSmoke(c, hours - smoky);
        if (smoke.LookedAt < 0 || _tickCount - smoke.LookedAt >= SmokeLookSeconds * TicksPerSecond || pan is not { Lit: true } && smoke.Pan is not null)
            LookForSmoke(c, smoke);
        if (!HoldRack(c)) return;
        c.Lit = smoke.Pan is { } now && PanAt(now) is { Lit: true };
        ShowSmoke(c);
    }

    /// <summary>So viele Stunden dichten Rauchs kommen zu jedem Stück dazu; was genug hat, ist fertig.</summary>
    private static void SmokePieces(BlockContainer c, SmokeState smoke, double hours)
    {
        for (int i = 0; i < c.Slots.Length; i++)
        {
            if (c.Slots[i].IsEmpty || Larder.JobFor(c.Slots[i].Id) is not { } job) continue;
            smoke.Hours[i] = System.Math.Min(job.Hours, smoke.Hours[i] + hours);
            if (smoke.Hours[i] >= job.Hours - 1e-6) c.Slots[i] = Larder.Smoked(c.Slots[i]);
        }
    }

    /// <summary>
    /// Im Rauch verdirbt nichts (<see cref="TickSpoilage"/>). War die Pfanne in der Zwischenzeit aus, ohne dass jemand hier war, wird die Zeit ohne Rauch
    /// nachgeholt.
    /// </summary>
    private void AgeWithoutSmoke(BlockContainer c, double hours)
    {
        if (_info.Settings.FoodSpoilSpeed <= 0) return;
        int minutes = (int)(hours * 60 * Farming.PerishRate(StoreClimate(c.Pos).Temperature));
        for (int i = 0; i < c.Slots.Length; i++)
            if (Farming.IsPerishable(c.Slots[i].Id) && Farming.IsStamped(c.Slots[i])) c.Slots[i] = c.Slots[i] with { Data = System.Math.Max(1, c.Slots[i].Data - minutes) };
    }

    /// <summary>
    /// Raum und Pfanne suchen. In einer kleinen, geschlossenen Kammer steht der Rauch überall, dort zählt jede Pfanne, die nicht höher steht als das
    /// Gestell; sonst nur eine dicht darunter. Eine schwelende geht vor, dann die nächste.
    /// </summary>
    private void LookForSmoke(BlockContainer c, SmokeState smoke)
    {
        smoke.LookedAt = _tickCount;
        var pos = c.Pos;
        if (RoofAbove(pos) is not { } roof) return; // darüber ist noch nicht alles geladen
        var room = roof ? Rooms.Find(_world, pos, _smokeCells) : default;
        if (roof && !room.IsRoom && _smokeCells.Any(q => !_world.IsLoaded(q.X, q.Y, q.Z))) return;
        smoke.Space = room.IsRoom && room.Cells <= Larder.DenseCells ? SmokeSpace.Closed : roof ? SmokeSpace.Roofed : SmokeSpace.Open;

        var near = smoke.Space == SmokeSpace.Closed ? _smokeCells.Where(q => q.Y <= pos.Y) : Below(pos);
        smoke.Flames = false;
        BlockPos? best = null;
        double rank = double.MaxValue;
        foreach (var q in near)
        {
            ushort id = _world.GetBlock(q);
            if (id == BlockIds.CampfireLit && Below(pos).Contains(q)) smoke.Flames = true;
            if (!Larder.IsPan(id)) continue;
            double r = (id == BlockIds.SmokePanLit ? 0 : 1000) + (q.Center - pos.Center).Length - (q == smoke.Pan ? 0.5 : 0);
            if (r < rank) (best, rank) = (q, r);
        }
        if (best == smoke.Pan) return;
        smoke.Pan = best;
        if (best is not { } b || PanAt(b) is not { } pan) return;
        TickPan(pan);
        (smoke.SeenSmoke, smoke.SeenHours) = (pan.Progress, pan.Progress2);
    }

    /// <summary>Wohin der Rauch einer Pfanne im Freien reicht, vom Gestell aus gesehen: ein paar Blöcke darunter, solange nichts dazwischen liegt.</summary>
    private IEnumerable<BlockPos> Below(BlockPos rack)
    {
        for (int dx = -Larder.SmokeDrift; dx <= Larder.SmokeDrift; dx++)
            for (int dz = -Larder.SmokeDrift; dz <= Larder.SmokeDrift; dz++)
            {
                // in der Säule der Pfanne steigt der Rauch bis auf die Höhe des Gestells
                if ((dx, dz) != (0, 0) && Rooms.IsWall(_world.GetBlock(rack.Offset(dx, 0, dz)))) continue;
                for (int dy = 1; dy <= Larder.SmokeRise; dy++)
                {
                    var q = rack.Offset(dx, -dy, dz);
                    if (Rooms.IsWall(_world.GetBlock(q))) break;
                    yield return q;
                }
            }
    }

    /// <summary>
    /// Ist die Decke weg oder steht jetzt eine Pfanne darunter, hält sich das Gestell anders fest. Findet es keinen Halt mehr, fällt es samt allem, was
    /// daran hängt (dann falsch).
    /// </summary>
    private bool HoldRack(BlockContainer c)
    {
        ushort id = _world.GetBlock(c.Pos);
        if (!Larder.IsRack(id)) return true;
        foreach (var (x, y, z) in RackNeighbors)
            if (!_world.IsLoaded(c.Pos.X + x, c.Pos.Y + y, c.Pos.Z + z)) return true;
        if (Larder.HoldFor(_world, c.Pos, Larder.RackAxis(id)) is { } hold)
        {
            SetSmokeBlock(c.Pos, Larder.Rack(Larder.RackAxis(id), hold));
            return true;
        }
        SetSmokeBlock(c.Pos, BlockIds.Air);
        DropContainerContents(c.Pos);
        DropFromBlock(c.Pos, new ItemStack(BlockIds.SmokeRack, 1));
        return false;
    }

    private static readonly (int X, int Y, int Z)[] RackNeighbors = [(0, 1, 0), (0, -1, 0), (0, -2, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)];

    // ---------------- Bedienen ----------------

    private bool UseSmoke(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        bool pan = Larder.IsPan(id);
        if (!pan && !Larder.IsRack(id)) return false;
        if (ContainerAt(pos) is not { } c) return true;
        if (c.Smoke is { } smoke) smoke.LookedAt = -1; // gleich nachsehen, ob es raucht
        TickSmokeAt(c);
        if (ContainerAt(pos) != c) return true; // es ist gerade heruntergefallen
        if (pan ? !UsePan(s, c, sneak) : !UseRack(s, c, sneak)) return true;
        SendInventory(s);
        EmitSound(pan ? Sound.PlaceWood : Sound.SmokeHook, pos.Center, pan ? 0.7f : 1);
        ShowSmoke(c);
        return true;
    }

    /// <summary>Holz aus der Hand hineinlegen (mit Umschalt so viel, wie passt), mit leerer Hand wieder herausnehmen, was noch nicht schwelt.</summary>
    private bool UsePan(PlayerSession s, BlockContainer c, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        var wood = c.Slots[0];
        if (held.IsEmpty)
        {
            if (wood.IsEmpty) return false;
            c.Slots[0] = ItemStack.Empty;
            GiveOrDrop(s, wood, s.Position + new Vec3d(0, 1, 0), send: false);
            return true;
        }
        if (!wood.IsEmpty && wood.Id != held.Id) return false;
        int put = System.Math.Min(sneak ? held.Count : 1, Larder.PanLimit(held.Id) - (wood.IsEmpty ? 0 : wood.Count));
        if (put <= 0) return false;
        c.Slots[0] = held.WithCount(put + (wood.IsEmpty ? 0 : wood.Count));
        s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - put));
        return true;
    }

    /// <summary>
    /// Für Räucher- und Trockengestell: Was dort hingehört, kommt aus der Hand an einen Haken (mit Umschalt so viele, wie passen). Sonst nimmt man ab: je Klick einen Haken, was
    /// fertig ist, zuerst; Rohes nur mit leerer Hand. Mit Umschalt und leerer Hand alles Fertige auf einmal.
    /// </summary>
    private bool UseRack(PlayerSession s, BlockContainer c, bool sneak)
    {
        var smoke = c.Smoke ??= new SmokeState();
        var held = s.Inventory.SelectedStack;
        if (!held.IsEmpty && HangsRaw(c, held.Id))
        {
            int left = sneak ? held.Count : 1, before = left;
            while (left > 0 && HookFor(c, smoke, held) is >= 0 and var hook)
            {
                var there = c.Slots[hook];
                int have = there.IsEmpty ? 0 : there.Count, put = System.Math.Min(left, HookLimit(c, held.Id) - have);
                var added = held.WithCount(put);
                smoke.Hours[hook] = have == 0 ? 0 : smoke.Hours[hook] * have / (have + put); // was neu dazukommt, muss erst aufholen
                c.Slots[hook] = held.WithCount(have + put) with { Data = have == 0 ? held.Data : Farming.MergedData(there, added) };
                smoke.Raw[hook] = held.WithCount(have + put) with { Data = 0 };
                left -= put;
            }
            if (left == before) return false;
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - (before - left)));
            return true;
        }
        bool any = false;
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < c.Slots.Length; i++)
            {
                bool raw = HangsRaw(c, c.Slots[i].Id);
                if (c.Slots[i].IsEmpty || raw != (pass == 1) || raw && (!held.IsEmpty || any)) continue;
                GiveOrDrop(s, c.Slots[i], s.Position + new Vec3d(0, 1, 0), send: false);
                c.Slots[i] = ItemStack.Empty;
                smoke.Clear(i);
                any = true;
                if (!sneak || raw) return true;
            }
        return any;
    }

    /// <summary>Lässt sich das an diesem Gestell räuchern oder trocknen?</summary>
    private static bool HangsRaw(BlockContainer c, ushort id) => c.Kind == ContainerKind.DryRack ? Larder.DryJobFor(id) is not null : Larder.JobFor(id) is not null;

    private static int HookLimit(BlockContainer c, ushort id) => c.Kind == ContainerKind.DryRack ? Larder.DryLimit(id) : Larder.HookLimit(id);

    /// <summary>
    /// Der Haken für dieses Stück: einer, an dem frisch Aufgehängtes derselben Art noch Platz lässt, dann ein leerer, zuletzt der mit derselben Art, der
    /// noch am wenigsten weit ist. −1, wenn keiner passt.
    /// </summary>
    private static int HookFor(BlockContainer c, SmokeState smoke, ItemStack held)
    {
        const double Fresh = 0.5; // Stunden
        int empty = -1, same = -1;
        for (int i = 0; i < c.Slots.Length; i++)
        {
            var s = c.Slots[i];
            if (s.IsEmpty) empty = empty < 0 ? i : empty;
            else if (s.SameKind(held) && s.Count < HookLimit(c, held.Id))
            {
                if (smoke.Hours[i] <= Fresh) return i;
                if (same < 0 || smoke.Hours[i] < smoke.Hours[same]) same = i;
            }
        }
        return empty >= 0 ? empty : same;
    }

    // ---------------- Zeigen ----------------

    /// <summary>Was an den Haken zu sehen ist: das Stück, wie es roh war, und wie dunkel es schon ist.</summary>
    private static ItemStack[] RackDisplay(BlockContainer c)
    {
        if (c.IsEmpty) return [];
        var shown = new ItemStack[c.Slots.Length];
        for (int i = 0; i < shown.Length; i++)
        {
            var s = c.Slots[i];
            var raw = c.Smoke?.Raw[i] ?? ItemStack.Empty;
            shown[i] = s.IsEmpty ? ItemStack.Empty
                : Larder.JobFor(s.Id) is { } job ? Larder.Hanging(s, Larder.StageOf((c.Smoke?.Hours[i] ?? 0) / job.Hours))
                : !raw.IsEmpty && Larder.JobFor(raw.Id)?.Smoked == s.Id ? Larder.Hanging(raw, Larder.SmokeStages - 1)
                : s with { Data = 0, Extra = 0 }; // verdorben
        }
        return shown;
    }

    private SmokeView SmokeViewOf(BlockContainer c)
    {
        static int Whole(double hours) => (int)System.Math.Round(hours, MidpointRounding.AwayFromZero);
        if (c.Kind == ContainerKind.SmokePan)
        {
            int hours = Whole(c.BurnLeft + (c.IsEmpty ? 0 : c.Slots[0].Count * Larder.SmolderHours(c.Slots[0].Id)));
            return new(c.Lit ? SmokeStand.PanLit : c.IsEmpty ? SmokeStand.PanEmpty : SmokeStand.PanCold, Hours: hours);
        }
        var smoke = c.Smoke ??= new SmokeState();
        int done = 0;
        double next = double.MaxValue;
        for (int i = 0; i < c.Slots.Length; i++)
        {
            if (c.Slots[i].IsEmpty) continue;
            if (Larder.JobFor(c.Slots[i].Id) is { } job) next = System.Math.Min(next, job.Hours - smoke.Hours[i]);
            else if (c.Slots[i].Id != ItemIds.Rot) done++;
        }
        if (c.IsEmpty) return new(SmokeStand.Empty);
        if (next == double.MaxValue) return new(done > 0 ? SmokeStand.Done : SmokeStand.NoSmoke, Done: done);
        if (!c.Lit) return new(smoke.Flames ? SmokeStand.TooHot : SmokeStand.NoSmoke, Done: done);
        double quality = smoke.Pan is { } p && PanAt(p) is { } pan ? Larder.SmokeQuality(pan.BurningFuel) : 1;
        return new(SmokeStand.Smoking, smoke.Space, Whole(next * Larder.SpaceFactor(smoke.Space) / quality), done);
    }

    /// <summary>Allen den neuen Stand melden, wenn er sich geändert hat.</summary>
    private void ShowSmoke(BlockContainer c)
    {
        var view = SmokeViewOf(c);
        if (_smokeShown.TryGetValue(c.Pos, out var old) && old == view) return;
        _smokeShown[c.Pos] = view;
        SendToAll(new SmokeStateMsg(c.Pos, view));
    }

    private void SendSmoke(PlayerSession s)
    {
        foreach (var (pos, view) in _smokeShown) s.Conn.Send(new SmokeStateMsg(pos, view));
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Probeläufe: Alles an diesem Gestell hing schon diesen Anteil seiner Zeit im Rauch (1 = fertig).</summary>
    public void SetSmokedForTest(BlockPos pos, double share) => RunOnTick(() =>
    {
        if (!_containers.TryGetValue(pos, out var c) || c.Smoke is not { } smoke) return;
        for (int i = 0; i < c.Slots.Length; i++)
        {
            if (c.Slots[i].IsEmpty || Larder.JobFor(c.Slots[i].Id) is not { } job) continue;
            smoke.Hours[i] = job.Hours * share;
            if (share >= 1) c.Slots[i] = Larder.Smoked(c.Slots[i]);
        }
        ShowSmoke(c);
    });

    /// <summary>Für Tests: was an den Haken hängt oder in der Pfanne liegt, wie viele Stunden Rauch je Haken und der Stand; null, wenn dort nichts steht.</summary>
    public (ItemStack[] Slots, double[] Hours, SmokeView View)? SmokeForTest(BlockPos pos)
    {
        (ItemStack[], double[], SmokeView)? result = null;
        RunOnTick(() =>
        {
            if (_containers.TryGetValue(pos, out var c) && c.Kind is ContainerKind.SmokeRack or ContainerKind.SmokePan)
                result = ([.. c.Slots], [.. c.Smoke?.Hours ?? []], SmokeViewOf(c));
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: An allen Gestellen und Pfannen vergeht so viel Spielzeit, als wäre inzwischen niemand hier gewesen.</summary>
    public void AgeSmokeForTest(double hours) => RunOnTick(() =>
    {
        var all = _containers.Values.Where(c => c.Kind is ContainerKind.SmokeRack or ContainerKind.SmokePan).ToList();
        foreach (var c in all)
        {
            TickSmokeAt(c);
            if (c.Smoke is { } smoke) smoke.LookedAt = -1;
        }
        foreach (var c in all) TickSmokeAt(c); // jetzt weiß jedes Gestell, woher sein Rauch kommt
        foreach (var c in all) c.Timer -= hours / 24;
        foreach (var c in all) TickSmokeAt(c);
    });
}
