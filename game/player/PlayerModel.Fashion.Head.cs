using System;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Players;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>Moderne Kleidung an Kopf, Gesicht und Schultern der Figur (<see cref="EpochClothes"/>), in den Maßen des Kopfes (y 1,475 bis 1,845).</summary>
internal static partial class PlayerShapes
{
    private static void FashionHat(Builder b, Garb g, Cloth main, Cloth second, Cloth trim)
    {
        switch (g.Look)
        {
            case Fashion.BallCap:
            {
                var dome = Dome(Hug(1.764f, 0.2095f, 0.2005f, 0.2075f), 1.942f, 2.45f);
                b.Round(main, dome);
                foreach (bool across in (bool[])[false, true]) Ridge(b, dome, 0.0026f, 0.0022f, main.Color.Darkened(0.22f), 0.4f, across);
                var band = Hug(0, 0.211f, 0.202f, 0.209f);
                b.Round(main.Dark(0.1f), band.AtHeight(1.759f), band.AtHeight(1.775f));
                // der Schirm: vorn gewölbt, an den Seiten tiefer
                var brim = new Vector3[4][];
                (float Y, float Out, float Lift)[] layers = [(-0.007f, 0, 0), (0, 0.003f, 0), (0.003f, 0.001f, 0), (0.006f, -0.006f, 0)];
                for (int i = 0; i < 4; i++)
                {
                    var (dy, grow, _) = layers[i];
                    const int n = 9;
                    var row = new Vector3[n * 2];
                    for (int k = 0; k < n; k++)
                    {
                        float t = k / (n - 1f) * 2 - 1, x = t * 0.168f, bend = -t * t * 0.03f, reach = 0.325f - MathF.Pow(MathF.Abs(t), 2.6f) * 0.115f + grow;
                        row[k] = new Vector3(x * (1 + grow), 1.77f + dy + bend - 0.012f, -reach);
                        row[2 * n - 1 - k] = new Vector3(x * 0.98f, 1.77f + dy + bend * 0.75f, -0.16f);
                    }
                    brim[i] = row;
                }
                b.Loft(brim, main.Dark(0.12f));
                b.Drop(trim, (1.79f, -0.042f, 0.042f, -0.2055f, -0.18f), (1.845f, -0.036f, 0.036f, -0.1955f, -0.17f)); // Aufnäher
                b.Drop(main.Dark(0.3f), (1.8f, -0.022f, 0.022f, -0.2075f, -0.18f), (1.816f, -0.008f, 0.008f, -0.2045f, -0.18f), (1.832f, -0.022f, 0.022f, -0.2015f, -0.17f));
                b.Round(main.Dark(0.2f), Circle(1.939f, 0.013f), Circle(1.948f, 0.009f));
                b.Drop(second.Dark(0.5f), (1.772f, -0.045f, 0.045f, 0.19f, 0.2105f), (1.806f, -0.034f, 0.034f, 0.19f, 0.2075f)); // Öffnung mit Verstellriemen
                b.Mid(0.052f, 1.762f, 1.775f, 0.19f, 0.2135f, main.Dark(0.18f));
                b.Mid(0.008f, 1.76f, 1.777f, 0.2f, 0.2155f, new Cloth(new Color(0.75f, 0.76f, 0.78f), 0.1f));
                break;
            }
            case Fashion.Beanie:
            {
                var wool = Knitted(main);
                var dome = Dome(Hug(1.765f, 0.2165f, 0.2085f, 0.2135f), 1.985f, 2.15f, 6);
                b.Round(wool, dome);
                var cuff = Hug(0, 0.2255f, 0.2185f, 0.2225f);
                b.Round(Knitted(main.Dark(0.08f)), cuff.Grow(-0.004f).AtHeight(1.728f), cuff.AtHeight(1.736f), cuff.AtHeight(1.79f), cuff.Grow(-0.006f).AtHeight(1.8f));
                foreach (float u in Spread(cuff, 34)) b.Rib(u, 0.0045f, 0.0022f, 0.005f, main.Color.Lightened(0.05f), 0.8f, FigurePattern.None, cuff.AtHeight(1.737f), cuff.AtHeight(1.789f));
                b.Box(0.05f, 0.092f, 1.75f, 1.777f, -0.2225f, -0.2f, trim); // Webetikett
                b.Box(0.056f, 0.086f, 1.76f, 1.767f, -0.2235f, -0.2f, main.Dark(0.3f));
                break;
            }
            case Fashion.HardHat:
            {
                var dome = Dome(Hug(1.782f, 0.226f, 0.2185f, 0.2245f), 1.982f, 2.6f);
                b.Round(main, dome);
                Ridge(b, dome, 0.022f, 0.011f, main.Color, main.Grain); // drei Rippen über den Scheitel
                Ridge(b, dome, 0.0085f, 0.0165f, main.Color.Lightened(0.05f), main.Grain);
                foreach (float x in (float[])[-0.075f, 0.075f])
                {
                    float y = HeightAt(dome, 0.075f);
                    b.Drop(main.Light(0.03f), (y - 0.05f, x - 0.008f, x + 0.008f, -0.155f, 0.155f), (y + 0.004f, x - 0.007f, x + 0.007f, -0.105f, 0.105f));
                }
                b.Round(main.Dark(0.06f), new Ring(1.772f, 0.241f, 0.236f, 0.243f, 0.1f), new Ring(1.779f, 0.245f, 0.241f, 0.247f, 0.1f), new Ring(1.788f, 0.229f, 0.222f, 0.228f, 0.09f)); // Regenrinne
                b.Drop(main, (1.757f, -0.12f, 0.12f, -0.298f, -0.2f), (1.765f, -0.152f, 0.152f, -0.29f, -0.18f), (1.788f, -0.168f, 0.168f, -0.226f, -0.17f)); // Schirm
                var lining = Hug(0, 0.212f, 0.2035f, 0.2115f);
                b.Round(second, lining.AtHeight(1.744f), lining.AtHeight(1.776f)); // Kopfband
                b.Mid(0.05f, 1.722f, 1.768f, 0.198f, 0.229f, second); // Drehrad am Hinterkopf
                b.Mid(0.02f, 1.73f, 1.762f, 0.22f, 0.241f, second.Light(0.18f));
                foreach (int s in (int[])[-1, 1]) b.Drop(trim, s > 0 ? (1.8f, 0.2f, 0.2315f, -0.05f, 0.05f) : (1.8f, -0.2315f, -0.2f, -0.05f, 0.05f), s > 0 ? (1.83f, 0.19f, 0.2275f, -0.044f, 0.044f) : (1.83f, -0.2275f, -0.19f, -0.044f, 0.044f));
                b.Drop(trim, (1.812f, -0.03f, 0.03f, -0.2265f, -0.2f), (1.85f, -0.026f, 0.026f, -0.2195f, -0.19f));
                break;
            }
            case Fashion.EarDefenders:
            {
                var steel = trim.Dark(0.1f);
                float[] bow = [-1, -0.94f, -0.72f, -0.38f, 0, 0.38f, 0.72f, 0.94f, 1];
                b.Stalk(second, Array.ConvertAll(bow, t => (new Vector3(t * 0.24f, 1.7f + 0.245f * MathF.Pow(1 - MathF.Pow(MathF.Abs(t), 2.6f), 0.62f), 0.002f), 0.011f)));
                float[] pad = [-0.55f, -0.3f, 0, 0.3f, 0.55f];
                b.Stalk(main.Dark(0.1f), Array.ConvertAll(pad, t => (new Vector3(t * 0.24f, 1.7f + 0.25f * MathF.Pow(1 - MathF.Pow(MathF.Abs(t), 2.6f), 0.62f), 0.002f), 0.0165f))); // Polster oben
                foreach (int s in (int[])[-1, 1])
                {
                    void Cup(Cloth c, float x0, float x1, float r, float ry)
                    {
                        var rings = new Vector3[2][];
                        for (int i = 0; i < 2; i++)
                        {
                            rings[i] = new Vector3[8];
                            for (int k = 0; k < 8; k++)
                            {
                                float a = (k + 0.5f) * MathF.PI / 4, y = 1.652f + MathF.Cos(a) * ry * 1.08f, z = 0.004f + MathF.Sin(a) * r * 1.08f;
                                rings[i][k] = new Vector3(s * (i == 0 ? x0 : x1), y, z);
                            }
                        }
                        // die Schichten laufen von unten nach oben wie bei jedem anderen Körper: links gespiegelt
                        if (s < 0) foreach (var ring in rings) Array.Reverse(ring);
                        b.Loft(rings, c);
                    }
                    Cup(second, 0.202f, 0.224f, 0.053f, 0.066f); // Dichtung
                    Cup(main, 0.222f, 0.252f, 0.05f, 0.062f);
                    Cup(main.Light(0.08f), 0.25f, 0.262f, 0.036f, 0.046f);
                    b.Side(s, 0.244f, 0.2665f, 1.647f, 1.657f, -0.018f, 0.026f, second);
                    b.Side(s, 0.236f, 0.246f, 1.66f, 1.755f, -0.006f, 0.01f, steel); // Bügel
                }
                break;
            }
        }
    }

