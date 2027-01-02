using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Rauchabzüge (Wunsch des Nutzers): Ein Zug ist eine senkrechte Säule aus Zugblöcken, in beliebiger Mischung. Zugblöcke sind der
/// Schornsteinblock (<see cref="Shapes.IsChimney"/>), ein gemeißelter Block, durch den ein Loch von unten nach oben geht und dessen Seiten
/// dicht sind (<see cref="Chiseled.IsFlue"/>), und der gemauerte Schacht: eine Luftzelle, die auf allen vier Seiten geschlossen ist, auch neben
/// einem aufrechten Halbblock. Aus reinem Schacht zählt er erst ab <see cref="ShaftHeight"/> Blöcken; ein bloßes Loch im Dach bleibt ein Loch.
/// Er zieht nur, wenn seine Mündung unter freiem Himmel liegt. Für die Raumsuche (<see cref="Rooms.Find"/>) ist ein ziehender Zug zu wie
/// eine Decke: Der Rauch geht hinaus, die Wärme bleibt.
/// </summary>
public static class Flues
{
    /// <summary>So hoch muss ein Schacht ohne Schornsteinblock und gemeißelten Block mindestens sein.</summary>
    public const int ShaftHeight = 2;

    /// <summary>So hoch über einem Feuer sucht <see cref="LowestOver"/> den Zug: so hoch, wie ein Raum sein kann.</summary>
    public const int Reach = Rooms.MaxSize;

    private enum Part : byte { None, Shaft, Block }

    /// <summary>
    /// Die Luftzelle über der Mündung des Zugs, dessen unterste Zelle <paramref name="lowest"/> ist; null, wenn dort kein Zug beginnt oder er
    /// nicht zieht (zugesetzt, unter einem Dach, zu niedriger Schacht).
    /// </summary>
    public static BlockPos? MouthAbove(IBlockAccess world, BlockPos lowest)
    {
        var p = lowest;
        int height = 0;
        bool blocks = false;
        if (Through(world, p) is { } beside) return Turns(world, beside) ? MouthAbove(world, beside) : null;
        for (Part part; WorldConstants.IsInsideHeight(p.Y) && (part = PartAt(world, p)) != Part.None; p = p.Offset(0, 1, 0), height++)
        {
            if (height > 0 && Through(world, p) is { } wall) return Turns(world, wall) ? MouthAbove(world, wall) : null; // Ofenrohrknie: neben ihm geht es weiter
            if (height > 0 && !Meets(world, p.Offset(0, -1, 0), p)) return null;
            blocks |= part == Part.Block;
        }
        if (height == 0 || !blocks && height < ShaftHeight || !WorldConstants.IsInsideHeight(p.Y)) return null;
        if (!Meets(world, p.Offset(0, -1, 0), p)) return null;
        for (int y = p.Y; y < WorldConstants.WorldHeight; y++)
            if (world.GetBlock(p.X, y, p.Z) is var id and not BlockIds.Air && Lids(world, new BlockPos(p.X, y, p.Z), id, mouth: y == p.Y)) return null;
        return p;
    }

    /// <summary>
    /// Die unterste Zelle eines ziehenden Zugs senkrecht über dem Feuer <paramref name="fire"/>, durch freie Zellen hindurch und höchstens
    /// <see cref="Reach"/> Blöcke hoch, sonst null. Der Zug darf auch gleich auf Ofen, Herd oder Esse sitzen.
    /// </summary>
    public static BlockPos? LowestOver(IBlockAccess world, BlockPos fire)
    {
        for (int up = 1; up <= Reach && WorldConstants.IsInsideHeight(fire.Y + up); up++)
        {
            var p = fire.Offset(0, up, 0);
            if (up > 1 && !Meets(world, p.Offset(0, -1, 0), p)) return null;
            var part = PartAt(world, p);
            if (part != Part.None && MouthAbove(world, p) is not null) return p;
            if (part == Part.Block) return null; // zugesetzt ist er eine Decke
            if (part == Part.None && world.GetBlock(p.X, p.Y, p.Z) is var id and not BlockIds.Air && Lids(world, p, id, mouth: true)) return null;
        }
        return null;
    }

