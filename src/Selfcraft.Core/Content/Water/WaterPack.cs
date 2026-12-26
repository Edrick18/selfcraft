namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Water (4): Wasser und Acker: Wasser versetzen, Gießkanne, Wild frisst die Felder. Baulisten: mechaniken.md C, items.md 1.1. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class WaterPack : ContentPack
{
    public override ContentId Id => ContentId.Water;
}
