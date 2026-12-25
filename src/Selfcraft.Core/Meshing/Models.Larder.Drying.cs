using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Trocknen: das Gestell aus Astgabeln, was darüber hängt, und das Getrocknete in der Hand. Gebaut ist es für Stangen längs X; die andere Richtung ist
// dieselbe Form, um eine Vierteldrehung gedreht.
public static partial class Models
{
    /// <summary>Höhe der beiden Stangen (Pixel): die obere liegt in den Gabeln, die untere ist vorn an die Pfosten gebunden.</summary>
    private const float DryTop = 13.9f, DryLow = 7.3f, DryLowZ = 9.2f, DryPoleR = 0.56f, DryPostX = 1.45f;

    private static int DryBark => MfTile(MaterialFormParts.Bark);

    private static IReadOnlyList<ModelBox>? DryBlock(ushort id)
    {
        if (!Larder.IsDryRack(id)) return null;
        var (before, after) = Larder.DryRow(id);
        var l = new List<ModelBox>();
        DryRackFrame(l, before, after);
        return StoveTurn(Larder.DryAxis(id), l);
    }

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>> DryItemForms = [];

    private static IReadOnlyList<ModelBox>? DryItem(ushort id)
    {
        lock (DryItemForms)
        {
            if (DryItemForms.TryGetValue(id, out var form)) return form;
            List<ModelBox>? l = id switch
            {
                BlockIds.DryRack => DryRackForm(),
                ItemIds.DriedMeat => DriedMeatForm(),
                ItemIds.DriedFish => DriedFishForm(),
                _ => null,
            };
            return l is null ? null : DryItemForms[id] = Separate(FdCentre(l));
        }
    }

    // ---------------- Gestell ----------------

    /// <summary>Steht rechts oder links noch eines, laufen die Stangen durch; den gemeinsamen Pfosten zeichnet das vordere der beiden.</summary>
    private static void DryRackFrame(List<ModelBox> l, bool before, bool after)
    {
        int end = DrTile(Prospecting.DrillWoodEnd);
        float from = before ? 0 : 0.1f, to = after ? 16 : 15.9f;
        SmokeRod(l, 0, from, to, DryTop, 8, DryPoleR, DryBark, end);
        SmokeRod(l, 0, from, to, DryLow, DryLowZ, DryPoleR * 0.94f, DryBark, end);
        if (!before) DryPost(l, DryPostX, 1);
        DryPost(l, after ? 16 : 16 - DryPostX, -1);
        // ein Stummel, wo ein Zweig abgeschnitten ist
        DryLimb(l, 8.6f, DryTop + 0.2f, 8, 9.3f, DryTop + 1.15f, 7.7f, 0.25f);
        DryLimb(l, 6.6f, DryLow - 0.2f, DryLowZ, 6.1f, DryLow - 1.05f, DryLowZ + 0.5f, 0.23f);
    }

    /// <summary>Ein Pfosten: ein krummer Ast, der sich oben gabelt; in der Gabel liegt die obere Stange. <paramref name="s"/> spiegelt ihn.</summary>
    private static void DryPost(List<ModelBox> l, float x, int s)
    {
        int cord = DrTile(Prospecting.DrillRope);
        DryLimb(l, x - s * 0.35f, 0, 8.1f, x + s * 0.2f, 5.9f, 7.75f, 0.76f);
        DryLimb(l, x + s * 0.2f, 5.7f, 7.75f, x - s * 0.05f, 12.4f, 8, 0.66f);
        DryLimb(l, x - s * 0.05f, 11.9f, 8.15f, x + s * 0.15f, 15.8f, 5.95f, 0.5f);
        DryLimb(l, x - s * 0.05f, 11.9f, 7.85f, x - s * 0.1f, 15.4f, 10.15f, 0.47f);
        DryLimb(l, x, 3.3f, 7.9f, x - s * 0.6f, 4.5f, 6.8f, 0.26f); // noch ein Stummel
        // oben über Kreuz um Gabel und Stange, unten um Pfosten und Stange; ein Ende steht ab
        l.Add(new(x - 0.4f, DryTop - 1.5f, 7.1f, x + 0.4f, DryTop + 0.72f, 8.9f, cord));
        l.Add(new(x - 0.85f, DryTop - 0.75f, 7.25f, x - 0.2f, DryTop + 0.74f, 8.75f, cord));
        l.Add(new(x - 0.62f, DryTop - 1.75f, 7.05f, x + 0.62f, DryTop - 1.2f, 8.95f, cord));
        float mid = x + s * 0.13f;
        foreach (int turn in (int[])[-38, 38]) l.Add(new(mid - 0.3f, DryLow - 1.15f, 6.98f, mid + 0.3f, DryLow + 1.15f, DryLowZ + 0.72f, cord, RotZ: turn, Ox: mid, Oy: DryLow, Oz: 8));
        l.Add(new(mid - 0.66f, DryLow + 0.62f, 6.98f, mid + 0.86f, DryLow + 1.02f, 8.75f, cord));
        l.Add(new(mid + 0.35f, DryLow - 2.4f, DryLowZ + 0.35f, mid + 0.55f, DryLow - 0.5f, DryLowZ + 0.55f, cord, RotZ: 13, Ox: mid + 0.45f, Oy: DryLow - 0.5f, Oz: DryLowZ));
    }

