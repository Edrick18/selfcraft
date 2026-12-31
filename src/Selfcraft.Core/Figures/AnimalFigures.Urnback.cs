using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>Achse der Urne des Urnenkriechers im Stehen: vom Boden hinten unten zur Öffnung vorn oben.</summary>
    private static readonly Vector3 UrnFoot = new(0, 0.32f, 0.4f), UrnWay = Vector3.Normalize(new Vector3(0, 0.62f, -0.78f));

    /// <summary>So weit dreht sich die Urne, bis sie aufrecht steht (Rad).</summary>
    public static readonly float UrnUpright = MathF.PI / 2 - MathF.Asin(UrnWay.Y);

    /// <summary>
    /// Urnenkriecher: Er wohnt in einer alten Tonurne mit Zickzackband und zwei Henkeln, die er auf dem Rücken trägt. Aus der Öffnung schaut ein dunkler, glatter
    /// Kopf, davor zwei ungleiche Scheren (mittlere Gelenke), darunter vier spitze Beine. Zieht er alles ein und kippt die Urne auf, steht da nur ein Krug.
    /// </summary>
    private static Figure Urnback()
    {
        var b = new FigureBuilder();
        var clay = Coat.Rgb(0xA8623C);
        var light = Coat.Rgb(0xCB8B58);
        var glaze = Coat.Rgb(0x2C5563);
        var cream = Coat.Rgb(0xD9C39A);
        var shell = Coat.Rgb(0x43252B);
        var rim = Coat.Rgb(0x8B4A44);

        Spine(b, body: new(0, 0.33f, -0.02f), neck: new(0, 0.42f, -0.16f), head: new(0, 0.44f, -0.24f), jaw: new(0, 0.38f, -0.32f), eyes: new(0, 0.53f, -0.4f),
            ear: new(0.05f, 0.52f, -0.36f), tail: new(0, 0.42f, 0.12f), tailTip: new(0, 0.72f, -0.1f));
        Splayed(b, Joint.FrontLeft, new(0.12f, 0.29f, -0.14f), new(0.9f, -0.42f), 0.18f, 0.4f, 0.32f, 0.01f);
        Splayed(b, Joint.BackLeft, new(0.12f, 0.29f, 0.05f), new(0.86f, 0.5f), 0.18f, 0.39f, 0.33f, 0.01f);
        FigureBuilder.Both(s =>
        {
            b.Pivot(Of(s, Joint.MidLeft), Joint.Body, s * 0.12f, 0.36f, -0.2f);
            b.Pivot(Of(s, Joint.MidLeftLower), Of(s, Joint.MidLeft), s * 0.27f, 0.35f, -0.34f);
            b.Pivot(Of(s, Joint.MidLeftFoot), Of(s, Joint.MidLeftLower), s * 0.2f, 0.3f, -0.52f);
        });

        // Ton: gedrehte Rillen, Zickzackband, Rest der alten Glasur; ein Sprung läuft über den Bauch
        Vector3 Pot(Vector3 p, Vector3 n)
        {
            var from = p - UrnFoot;
            float t = Vector3.Dot(from, UrnWay);
            var across = from - UrnWay * t;
            float around = MathF.Atan2(across.X, Vector3.Dot(across, Vector3.Cross(Vector3.UnitX, UrnWay))) / MathF.Tau; // −½ bis ½
            var c = Coat.Mix(clay, light, 0.6f * Coat.Noise(new Vector3(around * 3, t * 9, 1), 4, 3) + 0.1f * MathF.Sin(t * 150));
            float zig = MathF.Abs(around * 12 - MathF.Floor(around * 12) - 0.5f) * 0.12f;
            if (t is > 0.31f and < 0.43f) c = MathF.Abs(t - 0.34f - zig) < 0.02f ? glaze : cream;
            else if (t is > 0.285f and < 0.31f or > 0.43f and < 0.455f || t > 0.62f) c = Coat.Mix(glaze, Coat.Rgb(0x4E8A92), Coat.Noise(p, 12, 7));
            if (t < 0.29f && MathF.Abs(around - 0.12f - 0.05f * MathF.Sin(t * 37)) < 0.009f) c = Coat.Rgb(0x3A1E14);
            if (Coat.Noise(p, 9, 15) > 0.8f) c = Coat.Mix(c, clay * 0.75f, 0.6f); // abgeplatzt und erdig
            return Coat.Grain(c * (0.93f + 0.07f * n.Y), p, 0.1f);
        }
        void Ring(float from, float to, float radius, float grow = 0)
        {
            Vector3 a = UrnFoot + UrnWay * from, z = UrnFoot + UrnWay * to;
            // Drei verdrehte Vierkante geben einen runden Bauch mit zwölf Kanten
            for (int i = 0; i < 3; i++)
            {
                float w = radius * 1.44f + 0.002f * i;
                b.Beam(Joint.Tail, a + UrnWay * (0.005f * i), z - UrnWay * (0.005f * i), w, w / 2, w / 2, Pot, i * MathF.PI / 6);
            }
        }
        Ring(0, 0.05f, 0.15f);
        Ring(0.04f, 0.13f, 0.2f);
        Ring(0.12f, 0.24f, 0.26f);
        Ring(0.235f, 0.45f, 0.29f);
        Ring(0.44f, 0.54f, 0.25f);
        Ring(0.53f, 0.6f, 0.19f);
        Ring(0.59f, 0.66f, 0.155f);
        Ring(0.655f, 0.7f, 0.2f);
        FigureBuilder.Both(s =>
        {
            Vector3 On(float t, float x) => UrnFoot + UrnWay * t + new Vector3(s * x, 0, 0);
            b.Chain(Joint.Tail, [On(0.62f, 0.13f), On(0.6f, 0.27f), On(0.5f, 0.315f), On(0.42f, 0.27f)], [0.042f, 0.047f, 0.043f], Pot);
        });
        // die dunkle Öffnung
        for (int i = 0; i < 2; i++)
            b.Beam(Joint.Tail, UrnFoot + UrnWay * (0.636f + 0.005f * i), UrnFoot + UrnWay * (0.707f + 0.005f * i), 0.215f, 0.1075f, 0.1075f, (p, _) => Coat.Grain(Coat.Rgb(0x1A0F0D), p, 0.1f), i * MathF.PI / 4);

        // Panzer: dunkel, an den Kanten rötlich
        Vector3 Shell(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(shell, rim, 0.2f + 0.35f * Coat.Step(0.3f, 0.95f, n.Y) + 0.25f * Coat.Noise(p, 11, 4)), p, 0.09f);
        Vector3 Tip(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(rim, Coat.Rgb(0xE0B58E), 0.65f), p, 0.08f);
        b.Beam(Joint.Body, new(0, 0.32f, 0.12f), new(0, 0.32f, -0.24f), 0.27f, 0.085f, 0.075f, Shell);
        b.Beam(Joint.Body, new(0, 0.39f, -0.02f), new(0, 0.4f, -0.21f), 0.21f, 0.06f, 0.05f, Shell);
        b.Beam(Joint.Neck, new(0, 0.44f, -0.12f), new(0, 0.44f, -0.28f), 0.18f, 0.07f, 0.075f, Shell);
        b.Beam(Joint.Head, new(0, 0.45f, -0.23f), new(0, 0.42f, -0.41f), 0.2f, 0.065f, 0.055f, Shell);
        b.Beam(Joint.Head, new(0, 0.5f, -0.25f), new(0, 0.48f, -0.37f), 0.14f, 0.03f, 0.03f, Shell);
        FigureBuilder.Both(s =>
        {
            b.Chain(Of(s, Joint.EarLeft), [new(s * 0.05f, 0.5f, -0.35f), new(s * 0.12f, 0.6f, -0.45f), new(s * 0.16f, 0.6f, -0.62f)], [0.018f, 0.012f], Shell); // Fühler
            b.Beam(Joint.Head, new(s * 0.055f, 0.47f, -0.36f), new(s * 0.07f, 0.55f, -0.395f), 0.036f, 0.018f, 0.018f, Shell); // Augenstiele
            b.Beam(Joint.Jaw, new(s * 0.045f, 0.395f, -0.35f), new(s * 0.015f, 0.35f, -0.44f), 0.035f, 0.014f, 0.014f, Tip); // Mundwerkzeuge
        });
        b.Glow = 1;
        int texels = b.Texels;
        b.Texels = 80;
        FigureBuilder.Both(s => b.Box(Joint.Eyes, new(s * 0.072f, 0.558f, -0.402f), new(0.056f, 0.05f, 0.05f), (p, _) =>
            Coat.Mix(Coat.Rgb(0xFFD0F2), Coat.Rgb(0xD0459B), Coat.Step(0.006f, 0.03f, new Vector2(p.X - s * 0.072f, p.Y - 0.558f).Length()))));
        b.Texels = texels;
        b.Glow = 0;

        // Scheren: rechts die große zum Knacken, links die schmale zum Greifen
        FigureBuilder.Both(s =>
        {
            float k = s > 0 ? 1.3f : 0.85f;
            Vector3 X(float x, float y, float z) => new(s * x, y, z);
            var (up, low, claw) = (Of(s, Joint.MidLeft), Of(s, Joint.MidLeftLower), Of(s, Joint.MidLeftFoot));
            b.Beam(up, X(0.1f, 0.36f, -0.18f), X(0.28f, 0.35f, -0.35f), 0.075f * k, 0.035f * k, 0.035f * k, Shell);
            b.Beam(low, X(0.28f, 0.355f, -0.32f), X(0.205f, 0.31f, -0.52f), 0.085f * k, 0.042f * k, 0.042f * k, Shell);
            Vector3 palm = X(0.19f, 0.3f, -0.56f);
            b.Beam(claw, X(0.21f, 0.305f, -0.49f), palm + new Vector3(0, 0, -0.06f * k), 0.12f * k, 0.06f * k, 0.055f * k, Shell);
            b.Chain(claw, [palm + X(0.035f * k, 0, -0.04f * k), palm + X(0.065f * k, 0, -0.14f * k), palm + X(0.005f, -0.01f, -0.23f * k)], [0.06f * k, 0.036f * k], Tip);
            b.Chain(claw, [palm + X(-0.035f * k, 0.005f, -0.04f * k), palm + X(-0.055f * k, 0.005f, -0.12f * k), palm + X(-0.012f, 0, -0.19f * k)], [0.045f * k, 0.028f * k], Tip);
        });

        // Vier spitze Beine
        FigureBuilder.Both(s =>
        {
            foreach (var (joint, hip, way, high, reach) in new[] { (Joint.FrontLeft, new Vector3(0.12f, 0.29f, -0.14f), new Vector2(0.9f, -0.42f), 0.4f, 0.32f), (Joint.BackLeft, new Vector3(0.12f, 0.29f, 0.05f), new Vector2(0.86f, 0.5f), 0.39f, 0.33f) })
            {
                var d = Vector2.Normalize(way);
                Vector3 On(float r, float y) => new(s * (hip.X + d.X * r), y, hip.Z + d.Y * r);
                b.Beam(Of(s, joint), On(-0.05f, 0.28f), On(0.19f, high + 0.004f), 0.078f, 0.036f, 0.036f, Shell);
                b.Chain(Of(s, joint + 4), [On(0.175f, high + 0.012f), On(0.27f, 0.22f), On(reach, 0.008f)], [0.06f, 0.036f], (p, n) => p.Y < 0.12f ? Tip(p, n) : Shell(p, n));
            }
        });

        return b.Build(new Gait(GaitKind.Urnback) { LegLength = 0.29f, Stride = 0.42f, TailSwing = 0, Strike = StrikeKind.Snip });
    }
}
