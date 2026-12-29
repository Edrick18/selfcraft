using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket Flora: Muscheln aufheben, Saguarofrüchte ernten, Papyrus schneiden, wilde Ranken halten und alles, was nachwächst.</summary>
public sealed partial class GameServer
{
    /// <summary>Spielstunden, bis ein abgeernteter Saguaro wieder blüht, bis die Blüte Früchte trägt und bis Papyrus nachwächst (Vintage Story: 132).</summary>
    public const double SaguaroBloomHours = 120, SaguaroRipeHours = 96, PapyrusHours = 132;

    /// <summary>Kälter wächst nichts nach (Vintage Story, Papyrus: 6 °C).</summary>
    public const double FloraGrowTemperature = 6;

    internal bool UseFlora(int player, BlockPos pos, ushort block)
    {
        if (!(FloraIds.IsShell(block) || block == FloraIds.SaguaroRipe) || PlayerById(player) is not { } s) return false;
        if (s.Dead || !InReach(s, pos)) return true;
        if (FloraIds.IsShell(block))
        {
            PickUpLoose(s, pos, block);
            return true;
        }
        SetPlant(pos, FloraIds.SaguaroTop);
        StartBlockTimer(pos, FloraIds.SaguaroTop, SaguaroBloomHours);
        EmitSound(Sound.Pluck, pos.Center);
        int count = BlockDrops.Amount(_rng, FloraDrops.SaguaroFruits, 1);
        if (count > 0) GiveOrDrop(s, OrchardItems.SaguaroFruit, count, pos.Center);
        return true;
    }

    private static double FloraHours(ushort block) =>
        block == FloraIds.SaguaroTop ? SaguaroBloomHours : block == FloraIds.SaguaroBloom ? SaguaroRipeHours : block == BlockIds.TuleCut ? TuleHours : PapyrusHours;

    /// <summary>Zufallstakt: was nachwächst, bekommt seinen Zeitgeber (auch aus der Weltentstehung), eine Ranke ohne Halt fällt.</summary>
    private void FloraTick(BlockPos pos, ushort id)
    {
        if (FloraIds.IsWildVine(id))
        {
            if (!VineHolds(pos, id)) DropVine(pos, id);
        }
        else if (!_blockTimers.TryGetValue(pos, out var t) || t.Block != id) StartBlockTimer(pos, id, FloraHours(id));
    }

    private void FloraTimerDone(BlockPos pos, ushort block, double temp)
    {
        if (temp < (block == BlockIds.TuleCut ? TuleTemperature : FloraGrowTemperature))
        {
            StartBlockTimer(pos, block, 12);
            return;
        }
        ushort next = block switch
        {
            FloraIds.SaguaroTop => FloraIds.SaguaroBloom,
            FloraIds.SaguaroBloom => FloraIds.SaguaroRipe,
            FloraIds.PapyrusCut => FloraIds.Papyrus,
            FloraIds.PapyrusCutInWater => FloraIds.PapyrusInWater,
            BlockIds.TuleCut => BlockIds.Tule,
            _ => block,
        };
        SetPlant(pos, next);
        if (FloraIds.Grows(next)) StartBlockTimer(pos, next, FloraHours(next));
    }

    /// <summary>Beim ersten Schnitt bleiben die Stoppeln stehen, wie beim Rohrkolben; beim zweiten kommt die Pflanze mit der Wurzel heraus.</summary>
    private bool CutPapyrus(BlockPos pos, ushort block)
    {
        if (block is not (FloraIds.Papyrus or FloraIds.PapyrusInWater)) return false;
        ushort cut = block == FloraIds.Papyrus ? FloraIds.PapyrusCut : FloraIds.PapyrusCutInWater;
        SetPlant(pos, cut);
        StartBlockTimer(pos, cut, PapyrusHours);
        return true;
    }

    // ---------------- Wilde Ranken ----------------

    /// <summary>Hält eine Ranke: eine volle Fläche, Laub oder ein Stamm auf ihrer Seite, oder dieselbe Ranke darüber.</summary>
    private bool VineHolds(BlockPos pos, ushort id)
    {
        var (dx, dz) = Facings.Dir(id - FloraIds.WildVine);
        ushort wall = _world.GetBlock(pos.Offset(dx, 0, dz));
        return BlockRegistry.IsOpaque(wall) || Trees.IsLeaves(wall) || Trees.IsAnyLog(wall) || _world.GetBlock(pos.Offset(0, 1, 0)) == id;
    }

    /// <summary>Eine gesetzte Ranke hängt an der angeklickten Fläche, sonst an der ersten Seite, die sie hält.</summary>
    private ushort? VinePlaceFor(BlockPos pos, int look, int face, out string refusal)
    {
        refusal = "";
        int first = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => look };
        for (int k = 0; k < 4; k++)
        {
            ushort id = (ushort)(FloraIds.WildVine + ((first + k) & 3));
            if (VineHolds(pos, id)) return id;
        }
        refusal = "Ranken brauchen eine Wand, Laub oder eine Ranke darüber";
        return null;
    }

    private void DropVine(BlockPos pos, ushort id)
    {
        _world.SetByPlayer(pos, BlockIds.Air);
        BroadcastBlock(pos, BlockIds.Air);
        foreach (var drop in BlockDrops.Roll(id, null, _rng)) DropFromBlock(pos, drop);
        for (var below = pos.Offset(0, -1, 0); _world.GetBlock(below) is var next && FloraIds.IsWildVine(next) && !VineHolds(below, next); below = below.Offset(0, -1, 0))
        {
            _world.SetByPlayer(below, BlockIds.Air);
            BroadcastBlock(below, BlockIds.Air);
            foreach (var drop in BlockDrops.Roll(next, null, _rng)) DropFromBlock(below, drop);
        }
    }

    /// <summary>Nach dem Abbauen eines Blocks: Ranken, die an ihm oder unter ihm hingen, fallen.</summary>
    private void DropFloraAround(BlockPos pos)
    {
        ReadOnlySpan<(int X, int Y, int Z)> around = [(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, -1, 0)];
        foreach (var (dx, dy, dz) in around)
        {
            var at = pos.Offset(dx, dy, dz);
            if (_world.GetBlock(at) is var id && FloraIds.IsWildVine(id) && !VineHolds(at, id)) DropVine(at, id);
        }
    }
}
