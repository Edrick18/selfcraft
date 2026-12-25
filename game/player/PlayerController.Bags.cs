using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Taschen in der Hand: Strg+1 bis 4 wählt einen Taschenplatz, Umschalt und Rechtsklick stellt die Tasche hin und hebt eine stehende auf.</summary>
public sealed partial class PlayerController
{
    /// <summary>Die zehnte Taste der Schnellleiste und die vier Taschenplätze.</summary>
    private bool BagKey(InputEventKey key)
    {
        int slot = key.PhysicalKeycode is >= Key.Key1 and <= Key.Key4 && key.CtrlPressed ? Inventory.FirstBag + (int)(key.PhysicalKeycode - Key.Key1)
            : key.PhysicalKeycode == Key.Key0 ? Inventory.HotbarSize - 1 : -1;
        if (slot < 0) return false;
        _client.SelectSlot(slot);
        return true;
    }

    /// <summary>Geht Umschalt und Rechtsklick wegen einer Tasche an den Server? Null, wenn keine im Spiel ist.</summary>
    private static bool? SneakBag(ushort block, ushort held, bool top)
    {
        if (Bags.OfBlock(block) is not null) return held == 0; // mit etwas in der Hand baut man daneben
        return Bags.Is(held) ? top && IceVessels.CanStandOn(block) : null;
    }
}
