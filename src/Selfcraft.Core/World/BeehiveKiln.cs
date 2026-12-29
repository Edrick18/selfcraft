using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Der Bienenkorbofen wie in Vintage Story (door-kiln.json, „multiblockStructure“): ein runder Ofen mit drei mal drei Feldern innen,
/// neun Feuerziegelrosten als Boden, der Ofentür vorn und je einer Ofenklappe in den drei anderen Wänden; unter jedem Rost liegt
/// Brennstoff. Wie viele Klappen beim Fertigwerden offen stehen, gibt den Ziegeln ihren Farbton (rawbrick.json, „beehivekiln“).
/// Stellen, die hier nicht stehen, dürfen sein, wie sie wollen.
/// </summary>
public static class BeehiveKiln
{
    /// <summary>Was an einer Stelle stehen muss.</summary>
    public enum Cell { Wall, Door, DoorTop, Hatch, Floor, Ware, Shelf, Vent }

    /// <summary>Stellen des Bauwerks: quer (X), hoch (Y), nach innen (Z), gemessen von der unteren Türhälfte. Quer ist es spiegelgleich.</summary>
    public static readonly (int X, int Y, int Z, Cell What)[] Layout = Build();

    private static (int, int, int, Cell)[] Build()
    {
        var l = new List<(int, int, int, Cell)>();
        void Walls(int y, int x, params int[] depths)
        {
            foreach (int z in depths)
            {
                l.Add((x, y, z, Cell.Wall));
                if (x != 0) l.Add((-x, y, z, Cell.Wall));
            }
        }
        // 55 Feuerziegelmauern, ohne die Ecken: daher der runde Grundriss
        Walls(-1, 0, 0, 4); Walls(-1, 1, 0, 4); Walls(-1, 2, 1, 2, 3);
        Walls(0, 1, 0, 4); Walls(0, 2, 1, 3);
        Walls(1, 0, 4); Walls(1, 1, 0, 4); Walls(1, 2, 1, 2, 3);
        Walls(2, 0, 0, 4); Walls(2, 1, 0, 4); Walls(2, 2, 1, 2, 3);
        Walls(3, 0, 1, 3); Walls(3, 1, 1, 2, 3);
        Walls(4, 0, 1, 3); Walls(4, 1, 2);
        l.Add((0, 0, 0, Cell.Door));
        l.Add((0, 1, 0, Cell.DoorTop));
        l.Add((0, 0, 4, Cell.Hatch));
        l.Add((2, 0, 2, Cell.Hatch));
        l.Add((-2, 0, 2, Cell.Hatch));
        for (int x = -1; x <= 1; x++)
        for (int z = 1; z <= 3; z++)
        {
            l.Add((x, -1, z, Cell.Floor));
            l.Add((x, 0, z, Cell.Ware));
            l.Add((x, 1, z, Cell.Shelf));
        }
        l.Add((0, 3, 2, Cell.Vent));
        l.Add((0, 4, 2, Cell.Vent));
        return [.. l];
    }

    /// <summary>So viele Feuerziegelmauern hat der Ofen.</summary>
    public static int WallCount => Layout.Count(c => c.What == Cell.Wall);

    /// <summary>Lage des Ofens: die untere Türhälfte und die Richtung nach innen.</summary>
    public readonly record struct Frame(BlockPos Door, int Fx, int Fz)
    {
        public BlockPos At(int x, int y, int z) => Door.Offset(z * Fx - x * Fz, y, z * Fz + x * Fx);
    }

    private static readonly (int X, int Z)[] Inward = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    /// <summary>So viele Stück Brennstoff verbrennen je Rost, wie in der Brenngrube (vorläufig, Claude).</summary>
    public const int FuelPerSpot = FireRules.KilnFuel;

    public static bool IsDoor(ushort id) => id >= OreIds.KilnDoor && id < OreIds.KilnDoor + Doors.States;

    public static bool IsHatch(ushort id) => id is BlockIds.CokeOvenDoor or BlockIds.CokeOvenDoorLit || IsOpenHatch(id);

    public static bool IsOpenHatch(ushort id) => id is OreIds.OpenHatch or OreIds.OpenHatchLit;

    /// <summary>Der Ofen zu dieser Tür (obere oder untere Hälfte); null, wenn hier keine Ofentür steht.</summary>
    public static Frame? At(Func<BlockPos, ushort> block, BlockPos door)
    {
        ushort id = block(door);
        if (!IsDoor(id)) return null;
        if (Doors.IsUpper(id)) door = door.Offset(0, -1, 0);
        var (x, z) = Inward[Doors.Facing(id)];
        return new Frame(door, x, z);
    }

    /// <summary>Der Ofen, zu dem die Stelle <paramref name="pos"/> als <paramref name="what"/> gehört; null, wenn zu keinem.</summary>
    public static Frame? Around(Func<BlockPos, ushort> block, BlockPos pos, Cell what)
    {
        foreach (var (x, y, z, cell) in Layout)
        {
            if (cell != what) continue;
            foreach (var (fx, fz) in Inward)
            {
                var door = pos.Offset(-(z * fx - x * fz), -y, -(z * fz + x * fx));
                if (At(block, door) is { } f && f.Door == door && f.Fx == fx && f.Fz == fz) return f;
            }
        }
        return null;
    }

