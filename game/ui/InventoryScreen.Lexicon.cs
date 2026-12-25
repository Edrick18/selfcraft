using System.Linq;
using Godot;

namespace Selfcraft.Game.Ui;

/// <summary>Teil des Inventarfensters: was das Lexikon (Taste H) darüber wissen muss.</summary>
public partial class InventoryScreen
{
    /// <summary>Gegenstand unter der Maus (0: keiner); die Taste H schlägt seine Seite auf.</summary>
    public ushort HoveredItem { get; private set; }

    /// <summary>Das Lexikon liegt darüber: kein Name unter der Maus, er schiene daneben durch.</summary>
    public bool Covered { get; set; }

    /// <summary>Probelauf: diese Mausstelle statt der echten (die echte Maus bleibt beim Nutzer); null = echte Maus.</summary>
    public Vector2? ProbeMouse { get; set; }

    /// <summary>Für den Probelauf: die Mitte eines Felds im eigenen Inventar.</summary>
    public Vector2 InventorySlotCenterForProbe(int slot) => _inv[slot].Panel.GetGlobalRect().GetCenter();

    /// <summary>Für den Probelauf: die Mitte eines sichtbaren Feldes mit diesem Gegenstand.</summary>
    public Vector2? SlotCenterForProbe(ushort item) =>
        AllSlots().FirstOrDefault(v => v.Panel.IsVisibleInTree() && StackOf(v).Id == item)?.Panel.GetGlobalRect().GetCenter();
}
