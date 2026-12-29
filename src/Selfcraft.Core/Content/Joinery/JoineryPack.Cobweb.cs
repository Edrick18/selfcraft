using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Spinnennetz: in Höhlen und Ruinen, mit der Hand abzunehmen und wieder aufzuhängen.</summary>
public sealed partial class JoineryPack
{
    private static BlockDef CobwebBlock() =>
        new(JoineryIds.Cobweb, "cobweb", "Spinnennetz", RenderKind.Plant, false, 0.5f, JoineryIds.Cobweb, Tile(TileCobweb), Tile(TileCobweb), Tile(TileCobweb))
        {
            Replaceable = true, Material = BlockMaterial.Plant,
        };

    private static string? CobwebSource(ushort id) => id == JoineryIds.Cobweb
        ? "In Höhlen unter der Decke und in den Winkeln alter Ruinen abnehmen; wer hindurchläuft, kommt nur mit einem Viertel Tempo voran" : null;
}
