namespace Selfcraft.Core.Math;

/// <summary>Position eines Blocks in Weltkoordinaten.</summary>
public readonly record struct BlockPos(int X, int Y, int Z)
{
    public BlockPos Offset(int dx, int dy, int dz) => new(X + dx, Y + dy, Z + dz);

    public ChunkPos Chunk => new(
        X >> World.WorldConstants.ChunkShift,
        Y >> World.WorldConstants.ChunkShift,
        Z >> World.WorldConstants.ChunkShift);

    /// <summary>Mittelpunkt des Blocks.</summary>
    public Vec3d Center => new(X + 0.5, Y + 0.5, Z + 0.5);

    public override string ToString() => $"({X}, {Y}, {Z})";
}

/// <summary>Position eines Chunks (32×32×32 Blöcke) in Chunk-Koordinaten.</summary>
public readonly record struct ChunkPos(int X, int Y, int Z)
{
    public ChunkPos Offset(int dx, int dy, int dz) => new(X + dx, Y + dy, Z + dz);

    /// <summary>Weltposition des Blocks in der unteren Ecke des Chunks.</summary>
    public BlockPos Origin => new(
        X << World.WorldConstants.ChunkShift,
        Y << World.WorldConstants.ChunkShift,
        Z << World.WorldConstants.ChunkShift);

    public override string ToString() => $"[{X}, {Y}, {Z}]";
}

/// <summary>Vektor mit doppelter Genauigkeit, damit Positionen auch weit vom Ursprung genau bleiben.</summary>
public readonly record struct Vec3d(double X, double Y, double Z)
{
    public static readonly Vec3d Zero = new(0, 0, 0);

    public static Vec3d operator +(Vec3d a, Vec3d b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3d operator -(Vec3d a, Vec3d b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3d operator *(Vec3d a, double s) => new(a.X * s, a.Y * s, a.Z * s);

    public double Length => System.Math.Sqrt(X * X + Y * Y + Z * Z);

    public Vec3d Normalized()
    {
        double len = Length;
        return len < 1e-12 ? Zero : new Vec3d(X / len, Y / len, Z / len);
    }

    public BlockPos ToBlockPos() => new(
        (int)System.Math.Floor(X),
        (int)System.Math.Floor(Y),
        (int)System.Math.Floor(Z));

    public override string ToString() => $"({X:0.00}, {Y:0.00}, {Z:0.00})";
}