    /// <summary>Die Zelle, in die ein Ofenrohrknie (<see cref="Content.HearthIds.Elbow"/>) hier den Rauch leitet; null, wenn keines dasteht.</summary>
    private static BlockPos? Through(IBlockAccess world, BlockPos p)
    {
        ushort id = world.GetBlock(p.X, p.Y, p.Z);
        if (!Content.HearthIds.IsElbow(id)) return null;
        var (dx, dz) = Facings.Dir(Content.HearthIds.FacingOf(id));
        return p.Offset(dx, 0, dz);
    }

    /// <summary>Nimmt diese Zelle den Rauch von der Seite auf? Ein zweites Knie nicht.</summary>
    private static bool Turns(IBlockAccess world, BlockPos p) => !Content.HearthIds.IsElbow(world.GetBlock(p.X, p.Y, p.Z)) && PartAt(world, p) != Part.None;

    /// <summary>Schornsteinblock oder gemeißelter Block mit einem Zug darin? Beide sind für einen Raum immer Wand, ob sie ziehen oder nicht.</summary>
    public static bool IsBlock(IBlockAccess world, BlockPos p, ushort id) =>
        Shapes.IsChimney(id) || Content.HearthIds.IsTop(id) || Content.HearthIds.IsPipe(id) || Chiseled.Is(id) && id != BlockIds.Construct && world is IShapeAccess shapes && shapes.ShapeAt(p) is { } bits && Chiseled.IsFlue(bits);

    /// <summary>Kann eine Zelle mit diesem Block zu einem gemauerten Schacht gehören? Nur Luft, auch die neben einem aufrechten Halbblock.</summary>
    public static bool CanBeShaft(ushort id) => id == BlockIds.Air || Shapes.IsSlab(id) && Shapes.SideOf(id) >= 2;

    private static Part PartAt(IBlockAccess world, BlockPos p)
    {
        ushort id = world.GetBlock(p.X, p.Y, p.Z);
        if (!CanBeShaft(id)) return IsBlock(world, p, id) ? Part.Block : Part.None;
        return Rooms.Walled(world, p, id) ? Part.Shaft : Part.None;
    }

    /// <summary>Geht es von <paramref name="low"/> in die Zelle darüber? Zwei aufrechte Halbblöcke übereinander können sich gegenseitig zusetzen.</summary>
    private static bool Meets(IBlockAccess world, BlockPos low, BlockPos high) =>
        (Open(world, low, 2) & Open(world, high, 3)) != 0;

    private static int Open(IBlockAccess world, BlockPos p, int dir) =>
        world.GetBlock(p.X, p.Y, p.Z) is var id && Shapes.Is(id) && !Shapes.IsChimney(id) ? Shapes.GapTo(world, p, id, dir) : 15;

    /// <summary>Endet Rauch, der im Raum aufsteigt, unter diesem Block? Laub lässt ihn durch.</summary>
    public static bool Stops(IBlockAccess world, BlockPos p, ushort id) => Lids(world, p, id, mouth: false);

    /// <summary>Hält der Block Rauch auf, der von unten kommt? Laub nur, wenn es gleich auf der Mündung sitzt (<paramref name="mouth"/>).</summary>
    private static bool Lids(IBlockAccess world, BlockPos p, ushort id, bool mouth)
    {
        if (BlockRegistry.IsLiquid(id)) return true;
        if (Trees.IsLeaves(id)) return mouth;
        if (Shapes.Is(id)) return (Shapes.GapTo(world, p, id, 3) & Shapes.GapTo(world, p, id, 2)) == 0;
        return BlockRegistry.IsOpaque(id) || Built.CoversSky(id) || Rooms.Closes(world, p, id, new BlockPos(0, 1, 0));
    }
}
