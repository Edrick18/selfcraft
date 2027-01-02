namespace Selfcraft.Core.World;

/// <summary>
/// Licht in einem quaderförmigen Ausschnitt der Welt, getrennt nach Himmelslicht und Blocklicht (je 0–15).
///
/// Himmelslicht fällt ungeschwächt senkrecht nach unten, bis es auf einen Block trifft, der Licht schluckt,
/// und breitet sich von dort mit 1 je Block aus. Blocklicht (Fackeln) breitet sich in alle Richtungen mit 1 je Block aus.
/// Laub und Wasser schwächen zusätzlich, feste Blöcke lassen nichts durch.
///
/// Weil Licht höchstens 15 Blöcke weit reicht, ist der Wert einer Stelle genau, wenn der Ausschnitt
/// mindestens 15 Blöcke um sie herum enthält. Die Tageszeit steckt nicht darin: Das Himmelslicht wird
/// erst beim Zeichnen mit der Helligkeit des Tages verrechnet, deshalb muss bei Tag und Nacht nichts neu berechnet werden.
///
/// Umbau Schritt 7, Teil 3: Gemeißelte Blöcke mit offenen Seiten (<see cref="Chiseled.OpenFaces"/>) lassen Licht nur über diese Seiten
/// herein und hinaus und schlucken dabei <see cref="Chiseled.PassOpacity"/>; ohne offene Seiten schlucken sie alles wie der volle Block.
/// Bauteile (<see cref="Built"/>: Treppen, Halbblöcke, Dächer) schlucken selbst nichts, halten das Licht aber überall dort auf, wo ihr
/// Körper an die Blockgrenze reicht: je Seite zählen vier Viertel, zwischen zwei Blöcken müssen auf beiden Seiten dieselben Viertel offen
/// sein (<see cref="Built.Gaps"/>).
/// </summary>
public sealed partial class LightRegion
{
    public const int MaxLight = 15;

    /// <summary>
    /// So hell darf eine Quelle sein. Eine Stufe über <see cref="MaxLight"/> macht ihre Nachbarn so hell wie sie selbst: Ihr Licht reicht einen Block
    /// weiter, bis in 15 Blöcke Abstand, und damit genau noch in den <see cref="Margin"/>.
    /// </summary>
    public const int MaxEmission = MaxLight + 1;

    /// <summary>Rand, den ein Ausschnitt um den Bereich braucht, dessen Licht stimmen soll.</summary>
    public const int Margin = MaxLight;

    public readonly int X0, Y0, Z0, SX, SY, SZ;
    public readonly ushort[] Blocks;
    public readonly byte[] Sky;
    public readonly byte[] Block;

    /// <summary>
    /// Anteil kühlen Lichts am Blocklicht je Stelle (0 warm wie Feuer, 255 ganz von Leuchtpilzen und Glühwürmchen); null, wenn kein
    /// solches Licht den Kern des Ausschnitts erreicht (<see cref="ReachesCore"/>) oder niemand danach gefragt hat
    /// (<see cref="ComputeLight"/>). Gilt nur im Kern. Nur für die Farbe im Bild, die Stärke steht unverändert in <see cref="Block"/>.
    /// </summary>
    public byte[]? Cool { get; private set; }

    /// <summary>
    /// Anteil elektrischen Lichts am warmen Blocklicht je Stelle (0 Feuer, 255 ganz von Lampen am Strom): Es brennt ruhig, Feuerlicht
    /// flackert. Null und gültig wie <see cref="Cool"/>; auch nur für das Bild.
    /// </summary>
    public byte[]? Steady { get; private set; }

    /// <summary>
    /// Teil 3: offene Seiten der gemeißelten Blöcke und der Bauteile im Ausschnitt, die Licht durchlassen; null: keine. Index → vier Bits je
    /// Seite (<see cref="Built.Gaps"/>; beim gemeißelten Block alle vier oder keins), ab Bit 24 was der Block selbst schluckt.
    /// </summary>
    private Dictionary<int, int>? _open;

