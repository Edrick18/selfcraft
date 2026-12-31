using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

/// <summary>Fuchs, Waschbär und Hyäne; Wapiti und Gazelle stehen im Bauplan des Hirschs (AnimalFigures.Deer.cs).</summary>
public static partial class AnimalFigures
{
    /// <summary>
    /// Körperbau eines kleinen oder mittleren Vierbeiners: Rumpfpunkte von hinten nach vorn (Höhe, Lage, Breite, oben, unten), Hals, Kopf, Läufe.
    /// Vorn ist −Z.
    /// </summary>
    private sealed record PawShape(
        Vector4 Rump, Vector4 Belly, Vector4 Chest, Vector2 RumpSize, Vector2 BellySize, Vector2 ChestSize,
        Vector3 Neck0, Vector3 Neck1, float NeckWidth, Vector3 Skull0, Vector3 Skull1, float SkullWidth, Vector3 Nose, float Snout,
        float HipX, float FrontHip, float BackHip, float Knee, float FrontZ, float BackZ, float LegWidth, float Paw);

    private static readonly PawShape FoxShape = new(
        new(0, 0.6f, 0.42f, 0.2f), new(0, 0.61f, 0.14f, 0.215f), new(0, 0.62f, -0.38f, 0.235f), new(0.07f, 0.1f), new(0.075f, 0.11f), new(0.105f, 0.15f),
        new(0, 0.64f, -0.27f), new(0, 0.74f, -0.48f), 0.16f, new(0, 0.79f, -0.5f), new(0, 0.785f, -0.67f), 0.185f, new(0, 0.715f, -0.88f), 0.085f,
        0.09f, 0.55f, 0.57f, 0.25f, -0.25f, 0.33f, 0.064f, 0.075f);

    private static readonly PawShape RaccoonShape = new(
        new(0, 0.5f, 0.34f, 0.33f), new(0, 0.505f, 0.06f, 0.36f), new(0, 0.44f, -0.3f, 0.29f), new(0.125f, 0.17f), new(0.135f, 0.18f), new(0.105f, 0.15f),
        new(0, 0.46f, -0.26f), new(0, 0.49f, -0.42f), 0.23f, new(0, 0.51f, -0.39f), new(0, 0.49f, -0.56f), 0.25f, new(0, 0.435f, -0.7f), 0.095f,
        0.104f, 0.36f, 0.4f, 0.17f, -0.22f, 0.3f, 0.082f, 0.095f);

    /// <summary>Krabbenwaschbär: hochbeinig und schmal.</summary>
    private static readonly PawShape CrabEaterShape = RaccoonShape with
    {
        Rump = new(0, 0.58f, 0.34f, 0.285f), Belly = new(0, 0.58f, 0.06f, 0.305f), Chest = new(0, 0.55f, -0.3f, 0.27f), RumpSize = new(0.09f, 0.125f), BellySize = new(0.095f, 0.13f), ChestSize = new(0.09f, 0.135f),
        Neck0 = new(0, 0.57f, -0.26f), Neck1 = new(0, 0.62f, -0.43f), NeckWidth = 0.19f, Skull0 = new(0, 0.64f, -0.4f), Skull1 = new(0, 0.62f, -0.57f), SkullWidth = 0.215f, Nose = new(0, 0.558f, -0.74f),
        Snout = 0.09f, HipX = 0.092f, FrontHip = 0.48f, BackHip = 0.5f, Knee = 0.23f, LegWidth = 0.066f, Paw = 0.088f,
    };

    /// <summary>Cozumel-Waschbär: klein, mit breitem Kopf und kurzer Schnauze.</summary>
    private static readonly PawShape CozumelShape = RaccoonShape with
    {
        RumpSize = new(0.105f, 0.15f), BellySize = new(0.115f, 0.16f), SkullWidth = 0.275f, Nose = new(0, 0.44f, -0.655f), Snout = 0.1f,
    };

    private static readonly PawShape HyenaShape = new(
        new(0, 0.55f, 0.44f, 0.24f), new(0, 0.62f, 0.12f, 0.285f), new(0, 0.73f, -0.38f, 0.33f), new(0.09f, 0.12f), new(0.1f, 0.14f), new(0.13f, 0.2f),
        new(0, 0.74f, -0.3f), new(0, 0.86f, -0.52f), 0.24f, new(0, 0.89f, -0.5f), new(0, 0.885f, -0.71f), 0.235f, new(0, 0.8f, -0.89f), 0.115f,
        0.12f, 0.64f, 0.52f, 0.27f, -0.27f, 0.32f, 0.1f, 0.11f);

    /// <summary>Streifenhyäne: leichter gebaut, mit schmalerem Kopf.</summary>
    private static readonly PawShape StripedShape = HyenaShape with
    {
        RumpSize = new(0.08f, 0.11f), BellySize = new(0.09f, 0.125f), ChestSize = new(0.115f, 0.175f), NeckWidth = 0.181f, SkullWidth = 0.205f, Snout = 0.1f, LegWidth = 0.083f, Paw = 0.098f, HipX = 0.112f,
    };

    /// <summary>Fell und Fellfarben eines der drei.</summary>
    private sealed record PawCoats(Paint Body, Paint Neck, Paint Face, Paint Muzzle, Paint Leg, Paint PawPaint, Paint Ear, Paint Tail);

