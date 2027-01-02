using System.Collections.Concurrent;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Modes;

/// <summary>
/// Blöcke drehen und spiegeln, wie es die Bauwerkzeuge brauchen: Welche Kennung zeigt denselben Block eine Vierteldrehung weiter (im Uhrzeigersinn von
/// oben, Norden nach Osten) oder in X gespiegelt (Osten und Westen vertauscht)?
///
/// Wo das Spiel die Richtung eines Blocks kennt (<see cref="Facings"/>, Türen, Tore, Ambosse, Räder), gilt sie. Alles andere findet sich am Bild: Gedreht
/// werden die Flächen des Blocks, und gesucht wird unter seinen Geschwistern (gleicher Name, Kennungen am Stück) der, der genauso aussieht. So kommen auch
/// Kabel, Schienen, Lampen und Falltüren mit, und neue Blöcke brauchen hier keinen Eintrag. Wer kein solches Geschwister hat (Steine, Laub, Halme), bleibt.
/// </summary>
public static class Turning
{
    private static readonly ConcurrentDictionary<ushort, ushort> Turns = new(), Mirrors = new();
    private static readonly ConcurrentDictionary<ushort, Face[]> Looks = new();
    private static readonly ConcurrentDictionary<(ushort Id, bool Mirror), ushort> Found = new(); // wer eine Gruppe absucht, kennt sie danach ganz

    /// <summary>Derselbe Block, eine Vierteldrehung im Uhrzeigersinn weiter.</summary>
    public static ushort Turn(ushort id) => id == BlockIds.Air ? id : Turns.GetOrAdd(id, FindTurn);

    /// <summary>Derselbe Block, Osten und Westen vertauscht.</summary>
    public static ushort Mirror(ushort id) => id == BlockIds.Air ? id : Mirrors.GetOrAdd(id, FindMirror);

    // ---------------- Formen und Auflagen ----------------

    public static byte[] TurnShape(byte[] bits) => ToolRules.TurnShape(bits, 1);

