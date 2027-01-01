using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Wurfhaken: werfen, festhaken, einholen.</summary>
public sealed partial class GameServer
{
    /// <summary>Haken in der Luft. Fasst einer nicht, ist er nach dem Rückweg wieder beim Werfer.</summary>
    private readonly List<(int Player, ItemStack Item, HookRope? Hook, Vec3d At, long Lands, long Back)> _hookFlights = [];

    private void ThrowHook(PlayerSession s, Vec3d look, ItemStack held)
    {
        if (held.Id != SpanIds.Grapple || held.IsEmpty || s.Carried || !double.IsFinite(look.Length) || look.Length < 0.5) return;
        look = look.Normalized();
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        // Eine Kante zum Greifen nah: ohne Wurf einhängen, zum Beispiel um sich abzuseilen
        if (VoxelRaycast.Cast(_world, eye, look, HookRope.ByHand, BlockRegistry.IsSolid) is { } near && ByHand(near, look) is { } placed)
        {
            if (!HookAllowed(s, placed)) return;
            s.Inventory.TakeOne(s.Inventory.Selected);
            SendInventory(s);
            HangHook(placed);
            return;
        }
        var (at, time, hook) = HookRope.Throw(_world, _nextSpan, eye, look);
        if (hook is not null && !HookAllowed(s, hook)) hook = null; // fremdes Land: Er rutscht ab
        var item = held.WithCount(1);
        s.Inventory.TakeOne(s.Inventory.Selected);
        SendInventory(s);
        long lands = _tickCount + (long)(time * TicksPerSecond);
        _hookFlights.Add((s.Id, item, hook, at, lands, lands + (hook is null ? (long)(0.9 * TicksPerSecond) : 0)));
        TellSpan(new HookFlightMsg(s.Id, eye, look, (float)time, hook is not null));
        EmitSound(Sound.HookWhirl, eye);
    }

    /// <summary>Der Haken am angeschauten Block: an der angeklickten Seite, von oben an der nächsten freien Kante.</summary>
    private HookRope? ByHand(RayHit hit, Vec3d look)
    {
        var (nx, ny, nz) = (hit.NormalX, hit.NormalY, hit.NormalZ);
        if (ny < 0) return null;
        if (ny == 0) return HookRope.At(_world, _nextSpan, hit.Block, nx > 0 ? 3 : nx < 0 ? 1 : nz > 0 ? 0 : 2);
        // obenauf: die Kante, zu der man schaut, zuerst
        foreach (int facing in Enumerable.Range(0, 4).OrderBy(f => Facings.Dir(f) is var (dx, dz) ? dx * look.X + dz * look.Z : 0))
            if (HookRope.At(_world, _nextSpan, hit.Block, facing) is { } hook) return hook;
        return null;
    }

    /// <summary>Auf fremdem Land hakt er nirgends. Sagt, warum nicht.</summary>
    private bool HookAllowed(PlayerSession s, HookRope hook) => MayTouch(s, hook.Edge, ClaimRight.All, locks: false) && MayTouch(s, hook.Top, ClaimRight.All, locks: false);

    private void HangHook(HookRope hook)
    {
        hook = hook with { Id = _nextSpan++ };
        Spans.Put(hook);
        TellSpan(new HookMsg(hook));
        EmitSound(Sound.HookCatch, hook.Line().From);
    }

    private void TickHooks()
    {
        foreach (var flight in _hookFlights.Where(f => f.Hook is not null ? f.Lands <= _tickCount : f.Back <= _tickCount).ToList())
        {
            _hookFlights.Remove(flight);
            // in der Zwischenzeit kann dort gebaut worden sein
            if (flight.Hook is { } hook && HookRope.At(_world, hook.Id, hook.Edge, hook.Facing) is { } still) HangHook(still);
            else if (PlayerById(flight.Player) is { } s) { GiveOrDrop(s, flight.Item, s.Position); SendInventory(s); }
            else SpawnDroppedItem(flight.At, flight.Item, Vec3d.Zero, 0.5);
        }
    }

    /// <summary>Er geht: Was noch fliegt, hat er wieder.</summary>
    private void ReturnFlyingHooks(int player)
    {
        foreach (var flight in _hookFlights.Where(f => f.Player == player).ToList())
        {
            _hookFlights.Remove(flight);
            if (PlayerById(player) is { } s) GiveOrDrop(s, flight.Item, s.Position, send: false);
        }
    }

    private bool HangsOn(HookRope hook, Vec3d feet) =>
        Ladders.At(_world, feet, below: true) is { Kind: LadderKind.Rope } rung && Spans.RopeIn(rung.Pos) == hook && !PlayerBody.Collides(_world, feet with { Y = feet.Y - 0.06 });

    private void TakeHook(PlayerSession s, int id)
    {
        if (Spans.Hook(id) is not { } hook) return;
        var (top, low) = hook.Line();
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        if (!SpanInReach(s, top with { Y = System.Math.Clamp(eye.Y, low.Y, top.Y) })) return;
        if (_players.Values.Any(p => !p.Dead && HangsOn(hook, p.Position)))
        {
            Reply(s, "Am Seil hängt noch jemand.");
            return;
        }
        RemoveHook(hook);
        GiveOrDrop(s, new ItemStack(SpanIds.Grapple, 1), s.Position, send: false);
        SendInventory(s);
        EmitSound(Sound.HookCatch, eye, 0.7f, 1.15f);
    }

    private void RemoveHook(HookRope hook)
    {
        Spans.RemoveHook(hook.Id);
        TellSpan(new SpanGoneMsg(SpanSort.Hook, hook.Id));
    }

    /// <summary>Der Block mit dem Haken ist weg, oder dem Seil kam etwas in den Weg: Es wird kürzer oder der Haken fällt.</summary>
    private void HooksBlockChanged(BlockPos pos)
    {
        foreach (var hook in Spans.Hooks.ToList())
        {
            if (pos != hook.Edge && pos != hook.Edge.Offset(0, 1, 0) && !(pos.X == hook.Top.X && pos.Z == hook.Top.Z && pos.Y <= hook.Top.Y + 1 && pos.Y > hook.Top.Y - HookRope.Rope)) continue;
            if (!Loaded(hook.Edge) || !Loaded(hook.Top.Offset(0, -HookRope.Rope, 0)) && hook.Top.Y > HookRope.Rope) continue;
            var now = HookRope.At(_world, hook.Id, hook.Edge, hook.Facing);
            if (now == hook) continue;
            RemoveHook(hook);
            if (now is null)
            {
                DropFromBlock(hook.Top, new ItemStack(SpanIds.Grapple, 1));
                continue;
            }
            Spans.Put(now);
            TellSpan(new HookMsg(now));
        }
    }
}
