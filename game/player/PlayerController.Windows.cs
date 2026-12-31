using Godot;
using Selfcraft.Core.Physics;

namespace Selfcraft.Game.Player;

/// <summary>Was der Spieler tut, während das Inventar offen ist: weitergehen und den nächsten Behälter danebenstellen.</summary>
public sealed partial class PlayerController
{
    /// <summary>
    /// Das Inventar ist offen, und nichts hindert am Gehen (GameSession.Windows.cs). Schleichen gibt es dabei nicht: Umschalt gehört dem Fenster, und in
    /// Boot und Lore stiege man damit aus.
    /// </summary>
    public bool WalksBehindWindow { get; set; }

    /// <summary>Rechtsklick auf die Welt neben den Fenstern: Behälter oder Fahrzeug unter dem Mauszeiger öffnen, oder schließen, wenn es offen ist.</summary>
    public void OpenBeside(Vector2 screen)
    {
        var (eye, look, _) = AimThrough(screen); // PlayerController.View.cs
        var block = VoxelRaycast.Cast(_client.World, eye, look, Reach, VoxelRaycast.IsSelectable, fit: true);
        if (BoatSlotUnder(eye, look, _client.PickCreature(eye, look, AttackReach)?.Id, block?.Distance) is { Slot: < Selfcraft.Core.Content.Animals.BoatFittings.ShieldCode } load
            && _client.BoatFits.TryGetValue(load.Boat, out var fit) && Selfcraft.Core.Content.Animals.BoatFittings.IsLoad(fit.ItemAt(load.Slot)))
        {
            _client.UseBoatSlot(load.Boat, load.Slot, sneak: false, beside: true); // Truhe an Bord
            return;
        }
        if (_client.PickCreature(eye, look, AttackReach) is { } thing && (block is not { } wall || thing.Distance < wall.Distance)) _client.OpenBeside(default, thing.Id);
        else if (block is { } hit) _client.OpenBeside(hit.Block);
    }
}
