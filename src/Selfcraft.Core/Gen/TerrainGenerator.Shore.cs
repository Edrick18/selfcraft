using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Was an Ufern und auf dem Wasser wächst: an Süßwasser (See, Fluss, Sumpf) Rohrkolben, Schilf, Seerosen und Laichkraut, dazwischen Seggen, Froschlöffel,
/// Teichrosen, Krebsschere und Wasserlinsen; auf dem offenen Meer Treibtang.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Anteil der Säulen mit Halmen mitten in einem Röhricht, am Ufer und im flachen Wasser.</summary>
    private const double ReedsOnLand = 0.6, ReedsInWater = 0.8;

    /// <summary>Ab diesem Wert des Fleckenrauschens beginnt ein Röhricht; je kleiner, desto mehr Ufer ist bewachsen.</summary>
    private const double ReedFrom = 0.0;

    /// <summary>Jahresmittel, ab dem Röhricht und Schwimmblätter wachsen.</summary>
    private const double ReedMinTemperature = -3, LilyMinTemperature = 4;

    /// <summary>Seerosen wachsen bis zu dieser Wassertiefe, Laichkraut bis zur zweiten.</summary>
    private const int LilyDepth = 4, PondweedDepth = 5;

    /// <summary>
    /// Ab diesem Wert ihres Fleckenrauschens wachsen Seerosen, unter dem zweiten (am anderen Ende) Laichkraut: so stehen beide nie durcheinander.
    /// </summary>
    private const double LilyFrom = 0.2, PondweedBelow = -0.36;

    /// <summary>Anteil der bedeckten Felder mitten in einem Fleck, und wie rasch er vom Rand her zunimmt.</summary>
    private const double LilyCover = 0.75, PondweedCover = 0.55, PatchEdge = 4;

    /// <summary>Anteil der Seerosenfelder mit einer Blüte.</summary>
    private const double LilyBlooms = 0.2;

    /// <summary>Was am Ufer (Meer, Fluss, See) wächst, sonst Luft.</summary>
    private ushort ShorePlant(int x, int z, int h, ushort top)
    {
        int water = WaterLevel(x, z);
        if (h > water + 1 || h < water || top == BlockIds.Stone) return BlockIds.Air;
        double thick = ReedBed(x, z);
        if (Hashing.Unit(Seed + 5401, x, 0, z) >= thick * ReedsOnLand || !IsFresh(x, z, h, water)) return BlockIds.Air;
        // nur am Wasser selbst: eine Nachbarsäule ist geflutet, eins höher nur gleich an der Kante
        if (!WaterBeside(x, z, 1) && (h > water || !WaterBeside(x, z, 2))) return BlockIds.Air;
        return TuleHere(x, z, h) ? BlockIds.Tule : ReedKind(x, z);
    }

    /// <summary>Was auf dem Wasser schwimmt (Block über dem Wasserspiegel), sonst Luft.</summary>
    private ushort OnWater(int x, int z, int h, int water)
    {
        if (water == Sea && water - h >= DriftShallowest) return DriftAt(x, z);
        if (FloraOnWater(x, z, h, water) is var papyrus && papyrus != BlockIds.Air) return papyrus; // Paket Flora
        return PadsOnWater(x, z, h, water) is var pads && (pads != BlockIds.Air || !WaterBeds) ? pads : MoreOnWater(x, z, h, water);
    }

    /// <summary>Treibtang liegt nur über so tiefem Meer, in langen, vom Wind gezogenen Streifen aus Flocken; in kaltem Meer keiner.</summary>
    private const int DriftShallowest = 8;
    private const double DriftFrom = 0.3, DriftMinTemperature = 7;

    private ushort DriftAt(int x, int z)
    {
        if (!WaterBeds) return BlockIds.Air;
        double long_ = _forest.Noise(x / 61.0, 74.9, z / 61.0) * 9, streak = _forest.Noise((x * 0.8 + z * 0.6) / 58 + 0.3 * long_, 75.3, (z * 0.8 - x * 0.6 + long_) / 15.0);
        if (streak < DriftFrom || Hashing.Unit(Seed + 5406, x, 0, z) >= System.Math.Min(0.72, (streak - DriftFrom) * 5)) return BlockIds.Air;
        if (_detail.Noise(x / 5.0, 75.7, z / 5.0) < -0.16 || (MeanTemperature?.Invoke(x, z) ?? 12) < DriftMinTemperature) return BlockIds.Air;
        return StandingWater(x, z, Sea) == BlockIds.Water ? BlockIds.Sargassum : BlockIds.Air;
    }

    /// <summary>
    /// Zwischen Röhricht und Seerosen: Froschlöffel und Seggen im Flachen, auf stillem Wasser Teichrosen, Krebsschere und in Teichen ein Teppich aus
    /// Wasserlinsen. Jede Art hat eigene Flecken; wo schon etwas schwimmt, kommt nichts dazu.
    /// </summary>
    private ushort MoreOnWater(int x, int z, int h, int water)
    {
        int depth = water - h;
        if (depth > (water == Sea ? MostAtTheSea : MostUnderPads)) return BlockIds.Air;
        double r = Hashing.Unit(Seed + 5407, x, 0, z);
        if (depth == 1 && EdgePlant(x, z, r) is var edge && edge != BlockIds.Air) return IsFresh(x, z, h, water) ? edge : BlockIds.Air;
        double lily = depth >= 2 ? Patch(x, z, 363.1) : 1, sword = depth <= 4 ? Patch(x, z, 365.7) : 1, lentil = depth <= 5 ? Patch(x, z, 367.9) : 1;
        if (lily >= 0.3 && sword >= 0.24 && lentil >= 0.46) return BlockIds.Air;
        if (!IsFresh(x, z, h, water) || IsRiver(x, z)) return BlockIds.Air;
        double mean = MeanTemperature?.Invoke(x, z) ?? 12;
        if (mean < LilyMinTemperature) return BlockIds.Air;
        bool pond = LakeAt(x, z) is not { Radius: >= 14 };
        if (r < Stand(lentil, pond ? 0.46 : 0.13, 0.85)) return BlockIds.Duckweed;
        if (mean < 21 && r < Stand(sword, pond ? 0.24 : 0.15, 0.5)) return BlockIds.WaterSoldier;
        return r < Stand(lily, 0.3, 0.55) ? BlockIds.YellowLily : BlockIds.Air;
    }

    /// <summary>So tief wächst höchstens etwas aus dem Grund bis an die Fläche; an Sümpfen auf Meereshöhe weniger, sonst reichte es bis in die offene Bucht.</summary>
    private const int MostUnderPads = 6, MostAtTheSea = 4;

    /// <summary>Froschlöffel oder Segge für eine Säule am Rand des Wassers: jede in eigenen Flecken, am Rand gemischt.</summary>
    private ushort EdgePlant(int x, int z, double r)
    {
        double bed = Patch(x, z, 369.3);
        if (bed < 0.36) return r < Stand(bed, 0.36, 0.55) ? BlockIds.Sedge : BlockIds.Air;
        return bed > 0.7 && r < System.Math.Min(0.34, (bed - 0.7) * 3) ? BlockIds.WaterPlantain : BlockIds.Air;
    }

    /// <summary>Seggen und Froschlöffel an Land gleich am Wasser, nur wo sonst nichts wächst.</summary>
    private ushort ShoreEdge(int x, int z, int h, ushort top)
    {
        if (!WaterBeds) return BlockIds.Air;
        int water = WaterLevel(x, z);
        if (h != water || top == BlockIds.Stone || !BlockRegistry.CanSupport(top)) return BlockIds.Air;
        ushort plant = EdgePlant(x, z, Hashing.Unit(Seed + 5407, x, 0, z));
        return plant != BlockIds.Air && IsFresh(x, z, h, water) && WaterBeside(x, z, 1) ? plant : BlockIds.Air;
    }

    private ushort PadsOnWater(int x, int z, int h, int water)
    {
        int depth = water - h;
        if (depth > PondweedDepth) return BlockIds.Air;
        if (depth == 1 && Hashing.Unit(Seed + 5402, x, 0, z) < ReedBed(x, z) * ReedsInWater)
            return IsFresh(x, z, h, water) ? (ushort)(ReedKind(x, z) + 1) : BlockIds.Air; // jeweils die Kennung nach der am Ufer
        double patch = _forest.Noise(x / 15.0, 71.3, z / 15.0) + 0.4 * _forest.Noise(x / 5.0, 72.1, z / 5.0);
        if (patch < LilyFrom && patch > PondweedBelow) return BlockIds.Air;
        if (!IsFresh(x, z, h, water) || IsRiver(x, z) || (MeanTemperature?.Invoke(x, z) ?? 12) < LilyMinTemperature) return BlockIds.Air;
        double r = Hashing.Unit(Seed + 5403, x, 0, z);
        if (patch < 0) return r < System.Math.Min(PondweedCover, (PondweedBelow - patch) * PatchEdge) ? BlockIds.Pondweed : BlockIds.Air;
        double cover = depth > LilyDepth ? 0 : System.Math.Min(LilyCover, (patch - LilyFrom) * PatchEdge);
        return r >= cover ? BlockIds.Air : r < LilyBlooms * cover ? BlockIds.WaterLilyBloom : BlockIds.WaterLily;
    }

    /// <summary>Wie dicht hier das Röhricht steht, 0 (keins) bis 1: Flecken von etwa 12 Blöcken Länge mit ausgefranstem Rand.</summary>
    private double ReedBed(int x, int z)
    {
        double patch = _forest.Noise(x / 19.0, 70.4, z / 19.0) + 0.35 * _forest.Noise(x / 6.0, 70.9, z / 6.0);
        return patch <= ReedFrom ? 0 : System.Math.Min(1, (patch - ReedFrom) * 5);
    }

    /// <summary>Rohrkolben oder Schilf (die Kennungen am Ufer): ganze Bestände einer Art, am Rand gemischt.</summary>
    private ushort ReedKind(int x, int z) =>
        _forest.Noise(x / 40.0, 73.7, z / 40.0) + (Hashing.Unit(Seed + 5404, x, 0, z) - 0.5) * 0.12 < 0 ? BlockIds.Cattail : BlockIds.Reed;

    /// <summary>
    /// Süßwasser, an dem etwas wächst: ein See im Land, ein Sumpf, ein Fluss oder sein Ufer. Das Meer nicht; wo ein Fluss mündet, hört das
    /// Röhricht auf, sobald das Land ringsum unter Wasser liegt.
    /// </summary>
    private bool IsFresh(int x, int z, int h, int water)
    {
        if ((MeanTemperature?.Invoke(x, z) ?? 12) < ReedMinTemperature) return false;
        if (water > Sea) return true;
        return Swampiness(x, z) >= 0.5 && h <= Sea + 1 && h >= Sea - 2 || RiverValue(x, z) < RiverShore && RawHeight(x, z) > Sea + 2;
    }

    /// <summary>So weit reicht das Flussufer über die Rinne hinaus (Blöcke).</summary>
    private const double RiverShore = 6;

    /// <summary>Steht höchstens <paramref name="range"/> Säulen entfernt (gerade in eine der vier Richtungen) Wasser?</summary>
    private bool WaterBeside(int x, int z, int range) =>
        GroundAt(x + range, z).Flooded || GroundAt(x - range, z).Flooded || GroundAt(x, z + range).Flooded || GroundAt(x, z - range).Flooded;
}
