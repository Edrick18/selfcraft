using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Zäune und ihrer Tore (Regeln in <see cref="Fences"/> und <see cref="Gates"/>), aus Kacheln, die es schon gibt: gespaltenes Holz und Rinde
/// je Baumart, Bambusrohr, Seil, Bruchstein und Eisen.
///
/// <para><b>Zaun:</b> ein Pfosten und zu jeder verbundenen Seite ein Feld. Gebaut wird das Feld nach +X und dann gespiegelt oder umgelegt
/// (<see cref="Toward"/>); so passen Latten und Stangen an der Blockgrenze in jeder Richtung aneinander.</para>
///
/// <para><b>Tor:</b> gebaut nach Norden mit der Angel links, dann gespiegelt (Angel rechts), aufgeschwungen und gedreht.</para>
/// </summary>
public static partial class Models
{
    // ---------------- Stoffe ----------------

    /// <summary>Teile mit eigener Kachel: Alle diese Kacheln sind senkrecht gemasert und folgen der längsten Seite.</summary>
    private static ModelBox FenceBox(in GatePart p, ModelBox box)
    {
        float w = p.X1 - p.X0, h = p.Y1 - p.Y0, d = p.Z1 - p.Z0;
        // Bei Holzteilen die Holzart, bei Steinteilen das Gestein + 1 (0: die gewöhnliche Trockenmauer des Steinzauns)
        BlockDef Log(int wood) => BlockRegistry.Get(Fences.LogOf(wood));
        (int side, int end) = p.Stuff switch
        {
            GateStuff.Split when p.Wood >= Fences.BoardWoods => (MoreWoods.LathTile(p.Wood - Fences.BoardWoods), -1), // alte Bretter
            GateStuff.Split => (LaidLogs.SplitTileOf(Log(p.Wood).Id), -1),
            GateStuff.Bark => (Log(p.Wood).TileSide, Log(p.Wood).TileTop),
            GateStuff.Cane => (BlockRegistry.TileBrownBambooSide, BlockRegistry.TileBrownBambooTop),
            GateStuff.GreenCane => (BlockRegistry.TileGreenBambooSide, BlockRegistry.TileBrownBambooTop),
            GateStuff.Cord => (BlockRegistry.TileToolCord, -1),
            GateStuff.Weave => (BlockRegistry.TileWattleFence, -1),
            GateStuff.DryStone => (p.Wood == 0 ? BlockRegistry.TileDryStoneWall : Content.StoneWalls.DryTile(p.Wood - 1), -1),
            GateStuff.Rock => (p.Wood == 0 ? BlockRegistry.TileStone : RockTile(p.Wood - 1), -1),
            _ => (p.Wood == 0 ? BlockRegistry.TileLimestone : RockTile(p.Wood - 1), -1),
        };
        // Jedes Stück zeigt eine andere Stelle der Kachel; was über die Blockgrenze weitergeht, hat dieselbe Nummer
        box = box with { Tile = side, EndTile = end, Du = p.Seed * 0.21875f, Dv = p.Seed * 0.40625f };
        if (p.Stuff >= GateStuff.Weave) return box;
        return box with { Grain = h >= w && h >= d ? -1 : w >= d ? ModelBox.TurnedX : 1 };

        static int RockTile(int rock) => BlockRegistry.Get(Content.StoneWalls.Kinds[rock]).TileSide;
    }

    /// <summary>Rundes Holz oder Rohr, senkrecht: zwei um 45° verdrehte Kästen.</summary>
    private static void Round(List<GatePart> parts, GateStuff stuff, float x, float z, float r, float y0, float y1, int wood = 0, int seed = 0)
    {
        parts.Add(new(stuff, x - r, y0, z - r, x + r, y1, z + r, Wood: wood, Seed: seed));
        parts.Add(new(stuff, x - r, y0, z - r, x + r, y1 - 0.12f, z + r, Ox: x, Oz: z, RotY: 45, Wood: wood, Seed: seed));
    }

