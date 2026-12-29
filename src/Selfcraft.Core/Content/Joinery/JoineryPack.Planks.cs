using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Alte Bretter (Vintage Story: „aged“ und „veryaged“, nur in Ruinen) und verbrannte Bretter (vier Sorten, beim Baustoffhändler, 16 Stück um 7).
/// Sie brennen wie Bretter, zählen in Rezepten aber nicht als Bretter.
/// </summary>
public sealed partial class JoineryPack
{
    private static readonly (ushort Id, string Key, string Name, int Tile)[] OldPlanks =
    [
        (JoineryIds.AgedPlanks, "planks_aged", "Alte Bretter", TileAged),
        (JoineryIds.VeryAgedPlanks, "planks_very_aged", "Uralte Bretter", TileVeryAged),
        (JoineryIds.ScorchedNarrowPlanks, "planks_scorched_narrow", "Angesengte schmale Bretter", TileScorchedNarrow),
        (JoineryIds.CharredNarrowPlanks, "planks_charred_narrow", "Verkohlte schmale Bretter", TileCharredNarrow),
        (JoineryIds.BlackenedPlanks, "planks_blackened", "Geschwärzte Bretter", TileBlackened),
        (JoineryIds.CharredPlanks, "planks_charred", "Verkohlte Bretter", TileCharred),
    ];

    private IEnumerable<BlockDef> PlankBlocks() => OldPlanks.Select(p =>
        new BlockDef(p.Id, p.Key, p.Name, RenderKind.Opaque, true, 1.2f, p.Id, Tile(p.Tile), Tile(p.Tile), Tile(p.Tile)) { Material = BlockMaterial.Wood });

    private static string? PlankSource(ushort id) => id switch
    {
        JoineryIds.AgedPlanks or JoineryIds.VeryAgedPlanks => "In alten Ruinen abbauen (nur dort zu finden)",
        >= JoineryIds.ScorchedNarrowPlanks and <= JoineryIds.CharredPlanks => "Beim Baustoffhändler kaufen (16 Stück)",
        _ => null,
    };
}
