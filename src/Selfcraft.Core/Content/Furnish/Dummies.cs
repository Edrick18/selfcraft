using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was die Schneiderpuppe trägt: je Feld von <see cref="ArmorRules"/> ein Platz, jedes Teil der Puppe hat nur seine.</summary>
public static class Dummies
{
    private static readonly int[] OnHead = [World.Outfit.HeadlampSlot, Garments.FaceSlot, 0, 3], OnLegs = [2, 5, 6];

    /// <summary>Welche Felder dieses Teil hat, das Äußere zuerst.</summary>
    public static int[] Slots(DummyPart part) => part switch
    {
        DummyPart.Head => OnHead,
        DummyPart.Legs => OnLegs,
        DummyPart.Torso => [Garments.ShoulderSlot, Garments.CoatSlot, 1, DecoJewels.NeckSlot, Wardrobe.EmblemSlot, Wardrobe.WaistSlot, DecoJewels.WristSlot, Garments.HandsSlot, 4],
        _ => [.. Slots(DummyPart.Head), .. Slots(DummyPart.Torso), .. Slots(DummyPart.Legs)],
    };

    /// <summary>In dieses Feld kommt das Ding an dieser Puppe, −1, wenn sie es nicht trägt.</summary>
    public static int SlotFor(DummyPart part, ushort item) => ArmorRules.SlotOf(item) is var slot && slot >= 0 && Slots(part).Contains(slot) ? slot : -1;

    /// <summary>Höhe (Blöcke über den Füßen) der Stelle, an der das Feld an der Figur sitzt.</summary>
    private static double HeightOf(int slot) => slot switch
    {
        World.Outfit.HeadlampSlot => 1.8,
        0 or 3 => 1.75,
        Garments.FaceSlot => 1.65,
        DecoJewels.NeckSlot => 1.42,
        Garments.ShoulderSlot => 1.35,
        Wardrobe.EmblemSlot => 1.28,
        1 or 4 or Garments.CoatSlot => 1.15,
        Wardrobe.WaistSlot => 0.95,
        Garments.HandsSlot or DecoJewels.WristSlot => 0.75,
        2 or 5 => 0.5,
        _ => 0.08,
    };

    /// <summary>Welches Stück die leere Hand nimmt: das, dessen Stelle dem Blick am nächsten ist, bei gleicher Höhe das äußere. −1, wenn nichts daran ist.</summary>
    /// <param name="y">Wohin der Spieler zeigt, in Pixeln über dem unteren Rand der Puppe.</param>
    public static int Aimed(DummyPart part, IReadOnlyList<ItemStack> worn, double y)
    {
        double at = (y - Meshing.Models.DummyLift(part)) / 16;
        return Slots(part).Where(i => !worn[i].IsEmpty).OrderBy(i => System.Math.Abs(HeightOf(i) - at)).DefaultIfEmpty(-1).First();
    }
}
