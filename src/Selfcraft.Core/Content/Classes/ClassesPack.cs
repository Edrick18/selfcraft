namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Classes (17): gesperrt. Hier standen die Figurenklassen, sie sind wieder ausgebaut (Protokoll 111). Die Hülle bleibt, weil
/// <see cref="ContentId"/> nie umnummeriert wird; kein neues Paket bekommt die Nummer (docs/BEREICHE.md). In ihrem Blockbereich liegen
/// nur Blöcke des Kerns: die Windrotoren mit mehr Segelsätzen.
/// </summary>
public sealed class ClassesPack : ContentPack
{
    public override ContentId Id => ContentId.Classes;

    public override IEnumerable<World.BlockDef> Blocks() => World.BlockRegistry.SailSetBlocks();
}
