using System.Collections.Concurrent;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Landschaft nach Klima an einer Stelle. <see cref="Temperate"/> ist das gewöhnliche Land aus Wiese und Wald.</summary>
public enum ClimateZone : byte { Temperate, Savanna, Desert, Heath, Tundra, Firn }

/// <summary>
/// Landschaften nach Klima: Wüste, Savanne, Heide mit Binnendünen, Tundra, Firn und Eis. Ohne Klima (<see cref="MeanTemperature"/> fehlt)
/// bleibt alles gemäßigt. Zwei Größen entscheiden: das Jahresmittel und die großräumige Trockenheit (0 bis 1). Beide ändern sich langsam;
/// die Grenzen fransen erst durch ein Rauschen auf den Schwellen aus (<see cref="Fray"/>) und lösen sich in Flecken auf (<see cref="Patch"/>).
/// Alle Schwellen und Mengen sind vorläufige Werte von Claude, nach Karten und Ansichten eingestellt.
/// </summary>
public sealed partial class TerrainGenerator
{
    // ---------------- Großraum: Jahresmittel und Trockenheit ----------------

    /// <summary>Wellenlänge der Trockengebiete (Blöcke): zusammenhängend trocken sind damit etwa 600 bis 2000 Blöcke.</summary>
    public const double DryRegion = 1300;

    /// <summary>So viel Feuchte nimmt die Trockenheit weg: der größte Teil schon in Savanne und Heide (dort gilbt das Gras), der Rest bis in die Wüste.</summary>
    public const double AridityEarly = 0.7, AridityLate = 0.25;

    /// <summary>Ab hier (Jahresmittel) wird trockenes Land Savanne und Wüste, darunter Heide und Binnendünen.</summary>
    public const double HotFrom = 14.5;

    /// <summary>Tundra beginnt in Flecken bei diesem Jahresmittel und deckt das Land ab dem zweiten.</summary>
    public const double TundraFrom = -3, TundraFull = -6;

    /// <summary>Trockenheit, ab der sich das Land zeigt (Savanne, Heide) und ab der es Wüste ist.</summary>
    public const double DryFrom = 0.2, DesertFrom = 0.58, DesertFull = 0.78;

    /// <summary>Ausfransung der Grenzen: Anteil des Rauschens an Trockenheit und Jahresmittel (ergibt Mischstreifen von 20 bis 60 Blöcken).</summary>
    private const double DryFray = 0.3, TemperatureFray = 0.8;

    private const int ZoneCell = 32, ZoneCells = 8, ZoneSize = ZoneCell * ZoneCells;

    /// <summary>Stützstellen von Jahresmittel und Trockenheit alle <see cref="ZoneCell"/> Blöcke, je Kachel von <see cref="ZoneSize"/>: das spart je Säule ein halbes Dutzend Rauschwerte.</summary>
    private readonly ConcurrentDictionary<(int, int), (double Mean, double Dry)[]> _zones = new();

    /// <summary>Jahresmittel und großräumige Trockenheit (0 bis 1), geglättet, ohne Ausfransung. Nur mit Klima aufrufen.</summary>
    private (double Mean, double Dry) Zone(int x, int z)
    {
        var key = (FloorDiv(x, ZoneSize), FloorDiv(z, ZoneSize));
        if (!_zones.TryGetValue(key, out var nodes)) _zones[key] = nodes = ZoneNodes(key.Item1, key.Item2);
        int lx = x - key.Item1 * ZoneSize, lz = z - key.Item2 * ZoneSize, i = lz / ZoneCell * (ZoneCells + 1) + lx / ZoneCell;
        double fx = lx % ZoneCell / (double)ZoneCell, fz = lz % ZoneCell / (double)ZoneCell;
        var (a, b, c, d) = (nodes[i], nodes[i + 1], nodes[i + ZoneCells + 1], nodes[i + ZoneCells + 2]);
        double wa = (1 - fx) * (1 - fz), wb = fx * (1 - fz), wc = (1 - fx) * fz, wd = fx * fz;
        return (a.Mean * wa + b.Mean * wb + c.Mean * wc + d.Mean * wd, a.Dry * wa + b.Dry * wb + c.Dry * wc + d.Dry * wd);
    }

    private (double Mean, double Dry)[] ZoneNodes(int tx, int tz)
    {
        const int side = ZoneCells + 1;
        var nodes = new (double, double)[side * side];
        for (int j = 0; j < side; j++)
        for (int i = 0; i < side; i++)
        {
            int x = tx * ZoneSize + i * ZoneCell, z = tz * ZoneSize + j * ZoneCell;
            double mean = MeanTemperature!(x, z);
            double n = _moisture.Noise(x / DryRegion, 211.3, z / DryRegion) * 0.8 + _moisture.Noise(x / (DryRegion * 0.37), 223.9, z / (DryRegion * 0.37)) * 0.3;
            double from = DryThreshold(mean);
            nodes[j * side + i] = (mean, SmoothStep(from, from + DryRamp, n));
        }
        return nodes;
    }

    /// <summary>Breite des Übergangs von feucht zu trocken im Rauschen (etwa 200 bis 300 Blöcke Land).</summary>
    private const double DryRamp = 0.46;

    /// <summary>
    /// Ab welchem Rauschwert (Mitte 0, neun Zehntel zwischen −0,38 und 0,38) das Land trocken wird. In der Hitze ist fast die Hälfte trocken,
    /// bei 10 °C ein gutes Fünftel, unter dem Gefrierpunkt nichts mehr: dort prägt die Kälte.
    /// </summary>
    private static double DryThreshold(double mean) => mean switch
    {
        >= 27 => -0.13,
        >= 18 => -0.13 + (27 - mean) / 9 * 0.07,
        >= 10 => -0.06 + (18 - mean) / 8 * 0.07,
        >= 2 => 0.01 + (10 - mean) / 8 * 0.11,
        _ => 0.12 + (2 - mean) * 0.1,
    };

