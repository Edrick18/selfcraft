namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Chests (11): Lager: große Truhe, Kiste, Krug, Formenständer. Baulisten: items.md 9.1–9.4. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class ChestsPack : ContentPack
{
    public override ContentId Id => ContentId.Chests;
}
