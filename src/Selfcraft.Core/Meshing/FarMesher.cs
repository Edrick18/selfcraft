using System.Runtime.InteropServices;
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

    /// <summary>Kronen sind so wellig, dass sie schon in Zellen von 4 Blöcken Stufen bekommen; immer halb so hoch wie die Zelle breit ist.</summary>
    public static int CrownGrain(int cell) => cell / 2;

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

    /// <summary>
    /// Hinter dem Komma der Kachelnummer steht, was der Fern-Shader je Block mit der Kachel darf, wie nahebei (<see cref="TextureAtlas.Orientation"/>): nichts
    /// (Bretter, Mauerwerk), sie spiegeln, sie auch drehen; oder sie ist Laub, auch ungefärbtes. Die Nummer selbst bleibt beim Runden dieselbe.
    /// </summary>
    public const float MarkFixed = 1 / 16f, MarkMirrors = 3 / 16f, MarkTurns = 5 / 16f, MarkLeaves = 7 / 16f;

    /// <summary>Was eine Fläche ausmacht, ehe sie im Netz liegt.</summary>
    private struct Look
    {
        public int Tile, Tint;
        public float Shade, Sky, Growth, Mark;
        public SideLook Kind;
    }

    private sealed class Scratch
    {
        /// <summary>Oberkante des Bodens und des Ganzen samt Krone, Unterkante der Krone, Wasserblock (0 ohne) und Kronen als Summe von Nordwesten her.</summary>
        public readonly int[] Ground = new int[Row * Row], Top = new int[Row * Row], Root = new int[Row * Row], Water = new int[Row * Row], Crowns = new int[(Row + 1) * (Row + 1)];
        public readonly ushort[] Block = new ushort[Row * Row];
        /// <summary>Um so viele Blöcke senken die Kegel der Nadelbäume die Krone einer Zelle (<see cref="Taper"/>).</summary>
        public readonly byte[] Cut = new byte[Row * Row];
        public readonly Look[] Looks = new Look[N * N];
        /// <summary>Farbkennung je Zelle für den Boden und das Laub, 0 = noch nicht gerechnet.</summary>
        public readonly int[] Green = new int[N * N], Leafy = new int[N * N];
        public readonly bool[] Done = new bool[N * N], Hidden = new bool[N * N], Deep = new bool[Row * Row], Crown = new bool[Row * Row];

        /// <summary>Ist unter der Krone Luft? Und so viel Himmelslicht (0–1) kommt dort noch an; 1 unter freiem Himmel.</summary>
        public readonly bool[] Airy = new bool[Row * Row];

        /// <summary>Ist die Krone Fels oder gebaut (<see cref="FarTile.IsSolid"/>)?</summary>
        public readonly bool[] Solid = new bool[Row * Row];
        public readonly float[] Light = new float[Row * Row];
        public readonly int[] Open = new int[Row * Row];
        /// <summary>Schichten der Wände, die in dieser Reihe noch weitergehen.</summary>
        public readonly List<Band> Walls = new();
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
        var (opaque, liquid) = (MeshData.Rent(), MeshData.Rent(liquid: true));
        Survey(tile, s, today);
        if (!Hide(tile.Key, s, real)) return (opaque, liquid);
        Array.Clear(s.Green);
        Array.Clear(s.Leafy);
        AddFlats(tile, s, opaque, Flat.Ground);
        AddFlats(tile, s, opaque, Flat.CrownTop);
        AddFlats(tile, s, opaque, Flat.CrownBottom);
        for (int f = 2; f < 6; f++)
            if ((sides >> f - 2 & 1) != 0) AddSides(tile, s, opaque, f);
        AddStems(tile, s, opaque, sides);
        AddTips(tile, s, opaque, sides);
        AddWater(tile, s, liquid, sides);
        return (opaque, liquid);
    }

    // ---------------- Lage ----------------

    private static void Survey(FarTile tile, Scratch s, ushort[]? today)
    {
        int grain = Grain(tile.Key.Cell), leafy = CrownGrain(tile.Key.Cell);
        bool airy = false;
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
            int top = Rounded(land + tile.Crown[i], leafy);
            root = System.Math.Max(ground, water);
            // An Land deckt auch die niedrigste Krone den Boden, in groben Stufen ohne ihn zu überragen
            s.Crown[i] = tile.Crown[i] > 0 && tile.Leaves[i] != 0 && (top > root || tile.Water[i] == 0);
            s.Top[i] = s.Crown[i] ? System.Math.Max(top, root) : ground;
            // Luft unter der Krone: Sie bleibt mindestens eine Stufe dick
            int bottom = s.Crown[i] && tile.Under[i] > 0 && tile.Key.Level <= FarTile.UnderUntil ? System.Math.Min(Rounded(land + tile.Under[i], leafy), s.Top[i] - leafy) : 0;
            airy |= s.Airy[i] = bottom > root;
            s.Solid[i] = s.Crown[i] && FarTile.IsSolid(tile.Leaves[i]);
            (s.Ground[i], s.Water[i], s.Block[i], s.Root[i]) = (ground, water, block, System.Math.Max(root, bottom));
        }
        if (tile.Key.Level == 0) Taper(tile, s);
        LightUnder(s, tile.Key.Cell, airy);
        for (int z = 0; z < Row; z++)
        for (int x = 0, sum = 0; x < Row; x++)
        {
            int i = z * Row + x;
            if (s.Crown[i] && !s.Solid[i]) sum++;
            s.Crowns[(z + 1) * (Row + 1) + x + 1] = s.Crowns[z * (Row + 1) + x + 1] + sum;
        }
    }

    // ---------------- Nadelbäume ----------------

    /// <summary>
    /// Nadelbäume, deren Kronen nach oben spitz zulaufen. Eine Zelle kennt nur eine Höhe und verliert die schmale Spitze (<c>TerrainGenerator.FarCell</c>), ganze
    /// Bestände standen darum als flache Klötze da. In der feinsten Stufe, die an das echte Land grenzen kann, werden die Zellen darum zum Rand der Krone hin und
    /// weg vom Stamm niedriger, um Anteile ihrer Dicke, und hier und da um einen Block mehr; über dem Stamm steht eine Spitze (<see cref="AddTips"/>).
    /// </summary>
    public static bool IsNeedle(ushort leaves) => leaves is BlockIds.PineLeaves or BlockIds.LarchLeaves or BlockIds.RedwoodLeaves or BlockIds.MedCypressLeaves;

    /// <summary>So viele Blöcke ragt die Spitze eines Nadelbaums über seine Zelle.</summary>
    private const int TipHeight = 1;

    /// <summary>Welcher Anteil der Krone oben fehlt: gleich neben dem Stamm, weiter weg und am Rand.</summary>
    private const float NearDrop = 0.15f, FarDrop = 0.3f, RimDrop = 0.45f;

    private static void Taper(FarTile tile, Scratch s)
    {
        for (int z = 0, i = 0; z < Row; z++)
        for (int x = 0; x < Row; x++, i++)
        {
            s.Cut[i] = 0;
            if (!s.Crown[i] || !IsNeedle(tile.Leaves[i]) || tile.Wood[i] != 0) continue;
            // Je weiter vom Stamm, desto niedriger; ohne Stamm in der Nähe (dichter Bestand) wie gleich daneben
            int near = 0;
            bool rim = false;
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
            {
                int nx = x + dx, nz = z + dz;
                if ((uint)nx >= Row || (uint)nz >= Row) continue;
                int n = nz * Row + nx, d = System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz));
                if (tile.Wood[n] != 0 && IsNeedle(tile.Leaves[n])) near = near == 0 ? d : System.Math.Min(near, d);
                rim |= System.Math.Abs(dx) + System.Math.Abs(dz) == 1 && !s.Crown[n];
            }
            float share = rim ? RimDrop : near > 1 ? FarDrop : NearDrop;
            int ragged = Hashing.Unit(0x7ee5, tile.Key.MinX + (x - 1) * tile.Key.Cell, 0, tile.Key.MinZ + (z - 1) * tile.Key.Cell) < 0.3 ? 1 : 0;
            s.Cut[i] = (byte)System.Math.Min(255, (int)MathF.Round((s.Top[i] - s.Root[i]) * share) + ragged);
        }
        for (int i = 0; i < s.Cut.Length; i++)
            if (s.Cut[i] != 0) s.Top[i] = System.Math.Max(s.Top[i] - s.Cut[i], s.Root[i] + 1);
    }

    /// <summary>Die Spitzen: ein Block breit über dem Stamm, wie nahebei.</summary>
    private static void AddTips(FarTile tile, Scratch s, MeshData m, int sides)
    {
        if (tile.Key.Level != 0) return;
        int cell = tile.Key.Cell;
        for (int cz = 0; cz < N; cz++)
        for (int cx = 0; cx < N; cx++)
        {
            int i = FarTile.At(cx, cz);
            if (tile.Wood[i] == 0 || !s.Crown[i] || s.Hidden[cz * N + cx] || !IsNeedle(tile.Leaves[i])) continue;
            int at = tile.Stem[i], x = cx * cell + (at & 7), z = cz * cell + (at >> 3 & 7), foot = s.Top[i], head = System.Math.Min(foot + TipHeight, WorldConstants.WorldHeight);
            if (head <= foot) continue;
            Paint(tile, s, i, cx, cz, tile.Leaves[i], top: false, out var look);
            for (int f = 2; f < 6; f++)
                if ((sides >> f - 2 & 1) != 0) Put(m, tile.Key, f, x, foot, z, x + 1, head, z + 1, look);
            look.Shade = LeafTop;
            Put(m, tile.Key, 0, x, head - 1, z, x + 1, head, z + 1, look);
        }
    }

    /// <summary>
    /// Himmelslicht unter den Kronen: Je Block Laub darüber fehlt etwas, vom Rand her kommt es je Block um eins schwächer herein; das hellere von beidem zählt,
    /// wie in <see cref="Lighting"/>. Durch die Lücken zwischen und in den Kronen, die eine Zelle nicht kennt, kommt aber viel mehr herein: Gemessen an
    /// fertigen Wäldern fehlen unter jeder Krone gut <see cref="ShadeBase"/> Stufen und mit der Tiefe nur wenig mehr, je gröber die Zelle, desto weniger.
    /// </summary>
    private static void LightUnder(Scratch s, int cell, bool airy)
    {
        Array.Fill(s.Light, 1);
        if (!airy) return;
        const int far = 15;
        for (int i = 0; i < s.Open.Length; i++) s.Open[i] = s.Crown[i] ? far : 0;
        for (int i = 0; i < s.Open.Length; i++) s.Open[i] = System.Math.Min(s.Open[i], System.Math.Min(i % Row > 0 ? s.Open[i - 1] : far, i >= Row ? s.Open[i - Row] : far) + cell);
        for (int i = s.Open.Length - 1; i >= 0; i--) s.Open[i] = System.Math.Min(s.Open[i], System.Math.Min(i % Row < Row - 1 ? s.Open[i + 1] : far, i < s.Open.Length - Row ? s.Open[i + Row] : far) + cell);
        for (int i = 0; i < s.Open.Length; i++)
            if (s.Airy[i] && s.Solid[i]) s.Light[i] = 1 - System.Math.Min(System.Math.Max(s.Open[i] - cell / 2, 1), 12) / 15f; // durch Fels kommt nichts, nur von der Seite
            else if (s.Airy[i]) s.Light[i] = 1 - (ShadeBase + ShadeDeeper / cell * (System.Math.Min(System.Math.Min((s.Top[i] - s.Root[i]) * BlockDef.LeafOpacity, s.Open[i]), 12) - 1)) / 15f;
    }

    private const float ShadeBase = 1.4f, ShadeDeeper = 0.6f;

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

    private enum Flat { Ground, CrownTop, CrownBottom }

    /// <summary>Waagrechte Flächen: der Boden, auch unter Kronen mit Luft darunter, und die Kronen von oben und von unten.</summary>
    private static void AddFlats(FarTile tile, Scratch s, MeshData m, Flat what)
    {
        int cell = tile.Key.Cell, f = what == Flat.CrownBottom ? 1 : 0;
        var heights = what == Flat.Ground ? s.Ground : what == Flat.CrownTop ? s.Top : s.Root;
        for (int cz = 0; cz < N; cz++)
        for (int cx = 0; cx < N; cx++)
        {
            int at = cz * N + cx, i = FarTile.At(cx, cz);
            bool crown = s.Crown[i];
            if (s.Done[at] = s.Hidden[at] || what switch { Flat.Ground => s.Deep[i] || crown && !s.Airy[i], Flat.CrownTop => !crown, _ => !s.Airy[i] }) continue;
            ref var look = ref s.Looks[at];
            if (what == Flat.CrownBottom)
            {
                PaintCrown(tile, s, i, cx, cz, out look);
                look.Sky = s.Light[i];
                if (look.Kind == SideLook.Leaves) look.Shade = LeafUnder;
                continue;
            }
            // Schnee auf der Krone lässt den Boden darunter frei
            bool rock = s.Solid[i];
            Paint(tile, s, i, cx, cz, what == Flat.CrownTop ? s.Block[i] != BlockIds.SnowLayer && !(rock && s.Block[i] == BlockIds.Firn) || tile.Water[i] > 0 ? tile.Leaves[i] : s.Block[i] : crown && tile.Water[i] == 0 ? tile.Top[i] : s.Block[i],
                top: true, out look, y: rock && what == Flat.CrownTop ? s.Top[i] : -1);
            if (what == Flat.Ground) look.Sky *= s.Light[i];
            else if (rock) look.Sky = 1; // auch über Wasser
            // Was höher steht, verdunkelt den Fuß: So viele Stufen, wie der Hang auf der Breite der Zelle hat, liegen in Wirklichkeit in ihr
            float rise = 0;
            foreach (int n in (ReadOnlySpan<int>)[i - 1, i + 1, i - Row, i + Row]) rise += System.Math.Clamp(heights[n] - heights[i], 0, cell) / (float)cell;
            look.Shade = (crown && !rock ? LeafTop : 1) * (1 - StepShade * System.Math.Min(rise, 1.5f));
        }
        for (int cz = 0; cz < N; cz++)
        for (int cx = 0; cx < N; cx++)
        {
            int at = cz * N + cx;
            if (s.Done[at]) continue;
            int height = heights[FarTile.At(cx, cz)], w = 1, h = 1;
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
            Put(m, tile.Key, f, cx * cell, height - 1 + f, cz * cell, (cx + w) * cell, height + f, (cz + h) * cell, look);

            bool Fits(in Look a, int x, int z) => !s.Done[z * N + x] && heights[FarTile.At(x, z)] == height && Alike(a, s.Looks[z * N + x]);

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
            // Boden und Krone, jeweils unter und über der Krone des Nachbarn
            var (ground, high, leaves, crest) = (default(Band), default(Band), default(Band), default(Band));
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
                // Hängt der Nachbar mit Luft darunter, sieht man die Seite auch unter ihm
                bool airy = s.Airy[n], split = airy && !loose && own;
                float dim = airy ? s.Light[n] : 1;
                int below = System.Math.Min(s.Ground[i], split ? s.Root[n] : int.MaxValue);
                int foot = System.Math.Max(split ? s.Ground[n] : low, 0), ledge = split ? low : int.MaxValue;
                if (Layered(tile, s, m, f, line, along, foot, below, dim, ledge)) foot = ledge = int.MaxValue; // steht schon Schicht für Schicht da
                Extend(ref ground, tile, s, m, f, line, along, foot, below, dim, leafy: false);
                Extend(ref high, tile, s, m, f, line, along, ledge, s.Ground[i], 1, leafy: false);
                bool crown = s.Crown[i] && !s.Hidden[cz * N + cx];
                split = crown && airy && !loose;
                Extend(ref leaves, tile, s, m, f, line, along, !crown ? int.MaxValue : loose ? s.Root[i] : System.Math.Max(s.Root[i], split ? s.Ground[n] : s.Top[n]), System.Math.Min(s.Top[i], split ? s.Root[n] : int.MaxValue), split ? dim : 1, leafy: true);
                Extend(ref crest, tile, s, m, f, line, along, split ? System.Math.Max(s.Root[i], s.Top[n]) : int.MaxValue, s.Top[i], 1, leafy: true);
            }
            CloseWalls(tile, s, m, f, line, N, all: true);
            Close(ref ground, tile, m, f, line, N);
            Close(ref high, tile, m, f, line, N);
            Close(ref leaves, tile, m, f, line, N);
            Close(ref crest, tile, m, f, line, N);
        }
    }

    /// <summary>Gleich hohe, gleich aussehende Seiten nebeneinander.</summary>
    private struct Band
    {
        public bool Open;
        public int From, Low, High;
        public Look Look;
        public float Shade, Growth;
        /// <summary>Hat sie auch in der Zelle, um die es gerade geht, noch ein Stück?</summary>
        public bool Goes;
    }

    /// <summary>
    /// Kennt die Kachel die Schichten dieser Wand, zeigt jede ihr eigenes Gestein; sonst falsch. Zu zeichnen ist von <paramref name="foot"/> bis
    /// <paramref name="below"/> und von <paramref name="ledge"/> bis zum Boden der Zelle.
    /// </summary>
    private static bool Layered(FarTile tile, Scratch s, MeshData m, int f, int line, int along, int foot, int below, float dim, int ledge)
    {
        var (dx, dz) = (Faces[f].Nx, Faces[f].Nz);
        var (cx, cz) = dx != 0 ? (line, along) : (along, line);
        int i = FarTile.At(cx, cz), n = FarTile.At(cx + dx, cz + dz), cell = tile.Key.Cell, ground = s.Ground[i];
        var layers = tile.Key.Level <= FarTile.LayersUntil && (foot < below || ledge < ground) ? tile.LayersAt(i) : default;
        bool any = layers.Length > 0 && SideOf(tile, s, i, n, cell) is SideKind.Rock;
        for (int k = 0; k < s.Walls.Count; k++) CollectionsMarshal.AsSpan(s.Walls)[k].Goes = false;
        // Der Firn von heute liegt auf dem Fels, die Schichten kennen ihn nicht
        bool snowy = any && s.Block[i] == BlockIds.Firn;
        int top = snowy && SnowyWall(tile, s, i, n, cell) ? ground - System.Math.Clamp((ground - s.Ground[n]) * 3 / 8, FirnOnRock, 2 * FirnOnRock) : int.MaxValue; // Absätze in der Wand sind auch weiß
        if (top < ground) Layer(BlockIds.Firn, top, ground, bank: false);
        for (int k = 0; any && k < layers.Length; k++)
        {
            // Grenzen auf halbe Zellmaße, damit benachbarte Zellen dieselben haben; die letzte Schicht reicht, so weit man sieht
            int bottom = k == layers.Length - 1 ? 0 : Rounded(layers[k].Low, CrownGrain(cell));
            if (bottom >= top) continue;
            // Gras mitten in der Wand sind kleine Stufen, ganz oben und einen Block hoch ist es die Kante einer Wiese
            ushort block = snowy ? UnderFirn(tile, i, layers[k].Block) : layers[k].Block;
            Layer(block, bottom, top, BlockIds.IsTurf(block) && (k > 0 || bottom < ground - 1));
            top = bottom;
        }
        CloseWalls(tile, s, m, f, line, along, all: false);
        return any;

        void Layer(ushort block, int low, int high, bool bank)
        {
            Paint(tile, s, i, cx, cz, block, top: false, out var look, bank, System.Math.Min(high, ground));
            look.Shade *= FootShade(cell, ground - s.Ground[n]);
            var under = look;
            under.Sky *= dim;
            Piece(System.Math.Max(foot, low), System.Math.Min(below, high), under);
            Piece(System.Math.Max(ledge, low), System.Math.Min(ground, high), look);
        }

        void Piece(int low, int high, in Look look)
        {
            if (low >= high) return;
            foreach (ref var band in CollectionsMarshal.AsSpan(s.Walls))
            {
                if (band.Goes || band.Low != low || band.High != high || !Alike(band.Look, look)) continue;
                (band.Goes, band.Shade, band.Growth) = (true, band.Shade + look.Shade, band.Growth + look.Growth);
                return;
            }
            s.Walls.Add(new Band { Open = true, Goes = true, From = along, Low = low, High = high, Look = look, Shade = look.Shade, Growth = look.Growth });
        }
    }

    /// <summary>So viele Blöcke Firn liegen an steilen Stellen auf dem Fels (<c>TerrainGenerator.ClimateGround</c>).</summary>
    private const int FirnOnRock = 2;

    /// <summary>So viele Blöcke dick liegt Gletschereis (<c>TerrainGenerator.GlacierGround</c>).</summary>
    private const int GlacierDeep = 5;

    private static void CloseWalls(FarTile tile, Scratch s, MeshData m, int f, int line, int along, bool all)
    {
        for (int k = s.Walls.Count - 1; k >= 0; k--)
        {
            var band = s.Walls[k];
            if (band.Goes && !all) continue;
            Close(ref band, tile, m, f, line, along);
            s.Walls.RemoveAt(k);
        }
    }

    private enum SideKind { Rock, Bank, Firn, Ice }

    /// <summary>Was zeigt die Seite einer Zelle zu ihrer Nachbarin? <see cref="SideKind.Bank"/>: Grasböschung, <see cref="SideKind.Ice"/>: Gletscher, nur an hohen Wänden kommt der Fels darunter heraus.</summary>
    private static SideKind SideOf(FarTile tile, Scratch s, int i, int n, int cell)
    {
        int drop = s.Ground[i] - s.Ground[n];
        if (tile.Top[i] == Content.FloraIds.GlacierIce && drop <= System.Math.Max(GlacierDeep, 2 * cell)) return SideKind.Ice;
        // Aus Stufen ab drei Blöcken schaut der Fels, auf allen anderen liegt Firn bis zum Fuß. Wie oft das ist, zählt FarSnowTests an fertigen Hängen: am
        // flachen Hang selten, in großen Zellen, die Stufen verbergen, öfter. Wände zeigen beides übereinander (Layered). Eine Schneeschicht hat keine Seite
        if (s.Block[i] == BlockIds.Firn && !SnowyWall(tile, s, i, n, cell))
        {
            double steep = drop / (double)cell, bare = tile.Key.Level * (0.055 + 0.03 * System.Math.Max(0, 1 - steep / 2)) - 0.02 + 0.16 * steep + 0.36 * System.Math.Max(0, steep - 1.25);
            return Hashing.Unit(0xf1a7, tile.Key.MinX + i % Row * cell, n - i, tile.Key.MinZ + i / Row * cell) < System.Math.Min(System.Math.Max(0.82, 0.2 * steep), bare) ? SideKind.Rock : SideKind.Firn;
        }
        return BlockIds.IsTurf(tile.Top[i]) && s.Water[i] == 0 && s.Water[n] == 0 && drop <= (BlockIds.IsSward(tile.Top[i]) ? 2 : 1) * cell && BlockIds.IsLandCover(tile.Top[n]) ? SideKind.Bank : SideKind.Rock;
    }

    /// <summary>Verschneite Wand, deren Schichten die Kachel kennt: oben zwei bis vier Blöcke Firn, darunter Fels.</summary>
    private static bool SnowyWall(FarTile tile, Scratch s, int i, int n, int cell) =>
        cell <= 2 * FirnOnRock && s.Ground[i] - s.Ground[n] >= System.Math.Max(2 * FirnOnRock, 2 * cell) && tile.LayersAt(i).Length > 0;

    /// <summary>
    /// Was an einem verschneiten Hang herausschaut, wo der Firn nicht hinkommt. Die Kachel kennt den Boden im Sommer; Erde und Gras liegen dort aber immer
    /// unter Firn, frei steht nur Fels: der eigene oder der einer Nachbarin. Ohne Fels ringsum bleibt es weiß.
    /// </summary>
    private static ushort UnderFirn(FarTile tile, int i, ushort block)
    {
        if (Bare(block)) return block;
        foreach (var layer in tile.LayersAt(i))
            if (Bare(layer.Block)) return layer.Block;
        int x = i % Row, z = i / Row;
        for (int reach = 0; reach <= 3; reach++)
        for (int dz = -reach; dz <= reach; dz++)
        for (int dx = -reach; dx <= reach; dx++)
        {
            if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) != reach || (uint)(x + dx) >= Row || (uint)(z + dz) >= Row) continue;
            if (tile.Flank[(z + dz) * Row + x + dx] is var near && Bare(near)) return near;
        }
        return BlockIds.Firn;

        static bool Bare(ushort id) => id == BlockIds.Stone || BlockRegistry.IsRock(id);
    }

    /// <summary>Je Block Höhe eine eigene Stufe, solange der Hang nicht steiler ist; an Wänden ist nur der Fuß dunkler.</summary>
    private static float FootShade(int cell, int drop) => 1 - StepShade * System.Math.Min(1, cell / (float)System.Math.Max(1, drop));

    private static void Extend(ref Band band, FarTile tile, Scratch s, MeshData m, int f, int line, int along, int low, int high, float light, bool leafy)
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
        if (leafy) PaintCrown(tile, s, i, cx, cz, out look);
        else
        {
            var kind = SideOf(tile, s, i, n, cell);
            Paint(tile, s, i, cx, cz, kind == SideKind.Firn ? BlockIds.Firn : kind is SideKind.Bank or SideKind.Ice ? tile.Top[i] : s.Block[i] == BlockIds.Firn ? UnderFirn(tile, i, tile.Flank[i]) : tile.Flank[i], top: false, out look, kind == SideKind.Bank);
            look.Shade *= FootShade(cell, s.Ground[i] - s.Ground[n]); // was die Zelle an dieser Kante wirklich fällt; Schürzen darunter sieht niemand
        }
        look.Sky *= light;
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

    // ---------------- Stämme ----------------

    private static void AddStems(FarTile tile, Scratch s, MeshData m, int sides)
    {
        if (tile.Key.Level > FarTile.WoodUntil) return;
        int cell = tile.Key.Cell;
        for (int cz = 0; cz < N; cz++)
        for (int cx = 0; cx < N; cx++)
        {
            int i = FarTile.At(cx, cz);
            if (tile.Wood[i] == 0 || s.Hidden[cz * N + cx]) continue;
            // Unter einer Krone bis an ihre Unterkante, sonst so hoch, wie die Kachel sagt
            int low = s.Deep[i] ? s.Water[i] : s.Ground[i], high = s.Airy[i] ? s.Root[i] : s.Crown[i] ? 0 : tile.Ground[i] + 1 + tile.Under[i];
            if (high <= low) continue;
            int at = tile.Stem[i], x = cx * cell + (at & 7), z = cz * cell + (at >> 3 & 7), wide = (at >> 6 & 1) + 1;
            Paint(tile, s, i, cx, cz, tile.Wood[i], top: false, out var look);
            look.Sky = s.Light[i];
            for (int f = 2; f < 6; f++)
                if ((sides >> f - 2 & 1) != 0) Put(m, tile.Key, f, x, low, z, x + wide, high, z + wide, look);
            if (!s.Crown[i]) Put(m, tile.Key, 0, x, high - 1, z, x + wide, high, z + wide, look);
        }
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
            int tide = tile.Tide[FarTile.At(cx, cz)];
            bool even = EvenTide(tile, cx, cz, tide);
            while (even && cx + w < N && Fits(cx + w, cz)) w++;
            while (even && cz + h < N && Whole(cz + h)) h++;
            int first = m.VertexCount;
            for (int z = cz; z < cz + h; z++) Array.Fill(s.Done, true, z * N + cx, w);
            Put(m, tile.Key, 0, cx * cell, level, cz * cell, (cx + w) * cell, level + WaterLine, (cz + h) * cell, look);
            MarkTide(tile, m, first);

            bool Fits(int x, int z) => !s.Done[z * N + x] && s.Water[FarTile.At(x, z)] == level && tile.Tide[FarTile.At(x, z)] == tide && EvenTide(tile, x, z, tide);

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
            int first = m.VertexCount;
            Put(m, tile.Key, f, cx * cell, low, cz * cell, (cx + 1) * cell, high, (cz + 1) * cell, look);
            if (tile.Tide[i] > 0) MarkTide(tile, m, first);
        }
    }

    /// <summary>Wirken Ebbe und Flut in allen Zellen mit Meer ringsum gleich? Dann dürfen Flächen zusammenwachsen.</summary>
    private static bool EvenTide(FarTile tile, int cx, int cz, int tide)
    {
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            if (FarTile.At(cx + dx, cz + dz) is var i && tile.Water[i] == WorldConstants.SeaLevel && tile.Tide[i] != tide) return false;
        return true;
    }

    /// <summary>
    /// Wie das Meer an den Ecken einer Fläche geht (<see cref="Tides.CodeOf"/>): das Mittel der Zellen mit Meer, die sich die Ecke teilen. So haben Nachbarn
    /// dort denselben Wert und es bleibt kein Spalt.
    /// </summary>
    private static void MarkTide(FarTile tile, MeshData m, int first)
    {
        int cell = tile.Key.Cell;
        for (int v = first; v < m.VertexCount; v++)
        {
            int cx = (int)MathF.Round(m.Positions[v * 3] / cell), cz = (int)MathF.Round(m.Positions[v * 3 + 2] / cell), n = 0;
            double share = 0, mean = 0;
            for (int k = 0; k < 4; k++)
            {
                int i = FarTile.At(System.Math.Clamp(cx - (k & 1), -1, N), System.Math.Clamp(cz - (k >> 1), -1, N));
                if (tile.Water[i] != WorldConstants.SeaLevel) continue;
                share += tile.Tide[i];
                mean += tile.Temperature[i];
                n++;
            }
            if (n == 0 || share == 0) continue;
            m.Tints[v] = Tides.CodeOf(share / n / 255, ColumnClimate.MinTemperature + (mean / n - 1) / 254 * (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature));
        }
    }

    // ---------------- Farbe und Licht ----------------

    /// <summary>
    /// Mittlerer Eckenschatten einer Fläche, an deren einer Kante eine Stufe steht (<see cref="AoLevels"/>); ferner die Helligkeit von Kronen oben und an den
    /// Seiten samt dem Schatten, den ihre Blätter sich gegenseitig geben.
    /// </summary>
    private const float StepShade = 0.21f, LeafTop = 0.95f, LeafSide = 0.85f, LeafUnder = 0.6f;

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

    private static void Paint(FarTile tile, Scratch s, int i, int cx, int cz, ushort id, bool top, out Look look, bool bank = false, int y = -1)
    {
        var def = BlockRegistry.Get(id);
        int cell = tile.Key.Cell, wx = tile.Key.MinX + cx * cell + cell / 2, wz = tile.Key.MinZ + cz * cell + cell / 2;
        bool leaves = def.Material == BlockMaterial.Leaves, tinted = def.SeasonTinted;
        look = new Look { Tile = top ? def.TileTop : def.TileSide, Sky = 1, Shade = LeafSide, Kind = leaves ? SideLook.Leaves : bank ? SideLook.Bank : SideLook.Plain };
        if (leaves)
        {
            look.Mark = MarkLeaves;
            if (!tinted) return;
            ref int tone = ref s.Leafy[cz * N + cx];
            if (tone == 0) tone = Code(tile, i, leaves: true, TreeTone(wx, wz, System.Math.Max(8, cell * 2)));
            look.Tint = tone;
            return;
        }
        if (id == BlockIds.SnowLayer) (look.Tile, tinted) = (Snow, false);
        else if (bank) (look.Tile, tinted) = BlockIds.IsSward(id) ? (BlockRegistry.TileGrassBank, true) : (def.TileTop, false);
        else if (RockOf[id] is > 0 and var rock)
        {
            // Fels unter freiem Himmel ist verwittert, nach denselben Regeln wie nahebei bemoost (AddFace)
            double warm = (tile.Temperature[i] - 1) / 254.0 * (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature) + ColumnClimate.MinTemperature - Climate.HeightCooling(s.Ground[i]);
            double share = System.Math.Clamp((warm - MossColdest) / (MossFull - MossColdest), 0, 1);
            bool moss = s.Water[i] == 0 && tile.Rain[i] >= MossMinRain * 255 && MossAt(wx, y < 0 ? s.Ground[i] : y, wz, top, ledge: false, share);
            (look.Tile, tinted) = moss ? (BlockRegistry.MossTile(rock - 1, top), true) : (BlockRegistry.WeatheredTile(rock - 1), false);
        }
        if (s.Water[i] > 0) look.Sky = System.Math.Max(0, 1 - WaterDims * (s.Water[i] + 1 - s.Ground[i]));
        look.Shade = bank ? BankShade : 1;
        if (tinted)
        {
            ref int green = ref s.Green[cz * N + cx];
            if (green == 0)
            {
                float litter = Litter(tile, s, i, cell);
                green = Code(tile, i, leaves: false, litter * 255 >= ColumnClimate.LitterMin ? ColumnClimate.LitterLevel + (cell < 8 ? (int)MathF.Round(litter * 31) : System.Math.Min(31, (int)MathF.Round(litter * 4) * 8)) : Meadow(wx, wz, cell));
            }
            look.Tint = green;
        }
        if ((top || bank) && s.Water[i] == 0 && id != BlockIds.SnowLayer && BlockIds.IsLandCover(id)) look.Growth = Growth(tile, s, i, cell, id) / (top ? 1 : 2);
        look.Mark = Orientations[look.Tile] switch { 0 or 4 => MarkFixed, 2 or 5 => MarkTurns, _ => MarkMirrors };
    }

    /// <summary>Eine Krone von der Seite oder von unten: Laub, oder was an einem Felsbogen oder Dach dort sitzt.</summary>
    private static void PaintCrown(FarTile tile, Scratch s, int i, int cx, int cz, out Look look)
    {
        Paint(tile, s, i, cx, cz, s.Solid[i] ? tile.Flank[i] : tile.Leaves[i], top: false, out look, y: s.Solid[i] ? s.Root[i] : -1);
        if (s.Solid[i]) look.Sky = 1;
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

    private static float Litter(FarTile tile, Scratch s, int i, int cell) => tile.Key.Level <= FarTile.LitterUntil ? tile.Litter[i] / 31f : Litter(s, i, cell);

    /// <summary>Laubstreu, wo die Kachel sie nicht kennt, nach der Dichte der Kronen ringsum (gut acht Blöcke, mindestens eine Zelle weit).</summary>
    private static float Litter(Scratch s, int i, int cell)
    {
        int reach = System.Math.Max(1, 8 / cell), x = i % Row, z = i / Row;
        int x0 = System.Math.Max(0, x - reach), x1 = System.Math.Min(Row, x + reach + 1), z0 = System.Math.Max(0, z - reach), z1 = System.Math.Min(Row, z + reach + 1);
        const int wide = Row + 1;
        int crowns = s.Crowns[z1 * wide + x1] - s.Crowns[z0 * wide + x1] - s.Crowns[z1 * wide + x0] + s.Crowns[z0 * wide + x0];
        return System.Math.Clamp(crowns / (float)((x1 - x0) * (z1 - z0)) * 1.1f, 0, 0.75f);
    }

    /// <summary>
    /// Wie dicht hier im Mittel Halme stehen (0–1, wie <see cref="GrowthFrom"/>), an fertigem Land gemessen: auf Wiesen fast auf jedem zweiten Block, in Steppe
    /// und Sumpf mehr, an Stufen auch, im Wald umso weniger, je mehr Laub liegt. Die einzelnen dichten und lichten Stellen einer Wiese kennt die Kachel nicht.
    /// </summary>
    private static float Growth(FarTile tile, Scratch s, int i, int cell, ushort id)
    {
        if (!BlockIds.IsSward(id)) return 0.06f;
        float rain = tile.Rain[i] / 255f, y = s.Ground[i];
        float open = 0.44f + 0.2f * System.Math.Clamp((0.32f - rain) / 0.16f, 0, 1) + 0.22f * System.Math.Clamp((rain - 0.76f) / 0.08f, 0, 1);
        float drop = System.Math.Max(System.Math.Max(MathF.Abs(s.Ground[i + 1] - y), MathF.Abs(s.Ground[i - 1] - y)), System.Math.Max(MathF.Abs(s.Ground[i + Row] - y), MathF.Abs(s.Ground[i - Row] - y)));
        return (open + 0.17f * System.Math.Min(1, 2 * drop / cell)) * (1 - 0.56f * System.Math.Min(1, 1.7f * Litter(tile, s, i, cell)));
    }

    /// <summary>So verschieden dürfen Zellen sein, die zu einem Rechteck zusammenkommen; es bekommt ihren Mittelwert.</summary>
    private const float ShadeSpan = 0.2f, SkySpan = 0.09f, GrowthSpan = 0.2f; // Himmel: Schatten unter Kronen bleibt von offenem Boden getrennt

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
            m.Layers[^1] = tile + look.Mark;
            m.Tints[^1] = look.Tint;
        }
        for (int k = 0; k < 6; k++) m.Indices.Add(b + MeshParts.TwoSides[k]);
        int thick = (int)MathF.Round(System.Math.Clamp(look.Growth, 0, 1) * GrowthSteps);
        if (thick > 0) AddCover(m, b, GrowthFrom + thick);
    }
}
