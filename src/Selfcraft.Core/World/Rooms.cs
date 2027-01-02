using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Wo ein Spieler gerade steht, für die Info-Tafel: draußen oder in was für einem Raum.</summary>
public enum RoomKind : byte { Outdoors, Room, Cellar, Greenhouse }

/// <summary>Was die Raumsuche über die Umgebung eines Blocks weiß.</summary>
public readonly record struct RoomInfo(bool IsRoom, bool IsCellar, int Cells, double SkylightShare, int CoolingWalls, int OtherWalls)
{
    /// <summary>
    /// Wie stark ein Keller die Temperatur zu <see cref="Items.Farming.CellarTemperature"/> zieht (Vintage Story):
    /// 1 − 0,4 × Himmelslicht-Anteil − 0,5 × min(1, andere Wände / kühlende Wände).
    /// </summary>
    public double SoilWeight => !IsCellar ? 0
        : System.Math.Clamp(1 - 0.4 * SkylightShare - 0.5 * System.Math.Clamp(CoolingWalls == 0 ? 1 : (double)OtherWalls / CoolingWalls, 0, 1), 0, 1);
}

/// <summary>
/// Raumsuche für die Wärme (<see cref="Thermal"/>): Türen, Tore, Fenster und Klappen grenzen den Raum auch offen ab, und das Dach darf Löcher
/// haben, solange es weniger als ein Viertel ist (wie in RimWorld). Dazu meldet sie, was offen steht.
/// </summary>
public sealed class RoomOpenings
{
    /// <summary>Flächen, an denen etwas offen steht.</summary>
    public int Openings;

    /// <summary>Säulen ohne Dach und alle Säulen.</summary>
    public int Holes, Columns;

    /// <summary>Ein Viertel oder mehr ohne Dach: Der umschlossene Platz gilt als draußen.</summary>
    public bool TooOpen;
}

/// <summary>
/// Räume wie in Vintage Story (RoomRegistry): Vom Block aus werden die freien Blöcke gefüllt, bis feste Wände sie umschließen.
/// Läuft die Füllung weiter als 14 Blöcke in eine Richtung, ist es kein Raum (es gibt einen Ausgang). Ein kleiner Raum
/// (innen höchstens 7 × 7 × 7, oder eine Seite bis 9 bei höchstens 150 Blöcken) ist ein Keller. Wände aus Stein, Erde, Erz und
/// Ton kühlen, andere nicht. Treppen und Halbblöcke halten dort dicht, wo sie an die Blockgrenze reichen; ihre offene Hälfte gehört zum
/// Raum, zählt aber nicht für seine Größe. Ein Rauchabzug, der ins Freie zieht (<see cref="Flues"/>), schließt ihn ab wie eine Decke.
/// </summary>
public static class Rooms
{
    public const int MaxSize = 14;
    public const int CellarSize = 7, CellarLongSide = 9, CellarMaxCells = 150;

    /// <summary>Ein Raum aus weniger freien Blöcken, den nur ein gemauerter Schacht mit dem Himmel verbindet, ist eine schmale Grube und kein Raum.</summary>
    public const int PitCells = 4;

