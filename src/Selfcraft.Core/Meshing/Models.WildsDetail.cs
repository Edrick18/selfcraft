using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Wildnis, Gruppe Kleinformen: Modelle der Blöcke ab BlockIds.DetailFrom
public static partial class Models
{
    /// <summary>So viele Abwandlungen hat dieser Block (mindestens 1); der Mesher wählt nach der Stelle in der Welt.</summary>
    private static int DetailVariants(ushort id) =>
        BlockIds.IsRubble(id) || BlockIds.IsFallenLog(id) || id is BlockIds.BrushPile or BlockIds.FallenBranch or BlockIds.Shells ? 6 : 4;

    /// <summary>Modell eines Blocks der Gruppe, oder null (kein Modellblock).</summary>
    private static IReadOnlyList<ModelBox>? DetailModel(ushort id, int variant)
    {
        var list = new List<ModelBox>();
        if (BlockIds.IsErratic(id)) return null; // volle Würfel
        if (BlockIds.IsRubble(id)) RubbleBody(list, BlockIds.RockIn(id), variant);
        else if (BlockIds.IsFallenLog(id))
        {
            var (_, _, _, _, cut, bark) = WildWood.Look((id - BlockIds.FallenLog0) / 4);
            int kind = (id - BlockIds.FallenLog0) % 4;
            LogBody(list, kind % 2 == 1, LogRadius, bark, cut);
            LogStub(list, kind % 2 == 1, bark, cut, variant);
            if (kind >= 2) LogMoss(list, kind % 2 == 1, variant);
        }
        else if (id is BlockIds.DriftLog or BlockIds.DriftLog + 1)
        {
            int drift = BlockRegistry.TileDetail0 + BlockRegistry.DetailDrift;
            LogBody(list, id != BlockIds.DriftLog, DriftRadius, drift, BlockRegistry.TileDetail0 + BlockRegistry.DetailDriftCut);
            LogStub(list, id != BlockIds.DriftLog, drift, drift, variant);
        }
        else if (BlockIds.IsStump(id))
        {
            var (_, _, _, _, cut, bark) = WildWood.Look((id - BlockIds.Stump0) / 2);
            if ((id - BlockIds.Stump0) % 2 == 0) StumpBody(list, bark, cut, variant);
            else RottenStumpBody(list, bark, variant);
        }
        else if (id is BlockIds.RootPlate or BlockIds.RootPlate + 1) RootPlateBody(list, id != BlockIds.RootPlate, variant);
        else
            switch (id)
            {
                case BlockIds.BrushPile: BrushPileBody(list, variant); break;
                case BlockIds.FallenBranch: BranchBody(list, variant, BlockRegistry.TileLogSide, BlockRegistry.TileWoodEnd, 0.9f); break;
                case BlockIds.Driftwood:
                    BranchBody(list, variant, BlockRegistry.TileDetail0 + BlockRegistry.DetailDrift, BlockRegistry.TileDetail0 + BlockRegistry.DetailDriftCut, 1.5f);
                    break;
                case BlockIds.Shells: ShellBody(list, variant); break;
                case BlockIds.Pebbles: PebbleBody(list, variant); break;
                case BlockIds.Molehill: MolehillBody(list, variant); break;
                default: return null;
            }
        return list;
    }

    /// <summary>
    /// Form als Gegenstand, oder null (kein Block der Gruppe): dasselbe Modell, so weit verkleinert, dass es in einen Block passt. In der Welt
    /// ragen Wurzeln und Äste mit Absicht über den Block hinaus und in den Boden.
    /// </summary>
    private static IReadOnlyList<ModelBox>? DetailItem(ushort id)
    {
        return id < BlockIds.DetailFrom || id >= BlockIds.DetailFrom + BlockIds.DetailCount || Wild(id, 0) is not { } boxes ? null : Shrunk(boxes);
    }

