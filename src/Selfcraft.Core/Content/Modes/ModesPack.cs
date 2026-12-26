namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Modes (18): Welt und Modi: Kreativ und Zuschauen, Welteinstellungen, Lava, heiße Quellen, Blitzbrand. Baulisten: mechaniken.md K, items.md 13.1. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class ModesPack : ContentPack
{
    public override ContentId Id => ContentId.Modes;
}
