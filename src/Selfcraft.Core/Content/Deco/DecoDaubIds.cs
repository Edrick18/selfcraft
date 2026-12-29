using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die elf Farben des Lehmputzes von Vintage Story.</summary>
public enum DaubColor { Ash, Blue, Brown, BrownGolden, BrownLight, BrownWeathered, Green, Orange, Pink, Tan, Yellow }

/// <summary>
/// Farbiger Lehmputz als ganzer Block: Kennungen ab 19186 (in der Reihenfolge von <see cref="DaubColor"/>) und das Färben im Fass. Die Grundfarben
/// entstehen aus Erde, Trockengras, Gestein und Ton (DecoPack.Daub.cs); Blau und Rosa gibt es nur aus dem Fass.
/// </summary>
public static class DecoDaubIds
{
    public const ushort BlockBase = BlockIds.ContentFrom + (int)ContentId.Deco * ContentPacks.BlocksPerPack + 186;

    public const int Colors = 11;

    public static ushort Of(DaubColor color) => (ushort)(BlockBase + (int)color);

    public static readonly ushort[] All = [.. Enumerable.Range(0, Colors).Select(k => (ushort)(BlockBase + k))];

    public static bool Is(ushort id) => id >= BlockBase && id < BlockBase + Colors;

    /// <summary>Vintage Story: ein Liter Farbe färbt zehn, vier Stunden im Fass.</summary>
    public const int PerLiter = 10, DyeHours = 4;

    /// <summary>Vintage Story: die hellen Töne, aus denen gefärbt wird; für Blau taugt auch der verwitterte.</summary>
    public static readonly DaubColor[] Light = [DaubColor.Ash, DaubColor.BrownGolden, DaubColor.BrownLight, DaubColor.Tan];

    public static IEnumerable<Barrels.Recipe> BarrelRecipes()
    {
        (ushort Bath, DaubColor Color)[] dyes =
        [
            (ItemIds.DyeBathOf(Dye.Blue), DaubColor.Blue), (ItemIds.DyeBathOf(Dye.Green), DaubColor.Green), (ItemIds.DyeBathOf(Dye.Orange), DaubColor.Orange),
            (ItemIds.DyeBathOf(Dye.Yellow), DaubColor.Yellow), (GlazeIds.PinkBath, DaubColor.Pink),
        ];
        foreach (var (bath, color) in dyes)
            foreach (var from in color == DaubColor.Blue ? [.. Light, DaubColor.BrownWeathered] : Light)
                yield return new Barrels.Recipe(bath, Of(from), PerLiter, 0, Of(color), PerLiter, 1, DyeHours);
    }
}
