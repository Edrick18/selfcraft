using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Gruppe „Ausführungen“ (<see cref="VariantIds"/>): setzen, hinsetzen, pumpen, ablesen, heizen. Lager, Kohlebecken, Töpfe, Kannen, Taschen und Ruten laufen über
/// das, was es für ihre Art schon gibt. Aufgerufen aus GameServer.Modern.cs und GameServer.Garden.cs.
/// </summary>
public sealed partial class GameServer
{
    private bool UseVariant(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (!VariantIds.Is(id)) return false;
        if (VariantIds.IsPump(id)) return UseTank(s, pos, id, s.Inventory.SelectedStack.Id);
        if (sneak) return false;
        if (VariantIds.IsThermometer(id)) return Reply(s, $"{StoreClimate(pos).Temperature:0} °C");
        return VariantBlocks.SeatOf(id) is not null && Sit(s, pos, id);
    }

    private bool PlaceVariant(BlockPos pos, ushort item, int look, ref ushort? id, ref string refusal)
    {
        if (VariantBlocks.SeatOf(item) is not null)
        {
            id = Furniture.Placed(_world, pos, item, look); // schaut zum Spieler oder zum Tisch daneben
            return true;
        }
        if (!VariantIds.IsPump(item)) return false;
        refusal = "Eine Pumpe braucht gewachsenen Boden, drei Blöcke tief.";
        id = Grown(_world.GetBlock(pos.Offset(0, -1, 0))) ? (ushort)(item + (look & 3)) : null;
        for (int d = 1; d <= 3; d++)
            if (!BlockRegistry.IsOpaque(_world.GetBlock(pos.Offset(0, -d, 0)))) id = null;
        return true;
    }

    private void VariantPlaced(BlockPos pos, ushort id)
    {
        if (VariantIds.IsPump(id) && ContainerAt(pos) is { } pump) SetWell(pump, (int)VariantBlocks.PumpHolds / 3); // wie beim frischen Brunnen
    }

    private void VariantRemoved(BlockPos pos, ushort removed)
    {
        _pumping.Remove(pos);
        if (VariantIds.IsTable(removed)) DropStanding(pos, removed); // was darauf stand, hat keinen Halt mehr
    }

    // ---------------- Schwengelpumpe ----------------

    /// <summary>Wo gerade gepumpt wird und bis zu welchem Takt. In der Welt steht immer die ruhende Pumpe, nur die Spieler sehen die andere.</summary>
    private readonly Dictionary<BlockPos, long> _pumping = new();

    private void SwingPump(BlockPos pos, ushort id)
    {
        _pumping[pos] = _tickCount + (long)(VariantBlocks.PumpSeconds * TicksPerSecond);
        BroadcastBlock(pos, Modern.With(id, true));
        EmitSound(Sound.PressCreak, pos.Center, 0.7f, 1.15f);
    }

    private void TickVariants()
    {
        if (_pumping.Count == 0) return;
        foreach (var pos in _pumping.Where(p => p.Value <= _tickCount).Select(p => p.Key).ToList())
        {
            _pumping.Remove(pos);
            if (_world.GetBlock(pos) is var id && VariantIds.IsPump(id)) BroadcastBlock(pos, id);
        }
    }

    // ---------------- Heizlüfter ----------------

    /// <summary>Was er gerade will: nichts, solange es warm genug ist. Zwischen den beiden Grenzen bleibt er, wie er ist, sonst klackte er ständig.</summary>
    private double VariantWatts(BlockPos p, ushort id) =>
        VariantIds.IsFanHeater(id) && StoreClimate(p).Temperature < (Modern.IsOn(id) ? VariantBlocks.HeaterWarm : VariantBlocks.HeaterCold) ? VariantBlocks.HeaterWatts : 0;

    private void ServeVariant(BlockPos p, ushort id, GridShare share)
    {
        if (!VariantIds.IsFanHeater(id)) return;
        ushort now = Modern.With(id, VariantWatts(p, id) > 0 && share.Enough);
        if (now == id) return;
        SetElectricBlock(p, id, now);
        EmitSound(Sound.SwitchClick, p.Center, 0.4f, 1.2f);
    }

    private string? VariantText(BlockPos p, ushort id) => !VariantIds.IsFanHeater(id) ? null
        : Modern.IsOn(id) ? $"heizt, {StoreClimate(p).Temperature:0} °C" : VariantWatts(p, id) > 0 ? null : $"warm genug, {StoreClimate(p).Temperature:0} °C";
}
