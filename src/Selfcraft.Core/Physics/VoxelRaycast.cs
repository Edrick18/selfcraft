using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Physics;

/// <summary>Treffer eines Sichtstrahls: getroffener Block und die Seite, auf die man schaut.</summary>
public readonly record struct RayHit(BlockPos Block, int NormalX, int NormalY, int NormalZ, double Distance)
{
    /// <summary>Position vor der getroffenen Seite, dort wird ein neuer Block gesetzt.</summary>
    public BlockPos PlacePos => Block.Offset(NormalX, NormalY, NormalZ);
}

/// <summary>Sucht den ersten Block entlang eines Strahls (Verfahren nach Amanatides und Woo).</summary>
public static class VoxelRaycast
{
    public static RayHit? Cast(IBlockAccess world, Vec3d origin, Vec3d direction, double maxDistance, Func<ushort, bool> isTarget, bool fit = false)
    {
        var dir = direction.Normalized();
        if (dir == Vec3d.Zero) return null;

        int x = (int)System.Math.Floor(origin.X), y = (int)System.Math.Floor(origin.Y), z = (int)System.Math.Floor(origin.Z);
        int stepX = System.Math.Sign(dir.X), stepY = System.Math.Sign(dir.Y), stepZ = System.Math.Sign(dir.Z);

        double tDeltaX = stepX == 0 ? double.PositiveInfinity : System.Math.Abs(1 / dir.X);
        double tDeltaY = stepY == 0 ? double.PositiveInfinity : System.Math.Abs(1 / dir.Y);
        double tDeltaZ = stepZ == 0 ? double.PositiveInfinity : System.Math.Abs(1 / dir.Z);

        double tMaxX = stepX == 0 ? double.PositiveInfinity : (stepX > 0 ? x + 1 - origin.X : origin.X - x) * tDeltaX;
        double tMaxY = stepY == 0 ? double.PositiveInfinity : (stepY > 0 ? y + 1 - origin.Y : origin.Y - y) * tDeltaY;
        double tMaxZ = stepZ == 0 ? double.PositiveInfinity : (stepZ > 0 ? z + 1 - origin.Z : origin.Z - z) * tDeltaZ;

        int nx = 0, ny = 0, nz = 0;
        double t = 0;
        while (t <= maxDistance)
        {
            ushort id = world.GetBlock(x, y, z);
            if (BlockRegistry.IsLiquid(id) && !IsSelectable(id) && !Waters.IsWet(world, x, y, z)) id = BlockIds.Air; // das Meer bei Ebbe
            if ((Gates.Is(id) || Glazing.IsThin(id) || Bodies.Is(id) || Doors.IsDoor(id) || BigGates.Is(id)) && isTarget(id))
            {
                // Türen, Falltüren, Tore und Scheiben sind dünn: Der Strahl geht an der Platte vorbei und durch eine offene Tür hindurch
                var from = new Vec3d(origin.X - x, origin.Y - y, origin.Z - z);
                if ((Doors.IsDoor(id) ? Doors.Hit(id, from, dir) : BigGates.Is(id) ? BigGates.Hit(id, from, dir) : Gates.Is(id) ? Gates.Hit(world, new BlockPos(x, y, z), id, from, dir) : Bodies.Is(id) ? Bodies.Hit(world, new BlockPos(x, y, z), id, from, dir) : Glazing.Hit(world, new BlockPos(x, y, z), id, from, dir)) is { } g)
                {
                    if (g.T > maxDistance) return null;
                    return g is (0, 0, 0, _) ? new RayHit(new BlockPos(x, y, z), nx, ny, nz, g.T) : new RayHit(new BlockPos(x, y, z), g.Nx, g.Ny, g.Nz, g.T);
                }
            }
            // Gezielt wird auf den Kasten des Dings (SelectionBoxes); daran vorbei geht der Blick weiter
            else if (fit && !Chiseled.Is(id) && isTarget(id) && !(SnowLayers.Is(id) && Roofs.Is(world.GetBlock(x, y - 1, z)))
                     && SelectionBoxes.Of(world, new BlockPos(x, y, z), id) is { } boxes)
            {
                if (SelectionBoxes.Hit(boxes, new Vec3d(origin.X - x, origin.Y - y, origin.Z - z), dir) is { } on)
                {
                    if (on.T > maxDistance) return null;
                    return (on.Nx, on.Ny, on.Nz) == (0, 0, 0) ? new RayHit(new BlockPos(x, y, z), nx, ny, nz, on.T)
                        : new RayHit(new BlockPos(x, y, z), on.Nx, on.Ny, on.Nz, on.T);
                }
            }
            else if (isTarget(id) && !(SnowLayers.Is(id) && Roofs.Is(world.GetBlock(x, y - 1, z)))) // Schnee auf dem Dach liegt schräg, der Blick trifft das Dach
            {
                // Umbau Schritt 7, Teil 2: gemeißelter Block: erst der stehende Würfel zählt, durch Löcher geht der Strahl weiter
                if (!Chiseled.Is(id) || world is not IShapeAccess shapes || shapes.ShapeAt(new BlockPos(x, y, z)) is not { } bits)
                    return new RayHit(new BlockPos(x, y, z), nx, ny, nz, t);
                var local = new Vec3d(origin.X - x, origin.Y - y, origin.Z - z);
                if (Chiseled.Hit(bits, local, dir) is { } h)
                {
                    bool inside = h.Nx == 0 && h.Ny == 0 && h.Nz == 0; // Strahl beginnt im Block: Seite wie beim Eintritt
                    return inside ? new RayHit(new BlockPos(x, y, z), nx, ny, nz, h.T)
                        : new RayHit(new BlockPos(x, y, z), h.Nx, h.Ny, h.Nz, h.T);
                }
            }

            if (tMaxX < tMaxY && tMaxX < tMaxZ)
            {
                x += stepX; t = tMaxX; tMaxX += tDeltaX; nx = -stepX; ny = 0; nz = 0;
            }
            else if (tMaxY < tMaxZ)
            {
                y += stepY; t = tMaxY; tMaxY += tDeltaY; nx = 0; ny = -stepY; nz = 0;
            }
            else
            {
                z += stepZ; t = tMaxZ; tMaxZ += tDeltaZ; nx = 0; ny = 0; nz = -stepZ;
            }
        }
        return null;
    }

    /// <summary>Zielt auf alles, was man abbauen oder anklicken kann (kein Wasser, keine Luft).</summary>
    public static bool IsSelectable(ushort id)
    {
        if (id == BlockIds.Air || Content.Modes.ModeBlocks.IsLava(id) || BigGates.IsEmptyCell(id)) return false; // die Öffnung eines offenen Tors ist wie Luft
        var r = BlockRegistry.Get(id).Render;
        return r != RenderKind.Liquid && r != RenderKind.Invisible;
    }
}
