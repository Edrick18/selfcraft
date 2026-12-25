using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Gefäße und Flüssigkeiten der Heilmittel im Stil der Getränke: Tonbecher, Kochtopf, Schüssel, Holzeimer, Tropfen und Oberflächen sehen
/// aus wie ihre Geschwister (Becher mit Met, Eimer mit Wodka, Kochtopf mit Eintopf), nur mit der Farbe ihrer Flüssigkeit. Sie sind wie
/// diese im 16er-Raster gezeichnet und verdoppelt, ohne Umriss, mit demselben gebrannten Ton (176, 100, 62). Die Formen leihen sie sich
/// von den Geschwistern (<see cref="CupPixel"/>, <see cref="WoodenBucket"/>, die Schüssel und der Topf aus <c>TextureAtlas.Realism.cs</c>),
/// damit ein Becher Tinktur neben einem Becher Met nicht wie ein anderes Gefäß wirkt.
/// <para>Die Flüssigkeiten (<see cref="HealLiquid"/>) unterscheiden sich von denen der Getränke: Tee gelbgrün-golden und durchscheinend,
/// Kräutertinktur dunkles Oliv-Braun (Wodka mit Kraut), Honigtinktur warmes Bernstein, Heiltrank rötliches Kupfergold.</para>
/// </summary>
public static partial class TextureAtlas
{
    private const int LiquidTincture = 0, LiquidHoney = 1, LiquidDraught = 2, LiquidTea = 3;

    /// <summary>Grundfarben der Flüssigkeiten: Kräutertinktur, Honigtinktur, Heiltrank, Heilkräutertee.</summary>
    private static readonly (int R, int G, int B)[] HealLiquid = [(126, 98, 32), (180, 114, 30), (204, 86, 40), (150, 126, 44)];

    private static Texel Liquid(int which, double shade) => Shade(HealLiquid[which].R, HealLiquid[which].G, HealLiquid[which].B, shade);

    /// <summary>Gezeichnet im 16er-Raster; <paramref name="draw"/> bekommt Spalte, Zeile (0 bis 15), das Rauschen je Bildpunkt und je 2 × 2 Punkte.</summary>
    private static Texel HealDoubled(int tile, int x, int y, Func<int, int, double, double, Texel> draw)
    {
        int gx = x / 2, gy = y / 2;
        double n = Hashing.Unit(tile * 7919, gx, gy, 1) * 2 - 1;
        double n2 = Hashing.Unit(tile * 7919, gx / 2, gy / 2, 2) * 2 - 1;
        return draw(gx, gy, n, n2);
    }

    /// <summary>
    /// Zwei geschwungene Fäden Dampf über der Öffnung (16er-Raster): unten kräftig, nach oben blasser und zur Seite versetzt (der linke kippt nach links,
    /// der rechte nach rechts), damit es wie Dampf aussieht und nicht wie zwei weiße Stäbchen.
    /// </summary>
    private static Texel? HealSteam(int gx, int gy, int leftBase, int rightBase)
    {
        if (gx == leftBase && gy == 2) return Shade(240, 242, 242, 0);
        if (gx == leftBase - 1 && gy == 1) return Shade(222, 228, 230, 0);
        if (gx == leftBase && gy == 0) return Shade(200, 206, 212, 0);
        if (gx == rightBase && gy == 2) return Shade(240, 242, 242, 0);
        if (gx == rightBase + 1 && gy == 1) return Shade(222, 228, 230, 0);
        if (gx == rightBase && gy == 0) return Shade(200, 206, 212, 0);
        return null;
    }

    // ---------------- Becher ----------------

    /// <summary>
    /// Der Tonbecher der Getränke mit der Flüssigkeit <paramref name="liquid"/> im Mund: Tee dampft, die Tinktur trägt zwei Kräuterflocken,
    /// im Heiltrank glänzen zwei Funken (Goldtupfer, kein Stern).
    /// </summary>
    private static Texel HealCup(int gx, int gy, double n, int liquid)
    {
        double ex = (gx + 0.5 - 8) / 4.2, ey = (gy + 0.5 - 5) / 2.2;
        if (ex * ex + ey * ey > 0.55)
        {
            var cup = CupPixel(gx, gy, n, -1, raw: false);
            return cup.A == 0 && liquid == LiquidTea && HealSteam(gx, gy, 6, 9) is { } steam ? steam : cup;
        }
        // der Mund
        if (liquid == LiquidTincture && (gx, gy) is (6, 4) or (9, 5)) return Shade(92, 136, 58, n * 8);
        if (liquid == LiquidDraught && (gx, gy) is (6, 4) or (9, 5)) return Shade(250, 196, 92, n * 6);
        double shade = n * 8 + (gy <= 3 ? -14 : gy >= 6 ? -6 : 0); // hinten, unter dem Rand, fällt Schatten hinein
        if (liquid == LiquidTea && (gx, gy) is (7, 4) or (8, 5)) shade += 18; // Glanz
        return Liquid(liquid, shade);
    }

