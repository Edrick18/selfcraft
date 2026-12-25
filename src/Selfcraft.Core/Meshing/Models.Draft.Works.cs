using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Schöpfrad: ein hölzernes Speichenrad, an dessen Kranz auf der Ausgussseite Tontöpfe gebunden sind. Es taucht unten ins Wasser, oben kippen die
/// Töpfe in ein Schüttbrett, das vorn aus den Lagerböcken ragt und in die Rinne führt. Gebaut in der X-Y-Ebene um die Nabe, +Z zeigt zum Ausguss,
/// für den Lauf im Gegenuhrzeigersinn; andersherum zeichnet das Spiel es gespiegelt (<see cref="Mirrored"/>).
/// Holzrinne: ein Trog aus Brettern, der sich nach seinen Nachbarn richtet.
/// Pochwerk: eine Nockenwelle hebt drei Stempel mit bronzenen Schuhen, die nacheinander in einen steinernen Trog fallen
/// (<see cref="StampMotion"/>). Lokaler Rahmen: Pixel ab der Mitte der unteren Hälfte, +Z zur Rückseite, X quer, +Y nach oben.
/// </summary>
public static partial class Models
{
    private static int WorkTile(int tile) => Draft.TileOf(Draft.WorksTiles + tile);

    // ---------------- Schöpfrad ----------------

    /// <summary>Mitte eines Schöpftopfs: Abstand von der Nabe und vor der Radmitte (Pixel), und wie weit seine Mündung nach innen neigt (Grad).</summary>
    public const float ScoopPotAt = 20f, ScoopPotOut = 3.9f, ScoopPotTilt = 20f;

    /// <summary>Halbe Länge eines Topfs: so weit liegen Boden und Mündung von seiner Mitte (Pixel).</summary>
    public const float ScoopPotHalf = 3.8f;

    /// <summary>Wasser auf dem Schüttbrett: Höhe über der Nabe, halbe Breite und wo es vorn in die Rinne fällt (Pixel).</summary>
    public const float ScoopTrayAt = 13.5f, ScoopTrayWide = 6f, ScoopLipAt = 12.3f, ScoopLipWide = 3f;

    private static ModelBox[]? _scoopWheel;

    private static ModelBox[] ScoopWheelBoxes => _scoopWheel ??= BuildScoopWheel();

    private static ModelBox[] BuildScoopWheel()
    {
        int wood = BlockRegistry.TileRotorTimber, up = BlockRegistry.TileRotorTimberUp, end = BlockRegistry.TileRotorTimberEnd, wet = WorkTile(Draft.WorksWetWood),
            bronze = WorkTile(Draft.WorksBronze), leather = WorkTile(Draft.WorksLeather);
        var list = new List<ModelBox> { new(-2, -2, -8, 2, 2, 8, BlockRegistry.TileAxle, end) };
        Octagon(list, 4.4f, -6.6f, 5.8f, wood, end, wood); // Nabe mit zwei bronzenen Reifen
        Octagon(list, 4.9f, -6.1f, -4.9f, bronze);
        Octagon(list, 4.9f, 4.1f, 5.3f, bronze);
        const float step = 360f / Draft.ScoopPots;
        for (int k = 0; k < Draft.ScoopPots; k++)
        {
            // Speichen: hinten bis in den Kranz, vorn darüber hinaus, daran hängt der Topf
            list.Add(new ModelBox(-1.2f, 3, -6.1f, 1.2f, 14.5f, -4.7f, up, end).Spun(k * step));
            list.Add(new ModelBox(-1.3f, 3, -1.5f, 1.3f, 23, 0.2f, up, end).Spun(k * step));
            // Kranz aus zweimal acht Felgen, jede zweite eine Spur dünner, damit man die Fugen sieht; auf jeder Speiche eine bronzene Lasche
            for (int half = 0; half < 2; half++)
            {
                float inset = half * 0.14f, chord = 3.15f;
                list.Add(new ModelBox(-chord, 13 + inset, -5.2f, chord, 16.4f - inset, -1.2f, wet, wet, TopTile: wet).Spun((k + (half + 0.5f) / 2) * step));
            }
            list.Add(new ModelBox(-1, 12.7f, -5.4f, 1, 16.7f, -1.7f, bronze).Spun(k * step));
            Pot(list, k * step, leather);
        }
        return [.. list];
    }