    public static byte[] MirrorShape(byte[] bits)
    {
        const int n = Chiseled.Size;
        var to = new byte[bits.Length];
        for (int y = 0; y < n; y++)
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            if (!Chiseled.Get(bits, x, y, z)) continue;
            int i = Chiseled.Index(n - 1 - x, y, z);
            to[i >> 3] |= (byte)(1 << (i & 7));
        }
        return to;
    }

    /// <summary>Die Auflagen der sechs Flächen (0 = Osten, 1 = Westen, 2 = oben, 3 = unten, 4 = Süden, 5 = Norden); oben und unten drehen sich mit.</summary>
    public static ushort[] TurnOverlays(ushort[] six)
    {
        ReadOnlySpan<int> from = [5, 4, 2, 3, 0, 1];
        var turned = new (ushort, byte[]?)[Overlays.Faces];
        for (int f = 0; f < turned.Length; f++) turned[f] = (Spin(six[from[f]], f == 2 ? 1 : f == 3 ? -1 : 0), Mosaics.PictureAt(six, from[f]));
        return Mosaics.Join(f => turned[f]);
    }

    public static ushort[] MirrorOverlays(ushort[] six) => Mosaics.Join(f =>
    {
        int from = f < 2 ? 1 - f : f;
        return Mosaics.PictureAt(six, from) is { } picture ? (Overlays.Entry(Mosaics.Image, -Overlays.TurnOf(six[from]) & 3), Mosaics.Mirrored(picture)) : (six[from], null);
    });

    private static ushort Spin(ushort entry, int by) =>
        entry == 0 ? entry : Overlays.Entry(Overlays.ImageOf(entry), Overlays.TurnOf(entry) + by & 3, Overlays.HueOf(entry));

    /// <summary>Was in acht Richtungen hängt, Norden zuerst im Uhrzeigersinn (die Arme eines Wegweisers).</summary>
    public static T[] TurnEight<T>(T[] ways) => [.. Enumerable.Range(0, 8).Select(i => ways[i + 6 & 7])];

    public static T[] MirrorEight<T>(T[] ways) => [.. Enumerable.Range(0, 8).Select(i => ways[8 - i & 7])];

    // ---------------- Was das Spiel weiß ----------------

    private static ushort FindTurn(ushort id)
    {
        if (!BlockRegistry.Exists(id)) return id;
        if (WoodVariants.Of(id) > 0) return Like(id, Turn(WoodVariants.Oak(id)));
        if (Known(id, mirror: false) is { } known) return known;
        return Search(id, mirror: false) ?? id;
    }

    private static ushort FindMirror(ushort id)
    {
        if (!BlockRegistry.Exists(id)) return id;
        if (WoodVariants.Of(id) > 0) return Like(id, Mirror(WoodVariants.Oak(id)));
        if (Strict(id, mirror: true) is { } sure) return sure;
        var wanted = Looks_(id, mirror: true);
        var facing = Known(id, mirror: true);
        if (facing is { } f && Score(wanted, Look(f)) >= Good) return f;
        // Linke und rechte Hälften (großer Trog, Wanne) sind eigene Kennungen: Das Bild findet die andere Seite, wo die Richtung allein nicht genügt
        if (Search(id, mirror: true) is { } seen) return seen;
        return facing ?? Nearest(id, wanted);
    }

    private static ushort Like(ushort id, ushort oak) => BlockRegistry.Exists(WoodVariants.Like(id, oak)) ? WoodVariants.Like(id, oak) : id;

    /// <summary>Blöcke, deren Richtung das Bild nicht sicher verrät: Eine offene Tür sieht aus wie eine geschlossene um die Ecke.</summary>
    private static ushort? Strict(ushort id, bool mirror)
    {
        int Side(int facing) => mirror ? Flip(facing) : facing + 1 & 3;
        if (Doors.IsDoor(id)) return Doors.Make(Doors.Base(id), Side(Doors.Facing(id)), Doors.IsOpen(id), Doors.IsUpper(id));
        if (ArmorStands.Is(id)) return ArmorStands.Make(Side(ArmorStands.Facing(id)), ArmorStands.IsUpper(id));
        if (BigGates.Is(id))
        {
            var c = BigGates.Decode(id);
            return BigGates.Id(c with { Facing = Side(c.Facing), Mirrored = c.Mirrored != mirror }, c.IsHinge ? BigGates.SizeOf(id) : default);
        }
        if (Gates.IsFenceGate(id)) return Gates.FenceGate(Side(Gates.Facing(id)), Gates.IsOpen(id), Gates.HangsRight(id) != mirror, Gates.ItemOf(id));
        if (Gates.IsHatch(id)) return Gates.Hatch(Gates.ItemOf(id), Side(Gates.Facing(id)), Gates.IsOpen(id), Gates.IsHigh(id));
        if (Gates.IsLift(id)) return mirror ? id : Gates.Lift(Gates.ItemOf(id), Gates.Axis(id) ^ 1, Gates.IsOpen(id), Gates.IsTop(id));
        if (Anvils.Is(id)) return Anvils.Rotated(id, mirror ? Flip(Anvils.Facing(id) + 1 & 3) + 3 & 3 : Anvils.Facing(id) + 1 & 3); // das Horn zeigt nach rechts
        if (Larder.IsDryRack(id) || id is >= BlockIds.SmokeRack and < BlockIds.SmokeRack + 8 || Overheads.IsPole(id))
        {
            int start = Larder.IsDryRack(id) ? BlockIds.DryRack : Overheads.IsPole(id) ? BlockIds.PowerPole : BlockIds.SmokeRack; // je zwei: längs und quer
            return mirror ? id : (ushort)(start + (id - start ^ 1));
        }
        if (StudioIds.IsWorks(id) && StudioIds.Of(id) is var s) // die Spalten zählen von links, im Spiegel von rechts
            return StudioIds.Make(s.Kind, mirror ? s.Kind.Wide - 1 - s.Col : s.Col, s.Row, Side(s.Facing));
        if (Blazes.Is(id) && id > BlockIds.Blaze) return (ushort)(BlockIds.Blaze + 1 + SixSide(id - BlockIds.Blaze - 1, mirror));
        if (LateIds.IsPaint(id)) return (ushort)(LateIds.GlowPaint + SixSide(id - LateIds.GlowPaint, mirror));
        if (PipeIds.IsTube(id) && PipeIds.WayOf(id) is var (a, b)) return PipeIds.Tube(PipeIds.StuffOf(id), SixSide(a, mirror), SixSide(b, mirror)); // Rohrpost: beide Enden drehen sich mit
        if (Shapes.IsStair(id)) return (ushort)(id - Shapes.Facing(id) + Side(Shapes.Facing(id)));
        if (Shapes.IsSlab(id)) return Shapes.SideOf(id) is >= 2 and var wall ? (ushort)(id - wall + 2 + Side(wall - 2)) : id;
        if (Signs.OnPost(id) && Modern.StateOf(id) - 4 is var way) return (ushort)(id - way + (mirror ? 8 - way & 7 : way + 2 & 7)); // in acht Richtungen
        if (Rotors.Is(id) && Rotors.State(id) is var rotor) return mirror ? id : Rotors.Make(rotor.Kind, rotor.Axis ^ 1, rotor.Level);
        return null;
    }

    /// <summary>Eine der sechs Seiten (Osten, Westen, oben, unten, Süden, Norden) nach der Drehung oder im Spiegel.</summary>
    private static int SixSide(int side, bool mirror) => mirror ? side < 2 ? side ^ 1 : side : side switch { 0 => 4, 4 => 1, 1 => 5, 5 => 0, _ => side };

    private static ushort? Known(ushort id, bool mirror)
    {
        if (Strict(id, mirror) is { } sure) return sure;
        if (!Facings.Has(id) || Facings.Of(id) is not (>= 0 and < 4)) return null;
        ushort to = Facings.Make(Facings.Base(id), mirror ? Flip(Facings.Of(id)) : Facings.Of(id) + 1 & 3);
        return BlockRegistry.Exists(to) ? to : null;
    }

    /// <summary>Osten und Westen tauschen (1 und 3), Norden und Süden bleiben.</summary>
    private static int Flip(int facing) => (facing & 1) == 0 ? facing : facing ^ 2;

    // ---------------- Was man am Bild sieht ----------------

    /// <summary>Eine Fläche: ihre Mitte, ihre Ausdehnung und ihre Kachel, in Pixeln.</summary>
    private readonly record struct Face(float X, float Y, float Z, float Wide, float High, float Deep, int Tile);

    /// <summary>Ab diesem Anteil passender Flächen ist es derselbe Block. Die Netze rücken Flächen um Bruchteile eines Pixels ein.</summary>
    private const float Good = 0.97f;

    /// <summary>Und ab diesem, wenn kein Geschwister genauer passt: Manche Flächen sind je Richtung eigens gezeichnet (Moos auf einem liegenden Stamm).</summary>
    private const float Fair = 0.85f;

    /// <summary>So weit (Pixel) dürfen die Mitten zweier gleicher Flächen auseinander liegen.</summary>
    private const float Slack = 0.9f;

    /// <summary>So groß sind die Gruppen höchstens, in denen ein Block seine Geschwister hat.</summary>
    private static readonly int[] Groups = [2, 4, 6, 8, 12, 16, 24, 32, 64];

    /// <summary>So weit weg sucht er sonst noch nach Geschwistern.</summary>
    private const int Near = 11;

    private static Face[] Look(ushort id) => Looks.GetOrAdd(id, Build);

    private static Face[] Looks_(ushort id, bool mirror) => mirror ? Mirrored(Look(id)) : Turned(Look(id));

    private static Face[] Turned(Face[] faces) => [.. faces.Select(f => f with { X = 16 - f.Z, Z = f.X, Wide = f.Deep, Deep = f.Wide })];

    private static Face[] Mirrored(Face[] faces) => [.. faces.Select(f => f with { X = 16 - f.X })];

    private static Face[] Build(ushort id)
    {
        var faces = new List<Face>();
        if (BlockRegistry.Get(id).Render == RenderKind.Model && Models.Block(id) is { Count: > 0 } boxes)
        {
            var mesh = new MeshData();
            Models.Emit(mesh, boxes, 0, 0, 0, 1, 0);
            Read(mesh, 0, faces);
        }
        else
        {
            var map = new ChunkMap();
            var chunk = new Chunk(default);
            chunk.Set(8, 8, 8, id);
            map.PutChunk(chunk);
            var r = ChunkMesher.Build(map, default);
            Read(r.Opaque, 8, faces);
            Read(r.Glass, 8, faces);
        }
        return [.. faces];
    }

    private static void Read(MeshData m, float at, List<Face> faces)
    {
        for (int v = 0; v + 3 < m.VertexCount; v += 4)
        {
            int tile = WallPanels.Plain((int)m.Layers[v]); // welcher Ausschnitt des Wandbilds zu sehen ist, hängt am Ort, nicht an der Richtung
            Span<float> low = [float.MaxValue, float.MaxValue, float.MaxValue], high = [float.MinValue, float.MinValue, float.MinValue];
            for (int c = 0; c < 4; c++)
            for (int a = 0; a < 3; a++)
            {
                float p = (m.Positions[(v + c) * 3 + a] - at) * 16;
                low[a] = MathF.Min(low[a], p);
                high[a] = MathF.Max(high[a], p);
            }
            faces.Add(new Face((low[0] + high[0]) / 2, (low[1] + high[1]) / 2, (low[2] + high[2]) / 2, high[0] - low[0], high[1] - low[1], high[2] - low[2], tile));
        }
    }

    /// <summary>Anteil der Flächen, die in beiden gleich liegen (0 bis 1).</summary>
    private static float Score(Face[] a, Face[] b)
    {
        if (a.Length == 0 || b.Length == 0) return a.Length == b.Length ? 1 : 0;
        if (System.Math.Abs(a.Length - b.Length) > 2 + a.Length / 10) return 0;
        var free = new bool[b.Length];
        Array.Fill(free, true);
        int hits = 0;
        foreach (var f in a)
        {
            int best = -1;
            float near = float.MaxValue;
            for (int i = 0; i < b.Length; i++)
            {
                if (!free[i] || b[i].Tile != f.Tile) continue;
                float off = Off(f, b[i]);
                if (off < near) (near, best) = (off, i);
            }
            if (best < 0 || near > Slack) continue;
            free[best] = false;
            hits++;
        }
        return (float)hits / System.Math.Max(a.Length, b.Length);
    }

    private static float Off(Face a, Face b) => System.Math.Max(
        System.Math.Max(System.Math.Abs(a.X - b.X), System.Math.Max(System.Math.Abs(a.Y - b.Y), System.Math.Abs(a.Z - b.Z))),
        System.Math.Max(System.Math.Abs(a.Wide - b.Wide), System.Math.Max(System.Math.Abs(a.High - b.High), System.Math.Abs(a.Deep - b.Deep))));

    /// <summary>
    /// Die kleinste Gruppe von Geschwistern, in der jeder gedrehte (gespiegelte) Block sein Gegenstück hat, jedes nur einmal. So bleibt auch zusammen, was
    /// gleich aussieht und doch zweierlei ist (an und aus). Null: Es gibt keine.
    /// </summary>
    private static ushort? Search(ushort id, bool mirror)
    {
        var def = BlockRegistry.Get(id);
        if (Look(id).Length == 0 || Score(Looks_(id, mirror), Look(id)) >= Good) return id; // sieht von allen Seiten gleich aus
        if (Found.TryGetValue((id, mirror), out ushort before)) return before;
        bool Kin(int other) => other is > 0 and <= ushort.MaxValue && BlockRegistry.Exists((ushort)other) && BlockRegistry.Get((ushort)other) is var o && o.Name == def.Name && o.Render == def.Render;
        int first = id;
        while (id - first < 512 && Kin(first - 1)) first--;
        foreach (int size in Groups)
            if (first + (id - first) / size * size is var start && Kin(start + size - 1) && Group([.. Enumerable.Range(start, size).Select(i => (ushort)i)], Good, strays: false) is { } to) return to;

        // Die Familie fängt mit etwas anderem an (Kerzenhalter: einer am Boden, dann vier an der Wand) oder enthält etwas ohne Gegenstück (Rohr nach oben)
        var turned = Looks_(id, mirror);
        // Auch wechseln sich zwei Arten ab (liegender Stamm, gemeißelter liegender Stamm): Es zählen nur die Geschwister
        ushort[] near = [.. Enumerable.Range(id - Near, 2 * Near + 1).Where(Kin).Select(i => (ushort)i)];
        float like = near.Where(i => i != id).Select(i => Score(turned, Look(i))).DefaultIfEmpty().Max();
        int mine = System.Array.IndexOf(near, id);
        foreach (float least in new[] { Good, Fair })
            for (int size = 2; size <= Near + 1 && like >= least; size++)
                for (int from = System.Math.Max(0, mine - size + 1); from <= mine && from + size <= near.Length; from++)
                    if (Group(near[from..(from + size)], least, strays: true) is { } to) return to;
        if (mirror) return null;

        // Nur längs und quer, und nicht von beiden Enden gleich: Hin passt es genau, zurück nicht
        ushort Exact(ushort from) => near.FirstOrDefault(i => i != from && Score(Looks_(from, mirror: false), Look(i)) >= Good);
        ushort across = Exact(id);
        if (across != 0) return Exact(across) == 0 ? across : null;
        return near.FirstOrDefault(i => i != id && Exact(i) == id) is var back and not 0 ? back : null;

        // Ordnet jedem in der Gruppe sein Gegenstück zu, jedes nur einmal. Mit strays bleibt stehen, wer keines hat; der Gefragte nicht.
        ushort? Group(ushort[] group, float least, bool strays)
        {
            var taken = new HashSet<ushort>();
            var pairs = new List<(ushort Id, ushort To)>();
            if (!group.All(i => Kin(i))) return null;
            for (int i = 0; i < group.Length; i++)
            {
                var wanted = Looks_(group[i], mirror);
                ushort best = 0;
                float top = least;
                for (int k = 0; k < group.Length; k++)
                {
                    ushort other = group[(i + k) % group.Length];
                    if (taken.Contains(other)) continue;
                    float score = Score(wanted, Look(other));
                    if (score > top || best == 0 && score >= top) (top, best) = (score, other);
                }
                if (best == 0 && strays && group[i] != id) best = group[i];
                if (best == 0 || !taken.Add(best)) return null;
                pairs.Add((group[i], best));
            }
            foreach (var (one, other) in pairs)
                if (one != other || one == id) Found[(one, mirror)] = other;
            return Found[(id, mirror)];
        }
    }

    /// <summary>Kein genaues Spiegelbild (ein Griff sitzt links): die Drehung, die ihm am nächsten kommt.</summary>
    private static ushort Nearest(ushort id, Face[] wanted)
    {
        ushort best = id, now = id;
        float top = Score(wanted, Look(id));
        for (int i = 0; i < 3; i++)
        {
            now = Turn(now);
            float score = Score(wanted, Look(now));
            if (score > top + 0.01f) (top, best) = (score, now);
        }
        return best;
    }

    /// <summary>Für die Prüfung: Steht der Block nach der Drehung (1 = genau) so da, wie sein Bild es verlangt?</summary>
    public static float Fit(ushort id, bool mirror = false) => Fit(id, mirror ? Mirror(id) : Turn(id), mirror);

    /// <summary>Wie gut passt <paramref name="to"/> auf das gedrehte (gespiegelte) Bild von <paramref name="id"/>?</summary>
    public static float Fit(ushort id, ushort to, bool mirror = false) => Score(Looks_(id, mirror), Look(to));
}
