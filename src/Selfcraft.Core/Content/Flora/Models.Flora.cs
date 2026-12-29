using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Körper des Pakets Flora. Pflanzen und Funde stehen je Stelle anders: gedreht, verschoben und verschieden groß (<see cref="FloraIds.Variants"/>).
/// Gerichtete (Schädel, Rippen, Ranken) sind für Richtung 0 gebaut und werden gedreht.
/// </summary>
public static partial class Models
{
    private static readonly Dictionary<(ushort, int, bool), IReadOnlyList<ModelBox>?> FloraCache = new();

    /// <summary>Körper eines Blocks des Pakets in der Abwandlung <paramref name="variant"/>; <paramref name="end"/>: unter der Ranke hängt keine weitere.</summary>
    public static IReadOnlyList<ModelBox>? Flora(ushort id, int variant, bool end = false)
    {
        lock (Lock)
        {
            if (FloraCache.TryGetValue((id, variant, end), out var cached)) return cached;
            var raw = FloraBuild(id, variant, end);
            return FloraCache[(id, variant, end)] = raw is null ? null : Separate(raw);
        }
    }

    /// <summary>Die Saguarofrucht (Gegenstand beim Obstgarten): eine längliche rote Frucht mit verdorrter Blüte oben.</summary>
    public static IReadOnlyList<ModelBox> SaguaroFruitForm()
    {
        int skin = Fl(FloraArt.SaguaroFruit);
        return
        [
            new ModelBox(5.5f, 0, 5.5f, 10.5f, 8, 10.5f, skin), new ModelBox(5.5f, 0.05f, 5.5f, 10.5f, 7.9f, 10.5f, skin, RotY: 45, Ox: 8, Oy: 0, Oz: 8),
            new ModelBox(6.3f, 8, 6.3f, 9.7f, 10, 9.7f, skin, RotY: 20, Ox: 8, Oy: 8, Oz: 8), new ModelBox(7, 10, 7, 9, 11, 9, Fl(FloraArt.SaguaroCap)),
        ];
    }

    private static int Fl(int tile) => ContentPacks.Of(ContentId.Flora).FirstTile + tile;

    private static float FlRoll(ushort id, int variant, int k, float from, float to) => from + (to - from) * (float)Gen.Hashing.Unit(id * 31 + variant, k, 7, 913);

    private static List<ModelBox>? FloraBuild(ushort id, int variant, bool end)
    {
        var list = new List<ModelBox>();
        float Roll(int k, float from, float to) => FlRoll(id, variant, k, from, to);
        float turn = variant * 47f % 360;
        if (FloraIds.IsShell(id))
        {
            var (form, colour) = FloraIds.ShellOf(id);
            FlShell(list, form, (int)colour);
            FlTurn(list, turn);
            FlShift(list, Roll(1, -2.5f, 2.5f), 0, Roll(2, -2.5f, 2.5f));
            return list;
        }
        if (FloraIds.IsCroton(id))
        {
            FlCroton(list, id, variant, Fl(FloraArt.CrotonLeaf + id - FloraIds.Croton0));
            return list;
        }
        if (FloraIds.FacingBase(id) is var faced and not 0)
        {
            if (faced == FloraIds.WildVine) FlVine(list, variant, end);
            else
            {
                if (faced == FloraIds.CowSkull) FlSkull(list);
                else FlRibs(list, variant);
            }
            FlTurn(list, -90 * (id - faced));
            return list;
        }
        switch (id)
        {
            case FloraIds.TreeFernTrunk: FlTrunk(list, 16); break;
            case FloraIds.TreeFernCrown: FlCrown(list, id, variant, false); break;
            case FloraIds.TreeFernCrownYoung: FlCrown(list, id, variant, true); break;
            case FloraIds.TallFern: FlTallFern(list, id, variant); break;
            case FloraIds.Rafflesia: FlRafflesia(list, variant, 0); break;
            case FloraIds.RafflesiaBrown: FlRafflesia(list, variant, 1); break;
            case FloraIds.SaguaroStem: FlColumn(list, 8, 8, 4.6f, 0, 16, turn, FloraArt.SaguaroSkin, FloraArt.SaguaroCap); break;
            case FloraIds.SaguaroArms: FlArms(list, id, variant); break;
            case FloraIds.SaguaroTop: FlTop(list, id, variant, 0); break;
            case FloraIds.SaguaroBloom: FlTop(list, id, variant, 1); break;
            case FloraIds.SaguaroRipe: FlTop(list, id, variant, 2); break;
            case FloraIds.SilverTorch: FlTorch(list, id, variant); break;
            case FloraIds.Papyrus: FlPapyrus(list, id, variant, 0); break;
            case FloraIds.PapyrusInWater: FlPapyrus(list, id, variant, -16); break;
            case FloraIds.PapyrusCut: FlStubble(list, id, variant, 0); break;
            case FloraIds.PapyrusCutInWater: FlStubble(list, id, variant, -16); break;
            default: return null;
        }
        return list;
    }

