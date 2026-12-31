using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Heilmittel als richtige Körper (<c>Models.Healing.cs</c>, Kacheln in <c>TextureAtlas.HealingParts.cs</c>): jedes Stück hat eine Form aus Quadern statt eines
/// ausgestanzten Bildes, liegt im Block, ist nach seinem Stoff gemalt (Leinen weiß, Wachs gelb, Honig golden, Blech grau mit rotem Kreuz, Kräuter grün mit
/// Blüten) und flimmert nicht.
/// </summary>
public static class HealingModelTests
{
    private static IEnumerable<ItemDef> Items => Models.HealingFormIds.Select(ItemRegistry.Get);

    /// <summary>Alle Kacheln, die ein Quader der Form benutzt (Seiten, Stirn, Deckel).</summary>
    private static HashSet<int> TilesOf(ushort id)
    {
        var tiles = new HashSet<int>();
        foreach (var b in Models.HealingForm(id)!)
        {
            tiles.Add(b.Tile);
            if (b.EndTile >= 0) tiles.Add(b.EndTile);
            if (b.TopTile >= 0) tiles.Add(b.TopTile);
        }
        return tiles;
    }

    /// <summary>Ausdehnung des Stücks in Pixeln (Breite, Höhe, Tiefe) und Lage seiner Grenzen in Blöcken.</summary>
    private static ((float W, float H, float D) Size, (float X0, float Y0, float Z0, float X1, float Y1, float Z1) Box) Extent(ushort id)
    {
        var m = Models.Item(id);
        float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
        for (int i = 0; i < m.VertexCount; i++)
        {
            float x = m.Positions[i * 3], y = m.Positions[i * 3 + 1], z = m.Positions[i * 3 + 2];
            x0 = MathF.Min(x0, x); y0 = MathF.Min(y0, y); z0 = MathF.Min(z0, z);
            x1 = MathF.Max(x1, x); y1 = MathF.Max(y1, y); z1 = MathF.Max(z1, z);
        }
        return (((x1 - x0) * 16, (y1 - y0) * 16, (z1 - z0) * 16), (x0, y0, z0, x1, y1, z1));
    }

    private static (int R, int G, int B) Average(int tile)
    {
        var (r, g, b) = TextureAtlas.AverageColor(tile);
        return (r, g, b);
    }

    // ---------------- Formen ----------------

    [Test]
    public static void EveryHealingItemHasABodyNotAFlatPicture()
    {
        // jedes Heilmittel der Welt hat eine Form, dazu der Topf mit Tee; das ausgestanzte Bild (zwei große Flächen und schmale Ränder) ist es nicht mehr
        foreach (var d in ItemRegistry.All.Where(d => d.Heal is not null))
            if (Modern.GroupOf(d.Id) is not null || Selfcraft.Core.Content.LateIds.IsItem(d.Id)) // Strom und Moderne: Form wie bei den anderen Dingen der Moderne
                Assert.True(Models.Item(d.Id).VertexCount >= 24 * 8, $"{d.Name}: hat eine eigene Form aus mehreren Quadern");
            else if (MeadowItems.IsTeaCup(d.Id)) // Tees der Gruppe Wiese: Form aus ihrem Paket (Models.Meadow.cs)
                Assert.True(Models.ItemForm(d.Id) is { Count: >= 8 }, $"{d.Name}: Becher, Dampf und Kraut");
            else Assert.True(Models.HealingFormIds.Contains(d.Id), $"{d.Name}: hat eine eigene Form");
        Assert.True(Models.HealingFormIds.Contains(ItemIds.HerbTeaPot), "der Topf mit Tee auch");
        Assert.Equal(13, Models.HealingFormIds.Count, "zwölf Heilmittel und der Topf");

        foreach (var d in Items)
        {
            var boxes = Models.HealingForm(d.Id);
            Assert.True(boxes is { Count: >= 4 }, $"{d.Name}: Quader");
            var m = Models.Item(d.Id);
            Assert.True(!m.IsEmpty, $"{d.Name}: Form nicht leer");
            int triangles = m.Indices.Count / 3;
            Assert.True(triangles > 12, $"{d.Name}: mehr als ein Quader ({triangles} Dreiecke)");
            // das Netz sind genau die Quader, kein Bild darüber: ein Quader hat sechs Flächen, ein gekreuztes Bild zwei
            Assert.Equal(boxes!.Sum(b => b.Cross ? 8 : 4 * (6 - System.Numerics.BitOperations.PopCount((uint)b.Hide))), m.VertexCount, $"{d.Name}: das Netz ist der Körper");
            Assert.True(Models.Tool(d.Id) is null && Models.Shield(d.Id) is null, $"{d.Name}: kein Werkzeug und kein Schild");
        }
        // alles andere, was ein Bild ist, bleibt ausgestanzt (Tropfen, Eimer, Fell): kein Heilmittelkörper
        Assert.True(Models.HealingForm(ItemIds.Stick) is null && Models.HealingForm(ItemIds.TinctureLiquid) is null && Models.HealingForm(ItemIds.BucketTincture) is null,
            "andere Gegenstände haben keinen Heilmittelkörper");
        Assert.True(Models.Item(ItemIds.TinctureLiquid).VertexCount != Models.Item(ItemIds.LinenBandage).VertexCount, "Flüssigkeit im Fass bleibt, wie sie war");
    }

