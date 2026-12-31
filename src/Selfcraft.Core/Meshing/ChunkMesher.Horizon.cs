using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Die gröbste Stufe für Land am Horizont: Dort ist ein Block gut drei Bildpunkte groß. Volle Seiten kommen erst in eine Liste und dann, wo sie gleich aussehen,
// als große Rechtecke ins Netz
public static partial class ChunkMesher
{
    /// <summary>Wie genau ein Netz ist (<see cref="Build(ChunkPos, LightRegion, IChunkSource, int)"/>).</summary>
    public const int StageNear = 0, StageFar = 1, StageHorizon = 2;

    /// <summary>Ab so vielen Chunks waagrecht vom Auge genügt die gröbste Stufe; weit hinter allem, was noch Schatten wirft.</summary>
    public const int HorizonFrom = 8;

    /// <summary>Welche Stufe ein Netz so viele Chunks weit weg braucht. Ein Chunk Spielraum zur jetzigen, sonst baute wer an der Grenze hin und her geht immer wieder dasselbe.</summary>
    public static int StageAt(int away, int now)
    {
        for (int stage = StageHorizon; stage > StageNear; stage--)
            if (away >= (stage == StageHorizon ? HorizonFrom : FarFrom) + (now >= stage ? 0 : 1)) return stage;
        return StageNear;
    }

    /// <summary>
    /// Am Horizont nicht mehr zu sehen: was von selbst wächst oder herumliegt und nicht größer ist als ein Block. Felder, Kakteen und liegende Stämme bleiben,
    /// ebenso alles Gebaute. Eine Schneedecke (<paramref name="below"/>: was darunter liegt) malt der Block unter ihr gleich mit (<see cref="Sides.Add"/>).
    /// </summary>
    private static bool TooSmallForHorizon(ushort id, BlockDef def, ushort below)
    {
        if (SnowLayers.Is(id)) return BlockRegistry.IsOpaque(below);
        if (Clutter.PieceOf(id) is { } piece) return (piece.In & ClutterPlace.Beach) == 0; // Hausrat in Ruinen; Wale und Wracks am Strand bleiben stehen
        if (def.Render == RenderKind.Plant) return IsGrassLike(def) || BlockIds.IsMushroom(id) || id is BlockIds.Shrub or BlockIds.Vine or BlockIds.BigLeaf or BlockIds.Bromeliad or Content.JoineryIds.Cobweb || BerryBushes.Is(id);
        if (!BlockIds.IsWild(id) || def.Render != RenderKind.Model) return BlockIds.IsRubble(id) || WildStuffs.IsCutCattail(id);
        return !(id is >= BlockIds.CactusStem and <= BlockIds.OrganCactus or >= BlockIds.FallenLog0 and < BlockIds.Stump0 || BlockIds.IsRounded(id));
    }

    /// <summary>
    /// Wo Halme wegfallen, malt der Boden sie mit, sonst läge er ab der Grenze kahl und in anderer Farbe da. Wie dicht sie stehen, trägt er als Auflage
    /// (<see cref="MeshData.Covers"/>): <see cref="GrowthFrom"/> und darüber 1 … <see cref="GrowthSteps"/>, weit über jeder Kachel. Wie viel vom Boden man
    /// dazwischen noch sieht, hängt am Blickwinkel; das rechnet der Shader (<see cref="GrowthHides"/>).
    /// </summary>
    public const int GrowthFrom = 60000, GrowthSteps = 63;

    /// <summary>Halme stehen in Büscheln und verdecken einander, darum bleibt mehr Boden frei, als wären sie gleichmäßig verteilt. Am Bild eingestellt.</summary>
    public const float GrowthClumps = 0.6f;

    /// <summary>
    /// Was ein Blick quer durch einen dicht bewachsenen Block trifft, wären die Flächen eines Büschels voll und einen Block hoch: Im Mittel aller Richtungen sieht man
    /// sie 2/π so breit, wie sie sind. Wie viel davon Halme füllen, sagt der Shaderwert <c>growth_look</c>.
    /// </summary>
    public const float GrowthHides = GrowthClumps * TuftSheets * 2 / MathF.PI;

