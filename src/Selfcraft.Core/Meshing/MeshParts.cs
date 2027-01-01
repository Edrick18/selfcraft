namespace Selfcraft.Core.Meshing;

/// <summary>
/// Teilt ein Netz nach dem Aufwand, den die Grafikkarte damit hat:
/// <list type="bullet">
/// <item><see cref="Firm"/>: Kacheln ohne Löcher, die weder im Wind noch im Wasser schwanken. In Schatten und Tiefenbild zählt nur die Lage der Ecken.</item>
/// <item><see cref="Both"/>: Blattbüschel, Kräuter, von beiden Seiten zu sehen. Ihre Rückseiten fallen hier weg; das Material dazu lässt keine Seite aus.</item>
/// <item><see cref="Tufts"/>: ebenso, aber nur hohes Gras (<see cref="World.GrassTufts"/>): Es wirft weiter Schatten als Blätter.</item>
/// <item><see cref="Loose"/>: alles andere, etwa Laubwürfel und Modelle mit Löchern.</item>
/// </list>
/// Es wird nur sortiert; die Ecken selbst bleiben im Netz.
/// </summary>
public sealed class MeshParts
{
    /// <summary>Ein Teil: welche Ecken des Netzes dazugehören und seine Dreiecke, gezählt nach dieser Liste.</summary>
    public readonly record struct Part(int[] Vertices, int[] Indices);

    public required Part Firm { get; init; }
    public required Part Both { get; init; }
    public required Part Tufts { get; init; }
    public required Part Loose { get; init; }

    private const byte Unused = 0, IsFirm = 1, IsBoth = 2, IsTuft = 3, IsLoose = 4, Kinds = 5;

    /// <summary>Ecken einer zweiseitigen Fläche, erst von vorn, dann von hinten (so legt der Flächenbau sie an).</summary>
    internal static readonly int[] TwoSides = [0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3];

    /// <param name="firm">Je Kachel: überall deckend?</param>
    /// <param name="apart">Hohes Gras für sich? Wo ohnehin nichts davon Schatten wirft, spart ein gemeinsames Stück einen Aufruf je Netz.</param>
    public static MeshParts Of(MeshData m, bool[] firm, bool apart = true)
    {
        var sorted = new Reused();
        sorted.Sort(m, firm, apart);
        return new MeshParts { Firm = Copy(IsFirm), Both = Copy(IsBoth), Tufts = Copy(IsTuft), Loose = Copy(IsLoose) };

        Part Copy(byte kind) => new(sorted.Vertices(kind).ToArray(), sorted.Indices(kind).ToArray());
    }

    /// <summary>
    /// Dasselbe wie <see cref="Of"/> in Listen, die beim nächsten Netz wieder dienen: Für jedes neue anzulegen, kostete beim Fliegen viele Megabyte je Sekunde.
    /// Was die Teile nennen, gilt bis zum nächsten <see cref="Sort"/>.
    /// </summary>
    public sealed class Reused
    {
        private readonly int[][] _vertices = [[], [], [], [], []], _indices = [[], [], [], [], []];
        private readonly int[] _corners = new int[Kinds], _entries = new int[Kinds];
        // Gehören zu diesem Vorrat, nicht zum Thread: Netze baut mit der Zeit jeder Arbeitsfaden einmal, und jeder behielte seine eigenen
        private byte[]? _kinds;
        private int[]? _places;

        internal Span<int> Vertices(byte kind) => _vertices[kind].AsSpan(0, _corners[kind]);
        internal Span<int> Indices(byte kind) => _indices[kind].AsSpan(0, _entries[kind]);

        public Span<int> FirmVertices => Vertices(IsFirm);
        public Span<int> FirmIndices => Indices(IsFirm);
        public Span<int> BothVertices => Vertices(IsBoth);
        public Span<int> BothIndices => Indices(IsBoth);
        public Span<int> TuftVertices => Vertices(IsTuft);
        public Span<int> TuftIndices => Indices(IsTuft);
        public Span<int> LooseVertices => Vertices(IsLoose);
        public Span<int> LooseIndices => Indices(IsLoose);

