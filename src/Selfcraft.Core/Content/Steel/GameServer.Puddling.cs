using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Puddelofen (Regeln: <see cref="Puddling"/>). Der Behälter liegt im Herd: <c>Setting</c> die Barren in der Hitze, <c>Phase</c> der Schritt, <c>Progress</c> wie weit
/// er ist, <c>Timer</c> wie lange der Haken schon ruht, <c>Progress2</c> wie lange das Eisen verbrannte.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Höhe des Schornsteins auf dem Fuchs, 0, wenn er nicht zieht.</summary>
    private int SteelChimney(BlockPos flue) => Flues.MouthAbove(_world, flue.Offset(0, 1, 0)) is { } mouth ? mouth.Y - flue.Y - 1 : 0;

    private (PuddleFault Fault, int Chimney) PuddlingState((BlockPos? Hearth, BlockPos? Firebox, BlockPos? Flue) parts)
    {
        if (parts.Firebox is null) return (PuddleFault.Firebox, 0);
        if (parts.Flue is not { } flue) return (PuddleFault.Flue, 0);
        int chimney = SteelChimney(flue);
        return (chimney < Puddling.ChimneyLeast ? PuddleFault.Chimney : PuddleFault.None, chimney);
    }

    private bool UsePuddling(PlayerSession s, BlockPos pos, ushort block)
    {
        var parts = Puddling.Parts(_world.GetBlock, pos);
        if (parts.Hearth is not { } hearth || ContainerAt(hearth) is not { } c) return Reply(s, "Daneben fehlt der Herd des Puddelofens.");
        ref var held = ref Gripped(s);
        if (held.IsEmpty)
        {
            if (TakeSteel(s, c, Puddling.BloomSlot) || TakeSteel(s, c, Puddling.SlagSlot) || TakeSteel(s, c, Puddling.PigSlot)) return true;
            var (fault, _) = PuddlingState(parts);
            return fault == PuddleFault.None || Reply(s, $"Am Puddelofen fehlt etwas: {Puddling.FaultText(fault)}.");
        }
        for (int slot = 0; slot < c.Slots.Length; slot++)
            if (Puddling.Fits(slot, held.Id)) return PutSteel(s, c, slot, SteelLimit(c.Kind, slot, held.Id)) || Reply(s, c.Slots[slot].Id == held.Id ? "Mehr passt nicht hinein." : "Darin liegt schon anderer Brennstoff.");
        return true;
    }

    private bool IgnitePuddling(PlayerSession s, BlockPos pos)
    {
        var parts = Puddling.Parts(_world.GetBlock, pos);
        if (parts.Hearth is not { } hearth || ContainerAt(hearth) is not { } c) return Reply(s, "Daneben fehlt der Herd des Puddelofens.");
        var (fault, _) = PuddlingState(parts);
        if (fault != PuddleFault.None) return Reply(s, $"Am Puddelofen fehlt etwas: {Puddling.FaultText(fault)}.");
        if (c.Lit) return true;
        if (c.Slots[Puddling.FuelSlot].IsEmpty) return Reply(s, "Erst Brennstoff in die Feuerung geben.");
        c.Lit = true;
        c.BurnLeft = 0;
        StokePuddling(c);
        LightPuddling(parts, true);
        _active.Add(hearth);
        ShowSteel(c);
        return true;
    }

    /// <summary>Legt das nächste Stück nach; falsch, wenn keines da ist.</summary>
    private static bool StokePuddling(BlockContainer c)
    {
        while (c.BurnLeft <= 0)
        {
            var fuel = c.Slots[Puddling.FuelSlot];
            if (fuel.IsEmpty) return false;
            c.Slots[Puddling.FuelSlot] = fuel.Count > 1 ? fuel.WithCount(fuel.Count - 1) : ItemStack.Empty;
            c.BurnTotal = FireRules.FuelSeconds(fuel.Id) / Puddling.FuelRate;
            c.BurnLeft += c.BurnTotal;
            c.BurningFuel = fuel.Id;
        }
        return true;
    }

    private void LightPuddling((BlockPos? Hearth, BlockPos? Firebox, BlockPos? Flue) parts, bool lit)
    {
        foreach (var p in (BlockPos?[])[parts.Hearth, parts.Firebox, parts.Flue])
            if (p is { } at && _world.GetBlock(at) is var id && SteelIds.IsFurnace(id)) SetSteel(at, SteelIds.Lit(id, lit));
    }

    private void TickPuddling(BlockContainer c, double dt)
    {
        var parts = Puddling.Parts(_world.GetBlock, c.Pos);
        var (fault, chimney) = PuddlingState(parts);
        if (c.Lit)
        {
            c.BurnLeft -= dt;
            if (fault != PuddleFault.None || !StokePuddling(c))
            {
                c.Lit = false;
                c.BurnLeft = c.BurnTotal = 0;
            }
        }
        if (SteelIds.IsHot(_world.GetBlock(c.Pos)) != c.Lit || parts.Firebox is { } box && SteelIds.IsHot(_world.GetBlock(box)) != c.Lit
            || parts.Flue is { } flue && SteelIds.IsHot(_world.GetBlock(flue)) != c.Lit) LightPuddling(parts, c.Lit);
        double target = c.Lit ? Puddling.Target(c.BurningFuel, chimney) : Heat.Ambient;
        c.Temperature = Heat.Approach(c.Temperature, target, dt, target > c.Temperature ? Puddling.HeatTau : Puddling.CoolTau);

        ref var blooms = ref c.Slots[Puddling.BloomSlot];
        if (!blooms.IsEmpty && c.Temperature > Heat.Of(blooms)) blooms = Heat.With(blooms, c.Temperature); // im Ofen bleiben sie heiß
        if (c.Temperature < Puddling.WorkTemperature) return;
        switch ((PuddleStep)c.Phase)
        {
            case PuddleStep.Empty:
                var pig = c.Slots[Puddling.PigSlot];
                if (pig.IsEmpty) return;
                c.Setting = System.Math.Min(pig.Count, Puddling.Charge);
                c.Slots[Puddling.PigSlot] = pig.Count > c.Setting ? pig.WithCount(pig.Count - c.Setting) : ItemStack.Empty;
                (c.Phase, c.Progress, c.Progress2, c.Timer) = ((int)PuddleStep.Melting, 0, 0, 0);
                break;
            case PuddleStep.Melting:
                if ((c.Progress += dt / Puddling.MeltSeconds) < 1) return;
                (c.Phase, c.Progress) = ((int)PuddleStep.Boiling, 0);
                EmitSound(Sound.PuddleBoil, c.Pos.Center);
                break;
            case PuddleStep.Boiling:
                if (HandTurned(c.Pos))
                {
                    c.Timer = 0;
                    c.Progress += dt / Puddling.StirTime(c.Setting);
                    if (c.Progress >= 1) (c.Phase, c.Progress) = ((int)PuddleStep.Done, 1);
                }
                else
                {
                    double before = c.Timer;
                    c.Timer += dt;
                    c.Progress2 = System.Math.Min(Puddling.BurnSeconds, c.Progress2 + System.Math.Max(0, c.Timer - System.Math.Max(before, Puddling.RestSeconds)));
                }
                break;
        }
        if ((PuddleStep)c.Phase == PuddleStep.Done) FinishPuddling(c);
    }

    /// <summary>Luppen und Schlacke in ihre Felder, sobald beides Platz hat; vorher bleibt die Hitze im Herd.</summary>
    private void FinishPuddling(BlockContainer c)
    {
        double waste = Puddling.Waste(c.Progress2);
        int made = Puddling.Blooms(c.Setting, waste), slag = Puddling.Slag(c.Setting, waste);
        var blooms = c.Slots[Puddling.BloomSlot];
        if (blooms.Count + made > ItemRegistry.MaxStack(ItemIds.Bloom) || !Fits(c.Slots[Puddling.SlagSlot], ItemIds.Slag, slag)) return;
        c.Slots[Puddling.BloomSlot] = Heat.With(new ItemStack(ItemIds.Bloom, blooms.Count + made), c.Temperature);
        PutOutput(c, Puddling.SlagSlot, ItemIds.Slag, slag);
        (c.Setting, c.Phase, c.Progress, c.Progress2, c.Timer) = (0, 0, 0, 0, 0);
        EmitSound(Sound.ItemMetal, c.Pos.Center);
    }

    private ItemStack[] PuddlingDisplay(BlockContainer c)
    {
        var (fault, _) = PuddlingState(Puddling.Parts(_world.GetBlock, c.Pos));
        bool boiling = (PuddleStep)c.Phase == PuddleStep.Boiling;
        return Puddling.Marker(new PuddleView(fault, (PuddleStep)c.Phase, c.Lit, boiling && HandTurned(c.Pos), c.Temperature, c.Setting, c.Progress, Puddling.Waste(c.Progress2),
            c.Slots[Puddling.FuelSlot], c.Slots[Puddling.PigSlot], c.Slots[Puddling.BloomSlot], c.Slots[Puddling.SlagSlot]));
    }
}
