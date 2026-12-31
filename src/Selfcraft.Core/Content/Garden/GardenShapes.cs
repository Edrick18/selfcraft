using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Wie sich Jalousien, Hecken, Rankgitter, Pergolen, Rinnen, Bänke und Tische des Pakets Garden nach ihren Nachbarn richten.</summary>
public static class GardenShapes
{
    /// <summary>Was an einer Wand hängt: links und rechts (mit Blick auf die Wand), oben und unten geht es weiter.</summary>
    public const int Left = 1, Right = 2, Above = 4, Below = 8;

    /// <summary>Rinne: Darunter hängt ein Fallrohr. Fallrohr: Darunter steht eine Regentonne.</summary>
    public const int Outlet = 16;

    /// <summary>Hecke und Tisch: Bits wie <see cref="Meshing.Models.ConnectSides"/>, +X, −X, +Y, −Y, +Z, −Z.</summary>
    public const int East = 1, West = 2, Up = 4, Down = 8, South = 16, North = 32;

    /// <summary>Pergola: Der Balken geht am Anfang (Westen, Norden) und am Ende weiter; er liegt auf einem Pfosten; quer dazu stößt einer an.</summary>
    public const int Start = 1, End = 2, OnPost = 4, Crossed = 8;

    public static int Mask(ushort id, Func<int, int, int, ushort> near)
    {
        if (GardenIds.IsHedge(id)) return Around(near, n => GardenIds.IsHedge(n) || BlockRegistry.IsOpaque(n)) & (East | West | South | North)
            | (GardenIds.IsHedge(near(0, 1, 0)) ? Up : 0) | (GardenIds.IsHedge(near(0, -1, 0)) ? Down : 0);
        if (GardenIds.IsTable(id)) return Around(near, n => n == id) & (East | West | South | North);
        if (GardenIds.IsPergolaPost(id)) return (GardenIds.IsPergola(near(0, 1, 0)) ? Above : 0) | (GardenIds.IsPergolaPost(near(0, -1, 0)) ? Below : 0);
        if (GardenIds.IsPergolaBeam(id)) return BeamMask(id, near);
        var (rx, rz) = Facings.Dir(GardenIds.Facing(id) + 1);
        ushort left = near(-rx, 0, -rz), right = near(rx, 0, rz), above = near(0, 1, 0), below = near(0, -1, 0);
        if (GardenIds.IsGutter(id)) return (GardenIds.IsGutter(left) ? Left : 0) | (GardenIds.IsGutter(right) ? Right : 0) | (GardenIds.IsDownpipe(below) ? Outlet : 0);
        if (GardenIds.IsDownpipe(id)) return (GardenIds.IsGutter(above) || GardenIds.IsDownpipe(above) ? Above : 0) | (GardenIds.IsDownpipe(below) ? Below : 0) | (below == GardenIds.RainBarrel ? Outlet : 0);
        bool Same(ushort n) => n == id || GardenIds.IsTrellis(id) && GardenIds.IsTrellis(n) && GardenIds.ItemOf(n) == GardenIds.ItemOf(id) && GardenIds.Facing(n) == GardenIds.Facing(id);
        return (Same(left) ? Left : 0) | (Same(right) ? Right : 0) | (Same(above) ? Above : 0) | (Same(below) ? Below : 0);
    }

    private static int Around(Func<int, int, int, ushort> near, Func<ushort, bool> joins)
    {
        int mask = 0;
        for (int s = 0; s < 6; s++)
        {
            var (x, y, z) = Meshing.Models.ConnectSides[s];
            if (joins(near(x, y, z))) mask |= 1 << s;
        }
        return mask;
    }

    private static int BeamMask(ushort id, Func<int, int, int, ushort> near)
    {
        bool z = GardenIds.AlongZ(id);
        bool Goes(ushort n) => GardenIds.IsPergola(n) || BlockRegistry.IsOpaque(n);
        ushort one = near(z ? -1 : 0, 0, z ? 0 : -1), two = near(z ? 1 : 0, 0, z ? 0 : 1);
        bool Cross(ushort n) => GardenIds.IsPergolaBeam(n) && GardenIds.AlongZ(n) != z;
        return (Goes(near(z ? 0 : -1, 0, z ? -1 : 0)) ? Start : 0) | (Goes(near(z ? 0 : 1, 0, z ? 1 : 0)) ? End : 0) | (GardenIds.IsPergolaPost(near(0, -1, 0)) ? OnPost : 0)
            | (Cross(one) || Cross(two) ? Crossed : 0);
    }

    // ---------------- Schiebetür ----------------

    /// <summary>So weit läuft das Blatt zur Seite; der Rest mit dem Griff steht noch in der Öffnung.</summary>
    public const float SlideTravel = 13.4f;

    /// <summary>Läuft das Blatt zum Blockrand 0 seiner langen Achse hin auf?</summary>
    public static bool SlidesToZero(ushort id)
    {
        int facing = Doors.Facing(id);
        var (hx, hz) = Doors.Hinge(facing);
        bool left = ((facing & 1) == 0 ? hx : hz) == 0;
        return left != GardenIds.SlidesRight(id);
    }

    /// <summary>Körper des Blatts: zu die ganze Breite, offen nur, was aus der Wand schaut.</summary>
    public static GateBox SliderBox(ushort id)
    {
        var b = Doors.Box(Doors.Facing(id), false);
        if (!Doors.IsOpen(id)) return new(b.X0, b.Y0, b.Z0, b.X1, b.Y1, b.Z1);
        bool alongX = b.X1 - b.X0 == 16, zero = SlidesToZero(id);
        byte from = zero ? (byte)0 : (byte)13, to = zero ? (byte)3 : (byte)16;
        return alongX ? new(from, b.Y0, b.Z0, to, b.Y1, b.Z1) : new(b.X0, b.Y0, from, b.X1, b.Y1, to);
    }
}
