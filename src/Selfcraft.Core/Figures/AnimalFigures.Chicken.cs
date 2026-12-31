using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Hühner: klotziger Rumpf, Flügel als Platten, Schwanz aus schrägen Federplatten. Henne cremeweiß mit graubraunen Flügeln, Hahn rostbraun
    /// mit hohem Kamm und schwarzgrünen Sichelfedern, Junghenne und Junghahn schlanker mit kleinem Kamm, das Küken ein gelber Klotz mit großem Kopf.
    /// </summary>
    private static Figure Chicken(byte variant, byte breed) => variant == Chickens.Chick ? Chick(breed)
        : GrownChicken(Chickens.IsMale(variant), !Chickens.IsAdult(variant), Chickens.Scale(variant) * (float)Breeds.Of(EntityKind.Chicken, breed)!.Size, breed);

    /// <summary>
    /// Das Gefieder einer Hühnerrasse: Rumpf, Federränder, Brust, Halsbehang, Flügel, Schwanz dunkel und schillernd, nackte Haut, Schnabel und Läufe; Größe des Kamms,
    /// Breite des Rumpfs, Länge des Schwanzes (0: keiner). Hähne tragen den Halsbehang in <paramref name="Cape"/>.
    /// </summary>
    private sealed record HenLook(int Body, int Rim, int Breast, int Hackle, int Cape, int Wing, int Tail, int Gloss, int Skin, int Horn, int Shank, float Comb, float Wide, float Fan);

    // in der Reihenfolge der Rassen ab Leghorn
    private static readonly HenLook[] HenLooks =
    [
        new(0xEDEAE0, 0xCFCABC, 0xF2EFE7, 0xF3F0E8, 0xF3EFDD, 0xE4E0D4, 0xE8E5DB, 0xF6F4EC, 0xB3261E, 0xD0A03A, 0xD9A52E, 1.55f, 0.93f, 1.15f), // Leghorn: weiß, großer roter Kamm, gelbe Läufe
        new(0xBE8A45, 0x8A5D2A, 0xC79552, 0x1F1C1A, 0x2A221B, 0xB07C3A, 0x16201D, 0x2F5246, 0x9A2A20, 0xC09A48, 0xC59A45, 0.3f, 1.2f, 0.72f), // Brahma: goldbraun mit schwarzem Hals und Schwanz
        new(0xF1EEE8, 0xDAD6CE, 0xF6F3EE, 0xF4F1EB, 0xF0EADF, 0xE9E5DD, 0xEDE9E2, 0xF8F6F1, 0x2C2430, 0x3E3A44, 0x35313B, 0.32f, 1.16f, 0.5f), // Seidenhuhn: weiße Haarfedern, schwarze Haut
        new(0x34383F, 0x1D1F24, 0x3D424A, 0x23262B, 0xB5762E, 0x2B2F35, 0x18221F, 0x33584C, 0xA02C24, 0x5C574E, 0x5F6A5E, 0.34f, 1.02f, 0), // Araucana: schieferschwarz, der Hahn mit goldenem Behang
    ];

    /// <summary>
    /// Gefieder: Fell mit versetzten Federreihen, jede dritte Reihe Bildpunkte hat dunklere Ränder. <paramref name="along"/>: Richtung, in der
    /// die Reihen aufeinander folgen, <paramref name="share"/>: wie deutlich man sie sieht.
    /// </summary>
    private static Vector3 Plumage(Vector3 color, Vector3 edge, Vector3 p, Vector3 n, Vector3 along, float share)
    {
        along = Vector3.Normalize(along);
        var across = Vector3.Cross(n, along);
        across = across.LengthSquared() < 1e-4f ? Vector3.UnitX : Vector3.Normalize(across);
        int row = (int)MathF.Floor(Vector3.Dot(p, along) * 32 + 0.4f), column = (int)MathF.Floor(Vector3.Dot(p, across) * 32 + 0.4f), line = (int)MathF.Floor(row / 3f);
        int within = row - line * 3, feather = column + (line & 1) * 2;
        bool rim = within == 2 && (feather & 3) != 0 || within == 1 && (feather & 3) == 0;
        return Coat.Pelt(Coat.Mix(color, edge, rim ? share : 0), p, n, along, 1);
    }

    /// <summary>Gelenke der Hühnerbeine, wo die Bewegung sie erwartet (<see cref="AnimalMotion.BirdLeg"/>).</summary>
    private static void BirdLegs(FigureBuilder b, float leg, float x)
    {
        var limb = AnimalMotion.BirdLeg;
        LegPivots(b, Joint.BackLeft, AnimalMotion.Limb.At(limb.Hip, x, leg), AnimalMotion.Limb.At(limb.Knee, x, leg), AnimalMotion.Limb.At(limb.Foot, x, leg));
    }

    /// <summary>Lauf und Fuß: ein Balken je Gelenk, drei Zehen vorn, eine hinten.</summary>
    private static void BirdFeet(FigureBuilder b, int s, float leg, float x, float thick, float toe, Paint paint)
    {
        var limb = AnimalMotion.BirdLeg;
        var (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
        Vector3 hock = AnimalMotion.Limb.At(limb.Knee, s * x, leg), ankle = AnimalMotion.Limb.At(limb.Foot, s * x, leg);
        b.Beam(up, hock + new Vector3(0, 0.05f, -0.006f), hock - new Vector3(0, 0.012f, 0), thick * 1.14f, thick * 0.55f, thick * 0.6f, paint);
        b.Beam(low, hock + new Vector3(0, 0.012f, 0), ankle with { Y = 0.006f }, thick, thick * 0.48f, thick * 0.52f, paint);
        for (int i = 0; i < 4; i++)
        {
            var (yaw, long_) = i switch { 0 => (0f, toe), 1 => (0.55f, toe * 0.86f), 2 => (-0.55f, toe * 0.86f), _ => (MathF.PI, toe * 0.55f) };
            float high = 0.014f + i * 0.0025f;
            var dir = new Vector3(-MathF.Sin(yaw), 0, -MathF.Cos(yaw));
            b.Box(foot, ankle with { Y = high / 2 + 0.0005f * i } + dir * long_ * 0.5f, new(thick * (0.72f + 0.03f * i), high, long_), paint, 0, yaw);
        }
    }

    private static Figure GrownChicken(bool male, bool young, float scale, byte breed)
    {
        var b = new FigureBuilder();
        var look = breed == Breeds.Fowl ? null : HenLooks[breed - 1];
        bool silkie = breed == Breeds.Silkie, brahma = breed == Breeds.Brahma, tufted = breed == Breeds.Araucana, rumpless = look is { Fan: 0 }, softFeet = silkie || brahma;
        var body = Coat.Rgb(male ? (young ? 0x6B4A34 : 0x693B26) : young ? 0xB5A488 : 0xD3CAB8);
        var rim = Coat.Rgb(male ? 0x352019 : young ? 0x7C6850 : 0xA3957D);
        var breast = Coat.Rgb(male ? (young ? 0x3E2F27 : 0x241E1C) : young ? 0xBFB095 : 0xDAD2C2);
        var hackle = Coat.Rgb(male ? (young ? 0x7F5A35 : 0x926630) : young ? 0xA99573 : 0xCDC2AC);
        var wing = Coat.Rgb(male ? (young ? 0x553628 : 0x4C2A20) : young ? 0x907B60 : 0xB4A78F);
        var red = Coat.Rgb(young ? 0x9A4A40 : 0x8F231D);
        var horn = Coat.Rgb(young ? 0xB89A56 : 0xB88E3C);
        var shank = Coat.Rgb(young ? 0xB5A06A : 0xBBA05C);
        if (look is not null)
        {
            // Junge sind matter, noch ohne den Behang der Alten
            Vector3 Own(int rgb) => young ? Coat.Mix(Coat.Rgb(rgb), Coat.Rgb(look.Rim), 0.25f) : Coat.Rgb(rgb);
            (body, rim, breast, hackle, wing) = (Own(look.Body), Coat.Rgb(look.Rim), Own(look.Breast), Own(male && !young ? look.Cape : look.Hackle), Own(look.Wing));
            (red, horn, shank) = (young ? Coat.Mix(Coat.Rgb(look.Skin), body, 0.2f) : Coat.Rgb(look.Skin), Coat.Rgb(look.Horn), Coat.Rgb(look.Shank));
        }
        var (glossDark, glossLight) = look is null ? (Coat.Rgb(0x18221F), Coat.Rgb(0x365C4E)) : (Coat.Rgb(look.Tail), Coat.Rgb(look.Gloss));
        float w = (young ? 0.86f : male ? 1.04f : 1) * (look?.Wide ?? 1); // Jungtiere sind schlanker
        float rise = male ? 0.03f : young ? 0.015f : 0; // Der Hahn trägt sich aufrechter

        float sit = male ? 0.024f : 0.006f; // so weit steigt der Rumpf nach vorn an

        Vector3 N(float y, float z) => new(0, y + rise, z);
        Spine(b, body: AnimalMotion.Limb.At(AnimalMotion.BirdBody, 0, 0.28f), neck: N(0.4f, -0.1f), head: N(0.54f, -0.15f), jaw: N(0.545f, -0.2f), eyes: N(0.58f, -0.18f), ear: N(0.62f, -0.16f),
            tail: new(0, 0.4f, 0.17f), tailTip: new(0, 0.52f, 0.26f));
        BirdLegs(b, 0.28f, 0.062f);
        FigureBuilder.Both(s => b.Pivot(Of(s, Joint.WingLeft), Joint.Body, s * 0.12f * w, 0.42f, -0.09f));

        // Schwarz, das grün schillert
        Vector3 Sheen(Vector3 p, Vector3 n)
        {
            float shine = Coat.Step(0.45f, 0.8f, Coat.Noise(p, 16, 1)) * 0.8f + Coat.Step(0.3f, 0.9f, n.Y) * 0.3f;
            return Coat.Pelt(Coat.Mix(glossDark, glossLight, shine), p, n, new Vector3(0, 0.3f, 1), 1);
        }
        Vector3 Body(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(body, breast, Coat.Step(0.33f, male ? 0.27f : 0.24f, p.Y + 0.05f * Coat.Noise(p, 16)) * (male ? 1 : 0.85f));
            if (male) c = Coat.Mix(c, breast, Coat.Step(-0.09f, -0.15f, p.Z) * 0.8f);
            if (silkie) return Coat.Pelt(c, p, n, new Vector3(0, -1, 0.4f), 1.3f); // Haarfedern ohne Fahnen
            if (male) c = Coat.Mix(c, hackle, Coat.Step(0.34f, 0.4f, p.Y + 0.05f * Coat.Noise(p with { Y = 0 }, 28, 4)) * Coat.Step(-0.02f, 0.12f, p.Z + 0.06f * Coat.Noise(p, 20)) * 0.85f); // Sattelfedern
            return Plumage(c, rim, p, n, n.Y > 0.5f ? Vector3.UnitZ : new Vector3(0, -1, 0.3f), male ? 0.35f : 0.28f);
        }
        b.Beam(Joint.Body, new(0, 0.345f - sit, 0.155f), new(0, 0.335f + sit, -0.14f), 0.262f * w, 0.095f, 0.12f, Body); // Rumpf
        b.Beam(Joint.Body, new(0, 0.325f + sit * 0.6f, -0.1f), new(0, 0.355f + sit * 1.3f, -0.195f), 0.21f * w, 0.075f, 0.088f, Body); // Brust
        b.Beam(Joint.Body, new(0, 0.4f, 0.225f), new(0, 0.345f, 0.09f), 0.176f * w, 0.058f, 0.07f, Body); // Bürzel
        b.Beam(Joint.Body, new(0, 0.235f, 0.105f), new(0, 0.235f, -0.085f), 0.194f * w, 0.04f, 0.042f, Body); // Bauch

        // Hals und Kragen: breiter Sockel, darüber schmal
        Vector3 Neck(Vector3 p, Vector3 n) => brahma ? Coat.Pelt(Coat.Mix(hackle, body, Coat.Step(0.62f, 0.8f, Coat.Hash((int)MathF.Floor(p.X * 48), 3, (int)MathF.Floor(p.Z * 48))) * 0.8f), p, n, -Vector3.UnitY, 0.8f) // schwarz mit goldenen Säumen
            : Coat.Pelt(Coat.Mix(hackle, rim, Coat.Step(0.45f, 0.36f, p.Y - rise + 0.05f * Coat.Noise(p, 20)) * (male ? 0.45f : 0.25f)), p, n, -Vector3.UnitY, male ? 1.4f : 0.9f);
        b.Beam(Joint.Neck, N(0.36f, -0.075f), N(0.46f, -0.13f), 0.152f * w, 0.062f, 0.076f, Neck);
        b.Beam(Joint.Neck, N(0.43f, -0.115f), N(0.575f, -0.155f), 0.104f, 0.046f, 0.052f, Neck);

        void Head()
        {
            Vector3 Face(Vector3 p, Vector3 n)
            {
                // nackte rote Haut um das Auge
                bool bare = MathF.Abs(n.X) > 0.5f && p.Z < -0.145f && p.Y - rise is > 0.548f and < 0.605f;
                return bare ? Coat.Grain(young ? Coat.Mix(red, hackle, 0.45f) : red, p, 0.15f) : Coat.Pelt(brahma && p.Y - rise > 0.545f ? body : hackle, p, n, Vector3.UnitZ, 0.9f);
            }
            Vector3 Beak(Vector3 p, Vector3 n) => Coat.Grain(horn, p, 0.12f);
            Vector3 Skin(Vector3 p, Vector3 n) => Coat.Grain(red, p, 0.22f);
            b.Beam(Joint.Head, N(0.578f, -0.105f), N(0.574f, -0.212f), 0.104f, 0.043f, 0.047f, Face);
            b.Beam(Joint.Head, N(0.576f, -0.2f), N(0.562f, -0.275f), 0.04f, 0.015f, 0.012f, Beak);
            b.Beam(Joint.Jaw, N(0.553f, -0.2f), N(0.545f, -0.256f), 0.032f, 0.008f, 0.01f, Beak);
            SquareEyes(b, new Vector3(0.0525f, 0.584f + rise, -0.182f), new Vector2(0.027f, 0.027f));
            // Kamm: ein Grat aus kleinen Klötzen, beim Hahn hoch und gestuft
            float comb = (male ? (young ? 0.55f : 1) : young ? 0.24f : 0.42f) * (look?.Comb ?? 1);
            float[] steps = [0.55f, 0.95f, 0.8f, 0.5f];
            for (int i = 0; i < 4; i++)
            {
                float z = -0.205f + i * 0.0265f, high = 0.03f + 0.075f * comb * steps[i];
                if (silkie) break; // trägt eine Haube
                b.Box(Joint.Head, N(0.606f + high / 2, z), new(0.024f - 0.0045f * (i & 1) - 0.0012f * i, high, 0.03f), Skin);
            }
            if (male && !young && !silkie) b.Box(Joint.Head, N(0.633f, -0.1f), new(0.0165f, 0.034f, 0.04f), Skin);
            // Kehllappen
            if (male || !young)
                FigureBuilder.Both(s => b.Box(Joint.Head, new Vector3(s * 0.021f, 0.536f + rise - 0.018f * comb, -0.207f), new(0.015f, 0.03f + 0.05f * comb, 0.032f), Skin, 0.1f));
            if (silkie)
            {
                // Haube: ein runder Schopf, der über die Augen hängt; davor ein kleiner dunkler Warzenkamm, an den Wangen türkise Ohrscheiben
                float puff = young ? 0.72f : male ? 0.95f : 1.12f;
                b.Box(Joint.Head, N(0.617f, -0.236f), new(0.034f, 0.024f, 0.03f), Skin);
                b.Box(Joint.Head, N(0.645f, -0.14f), new Vector3(0.135f, 0.085f, 0.125f) * puff, Face, 0.1f);
                b.Box(Joint.Head, N(0.665f, -0.125f), new Vector3(0.095f, 0.1f, 0.09f) * puff, Face, -0.2f, 0.4f);
                FigureBuilder.Both(s => b.Box(Joint.Head, N(0.63f, -0.12f) + new Vector3(s * 0.055f * puff, 0, 0), new Vector3(0.06f, 0.07f, 0.09f) * puff, Face, 0.1f, s * 0.3f, s * -0.35f));
                b.Fringe(Joint.Head, N(0.665f, -0.2f) + new Vector3(-0.055f, 0, 0), N(0.665f, -0.2f) + new Vector3(0.055f, 0, 0), new(0, -0.35f, -1), 0.05f * puff, Face, 1);
                FigureBuilder.Both(s => b.Box(Joint.Head, N(0.567f, -0.146f) + new Vector3(s * 0.053f, 0, 0), new(0.01f, 0.024f, 0.02f), (p, _) => Coat.Grain(Coat.Rgb(0x4FA6A8), p)));
            }
            if (tufted)
                FigureBuilder.Both(s =>
                {
                    // Bommeln: Federbüschel, die waagerecht von den Wangen abstehen
                    float tuft = young ? 0.6f : 1;
                    Vector3 Puff(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(hackle, body, 0.4f), p, n, Vector3.UnitX, 1.2f);
                    var root = N(0.562f, -0.13f) + new Vector3(s * 0.045f, 0, 0);
                    b.Beam(Joint.Head, root, root + new Vector3(s * 0.036f, -0.004f, 0.014f) * tuft, 0.052f * tuft, 0.024f, 0.028f, Puff);
                    for (int i = 0; i < 4; i++) // darin einzelne Federn, gefächert und an den Spitzen hängend
                    {
                        float fan = i - 1.5f;
                        var from = root + new Vector3(s * 0.022f, -0.012f * fan, 0.006f + 0.004f * i) * tuft;
                        b.Beam(Joint.Head, from, from + new Vector3(s * (0.062f - 0.006f * fan * fan), -0.018f * fan - 0.012f, 0.022f + 0.007f * i) * tuft, 0.022f * tuft, 0.007f, 0.0075f, Puff);
                    }
                });
        }
        b.Scaled(N(0.54f, -0.15f), young ? 1.1f : 1.06f, Head);

        // Schwanz: schräge Federplatten, beim Hahn darüber gebogene Sicheln aus drei Stücken
        Vector3 Fan(Vector3 p, Vector3 n) => silkie ? Body(p, n) : male || brahma ? Sheen(p, n) : Plumage(Coat.Mix(body, wing, Coat.Step(0.24f, 0.32f, p.Z) * 0.8f), rim, p, n, new Vector3(0, 0.7f, 0.7f), 0.35f);
        float fan = (young ? 0.76f : 1) * (look?.Fan ?? 1);
        if (rumpless) b.Beam(Joint.Tail, new(0, 0.385f, 0.16f), new(0, 0.345f, 0.262f), 0.14f * w, 0.05f, 0.075f, Body); // Araucana: nur ein runder Bürzel
        if (silkie)
        {
            // ein weicher Ballen statt der Steuerfedern
            b.Box(Joint.Tail, new(0, 0.425f, 0.21f), new(0.17f * w, 0.15f, 0.13f), Body, 0.5f);
            b.Box(Joint.Tail, new(0, 0.475f, 0.245f), new(0.12f * w, 0.12f, 0.1f), Body, 0.9f, 0.3f);
        }
        FigureBuilder.Both(s =>
        {
            for (int i = 0; i < (rumpless || silkie ? 0 : 3); i++)
            {
                float a = 0.42f + i * (male ? 0.3f : 0.27f); // vom flachen unteren Blatt zum steilen oberen
                var root = new Vector3(s * (0.054f - i * 0.017f), 0.385f + i * 0.02f, 0.15f - i * 0.012f);
                var tip = root + new Vector3(s * (0.022f - i * 0.006f), MathF.Sin(a) * (0.185f + 0.015f * i) * fan, MathF.Cos(a) * (0.185f + 0.015f * i) * fan);
                b.Beam(Joint.Tail, root, tip, 0.024f - i * 0.003f, 0.04f, 0.036f, Fan, s * 0.12f);
            }
        });
        if (male && !rumpless && !silkie)
            FigureBuilder.Both(s =>
            {
                for (int i = 0; i < (young ? 1 : 3); i++)
                {
                    float x = 0.013f + i * 0.03f, l = (young ? 0.62f : 1.12f) * (look?.Fan ?? 1) * (1 - 0.2f * i), thin = 0.022f - 0.002f * i;
                    Vector3 At(float y, float z, float side) => new(s * (x + side * (1 + 1.4f * i)), 0.42f + y * l, 0.125f + z * l);
                    b.Beam(Joint.Tail, At(0, 0, 0), At(0.215f, 0.06f, 0.004f), thin, 0.018f, 0.018f, Sheen);
                    b.Beam(Joint.Tail, At(0.2f, 0.05f, 0.004f), At(0.215f, 0.195f, 0.012f), thin * 0.86f, 0.017f, 0.019f, Sheen);
                    b.Beam(Joint.Tail, At(0.222f, 0.182f, 0.011f), At(0.03f, 0.3f, 0.022f), thin * 0.72f, 0.016f, 0.016f, Sheen);
                }
            });

        // Flügel: Platten außen am Rumpf, hinten gestufte Schwungfedern
        FigureBuilder.Both(s =>
        {
            var joint = Of(s, Joint.WingLeft);
            Vector3 Cover(Vector3 p, Vector3 n)
            {
                if (silkie) return Body(p, n);
                if (male && p.Y < 0.362f - p.Z * 0.15f + 0.05f * Coat.Noise(p with { Y = 0 }, 30, 5)) return Sheen(p, n); // unter der Schulter schwarzgrün
                return Plumage(wing, rim, p, n, new Vector3(0, -0.45f, 1), male ? 0.5f : 0.55f);
            }
            Vector3 Quill(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(male ? Coat.Mix(hackle, wing, 0.45f) : wing, rim, 0.45f), p, n, Vector3.UnitZ, 1.2f);
            Paint low = silkie ? Body : male ? Sheen : Quill;
            b.Beam(joint, new(s * 0.142f * w, 0.355f, 0.1f), new(s * 0.14f * w, 0.385f, -0.125f), 0.034f, 0.052f, 0.09f, Cover);
            b.Beam(joint, new(s * 0.141f * w, 0.36f, 0.195f), new(s * 0.141f * w, 0.375f, 0.06f), 0.026f, 0.028f, 0.03f, Quill);
            b.Beam(joint, new(s * 0.141f * w, 0.32f, 0.178f), new(s * 0.141f * w, 0.335f, 0.05f), 0.019f, 0.026f, 0.026f, low);
            b.Beam(joint, new(s * 0.141f * w, 0.284f, 0.14f), new(s * 0.141f * w, 0.3f, -0.03f), 0.012f, 0.026f, 0.024f, low);
        });

        // Beine: befiederte Schenkel, helle Läufe
        Vector3 Scales(Vector3 p, Vector3 n) => Coat.Grain(shank * (((int)MathF.Floor(p.Y * 32) & 1) == 0 ? 1 : 0.88f), p, 0.1f);
        FigureBuilder.Both(s =>
        {
            b.Beam(Of(s, Joint.BackLeft), new(s * 0.062f, 0.3f, 0.0f), new(s * 0.062f, 0.172f, 0.02f), 0.082f * w, 0.05f, 0.048f, Body);
            BirdFeet(b, s, 0.28f, 0.062f, male ? 0.034f : 0.031f, 0.085f, Scales);
            if (male && !young) b.Box(Of(s, Joint.BackLeftLower), new(s * 0.055f, 0.07f, 0.045f), new(0.012f, 0.012f, 0.03f), (p, _) => Coat.Grain(horn, p), -0.25f); // Sporn
            if (!softFeet) return;
            // befiederte Läufe und Zehen: „Latschen“
            Vector3 Boot(Vector3 p, Vector3 n) => Coat.Pelt(brahma ? Coat.Mix(body, glossDark, Coat.Step(0.07f, 0.03f, p.Y) * 0.7f) : body, p, n, -Vector3.UnitY, 1.1f);
            b.Beam(Of(s, Joint.BackLeft), new(s * 0.066f, 0.21f, 0.012f), new(s * 0.068f, 0.115f, 0.026f), 0.081f, 0.036f, 0.04f, Boot);
            b.Beam(Of(s, Joint.BackLeftLower), new(s * 0.069f, 0.135f, 0.026f), new(s * 0.071f, 0.034f, 0.01f), 0.058f, 0.029f, 0.034f, Boot);
            b.Box(Of(s, Joint.BackLeftFoot), new(s * 0.088f, 0.022f, -0.022f), new(0.07f, 0.028f, 0.1f), Boot, 0, s * -0.35f);
        });
        if (silkie)
        {
            // Flaum rundum: Büschel an Brust, Rücken und Schenkeln brechen die Kanten
            FigureBuilder.Both(s =>
            {
                b.Fringe(Joint.Body, new(s * 0.115f * w, 0.29f, -0.15f), new(s * 0.115f * w, 0.28f, 0.17f), new(s * 0.35f, -1, 0.1f), 0.1f, Body, 1);
                b.Fringe(Joint.Body, new(s * 0.1f * w, 0.43f, -0.1f), new(s * 0.09f * w, 0.42f, 0.17f), new(s * 0.9f, 0.5f, 0.35f), 0.055f, Body, 1);
                b.Box(Joint.Body, new(s * 0.072f * w, 0.285f, -0.165f), new(0.115f, 0.12f, 0.07f), Body, 0.3f, s * 0.35f);
            });
        }

        return b.Build(new Gait(GaitKind.Bird) { LegLength = 0.28f, Stride = 0.42f, Graze = (-1.75f, 0.4f), TailSwing = 0.07f }, scale);
    }

    /// <summary>
    /// Küken: gelber Klotz mit großem Kopf, winzigem Schnabel und Stummelflügeln. Leghornküken sind rein hellgelb, Brahmaküken braun gestreift mit befiederten Füßen,
    /// Seidenküken cremeweiß mit dunklem Gesicht und Schopf, Araucanaküken schiefergrau ohne Bürzel.
    /// </summary>
    private static Figure Chick(byte breed)
    {
        var b = new FigureBuilder();
        bool silkie = breed == Breeds.Silkie, brahma = breed == Breeds.Brahma, tufted = breed == Breeds.Araucana;
        var (downs, pales, browns, legs) = breed switch
        {
            Breeds.Leghorn => (0xF0D55A, 0xF7E69A, 0xE6C648, 0xE0932C),
            Breeds.Brahma => (0xB98A50, 0xDDBE8A, 0x4A3322, 0xC08C42),
            Breeds.Silkie => (0xEDE3CC, 0xF8F3E6, 0xD8C9A8, 0x4A4450),
            Breeds.Araucana => (0x4C5159, 0xC9C3B2, 0x2E3238, 0x6E776A),
            _ => (0xC9AE5E, 0xD9C78E, 0x94753F, 0xB57A3C),
        };
        var down = Coat.Rgb(downs);
        var pale = Coat.Rgb(pales);
        var brown = Coat.Rgb(browns);
        var orange = Coat.Rgb(legs);

        Spine(b, body: AnimalMotion.Limb.At(AnimalMotion.BirdBody, 0, 0.2f), neck: new(0, 0.32f, -0.05f), head: new(0, 0.41f, -0.1f), jaw: new(0, 0.42f, -0.19f), eyes: new(0, 0.47f, -0.16f), ear: new(0.05f, 0.54f, -0.12f),
            tail: new(0, 0.32f, 0.15f), tailTip: new(0, 0.34f, 0.2f));
        BirdLegs(b, 0.2f, 0.064f);
        FigureBuilder.Both(s => b.Pivot(Of(s, Joint.WingLeft), Joint.Body, s * 0.13f, 0.35f, -0.06f));

        Vector3 Fluff(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(down, pale, Coat.Step(0.3f, 0.2f, p.Y + 0.05f * Coat.Noise(p, 14)) * 0.8f);
            if (brahma) c = Coat.Mix(c, brown, Coat.Step(0.3f, 0.7f, n.Y) * (MathF.Abs(p.X) < 0.03f || MathF.Abs(MathF.Abs(p.X) - 0.085f) < 0.018f ? 0.85f : 0)); // drei Rückenstreifen
            else if (breed != Breeds.Leghorn) c = Coat.Mix(c, brown, Coat.Step(0.4f, 0.9f, n.Y) * Coat.Step(0.4f, 0.65f, Coat.Noise(p, 11, 3)) * 0.45f);
            if (silkie && p.Z < -0.14f && p.Y is > 0.42f and < 0.51f) c = Coat.Mix(c, orange, 0.85f); // dunkles Gesicht
            return Coat.Pelt(c, p, n, new Vector3(0, -0.7f, 0.7f), 0.9f);
        }
        b.Beam(Joint.Body, new(0, 0.285f, 0.15f), new(0, 0.275f, -0.13f), 0.29f, 0.115f, 0.13f, Fluff); // Rumpf
        b.Beam(Joint.Body, new(0, 0.27f, 0.1f), new(0, 0.265f, -0.09f), 0.225f, 0.08f, 0.145f, Fluff); // Bauch
        b.Beam(Joint.Neck, new(0, 0.34f, -0.05f), new(0, 0.44f, -0.09f), 0.172f, 0.07f, 0.08f, Fluff);
        b.Beam(Joint.Head, new(0, 0.468f, 0.0f), new(0, 0.462f, -0.2f), 0.206f, 0.09f, 0.098f, Fluff);
        b.Beam(Joint.Head, new(0, 0.448f, -0.185f), new(0, 0.438f, -0.262f), 0.052f, 0.018f, 0.014f, (p, _) => Coat.Grain(orange, p));
        b.Beam(Joint.Jaw, new(0, 0.422f, -0.185f), new(0, 0.417f, -0.242f), 0.041f, 0.009f, 0.012f, (p, _) => Coat.Grain(orange * 0.85f, p));
        SquareEyes(b, new Vector3(0.1035f, 0.478f, -0.15f), new Vector2(0.046f, 0.046f));
        if (!tufted) b.Beam(Joint.Tail, new(0, 0.315f, 0.13f), new(0, 0.37f, 0.215f), 0.1f, 0.035f, 0.035f, Fluff); // Bürzel
        if (silkie) b.Box(Joint.Head, new(0, 0.575f, -0.085f), new(0.13f, 0.07f, 0.12f), Fluff, 0.15f);
        FigureBuilder.Both(s =>
        {
            b.Beam(Of(s, Joint.WingLeft), new(s * 0.153f, 0.285f, 0.085f), new(s * 0.152f, 0.305f, -0.08f), 0.034f, 0.045f, 0.045f, (p, n) => Coat.Mix(Fluff(p, n), brown, 0.3f));
            b.Beam(Of(s, Joint.BackLeft), new(s * 0.064f, 0.19f, 0.005f), new(s * 0.064f, 0.108f, 0.02f), 0.074f, 0.038f, 0.036f, Fluff);
            BirdFeet(b, s, 0.2f, 0.064f, 0.036f, 0.085f, (p, _) => Coat.Grain(orange, p, 0.15f));
            if (silkie || brahma) b.Box(Of(s, Joint.BackLeftFoot), new(s * 0.074f, 0.034f, -0.012f), new(0.074f, 0.052f, 0.078f), Fluff, 0, s * -0.3f);
            if (tufted) b.Beam(Joint.Head, new(s * 0.095f, 0.455f, -0.06f), new(s * 0.15f, 0.475f, -0.025f), 0.05f, 0.022f, 0.022f, Fluff);
        });

        return b.Build(new Gait(GaitKind.Bird) { LegLength = 0.2f, Stride = 0.36f, Graze = (-1.12f, 0.4f), TailSwing = 0.05f }, Chickens.Scale(Chickens.Chick) * (float)Breeds.Of(EntityKind.Chicken, breed)!.Size);
    }
}