    /// <summary>Die gemeinsamen Teile: Rumpf, Hals, Schädel, Schnauze, Kiefer, Nase, Läufe und Pfoten.</summary>
    private static (Vector3 Neck, Vector3 Head, Vector3 Mouth) Paws(FigureBuilder b, PawShape s, PawCoats c, float high, float big, float wide, Vector3 nose, Action<Func<Vector3, Vector3>> ears,
        Action tail, Vector2 eye, Vector3 eyeAt, Vector3 iris, float earUp)
    {
        Vector3 V(float x, float y, float z) => new(x, y * high, z);
        Vector3 At(Vector3 p) => V(p.X, p.Y, p.Z);
        var middle = (s.Skull0 + s.Skull1) / 2;
        var about = At(s.Neck1);
        Vector3 Grown(Vector3 p) => about + (p - about) * big;
        Spine(b, body: V(0, s.Belly.Y, 0), neck: At(s.Neck0), head: about, jaw: At(s.Skull1 + new Vector3(0, -0.07f, 0.06f)), eyes: Grown(At(eyeAt)),
            ear: Grown(At(new Vector3(0.065f, s.Skull0.Y + earUp, s.Skull0.Z - 0.07f))), tail: At(new Vector3(0, s.Rump.Y + 0.03f, s.Rump.Z - 0.01f)),
            tailTip: At(new Vector3(0, s.Rump.Y - 0.13f, s.Rump.Z + 0.22f)));
        float ankle = 0.045f;
        LegPivots(b, Joint.FrontLeft, V(s.HipX, s.FrontHip, s.FrontZ), V(s.HipX, s.Knee, s.FrontZ - 0.015f), V(s.HipX, ankle, s.FrontZ - 0.04f));
        LegPivots(b, Joint.BackLeft, V(s.HipX, s.BackHip, s.BackZ), V(s.HipX, s.Knee, s.BackZ + 0.09f), V(s.HipX, ankle, s.BackZ + 0.02f));

        void Trunk(Vector4 from, Vector4 to, Vector2 size) =>
            b.Beam(Joint.Body, V(from.X, from.Y, from.Z), V(to.X, to.Y, to.Z), (from.W + to.W) / 2 * wide, size.X, size.Y, c.Body);
        Trunk(s.Rump, s.Belly, s.RumpSize);
        Trunk(s.Belly with { Z = s.Belly.Z + 0.1f }, s.Belly with { Z = s.Belly.Z - 0.22f }, s.BellySize);
        Trunk(s.Belly with { Z = s.Belly.Z - 0.14f }, s.Chest, s.ChestSize);

        b.Beam(Joint.Neck, At(s.Neck0), At(s.Neck1), s.NeckWidth * wide, s.NeckWidth * 0.48f, s.NeckWidth * 0.52f, c.Neck);

        void Head()
        {
            b.Beam(Joint.Head, At(s.Skull0), At(s.Skull1), s.SkullWidth, s.SkullWidth * 0.38f, s.SkullWidth * 0.42f, c.Face);
            var snoutFrom = At(new Vector3(0, s.Skull1.Y - 0.025f, s.Skull1.Z + 0.035f));
            b.Beam(Joint.Head, snoutFrom, At(s.Nose), s.Snout, s.Snout * 0.42f, s.Snout * 0.45f, c.Muzzle);
            b.Beam(Joint.Head, At(s.Nose + new Vector3(0, 0.018f, 0.018f)), At(s.Nose + new Vector3(0, 0.013f, -0.016f)), s.Snout * 0.58f, 0.022f, 0.024f, (p, _) => Coat.Grain(nose, p));
            b.Beam(Joint.Jaw, At(s.Skull1 + new Vector3(0, -0.085f, 0.03f)), At(s.Nose + new Vector3(0, -s.Snout * 0.55f, 0.045f)), s.Snout * 0.8f, 0.022f, 0.026f, c.Muzzle);
            ears(At);
        }
        b.Scaled(about, big, Head);
        SquareEyes(b, Grown(At(eyeAt)), eye * big, iris);

        tail();

        float leg = s.LegWidth * wide;
        FigureBuilder.Both(side =>
        {
            Vector3 L(float x, float y, float z) => V(side * x, y, z);
            var (up, low, foot) = (Of(side, Joint.FrontLeft), Of(side, Joint.FrontLeftLower), Of(side, Joint.FrontLeftFoot));
            b.Beam(up, L(s.HipX + 0.015f, s.FrontHip + 0.08f, s.FrontZ + 0.05f), L(s.HipX + 0.005f, s.Knee + 0.04f, s.FrontZ - 0.015f), leg * 1.15f, leg * 0.75f, leg * 0.75f, c.Leg);
            b.Beam(low, L(s.HipX, s.Knee + 0.07f, s.FrontZ - 0.015f), L(s.HipX, ankle + 0.03f, s.FrontZ - 0.02f), leg * 0.82f, leg * 0.42f, leg * 0.42f, c.Leg);
            Paw(foot, side, s.FrontZ - 0.035f);
            (up, low, foot) = (Of(side, Joint.BackLeft), Of(side, Joint.BackLeftLower), Of(side, Joint.BackLeftFoot));
            b.Beam(up, L(s.HipX + 0.01f, s.BackHip + 0.07f, s.BackZ - 0.01f), L(s.HipX + 0.005f, s.Knee + 0.04f, s.BackZ + 0.08f), leg * 1.3f, leg * 0.95f, leg * 0.85f, c.Leg);
            b.Beam(low, L(s.HipX, s.Knee + 0.07f, s.BackZ + 0.09f), L(s.HipX, ankle + 0.03f, s.BackZ + 0.02f), leg * 0.8f, leg * 0.4f, leg * 0.4f, c.Leg);
            Paw(foot, side, s.BackZ + 0.01f);
        });

        void Paw(Joint foot, int side, float z) =>
            b.Beam(foot, V(side * s.HipX, 0.03f, z + 0.035f * high), V(side * s.HipX, 0.03f, z - 0.065f * high), s.Paw, 0.03f, 0.03f, c.PawPaint);
        return (At(s.Neck0), about, Grown(At(s.Nose + new Vector3(0, -0.05f, 0))));
    }

