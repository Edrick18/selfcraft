using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Kräuter (<see cref="Herbs"/>) in der Hand, am Boden, als Symbol und im Topf, mit den Bausteinen der Wildblumen (<c>Models.WildFlowers.cs</c>), dazu ihre
/// Bündel: Pixel von der Blockecke, Fuß der Pflanzen bei y = 2.
/// </summary>
public static partial class Models
{
    private static int Hb(Tint t, bool dried = false) => Meadow.Of(t, dried);

    /// <summary>Stängel in einer Farbe der Gruppe; gibt die Spitze zurück.</summary>
    private static (float X, float Y, float Z) HbStalk(List<ModelBox> l, float h, float tilt, float yaw, Tint tile, float half = 0.3f, float x = 8, float z = 8)
    {
        PfLean(l, [PB(x - half, 2, z - half, x + half, 2 + h, z + half, Hb(tile))], tilt, yaw, x, 2, z);
        return PfTip(x, 2, z, h, tilt, yaw);
    }

    private static ModelBox HbCube((float X, float Y, float Z) at, float half, Tint t, float turn = 45, float high = 0) => PC(at.X, at.Y, at.Z, half, high > 0 ? high : half, half, Hb(t), 0, turn, 0);

    /// <summary>Ein Blatt vom Punkt nach außen, in der Mitte breiter.</summary>
    private static void HbLeaf(List<ModelBox> l, (float X, float Y, float Z) at, float len, float width, Tint t, float yaw, float rise)
    {
        l.Add(PR(at.X - width * 0.3f, at.Y, at.Z, at.X + width * 0.3f, at.Y + 0.3f, at.Z + len, Hb(t), -rise, yaw, 0, at.X, at.Y, at.Z));
        l.Add(PR(at.X - width / 2, at.Y + 0.02f, at.Z + len * 0.22f, at.X + width / 2, at.Y + 0.28f, at.Z + len * 0.78f, Hb(t), -rise, yaw, 0, at.X, at.Y, at.Z));
    }

    /// <summary>Strahlenblüte mit runder Mitte auf einer Spitze.</summary>
    private static void HbFlower(List<ModelBox> l, (float X, float Y, float Z) t, int rays, float len, float width, Tint ray, Tint heart, float core, float up = 8, float yaw = 0)
    {
        PfPetals(l, Hb(ray), t.X, t.Y, t.Z, rays, yaw, len, width, up);
        l.Add(PC(t.X, t.Y + 0.55f, t.Z, core, 0.45f, core, Hb(heart), 0, 45, 0));
        l.Add(PC(t.X, t.Y + 0.6f, t.Z, core * 0.95f, 0.42f, core * 0.95f, Hb(heart)));
    }

    /// <summary>Knäuel aus kleinen Würfeln auf einer Halbkugel (Dolden, Köpfchen).</summary>
    private static void HbBall(List<ModelBox> l, (float X, float Y, float Z) c, float r, int n, float half, Tint t, float squash = 1)
    {
        for (int i = 0; i < n; i++)
        {
            float up = 1 - (i + 0.5f) / n * 1.2f, a = i * 2.39996f, ring = MathF.Sqrt(MathF.Max(0, 1 - up * up));
            l.Add(PC(c.X + MathF.Cos(a) * ring * r, c.Y + up * r * squash, c.Z + MathF.Sin(a) * ring * r, half, half, half, Hb(t), 0, i * 37, 0));
        }
    }

    private static readonly (float H, float Tilt, float Yaw)[] HbTuft = [(8.5f, 0, 0), (7.4f, 22, 30), (7, 24, 150), (7.6f, 21, 265)];

