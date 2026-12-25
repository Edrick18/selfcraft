using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Leitern (<see cref="Ladders"/>), nach Norden an die Wand gebaut (z 0 bis 2) und mit ihrer Richtung gedreht. Alle haben vier Sprossen im
/// Abstand von vier Pixeln, damit übereinander gesetzte Stücke nahtlos eine Leiter ergeben.
/// </summary>
public static partial class Models
{
    /// <summary>Unterkante der Sprossen in einem Block (Pixel); der Abstand setzt sich über die Blockgrenze fort.</summary>
    private static readonly float[] RungHeights = [1.5f, 5.5f, 9.5f, 13.5f];

    private static ModelBox[] Ladder(ushort block)
    {
        var parts = new List<ModelBox>();
        switch (Ladders.KindOf(block))
        {
            case LadderKind.Stick: StickLadderShape(parts); break;
            case LadderKind.Wood: WoodLadderShape(parts); break;
            case LadderKind.Rope: RopeLadderShape(parts); break;
            default: IronLadderShape(parts); break;
        }
        return TurnBoxes(Ladders.Facing(block), parts);
    }

    /// <summary>Als Gegenstand steht die Leiter in der Mitte statt an der Wand, in jeder Richtung mit der Ansicht nach Süden.</summary>
    private static ModelBox[] LadderItem(ushort id) =>
        Ladder(Ladders.ItemOf(Ladders.KindOf(id))).Select(b => b with { Z0 = b.Z0 + 7, Z1 = b.Z1 + 7, Oz = b.Oz + 7 }).ToArray();

    /// <summary>Zwei Stangen mit Rinde, dünne Stöcke als Sprossen, an jedem Knoten mit Schnur umwickelt.</summary>
    private static void StickLadderShape(List<ModelBox> parts)
    {
        int bark = BlockRegistry.TileLogSide, cord = BlockRegistry.TileRope, end = BlockRegistry.TileLogTop; // Seilstoff: die Zwirn-Kachel ist ein Bild mit Löchern
        parts.Add(new(3, 0, 0.4f, 4.6f, 16, 2, bark, end));
        parts.Add(new(11.4f, 0, 0.4f, 13, 16, 2, bark, end));
        for (int i = 0; i < RungHeights.Length; i++)
        {
            float y = RungHeights[i];
            float left = i % 2 == 0 ? 1.8f : 2.3f, right = i % 2 == 0 ? 13.6f : 14.2f; // ungleich lange Stöcke
            parts.Add(new(left, y, 1.2f, right, y + 1.2f, 2.4f, bark, end));
            parts.Add(new(2.8f, y - 0.3f, 0.2f, 4.8f, y + 1.5f, 2.6f, cord));
            parts.Add(new(11.2f, y - 0.3f, 0.2f, 13.2f, y + 1.5f, 2.6f, cord));
        }
    }

    /// <summary>Gesägte Holme mit eingelassenen Brettsprossen und Holznägeln.</summary>
    private static void WoodLadderShape(List<ModelBox> parts)
    {
        int up = BlockRegistry.TileTransOakUp, across = BlockRegistry.TileTransOak, end = BlockRegistry.TileTransOakEnd,
            peg = BlockRegistry.TileTransHard;
        parts.Add(new(2.5f, 0, 0, 4.5f, 16, 1.8f, up, end));
        parts.Add(new(11.5f, 0, 0, 13.5f, 16, 1.8f, up, end));
        foreach (float y in RungHeights)
        {
            parts.Add(new(4.5f, y, 0.4f, 11.5f, y + 1.6f, 2, across, end));
            parts.Add(new(3, y + 0.3f, 1.8f, 4, y + 1.3f, 2.2f, peg));
            parts.Add(new(12, y + 0.3f, 1.8f, 13, y + 1.3f, 2.2f, peg));
        }
    }

    /// <summary>Zwei Seile mit Knoten, dazwischen runde Holzsprossen, die außen etwas überstehen.</summary>
    private static void RopeLadderShape(List<ModelBox> parts)
    {
        int rope = BlockRegistry.TileRope, rung = BlockRegistry.TileTransOak, end = BlockRegistry.TileTransOakEnd;
        parts.Add(new(3.5f, 0, 0.5f, 4.7f, 16, 1.7f, rope));
        parts.Add(new(11.3f, 0, 0.5f, 12.5f, 16, 1.7f, rope));
        foreach (float y in RungHeights)
        {
            parts.Add(new(2.2f, y, 0.8f, 13.8f, y + 1.3f, 2.2f, rung, end));
            parts.Add(new(3.1f, y - 0.7f, 0.2f, 5.1f, y + 0.1f, 2.4f, rope)); // Knoten unter der Sprosse
            parts.Add(new(10.9f, y - 0.7f, 0.2f, 12.9f, y + 0.1f, 2.4f, rope));
        }
    }

    /// <summary>Flacheisen mit Rundeisen als Sprossen, mit Winkeln an der Wand verankert.</summary>
    private static void IronLadderShape(List<ModelBox> parts)
    {
        int iron = BlockRegistry.TileRotorWrought, brass = BlockRegistry.TileTransIron;
        parts.Add(new(3, 0, 0.8f, 4.2f, 16, 2, iron));
        parts.Add(new(11.8f, 0, 0.8f, 13, 16, 2, iron));
        foreach (float y in RungHeights)
            parts.Add(new(4.2f, y, 1, 11.8f, y + 1, 1.9f, brass));
        foreach (float y in new[] { 3.5f, 11.5f })
        {
            parts.Add(new(3.2f, y, 0, 4, y + 1, 0.8f, iron));
            parts.Add(new(12, y, 0, 12.8f, y + 1, 0.8f, iron));
        }
    }
}
