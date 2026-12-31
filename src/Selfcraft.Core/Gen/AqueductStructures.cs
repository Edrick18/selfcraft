using Selfcraft.Core.World;
using K = Selfcraft.Core.Gen.BronzeIronCanvas;

namespace Selfcraft.Core.Gen;

/// <summary>Ein Stück einer Bogenreihe, von der Mitte eines Pfeilers bis zur Mitte der Bögen links und rechts.</summary>
/// <param name="Deck">Höhe der Fahrbahn oder der Rinne über dem Boden am Pfeiler.</param>
/// <param name="Left">Bogen nach Westen (im Plan): 0 fehlt, 5 ganz, −1 gemauertes Widerlager; dazwischen ragt nur ein Stumpf so vieler Blöcke in die Luft.</param>
/// <param name="Height">Anteil des Pfeilers, der noch steht; nur bei 1 trägt er etwas.</param>
internal sealed record ArchSpan(Stonework Stone, int Deck, int Left, int Right, double Height, bool Channel, int Width);

/// <summary>
/// Aquädukt (Vorbild Vintage Story: aqueduct): eine Bogenreihe über mehrere hundert Blöcke quer durchs Land. Die Rinne liegt überall gleich hoch, darum sind die
/// Pfeiler im Tal hoch und auf dem Hügel kurz. Streckenweise ist sie eingebrochen: Dort stehen Stümpfe, und darunter liegen die Steine. Am einen Ende steht
/// das Wasserhaus, in dem man hinaufsteigen und auf der Rinne entlanglaufen kann, am anderen ein leeres Becken.
/// </summary>
internal static class AqueductStructures
{
    public const string Key = "aqueduct", Name = "Aquädukt";

    public static readonly StructureDef Def = new(Key, Name, Items.Epoch.Iron, Arches.Radius, _ => { })
    {
        About = "Bogenreihe, die einmal Wasser quer durchs Land trug, streckenweise eingestürzt. Im Wasserhaus am Ende führt eine Leiter auf die Rinne und zu einer guten Truhe.",
    };

    /// <summary>Wie viele Bögen, und wie hoch die Rinne höchstens über dem tiefsten Boden liegt.</summary>
    private const int LeastSpans = 24, MostSpans = 35, Tallest = 38;

    public static IReadOnlyList<StructurePlan>? Place(SiteSearch s)
    {
        for (int attempt = 0; attempt < 14; attempt++)
        {
            int salt = 1000 + attempt * 20, spans = s.Pick(salt, LeastSpans, MostSpans), length = (spans + 1) * Arches.Pitch;
            bool alongX = s.Roll(salt + 1) < 0.5;
            const int m = StructureSites.Margin + Arches.Radius + 2;
            int start = s.Pick(salt + 2, m, StructureSites.CellSize - m - length), across = s.Pick(salt + 3, m, StructureSites.CellSize - m);
            (int X, int Z) At(int i) => alongX ? (s.X0 + start + i * Arches.Pitch, s.Z0 + across) : (s.X0 + across, s.Z0 + start + i * Arches.Pitch);
            if (Heights(s, At, spans) is not { } h) continue;
            var (x0, z0) = At(0);
            var (x1, z1) = At(spans + 1);
            if (!s.Free(x0 - 8, z0 - 8, x1 + 8, z1 + 8)) continue;
            var sorted = h.Order().ToArray();
            int deck = sorted[sorted.Length * 9 / 10] + 9;
            if (deck - sorted[^1] < 5 || deck - sorted[0] > Tallest || deck - sorted[sorted.Length / 2] < 9 || deck > WorldConstants.WorldHeight - 12) continue;
            return Build(s, At, h, spans, deck, alongX ? 0 : 1);
        }
        return null;
    }

