using System.Numerics;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Der ganze Fisch als Gegenstand, abgeleitet aus seiner Figur (<see cref="FishFigures"/>): dieselben Quader, und auf den Kacheln ihr Bild von
/// der Seite und von oben. Kacheln liegen nach dem Ort auf einem Quader; weil Form und Bild dieselbe Abbildung nehmen, sitzen Auge, Binden und
/// Tupfen genau. Der Fisch liegt längs X, die Nase bei kleinem X.
/// </summary>
internal sealed class FishPaint
{
    /// <summary>Kacheln je Art: Seite, von oben, zwei Flossenfarben.</summary>
    public const int Side = 0, Top = 1, FinA = 2, FinB = 3, PerKind = 4;

    /// <summary>
    /// Erste Kachel der Art. Die Gruppe „Fische“ hat nur für die ersten neun Platz; die Oberflächen der nächsten liegen bei der des Meilers, die selbst
    /// keine braucht (<c>TextureAtlas.MoreFishesTexel</c>), die ab <see cref="Fishes.LateFrom"/> beim Paket Water.
    /// </summary>
    public static int FirstTile(FishKind kind) => (int)kind < FishItems.FirstKinds ? Modern.Tile(ModernGroup.Fishes, (int)kind * PerKind)
        : (int)kind < Fishes.LateFrom ? Modern.Tile(ModernGroup.Charring, ((int)kind - FishItems.FirstKinds) * PerKind)
        : Content.WaterArt.FirstTile + ((int)kind - Fishes.LateFrom) * PerKind;

    /// <summary>
    /// Dünner wird kein Teil (halbe Dicke in Pixeln), Kleineres fällt weg. Flossen hintereinander sind verschieden dick, sonst lägen ihre Flächen in
    /// einer Ebene und flimmerten.
    /// </summary>
    private const float Thinnest = 0.3f, FinStep = 0.09f, Smallest = 0.14f;
    private const int FinSteps = 3;

    /// <summary>Ein Quader der Figur: Mitte und halbe Kanten, seine mittlere Farbe und wo seine Ecken in der Figur stehen.</summary>
    private readonly record struct Part(Joint Joint, Vector3 At, Vector3 X, Vector3 Y, Vector3 Z, Vector3 Color, int First)
    {
        /// <summary>Teile des Körpers liegen gerade, Flossen und Barteln schräg.</summary>
        public bool Straight => MathF.Abs(X.Y) + MathF.Abs(X.Z) + MathF.Abs(Y.X) + MathF.Abs(Y.Z) < 1e-4f;
        public bool IsEye => Joint == Joint.Head && Straight && At.X != 0;
    }

    private static readonly FishPaint?[] Built = new FishPaint?[Fishes.All.Length];

    public static FishPaint Of(FishKind kind)
    {
        lock (Built) return Built[(int)kind] ??= new FishPaint(kind);
    }

    private readonly Figure _figure;
    private readonly Part[] _body, _fins;
    private readonly Part[] _eyes;
    private readonly bool _flat; // ein Plattfisch, aufgestellt: Seine Oberseite zeigt zur Seite
    private readonly int _tiles;
    private readonly float _scale; // Pixel je Block
    private readonly Vector3 _finA, _finB;
    private readonly Texel[]?[] _painted = new Texel[]?[PerKind];