    /// <summary>Gemeißelte Blöcke mit Wasser in den Hohlräumen: Index → Wasserstufe; null: keine. Sonst stünde um ein Wrack im Meer eine Wand aus Wasserflächen.</summary>
    private Dictionary<int, byte>? _soaked;

    /// <summary>Steht an dieser Stelle Wasser in einem gemeißelten Block? Mit <paramref name="brim"/> nur, wenn es so hoch steht wie in einem Wasserblock.</summary>
    public bool Soaked(int i, bool brim) => _soaked is not null && _soaked.TryGetValue(i, out byte level) && (level == 0 || !brim);

    private const int PassShift = 24;

    /// <summary>Kennungen, die in <see cref="_open"/> stehen können: spart das Nachschlagen für alle übrigen.</summary>
    private static readonly bool[] Formed = [.. Enumerable.Range(0, ushort.MaxValue + 1).Select(i => Chiseled.Is((ushort)i) || Built.Is((ushort)i))];

    private bool HasForm(int i, out int open)
    {
        open = 0;
        return _open is not null && Formed[Blocks[i]] && _open.TryGetValue(i, out open);
    }

    /// <summary>Wie viel Licht die Stelle schluckt, mit der Form gemeißelter Blöcke und Bauteile.</summary>
    public int OpacityAt(int i) => HasForm(i, out int open) ? open >> PassShift : BlockRegistry.Opacity(Blocks[i]);

    /// <summary>Offene Viertel der Seite <paramref name="face"/> (Reihenfolge wie <see cref="Chiseled.FaceUp"/> …) an dieser Stelle; ohne eigene Form alle.</summary>
    private int Gap(int i, int face) => HasForm(i, out int open) ? open >> 4 * face & 15 : 15;

    /// <summary>Füllt eine Treppe oder ein Halbblock (<see cref="Shapes"/>) dieses Achtel der Stelle? Andere Blöcke: nein, auch volle.</summary>
    public bool ShapeFills(int i, int hx, int hy, int hz) =>
        Blocks[i] >= BlockIds.ShapesFrom && Shapes.Is(Blocks[i]) && (Gap(i, hy == 1 ? 0 : 1) >> (hx + 2 * hz) & 1) == 0;

    /// <summary>Deckt ein Bauteil an dieser Stelle die ganze Seite <paramref name="face"/> zu? Der Schornstein oben und unten nicht: Durch sein Loch sieht man, was dahinter liegt.</summary>
    public bool ShapeCovers(int i, int face) =>
        Blocks[i] >= BlockIds.ShapesFrom && Shapes.Is(Blocks[i]) && Gap(i, face) == 0 && (face > 1 || !Shapes.IsChimney(Blocks[i]));

    private LightRegion(int x0, int y0, int z0, int sx, int sy, int sz)
    {
        X0 = x0; Y0 = y0; Z0 = z0; SX = sx; SY = sy; SZ = sz;
        int n = sx * sy * sz;
        if (Spare.TryGetValue(n, out var spare) && spare.TryTake(out var old))
        {
            (Blocks, Sky, Block) = old; // die Blöcke überschreibt CopyBlocks alle
            Array.Clear(Sky);
            Array.Clear(Block);
            return;
        }
        Blocks = new ushort[n];
        Sky = new byte[n];
        Block = new byte[n];
    }

    // Ein Ausschnitt um einen Chunk ist gut ein Megabyte groß. Für jedes Netz einen neuen anzulegen, ließ beim Laufen die Speicherbereinigung ständig anspringen.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, System.Collections.Concurrent.ConcurrentBag<(ushort[], byte[], byte[])>> Spare = [];
    [ThreadStatic] private static Queue<int>? _queue;

    /// <summary>Gibt die Felder für den nächsten Ausschnitt frei. Nur aufrufen, wenn niemand diesen hier noch liest.</summary>
    public void Recycle()
    {
        var spare = Spare.GetOrAdd(Blocks.Length, static _ => []);
        // Unterwegs sind die laufenden Netzbauten, die vorgezogenen und die fertigen, die noch auf ihr Zeigen warten
        if (spare.Count < 2 * Meshing.MeshData.MostSpare) spare.Add((Blocks, Sky, Block));
        if (Cool is { } cool && SpareTones.Count < Meshing.MeshData.MostSpare) SpareTones.Add(cool);
        if (_stain is { } stain && SpareTones.Count < Meshing.MeshData.MostSpare) SpareTones.Add(stain);
        if (Steady is { } steady && SpareTones.Count < Meshing.MeshData.MostSpare) SpareTones.Add(steady);
    }

