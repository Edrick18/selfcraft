using System.Numerics;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    private enum DogEar { Tipped, Pendant, Drop, Prick, Odd }

    private enum DogTail { Plume, Whip, Sabre, Curl, Brush }

    /// <summary>Körperbau einer Hunderasse, alles im Verhältnis zum gemeinsamen Bauplan (1 = mittlerer Hund).</summary>
    private sealed record DogShape(DogEar Ear, DogTail Tail)
    {
        public float Wide { get; init; } = 1;      // Breite des Rumpfs
        public float Chest { get; init; } = 1;     // Tiefe der Brust
        public float Tuck { get; init; } = 1;      // wie weit der Bauch hochgezogen ist
        public float Neck { get; init; } = 1;
        public float Skull { get; init; } = 1;     // Breite des Schädels
        public float Snout { get; init; } = 1;     // Länge
        public float Muzzle { get; init; } = 1;    // Breite und Tiefe
        public float Flews { get; init; }          // hängende Lefzen
        public float Leg { get; init; } = 1;       // Dicke der Läufe
        public float Paw { get; init; } = 1;
        public float High { get; init; } = 1;      // Höhe der Läufe
        public float Shaggy { get; init; }         // Länge der Fransen; 0: kurzes Fell
        public float EarSize { get; init; } = 1;
        public int Iris { get; init; } = 0x6B4320;
    }

    private static readonly DogShape[] DogShapes =
    [
        new(DogEar.Tipped, DogTail.Plume) { Wide = 0.95f, Neck = 1.06f, Shaggy = 1, Snout = 1.02f, Muzzle = 0.9f, Iris = 0x7A4A22 },
        new(DogEar.Pendant, DogTail.Whip) { Wide = 0.9f, Chest = 1.06f, Tuck = 1.35f, Neck = 0.82f, Skull = 0.94f, Snout = 1.16f, Flews = 1, Leg = 0.94f, High = 1.06f },
        new(DogEar.Drop, DogTail.Sabre) { Wide = 1.24f, Chest = 1.1f, Tuck = 0.6f, Neck = 1.22f, Skull = 1.16f, Snout = 0.92f, Muzzle = 1.22f, Flews = 0.7f, Leg = 1.26f, Paw = 1.18f, Shaggy = 0.35f, EarSize = 1.15f },
        new(DogEar.Prick, DogTail.Curl) { Wide = 1.1f, Neck = 1.2f, Skull = 1.04f, Snout = 0.94f, Leg = 1.08f, Paw = 1.05f, Shaggy = 1.1f, Iris = 0x7FB2D6 },
        new(DogEar.Odd, DogTail.Brush) { Wide = 0.92f, Tuck = 1.1f, Neck = 0.94f, Shaggy = 0.5f, Snout = 1.04f, EarSize = 1.05f },
    ];

    /// <summary>Wo an der Figur eine Farbe gefragt ist.</summary>
    private enum DogPart { Body, Neck, Head, Muzzle, Ear, Tail, Leg, Paw }

    /// <summary>
    /// Zeichnung eines Hunds. <paramref name="q"/>: Ort an der ungestreckten Figur (Kopf und Rumpf ohne den Zuwachs der Jungen), <paramref name="t"/> am Schwanz der Weg
    /// von der Wurzel (0) zur Spitze (1).
    /// </summary>
    private static Vector3 DogColor(byte breed, bool male, bool pup, DogPart part, Vector3 q, Vector3 n, float t)
    {
        float wobble = Coat.Noise(q, 12) - 0.5f, side = MathF.Abs(q.X), y = q.Y + 0.06f * wobble, z = q.Z + 0.06f * wobble;
        static Vector3 C(int hex) => Coat.Rgb(hex);
        var white = C(0xEDE8DD);
        switch (breed)
        {
            case Breeds.HerdDog: // schwarz mit weißer Blesse, weißem Kragen, weißen Vorderläufen und weißer Schwanzspitze; die Hündin dunkelbraun
            {
                var coat = C(male ? 0x1F1D1E : 0x3A2A22);
                var sheen = C(male ? 0x3A3A40 : 0x5B4436);
                coat = Coat.Mix(coat, sheen, 0.5f * Coat.Noise(q, 6, 2));
                return part switch
                {
                    DogPart.Head => side < 0.024f + 0.012f * wobble || y < 0.79f && q.Z < -0.6f ? white : coat,
                    DogPart.Muzzle => side < 0.045f || y < 0.77f ? white : Coat.Mix(white, coat, 0.35f),
                    DogPart.Ear => n.Z < -0.6f ? Coat.Mix(coat, C(0xB98F7C), 0.35f) : coat,
                    DogPart.Neck => z < -0.33f || y < 0.63f ? white : coat,
                    DogPart.Body => y < 0.5f || z < -0.31f ? white : coat,
                    DogPart.Leg => q.Z < 0 ? y < 0.47f ? white : coat : y < 0.17f ? white : Coat.Mix(coat, C(0x6A4630), male ? 0 : 0.25f),
                    DogPart.Paw => white,
                    _ => t > 0.72f + 0.1f * wobble ? white : coat,
                };
            }
            case Breeds.HuntDog: // dreifarbig: schwarzer Sattel, lohfarbene Flanken und Kopf, weiße Brust, Läufe und Schwanzspitze
            {
                var tan = C(male ? 0x9C5E2E : 0xB0713A);
                var black = C(0x26211F);
                tan = Coat.Mix(tan, C(0x7A4522), 0.5f * Coat.Noise(q, 5, 4));
                return part switch
                {
                    DogPart.Head => side < 0.014f && q.Z < -0.6f ? white : y > 0.88f ? Coat.Mix(tan, black, 0.3f) : tan,
                    DogPart.Muzzle => y < 0.78f || side < 0.018f ? white : Coat.Mix(tan, white, 0.2f),
                    DogPart.Ear => Coat.Mix(tan, C(0x6E3D1E), 0.45f),
                    DogPart.Neck => y < 0.66f + 0.2f * (q.Z + 0.5f) ? white : y > 0.76f ? Coat.Mix(black, tan, 0.25f) : tan,
                    DogPart.Body => y < 0.49f || z < -0.38f ? white : y > 0.64f - (male ? 0.05f : 0) && q.Z is > -0.3f and < 0.34f ? black : tan,
                    DogPart.Leg => y < 0.3f || n.X * q.X < 0 && y < 0.42f ? Coat.Noise(q, 26, 7) > 0.74f ? Coat.Mix(white, tan, 0.55f) : white : tan,
                    DogPart.Paw => white,
                    _ => t > 0.66f ? white : Coat.Mix(tan, black, 0.55f * Coat.Step(0.4f, 0.1f, t)),
                };
            }
            case Breeds.GuardDog: // falb mit schwarzer Maske und dunklen Ohren
            {
                var fawn = C(male ? 0xB98F58 : 0xC9A672);
                var pale = C(0xE0CBA4);
                var mask = C(0x2C2522);
                fawn = Coat.Mix(fawn, C(0x93703F), 0.45f * Coat.Noise(q, 5, 1));
                return part switch
                {
                    DogPart.Head => Coat.Mix(fawn, mask, MathF.Max(Coat.Step(-0.585f, -0.66f, z) * Coat.Step(0.9f, 0.85f, y), 0.35f * Coat.Step(0.86f, 0.9f, y) * Coat.Step(0.02f, 0.008f, side))),
                    DogPart.Muzzle => mask,
                    DogPart.Ear => Coat.Mix(mask, fawn, 0.12f),
                    DogPart.Neck => Coat.Mix(fawn, pale, Coat.Step(0.66f, 0.56f, y)),
                    DogPart.Body => Coat.Mix(Coat.Mix(fawn, C(0x7B5C37), 0.45f * Coat.Step(0.66f, 0.76f, y)), pale, Coat.Step(0.53f, 0.43f, y)),
                    DogPart.Leg => Coat.Mix(fawn, pale, Coat.Step(0.34f, 0.1f, y) * 0.8f),
                    DogPart.Paw => pale,
                    _ => Coat.Mix(fawn, mask, Coat.Step(0.7f, 1f, t) * 0.8f),
                };
            }
            case Breeds.SledDog: // grauer Mantel, weiße Maske, Läufe und Unterseite
            {
                var grey = C(male ? 0x4A4C52 : 0x6E6A67);
                var deep = C(male ? 0x2C2D31 : 0x4A4644);
                grey = Coat.Mix(grey, deep, 0.7f * Coat.Noise(q, 7, 3));
                return part switch
                {
                    DogPart.Head => y > 0.872f && side > 0.012f || side > 0.088f && y > 0.83f || y > 0.9f || side < 0.012f && y > 0.86f ? grey : white,
                    DogPart.Muzzle => side < 0.014f && y > 0.8f ? Coat.Mix(white, grey, 0.45f) : white,
                    DogPart.Ear => n.Z < -0.6f ? Coat.Mix(white, C(0xC9A596), 0.35f) : deep,
                    DogPart.Neck => y > 0.68f ? grey : white,
                    DogPart.Body => y > 0.57f ? Coat.Mix(grey, deep, Coat.Step(0.66f, 0.76f, y) * 0.8f) : Coat.Mix(white, grey, Coat.Step(0.5f, 0.57f, y)),
                    DogPart.Leg => y > 0.43f ? grey : white,
                    DogPart.Paw => white,
                    _ => n.Z * (1 - t) > 0.4f || t > 0.8f ? white : Coat.Mix(grey, white, 0.25f * t),
                };
            }
            default: // Mischling: sandbraun, dunkler Rücken, weiße Zehen, ein dunkler Fleck am linken Auge
            {
                var sand = C(male ? 0x9A7248 : 0xA9835A);
                var dark = C(0x54402F);
                var light = C(0xD3BC97);
                sand = Coat.Mix(sand, dark, 0.35f * Coat.Noise(q, 6, 5));
                return part switch
                {
                    DogPart.Head => q.X < -0.02f && new Vector2(q.Z + 0.655f, q.Y - 0.85f).Length() < 0.065f ? dark : Coat.Mix(sand, light, Coat.Step(0.82f, 0.77f, y)),
                    DogPart.Muzzle => Coat.Mix(light, dark, Coat.Step(-0.76f, -0.83f, q.Z) * 0.5f),
                    DogPart.Ear => n.Z < -0.6f ? Coat.Mix(sand, C(0xBF907C), 0.4f) : Coat.Mix(sand, dark, 0.65f),
                    DogPart.Neck => Coat.Mix(Coat.Mix(sand, dark, 0.5f * Coat.Step(0.72f, 0.8f, y)), light, Coat.Step(0.64f, 0.55f, y)),
                    DogPart.Body => side < 0.06f && z < -0.38f && y < 0.62f ? white : Coat.Mix(Coat.Mix(sand, dark, 0.7f * Coat.Step(0.64f, 0.74f, y)), light, Coat.Step(0.52f, 0.43f, y)),
                    DogPart.Leg => Coat.Mix(sand, light, Coat.Step(0.3f, 0.08f, y) * 0.6f),
                    DogPart.Paw => q.Z < 0 ? white : light,
                    _ => Coat.Mix(sand, t > 0.85f ? white : dark, t > 0.85f ? 0.8f : 0.45f),
                };
            }
        }
    }

    /// <summary>
    /// Haushunde, alle nach einem Bauplan, der sich in Brust, Läufen, Ohren und Schwanz deutlich unterscheidet: Hütehund mit Kippohren und buschiger Fahne, hochbeinige Bracke
    /// mit langen Hängeohren und dünner Rute, breiter Hofhund mit dunkler Maske und Lefzen, Schlittenhund mit Stehohren und Ringelrute, Mischling mit einem stehenden und
    /// einem kippenden Ohr. Welpen haben kurze Läufe, dicke Pfoten und große Köpfe; ihre Ohren hängen noch. <paramref name="collar"/>: nur das Halsband, an denselben
    /// Gelenken. <paramref name="grey"/>: Ein alter Hund ist um die Schnauze grau.
    /// </summary>
    private static Figure Dog(byte variant, byte breed, Vector3? collar = null, bool grey = false)
    {
        bool male = variant == Livestock.Male, pup = Livestock.IsYoung(variant);
        var s = DogShapes[breed < DogShapes.Length ? breed : DogShapes.Length - 1];
        var b = new FigureBuilder { Muted = collar is not null };
        float high = (pup ? 0.74f : 1) * s.High, far = pup ? 0.7f : 0.94f, w = s.Wide * (male ? 1.05f : pup ? 0.95f : 0.97f), fat = pup ? 0.84f : male ? 1.03f : 0.98f;
        var old = Coat.Rgb(0xC8C4BC);
        Vector3 V(float x, float y, float z) => new(x, y * high, z * far);
        Vector3 Q(Vector3 p) => new(p.X, p.Y / high, p.Z / far);
        Paint Fur(DogPart part, Vector3 flow, float strength) => (p, n) => Coat.Pelt(DogColor(breed, male, pup, part, Q(p), n, 0), p, n, flow, strength * (s.Shaggy > 0.8f ? 1.15f : 0.8f));
        var body = Fur(DogPart.Body, new Vector3(0, -0.5f, 1), 1);
        var nape = Fur(DogPart.Neck, new Vector3(0, -0.7f, 0.8f), 1.1f);

        Spine(b, body: V(0, 0.59f, 0), neck: V(0, 0.65f, -0.32f), head: V(0, 0.82f, -0.5f), jaw: V(0, 0.795f, -0.57f), eyes: V(0, 0.86f, -0.64f),
            ear: V(0.072f * s.Skull, 0.9f, -0.53f), tail: V(0, 0.68f, 0.4f), tailTip: TailTipAt());
        float ball = pup ? 0.03f : 0;
        LegPivots(b, Joint.FrontLeft, V(0.1f, 0.56f, -0.24f), V(0.1f, 0.24f, -0.255f), V(0.1f, 0.045f, -0.29f - ball));
        LegPivots(b, Joint.BackLeft, V(0.1f, 0.58f, 0.29f), V(0.1f, 0.23f, 0.385f), V(0.1f, 0.045f, 0.315f - ball));
        Vector3 TailTipAt() => V(0, 0, 0) + TailPoint(2);

        // ---------------- Rumpf ----------------
        void B(Joint joint, Vector3 from, Vector3 to, float width, float up, float down, Paint paint) => b.Beam(joint, V(from.X, from.Y, from.Z), V(to.X, to.Y, to.Z), width * w, up * fat, down * fat, paint);
        float belly = 0.135f - 0.03f * (s.Tuck - 1), deep = 0.185f * s.Chest;
        B(Joint.Body, new(0, 0.63f, 0.42f), new(0, 0.648f, 0.13f), 0.225f, 0.075f, 0.12f - 0.02f * (s.Tuck - 1), body); // Kruppe
        B(Joint.Body, new(0, 0.642f, 0.25f), new(0, 0.625f, -0.1f), 0.24f, 0.08f, belly, body); // Lende
        B(Joint.Body, new(0, 0.612f, 0), new(0, 0.625f, -0.37f), 0.268f, 0.108f, deep, body); // Brustkorb
        B(Joint.Body, new(0, 0.705f, -0.06f), new(0, 0.74f, -0.33f), 0.16f, 0.028f, 0.05f, body); // Widerrist
        B(Joint.Body, new(0, 0.575f, -0.31f), new(0, 0.625f, -0.435f), 0.192f, 0.1f, 0.115f * s.Chest, body); // Vorderbrust
        if (s.Shaggy > 0)
            FigureBuilder.Both(x =>
            {
                b.Fringe(Joint.Body, V(x * 0.1f * w, 0.445f, -0.33f), V(x * 0.108f * w, 0.445f, -0.03f), new(0, -1, 0.2f), (pup ? 0.035f : 0.075f) * s.Shaggy, body, 0.65f);
                b.Fringe(Joint.Body, V(x * 0.095f * w, 0.515f, -0.01f), V(x * 0.09f * w, 0.53f, 0.18f), new(0, -1, 0.2f), (pup ? 0.03f : 0.05f) * s.Shaggy, body, 0.55f);
            });

        // ---------------- Hals ----------------
        float thick = s.Neck * (pup ? 0.95f : 1);
        float Apart(float wide) => MathF.Abs(wide - 0.16f) < 0.007f ? 0.168f : MathF.Abs(wide - 0.192f) < 0.007f ? 0.2f : wide; // nie genau so breit wie Widerrist oder Vorderbrust, sonst flimmert es
        b.Beam(Joint.Neck, V(0, 0.65f, -0.25f), V(0, 0.78f, -0.45f), Apart(0.195f * thick) * w, 0.098f * thick, 0.118f * thick, nape);
        b.Beam(Joint.Neck, V(0, 0.735f, -0.39f), V(0, 0.84f, -0.53f), Apart(0.172f * thick) * w, 0.078f * thick, 0.1f * thick, nape);
        if (s.Shaggy > 0.8f && !pup)
            FigureBuilder.Both(x =>
            {
                float side = 0.1f * thick * w;
                b.Fringe(Joint.Neck, V(x * side, 0.79f, -0.35f), V(x * side, 0.6f, -0.42f), new(x * 0.15f, -0.55f, 1), 0.085f * s.Shaggy, nape, 0.85f);
                b.Fringe(Joint.Neck, V(x * 0.05f, 0.575f, -0.4f), V(x * 0.05f, 0.68f, -0.52f), new(0, -1, 0.25f), 0.085f * s.Shaggy, nape, 0.85f);
            });

        // ---------------- Kopf ----------------
        float grow = pup ? 1.34f : male ? 1.07f : 1, snout = (pup ? 0.62f : 1) * s.Snout, wideSkull = 0.164f * s.Skull, mw = 0.088f * s.Muzzle;
        var about = V(0, 0.82f, -0.5f);
        var middle = new Vector3(0, 0.82f, -0.5f);
        Vector3 H(float x, float y, float z) => about + new Vector3(x, y, z) - middle;
        Vector3 Grown(Vector3 p) => about + (p - about) * grow;
        Vector3 At(Vector3 p) => middle + (p - about) / grow;
        var black = Coat.Rgb(0x181413);
        Vector3 Aged(Vector3 c, float much) => grey ? Coat.Mix(c, old, much) : c;
        void Head()
        {
            Vector3 Face(Vector3 p, Vector3 n)
            {
                var a = At(p);
                var c = DogColor(breed, male, pup, DogPart.Head, a, n, 0);
                float eye = new Vector2(a.Z + 0.64f, (a.Y - 0.862f) * 1.2f).Length();
                if (MathF.Abs(a.X) > 0.045f) c = Coat.Mix(c, black, Coat.Step(0.04f, 0.026f, eye) * 0.6f); // dunkler Lidrand
                return Coat.Pelt(Aged(c, 0.45f * Coat.Step(-0.58f, -0.66f, a.Z)), p, n, new Vector3(0, -0.2f, 1), 0.7f);
            }
            Vector3 Nose(Vector3 p, Vector3 n) => Coat.Pelt(Aged(DogColor(breed, male, pup, DogPart.Muzzle, At(p), n, 0), 0.7f), p, n, new Vector3(0, 0.2f, 1), 0.5f);
            float tipZ = -0.655f - 0.13f * snout, tipY = 0.805f - 0.018f * snout;
            b.Beam(Joint.Head, H(0, 0.855f, -0.465f), H(0, 0.852f, -0.66f), wideSkull, 0.06f, 0.075f, Face); // Schädel
            b.Beam(Joint.Head, H(0, 0.905f, -0.5f), H(0, 0.9f, -0.645f), wideSkull * 0.76f, 0.02f, 0.03f, Face); // Stirn
            float halfZ = (tipZ - 0.63f) / 2; // der Fang wird nach vorn schmaler
            b.Beam(Joint.Head, H(0, 0.826f, -0.61f), H(0, tipY + 0.006f, halfZ - 0.012f), mw * 1.1f, 0.041f, 0.037f, Nose); // Fang
            b.Beam(Joint.Head, H(0, tipY + 0.008f, halfZ + 0.02f), H(0, tipY, tipZ), mw * 0.96f, 0.036f, 0.033f, Nose);
            b.Beam(Joint.Head, H(0, 0.866f, -0.64f), H(0, tipY + 0.033f, tipZ + 0.03f), mw * 0.58f, 0.011f, 0.022f, Nose); // Nasenrücken
            b.Beam(Joint.Head, H(0, tipY + 0.022f, tipZ + 0.016f), H(0, tipY + 0.018f, tipZ - 0.016f), mw * 0.6f, 0.021f, 0.022f, (p, _) => Coat.Grain(black, p)); // Nasenspiegel
            // Kiefer mit Zunge: Beim Hecheln sieht man sie
            b.Beam(Joint.Jaw, H(0, 0.772f, -0.56f), H(0, tipY - 0.05f, tipZ + 0.028f), mw * 0.82f, 0.016f, 0.02f, (p, n) => n.Y > 0.6f ? Coat.Rgb(0x5A2A28) : Coat.Pelt(Aged(DogColor(breed, male, pup, DogPart.Muzzle, At(p) - new Vector3(0, 0.03f, 0), n, 0), 0.7f), p, n, Vector3.UnitZ, 0.5f));
            b.Beam(Joint.Jaw, H(0, 0.787f, -0.6f), H(0, tipY - 0.032f, tipZ + 0.045f), mw * 0.5f, 0.005f, 0.007f, (p, _) => Coat.Grain(Coat.Rgb(0xC8696A), p, 0.06f));
            FigureBuilder.Both(x =>
            {
                b.Beam(Joint.Head, H(x * wideSkull * 0.4f, 0.825f, -0.625f), H(x * wideSkull * 0.49f, 0.815f, -0.5f), 0.03f, 0.05f, 0.058f, Face); // Backe
                if (s.Flews > 0) b.Beam(Joint.Head, H(x * mw * 0.54f, 0.785f, -0.63f), H(x * mw * 0.47f, tipY - 0.02f, tipZ + 0.03f), 0.014f, 0.03f, 0.03f + 0.02f * s.Flews, Nose);
                b.Beam(Joint.Head, H(x * 0.03f, 0.892f, -0.662f), H(x * 0.072f * s.Skull, 0.898f, -0.625f), 0.022f, 0.009f, 0.012f, Face); // Braue

                DogEar ear = s.Ear == DogEar.Odd ? x < 0 ? DogEar.Tipped : DogEar.Prick : s.Ear;
                if (pup && ear is DogEar.Prick or DogEar.Tipped) ear = DogEar.Drop;
                Vector3 Ear(Vector3 p, Vector3 n) => Coat.Pelt(DogColor(breed, male, pup, DogPart.Ear, At(p), n, 0), p, n, Vector3.UnitY, 0.6f);
                var joint = Of(x, Joint.EarLeft);
                float size = s.EarSize * (pup ? 0.8f : 1);
                var root = H(x * 0.062f * s.Skull, 0.905f, -0.53f);
                Vector3 E(float ex, float ey, float ez) => root + new Vector3(x * ex, ey, ez) * size;
                switch (ear)
                {
                    case DogEar.Prick:
                        b.Beam(joint, E(0, -0.012f, 0), E(0.012f, 0.058f, 0.008f), 0.076f * size, 0.014f, 0.014f, Ear, x * -0.5f);
                        b.Beam(joint, E(0.01f, 0.046f, 0.006f), E(0.022f, 0.1f, 0.016f), 0.05f * size, 0.011f, 0.011f, Ear, x * -0.5f);
                        b.Beam(joint, E(0.02f, 0.09f, 0.014f), E(0.029f, 0.124f, 0.02f), 0.026f * size, 0.009f, 0.009f, Ear, x * -0.5f);
                        break;
                    case DogEar.Tipped: // steht, die Spitze kippt nach vorn
                        b.Beam(joint, E(0, -0.012f, 0), E(0.018f, 0.062f, 0.004f), 0.074f * size, 0.014f, 0.014f, Ear, x * -0.45f);
                        b.Beam(joint, E(0.014f, 0.066f, 0.012f), E(0.03f, 0.05f, -0.05f), 0.058f * size, 0.01f, 0.01f, Ear);
                        b.Beam(joint, E(0.028f, 0.056f, -0.042f), E(0.036f, 0.026f, -0.068f), 0.036f * size, 0.008f, 0.008f, Ear);
                        break;
                    case DogEar.Drop: // kurz, liegt an der Backe
                        b.Beam(joint, E(0, 0.004f, 0.006f), E(0.042f, -0.012f, -0.004f), 0.082f * size, 0.011f, 0.011f, Ear);
                        b.Beam(joint, E(0.038f, -0.002f, -0.004f), E(0.05f, -0.068f, -0.018f), 0.07f * size, 0.01f, 0.01f, Ear, MathF.PI / 2);
                        b.Beam(joint, E(0.049f, -0.056f, -0.015f), E(0.05f, -0.094f, -0.025f), 0.044f * size, 0.008f, 0.008f, Ear, MathF.PI / 2);
                        break;
                    default: // lange Behänge, tief angesetzt
                        b.Beam(joint, E(0, -0.016f, 0.008f), E(0.036f, -0.036f, 0.004f), 0.086f * size, 0.01f, 0.01f, Ear);
                        b.Beam(joint, E(0.034f, -0.024f, 0.003f), E(0.052f, -0.118f, -0.004f), 0.084f * size, 0.009f, 0.009f, Ear, MathF.PI / 2);
                        b.Beam(joint, E(0.051f, -0.108f, -0.003f), E(0.05f, -0.172f, -0.012f), 0.072f * size, 0.0075f, 0.0075f, Ear, MathF.PI / 2);
                        b.Beam(joint, E(0.0495f, -0.162f, -0.011f), E(0.046f, -0.196f, -0.016f), 0.046f * size, 0.006f, 0.006f, Ear, MathF.PI / 2);
                        break;
                }
            });
        }
        b.Scaled(about, grow, Head);

        // ---------------- Augen ----------------
        var iris = Coat.Rgb(pup && breed == Breeds.SledDog ? 0x8FA4B2 : s.Iris);
        float eyeX = wideSkull / 2;
        SquareEyes(b, Grown(H(eyeX - 0.0015f, 0.862f, -0.645f)), new Vector2(0.03f, 0.026f) * grow, iris);
        b.Texels = 80;
        FigureBuilder.Both(x =>
        {
            var at = Grown(H(x * (eyeX - 0.014f), 0.862f, -0.658f));
            b.Box(Joint.Eyes, at, new Vector3(0.03f, 0.025f, 0.011f) * grow, (p, _) => MathF.Abs(p.X) > MathF.Abs(at.X) + 0.005f ? iris : p.Y > at.Y + 0.006f * grow && MathF.Abs(p.X) < MathF.Abs(at.X) - 0.006f ? Coat.Rgb(0xE8E4DC) : black);
        });
        b.Texels = 32;

        // ---------------- Schwanz ----------------
        for (int i = 0; i + 1 < TailPoints().Length; i++)
        {
            int step = i;
            Vector3 from = TailPoint(i), to = TailPoint(i + 1), way = Vector3.Normalize(to - from);
            float t0 = i / (float)(TailPoints().Length - 1), t1 = (i + 1) / (float)(TailPoints().Length - 1), size = TailSize(i);
            b.Beam(i < 2 ? Joint.Tail : Joint.TailTip, from - way * size * 0.35f, to + way * size * 0.15f, size * 1.02f, size * 0.5f, size * 0.52f, (p, n) =>
            {
                float t = t0 + (t1 - t0) * System.Math.Clamp(Vector3.Dot(p - from, way) / (to - from).Length(), 0, 1);
                return Coat.Pelt(DogColor(breed, male, pup, DogPart.Tail, Q(p), n, t), p, n, way, s.Shaggy > 0 ? 1.1f : 0.6f);
            });
            if (s.Tail is DogTail.Plume && !pup && i > 0) // die Fahne: lange Haare unter der Rute
                b.Fringe(i < 2 ? Joint.Tail : Joint.TailTip, from, to, new(0, -1, -0.3f), 0.1f, (p, n) => Coat.Pelt(DogColor(breed, male, pup, DogPart.Tail, Q(p), n, t0), p, n, -Vector3.UnitY, 1.1f), 0.9f);
        }
        Vector3[] TailPoints() => s.Tail switch
        {
            DogTail.Plume => [new(0, 0.69f, 0.4f), new(0, 0.6f, 0.475f), new(0, 0.49f, 0.525f), new(0, 0.4f, 0.57f), new(0, 0.345f, 0.635f)],
            DogTail.Whip => [new(0, 0.7f, 0.4f), new(0, 0.69f, 0.485f), new(0, 0.72f, 0.57f), new(0, 0.785f, 0.64f), new(0, 0.865f, 0.685f)],
            DogTail.Sabre => [new(0, 0.69f, 0.4f), new(0, 0.6f, 0.47f), new(0, 0.49f, 0.51f), new(0, 0.38f, 0.54f), new(0, 0.3f, 0.585f)],
            DogTail.Curl => [new(0, 0.7f, 0.385f), new(0, 0.79f, 0.43f), new(0, 0.885f, 0.395f), new(0, 0.915f, 0.305f), new(0, 0.865f, 0.235f), new(0.02f, 0.795f, 0.235f)],
            _ => [new(0, 0.69f, 0.4f), new(0, 0.625f, 0.475f), new(0, 0.545f, 0.53f), new(0, 0.49f, 0.6f), new(0, 0.475f, 0.675f)],
        };
        Vector3 TailPoint(int i) => TailPoints()[i] is var p ? V(p.X, p.Y, p.Z) : default;
        float TailSize(int i) => (s.Tail switch
        {
            DogTail.Plume => new[] { 0.06f, 0.072f, 0.078f, 0.058f }[i],
            DogTail.Whip => new[] { 0.05f, 0.042f, 0.034f, 0.026f }[i],
            DogTail.Sabre => new[] { 0.076f, 0.07f, 0.06f, 0.046f }[i],
            DogTail.Curl => new[] { 0.082f, 0.1f, 0.106f, 0.094f, 0.07f }[i],
            _ => new[] { 0.056f, 0.065f, 0.058f, 0.042f }[i],
        }) * (pup ? 0.72f : 1);

        // ---------------- Läufe ----------------
        Vector3 LegCoat(Vector3 p, Vector3 n)
        {
            var q = Q(p);
            var c = Coat.Pelt(DogColor(breed, male, pup, DogPart.Leg, q, n, 0), p, n, -Vector3.UnitY, 0.8f);
            return Coat.Mix(c, body(p + new Vector3(0, 0.12f * high, 0), n), Coat.Step(0.44f, 0.55f, q.Y + 0.04f * Coat.Noise(p, 12)));
        }
        Vector3 PawCoat(Vector3 p, Vector3 n) => p.Y < 0.018f && n.Z < -0.6f ? black : Coat.Pelt(DogColor(breed, male, pup, DogPart.Paw, Q(p), n, 0), p, n, -Vector3.UnitZ, 0.6f);
        float leg = s.Leg * (male ? 1.05f : 1), paw = s.Paw * (pup ? 1.08f : male ? 1.02f : 0.98f);
        FigureBuilder.Both(x =>
        {
            Vector3 L(float lx, float y, float z) => V(x * lx * (0.6f + 0.4f * w), y, z);
            void Leg(Joint joint, Vector3 from, Vector3 to, float width, float front, float behind) => b.Beam(joint, from, to, width * leg, front * leg, behind * leg, LegCoat);
            void Paw(Joint foot, float z)
            {
                var at = L(0.1f, 0, z);
                Vector3 P(float px, float y, float dz) => at + new Vector3(px, y, dz) * paw;
                b.Beam(foot, P(0, pup ? 0.095f : 0.115f, 0.004f), P(0, 0.03f, -0.016f), 0.076f * paw, 0.034f * paw, 0.034f * paw, LegCoat); // Fessel
                b.Beam(foot, P(0, 0.031f, 0.034f), P(0, 0.031f, -0.066f), 0.086f * paw, 0.0265f * paw, 0.0305f * paw, PawCoat);
                foreach (int toe in new[] { -1, 1 })
                    b.Beam(foot, P(toe * 0.0215f, 0.0195f, -0.044f), P(toe * 0.0235f, 0.0195f, -0.094f), 0.038f * paw, 0.0225f * paw, 0.0185f * paw, PawCoat);
            }
            var (up, low, foot) = (Of(x, Joint.FrontLeft), Of(x, Joint.FrontLeftLower), Of(x, Joint.FrontLeftFoot));
            Leg(up, L(0.138f, 0.68f, -0.18f), L(0.128f, 0.43f, -0.275f), 0.062f, 0.068f, 0.086f); // Schulter
            Leg(up, L(0.107f, 0.51f, -0.25f), L(0.101f, 0.215f, -0.253f), 0.078f, 0.046f, 0.05f);
            Leg(low, L(0.1f, 0.265f, -0.255f), L(0.1f, 0.095f, -0.253f), 0.064f, 0.034f, 0.035f);
            Paw(foot, -0.256f);
            (up, low, foot) = (Of(x, Joint.BackLeft), Of(x, Joint.BackLeftLower), Of(x, Joint.BackLeftFoot));
            Leg(up, L(0.124f, 0.66f, 0.36f), L(0.116f, 0.38f, 0.27f), 0.076f, 0.098f, 0.094f); // Keule
            Leg(up, L(0.104f, 0.5f, 0.272f), L(0.1f, 0.215f, 0.39f), 0.074f, 0.05f, 0.05f);
            Leg(low, L(0.1f, 0.27f, 0.39f), L(0.1f, 0.095f, 0.362f), 0.06f, 0.032f, 0.033f);
            Paw(foot, 0.353f);
            if (s.Shaggy > 0.8f && !pup) b.Fringe(up, L(0.1f, 0.56f, 0.41f), L(0.1f, 0.36f, 0.395f), new(0, -0.5f, 1), 0.07f, LegCoat, 0.9f); // Hosen
        });

        // ---------------- Halsband ----------------
        if (collar is { } band)
        {
            b.Muted = false;
            CollarBand(b, V(0, 0.745f, -0.4f), Vector3.Normalize(V(0, 0.84f, -0.53f) - V(0, 0.735f, -0.39f)), 0.212f * thick * w, 0.094f * thick, 0.125f * thick, 0.034f, band);
        }
        return b.Build(new Gait(GaitKind.Walker) { LegLength = 0.56f * high, Stride = pup ? 0.66f : 0.9f, RunNeck = -0.24f, TailSwing = 0.3f, TailRun = s.Tail == DogTail.Curl ? 0 : 0.7f, Droop = pup ? 0.7f : 0.85f, Flex = 0.13f, Strike = StrikeKind.Bite, TailEnd = TailPoint(TailPoints().Length - 1) },
            Livestock.Scale(variant) * Pets.DogScale * (float)(Breeds.Of(EntityKind.Dog, breed)?.Size ?? 1));
    }

    /// <summary>Das Halsband dieses Tiers allein, an denselben Gelenken; <paramref name="hue"/>: 0 ungefärbt, sonst 1 + <see cref="World.Dye"/>.</summary>
    public static Figure PetCollar(EntityKind kind, byte variant, byte breed, int hue)
    {
        var (r, g, b) = PetArt.StrapColor(hue);
        var color = new Vector3(r, g, b) / 255;
        return kind == EntityKind.Cat ? Cat(variant, breed, color) : Dog(variant, breed, color);
    }

    /// <summary>Dasselbe Tier mit grauer Schnauze.</summary>
    public static Figure OldPet(EntityKind kind, byte variant, byte breed) => kind == EntityKind.Cat ? Cat(variant, breed, grey: true) : Dog(variant, breed, grey: true);

    /// <summary>Ein Halsband um den Hals: vier Riemen um die Achse <paramref name="along"/>, vorn Schnalle und Marke aus Messing.</summary>
    private static void CollarBand(FigureBuilder b, Vector3 at, Vector3 along, float width, float up, float down, float strap, Vector3 color)
    {
        var high = Vector3.Normalize(Vector3.Cross(Vector3.UnitX, along));
        if (high.Y < 0) high = -high;
        Vector3 Leather(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(color, color * 0.72f, MathF.Abs(Vector3.Dot(p - at, along)) > strap * 0.36f ? 1 : 0), p, 0.08f);
        Vector3 Brass(Vector3 p, Vector3 n) => Coat.Grain(Coat.Rgb(0xC9A24A), p, 0.14f);
        const float thin = 0.0085f;
        var center = at + high * (up - down) / 2;
        float h = (up + down) / 2, half = width / 2;
        b.Cuboid(Joint.Neck, center + high * h, Vector3.UnitX * (half + thin), high * thin, along * strap / 2, Leather);
        b.Cuboid(Joint.Neck, center - high * h, Vector3.UnitX * (half + thin), high * thin, along * strap / 2, Leather);
        foreach (int x in new[] { -1, 1 })
            b.Cuboid(Joint.Neck, center + Vector3.UnitX * x * half, Vector3.UnitX * thin * 0.94f, high * h, along * strap * 0.494f, Leather);
        b.Texels = 64;
        b.Cuboid(Joint.Neck, center + high * (h + thin) + Vector3.UnitX * half * 0.45f, Vector3.UnitX * 0.016f, high * 0.005f, along * strap * 0.62f, Brass); // Schnalle
        var tag = center - high * (h + thin);
        b.Cuboid(Joint.Neck, tag + new Vector3(0, -0.009f, 0), Vector3.UnitX * 0.004f, Vector3.UnitY * 0.011f, Vector3.UnitZ * 0.0045f, Brass); // Öse
        b.Cuboid(Joint.Neck, tag + new Vector3(0, -0.034f, -0.001f), Vector3.UnitX * 0.0165f, Vector3.UnitY * 0.0165f, Vector3.UnitZ * 0.0032f, Brass); // Marke
        b.Texels = 32;
    }
}