    /// <summary>Dasselbe liegend, längs X.</summary>
    private static void Lying(List<GatePart> parts, GateStuff stuff, float x0, float x1, float y, float z, float r, int seed = 0)
    {
        parts.Add(new(stuff, x0, y - r, z - r, x1, y + r, z + r, Seed: seed));
        parts.Add(new(stuff, x0, y - r, z - r, x1, y + r, z + r, RotX: 45, Oy: y, Oz: z, Seed: seed));
    }

    // ---------------- Zaun ----------------

    /// <summary>
    /// Ein Zaun nach seinen Nachbarn. <paramref name="mask"/>: ein Bit je Seite wie in <see cref="Connected"/>, darüber die Spielart (<see cref="Fences.LookAt"/>).
    /// </summary>
    private static ModelBox[] FenceForm(ushort id, int mask)
    {
        int wood = Fences.WoodOf(id), look = mask >> 6 & Fences.Looks - 1;
        bool above = (mask & 4) != 0;
        var parts = new List<GatePart>();
        var kind = Fences.KindOf(id);
        if (kind >= FenceKind.Wire) return PastureForm(id, mask); // Content/Animals/Pasture
        if (kind == FenceKind.Grave) return GraveFenceForm(id, mask);
        if (kind == FenceKind.Stone) return id == BlockIds.CoralFence
            ? [.. StoneFenceForm(mask, look, above, -1).Select(b => b with { Tile = Nature.Tile(Nature.TileCobble), EndTile = -1 })]
            : StoneFenceForm(mask, look, above, Content.StoneWalls.FenceRock(id));
        FencePost(parts, kind, wood, look, above);
        foreach (int side in (ReadOnlySpan<int>)[0, 1, 4, 5])
            if ((mask & 1 << side) != 0)
            {
                var arm = new List<GatePart>();
                FenceArm(arm, kind, wood, look * 4 + (side < 2 ? side : side - 2));
                parts.AddRange(arm.Select(p => Toward(side, p)));
            }
        return [.. parts.Select(Finish)];
    }

    /// <summary><paramref name="rock"/>: Gestein des Zauns (Stelle in <see cref="Content.StoneWalls.Kinds"/>), −1 der gewöhnliche.</summary>
    private static ModelBox[] StoneFenceForm(int mask, int look, bool above, int rock)
    {
        var alongX = new List<GatePart>();
        var alongZ = new List<GatePart>();
        // Die Mitte zeigt ihre vorstehenden Steine zur Seite des Felds
        StoneRun((mask & 0b11) == 0 && (mask & 0b110000) != 0 ? alongZ : alongX, 4, 12, look, above, rock);
        for (int side = 0; side < 6; side++)
            if (side / 2 != 1 && (mask & 1 << side) != 0)
                StoneRun(side < 2 ? alongX : alongZ, (side & 1) == 0 ? 12 : 0, (side & 1) == 0 ? 16 : 4, look * 3 + side, above, rock);
        return [.. alongX.Concat(alongZ.Select(Swap)).Select(p => Finish(p with { Wood = rock + 1 }))];
    }

    /// <summary>Ein Feld nach +X in eine andere Richtung: gespiegelt nach −X, X und Z vertauscht nach +Z und −Z.</summary>
    private static GatePart Toward(int side, GatePart p)
    {
        if (side is 1 or 5) p = Mirror(p);
        return side < 2 ? p : Swap(p);
    }

    private static GatePart Swap(GatePart p) => p with { X0 = p.Z0, Z0 = p.X0, X1 = p.Z1, Z1 = p.X1, RotX = -p.RotZ, RotY = -p.RotY, RotZ = -p.RotX, Ox = p.Oz, Oz = p.Ox };