    /// <summary>
    /// Wie viel trockener es hier durch die Klimazone ist, von der Feuchte (−1 bis 1) abgezogen. Auch das ewige Eis ist trocken: dort gibt es
    /// keinen Sumpf.
    /// </summary>
    private double Aridity(int x, int z)
    {
        if (MeanTemperature is null) return 0;
        var (mean, dry) = Zone(x, z);
        return SmoothStep(0.05, 0.5, dry) * AridityEarly + dry * AridityLate + (mean < -10 ? SmoothStep(-10, -12.5, mean) * 1.2 : 0);
    }

    /// <summary>Feuchte, die ein Fluss dem trockenen Land an seinen Ufern gibt (dort bleibt das Gras grün).</summary>
    private double RiverMoisture(int x, int z) =>
        MeanTemperature is null || Zone(x, z).Dry < 0.1 ? 0 : Aridity(x, z) * 0.7 * RiverGreen(x, z, 0);

    /// <summary>Rauschen auf den Schwellen (etwa −0,6 bis 0,6): Buchten von 100 Blöcken, Zungen von 30, Krümel von 7.</summary>
    private double Fray(int x, int z) =>
        Slanted(_detail, x, z, 110, 140.3) * 0.55 + Slanted(_detail, x, z, 27, 141.7) * 0.3 + Slanted(_detail, x, z, 7, 143.1) * 0.15;

    /// <summary>
    /// Rauschen im schräg liegenden Raster: Perlin-Rauschen hat Grenzen entlang seiner Achsen, die sonst als schnurgerade Kanten nach Norden
    /// oder Osten im Boden stünden.
    /// </summary>
    private static double Slanted(PerlinNoise noise, int x, int z, double size, double slice) =>
        noise.Noise((x * 0.8 + z * 0.6) / size, slice, (z * 0.8 - x * 0.6) / size);

    /// <summary>Flecken von 6 bis 18 Blöcken als Wert 0 bis 1, etwa gleich verteilt: „kleiner als s“ deckt ungefähr den Anteil s des Bodens.</summary>
    private double Patch(int x, int z, double slice) =>
        SmoothStep(-0.5, 0.5, Slanted(_detail, x, z, 17, slice) * 0.7 + Slanted(_detail, x, z, 5.5, slice + 1.4) * 0.3);

    /// <summary>Welche Landschaft an dieser Stelle vorherrscht (in den Übergängen mischen sich zwei). Seen im Land zählen nicht mit.</summary>
    public ClimateZone ZoneAt(int x, int z)
    {
        if (MeanTemperature is null) return ClimateZone.Temperate;
        var (mean, dry) = Zone(x, z);
        double fray = Fray(x, z);
        if (IsFirn(GroundWithoutLakes(x, z).Height, mean, fray)) return ClimateZone.Firn;
        if (mean + fray * TemperatureFray < (TundraFrom + TundraFull) / 2) return ClimateZone.Tundra;
        dry += fray * DryFray;
        if (dry < DryFrom) return ClimateZone.Temperate;
        if (mean + fray * TemperatureFray < HotFrom) return ClimateZone.Heath;
        return dry * (1 - RiverGreen(x, z, fray)) < (DesertFrom + DesertFull) / 2 ? ClimateZone.Savanna : ClimateZone.Desert;
    }

    // ---------------- Dünen ----------------

    /// <summary>Abstand der Dünenkämme, Anteil der flachen Luvseite daran, Höhe der Wüstendünen und der Binnendünen (Blöcke).</summary>
    public const double DuneSpacing = 62, DuneWindward = 0.72, DesertDune = 9, InlandDune = 4;

    /// <summary>Trockenheit, ab der Dünen aufwachsen und ab der sie voll sind; bis zu dieser Höhe über dem Meer (darüber stehen Simse und Fels).</summary>
    private const double DuneFrom = 0.6, DuneFull = 0.88, DuneCeiling = 18;

    /// <summary>
    /// Höhe der Düne über dem Grund, ohne Rücksicht auf die Lage (<see cref="DuneLand"/>). Der Wind weht in der ganzen Welt aus einer Richtung:
    /// lange, flache Luvseite, scharfer Kamm, kurze steile Leeseite. Die Kämme schlängeln sich und brechen quer zum Wind ab, dadurch stehen
    /// statt endloser Wellen einzelne Sicheln und Ketten da; dazwischen liegt der nackte Grund.
    /// </summary>
    private double DuneShape(int x, int z, double mean, double dry)
    {
        if (dry < DuneFrom) return 0;
        double field = DuneField(x, z, dry);
        if (field <= 0) return 0;
        if (LandformAt(x, z) is { Kind: LandformKind.Needles or LandformKind.Marsh } form && (field *= 1 - form.Weight) <= 0) return 0; // nicht zwischen Felsnadeln und Wasserarmen
        if ((field *= DuneFlat(x, z)) <= 0) return 0; // und nicht am steilen Hang
        double angle = Hashing.Unit(Seed, 7, 131, 7) * System.Math.PI * 2, cos = System.Math.Cos(angle), sin = System.Math.Sin(angle);
        double along = x * cos + z * sin, across = z * cos - x * sin;
        double warp = _hills.Noise(x / 150.0, 133.1, z / 150.0) * 46 + _hills.Noise(x / 48.0, 135.3, z / 48.0) * 7;
        double crest = Sawtooth((along + warp) / DuneSpacing);
        // quer zum Wind bricht die Kette ab: Höhe wechselt je Kamm und entlang des Kamms
        double chain = 0.62 + 1.1 * _hills.Noise(along / 90.0, 137.9, across / 75.0);
        double ripple = Sawtooth((along * 0.96 + across * 0.28 + warp * 0.5) / 19) * (0.6 + _hills.Noise(x / 60.0, 139.2, z / 60.0));
        double tall = InlandDune + (DesertDune - InlandDune) * SmoothStep(HotFrom - 1.5, HotFrom + 1.5, mean);
        return field * (crest * tall * System.Math.Clamp(chain, 0, 1.25) + ripple * tall * 0.13);
    }

