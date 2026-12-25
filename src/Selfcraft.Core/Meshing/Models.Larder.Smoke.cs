using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Räuchern: Gestell und Pfanne, was an den Haken hängt, was in der Pfanne liegt, und das Geräucherte in der Hand. Das Gestell ist für Stangen längs
// X gebaut; die andere Richtung ist dieselbe Form, um eine Vierteldrehung gedreht.
public static partial class Models
{
    private static int Sm(int k) => Larder.TileOf(Larder.SmokeTiles + k);

    /// <summary>Höhe der Glut in der Pfanne (Pixel).</summary>
    internal const float PanGlow = 3.2f;

    /// <summary>Dasselbe in Blöcken.</summary>
    public const float PanGlowHeight = PanGlow / 16;

    private const float RackBar = 13.4f, RackCross = 14.6f, RackRod = 0.62f, RackEndX = 1.7f, RackHookX = 4.4f, RackBarZ = 4.75f, RackCord = 11;

    private static IReadOnlyList<ModelBox>? SmokeBlock(ushort id)
    {
        var l = new List<ModelBox>();
        if (Larder.IsPan(id))
        {
            SmokePan(l, id == BlockIds.SmokePanLit);
            return l;
        }
        if (!Larder.IsRack(id)) return null;
        SmokeRack(l, Larder.RackHoldOf(id));
        return StoveTurn(Larder.RackAxis(id), l);
    }

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>> SmokeItemForms = [];

    private static IReadOnlyList<ModelBox>? SmokeItem(ushort id)
    {
        if (Larder.IsRack(id)) id = BlockIds.SmokeRack; // aufgestellt ragt es über den Block hinaus, als Gegenstand gibt es nur eine Form
        lock (SmokeItemForms)
        {
            if (SmokeItemForms.TryGetValue(id, out var form)) return form;
            List<ModelBox>? l = id switch
            {
                ItemIds.SmokedMeat => SmokedMeatForm(),
                ItemIds.SmokedHam => SmokedHamForm(),
                ItemIds.SmokedPoultry => SmokedBirdForm(),
                ItemIds.SmokedFish => SmokedFishForm(),
                ItemIds.SmokedCheese => SmokedCheeseForm(),
                BlockIds.SmokeRack => SmokeRackForm(),
                _ => null,
            };
            return l is null ? null : SmokeItemForms[id] = Separate(FdCentre(l));
        }
    }

    // ---------------- Gestell ----------------

    /// <summary>Auf seinen Beinen steht es höher, damit auch ein langer Fisch frei hängt; unter der Decke hängt es an kurzen Seilen.</summary>
    private static float RackLift(RackHold hold) => hold switch { RackHold.Stands => 3.6f, RackHold.Hangs => -1, _ => 0 };