    /// <summary>Ein Stück Ast von A nach B: zwei Quader über Kreuz, damit er rund wirkt, die Rinde läuft längs.</summary>
    private static void DryLimb(List<ModelBox> l, float ax, float ay, float az, float bx, float by, float bz, float r)
    {
        int end = DrTile(Prospecting.DrillWoodEnd);
        float dx = bx - ax, dy = by - ay, dz = bz - az, length = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        float tilt = MathF.Acos(dy / length) * 180 / MathF.PI, turn = MathF.Atan2(dx, dz) * 180 / MathF.PI;
        foreach (var (hx, hz) in ((float, float)[])[(r, r * 0.6f), (r * 0.6f, r)])
            l.Add(new(ax - hx, ay, az - hz, ax + hx, ay + length, az + hz, DryBark, end, RotX: tilt, RotY: turn, Ox: ax, Oy: ay, Oz: az, Grain: 1, Dv: ax / 19));
    }

    private static List<ModelBox> DryRackForm()
    {
        var full = new List<ModelBox>();
        DryRackFrame(full, false, false);
        var l = new List<ModelBox>();
        Place(l, full, 0, 0, 0, 0.8f);
        return l;
    }

    // ---------------- Über den Stangen ----------------

    /// <summary>Wo die vier Plätze sind (Pixel): zwei an jeder Stange, die oberen zuerst.</summary>
    private static (float X, float Y, float Z) DryPlace(int place) => (place % 2 == 0 ? 5.1f : 10.9f, place < 2 ? DryTop : DryLow, place < 2 ? 8 : DryLowZ);

    /// <summary>Wie stark die untersten Enden im Wind schwingen (<see cref="MeshData.Wind"/>), so weit unter der Stange (Pixel).</summary>
    private const float DrySway = 0.36f, DrySwayDepth = 5.5f;

    /// <summary>
    /// Zeichnet, was an einem Trockengestell hängt, und gibt den Ecken ihren Windanteil: an der Stange fest, zu den Enden hin frei.
    /// <paramref name="wind"/> ist, wie viel Wind an die Stelle kommt (<see cref="DryWind"/>).
    /// </summary>
    public static void EmitDrying(MeshData m, ushort block, IReadOnlyList<ItemStack> items, float sky, float light, float wind)
    {
        for (int bar = 0; bar < 2; bar++)
        {
            var l = new List<ModelBox>();
            DryRackContents(l, block, items, bar);
            if (l.Count == 0) continue;
            Emit(m, l, 0, 0, 0, sky, light);
            float held = (bar == 0 ? DryTop : DryLow) - DryPoleR;
            for (int i = m.Wind.Count; i < m.Positions.Count / 3; i++)
                m.Wind.Add(System.Math.Clamp((held - m.Positions[i * 3 + 1] * 16) / DrySwayDepth, 0, 1) * DrySway * wind);
        }
    }

    /// <summary>
    /// Wie viel Wind an ein Gestell kommt: im Freien 1, unter einem Dach weniger, in einem geschlossenen Raum 0. Ob der Raum zu ist, sagt der Server; das
    /// Himmelslicht (0–15) allein reicht nicht, denn es fällt auch durch eine geschlossene Tür.
    /// </summary>
    public static float DryWind(DryView view, int sky) => view.Still ? 0 : System.Math.Clamp((sky - 7) / 7f, 0, 1);

