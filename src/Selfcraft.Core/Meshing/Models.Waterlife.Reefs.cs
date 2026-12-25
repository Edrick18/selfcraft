using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Wasserwelt: Riffe, kühles Meer, Tiefe und was auf dem Wasser schwimmt (Waterlife.Reefs.cs)
public static partial class Models
{
    /// <summary>
    /// Haftendes (<see cref="Waterlife.Clings"/>) ist wie auf dem Boden gebaut und wächst nach +Y; hier steht es an der Fläche <paramref name="wall"/>, zu
    /// der sein Rücken zeigt: 0 Boden, 1 Decke, 2 bis 5 die Wand bei −X, +X, −Z, +Z. (<paramref name="ox"/>, …) ist die Ecke des Blocks.
    /// </summary>
    public static void EmitClinging(MeshData m, IReadOnlyList<ModelBox> parts, int wall, float ox, float oy, float oz, LightAt light) =>
        EmitTurned(m, parts, ClingDir + wall, ox, oy, oz, light);

    /// <summary>Was aufrecht vor einer Wand hängt, gebaut vor der Wand bei −Z; <paramref name="wall"/> zählt wie bei <see cref="EmitClinging"/>, nur 2 bis 5.</summary>
    public static void EmitHanging(MeshData m, IReadOnlyList<ModelBox> parts, int wall, float ox, float oy, float oz, LightAt light) =>
        EmitTurned(m, parts, wall switch { 2 => 0, 3 => 1, 4 => 4, _ => 5 }, ox, oy, oz, light);

    private static void EmitTurned(MeshData m, IReadOnlyList<ModelBox> parts, int dir, float ox, float oy, float oz, LightAt light)
    {
        var centred = new ModelBox[parts.Count];
        for (int i = 0; i < centred.Length; i++)
        {
            var b = parts[i];
            centred[i] = b with { X0 = b.X0 - 8, X1 = b.X1 - 8, Y0 = b.Y0 - 8, Y1 = b.Y1 - 8, Z0 = b.Z0 - 8, Z1 = b.Z1 - 8, Ox = b.Ox - 8, Oy = b.Oy - 8, Oz = b.Oz - 8 };
        }
        Emit(m, centred, ox + 0.5f, oy + 0.5f, oz + 0.5f, (x, y, z, nx, ny, nz) => light(x + 0.5f, y + 0.5f, z + 0.5f, nx, ny, nz), dir);
    }

    /// <summary>Drehungen für <see cref="Orient"/>, bei denen lokales +Y von einer Wand weg zeigt; Reihenfolge wie bei <see cref="EmitClinging"/>.</summary>
    private const int ClingDir = 8;

    /// <summary>Dünnes Blatt, dessen Fuß bei (x, z) sitzt: um <paramref name="lean"/> geneigt, in Richtung <paramref name="turn"/>.</summary>
    private static ModelBox Leaf(int tile, float x, float z, float y0, float y1, float half, float lean, float turn) =>
        new(x - half, y0, z - half, x + half, y1, z + half, tile, RotX: lean, RotY: turn, Ox: x, Oy: y0, Oz: z, Cross: true);

