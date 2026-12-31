using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Große Sümpfe (<see cref="LandformKind.Marsh"/>, Vorbild: „marsh“, „flatmarsh“ und „deathmarsh“ aus Vintage Story): ein bis eineinhalb Kilometer flaches Land auf Meereshöhe,
/// durchzogen von Wasserarmen und Tümpeln, dazwischen Moorboden (<see cref="PeatBedIn"/>) und Buckel mit Bäumen. Boden, Schilf und Wasserpflanzen sind die der kleinen Sümpfe
/// (<see cref="IsSwamp"/>).
/// </summary>
public sealed partial class TerrainGenerator
{
    private double MarshHeight(int x, int z, double common, double w)
    {
        // knapp über dem Wasser, flach gewellt, mit einzelnen trockenen Buckeln
        double dry = 0.5 + _form.At(x, z, 37, 140) * 0.55 + _form.At(x, z, 11, 141) * 0.32 + SmoothStep(0.3, 0.7, _form.At(x, z, 88, 142)) * 1.5;
        // Wasserarme: ein breiter, der sich durch die ganze Gegend windet, und schmale, die abzweigen
        double arm = Channel(x, z, 230, 143, 3.6 + _form.At(x, z, 95, 145) * 1.8), side = Channel(x, z, 118, 146, 1.7 + _form.At(x, z, 60, 148) * 1.1);
        double level = Mix(-3.1 + _form.At(x, z, 17, 149) * 0.7, dry, SmoothStep(-2.4, 2.2, arm));
        level = System.Math.Min(level, Mix(-1.9, dry, SmoothStep(-1.6, 1.8, side)));
        // Tümpel, aber nicht oben in einem Buckel: Dort stünde das Wasser zwei Blöcke unter dem Rand
        double pool = SmoothStep(0.36, 0.5, _form.At(x, z, 14.5, 150) + _form.At(x, z, 52, 151) * 0.2) * (1 - SmoothStep(0.9, 1.4, dry));
        level = System.Math.Min(level, Mix(dry, -1.4, pool));
        return Mix(common, Sea + level, w);
    }

    /// <summary>Abstand von der Mitte eines Wasserarms in Blöcken, vermindert um dessen halbe Breite: die Nulllinie eines Rauschens, wie bei den Schluchten (<see cref="Gorge"/>).</summary>
    private double Channel(int x, int z, double size, int salt, double half)
    {
        double n = _form.At(x, z, size, salt, out double ax, out double az) + 0.22 * _form.At(x, z, size * 0.3, salt + 1, out double bx, out double bz);
        double gx = ax + 0.22 * bx, gz = az + 0.22 * bz;
        return System.Math.Abs(n) / System.Math.Max(System.Math.Sqrt(gx * gx + gz * gz), 0.7 / size) - half;
    }

    /// <summary>Wie sehr hier ein großer Sumpf liegt (0 bis 1), ohne Rücksicht aufs Klima.</summary>
    public double MarshAt(int x, int z) => LandformAt(x, z) is { Kind: LandformKind.Marsh } form ? form.Weight : 0;

    /// <summary>In trockenem Klima wird aus der Senke kein Sumpf: Dort wächst am Wasser, was in dieser Klimazone am Wasser wächst.</summary>
    private double MarshyAt(int x, int z) => MarshAt(x, z) is > 0 and var marsh ? marsh * (1 - SmoothStep(0.15, 0.45, Aridity(x, z))) : 0;

    // ---------------- Bäume am Wasser ----------------

    /// <summary>Wärme für Bäume im Sumpf (<see cref="WarmthAt(int, int, double)"/>): in Gruppen, dazwischen offenes Moor; im Wasser stehen nur einzelne.</summary>
    public const double SwampGroves = 0.42, SwampLone = 0.1, SwampInWater = 0.26;

    /// <summary>So tief darf das Wasser um einen Baum im Sumpf höchstens sein.</summary>
    private const int SwampWade = 1;

    /// <summary>
    /// Wärme für Bäume auf dem nassen Boden, auf dem sonst keiner wächst: im Sumpf bis ins knöcheltiefe Wasser. Überall sonst an Ufer und Strand 0.
    /// </summary>
    private double SwampTrees(int x, int z, in Ground g)
    {
        if (g.Water != Sea || g.Height < Sea - SwampWade || !IsSwamp(x, z, g.Height)) return 0;
        double grove = SmoothStep(-0.05, 0.35, _forest.Noise(x / 46.0, 191.4, z / 46.0));
        double warmth = SwampLone + (SwampGroves - SwampLone) * grove;
        return g.Flooded ? System.Math.Min(warmth, SwampInWater) : warmth;
    }

    /// <summary>Steht hier ein Baum des Sumpfs, auf nassem Boden oder im Wasser?</summary>
    private bool InSwamp(int x, int z, int h) => h < Sea + 3 && h >= Sea - SwampWade && IsSwamp(x, z, h);

    /// <summary>
    /// Welche Art mit nassen Füßen wächst: im Warmen die Sumpfzypresse, in den heißen Tropen auf festem Boden auch der Kapok, im Gemäßigten Birke und einzelne Ahorne, in
    /// der Kälte Birke und Lärche. Ihre Klimagrenzen sind die der Wälder, um ein paar Grad gedehnt: Im Sumpf ist Wasser nie knapp.
    /// </summary>
    private static TreeKind SwampKind(double mean, bool wet, double roll) =>
        mean >= 27 ? !wet && roll < 0.45 ? TreeKind.Kapok : TreeKind.BaldCypress
        : mean >= 13 ? TreeKind.BaldCypress
        : mean >= 4 ? !wet && roll < 0.25 ? TreeKind.Maple : TreeKind.Birch
        : roll < 0.4 ? TreeKind.Larch : TreeKind.Birch;
}