    [Test]
    public static void GameLookOfHealingItemsStaysFlat()
    {
        // ItemLook (Hand und Boden rechnen damit) bleibt wie es war: flach, mit dem Maßstab der flachen Dinge
        foreach (var d in Items)
            Assert.Equal(ItemLook.Flat, Models.LookOf(d.Id), $"{d.Name}: ItemLook unverändert");
    }

    [Test]
    public static void FormsLieInsideTheBlockAndHaveSensibleSize()
    {
        // (Breite min, max; Höhe min, max; Tiefe min, max) in Pixeln
        var limits = new Dictionary<ushort, (float W0, float W1, float H0, float H1, float D0, float D1)>
        {
            [ItemIds.HerbYarrow] = (6, 16, 11, 16, 3, 12),
            [ItemIds.HerbLavender] = (5, 16, 12, 16, 3, 12),
            [ItemIds.Poultice] = (10, 16, 9, 16, 3.5f, 6),
            [ItemIds.LinenBandage] = (9, 13, 10, 15, 6, 10),
            [ItemIds.HoneyBandage] = (9, 13, 10, 15, 6, 10),
            [ItemIds.WaxedBandage] = (9, 14, 10, 15, 6, 10),
            [ItemIds.SterileBandage] = (9, 11, 11, 14, 2.2f, 3),
            [ItemIds.FirstAidKit] = (13, 16, 10, 14, 6, 9),
            [ItemIds.WoundSalve] = (11, 16, 4, 8, 11, 16),
            // die Becher sind Tonbecher von 4 × 4 × 5 Würfeln, in der Hand 1,6-mal so groß und ohne Henkel, so wie man sie formt, Tee mit Dampf, Trank mit Goldfunken darüber
            [ItemIds.HerbTea] = (6.3f, 7.5f, 9.5f, 11.5f, 6.3f, 8),
            [ItemIds.Tincture] = (6.3f, 7.5f, 7.8f, 9, 6.3f, 8),
            [ItemIds.HealingDraught] = (6.3f, 7.5f, 9, 11, 6.3f, 8),
            [ItemIds.HerbTeaPot] = (11, 12.5f, 11, 13.4f, 11, 12.8f), // der Kochtopf wie beim Eintopf, mit Dampf
        };
        foreach (var d in Items)
        {
            var (size, box) = Extent(d.Id);
            string at = $"{d.Name}: {size.W:0.0} × {size.H:0.0} × {size.D:0.0} px";
            const float eps = 1e-4f;
            Assert.True(box.X0 >= -0.5f - eps && box.X1 <= 0.5f + eps && box.Y0 >= -0.5f - eps && box.Y1 <= 0.5f + eps && box.Z0 >= -0.5f - eps && box.Z1 <= 0.5f + eps,
                $"{d.Name}: liegt im Block (−0,5 bis 0,5), ist aber {box}");
            // um die Mitte gebaut: der Mittelpunkt des Stücks liegt nahe am Ursprung, sonst taumelt es am Boden und sitzt schief in der Hand
            Assert.True(MathF.Abs((box.X0 + box.X1) / 2) < 0.05f && MathF.Abs((box.Y0 + box.Y1) / 2) < 0.11f && MathF.Abs((box.Z0 + box.Z1) / 2) < 0.06f,
                $"{d.Name}: nicht um die Mitte gebaut ({(box.X0 + box.X1) / 2:0.000}, {(box.Y0 + box.Y1) / 2:0.000}, {(box.Z0 + box.Z1) / 2:0.000})");
            var l = limits[d.Id];
            Assert.True(size.W >= l.W0 && size.W <= l.W1, $"{at}: Breite {l.W0}–{l.W1}");
            Assert.True(size.H >= l.H0 && size.H <= l.H1, $"{at}: Höhe {l.H0}–{l.H1}");
            Assert.True(size.D >= l.D0 && size.D <= l.D1, $"{at}: Tiefe {l.D0}–{l.D1}");
            // dicker als das ausgestanzte Bild von früher (ein Pixel)
            Assert.True(size.D > 2.1f, $"{at}: nicht dünner als zwei Pixel");
        }
    }