    /// <summary>Querschnitt einer Düne, 0 bis 1 je Periode: erst sanft ansteigend, am Kamm scharf, dann steil hinab mit flachem Fuß.</summary>
    private static double Sawtooth(double v)
    {
        double p = v - System.Math.Floor(v);
        if (p < DuneWindward)
        {
            double s = p / DuneWindward;
            return s * s * (3 - 2 * s) * 0.6 + s * s * 0.4;
        }
        double t = 1 - (p - DuneWindward) / (1 - DuneWindward);
        return System.Math.Pow(t, 1.4);
    }

    /// <summary>Wie sehr hier Sand liegt (0 bis 1): Sandmeere wechseln mit Fels- und Kieswüste.</summary>
    private double DuneField(int x, int z, double dry) => SmoothStep(DuneFrom, DuneFull, dry) * SmoothStep(-0.14, 0.16, _hills.Noise(x / 420.0, 131.7, z / 420.0));

    /// <summary>Wo Sand liegen bleibt: über dem Strand und unter den Simsen des Hochlands.</summary>
    private static double DuneLand(double height) =>
        SmoothStep(Sea + 2, Sea + 7, height) * (1 - SmoothStep(Sea + DuneCeiling, Sea + DuneCeiling + 12, height));

    /// <summary>Höhe, die das Klima dazugibt: Dünen; unter ihnen ist der Grund von den kleinsten Buckeln befreit, sonst zerfallen ihre Linien.</summary>
    private double ClimateHeight(int x, int z, double height)
    {
        if (MeanTemperature is null) return height;
        var (mean, dry) = Zone(x, z);
        if (dry < DuneFrom) return height;
        double land = DuneLand(height);
        if (land <= 0) return height;
        double dune = DuneShape(x, z, mean, dry);
        if (dune <= 0) return height;
        double calm = SmoothStep(0, 2, dune) * land;
        return height + dune * land - _detail.Noise(x / 24.0, z / 24.0) * 2.5 * calm;
    }

    // ---------------- Schnee und Eis ----------------

    /// <summary>
    /// Schneegrenze in Blöcken über dem Meer: bei 10 °C bleibt der Firn nur auf den höchsten Bergen (91), bei −8 °C schon auf Hügeln (30),
    /// ab −14 °C überall.
    /// </summary>
    public static double SnowLine(double mean) => 30 + (mean + 8) * (mean > -8 ? 3.4 : 5);

    /// <summary>So weit schwankt die Schneegrenze (Blöcke je Einheit der Ausfransung).</summary>
    internal const double SnowFray = 16;

    private static bool IsFirn(int h, double mean, double fray) => h > Sea + SnowLine(mean) + fray * SnowFray;

    /// <summary>So viele Blöcke unter der Schneegrenze liegt noch Schnee in Flecken.</summary>
    internal const double SnowPatches = 9;

    /// <summary>Gewässer frieren in Ufernähe ab diesem Jahresmittel, ganz zu ab dem zweiten.</summary>
    public const double IceFrom = -5, IceFull = -10;

    /// <summary>
    /// Trägt das Wasser hier in der Kälte Eis? Zuerst frieren flache Ufer und Seen, tiefes Meer und Flussmitten zuletzt; dazwischen
    /// treiben Schollen. Wo Wind den Schnee liegen lässt, ist das Eis verschneit.
    /// </summary>
    private bool Frozen(int x, int z, int h, int water)
    {
        if (MeanTemperature is null) return false;
        double mean = Zone(x, z).Mean;
        return mean <= IceFrom + 1 && mean < FreezesBelow(x, z, h, water);
    }

    /// <summary>
    /// Unter diesem Jahresmittel trägt die Säule Eis; mit den Jahreszeiten vergleicht der Server das Tagesmittel damit
    /// (<see cref="SeasonFrost.Ice"/>). Kälter als <paramref name="coldest"/> wird es nie: wo selbst das nicht reicht, kommt −∞ heraus.
    /// </summary>
    private double FreezesBelow(int x, int z, int h, int water, double coldest = double.NegativeInfinity)
    {
        if (water > Sea && WaterFallsAt(x, z, water)) return double.NegativeInfinity; // an den Stufen eines Bachs bleibt es offen
        // Eisdecke = Frost × 1,7 − Tiefe und Ausfransung; hier umgekehrt: welcher Frost ergibt die Decke, die diese Säule braucht?
        double held = 0.55 * System.Math.Min(1, (water - h) / 12.0) - Fray(x, z) * 0.7;
        double Mean(double cover) => IceFrom - (cover + held) / 1.7 * (IceFrom - IceFull);
        if (Mean(0.05) <= coldest) return double.NegativeInfinity;
        // Schollen: Zellen von etwa 6 Blöcken, je dichter das Eis, desto mehr davon und desto schmaler die Rinnen
        var (edge, cell) = Floe(x, z);
        double need = System.Math.Clamp(System.Math.Max(cell, 1.1 - edge), 0.05, 1);
        if (h > water - 6 && RiverAt(x, z) is { Edge: < 0, Lake: false } river) // in der Flussmitte zieht die Strömung
            need = System.Math.Min(1.2, need + 0.45 * (1 - SmoothStep(0.2, 0.75, 1 + river.Edge / river.Half)));
        return Mean(need);
    }