        public void Sort(MeshData m, bool[] firm, bool apart = true)
        {
            int n = m.VertexCount;
            if (_kinds is null || _kinds.Length < n) (_kinds, _places) = (new byte[n * 3 / 2], new int[n * 3 / 2]);
            var kinds = _kinds.AsSpan(0, n);
            var places = _places.AsSpan(0, n);
            kinds.Clear();
            var indices = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(m.Indices);
            var layers = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(m.Layers);
            var tints = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(m.Tints);
            var wind = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(m.Wind);

            Span<int> triangles = stackalloc int[Kinds];
            for (int i = 0; i < indices.Length; i += 3)
            {
                byte kind;
                int length = 3;
                if (i + 12 <= indices.Length && Sided(indices.Slice(i, 12))) (kind, length) = (apart && World.GrassTufts.IsTile((int)layers[indices[i]]) ? IsTuft : IsBoth, 12);
                else kind = Still(indices[i], layers, tints, wind) && Still(indices[i + 1], layers, tints, wind) && Still(indices[i + 2], layers, tints, wind) ? IsFirm : IsLoose;
                for (int k = 0; k < length; k++)
                {
                    ref byte known = ref kinds[indices[i + k]];
                    if (known < kind) known = kind;
                }
                i += length - 3;
            }
            // Schwankt eine Ecke, gehört die ganze Fläche zum Rest, auch ihr zweites Dreieck
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    byte kind = Kind(kinds, indices, i);
                    for (int k = 0; k < 3; k++)
                    {
                        ref byte known = ref kinds[indices[i + k]];
                        if (known == kind) continue;
                        known = kind;
                        changed = true;
                    }
                }
            }
            for (int i = 0; i < indices.Length; i += 3) triangles[Kind(kinds, indices, i)]++;

            bool Still(int v, ReadOnlySpan<float> layer, ReadOnlySpan<float> tint, ReadOnlySpan<float> sway) => firm[(int)layer[v]] && tint[v] >= 0 && (v >= sway.Length || sway[v] == 0);

            Span<int> vertices = stackalloc int[Kinds];
            foreach (byte k in kinds) vertices[k]++;
            for (int k = 1; k < Kinds; k++)
            {
                (_corners[k], _entries[k]) = (vertices[k], (k is IsBoth or IsTuft ? triangles[k] / 2 : triangles[k]) * 3);
                if (_vertices[k].Length < _corners[k]) _vertices[k] = new int[_corners[k] * 3 / 2];
                if (_indices[k].Length < _entries[k]) _indices[k] = new int[_entries[k] * 3 / 2];
            }
            var (lists, into) = (_vertices, _indices);
            vertices.Clear();
            for (int v = 0; v < n; v++)
                if (kinds[v] is var k and not Unused) lists[k][places[v] = vertices[k]++] = v;
            triangles.Clear();
            for (int i = 0; i < indices.Length; i += 3)
            {
                int k = Kind(kinds, indices, i), at = triangles[k];
                for (int c = 0; c < 3; c++) into[k][at + c] = places[indices[i + c]];
                triangles[k] += 3;
                if (k is not (IsBoth or IsTuft)) continue;
                for (int c = 3; c < 6; c++) into[k][at + c] = places[indices[i + c]];
                triangles[k] += 3;
                i += 9; // die Rückseite
            }
        }
    }

    private static byte Kind(ReadOnlySpan<byte> kinds, ReadOnlySpan<int> indices, int i) => System.Math.Max(kinds[indices[i]], System.Math.Max(kinds[indices[i + 1]], kinds[indices[i + 2]]));

    private static bool Sided(ReadOnlySpan<int> quad)
    {
        int b = quad[0];
        for (int k = 1; k < 12; k++)
            if (quad[k] != b + TwoSides[k]) return false;
        return true;
    }
}
