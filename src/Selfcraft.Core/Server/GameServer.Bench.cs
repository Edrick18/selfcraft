using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Die Waffenbank (<see cref="WeaponBench"/>): Bauplan wählen, Teile auflegen, mit gehaltener Taste Schritt für Schritt arbeiten. Im Behälter stehen die Teile
/// (je Eintrag des Plans ein Feld), der Plan (<see cref="BlockContainer.Setting"/>), der Schritt (Setting2) und der Fortschritt darin.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Wer gerade an welcher Bank arbeitet und seit wie vielen Takten.</summary>
    private readonly Dictionary<int, (BlockPos Bench, int Ticks)> _benchWork = new();

    private readonly Dictionary<BlockPos, BenchView> _benchShown = new();

    private static Vec3d AboveBench(BlockContainer c) => c.Pos.Center + new Vec3d(0, 0.6, 0);

    private BlockContainer? BenchAt(PlayerSession s, BlockPos pos) =>
        !s.Dead && s.SleepPos is null && InReach(s, pos) && WeaponBench.Is(_world.GetBlock(pos)) && ContainerAt(pos) is { Kind: ContainerKind.WeaponBench } c ? c : null;

    /// <summary>
    /// Rechtsklick auf die Bank: ohne Plan öffnet sich die Wahl (mit einer Schusswaffe in der Hand das Umbauen), mit Plan legt man Teile auf. Mit leerer Hand
    /// kommt das zuletzt aufgelegte zurück, solange nichts gearbeitet ist, mit Umschalt alles.
    /// </summary>
    private bool UseBench(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (!WeaponBench.Is(id)) return false;
        if (BenchAt(s, pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        if (WeaponBench.Plan(c.Setting) is not { } plan)
        {
            ClearBench(s, c); // ein Plan, den es nicht mehr gibt: die Teile zurück
            s.Conn.Send(new BenchOpenMsg(pos, Refit: GunState.Has(held.Id) && !WeaponBench.IsHorse(id)));
        }
        else if (held.IsEmpty)
        {
            int last = Array.FindLastIndex(c.Slots, x => !x.IsEmpty);
            if (sneak) ClearBench(s, c);
            else if (last < 0) s.Conn.Send(new BenchOpenMsg(pos, Refit: false));
            else if (c.Setting2 == 0 && c.Progress == 0)
            {
                ushort off = c.Slots[last].Id;
                GiveOrDrop(s, c.Slots[last], AboveBench(c));
                c.Slots[last] = ItemStack.Empty;
                if (plan.IsRepair && last == 0) ClearBench(s, c);
                EmitPut(off, AboveBench(c), taken: true);
            }
        }
        else if (WeaponBench.PlaceFor(plan, held, c.Slots) is >= 0 and var slot)
        {
            int n = System.Math.Min(held.Count, plan.Parts[slot].Count - c.Slots[slot].Count);
            c.Slots[slot] = held.WithCount(c.Slots[slot].Count + n);
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - n));
            SendInventory(s);
            EmitPut(held.Id, AboveBench(c));
        }
        else if (!WeaponBench.IsTool(held)) SmithHint(s, "Das gehört nicht zu diesem Bauplan.");
        ShowBench(c);
        return true;
    }

    private void HandleBench(PlayerSession s, BenchMsg m)
    {
        if (m.Action == BenchAction.Rest)
        {
            StopBenchWork(s.Id);
            return;
        }
        if (BenchAt(s, m.Pos) is not { } c) return;
        switch (m.Action)
        {
            case BenchAction.Cancel:
                ClearBench(s, c);
                break;
            case BenchAction.Choose when WeaponBench.Plan(m.Plan) is { } plan:
                if (c.Setting2 > 0 || c.Progress > 0) return; // erst abräumen, was schon in Arbeit ist
                if (!WeaponBench.Allows(_world.GetBlock(m.Pos), plan))
                {
                    SmithHint(s, "Dafür braucht es die Waffenbank.");
                    return;
                }
                var held = s.Inventory.SelectedStack;
                if (plan.IsRepair && !(held.Id == plan.Output && WeaponBench.Worn(held))) return;
                ClearBench(s, c);
                c.Setting = plan.Id;
                if (plan.IsRepair)
                {
                    held = s.Inventory.SelectedStack;
                    c.Slots[0] = held.WithCount(1);
                    s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - 1));
                    SendInventory(s);
                }
                EmitSound(Sound.PlaceWood, AboveBench(c), 0.6f, 1.2f);
                break;
            case BenchAction.Work when WeaponBench.Plan(c.Setting) is { } plan:
                var step = plan.Steps[System.Math.Min(c.Setting2, plan.Steps.Length - 1)];
                if (WeaponBench.Missing(plan, c.Setting2, c.Slots) is >= 0 and var part) SmithHint(s, $"Es fehlt: {plan.PartName(part)}.");
                else if (!WeaponBench.Fits(step.Tool, s.Inventory.SelectedStack)) SmithHint(s, $"{step.Name}: Dafür braucht es {ToolArticle(step.Tool)}.");
                else _benchWork.TryAdd(s.Id, (m.Pos, 0));
                break;
        }
        ShowBench(c);
    }

    private static string ToolArticle(BenchTool tool) => tool switch
    {
        BenchTool.Knife => "ein Messer",
        BenchTool.Hammer => "einen Hammer",
        BenchTool.Drill => "einen Löffelbohrer",
        _ => "eine Feile",
    };

    /// <summary>Alles von der Bank zurück ins Gepäck; angefangene Arbeit ist verloren, die Teile nicht.</summary>
    private void ClearBench(PlayerSession s, BlockContainer c)
    {
        for (int i = 0; i < c.Slots.Length; i++)
        {
            if (c.Slots[i].IsEmpty) continue;
            GiveOrDrop(s, c.Slots[i], AboveBench(c));
            c.Slots[i] = ItemStack.Empty;
        }
        EmptyBench(c);
    }

    private static void EmptyBench(BlockContainer c)
    {
        Array.Fill(c.Slots, ItemStack.Empty);
        (c.Setting, c.Setting2, c.Progress) = (0, 0, 0);
    }

    private void StopBenchWork(int player)
    {
        if (_benchWork.Remove(player, out var w) && _containers.TryGetValue(w.Bench, out var c)) ShowBench(c);
    }

    /// <summary>In jedem Takt: Wer die Taste hält, arbeitet weiter. Es endet, wenn etwas fehlt, das Werkzeug wechselt oder er weggeht.</summary>
    private void TickBenches()
    {
        if (_benchWork.Count > 0)
            foreach (var (who, w) in _benchWork.ToList())
            {
                if (!_players.TryGetValue(who, out var s) || BenchAt(s, w.Bench) is not { } c || WeaponBench.Plan(c.Setting) is not { } plan
                    || c.Setting2 >= plan.Steps.Length || plan.Steps[c.Setting2] is var step && !WeaponBench.Fits(step.Tool, s.Inventory.SelectedStack)
                    || WeaponBench.Missing(plan, c.Setting2, c.Slots) >= 0)
                {
                    StopBenchWork(who);
                    continue;
                }
                int ticks = w.Ticks + 1;
                _benchWork[who] = w with { Ticks = ticks };
                if (ticks % (int)(WeaponBench.SoundSeconds * TicksPerSecond) == 1)
                {
                    var (sound, gain, pitch) = WeaponBench.WorkSound(step);
                    EmitSound(sound, AboveBench(c), gain, pitch * (0.95f + 0.1f * (float)_rng.NextDouble()));
                }
                c.Progress += Dt / step.Seconds;
                if (c.Progress >= 1 - 1e-6)
                {
                    c.Progress = 0;
                    if (++c.Setting2 >= plan.Steps.Length) FinishBench(s, c, plan);
                }
                if (ticks % (int)(WeaponBench.WearSeconds * TicksPerSecond) == 0) WearSelected(s); // zuletzt: ein zerbrochenes Werkzeug beendet die Arbeit erst danach
                ShowBench(c);
            }
        if (_tickCount % DisplayEveryTicks == 0) ShowBenches();
    }

    private void FinishBench(PlayerSession s, BlockContainer c, BenchPlan plan)
    {
        var made = plan.Result(c.Slots);
        if (plan.Build(c.Slots) is { } build)
        {
            if (Fitted(made, build) is not { } fitted)
            {
                c.Setting2 = plan.Steps.Length - 1; // nichts verloren: Die Teile liegen noch da
                StopBenchWork(s.Id);
                Reply(s, TooManyBuilds);
                return;
            }
            made = fitted;
        }
        EmptyBench(c);
        CountMade(s, made); // GameServer.Record.cs
        GiveOrDrop(s, made, AboveBench(c));
        if (Bowyer.IsStrung(plan.Output)) EmitSound(Sound.Stringing, AboveBench(c));
        else EmitSound(Sound.CrossbowLoaded, AboveBench(c), 0.9f, 0.9f);
        StopBenchWork(s.Id);
    }

    // ---------------- Was darauf zu sehen ist ----------------

    private BenchView? BenchViewOf(BlockContainer c)
    {
        if (c.Kind != ContainerKind.WeaponBench || WeaponBench.Plan(c.Setting) is not { } plan) return null;
        bool working = false;
        foreach (var w in _benchWork.Values) working |= w.Bench == c.Pos;
        return new BenchView(c.Setting, c.Setting2, (int)(c.Progress * BenchView.Full), working, c.Slots[..plan.Parts.Length]);
    }

    /// <summary>Die Bank allen zeigen, wenn sich seit der letzten Meldung etwas geändert hat.</summary>
    private void ShowBench(BlockContainer c)
    {
        if (_catchingUp) return; // das holt ShowBenches nach
        var now = BenchViewOf(c);
        bool had = _benchShown.TryGetValue(c.Pos, out var old);
        if (now is null && !had || had && now is not null && now.Same(old!)) return;
        if (now is null) _benchShown.Remove(c.Pos);
        else _benchShown[c.Pos] = now;
        SendToAll(new BenchStateMsg(c.Pos, now));
    }

    private void ShowBenches()
    {
        foreach (var (pos, c) in _containers)
            if (c.Kind == ContainerKind.WeaponBench && _world.HasChunk(pos.Chunk)) ShowBench(c);
        if (_benchShown.Count == 0) return;
        foreach (var pos in _benchShown.Keys.Where(p => !_containers.ContainsKey(p)).ToList())
        {
            _benchShown.Remove(pos);
            SendToAll(new BenchStateMsg(pos, null));
        }
    }
}
