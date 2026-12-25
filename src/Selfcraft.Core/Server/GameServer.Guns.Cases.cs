using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Was beim Schießen übrig bleibt: Leere Hülsen fliegen aus der Waffe und liegen dann als Gegenstände am Boden, neben gleichen als ein Stapel. Dazu Magazine,
/// die mit ihrem Inhalt aus der Waffe kommen und wieder hinein, und der Schalldämpfer, der sich abnutzt.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Hülsen, die gleich herausfliegen (<paramref name="Lands"/> falsch) oder gleich am Boden liegen.</summary>
    private sealed record FlyingCase(long Tick, int Player, ItemStack Case, Vec3d Spot, Sound Action, bool Lands);

    private readonly List<FlyingCase> _cases = [];

    /// <summary>So lange fliegt eine Hülse, bis sie liegt, und so lange liegt sie mindestens, bevor man sie aufhebt (Sekunden).</summary>
    private const double CaseFlight = 0.5, CaseRest = 1.2;

    /// <summary>In diesem Umkreis kommt eine neue Hülse auf den Haufen, der schon da liegt.</summary>
    private const double CasePile = 1.6;

    /// <summary>Für Tests: alles, was gerade lose am Boden liegt, dazu die Hülsen, die noch fliegen.</summary>
    public ItemStack[] LooseStacksForTest()
    {
        ItemStack[] all = [];
        RunOnTick(() => all = [.. _entities.All.Where(e => e.Kind == Entities.EntityKind.Item && !e.Removed).Select(e => e.Item), .. _cases.Select(c => c.Case)]);
        return all;
    }

    private void EjectAfter(PlayerSession s, Gun gun)
    {
        var action = gun.Action switch { GunAction.Lever => Sound.LeverWork, GunAction.Bolt => Sound.BoltWork, GunAction.Pump => Sound.PumpWork, _ => Sound.None };
        long at = _tickCount + (action == Sound.None ? 0 : (int)System.Math.Round(gun.Cooldown * GunMotion.EjectShare * TicksPerSecond));
        _cases.Add(new FlyingCase(at, s.Id, new ItemStack(gun.Case, 1), CaseSpot(s, sideways: true), action, Lands: false));
    }

    /// <summary>Leere Hülsen fallen dem Spieler vor die Füße (Trommel, Kipplauf) oder fliegen nach rechts weg.</summary>
    private void DropCases(PlayerSession s, ushort brass, int count, bool sideways)
    {
        if (brass == 0 || count <= 0) return;
        var stack = new ItemStack(brass, count);
        SendToAll(new GunCaseMsg(s.Id, brass, (byte)count));
        _cases.Add(new FlyingCase(_tickCount + (int)(CaseFlight * TicksPerSecond), s.Id, stack, CaseSpot(s, sideways), Sound.None, Lands: true));
    }

    /// <summary>Wo eine Hülse landet: auf dem Boden neben oder vor dem Spieler, nie hinter einer Wand.</summary>
    private Vec3d CaseSpot(PlayerSession s, bool sideways)
    {
        double turn = s.Yaw - (sideways ? System.Math.PI / 2 : 0) + (_rng.NextDouble() - 0.5) * 0.7, far = sideways ? 1.6 + _rng.NextDouble() * 0.4 : 0.6 + _rng.NextDouble() * 0.2;
        var from = s.Position + new Vec3d(0, 1, 0);
        var dir = new Vec3d(-System.Math.Sin(turn), 0, -System.Math.Cos(turn));
        if (VoxelRaycast.Cast(_world, from, dir, far, BlockRegistry.IsSolid) is { } wall) far = System.Math.Max(0, wall.Distance - 0.2);
        var at = from + dir * far;
        double down = VoxelRaycast.Cast(_world, at, new Vec3d(0, -1, 0), 6, BlockRegistry.IsSolid)?.Distance ?? 1;
        return at with { Y = at.Y - down + 0.02 };
    }

    private void TickCases()
    {
        for (int i = _cases.Count - 1; i >= 0; i--)
        {
            var c = _cases[i];
            if (c.Tick > _tickCount) continue;
            _cases.RemoveAt(i);
            if (c.Lands) LandCase(c);
            else
            {
                if (_players.TryGetValue(c.Player, out var s) && c.Action != Sound.None) EmitSound(c.Action, MuzzleOf(s));
                SendToAll(new GunCaseMsg(c.Player, c.Case.Id, 1));
                _cases.Add(c with { Tick = _tickCount + (int)(CaseFlight * TicksPerSecond), Lands = true });
            }
        }
    }

    private void LandCase(FlyingCase c)
    {
        EmitSound(Sound.CaseFall, c.Spot, 1, c.Case.Id == ItemIds.ShellCase ? 0.72f : 0.95f + 0.1f * (float)_rng.NextDouble());
        int left = c.Case.Count;
        foreach (var e in _entities.All)
        {
            if (left == 0) break;
            if (e.Removed || e.Kind != Entities.EntityKind.Item || !e.Item.SameKind(c.Case) || (e.Body.Position - c.Spot).Length > CasePile) continue;
            int put = System.Math.Min(left, ItemRegistry.MaxStack(c.Case.Id) - e.Item.Count);
            if (put <= 0) continue;
            e.Item = e.Item.WithCount(e.Item.Count + put);
            (e.Age, e.PickupDelay) = (0, System.Math.Max(e.PickupDelay, CaseRest));
            left -= put;
        }
        if (left > 0) _entities.SpawnItem(c.Spot, c.Case.WithCount(left), Vec3d.Zero, CaseRest);
    }

    /// <summary>Vor dem Speichern: Was noch fliegt, liegt schon, damit keine Hülse verloren geht.</summary>
    private void LandAllCases()
    {
        foreach (var c in _cases) LandCase(c);
        _cases.Clear();
    }

    // ---------------- Magazine ----------------

    /// <summary>Die Waffe ohne ihr Magazin, und das Magazin mit allem, was darin steckte. Null, wenn keines daran ist.</summary>
    private (ItemStack Gun, ItemStack Magazine)? WithoutMagazine(ItemStack gun)
    {
        if (_guns.Of(gun) is not { } build || build[PartSlot.Magazine] is { IsEmpty: true } || build.With(PartSlot.Magazine, default) is not { } bare) return null;
        var (round, count) = GunState.Loaded(gun);
        return Fitted(GunState.WithLoad(gun, 0, 0), bare) is { } changed ? (changed, Magazines.With(build[PartSlot.Magazine].Stack, round, count)) : null;
    }

    /// <summary>Die Waffe (ohne Magazin) mit diesem darin; sein Inhalt gehört jetzt ihr. Null, wenn es nicht passt.</summary>
    private ItemStack? WithMagazine(ItemStack gun, ItemStack magazine)
    {
        if (_guns.Of(gun)?.With(PartSlot.Magazine, FittedPart.Of(magazine.WithCount(1))) is not { } build || Fitted(gun, build) is not { } changed) return null;
        var (round, count) = Magazines.Loaded(magazine);
        return GunState.WithLoad(changed, round, count);
    }

    /// <summary>Was von einer zerbrochenen Waffe bleibt: das Magazin oder die Patronen und alles, was man unterwegs abnehmen könnte. Lauf und Schaft sind hin.</summary>
    private List<ItemStack> LeftOf(ItemStack gun)
    {
        var left = new List<ItemStack>();
        if (WithoutMagazine(gun) is { } x)
        {
            left.Add(x.Magazine);
            gun = x.Gun;
        }
        left.AddRange(Muzzle.Unloaded(gun));
        if (_guns.Of(gun) is { } build)
            foreach (var part in build.Parts)
                if (GunParts.Of(part.Item) is { } p && !build.Needs(p.Slot)) left.Add(part.Stack);
        return left;
    }

    // ---------------- Schalldämpfer ----------------

    /// <summary>Ein Schuss durch den Schalldämpfer: Mit etwas Pech ist er danach eine Stufe schlechter, nach der letzten ist er hin.</summary>
    private ItemStack WearMuzzle(PlayerSession s, ItemStack gun)
    {
        if (_guns.Of(gun) is not { } build || GunParts.Of(build[PartSlot.Muzzle].Item) is not { WearShots: > 0 } part) return gun;
        if (WearPoints(1) <= 0 || _rng.NextDouble() * part.WearShots >= 1) return gun;
        var fitted = build[PartSlot.Muzzle];
        bool gone = fitted.Extra + 1 >= part.States;
        if (build.With(PartSlot.Muzzle, gone ? default : fitted with { Extra = fitted.Extra + 1 }) is not { } next || Fitted(gun, next) is not { } changed) return gun;
        if (gone)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{part.Name} ist hin."));
            EmitSound(Sound.ToolBreak, MuzzleOf(s), 1, 0.92f);
        }
        return changed;
    }
}
