using MfMetal = Selfcraft.Core.Items.Metal;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Fell, Leder, Federn, Zweige und Holzscheite, Gras und Fasern, Garn und Leinen, Segel, Bambus, Knochen und Wachs als Körper (siehe
/// <c>Models.FormsMaterial.cs</c>). Büschel (Gras, Fasern, Bambus) fächern ihre Halme um einen gemeinsamen Fuß, flache Dinge (Fell, Leder, Segel) stehen in der
/// X-Y-Ebene und sind vorn und hinten verschieden gemalt.
/// </summary>
public static partial class Models
{
    private static (List<ModelBox>, float)? MfSoft(ushort id)
    {
        if (id == ItemIds.Hide) return (MfHide(MfTile(MaterialFormParts.HideFur), MfTile(MaterialFormParts.HideFlesh)), 11.5f);
        if (TanneryForm(id) is { } stage) return stage; // Häute und Rinde (Models.Tannery.cs)
        if (id == ItemIds.Leather) return (MfLeather(), 10);
        if (id == ItemIds.Feather) return (MfFeather(), 12);
        if (id == ItemIds.Stick) return (MfStick(), 12);
        if (id == ItemIds.Firewood) return (MfFirewood(), MfFirewoodLong);
        if (id == DeadWoodItems.DryFirewood) return (DryFirewoodBoxes(), MfFirewoodLong);
        if (id == ItemIds.PeatPiece) return (MfPeat(), 10.5f);
        if (id == ItemIds.DryGrass) return (MfDryGrass(), 11);
        if (id == ItemIds.PlantFiber) return (MfPlantFiber(), 10);
        if (id == ItemIds.Cordage) return (MfCordage(), 8);
        if (id == ItemIds.FlaxFibers) return (MfFlaxHank(), 12);
        if (id == ItemIds.Linen) return (MfLinenRoll(HealingParts.Tile(HealingParts.Linen), HealingParts.Tile(HealingParts.LinenHem)), 10);
        if (id == ItemIds.MordantLinen) return (MfLinenRoll(TanneryParts.Tile(TanneryParts.MordantCloth), TanneryParts.Tile(TanneryParts.MordantHem)), 10);
        if (id == ItemIds.Sail) return (MfSail(large: false), 11);
        if (id == ItemIds.LargeSail) return (MfSail(large: true), 12);
        if (id == ItemIds.BambooStakes) return (MfBamboo(), 12);
        if (id == ItemIds.Bone) return (MfBone(), 11);
        if (id == ItemIds.Beeswax) return (MfWaxCake(), 9);
        return StuffForm(id);
    }

    /// <summary>
    /// Dreht alle Quader der Liste als Ganzes um die Z-Achse durch (<paramref name="px"/>, <paramref name="py"/>); auch Quader, die schon um Z gedreht sind (sie
    /// behalten ihre Drehung, die beiden Drehungen werden zu einer um einen neuen Punkt).
    /// </summary>
    private static void MfTurnZ(List<ModelBox> list, float degrees, float px, float py)
    {
        float g = degrees * MathF.PI / 180, cg = MathF.Cos(g), sg = MathF.Sin(g);
        for (int i = 0; i < list.Count; i++)
        {
            var b = list[i];
            if (b.RotX != 0 || b.RotY != 0) throw new InvalidOperationException($"MfTurnZ: Quader {i} ist um X oder Y gedreht");
            float theta = g + b.RotZ * MathF.PI / 180, ct = MathF.Cos(theta), st = MathF.Sin(theta);
            // eine Drehung um (Ox, Oy) und dann eine um (px, py) ist eine Drehung um den Winkel theta um einen dritten Punkt c
            float tx = px - (cg * px - sg * py) + ((cg * b.Ox - sg * b.Oy) - (ct * b.Ox - st * b.Oy));
            float ty = py - (sg * px + cg * py) + ((sg * b.Ox + cg * b.Oy) - (st * b.Ox + ct * b.Oy));
            float d = 2 - 2 * ct;
            if (d < 1e-6f) { list[i] = b with { X0 = b.X0 + tx, X1 = b.X1 + tx, Y0 = b.Y0 + ty, Y1 = b.Y1 + ty, Ox = b.Ox + tx, Oy = b.Oy + ty, RotZ = 0 }; continue; }
            float cx = ((1 - ct) * tx - st * ty) / d, cy = (st * tx + (1 - ct) * ty) / d;
            list[i] = b with { RotZ = theta * 180 / MathF.PI, Ox = cx, Oy = cy };
        }
    }

    // ---------------- Fell und Leder ----------------

    /// <summary>
    /// Rohfell: der Balg eines Tiers, flach ausgebreitet und von vorn gesehen, mit Rumpf, Kopf, vier abstehenden Läufen und dem Schwanz; vorn das braune Fell, hinten
    /// die blassrosa Fleischseite. Jedes Stück ist ein dünner Doppelquader (Fell vorn, Fleisch hinten) und die Läufe stehen schief, wie ausgeschnitten.
    /// </summary>
    private static List<ModelBox> MfHide(int fur, int flesh)
    {
        var list = new List<ModelBox>();
        void Part(float x0, float y0, float x1, float y1, float rot, float ox, float oy)
        {
            list.Add(MfR(x0, y0, 0, x1, y1, 1.0f, fur, 0, 0, rot, ox, oy, 0.5f, fur, fur));
            list.Add(MfR(x0, y0, -0.9f, x1, y1, 0, flesh, 0, 0, rot, ox, oy, 0.5f, flesh, flesh));
        }
        Part(3.0f, 2.4f, 9.0f, 9.8f, 0, 0, 0);
        Part(4.2f, 9.6f, 7.8f, 12.8f, 3, 6, 9.6f);
        Part(0.4f, 6.2f, 3.4f, 9.8f, 16, 3.4f, 9.6f);
        Part(8.6f, 6.2f, 11.6f, 9.8f, -16, 8.6f, 9.6f);
        Part(0.8f, 0.2f, 3.8f, 3.6f, -14, 3.6f, 3.4f);
        Part(8.2f, 0.2f, 11.2f, 3.6f, 14, 8.4f, 3.4f);
        Part(5.4f, -1.8f, 6.6f, 2.6f, 0, 0, 0);
        return list;
    }

    /// <summary>Leder: eine flache, unregelmäßig zugeschnittene Haut, an zwei Stellen eine Ecke umgeschlagen.</summary>
    private static List<ModelBox> MfLeather()
    {
        int t = MfTile(MaterialFormParts.Leather);
        var list = new List<ModelBox>();
        // Streifen übereinander, jeder anders weit: so wird der Rand krumm
        foreach (var (y0, y1, x0, x1) in new[] { (-4.6f, -3.4f, -3.0f, 2.0f), (-3.4f, -1.8f, -4.8f, 4.0f), (-1.8f, 0.6f, -4.2f, 5.4f), (0.6f, 2.4f, -5.4f, 4.4f), (2.4f, 3.8f, -3.8f, 4.8f) })
            list.Add(MfB(x0, y0, 0, x1, y1, 0.9f, t));
        list.Add(MfB(-4.4f, 3.8f, 0, -1.6f, 5.0f, 0.9f, t));
        list.Add(MfB(1.4f, 3.8f, 0, 3.4f, 4.8f, 0.9f, t));
        list.Add(MfR(1.6f, 1.4f, 0.9f, 4.8f, 3.8f, 1.5f, t, 16, 0, 0, 3.2f, 3.8f, 0.9f));
        list.Add(MfR(-4.2f, -3.4f, 0.9f, -1.2f, -1.2f, 1.5f, t, -18, 0, 0, -2.7f, -3.4f, 0.9f));
        return list;
    }

    // ---------------- Federn, Äste, Holz ----------------

    /// <summary>Feder: ein heller Kiel und die Fahne aus sieben übereinander gestuften, hauchdünnen Lagen, links etwas breiter als rechts; schräg nach rechts oben.</summary>
    private static List<ModelBox> MfFeather()
    {
        int vane = MfTile(MaterialFormParts.FeatherVane), shaft = MfTile(MaterialFormParts.FeatherShaft);
        var list = new List<ModelBox> { MfB(-0.35f, -6, -0.35f, 0.35f, 7.4f, 0.35f, shaft, shaft) };
        foreach (var (y0, y1, l, r) in new[]
        {
            (-5.0f, -3.2f, -0.9f, 0.7f), (-3.2f, -1.2f, -1.7f, 1.3f), (-1.2f, 0.8f, -2.1f, 1.6f), (0.8f, 2.8f, -2.2f, 1.7f),
            (2.8f, 4.6f, -1.9f, 1.4f), (4.6f, 6.0f, -1.3f, 0.9f), (6.0f, 7.2f, -0.7f, 0.5f),
        })
            list.Add(MfB(l, y0, -0.2f, r, y1, 0.2f, vane));
        MfTurnZ(list, -34, 0, 0);
        return list;
    }

    /// <summary>Stock: ein knorriger Ast mit Rinde, in der Mitte leicht geknickt, mit einem abgebrochenen Seitenzweig und einer Astnarbe; die Enden zeigen das Holz.</summary>
    private static List<ModelBox> MfStick()
    {
        int bark = MfTile(MaterialFormParts.Bark), end = BlockRegistry.TileWoodEnd;
        var list = new List<ModelBox>
        {
            MfR(-6, -0.75f, -0.75f, 0, 0.75f, 0.75f, bark, 0, 0, -3, 0, 0, 0, end),
            MfR(0, -0.7f, -0.7f, 6, 0.7f, 0.7f, bark, 0, 0, 5, 0, 0, 0, end),
            MfR(-2.6f, 0.5f, -0.45f, 0.6f, 1.4f, 0.45f, bark, 0, 0, 40, -2.6f, 0.5f, 0, end),
            MfB(2.0f, 0.55f, -0.5f, 2.9f, 1.45f, 0.5f, bark),
        };
        MfTurnZ(list, 32, 0, 0);
        return list;
    }

    /// <summary>
    /// Feuerholz: ein einzelnes gespaltenes Scheit, ein Viertel des Stamms, liegend: oben die frische Spaltfläche, vorn die gewölbte Rinde, an den Enden
    /// ein Viertel der Jahresringe. Die Wölbung besteht aus sechs Stufen, jede aus Spaltholz und außen einer Schale Rinde. Gut doppelt so lang wie dick,
    /// so liegt es im Fach quer (<see cref="BodyIcons.ViewOf"/>).
    /// </summary>
    private static List<ModelBox> MfFirewood()
    {
        int bark = BlockRegistry.TileLogSide, split = BlockRegistry.TileSplit0, rings = BlockRegistry.TileLogTop;
        var list = new List<ModelBox>();
        // je Stufe von oben: bis wohin nach vorn Spaltholz und Rinde reichen, und wo die etwas ausgerissenen Enden liegen
        (float Wood, float Bark, float Near, float Far)[] steps =
        [
            (5.0f, 6.0f, 0, 14), (4.8f, 5.8f, 0.1f, 14.15f), (4.3f, 5.4f, 0, 13.85f), (3.5f, 4.8f, 0.12f, 14), (2.2f, 4.0f, 0, 13.9f), (0, 2.6f, 0.15f, 13.75f),
        ];
        for (int i = 0; i < steps.Length; i++)
        {
            var (wood, outer, x0, x1) = steps[i];
            float top = steps.Length - i;
            if (wood > 0) list.Add(new ModelBox(x0, top - 1, 0, x1, top, wood, split, rings, Grain: ModelBox.TurnedX));
            list.Add(new ModelBox(x0, top - 1, wood, x1, top, outer, bark, rings, Grain: ModelBox.TurnedX));
        }
        // schon hier auf die Endgröße: die Mitte der Jahresringe gehört an die Spaltecke (oben hinten), der Rand ihrer Kachel außen an die Wölbung
        var fitted = MfFit(list, MfFirewoodLong);
        var core = fitted[0];
        float zoom = 8 / (steps.Length * (core.Y1 - core.Y0));
        float du = 0.5f - (1 - core.Y1 / 16) * zoom, dv = 0.5f - core.Z0 / 16 * zoom; // die gedrehte Maserung tauscht auch an den Enden die Achsen
        return fitted.Select(b => b with { Zoom = zoom, Du = du, Dv = dv }).ToList();
    }

    /// <summary>Längste Kante des Scheits in Pixeln.</summary>
    private const float MfFirewoodLong = 12.5f;

    // ---------------- Gras, Fasern, Garn, Leinen ----------------

    /// <summary>Trockengras: ein dichtes Heubündel, in der Mitte mit Zwirn gebunden, unten und oben aufgefächert.</summary>
    private static List<ModelBox> MfDryGrass()
    {
        int straw = MfTile(MaterialFormParts.Straw), cord = BlockRegistry.TileToolCord;
        var list = new List<ModelBox>();
        const float waist = 4;
        for (int i = 0; i < 17; i++)
        {
            float turn = -19 + i * 38f / 16 + (i % 3 - 1) * 1.6f, lean = (i * 7 % 5 - 2) * 6;
            float x = (i % 5 - 2) * 0.3f, z = (i % 4 - 1.5f) * 0.5f, up = 5.4f + i * 5 % 7 * 0.35f, down = 3.4f + i * 3 % 5 * 0.3f;
            list.Add(MfR(x - 0.34f, waist - down, z - 0.26f, x + 0.34f, waist + up, z + 0.26f, straw, lean, 0, turn, x, waist, z));
            if (i % 3 == 1) list.Add(MfR(x - 0.55f, waist + up - 0.3f, z - 0.4f, x + 0.55f, waist + up + 1.3f, z + 0.4f, straw, lean, 0, turn, x, waist, z)); // die Ähre
        }
        list.Add(MfB(-1.6f, waist - 0.8f, -1.5f, 1.6f, waist + 0.6f, 1.5f, cord));
        list.Add(MfR(0.9f, waist - 2.6f, 1.5f, 1.5f, waist - 0.6f, 1.95f, cord, 0, 0, 24, 1.2f, waist - 0.6f, 1.7f));
        return list;
    }

    /// <summary>Pflanzenfaser: sechs lange, lose Fäden, jeder in der Mitte geknickt, wie ein ungekämmtes Büschel, unten mit einer Fadenwicklung zusammengehalten.</summary>
    private static List<ModelBox> MfPlantFiber()
    {
        int fiber = MfTile(MaterialFormParts.FiberGreen);
        var list = new List<ModelBox>();
        float[] turn = [-30, -18, -7, 6, 18, 30], bend = [12, -10, 15, -14, 10, -12], baseX = [-1.2f, -0.7f, -0.2f, 0.3f, 0.8f, 1.3f];
        const float l1 = 4.4f, l2 = 3.6f;
        for (int i = 0; i < 6; i++)
        {
            float a = turn[i] * MathF.PI / 180, tx = baseX[i] - l1 * MathF.Sin(a), ty = l1 * MathF.Cos(a);
            list.Add(MfR(baseX[i] - 0.4f, 0, -0.25f, baseX[i] + 0.4f, l1, 0.25f, fiber, i % 2 * 6 - 3, 0, turn[i], baseX[i], 0, 0));
            list.Add(MfR(tx - 0.4f, ty, -0.25f, tx + 0.4f, ty + l2, 0.25f, fiber, i % 2 * 6 - 3, 0, turn[i] + bend[i], tx, ty, 0));
        }
        list.Add(MfB(-1.7f, 0.9f, -0.8f, 1.9f, 1.8f, 0.8f, MfTile(MaterialFormParts.Straw)));
        return list;
    }

    /// <summary>Flachszwirn: auf ein Stöckchen gewickelt, in der Mitte am dicksten, ein loses Ende hängt herunter.</summary>
    private static List<ModelBox> MfCordage()
    {
        int cord = BlockRegistry.TileToolCord, wood = BlockRegistry.TileToolWood;
        var list = new List<ModelBox> { MfB(-0.65f, -6.6f, -0.65f, 0.65f, 6.6f, 0.65f, wood) };
        float[] half = [1.5f, 2.2f, 2.6f, 2.7f, 2.6f, 2.2f, 1.5f];
        for (int i = 0; i < half.Length; i++)
        {
            float h = half[i], slim = h * 0.62f, core = h * 0.7f, y = -3.9f + i * 1.12f;
            // je Windung ein Achteck aus zwei gekreuzten Quadern, dazwischen eine Kerbe: so liest man den Faden
            list.Add(MfB(-h, y, -slim, h, y + 0.82f, slim, cord));
            list.Add(MfB(-slim, y + 0.05f, -h, slim, y + 0.77f, h, cord));
            list.Add(MfB(-core, y + 0.82f, -core, core, y + 1.12f, core, cord));
        }
        MfTurnZ(list, -38, 0, 0);
        list.Add(MfB(1.7f, -5.4f, -0.3f, 2.3f, -1.4f, 0.3f, cord));
        list.Add(MfB(2.3f, -5.4f, -0.3f, 4.4f, -4.8f, 0.3f, cord));
        return list;
    }

    /// <summary>
    /// Flachsfasern: ein dickes Bündel langer, blassgoldener Strähnen, das quer liegt (die Fasern laufen von links nach rechts, nicht wie bei Gras und Pflanzenfaser
    /// senkrecht). In der Mitte zwei Wicklungen aus Zwirn, davor ein loses Ende; die Enden fächern nach oben, unten und in die Tiefe auf und sind ungleich lang.
    /// Jede Strähne wird senkrecht gebaut (so laufen die Streifen der Kachel der Länge nach) und um 90 Grad plus ihren Fächerwinkel gelegt.
    /// </summary>
    private static List<ModelBox> MfFlaxHank()
    {
        int fiber = MfTile(MaterialFormParts.FlaxFibre), cord = BlockRegistry.TileToolCord;
        var list = new List<ModelBox>();
        // Mitte (X, Y, Z), Länge, Fächerwinkel um Z, Kippung um X
        (float X, float Y, float Z, float L, float Fan, float Tilt)[] strands =
        [
            (0.0f, 0.0f, 0.0f, 12.0f, 0, 0), (0.8f, 1.0f, 0.3f, 11.0f, 7, 5), (-0.9f, -1.0f, 0.2f, 10.4f, -8, -4), (0.4f, 0.2f, -1.0f, 11.6f, -4, 7),
            (-0.5f, -0.3f, 1.0f, 11.0f, 9, -6), (1.0f, -0.8f, -0.6f, 9.8f, -10, 3), (-1.1f, 0.8f, -0.6f, 11.8f, 5, -8), (0.2f, 1.1f, -0.8f, 9.6f, 11, 2),
            (-0.3f, -1.1f, 0.9f, 9.2f, -11, -2), (0.6f, -0.2f, 1.1f, 10.6f, 3, -3),
        ];
        foreach (var (x, y, z, len, fan, tilt) in strands)
            list.Add(MfR(x - 0.4f, y - len / 2, z - 0.4f, x + 0.4f, y + len / 2, z + 0.4f, fiber, tilt, 0, 90 + fan, x, y, z));
        // zwei Wicklungen um die Mitte, dazwischen schauen die Fasern hervor
        list.Add(MfB(-1.3f, -1.95f, -1.9f, -0.5f, 1.95f, 1.9f, cord));
        list.Add(MfB(0.5f, -1.95f, -1.9f, 1.3f, 1.95f, 1.9f, cord));
        list.Add(MfB(-0.6f, -0.9f, 1.9f, 0.6f, 0.3f, 2.4f, cord)); // der Knoten vorn
        list.Add(MfR(0.1f, -3.4f, 2.0f, 0.7f, -0.8f, 2.6f, cord, 0, 0, -12, 0.4f, -0.8f, 2.3f)); // lose Enden des Zwirns
        list.Add(MfR(-0.7f, -2.9f, 2.0f, -0.1f, -0.8f, 2.6f, cord, 0, 0, 20, -0.4f, -0.8f, 2.3f));
        return list;
    }

    /// <summary>Leinen, auch gefärbtes (Models.Dyes.cs): ein Ballen Tuch, fest aufgerollt (Achteck), vorn hängt das lose Ende mit Saum herunter.</summary>
    private static List<ModelBox> MfLinenRoll(int linen, int hem)
    {
        var list = new List<ModelBox>();
        MfRoll(list, 0, 9.4f, 0, 0, 2.7f, linen, linen);
        list.Add(MfB(1.6f, -6.4f, 2.6f, 7.8f, 0.4f, 3.2f, linen));
        list.Add(MfB(1.6f, -6.4f, 2.6f, 7.8f, -5.7f, 3.3f, hem));
        return list;
    }

    // ---------------- Segel ----------------

    /// <summary>
    /// Segel für den Windrotor: Holzrahmen mit zwei Pfosten, Ober- und Unterlatte, darin das Tuch in drei Bahnen, die mittlere nach vorn gewölbt; eine Reffleine
    /// quer. Das große Segel (Eisen) hat einen Rahmen aus Eisen, derberes Tuch, zwei Bänder und einen mittleren Steg.
    /// </summary>
    private static List<ModelBox> MfSail(bool large)
    {
        int frame = large ? ToolMaterials.SurfaceTile(MfMetal.Iron) : BlockRegistry.TileToolWood, end = large ? frame : BlockRegistry.TileWoodEnd;
        int cloth = MfTile(large ? MaterialFormParts.CanvasHeavy : MaterialFormParts.Canvas), cord = BlockRegistry.TileToolCord;
        float w = large ? 12 : 11, h = large ? 11 : 10, p = large ? 1.3f : 1.0f, t = large ? 1.6f : 1.3f;
        var list = new List<ModelBox>
        {
            MfB(0, 0, 0, p, h, t, frame, end), MfB(w - p, 0, 0, w, h, t, frame, end),
            MfB(p, h - p, 0.15f, w - p, h, t - 0.15f, frame), MfB(p, 0, 0.15f, w - p, p, t - 0.15f, frame),
        };
        float a = p, b = w - p, third = (b - a) / 3;
        list.Add(MfB(a, p, 0.35f, a + third * 1.1f, h - p, 0.85f, cloth));
        list.Add(MfB(a + third * 1.1f, p, 0.7f, a + third * 1.9f, h - p, t - 0.15f, cloth));
        list.Add(MfB(a + third * 1.9f, p, 0.35f, b, h - p, 0.85f, cloth));
        if (large)
        {
            list.Add(MfB(p, h * 0.3f, 0.9f, w - p, h * 0.3f + 0.7f, t + 0.2f, frame));
            list.Add(MfB(p, h * 0.66f, 0.9f, w - p, h * 0.66f + 0.7f, t + 0.2f, frame));
            list.Add(MfB(w / 2 - 0.5f, p, 1.0f, w / 2 + 0.5f, h - p, t + 0.3f, frame));
        }
        else list.Add(MfB(p, h * 0.45f, 0.85f, w - p, h * 0.45f + 0.6f, t, cord));
        return list;
    }

    // ---------------- Bambus, Knochen, Wachs ----------------

    /// <summary>Bambusstangen: fünf hellgrüne Rohre mit Knoten, unten mit Zwirn gebunden, nach oben gefächert; die Enden sind schräg geschnitten (das Innere sieht man).</summary>
    private static List<ModelBox> MfBamboo()
    {
        int cane = MfTile(MaterialFormParts.BambooCane), node = MfTile(MaterialFormParts.BambooNode), cord = BlockRegistry.TileToolCord;
        var list = new List<ModelBox>();
        float[] xs = [-1.6f, -0.8f, 0, 0.8f, 1.6f], zs = [0.5f, -0.5f, 0.3f, -0.3f, 0.5f], turn = [-9, -4.5f, 0, 4.5f, 9], lean = [4, -3, 5, -4, 3];
        for (int i = 0; i < 5; i++)
        {
            float x = xs[i], z = zs[i];
            list.Add(MfR(x - 0.65f, 0, z - 0.65f, x + 0.65f, 11.5f, z + 0.65f, cane, lean[i], 0, turn[i], x, 0, z, node, node));
            foreach (float y in new[] { 3.6f, 7.4f })
                list.Add(MfR(x - 0.85f, y, z - 0.85f, x + 0.85f, y + 0.5f, z + 0.85f, node, lean[i], 0, turn[i], x, 0, z));
        }
        list.Add(MfB(-2.9f, 1.6f, -1.4f, 2.9f, 2.5f, 1.4f, cord));
        return list;
    }

    /// <summary>Knochen: ein Röhrenknochen mit dickem, zweigeteiltem Gelenk an jedem Ende, schräg nach rechts oben.</summary>
    private static List<ModelBox> MfBone()
    {
        int bone = BlockRegistry.TileToolBone;
        var list = new List<ModelBox>
        {
            MfB(2.4f, -0.8f, -0.8f, 9.6f, 0.8f, 0.8f, bone, bone),
            MfB(0, 0.1f, -0.95f, 2.6f, 2.1f, 0.95f, bone, bone), MfB(0, -2.1f, -0.95f, 2.6f, -0.1f, 0.95f, bone, bone),
            MfB(9.4f, 0.1f, -0.95f, 12, 2.1f, 0.95f, bone, bone), MfB(9.4f, -2.1f, -0.95f, 12, -0.1f, 0.95f, bone, bone),
        };
        MfTurnZ(list, 34, 6, 0);
        return list;
    }

    /// <summary>Bienenwachs: ein unregelmäßiger Brocken mit Wabenmuster obenauf, daneben Krümel.</summary>
    private static List<ModelBox> MfWaxCake()
    {
        int cake = MfTile(MaterialFormParts.WaxCake), top = MfTile(MaterialFormParts.WaxTop);
        var list = new List<ModelBox>();
        // je Stück: Ecke zu Ecke und wie weit es um die eigene Mitte gedreht ist
        foreach (var (x0, y0, z0, x1, y1, z1, yaw) in new[]
        {
            (-3.6f, 0f, -2.8f, 2.6f, 2.8f, 2.6f, 10f), (0.6f, 0f, -1.8f, 4.3f, 2.1f, 2.3f, -18f), (-2.7f, 2.8f, -1.8f, 1.2f, 3.9f, 1.8f, 28f),
            (-1.5f, 3.9f, -0.9f, 0.4f, 4.5f, 0.9f, 5f), (-4.7f, 0f, -0.6f, -3.0f, 1.6f, 1.8f, 22f),
            (4.3f, 0f, 2.3f, 5.6f, 0.9f, 3.5f, 30f), (-2.0f, 0f, 3.5f, -0.8f, 0.8f, 4.6f, -20f), (2.2f, 0f, -4.3f, 3.2f, 0.7f, -3.3f, 45f), (1.0f, 0f, 3.8f, 1.7f, 0.5f, 4.5f, 12f),
        })
            list.Add(MfR(x0, y0, z0, x1, y1, z1, cake, 0, yaw, 0, (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2, cake, top));
        return list;
    }
}
