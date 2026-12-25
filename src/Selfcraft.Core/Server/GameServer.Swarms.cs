using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Schwärme (<see cref="Swarms"/>): Ein Teil des Volks zieht aus und bezieht einen leeren Stock oder Korb oder hängt eine Weile als Traube unter Laub. Die
/// Traube ist ein Behälter ohne Inhalt: <see cref="BlockContainer.Progress"/> sind ihre Bienen, <see cref="BlockContainer.Timer"/> der Spieltag, an dem sie
/// weiterzieht.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Die Hälfte des Volks zieht zur Zeit <paramref name="time"/> aus, die auch vergangen sein kann: Dann ist der Schwarm vielleicht schon fort.</summary>
    private void SwarmOut(BlockContainer c, double time)
    {
        double bees = c.Progress * Swarms.Share;
        c.Progress -= bees;
        c.ChargeTemperature = 0;
        if (SwarmHome(c.Pos) is { } home)
        {
            MoveSwarmIn(home, bees, time);
            return;
        }
        double until = time + Swarms.HangDays;
        if (until <= _calendar.TotalDays || Swarms.Branch((x, y, z) => _world.GetBlock(x, y, z), c.Pos) is not { } branch) return;
        if (_containers.Values.Count(o => o.Kind == ContainerKind.Swarm && (o.Pos.Center - branch.Center).Length <= Swarms.LimitRadius) >= Swarms.Limit) return;
        _world.SetByPlayer(branch, BlockIds.BeeSwarm);
        BroadcastBlock(branch, BlockIds.BeeSwarm);
        if (ContainerAt(branch) is { } swarm) (swarm.Progress, swarm.Timer) = (bees, until);
    }

    /// <summary>Der nächste leere Stock (mit Rähmchen) oder Korb in Reichweite.</summary>
    private BlockContainer? SwarmHome(BlockPos from) => _containers.Values
        .Where(c => c.Kind is ContainerKind.Skep or ContainerKind.LogHive or ContainerKind.MagazineHive or ContainerKind.AutoHive && System.Math.Abs(c.Pos.X - from.X) <= Swarms.HomeH
            && System.Math.Abs(c.Pos.Z - from.Z) <= Swarms.HomeH && System.Math.Abs(c.Pos.Y - from.Y) <= Swarms.HomeV && _world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z)
            && Swarms.IsEmptyHome(_world.GetBlock(c.Pos)) && (c.Kind != ContainerKind.MagazineHive || !c.IsEmpty))
        .MinBy(c => (c.Pos.Center - from.Center).Length);

    private void MoveSwarmIn(BlockContainer home, double bees, double time)
    {
        home.Timer = System.Math.Max(home.Timer, time); // für die Zeit davor gab es dieses Volk nicht
        if (home.Kind == ContainerKind.Skep)
        {
            home.Progress = 0;
            SetContainerBlock(home, BlockIds.SkepBees);
        }
        else Inhabit(home, bees);
    }

    private void TickSwarm(BlockContainer c)
    {
        double now = _calendar.TotalDays;
        if (now >= c.Timer || !Trees.IsLeaves(_world.GetBlock(c.Pos.Offset(0, 1, 0)))) RemoveSwarm(c);
        else if (now >= c.Timer - Swarms.HangDays + Swarms.SettleDays && SwarmHome(c.Pos) is { } home)
        {
            RemoveSwarm(c);
            MoveSwarmIn(home, c.Progress, now);
        }
    }

    private void RemoveSwarm(BlockContainer c)
    {
        _containers.Remove(c.Pos);
        RemoveBlock(c.Pos);
    }

    /// <summary>Mit einem leeren Korb in der Hand fängt man den Schwarm; er wird zum bewohnten Korb.</summary>
    private bool UseSwarm(PlayerSession s, BlockPos pos, ushort id)
    {
        if (id != BlockIds.BeeSwarm) return false;
        if (UseSmoker(s, pos, id)) return true;
        if (s.Inventory.SelectedStack.Id != BlockIds.Skep) return Reply(s, "Dafür brauchst du einen leeren Bienenkorb.");
        if (ContainerAt(pos) is { } c) RemoveSwarm(c);
        SwapHeld(s, new ItemStack(BlockIds.SkepBees, 1));
        EmitSound(Sound.HiveFrame, pos.Center, pitch: 0.82f);
        MaybeSting(s, pos, Bees.StingChance * Apiary.SwarmSting);
        return true;
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: die hängenden Schwärme mit ihren Bienen, bis jetzt gerechnet.</summary>
    public (BlockPos Pos, double Bees)[] SwarmsForTest()
    {
        (BlockPos, double)[] result = [];
        RunOnTick(() =>
        {
            foreach (var c in _containers.Values.Where(c => c.Kind == ContainerKind.Swarm).ToList()) TickSwarm(c);
            result = [.. _containers.Values.Where(c => c.Kind == ContainerKind.Swarm).Select(c => (c.Pos, c.Progress))];
        });
        return result;
    }
}
