using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Leben am Grund der Gewässer (<see cref="Waterlife"/>): Laichkraut und Armleuchteralgen in Seen, flutende Pflanzen und Moos in Flüssen, Seegras,
/// Tangwälder und Korallengärten im Meer (Riffe und Klippen: <c>TerrainGenerator.SeaRocks.cs</c>), dazwischen Muscheln, Schnecken, Seesterne und versunkenes Holz. Was in einer Säule steht, folgt allein aus
/// Startzahl, Lage und ihrem Boden (<see cref="GrowthAt"/>), darum passt es an jeder Chunk-Grenze. Es wächst in Flecken und Wiesen und nie im
/// obersten Wasserblock, außer wo das Wasser nur einen Block tief ist: Dort liegt im Winter Eis. Alle Zahlen vorläufig (Claude).
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Wächst etwas am Grund der Gewässer? Aus nur für Vergleiche (Tempo der Erzeugung).</summary>
    public bool WaterBeds { get; init; } = true;

    /// <summary>Bewuchs auf dem Grund: <paramref name="Tall"/> Blöcke von <paramref name="Id"/>. Leer: nur Wasser.</summary>
    private readonly record struct BedGrowth(ushort Id, int Tall = 1)
    {
        /// <summary>Was <paramref name="up"/> Blöcke über dem Boden steht (1 = gleich darauf); 0 = Wasser.</summary>
        public ushort At(int up) => up >= 1 && up <= Tall ? Id : (ushort)0;
    }

    /// <summary>Kälter im Jahresmittel wächst im Wasser fast nichts mehr, ab dem zweiten Wert alles.</summary>
    private const double BedLifeFrom = -14, BedLifeFull = -4;

    /// <summary>Unter dem ersten Jahresmittel ist das Meer kühl (Tang), über dem zweiten warm (Korallen); dazwischen mischt es sich in Flecken.</summary>
    public const double CoolSeaBelow = 17, WarmSeaAbove = 21;

    /// <summary>
    /// Was in dieser Säule am Grund wächst. <paramref name="still"/> ist das Wasser, das sonst dort steht (<see cref="StandingWater"/>),
    /// <paramref name="top"/> der oberste Block des Bodens.
    /// </summary>
    private BedGrowth GrowthAt(int x, int z, in Ground g, ushort still, ushort top)
    {
        int depth = g.Water - g.Height;
        if (!WaterBeds || depth < 1) return default;
        double mean = MeanTemperature is null ? 12 : Zone(x, z).Mean, vigor = SmoothStep(BedLifeFrom, BedLifeFull, mean);
        if (vigor <= 0) return default;
        bool sandy = top is BlockIds.Sand or BlockIds.StonySand;
        if (Streams.Is(still)) return RiverGrowth(x, z, depth, vigor, sandy, still);
        if (g.Water > Sea || Swampiness(x, z) >= 0.5 && depth <= 4) return LakeGrowth(x, z, g, vigor, top);
        return IsWarmSea(x, z) ? WarmSeaGrowth(x, z, depth, sandy) : CoolSeaGrowth(x, z, depth, vigor, sandy);
    }

    /// <summary>Zufallszahl der Säule, 0 bis 1.</summary>
    private double BedRoll(int x, int z, int salt) => Hashing.Unit(Seed + 9500 + salt, x, 0, z);

    /// <summary>
    /// Wie dicht es in einem Bestand steht: 0 außerhalb, zum Rand hin locker, innen <paramref name="full"/>. <paramref name="share"/> ist der Teil des
    /// Grunds, den solche Bestände bedecken.
    /// </summary>
    private static double Stand(double patch, double share, double full) => patch >= share ? 0 : full * System.Math.Min(1, (share - patch) * 5);

    /// <summary>Große Flächen von etwa 25 bis 60 Blöcken, 0 bis 1 wie <see cref="Patch"/>: Tangwälder, Riffe, Sandflächen im Meer.</summary>
    private double Expanse(int x, int z, double slice) =>
        SmoothStep(-0.5, 0.5, Slanted(_forest, x, z, 46, slice) * 0.75 + Slanted(_detail, x, z, 12, slice + 1.4) * 0.3);

    /// <summary>Etwas Höhe weniger, damit nicht alles gleich hoch steht.</summary>
    private int Shorter(int x, int z, int most) => (int)(BedRoll(x, z, 2) * (most + 1));

    private static BedGrowth Tall(ushort id, int tall) => new(id, System.Math.Max(1, tall));

    // ---------------- See und Teich ----------------

    /// <summary>Am See: Teil des Grunds mit Beständen und wie dicht sie innen stehen; in kleinen Teichen ist es mehr.</summary>
    public const double LakeStands = 0.62, PondStands = 0.74, LakeDense = 0.9;

    /// <summary>Außerhalb der Bestände steht noch auf so vielen Säulen ein einzelnes niedriges Kraut.</summary>
    private const double LakeLoners = 0.06;

    /// <summary>
    /// Der Seegrund ist gestuft: am Ufer ein Rasen aus Strandling und Wasserpest, darunter die hohen Wiesen aus Laichkraut und Hornblatt, unter ihnen
    /// Armleuchteralgen und in der Tiefe nur noch Algen auf Steinen. Die Grenzen der Stufen schwanken mit den Beständen.
    /// </summary>
    private BedGrowth LakeGrowth(int x, int z, in Ground g, double vigor, ushort top)
    {
        int depth = g.Water - g.Height;
        bool pond = depth <= 4 && LakeAt(x, z) is { Radius: < 14 };
        double r = BedRoll(x, z, 0), stand = depth > 15 ? 0 : Stand(Patch(x, z, 311.7), pond ? PondStands : LakeStands, LakeDense) * vigor;
        if (r >= stand)
        {
            double rest = BedRoll(x, z, 1);
            bool stony = top is BlockIds.Stone or BlockIds.Gravel || BlockRegistry.IsRock(top);
            return rest < 0.008 ? new(BlockIds.RiverMussels) : rest < 0.013 ? new(BlockIds.WaterSnails) : rest < 0.018 && depth > 1 ? new(BlockIds.SunkenBranch)
                : stony && rest < 0.34 * vigor && Patch(x, z, 355.2) < 0.6 ? new(BlockIds.AlgaeTurf)
                : rest < 0.018 + LakeLoners * vigor && depth <= 11 ? new(depth <= 3 ? BlockIds.Waterweed : BlockIds.Stonewort) : default; // einzelne auch im kleinsten Teich
        }
        double kind = Patch(x, z, 317.3) + (BedRoll(x, z, 3) - 0.5) * 0.18; // ganze Bestände einer Art, am Rand gemischt
        double step = depth + (kind - 0.5) * 2.4;
        // Tausendblatt in eigenen Beständen bis acht Blöcke tief (Vintage Story: watermilfoil und parrotfeather, −10 bis 40 °C), das brasilianische nur bei genug Regen
        if (depth is >= 2 and <= 8 && Patch(x, z, 383.1) + (BedRoll(x, z, 16) - 0.5) * 0.06 is < 0.34 and var leaf && (MeanTemperature is null || Zone(x, z).Mean is >= -10 and <= 40))
            return leaf < 0.14 && depth is >= 3 and <= 7 && Rain(x, z, g.Height) >= 0.3 * 255 ? Tall(BlockIds.ParrotFeather, System.Math.Min(3, depth - 1))
                : Tall(leaf < 0.24 ? BlockIds.SpikedMilfoil : BlockIds.NorthernMilfoil, depth - 1 - Shorter(x, z, 1));
        if (depth == 1 || step <= 2.6)
            return kind < 0.44 ? new(BlockIds.Shoreweed) : kind < 0.66 ? new(BlockIds.Waterweed) : kind < 0.8 && depth >= 3 ? Tall(BlockIds.Hornwort, depth - 1) : new(pond && kind < 0.9 ? BlockIds.Waterweed : BlockIds.Stonewort);
        if (step <= 7.6)
            return kind < 0.4 ? Tall(BlockIds.TallPondweed, depth - 1 - Shorter(x, z, 1))
                : kind < 0.62 ? Tall(BlockIds.Hornwort, 1 + Shorter(x, z, System.Math.Min(2, depth - 2)))
                : kind < 0.78 ? new(BlockIds.Waterweed) : new(BlockIds.Stonewort);
        return kind < 0.24 && depth <= 11 ? Tall(BlockIds.Hornwort, 2 + Shorter(x, z, 2)) : new(depth > 12 && kind > 0.55 ? BlockIds.AlgaeTurf : BlockIds.Stonewort);
    }

    // ---------------- Fluss und Bach ----------------

    private BedGrowth RiverGrowth(int x, int z, int depth, double vigor, bool sandy, ushort still)
    {
        BedGrowth Of(ushort kind) => new(Waterlife.In(kind, still) ?? 0);
        double r = BedRoll(x, z, 0), patch = Patch(x, z, 312.9), kind = Patch(x, z, 318.1);
        // Im Bach: Moos auf den Steinen, auch einzeln, dazwischen Hahnenfuß und Flussgras; etwa die Hälfte der Steine bleibt blank
        if (Streams.IsFast(still))
            return r < Stand(patch, 0.72, 0.72) * vigor ? Of(kind < 0.52 ? BlockIds.WaterMoss : kind < 0.74 ? BlockIds.RiverGrass : BlockIds.Crowfoot)
                : BedRoll(x, z, 1) < 0.07 * vigor ? Of(BlockIds.WaterMoss) : default;
        // Bänke bleiben eher kahl: Dort wandert der Sand
        if (r < Stand(patch, sandy ? 0.5 : 0.68, 0.84) * vigor)
            return depth <= 2 ? Of(!sandy && kind < 0.4 ? BlockIds.WaterMoss : kind < 0.75 ? BlockIds.Crowfoot : BlockIds.RiverGrass)
                : Of(kind < 0.62 || sandy ? BlockIds.RiverGrass : kind < 0.8 ? BlockIds.Crowfoot : BlockIds.WaterMoss);
        return BedRoll(x, z, 1) < (sandy ? 0.02 : 0.006) ? Of(BlockIds.RiverMussels) : default;
    }

    // ---------------- Meer ----------------

    /// <summary>
    /// Sand am Meeresgrund, sonst Kies: Flächen von etwa 25 bis 60 Blöcken, im Flachen häufiger als in der Tiefe. In warmem Meer liegt fast überall Sand.
    /// </summary>
    private bool SeaSandAt(int x, int z, int h) =>
        Expanse(x, z, 341.3) < 0.62 - System.Math.Min(0.3, (Sea - h) * 0.012) + (MeanTemperature is null ? 0 : SmoothStep(CoolSeaBelow, WarmSeaAbove, Zone(x, z).Mean) * 0.35);

    /// <summary>Oberster Block des Meeresgrunds: Sand oder Kies in großen Flächen, im Sand steinige Flecken.</summary>
    private ushort SeaBedAt(int x, int z, int h) =>
        !SeaSandAt(x, z, h) ? BlockIds.Gravel : Patch(x, z, 343.7) < 0.16 ? BlockIds.StonySand : BlockIds.Sand;

    /// <summary>In den Wiesen und zwischen den Wäldern bleiben Lichtungen offen: heller Grund, auf dem viel mehr liegt und kriecht als sonst.</summary>
    private const double SeaClearings = 0.2, ClearingThings = 5;

    /// <summary>Tiefer reicht das Licht nicht mehr für Tang und Gras: Dort leben nur noch Tiere, die sich vom Wasser ernähren lassen.</summary>
    private const int LitDepth = 18;

    private const int KelpDeepest = 17, KelpTallest = 16;

    /// <summary>
    /// Kühles und gemäßigtes Meer: im Flachen Blasentang und Riementang, auf Sand Seegras, auf Kies Zuckertang und Rotalgen, dazwischen Tangwälder. Unter
    /// deren Blätterdach wächst ein eigener niedriger Unterwuchs.
    /// </summary>
    private BedGrowth CoolSeaGrowth(int x, int z, int depth, double vigor, bool sandy)
    {
        double r = BedRoll(x, z, 0), other = BedRoll(x, z, 1);
        double forest = depth is >= 5 and <= KelpDeepest ? Expanse(x, z, 321.7) : 1;
        if (r < Stand(forest, 0.45, 0.42) * vigor) // innen etwa zwei von fünf Säulen, dazwischen bleibt Licht
            return Tall(BlockIds.Kelp, System.Math.Min(depth - 1, KelpTallest) - (other < 0.5 ? 0 : Shorter(x, z, System.Math.Min(4, depth - 3))));
        if (forest < 0.42 && BedRoll(x, z, 13) < 0.62 * vigor)
        {
            double low = Patch(x, z, 349.1) * 0.85 + other * 0.15;
            return new(low < 0.36 ? BlockIds.RedAlgae : low < 0.62 ? BlockIds.SugarKelp : low < 0.76 ? BlockIds.SoftCoral : BlockIds.AlgaeTurf);
        }
        if (depth >= 2 && Patch(x, z, 329.3) < SeaClearings) return SeaFloor(other / ClearingThings, depth);
        if (depth > LitDepth) return DeepGrowth(x, z, depth, sandy, r, other);
        double patch = Patch(x, z, 313.5);
        if (depth is >= 2 and <= 6 && !sandy && r < Stand(Patch(x, z, 351.3), 0.4, 0.6) * vigor) return Tall(BlockIds.ThongWeed, depth - 1 - Shorter(x, z, 1));
        // Vintage Story: Knorpeltang 1 bis 6, Meersaite 1 bis 10 Blöcke tief, beide in kühlem Meer
        if (depth <= 6 && !sandy && r < Stand(Patch(x, z, 385.3), 0.34, 0.7) * vigor) return new(BlockIds.IrishMoss);
        if (depth is >= 2 and <= 10 && r < Stand(Patch(x, z, 387.9), 0.27, 0.62) * vigor) return new(BlockIds.SeaLace);
        if (depth <= 4 && !sandy | depth <= 2 && r < Stand(patch, 0.55, 0.8) * vigor) return new(BlockIds.Bladderwrack);
        if (sandy && depth is >= 2 and <= 12 && r < Stand(Expanse(x, z, 325.1), 0.66, 0.88) * vigor) return new(BlockIds.Eelgrass);
        if (depth >= 3 && r < Stand(patch, sandy ? 0.34 : 0.62, sandy ? 0.6 : 0.74) * vigor)
        {
            double kind = Patch(x, z, 319.4) + (other - 0.5) * 0.12;
            return new(kind < 0.42 ? BlockIds.SugarKelp : sandy || kind < 0.62 ? BlockIds.RedAlgae : kind < 0.72 ? BlockIds.MusselBed : depth <= 6 && other < 0.4 ? BlockIds.Bladderwrack : BlockIds.AlgaeTurf);
        }
        return SeaFloor(other, depth);
    }

    /// <summary>
    /// Warmes Meer: rings um die Riffe (<see cref="ReefAt"/>) einzelne Korallenköpfe, im Flachen Korallengärten gleich auf dem Grund, dazwischen Sand mit
    /// Seegras und auf Kies ein kurzer Algenrasen.
    /// </summary>
    private BedGrowth WarmSeaGrowth(int x, int z, int depth, bool sandy)
    {
        double r = BedRoll(x, z, 0), other = BedRoll(x, z, 1);
        double reef = depth is >= 2 and <= ReefDeepest ? Expanse(x, z, ReefSlice) : 1;
        if (reef < ReefShare && (depth <= RockShallowest ? r < Stand(reef, ReefShare, 0.8) : r < 0.3)) return ReefDweller(x, z, other);
        if (reef < ReefShare * 1.3 && r < 0.13) return other < 0.1 ? new(BlockIds.GiantClam) : other < 0.5 ? new(BlockIds.WallCoral) : ReefDweller(x, z, other);
        if (depth > LitDepth) return DeepGrowth(x, z, depth, sandy, r, other);
        if (sandy && depth is >= 2 and <= 14 && r < Stand(Expanse(x, z, 325.1), 0.62, 0.86)) return new(BlockIds.Eelgrass);
        if (r < Stand(Patch(x, z, 313.5), sandy ? 0.32 : 0.62, 0.68)) return new(other < 0.72 || depth < 2 ? BlockIds.AlgaeTurf : other < 0.86 ? BlockIds.RedAlgae : BlockIds.SoftCoral);
        return SeaFloor(other, depth);
    }

    /// <summary>Teil des warmen Meeresgrunds bis <see cref="ReefDeepest"/> Blöcke Tiefe, der Riff ist.</summary>
    public const double ReefShare = 0.42;

    /// <summary>
    /// Unterhalb des Lichts: auf Sand Felder aus Seefedern, auf Kies kleine Haine aus Kaltwasserkorallen, Glasschwämmen und Weichkorallen, dazwischen viel
    /// leerer Grund.
    /// </summary>
    private BedGrowth DeepGrowth(int x, int z, int depth, bool sandy, double r, double other)
    {
        if (r < Stand(Patch(x, z, sandy ? 357.7 : 359.3), sandy ? 0.42 : 0.46, sandy ? 0.42 : 0.62))
            return new(sandy ? BlockIds.SeaPen : other < 0.36 ? BlockIds.ColdCoral : other < 0.6 ? BlockIds.GlassSponge : other < 0.84 ? BlockIds.SoftCoral : BlockIds.Sponge);
        return SeaFloor(other, depth);
    }

    /// <summary>
    /// Was auf dem Riff steht: meist Korallen, dazu Schwämme, Anemonenfelder, Tischkorallen und seltener eine Riesenmuschel. Korallen stehen in Kolonien: in
    /// Feldern von vier Blöcken herrschen Wuchs und Farbe vor.
    /// </summary>
    private BedGrowth ReefDweller(int x, int z, double other)
    {
        double roll = BedRoll(x, z, 17);
        if (Patch(x, z, 361.9) < 0.1 && other < 0.75) // ganze Felder, je eine Farbe herrscht vor
            return new(PickOf(ReefAnemones, roll < 0.2 ? roll * 5 : BedRoll(FloorDiv(x, 11), FloorDiv(z, 11), 18)));
        if (other < 0.02) return new(BlockIds.TubeSponge);
        if (other < 0.08) return new(PickOf(ReefSponges, roll));
        if (other < 0.1) return new(PickOf(ReefAnemones, roll));
        if (other < 0.11) return new(BlockIds.RedAlgae);
        if (other < 0.13) return new(roll < 0.55 ? BlockIds.FanWorms : BlockIds.BoneWorms);
        if (other < 0.145) return new(BlockIds.SeaUrchin);
        if (other < 0.16) return new(BlockIds.GiantClam);
        if (other < 0.19) return new(BlockIds.TableCoral);
        if (other < 0.22) return new((ushort)(BlockIds.ColouredEelgrass + (int)(BedRoll(FloorDiv(x, 9), FloorDiv(z, 9), 19) * 3))); // buntes Seegras
        // die Felder sind verschoben, damit ihre Ränder nicht wie ein Raster aussehen
        int cx = FloorDiv(x + (int)(BedRoll(x, z, 4) * 3), 4), cz = FloorDiv(z + (int)(BedRoll(x, z, 5) * 3), 4);
        bool own = BedRoll(x, z, 6) < 0.25;
        double form = own ? BedRoll(x, z, 7) : BedRoll(cx, cz, 8), color = own ? BedRoll(x, z, 9) : BedRoll(cx, cz, 10);
        if (form < 0.12) return new(BlockIds.WallCoral);
        if (form < 0.2) return new(BlockIds.SoftCoral);
        if (form < 0.25) return new(PickOf(ReefSponges, color));
        var kind = form < 0.41 ? ReefForm.Staghorn : form < 0.53 ? ReefForm.Brain : form < 0.65 ? ReefForm.Fan : form < 0.75 ? ReefForm.Plate : form < 0.88 ? ReefForm.Tube : ReefForm.Shrub;
        return new(roll < DeadOnReef ? Nature.Dead(kind, inWater: true) : PickOf(ReefKinds[(int)kind], color));
    }

    /// <summary>Einzelnes auf dem Meeresgrund, in jeder Tiefe.</summary>
    private static BedGrowth SeaFloor(double r, int depth) => r switch
    {
        < 0.006 => new(BlockIds.Starfish),
        < 0.011 => new(BlockIds.WaterSnails),
        < 0.015 => new(BlockIds.SeaUrchin),
        < 0.018 => new(BlockIds.MusselBed),
        < 0.021 when depth > 1 => new(BlockIds.SunkenBranch),
        < 0.025 when depth > 9 => new(BlockIds.Sponge),
        _ => default,
    };

    // ---------------- Versunkene Stämme ----------------

    private const int SunkenCell = 28, SunkenLongest = 5;

    /// <summary>In so vielen Feldern von <see cref="SunkenCell"/> Blöcken liegt ein versunkener Stamm, wenn dort ruhiges Wasser steht.</summary>
    public const double SunkenShare = 0.5;

    /// <summary>
    /// Versunkener Stamm in dieser Säule, sonst 0. Je Feld höchstens einer, drei bis fünf Blöcke lang; er liegt nur, wo der Boden unter ihm überall
    /// gleich hoch ist, sonst fehlt er ganz.
    /// </summary>
    private ushort SunkenLogAt(int x, int z, in Ground g)
    {
        int cx = FloorDiv(x, SunkenCell), cz = FloorDiv(z, SunkenCell);
        double U(int n) => Hashing.Unit(Seed + 9530, cx, n, cz);
        if (U(0) >= SunkenShare) return 0;
        bool alongZ = U(1) < 0.5;
        int length = 3 + (int)(U(2) * (SunkenLongest - 2)), room = SunkenCell - SunkenLongest;
        int lx = cx * SunkenCell + (int)(U(3) * room), lz = cz * SunkenCell + (int)(U(4) * room);
        int at = alongZ ? z - lz : x - lx;
        if ((alongZ ? x != lx : z != lz) || at < 0 || at >= length) return 0;
        for (int k = 0; k < length; k++)
        {
            int px = lx + (alongZ ? 0 : k), pz = lz + (alongZ ? k : 0);
            var there = GroundAt(px, pz);
            if (there != g || there.Water - there.Height < 2 || StandingWater(px, pz, there.Water) != BlockIds.Water) return 0;
            if (SeaRockAt(px, pz, there, null).Kind != SeaRock.None) return 0; // nicht mitten durch ein Riff
        }
        return (ushort)(BlockIds.SunkenLog + (alongZ ? 1 : 0));
    }

    /// <summary>Alles, was am Grund dieser Säule steht: ein versunkener Stamm oder ihr Bewuchs.</summary>
    private BedGrowth WaterBedAt(int x, int z, in Ground g, ushort still, ushort top)
    {
        if (!WaterBeds) return default;
        return still == BlockIds.Water && g.Water - g.Height >= 2 && SunkenLogAt(x, z, g) is > 0 and var log ? new(log) : GrowthAt(x, z, g, still, top);
    }
}
