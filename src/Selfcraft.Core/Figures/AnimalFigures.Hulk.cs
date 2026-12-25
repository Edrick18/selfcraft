using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Erzrücken: ein Klotz aus dunklem Fels auf vier kurzen Säulenbeinen, vorn höher und wuchtiger als hinten. Auf dem Rücken steht ein Grat aus
    /// rostrotem Eisenerz und mattschwarzer Kohle; der Fels darunter ist gesprungen, aus den Spalten schimmert es schwach und kalt. Der Kopf ist
    /// ein niedriger Keil tief unter einer überhängenden Stirn, vorn trägt er zwei breite, stumpfe Stampffüße.
    /// </summary>
    private static Figure Hulk()
    {
        var b = new FigureBuilder();
        var rock = Coat.Rgb(0x4B4642);
        var dark = Coat.Rgb(0x272423);
        var edge = Coat.Rgb(0x857D74);
        var rust = Coat.Rgb(0x7C402E);

        Spine(b, body: new(0, 0.72f, 0.05f), neck: new(0, 0.98f, -0.55f), head: new(0, 0.68f, -0.62f), jaw: new(0, 0.5f, -0.64f), eyes: new(0, 0.69f, -0.96f),
            ear: new(0.2f, 0.6f, -0.7f), tail: new(-0.02f, 0.94f, 0.44f), tailTip: new(-0.05f, 0.88f, 0.75f));
        LegPivots(b, Joint.FrontLeft, new(0.465f, 0.86f, -0.4f), new(0.465f, 0.47f, -0.59f), new(0.465f, 0.14f, -0.46f));
        LegPivots(b, Joint.BackLeft, new(0.4f, 0.82f, 0.46f), new(0.4f, 0.46f, 0.65f), new(0.4f, 0.12f, 0.5f));
        // Schalen über dem Kern: Buckel, Schulterplatten und der hintere Block (MidRightFoot). Vom Grat hat jeder größere Brocken sein eigenes Gelenk
        FigureBuilder.Both(s =>
        {
            b.Pivot(Of(s, Joint.WingLeft), Joint.Body, s * 0.34f, 0.95f, -0.32f);
            b.Pivot(Of(s, Joint.MidLeft), Joint.Body, s * 0.08f, 1.14f, s < 0 ? -0.18f : -0.49f);
            b.Pivot(Of(s, Joint.MidLeftLower), Joint.Body, s * 0.68f, 0.46f, -0.38f);
        });
        b.Pivot(Joint.MidLeftFoot, Joint.Body, 0.05f, 1.08f, 0.2f);
        b.Pivot(Joint.MidRightFoot, Joint.Body, 0, 0.7f, 0.14f);

        // Fels: matt und fleckig, an den Bruchflächen geschichtet, oben staubig hell, mit wenigen Rissen; unter dem Grat läuft Rost herab
        Vector3 Rock(Vector3 p, Vector3 n)
        {
            float patch = Coat.Noise(p, 3.1f, 12), crack = MathF.Abs(Coat.Noise(p, 2.9f, 17) - 0.5f);
            var c = Coat.Mix(rock, dark, Coat.Step(0.35f, 0.75f, patch) * 0.6f + Coat.Step(0.8f, 0.3f, p.Y) * 0.35f);
            if (n.Y > 0.5f) c = Coat.Mix(c, edge, 0.22f + 0.34f * Coat.Noise(p, 7, 3));
            else
            {
                float layer = p.Y * 11 + 0.9f * p.Z + 2.2f * Coat.Noise(p, 2.5f, 5), strip = Coat.Hash((int)MathF.Floor(layer), 4, 9);
                c = Coat.Mix(c, strip > 0.5f ? edge : dark, 0.6f * MathF.Abs(strip - 0.5f) + (layer - MathF.Floor(layer) < 0.16f ? 0.22f : 0));
            }
            float run = Coat.Step(0.75f, 1.25f, p.Y + 0.35f * (Coat.Noise(p with { Y = p.Y * 0.25f }, 9, 21) - 0.5f));
            c = Coat.Mix(c, rust, run * Coat.Step(0.45f, 0.75f, Coat.Noise(p with { Y = p.Y * 0.3f }, 8, 8)) * 0.55f);
            c = Coat.Mix(c, dark * 0.65f, Coat.Step(0.022f, 0.008f, crack) * Coat.Step(0.4f, 0.55f, Coat.Noise(p, 2.2f, 41)) * 0.8f);
            return Coat.Grain(c, p, 0.1f);
        }
        Paint Tone(float light) => (p, n) => Rock(p, n) * light;
        // Erz wie in den Blöcken der Welt: rostrot mit hellen und dunklen Flecken; Kohle mattschwarz mit wenigen grauen Bruchflächen
        static float Speck(Vector3 p) => Coat.Hash((int)MathF.Floor(p.X * 16), (int)MathF.Floor(p.Y * 16), (int)MathF.Floor(p.Z * 16));
        Vector3 Iron(Vector3 p, Vector3 n)
        {
            float u = Speck(p);
            var c = u < 0.1f ? Coat.Rgb(0x9C5631) : u > 0.86f ? Coat.Rgb(0x3E211C) : Coat.Noise(p, 9, 14) > 0.68f ? Coat.Rgb(0x5E4C46) : rust;
            return Coat.Grain(c * (n.Y > 0.5f ? 1.05f : 0.9f), p, 0.12f);
        }
        Vector3 Coal(Vector3 p, Vector3 n) => Coat.Grain(Speck(p) is var u && u > 0.94f ? Coat.Rgb(0x454954) : Coat.Rgb(0x1A1A1F) * (0.7f + 0.6f * u), p, 0.14f);
        Vector3 Cold(Vector3 p, Vector3 n) => Coat.Mix(Coat.Rgb(0x0C1D23), Coat.Rgb(0x35798A), Coat.Step(0.25f, 0.8f, Coat.Noise(p, 8, 3)));

        // Kern: dunkel, außen herum das kalte Licht, das man nur in den Spalten zwischen den Schalen sieht
        b.Glow = 0.3f;
        b.Beam(Joint.Body, new(0, 0.7f, 0.3f), new(0, 0.87f, -0.6f), 0.97f, 0.19f, 0.28f, Cold);
        b.Beam(Joint.Body, new(0, 1.0f, 0.12f), new(0, 1.12f, -0.6f), 0.74f, 0.12f, 0.1f, Cold);
        b.Glow = 0;
        b.Beam(Joint.Body, new(0, 0.6f, 0.34f), new(0, 0.58f, -0.62f), 0.88f, 0.2f, 0.21f, Tone(0.7f)); // Bauch
        b.Box(Joint.Body, new(0, 0.62f, -0.58f), new(0.66f, 0.44f, 0.34f), Tone(0.75f), 0.2f); // Brust

        // Vordere Schalen, links und rechts verschieden gebrochen: Schulter, schräge Kante, Buckel und ein aufgeworfener Rand am Grat
        FigureBuilder.Both(s =>
        {
            var (half, shoulder) = (Of(s, Joint.WingLeft), Of(s, Joint.MidLeftLower));
            float J(int i) => (Coat.Hash(i, s + 5, 23) - 0.5f) * 2;
            void Slab(int i, Vector3 at, Vector3 size, float light, float pitch, float yaw, float roll) =>
                b.Box(i < 4 ? shoulder : half, new(s * at.X, at.Y + 0.012f * J(i), at.Z + 0.012f * J(i + 9)), size * (1 + 0.03f * J(i + 20)), Tone(light + 0.1f * J(i + 30)), pitch + 0.05f * J(i + 40), s * yaw + 0.05f * J(i + 50), -s * roll);
            Slab(1, new(0.6f, 0.9f, -0.42f), new(0.23f, 0.34f, 0.74f), 0.84f, 0.12f, 0.1f, 0.12f); // Schulter
            Slab(2, new(0.58f, 0.63f, -0.45f), new(0.24f, 0.38f, 0.58f), 1.16f, -0.1f, -0.08f, -0.2f); // und darunter
            Slab(3, new(0.595f, 0.63f, -0.05f), new(0.18f, 0.44f, 0.25f), 0.9f, -0.2f, -0.2f, -0.06f); // Bruchstück an der Flanke
            Slab(4, new(0.53f, 1.07f, -0.56f), new(0.42f, 0.26f, 0.42f), 1.16f, -0.2f, 0.16f, 0.66f); // schräge Kante vorn
            Slab(5, new(0.53f, 1.07f, -0.12f), new(0.42f, 0.27f, 0.4f), 0.82f, 0.1f, -0.1f, 0.74f); // und hinten
            Slab(6, new(0.24f, 1.18f, -0.57f), new(0.42f, 0.32f, 0.42f), 0.92f, -0.26f, 0.05f, 0.12f); // Buckel vorn
            Slab(7, new(0.24f, 1.21f, -0.12f), new(0.42f, 0.32f, 0.42f), 1.12f, 0.16f, -0.06f, 0.16f); // Buckel hinten
            Slab(8, new(0.3f, 1.34f, -0.32f), new(0.17f, 0.2f, 0.42f), 0.78f, 0.05f, 0.14f, 0.45f); // Rand am Grat
        });

        // Hinterer Block, niedriger und schmaler, fällt nach hinten ab
        const Joint Rear = Joint.MidRightFoot;
        b.Beam(Rear, new(0, 0.62f, 0.8f), new(0, 0.7f, 0.11f), 0.92f, 0.22f, 0.25f, Rock);
        b.Box(Rear, new(-0.03f, 0.92f, 0.3f), new(0.6f, 0.24f, 0.4f), Tone(1.12f), 0.24f, 0.06f, 0.03f);
        b.Box(Rear, new(0.04f, 0.79f, 0.68f), new(0.56f, 0.24f, 0.42f), Tone(0.9f), 0.46f, -0.08f, -0.04f);
        b.Box(Rear, new(-0.05f, 0.57f, 0.83f), new(0.62f, 0.32f, 0.16f), Tone(1.02f), 0.24f, 0.06f, 0.05f);
        FigureBuilder.Both(s =>
        {
            b.Box(Rear, new(s * 0.45f, 0.64f, 0.44f), new(0.2f, 0.42f, 0.58f), Tone(s < 0 ? 1.08f : 0.9f), 0.07f, -s * 0.09f, s * 0.08f);
            b.Box(Rear, new(s * 0.36f, 0.83f, 0.41f), new(0.33f, 0.2f, 0.52f), Tone(s < 0 ? 0.88f : 1.12f), 0.24f, -s * 0.11f, -s * 0.7f);
        });

        // Grat: das Eisenerz als schräge Zacken, die Kohle als gedrungene Klötze, abwechselnd bis zum Hinterteil und immer kleiner
        void Crag(Joint joint, Vector3 foot, Vector3 tip, float thick, float turn)
        {
            b.Beam(joint, foot, Vector3.Lerp(foot, tip, 0.6f), thick, thick * 0.52f, thick * 0.48f, Iron, turn);
            b.Beam(joint, Vector3.Lerp(foot, tip, 0.3f), Vector3.Lerp(foot, tip, 0.84f), thick * 0.76f, thick * 0.34f, thick * 0.42f, Iron, turn + 0.2f);
            b.Beam(joint, Vector3.Lerp(foot, tip, 0.6f), tip, thick * 0.46f, thick * 0.2f, thick * 0.3f, Iron, turn + 0.45f);
        }
        void Lump(Joint joint, Vector3 at, Vector3 size, float pitch, float yaw, float roll)
        {
            b.Box(joint, at, size, Coal, pitch, yaw, roll);
            b.Box(joint, at + new Vector3(0.02f, -0.03f, 0.03f), size * new Vector3(1.12f, 0.74f, 0.92f), Coal, pitch * 0.5f, yaw + 0.55f, roll * 0.4f);
        }
        Lump(Joint.WingLeft, new(-0.05f, 1.28f, -0.7f), new(0.27f, 0.27f, 0.23f), -0.2f, 0.3f, 0.12f);
        Crag(Joint.MidRight, new(0.06f, 1.12f, -0.5f), new(0.15f, 1.62f, -0.38f), 0.36f, 0.3f);
        Lump(Joint.WingRight, new(0.19f, 1.4f, -0.2f), new(0.27f, 0.3f, 0.27f), 0.3f, 0.2f, -0.35f);
        Crag(Joint.MidLeft, new(-0.06f, 1.12f, -0.2f), new(-0.14f, 1.74f, 0.06f), 0.42f, -0.35f);
        Lump(Joint.MidLeftFoot, new(0.05f, 1.11f, 0.2f), new(0.32f, 0.34f, 0.28f), 0.4f, 0.2f, -0.12f);
        Crag(Joint.Tail, new(-0.03f, 0.82f, 0.38f), new(0.04f, 1.3f, 0.62f), 0.32f, 0.4f);
        Lump(Joint.TailTip, new(-0.05f, 0.88f, 0.75f), new(0.22f, 0.23f, 0.22f), 0.7f, 0.4f, 0.1f);
        // Nester in Schulter und Flanke, damit man das Erz auch von vorn und von der Seite sieht
        void Nest(Joint joint, Vector3 at, float size, float turn, Paint ore)
        {
            b.Box(joint, at, new Vector3(0.9f, 1, 1.15f) * size, ore, turn, 0.3f, turn * 0.7f);
            b.Box(joint, at + new Vector3(0, -0.45f, 0.75f) * size, new Vector3(0.8f, 0.7f, 0.75f) * size, ore, turn + 0.6f, 0.1f, -turn);
            b.Box(joint, at + new Vector3(0, 0.6f, 0.55f) * size, new Vector3(0.75f, 0.5f, 0.6f) * size, ore, turn - 0.5f, -0.2f, turn);
        }
        Nest(Joint.MidLeftLower, new(-0.66f, 0.86f, -0.6f), 0.19f, 0.3f, Iron);
        Nest(Joint.WingLeft, new(-0.6f, 1.08f, -0.14f), 0.17f, -0.5f, Coal);
        Nest(Joint.WingRight, new(0.6f, 1.1f, -0.55f), 0.18f, 0.5f, Iron);
        Nest(Joint.MidRightLower, new(0.66f, 0.72f, -0.32f), 0.18f, -0.3f, Coal);
        Nest(Rear, new(0.5f, 0.66f, 0.44f), 0.17f, 0.4f, Iron);
        Nest(Rear, new(-0.5f, 0.68f, 0.5f), 0.18f, -0.4f, Iron);

        // Stirn: eine schwere Platte, die weit über den Kopf ragt, vorn gebrochen, an den Seiten hängt sie herab
        b.Beam(Joint.Neck, new(0, 1.09f, -0.5f), new(0, 0.93f, -1.15f), 0.6f, 0.14f, 0.13f, Tone(1.08f));
        FigureBuilder.Both(s =>
        {
            b.Beam(Joint.Neck, new(s * 0.34f, 1.04f, -0.5f), new(s * 0.3f, 0.9f, s < 0 ? -1.1f : -1.04f), 0.36f, 0.13f, 0.12f, Tone(s < 0 ? 0.88f : 1.18f), -s * 0.32f);
            b.Box(Joint.Neck, new(s * 0.42f, 0.77f, -0.85f), new(0.17f, 0.38f, 0.34f), Tone(s < 0 ? 1.05f : 0.88f), 0.14f, s * 0.16f, s * 0.1f);
        });
        b.Box(Joint.Neck, new(-0.06f, 1.13f, -0.84f), new(0.42f, 0.13f, 0.36f), Tone(1.2f), -0.34f, 0.2f, 0.05f);

        // Kopf: niedriger Keil, darin die Augen und unten eine breite Schaufel von Kiefer; unter der Stirn liegt er im Schatten
        Vector3 Face(Vector3 p, Vector3 n) => Rock(p, n) * (0.88f - 0.5f * Coat.Step(0.56f, 0.72f, p.Y));
        b.Beam(Joint.Head, new(0, 0.67f, -0.5f), new(0, 0.64f, -0.95f), 0.6f, 0.15f, 0.14f, Face);
        b.Beam(Joint.Head, new(0, 0.58f, -0.8f), new(0, 0.51f, -1.12f), 0.4f, 0.08f, 0.08f, Face);
        b.Beam(Joint.Jaw, new(0, 0.46f, -0.6f), new(0, 0.42f, -1.07f), 0.48f, 0.055f, 0.06f, Tone(0.7f));
        b.Glow = 1;
        b.Texels = 80;
        FigureBuilder.Both(s => b.Box(Joint.Eyes, new(s * 0.18f, 0.705f, -0.955f), new(0.075f, 0.045f, 0.03f), (p, _) =>
            Coat.Mix(Coat.Rgb(0xDDF6F4), Coat.Rgb(0x6FC3CC), Coat.Step(0.005f, 0.035f, MathF.Abs(MathF.Abs(p.X) - 0.18f))), 0, 0, s * 0.25f));
        b.Texels = 32;
        b.Glow = 0;

        // Beine: Säulen, vorn mit breiten stumpfen Stampffüßen, die Sohle vom Stampfen hell geschlagen
        Vector3 Column(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(Rock(p, n), edge, Coat.Step(0.1f, 0.0f, p.Y + 0.05f * Coat.Noise(p, 14, 2)) * 0.5f);
            return c * 0.9f;
        }
        FigureBuilder.Both(s =>
        {
            Vector3 X(float x, float y, float z) => new(s * x, y, z);
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            b.Beam(up, X(0.465f, 0.95f, -0.38f), X(0.465f, 0.4f, -0.55f), 0.37f, 0.17f, 0.2f, Column);
            b.Beam(low, X(0.465f, 0.54f, -0.55f), X(0.465f, 0.17f, -0.48f), 0.34f, 0.16f, 0.19f, Column);
            b.Beam(foot, X(0.468f, 0.12f, -0.19f), X(0.468f, 0.1f, -0.72f), 0.46f, 0.13f, 0.1f, Column);
            b.Box(foot, X(0.35f, 0.085f, -0.73f), new(0.215f, 0.17f, 0.16f), Column, 0.1f, s * 0.12f); // zwei stumpfe Zehen
            b.Box(foot, X(0.59f, 0.08f, -0.72f), new(0.235f, 0.16f, 0.17f), Column, 0.05f, -s * 0.1f);
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            b.Beam(up, X(0.4f, 0.88f, 0.44f), X(0.4f, 0.4f, 0.61f), 0.31f, 0.16f, 0.15f, Column);
            b.Beam(low, X(0.4f, 0.53f, 0.6f), X(0.4f, 0.175f, 0.53f), 0.285f, 0.15f, 0.14f, Column);
            b.Beam(foot, X(0.4f, 0.08f, 0.69f), X(0.4f, 0.07f, 0.29f), 0.36f, 0.09f, 0.07f, Column);
        });

        return b.Build(new Gait(GaitKind.Hulk) { LegLength = 0.8f, Stride = 0.95f, TailSwing = 0, Strike = StrikeKind.Quake });
    }
}
