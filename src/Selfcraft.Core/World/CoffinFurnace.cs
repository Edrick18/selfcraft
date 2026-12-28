using Selfcraft.Core.Content;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Der Zementationsofen wie in Vintage Story (stonecoffin.json, „multiblockStructure“): zwei Steinsärge nebeneinander auf einem
/// Rost, mit Deckeln, darum eine Kammer aus Feuerziegelmauern mit Eisentür und Schornstein. Zwei Blöcke unter jeder Hälfte liegt
/// unter dem Rost ein Kohlehaufen. Stellen, die hier nicht stehen, dürfen sein, wie sie wollen.
/// </summary>
public static class CoffinFurnace
{
    /// <summary>Was an einer Stelle stehen muss.</summary>
    public enum Cell { Wall, Door, DoorTop, Grating, Air, Chimney, Lid }

    /// <summary>
    /// Stellen des Bauwerks: quer (X), hoch (Y), längs (Z), gemessen vom ersten Sarg; die zweite Hälfte liegt bei (0, 0, 1), die Tür
    /// bei Z = 3. Quer ist es spiegelgleich.
    /// </summary>
    public static readonly (int X, int Y, int Z, Cell What)[] Layout = Build();

    private static (int, int, int, Cell)[] Build()
    {
        var l = new List<(int, int, int, Cell)>();
        void Walls(int x, params (int Y, int Z)[] at)
        {
            foreach (var (y, z) in at)
            {
                l.Add((x, y, z, Cell.Wall));
                if (x != 0) l.Add((-x, y, z, Cell.Wall));
            }
        }
        // 53 Feuerziegelmauern
        Walls(0, (2, 3), (2, -1), (3, 2), (3, 0), (1, -1), (4, 2), (4, 0), (0, -1), (-1, 2), (-1, 3), (-1, -1));
        Walls(1, (2, 1), (2, 2), (2, 0), (3, 1), (1, 3), (1, -1), (4, 1), (0, 3), (0, -1), (-1, 2), (-1, 3), (-1, -1));
        Walls(2, (1, 0), (1, 1), (1, 2), (0, 0), (0, 1), (0, 2), (-1, 0), (-1, 1), (-1, 2));
        l.Add((0, 0, 3, Cell.Door));
        l.Add((0, 1, 3, Cell.DoorTop));
        for (int x = -1; x <= 1; x++)
        for (int z = 0; z <= 1; z++)
            l.Add((x, -1, z, Cell.Grating));
        foreach (int x in (int[])[-1, 1])
        for (int y = 0; y <= 1; y++)
        for (int z = 0; z <= 2; z++)
            l.Add((x, y, z, Cell.Air));
        l.Add((0, 0, 2, Cell.Air));
        l.Add((0, 1, 2, Cell.Air));
        for (int y = 2; y <= 4; y++) l.Add((0, y, 1, Cell.Chimney));
        l.Add((0, 1, 0, Cell.Lid));
        l.Add((0, 1, 1, Cell.Lid));
        return [.. l];
    }

    /// <summary>So viele Feuerziegelmauern hat der Ofen.</summary>
    public static int WallCount => Layout.Count(c => c.What == Cell.Wall);

    public static bool IsCoffin(ushort block) => block is OreIds.StoneCoffin or OreIds.StoneCoffinLit;

    /// <summary>Lage des Ofens: erster Sarg (<see cref="Origin"/>) und Richtung, in der die zweite Hälfte und dahinter die Tür liegen.</summary>
    public readonly record struct Frame(BlockPos Origin, int Fx, int Fz)
    {
        public BlockPos At(int x, int y, int z) => Origin.Offset(z * Fx - x * Fz, y, z * Fz + x * Fx);

        public BlockPos Other => At(0, 0, 1);
    }

    private static readonly (int X, int Z)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>
    /// Die Lage, die zu diesem Sarg und einem Nachbarsarg am besten passt (am wenigsten fehlt), null, wenn er allein steht.
    /// </summary>
    public static Frame? Find(Func<BlockPos, ushort> block, BlockPos coffin)
    {
        Frame? best = null;
        int fewest = int.MaxValue;
        foreach (var (x, z) in Sides)
        {
            var other = coffin.Offset(x, 0, z);
            if (!IsCoffin(block(other))) continue;
            foreach (var frame in (Frame[])[new(coffin, x, z), new(other, -x, -z)])
            {
                int missing = Missing(block, frame).Total;
                if (missing < fewest) (best, fewest) = (frame, missing);
            }
        }
        return best;
    }

