using Selfcraft.Core.Content;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Wildblumen (<see cref="WildFlowers"/>) in der Hand, am Boden, als Symbol und im Topf, mit den Bausteinen der übrigen Pflanzen
/// (<c>Models.FormsPlant.cs</c>): Pixel von der Blockecke, Fuß bei y = 2. Jede Art hat ihren eigenen Wuchs.
/// </summary>
public static partial class Models
{
    /// <summary>Körper einer Wildblume, in die Blockmitte gerückt; null für alles andere.</summary>
    internal static IReadOnlyList<ModelBox>? WildFlowerForm(ushort id) => WildFlowers.Of(id) is { } f ? PfCenter(WildFlowerBoxes(f)) : null;

    private static int Wf(Swatch s) => WaterArt.Tile(s);

    private static List<ModelBox> WildFlowerBoxes(WildFlower f) => Herbs.Is(f.Id) ? HerbBoxes(f) : f.Form switch
    {
        FlowerForm.Catmint => WfCatmintForm(),
        FlowerForm.Forgetmenot => WfForgetmenotForm(),
        FlowerForm.Edelweiss => WfEdelweissForm(),
        FlowerForm.Horsetail => WfHorsetailForm(),
        FlowerForm.Mallow => WfMallowForm(),
        FlowerForm.Chervil => WfChervilForm(),
        FlowerForm.Poppy => WfGoldPoppyForm(),
        FlowerForm.Lily => WfLilyForm(),
        FlowerForm.Woad => WfWoadForm(),
        FlowerForm.Grass => WfRedtopForm(),
        FlowerForm.Bluebell => WfBluebellForm(),
        FlowerForm.Pipe => f.Id == WildFlowers.PinkGhostPipe ? WfPipeForm(Swatch.WaxPink, [(7.2f, 8, 9.5f, -1), (9.6f, 9, 11, 1), (9, 6.4f, 6.5f, 1)], 1.3f)
            : f.Id == WildFlowers.RedGhostPipe ? WfPipeForm(Swatch.WaxRed, [(7.4f, 8, 4.6f, -1), (9.4f, 9.2f, 3.8f, 1), (8.6f, 6.4f, 5.4f, 1), (6.2f, 6.6f, 2.8f, -1), (10.6f, 6.8f, 2.6f, 1), (6.4f, 9.6f, 3.2f, -1)], 0.8f)
            : WfPipeForm(Swatch.WaxWhite, [(7.4f, 8, 7.5f, -1), (9.4f, 9.2f, 5.6f, 1), (8.6f, 6.4f, 4.4f, 1), (6.2f, 6.6f, 3.4f, -1)], 1),
        FlowerForm.Daffodil => WfDaffodilForm(),
        FlowerForm.Mugwort => WfMugwortForm(),
        _ => f.Id == WildFlowers.OrangeLupine ? WfLupineForm(Swatch.Orange, [(6.6f, 8, 11.5f, 1.5f), (10, 8.6f, 9, 1.4f)])
            : f.Id == WildFlowers.PurpleLupine ? WfLupineForm(Swatch.Violet, [(5, 7.6f, 8, 0.75f), (7.2f, 9, 12.5f, 0.85f), (9.4f, 7.4f, 10.4f, 0.85f), (11.6f, 9.2f, 7, 0.7f)])
            : f.Id == WildFlowers.RedLupine ? WfLupineForm(Swatch.Red, [(8, 8, 13, 1.8f), (4.8f, 9, 6.6f, 0.75f), (11.4f, 7.2f, 7.4f, 0.75f)])
            : f.Id == WildFlowers.WhiteLupine ? WfLupineForm(Swatch.White, [(5.6f, 7.2f, 11, 1.1f), (8.4f, 9.4f, 8, 1.2f), (11, 7.6f, 12.5f, 1)], 1.9f)
            : WfLupineForm(Swatch.Blue, [(8, 7.6f, 12.5f, 1.3f), (5.6f, 9.2f, 9.4f, 1.3f), (10.6f, 8.8f, 8.4f, 1.3f)]),
    };

