using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Wildblumen (<see cref="WildFlowers"/>): je Zelle von <see cref="FlowerCell"/> Blöcken höchstens ein Fleck einer Art, die zum Klima an seiner Mitte
/// passt; die großen Lupinenfelder haben darin selten einen kleinen Fleck einer anderen Farbe. Nur auf Säulen, auf denen sonst nichts oder hohes Gras
/// stünde, und nur mit Klima: Alles Übrige wächst wie zuvor. Zahlen vorläufig von Claude.
/// </summary>
public sealed partial class TerrainGenerator
{
    public const int FlowerCell = 32;

    /// <summary>Anteil der Zellen mit einem Fleck, sofern dort eine Art passt.</summary>
    public const double FlowerPatchChance = 0.7;

    /// <summary>So hoch über dem Meer beginnt das Gebirge für Blumen, und so hoch reicht das Ufer.</summary>
    public const int FlowerMountain = 35, FlowerShore = 4;

    /// <summary>Anteil der großen Lupinenfelder mit einem kleinen Fleck einer seltenen Farbe.</summary>
    public const double RareLupineChance = 0.35;

    private const int FlowerSalt = 0x3f17, LupineCore = 4;

    /// <summary>Mehr Säulen trägt kein Fleck: Darüber braucht man ihn gar nicht erst auszurechnen.</summary>
    private const double DensestFlowers = 0.25;

    /// <summary>Die Art im Fleck einer Zelle (null: keine passt). Das Klima an seiner Mitte wird nur einmal je Zelle ausgerechnet.</summary>
    private readonly ConcurrentDictionary<(int, int), WildFlower?> _flowerCells = new();

    /// <summary>Passt die Art zu diesem Ort? <paramref name="height"/> ist die Höhe über dem Meer.</summary>
    public static bool FlowerSuits(WildFlower f, double temp, double rain, double forest, int height) =>
        temp >= f.Temp.Min && temp <= f.Temp.Max
        && (forest >= f.Forest.Min && forest <= f.Forest.Max && rain >= f.Rain.Min && rain <= f.Rain.Max
            || forest >= 0.62 && rain >= f.ClearingRain
            // Schachtelhalm: auch im feuchten Wald bei weniger Regen (Vintage Story)
            || f.Id == WildFlowers.Horsetail && forest >= 0.62 && rain >= 0.4)
        && (!f.Mountain || height >= FlowerMountain)
        && (!f.Shore || height <= FlowerShore);

    /// <summary>Welche Art in einer Zelle wächst: nach Gewicht unter den passenden, <paramref name="pick"/> 0 bis 1; null, wenn keine passt.</summary>
    public static WildFlower? FlowerFor(double temp, double rain, double forest, int height, double pick)
    {
        double sum = 0;
        foreach (var f in WildFlowers.All)
            if (f.Weight > 0 && FlowerSuits(f, temp, rain, forest, height)) sum += f.Weight;
        if (sum <= 0) return null;
        double at = pick * sum;
        WildFlower? last = null;
        foreach (var f in WildFlowers.All)
        {
            if (f.Weight <= 0 || !FlowerSuits(f, temp, rain, forest, height)) continue;
            last = f;
            at -= f.Weight;
            if (at < 0) break;
        }
        return last;
    }

    /// <summary>Die Wildblume auf dieser Säule (Boden in Höhe <paramref name="h"/>), Luft, wenn hier keine steht.</summary>
    public ushort WildFlowerAt(int x, int z, int h)
    {
        if (MeanTemperature is not { } climate) return BlockIds.Air;
        double roll = Hashing.Unit(Seed + FlowerSalt, x, 0, z);
        if (roll >= DensestFlowers) return BlockIds.Air;
        int cx = FloorDiv(x, FlowerCell), cz = FloorDiv(z, FlowerCell);
        double U(int k) => Hashing.Unit(Seed + FlowerSalt, cx, k, cz);
        if (U(1) >= FlowerPatchChance) return BlockIds.Air;
        // Die Mitte liegt so, dass ein Fleck des größten Halbmessers in der Zelle bleibt
        const int largest = 14;
        int px = cx * FlowerCell + largest + (int)(U(2) * (FlowerCell - 2 * largest + 1)), pz = cz * FlowerCell + largest + (int)(U(3) * (FlowerCell - 2 * largest + 1));
        int dx = x - px, dz = z - pz, far = dx * dx + dz * dz;
        if (far > largest * largest) return BlockIds.Air;
        if (!_flowerCells.TryGetValue((cx, cz), out var found))
        {
            int ph = SurfaceHeight(px, pz);
            double temp = climate(px, pz) - Climate.HeightCooling(ph + 1), rain = Rain(px, pz, ph) / 255, forest = Forest01(px, pz);
            found = _flowerCells.GetOrAdd((cx, cz), FlowerFor(temp, rain, forest, ph - Sea, U(4)));
        }
        if (found is not { } kind) return BlockIds.Air;
        // ausgefranster Rand
        double reach = kind.Radius * (0.8 + 0.4 * Hashing.Unit(Seed + FlowerSalt, x, 1, z));
        if (far > reach * reach || roll >= kind.Density) return BlockIds.Air;
        if (kind.Shore && h - Sea > FlowerShore || kind.Mountain && h - Sea < FlowerMountain) return BlockIds.Air;
        if (kind.Form == FlowerForm.Lupine && U(5) < RareLupineChance)
        {
            int rx = px + (int)((U(6) - 0.5) * 12), rz = pz + (int)((U(7) - 0.5) * 12);
            if ((x - rx) * (x - rx) + (z - rz) * (z - rz) <= LupineCore * LupineCore)
                return U(8) < 0.34 ? WildFlowers.OrangeLupine : U(8) < 0.67 ? WildFlowers.RedLupine : WildFlowers.WhiteLupine;
        }
        return kind.Id;
    }
}