    /// <summary>Ein Topf aus gebranntem Ton: bauchig, mit engem Hals und Lippe; ein Lederriemen bindet ihn an seine Speiche.</summary>
    private static void Pot(List<ModelBox> list, float spin, int leather)
    {
        int clay = WorkTile(Draft.WorksClay), dark = WorkTile(Draft.WorksClayDark);
        var (sin, cos) = SinCos(ScoopPotTilt);
        // Scheibe des Topfs zwischen a und b entlang seiner Achse (zur Mündung hin), Halbmesser r, als Kreuz aus zwei Quadern
        void Slice(float a, float b, float r, int tile, int end = -1)
        {
            float s = (a + b) / 2, cx = -cos * s, cy = ScoopPotAt - sin * s, narrow = r * 0.6f;
            list.Add(Tilted(cx, cy, (b - a) / 2, r, ScoopPotOut - narrow, ScoopPotOut + narrow, ScoopPotTilt, spin, tile, end));
            list.Add(Tilted(cx, cy, (b - a) / 2 - 0.04f, narrow, ScoopPotOut - r, ScoopPotOut + r, ScoopPotTilt, spin, tile, end));
        }
        Slice(-ScoopPotHalf, -2.9f, 1.8f, clay);
        Slice(-2.9f, -1.6f, 2.7f, clay);
        Slice(-1.6f, 0.9f, 3.2f, clay);
        Slice(0.9f, 1.9f, 2.5f, clay);
        Slice(1.9f, 2.9f, 1.5f, clay);
        Slice(2.9f, ScoopPotHalf, 2.1f, clay);
        list.Add(Tilted(-cos * ScoopPotHalf, ScoopPotAt - sin * ScoopPotHalf, 0.12f, 1.2f, ScoopPotOut - 1.2f, ScoopPotOut + 1.2f, ScoopPotTilt, spin, dark)); // die Öffnung
        // Riemen um den Bauch und hinter der Speiche herum
        list.Add(Tilted(cos * 0.35f, ScoopPotAt + sin * 0.35f, 0.55f, 3.4f, -1.8f, ScoopPotOut + 2.1f, ScoopPotTilt, spin, leather));
        list.Add(Tilted(cos * 0.35f, ScoopPotAt + sin * 0.35f, 0.5f, 2.1f, ScoopPotOut, ScoopPotOut + 3.4f, ScoopPotTilt, spin, leather));
    }

    private static readonly Dictionary<int, IReadOnlyList<ModelBox>> ScoopFrameCache = new();

