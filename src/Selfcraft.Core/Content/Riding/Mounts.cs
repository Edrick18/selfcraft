using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Content.Riding;

/// <summary>Was ein Reittier trägt und ob es zahm ist.</summary>
[Flags]
public enum Tack : ushort
{
    None = 0, Saddle = 1, Bridle = 2, Bags = 4, Tamed = 8,

    /// <summary>Die Taschen sind die festen aus robustem Leder (Paket Chemistry); steht immer zusammen mit <see cref="Bags"/>.</summary>
    SturdyBags = 16,

    /// <summary>Ein Medaillon an der Stirn; welches, sagen die beiden Bits ab <see cref="Design1"/> (<see cref="Mounts.DesignOf"/>).</summary>
    Medallion = 32,

    /// <summary>Sozius-Sitz hinter dem Sattel; fest aus robustem Leder steht immer zusammen mit <see cref="SturdyPillion"/>.</summary>
    Pillion = 64, SturdyPillion = 128,

    /// <summary>Laterne am Hals.</summary>
    Lantern = 256,

    Design1 = 512, Design2 = 1024,

    /// <summary>Das Zaumzeug hat eine Kandare (<see cref="Curbs"/>); steht immer zusammen mit <see cref="Bridle"/>.</summary>
    Curb = 2048,
}

/// <summary>
/// Reittiere (wie in Vintage Story der Wapiti): Ein Kalb, das zwölf Portionen gefressen hat, wird halb zahm; gesattelt und gezäumt wirft es den
/// Reiter noch ab, bis er es oft genug eingeritten hat. Rothirsche, die früher gezähmt wurden, bleiben Reittiere.
/// </summary>
public static class Mounts
{
    public const int TamePortions = 12;

    /// <summary>So oft muss man einreiten, höchstens einmal je Spieltag (Vintage Story: 20 ± 5).</summary>
    public const int BreaksAverage = 20, BreaksSpread = 5;

    /// <summary>
    /// Felder der Satteltaschen und davor die drei für Sattel, Zaumzeug und Taschen. Satteldecke, Medaillon, Sozius-Sitz, Laterne und die beiden Halter vorn kamen später und stehen
    /// deshalb hinter der Ladung: So bleiben die Plätze in alten Spielständen, wo sie waren.
    /// </summary>
    public const int SaddleSlot = 0, BridleSlot = 1, BagsSlot = 2, FirstLoad = 3, Load = 16, SturdyLoad = 20,
        BlanketSlot = FirstLoad + SturdyLoad, MedallionSlot = BlanketSlot + 1, PillionSlot = MedallionSlot + 1, LanternSlot = PillionSlot + 1, RightHolder = LanternSlot + 1, LeftHolder = RightHolder + 1, Slots = LeftHolder + 1;

    /// <summary>Gehört der Platz zum Geschirr (nicht zur Ladung)?</summary>
    public static bool IsGear(int slot) => slot < FirstLoad || slot >= BlanketSlot;

    /// <summary>So weit läuft ein gerufenes Tier auf den Flötenden zu, so lange versucht es das, und so lange darf es dabei nicht näher kommen (Sekunden).</summary>
    public const double CallStop = 3, CallSeconds = 60, CallStuckSeconds = 4;

    /// <summary>So oft kann man die Flöte hintereinander blasen (Sekunden, vorläufig, Claude).</summary>
    public const double FluteRest = 2;

    /// <summary>Wo die Laterne am Hals eines Reittiers leuchtet (Welt).</summary>
    public static Vec3d LanternAt(Vec3d mount, double yaw) => mount + new Vec3d(-System.Math.Sin(yaw) * 0.85, 1.55, -System.Math.Cos(yaw) * 0.85);

    public static int DesignOf(Tack tack) => (int)tack >> 9 & 3;

    public static Tack WithDesign(int design) => (Tack)((design & 3) << 9);