    private static readonly System.Collections.Concurrent.ConcurrentBag<byte[]> SpareTones = [];

    /// <summary>Gibt den Vorrat her, wenn keine Welt mehr offen ist.</summary>
    public static void DropSpare()
    {
        Spare.Clear();
        SpareTones.Clear();
    }

    public int Index(int lx, int ly, int lz) => (ly * SZ + lz) * SX + lx;

    public bool Contains(int x, int y, int z) =>
        (uint)(x - X0) < (uint)SX && (uint)(y - Y0) < (uint)SY && (uint)(z - Z0) < (uint)SZ;

    /// <summary>Block an einer Weltposition (muss im Ausschnitt liegen).</summary>
    public ushort BlockAt(int x, int y, int z) => Blocks[Index(x - X0, y - Y0, z - Z0)];

    public int SkyAt(int x, int y, int z) => Sky[Index(x - X0, y - Y0, z - Z0)];

    public int BlockLightAt(int x, int y, int z) => Block[Index(x - X0, y - Y0, z - Z0)];

    /// <summary>Kopiert die Blöcke des Ausschnitts und berechnet das Licht. Fehlende Chunks zählen als Luft.</summary>
    public static LightRegion Compute(IChunkSource source, int x0, int y0, int z0, int sx, int sy, int sz)
    {
        var r = Copy(source, x0, y0, z0, sx, sy, sz);
        r.ComputeLight(source);
        return r;
    }

    /// <summary>Kopiert nur die Blöcke; das Licht folgt mit <see cref="ComputeLight"/>, falls es gebraucht wird.</summary>
    public static LightRegion Copy(IChunkSource source, int x0, int y0, int z0, int sx, int sy, int sz)
    {
        var r = new LightRegion(x0, y0, z0, sx, sy, sz);
        r.CopyBlocks(source);
        return r;
    }

    /// <param name="tones">Auch <see cref="Cool"/> und <see cref="Steady"/> füllen (für den Flächenbau; die Spielregeln brauchen es nicht).</param>
    public void ComputeLight(IChunkSource source, bool tones = false)
    {
        ComputeSky(source);
        if (tones) ComputeStain(source); // gefärbte Fenster (Lighting.Stain.cs)
        ComputeBlockLight(tones);
    }

    /// <summary>Licht an einer einzelnen Stelle, etwa für das Erscheinen von Monstern.</summary>
    public static (int Sky, int Block) At(IChunkSource source, int x, int y, int z)
    {
        if (y < 0) return (0, 0);
        if (y >= WorldConstants.WorldHeight) return (MaxLight, 0);
        const int m = Margin;
        var r = Compute(source, x - m, y - m, z - m, 2 * m + 1, 2 * m + 1, 2 * m + 1);
        var light = (r.SkyAt(x, y, z), r.BlockLightAt(x, y, z));
        r.Recycle();
        return light;
    }

    /// <summary>
    /// Wie <see cref="At"/> für mehrere Stellen, aber nebenher: Eine Stelle kostet bis zu 3 ms, zu viel für den Haupt-Thread. Die Chunks
    /// ringsum werden beim Aufruf eingesammelt, denn das Wörterbuch der Welt gehört dem rufenden Thread; nach oben alle bis zum Himmel
    /// (<see cref="SkyAbove"/>), sonst stünde eine Höhle unter fernem Dach im Tageslicht.
    /// </summary>
    public static Task<(int Sky, int Block)[]> AtLater(IChunkSource source, IReadOnlyList<Math.BlockPos> places)
    {
        var set = new ChunkSet();
        const int m = Margin, shift = WorldConstants.ChunkShift;
        foreach (var p in places)
            for (int cy = System.Math.Max(0, (p.Y - m) >> shift); cy < WorldConstants.ChunkColumnHeight; cy++)
            for (int cz = (p.Z - m) >> shift; cz <= (p.Z + m) >> shift; cz++)
            for (int cx = (p.X - m) >> shift; cx <= (p.X + m) >> shift; cx++)
                if (source.GetChunk(new Math.ChunkPos(cx, cy, cz)) is { } chunk) set.Add(chunk);
        var at = places.ToArray();
        return Task.Run(() =>
        {
            var light = new (int Sky, int Block)[at.Length];
            for (int i = 0; i < at.Length; i++) light[i] = At(set, at[i].X, at[i].Y, at[i].Z);
            return light;
        });
    }