    // ---------------- Bausteine ----------------

    /// <summary>Dünnes waagerechtes Blatt von (x0, y, z0) mit der Kantenlänge <paramref name="size"/>, die Kachel genau darauf.</summary>
    private static ModelBox FlPlate(int tile, float x0, float y, float z0, float size, float thick = 0.3f) =>
        new(x0, y, z0, x0 + size, y + thick, z0 + size, Fl(FloraArt.Clear), TopTile: tile, Zoom: 16 / size, Du: -x0 / size, Dv: -z0 / size);

    /// <summary>
    /// Ein Blatt, das am Punkt (x, y, z) ansetzt und um <paramref name="yaw"/> gedreht vom Ansatz weg zeigt, um <paramref name="rise"/> Grad angehoben
    /// (negativ: hängend).
    /// </summary>
    private static ModelBox FlLeaf(int tile, float x, float y, float z, float size, float yaw, float rise) =>
        FlPlate(tile, x - size / 2, y, z, size) with { RotX = -rise, RotY = yaw, Ox = x, Oy = y, Oz = z };

    /// <summary>
    /// Wedel aus zwei Blättern: das innere steigt um <paramref name="rise"/> Grad auf, das äußere setzt an seinem Ende an und neigt sich um
    /// <paramref name="droop"/> Grad nach unten.
    /// </summary>
    private static void FlFrond(List<ModelBox> list, int inner, int outer, float x, float y, float z, float yaw, float rise, float droop, float len)
    {
        list.Add(FlLeaf(inner, x, y, z, len, yaw, rise));
        var (rs, rc) = SinCos(rise);
        var (ds, dc) = SinCos(droop);
        float jy = len * rs, jz = len * rc; // Ende des inneren Blatts, vor dem Drehen um die Senkrechte
        float oy = jy * dc + jz * ds, oz = -jy * ds + jz * dc; // so verschoben, dass dieselbe Drehung das äußere dort ansetzt
        list.Add(FlPlate(outer, x - len / 2, y + oy, z + oz, len) with { RotX = droop, RotY = yaw, Ox = x, Oy = y, Oz = z });
    }

    /// <summary>Stehende Säule aus zwei um 45° verdrehten Quadern: ein Querschnitt mit acht Kanten.</summary>
    private static void FlColumn(List<ModelBox> list, float x, float z, float radius, float y0, float y1, float turn, int skin, int cap)
    {
        float half = radius * 0.8f;
        for (int k = 0; k < 2; k++)
            list.Add(new ModelBox(x - half, y0, z - half, x + half, y1 - k * 0.1f, z + half, Fl(skin), TopTile: Fl(cap), RotY: turn + k * 45, Ox: x, Oy: y0, Oz: z));
    }

    private static void FlShift(List<ModelBox> list, float dx, float dy, float dz)
    {
        for (int i = 0; i < list.Count; i++)
        {
            var b = list[i];
            list[i] = b with { X0 = b.X0 + dx, X1 = b.X1 + dx, Y0 = b.Y0 + dy, Y1 = b.Y1 + dy, Z0 = b.Z0 + dz, Z1 = b.Z1 + dz, Ox = b.Ox + dx, Oy = b.Oy + dy, Oz = b.Oz + dz,
                Du = b.TopTile >= 0 ? b.Du - dx * b.Zoom / 16 : b.Du, Dv = b.TopTile >= 0 ? b.Dv - dz * b.Zoom / 16 : b.Dv };
        }
    }

    /// <summary>
    /// Dreht das ganze Modell um die senkrechte Blockmitte. Jeder Quader hat nur einen Drehpunkt: er wird so verschoben, dass seine eigene Drehung (um X und Y)
    /// zusammen mit der gemeinsamen um die Mitte dasselbe ergibt wie erst die eigene, dann die gemeinsame.
    /// </summary>
    private static void FlTurn(List<ModelBox> list, float yaw)
    {
        if (yaw == 0) return;
        for (int i = 0; i < list.Count; i++)
        {
            var b = list[i];
            float dx = 0, dz = 0;
            if (b.RotX != 0 || b.RotY != 0) (dx, dz) = (b.Ox - 8, b.Oz - 8);
            else b = b with { Ox = 8, Oy = 0, Oz = 8 };
            var (ys, yc) = SinCos(b.RotY);
            float x1 = dx * yc - dz * ys, z1 = dx * ys + dz * yc; // gegen die eigene Drehung um die Senkrechte
            var (xs, xc) = SinCos(b.RotX);
            float mx = x1 - dx, my = z1 * xs, mz = z1 * xc - dz; // Verschiebung des Quaders
            list[i] = b with
            {
                X0 = b.X0 + mx, X1 = b.X1 + mx, Y0 = b.Y0 + my, Y1 = b.Y1 + my, Z0 = b.Z0 + mz, Z1 = b.Z1 + mz,
                Ox = b.Ox - dx, Oz = b.Oz - dz, RotY = b.RotY + yaw,
                Du = b.TopTile >= 0 ? b.Du - mx * b.Zoom / 16 : b.Du, Dv = b.TopTile >= 0 ? b.Dv - mz * b.Zoom / 16 : b.Dv,
            };
        }
    }

