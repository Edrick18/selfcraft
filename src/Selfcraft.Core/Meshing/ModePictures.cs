using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bilder im Menü am Werkstück (<see cref="WorkMode"/>): ein kleines Stück aus Würfeln, von schräg oben wie die Bilder im Rucksack
/// (<see cref="BodyIcons"/>), an dem man sieht, was der Modus tut. Golden ist, was dazukommt, orange, was wegfällt; der Pfeil rundum steht für
/// „von selbst“. Gezeichnet aus den Kacheln des Stoffs, an dem man gerade arbeitet.
/// </summary>
public static class ModePictures
{
    /// <summary>Kantenlänge des Bildes in Bildpunkten.</summary>
    public const int Size = 128;

    private const int Samples = 2, N = Size * Samples;
    private const float Cos30 = 0.8660254f, Sin30 = 0.5f, Cos45 = 0.70710677f;

    /// <summary>Licht auf die Flächen (oben, vorn links, vorn rechts) und wie breit die dunkle Fuge am Rand jeder Fläche ist (in Würfeln).</summary>
    private const float Top = 1.12f, Left = 0.88f, Right = 0.64f, Joint = 0.055f;

    private static readonly (float R, float G, float B) Added = (255, 202, 74), Waste = (240, 112, 44), Hot = (255, 142, 40), White = (250, 240, 214), Dark = (32, 21, 12), Skin = (222, 166, 124);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(WorkMode, WorkKind), System.Lazy<byte[]>> Images = new();

    /// <summary>Das fertige Bild (<see cref="Render"/>), einmal gezeichnet und behalten. Nicht verändern.</summary>
    public static byte[] Image(WorkMode mode, WorkKind kind) => Images.GetOrAdd((mode, kind), at => new(() => Render(at.Item1, at.Item2))).Value;

    /// <summary>Zeichnet die Bilder für Ton, Feuerstein und Amboss im Voraus (im Hintergrund), sonst stockte das erste Öffnen.</summary>
    public static void Prepare()
    {
        foreach (var kind in (WorkKind[])[WorkKind.Clay, WorkKind.RedClay, WorkKind.FireClay])
            foreach (var mode in WorkModes.Clay) Image(mode, kind);
        foreach (var mode in WorkModes.Knapping) Image(mode, WorkKind.Knapping);
        foreach (var mode in WorkModes.Smithing) Image(mode, WorkKind.None);
    }

    /// <summary>Das Bild als RGBA, <see cref="Size"/> mal <see cref="Size"/>, der Hintergrund durchsichtig. Der Stoff ist der des Werkstücks, am Amboss glüht das Metall.</summary>
    public static byte[] Render(WorkMode mode, WorkKind kind)
    {
        var p = new Picture(Models.WorkTile(new Workpiece { Kind = kind }, 0, 0));
        switch (mode)
        {
            case WorkMode.ClayOne or WorkMode.ClayTwo or WorkMode.ClayThree: Brush(p, WorkModes.Brush(mode)); break;
            case WorkMode.ClayCopy: Copy(p); break;
            case WorkMode.ClayAuto: Pot(p); break;
            case WorkMode.KnapHand: Knap(p, knife: Workpieces.IsCarving(kind)); break;
            case WorkMode.KnapAuto: Blade(p); break;
            case WorkMode.SmithHit: Hit(p); break;
            case >= WorkMode.SmithUpsetUp and <= WorkMode.SmithUpsetLeft: Upset(p, WorkModes.UpsetTurn(mode)); break;
            case WorkMode.SmithSplit: Split(p); break;
            case WorkMode.SmithAuto: Forge(p); break;
        }
        return p.Paint();
    }

    /// <summary>Eine Platte aus fünf mal fünf Würfeln, darauf die Würfel, die ein Strich setzt.</summary>
    private static void Brush(Picture p, int brush)
    {
        for (int z = 0; z < 5; z++)
        for (int x = 0; x < 5; x++) p.Cube(x, 0, z);
        var at = Workpieces.Stroke(2, 2, brush);
        for (int z = at.Y0; z <= at.Y1; z++)
        for (int x = at.X0; x <= at.X1; x++) p.Cube(x, 1, z, Added);
    }

    private static bool Ring(int x, int z) => x is 0 or 3 || z is 0 or 3;

