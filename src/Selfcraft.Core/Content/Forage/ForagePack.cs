namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Forage (12): Käse, Insekten, Bambus. Baulisten: items.md 5.3–5.6. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class ForagePack : ContentPack
{
    public override ContentId Id => ContentId.Forage;
}
