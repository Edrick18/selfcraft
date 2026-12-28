namespace Selfcraft.Core.Meshing;

/// <summary>Zeichen der Karte, die kein Marker sind, in derselben Hand: man selbst, Mitspieler, Pfeile und die Windrose.</summary>
public static partial class MarkPaint
{
    private const int Umber = 0x5B4428, Paper = 0xDCC79A, RedChalk = 0xA8392A, RedShade = 0x742114, Woad = 0x3F6A86, WoadLight = 0x7F9FB0;

    /// <summary>So viele Blickrichtungen gibt es als eigenes Bild.</summary>
    public const int Turns = 72;

    /// <summary>Die nächste dieser Richtungen zu einem Winkel (Bogenmaß).</summary>
    public static int TurnOf(double angle) => ((int)System.Math.Round(angle / System.Math.Tau * Turns) % Turns + Turns) % Turns;

    /// <summary>
    /// Zeichnet eine gedrehte Form: <paramref name="shape"/> bekommt Punkte im Maß der Form (voraus ist oben, y zeigt nach unten) und liefert Abstand und Farbe.
    /// Richtung 0 schaut nach Norden, größer dreht nach links.
    /// </summary>
    private static byte[] Turned(int turn, double radius, int size, double rim, Func<double, double, (double Far, int Rgb)> shape)
    {
        var pixels = new byte[size * size * 4];
        double angle = turn * System.Math.Tau / Turns, sin = System.Math.Sin(angle), cos = System.Math.Cos(angle);
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            double x = px + 0.5 - size / 2.0, y = py + 0.5 - size / 2.0;
            var (far, rgb) = shape((x * cos - y * sin) / radius, (x * sin + y * cos) / radius);
            Ink(pixels, (py * size + px) * 4, far * radius + Shaky(px, py, size), rim, Step(Of(rgb), Brush(px, py, 5)));
        }
        return pixels;
    }

    /// <summary>Der eigene Ort: Pfeilspitze in Rötel, eine Hälfte im Schatten. <paramref name="radius"/>: von der Mitte bis zur Spitze.</summary>
    public static byte[] Me(int turn, double radius, int size) => Turned(turn, radius, size, System.Math.Max(1.2, radius * 0.13), (x, y) =>
        (Poly(x, y, (0, -1), (0.68, 0.8), (0, 0.35), (-0.68, 0.8)), x < 0 ? RedChalk : RedShade));

    /// <summary>Ein Mitspieler: ein Punkt in Waidblau mit einer Nase in Blickrichtung.</summary>
    public static byte[] Other(int turn, double radius, int size)
    {
        double angle = turn * System.Math.Tau / Turns, sin = System.Math.Sin(angle), cos = System.Math.Cos(angle);
        return Turned(turn, radius, size, 1.5, (x, y) =>
            (Min(Disc(x, y, 0, 0, 1), Poly(x, y, (0, -1.65), (0.75, -0.5), (-0.75, -0.5))), x * cos + y * sin + y * cos - x * sin < -0.5 ? WoadLight : Woad)); // das Licht kommt immer von oben links
    }

    /// <summary>Kleine Spitze in der Farbe eines Markers, die zu ihm nach draußen zeigt.</summary>
    public static byte[] Pointer(int turn, int rgb, double radius, int size)
    {
        int fill = Pigment(rgb);
        return Turned(turn, radius, size, 1.3, (x, y) => (Poly(x, y, (0, -1), (0.85, 0.7), (-0.85, 0.7)), fill));
    }

    /// <summary>Das eigene Reittier: ein Geweih über dem Kopf auf hellem Grund.</summary>
    public static byte[] Mount(double radius, int size) => Turned(0, radius, size, 1.4, (x, y) =>
    {
        double ax = System.Math.Abs(x); // beide Stangen gleich
        double antler = System.Math.Min(System.Math.Min(Line(ax, y, 0.12, 0.3, 0.42, -0.08, 0.1), Line(ax, y, 0.42, -0.08, 0.54, -0.66, 0.09)),
            System.Math.Min(Line(ax, y, 0.42, -0.08, 0.72, -0.14, 0.08), Line(ax, y, 0.5, -0.42, 0.22, -0.64, 0.08)));
        return (Disc(x, y, 0, 0, 1), System.Math.Min(antler, Disc(x, y, 0, 0.42, 0.25)) < 0 ? Umber : Paper);
    });

    /// <summary>Pfeil nach unten vor einer Tiefe, nur aus Tinte.</summary>
    public static byte[] Down(int size)
    {
        var pixels = new byte[size * size * 4];
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            double x = px + 0.5 - size / 2.0, y = py + 0.5 - size / 2.0, h = size / 2.0 - 1;
            Ink(pixels, (py * size + px) * 4, Min(Box(x, y, 0, -h * 0.4, 1, h * 0.6), Poly(x, y, (-3.6, 0), (3.6, 0), (0, h))), 0, Of(Dark));
        }
        return pixels;
    }

    /// <summary>
    /// Windrose, Norden oben in Rötel: ein durchscheinendes Stück Papier, zwei mit der Feder gezogene Kreise und acht Spitzen, halb hell und halb dunkel.
    /// </summary>
    public static byte[] Rose(double radius, int size)
    {
        var pixels = new byte[size * size * 4];
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            double x = px + 0.5 - size / 2.0, y = py + 0.5 - size / 2.0, far = System.Math.Sqrt(x * x + y * y), shaky = (Noise(px / 4, py / 4, 3) - 0.5) * 0.9;
            int at = (py * size + px) * 4, around = (int)((System.Math.Atan2(x, -y) / System.Math.Tau + 1) * 40);
            if (far - radius + shaky > 0.8) continue;
            if (far - radius + shaky > -0.9) Put(pixels, at, Of(Dark), 0.9);
            else if (System.Math.Abs(far - radius * 0.86 + shaky) < 0.55 && Noise(around, 0, 4) > 0.22) Put(pixels, at, Of(Umber), 0.75);
            else Put(pixels, at, Step(Of(Paper), Brush(px, py, 9)), 0.62);
            // erst die kleinen schrägen Spitzen, darüber die großen
            for (int k = 0; k < 8; k++)
            {
                int way = k < 4 ? 2 * k + 1 : 2 * (k - 4);
                double angle = way * System.Math.PI / 4, along = x * System.Math.Sin(angle) - y * System.Math.Cos(angle), across = x * System.Math.Cos(angle) + y * System.Math.Sin(angle);
                double length = radius * (way % 2 == 0 ? 0.84 : 0.55), wide = radius * (way % 2 == 0 ? 0.2 : 0.15);
                double edge = Poly(across, -along, (0, 0), (wide, -wide), (0, -length), (-wide, -wide)) + shaky * 0.5;
                if (edge >= 1.1) continue;
                bool bright = across < 0;
                Put(pixels, at, Of(edge >= 0 ? Dark : way == 0 ? bright ? RedChalk : RedShade : bright ? 0xE9D9AE : Umber), 1);
            }
            if (far + shaky < radius * 0.075) Put(pixels, at, Of(Dark), 1);
        }
        return pixels;
    }
}
