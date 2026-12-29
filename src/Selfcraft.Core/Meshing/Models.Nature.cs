using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Gruppe Natur (<see cref="Nature"/>). Was im Wasser steht, baut der Mesher auf dem Weg der Wasserwelt (<see cref="WaterlifeForm"/>), der Rest
/// kommt aus <see cref="NatureForm"/>: je Stelle abgewandelt, Kadaver in vier Richtungen.
/// </summary>
public static partial class Models
{
    private static readonly Dictionary<(ushort, int, bool), IReadOnlyList<ModelBox>?> NatureCache = new();

    /// <summary>Körper eines Naturblocks an Land; <paramref name="end"/>: unter der Flechte hängt keine weitere. Null: ein voller Würfel.</summary>
    public static IReadOnlyList<ModelBox>? NatureForm(ushort id, int variant, bool end = true)
    {
        if (Nature.IsWet(id)) return WaterlifeForm(id, variant, WaterlifeEnd.Free);
        lock (Lock)
        {
            if (NatureCache.TryGetValue((id, variant, end), out var cached)) return cached;
            var raw = NatureBuild(id, variant, end);
            return NatureCache[(id, variant, end)] = raw is null ? null : Separate(raw);
        }
    }

    private static List<ModelBox>? NatureBuild(ushort id, int variant, bool end)
    {
        float U(int part, int k) => (float)Gen.Hashing.Unit(7900 + id, variant, part, k);
        var l = new List<ModelBox>();
        if (Nature.IsDead(id)) ReefBody(l, (ReefForm)(id - BlockIds.DeadCoral0), Nature.DeadTile((ReefForm)(id - BlockIds.DeadCoral0)), U);
        else if (Nature.IsLichen(id)) HangingLichen(l, id == BlockIds.BeardLichen, end, U);
        else if (Nature.IsCarcass(id))
        {
            int kind = (id - BlockIds.DryCarcass0) / 4;
            if (kind < 4) DriedBeast(l, kind); else if (kind == 4) DriedSitter(l); else DriedSleeper(l);
            TurnAll(l, (kind == 4 ? 180 : 0) - 90 * ((id - BlockIds.DryCarcass0) % 4)); // der Rücken zeigt in Blickrichtung, zur Wand
        }
        else if (id == BlockIds.Tule) TuleStand(l, U);
        else if (id == BlockIds.TuleCut) TuleStubble(l, 11, U);
        else if (id == BlockIds.TuleRoot) TuleRoots(l);
        else return null;
        return l;
    }

    /// <summary>
    /// Dreht alles um die senkrechte Blockmitte: Der Drehpunkt jedes Quaders wandert mit, seine Drehung (erst X, dann Y, dann Z, <see cref="Rotate"/>)
    /// und die gemeinsame werden zu einer zusammengefasst.
    /// </summary>
    private static void TurnAll(List<ModelBox> l, float yaw)
    {
        if (yaw == 0) return;
        float t = yaw * MathF.PI / 180, sin = MathF.Sin(t), cos = MathF.Cos(t);
        for (int i = 0; i < l.Count; i++)
        {
            var b = l[i];
            float px = b.Ox - 8, pz = b.Oz - 8, dx = px * cos + pz * sin - px, dz = pz * cos - px * sin - pz;
            l[i] = b with { X0 = b.X0 + dx, X1 = b.X1 + dx, Z0 = b.Z0 + dz, Z1 = b.Z1 + dz, Ox = b.Ox + dx, Oz = b.Oz + dz, RotY = b.RotY + yaw };
            if (b.RotZ == 0) continue; // die Drehung um Y ist die äußerste
            (float X, float Y, float Z) Turned(float x, float y, float z)
            {
                (x, y, z) = Rotate(b, x, y, z, normal: true);
                return (x * cos + z * sin, y, z * cos - x * sin);
            }
            var (ex, ey, ez) = (Turned(1, 0, 0), Turned(0, 1, 0), Turned(0, 0, 1));
            const float deg = 180 / MathF.PI;
            l[i] = l[i] with { RotX = MathF.Atan2(ey.Z, ez.Z) * deg, RotY = MathF.Asin(System.Math.Clamp(-ex.Z, -1, 1)) * deg, RotZ = MathF.Atan2(ex.Y, ex.X) * deg };
        }
    }

    private static ModelBox Post(int tile, float x, float z, float y0, float y1, float wide, float turn = 0, float tilt = 0, int top = -1) =>
        new(x - wide / 2, y0, z - wide / 2, x + wide / 2, y1, z + wide / 2, tile, RotX: tilt, RotY: turn, Ox: x, Oy: y0, Oz: z, TopTile: top, Hide: Buried(y0));

    /// <summary>Im Fach und in der Hand: Fächer mit der Fläche zum Auge, hohe Kräuter als ein Stück. Null: wie der Block.</summary>
    private static IReadOnlyList<ModelBox>? NatureItem(ushort id) =>
        Nature.IsFan(id) ? Separate([new ModelBox(0.5f, 0, 7.5f, 15.5f, 15, 8.5f, BlockRegistry.Get(id).TileSide, RotY: FanTurn, Ox: 8, Oy: 0, Oz: 8, Cross: true)])
        : id == BlockIds.TuleRoot || Nature.Is(id) && Waterlife.IsTall(id) ? NatureForm(id, 1) : null;