    private static void LaterShape(List<ModelBox> l, ushort kind, int variant, WaterlifeEnd end, Func<int, int, float> u)
    {
        switch (kind)
        {
            case BlockIds.WallCoral: WallCorals(l, variant, u); break;
            case BlockIds.SoftCoral: SoftCorals(l, variant, u); break;
            case BlockIds.Barnacles: Barnacles(l, u); break;
            case BlockIds.AlgaeTurf: Tufts(l, Waterlife.TileTurf, 5, 5.2f, 2.6f, 5.4f, 26, u); break;
            case BlockIds.GiantClam: Clam(l, u); break;
            case BlockIds.TubeSponge: TallTubes(l, u); break;
            case BlockIds.TableCoral: Table(l, Waterlife.Tile(Waterlife.TileCoral0 + 9 + variant % 3), u); break;
            case BlockIds.SugarKelp:
                for (int i = 0; i < 2; i++)
                    l.Add(Weed(Waterlife.TileSugarKelp, 5 + 6 * u(i, 0), 5 + 6 * u(i, 1), -0.2f, 12 + 5 * u(i, 2), 5.4f + u(i, 3), 10 + 24 * u(i, 4), u(i, 5) * 360));
                break;
            case BlockIds.ThongWeed: Thongs(l, end, u); break;
            case BlockIds.SeaPen: Pens(l, u); break;
            case BlockIds.ColdCoral: ColdBush(l, u); break;
            case BlockIds.GlassSponge: Vases(l, u); break;
            case BlockIds.TubeWorms: Worms(l, u); break;
            case BlockIds.Vent: Chimney(l, u); break;
            case BlockIds.Shoreweed: Tufts(l, Waterlife.TileRiverGrass, 5, 4.4f, 2.8f, 5.6f, 14, u); break;
            case BlockIds.WaterSoldier: Soldiers(l, variant, u); break;
            case BlockIds.Duckweed:
                // zwei runde Flecken, größer als ihr Block und gegeneinander verdreht: Der Teppich schließt sich, sein Rand bleibt ausgefranst
                for (int i = 0; i < 2; i++)
                {
                    float x = 5 + 6 * u(i, 0), z = 5 + 6 * u(i, 1), y = WaterLine + 0.12f + 0.02f * variant + 0.27f * i;
                    l.Add(new ModelBox(x - 8, y, z - 8, x + 8, y + 0.01f, z + 8, Waterlife.Tile(Waterlife.TileDuckweed), RotY: u(i, 2) * 360, Ox: x, Oy: 0, Oz: z, Hide: 0b111100, Du: 0.5f - x / 16, Dv: 0.5f - z / 16));
                }
                break;
            case BlockIds.YellowLily: YellowLilies(l, variant, u); break;
            case BlockIds.Sargassum: Driftweed(l, u); break;
            case BlockIds.WaterPlantain: Plantain(l, variant, end == WaterlifeEnd.Surface ? -16 : 0, u); break;
            case BlockIds.Sedge: Sedges(l, variant, end == WaterlifeEnd.Surface ? -16 : 0, u); break;
        }
    }

    // ---------------- Riff ----------------

    /// <summary>
    /// Krustenkorallen: was an Riffwänden sitzt, flach und breit an der Fläche. Vier Wuchsformen, jede in drei Farben: Buckel, kleine Etagen wie
    /// Baumpilze, kurze Zweige und ein Fächer über einem Polster.
    /// </summary>
    private static void WallCorals(List<ModelBox> l, int variant, Func<int, int, float> u)
    {
        int form = variant % 4, color = variant / 4 % 3;
        int T(CoralForm f, int c) => Waterlife.TileCoral0 + (int)f * Waterlife.CoralColors + c % 3;
        void Pad(int tile, float x, float z, float wide, float high, float turn)
        {
            l.Add(Lump(tile, x, z, -0.2f, high, wide, wide * 0.9f, turn));
            if (wide >= 8) l.Add(Lump(tile, x, z, -0.2f, high * 0.72f, wide * 1.05f, wide * 1.05f, turn + 45)); // nur an großen sieht man die Ecken
        }
        switch (form)
        {
            case 0: // Buckel
                for (int i = 0; i < 4; i++)
                    Pad(T(CoralForm.Brain, i < 3 ? color : color + 1), 4 + 8 * (i & 1) + 2 * u(i, 0) - 1, 4 + 8 * (i >> 1) + 2 * u(i, 1) - 1, i == 0 ? 8 + u(i, 2) : 5 + 2.6f * u(i, 2), 2 + 3 * u(i, 3), u(i, 4) * 90);
                break;
            case 1: // Etagen: flache Teller, versetzt übereinander
                for (int i = 0; i < 3; i++)
                {
                    float x = 4 + 8 * (i & 1) + 2 * u(i, 0) - 1, z = 4 + 8 * (i >> 1) + 2 * u(i, 1) - 1, y = 1.2f + 1.7f * u(i, 2), wide = 6 + 3.2f * u(i, 3), turn = u(i, 4) * 90;
                    // der Fuß ohne Deckel, der Teller ohne die Seite zur Wand: Beides liegt verdeckt
                    l.Add(Lump(T(CoralForm.Plate, color), x, z, -0.2f, y, 2.4f, 2.4f, turn) with { Hide = 3 });
                    l.Add(Lump(T(CoralForm.Plate, color), x, z, y, y + 0.8f, wide, wide * 0.8f, turn, 10 * u(i, 5) - 5) with { Hide = 2 });
                }
                break;
            case 2: // kurze Zweige auf einem Polster
                Pad(T(CoralForm.Staghorn, color), 8, 8, 7 + 0.9f * u(9, 0), 1.6f, u(9, 1) * 90);
                for (int i = 0; i < 5; i++)
                    l.Add(Lump(T(CoralForm.Staghorn, color), 8 + MathF.Cos(i * 1.26f) * 3.4f, 8 + MathF.Sin(i * 1.26f) * 3.4f, 0.4f, 4.2f + 3.6f * u(i, 0), 1.7f, 1.7f, 90 - i * 72, 16 + 26 * u(i, 1)) with { Hide = 2 });
                break;
            default: // Fächer über einem Polster
                Pad(T(CoralForm.Brain, color + 2), 8 + 4 * u(9, 0) - 2, 8 + 4 * u(9, 1) - 2, 6.5f, 2, u(9, 2) * 90);
                l.Add(Weed(T(CoralForm.Fan, color), 8, 8, 0.4f, 9.5f + 4 * u(9, 3), 5.4f, (u(9, 4) - 0.5f) * 20, u(9, 5) * 180));
                break;
        }
    }

