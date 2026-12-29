using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Paket Flora in der Weltentstehung: Tropenpflanzen, Saguaro und Silberkerze, Funde in der Wüste, Muscheln am Strand, Papyrus, wilde Ranken und Gletschereis.
/// Alles hängt nur an der Stelle, damit Chunks übereinander dieselben Säulen bauen. Jahresmittel und Regen (0 bis 255) wie bei den übrigen Pflanzen.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Anteil der Säulen mit Saguaro und Silberkerze in der Wüste und mit einem Schädel oder Gerippe (Vintage Story: Funde sind selten).</summary>
    private const double SaguaroShare = 0.0035, TorchShare = 0.004, BonesShare = 0.0007;

    /// <summary>Anteil der Säulen mit Baumfarn, Hochfarn, Kroton und Rafflesie, wo alles passt.</summary>
    private const double TreeFernShare = 0.012, TallFernShare = 0.035, CrotonShare = 0.05, RafflesiaShare = 0.004;

    /// <summary>
    /// Höhe der mehrblöckigen Pflanze an dieser Stelle und ihre Art (0: keine): Saguaro in der Wüste, Baumfarn im feuchten Tropenwald. Höher als
    /// <see cref="TallestCactus"/> wird keine.
    /// </summary>
    private int FloraTall(int x, int z, int h, ushort top, out bool fern)
    {
        fern = false;
        if (MeanTemperature is null || h < Sea + 2) return 0;
        double r = Hashing.Unit(Seed + 5801, x, 0, z);
        if (IsDesertGround(top))
        {
            if (r >= SaguaroShare || h < Sea + 3 || MeanTemperature(x, z) < 22 || !InDesert(x, z, out double sand) || sand > 1.5) return 0;
            if (CactusPart(x, z, h, top, 0) != BlockIds.Air || IsCaveMouth(x, z)) return 0;
            double size = Hashing.Unit(Seed + 5802, x, 0, z);
            return 3 + (int)(size * size * (TallestCactus - 2.01));
        }
        if (r >= TreeFernShare || !Soil.IsGrass(top)) return 0;
        if (MeanTemperature(x, z) < 24 || Rain(x, z, h) < 175 || r >= TreeFernShare * Forest01(x, z) || WaterLevel(x, z) >= h || IsCaveMouth(x, z)) return 0;
        fern = true;
        return 2 + (int)(Hashing.Unit(Seed + 5802, x, 0, z) * 3.99);
    }

    /// <summary>Das Glied der hohen Pflanze im Block <paramref name="up"/> über dem Boden (0 = gleich darüber), sonst Luft.</summary>
    private ushort FloraColumn(int x, int z, int h, ushort top, int up)
    {
        int height = FloraTall(x, z, h, top, out bool fern);
        if (up >= height) return BlockIds.Air;
        if (fern) return up < height - 1 ? FloraIds.TreeFernTrunk : height <= 2 ? FloraIds.TreeFernCrownYoung : FloraIds.TreeFernCrown;
        if (up == height - 1)
        {
            double crown = Hashing.Unit(Seed + 5803, x, 0, z);
            return crown < 0.35 ? FloraIds.SaguaroRipe : crown < 0.65 ? FloraIds.SaguaroBloom : FloraIds.SaguaroTop;
        }
        bool arms = height >= 4 && up == 1 + (int)(Hashing.Unit(Seed + 5804, x, 0, z) * (height - 2.01) * 0.7);
        return arms ? FloraIds.SaguaroArms : FloraIds.SaguaroStem;
    }

    /// <summary>Was das Paket gleich über den Boden stellt, sonst Luft.</summary>
    private ushort FloraSurface(int x, int z, int h, ushort top)
    {
        if (MeanTemperature is null || h < Sea) return BlockIds.Air;
        if (FloraColumn(x, z, h, top, 0) is var tall && tall != BlockIds.Air) return tall;
        double mean = MeanTemperature(x, z);
        if (top == BlockIds.Sand && h <= Sea + 1 && WaterLevel(x, z) == Sea) return mean >= -5 ? BeachShell(x, z, mean) : BlockIds.Air;
        if (IsDesertGround(top) && mean >= 20) return DesertFind(x, z, h);
        if (Papyrus(x, z, h, top, mean)) return FloraIds.Papyrus;
        if (top is BlockIds.Sand or BlockIds.Gravel && mean >= 3 && Hashing.Unit(Seed + 5805, x, 0, z) < 0.012 && BesideFresh(x, z, h)) return RiverShell(x, z);
        return Soil.IsGrass(top) && mean >= 22 ? Jungle(x, z, h, mean) : BlockIds.Air;
    }

    /// <summary>Was das Paket über den Boden dieser Säule stellt, ohne den Chunk zu rechnen (Tests und Probelauf).</summary>
    public ushort FloraAt(int x, int z)
    {
        var g = GroundAt(x, z);
        return g.Flooded ? FloraOnWater(x, z, g.Height, g.Water) : FloraSurface(x, z, g.Height, TopAt(x, z));
    }

    private ushort DesertFind(int x, int z, int h)
    {
        double r = Hashing.Unit(Seed + 5806, x, 0, z);
        if (r >= TorchShare + 2 * BonesShare || h < Sea + 3 || !InDesert(x, z, out double sand) || sand > 1.5) return BlockIds.Air;
        if (r < TorchShare) return FloraIds.SilverTorch;
        int facing = (int)(Hashing.Unit(Seed + 5807, x, 0, z) * 4);
        return (ushort)((r < TorchShare + BonesShare ? FloraIds.CowSkull : FloraIds.Ribcage) + facing);
    }

    /// <summary>Muscheln liegen in Nestern am Spülsaum. An warmen Küsten (ab 11 °C) in allen Farben, sonst nur weiße (Vintage Story).</summary>
    private ushort BeachShell(int x, int z, double mean)
    {
        double patch = SmoothStep(-0.1, 0.35, _detail.Noise(x / 11.0, 92.5, z / 11.0));
        if (Hashing.Unit(Seed + 5808, x, 0, z) >= 0.006 + 0.05 * patch) return BlockIds.Air;
        var form = (ShellForm)(int)(Hashing.Unit(Seed + 5809, x, 0, z) * FloraIds.ShellForms);
        var colour = mean >= 11 ? (ShellColour)(int)(Hashing.Unit(Seed + 5810, x, 0, z) * FloraIds.ShellColours) : ShellColour.Plain;
        return FloraIds.Shell(form, colour);
    }

    /// <summary>Süßwasser: Venusmuscheln und Turmschnecken in gedeckten Farben.</summary>
    private ushort RiverShell(int x, int z)
    {
        double r = Hashing.Unit(Seed + 5811, x, 0, z);
        var colour = (r * 3) switch { < 1 => ShellColour.Latte, < 2 => ShellColour.Plain, _ => ShellColour.Cinnamon };
        return FloraIds.Shell(Hashing.Unit(Seed + 5812, x, 0, z) < 0.5 ? ShellForm.Clam : ShellForm.Turritella, colour);
    }

    private bool BesideFresh(int x, int z, int h)
    {
        int water = WaterLevel(x, z);
        return h >= water && h <= water + 1 && IsFresh(x, z, h, water) && WaterBeside(x, z, 2);
    }

    private double PapyrusBed(int x, int z) => SmoothStep(0.02, 0.25, _forest.Noise(x / 23.0, 91.3, z / 23.0));

    /// <summary>Vintage Story: ab 24 °C und genug Regen an und im Süßwasser, in dichten Beständen.</summary>
    private bool Papyrus(int x, int z, int h, ushort top, double mean) =>
        mean >= 24 && BlockRegistry.CanSupport(top) && top != BlockIds.Stone && Hashing.Unit(Seed + 5813, x, 0, z) < 0.55 * PapyrusBed(x, z)
        && BesideFresh(x, z, h) && Rain(x, z, h) >= 84;

    /// <summary>Papyrus im flachen Wasser: der Block über dem Wasserspiegel, seine Halme reichen bis auf den Grund.</summary>
    private ushort FloraOnWater(int x, int z, int h, int water) =>
        water - h == 1 && MeanTemperature?.Invoke(x, z) >= 24 && Hashing.Unit(Seed + 5813, x, 0, z) < 0.7 * PapyrusBed(x, z)
        && IsFresh(x, z, h, water) && Rain(x, z, h) >= 84 ? FloraIds.PapyrusInWater : BlockIds.Air;

    private ushort Jungle(int x, int z, int h, double mean)
    {
        double rain = Rain(x, z, h);
        if (rain < 175) return BlockIds.Air;
        double forest = Forest01(x, z), r = Hashing.Unit(Seed + 5814, x, 0, z);
        if (mean >= 26 && rain >= 190 && forest >= 0.75 && r < RafflesiaShare) return Hashing.Unit(Seed + 5815, x, 0, z) < 0.6 ? FloraIds.Rafflesia : FloraIds.RafflesiaBrown;
        if (forest < 0.45) return BlockIds.Air;
        if (r < RafflesiaShare + TallFernShare) return FloraIds.TallFern;
        // Kroton in Flecken einer Farbe
        if (mean < 25 || rain < 191 || forest < 0.55 || _detail.Noise(x / 9.0, 93.1, z / 9.0) < 0.12 || r >= RafflesiaShare + TallFernShare + CrotonShare * 3) return BlockIds.Air;
        return FloraIds.Croton((int)(Hashing.Unit(Seed + 5816, x >> 4, 0, z >> 4) * FloraIds.CrotonColours));
    }

    // ---------------- Gletscher ----------------

    /// <summary>Jahresmittel, ab dem Gletschereis liegt, und so hoch über dem Meer beginnt ein Berg (Vintage Story: -30 bis -12 °C im Gebirge).</summary>
    private const double GlacierMean = -12;

    private const int GlacierHeight = 22;

    /// <summary>Sehr kalte Berge: blaues Gletschereis in großen Flecken, darunter verdichtetes.</summary>
    private bool GlacierGround(int x, int z, int h, int drop, double mean, bool bare, ref ushort top, ref ushort under, ref int deep)
    {
        if (mean > GlacierMean || h < Sea + GlacierHeight || drop >= BareDrop) return false;
        if (_detail.Noise(x / 37.0, 94.7, z / 37.0) + 0.3 * _detail.Noise(x / 11.0, 95.3, z / 11.0) < 0.08) return false;
        (top, under, deep) = (FloraIds.GlacierIce, FloraIds.PackedGlacierIce, bare ? 2 : 5);
        return true;
    }

    // ---------------- Ranken ----------------

    /// <summary>Wilde Ranken hängen an Stämmen und Laub feucht-warmer Wälder. Läuft nach den Bäumen; nur innerhalb des Chunks.</summary>
    private void PlaceFloraVines(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (MeanTemperature is null || ground.Highest + Trees.MaxHeight < y0 || ground.Lowest >= y0 + S) return;
        for (int lz = 0; lz < S; lz++)
        for (int lx = 0; lx < S; lx++)
        {
            int x = x0 + lx, z = z0 + lz;
            if (Hashing.Unit(Seed + 5817, x, 0, z) >= 0.07) continue;
            int facing = (int)(Hashing.Unit(Seed + 5818, x, 0, z) * 4);
            var (dx, dz) = Facings.Dir(facing);
            int wx = lx + dx, wz = lz + dz;
            if ((uint)wx >= S || (uint)wz >= S) continue;
            int h = ground[lx, lz].Height;
            if (MeanTemperature(x, z) < 15 || Rain(x, z, h) < 128) continue;
            int lowest = System.Math.Max(0, h + 2 - y0);
            for (int ly = S - 1; ly >= lowest; ly--)
            {
                if (chunk.Get(lx, ly, lz) != BlockIds.Air) continue;
                ushort wall = chunk.Get(wx, ly, wz);
                if (!Trees.IsLeaves(wall) && !Trees.IsAnyLog(wall)) continue;
                int length = 1 + (int)(Hashing.Unit(Seed + 5819, x, ly, z) * 4);
                for (int k = 0; k < length && ly - k >= lowest && chunk.Get(lx, ly - k, lz) == BlockIds.Air; k++)
                    chunk.Set(lx, ly - k, lz, (ushort)(FloraIds.WildVine + facing));
                break;
            }
        }
    }
}
