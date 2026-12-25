using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Großraum des Untergrunds. Er sagt, welche Gesteine in welcher Folge liegen und damit, welche Erze man dort suchen soll.
/// Das Land darüber (Berge, Ebenen, Schluchten) verrät ihn, zusammen mit den losen Steinen im Gras.
/// </summary>
public enum GeoProvince : byte
{
    Platform, // Tafel: Schichtgestein von mittlerer Dicke auf Gneis und Granit (Kupfer als Malachit, Zink, Limonit, etwas Kohle)
    Shield,   // Schild: Granit und Gneis bis obenhin (Zinn, Kupfer, Wismut, Hämatit, Gold)
    Basin,    // Becken: sehr dickes Schichtgestein (Kohle in allen Sorten, Salz, Phosphorit, Limonit)
    Fold,     // Faltengürtel: verkippter Schiefer und Marmor, Gneis und Granit im Kern (Kupfer, Zinn, Zink, Magnetit)
    Volcanic, // Vulkanland: Basaltdecke auf Andesit (Kupfer, Magnetit, Wismut)
}

/// <summary>Großräume des Untergrunds: Gebiete von gut anderthalb Kilometern, Grenzen verbogen. Sehr weite Ordnung über den Einzelheiten in Rocks.</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Mittlerer Abstand der Großräume, Streuung ihrer Mitten (Anteil davon), Breite des Übergangs am Rand. Vorläufig (Claude).</summary>
    public const double GeoCell = 1700, GeoJitter = 0.8, GeoFade = 200;

    /// <summary>Anteile der Großräume; der Rest ist Tafel. Vorläufig (Claude).</summary>
    private static readonly (GeoProvince Kind, double Share)[] GeoShares =
        [(GeoProvince.Shield, 0.27), (GeoProvince.Basin, 0.17), (GeoProvince.Fold, 0.12), (GeoProvince.Volcanic, 0.11)];

    private const int GeoKinds = 5;

    /// <summary>
    /// Großraum an dieser Stelle und wie tief man darin steht: 0 an der Grenze zu einem anderen, 1 ab <see cref="GeoFade"/> Blöcken
    /// dahinter; <c>Next</c> ist der Nachbar jenseits der Grenze. Gilt für die Höhe <see cref="GeoLevel"/>: Darüber und darunter liegt die
    /// Grenze im Fels etwas daneben, denn sie steht schräg.
    /// </summary>
    public (GeoProvince Kind, double Weight, GeoProvince Next) GeologyAt(int x, int z)
    {
        Span<double> far = stackalloc double[GeoKinds];
        double most = GeoDistances(x, z, far);
        int near = 0;
        for (int k = 1; k < GeoKinds; k++)
            if (far[k] < far[near]) near = k;
        int next = near;
        double other = most;
        for (int k = 0; k < GeoKinds; k++)
            if (k != near && far[k] < other) (other, next) = (far[k], k);
        return ((GeoProvince)near, SmoothStep(0, GeoFade, (other - far[near]) / 2), (GeoProvince)next);
    }

    /// <summary>
    /// Weg in Blöcken von hier zur nächsten Mitte jedes Großraums (nach <see cref="GeoProvince"/>); der kleinste sagt, in welchem man steht,
    /// der halbe Unterschied zweier Wege ist der Abstand zu ihrer Grenze. Kein Weg ist länger als der zurückgegebene Wert: Weiter entfernte
    /// Mitten sieht die Rechnung nicht, so nah werden sie angenommen (siehe <see cref="FormRegion"/>). Alle Wege ändern sich stetig.
    /// </summary>
    private double GeoDistances(int x, int z, Span<double> far)
    {
        double px = (x + _form.At(x, z, 700, 111) * 260 + _form.At(x, z, 170, 112) * 45) / GeoCell;
        double pz = (z + _form.At(x, z, 700, 113) * 260 + _form.At(x, z, 170, 114) * 45) / GeoCell;
        int cz = (int)System.Math.Floor(pz);
        far.Fill(double.MaxValue);
        double edge = System.Math.Min(pz - cz, cz + 1 - pz);
        for (int i = 0; i < 9; i++)
        {
            int iz = cz + i / 3 - 1;
            double shift = (iz & 1) * 0.5; // jede zweite Reihe versetzt, sonst sähe man das Raster
            int ix = (int)System.Math.Floor(px - shift) + i % 3 - 1;
            if (i % 3 == 1) edge = System.Math.Min(edge, System.Math.Min(px - shift - ix, ix + 1 - px + shift));
            ulong h = Hashing.Mix(Hashing.Mix((ulong)(Seed + 2011) ^ (uint)ix) ^ (uint)iz);
            double qx = ix + shift + 0.5 + ((h & 0xFFFF) / 65536.0 - 0.5) * GeoJitter - px;
            double qz = iz + 0.5 + ((h >> 16 & 0xFFFF) / 65536.0 - 0.5) * GeoJitter - pz;
            ref double best = ref far[(int)GeoOf((h >> 32 & 0xFFFF) / 65536.0)];
            best = System.Math.Min(best, qx * qx + qz * qz);
        }
        double most = (edge + 1 + (1 - GeoJitter) / 2) * GeoCell;
        for (int k = 0; k < GeoKinds; k++) far[k] = System.Math.Min(most, System.Math.Sqrt(far[k]) * GeoCell);
        return most;
    }

    private static GeoProvince GeoOf(double roll)
    {
        foreach (var (kind, share) in GeoShares)
        {
            if (roll < share) return kind;
            roll -= share;
        }
        return GeoProvince.Platform;
    }

    // ---------------- Schichtfolgen ----------------

    /// <summary>
    /// Eine Folge von Bänken. Jede Bank würfelt eine Zahl um 0, die sich über <see cref="Wide"/> Blöcke langsam ändert; danach wählt sie ihr
    /// Gestein aus <see cref="Choice"/> (das erste, dessen Grenze darüber liegt). <see cref="Turn"/> hebt jede zweite Bank und senkt die
    /// anderen: Je größer, desto regelmäßiger wechseln zwei Gesteine. <see cref="Region"/> sagt, wie stark die Gegend mitredet (ein Land hat
    /// eher Kalk, das nächste eher Schiefer).
    /// </summary>
    private sealed record Sequence(Province Province, int Thick, double Wide, double Turn, double Region, (double Below, ushort Rock)[] Choice)
    {
        /// <summary>Steil gefaltet wie das Grundgebirge, statt so flach wie die Schichten.</summary>
        public bool Steep { get; init; }

        /// <summary>Dünne Lage am Fuß mancher Bänke, zwei Blöcke dick (verwitterter Boden zwischen zwei Lavaströmen); 0: keine.</summary>
        public ushort Seam { get; init; }

        public int Salt { get; init; }

        public ushort Pick(double v)
        {
            foreach (var (below, rock) in Choice)
                if (v < below) return rock;
            return Choice[^1].Rock;
        }
    }

    /// <summary>So viele Blöcke unter dem Boden endet ungefähr, was in diesem Großraum auf dem Grundgebirge liegt (für das Lexikon).</summary>
    public static int BasementDepth(GeoProvince kind) => Successions[(int)kind].Where(s => s.Beds.Province != Province.Granite).Select(s => s.Bottom).DefaultIfEmpty(0).Max();

    private const double Rest = double.PositiveInfinity;

    // Grundgebirge: überall dieselben Bänke, damit sie unter einer Grenze hindurchlaufen
    private static readonly Sequence
        GneissBeds = new(Province.Granite, 13, 260, 0.38, 0, [(-0.76, Rocks.Marble), (0.08, Rocks.Gneiss), (0.84, BlockIds.Granite), (Rest, Rocks.Andesite)]) { Steep = true, Salt = 7 },
        GraniteBeds = new(Province.Granite, 15, 260, 0.38, 0, [(-0.08, Rocks.Gneiss), (0.76, BlockIds.Granite), (Rest, Rocks.Andesite)]) { Steep = true, Salt = 7 };

    /// <summary>
    /// Was in einem Großraum unter dem Boden liegt, von oben nach unten: jede Folge mit ihrer Unterkante in Blöcken unter der gedachten
    /// Oberfläche. Die letzte reicht bis zum Grundfels. Alle Zahlen vorläufig (Claude).
    /// </summary>
    private static readonly (int Bottom, Sequence Beds)[][] Successions =
    [
        // Tafel: bunte, dünne Schichten; darunter dunklere; am Fuß Geröll, das einmal auf dem alten Gebirge lag
        [
            (22, new(Province.Sediment, 5, 170, 0.08, 0.42, [(-0.3, BlockIds.Slate), (-0.12, Rocks.Claystone), (0.15, BlockIds.Sandstone), (0.52, BlockIds.Limestone), (Rest, Rocks.Chalk)]) { Salt = 11 }),
            (36, new(Province.Sediment, 7, 170, 0.1, 0.2, [(-0.08, BlockIds.Slate), (0.08, Rocks.Claystone), (0.34, BlockIds.Sandstone), (Rest, BlockIds.Limestone)]) { Salt = 12 }),
            (42, new(Province.Sediment, 9, 120, 0, 0, [(0.42, Rocks.Conglomerate), (Rest, BlockIds.Sandstone)]) { Salt = 13 }),
            (78, GneissBeds),
            (999, GraniteBeds),
        ],
        // Schild: das alte Gebirge selbst, oben mehr Granit, darunter mehr Gneis
        [
            (30, new(Province.Granite, 10, 220, 0.26, 0.3, [(-0.16, Rocks.Gneiss), (Rest, BlockIds.Granite)]) { Steep = true, Salt = 21 }),
            (66, GneissBeds),
            (999, GraniteBeds),
        ],
        // Becken: Ton und Sand, darunter Kalk und Kreide, darunter Schiefer und Sandstein, am Fuß Geröll
        [
            (20, new(Province.Sediment, 5, 170, 0.1, 0.25, [(-0.42, BlockIds.Slate), (0.02, Rocks.Claystone), (0.46, BlockIds.Sandstone), (Rest, Rocks.Chalk)]) { Salt = 31 }),
            (43, new(Province.Sediment, 6, 170, 0.12, 0.25, [(-0.2, Rocks.Claystone), (0.28, BlockIds.Limestone), (Rest, Rocks.Chalk)]) { Salt = 32 }),
            (65, new(Province.Sediment, 8, 190, 0.18, 0, [(0, BlockIds.Slate), (0.5, BlockIds.Sandstone), (Rest, Rocks.Conglomerate)]) { Salt = 33 }),
            (72, new(Province.Sediment, 9, 120, 0, 0, [(0.42, Rocks.Conglomerate), (Rest, BlockIds.Sandstone)]) { Salt = 13 }),
            (98, GneissBeds),
            (999, GraniteBeds),
        ],
        // Faltengürtel: Schiefer und Marmor, dann Gneis mit Marmor, im Kern Granit
        [
            (46, new(Province.Fold, 6, 180, 0.16, 0.3, [(-0.02, BlockIds.Slate), (0.44, Rocks.Marble), (Rest, BlockIds.Limestone)]) { Salt = 41 }),
            (76, new(Province.Fold, 9, 220, 0.26, 0, [(-0.5, BlockIds.Slate), (0.14, Rocks.Gneiss), (Rest, Rocks.Marble)]) { Salt = 42 }),
            (999, GraniteBeds),
        ],
        // Vulkanland: Lavaströme aus Basalt mit rotem Boden dazwischen, dann Andesit, tief Granit
        [
            (19, new(Province.Basalt, 8, 200, 0, 0.1, [(0.44, BlockIds.Basalt), (Rest, Rocks.Andesite)]) { Seam = Rocks.Claystone, Salt = 51 }),
            (62, new(Province.Basalt, 11, 220, 0.24, 0, [(-0.3, BlockIds.Basalt), (0.46, Rocks.Andesite), (Rest, Rocks.Conglomerate)]) { Salt = 52 }),
            (999, new(Province.Granite, 15, 260, 0.38, 0, [(-0.12, Rocks.Andesite), (0.76, BlockIds.Granite), (Rest, BlockIds.Basalt)]) { Steep = true, Salt = 7 }),
        ],
    ];
}
