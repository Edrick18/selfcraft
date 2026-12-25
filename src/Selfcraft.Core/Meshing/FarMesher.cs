using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using static Selfcraft.Core.Meshing.ChunkMesher;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Netz einer Kachel Fernland (<see cref="FarTile"/>): dasselbe Format, dieselben Kacheln, Farben und Schatten wie das Land am Horizont
/// (ChunkMesher.Horizon.cs), nur dass eine Zelle für viele Säulen steht. Deckel gleicher Höhe werden zu Rechtecken, Seiten zu Bändern. Alle Ecken zählen ab
/// der Nordwestecke der Kachel, die Höhe ist die der Welt. Alles Feste ist ohne Löcher und schwankt nicht (<see cref="MeshParts.Firm"/>).
/// </summary>
public static class FarMesher
{
    private const int N = FarLand.Cells, Row = FarLand.Side;

    /// <summary>Ab so viel Wasser (Blöcke) gibt es keinen Grund mehr: Aus dieser Entfernung ist er nicht zu sehen, auch nicht von hoch oben.</summary>
    public const int SeaFloor = 6;

    /// <summary>
    /// So genau (Blöcke) sind Höhen in Zellen dieser Größe. Aus der Entfernung, für die sie gedacht sind, liegt man damit höchstens einen Bildpunkt daneben, und auf
    /// gleicher Höhe werden aus vielen Zellen wenige Flächen.
    /// </summary>
    public static int Grain(int cell) => cell <= 4 ? 1 : cell / 2;

    /// <summary>Kronen sind so wellig, dass sie schon in feinen Zellen Stufen bekommen; höher als breit sind die nie.</summary>
    public static int CrownGrain(int cell) => System.Math.Max(System.Math.Min(cell, 4), Grain(cell));

    /// <summary>Alle vier Seiten zeichnen: ein Bit je Himmelsrichtung, in der Reihenfolge +X, −X, +Z, −Z.</summary>
    public const int AllSides = 15;

    /// <summary>Welche Seiten der Kachel man von einer Säule aus sehen kann, wenn man sich von dort noch <paramref name="slack"/> Blöcke bewegt.</summary>
    public static int SidesSeen(FarKey key, int x, int z, int slack) =>
        (x + slack > key.MinX ? 1 : 0) | (x - slack < key.MinX + key.Span ? 2 : 0) | (z + slack > key.MinZ ? 4 : 0) | (z - slack < key.MinZ + key.Span ? 8 : 0);

    /// <summary>
    /// So weit (Blöcke) reichen die Seiten am Rand einer Kachel unter das Nachbarland, dazu zwei Zellen: Daneben kann eine gröbere Stufe liegen, deren Boden dort
    /// tiefer ist. An der Grenze zum echten Land genügt eine Zelle.
    /// </summary>
    public const int Skirt = 4;

    /// <summary>So viele Chunk-Säulen hat eine Kachel je Seite.</summary>
    public static int Columns(FarKey key) => key.Span / WorldConstants.ChunkSize;

    /// <summary>Was eine Fläche ausmacht, ehe sie im Netz liegt.</summary>
    private struct Look
    {
        public int Tile, Tint;
        public float Shade, Sky, Growth;
        public SideLook Kind;
    }

    private sealed class Scratch
    {
        /// <summary>Oberkante des Bodens und des Ganzen samt Krone, Fuß der Krone, Wasserblock (0 ohne) und Kronen als Summe von Nordwesten her.</summary>
        public readonly int[] Ground = new int[Row * Row], Top = new int[Row * Row], Root = new int[Row * Row], Water = new int[Row * Row], Crowns = new int[(Row + 1) * (Row + 1)];
        public readonly ushort[] Block = new ushort[Row * Row];
        public readonly Look[] Looks = new Look[N * N];
        /// <summary>Farbkennung je Zelle für den Boden und das Laub, 0 = noch nicht gerechnet.</summary>
        public readonly int[] Green = new int[N * N], Leafy = new int[N * N];
        public readonly bool[] Done = new bool[N * N], Hidden = new bool[N * N], Deep = new bool[Row * Row], Crown = new bool[Row * Row];
    }

    [ThreadStatic] private static Scratch? _own;

