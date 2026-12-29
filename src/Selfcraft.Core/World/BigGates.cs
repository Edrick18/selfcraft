using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;

namespace Selfcraft.Core.World;

/// <summary>Die vier großen Holztore (Vintage Story: 1x3gate, 2x2gate, 2x3gate, 2x4gate), Breite mal Höhe.</summary>
public enum GateSize : byte { Tall, Square, Barn, Great }

/// <summary>
/// Ein Feld eines großen Tors: Holzart, Richtung, Angelseite und Stellung, dazu die Lage im Tor. <paramref name="Across"/> zählt von der Angel zur
/// Schließseite, <paramref name="Up"/> nach oben, <paramref name="Ahead"/> nach vorn (1: dorthin, wohin der offene Flügel schwingt).
/// </summary>
public readonly record struct GateCell(int Wood, int Facing, bool Mirrored, bool Open, int Across, int Up, int Ahead)
{
    /// <summary>Der Block unten an der Angel; er steht für das ganze Tor und zeigt es.</summary>
    public bool IsHinge => Across == 0 && Up == 0 && Ahead == 0;
}

/// <summary>
/// Große Holztore: ein einziger Flügel über mehrere Blöcke, in allen Hölzern (Vorbild Vintage Story, <c>door.json</c>).
///
/// <para><b>Aufbau:</b> Unten an der Angel steht der <i>Angelblock</i>. Nur er weiß, wie groß das Tor ist, und nur er wird gezeichnet (das ganze
/// Blatt). Die übrigen Felder sind Teile, die ihre Lage zum Angelblock kennen; so findet man das Tor von jedem Feld aus.</para>
///
/// <para><b>Zu</b> liegt das Blatt wie bei der Tür auf der Seite, von der man beim Setzen schaute. <b>Offen</b> steht es an der Angelseite und
/// ragt bei zwei Blöcken Breite einen Block nach vorn (<see cref="GateCell.Ahead"/>): Dieser Platz muss zum Öffnen frei sein. Die Felder an der
/// Schließseite bleiben dabei als leere Teile stehen, damit niemand in die Toröffnung baut.</para>
///
/// <para><b>Doppeltor:</b> Setzt man ein gleich großes Tor mit derselben Blickrichtung rechts neben ein vorhandenes, hängt seine Angel rechts
/// (<see cref="GateCell.Mirrored"/>), und beide gehen zusammen auf und zu (<see cref="PartnerOf"/>).</para>
///
/// <para>Die Kennungen beginnen bei <see cref="First"/>, je Holz <see cref="PerWood"/>: zuerst 64 Angelblöcke (Größe, Richtung, Angelseite,
/// Stellung), dann 144 Teile. Der Gegenstand ist der geschlossene Angelblock mit Richtung 0 (<see cref="Item"/>).</para>
/// </summary>
public static class BigGates
{
    public const ushort First = 31000;
    public const int Woods = WoodVariants.Woods, Sizes = 4;

    /// <summary>Größte Höhe und Breite, in Blöcken.</summary>
    public const int MaxHeight = 4, MaxWidth = 2;

    /// <summary>Angelblöcke je Holz: Größe × Richtung × Angelseite × Stellung.</summary>
    public const int HingeStates = Sizes * 16;

    /// <summary>Alle Felder neben dem Angelblock, die irgendeines der Tore haben kann.</summary>
    private static readonly (int Across, int Up, int Ahead, bool Open)[] Parts =
    [
        (1, 0, 0, false), (0, 1, 0, false), (1, 1, 0, false), (0, 2, 0, false), (1, 2, 0, false), (0, 3, 0, false), (1, 3, 0, false),
        (1, 0, 0, true), (0, 1, 0, true), (1, 1, 0, true), (0, 2, 0, true), (1, 2, 0, true), (0, 3, 0, true), (1, 3, 0, true),
        (0, 0, 1, true), (0, 1, 1, true), (0, 2, 1, true), (0, 3, 1, true),
    ];

    public const int PartStates = 18 * 8;
    public const int PerWood = HingeStates + PartStates;
    public const ushort End = First + Woods * PerWood;

    // ---------------- Fragen an eine Kennung ----------------

    public static bool Is(ushort id) => id is >= First and < End;

    public static bool IsHinge(ushort id) => Is(id) && (id - First) % PerWood < HingeStates;

    public static int WoodOf(ushort id) => (id - First) / PerWood;