    [Test]
    public static void AllFormsAreDifferentAndEachItemKeepsItsOwnLook()
    {
        string Outline(ushort id) => string.Join(";", Models.HealingForm(id)!.Select(b => $"{b.X0:0.#},{b.Y0:0.#},{b.Z0:0.#},{b.X1:0.#},{b.Y1:0.#},{b.Z1:0.#},{b.Tile},{b.RotZ:0}").Order());
        var seen = new Dictionary<string, string>();
        foreach (var d in Items)
            Assert.True(seen.TryAdd(Outline(d.Id), d.Name), $"{d.Name}: dieselbe Form wie {(seen.TryGetValue(Outline(d.Id), out var other) ? other : "?")}");
        // die Becher sind gleich gebaut, aber jeder zeigt seine Flüssigkeit (die Kachel des Spiegels)
        Assert.True(!TilesOf(ItemIds.HerbTea).SetEquals(TilesOf(ItemIds.Tincture)) && !TilesOf(ItemIds.Tincture).SetEquals(TilesOf(ItemIds.HealingDraught)), "jeder Becher zeigt seine Flüssigkeit");
    }

    [Test]
    public static void FormsFlickerNotAndHaveNoDegenerateBoxes()
    {
        foreach (var d in Items)
        {
            var m = Models.Item(d.Id);
            var labels = Enumerable.Range(0, m.VertexCount / 4).Select(q => $"#{q / 6}").ToList();
            var hits = FlickerTests.Pairs(m, labels).ToList();
            Assert.True(hits.Count == 0, $"{d.Name}: flimmernde Flächen: {(hits.Count > 0 ? hits[0] : "")}");
            // jeder Quader hat Ausdehnung in allen drei Richtungen (der Becher baute früher einen Spiegel ohne Höhe, der mit dem Boden flimmerte)
            foreach (var b in Models.HealingForm(d.Id)!)
                Assert.True(b.X1 - b.X0 > 0.05f && b.Y1 - b.Y0 > 0.05f && b.Z1 - b.Z0 > 0.05f, $"{d.Name}: ein Quader ohne Dicke: {b}");
        }
    }

    // ---------------- Stoffe ----------------

