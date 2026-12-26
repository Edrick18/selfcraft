namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Clothing (9): Kleidung und Rüstung: Hände, Überzieher, Schulter, Gesicht, Bärenfell, Holzrüstung, Zustand. Baulisten: items.md 3.1, 3.2, 4.1–4.4, mechaniken.md 2.4. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class ClothingPack : ContentPack
{
    public override ContentId Id => ContentId.Clothing;
}