    /// <summary>Boden an jedem Pfeiler (unter Wasser der Grund); null, wo zu viel Wasser im Weg ist oder die Enden nicht trocken liegen.</summary>
    private static int[]? Heights(SiteSearch s, Func<int, (int X, int Z)> at, int spans)
    {
        var h = new int[spans + 2];
        int wet = 0;
        for (int i = 0; i <= spans + 1; i++)
        {
            var (x, z) = at(i);
            var g = s.Gen.GroundWithoutLakes(x, z);
            if (g.Flooded && (i <= 1 || i >= spans || g.Water - g.Height > 8 || ++wet > spans / 6)) return null;
            h[i] = g.Height;
        }
        for (int i = 0; i <= spans + 1; i++)
        {
            var (x, z) = at(i);
            var g = s.Gen.GroundAt(x, z); // samt Seen, die eben noch fehlten
            if (g.Flooded && (i <= 1 || i >= spans || g.Water - g.Height > 8)) return null;
            h[i] = g.Height;
        }
        return h;
    }

    private static List<StructurePlan> Build(SiteSearch s, Func<int, (int X, int Z)> at, int[] h, int spans, int deck, int rotation)
    {
        // Welche Bögen noch stehen: lange heile Strecken, dazwischen Lücken von zwei bis fünf Bögen; die ersten drei hinter dem Wasserhaus sind immer heil
        var whole = new bool[spans + 1]; // Bogen zwischen Pfeiler i und i + 1
        for (int i = 0; i < spans; i++)
        {
            double a = s.Roll(1500 + i / 4), b = s.Roll(1501 + i / 4), t = i % 4 / 4.0, wave = a + (b - a) * t;
            whole[i] = i < 3 || wave * 0.8 + s.Roll(1550 + i) * 0.2 > 0.36;
        }
        whole[spans] = false; // der letzte vor dem Becken fehlt
        var (mx, mz) = at(spans / 2);
        var stone = Stonework.Here(s.Gen, mx, mz);
        var parts = new List<StructurePlan>();
        for (int i = 0; i <= spans; i++)
        {
            var (x, z) = at(i);
            bool left = i > 0 && whole[i - 1], right = whole[i];
            bool stands = left || right || s.Roll(1600 + i) < 0.4;
            int top = deck - h[i];
            var span = new ArchSpan(stone, top, left ? 5 : i == 0 || !stands ? 0 : s.Pick(1650 + i, 0, 3), right ? 5 : stands ? s.Pick(1700 + i, 0, 3) : 0,
                stands ? 1 : 0.15 + 0.6 * s.Roll(1750 + i), true, 2);
            bool tower = i == 0;
            parts.Add(s.Part(Def with
            {
                Epoch = s.Epoch, Up = top + (tower ? 9 : 4), Down = 8, Calm = true, Bare = !tower,
                Build = tower ? c => WaterHouse(c, span) : c => Arches.Draw(c, span),
            }, x, z, h[i], rotation, 1800 + i));
        }
        var (bx, bz) = at(spans + 1);
        parts.Add(s.Part(Def with { Epoch = s.Epoch, Up = 6, Down = 5, Calm = true, Bare = true, Build = c => Basin(c, stone) }, bx, bz, h[spans + 1], rotation, 1799));
        return parts;
    }