    /// <summary>Eine Schicht und darüber dieselbe noch einmal, dazwischen der Pfeil nach oben.</summary>
    private static void Copy(Picture p)
    {
        for (int z = 0; z < 4; z++)
        for (int x = 0; x < 4; x++)
        {
            if (!Ring(x, z)) continue;
            p.Cube(x, 0, z);
            p.Cube(x, 3.4f, z, Added);
        }
        p.Arrow(4.6f, 1.0f, 4.6f, 0, 2.7f);
    }

    private static readonly string[] PotRows = [".###.", "#...#", "#...#", "#...#", ".###."];

    /// <summary>Ein Topf, an dem gerade die oberste Reihe wächst.</summary>
    private static void Pot(Picture p)
    {
        for (int z = 0; z < 5; z++)
        for (int x = 0; x < 5; x++)
        {
            if (PotRows[z][x] != '#') continue;
            p.Cube(x, 0, z);
            p.Cube(x, 1, z);
            if (z < 3 && x > 0) p.Cube(x, 2, z, Added);
        }
        p.Turn(2.5f, 2.5f, 3.6f);
    }

    /// <summary>Ein Schlagstein oder ein Messer in der Hand trifft den Rand der Platte, ein Würfel springt ab.</summary>
    private static void Knap(Picture p, bool knife)
    {
        for (int z = 0; z < 5; z++)
        for (int x = 0; x < 5; x++)
            if (!(x == 4 && z >= 3)) p.Cube(x, 0, z);
        p.Box(5.4f, 0.4f, 3.7f, 6.4f, 1.4f, 4.7f, Waste);
        if (!knife) p.Box(3.2f, 1.5f, 2.1f, 4.9f, 3.2f, 3.8f, (150, 146, 138));
        else
        {
            p.Box(3.2f, 2.3f, 2.4f, 4.6f, 3.1f, 3.4f, (122, 82, 46)); // Griff, darunter die Klinge
            p.Box(3.7f, 0.9f, 2.7f, 4.7f, 2.3f, 3.1f, (190, 194, 204));
            p.Box(4.7f, 0.9f, 2.7f, 6.4f, 1.8f, 3.1f, (190, 194, 204));
        }
        p.Box(1.5f, 1.9f, 1.9f, 3.2f, 3.9f, 3.9f, Skin);            // Handrücken, darüber die vier Finger, vorn der Daumen
        for (int i = 0; i < 4; i++) p.Box(3.2f, 3.2f, 1.9f + i * 0.5f, 4.6f, 3.9f, 2.4f + i * 0.5f, Skin);
        p.Box(2.6f, 2.1f, 3.9f, 4.2f, 2.8f, 4.4f, Skin);
        p.Box(-0.9f, 2.1f, 2.1f, 1.5f, 3.7f, 3.7f, (112, 134, 92)); // Ärmel
    }

    private static readonly string[] BladeRows = ["..#..", ".###.", ".###.", ".###.", "..#.."];

    /// <summary>Aus der Platte wird eine Klinge, was noch wegmuss, ist orange.</summary>
    private static void Blade(Picture p)
    {
        for (int z = 0; z < 5; z++)
        for (int x = 0; x < 5; x++)
            if (BladeRows[z][x] == '#') p.Cube(x, 0, z);
            else if (x > 2 && z < 4) p.Cube(x, 0, z, Waste);
        p.Turn(2.5f, 2.5f, 3.6f);
    }

    private static void Anvil(Picture p) => p.Box(-0.6f, -1.2f, -0.6f, 5.6f, 0, 3.6f, (92, 94, 102));

    private static void Hammer(Picture p, float x, float y, float z)
    {
        p.Box(x - 0.9f, y, z - 0.7f, x + 0.9f, y + 1.3f, z + 0.7f, (158, 162, 172));
        p.Box(x - 0.25f, y + 0.4f, z + 0.7f, x + 0.25f, y + 0.9f, z + 3.6f, (150, 104, 60));
    }

    private static void Hit(Picture p)
    {
        Anvil(p);
        for (int z = 0; z < 3; z++)
        for (int x = 0; x < 5; x++) p.Cube(x, 0, z, Hot);
        p.Cube(2, 1, 1, Hot);
        Hammer(p, 2.5f, 3.1f, 1.5f);
    }