    /// <summary>Wie viel so ein Gewächs verdeckt, hohes Gras ist 1. Schilf und Rohrkolben am Ufer zählen mit; im Wasser fehlen sie, die Wasserfläche malt nichts.</summary>
    private static float Thickness(ushort id) => id switch
    {
        BlockIds.TallGrass or BlockIds.Fern or BlockIds.Shrub or BlockIds.Cattail or BlockIds.Reed or >= Content.JoineryIds.CinnamonFern and <= Content.JoineryIds.HartsTongue => 1,
        BlockIds.TallGrassCut => 0.4f,
        BlockIds.CattailCut => 0.4f,
        >= BlockIds.Flower0 and < BlockIds.Flower0 + BlockIds.FlowerKinds => 0.6f,
        >= Content.WildFlowers.First and < Content.WildFlowers.First + Content.WildFlowers.Count => 0.6f,
        SinkPlants.Maidenhair => 1,
        SinkPlants.Honesty => 0.8f,
        >= BlockIds.Herb0 and < BlockIds.Herb0 + Content.Herbs.Count => 0.6f,
        _ => 0,
    };

    /// <summary>Wie dicht es um diesen Bodenblock wächst (0–1): Mittel über die Bodenblöcke gleicher Höhe zwei Blöcke weit.</summary>
    private static float Growth(ushort[] blocks, int x, int y, int z)
    {
        int ground = 0;
        float sum = 0;
        for (int dz = -2; dz <= 2; dz++)
        for (int dx = -2; dx <= 2; dx++)
        {
            int i = I(x + dx, y, z + dz);
            if (!BlockIds.IsLandCover(blocks[i]) || BlockRegistry.IsOpaque(blocks[i + R * R])) continue;
            ground++;
            sum += Thickness(blocks[i + R * R]);
        }
        return ground == 0 ? 0 : sum / ground;
    }

    internal enum SideLook : byte { Plain, Bank, Leaves }

    /// <summary>So verschieden dürfen Seiten sein, die zu einem Rechteck zusammenkommen; es bekommt den Mittelwert, die Helligkeit des Landes bleibt also gleich.</summary>
    private const float ShadeSpan = 0.3f, SkySpan = 0.2f, GlowSpan = 0.12f, GrowthSpan = 0.25f;

    /// <summary>
    /// So weit (Blöcke) ragt jedes Rechteck über seine Kante. Wo eine lange Kante auf die Ecken kleinerer Rechtecke trifft, blitzte sonst hier und da der Hintergrund
    /// durch einen Bildpunkt. Zu sehen ist das nicht: am Horizont ist es ein Zwanzigstel Bildpunkt.
    /// </summary>
    public const float HorizonLap = 0.02f;

    internal static readonly byte[] Orientations = [.. Enumerable.Range(0, BlockRegistry.TileCount).Select(t => (byte)TextureAtlas.Orientation(t))];

    /// <summary>Je Kachel: Laub? Aus dieser Entfernung zählt es als dicht, der Mittelwert der kleineren Bildstufen kennt seine Lücken schon als Dunkel.</summary>
    public static readonly bool[] LeafTiles = MarkLeafTiles();

    private static bool[] MarkLeafTiles()
    {
        var marks = new bool[BlockRegistry.TileCount];
        foreach (var d in BlockRegistry.All)
            if (BlockRegistry.IsCutout(d.Id)) marks[d.TileTop] = marks[d.TileSide] = marks[d.TileBottom] = true;
        return marks;
    }

    /// <summary>Volle Seiten eines Chunks, nach Richtung und Ebene sortiert, bis aus ihnen Rechtecke werden.</summary>
    internal sealed class Sides
    {
        private struct Side
        {
            public int Tile, Cover, Next, Tint;
            public float Shade, Sky, Block, Cool, Steady, Growth;
            public byte X, Y, Z;
            public SideLook Look;
        }

        [ThreadStatic] private static Sides? _own;

        private Side[] _all = new Side[8192];
        private int _count;
        private readonly int[] _heads = new int[6 * S]; // je Richtung und Ebene die letzte Seite, 0 = keine
        private readonly int[] _grid = new int[S * S];

        /// <summary>Die Liste dieses Threads, geleert.</summary>
        public static Sides Rent()
        {
            var s = _own ??= new Sides();
            s._count = 0;
            Array.Clear(s._heads);
            return s;
        }