    /// <summary>Ein Stängel vom Fußpunkt (x, z), geneigt und gedreht; gibt die Spitze zurück.</summary>
    private static (float X, float Y, float Z) WfStalk(List<ModelBox> list, float x, float z, float h, float tilt, float yaw, Swatch tile = Swatch.Stem, float half = 0.35f)
    {
        PfLean(list, [PB(x - half, 2, z - half, x + half, 2 + h, z + half, Wf(tile))], tilt, yaw, x, 2, z);
        return PfTip(x, 2, z, h, tilt, yaw);
    }

    /// <summary>Ein Punkt auf halbem Weg: der Anteil <paramref name="t"/> vom Fuß zur Spitze.</summary>
    private static (float X, float Y, float Z) WfOn(float x, float z, (float X, float Y, float Z) tip, float t) => (x + (tip.X - x) * t, 2 + (tip.Y - 2) * t, z + (tip.Z - z) * t);

    private static ModelBox WfCube((float X, float Y, float Z) at, float half, Swatch s, float turn = 0) => PC(at.X, at.Y, at.Z, half, half, half, Wf(s), 0, turn, 0);

    /// <summary>Ein flaches Blatt, das vom Punkt nach außen zeigt.</summary>
    private static ModelBox WfBlade((float X, float Y, float Z) at, float len, float width, Swatch s, float yaw, float rise) =>
        PR(at.X - width / 2, at.Y, at.Z, at.X + width / 2, at.Y + 0.3f, at.Z + len, Wf(s), -rise, yaw, 0, at.X, at.Y, at.Z);

    private static List<ModelBox> WfCatmintForm()
    {
        var list = new List<ModelBox>();
        foreach (var (h, tilt, yaw) in ((float, float, float)[])[(10.5f, 3, 0), (8.5f, 20, 100), (9, 18, 215), (7, 25, 310)])
        {
            var tip = WfStalk(list, 8, 8, h, tilt, yaw, Swatch.GreyLeaf);
            foreach (float t in new[] { 0.25f, 0.45f })
                foreach (float side in new[] { 90f, 270f })
                    list.Add(WfBlade(WfOn(8, 8, tip, t), 1.8f, 1.5f, Swatch.GreyLeaf, yaw + side, 15));
            foreach (var (t, half) in ((float, float)[])[(0.66f, 0.85f), (0.82f, 0.75f), (0.97f, 0.5f)])
                list.Add(WfCube(WfOn(8, 8, tip, t), half, Swatch.PaleViolet, 45));
        }
        return list;
    }

    private static List<ModelBox> WfForgetmenotForm()
    {
        var list = new List<ModelBox>();
        foreach (var (h, tilt, yaw) in ((float, float, float)[])[(5.5f, 0, 0), (4.6f, 30, 20), (4, 36, 95), (4.8f, 26, 160), (3.8f, 40, 235), (4.4f, 32, 300)])
        {
            var t = WfStalk(list, 8, 8, h, tilt, yaw, Swatch.Stem, 0.22f);
            list.Add(PB(t.X - 1.2f, t.Y, t.Z - 0.45f, t.X + 1.2f, t.Y + 0.35f, t.Z + 0.45f, Wf(Swatch.SkyBlue)));
            list.Add(PB(t.X - 0.45f, t.Y - 0.02f, t.Z - 1.2f, t.X + 0.45f, t.Y + 0.33f, t.Z + 1.2f, Wf(Swatch.SkyBlue)));
            list.Add(PB(t.X - 0.35f, t.Y + 0.35f, t.Z - 0.35f, t.X + 0.35f, t.Y + 0.65f, t.Z + 0.35f, Wf(Swatch.Yellow)));
        }
        foreach (float yaw in new[] { 30f, 110f, 190f, 270f, 340f }) list.Add(WfBlade((8, 2, 8), 3.4f, 1.3f, Swatch.Leaf, yaw, 25));
        return list;
    }