    // ---------------- Tropen ----------------

    private static void FlTrunk(List<ModelBox> list, float top)
    {
        FlColumn(list, 8, 8, 3.1f, 0, top, 0, FloraArt.TreeFernBark, FloraArt.TreeFernEnd);
        // Reste alter Wedelstiele
        for (int k = 0; k < 4; k++)
        {
            float y = 2 + k * 3.7f;
            if (y + 1.5f > top) break;
            list.Add(new ModelBox(7.4f, y, 10.4f, 8.6f, y + 1.4f, 12.2f, Fl(FloraArt.TreeFernBark), RotX: -30, RotY: k * 97 + 20, Ox: 8, Oy: y, Oz: 8));
        }
    }

    private static void FlCrown(List<ModelBox> list, ushort id, int variant, bool young)
    {
        float Roll(int k, float from, float to) => FlRoll(id, variant, k, from, to);
        float top = young ? 6 : 8;
        FlTrunk(list, top);
        // Schopf am Ende des Stamms
        FlColumn(list, 8, 8, 4.2f, top - 2.5f, top + 1.5f, 22, FloraArt.TreeFernBark, FloraArt.TreeFernEnd);
        int fronds = young ? 6 : 9;
        float start = Roll(0, 0, 360);
        for (int k = 0; k < fronds; k++)
        {
            float yaw = start + k * 360f / fronds + Roll(10 + k, -14, 14);
            float len = young ? Roll(30 + k, 7, 9) : Roll(30 + k, 11, 14);
            float rise = young ? Roll(50 + k, 38, 58) : Roll(50 + k, 8, 34), droop = young ? Roll(70 + k, 0, 22) : Roll(70 + k, 24, 46);
            var (s, c) = SinCos(yaw);
            FlFrond(list, Fl(FloraArt.FrondInner), Fl(FloraArt.FrondOuter), 8 + s * 1.5f, top + 1, 8 + c * 1.5f, yaw, rise, droop, len);
        }
        // junge, noch eingerollte Wedel in der Mitte: braun beschuppt, die Spitze zur Schnecke gebogen
        for (int k = 0; k < 3; k++)
        {
            float yaw = start + 40 + k * 120, h = Roll(90 + k, 2.5f, 4.5f), y = top + 1;
            list.Add(new ModelBox(7.6f, y, 7.6f, 8.4f, y + h, 8.4f, Fl(FloraArt.TallStem), RotX: 20, RotY: yaw, Ox: 8, Oy: y, Oz: 8));
            var tip = PfTip(8, y, 8, h, 20, yaw);
            var (s, c) = SinCos(yaw);
            void Curl(float ahead, float up, float high, float deep) =>
                list.Add(PC(tip.X + s * ahead, tip.Y + up, tip.Z + c * ahead, 0.5f, high, deep, Fl(FloraArt.TreeFernBark), ry: yaw));
            Curl(0.5f, 0.4f, 0.45f, 0.9f);
            Curl(1.5f, -0.1f, 0.8f, 0.45f);
            Curl(0.9f, -0.75f, 0.35f, 0.55f);
        }
    }

    private static void FlTallFern(List<ModelBox> list, ushort id, int variant)
    {
        float Roll(int k, float from, float to) => FlRoll(id, variant, k, from, to);
        int fronds = 7;
        float start = Roll(0, 0, 360);
        for (int k = 0; k < fronds; k++)
        {
            float yaw = start + k * 360f / fronds + Roll(10 + k, -18, 18), h = Roll(20 + k, 5, 14), tilt = Roll(30 + k, 6, 20);
            list.Add(new ModelBox(7.55f, 0, 7.55f, 8.45f, h, 8.45f, Fl(FloraArt.TallStem), RotX: tilt, RotY: yaw, Ox: 8, Oy: 0, Oz: 8));
            var tip = PfTip(8, 0, 8, h, tilt, yaw);
            FlFrond(list, Fl(FloraArt.TallFrondInner), Fl(FloraArt.TallFrond), tip.X, tip.Y, tip.Z, yaw, Roll(40 + k, 25, 52), Roll(50 + k, 10, 30), Roll(60 + k, 6, 8.5f));
        }
    }

