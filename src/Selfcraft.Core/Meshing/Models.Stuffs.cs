using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Körper der Stoffe aus der Natur (<see cref="StuffItems"/>), gebaut wie die übrigen Rohstoffe (<c>Models.FormsMaterial.cs</c>).</summary>
public static partial class Models
{
    private static (List<ModelBox>, float)? StuffForm(ushort id) => id switch
    {
        ItemIds.Rope => (RopeCoil(), 12),
        ItemIds.VineStrand => (VineStrandForm(), 12),
        ItemIds.Resin => (ResinLump(), 8),
        ItemIds.Pitch => (PitchCake(), 8.5f),
        ItemIds.CattailRoot => (CattailRootForm(), 11),
        ItemIds.CookedCattailRoot => (RoastedRootForm(), 9),
        ItemIds.Compost => (CompostHeap(), 9.5f),
        _ => null,
    };

    /// <summary>
    /// Seil: aufgeschossen zu einem flachen Ring, vier Windungen in zwei Lagen, dazwischen sieht man in die Fugen. Zwei Bänder halten es zusammen, das Ende hängt
    /// lose heraus.
    /// </summary>
    private static List<ModelBox> RopeCoil()
    {
        int rope = StuffParts.Tile(StuffParts.Rope), end = StuffParts.Tile(StuffParts.RopeEnd), cord = BlockRegistry.TileToolCord;
        var list = new List<ModelBox>();
        for (int layer = 0; layer < 2; layer++)
            for (int k = 0; k < 2; k++)
            {
                float inner = 3.2f + k * 1.75f, z = layer * 1.7f + (k == 0 ? 0.35f : 0); // die innere Windung steht etwas vor
                MfRing(list, layer * 0.2f, -layer * 0.15f, z, z + 1.45f, inner, inner + 1.5f, rope, layer * 22.5f);
            }
        foreach (float side in new[] { -1f, 1f })
            list.Add(MfB(side * 4.8f - 2.2f, -0.6f, -0.3f, side * 4.8f + 2.2f, 0.6f, 3.8f, cord));
        list.Add(MfR(-0.7f, -9.6f, 0.6f, 0.6f, -5.6f, 1.9f, rope, 0, 0, 16, 0, -6, 1.2f, end));
        return list;
    }

    /// <summary>Pech: ein zäher Klumpen auf einem Stück Rinde, damit er nicht festklebt; vorn läuft er über den Rand.</summary>
    private static List<ModelBox> PitchCake()
    {
        int pitch = StuffParts.Tile(StuffParts.Pitch), bark = BlockRegistry.TilePineSide, wood = BlockRegistry.TilePineTop;
        var list = new List<ModelBox>
        {
            // die Rinde: flach, zwei Ränder hochgebogen
            MfR(-4.6f, 0, -3.1f, 4.6f, 0.6f, 3.1f, bark, 0, 0, 0, 0, 0, 0, -1, wood),
            MfR(-4.6f, 0, 2.6f, 4.6f, 0.6f, 4.2f, bark, -28, 0, 0, 0, 0.3f, 3.0f, -1, wood),
            MfR(-4.6f, 0, -4.2f, 4.6f, 0.6f, -2.6f, bark, 28, 0, 0, 0, 0.3f, -3.0f, -1, wood),
        };
        // der Klumpen: gekreuzte Quader, unten breit, oben rund
        foreach (var (turn, w, d) in new[] { (8f, 6.4f, 3.6f), (53f, 5.4f, 3.6f), (98f, 5.0f, 3.8f), (143f, 5.4f, 3.4f) })
            list.Add(MfR(-w / 2, 0.5f, -d / 2, w / 2, 2.1f, d / 2, pitch, 0, turn, 0, 0, 0, 0));
        foreach (var (turn, w, d) in new[] { (20f, 4.2f, 2.4f), (80f, 3.8f, 2.4f), (140f, 3.6f, 2.4f) })
            list.Add(MfR(-0.3f - w / 2, 2.0f, -d / 2, -0.3f + w / 2, 3.1f, d / 2, pitch, 0, turn, 0, -0.3f, 0, 0));
        list.Add(MfR(-1.5f, 2.9f, -1.0f, 0.8f, 3.7f, 0.9f, pitch, 0, 35, 0, -0.3f, 0, 0));
        list.Add(MfB(1.0f, 0.5f, 2.2f, 2.4f, 1.7f, 4.3f, pitch)); // die Nase, die herunterläuft
        list.Add(MfB(1.2f, -0.4f, 3.9f, 2.2f, 1.2f, 4.7f, pitch));
        return list;
    }

