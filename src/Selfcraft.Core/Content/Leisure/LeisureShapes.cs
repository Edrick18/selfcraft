using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Wie sich Brunnenbecken, Glasbecken und Zündschnur des Pakets Leisure nach ihren Nachbarn richten.</summary>
public static class LeisureShapes
{
    /// <summary>Bits wie <see cref="Meshing.Models.ConnectSides"/>: +X, −X, +Y, −Y, +Z, −Z.</summary>
    public const int East = 1, West = 2, Up = 4, Down = 8, South = 16, North = 32, Around = East | West | South | North;

    /// <summary>Brunnen: Säule oder Düse steht im Becken; an der Ecke schräg gegenüber geht das Becken nicht weiter (vier Bits ab <see cref="Notch"/>, Reihenfolge <see cref="Corners"/>).</summary>
    public const int InPool = 64, Notch = 128;

    /// <summary>Werkstoff des Beckens um eine Säule oder Düse.</summary>
    public const int StuffShift = 11;

    public static readonly (int X, int Z, int Sides)[] Corners = [(1, 1, East | South), (1, -1, East | North), (-1, 1, West | South), (-1, -1, West | North)];

    /// <summary>Glasbecken: schräge Nachbarn über die zwölf Kanten, Bits ab hier.</summary>
    public const int EdgeShift = 6;

    /// <summary>Die zwölf Kanten eines Würfels als Paar von Seiten (Stellen in <see cref="Meshing.Models.ConnectSides"/>).</summary>
    public static readonly (int A, int B)[] Edges = [(0, 2), (0, 3), (1, 2), (1, 3), (4, 2), (4, 3), (5, 2), (5, 3), (0, 4), (0, 5), (1, 4), (1, 5)];

    private static bool Pooled(ushort id) => LeisureIds.IsBasin(id) || LeisureIds.IsColumn(id) || LeisureIds.IsNozzle(id);

    public static int Mask(ushort id, Func<int, int, int, ushort> near)
    {
        int mask = 0;
        var sides = Meshing.Models.ConnectSides;
        if (LeisureIds.IsTank(id))
        {
            for (int s = 0; s < 6; s++)
                if (near(sides[s].X, sides[s].Y, sides[s].Z) == id) mask |= 1 << s;
            for (int e = 0; e < Edges.Length; e++)
            {
                var (a, b) = (sides[Edges[e].A], sides[Edges[e].B]);
                if (near(a.X + b.X, a.Y + b.Y, a.Z + b.Z) == id) mask |= 1 << e + EdgeShift;
            }
            return mask;
        }
        if (LeisureIds.IsCord(id))
        {
            for (int s = 0; s < 6; s++)
                if (sides[s].Y == 0 && (Burns(near(sides[s].X, 0, sides[s].Z)) || LeisureIds.IsCord(near(sides[s].X, -1, sides[s].Z)) || LeisureIds.IsCord(near(sides[s].X, 1, sides[s].Z)))) mask |= 1 << s;
            return mask;
        }
        if (LeisureIds.IsSpout(id)) // ein Rohr in der Wand dahinter: die Platte deckt das ganze Loch
        {
            var (bx, bz) = Facings.Dir(LeisureIds.Facing(id));
            return near(bx, 0, bz) == BlockIds.WaterPipe ? Up : 0;
        }
        ushort above = near(0, 1, 0), below = near(0, -1, 0);
        if (LeisureIds.IsBowl(id)) return LeisureIds.IsColumn(above) ? Up : 0;
        if (LeisureIds.IsColumn(id))
            mask |= (LeisureIds.IsColumn(above) ? Up : 0) | (LeisureIds.IsColumn(below) ? Down : 0);
        bool pool = LeisureIds.IsBasin(id);
        for (int s = 0; s < 6 && !pool; s++)
            if (sides[s].Y == 0 && near(sides[s].X, 0, sides[s].Z) is var n && LeisureIds.IsBasin(n))
            {
                pool = true;
                mask |= LeisureIds.StuffOf(n) << StuffShift;
            }
        if (!pool) return mask;
        mask |= InPool;
        for (int s = 0; s < 6; s++)
            if (sides[s].Y == 0 && Pooled(near(sides[s].X, 0, sides[s].Z))) mask |= 1 << s;
        for (int c = 0; c < 4; c++)
            if ((mask & Corners[c].Sides) == Corners[c].Sides && !Pooled(near(Corners[c].X, 0, Corners[c].Z))) mask |= Notch << c;
        return mask;
    }

    /// <summary>Brennt die Zündschnur hierhin weiter: andere Schnur, Feuerwerk oder Bombe?</summary>
    public static bool Burns(ushort id) => LeisureIds.IsFirework(id) || Blasting.Bombs.Of(id) is not null;

    // ---------------- Wasser ----------------

    /// <summary>Anschlüsse am Wassernetz (PowerNet-Richtungen): Alle Teile geben es weiter, der Speier nur hinten, oben und unten, damit ein Rohr in der Wand genügt.</summary>
    public static int Ports(ushort id) => !LeisureIds.IsFountain(id) ? 0 : LeisureIds.PartOf(id) switch
    {
        FountainPart.Spout => 1 << PowerNet.FacingDir(LeisureIds.Facing(id)) | 1 << 2 | 1 << 3,
        FountainPart.Bowl => 1 << 2 | 1 << 3,
        FountainPart.Nozzle => 0b111011, // überall außer oben
        _ => 0b111111,
    };

    /// <summary>Liter je Minute: Nur Düse und Speier verbrauchen Wasser, der Rest gibt es weiter und läuft damit voll.</summary>
    public const double NozzleUse = 10, SpoutUse = 8;

    public static double Use(ushort id) => LeisureIds.IsNozzle(id) ? NozzleUse : LeisureIds.IsSpout(id) ? SpoutUse : 0;

    /// <summary>Höhe des Wassers im Becken, in der Schale und im Vogelbad (Pixel), und wie weit die Schale reicht.</summary>
    public const float BasinWater = 6.4f, BasinRim = 9, BowlWater = 9, BowlRadius = 9.4f, BathWater = 12.3f, BathRadius = 5.6f;

    /// <summary>Halbmesser der Schale: Trägt sie eine weitere Säule, ist sie die breite untere, sodass das Wasser der oberen in sie fällt.</summary>
    public static float BowlReach(int mask) => (mask & Up) != 0 ? 14.2f : BowlRadius;

    /// <summary>Mündung des Wasserspeiers vor der Wand (Pixel, Richtung 0) und der Düse über dem Boden.</summary>
    public const float SpoutOut = 8.2f, SpoutHeight = 7.3f, NozzleHeight = 9.4f;
}