    private static void FlCroton(List<ModelBox> list, ushort id, int variant, int leaf)
    {
        float Roll(int k, float from, float to) => FlRoll(id, variant, k, from, to);
        bool small = variant % 2 == 0; // wie in Vintage Story zwei Größen
        int stems = small ? 2 : 4;
        float start = Roll(0, 0, 360);
        for (int s = 0; s < stems; s++)
        {
            float yaw = start + s * 360f / stems, h = small ? Roll(1 + s, 4, 7) : Roll(1 + s, 7, 12), tilt = s == 0 ? 4 : Roll(5 + s, 12, 26);
            list.Add(new ModelBox(7.6f, 0, 7.6f, 8.4f, h, 8.4f, Fl(FloraArt.CrotonStem), RotX: tilt, RotY: yaw, Ox: 8, Oy: 0, Oz: 8));
            int leaves = small ? 5 : 7;
            for (int k = 0; k < leaves; k++)
            {
                // Blätter in einer Schraube den Stiel hinauf, die obersten stehen steiler
                float up = h * (0.35f + 0.65f * k / (leaves - 1f));
                var at = PfTip(8, 0, 8, up, tilt, yaw);
                list.Add(FlLeaf(leaf, at.X, at.Y, at.Z, Roll(20 + s * 9 + k, small ? 3.8f : 4.8f, small ? 5.2f : 6.8f), start + k * 137.5f + s * 71,
                    Roll(60 + s * 9 + k, -12, 24) + (k == leaves - 1 ? 34 : 0)));
            }
        }
    }

    private static void FlRafflesia(List<ModelBox> list, int variant, int colour)
    {
        float turn = variant * 31f % 72;
        for (int k = 0; k < 5; k++)
        {
            float yaw = turn + k * 72;
            var (s, c) = SinCos(yaw);
            list.Add(FlLeaf(Fl(FloraArt.RafflesiaPetal + colour), 8 + s * 2, 1.1f + (k % 2) * 0.35f, 8 + c * 2, 10.5f, yaw, 7) with { Y1 = 1.9f + (k % 2) * 0.35f });
        }
        // der Kelch: ein Ring aus zehn Stücken um die Scheibe mit Dornen
        for (int k = 0; k < 10; k++)
        {
            float yaw = turn + k * 36;
            list.Add(new ModelBox(6.5f, 0, 11.3f, 9.5f, 4.4f - (k % 2) * 0.2f, 12.6f, Fl(FloraArt.RafflesiaCup + colour), RotY: yaw, Ox: 8, Oy: 0, Oz: 8));
        }
        list.Add(FlPlate(Fl(FloraArt.RafflesiaDisc), 4.2f, 2.2f, 4.2f, 7.6f, 0.4f));
    }

    // ---------------- Wüste ----------------

    /// <summary>Runde Kuppe: Ringe, die wie bei einer Kugel schmaler werden.</summary>
    private static void FlDome(List<ModelBox> list, float x, float z, float radius, float y, float turn, int skin, int cap)
    {
        ReadOnlySpan<(float Up, float Wide)> rings = [(0.35f, 0.96f), (0.62f, 0.82f), (0.83f, 0.62f), (0.97f, 0.36f)];
        float from = y;
        foreach (var (up, wide) in rings)
        {
            FlColumn(list, x, z, radius * wide, from, y + up * radius, turn, skin, cap);
            from = y + up * radius - 0.15f;
        }
    }

    private static void FlArms(List<ModelBox> list, ushort id, int variant)
    {
        float Roll(int k, float from, float to) => FlRoll(id, variant, k, from, to);
        FlColumn(list, 8, 8, 4.6f, 0, 16, 0, FloraArt.SaguaroSkin, FloraArt.SaguaroCap);
        int arms = variant < 2 ? 1 : variant < 6 ? 2 : 3;
        float turn = Roll(0, 0, 360);
        for (int k = 0; k < arms; k++)
        {
            float out_ = Roll(1 + k, 9.6f, 11.6f), y = Roll(5 + k, 3, 9), up = Roll(9 + k, 9, 17), r = Roll(13 + k, 2.8f, 3.3f), a = turn + k * 360f / arms + Roll(17 + k, -24, 24);
            var (s, c) = SinCos(a);
            float half = r * 0.82f;
            list.Add(new ModelBox(10.5f, y - half, 8 - half, 8 + out_, y + half, 8 + half, Fl(FloraArt.SaguaroSkin), RotY: a, Ox: 8, Oy: 8, Oz: 8));
            float x = 8 + out_ * c, z = 8 - out_ * s;
            FlColumn(list, x, z, r, y - half, y + up, a, FloraArt.SaguaroSkin, FloraArt.SaguaroCap);
            FlDome(list, x, z, r, y + up - 0.1f, a, FloraArt.SaguaroSkin, FloraArt.SaguaroCap);
        }
    }