    /// <summary>Harzklumpen: ein paar zusammengelaufene Tropfen, unten breit, mit einem Splitter Rinde darin.</summary>
    private static List<ModelBox> ResinLump()
    {
        int resin = StuffParts.Tile(StuffParts.Resin);
        static ModelBox Blob(float x, float y, float z, float w, float h, float d, float turn, int tile, float lean = 0) =>
            MfR(x - w / 2, y, z - d / 2, x + w / 2, y + h, z + d / 2, tile, 0, turn, lean, x, y, z);
        return
        [
            // jeder Tropfen: ein breites und ein schmales Stück über Kreuz, so ist er an den Ecken gebrochen
            Blob(-0.6f, 0.2f, 0, 5.6f, 2.6f, 4.0f, 10, resin), Blob(-0.6f, 0.5f, 0, 4.2f, 2.4f, 5.2f, 10, resin), Blob(-0.6f, 0, 0, 4.4f, 3.5f, 3.6f, 10, resin),
            Blob(-0.9f, 2.6f, -0.2f, 3.6f, 1.6f, 2.6f, -18, resin), Blob(-0.9f, 2.8f, -0.2f, 2.4f, 1.9f, 3.2f, -18, resin),
            Blob(2.9f, 0.1f, 0.5f, 3.2f, 1.6f, 2.2f, 30, resin), Blob(2.9f, 0, 0.5f, 2.2f, 2.1f, 2.6f, 30, resin),
            Blob(-3.6f, 0, 1.0f, 2.0f, 1.3f, 1.7f, -24, resin), Blob(-3.6f, 0.2f, 1.0f, 1.3f, 1.6f, 2.3f, -24, resin),
            Blob(1.5f, 1.7f, 2.1f, 1.7f, 0.9f, 1.2f, 34, BlockRegistry.TilePineSide, 18),
        ];
    }

    /// <summary>So viele Abwandlungen haben die Stoppeln des Rohrkolbens.</summary>
    public const int CutCattailVariants = 6;

    /// <summary>
    /// Geschnittener Rohrkolben: ein Horst aus hohlen Stoppeln und breiten, schräg gekappten Blattfüßen, alle fast gleich hoch. Im Wasser stehen sie auf dem
    /// Grund und ragen eine Handbreit heraus.
    /// </summary>
    public static List<ModelBox> CutCattail(ushort id, int variant)
    {
        bool wet = id == BlockIds.CattailCutInWater;
        float foot = wet ? -16 : 0, cut = wet ? WaterLine + 3 : 4;
        int skin = StuffParts.Tile(StuffParts.ReedStub), top = StuffParts.Tile(StuffParts.ReedCut);
        var list = new List<ModelBox>();
        float U(int part, int k) => (float)Gen.Hashing.Unit(5911 + variant, part, k, 7);
        int stubs = 9 + variant % 3;
        for (int i = 0; i < stubs; i++)
        {
            float x = 8 + (U(i, 0) - 0.5f) * 10, z = 8 + (U(i, 1) - 0.5f) * 10, high = cut + (U(i, 2) - 0.4f) * 2.4f, turn = U(i, 3) * 180;
            bool stalk = i < 3;
            float w = stalk ? 1.2f : 1.9f, d = stalk ? 1.2f : 0.6f, lean = wet ? 3 : 9;
            list.Add(new ModelBox(x - w / 2, foot, z - d / 2, x + w / 2, high, z + d / 2, skin, RotX: (U(i, 4) - 0.5f) * lean, RotY: turn, RotZ: (U(i, 5) - 0.5f) * lean, Ox: x, Oy: foot, Oz: z, TopTile: top));
        }
        return list;
    }

    /// <summary>So viele verschiedene Pilzgruppen gibt es je Art; welche dasteht, hängt an der Stelle in der Welt.</summary>
    public const int MushroomPatches = 8;

    private static readonly IReadOnlyList<ModelBox>?[] PatchCache = new IReadOnlyList<ModelBox>?[BlockIds.MushroomKinds * MushroomPatches];

    /// <summary>
    /// Pilze, wie sie im Gras stehen: ein großer und ein oder zwei kleine, jeder mit Stiel und gestuftem Hut, der Fliegenpilz mit weißen Warzen und Ring. Weniger
    /// Quader als der Pilz in der Hand (<see cref="PfMushroom"/>), denn davon stehen viele im Wald.
    /// </summary>
    public static IReadOnlyList<ModelBox> MushroomPatch(ushort id, int variant) =>
        PatchCache[(id - BlockIds.Mushroom0) * MushroomPatches + variant] ??= BuildPatch(id != BlockIds.Mushroom0, variant);