        public void Add(LightRegion region, ChunkPos pos, int x, int y, int z, int f, int tile, int cover, SideLook look, bool tinted, byte[]? climate)
        {
            if (++_count == _all.Length) Array.Resize(ref _all, _count * 2);
            var face = Faces[f];
            int front = I(x + face.Nx, y + face.Ny, z + face.Nz);
            ref var s = ref _all[_count];
            s = default;
            bool leaves = look == SideLook.Leaves;
            if (f == 0 && SnowLayers.Is(region.Blocks[front])) (tile, cover, tinted) = (BlockRegistry.TileSnow, 0, false);
            // Schichten laufen durch: Ihre Abwandlung hängt an der Höhe, nicht am Block
            if (Orientations[tile] == 3) tile = Varied(tile, f, pos, x, y, z).Tile;
            (s.X, s.Y, s.Z, s.Look, s.Tile, s.Cover) = ((byte)x, (byte)y, (byte)z, look, tile, cover);
            if (tinted) s.Tint = climate is null ? 1 : (int)ColumnClimate.Code(climate, x, z, leaves, pos.X * S + x, pos.Z * S + z);
            // Laub trägt hier keine Büschel mehr, seine Seiten leuchten wie sie (AddLeafTufts)
            s.Shade = leaves ? f == 0 ? 0.95f : f == 1 ? 0.6f : 0.85f : (look == SideLook.Bank ? BankShade : face.Shade) * MeanShadow(region.Blocks, x, y, z, f);
            // Eine Stufe verdecken die Halme an ihrem Fuß, zur Hälfte
            if (cover == 0 && look == SideLook.Bank) s.Growth = Growth(region.Blocks, x + face.Nx, y - 1, z + face.Nz) / 2;
            else if (cover == 0 && f == 0 && tile != BlockRegistry.TileSnow && BlockIds.IsLandCover(region.Blocks[I(x, y, z)])) s.Growth = Growth(region.Blocks, x, y, z);
            s.Sky = region.Sky[front] / 15f;
            s.Block = region.Block[front] / 15f;
            if (s.Block > 0) (s.Cool, s.Steady) = ((region.Cool?[front] ?? 0) / 255f, (region.Steady?[front] ?? 0) / 255f);
            ref int head = ref _heads[f * S + (f < 2 ? y : f < 4 ? x : z)];
            s.Next = head;
            head = _count;
        }

        /// <summary>Mittlerer Eckenschatten der Seite f eines vollen Blocks (wie <see cref="CornerLight"/>, ohne die Achtel der Bauteile).</summary>
        private static float MeanShadow(ushort[] blocks, int x, int y, int z, int f)
        {
            var (u, v) = f < 2 ? (1, R) : f < 4 ? (R, R * R) : (1, R * R);
            var face = Faces[f];
            int i = I(x + face.Nx, y + face.Ny, z + face.Nz);
            int W(int at) => BlockRegistry.IsOpaque(blocks[at]) ? 1 : 0;
            int left = W(i - u), right = W(i + u), low = W(i - v), high = W(i + v);
            if (left + right + low + high == 0 && W(i - u - v) + W(i - u + v) + W(i + u - v) + W(i + u + v) is var corners) return 1 - corners * (1 - AoLevels[2]) / 4;
            float Corner(int a, int b, int c) => a + b == 2 ? AoLevels[0] : AoLevels[3 - a - b - W(c)];
            return (Corner(left, low, i - u - v) + Corner(left, high, i - u + v) + Corner(right, low, i + u - v) + Corner(right, high, i + u + v)) / 4;
        }

        private static bool Alike(in Side a, in Side b) =>
            a.Tile == b.Tile && a.Cover == b.Cover && a.Look == b.Look && MathF.Abs(a.Shade - b.Shade) <= ShadeSpan && MathF.Abs(a.Sky - b.Sky) <= SkySpan
            && MathF.Abs(a.Growth - b.Growth) <= GrowthSpan && MathF.Abs(a.Block - b.Block) <= GlowSpan && MathF.Abs(a.Cool - b.Cool) <= GlowSpan && MathF.Abs(a.Steady - b.Steady) <= GlowSpan && SameGreen(a.Tint, b.Tint);

        /// <summary>Unterscheiden sich zwei Kennungen des Klimas (<see cref="ColumnClimate.Code(byte[], int, int, bool, int, int)"/>) so wenig, dass man es nicht sieht?</summary>
        internal static bool SameGreen(int a, int b)
        {
            if (a == b) return true;
            if (a < 2 || b < 2) return false;
            (a, b) = (a - 1, b - 1);
            int one = a / ColumnClimate.PatchFactor, two = b / ColumnClimate.PatchFactor;
            return (a >> 16 & 1) == (b >> 16 & 1) && one == 0 == (two == 0) && one >= ColumnClimate.LitterLevel == two >= ColumnClimate.LitterLevel
                && System.Math.Abs(one - two) <= 2 && System.Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) <= 4 && System.Math.Abs((a & 255) - (b & 255)) <= 4;
        }

