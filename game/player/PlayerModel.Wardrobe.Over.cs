using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Players;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Was über Kleidung und Rüstung liegt: Umhänge, Schals, Schärpen und Kragen (Feld Schulter), Gürtel und Schürzen (Feld Gürtel) und die Anstecker auf der linken Brust.
/// Der Abstand wird an den fertigen Klötzchen gemessen (<see cref="Reach"/>), darum steckt nichts in dem, was darunterliegt. Was über die Hüfte hinab hängt, hängt an den
/// Rockgelenken und geht mit den Beinen.
/// </summary>
internal static partial class PlayerShapes
{
    /// <summary>Misst an den schon gebauten Teilen, wie weit sie vorn, hinten und seitlich stehen.</summary>
    private readonly struct Tape(Builder b, Frame f)
    {
        private BodyBuild Build => f == SlimFrame ? BodyBuild.Slim : BodyBuild.Broad;

        private float Bare(float y0) => y0 > 1.1f ? f.ChestDeep - 0.012f : y0 > 0.93f ? f.WaistDeep : f.HipDeep;

        public float Fore(float x0, float x1, float y0, float y1) => Reach(b.List, Build, 2, -1, new Vector3(x0, y0, 0), new Vector3(x1, y1, 0), Bare(y0));
        public float Rear(float x0, float x1, float y0, float y1) => Reach(b.List, Build, 2, 1, new Vector3(x0, y0, 0), new Vector3(x1, y1, 0), Bare(y0));
        public float Wide(float y0, float y1) => Reach(b.List, Build, 0, 1, new Vector3(0, y0, -0.1f), new Vector3(0, y1, 0.1f), y0 > 1.1f ? f.Chest : y0 > 0.93f ? f.Waist : f.Hip);
    }

    // ---------------- Schulter ----------------