    /// <summary>Ein Würfel auf dem Stück und der Pfeil, wohin er rückt, vom Blick aus: hoch, rechts, runter oder links.</summary>
    private static void Upset(Picture p, int turn)
    {
        Anvil(p);
        for (int z = 0; z < 3; z++)
        for (int x = 0; x < 5; x++) p.Cube(x, 0, z, Hot);
        p.Cube(2, 1, 1, Added);
        const float reach = 2.2f;
        switch (turn)
        {
            case 0: p.Arrow(2.5f, 2.5f, 1.5f, 0, reach); break;
            case 1: p.Arrow(2.5f, 2.9f, 1.5f, reach, 0); break;
            case 2: p.Arrow(2.5f, 2.5f + reach / 0.866f, 1.5f, 0, -reach); break; // von oben auf den Würfel zu
            default: p.Arrow(2.5f, 2.9f, 1.5f, -reach, 0); break;
        }
    }

    private static void Split(Picture p)
    {
        Anvil(p);
        for (int z = 0; z < 3; z++)
        for (int x = 0; x < 4; x++)
            if (!(x == 3 && z == 2)) p.Cube(x, 0, z, Hot);
        p.Box(3.12f, 0.1f, 2.12f, 3.35f, 3.0f, 2.9f, (190, 194, 204)); // Schneide des Meißels in der Fuge
        p.Box(4.2f, 0, 2.1f, 5.2f, 1, 3.1f, Waste);
    }

    private static void Forge(Picture p)
    {
        for (int z = 0; z < 5; z++)
        for (int x = 0; x < 5; x++)
            if (BladeRows[z][x] == '#') p.Cube(x, 0, z, Hot);
        p.Turn(2.5f, 2.5f, 3.6f);
    }

    /// <summary>Sammelt Quader und Pfeile und malt sie so groß, dass alles ins Bild passt.</summary>
    private sealed class Picture(int tile)
    {
        private readonly List<(float X0, float Y0, float Z0, float X1, float Y1, float Z1, (float R, float G, float B)? Tint)> _boxes = [];
        private readonly List<(List<(float X, float Y)> Points, float? Plane)> _signs = [];
        private readonly byte[] _tile = TextureAtlas.BuildTileRgba(tile);
        private readonly float[] _depth = new float[N * N], _color = new float[N * N * 4];

        public void Cube(float x, float y, float z, (float, float, float)? tint = null) => Box(x, y, z, x + 1, y + 1, z + 1, tint);

        public void Box(float x0, float y0, float z0, float x1, float y1, float z1, (float, float, float)? tint = null) => _boxes.Add((x0, y0, z0, x1, y1, z1, tint));

        private static (float X, float Y) Flat(float x, float y, float z) => ((x - z) * Cos45, (x + z) * Cos45 * Sin30 - y * Cos30);

        private static float Near(float x, float y, float z) => (x + z) * Cos45 * Cos30 + y * Sin30;

        /// <summary>Gerader Pfeil, im Bild senkrecht (<paramref name="up"/> positiv: nach oben) oder waagrecht, vor allem anderen.</summary>
        public void Arrow(float x, float y, float z, float right, float up)
        {
            var (ox, oy) = Flat(x, y, z);
            float length = MathF.Sqrt(right * right + up * up), dx = right / length, dy = -up / length;
            (float, float) At(float along, float side) => (ox + dx * along - dy * side, oy + dy * along + dx * side);
            const float w = 0.28f, head = 0.75f;
            _signs.Add(([At(0, -w), At(length - head, -w), At(length - head, -head * 0.9f), At(length, 0), At(length - head, head * 0.9f), At(length - head, w), At(0, w)], null));
        }

        /// <summary>Pfeil rundum auf dem Boden.</summary>
        public void Turn(float x, float z, float radius)
        {
            const float w = 0.36f, from = 0.35f * MathF.PI, to = 1.95f * MathF.PI, head = 0.34f;
            const int steps = 40;
            (float, float) At(float turn, float r) => Flat(x + MathF.Cos(turn) * r, 0, z + MathF.Sin(turn) * r);
            var points = new List<(float, float)>();
            for (int i = 0; i <= steps; i++) points.Add(At(from + (to - from) * i / steps, radius + w));
            points.Add(At(to, radius + 1.1f));
            points.Add(At(to + head, radius));
            points.Add(At(to, radius - 1.1f));
            for (int i = steps; i >= 0; i--) points.Add(At(from + (to - from) * i / steps, radius - w));
            _signs.Add((points, 0));
        }

