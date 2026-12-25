using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

// Dampfhammer und Heizkörper: Regeln und Zahlen (alle vorläufig, Claude)
public static partial class Steam
{
    // ---------------- Dampfhammer ----------------

    /// <summary>
    /// Schläge je Sekunde und Züge des Lösers je Schlag. Zusammen knapp 19 Züge je Sekunde, rund dreimal so viele wie das Hammerwerk an einer
    /// Dampfmaschine (gut 6): Er schlägt etwas seltener, aber viel schwerer. Ein Blech ist in rund 9 Sekunden fertig.
    /// </summary>
    public const double HammerStrikes = 1.25;
    public const int HammerMovesPerStrike = 15;

    /// <summary>
    /// Die schweren Schläge halten das Stück warm: So viel Grad bringt jeder, höchstens bis zu dieser Temperatur. Ohne das wären die langen
    /// Vorlagen (Zange, Langschwert: bis zu 20 Sekunden) oft kalt, bevor sie fertig sind, und die Schmiede stünde.
    /// </summary>
    public const double HammerWarms = 8, HammerKeeps = 900;

    public static bool IsHammer(ushort id) => id >= BlockIds.SteamHammer && id < BlockIds.SteamHammerEnd;

    public static bool IsHammerTop(ushort id) => id >= BlockIds.SteamHammerTop && id < BlockIds.SteamHammerEnd;

    /// <summary>Die untere Hälfte, zu der dieser Block gehört.</summary>
    public static BlockPos HammerFoot(BlockPos pos, ushort id) => IsHammerTop(id) ? pos.Offset(0, -1, 0) : pos;

    /// <summary>Der Amboss unter dem Bären; <paramref name="foot"/> ist die untere Hälfte des Hammers.</summary>
    public static BlockPos HammerAnvil(BlockPos foot) => foot.Offset(0, -1, 0);

    /// <summary>
    /// Richtung beim Setzen über einem Amboss dieser Richtung: Die Ständer stehen an seinen schmalen Seiten, der Dampf kommt vom Spieler aus gesehen
    /// möglichst hinten an.
    /// </summary>
    public static int HammerFacing(int anvilFacing, int look)
    {
        // Das Horn eines Ambosses mit Richtung 0 zeigt nach +X: offen ist er zu beiden Enden, also entlang seiner Länge
        int along = (anvilFacing + 1) & 3;
        return ((look ^ along) & 1) == 0 ? look & 3 : along;
    }

    /// <summary>Was der Dampfhammer gerade tut, für die Anzeige.</summary>
    public static string HammerText(TripState state, bool strikes, int wrong) =>
        state != TripState.Works ? TripHammers.Short(state, steam: true)
        : !strikes ? "Kein Dampf"
        : $"Schlägt {HammerStrikes:0.0#}-mal je Sekunde" + (wrong > 0 ? $" · noch {wrong} Würfel falsch" : "");

    // ---------------- Heizkörper ----------------

    /// <summary>So warm macht ein Heizkörper seinen Raum (°C); für so viele Blöcke Raumluft reicht einer.</summary>
    public const double RadiatorTarget = 20;
    public const int RadiatorCells = 60;

    public static bool IsRadiator(ushort id) => id >= BlockIds.Radiator && id < BlockIds.RadiatorEnd;

    public static ushort RadiatorBlock(int facing, bool standing, bool warm) => (ushort)(BlockIds.Radiator + (standing ? 8 : 0) + (warm ? 4 : 0) + (facing & 3));

    /// <summary>
    /// Auf welche Temperatur <paramref name="hot"/> Heizkörper unter Dampf einen Raum mit so vielen Blöcken Luft bringen, der ohne sie
    /// <paramref name="natural"/> hätte. Reichen sie nicht für den ganzen Raum, wird er anteilig warm. Sie heizen nur, nie kühlen sie.
    /// </summary>
    public static double RadiatorGoal(double natural, int cells, int hot) =>
        natural >= RadiatorTarget || hot <= 0 ? natural
        : natural + (RadiatorTarget - natural) * System.Math.Min(1, hot * RadiatorCells / (double)System.Math.Max(1, cells));

    /// <summary>Wie viele Heizkörper ein Raum dieser Größe braucht, um ganz warm zu werden.</summary>
    public static int RadiatorsFor(int cells) => (System.Math.Max(1, cells) + RadiatorCells - 1) / RadiatorCells;
}

/// <summary>
/// Bewegung des Dampfhammers: Der Dampf hebt den Bären, hält ihn kurz oben, dann fällt er frei und bleibt einen Augenblick liegen. Server, Zeichner
/// und Klang rechnen hiermit; eine Periode dauert 1 / <see cref="Steam.HammerStrikes"/> Sekunden.
/// </summary>
public static class SteamHammerMotion
{
    /// <summary>Weg des Bären in Pixeln, und bis zu welchem Anteil der Periode er steigt, oben steht und fällt.</summary>
    public const float Travel = 8, RisesUntil = 0.55f, WaitsUntil = 0.72f, FallsUntil = 0.84f;

    /// <summary>Höhe des Bären über dem Werkstück (Pixel) bei diesem Anteil der Periode (0 bis 1).</summary>
    public static float Lift(float phase)
    {
        phase -= System.MathF.Floor(phase);
        if (phase < RisesUntil)
        {
            float t = phase / RisesUntil;
            return Travel * t * t * (3 - 2 * t); // fährt weich an und kommt weich oben an
        }
        if (phase < WaitsUntil) return Travel;
        float fall = (phase - WaitsUntil) / (FallsUntil - WaitsUntil);
        return fall < 1 ? Travel * (1 - fall * fall) : 0;
    }

    /// <summary>Der wievielte Aufschlag hinter dieser Zahl von Perioden liegt: springt genau dann, wenn der Bär aufschlägt.</summary>
    public static int Beat(double periods) => (int)System.Math.Floor(periods - FallsUntil);
}
