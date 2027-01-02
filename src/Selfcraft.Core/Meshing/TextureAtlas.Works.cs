using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Gruppe „Fabrikbau“: 0 Schlackenstein, 1 Thomasmehl, ab 40 Symbole.</summary>
public static partial class TextureAtlas
{
    private static Texel? WorksTexel(int k, int x, int y)
    {
        int icon = k - Modern.GroupSurfaces;
        if (icon == 0) return SlagIconTexel(x, y);
        // Symbol jedes weiteren Bausteins, solange er kein eigenes hat: die Wand von vorn wie bei Ziegel und Feuerziegel
        if (icon >= 0 && icon < Works.Kinds.Length && Works.Kinds[icon].First < BlockIds.WorksFrom + Works.MasonryIds) k = Works.Kinds[icon].Tile;
        return k switch
        {
            Works.TileSlagBrick => SlagBrickTexel(x, y),
            // schweres, rostbraunes Mehl, dunkler als Feuersteinmehl und Asche
            Works.TileThomasMeal => MfPowder(x, y, (82, 68, 60), (56, 47, 44), (108, 92, 80), 9701, 0.12, 0.05),
            _ => null,
        };
    }

    /// <summary>Lagen des Schlackensteins: Anfang, Höhe, Versatz und Länge des ersten der beiden Steine.</summary>
    private static readonly (int Y, int H, int Shift, int First)[] SlagCourses = [(0, 11, 0, 18), (11, 10, 9, 15), (21, 11, 4, 17)];

    /// <summary>Farben der sechs Steine: nah beieinander, sonst wiederholt sich ein auffälliger Stein in jedem Block einer großen Mauer.</summary>
    private static readonly (int R, int G, int B)[] SlagStones = [(80, 81, 86), (87, 85, 86), (79, 82, 85), (88, 84, 84), (78, 80, 87), (83, 84, 86)];

    /// <summary>
    /// Schlackenstein: gegossene Quader in drei Lagen, blauschwarz bis braunschwarz, die Kanten vom Guss gerundet. Die Flächen sind muschelig
    /// gebrochen wie dickes Glas: große, leicht verschieden helle Schalen mit feinen Graten; oben links spiegelt sich in jedem Stein das Licht,
    /// dazu kleine Gasblasen.
    /// </summary>
    private static Texel SlagBrickTexel(int px, int py)
    {
        const int seed = 9711;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1, x = px + 0.5, y = py + 0.5;
        int down = py / TileSize, ly = py % TileSize, row = ly >= SlagCourses[2].Y ? 2 : ly >= SlagCourses[1].Y ? 1 : 0;
        var (top, h, shift, first) = SlagCourses[row];
        int span = Wrap(px - shift, SpanX), block = span / TileSize + down * 3, along = span % TileSize, col = along < first ? 0 : 1; // im großen Bild hat jeder Block eigene Steine
        int ix = col == 0 ? along : along - first, w = (col == 0 ? first : TileSize - first) - 1, iy = ly - top;
        h--;
        if (iy >= h || ix >= w) return Tone((110, 103, 93), n * 9 + Fbm(seed + 1, x, y, 4) * 10);
        if ((ix == 0 || ix == w - 1) && (iy == 0 || iy == h - 1)) return Tone((92, 88, 82), n * 7); // abgestoßene Ecken

        int stone = row * 2 + col + block * 6;
        var c = SlagStones[(stone + block) % 6];
        double light = Fbm(seed + 2, x, y, 16) * 7 + Grain(seed, px, py) * 0.55;
        light += iy == 0 ? 18 : ix == 0 ? 10 : iy == h - 1 ? -20 : ix == w - 1 ? -13 : iy == 1 ? 6 : iy == h - 2 ? -7 : 0;

        // muschelige Schalen: jede für sich kaum heller oder dunkler, oben links im Licht. Mehr Unterschied gäbe Keile, die sich in jedem
        // Block einer Mauer an derselben Stelle wiederholen
        var shell = Cells(seed + 40 + stone * 3, x, y, 8);
        double tilt = System.Math.Clamp((shell.Cx - x + shell.Cy - y) / 6, -1, 1);
        light += (Hashing.Unit(seed, shell.Id, stone, 2) - 0.5) * 8 + tilt * 4;
        bool edge = iy == 0 || iy == h - 1 || ix == 0 || ix == w - 1;
        double ridge = shell.D2 - shell.D1, cool = 0;
        if (!edge && ridge < 1.2)
        {
            // Grat: die Seite zum Licht schimmert kühl, die andere liegt im Schatten
            if (tilt > 0.1) cool = (1.2 - ridge) * 9;
            else light -= 3;
        }

        // Glanz: ein kurzer, heller Strich unter der Oberkante, darunter ein matter Rest
        int from = 2 + (int)(Hashing.Unit(seed, stone, 0, 6) * 3), length = 3 + (int)(Hashing.Unit(seed, stone, 0, 7) * 4);
        if (iy == 2 && ix >= from && ix < from + length) cool = 20;
        else if (iy == 3 && ix >= from && ix < from + length - 2) cool = 9;

        // Gasblasen: eine flache, etwas dunklere Mulde, darunter ein Hauch Licht
        var bubble = Cells(seed + 5, x, y, 8);
        if (!edge && Hashing.Unit(seed, bubble.Id, 0, 4) < 0.4)
        {
            double bx = x - bubble.Cx, by = y - bubble.Cy;
            if (bx * bx + by * by < 0.6) light -= 9;
            else if (bx * bx + (by - 1) * (by - 1) < 0.7) light += 5;
        }
        return Rgb(c.R + light + cool * 0.8, c.G + light + cool, c.B + light + cool * 1.05);
    }

