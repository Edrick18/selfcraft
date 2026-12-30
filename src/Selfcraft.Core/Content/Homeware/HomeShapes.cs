using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Wie sich Geländer, Vorhang, Laden, Rautenteppich und Läufer nach ihren Nachbarn richten, und die Körper der Geländer.</summary>
public static class HomeShapes
{
    /// <summary>Hat ein Bild je Nachbarschaft (<see cref="Meshing.Models.Connected"/>).</summary>
    public static bool Joins(ushort id) => HomeIds.IsRailing(id) || HomeIds.IsCurtain(id) || HomeIds.IsShutter(id) || HomeIds.IsDiamond(id) || HomeIds.IsRunner(id);

    /// <summary>
    /// Vorhang und Laden: links und rechts (mit Blick auf die Wand), oben und unten geht es weiter. Beim offenen Laden heißen die ersten beiden: Dort ist an
    /// der Wand kein Platz für den Flügel.
    /// </summary>
    public const int Left = 1, Right = 2, Above = 4, Below = 8;

    /// <summary>Läufer: am Anfang (Norden, Westen) und am Ende geht er weiter.</summary>
    public const int Start = 1, End = 2;

    public static int Mask(ushort id, Func<int, int, int, ushort> near) =>
        HomeIds.IsRailing(id) ? RailingMask(id, near)
        : HomeIds.IsDiamond(id) ? RugMask(id, near)
        : HomeIds.IsRunner(id) ? RunnerMask(id, near)
        : HomeIds.IsCurtain(id) ? CurtainMask(id, near) : ShutterMask(id, near);

    /// <summary>Nur ein Bit je Seite und Ecke wie bei den einfarbigen Teppichen; Möbel darauf unterbrechen ihn nicht.</summary>
    private static int RugMask(ushort id, Func<int, int, int, ushort> near) => Decor.RugMask(id, near);

    private static int RunnerMask(ushort id, Func<int, int, int, ushort> near)
    {
        bool x = HomeIds.AlongX(id);
        return (Decor.RugAt(near, x ? -1 : 0, x ? 0 : -1) == id ? Start : 0) | (Decor.RugAt(near, x ? 1 : 0, x ? 0 : 1) == id ? End : 0);
    }

    private static int CurtainMask(ushort id, Func<int, int, int, ushort> near)
    {
        var (rx, rz) = Facings.Dir(HomeIds.Facing(id) + 1);
        return (near(-rx, 0, -rz) == id ? Left : 0) | (near(rx, 0, rz) == id ? Right : 0) | (near(0, 1, 0) == id ? Above : 0) | (near(0, -1, 0) == id ? Below : 0);
    }

    private static int ShutterMask(ushort id, Func<int, int, int, ushort> near)
    {
        var (rx, rz) = Facings.Dir(HomeIds.Facing(id) + 1);
        int mask = (near(0, 1, 0) == id ? Above : 0) | (near(0, -1, 0) == id ? Below : 0);
        if (!HomeIds.IsShutterOpen(id)) return mask;
        return mask | (Free(near(-rx, 0, -rz)) ? 0 : Left) | (Free(near(rx, 0, rz)) ? 0 : Right);

        // zwei Fenster mit einem Block dazwischen: die schmalen Flügel beider treffen sich in der Mitte
        static bool Free(ushort other) => BlockRegistry.Get(other).Replaceable || other == BlockIds.Air || BlockRegistry.Get(other).Render == RenderKind.Plant;
    }

    /// <summary>
    /// Welches Stück Bildteppich unter dem Block an dieser Stelle läge: Steht ein Möbel auf einem großen Teppich, liegt der Rest ringsum, und seine Zellen
    /// nennen das fehlende. 0, wenn keines.
    /// </summary>
    public static ushort CarpetUnder(Func<int, int, int, ushort> near)
    {
        for (int f = 0; f < 4; f++)
        {
            var (x, z) = Facings.Dir(f);
            ushort beside = near(x, 0, z);
            if (!HomeIds.IsCarpet(beside)) continue;
            foreach (var (at, id) in Carpets.Group(new BlockPos(x, 0, z), beside))
                if (at == new BlockPos(0, 0, 0)) return id;
        }
        return 0;
    }

    // ---------------- Geländer ----------------