    /// <summary>Spitze des Saguaro: leer, mit weißen Blüten oder mit roten Früchten auf der Kuppe.</summary>
    private static void FlTop(List<ModelBox> list, ushort id, int variant, int crown)
    {
        float Roll(int k, float from, float to) => FlRoll(id, variant, k, from, to);
        const float y = 7;
        FlColumn(list, 8, 8, 4.6f, 0, y, 0, FloraArt.SaguaroSkin, FloraArt.SaguaroCap);
        FlDome(list, 8, 8, 4.6f, y - 0.1f, 0, FloraArt.SaguaroSkin, FloraArt.SaguaroCap);
        if (crown == 0) return;
        float turn = Roll(0, 0, 90);
        for (int k = 0; k < 5; k++)
        {
            var (s, c) = SinCos(turn + k * 72);
            float far = k == 0 ? 0 : 3.4f, x = 8 + c * far, z = 8 + s * far, h = k == 0 ? y + 4.6f : y + 3.4f;
            if (crown == 1)
            {
                // Röhrenblüten: ein kurzer Stiel, darauf zwei versetzte Kränze weißer Blätter
                list.Add(new ModelBox(x - 0.8f, h - 1.8f, z - 0.8f, x + 0.8f, h + 0.9f, z + 0.8f, Fl(FloraArt.SaguaroSkin), RotY: turn, Ox: x, Oy: h, Oz: z));
                list.Add(FlPlate(Fl(FloraArt.SaguaroFlower), x - 3.1f, h + 0.9f + k * 0.06f, z - 3.1f, 6.2f));
                list.Add(FlPlate(Fl(FloraArt.SaguaroFlower), x - 2.1f, h + 1.7f + k * 0.06f, z - 2.1f, 4.2f) with { RotY = 45, Ox = x, Oy = h, Oz = z });
            }
            else
            {
                // zwei verdrehte Quader, oben schmaler: rund statt klotzig
                list.Add(PC(x, h, z, 1.1f, 1.45f, 1.1f, Fl(FloraArt.SaguaroFruit), ry: turn + k * 40));
                list.Add(PC(x, h, z, 1.05f, 1.35f, 1.05f, Fl(FloraArt.SaguaroFruit), ry: turn + k * 40 + 45));
                list.Add(PC(x, h + 1.7f, z, 0.75f, 0.35f, 0.75f, Fl(FloraArt.SaguaroFruit), ry: turn + k * 40 + 20));
                list.Add(PC(x, h + 2.25f, z, 0.45f, 0.3f, 0.45f, Fl(FloraArt.SaguaroCap)));
            }
        }
    }

    private static void FlTorch(List<ModelBox> list, ushort id, int variant)
    {
        float Roll(int k, float from, float to) => FlRoll(id, variant, k, from, to);
        int columns = variant < 3 ? 1 : variant < 6 ? 2 : 3;
        float turn = Roll(0, 0, 360);
        for (int k = 0; k < columns; k++)
        {
            var (s, c) = SinCos(turn + k * 360f / columns);
            float far = columns == 1 ? 0 : 3.6f, x = 8 + c * far, z = 8 + s * far, r = Roll(1 + k, 2.1f, 2.6f);
            float h = k == 0 ? Roll(5 + k, 11, 14.5f) : Roll(5 + k, 5, 9), spin = Roll(9 + k, 0, 45);
            FlColumn(list, x, z, r, 0, h, spin, FloraArt.SilverSkin, FloraArt.SilverCap);
            FlDome(list, x, z, r, h - 0.1f, spin, FloraArt.SilverSkin, FloraArt.SilverCap);
            // der silberne Pelz: gekreuzte Flächen mit Haaren rund um die Säule
            float w = r + 1.1f;
            for (float from = 0.5f; from < h; from += 6)
                list.Add(new ModelBox(x - w, from, z - w, x + w, System.Math.Min(h + 2.8f, from + 8), z + w, Fl(FloraArt.SilverFuzz), RotY: spin + from * 13, Ox: x, Oy: from, Oz: z, Cross: true));
        }
    }