    /// <param name="real">Je Chunk-Säule (Zeile für Zeile, <see cref="Columns"/>²): Hier steht das echte Land, die Kachel lässt es frei. Null: nirgends.</param>
    /// <param name="today">
    /// Je Zelle (<see cref="FarTile.At"/>) der Block, der heute oben liegt: Schnee, Firn, bei Wasser Eis oder 0, auf einer Krone Schnee oder ihr Laub; null: wie in
    /// der Kachel.
    /// </param>
    /// <param name="sides">Welche Seiten man sehen kann (<see cref="SidesSeen"/>); die anderen fehlen im Netz.</param>
    public static (MeshData Opaque, MeshData Liquid) Build(FarTile tile, bool[]? real = null, ushort[]? today = null, int sides = AllSides)
    {
        var s = _own ??= new Scratch();
        var (opaque, liquid) = (MeshData.Rent(), MeshData.Rent());
        Survey(tile, s, today);
        if (!Hide(tile.Key, s, real)) return (opaque, liquid);
        Array.Clear(s.Green);
        Array.Clear(s.Leafy);
        AddTops(tile, s, opaque);
        for (int f = 2; f < 6; f++)
            if ((sides >> f - 2 & 1) != 0) AddSides(tile, s, opaque, f);
        AddWater(tile, s, liquid, sides);
        return (opaque, liquid);
    }

    // ---------------- Lage ----------------

    private static void Survey(FarTile tile, Scratch s, ushort[]? today)
    {
        int grain = Grain(tile.Key.Cell);
        for (int z = 0, i = 0; z < Row; z++)
        for (int x = 0; x < Row; x++, i++)
        {
            int land = tile.Ground[i] + 1, ground = land, water = tile.Water[i], root;
            ushort block = today is null || water > 0 ? tile.Top[i] : today[i];
            s.Deep[i] = false;
            if (water > 0 && today is not null && BlockIds.IsIce(today[i])) (ground, block, water) = (water + 1, today[i], 0); // zugefroren
            else if (water > 0)
            {
                int depth = water + 1 - ground;
                if (grain > 1) depth = depth + 1 & ~1;
                if (s.Deep[i] = depth >= SeaFloor) depth = SeaFloor;
                ground = water + 1 - depth;
            }
            else if (grain > 1)
            {
                // Am Ufer nie unter das Wasser daneben, wenn das Land wirklich darüber liegt
                ground = Rounded(land, grain);
                if (x > 0) ground = Ashore(tile.Water[i - 1]);
                if (x < Row - 1) ground = Ashore(tile.Water[i + 1]);
                if (z > 0) ground = Ashore(tile.Water[i - Row]);
                if (z < Row - 1) ground = Ashore(tile.Water[i + Row]);

                int Ashore(int level) => land > level ? System.Math.Max(ground, level + 1) : ground;
            }
            // Die Krone zählt ab dem wirklichen Boden, auch unter Wasser und Eis: Äste hängen über das Ufer. Im Wasser steht sie, soweit man sieht
            int top = Rounded(land + tile.Crown[i], CrownGrain(tile.Key.Cell));
            root = System.Math.Max(ground, water);
            // An Land deckt auch die niedrigste Krone den Boden, in groben Stufen ohne ihn zu überragen
            s.Crown[i] = tile.Crown[i] > 0 && tile.Leaves[i] != 0 && (top > root || tile.Water[i] == 0);
            (s.Ground[i], s.Water[i], s.Block[i], s.Root[i]) = (ground, water, block, root);
            s.Top[i] = s.Crown[i] ? System.Math.Max(top, root) : ground;
        }
        for (int z = 0; z < Row; z++)
        for (int x = 0, sum = 0; x < Row; x++)
        {
            int i = z * Row + x;
            if (s.Crown[i]) sum++;
            s.Crowns[(z + 1) * (Row + 1) + x + 1] = s.Crowns[z * (Row + 1) + x + 1] + sum;
        }
    }

    /// <summary>Höhe auf Stufen von <paramref name="grain"/> Blöcken; eine davon ist der flachste Strand.</summary>
    private static int Rounded(int height, int grain)
    {
        const int beach = WorldConstants.SeaLevel + 1;
        return grain == 1 ? height : System.Math.Clamp(beach + (int)MathF.Floor((height - beach + grain / 2) / (float)grain) * grain, 1, WorldConstants.WorldHeight);
    }

