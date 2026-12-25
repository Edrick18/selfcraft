using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Bauen und Einrichten, Gruppe „Farben“ (<see cref="Dyes"/>).</summary>
public static partial class Models
{
    /// <summary>Form in der Hand, am Boden und im Fach, wenn sie anders ist als der Block.</summary>
    private static IReadOnlyList<ModelBox>? DyesItem(ushort id) => DyeItems.KindOf(id) switch
    {
        DyeItemKind.Paint => Separate(DyeBowl(DyeItems.DyeIn(id))),
        // derselbe Ballen wie beim ungefärbten Leinen
        DyeItemKind.Linen => Separate(MfFit(MfLinenRoll(Dyes.TileOf(Dyes.TileCloth0, DyeItems.DyeIn(id)), Dyes.TileOf(Dyes.TileHem0, DyeItems.DyeIn(id))), 10)),
        DyeItemKind.Bath => Separate(DropForm(id)),
        DyeItemKind.Bucket => Separate(BucketForm(id)),
        _ => null,
    };

    /// <summary>Flaches Schälchen aus hellem Ton, bis unter den Rand voll Farbe; vorn und rechts ist etwas über den Rand gelaufen, darin liegt ein Rührholz.</summary>
    private static List<ModelBox> DyeBowl(Dye dye)
    {
        int clay = Dyes.TileOf(Dyes.TileBowl), paint = Dyes.TileOf(Dyes.TilePaint0, dye);
        var list = new List<ModelBox>();
        Octa(list, 2.4f, 5.5f, 6.3f, clay);
        Octa(list, 3.7f, 6.3f, 7.4f, clay);
        Ring(list, 4.6f, 0.8f, 7.2f, 8.8f, clay, clay);
        Octa(list, 3.95f, 6.9f, 8.2f, paint);
        // übergelaufen: ein Tropfen über den Rand vorn, zwei rechts
        list.Add(new(6.9f, 7.3f, 11.7f, 7.8f, 8.95f, 12.75f, paint));
        list.Add(new(7.8f, 8.1f, 11.7f, 8.4f, 8.9f, 12.7f, paint));
        list.Add(new(11.7f, 7.0f, 8.3f, 12.75f, 8.95f, 9.1f, paint));
        // Rührholz: ein Ende in der Farbe, das andere über dem Rand hinten links
        list.Add(new(1.6f, 8.1f, 6.6f, 8.6f, 8.9f, 7.4f, BlockRegistry.TileToolWood, BlockRegistry.TileWoodEnd, RotY: -24, RotZ: -17, Ox: 7.6f, Oy: 8.4f, Oz: 7.0f, Grain: 0));
        return list;
    }
}