    private static void FlSkull(List<ModelBox> list)
    {
        int bone = Fl(FloraArt.Bone), dark = Fl(FloraArt.BoneDark), horn = Fl(FloraArt.Horn);
        // Hirnschale mit Stirnwulst, Schnauze nach +Z, leicht schmaler zur Spitze
        list.Add(PB(5, 0, 3, 11, 4, 8, bone));
        list.Add(PB(4.4f, 2.6f, 4.5f, 11.6f, 4.8f, 7.5f, bone));
        list.Add(PB(5.6f, 0, 8, 10.4f, 3.4f, 11, bone));
        list.Add(PB(6.2f, 0, 11, 9.8f, 2.6f, 13.6f, bone));
        list.Add(PB(6.6f, 0, 13.6f, 7.4f, 1.6f, 15, bone));
        list.Add(PB(8.6f, 0, 13.6f, 9.4f, 1.6f, 15, bone));
        list.Add(PB(7.2f, 3.4f, 7.6f, 8.8f, 4.2f, 10, bone)); // Nasenbein
        foreach (float x in (ReadOnlySpan<float>)[4.9f, 9.5f]) list.Add(PB(x, 4.6f, 4.9f, x + 1.6f, 4.95f, 6.9f, dark)); // Augen, auch von oben zu sehen
        list.Add(PB(7.2f, 2.4f, 11.6f, 8.8f, 2.75f, 12.8f, dark));
        // Augenhöhlen, Nasenloch und Naht
        foreach (float x in (ReadOnlySpan<float>)[4.9f, 10.1f]) list.Add(PB(x, 1.3f, 7.3f, x + 1, 2.7f, 9.3f, dark));
        list.Add(PB(7.3f, 0.5f, 13.3f, 8.7f, 1.8f, 13.9f, dark));
        list.Add(PB(7.85f, 2.5f, 11.15f, 8.15f, 2.75f, 13.45f, dark));
        // Zähne
        for (int k = 0; k < 4; k++)
        {
            list.Add(PB(5.4f, 0, 8.3f + k * 0.75f, 5.7f, 0.9f, 8.8f + k * 0.75f, bone));
            list.Add(PB(10.3f, 0, 8.3f + k * 0.75f, 10.6f, 0.9f, 8.8f + k * 0.75f, bone));
        }
        // Hörner: hinaus und nach oben gebogen
        foreach (int side in (ReadOnlySpan<int>)[-1, 1])
        {
            float M(float x) => 8 + side * x;
            void Piece(float x0, float x1, float y0, float y1, float z0, float z1, int tile) =>
                list.Add(PB(System.Math.Min(M(x0), M(x1)), y0, z0, System.Math.Max(M(x0), M(x1)), y1, z1, tile));
            Piece(3.4f, 5.4f, 2.8f, 4.6f, 4.6f, 6.6f, bone);
            Piece(5.4f, 7.2f, 3.2f, 4.7f, 4.8f, 6.4f, horn);
            Piece(6.6f, 7.9f, 4.4f, 6.2f, 4.9f, 6.3f, horn);
            Piece(7f, 8f, 6.2f, 7.8f, 5.2f, 6.2f, horn);
            Piece(6.6f, 7.4f, 7.6f, 8.6f, 5.3f, 6, dark);
        }
        // schmaler als 0,8 Block: so liegt er in der Hand auf der Faust, statt unter ihr zu verschwinden
        FlScale(list, 0.78f);
    }

    /// <summary>Verkleinert unverdrehte Quader um die Mitte des Blockbodens.</summary>
    private static void FlScale(List<ModelBox> list, float by)
    {
        float S(float v) => 8 + (v - 8) * by;
        for (int i = 0; i < list.Count; i++)
        {
            var b = list[i];
            list[i] = b with { X0 = S(b.X0), X1 = S(b.X1), Y0 = b.Y0 * by, Y1 = b.Y1 * by, Z0 = S(b.Z0), Z1 = S(b.Z1) };
        }
    }

    private static void FlRibs(List<ModelBox> list, int variant)
    {
        int bone = Fl(FloraArt.Bone);
        // Rückgrat längs der x-Achse, je Rippenpaar ein Wirbel mit Dornfortsatz
        list.Add(PB(1, 0, 7.3f, 15, 1.4f, 8.7f, bone));
        ReadOnlySpan<float> talls = [6, 8, 8.8f, 7.8f, 6.2f];
        for (int k = 0; k < 5; k++)
        {
            float x = 2.4f + k * 2.8f, tall = talls[k];
            list.Add(PB(x - 0.8f, 0, 6.8f, x + 0.8f, 1.8f, 9.2f, bone));
            list.Add(PB(x - 0.35f, 1.8f, 7.5f, x + 0.35f, 3, 8.5f, bone));
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
            {
                bool broken = (k * 2 + (side > 0 ? 1 : 0) + variant * 3) % 7 == 0;
                // Bogen aus vier Stäben: hinaus, hoch, nach innen
                ReadOnlySpan<(float Out, float Up)> bend = [(0.9f, 0.9f), (4, 1.2f), (5.8f, tall * 0.5f), (5.2f, tall * 0.84f), (2.8f, tall)];
                for (int i = 0; i < (broken ? 2 : 4); i++)
                    list.Add(FlRod(bone, x, bend[i].Up, 8 + side * bend[i].Out, bend[i + 1].Up, 8 + side * bend[i + 1].Out, 0.75f));
            }
        }
        list.Add(PR(1, 0, 14, 5.5f, 1, 15, bone, 0, 8 + variant * 7, 0, 3, 0, 14.5f));
    }