    /// <param name="cells">Auf Wunsch die freien Blöcke des Raums, auch halb gefüllte (nur gültig, wenn es ein Raum ist).</param>
    /// <param name="flues">
    /// Auf Wunsch die unterste Zelle jedes ziehenden Rauchabzugs, der von unten in den Raum mündet (<see cref="Flues"/>); nur gültig, wenn es ein
    /// Raum ist. Abgeschlossen ist der Raum dort auch ohne diese Liste, und die Zellen des Zugs gehören nie zu ihm.
    /// </param>
    /// <param name="scan">Für die Wärme (siehe <see cref="RoomOpenings"/>).</param>
    public static RoomInfo Find(IBlockAccess world, BlockPos start, HashSet<BlockPos>? cells = null, List<BlockPos>? flues = null, RoomOpenings? scan = null)
    {
        flues?.Clear();
        var columns = scan is null ? null : new HashSet<(int, int)>();
        var holes = scan is null ? null : new HashSet<(int, int)>();
        var chimneys = scan is null ? null : new HashSet<(int, int)>();
        var tops = scan is null ? null : new Dictionary<(int, int), int>();
        var seen = cells ?? new HashSet<BlockPos>();
        seen.Clear();
        seen.Add(start);
        var queue = new Queue<(BlockPos At, ushort Id, Entry By)>(64);
        queue.Enqueue((start, world.GetBlock(start.X, start.Y, start.Z), Entry.Upright));
        int minX = start.X, maxX = start.X, minY = start.Y, maxY = start.Y, minZ = start.Z, maxZ = start.Z;
        int cooling = 0, other = 0, sky = 0;
        // Größe des Raums ohne die halb gefüllten Blöcke
        int x0 = int.MaxValue, x1 = int.MinValue, y0 = int.MaxValue, y1 = int.MinValue, z0 = int.MaxValue, z1 = int.MinValue;
        int count = 0;
        bool shaft = false;
        while (queue.Count > 0)
        {
            var (p, own, by) = queue.Dequeue();
            bool part = Shapes.Is(own);
            // Erst die vier Seiten: Sind sie alle zu, kann das hier ein gemauerter Schacht sein
            int cool = 0, warm = 0;
            bool wide = by == Entry.Side;
            for (int s = 0; s < 4; s++)
            {
                int k = Sides[s];
                var d = Neighbors[k];
                var n = new BlockPos(p.X + d.X, p.Y, p.Z + d.Z);
                if (seen.Contains(n)) continue;
                ushort id = world.GetBlock(n.X, n.Y, n.Z);
                int gap = part ? Shapes.GapTo(world, p, own, k) : 15;
                int shutter = Content.EpochWindows.ShutterBetween(own, id, k); // ein Fensterladen vor einem Loch ohne Scheibe (Content/Handcraft/EpochWindows.cs)
                bool shut = scan is not null && (Thermal.Shuts(id) || shutter == 1);
                if (gap == 0 || shut || shutter == 2 || id != BlockIds.Air && (Shapes.Is(id) ? (gap & Shapes.GapTo(world, n, id, k ^ 1)) == 0 : Closes(world, n, id, d)))
                {
                    if (shut && shutter != 2 && !Content.EpochWindows.Shuttered(world, n, id, k)) scan!.Openings++;
                    if (IsCooling(gap == 0 ? own : id)) cool++;
                    else warm++;
                    continue;
                }
                wide = true;
                seen.Add(n);
                minX = System.Math.Min(minX, n.X); maxX = System.Math.Max(maxX, n.X);
                minZ = System.Math.Min(minZ, n.Z); maxZ = System.Math.Max(maxZ, n.Z);
                if (maxX - minX >= MaxSize || maxZ - minZ >= MaxSize) return default;
                queue.Enqueue((n, id, Entry.Side));
            }
            if (by == Entry.Risen)
            {
                if (!wide && Flues.CanBeShaft(own) && Walled(world, p, own) && Flues.MouthAbove(world, p) is not null)
                {
                    // Die Öffnung ist zu wie eine Decke: Der Zug gehört nicht zum Raum
                    seen.Remove(p);
                    flues?.Add(p);
                    chimneys?.Add((p.X, p.Z));
                    shaft = true;
                    other++;
                    continue;
                }
                maxY = System.Math.Max(maxY, p.Y);
                if (maxY - minY >= MaxSize) return default;
            }
            cooling += cool;
            other += warm;
            bool bare = false;
            if (scan is not null)
            {
                if (!tops!.TryGetValue((p.X, p.Z), out int top)) tops[(p.X, p.Z)] = top = Thermal.RoofTop(world, p.X, p.Z);
                bare = p.Y >= top;
            }
            if (scan is not null)
            {
                columns!.Add((p.X, p.Z));
                if (bare) holes!.Add((p.X, p.Z));
            }
            if (!part)
            {
                count++;
                if (SeesSky(world, p)) sky++;
                x0 = System.Math.Min(x0, p.X); x1 = System.Math.Max(x1, p.X);
                y0 = System.Math.Min(y0, p.Y); y1 = System.Math.Max(y1, p.Y);
                z0 = System.Math.Min(z0, p.Z); z1 = System.Math.Max(z1, p.Z);
            }
            for (int k = 2; k < 4; k++)
            {
                var d = Neighbors[k];
                var n = new BlockPos(p.X, p.Y + d.Y, p.Z);
                if (seen.Contains(n)) continue;
                if (!WorldConstants.IsInsideHeight(n.Y)) return default;
                ushort id = world.GetBlock(n.X, n.Y, n.Z);
                int gap = part ? Shapes.GapTo(world, p, own, k) : 15;
                bool shut = scan is not null && Thermal.Shuts(id);
                if (gap == 0 || shut || id != BlockIds.Air && (Shapes.Is(id) ? (gap & Shapes.GapTo(world, n, id, k ^ 1)) == 0 : Closes(world, n, id, d)))
                {
                    if (shut) scan!.Openings++;
                    if (IsCooling(gap == 0 ? own : id)) cooling++;
                    else other++;
                    if (k == 2 && flues is not null && gap != 0 && Flues.IsBlock(world, n, id) && Flues.MouthAbove(world, n) is not null)
                    {
                        flues.Add(n);
                        chimneys?.Add((n.X, n.Z));
                    }
                    continue;
                }
                // Durch ein Loch im Dach geht es nicht weiter nach oben, sonst liefe die Suche ins Freie; in einen Schacht schon
                if (k == 2 && bare && !(Flues.CanBeShaft(id) && Walled(world, n, id) && Flues.MouthAbove(world, n) is not null)) continue;
                seen.Add(n);
                // Nur was aus einem Raum aufsteigt, ist ein Zug: Eine schmale Grube steht auf ihrem eigenen Boden
                var entry = k == 2 && (wide || by == Entry.Risen || !Walled(world, p, own)) ? Entry.Risen : Entry.Upright;
                if (entry == Entry.Upright)
                {
                    minY = System.Math.Min(minY, n.Y); maxY = System.Math.Max(maxY, n.Y);
                    if (maxY - minY >= MaxSize) return default;
                }
                queue.Enqueue((n, id, entry));
            }
        }
        if (count == 0) return default; // nur halb gefüllte Blöcke: kein Raum
        if (shaft && count < PitCells) return default;
        if (scan is not null)
        {
            holes!.ExceptWith(chimneys!);
            (scan.Holes, scan.Columns) = (holes.Count, columns!.Count);
            scan.TooOpen = holes.Count >= columns.Count * Thermal.OpenShare;
            if (scan.TooOpen) return default;
        }
        int sx = x1 - x0 + 1, sy = y1 - y0 + 1, sz = z1 - z0 + 1;
        int longSides = (sx > CellarSize ? 1 : 0) + (sy > CellarSize ? 1 : 0) + (sz > CellarSize ? 1 : 0);
        bool small = longSides == 0 || longSides == 1 && System.Math.Max(sx, System.Math.Max(sy, sz)) <= CellarLongSide && count <= CellarMaxCells;
        return new RoomInfo(true, small, count, (double)sky / count, cooling, other);
    }