    /// <summary>
    /// Der Fuchs ist schlank und rotorange, mit weißem Latz und Bauch, schwarzen Läufen, großen spitzen Ohren mit schwarzen Rücken und einem langen
    /// buschigen Schwanz mit weißer Spitze. Die Welpen sind noch graubraun. Der Polarfuchs ist rundum weiß, mit kleinen runden Ohren und kurzer
    /// Schnauze; seine Welpen sind graubraun.
    /// </summary>
    private static Figure Fox(byte variant, byte breed)
    {
        bool male = variant == Livestock.Male, pup = Livestock.IsYoung(variant), arctic = breed == Breeds.ArcticFox;
        var b = new FigureBuilder();
        var orange = Coat.Rgb(arctic ? pup ? 0x86807A : male ? 0xDAE0E2 : 0xE6E9E8 : pup ? 0x7E6251 : male ? 0xC45E25 : 0xCB6C30);
        var deep = Coat.Rgb(arctic ? pup ? 0x67625E : male ? 0xB9C3C9 : 0xC9D0D2 : pup ? 0x5C4639 : male ? 0x97431A : 0xA04C20);
        var white = Coat.Rgb(arctic ? pup ? 0xB3AEA7 : 0xF6F5F0 : pup ? 0xC7BEB0 : 0xEEE7D9);
        var black = Coat.Rgb(0x1E1714);
        var socks = arctic ? white : black; // Läufe, Pfoten und Ohrrücken
        Vector3 Fur(Vector3 c, Vector3 p, Vector3 n, float strength = 1) => Coat.Pelt(c, p, n, new Vector3(0, -0.5f, 1), strength);
        float high = (pup ? 0.8f : 1) * (arctic ? 0.9f : 1); // der Polarfuchs steht auf kürzeren Läufen

        Vector3 Body(Vector3 p, Vector3 n)
        {
            float y = p.Y / high + 0.05f * (Coat.Noise(p, 11) - 0.5f);
            var c = Coat.Mix(orange, deep, Coat.Step(0.65f, 0.75f, y) * 0.8f);
            c = Coat.Mix(c, white, Coat.Step(0.55f, 0.47f, y));
            return Fur(c, p, n);
        }
        Vector3 Neck(Vector3 p, Vector3 n)
        {
            float y = p.Y / high;
            var c = Coat.Mix(orange, deep, Coat.Step(0.76f, 0.84f, y) * 0.6f);
            c = Coat.Mix(c, white, Coat.Step(0.68f, 0.6f, y) * Coat.Step(-0.3f, -0.42f, p.Z));
            return Fur(c, p, n, 1.2f);
        }
        Vector3 Face(Vector3 p, Vector3 n)
        {
            float y = p.Y / high;
            var c = Coat.Mix(orange, deep, Coat.Step(0.8f, 0.87f, y) * 0.5f);
            c = Coat.Mix(c, white, Coat.Step(0.765f, 0.73f, y)); // Wangen und Kehle weiß
            return Fur(c, p, n, 0.7f);
        }
        Vector3 Muzzle(Vector3 p, Vector3 n)
        {
            float y = p.Y / high;
            var c = Coat.Mix(orange, deep, 0.25f);
            c = Coat.Mix(c, white, Coat.Step(0.735f, 0.705f, y));
            return Fur(c, p, n, 0.6f);
        }
        Vector3 Leg(Vector3 p, Vector3 n)
        {
            float y = p.Y / high + 0.04f * (Coat.Noise(p, 13) - 0.5f);
            return Fur(Coat.Mix(socks, orange, Coat.Step(0.2f, 0.34f, y)), p, n, 0.8f); // schwarze „Socken“
        }
        Vector3 Paw(Vector3 p, Vector3 n) => Fur(arctic ? Coat.Mix(white, deep, 0.35f) : black, p, n, arctic ? 1.2f : 0.6f);
        // beim Polarfuchs ist das Ohr innen graubraun, sonst ginge es im weißen Fell unter
        var lining = Coat.Rgb(pup ? 0x4E4845 : 0x8F8784);
        Vector3 Ear(Vector3 p, Vector3 n) => Fur(n.Z < -0.6f ? arctic ? lining : Coat.Mix(white, orange, 0.25f) : arctic ? orange : black, p, n, 0.6f);
        Vector3 Brush(Vector3 p, Vector3 n)
        {
            float z = p.Z + 0.05f * (Coat.Noise(p, 15) - 0.5f);
            return Fur(Coat.Mix(Coat.Mix(orange, deep, n.Y > 0.4f ? 0.5f : 0.1f), white, Coat.Step(0.8f, 0.88f, z)), p, n, 1.4f);
        }

        // Der Polarfuchs ist gedrungen im dicken Winterfell, mit kürzerer Schnauze, kräftigen Läufen und pelzigen Pfoten
        var s = arctic ? FoxShape with
        {
            Nose = new(0, 0.722f, -0.812f), Snout = 0.084f, NeckWidth = 0.2f, SkullWidth = 0.198f, LegWidth = 0.072f, Paw = 0.098f,
            RumpSize = new(0.085f, 0.12f), BellySize = new(0.092f, 0.14f), ChestSize = new(0.115f, 0.175f),
        } : FoxShape;
        Paws(b, s, new PawCoats(Body, Neck, Face, Muzzle, Leg, Paw, Ear, Brush), high, pup ? 1.28f : male ? 1.06f : 1, pup ? 1.15f : male ? 1.22f : 1.16f, black,
            at => FigureBuilder.Both(side =>
            {
                var root = at(new Vector3(side * 0.065f, s.Skull0.Y + 0.05f, s.Skull0.Z - 0.08f));
                float e = pup ? 0.75f : 1;
                if (!arctic)
                {
                    b.Beam(Of(side, Joint.EarLeft), root, root + new Vector3(side * 0.02f, 0.075f, 0.01f) * e, 0.085f * e, 0.016f, 0.016f, Ear, side * -0.5f);
                    b.Beam(Of(side, Joint.EarLeft), root + new Vector3(side * 0.018f, 0.062f, 0.009f) * e, root + new Vector3(side * 0.038f, 0.14f, 0.02f) * e, 0.048f * e, 0.012f, 0.012f, Ear, side * -0.5f);
                    return;
                }
                // kleine, dicke, runde Ohren
                b.Box(Of(side, Joint.EarLeft), root + new Vector3(side * 0.012f, 0.03f, 0.004f) * e, new Vector3(0.074f, 0.062f, 0.044f) * e, Ear, 0.08f, 0, side * -0.45f);
                b.Box(Of(side, Joint.EarLeft), root + new Vector3(side * 0.027f, 0.066f, 0.008f) * e, new Vector3(0.046f, 0.032f, 0.036f) * e, Ear, 0.08f, 0, side * -0.45f);
                // dicke Backen mit langen Haaren
                var cheek = at(new Vector3(side * 0.092f, s.Skull0.Y - 0.035f, s.Skull0.Z - 0.035f));
                b.Beam(Joint.Head, cheek, cheek + new Vector3(side * 0.008f, -0.004f, -0.095f), 0.045f, 0.04f, 0.045f, Face);
                b.Fringe(Joint.Head, cheek + new Vector3(side * 0.02f, -0.038f, 0.012f), cheek + new Vector3(side * 0.022f, -0.042f, -0.085f), new(side * 0.6f, -0.7f, 0.4f), 0.065f, Face, 1);
            }),
            () =>
            {
                Vector3 T(float y, float z) => new(0, y * high, z);
                float bush = arctic ? 1.28f : 1;
                b.Beam(Joint.Tail, T(0.64f, 0.4f), T(0.5f, 0.66f), 0.12f * bush, 0.06f * bush, 0.06f * bush, Brush);
                b.Beam(Joint.TailTip, T(0.52f, 0.62f), T(0.38f, 0.86f), 0.15f * bush, 0.072f * bush, 0.078f * bush, Brush);
                b.Beam(Joint.TailTip, T(0.4f, 0.83f), T(0.35f, 0.95f), 0.085f * bush, 0.04f * bush, 0.042f * bush, Brush);
                if (!arctic) return;
                // langes Winterfell: Kragen an der Brust, Fransen am Bauch und am Schwanz
                FigureBuilder.Both(side =>
                {
                    b.Fringe(Joint.Neck, new(side * 0.07f, 0.6f * high, -0.3f), new(side * 0.05f, 0.67f * high, -0.47f), new(side * 0.2f, -1, -0.1f), 0.085f, Neck, 0.95f);
                    b.Fringe(Joint.Body, new(side * 0.11f, 0.49f * high, -0.36f), new(side * 0.1f, 0.48f * high, 0.34f), new(side * 0.3f, -1, 0.15f), 0.07f, Body, 0.75f);
                    b.Fringe(Joint.TailTip, new(side * 0.075f, 0.47f * high, 0.63f), new(side * 0.072f, 0.36f * high, 0.84f), new(side * 0.4f, -0.8f, 0.45f), 0.075f, Brush, 0.8f);
                });
            },
            arctic ? new Vector2(0.036f, 0.029f) : new Vector2(0.03f, 0.022f), new Vector3(arctic ? 0.101f : 0.094f, s.Skull0.Y + 0.008f, s.Skull1.Z + 0.015f), Coat.Rgb(arctic ? 0x3E2A14 : 0xC9922E), 0.1f);

        return b.Build(new Gait(GaitKind.Walker) { LegLength = 0.55f * high, Stride = 0.82f * high, RunNeck = -0.3f, TailSwing = 0.18f, TailRun = 0.9f, Droop = pup ? 0.45f : 0.6f, Flex = 0.14f, Strike = StrikeKind.Bite },
            Livestock.Scale(variant) * 0.7f);
    }