    /// <summary>Eis, wie es an dieser Stelle aussieht: verschneit oder blank.</summary>
    private ushort IceAt(int x, int z) => Patch(x, z, 151.3) < 0.45 ? BlockIds.SnowyIce : BlockIds.Ice;

    /// <summary>Eisscholle an dieser Stelle: Abstand zum Rand der Zelle (Blöcke) und ihre Zufallszahl 0 bis 1.</summary>
    private (double Edge, double Cell) Floe(int x, int z)
    {
        const double size = 6.5;
        int cx = (int)System.Math.Floor(x / size), cz = (int)System.Math.Floor(z / size), bx = 0, bz = 0;
        double d1 = double.MaxValue, d2 = double.MaxValue;
        for (int j = cz - 1; j <= cz + 1; j++)
        for (int i = cx - 1; i <= cx + 1; i++)
        {
            double dx = (i + Hashing.Unit(Seed, i, 152, j)) * size - x, dz = (j + Hashing.Unit(Seed, i, 153, j)) * size - z;
            double d = System.Math.Sqrt(dx * dx + dz * dz);
            if (d < d1) { d2 = d1; d1 = d; (bx, bz) = (i, j); }
            else if (d < d2) d2 = d;
        }
        return ((d2 - d1) / 2, Hashing.Unit(Seed, bx, 154, bz));
    }

    // ---------------- Boden ----------------

    /// <summary>
    /// Boden der Klimazone statt Gras und Erde. <paramref name="deep"/> ist die Zahl der Blöcke unter der Oberfläche aus <paramref name="under"/>
    /// (gewöhnlich 3). Nicht für Flussbett, Sumpf, Meeresgrund und Seen. Ohne <paramref name="firn"/> kommt der Boden heraus, der darunter liegt.
    /// </summary>
    private void ClimateGround(int x, int z, int h, int drop, bool bare, bool beach, ref ushort top, ref ushort under, ref int deep, bool firn = true)
    {
        if (MeanTemperature is null) return;
        var (mean, dry) = Zone(x, z);
        if (GlacierGround(x, z, h, drop, mean, bare, ref top, ref under, ref deep)) return; // Paket Flora: auch im Sommer
        if (firn && h >= Sea && h > Sea + SnowLine(mean) - SnowFray && (drop < BareDrop || !bare) && IsFirn(h, mean, Fray(x, z))) // an der Felskante nur, wo sich auch Erde hält (GrassyRim)
        {
            (top, under, deep) = (BlockIds.Firn, BlockIds.Firn, bare ? 1 : 2);
            return;
        }
        if (beach) return;
        if (mean < TundraFrom + 1)
        {
            if (!bare) TundraGround(x, z, h, drop, mean, ref top, ref under);
            return;
        }
        if (dry <= DryFrom - 0.2) return;
        double fray = Fray(x, z);
        dry += fray * DryFray;
        double sand = DuneShape(x, z, mean, Zone(x, z).Dry) * DuneLand(h);
        if (mean + fray * TemperatureFray >= HotFrom) HotGround(x, z, dry * (1 - RiverGreen(x, z, fray)), sand, bare, ref top, ref under, ref deep);
        else HeathGround(x, z, dry * (1 - RiverGreen(x, z, fray)), sand, bare, ref top, ref under, ref deep);
    }

    /// <summary>Sand liegt unter einer Düne so tief wie sie hoch ist, dazu die gewöhnlichen drei Blöcke.</summary>
    private static int SandDepth(double sand) => System.Math.Min(MaxDeep, 3 + (int)System.Math.Ceiling(sand));

    /// <summary>
    /// Am Fluss bleibt auch die Wüste grün: 1 am Ufer, 0 ab etwa 20 Blöcken Abstand. Dort wachsen Gras und Bäume, dort findet man Holz.
    /// </summary>
    private double RiverGreen(int x, int z, double fray) => 1 - SmoothStep(GreenFull, GreenEnd, RiverValue(x, z) + fray * GreenFray);

    /// <summary>So weit vom Rand des Flusses ist das Land ganz grün, so weit gar nicht mehr, und um so viel franst die Grenze aus (Blöcke).</summary>
    private const double GreenFull = 4, GreenEnd = 20, GreenFray = 9;

    /// <summary>Kahle Flecken der Savanne: Anteil des Bodens an der Grenze zur Wüste (an der Grenze zum Grünen keiner).</summary>
    public const double SavannaBare = 0.34;

    /// <summary>Anteil des verdorrten Grasbodens in der Savanne; der Rest bleibt gewöhnliches Gras, dort weiden Tiere.</summary>
    public const double SavannaStraw = 0.6;