        /// <summary>Fasst je Ebene gleiche Seiten zu Rechtecken zusammen, erst in die Breite, dann in die Höhe, und legt sie ins Netz.</summary>
        public void Emit(MeshData m, ChunkPos pos)
        {
            for (int f = 0; f < 6; f++)
            for (int level = 0; level < S; level++)
            {
                int left = 0;
                for (int i = _heads[f * S + level]; i > 0; i = _all[i].Next, left++)
                {
                    ref var s = ref _all[i];
                    _grid[(f < 2 ? s.Z : s.Y) * S + (f is 2 or 3 ? s.Z : s.X)] = i;
                }
                for (int at = 0; left > 0; at++)
                {
                    if (_grid[at] == 0) continue;
                    ref var first = ref _all[_grid[at]];
                    int u = at % S, v = at / S, w = 1, h = 1;
                    while (u + w < S && _grid[at + w] is > 0 and var next && Alike(first, _all[next])) w++;
                    while (v + h < S && Row(first, at + h * S, w)) h++;
                    left -= w * h;
                    Put(m, pos, f, level, u, v, w, h);
                }
            }
        }

        private bool Row(in Side first, int at, int w)
        {
            for (int k = 0; k < w; k++)
                if (_grid[at + k] is not (> 0 and var i) || !Alike(first, _all[i])) return false;
            return true;
        }

        private void Put(MeshData m, ChunkPos pos, int f, int level, int u, int v, int w, int h)
        {
            var middle = _all[_grid[(v + h / 2) * S + u + w / 2]];
            float shade = 0, sky = 0, block = 0, cool = 0, steady = 0, growth = 0, n = w * h;
            for (int dv = 0; dv < h; dv++)
            for (int du = 0; du < w; du++)
            {
                ref int cell = ref _grid[(v + dv) * S + u + du];
                ref var s = ref _all[cell];
                (shade, sky, block, cool, steady, growth) = (shade + s.Shade, sky + s.Sky, block + s.Block, cool + s.Cool, steady + s.Steady, growth + s.Growth);
                cell = 0;
            }
            var face = Faces[f];
            float nx = face.Nx, ny = face.Ny, nz = face.Nz;
            if (middle.Look == SideLook.Bank) (nx, ny, nz) = (nx * BankNormalOut, BankNormalUp, nz * BankNormalOut);
            else if (middle.Look == SideLook.Leaves && f > 1) (nx, ny, nz) = (nx * 0.6f, 0.8f, nz * 0.6f);
            // Abwandlung, Drehung und Spiegelung je Rechteck statt je Block
            var (ox, oy, oz) = f < 2 ? (u, level, v) : f < 4 ? (level, v, u) : (u, v, level);
            int tile = middle.Tile, turn = 0, orient = Orientations[tile];
            bool mirror = false;
            if (orient > 0)
            {
                (int varied, turn, mirror) = Varied(tile, f, pos, ox, oy, oz);
                if (orient != 3) tile = varied;
            }
            int b = m.VertexCount;
            for (int c = 0; c < 4; c++)
            {
                int cx = face.Corners[c * 3], cy = face.Corners[c * 3 + 1], cz = face.Corners[c * 3 + 2];
                var (sx, sy, sz) = f < 2 ? (cx * w, cy, cz * h) : f < 4 ? (cx, cy * h, cz * w) : (cx * w, cy * h, cz);
                var (su, sv) = FaceUv(f, sx, sy, sz, turn, mirror);
                float px = ox + sx, py = oy + sy, pz = oz + sz;
                if (face.Nx == 0) px += cx * 2 * HorizonLap - HorizonLap;
                if (face.Ny == 0) py += cy * 2 * HorizonLap - HorizonLap;
                if (face.Nz == 0) pz += cz * 2 * HorizonLap - HorizonLap;
                AddVertex(m, px, py, pz, nx, ny, nz, su, sv, tile, false, shade / n, sky / n, block / n);
                m.Tints[^1] = middle.Tint;
            }
            for (int k = 0; k < 6; k++) m.Indices.Add(b + MeshParts.TwoSides[k]);
            int thick = (int)MathF.Round(MathF.Min(1, growth / n) * GrowthSteps);
            if (middle.Cover > 0 || thick > 0) AddCover(m, b, middle.Cover > 0 ? middle.Cover : GrowthFrom + thick);
            Share(m.Cool, b, cool / n);
            Share(m.Steady, b, steady / n);
        }

        private static void Share(List<float> to, int first, float share)
        {
            if (share <= 0) return;
            while (to.Count < first) to.Add(0);
            for (int c = 0; c < 4; c++) to.Add(share);
        }
    }
}