    private static GatePart Mirror(GatePart p) => p with { X0 = 16 - p.X1, X1 = 16 - p.X0, RotY = -p.RotY, RotZ = -p.RotZ, Ox = 16 - p.Ox };

    private static void FencePost(List<GatePart> parts, FenceKind kind, int wood, int look, bool above)
    {
        switch (kind)
        {
            case FenceKind.Board:
                SquarePost(parts, 8, 1.6f, wood, above);
                break;
            case FenceKind.Rough:
                Round(parts, GateStuff.Bark, 8, 8, 1.5f, 0, above ? 16 : 15.4f + 0.15f * look, wood, look);
                break;
            case FenceKind.Bamboo:
                Round(parts, GateStuff.Cane, 8, 8, 1.3f, 0, 16);
                break;
            case FenceKind.Iron:
                IronPost(parts, 8, 1, above);
                break;
        }
    }

    /// <summary>Kantiger Pfosten mit einer kleinen Kappe; geht darüber ein Zaun weiter, ohne.</summary>
    private static void SquarePost(List<GatePart> parts, float x, float r, int wood, bool above)
    {
        parts.Add(new(GateStuff.Split, x - r, 0, 8 - r, x + r, above ? 16 : 14.8f, 8 + r, Wood: wood));
        if (above) return;
        // Am Tor steht der Pfosten an der Blockgrenze: Dort hört die Kappe auf, sonst läge sie in der des Tors daneben
        parts.Add(new(GateStuff.Split, MathF.Max(0, x - r - 0.35f), 14.8f, 8 - r - 0.35f, MathF.Min(16, x + r + 0.35f), 15.5f, 8 + r + 0.35f, Wood: wood, Seed: 1));
        parts.Add(new(GateStuff.Split, x - r + 0.5f, 15.5f, 8 - r + 0.5f, x + r - 0.5f, 16, 8 + r - 0.5f, Wood: wood, Seed: 2));
    }

    /// <summary>Vierkantstab mit Kragen, oben eine Spitze.</summary>
    private static void IronPost(List<GatePart> parts, float x, float r, bool above)
    {
        parts.Add(new(GateStuff.Iron, x - r, 0, 8 - r, x + r, above ? 16 : 13.6f, 8 + r));
        if (above) return;
        parts.Add(new(GateStuff.Iron, x - r - 0.4f, 13.6f, 8 - r - 0.4f, x + r + 0.4f, 14.3f, 8 + r + 0.4f));
        parts.Add(new(GateStuff.Iron, x - r + 0.25f, 14.3f, 8 - r + 0.25f, x + r - 0.25f, 15.3f, 8 + r - 0.25f));
        parts.Add(new(GateStuff.Iron, x - 0.3f, 15.3f, 7.7f, x + 0.3f, 16, 8.3f));
    }

    /// <summary>Senkrechter Stab mit Speerspitze.</summary>
    private static void Spear(List<GatePart> parts, float x, float y0, float top)
    {
        parts.Add(new(GateStuff.Iron, x - 0.4f, y0, 7.6f, x + 0.4f, top - 1.7f, 8.4f));
        parts.Add(new(GateStuff.Iron, x - 0.65f, top - 1.7f, 7.7f, x + 0.65f, top - 0.8f, 8.3f));
        parts.Add(new(GateStuff.Iron, x - 0.28f, top - 0.8f, 7.75f, x + 0.28f, top, 8.25f));
    }

    /// <summary>Eine Latte mit abgesetzter Spitze.</summary>
    private static void Picket(List<GatePart> parts, float x, float half, float top, int wood, int seed)
    {
        parts.Add(new(GateStuff.Split, x - half, 1, 7.5f, x + half, top - 0.8f, 8.5f, Wood: wood, Seed: seed));
        parts.Add(new(GateStuff.Split, x - half + 0.55f, top - 0.8f, 7.6f, x + half - 0.55f, top, 8.4f, Wood: wood, Seed: seed));
    }

