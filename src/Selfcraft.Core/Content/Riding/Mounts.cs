using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Content.Riding;

/// <summary>Was ein Reittier trägt und ob es zahm ist.</summary>
[Flags]
public enum Tack : byte
{
    None = 0, Saddle = 1, Bridle = 2, Bags = 4, Tamed = 8,

    /// <summary>Die Taschen sind die festen aus robustem Leder (Paket Chemistry); steht immer zusammen mit <see cref="Bags"/>.</summary>
    SturdyBags = 16,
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

    /// <summary>Felder der Satteltaschen und davor die drei für Sattel, Zaumzeug und Taschen.</summary>
    public const int SaddleSlot = 0, BridleSlot = 1, BagsSlot = 2, FirstLoad = 3, Load = 16, SturdyLoad = 20, Slots = FirstLoad + SturdyLoad;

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

    private static readonly Dictionary<(EntityKind, byte), (double Top, double Along)> Backs = new();

    /// <summary>Die Figur eines Reittiers: der Wapiti, oder ein früher gezähmter Rothirsch.</summary>
    public static Figure FigureOf(EntityKind kind, byte variant) =>
        kind == EntityKind.Wapiti ? AnimalFigures.Of(EntityKind.Wapiti, variant)! : AnimalFigures.Of(EntityKind.Deer, variant, Breeds.RedDeer)!;

    /// <summary>Höhe des Rückens am Sattel und wie weit er vor der Mitte des Tiers liegt (Blöcke).</summary>
    public static (double Top, double Along) Back(EntityKind kind, byte variant)
    {
        lock (Backs)
        {
            if (Backs.TryGetValue((kind, variant), out var found)) return found;
            var figure = FigureOf(kind, variant);
            float top = 0;
            for (int i = 0; i < figure.Positions.Length; i++)
                if (figure.Parts[i] == Joint.Body && System.MathF.Abs(figure.Positions[i].Z - SaddleZ) < 0.16f) top = System.MathF.Max(top, figure.Positions[i].Y);
            return Backs[(kind, variant)] = (top * figure.Scale, -SaddleZ * figure.Scale);
        }
    }

    /// <summary>Wo die Füße der Figur des Reiters sind: unter dem Sattel, die Hüfte darauf.</summary>
    public static Vec3d RiderFeet(Vec3d mount, double yaw, EntityKind kind, byte variant)
    {
        var (top, along) = Back(kind, variant);
        return mount + new Vec3d(-System.Math.Sin(yaw) * along, top + 0.05 - Hips, -System.Math.Cos(yaw) * along);
    }
}
