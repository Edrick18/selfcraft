using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was die Welt von den Blöcken wissen muss: Körper (Blick und Anstoßen) und die Flächen liegender Kanthölzer.</summary>
public sealed partial class TimberworkPack
{
    /// <summary>Kachel und Drehung einer Fläche eines liegenden Kantholzes: die Stirnseite an den Enden seiner Achse.</summary>
    public static (int Tile, int Turn) TimberFace(BlockDef def, int f)
    {
        bool x = TimberAxis(def.Id) == LaidLogs.AlongX;
        return f >= 2 && f < 4 == x ? (def.TileTop, 0) : (def.TileSide, f >= 2 || x ? 1 : 0);
    }

    /// <summary>Kasten im Block für die Kennung allein; was von den Nachbarn abhängt, steht in <see cref="Boxes"/>.</summary>
    private static (byte, byte, byte, byte, byte, byte) BeamBox(int part) => part switch
    {
        Post => (5, 0, 5, 11, 16, 11),
        BeamX => (0, 10, 5, 16, 16, 11),
        BeamZ => (5, 10, 0, 11, 16, 16),
        _ when (part - Brace) % 2 == 0 => (5, 0, 0, 11, 16, 16),
        _ => (0, 0, 5, 16, 16, 11),
    };

    private static (byte, byte, byte, byte, byte, byte) BannerBox(int state) =>
        state < 2 ? Turned(state == 0 ? 0 : 3, new(1, 0, 6, 15, 16, 10)) : Turned(state - 2, new(1, 0, 0, 15, 16, 3));

    private static (byte, byte, byte, byte, byte, byte) CoverBox(int facing) => Turned(facing, new(0, 0, 0, 16, 16, 1));

    private static (byte, byte, byte, byte, byte, byte) Turned(int facing, GateBox b)
    {
        var t = Gates.Turn(facing, b);
        return (t.X0, t.Y0, t.Z0, t.X1, t.Y1, t.Z1);
    }

    /// <summary>Alle Blöcke des Pakets, die weniger als den ganzen Würfel füllen.</summary>
    public static bool HasBody(ushort id) => Is(id) && !IsTimber(id);

    public static IReadOnlyList<GateBox> Boxes(IBlockAccess world, BlockPos p, ushort id)
    {
        ushort Near(int x, int y, int z) => world.GetBlock(p.X + x, p.Y + y, p.Z + z);
        if (IsBeam(id))
        {
            int part = BeamPart(id), mask = BeamMask(id, Near);
            if (part == Post) return [new(5, 0, 5, 11, 16, 11)];
            if (part is BeamX or BeamZ)
            {
                byte y0 = (byte)((mask & MaskLow) != 0 ? 0 : 10), y1 = (byte)(y0 + 6);
                return [part == BeamX ? new(0, y0, 5, 16, y1, 11) : new(5, y0, 0, 11, y1, 16)];
            }
            // Strebe in vier Stufen, nach Norden gebaut
            return [.. Enumerable.Range(0, 4).Select(i => Gates.Turn(part - Brace, new(5, (byte)(4 * i), (byte)(12 - 4 * i), 11, (byte)System.Math.Min(16, 4 * i + 6), (byte)(16 - 4 * i))))];
        }
        if (IsPalisade(id))
        {
            int sides = PalisadeMask(Near) & 15;
            if ((sides & ~(MaskEast | MaskWest)) == 0) return [new(0, 0, 5, 16, 16, 11)];
            if ((sides & ~(MaskSouth | MaskNorth)) == 0) return [new(5, 0, 0, 11, 16, 16)];
            var boxes = new List<GateBox> { new(5, 0, 5, 11, 16, 11) };
            if ((sides & MaskEast) != 0) boxes.Add(new(11, 0, 5, 16, 16, 11));
            if ((sides & MaskWest) != 0) boxes.Add(new(0, 0, 5, 5, 16, 11));
            if ((sides & MaskSouth) != 0) boxes.Add(new(5, 0, 11, 11, 16, 16));
            if ((sides & MaskNorth) != 0) boxes.Add(new(5, 0, 0, 11, 16, 5));
            return boxes;
        }
        if (IsBanner(id))
        {
            int state = BannerState(id);
            if (state >= 2) return [Gates.Turn(state - 2, new(1, 0, 0, 15, 16, 3))];
            return [Gates.Turn(state == 0 ? 0 : 3, new(7, 0, 6, 9, 16, 9)), Gates.Turn(state == 0 ? 0 : 3, new(2, 4, 8, 14, 16, 10))];
        }
        if (IsCover(id)) return [Gates.Turn(CoverFacing(id), new(0, 0, 0, 16, 16, 1))];
        if (IsTable(id)) return [new(0, 13, 0, 16, 16, 16), new(1, 0, 1, 4, 13, 4), new(12, 0, 1, 15, 13, 4), new(1, 0, 12, 4, 13, 15), new(12, 0, 12, 15, 13, 15)];
        // Stuhl: Sitz und Lehne (nach Norden gebaut steht die Lehne im Süden)
        return [Gates.Turn(ChairLooks(id), new(2, 0, 2, 14, 7, 14)), Gates.Turn(ChairLooks(id), new(2, 7, 12, 14, 16, 15))];
    }
}
