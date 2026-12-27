using Selfcraft.Core.Items;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Wild frisst die Felder wie in Vintage Story (entities/animal/mammal, Futterart nibbleCrop): Hasen, Hirsche, Elche, Ziegen, Wildschweine und Wildschafe
/// jeden Alters gehen an junge Feldfrüchte, und die Pflanze ist dann weg. Jung sind wie dort bei Reis die ersten drei Stufen und beim Maniok die ersten
/// vier, bei den übrigen mit neun Stufen die ersten drei; unsere vierstufigen Sorten die ersten zwei. Zwiebeln, Ananas und Kürbis frisst keiner.
/// </summary>
public static class Nibbling
{
    /// <summary>So lange (Spielstunden) geht ein Tier danach an kein Beet (Vintage Story: 1 bis 4).</summary>
    public const double PauseMinHours = 1, PauseMaxHours = 4;

    /// <summary>So weit (Blöcke) findet es ein Beet, wie den Trog.</summary>
    public const double Range = Chickens.TroughRange;

    public static bool Eats(EntityKind kind) => kind is EntityKind.Hare or EntityKind.Deer or EntityKind.Goat or EntityKind.Pig or EntityKind.Sheep or EntityKind.Gazelle or EntityKind.Wapiti;

    /// <summary>So viele Stufen vom Säen an sind Futter.</summary>
    public static int YoungStages(CropDef crop) =>
        crop == Farming.Onion || crop == Farming.Pineapple || crop == Farming.Pumpkin ? 0 : crop == Farming.Cassava ? 4 : crop.Stages <= 4 ? 2 : 3;

    public static bool IsFood(ushort id) => Farming.CropOf(id) is { } crop && id - crop.FirstStage < YoungStages(crop);
}