    /// <summary>Weichkorallen: ein fleischiger Stamm, der sich in Äste mit Polypen teilt; ein Drittel sind dichte Polster aus kleinen Bäumchen.</summary>
    private static void SoftCorals(List<ModelBox> l, int variant, Func<int, int, float> u)
    {
        int count = variant % 3 == 0 ? 4 : 2;
        for (int i = 0; i < count; i++)
        {
            float a = i * MathF.Tau / count + u(i, 0) * 1.6f, far = count == 4 ? 3.8f : 2.6f, x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far;
            float high = count == 4 ? 5 + 2.5f * u(i, 1) : 8.5f + 4.5f * u(i, 1), half = count == 4 ? 3 : 4.2f, turn = u(i, 2) * 90, lean = (u(i, 3) - 0.5f) * 22;
            l.Add(Lump(Waterlife.TileAnemoneFoot, x, z, -0.2f, high * 0.45f, 1.5f, 1.5f, turn, lean));
            l.Add(Weed(Waterlife.TileSoftCoral, x, z, 0.3f, high, half, lean, turn));
        }
    }

    /// <summary>Seepocken: dicht an dicht kleine Kegel mit dunkler Öffnung.</summary>
    private static void Barnacles(List<ModelBox> l, Func<int, int, float> u)
    {
        for (int i = 0; i < 7; i++)
        {
            float a = i * 2.4f + u(i, 0) * 0.7f, far = 6.2f * MathF.Sqrt((i + 0.2f) / 7), x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, wide = 2.1f + 1.6f * u(i, 1), high = 0.9f + 1.1f * u(i, 2);
            l.Add(Lump(Waterlife.TileBarnacle, x, z, -0.2f, high, wide, wide, u(i, 3) * 90));
            l.Add(Lump(Waterlife.TileSpongeInside, x, z, -0.2f, high + 0.06f, wide * 0.62f, wide * 0.62f, u(i, 3) * 90 + 45) with { Hide = OnlyTop });
        }
    }

