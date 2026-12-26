namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Blasting (8): Sprengen: Sprengpulver und Bomben. Baulisten: items.md 2.1, 2.2, mechaniken.md 1.11. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class BlastingPack : ContentPack
{
    public override ContentId Id => ContentId.Blasting;
}
