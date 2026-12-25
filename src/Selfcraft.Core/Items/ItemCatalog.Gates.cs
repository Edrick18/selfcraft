using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Kurztexte der Falltüren und Tore (<see cref="Gates"/>).</summary>
public static partial class ItemCatalog
{
    private static string GateHelp(ushort id) => Gates.ItemOf(id) switch
    {
        BlockIds.WoodHatch => "Luke für Keller und Dachboden: zu steht man darauf, offen klettert man über eine Leiter hindurch. Braucht keinen Halt. Rechtsklick öffnet und schließt sie",
        BlockIds.IronHatch => "Schwere Luke aus genieteten Platten, sonst wie die Falltür aus Holz: Rechtsklick öffnet und schließt sie, eine Leiter führt hindurch",
        BlockIds.FenceGate => "Tor im Flechtzaun: Geschlossen hält es Tiere so sicher auf wie der Zaun. Rechtsklick öffnet und schließt es",
        BlockIds.Portcullis => $"Tor aus Balken und Eisen, das nach oben gezogen wird. Blöcke nebeneinander und übereinander bilden ein Tor, bis {Gates.MaxWidth} breit und {Gates.MaxHeight} hoch. "
            + "Man sieht hindurch, einen Raum schließt es nicht ab",
        BlockIds.RollGate => $"Tor aus Stahllamellen, das sich oben in einen Kasten rollt. Blöcke nebeneinander und übereinander bilden ein Tor, bis {Gates.MaxWidth} breit und {Gates.MaxHeight} hoch. "
            + "Schließt einen Raum ab wie eine Tür",
        _ => "",
    };
}
