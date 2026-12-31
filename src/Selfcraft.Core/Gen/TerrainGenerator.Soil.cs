using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Boden und Klima: Feuchte, Regen, Fruchtbarkeit, Sumpf, Steppe, Ton.</summary>
public sealed partial class TerrainGenerator
{
    // ---------------- Boden und Klima ----------------

    /// <summary>
    /// Fruchtbarkeitsstufe des Bodens (0–4 = 0–100 %) nach der Feuchtigkeit: großräumiges Rauschen, nah am Wasser feuchter,
    /// im Gebirge trockener. 100 % gibt es nur in kleinen Flecken, die verstreut immer wieder auftauchen (nicht in sehr trockenem Land).
    /// </summary>
    public int SoilTier(int x, int z, int h)
    {
        double m = Moisture(x, z, h);
        int tier = m < -0.45 ? 0 : m < -0.15 ? 1 : m < 0.15 ? 2 : 3;
        if (tier >= 1 && _richPatch.Noise(x / 6.3, 31.3, z / 6.3) > 0.4 && _richRegion.Noise(x / 70.0, 5.5, z / 70.0) > 0.05) tier = 4;
        return tier;
    }

    private double BaseMoisture(int x, int z)
    {
        double arid = Aridity(x, z);
        double m = _moisture.Noise(x / 260.0, 77.7, z / 260.0) * 1.3 * (1 - AridityCalm * System.Math.Min(1, arid)) - arid;
        return Options.Precipitation == 1 ? m : (m + 1) * Options.Precipitation - 1;
    }

    /// <summary>Feuchtigkeit etwa −1 (trocken) bis 1 (feucht).</summary>
    public double Moisture(int x, int z, int h)
    {
        double m = BaseMoisture(x, z) + _moisture.Noise(x / 60.0, 12.1, z / 60.0) * 0.3;
        if (h <= Sea + 5) m += 0.2;
        m += RiverMoisture(x, z);
        if (h > Sea + 40) m -= 0.25;
        return m;
    }

    /// <summary>In trockenem Land schwankt auch die Feuchte weniger: um diesen Anteil bei voller Trockenheit (keine feuchte Mulde mitten in der Wüste).</summary>
    private const double AridityCalm = 0.6;

    /// <summary>Wie sehr die Gegend Sumpf ist (0–1): feucht und flach.</summary>
    private double Swampiness(int x, int z) => Wetness(x, z) is >= 1 ? 1 : System.Math.Max(Wetness(x, z), MarshyAt(x, z));

    /// <summary>Dasselbe ohne die großen Sümpfe (<see cref="MarshHeight"/>): nur nach der Feuchte.</summary>
    private double Wetness(int x, int z) => System.Math.Clamp((BaseMoisture(x, z) - 0.3) / 0.15, 0, 1);

    /// <summary>Sumpf: feucht, flach, knapp über dem Meeresspiegel.</summary>
    public bool IsSwamp(int x, int z, int h) => h >= Sea - 2 && h <= Sea + 3 && Swampiness(x, z) >= 0.5 && !IsRiver(x, z);

    /// <summary>Steppe: trockenes Land mit Gras und kaum Bäumen.</summary>
    public bool IsSteppe(int x, int z) => BaseMoisture(x, z) < -0.4;

    /// <summary>Tonflecken: Rauschen mit Flecken von einigen Blöcken Größe.</summary>
    private bool ClayAt(int x, int z) => _forest.Noise(x / 14.0, 913.5, z / 14.0) > 0.18;

    /// <summary>Roter Ton wie in Vintage Story (<c>deposits/soil/clay.json</c>): nur ab diesem Regen (0–1) und dieser Jahrestemperatur.</summary>
    public const double RedClayMinRain = 0.27, RedClayMinTemperature = -10;

    /// <summary>
    /// Flecken roten Tons: in Vintage Story Scheiben mit Halbmesser 13 ± 6, 0,019 je Chunk (gut 1 % des Landes); hier ein seltenes
    /// Rauschen in derselben Größe (Schwelle vorläufig).
    /// </summary>
    public bool RedClayAt(int x, int z) => _forest.Noise(x / 18.0, 377.7, z / 18.0) > RedClayThreshold;

    private const double RedClayThreshold = 0.6;

    /// <summary>
    /// Regen wie in der Baumtabelle des Vintage-Story-Wikis (0–255), aus der Feuchtigkeit (−1 bis 1) gerade umgerechnet: trockene Steppe
    /// unter etwa 75, Sumpf über etwa 165 (Vintage-Treue 8, Teil 1; vorläufig, Selfcraft hat keine eigene Regenkarte).
    /// </summary>
    public double Rain(int x, int z, int h) => System.Math.Clamp((Moisture(x, z, h) + 1) / 2 * 255, 0, 255);
}