    /// <summary>Ein halbes Zaunfeld vom Pfosten (x = 8) bis zur Blockgrenze (x = 16).</summary>
    private static void FenceArm(List<GatePart> parts, FenceKind kind, int wood, int seed)
    {
        switch (kind)
        {
            case FenceKind.Board:
                foreach (float y in new[] { 3.4f, 10.6f })
                    parts.Add(new(GateStuff.Split, 9.6f, y, 6.9f, 16, y + 1.6f, 9.1f, Wood: wood, Seed: 3));
                Picket(parts, 11.35f, 1.25f, 13.9f, wood, 4 + seed);
                Picket(parts, 14.45f, 1.25f, 14.4f, wood, 9 + seed);
                break;
            case FenceKind.Rough:
                for (int k = 0; k < 3; k++)
                {
                    // an der Blockgrenze immer gleich hoch, am Pfosten je Stelle etwas höher oder tiefer
                    float mid = k == 0 ? 3.5f : k == 1 ? 8.4f : 13.3f, half = k == 1 ? 0.95f : 0.8f, off = ((seed * 7 + k * 5) % 9 - 4) * 0.17f;
                    float tilt = -MathF.Atan(off / 8) * 180 / MathF.PI, deep = (k == 1 ? 0.65f : 0.8f) - 0.03f * (seed & 1); // im Nachbarblock etwas schmaler: Die Enden überlappen dort
                    parts.Add(new(GateStuff.Split, 8.6f, mid - half, 8 - deep, 16, mid + half, 8 + deep, RotZ: tilt, Ox: 16, Oy: mid, Oz: 8, Wood: wood, Seed: k + 1));
                    if (k != 1) // Rinde auf dem Rücken
                        parts.Add(new(GateStuff.Bark, 8.6f, mid + half, 8.1f - deep, 16, mid + half + 0.35f, 7.9f + deep, RotZ: tilt, Ox: 16, Oy: mid, Oz: 8, Wood: wood, Seed: k));
                }
                break;
            case FenceKind.Bamboo:
                for (int k = 0; k < 3; k++) Round(parts, GateStuff.GreenCane, 11 + k * 2, 8, 0.7f, 0.6f, k == 0 ? 14.8f : k == 1 ? 13.9f : 15.2f, seed: k * 3 + 1);
                foreach (float y in new[] { 4.2f, 11.4f })
                {
                    Lying(parts, GateStuff.Cane, 8, 16, y, 9.25f, 0.6f, 5);
                    parts.Add(new(GateStuff.Cord, 12.1f, y - 0.85f, 7.05f, 13.9f, y + 0.85f, 10.1f)); // Seil um Rohr und Querrohr
                    parts.Add(new(GateStuff.Cord, 8, y - 0.85f, 6.5f, 8.9f, y + 0.85f, 10.1f));
                }
                break;
            case FenceKind.Iron:
                foreach (float y in new[] { 2.4f, 11.4f }) parts.Add(new(GateStuff.Iron, 9, y, 7.35f, 16, y + 0.9f, 8.65f));
                for (int k = 0; k < 3; k++) Spear(parts, 11 + k * 2, 1, k == 1 ? 15.6f : 14.9f);
                break;
        }
    }

    /// <summary>Die Steine, die auf der Kachel der Trockenmauer gemalt sind: Rechtecke in ihren 32 × 32 Punkten, von links oben.</summary>
    private static readonly (int X0, int Y0, int X1, int Y1)[] PaintedStones =
    [
        (4, 1, 12, 6), (19, 1, 29, 6), (7, 7, 19, 11), (20, 7, 28, 11), (0, 7, 6, 11), (1, 12, 7, 18), (8, 15, 18, 18), (8, 12, 18, 14), (24, 12, 31, 18),
        (5, 20, 12, 24), (13, 20, 25, 24), (26, 20, 32, 24), (3, 26, 12, 32), (19, 26, 26, 32), (27, 25, 32, 31),
    ];