    /// <summary>
    /// Was am Schöpfrad stillsteht: Lagerböcke wie beim Wasserrad, aber mit Bronze beschlagen, <paramref name="legs"/> Pixel hoch (0 ohne Grund),
    /// und auf der Ausgussseite zwei Pfosten mit dem Schüttbrett.
    /// </summary>
    public static IReadOnlyList<ModelBox> ScoopFrame(int legs)
    {
        lock (Lock)
        {
            if (ScoopFrameCache.TryGetValue(legs, out var cached)) return cached;
        }
        int up = BlockRegistry.TileRotorTimberUp, end = BlockRegistry.TileRotorTimberEnd, wet = WorkTile(Draft.WorksWetWood), bronze = WorkTile(Draft.WorksBronze);
        var list = new List<ModelBox>(WheelFrame(legs).Select(b => b.Tile == BlockRegistry.TileRotorWrought ? b with { Tile = bronze } : b));
        float floor = ScoopTrayAt - 0.7f, wall = ScoopTrayAt + 1.2f, wide = ScoopTrayWide;
        foreach (float side in BothSides)
        {
            list.Add(Upright(side * 4.9f, 1, 7.6f, 0.9f, floor - 0.8f, 0.55f)); // Pfosten vom Lagerholz zum Schüttbrett
            float x0 = side * wide, x1 = side * (wide + 0.8f);
            list.Add(new ModelBox(MathF.Min(x0, x1), floor - 0.6f, 0.7f, MathF.Max(x0, x1), wall, 8.4f, wet, end)); // Wangen
            const float lip = ScoopLipWide;
            list.Add(new ModelBox(MathF.Min(side * lip, side * (lip + 0.7f)), floor - 0.6f, 8.4f, MathF.Max(side * lip, side * (lip + 0.7f)), wall - 0.5f, ScoopLipAt, wet, end)); // Auslauf
            list.Add(new ModelBox(MathF.Min(side * lip, x1), floor - 0.6f, 7.7f, MathF.Max(side * lip, x1), wall - 0.1f, 8.45f, wet, end)); // vorn läuft es zur Mitte zusammen
        }
        list.Add(new ModelBox(-wide, floor - 0.7f, 0.8f, wide, floor, 8.2f, wet, end)); // Boden
        list.Add(new ModelBox(-wide, floor - 0.6f, 0.6f, wide, floor + 0.9f, 1.1f, wet, end)); // niedrige Rückwand
        list.Add(new ModelBox(-ScoopLipWide - 0.1f, floor - 0.75f, 8, ScoopLipWide + 0.1f, floor - 0.05f, ScoopLipAt + 0.1f, wet, end, Grain: 2));
        list.Add(new ModelBox(-6.4f, floor - 1.7f, 7.5f, 6.4f, floor - 0.65f, 8.9f, up, end)); // Querholz auf den Pfosten
        var built = Separate(list);
        lock (Lock) ScoopFrameCache[legs] = built;
        return built;

        ModelBox Upright(float x, float y0, float z, float half, float y1, float deep) => new(x - half, y0, z - deep + 0.6f, x + half, y1, z + deep + 0.6f, up, end);
    }

    // ---------------- Holzrinne ----------------

    /// <summary>Höhe der Wasserfläche in der Rinne (Pixel über ihrem Boden) und halbe Breite der Mulde.</summary>
    public const float FlumeWaterAt = 3.9f, FlumeHalf = 3.9f;

    /// <summary>Ist die Rinne zu dieser Seite offen (Richtungen wie <see cref="PowerNet.Dirs"/>)? Zu einem Kupferrohr hin bleibt die Wand stehen.</summary>
    public static bool FlumeOpen(int mask, int side) => (mask >> side & 1) != 0 && (mask >> (side + 6) & 1) == 0;