    private static void SmokeRack(List<ModelBox> l, RackHold hold)
    {
        int wood = Sm(Larder.SmokeWood), end = DrTile(Prospecting.DrillWoodEnd), cord = DrTile(Prospecting.DrillRope);
        float bar = RackBar + RackLift(hold), cross = RackCross + RackLift(hold);
        float from = hold == RackHold.Walls ? 0 : 0.3f;
        foreach (float z in (float[])[RackBarZ, 16 - RackBarZ]) SmokeRod(l, 0, from, 16 - from, bar, z, RackRod, wood, end);
        foreach (float x in (float[])[RackEndX, 16 - RackEndX])
        {
            SmokeRod(l, 2, 1.4f, 14.6f, x, cross, RackRod, wood, end);
            foreach (float z in (float[])[RackBarZ, 16 - RackBarZ])
            {
                // über Kreuz gebunden, ein Ende steht ab
                l.Add(new(x - 0.8f, bar - 0.8f, z - 0.34f, x + 0.8f, cross + 0.8f, z + 0.34f, cord));
                l.Add(new(x - 0.34f, bar - 0.85f, z - 0.8f, x + 0.34f, cross + 0.75f, z + 0.8f, cord));
                l.Add(new(x - 0.12f, bar - 1.9f, z + 0.5f, x + 0.12f, bar - 0.7f, z + 0.74f, cord, RotX: -14, Ox: x, Oy: bar - 0.7f, Oz: z + 0.6f));
            }
        }
        switch (hold)
        {
            case RackHold.Hangs:
                foreach (float x in (float[])[RackEndX, 16 - RackEndX])
                    foreach (float z in (float[])[2.2f, 13.8f])
                    {
                        l.Add(new(x - 0.82f, cross - 0.82f, z - 0.4f, x + 0.82f, cross + 0.82f, z + 0.4f, cord));
                        l.Add(new(x - 0.3f, cross + 0.7f, z - 0.3f, x + 0.3f, 15.6f, z + 0.3f, cord));
                        l.Add(new(x - 0.55f, 15.5f, z - 0.55f, x + 0.55f, 16, z + 0.55f, wood, end, RotY: 45, Ox: x, Oy: 16, Oz: z)); // Pflock in der Decke
                    }
                break;
            case RackHold.Stands or RackHold.Straddles:
                float foot = hold == RackHold.Stands ? 0 : -16;
                foreach (int sx in (int[])[-1, 1])
                {
                    foreach (int sz in (int[])[-1, 1])
                    {
                        float x = 8 + sx * (8 - RackEndX), z = 8 + sz * 5.4f;
                        SmokeLeg(l, 8 + sx * 7.2f, foot, 8 + sz * 7.2f, x, cross + 0.9f, z, 0.66f, wood, end);
                        l.Add(new(x - 0.95f, cross - 0.5f, z - 0.75f, x + 0.95f, cross + 0.35f, z + 0.75f, cord));
                    }
                    // eine Strebe hält die Beine zusammen
                    float at = foot + (cross - foot) * 0.24f, share = (at - foot) / (cross - foot);
                    SmokeRod(l, 2, 1.1f + share * 1.5f, 14.9f - share * 1.5f, 8 + sx * (7.2f - share * 0.9f), at, 0.45f, wood, end);
                }
                break;
        }
        for (int i = 0; i < Larder.Hooks; i++) SmokeHook(l, HookAt(i).X, bar, HookAt(i).Z);
    }

    /// <summary>Wo die vier Haken hängen (Pixel): zwei an jeder Stange.</summary>
    private static (float X, float Z) HookAt(int hook) => (hook % 2 == 0 ? RackHookX : 16 - RackHookX, hook < 2 ? RackBarZ : 16 - RackBarZ);

    /// <summary>Ein gebogener Haken aus Bronze: über der Stange, davor herunter, unten wieder hoch.</summary>
    private static void SmokeHook(List<ModelBox> l, float x, float bar, float z)
    {
        int bronze = Sm(Larder.SmokeBronze);
        const float W = 0.24f;
        l.Add(new(x - W, bar + 0.6f, z - 0.95f, x + W, bar + 1.05f, z + 0.95f, bronze));
        l.Add(new(x - W, bar - 0.5f, z - 1.05f, x + W, bar + 0.75f, z - 0.62f, bronze));
        l.Add(new(x - W, bar - 2.3f, z + 0.62f, x + W, bar + 0.75f, z + 1.05f, bronze));
        l.Add(new(x - W, bar - 2.6f, z - 0.35f, x + W, bar - 2.15f, z + 0.9f, bronze));
        l.Add(new(x - W, bar - 2.4f, z - 0.6f, x + W, bar - 1.3f, z - 0.2f, bronze));
    }

    /// <summary>Runde Stange wie <see cref="DrillRound"/>, auch längs Z (2, dann ist <paramref name="u"/> X und <paramref name="v"/> Y), die Maserung läuft längs.</summary>
    private static void SmokeRod(List<ModelBox> l, int axis, float from, float to, float u, float v, float r, int tile, int end)
    {
        float s = 0.4142f * r;
        foreach (var (hu, hv, turn) in ((float, float, float)[])[(r, s, 0), (s, r, 0), (r, s, 45), (r, s, -45)])
            l.Add(axis == 0
                ? new(from, u - hu, v - hv, to, u + hu, v + hv, tile, end, RotX: turn, Ox: from, Oy: u, Oz: v, Grain: 0, Du: v / 23)
                : new(u - hu, v - hv, from, u + hu, v + hv, to, tile, end, RotZ: turn, Ox: u, Oy: v, Oz: from, Grain: 2, Du: u / 23));
    }

