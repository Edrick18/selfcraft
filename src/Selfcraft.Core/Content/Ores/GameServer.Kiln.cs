using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Der Bienenkorbofen (<see cref="BeehiveKiln"/>): Wer am Bodenrost oder an einem Brennstoffhaufen darunter zündet, setzt alle neun
/// Feuerstellen in Brand; dabei verbrennt je Stelle <see cref="BeehiveKiln.FuelPerSpot"/> Stück. Gebrannt wird nur, solange die
/// Ofentür zu ist und das Bauwerk steht, so lange wie in der Brenngrube. Der Stand liegt im Behälter der unteren Türhälfte:
/// <see cref="BlockContainer.Progress"/> = Anteil, <see cref="BlockContainer.Timer"/> = Spielstunden des Brands.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Der Brennstoffhaufen oder Holzstapel an dieser Stelle, wenn er für einen Rost reicht.</summary>
    private BlockContainer? KilnFuelAt(BlockPos at)
    {
        ushort block = _world.GetBlock(at);
        if (!GroundPiles.IsPlace(block) && !Piles.Is(block) || ContainerAt(at) is not { Kind: ContainerKind.GroundStorage or ContainerKind.FirewoodPile } c) return null;
        if (c.Kind == ContainerKind.GroundStorage && !GroundPiles.IsHeap(c.Slots)) return null;
        var lying = c.Slots[0];
        return !lying.IsEmpty && lying.Count >= BeehiveKiln.FuelPerSpot && FireRules.IsKilnFuel(lying.Id) ? c : null;
    }

    private void IgniteKiln(PlayerSession s, BeehiveKiln.Frame frame)
    {
        if (BeehiveKiln.Problem(_world.GetBlock, frame) is { } problem)
        {
            Reply(s, problem);
            return;
        }
        if (ContainerAt(frame.Door) is not { } c) return;
        if (c.Lit)
        {
            Reply(s, KilnStatus(c, frame));
            return;
        }
        var piles = BeehiveKiln.FuelSpots(frame).Select(KilnFuelAt).ToList();
        int missing = piles.Count(p => p is null);
        if (missing > 0)
        {
            Reply(s, $"Unter {missing} Rosten fehlt Brennstoff: je {BeehiveKiln.FuelPerSpot} Stück Feuerholz, Torf oder Kohle.");
            return;
        }
        double hours = 0;
        foreach (var pile in piles.OfType<BlockContainer>())
        {
            var lying = pile.Slots[0];
            hours = System.Math.Max(hours, FireRules.KilnHours(lying.Id)); // der kälteste Haufen bestimmt die Dauer
            pile.Slots[0] = lying.Count > BeehiveKiln.FuelPerSpot ? lying.WithCount(lying.Count - BeehiveKiln.FuelPerSpot) : ItemStack.Empty;
            if (pile.IsEmpty) RemoveEmptyGoods(pile);
            else
            {
                if (pile.Kind == ContainerKind.FirewoodPile) SyncPile(pile);
                else SyncGoods(pile);
                UpdateViewers(pile);
            }
        }
        (c.Lit, c.Progress, c.Timer) = (true, 0, hours);
        SetKilnHatches(frame, lit: true);
        EmitSound(Sound.Ignite, frame.Door.Center);
        Reply(s, BeehiveKiln.DoorShut(_world.GetBlock, frame) ? KilnStatus(c, frame) : "Der Ofen brennt. Jetzt die Ofentür schließen.");
    }

    /// <summary>Was der Ofen gerade tut.</summary>
    private string KilnStatus(BlockContainer c, BeehiveKiln.Frame frame)
    {
        if (BeehiveKiln.Problem(_world.GetBlock, frame) is { } problem) return problem;
        if (!c.Lit) return $"Bereit: unter jeden Rost {BeehiveKiln.FuelPerSpot} Stück Brennstoff legen und anzünden.";
        if (!BeehiveKiln.DoorShut(_world.GetBlock, frame)) return "Die Ofentür steht offen, die Hitze zieht hinaus.";
        double left = System.Math.Max(0, (1 - c.Progress) * c.Timer);
        return $"Der Ofen brennt noch {System.Math.Ceiling(left):0} Stunden.";
    }

    private bool TickBeehive(BlockContainer c, double dt)
    {
        if (BeehiveKiln.At(_world.GetBlock, c.Pos) is not { } frame)
        {
            c.Lit = false;
            return true;
        }
        if (BeehiveKiln.Missing(_world.GetBlock, frame).Total == 0 && BeehiveKiln.DoorShut(_world.GetBlock, frame))
            c.Progress += dt / (System.Math.Max(1, c.Timer) * SecondsPerGameHour);
        FlyEmbers(frame.At(0, 4, 2), dt / SecondsPerGameHour);
        if (c.Progress < 1) return false;
        FinishKiln(c, frame);
        return true;
    }

    /// <summary>Fertig: Alles Abgestellte im Innern ist gebrannt, die Ziegel im Farbton der offenen Klappen.</summary>
    private void FinishKiln(BlockContainer c, BeehiveKiln.Frame frame)
    {
        int open = BeehiveKiln.OpenHatches(_world.GetBlock, frame);
        foreach (var at in BeehiveKiln.WareSpots(frame))
        {
            if (!GroundPiles.IsPlace(_world.GetBlock(at)) || ContainerAt(at) is not { Kind: ContainerKind.GroundStorage } heap || heap.Pos != at) continue;
            bool changed = false;
            for (int i = 0; i < ContainerRules.GroundSlots; i++)
            {
                var x = heap.Slots[i];
                if (x.IsEmpty || BeehiveKiln.Fired(x.Id, open) is var fired && fired == 0) continue;
                heap.Slots[i] = new ItemStack(BeehiveKiln.Fired(x.Id, open), x.Count);
                changed = true;
            }
            if (!changed) continue;
            SyncGoods(heap);
            // Ein gebranntes Vorratsgefäß ist ein Block, wie nach der Brenngrube
            if (heap.Slots.Count(x => !x.IsEmpty) == 1 && heap.Slots.First(x => !x.IsEmpty).Id == BlockIds.Vessel)
            {
                _containers.Remove(at);
                _world.SetByPlayer(at, BlockIds.Vessel);
                BroadcastBlock(at, BlockIds.Vessel);
            }
            else UpdateViewers(heap);
        }
        (c.Lit, c.Progress, c.Timer) = (false, 0, 0);
        SetKilnHatches(frame, lit: false);
    }

    /// <summary>Solange der Ofen brennt, glühen die Klappen, offen wie zu.</summary>
    private void SetKilnHatches(BeehiveKiln.Frame frame, bool lit)
    {
        foreach (var at in BeehiveKiln.HatchSpots(frame))
        {
            ushort now = _world.GetBlock(at);
            ushort want = lit ? now == BlockIds.CokeOvenDoor ? BlockIds.CokeOvenDoorLit : now == OreIds.OpenHatch ? OreIds.OpenHatchLit : now
                : now == BlockIds.CokeOvenDoorLit ? BlockIds.CokeOvenDoor : now == OreIds.OpenHatchLit ? OreIds.OpenHatch : now;
            if (want == now) continue;
            _world.SetByPlayer(at, want);
            BroadcastBlock(at, want);
        }
    }

    /// <summary>Rechtsklick auf eine Ofenklappe im Bienenkorbofen: auf oder zu. Außerhalb bleibt die Tür die des Koksofens.</summary>
    private bool UseKilnHatch(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!BeehiveKiln.IsHatch(id)) return false;
        var kiln = BeehiveKiln.Around(_world.GetBlock, pos, BeehiveKiln.Cell.Hatch);
        bool open = BeehiveKiln.IsOpenHatch(id);
        if (kiln is null && !open) return false; // gewöhnliche Koksofentür
        bool lit = kiln is { } f && ContainerAt(f.Door) is { Lit: true };
        ushort now = open ? lit ? BlockIds.CokeOvenDoorLit : BlockIds.CokeOvenDoor : lit ? OreIds.OpenHatchLit : OreIds.OpenHatch;
        _world.SetByPlayer(pos, now);
        BroadcastBlock(pos, now);
        EmitSound(open ? Sound.IronDoorClose : Sound.IronDoorOpen, pos.Center);
        return true;
    }

    /// <summary>Umschalt + Rechtsklick auf die Ofentür: wie es um den Ofen steht.</summary>
    private bool UseKilnDoorStatus(PlayerSession s, BlockPos pos, ushort id) =>
        BeehiveKiln.IsDoor(id) && BeehiveKiln.At(_world.GetBlock, pos) is { } frame && ContainerAt(frame.Door) is { } c && Reply(s, KilnStatus(c, frame));

    /// <summary>Die Ofentür ist abgebaut: Die Klappen glühen nicht weiter.</summary>
    private void QuenchKiln(BlockPos door)
    {
        // Die Tür ist schon weg, die Richtung nicht mehr abzulesen: alle vier probieren
        foreach (var frame in BeehiveKiln.Frames(door))
            if (BeehiveKiln.HatchSpots(frame).All(p => BeehiveKiln.IsHatch(_world.GetBlock(p)))) SetKilnHatches(frame, lit: false);
    }
}