    /// <summary>
    /// Trog aus Brettern. <paramref name="mask"/>: Verbindungen wie bei den Rohren (Bits 0–5), dazu aus <see cref="Draft.FlumeLook"/> ab Bit 6 die
    /// Kupferrohre und ab Bit 12 die Seite, von der ein Schöpfrad hineingießt. Zu den Nachbarn ist er offen, sonst steht dort ein Brett.
    /// </summary>
    private static List<ModelBox> FlumeForm(int mask)
    {
        int wood = BlockRegistry.TileRotorTimber, end = BlockRegistry.TileRotorTimberEnd, wet = WorkTile(Draft.WorksWetWood), bronze = WorkTile(Draft.WorksBronze),
            copper = BlockRegistry.TileWaterPipe;
        const float lo = 8 - FlumeHalf, hi = 8 + FlumeHalf, board = 1.3f, top = 6.4f, under = 0.7f, floor = 2.1f;
        var list = new List<ModelBox>();
        bool alone = !FlumeOpen(mask, 0) && !FlumeOpen(mask, 1) && !FlumeOpen(mask, 4) && !FlumeOpen(mask, 5);
        int grain = (FlumeOpen(mask, 4) || FlumeOpen(mask, 5)) && !FlumeOpen(mask, 0) && !FlumeOpen(mask, 1) ? 2 : 0;
        // Boden, mit einem Loch über einer Rinne darunter
        if (FlumeOpen(mask, 3))
        {
            list.Add(new ModelBox(lo, under, lo, hi, floor, 6, wet, Grain: grain));
            list.Add(new ModelBox(lo, under, 10, hi, floor, hi, wet, Grain: grain));
            list.Add(new ModelBox(lo, under, 6, 6, floor, 10, wet, Grain: grain));
            list.Add(new ModelBox(10, under, 6, hi, floor, 10, wet, Grain: grain));
        }
        else list.Add(new ModelBox(lo, under, lo, hi, floor, hi, wet, Grain: grain));
        foreach (int d in (int[])[0, 1, 4, 5])
        {
            var side = new List<ModelBox>(); // gebaut nach +Z
            bool scoop = (mask >> (d + 12) & 1) != 0;
            if (FlumeOpen(mask, d) || alone && d < 2)
            {
                float far = alone ? 14.4f : 16;
                side.Add(new ModelBox(lo, under, hi, hi, floor, far, wet, end, Grain: 2));
                foreach (float x in (float[])[lo - board, hi]) side.Add(new ModelBox(x, under, hi, x + board, top, far, wood, end, Grain: 2));
                // Leiste unter dem Trog und zwei Pflöcke, die die Wände halten
                side.Add(new ModelBox(lo - board - 0.8f, 0, 13, hi + board + 0.8f, 0.75f, 14.2f, wood, end, Grain: 0));
                foreach (float x in (float[])[lo - board - 0.7f, hi + board - 0.02f]) side.Add(new ModelBox(x, 0.6f, 13.1f, x + 0.72f, top - 1, 14.1f, wood, end, Grain: 1));
                if (alone) side.Add(new ModelBox(lo - 0.02f, under + 0.1f, far - board, hi + 0.02f, top - 0.5f, far - 0.1f, wood, end, Grain: 0)); // Stirnbrett
            }
            else
            {
                // geschlossene Seite; wo das Schöpfrad hineingießt, ist das Brett niedrig
                side.Add(new ModelBox(lo, under, hi, hi, scoop ? 4 : top - 0.15f, hi + board - 0.05f, wood, end, Grain: 0));
            }
            if ((mask >> (d + 6) & 1) != 0) // Kasten aus Kupferblech, der Rinne und Rohr verbindet
            {
                side.Add(new ModelBox(5.6f, 2.2f, hi + board - 0.3f, 10.4f, 10.4f, 15.2f, copper));
                side.Add(new ModelBox(5, 5, 14.8f, 11, 11, 16, bronze));
            }
            foreach (var part in side)
            {
                var b = part;
                if (d < 2) b = b with { X0 = b.Z0, X1 = b.Z1, Z0 = b.X0, Z1 = b.X1, Grain = b.Grain switch { 0 => 2, 2 => 0, var g => g } };
                if ((d & 1) == 1) b = d < 2 ? b with { X0 = 16 - b.X1, X1 = 16 - b.X0 } : b with { Z0 = 16 - b.Z1, Z1 = 16 - b.Z0 };
                list.Add(b);
            }
        }
        // Eckpfosten halten die Wände, wo zwei zusammenstoßen
        foreach (float x in (float[])[lo - board, hi])
            foreach (float z in (float[])[lo - board, hi])
                list.Add(new ModelBox(x - 0.1f, 0.2f, z - 0.1f, x + board + 0.1f, top + 0.35f, z + board + 0.1f, wood, end, TopTile: end, Grain: 1));
        if (FlumeOpen(mask, 2)) // von oben fällt es zwischen vier Latten herunter, je zwei Leisten halten sie
        {
            foreach (float x in (float[])[lo + 0.1f, hi - 1.3f])
            {
                foreach (float z in (float[])[lo + 0.1f, hi - 1.3f]) list.Add(new ModelBox(x, floor, z, x + 1.2f, 16.6f, z + 1.2f, wood, end, Grain: 1));
                foreach (float y in (float[])[8, 12.8f]) list.Add(new ModelBox(x + 0.15f, y, lo + 1.2f, x + 1.05f, y + 1.3f, hi - 1.2f, wood, end, Grain: 2));
            }
        }
        if ((mask >> 8 & 1) != 0) // Rohr von oben: ein Stutzen über dem Trog
        {
            list.Add(new ModelBox(6.2f, 8, 6.2f, 9.8f, 16, 9.8f, copper));
            list.Add(new ModelBox(5.4f, 7.4f, 5.4f, 10.6f, 8.6f, 10.6f, bronze));
        }
        if ((mask >> 9 & 1) != 0) list.Add(new ModelBox(5.4f, 0, 5.4f, 10.6f, 1, 10.6f, bronze)); // Rohr nach unten
        return list;
    }