    /// <summary>Ein Bein von unten nach oben, leicht schräg.</summary>
    private static void SmokeLeg(List<ModelBox> l, float ax, float ay, float az, float bx, float by, float bz, float r, int tile, int end)
    {
        float dx = bx - ax, dy = by - ay, dz = bz - az, length = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        float tilt = MathF.Acos(dy / length) * 180 / MathF.PI, turn = MathF.Atan2(dx, dz) * 180 / MathF.PI;
        l.Add(new(ax - r, ay, az - r, ax + r, ay + length, az + r, tile, end, RotX: tilt, RotY: turn, Ox: ax, Oy: ay, Oz: az, Grain: 1, Dv: ax / 19));
    }

    private static List<ModelBox> SmokeRackForm()
    {
        var full = new List<ModelBox>();
        SmokeRack(full, RackHold.Stands);
        var l = new List<ModelBox>();
        Place(l, full, 0, 0, 0, 0.8f);
        return l;
    }

    // ---------------- Pfanne ----------------

    private static void SmokePan(List<ModelBox> l, bool lit)
    {
        int bronze = Sm(Larder.SmokeBronze), soot = Sm(Larder.SmokeSoot);
        PanDisc(l, 6.2f, 0.5f, 1.5f, soot);
        for (int i = 0; i < 8; i++)
        {
            // Rand aus acht Feldern: außen blank, innen verrußt, oben umgebördelt
            l.Add(new(5.35f, 1.1f, 14.1f, 10.65f, 4.3f, 14.55f, bronze, RotY: i * 45, Ox: 8, Oy: 0, Oz: 8));
            l.Add(new(5.5f, 1.2f, 13.7f, 10.5f, 4.35f, 14.15f, soot, RotY: i * 45, Ox: 8, Oy: 0, Oz: 8));
            l.Add(new(5.25f, 4.25f, 13.85f, 10.75f, 4.8f, 14.8f, bronze, RotY: i * 45, Ox: 8, Oy: 0, Oz: 8));
        }
        for (int i = 0; i < 4; i++) l.Add(new(7.3f, 0, 12.2f, 8.7f, 1.1f, 13.4f, bronze, RotY: 45 + i * 90, Ox: 8, Oy: 0, Oz: 8)); // Füße
        foreach (int s in (int[])[-1, 1])
        {
            // zwei Bügel zum Tragen
            float a = 8 + s * 6.7f, b = 8 + s * 7.9f, x0 = MathF.Min(a, b), x1 = MathF.Max(a, b);
            l.Add(new(x0, 3.4f, 6.2f, x1, 3.9f, 6.7f, bronze));
            l.Add(new(x0, 3.4f, 9.3f, x1, 3.9f, 9.8f, bronze));
            l.Add(new(s < 0 ? x0 : x1 - 0.5f, 3.35f, 6.4f, s < 0 ? x0 + 0.5f : x1, 3.95f, 9.6f, bronze));
        }
        if (!lit)
        {
            PanDisc(l, 5.4f, 0.9f, 2, BlockRegistry.TileAsh);
            return;
        }
        PanDisc(l, 5.5f, 0.9f, 2.4f, Sm(Larder.SmokeChips));
        PanDisc(l, 4.2f, 1.6f, 2.85f, Sm(Larder.SmokeGlow));
        foreach (var (x, z, w, turn) in ((float, float, float, float)[])[(5.6f, 6.3f, 2.2f, 24), (10.2f, 7.2f, 1.9f, -33), (7.4f, 10.6f, 2.4f, 61), (9.3f, 4.6f, 1.6f, 12)])
            l.Add(new(x - w / 2, 2.6f, z - 0.55f, x + w / 2, 3.3f, z + 0.55f, Sm(Larder.SmokeChips), RotY: turn, Ox: x, Oy: 2.6f, Oz: z));
    }