    // ---------------- Blöcke ----------------

    private void CopyBlocks(IChunkSource source)
    {
        const int S = WorldConstants.ChunkSize, M = WorldConstants.ChunkMask, Sh = WorldConstants.ChunkShift;
        int cx0 = X0 >> Sh, cx1 = (X0 + SX - 1) >> Sh;
        int cy0 = Y0 >> Sh, cy1 = (Y0 + SY - 1) >> Sh;
        int cz0 = Z0 >> Sh, cz1 = (Z0 + SZ - 1) >> Sh;
        for (int cy = cy0; cy <= cy1; cy++)
        for (int cz = cz0; cz <= cz1; cz++)
        for (int cx = cx0; cx <= cx1; cx++)
        {
            // Überlappung von Chunk und Ausschnitt in Weltkoordinaten
            int ax = System.Math.Max(X0, cx * S), bx = System.Math.Min(X0 + SX, cx * S + S);
            int ay = System.Math.Max(Y0, cy * S), by = System.Math.Min(Y0 + SY, cy * S + S);
            int az = System.Math.Max(Z0, cz * S), bz = System.Math.Min(Z0 + SZ, cz * S + S);

            Chunk? chunk = null;
            ushort fill;
            if (cy < 0) fill = BlockIds.Bedrock;
            else if (cy >= WorldConstants.ChunkColumnHeight) fill = BlockIds.Air;
            else
            {
                chunk = source.GetChunk(new Math.ChunkPos(cx, cy, cz));
                fill = chunk is null ? BlockIds.Air : chunk.IsUniform ? chunk.UniformBlock : BlockIds.Air;
                if (chunk is not null && chunk.IsUniform) chunk = null;
            }
            var data = chunk is null ? default : chunk.Blocks;
            if (chunk is not null && data.IsEmpty)
            {
                fill = chunk.UniformBlock;
                chunk = null;
            }

            for (int y = ay; y < by; y++)
            for (int z = az; z < bz; z++)
            {
                int row = Index(ax - X0, y - Y0, z - Z0);
                if (chunk is null)
                {
                    Blocks.AsSpan(row, bx - ax).Fill(fill); // auch Luft: In wiederverwendeten Feldern steht noch der letzte Ausschnitt
                    continue;
                }
                data.Slice(Chunk.Index(ax & M, y & M, z & M), bx - ax).CopyTo(Blocks.AsSpan(row));
            }

            if (chunk?.Wet is { Count: > 0 } wet)
                foreach (var (index, level) in wet)
                {
                    int x = cx * S + index % S, z = cz * S + index / S % S, y = cy * S + index / (S * S);
                    if (x < ax || x >= bx || y < ay || y >= by || z < az || z >= bz) continue;
                    (_soaked ??= new Dictionary<int, byte>())[Index(x - X0, y - Y0, z - Z0)] = level;
                }

            // Teil 3: gemeißelte Blöcke mit offenen Seiten
            if (chunk?.Shapes is { Count: > 0 } shapes)
                foreach (var (index, bits) in shapes)
                {
                    int x = cx * S + index % S, z = cz * S + index / S % S, y = cy * S + index / (S * S);
                    if (x < ax || x >= bx || y < ay || y >= by || z < az || z >= bz) continue;
                    if (Blocks[Index(x - X0, y - Y0, z - Z0)] is var cut && (cut == BlockIds.Construct || MoreCuts.PassesLight(cut))) continue; // der offene Rahmen lässt überall Licht hindurch, Glas auch
                    int open = Chiseled.OpenFaces(bits);
                    if (open == 0) continue;
                    int gaps = Chiseled.PassOpacity << PassShift;
                    for (int f = 0; f < 6; f++)
                        if ((open >> f & 1) != 0) gaps |= 15 << 4 * f;
                    (_open ??= new Dictionary<int, int>())[Index(x - X0, y - Y0, z - Z0)] = gaps;
                }
        }
        AddParts();
    }