    private static List<ModelBox> WfEdelweissForm()
    {
        var list = new List<ModelBox>();
        foreach (var (h, tilt, yaw, len) in ((float, float, float, float)[])[(6.5f, 0, 0, 4), (4.6f, 34, 80, 3), (4.2f, 36, 240, 2.9f)])
        {
            var t = WfStalk(list, 8, 8, h, tilt, yaw, Swatch.GreyLeaf, 0.45f);
            // der Stern: lange und kurze schmale Hochblätter im Wechsel, darunter ein zweiter Kranz
            PfPetals(list, Wf(Swatch.White), t.X, t.Y, t.Z, 5, 10, len, 0.85f, 6);
            PfPetals(list, Wf(Swatch.White), t.X, t.Y + 0.15f, t.Z, 5, 46, len * 0.66f, 0.75f, 14);
            PfPetals(list, Wf(Swatch.SilverLeaf), t.X, t.Y - 0.2f, t.Z, 6, 28, len * 0.72f, 0.7f, 2);
            foreach (var (dx, dz) in ((float, float)[])[(0, 0), (-0.75f, 0.2f), (0.75f, 0.1f), (0.1f, -0.75f), (-0.1f, 0.75f)])
                list.Add(WfCube((t.X + dx, t.Y + 0.7f, t.Z + dz), 0.34f, Swatch.Yellow, 45));
        }
        foreach (float yaw in new[] { 20f, 95f, 165f, 240f, 315f }) list.Add(WfBlade((8, 2, 8), 3.2f, 1.1f, Swatch.SilverLeaf, yaw, 18));
        return list;
    }

    private static List<ModelBox> WfHorsetailForm()
    {
        var list = new List<ModelBox>();
        foreach (var (x, z, h) in ((float, float, float)[])[(8, 8, 11.5f), (5.6f, 9.4f, 8), (10.6f, 6.8f, 9.4f), (9.8f, 10.6f, 6)])
        {
            list.Add(PB(x - 0.4f, 2, z - 0.4f, x + 0.4f, 2 + h, z + 0.4f, Wf(Swatch.Horsetail)));
            list.Add(PB(x - 0.55f, 2 + h, z - 0.55f, x + 0.55f, 3.6f + h, z + 0.55f, Wf(Swatch.Bud)));
            for (float y = 4.4f; y < 2 + h - 0.8f; y += 2.6f)
            {
                list.Add(PB(x - 0.55f, y, z - 0.55f, x + 0.55f, y + 0.4f, z + 0.55f, Wf(Swatch.Node)));
                for (int k = 0; k < 4; k++) list.Add(WfBlade((x, y + 0.2f, z), 1.4f + (2 + h - y) * 0.16f, 0.3f, Swatch.Horsetail, k * 90 + y * 17, 40));
            }
        }
        return list;
    }

    private static List<ModelBox> WfMallowForm()
    {
        var list = new List<ModelBox>();
        foreach (var (h, tilt, yaw) in ((float, float, float)[])[(11, 0, 0), (9, 17, 110), (8, 20, 250)])
        {
            var tip = WfStalk(list, 8, 8, h, tilt, yaw);
            foreach (var (t, turn) in ((float, float)[])[(0.62f, 0), (0.82f, 36), (1, 18)])
            {
                var p = WfOn(8, 8, tip, t);
                PfPetals(list, Wf(Swatch.Orange), p.X, p.Y, p.Z, 5, turn, 1.5f, 1.4f, 42);
                list.Add(WfCube((p.X, p.Y + 0.6f, p.Z), 0.35f, Swatch.Gold));
            }
            list.Add(WfBlade(WfOn(8, 8, tip, 0.22f), 2.6f, 2.2f, Swatch.GreyLeaf, yaw + 100, 20));
            list.Add(WfBlade(WfOn(8, 8, tip, 0.38f), 2.4f, 2.0f, Swatch.GreyLeaf, yaw + 280, 20));
        }
        return list;
    }