    /// <summary>Ein flaches Achteck aus vier Quadern um die Mitte des Blocks.</summary>
    private static void PanDisc(List<ModelBox> l, float r, float y0, float y1, int tile)
    {
        float s = 0.4142f * r;
        l.Add(new(8 - r, y0, 8 - s, 8 + r, y1, 8 + s, tile));
        l.Add(new(8 - s, y0, 8 - r, 8 + s, y1, 8 + r, tile));
        l.Add(new(8 - r, y0, 8 - s, 8 + r, y1, 8 + s, tile, RotY: 45, Ox: 8, Oz: 8));
        l.Add(new(8 - r, y0, 8 - s, 8 + r, y1, 8 + s, tile, RotY: -45, Ox: 8, Oz: 8));
    }

    /// <summary>Das Holz, das noch nicht schwelt: Scheite, Stämme oder Torfstücke auf den Spänen, je mehr da ist, desto höher.</summary>
    private static void SmokePanContents(List<ModelBox> l, IReadOnlyList<ItemStack> items)
    {
        if (items.Count == 0 || items[0].IsEmpty) return;
        var wood = items[0];
        PanDisc(l, 5.2f, 1.1f, 2.35f, Sm(Larder.SmokeChips));
        if (wood.Id == ItemIds.PeatPiece)
        {
            int peat = Peat.Tile(Peat.TilePiece);
            for (int i = 0; i < wood.Count && i < 12; i++)
            {
                int layer = i / 3, at = i % 3;
                float y = 2.3f + layer * 1.35f, z = 8 + (at - 1) * 2.5f, turn = (i * 37 % 13 - 6) * 1.1f + layer % 2 * 90;
                l.Add(new(5.2f + i % 2 * 0.4f, y, z - 1.05f, 10.6f + i % 3 * 0.2f, y + 1.3f, z + 1.05f, peat, TopTile: peat, RotY: turn, Ox: 8, Oy: 0, Oz: 8, Dv: i * 0.23f));
            }
            return;
        }
        bool log = wood.Id != ItemIds.Firewood;
        var def = log ? BlockRegistry.Get(wood.Id) : BlockRegistry.Get(BlockIds.Log);
        float r = log ? 1.35f : 0.75f, half = log ? 4.6f : 3.9f;
        int row = log ? 2 : 4;
        for (int i = 0; i < wood.Count && i < 12; i++)
        {
            int layer = i / row, at = i % row;
            float y = 2.3f + r + layer * r * 1.7f, off = (at - (row - 1) / 2f) * r * 2.35f, turn = (i * 37 % 13 - 6) * 1.3f + layer % 2 * 90;
            l.Add(new(8 - half + i % 3 * 0.3f, y - r, 8 + off - r, 8 + half - i % 2 * 0.4f, y + r, 8 + off + r, def.TileSide, def.TileTop, RotY: turn, Ox: 8, Oy: 0, Oz: 8, Grain: 0, Dv: i * 0.23f));
        }
    }

    // ---------------- Am Haken ----------------

