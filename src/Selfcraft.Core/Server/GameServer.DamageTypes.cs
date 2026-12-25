using Selfcraft.Core.Items;

namespace Selfcraft.Core.Server;

/// <summary>Rüstungs-Baukasten Schritt 3: Hilfen für Tests der Schadensarten.</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Für Tests: dem Spieler ein zusammengebautes Rüstungsstück aus diesen Teilen anziehen (die Teile kommen ins Buch der Stücke,
    /// das Feld der Zone wird ersetzt).
    /// </summary>
    public void SetArmorBuildForTest(string name, ArmorPiece zone, params ItemStack[] parts) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is not { } s) return;
        s.Armor[(int)zone] = NewArmorPiece(zone, parts);
        SendInventory(s);
    });
}
