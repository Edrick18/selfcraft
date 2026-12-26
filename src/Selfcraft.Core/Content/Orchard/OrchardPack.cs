namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Orchard (5): Obstgarten: Obstbäume, Stecklinge, Veredeln, Oliven. Baulisten: mechaniken.md D, items.md 5.1, 5.2, 6.1. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class OrchardPack : ContentPack
{
    public override ContentId Id => ContentId.Orchard;
}