    [Test]
    public static void EachThingIsMadeOfItsOwnMaterial()
    {
        bool Has(ushort id, int part) => TilesOf(id).Contains(HealingParts.Tile(part));

        // Leinen: gewebtes helles Tuch, die Rolle von vorn mit Spirale, das lose Ende gesäumt
        Assert.True(Has(ItemIds.LinenBandage, HealingParts.Linen) && Has(ItemIds.LinenBandage, HealingParts.RollLinen) && Has(ItemIds.LinenBandage, HealingParts.LinenHem), "Leinenverband aus Leinen");
        Assert.True(Has(ItemIds.Poultice, HealingParts.Linen) && Has(ItemIds.Poultice, HealingParts.Poultice) && Has(ItemIds.Poultice, HealingParts.Twine), "Umschlag: Leinen, Bild mit Grün, Zwirn");
        // Wachs: gelblich, mit Zwirn
        Assert.True(Has(ItemIds.WaxedBandage, HealingParts.Wax) && Has(ItemIds.WaxedBandage, HealingParts.RollWax) && Has(ItemIds.WaxedBandage, HealingParts.Twine), "Gewachster Verband aus Wachs und Zwirn");
        // Honig: golden
        Assert.True(Has(ItemIds.HoneyBandage, HealingParts.Honey) && Has(ItemIds.HoneyBandage, HealingParts.HoneyLinen) && Has(ItemIds.HoneyBandage, HealingParts.RollHoney), "Honigverband mit Honig");
        // Steril: weiße Folie mit blaugrünem Streifen
        Assert.True(Has(ItemIds.SterileBandage, HealingParts.Packet) && Has(ItemIds.SterileBandage, HealingParts.Foil) && Has(ItemIds.SterileBandage, HealingParts.Teal) && Has(ItemIds.SterileBandage, HealingParts.FoilSeal),
            "Steriler Verband: Folie, Nähte, Streifen");
        // Blech, Messing, Griff
        Assert.True(Has(ItemIds.FirstAidKit, HealingParts.KitFront) && Has(ItemIds.FirstAidKit, HealingParts.KitTop) && Has(ItemIds.FirstAidKit, HealingParts.KitEnd)
            && Has(ItemIds.FirstAidKit, HealingParts.IronDark) && Has(ItemIds.FirstAidKit, HealingParts.Brass), "Verbandskasten aus Blech mit Griff und Schließen");
        // Ton, Salbe, Flüssigkeiten
        int clay = BlockRegistry.TileFiredClay;
        Assert.True(TilesOf(ItemIds.WoundSalve).Contains(clay) && Has(ItemIds.WoundSalve, HealingParts.Salve), "Wundsalbe: gebrannter Ton mit Salbe");
        Assert.True(TilesOf(ItemIds.HerbTea).Contains(clay) && TilesOf(ItemIds.HerbTea).Contains(HealingParts.Tile(HealingParts.TeaSurface)), "Becher Tee: Ton mit leuchtendem Teespiegel");
        Assert.True(TilesOf(ItemIds.Tincture).Contains(clay) && TilesOf(ItemIds.Tincture).Contains(HealingParts.Tile(HealingParts.TinctureSurface)), "Becher Tinktur: Ton mit bernsteinfarbener Tinktur");
        Assert.True(TilesOf(ItemIds.HealingDraught).Contains(clay) && TilesOf(ItemIds.HealingDraught).Contains(HealingParts.Tile(HealingParts.DraughtSurface)), "Becher Heiltrank: Ton mit goldenem Trank");
        Assert.True(TilesOf(ItemIds.HerbTeaPot).Contains(clay) && TilesOf(ItemIds.HerbTeaPot).Contains(HealingParts.Tile(HealingParts.TeaSurface)), "Topf: Ton mit Tee");
        // Kräuter: grüne Stängel mit Blüten
        Assert.True(Has(ItemIds.HerbYarrow, HealingParts.Stem) && Has(ItemIds.HerbYarrow, HealingParts.YarrowHead) && Has(ItemIds.HerbYarrow, HealingParts.Twine), "Schafgarbe: Stängel, Dolde, Bindung");
        Assert.True(Has(ItemIds.HerbLavender, HealingParts.Leaf) && Has(ItemIds.HerbLavender, HealingParts.LavenderBud), "Lavendel: Stängel und Ähre");
    }