    /// <summary>
    /// In welchem Sarg des Paars liegen Barren und Kohle zum Einpacken: in dem mit den kleineren Koordinaten, beide Hälften sagen
    /// dasselbe. Ohne zweite Hälfte der Sarg selbst.
    /// </summary>
    public static BlockPos Core(Func<BlockPos, ushort> block, BlockPos coffin)
    {
        if (Find(block, coffin) is not { } frame) return coffin;
        var (a, b) = (frame.Origin, frame.Other);
        return a.X < b.X || a.X == b.X && a.Z < b.Z ? a : b;
    }

    /// <summary>Die zweite Hälfte zu diesem Sarg, null, wenn er allein steht.</summary>
    public static BlockPos? Partner(Func<BlockPos, ushort> block, BlockPos coffin) =>
        Find(block, coffin) is not { } f ? null : f.Origin == coffin ? f.Other : f.Origin;

    /// <summary>Wie viel von jeder Art fehlt.</summary>
    public readonly record struct Gaps(int Walls, int Door, int Gratings, int Inside, int Lids)
    {
        public int Total => Walls + Door + Gratings + Inside + Lids;
    }

    public static Gaps Missing(Func<BlockPos, ushort> block, Frame frame)
    {
        int walls = 0, door = 0, gratings = 0, inside = 0, lids = 0;
        foreach (var (x, y, z, what) in Layout)
        {
            ushort id = block(frame.At(x, y, z));
            switch (what)
            {
                case Cell.Wall when !OreIds.IsFurnaceWall(id): walls++; break;
                case Cell.Door when !IsIronDoor(id, upper: false): door++; break;
                case Cell.DoorTop when !IsIronDoor(id, upper: true): door++; break;
                case Cell.Grating when id != OreIds.FireGrating: gratings++; break;
                case Cell.Air when id != BlockIds.Air: inside++; break;
                case Cell.Chimney when id != BlockIds.Air && id != OreIds.FireGrating: inside++; break;
                case Cell.Lid when id != OreIds.StoneCoffinLid: lids++; break;
            }
        }
        return new(walls, door, gratings, inside, lids);
    }

    private static bool IsIronDoor(ushort id, bool upper) => Doors.IsDoor(id) && Doors.Base(id) == BlockIds.IronDoor && Doors.IsUpper(id) == upper;

    /// <summary>Ist die Eisentür zu?</summary>
    public static bool DoorShut(Func<BlockPos, ushort> block, Frame frame) => !Doors.IsOpen(block(frame.At(0, 0, 3)));

    /// <summary>Was am Ofen noch fehlt, oder null, wenn er steht.</summary>
    public static string? Problem(Func<BlockPos, ushort> block, BlockPos coffin)
    {
        if (Find(block, coffin) is not { } frame) return "Der Steinsarg braucht eine zweite Hälfte daneben.";
        var gaps = Missing(block, frame);
        if (gaps.Total == 0) return null;
        var parts = new List<string>();
        if (gaps.Walls > 0) parts.Add($"{gaps.Walls} Feuerziegelmauern");
        if (gaps.Door > 0) parts.Add("die Eisentür");
        if (gaps.Gratings > 0) parts.Add($"{gaps.Gratings} Feuerziegelroste");
        if (gaps.Lids > 0) parts.Add($"{gaps.Lids} Steinsargdeckel");
        if (gaps.Inside > 0) parts.Add($"{gaps.Inside} freie Stellen im Inneren");
        return $"Am Zementationsofen fehlt noch: {string.Join(", ", parts)}.";
    }

    /// <summary>Liegt dieser Haufen unter einem Sarg (zwei Blöcke darunter)? Dann zündet man ihn an.</summary>
    public static bool UnderCoffin(Func<BlockPos, ushort> block, BlockPos pile) => GroundPiles.IsPlace(block(pile)) && IsCoffin(block(pile.Offset(0, 2, 0)));
}
