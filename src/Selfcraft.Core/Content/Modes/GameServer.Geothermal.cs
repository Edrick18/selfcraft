using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Lava und heiße Quellen (Paket Modes), wie in Vintage Story: Lava fließt zäh und höchstens sieben Blöcke weit, Wasser macht aus ihrer Quelle
// Obsidian und aus der fließenden Basalt, und wer hineinsteigt, verbrennt. Kochendes Quellwasser verbrüht. Neue Lavaquellen entstehen nie.
public sealed partial class GameServer
{
    /// <summary>Ein Schritt der Lava je Sekunde (Wasser rechnet viermal so oft).</summary>
    private const int LavaTickInterval = TicksPerSecond;

    private const int MaxLavaUpdatesPerStep = 1024;

    /// <summary>Schaden je halbe Sekunde in Lava und je Sekunde im kochenden Wasser.</summary>
    private const float LavaDamage = 3, HotSpringDamage = 1;

    private HashSet<BlockPos> _lavaQueue = new();

    /// <summary>Nach jeder Blockänderung: die Stelle und ihre Nachbarn vormerken, falls Lava im Spiel ist.</summary>
    private void ScheduleLava(BlockPos pos)
    {
        bool any = ModeBlocks.IsLava(_world.GetBlock(pos));
        for (int i = 0; i < 6 && !any; i++) any = ModeBlocks.IsLava(_world.GetBlock(Neighbor(pos, i)));
        if (!any) return;
        _lavaQueue.Add(pos);
        for (int i = 0; i < 6; i++) _lavaQueue.Add(Neighbor(pos, i));
    }

    private void TickLava()
    {
        if (_tickCount % LavaTickInterval != 0 || _lavaQueue.Count == 0) return;
        var batch = _lavaQueue;
        _lavaQueue = new HashSet<BlockPos>();
        int done = 0;
        foreach (var pos in batch)
        {
            if (done++ >= MaxLavaUpdatesPerStep) { _lavaQueue.Add(pos); continue; }
            UpdateLava(pos);
        }
    }

    private void UpdateLava(BlockPos pos)
    {
        if (!WorldConstants.IsInsideHeight(pos.Y) || !_world.IsLoaded(pos.X, pos.Y, pos.Z)) return;
        ushort cur = _world.GetBlock(pos);
        int level = ModeBlocks.LavaLevel(cur);
        if (level >= 0 && TouchesWater(pos))
        {
            SetPlant(pos, level == 0 ? Content.OreIds.ObsidianRock : BlockIds.Basalt);
            EmitSound(Audio.Sound.Quench, pos.Center, 0.6f, 0.7f);
            return;
        }
        if (level >= 0)
        {
            var below = pos.Offset(0, -1, 0);
            ushort under = _world.GetBlock(below);
            if (BlockRegistry.IsStillWater(under) || BlockRegistry.IsFlowingWater(under))
            {
                SetPlant(below, BlockRegistry.IsStillWater(under) ? Content.OreIds.ObsidianRock : BlockIds.Basalt);
                EmitSound(Audio.Sound.Quench, below.Center, 0.6f, 0.7f);
            }
        }
        if (level == 0 || level < 0 && !BlockRegistry.IsFreeOnLand(cur)) return; // Quellen bleiben, Festes auch

        int want = WantedLavaLevel(pos);
        if (want < 0)
        {
            if (level > 0) SetPlant(pos, BlockIds.Air);
            return;
        }
        ushort id = ModeBlocks.LavaOfLevel(want);
        if (id != cur) SetPlant(pos, id);
    }

    private bool TouchesWater(BlockPos pos)
    {
        for (int i = 0; i < 6; i++)
            if (i != 5 && BlockRegistry.IsLiquid(_world.GetBlock(Neighbor(pos, i)))) return true; // von unten kocht es nur
        return false;
    }

    /// <summary>Welche Lava hier sein sollte: 1–7 fließend, −1 keine. Unter Lava fällt sie, auf festem Grund breitet sie sich aus.</summary>
    private int WantedLavaLevel(BlockPos pos)
    {
        if (ModeBlocks.IsLava(_world.GetBlock(pos.Offset(0, 1, 0)))) return 1;
        int best = int.MaxValue;
        foreach (var (dx, _, dz) in Sides)
        {
            var n = pos.Offset(dx, 0, dz);
            int level = ModeBlocks.LavaLevel(_world.GetBlock(n));
            if (level < 0) continue;
            ushort under = _world.GetBlock(n.Offset(0, -1, 0));
            // Über Luft fällt sie erst, ehe sie sich ausbreitet; eine Quelle breitet sich immer aus
            if (level > 0 && (BlockRegistry.IsFreeOnLand(under) || ModeBlocks.IsLava(under))) continue;
            best = System.Math.Min(best, level + 1);
        }
        return best <= ModeBlocks.LavaLevels ? best : -1;
    }

    /// <summary>Zweimal je Sekunde: Wer in Lava steht, verbrennt, im kochenden Wasser verbrüht er sich; lose Dinge vergehen in der Lava.</summary>
    private void BurnInLava()
    {
        if (_tickCount % (TicksPerSecond / 2) != 0) return;
        bool boil = _tickCount % TicksPerSecond == 0;
        foreach (var s in _players.Values.ToList())
        {
            if (s.Dead || s.Carried || Untouchable(s) || !_world.IsLoaded(s.Position.ToBlockPos().X, s.Position.ToBlockPos().Y, s.Position.ToBlockPos().Z)) continue;
            if (PlayerBody.TouchesLava(_world, s.Position)) HurtPlayer(s, LavaDamage, DamageCause.Lava);
            else if (boil && InHotWater(s.Position)) HurtPlayer(s, HotSpringDamage, DamageCause.HotSpring);
        }
        foreach (var e in _entities.All.ToList())
        {
            if (e.Removed) continue;
            var at = e.Body.Position;
            if (e.Kind == Entities.EntityKind.Item)
            {
                if (PlayerBody.TouchesLava(_world, at)) _entities.Remove(e);
                continue;
            }
            if (e.Def is not { } def || e.Brain is not { } b) continue;
            float hurt = PlayerBody.TouchesLava(_world, at) ? LavaDamage : boil && InHotWater(at) ? HotSpringDamage : 0;
            if (hurt == 0) continue;
            if (b.Sleep > 0 || b.Doze > 0) WakeCreature(e, b);
            e.Health -= hurt;
            TellHurt(e);
            b.FleeTime = 4;
            b.FleeFrom = at;
            if (e.Health <= 0) CreatureDies(e, def);
        }
    }

    private bool InHotWater(Vec3d feet)
    {
        var at = (feet + new Vec3d(0, 0.1, 0)).ToBlockPos();
        return ModeBlocks.IsHotWater(_world.GetBlock(at)) || ModeBlocks.IsHotWater(_world.GetBlock(at.Offset(0, 1, 0)));
    }
}
