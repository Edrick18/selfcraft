namespace Selfcraft.Core.World;

/// <summary>
/// Grobe Klimakarte rund um den Spieler für das Wetter in der Ferne: je Gitterpunkt Jahresmittel, Regen-Klima und Bodenhöhe, alle
/// <see cref="Step"/> Blöcke. Daraus und aus der Uhr rechnet das Spiel selbst, wo es weit weg regnet oder schneit (<c>RainField</c>);
/// die Startzahl der Welt braucht es dazu nicht. Das Gitter liegt fest in der Welt, so kommt derselbe Punkt immer gleich an.
/// </summary>
public sealed class ClimateMap
{
    /// <summary>Byte je Gitterpunkt: Temperatur wie in <see cref="ColumnClimate"/>, Regen 0..255, Bodenhöhe.</summary>
    public const int PerPoint = 3;

    /// <summary>So viele Punkte je Seite höchstens.</summary>
    public const int MaxSize = 66;

    public ClimateMap(int originX, int originZ, int step, int size, byte[] data)
    {
        if (step <= 0 || size < 2 || size > MaxSize || data.Length != size * size * PerPoint) throw new InvalidDataException("Ungültige Klimakarte");
        (OriginX, OriginZ, Step, Size, Data) = (originX, originZ, step, size, data);
    }

    /// <summary>Welt-x und -z des ersten Punkts.</summary>
    public int OriginX { get; }
    public int OriginZ { get; }

    /// <summary>Blöcke zwischen zwei Punkten.</summary>
    public int Step { get; }

    /// <summary>Punkte je Seite.</summary>
    public int Size { get; }

    /// <summary>Zeilenweise (z außen), <see cref="PerPoint"/> Byte je Punkt.</summary>
    public byte[] Data { get; }

    /// <summary>Mitte der Karte in der Welt.</summary>
    public double CenterX => OriginX + (Size - 1) * Step / 2.0;
    public double CenterZ => OriginZ + (Size - 1) * Step / 2.0;

    /// <summary>Jahresmittel in °C, Regen 0..1 und Bodenhöhe an einem Gitterpunkt.</summary>
    public (double Mean, double Rain, int Height) At(int gx, int gz)
    {
        int i = (gz * Size + gx) * PerPoint;
        double mean = (Data[i] - 1) / 254.0 * (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature) + ColumnClimate.MinTemperature;
        return (mean, Data[i + 1] / 255.0, Data[i + 2]);
    }

    /// <summary>Abstand der Punkte zu einer Weite: höchstens rund 64 Punkte je Seite, nie feiner als 64 Blöcke.</summary>
    public static int StepFor(int reach) => reach <= 2048 ? 64 : reach <= 4096 ? 128 : reach <= 8192 ? 256 : 512;

    /// <summary>Ein Punkt in Bytes, wie <see cref="Data"/> ihn hält.</summary>
    public static (byte Mean, byte Rain, byte Height) Pack(double meanTemperature, double rain255, int height)
    {
        double t = (meanTemperature - ColumnClimate.MinTemperature) / (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature);
        return ((byte)System.Math.Clamp(1 + System.Math.Round(t * 254), 1, 255), (byte)System.Math.Clamp(System.Math.Round(rain255), 0, 255),
            (byte)System.Math.Clamp(height, 0, 255));
    }

    /// <summary>
    /// Die Karte um (<paramref name="x"/>, <paramref name="z"/>), die nach jeder Seite mindestens <paramref name="reach"/> Blöcke reicht (bis auf
    /// einen halben Punktabstand). <paramref name="point"/> nennt je Weltstelle die drei Bytes.
    /// </summary>
    public static ClimateMap Around(int x, int z, int reach, Func<int, int, int, (byte Mean, byte Rain, byte Height)> point)
    {
        int step = StepFor(reach), half = System.Math.Clamp((reach + step - 1) / step, 1, (MaxSize - 1) / 2), size = 2 * half + 1;
        int originX = ((int)System.Math.Floor((x + step / 2.0) / step) - half) * step;
        int originZ = ((int)System.Math.Floor((z + step / 2.0) / step) - half) * step;
        var data = new byte[size * size * PerPoint];
        for (int gz = 0; gz < size; gz++)
        for (int gx = 0; gx < size; gx++)
        {
            var (mean, rain, height) = point(step, originX + gx * step, originZ + gz * step);
            int i = (gz * size + gx) * PerPoint;
            (data[i], data[i + 1], data[i + 2]) = (mean, rain, height);
        }
        return new ClimateMap(originX, originZ, step, size, data);
    }
}
