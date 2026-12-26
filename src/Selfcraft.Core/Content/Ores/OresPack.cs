namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Ores (6): Erze, Metalle, Gestein: Silber, Legierungen, Meteoreisen, neue Gesteine, Schamotte, Nahsuche. Baulisten: mechaniken.md G, items.md 8.1, 8.4–8.7, 8.11–8.13, 8.16–8.21. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class OresPack : ContentPack
{
    public override ContentId Id => ContentId.Ores;
}
