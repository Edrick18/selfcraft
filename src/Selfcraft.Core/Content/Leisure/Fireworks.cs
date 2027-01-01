using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was ein Feuerwerk tut (<see cref="FireworkMsg"/>).</summary>
public enum FireworkAct : byte { Spark, Rocket, Fountain, Candle, Wheel, Bang, Battery, Stop }

/// <summary>
/// Feuerwerk: Farben, Zeiten, Flugbahn. Die Farben sind die echten Flammenfarben der Salze, die es im Spiel gibt. Strontium fehlt, darum kommt das Rot aus Flussspat:
/// Kalzium brennt ziegelrot. Server und Spiel rechnen mit derselben Bahn, darum knallt es dort, wo man es sieht. Alle Zahlen sind vorläufig.
/// </summary>
public static class Fireworks
{
    /// <summary>Farben der Sternsätze: Kennwort, Name, was sie färbt (Gegenstand) und womit der Name im Lexikon erklärt wird. Nur hinten anfügen.</summary>
    public static readonly (string Key, string Name, string Adjective, ushort Salt, string Why)[] Colors =
    [
        ("red", "Rot", "rote", OreItems("fluorite"), "Flussspat: Kalzium brennt ziegelrot"),
        ("orange", "Orange", "orange", ItemIds.Lime, "Kalk: Kalzium brennt orange"),
        ("yellow", "Gelb", "gelbe", ItemIds.Salt, "Salz: Natrium brennt gelb"),
        ("green", "Grün", "grüne", OreItems("borax_powder"), "Boraxpulver: Bor brennt grün"),
        ("teal", "Blaugrün", "blaugrüne", ItemIds.CopperNugget, "Kupfererz, auch Malachit: Kupfer brennt blaugrün"),
        ("violet", "Violett", "violette", OreItems("sylvite"), "Sylvin: Kalium brennt violett"),
        ("silver", "Silber", "silberne", OreItems("zinc_bits"), "Zinkbruch: brennt grell weiß"),
        ("gold", "Gold", "goldene", OreItems("iron_swarf"), "Eisenspäne: sprühen goldene Funken"),
    ];

    private static ushort OreItems(string key) => key switch
    {
        "fluorite" => 21211, "borax_powder" => 21408, "sylvite" => 21208, "zinc_bits" => 28981, _ => 3729,
    };

    /// <summary>Druckfarbe der Hülsen.</summary>
    public static readonly (double R, double G, double B)[] Paint =
        [(178, 44, 38), (206, 112, 36), (214, 178, 52), (62, 132, 58), (40, 128, 138), (112, 66, 146), (150, 156, 166), (166, 124, 44)];

    /// <summary>Leuchtfarbe der Sterne (linear, über 1 heißt: strahlt).</summary>
    public static readonly (float R, float G, float B)[] Glow =
        [(1f, 0.06f, 0.03f), (1f, 0.25f, 0.03f), (1f, 0.66f, 0.08f), (0.14f, 1f, 0.1f), (0.03f, 0.78f, 0.62f), (0.5f, 0.13f, 1f), (0.85f, 0.92f, 1f), (1f, 0.48f, 0.1f)];

    public static readonly (string Key, string Name)[] Bursts =
        [("ball", "Kugelrakete"), ("ring", "Ringrakete"), ("palm", "Palmenrakete"), ("willow", "Trauerweide"), ("double", "Doppelkugel"), ("crackle", "Knisterrakete")];

    // ---------------- Zeiten ----------------

    /// <summary>So lange zischt die Lunte, ehe es losgeht; so lange braucht die Zündschnur je Block.</summary>
    public const double FuseSeconds = 2.5, CordSeconds = 0.35;

    public const double FountainSeconds = 14, CandleSeconds = 13, WheelSeconds = 14, BatterySeconds = 15;
    public const int CandleShots = 8, BatteryShots = 18;

    /// <summary>So weit wird gemeldet, was am Himmel geschieht, und was am Boden sprüht (Blöcke).</summary>
    public const double SkySeen = 420, GroundSeen = 96;

    /// <summary>So weit erschrecken Tiere vor einem Knall.</summary>
    public const double ScareRange = 36;

    public const double SoundSpeed = 340;

    /// <summary>So hoch steigen Rakete, Leuchtkugel und Schuss der Batterie (Blöcke), und wie lange sie brauchen.</summary>
    public const double RocketRise = 38, CandleRise = 11, BatteryRise = 20, RocketClimb = 2.1, CandleClimb = 0.9, BatteryClimb = 1.35;

    // ---------------- Bahn ----------------

    /// <summary>Wie hoch das Ding über dem Abschuss ist (Anteil 0–1 der Steigzeit): erst schnell, oben wird es langsam.</summary>
    public static double Climb(double share)
    {
        double s = 1 - System.Math.Clamp(share, 0, 1);
        return 1 - s * s;
    }

    /// <summary>Jeder Abschuss neigt sich ein wenig, je nach <paramref name="seed"/>: Blöcke seitwärts auf ganzer Höhe.</summary>
    public static (double X, double Z) Lean(int seed, double rise)
    {
        double turn = Hashing.Unit(7001, seed, 1, 0) * System.Math.Tau, far = rise * 0.09 * Hashing.Unit(7002, seed, 2, 0);
        return (System.Math.Cos(turn) * far, System.Math.Sin(turn) * far);
    }

    /// <summary>Wo es am Ende des Steigens ist.</summary>
    public static Vec3d Top(Vec3d from, int seed, double rise)
    {
        var (x, z) = Lean(seed, rise);
        return from + new Vec3d(x, rise, z);
    }

    /// <summary>Wie hoch es von hier aus steigen kann: bis unter das erste, das im Weg steht.</summary>
    public static double Free(IBlockAccess world, BlockPos from, double rise)
    {
        for (int y = 1; y <= (int)System.Math.Ceiling(rise); y++)
            if (from.Y + y < WorldConstants.WorldHeight && world.GetBlock(from.X, from.Y + y, from.Z) is var id && BlockRegistry.IsSolid(id)) return System.Math.Max(0.6, y - 0.6);
        return rise;
    }

    /// <summary>Schüsse von Leuchtkugel und Batterie: wann (Sekunden ab Beginn), in welcher Farbe und welchem Bild.</summary>
    public static IEnumerable<(double At, int Color, BurstShape Shape, int Seed)> Shots(FireworkAct act, int color, int seed)
    {
        bool battery = act == FireworkAct.Battery;
        int n = battery ? BatteryShots : CandleShots;
        double span = battery ? BatterySeconds : CandleSeconds;
        for (int i = 0; i < n; i++)
        {
            double share = battery ? System.Math.Pow((double)i / n, 0.8) : (double)i / n; // die Batterie wird zum Ende hin dichter
            yield return (0.3 + share * (span - 1.5), battery ? (int)(Hashing.Unit(7003, seed, i, 0) * LeisureIds.Colors) : color,
                battery ? (BurstShape)(int)(Hashing.Unit(7004, seed, i, 0) * LeisureIds.BurstShapes) : BurstShape.Ball, seed * 31 + i);
        }
    }
}