    /// <summary>
    /// Das Wasserhaus: ein Turm um den ersten Pfeiler, innen ein Schacht mit Leiter bis in die Kammer, in der die Rinne beginnt. Der Eingang liegt außen, der
    /// Rinne abgewandt.
    /// </summary>
    private static void WaterHouse(StructureContext c, ArchSpan span)
    {
        int deck = span.Deck;
        var v = new K(c, deck + 9, 8);
        var stone = span.Stone;
        v.Terrace(K.Rect(-4, -4, 4, 4), 2, clear: deck + 12);
        // Sockel und Mauern: unten zwei Blöcke breiter, alle fünf Lagen ein schmales Fenster
        for (int z = -4; z <= 4; z++)
        for (int x = -4; x <= 4; x++)
        {
            int ring = System.Math.Max(System.Math.Abs(x), System.Math.Abs(z));
            v.Found(x, z, stone.Cobble, 8);
            if (ring == 4) { if (!(x == -4 && System.Math.Abs(z) <= 1)) v.Set(x, 1, z, v.Roll(x, 1, z, 5) < 0.75 ? stone.Cobble : stone.Aged); continue; }
            v.Set(x, 0, z, stone.Floor);
            if (ring != 3) continue;
            for (int y = 1; y <= deck + 4; y++)
            {
                bool corner = System.Math.Abs(x) == 3 && System.Math.Abs(z) == 3;
                bool window = !corner && y % 6 == 4 && y < deck - 2 && (x == 0 || z == 0);
                if (window) v.Clear(x, y, z, x, y, z);
                else v.Set(x, y, z, stone.At(v, x, y, z));
            }
        }
        v.Clear(-2, 1, -2, 2, deck + 5, 2);
        // Eingang im Westen, die Rinne geht nach Osten hinaus
        v.Clear(-4, 1, 0, -3, 2, 0);
        v.Set(-3, 3, 0, stone.Aged);
        v.Reserve(-6, -1, -3, 1);
        // Böden mit Schacht: Leiter an der Nordwand
        for (int y = 6; y < deck - 3; y += 6)
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
                if (!(x == 0 && z == -2) && v.Wear(x, z, 71 + y) < 0.72) v.Set(x, y, z, BlockIds.Planks);
        for (int z = -2; z <= 2; z++)
        for (int x = -2; x <= 2; x++)
            if (!(x == 0 && z == -2)) v.Set(x, deck, z, stone.Floor);
        for (int y = 4; y <= deck; y += 6) v.Set(0, y, -3, stone.Aged); // hinter der Leiter kein Fenster
        v.Ladder(0, 1, deck, -2, 0, LadderKind.Stick);
        // Kammer: Durchgang zur Rinne, Fenster, halbes Zeltdach
        v.Clear(3, deck + 1, -1, 3, deck + 2, 1);
        foreach (int z in new[] { -3, 3 }) v.Clear(0, deck + 2, z, 0, deck + 3, z);
        v.Clear(-3, deck + 2, 0, -3, deck + 3, 0);
        for (int k = 0; k <= 4; k++)
        for (int z = -4 + k; z <= 4 - k; z++)
        for (int x = -4 + k; x <= 4 - k; x++)
        {
            int ax = System.Math.Abs(x), az = System.Math.Abs(z);
            if (System.Math.Max(ax, az) != 4 - k || v.Wear(x, z, 91) > 0.62 && k > 0) continue;
            int facing = ax >= az ? x > 0 ? 3 : 1 : z > 0 ? 0 : 2;
            v.Set(x, deck + 4 + k, z, k == 4 ? stone.Aged : stone.Stair(c, facing));
        }
        v.Chest(-2, deck + 1, 2, rich: true);
        v.Set(2, deck + 1, 2, BlockIds.Vessel);
        v.Set(2, deck + 1, -2, BlockIds.Vessel);
        v.Chest(2, 1, 2);
        v.HolderOnWall(-2, 3, -2, lit: false);
        v.HolderOnWall(-2, deck + 3, -2, lit: false);
        Arches.Half(c, v, span, 1, from: 4);
        SiteKit.Ivy(v, 5, 2, deck + 4, 81);
        v.Marker(0, 1, 0, MarkerKind.Center);
        v.Flush();
    }