    private static List<ModelBox> WfChervilForm()
    {
        var list = new List<ModelBox>();
        foreach (var (h, tilt, yaw) in ((float, float, float)[])[(12, 0, 0), (10, 22, 40), (9.5f, 24, 165), (8.5f, 26, 285)])
        {
            var t = WfStalk(list, 8, 8, h, tilt, yaw, Swatch.Stem, 0.28f);
            for (int k = 0; k < 6; k++)
            {
                float a = k * MathF.PI / 3 + yaw, r = 1.7f;
                var end = (t.X + MathF.Cos(a) * r, t.Y + 0.6f, t.Z + MathF.Sin(a) * r);
                list.Add(WfCube(end, 0.42f, Swatch.White, 45));
            }
            list.Add(WfCube((t.X, t.Y + 0.9f, t.Z), 0.45f, Swatch.White));
        }
        foreach (float yaw in new[] { 10f, 80f, 150f, 220f, 290f })
        {
            list.Add(WfBlade((8, 3, 8), 4, 0.6f, Swatch.Leaf, yaw, 30));
            list.Add(WfBlade((8, 3.8f, 8), 2.6f, 1.6f, Swatch.Leaf, yaw + 20, 34));
        }
        return list;
    }

    private static List<ModelBox> WfGoldPoppyForm()
    {
        var list = new List<ModelBox>();
        foreach (var (h, tilt, yaw, open) in ((float, float, float, bool)[])[(8, 0, 0, true), (6.4f, 24, 130, true), (5.6f, 28, 265, false)])
        {
            var t = WfStalk(list, 8, 8, h, tilt, yaw, Swatch.BlueLeaf, 0.3f);
            if (!open)
            {
                list.Add(PB(t.X - 0.6f, t.Y, t.Z - 0.6f, t.X + 0.6f, t.Y + 2, t.Z + 0.6f, Wf(Swatch.Gold)));
                continue;
            }
            PfPetals(list, Wf(Swatch.Gold), t.X, t.Y, t.Z, 4, 20, 2.6f, 2.8f, 55);
            list.Add(PB(t.X - 0.6f, t.Y, t.Z - 0.6f, t.X + 0.6f, t.Y + 0.7f, t.Z + 0.6f, Wf(Swatch.Orange)));
        }
        for (int k = 0; k < 14; k++) list.Add(WfBlade((8, 2.2f + k % 3 * 0.5f, 8), 3 + k % 4 * 0.6f, 0.45f, Swatch.BlueLeaf, k * 137.5f, 20 + k % 3 * 14));
        return list;
    }

