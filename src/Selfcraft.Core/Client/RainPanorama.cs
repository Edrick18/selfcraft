using Selfcraft.Core.Gen;

namespace Selfcraft.Core.Client;

/// <summary>
/// Der Regen rundum, fertig zum Zeichnen: für <see cref="Azimuths"/> Himmelsrichtungen und <see cref="Rings"/> Entfernungen, wie viel
/// Regen, Schnee und Regenwolke bis dorthin vor dem Auge liegen (aufsummiert, als Trübung). Der Zeichner liest nur noch die Stelle ab, an
/// der sein Blick endet: am Gelände, an der Wolkenunterkante oder ganz draußen. So kostet das Bild fast nichts, gerechnet wird selten.
/// </summary>
public sealed partial class RainPanorama
{
    public const int Azimuths = 256, Rings = 64;

    /// <summary>Näher steht nichts: Dort fallen die Tropfen um die Kamera.</summary>
    public const double Near = 24;

    /// <summary>Trübung je Block bei vollem Regen und in voller Wolke (vorläufig von Claude).</summary>
    public const float Extinction = 0.0024f, CloudExtinction = 0.0030f;

    /// <summary>
    /// Zeilenweise nach Entfernung, je Richtung vier Werte: Trübung durch Niederschlag, deren mittlere Entfernung × Trübung ÷
    /// <see cref="Far"/>, der Teil davon aus Schnee, Trübung durch Regenwolken.
    /// </summary>
    public float[] Values { get; } = new float[Azimuths * Rings * 4];

    /// <summary>So weit reicht die letzte Entfernung.</summary>
    public double Far { get; private set; } = 1024;

    /// <summary>Die stärkste Trübung in irgendeiner Richtung; 0: nichts zu zeichnen.</summary>
    public float Strongest { get; private set; }

    /// <summary>Anteil des Schnees am Niederschlag ringsum, 0..1.</summary>
    public float SnowShare
    {
        get
        {
            float rain = 0, snow = 0;
            for (int i = (Rings - 1) * Azimuths * 4; i < Values.Length; i += 4) (rain, snow) = (rain + Values[i], snow + Values[i + 2]);
            return rain > 0 ? System.Math.Clamp(snow / rain, 0, 1) : 0;
        }
    }

    /// <summary>Entfernung des Rings, gleichmäßig im Verhältnis: nah eng, weit draußen weit.</summary>
    public static double RingDistance(int ring, double far) => Near * System.Math.Pow(far / Near, ring / (double)(Rings - 1));

    /// <summary>Richtung in der Ebene: 0 nach +Z, mit wachsender Zahl gegen +X.</summary>
    public static (double X, double Z) Direction(int azimuth)
    {
        var (sin, cos) = System.Math.SinCos(azimuth * System.Math.Tau / Azimuths);
        return (sin, cos);
    }

    /// <summary>Dichtere und lichtere Stellen im Regen, großflächig und mit dem Wind verschoben; im Mittel etwa 1.</summary>
    private static readonly PerlinNoise Shafts = new(0x51A7);

    private static float Shaft(double x, double z)
    {
        double n = Shafts.Noise(x / 700.0, z / 700.0) * 0.6 + Shafts.Noise(x / 300.0 + 19.3, z / 300.0 + 7.1) * 0.4;
        return 0.5f + Smooth(-0.2f, 0.2f, (float)n);
    }

    private static float Smooth(float from, float to, float v)
    {
        float t = System.Math.Clamp((v - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>
    /// Rechnet neu um (<paramref name="x"/>, <paramref name="z"/>) bis <paramref name="far"/>; hinter <paramref name="sight"/> (Regen und
    /// Schnee am eigenen Ort verkürzen die Sicht) verschwindet der Regen wieder im Dunst. <paramref name="driftX"/> und
    /// <paramref name="driftZ"/>: so weit hat der Wind die Fäden schon verschoben.
    /// </summary>
    public void Build(RainField field, double x, double z, double far, double sight, double driftX = 0, double driftZ = 0)
    {
        Far = far = System.Math.Max(far, Near * 4);
        float strongest = 0;
        bool hazy = sight < far * 0.95;
        for (int a = 0; a < Azimuths; a++)
        {
            var (dx, dz) = Direction(a);
            float rain = 0, moment = 0, snow = 0, cloud = 0;
            double last = Near;
            for (int ring = 0; ring < Rings; ring++)
            {
                double at = RingDistance(ring, far), mid = (at + last) / 2, step = at - last;
                last = at;
                if (step > 0 && field.Any)
                {
                    double px = x + dx * mid, pz = z + dz * mid;
                    var s = field.Sample(px, pz);
                    float d = (float)mid, far1 = 1 - Smooth((float)far * 0.72f, (float)far, d);
                    float seen = hazy ? 1 - Smooth((float)sight * 0.7f, (float)sight * 1.4f, d) : 1;
                    if (s.Rain > 0)
                    {
                        float tau = s.Rain * Extinction * (float)step * Smooth(16, 110, d) * far1 * seen * Shaft(px - driftX, pz - driftZ);
                        rain += tau;
                        moment += tau * (float)(mid / far);
                        snow += tau * s.Snow;
                    }
                    if (s.Cloud > 0) cloud += s.Cloud * CloudExtinction * (float)step * Smooth(80, 500, d) * far1 * seen;
                }
                int i = (ring * Azimuths + a) * 4;
                (Values[i], Values[i + 1], Values[i + 2], Values[i + 3]) = (rain, moment, snow, cloud);
            }
            strongest = System.Math.Max(strongest, System.Math.Max(rain, cloud));
        }
        Strongest = strongest;
        BuildWall(field, x, z);
    }

    /// <summary>Gleitet um den Anteil <paramref name="share"/> auf <paramref name="fresh"/> zu, damit nichts springt.</summary>
    public void Toward(RainPanorama fresh, float share)
    {
        Far = fresh.Far;
        float strongest = 0;
        for (int i = 0; i < Values.Length; i++)
        {
            float v = Values[i] + (fresh.Values[i] - Values[i]) * share;
            Values[i] = v;
            if (i % 4 is 0 or 3 && v > strongest) strongest = v;
        }
        Strongest = strongest < 0.002f ? 0 : strongest;
        WallToward(fresh, share);
    }
}
