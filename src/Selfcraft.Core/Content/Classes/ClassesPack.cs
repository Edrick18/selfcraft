namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Classes (17): leer und gesperrt. Hier standen die Figurenklassen, sie sind wieder ausgebaut (Protokoll 111). Die Hülle bleibt, weil
/// <see cref="ContentId"/> nie umnummeriert wird; die Bereiche bekommt kein anderes Paket (docs/BEREICHE.md).
/// </summary>
public sealed class ClassesPack : ContentPack
{
    public override ContentId Id => ContentId.Classes;
}