    /// <summary>Merkt sich, welche Zellen das echte Land übernimmt; falsch, wenn keine übrig bleibt.</summary>
    private static bool Hide(FarKey key, Scratch s, bool[]? real)
    {
        if (real is null || key.Cell > WorldConstants.ChunkSize)
        {
            Array.Clear(s.Hidden);
            return true;
        }
        int columns = Columns(key), cells = N / columns;
        bool any = false;
        for (int z = 0; z < N; z++)
        for (int x = 0; x < N; x++) any |= !(s.Hidden[z * N + x] = real[z / cells * columns + x / cells]);
        return any;
    }

    // ---------------- Deckel ----------------

    private static void AddTops(FarTile tile, Scratch s, MeshData m)
    {
        int cell = tile.Key.Cell;
        for (int cz = 0; cz < N; cz++)
        for (int cx = 0; cx < N; cx++)
        {
            int at = cz * N + cx, i = FarTile.At(cx, cz);
            bool crown = s.Crown[i];
            if (s.Done[at] = s.Hidden[at] || s.Deep[i] && !crown) continue;
            ref var look = ref s.Looks[at];
            Paint(tile, s, i, cx, cz, crown && s.Block[i] != BlockIds.SnowLayer ? tile.Leaves[i] : s.Block[i], top: true, out look);
            // Was höher steht, verdunkelt den Fuß: So viele Stufen, wie der Hang auf der Breite der Zelle hat, liegen in Wirklichkeit in ihr
            var heights = crown ? s.Top : s.Ground;
            float rise = 0;
            foreach (int n in (ReadOnlySpan<int>)[i - 1, i + 1, i - Row, i + Row]) rise += System.Math.Clamp(heights[n] - heights[i], 0, cell) / (float)cell;
            look.Shade = (crown ? LeafTop : 1) * (1 - StepShade * System.Math.Min(rise, 1.5f));
        }
        for (int cz = 0; cz < N; cz++)
        for (int cx = 0; cx < N; cx++)
        {
            int at = cz * N + cx;
            if (s.Done[at]) continue;
            int height = s.Top[FarTile.At(cx, cz)], w = 1, h = 1;
            ref var first = ref s.Looks[at];
            while (cx + w < N && Fits(first, cx + w, cz)) w++;
            while (cz + h < N && Whole(first, cz + h)) h++;
            float shade = 0, growth = 0;
            for (int z = cz; z < cz + h; z++)
            for (int x = cx; x < cx + w; x++)
            {
                ref var one = ref s.Looks[z * N + x];
                (shade, growth, s.Done[z * N + x]) = (shade + one.Shade, growth + one.Growth, true);
            }
            var look = s.Looks[(cz + h / 2) * N + cx + w / 2];
            (look.Shade, look.Growth) = (shade / (w * h), growth / (w * h));
            Put(m, tile.Key, 0, cx * cell, height - 1, cz * cell, (cx + w) * cell, height, (cz + h) * cell, look);

            bool Fits(in Look a, int x, int z) => !s.Done[z * N + x] && s.Top[FarTile.At(x, z)] == height && Alike(a, s.Looks[z * N + x]);

            bool Whole(in Look a, int z)
            {
                for (int x = cx; x < cx + w; x++)
                    if (!Fits(a, x, z)) return false;
                return true;
            }
        }
    }

    // ---------------- Seiten ----------------