    /// <summary>Altes Heu: ein loser Ballen, aus dem ringsum Halme stehen.</summary>
    private static IReadOnlyList<ModelBox> OldHayForm()
    {
        int side = Nature.Tile(Nature.TileHaySide), end = Nature.Tile(Nature.TileHayEnd);
        var l = new List<ModelBox> { new(1, 0, 1, 15, 14, 15, side, TopTile: end) };
        for (int i = 0; i < 14; i++)
        {
            float a = i * 25.7f, x = 8 + 6.6f * MathF.Sin(a), z = 8 + 6.6f * MathF.Cos(a), y = 1 + i * 0.9f;
            l.Add(new ModelBox(x - 0.18f, y, z - 0.18f, x + 0.18f, y + 3.4f, z + 0.18f, side, RotX: 50 + 5 * (i % 5), RotY: a * 180 / MathF.PI, Ox: x, Oy: y, Oz: z));
        }
        return Separate(l);
    }

    /// <summary>Gegenstände der Gruppe, die keine Blöcke sind: abgebrochene Korallenäste und ein Bund Dachstroh.</summary>
    public static IReadOnlyList<ModelBox>? NatureItemForm(ushort id)
    {
        if (!NatureItems.IsPiece(id)) return id == NatureItems.Thatch ? ThatchBundle() : null;
        int tile = NatureItems.TileOf(id);
        var l = new List<ModelBox>
        {
            new(5.6f, 0.4f, 6.4f, 10.4f, 2.6f, 9.8f, tile, RotY: 18, Ox: 8, Oy: 1, Oz: 8), // ein Brocken vom Fuß, daran drei kurze Äste
            new(6.4f, 0, 6.8f, 9.4f, 3.1f, 9.4f, tile, RotY: 62, Ox: 8, Oy: 1, Oz: 8),
        };
        (float X, float Z, float High, float Wide, float Lean, float Turn)[] arms = [(7.6f, 8, 8.6f, 2, 9, 200), (9.2f, 8.2f, 6.4f, 1.7f, 24, 80), (6.6f, 7.8f, 5.8f, 1.6f, 30, 280)];
        for (int i = 0; i < arms.Length; i++)
        {
            var (x, z, high, wide, lean, turn) = arms[i];
            float t = turn * MathF.PI / 180, r = lean * MathF.PI / 180, at = high * 0.55f;
            l.Add(Post(tile, x, z, 1.4f, 1.4f + high, wide, turn, lean));
            l.Add(Post(tile, x, z, 1.4f + high - 0.5f, 1.4f + high + 0.5f, wide * 0.72f, turn, lean) with { Oy = 1.4f });
            float bx = x + MathF.Sin(t) * MathF.Sin(r) * at, bz = z + MathF.Cos(t) * MathF.Sin(r) * at, by = 1.4f + MathF.Cos(r) * at;
            l.Add(Post(tile, bx, bz, by, by + 3, wide * 0.72f, turn + 95 + 40 * i, 42));
            l.Add(Post(tile, bx, bz, by - 1.2f, by + 1.6f, wide * 0.66f, turn - 80, 48) with { Hide = 0 });
        }
        return Separate(l);
    }

    /// <summary>Dachstroh: ein langer, gerade geschnittener Bund runder Halme, zweimal gebunden.</summary>
    private static IReadOnlyList<ModelBox> ThatchBundle()
    {
        int straw = Nature.Tile(Nature.TileThatch), cord = BlockRegistry.TileToolCord;
        var l = new List<ModelBox>();
        for (int i = 0; i < 19; i++)
        {
            float a = i * 2.4f, far = 1.75f * MathF.Sqrt(i / 19f), x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, turn = 90 - a * 180 / MathF.PI;
            l.Add(Post(straw, x, z, 0.3f + i * 5 % 7 * 0.12f, 13.2f + i * 3 % 5 * 0.45f, 0.72f, turn, far * 1.6f) with { Oy = 5 });
        }
        foreach (float y in (ReadOnlySpan<float>)[3.4f, 9])
        {
            l.Add(new ModelBox(5.8f, y, 5.8f, 10.2f, y + 0.8f, 10.2f, cord));
            l.Add(new ModelBox(5.8f, y + 0.02f, 5.8f, 10.2f, y + 0.78f, 10.2f, cord, RotY: 45, Ox: 8, Oy: y, Oz: 8));
        }
        return Separate(l);
    }

    // ---------------- im Wasser ----------------