    /// <summary>
    /// Der Waschbär ist gedrungen und grau, mit hohem rundem Rücken, schwarzer Maske in hellem Gesicht, runden Ohren, dunklen Pfoten und geringeltem
    /// Schwanz. Der Krabbenwaschbär steht rotbraun und kurzhaarig auf hohen schwarzen Läufen, mit dünnem Schwanz; der Cozumel-Waschbär ist klein und blass, mit
    /// kurzer Schnauze und goldgelbem Schwanz.
    /// </summary>
    private static Figure Raccoon(byte variant, byte breed)
    {
        bool male = variant == Livestock.Male, pup = Livestock.IsYoung(variant), crab = breed == Breeds.CrabEater, dwarf = breed == Breeds.Cozumel;
        var b = new FigureBuilder();
        var grey = Coat.Rgb(crab ? pup ? 0x9A7552 : male ? 0x8A5F3C : 0x956A45 : dwarf ? pup ? 0xBBB19C : male ? 0xAFA48D : 0xB8AD97 : pup ? 0x8A857C : male ? 0x74706A : 0x7E7A72);
        var dark = Coat.Rgb(crab ? pup ? 0x5E4430 : 0x452E1E : dwarf ? 0x857A66 : pup ? 0x55514B : 0x46423D);
        var light = Coat.Rgb(crab ? 0xDCC39A : dwarf ? 0xEEE7D6 : 0xD5CFC1);
        var gold = Coat.Rgb(crab ? 0xC08A4C : dwarf ? 0xDF9E38 : 0x7E7A72); // Schwanz zwischen den Ringen
        var black = Coat.Rgb(0x1C1917);
        Vector3 Fur(Vector3 c, Vector3 p, Vector3 n, float strength = 1) => Coat.Pelt(c, p, n, new Vector3(0, -0.4f, 1), strength);
        float high = pup ? 0.86f : 1, up = crab ? 0.13f : 0, coat = crab ? 0.7f : 1.3f; // der Kopf sitzt beim Krabbenwaschbären höher

        Vector3 Body(Vector3 p, Vector3 n)
        {
            float y = p.Y / high - up * 0.6f + 0.07f * (Coat.Noise(p, 10) - 0.5f);
            var c = Coat.Mix(grey, dark, Coat.Step(0.57f, 0.68f, y) * 0.75f + 0.3f * Coat.Step(0.55f, 0.85f, Coat.Noise(p, 9, 3)));
            c = Coat.Mix(c, light, Coat.Step(0.4f, 0.31f, y) * 0.7f);
            return Fur(c, p, n, coat);
        }
        Vector3 Face(Vector3 p, Vector3 n)
        {
            float y = p.Y / high - up, x = MathF.Abs(p.X);
            // Maske: schwarzes Band quer über die Augen, heller Saum darüber, weiße Schnauzenseiten darunter
            var c = Coat.Mix(grey, light, Coat.Step(0.548f, 0.562f, y) * Coat.Step(0.592f, 0.578f, y) * Coat.Step(0.02f, 0.04f, x));
            if (y is > 0.48f and < 0.55f && x > 0.018f) c = black;
            else if (y <= 0.48f) c = light;
            if (x < 0.02f && y > 0.47f) c = dark; // dunkler Strich die Stirn hinab
            return Fur(c, p, n, 0.6f);
        }
        Vector3 Muzzle(Vector3 p, Vector3 n)
        {
            float y = p.Y / high - up;
            var c = Coat.Mix(light, dark, Coat.Step(0.455f, 0.475f, y) * Coat.Step(0.02f, 0.008f, MathF.Abs(p.X)) * 0.9f);
            return Fur(c, p, n, 0.5f);
        }
        Vector3 Leg(Vector3 p, Vector3 n) => Fur(Coat.Mix(dwarf ? dark : black, grey, Coat.Step(crab ? 0.36f : 0.16f, crab ? 0.5f : 0.28f, p.Y / high)), p, n, crab ? 0.6f : 0.9f);
        Vector3 Paw(Vector3 p, Vector3 n) => Fur(dwarf ? Coat.Mix(dark, black, 0.35f) : black, p, n, 0.5f);
        Vector3 Ear(Vector3 p, Vector3 n) => Fur(n.Z < -0.6f && MathF.Abs(p.X) < 0.14f ? dark : light, p, n, 0.5f);
        // Ringe nach der Länge des Schwanzes
        Vector3 Ringed(Vector3 p, Vector3 n)
        {
            float along = p.Z - 0.34f;
            bool ring = ((int)MathF.Floor(along * 11.5f) & 1) == 1;
            var band = breed == 0 ? grey : gold;
            return Fur(along > 0.43f ? dwarf ? Coat.Mix(gold, black, 0.6f) : black : ring ? dwarf ? Coat.Mix(gold, dark, 0.5f) : black : band, p, n, crab ? 0.9f : 1.3f);
        }

        var s = crab ? CrabEaterShape : dwarf ? CozumelShape : RaccoonShape;
        float tail = crab ? 0.68f : 1;
        var (neck, poll, mouth) = Paws(b, s, new PawCoats(Body, Body, Face, Muzzle, Leg, Paw, Ear, Ringed), high, pup ? 1.18f : male ? 1.04f : 1, pup ? 1 : male ? 1.08f : 1, black,
            at => FigureBuilder.Both(side =>
            {
                var root = at(new Vector3(side * 0.088f, s.Skull0.Y + 0.06f, s.Skull0.Z - 0.06f));
                b.Beam(Of(side, Joint.EarLeft), root, root + new Vector3(side * 0.012f, 0.048f, 0), 0.076f, 0.016f, 0.016f, Ear, side * -0.4f);
                b.Beam(Of(side, Joint.EarLeft), root + new Vector3(side * 0.012f, 0.038f, 0), root + new Vector3(side * 0.02f, 0.068f, 0), 0.046f, 0.012f, 0.012f, Ear, side * -0.4f);
            }),
            () =>
            {
                Vector3 T(float y, float z) => new(0, y * high, z);
                float lift = crab ? 0.08f : 0;
                b.Beam(Joint.Tail, T(0.5f + lift, 0.34f), T(0.42f + lift, 0.56f), 0.135f * tail, 0.065f * tail, 0.065f * tail, Ringed);
                b.Beam(Joint.TailTip, T(0.43f + lift, 0.53f), T(0.35f + lift, 0.73f), 0.145f * tail, 0.07f * tail, 0.07f * tail, Ringed);
                b.Beam(Joint.TailTip, T(0.36f + lift, 0.7f), T(0.33f + lift, 0.83f), 0.1f * tail, 0.048f * tail, 0.05f * tail, Ringed);
            },
            new Vector2(0.032f, 0.026f), new Vector3(s.SkullWidth / 2 + 0.001f, s.Skull0.Y - 0.002f, s.Skull1.Z + 0.035f), Coat.Rgb(0x2A201B), 0.1f);

        // der Waschbär sucht mit der Nase am Boden
        const float Bend = 0.7f;
        float sag = crab ? 0.1f : 0.04f;
        return b.Build(new Gait(GaitKind.Walker)
        {
            LegLength = (crab ? 0.49f : 0.38f) * high, Stride = (crab ? 0.7f : 0.56f) * high, RunNeck = -0.15f, TailSwing = 0.12f, TailRun = 0.5f, Droop = pup ? 0.2f : 0.5f, Flex = 0.12f, Strike = StrikeKind.Bite,
            Graze = (Lowered(neck, poll, mouth, Bend, sag), Bend), GrazeDrop = sag,
        },
            Livestock.Scale(variant) * 0.74f * (float)Breeds.Of(EntityKind.Raccoon, breed)!.Size);
    }

