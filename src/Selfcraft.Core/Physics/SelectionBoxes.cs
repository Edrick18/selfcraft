using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>
/// Trefferkästen wie in Vintage Story: Worauf man zielt, ist so groß wie das Ding, nicht der ganze Würfel. Maße in Sechzehnteln.
/// Nur fürs Zielen; Kollision und Sichtlinien bleiben, wie sie sind.
/// </summary>
public static class SelectionBoxes
{
    private static readonly ConcurrentDictionary<ushort, GateBox[]?> Cache = new();

    /// <summary>Die Kästen des Blocks, oder null für den vollen Würfel.</summary>
    public static IReadOnlyList<GateBox>? Of(IBlockAccess world, BlockPos pos, ushort id) =>
        Shapes.IsStair(id) || Shapes.IsSlab(id) ? Shapes.BoxesOf(Shapes.Octants(world, pos, id)) : Cache.GetOrAdd(id, Build);

    /// <summary>Der eine Kasten um alle, für den Rahmen.</summary>
    public static GateBox Around(IReadOnlyList<GateBox> boxes) => new(boxes.Min(b => b.X0), boxes.Min(b => b.Y0), boxes.Min(b => b.Z0),
        boxes.Max(b => b.X1), boxes.Max(b => b.Y1), boxes.Max(b => b.Z1));

    private static GateBox[]? Build(ushort id)
    {
        // Wer eigene Maße hat (Truhe, Ofen, Gussform, Leiter), wird in ihnen getroffen, wie ihn der Rahmen zeigt.
        // Vintage Story: lose Steine 0,125 hoch, Blumen 0,125 bis 0,875, Rohrkolben ein voller Block
        var def = BlockRegistry.Get(id);
        var (x0, y0, z0, x1, y1, z1) = def.Box;
        if ((x0, y0, z0, x1, y1, z1) != (0, 0, 0, 16, 16, 16)) return [new(x0, y0, z0, x1, y1, z1)];
        return def.Render switch
        {
            RenderKind.Pebble => [new(0, 0, 0, 16, 2, 16)],
            RenderKind.Torch => [new(5, 0, 5, 11, 11, 11)],
            RenderKind.Plant when Mushrooms.Of(id) is not null || id >= BlockIds.Flower0 && id < BlockIds.Flower0 + BlockIds.FlowerKinds => [new(2, 0, 2, 14, 12, 14)],
            RenderKind.Model => Bounds(Models.Block(id)),
            _ => null,
        };
    }

    /// <summary>Kasten um ein Modell; dünne Teile bekommen mindestens 4 Sechzehntel, damit man sie trifft.</summary>
    private static GateBox[]? Bounds(IReadOnlyList<ModelBox>? model)
    {
        if (model is not { Count: > 0 }) return null;
        var (x0, x1) = Span(model.Min(b => b.X0), model.Max(b => b.X1));
        var (y0, y1) = Span(model.Min(b => b.Y0), model.Max(b => b.Y1));
        var (z0, z1) = Span(model.Min(b => b.Z0), model.Max(b => b.Z1));
        return (x0, y0, z0, x1, y1, z1) == (0, 0, 0, 16, 16, 16) ? null : [new(x0, y0, z0, x1, y1, z1)];
    }

    private static (byte Lo, byte Hi) Span(float lo, float hi)
    {
        int a = System.Math.Clamp((int)System.Math.Floor(lo), 0, 16), b = System.Math.Clamp((int)System.Math.Ceiling(hi), 0, 16);
        if (b - a < 4)
        {
            a = System.Math.Clamp((a + b) / 2 - 2, 0, 12);
            b = a + 4;
        }
        return ((byte)a, (byte)b);
    }

    /// <summary>Wo der Strahl (ab <paramref name="from"/> im Block, Länge 1) zuerst einen Kasten trifft; null, wenn er vorbeigeht.</summary>
    public static (double T, int Nx, int Ny, int Nz)? Hit(IReadOnlyList<GateBox> boxes, Vec3d from, Vec3d dir)
    {
        (double T, int Nx, int Ny, int Nz)? best = null;
        foreach (var b in boxes)
        {
            double enter = double.NegativeInfinity, leave = double.PositiveInfinity;
            int nx = 0, ny = 0, nz = 0;
            if (!Slab(from.X, dir.X, b.X0 / 16.0, b.X1 / 16.0, ref enter, ref leave, out bool x)) continue;
            if (x) (nx, ny, nz) = (-System.Math.Sign(dir.X), 0, 0);
            if (!Slab(from.Y, dir.Y, b.Y0 / 16.0, b.Y1 / 16.0, ref enter, ref leave, out bool y)) continue;
            if (y) (nx, ny, nz) = (0, -System.Math.Sign(dir.Y), 0);
            if (!Slab(from.Z, dir.Z, b.Z0 / 16.0, b.Z1 / 16.0, ref enter, ref leave, out bool z)) continue;
            if (z) (nx, ny, nz) = (0, 0, -System.Math.Sign(dir.Z));
            if (leave < System.Math.Max(enter, 0)) continue;
            var hit = enter < 0 ? (0.0, 0, 0, 0) : (enter, nx, ny, nz); // Auge im Kasten
            if (best is not { } known || hit.Item1 < known.T) best = hit;
        }
        return best;
    }

    private static bool Slab(double o, double d, double lo, double hi, ref double enter, ref double leave, out bool entered)
    {
        entered = false;
        if (d == 0) return o >= lo && o <= hi;
        double a = (lo - o) / d, b = (hi - o) / d;
        if (a > b) (a, b) = (b, a);
        if (a > enter)
        {
            enter = a;
            entered = true;
        }
        if (b < leave) leave = b;
        return enter <= leave;
    }
}