    /// <summary>Wie die Suche in eine Zelle kam: von der Seite, senkrecht, oder aus einem Raum nach oben (dann kann sie die unterste eines Schachts sein).</summary>
    private enum Entry : byte { Side, Upright, Risen }

    private static readonly int[] Sides = [0, 1, 4, 5];

    /// <summary>Ist die Zelle auf allen vier Seiten zu? Auch eine Zelle des Raums kann hinter der ganzen Fläche eines aufrechten Halbblocks liegen.</summary>
    internal static bool Walled(IBlockAccess world, BlockPos p, ushort own)
    {
        foreach (int k in Sides)
            if (!Parts(world, p, own, k)) return false;
        return true;
    }

    /// <summary>
    /// Ist der Block an der Stelle <paramref name="p"/> (<paramref name="own"/>) von seinem Nachbarn nach <paramref name="k"/>
    /// (<see cref="PowerNet.Dirs"/>) getrennt: durch eine Wand oder die ganze Fläche eines Bauteils?
    /// </summary>
    private static bool Parts(IBlockAccess world, BlockPos p, ushort own, int k)
    {
        int gap = Shapes.GapTo(world, p, own, k);
        if (gap == 0) return true;
        var d = Neighbors[k];
        var n = new BlockPos(p.X + d.X, p.Y + d.Y, p.Z + d.Z);
        ushort id = world.GetBlock(n.X, n.Y, n.Z);
        return id != BlockIds.Air && (Shapes.Is(id) ? (gap & Shapes.GapTo(world, n, id, k ^ 1)) == 0 : Closes(world, n, id, d));
    }