    /// <summary>
    /// Bauteile mit ihren offenen Vierteln eintragen. Was außerhalb des Ausschnitts steht, zählt als Luft; eine Treppe am Rand kann darum
    /// gerade statt über Eck gelten. Bis zu den Stellen, deren Licht stimmen soll, sind es aber <see cref="Margin"/> Blöcke, so weit reicht kein Licht.
    /// </summary>
    private void AddParts()
    {
        AddParts(BlockIds.ShapesFrom, (ushort)(BlockIds.BuiltEnd - 1));
        AddParts(BlockIds.Shapes2From, (ushort)(BlockIds.Shapes2End - 1)); // zweiter Formenbereich
        AddParts(Content.GardenIds.ShapesFrom, Content.GardenIds.ShapesEnd - 1); // dritter
        AddParts(BlockIds.Roofs2From, (ushort)(BlockIds.Roofs2End - 1)); // zweiter Dachbereich
    }

    private void AddParts(ushort first, ushort last)
    {
        int lx = 0, ly = 0, lz = 0;
        Func<int, int, int, ushort>? near = null;
        for (int i = 0; i < Blocks.Length; i++)
        {
            int step = Blocks.AsSpan(i).IndexOfAnyInRange(first, last);
            if (step < 0) return;
            i += step;
            if (!Built.Is(Blocks[i])) continue;
            lx = i % SX; lz = i / SX % SZ; ly = i / (SX * SZ);
            near ??= (dx, dy, dz) => (uint)(lx + dx) < (uint)SX && (uint)(ly + dy) < (uint)SY && (uint)(lz + dz) < (uint)SZ
                ? Blocks[Index(lx + dx, ly + dy, lz + dz)] : BlockIds.Air;
            (_open ??= new Dictionary<int, int>())[i] = Built.Gaps(Blocks[i], near); // schluckt selbst nichts
        }
    }

    // ---------------- Himmelslicht ----------------

    private void ComputeSky(IChunkSource source)
    {
        var queue = _queue ??= new Queue<int>(8192); // Spread leert sie
        int layer = SX * SZ;

        // 1. Senkrecht: offene Säulen von oben bis zum ersten Block, der Licht schluckt, auf 15.
        for (int lz = 0; lz < SZ; lz++)
        for (int lx = 0; lx < SX; lx++)
        {
            int v = SkyAbove(source, X0 + lx, Z0 + lz);
            if (v <= 1) continue;
            // Grafik-Plan, Teil 17: durch Laub gefiltert geht es weiter, darunter in Luft ohne Verlust (sonst wurde der Waldboden
            // unter hohen Bäumen mit jedem Block Stamm dunkler); an Wasser und allem anderen, das Licht schluckt, endet die Säule
            int gap = 15; // offene Viertel nach unten aus dem Block darüber
            for (int ly = SY - 1; ly >= 0; ly--)
            {
                int i = Index(lx, ly, lz);
                int opacity = OpacityAt(i);
                if (opacity >= MaxLight || opacity > 0 && !Trees.IsLeaves(Blocks[i])) break;
                if (_open is not null)
                {
                    if ((gap & Gap(i, 0)) == 0) break; // Bauteile halten den Himmel ab
                    gap = Gap(i, 1);
                }
                v -= opacity;
                if (v <= 1) break;
                Sky[i] = (byte)v;
            }
        }

        // 2. Startpunkte: helle Stellen, neben denen es dunkler ist.
        for (int ly = 0; ly < SY; ly++)
        for (int lz = 0; lz < SZ; lz++)
        for (int lx = 0; lx < SX; lx++)
        {
            int i = Index(lx, ly, lz);
            int v = Sky[i];
            if (v <= 1) continue;
            if ((lx > 0 && NeedsLight(i - 1, v)) || (lx < SX - 1 && NeedsLight(i + 1, v)) ||
                (lz > 0 && NeedsLight(i - SX, v)) || (lz < SZ - 1 && NeedsLight(i + SX, v)) ||
                (ly > 0 && NeedsLight(i - layer, v)) || (ly < SY - 1 && NeedsLight(i + layer, v)))
                queue.Enqueue(i);
        }

        Spread(Sky, queue, skyRule: true);
    }