    /// <summary>Körper der Arten im zweiten Bereich der Wasserwelt (Aufruf in <see cref="WaterlifeForm"/>).</summary>
    private static void NatureShape(List<ModelBox> l, ushort id, int variant, WaterlifeEnd end, Func<int, int, float> u)
    {
        int tile = BlockRegistry.Get(id).TileSide;
        switch (id)
        {
            case BlockIds.SpikedMilfoil: Stems(l, tile, tile + 1, 3, 4.6f, end, u); break;
            case BlockIds.NorthernMilfoil: Stems(l, tile, tile + 1, 2, 5.4f, end, u); break;
            case BlockIds.ParrotFeather: Stems(l, tile, tile + 1, 3, 5.8f, end, u); break;
            case BlockIds.SeaLace: LaceStrings(l, tile, u); break;
            case BlockIds.IrishMoss: Tufts(l, tile, 4, 4.6f, 5, 8.5f, 26, u); break;
            case >= BlockIds.ColouredEelgrass and < BlockIds.ColouredEelgrass + 3: Tufts(l, tile, 3, 5.6f, 11, 17, 12, u); break;
            case var _ when Nature.IsCoral(id): ReefBody(l, Nature.Corals[id - BlockIds.MoreCoral0].Form, tile, u); break;
            case var _ when Nature.IsSponge(id): ReefBody(l, (ReefForm)((int)ReefForm.Lump + (id - BlockIds.MoreSponge0) / 4), tile, u); break;
            case var _ when Nature.IsAnemone(id): Anemone(l, u, tile, tile - Nature.TileArms + Nature.TileFoot); break;
            case var _ when Nature.IsDeadInWater(id): ReefBody(l, (ReefForm)(id - BlockIds.DeadCoralInWater0), tile, u); break;
            case >= BlockIds.ReefCrust0 and < BlockIds.ReefRibbon0: Crust(l, tile, u); break;
            case >= BlockIds.ReefRibbon0 and < BlockIds.ReefFringe0: Ribbon(l, tile, u); break;
            case >= BlockIds.ReefFringe0 and < BlockIds.WaterShroom0: Fringe(l, tile, u); break;
            case >= BlockIds.WaterShroom0 and < BlockIds.GrowthEnd: Shrooms(l, tile, u); break;
            case BlockIds.FanWorms: PlumeWorms(l, tile, 7, 4, 4.5f, 2.3f, u); break;
            case BlockIds.BoneWorms: PlumeWorms(l, tile, 11, 1.2f, 1.8f, 1.5f, u); break;
        }
    }

    /// <summary>Körper einer Koralle oder eines Schwamms, lebend wie tot.</summary>
    private static void ReefBody(List<ModelBox> l, ReefForm form, int tile, Func<int, int, float> u)
    {
        switch (form)
        {
            case ReefForm.Table: Table(l, tile, u); break;
            case ReefForm.Tube: Organ(l, tile, u); break;
            case ReefForm.Shrub: Shrub(l, tile, u); break;
            case ReefForm.Lump: Lumps(l, tile, u); break;
            case ReefForm.Smooth: Fingers(l, tile, u); break;
            case ReefForm.Vase: Cups(l, tile, u); break;
            default: Coral(l, (CoralForm)(int)form, tile, u); break;
        }
    }

    private static int PoreTile => Waterlife.Tile(Waterlife.TileSpongeInside);

    /// <summary>Röhrenkoralle: enge Röhren wie Orgelpfeifen, jede mit dunkler Öffnung, in der Mitte am höchsten.</summary>
    private static void Organ(List<ModelBox> l, int tile, Func<int, int, float> u)
    {
        for (int i = 0; i < 11; i++)
        {
            float a = i * 2.4f + u(9, 0) * 6, far = 5.6f * MathF.Sqrt(i / 11f), x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far;
            float wide = 2 + 0.7f * u(i, 0), high = 12.5f - far * 1.1f + 2.4f * u(i, 1) - 1.2f, lean = far * 1.5f, turn = 90 - a * 180 / MathF.PI;
            l.Add(Post(tile, x, z, -0.3f, high, wide, turn, lean));
            l.Add(Post(tile, x, z, high - 1.3f, high - 0.5f, wide * 1.22f, turn) with { RotX = lean, Oy = -0.3f }); // der Wulst unter der Öffnung
            l.Add(Post(PoreTile, x, z, high - 1, high + 0.06f, wide * 0.56f, turn) with { RotX = lean, Oy = -0.3f, Hide = OnlyTop });
        }
    }

    /// <summary>Strauchkoralle: ein runder Busch dünner Äste, jeder gabelt sich zweimal.</summary>
    private static void Shrub(List<ModelBox> l, int tile, Func<int, int, float> u)
    {
        l.Add(Post(tile, 8, 8, -0.3f, 1.5f, 5, u(9, 0) * 90));
        for (int i = 0; i < 7; i++)
        {
            float turn = i * 360f / 6 + 34 * u(i, 0), a = turn * MathF.PI / 180, lean = i == 6 ? 4 : 20 + 24 * u(i, 1), tilt = lean * MathF.PI / 180, high = 6 + 2.4f * u(i, 2);
            float x = 8 + MathF.Sin(a), z = 8 + MathF.Cos(a);
            l.Add(Post(tile, x, z, 0, high, 1.35f, turn, lean));
            for (int k = 0; k < 3; k++)
            {
                float at = high * (0.5f + 0.24f * k), bx = x + MathF.Sin(a) * MathF.Sin(tilt) * at, bz = z + MathF.Cos(a) * MathF.Sin(tilt) * at, by = MathF.Cos(tilt) * at;
                l.Add(Post(tile, bx, bz, by, by + 4.4f - 0.5f * k + 1.6f * u(i, 3 + k), 0.95f - 0.1f * k, turn + (k - 1) * 82 + 30 * u(i, 6 + k), k == 1 ? lean * 0.5f : 26) with { Hide = 2 });
            }
        }
    }

    /// <summary>Knollenschwamm: runde Polster, eng aneinander.</summary>
    private static void Lumps(List<ModelBox> l, int tile, Func<int, int, float> u)
    {
        int count = 3 + (int)(u(9, 0) * 2.9f);
        for (int i = 0; i < count; i++)
        {
            float a = i * MathF.Tau / count + u(9, 1) * 6, far = i == 0 ? 1.2f : 3.6f, x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, size = i == 0 ? 6.6f : 3.8f + 2 * u(i, 0);
            float high = size * (0.95f + 0.3f * u(i, 1)), turn = u(i, 2) * 90 + i * 7; // sonst liegen zwei Seiten in einer Ebene und flimmern
            l.Add(Post(tile, x, z, -0.4f, high * 0.8f, size, turn));
            l.Add(Post(tile, x, z, -0.4f, high * 0.72f, size, turn + 45));
            l.Add(Post(tile, x, z, high * 0.3f, high, size * 0.7f, turn + 22));
            l.Add(Post(PoreTile, x, z, high - 1, high + 0.05f, 1, turn + 22) with { Hide = OnlyTop });
        }
    }