    /// <summary>
    /// Ein Stück Trockenmauer längs X: ein Kern, aus dem die gemalten Steine je Stelle verschieden weit vorstehen, und obenauf flache Decksteine. Steht noch
    /// eine Mauer darauf, geht sie ohne Decksteine durch.
    /// </summary>
    private static void StoneRun(List<GatePart> parts, float x0, float x1, int seed, bool above, int rock)
    {
        float top = above ? 16 : 12.6f;
        float Rand(int k) => (seed * 37 + k * 53 + 11) % 17 / 17f;
        parts.Add(new(GateStuff.DryStone, x0, 0, 4.85f, x1, top, 11.15f));
        var painted = rock < 0 ? PaintedStones : TextureAtlas.StoneRects(rock); // die Steine, die auf der Kachel gemalt sind
        for (int k = 0; k < painted.Length; k++)
        {
            var (sx0, sy0, sx1, sy1) = painted[k];
            float a = MathF.Max(x0, sx0 / 2f), b = MathF.Min(x1, sx1 / 2f), low = 16 - sy1 / 2f, high = MathF.Min(top, 16 - sy0 / 2f);
            if (!above && high >= top) high = top - 0.15f; // nicht in der Ebene der Oberkante des Kerns
            if (b - a < 1 || high - low < 1) continue;
            parts.Add(new(GateStuff.DryStone, a, low, 4.6f - 0.6f * Rand(k), b, high, 11.4f + 0.6f * Rand(k + 20)));
        }
        if (above) return;
        if (x1 - x0 < 6) // Feld: ein Deckstein bis zur Blockgrenze, der im nächsten Block weitergeht
        {
            parts.Add(new(GateStuff.Rock, x0 == 0 ? 0 : x0 + 0.2f, 12.6f, 4, x1 == 16 ? 16 : x1 - 0.2f, 14.8f, 12));
            return;
        }
        float split = 7 + Rand(1) * 2;
        parts.Add(new(Rand(2) < 0.5f ? GateStuff.Pale : GateStuff.Rock, x0, 12.6f, 4, split - 0.1f, 14.6f + Rand(3) * 1.3f, 12, Seed: seed + 1));
        parts.Add(new(Rand(4) < 0.5f ? GateStuff.Pale : GateStuff.Rock, split + 0.1f, 12.6f, 4.15f, x1, 14.6f + Rand(5) * 1.3f, 11.85f, Seed: seed + 4));
    }

    // ---------------- Tor ----------------

    /// <summary>Um diese Stelle (x, Pixel) schwingt der Flügel eines Zauntors nach Norden mit der Angel links.</summary>
    private const float GatePivot = 2.7f;

    /// <summary>
    /// Zauntor: zwei Pfosten und ein Flügel dazwischen. Offen schwingt er um seinen Pfosten herum; am Ende ragt er ein Stück über den Block hinaus.
    /// Zu einem Doppeltor (<paramref name="pair"/>) gehört an der Schließseite kein Pfosten, dafür reicht der Flügel bis zum anderen.
    /// </summary>
    private static ModelBox[] FenceGateForm(ushort id, bool pair)
    {
        var kind = Fences.KindOf(id);
        int wood = Fences.WoodOf(id);
        List<GatePart> posts = [], leaf = [];
        if (kind >= FenceKind.Wire) (posts, leaf) = PastureGate(id, pair); // Content/Animals/Pasture
        else
        {
            GatePost(posts, kind, 1.3f, wood);
            if (!pair) GatePost(posts, kind, 14.7f, wood);
            GateLeaf(leaf, kind, pair ? 15.85f : 13.1f, wood);
        }
        IEnumerable<GatePart> all = posts.Concat(Gates.IsOpen(id) ? leaf.Select(p => p with
        {
            X0 = GatePivot + p.Z0 - 8, X1 = GatePivot + p.Z1 - 8, Z0 = 8 - (p.X1 - GatePivot), Z1 = 8 - (p.X0 - GatePivot),
            RotX = p.RotZ, RotZ = -p.RotX, Ox = GatePivot + p.Oz - 8, Oz = 8 - (p.Ox - GatePivot),
        }) : leaf);
        if (Gates.HangsRight(id)) all = all.Select(Mirror);
        return [.. all.Select(p => Finish(Turn(Gates.Facing(id), p)))];
    }

