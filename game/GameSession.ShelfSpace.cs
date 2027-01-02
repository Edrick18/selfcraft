using System;
using Selfcraft.Core.Content;
using Selfcraft.Core.Client;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

public partial class GameSession
{
    /// <summary>Was die Tasten an einem Regal oder offenen Schrank tun; <c>false</c>, wenn es um etwas anderes geht (Türen).</summary>
    private bool ShelfHints(Action<GameAction, string> say, ushort block)
    {
        if (_player.ShelfAim is not { } aim) return false;
        bool cabinet = Cabinets.Is(block);
        if (aim.Held.IsEmpty)
        {
            if (cabinet && (aim.Slot < 0 || KeyMap.Held(GameAction.Sneak)) && Cabinets.DoorsOf(block) != CabinetDoors.None) return false; // Türen schließen oder abnehmen
            if (aim.Slot < 0) return true;
            say(GameAction.Use, "herausnehmen");
            say(GameAction.ToolMode, "drehen");
            return true;
        }
        if (cabinet && HandIds.IsCabinetDoor(aim.Held.Id)) return false;
        if (aim.Plan is not { } plan) return !BlockRegistry.Exists(aim.Held.Id);
        say(GameAction.Use, plan.Stacks ? "dazulegen" : "hineinstellen");
        if (!plan.Stacks) say(GameAction.ToolMode, "drehen");
        return true;
    }
}