    /// <summary>
    /// Savanne: verdorrtes Gras mit kahlen, rissigen Flecken, die zur Wüste hin zunehmen. Wüste: Dünen aus Sand; dazwischen Sand mit Steinen und
    /// Platten aus blankem Sandstein. Letzte Grasinseln am Rand.
    /// </summary>
    private void HotGround(int x, int z, double dry, double sand, bool bare, ref ushort top, ref ushort under, ref int deep)
    {
        if (bare && sand < 1) return; // Felswände zeigen das Gestein der Gegend
        double patch = Patch(x, z, 145.6);
        if (dry < DesertFrom)
        {
            double ripe = SmoothStep(DryFrom, DesertFrom, dry);
            if (patch < SavannaBare * ripe) top = BlockIds.CrackedEarth;
            else if (Patch(x, z, 178.2) < SavannaStraw * SmoothStep(0, 0.4, ripe)) top = BlockIds.DryTurf;
            return;
        }
        double desert = SmoothStep(DesertFrom, DesertFull, dry);
        if (sand < 0.7 && patch > SavannaBare + (1 - SavannaBare) * desert) { top = BlockIds.DryTurf; return; } // letzte Grasinsel
        // Flugsand auf der Steinwüste
        if (sand >= 0.7 || Slanted(_hills, x, z, 38, 149.9) + Slanted(_hills, x, z, 9, 150.6) * 0.3 > 0.2)
        {
            (top, under, deep) = (BlockIds.Sand, BlockIds.Sand, SandDepth(sand));
            return;
        }
        if (patch < SavannaBare * (1 - desert)) { top = BlockIds.CrackedEarth; return; }
        double rocky = Slanted(_hills, x, z, 64, 147.4) * 0.7 + Slanted(_hills, x, z, 13, 148.8) * 0.35;
        if (rocky > 0.24) (top, under, deep) = (BlockIds.Sandstone, BlockIds.Sandstone, 5);
        // Steine werden allmählich dichter statt an einer Linie zu beginnen
        else (top, under, deep) = (rocky + Hashing.Unit(Seed, x, 151, z) * 0.3 > 0 ? BlockIds.StonySand : BlockIds.Sand, BlockIds.Sand, 4);
    }

    /// <summary>Heide: Anteil des Bodens unter Heidekraut in voll trockenem Land.</summary>
    public const double HeathCover = 0.62;

    /// <summary>Gemäßigt trocken: Heidekraut auf sandigem Boden zwischen Gras; im trockensten Kern Binnendünen aus hellem Sand.</summary>
    private void HeathGround(int x, int z, double dry, double sand, bool bare, ref ushort top, ref ushort under, ref int deep)
    {
        if (bare && sand < 1) return;
        if (dry < DryFrom) return;
        double patch = Patch(x, z, 145.6);
        // die Dünen sind an den Rändern überwachsen und oben offen; abseits davon weht der Sand in flachen Feldern
        double blown = Slanted(_hills, x, z, 58, 149.9) + Slanted(_hills, x, z, 12, 150.6) * 0.35 - 0.3 * (1 - SmoothStep(0.6, 0.9, dry));
        if (sand > 0.6 + patch * 1.6 || blown > 0.26)
        {
            (top, under, deep) = (BlockIds.Sand, BlockIds.Sand, SandDepth(sand));
            return;
        }
        double field = SmoothStep(-0.35, 0.2, Slanted(_hills, x, z, 85, 155.2));
        if (patch < HeathCover * SmoothStep(DryFrom, 0.6, dry) * field) (top, under) = (BlockIds.HeathSoil, sand > 0.5 ? BlockIds.Sand : under);
        else if (Patch(x, z, 178.2) < 0.45 * SmoothStep(0.4, 0.8, dry)) top = BlockIds.DryTurf;
    }

    /// <summary>Halbmesser der Frostpolygone (Blöcke): auf flachem Boden sortiert der Frost Steine zu Ringen.</summary>
    private const double FrostPolygon = 9;

    /// <summary>
    /// Tundra: Moos in den Senken, Flechten auf den Kuppen, dazwischen Gras; Felder aus Kies und Steinen und auf ganz flachem Boden
    /// Steinringe (Frostpolygone).
    /// </summary>
    private void TundraGround(int x, int z, int h, int drop, double mean, ref ushort top, ref ushort under)
    {
        double cold = SmoothStep(TundraFrom, TundraFull, mean + Fray(x, z) * TemperatureFray);
        if (cold <= 0 || Patch(x, z, 145.6) >= cold) return;
        double patch = Growth(x, z); // kleine Flecken: Kies, Moos, Flechte und Gras liegen durcheinander, nicht in großen Flächen
        double rocky = Slanted(_hills, x, z, 52, 156.3) * 0.75 + Slanted(_hills, x, z, 11, 157.5) * 0.35 - patch * TundraMosaic * 0.5;
        if (rocky > (drop > 0 ? 0.42 : 0.3)) // am Hang hält die Narbe den Kies eher fest
        {
            top = Hashing.Unit(Seed, x, 158, z) < 0.16 ? BlockIds.Stone : BlockIds.Gravel;
            under = BlockIds.Gravel;
            return;
        }
        if (rocky < -0.16 && drop <= 1 && StoneRing(x, z)) { top = BlockIds.Gravel; return; }
        // am Hang kriecht der nasse Boden über dem Frost talwärts: Seine Zungen schieben Steine vor sich her, die an der Kante liegen bleiben
        if (drop is > 0 and < BareDrop && Slanted(_hills, x, z, 33, 157.9) > 0.2 && Hashing.Unit(Seed, x, 163, z) < TongueStones)
        {
            top = drop > 1 ? BlockIds.Stone : BlockIds.Gravel;
            return;
        }
        // in manchen Gegenden herrscht Moos, in anderen Flechte; auf den Kuppen ist es trockener
        double region = Slanted(_hills, x, z, 130, 158.6) * 1.1 + System.Math.Clamp((h - Sea - 12) / 60.0, -0.12, 0.25);
        double cover = Patch(x, z, 159.7) + region - patch * TundraMosaic;
        if (cover > 0.66) top = BlockIds.LichenGround;
        else if (cover < 0.42) top = BlockIds.MossGround;
    }

    /// <summary>Anteil der Kanten an den Bodenzungen der Tundra, auf denen Steine liegen (vorläufig).</summary>
    private const double TongueStones = 0.45;

    /// <summary>Wie stark die Flecken des Bewuchses (<see cref="Growth"/>) den Boden der Tundra mischen.</summary>
    private const double TundraMosaic = 0.3;