    public static int Width(GateSize size) => size == GateSize.Tall ? 1 : 2;

    public static int Height(GateSize size) => size switch { GateSize.Square => 2, GateSize.Great => 4, _ => 3 };

    /// <summary>Größe zu einem Angelblock; Teile wissen sie nicht.</summary>
    public static GateSize SizeOf(ushort hinge) => (GateSize)((hinge - First) % PerWood / 16);

    public static ushort Hinge(int wood, GateSize size, int facing, bool mirrored, bool open) =>
        (ushort)(First + wood * PerWood + (int)size * 16 + (facing & 3) * 4 + (mirrored ? 2 : 0) + (open ? 1 : 0));

    /// <summary>Der Gegenstand: ein Eintrag je Holz und Größe.</summary>
    public static ushort Item(int wood, GateSize size) => Hinge(wood, size, 0, false, false);

    public static bool IsItem(ushort id) => IsHinge(id) && (id - First) % PerWood % 16 == 0;

    /// <summary>Die Kennung zu einem Feld; der Angelblock braucht dazu die Größe.</summary>
    public static ushort Id(GateCell c, GateSize size)
    {
        if (c.IsHinge) return Hinge(c.Wood, size, c.Facing, c.Mirrored, c.Open);
        int part = System.Array.IndexOf(Parts, (c.Across, c.Up, c.Ahead, c.Open));
        if (part < 0) throw new ArgumentOutOfRangeException(nameof(c), $"Kein Teil eines Tors: {c}");
        return (ushort)(First + c.Wood * PerWood + HingeStates + part * 8 + (c.Facing & 3) * 2 + (c.Mirrored ? 1 : 0));
    }

    public static GateCell Decode(ushort id)
    {
        int wood = WoodOf(id), at = (id - First) % PerWood;
        if (at < HingeStates) return new GateCell(wood, at / 4 & 3, (at & 2) != 0, (at & 1) != 0, 0, 0, 0);
        at -= HingeStates;
        var p = Parts[at / 8];
        return new GateCell(wood, at / 2 & 3, (at & 1) != 0, p.Open, p.Across, p.Up, p.Ahead);
    }

    public static bool IsOpen(ushort id) => Is(id) && Decode(id).Open;

    /// <summary>Leeres Feld in der Öffnung eines offenen Tors (an der Schließseite): nichts zu sehen, nichts anzufassen.</summary>
    public static bool IsEmptyCell(ushort id) => Is(id) && Decode(id) is { Open: true, Across: > 0 };

    /// <summary>Hat ein Tor dieser Größe dieses Feld (in dieser Stellung)?</summary>
    public static bool Has(GateSize size, GateCell c) =>
        c.Across < Width(size) && c.Up < Height(size) && (c.Ahead == 0 || c.Open && Width(size) > 1);

    // ---------------- Lage in der Welt ----------------

    /// <summary>Richtung wie bei den Türen: 0 Norden (−Z), 1 Osten, 2 Süden, 3 Westen.</summary>
    private static (int X, int Z) Step(int facing) => (facing & 3) switch { 0 => (0, -1), 1 => (1, 0), 2 => (0, 1), _ => (-1, 0) };

    /// <summary>Von der Angel zur Schließseite: rechts vom Blick, beim gespiegelten Flügel links.</summary>
    public static (int X, int Z) Aside(int facing, bool mirrored) => Step(facing + (mirrored ? 3 : 1));

    private static BlockPos Offset(GateCell c)
    {
        var (sx, sz) = Aside(c.Facing, c.Mirrored);
        var (fx, fz) = Step(c.Facing);
        return new BlockPos(sx * c.Across + fx * c.Ahead, c.Up, sz * c.Across + fz * c.Ahead);
    }

    /// <summary>Wo der Angelblock zu einem Feld an <paramref name="pos"/> stehen muss.</summary>
    public static BlockPos HingeOf(BlockPos pos, ushort id)
    {
        var o = Offset(Decode(id));
        return pos.Offset(-o.X, -o.Y, -o.Z);
    }