    /// <summary>Riesenmuschel: zwei gewellte Schalen, die nach oben klaffen, dazwischen der bunte Mantel.</summary>
    private static void Clam(List<ModelBox> l, Func<int, int, float> u)
    {
        float turn = u(0, 0) * 180, size = 0.85f + 0.3f * u(0, 1);
        int shell = Waterlife.Tile(Waterlife.TileBarnacle), mantle = Waterlife.Tile(Waterlife.TileClamMantle);
        ModelBox Part(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float open) =>
            new(8 + x0 * size, y0 * size, 8 + z0 * size, 8 + x1 * size, y1 * size, 8 + z1 * size, tile, RotX: open, RotY: turn, Ox: 8, Oy: 0, Oz: 8, Hide: 2);
        l.Add(Part(-5.2f, -0.3f, -2.6f, 5.2f, 3.2f, 2.6f, shell, 0));
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 4; i++) // vier Rippen je Schale, die mittleren höher
            {
                float x = -6 + 3 * i, high = (i is 1 or 2 ? 8.4f : 7) + 0.6f * u(i + (side + 1) * 2, 2), z = side < 0 ? -3.2f : 1.6f;
                l.Add(Part(x + 0.12f, 0.4f, z, x + 2.88f, high, z + 1.6f, shell, side * (22 + 3 * (i & 1))));
            }
        l.Add(Part(-5.4f, 2.8f, -2.4f, 5.4f, 5.6f, 2.4f, mantle, 0));
        l.Add(Part(-5, 3, -3.4f, 5, 6.2f, -0.5f, mantle, -14));
        l.Add(Part(-5, 3, 0.5f, 5, 6.2f, 3.4f, mantle, 14));
    }

    /// <summary>Röhrenschwamm: wenige hohe, oben offene Röhren.</summary>
    private static void TallTubes(List<ModelBox> l, Func<int, int, float> u)
    {
        int count = 3 + (int)(u(9, 0) * 2.5f);
        for (int i = 0; i < count; i++)
        {
            float a = i * MathF.Tau / count + u(9, 1) * 6, x = 8 + MathF.Cos(a) * 3, z = 8 + MathF.Sin(a) * 3, wide = 2.7f + 0.9f * u(i, 0), high = 8 + 8.5f * u(i, 1), lean = 3 + 9 * u(i, 2), turn = 90 - a * 180 / MathF.PI;
            l.Add(Lump(Waterlife.TileTubeSponge, x, z, -0.3f, high, wide, wide, turn, lean));
            if (count < 4) l.Add(Lump(Waterlife.TileTubeSponge, x, z, -0.3f, high * 0.96f, wide * 0.94f, wide * 0.94f, turn + 45, 0) with { RotX = lean * 0.72f });
            l.Add(Lump(Waterlife.TileSpongeInside, x, z, high - 2, high + 0.08f, wide * 0.55f, wide * 0.55f, turn, 0) with { RotX = lean, Oy = -0.3f, Hide = OnlyTop });
        }
    }

    /// <summary>Tischkoralle: auf kurzem Fuß eine Platte, breiter als ihr Block, mit kleinen Zacken am Rand.</summary>
    private static void Table(List<ModelBox> l, int tile, Func<int, int, float> u)
    {
        float turn = u(0, 0) * 90, wide = 19 + 6 * u(0, 1), y = 7.5f + 2.5f * u(0, 2), tilt = (u(0, 3) - 0.5f) * 8;
        ModelBox Slab(float y0, float y1, float wx, float wz, float more, float lean) => new(8 - wx / 2, y0, 8 - wz / 2, 8 + wx / 2, y1, 8 + wz / 2, tile, RotX: lean, RotY: turn + more, Ox: 8, Oy: y0, Oz: 8);
        l.Add(Slab(-0.4f, y, 3.4f, 3.4f, 0, 0));
        l.Add(Slab(y - 3, y, 7, 7, 45, 0));
        l.Add(Slab(y - 0.6f, y + 0.9f, wide, wide * 0.78f, 0, tilt));
        l.Add(Slab(y - 0.5f, y + 0.75f, wide * 0.82f, wide * 0.9f, 0, tilt));
        l.Add(Slab(y - 0.4f, y + 0.6f, wide * 0.8f, wide * 0.8f, 45, tilt * 0.6f));
        for (int i = 0; i < 5; i++)
        {
            float a = i * 1.26f + u(i, 4), far = wide * (0.12f + 0.24f * u(i, 5)), x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far;
            l.Add(new ModelBox(x - 0.9f, y, z - 0.9f, x + 0.9f, y + 2.2f + 1.4f * u(i, 6), z + 0.9f, tile, RotY: u(i, 7) * 90, Ox: x, Oy: y, Oz: z));
        }
    }

    // ---------------- Kühles Meer ----------------

    /// <summary>
    /// Riementang: ein Büschel langer, schmaler Riemen, die sich beim Aufsteigen schlängeln: In jedem Block weichen sie zur Mitte hin aus und kommen oben
    /// wieder an ihrer Stelle an. Unter der Fläche legen sie sich um.
    /// </summary>
    private static void Thongs(List<ModelBox> l, WaterlifeEnd end, Func<int, int, float> u)
    {
        int tile = Waterlife.Tile(Waterlife.TileKelpStem);
        const float bend = 11;
        for (int i = 0; i < 5; i++)
        {
            float x = 4 + 8 * u(i, 0), z = 4 + 8 * u(i, 1), turn = u(i, 2) * 360, half = 0.36f + 0.3f * u(i, 3), a = turn * MathF.PI / 180, lean = bend * (0.7f + 0.6f * u(i, 4));
            bool goes = end == WaterlifeEnd.Continues && i < 4;
            float off = MathF.Tan(lean * MathF.PI / 180) * 8, length = 8 / MathF.Cos(lean * MathF.PI / 180), mx = x + MathF.Sin(a) * off, mz = z + MathF.Cos(a) * off;
            ModelBox Strap(float px, float py, float pz, float high, float tilt, float more) =>
                new(px - half, py, pz - 0.12f, px + half, py + high, pz + 0.12f, tile, RotX: tilt, RotY: turn + more, Ox: px, Oy: py, Oz: pz, Hide: 0b110011); // nur die zwei breiten Seiten
            l.Add(Strap(x, 0, z, length, lean, 0));
            l.Add(Strap(mx, 8, mz, goes ? length : 3 + 5 * u(i, 5), goes ? -lean : -lean * 0.4f, 0));
            if (end == WaterlifeEnd.Canopy && i < 4) l.Add(Strap(x, 16, z, 13 + 5 * u(i, 6), 62 + 18 * u(i, 7), 90 * u(i, 8)));
        }
    }

    private static readonly Dictionary<int, IReadOnlyList<ModelBox>> BankCache = new();

    /// <summary>
    /// Bewuchs einer Uferwand: an Erde Wurzeln, die von der Oberkante herabhängen (für <see cref="EmitHanging"/>), an Stein Moospolster, gebaut wie
    /// Haftendes (für <see cref="EmitClinging"/>).
    /// </summary>
    public static IReadOnlyList<ModelBox> BankGrowth(bool roots, int variant)
    {
        lock (Lock)
        {
            int key = variant * 2 + (roots ? 1 : 0);
            if (BankCache.TryGetValue(key, out var built)) return built;
            var l = new List<ModelBox>();
            float U(int part, int k) => (float)Gen.Hashing.Unit(roots ? 7790 : 7791, variant, part, k);
            // zwei flach gekreuzte Blätter dicht vor der Wand, unten ein wenig abgespreizt; jede zweite Abwandlung ist gespiegelt
            if (roots)
                l.Add(new ModelBox(variant % 2 * 16, 5 - 5 * U(0, 0), 0.3f, 16 - variant % 2 * 16, 16, 2 + 1.6f * U(0, 1), Waterlife.Tile(Waterlife.TileRoots), RotX: -4 - 6 * U(0, 2), Ox: 8, Oy: 16, Oz: 0.3f, Cross: true));
            for (int i = 0; !roots && i < 4; i++)
                l.Add(Weed(Waterlife.TileWaterMoss, 3 + 10 * U(i, 0), 3 + 10 * U(i, 1), -0.2f, 3 + 3.2f * U(i, 2), 4.4f, 16 + 24 * U(i, 3), U(i, 4) * 360));
            return BankCache[key] = Separate(l);
        }
    }

    // ---------------- Tiefe ----------------

    private static void Pens(List<ModelBox> l, Func<int, int, float> u)
    {
        int count = 1 + (int)(u(9, 0) * 2.2f);
        for (int i = 0; i < count; i++)
        {
            float x = count == 1 ? 8 : 4 + 4.2f * i, z = 4.5f + 7 * u(i, 0), high = 11 + 6 * u(i, 1), turn = u(i, 2) * 90, lean = 4 + 10 * u(i, 3);
            l.Add(Lump(Waterlife.TileAnemoneFoot, x, z, -0.2f, 4.5f, 1.3f, 1.3f, turn, lean));
            l.Add(Weed(Waterlife.TileSeaPen, x, z, 1.2f, high, 3.2f, lean, turn) with { Oy = -0.2f });
        }
    }

    /// <summary>Kaltwasserkoralle: ein weißes, dicht verzweigtes Gestrüpp.</summary>
    private static void ColdBush(List<ModelBox> l, Func<int, int, float> u)
    {
        for (int i = 0; i < 5; i++)
        {
            float turn = i * 72 + u(i, 0) * 34, a = turn * MathF.PI / 180, lean = 14 + 34 * u(i, 1), x = 8 + MathF.Sin(a) * 1.4f, z = 8 + MathF.Cos(a) * 1.4f, high = 6.5f + 4.5f * u(i, 2);
            l.Add(Lump(Waterlife.TileCrowfootBloom, x, z, -0.3f, high, 1.2f, 1.2f, turn, lean));
            float tilt = lean * MathF.PI / 180, at = high * (0.45f + 0.25f * u(i, 3)), bx = x + MathF.Sin(a) * MathF.Sin(tilt) * at, bz = z + MathF.Cos(a) * MathF.Sin(tilt) * at, by = MathF.Cos(tilt) * at - 0.3f;
            l.Add(Lump(Waterlife.TileCrowfootBloom, bx, bz, by, by + 3 + 2 * u(i, 4), 0.9f, 0.9f, turn + (i % 2 == 0 ? 80 : -80), 30));
        }
        l.Add(Lump(Waterlife.TileAnemoneFoot, 8, 8, -0.3f, 1.4f, 6, 5, u(9, 0) * 90));
    }

    /// <summary>Glasschwamm: helle Kelche mit durchbrochener Wand, unten schmal.</summary>
    private static void Vases(List<ModelBox> l, Func<int, int, float> u)
    {
        int count = 1 + (int)(u(9, 0) * 2);
        for (int i = 0; i < count; i++)
        {
            float x = count == 1 ? 8 : 4.8f + 6.4f * i, z = 5 + 6 * u(i, 0), high = 9 + 5.5f * u(i, 1), wide = 4.4f + 1.6f * u(i, 2), turn = u(i, 3) * 90;
            l.Add(Lump(Waterlife.TileGlassSponge, x, z, -0.2f, high * 0.4f, wide * 0.55f, wide * 0.55f, turn));
            for (int k = 0; k < 2; k++) l.Add(Lump(Waterlife.TileGlassSponge, x, z, high * (0.3f - 0.03f * k), high * (1 - 0.05f * k), wide, wide, turn + 45 * k, 0, Waterlife.TileSpongeInside));
        }
    }

    /// <summary>Röhrenwürmer: ein Bündel heller Röhren, aus jeder ragt eine rote Federkrone.</summary>
    private static void Worms(List<ModelBox> l, Func<int, int, float> u)
    {
        for (int i = 0; i < 8; i++)
        {
            float a = i * 2.4f, far = 5.4f * MathF.Sqrt((i + 0.3f) / 8), x = 8 + MathF.Cos(a) * far, z = 8 + MathF.Sin(a) * far, high = 5.5f + 7.5f * u(i, 0), lean = 3 + 13 * u(i, 1), turn = 90 - a * 180 / MathF.PI + 40 * u(i, 2);
            l.Add(Lump(Waterlife.TileCrowfootBloom, x, z, -0.3f, high, 1.15f, 1.15f, turn, lean));
            l.Add(Weed(Waterlife.TileRedAlgae, x, z, high - 0.4f, high + 3.4f, 1.5f, lean, turn) with { Oy = -0.3f });
        }
    }

    /// <summary>Warmer Schlot: ein krummer Kamin aus Krusten, oben offen; tief in der Öffnung glimmt es.</summary>
    private static void Chimney(List<ModelBox> l, Func<int, int, float> u)
    {
        int stone = Waterlife.TileVentStone;
        float turn = u(0, 0) * 90, x = 7.4f + 1.2f * u(0, 1), z = 7.4f + 1.2f * u(0, 2);
        l.Add(Lump(stone, 8, 8, -0.3f, 4 + 2 * u(1, 0), 13.5f, 12.5f, turn));
        l.Add(Lump(stone, x, z, -0.3f, 9 + 1.5f * u(1, 1), 10, 10.6f, turn + 40));
        // der Kranz um die Öffnung: vier Stücke, verschieden hoch, durch die Spalte dazwischen sieht man die Glut
        for (int i = 0; i < 4; i++)
        {
            float a = turn + i * 90, high = 12.5f + 3 * u(2 + i, 0);
            l.Add(new ModelBox(x - 2.3f, 6, z + 2.1f, x + 2.6f, high, z + 4.2f, Waterlife.Tile(stone), RotY: a, Ox: x, Oy: 0, Oz: z));
        }
        l.Add(new ModelBox(x - 2.9f, 6, z - 2.9f, x + 2.9f, 11.8f, z + 2.9f, BlockRegistry.TileOvGlow, RotY: turn, Ox: x, Oy: 0, Oz: z));
    }

    // ---------------- Auf dem Wasser und am Ufer ----------------

    /// <summary>Krebsschere: Rosetten aus spitzen Blättern, halb unter, halb über der Fläche; manche blüht weiß.</summary>
    private static void Soldiers(List<ModelBox> l, int variant, Func<int, int, float> u)
    {
        int count = 1 + variant % 2, blade = BlockRegistry.TileShore0 + ShoreParts.CattailLeaf;
        for (int r = 0; r < count; r++)
        {
            float x = count == 1 ? 8 : 4.6f + 6.8f * r, z = count == 1 ? 8 : 5 + 6 * u(r, 0), foot = WaterLine - 4.5f + 0.4f * r, size = count == 1 ? 1.15f : 0.85f;
            for (int i = 0; i < 9; i++)
                l.Add(Leaf(blade, x + 0.6f * MathF.Sin(i * 0.7f), z + 0.6f * MathF.Cos(i * 0.7f), foot, foot + (8.5f + 3 * u(r * 10 + i, 1)) * size, 0.8f, 26 + 34 * u(r * 10 + i, 2), i * 40 + 23 * r + 16 * u(r * 10 + i, 3)));
            if (r > 0 || variant < 5) continue;
            for (int k = 0; k < 2; k++)
                l.Add(Lump(Waterlife.TileCrowfootBloom, x, z, WaterLine + 4.4f + 0.12f * k, WaterLine + 5 + 0.15f * k, 2.6f - 0.3f * k, 1.1f, 60 * k + 30));
        }
    }

    /// <summary>Teichrose: die Blätter liegen wie die der Seerose, die kleinen gelben Kugelblüten stehen auf Stielen darüber.</summary>
    private static void YellowLilies(List<ModelBox> l, int variant, Func<int, int, float> u)
    {
        l.Add(Pads(variant % ShoreParts.PadLayouts, variant / 2 % 4, WaterLine + 0.3f));
        int cup = BlockRegistry.TileShore0 + ShoreParts.Stamen, stalk = BlockRegistry.TileShore0 + ShoreParts.Stalk;
        for (int i = 0; i < variant % 3; i++)
        {
            float x = 4 + 8 * u(i, 0), z = 4 + 8 * u(i, 1), y = WaterLine + 2.6f + 1.6f * u(i, 2), turn = u(i, 3) * 90;
            l.Add(new ModelBox(x - 0.25f, WaterLine - 3, z - 0.25f, x + 0.25f, y, z + 0.25f, stalk, RotY: turn, Ox: x, Oy: y, Oz: z));
            l.Add(new ModelBox(x - 0.95f, y, z - 0.95f, x + 0.95f, y + 1.5f, z + 0.95f, cup, RotY: turn, Ox: x, Oy: y, Oz: z));
            l.Add(new ModelBox(x - 0.95f, y + 0.2f, z - 0.95f, x + 0.95f, y + 1.3f, z + 0.95f, cup, RotY: turn + 45, Ox: x, Oy: y, Oz: z));
        }
    }

    /// <summary>Treibtang: krause Büschel, die flach auf der Fläche liegen, einige Zweige hängen ins Wasser.</summary>
    private static void Driftweed(List<ModelBox> l, Func<int, int, float> u)
    {
        int tile = Waterlife.Tile(Waterlife.TileWrack);
        for (int i = 0; i < 4; i++)
        {
            float x = 3 + 10 * u(i, 0), z = 3 + 10 * u(i, 1);
            l.Add(Leaf(tile, x, z, WaterLine - 1.2f - 0.3f * i, WaterLine + 9 + 3 * u(i, 2), 4.6f, 76 + 8 * u(i, 3), u(i, 4) * 360));
        }
        for (int i = 4; i < 6; i++)
        {
            float x = 4 + 8 * u(i, 0), z = 4 + 8 * u(i, 1);
            l.Add(Leaf(tile, x, z, WaterLine - 1, WaterLine + 7 + 4 * u(i, 2), 3.6f, 168 + 24 * u(i, 3), u(i, 4) * 360));
        }
    }

    /// <summary>Froschlöffel: gestielte, löffelförmige Blätter aus einem Punkt, darüber ein lockerer Stand kleiner weißer Blüten.</summary>
    private static void Plantain(List<ModelBox> l, int variant, float foot, Func<int, int, float> u)
    {
        int leaf = Waterlife.Tile(Waterlife.TilePlantain), stalk = BlockRegistry.TileShore0 + ShoreParts.Stalk;
        float cx = 8 + 4 * u(20, 0) - 2, cz = 8 + 4 * u(20, 1) - 2;
        for (int i = 0; i < 6; i++)
            l.Add(Leaf(leaf, cx, cz, foot + 0.13f * i, foot + (foot < 0 ? 21 : 9) + 5 * u(i, 0), 2.9f, (foot < 0 ? 5 : 16) + 14 * u(i, 1), i * 60 + 30 * u(i, 2)));
        if (variant < 3) return;
        float top = (foot < 0 ? 9 : 14) + 4 * u(21, 0);
        l.Add(new ModelBox(cx - 0.25f, foot, cz - 0.25f, cx + 0.25f, top, cz + 0.25f, stalk, RotY: 20, Ox: cx, Oy: foot, Oz: cz));
        for (int i = 0; i < 6; i++)
        {
            float a = i * 1.05f + u(22, i), far = 1.4f + 1.8f * u(23, i), x = cx + MathF.Cos(a) * far, z = cz + MathF.Sin(a) * far, y = top - 4.5f + i * 0.9f;
            l.Add(new ModelBox(x - 0.45f, y, z - 0.45f, x + 0.45f, y + 0.6f, z + 0.45f, Waterlife.Tile(Waterlife.TileCrowfootBloom), RotY: i * 30, Ox: x, Oy: y, Oz: z));
        }
    }

    /// <summary>Seggen: ein dichter Horst schmaler, überhängender Blätter; ältere tragen braune Ähren.</summary>
    private static void Sedges(List<ModelBox> l, int variant, float foot, Func<int, int, float> u)
    {
        for (int i = 0; i < 4; i++)
            l.Add(Weed(Waterlife.TileRiverGrass, 6 + 4 * u(i, 0), 6 + 4 * u(i, 1), foot, (foot < 0 ? 8 : 11) + 6 * u(i, 2), 6.4f, 4 + 16 * u(i, 3), i * 90 + 50 * u(i, 4)));
        int stalk = BlockRegistry.TileShore0 + ShoreParts.Stalk, spike = BlockRegistry.TileShore0 + ShoreParts.Spike;
        for (int i = 0; i < variant % 4; i++)
        {
            float x = 6 + 4 * u(10 + i, 0), z = 6 + 4 * u(10 + i, 1), top = (foot < 0 ? 10 : 13) + 5 * u(10 + i, 2), lean = 6 + 12 * u(10 + i, 3), turn = u(10 + i, 4) * 360;
            l.Add(new ModelBox(x - 0.2f, foot, z - 0.2f, x + 0.2f, top, z + 0.2f, stalk, RotX: lean, RotY: turn, Ox: x, Oy: foot, Oz: z));
            l.Add(new ModelBox(x - 0.55f, top - 0.4f, z - 0.55f, x + 0.55f, top + 2.6f, z + 0.55f, spike, RotX: lean, RotY: turn, Ox: x, Oy: foot, Oz: z));
        }
    }
}
