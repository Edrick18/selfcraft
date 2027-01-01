using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Bauarten der Leiter; die Reihenfolge entspricht den Kennungen ab <see cref="BlockIds.StickLadder"/>.</summary>
public enum LadderKind : byte { Stick, Wood, Rope, Iron }

/// <summary>
/// Leitern (Vorbild Vintage Story: Holzleiter und Seilleiter, hier dazu eine einfache aus Stöcken und eine aus Eisen). Jede Art hat vier Richtungen:
/// die Richtung zeigt zur Wand, an deren Seite die Leiter liegt (0 = Norden −Z, 1 = Osten +X, 2 = Süden +Z, 3 = Westen −X). Die Leiter ist kein
/// fester Block, man geht durch sie hindurch und klettert in ihr (<c>Physics.PlayerBody</c>).
///
/// Halt: Jede Sprosse braucht eine Wand dahinter oder hängt an den Sprossen derselben Richtung. Stock- und Holzleiter stehen (auf dem Boden oder
/// auf einer Sprosse darunter, sie wachsen nach oben), die Seilleiter hängt (unter einem festen Block oder an einer Sprosse darüber, sie rollt sich
/// nach unten aus), die Eisenleiter kann beides. Verliert eine Sprosse den Halt, fällt sie als Gegenstand herunter.
/// </summary>
public static class Ladders
{
    public const int Kinds = 4;

    /// <summary>So weit (Blöcke) sucht die Halt-Prüfung höchstens an einer Leiter entlang.</summary>
    public const int MaxRun = 256;

    /// <summary>So dick ist der Kasten einer Leiter an der Wand (Pixel).</summary>
    public const byte Depth = 3;

    public static bool Is(ushort id) => WoodVariants.Oak(id) is var oak && oak >= BlockIds.StickLadder && oak < BlockIds.StickLadder + Kinds * 4; // die Holzleiter in jedem Holz

    public static LadderKind KindOf(ushort id) => (LadderKind)((WoodVariants.Oak(id) - BlockIds.StickLadder) / 4);

    /// <summary>Richtung zur Wand (0 bis 3, siehe <see cref="Facings.Dir"/>).</summary>
    public static int Facing(ushort id) => (WoodVariants.Oak(id) - BlockIds.StickLadder) & 3;

    /// <summary>Der Gegenstand (und die Grundkennung) einer Art: ihre Richtung Norden.</summary>
    public static ushort ItemOf(LadderKind kind) => (ushort)(BlockIds.StickLadder + (int)kind * 4);

    public static ushort Make(LadderKind kind, int facing) => (ushort)(ItemOf(kind) + (facing & 3));

    /// <summary>Gegenstand zu einer Sprosse, im selben Holz.</summary>
    public static ushort ItemOf(ushort id) => (ushort)(id - Facing(id));

    /// <summary>Sprosse aus diesem Gegenstand (er bestimmt Art und Holz).</summary>
    public static ushort MakeFrom(ushort item, int facing) => (ushort)(ItemOf(item) + (facing & 3));

    /// <summary>Kommt man von unten und steht die Sprosse auf der darunter?</summary>
    public static bool Stands(LadderKind kind) => kind != LadderKind.Rope;

    /// <summary>Hält sich die Sprosse an der darüber (oder unter einem festen Block)?</summary>
    public static bool Hangs(LadderKind kind) => kind is LadderKind.Rope or LadderKind.Iron;

    /// <summary>Steiggeschwindigkeit in Blöcken je Sekunde (bessere Leitern sind schneller).</summary>
    public static double Speed(LadderKind kind) => kind switch
    {
        LadderKind.Stick => 1.7,
        LadderKind.Rope => 2.0,
        LadderKind.Wood => 2.4,
        _ => 3.2,
    };

    /// <summary>Kasten der Leiter in Pixeln (0 bis 16), an der Wandseite der Zelle: für Auswahlrahmen und Blickstrahl.</summary>
    public static (byte X0, byte Y0, byte Z0, byte X1, byte Y1, byte Z1) Box(int facing) => (facing & 3) switch
    {
        0 => (1, 0, 0, 15, 16, Depth),
        1 => (16 - Depth, 0, 1, 16, 16, 15),
        2 => (1, 0, 16 - Depth, 15, 16, 16),
        _ => (0, 0, 1, Depth, 16, 15),
    };

    /// <summary>
    /// Hält der Block eine Leiter? Alles Feste, aber keine Falltüren und Tore (beim Öffnen fiele sie ab), Treppen und Halbblöcke nur mit einer
    /// ganzen Seite. <paramref name="dir"/>: Richtung von der Leiter zum Block.
    /// </summary>
    private static bool Carries(IBlockAccess world, BlockPos p, int dir) =>
        world.GetBlock(p.X, p.Y, p.Z) is var id && BlockRegistry.IsSolid(id) && !Gates.Is(id) && !BigGates.Is(id) && Built.Holds(world, p, id, side: dir is not (2 or 3), dir);