    /// <summary>Stab in der y-z-Ebene von (y0, z0) nach (y1, z1), um x gekippt.</summary>
    private static ModelBox FlRod(int tile, float x, float y0, float z0, float y1, float z1, float thick)
    {
        float dy = y1 - y0, dz = z1 - z0, len = MathF.Sqrt(dy * dy + dz * dz);
        return new ModelBox(x - thick / 2, y0 - thick / 2, z0, x + thick / 2, y0 + thick / 2, z0 + len + 0.2f, tile,
            RotX: -MathF.Atan2(dy, dz) * 180 / MathF.PI, Ox: x, Oy: y0, Oz: z0);
    }

    // ---------------- Strand ----------------

    private static void FlShell(List<ModelBox> list, ShellForm form, int colour)
    {
        int fan = Fl(FloraArt.ShellFan + colour), oval = Fl(FloraArt.ShellOval + colour), star = Fl(FloraArt.ShellStar + colour),
            spiral = Fl(FloraArt.ShellSpiral + colour), band = Fl(FloraArt.ShellBand + colour);
        // Gewölbte Schalen aus übereinanderliegenden, kleiner werdenden Blättern
        void Stack(int tile, float cx, float cz, ReadOnlySpan<float> sizes, float step)
        {
            for (int k = 0; k < sizes.Length; k++) list.Add(FlPlate(tile, cx - sizes[k] / 2, 0.15f + k * step, cz - sizes[k] / 2, sizes[k], 0.35f));
        }
        void Block(float cx, float z0, float z1, float wide, float high, int tile, int end) =>
            list.Add(new ModelBox(cx - wide / 2, 0, z0, cx + wide / 2, high, z1, tile, end, TopTile: tile));
        // Runder Querschnitt: ein breiter flacher und ein schmaler hoher Quader ineinander
        void Round(float cx, float z0, float z1, float wide, float high)
        {
            Block(cx, z0, z1, wide, high * 0.68f, band, spiral);
            Block(cx, z0 + 0.12f, z1 - 0.12f, wide * 0.64f, high, band, spiral);
        }
        switch (form)
        {
            case ShellForm.Scallop:
                Stack(fan, 8, 8, [8.6f, 7.2f, 5.4f], 0.45f);
                list.Add(PB(6.6f, 0, 4.2f, 9.4f, 1.1f, 5.2f, band));
                break;
            case ShellForm.Clam:
                Stack(oval, 8, 8, [7.4f, 6.2f, 4.6f, 2.8f], 0.5f);
                break;
            case ShellForm.Starfish:
                Stack(star, 8, 8, [10, 8.4f, 6, 3], 0.4f);
                break;
            case ShellForm.Sundial:
            {
                ReadOnlySpan<(float Size, float Y0, float Y1)> turns = [(6.4f, 0, 1.3f), (4.6f, 1.3f, 2.4f), (2.8f, 2.4f, 3.3f), (1.2f, 3.3f, 4)];
                foreach (var (size, y0, y1) in turns)
                {
                    float h = size / 2 * 0.76f;
                    for (int k = 0; k < 2; k++)
                        list.Add(new ModelBox(8 - h, y0, 8 - h, 8 + h, y1 - k * 0.08f, 8 + h, band, TopTile: spiral, RotY: k * 45, Ox: 8, Oy: 0, Oz: 8,
                            Zoom: 16 / (2 * h), Du: -(8 - h) / (2 * h), Dv: -(8 - h) / (2 * h)));
                }
                break;
            }
            case ShellForm.Turritella:
                Round(8, 3, 5.6f, 3.8f, 3.6f);
                Round(8, 5.6f, 7.9f, 3.1f, 3);
                Round(8, 7.9f, 9.9f, 2.5f, 2.4f);
                Round(8, 9.9f, 11.6f, 1.9f, 1.8f);
                Block(8, 11.6f, 13, 1.1f, 1.1f, band, spiral);
                break;
            case ShellForm.Conch:
                Round(8, 5.5f, 10.5f, 5.6f, 4.6f);
                Round(8, 6.3f, 9.7f, 4, 5.4f);
                Round(8, 3.8f, 5.5f, 3.2f, 3.2f);
                Round(8, 2.4f, 3.8f, 2, 2.1f);
                Block(8, 1.4f, 2.4f, 0.9f, 1.1f, band, spiral);
                Round(7.6f, 10.5f, 12.4f, 2.8f, 2.4f);
                Block(7.4f, 12.4f, 14, 1.4f, 1.2f, band, spiral);
                list.Add(FlPlate(oval, 9.6f, 0.4f, 5.6f, 4.8f, 0.7f)); // die ausgestellte Lippe
                foreach (float z in (ReadOnlySpan<float>)[6.2f, 8, 9.8f]) list.Add(PB(5.8f, 3.8f, z - 0.3f, 6.7f, 4.9f, z + 0.3f, oval)); // Höcker
                break;
            case ShellForm.Volute:
                Round(8, 5.5f, 10, 4.2f, 3.8f);
                Round(8, 10, 12.4f, 3.1f, 2.9f);
                Round(8, 12.4f, 13.8f, 1.7f, 1.7f);
                Round(8, 3.8f, 5.5f, 2.9f, 2.9f);
                Round(8, 2.6f, 3.8f, 1.8f, 1.9f);
                Block(8, 1.9f, 2.6f, 0.8f, 0.9f, band, spiral);
                list.Add(PB(9.9f, 0, 6.5f, 10.5f, 1.4f, 11.5f, oval));
                break;
        }
    }

