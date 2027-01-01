using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Modes;

/// <summary>Alles, womit sich ein Bereich füllen lässt, und die Suche darin nach dem Namen.</summary>
public static class BuildMaterials
{
    private static ushort[]? _all;

    /// <summary>In der Reihenfolge des Kreativinventars, dahinter Wasser und Lava.</summary>
    public static IReadOnlyList<ushort> All => _all ??= [.. CreativeItems.All.Select(d => d.Id).Where(BuildRules.Fills).Concat([BlockIds.Water, ModeBlocks.Lava]).Distinct()];

    /// <summary>Der Block mit diesem Namen, sonst der mit dem kürzesten, der ihn enthält; deutsch oder englisch. Auch seine Kennung als Wort geht.</summary>
    public static ushort? Find(string name)
    {
        name = name.Trim();
        ushort? best = null;
        int length = int.MaxValue;
        foreach (ushort id in All)
        {
            var def = BlockRegistry.Get(id);
            if (def.Key.Equals(name, StringComparison.OrdinalIgnoreCase)) return id;
            foreach (string known in new[] { def.Name, Phrasebook.English.Say(def.Name) })
            {
                if (known.Equals(name, StringComparison.CurrentCultureIgnoreCase)) return id;
                if (known.Length < length && known.Contains(name, StringComparison.CurrentCultureIgnoreCase)) (best, length) = (id, known.Length);
            }
        }
        return best;
    }
}
