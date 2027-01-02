using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Zielscheiben: Was die Scheibe trifft, zählt nach dem Ring; Pfeile, Bolzen und Speere bleiben stecken, Kugeln und Steine hinterlassen Löcher.</summary>
public sealed partial class GameServer
{
    private readonly record struct DiscHit(BlockPos Pos, double Distance, double X, double Y, bool Front)
    {
        public int Ring => Front ? TargetState.Ring(X, Y) : 0;
    }

    /// <summary>Die nächste Scheibe auf dem Weg eines Geschosses, höchstens <paramref name="within"/> Blöcke weit.</summary>
    private DiscHit? DiscInWay(Vec3d from, Vec3d dir, double within)
    {
        double gone = 0;
        while (gone <= within)
        {
            var at = from + dir * gone;
            if (VoxelRaycast.Cast(_world, at, dir, within - gone, GameIds.IsTarget) is not { } cell) return null;
            if (TargetState.Hit(cell.Block, GameIds.Facing(_world.GetBlock(cell.Block)), from, dir, within) is { } hit) return new DiscHit(cell.Block, hit.Far, hit.X, hit.Y, hit.Front);
            gone += cell.Distance + 1e-4; // an der Scheibe vorbei: durch den Rest des Blocks weiter
            while (gone <= within && (from + dir * gone).ToBlockPos() == cell.Block) gone += 0.05;
        }
        return null;
    }

    /// <summary>Ein Geschoss trifft die Scheibe.</summary>
    private void HitDisc(ServerEntity e, DiscHit hit, Vec3d dir, double pitch)
    {
        var shot = e.Shot!;
        var at = e.Body.Position + dir * hit.Distance;
        _players.TryGetValue(shot.Shooter, out var shooter);
        bool sling = shot.Info == Content.Thrown.ThrownItems.SlingShot, harmless = !sling && Content.Thrown.ThrownItems.IsThrowable(e.Item.Id);
        if (ContainerAt(hit.Pos) is not { Kind: GameIds.TargetKind } c || harmless || shot.Foe) { HitBlock(e, hit.Pos, at, dir, pitch); return; }
        var state = TargetState.Unpack(c.Game);
        if (shooter is not null) WriteScore(hit.Pos, shooter.Name, true, (byte)hit.Ring);
        if (sling || !hit.Front)
        {
            if (hit.Ring > 0) AddHole(state, hit);
            if (sling) HitBlock(e, hit.Pos, at, dir, pitch); // der Stein prallt ab
            else
            {
                _entities.Remove(e);
                EmitSound(Sound.ArrowThud, at);
                SpawnDroppedItem(at - dir * 0.3, e.Item, Vec3d.Zero, 0.5);
            }
            if (hit.Ring > 0) StoreGame(c, state.Pack());
            return;
        }
        _entities.Remove(e);
        bool straw = GameIds.IsStraw(_world.GetBlock(hit.Pos));
        EmitSound(Sound.ArrowThud, at, 1, straw ? 0.85f : 1.1f);
        if (shot.Info.Line > 0 && shooter is { Dead: false }) { ReturnHarpoon(at, e.Yaw, e.Item, shot); return; }
        // Stroh gibt nach; in Holz bricht ein Schaft halb so oft wie an Stein, und ein Speer nutzt sich ab
        var back = e.Item;
        if (!straw)
        {
            if (!NoShotBreakForTest && _rng.NextDouble() < shot.Info.BreakOnBlock / 2) return;
            if (WearShot(e.Item, shooter) is not { } worn) return;
            back = worn;
        }
        int free = Array.FindIndex(c.Slots, x => x.IsEmpty);
        if (free < 0)
        {
            SpawnDroppedItem(at - dir * 0.3, c.Slots[0], Vec3d.Zero, 0.5); // der älteste fällt heraus
            TakeStuck(c, state, 0);
            free = c.Slots.Length - 1;
        }
        c.Slots[free] = back.WithCount(1);
        while (state.Stuck.Count < free) state.Stuck.Add(new TargetMark(0, 0, (float)e.Yaw, 0, c.Slots[state.Stuck.Count].Id)); // ein Stand ohne Treffer, etwa aus einem Bauplan
        state.Stuck.Add(new TargetMark((float)hit.X, (float)hit.Y, (float)e.Yaw, (float)pitch, back.Id));
        StoreGame(c, state.Pack());
    }

    private static void AddHole(TargetState state, DiscHit hit)
    {
        if (state.Holes.Count >= TargetState.MaxHoles) state.Holes.RemoveAt(0);
        state.Holes.Add(new TargetMark((float)hit.X, (float)hit.Y, 0, 0, 0));
    }

    /// <summary>Kugeln eines Takts: Jede macht ein Loch, angeschrieben wird je Schütze und Scheibe der beste Ring, denn Schrot ist ein Schuss.</summary>
    private void BulletsInDiscs(List<(int Shooter, DiscHit Hit)> hits)
    {
        foreach (var group in hits.GroupBy(h => h.Hit.Pos))
        {
            if (ContainerAt(group.Key) is not { Kind: GameIds.TargetKind } c) continue;
            var state = TargetState.Unpack(c.Game);
            foreach (var (_, hit) in group) if (hit.Ring > 0) AddHole(state, hit);
            foreach (var by in group.GroupBy(h => h.Shooter))
                if (_players.TryGetValue(by.Key, out var shooter)) WriteScore(group.Key, shooter.Name, true, (byte)by.Max(h => h.Hit.Ring));
            StoreGame(c, state.Pack());
        }
    }

    private static void TakeStuck(BlockContainer c, TargetState state, int at)
    {
        for (int i = at; i < c.Slots.Length; i++) c.Slots[i] = i + 1 < c.Slots.Length ? c.Slots[i + 1] : ItemStack.Empty;
        if (at < state.Stuck.Count) state.Stuck.RemoveAt(at);
    }

    /// <summary>Zieht den letzten Pfeil heraus, mit Umschalt alle; steckt nichts mehr, werden die Löcher zugemacht.</summary>
    private bool UseTarget(PlayerSession s, BlockPos pos, bool sneak)
    {
        if (ContainerAt(pos) is not { Kind: GameIds.TargetKind } c) return true;
        var state = TargetState.Unpack(c.Game);
        int last = Array.FindLastIndex(c.Slots, x => !x.IsEmpty);
        if (last < 0)
        {
            if (state.Holes.Count == 0) return true;
            EmitSound(Sound.ItemWood, pos.Center, 0.7f);
            StoreGame(c, null);
            return true;
        }
        EmitPut(c.Slots[last].Id, pos.Center, taken: true);
        for (int i = last; i >= (sneak ? 0 : last); i--)
        {
            var arrow = c.Slots[i];
            TakeStuck(c, state, i);
            GiveOrDrop(s, arrow, pos.Center, send: false);
        }
        SendInventory(s);
        StoreGame(c, state.Stuck.Count + state.Holes.Count == 0 ? null : state.Pack());
        return true;
    }
}