    private static void GarbShoulder(Builder b, Frame f, Outfit o, Garb g)
    {
        const int slot = Garments.ShoulderSlot;
        var main = Paint(o, slot, g.Main);
        var second = Paint(o, slot, g.Second);
        var trim = Paint(o, slot, g.Trim);
        b.On(Bone.Body, Vector3.Zero);
        if (g.Look != Fashion.None) FashionShoulder(b, f, o, g, main, second, trim);
        else switch (g.Cut)
        {
            case GarbCut.Cloak: Cloak(b, f, o, g, main, second, trim); break;
            case GarbCut.Sash: SashWorn(b, f, main, second, trim); break;
            case GarbCut.Ruff: Ruff(b, f, o, main, second); break;
            case GarbCut.BibApron: BibApron(b, f, main, second, trim); break;
            case GarbCut.Scarf: ScarfWorn(b, f, o, main, second); break;
            case GarbCut.Neckerchief: Neckerchief(b, f, o, main, second); break;
            case GarbCut.Points: PointCollar(b, f, o, main, second, trim); break;
            case GarbCut.Shawl: Shawl(b, f, o, main, second); break;
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Oberkante dessen, was auf den Schultern liegt.</summary>
    private static float ShoulderTop(Outfit o) => 1.45f + MathF.Max(0.02f, TorsoOver(o)) * 0.6f;

    /// <summary>Umhang: über den Schultern geschlossen, der Rücken fällt in Bahnen; der untere Teil hängt an den Rockgelenken und geht mit.</summary>
    private static void Cloak(Builder b, Frame f, Outfit o, Garb g, Cloth main, Cloth second, Cloth trim)
    {
        var tape = new Tape(b, f);
        bool longHem = g.Has(Trimming.Long), mantle = g.Has(Trimming.Short), ermine = g.Has(Trimming.FurTrim), pauldrons = o.Armor[ArmorSpot.Shoulders].Any;
        float deep = ShoulderDeep(f, o) + (ermine ? 0.004f : 0), half = pauldrons ? f.Yoke : f.ShoulderX + f.Arm * 0.4f, top = ShoulderTop(o);
        var fold = main.Dark(0.2f);
        float upper = MathF.Max(deep, tape.Rear(-f.Chest, f.Chest, 1.19f, 1.42f) + 0.012f), low = MathF.Max(upper + 0.004f, tape.Rear(-f.Chest, f.Chest, 0.95f, 1.19f) + 0.012f),
            seat = MathF.Max(low + 0.004f, tape.Rear(-f.Hip, f.Hip, 0.74f, 0.95f) + 0.012f);
        b.Both(f.Neck + 0.012f, half, 1.428f, top, -(deep - 0.008f), upper, main);
        b.Mid(f.Neck + 0.02f, 1.43f, top, f.Neck, upper, main);
        // vorn: der Lodenumhang fällt bis zur Hüfte, die anderen nur über die Schultern
        float hang = longHem && !ermine ? 1.0f : 1.33f;
        float fore = MathF.Max(deep, tape.Fore(f.Chest - 0.09f, f.Chest, hang, 1.42f) + 0.01f);
        b.Both(f.Chest - 0.1f, f.Chest + (hang < 1.1f ? 0.004f : 0.026f), hang, 1.434f, -(fore + 0.002f), -(fore - 0.02f), main);
        if (hang < 1.1f) b.Both(f.Chest - 0.104f, f.Chest - 0.088f, hang + 0.002f, 1.432f, -(fore + 0.0055f), -(fore - 0.018f), second);
        if (mantle && !pauldrons) b.Both(half - 0.026f, half + 0.012f, 1.34f, 1.44f, -(deep - 0.03f), upper - 0.02f, main.Dark(0.05f));

        (float Y, float Half, float Z)[] rows = mantle ? [(0.98f, f.Chest + 0.07f, low + 0.006f), (1.19f, f.Chest + 0.056f, low), (1.446f, f.Chest + 0.05f, upper)]
            : [(0.735f, f.Chest + 0.056f, longHem ? MathF.Max(seat, tape.Rear(-f.Hip, f.Hip, 0.6f, 0.7f) + 0.012f) : seat), (0.95f, f.Chest + 0.052f, MathF.Max(low, seat - 0.004f)), (1.19f, f.Chest + 0.048f, low), (1.446f, f.Chest + 0.044f, upper)];
        b.Drop(main, Array.ConvertAll(rows, r => (r.Y, -r.Half, r.Half, r.Z - 0.02f, r.Z + 0.004f)));
        foreach (float x in (float[])[-0.62f, -0.22f, 0.22f, 0.62f])
            b.Drop(fold, Array.ConvertAll(rows, r => (r.Y, x * r.Half - 0.011f, x * r.Half + 0.011f, r.Z - 0.004f, r.Z + 0.011f)));
        if (mantle)
        {
            var hem = rows[0];
            b.Mid(hem.Half + 0.005f, 0.974f, 1.0f, hem.Z - 0.024f, hem.Z + 0.014f, second);
        }
        if (longHem)
        {
            float edge = 0.32f, spread = 0.1f;
            foreach (var hem in HemsOf(o)) spread = MathF.Max(spread, hem.Slope);
            b.On(Bone.CloakSeat, new Vector3(0, HipHeight, 0)); // hinter den Bahnen, im Schritt klafft so nichts; im Sitzen und im Sattel verborgen
            b.Mid(rows[0].Half, 0.62f, 0.74f, rows[0].Z - 0.02f, rows[0].Z + 0.003f, main);
            for (int side = -1; side <= 1; side += 2)
            {
                OnCloak(b, f, side);
                float step = side > 0 ? 0.008f : 0.006f;
                float Z(float y) => MathF.Max(rows[0].Z, tape.Rear(-f.Hip, f.Hip, y - 0.03f, y + 0.03f) + 0.01f) + (0.76f - y) * spread * 0.4f + step;
                float[] ys = [edge, 0.45f, 0.6f, 0.765f];
                float[] zs = Array.ConvertAll(ys, Z);
                for (int i = 2; i >= 0; i--) zs[i] = MathF.Max(zs[i], zs[i + 1]); // nach unten nie wieder hinein
                (float, float, float, float, float) Row(int i, float x0, float x1, float z0, float z1) => side > 0 ? (ys[i], x0, x1, zs[i] + z0, zs[i] + z1) : (ys[i], -x1, -x0, zs[i] + z0, zs[i] + z1);
                float W(int i) => f.Chest + 0.056f + (0.765f - ys[i]) * 0.1f;
                b.Drop(main, Row(0, -0.006f, W(0), -0.02f, 0.004f), Row(1, -0.006f, W(1), -0.02f, 0.004f), Row(2, -0.006f, W(2), -0.02f, 0.004f), Row(3, -0.006f, W(3), -0.02f, 0.004f));
                foreach (float x in (float[])[0.22f, 0.62f])
                    b.Drop(fold, Row(0, x * W(0) - 0.011f, x * W(0) + 0.011f, -0.004f, 0.011f), Row(1, x * W(1) - 0.011f, x * W(1) + 0.011f, -0.004f, 0.011f),
                        Row(2, x * W(2) - 0.011f, x * W(2) + 0.011f, -0.004f, 0.011f), Row(3, x * W(3) - 0.011f, x * W(3) + 0.011f, -0.004f, 0.011f));
                float tall = ermine ? 0.05f : 0.022f;
                b.Side(side, -0.008f, W(0) + 0.006f, edge - 0.006f, edge + tall, zs[0] - 0.026f, zs[0] + 0.016f, second);
                if (ermine) foreach (float x in (float[])[0.05f, 0.12f, 0.19f, 0.26f]) b.Side(side, x, x + 0.01f, edge + 0.012f, edge + 0.034f, zs[0], zs[0] + 0.0185f, new Cloth(new Color(0.12f, 0.1f, 0.1f), 0.3f));
            }
            b.On(Bone.Body, Vector3.Zero);
        }
        if (ermine) // breiter Hermelinkragen mit schwarzen Schwänzchen
        {
            b.Both(f.Neck + 0.004f, half - 0.01f, 1.41f, top + 0.014f, -(deep + 0.006f), upper + 0.006f, second);
            b.Mid(f.Neck + 0.03f, 1.412f, top + 0.012f, f.Neck, upper + 0.012f, second);
            float z = MathF.Max(deep + 0.006f, tape.Fore(-f.Chest, f.Chest, 1.3f, 1.42f) + 0.008f);
            b.Both(0.032f, f.Chest + 0.01f, 1.3f, 1.416f, -(z + 0.004f), -(z - 0.03f), second);
            b.Mid(f.Chest + 0.03f, 1.29f, 1.416f, upper - 0.02f, upper + 0.016f, second.Dark(0.03f));
            var tail = new Cloth(new Color(0.12f, 0.1f, 0.1f), 0.3f);
            foreach (var (x, y) in new (float, float)[] { (0.07f, 1.37f), (0.13f, 1.32f), (0.19f, 1.38f), (0.2f, 1.325f) })
            {
                b.Both(x, x + 0.011f, y, y + 0.024f, -(z + 0.0065f), -z, tail);
                b.Both(x - 0.02f, x - 0.009f, y - 0.01f, y + 0.014f, upper, upper + 0.0185f, tail);
            }
            b.Mid(0.05f, 1.385f, 1.397f, -(z + 0.012f), -z, trim);
            foreach (int s in (int[])[-1, 1]) Lens(b, new Vector3(s * 0.046f, 1.391f, 0), 0.02f, -(z + 0.018f), -z, trim);
            return;
        }
        if (Hooded(o)) return; // der Kragen der Gugel verdeckt Schließe und Kapuze
        float at = MathF.Max(deep + 0.002f, tape.Fore(-0.05f, 0.05f, 1.37f, 1.43f) + 0.004f); // Schließe: Riemen mit Knebel oder Fibel
        b.Mid(f.Chest - 0.08f, 1.392f, 1.406f, -(at + 0.008f), -(at - 0.006f), Paint(o, Garments.ShoulderSlot, Fab.Leather));
        if (mantle) Lens(b, new Vector3(0, 1.4f, 0), 0.026f, -(at + 0.016f), -at, trim);
        else b.Mid(0.036f, 1.391f, 1.407f, -(at + 0.017f), -at, trim);
        if (g.Has(Trimming.Hooded)) // Kapuze im Rücken
        {
            b.Drop(main.Dark(0.08f), (1.19f, -0.04f, 0.04f, upper, upper + 0.034f), (1.31f, -0.12f, 0.12f, upper, upper + 0.056f), (1.46f, -0.14f, 0.14f, upper - 0.01f, upper + 0.056f));
            b.Mid(0.15f, 1.44f, 1.488f, upper - 0.02f, upper + 0.066f, second);
        }
    }

    /// <summary>Ein Band schräg über Brust und Rücken: je Höhe die Mitte; vorn und hinten so weit draußen wie nötig.</summary>
    private static void Slant(Builder b, Tape tape, bool back, Cloth c, float half, float lift, float thick, (float X, float Y) from, (float X, float Y) to, int steps = 7)
    {
        var rows = new (float, float, float, float, float)[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps, x = Mathf.Lerp(from.X, to.X, t), y = Mathf.Lerp(from.Y, to.Y, t);
            float z = (back ? tape.Rear(x - half, x + half, y - 0.03f, y + 0.03f) : tape.Fore(x - half, x + half, y - 0.03f, y + 0.03f)) + lift;
            rows[i] = back ? (y, x - half, x + half, z - thick, z) : (y, x - half, x + half, -z, -(z - thick));
        }
        b.Drop(c, rows);
    }

    /// <summary>Schärpe von der rechten Schulter zur linken Hüfte, mit goldenen Kanten, unten eine Quaste.</summary>
    private static void SashWorn(Builder b, Frame f, Cloth main, Cloth second, Cloth trim)
    {
        var tape = new Tape(b, f);
        float x0 = -(f.Hip - 0.05f), x1 = f.Chest * 0.55f, wide = tape.Wide(0.86f, 0.96f);
        foreach (bool back in (bool[])[false, true])
        {
            Slant(b, tape, back, main, 0.052f, 0.011f, 0.02f, (x0, 0.9f), (x1, 1.45f));
            foreach (float s in (float[])[-1, 1]) Slant(b, tape, back, second, 0.008f, 0.0135f, 0.02f, (x0 + s * 0.046f, 0.9f), (x1 + s * 0.046f, 1.45f));
        }
        float front = tape.Fore(x1 - 0.05f, x1 + 0.05f, 1.38f, 1.45f), rear = tape.Rear(x1 - 0.05f, x1 + 0.05f, 1.38f, 1.45f), top = 1.448f;
        foreach (var c in b.List) // über die Schulter, auf allem, was dort liegt
            if (c.Bone == Bone.Body && c.Min.X < x1 + 0.05f && c.Max.X > x1 - 0.05f && c.Max.Y < 1.53f) top = MathF.Max(top, c.Max.Y);
        b.Box(x1 - 0.052f, x1 + 0.052f, 1.42f, top + 0.01f, -front, rear, main);
        // seitlich an der Hüfte zusammengenommen, darunter hängt die Quaste
        float side = MathF.Max(wide, f.Hip) + 0.01f, z0 = tape.Fore(x0 - 0.05f, x0 + 0.05f, 0.87f, 0.95f), z1 = tape.Rear(x0 - 0.05f, x0 + 0.05f, 0.87f, 0.95f);
        b.Box(-side, x0 + 0.052f, 0.872f, 0.944f, -(z0 + 0.012f), -(z0 - 0.012f), main.Dark(0.06f));
        b.Box(-side, x0 + 0.052f, 0.872f, 0.944f, z1 - 0.012f, z1 + 0.012f, main.Dark(0.06f));
        b.Box(-side, -side + 0.02f, 0.872f, 0.944f, -z0, z1, main.Dark(0.06f));
        Lens(b, new Vector3(x0, 0.908f, 0), 0.03f, -(z0 + 0.022f), -z0, trim);
        OnSkirt(b, f, -1);
        float hang = MathF.Max(z0, tape.Fore(x0 - 0.04f, x0 + 0.04f, 0.6f, 0.86f));
        b.Drop(main, (0.68f, x0 - 0.05f, x0 + 0.002f, -(hang + 0.018f), -(hang + 0.004f)), (0.89f, x0 - 0.02f, x0 + 0.016f, -(hang + 0.016f), -(hang + 0.002f)));
        b.Drop(main.Dark(0.1f), (0.72f, x0 + 0.004f, x0 + 0.05f, -(hang + 0.013f), -hang), (0.89f, x0 - 0.01f, x0 + 0.024f, -(hang + 0.012f), -hang));
        b.Box(x0 - 0.053f, x0 + 0.005f, 0.65f, 0.688f, -(hang + 0.021f), -(hang + 0.002f), second with { Pattern = FigurePattern.Fur });
        b.Box(x0 + 0.002f, x0 + 0.053f, 0.69f, 0.726f, -(hang + 0.0155f), -(hang - 0.002f), second with { Pattern = FigurePattern.Fur });
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Halskrause: drei gefältelte Scheiben unter dem Kinn.</summary>
    private static void Ruff(Builder b, Frame f, Outfit o, Cloth main, Cloth second)
    {
        float y = MathF.Min(1.462f, 1.446f + TorsoOver(o) * 0.6f), r = f.Neck + 0.12f;
        for (int i = 0; i < 3; i++)
        {
            var ring = Circle(y + i * 0.014f, r - MathF.Abs(i - 1) * 0.01f);
            b.Round(i == 1 ? main.Dark(0.2f) : main, ring.Grow(-0.004f), ring.AtHeight(ring.Y + 0.003f), ring.Grow(-0.004f).AtHeight(ring.Y + 0.0125f));
        }
        var rim = Circle(y, r + 0.001f);
        int n = 0;
        foreach (float u in Spread(rim, 36)) // die Falten stehen wie Achten
        {
            float up = n++ / 2 % 2 * 0.013f;
            b.Rib(u, 0.0085f, 0.012f, 0.02f, main.Color.Lightened(0.1f), 0.4f, FigurePattern.None, rim.AtHeight(y + 0.002f + up), rim.AtHeight(y + 0.026f + up));
        }
        b.Hull(f.Neck + 0.018f, y - 0.012f, y + 0.012f, f.Neck + 0.016f, second.Dark(0.06f));
    }

    /// <summary>Schmiedeschürze: Latz mit Nackenriemen, vorn bis unter die Knie, eine Tasche, Nieten.</summary>
    private static void BibApron(Builder b, Frame f, Cloth main, Cloth second, Cloth trim)
    {
        var tape = new Tape(b, f);
        float half = f.Chest * 0.62f, lower = f.Hip - 0.01f;
        float chest = tape.Fore(-half, half, 1.12f, 1.35f) + 0.012f, belly = tape.Fore(-half, half, 0.93f, 1.12f) + 0.012f, hip = tape.Fore(-lower, lower, 0.76f, 0.95f) + 0.012f;
        belly = MathF.Max(belly, MathF.Min(chest, hip) - 0.01f);
        b.Drop(main, (0.745f, -lower, lower, -hip, -(hip - 0.016f)), (0.93f, -lower, lower, -hip, -(hip - 0.016f)), (1.08f, -(half + 0.02f), half + 0.02f, -belly, -(belly - 0.016f)), (1.16f, -half, half, -chest, -(chest - 0.016f)),
            (1.35f, -(half - 0.02f), half - 0.02f, -chest, -(chest - 0.016f)));
        b.Mid(half - 0.018f, 1.33f, 1.354f, -(chest + 0.004f), -(chest - 0.014f), second);
        foreach (int s in (int[])[-1, 1])
        {
            Slant(b, tape, false, second, 0.013f, 0.008f, 0.018f, (s * (half - 0.034f), 1.33f), (s * (f.Neck + 0.02f), 1.46f), 3);
            Slant(b, tape, true, second, 0.013f, 0.009f, 0.018f, (s * 0.03f, 0.93f), (s * (f.Neck + 0.02f), 1.46f)); // hinten gekreuzt gespannt
            Lens(b, new Vector3(s * (half - 0.034f), 1.342f, 0), 0.012f, -(chest + 0.009f), -chest, trim);
            float top = ShoulderRest(b, s * (f.Neck + 0.02f), 0.014f);
            b.Side(s, f.Neck + 0.007f, f.Neck + 0.033f, 1.43f, top + 0.008f, -tape.Fore(f.Neck, f.Neck + 0.04f, 1.42f, 1.46f), tape.Rear(f.Neck, f.Neck + 0.04f, 1.42f, 1.46f), second);
        }
        // Band um die Hüfte, hinten zur Schleife
        float wide = tape.Wide(0.9f, 0.94f) + 0.008f, rear = tape.Rear(-0.2f, 0.2f, 0.9f, 0.94f) + 0.008f;
        b.Both(wide - 0.014f, wide, 0.908f, 0.932f, -hip, rear, second);
        b.Mid(wide, 0.908f, 0.932f, rear - 0.014f, rear, second);
        b.Both(0.006f, 0.05f, 0.9f, 0.94f, rear - 0.002f, rear + 0.014f, second.Light(0.08f));
        b.Box(-0.03f, 0.075f, 0.955f, 1.045f, -(belly + 0.012f), -belly + 0.004f, main.Dark(0.12f)); // Tasche
        b.Box(-0.034f, 0.079f, 1.035f, 1.05f, -(belly + 0.0145f), -belly + 0.004f, second);
        for (int side = -1; side <= 1; side += 2)
        {
            OnSkirt(b, f, side);
            float step = side > 0 ? 0.002f : 0, z0 = MathF.Max(hip, tape.Fore(-lower, lower, 0.46f, 0.6f) + 0.01f) + step, z1 = MathF.Max(hip, tape.Fore(-lower, lower, 0.6f, 0.78f) + 0.01f) + step;
            (float, float, float, float, float) Row(float y, float w, float z) => side > 0 ? (y, -0.006f, w, -z, -(z - 0.016f)) : (y, -w, 0.006f, -z, -(z - 0.016f));
            b.Drop(main, Row(0.42f, lower - 0.006f, z0 + 0.012f), Row(0.6f, lower, MathF.Max(z0, z1)), Row(0.78f, lower, z1));
            b.Drop(second, Row(0.416f, lower - 0.003f, z0 + 0.016f), Row(0.436f, lower - 0.003f, z0 + 0.015f));
            b.Drop(main.Light(0.12f), side > 0 ? (0.52f, 0.05f, 0.13f, -(MathF.Max(z0, z1) + 0.0075f), -z0) : (0.52f, -0.17f, -0.11f, -(MathF.Max(z0, z1) + 0.0075f), -z0), // blank gescheuerte Stellen
                side > 0 ? (0.6f, 0.06f, 0.12f, -(MathF.Max(z0, z1) + 0.0025f), -z1) : (0.58f, -0.16f, -0.12f, -(MathF.Max(z0, z1) + 0.0035f), -z1));
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Wie hoch das Getragene an dieser Stelle der Schulter liegt (Hut und Kopf zählen nicht).</summary>
    private static float ShoulderRest(Builder b, float x, float half)
    {
        float top = 1.446f;
        foreach (var c in b.List)
            if (c.Bone == Bone.Body && c.Min.X < x + half && c.Max.X > x - half && c.Min.Z < 0.05f && c.Max.Z > -0.05f && c.Max.Y < 1.53f) top = MathF.Max(top, c.Max.Y);
        return top;
    }

    /// <summary>Wollschal: zweimal um den Hals, ein Ende vorn, eins im Rücken, gestreift und mit Fransen.</summary>
    private static void ScarfWorn(Builder b, Frame f, Outfit o, Cloth main, Cloth second)
    {
        var tape = new Tape(b, f);
        float y = 1.44f + MathF.Min(0.02f, TorsoOver(o) * 0.5f), r = f.Neck + 0.062f;
        void Roll(float low, float high, float grow, Cloth c) =>
            b.Round(c, new Ring(low, r + grow - 0.014f, r + grow - 0.01f, r + grow - 0.012f, 0.06f), new Ring(low + 0.008f, r + grow, r + grow + 0.004f, r + grow, 0.068f), new Ring(high - 0.008f, r + grow, r + grow + 0.004f, r + grow, 0.068f),
                new Ring(high, r + grow - 0.014f, r + grow - 0.01f, r + grow - 0.012f, 0.06f));
        Roll(y - 0.012f, y + 0.026f, 0.012f, main);
        Roll(y + 0.022f, y + 0.056f, 0, main.Dark(0.1f));
        void End(bool back, float x, float low)
        {
            const float half = 0.042f;
            Slant(b, tape, back, main, half, 0.02f, 0.02f, (x, low), (x * 0.86f, y + 0.012f), 5);
            float z = (back ? tape.Rear(x - half, x + half, low, low + 0.16f) : tape.Fore(x - half, x + half, low, low + 0.16f)) + 0.022f;
            foreach (float s in (float[])[0.02f, 0.05f, 0.105f])
                if (back) b.Box(x - half - 0.002f, x + half + 0.002f, low + s, low + s + 0.018f, z - 0.02f, z + 0.002f, second);
                else b.Box(x - half - 0.002f, x + half + 0.002f, low + s, low + s + 0.018f, -(z + 0.002f), -(z - 0.02f), second);
            for (float at = -half + 0.004f; at + 0.01f <= half; at += 0.019f) // Fransen
                if (back) b.Box(x + at, x + at + 0.01f, low - 0.036f, low + 0.004f, z - 0.016f, z - 0.004f, second);
                else b.Box(x + at, x + at + 0.01f, low - 0.036f, low + 0.004f, -(z - 0.004f), -(z - 0.016f), second);
        }
        End(false, -0.075f, 1.06f);
        End(true, 0.08f, 1.12f);
    }

    /// <summary>Halstuch: um den Hals, vorn geknotet, hinten fällt das Dreieck über den Kragen.</summary>
    private static void Neckerchief(Builder b, Frame f, Outfit o, Cloth main, Cloth second)
    {
        var tape = new Tape(b, f);
        float y = 1.446f + MathF.Min(0.018f, TorsoOver(o) * 0.5f), r = f.Neck + 0.036f;
        b.Round(main, new Ring(y - 0.01f, r + 0.006f, r + 0.006f, r + 0.006f, 0.05f), new Ring(y + 0.014f, r, r, r, 0.05f), new Ring(y + 0.032f, r - 0.014f, r - 0.016f, r - 0.012f, 0.045f));
        // vorn zwei Bahnen zum Knoten, darunter die Enden
        float z = MathF.Max(r, tape.Fore(-0.12f, 0.12f, 1.34f, 1.43f)) + 0.008f;
        foreach (int s in (int[])[-1, 1])
            b.Loft([[new(s > 0 ? 0 : -0.13f, s > 0 ? 1.34f : 1.42f, -z), new(s > 0 ? 0.13f : 0, s > 0 ? 1.42f : 1.34f, -z), new(s > 0 ? 0.13f : 0, s > 0 ? 1.42f : 1.34f, -(z - 0.026f)), new(s > 0 ? 0 : -0.13f, s > 0 ? 1.34f : 1.42f, -(z - 0.026f))],
                [new(s > 0 ? 0 : -0.12f, s > 0 ? 1.392f : y + 0.016f, -z), new(s > 0 ? 0.12f : 0, s > 0 ? y + 0.016f : 1.392f, -z), new(s > 0 ? 0.12f : 0, s > 0 ? y + 0.016f : 1.392f, -(z - 0.026f)), new(s > 0 ? 0 : -0.12f, s > 0 ? 1.392f : y + 0.016f, -(z - 0.026f))]], main);
        b.Mid(0.02f, 1.344f, 1.386f, -(z + 0.013f), -(z - 0.01f), main.Light(0.1f));
        b.Drop(main.Dark(0.05f), (1.25f, -0.052f, -0.03f, -(z + 0.004f), -(z - 0.012f)), (1.28f, -0.066f, -0.014f, -(z + 0.005f), -(z - 0.012f)), (1.36f, -0.016f, 0.004f, -(z + 0.006f), -(z - 0.012f)));
        b.Drop(main.Dark(0.05f), (1.24f, 0.03f, 0.052f, -(z + 0.003f), -(z - 0.012f)), (1.27f, 0.014f, 0.066f, -(z + 0.004f), -(z - 0.012f)), (1.36f, -0.004f, 0.016f, -(z + 0.005f), -(z - 0.012f)));
        // das Dreieck im Rücken mit dunkler Kante
        float rear = tape.Rear(-0.2f, 0.2f, 1.2f, 1.43f) + 0.008f, wide = f.Yoke - 0.05f;
        b.Drop(second, (1.232f, -0.008f, 0.008f, rear - 0.012f, rear), (1.42f, -(wide + 0.012f), wide + 0.012f, rear - 0.012f, rear));
        b.Drop(main, (1.262f, -0.008f, 0.008f, rear - 0.012f, rear + 0.003f), (1.43f, -wide, wide, rear - 0.012f, rear + 0.003f));
        b.Mid(wide - 0.03f, 1.42f, y + 0.008f, f.Neck, rear + 0.002f, main);
    }

    /// <summary>Schellenkragen: bunte Zacken rund um die Schultern, an jeder eine Schelle.</summary>
    private static void PointCollar(Builder b, Frame f, Outfit o, Cloth main, Cloth second, Cloth trim)
    {
        var tape = new Tape(b, f);
        float over = MathF.Max(0.012f, TorsoOver(o) + 0.008f), top = 1.446f + over * 0.6f, wide = f.Yoke + 0.02f;
        float front = MathF.Max(f.ChestDeep + over, tape.Fore(-wide, wide, 1.28f, 1.43f) + 0.006f), rear = MathF.Max(f.ChestDeep + over, tape.Rear(-wide, wide, 1.28f, 1.43f) + 0.006f);
        b.Both(f.Neck + 0.004f, wide, 1.418f, top, -front, rear, main);
        b.Mid(f.Neck + 0.01f, 1.42f, top, f.Neck, rear, main);
        b.Mid(wide, 1.412f, 1.424f, -(front + 0.002f), -(front - 0.03f), second);
        b.Hull(f.Neck + 0.022f, 1.442f, top + 0.016f, f.Neck + 0.02f, second);
        const int n = 5;
        float w = wide * 2 / n;
        for (int i = 0; i < n; i++)
        {
            float x = -wide + (i + 0.5f) * w, low = i % 2 == 0 ? 1.268f : 1.29f;
            var c = i % 2 == 0 ? second : main;
            float lift = i % 2 * 0.003f;
            b.Drop(c, (low, x - 0.006f, x + 0.006f, -(front + lift), -(front + lift - 0.016f)), (1.422f, x - w * 0.56f, x + w * 0.56f, -(front + lift), -(front + lift - 0.016f)));
            b.Drop(c, (low, x - 0.006f, x + 0.006f, rear + lift - 0.016f, rear + lift), (1.422f, x - w * 0.56f, x + w * 0.56f, rear + lift - 0.016f, rear + lift));
            Bell(b, new Vector3(x, low - 0.006f, -(front + 0.008f)), 0.014f, trim);
            Bell(b, new Vector3(x, low - 0.006f, rear + 0.008f), 0.014f, trim);
        }
    }

    /// <summary>Schultertuch: über beide Schultern, vorn gekreuzt, hinten ein großes Dreieck mit Fransen.</summary>
    private static void Shawl(Builder b, Frame f, Outfit o, Cloth main, Cloth second)
    {
        var tape = new Tape(b, f);
        float deep = ShoulderDeep(f, o) + 0.002f, top = ShoulderTop(o), half = o.Armor[ArmorSpot.Shoulders].Any ? f.Yoke : f.ShoulderX + f.Arm * 0.5f;
        float rear = MathF.Max(deep, tape.Rear(-f.Chest, f.Chest, 1.0f, 1.42f) + 0.012f);
        b.Both(f.Neck + 0.014f, half, 1.43f, top, -(deep - 0.004f), rear, main);
        b.Mid(f.Neck + 0.02f, 1.432f, top, f.Neck, rear, main);
        if (!o.Armor[ArmorSpot.Shoulders].Any) b.Both(half - 0.022f, half + 0.01f, 1.34f, 1.442f, -(deep - 0.036f), rear - 0.03f, main.Dark(0.05f));
        (float, float, float, float, float) Row(float y, float w, float lift) => (y, -w, w, rear - 0.016f, rear + lift);
        b.Drop(second, Row(0.965f, 0.01f, 0.002f), Row(1.3f, f.Chest + 0.062f, 0.002f), Row(1.436f, f.Chest + 0.066f, 0.002f));
        b.Drop(main, Row(1.0f, 0.01f, 0.006f), Row(1.312f, f.Chest + 0.046f, 0.006f), Row(1.44f, f.Chest + 0.05f, 0.006f));
        b.Drop(main.Dark(0.16f), Row(1.09f, 0.01f, 0.009f), Row(1.33f, f.Chest - 0.03f, 0.009f), Row(1.345f, f.Chest - 0.03f, 0.009f));
        b.Drop(main, Row(1.115f, 0.01f, 0.0115f), Row(1.345f, f.Chest - 0.042f, 0.0115f), Row(1.375f, f.Chest - 0.03f, 0.0115f));
        for (int i = 0; i < 12; i++) // Fransen an den schrägen Kanten
        {
            float t = (i + 0.5f) / 12, x = 0.012f + t * (f.Chest + 0.04f), y = 0.965f + t * 0.335f * (f.Chest + 0.04f) / (f.Chest + 0.052f);
            b.Both(x, x + 0.011f, y - 0.04f, y + 0.02f, rear - 0.012f, rear + 0.0005f, second.Light(0.1f));
        }
        // vorn: die linke Bahn unten, die rechte darüber, in der Mitte gekreuzt
        Slant(b, tape, false, main.Dark(0.06f), 0.058f, 0.012f, 0.018f, (f.Chest * 0.45f, 1.05f), (-(f.Neck + 0.085f), 1.446f));
        Slant(b, tape, false, second, 0.012f, 0.0145f, 0.018f, (f.Chest * 0.45f + 0.05f, 1.05f), (-(f.Neck + 0.03f), 1.446f));
        Slant(b, tape, false, main, 0.058f, 0.02f, 0.02f, (-f.Chest * 0.45f, 1.02f), (f.Neck + 0.085f, 1.446f));
        Slant(b, tape, false, second, 0.012f, 0.0225f, 0.02f, (-f.Chest * 0.45f - 0.05f, 1.02f), (f.Neck + 0.03f, 1.446f));
    }

    // ---------------- Gürtel ----------------

    /// <summary>Gürtel, Schärpen und Schürzen um die Hüfte, über Mantel und Rüstung.</summary>
    private static void WaistWear(Builder b, Frame f, Outfit o)
    {
        if (Wardrobe.Info(o.Waist) is not { } g) return;
        const int slot = Wardrobe.WaistSlot;
        var main = Paint(o, slot, g.Main);
        var second = Paint(o, slot, g.Second);
        var trim = Paint(o, slot, g.Trim);
        b.On(Bone.Body, Vector3.Zero);
        var tape = new Tape(b, f);
        const float x0 = -0.2f, x1 = 0.2f;
        float wide = tape.Wide(0.855f, 0.94f), front = tape.Fore(x0, x1, 0.855f, 0.94f), rear = tape.Rear(x0, x1, 0.855f, 0.94f);
        void Girdle(float y0, float y1, float thick, Cloth c)
        {
            b.Mid(wide + thick, y0, y1, -(front + thick), -(front - 0.012f), c);
            b.Mid(wide + thick, y0, y1, rear - 0.012f, rear + thick, c);
            b.Both(wide - 0.012f, wide + thick, y0, y1, -front, rear, c);
        }
        void Buckle(float half, float y0, float y1, float thick)
        {
            float z = front + thick;
            b.Mid(half, y0, y1, -(z + 0.007f), -z + 0.004f, trim);
            b.Mid(half * 0.56f, y0 + 0.009f, y1 - 0.009f, -(z + 0.009f), -z + 0.004f, main.Dark(0.35f));
            b.Mid(0.0035f, (y0 + y1) / 2 - 0.004f, (y0 + y1) / 2 + 0.004f, -(z + 0.012f), -z, trim);
            b.Box(0, half, (y0 + y1) / 2 - 0.004f, (y0 + y1) / 2 + 0.004f, -(z + 0.0115f), -z, trim.Light(0.15f));
        }
        // etwas, das am Rockgelenk mitgeht, vor allem, was dort hängt
        void Hang(float x, float half, float low, float high, float lift, Cloth c, float grow = 0)
        {
            int side = x < 0 ? -1 : 1;
            OnSkirt(b, f, side);
            float z0 = tape.Fore(x - half, x + half, low, low + 0.06f), z1 = tape.Fore(x - half, x + half, high - 0.1f, high);
            z0 = MathF.Max(z0, z1);
            b.Drop(c, (low, x - half - grow, x + half + grow, -(z0 + lift + 0.012f), -(z0 + lift)), (high, x - half, x + half, -(MathF.Max(z1, front) + lift + 0.01f), -(z1 + lift - 0.004f)));
            b.On(Bone.Body, Vector3.Zero);
        }
        switch (g.Cut)
        {
            case GarbCut.Belt when g.Has(Trimming.Wide): // doppelt geschnallt
                Girdle(0.856f, 0.94f, 0.01f, main);
                Girdle(0.86f, 0.868f, 0.0125f, second);
                Girdle(0.928f, 0.936f, 0.0125f, second);
                foreach (float y in (float[])[0.874f, 0.903f])
                {
                    b.Box(-0.075f, 0.06f, y, y + 0.017f, -(front + 0.0165f), -front, second.Dark(0.1f));
                    b.Box(-0.02f, 0.018f, y - 0.004f, y + 0.021f, -(front + 0.021f), -front, trim);
                    b.Box(-0.011f, 0.009f, y + 0.003f, y + 0.014f, -(front + 0.0225f), -front, main.Dark(0.4f));
                }
                foreach (float x in (float[])[0.1f, 0.145f, 0.19f]) b.Both(x - 0.007f, x + 0.007f, 0.891f, 0.905f, -(front + 0.0145f), -front, trim);
                break;
            case GarbCut.Belt:
                Girdle(0.874f, 0.916f, 0.009f, main);
                Girdle(0.8775f, 0.8815f, 0.0105f, second);
                Girdle(0.9085f, 0.9125f, 0.0105f, second);
                Buckle(0.028f, 0.868f, 0.922f, 0.009f);
                if (!g.Has(Trimming.Pouches)) { Hang(0.075f, 0.015f, 0.74f, 0.9f, 0.012f, main.Dark(0.08f)); break; } // das Riemenende hängt durch
                foreach (int s in (int[])[-1, 1]) // zwei Geldbeutel, einer mit Zugband
                {
                    float x = s * (f.Hip - 0.075f), z = front + 0.009f;
                    b.Drop(second, (0.79f, x - 0.026f, x + 0.026f, -(z + 0.03f), -z + 0.01f), (0.81f, x - 0.044f, x + 0.044f, -(z + 0.044f), -z + 0.01f), (0.85f, x - 0.046f, x + 0.046f, -(z + 0.042f), -z + 0.01f), (0.885f, x - 0.026f, x + 0.026f, -(z + 0.026f), -z + 0.01f));
                    b.Box(x - 0.03f, x + 0.03f, 0.876f, 0.887f, -(z + 0.031f), -z + 0.01f, main.Dark(0.3f));
                    b.Drop(second.Dark(0.08f), (0.886f, x - 0.024f, x + 0.024f, -(z + 0.024f), -z + 0.01f), (0.908f, x - 0.034f, x + 0.034f, -(z + 0.03f), -z + 0.01f));
                    Lens(b, new Vector3(x, 0.832f, 0), 0.014f, -(z + 0.048f), -z, trim);
                }
                break;
            case GarbCut.ClothBelt: // dreimal gewickelt, links geknotet
                Girdle(0.86f, 0.888f, 0.011f, main);
                Girdle(0.884f, 0.914f, 0.014f, main.Dark(0.06f));
                Girdle(0.91f, 0.938f, 0.011f, main.Light(0.04f));
                b.Box(-0.15f, -0.095f, 0.874f, 0.924f, -(front + 0.034f), -front, main.Light(0.1f));
                Hang(-0.15f, 0.022f, 0.6f, 0.9f, 0.014f, main, 0.012f);
                Hang(-0.095f, 0.022f, 0.66f, 0.9f, 0.018f, main.Dark(0.08f), 0.01f);
                Hang(-0.15f, 0.034f, 0.596f, 0.625f, -0.009f, second);
                Hang(-0.095f, 0.032f, 0.656f, 0.682f, -0.009f, second);
                break;
            case GarbCut.Rope: // zweimal herum, die Enden mit Knoten
                Girdle(0.874f, 0.892f, 0.012f, main with { Pattern = FigurePattern.Straw });
                Girdle(0.896f, 0.914f, 0.014f, main with { Pattern = FigurePattern.Straw });
                b.Box(0.04f, 0.082f, 0.868f, 0.92f, -(front + 0.036f), -front, main.Light(0.08f) with { Pattern = FigurePattern.Straw });
                Hang(0.05f, 0.009f, 0.62f, 0.89f, 0.016f, main with { Pattern = FigurePattern.Straw });
                Hang(0.078f, 0.009f, 0.7f, 0.89f, 0.018f, main with { Pattern = FigurePattern.Straw });
                Hang(0.05f, 0.017f, 0.58f, 0.632f, -0.009f, trim with { Pattern = FigurePattern.Fur });
                Hang(0.078f, 0.017f, 0.662f, 0.712f, -0.009f, trim with { Pattern = FigurePattern.Fur });
                break;
            case GarbCut.Apron: // Band, Schleife im Rücken, vorn das Tuch bis unter die Knie
            {
                Girdle(0.89f, 0.925f, 0.009f, second);
                float half = f.Hip - 0.03f;
                b.Mid(half, 0.755f, 0.9f, -(front + 0.0115f), -(front - 0.006f), main);
                b.Both(0.004f, 0.06f, 0.885f, 0.935f, rear + 0.004f, rear + 0.022f, second.Light(0.1f));
                b.Drop(second, (0.76f, -0.05f, -0.022f, rear + 0.006f, rear + 0.014f), (0.89f, -0.02f, 0, rear + 0.006f, rear + 0.014f));
                b.Drop(second, (0.79f, 0.022f, 0.05f, rear + 0.006f, rear + 0.014f), (0.89f, 0, 0.02f, rear + 0.006f, rear + 0.014f));
                for (int side = -1; side <= 1; side += 2)
                {
                    OnSkirt(b, f, side);
                    float step = side > 0 ? 0.002f : 0;
                    float[] ys = [0.455f, 0.6f, 0.79f];
                    float[] zs = Array.ConvertAll(ys, y => MathF.Max(front + 0.01f, tape.Fore(-half, half, y - 0.03f, y + 0.03f) + 0.012f) + step);
                    for (int i = 1; i >= 0; i--) zs[i] = MathF.Max(zs[i], zs[i + 1]);
                    void Sheet(Cloth c, float y0, float y1, float a, float e, float lift)
                    {
                        float Z(float y) => lift + (y < ys[1] ? Mathf.Lerp(zs[0], zs[1], (y - ys[0]) / (ys[1] - ys[0])) : Mathf.Lerp(zs[1], zs[2], (y - ys[1]) / (ys[2] - ys[1])));
                        (float, float, float, float, float) Row(float y) => side > 0 ? (y, a, e, -Z(y), -(Z(y) - 0.014f)) : (y, -e, -a, -Z(y), -(Z(y) - 0.014f));
                        b.Drop(c, y0 < ys[1] - 0.01f && y1 > ys[1] + 0.01f ? [Row(y0), Row(ys[1]), Row(y1)] : [Row(y0), Row(y1)]);
                    }
                    Sheet(main, 0.455f, 0.79f, -0.006f, half, 0);
                    Sheet(second, 0.45f, 0.468f, -0.007f, half + 0.003f, 0.003f);
                    Sheet(second, 0.482f, 0.49f, -0.007f, half + 0.001f, 0.002f);
                    foreach (float x in (float[])[0.07f, 0.145f]) Sheet(main.Dark(0.14f), 0.494f, 0.76f, x, x + 0.009f, 0.0025f);
                }
                break;
            }
            case GarbCut.Chain: // Glieder rundum, vorn Steine und ein Behang
            {
                Girdle(0.884f, 0.902f, 0.007f, main.Dark(0.2f));
                for (float x = 0.045f; x < wide - 0.01f; x += 0.05f)
                {
                    foreach (int s in (int[])[-1, 1])
                    {
                        b.Box(s * x - 0.018f, s * x + 0.018f, 0.876f, 0.91f, -(front + 0.012f), -front, main);
                        b.Box(s * x - 0.018f, s * x + 0.018f, 0.876f, 0.91f, rear, rear + 0.012f, main);
                        b.Box(s * x - 0.008f, s * x + 0.008f, 0.885f, 0.901f, -(front + 0.0155f), -front, (int)(x * 20) % 2 == 0 ? main.Light(0.2f) : second);
                    }
                }
                foreach (float z in (float[])[-0.07f, -0.015f, 0.04f]) b.Both(wide, wide + 0.012f, 0.876f, 0.91f, z, z + 0.036f, main);
                Lens(b, new Vector3(0, 0.893f, 0), 0.032f, -(front + 0.016f), -front, main);
                Lens(b, new Vector3(0, 0.893f, 0), 0.019f, -(front + 0.021f), -front, second);
                foreach (var (x, y) in new (float, float)[] { (0.012f, 0.845f), (0.012f, 0.81f), (0.012f, 0.775f) }) Hang(x, 0.009f, y - 0.026f, y, 0.006f, y > 0.82f ? main : main.Light(0.14f));
                Hang(0.012f, 0.014f, 0.708f, 0.752f, 0.008f, second);
                break;
            }
            case GarbCut.CoinScarf: // Tuch mit Zipfel, an der Kante hängen Münzen
                Girdle(0.872f, 0.93f, 0.01f, main);
                Girdle(0.876f, 0.886f, 0.0125f, trim.Dark(0.1f));
                b.Box(-0.2f, -0.155f, 0.878f, 0.924f, -(front + 0.03f), -front, main.Light(0.08f));
                for (int side = -1; side <= 1; side += 2)
                {
                    int s = side;
                    OnSkirt(b, f, s);
                    float z0 = MathF.Max(front, tape.Fore(-f.Hip, f.Hip, 0.72f, 0.9f)) + 0.006f + (s > 0 ? 0.002f : 0), z1 = MathF.Max(rear, tape.Rear(-f.Hip, f.Hip, 0.72f, 0.9f)) + 0.006f + (s > 0 ? 0.002f : 0);
                    foreach (bool back in (bool[])[false, true])
                    {
                        if (back) b.On(Bone.Body, Vector3.Zero); // der Zipfel liegt auf dem Gesäß und bleibt im Sattel dort
                        float top = MathF.Min(z1, rear + 0.008f);
                        float Z(float y) => Mathf.Lerp(z1, top, Mathf.Clamp((y - 0.72f) / 0.15f, 0, 1)); // hinten vom Band schräg über den Rock
                        (float, float, float, float, float) Row(float y, float a, float e) => (y, s > 0 ? a : -e, s > 0 ? e : -a, back ? Z(y) : -(z0 + 0.012f), back ? Z(y) + 0.012f : -z0);
                        b.Drop(main.Dark(0.06f), Row(back ? 0.7f : 0.77f, back ? -0.006f : f.Hip * 0.45f, back ? 0.012f : f.Hip * 0.55f), Row(0.88f, -0.006f, wide + 0.006f));
                        for (int i = 0; i < 5; i++)
                        {
                            float t = (i + 0.5f) / 5, x = t * (wide - 0.01f), y = back ? 0.71f + t * 0.16f : 0.775f + MathF.Abs(t - 0.5f) * 0.2f;
                            Lens(b, new Vector3(s * x, y, 0), 0.0125f, back ? Z(y) : -(z0 + 0.0165f), back ? Z(y) + 0.0165f : -z0, i % 2 == 0 ? trim : trim.Light(0.18f));
                        }
                    }
                }
                break;
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Anstecker ----------------

    /// <summary>Der Anstecker auf der linken Brust, vor allem, was dort liegt.</summary>
    private static void EmblemWear(Builder b, Frame f, Outfit o)
    {
        if (Wardrobe.Info(o.Emblem) is not { } g) return;
        b.On(Bone.Body, Vector3.Zero);
        float x = -f.Chest * 0.5f, y = 1.3f, z = new Tape(b, f).Fore(x - 0.04f, x + 0.04f, y - 0.05f, y + 0.05f);
        const int slot = Wardrobe.EmblemSlot;
        var main = Paint(o, slot, g.Main);
        var second = Paint(o, slot, g.Second);
        var trim = Paint(o, slot, g.Trim);
        void Bar(Cloth c, float x0, float x1, float y0, float y1, float lift) => b.Box(x + x0, x + x1, y + y0, y + y1, -(z + lift), -z + 0.004f, c);
        void Sheet(Cloth c, float lift, params (float Y, float X0, float X1)[] rows) => b.Drop(c, Array.ConvertAll(rows, r => (y + r.Y, x + r.X0, x + r.X1, -(z + lift), -z + 0.004f)));
        void Twin(Cloth c, float lift, params (float Y, float X0, float X1)[] rows)
        {
            Sheet(c, lift, rows);
            Sheet(c, lift, Array.ConvertAll(rows, r => (r.Y, -r.X1, -r.X0)));
        }
        void Disc(Cloth c, float cx, float cy, float r, float lift) => Lens(b, new Vector3(x + cx, y + cy, 0), r, -(z + lift), -z + 0.004f, c);
        switch (g.Cut)
        {
            case GarbCut.Butterfly when Wardrobe.PinSpecies(o.Emblem) is { } index:
            {
                var s = Butterflies.All[index];
                Cloth C(int rgb) => new(new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f), 0.35f);
                float k = 1.25f * Mathf.Clamp(s.Size / 0.3f, 0.85f, 1.25f);
                (float, float, float)[] Wing(params (float Y, float X0, float X1)[] rows) => Array.ConvertAll(rows, r => (r.Y * k, r.X0 * k, r.X1 * k));
                Twin(C(s.Rim), 0.005f, Wing((-0.004f, 0.002f, 0.032f), (0.014f, 0.004f, 0.047f), (0.036f, 0.018f, 0.052f), (0.043f, 0.034f, 0.05f))); // Vorderflügel: Saum, Fläche, Zeichnung
                Twin(C(s.Fore), 0.0075f, Wing((0, 0.003f, 0.026f), (0.014f, 0.004f, 0.039f), (0.033f, 0.02f, 0.045f)));
                Twin(C(s.Mark), 0.0095f, Wing((0.012f, 0.022f, 0.033f), (0.022f, 0.022f, 0.033f)));
                Twin(C(s.Rim), 0.0045f, Wing((-0.036f, 0.012f, 0.024f), (-0.024f, 0.004f, 0.037f), (0.002f, 0.002f, 0.034f)));
                Twin(C(s.Hind), 0.007f, Wing((-0.03f, 0.013f, 0.022f), (-0.02f, 0.005f, 0.031f), (0, 0.003f, 0.028f)));
                Twin(C(s.Mark), 0.009f, Wing((-0.02f, 0.014f, 0.022f), (-0.012f, 0.014f, 0.022f)));
                if (s.Tail) Twin(C(s.Rim), 0.0042f, Wing((-0.052f, 0.02f, 0.025f), (-0.03f, 0.017f, 0.025f)));
                var body = new Cloth(new Color(0.16f, 0.12f, 0.1f), 0.4f);
                Bar(body, -0.0035f * k, 0.0035f * k, -0.026f * k, 0.022f * k, 0.013f);
                Twin(body, 0.008f, Wing((0.02f, 0.001f, 0.004f), (0.045f, 0.012f, 0.0145f)));
                break;
            }
            case GarbCut.Fibula: // Bügelfibel: Bogen, Fuß, Spirale, Nadel
                Bar(main.Dark(0.2f), -0.03f, 0.034f, -0.018f, -0.013f, 0.004f);
                b.Stalk(main, (new(x - 0.03f, y - 0.012f, -(z + 0.005f)), 0.006f), (new(x - 0.018f, y + 0.012f, -(z + 0.013f)), 0.0085f), (new(x + 0.006f, y + 0.02f, -(z + 0.016f)), 0.0095f), (new(x + 0.028f, y + 0.004f, -(z + 0.011f)), 0.0075f), (new(x + 0.034f, y - 0.014f, -(z + 0.005f)), 0.005f));
                foreach (float at in (float[])[-0.044f, -0.036f, -0.028f]) Bar(main.Light(0.12f), at, at + 0.0055f, -0.024f, 0.002f, 0.012f);
                if (g.Second == Fab.Jade) Disc(second, 0.002f, 0.018f, 0.009f, 0.0275f);
                break;
            case GarbCut.Brooch: // Fassung mit Perlenkranz und Stein
                Disc(main, 0, 0, 0.032f, 0.007f);
                for (int i = 0; i < 8; i++) Disc(main.Light(0.22f), MathF.Cos(i * MathF.PI / 4) * 0.027f, MathF.Sin(i * MathF.PI / 4) * 0.027f, 0.0068f, 0.011f);
                Disc(second, 0, 0, 0.018f, 0.015f);
                Bar(second.Light(0.45f), -0.009f, -0.003f, 0.003f, 0.009f, 0.0165f);
                break;
            case GarbCut.Star: // acht Zacken, in der Mitte ein goldener Punkt
                Sheet(main, 0.007f, (-0.04f, -0.0015f, 0.0015f), (0, -0.012f, 0.012f), (0.04f, -0.0015f, 0.0015f));
                Twin(main, 0.0075f, (-0.012f, 0, 0.001f), (0, 0, 0.04f), (0.012f, 0, 0.001f));
                Twin(main.Dark(0.18f), 0.006f, (0, 0, 0.014f), (0.024f, 0.021f, 0.025f));
                Twin(main.Dark(0.18f), 0.006f, (-0.024f, 0.021f, 0.025f), (0, 0, 0.014f));
                Disc(second, 0, 0, 0.0125f, 0.0095f);
                Disc(trim, 0, 0, 0.0075f, 0.012f);
                break;
            case GarbCut.Sun: // Scheibe mit Strahlen
                for (int i = 0; i < 12; i++)
                {
                    float a = i * MathF.PI / 6, r = i % 2 == 0 ? 0.044f : 0.035f;
                    Disc(i % 2 == 0 ? main : second, MathF.Cos(a) * r * 0.82f, MathF.Sin(a) * r * 0.82f, 0.0058f, 0.006f);
                    Disc(i % 2 == 0 ? main : second, MathF.Cos(a) * r * 0.66f, MathF.Sin(a) * r * 0.66f, 0.0075f, 0.0065f);
                }
                Disc(main, 0, 0, 0.022f, 0.011f);
                Disc(second, 0, 0, 0.012f, 0.014f);
                break;
            case GarbCut.Bird: // Falke mit ausgebreiteten Schwingen
                Twin(main, 0.007f, (-0.022f, 0.036f, 0.04f), (0, 0.024f, 0.046f), (0.02f, 0.006f, 0.044f), (0.028f, 0.02f, 0.036f));
                Twin(main.Dark(0.25f), 0.009f, (-0.012f, 0.035f, 0.0385f), (0.012f, 0.031f, 0.0385f));
                Sheet(main.Light(0.1f), 0.012f, (-0.022f, -0.006f, 0.006f), (0, -0.011f, 0.011f), (0.022f, -0.009f, 0.009f));
                Sheet(main, 0.008f, (-0.042f, -0.015f, 0.015f), (-0.018f, -0.006f, 0.006f));
                Disc(main.Light(0.1f), 0, 0.03f, 0.0095f, 0.013f);
                Bar(second, -0.017f, -0.007f, 0.024f, 0.031f, 0.012f);
                Bar(trim, -0.005f, -0.0005f, 0.03f, 0.035f, 0.0145f);
                break;
            case GarbCut.Lily: // drei Blätter, ein Band
                Sheet(main, 0.009f, (-0.004f, -0.006f, 0.006f), (0.018f, -0.013f, 0.013f), (0.045f, -0.0015f, 0.0015f));
                Twin(main, 0.007f, (-0.004f, 0.005f, 0.012f), (0.016f, 0.014f, 0.028f), (0.027f, 0.022f, 0.036f), (0.036f, 0.03f, 0.034f));
                Twin(main, 0.007f, (0.004f, 0.028f, 0.036f), (0.02f, 0.03f, 0.038f));
                Bar(second, -0.019f, 0.019f, -0.012f, -0.003f, 0.012f);
                Sheet(main, 0.008f, (-0.036f, -0.002f, 0.002f), (-0.012f, -0.007f, 0.007f));
                Twin(main, 0.0065f, (-0.028f, 0.014f, 0.022f), (-0.012f, 0.006f, 0.013f));
                break;
            case GarbCut.Feather: // zwei Federn über einer kupfernen Klammer
                b.Stalk(main, (new(x + 0.004f, y - 0.03f, -(z + 0.006f)), 0.005f), (new(x - 0.004f, y, -(z + 0.009f)), 0.011f), (new(x - 0.014f, y + 0.034f, -(z + 0.009f)), 0.012f), (new(x - 0.028f, y + 0.066f, -(z + 0.007f)), 0.003f));
                b.Stalk(second, (new(x + 0.006f, y - 0.03f, -(z + 0.006f)), 0.004f), (new(x + 0.014f, y, -(z + 0.007f)), 0.009f), (new(x + 0.02f, y + 0.026f, -(z + 0.007f)), 0.0095f), (new(x + 0.024f, y + 0.05f, -(z + 0.006f)), 0.0025f));
                Bar(trim, -0.013f, 0.02f, -0.034f, -0.02f, 0.015f);
                break;
            case GarbCut.Flower: // Blüte mit zwei Blättern
                Twin(trim, 0.005f, (-0.04f, 0.022f, 0.03f), (-0.028f, 0.012f, 0.034f), (-0.012f, 0.004f, 0.018f));
                for (int i = 0; i < 6; i++) Disc(i % 2 == 0 ? main : main.Light(0.12f), MathF.Cos(i * MathF.PI / 3) * 0.019f, MathF.Sin(i * MathF.PI / 3) * 0.019f + 0.004f, 0.0135f, 0.009f + i % 2 * 0.0014f);
                Disc(second, 0, 0.004f, 0.0105f, 0.0145f);
                break;
            case GarbCut.Anchor:
                Bar(main, -0.004f, 0.004f, -0.032f, 0.026f, 0.008f);
                Bar(second, -0.018f, 0.018f, 0.012f, 0.0185f, 0.0105f);
                Disc(main, 0, 0.034f, 0.0105f, 0.007f);
                Disc(main.Dark(0.6f), 0, 0.034f, 0.0045f, 0.0085f);
                Twin(main, 0.0085f, (-0.04f, 0, 0.012f), (-0.03f, 0.004f, 0.026f), (-0.016f, 0.021f, 0.032f));
                Twin(main, 0.0075f, (-0.018f, 0.015f, 0.038f), (-0.004f, 0.026f, 0.029f));
                break;
            default: // Zunftsiegel: Band mit Siegel aus Wachs
                Twin(second.Dark(0.1f), 0.005f, (-0.056f, 0.01f, 0.022f), (0, 0.001f, 0.013f));
                Disc(main, 0, 0.006f, 0.03f, 0.009f);
                Disc(main.Dark(0.25f), 0, 0.006f, 0.022f, 0.011f);
                Bar(second, -0.003f, 0.003f, -0.007f, 0.019f, 0.0135f);
                Bar(second, -0.011f, 0.011f, 0.006f, 0.012f, 0.0135f);
                break;
        }
    }
}