    // ---------------- Pochwerk ----------------

    /// <summary>Mitte des Stempels quer zum Block, und wie dick Stiel und Schuh sind (Pixel).</summary>
    public static float StampX(int stamp) => (stamp - 1) * 3.6f;

    /// <summary>Unterkante der Schuhe in Ruhe, und die Oberkante des Erzes im Trog (Pixel ab der Mitte der unteren Hälfte).</summary>
    public const float StampShoeAt = -5.6f;

    private static List<ModelBox> StampFixed()
    {
        int wood = BlockRegistry.TileRotorTimber, up = WorkTile(Draft.WorksPost), end = BlockRegistry.TileRotorTimberEnd, stone = BlockRegistry.TileRotorFooting,
            bronze = WorkTile(Draft.WorksBronze), leather = WorkTile(Draft.WorksLeather);
        var list = new List<ModelBox>
        {
            // Trog aus einem Steinblock, vorn etwas höher; drin hartgestampftes Erz
            new(-5.6f, -8, -8, 5.6f, -6.6f, -1.9f, stone),
            new(-5.6f, -6.6f, -8, 5.6f, -4.2f, -7.1f, stone),
            new(-5.6f, -6.6f, -2.9f, 5.6f, -4.7f, -1.9f, stone),
            new(-5.6f, -8, -1.9f, 5.6f, -7.2f, 7.4f, wood, end), // Bohlen unter der Welle
        };
        foreach (float side in BothSides)
        {
            ModelBox S(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int ends = -1) =>
                new(MathF.Min(side * x0, side * x1), y0, z0, MathF.Max(side * x0, side * x1), y1, z1, tile, ends);
            list.Add(S(5.4f, -8, -8, 8, -5.6f, 8, wood, end)); // Schwellen
            list.Add(S(5.5f, -5.6f, -7.7f, 7.9f, 8, -3.9f, up, end)); // vordere Säulen, tragen die Führung
            list.Add(S(5.6f, -5.6f, -2.4f, 7.9f, -1.7f, 2.4f, wood, end)); // Lager der Welle
            list.Add(S(5.5f, -1.8f, -3, 8, 1.2f, -1.7f, wood, end));
            list.Add(S(5.5f, -1.8f, 1.7f, 8, 1.2f, 3, wood, end));
            list.Add(S(5.6f, 1.7f, -2.6f, 7.9f, 2.7f, 2.6f, leather)); // mit Fett getränktes Leder, darauf der bronzene Deckel
            list.Add(S(5.4f, 2.6f, -2.9f, 8, 3.5f, 2.9f, bronze));
            // Strebe von der Schwelle hinten zur Säule
            list.Add(S(5.8f, -6.4f, 5.2f, 7.6f, 8.4f, 7.2f, up, end) with { RotX = -38, Ox = 0, Oy = -6.4f, Oz = 6.2f });
        }
        return list;
    }

