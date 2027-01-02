using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Die 32-Pixel-Kacheln des Pakets, alle selbst entworfen und aus Zufall mit festem Keim gemalt.</summary>
public static class OreTiles
{
    public const int Chunk0 = 0, Chunks = 16, Ingot0 = 16, IngotEdge0 = 24, Raw0 = 32, Fired0 = 35, Wall0 = 38, Rock0 = 41, Rocks = 9, Ore0 = 50, Ores = 16,
        PickIcon0 = Ore0 + Ores, PickIcons = 9, // Bild je Prospektierhacke, aus ihrem Körper gezeichnet
        Graded0 = PickIcon0 + PickIcons, GradedCount = 15, // die fünf Erze von hier in den drei anderen Güten
        Anvil0 = Graded0 + GradedCount, AnvilTiles = 12, // Bahn, Körper und Bild je Amboss des Pakets (Anvils.Kinds)
        Kiln0 = Anvil0 + AnvilTiles, // Ziegel, Mauern und Ofentür zum Bienenkorbofen (KilnTiles)
        Count = Kiln0 + KilnTiles.Count;

    /// <summary>
    /// Wie der Flächenbau das Gestein des Pakets wenden darf (<see cref="Meshing.TextureAtlas.Orientation"/>): gedreht, damit nicht in jedem Block dieselben Körner an
    /// derselben Stelle sitzen; Phyllit liegt in Lagen und wird nur gespiegelt. Der Marmor hat ein großes Bild (<see cref="Meshing.WallPanels"/>).
    /// </summary>
    public static IEnumerable<(int Tile, int Turn)> Turns() => Enumerable.Range(0, Kiln0)
        .Where(k => k is >= Rock0 and < Rock0 + 6 or Rock0 + 8 or >= Ore0 and < Ore0 + Ores or >= Graded0 and < Graded0 + GradedCount)
        .Select(k => (ContentPacks.Of(ContentId.Ores).FirstTile + k, k == Rock0 + 1 ? 1 : 5));

    /// <summary>Kachel eines der Gesteine (Hornstein, Phyllit, Peridotit, Bauxit, Kimberlit, Suevit, roter und grüner Marmor, Obsidian).</summary>
    public static int RockTile(int k) => ContentPacks.Of(ContentId.Ores).FirstTile + Rock0 + k;

    private static double U(int seed, int x, int y) => Hashing.Unit(4711 + seed, x, y, 17);

    /// <summary>Weiches Rauschen in Körnern der Größe <paramref name="cell"/>, 0 bis 1, kachelbar.</summary>
    private static double Soft(int seed, int x, int y, int cell)
    {
        int n = Meshing.TextureAtlas.DrawnWide / cell, h = Meshing.TextureAtlas.DrawnHigh / cell; // im großen Bild (WallPanels) schließt es erst dort wieder an
        double gx = x / (double)cell, gy = y / (double)cell;
        int x0 = (int)gx % n, y0 = (int)gy % h, x1 = (x0 + 1) % n, y1 = (y0 + 1) % h;
        double fx = gx - (int)gx, fy = gy - (int)gy;
        double a = U(seed, x0, y0), b = U(seed, x1, y0), c = U(seed, x0, y1), d = U(seed, x1, y1);
        return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
    }

    private readonly record struct C(int R, int G, int B)
    {
        public C Add(double v) => new(Clamp(R + v), Clamp(G + v), Clamp(B + v));

        public C Mix(C o, double t) => new(Clamp(R + (o.R - R) * t), Clamp(G + (o.G - G) * t), Clamp(B + (o.B - B) * t));

        private static int Clamp(double v) => (int)System.Math.Clamp(v, 0, 255);
    }

    /// <summary>Körniger Stein in einer Grundfarbe.</summary>
    private static C Grain(C baseColor, int seed, int x, int y, double strength) =>
        baseColor.Add((Soft(seed, x, y, 4) - 0.5) * strength + (U(seed + 1, x, y) - 0.5) * strength * 0.7);