    private static List<ModelBox> WfLilyForm()
    {
        var list = new List<ModelBox>
        {
            // der Stiel: aufrecht, dann im Bogen zur Seite
            PB(6.8f, 2, 6.8f, 7.3f, 10.4f, 7.3f, Wf(Swatch.Stem)),
            PR(6.8f, 9.9f, 6.8f, 9.6f, 10.4f, 7.3f, Wf(Swatch.Stem), 0, 0, 32, 7, 10.1f, 7),
            PB(9, 11.3f, 6.8f, 11.8f, 11.8f, 7.3f, Wf(Swatch.Stem)),
            PR(11.4f, 11.3f, 6.8f, 14.2f, 11.8f, 7.3f, Wf(Swatch.Stem), 0, 0, -28, 11.6f, 11.55f, 7),
        };
        // zwei breite Blätter, unten und an der Spitze schmal
        foreach (var (from, to, half) in ((float, float, float)[])[(2, 4, 0.7f), (4, 7.6f, 1.7f), (7.6f, 9.2f, 1.15f), (9.2f, 10.4f, 0.5f)])
        {
            list.Add(PR(6 - half, from, 7.6f, 6 + half, to, 8.1f, Wf(Swatch.Leaf), 0, 0, 26, 6, 2, 8));
            list.Add(PR(9.8f - half * 0.85f, 2 + (from - 2) * 0.75f, 8.2f, 9.8f + half * 0.85f, 2 + (to - 2) * 0.75f, 8.7f, Wf(Swatch.Leaf), 6, 55, -34, 9.8f, 2, 8.4f));
        }
        foreach (var (x, at, y, half) in ((float, float, float, float)[])[(7.9f, 10.6f, 9.4f, 0.62f), (9.6f, 11.4f, 7.2f, 0.6f), (11.2f, 11.4f, 9.6f, 0.55f), (12.8f, 10.9f, 7.4f, 0.5f), (14.1f, 10.1f, 8.2f, 0.42f)])
        {
            list.Add(PB(x - 0.12f, y, 6.93f, x + 0.12f, at + 0.2f, 7.17f, Wf(Swatch.Stem)));
            list.Add(PB(x - half, y - half * 1.5f, 7.05f - half, x + half, y + 0.1f, 7.05f + half, Wf(Swatch.White)));
            list.Add(PB(x - half * 1.3f, y - half * 1.95f, 7.05f - half * 1.3f, x + half * 1.3f, y - half * 1.5f, 7.05f + half * 1.3f, Wf(Swatch.White)));
        }
        return list;
    }

    private static List<ModelBox> WfWoadForm()
    {
        var list = new List<ModelBox> { PB(7.6f, 2, 7.6f, 8.4f, 12, 8.4f, Wf(Swatch.Stem)) };
        for (int k = 0; k < 9; k++) list.Add(WfBlade((8, 2 + k * 0.9f, 8), 4.6f - k * 0.3f, 1.3f, Swatch.BlueLeaf, k * 137.5f, 30 + k * 3));
        foreach (var (dx, dy, dz) in ((float, float, float)[])[(0, 1.6f, 0), (2.4f, 0.6f, 0.4f), (-2.3f, 0.8f, -0.5f), (0.4f, 0.3f, 2.4f), (-0.5f, 0.5f, -2.3f)])
        {
            (float X, float Y, float Z) c = (8 + dx, 12 + dy, 8 + dz);
            list.Add(PR(7.85f, 10.4f, 7.85f, 8.15f, 10.4f + 1.4f + dy, 8.15f, Wf(Swatch.Stem), dz * 16, 0, -dx * 16, 8, 10.4f, 8));
            foreach (var (ox, oz) in ((float, float)[])[(-0.6f, -0.3f), (0.6f, 0.4f), (0, -0.7f), (-0.2f, 0.7f)])
                list.Add(WfCube((c.X + ox, c.Y + ox * 0.4f, c.Z + oz), 0.42f, Swatch.Yellow, 45));
        }
        return list;
    }

    private static List<ModelBox> WfRedtopForm()
    {
        var list = new List<ModelBox>();
        for (int k = 0; k < 9; k++)
        {
            float yaw = k * 137.5f, tilt = k == 0 ? 0 : 10 + k * 7 % 18, h = 7.5f + k * 5 % 4;
            var t = WfStalk(list, 8, 8, h, tilt, yaw, Swatch.Stem, 0.18f);
            foreach (var (dx, dy, dz) in ((float, float, float)[])[(0, 0.4f, 0), (0.8f, -0.5f, 0.2f), (-0.7f, -0.9f, -0.3f), (0.2f, -1.6f, 0.8f)])
                list.Add(WfCube((t.X + dx, t.Y + dy, t.Z + dz), 0.28f, Swatch.Rust, 45));
            list.Add(WfBlade((8, 2, 8), 3.2f, 0.5f, Swatch.Leaf, yaw + 60, 45));
        }
        return list;
    }

