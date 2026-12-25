using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    // Ladesäule (World/ShorePower.cs): frei, lädt, voll, angeschlossen ohne Strom, je vier Richtungen
    public const ushort ShorePost = HarborFrom;
}

/// <summary>Was die Leuchte der Ladesäule zeigt; steht in ihrer Kennung.</summary>
public enum ShoreState : byte
{
    Free,    // kein Boot am Kabel
    Loading, // das Boot lädt
    Full,    // das Boot ist voll
    Dead,    // ein Boot hängt daran, aber es kommt kein Strom
}

/// <summary>
/// Landstrom: Die Ladesäule am Steg lädt die Akkus eines Boots, das daneben liegt. Kennungen ab <see cref="BlockIds.HarborFrom"/>.
/// Welches Boot an welcher Säule hängt, entscheidet der Server; die Spiele erfahren es mit dem Zustand des Boots. Alle Zahlen vorläufig.
/// </summary>
public static class ShorePower
{
    // Kacheln der Gruppe Hafen (TextureAtlas.ShorePower.cs)
    public const int TileCase = 0, TileTrim = 1, TileCable = 2, TileLampFree = 3, TileLampLoading = 4, TileLampFull = 5, TileSocket = 6, TileFoot = 7;

    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.ShorePost, "shore_post", "Ladesäule")
        {
            Faced = true, Extra = 16, Part = ElectricPart.Device, Interactable = false, Hardness = 1.8f, Tile = TileCase,
            Box = _ => (4, 0, 4, 12, 16, 12),
            Tune = (def, _) => def with { NeedsSupport = true },
        },
    ];

    /// <summary>So viel gibt sie an ein Boot (Watt); ein Akku ist damit in gut drei Minuten voll.</summary>
    public const double Watts = 360;

    /// <summary>So nahe muss der Rumpf an der Säule liegen (Blöcke), und langsamer als das (Blöcke je Sekunde).</summary>
    public const double Reach = 4, StillSpeed = 0.3;

    /// <summary>Treibt das Boot, hält das Kabel noch ein Stück mehr aus; bei mehr Fahrt oder Abstand löst es sich.</summary>
    public const double Slack = 1, PullSpeed = 1.2;

    /// <summary>So viel höher oder tiefer als die Wasserlinie des Boots darf sie stehen (Blöcke).</summary>
    public const double Climb = 4;

    public static bool Is(ushort id) => id >= BlockIds.ShorePost && id < BlockIds.ShorePost + 16;

    public static ShoreState StateOf(ushort id) => (ShoreState)((id - BlockIds.ShorePost) >> 2);

    /// <summary>Dieselbe Säule in derselben Richtung mit diesem Zustand.</summary>
    public static ushort With(ushort id, ShoreState state) => (ushort)(BlockIds.ShorePost + (id - BlockIds.ShorePost & 3) + 4 * (int)state);

    /// <summary>Wo das Kabel oben aus der Säule kommt.</summary>
    public static Vec3d Outlet(BlockPos post) => new(post.X + 0.5, post.Y + 0.97, post.Z + 0.5);

    /// <summary>Sekunden, bis eine Säule alle Akkus dieses Boots von leer auf voll geladen hat.</summary>
    public static double ChargeSeconds(BoatDef def) => BoatEngine.Room(def) / Watts;
}