    /// <summary>Alle vier Lagen mit der Tür an dieser Stelle.</summary>
    public static IEnumerable<Frame> Frames(BlockPos door) => Inward.Select(d => new Frame(door, d.X, d.Z));

    /// <summary>Wo die neun Brennstoffhaufen liegen, je unter einem Rost.</summary>
    public static IEnumerable<BlockPos> FuelSpots(Frame frame) => Layout.Where(c => c.What == Cell.Floor).Select(c => frame.At(c.X, c.Y - 1, c.Z));

    /// <summary>Wo Ware stehen kann: auf dem Boden, auf dem Rost in halber Höhe und darüber.</summary>
    public static IEnumerable<BlockPos> WareSpots(Frame frame) =>
        from y in Enumerable.Range(0, 3) from x in Enumerable.Range(-1, 3) from z in Enumerable.Range(1, 3) select frame.At(x, y, z);

    public static IEnumerable<BlockPos> HatchSpots(Frame frame) => Layout.Where(c => c.What == Cell.Hatch).Select(c => frame.At(c.X, c.Y, c.Z));

    /// <summary>Zündet man hier den Ofen an: an einem Bodenrost oder am Brennstoff darunter.</summary>
    public static Frame? Ignitable(Func<BlockPos, ushort> block, BlockPos pos)
    {
        ushort id = block(pos);
        if (Gratings.Is(id)) return Around(block, pos, Cell.Floor);
        return (GroundPiles.IsPlace(id) || Piles.Is(id)) && Gratings.Is(block(pos.Offset(0, 1, 0))) ? Around(block, pos.Offset(0, 1, 0), Cell.Floor) : null;
    }

    /// <summary>Wie viel von jeder Art fehlt.</summary>
    public readonly record struct Gaps(int Walls, int Door, int Hatches, int Gratings, int Inside)
    {
        public int Total => Walls + Door + Hatches + Gratings + Inside;
    }

    public static Gaps Missing(Func<BlockPos, ushort> block, Frame frame)
    {
        int walls = 0, door = 0, hatches = 0, gratings = 0, inside = 0;
        foreach (var (x, y, z, what) in Layout)
        {
            ushort id = block(frame.At(x, y, z));
            switch (what)
            {
                case Cell.Wall when !OreIds.IsFurnaceWall(id): walls++; break;
                case Cell.Door when !IsDoor(id) || Doors.IsUpper(id): door++; break;
                case Cell.DoorTop when !IsDoor(id) || !Doors.IsUpper(id): door++; break;
                case Cell.Hatch when !IsHatch(id): hatches++; break;
                case Cell.Floor when !Gratings.Is(id): gratings++; break;
                case Cell.Ware when id != BlockIds.Air && !GroundPiles.IsPlace(id): inside++; break;
                case Cell.Shelf or Cell.Vent when id != BlockIds.Air && !Gratings.Is(id) && !(what == Cell.Shelf && GroundPiles.IsPlace(id)): inside++; break;
            }
        }
        return new(walls, door, hatches, gratings, inside);
    }

    /// <summary>Was am Ofen noch fehlt, oder null, wenn er steht.</summary>
    public static string? Problem(Func<BlockPos, ushort> block, Frame frame)
    {
        var gaps = Missing(block, frame);
        if (gaps.Total == 0) return null;
        var parts = new List<string>();
        if (gaps.Walls > 0) parts.Add($"{gaps.Walls} Feuerziegelmauern");
        if (gaps.Door > 0) parts.Add("die Ofentür");
        if (gaps.Hatches > 0) parts.Add($"{gaps.Hatches} Ofenklappen");
        if (gaps.Gratings > 0) parts.Add($"{gaps.Gratings} Feuerziegelroste");
        if (gaps.Inside > 0) parts.Add($"{gaps.Inside} freie Stellen im Inneren");
        return $"Am Bienenkorbofen fehlt noch: {string.Join(", ", parts)}.";
    }

    /// <summary>Steht die Ofentür zu?</summary>
    public static bool DoorShut(Func<BlockPos, ushort> block, Frame frame) => !Doors.IsOpen(block(frame.Door));

    /// <summary>So viele der drei Klappen stehen offen.</summary>
    public static int OpenHatches(Func<BlockPos, ushort> block, Frame frame) =>
        Layout.Count(c => c.What == Cell.Hatch && IsOpenHatch(block(frame.At(c.X, c.Y, c.Z))));

    /// <summary>
    /// Was der Ofen aus einem Stück macht, 0 = nichts: Ziegel aus blauem Ton werden bei 0 bis 3 offenen Klappen cremefarben, grau,
    /// schwarz oder Klinker, die aus rotem Ton hellbraun, orange, rot oder braun; alles andere brennt wie in der Grube.
    /// </summary>
    public static ushort Fired(ushort raw, int openHatches)
    {
        int open = System.Math.Clamp(openHatches, 0, 3);
        if (raw == ItemIds.RawBrick) return OreIds.BlueClayBricks[open];
        if (raw == OreIds.RawRedBrick) return OreIds.RedClayBricks[open];
        if (DecoRoofIds.BeehiveFired(raw, open) is var roof and not 0) return roof; // Dachziegel färben sich ebenso
        if (MoreTiles.BeehiveFired(raw, open) is var tile and not 0) return tile; // und Fliesen
        return FireRules.Fired(raw);
    }
}
