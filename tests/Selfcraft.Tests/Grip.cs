using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;

namespace Selfcraft.Tests;

/// <summary>
/// Gibt einem Spieler im Test ein taugliches Werkzeug in die Hand: Gestein und Stämme geben ohne nicht nach (<see cref="ToolBounceTests"/>).
/// Es liegt im letzten Feld der Schnellleiste, damit es nichts verdrängt.
/// </summary>
internal static class Grip
{
    private const int Slot = Inventory.HotbarSize - 1;

    public static void Pickaxe(GameServer server, GameClient who, Action pump, string name = "Anna") =>
        Take(server, who, pump, name, Metals.Tool(Metal.Steel, MetalTool.Pickaxe));

    public static void Axe(GameServer server, GameClient who, Action pump, string name = "Anna") => Take(server, who, pump, name, ItemIds.FlintAxe);

    private static void Take(GameServer server, GameClient who, Action pump, string name, ushort tool)
    {
        server.SetSlotForTest(name, Slot, new ItemStack(tool, 1));
        who.SelectSlot(Slot);
        Assert.Eventually(() => who.Inventory[Slot].Id == tool, pump, "Werkzeug in der Hand");
    }
}