    private static void GatePost(List<GatePart> parts, FenceKind kind, float x, int wood)
    {
        switch (kind)
        {
            case FenceKind.Board: SquarePost(parts, x, 1.3f, wood, above: false); break;
            case FenceKind.Rough: Round(parts, GateStuff.Bark, x, 8, 1.25f, 0, 15.7f, wood); break;
            case FenceKind.Bamboo: Round(parts, GateStuff.Cane, x, 8, 1.2f, 0, 16); break;
            case FenceKind.Iron: IronPost(parts, x, 0.9f, above: false); break;
            default: parts.Add(new(GateStuff.Log, x - 1.3f, 0, 6.6f, x + 1.3f, 16, 9.4f)); break;
        }
    }

    /// <summary>Der Flügel von der Angel (x = 2,9) bis <paramref name="end"/>.</summary>
    private static void GateLeaf(List<GatePart> parts, FenceKind kind, float end, int wood)
    {
        const float hinge = 2.9f;
        float middle = (hinge + end) / 2, wide = end - hinge;
        switch (kind)
        {
            case FenceKind.Board:
            {
                foreach (float y in new[] { 2.8f, 10.6f }) parts.Add(new(GateStuff.Split, hinge, y, 6.9f, end, y + 1.6f, 9.1f, Wood: wood, Seed: 3));
                int n = (int)MathF.Round(wide / 2.6f);
                float step = wide / n;
                for (int k = 0; k < n; k++) Picket(parts, hinge + (k + 0.5f) * step, step / 2 - 0.25f, k == 0 || k == n - 1 ? 13.6f : 14.3f, wood, 4 + k * 3);
                Brace(GateStuff.Split, 1.2f, 4.4f, 10.6f);
                foreach (float y in new[] { 3.1f, 10.9f }) parts.Add(new(GateStuff.Iron, 1.6f, y, 6.55f, hinge + 4.2f, y + 1, 6.9f)); // Bänder
                parts.Add(new(GateStuff.Iron, end - 1.6f, 7.6f, 6.9f, MathF.Min(16, end + 0.5f), 8.5f, 7.5f)); // Riegel
                break;
            }
            case FenceKind.Rough:
                foreach (float x in new[] { hinge + 0.75f, end - 0.75f }) parts.Add(new(GateStuff.Split, x - 0.75f, 1.4f, 7.3f, x + 0.75f, 14.9f, 8.7f, Wood: wood, Seed: (int)x));
                for (int k = 0; k < 3; k++)
                {
                    float mid = k == 0 ? 3.5f : k == 1 ? 8.4f : 13.3f, tilt = k == 0 ? 1.6f : k == 1 ? -2.2f : 1.1f;
                    parts.Add(new(GateStuff.Split, hinge + 1, mid - 0.75f, 7.45f, end - 1, mid + 0.75f, 8.55f, RotZ: tilt, Ox: middle, Oy: mid, Oz: 8, Wood: wood, Seed: k + 1));
                }
                Brace(GateStuff.Bark, 1.1f, 3.5f, 13.3f);
                foreach (float y in new[] { 3.4f, 12.6f }) parts.Add(new(GateStuff.Cord, -0.1f, y - 0.7f, 6.5f, hinge + 1.1f, y + 0.7f, 9.5f)); // Seilschlingen als Angeln
                break;
            case FenceKind.Bamboo:
            {
                int n = (int)MathF.Round(wide / 1.75f);
                float step = wide / n;
                for (int k = 0; k < n; k++) Round(parts, GateStuff.GreenCane, hinge + (k + 0.5f) * step, 8, 0.7f, 1.2f, (k & 1) == 0 ? 14.6f : 13.8f, seed: k * 3 + 1);
                foreach (float y in new[] { 4.2f, 11.4f })
                {
                    Lying(parts, GateStuff.Cane, hinge - 0.5f, end, y, 9.25f, 0.6f, 5);
                    foreach (int k in new[] { 0, n / 2, n - 1 })
                    {
                        float x = hinge + (k + 0.5f) * step;
                        parts.Add(new(GateStuff.Cord, x - 0.8f, y - 0.8f, 7.1f, x + 0.8f, y + 0.8f, 10.05f, Seed: k));
                    }
                    parts.Add(new(GateStuff.Cord, -0.1f, y - 0.65f, 6.6f, hinge, y + 0.65f, 9.9f)); // Angel
                }
                break;
            }
            case FenceKind.Iron:
            {
                parts.Add(new(GateStuff.Iron, hinge, 1.4f, 7.4f, hinge + 0.9f, 13, 8.6f)); // Rahmen
                parts.Add(new(GateStuff.Iron, end - 0.9f, 1.4f, 7.4f, end, 13, 8.6f));
                foreach (float y in new[] { 1.4f, 7.4f, 12.1f }) parts.Add(new(GateStuff.Iron, hinge + 0.9f, y, 7.45f, end - 0.9f, y + 0.9f, 8.55f));
                int n = (int)MathF.Round((wide - 1.8f) / 2.1f);
                float step = (wide - 1.8f) / n;
                for (int k = 1; k < n; k++) Spear(parts, hinge + 0.9f + k * step, 1.6f, 14.6f + MathF.Sin(k * MathF.PI / n));
                foreach (float y in new[] { 3.4f, 10.4f }) parts.Add(new(GateStuff.Iron, 1.9f, y, 7.5f, hinge, y + 1.1f, 8.5f)); // Angeln
                parts.Add(new(GateStuff.Plate, end - 2.6f, 7, 7.1f, end - 0.2f, 9.2f, 8.9f)); // Schlosskasten
                break;
            }
            default: // Flechtzauntor: Rahmen aus Stöcken, dazwischen Geflecht wie im Zaun
                foreach (float x in new[] { hinge + 0.6f, end - 0.6f }) parts.Add(new(GateStuff.Log, x - 0.6f, 1, 7.2f, x + 0.6f, 15, 8.8f));
                parts.Add(new(GateStuff.Weave, hinge + 1.2f, 1.8f, 7.35f, end - 1.2f, 13.6f, 8.65f));
                parts.Add(new(GateStuff.Log, hinge + 1.2f, 13.6f, 7.1f, end - 0.2f, 14.5f, 8.9f));
                Brace(GateStuff.Log, 0.9f, 2.4f, 13, 8.6f);
                foreach (float y in new[] { 3.2f, 11.8f }) parts.Add(new(GateStuff.Cord, -0.1f, y - 0.6f, 6.4f, hinge + 1.3f, y + 0.6f, 9.6f)); // Seilschlingen als Angeln
                break;
        }

        // Strebe von unten an der Angel nach oben zur Schließseite
        void Brace(GateStuff stuff, float high, float y0, float y1, float z = 8.5f)
        {
            float run = wide - 1.4f, rise = y1 - y0, length = MathF.Sqrt(run * run + rise * rise) - 0.6f, y = (y0 + y1) / 2;
            parts.Add(new(stuff, middle - length / 2, y - high / 2, z, middle + length / 2, y + high / 2, z + 0.55f, RotZ: MathF.Atan2(rise, run) * 180 / MathF.PI, Ox: middle, Oy: y, Oz: z, Wood: wood, Seed: 6));
        }
    }
}
