using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Der Zementationsofen wie in Vintage Story (<see cref="CoffinFurnace"/>): In zwei Steinsärgen glühen Eisenbarren, in Holzkohle
/// gepackt. Geheizt wird mit je einem Kohlehaufen unter jeder Hälfte, den man wie ein Feuer anzündet; ein Stück Kohle hält
/// <see cref="Smithing.CoalPieceHours"/> Spielstunden, ein voller Haufen also rund einen Tag. Beide Hälften sind ein Behälter.
/// </summary>
public sealed partial class GameServer
{
    /// <summary><see cref="BlockContainer.Setting"/>: Bit 0 brennt der Haufen unter diesem Sarg, Bit 1 der unter der anderen Hälfte.</summary>
    private const int BothHalves = 3;

    /// <summary>So lange hält ein Stück Kohle unter dem Sarg (Sekunden).</summary>
    private double CoalPieceSeconds => Smithing.CoalPieceHours * SecondsPerGameHour;

    /// <summary>
    /// Rechtsklick auf Sarg oder Deckel: offen das Fenster, zugedeckt der Stand (<see cref="UseContainer"/>); mit einem Deckel in der
    /// Hand deckt man zu.
    /// </summary>
    private bool UseCoffin(PlayerSession s, BlockPos pos, ushort block)
    {
        var coffin = block == OreIds.StoneCoffinLid ? pos.Offset(0, -1, 0) : pos;
        if (!CoffinFurnace.IsCoffin(_world.GetBlock(coffin))) return false;
        var over = coffin.Offset(0, 1, 0);
        if (s.Inventory.SelectedStack.Id == OreIds.StoneCoffinLid && _world.GetBlock(over) == BlockIds.Air)
        {
            s.Inventory.TakeOne(s.Inventory.Selected);
            _world.SetByPlayer(over, OreIds.StoneCoffinLid);
            BroadcastBlock(over, OreIds.StoneCoffinLid);
            EmitPlaced(over, OreIds.StoneCoffinLid);
            return true;
        }
        if (CoffinFurnace.Find(_world.GetBlock, coffin) is null) return Reply(s, "Der Steinsarg braucht eine zweite Hälfte daneben.");
        if (ContainerAt(coffin) is { } c) UseContainer(s, c.Pos);
        return true;
    }

    /// <summary>Liegt auf einer Hälfte ein Deckel? Dann kommt man an nichts heran.</summary>
    private bool CoffinCovered(BlockPos coffin) => CoffinFurnace.Find(_world.GetBlock, coffin) is { } f
        && (_world.GetBlock(f.At(0, 1, 0)) == OreIds.StoneCoffinLid || _world.GetBlock(f.At(0, 1, 1)) == OreIds.StoneCoffinLid);

    /// <summary>Was der Ofen gerade tut oder was ihm fehlt.</summary>
    private string CoffinInfo(BlockContainer c)
    {
        if (CoffinFurnace.Problem(_world.GetBlock, c.Pos) is { } problem) return problem;
        if (c.Setting == 0) return "Bereit: unter jeder Sarghälfte einen Kohlehaufen anzünden.";
        if (c.Setting != BothHalves) return "Jetzt noch den Haufen unter der anderen Sarghälfte anzünden.";
        if (CoffinFurnace.Find(_world.GetBlock, c.Pos) is { } frame && !CoffinFurnace.DoorShut(_world.GetBlock, frame))
            return "Die Ofentür steht offen, die Hitze zieht hinaus.";
        return CarburizeInfo(c);
    }

    private bool TickCoffin(BlockContainer c, double dt)
    {
        if (CoffinFurnace.Core(_world.GetBlock, c.Pos) != c.Pos)
        {
            if (!c.Lit) return false;
            (c.Lit, c.Setting, c.Temperature) = (false, 0, Heat.Ambient); // umgebaut: hier brennt nichts mehr
            SetCoffin(c.Pos, lit: false);
            return true;
        }
        var found = CoffinFurnace.Find(_world.GetBlock, c.Pos);
        bool changed = BurnCoalPiles(c, found, dt);
        bool closed = found is { } f && CoffinFurnace.Missing(_world.GetBlock, f).Total == 0 && CoffinFurnace.DoorShut(_world.GetBlock, f);
        if (c.Temperature <= 0) c.Temperature = Heat.Ambient;
        double target = closed && c.Setting == BothHalves ? Heat.FuelTemperature(c.BurningFuel is var fuel and not 0 ? fuel : ItemIds.Charcoal) : Heat.Ambient;
        c.Temperature = Heat.Approach(c.Temperature, target, dt, target > c.Temperature ? Heat.FireHeatTau : Heat.FireCoolTau);
        return Carburize(c, dt, closed) || changed;
    }