    /// <summary>Glattschwamm: glatte Finger mit runden Kuppen.</summary>
    private static void Fingers(List<ModelBox> l, int tile, Func<int, int, float> u)
    {
        int count = 4 + (int)(u(9, 0) * 2.9f);
        for (int i = 0; i < count; i++)
        {
            float a = i * 2.4f + u(9, 1) * 6, far = 4.6f * MathF.Sqrt(i / (float)count), x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, wide = 2.3f + 0.7f * u(i, 0);
            float high = 10.5f - far * 0.9f + 2.5f * (u(i, 1) - 0.5f), lean = far * 3.2f, turn = 90 - a * 180 / MathF.PI;
            l.Add(Post(tile, x, z, -0.3f, high * 0.93f, wide, turn, lean));
            l.Add(Post(tile, x, z, -0.3f, high * 0.9f, wide * 0.94f, turn + 45) with { RotX = lean * 0.72f });
            l.Add(Post(tile, x, z, high * 0.7f, high, wide * 0.62f, turn) with { RotX = lean, Oy = -0.3f });
        }
        l.Add(Post(tile, 8, 8, -0.3f, 1.3f, 7, u(9, 2) * 90));
    }

    /// <summary>Kelchschwamm: ein bis zwei weit offene Kelche auf schmalem Fuß.</summary>
    private static void Cups(List<ModelBox> l, int tile, Func<int, int, float> u)
    {
        int count = 1 + (int)(u(9, 0) * 1.9f);
        for (int c = 0; c < count; c++)
        {
            float x = count == 1 ? 8 : 4.8f + 6.4f * c, z = count == 1 ? 8 : 5.2f + 5.6f * u(c, 0), size = count == 1 ? 1.15f : 0.8f + 0.12f * u(c, 1), high = (10.5f + 2 * u(c, 2)) * size, turn = u(c, 3) * 45;
            l.Add(Post(tile, x, z, -0.3f, high * 0.36f, 2.6f * size, turn));
            l.Add(Post(tile, x, z, high * 0.24f, high * 0.46f, 4.4f * size, turn, top: PoreTile));
            // die Wand: acht Tafeln, nach außen geneigt
            float r = 2.1f * size, half = 1.35f * size;
            for (int i = 0; i < 8; i++)
            {
                float a = turn + i * 45, s = MathF.Sin(a * MathF.PI / 180), k = MathF.Cos(a * MathF.PI / 180), px = x + s * r, pz = z + k * r;
                l.Add(new ModelBox(px - half, high * 0.36f, pz - 0.45f, px + half, high + 0.5f * (i & 1), pz + 0.45f, tile, RotX: 17, RotY: a, Ox: px, Oy: high * 0.36f, Oz: pz, Hide: 2));
            }
        }
    }

    /// <summary>
    /// Meersaite: glatte Schnüre in Bögen, die verschieden hoch enden. Eine Pflanze ist einen Block hoch und trägt keine zweite.
    /// </summary>
    private static void LaceStrings(List<ModelBox> l, int tile, Func<int, int, float> u)
    {
        for (int i = 0; i < 7; i++)
        {
            float a = i * 2.4f, far = 0.9f + 0.62f * i, x0 = 8 + MathF.Cos(a) * far, z0 = 8 + MathF.Sin(a) * far, way = u(i, 0) * MathF.Tau, bow = 0.8f + 1.5f * u(i, 1);
            float dx = MathF.Cos(way) * bow, dz = MathF.Sin(way) * bow, high = 7 + 9 * u(i, 2);
            (float X, float Y, float Z) At(float y) => (x0 + dx * MathF.Sin(y / 16 * MathF.Tau), y, z0 + dz * MathF.Sin(y / 16 * MathF.Tau));
            const int parts = 6;
            for (int k = 0; k < parts; k++)
            {
                var (p, q) = (At(high * k / parts), At(high * (k + 1) / parts));
                float vx = q.X - p.X, vy = q.Y - p.Y, vz = q.Z - p.Z, flat = MathF.Sqrt(vx * vx + vz * vz), long_ = MathF.Sqrt(flat * flat + vy * vy);
                l.Add(new ModelBox(p.X - 0.22f, p.Y - 0.05f, p.Z - 0.22f, p.X + 0.22f, p.Y + long_ + 0.05f, p.Z + 0.22f, tile, RotX: MathF.Atan2(flat, vy) * 180 / MathF.PI,
                    RotY: MathF.Atan2(vx, vz) * 180 / MathF.PI, Ox: p.X, Oy: p.Y, Oz: p.Z, Hide: k < parts - 1 ? 3 : 2));
            }
        }
    }