    private static List<ModelBox> WfBluebellForm()
    {
        var list = new List<ModelBox>
        {
            PB(7.6f, 2, 7.7f, 8.2f, 11, 8.3f, Wf(Swatch.Stem)),
            PR(7.6f, 10.5f, 7.7f, 11.2f, 11.1f, 8.3f, Wf(Swatch.Stem), 0, 0, 24, 8, 10.8f, 8),
            PB(10.9f, 11.95f, 7.7f, 13.2f, 12.45f, 8.3f, Wf(Swatch.Stem)),
            PR(4.4f, 8.6f, 8.0f, 7.9f, 9.1f, 8.5f, Wf(Swatch.Stem), 0, 0, -26, 7.9f, 8.85f, 8.25f),
        };
        // schmale Glocken einzeln an kurzen Stielen, der Saum zurückgebogen
        foreach (var (x, at, y, z) in ((float, float, float, float)[])[(9.4f, 11.2f, 8.6f, 8), (11.3f, 12, 9.8f, 8), (13.2f, 12.2f, 8.4f, 8), (6.4f, 8.6f, 6, 8.25f), (4.6f, 7.6f, 4.6f, 8.25f)])
        {
            list.Add(PB(x - 0.12f, y + 1.2f, z - 0.12f, x + 0.12f, at, z + 0.12f, Wf(Swatch.Stem)));
            list.Add(PB(x - 0.45f, y - 0.6f, z - 0.45f, x + 0.45f, y + 1.3f, z + 0.45f, Wf(Swatch.BlueViolet)));
            list.Add(PB(x - 0.8f, y - 1, z - 0.3f, x + 0.8f, y - 0.6f, z + 0.3f, Wf(Swatch.BlueViolet)));
        }
        foreach (float yaw in new[] { 20f, 110f, 200f, 290f }) list.Add(WfBlade((8, 2, 8), 6, 1.1f, Swatch.Leaf, yaw, 40));
        return list;
    }

    private static List<ModelBox> WfPipeForm(Swatch body, (float X, float Z, float H, float Turn)[] pipes, float head)
    {
        var list = new List<ModelBox>();
        foreach (var (x, z, h, turn) in pipes)
        {
            list.Add(PB(x - 0.55f, 2, z - 0.55f, x + 0.55f, 2 + h, z + 0.55f, Wf(body)));
            // nickender Kopf: ein Bogen zur Seite, die Glocke hängt
            float cx = x + turn * 1.7f, wide = 0.95f * head, top = 2.3f + h, low = top - 2.1f * head;
            list.Add(PB(x - 0.55f + turn * 0.9f, 2 + h - 0.3f, z - 0.55f, x + 0.55f + turn * 0.9f, 2 + h + 0.8f, z + 0.55f, Wf(body)));
            list.Add(PB(cx - wide, low, z - wide, cx + wide, top, z + wide, Wf(body)));
            list.Add(PB(cx - wide * 0.62f, low - 0.4f, z - wide * 0.62f, cx + wide * 0.62f, low, z + wide * 0.62f, Wf(Swatch.Bud)));
            if (h > 3) list.Add(PR(x + 0.55f, 3.4f, z - 0.45f, x + 0.85f, 5.2f, z + 0.45f, Wf(body), 0, 0, -10, x, 3.4f, z));
        }
        return list;
    }