    /// <summary>
    /// Eingeschlossene Körner: Über ein Raster von <paramref name="cell"/> Pixeln bekommt ein Teil der Zellen ein Korn mit zufälliger Mitte und Größe.
    /// Gibt die Helligkeit der Stelle im Korn zurück (−1 außerhalb): oben links hell, unten rechts dunkel.
    /// </summary>
    private static double Specks(int seed, int x, int y, int cell, double share, double size)
    {
        int cx = x / cell, cy = y / cell, n = 32 / cell;
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int gx = ((cx + dx) % n + n) % n, gy = ((cy + dy) % n + n) % n;
            if (U(seed, gx, gy) > share) continue;
            double mx = (cx + dx) * cell + U(seed + 1, gx, gy) * cell, my = (cy + dy) * cell + U(seed + 2, gx, gy) * cell;
            double r = size * (0.65 + U(seed + 3, gx, gy) * 0.7);
            double ox = x - mx, oy = y - my;
            if (System.Math.Abs(ox) + System.Math.Abs(oy) * 1.1 + System.Math.Abs(ox - oy) * 0.25 <= r) return System.Math.Clamp(0.5 - (ox + oy) / (r * 2.2), 0, 1);
        }
        return -1;
    }

    private static readonly C[] ChunkColors =
    [
        new(196, 200, 208), new(164, 142, 98), new(58, 58, 66), new(196, 98, 116), new(176, 44, 40), new(38, 66, 150), new(134, 150, 66), new(150, 86, 66),
        new(214, 168, 138), new(58, 60, 66), new(128, 58, 70), new(128, 98, 158), new(208, 228, 240), new(46, 150, 92), new(160, 200, 80), new(80, 82, 94),
    ];

    private static readonly C[] IngotColors =
    [
        new(176, 176, 158), new(214, 196, 128), new(188, 178, 164), new(128, 122, 118), new(190, 196, 200), new(140, 146, 156),
        new(166, 178, 192), new(196, 178, 186), // Zink, Wismut
    ];

    /// <summary>Farbe eines Metalls ohne Werkzeug (<see cref="OreMetals.IsIngotOnly"/>).</summary>
    public static (int R, int G, int B) IngotColor(Metal m)
    {
        var c = IngotColors[System.Array.FindIndex(OreMetals.Plain, p => p.Metal == m)];
        return (c.R, c.G, c.B);
    }

    /// <summary>Die blanke Fläche dieses Metalls im Spiel (Guss in der Form).</summary>
    public static int EdgeTileOf(Metal m) => ContentPacks.Of(ContentId.Ores).FirstTile + IngotEdge0 + System.Array.FindIndex(OreMetals.Plain, p => p.Metal == m);

    private static readonly C[] TierColors = [new(222, 206, 168), new(192, 140, 74), new(150, 146, 148)]; // hell, ockerbraun, grau: auf einen Blick zu unterscheiden

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        C c = index switch
        {
            >= Graded0 => Ore((index - Graded0) / 3, x, y, GradedOres.OfSlot((index - Graded0) % 3)),
            < Ingot0 => Chunk(index, x, y),
            < IngotEdge0 => Grain(IngotColors[index - Ingot0], 30 + index, x, y, 22).Add(y % 9 == 3 ? 16 : 0),
            < Raw0 => Grain(IngotColors[index - IngotEdge0].Add(38), 60 + index, x, y, 16),
            < Fired0 => Grain(TierColors[index - Raw0].Mix(new C(132, 108, 92), 0.45), 80 + index, x, y, 30),
            < Wall0 => Brick(index - Fired0, x, y),
            < Rock0 => Wall(index - Wall0, x, y),
            < Ore0 => Rock(index - Rock0, x, y),
            _ => Ore(index - Ore0, x, y, World.OreGrade.Medium),
        };
        return ((byte)c.R, (byte)c.G, (byte)c.B, 255);
    }

    private static C Chunk(int k, int x, int y)
    {
        C body = Grain(ChunkColors[k], 100 + k, x, y, 46);
        double facet = Specks(140 + k, x, y, 8, 0.75, 5);
        if (facet >= 0) body = body.Add((facet - 0.5) * 70);
        if (k is 12 or 13 or 14) // Edelsteine: scharfe Flächen und ein Funkeln
        {
            body = ChunkColors[k].Add(((x + y) / 7 % 3 - 1) * 34 + ((x - y + 64) / 9 % 2) * 18);
            if (U(150 + k, x / 2, y / 2) > 0.965) body = new C(250, 252, 255);
        }
        if (k is 0 or 15 && U(160 + k, x, y) > 0.95) body = body.Add(55); // blankes Metall
        if (k == 5 && Specks(170, x, y, 8, 0.3, 2) >= 0) body = new C(206, 176, 90); // Lapislazuli: goldene Einsprengsel
        return body;
    }

    private static C Brick(int tier, int x, int y)
    {
        C c = Grain(TierColors[tier], 200 + tier, x, y, 26);
        if (Specks(210 + tier, x, y, 8, 0.5, 2.5) >= 0) c = c.Add(tier == 2 ? -40 : 24);
        return c;
    }

    private static C Wall(int tier, int x, int y)
    {
        int row = y / 8, off = row % 2 * 8, col = (x + off) / 16;
        if (y % 8 == 0 || (x + off) % 16 == 0) return Grain(new C(122, 112, 100), 220, x, y, 20);
        C c = Grain(TierColors[tier], 230 + tier, x, y, 24).Add((U(240 + tier, col, row) - 0.5) * 24);
        if (y % 8 == 1) c = c.Add(18);
        // je Stufe eine Prägung mehr auf den Steinen: ein, zwei, drei Punkte
        int lx = (x + off) % 16, ly = y % 8;
        if (ly is 4 or 5 && lx >= 4 && lx <= 4 + tier * 3 && (lx - 4) % 3 == 0) c = c.Add(-46);
        return c;
    }

    private static C Rock(int k, int x, int y)
    {
        switch (k)
        {
            case 0: // Hornstein: wachsig graubraun, wolkig, mit ein paar kurzen muschligen Bruchkanten
            {
                C c = Grain(new C(128, 114, 98), 300, x, y, 18).Add((Soft(301, x, y, 8) - 0.5) * 30);
                double d = System.Math.Sqrt((x - 12) * (x - 12) + (y - 30) * (y - 30)), e = System.Math.Sqrt((x - 30) * (x - 30) + (y - 14) * (y - 14));
                if ((int)d is 14 && x is > 5 and < 15) c = c.Add(13);
                if ((int)e == 10 && y is > 8 and < 17) c = c.Add(-13);
                return U(302, x, y) > 0.97 ? c.Add(26) : c;
            }
            case 1: // Phyllit: grünlich grau, seidige Lagen
            {
                int wave = (int)(System.Math.Sin((x + Soft(310, x, y, 8) * 10) * System.Math.PI / 8) * 2);
                C c = Grain(new C(112, 122, 112), 311, x, y, 16).Add((U(312, (x + 3) / 9, (y + wave) / 2) - 0.5) * 34);
                return U(313, x, y) > 0.96 ? c.Add(46) : c;
            }
            case 2: // Peridotit: dunkelgrün mit olivfarbenen Körnern
            {
                C c = Grain(new C(62, 74, 58), 320, x, y, 30);
                double s = Specks(321, x, y, 4, 0.4, 2);
                return s >= 0 ? new C(116, 132, 58).Add((s - 0.5) * 50) : c;
            }
            case 3: // Bauxit: rotbraun mit hellen, runden Knötchen
            {
                C c = Grain(new C(152, 88, 62), 330, x, y, 34);
                double s = Specks(331, x, y, 8, 0.65, 3.4);
                return s >= 0 ? new C(188, 138, 104).Add((s - 0.5) * 40) : c;
            }
            case 4: // Kimberlit: blaugraugrün mit eckigen Trümmern
            {
                C c = Grain(new C(74, 84, 90), 340, x, y, 30);
                double s = Specks(341, x, y, 8, 0.55, 3.6);
                if (s >= 0) return Grain(new C(108, 112, 102), 342, x, y, 24).Add((s - 0.5) * 30);
                return Specks(343, x, y, 4, 0.12, 1.2) >= 0 ? new C(120, 70, 66) : c;
            }
            case 5: // Suevit: grauer Trümmerstein mit dunklen Glasfetzen
            {
                C c = Grain(new C(128, 122, 116), 350, x, y, 34);
                double s = Specks(351, x, y, 8, 0.6, 3.2);
                if (s >= 0) return new C(46, 44, 48).Add(s * 30);
                return Specks(352, x, y, 8, 0.4, 2.6) >= 0 ? c.Add(34) : c;
            }
            case 6: // roter Marmor
            case 7: // grüner Marmor
            {
                C body = k == 6 ? new C(152, 82, 76) : new C(66, 110, 88);
                C c = Grain(body, 360 + k, x, y, 18).Add((Soft(362 + k, x, y, 16) - 0.5) * 34);
                double vein = System.Math.Abs((x + y * 0.5 + Soft(364 + k, x, y, 8) * 14) % 16 - 8);
                if (vein < 0.9) c = c.Mix(new C(232, 222, 208), 0.75);
                else if (vein < 1.8) c = c.Mix(new C(232, 222, 208), 0.3);
                return c;
            }
            default: // Obsidian: fast schwarzes Glas mit Glanzbögen
            {
                C c = Grain(new C(30, 28, 38), 370, x, y, 10).Add((Soft(372, x, y, 16) - 0.5) * 14);
                double d = System.Math.Sqrt((x - 24) * (x - 24) + (y - 26) * (y - 26)), e = System.Math.Sqrt((x - 4) * (x - 4) + (y - 10) * (y - 10));
                if ((int)d is 13 or 14 && x < 22 && y < 24) c = c.Mix(new C(118, 112, 146), 0.6);
                if ((int)e == 9 && x > 4 && y > 8) c = c.Mix(new C(118, 112, 146), 0.45);
                return U(371, x, y) > 0.985 ? new C(190, 186, 214) : c;
            }
        }
    }

    private static C Ore(int k, int x, int y, World.OreGrade grade)
    {
        // wie viel Erz im Stein sitzt: Anteil und Größe der Körner je Güte, arm bis ergiebig (mittel ist das Bild von früher)
        int g = (int)grade;
        double more = g switch { 0 => 0.55, 1 => 1, 2 => 1.2, _ => 1.38 };
        // Muttergestein je Erz
        C host = k switch
        {
            0 => new(150, 146, 142), 1 => new(140, 138, 132), 2 => new(120, 118, 114), 3 => new(112, 110, 108), 4 => new(156, 144, 128),
            5 => new(116, 110, 104), 6 => new(190, 186, 172), 7 => new(66, 78, 60), 8 => new(170, 156, 134), 9 => new(108, 112, 112),
            10 => new(178, 174, 166), 11 => new(160, 152, 136), 12 => new(74, 84, 90), 13 => new(122, 122, 116), 14 => new(62, 74, 58), _ => new(58, 50, 48),
        };
        C c = Grain(host, 400 + k, x, y, 26);
        switch (k)
        {
            case 0: // Silber im Quarz: weiße Quarzader mit hellen Silberkörnern
            {
                double vein = System.Math.Abs((x * 0.6 + y + Soft(420, x, y, 8) * 12) % 24 - 12);
                if (vein < 5) c = Grain(new C(222, 218, 212), 421, x, y, 22);
                double s = Specks(422, x, y, 8, 0.6 * more, 2.6);
                if (s >= 0 && vein < 7) c = new C(176, 186, 202).Add((s - 0.4) * 110);
                return c;
            }
            case 1: // silberhaltiger Bleiglanz: graue Würfel mit hellen Adern
            {
                int bx = x / 5, by = y / 5;
                if (U(430, bx, by) > 1 - 0.4 * more && x % 5 > 0 && y % 5 > 0) c = new C(84, 88, 102).Add((x % 5 + y % 5 < 4 ? 60 : 0) + (U(431, bx, by) - 0.5) * 30);
                double s = Specks(432, x, y, 8, 0.4 * more, 2);
                return s >= 0 ? new C(214, 220, 232).Add((s - 0.5) * 60) : c;
            }
            case 8: // Sylvin: orange-weiße Kristalle
                return Blobs(c, 450, x, y, new C(232, 158, 108), new C(240, 224, 208));
            case 9: // Graphit: fettig glänzende Schuppen
            {
                if (U(460, (x + y) / 5, (x - y + 64) / 2) > 0.66) c = new C(56, 58, 66).Add(U(461, x / 2, y) * 26);
                return U(462, x, y) > 0.96 && c.R < 90 ? c.Add(90) : c;
            }
            case 15: // Meteoreisen: dunkle Schmelzkruste mit blankem Eisen und Rost
            {
                if (Specks(470, x, y, 8, 0.55, 3) is var m and >= 0) c = new C(118, 122, 136).Add((m - 0.4) * 90);
                if (Specks(471, x, y, 8, 0.45, 2.6) >= 0) c = c.Mix(new C(140, 76, 42), 0.6);
                return U(472, x, y) > 0.975 ? new C(206, 212, 224) : c;
            }
        }
        var (main, light) = k switch
        {
            2 => (new C(158, 130, 80), new C(204, 184, 122)), 3 => (new C(40, 40, 48), new C(104, 106, 122)), 4 => (new C(190, 92, 112), new C(232, 164, 172)),
            5 => (new C(164, 36, 34), new C(226, 84, 60)), 6 => (new C(34, 58, 140), new C(78, 112, 196)), 7 => (new C(128, 148, 58), new C(186, 200, 108)),
            10 => (new C(124, 52, 66), new C(182, 96, 110)), 11 => (new C(118, 86, 152), new C(96, 168, 160)), 12 => (new C(188, 214, 232), new C(250, 252, 255)),
            13 => (new C(28, 128, 76), new C(96, 208, 138)), _ => (new C(140, 184, 62), new C(208, 232, 124)),
        };
        c = Blobs(c, 440 + k, x, y, main, light, System.Math.Min(0.97, 0.7 * more), 3.4 * (0.6 + 0.4 * more));
        if (k == 6 && Specks(445, x, y, 8, 0.35, 1.6) >= 0) c = new C(206, 176, 90);
        if (k is 12 or 13 or 14 && U(446 + k, x, y) > 0.975) c = new C(250, 252, 255);
        return c;
    }

    private static C Blobs(C c, int seed, int x, int y, C main, C light, double share = 0.7, double size = 3.4)
    {
        double s = Specks(seed, x, y, 8, share, size);
        if (s >= 0) return main.Mix(light, s * s).Add((U(seed + 7, x, y) - 0.5) * 26);
        double small = Specks(seed + 11, x, y, 4, 0.14, 1.3);
        return small >= 0 ? main.Mix(light, small) : c;
    }
}
