using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Taschen in der Hand: Strg+1 bis 4 wählt einen Taschenplatz, Umschalt und Rechtsklick stellt die Tasche hin und hebt eine stehende auf.</summary>
public sealed partial class PlayerController
{
    /// <summary>Die vier Taschenplätze.</summary>
    private bool BagKey(InputEvent e)
    {
        for (int i = 0; i < Inventory.BagSlots; i++)
            if (KeyMap.Pressed(GameAction.Bag1 + i, e))
            {
                _client.SelectSlot(Inventory.FirstBag + i);
                return true;
            }
        return false;
    }

    /// <summary>
    /// Mittlere Maustaste: den angesehenen Block in die Hand holen, wenn man ihn besitzt. Liegt er in der Leiste, wird sein Platz gewählt, liegt er in einer
    /// Tasche, holt ihn der Server auf den gewählten oder einen freien Platz (<see cref="PickBlock"/>).
    /// </summary>
    private void PickTarget()
    {
        if (TargetCreature is not null || Target is not { } hit) return;
        var inv = _client.Inventory;
        int at = PickBlock.Find(inv, Selfcraft.Core.World.BigGates.Seen(_client.World, hit.Block, _client.World.GetBlock(hit.Block)));
        if (at < 0 && !_client.Creative) return; // im Kreativmodus holt ihn der Server aus dem Nichts
        if (at >= 0 && at < Inventory.HotbarSize)
        {
            _client.SelectSlot(at);
            return;
        }
        int slot = PickBlock.Target(inv);
        _client.PickBlock(hit.Block, slot);
        _client.SelectSlot(slot);
    }

    /// <summary>Geht Umschalt und Rechtsklick wegen einer Tasche an den Server? Null, wenn keine im Spiel ist.</summary>
    private static bool? SneakBag(ushort block, ushort held, bool top)
    {
        if (Bags.OfBlock(block) is not null) return held == 0; // mit etwas in der Hand baut man daneben
        return Bags.Is(held) ? top && IceVessels.CanStandOn(block) : null;
    }
}