    /// <summary>
    /// Bits 0–7: je Seite (Norden, Osten, Süden, Westen) zwei, ob das Geländer am westlichen oder nördlichen und am östlichen oder südlichen Ende weiterläuft.
    /// Bits 8–10: über einer Treppe ihre Richtung bergauf + 1. Die Seiten längs der Treppe laufen dann schräg.
    /// </summary>
    public static int RailingMask(ushort id, Func<int, int, int, ushort> near)
    {
        int stuff = HomeIds.RailingStuff(id), sides = HomeIds.RailingSides(id), up = Climb(near(0, -1, 0)), mask = up + 1 << 8;
        for (int s = 0; s < 4; s++)
        {
            if ((sides >> s & 1) == 0) continue;
            for (int end = 0; end < 2; end++)
                if (Runs(s, (s & 1) == 0 ? end == 0 ? 3 : 1 : end == 0 ? 0 : 2)) mask |= 1 << 2 * s + end;
        }
        return mask;

        bool Has(int side, int dx, int dy, int dz) => near(dx, dy, dz) is var other && HomeIds.IsRailing(other) && HomeIds.RailingStuff(other) == stuff && (HomeIds.RailingSides(other) >> side & 1) != 0;

        bool Runs(int side, int way)
        {
            var (x, z) = Facings.Dir(way);
            if (Slopes(up, side))
            {
                if (way != up) return Has(side, x, -1, z);               // bergab: die nächste Stufe oder der Boden davor
                if (Climb(near(x, 0, z)) == up) return Has(side, x, 1, z); // bergauf: die nächste Stufe
                return Has(side, x, 0, z) && !Slopes(Climb(near(x, -1, z)), side);
            }
            int next = Climb(near(x, 0, z));
            if (next == way && Has(side, x, 1, z)) return true;           // eine Treppe beginnt hier
            int below = Climb(near(x, -1, z));
            return Has(side, x, 0, z) && (!Slopes(below, side) || below == (way + 2 & 3)); // eben weiter, oder von unten kommt eine Treppe an
        }
    }

    /// <summary>Richtung bergauf einer stehenden Treppe, sonst −1.</summary>
    public static int Climb(ushort below) => Shapes.IsStair(below) && !Shapes.UpsideDown(below) ? Shapes.Facing(below) : -1;

    /// <summary>Läuft das Geländer an dieser Seite über der Treppe schräg?</summary>
    public static bool Slopes(int climb, int side) => climb >= 0 && (climb ^ side) % 2 != 0;

    /// <summary>Dicke des Körpers (Pixel).</summary>
    private const byte Thick = 2;

    /// <summary>Körper und Umriss: je Seite eine dünne Wand, über einer Treppe zwei Stufen.</summary>
    public static IReadOnlyList<GateBox> Boxes(IBlockAccess world, BlockPos p, ushort id) => BoxesOf(id, Climb(world.GetBlock(p.X, p.Y - 1, p.Z)));

    public static IReadOnlyList<GateBox> BoxesOf(ushort id, int climb)
    {
        int sides = HomeIds.RailingSides(id);
        var list = new List<GateBox>();
        for (int s = 0; s < 4; s++)
        {
            if ((sides >> s & 1) == 0) continue;
            if (!Slopes(climb, s)) { list.Add(Wall(s, 0, 16, 16)); continue; }
            bool low = climb is 1 or 2; // bergauf nach Osten oder Süden: die niedrige Hälfte liegt bei 0
            list.Add(Wall(s, 0, 8, low ? (byte)7 : (byte)15));
            list.Add(Wall(s, 8, 16, low ? (byte)15 : (byte)7));
        }
        return list;

        static GateBox Wall(int side, byte from, byte to, byte high) => side switch
        {
            0 => new(from, 0, 0, to, high, Thick), 1 => new(16 - Thick, 0, from, 16, high, to), 2 => new(from, 0, 16 - Thick, to, high, 16), _ => new(0, 0, from, Thick, high, to),
        };
    }

    /// <summary>
    /// An welche Kante es kommt: an die nächste, wenn dicht an einer gezielt wurde (oder eine Seitenfläche angeklickt ist), sonst an die in Blickrichtung.
    /// </summary>
    public static int SideFor(PlaceSpot spot, int look, byte face)
    {
        ReadOnlySpan<int> far = [spot.Z, 15 - spot.X, 15 - spot.Z, spot.X];
        int best = look & 3;
        for (int s = 0; s < 4; s++) if (far[s] < far[best]) best = s;
        return far[best] < 6 || face is 0 or 1 or 4 or 5 ? best : look & 3;
    }
}