    /// <summary>Alles, was am Gestell hängt: je Haken bis zu vier Stücke an Schnüren, ein ganzer Fisch mit der Nase nach oben.</summary>
    private static void SmokeRackContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        var l = new List<ModelBox>();
        float top = RackCord + RackLift(Larder.RackHoldOf(block));
        for (int i = 0; i < items.Count && i < Larder.Hooks; i++)
        {
            if (items[i].IsEmpty) continue;
            var (x, z) = HookAt(i);
            if (Fishes.OfItem(items[i].Id) is { } fish) HangFish(l, fish.Kind, x, top + 0.4f, z, Larder.HangingStage(items[i]));
            else HangPieces(l, items[i], i, x, top, z);
        }
        list.AddRange(StoveTurn(Larder.RackAxis(block), l));
    }

    private static void HangPieces(List<ModelBox> l, ItemStack stack, int hook, float x, float top, float z)
    {
        int cord = DrTile(Prospecting.DrillRope), stage = Larder.HangingStage(stack);
        int count = System.Math.Clamp(stack.Count, 1, Larder.PerHook);
        for (int i = 0; i < count; i++)
        {
            // zwei oben nebeneinander, zwei an längeren Schnüren darunter
            bool low = i >= 2, alone = low ? count == 3 : count == 1;
            float px = x + (alone ? 0 : i % 2 == 0 ? -1.75f : 1.75f), y = low ? top - 5.9f : top - 0.75f;
            var piece = SmokePiece(stack.Id, stage);
            float turn = (hook * 5 + i * 3) % 7 * 7 - 21;
            var turned = piece.Select(b => b with { RotY = b.RotY + turn });
            Place(l, turned, px, y, z, 1);
            if (low) l.Add(new(x + (i - 2.5f) * 0.5f - 0.13f, y + 0.3f, z - 0.13f, x + (i - 2.5f) * 0.5f + 0.13f, top + 0.3f, z + 0.13f, cord));
            float start = low ? x + (i - 2.5f) * 0.5f : x, from = low ? y + 0.4f : top;
            DrillPole(l, px, y - 0.25f, z, start, from + 0.1f, z, 0.14f, cord);
        }
    }

    /// <summary>
    /// Kachel eines Teils auf seiner Stufe: Dünnes (<paramref name="thin"/>) wird früher dunkel als der Kern. <paramref name="looks"/> geht von roh bis
    /// fertig.
    /// </summary>
    private static int SmokeLook(int stage, bool thin, ReadOnlySpan<int> looks)
    {
        const int Last = Larder.SmokeStages - 1;
        int n = looks.Length - 1;
        return looks[System.Math.Min(n, (stage * n + (thin ? Last - 1 : 1)) / Last)];
    }

    /// <summary>Ein Stück am Haken, oben Mitte bei 0, etwa 3,2 breit und 5 hoch.</summary>
    private static List<ModelBox> SmokePiece(ushort id, int stage)
    {
        if (id == ItemIds.Rot) return HangMeat(BlockRegistry.TileRot, BlockRegistry.TileRot, BlockRegistry.TileRot);
        int gold = Sm(Larder.SmokeFillet), amber = Sm(Larder.SmokeFillet + 1);
        int cord = DrTile(Prospecting.DrillRope);
        switch (id)
        {
            case ItemIds.RawPoultry:
            {
                ReadOnlySpan<int> looks = [FoodParts.Tile(FoodParts.RawPoultry), Sm(Larder.SmokeBird), Sm(Larder.SmokeBird + 1)];
                return HangBird(SmokeLook(stage, false, looks), SmokeLook(stage, true, looks), FoodParts.Tile(FoodParts.Bone));
            }
            case ItemIds.RawFillet:
            {
                ReadOnlySpan<int> flesh = [FishTile(FishFlesh), gold, amber], skin = [FishTile(FishSkin), Sm(Larder.SmokeFishSkin), Sm(Larder.SmokeFishSkin + 1)];
                int core = SmokeLook(stage, false, flesh), edge = SmokeLook(stage, true, flesh);
                return
                [
                    new(-1.15f, -4.9f, -0.62f, 1.15f, -0.2f, -0.34f, SmokeLook(stage, false, skin)),
                    new(-0.75f, -5.5f, -0.55f, 0.75f, -4.9f, -0.3f, SmokeLook(stage, true, skin)),
                    new(-1.1f, -4.8f, -0.34f, 1.1f, -0.25f, 0.2f, core),
                    new(-0.85f, -4, 0.2f, 0.85f, -0.7f, 0.55f, core),
                    new(-0.7f, -5.35f, -0.3f, 0.7f, -4.8f, 0.1f, edge),
                ];
            }
            case ItemIds.Cheese:
            {
                ReadOnlySpan<int> looks = [FoodParts.Tile(FoodParts.CheeseRind), Sm(Larder.SmokeRind), Sm(Larder.SmokeRind + 1)];
                int rind = SmokeLook(stage, false, looks), edge = SmokeLook(stage, true, looks);
                // ein kleiner Laib in einem Kreuz aus Schnur
                return
                [
                    new(-1.7f, -3.1f, -0.85f, 1.7f, -1.6f, 0.85f, rind), new(-0.75f, -4.05f, -0.85f, 0.75f, -0.65f, 0.85f, rind),
                    new(-1.3f, -3.65f, -0.8f, 1.3f, -1.05f, 0.8f, edge),
                    new(-0.16f, -4.2f, -1, 0.16f, -0.3f, 1, cord), new(-1.85f, -2.5f, -1, 1.85f, -2.18f, 1, cord),
                ];
            }
            default:
            {
                ReadOnlySpan<int> looks = id == ItemIds.RawMeat
                    ? [Sm(Larder.SmokeRawMeat), Sm(Larder.SmokeMeat), Sm(Larder.SmokeMeat + 1), Sm(Larder.SmokeMeat + 2)]
                    : [Sm(Larder.SmokeMeat), Sm(Larder.SmokeMeat + 1), Sm(Larder.SmokeHamRind)]; // Pökelfleisch: von Anfang an dunkler
                return HangMeat(SmokeLook(stage, false, looks), SmokeLook(stage, true, looks), Sm(stage < 2 ? Larder.SmokeRawRim : stage < 4 ? Larder.SmokeMeat : Larder.SmokeMeat + 1)); // der Fettrand bleibt eine Stufe heller
            }
        }
    }

    private static List<ModelBox> HangMeat(int core, int edge, int fat) =>
    [
        new(-1.3f, -4.4f, -0.8f, 1.2f, -0.6f, 0.8f, core),
        new(-1.6f, -3.8f, -0.65f, -1.3f, -1.3f, 0.65f, edge),
        new(-0.9f, -5, -0.6f, 0.9f, -4.4f, 0.6f, edge),
        new(-0.75f, -0.6f, -0.5f, 0.7f, 0, 0.5f, edge),
        new(-0.8f, -3.9f, 0.8f, 0.7f, -1.4f, 1.05f, core),
        new(1.2f, -4.1f, -0.62f, 1.6f, -0.9f, 0.62f, fat),
    ];

    private static List<ModelBox> HangBird(int core, int edge, int bone)
    {
        List<ModelBox> l =
        [
            new(-1.3f, -4.4f, -1, 1.3f, -1.6f, 1, core),
            new(-1, -4.1f, 1, 1, -2.2f, 1.45f, core), // die Brust
            new(-0.85f, -5, -0.75f, 0.85f, -4.4f, 0.8f, edge),
            new(-1.05f, -1.6f, -0.8f, 1.05f, -1.05f, 0.75f, edge),
        ];
        foreach (int s in (int[])[-1, 1])
        {
            float a = s * 0.4f, b = s * 1.05f;
            l.Add(new(MathF.Min(a, b), -1.3f, -0.35f, MathF.Max(a, b), -0.25f, 0.35f, edge)); // Keulen nach oben, an ihnen hängt er
            l.Add(new(MathF.Min(a, b) + 0.16f, -0.25f, -0.18f, MathF.Max(a, b) - 0.16f, 0.25f, 0.18f, bone));
            l.Add(new(s < 0 ? -1.65f : 1.3f, -3.9f, -0.55f, s < 0 ? -1.3f : 1.65f, -2.1f, 0.5f, edge)); // Flügel
        }
        return l;
    }

    /// <summary>
    /// Ein ganzer Fisch, der Haken durchs Maul. Sein Bild sitzt nach dem Ort auf den Quadern (<see cref="FishPaint"/>), darum werden sie nicht
    /// verschoben, sondern um einen Punkt gedreht, der sie an die richtige Stelle bringt. Zuerst werden die Flossen dunkel, dann der Körper.
    /// </summary>
    private static void HangFish(List<ModelBox> l, FishKind kind, float x, float top, float z, int stage)
    {
        var boxes = FishPaint.Of(kind).Upright();
        float nose = Bounds(boxes).X0 * 16;
        // Nase nach oben: Mitte (8 | 8) des Bilds kommt nach (x | y)
        float y = top - (8 - nose), ox = (x + y) / 2, oy = (y - x) / 2 + 8;
        int light = Sm(Larder.SmokeFishSkin), dark = Sm(Larder.SmokeFishSkin + 1);
        foreach (var b in boxes)
        {
            bool fin = b.TopTile < 0;
            int look = stage >= Larder.SmokeStages - 1 ? dark : stage >= 3 ? fin ? dark : light : stage >= 1 && fin ? light : b.Tile;
            var hung = b with { Tile = look, TopTile = look == b.Tile ? b.TopTile : -1, Z0 = b.Z0 + z - 8, Z1 = b.Z1 + z - 8 };
            if (b.RotX == 0 && b.RotY == 0 && b.RotZ == 0) l.Add(hung with { RotZ = -90, Ox = ox, Oy = oy, Oz = z });
            else
            {
                // die Flossen haben ihren eigenen Drehpunkt: Der wandert mit
                float nx = b.Oy - oy + ox, ny = -(b.Ox - ox) + oy, dx = nx - b.Ox, dy = ny - b.Oy;
                l.Add(hung with { X0 = b.X0 + dx, X1 = b.X1 + dx, Y0 = b.Y0 + dy, Y1 = b.Y1 + dy, RotZ = b.RotZ - 90, Ox = nx, Oy = ny, Oz = b.Oz + z - 8 });
            }
        }
    }

    // ---------------- In der Hand ----------------

    /// <summary>Räucherfleisch: ein langes Stück mit fast schwarzer Kruste, vorn angeschnitten, innen dunkelrot, mit einer Schnur zum Aufhängen.</summary>
    private static List<ModelBox> SmokedMeatForm()
    {
        int bark = Sm(Larder.SmokeMeat + 2), side = Sm(Larder.SmokeMeat + 1), cut = Sm(Larder.SmokeHamCut), fat = Sm(Larder.SmokeFillet), cord = DrTile(Prospecting.DrillRope);
        return
        [
            new(2, 0.4f, 4.6f, 11.6f, 4.4f, 11, bark), new(3, 0, 5.2f, 11.2f, 0.4f, 10.4f, side),
            new(2.8f, 4.4f, 5.4f, 11.5f, 5.2f, 10.4f, bark), new(1.1f, 0.9f, 5.6f, 2, 3.8f, 10, bark),
            new(2.6f, 1, 11, 11.6f, 3.9f, 11.7f, fat), // der Fettrand
            new(11.6f, 0.5f, 4.75f, 12.1f, 4.95f, 10.95f, cut), new(11.55f, 1.1f, 10.95f, 12.05f, 3.8f, 11.55f, fat), // Anschnitt
            new(3.4f, 0.25f, 4.35f, 4, 5.4f, 11.85f, cord), new(3.4f, -0.2f, 5, 4, 0.2f, 10.8f, cord), new(3.42f, 5.15f, 5.2f, 3.98f, 5.45f, 10.6f, cord),
            new(1.4f, 5.4f, 7.7f, 3.8f, 5.75f, 8.1f, cord, RotZ: -12, Ox: 3.8f, Oy: 5.4f, Oz: 7.9f), new(1.4f, 5.5f, 8.3f, 3.8f, 5.85f, 8.7f, cord, RotZ: -20, Ox: 3.8f, Oy: 5.4f, Oz: 8.5f),
        ];
    }

    /// <summary>Räucherschinken: die Keule mit Knochen, dunkle Schwarte mit eingeschnittenen Rauten, vorn der rosige Anschnitt mit Fettrand.</summary>
    private static List<ModelBox> SmokedHamForm()
    {
        int rind = Sm(Larder.SmokeHamRind), cut = Sm(Larder.SmokeHamCut), bone = FoodParts.Tile(FoodParts.Bone), cord = DrTile(Prospecting.DrillRope);
        return
        [
            new(2.6f, 1, 3.4f, 8.4f, 7.6f, 12.6f, rind), new(2.8f, 0, 4.6f, 8, 1, 11.4f, rind), new(2.8f, 7.6f, 4.6f, 8, 8.6f, 11.4f, rind),
            new(8.4f, 1.3f, 4.4f, 10.6f, 7.2f, 11.6f, rind), new(10.6f, 2, 5.5f, 12.4f, 6.4f, 10.5f, rind), new(12.4f, 2.7f, 6.4f, 13.6f, 5.6f, 9.6f, rind),
            new(13.6f, 3.4f, 7.2f, 15.2f, 5, 8.8f, bone), new(15, 3, 6.7f, 16, 4.4f, 8, bone), new(15, 4, 8, 16, 5.4f, 9.2f, bone),
            new(2.1f, 0.9f, 4, 2.65f, 7.7f, 12, cut), new(2.12f, 0.3f, 5, 2.62f, 0.9f, 11, cut), new(2.12f, 7.7f, 5, 2.62f, 8.3f, 11, cut),
            new(1.8f, 3.4f, 7.1f, 2.2f, 5.1f, 8.9f, bone), // der Knochen im Anschnitt
            new(12.6f, 2.4f, 6.1f, 13.2f, 5.9f, 9.9f, cord),
        ];
    }

    private static List<ModelBox> SmokedBirdForm()
    {
        int light = FoodParts.Tile(FoodParts.CookedPoultry), skin = Sm(Larder.SmokeBird), dark = Sm(Larder.SmokeBird + 1);
        return [.. FoodBird(true).Select(b => b with { Tile = b.Tile == light ? skin : b.Tile == FoodParts.Tile(FoodParts.PoultryCrisp) ? dark : b.Tile, EndTile = -1, TopTile = -1 })];
    }

    /// <summary>Räucherfisch: ein goldbraunes Stück mit glänzender Haut darunter, das in Lagen aufblättert, am dicken Ende die Schnur.</summary>
    private static List<ModelBox> SmokedFishForm()
    {
        int gold = Sm(Larder.SmokeFillet), amber = Sm(Larder.SmokeFillet + 1), skin = Sm(Larder.SmokeFishSkin + 1), light = Sm(Larder.SmokeFishSkin), cord = DrTile(Prospecting.DrillRope);
        List<ModelBox> l =
        [
            new(2.4f, 0, 4.6f, 11.4f, 0.8f, 11.4f, skin), new(11.4f, 0, 5.7f, 13.6f, 0.7f, 10.3f, light), new(13.6f, 0, 4.4f, 15, 0.55f, 7.4f, skin), new(13.6f, 0, 8.6f, 15, 0.55f, 11.6f, skin),
            new(2.6f, 0.8f, 4.9f, 9.2f, 2.3f, 11.1f, amber), new(1.7f, 0.5f, 5.8f, 2.6f, 2, 10.2f, amber),
            new(9.2f, 0.8f, 5.5f, 12, 1.9f, 10.5f, amber), new(12, 0.6f, 6.4f, 13.7f, 1.3f, 9.6f, gold),
        ];
        // die Lagen des Fleischs, leicht aufgestellt
        for (int i = 0; i < 4; i++)
        {
            float x = 3.2f + i * 1.75f, in_ = 0.4f + i * 0.25f;
            l.Add(new(x, 2.2f, 5.2f + in_, x + 1.6f, 2.9f, 10.8f - in_, gold, RotZ: 13, Ox: x + 1.6f, Oy: 2.2f, Oz: 8));
        }
        l.Add(new(2.1f, 2, 7.6f, 2.5f, 3.2f, 8.4f, cord));
        l.Add(new(0.2f, 2.9f, 7.75f, 2.4f, 3.25f, 8.1f, cord, RotZ: 16, Ox: 2.4f, Oy: 3, Oz: 8));
        l.Add(new(0.3f, 2.6f, 8.15f, 2.4f, 2.95f, 8.5f, cord, RotZ: 28, Ox: 2.4f, Oy: 3, Oz: 8));
        return l;
    }

    private static List<ModelBox> SmokedCheeseForm()
    {
        int rind = FoodParts.Tile(FoodParts.CheeseRind), cut = FoodParts.Tile(FoodParts.CheeseCut), brown = Sm(Larder.SmokeRind + 1), cord = DrTile(Prospecting.DrillRope);
        List<ModelBox> l = [.. FoodCheeseWheel().Select(b => b with { Tile = b.Tile == rind ? brown : cut, EndTile = -1, TopTile = -1 })];
        l.Add(new(7.1f, -0.15f, 2.45f, 7.7f, 4.75f, 12.75f, cord)); // die Schnur, an der er hing
        l.Add(new(6.6f, 4.7f, 7.3f, 8.2f, 5.2f, 7.9f, cord, RotY: 24, Ox: 7.4f, Oy: 4.7f, Oz: 7.6f));
        return l;
    }
}
