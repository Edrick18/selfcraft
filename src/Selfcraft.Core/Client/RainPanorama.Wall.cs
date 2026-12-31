namespace Selfcraft.Core.Client;

/// <summary>
/// Die Wolkenwand einer heranziehenden Front, von weitem gesehen: je Himmelsrichtung und Entfernungsschicht, wie hoch sich die Wolken dort türmen, wie weit
/// weg sie stehen, ob es gewittert und ob es schneit. Drei Schichten hintereinander genügen, damit nahe Türme vor fernen stehen.
/// </summary>
public sealed partial class RainPanorama
{
    public const int WallLayers = 3;

    /// <summary>Je Schicht (nah nach fern) und Richtung vier Werte: Höhe 0..1,5, Entfernung ÷ <see cref="Far"/>, Anteil Gewitter, Anteil Schnee.</summary>
    public float[] Wall { get; } = new float[Azimuths * WallLayers * 4];

    /// <summary>Hier beginnt und endet jede Schicht, als Anteil von <see cref="Far"/>; näher als die erste ist man schon unter der Wolke.</summary>
    private static readonly double[] WallEdges = [0.07, 0.21, 0.47, 0.97];
    private const int WallLooks = 7;

    /// <summary>Mittlere Entfernung einer Schicht als Anteil von <see cref="Far"/>; daran hängt das Muster ihrer Wolken.</summary>
    public static double WallMiddle(int layer) => (WallEdges[layer] + WallEdges[layer + 1]) / 2;

    /// <summary>Wohin sich die Regenwolken ringsum häufen (x, z), Länge 0 bis 1; der Himmel zieht sich von dort her zu.</summary>
    public (float X, float Z) Pull { get; private set; }

    private void BuildWall(RainField field, double x, double z)
    {
        var raw = new float[Wall.Length];
        for (int layer = 0; layer < WallLayers && field.Any; layer++)
        for (int a = 0; a < Azimuths; a++)
        {
            var (dx, dz) = Direction(a);
            float top = 0, sum = 0, far = 0, thunder = 0, snow = 0;
            for (int i = 0; i < WallLooks; i++)
            {
                double at = Far * (WallEdges[layer] + (WallEdges[layer + 1] - WallEdges[layer]) * (i + 0.5) / WallLooks);
                double px = x + dx * at, pz = z + dz * at;
                var (tower, storms) = field.Storm(px, pz);
                if (tower <= 0) continue;
                float w = tower * tower;
                top = System.Math.Max(top, tower);
                (sum, far, thunder, snow) = (sum + w, far + w * (float)(at / Far), thunder + (storms ? w : 0), snow + w * field.Sample(px, pz).Snow);
            }
            if (top <= 0) continue;
            int o = (layer * Azimuths + a) * 4;
            // die übrigen Werte mit der Höhe gewichtet, so mischen sie sich beim Glätten richtig
            (raw[o], raw[o + 1], raw[o + 2], raw[o + 3]) = (top, top * far / sum, top * thunder / sum, top * snow / sum);
        }
        // Über die Nachbarrichtungen geglättet: Eine Wand hat keine senkrechten Kanten
        float[] weights = [0.06f, 0.24f, 0.4f, 0.24f, 0.06f];
        for (int layer = 0; layer < WallLayers; layer++)
        for (int a = 0; a < Azimuths; a++)
        {
            int o = (layer * Azimuths + a) * 4;
            for (int c = 0; c < 4; c++)
            {
                float v = 0;
                for (int k = -2; k <= 2; k++) v += weights[k + 2] * raw[(layer * Azimuths + (a + k + Azimuths) % Azimuths) * 4 + c];
                Wall[o + c] = v;
            }
            if (Wall[o] > 1e-4f) for (int c = 1; c < 4; c++) Wall[o + c] /= Wall[o];
            else Wall[o + 1] = (float)WallMiddle(layer);
        }
        SetPull();
    }

    private void WallToward(RainPanorama fresh, float share)
    {
        for (int o = 0; o < Wall.Length; o += 4)
        {
            float had = Wall[o] * (1 - share), comes = fresh.Wall[o] * share, sum = had + comes;
            for (int c = 1; c < 4; c++) Wall[o + c] = sum > 1e-4f ? (Wall[o + c] * had + fresh.Wall[o + c] * comes) / sum : fresh.Wall[o + c];
            Wall[o] = sum;
        }
        SetPull();
    }

    private void SetPull()
    {
        double sx = 0, sz = 0;
        for (int layer = 0; layer < WallLayers; layer++)
        for (int a = 0; a < Azimuths; a++)
        {
            var (dx, dz) = Direction(a);
            double w = System.Math.Min(1, Wall[(layer * Azimuths + a) * 4]) * (layer == 0 ? 1.4 : layer == 1 ? 1 : 0.5);
            (sx, sz) = (sx + dx * w, sz + dz * w);
        }
        double most = System.Math.Max(Azimuths * 0.5, System.Math.Sqrt(sx * sx + sz * sz)); // eine Front über den halben Horizont zieht voll
        Pull = ((float)(sx / most), (float)(sz / most));
    }
}