    /// <summary>Liegt hier der Rand eines Frostpolygons? Zellen um verschobene Punkte, der Rand ist etwa einen Block breit.</summary>
    private bool StoneRing(int x, int z)
    {
        int cx = (int)System.Math.Floor(x / FrostPolygon), cz = (int)System.Math.Floor(z / FrostPolygon);
        double d1 = double.MaxValue, d2 = double.MaxValue;
        for (int j = cz - 1; j <= cz + 1; j++)
        for (int i = cx - 1; i <= cx + 1; i++)
        {
            ulong at = Hashing.Hash(Seed, i, 160, j); // ein Wurf für beide Richtungen: Danach fragt jede Säule der Tundra
            double dx = (i + 0.15 + 0.7 * ((at & 0xFFFF) / 65536.0)) * FrostPolygon - x, dz = (j + 0.15 + 0.7 * ((at >> 16 & 0xFFFF) / 65536.0)) * FrostPolygon - z;
            double d = dx * dx + dz * dz;
            if (d < d1) { d2 = d1; d1 = d; }
            else if (d < d2) d2 = d;
        }
        return System.Math.Sqrt(d2) - System.Math.Sqrt(d1) < 1.1 && Hashing.Unit(Seed, x, 162, z) < 0.88;
    }

    /// <summary>
    /// Boden, den ein Bauwerk auf seinem geebneten Platz liegen lässt: der des Umlands, sonst stünde in der Wüste ein grünes Rasenviereck.
    /// <paramref name="usual"/> gilt, wo das Klima nichts anderes vorgibt.
    /// </summary>
    public ushort PlotGround(int x, int z, int h, ushort usual, bool firn = true)
    {
        ushort top = usual, under = usual;
        int deep = 0;
        ClimateGround(x, z, h, drop: 0, bare: false, beach: false, ref top, ref under, ref deep, firn);
        return LocalGround(top, x, z);
    }

    // ---------------- Bäume ----------------

    /// <summary>Bäume je Säule in der Savanne: im Schnitt einer auf 22 × 22 Blöcken.</summary>
    public const double SavannaTrees = 0.0021;

    /// <summary>Bäume je Säule auf der Heide in einer Gruppe und dazwischen.</summary>
    public const double HeathGroup = 0.012, HeathTrees = 0.0015;

    /// <summary>So viel Wärme bleibt in der Tundra in einem geschützten Gehölz (Anteil); außerhalb der Gehölze keine.</summary>
    public const double TundraGrove = 0.4;

    /// <summary>
    /// Wärme, die diese Klimazone den Bäumen lässt (0 bis 1, <see cref="WarmthAt(int, int, double)"/>): Savanne einzeln, Wüste nur am Fluss, Heide
    /// in lichten Gruppen, Tundra nur in Gehölzen, und kurz unter der Schneegrenze (<paramref name="line"/>, Höhe) endet jeder Wald.
    /// </summary>
    private double ClimateTrees(int x, int z, int h, out double line)
    {
        line = double.MaxValue;
        if (MeanTemperature is null) return 1;
        var (mean, dry) = Zone(x, z);
        double fray = Fray(x, z);
        line = Sea + SnowLine(mean) + fray * SnowFray;
        double share = 1 - SmoothStep(line - 16, line - 2, h);
        if (share <= 0) return 0;
        if (mean < TundraFrom + 1)
        {
            double cold = SmoothStep(TundraFrom, TundraFull, mean + fray * TemperatureFray);
            bool grove = _forest.Noise(x / 75.0, 163.4, z / 75.0) > 0.14;
            return share * (1 - cold * (grove ? 1 - TundraGrove : 1));
        }
        dry = (dry + fray * DryFray) * (1 - RiverGreen(x, z, fray));
        if (dry < DryFrom) return share;
        if (mean + fray * TemperatureFray < HotFrom)
        {
            bool group = _forest.Noise(x / 34.0, 164.8, z / 34.0) > 0.12;
            return share * WarmthFor(group ? HeathGroup : HeathTrees) * (1 - 0.6 * SmoothStep(0.6, 0.9, dry));
        }
        double fade = SmoothStep(DryFrom, DryFrom + 0.12, dry); // vom Wald zur Savanne
        return share * (1 + (WarmthFor(SavannaTrees) - 1) * fade) * (1 - SmoothStep(DesertFrom, DesertFull - 0.05, dry));
    }

    /// <summary>
    /// Abzug vom Waldrauschen, wo die Klimazone den Wald auslichtet: ohne Bäume auch kein Laubboden, keine Farne und Pilze. Die Baumgrenze am
    /// Berg zählt nicht mit, dort liegt ohnehin Firn oder Fels.
    /// </summary>
    private double ClimateOpen(int x, int z) => MeanTemperature is null ? 0 : 0.6 * (1 - ClimateTrees(x, z, Sea, out _));

    /// <summary>
    /// Jahresmittel und Regen für die Wahl der Baumart. In den Trockengebieten passt sonst oft keine Art, und dann entschiede allein die
    /// Temperatur (Kapok in der Wüste); so stehen dort Akazien, in kühlerer Savanne auch Zypressen, auf der Heide Kiefern und Birken.
    /// <paramref name="grove"/> ist der Wurf des Hains (0 bis 1).
    /// </summary>
    private (double Mean, double Rain) TreeClimate(int x, int z, int h, double grove)
    {
        double mean = MeanTemperature!(x, z), rain = Rain(x, z, h);
        double dry = Zone(x, z).Dry;
        if (dry <= DryFrom - 0.1) return (mean, rain);
        if (mean < HotFrom) return (System.Math.Min(mean, 7.9), System.Math.Max(rain, 52));
        if (mean < 23 && grove * 7 % 1 < 0.7) mean = 23; // die Akazie wächst ab 22 °C, das Jahresmittel schwankt je Baum um ein gutes halbes Grad
        return (mean, System.Math.Clamp(rain, 62, dry > 0.3 ? 88 : 140));
    }

