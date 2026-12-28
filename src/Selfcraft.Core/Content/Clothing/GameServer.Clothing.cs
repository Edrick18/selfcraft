using Selfcraft.Core.Items;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

/// <summary>
/// Paket Kleidung: Getragene Kleidung wird mit der Zeit fadenscheinig (voll abgenutzt nach <see cref="Garments.WearHours"/> Spielstunden)
/// und lässt sich mit dem Nähzeug flicken (Vintage Story). Die Kälteregeln des Körpers gehören nicht hierher.
/// </summary>
public sealed partial class GameServer
{
    private long _clothingHour = -1;

    /// <summary>
    /// Einmal je volle Spielstunde: Verschleiß allein aus der Uhr der Welt, ohne eigenen Stand. Ein vorgestellter Kalender zählt höchstens
    /// sechs Stunden. Er geht wie jeder Verschleiß durch <see cref="WornBy"/> (GameServer.Wear.cs): Dort gelten die Regeln der Welt.
    /// </summary>
    internal void ClothingTick()
    {
        if (_tickCount % TicksPerSecond != 0) return;
        long hour = (long)System.Math.Floor(_calendar.TotalDays * 24), from = _clothingHour;
        _clothingHour = hour;
        if (from < 0 || hour <= from) return;
        from = System.Math.Max(from, hour - 6);
        foreach (var s in _players.Values)
        {
            if (s.Dead) continue;
            bool changed = false;
            for (int i = 0; i < s.Armor.Length; i++)
            {
                var piece = s.Armor[i];
                if (piece.IsEmpty || !Garments.Is(piece.Id)) continue;
                double rate = Garments.PointsPerHour(piece);
                int points = (int)(System.Math.Floor(hour * rate) - System.Math.Floor(from * rate));
                if (points <= 0) continue;
                var worn = WornBy(s, piece, points);
                if (worn == piece) continue;
                s.Armor[i] = worn;
                changed = true;
            }
            if (changed) SendInventory(s);
        }
    }

    /// <summary>Nähzeug, Leinen oder Zwirn am Mauszeiger, Klick auf abgenutzte Kleidung (im Inventar oder am Körper): flicken statt tauschen.</summary>
    private bool TryMend(PlayerSession s, SlotArea area, int slot)
    {
        double share = s.Cursor.IsEmpty ? 0 : Garments.MendStrength(s.Cursor.Id);
        if (share <= 0 || slot < 0) return false;
        if (area == SlotArea.Inventory && slot < s.Inventory.Size && Garments.Mendable(s.Inventory[slot]))
            s.Inventory.SetSlot(slot, Garments.Mended(s.Inventory[slot], share));
        else if (area == SlotArea.Armor && slot < s.Armor.Length && Garments.Mendable(s.Armor[slot]))
            s.Armor[slot] = Garments.Mended(s.Armor[slot], share);
        else return false;
        s.Cursor = s.Cursor.Count > 1 ? s.Cursor with { Count = s.Cursor.Count - 1 } : ItemStack.Empty;
        return true;
    }
}