    // Symbol des Schlackensteins: drei Quader im Stapel, von vorn oben gesehen (Bildpunkte)
    private const int SlagPileHigh = 10, SlagPileDeep = 6;

    /// <summary>Linke obere Ecke der Vorderseite, Breite und Farbe jedes Quaders; was vorn liegt, zuerst.</summary>
    private static readonly (int X, int Y, int W, int Stone)[] SlagPile = [(6, 11, 13, 1), (13, 21, 12, 4), (0, 21, 12, 3)];

    /// <summary>
    /// Drei gegossene Quader, zwei unten und einer darauf. Die Wand von vorn sähe im Fach aus wie jede andere dunkle Mauer, und als schräger
    /// Würfel wären ihre Steine nur Rauschen. Dunkel, muschelig gebrochen und mit abgestoßenen Ecken, sonst sähen sie aus wie Eisenbarren.
    /// </summary>
    private static Texel SlagIconTexel(int px, int py)
    {
        const int seed = 9721, H = SlagPileHigh, D = SlagPileDeep;
        foreach (var (left, top, w, stone) in SlagPile)
        {
            int x = px - left, y = py - top, back = -y, side = x - w + 1, along = x - back, down = y + side;
            var shell = Cells(seed + stone * 5, px + 0.5, py + 0.5, 5);
            double tone = Hashing.Unit(seed, shell.Id, stone, 1), light = (tone - 0.5) * 18 + (Hashing.Unit(seed, px, py, stone) - 0.5) * 5, cool = 0;
            bool ridge = shell.D2 - shell.D1 < 0.9;
            if (x >= 0 && x < w && y >= 0 && y < H)
            {
                // vorn: Kanten wie an der Wand, die Ecken abgestoßen, oben links ein kurzer Glanz
                bool corner = (x == 0 || x == w - 1) && (y == 0 || y == H - 1), edge = x == 0 || y == 0 || x == w - 1 || y == H - 1;
                light += corner ? -30 : y == 0 ? 56 : x == 0 ? 30 : y == H - 1 ? -36 : x == w - 1 ? -24 : -3;
                if (y == 2 && x >= 2 && x < 6) cool = 58;
                else if (y == 3 && x is 2 or 3) cool = 26;
                else if (!edge && ridge) cool = tone > 0.5 ? 16 : -10;
            }
            else if (back >= 1 && back <= D && along >= 0 && along < w) // oben, im Licht
            {
                light += 30 + (back == D ? 14 : along == 0 ? 8 : 0);
                if (ridge && back < D) cool = 18;
            }
            else if (side >= 1 && side <= D && down >= 0 && down < H) light += -26 + (down == H - 1 ? -10 : 0); // rechts, im Schatten
            else continue;
            var c = SlagStones[stone];
            return Rgb(c.R + light + cool * 0.7, c.G + light + cool, c.B + 4 + light + cool * 1.1);
        }
        return Clear;
    }
}
