using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Was auf dem Boden wächst und liegt: Bäume, Unterwuchs, wilde Feldfrüchte, lose Dinge.</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Teil 29: zusätzliche lose Steine je Säule im dichten Wald (vorläufig von Claude).</summary>
    public const double ForestStones = 0.008;

    /// <summary>Lose Steine je Säule im flachen Schichtland und überall sonst.</summary>
    private const double FewStones = 0.004, MostStones = 0.012;

    /// <summary>
    /// Was auf dem Boden liegt oder wächst: über flachen Lagerstätten lose Erzbrocken als Hinweis, sonst lose Steine
    /// (in Grundgebirge, Lava und Gebirge öfter), Feuerstein (über seinen Adern), Gras und Sträucher. Lose Steine sind aus dem Gestein darunter.
    /// </summary>
    private ushort SurfaceItem(int x, int z, int h, ushort top, IReadOnlyList<Deposit> deposits, ref RockColumns? rocks)
    {
        if (CactusPart(x, z, h, top, 0) is var cactus && cactus != BlockIds.Air) return cactus; // höher als ein Block: der Rest steht in GenerateTerrain
        if (FloraSurface(x, z, h, top) is var flora && flora != BlockIds.Air) return flora; // Paket Flora (Content/Flora/TerrainGenerator.Flora.cs)
        if (ShorePlant(x, z, h, top) is var shore && shore != BlockIds.Air) return shore;
        bool grass = Soil.IsGrass(top);
        if (!grass && !(top == BlockIds.Sand && h >= Sea) && !BlockIds.IsClimateGround(top)) return ClimatePlant(x, z, h, top) is not { } own ? BlockIds.Air
            : own == BlockIds.LooseStones ? LooseFrom(ref rocks, x, z, h, h - UnderSoil) : own;
        double r = Hashing.Unit(Seed, x, 19, z);
        if (OreHint(x, z, h, deposits) is var ore && ore != BlockIds.Air) return ore;
        // Das Gestein kostet am meisten, darum zuerst die Würfe
        double forest = grass ? ForestStones * SmoothStep(LitterFrom, LitterFull, ForestNoise(x, z)) : 0; // Teil 29: auf dem Waldboden mehr lose Steine
        if (r < MostStones + forest)
        {
            var columns = ColumnsOf(ref rocks, x, z);
            columns.Enter(x, z, h);
            ushort rock = columns.At(h - UnderSoil, out var province);
            if (r < (province == Province.Sediment && h < Sea + 30 ? FewStones : MostStones) + forest) return Rocks.LooseOf(rock);
        }
        // Vintage Story: loser Feuerstein liegt nur über Feuersteinadern, auf jeder zehnten Säule
        if (Hashing.Unit(Seed, x, 23, z) < 0.1 && FlintVeinAt(x, z, 4))
        {
            var columns = ColumnsOf(ref rocks, x, z);
            columns.Enter(x, z, h);
            if (Rocks.HoldsFlint(columns.At(h - UnderSoil, out _))) return BlockIds.LooseFlint;
        }
        ushort plant = ClimatePlant(x, z, h, top) ?? (grass ? PlantAt(x, z, h) : BlockIds.Air);
        if (plant is not (BlockIds.Air or BlockIds.TallGrass) || !Soil.CanPlant(top)) return plant;
        if (BerryBushAt(x, z, h + 1) is var bush && bush != BlockIds.Air && !RedClayAt(x, z)) return bush; // auf rotem Ton wurzelt keiner
        // Punkt 17: die neueren Wildblumen nehmen nur Plätze, auf denen sonst nichts oder Gras stünde
        if (!grass || RedClayAt(x, z)) return plant;
        return WildFlowerAt(x, z, h) is var flower && flower != BlockIds.Air ? flower : HerbAt(x, z, h) is var herb && herb != BlockIds.Air ? herb : plant;
    }

    // ---------------- Vintage-Treue 2: Feuersteinadern, wilde Feldfrüchte, lose Stöcke ----------------

    private static readonly (ushort First, double Chance, double Plants, int[] Stages, int Salt, double MinT, double MaxT)[] OldWildCrops =
    [
        (BlockIds.Wheat0, 0.036, 13.3, [0, 1, 2, 2, 3], 711, -99, 99),   // Dinkel: Stufen 2, 4, 6, 8, 9 von 9
        (BlockIds.Flax0, 0.09, 13.3, [0, 1, 2, 2, 3], 712, -99, 99),     // Flachs: ebenso
        (BlockIds.Carrot0, 0.04, 5, [1, 2, 2], 713, -99, 99),            // Möhre: Stufen 3–5 von 7
        (BlockIds.Onion0, 0.04, 5, [1, 2, 2], 714, -99, 99),             // Vintage-Treue 6, Teil 4: Zwiebel und Rübe wie die Möhre,
        (BlockIds.Turnip0, 0.04, 5, [1, 2, 2], 715, -99, 99),            // Roggen wie Dinkel (Häufigkeit vorläufig)
        (BlockIds.Rye0, 0.036, 13.3, [0, 1, 2, 2, 3], 716, -99, 99),
        // Vintage-Treue 7, Teil 1 (Wiki): Pastinake 1,5 % der Chunks bei 1–22 °C, Sojabohne 3,4 % bei 20–40 °C, Erdnuss 2 % bei 25–40 °C,
        // Amaranth 7 % bei 17–42 °C (8–24 Pflanzen), Sonnenblume 5 % bei 15–36 °C (1–27); Kohl wächst in Vintage Story nicht wild
        // (Händler), hier selten bei 5–20 °C, damit man an Samen kommt (vorläufig)
        (BlockIds.Parsnip0, 0.015, 5, [1, 2, 2], 717, 1, 22),
        (BlockIds.Soybean0, 0.034, 5, [1, 2, 2], 718, 20, 40),
        (BlockIds.Peanut0, 0.02, 5, [1, 2, 2], 719, 25, 40),
        (BlockIds.Amaranth0, 0.07, 16, [0, 1, 2, 2, 3], 720, 17, 42),
        (BlockIds.Sunflower0, 0.05, 14, [0, 1, 2, 2, 3], 721, 15, 36),
        (BlockIds.Cabbage0, 0.015, 5, [1, 2, 2], 722, 5, 20),
    ];

    /// <summary>
    /// Wilde Feldfrucht nach Vintage Story (blockpatches/crop.json): Art, Chance je Chunk, Pflanzen je Fleck, mögliche Stufen,
    /// Jahresmittel von bis (nur geprüft, wenn der Erzeuger das Klima kennt; ohne Angabe überall). Seit Vintage-Treue 8, Teil 3 auch Regen
    /// und Wald von bis (0–1 wie in Vintage Story); die älteren Arten wachsen wie bisher bei Regen 0,35–0,75 und nicht im dichten Wald.
    /// </summary>
    private static readonly (ushort First, double Chance, double Plants, int[] Stages, int Salt, double MinT, double MaxT,
        double MinRain, double MaxRain, double MinForest, double MaxForest)[] WildCrops = [.. OldWildCrops.Select(c =>
            (c.First, c.Chance, c.Plants, c.Stages, c.Salt, c.MinT, c.MaxT, 0.35, 0.75, 0.0, OldMaxForest)),
        // Vintage-Treue 8, Teil 3 (Spieldaten 1.22, blockpatches/crop.json): Reis 3,6 % bei 22–40 °C, Regen 0,5–1, Wald bis 0,5;
        // Maniok 7 % bei 23–48 °C, Regen 0,28–0,6, Wald 0,1–0,4; Ananas 9 % bei 26–45 °C, Regen 0,7–1, Wald 0,6–1; Fenchel 2 % bei
        // −10–18 °C, Regen 0,3–0,8, Wald bis 0,3; Süßholz 2 % bei 18–36 °C, Regen 0,3–0,6, Wald bis 0,25. Kürbisse wachsen in Vintage
        // Story nicht wild (Kerne aus Gefäßen in Ruinen, die es hier nicht gibt): hier selten reife Kürbisse auf gemäßigten Wiesen (vorläufig)
        (BlockIds.Rice0, 0.036, 13.3, [3, 5, 7, 8, 1, 9], 723, 22, 40, 0.5, 1, 0, 0.5),
        (BlockIds.Cassava0, 0.07, 4, [2, 4, 6, 8], 724, 23, 48, 0.28, 0.6, 0.1, 0.4),
        (BlockIds.Pineapple0, 0.09, 3, [3, 5, 8, 12, 14, 15, 15], 725, 26, 45, 0.7, 1, 0.6, 1),
        (BlockIds.Fennel0, 0.02, 5, [2, 5, 7, 8, 8], 726, -10, 18, 0.3, 0.8, 0, 0.3),
        (BlockIds.Licorice0, 0.02, 5, [2, 5, 7, 8, 8], 727, 18, 36, 0.3, 0.6, 0, 0.25),
        (BlockIds.PumpkinFruit0, 0.015, 3, [3], 728, 5, 25, 0.35, 0.75, 0, OldMaxForest),
        // Getränke: wilde Weinreben am Waldrand in mildem Klima, mal mit, mal ohne Trauben (Häufigkeit vorläufig)
        (BlockIds.GrapeVine, 0.1, 4, [0, 1, 1], 729, 6, 24, 0.3, 0.8, 0.1, OldMaxForest),
        (Content.PantryIds.Beet, 0.035, 5, [2, 4, 5, 5], 730, 4, 18, 0.35, 0.8, 0, OldMaxForest), // Paket Pantry: Zuckerrübe auf gemäßigten Wiesen (vorläufig)
        // Paket Dyeing: Krapp in der Wärme, Waid bis in kühles Land, Wau auf trockenem Boden (Häufigkeit vorläufig)
        (Content.DyeingIds.Madder0, 0.035, 7, [2, 3, 3, 4], 730, 9, 26, 0.25, 0.7, 0, OldMaxForest),
        (Content.DyeingIds.Woad0, 0.045, 9, [1, 2, 3, 4, 4], 731, 0, 19, 0.3, 0.8, 0, OldMaxForest),
        (Content.DyeingIds.Weld0, 0.04, 8, [2, 3, 4, 4], 732, 4, 27, 0.2, 0.62, 0, OldMaxForest),
    ];

    /// <summary>Wald 0–1 wie in Vintage Story aus dem Waldrauschen (−0,5 → 0, 0,5 → 1; Bäume ab 0,15, also ab 0,65; vorläufig).</summary>
    public double Forest01(int x, int z) => System.Math.Clamp(ForestNoise(x, z) + 0.5, 0, 1);

    /// <summary>
    /// Wie sehr hier Wald ist (etwa −0,7 … 0,8; über 0,15 Wald, darunter bis −0,25 Waldrand). Grafik-Plan, Teil 25 (vierter Vergleich mit
    /// Vintage Story: dort liegen Hügel bis zum Horizont unter geschlossenem Kronendach, in Selfcraft war das Land meist offen): größere
    /// Flecken mit ausgefransten Rändern, insgesamt mehr Wald, wo es feucht ist mehr, wo es trocken ist weniger.
    /// </summary>
    private double ForestNoise(int x, int z) => Woodland(x, z) - ClimateOpen(x, z);

    /// <summary>
    /// Grafik-Plan, Teil 29: wie viel Laubstreu hier auf dem Boden liegt, 0 (Wiese) bis 1 (dichter Wald). Folgt dem Waldrauschen, im Wald
    /// fleckig nach einem feinen Rauschen (etwa 12 Blöcke), in der Steppe kaum. Der Server schickt es mit dem Klima der Säulen
    /// (<see cref="World.ColumnClimate"/>), der Block-Shader legt danach Laub über die Grasnarbe.
    /// </summary>
    public double ForestFloor(int x, int z)
    {
        double wood = SmoothStep(LitterFrom, LitterFull, ForestNoise(x, z)), giant = UnderGiant(x, z);
        // kurz vor dem Waldrand schon eine Spur (unter ColumnClimate.LitterMin): Darin geht der Ton der Wiese in den des Waldbodens über
        if (wood <= 0 && giant <= 0) return LitterTrace * SmoothStep(LitterFrom - 0.16, LitterFrom, ForestNoise(x, z));
        double patchy = 0.72 + 0.28 * System.Math.Clamp(_detail.Noise(x / 12.0 - 410, z / 12.0 + 230) * 1.6, -1, 1);
        double litter = wood * patchy;
        giant *= giant + (1 - giant) * wood; // auf der Wiese läuft sie langsam aus, sonst endete der Waldboden um einen einzelnen Baum an einer harten Kante
        litter += (GiantLitter * (0.5 + 0.5 * wood) - litter) * giant; // unter einem Riesen dicker, auf der Wiese um einen einzelnen dünner
        return System.Math.Clamp(litter * (IsSteppe(x, z) ? 0.2 : 1), 0, 1);
    }

    /// <summary>Unter Riesen: Laubstreu, und so viel mehr Farn und freie Stellen (früher Pilze) je Säule (vorläufig von Claude).</summary>
    public const double GiantLitter = 1, GiantFern = 0.22, GiantMushrooms = 0.035;

    /// <summary>In einer Sonnenlücke im Wald (<see cref="SunAt"/>): so viel mehr Farn und so viele Blumen je Säule (vorläufig von Claude).</summary>
    public const double SunFern = 0.12, SunFlowers = 0.1;

    /// <summary>So viel zählt noch nicht als Streu.</summary>
    private const double LitterTrace = 7 / 255.0;

    /// <summary>Teil 29: Laubstreu ab diesem Waldrauschen, voll ab dem zweiten (Bäume ab 0,15; vorläufig von Claude).</summary>
    public const double LitterFrom = -0.12, LitterFull = 0.3;

    /// <summary>Teil 25: Zuschlag für Wald überall und je Feuchte (vorläufig von Claude, nach Waldkarten eingestellt).</summary>
    public const double ForestBias = 0.12, ForestMoisture = 0.15;

    /// <summary>Bisherige Grenze der wilden Feldfrüchte: Waldrauschen bis 0,25.</summary>
    private const double OldMaxForest = 0.75;

    /// <summary>
    /// Wächst hier eine wilde Feldfrucht? Ein Fleck je Chunk mit der Chance der Art, Halbmesser 5, nicht im dichten Wald und nur
    /// bei mittlerer Feuchte (Vintage Story: Regen 0,35–0,75). Die Temperatur prüft er bei den Arten mit Angabe; die wachsen nur, wenn
    /// er das Klima kennt (<see cref="MeanTemperature"/>).
    /// </summary>
    public ushort WildCropAt(int x, int z, int h)
    {
        double rain = (Moisture(x, z, h) + 1) / 2, forest = Forest01(x, z);
        int cx0 = FloorDiv(x, 32), cz0 = FloorDiv(z, 32);
        double? mean = null;
        foreach (var (first, chance, plants, stages, salt, minT, maxT, minRain, maxRain, minForest, maxForest) in WildCrops)
        {
            if (rain < minRain || rain > maxRain || forest < minForest || forest > maxForest) continue;
            for (int cz = cz0 - 1; cz <= cz0 + 1; cz++)
            for (int cx = cx0 - 1; cx <= cx0 + 1; cx++)
            {
                if (Hashing.Unit(Seed + salt, cx, 0, cz) >= chance) continue;
                double px = cx * 32 + Hashing.Unit(Seed + salt, cx, 1, cz) * 32, pz = cz * 32 + Hashing.Unit(Seed + salt, cx, 2, cz) * 32;
                double dx = x + 0.5 - px, dz = z + 0.5 - pz;
                if (dx * dx + dz * dz > 25) continue;
                if (minT > -99 || maxT < 99)
                {
                    if (MeanTemperature is not { } climate) continue; // ohne Klima (Tests, wie vor Vintage-Treue 7) nur die alten Arten
                    mean ??= climate(x, z);
                    if (mean < minT || mean > maxT) continue;
                }
                // im Mittel „plants“ Pflanzen auf rund 78 Säulen
                if (Hashing.Unit(Seed + salt, x, 3, z) >= plants / 78.5) continue;
                int stage = stages[(int)(Hashing.Unit(Seed + salt, x, 4, z) * stages.Length)];
                return (ushort)(first + stage);
            }
        }
        return BlockIds.Air;
    }

    /// <summary>Pflanze auf Grasboden: hohes Gras auf Wiesen (in Steppe und Sumpf mehr). Beerensträucher stehen in eigenen Flecken (<see cref="BerryBushAt"/>).</summary>
    private ushort PlantAt(int x, int z, int h)
    {
        double forest = ForestNoise(x, z);
        double r = Hashing.Unit(Seed, x, 13, z);
        double bush = forest > -0.1 && forest < 0.35 ? 0.006 : 0.0015;
        if (r < bush) return BlockIds.TallGrass; // hier standen bis Fassung 0.3 die alten Beerensträucher; alles andere bleibt, wo es war
        // Vintage Story: lose Stöcke liegen unter Bäumen (blockpatches/other.json), im Wald viele, am Waldrand wenige (Mengen vorläufig)
        double sticks = forest > 0.15 ? 0.045 : forest > -0.2 ? 0.01 : 0;
        if (Hashing.Unit(Seed, x, 17, z) < sticks) return BlockIds.LooseSticks;
        if (WildCropAt(x, z, h) is var crop && crop != BlockIds.Air) return crop;
        if (SinkPlant(x, z, h) is var sunk && sunk != BlockIds.Air) return sunk;
        if (Undergrowth(x, z, h, forest) is var under && under != BlockIds.Air) return under;
        double steep = Steepness(x, z), growth = Growth(x, z);
        if (Thicket(x, z, h, forest, growth + SlopeThicket * steep, steep) is var dense && dense != BlockIds.Air) return dense;
        double meadow = _detail.Noise(x / 40.0 + 100, z / 40.0);
        double grass = MeadowGrassBase + System.Math.Max(0, meadow + 0.15) * MeadowGrassExtra; // Teil 11: dichter (vorher 0,06 + 0,45 × Wiese)
        if (IsSteppe(x, z) || IsSwamp(x, z, h)) grass += 0.3;
        // Dichte Stellen, lichte und kahle wechseln sich ab, am Hang wie in der Ebene (Growth). An jeder Stufenkante eigens Gras zu pflanzen, zog Heckenreihen über den Hang
        grass = System.Math.Min(ThickestGrass, grass * (BareGrass + (LushGrass - BareGrass) * SmoothStep(-0.42, 0.3, growth + SlopeGrowth * steep)) * (1 + 0.35 * steep));
        // Teil 29: auf dem Waldboden liegt Laub, dort wächst wenig hohes Gras (Vintage Story: Waldboden fast ohne Gras)
        grass *= 1 - ForestGrassCut * SmoothStep(LitterFrom, LitterFull, forest);
        return r < bush + grass ? BlockIds.TallGrass : BlockIds.Air;
    }

    /// <summary>So viel vom gewöhnlichen Anteil des hohen Grases steht auf kahlen und auf dichten Stellen, und mehr als dieser Anteil der Säulen nirgends.</summary>
    private const double BareGrass = 0.18, LushGrass = 1.7, ThickestGrass = 0.78;

    /// <summary>
    /// Wie üppig es hier wächst, etwa −1 (kurzer Rasen) bis 1 (Dickicht): Flecken von etwa zehn Blöcken mit ausgefranstem Rand. Danach richten sich hohes Gras, Büsche und Farn
    /// auf offenem Land.
    /// </summary>
    private double Growth(int x, int z) => _detail.Noise(x / 10.0 + 710, z / 10.0 - 330) * 0.95 + _detail.Noise(x / 4.0 - 140, z / 4.0 + 260) * 0.45;

    /// <summary>Um so viel üppiger wächst es am steilen Hang: dort weidet und geht niemand, und Gebüsch deckt die Stufen.</summary>
    private const double SlopeGrowth = 0.85, SlopeThicket = 0.5;

    /// <summary>0 in der Ebene bis 1 am Hang mit einer Stufe je Block.</summary>
    private double Steepness(int x, int z) =>
        SmoothStep(1, 4, System.Math.Abs(SurfaceHeight(x + 2, z) - SurfaceHeight(x - 2, z)) + System.Math.Abs(SurfaceHeight(x, z + 2) - SurfaceHeight(x, z - 2)));

    /// <summary>Büsche und Farn im Dickicht auf offenem Land und Büsche auf Felskanten; was im Wald und auf der Wiese sonst wächst, sagt <see cref="Undergrowth"/>.</summary>
    private ushort Thicket(int x, int z, int h, double forest, double growth, double steep)
    {
        double u = Hashing.Unit(Seed, x, 61, z);
        if (u >= ThicketShrub + ThicketFern || IsSteppe(x, z)) return BlockIds.Air;
        double rain = Rain(x, z, h), wet = System.Math.Clamp((rain / 255 - 0.3) / 0.4, 0, 1), temp = MeanTemperature?.Invoke(x, z) ?? 12;
        double thicket = wet <= 0 ? 0 : SmoothStep(0.16, 0.5, growth) * (1 - SmoothStep(-0.2, 0.15, forest)) * (temp < 0 ? 0.4 : 1);
        double shrub = thicket * ThicketShrub * (0.4 + 0.6 * wet) * (1 + 0.3 * steep), fern = thicket * ThicketFern * wet;
        if (u < shrub) return BlockIds.Shrub;
        if (u < shrub + fern) return FernAt(x, z, temp, rain);
        return u < RimShrub && h > Sea + 6 && DropAt(x, z, h) >= BareDrop ? BlockIds.Shrub : BlockIds.Air;
    }

    /// <summary>Anteil der Büsche und (bei Regen) der Farne in einem Dickicht auf offenem Land, und der Büsche an einer Felskante.</summary>
    private const double ThicketShrub = 0.26, ThicketFern = 0.2, RimShrub = 0.3;

    /// <summary>Teil 29: so viel weniger hohes Gras im dichten Wald (vorläufig von Claude).</summary>
    public const double ForestGrassCut = 0.8;

    /// <summary>Grafik-Plan, Teil 11: Grundanteil und Zuwachs des hohen Grases auf Wiesen; Teil 23 dichter (vorher 0,16 und 0,5). Vorläufig von Claude.</summary>
    public const double MeadowGrassBase = 0.3, MeadowGrassExtra = 0.55;

    /// <summary>
    /// Grafik-Plan, Teil 11: Unterwuchs nach Wald, Regen und Temperatur. Im Wald und am Waldrand Farne (mehr bei Regen) und Gebüsch,
    /// auf Wiesen Blumen in Flecken von einer Art (jede vierte würfelt für sich), vereinzelt auch außerhalb. Steppe ohne Farn und Gebüsch,
    /// Kälte mit wenig Blumen und Farnen. Mengen vorläufig von Claude.
    /// </summary>
    public ushort Undergrowth(int x, int z, int h, double forestNoise)
    {
        double wood = forestNoise > 0.15 ? 1 : forestNoise > -0.2 ? (forestNoise + 0.2) / 0.35 : 0; // 0 Wiese .. 1 Wald
        double rain = Rain(x, z, h);
        double wet = System.Math.Clamp((rain / 255 - 0.3) / 0.4, 0, 1);
        double temp = MeanTemperature?.Invoke(x, z) ?? 12;
        double tropic = Tropic(temp, rain);
        double giant = wood > 0 ? wood * UnderGiant(x, z) : 0, sun = wood > 0 ? wood * SunAt(x, z) : 0;
        bool steppe = IsSteppe(x, z), cold = temp < 0;
        if (!steppe)
        {
            double u = Hashing.Unit(Seed, x, 31, z);
            double shrub = (0.006 + 0.045 * wood) * (cold ? 0.5 : 1);
            double fern = (wood * (0.04 + 0.16 * wet) + giant * GiantFern + sun * SunFern) * (cold ? 0.25 : 1);
            if (u < shrub) return BlockIds.Shrub;
            if (u < shrub + fern) return FernAt(x, z, temp, rain);
            // Grafik-Plan, Teil 29: Hier standen einmal Pilze. Sie kommen jetzt aus ihrem Myzel (TerrainGenerator.Mushrooms.cs); der Platz bleibt frei für Gras, sonst wüchse etwas anderes nach
            double shroom = (wood * ForestMushrooms + giant * GiantMushrooms) * (0.5 + wet) * (cold ? 0.3 : 1);
            if (u < shrub + fern + shroom)
                return BlockIds.Air;
            // Hirschzungenfarn: warm und sehr feucht auch ohne Wald (Vintage Story: forest ab 0)
            if (temp is >= 15 and <= 40 && rain >= WetFern * 255 && Hashing.Unit(Seed, x, 47, z) < OpenHartsTongue) return Content.JoineryIds.HartsTongue;
            // Grafik-Plan, Teil 31: in warmen, feuchten Gegenden Großblatt und Bromelien (im Wald mehr)
            if (tropic > 0)
            {
                double v = Hashing.Unit(Seed, x, 43, z);
                double big = tropic * (TropicBigLeaf + TropicBigLeafWood * wood), brom = tropic * (TropicBromeliad + TropicBromeliadWood * wood);
                if (v < big) return BlockIds.BigLeaf;
                if (v < big + brom) return BlockIds.Bromeliad;
            }
        }
        // Grafik-Plan, Teil 27 (Vergleich mit Vintage Story: dort ziehen sich Blumen in großen Feldern einer Farbe durchs Gras, hier
        // standen sie verstreut in kleinen Grüppchen): Blumenfelder nach einem groben Rauschen (etwa 40 Blöcke) mit ausgefranstem Rand,
        // im Kern bis 45 % der Säulen; dazwischen vereinzelt. Je Feld eine Art (Zellen von 44 Blöcken mit verbogenen Grenzen), jede
        // achte Blume eine andere.
        double drift = _detail.Noise(x / 40.0 + 300, z / 40.0 - 50) + 0.35 * _detail.Noise(x / 9.0 - 70, z / 9.0 + 130);
        double flowers = System.Math.Max(drift > FlowerDrift ? 0.05 + System.Math.Min(1, (drift - FlowerDrift) * 3.5) * 0.4 : 0.004, wood < 1 ? ClearingFlowers * ClearingAt(x, z) : 0)
            * (1 - 0.75 * wood);
        flowers = System.Math.Max(flowers, sun * SunFlowers) * (steppe ? 0.4 : 1) * (cold ? 0.2 : 1) * (1 - 0.75 * tropic); // Teil 31: im Regenwald kaum Wiesenblumen
        if (Hashing.Unit(Seed, x, 37, z) >= flowers) return BlockIds.Air;
        int wx = x + (int)(18 * _detail.Noise(x / 30.0 + 51, z / 30.0 - 17)), wz = z + (int)(18 * _detail.Noise(x / 30.0 - 91, z / 30.0 + 33));
        double pick = Hashing.Unit(Seed, x, 38, z) < 0.12 ? Hashing.Unit(Seed, x, 39, z) : Hashing.Unit(Seed + 911, FloorDiv(wx, 44), 0, FloorDiv(wz, 44));
        for (int k = 0; k < BlockIds.FlowerKinds; k++)
        {
            if (pick < FlowerShares[k]) return (ushort)(BlockIds.Flower0 + k);
            pick -= FlowerShares[k];
        }
        return (ushort)(BlockIds.Flower0 + BlockIds.FlowerKinds - 1);
    }

    /// <summary>Ab so viel Regen (0–1) wachsen die Farne feuchter Wälder (Vintage Story: minRain 0,75).</summary>
    public const double WetFern = 0.75;

    /// <summary>Anteil der Säulen mit Hirschzungenfarn auf warmem, sehr feuchtem Land außerhalb des Walds (vorläufig von Claude).</summary>
    public const double OpenHartsTongue = 0.02;

    /// <summary>
    /// Welcher Farn hier wächst (Vintage Story, blockpatches/fern.json): sonst Adlerfarn, in sehr feuchten Wäldern je nach Jahresmittel auch
    /// Zimtfarn (−3 bis 15 °C), Hirschfarn (2 bis 20 °C) oder Hirschzungenfarn (15 bis 40 °C). Jede Art in eigenen Flecken von 20 Blöcken.
    /// </summary>
    private ushort FernAt(int x, int z, double temp, double rain255)
    {
        if (rain255 < WetFern * 255) return BlockIds.Fern;
        Span<ushort> fit = stackalloc ushort[4];
        int n = 0;
        if (Forest01(x, z) >= 0.5)
        {
            if (temp is >= -3 and <= 15) fit[n++] = Content.JoineryIds.CinnamonFern;
            if (temp is >= 2 and <= 20) fit[n++] = Content.JoineryIds.DeerFern;
        }
        if (temp is >= 15 and <= 40) fit[n++] = Content.JoineryIds.HartsTongue;
        if (temp <= 10) fit[n++] = BlockIds.Fern;
        if (n == 0) return BlockIds.Fern;
        int wx = x + (int)(7 * _detail.Noise(x / 14.0 + 17, z / 14.0 - 5)), wz = z + (int)(7 * _detail.Noise(x / 14.0 - 23, z / 14.0 + 41));
        return fit[(int)(Hashing.Unit(Seed + 2551, FloorDiv(wx, 20), 0, FloorDiv(wz, 20)) * n)];
    }

    /// <summary>
    /// Grafik-Plan, Teil 31: wie tropisch es hier ist, 0 bis 1: warm (Jahresmittel 20 bis 26 °C ansteigend) und feucht (Regen 140 bis 190
    /// ansteigend; Kapok und Purpurherz wachsen ab 27 °C und 185). Dort wachsen Großblatt, Bromelien und Lianen.
    /// </summary>
    public static double Tropic(double meanTemperature, double rain255) =>
        SmoothStep(20, 26, meanTemperature) * System.Math.Clamp((rain255 - 140) / 50, 0, 1);

    /// <summary>Teil 31: Tropen an einer Stelle (ohne Klima keine).</summary>
    public double Tropic(int x, int z, int h) => MeanTemperature is null ? 0 : Tropic(MeanTemperature(x, z), Rain(x, z, h));

    /// <summary>Teil 31: Großblatt und Bromelien je Säule, außerhalb und zusätzlich im dichten Wald; Lianen je Laubblock an der Kronenunterseite (vorläufig von Claude).</summary>
    public const double TropicBigLeaf = 0.02, TropicBigLeafWood = 0.09, TropicBromeliad = 0.012, TropicBromeliadWood = 0.03, TropicVines = 0.3;

    /// <summary>Teil 29: Säulen im dichten Wald bei mittlerem Regen, die früher einen Pilz trugen und jetzt frei bleiben.</summary>
    public const double ForestMushrooms = 0.012;

    /// <summary>Anteil der Säulen mit einer Blume auf einer Lichtung (vorläufig von Claude).</summary>
    public const double ClearingFlowers = 0.16;

    /// <summary>Teil 27: ab diesem Wert des Blumenrauschens ein Blumenfeld; Anteile der Arten Mohn, Kornblume, Margerite, Hahnenfuß, Lavendel,
    /// Schafgarbe (Lavendel und Schafgarbe wie in Vintage Story häufig, der grelle Mohn seltener; vorläufig von Claude).</summary>
    public const double FlowerDrift = 0.12;
    private static readonly double[] FlowerShares = [0.1, 0.12, 0.18, 0.14, 0.28, 0.18];

    /// <summary>
    /// Grafik-Plan, Teil 31: In den Tropen hängen unter der Krone Lianen: unter einem Teil der Laubblöcke ohne Laub darunter 1 bis 5 Blöcke
    /// lang, nur durch Luft (sie enden am ersten Block, den dieser Chunk kennt).
    /// </summary>
    private void HangVines(Chunk chunk, int x0, int y0, int z0, int tx, int baseY, int tz, int h, List<(int Dx, int Dy, int Dz, ushort Id)> shape)
    {
        double tropic = Tropic(tx, tz, h);
        if (tropic < 0.05) return;
        var taken = new HashSet<(int, int, int)>(shape.Select(b => (b.Dx, b.Dy, b.Dz)));
        foreach (var (ox, oy, oz, id) in shape)
        {
            if (!Trees.IsLeaves(id) || taken.Contains((ox, oy - 1, oz))) continue;
            int wx = tx + ox, wy = baseY + oy, wz = tz + oz;
            if (Hashing.Unit(Seed, wx, wy + 700, wz) >= TropicVines * tropic) continue;
            int len = 1 + (int)(Hashing.Unit(Seed, wx, wy + 701, wz) * 5);
            if (GroundAt(wx, wz) is { Flooded: true } wet) len = System.Math.Min(len, wy - 1 - wet.Water); // nicht ins Wasser: an der Stufe eines Bachs hielte sie es auf
            for (int k = 1; k <= len; k++)
            {
                int ly = wy - k - y0, lx = wx - x0, lz = wz - z0;
                if ((uint)lx >= S || (uint)lz >= S) break;
                if ((uint)ly < S && chunk.Get(lx, ly, lz) != BlockIds.Air) break;
                TrySet(chunk, x0, y0, z0, wx, wy - k, wz, BlockIds.Vine, onlyAir: true);
            }
        }
    }

    private void PlaceTrees(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (ground.Highest + Trees.MaxHeight < y0 || ground.Lowest >= y0 + S) return;
        for (int dz = -TreeMargin; dz < S + TreeMargin; dz++)
        for (int dx = -TreeMargin; dx < S + TreeMargin; dx++)
        {
            int tx = x0 + dx, tz = z0 + dz;
            int h = ground.Height(dx, dz);
            if (!ground.HasTree(dx, dz) || h - Trees.MaxBelow >= y0 + S || h + Trees.MaxHeight < y0) continue;

            var plan = TreePlanAt(tx, tz, h);
            int trunk = Trees.TrunkHeight(plan), width = Trees.TrunkWidth(plan);
            int baseY = h + 1, topY = h + trunk;
            if (topY + Trees.MaxAboveTop < y0) continue;

            // erst die Krone (nur in Luft), dann der Stamm
            var shape = GrownTree(tx, tz, h, plan);
            foreach (var (ox, oy, oz, id) in shape)
            {
                if ((uint)(dx + ox) >= S || (uint)(dz + oz) >= S) continue; // ein anderer Chunk setzt es
                // Äste und Wurzeln gehen nicht durch das Holz eines Nachbarn, sein Stamm bliebe sonst darüber in der Luft hängen
                bool limb = Trees.IsLog(id) && ((uint)ox >= width || (uint)oz >= width);
                if (limb && (uint)(baseY + oy - y0) < S && Trees.IsLog(chunk.Get(dx + ox, baseY + oy - y0, dz + oz))) continue;
                TrySet(chunk, x0, y0, z0, tx + ox, baseY + oy, tz + oz, WildStuffs.GrownLog(Seed, tx + ox, baseY + oy, tz + oz, id), onlyAir: !Trees.IsLog(id));
            }
            HangVines(chunk, x0, y0, z0, tx, baseY, tz, h, shape);
            HangHive(chunk, x0, y0, z0, tx, tz, h, plan);
        }
    }

    private readonly RecentCells<(int, int), List<(int Dx, int Dy, int Dz, ushort Id)>> _grown = new();

    /// <summary>
    /// Der Baum an dieser Stelle, wie er auf seinem Boden steht: Wurzeln liegen auf den Nachbarsäulen, Äste enden vor dem Hang. Einmal gerechnet
    /// für alle Chunks, in die er ragt; der Boden kommt deshalb aus dem Land und nicht aus dem Ausschnitt eines Chunks.
    /// </summary>
    private List<(int Dx, int Dy, int Dz, ushort Id)> GrownTree(int tx, int tz, int h, TreePlan plan)
    {
        if (_grown.TryGet((tx, tz), out var tree)) return tree;
        return _grown.Keep((tx, tz), Trees.Shape(plan, (ox, oy, oz) => Hashing.Unit(Seed, tx + ox, h + 1 + oy, tz + oz), (ox, oz) =>
        {
            // Fürs Fernland reicht der Boden ohne die Stufen in Gruben, sie zu suchen kostete mehr als der Baum
            var g = Distant ? GroundAt(tx + ox, tz + oz) : FinishedGroundAt(tx + ox, tz + oz);
            return g.Flooded || IsCaveMouth(tx + ox, tz + oz) ? Trees.NoGround : g.Height - h;
        }));
    }

    /// <summary>Getränke, Teil 5: so viele der passenden Bäume tragen einen wilden Bienenstock (vorläufig von Claude).</summary>
    public const double HiveShare = 0.015;

    /// <summary>
    /// Wo an diesem Baum ein wilder Stock hängt, oder null. Vintage Story (Wiki „Beekeeping“): warme, feuchte Wälder (Jahresmittel 5 bis
    /// 35 °C, Regen 0,35 bis 0,95, Wald ab 0,25); hier ein Anteil der Bäume außer Bambus, am Stamm unter der Krone.
    /// </summary>
    public (BlockPos Pos, int Facing)? HiveAt(int tx, int tz, int h, int trunk, TreeKind kind, int width = 1)
    {
        if (kind is TreeKind.GreenBamboo or TreeKind.BrownBamboo || Hashing.Unit(Seed + 871, tx, 0, tz) >= HiveShare) return null;
        double temperature = MeanTemperature?.Invoke(tx, tz) ?? 15, rain = Rain(tx, tz, h) / 255;
        if (temperature is < 5 or > 35 || rain is < 0.35 or > 0.95 || ForestNoise(tx, tz) < 0.15) return null;
        int facing = (int)(Hashing.Unit(Seed + 872, tx, 1, tz) * 4) & 3;
        var (dx, dz) = Facings.Dir(facing);
        return (new BlockPos(tx - (dx < 0 ? dx * width : dx), h + 1 + System.Math.Clamp(trunk - 3, 1, 4), tz - (dz < 0 ? dz * width : dz)), facing);
    }

    private void HangHive(Chunk chunk, int x0, int y0, int z0, int tx, int tz, int h, TreePlan plan)
    {
        // nur so hoch, wie der Stamm senkrecht steht
        int trunk = System.Math.Min(Trees.TrunkHeight(plan), Trees.StraightTrunk(plan) + 2);
        if (HiveAt(tx, tz, h, trunk, plan.Kind, Trees.TrunkWidth(plan)) is not var (p, facing)) return;
        int lx = p.X - x0, ly = p.Y - y0, lz = p.Z - z0;
        if ((uint)lx >= S || (uint)ly >= S || (uint)lz >= S) return;
        ushort here = chunk.Get(lx, ly, lz);
        if (here == BlockIds.Air || Trees.IsLeaves(here)) chunk.Set(lx, ly, lz, (ushort)(BlockIds.WildHive + facing));
    }
}