    private FishPaint(FishKind kind)
    {
        _figure = FishFigures.Of(kind);
        _tiles = FirstTile(kind);
        _flat = FishWays.IsFlat(kind);
        // Kleine Fische sind auch in der Hand kleiner, aber nie winzig
        float length = (float)Fishes.Get(kind).Length;
        _scale = MathF.Min(15.4f, 8.2f + length * 8.5f) / length;
        var all = Parts(_figure).Select(p => _flat ? Raised(p) : p).ToArray();
        // Die Figur dreht sich um die Körpermitte; als Gegenstand sitzt sie mit Flossen und Schwanz mittig
        Vector3 low = new(float.MaxValue), high = new(float.MinValue);
        foreach (var p in all)
        {
            var reach = Vector3.Abs(p.X) + Vector3.Abs(p.Y) + Vector3.Abs(p.Z);
            low = Vector3.Min(low, p.At - reach);
            high = Vector3.Max(high, p.At + reach);
        }
        var mid = ((low + high) / 2) with { X = 0 };
        for (int i = 0; i < all.Length; i++) all[i] = all[i] with { At = all[i].At - mid };
        _eyes = [.. all.Where(p => p.IsEye && p.At.X > 0)];
        _body = [.. all.Where(p => p.Straight && !p.IsEye && p.Joint != Joint.Beard && Size(p) > Smallest)];
        _fins = [.. all.Where(p => !p.IsEye && (!p.Straight || p.Joint == Joint.Beard) && Size(p) > Smallest)];
        // Zwei Farben für die Flossen: die des Schwanzes und die, die sich von ihr am meisten unterscheidet
        _finA = _fins.First(p => p.Joint == Joint.Beard).Color;
        _finB = _fins.MaxBy(p => (p.Color - _finA).LengthSquared()).Color;
        float Size(Part p) => MathF.Max(p.X.Length(), MathF.Max(p.Y.Length(), p.Z.Length())) * _scale;
    }

    /// <summary>Die Figur besteht nur aus Quadern zu je 24 Ecken: je Achse erst die Fläche davor, dann die dahinter.</summary>
    private static IEnumerable<Part> Parts(Figure f)
    {
        for (int v = 0; v < f.Positions.Length; v += 24)
        {
            Vector3 Face(int axis, int side) => (f.Positions[v + (axis * 2 + side) * 4] + f.Positions[v + (axis * 2 + side) * 4 + 2]) / 2;
            var color = Vector3.Zero;
            for (int i = 0; i < 24; i += 4) color += f.Average[v + i] / 6;
            yield return new Part(f.Parts[v], (Face(0, 0) + Face(0, 1)) / 2, (Face(0, 1) - Face(0, 0)) / 2, (Face(1, 1) - Face(1, 0)) / 2, (Face(2, 1) - Face(2, 0)) / 2, color, v);
        }
    }

    /// <summary>Tauscht Höhe und Breite: So wird aus der liegenden Scheibe ein aufrechter Fisch, den man in der Hand und im Symbol erkennt.</summary>
    private static Part Raised(Part p)
    {
        static Vector3 Swap(Vector3 v) => new(v.Y, v.X, v.Z);
        return p with { At = Swap(p.At), X = Swap(p.Y), Y = Swap(p.X), Z = Swap(p.Z) };
    }

    /// <summary>Wo im Gegenstand die Augen sitzen, nur x und y zählen (Paket Bauen und Deko: ausgestopfte Fische).</summary>
    internal IEnumerable<Vector3> EyeSpots => _eyes.Select(e => new Vector3(8) + new Vector3(e.At.Z, e.At.Y, -e.At.X) * _scale);

    // ---------------- Form ----------------

    /// <summary>Aufrecht wie im Wasser: in der Hand, am Boden, im Symbol.</summary>
    public List<ModelBox> Upright()
    {
        var list = new List<ModelBox>();
        // Flossen zuerst: Was später kommt, weicht beim Entflimmern aus, und der Körper hat dafür Fleisch genug
        for (int i = 0; i < _fins.Length; i++) list.Add(Slanted(Item(_fins[i].At), Turned(_fins[i].X), Turned(_fins[i].Y), Turned(_fins[i].Z), i, FinTile(_fins[i])));
        foreach (var p in _body)
        {
            Vector3 c = Item(p.At), h = new(Half(p.Z), Half(p.Y), Half(p.X));
            list.Add(new(c.X - h.X, c.Y - h.Y, c.Z - h.Z, c.X + h.X, c.Y + h.Y, c.Z + h.Z, _tiles + Side, TopTile: _tiles + Top));
        }
        return list;

        Vector3 Item(Vector3 at) => new Vector3(8) + Turned(at);
        Vector3 Turned(Vector3 v) => new Vector3(v.Z, v.Y, -v.X) * _scale;
    }