    /// <summary>Korallenkruste: dünne Fladen mit rundem Rand, die den Fels überziehen.</summary>
    private static void Crust(List<ModelBox> l, int tile, Func<int, int, float> u)
    {
        for (int i = 0; i < 4; i++)
        {
            float x = 4.4f + 7 * (i & 1) + 2 * u(i, 0) - 1, z = 4.4f + 7 * (i >> 1) + 2 * u(i, 1) - 1, wide = 5 + 3 * u(i, 2), high = 0.7f + 0.9f * u(i, 3), turn = u(i, 4) * 90;
            l.Add(Post(tile, x, z, -0.2f, high, wide, turn));
            l.Add(Post(tile, x, z, -0.2f, high * 0.8f, wide * 0.94f, turn + 45));
            if (i < 2) l.Add(Post(tile, x + 1, z - 0.6f, 0, high + 0.7f, wide * 0.4f, turn + 20));
        }
    }

    /// <summary>Riffrüschen: gewellte Bänder, hochkant aus kurzen Stücken im Zickzack.</summary>
    private static void Ribbon(List<ModelBox> l, int tile, Func<int, int, float> u)
    {
        for (int b = 0; b < 3; b++)
        {
            float turn = u(9, b) * 60 + b * 60, high = 3 + 2.2f * u(b, 0), off = (b - 1) * 3.6f;
            for (int k = 0; k < 6; k++)
            {
                float x = 8 + (k - 2.5f) * 2, z = 8 + off + ((k & 1) == 0 ? 0.6f : -0.6f), top = high * (1 - 0.13f * MathF.Abs(k - 2.5f)) + 0.5f * u(b, k + 1);
                var piece = new ModelBox(x - 1.25f, -0.2f, z - 0.2f, x + 1.25f, top, z + 0.2f, tile, RotY: (k & 1) == 0 ? 38 : -38, Ox: x, Oy: 0, Oz: z, Hide: 2);
                // um die Mitte des Felds gedreht: Ort und Winkel zusammen
                float t = turn * MathF.PI / 180, dx = x - 8, dz = z - 8, nx = 8 + dx * MathF.Cos(t) + dz * MathF.Sin(t), nz = 8 - dx * MathF.Sin(t) + dz * MathF.Cos(t);
                l.Add(piece with { X0 = nx - 1.25f, X1 = nx + 1.25f, Z0 = nz - 0.2f, Z1 = nz + 0.2f, Ox = nx, Oz = nz, RotY = piece.RotY + turn, RotX = 8 * u(b, k + 8) });
            }
        }
    }

    /// <summary>Rifffransen: ein Kranz feiner, weicher Fäden.</summary>
    private static void Fringe(List<ModelBox> l, int tile, Func<int, int, float> u)
    {
        for (int i = 0; i < 5; i++)
        {
            float a = i * MathF.Tau / 5 + u(i, 0), far = i == 0 ? 0 : 3.4f;
            l.Add(Weed(tile, 8 + MathF.Cos(a) * far, 8 + MathF.Sin(a) * far, -0.2f, 4 + 3 * u(i, 1), 3.2f + 0.8f * u(i, 2), 10 + 22 * u(i, 3), u(i, 4) * 360));
        }
    }

    /// <summary>Pilzkorallen: flache Hüte auf kurzem Stiel.</summary>
    private static void Shrooms(List<ModelBox> l, int tile, Func<int, int, float> u)
    {
        for (int i = 0; i < 6; i++)
        {
            float a = i * 2.4f + u(9, 0) * 6, far = 5.4f * MathF.Sqrt((i + 0.2f) / 6), x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, wide = 2.6f + 2 * u(i, 0), high = 1.6f + 2.8f * u(i, 1), turn = u(i, 2) * 90;
            l.Add(Post(tile, x, z, -0.2f, high, wide * 0.32f, turn));
            l.Add(Post(tile, x, z, high - 0.1f, high + 0.65f, wide, turn, 6));
            l.Add(Post(tile, x, z, high - 0.05f, high + 0.6f, wide * 0.95f, turn + 45, 6));
            l.Add(Post(PoreTile, x, z, high, high + 0.72f, wide * 0.24f, turn, 6) with { Hide = OnlyTop });
        }
    }

    /// <summary>Würmer in Röhren, aus jeder schaut ein Federkranz.</summary>
    private static void PlumeWorms(List<ModelBox> l, int plume, int count, float low, float more, float wide, Func<int, int, float> u)
    {
        int tube = Nature.Tile(Nature.TileWormTube);
        for (int i = 0; i < count; i++)
        {
            float a = i * 2.4f + u(9, 0) * 6, far = 5.8f * MathF.Sqrt((i + 0.3f) / count), x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, high = low + more * u(i, 0), lean = 4 + 16 * u(i, 1), turn = u(i, 2) * 360;
            l.Add(Post(tube, x, z, -0.3f, high, 0.85f, turn, lean));
            l.Add(Weed(plume, x, z, high - 0.3f, high + wide * 1.35f, wide, lean, turn) with { Oy = -0.3f });
        }
    }

    // ---------------- an Land ----------------

    /// <summary>Hängende Flechte, oben am Ast oder an der Decke; <paramref name="end"/>: das unterste Stück läuft in Fäden aus.</summary>
    private static void HangingLichen(List<ModelBox> l, bool beard, bool end, Func<int, int, float> u)
    {
        int tile = Nature.Tile(Nature.TileLichen + (beard ? 0 : 2) + (end ? 1 : 0));
        int count = beard ? 3 : 2;
        for (int i = 0; i < count; i++)
        {
            float a = i * MathF.Tau / count + 1.3f * u(i, 0), far = 2.3f, x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, half = beard ? 3.4f + u(i, 1) : 4.4f + u(i, 1), low = end ? 5 * u(i, 2) : 0;
            l.Add(new ModelBox(x - half, low, z - half, x + half, 16, z + half, tile, RotY: u(i, 3) * 90, Ox: x, Oy: 16, Oz: z, Cross: true));
        }
    }