    /// <summary>Blöcke je Sekunde: rückwärts, Trab, Galopp; im Wasser.</summary>
    public const double BackSpeed = 2, TrotSpeed = 6, GallopSpeed = 11, SwimSpeed = 3;

    /// <summary>So weit reicht man an ein Reittier heran.</summary>
    public const double Reach = 5;

    public static bool IsMountKind(EntityKind kind, byte breed) => kind == EntityKind.Wapiti;

    /// <summary>Vor dem Wapiti war der Rothirsch das Reittier: Was schon gezähmt ist (oder als Kalb schon gefüttert wurde), bleibt es.</summary>
    public static bool WasMountKind(EntityKind kind, byte breed) => kind == EntityKind.Deer && breed == Breeds.RedDeer;

    public static bool Rideable(EntityKind kind, byte breed, byte variant) => IsMountKind(kind, breed) && Livestock.IsAdult(variant);

    /// <summary>Wo auf dem Rücken der Sattel liegt (Bauplan der Figur, −Z vorne).</summary>
    public const float SaddleZ = -0.04f;

    /// <summary>Höhe der Hüfte der Spielerfigur über ihren Füßen.</summary>
    public const double Hips = 0.76;

    /// <summary>Wo auf dem Rücken der Sozius sitzt, hinter dem Sattel (Bauplan der Figur).</summary>
    public const float PillionZ = SaddleZ + 0.44f; // vorläufig (Claude): so weit, dass sich die beiden Figuren nicht durchdringen

    private static readonly Dictionary<(EntityKind, byte, float), (double Top, double Along)> Backs = new();

    /// <summary>Geschlecht, Alter und Rasse in einem: Danach richten sich Rücken und Sattelzeug, denn die Wapitis sind verschieden groß.</summary>
    public static byte Shaped(byte variant, byte breed) => (byte)(variant & 15 | breed << 4);

    /// <summary>Die Figur eines Reittiers: der Wapiti, oder ein früher gezähmter Rothirsch.</summary>
    /// <param name="variant">Geschlecht und Alter, beim Wapiti auch die Rasse (<see cref="Shaped"/>).</param>
    public static Figure FigureOf(EntityKind kind, byte variant) =>
        kind == EntityKind.Wapiti ? AnimalFigures.Of(EntityKind.Wapiti, (byte)(variant & 15), (byte)(variant >> 4))! : AnimalFigures.Of(EntityKind.Deer, variant, Breeds.RedDeer)!;

    /// <summary>Höhe des Rückens am Sattel (oder an dieser Stelle <paramref name="z"/>) und wie weit er vor der Mitte des Tiers liegt (Blöcke).</summary>
    public static (double Top, double Along) Back(EntityKind kind, byte variant, float z = SaddleZ)
    {
        lock (Backs)
        {
            if (Backs.TryGetValue((kind, variant, z), out var found)) return found;
            var figure = FigureOf(kind, variant);
            float top = 0;
            for (int i = 0; i < figure.Positions.Length; i++)
                if (figure.Parts[i] == Joint.Body && System.MathF.Abs(figure.Positions[i].Z - z) < 0.16f) top = System.MathF.Max(top, figure.Positions[i].Y);
            return Backs[(kind, variant, z)] = (top * figure.Scale, -z * figure.Scale);
        }
    }

    /// <summary>Wo die Füße der Figur des Reiters sind: unter dem Sattel, die Hüfte darauf; <paramref name="pillion"/>: hinten auf dem Sozius-Sitz.</summary>
    public static Vec3d RiderFeet(Vec3d mount, double yaw, EntityKind kind, byte variant, bool pillion = false)
    {
        var (top, along) = Back(kind, variant, pillion ? PillionZ : SaddleZ);
        return mount + new Vec3d(-System.Math.Sin(yaw) * along, top + 0.05 - Hips, -System.Math.Cos(yaw) * along);
    }
}