    /// <summary>Der obere Teil: Säulen und zwei Paar Führungsbalken, zwischen denen die Stempel gleiten.</summary>
    private static List<ModelBox> StampHead()
    {
        int wood = BlockRegistry.TileRotorTimber, up = WorkTile(Draft.WorksPost), end = BlockRegistry.TileRotorTimberEnd, bronze = WorkTile(Draft.WorksBronze);
        var list = new List<ModelBox>();
        foreach (float side in BothSides)
        {
            float x0 = MathF.Min(side * 5.5f, side * 7.9f), x1 = MathF.Max(side * 5.5f, side * 7.9f);
            list.Add(new ModelBox(x0, 8, -7.7f, x1, 18.6f, -3.9f, up, end));
            list.Add(new ModelBox(x0 - 0.15f, 18.6f, -7.9f, x1 + 0.15f, 19.4f, -3.7f, bronze));
        }
        foreach (float y in (float[])[8.2f, 14.6f])
        {
            list.Add(new ModelBox(-7.4f, y, -8, 7.4f, y + 2.2f, -6.9f, wood, end));
            list.Add(new ModelBox(-7.4f, y, -4.3f, 7.4f, y + 2.2f, -3, wood, end));
            foreach (float side in BothSides) list.Add(new ModelBox(side * 6.7f - 0.6f, y + 0.5f, -8.05f, side * 6.7f + 0.6f, y + 1.7f, -2.9f, bronze)); // Nägel
        }
        return list;
    }

    /// <summary>Welle quer durch den Block (dreht mit dem Netz); die Nocken darauf zeichnet <see cref="StampDriven"/>, sie drehen immer hebend.</summary>
    private static IReadOnlyList<SpinPart> StampSpin(ushort id) =>
        [new SpinPart([new ModelBox(-1.6f, -1.6f, -8, 1.6f, 1.6f, 8, BlockRegistry.TileAxle, BlockRegistry.TileRotorTimberEnd)], PowerNet.HammerShaftDir(id))];

    private static IReadOnlyList<DrivenPart> StampDriven(ushort id)
    {
        int up = WorkTile(Draft.WorksBeech), wood = BlockRegistry.TileRotorTimber, end = BlockRegistry.TileRotorTimberEnd, bronze = WorkTile(Draft.WorksBronze),
            butt = WorkTile(Draft.WorksButt), leather = WorkTile(Draft.WorksLeather);
        int dir = PowerNet.FacingDir(Facings.Of(id));
        var drum = new List<ModelBox>();
        for (int k = 0; k < 4; k++) drum.Add(new ModelBox(-5.2f, -2.2f, -0.91f, 5.2f, 2.2f, 0.91f, wood, end, RotX: k * 45));
        foreach (float side in BothSides)
            for (int k = 0; k < 2; k++) drum.Add(new ModelBox(side * 4.8f - 0.35f, -2.05f, -2.05f, side * 4.8f + 0.35f, 2.05f, 2.05f, bronze, RotX: k * 45));
        for (int s = 0; s < StampMotion.Stamps; s++)
            for (int cam = 0; cam < StampMotion.Cams; cam++)
                drum.Add(new ModelBox(StampX(s) - 1.1f, -StampMotion.CamHalf, -StampMotion.CamReach, StampX(s) + 1.1f, StampMotion.CamHalf, -1.4f, up, end,
                    RotX: StampMotion.CamAngle(s, cam)));
        var parts = new List<DrivenPart> { new(drum, dir, DriveKind.Spin, (1, 0, 0), (0, 0, 0)) };
        for (int s = 0; s < StampMotion.Stamps; s++)
        {
            float x = StampX(s), tappet = StampMotion.Rest;
            ModelBox[] stamp =
            [
                new(x - 1.35f, StampShoeAt + 2.4f, -6.7f, x + 1.35f, 16.2f, -4.6f, up, butt, TopTile: butt), // Stiel
                new(x - 1.6f, StampShoeAt, -6.95f, x + 1.6f, StampShoeAt + 2.5f, -4.35f, bronze), // Schuh
                new(x - 1.5f, 15.1f, -6.85f, x + 1.5f, 15.8f, -4.45f, leather), // Riemen, damit das Holz oben nicht reißt
                new(x - 1.05f, tappet, -StampMotion.TappetTo - 0.3f, x + 1.05f, tappet + 1.7f, -StampMotion.TappetFrom, wood, end), // Daumen
                new(x - 1.15f, tappet - 0.02f, -StampMotion.TappetTo + 0.2f, x + 1.15f, tappet + 0.35f, -StampMotion.TappetFrom - 0.1f, bronze), // mit Bronze beschlagen
            ];
            parts.Add(new DrivenPart(stamp, dir, DriveKind.Stamp, (0, 1, 0), (0, 0, 0), Phase: s));
        }
        return parts;
    }

