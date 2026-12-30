using System.Collections.Generic;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Die Laterne am Mast des Segelboots (Vintage Story: „Upper Mast Storage“, nur für Laternen, große wie kleine).</summary>
public sealed partial class GameServer
{
    /// <summary>Die Laterne, die dieses Boot trägt, sonst 0.</summary>
    private static ushort LanternOf(BoatRide ride) => ride.Parts.Find(p => Lanterns.Is(p.Id)).Id;

    /// <summary>Eine Laterne aus der Hand an den Mast; eine andere kommt dafür zurück. Sie zählt zu den Teilen: Beim Zerlegen gibt es sie wieder.</summary>
    private bool FitLantern(PlayerSession s, ServerEntity e, BoatRide ride)
    {
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty || ride.Def.Lantern is null || !Lanterns.Is(held.Id)) return false;
        int at = ride.Parts.FindIndex(p => Lanterns.Is(p.Id));
        var old = at >= 0 ? ride.Parts[at] : ItemStack.Empty;
        if (old.Id == held.Id) return false; // dieselbe hängt schon: der Klick gehört dem Boot
        var taken = s.Inventory.Take(s.Inventory.Selected, 1);
        if (at >= 0) ride.Parts[at] = taken; else ride.Parts.Add(taken);
        if (!old.IsEmpty) GiveOrDrop(s, old, e.Body.Position, send: false);
        SendInventory(s);
        ride.Still = 0;
        EmitPut(taken.Id, e.Body.Position);
        return true;
    }

    /// <summary>Wo die Laternen an den Booten hängen und wie hell sie sind (für Monster, die das Licht scheuen).</summary>
    private IEnumerable<(Vec3d At, int Level)> BoatLanterns()
    {
        foreach (var e in _entities.All)
            if (e is { Removed: false, Boat: { Finished: true, Def.Lantern: { } place } ride } && LanternOf(ride) is > 0 and var lantern)
                yield return (Boats.ToWorld(e.Body.Position, e.Yaw, place), BlockRegistry.Emission(lantern));
    }
}
