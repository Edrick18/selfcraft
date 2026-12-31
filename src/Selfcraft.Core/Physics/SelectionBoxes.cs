using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Items;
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
        // Vintage Story: lose Steine 0,125 hoch, Rohrkolben und Schilf der ganze Block; die Stoppeln bleiben klein (Vorgabe des Nutzers)
        if (BlockIds.IsReed(id) && !WildStuffs.IsCutCattail(id)) return null;
        if (Growing(id) is { } grown) return [grown];
        var def = BlockRegistry.Get(id);
        var (x0, y0, z0, x1, y1, z1) = def.Box;
        if ((x0, y0, z0, x1, y1, z1) != (0, 0, 0, 16, 16, 16)) return [new(x0, y0, z0, x1, y1, z1)];
        return def.Render switch
        {
            RenderKind.Pebble => [new(0, 0, 0, 16, 2, 16)],
            RenderKind.Torch => [new(5, 0, 5, 11, 11, 11)],
            RenderKind.Model => Bounds(Models.Block(id)),
            _ => null,
        };
    }

    // Stufen 1 bis n: Höhen wie in den Spieldaten von Vintage Story (cassava.json, pineapple.json); Amaranth wächst dort in neun Stufen bis 1,75 Blöcke
    private static readonly byte[] CassavaHeight = [2, 4, 6, 8, 10, 12, 15, 16, 16], CassavaHalf = [2, 2, 3, 3, 3, 4, 4, 4, 5],
        PineappleHeight = [2, 3, 4, 5, 6, 6, 7, 8, 9, 10, 11, 12, 12, 13, 14, 15], PineappleHalf = [2, 3, 4, 5, 5, 6], AmaranthHeight = [3, 10, 16, 16];

    /// <summary>
    /// Was wächst, wird wie in Vintage Story getroffen: flach oder schmal, sodass man darüber hinweg und daran vorbei zielt. Null für alles andere.
    /// Maße aus den <c>selectionbox</c>-Einträgen der Spieldaten (crop/*, fern, sapling, flower, mushroom, fruitingbush, bamboo).
    /// </summary>
    private static GateBox? Growing(ushort id)
    {
        if (Farming.CropOf(id) is { } crop)
        {
            int stage = id - crop.FirstStage;
            if (crop.FirstStage == BlockIds.Cassava0) return Centered(CassavaHalf[stage], CassavaHeight[stage]);
            if (crop.FirstStage == BlockIds.Pineapple0) return Centered(PineappleHalf[System.Math.Min(stage, PineappleHalf.Length - 1)], PineappleHeight[stage]);
            if (crop.FirstStage == BlockIds.Amaranth0) return Centered(6, AmaranthHeight[stage]);
            return Centered(crop.FirstStage == BlockIds.Pumpkin0 ? (byte)6 : (byte)7, 4);
        }
        if (id == BlockIds.DeadCrop) return Centered(7, 4);
        if (id == BlockIds.TallGrassCut) return Centered(8, 4); // Stoppeln; hohes Gras bleibt der ganze Block (Vorgabe des Nutzers)
        if (id == SinkPlants.Honesty) return Centered(6, 12);
        if (Content.JoineryIds.IsFern(id) || id == SinkPlants.Maidenhair || Pumpkins.IsVine(id)) return Centered(6, 4);
        if (TreeSeeds.IsSapling(id) || TreeSeeds.IsSeedling(id)) return Centered(3, 8);
        if (id >= BlockIds.Flower0 && id < BlockIds.Flower0 + BlockIds.FlowerKinds) // nur Kornblume und Margerite stehen dort hoch
            return Centered(6, id - BlockIds.Flower0 is 1 or 2 ? (byte)12 : (byte)4);
        if (Content.WildFlowers.Of(id) is { } wild) return Centered(6, (byte)System.Math.Round(wild.Height * 16));
        if (Mushrooms.Of(id) is { } shroom)
        {
            if (!shroom.OnTrunk) return Centered(6, 4);
            var (dx, dz) = Facings.Dir(Mushrooms.Side(id)); // klein am Stamm
            return new(dx > 0 ? (byte)10 : dx < 0 ? (byte)0 : (byte)2, 2, dz > 0 ? (byte)10 : dz < 0 ? (byte)0 : (byte)2,
                dx < 0 ? (byte)6 : dx > 0 ? (byte)16 : (byte)14, 14, dz < 0 ? (byte)6 : dz > 0 ? (byte)16 : (byte)14);
        }
        // die Liane ist bei uns ein Kreuz mitten im Feld, ihr Kasten deckt genau das; der Bambus hält voll auf und wird 12 breit getroffen
        if (id == BlockIds.Vine || id is BlockIds.GreenBamboo or BlockIds.BrownBamboo) return Centered(6, 16);
        return BerryBushes.Read(id) switch
        {
            (null, _, _) => null,
            (_, BushStage.Cutting, _) => Centered(4, 8),
            ({ Key: "strawberry" }, _, _) => Centered(8, 6),
            ({ Size: BushSize.Low }, _, _) => Centered(8, 8),
            _ => null,
        };
    }

    private static GateBox Centered(byte half, byte high) => new((byte)(8 - half), 0, (byte)(8 - half), (byte)(8 + half), high, (byte)(8 + half));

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