    /// <summary>Liegt etwas im Trog, ist sein Boden mit Grus bedeckt; die Brocken unter den Stempeln zeichnet das Spiel (WorksRenderer).</summary>
    private static void StampContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count == 0 || items.All(i => i.IsEmpty)) return;
        int rubble = WorkTile(Draft.WorksRubble), dir = PowerNet.FacingDir(Facings.Of(block));
        list.Add(Lay(new ModelBox(-5.55f, -6.7f, -7.15f, 5.55f, StampShoeAt - 0.15f, -2.85f, rubble), dir));
        list.Add(Lay(new ModelBox(-5.5f, -6.7f, -3.9f, 5.5f, StampShoeAt + 0.35f, -2.88f, rubble), dir)); // hinten häuft es sich
    }

    // ---------------- Formen für Block und Hand ----------------

    /// <summary>Was sich mit der Welle dreht: das Schöpfrad, die Nockenwelle des Pochwerks; null für alles andere.</summary>
    private static IReadOnlyList<SpinPart>? DraftWorksSpin(ushort id) =>
        Draft.IsScoop(id) ? [new SpinPart(ScoopWheelBoxes, PowerNet.FacingDir(Facings.Of(id)))] : Draft.IsStampMill(id) ? Draft.IsStampTop(id) ? [] : StampSpin(id) : null;

    private static IReadOnlyList<ModelBox>? DraftWorksBlock(ushort id)
    {
        if (!Draft.IsStampMill(id)) return null;
        int dir = PowerNet.FacingDir(Facings.Of(id));
        return Draft.IsStampTop(id) ? [.. StampHead().Select(b => Lay(b with { Y0 = b.Y0 - 16, Y1 = b.Y1 - 16 }, dir))] : [.. StampFixed().Select(b => Lay(b, dir))];
    }

    private static IReadOnlyList<ModelBox>? DraftWorksItem(ushort id)
    {
        if (Draft.IsScoop(id)) return MfFit([.. ScoopWheelBoxes.Select(b => Lay(b, 4))], 16);
        if (Draft.IsFlume(id)) return Connected(BlockIds.Flume, 0);
        if (!Draft.IsStampMill(id)) return null;
        var whole = new List<ModelBox>([.. StampFixed(), .. StampHead()]);
        foreach (var p in StampSpin(BlockIds.StampMill)) whole.AddRange(p.Boxes.Select(b => b with { X0 = b.Z0, X1 = b.Z1, Z0 = b.X0, Z1 = b.X1 }));
        foreach (var p in StampDriven(BlockIds.StampMill)) whole.AddRange(p.Boxes.Select(b => p.Kind == DriveKind.Stamp && p.Phase == 1 ? b with { Y0 = b.Y0 + 5, Y1 = b.Y1 + 5 } : b));
        return MfFit([.. whole.Select(b => Lay(b, 5))], 16); // der Trog zum Betrachter
    }
}