    /// <summary>
    /// Die Hyäne steht vorn höher als hinten, mit dickem Hals, breitem Kopf, dunkler Schnauze, runden Ohren, einer Nackenmähne, Tüpfelfell und kurzem
    /// Schwanz mit dunkler Quaste. Die Welpen sind braun und noch ungetüpfelt. Die Streifenhyäne ist leichter und hellgrau mit schwarzen Querstreifen, schwarzer Kehle,
    /// spitzen Ohren und einer hohen Mähne bis zum Schwanz; die Schabrackenhyäne dunkelbraun und zottig mit hellem Kragen und gestreiften Läufen.
    /// </summary>
    private static Figure Hyena(byte variant, byte breed)
    {
        bool male = variant == Livestock.Male, pup = Livestock.IsYoung(variant), striped = breed == Breeds.Striped, brown = breed == Breeds.BrownHyena, pointed = striped || brown;
        var b = new FigureBuilder();
        var sand = Coat.Rgb(striped ? pup ? 0xBDB096 : male ? 0xB9AB8E : 0xC2B497 : brown ? pup ? 0x6E5A48 : male ? 0x463427 : 0x4E3A2B : pup ? 0x93785E : male ? 0x97815F : 0xA18A66);
        var dark = Coat.Rgb(striped ? 0x2A231D : brown ? 0x2A1E17 : pup ? 0x62503F : 0x4C3C2C);
        var spot = Coat.Rgb(0x352820);
        var light = Coat.Rgb(striped ? 0xD8CDB2 : brown ? pup ? 0x9C8A70 : 0xCDB88E : pup ? 0xB09A80 : 0xC4B293);
        var shank = Coat.Rgb(striped ? 0xBFB295 : pup ? 0x9A8A75 : 0xA5977F); // helle Läufe mit dunklen Ringen
        var black = Coat.Rgb(0x1D1713);
        Vector3 Fur(Vector3 c, Vector3 p, Vector3 n, float strength = 1) => Coat.Pelt(c, p, n, new Vector3(0, -0.5f, 1), strength);
        float high = pup ? 0.76f : 1;

        Vector3 Spotted(Vector3 c, Vector3 p)
        {
            if (striped)
            {
                // schwarze Querstreifen, leicht gewellt; am Rücken laufen sie zusammen
                float wave = p.Z * 10.5f + 0.9f * (Coat.Noise(p, 7, 5) - 0.5f) + MathF.Abs(p.Y / high - 0.66f) * 1.2f, cut = wave - MathF.Floor(wave);
                return Coat.Mix(c, dark, Coat.Step(0.36f, 0.3f, cut) * (pup ? 0.8f : 0.92f));
            }
            if (pup || brown) return c;
            float patch = Coat.Noise(p, 11, 5);
            return Coat.Mix(c, spot, Coat.Step(0.62f, 0.7f, patch) * 0.9f);
        }
        Vector3 Body(Vector3 p, Vector3 n)
        {
            float y = p.Y / high + 0.06f * (Coat.Noise(p, 10) - 0.5f);
            var c = Coat.Mix(sand, light, Coat.Step(0.53f, 0.43f, y) * (brown ? 0.12f : 1));
            c = Spotted(c, p);
            if (brown && !pup) return Coat.Strands(Fur(c, p, n, 1.4f), Coat.Rgb(0x8A6D50), p, n, new Vector3(0, -0.8f, 0.6f), 0.2f);
            c = Coat.Mix(c, dark, Coat.Step(0.8f, 0.86f, y) * 0.55f);
            return Fur(c, p, n, 1.2f);
        }
        Vector3 Neck(Vector3 p, Vector3 n) => brown ? Fur(Coat.Mix(light, sand, 0.12f + 0.35f * Coat.Step(0.55f, 0.75f, Coat.Noise(p, 12, 2))), p, n, 1.4f) // heller Kragen
            : striped && n.Y < -0.3f ? Fur(dark, p, n, 0.9f) // schwarze Kehle
            : Fur(Coat.Mix(Spotted(sand, p), dark, Coat.Step(0.89f, 0.96f, p.Y / high) * 0.8f), p, n, 1.2f);
        Vector3 Face(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(sand, dark, Coat.Step(-0.66f, -0.74f, p.Z) * 0.35f);
            if (brown) return Fur(Coat.Mix(c, light, Coat.Step(0.9f, 0.96f, p.Y / high) * 0.35f), p, n, 0.7f);
            if (striped && n.Y > -0.5f && (MathF.Abs(p.Z + 0.56f) < 0.014f || MathF.Abs(p.Z + 0.615f) < 0.012f) && MathF.Abs(p.X) > 0.03f) c = dark; // zwei Wangenstriche
            return Fur(Coat.Mix(c, light, Coat.Step(0.86f, 0.8f, p.Y / high) * 0.7f), p, n, 0.7f);
        }
        // braun mit hellem Kinn, nur vorn dunkler: ganz schwarz wirkte sie wie ein Klotz vor dem Gesicht
        Vector3 Muzzle(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(Coat.Mix(sand, dark, 0.55f), dark, Coat.Step(-0.8f, -0.9f, p.Z));
            return Fur(Coat.Mix(c, light, Coat.Step(0.762f, 0.74f, p.Y / high) * (pointed ? 0.2f : 0.75f)), p, n, 0.6f);
        }
        Vector3 Leg(Vector3 p, Vector3 n)
        {
            float y = p.Y / high;
            if (pointed)
            {
                float ring = y * 13 + 0.5f * Coat.Noise(p, 9, 6);
                var pole = Coat.Mix(shank, dark, Coat.Step(0.4f, 0.33f, ring - MathF.Floor(ring)) * 0.95f);
                return Fur(Coat.Mix(pole, striped ? Spotted(sand, p) : sand, Coat.Step(0.4f, 0.54f, y)), p, n, 0.9f);
            }
            var c = Coat.Mix(dark, Spotted(sand, p), Coat.Step(0.14f, 0.38f, y));
            return Fur(c, p, n, 0.9f);
        }
        Vector3 Paw(Vector3 p, Vector3 n) => Fur(pointed ? Coat.Mix(shank, dark, 0.45f) : Coat.Mix(dark, black, 0.4f), p, n, 0.6f);
        Vector3 Ear(Vector3 p, Vector3 n) => Fur(n.Z < -0.6f ? Coat.Mix(sand, light, 0.3f) : dark, p, n, 0.5f);
        Vector3 Tuft(Vector3 p, Vector3 n) => Fur(striped ? Coat.Mix(sand, dark, 0.25f + 0.5f * Coat.Step(0.5f, 0.7f, Coat.Noise(p, 14, 4))) : brown ? sand : Coat.Mix(sand, black, Coat.Step(0.47f, 0.4f, p.Y / high)), p, n, 1.4f);

        var s = striped ? StripedShape : HyenaShape;
        float bush = pointed ? 1.45f : 1;
        Paws(b, s, new PawCoats(Body, Neck, Face, Muzzle, Leg, Paw, Ear, Tuft), high, pup ? 1.26f : male ? 1.04f : 1.08f, pup ? 1.06f : male ? 1.1f : 1.08f, black,
            at => FigureBuilder.Both(side =>
            {
                var root = at(new Vector3(side * (striped ? 0.078f : 0.09f), s.Skull0.Y + 0.07f, s.Skull0.Z - 0.06f));
                if (pointed)
                {
                    // hoch und spitz
                    b.Beam(Of(side, Joint.EarLeft), root, root + new Vector3(side * 0.026f, 0.09f, 0.004f), 0.09f, 0.017f, 0.017f, Ear, side * -0.45f);
                    b.Beam(Of(side, Joint.EarLeft), root + new Vector3(side * 0.024f, 0.076f, 0.003f), root + new Vector3(side * 0.046f, 0.165f, 0.01f), 0.052f, 0.013f, 0.013f, Ear, side * -0.45f);
                    return;
                }
                b.Beam(Of(side, Joint.EarLeft), root, root + new Vector3(side * 0.028f, 0.075f, 0), 0.105f, 0.018f, 0.018f, Ear, side * -0.55f);
                b.Beam(Of(side, Joint.EarLeft), root + new Vector3(side * 0.025f, 0.062f, 0), root + new Vector3(side * 0.042f, 0.11f, 0), 0.066f, 0.014f, 0.014f, Ear, side * -0.55f);
            }),
            () =>
            {
                Vector3 T(float y, float z) => new(0, y * high, z);
                b.Beam(Joint.Tail, T(0.62f, 0.42f), T(0.48f, 0.53f), 0.075f * bush, 0.036f * bush, 0.04f * bush, Tuft);
                b.Beam(Joint.TailTip, T(0.5f, 0.52f), T(pointed ? 0.28f : 0.34f, pointed ? 0.6f : 0.58f), 0.095f * bush, 0.045f * bush, 0.05f * bush, Tuft);
            },
            new Vector2(0.032f, 0.024f), new Vector3(s.SkullWidth / 2 + 0.0025f, s.Skull0.Y + 0.01f, s.Skull1.Z + 0.015f), Coat.Rgb(0x3A2416), 0.12f);

        // Nackenmähne: eine Fransenreihe vom Hinterkopf bis hinter die Schultern
        if (pointed)
        {
            // hohe Mähne über den ganzen Rücken, zwei Reihen dicht nebeneinander, dazu beim dunklen Tier lange Haare an Hals und Flanken
            Vector3 M(float x, float y, float z) => new(x, y * high, z);
            float tall = pup ? 0.45f : 1;
            Vector3 Crest(Vector3 p, Vector3 n) => Fur(brown ? Coat.Mix(light, sand, Coat.Step(-0.4f, -0.15f, p.Z)) : Coat.Mix(sand, dark, 0.35f + 0.6f * Coat.Step(0.4f, 0.6f, Coat.Noise(p, 20, 7))), p, n, 1.2f);
            FigureBuilder.Both(side =>
            {
                b.Fringe(Joint.Neck, M(side * 0.02f, s.Neck1.Y + 0.09f, s.Neck1.Z + 0.03f), M(side * 0.024f, s.Neck0.Y + 0.09f, s.Neck0.Z + 0.02f), new(side * 0.12f, 1, 0.5f), (striped ? 0.2f : 0.15f) * tall, Crest, 1);
                b.Fringe(Joint.Body, M(side * 0.024f, s.Chest.Y + 0.1f, s.Chest.Z + 0.08f), M(side * 0.028f, s.Belly.Y + 0.09f, s.Belly.Z), new(side * 0.12f, 1, 0.6f), (striped ? 0.19f : 0.13f) * tall, Crest, 1);
                b.Fringe(Joint.Body, M(side * 0.026f, s.Belly.Y + 0.09f, s.Belly.Z + 0.01f), M(side * 0.022f, s.Rump.Y + 0.075f, s.Rump.Z - 0.03f), new(side * 0.12f, 1, 0.7f), (striped ? 0.15f : 0.1f) * tall, Crest, 1);
                if (!brown || pup) return;
                for (int row = 0; row < 2; row++)
                {
                    float x = 0.118f + 0.03f * row, y = -0.03f - 0.075f * row;
                    b.Fringe(Joint.Neck, M(side * (x + 0.012f), s.Neck1.Y + 0.03f + y, s.Neck1.Z + 0.05f), M(side * (x + 0.012f), s.Neck0.Y + 0.05f + y, s.Neck0.Z + 0.02f), new(side * 0.28f, -1, 0.25f), 0.17f, Neck, 1);
                    b.Fringe(Joint.Body, M(side * (0.15f + 0.012f * row), s.Belly.Y + 0.06f + y, s.Chest.Z + 0.1f), M(side * (0.125f + 0.012f * row), s.Belly.Y + 0.02f + y, s.Rump.Z - 0.04f), new(side * (0.2f + 0.07f * row), -1, 0.3f), 0.17f, Body, 0.95f);
                }
            });
        }
        else if (!pup)
        {
            Vector3 M(float y, float z) => new(0, y * high, z);
            b.Fringe(Joint.Neck, M(s.Neck1.Y + 0.11f, s.Neck1.Z + 0.03f), M(s.Neck0.Y + 0.1f, s.Neck0.Z + 0.02f), new(0, 1, 0.45f), 0.1f, Neck, 0.95f);
            b.Fringe(Joint.Body, M(s.Chest.Y + 0.11f, s.Chest.Z + 0.08f), M(s.Belly.Y + 0.12f, s.Belly.Z), new(0, 1, 0.6f), 0.085f, Body, 0.9f);
        }

        return b.Build(new Gait(GaitKind.Walker) { LegLength = 0.6f * high, Stride = 0.92f * high, RunNeck = -0.2f, TailSwing = 0.14f, TailRun = 0.5f, Droop = pup ? 0.45f : 0.7f, Flex = 0.1f, Strike = StrikeKind.Bite },
            Livestock.Scale(variant) * 0.95f * (float)Breeds.Of(EntityKind.Hyena, breed)!.Size);
    }
}
