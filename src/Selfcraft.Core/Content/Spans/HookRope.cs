using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Ein Wurfhaken, der an der Oberkante eines Blocks sitzt; sein Seil hängt an der offenen Seite davor herunter, und man klettert daran wie an einer Seilleiter
/// (<see cref="Ladders.At"/>).
/// </summary>
/// <param name="Edge">Der Block, an dessen Oberkante er hängt.</param>
/// <param name="Facing">Vom Seil zur Wand (<see cref="Facings.Dir"/>).</param>
/// <param name="Length">So viele Blöcke hängt das Seil herunter, gezählt ab der Höhe des Blocks.</param>
public sealed record HookRope(int Id, BlockPos Edge, byte Facing, byte Length)
{
    /// <summary>Länge des Seils, Tempo des Wurfs und Fallbeschleunigung des Hakens; vorläufig.</summary>
    public const int Rope = 16;
    public const double ThrowSpeed = 17, Gravity = 16;

    /// <summary>Näher als das hängt man ihn mit der Hand ein.</summary>
    public const double ByHand = 4;

    /// <summary>Die oberste Zelle, in der das Seil hängt.</summary>
    public BlockPos Top
    {
        get
        {
            var (dx, dz) = Facings.Dir(Facing);
            return Edge.Offset(-dx, 0, -dz);
        }
    }

    /// <summary>Hängt das Seil in dieser Zelle?</summary>
    public bool In(int x, int y, int z) => Top is var t && x == t.X && z == t.Z && y <= t.Y && y > t.Y - Length;

    public IEnumerable<BlockPos> Cells() => Enumerable.Range(0, Length).Select(k => Top.Offset(0, -k, 0));

    /// <summary>Oberes Ende des Seils an der Wand und unteres Ende.</summary>
    public (Vec3d From, Vec3d To) Line()
    {
        var (dx, dz) = Facings.Dir(Facing);
        var t = Top;
        return (new(t.X + 0.5 + dx * 0.4, Edge.Y + 1.0, t.Z + 0.5 + dz * 0.4), new(t.X + 0.5 + dx * 0.36, t.Y + 1 - Length + 0.1, t.Z + 0.5 + dz * 0.36));
    }

    /// <summary>Trifft der Blick Seil oder Haken? Die Entfernung, sonst null.</summary>
    public double? Hit(Vec3d eye, Vec3d look, double reach)
    {
        var (a, b) = Line();
        return new SpanBox(a.X - 0.16, b.Y, a.Z - 0.16, a.X + 0.16, a.Y + 0.2, a.Z + 0.16).Hit(eye, look, reach);
    }

    /// <summary>Findet der Haken an diesem Block Halt: fest und voll, kein Laub, nichts, was sich öffnet?</summary>
    public static bool Grips(ushort id)
    {
        var def = BlockRegistry.Get(id);
        return def.Solid && def.Render == RenderKind.Opaque && def.Material is not BlockMaterial.Leaves && def.Hardness >= 0 && !Falling.IsLoose(id);
    }

    /// <summary>
    /// Der Haken an diesem Block mit dem Seil zur Seite <paramref name="facing"/> (vom Seil zur Wand), oder null: Oben muss Platz zum Hinaufsteigen sein, davor offene Luft.
    /// </summary>
    public static HookRope? At(IBlockAccess world, int id, BlockPos edge, int facing)
    {
        var (dx, dz) = Facings.Dir(facing);
        if (!Grips(Block(world, edge)) || !Free(edge.Offset(0, 1, 0)) || !Free(edge.Offset(0, 2, 0)) || !Free(edge.Offset(-dx, 1, -dz))) return null;
        int length = 0;
        while (length < Rope && Free(edge.Offset(-dx, -length, -dz))) length++;
        return length < 2 ? null : new HookRope(id, edge, (byte)facing, (byte)length);

        bool Free(BlockPos p) => world.IsLoaded(p.X, p.Y, p.Z) && Block(world, p) is var b && !BlockRegistry.IsSolid(b) && !Bulk.Has(b) && !BlockRegistry.IsLiquid(b);
    }

    private static ushort Block(IBlockAccess world, BlockPos p) => world.GetBlock(p.X, p.Y, p.Z);

    /// <summary>Flugbahn: Ort nach <paramref name="t"/> Sekunden.</summary>
    public static Vec3d Flight(Vec3d from, Vec3d look, double t) => from + look * (ThrowSpeed * t) - new Vec3d(0, Gravity / 2 * t * t, 0);

    /// <summary>
    /// Wirft den Haken: wohin er kommt, nach welcher Zeit, und woran er hängen bleibt (null: nirgends, er kommt am Seil zurück). Trifft er eine Wand knapp unter der Kante oder
    /// landet er dahinter, zieht ihn das Seil an die Kante, die zum Werfer zeigt.
    /// </summary>
    public static (Vec3d At, double Time, HookRope? Hook) Throw(IBlockAccess world, int id, Vec3d eye, Vec3d look)
    {
        const double step = 0.01;
        int back = System.Math.Abs(look.X) >= System.Math.Abs(look.Z) ? look.X > 0 ? 1 : 3 : look.Z > 0 ? 2 : 0; // in Wurfrichtung, zur Wand hin
        var last = eye;
        for (double t = step; ; t += step)
        {
            var p = Flight(eye, look, t);
            if ((p - eye).Length > Rope || t > 3) return (last, t, null);
            var cell = p.ToBlockPos();
            if (!world.IsLoaded(cell.X, cell.Y, cell.Z)) return (last, t, null);
            if (!BlockRegistry.IsSolid(Block(world, cell))) { last = p; continue; }
            var from = last.ToBlockPos();
            HookRope? hook = null;
            if (from.Y > cell.Y || from == cell) // obenauf gelandet: zum Werfer hin ziehen, bis es hinuntergeht
            {
                var (dx, dz) = Facings.Dir(back);
                for (int k = 0; k < 6 && hook is null; k++)
                {
                    var at = cell.Offset(-dx * k, 0, -dz * k);
                    if (!BlockRegistry.IsSolid(Block(world, at)) || BlockRegistry.IsSolid(Block(world, at.Offset(0, 1, 0)))) break;
                    hook = At(world, id, at, back);
                }
            }
            else if (from.Y == cell.Y) // gegen die Wand: bis einen Block darüber greift er noch über die Kante
            {
                int side = from.X != cell.X ? cell.X > from.X ? 1 : 3 : cell.Z > from.Z ? 2 : 0;
                hook = At(world, id, cell, side) ?? At(world, id, cell.Offset(0, 1, 0), side);
            }
            return (last, t, hook);
        }
    }
}
