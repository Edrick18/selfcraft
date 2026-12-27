using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

/// <summary>
/// Abnutzung nach der Regel „Haltbarkeit“: Alles, was Werkzeug, Waffen, Kleidung, Rüstung und Gussformen verschleißt, geht hier durch. Die Ladung
/// von Elektrogeräten und die Anwendungen des Verbandskastens sind kein Verschleiß.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Punkte kosten so viele Benutzungen in dieser Welt; <paramref name="endurance"/>: so viel länger hält gerade dieses Stück (Holzart).</summary>
    private int WearPoints(int uses, double endurance = 1) =>
        _info.Settings.ToolDurability * endurance is var factor && factor == 1 ? uses : WearRules.Points(uses, factor, _rng.NextDouble());

    /// <summary>Ein Stück nach so vielen Benutzungen mehr; leer, wenn es dabei zerbricht.</summary>
    private ItemStack Worn(ItemStack s, int uses = 1) => Garments.Is(s.Id) ? Garments.Worn(s, WearPoints(uses)) // Kleidung zerfällt nicht
        : Inventory.Worn(s, ElectricItems.IsPowered(s.Id) ? uses : WearPoints(uses, Bowyer.Endurance(s)));

    /// <summary>Wie <see cref="Worn"/>, und der Spieler erfährt es, wenn es zerbricht.</summary>
    private ItemStack WornBy(PlayerSession? s, ItemStack stack, int uses = 1)
    {
        if (s is not null && Untouchable(s)) return stack; // kreativ und beim Zuschauen nutzt sich nichts ab
        var worn = Worn(stack, uses);
        if (worn.IsEmpty && s is not null)
        {
            if (s.Inventory.SelectedStack == stack) s.Broken = (s.Inventory.Selected, stack); // Nachrücken (GameServer.Comfort.cs)
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{ItemRegistry.Get(stack.Id).Name} ist zerbrochen."));
            EmitSound(Sound.ToolBreak, s.Position + new Vec3d(0, 1.2, 0), 1, HandlingNoise.Of(stack.Id) == Sound.ItemMetal ? 0.92f : 1.1f);
        }
        return worn;
    }

    /// <summary>Werkzeug in der Hand einmal abnutzen; meldet, wenn es zerbricht. Ein leeres Elektrowerkzeug ist keines mehr.</summary>
    private void WearSelected(PlayerSession s)
    {
        var stack = s.Inventory.SelectedStack;
        if (ItemRegistry.Tool(stack) is null || Panning.IsPan(stack.Id)) return; // die Holzpfanne nutzt sich nicht ab (Vintage Story)
        WearSlot(s, s.Inventory.Selected);
        SendInventory(s);
    }

    /// <summary>Was in diesem Feld des Inventars liegt, einmal abnutzen; meldet, wenn es zerbricht.</summary>
    private void WearSlot(PlayerSession s, int slot)
    {
        if (ItemRegistry.Get(s.Inventory[slot].Id).Durability > 0) s.Inventory.SetSlot(slot, WornBy(s, s.Inventory[slot]));
    }
}