        public byte[] Paint()
        {
            var seen = new List<(float X, float Y)>();
            foreach (var b in _boxes)
                foreach (var (x, y, z) in ((float, float, float)[])[(b.X0, b.Y0, b.Z1), (b.X1, b.Y0, b.Z0), (b.X1, b.Y0, b.Z1), (b.X0, b.Y1, b.Z0), (b.X0, b.Y1, b.Z1), (b.X1, b.Y1, b.Z0)])
                    seen.Add(Flat(x, y, z));
            foreach (var s in _signs) seen.AddRange(s.Points);
            float x0 = seen.Min(p => p.X), x1 = seen.Max(p => p.X), y0 = seen.Min(p => p.Y), y1 = seen.Max(p => p.Y);
            float scale = (N - 6 * Samples) / MathF.Max(x1 - x0, y1 - y0), left = N / 2f - (x0 + x1) / 2 * scale, top = N / 2f - (y0 + y1) / 2 * scale;
            System.Array.Fill(_depth, float.MinValue);
            foreach (var b in _boxes)
            {
                Face(b.Tint, Top, scale, left, top, (b.X0, b.Y1, b.Z0), (b.X1 - b.X0, 0, 0), (0, 0, b.Z1 - b.Z0));
                Face(b.Tint, Left, scale, left, top, (b.X0, b.Y1, b.Z1), (b.X1 - b.X0, 0, 0), (0, b.Y0 - b.Y1, 0));
                Face(b.Tint, Right, scale, left, top, (b.X1, b.Y1, b.Z0), (0, 0, b.Z1 - b.Z0), (0, b.Y0 - b.Y1, 0));
            }
            foreach (var (points, plane) in _signs) Sign([.. points.Select(p => (p.X * scale + left, p.Y * scale + top))], plane, scale, top);
            return Shrink();
        }

        private void Face((float R, float G, float B)? tint, float light, float scale, float left, float top, (float X, float Y, float Z) o, (float X, float Y, float Z) a, (float X, float Y, float Z) b)
        {
            var (ox, oy) = Flat(o.X, o.Y, o.Z);
            var (ax, ay) = Flat(a.X, a.Y, a.Z);
            var (bx, by) = Flat(b.X, b.Y, b.Z);
            (ox, oy, ax, ay, bx, by) = (ox * scale + left, oy * scale + top, ax * scale, ay * scale, bx * scale, by * scale);
            float area = ax * by - bx * ay, wide = MathF.Abs(a.X + a.Y + a.Z), high = MathF.Abs(b.X + b.Y + b.Z);
            if (MathF.Abs(area) < 1e-3f) return;
            int fromX = System.Math.Max(0, (int)(ox + MathF.Min(0, ax) + MathF.Min(0, bx))), toX = System.Math.Min(N - 1, (int)(ox + MathF.Max(0, ax) + MathF.Max(0, bx)) + 1);
            int fromY = System.Math.Max(0, (int)(oy + MathF.Min(0, ay) + MathF.Min(0, by))), toY = System.Math.Min(N - 1, (int)(oy + MathF.Max(0, ay) + MathF.Max(0, by)) + 1);
            for (int y = fromY; y <= toY; y++)
            for (int x = fromX; x <= toX; x++)
            {
                float px = x + 0.5f - ox, py = y + 0.5f - oy, u = (px * by - bx * py) / area, v = (ax * py - px * ay) / area;
                if (u < 0 || v < 0 || u > 1 || v > 1) continue;
                float depth = Near(o.X + a.X * u + b.X * v, o.Y + a.Y * u + b.Y * v, o.Z + a.Z * u + b.Z * v);
                int at = y * N + x;
                if (depth <= _depth[at]) continue;
                _depth[at] = depth;
                float cu = u * wide, cv = v * high;
                bool edge = cu < Joint || cv < Joint || wide - cu < Joint || high - cv < Joint;
                int texel = (Texel(cv + o.Z + o.Y) * TextureAtlas.TileSize + Texel(cu + o.X)) * 4;
                float grey = (_tile[texel] + _tile[texel + 1] + _tile[texel + 2]) / 3f, shade = light * (edge ? 0.62f : 1);
                var (r, g, b2) = tint is { } t ? (t.R * Grain(grey), t.G * Grain(grey), t.B * Grain(grey)) : (_tile[texel], _tile[texel + 1], _tile[texel + 2]);
                (_color[at * 4], _color[at * 4 + 1], _color[at * 4 + 2], _color[at * 4 + 3]) = (r * shade, g * shade, b2 * shade, 1);
            }
        }