    /// <summary>Das Becken am anderen Ende: gemauert, halb verlandet, mit Regenwasser am Grund.</summary>
    private static void Basin(StructureContext c, Stonework stone)
    {
        var v = new K(c, 6, 5);
        v.Terrace(K.Rect(-5, -4, 5, 4), 1);
        for (int z = -4; z <= 4; z++)
        for (int x = -5; x <= 5; x++)
        {
            bool edge = System.Math.Abs(x) == 5 || System.Math.Abs(z) == 4;
            v.Found(x, z, stone.Cobble, 5);
            if (edge)
            {
                v.Set(x, 0, z, stone.At(v, x, 0, z));
                int up = v.Wear(x, z, 7) < 0.62 ? 1 : 0;
                if (up == 1) v.Set(x, 1, z, v.Roll(x, 2, z, 3) < 0.4 ? stone.Slab() : stone.At(v, x, 1, z));
                continue;
            }
            v.Set(x, -2, z, stone.Cobble);
            bool silt = x + 0.6 * z + 3 * v.Roll(x, 4, z, 9) > 2.2;
            v.Set(x, -1, z, silt ? MoreEarth.MuddyGravel : BlockIds.Water);
            v.Set(x, 0, z, BlockIds.Air);
        }
        SiteKit.Heap(v, 3, 1, 2.4, 2.6, 1.6, (x, y, z) => stone.At(v, x, y, z), 17);
        v.GrowArea(-6, -5, 6, 5, 0.2, 23);
        v.Marker(0, 1, 0, MarkerKind.Center);
        v.Flush();
    }
}

/// <summary>Bogenreihen aus Quadern: Aquädukt und Steinbrücke bestehen aus lauter gleichen Stücken, jedes ein eigener Plan mit eigenem Boden.</summary>
internal static class Arches
{
    /// <summary>Abstand der Pfeiler und halbe Breite eines Stücks: 13 Blöcke, lückenlos aneinander.</summary>
    public const int Pitch = 13, Radius = 6;

    /// <summary>So viel hängt der Bogen neben dem Pfeiler unter dem Scheitel, je Block Abstand (Halbkreis mit Halbmesser 5).</summary>
    private static double Drop(int x)
    {
        double s = 6.5 - x;
        return 5 - System.Math.Sqrt(25 - s * s);
    }

    public static void Draw(StructureContext c, ArchSpan span)
    {
        var v = new K(c, span.Deck + 4, 8);
        var stone = span.Stone;
        int w = span.Width, full = span.Height >= 1 ? span.Deck : System.Math.Max(1, (int)(span.Deck * span.Height));
        // Pfeiler mit breiterem Fuß; steht er im Hang, beginnt jede Säule an ihrem Boden
        for (int z = -w - 1; z <= w + 1; z++)
        for (int x = -2; x <= 2; x++)
        {
            bool foot = System.Math.Abs(x) == 2 || System.Math.Abs(z) == w + 1;
            int ground = v.Natural(x, z), low = System.Math.Max(-8, ground - 1);
            int top = foot ? System.Math.Min(full, System.Math.Max(ground, 0) + (span.Deck > 9 ? 2 : 1)) : full;
            if (!foot && span.Height < 1) top -= (int)(v.Roll(x, 21, z, 3) * 3.4); // ausgebrochene Krone
            for (int y = low; y <= top; y++) v.Set(x, y, z, foot && y == top && top > 1 && v.Roll(x, y, z, 6) < 0.3 ? stone.Slab() : stone.At(v, x, y, z));
        }
        if (span.Height < 1)
        {
            SiteKit.Heap(v, 3, 0, 3.4, 4.2, 2.6, (x, y, z) => stone.At(v, x, y, z), 31);
            SiteKit.Heap(v, -4, 1, 2.6, 3.4, 1.9, (x, y, z) => stone.At(v, x, y, z), 32);
        }
        else
        {
            // Kämpfer: eine vorstehende Lage, wo der Bogen aufsetzt
            for (int x = -1; x <= 1; x++)
                foreach (int side in new[] { -1, 1 })
                {
                    int z = side * (w + 1);
                    v.SetIfEmpty(x, span.Deck - 5, z, stone.Stair(c, side > 0 ? 0 : 2, upsideDown: true));
                }
            for (int x = -1; x <= 1; x++) Deck(c, v, span, x);
            Half(c, v, span, -1, 2);
            Half(c, v, span, 1, 2);
        }
        SiteKit.Ivy(v, Radius, 1, span.Deck + 1, 41);
        v.Marker(0, 1, w + 2 <= Radius ? w + 2 : Radius, MarkerKind.Center);
        v.Flush();
    }