    /// <summary>Teichbinse: ein dichter Horst runder Halme ohne Blätter, oben mit braunen Ährchen.</summary>
    private static void TuleStand(List<ModelBox> l, Func<int, int, float> u)
    {
        int stalk = Nature.Tile(Nature.TileTuleStalk), spike = Nature.Tile(Nature.TileTuleSpike);
        for (int i = 0; i < 13; i++)
        {
            float a = i * 2.4f + 6 * u(20, 0), far = 5.6f * MathF.Sqrt((i + 0.3f) / 13), x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, high = 17 + 9 * u(i, 0), lean = 2 + 9 * u(i, 1);
            float turn = 90 - a * 180 / MathF.PI + 60 * (u(i, 2) - 0.5f), r = lean * MathF.PI / 180, t = turn * MathF.PI / 180;
            l.Add(Post(stalk, x, z, -0.2f, high, 0.62f, turn, lean));
            if (i % 3 == 2) continue; // junge Halme ohne Ährchen
            float tx = x + MathF.Sin(t) * MathF.Sin(r) * high, tz = z + MathF.Cos(t) * MathF.Sin(r) * high, ty = MathF.Cos(r) * high - 1.4f;
            for (int k = 0; k < 3; k++) // das Büschel sitzt seitlich unter der Halmspitze
                l.Add(Post(spike, tx, tz, ty, ty + 1.9f + 0.6f * u(i, 5 + k), 0.62f, turn + 120 * k, 58 + 28 * u(i, 8 + k)) with { Hide = 2 });
        }
    }

    private static void TuleStubble(List<ModelBox> l, int count, Func<int, int, float> u)
    {
        int stalk = Nature.Tile(Nature.TileTuleStalk), cut = Nature.Tile(Nature.TileThatch);
        for (int i = 0; i < count; i++)
        {
            float a = i * 2.4f + 6 * u(20, 0), far = 5.6f * MathF.Sqrt((i + 0.3f) / count), x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far;
            l.Add(Post(stalk, x, z, -0.2f, 2.4f + 2.6f * u(i, 0), 0.66f, u(i, 1) * 90, 8 * u(i, 2), cut));
        }
    }

    /// <summary>Wurzelstock der Teichbinse: ein knotiges, braunes Rhizom mit Würzelchen und kurzen Trieben.</summary>
    private static void TuleRoots(List<ModelBox> l)
    {
        int root = Nature.Tile(Nature.TileTuleRoot), stalk = Nature.Tile(Nature.TileTuleStalk), cut = Nature.Tile(Nature.TileThatch);
        l.Add(new ModelBox(2.6f, 0.6f, 6.6f, 9, 3.2f, 9.2f, root, RotY: 12, Ox: 8, Oy: 2, Oz: 8, Grain: 0));
        l.Add(new ModelBox(8, 0.5f, 6.8f, 13.6f, 2.8f, 9, root, RotY: -14, Ox: 8, Oy: 2, Oz: 8, Grain: 0));
        for (int i = 0; i < 4; i++)
            l.Add(new ModelBox(3.6f + 2.7f * i, 0.4f, 6.4f, 4.4f + 2.7f * i, 3.4f, 9.4f, root, RotY: 12 - 8 * i, Ox: 8, Oy: 2, Oz: 8)); // Knoten
        for (int i = 0; i < 6; i++)
        {
            float x = 3.4f + 1.8f * i, side = (i & 1) == 0 ? 1 : -1;
            l.Add(new ModelBox(x - 0.22f, 0.9f, 8, x + 0.22f, 1.3f, 11.4f + 0.7f * (i % 3), root, RotX: 9, RotY: side > 0 ? 8 * i - 20 : 160 + 9 * i, Ox: x, Oy: 1.2f, Oz: 8));
        }
        (float X, float Z, float H, float Tilt, float Turn)[] shoots = [(5, 8.4f, 7.4f, 8, 20), (7.4f, 7.8f, 9, 5, 200), (9.6f, 8.2f, 6.4f, 10, 120), (11.6f, 8, 7.8f, 9, 300)];
        foreach (var (x, z, h, tilt, turn) in shoots) l.Add(Post(stalk, x, z, 2, h, 0.95f, turn, tilt, cut));
    }

    // ---------------- Kadaver ----------------