    /// <summary>Rückt ein Modell in die Mitte und verkleinert es, bis es in einen Block passt.</summary>
    internal static IReadOnlyList<ModelBox> Shrunk(IReadOnlyList<ModelBox> boxes)
    {
        var m = new MeshData();
        Emit(m, boxes, 0, 0, 0, 1, 0);
        Span<float> middle = stackalloc float[3];
        float widest = 1;
        for (int axis = 0; axis < 3; axis++)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int i = axis; i < m.Positions.Count; i += 3) (low, high) = (MathF.Min(low, m.Positions[i]), MathF.Max(high, m.Positions[i]));
            middle[axis] = (low + high) * 8;
            widest = MathF.Max(widest, high - low);
        }
        float f = 1 / widest, x = 8 - middle[0] * f, y = 8 - middle[1] * f, z = 8 - middle[2] * f;
        return boxes.Select(b => b with
        {
            X0 = x + b.X0 * f, Y0 = y + b.Y0 * f, Z0 = z + b.Z0 * f, X1 = x + b.X1 * f, Y1 = y + b.Y1 * f, Z1 = z + b.Z1 * f,
            Ox = x + b.Ox * f, Oy = y + b.Oy * f, Oz = z + b.Oz * f,
        }).ToList();
    }

    /// <summary>Wurf 0..1 für ein Teil <paramref name="k"/> eines Modells (immer gleich).</summary>
    private static float DetailRoll(int salt, int variant, int k) => (float)Hashing.Unit(0x6b6c, salt, variant, k);

    private static float DetailRange(int salt, int variant, int k, float from, float to) => from + (to - from) * DetailRoll(salt, variant, k);

    // ---------------- Fels ----------------

    /// <summary>So viele verschiedene Häufchen gibt es je Geröll.</summary>
    public const int RubbleVariants = 6;

    private static readonly Dictionary<(ushort, int), IReadOnlyList<ModelBox>> RubbleCache = new();

    /// <summary>Geröll der neuen Gesteine (<see cref="Rocks.IsRubble"/>), je Stelle ein anderes Häufchen.</summary>
    public static IReadOnlyList<ModelBox> Rubble(ushort id, int variant)
    {
        lock (Lock)
        {
            if (RubbleCache.TryGetValue((id, variant), out var cached)) return cached;
            var list = new List<ModelBox>();
            RubbleBody(list, BlockIds.RockIn(id), variant);
            return RubbleCache[(id, variant)] = list;
        }
    }

    /// <summary>Geröll: ein größerer Stein und fünf bis acht kleine darum, jeder verdreht und halb eingesunken.</summary>
    private static void RubbleBody(List<ModelBox> list, int rock, int variant)
    {
        const int salt = 2;
        int count = 6 + (int)(DetailRoll(salt, variant, 0) * 4);
        float turn = DetailRange(salt, variant, 1, 0, 360);
        for (int k = 0; k < count; k++)
        {
            float size = k == 0 ? DetailRange(salt, variant, 2, 2.6f, 3.4f) : DetailRange(salt, variant, 10 + k, 0.9f, 2.1f);
            float far = k == 0 ? 1.5f : DetailRange(salt, variant, 30 + k, 3.6f, 6.6f), a = (turn + 360f * k / count + DetailRange(salt, variant, 50 + k, -20, 20)) * MathF.PI / 180;
            float x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, y = size * 0.45f;
            int tile = BlockRegistry.WeatheredTile(rock, k % BlockRegistry.MossVariants);
            list.Add(new ModelBox(x - size, y - size * 0.75f, z - size * 0.8f, x + size, y + size * 0.75f, z + size * 0.8f, tile,
                RotX: DetailRange(salt, variant, 70 + k, -22, 22), RotY: DetailRange(salt, variant, 90 + k, 0, 180), RotZ: DetailRange(salt, variant, 110 + k, -22, 22),
                Ox: x, Oy: y, Oz: z));
        }
    }

    /// <summary>Kiesel am Strand: viele flache, helle und dunkle Steinchen im Sand.</summary>
    private static void PebbleBody(List<ModelBox> list, int variant)
    {
        const int salt = 3;
        int[] rocks = [0, 1, 5, 3, 2]; // Stein, Granit, Kalkstein, Schiefer, Sandstein
        for (int k = 0; k < 13; k++)
        {
            float size = DetailRange(salt, variant, k, 0.6f, 1.6f);
            float x = DetailRange(salt, variant, 20 + k, 1.6f, 14.4f), z = DetailRange(salt, variant, 40 + k, 1.6f, 14.4f), y = 0.15f;
            list.Add(new ModelBox(x - size, y - size * 0.5f, z - size * 0.7f, x + size, y + size * 0.55f, z + size * 0.7f,
                BlockRegistry.TileWeathered0 + rocks[(int)(DetailRoll(salt, variant, 60 + k) * rocks.Length)],
                RotX: DetailRange(salt, variant, 80 + k, -9, 9), RotY: DetailRange(salt, variant, 100 + k, 0, 180), Ox: x, Oy: y, Oz: z));
        }
    }

    // ---------------- Liegende Stämme ----------------

    /// <summary>Halbmesser des liegenden Stamms und des Treibholzes in Pixeln (stehende Stämme sind einen Block breit).</summary>
    private const float LogRadius = 7.5f, DriftRadius = 5.6f;

    /// <summary>Halbe Seite eines Achtecks mit dem Inkreis 1.</summary>
    private const float OctagonSide = 0.4142f;

    /// <summary>
    /// Achteckiger Stamm auf dem Blockboden, vier Platten durch dieselbe Achse. Die Rinde läuft längs: dafür liegen die Außenflächen in dem
    /// Rahmen, in dem die Kachel mit ihren Rippen in Achsrichtung zeigt (längs Z liegend gebaut, längs X stehend gebaut und umgelegt). Jede
    /// Platte ist ein wenig weiter längs verschoben als die vorige: so liegen die Schnittflächen am Ende nicht in einer Ebene, und trotzdem
    /// schließt jede Platte lückenlos an ihre Fortsetzung im nächsten Block an.
    /// </summary>
    private static void LogBody(List<ModelBox> list, bool alongZ, float r, int bark, int cut)
    {
        float s = r * OctagonSide;
        for (int k = 0; k < 4; k++)
        {
            float on = 0.1f * k;
            list.Add(alongZ
                ? new ModelBox(8 - s, 0, on, 8 + s, 2 * r, 16 + on, bark, cut, RotZ: 45 * k, Ox: 8, Oy: r, Oz: 8)
                : new ModelBox(8 - s, r - 8 + on, 8 - r, 8 + s, r + 8 + on, 8 + r, bark, cut, RotY: 45 * k, RotZ: 90, Ox: 8, Oy: r, Oz: 8));
        }
    }

    /// <summary>Quader im Rahmen des liegenden Stamms: quer (−8..8 um die Achse), hoch (ab Boden), längs (0..16), um die Stammachse gerollt.</summary>
    private static ModelBox OnLog(bool alongZ, float a0, float h0, float l0, float a1, float h1, float l1, float roll, int tile, int top = -1) => alongZ
        ? new ModelBox(8 + a0, h0, l0, 8 + a1, h1, l1, tile, RotZ: roll, Ox: 8, Oy: LogRadius, Oz: 8, TopTile: top)
        : new ModelBox(l0, h0, 8 + a0, l1, h1, 8 + a1, tile, RotX: roll, Ox: 8, Oy: LogRadius, Oz: 8, TopTile: top);

    /// <summary>Aststumpf an zwei von sechs Abwandlungen: schräg abstehend, mit heller Bruchstelle.</summary>
    private static void LogStub(List<ModelBox> list, bool alongZ, int bark, int cut, int variant)
    {
        if (variant is not (1 or 4)) return;
        float lean = variant == 1 ? 42 : -55, at = variant == 1 ? 5 : 10;
        list.Add(alongZ
            ? new ModelBox(6.6f, 8.5f, at - 1.4f, 9.4f, 18.5f, at + 1.4f, bark, RotZ: lean, Ox: 8, Oy: LogRadius, Oz: at, TopTile: cut)
            : new ModelBox(at - 1.4f, 8.5f, 6.6f, at + 1.4f, 18.5f, 9.4f, bark, RotX: lean, Ox: at, Oy: LogRadius, Oz: 8, TopTile: cut));
    }

    /// <summary>Moospolster auf dem Rücken des Stamms und an seinen Schultern, an zwei Abwandlungen ein Baumpilz an der Seite.</summary>
    private static void LogMoss(List<ModelBox> list, bool alongZ, int variant)
    {
        const int salt = 4;
        float s = LogRadius * OctagonSide, top = 2 * LogRadius;
        // eine Lage je Seite des Achtecks, auf dem Rücken und an den Schultern; die Lücken stecken in der Kachel, die Ränder sind durchsichtig
        for (int k = -1; k <= 1; k++)
        {
            int moss = BlockRegistry.TileDetail0 + BlockRegistry.DetailMoss + (int)(DetailRoll(salt, variant, 10 + k) * BlockRegistry.DetailMosses);
            list.Add(OnLog(alongZ, -s, top - 1, 0, s, top + 0.25f, 16, 45 * k, PlantParts.Tile(PlantParts.Clear), moss));
        }
        if (variant is not (2 or 5)) return;
        int fungus = BlockRegistry.TileDetail0 + BlockRegistry.DetailFungus;
        for (int k = 0; k < 3; k++)
        {
            float at = DetailRange(salt, variant, 40 + k, 2.5f, 13.5f), up = DetailRange(salt, variant, 50 + k, 6, 10.5f), half = DetailRange(salt, variant, 60 + k, 1.2f, 2.1f);
            float side = variant == 2 ? 1 : -1, reach = LogRadius + half * 0.9f;
            list.Add(OnLog(alongZ, side > 0 ? 5 : -reach, up, at - half, side > 0 ? reach : -5, up + 0.9f, at + half, 0, fungus));
            list.Add(OnLog(alongZ, side > 0 ? 5 : -reach - 0.8f, up + 0.2f, at - half * 0.6f, side > 0 ? reach + 0.8f : -5, up + 0.75f, at + half * 0.6f, 0, fungus));
        }
    }

    // ---------------- Stümpfe und Wurzeln ----------------

    /// <summary>Wurzelanläufe rund um einen Stumpf, schräg in den Boden laufend.</summary>
    private static void RootFlares(List<ModelBox> list, int salt, int bark, int variant)
    {
        int count = 5 + variant % 2;
        float turn = DetailRange(salt, variant, 1, 0, 72);
        for (int k = 0; k < count; k++)
        {
            float half = DetailRange(salt, variant, 10 + k, 1.3f, 2.2f), end = DetailRange(salt, variant, 20 + k, 13.5f, 16.5f);
            list.Add(new ModelBox(8 - half, 2, 11, 8 + half, DetailRange(salt, variant, 30 + k, 6.6f, 8.6f), end + 2.5f, bark,
                RotX: DetailRange(salt, variant, 40 + k, 32, 44), RotY: turn + 360f * k / count + DetailRange(salt, variant, 50 + k, -14, 14), Ox: 8, Oy: 0, Oz: 8));
        }
    }

    /// <summary>Senkrechter achteckiger Körper aus vier Platten; oben die Schnittfläche.</summary>
    private static void Trunk(List<ModelBox> list, float r, float y0, float y1, int side, int top, float turn, float leanX = 0, float leanZ = 0)
    {
        for (int k = 0; k < 4; k++)
            list.Add(new ModelBox(8 - r * OctagonSide, y0, 8 - r, 8 + r * OctagonSide, y1, 8 + r, side, RotX: leanX, RotY: turn + 45 * k, RotZ: leanZ,
                Ox: 8, Oy: 8, Oz: 8, TopTile: top));
    }

    /// <summary>Fester Stumpf: Jahresringe oben, an einer Seite steht noch die Bruchkante.</summary>
    private static void StumpBody(List<ModelBox> list, int bark, int cut, int variant)
    {
        const int salt = 5;
        float height = DetailRange(salt, variant, 0, 9, 13), turn = DetailRange(salt, variant, 2, 0, 45), r = 6.9f;
        Trunk(list, r, 0, height, bark, cut, turn);
        // Bruchkante: Splitter am Rand, wo der Stamm abgerissen ist
        float a = DetailRange(salt, variant, 3, 0, 360);
        for (int k = 0; k < 4; k++)
            list.Add(new ModelBox(8 - 1.1f, height - 3, 8 + r - 1.9f, 8 + 1.1f, height + DetailRange(salt, variant, 60 + k, 0.8f, 3.4f), 8 + r - 0.15f * (k + 1), bark,
                RotY: a + 17 * k, Ox: 8, Oy: 0, Oz: 8, TopTile: cut));
        RootFlares(list, salt, bark, variant);
    }

    /// <summary>
    /// Morscher Stumpf: nur noch ein Kranz aus Rinde und Splintholz in verschiedener Höhe um einen eingefallenen, dunklen Kern, dazu Moos am Rand und
    /// Baumpilze.
    /// </summary>
    private static void RottenStumpBody(List<ModelBox> list, int bark, int variant)
    {
        const int salt = 6;
        int rot = BlockRegistry.TileDetail0 + BlockRegistry.DetailRot, moss = BlockRegistry.TileDetail0 + BlockRegistry.DetailMoss,
            fungus = BlockRegistry.TileDetail0 + BlockRegistry.DetailFungus;
        float turn = DetailRange(salt, variant, 2, 0, 45), core = DetailRange(salt, variant, 3, 3, 5);
        Trunk(list, 5.6f, 0, core, bark, rot, turn);
        for (int k = 0; k < 10; k++)
        {
            // benachbarte Splitter sind ähnlich hoch: eine hohe und eine weggebrochene Seite
            float wave = 0.5f + 0.5f * MathF.Cos((k / 10f + DetailRoll(salt, variant, 4)) * 2 * MathF.PI);
            float height = 4.5f + 7 * wave + DetailRange(salt, variant, 10 + k, -1.5f, 1.8f), r = 6.9f - 0.12f * (k % 3);
            list.Add(new ModelBox(8 - 2.25f, 0, 8 + r - 2, 8 + 2.25f, height, 8 + r, bark, RotY: turn + 36 * k, Ox: 8, Oy: 0, Oz: 8, TopTile: rot));
            // innen schaut das morsche Holz heraus
            list.Add(new ModelBox(8 - 1.9f, core - 1, 8 + r - 2.7f, 8 + 1.9f, height - 1.2f, 8 + r - 1.9f, rot, RotY: turn + 36 * k, Ox: 8, Oy: 0, Oz: 8));
            if (DetailRoll(salt, variant, 30 + k) < 0.45f)
                list.Add(new ModelBox(8 - 1.8f, height - DetailRange(salt, variant, 40 + k, 1.5f, 3.5f), 8 + r - 2.2f, 8 + 1.8f, height + 0.6f, 8 + r + 0.45f, moss,
                    RotY: turn + 36 * k, Ox: 8, Oy: 0, Oz: 8));
        }
        float side = DetailRange(salt, variant, 60, 0, 360);
        for (int k = 0; k < 3; k++)
        {
            float half = 1.9f - 0.35f * k, up = 2.6f + 1.9f * k;
            list.Add(new ModelBox(8 - half, up, 8 + 6, 8 + half, up + 0.8f, 8 + 7.6f + half * 0.6f, fungus, RotY: side + 16 * k, Ox: 8, Oy: 0, Oz: 8));
        }
        RootFlares(list, salt, bark, variant);
    }

    /// <summary>
    /// Wurzeln eines Stücks vom hochgeklappten Wurzelballen; die Erde dazwischen rundet <c>ChunkMesher.AddRounded</c> über alle Stücke des
    /// Tellers hinweg. Sie laufen strahlig nach außen und abwechselnd nach vorn und hinten aus der Scheibe, dick beginnend, dann dünner und
    /// geknickt.
    /// </summary>
    private static void RootPlateBody(List<ModelBox> list, bool alongZ, int variant)
    {
        const int salt = 7;
        int root = BlockRegistry.TileLogSide;
        // aufrecht stehendes Stück Wurzel ab Höhe 8, im Versatz along vor oder hinter der Scheibenmitte, dann gekippt
        void Piece(float half, float from, float to, float along, float roll, float lean) => list.Add(alongZ
            ? new ModelBox(8 - half, 8 + from, 8 + along - half, 8 + half, 8 + to, 8 + along + half, root, RotX: lean, RotZ: roll, Ox: 8, Oy: 8, Oz: 8 + along)
            : new ModelBox(8 + along - half, 8 + from, 8 - half, 8 + along + half, 8 + to, 8 + half, root, RotX: roll, RotZ: -lean, Ox: 8 + along, Oy: 8, Oz: 8));

        for (int k = 0; k < 6; k++)
        {
            float side = k % 2 == 0 ? 1 : -1, half = DetailRange(salt, variant, 50 + k, 0.9f, 1.6f), along = side * DetailRange(salt, variant, 60 + k, 3, 5.5f);
            float roll = 60f * k + DetailRange(salt, variant, 40 + k, -24, 24), lean = side * DetailRange(salt, variant, 80 + k, 22, 58);
            float end = DetailRange(salt, variant, 70 + k, 7, 10);
            Piece(half, 0, end, along, roll, lean);
            Piece(half * 0.6f, end - 2.5f, end + DetailRange(salt, variant, 90 + k, 2, 5), along, roll + DetailRange(salt, variant, 100 + k, -9, 9), lean * 0.86f);
        }
    }

    // ---------------- Reisig, Äste, Strandgut, Hügel ----------------

    /// <summary>Haufen aus dünnen Ästen kreuz und quer über altem Laub.</summary>
    private static void BrushPileBody(List<ModelBox> list, int variant)
    {
        const int salt = 8;
        int bark = BlockRegistry.TileLogSide, litter = BlockRegistry.TileDetail0 + BlockRegistry.DetailLitter;
        for (int k = 0; k < 6; k++)
        {
            float r = 7.2f - 0.8f * k;
            list.Add(new ModelBox(8 - r, 0, 8 - r * 0.45f, 8 + r, 0.8f + 0.6f * k, 8 + r * 0.45f, litter, RotX: DetailRange(salt, variant, 90 + k, -7.5f, 5.5f),
                RotY: 65 * k + DetailRange(salt, variant, k, 0, 40), RotZ: DetailRange(salt, variant, 95 + k, -5, 5), Ox: 8, Oy: 0, Oz: 8));
        }
        for (int k = 0; k < 17; k++)
        {
            float half = DetailRange(salt, variant, 10 + k, 0.3f, 0.75f), len = DetailRange(salt, variant, 30 + k, 4.5f, 8.6f);
            float x = 8 + DetailRange(salt, variant, 50 + k, -2.6f, 2.6f), z = 8 + DetailRange(salt, variant, 70 + k, -2.6f, 2.6f), y = 1.25f + 0.35f * k;
            list.Add(new ModelBox(x - half, y - half, z - len, x + half, y + half, z + len, bark, BlockRegistry.TileWoodEnd,
                RotX: DetailRange(salt, variant, 110 + k, -17, 17), RotY: DetailRange(salt, variant, 130 + k, 0, 360), Ox: x, Oy: y, Oz: z));
        }
    }

    /// <summary>Ein abgebrochener Ast auf dem Boden: zwei gegeneinander geknickte Stücke mit Zweigen nach beiden Seiten.</summary>
    private static void BranchBody(List<ModelBox> list, int variant, int bark, int end, float half)
    {
        const int salt = 9;
        float turn = DetailRange(salt, variant, 0, 0, 360), bend = DetailRange(salt, variant, 1, 12, 34) * (variant % 2 == 0 ? 1 : -1), y = half * 0.8f;
        // zur Seite des Knicks (Blockmitte): dickes Ende, dann das dünnere
        list.Add(new ModelBox(8 - half, y - half, 8 - 8.5f, 8 + half, y + half, 8.5f, bark, end, RotX: -2, RotY: turn, Ox: 8, Oy: y, Oz: 8));
        list.Add(new ModelBox(8 - half * 0.7f, y - half * 0.7f, 7.6f, 8 + half * 0.7f, y + half * 0.7f, 8 + 8, bark, end, RotX: -5, RotY: turn + bend, Ox: 8, Oy: y, Oz: 8));
        for (int k = 0; k < 6; k++)
        {
            float thin = half * DetailRange(salt, variant, 10 + k, 0.32f, 0.5f), side = k % 2 == 0 ? 1 : -1, at = -5.5f + 2.3f * k;
            float dir = (turn + (at > 0 ? bend : 0)) * MathF.PI / 180, x = 8 + MathF.Sin(dir) * at, z = 8 + MathF.Cos(dir) * at;
            float len = DetailRange(salt, variant, 20 + k, 3, 6);
            list.Add(new ModelBox(x - thin, y - thin, z, x + thin, y + thin, z + len, bark, end, RotX: DetailRange(salt, variant, 30 + k, -28, -3),
                RotY: turn + side * DetailRange(salt, variant, 40 + k, 35, 62), Ox: x, Oy: y, Oz: z));
        }
    }

    /// <summary>Drei bis fünf Muscheln: helle Schalen als kleine Fächer aus Rippen, dunkle Miesmuscheln, einzelne Hälften liegen offen.</summary>
    private static void ShellBody(List<ModelBox> list, int variant)
    {
        const int salt = 10;
        int light = BlockRegistry.TileDetail0 + BlockRegistry.DetailShellLight, dark = BlockRegistry.TileDetail0 + BlockRegistry.DetailShellDark;
        int count = 3 + variant % 3;
        for (int k = 0; k < count; k++)
        {
            float a = (360f * k / count + DetailRange(salt, variant, k, -30, 30)) * MathF.PI / 180, far = DetailRange(salt, variant, 10 + k, 1.5f, 5.2f);
            float x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, size = DetailRange(salt, variant, 20 + k, 1.1f, 1.7f), turn = DetailRange(salt, variant, 30 + k, 0, 360);
            if (k % 3 == 2)
            {
                // Miesmuschel: länglich, zwei übereinander liegende Schalen
                list.Add(new ModelBox(x - size * 0.55f, 0, z - size * 1.3f, x + size * 0.55f, 0.55f, z + size * 1.2f, dark, RotY: turn, Ox: x, Oy: 0, Oz: z));
                list.Add(new ModelBox(x - size * 0.4f, 0.4f, z - size * 0.9f, x + size * 0.4f, 0.95f, z + size * 0.95f, dark, RotY: turn, Ox: x, Oy: 0, Oz: z));
                continue;
            }
            // Herzmuschel: fünf Rippen strahlen vom Schloss aus, die mittleren länger und höher
            for (int rib = -2; rib <= 2; rib++)
            {
                float len = size * (2.3f - 0.28f * System.Math.Abs(rib)), high = 0.95f - 0.2f * System.Math.Abs(rib);
                list.Add(new ModelBox(x - size * 0.27f, 0, z, x + size * 0.27f, high, z + len, light, RotX: 7, RotY: turn + 23 * rib, Ox: x, Oy: 0.2f, Oz: z));
            }
        }
    }

    /// <summary>Maulwurfshügel: ein runder Haufen aus flachen, gegeneinander verschobenen Lagen lockerer Erde mit Krumen darum.</summary>
    private static void MolehillBody(List<ModelBox> list, int variant)
    {
        const int salt = 12;
        int soil = BlockRegistry.TileDetail0 + BlockRegistry.DetailCrumbs;
        const int layers = 6;
        float high = DetailRange(salt, variant, 0, 4.6f, 6), wide = DetailRange(salt, variant, 1, 5.8f, 6.8f);
        for (int k = 0; k < layers; k++)
        {
            // unten breit, oben gewölbt wie eine Kuppel; jede Lage liegt etwas schief und versetzt, das gibt die Klumpen
            float t = (k + 0.5f) / layers, r = wide * MathF.Sqrt(1 - t * t * 0.92f) * DetailRange(salt, variant, 10 + k, 0.93f, 1.05f), top = high * (k + 1) / layers;
            float x = 8 + DetailRange(salt, variant, 20 + k, -0.6f, 0.6f), z = 8 + DetailRange(salt, variant, 80 + k, -0.6f, 0.6f), turn = DetailRange(salt, variant, 90 + k, 0, 45);
            float tiltX = DetailRange(salt, variant, 100 + k, -5, 5), tiltZ = DetailRange(salt, variant, 110 + k, -5, 5);
            for (int side = 0; side < 4; side++)
            {
                // jede Platte etwas höher und tiefer als die vorige: sonst lägen Ober- und Unterseiten in einer Ebene
                float lift = 0.13f * side, sink = 0.2f * (4 * k + side);
                list.Add(new ModelBox(x - r * OctagonSide, -sink, z - r, x + r * OctagonSide, top + lift, z + r, soil, RotX: tiltX, RotY: turn + 45 * side, RotZ: tiltZ,
                    Ox: x, Oy: 0, Oz: z));
            }
        }
        for (int k = 0; k < 7; k++)
        {
            float a = DetailRange(salt, variant, 30 + k, 0, 2 * MathF.PI), far = DetailRange(salt, variant, 40 + k, 5.5f, 7.4f), s = DetailRange(salt, variant, 50 + k, 0.5f, 1.1f);
            float x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far;
            list.Add(new ModelBox(x - s, -0.4f, z - s, x + s, s * 1.5f, z + s, soil, RotX: DetailRange(salt, variant, 70 + k, 9, 20), RotY: DetailRange(salt, variant, 60 + k, 0, 90),
                Ox: x, Oy: 0, Oz: z));
        }
    }
}