    // ---------------- Ranken und Papyrus ----------------

    private static void FlVine(List<ModelBox> list, int variant, bool end)
    {
        int tile = Fl(end ? FloraArt.VineTip : FloraArt.VineLeaves), clear = Fl(FloraArt.Clear);
        // zwei Lagen dicht vor der Wand (bei −Z), die hintere seitlich versetzt
        list.Add(new ModelBox(0, 0, 0.35f, 16, 16, 0.4f, tile, clear, TopTile: clear, Du: variant % 2 * 0.5f));
        list.Add(new ModelBox(variant % 4, 0, 1.15f, 12 + variant % 4, 16, 1.2f, tile, clear, TopTile: clear, Du: 0.19f + variant * 0.11f));
    }

    private static void FlPapyrus(List<ModelBox> list, ushort id, int variant, float ground)
    {
        float Roll(int k, float from, float to) => FlRoll(id, variant, k, from, to);
        int stalks = 6;
        float start = Roll(0, 0, 360);
        for (int k = 0; k < stalks; k++)
        {
            float yaw = start + k * 137.5f, far = Roll(1 + k, 1, 5.5f), tilt = Roll(10 + k, 2, 13);
            var (s, c) = SinCos(yaw);
            float x = 8 + s * far, z = 8 + c * far;
            float h = Roll(20 + k, 17, 30) - ground; // im Wasser beginnt der Halm unten am Grund
            list.Add(new ModelBox(x - 0.5f, ground, z - 0.5f, x + 0.5f, ground + h, z + 0.5f, Fl(FloraArt.PapyrusStalk), RotX: tilt, RotY: yaw, Ox: x, Oy: ground, Oz: z));
            var tip = PfTip(x, ground, z, h, tilt, yaw);
            float size = Roll(30 + k, 7, 10);
            // Schopf: drei flache Kränze, die nach außen überhängen
            for (int j = 0; j < 3; j++)
                list.Add(FlPlate(Fl(FloraArt.PapyrusUmbel), tip.X - size / 2, tip.Y + j * 0.25f, tip.Z - size / 2, size, 0.15f) with
                    { RotX = (j - 1) * 24, RotY = yaw + j * 60, Ox = tip.X, Oy = tip.Y, Oz = tip.Z });
            list.Add(new ModelBox(x - 0.8f, ground, z - 0.8f, x + 0.8f, ground + Roll(40 + k, 3, 6), z + 0.8f, Fl(FloraArt.PapyrusSheath), RotY: yaw, Ox: x, Oy: ground, Oz: z));
        }
    }

    private static void FlStubble(List<ModelBox> list, ushort id, int variant, float ground)
    {
        float Roll(int k, float from, float to) => FlRoll(id, variant, k, from, to);
        float start = Roll(0, 0, 360);
        for (int k = 0; k < 6; k++)
        {
            float yaw = start + k * 137.5f, far = Roll(1 + k, 1, 5.5f);
            var (s, c) = SinCos(yaw);
            float x = 8 + s * far, z = 8 + c * far, top = (ground < 0 ? 1 : 0) + Roll(10 + k, 2, 5);
            list.Add(new ModelBox(x - 0.5f, ground, z - 0.5f, x + 0.5f, top, z + 0.5f, Fl(FloraArt.PapyrusStalk), TopTile: Fl(FloraArt.PapyrusSheath)));
            list.Add(new ModelBox(x - 0.8f, ground, z - 0.8f, x + 0.8f, ground + 3, z + 0.8f, Fl(FloraArt.PapyrusSheath), RotY: yaw, Ox: x, Oy: ground, Oz: z));
        }
    }
}
