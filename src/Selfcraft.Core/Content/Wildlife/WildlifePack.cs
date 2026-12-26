namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Wildlife (2): Tierarten: Fuchs, Waschbär, Hyäne, Gazelle, Wapiti. Baulisten: mechaniken.md L. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class WildlifePack : ContentPack
{
    public override ContentId Id => ContentId.Wildlife;
}