    private static void AddSides(FarTile tile, Scratch s, MeshData m, int f)
    {
        var key = tile.Key;
        int cell = key.Cell;
        var (dx, dz) = (Faces[f].Nx, Faces[f].Nz);
        for (int line = 0; line < N; line++)
        {
            var (ground, leaves) = (default(Band), default(Band));
            for (int along = 0; along < N; along++)
            {
                var (cx, cz) = dx != 0 ? (line, along) : (along, line);
                int i = FarTile.At(cx, cz), n = FarTile.At(cx + dx, cz + dz);
                bool edge = cx + dx is < 0 or >= N || cz + dz is < 0 or >= N, own = !s.Hidden[cz * N + cx], next = edge || !s.Hidden[(cz + dz) * N + cx + dx];
                // Neben echtem Land oder einer anderen Kachel zählt nur der Boden, und die Seite reicht ein Stück darunter
                bool loose = edge || !next;
                if (s.Deep[i]) own = next = false; // den Grund sieht niemand
                int low = loose ? System.Math.Min(s.Ground[n], s.Ground[i]) - Skirt - (edge ? 2 : 1) * cell : s.Top[n];
                if (!own) low = edge || !next ? int.MaxValue : s.Ground[n]; // der Boden echten Lands zum Fernland hin: Im Chunk fehlt diese Seite, dort gilt der Nachbar als dicht
                Extend(ref ground, tile, s, m, f, line, along, System.Math.Max(low, 0), s.Ground[i], leafy: false);
                Extend(ref leaves, tile, s, m, f, line, along, s.Hidden[cz * N + cx] ? int.MaxValue : loose ? s.Root[i] : System.Math.Max(s.Root[i], s.Top[n]), s.Top[i], leafy: true);
            }
            Close(ref ground, tile, m, f, line, N);
            Close(ref leaves, tile, m, f, line, N);
        }
    }

    /// <summary>Gleich hohe, gleich aussehende Seiten nebeneinander.</summary>
    private struct Band
    {
        public bool Open;
        public int From, Low, High;
        public Look Look;
        public float Shade, Growth;
    }

    private static void Extend(ref Band band, FarTile tile, Scratch s, MeshData m, int f, int line, int along, int low, int high, bool leafy)
    {
        if (low >= high)
        {
            Close(ref band, tile, m, f, line, along);
            return;
        }
        var (dx, dz) = (Faces[f].Nx, Faces[f].Nz);
        var (cx, cz) = dx != 0 ? (line, along) : (along, line);
        int i = FarTile.At(cx, cz), n = FarTile.At(cx + dx, cz + dz), cell = tile.Key.Cell;
        Look look;
        if (leafy) Paint(tile, s, i, cx, cz, tile.Leaves[i], top: false, out look);
        else
        {
            // Was die Zelle an dieser Kante wirklich fällt; Schürzen darunter sieht niemand
            int drop = s.Ground[i] - s.Ground[n];
            bool bank = BlockIds.IsTurf(tile.Top[i]) && s.Water[i] == 0 && s.Water[n] == 0 && drop <= (Soil.IsGrass(tile.Top[i]) ? 2 : 1) * cell && BlockIds.IsLandCover(tile.Top[n]);
            // Firn liegt mindestens zwei Blöcke dick: Sind die Stufen im Hang nicht höher, ist auch ihre Seite weiß. Eine Schneeschicht hat keine Seite
            bool firn = s.Block[i] == BlockIds.Firn && drop <= 2 * cell;
            bank &= !firn;
            Paint(tile, s, i, cx, cz, firn ? BlockIds.Firn : bank ? tile.Top[i] : tile.Flank[i], top: false, out look, bank);
            // Je Block Höhe eine eigene Stufe, solange der Hang nicht steiler ist; an Wänden ist nur der Fuß dunkler
            look.Shade *= 1 - StepShade * System.Math.Min(1, cell / (float)System.Math.Max(1, drop));
        }
        if (band.Open && band.Low == low && band.High == high && Alike(band.Look, look))
        {
            (band.Shade, band.Growth) = (band.Shade + look.Shade, band.Growth + look.Growth);
            return;
        }
        Close(ref band, tile, m, f, line, along);
        band = new Band { Open = true, From = along, Low = low, High = high, Look = look, Shade = look.Shade, Growth = look.Growth };
    }

    private static void Close(ref Band band, FarTile tile, MeshData m, int f, int line, int along)
    {
        if (!band.Open) return;
        band.Open = false;
        int cell = tile.Key.Cell, n = along - band.From;
        var look = band.Look;
        (look.Shade, look.Growth) = (band.Shade / n, band.Growth / n);
        if (Faces[f].Nx != 0) Put(m, tile.Key, f, line * cell, band.Low, band.From * cell, (line + 1) * cell, band.High, along * cell, look);
        else Put(m, tile.Key, f, band.From * cell, band.Low, line * cell, along * cell, band.High, (line + 1) * cell, look);
    }

    // ---------------- Wasser ----------------

    private static readonly float WaterLine = BlockRegistry.LiquidHeight(BlockIds.Water);