    private bool NeedsLight(int i, int from) => Sky[i] < from - 1 && OpacityAt(i) < MaxLight;

    /// <summary>
    /// Himmelslicht, mit dem die Säule oben in den Ausschnitt fällt: 15, wenn darüber nichts Licht schluckt; Grafik-Plan, Teil 17:
    /// liegt darüber nur Laub (eine Krone über dem Rand des Ausschnitts), um dessen Dämpfung weniger; sonst 0.
    /// </summary>
    private int SkyAbove(IChunkSource source, int x, int z)
    {
        int top = Y0 + SY;
        if (top >= WorldConstants.WorldHeight) return MaxLight;
        const int M = WorldConstants.ChunkMask, Sh = WorldConstants.ChunkShift;
        int cx = x >> Sh, cz = z >> Sh, v = MaxLight;
        for (int cy = WorldConstants.ChunkColumnHeight - 1; cy >= System.Math.Max(0, top >> Sh); cy--)
        {
            var c = source.GetChunk(new Math.ChunkPos(cx, cy, cz));
            if (c is null) continue;
            int blockerTop = c.TopLightBlocker(x & M, z & M); // 1 + höchste schluckende Stelle
            int from = cy == top >> Sh ? top & M : 0;            // ab hier liegt es über dem Ausschnitt
            for (int ly = blockerTop - 1; ly >= from; ly--)
            {
                ushort id = c.Get(x & M, ly, z & M);
                int opacity = BlockRegistry.Opacity(id);
                if (opacity == 0) continue;
                if (opacity >= MaxLight || !Trees.IsLeaves(id)) return 0;
                v -= opacity;
                if (v <= 1) return 0;
            }
        }
        return v;
    }

    // ---------------- Blocklicht ----------------

    private void ComputeBlockLight(bool tones)
    {
        var queue = _queue ??= new Queue<int>(8192);
        Queue<int>? glowers = null, electric = null;
        List<int>? strong = null;
        for (int i = 0; i < Blocks.Length; i++)
        {
            int e = BlockRegistry.Emission(Blocks[i]);
            if (e == 0) continue;
            if (tones && (BlockIds.IsCaveGlow(Blocks[i]) || Electrics.Is(Blocks[i])) && ReachesCore(i, e))
            {
                if (Electrics.Is(Blocks[i])) (electric ??= new Queue<int>()).Enqueue(i);
                else (glowers ??= new Queue<int>()).Enqueue(i);
                continue;
            }
            Block[i] = (byte)e;
            if (e > MaxLight) (strong ??= []).Add(i);
            queue.Enqueue(i);
        }
        if (queue.Count > 0) Spread(Block, queue, skyRule: false);
        foreach (int i in strong ?? []) Block[i] = MaxLight; // die Quelle selbst zeigt höchstens volles Licht
        if (electric is not null) Steady = AddTone(electric); // zuerst: beides ist warm, das kühle Licht misst sich an der Summe
        if (glowers is not null) Cool = AddTone(glowers);
    }

    /// <summary>
    /// Kann Licht der Stärke <paramref name="light"/> von dieser Stelle in den Kern gelangen, also in den Bereich, um den der Rand
    /// (<see cref="Margin"/>) liegt, und einen Block darüber hinaus (dort schauen Modelle hin, die über ihren Block ragen)?
    /// </summary>
    private bool ReachesCore(int i, int light)
    {
        static int Outside(int l, int size) => System.Math.Max(0, System.Math.Max(Margin - 1 - l, l - (size - Margin)));
        return Outside(i % SX, SX) + Outside(i / SX % SZ, SZ) + Outside(i / (SX * SZ), SY) < light;
    }

