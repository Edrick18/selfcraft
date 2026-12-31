using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Paket Weather (10): Wege wie in Vintage Story. Der Steinweg ist ein ganzer Block (auch als Treppe und Halbblock), der Holzweg eine dünne
/// Bohlenlage je Holzart in zwei Richtungen.
/// </summary>
public static class Paths
{
    /// <summary>Steinweg.</summary>
    public const ushort Stone = SnowLayers.From + 7;

    /// <summary>Holzwege: je Holzart zwei Kennungen, die Bretter quer zum Blick nach Norden oder Osten.</summary>
    public const ushort WoodFrom = SnowLayers.From + 100;

    /// <summary>Zahl der Holzarten mit eigenen Brettern (<see cref="Trees.AllPlanks"/>).</summary>
    public const int Woods = 12;

    /// <summary>Der Holzweg aus alten Brettern (Vintage Story „woodenpath-aged“) in seinen zwei Richtungen; <see cref="WoodOf"/> nennt ihn <see cref="WoodVariants.Aged"/>.</summary>
    public const ushort Aged = WoodVariants.OldEnd;

    private static bool IsAged(ushort id) => id is Aged or Aged + 1;

    public static bool IsWood(ushort id) => (uint)(id - WoodFrom) < Woods * 2 || IsAged(id);

    /// <summary>Nach Osten oder Westen gelegt: Den Gegenstand gibt es nur einmal.</summary>
    public static bool IsTurned(ushort id) => IsWood(id) && (id - (IsAged(id) ? Aged : WoodFrom) & 1) != 0;

    public static ushort Wood(int wood, bool turned = false) => (ushort)((wood == WoodVariants.Aged ? Aged : WoodFrom + wood * 2) + (turned ? 1 : 0));

    public static int WoodOf(ushort id) => IsAged(id) ? WoodVariants.Aged : (id - WoodFrom) / 2;

    /// <summary>Der Holzweg quer zum Blick (<paramref name="facing"/> wie <see cref="Doors.FacingFromYaw"/>: 1 Osten, 3 Westen).</summary>
    public static ushort Turned(ushort id, int facing) => Wood(WoodOf(id), facing is 1 or 3);

    /// <summary>Ein Steinweg, auch als Treppe oder Halbblock.</summary>
    public static bool IsStone(ushort id) => id == Stone || Shapes.Is(id) && Shapes.MaterialOf(id) == Stone;
}

/// <summary>Wie schnell man auf einem Boden läuft (Vintage Story walkspeedmultiplier): Wege beschleunigen, Schnee bremst.</summary>
public static class Footing
{
    public const double StonePath = 1.3, WoodPath = 1.12;

    public static double PaceOf(ushort id) =>
        SnowLayers.Of(id) is > 0 and var layers ? SnowLayers.Pace(layers)
        : Paths.IsStone(id) ? StonePath
        : Paths.IsWood(id) ? WoodPath
        : Content.GardenRules.PaceOf(id); // Asphalt

    /// <summary>
    /// Tempo an dieser Stelle der Füße: der Block, auf dem man steht, mal der, in dem die Füße stecken (Schnee, Holzweg). Wie in Vintage
    /// Story zählen beide, wenn es zwei sind.
    /// </summary>
    public static double Pace(IBlockAccess world, Vec3d feet)
    {
        int x = (int)System.Math.Floor(feet.X), z = (int)System.Math.Floor(feet.Z);
        int under = (int)System.Math.Floor(feet.Y - 0.05), here = (int)System.Math.Floor(feet.Y + 0.01);
        double pace = PaceOf(world.GetBlock(x, under, z));
        if (here != under) pace *= PaceOf(world.GetBlock(x, here, z));
        if (Cobwebs.Caught(world, feet)) pace *= Cobwebs.Slow; // Spinnennetz (Paket Joinery)
        return pace;
    }

    /// <summary>Nur das Beschleunigen: Auf Wegen läuft man schneller, ohne mehr zu zehren oder als Rennender zu gelten.</summary>
    public static double Boost(IBlockAccess world, Vec3d feet) => System.Math.Max(1, Pace(world, feet));
}