    [Test]
    public static void MaterialColoursLookLikeTheirMaterial()
    {
        var linen = Average(HealingParts.Tile(HealingParts.Linen));
        Assert.True(linen.R > 205 && linen.G > 195 && linen.B > 165 && linen.R >= linen.G && linen.G >= linen.B, $"Leinen hell und warm: {linen}");
        var wax = Average(HealingParts.Tile(HealingParts.Wax));
        Assert.True(wax.R > 215 && wax.G > 190 && wax.B < wax.R - 55, $"Wachs gelblich: {wax}");
        Assert.True(wax.B < linen.B - 10 && wax.G < linen.G + 5 || wax.B < linen.B, "Wachs gelber als Leinen");
        var honey = Average(HealingParts.Tile(HealingParts.Honey));
        Assert.True(honey.R > 200 && honey.G is > 110 and < 190 && honey.B < 90, $"Honig golden: {honey}");
        var honeyLinen = Average(HealingParts.Tile(HealingParts.HoneyLinen));
        Assert.True(honeyLinen.R > honeyLinen.G && honeyLinen.G > honeyLinen.B + 40 && honeyLinen.B < linen.B - 40, $"Honigleinen goldbraun: {honeyLinen}");
        var iron = Average(HealingParts.Tile(HealingParts.Iron));
        Assert.True(Math.Abs(iron.R - iron.G) < 20 && iron.B >= iron.R && iron.R is > 90 and < 170, $"Blech grau, ein wenig bläulich: {iron}");
        Assert.True(Average(HealingParts.Tile(HealingParts.IronDark)).R < iron.R - 30, "der Griff ist dunkler als das Blech");
        var brass = Average(HealingParts.Tile(HealingParts.Brass));
        Assert.True(brass.R > brass.G && brass.G > brass.B + 40, $"Messing gelbbraun: {brass}");
        var stem = Average(HealingParts.Tile(HealingParts.Stem));
        Assert.True(stem.G > stem.R + 25 && stem.G > stem.B + 40, $"Stängel grün: {stem}");
        var mash = Average(HealingParts.Tile(HealingParts.HerbMash));
        Assert.True(mash.G > mash.R + 25 && mash.G > mash.B + 40, $"Kräuter im Umschlag grün: {mash}");
        var yarrow = Average(HealingParts.Tile(HealingParts.YarrowHead));
        Assert.True(yarrow.R > 200 && yarrow.G > 195 && yarrow.B > 150, $"Schafgarbe weißlich: {yarrow}");
        var lavender = Average(HealingParts.Tile(HealingParts.LavenderBud));
        Assert.True(lavender.B > lavender.G + 30 && lavender.R > lavender.G + 20, $"Lavendel violett: {lavender}");
        var foil = Average(HealingParts.Tile(HealingParts.Foil));
        Assert.True(foil.R > 215 && foil.G > 215 && foil.B > 220, $"Folie weiß: {foil}");
        var teal = Average(HealingParts.Tile(HealingParts.Teal));
        Assert.True(teal.G > teal.R + 60 && teal.B > teal.R + 60, $"Streifen blaugrün: {teal}");
        var twine = Average(HealingParts.Tile(HealingParts.Twine));
        Assert.True(twine.R > twine.G && twine.G > twine.B + 25, $"Zwirn braun: {twine}");
        var salve = Average(HealingParts.Tile(HealingParts.Salve));
        Assert.True(salve.R > 150 && salve.G > 150 && salve.B < salve.G - 40, $"Salbe gelbgrün: {salve}");
    }