    private static void FashionFace(Builder b, Garb g, Cloth main, Cloth second, Cloth trim)
    {
        switch (g.Look)
        {
            case Fashion.Sunglasses:
                foreach (int s in (int[])[-1, 1])
                {
                    void Pane(Cloth c, float grow, float z) => b.Drop(c, Array.ConvertAll(new (float Y, float X0, float X1)[] { (1.622f - grow, 0.052f, 0.114f), (1.634f, 0.036f - grow, 0.13f + grow), (1.688f, 0.028f - grow, 0.142f + grow), (1.698f + grow, 0.03f - grow, 0.142f + grow) },
                        r => s > 0 ? (r.Y, r.X0, r.X1, -z, -0.2035f) : (r.Y, -r.X1, -r.X0, -z, -0.2035f)));
                    Pane(main, 0.006f, 0.2105f);
                    Pane(second, -0.002f, 0.2125f);
                    b.Drop(second.Light(0.5f), s > 0 ? (1.65f, 0.052f, 0.06f, -0.2132f, -0.205f) : (1.65f, -0.106f, -0.098f, -0.2132f, -0.205f), s > 0 ? (1.688f, 0.074f, 0.086f, -0.2132f, -0.205f) : (1.688f, -0.084f, -0.072f, -0.2132f, -0.205f)); // Spiegelung
                    b.Side(s, 0.14f, 0.2255f, 1.678f, 1.696f, -0.2115f, -0.2025f, main);
                    b.Side(s, 0.2175f, 0.2262f, 1.677f, 1.694f, -0.206f, 0.045f, main);
                    b.Side(s, 0.2175f, 0.2255f, 1.655f, 1.68f, 0.03f, 0.05f, main);
                }
                b.Mid(0.036f, 1.676f, 1.69f, -0.2145f, -0.2065f, main);
                break;
            case Fashion.SafetyGlasses: // ein durchgehendes Glas, das um die Schläfen läuft: Rahmen oben, Schimmer, Seitenschutz
                b.Mid(0.178f, 1.694f, 1.708f, -0.224f, -0.206f, main);
                b.Mid(0.178f, 1.6245f, 1.6285f, -0.2215f, -0.2145f, second.Light(0.3f));
                b.Mid(0.0045f, 1.6285f, 1.664f, -0.2215f, -0.2145f, second.Light(0.3f)); // Nasensteg
                foreach (int s in (int[])[-1, 1])
                {
                    b.Side(s, 0.174f, 0.178f, 1.6285f, 1.694f, -0.2215f, -0.2145f, second.Light(0.3f));
                    foreach (var (x, w) in new (float, float)[] { (0.052f, 0.009f), (0.068f, 0.004f), (0.13f, 0.006f) })
                        b.Drop(second.Light(0.55f), s > 0 ? (1.634f, x - 0.014f, x - 0.014f + w, -0.2205f, -0.2155f) : (1.634f, -x - 0.014f, -x - 0.014f + w, -0.2205f, -0.2155f), s > 0 ? (1.69f, x + 0.012f, x + 0.012f + w, -0.2205f, -0.2155f) : (1.69f, -x + 0.012f, -x + 0.012f + w, -0.2205f, -0.2155f));
                    b.Side(s, 0.178f, 0.2275f, 1.692f, 1.708f, -0.2195f, -0.2025f, main);
                    b.Side(s, 0.2185f, 0.2275f, 1.64f, 1.708f, -0.2055f, -0.13f, main); // Seitenschutz
                    b.Side(s, 0.2225f, 0.2292f, 1.652f, 1.69f, -0.195f, -0.145f, second);
                    b.Side(s, 0.2185f, 0.2265f, 1.682f, 1.7f, -0.13f, 0.045f, trim);
                    b.Side(s, 0.2185f, 0.2258f, 1.655f, 1.684f, 0.03f, 0.05f, trim);
                }
                break;
            case Fashion.DustMask:
                b.Drop(main, (1.494f, -0.07f, 0.07f, -0.218f, -0.12f), (1.514f, -0.112f, 0.112f, -0.238f, -0.12f), (1.555f, -0.126f, 0.126f, -0.254f, -0.14f), (1.602f, -0.104f, 0.104f, -0.25f, -0.17f), (1.642f, -0.044f, 0.044f, -0.234f, -0.18f));
                foreach (var (y, w, z) in new (float, float, float)[] { (1.53f, 0.12f, 0.2465f), (1.587f, 0.114f, 0.2535f) }) b.Mid(w, y, y + 0.004f, -z, -0.15f, main.Dark(0.14f)); // Prägung
                b.Drop(trim, (1.622f, -0.046f, 0.046f, -0.2445f, -0.19f), (1.633f, -0.042f, 0.042f, -0.24f, -0.19f)); // Nasenbügel
                Lens(b, new Vector3(0, 1.553f, 0), 0.03f, -0.2665f, -0.24f, second);
                foreach (float y in (float[])[1.54f, 1.552f, 1.564f]) b.Mid(0.02f, y - 0.0022f, y + 0.0022f, -0.2685f, -0.25f, second.Dark(0.45f)); // Ausatemventil
                foreach (var (y0, y1, ear, back) in new (float, float, float, float)[] { (1.57f, 1.63f, 0.2195f, 0.2045f), (1.522f, 1.53f, 0.189f, 0.179f) }) // zwei Gummis: über Ohr und Haar, um den Nacken
                {
                    foreach (int s in (int[])[-1, 1])
                    {
                        b.Side(s, 0.1f, 0.189f, y0, y0 + 0.009f, -0.207f, -0.17f, second);
                        // von der Wange über das Ohr in den Nacken, immer dicht am Kopf
                        (float X, float Y, float Z)[] path = [(0.189f, y0, -0.18f), (0.189f, y0 * 0.86f + y1 * 0.14f, -0.1f), (ear, y0 * 0.6f + y1 * 0.4f, -0.035f), (ear, y0 * 0.4f + y1 * 0.6f, 0.04f), (0.0105f + back, y1, back - 0.004f)];
                        for (int i = 0; i + 1 < path.Length; i++)
                        {
                            var (q, r) = (path[i], path[i + 1]);
                            Vector3[] Ring(float up) => s > 0
                                ? [new(q.X - 0.012f, q.Y + up, q.Z), new(q.X, q.Y + up, q.Z), new(r.X, r.Y + up, r.Z), new(r.X - 0.012f, r.Y + up, r.Z)]
                                : [new(-q.X, q.Y + up, q.Z), new(-q.X + 0.012f, q.Y + up, q.Z), new(-r.X + 0.012f, r.Y + up, r.Z), new(-r.X, r.Y + up, r.Z)];
                            b.Loft([Ring(0), Ring(0.009f)], second);
                        }
                    }
                    b.Mid(back + 0.0105f, y1, y1 + 0.009f, back - 0.012f, back, second);
                }
                break;
        }
    }

