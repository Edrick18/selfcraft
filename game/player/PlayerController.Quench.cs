using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>Heißes Metall in der Hand: das Eintauchen in offenes Wasser. Wie es glüht und schimmert, zeigt <see cref="UpdateHeld"/> über <see cref="HeldLook"/>.</summary>
public partial class PlayerController
{
    /// <summary>Für den Probelauf: Sieht das Stück in der Hand gerade so aus (<see cref="Hardening.Look"/>)?</summary>
    public bool HandLooks(byte look) => _held.Visible && _held.Mesh == ItemMeshes.Get(_client.Inventory.SelectedStack.Id, look);

    /// <summary>
    /// Liegt in der Hand etwas, das im Wasser zischt? Dann lässt sich auch offenes Wasser anvisieren. Steckt die Zange in der Haupthand, zählt die Nebenhand.
    /// </summary>
    private bool HoldsHot()
    {
        var s = _client.Inventory.SelectedStack;
        if (Tongs.Ready(s) && !Tongs.Ready(_client.OffHand)) s = _client.OffHand;
        return !s.IsEmpty && Heat.CarriesHeat(s.Id) && Heat.Of(s) >= Heat.ColdBelow;
    }

    /// <summary>Rechtsklick mit einem heißen Stück auf Wasser oder eine Holzrinne, die Wasser führt: eintauchen (Fass und Tank nehmen ohnehin jeden Klick an).</summary>
    private bool QuenchClick(ushort id, Core.Math.BlockPos at)
    {
        if (!HoldsHot() || !BlockRegistry.IsLiquid(id) && !Draft.IsWetFlume(id)) return false;
        _client.UseBlock(at);
        SwingHand();
        _placeTimer = 1e9;
        return true;
    }
}