    private static void AddWater(FarTile tile, Scratch s, MeshData m, int sides)
    {
        int cell = tile.Key.Cell;
        var look = new Look { Tile = BlockRegistry.Get(BlockIds.Water).TileTop, Shade = 1, Sky = 1 };
        for (int k = 0; k < N * N; k++) s.Done[k] = s.Hidden[k] || s.Water[FarTile.At(k % N, k / N)] == 0;
        for (int cz = 0; cz < N; cz++)
        for (int cx = 0; cx < N; cx++)
        {
            if (s.Done[cz * N + cx]) continue;
            int level = s.Water[FarTile.At(cx, cz)], w = 1, h = 1;
            while (cx + w < N && Fits(cx + w, cz)) w++;
            while (cz + h < N && Whole(cz + h)) h++;
            for (int z = cz; z < cz + h; z++) Array.Fill(s.Done, true, z * N + cx, w);
            Put(m, tile.Key, 0, cx * cell, level, cz * cell, (cx + w) * cell, level + WaterLine, (cz + h) * cell, look);

            bool Fits(int x, int z) => !s.Done[z * N + x] && s.Water[FarTile.At(x, z)] == level;

            bool Whole(int z)
            {
                for (int x = cx; x < cx + w; x++)
                    if (!Fits(x, z)) return false;
                return true;
            }
        }
        // Fällt es zum Nachbarn hin ab, sieht man die Seite
        for (int f = 2; f < 6; f++)
        for (int k = (sides >> f - 2 & 1) != 0 ? 0 : N * N; k < N * N; k++)
        {
            var (cx, cz) = (k % N, k / N);
            int i = FarTile.At(cx, cz), n = FarTile.At(cx + Faces[f].Nx, cz + Faces[f].Nz);
            if (s.Water[i] == 0 || s.Hidden[k]) continue;
            float high = s.Water[i] + WaterLine, low = s.Water[n] > 0 ? s.Water[n] + WaterLine : s.Ground[n];
            if (low >= high) continue;
            look.Shade = Faces[f].Shade;
            Put(m, tile.Key, f, cx * cell, low, cz * cell, (cx + 1) * cell, high, (cz + 1) * cell, look);
        }
    }

    // ---------------- Farbe und Licht ----------------

    /// <summary>
    /// Mittlerer Eckenschatten einer Fläche, an deren einer Kante eine Stufe steht (<see cref="AoLevels"/>); ferner die Helligkeit von Kronen oben und an den
    /// Seiten samt dem Schatten, den ihre Blätter sich gegenseitig geben.
    /// </summary>
    private const float StepShade = 0.21f, LeafTop = 0.95f, LeafSide = 0.85f;

    /// <summary>Himmelslicht, das je Block Wasser fehlt.</summary>
    private const float WaterDims = BlockDef.WaterOpacity / 15f;

    private static readonly int Snow = BlockRegistry.TileSnow;

    /// <summary>Je Block die Stelle seines Gesteins in <see cref="BlockRegistry.StainedRocks"/> + 1, 0 für alles andere.</summary>
    private static readonly byte[] RockOf = MarkRocks();

    private static byte[] MarkRocks()
    {
        var marks = new byte[ushort.MaxValue + 1];
        for (int i = 0; i < BlockRegistry.StainedRocks.Length; i++) marks[BlockRegistry.StainedRocks[i]] = (byte)(i + 1);
        return marks;
    }