    // ---------------- Schulter ----------------

    private static void FashionShoulder(Builder b, Frame f, Outfit o, Garb g, Cloth main, Cloth second, Cloth trim)
    {
        var tape = new Tape(b, f);
        if (g.Look == Fashion.Tie)
        {
            var coat = Core.Content.Wardrobe.Info(o.Coat);
            bool inside = coat?.Look == Fashion.Blazer && !Encased(o); // im Ausschnitt des Sakkos, der untere Teil steckt darin
            if (o.Coat != 0 && !inside && coat?.Has(Trimming.Open) != true) return; // unter der geschlossenen Jacke sieht man sie nicht
            float inner = f.ChestDeep + TorsoThick(o.Shirt) + 0.006f;
            float Z(float y) => inside ? inner : MathF.Max(tape.Fore(-0.03f, 0.03f, y - 0.03f, y + 0.03f), inner - 0.006f) + 0.004f;
            float knot = Z(1.41f);
            b.Drop(main.Light(0.04f), (1.376f, -0.016f, 0.016f, -(knot + 0.013f), -(knot - 0.012f)), (1.412f, -0.027f, 0.027f, -(knot + 0.014f), -(knot - 0.012f)), (1.424f, -0.024f, 0.024f, -(knot + 0.008f), -(knot - 0.012f)));
            float low = inside ? 1.12f : 0.95f;
            float[] ys = inside ? [low, 1.25f, 1.38f] : [low, low + 0.05f, 1.1f, 1.13f, 1.25f, 1.38f];
            float W(float y) => y <= low && !inside ? 0.003f : 0.018f + (1.38f - y) * 0.062f;
            float top = 0;
            for (int i = 0; i < ys.Length; i++) top = MathF.Max(top, Z(ys[i]));
            float At(float y) => inside ? inner + 0.003f : y > 1.12f ? MathF.Max(Z(1.25f), Z(1.32f)) + 0.003f : MathF.Max(Z(1.0f), Z(1.08f)) + 0.003f + (y > 1.09f ? 0.01f : 0);
            b.Drop(main, Array.ConvertAll(ys, y => (y, -W(y), W(y), -(At(y) + 0.004f), -(At(y) - 0.008f))));
            for (float y = low + (inside ? 0.02f : 0.075f); y < 1.36f; y += 0.052f) // Schrägstreifen
            {
                float w = W(y) * 0.97f, z = At(y) + 0.0052f, z2 = At(y + 0.022f) + 0.0052f;
                if (!inside && y is > 1.07f and < 1.135f) continue;
                b.Loft([[new(-w, y, -z), new(w, y + 0.022f, -z2), new(w, y + 0.022f, -(z2 - 0.006f)), new(-w, y, -(z - 0.006f))],
                    [new(-w, y + 0.011f, -z), new(w, y + 0.033f, -z2), new(w, y + 0.033f, -(z2 - 0.006f)), new(-w, y + 0.011f, -(z - 0.006f))]], second.Light(0.35f));
            }
            return;
        }
        // Warnweste: über alles gezogen, vorn offen im V, zwei Leuchtstreifen rundum und zwei über die Schultern
        float over = MathF.Max(0.012f, TorsoOver(o));
        float half = f.Chest + over + 0.007f, front = MathF.Max(tape.Fore(-f.Chest, f.Chest, 0.95f, 1.36f), f.ChestDeep + over) + 0.007f, back = MathF.Max(tape.Rear(-f.Chest, f.Chest, 0.95f, 1.36f), f.ChestDeep + over) + 0.007f;
        float hipFront = MathF.Max(front, tape.Fore(-f.Hip, f.Hip, 0.8f, 0.92f) + 0.005f), hipBack = MathF.Max(back, tape.Rear(-f.Hip, f.Hip, 0.8f, 0.92f) + 0.005f), wide = MathF.Max(half, tape.Wide(0.8f, 0.92f) + 0.005f);
        const float hem = 0.8f;
        b.Drop(main, (hem, -wide, wide, -0.004f, hipBack), (0.93f, -wide + 0.002f, wide - 0.002f, -0.004f, hipBack), (1.0f, -half, half, -0.004f, back), (1.388f, -half, half, -0.004f, back));
        foreach (int s in (int[])[-1, 1])
        {
            (float, float, float, float, float) Row(float y, float x0, float x1, float z0, float z1) => s > 0 ? (y, x0, x1, z0, z1) : (y, -x1, -x0, z0, z1);
            b.Drop(main, Row(hem, 0.0022f, wide, -hipFront, 0), Row(0.93f, 0.0022f, wide - 0.002f, -hipFront, 0), Row(1.0f, 0.0022f, half, -front, 0), Row(1.18f, 0.003f, half, -front, 0), Row(1.388f, 0.078f, half, -front, 0));
            b.Drop(trim, Row(1.18f, 0.001f, 0.013f, -(front + 0.0022f), -front + 0.01f), Row(1.39f, 0.074f, 0.088f, -(front + 0.0022f), -front + 0.01f)); // Einfassung am Ausschnitt
            b.Drop(trim, Row(hem, -0.0005f, 0.009f, -(hipFront + 0.0018f), -hipFront + 0.01f), Row(0.93f, -0.0005f, 0.009f, -(hipFront + 0.0018f), -hipFront + 0.01f), Row(1.0f, -0.0005f, 0.009f, -(front + 0.0018f), -front + 0.01f),
                Row(1.185f, 0.001f, 0.0105f, -(front + 0.0018f), -front + 0.01f));
            float top = 1.456f + over * 0.9f;
            b.Drop(main, Row(1.378f, 0.078f, half, -front, back), Row(1.43f, 0.085f, half + 0.004f, -front + 0.006f, back - 0.006f), Row(top, 0.09f, f.Yoke - 0.03f + over, -(front - 0.05f), back - 0.05f));
            // die Streifen über die Schulter, vorn und hinten
            float a = f.Chest * 0.56f;
            foreach (int way in (int[])[-1, 1])
            {
                float z = way < 0 ? front : back;
                (float, float, float, float, float) Bar(float y, float d) => way < 0 ? Row(y, a, a + 0.044f, -(d + 0.0022f), -d + 0.01f) : Row(y, a, a + 0.044f, d - 0.01f, d + 0.0022f);
                b.Drop(second, Bar(1.17f, z), Bar(1.38f, z));
                b.Drop(second, Bar(1.379f, z + 0.0004f), Bar(1.43f, z - 0.005f), Bar(top + 0.002f, z - 0.05f));
            }
            b.Side(s, a, a + 0.044f, top - 0.006f, top + 0.0026f, -(front - 0.05f), back - 0.05f, second);
            b.Drop(second.Dark(0.02f), Row(hem + 0.06f, 0.0115f, wide + 0.0022f, -(hipFront + 0.0022f), hipBack + 0.0022f), Row(hem + 0.104f, 0.0115f, wide + 0.0012f, -(hipFront + 0.0022f), hipBack + 0.0022f));
            b.Drop(second, Row(1.118f, 0.0115f, half + 0.0022f, -(front + 0.0022f), back + 0.0022f), Row(1.162f, 0.0115f, half + 0.0022f, -(front + 0.0022f), back + 0.0022f));
            foreach (float y in (float[])[hem + 0.07f, 1.03f, 1.128f]) // Klettverschluss
            {
                float z = y < 0.95f ? hipFront : front;
                if (s > 0) b.Mid(0.02f, y, y + 0.024f, -(z + 0.0042f), -z + 0.006f, trim.Dark(0.12f));
            }
            b.Drop(trim, Row(hem - 0.003f, 0.0005f, wide + 0.0014f, -(hipFront + 0.0014f), hipBack + 0.0014f), Row(hem + 0.009f, 0.0005f, wide + 0.0012f, -(hipFront + 0.0013f), hipBack + 0.0013f));
        }
    }
}