    private static List<ModelBox> WfDaffodilForm()
    {
        var list = new List<ModelBox>();
        foreach (var (x, h, lean) in ((float, float, float)[])[(8, 10.5f, 0), (6.4f, 7.4f, 12)])
        {
            list.Add(PR(x - 0.35f, 2, 7.6f, x + 0.35f, 2 + h, 8.3f, Wf(Swatch.Stem), 0, 0, lean, x, 2, 8));
            float top = 2 + h * MathF.Cos(PfRad(lean)), cx = x - h * MathF.Sin(PfRad(lean));
            // sechs Blütenblätter stehen senkrecht und schauen nach vorn, davor die Trompete
            for (int k = 0; k < 6; k++)
                list.Add(PR(cx - 0.8f, top, 8.2f, cx + 0.8f, top + 2.8f, 8.55f, Wf(Swatch.Yellow), 0, 0, k * 60 + 30, cx, top, 8.35f));
            list.Add(PB(cx - 0.8f, top - 0.8f, 8.55f, cx + 0.8f, top + 0.8f, 9.9f, Wf(Swatch.Orange)));
            list.Add(PB(cx - 1.0f, top - 1.0f, 9.7f, cx + 1.0f, top + 1.0f, 10.1f, Wf(Swatch.Gold)));
        }
        foreach (float yaw in new[] { 70f, 150f, 210f, 290f }) list.Add(WfBlade((8, 2, 8), 7.5f, 1.0f, Swatch.BlueLeaf, yaw, 66));
        return list;
    }

    private static List<ModelBox> WfMugwortForm()
    {
        var list = new List<ModelBox>();
        foreach (var (h, tilt, yaw) in ((float, float, float)[])[(12, 0, 0), (9.5f, 24, 70), (9, 26, 195), (8, 28, 300)])
        {
            var tip = WfStalk(list, 8, 8, h, tilt, yaw, Swatch.Bud, 0.3f);
            foreach (float t in new[] { 0.3f, 0.48f, 0.66f })
                for (int k = 0; k < 2; k++)
                {
                    var p = WfOn(8, 8, tip, t);
                    float a = yaw + 90 + k * 180 + t * 100;
                    list.Add(WfBlade(p, 2.4f, 0.7f, Swatch.SilverLeaf, a, 20));
                    list.Add(WfBlade(p, 1.6f, 0.5f, Swatch.GreyLeaf, a + 35, 40));
                }
            foreach (var (t, dx) in ((float, float)[])[(0.8f, 0.6f), (0.88f, -0.55f), (0.95f, 0.4f), (1.03f, 0)])
            {
                var p = WfOn(8, 8, tip, t);
                list.Add(WfCube((p.X + dx, p.Y, p.Z), 0.34f, Swatch.Bud, 45));
            }
        }
        return list;
    }

    private static List<ModelBox> WfLupineForm(Swatch petal, (float X, float Z, float H, float Wide)[] spikes, float step = 1.15f)
    {
        var list = new List<ModelBox>();
        foreach (var (x, z, h, wide) in spikes)
        {
            list.Add(PB(x - 0.3f, 2, z - 0.3f, x + 0.3f, 2 + h, z + 0.3f, Wf(Swatch.Stem)));
            int tier = 0;
            for (float y = 2 + h * 0.42f; y < 2 + h; y += step)
            {
                float half = wide * (0.3f + (2 + h - y) / (h * 0.58f) * 0.7f);
                list.Add(PC(x, y + 0.45f, z, half, 0.45f, half, Wf(petal), 0, tier++ * 37, 0));
            }
            list.Add(PB(x - 0.25f, 2 + h, z - 0.25f, x + 0.25f, 3.1f + h, z + 0.25f, Wf(Swatch.GreyLeaf)));
        }
        foreach (var (x, z) in ((float, float)[])[(5.4f, 6.2f), (10.8f, 10.6f), (6.6f, 11)])
        {
            list.Add(PR(x - 0.2f, 2, z - 0.2f, x + 0.2f, 5.4f, z + 0.2f, Wf(Swatch.Stem), 0, 0, 0, x, 2, z));
            for (int k = 0; k < 7; k++) list.Add(WfBlade((x, 5.2f, z), 2.6f, 0.8f, Swatch.Leaf, k * 360f / 7, 8));
        }
        return list;
    }
}
