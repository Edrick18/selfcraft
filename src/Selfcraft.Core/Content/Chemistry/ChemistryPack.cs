namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Chemistry (7): Chromleder und Chemie: Schwefelsäure, robustes Leder, Borax, Alaun, gesalzene Häute. Baulisten: items.md 8.2, 8.3, 8.14, 8.15, mechaniken.md 2.9. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class ChemistryPack : ContentPack
{
    public override ContentId Id => ContentId.Chemistry;
}
