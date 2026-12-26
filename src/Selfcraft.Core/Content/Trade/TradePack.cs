namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Trade (0): Handel: Händler, Münzen, Auktionshaus, Schatzkarten. Baulisten: mechaniken.md A, items.md 14.1. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class TradePack : ContentPack
{
    public override ContentId Id => ContentId.Trade;
}
