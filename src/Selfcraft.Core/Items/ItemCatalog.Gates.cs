using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Kurztexte der Falltüren, Hubtore (<see cref="Gates"/>) und großen Holztore (<see cref="BigGates"/>); die Zauntore stehen in ItemCatalog.Fences.cs.</summary>
public static partial class ItemCatalog
{
    private static string GateHelp(ushort id) => Gates.ItemOf(id) switch
    {
        BlockIds.WoodHatch => "Luke für Keller und Dachboden: zu steht man darauf, offen klettert man über eine Leiter hindurch. Braucht keinen Halt. Rechtsklick öffnet und schließt sie",
        BlockIds.IronHatch => "Schwere Luke aus genieteten Platten, sonst wie die Falltür aus Holz: Rechtsklick öffnet und schließt sie, eine Leiter führt hindurch",
        BlockIds.Portcullis => $"Tor aus Balken und Eisen, das nach oben gezogen wird. Blöcke nebeneinander und übereinander bilden ein Tor, bis {Gates.MaxWidth} breit und {Gates.MaxHeight} hoch. "
            + "Man sieht hindurch, einen Raum schließt es nicht ab",
        BlockIds.RollGate => $"Tor aus Stahllamellen, das sich oben in einen Kasten rollt. Blöcke nebeneinander und übereinander bilden ein Tor, bis {Gates.MaxWidth} breit und {Gates.MaxHeight} hoch. "
            + "Schließt einen Raum ab wie eine Tür",
        Content.JoineryIds.BarHatch => "Luke aus Stäben: lässt Blick, Regen und Luft durch, sonst wie die eiserne Falltür. Rechtsklick öffnet und schließt sie, eine Leiter führt hindurch",
        _ => "",
    };

    private static string BigGateHelp(ushort id) => (BigGates.IsHinge(id) ? BigGates.SizeOf(id) : GateSize.Square) switch
    {
        GateSize.Tall => "Schmales Tor, 1 Block breit und 3 hoch. Rechtsklick öffnet und schließt es. Braucht zum Setzen festen Boden. Zwei gleiche nebeneinander werden ein Doppeltor",
        GateSize.Square => BigGateText(2),
        GateSize.Barn => BigGateText(3),
        _ => BigGateText(4),
    };

    private static string BigGateText(int height) =>
        $"Großes Holztor aus einem Flügel, 2 Blöcke breit und {height} hoch. Offen ragt es an der Angelseite einen Block nach vorn, dieser Platz muss zum Öffnen frei sein. "
        + "Abbauen an jeder Stelle nimmt das ganze Tor mit. Braucht zum Setzen festen Boden. Zwei gleiche nebeneinander werden ein Doppeltor";
}