    /// <summary>In der Reihenfolge von <see cref="PowerNet.Dirs"/>.</summary>
    private static readonly BlockPos[] Neighbors =
        [new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1)];

    /// <summary>Schließt der Block den Raum ab? Feste, undurchsichtige Blöcke, geschlossene Türen, Falltüren und Rolltore.</summary>
    public static bool IsWall(ushort id) =>
        Steam.IsMain(id) // ihre Dämmung füllt das Loch in der Wand, durch das sie geht
        || Content.HearthIds.IsFirebox(id) || Content.HearthIds.IsTop(id) // Kachelofen: gemauert, er darf in der Wand stehen und zwei Räume heizen
        || BlockRegistry.IsSolid(id) && (BlockRegistry.IsOpaque(id) || Doors.IsDoor(id) || BigGates.Is(id) || Fences.Is(id)
            || BlockRegistry.Get(id).Render == RenderKind.Box || Gates.ClosesRoom(id) || Content.JoineryIds.IsBarHatch(id) || Glazing.IsGlass(id) || Content.EpochWindows.IsMembrane(id) && !Content.EpochWindows.IsOpen(id) || Glazing.IsVent(id) && !Glazing.IsOpenVent(id) || Built.ClosesRoom(id))
        && !BlockRegistry.IsLiquid(id);

    /// <summary>
    /// Schließt der Block an der Stelle <paramref name="p"/> den Raum ab, wenn man in Richtung <paramref name="d"/> auf ihn trifft? Wie
    /// <see cref="IsWall"/>; ein gemeißelter Block hält dicht, solange kein Loch ganz durch ihn hindurchgeht (eine Rille für ein Kabel macht
    /// den Keller nicht undicht). Ein Loch von unten nach oben mit dichten Seiten ist ein Rauchabzug (<see cref="Flues"/>) und hält ebenfalls dicht.
    /// </summary>
    public static bool Closes(IBlockAccess world, BlockPos p, ushort id, BlockPos d)
    {
        if (BlockRegistry.IsOpaque(id)) return BlockRegistry.IsSolid(id); // die meisten Wände, dasselbe wie IsWall
        if (!Chiseled.Is(id)) return IsWall(id);
        if (id == BlockIds.Construct) return false; // ein offener Rahmen
        if (world is not IShapeAccess shapes || shapes.ShapeAt(p) is not { } bits) return true;
        return d.Y != 0 && Chiseled.IsFlue(bits) || !GoesThrough(bits, d);
    }

    private static bool GoesThrough(byte[] bits, BlockPos d)
    {
        int through = d.X != 0 ? Chiseled.FacePosX | Chiseled.FaceNegX : d.Y != 0 ? Chiseled.FaceUp | Chiseled.FaceDown : Chiseled.FacePosZ | Chiseled.FaceNegZ;
        return (Chiseled.OpenFaces(bits) & through) == through;
    }

    /// <summary>Kühlt die Wand (Stein, Erde, Erz, Ton und Ziegel)?</summary>
    public static bool IsCooling(ushort id) => BlockRegistry.Get(id).Material is BlockMaterial.Stone or BlockMaterial.Soil;

    /// <summary>Sieht der Block den Himmel (nichts Undurchsichtiges darüber)? Durch ein Loch in einem gemeißelten Block sieht er ihn, auch durch einen Zug.</summary>
    public static bool SeesSky(IBlockAccess world, BlockPos p)
    {
        for (int y = p.Y + 1; y < WorldConstants.WorldHeight; y++)
            if (world.GetBlock(p.X, y, p.Z) is var id and not BlockIds.Air && (BlockRegistry.IsOpaque(id) || Built.CoversSky(id) || Gates.IsHatch(id) && Gates.ClosesRoom(id) || Chiseled.Is(id) && Covers(world, new BlockPos(p.X, y, p.Z), id))) return false;
        return true;
    }

    /// <summary>Verdeckt der gemeißelte Block den Himmel, weil kein Loch von oben nach unten durch ihn geht?</summary>
    private static bool Covers(IBlockAccess world, BlockPos p, ushort id) =>
        id != BlockIds.Construct && !MoreCuts.IsClear(id) && (world is not IShapeAccess shapes || shapes.ShapeAt(p) is not { } bits || !GoesThrough(bits, new BlockPos(0, 1, 0)));
}
