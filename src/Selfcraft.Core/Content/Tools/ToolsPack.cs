namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Tools (3): Werkzeuge: Schere, Schraubenschlüssel, Schleifstein, Brecheisen, Wurmgrunzstock. Baulisten: items.md 1.2–1.4, 1.8, mechaniken.md 1.22. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class ToolsPack : ContentPack
{
    public override ContentId Id => ContentId.Tools;
}