    /// <summary>
    /// Licht einer Art (kühl, elektrisch) für sich ausbreiten und mit dem bisherigen in <see cref="Block"/> zusammenlegen. Es gilt je
    /// Stelle das stärkere, also dieselben Werte, als wäre alles in einem Zug gerechnet; der Anteil je Stelle, den die Methode
    /// zurückgibt, folgt aus dem Verhältnis beider (<see cref="CoolShare"/>).
    /// </summary>
    private byte[] AddTone(Queue<int> sources)
    {
        if (SpareTones.TryTake(out var light) && light.Length == Blocks.Length) Array.Clear(light);
        else light = new byte[Blocks.Length];
        foreach (int i in sources) light[i] = (byte)BlockRegistry.Emission(Blocks[i]);
        Spread(light, sources, skyRule: false);
        for (int i = 0; i < light.Length; i++)
        {
            byte own = light[i], warm = Block[i];
            if (own == 0) continue;
            if (own > warm) Block[i] = own;
            light[i] = CoolShare(own, warm);
        }
        return light;
    }

    /// <summary>
    /// Anteil kühlen Lichts (0–255; ebenso des elektrischen neben Feuer) aus beiden Lichtstärken: gleich stark halb und halb, ohne Feuer ganz kühl. Die dritte Potenz
    /// entspricht etwa dem Abfall der Helligkeit im Shader (<c>torch_falloff</c>), die Farben mischen sich also wie bei zwei Lampen.
    /// </summary>
    public static byte CoolShare(int cool, int warm)
    {
        double c = cool * cool * cool, w = warm * warm * warm;
        return c == 0 ? (byte)0 : (byte)System.Math.Round(255 * c / (c + w));
    }

    // ---------------- Ausbreitung ----------------

    private void Spread(byte[] light, Queue<int> queue, bool skyRule)
    {
        int layer = SX * SZ;
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            int v = light[i];
            if (v <= 1) continue;
            int lx = i % SX, lz = i / SX % SZ, ly = i / layer;

            // Teil 3: aus einem Block mit eigener Form nur über offene Seiten hinaus, in einen nur über offene Seiten hinein
            int from = HasForm(i, out int o) ? o : -1;
            if (lx > 0) Push(light, queue, i - 1, v - 1, from >> 4 * 3 & 15, 2);
            if (lx < SX - 1) Push(light, queue, i + 1, v - 1, from >> 4 * 2 & 15, 3);
            if (lz > 0) Push(light, queue, i - SX, v - 1, from >> 4 * 5 & 15, 4);
            if (lz < SZ - 1) Push(light, queue, i + SX, v - 1, from >> 4 * 4 & 15, 5);
            if (ly < SY - 1) Push(light, queue, i + layer, v - 1, from & 15, 1);
            if (ly > 0)
            {
                int below = i - layer;
                // Volles Himmelslicht fällt durch Luft ohne Verlust nach unten.
                bool free = skyRule && v == MaxLight && OpacityAt(below) == 0;
                Push(light, queue, below, free ? MaxLight + 1 : v - 1, from >> 4 & 15, 0);
            }
        }
    }

    /// <param name="gap">Offene Viertel der Seite, aus der das Licht kommt.</param>
    /// <param name="enterFace">Seite der Stelle <paramref name="n"/>, durch die es hineinfällt (0 oben … 5 −Z).</param>
    private void Push(byte[] light, Queue<int> queue, int n, int value, int gap, int enterFace)
    {
        if (_open is not null && (gap & Gap(n, enterFace)) == 0) return;
        int opacity = OpacityAt(n);
        if (opacity >= MaxLight) return;
        int nv = value - opacity;
        if (nv > MaxLight) nv = MaxLight;
        if (nv <= light[n]) return;
        light[n] = (byte)nv;
        queue.Enqueue(n);
    }
}
