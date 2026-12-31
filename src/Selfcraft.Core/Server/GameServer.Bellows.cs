using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Blasebälge (<see cref="Blowing"/>): Mit gehaltener rechter Taste getreten geben sie der Esse, auf die ihre Düse zeigt, je Stoß ein paar Sekunden Wind; der große gibt ihn,
/// solange seine Welle läuft. <see cref="BlockContainer.Setting"/> zählt die Stöße des einfachen, <see cref="BlockContainer.Progress"/> den laufenden Stoß.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Wie viele Sekunden Wind noch vorrätig ist, je getretenem Blasebalg. Wird nicht gespeichert.</summary>
    private readonly Dictionary<BlockPos, double> _bellowsAir = new();

    /// <summary>Bläst gerade ein Blasebalg in diesen Ofen? Nur der, dessen Düse hierher zeigt.</summary>
    private bool HasBellows(BlockPos pos)
    {
        for (int d = 0; d < 6; d++)
        {
            var p = PowerNet.Step(pos, d);
            ushort id = _world.GetBlock(p);
            if (!Metalwork.IsBellows(id) || Metalwork.Blown(p, id) != pos) continue;
            if (Metalwork.IsLargeBellows(id) ? RatioAt(p) * GearingAt(p) >= Blowing.LeastRate : _bellowsAir.GetValueOrDefault(p) > 0) return true;
        }
        return false;
    }

    private bool UseBellows(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!Metalwork.IsHandBellows(id)) return false;
        var front = Metalwork.Blown(pos, id);
        if (!ContainerRules.HasFire(ContainerRules.KindOf(_world.GetBlock(front)))) return Reply(s, "Vor der Düse steht kein Ofen.");
        return s.Inventory.SelectedStack.IsEmpty || Reply(s, "Zum Treten braucht man die leere Hand.");
    }

    /// <summary>Im Takt der Maschinen, solange jemand tritt oder noch Wind vorrätig ist.</summary>
    private void TickBellows(BlockPos pos, ushort id, double dt)
    {
        double air = System.Math.Max(0, _bellowsAir.GetValueOrDefault(pos) - dt);
        bool trodden = HandTurned(pos);
        if (ContainerAt(pos) is not { Kind: ContainerKind.Bellows } c) return;
        if (trodden)
        {
            c.Progress += dt / Blowing.StrokeSeconds;
            for (; c.Progress >= 1; c.Progress--)
            {
                air = System.Math.Min(Blowing.MostAir(id), air + Blowing.AirPerStroke(id));
                if (!Metalwork.IsCrudeBellows(id) || ++c.Setting < Blowing.CrudeStrokes) continue;
                BurstBellows(pos);
                return;
            }
        }
        if (air > 0) _bellowsAir[pos] = air;
        else _bellowsAir.Remove(pos);
        if (!trodden && air <= 0) _active.Remove(pos);
        ShowNow(c, BellowsDisplay(c));
    }

    /// <summary>Der einfache Blasebalg reißt: Fell und Stöcke taugen zu nichts mehr.</summary>
    private void BurstBellows(BlockPos pos)
    {
        _bellowsAir.Remove(pos);
        _handTurned.Remove(pos);
        _active.Remove(pos);
        EmitSound(Sound.BreakWood, pos.Center, 0.8f, 0.8f);
        TakeBlock(pos, _world.GetBlock(pos), null, gives: false);
    }

    private ItemStack[] BellowsDisplay(BlockContainer c) =>
        HandTurned(c.Pos) || c.Setting > 0 ? [Blowing.Marker(_world.GetBlock(c.Pos), HandTurned(c.Pos), c.Setting)] : [];

    private int BellowsStrokes(BlockPos pos, ushort block) => Metalwork.IsCrudeBellows(block) && _containers.TryGetValue(pos, out var c) && c.Kind == ContainerKind.Bellows ? c.Setting : 0;

    private static ItemStack WornBellows(ItemStack drop, int strokes) => strokes > 0 && Metalwork.IsCrudeBellows(drop.Id) ? drop with { Extra = strokes } : drop;

    private void BellowsPlaced(BlockPos pos, ItemStack from)
    {
        if (from.Extra > 0 && Metalwork.IsCrudeBellows(from.Id) && ContainerAt(pos) is { Kind: ContainerKind.Bellows } c) c.Setting = from.Extra;
    }

    /// <summary>Für Tests und den Probelauf: so viele Stöße auf einmal.</summary>
    public void TreadBellowsForTest(BlockPos pos, int strokes) => RunOnTick(() =>
    {
        ushort id = _world.GetBlock(pos);
        if (!Metalwork.IsHandBellows(id)) return;
        _handTurned[pos] = _workTick;
        _active.Add(pos);
        for (int i = 0; i < strokes && _world.GetBlock(pos) == id; i++) TickBellows(pos, id, Blowing.StrokeSeconds + 1e-9);
    });

    /// <summary>Für Tests: bekommt dieser Ofen gerade Wind?</summary>
    public bool IsBlownForTest(BlockPos pos)
    {
        bool blown = false;
        RunOnTick(() => blown = HasBellows(pos));
        return blown;
    }
}
