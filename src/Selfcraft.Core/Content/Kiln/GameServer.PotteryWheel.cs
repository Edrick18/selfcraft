using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Töpferscheibe (Regeln: <see cref="PotteryWheel"/>). Der Behälter trägt den Stand: <c>Setting</c> die Form + 1, <c>Phase</c> der Handgriff, <c>Progress</c> wie weit er
/// ist, <c>Progress2</c> wie stark das Stück eiert; im ersten Feld liegt der Ton, im zweiten das fertige Stück, bis es jemand abnimmt.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Wer gerade an welcher Scheibe die Taste hält, mit dem Takt seiner letzten Meldung.</summary>
    private readonly Dictionary<BlockPos, (int Player, long Tick)> _throwing = new();

    /// <summary>Wie gut der Motor einer Scheibe versorgt ist (0 bis 1).</summary>
    private readonly Dictionary<BlockPos, double> _wheelMotors = new();

    private bool UsePotteryWheel(PlayerSession s, BlockPos pos, bool sneak)
    {
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        var made = c.Slots[PotteryWheel.OutSlot];
        if (!made.IsEmpty)
        {
            if (!held.IsEmpty && !held.SameKind(made) && !Workpieces.IsClay(Workpieces.KindFor(held.Id))) return Reply(s, "Erst das fertige Stück abnehmen, mit leerer Hand.");
            c.Slots[PotteryWheel.OutSlot] = ItemStack.Empty;
            (c.Setting, c.Phase, c.Progress, c.Progress2) = (0, 0, 0, 0);
            GiveOrDrop(s, made, pos.Center + new Vec3d(0, 0.6, 0));
            EmitPut(made.Id, pos.Center, taken: true);
        }
        else if (c.Setting > 0 && sneak && held.IsEmpty)
        {
            var clay = c.Slots[PotteryWheel.ClaySlot];
            c.Slots[PotteryWheel.ClaySlot] = ItemStack.Empty;
            (c.Setting, c.Phase, c.Progress, c.Progress2) = (0, 0, 0, 0);
            GiveOrDrop(s, clay, pos.Center + new Vec3d(0, 0.6, 0));
            EmitSound(Sound.BreakClay, pos.Center);
        }
        else if (c.Setting > 0) return true; // gedreht wird mit gehaltener Taste
        else if (Workpieces.IsClay(Workpieces.KindFor(held.Id))) return true; // die Form wählt man im Fenster (WheelFormMsg)
        else return Reply(s, held.IsEmpty ? "Die Scheibe ist leer. Mit Ton in der Hand wählt man die Form." : "Auf die Scheibe gehört Ton.");
        ShowKiln(c);
        return true;
    }

    /// <summary>Aus dem Fenster der Formen: nimmt den Ton aus dem Gepäck und setzt ihn auf die Scheibe.</summary>
    internal void StartWheel(int player, BlockPos pos, int form)
    {
        if (PlayerById(player) is not { Dead: false } s || !InReach(s, pos) || !KilnIds.IsWheel(_world.GetBlock(pos)) || form < 0 || form >= PotteryWheel.Forms.Length || ContainerAt(pos) is not { } c) return;
        var f = PotteryWheel.Forms[form];
        var kind = Workpieces.KindFor(s.Inventory.SelectedStack.Id);
        if (c.Setting > 0 || !c.Slots[PotteryWheel.OutSlot].IsEmpty) { Reply(s, "Auf der Scheibe steht schon ein Stück."); return; }
        if (!PotteryWheel.Takes(f, kind)) { Reply(s, "Dafür gehört ein anderer Ton auf die Scheibe."); return; }
        if (BlockRegistry.IsSolid(_world.GetBlock(pos.Offset(0, 1, 0)))) { Reply(s, "Über der Scheibe ist kein Platz."); return; }
        ushort clay = Workpieces.Material(kind);
        int need = PotteryWheel.Clay(f);
        if (!Creative(s))
        {
            if (s.Inventory.CountOf(clay) < need) { Reply(s, $"Dafür braucht es {need} Klumpen Ton."); return; }
            for (int i = 0; i < need; i++) s.Inventory.TakeOneOf(clay, out _);
            SendInventory(s);
        }
        c.Slots[PotteryWheel.ClaySlot] = new ItemStack(clay, need);
        (c.Setting, c.Phase, c.Progress, c.Progress2) = (form + 1, 0, 0, 0);
        EmitSound(Sound.PlaceClay, pos.Center);
        ShowKiln(c);
    }

    /// <summary>Der Spieler hält die Taste auf der Scheibe (<see cref="HandleGrind"/>).</summary>
    private void PressWheel(PlayerSession s, BlockPos pos)
    {
        if (ContainerAt(pos) is not { Setting: > 0 }) return;
        _throwing[pos] = (s.Id, _tickCount);
        _handTurned[pos] = _workTick;
        _active.Add(pos);
    }

    private bool Throwing(BlockPos pos) => _throwing.TryGetValue(pos, out var t) && _tickCount - t.Tick <= TicksPerSecond * 3 / 4;

    /// <summary>Wie schnell die Scheibe im Verhältnis zur Vollfahrt läuft.</summary>
    private double WheelRate(BlockPos pos, ushort id) => KilnIds.Of(id).Kind.Part switch
    {
        KilnPart.BeltWheel => System.Math.Min(1.5, WorksRate(pos)),
        KilnPart.MotorWheel => _wheelMotors.GetValueOrDefault(pos),
        _ => 1,
    };

    /// <summary>In jedem Takt: der Blick dessen, der die Taste hält, führt die Hand am Ton.</summary>
    private void TickWheels()
    {
        if (_throwing.Count == 0) return;
        foreach (var (pos, by) in _throwing.ToList())
        {
            ushort id = _world.GetBlock(pos);
            if (!Throwing(pos) || !KilnIds.IsWheel(id) || PlayerById(by.Player) is not { Dead: false } s || ContainerAt(pos) is not { Setting: > 0 } c)
            {
                _throwing.Remove(pos);
                if (KilnIds.IsWheel(id) && ContainerAt(pos) is { } still) ShowKiln(still);
                continue;
            }
            double rate = WheelRate(pos, id);
            if (rate <= 0.05) { ShowKiln(c); continue; }
            var form = PotteryWheel.Forms[c.Setting - 1];
            var eye = s.Position + new Vec3d(-pos.X, PlayerBody.EyeHeight - pos.Y, -pos.Z);
            var look = new Vec3d(-System.Math.Sin(s.Yaw) * System.Math.Cos(s.Pitch), System.Math.Sin(s.Pitch), -System.Math.Cos(s.Yaw) * System.Math.Cos(s.Pitch));
            double off = PotteryWheel.Off(eye, look, PotteryWheel.Target(form, (WheelPhase)c.Phase, c.Progress, eye));
            if (RunWheel(c, KilnIds.Of(id).Kind.Part, 1.0 / TicksPerSecond, rate, off)) CountMade(s, c.Slots[PotteryWheel.OutSlot]);
            if (_tickCount % 9 == 0) EmitSound(Sound.ClayPat, pos.Center + new Vec3d(0, 0.5, 0), 0.35f, 0.8f + 0.1f * (float)c.Progress);
        }
    }

    /// <summary>Ein Stück Arbeit an der Scheibe; wahr, wenn das Stück damit fertig ist.</summary>
    private bool RunWheel(BlockContainer c, KilnPart part, double dt, double rate, double off)
    {
        var (speed, ease) = PotteryWheel.Pace(part);
        var before = (WheelPhase)c.Phase;
        var (phase, progress, wobble, sagged) = PotteryWheel.Step(c.Setting - 1, before, c.Progress, c.Progress2, dt, speed * rate, ease, off);
        (c.Phase, c.Progress, c.Progress2) = ((int)phase, progress, wobble);
        bool done = phase == WheelPhase.Done && before != WheelPhase.Done;
        if (sagged) EmitSound(Sound.BreakClay, c.Pos.Center + new Vec3d(0, 0.5, 0), 0.7f, 0.85f);
        if (done)
        {
            c.Slots[PotteryWheel.OutSlot] = PotteryWheel.Made(c.Setting - 1, Workpieces.KindFor(c.Slots[PotteryWheel.ClaySlot].Id));
            c.Slots[PotteryWheel.ClaySlot] = ItemStack.Empty;
            EmitSound(Sound.PlaceClay, c.Pos.Center + new Vec3d(0, 0.5, 0), 0.8f, 1.2f);
        }
        ShowKiln(c);
        return done;
    }

    private ItemStack[] WheelDisplay(BlockContainer c)
    {
        if (c.Setting <= 0 || c.Setting > PotteryWheel.Forms.Length) return [];
        var made = c.Slots[PotteryWheel.OutSlot];
        var clay = !made.IsEmpty ? Clays.HueOf(made) switch { ClayHue.Earth => WorkKind.RedClay, ClayHue.Fire => WorkKind.FireClay, _ => WorkKind.Clay } : Workpieces.KindFor(c.Slots[PotteryWheel.ClaySlot].Id);
        return PotteryWheel.Marker(new WheelView(c.Setting - 1, (WheelPhase)c.Phase, c.Progress, c.Progress2, Throwing(c.Pos) && WheelRate(c.Pos, _world.GetBlock(c.Pos)) > 0.05, clay));
    }

    // ---------------- Strom ----------------

    private double WheelWatts(BlockPos p) => Throwing(p) ? PotteryWheel.MotorWatts : PotteryWheel.IdleWatts;

    private void ServeWheel(BlockPos p, GridShare share) => _wheelMotors[p] = share.Want >= PotteryWheel.MotorWatts * 0.9 ? share.Ratio : share.Enough ? 1 : 0;

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Stand einer Scheibe.</summary>
    public (int Form, WheelPhase Phase, double Progress, double Wobble, ItemStack Clay, ItemStack Out)? WheelForTest(BlockPos pos)
    {
        (int, WheelPhase, double, double, ItemStack, ItemStack)? found = null;
        RunOnTick(() =>
        {
            if (KilnIds.IsWheel(_world.GetBlock(pos)) && ContainerAt(pos) is { } c) found = (c.Setting - 1, (WheelPhase)c.Phase, c.Progress, c.Progress2, c.Slots[PotteryWheel.ClaySlot], c.Slots[PotteryWheel.OutSlot]);
        });
        return found;
    }

    public void SetWheelForTest(BlockPos pos, int form, WheelPhase phase, double progress, double wobble = 0, WorkKind clay = WorkKind.Clay) => RunOnTick(() =>
    {
        if (!KilnIds.IsWheel(_world.GetBlock(pos)) || ContainerAt(pos) is not { } c) return;
        (c.Setting, c.Phase, c.Progress, c.Progress2) = (form + 1, (int)phase, progress, wobble);
        c.Slots[PotteryWheel.ClaySlot] = phase == WheelPhase.Done ? ItemStack.Empty : new ItemStack(Workpieces.Material(clay), PotteryWheel.Clay(PotteryWheel.Forms[form]));
        c.Slots[PotteryWheel.OutSlot] = phase == WheelPhase.Done ? PotteryWheel.Made(form, clay) : ItemStack.Empty;
        ShowKiln(c);
    });
}