    /// <summary>Alle Felder eines Tors in einer Stellung mit ihrer Kennung, der Angelblock zuerst.</summary>
    public static IEnumerable<(BlockPos Pos, ushort Id)> Cells(BlockPos hinge, int wood, GateSize size, int facing, bool mirrored, bool open)
    {
        int width = Width(size), height = Height(size);
        for (int ahead = 0; ahead <= (open && width > 1 ? 1 : 0); ahead++)
        for (int up = 0; up < height; up++)
        for (int across = 0; across < (ahead == 0 ? width : 1); across++)
        {
            var c = new GateCell(wood, facing, mirrored, open, across, up, ahead);
            var o = Offset(c);
            yield return (hinge.Offset(o.X, o.Y, o.Z), Id(c, size));
        }
    }

    /// <summary>Alle Felder zu dem Angelblock <paramref name="id"/> an <paramref name="hinge"/>.</summary>
    public static IEnumerable<(BlockPos Pos, ushort Id)> Cells(BlockPos hinge, ushort id)
    {
        var c = Decode(id);
        return Cells(hinge, c.Wood, SizeOf(id), c.Facing, c.Mirrored, c.Open);
    }

    /// <summary>Gehört das Feld <paramref name="part"/> zu dem Angelblock <paramref name="hinge"/>?</summary>
    public static bool Belongs(ushort hinge, ushort part)
    {
        if (!IsHinge(hinge) || !Is(part)) return false;
        GateCell h = Decode(hinge), p = Decode(part);
        return h.Wood == p.Wood && h.Facing == p.Facing && h.Mirrored == p.Mirrored && h.Open == p.Open && Has(SizeOf(hinge), p)
               && (!p.IsHinge || hinge == part);
    }

    /// <summary>Der Angelblock des Tors, zu dem der Block an <paramref name="pos"/> gehört, oder null (kein Tor oder ein verlassenes Teil).</summary>
    public static (BlockPos At, ushort Id)? Whole(IBlockAccess world, BlockPos pos)
    {
        ushort id = world.GetBlock(pos.X, pos.Y, pos.Z);
        if (!Is(id)) return null;
        var at = HingeOf(pos, id);
        ushort hinge = world.GetBlock(at.X, at.Y, at.Z);
        return Belongs(hinge, id) ? (at, hinge) : null;
    }

    /// <summary>
    /// Der andere Flügel eines Doppeltors: gleich groß, gleiche Richtung, die Angel auf der anderen Seite, beide Schließseiten aneinander.
    /// Die Holzart darf verschieden sein.
    /// </summary>
    public static (BlockPos At, ushort Id)? PartnerOf(IBlockAccess world, BlockPos hinge, ushort id)
    {
        var c = Decode(id);
        var size = SizeOf(id);
        var (sx, sz) = Aside(c.Facing, c.Mirrored);
        int far = 2 * Width(size) - 1;
        var at = hinge.Offset(sx * far, 0, sz * far);
        ushort there = world.GetBlock(at.X, at.Y, at.Z);
        if (!IsHinge(there)) return null;
        var o = Decode(there);
        return SizeOf(there) == size && o.Facing == c.Facing && o.Mirrored != c.Mirrored ? (at, there) : null;
    }

    /// <summary>
    /// Hängt ein neues Tor, das die Felder <paramref name="pos"/> und rechts davon belegt, mit der Angel rechts? Ja, wenn links daneben die
    /// Schließseite eines gleichen Tors mit Angel links steht.
    /// </summary>
    public static bool HangsMirrored(IBlockAccess world, BlockPos pos, GateSize size, int facing)
    {
        var (rx, rz) = Aside(facing, false);
        var left = pos.Offset(-rx, 0, -rz);
        if (Whole(world, left) is not { } g) return false;
        var c = Decode(g.Id);
        int width = Width(size);
        return SizeOf(g.Id) == size && c.Facing == facing && !c.Mirrored && g.At.Offset(rx * (width - 1), 0, rz * (width - 1)) == left;
    }

    /// <summary>Was „Block holen“ an dieser Stelle meint: bei einem großen Tor immer den Angelblock, denn nur er weiß, welches Tor es ist.</summary>
    public static ushort Seen(IBlockAccess world, BlockPos pos, ushort id) => Is(id) && Whole(world, pos) is { } g ? g.Id : id;

    // ---------------- Kästen ----------------

    /// <summary>Das Blatt in diesem Feld, für Körper und Blick; null im leeren Feld. Offen wie zu so dünn wie ein Türblatt.</summary>
    public static GateBox? Box(ushort id)
    {
        var c = Decode(id);
        if (!c.Open) return Leaf(c.Facing, false);
        if (c.Across > 0) return null;
        // offen an der Angelseite: links wie bei der Tür, gespiegelt rechts (dieselbe Kante wie bei der entgegengesetzten Richtung)
        return Leaf(c.Mirrored ? c.Facing + 2 & 3 : c.Facing, true);
    }