    private static List<ModelBox> HerbBoxes(WildFlower f)
    {
        var l = new List<ModelBox>();
        switch (f.Form)
        {
            case FlowerForm.Basil:
                foreach (var (h, tilt, yaw) in HbTuft)
                {
                    var tip = HbStalk(l, h, tilt, yaw, Tint.Stem);
                    for (int k = 0; k < 3; k++)
                        foreach (int s in (int[])[0, 180])
                            HbLeaf(l, WfOn(8, 8, tip, 0.35f + k * 0.25f), 3.4f - k * 0.5f, 2.5f - k * 0.3f, k == 1 ? Tint.Leaf : Tint.BrightLeaf, yaw + 90 + s + k * 90, 12);
                    for (int k = 0; k < 3; k++) l.Add(HbCube((tip.X, tip.Y + 0.5f + k * 0.8f, tip.Z), 0.55f - k * 0.1f, Tint.White, k * 45));
                }
                break;
            case FlowerForm.Chamomile:
                foreach (var (h, tilt, yaw) in ((float, float, float)[])[(9.5f, 0, 0), (8, 24, 40), (7.4f, 28, 160), (8.2f, 22, 270), (5.6f, 38, 215)])
                {
                    var t = HbStalk(l, h, tilt, yaw, Tint.Stem, 0.2f);
                    HbFlower(l, t, 8, 1.9f, 0.85f, Tint.White, Tint.Yellow, 0.75f, -8, yaw);
                    l.Add(HbCube((t.X, t.Y + 1.05f, t.Z), 0.45f, Tint.Yellow));
                    for (int k = 0; k < 4; k++) l.Add(WfHair(WfOn(8, 8, t, 0.2f + k * 0.15f), 2.2f, Tint.Leaf, yaw + k * 97, 25));
                }
                break;
            case FlowerForm.Cilantro:
                foreach (var (h, tilt, yaw) in ((float, float, float)[])[(9.5f, 0, 0), (8.2f, 24, 100), (8, 25, 230)])
                {
                    var t = HbStalk(l, h, tilt, yaw, Tint.Stem, 0.25f);
                    for (int k = 0; k < 5; k++)
                    {
                        float a = k * MathF.Tau / 5 + yaw, r = 1.6f;
                        l.Add(HbCube((t.X + MathF.Cos(a) * r, t.Y + 0.4f, t.Z + MathF.Sin(a) * r), 0.5f, k % 2 == 0 ? Tint.White : Tint.PalePink));
                    }
                    l.Add(HbCube((t.X, t.Y + 0.7f, t.Z), 0.5f, Tint.PalePink));
                }
                foreach (float yaw in (float[])[20, 90, 165, 240, 310]) // gelappte Fächer
                {
                    var t = HbStalk(l, 4.4f, 42, yaw, Tint.Stem, 0.18f);
                    foreach (float s in (float[])[-55, 0, 55]) HbLeaf(l, t, 1.9f, 1.6f, Tint.BrightLeaf, yaw + s, 8);
                }
                break;
            case FlowerForm.Marjoram:
                foreach (var (h, tilt, yaw) in ((float, float, float)[])[(7.6f, 0, 0), (7, 26, 20), (6.6f, 28, 110), (7, 25, 200), (6.4f, 29, 290)])
                {
                    var tip = HbStalk(l, h, tilt, yaw, Tint.RedStem, 0.22f);
                    for (int k = 0; k < 4; k++)
                        foreach (int s in (int[])[0, 180])
                            l.Add(WfFlat(WfOn(8, 8, tip, 0.25f + k * 0.17f), 1.5f, 1.2f, Tint.GreyLeaf, yaw + 90 + s + k * 90, 10));
                    HbBall(l, (tip.X, tip.Y + 0.4f, tip.Z), 0.9f, 6, 0.42f, Tint.GreenWhite);
                    HbBall(l, (tip.X, tip.Y + 0.7f, tip.Z), 0.9f, 4, 0.32f, Tint.Pink);
                }
                break;
            case FlowerForm.Mint:
                foreach (var (x, z, h) in ((float, float, float)[])[(8, 8, 9.6f), (5.8f, 9.4f, 7.6f), (10.4f, 7, 8.4f), (9.4f, 10.4f, 6.6f), (6.6f, 5.8f, 7)])
                {
                    HbStalk(l, h, 0, 0, Tint.Stem, 0.25f, x, z);
                    for (int k = 0; k < 4; k++)
                        foreach (int s in (int[])[0, 180])
                            HbLeaf(l, (x, 3 + k * h * 0.2f, z), 2.3f - k * 0.25f, 1.5f, k % 2 == 0 ? Tint.Leaf : Tint.DarkLeaf, k * 90 + s + x * 20, 16);
                    for (int k = 0; k < 3; k++) l.Add(HbCube((x, 2 + h - 0.6f + k * 0.75f, z), 0.6f - k * 0.13f, k == 1 ? Tint.Lavender : Tint.PaleViolet, k * 45, 0.34f));
                }
                break;
            case FlowerForm.Saffron:
                foreach (var (x, z, h) in ((float, float, float)[])[(7.4f, 8, 5.4f), (10, 9.4f, 4), (8.8f, 6, 4.4f)])
                {
                    HbStalk(l, h, 0, 0, Tint.Cream, 0.32f, x, z);
                    PfPetals(l, Hb(Tint.Purple), x, 1.8f + h, z, 3, x * 40, 3.4f, 1.7f, 48);
                    PfPetals(l, Hb(Tint.Violet), x, 1.9f + h, z, 3, x * 40 + 60, 3.4f, 1.6f, 58);
                    PfPetals(l, Hb(Tint.Red), x, 2.3f + h, z, 3, x * 40 + 30, 3.3f, 0.32f, 52); // die drei Narben ragen heraus
                    l.Add(PB(x - 0.2f, 2 + h, z - 0.2f, x + 0.2f, 4.4f + h, z + 0.2f, Hb(Tint.Yellow)));
                }
                for (int k = 0; k < 13; k++) l.Add(WfHair((8, 2, 8), 5.5f + k % 3, k % 4 == 0 ? Tint.GreyLeaf : Tint.DarkLeaf, k * 137.5f, 38 + k % 3 * 10));
                break;
            case FlowerForm.Sage:
                foreach (var (h, tilt, yaw) in ((float, float, float)[])[(11.5f, 0, 0), (9.6f, 18, 70), (9.2f, 20, 200)])
                {
                    var tip = HbStalk(l, h, tilt, yaw, Tint.GreyLeaf, 0.28f);
                    for (int k = 0; k < 4; k++)
                    {
                        var p = WfOn(8, 8, tip, 0.56f + k * 0.14f);
                        for (int s = 0; s < 4; s++) l.Add(WfFlat(p, 1.7f - k * 0.25f, 0.75f, s % 2 == 0 ? Tint.BlueViolet : Tint.Blue, yaw + s * 90 + k * 45, 20));
                        l.Add(HbCube(p, 0.42f, Tint.Purple));
                    }
                }
                for (int k = 0; k < 8; k++) HbLeaf(l, (8, 2.3f + k * 0.35f, 8), 4.8f - k * 0.2f, 1.6f, k % 3 == 0 ? Tint.WoolLeaf : Tint.GreyLeaf, k * 137.5f, 26 + k * 4);
                break;
            case FlowerForm.Thyme:
                for (int k = 0; k < 11; k++)
                {
                    float yaw = k * 137.5f, tilt = k == 0 ? 0 : 22 + k * 4, h = 5.6f - k * 0.1f;
                    var tip = HbStalk(l, h, tilt, yaw, Tint.Wood, 0.16f);
                    for (int i = 0; i < 4; i++) l.Add(HbCube(WfOn(8, 8, tip, 0.3f + i * 0.2f), 0.55f, i % 2 == 0 ? Tint.DarkLeaf : Tint.Leaf, i * 45 + k * 20, 0.24f));
                    if (k % 2 == 0) HbBall(l, (tip.X, tip.Y + 0.2f, tip.Z), 0.6f, 5, 0.4f, Tint.Pink);
                }
                break;
            case FlowerForm.Angelica:
                foreach (var (h, tilt, yaw, r, n) in ((float, float, float, float, int)[])[(11, 0, 0, 2.2f, 26), (9.4f, 27, 60, 1.6f, 18), (9, 29, 235, 1.6f, 18)])
                {
                    var t = HbStalk(l, h, tilt, yaw, Tint.Purple, h > 10 ? 0.65f : 0.4f);
                    HbBall(l, (t.X, t.Y + r * 0.5f, t.Z), r, n, 0.42f, Tint.GreenWhite, 0.85f);
                    l.Add(HbCube((t.X, t.Y + r * 0.4f, t.Z), r * 0.6f, Tint.Leaf));
                }
                foreach (float yaw in (float[])[15, 130, 190, 300])
                {
                    var t = HbStalk(l, 5.6f, 55, yaw, Tint.Stem, 0.25f);
                    foreach (var (at, s) in ((float, float)[])[(0.6f, 70), (0.6f, -70), (0.95f, 50), (0.95f, -50), (1, 0)]) HbLeaf(l, WfOn(8, 8, t, at), 2.2f, 1.3f, Tint.Leaf, yaw + s, 6);
                }
                break;
            case FlowerForm.Arnica:
                foreach (var (h, tilt, yaw, len) in ((float, float, float, float)[])[(9.5f, 0, 0, 3), (7.4f, 28, 110, 2.5f), (6.8f, 30, 250, 2.4f)])
                {
                    var t = HbStalk(l, h, tilt, yaw, Tint.Stem, 0.28f);
                    PfPetals(l, Hb(Tint.Orange), t.X, t.Y - 0.1f, t.Z, 7, yaw + 14, len * 0.84f, 0.8f, -6);
                    HbFlower(l, t, 8, len, 0.75f, Tint.Gold, Tint.Orange, 0.95f, 12, yaw);
                    foreach (int s in (int[])[90, 270]) l.Add(WfFlat(WfOn(8, 8, t, 0.5f), 1.7f, 0.8f, Tint.Leaf, yaw + s, 25));
                }
                foreach (float yaw in (float[])[0, 72, 144, 216, 288]) HbLeaf(l, (8, 2, 8), 4.6f, 2.2f, Tint.Leaf, yaw + 20, 8);
                break;
            case FlowerForm.Chicory:
                foreach (var (h, tilt, yaw) in ((float, float, float)[])[(12, 0, 0), (9.4f, 30, 45), (8.4f, 34, 170), (10, 27, 285)])
                {
                    var t = HbStalk(l, h, tilt, yaw, Tint.DarkLeaf, 0.25f);
                    HbFlower(l, t, 9, 2.3f, 0.95f, Tint.SkyBlue, Tint.Blue, 0.4f, 12, yaw);
                    var side = WfOn(8, 8, t, 0.62f); // Blüten sitzen auch ungestielt am Stängel
                    HbFlower(l, (side.X + 0.5f, side.Y, side.Z + 0.3f), 8, 1.8f, 0.85f, Tint.SkyBlue, Tint.Blue, 0.35f, 25, yaw + 20);
                }
                foreach (float yaw in (float[])[10, 100, 190, 280]) HbLeaf(l, (8, 2, 8), 4, 1.4f, Tint.DarkLeaf, yaw, 18);
                break;
            case FlowerForm.Coltsfoot:
                foreach (var (x, z, h) in ((float, float, float)[])[(7.6f, 8, 7.6f), (10.2f, 9.6f, 5.6f), (6.2f, 10, 5)])
                {
                    HbStalk(l, h, 0, 0, Tint.RedStem, 0.45f, x, z);
                    for (float y = 3; y < 1.4f + h; y += 1.3f) l.Add(PC(x, y, z, 0.62f, 0.32f, 0.62f, Hb(Tint.Purple), 0, y * 60, 0));
                    HbFlower(l, (x, 2 + h, z), 14, 2.1f, 0.36f, Tint.Yellow, Tint.Gold, 0.7f, 10, x * 10);
                }
                foreach (var (yaw, len) in ((float, float)[])[(35, 4), (150, 4.2f), (265, 3.8f)]) // hufförmig: breit, am Stiel eingeschnitten
                {
                    var t = HbStalk(l, 3.6f, 60, yaw, Tint.Stem, 0.25f);
                    l.Add(WfFlat(t, len, 3.6f, Tint.Leaf, yaw, 4));
                    foreach (int s in (int[])[-1, 1]) l.Add(WfFlat(t, len * 0.72f, 2.4f, Tint.Leaf, yaw + s * 50, 5));
                }
                break;
            case FlowerForm.Foxglove:
                foreach (var (x, z, h, yaw) in ((float, float, float, float)[])[(7.4f, 8.4f, 13, 100), (10.2f, 7.4f, 9.4f, 80)])
                {
                    HbStalk(l, h, 0, 0, Tint.Stem, 0.32f, x, z);
                    int n = (int)(h * 0.62f);
                    for (int k = 0; k < n; k++)
                    {
                        float s = 1 - k * 0.6f / n, y = 2 + h * (0.36f + 0.58f * k / n), turn = yaw + (k % 3 - 1) * 42;
                        l.Add(PR(x - 0.62f * s, y - 0.55f * s, z + 0.25f, x + 0.62f * s, y + 0.55f * s, z + 0.25f + 2.1f * s, Hb(Tint.Magenta), 32, turn, 0, x, y, z));
                        l.Add(PR(x - 0.82f * s, y - 0.75f * s, z + 0.25f + 2.1f * s, x + 0.82f * s, y + 0.68f * s, z + 0.6f + 2.2f * s, Hb(Tint.PalePink), 32, turn, 0, x, y, z));
                    }
                    l.Add(HbCube((x, 2.3f + h, z), 0.45f, Tint.GreenWhite));
                }
                foreach (float yaw in (float[])[20, 90, 160, 230, 300]) HbLeaf(l, (8, 2, 8), 5, 2.4f, Tint.Leaf, yaw, 16);
                break;
            case FlowerForm.Horehound:
                foreach (var (h, tilt, yaw) in HbTuft)
                {
                    var tip = HbStalk(l, h + 1, tilt, yaw, Tint.WoolLeaf, 0.45f);
                    for (int k = 0; k < 4; k++)
                    {
                        var p = WfOn(8, 8, tip, 0.3f + k * 0.22f);
                        foreach (int s in (int[])[0, 180]) l.Add(WfFlat((p.X, p.Y - 0.3f, p.Z), 2.2f - k * 0.25f, 1.9f - k * 0.2f, k % 2 == 0 ? Tint.GreyLeaf : Tint.WoolLeaf, yaw + s + k * 90, -4));
                        if (k > 0) HbBall(l, p, 0.75f, 7, 0.36f, Tint.White, 0.5f);
                    }
                }
                break;
            case FlowerForm.Marigold:
                foreach (var (h, tilt, yaw) in ((float, float, float)[])[(8.5f, 0, 0), (7.4f, 27, 80), (7, 29, 215)])
                {
                    var t = HbStalk(l, h, tilt, yaw, Tint.Stem, 0.35f);
                    PfPetals(l, Hb(Tint.Orange), t.X, t.Y, t.Z, 10, yaw, 2.6f, 1.1f, 4);
                    PfPetals(l, Hb(Tint.Gold), t.X, t.Y + 0.3f, t.Z, 8, yaw + 18, 1.9f, 1.0f, 22);
                    l.Add(HbCube((t.X, t.Y + 0.8f, t.Z), 0.62f, Tint.Wood, 45, 0.4f));
                }
                for (int k = 0; k < 7; k++) HbLeaf(l, (8, 2.2f + k * 0.5f, 8), 4.2f - k * 0.2f, 1.5f, Tint.BrightLeaf, k * 137.5f, 22);
                break;
            case FlowerForm.Rockrose:
                foreach (var (h, tilt, yaw) in ((float, float, float)[])[(8.6f, 0, 0), (7.8f, 32, 30), (7.4f, 34, 150), (7.8f, 32, 265)])
                {
                    var t = HbStalk(l, h, tilt, yaw, Tint.Wood, 0.32f);
                    for (int k = 0; k < 4; k++)
                        foreach (int s in (int[])[0, 180]) l.Add(WfFlat(WfOn(8, 8, t, 0.3f + k * 0.18f), 2.1f, 0.75f, Tint.DarkLeaf, yaw + s + k * 90, 28));
                    PfPetals(l, Hb(Tint.Pink), t.X, t.Y, t.Z, 5, yaw, 2.1f, 2.1f, 22);
                    HbBall(l, (t.X, t.Y + 0.5f, t.Z), 0.5f, 5, 0.32f, Tint.Yellow, 0.6f);
                }
                break;
            case FlowerForm.Rosemary:
                foreach (var (h, tilt, yaw) in ((float, float, float)[])[(11, 0, 0), (9.6f, 18, 40), (9.4f, 20, 165), (9.8f, 17, 280), (7, 32, 100), (7, 33, 225)])
                {
                    var tip = HbStalk(l, h, tilt, yaw, Tint.Wood, 0.25f);
                    for (int k = 0; k < 11; k++) l.Add(WfHair(WfOn(8, 8, tip, 0.18f + k * 0.08f), 1.9f, k % 3 == 0 ? Tint.GreyLeaf : Tint.Needle, k * 137.5f, 38));
                    foreach (float at in (float[])[0.55f, 0.75f]) { var p = WfOn(8, 8, tip, at); l.Add(HbCube((p.X + 0.5f, p.Y, p.Z + 0.4f), 0.45f, Tint.PaleBlue)); }
                }
                break;
            case FlowerForm.Borage:
                foreach (var (h, tilt, yaw) in ((float, float, float)[])[(9.6f, 4, 0), (8.4f, 26, 60), (8, 28, 185), (8.2f, 26, 300)])
                {
                    var t = HbStalk(l, h, tilt, yaw, Tint.WoolLeaf, 0.35f);
                    PfPetals(l, Hb(Tint.Purple), t.X, t.Y - 0.2f, t.Z, 5, yaw + 36, 1.7f, 0.4f, 0);
                    PfPetals(l, Hb(Tint.Blue), t.X, t.Y, t.Z, 5, yaw, 1.4f, 1.35f, 4);
                    PfPetals(l, Hb(Tint.Blue), t.X, t.Y, t.Z, 5, yaw, 2.4f, 0.65f, 4);
                    l.Add(HbCube((t.X, t.Y + 0.55f, t.Z), 0.5f, Tint.White));
                    l.Add(PB(t.X - 0.2f, t.Y + 0.6f, t.Z - 0.2f, t.X + 0.2f, t.Y + 1.6f, t.Z + 0.2f, Hb(Tint.Berry)));
                }
                foreach (float yaw in (float[])[25, 100, 170, 245, 320]) HbLeaf(l, (8, 2.4f, 8), 4.6f, 2.6f, Tint.Leaf, yaw, 20);
                break;
            default: // Glockenblume
                foreach (var (h, tilt, yaw) in ((float, float, float)[])[(11, 0, 0), (9.4f, 20, 100), (8.8f, 22, 230)])
                {
                    var tip = HbStalk(l, h, tilt, yaw, Tint.Stem, 0.22f);
                    Bell(tip, 1, yaw);
                    for (int k = 0; k < 2; k++)
                    {
                        var p = WfOn(8, 8, tip, 0.8f - k * 0.2f);
                        float a = PfRad(yaw + 60 + k * 180);
                        Bell((p.X + MathF.Sin(a) * 1.6f, p.Y + 0.5f, p.Z + MathF.Cos(a) * 1.6f), 0.85f, yaw);
                        l.Add(WfHair(p, 1.7f, Tint.Stem, yaw + 60 + k * 180, 16));
                    }
                    foreach (int s in (int[])[0, 180]) l.Add(WfFlat(WfOn(8, 8, tip, 0.35f), 2.6f, 0.6f, Tint.Leaf, yaw + s, 25));
                }
                foreach (float yaw in (float[])[0, 72, 144, 216, 288]) l.Add(WfFlat((8, 2, 8), 3, 1, Tint.Leaf, yaw, 15));
                break;
        }
        return l;

        void Bell((float X, float Y, float Z) t, float s, float yaw)
        {
            l.Add(PC(t.X, t.Y + 0.9f * s, t.Z, 0.8f * s, 0.9f * s, 0.8f * s, Hb(Tint.BlueViolet), 0, yaw, 0));
            PfPetals(l, Hb(Tint.BlueViolet), t.X, t.Y + 1.6f * s, t.Z, 5, yaw, 1.7f * s, 1.05f * s, 38);
            l.Add(PC(t.X, t.Y + 1.95f * s, t.Z, 0.55f * s, 0.2f * s, 0.55f * s, Hb(Tint.Lavender), 0, yaw, 0));
            l.Add(PC(t.X, t.Y + 2.2f * s, t.Z, 0.16f, 0.4f * s, 0.16f, Hb(Tint.Cream)));
        }
    }