    /// <summary>Auf der Seite liegend, unten bei <paramref name="floor"/> Pixeln, um die Mitte des Blocks nach <paramref name="facing"/> gedreht.</summary>
    public List<ModelBox> Lying(float floor, int facing)
    {
        float angle = -90 * facing, rad = angle * MathF.PI / 180, thick = _body.Max(p => Half(p.X));
        var list = new List<ModelBox>();
        for (int i = 0; i < _fins.Length; i++)
        {
            var p = _fins[i];
            if (p.At.X < -0.001f) continue; // was unter ihm klemmt, sieht niemand
            var c = Turn(Flat(p.At)) + new Vector3(8, floor + thick, 8);
            list.Add(Slanted(c, Turn(Flat(p.X)), Turn(Flat(p.Y)), Turn(Flat(p.Z)), i, FinTile(p)));
        }
        foreach (var p in _body)
        {
            Vector3 c = Flat(p.At), h = new(Half(p.Z), Half(p.X), Half(p.Y));
            c += new Vector3(8, floor + thick, 8);
            // die Seite liegt oben: Dort steht ihr Bild, um den Rand das von oben
            list.Add(new(c.X - h.X, c.Y - h.Y, c.Z - h.Z, c.X + h.X, c.Y + h.Y, c.Z + h.Z, _tiles + Top, RotY: angle, Ox: 8, Oz: 8, TopTile: _tiles + Side));
        }
        return list;

        Vector3 Flat(Vector3 v) => new Vector3(v.Z, v.X, -v.Y) * _scale;
        Vector3 Turn(Vector3 v) => new(v.X * MathF.Cos(rad) + v.Z * MathF.Sin(rad), v.Y, -v.X * MathF.Sin(rad) + v.Z * MathF.Cos(rad));
    }

    private float Half(Vector3 edge) => MathF.Max(edge.Length() * _scale, Thinnest);

    private int FinTile(Part p) => _tiles + ((p.Color - _finA).LengthSquared() <= (p.Color - _finB).LengthSquared() ? FinA : FinB);

    /// <summary>Ein schräger Quader um seine Mitte: Aus den halben Kanten werden Maße und Drehungen (erst um X, dann Y, dann Z).</summary>
    private static ModelBox Slanted(Vector3 c, Vector3 a, Vector3 b, Vector3 d, int index, int tile)
    {
        float thin = Thinnest + index % FinSteps * FinStep;
        Vector3[] edges = [a, b, d];
        var x = edges.MaxBy(e => MathF.Abs(e.X) / e.Length());
        var y = edges.Where(e => e != x).MaxBy(e => MathF.Abs(e.Y) / e.Length());
        var z = edges.First(e => e != x && e != y);
        Vector3 h = new(MathF.Max(x.Length(), thin), MathF.Max(y.Length(), thin), MathF.Max(z.Length(), thin));
        var (ux, uy) = (Vector3.Normalize(x.X < 0 ? -x : x), Vector3.Normalize(y.Y < 0 ? -y : y));
        var uz = Vector3.Cross(ux, uy);
        const float Degrees = 180 / MathF.PI;
        return new(c.X - h.X, c.Y - h.Y, c.Z - h.Z, c.X + h.X, c.Y + h.Y, c.Z + h.Z, tile, RotX: MathF.Atan2(uy.Z, uz.Z) * Degrees,
            RotY: MathF.Asin(System.Math.Clamp(-ux.Z, -1, 1)) * Degrees, RotZ: MathF.Atan2(ux.Y, ux.X) * Degrees, Ox: c.X, Oy: c.Y, Oz: c.Z);
    }

    // ---------------- Bilder ----------------

    public Texel Pixel(int tile, int px, int py)
    {
        lock (_painted)
            return (_painted[tile] ??= tile switch { Side => PaintSide(), Top => PaintTop(), FinA => PaintFin(_finA), _ => PaintFin(_finB) })[py * TextureAtlas.TileSize + px];
    }