    /// <summary>Das Türblatt dieser Richtung als Kasten (<see cref="Doors.Box"/>).</summary>
    private static GateBox Leaf(int facing, bool open)
    {
        var (x0, y0, z0, x1, y1, z1) = Doors.Box(facing, open);
        return new GateBox(x0, y0, z0, x1, y1, z1);
    }

    /// <summary>Stünde jemand (Mitte der Füße, halbe Breite, Höhe) in diesem Feld des geschlossenen Blatts?</summary>
    public static bool Touches(int facing, BlockPos p, Vec3d feet, double half, double height, double slack = 0.02) =>
        Gates.Touches(Leaf(facing, false), p.X, p.Y, p.Z, feet.X - half + slack, feet.Y + slack, feet.Z - half + slack,
            feet.X + half - slack, feet.Y + height - slack, feet.Z + half - slack);

    /// <summary>Trifft ein Strahl (Ursprung im Block gemessen) das Blatt in diesem Feld?</summary>
    public static (int Nx, int Ny, int Nz, double T)? Hit(ushort id, Vec3d origin, Vec3d dir) => Box(id) is { } b ? Gates.Enter(b, origin, dir) : null;

    /// <summary>Rahmen um das ganze Blatt, in Pixeln ab der Ecke des angezielten Felds; null, wenn das Feld zu keinem ganzen Tor gehört.</summary>
    public static (int X0, int Y0, int Z0, int X1, int Y1, int Z1)? Frame(IBlockAccess world, BlockPos p)
    {
        if (Whole(world, p) is not { } g) return null;
        (int X0, int Y0, int Z0, int X1, int Y1, int Z1) frame = (int.MaxValue, int.MaxValue, int.MaxValue, int.MinValue, int.MinValue, int.MinValue);
        foreach (var (at, id) in Cells(g.At, g.Id))
        {
            if (Box(id) is not { } b) continue;
            int dx = (at.X - p.X) * 16, dy = (at.Y - p.Y) * 16, dz = (at.Z - p.Z) * 16;
            frame = (System.Math.Min(frame.X0, dx + b.X0), System.Math.Min(frame.Y0, dy + b.Y0), System.Math.Min(frame.Z0, dz + b.Z0),
                System.Math.Max(frame.X1, dx + b.X1), System.Math.Max(frame.Y1, dy + b.Y1), System.Math.Max(frame.Z1, dz + b.Z1));
        }
        return frame;
    }

    // ---------------- Namen ----------------

    /// <summary>„Holztor 2×2“, „Tor 2×2 aus Birke“, „Hohe Holztür“, „Hohe Tür aus Birke“.</summary>
    public static string Name(int wood, GateSize size)
    {
        string? from = wood == 0 ? null : WoodVariants.NameOfWood(wood);
        // ausgeschrieben, damit die Übersetzung jeden Namen als Ganzes kennt
        string what = size switch
        {
            GateSize.Tall => from is null ? "Hohe Holztür" : "Hohe Tür",
            GateSize.Square => from is null ? "Holztor 2×2" : "Tor 2×2",
            GateSize.Barn => from is null ? "Holztor 2×3" : "Tor 2×3",
            _ => from is null ? "Holztor 2×4" : "Tor 2×4",
        };
        return from is null ? what : $"{what} aus {from}";
    }

    public static string SizeKey(GateSize size) => size switch
    {
        GateSize.Tall => "gate_1x3", GateSize.Square => "gate_2x2", GateSize.Barn => "gate_2x3", _ => "gate_2x4",
    };

    // ---------------- Kacheln ----------------

    /// <summary>Symbole: je Holz und Größe eines (<see cref="BlockRegistry.TileBigGate0"/>).</summary>
    public const int IconTiles = Woods * Sizes;

    public static int IconTile(int wood, GateSize size) => BlockRegistry.TileBigGate0 + wood * Sizes + (int)size;

    public static bool IsIconTile(int tile) => tile >= BlockRegistry.TileBigGate0 && tile < BlockRegistry.TileBigGate0 + IconTiles;

    public static ushort IconItem(int tile)
    {
        int at = tile - BlockRegistry.TileBigGate0;
        return Item(at / Sizes, (GateSize)(at % Sizes));
    }
}
