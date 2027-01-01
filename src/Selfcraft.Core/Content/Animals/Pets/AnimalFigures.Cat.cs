using System.Numerics;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Farbe einer Katze an der ungestreckten Figur. <paramref name="zone"/>: 0 Rumpf, 1 Hals, 2 Kopf, 3 Schnauze, 4 Ohr, 5 Schwanz, 6 Lauf, 7 Pfote;
    /// <paramref name="t"/>: Weg am Schwanz von der Wurzel zur Spitze.
    /// </summary>
    private static Vector3 CatColor(byte breed, bool male, int zone, Vector3 q, Vector3 n, float t)
    {
        static Vector3 C(int hex) => Coat.Rgb(hex);
        float wobble = Coat.Noise(q, 13) - 0.5f, side = MathF.Abs(q.X), y = q.Y + 0.05f * wobble;
        var white = C(0xEFEBE2);

        // Tigerung: Bänder an Rumpf und Läufen, ein M auf der Stirn, Ringe am Schwanz
        float Stripes()
        {
            float wave = zone switch
            {
                5 => MathF.Sin(t * 30),
                6 => MathF.Sin(q.Y * 62 + q.Z * 5),
                2 => q.Y > 0.72f && q.Z < -0.44f ? MathF.Sin(side * 150 + 1.2f) : MathF.Sin((q.Y - q.Z * 0.4f) * 62),
                _ => MathF.Sin(q.Z * 48 + 5 * wobble + 7 * MathF.Max(0, 0.56f - q.Y)),
            };
            return Coat.Step(0.15f, 0.75f, wave);
        }
        Vector3 Tabby(Vector3 ground, Vector3 stripe, Vector3 pale)
        {
            var c = Coat.Mix(ground, stripe, Stripes() * 0.85f);
            if (zone == 0) c = Coat.Mix(Coat.Mix(c, stripe, Coat.Step(0.6f, 0.64f, y) * (side < 0.03f ? 1 : 0.25f)), pale, Coat.Step(0.46f, 0.4f, y));
            return zone switch
            {
                3 => Coat.Mix(ground, pale, 0.85f),
                4 => n.Z < -0.6f ? Coat.Mix(pale, C(0xC79588), 0.5f) : Coat.Mix(ground, stripe, 0.4f),
                5 when t > 0.88f => stripe,
                7 => Coat.Mix(ground, pale, 0.5f),
                2 when y < 0.66f => Coat.Mix(c, pale, 0.7f),
                1 when y < 0.56f => Coat.Mix(c, pale, 0.7f),
                _ => c,
            };
        }
        switch (breed)
        {
            case Breeds.BlackCat: // schwarz, mit weißen Pfoten, weißem Latz und weißer Schnauze
            {
                var black = Coat.Mix(C(male ? 0x1C1A1C : 0x232022), C(0x38343A), 0.5f * Coat.Noise(q, 7, 2));
                return zone switch
                {
                    1 when side < 0.05f && y < 0.56f => white,
                    0 when side < 0.055f && q.Z < -0.27f && y < 0.56f => white,
                    2 when y < 0.645f && side < 0.05f => white,
                    3 => q.Y > 0.672f && side < 0.012f ? black : white,
                    4 => n.Z < -0.6f ? Coat.Mix(black, C(0xB98378), 0.45f) : black,
                    6 when y < 0.16f => white,
                    7 => white,
                    _ => black,
                };
            }
            case Breeds.RedCat:
                return Tabby(C(male ? 0xD28A4C : 0xDB9C62), C(male ? 0xA8592A : 0xB86C38), C(0xF2DFC4));
            case Breeds.CalicoCat: // weiß mit großen schwarzen und roten Flecken
            {
                float a = Coat.Noise(q, 5.2f, male ? 21 : 8), o = Coat.Noise(q, 4.6f, male ? 5 : 33);
                var black = C(0x2A2523);
                var red = C(0xC77C3E);
                var patched = a > 0.57f && y > 0.47f ? black : o > 0.5f && y > 0.47f ? red : white;
                return zone switch
                {
                    2 => y < 0.665f ? white : q.X < -0.008f ? q.Z > -0.58f || q.Y > 0.7f ? red : white : q.X > 0.02f && q.Y > 0.685f ? black : white,
                    3 => white,
                    4 => n.Z < -0.6f ? C(0xD8A698) : q.X < 0 ? red : black,
                    5 => t > 0.9f ? white : MathF.Sin(t * 11) > 0.1f ? black : red,
                    6 => y > 0.3f ? patched : white,
                    7 => white,
                    _ => patched,
                };
            }
            case Breeds.ForestCat: // grau gestromt, mit weißer Krause, weißem Bauch und weißen Läufen
            {
                var grey = C(male ? 0x6D6A6A : 0x827B74);
                var dark = C(0x3A3738);
                var c = Coat.Mix(grey, dark, Stripes() * 0.55f);
                return zone switch
                {
                    0 => y < 0.5f || q.Z < -0.3f && y < 0.58f ? white : Coat.Mix(c, dark, Coat.Step(0.6f, 0.65f, y) * 0.5f),
                    1 => y < 0.64f + 0.3f * (q.Z + 0.35f) ? white : c,
                    2 => y < 0.66f || side < 0.016f && q.Z < -0.5f ? white : c,
                    3 => white,
                    4 => n.Z < -0.6f ? Coat.Mix(white, C(0xC79588), 0.35f) : dark,
                    5 => Coat.Mix(c, dark, 0.35f + 0.5f * Coat.Step(0.7f, 1, t)),
                    6 => y < 0.3f ? white : c,
                    _ => white,
                };
            }
            default:
                return Tabby(C(male ? 0x867560 : 0x93836D), C(male ? 0x3D3329 : 0x4A3E31), C(0xC9B99F));
        }
    }

    /// <summary>
    /// Hauskatzen: langer biegsamer Rumpf, runder Kopf mit kurzer Schnauze, große schräge Augen, spitze Ohren, Schnurrhaare und ein langer beweglicher Schwanz. Getigert, schwarz mit
    /// weißen Pfoten, rot, dreifarbig, und die große langhaarige Waldkatze mit Krause, Pinselohren und buschigem Schwanz. Gebaut ist sie doppelt so groß, wie sie dasteht: So
    /// ist ihr Fell fein genug. <paramref name="collar"/>: nur das Halsband.
    /// </summary>
    private static Figure Cat(byte variant, byte breed, Vector3? collar = null, bool grey = false)
    {
        bool male = variant == Livestock.Male, kitten = Livestock.IsYoung(variant), wood = breed == Breeds.ForestCat;
        var b = new FigureBuilder { Muted = collar is not null };
        float high = kitten ? 0.72f : 0.92f, far = kitten ? 0.72f : 1, w = (kitten ? 0.92f : male ? 1.08f : 1) * (wood ? 1.14f : 1), fat = (kitten ? 0.84f : male ? 1.04f : 1) * (wood ? 1.1f : 1);
        var old = Coat.Rgb(0xCFCBC4);
        Vector3 V(float x, float y, float z) => new(x, y * high, z * far);
        Vector3 Q(Vector3 p) => new(p.X, p.Y / high, p.Z / far);
        float soft = wood ? 1.2f : kitten ? 1 : 0.7f;
        Paint Fur(int zone, Vector3 flow) => (p, n) => Coat.Pelt(CatColor(breed, male, zone, Q(p), n, 0), p, n, flow, soft);
        Paint body = Fur(0, new Vector3(0, -0.4f, 1)), nape = Fur(1, new Vector3(0, -0.7f, 0.8f));

        Vector3[] tail = [new(0, 0.57f, 0.4f), new(0, 0.53f, 0.5f), new(0, 0.45f, 0.58f), new(0, 0.385f, 0.68f), new(0, 0.375f, 0.79f), new(0, 0.425f, 0.88f)];
        Spine(b, body: V(0, 0.5f, 0), neck: V(0, 0.545f, -0.34f), head: V(0, 0.655f, -0.44f), jaw: V(0, 0.64f, -0.5f), eyes: V(0, 0.7f, -0.58f),
            ear: V(0.066f, 0.765f, -0.48f), tail: V(0, 0.57f, 0.4f), tailTip: V(0, 0.45f, 0.58f));
        float ball = kitten ? 0.02f : 0;
        LegPivots(b, Joint.FrontLeft, V(0.082f, 0.44f, -0.27f), V(0.082f, 0.2f, -0.285f), V(0.082f, 0.04f, -0.31f - ball));
        LegPivots(b, Joint.BackLeft, V(0.082f, 0.46f, 0.28f), V(0.082f, 0.19f, 0.375f), V(0.082f, 0.04f, 0.3f - ball));

        // Rumpf: vorn schmal, hinten rund, der Rücken fast gerade
        void B(Joint joint, Vector3 from, Vector3 to, float width, float up, float down, Paint paint) => b.Beam(joint, V(from.X, from.Y, from.Z), V(to.X, to.Y, to.Z), width * w, up * fat, down * fat, paint);
        B(Joint.Body, new(0, 0.5f, 0.42f), new(0, 0.512f, 0.12f), 0.206f, 0.096f, 0.118f, body);
        B(Joint.Body, new(0, 0.508f, 0.24f), new(0, 0.5f, -0.14f), 0.218f, 0.0935f, 0.122f, body);
        B(Joint.Body, new(0, 0.498f, -0.04f), new(0, 0.505f, -0.39f), 0.2f, 0.098f, 0.126f, body);
        float ridge = 0.097f * fat - 0.012f; // das Rückgrat ragt bei jeder Größe gleich weit über die Lende
        b.Beam(Joint.Body, V(0, 0.508f, 0.3f) + new Vector3(0, ridge, 0), V(0, 0.508f, -0.28f) + new Vector3(0, ridge, 0), 0.118f * w, 0.021f, 0.04f, body); // Rückgrat
        B(Joint.Body, new(0, 0.485f, -0.34f), new(0, 0.53f, -0.44f), 0.148f, 0.08f, 0.078f, body); // Brust
        if (wood && !kitten)
            FigureBuilder.Both(x =>
            {
                b.Fringe(Joint.Body, V(x * 0.088f * w, 0.4f, -0.34f), V(x * 0.096f * w, 0.4f, 0.08f), new(0, -1, 0.3f), 0.078f, body, 0.75f);
                b.Fringe(Joint.Body, V(x * 0.096f * w, 0.4f, 0.1f), V(x * 0.086f * w, 0.4f, 0.38f), new(0, -1, 0.3f), 0.078f, body, 0.75f);
            });

        // Hals
        b.Beam(Joint.Neck, V(0, 0.54f, -0.27f), V(0, 0.665f, -0.47f), 0.157f * w, 0.076f * fat, 0.088f * fat, nape);
        if (wood && !kitten)
            FigureBuilder.Both(x =>
            {
                b.Fringe(Joint.Neck, V(x * 0.088f, 0.66f, -0.36f), V(x * 0.084f, 0.49f, -0.41f), new(x * 0.25f, -0.55f, 1), 0.1f, nape, 0.9f);
                b.Fringe(Joint.Neck, V(x * 0.04f, 0.5f, -0.41f), V(x * 0.04f, 0.575f, -0.47f), new(0, -1, -0.1f), 0.12f, nape, 0.95f);
            });

        // Kopf
        float grow = kitten ? 1.34f : male ? 1.08f : 1;
        var about = V(0, 0.655f, -0.44f);
        var middle = new Vector3(0, 0.655f, -0.44f);
        Vector3 H(float x, float y, float z) => about + new Vector3(x, y, z) - middle;
        Vector3 Grown(Vector3 p) => about + (p - about) * grow;
        Vector3 At(Vector3 p) => middle + (p - about) / grow;
        var black = Coat.Rgb(0x141213);
        void Head()
        {
            Vector3 Face(Vector3 p, Vector3 n)
            {
                var a = At(p);
                var c = CatColor(breed, male, 2, a, n, 0);
                float eye = new Vector2((MathF.Abs(a.X) - 0.056f) * 0.8f, a.Y - 0.704f).Length();
                if (a.Z < -0.55f) c = Coat.Mix(c, black, Coat.Step(0.032f, 0.022f, eye) * 0.55f);
                if (grey && a.Z < -0.55f) c = Coat.Mix(c, old, 0.35f);
                return Coat.Pelt(c, p, n, new Vector3(0, -0.2f, 1), soft * 0.8f);
            }
            Vector3 Lip(Vector3 p, Vector3 n) => Coat.Pelt(grey ? Coat.Mix(CatColor(breed, male, 3, At(p), n, 0), old, 0.6f) : CatColor(breed, male, 3, At(p), n, 0), p, n, Vector3.UnitZ, soft * 0.4f);
            b.Beam(Joint.Head, H(0, 0.695f, -0.4f), H(0, 0.695f, -0.585f), 0.19f, 0.06f, 0.068f, Face); // Schädel
            b.Beam(Joint.Head, H(0, 0.754f, -0.42f), H(0, 0.748f, -0.56f), 0.142f, 0.018f, 0.03f, Face); // Scheitel
            b.Beam(Joint.Head, H(0, 0.694f, -0.56f), H(0, 0.668f, -0.625f), 0.042f, 0.014f, 0.03f, Face); // Nasenrücken
            FigureBuilder.Both(x =>
            {
                b.Beam(Joint.Head, H(x * 0.083f, 0.672f, -0.55f), H(x * 0.096f, 0.675f, -0.44f), 0.036f, 0.04f, 0.042f, Face); // Backe
                b.Box(Joint.Head, H(x * 0.0235f, 0.6485f, -0.611f), new Vector3(0.05f, 0.04f, 0.05f), Lip, yaw: x * -0.16f); // Schnurrhaarkissen
                // Ohr: breit und spitz, leicht nach außen
                Vector3 Ear(Vector3 p, Vector3 n) => Coat.Pelt(CatColor(breed, male, 4, At(p), n, 0), p, n, Vector3.UnitY, 0.6f);
                var root = H(x * 0.064f, 0.757f, -0.49f);
                float size = kitten ? 1.05f : 1;
                var joint = Of(x, Joint.EarLeft);
                b.Beam(joint, root + new Vector3(0, -0.01f, 0), root + new Vector3(x * 0.011f, 0.034f, 0.004f) * size, 0.092f * size, 0.014f, 0.014f, Ear, x * -0.42f);
                b.Beam(joint, root + new Vector3(x * 0.009f, 0.027f, 0.003f) * size, root + new Vector3(x * 0.018f, 0.057f, 0.007f) * size, 0.062f * size, 0.0115f, 0.0115f, Ear, x * -0.42f);
                b.Beam(joint, root + new Vector3(x * 0.017f, 0.051f, 0.006f) * size, root + new Vector3(x * 0.023f, 0.077f, 0.01f) * size, 0.032f * size, 0.009f, 0.009f, Ear, x * -0.42f);
                if (wood && !kitten) b.Beam(joint, root + new Vector3(x * 0.022f, 0.071f, 0.009f), root + new Vector3(x * 0.031f, 0.11f, 0.014f), 0.009f, 0.0045f, 0.0045f, Ear); // Pinsel
                // Schnurrhaare
                for (int i = 0; i < 3; i++)
                    b.Beam(Joint.Head, H(x * 0.045f, 0.655f - i * 0.0095f, -0.618f), H(x * (0.136f + 0.008f * i), 0.668f - i * 0.019f, -0.6f), 0.0042f, 0.0021f, 0.0021f, (_, _) => Coat.Rgb(0xE9E6DF));
            });
            b.Box(Joint.Head, H(0, 0.668f, -0.6385f), new Vector3(0.028f, 0.016f, 0.014f), (p, _) => Coat.Grain(Coat.Rgb(breed is Breeds.BlackCat or Breeds.TabbyCat ? 0x6B4340 : 0xC98880), p, 0.08f)); // Nase
            b.Beam(Joint.Jaw, H(0, 0.6285f, -0.5f), H(0, 0.6225f, -0.617f), 0.06f, 0.011f, 0.015f, (p, n) => n.Y > 0.6f ? Coat.Rgb(0xB9605F) : Lip(p, n));
        }
        b.Scaled(about, grow, Head);

        // Augen: groß, mit senkrechtem Schlitz
        b.Texels = 96;
        var iris = Coat.Rgb(kitten ? 0x86A9BE : breed switch { Breeds.BlackCat => 0xE0B93A, Breeds.RedCat => 0xC98E2E, Breeds.CalicoCat => 0x8DB25A, Breeds.ForestCat => 0x9CB86A, _ => 0xA9B14A });
        FigureBuilder.Both(x =>
        {
            var at = Grown(H(x * 0.0565f, 0.705f, -0.5835f));
            b.Box(Joint.Eyes, at, new Vector3(0.045f, 0.036f, 0.011f) * grow, (p, _) =>
            {
                float dx = (p.X - at.X) / grow, dy = (p.Y - at.Y) / grow;
                if (MathF.Abs(dx) < 0.0062f && MathF.Abs(dy) < 0.0155f) return black;
                if (dx is > 0.004f and < 0.012f && dy is > 0.005f and < 0.012f) return Coat.Rgb(0xF4F2EC); // Glanz
                return MathF.Abs(dx) > 0.019f || MathF.Abs(dy) > 0.0155f ? Coat.Mix(iris, black, 0.6f) : Coat.Mix(iris, black, 0.12f * (1 + MathF.Sign(dy)));
            });
        });
        b.Texels = 32;

        // Schwanz
        float[] girth = [0.064f, 0.058f, 0.052f, 0.046f, 0.04f];
        for (int i = 0; i + 1 < tail.Length; i++)
        {
            int step = i;
            Vector3 from = V(tail[i].X, tail[i].Y, tail[i].Z), to = V(tail[i + 1].X, tail[i + 1].Y, tail[i + 1].Z), way = Vector3.Normalize(to - from);
            float size = girth[i] * (wood && !kitten ? 1.9f : wood ? 1.35f : 1) * (kitten ? 0.86f : 1);
            var joint = i < 2 ? Joint.Tail : Joint.TailTip;
            Vector3 Hair(Vector3 p, Vector3 n) => Coat.Pelt(CatColor(breed, male, 5, Q(p), n, (step + System.Math.Clamp(Vector3.Dot(p - from, way) / (to - from).Length(), 0, 1)) / (tail.Length - 1)), p, n, way, soft);
            b.Beam(joint, from - way * size * 0.3f, to + way * size * 0.14f, size * 1.02f, size * 0.5f, size * 0.53f, Hair);
            if (wood && !kitten) b.Fringe(joint, from - new Vector3(0, size * 0.4f, 0), to - new Vector3(0, size * 0.4f, 0), new(0, -1, 0.3f), 0.075f, Hair, 0.85f);
        }

        // Läufe: schlank, mit runden Pfoten
        Vector3 LegCoat(Vector3 p, Vector3 n)
        {
            var q = Q(p);
            return Coat.Mix(Coat.Pelt(CatColor(breed, male, 6, q, n, 0), p, n, -Vector3.UnitY, soft * 0.8f), body(p + new Vector3(0, 0.1f * high, 0), n), Coat.Step(0.38f, 0.46f, q.Y));
        }
        var pawCoat = Fur(7, -Vector3.UnitZ);
        float leg = (male ? 1.06f : 1) * (wood ? 1.2f : 1), paw = (kitten ? 1.08f : 1) * (wood ? 1.16f : 1);
        FigureBuilder.Both(x =>
        {
            Vector3 L(float lx, float y, float z) => V(x * lx * (0.6f + 0.4f * w), y, z);
            void Leg(Joint joint, Vector3 from, Vector3 to, float width, float front, float behind) => b.Beam(joint, from, to, width * leg, front * leg, behind * leg, LegCoat);
            void Paw(Joint foot, float z)
            {
                var at = L(0.082f, 0, z);
                Vector3 P(float px, float y, float dz) => at + new Vector3(px, y, dz) * paw;
                b.Beam(foot, P(0, kitten ? 0.085f : 0.1f, 0.002f), P(0, 0.028f, -0.01f), 0.062f * paw, 0.0285f * paw, 0.029f * paw, LegCoat);
                b.Beam(foot, P(0, 0.0275f, 0.03f), P(0, 0.0275f, -0.055f), 0.076f * paw, 0.0245f * paw, 0.027f * paw, pawCoat);
                foreach (int toe in new[] { -1, 1 })
                    b.Beam(foot, P(toe * 0.019f, 0.018f, -0.035f), P(toe * 0.0195f, 0.018f, -0.07f), 0.034f * paw, 0.0195f * paw, 0.0172f * paw, pawCoat);
            }
            var (up, low, foot) = (Of(x, Joint.FrontLeft), Of(x, Joint.FrontLeftLower), Of(x, Joint.FrontLeftFoot));
            Leg(up, L(0.104f, 0.56f, -0.235f), L(0.097f, 0.35f, -0.29f), 0.052f, 0.05f, 0.064f);
            Leg(up, L(0.087f, 0.42f, -0.275f), L(0.083f, 0.18f, -0.282f), 0.066f, 0.036f, 0.039f);
            Leg(low, L(0.082f, 0.23f, -0.285f), L(0.082f, 0.08f, -0.282f), 0.0515f, 0.028f, 0.0285f);
            Paw(foot, -0.286f);
            (up, low, foot) = (Of(x, Joint.BackLeft), Of(x, Joint.BackLeftLower), Of(x, Joint.BackLeftFoot));
            Leg(up, L(0.102f, 0.54f, 0.335f), L(0.095f, 0.31f, 0.25f), 0.062f, 0.088f, 0.086f);
            Leg(up, L(0.086f, 0.4f, 0.255f), L(0.082f, 0.175f, 0.378f), 0.06f, 0.041f, 0.042f);
            Leg(low, L(0.082f, 0.23f, 0.382f), L(0.082f, 0.08f, 0.342f), 0.05f, 0.027f, 0.027f);
            Paw(foot, 0.334f);
        });

        if (collar is { } band)
        {
            b.Muted = false;
            CollarBand(b, V(0, 0.612f, -0.386f), Vector3.Normalize(V(0, 0.665f, -0.47f) - V(0, 0.54f, -0.27f)), 0.162f * w, 0.083f * fat, 0.096f * fat, 0.03f, band);
        }
        return b.Build(new Gait(GaitKind.Walker) { LegLength = 0.44f * high, Stride = kitten ? 0.52f : 0.69f, RunNeck = -0.22f, TailSwing = 0.1f, TailRun = 0.55f, Droop = 0.5f, Flex = 0.1f, Strike = StrikeKind.Bite, TailEnd = V(tail[^1].X, tail[^1].Y, tail[^1].Z) },
            Livestock.Scale(variant) * Pets.CatScale * (float)(Breeds.Of(EntityKind.Cat, breed)?.Size ?? 1));
    }

    /// <summary>Feldmaus: runder Rumpf, spitzes Gesicht, große dünne Ohren, Knopfaugen und ein nackter Schwanz. Auch sie ist größer gebaut, als sie dasteht.</summary>
    private static Figure Mouse()
    {
        var b = new FigureBuilder();
        Vector3 fur = Coat.Rgb(0x7D6853), dark = Coat.Rgb(0x574636), pale = Coat.Rgb(0xCDBDA4), skin = Coat.Rgb(0xC79A8C);
        Spine(b, body: new(0, 0.3f, 0), neck: new(0, 0.31f, -0.26f), head: new(0, 0.33f, -0.32f), jaw: new(0, 0.29f, -0.42f), eyes: new(0, 0.37f, -0.46f),
            ear: new(0.085f, 0.45f, -0.36f), tail: new(0, 0.24f, 0.33f), tailTip: new(0, 0.1f, 0.6f));
        LegPivots(b, Joint.FrontLeft, new(0.1f, 0.2f, -0.2f), new(0.1f, 0.12f, -0.215f), new(0.1f, 0.03f, -0.24f));
        LegPivots(b, Joint.BackLeft, new(0.11f, 0.24f, 0.2f), new(0.11f, 0.11f, 0.215f), new(0.11f, 0.03f, 0.185f));
        Vector3 Coated(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(Coat.Mix(fur, dark, Coat.Step(0.4f, 0.48f, p.Y) * 0.7f), pale, Coat.Step(0.24f, 0.17f, p.Y)), p, n, new Vector3(0, -0.4f, 1), 1.1f);
        b.Beam(Joint.Body, new(0, 0.3f, 0.31f), new(0, 0.32f, -0.02f), 0.3f, 0.13f, 0.17f, Coated);
        b.Beam(Joint.Body, new(0, 0.31f, 0.2f), new(0, 0.3f, -0.24f), 0.32f, 0.15f, 0.165f, Coated);
        b.Beam(Joint.Body, new(0, 0.28f, 0.36f), new(0, 0.28f, 0.28f), 0.2f, 0.09f, 0.11f, Coated);
        b.Beam(Joint.Neck, new(0, 0.3f, -0.2f), new(0, 0.33f, -0.36f), 0.24f, 0.11f, 0.12f, Coated);
        b.Beam(Joint.Head, new(0, 0.345f, -0.28f), new(0, 0.335f, -0.49f), 0.21f, 0.085f, 0.085f, Coated);
        b.Beam(Joint.Head, new(0, 0.325f, -0.47f), new(0, 0.295f, -0.61f), 0.12f, 0.055f, 0.05f, Coated);
        b.Box(Joint.Head, new(0, 0.305f, -0.622f), new(0.05f, 0.042f, 0.03f), (p, _) => Coat.Grain(skin, p));
        b.Beam(Joint.Jaw, new(0, 0.262f, -0.44f), new(0, 0.25f, -0.565f), 0.08f, 0.016f, 0.02f, (p, n) => Coat.Pelt(pale, p, n, Vector3.UnitZ, 0.5f));
        FigureBuilder.Both(x =>
        {
            var joint = Of(x, Joint.EarLeft);
            Vector3 Ear(Vector3 p, Vector3 n) => n.Z < -0.5f ? Coat.Grain(skin, p) : Coat.Pelt(dark, p, n, Vector3.UnitY, 0.5f);
            b.Box(joint, new(x * 0.11f, 0.475f, -0.35f), new(0.13f, 0.12f, 0.022f), Ear, yaw: x * -0.35f);
            b.Box(joint, new(x * 0.113f, 0.48f, -0.3505f), new(0.09f, 0.155f, 0.012f), Ear, yaw: x * -0.35f);
            for (int i = 0; i < 2; i++) b.Beam(Joint.Head, new(x * 0.055f, 0.3f - i * 0.018f, -0.57f), new(x * 0.18f, 0.325f - i * 0.045f, -0.55f), 0.008f, 0.004f, 0.004f, (_, _) => dark);
            var (up, low, foot) = (Of(x, Joint.FrontLeft), Of(x, Joint.FrontLeftLower), Of(x, Joint.FrontLeftFoot));
            b.Beam(up, new(x * 0.11f, 0.25f, -0.19f), new(x * 0.1f, 0.1f, -0.215f), 0.06f, 0.032f, 0.035f, Coated);
            b.Beam(low, new(x * 0.1f, 0.13f, -0.215f), new(x * 0.1f, 0.03f, -0.215f), 0.04f, 0.02f, 0.021f, (p, _) => Coat.Grain(skin, p));
            b.Beam(foot, new(x * 0.1f, 0.015f, -0.195f), new(x * 0.1f, 0.015f, -0.285f), 0.052f, 0.014f, 0.015f, (p, _) => Coat.Grain(skin, p));
            (up, low, foot) = (Of(x, Joint.BackLeft), Of(x, Joint.BackLeftLower), Of(x, Joint.BackLeftFoot));
            b.Beam(up, new(x * 0.135f, 0.31f, 0.22f), new(x * 0.118f, 0.1f, 0.25f), 0.078f, 0.075f, 0.07f, Coated);
            b.Beam(low, new(x * 0.11f, 0.13f, 0.23f), new(x * 0.11f, 0.032f, 0.205f), 0.042f, 0.021f, 0.0215f, (p, _) => Coat.Grain(skin, p));
            b.Beam(foot, new(x * 0.11f, 0.016f, 0.23f), new(x * 0.11f, 0.016f, 0.125f), 0.056f, 0.0145f, 0.016f, (p, _) => Coat.Grain(skin, p));
        });
        b.Texels = 64;
        FigureBuilder.Both(x => b.Box(Joint.Eyes, new(x * 0.1f, 0.372f, -0.455f), new(0.022f, 0.044f, 0.046f), (p, _) => p.Y > 0.382f && p.Z < -0.452f ? Coat.Rgb(0xE6E2DA) : Coat.Rgb(0x0E0C0C)));
        b.Texels = 32;
        Vector3[] tail = [new(0, 0.25f, 0.32f), new(0, 0.16f, 0.45f), new(0, 0.085f, 0.6f), new(0, 0.07f, 0.78f), new(0, 0.1f, 0.95f)];
        for (int i = 0; i + 1 < tail.Length; i++)
            b.Chain(i < 2 ? Joint.Tail : Joint.TailTip, [tail[i], tail[i + 1]], [0.046f - 0.008f * i], (p, _) => Coat.Grain(Coat.Mix(skin, dark, 0.3f), p, 0.2f));
        return b.Build(new Gait(GaitKind.Walker) { LegLength = 0.22f, Stride = 0.28f, RunNeck = -0.05f, TailSwing = 0.14f, TailRun = 0.2f, Droop = -0.5f, Flex = 0.1f, TailEnd = tail[^1] }, Pets.MouseScale);
    }
}