    private Texel[] PaintSide()
    {
        var image = Paint((x, y) => Look((y - 8) / -_scale, (x - 8) / _scale, 0));
        // Das Auge ist kleiner als zwei Bildpunkte: Pupille und Iris setzen, statt sie dem Zufall zu überlassen
        foreach (var eye in _eyes)
        {
            const int Size = TextureAtlas.TileSize;
            int ex = (int)((8 + eye.At.Z * _scale) / 16 * Size), ey = (int)((8 - eye.At.Y * _scale) / 16 * Size);
            var iris = eye.Color * 1.15f;
            for (int y = ey - 1; y <= ey + 1; y++)
            for (int x = ex - 1; x <= ex + 1; x++)
                if (eye.Y.Length() * _scale > 0.4f || x == ex || y == ey) image[y * Size + x] = Rgb(iris * (y > ey ? 0.8f : 1));
            image[ey * Size + ex] = (12, 13, 16, 255);
        }
        return image;
    }

    private Texel[] PaintTop() => Paint((x, z) => Look((8 - z) / _scale, (x - 8) / _scale, 1));

    private static Texel[] Paint(Func<float, float, Vector3> look)
    {
        const int Size = TextureAtlas.TileSize;
        var image = new Texel[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
            image[y * Size + x] = Rgb(look((x + 0.5f) * 16 / Size, (y + 0.5f) * 16 / Size));
        return image;
    }

    /// <summary>
    /// Was man dort am Körper sieht, von rechts (<paramref name="axis"/> 0, <paramref name="across"/> ist die Höhe) oder von oben (1, die Breite).
    /// Neben dem Fisch gilt der nächste Punkt an seinem Rand.
    /// </summary>
    private Vector3 Look(float across, float along, int axis)
    {
        (float Off, float Out, Vector3 Color) best = (float.MaxValue, float.MinValue, default);
        foreach (var p in _body)
        {
            float mid = axis == 0 ? p.At.Y : p.At.X, wide = axis == 0 ? p.Y.Y : p.X.X, deep = p.Z.Z;
            float s = (across - mid) / wide, t = (along - p.At.Z) / deep;
            float cs = System.Math.Clamp(s, -0.98f, 0.98f), ct = System.Math.Clamp(t, -0.98f, 0.98f);
            float off = MathF.Max(MathF.Abs(s - cs) * wide, MathF.Abs(t - ct) * deep), outer = axis == 0 ? p.At.X + p.X.X : p.At.Y + p.Y.Y;
            off = off < 0.001f ? 0 : off;
            if (off > best.Off || off == best.Off && outer <= best.Out) continue;
            int first = p.First + ((_flat ? 1 - axis : axis) * 2 + 1) * 4;
            var uv = _figure.Uv[first] + (_figure.Uv[first + 1] - _figure.Uv[first]) * ((cs + 1) / 2) + (_figure.Uv[first + 3] - _figure.Uv[first]) * ((ct + 1) / 2);
            int o = ((int)(uv.Y * _figure.TextureHeight) * _figure.TextureWidth + (int)(uv.X * _figure.TextureWidth)) * 3;
            best = (off, outer, new Vector3(_figure.Pixels[o], _figure.Pixels[o + 1], _figure.Pixels[o + 2]) / 255);
        }
        return best.Color;
    }

    private static Texel[] PaintFin(Vector3 color)
    {
        const int Size = TextureAtlas.TileSize;
        var image = new Texel[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
            image[y * Size + x] = Rgb(color * ((x / 2 & 1) == 0 ? 1.12f : 0.9f)); // Strahlen
        return image;
    }

    private static Texel Rgb(Vector3 c)
    {
        static byte B(float v) => (byte)System.Math.Clamp(v * 255, 0, 255);
        return (B(c.X), B(c.Y), B(c.Z), 255);
    }
}