    // ---------------- Bewuchs ----------------

    /// <summary>So hoch wird ein Säulenkaktus höchstens (Blöcke).</summary>
    public const int TallestCactus = 6;

    /// <summary>Säulenkakteen je Säule in lockeren Beständen der Wüste.</summary>
    public const double ColumnCacti = 0.003;

    private static bool IsDesertGround(ushort top) => top is BlockIds.Sand or BlockIds.StonySand or BlockIds.Sandstone;

    /// <summary>
    /// Teil eines Säulenkaktus im Block <paramref name="up"/> über dem Boden (0 = gleich darüber), sonst Luft. Die ganze Säule hängt nur an der
    /// Stelle, damit übereinanderliegende Chunks dieselbe bauen. Arme trägt höchstens ein Glied, und nie das unterste.
    /// </summary>
    private ushort CactusPart(int x, int z, int h, ushort top, int up)
    {
        if (!IsDesertGround(top) || h < Sea + 3 || Hashing.Unit(Seed, x, 166, z) >= ColumnCacti * 2) return BlockIds.Air;
        if (MeanTemperature is null || !InDesert(x, z, out double sand) || sand > 1.5) return BlockIds.Air;
        // Bestände: in manchen Gegenden dicht, in anderen keiner
        double stand = SmoothStep(-0.08, 0.35, Slanted(_forest, x, z, 95, 167.2));
        if (Hashing.Unit(Seed, x, 166, z) >= ColumnCacti * 2 * stand || EntrancesNear(x, z, MouthReach).Count > 0) return BlockIds.Air; // auch nicht auf dem Felssaum eines Eingangs
        double size = Hashing.Unit(Seed, x, 168, z);
        int height = 2 + (int)(size * size * (TallestCactus - 1));
        if (up >= height) return BlockIds.Air;
        if (up == height - 1) return BlockIds.CactusTop;
        bool arms = height >= 3 && Hashing.Unit(Seed, x, 169, z) < 0.75 && up == System.Math.Max(1, height - 2 - (int)(Hashing.Unit(Seed, x, 170, z) * 1.6));
        return arms ? BlockIds.CactusArms : BlockIds.CactusStem;
    }

    /// <summary>Könnte hier ein Kaktus stehen (für den Startpunkt)? Rechnet mit Sandboden, auch wo es Fels oder Erde ist: dann sucht man eben weiter.</summary>
    private bool MayCarryCactus(int x, int z, int h) =>
        BlockIds.IsCactus(CactusPart(x, z, h, BlockIds.Sand, 0)) || ClimatePlant(x, z, h, BlockIds.Sand) is { } plant && BlockIds.IsCactus(plant);

    /// <summary>Heiß und trocken genug für die Wüste? <paramref name="sand"/> ist die Höhe der Düne hier.</summary>
    private bool InDesert(int x, int z, out double sand)
    {
        var (mean, dry) = Zone(x, z);
        sand = 0;
        double fray = Fray(x, z);
        if (dry + fray * DryFray < DesertFrom || mean + fray * TemperatureFray < HotFrom) return false;
        sand = DuneShape(x, z, mean, dry);
        return true;
    }

    /// <summary>Was auf dem Boden dieser Klimazone wächst oder liegt; <c>null</c> überlässt es dem gewöhnlichen Bewuchs.</summary>
    private ushort? ClimatePlant(int x, int z, int h, ushort top)
    {
        if (MeanTemperature is null) return null;
        if (top == BlockIds.Firn) return BlockIds.Air;
        var (mean, dry) = Zone(x, z);
        bool cold = mean < TundraFrom + 1, high = h > Sea + SnowLine(mean) - SnowFray;
        if (!cold && !high && dry <= DryFrom - 0.2) return null;
        double fray = Fray(x, z);
        // unter der Schneegrenze liegt Schnee in Flecken, erst wenig, dann fast überall
        double below = Sea + SnowLine(mean) + fray * SnowFray - h;
        if (below < SnowPatches && Patch(x, z, 171.6) > below / SnowPatches) return BlockIds.SnowLayer;
        double r = Hashing.Unit(Seed, x, 172, z);
        if (cold) return TundraPlant(x, z, h, top, mean + fray * TemperatureFray, r);
        dry = (dry + fray * DryFray) * (1 - RiverGreen(x, z, fray));
        if (dry < DryFrom && !BlockIds.IsClimateGround(top)) return null;
        return mean + fray * TemperatureFray >= HotFrom ? HotPlant(x, z, top, mean, dry, r) : HeathPlant(x, z, top, dry, r);
    }

    /// <summary>Hohes Savannengras je Säule in dichten Beständen; dazwischen wächst das gewöhnliche hohe Gras, dort vom Klima gelb gefärbt.</summary>
    public const double SavannaGrassCover = 0.55;