    /// <summary>Ein halber Bogen ab dem Pfeiler nach Westen (−1) oder Osten (1), mit allem darüber; ein abgebrochener wird nach außen dünner, darunter liegt er.</summary>
    public static void Half(StructureContext c, K v, ArchSpan span, int side, int from)
    {
        int reach = side < 0 ? span.Left : span.Right, w = span.Width, h = span.Deck;
        var stone = span.Stone;
        if (reach < 0) // im Ufer: gemauert bis hinunter
        {
            for (int x = side * from; System.Math.Abs(x) <= Radius; x += side)
            {
                for (int z = -w; z <= w; z++)
                    for (int y = System.Math.Max(-8, v.Natural(x, z) - 1); y < h; y++) v.Set(x, y, z, stone.At(v, x, y, z));
                Deck(c, v, span, x);
            }
            return;
        }
        for (int step = from; step <= Radius; step++)
        {
            int x = side * step;
            for (int z = -w; z <= w; z++)
            {
                double broken = reach >= 5 ? 0 : step - 1 - reach + v.Roll(x, 25, z, 7) * 1.6;
                if (broken > 1) continue;
                double drop = Drop(System.Math.Max(2, step));
                int whole = (int)drop;
                for (int y = h - 1 - whole; y <= h - 1; y++) v.Set(x, y, z, stone.At(v, x, y, z));
                double rest = drop - whole;
                if (rest > 0.8) v.Set(x, h - 2 - whole, z, stone.At(v, x, h - 2 - whole, z));
                else if (rest > 0.35) v.Set(x, h - 2 - whole, z, stone.Stair(c, side > 0 ? 3 : 1, upsideDown: true));
            }
            if (reach >= 5 || step - 1 - reach < 0) Deck(c, v, span, x);
            // hohe Bogenreihen haben auf halber Höhe einen zweiten, schmalen Bogen als Strebe
            if (reach >= 5 && h > 19)
                for (int z = -1; z <= 1; z++)
                {
                    int whole = (int)System.Math.Round(Drop(System.Math.Max(2, step)));
                    for (int y = h - 12 - whole; y <= h - 11; y++) v.Set(x, y, z, stone.At(v, x, y, z));
                }
        }
        if (reach < 5)
            SiteKit.Heap(v, side * 5, 0, 2.6, 4, reach == 0 ? 1.4 : 2.2, (x, y, z) => stone.At(v, x, y, z), side < 0 ? 33 : 34);
    }

    /// <summary>Was auf den Bögen liegt: beim Aquädukt die Rinne mit ihren Wangen, bei der Brücke Pflaster und Brüstung.</summary>
    private static void Deck(StructureContext c, K v, ArchSpan span, int x)
    {
        int w = span.Width, h = span.Deck;
        var stone = span.Stone;
        for (int z = -w; z <= w; z++)
        {
            bool side = System.Math.Abs(z) == w;
            if (!side)
            {
                double hole = v.Wear(x, z, 51, 3);
                if (hole > 0.93 && System.Math.Abs(x) > 1) { v.Clear(x, h, z, x, h, z); continue; } // hier fehlt eine Platte, der Bogen darunter trägt noch
                v.Set(x, h, z, span.Channel ? stone.Floor : v.Roll(x, 26, z, 8) < 0.6 ? Paths.Stone : stone.Cobble);
                if (v.Roll(x, 27, z, 9) < 0.08) v.SetIfEmpty(x, h + 1, z, BlockIds.LooseStones);
                continue;
            }
            v.Set(x, h, z, stone.At(v, x, h, z));
            double gone = v.Wear(x, z, 52, 3);
            if (gone < 0.72) v.Set(x, h + 1, z, stone.At(v, x, h + 1, z));
            else if (gone < 0.86) v.Set(x, h + 1, z, stone.Slab());
            if (!span.Channel && x == 0 && gone < 0.72) v.Set(x, h + 2, z, stone.Slab());
        }
    }
}