    private static void Paint(FarTile tile, Scratch s, int i, int cx, int cz, ushort id, bool top, out Look look, bool bank = false)
    {
        var def = BlockRegistry.Get(id);
        int cell = tile.Key.Cell, wx = tile.Key.MinX + cx * cell + cell / 2, wz = tile.Key.MinZ + cz * cell + cell / 2;
        bool leaves = def.Material == BlockMaterial.Leaves, tinted = def.SeasonTinted;
        look = new Look { Tile = top ? def.TileTop : def.TileSide, Sky = 1, Shade = LeafSide, Kind = leaves ? SideLook.Leaves : bank ? SideLook.Bank : SideLook.Plain };
        if (leaves)
        {
            if (!tinted) return;
            ref int tone = ref s.Leafy[cz * N + cx];
            if (tone == 0) tone = Code(tile, i, leaves: true, TreeTone(wx, wz, System.Math.Max(8, cell * 2)));
            look.Tint = tone;
            return;
        }
        if (id == BlockIds.SnowLayer) (look.Tile, tinted) = (Snow, false);
        else if (bank) (look.Tile, tinted) = Soil.IsGrass(id) ? (BlockRegistry.TileGrassBank, true) : (def.TileTop, false);
        else if (RockOf[id] is > 0 and var rock)
        {
            // Fels unter freiem Himmel ist verwittert, nach denselben Regeln wie nahebei bemoost (AddFace)
            double warm = (tile.Temperature[i] - 1) / 254.0 * (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature) + ColumnClimate.MinTemperature - Climate.HeightCooling(s.Ground[i]);
            double share = System.Math.Clamp((warm - MossColdest) / (MossFull - MossColdest), 0, 1);
            bool moss = s.Water[i] == 0 && tile.Rain[i] >= MossMinRain * 255 && MossAt(wx, s.Ground[i], wz, top, ledge: false, share);
            (look.Tile, tinted) = moss ? (BlockRegistry.MossTile(rock - 1, top), true) : (BlockRegistry.WeatheredTile(rock - 1), false);
        }
        if (s.Water[i] > 0) look.Sky = System.Math.Max(0, 1 - WaterDims * (s.Water[i] + 1 - s.Ground[i]));
        look.Shade = bank ? BankShade : 1;
        if (tinted)
        {
            ref int green = ref s.Green[cz * N + cx];
            if (green == 0)
            {
                float litter = Litter(s, i, cell);
                green = Code(tile, i, leaves: false, litter * 255 >= ColumnClimate.LitterMin ? ColumnClimate.LitterLevel + (cell < 8 ? (int)MathF.Round(litter * 31) : System.Math.Min(31, (int)MathF.Round(litter * 4) * 8)) : Meadow(wx, wz, cell));
            }
            look.Tint = green;
        }
        if ((top || bank) && s.Water[i] == 0 && id != BlockIds.SnowLayer && BlockIds.IsLandCover(id)) look.Growth = Growth(id, tile.Rain[i]) / (top ? 1 : 2);
    }

    private static int Code(FarTile tile, int i, bool leaves, int level) =>
        1 + tile.Temperature[i] + 256 * tile.Rain[i] + (leaves ? 65536 : 0) + ColumnClimate.PatchFactor * level;

    /// <summary>Wiesenfläche wie nahebei; ist die Zelle größer als ihre Flecken, bleibt davon immer weniger.</summary>
    private static int Meadow(int wx, int wz, int cell) =>
        cell > 32 ? 16 : 16 + (int)MathF.Round((ColumnClimate.Patch(wx, wz) - 16) * (cell <= 8 ? 1 : 8f / cell));

    /// <summary>
    /// Jeder Baum hat seinen eigenen Ton. Welcher Baum hier steht, weiß die Kachel nicht: Es zählt der nächste von Punkten, die etwa so weit auseinander liegen wie
    /// Bäume, in groben Zellen wie kleine Gruppen von ihnen.
    /// </summary>
    private static int TreeTone(int wx, int wz, int apart)
    {
        int gx = (int)MathF.Floor(wx / (float)apart), gz = (int)MathF.Floor(wz / (float)apart), tone = 1;
        double best = double.MaxValue;
        for (int z = gz - 1; z <= gz + 1; z++)
        for (int x = gx - 1; x <= gx + 1; x++)
        {
            ulong h = Hashing.Hash(0x7ee4, x, 0, z);
            double px = (x + (h & 255) / 256.0) * apart - wx, pz = (z + (h >> 8 & 255) / 256.0) * apart - wz, far = px * px + pz * pz;
            if (far >= best) continue;
            (best, tone) = (far, 1 + (int)((h >> 16 & 1023) / 1024.0 * 31));
        }
        return tone;
    }

    /// <summary>Laubstreu nach der Dichte der Kronen ringsum (gut acht Blöcke, mindestens eine Zelle weit).</summary>
    private static float Litter(Scratch s, int i, int cell)
    {
        int reach = System.Math.Max(1, 8 / cell), x = i % Row, z = i / Row;
        int x0 = System.Math.Max(0, x - reach), x1 = System.Math.Min(Row, x + reach + 1), z0 = System.Math.Max(0, z - reach), z1 = System.Math.Min(Row, z + reach + 1);
        const int wide = Row + 1;
        int crowns = s.Crowns[z1 * wide + x1] - s.Crowns[z0 * wide + x1] - s.Crowns[z1 * wide + x0] + s.Crowns[z0 * wide + x0];
        return System.Math.Clamp(crowns / (float)((x1 - x0) * (z1 - z0)) * 1.1f, 0, 0.75f);
    }