    /// <summary>Steht an der Wandseite der Zelle ein fester Block (ungeladene Nachbarn gelten als Halt)?</summary>
    private static bool HasWall(IBlockAccess world, BlockPos pos, int facing)
    {
        var wall = PowerNet.Step(pos, PowerNet.FacingDir(facing));
        return !world.IsLoaded(wall.X, wall.Y, wall.Z) || Carries(world, wall, PowerNet.FacingDir(facing));
    }

    /// <summary>Hält eine Sprosse der Art <paramref name="kind"/> in Richtung <paramref name="facing"/> an dieser Stelle (der Platz selbst zählt nicht)?</summary>
    public static bool Holds(IBlockAccess world, BlockPos pos, LadderKind kind, int facing) =>
        HasWall(world, pos, facing)
        || Stands(kind) && Along(world, pos, facing, -1)
        || Hangs(kind) && Along(world, pos, facing, 1);

    /// <summary>
    /// Sucht in Richtung <paramref name="step"/> (−1 nach unten, +1 nach oben) entlang der Sprossen derselben Richtung nach einer mit Wand dahinter,
    /// am Ende nach einem festen Block (Boden bzw. Decke). Nur Sprossen, die sich selbst in diese Richtung halten, tragen weiter.
    /// </summary>
    private static bool Along(IBlockAccess world, BlockPos pos, int facing, int step)
    {
        var p = pos;
        for (int i = 0; i < MaxRun; i++)
        {
            p = p.Offset(0, step, 0);
            if (!world.IsLoaded(p.X, p.Y, p.Z)) return true;
            ushort id = world.GetBlock(p.X, p.Y, p.Z);
            if (!Is(id) || Facing(id) != facing || !(step < 0 ? Stands(KindOf(id)) : Hangs(KindOf(id))))
                return Carries(world, p, step < 0 ? 3 : 2) || step > 0 && Gates.IsHatch(id); // unter einer Falltür hängt sie am Rahmen, ob offen oder zu
            if (HasWall(world, p, facing)) return true;
        }
        return false;
    }

    /// <summary>
    /// Die Leiter, in der ein Körper mit den Füßen bei <paramref name="feet"/> gerade steckt, oder null: die Zelle in der Körpermitte zuerst, sonst
    /// an den Füßen. Mit <paramref name="below"/> auch die Sprosse knapp darunter (wer nicht auf festem Boden steht, hält sich noch am obersten Holm).
    /// </summary>
    public static (LadderKind Kind, int Facing, BlockPos Pos)? At(IBlockAccess world, Vec3d feet, bool below)
    {
        int x = (int)System.Math.Floor(feet.X), z = (int)System.Math.Floor(feet.Z);
        int lowest = (int)System.Math.Floor(feet.Y - (below ? 0.15 : 0));
        var ropes = world is ChunkMap { Spans: { HasHooks: true } spans } ? spans : null; // Seil eines Wurfhakens
        for (int y = (int)System.Math.Floor(feet.Y + 0.9); y >= lowest; y--)
        {
            ushort id = world.GetBlock(x, y, z);
            if (Is(id)) return (KindOf(id), Facing(id), new BlockPos(x, y, z));
            if (Gates.RungOf(world, x, y, z, id) is { } rung) return (KindOf(rung), Facing(rung), new BlockPos(x, y, z)); // durch die offene Falltür
            if (ropes?.RopeIn(new BlockPos(x, y, z)) is { } hook) return (LadderKind.Rope, hook.Facing, new BlockPos(x, y, z));
        }
        return null;
    }

    /// <summary>
    /// Der freie Platz, an dem die Leiter, zu der <paramref name="rung"/> gehört, in Richtung <paramref name="step"/> weiterwachsen kann, oder null:
    /// die erste Zelle hinter den Sprossen derselben Richtung, wenn sie ersetzbar ist und eine Sprosse der Art <paramref name="kind"/> dort hielte.
    /// </summary>
    public static BlockPos? Extension(IBlockAccess world, BlockPos rung, LadderKind kind, int step)
    {
        ushort id = world.GetBlock(rung.X, rung.Y, rung.Z);
        if (!Is(id)) return null;
        int facing = Facing(id);
        var p = rung;
        for (int i = 0; i < MaxRun; i++)
        {
            p = p.Offset(0, step, 0);
            if (!WorldConstants.IsInsideHeight(p.Y) || !world.IsLoaded(p.X, p.Y, p.Z)) return null;
            ushort next = world.GetBlock(p.X, p.Y, p.Z);
            if (Is(next) && Facing(next) == facing) continue;
            var def = BlockRegistry.Get(next);
            return def.Replaceable && !BlockRegistry.IsLiquid(next) && Holds(world, p, kind, facing) ? p : null;
        }
        return null;
    }
}
