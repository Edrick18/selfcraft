using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Echolot (<see cref="Sounder"/>) an ein Boot bauen. Was es zeigt, rechnet das Spiel selbst.</summary>
public sealed partial class GameServer
{
    /// <summary>Ein Echolot aus der Hand anbauen; <c>true</c>, wenn der Klick damit verbraucht ist.</summary>
    private bool FitSounder(PlayerSession s, ServerEntity e, BoatRide ride)
    {
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty || !Sounder.Takes(ride.Def, ride.Flags, held.Id)) return false;
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        ride.Parts.Add(new ItemStack(held.Id, 1)); // kommt beim Zerlegen zurück
        ride.Flags |= BoatFlags.Sounder;
        EmitSound(BoatNoise.Building(held.Id), e.Body.Position);
        SendToKnowing(e.Id, BoatStateOf(e));
        return true;
    }
}
