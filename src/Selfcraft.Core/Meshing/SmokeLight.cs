using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Licht im Schwaden der Räucherpfanne: Himmelslicht und Blocklicht (0–1) als schiefe Ebene über die Felder, in denen er steht, gerechnet vom Block der
/// Pfanne aus. So ist er bei der Fackel und an der Tür heller als in der Ecke gegenüber, wie die Wände daneben, und man sieht keine Felder. Die Kurven
/// und Farben dazu kommen wie bei den Blöcken aus dem Shader.
/// </summary>
public readonly record struct SmokeLight(float Sky, float SkyX, float SkyZ, float Torch, float TorchX, float TorchZ)
{
    public float SkyAt(float x, float z) => System.Math.Clamp(Sky + SkyX * x + SkyZ * z, 0, 1);

    public float TorchAt(float x, float z) => System.Math.Clamp(Torch + TorchX * x + TorchZ * z, 0, 1);

    /// <summary>Die Ebenen, die am besten zu diesen Feldern passen.</summary>
    public static SmokeLight Of(IChunkSource world, BlockPos pan, IReadOnlyList<BlockPos> cells)
    {
        if (cells.Count == 0) return default;
        const int M = LightRegion.Margin;
        int x0 = cells.Min(c => c.X), y0 = cells.Min(c => c.Y), z0 = cells.Min(c => c.Z);
        int x1 = cells.Max(c => c.X), y1 = cells.Max(c => c.Y), z1 = cells.Max(c => c.Z);
        var r = LightRegion.Compute(world, x0 - M, y0 - M, z0 - M, x1 - x0 + 2 * M + 1, y1 - y0 + 2 * M + 1, z1 - z0 + 2 * M + 1);
        var (sky, skyX, skyZ) = Plane(c => r.SkyAt(c.X, c.Y, c.Z));
        var (torch, torchX, torchZ) = Plane(c => r.BlockLightAt(c.X, c.Y, c.Z));
        return new(sky, skyX, skyZ, torch, torchX, torchZ);

        (float, float, float) Plane(Func<BlockPos, int> level)
        {
            float mx = 0, mz = 0, mean = 0, xx = 0, zz = 0, xv = 0, zv = 0;
            foreach (var c in cells) (mx, mz, mean) = (mx + c.X - pan.X + 0.5f, mz + c.Z - pan.Z + 0.5f, mean + level(c) / 15f);
            (mx, mz, mean) = (mx / cells.Count, mz / cells.Count, mean / cells.Count);
            foreach (var c in cells)
            {
                float x = c.X - pan.X + 0.5f - mx, z = c.Z - pan.Z + 0.5f - mz, v = level(c) / 15f - mean;
                (xx, zz, xv, zv) = (xx + x * x, zz + z * z, xv + x * v, zv + z * v);
            }
            float gx = xx > 0 ? xv / xx : 0, gz = zz > 0 ? zv / zz : 0;
            return (mean - gx * mx - gz * mz, gx, gz);
        }
    }
}
