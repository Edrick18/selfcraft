using Selfcraft.Core.Gen;

namespace Selfcraft.Core.World;

/// <summary>
/// Grafik-Plan, Teil 4: Klima je Säule eines Chunks für die Farben von Gras und Laub. Der Server rechnet es aus Jahresmittel und Regen
/// und schickt es mit jedem Chunk; der Flächenbau gibt es den gefärbten Ecken mit. Je Säule ein Byte Temperatur
/// (−28 bis 34 °C auf 1 bis 255) und ein Byte Regen (0 bis 255), erst alle Temperaturen, dann aller Regen. Grafik-Plan, Teil 29: dahinter
/// je Säule ein Byte Laubstreu (0 bis 255, <see cref="TerrainGenerator.ForestFloor"/>), Teil 30: dann ein Byte Ton des nächsten Baums
/// (0 keiner, 1 bis 31, <see cref="TerrainGenerator.TreeTones"/>). Ganz hinten stehen Ebbe und Flut (<see cref="TideCorners"/>).
/// </summary>
public static class ColumnClimate
{
    public const int Size = 4 * WorldConstants.ChunkSize * WorldConstants.ChunkSize + TideCorners.Size;
    public const double MinTemperature = -28, MaxTemperature = 34;

    /// <summary>Klima der Säulen eines Chunks; Regen an der Geländehöhe.</summary>
    public static byte[] Build(int cx, int cz, Func<int, int, double> meanTemperature, Func<int, int, double> rain255, Func<int, int, double>? litter01 = null, byte[]? treeTones = null, TideCorners tides = default)
    {
        const int s = WorldConstants.ChunkSize;
        var data = new byte[Size];
        for (int z = 0; z < s; z++)
        for (int x = 0; x < s; x++)
        {
            int wx = cx * s + x, wz = cz * s + z;
            double t = (meanTemperature(wx, wz) - MinTemperature) / (MaxTemperature - MinTemperature);
            data[z * s + x] = (byte)System.Math.Clamp(1 + System.Math.Round(t * 254), 1, 255);
            data[s * s + z * s + x] = (byte)System.Math.Clamp(System.Math.Round(rain255(wx, wz)), 0, 255);
            if (litter01 is not null) data[2 * s * s + z * s + x] = (byte)System.Math.Clamp(System.Math.Round(litter01(wx, wz) * 255), 0, 255);
            if (treeTones is not null) data[3 * s * s + z * s + x] = treeTones[z * s + x];
        }
        tides.WriteTo(data.AsSpan(Size - TideCorners.Size));
        return data;
    }

    /// <summary>Jahresmittel in °C und Regen 0..1 an einer Säule (lokal 0..15).</summary>
    public static (double Temperature, double Rain) At(byte[] data, int x, int z)
    {
        const int s = WorldConstants.ChunkSize;
        double t = (data[z * s + x] - 1) / 254.0 * (MaxTemperature - MinTemperature) + MinTemperature;
        return (t, data[s * s + z * s + x] / 255.0);
    }

    /// <summary>Kennung im Fach „Färbung“ der Ecken: 1 + Temperatur-Byte + 256 × Regen-Byte, bei Laub + 65536 (Herbstfarben).</summary>
    public static float Code(byte[] data, int x, int z, bool leaves)
    {
        const int s = WorldConstants.ChunkSize;
        return 1 + data[z * s + x] + 256 * data[s * s + z * s + x] + (leaves ? 65536 : 0);
    }

    /// <summary>
    /// Grafik-Plan, Teil 19: wie <see cref="Code(byte[], int, int, bool)"/>, dazu die Wiesenfläche der Säule an der Weltstelle
    /// (<paramref name="wx"/>, <paramref name="wz"/>) als <see cref="PatchFactor"/> × <see cref="Patch"/>. Bleibt unter 2²⁴, also in einer
    /// float-Ecke genau.
    /// </summary>
    public static float Code(byte[] data, int x, int z, bool leaves, int wx, int wz)
    {
        // Teil 29: am Boden mit Laubstreu steht statt der Wiesenfläche die Streu (Stufe 32 bis 63), Laub selbst behält die Wiesenfläche
        int litter = leaves || data.Length < Size ? 0 : data[2 * WorldConstants.ChunkSize * WorldConstants.ChunkSize + z * WorldConstants.ChunkSize + x];
        // Teil 30: Laub trägt statt der Wiesenfläche den Ton seines Baums (gleiche Stufen 1 bis 31), wo einer bekannt ist
        int tone = leaves && data.Length >= Size ? data[3 * WorldConstants.ChunkSize * WorldConstants.ChunkSize + z * WorldConstants.ChunkSize + x] : 0;
        int level = litter >= LitterMin ? LitterLevel + (int)System.Math.Round(litter / 255.0 * 31) : tone > 0 ? tone : litter > 0 ? 16 + (int)System.Math.Round((Patch(wx, wz) - 16) * (1 - litter / (double)LitterMin)) : Patch(wx, wz);
        return Code(data, x, z, leaves) + PatchFactor * level;
    }

    /// <summary>Teil 29: Laubstreu je Säule 0..1.</summary>
    public static double Litter(byte[] data, int x, int z) =>
        data.Length < Size ? 0 : data[2 * WorldConstants.ChunkSize * WorldConstants.ChunkSize + z * WorldConstants.ChunkSize + x] / 255.0;

    /// <summary>Teil 29: erste Stufe der Laubstreu in der Kennung (32 = keine, 63 = volle Streu); darunter die Wiesenfläche.</summary>
    public const int LitterLevel = 32;

    /// <summary>Teil 29: weniger Streu als das (von 255) zählt nicht, dort bleibt die Wiesenfläche; je näher daran, desto mehr verliert sie ihren Ton, denn die Streu hat keinen.</summary>
    public const int LitterMin = 8;

    /// <summary>Teil 19: Stelle der Wiesenfläche in der Kennung; 0 heißt „keine Angabe“.</summary>
    public const int PatchFactor = 131072;

    /// <summary>Teil 19: Wiesenfläche 1 (satter, dunkler) bis 31 (trockener, heller), 16 neutral; Flecken von etwa 20 bis 60 Blöcken.</summary>
    public static int Patch(int wx, int wz)
    {
        double n = PatchNoise.Noise(wx / 40.0, wz / 40.0) * 0.65 + PatchNoise.Noise(wx / 14.0 + 31.7, wz / 14.0 + 17.3) * 0.35;
        return System.Math.Clamp((int)System.Math.Round(16 + n * 3.6 * 15), 1, 31);
    }

    private static readonly PerlinNoise PatchNoise = new(0x5EAD0F1E);
}
