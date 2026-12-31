namespace Selfcraft.Core.World;

/// <summary>
/// Was am schattigen Grund der Einsturztrichter wächst (<c>TerrainGenerator.Sinkholes.cs</c>): Frauenhaarfarn und Mondviole. Beide nimmt man mit, setzt sie im Garten oder stellt sie
/// in einen Topf. Texte und Kacheln stehen beim Paket Flora. Blöcke 51800–51999, vergeben bis 51801.
/// </summary>
public static class SinkPlants
{
    public const ushort First = 51800, Maidenhair = First, Honesty = First + 1, End = Honesty + 1;

    public static bool Is(ushort id) => id is >= First and < End;

    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        BlockDef Plant(ushort id, string key, string name, int tile) =>
            new(id, key, name, RenderKind.Plant, false, 0.05f, id, tile, tile, tile) { NeedsSupport = true, Replaceable = true, Material = BlockMaterial.Plant };
        int first = BlockRegistry.TileContent0 + Content.ContentPacks.TileOffset(Content.ContentId.Flora) + Content.FloraArt.Sink0;
        return
        [
            .. all, .. Enumerable.Repeat(gap, First - all.Length),
            Plant(Maidenhair, "sink_maidenhair", "Frauenhaarfarn", first),
            Plant(Honesty, "sink_honesty", "Mondviole", first + 1),
        ];
    }

    public static string? Help(ushort id) => id switch
    {
        Maidenhair => "Am Grund großer Einsturztrichter, wo es schattig und feucht ist; für Garten und Topf",
        Honesty => "Am Grund großer Einsturztrichter, in blassvioletten Flecken zwischen den Farnen; für Garten und Topf",
        _ => null,
    };
}
