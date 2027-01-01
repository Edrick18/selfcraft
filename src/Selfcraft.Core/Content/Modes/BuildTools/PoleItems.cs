using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Content.Modes;

/// <summary>Der Fluchtstab: das Werkzeug zum Auswählen und Bauen ganzer Bereiche. Bereich 23700–23749 (docs/BEREICHE.md), er gehört zum Paket Modes.</summary>
public static class PoleItems
{
    public const ushort FirstItem = 23700, EndItem = 23750;

    public const ushort Pole = FirstItem;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static IEnumerable<ItemDef> Defs() => [new(Pole, "ranging_pole", "Fluchtstab", ContentPacks.Of(ContentId.Modes).FirstTile + ModeBlocks.TilePoleIcon)];
}
