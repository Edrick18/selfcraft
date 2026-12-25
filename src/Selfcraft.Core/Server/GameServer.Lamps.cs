using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

public sealed partial class GameServer
{
    /// <summary>Welche Kennung eine Fackel, Lampe oder ein Fackelhalter an dieser Stelle bekommt, oder null, wenn sie nirgends hält.</summary>
    private ushort? LightPlaceFor(BlockPos pos, ushort item, int look, byte face)
    {
        var kind = Lamps.Of(item);
        if (kind is { Tall: true })
        {
            var above = pos.Offset(0, 1, 0);
            if (!WorldConstants.IsInsideHeight(above.Y) || !BlockRegistry.Get(_world.GetBlock(above)).Replaceable) return null;
        }
        return Lamps.Place(_world, pos, item, look, face, Chiseled.Supports(_world, pos.Offset(0, -1, 0)));
    }

    /// <summary>Die hohe Straßenlampe: der Kopf kommt über den Mast.</summary>
    private void PlaceLampTop(BlockPos pos, ushort id)
    {
        if (Lamps.Of(id) is not { Tall: true } kind) return;
        var above = pos.Offset(0, 1, 0);
        ushort top = Lamps.Make(kind, Mount.Floor, top: true);
        _world.SetByPlayer(above, top);
        BroadcastBlock(above, top);
    }

    /// <summary>
    /// Wird ein Teil der hohen Straßenlampe entfernt, verschwindet der andere sofort mit (ohne eigenen Fund). Sonst gäben Mast und Kopf im
    /// selben Takt abgebaut zwei Lampen.
    /// </summary>
    private void RemoveLampPartner(BlockPos pos, ushort removed)
    {
        RemoveElectricLampPartner(pos, removed);
        if (Lamps.Of(removed) is not { Tall: true } kind) return;
        bool top = Lamps.Placement(removed).Top;
        var other = pos.Offset(0, top ? -1 : 1, 0);
        if (_world.GetBlock(other) != Lamps.Make(kind, Mount.Floor, top: !top)) return;
        _world.SetByPlayer(other, BlockIds.Air);
        BroadcastBlock(other, BlockIds.Air);
    }

    /// <summary>
    /// Ohne Halt fällt eine Wandfackel, Lampe oder ein Fackelhalter herunter (der Halter samt seiner Fackel). Von der hohen Straßenlampe
    /// verschwindet der übrige Teil still: der Gegenstand kommt aus dem abgebauten Teil.
    /// </summary>
    private void CheckLamp(BlockPos pos, ushort id)
    {
        if (Lamps.Holds(_world, pos, id))
        {
            DouseWetHolder(pos, id);
            return;
        }
        _world.SetByPlayer(pos, BlockIds.Air);
        BroadcastBlock(pos, BlockIds.Air);
        if (Lamps.Of(id) is { Tall: true }) return;
        ushort drop = BlockRegistry.Get(id).Drop;
        if (drop != BlockIds.Air) DropFromBlock(pos, new ItemStack(drop, 1));
        if (TorchHolders.TorchIn(id) is var torch and not 0) DropFromBlock(pos, new ItemStack(torch, 1));
    }

    /// <summary>
    /// Wasser löscht die Fackel im Halter: Wasser darüber oder an einer freien Seite (nicht unten, nicht hinter der Wand). Regen prüft das
    /// Wetter. Läuft nach jeder Blockänderung daneben, also auch, wenn man eine brennende Fackel in einen nassen Halter steckt.
    /// </summary>
    private void DouseWetHolder(BlockPos pos, ushort id)
    {
        if (!TorchHolders.IsLit(id)) return;
        var (dx, dz) = Facings.Dir(TorchHolders.FacingOf(id));
        bool wet = IsWet(pos.Offset(0, 1, 0));
        foreach (var (x, _, z) in Sides) wet |= (x != dx || z != dz) && IsWet(pos.Offset(x, 0, z));
        if (!wet) return;
        SetPlant(pos, TorchHolders.With(id, HolderState.Unlit));
        EmitSound(Sound.Quench, pos.Center, 0.4f, 1.4f);
    }

    /// <summary>
    /// Fackelhalter: Rechtsklick steckt eine Fackel aus der Hand hinein. Aus dem belegten Halter nimmt die leere Hand oder dieselbe Fackel
    /// in der Hand sie wieder heraus; mit allem anderen geschieht nichts.
    /// </summary>
    private bool UseHolder(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!TorchHolders.Is(id)) return false;
        var held = s.Inventory.SelectedStack;
        ushort inside = TorchHolders.TorchIn(id);
        if (inside == 0)
        {
            if (held.Id is not (BlockIds.Torch or BlockIds.TorchUnlit) || held.IsEmpty) return true;
            ushort full = TorchHolders.With(id, held.Id == BlockIds.Torch ? HolderState.Lit : HolderState.Unlit);
            s.Inventory.TakeOne(s.Inventory.Selected);
            SetPlant(pos, full);
            EmitPut(held.Id, pos.Center);
            if (TimerHours(full) is var hours and > 0) StartBlockTimer(pos, full, hours);
        }
        else
        {
            if (!held.IsEmpty && held.Id != inside) return true;
            SetPlant(pos, TorchHolders.With(id, HolderState.Empty));
            EmitPut(inside, pos.Center, taken: true);
            if (held.IsEmpty) s.Inventory.SetSlot(s.Inventory.Selected, new ItemStack(inside, 1));
            else GiveOrDrop(s, new ItemStack(inside, 1), pos.Center, send: false);
        }
        SendInventory(s);
        return true;
    }
}