    /// <summary>Haarfeines Blatt.</summary>
    private static ModelBox WfHair((float X, float Y, float Z) at, float len, Tint t, float yaw, float rise) => WfFlat(at, len, 0.32f, t, yaw, rise);

    /// <summary>Ein flaches Blatt aus einem Stück.</summary>
    private static ModelBox WfFlat((float X, float Y, float Z) at, float len, float width, Tint t, float yaw, float rise) =>
        PR(at.X - width / 2, at.Y, at.Z, at.X + width / 2, at.Y + 0.3f, at.Z + len, Hb(t), -rise, yaw, 0, at.X, at.Y, at.Z);

    // ---------------- Bündel ----------------

    /// <summary>
    /// Ein Bündel hängt kopfüber an seiner Schnur: oben die Stängel, um die die Schnur gewickelt ist, nach unten breiter das Laub, ganz unten die Blüten.
    /// Getrocknet ist es schmaler, fahler, und die Blätter rollen sich ein.
    /// </summary>
    private static List<ModelBox> HerbBundleBoxes(ushort block)
    {
        int index = HerbBundles.IndexOf(block);
        bool dried = Meadow.IsDriedBundle(block);
        var look = HerbBundles.All[index].Look;
        float U(int part, int k) => (float)Hashing.Unit(9680 + index, part, k, 0);
        float wide = dried ? 0.78f : 1;
        var l = new List<ModelBox>
        {
            PB(7.8f, 13.4f, 7.8f, 8.2f, 16, 8.2f, Hb(Tint.Cord)), // die Schlaufe
            PC(8, 12.2f, 8, 1.25f, 0.65f, 1.25f, Hb(Tint.Cord)),
            PC(8, 12.2f, 8, 1.25f, 0.6f, 1.25f, Hb(Tint.Cord), 0, 45, 0),
        };
        for (int i = 0; i < 11; i++)
        {
            float yaw = i * 137.5f + U(i, 0) * 3, tilt = i == 0 ? 0 : (6 + i * 1.7f) * wide, len = 7.4f + U(i, 1) * 1.8f;
            // Modulo 90° liegen die Stängel mindestens 2° auseinander, und jedes Blatt kippt ein wenig zur Seite: Fast parallele Flächen dicht beieinander flimmern
            float thick = 0.17f + i % 4 * 0.035f; // verschieden dick: sie laufen alle durch den Knoten, gleich dicke lägen dort Fläche in Fläche
            // vom Knoten nach unten: dieselben Bausteine, nur mit umgedrehter Neigung
            float s = MathF.Sin(PfRad(tilt)), c = MathF.Cos(PfRad(tilt)), sx = MathF.Sin(PfRad(yaw)), cz = MathF.Cos(PfRad(yaw));
            (float X, float Y, float Z) Down(float d) => (8 + d * s * sx, 12.4f - d * c, 8 + d * s * cz);
            l.Add(PR(8 - thick, 12.4f - len, 8 - thick, 8 + thick, 13.6f, 8 + thick, Hb(look.Third is Tint.Purple ? Tint.Purple : Tint.Stem, dried), -tilt, yaw, 0, 8, 12.4f, 8));
            for (int k = 0; k < 4; k++)
            {
                var p = Down(len * (0.3f + k * 0.15f));
                float turn = yaw + k * 90 + U(i, 2 + k) * 50, size = (1.7f - k * 0.1f) * (dried ? 0.8f : 1);
                l.Add(PR(p.X - size * 0.4f, p.Y - size, p.Z - 0.14f, p.X + size * 0.4f, p.Y + size * 0.5f, p.Z + 0.14f, Hb(look.Leaf, dried), dried ? 30 : 18, turn, U(i, 14 + k) * 18 - 9, p.X, p.Y, p.Z));
            }
            var end = Down(len);
            // Blüten: vier, fünf kleine rund um das Ende des Stängels, dazwischen schaut Laub hervor
            float half = dried ? 0.27f : 0.33f;
            for (int k = 0; k < 5; k++)
            {
                float turn = PfRad(yaw + k * 137.5f), off = k == 0 ? 0 : 0.62f, up = k * 0.42f - 0.3f;
                l.Add(PR(end.X + MathF.Sin(turn) * off - half, end.Y + up - half * 0.7f, end.Z + MathF.Cos(turn) * off - half, end.X + MathF.Sin(turn) * off + half, end.Y + up + half * 0.7f, end.Z + MathF.Cos(turn) * off + half,
                    Hb(look.Third is { } third and not Tint.Purple && k == 0 ? third : look.Bloom, dried), U(i, 7) * 40 - 20, yaw + k * 40, U(i, 8 + k) * 40 - 20, end.X, end.Y + up, end.Z));
            }
        }
        return l;
    }
}