    /// <summary>
    /// Trockener Kadaver eines Vierbeiners, auf der Seite: eingefallene Haut über den Rippen, dünne Beine, der Schädel nach −Z. Vier Größen, von der
    /// Größe eines Hasen bis zu der eines Hirschs.
    /// </summary>
    private static void DriedBeast(List<ModelBox> l, int kind)
    {
        int hide = Nature.Tile(Nature.TileHide), bone = Nature.Tile(Nature.TileOldBone);
        float s = kind switch { 0 => 0.42f, 1 => 0.62f, 2 => 0.85f, _ => 1.12f };
        ModelBox B(int tile, float x0, float y0, float z0, float x1, float y1, float z1, float rx = 0, float ry = 0, float rz = 0, float ox = 0, float oy = 0, float oz = 0, int grain = -1) =>
            new(8 + x0 * s, y0 * s, 8 + z0 * s, 8 + x1 * s, y1 * s, 8 + z1 * s, tile, RotX: rx, RotY: ry, RotZ: rz, Ox: 8 + ox * s, Oy: oy * s, Oz: 8 + oz * s, Grain: grain);
        // Rücken und Bauch: die Haut liegt auf, zur offenen Seite hin gerissen
        l.Add(B(hide, -2.8f, 0, -3.4f, 1.6f, 2.6f, 4.6f, rz: 6, ox: -2.8f));
        l.Add(B(hide, -2.2f, 0.4f, 3.4f, 1.9f, 3.2f, 6.4f, ry: 10, oz: 4));
        l.Add(B(hide, -2.4f, 0.4f, -4.6f, 1.4f, 3.5f, -2, ry: -8, oz: -3));
        // Rippen, die durch die Haut stechen
        for (int i = 0; i < 5; i++)
        {
            float z = -2.6f + 1.35f * i;
            l.Add(B(bone, -2.1f, 2.5f, z, 1.7f, 3.05f - 0.06f * i, z + 0.5f, rz: -7, ox: -2.1f, oy: 2.5f, oz: z));
            l.Add(B(bone, 1.45f, 0.3f, z + 0.05f, 1.95f, 2.75f, z + 0.45f, rz: 13, ox: 1.7f, oy: 0.3f, oz: z));
        }
        // Rückgrat
        for (int i = 0; i < 7; i++) l.Add(B(bone, -3.2f, 1.1f, -4 + 1.5f * i, -2.5f, 2, -3.2f + 1.5f * i, ry: (i % 3 - 1) * 5, ox: -2.8f, oz: -3.6f + 1.5f * i));
        // Hals und Kopf
        l.Add(B(hide, -2.2f, 0.5f, -7, 0, 2, -4, ry: 14, ox: -1, oz: -4));
        l.Add(B(bone, -2.4f, 0, -9.2f, 0.2f, 2.3f, -6.8f, ry: 20, ox: -1, oz: -6.8f));
        l.Add(B(bone, -1.8f, 0, -11.2f, -0.4f, 1.5f, -9, ry: 20, ox: -1, oz: -6.8f));
        l.Add(B(Fl(FloraArt.BoneDark), -0.1f, 1, -8.5f, 0.28f, 1.7f, -7.7f, ry: 20, ox: -1, oz: -6.8f)); // Augenhöhle
        // Beine, geknickt: oben Haut, unten Knochen
        for (int i = 0; i < 4; i++)
        {
            float z = i < 2 ? -3.4f + 0.9f * i : 4.4f + 1 * i - 2, y = (i & 1) * 1.1f, turn = i < 2 ? 16 - 26 * i : -14 + 12 * (i - 2);
            l.Add(B(hide, 1.2f, y, z - 0.6f, 4.8f, y + 1.1f, z + 0.6f, ry: turn, ox: 1.2f, oz: z));
            float r = turn * MathF.PI / 180, kx = 1.2f + 3.4f * MathF.Cos(r), kz = z - 3.4f * MathF.Sin(r);
            l.Add(B(bone, kx, y + 0.1f, kz - 0.35f, kx + 3.4f, y + 0.8f, kz + 0.35f, ry: turn + (i < 2 ? 46 : -44), ox: kx, oz: kz, grain: 0));
        }
        l.Add(B(hide, -2.3f, 0.5f, 6.2f, -1.7f, 1.1f, 9, ry: -18, ox: -2, oz: 6.2f)); // Schwanz
    }