    [Test]
    public static void PartTilesAreRegisteredPaintedAndDistinct()
    {
        Assert.Equal(BlockRegistry.TileHeal0 + BlockRegistry.HealTiles, BlockRegistry.TileHealPart0, "die Teile folgen den Symbolen der Heilmittel");
        Assert.Equal(BlockRegistry.TileHealPart0 + BlockRegistry.HealPartTiles, BlockRegistry.TileForm0, "und danach kommen die Kacheln der übrigen Formen");
        Assert.Equal(HealingParts.Count, BlockRegistry.HealPartTiles, "so viele Kacheln, wie es Teile gibt");
        var seen = new HashSet<string>();
        for (int k = 0; k < HealingParts.Count; k++)
        {
            int tile = HealingParts.Tile(k);
            var rgba = TextureAtlas.BuildTileRgba(tile);
            int solid = 0;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                Assert.True(!(rgba[i] == 255 && rgba[i + 1] == 0 && rgba[i + 2] == 255 && rgba[i + 3] == 255), $"Teil {k}: Magenta");
                if (rgba[i + 3] >= 128) solid++;
            }
            Assert.True(solid > 300, $"Teil {k}: zu leer ({solid} Bildpunkte)");
            Assert.True(seen.Add(Convert.ToBase64String(rgba)), $"Teil {k}: zwei gleiche Bilder");
        }
        // nur die beiden Bilder der Rolle haben durchsichtige Ecken (sie sind Aufkleber auf dem gestuften Mantel); alle anderen füllen die Kachel
        int[] decals = [HealingParts.RollLinen, HealingParts.RollHoney, HealingParts.RollWax];
        for (int k = 0; k < HealingParts.Count; k++)
        {
            var rgba = TextureAtlas.BuildTileRgba(HealingParts.Tile(k));
            bool corner = rgba[3] < 128;
            Assert.True(corner == decals.Contains(k), $"Teil {k}: durchsichtige Ecken nur bei den Bildern der Rolle");
        }
        // das Bild der Rolle hat den Umriss der drei gestuften Quader: die Mitte deckt, die Ecken des Achtecks sind frei
        foreach (int k in decals)
        {
            var rgba = TextureAtlas.BuildTileRgba(HealingParts.Tile(k));
            bool Solid(int mx, int my) => rgba[(my * 32 + mx) * 4 + 3] >= 128;
            Assert.True(Solid(16, 16) && Solid(16, 7) && Solid(7, 16) && Solid(25, 16) && Solid(16, 25), $"Rolle {k}: Mitte und Ränder gedeckt");
            Assert.True(!Solid(5, 5) && !Solid(26, 5) && !Solid(5, 26) && !Solid(26, 26) && !Solid(8, 6), $"Rolle {k}: Ecken des Achtecks frei");
        }
    }

    [Test]
    public static void TheKitShowsItsRedCrossOnTheFrontPlate()
    {
        var kit = Models.HealingForm(ItemIds.FirstAidKit)!;
        int front = HealingParts.Tile(HealingParts.KitFront);
        var body = kit.First(b => b.Tile == front && b.Y0 < 3);
        var lid = kit.First(b => b.Tile == front && b.Y0 > 9);
        Assert.True(body.EndTile == HealingParts.Tile(HealingParts.KitEnd) && body.TopTile == HealingParts.Tile(HealingParts.KitTop), "Körper: Stirnseiten und Deckel haben ihre Kacheln");
        Assert.True(lid.Y0 >= body.Y1 - 0.01f && lid.X0 <= body.X0 && lid.X1 >= body.X1, "der Deckel sitzt auf dem Körper und steht ein wenig über");

        // rote Bildpunkte der Vorderseite: Mitte (Pixel 8) und ganz im Körper (unter dem Deckel), mit Platz ringsum
        var rgba = TextureAtlas.BuildTileRgba(front);
        var red = new List<(double X, double Y)>();
        for (int y = 0; y < 32; y++)
        for (int x = 0; x < 32; x++)
        {
            int i = (y * 32 + x) * 4;
            if (rgba[i] > 130 && rgba[i + 1] < 90 && rgba[i + 2] < 90) red.Add(((x + 0.5) / 2, 16 - (y + 0.5) / 2)); // Pixel von der Blockecke
        }
        Assert.True(red.Count >= 40, $"das Kreuz ist groß genug ({red.Count} Bildpunkte)");
        double cx = red.Average(p => p.X), cy = red.Average(p => p.Y);
        Assert.True(Math.Abs(cx - 8) < 0.6, $"das Kreuz sitzt in der Mitte des Kastens (x {cx:0.0})");
        Assert.True(red.All(p => p.X >= body.X0 + 2 && p.X <= body.X1 - 2 && p.Y >= body.Y0 + 0.4f && p.Y <= body.Y1 - 0.3f), "das ganze Kreuz liegt auf der Vorderseite des Körpers, nicht über der Fuge zum Deckel");
        double w = red.Max(p => p.X) - red.Min(p => p.X), h = red.Max(p => p.Y) - red.Min(p => p.Y);
        Assert.True(w >= 4.5 && h >= 4 && Math.Abs(w - h) < 1.5, $"ein gleicharmiges Kreuz, mindestens 4 Pixel groß ({w:0.0} × {h:0.0})");

        // vorn (+Z) nichts davor, was das Kreuz verdeckt: die Schließen sitzen links und rechts am Rand, der Griff oben
        float frontZ = kit.Where(b => b.Tile == front).Max(b => b.Z1);
        foreach (var b in kit.Where(b => b.Z1 > body.Z1 + 0.05f && b.Tile != front))
            Assert.True(b.X1 <= 5.2f || b.X0 >= 10.8f || b.Y0 >= 11.9f, $"vor dem Kreuz steht nichts im Weg: {b}");
        Assert.True(frontZ > body.Z1, "der Deckel steht vorn etwas über");
    }

    [Test]
    public static void RollsAreSteppedBoxesWithLooseEndAndFrontPicture()
    {
        foreach (var (id, face, cloth) in new[]
        {
            (ItemIds.LinenBandage, HealingParts.RollLinen, HealingParts.Linen),
            (ItemIds.HoneyBandage, HealingParts.RollHoney, HealingParts.HoneyLinen),
            (ItemIds.WaxedBandage, HealingParts.RollWax, HealingParts.Wax),
        })
        {
            var boxes = Models.HealingForm(id)!;
            string name = ItemRegistry.Get(id).Name;
            var mantle = boxes.Where(b => b.Tile == HealingParts.Tile(cloth) && b.Z1 - b.Z0 > 5).ToList();
            Assert.Equal(3, mantle.Count, $"{name}: der Mantel besteht aus drei gestuften Quadern");
            Assert.True(mantle.Select(b => b.X1 - b.X0).Distinct().Count() == 3 && mantle.Select(b => b.Y1 - b.Y0).Distinct().Count() == 3, $"{name}: jede Stufe ist anders groß");
            var decals = boxes.Where(b => b.Tile == HealingParts.Tile(face)).ToList();
            Assert.True(decals.Count == 2 && decals.Any(b => b.Z0 >= mantle.Max(m => m.Z1) - 0.01f) && decals.Any(b => b.Z1 <= mantle.Min(m => m.Z0) + 0.01f), $"{name}: vorn und hinten das Bild der Spirale");
            // das lose Ende liegt vorn an und hängt unter die Rolle, wo es nach vorn abknickt
            var tail = boxes.Where(b => b.Tile == HealingParts.Tile(HealingParts.LinenHem)).ToList();
            Assert.Equal(2, tail.Count, $"{name}: das lose Ende hat zwei Stücke");
            Assert.True(tail.Any(b => b.Z0 >= mantle.Max(m => m.Z1)), $"{name}: das Ende liegt vor der Rolle");
            Assert.True(tail.Any(b => b.RotX < 0 && b.Y0 < mantle.Min(m => m.Y0) - 1), $"{name}: ein Stück des Endes knickt nach vorn unten ab");
        }
    }

    [Test]
    public static void BundlesFanOutAndCupsGetLiquidWithDepth()
    {
        // Kräuter: mehrere Stängel, nach verschiedenen Seiten geneigt
        foreach (ushort id in new[] { ItemIds.HerbYarrow, ItemIds.HerbLavender })
        {
            var stems = Models.HealingForm(id)!.Where(b => b.Tile == HealingParts.Tile(id == ItemIds.HerbYarrow ? HealingParts.Stem : HealingParts.Leaf) && b.Y1 - b.Y0 > 6).ToList();
            Assert.True(stems.Count >= 3, $"{ItemRegistry.Get(id).Name}: mindestens drei Stängel ({stems.Count})");
            Assert.True(stems.Any(b => b.RotZ < -5) && stems.Any(b => b.RotZ > 5), $"{ItemRegistry.Get(id).Name}: nach links und rechts gefächert");
        }
        // Becher: der Spiegel hat Höhe (sonst flimmert er mit dem Boden) und liegt unter dem Rand
        foreach (ushort id in new[] { ItemIds.HerbTea, ItemIds.Tincture, ItemIds.HealingDraught })
        {
            int top = HealingParts.Tile(id == ItemIds.HerbTea ? HealingParts.TeaSurface : id == ItemIds.Tincture ? HealingParts.TinctureSurface : HealingParts.DraughtSurface);
            var boxes = Models.HealingForm(id)!;
            var liquidBoxes = boxes.Where(b => b.Tile == top).ToList(); // eckig wie die Vorlage: ein Quader füllt die Öffnung
            Assert.Equal(1, liquidBoxes.Count, $"{ItemRegistry.Get(id).Name}: der Spiegel ist ein Quader");
            var liquid = liquidBoxes.MaxBy(b => b.X1 - b.X0)!;
            float liquidTop = liquidBoxes.Max(b => b.Y1);
            Assert.True(liquid.Y1 - liquid.Y0 >= 1.0f, $"{ItemRegistry.Get(id).Name}: der Spiegel hat Höhe ({liquid.Y1 - liquid.Y0:0.00} px)");
            float rim = boxes.Where(b => b.Tile == BlockRegistry.TileFiredClay).Max(b => b.Y1);
            Assert.True(liquidTop < rim && rim - liquidTop <= 1.2f, $"{ItemRegistry.Get(id).Name}: der Spiegel liegt knapp unter dem Rand, damit man ihn auch schräg sieht ({rim - liquidTop:0.00} px darunter)");
            // die Öffnung ist weit: der Spiegel ist mehr als halb so breit wie der Becher
            var body = boxes.Where(b => b.Tile == BlockRegistry.TileFiredClay).MaxBy(b => b.X1 - b.X0);
            Assert.True(liquid.X1 - liquid.X0 > (body.X1 - body.X0) * 0.5f, $"{ItemRegistry.Get(id).Name}: der Spiegel ist zu schmal ({liquid.X1 - liquid.X0:0.0} von {body.X1 - body.X0:0.0} px)");
        }
    }

    [Test]
    public static void SomeOtherFlatItemsStayCutOutOfTheirPicture()
    {
        // wer nicht zu den Heilmitteln gehört, wird weiter aus seinem Bild ausgestanzt (zwei große Flächen mit Rändern)
        foreach (ushort id in new[] { ItemIds.Flint, ItemIds.Feather, ItemIds.Wheat })
        {
            if (!ItemRegistry.Exists(id) || Models.Tool(id) is not null || Models.Shield(id) is not null) continue;
            Assert.True(Models.HealingForm(id) is null, $"{ItemRegistry.Get(id).Name}: kein Heilmittelkörper");
            Assert.True(Models.Item(id).VertexCount >= 8, $"{ItemRegistry.Get(id).Name}: hat sein ausgestanztes Bild");
        }
    }
}