        private float? _mean;

        /// <summary>Gefärbte Würfel behalten die Körnung ihres Stoffs, aber nicht seine Helligkeit.</summary>
        private float Grain(float grey)
        {
            _mean ??= (float)Enumerable.Range(0, _tile.Length / 4).Average(i => (_tile[i * 4] + _tile[i * 4 + 1] + _tile[i * 4 + 2]) / 3.0);
            return System.Math.Clamp(1 + (grey - _mean.Value) / 400f, 0.9f, 1.1f);
        }

        private static int Texel(float at) => (int)MathF.Floor((at / 4 - MathF.Floor(at / 4)) * TextureAtlas.TileSize) % TextureAtlas.TileSize;

        /// <summary>Ein heller Umriss mit dunklem Rand; auf dem Boden liegend verdeckt ihn, was davor steht.</summary>
        private void Sign((float X, float Y)[] points, float? plane, float scale, float top)
        {
            const float rim = 2.2f * Samples;
            bool[] inside = new bool[N * N], near = new bool[N * N];
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
            {
                // Je Kante nur ihre eigene Umgebung: Links von ihr kippt innen und außen, dicht an ihr liegt der Rand
                var (ax, ay) = points[j];
                var (bx, by) = points[i];
                int fromX = System.Math.Max(0, (int)(MathF.Min(ax, bx) - rim)), toX = System.Math.Min(N - 1, (int)(MathF.Max(ax, bx) + rim));
                int fromY = System.Math.Max(0, (int)(MathF.Min(ay, by) - rim)), toY = System.Math.Min(N - 1, (int)(MathF.Max(ay, by) + rim));
                for (int y = fromY; y <= toY; y++)
                {
                    float py = y + 0.5f;
                    if (ay > py != by > py)
                    {
                        float cut = (bx - ax) * (py - ay) / (by - ay) + ax;
                        for (int x = 0; x < N && x + 0.5f < cut; x++) inside[y * N + x] ^= true;
                    }
                    for (int x = fromX; x <= toX; x++)
                    {
                        float px = x + 0.5f, t = System.Math.Clamp(((px - ax) * (bx - ax) + (py - ay) * (by - ay)) / MathF.Max(1e-6f, (bx - ax) * (bx - ax) + (by - ay) * (by - ay)), 0, 1);
                        float dx = ax + (bx - ax) * t - px, dy = ay + (by - ay) * t - py;
                        if (dx * dx + dy * dy <= rim * rim) near[y * N + x] = true;
                    }
                }
            }
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int at = y * N + x;
                if (!inside[at] && !near[at]) continue;
                if (plane is { } high)
                {
                    float sum = ((y + 0.5f - top) / scale + high * Cos30) / (Cos45 * Sin30);
                    if (sum * Cos45 * Cos30 + high * Sin30 <= _depth[at]) continue;
                }
                var (r, g, b) = inside[at] ? White : Dark;
                (_color[at * 4], _color[at * 4 + 1], _color[at * 4 + 2], _color[at * 4 + 3]) = (r, g, b, 1);
            }
        }

        private byte[] Shrink()
        {
            var data = new byte[Size * Size * 4];
            for (int i = 0; i < Size * Size; i++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int s = 0; s < Samples * Samples; s++)
                {
                    int at = ((i / Size * Samples + s / Samples) * N + i % Size * Samples + s % Samples) * 4;
                    (r, g, b, a) = (r + _color[at], g + _color[at + 1], b + _color[at + 2], a + _color[at + 3]);
                }
                if (a <= 0) continue;
                (data[i * 4], data[i * 4 + 1], data[i * 4 + 2], data[i * 4 + 3]) = (Channel(r / a), Channel(g / a), Channel(b / a), Channel(a / (Samples * Samples) * 255));
            }
            return data;
        }

        private static byte Channel(float v) => (byte)System.Math.Clamp(v + 0.5f, 0, 255);
    }
}