    /// <summary>Wie dicht hier im Mittel Halme stehen (0–1, wie <see cref="GrowthFrom"/>).</summary>
    private static float Growth(ushort id, byte rain) => Soil.IsGrass(id) ? 0.12f + 0.2f * rain / 255f : 0.06f;

    /// <summary>So verschieden dürfen Zellen sein, die zu einem Rechteck zusammenkommen; es bekommt ihren Mittelwert.</summary>
    private const float ShadeSpan = 0.2f, SkySpan = 0.2f, GrowthSpan = 0.15f;

    private static bool Alike(in Look a, in Look b) =>
        a.Tile == b.Tile && a.Kind == b.Kind && MathF.Abs(a.Shade - b.Shade) <= ShadeSpan && MathF.Abs(a.Sky - b.Sky) <= SkySpan && MathF.Abs(a.Growth - b.Growth) <= GrowthSpan
        && (a.Tint == b.Tint || SameFromAfar(a.Tint, b.Tint));

    /// <summary>Wie <see cref="Sides.SameGreen"/>, nur großzügiger: Was hier eine Fläche wird, ist im Bild wenige Punkte groß.</summary>
    private static bool SameFromAfar(int a, int b)
    {
        if (a < 2 || b < 2) return false;
        (a, b) = (a - 1, b - 1);
        int one = a / ColumnClimate.PatchFactor, two = b / ColumnClimate.PatchFactor;
        return (a >> 16 & 1) == (b >> 16 & 1) && one >= ColumnClimate.LitterLevel == two >= ColumnClimate.LitterLevel && System.Math.Abs(one - two) <= 8
            && System.Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) <= 10 && System.Math.Abs((a & 255) - (b & 255)) <= 10;
    }

    // ---------------- Ins Netz ----------------

    private static void Put(MeshData m, FarKey key, int f, float x0, float y0, float z0, float x1, float y1, float z1, in Look look)
    {
        var face = Faces[f];
        float nx = face.Nx, ny = face.Ny, nz = face.Nz;
        if (look.Kind == SideLook.Bank) (nx, ny, nz) = (nx * BankNormalOut, BankNormalUp, nz * BankNormalOut);
        else if (look.Kind == SideLook.Leaves && f > 1) (nx, ny, nz) = (nx * 0.6f, 0.8f, nz * 0.6f);
        float shade = look.Shade * (look.Kind == SideLook.Plain ? face.Shade : 1);
        int tile = look.Tile, turn = 0;
        bool mirror = false;
        if (Orientations[tile] > 0) (tile, turn, mirror) = Varied(tile, f, default, key.MinX + (int)x0, (int)y0, key.MinZ + (int)z0);
        // Der Überstand gegen aufblitzende Nähte wächst mit der Zelle, im Bild bleibt er gleich klein
        float lap = HorizonLap * key.Cell;
        int b = m.VertexCount;
        for (int c = 0; c < 4; c++)
        {
            int cx = face.Corners[c * 3], cy = face.Corners[c * 3 + 1], cz = face.Corners[c * 3 + 2];
            var (u, v) = FaceUv(f, cx * (x1 - x0), cy * (y1 - y0), cz * (z1 - z0), turn, mirror);
            float px = cx == 0 ? x0 : x1, py = cy == 0 ? y0 : y1, pz = cz == 0 ? z0 : z1;
            if (face.Nx == 0) px += cx == 0 ? -lap : lap;
            if (face.Nz == 0) pz += cz == 0 ? -lap : lap;
            AddVertex(m, px, py, pz, nx, ny, nz, u, v, tile, false, shade, look.Sky, 0);
            m.Tints[^1] = look.Tint;
        }
        for (int k = 0; k < 6; k++) m.Indices.Add(b + MeshParts.TwoSides[k]);
        int thick = (int)MathF.Round(System.Math.Clamp(look.Growth, 0, 1) * GrowthSteps);
        if (thick > 0) AddCover(m, b, GrowthFrom + thick);
    }
}
