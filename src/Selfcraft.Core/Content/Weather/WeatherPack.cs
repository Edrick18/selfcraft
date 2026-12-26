namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Weather (10): Wetter und Wege: Nässe, Schneeschichten, Schneeschaufel, Wege. Baulisten: mechaniken.md E, items.md 1.9. Bereiche in docs/BEREICHE.md.
/// Noch leer: Was das Paket braucht, überschreibt es hier (<see cref="ContentPack"/>), Ausführliches kommt in eigene Dateien in diesem Ordner.
/// </summary>
public sealed class WeatherPack : ContentPack
{
    public override ContentId Id => ContentId.Weather;
}
