using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Konverter und Kokille (Regeln: <see cref="Converting"/>). Konverter: <c>Setting</c> flüssiges Roheisen, <c>Setting2</c> flüssiger Stahl, <c>Phase</c> 1 aufgerichtet,
/// <c>Progress</c> wie weit er geblasen ist, <c>Progress2</c> der Bruchteil des nächsten Barrens beim Einschmelzen und Gießen, <c>BurnLeft</c> so viele Barren schmilzt
/// der angebrannte Koks noch. Kokille: <c>Setting</c> flüssiger Stahl, im Feld die erstarrten Barren.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Birnen, die gerade gießen (nur für die Anzeige).</summary>
    private readonly HashSet<BlockPos> _pouringSteel = new();

    // ---------------- Wind ----------------

    /// <summary>Die unteren Hälften der beiden Lagerböcke.</summary>
    private static IEnumerable<BlockPos> StandsOf(BlockPos vessel, int facing)
    {
        var (dx, dz) = Converting.Axis(facing);
        yield return vessel.Offset(dx, 0, dz);
        yield return vessel.Offset(-dx, 0, -dz);
    }

    /// <summary>Wind in der Birne (0 bis 1): vom stärksten Gebläse, das in einen ihrer Böcke bläst, oder aus der Dampfleitung.</summary>
    private double WindAt(BlockPos vessel)
    {
        double wind = 0;
        foreach (var stand in StandsOf(vessel, Facings.Of(_world.GetBlock(vessel))))
        {
            if (_steamed.Contains(stand)) return 1;
            if (BlowerAt(stand) is { } blower) wind = System.Math.Max(wind, System.Math.Min(1, RatioAt(blower)));
        }
        return wind;
    }

    /// <summary>Die Birne, deren Bock dieses Gebläse anbläst.</summary>
    private BlockPos? ConverterOfBlower(BlockPos blower)
    {
        foreach (var (x, z) in HatchSides)
            if (blower.Offset(x, 0, z) is var stand && SteelIds.IsStand(_world.GetBlock(stand)) && !SteelIds.IsTop(_world.GetBlock(stand)) && BlowerAt(stand) == blower)
                return Converting.VesselOf(_world.GetBlock, stand);
        return null;
    }

    /// <summary>Braucht die Birne gerade Wind?</summary>
    private bool WantsWind(BlockPos vessel) => _containers.TryGetValue(vessel, out var c) && c.Kind == SteelIds.ConverterKind && (c.Phase == 1 ? c.Setting > 0 && c.Temperature >= Converting.PigFreezes : Melts(c));

    /// <summary>Dampf für den Lagerbock <paramref name="stand"/> (0: gerade keinen).</summary>
    private double StandSteam(BlockPos stand) => Converting.VesselOf(_world.GetBlock, stand) is { } vessel && WantsWind(vessel) ? Converting.WindSteam : 0;

    /// <summary>Liegt sie, ist heiß genug und hat festes Roheisen mit Koks?</summary>
    private static bool Melts(BlockContainer c) => c.Phase == 0 && c.Setting2 == 0 && c.Setting < Converting.Capacity && c.Temperature >= Converting.Relights
        && !c.Slots[Converting.PigSlot].IsEmpty && (c.BurnLeft > 0 || !c.Slots[Converting.CokeSlot].IsEmpty);

    // ---------------- Takt ----------------

    private void TickConverter(BlockContainer c, double dt)
    {
        double wind = WindAt(c.Pos);
        bool blows = false, melts = false;
        _pouringSteel.Remove(c.Pos);
        if (c.Phase == 1)
        {
            if (blows = c.Setting > 0 && wind > 0 && c.Temperature >= Converting.PigFreezes)
            {
                c.Progress = System.Math.Min(2, c.Progress + dt * wind / Converting.BlowSeconds(c.Setting));
                c.Temperature = Heat.Approach(c.Temperature, Converting.SteelTemperature, dt * wind, 25);
            }
        }
        else if (melts = Melts(c) && wind > 0)
        {
            c.Temperature = Heat.Approach(c.Temperature, Converting.PigTemperature, dt * wind, 10);
            if (c.Temperature >= Converting.PigFreezes + 50) MeltPig(c, dt * wind / Converting.MeltSeconds);
        }
        else if (c.Setting2 > 0) PourSteel(c, dt);
        if (!blows && !melts) c.Temperature = Heat.Approach(c.Temperature, Heat.Ambient, dt, Converting.CoolTau);
        if (c.Setting > 0 && c.Temperature < Converting.PigFreezes) FreezePig(c);
        LightConverter(c.Pos, blows || melts);
    }

    private void LightConverter(BlockPos foot, bool on)
    {
        foreach (var p in (BlockPos[])[foot, foot.Offset(0, 1, 0)])
            if (_world.GetBlock(p) is var id && SteelIds.IsVessel(id)) SetSteel(p, SteelIds.Lit(id, on));
    }

    private static void MeltPig(BlockContainer c, double pieces)
    {
        c.Progress2 += pieces;
        while (c.Progress2 >= 1 && c.Setting < Converting.Capacity && !c.Slots[Converting.PigSlot].IsEmpty)
        {
            if (c.BurnLeft <= 0)
            {
                var coke = c.Slots[Converting.CokeSlot];
                if (coke.IsEmpty) break;
                c.Slots[Converting.CokeSlot] = coke.Count > 1 ? coke.WithCount(coke.Count - 1) : ItemStack.Empty;
                c.BurnLeft = Converting.PigsPerCoke;
            }
            var pig = c.Slots[Converting.PigSlot];
            c.Slots[Converting.PigSlot] = pig.Count > 1 ? pig.WithCount(pig.Count - 1) : ItemStack.Empty;
            c.BurnLeft--;
            c.Progress2--;
            AddPig(c, 1);
        }
        c.Progress2 = System.Math.Min(c.Progress2, 1);
    }

    /// <summary>Frisches Roheisen dazu: Das Bad ist danach im Ganzen weniger weit geblasen.</summary>
    private static void AddPig(BlockContainer c, int units)
    {
        c.Progress *= (double)c.Setting / (c.Setting + units);
        c.Setting += units;
    }

    /// <summary>Erstarrtes Roheisen liegt wieder als Barren darin und lässt sich mit Koks einschmelzen.</summary>
    private static void FreezePig(BlockContainer c)
    {
        var pig = c.Slots[Converting.PigSlot];
        c.Progress = 0;
        int move = System.Math.Min(c.Setting, ItemRegistry.MaxStack(ItemIds.PigIron) - pig.Count);
        if (move <= 0) return; // was nicht ins Feld passt, klebt am Grund und schmilzt mit
        c.Slots[Converting.PigSlot] = new ItemStack(ItemIds.PigIron, pig.Count + move);
        c.Setting -= move;
    }

    private void PourSteel(BlockContainer c, double dt)
    {
        if (c.Temperature < Converting.SteelFreezes) return;
        c.Progress2 += dt * Converting.PourRate;
        var molds = Converting.Molds(_world.GetBlock, c.Pos, Facings.Of(_world.GetBlock(c.Pos)));
        while (c.Progress2 >= 1 && c.Setting2 > 0)
        {
            var mold = molds.Select(ContainerAt).FirstOrDefault(m => m is not null && m.Setting + m.Slots[0].Count < Converting.MoldCapacity);
            if (mold is null) break;
            double before = mold.Setting > 0 ? mold.Temperature : c.Temperature;
            mold.Temperature = (before * mold.Setting + c.Temperature * 1) / (mold.Setting + 1);
            mold.Setting++;
            c.Setting2--;
            c.Progress2--;
            _pouringSteel.Add(c.Pos);
            _active.Add(mold.Pos);
            ShowSteel(mold);
        }
        if (_pouringSteel.Contains(c.Pos) && _workTick % (TicksPerSecond * 2) < MechanicsInterval) EmitSound(Sound.SteelPour, c.Pos.Center);
        c.Progress2 = System.Math.Min(c.Progress2, 1);
    }

    private void TickIngotMold(BlockContainer c, double dt)
    {
        if (c.Setting > 0)
        {
            c.Temperature = Heat.Approach(c.Temperature, Heat.Ambient, dt * CoolingAt(c.Pos), Converting.MoldTau);
            if (c.Temperature < Converting.SteelFreezes)
            {
                var solid = c.Slots[0];
                double heat = (Heat.Of(solid) * solid.Count + c.Temperature * c.Setting) / (solid.Count + c.Setting);
                c.Slots[0] = Heat.With(new ItemStack(Metals.Ingot(Metal.Steel), solid.Count + c.Setting), heat);
                (c.Setting, c.Temperature) = (0, Heat.Ambient);
                EmitSound(Sound.HissShort, c.Pos.Center);
            }
        }
        SetSteel(c.Pos, SteelIds.Lit(_world.GetBlock(c.Pos), c.Setting > 0 || Heat.Of(c.Slots[0]) >= Converting.Relights));
    }

    // ---------------- Rechtsklick ----------------

    private bool UseConverter(PlayerSession s, BlockPos pos, ushort block)
    {
        if (Converting.VesselOf(_world.GetBlock, pos) is not { } foot || ContainerAt(foot) is not { } c) return Reply(s, "Zwischen den Lagerböcken fehlt der Konverter.");
        _active.Add(foot);
        ref var held = ref Gripped(s);
        if (held.Id == SteelIds.FullLadle) return PourLadle(s, c);
        if (held.IsEmpty)
        {
            if (!SteelIds.IsStand(block) && c.Phase == 0)
            {
                if (c.Setting2 > 0 && c.Temperature < Converting.SteelFreezes && c.Setting2 is var skull) // im Gefäß erstarrt: herausbrechen
                {
                    c.Setting2 = 0;
                    GiveOrDrop(s, new ItemStack(Metals.Ingot(Metal.Steel), skull), c.Pos.Center + new Vec3d(0, 0.7, 0));
                    EmitSound(Sound.ItemMetal, c.Pos.Center);
                    ShowSteel(c);
                    return Reply(s, $"Der Stahl ist im Konverter erstarrt: {skull} Barren herausgebrochen.");
                }
                if (TakeSteel(s, c, Converting.SlagSlot)) return true;
            }
            return TiltConverter(s, c);
        }
        for (int slot = 0; slot < c.Slots.Length; slot++)
        {
            if (!Converting.Fits(slot, held.Id)) continue;
            if (c.Phase == 1) return Reply(s, "Erst den Konverter umlegen.");
            int room = slot == Converting.PigSlot ? Converting.Capacity - c.Setting : ItemRegistry.MaxStack(held.Id);
            return PutSteel(s, c, slot, room) || Reply(s, "Mehr passt nicht hinein.");
        }
        return true;
    }

    /// <summary>Aufrichten oder umlegen. Beim Umlegen entscheidet sich, was aus dem Roheisen geworden ist.</summary>
    private bool TiltConverter(PlayerSession s, BlockContainer c)
    {
        int facing = Facings.Of(_world.GetBlock(c.Pos));
        var (dx, dz) = SteelIds.Front(facing);
        if (BlockRegistry.IsOpaque(_world.GetBlock(c.Pos.Offset(dx, 1, dz))) || BlockRegistry.IsOpaque(_world.GetBlock(c.Pos.Offset(-dx, 0, -dz))) || BlockRegistry.IsOpaque(_world.GetBlock(c.Pos.Offset(-dx, 1, -dz))))
            return Reply(s, "Vor oder hinter dem Konverter ist kein Platz zum Kippen.");
        if (c.Phase == 0)
        {
            if (c.Setting2 > 0) return Reply(s, "Erst muss der Stahl heraus: Stell eine leere Kokille vor die Mündung.");
            c.Phase = 1;
        }
        else
        {
            c.Phase = 0;
            c.Progress2 = 0;
            if (c.Setting > 0 && c.Progress >= Converting.Early)
            {
                var (steel, pig, slag) = Converting.Outcome(c.Setting, c.Progress);
                (c.Setting, c.Setting2, c.Progress) = (pig, steel, 0);
                int fits = System.Math.Min(slag, ItemRegistry.MaxStack(ItemIds.Slag) - c.Slots[Converting.SlagSlot].Count);
                if (fits > 0) PutOutput(c, Converting.SlagSlot, ItemIds.Slag, fits);
                if (slag > fits) DropFromBlock(c.Pos, new ItemStack(ItemIds.Slag, slag - fits));
            }
        }
        EmitSound(Sound.RollCrank, c.Pos.Center + new Vec3d(0, 0.8, 0), 1, 0.8f);
        ShowSteel(c);
        return true;
    }

    private bool PourLadle(PlayerSession s, BlockContainer c)
    {
        ref var held = ref Gripped(s);
        if (c.Phase == 1) return Reply(s, "Erst den Konverter umlegen.");
        if (c.Setting2 > 0) return Reply(s, "Erst muss der Stahl heraus.");
        int units = Ladle.Units(held), move = System.Math.Min(units, Converting.Capacity - c.Setting - c.Slots[Converting.PigSlot].Count);
        if (move <= 0) return Reply(s, "Der Konverter ist voll.");
        double heat = Ladle.Temperature(held);
        c.Temperature = c.Setting == 0 ? System.Math.Max(heat - 20, c.Temperature) : (c.Temperature * c.Setting + heat * move) / (c.Setting + move);
        AddPig(c, move);
        held = units > move ? Ladle.Full(units - move, heat) : new ItemStack(SteelIds.EmptyLadle, 1);
        SendInventory(s);
        EmitSound(Sound.SteelPour, c.Pos.Center);
        ShowSteel(c);
        return true;
    }

    /// <summary>Die leere Gießpfanne am Stichloch: Das Roheisen im Herd des Hochofens läuft flüssig hinein.</summary>
    private bool TapIntoLadle(PlayerSession s, BlockPos tap)
    {
        foreach (var (x, z) in HatchSides)
        {
            var hearth = tap.Offset(x, 0, z);
            if (ContainerRules.KindOf(_world.GetBlock(hearth)) != ContainerKind.BlastFurnace || ContainerAt(hearth) is not { } c) continue;
            var iron = c.Slots[ContainerRules.OutputSlot];
            if (iron.Id != ItemIds.PigIron) return Reply(s, "Im Hochofen ist noch kein Roheisen.");
            if (c.Temperature < Converting.PigFreezes + 50) return Reply(s, "Der Hochofen ist zu kalt: Das Roheisen ist erstarrt.");
            int units = System.Math.Min(iron.Count, Ladle.Capacity);
            c.Slots[ContainerRules.OutputSlot] = iron.Count > units ? iron.WithCount(iron.Count - units) : ItemStack.Empty;
            ref var held = ref Gripped(s);
            held = Ladle.Full(units, System.Math.Min(c.Temperature, Converting.PigTemperature + 50));
            SendInventory(s);
            UpdateViewers(c);
            EmitSound(Sound.SteelPour, tap.Center);
            return true;
        }
        return Reply(s, "Neben dem Abstich ist kein Hochofen-Herd.");
    }

    private bool IgniteConverter(PlayerSession s, BlockPos pos)
    {
        if (Converting.VesselOf(_world.GetBlock, pos) is not { } foot || ContainerAt(foot) is not { } c) return true;
        if (c.Phase == 1) return Reply(s, "Erst den Konverter umlegen.");
        if (c.Slots[Converting.CokeSlot].IsEmpty && c.BurnLeft <= 0) return Reply(s, "Zum Anheizen gehört Koks oder Anthrazit hinein.");
        c.Temperature = System.Math.Max(c.Temperature, Converting.Relights + 100);
        _active.Add(foot);
        EmitSound(Sound.Ignite, foot.Center);
        ShowSteel(c);
        return true;
    }

    private bool UseIngotMold(PlayerSession s, BlockPos pos)
    {
        if (ContainerAt(pos) is not { } c) return true;
        if (!Gripped(s).IsEmpty) return true;
        if (c.Setting > 0 && c.Slots[0].IsEmpty) return Reply(s, "Der Stahl ist noch flüssig.");
        TakeSteel(s, c, 0);
        return true;
    }

    private ItemStack[] ConverterDisplay(BlockContainer c) => Converting.Marker(new BlowView(c.Phase == 1, c.Phase == 1 && SteelIds.IsHot(_world.GetBlock(c.Pos)), _pouringSteel.Contains(c.Pos),
        c.Phase == 0 && SteelIds.IsHot(_world.GetBlock(c.Pos)), c.Progress, c.Setting, c.Setting2, c.Temperature, c.Slots[Converting.CokeSlot], c.Slots[Converting.PigSlot], c.Slots[Converting.SlagSlot]));
}
