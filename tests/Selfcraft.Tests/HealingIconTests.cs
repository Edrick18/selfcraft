using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Symbole und Modelle der Heilmittel als Reihe: jede benutzte Kachel ist gemalt (kein Platzhalter), Gefäße und Flüssigkeiten haben die Form
/// ihrer Geschwister aus den Getränken, die Umrisse sind weich, Leinen sieht nach Leinen aus und Tee nach Tee, nicht nach Wasser.
/// </summary>
public static class HealingIconTests
{
    private static byte[] Fine(int tile) => TextureAtlas.BuildTileRgba(tile);
    private static byte[] Grid(int tile) => TextureAtlas.BuildGridRgba(tile);

    private static int Opaque(byte[] rgba) => Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] >= 128);

    /// <summary>Der Platzhalter einer nicht gemalten Kachel: ein Quadrat von 6 bis 25 in nur zwei Farben.</summary>
    private static bool IsPlaceholder(byte[] rgba)
    {
        int n = TextureAtlas.TileSize, count = 0, x0 = n, x1 = -1, y0 = n, y1 = -1;
        var colors = new HashSet<int>();
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            int i = (y * n + x) * 4;
            if (rgba[i + 3] == 0) continue;
            count++;
            x0 = System.Math.Min(x0, x); x1 = System.Math.Max(x1, x); y0 = System.Math.Min(y0, y); y1 = System.Math.Max(y1, y);
            colors.Add(rgba[i] << 16 | rgba[i + 1] << 8 | rgba[i + 2]);
        }
        return count == 20 * 20 && x0 == 6 && x1 == 25 && y0 == 6 && y1 == 25 && colors.Count <= 2;
    }

    /// <summary>Alle Heilmittel-Kacheln, die ein Gegenstand oder ein Modell benutzt.</summary>
    private static SortedSet<int> UsedTiles()
    {
        int first = BlockRegistry.TileHeal0, end = first + BlockRegistry.HealTiles;
        var used = new SortedSet<int>(ItemRegistry.All.Select(d => d.Tile).Where(t => t >= first && t < end))
        {
            HealingHerbs.TeaTopTile,
        };
        foreach (var brew in HealingTinctures.All) used.Add(brew.TopTile);
        return used;
    }

    private static bool SameShape(byte[] a, byte[] b, Func<int, bool>? skipRow = null, int width = 16)
    {
        for (int i = 0; i < a.Length / 4; i++)
        {
            if (skipRow?.Invoke(i / width) == true) continue;
            if ((a[i * 4 + 3] >= 128) != (b[i * 4 + 3] >= 128)) return false;
        }
        return true;
    }

    private static double Luma(double r, double g, double b) => 0.3 * r + 0.59 * g + 0.11 * b;

    /// <summary>Wie dunkel der Rand des Bildes im Vergleich zu seinem Inneren ist (Umrisslicht durch Innenlicht).</summary>
    private static double OutlineRatio(byte[] rgba)
    {
        int n = TextureAtlas.TileSize;
        bool Solid(int x, int y) => x >= 0 && y >= 0 && x < n && y < n && rgba[(y * n + x) * 4 + 3] >= 128;
        double edge = 0, inner = 0;
        int ne = 0, ni = 0;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            if (!Solid(x, y)) continue;
            int i = (y * n + x) * 4;
            double l = Luma(rgba[i], rgba[i + 1], rgba[i + 2]);
            if (!Solid(x - 1, y) || !Solid(x + 1, y) || !Solid(x, y - 1) || !Solid(x, y + 1)) { edge += l; ne++; }
            else { inner += l; ni++; }
        }
        return edge / ne / (inner / ni);
    }

    private static (double R, double G, double B) Average(byte[] rgba)
    {
        double r = 0, g = 0, b = 0;
        int n = 0;
        for (int i = 0; i < rgba.Length; i += 4)
        {
            if (rgba[i + 3] < 128) continue;
            r += rgba[i]; g += rgba[i + 1]; b += rgba[i + 2]; n++;
        }
        return (r / n, g / n, b / n);
    }

    // ---------------- Kein Platzhalter ----------------

    [Test]
    public static void EveryUsedHealingTileIsPaintedAndNotThePlaceholder()
    {
        var used = UsedTiles();
        Assert.True(used.Count >= 23, $"die Heilmittel benutzen mindestens 23 Kacheln ({used.Count})");
        foreach (int tile in used)
        {
            var fine = Fine(tile);
            Assert.True(!IsPlaceholder(fine), $"Kachel {tile - BlockRegistry.TileHeal0}: gemalt, kein Platzhalter");
            Assert.True(Opaque(fine) > 150, $"Kachel {tile - BlockRegistry.TileHeal0}: füllt einen Teil des Bildes ({Opaque(fine)})");
            Assert.True(Opaque(Grid(tile)) > 30, $"Kachel {tile - BlockRegistry.TileHeal0}: auch im 16er-Raster da ({Opaque(Grid(tile))})");
        }
    }

    [Test]
    public static void SixteenGridKeepsTheOutlineOfTheFinePainting()
    {
        // je vier Bildpunkte zu einem: Umriss und Form bleiben, die Zahl der Punkte etwa ein Viertel
        foreach (int tile in UsedTiles())
        {
            double ratio = Opaque(Grid(tile)) / (Opaque(Fine(tile)) / 4.0);
            Assert.True(ratio is > 0.78 and < 1.3, $"Kachel {tile - BlockRegistry.TileHeal0}: Raster {ratio:0.00} des Viertels der feinen Punkte");
        }
    }

    // ---------------- Wie die Geschwister ----------------

    [Test]
    public static void VesselsAndLiquidsHaveTheShapesOfTheirDrinkSiblings()
    {
        // Becher: dieselbe Form wie der Tonbecher der Getränke
        var cup = Grid(BlockRegistry.TileCup);
        Assert.True(SameShape(Grid(HealingTinctures.Tile(0)), cup) && SameShape(Grid(HealingTinctures.Tile(1)), cup), "Becher Tinktur und Trank wie der Tonbecher");
        Assert.True(SameShape(Grid(BlockRegistry.TileHeal0 + 3), cup, row => row <= 2), "Becher Tee wie der Tonbecher (nur der Dampf darüber ist neu)");
        // Eimer und Tropfen: wie Eimer mit Wasser und Tropfen Saft
        var bucket = Grid(BlockRegistry.TileBucketWater);
        var drop = Grid(BlockRegistry.TileJuice0);
        for (int b = 0; b < 3; b++)
        {
            Assert.True(SameShape(Grid(HealingTinctures.Tile(HealingTinctures.BucketTile0 + b)), bucket), $"Eimer {b}: Form des Holzeimers");
            Assert.True(SameShape(Grid(HealingTinctures.Tile(HealingTinctures.DropTile0 + b)), drop), $"Tropfen {b}: Form des Tropfens");
        }
        // Wundsalbe: die Schüssel; Tee-Topf: der Kochtopf (nur der Dampf darüber ist neu)
        Assert.True(SameShape(Grid(HealingBandages.Tile(HealingBandages.TileWoundSalve)), Grid(BlockRegistry.TileBowl)), "Wundsalbe in der Schüssel");
        Assert.True(SameShape(Grid(BlockRegistry.TileHeal0 + 4), Grid(BlockRegistry.TilePot), row => row <= 2), "Tee-Topf wie der Kochtopf");
    }

    [Test]
    public static void ClayOfTheHealingVesselsIsTheClayOfThePottery()
    {
        // der gebrannte Ton: im Becher, in der Schüssel und im Topf dieselben Farben wie bei Becher, Schüssel und Topf der Getränke und Eintöpfe
        (double R, double G, double B) Clay(int tile)
        {
            double r = 0, g = 0, b = 0;
            int n = 0;
            var rgba = Fine(tile);
            for (int i = 0; i < rgba.Length; i += 4)
            {
                if (rgba[i + 3] < 128) continue;
                // nur Ton: rötlich-braun
                if (rgba[i] > 105 && rgba[i] > rgba[i + 1] + 28 && rgba[i + 1] > rgba[i + 2] + 10 && rgba[i] < 215) { r += rgba[i]; g += rgba[i + 1]; b += rgba[i + 2]; n++; }
            }
            Assert.True(n > 100, $"Kachel {tile}: genug Ton ({n})");
            return (r / n, g / n, b / n);
        }
        var cup = Clay(BlockRegistry.TileCup);
        foreach (int tile in new[] { HealingTinctures.Tile(0), HealingTinctures.Tile(1), BlockRegistry.TileHeal0 + 3 })
        {
            var c = Clay(tile);
            // der leere Becher trägt den gemeinsamen Ton, der gefüllte behält seine Farbe (Getränke erkennt man an ihr): etwas matter, sonst derselbe Ton
            Assert.True(System.Math.Abs(c.R - cup.R) < 40 && System.Math.Abs(c.G - cup.G) < 20 && System.Math.Abs(c.B - cup.B) < 26, $"Becher {tile - BlockRegistry.TileHeal0}: Ton wie der Tonbecher: {c} statt {cup}");
        }
        var pot = Clay(BlockRegistry.TilePot);
        var teaPot = Clay(BlockRegistry.TileHeal0 + 4);
        Assert.True(System.Math.Abs(teaPot.R - pot.R) < 40 && System.Math.Abs(teaPot.G - pot.G) < 20, $"Tee-Topf: Ton wie der Kochtopf: {teaPot} statt {pot}");
    }

    [Test]
    public static void PaintedIconsHaveSoftOutlinesLikeTheRestOfTheGame()
    {
        // die gemalten Symbole (Kräuter, Verbände) hatten fast schwarze Umrisse; die übrigen Speisen haben kaum welche. Der Rand ist dunkler als das
        // Innere, aber nicht schwarz: etwa die Hälfte bis drei Viertel so hell
        foreach (int k in new[] { 0, 1, 2 })
        {
            double r = OutlineRatio(Fine(BlockRegistry.TileHeal0 + k));
            Assert.True(r is > 0.45 and < 0.9, $"Kraut {k}: Umriss {r:0.00} so hell wie das Innere");
        }
        foreach (int k in new[] { 0, 2, 3, 4, 5 })
        {
            double r = OutlineRatio(Fine(HealingBandages.Tile(k)));
            Assert.True(r is > 0.45 and < 0.9, $"Verband {k}: Umriss {r:0.00} so hell wie das Innere");
        }
    }

    // ---------------- Material ----------------

    [Test]
    public static void LinenBandageLooksLikeLinen()
    {
        // leicht gelblich-weiß wie das Leinen des Spiels (nicht grau, nicht rein weiß wie der sterile Verband), mit Gewebe: benachbarte Punkte
        // des Stoffs wechseln im Schachbrett leicht die Helligkeit
        var rgba = Fine(HealingBandages.Tile(HealingBandages.TileLinenBandage));
        var avg = Average(rgba);
        Assert.True(avg.R > 190 && avg.R - avg.B is > 12 and < 55, $"gelblich-weiß: ({avg.R:0}, {avg.G:0}, {avg.B:0})");
        var sterile = Average(Fine(HealingBandages.Tile(HealingBandages.TileSterileBandage)));
        Assert.True(sterile.B > sterile.R - 14 && avg.R - avg.B > sterile.R - sterile.B + 8, "der sterile Verband ist kühler weiß als das Leinen");
        int n = TextureAtlas.TileSize, even = 0, odd = 0, ne = 0, no = 0;
        for (int y = 8; y < 22; y++)
        for (int x = 6; x < 18; x++)
        {
            int i = (y * n + x) * 4;
            if (rgba[i + 3] < 255) continue;
            double l = Luma(rgba[i], rgba[i + 1], rgba[i + 2]);
            if ((x + y) % 2 == 0) { even += (int)l; ne++; } else { odd += (int)l; no++; }
        }
        Assert.True(ne > 40 && no > 40 && (double)even / ne - (double)odd / no > 1.5, $"Gewebe: gerade Punkte heller als ungerade ({(double)even / ne:0.0} gegen {(double)odd / no:0.0})");
    }

    [Test]
    public static void SterileBandageIsCleanBright()
    {
        // „sauber hell“: viel Weiß, wenig dunkle Flecken
        var rgba = Fine(HealingBandages.Tile(HealingBandages.TileSterileBandage));
        int bright = 0, dark = 0, total = Opaque(rgba);
        for (int i = 0; i < rgba.Length; i += 4)
        {
            if (rgba[i + 3] < 128) continue;
            double l = Luma(rgba[i], rgba[i + 1], rgba[i + 2]);
            if (l > 200) bright++;
            else if (l < 90) dark++;
        }
        Assert.True(bright > total * 0.5 && dark < total * 0.04, $"hell {bright} von {total}, dunkel {dark}");
    }

    [Test]
    public static void TeaSurfaceLooksLikeHerbalTeaNotLikeWater()
    {
        // grünlich-bernstein: Rot vor Grün vor Blau, Grün nahe an Rot (grünlich), Blau weit darunter; nichts Bläuliches (Wasser)
        var tea = Average(Fine(HealingHerbs.TeaTopTile));
        Assert.True(tea.R > tea.G && tea.G > tea.B + 50, $"Rot vor Grün vor Blau: ({tea.R:0}, {tea.G:0}, {tea.B:0})");
        Assert.True(tea.G / tea.R is > 0.78 and < 0.93, $"grünlich-bernstein, Grün/Rot = {tea.G / tea.R:0.00}");
        Assert.True(Luma(tea.R, tea.G, tea.B) is > 95 and < 175, "weder dunkel wie Erde noch grell");
        // anders als der Eintopf im Kochtopf und als die Tinktur
        var stew = Average(Fine(BlockRegistry.TileMealTop));
        Assert.True(System.Math.Abs(tea.G / tea.R - stew.G / stew.R) > 0.04 || System.Math.Abs(tea.R - stew.R) > 12, "Tee ist kein Eintopf");
        var water = Average(Fine(BlockRegistry.TileStillWater));
        Assert.True(water.B > water.R, "Vergleich: Wasser ist bläulich");
    }

    [Test]
    public static void LiquidsOfTheHealingDrinksAreEasyToTellApart()
    {
        // Tee, Kräutertinktur, Honigtinktur, Heiltrank: vier verschiedene Farben, auch von den Getränken mit Honig, Met und Wein verschieden
        var tops = new[] { HealingHerbs.TeaTopTile }.Concat(HealingTinctures.All.Select(b => b.TopTile)).Select(t => Average(Fine(t))).ToArray();
        for (int i = 0; i < tops.Length; i++)
        for (int j = i + 1; j < tops.Length; j++)
        {
            double d = System.Math.Abs(tops[i].R - tops[j].R) + System.Math.Abs(tops[i].G - tops[j].G) + System.Math.Abs(tops[i].B - tops[j].B);
            Assert.True(d > 45, $"Flüssigkeit {i} und {j} unterscheiden sich ({d:0})");
        }
        var draught = tops[3];
        Assert.True(draught.R > draught.G * 1.9, $"der Heiltrank ist rötlich ({draught.R:0}, {draught.G:0}, {draught.B:0})");
    }

    // ---------------- Modelle ----------------

    [Test]
    public static void CupOfTeaOnTheGroundIsAClayCupWithTeaSurface()
    {
        // wie die Becher mit Tinktur und Trank: ein Gefäß aus Ton mit dem Spiegel des Tees, kein gekreuztes Papierbild
        var boxes = Models.Shown(BlockIds.GroundStorage, [new ItemStack(ItemIds.HerbTea, 1)]);
        Assert.True(boxes.Count >= 5 && boxes.All(b => !b.Cross), $"Gefäß aus Quadern ({boxes.Count}), keine Kreuzfläche");
        Assert.True(boxes.Any(b => b.Tile == BlockRegistry.TileFiredClay) && boxes.Any(b => b.Tile == HealingParts.Tile(HealingParts.TeaSurface)), "Ton und Teespiegel");
        foreach (ushort cup in new[] { ItemIds.Tincture, ItemIds.HealingDraught })
        {
            var parts = Models.Shown(BlockIds.GroundStorage, [new ItemStack(cup, 1)]);
            Assert.True(parts.Any(b => b.Tile == HealingParts.Tile(cup == ItemIds.Tincture ? HealingParts.TinctureSurface : HealingParts.DraughtSurface)), $"{ItemRegistry.Get(cup).Name}: Spiegel der Flüssigkeit");
        }
    }

    [Test]
    public static void PotOfTeaShowsTheTeaSurfaceOnFireplaceAndStove()
    {
        var tea = new ItemStack(ItemIds.HerbTeaPot, 1, 3);
        Assert.True(Models.Shown(BlockIds.Campfire, [tea]).Any(b => b.Tile == HealingParts.Tile(HealingParts.TeaSurface)), "Tee im Topf auf der Feuerstelle");
        var stove = Stoves.Make(Stoves.Kinds[0], false);
        Assert.True(Models.Shown(stove, [tea]).Any(b => b.Tile == HealingParts.Tile(HealingParts.TeaSurface)), "Tee im Topf auf dem Herd");
        Assert.True(Models.Shown(BlockIds.GroundStorage, [tea]).Any(b => b.Tile == HealingParts.Tile(HealingParts.TeaSurface)), "Tee im Topf am Boden");
        // der Eintopf behält seine eigene Oberfläche
        Assert.True(!Models.Shown(BlockIds.Campfire, [new ItemStack(ItemIds.PotMeal0, 1, 3)]).Any(b => b.Tile == HealingParts.Tile(HealingParts.TeaSurface)), "Eintopf zeigt keinen Tee");
    }
}