    /// <summary>Vertrockneter Mensch, an eine Wand gelehnt (sie liegt bei +Z), Reste von Kleidung um Brust und Becken.</summary>
    private static void DriedSitter(List<ModelBox> l)
    {
        int cloth = Nature.Tile(Nature.TileHide), bone = Nature.Tile(Nature.TileOldBone);
        l.Add(new ModelBox(5.4f, 0, 9.6f, 10.6f, 2.2f, 13.2f, cloth)); // Becken
        l.Add(new ModelBox(7.5f, 1.6f, 11.6f, 8.5f, 9, 12.5f, bone, RotX: 9, Ox: 8, Oy: 1.6f, Oz: 12)); // Rückgrat
        for (int i = 0; i < 4; i++)
        {
            float y = 4 + 1.25f * i, w = 2.1f + 0.22f * i;
            l.Add(new ModelBox(8 - w, y, 10.2f, 8 + w, y + 0.5f, 12.4f, bone, RotX: 14, RotY: 2 * i - 3, Ox: 8, Oy: y, Oz: 12.4f));
        }
        l.Add(new ModelBox(5.3f, 6.4f, 11, 10.7f, 9.4f, 13, cloth, RotX: 10, Ox: 8, Oy: 6.4f, Oz: 12.6f)); // Schultern mit Lumpen
        l.Add(new ModelBox(5.7f, 2, 10.2f, 7.1f, 6.6f, 12.7f, cloth, RotX: 8, RotZ: 3, Ox: 6.4f, Oy: 2, Oz: 12.4f));
        // Schädel, auf die Brust gesunken
        l.Add(new ModelBox(6.5f, 9.3f, 10, 9.5f, 12.2f, 13, bone, RotX: -20, RotY: 9, Ox: 8, Oy: 9.4f, Oz: 12.4f));
        l.Add(new ModelBox(7, 8.6f, 9.9f, 9, 9.7f, 11.6f, bone, RotX: -20, RotY: 9, Ox: 8, Oy: 9.4f, Oz: 12.4f));
        int dark = Fl(FloraArt.BoneDark);
        foreach (float x in (ReadOnlySpan<float>)[7, 8.3f]) l.Add(new ModelBox(x, 10.4f, 9.88f, x + 0.75f, 11.2f, 10.3f, dark, RotX: -20, RotY: 9, Ox: 8, Oy: 9.4f, Oz: 12.4f));
        // Beine ausgestreckt, eins angezogen; Arme hängen
        l.Add(new ModelBox(5.7f, 0.3f, 4.6f, 7.1f, 1.7f, 10.4f, cloth, RotY: 8, Ox: 6.4f, Oy: 0, Oz: 10.4f));
        l.Add(new ModelBox(6, 0.2f, 0.8f, 6.7f, 0.9f, 4.8f, bone, RotY: 8, Ox: 6.4f, Oy: 0, Oz: 10.4f));
        l.Add(new ModelBox(5.9f, 0.1f, 0.2f, 6.9f, 1.7f, 1, bone, RotY: 8, Ox: 6.4f, Oy: 0, Oz: 10.4f));
        l.Add(new ModelBox(9, 0.6f, 5.4f, 10.4f, 2, 10.6f, cloth, RotX: 32, RotY: -12, Ox: 9.7f, Oy: 0.8f, Oz: 10.6f));
        l.Add(new ModelBox(10.45f, 0.1f, 5, 11.15f, 5, 5.7f, bone, RotX: 16, RotY: -12, Ox: 10.8f, Oy: 0.1f, Oz: 5));
        foreach (int side in (ReadOnlySpan<int>)[-1, 1])
        {
            float x = 8 + 3.1f * side;
            l.Add(new ModelBox(x - 0.4f, 4.4f, 11, x + 0.4f, 9, 11.8f, bone, RotZ: 8 * side, Ox: x, Oy: 9, Oz: 11.4f));
            float ex = x + 0.65f * side;
            l.Add(new ModelBox(ex - 0.35f, 0.4f, 10.8f, ex + 0.35f, 4.8f, 11.5f, bone, RotX: 22, RotZ: -4 * side, Ox: ex, Oy: 4.8f, Oz: 11.2f));
        }
    }

    /// <summary>Vertrockneter Mensch, der auf der Seite liegt, die Knie angezogen; der Kopf liegt bei −Z.</summary>
    private static void DriedSleeper(List<ModelBox> l)
    {
        int cloth = Nature.Tile(Nature.TileHide), bone = Nature.Tile(Nature.TileOldBone), dark = Fl(FloraArt.BoneDark);
        l.Add(new ModelBox(6, 0, 3.6f, 9.4f, 2.9f, 9, cloth, RotY: 4, Ox: 8, Oy: 0, Oz: 6)); // Rumpf in Lumpen
        l.Add(new ModelBox(5.8f, 0, 8.6f, 9.4f, 3.2f, 11.6f, cloth, RotY: -6, Ox: 8, Oy: 0, Oz: 10)); // Becken
        for (int i = 0; i < 4; i++) l.Add(new ModelBox(5.9f, 0.2f, 4 + 1.15f * i, 9.8f, 3.2f - 0.08f * i, 4.5f + 1.15f * i, bone, RotY: 4, Ox: 8, Oy: 0, Oz: 6));
        l.Add(new ModelBox(5.7f, 0, -0.4f, 8.7f, 2.9f, 2.7f, bone, RotY: -12, Ox: 7.4f, Oy: 0, Oz: 2.7f)); // Schädel
        l.Add(new ModelBox(8.4f, 0.4f, 0, 9.4f, 2.2f, 1.9f, bone, RotY: -12, Ox: 7.4f, Oy: 0, Oz: 2.7f)); // Kiefer
        l.Add(new ModelBox(8.3f, 1.6f, -0.1f, 8.84f, 2.35f, 0.65f, dark, RotY: -12, Ox: 7.4f, Oy: 0, Oz: 2.7f));
        // Arme vor der Brust
        l.Add(new ModelBox(9, 0.2f, 3.9f, 13, 0.95f, 4.6f, bone, RotY: 12, Ox: 9, Oy: 0, Oz: 4.2f, Grain: 0));
        l.Add(new ModelBox(12.2f, 0.2f, 0.6f, 12.9f, 0.9f, 4, bone, RotY: 20, Ox: 12.6f, Oy: 0, Oz: 3.4f));
        l.Add(new ModelBox(8.8f, 1.6f, 4.4f, 12.2f, 2.3f, 5.1f, bone, RotZ: -18, RotY: -22, Ox: 8.8f, Oy: 2, Oz: 4.8f, Grain: 0));
        // Beine angezogen
        for (int i = 0; i < 2; i++)
        {
            float y = 0.2f + 1.5f * i, z = 10.4f + 0.5f * i;
            l.Add(new ModelBox(8.6f, y, z - 0.7f, 13.2f, y + 1.3f, z + 0.7f, cloth, RotY: 16 + 9 * i, Ox: 8.6f, Oy: 0, Oz: z));
            l.Add(new ModelBox(12.4f - 0.5f * i, y + 0.2f, 9 - 0.9f * i, 13.1f - 0.5f * i, y + 0.9f, 14.6f, bone, RotY: -34 - 7 * i, Ox: 12.7f - 0.5f * i, Oy: 0, Oz: 9.2f - 0.9f * i));
        }
    }
}