    /// <summary>Alles an den Stangen; mit <paramref name="bar"/> nur an der oberen (0) oder der unteren (1).</summary>
    private static void DryRackContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items, int bar = -1)
    {
        var l = new List<ModelBox>();
        for (int i = 0; i < items.Count && i < Larder.Hooks; i++)
        {
            if (items[i].IsEmpty || bar >= 0 && i / 2 != bar) continue;
            var (x, y, z) = DryPlace(i);
            int stage = Larder.HangingStage(items[i]);
            if (Fishes.OfItem(items[i].Id) is not null)
            {
                DrySplitFish(l, x, y, z, stage, 0.66f + 0.17f * (float)FishItems.SizeOf(items[i].Extra & 15), i);
                continue;
            }
            int count = System.Math.Clamp(items[i].Count, 1, Larder.PerDryPlace);
            for (int n = 0; n < count; n++)
            {
                float at = count == 1 ? x : x + (n == 0 ? -1.42f : 1.42f);
                int seed = i * 2 + n;
                if (!Farming.IsPerishable(items[i].Id)) DryStave(l, items[i], at, y, z, stage, seed); // Stäbe, Kompositarme, Pulverkuchen (Models.Bowyer.cs)
                else if (items[i].Id == ItemIds.RawFillet) DryFillet(l, at, y, z, stage, seed);
                else DryMeat(l, items[i].Id, at, y, z, stage, seed);
            }
        }
        list.AddRange(StoveTurn(Larder.DryAxis(block), l));
    }

    /// <summary>Kachel eines Teils: Spitzen und Ränder (<paramref name="thin"/>) sind früher trocken als die Mitte.</summary>
    private static (int Core, int Edge) DryLook(ushort id, int stage)
    {
        ReadOnlySpan<int> looks = id switch
        {
            ItemIds.RawMeat => [Sm(Larder.SmokeRawMeat), Sm(Larder.SmokeRawMeat), Sm(Larder.SmokeMeat), Sm(Larder.SmokeMeat + 1)],
            ItemIds.RawPoultry => [FoodParts.Tile(FoodParts.RawPoultry), Sm(Larder.SmokeBird), Sm(Larder.SmokeBird + 1)],
            ItemIds.Rot => [BlockRegistry.TileRot, BlockRegistry.TileRot],
            _ => [FishTile(FishFlesh), Sm(Larder.SmokeFillet), Sm(Larder.SmokeFillet + 1)],
        };
        return (SmokeLook(stage, false, looks), id == ItemIds.RawMeat && stage == Larder.SmokeStages - 1 ? Sm(Larder.SmokeMeat + 2) : SmokeLook(stage, true, looks));
    }

    /// <summary>
    /// Ein Streifen über der Stange: vorn und hinten hängt er herunter, unten wird er schmaler. Je trockener, desto dünner und krummer.
    /// </summary>
    private static void DryStrip(List<ModelBox> l, float x, float y, float z, float width, float thick, float front, float back, float curl, int core, int edge, int seed)
    {
        float w = width / 2, r = DryPoleR, top = y + r, dv = seed * 0.17f;
        l.Add(new(x - w, top - 0.12f, z - r - 0.08f, x + w, top - 0.12f + thick, z + r + 0.08f, core, Grain: 2, Dv: dv));
        foreach (var (s, length) in ((int, float)[])[(1, front), (-1, back)])
        {
            float near = z + s * (r - 0.06f), far = near + s * thick, z0 = MathF.Min(near, far), z1 = MathF.Max(near, far), bend = length * (0.52f + seed % 3 * 0.09f), taper = w * 0.8f;
            float twist = (seed * 5 % 7 - 3) * 1.5f;
            l.Add(new(x - w, y - bend, z0, x + w, top - 0.06f, z1, core, RotX: s * -2.5f, RotY: twist, Ox: x, Oy: top, Oz: z, Grain: 1, Dv: dv));
            float foot = z + s * (r - 0.06f) + s * bend * 0.045f;
            float f0 = MathF.Min(foot, foot + s * thick * 0.86f), f1 = MathF.Max(foot, foot + s * thick * 0.86f);
            l.Add(new(x - taper, y - length, f0, x + taper, y - bend + 0.15f, f1, edge, RotX: s * -curl, RotY: twist * (1 + curl * 0.12f), RotZ: (seed * 3 % 5 - 2) * 1.6f, Ox: x, Oy: y - bend, Oz: foot, Grain: 1, Dv: dv + 0.3f));
        }
    }

    /// <summary>Fleisch und Geflügel: in zwei Streifen geschnitten, jeder anders lang.</summary>
    private static void DryMeat(List<ModelBox> l, ushort id, float x, float y, float z, int stage, int seed)
    {
        var (core, edge) = DryLook(id, stage);
        float dry = stage / (Larder.SmokeStages - 1f), width = 1.22f - 0.34f * dry, thick = 0.5f - 0.2f * dry;
        for (int i = 0; i < 2; i++)
        {
            int n = seed * 2 + i;
            float front = (3.7f + n * 7 % 5 * 0.46f) * (1 - 0.1f * dry), back = (2.9f + n * 3 % 4 * 0.5f) * (1 - 0.1f * dry);
            DryStrip(l, x + (i == 0 ? -0.7f : 0.7f), y, z, width + (n * 5 % 4 - 1.5f) * 0.11f, thick, front, back, 3 + dry * (9 + n * 5 % 4 * 3), i == 0 ? core : edge == core ? core : n % 2 == 0 ? core : edge, edge, n);
        }
    }

    /// <summary>Ein Filet: ein breiter Streifen, die Haut liegt innen.</summary>
    private static void DryFillet(List<ModelBox> l, float x, float y, float z, int stage, int seed)
    {
        var (core, edge) = DryLook(ItemIds.RawFillet, stage);
        ReadOnlySpan<int> skins = [FishTile(FishSkin), Sm(Larder.SmokeFishSkin), Sm(Larder.SmokeFishSkin + 1)];
        float dry = stage / (Larder.SmokeStages - 1f), thick = 0.6f - 0.22f * dry, width = 2.35f - 0.4f * dry;
        DryStrip(l, x, y + 0.02f, z, width - 0.12f, 0.16f, 4.75f - 0.4f * dry, 3.35f, 2 + dry * 8, SmokeLook(stage, false, skins), SmokeLook(stage, true, skins), seed);
        DryStrip(l, x, y + 0.14f, z + 0.02f, width, thick, 4.6f - 0.4f * dry, 3.2f, 2.4f + dry * 9, core, edge, seed);
    }

    /// <summary>
    /// Ein ganzer Fisch, am Schwanz aufgehängt, der Kopf ist ab: am Bauch aufgeschnitten und auseinandergeklappt, vorn das Fleisch, hinten die Haut. Ein
    /// Stöckchen hält die Hälften offen.
    /// </summary>
    private static void DrySplitFish(List<ModelBox> l, float x, float y, float z, int stage, float size, int seed)
    {
        var (core, edge) = DryLook(ItemIds.RawFillet, stage);
        ReadOnlySpan<int> skins = [FishTile(FishSkin), Sm(Larder.SmokeFishSkin), Sm(Larder.SmokeFishSkin + 1)];
        int skin = SmokeLook(stage, false, skins), fin = SmokeLook(stage, true, skins), cord = DrTile(Prospecting.DrillRope);
        float dry = stage / (Larder.SmokeStages - 1f), thick = 0.5f - 0.18f * dry, face = z + DryPoleR + 0.14f, open = 12 + 11 * dry, neck = y - 0.55f;
        // die Schwanzflosse steht vor der Stange hoch, darunter hält die Schnur den Stiel an der Stange
        foreach (int s in (int[])[-1, 1])
        {
            float a0 = x - s * 0.1f, b0 = x + s * 0.72f;
            l.Add(new(MathF.Min(a0, b0), neck - 0.2f, face - 0.1f, MathF.Max(a0, b0), neck + 1.75f + 0.5f * size, face + 0.14f, fin, RotZ: s * -21, Ox: x, Oy: neck - 0.4f, Oz: face, Grain: 1));
        }
        l.Add(new(x - 0.42f, neck - 1.2f, face - 0.16f, x + 0.42f, neck + 0.5f, face + 0.36f, skin, Grain: 1));
        l.Add(new(x - 0.56f, neck - 0.42f, z - DryPoleR - 0.14f, x + 0.56f, neck - 0.08f, face + 0.48f, cord));
        l.Add(new(x - 0.56f, neck - 0.42f, z - DryPoleR - 0.16f, x + 0.56f, y + DryPoleR + 0.14f, z - DryPoleR + 0.02f, cord));
        l.Add(new(x - 0.5f, y + DryPoleR - 0.04f, z - DryPoleR - 0.1f, x + 0.5f, y + DryPoleR + 0.18f, z + DryPoleR, cord));
        // Umriss einer Hälfte von oben nach unten: Höhe und Breite in Pixeln, die Enden sind zuerst trocken
        ReadOnlySpan<(float Y0, float Y1, float Width)> outline = [(-1.9f, -0.8f, 0.6f), (-2.9f, -1.9f, 0.92f), (-3.9f, -2.9f, 1.2f), (-5.3f, -3.9f, 1.42f), (-6, -5.3f, 1.24f), (-6.45f, -6, 0.8f)];
        foreach (int s in (int[])[-1, 1])
            for (int i = 0; i < outline.Length; i++)
            {
                var (y0, y1, width) = outline[i];
                float far = x + s * width * size, x0 = MathF.Min(x, far), x1 = MathF.Max(x, far), lo = neck + y0 * size, hi = neck + y1 * size + 0.05f;
                l.Add(new(x0, lo, face, x1, hi, face + thick, i is 0 or 5 ? edge : core, RotY: s * -open, Ox: x, Oz: face, Grain: 1, Dv: seed * 0.21f));
                l.Add(new(x0 - (s < 0 ? 0.1f : 0), lo - 0.06f, face - 0.16f, x1 + (s > 0 ? 0.1f : 0), hi, face, skin, RotY: s * -open, Ox: x, Oz: face, Grain: 1));
            }
        float groove = face + thick;
        l.Add(new(x - 0.16f, neck - 6.1f * size, face, x + 0.16f, neck - 0.9f, groove + 0.1f, stage < 2 ? Sm(Larder.SmokeFillet) : Sm(Larder.SmokeFishSkin + 1), Grain: 1)); // wo die Gräte saß
        float back = face - 0.16f, dorsal = neck - 4.2f * size;
        l.Add(new(x - 0.34f, neck - 6.3f * size, back - 0.14f, x + 0.34f, neck - 0.9f, back + 0.1f, fin, Grain: 1)); // der Rücken
        l.Add(new(x - 0.1f, dorsal, back - 0.75f, x + 0.1f, dorsal + 1.7f * size, back, fin, RotX: 9, Ox: x, Oy: dorsal, Oz: back, Grain: 1)); // Rückenflosse
        foreach (int s in (int[])[-1, 1])
        {
            // Brustflossen: stehen an den Schultern ab
            float root = x + s * 1.1f * size, tip = root + s * 1.15f * size, low = neck - 5.75f * size;
            l.Add(new(MathF.Min(root, tip), low, face - 0.1f, MathF.Max(root, tip), low + 0.62f * size, face + 0.12f, fin, RotY: s * -open, RotZ: s * 38, Ox: root, Oy: low, Oz: face, Grain: 0));
        }
        float stick = neck - 3.6f * size, half = 1.65f * size;
        l.Add(new(x - half, stick - 0.15f, groove + 0.32f + 0.3f * dry, x + half, stick + 0.15f, groove + 0.62f + 0.3f * dry, DryBark, DrTile(Prospecting.DrillWoodEnd), RotZ: seed % 2 == 0 ? 5 : -6, Ox: x, Oy: stick, Grain: 0));
    }

    // ---------------- In der Hand ----------------

    /// <summary>Trockenfleisch: ein Bündel krummer Streifen, so dunkel wie fertig am Gestell, in der Mitte mit Schnur umwickelt.</summary>
    private static List<ModelBox> DriedMeatForm()
    {
        int dark = Sm(Larder.SmokeMeat + 2), light = Sm(Larder.SmokeMeat + 1), rim = dark, cord = DrTile(Prospecting.DrillRope);
        var l = new List<ModelBox>();
        for (int i = 0; i < 7; i++)
        {
            // zwei Lagen, jeder Streifen in zwei Teilen, die Enden biegen sich hoch
            bool upper = i >= 4;
            float z = upper ? 5.9f + (i - 4) * 2 : 4.7f + i * 2.1f, y = upper ? 1 : 0, w = 0.85f - i % 3 * 0.1f, turn = (i * 5 % 7 - 3) * 2.2f;
            float left = 6 + i * 3 % 4 * 0.6f, right = 6.2f + i * 5 % 4 * 0.55f, bend = 9 + i * 7 % 5 * 3;
            int look = i % 3 == 1 ? light : dark;
            l.Add(new(8 - left * 0.55f, y, z - w, 8 + right * 0.55f, y + 0.85f, z + w, look, rim, RotY: turn, Ox: 8, Oy: y, Oz: z, Grain: 0, Dv: i * 0.19f));
            l.Add(new(8 - left, y, z - w * 0.8f, 8 - left * 0.5f, y + 0.7f, z + w * 0.8f, i % 2 == 0 ? rim : look, rim, RotY: turn, RotZ: -bend, Ox: 8 - left * 0.52f, Oy: y + 0.1f, Oz: z, Grain: 0, Dv: i * 0.19f));
            l.Add(new(8 + right * 0.5f, y, z - w * 0.8f, 8 + right, y + 0.7f, z + w * 0.8f, i % 2 == 0 ? look : rim, rim, RotY: turn, RotZ: bend * 0.8f, Ox: 8 + right * 0.52f, Oy: y + 0.1f, Oz: z, Grain: 0, Dv: i * 0.19f));
        }
        foreach (float x in (float[])[7.25f, 8.05f]) l.Add(new(x, -0.2f, 3.5f, x + 0.6f, 2.15f, 12.3f, cord));
        l.Add(new(7.1f, 2.1f, 7.2f, 8.8f, 2.65f, 8.3f, cord, RotY: 20, Ox: 8, Oy: 2, Oz: 8));
        l.Add(new(8.3f, 2.15f, 8, 8.6f, 2.45f, 11, cord, RotY: -28, Ox: 8.4f, Oy: 2, Oz: 8));
        return l;
    }

    /// <summary>Trockenfisch: aufgeklappt und flach, oben das harte Fleisch in den Farben der letzten Stufe am Gestell, unten die Haut, am Schwanz noch die Schnur.</summary>
    private static List<ModelBox> DriedFishForm()
    {
        int flesh = Sm(Larder.SmokeFillet + 1), skin = Sm(Larder.SmokeFishSkin + 1), cord = DrTile(Prospecting.DrillRope);
        var l = new List<ModelBox>();
        foreach (int s in (int[])[-1, 1])
        {
            void Half(float x0, float x1, float width, int look, float thick)
            {
                float a = 8, b = 8 + s * width, z0 = MathF.Min(a, b), z1 = MathF.Max(a, b);
                l.Add(new(x0, 0.45f, z0, x1, 0.45f + thick, z1, look, RotX: s * -13, Ox: 0, Oy: 0.4f, Oz: 8, Grain: 0));
                l.Add(new(x0 - 0.1f, 0, z0 - (s < 0 ? 0.25f : 0), x1 + 0.1f, 0.45f, z1 + (s > 0 ? 0.25f : 0), skin, RotX: s * -13, Ox: 0, Oy: 0.4f, Oz: 8, Grain: 0));
            }
            Half(1.4f, 3, 2.7f, flesh, 0.6f);
            Half(3, 7.4f, 3.9f, flesh, 0.8f);
            Half(7.4f, 9.8f, 3, flesh, 0.75f);
            Half(9.8f, 11.8f, 1.7f, flesh, 0.6f);
            // die Rippen haben sich ins Fleisch gedrückt
            for (int i = 0; i < 4; i++)
            {
                float x = 3.3f + i * 1.5f, a = 8 + s * 0.5f, b = 8 + s * (3.3f - i * 0.35f);
                l.Add(new(x, 1.1f, MathF.Min(a, b), x + 0.36f, 1.4f, MathF.Max(a, b), skin, RotX: s * -13, RotY: 0, Ox: 0, Oy: 0.4f, Oz: 8));
            }
            float f = 8 + s * 0.1f, g = 8 + s * 1.9f;
            l.Add(new(12.3f, 0.1f, MathF.Min(f, g), 15.4f, 0.5f, MathF.Max(f, g), skin, RotY: s * -17, Ox: 12.3f, Oy: 0, Oz: 8, Grain: 0)); // Schwanzflosse
        }
        l.Add(new(1.6f, 0.6f, 7.72f, 11.6f, 1.12f, 8.28f, skin, Grain: 0));
        l.Add(new(11.6f, 0.05f, 7.3f, 12.8f, 0.95f, 8.7f, skin));
        l.Add(new(11.9f, -0.1f, 7.1f, 12.5f, 1.15f, 8.9f, cord));
        l.Add(new(12.1f, 0.9f, 8.5f, 12.4f, 1.2f, 11.6f, cord, RotY: 24, Ox: 12.2f, Oy: 1, Oz: 8.6f));
        l.Add(new(12.1f, 0.9f, 8.5f, 12.4f, 1.2f, 11.1f, cord, RotY: -8, Ox: 12.2f, Oy: 1, Oz: 8.6f));
        return l;
    }
}
