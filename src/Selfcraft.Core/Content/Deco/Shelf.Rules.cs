using System;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Bücherregal und Schriftrollenregal (Vintage Story: bookshelf, scrollrack). Gebaut sind beide mit dem Rücken nach Norden (z = 0) und der
/// Vorderseite nach +Z, dann in ihre Richtung gedreht. Der Inhalt steht Platz für Platz sichtbar darin (<c>Models.Shelf.cs</c>).
/// <para>
/// Bücherregal: vier Bauarten (eine oder zwei Reihen, mit oder ohne Mittelwand), je 8 px tief. Jede Reihe hat sieben Plätze von 2 px; wo die
/// Mittelwand steht, fällt der mittlere weg. Schriftrollenregal: ein schräges Gitter, 12 px tief, zwölf Fächer.
/// </para>
/// </summary>
public static class DecoShelf
{
    /// <summary>Vier Bauarten zu je vier Richtungen.</summary>
    public const ushort BookShelf0 = 19160;

    public const ushort ScrollRack0 = 19176;
    public const int Types = 4;

    public const int BookColumns = 7, BookPlaces = 2 * BookColumns;

    /// <summary>Tiefe in Pixeln (Vintage Story: 0,5 und 0,75 Block).</summary>
    public const int BookDepth = 8, RackDepth = 12;

    /// <summary>Mitten der Fächer im Gitter (x, y in Pixeln), wie in Vintage Story: vier ganze Rauten, acht halbe am Rand.</summary>
    public static readonly (float X, float Y)[] RackCells =
    [
        (4, 0), (12, 0), (0, 4), (8, 4), (16, 4), (4, 8), (12, 8), (0, 12), (8, 12), (16, 12), (4, 16), (12, 16),
    ];

    public static int RackPlaces => RackCells.Length;

    public static ushort BookShelf(int type) => (ushort)(BookShelf0 + type * 4);

    public static bool IsBookShelf(ushort id) => WoodVariants.Oak(id) is >= BookShelf0 and < ScrollRack0; // Regale gibt es in jedem Holz

    public static bool IsRack(ushort id) => WoodVariants.Oak(id) is >= ScrollRack0 and < ScrollRack0 + 4;

    public static bool Is(ushort id) => WoodVariants.Oak(id) is >= BookShelf0 and < ScrollRack0 + 4;

    public static int FacingOf(ushort id) => (WoodVariants.Oak(id) - BookShelf0) & 3;

    public static ushort BaseOf(ushort id) => (ushort)(id - FacingOf(id));

    /// <summary>0 eine Reihe, 1 eine Reihe mit Mittelwand, 2 zwei Reihen, 3 zwei Reihen mit Mittelwand.</summary>
    public static int TypeOf(ushort id) => (WoodVariants.Oak(id) - BookShelf0) / 4;

    public static bool TwoRows(int type) => type >= 2;

    public static bool Divided(int type) => (type & 1) == 1;

    /// <summary>Gibt es diesen Platz an diesem Regal?</summary>
    public static bool Enabled(ushort block, int slot)
    {
        if (IsRack(block)) return slot >= 0 && slot < RackPlaces;
        if (!IsBookShelf(block) || slot < 0 || slot >= BookPlaces) return false;
        int type = TypeOf(block), row = slot / BookColumns, column = slot % BookColumns;
        return (row == 0 || TwoRows(type)) && !(Divided(type) && column == BookColumns / 2);
    }

    /// <summary>Wie viele Plätze dieses Regal wirklich hat.</summary>
    public static int Room(ushort block)
    {
        int n = 0;
        for (int i = 0; i < (IsRack(block) ? RackPlaces : BookPlaces); i++)
            if (Enabled(block, i)) n++;
        return n;
    }

    /// <summary>Mitte eines Platzes im Bauplan (x quer, y hoch, in Pixeln).</summary>
    public static (float X, float Y) Middle(ushort block, int slot) => IsRack(block)
        ? RackCells[slot]
        : (2 + slot % BookColumns * 2, slot / BookColumns == 0 ? 4 : 11.75f);

    /// <summary>Was hinein darf: ins Bücherregal Bücher, ins Gitter Pergament und Karten.</summary>
    public static bool Fits(ContainerKind kind, ushort item) => kind switch
    {
        ContainerKind.BookShelf => WritingIds.IsBook(item),
        ContainerKind.ScrollRack => item is WritingIds.Parchment or ExploreIds.TreasureMap or ExploreIds.GliderPlan,
        _ => false,
    };

    /// <summary>Der Kasten, an den Körper und Blick stoßen (schon in die Richtung des Blocks gedreht).</summary>
    public static GateBox Box(ushort id)
    {
        byte depth = (byte)(IsRack(id) ? RackDepth : BookDepth), rest = (byte)(16 - depth);
        return FacingOf(id) switch
        {
            0 => new(0, 0, 0, 16, 16, depth),
            1 => new(rest, 0, 0, 16, 16, 16),
            2 => new(0, 0, rest, 16, 16, 16),
            _ => new(0, 0, 0, depth, 16, 16),
        };
    }

    /// <summary>Wohin der Blick im Bauplan zeigte: quer (0 links) und hoch, aus dem angezielten Punkt in der Welt.</summary>
    public static (float X, float Y) Aim(ushort block, PlaceSpot spot)
    {
        float x = spot.X + 0.5f, z = spot.Z + 0.5f;
        for (int i = 0; i < FacingOf(block); i++) (x, z) = (z, 16 - x);
        return (x, spot.Y + 0.5f);
    }

    /// <summary>Der nächste Platz zum Zielpunkt, für den <paramref name="wanted"/> gilt; -1, wenn keiner.</summary>
    public static int Nearest(ushort block, PlaceSpot spot, Func<int, bool> wanted)
    {
        var (x, y) = Aim(block, spot);
        int best = -1;
        float near = float.MaxValue;
        for (int i = 0; i < (IsRack(block) ? RackPlaces : BookPlaces); i++)
        {
            if (!Enabled(block, i) || !wanted(i)) continue;
            var (mx, my) = Middle(block, i);
            float d = (mx - x) * (mx - x) + (my - y) * (my - y);
            if (d < near) (best, near) = (i, d);
        }
        return best;
    }
}