    private static IReadOnlyList<ModelBox> BuildPatch(bool red, int variant)
    {
        int cap = Pp(red ? PlantParts.CapRed : PlantParts.CapBrown), top = red ? Pp(PlantParts.CapRedDots) : cap, stalk = Pp(PlantParts.Stalk), gills = Pp(PlantParts.Gills);
        var list = new List<ModelBox>();
        float U(int part, int k) => (float)Gen.Hashing.Unit(5921 + variant, part, k, red ? 1 : 0);
        int count = 2 + variant % 2;
        float round = U(9, 0) * 360;
        for (int i = 0; i < count; i++)
        {
            bool big = i == 0;
            float s = big ? 0.9f + U(i, 0) * 0.3f : 0.45f + U(i, 0) * 0.2f, away = big ? 1.4f : 4.2f + U(i, 1);
            float at = (round + i * 360f / count + (U(i, 2) - 0.5f) * 40) * MathF.PI / 180, x = 8 + MathF.Cos(at) * away, z = 8 + MathF.Sin(at) * away;
            float h = (red ? 4.8f : 3.8f) * s * (0.9f + U(i, 3) * 0.25f), turn = U(i, 4) * 90, leanX = (U(i, 5) - 0.5f) * 14, leanZ = (U(i, 6) - 0.5f) * 14;
            void Step(float half, float y0, float y1, int tile, int above = -1) =>
                list.Add(new ModelBox(x - half * s, y0, z - half * s, x + half * s, y1, z + half * s, tile, -1, leanX, turn, leanZ, x, 0, z, TopTile: above));
            Step(red ? 1.1f : 1.5f, 0, h, stalk);
            if (big && red) Step(1.7f, h - 1.7f * s, h - 1.1f * s, stalk); // Ring
            Step(3.1f, h - 0.5f, h, gills); // unter dem Hut, vom Rand etwas zurückgesetzt
            Step(3.6f, h, h + 1.1f * s, cap, top);
            Step(2.6f, h + 1.1f * s, h + 2.0f * s, cap, top);
            if (big) Step(1.5f, h + 2.0f * s, h + 2.6f * s, cap, top);
        }
        return Separate(list);
    }

    /// <summary>Rohrkolbenwurzel: ein dicker, gegliederter Wurzelstock mit feinen Fäden, an einem Ende der grüne Fuß des Triebs, am anderen der weiße Anschnitt.</summary>
    private static List<ModelBox> CattailRootForm()
    {
        int skin = StuffParts.Tile(StuffParts.RootSkin), ring = StuffParts.Tile(StuffParts.RootRing), flesh = StuffParts.Tile(StuffParts.RootFlesh);
        var list = new List<ModelBox>();
        float[] thick = [2.5f, 2.9f, 2.6f, 2.1f];
        for (int i = 0; i < thick.Length; i++)
        {
            float x = -5.1f + i * 2.9f, y = i % 2 * 0.25f, h = thick[i] / 2;
            list.Add(MfR(-h, x, -h, h, x + 2.8f, h, skin, 0, i * 20, -90, 0, y, 0, i == 0 ? flesh : -1)); // stehend gebaut, damit die Fasern längs laufen
            if (i > 0) list.Add(MfR(-h - 0.2f, x - 0.35f, -h - 0.2f, h + 0.2f, x + 0.3f, h + 0.2f, ring, 0, i * 20, -90, 0, y, 0));
        }
        foreach (var (x, z, lean, tall) in new[] { (-3.6f, 0.6f, 12f, 2.6f), (-2.0f, -0.5f, -10f, 3.2f), (-0.4f, 0.8f, 16f, 2.8f), (1.4f, -0.4f, -14f, 3.4f), (3.0f, 0.5f, 8f, 2.4f), (4.6f, -0.3f, 20f, 2.0f) })
            list.Add(MfR(x - 0.2f, -1f - tall, z - 0.2f, x + 0.2f, -0.6f, z + 0.2f, ring, lean * 0.6f, 0, lean, x, -0.8f, z));
        list.Add(MfR(4.3f, 0.4f, -0.8f, 5.9f, 4.4f, 0.8f, StuffParts.Tile(StuffParts.ReedStub), 0, 20, -18, 5.1f, 0.4f, 0, -1, StuffParts.Tile(StuffParts.ReedCut)));
        return list;
    }

    /// <summary>Gegarte Rohrkolbenwurzel: in zwei Stücke gebrochen, die nebeneinanderliegen, außen geröstet, die Haut der Länge nach aufgeplatzt, innen hell und mehlig.</summary>
    private static List<ModelBox> RoastedRootForm()
    {
        int roast = StuffParts.Tile(StuffParts.RootRoast), flesh = StuffParts.Tile(StuffParts.RootFlesh);
        var list = new List<ModelBox>();
        foreach (var (x, z, turn, half, thick) in new[] { (-0.6f, -1.5f, 7f, 4.6f, 1.45f), (0.9f, 1.7f, -9f, 3.4f, 1.25f) })
        {
            float y = thick;
            list.Add(MfR(x - half, y - thick, z - thick * 0.72f, x + half, y + thick, z + thick * 0.72f, roast, 0, turn, 0, x, y, z)); // rund durch zwei Quader über Kreuz
            list.Add(MfR(x - half + 0.3f, y - thick * 0.72f, z - thick, x + half - 0.3f, y + thick * 0.72f, z + thick, roast, 0, turn, 0, x, y, z));
            list.Add(MfR(x - half - 0.3f, y - thick * 0.6f, z - thick * 0.6f, x + half + 0.3f, y + thick * 0.6f, z + thick * 0.6f, flesh, 0, turn, 0, x, y, z)); // Bruchstellen
            list.Add(MfR(x - half * 0.6f, y, z - thick * 0.3f, x + half * 0.5f, y + thick + 0.15f, z + thick * 0.3f, flesh, 0, turn, 0, x, y, z)); // aufgeplatzt
        }
        return list;
    }