    /// <summary>Die brennenden Haufen verzehren ihre Kohle Stück für Stück; ist einer leer, geht seine Hälfte aus.</summary>
    private bool BurnCoalPiles(BlockContainer c, CoffinFurnace.Frame? found, double dt)
    {
        bool changed = false;
        double spend = found is { } f ? dt / CoffinBonus(_world.GetBlock, f) : dt;
        for (int half = 0; half < 2; half++)
        {
            int bit = 1 << half;
            if ((c.Setting & bit) == 0) continue;
            BlockPos? coffin = half == 0 ? c.Pos : found is { } g ? (g.Origin == c.Pos ? g.Other : g.Origin) : null;
            double left = (half == 0 ? c.BurnLeft : c.Timer) - spend;
            if (left <= 0 && coffin is { } at && TakeCoal(at.Offset(0, -2, 0)) is var fuel and not 0)
            {
                left += CoalPieceSeconds;
                c.BurningFuel = fuel;
            }
            if (left <= 0 || coffin is null)
            {
                c.Setting &= ~bit;
                left = 0;
                if (coffin is { } gone) SetCoffin(gone, lit: false);
                changed = true;
            }
            if (half == 0) c.BurnLeft = left;
            else c.Timer = left;
        }
        c.Lit = c.Setting != 0;
        return changed;
    }

    /// <summary>Ganz aus Schamotte hält die Kohle länger (die schwächste Mauer zählt), wie in den anderen Öfen; Roste aus Schamotte tun für sich etwas dazu.</summary>
    public static double CoffinBonus(Func<BlockPos, ushort> block, CoffinFurnace.Frame frame)
    {
        int lowest = int.MaxValue, grating = OreIds.RefractoryTiers;
        foreach (var (x, y, z, what) in CoffinFurnace.Layout)
        {
            ushort id = block(frame.At(x, y, z));
            if (what == CoffinFurnace.Cell.Wall) lowest = System.Math.Min(lowest, OreIds.WallTier(id));
            else if (what == CoffinFurnace.Cell.Grating) grating = System.Math.Min(grating, Gratings.TierOf(id));
        }
        return (lowest is int.MaxValue or 0 ? 1 : OreIds.FuelBonus(lowest)) + Gratings.FuelBonus(grating);
    }

    /// <summary>Ein Stück vom Kohlehaufen nehmen; 0, wenn dort keine Holzkohle, Steinkohle oder Koks liegt.</summary>
    private ushort TakeCoal(BlockPos pile)
    {
        if (ContainerAt(pile) is not { Kind: ContainerKind.GroundStorage } heap || !GroundPiles.IsHeap(heap.Slots)) return 0;
        var lying = heap.Slots[0];
        if (lying.IsEmpty || !FireRules.IsCementFuel(lying.Id)) return 0;
        heap.Slots[0] = lying.Count > 1 ? lying.WithCount(lying.Count - 1) : ItemStack.Empty;
        if (heap.IsEmpty) RemoveEmptyGoods(heap);
        else
        {
            SyncGoods(heap);
            UpdateViewers(heap);
        }
        return lying.Id;
    }

    /// <summary>Feuerbohrer oder Fackel am Kohlehaufen unter einem Sarg.</summary>
    private void IgniteCoffin(PlayerSession s, BlockPos pile)
    {
        var coffin = pile.Offset(0, 2, 0);
        if (CoffinFurnace.Problem(_world.GetBlock, coffin) is { } problem)
        {
            Reply(s, problem);
            return;
        }
        if (ContainerAt(coffin) is not { } c) return;
        int half = c.Pos == coffin ? 0 : 1, bit = 1 << half;
        if ((c.Setting & bit) != 0)
        {
            Reply(s, "Dieser Haufen brennt schon.");
            return;
        }
        ushort fuel = TakeCoal(pile);
        if (fuel == 0)
        {
            Reply(s, "Zum Brennen muss hier Holzkohle, Steinkohle oder Koks liegen.");
            return;
        }
        c.Setting |= bit;
        if (half == 0) c.BurnLeft = CoalPieceSeconds;
        else c.Timer = CoalPieceSeconds;
        c.BurningFuel = fuel;
        c.Lit = true;
        SetCoffin(coffin, lit: true);
        EmitSound(Sound.Ignite, pile.Center);
        if (c.Setting != BothHalves) Reply(s, "Jetzt noch den Haufen unter der anderen Sarghälfte anzünden.");
        UpdateViewers(c);
    }

    private void SetCoffin(BlockPos pos, bool lit)
    {
        ushort now = _world.GetBlock(pos), want = lit ? OreIds.StoneCoffinLit : OreIds.StoneCoffin;
        if (!CoffinFurnace.IsCoffin(now) || now == want) return;
        _world.SetByPlayer(pos, want);
        BroadcastBlock(pos, want);
    }

    /// <summary>Eine Hälfte ist abgebaut: Die andere glüht nicht allein weiter.</summary>
    private void QuenchCoffins(BlockPos broken)
    {
        foreach (var (x, z) in HatchSides) SetCoffin(broken.Offset(x, 0, z), lit: false);
    }
}