    private ushort? HotPlant(int x, int z, ushort top, double mean, double dry, double r)
    {
        double clump = _detail.Noise(x / 21.0, 173.5, z / 21.0) * 0.7 + _detail.Noise(x / 6.0, 174.9, z / 6.0) * 0.4;
        if (Soil.IsGrass(top) || top == BlockIds.DryTurf)
        {
            double tall = SavannaGrassCover * SmoothStep(DryFrom, DryFrom + 0.15, dry) * SmoothStep(-0.2, 0.25, clump);
            if (r < tall) return BlockIds.SavannaGrass;
            if (r > 0.996) return BlockIds.DryShrub;
            return top != BlockIds.DryTurf ? null : r < tall + 0.12 ? BlockIds.DryGrassTuft : BlockIds.Air;
        }
        if (top == BlockIds.CrackedEarth)
            return r < 0.05 ? BlockIds.DryGrassTuft : r < 0.065 ? BlockIds.DryShrub : BlockIds.Air;
        if (!IsDesertGround(top)) return BlockIds.Air;
        bool open = DuneShape(x, z, mean, Zone(x, z).Dry) > 1.5; // auf den Dünen hält sich nur vereinzelt Gras
        double green = SmoothStep(-0.25, 0.35, clump);
        if (open) return r < 0.012 * green ? BlockIds.DryGrassTuft : BlockIds.Air;
        // Anteile nacheinander von einem Wurf abgezogen
        ReadOnlySpan<(double Share, ushort Id)> kinds =
        [
            (0.045 * green, BlockIds.DryGrassTuft), (0.004 + 0.014 * green, BlockIds.DryShrub), (0.003 * green, BlockIds.BarrelCactus),
            (0.005 * green * green, BlockIds.PricklyPear), (0.0013 * green, BlockIds.OrganCactus),
        ];
        foreach (var (share, id) in kinds)
        {
            if (r < share) return id;
            r -= share;
        }
        return BlockIds.Air;
    }

    private ushort? HeathPlant(int x, int z, ushort top, double dry, double r)
    {
        double broom = SmoothStep(0.12, 0.4, _detail.Noise(x / 26.0, 175.3, z / 26.0));
        if (top == BlockIds.HeathSoil)
            return r < 0.08 * broom ? BlockIds.Broom : r < 0.82 ? BlockIds.Heather : r < 0.86 ? BlockIds.SilverGrass : BlockIds.Air;
        if (top == BlockIds.Sand)
        {
            double tufts = SmoothStep(-0.1, 0.35, _detail.Noise(x / 11.0, 176.7, z / 11.0));
            return r < 0.02 + 0.26 * tufts ? BlockIds.SilverGrass : r > 0.994 ? BlockIds.Heather : BlockIds.Air;
        }
        if (top == BlockIds.DryTurf) return r < 0.22 ? BlockIds.SilverGrass : r < 0.28 ? BlockIds.DryGrassTuft : r > 0.96 ? BlockIds.Heather : BlockIds.Air;
        if (!Soil.IsGrass(top)) return null;
        double near = SmoothStep(DryFrom, 0.6, dry);
        if (r < 0.03 * broom * near) return BlockIds.Broom;
        if (r < 0.1 * near) return BlockIds.Heather;
        return r < 0.2 * near ? BlockIds.SilverGrass : null;
    }

    /// <summary>Zwergsträucher und dürre Büschel der Tundra in ihren Beständen, am Hang dichter: Auf gleich tiefen Stufen verteilt sähe jede aus wie die nächste.</summary>
    private const double TundraShrubs = 0.36, TundraTufts = 0.3, SlopeScrub = 0.2;

    /// <summary>So viel mehr Sträucher stehen im Windschatten einer Kante (<see cref="Sheltered"/>).</summary>
    private const double LeeShrubs = 2.5;

    /// <summary>Steht gleich daneben eine Kante von mindestens zwei Blöcken?</summary>
    private bool Sheltered(int x, int z, int h) =>
        SurfaceHeight(x + 1, z) > h + 1 || SurfaceHeight(x - 1, z) > h + 1 || SurfaceHeight(x, z + 1) > h + 1 || SurfaceHeight(x, z - 1) > h + 1;

    private ushort? TundraPlant(int x, int z, int h, ushort top, double mean, double r)
    {
        double clump = _detail.Noise(x / 16.0, 177.9, z / 16.0), growth = Growth(x, z), steep = Steepness(x, z);
        bool lee = Sheltered(x, z, h); // im Windschatten einer Kante liegt im Winter Schnee und schützt, was dort wächst
        double shrubs = TundraShrubs * (lee ? LeeShrubs : 1) * SmoothStep(lee ? -0.1 : 0.08, 0.45, growth + SlopeScrub * steep) * (0.5 + 0.5 * steep), tufts = TundraTufts * SmoothStep(0.05, -0.35, growth) * (0.5 + 0.5 * steep);
        if (top == BlockIds.MossGround)
        {
            // Wollgras steht nass: unten im Land, in Beständen
            double cotton = 0.35 * SmoothStep(0.05, 0.4, clump) * (1 - SmoothStep(Sea + 6, Sea + 20, h));
            return r < cotton ? BlockIds.CottonGrass : r < cotton + 0.06 + shrubs ? BlockIds.DwarfShrub : r > 1 - tufts * steep ? BlockIds.DryGrassTuft : r > 0.985 - tufts * steep ? BlockIds.Lichen : BlockIds.Air;
        }
        if (top == BlockIds.LichenGround) return r < 0.16 ? BlockIds.Lichen : r < 0.18 + shrubs ? BlockIds.DwarfShrub : r > 1 - tufts ? BlockIds.DryGrassTuft : r > 0.985 - 0.02 * steep - tufts ? BlockIds.LooseStones : BlockIds.Air;
        if (top is BlockIds.Gravel or BlockIds.Stone) return r < 0.05 ? BlockIds.LooseStones : r < 0.08 ? BlockIds.Lichen : BlockIds.Air;
        if (!Soil.IsGrass(top)) return null;
        double cold = SmoothStep(TundraFrom, TundraFull, mean);
        if (r < (0.04 + shrubs) * cold) return BlockIds.DwarfShrub;
        return r < 0.6 * cold ? BlockIds.Air : null; // das Gras der Tundra ist kurz
    }
}