    /// <summary>Kompost: ein lockerer Haufen dunkler Krümel, aus dem noch ein paar Halme und ein Blatt schauen.</summary>
    private static List<ModelBox> CompostHeap()
    {
        int soil = StuffParts.Tile(StuffParts.Compost), straw = MfTile(MaterialFormParts.Straw), leaf = StuffParts.Tile(StuffParts.VineLeaf), dry = StuffParts.Tile(StuffParts.DryLeaf);
        var list = new List<ModelBox>();
        MfHeap(list, 9821, 0, 0, 0, 4.7f, 4, soil, 1.05f);
        foreach (var (x, y, z, s, turn) in new[] { (-3.6f, 0.4f, 2.6f, 1.7f, 20f), (3.4f, 0.3f, 2.4f, 1.5f, -15f), (4.2f, 0.2f, -1.4f, 1.3f, 40f), (-1.6f, 2.6f, 1.4f, 1.6f, 33f), (1.7f, 2.4f, 0.8f, 1.5f, -28f), (-0.2f, 3.6f, -0.4f, 1.7f, 12f) })
            list.Add(MfR(x - s / 2, y, z - s / 2, x + s / 2, y + s * 0.8f, z + s / 2, soil, 12, turn, 8, x, y, z));
        foreach (var (x, y, z, rx, rz, l) in new[] { (-2.4f, 1.8f, 1.8f, 24f, 58f, 3.0f), (1.0f, 3.0f, 1.2f, 30f, -52f, 2.8f), (2.8f, 1.2f, 1.8f, 18f, -70f, 2.4f) })
            list.Add(MfR(x - 0.3f, y, z - 0.3f, x + 0.3f, y + l, z + 0.3f, straw, rx, 0, rz, x, y, z));
        list.Add(MfR(-1.0f, 2.9f, 1.7f, 1.6f, 3.25f, 3.5f, leaf, 34, 24, 6, 0.4f, 2.9f, 2.4f));
        list.Add(MfR(-3.9f, 1.7f, 2.2f, -1.7f, 2.05f, 4.0f, dry, 38, -20, 0, -2.8f, 1.7f, 3.0f));
        list.Add(MfR(2.0f, 1.6f, 2.3f, 4.2f, 1.95f, 4.1f, dry, 36, 28, 4, 3.1f, 1.6f, 3.1f));
        return list;
    }

    /// <summary>Lianenstrang: zwei Ranken, umeinander geschlungen, mit ein paar kleinen Blättern.</summary>
    private static List<ModelBox> VineStrandForm()
    {
        int stem = StuffParts.Tile(StuffParts.VineStem), leaf = StuffParts.Tile(StuffParts.VineLeaf);
        var list = new List<ModelBox>();
        const int parts = 7;
        const float long_ = 1.75f;
        foreach (float phase in new[] { 0f, MathF.PI })
            for (int i = 0; i < parts; i++)
            {
                (float Y, float Z) At(float t) => (MathF.Sin(t * 0.95f + phase) * 0.95f, MathF.Cos(t * 0.95f + phase) * 0.7f);
                var (y0, z0) = At(i);
                var (y1, z1) = At(i + 1);
                float x = (i + 0.5f - parts / 2f) * long_, y = (y0 + y1) / 2, z = (z0 + z1) / 2, lean = MathF.Atan2(y1 - y0, long_) * 180 / MathF.PI;
                list.Add(MfR(x - 0.55f, y - long_ * 0.62f, z - 0.55f, x + 0.55f, y + long_ * 0.62f, z + 0.55f, stem, 0, 0, 90 + lean, x, y, z)); // senkrecht gebaut, damit die Furchen längs laufen
            }
        foreach (var (x, y, turn) in new[] { (-4.4f, 0.9f, 28f), (-1.2f, -1.2f, 200f), (1.6f, 1.0f, -24f), (4.8f, -0.8f, 160f) })
            list.Add(MfR(x - 0.8f, y, 0.3f, x + 0.8f, y + 2.0f, 0.75f, leaf, -12, 0, turn, x, y, 0.5f));
        return list;
    }
}