    // ---------------- Kochtopf mit Tee ----------------

    /// <summary>Der Kochtopf der Eintöpfe (<c>TilePot</c>), oben statt der Mahlzeit der Tee, darüber der Dampf.</summary>
    private static Texel HealTeaPot(int gx, int gy, double n, double n2)
    {
        double half = 6.2 - System.Math.Abs(gy - 9.5) * 0.28;
        if (gy <= 4 && System.Math.Abs(gx - 7.5) < half - 1.3 && gy >= 3) return Liquid(LiquidTea, n * 9 + (gy == 3 ? -14 : 0) + ((gx, gy) is (7, 4) or (9, 4) ? 16 : 0));
        var body = RealismPixel(BlockRegistry.TilePot, gx, gy, n, n2);
        return body.A == 0 && HealSteam(gx, gy, 5, 10) is { } steam ? steam : body;
    }

    // ---------------- Wundsalbe: die Schüssel mit Salbe ----------------

    /// <summary>Die Schüssel der Eintöpfe (<c>TileBowl</c>), gefüllt mit gelbgrüner Salbe aus Fett und Kräutern, ein paar dunkelgrüne Reste darin.</summary>
    private static Texel HealSalveBowl(int gx, int gy, double n, double n2)
    {
        double dx = (gx - 7.5) / 7.0, dy = (gy - 8.5) / 4.8;
        if (dx * dx + dy * dy <= 0.6 && gy < 9)
        {
            double h = Hashing.Unit(8815, gx, gy, 5);
            if (h < 0.16) return Shade(84, 118, 52, n * 8); // Kräuterrest
            if ((gx, gy) is (5, 6) or (6, 5)) return Shade(232, 226, 150, 0); // Glanz oben links
            return Shade(192, 184, 88, n * 9 + n2 * 5 + (gy <= 5 ? -12 : 0));
        }
        return RealismPixel(BlockRegistry.TileBowl, gx, gy, n, n2);
    }

    // ---------------- Tropfen im Fass ----------------

    /// <summary>Der Tropfen der Getränke (Liter im Fass) in der Farbe der Flüssigkeit.</summary>
    private static Texel HealDrop(int gx, int gy, double n, int liquid)
    {
        double dx = (gx + 0.5 - 8) / 4.5, dy = (gy + 0.5 - 10) / 4.5;
        bool drop = dx * dx + dy * dy <= 1 || gy >= 3 && gy < 10 && System.Math.Abs(gx + 0.5 - 8) <= (gy - 3) * 0.6;
        return drop ? Liquid(liquid, n * 8 - dy * 14) : Clear;
    }

    // ---------------- Eimer ----------------

    private static Texel HealBucket(int gx, int gy, double n, int liquid) => WoodenBucket(gx, gy, n, Liquid(liquid, n * 8));

    // ---------------- Oberfläche im Becher und im Topf ----------------

    /// <summary>
    /// Die Oberfläche der Flüssigkeit für die Modelle (Becher am Boden, Kochtopf): überall etwa gleich, weil das Modell je nach Größe einen
    /// anderen Ausschnitt der Kachel zeigt. Tee ist gelbgrün-golden mit hellen Glanzpunkten, einzelnen grünen Blattstückchen und ein paar
    /// dunklen, durchgezogenen Fasern; die Tinktur dunkel mit Kräuterflocken, der Trank mit Goldfunken.
    /// </summary>
    private static Texel HealTop(int gx, int gy, double n, double n2, int liquid)
    {
        double h = Hashing.Unit(8830 + liquid, gx, gy, 7);
        double shade = n * 7 + n2 * 6;
        if (liquid == LiquidTea) shade = n * 8 + n2 * 11 - 4; // der Tee ist ungleichmäßig: hier dunkler gezogen, dort heller
        switch (liquid)
        {
            case LiquidTea:
                if (h < 0.025) return Shade(104, 136, 56, n * 10);        // ein grünes Blattstück
                if (h < 0.045) return Shade(104, 80, 32, n * 8);          // eine dunkle, durchgezogene Faser
                if (h > 0.95) return Shade(208, 184, 96, n * 6);          // Glanz
                return Liquid(LiquidTea, shade);
            case LiquidTincture:
                if (h < 0.07) return Shade(88, 128, 54, n * 8);
                if (h > 0.95) return Shade(172, 150, 76, n * 6);
                return Liquid(LiquidTincture, shade);
            case LiquidDraught:
                if (h > 0.93) return Shade(252, 196, 96, n * 6);
                return Liquid(LiquidDraught, shade);
            default:
                return Liquid(liquid, shade);
        }
    }
}
