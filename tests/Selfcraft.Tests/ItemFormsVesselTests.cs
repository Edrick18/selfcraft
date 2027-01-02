using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Gefäße und Flüssigkeiten als richtige Körper (<c>Models.FormsVessel.cs</c>, Kacheln in <c>TextureAtlas.FormsVessel.cs</c>): Becher, Schüsseln, Töpfe, Tiegel, Waschpfannen, Öllampen, das
/// Vorratsgefäß, Gussformen, Holzeimer und die Liter der Flüssigkeiten haben eine Form aus Quadern statt eines ausgestanzten Bildes, liegen im Block, sind nach ihrem Stoff gemalt
/// (Ton roh grau und gebrannt rot, Holz mit Reifen, jede Flüssigkeit in ihrer Farbe) und flimmern nicht. Die Becher zeigen ihren Spiegel auch beim Trinken.
/// </summary>
public static class ItemFormsVesselTests
{
    private static IEnumerable<ItemDef> Items => Models.VesselFormIds.Select(ItemRegistry.Get);

    private static IReadOnlyList<ModelBox> Boxes(ushort id) => Models.ItemForm(id)!;

    /// <summary>Alle Kacheln, die ein Quader der Form benutzt (Seiten, Stirn, Deckel).</summary>
    private static HashSet<int> TilesOf(ushort id)
    {
        var tiles = new HashSet<int>();
        foreach (var b in Boxes(id))
        {
            tiles.Add(b.Tile);
            if (b.EndTile >= 0) tiles.Add(b.EndTile);
            if (b.TopTile >= 0) tiles.Add(b.TopTile);
        }
        return tiles;
    }

    /// <summary>Ausdehnung des Stücks in Pixeln (Breite, Höhe, Tiefe), seine Mitte in Pixeln und seine Grenzen in Blöcken.</summary>
    private static ((float W, float H, float D) Size, (float X, float Y, float Z) Mid, (float X0, float Y0, float Z0, float X1, float Y1, float Z1) Box) Extent(ushort id)
    {
        var m = Models.Item(id);
        float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
        for (int i = 0; i < m.VertexCount; i++)
        {
            float x = m.Positions[i * 3], y = m.Positions[i * 3 + 1], z = m.Positions[i * 3 + 2];
            x0 = MathF.Min(x0, x); y0 = MathF.Min(y0, y); z0 = MathF.Min(z0, z);
            x1 = MathF.Max(x1, x); y1 = MathF.Max(y1, y); z1 = MathF.Max(z1, z);
        }
        return (((x1 - x0) * 16, (y1 - y0) * 16, (z1 - z0) * 16), ((x0 + x1) * 8, (y0 + y1) * 8, (z0 + z1) * 8), (x0, y0, z0, x1, y1, z1));
    }

    private static (int R, int G, int B) Average(int tile)
    {
        var (r, g, b) = TextureAtlas.AverageColor(tile);
        return (r, g, b);
    }

    private static float Light((int R, int G, int B) c) => 0.30f * c.R + 0.59f * c.G + 0.11f * c.B;

    private static IEnumerable<ushort> Cups => Models.VesselFormIds.Where(id => id is ItemIds.RawCup or ItemIds.Cup || Drinks.ByCup(id) is not null);
    private static IEnumerable<ushort> Buckets => Models.VesselFormIds.Where(Barrels.IsBucket);
    private static IEnumerable<ushort> Liters => Models.VesselFormIds.Where(Barrels.IsLiquid);
    private static IEnumerable<ushort> Molds => Models.VesselFormIds.Where(id => Metals.IsRawMold(id) || Metals.MoldOf(id) is not null);

    // ---------------- Formen ----------------

    [Test]
    public static void EveryVesselItemHasABodyNotAFlatPicture()
    {
        // 104 Gegenstände: 11 Becher, 6 Schüsseln, 6 Töpfe, 3 Tiegel, 4 Pfannen, 2 Lampen, das Vorratsgefäß, 28 Gussformen (seit den Waffen auch die für Kugeln), 22 Eimer, 21 Liter
        // Paket Chemistry: dazu vier Flüssigkeiten je Liter und Eimer (168 Gegenstände, 45 Eimer, 44 Liter)
        // dazu seit den Obstbäumen neun Säfte und neun Weine (je Liter, Eimer, Becher) und Olivenöl (Liter, Eimer),
        // seit den Obstbränden zwölf Brände (je Liter, Eimer, Becher)
        // und vier Gussformen (roh und gebrannt) für Plättchen, Suchwerkzeuge und Stielhammerkopf
        // und die Waschpfanne voll Knochenerde,
        // Paket Handcraft: fünf Maischen, fünf Getränke und sechs Brände (Liter und Eimer, die Getränke auch im Becher)
        // Paket Dyeing: Lauge und Seifenmasse, Paket Pantry: Zuckersaft, Sirup, Melasse und Essig (je Liter und Eimer)
        // Paket Music: die Gussform der Turmglocke, roh und gebrannt
        Assert.Equal(270, Models.VesselFormIds.Count, "so viele Gegenstände der Gruppe");
        Assert.Equal(270, Models.VesselFormIds.Distinct().Count(), "jeder nur einmal in der Liste");
        Assert.Equal(52, Cups.Count(), "Becher");
        Assert.Equal(79, Buckets.Count(), "Eimer");
        Assert.Equal(78, Liters.Count(), "Liter");
        Assert.Equal(38, Molds.Count(), "Gussformen");

        foreach (var d in Items)
        {
            var boxes = Models.ItemForm(d.Id);
            Assert.True(boxes is { Count: >= 4 }, $"{d.Name}: hat eine Form aus Quadern");
            Assert.True(Models.HasForm(d.Id) && !Models.IsExtruded(d.Id), $"{d.Name}: wird nicht mehr ausgestanzt");
            Assert.True(Models.Tool(d.Id) is null && Models.Shield(d.Id) is null && Models.HealingForm(d.Id) is null, $"{d.Name}: gehört keiner anderen Gruppe");
            var m = Models.Item(d.Id);
            Assert.True(!m.IsEmpty, $"{d.Name}: Netz nicht leer");
            int triangles = m.Indices.Count / 3;
            Assert.True(triangles >= 12, $"{d.Name}: mehr als ein Quader ({triangles} Dreiecke)");
            Assert.True(boxes!.Count <= 80, $"{d.Name}: höchstens 80 Quader ({boxes.Count})");
            // das Netz sind genau die Quader (nach dem Trennen gegen Flimmern), kein Bild darüber
            Assert.Equal(boxes.Sum(b => b.Cross ? 8 : 4 * (6 - System.Numerics.BitOperations.PopCount((uint)b.Hide))), m.VertexCount, $"{d.Name}: das Netz ist der Körper");
            Assert.Equal(ItemLook.Flat, Models.LookOf(d.Id), $"{d.Name}: ItemLook bleibt flach (Hand und Boden rechnen damit)");
        }
    }

    [Test]
    public static void EveryVesselItemOfTheGameIsCoveredByThisGroupOrTheHealingItems()
    {
        // nichts, was nach Gefäß oder Flüssigkeit heißt, bleibt ausgestanzt
        bool Vessel(ItemDef d) =>
            d.Name.StartsWith("Becher ") || d.Name.StartsWith("Ungebrannter Becher") || d.Name == "Tonbecher" || d.Name.StartsWith("Eimer ") || d.Name == "Holzeimer" || d.Name.EndsWith("(Liter)")
            || d.Name.Contains("Schüssel") && !d.Name.Contains("Salbe") || d.Name.Contains("Kochtopf") || d.Name.Contains("Tiegel") || d.Name.Contains("Waschpfanne") || d.Name.Contains("Gussform")
            || d.Name.Contains("Öllampe") || d.Name.Contains("Vorratsgefäß");
        var missing = ItemRegistry.All.Where(d => Vessel(d) && !Models.VesselFormIds.Contains(d.Id) && !Models.HealingFormIds.Contains(d.Id) && Models.IsExtruded(d.Id)).Select(d => d.Name).ToList();
        Assert.True(missing.Count == 0, $"noch ausgestanzt: {string.Join(", ", missing)}");
    }

    [Test]
    public static void FormsLieInsideTheBlockAndHaveSensibleSize()
    {
        // (Breite, Höhe, Tiefe) je Familie in Pixeln: von … bis …
        (float W0, float W1, float H0, float H1, float D0, float D1) Limits(ushort id)
        {
            if (Cups.Contains(id)) return (6.3f, 6.5f, 7.9f, 8.1f, 6.3f, 6.5f); // 4 × 4 × 5 Würfel, in der Hand 1,6-mal so groß
            if (Buckets.Contains(id)) return (10, 11.5f, 10, 11.5f, 9.5f, 11);
            if (Liters.Contains(id)) return (5, 7, 7, 9, 5, 7);
            if (Molds.Contains(id)) return (8.9f, 12.1f, 1.7f, 8.4f, 6.6f, 12.1f);
            if (id is ItemIds.RawBowl or ItemIds.Bowl) return (7.9f, 8.1f, 3.1f, 3.3f, 7.9f, 8.1f); // 5 × 5 × 2
            if (Cooking.IsBowlMeal(id)) return (7.9f, 8.1f, 5, 7, 7.9f, 8.1f); // mit Dampf
            if (id is ItemIds.RawCookingPot or ItemIds.CookingPot) return (11.1f, 11.3f, 9.5f, 9.7f, 11.1f, 12.8f); // 7 × 7 × 6, gebrannt mit Ösen
            if (Cooking.IsPotMeal(id)) return (11.1f, 11.3f, 11, 13.4f, 12.5f, 12.8f);
            if (id is ItemIds.RawCrucible or ItemIds.Crucible or ItemIds.CrucibleMolten) return (7.9f, 8.1f, 11.1f, 11.3f, 7.9f, 8.1f); // 5 × 5 × 7
            if (Panning.IsPan(id) || id == ItemIds.RawWashPan) return (11.5f, 13, 2.5f, 3.5f, 11.5f, 13);
            if (id is ItemIds.RawOilLamp or ItemIds.OilLampEmpty) return (7.9f, 8.1f, 4.7f, 4.9f, 11.1f, 11.3f); // 5 × 7 × 3
            return (8.9f, 9.1f, 11.9f, 12.1f, 8.9f, 9.1f); // das Vorratsgefäß: 12 × 12 × 16, auf 12 Pixel Höhe verkleinert
        }

        foreach (var d in Items)
        {
            var (size, mid, box) = Extent(d.Id);
            string at = $"{d.Name}: {size.W:0.0} × {size.H:0.0} × {size.D:0.0} px";
            const float eps = 1e-4f;
            Assert.True(box.X0 >= -0.5f - eps && box.X1 <= 0.5f + eps && box.Y0 >= -0.5f - eps && box.Y1 <= 0.5f + eps && box.Z0 >= -0.5f - eps && box.Z1 <= 0.5f + eps,
                $"{d.Name}: liegt im Block (−0,5 bis 0,5), ist aber {box}");
            // um die Mitte gebaut: so taumelt es am Boden nicht und sitzt nicht schief in der Hand
            Assert.True(MathF.Abs(mid.X) < 0.7f &&  MathF.Abs(mid.Y) < 2.0f && MathF.Abs(mid.Z) < 1.0f, $"{d.Name}: nicht um die Mitte gebaut ({mid.X:0.0}, {mid.Y:0.0}, {mid.Z:0.0})");
            var l = Limits(d.Id);
            Assert.True(size.W >= l.W0 && size.W <= l.W1, $"{at}: Breite {l.W0}–{l.W1}");
            Assert.True(size.H >= l.H0 && size.H <= l.H1, $"{at}: Höhe {l.H0}–{l.H1}");
            Assert.True(size.D >= l.D0 && size.D <= l.D1, $"{at}: Tiefe {l.D0}–{l.D1}");
            Assert.True(MathF.Max(size.W, MathF.Max(size.H, size.D)) <= 13.5f, $"{at}: längste Kante etwa 12 Pixel");
            // dicker als das ausgestanzte Bild von früher (ein Pixel)
            Assert.True(MathF.Max(size.W, MathF.Max(size.H, size.D)) >= 5.5f, $"{at}: nicht winzig");
            Assert.True(size.H > 1.6f, $"{at}: nicht dünner als ein Bild"); // Gussformen sind zwei Würfel dick
        }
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
            // jeder Quader hat Ausdehnung in allen drei Richtungen, nicht dünner als 0,4 Pixel (dünnere flimmern)
            foreach (var b in Boxes(d.Id))
                Assert.True(b.X1 - b.X0 >= 0.39f && b.Y1 - b.Y0 >= 0.39f && b.Z1 - b.Z0 >= 0.39f, $"{d.Name}: ein Quader dünner als 0,4 Pixel: {b}");
        }
    }

    [Test]
    public static void FamiliesLookDifferentAndStatesOfOneThingToo()
    {
        // der Umriss ohne Kacheln: gleiche Quader ergeben gleiche Form
        string Outline(ushort id) => string.Join(";", Boxes(id).Select(b => $"{b.X0:0.#},{b.Y0:0.#},{b.Z0:0.#},{b.X1:0.#},{b.Y1:0.#},{b.Z1:0.#},{b.RotY:0}").Order());
        // das Bild mit Kacheln: so unterscheiden sich Zustände
        string Look(ushort id) => string.Join(";", Boxes(id).Select(b => $"{b.X0:0.#},{b.Y0:0.#},{b.Z0:0.#},{b.X1:0.#},{b.Y1:0.#},{b.Z1:0.#},{b.Tile},{b.TopTile},{b.RotY:0}").Order());

        // zwischen den Familien: ein Becher, eine Schüssel, ein Topf, ein Tiegel, eine Pfanne, eine Lampe, ein Krug, ein Eimer, ein Tropfen und eine Gussform sind alle verschieden gebaut
        ushort[] family = [ItemIds.Cup, ItemIds.Bowl, ItemIds.CookingPot, ItemIds.Crucible, ItemIds.WashPan, ItemIds.OilLampEmpty, ItemIds.RawVessel, ItemIds.Bucket, ItemIds.WaterLiquid, Metals.Mold(MoldShape.Ingot)];
        var seen = new Dictionary<string, string>();
        foreach (ushort id in family)
            Assert.True(seen.TryAdd(Outline(id), ItemRegistry.Get(id).Name), $"{ItemRegistry.Get(id).Name}: derselbe Umriss wie {(seen.TryGetValue(Outline(id), out var other) ? other : "?")}");

        // gebrannt darf der Rand dünner sein und ein Griff dazukommen, Höhe und Breite bleiben die des Werkstücks
        bool Same(ushort raw, ushort fired) => Extent(raw).Size is var a && Extent(fired).Size is var b && MathF.Abs(a.H - b.H) < 0.1f && MathF.Abs(a.W - b.W) < 1.6f && MathF.Abs(a.D - b.D) < 1.6f;

        // innerhalb: jede Gussform hat ihren eigenen Hohlraum, roh und gebrannt unterscheiden sich im Ton
        var shapes = new Dictionary<string, string>();
        foreach (var shape in Enum.GetValues<MoldShape>())
        {
            ushort raw = Metals.RawMold(shape), fired = Metals.Mold(shape);
            Assert.True(Same(raw, fired), $"{shape}: roh und gebrannt sind gleich groß");
            Assert.True(Look(raw) != Look(fired), $"{shape}: roh und gebrannt sehen verschieden aus");
            Assert.True(shapes.TryAdd(Outline(fired), shape.ToString()), $"{shape}: derselbe Hohlraum wie {(shapes.TryGetValue(Outline(fired), out var twin) ? twin : "?")}");
        }

        // Becher: derselbe Körper, jeder zeigt sein Getränk (die Kachel des Spiegels); roh, leer und gefüllt sind verschieden
        var cups = Cups.ToList();
        Assert.True(cups.Select(Look).Distinct().Count() == cups.Count, "jeder Becher sieht anders aus");
        Assert.True(cups.Where(id => id != ItemIds.RawCup).Select(id => TilesOf(id).Where(t => t >= BlockRegistry.TileFormVessel0 && t < BlockRegistry.TileFormVessel0 + BlockRegistry.FormVesselTiles || t >= BlockRegistry.TileContent0).OrderBy(t => t).First()).Distinct().Count() >= 10,
            "jeder Becher zeigt seine eigene Flüssigkeit (oder sein eigenes Inneres)");
        // Eimer und Liter: je Flüssigkeit eine eigene Kachel
        var buckets = Buckets.Where(id => id != ItemIds.Bucket).ToList();
        Assert.True(buckets.Select(Look).Distinct().Count() == buckets.Count, "jeder Eimer mit Inhalt sieht anders aus");
        Assert.True(Look(ItemIds.Bucket) != Look(ItemIds.BucketWater), "der leere Eimer ist leer");
        var liters = Liters.ToList();
        Assert.True(liters.Select(Look).Distinct().Count() == liters.Count, "jeder Liter sieht anders aus");
        // Mahlzeiten: Schüssel und Topf je Art anders, und anders als leer
        foreach (ushort first in new[] { ItemIds.BowlMeal0, ItemIds.PotMeal0 })
        {
            var meals = Enumerable.Range(0, 4).Select(i => (ushort)(first + i)).Append(first == ItemIds.BowlMeal0 ? ItemIds.Bowl : ItemIds.CookingPot).ToList();
            Assert.True(meals.Select(Look).Distinct().Count() == meals.Count, "Eintopf, Gemüse, Brei, Rührei und leer sehen verschieden aus");
        }
        // roh und gebrannt: Vorratsgefäß und alle Gefäße aus Ton
        foreach (var (raw, fired) in new[] { (ItemIds.RawBowl, ItemIds.Bowl), (ItemIds.RawCookingPot, ItemIds.CookingPot), (ItemIds.RawCrucible, ItemIds.Crucible), (ItemIds.RawCup, ItemIds.Cup),
                     (ItemIds.RawOilLamp, ItemIds.OilLampEmpty), (ItemIds.RawWashPan, ItemIds.WashPan) })
            Assert.True(Look(raw) != Look(fired) && Same(raw, fired), $"{ItemRegistry.Get(raw).Name}: dieselbe Form wie {ItemRegistry.Get(fired).Name}, aber anders gemalt");
        // Pfanne: leer, mit Sand, mit Kies
        Assert.True(Look(ItemIds.WashPan) != Look(ItemIds.WashPanSand) && Look(ItemIds.WashPanSand) != Look(ItemIds.WashPanGravel), "die Pfanne zeigt, was in ihr liegt");
        // Tiegel: leer und mit Metall
        Assert.True(Look(ItemIds.Crucible) != Look(ItemIds.CrucibleMolten), "der Tiegel zeigt das Metall");
    }

    // ---------------- Kacheln ----------------

    [Test]
    public static void NoVesselTileLooksLikeAnyOtherTileFromTheRuinChestsOn()
    {
        // global verlangt (RuinChestTests.TwelveBlocksWithTheirOwnLook): alle Kacheln ab den Ruinentruhen sind verschieden. Meine sind es auch gegen die Heilmittel und alle anderen Gruppen.
        string Picture(int tile)
        {
            var bytes = new byte[TextureAtlas.TileSize * TextureAtlas.TileSize * 4];
            int i = 0;
            for (int y = 0; y < TextureAtlas.TileSize; y++)
            for (int x = 0; x < TextureAtlas.TileSize; x++)
            {
                var p = TextureAtlas.PixelHi(tile, x, y);
                bytes[i++] = p.R; bytes[i++] = p.G; bytes[i++] = p.B; bytes[i++] = p.A;
            }
            return Convert.ToBase64String(bytes);
        }

        var owner = new Dictionary<string, int>();
        for (int tile = BlockRegistry.TileRuin0; tile < BlockRegistry.TileCount; tile++)
        {
            string picture = Picture(tile);
            bool mine = tile >= BlockRegistry.TileFormVessel0 && tile < BlockRegistry.TileFormVessel0 + VesselForms.Count;
            if (owner.TryGetValue(picture, out int other))
            {
                bool otherMine = other >= BlockRegistry.TileFormVessel0 && other < BlockRegistry.TileFormVessel0 + VesselForms.Count;
                Assert.True(!mine && !otherMine, $"Kachel {tile}{(mine ? $" (Gefäße Nr. {tile - BlockRegistry.TileFormVessel0})" : "")} sieht genauso aus wie Kachel {other}{(otherMine ? $" (Gefäße Nr. {other - BlockRegistry.TileFormVessel0})" : "")}");
            }
            else owner[picture] = tile;
        }
    }

    [Test]
    public static void VesselTilesArePaintedAndDistinct()
    {
        Assert.Equal(BlockRegistry.TileFormFood0 + BlockRegistry.FormFoodTiles, BlockRegistry.TileFormVessel0, "der Bereich der Gefäße folgt dem der Nahrung");
        Assert.True(VesselForms.Count <= BlockRegistry.FormVesselTiles, "nicht mehr Kacheln als reserviert");
        var seen = new HashSet<string>();
        for (int k = 0; k < VesselForms.Count; k++)
        {
            var rgba = TextureAtlas.BuildTileRgba(VesselForms.Tile(k));
            int solid = 0;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                Assert.True(!(rgba[i] == 255 && rgba[i + 1] == 0 && rgba[i + 2] == 255 && rgba[i + 3] == 255), $"Kachel {k}: Magenta");
                if (rgba[i + 3] >= 128) solid++;
            }
            Assert.Equal(32 * 32, solid, $"Kachel {k}: ganz gedeckt, nichts durchsichtig");
            Assert.True(seen.Add(Convert.ToBase64String(rgba)), $"Kachel {k}: zwei gleiche Bilder");
        }
        // alles, was die Formen benutzen: gemalt, nicht magenta, nicht durchsichtig (auch die Kacheln außerhalb des Bereichs: Ton, Holz, Sand, Kies, Schmelze, Zwirn, Eisen)
        foreach (var d in Items)
            foreach (int tile in TilesOf(d.Id))
            {
                var rgba = TextureAtlas.BuildTileRgba(tile);
                int clear = 0, magenta = 0;
                for (int i = 0; i < rgba.Length; i += 4)
                {
                    if (rgba[i + 3] < 128) clear++;
                    if (rgba[i] == 255 && rgba[i + 1] == 0 && rgba[i + 2] == 255 && rgba[i + 3] == 255) magenta++;
                }
                Assert.True(magenta == 0 && clear == 0, $"{d.Name}: Kachel {tile} ist {(magenta > 0 ? "magentafarben (nicht gemalt)" : "durchsichtig")}");
            }
    }

    [Test]
    public static void LiquidAndMealTilesHaveTheColourOfWhatTheyShow()
    {
        (int R, int G, int B) Avg(int k) => Average(VesselForms.Tile(k));
        var water = Avg(VesselForms.Water);
        Assert.True(water.B > water.R + 70 && water.B > water.G + 30, $"Wasser blau: {water}");
        var lime = Avg(VesselForms.Lime);
        Assert.True(lime.R > 215 && lime.G > 215 && lime.B > 200 && lime.B < lime.R + 2, $"Löschkalk weißgrau: {lime}");
        var milk = Avg(VesselForms.Milk);
        Assert.True(milk.R > 235 && milk.G > 232 && milk.B > 215 && Light(milk) > Light(lime), $"Milch cremeweiß und heller als Kalk: {milk}");
        var grape = Avg(VesselForms.GrapeJuice);
        Assert.True(grape.R > grape.G + 40 && grape.B > grape.G + 60, $"Traubensaft violett: {grape}");
        var berry = Avg(VesselForms.BerryJuice);
        Assert.True(berry.R > berry.G + 110 && berry.R > berry.B + 80, $"Beerensaft rot: {berry}");
        var pine = Avg(VesselForms.PineappleJuice);
        Assert.True(pine.R > 220 && pine.G > 170 && pine.B < pine.R - 120, $"Ananassaft gelb: {pine}");
        var grapeWine = Avg(VesselForms.GrapeWine);
        Assert.True(grapeWine.R > grapeWine.G + 90 && grapeWine.R > 120 && Light(grapeWine) < Light(berry), $"Traubenwein dunkelrot: {grapeWine}");
        var berryWine = Avg(VesselForms.BerryWine);
        Assert.True(berryWine.R > berryWine.G + 70 && berryWine.B > berryWine.G + 40, $"Beerenwein purpurn: {berryWine}");
        var pineWine = Avg(VesselForms.PineappleWine);
        Assert.True(pineWine.R > 210 && pineWine.G > 195 && pineWine.B < pineWine.R - 50 && Light(pineWine) > Light(pine) - 10, $"Ananaswein blassgelb: {pineWine}");
        var wort = Avg(VesselForms.Wort);
        Assert.True(wort.R > wort.G + 40 && wort.G > wort.B + 30, $"Würze braun: {wort}");
        var beer = Avg(VesselForms.Beer);
        Assert.True(beer.R > 215 && beer.G > 190 && beer.B > 130 && beer.R > beer.B + 20, $"Bier mit Schaum, cremig und hell: {beer}");
        var vodka = Avg(VesselForms.Vodka);
        Assert.True(vodka.B > vodka.R + 40 && vodka.B > 220 && Light(vodka) > 185, $"Wodka klar, ein Hauch Blau: {vodka}");
        var honey = Avg(VesselForms.Honey);
        Assert.True(honey.R > 190 && honey.G is > 110 and < 190 && honey.B < 90, $"Honig golden: {honey}");
        var mead = Avg(VesselForms.Mead);
        Assert.True(mead.R > 225 && mead.G is > 170 and < 215 && mead.B < 110 && Light(mead) > Light(honey), $"Met honiggelb, heller als Honig: {mead}");
        var tan = Avg(VesselForms.Tan);
        Assert.True(tan.R > tan.G + 40 && tan.G > tan.B + 20 && Light(tan) < 130, $"Gerbbrühe braun: {tan}");
        var honeyTincture = Avg(VesselForms.HoneyTincture);
        Assert.True(honeyTincture.R > 190 && honeyTincture.G is > 90 and < 150 && honeyTincture.B < 70, $"Honigtinktur orange: {honeyTincture}");

        // Säfte und Weine sind verschieden, Wein dunkler als Saft
        Assert.True(Light(grapeWine) < Light(grape) + 5 && Light(berryWine) < Light(berry) + 40, "Wein dunkler als Saft");

        // Mahlzeiten
        var meat = Avg(VesselForms.MeatStew);
        Assert.True(meat.R > meat.G + 30 && meat.G > meat.B + 15 && Light(meat) < 170, $"Fleischeintopf braun: {meat}");
        var veg = Avg(VesselForms.VegetableStew);
        Assert.True(veg.R > veg.B + 80 && veg.G > veg.B + 50 && Light(veg) > Light(meat), $"Gemüseeintopf golden und heller als Fleisch: {veg}");
        var porridge = Avg(VesselForms.Porridge);
        Assert.True(porridge.R > 200 && porridge.G > 180 && porridge.B > 120 && porridge.B < porridge.R - 40, $"Brei beige: {porridge}");
        var eggs = Avg(VesselForms.Eggs);
        Assert.True(eggs.R > 215 && eggs.G > 170 && eggs.B < 120, $"Rührei gelb: {eggs}");

        // das Innere leerer Gefäße ist dunkel, Ton roh bläulich-grau, gebrannt rötlich, Holz braun
        var raw = Avg(VesselForms.InsideRaw);
        var fired = Avg(VesselForms.InsideFired);
        var wood = Avg(VesselForms.InsideWood);
        Assert.True(Light(raw) < 130 && raw.B >= raw.R, $"roher Ton innen dunkel und kühl: {raw}");
        Assert.True(Light(fired) < 110 && fired.R > fired.B + 30, $"gebrannter Ton innen dunkel und warm: {fired}");
        Assert.True(Light(wood) < 100 && wood.R > wood.B + 25, $"Holz innen dunkel und braun: {wood}");
        // Eimerholz mit Reifen und heller Rand, Tiegelton
        var bucket = Avg(VesselForms.BucketWood);
        Assert.True(bucket.R > bucket.G && bucket.G > bucket.B + 20 && Light(bucket) > 100, $"Eimerholz braun: {bucket}");
        Assert.True(Light(Avg(VesselForms.BucketRim)) > Light(bucket), "der Rand ist heller als die Dauben");
        var crucible = Avg(VesselForms.CrucibleClay);
        Assert.True(Light(crucible) is > 70 and < 140 && crucible.R >= crucible.B, $"Tiegelton dunkel und rußig: {crucible}");
        // die Spiegel leuchten: hell genug, um in der Hand zu stehen
        foreach (var (k, name) in new[] { (VesselForms.Water, "Wasser"), (VesselForms.GrapeJuice, "Traubensaft"), (VesselForms.GrapeWine, "Traubenwein"), (VesselForms.BerryWine, "Beerenwein") })
            Assert.True(Light(Avg(k)) >= 60, $"{name}: nicht zu dunkel ({Light(Avg(k)):0})");
    }

    // ---------------- Becher ----------------

    [Test]
    public static void CupsAreTheHealingCupWithTheSurfaceOfTheirDrink()
    {
        var tea = Extent(ItemIds.Tincture); // der Becher Tee dampft, der Becher Tinktur hat nur ein Blatt auf dem Spiegel
        foreach (ushort id in Cups)
        {
            string name = ItemRegistry.Get(id).Name;
            var size = Extent(id).Size;
            Assert.True(size.W <= tea.Size.W + 0.05f && MathF.Abs(size.H - tea.Size.H) < 0.05f && MathF.Abs(size.D - tea.Size.D) < 0.05f, $"{name}: so groß wie der Becher der Heilmittel");
            var drink = Drinks.ByCup(id);
            bool raw = id == ItemIds.RawCup;
            int clay = raw ? BlockRegistry.TileClay : BlockRegistry.TileFiredClay;
            Assert.True(TilesOf(id).Contains(clay) && !TilesOf(id).Contains(raw ? BlockRegistry.TileFiredClay : BlockRegistry.TileClay), $"{name}: {(raw ? "roher grauer" : "gebrannter roter")} Ton");
            // der Spiegel: eine eigene Kachel je Getränk, mit Höhe, knapp unter dem Rand, mehr als halb so breit wie der Becher
            int top = drink is null
                ? VesselForms.Tile(raw ? VesselForms.InsideRaw : VesselForms.InsideFired)
                : VesselForms.DrinkSurface(drink);
            if (raw) continue; // ein rohes Stück ist genau das Werkstück, ohne dunklen Grund
            var liquidBoxes = Boxes(id).Where(b => b.Tile == top).ToList(); // eckig wie die Vorlage: ein Quader füllt die Öffnung
            Assert.Equal(1, liquidBoxes.Count, $"{name}: der Spiegel ist ein Quader");
            var liquid = liquidBoxes.MaxBy(b => b.X1 - b.X0)!;
            float liquidTop = liquidBoxes.Max(b => b.Y1);
            float rim = Boxes(id).Where(b => b.Tile == clay).Max(b => b.Y1);
            Assert.True(liquid.Y1 - liquid.Y0 >= 0.8f, $"{name}: der Spiegel hat Höhe ({liquid.Y1 - liquid.Y0:0.00} px)");
            if (drink is null) Assert.True(rim - liquidTop >= 1.4f, $"{name}: leer, der Boden liegt tief im Becher ({rim - liquidTop:0.00} px unter dem Rand)");
            else Assert.True(liquidTop < rim && rim - liquidTop <= 1.2f, $"{name}: der Spiegel liegt knapp unter dem Rand ({rim - liquidTop:0.00} px darunter)");
            var body = Boxes(id).Where(b => b.Tile == clay).MaxBy(b => b.X1 - b.X0)!;
            Assert.True(liquid.X1 - liquid.X0 > (body.X1 - body.X0) * 0.5f, $"{name}: der Spiegel ist zu schmal");
        }
        // Bier: Schaumkrone bis fast an den Rand; Wein, Saft, Wodka und Met stehen etwas tiefer
        float Gap(ushort id) => Boxes(id).Where(b => b.Tile == BlockRegistry.TileFiredClay).Max(b => b.Y1)
            - Boxes(id).Where(b => b.Tile == VesselForms.DrinkSurface(Drinks.ByCup(id)!)).Max(b => b.Y1);
        Assert.True(Gap(ItemIds.CupBeer) < Gap(ItemIds.CupVodka) - 0.3f, "Bier hat Schaum bis zum Rand");
    }

    [Test]
    public static void CupsAreSmallClayMugsWithAHandleAndMuchSmallerThanTheBucket()
    {
        var bucket = Extent(ItemIds.Bucket).Size;
        foreach (ushort id in Cups.Append(ItemIds.HerbTea).Append(ItemIds.Tincture).Append(ItemIds.HealingDraught))
        {
            string name = ItemRegistry.Get(id).Name;
            var boxes = id is ItemIds.HerbTea or ItemIds.Tincture or ItemIds.HealingDraught ? Models.HealingForm(id)! : Boxes(id);
            var clay = boxes.Where(b => b.Tile is BlockRegistry.TileFiredClay or BlockRegistry.TileClay).ToList();
            // eckig wie die Vorlage (4 × 4 × 5 Würfel, wie Schüssel und Topf in Vintage Story), in der Hand 1,6-mal so groß
            Assert.True(clay.All(b => b.RotY == 0), $"{name}: gerade Wände");
            var walls = clay.Where(b => b.X1 <= 8 + 2 * 1.6f + 0.15f).ToList();
            float rimWidth = walls.Max(b => b.X1) - walls.Min(b => b.X0), rimDepth = walls.Max(b => b.Z1) - walls.Min(b => b.Z0);
            Assert.True(MathF.Abs(rimWidth - 6.4f) < 0.15f && MathF.Abs(rimDepth - 6.4f) < 0.15f, $"{name}: 4 Würfel breit ({rimWidth:0.0} × {rimDepth:0.0})");
            float top = clay.Max(b => b.Y1), bottom = clay.Min(b => b.Y0);
            Assert.True(MathF.Abs(top - bottom - 8) < 0.15f, $"{name}: 5 Würfel hoch ({top - bottom:0.0})");
            Assert.True(walls.Count == clay.Count, $"{name}: ohne Henkel, so wie er geformt wurde");
            if (id == ItemIds.RawCup) continue; // roh ist er voller Ton, der Rand wird erst mit dem Brand fein
            // dünner Rand: Wände von höchstens einem Pixel
            Assert.True(walls.Where(b => b.Y1 > top - 0.2f).Min(b => MathF.Min(b.X1 - b.X0, b.Z1 - b.Z0)) <= 1, $"{name}: dünner Rand");
        }
        // deutlich kleiner als der Eimer
        foreach (ushort id in Cups)
        {
            var size = Extent(id).Size;
            Assert.True(size.H <= bucket.H * 0.85f && size.W <= bucket.W * 0.85f && size.D <= bucket.D * 0.8f, $"{ItemRegistry.Get(id).Name}: viel kleiner als der Eimer ({size.W:0.0} × {size.H:0.0} × {size.D:0.0} gegen {bucket.W:0.0} × {bucket.H:0.0} × {bucket.D:0.0})");
        }
        // ein Körper für beide Bechersorten: die Tonquader des Bechers Tinktur und des Bechers Saft sind dieselben (nur die Kachel des Spiegels und der Zierat über dem Spiegel unterscheiden sich)
        string Shape(IEnumerable<ModelBox> boxes) => string.Join(";", boxes.Where(b => b.Tile == BlockRegistry.TileFiredClay).Select(b => $"{b.X0:0.##},{b.Y0:0.##},{b.Z0:0.##},{b.X1:0.##},{b.Y1:0.##},{b.Z1:0.##},{b.RotY:0}"));
        Assert.Equal(Shape(Models.HealingForm(ItemIds.Tincture)!), Shape(Boxes(ItemIds.Cup)), "Heilbecher und Tonbecher teilen eine Grundform");
        Assert.Equal(Shape(Models.HealingForm(ItemIds.HerbTea)!), Shape(Boxes(ItemIds.CupBeer)), "Tee und Bier im selben Becher");
        Assert.Equal(Shape(Boxes(ItemIds.CupGrapeJuice)), Shape(Boxes(ItemIds.CupMead)), "alle Getränkebecher gleich gebaut");
    }

    // ---------------- Gussformen ----------------

    [Test]
    public static void MoldsAreSlabsWithTheToolCutIntoThem()
    {
        // Feld für Feld gegen die Vorlage: Wo das Werkstück höher ist, steht auch die Form höher
        foreach (var shape in Enum.GetValues<MoldShape>())
        foreach (ushort id in new[] { Metals.RawMold(shape), Metals.Mold(shape) })
        {
            string name = ItemRegistry.Get(id).Name;
            var boxes = Boxes(id);
            float TopAt(float x, float z) => boxes.Where(b => x > b.X0 && x < b.X1 && z > b.Z0 && z < b.Z1).Select(b => b.Y1).DefaultIfEmpty(0).Max();
            var (wide, deep, high, cells) = Workpieces.Single(Workpieces.Making(Metals.RawMold(shape)).First());
            float scale = MathF.Min(1.6f, 12f / Math.Max(wide, Math.Max(deep, high)));
            int holes = 0, walls = 0;
            for (int y = 0; y < deep; y++)
            for (int x = 0; x < wide; x++)
            {
                int filled = Enumerable.Range(0, high).Where(l => cells[(l * deep + y) * wide + x]).Select(l => l + 1).DefaultIfEmpty(0).Max();
                float top = TopAt(8 + (x + 0.5f - wide / 2f) * scale, 8 + (y + 0.5f - deep / 2f) * scale), want = filled == 0 ? 0 : 8 + (filled - high / 2f) * scale;
                Assert.True(MathF.Abs(top - want) < 0.3f, $"{name}: Feld {x}|{y} steht bis {top:0.00} statt {want:0.00}");
                if (filled < high) holes++;
                else walls++;
            }
            Assert.True(holes >= 10 && walls >= 20, $"{name}: Hohlraum und Wand ({holes} und {walls} Felder)");
            // roh grau, gebrannt rot; der Grund dunkel
            bool raw = Metals.IsRawMold(id);
            Assert.True(TilesOf(id).Contains(raw ? BlockRegistry.TileClay : BlockRegistry.TileFiredClay), $"{name}: {(raw ? "roher" : "gebrannter")} Ton");
            Assert.True(raw || TilesOf(id).Contains(VesselForms.Tile(VesselForms.InsideFired)), $"{name}: gebrannt dunkler Grund");
        }
    }

    // ---------------- Eimer, Liter und Mahlzeiten ----------------

    [Test]
    public static void BucketsShowTheirLiquidAndHaveRimHoopsAndHandle()
    {
        int wood = VesselForms.Tile(VesselForms.BucketWood), rimTile = VesselForms.Tile(VesselForms.BucketRim), twine = HealingParts.Tile(HealingParts.Twine);
        foreach (ushort id in Buckets)
        {
            string name = ItemRegistry.Get(id).Name;
            var tiles = TilesOf(id);
            Assert.True(tiles.Contains(wood) && tiles.Contains(rimTile) && tiles.Contains(twine), $"{name}: Dauben, Rand und Bügel aus Zwirn");
            var top = Boxes(id).Where(b => b.Tile != wood && b.Tile != twine && b.Tile != HealingParts.Tile(HealingParts.IronDark)).ToList();
            Assert.True(top.Count == 4 && top.Select(b => b.Tile).Distinct().Count() == 1, $"{name}: der Inhalt ist ein Achteck aus vier Quadern mit einer Kachel");
            float rim = Boxes(id).Where(b => b.Tile == wood).Max(b => b.Y1);
            Assert.True(rim - top.Max(b => b.Y1) is > 0.5f and < 2.5f, $"{name}: der Inhalt steht unter dem Rand ({rim - top.Max(b => b.Y1):0.0} px)");
            // der Bügel ragt über den Rand
            Assert.True(Boxes(id).Where(b => b.Tile == twine).Max(b => b.Y1) > rim + 2.5f, $"{name}: der Bügel steht über dem Rand");
            // die Flüssigkeit im Eimer ist die des Litern; nur Wasser ist in Gefäßen ruhig und ohne Glanzfleck, sonst sähe er aus wie Eis
            if (id != ItemIds.Bucket)
            {
                ushort liquid = Barrels.LiquidIn(id);
                if (liquid == ItemIds.WaterLiquid) Assert.Equal(Modern.Tile(ModernGroup.Ice, Icebox.TileWater), top[0].Tile, $"{name}: ruhiges Wasser");
                else Assert.True(liquid != 0 && TilesOf(liquid).Contains(top[0].Tile), $"{name}: derselbe Spiegel wie {ItemRegistry.Get(liquid).Name}");
            }
        }
        // die Reifen sitzen als Zeilen in der Kachel: zwei Bänder aus dunklem Eisen und die Fugen der Bretter
        var rgba = TextureAtlas.BuildTileRgba(wood);
        float Row(int y) { float s = 0; for (int x = 0; x < 32; x++) s += 0.3f * rgba[(y * 32 + x) * 4] + 0.59f * rgba[(y * 32 + x) * 4 + 1] + 0.11f * rgba[(y * 32 + x) * 4 + 2]; return s / 32; }
        Assert.True(Row(24) < 110 && Row(25) < 110 && Row(14) < 110 && Row(15) < 110, "Reifen unten und oben");
        Assert.True(Row(20) > 120 && Row(18) > 120 && Row(4) > 120, "dazwischen helles Holz");
    }

    [Test]
    public static void LitersAreDropsOfTheirLiquidAndMealsSteam()
    {
        foreach (ushort id in Liters)
        {
            string name = ItemRegistry.Get(id).Name;
            var tiles = TilesOf(id);
            Assert.Equal(1, tiles.Count, $"{name}: ganz aus einem Stoff");
            var (size, _, _) = Extent(id);
            Assert.True(size.H > size.W * 1.25f, $"{name}: ein Tropfen ist höher als breit ({size.W:0.0} × {size.H:0.0})");
            // unten breit, oben spitz: die Breite nimmt ab dem Bauch nach oben ab
            var layers = Boxes(id).GroupBy(b => MathF.Round(b.Y0)).OrderBy(g => g.Key).Select(g => g.Max(b => b.X1 - b.X0)).ToList();
            int belly = layers.IndexOf(layers.Max());
            Assert.True(belly >= 1 && belly <= layers.Count - 3, $"{name}: der Bauch sitzt unten, darüber wird er schmal");
            Assert.True(layers.Last() < layers[belly] * 0.4f, $"{name}: oben spitz");
        }
        // heiße Mahlzeiten dampfen (die weißen Fäden über dem Rand), leere Gefäße nicht
        int foil = HealingParts.Tile(HealingParts.Foil);
        for (int i = 0; i < 4; i++)
            foreach (ushort id in new[] { (ushort)(ItemIds.BowlMeal0 + i), (ushort)(ItemIds.PotMeal0 + i) })
                Assert.True(TilesOf(id).Contains(foil), $"{ItemRegistry.Get(id).Name}: dampft");
        foreach (ushort id in new[] { ItemIds.Bowl, ItemIds.CookingPot, ItemIds.RawBowl, ItemIds.RawCookingPot })
            Assert.True(!TilesOf(id).Contains(foil), $"{ItemRegistry.Get(id).Name}: leer, kein Dampf");
        // der Tiegel mit Metall glüht: seine Schmelze leuchtet selbst
        Assert.True(Models.TileGlows(BlockRegistry.TileOvMolten) && TilesOf(ItemIds.CrucibleMolten).Contains(BlockRegistry.TileOvMolten), "die Schmelze im Tiegel leuchtet");
        Assert.True(!TilesOf(ItemIds.Crucible).Contains(BlockRegistry.TileOvMolten), "der leere Tiegel nicht");
        // Pfanne: Sand und Kies sind ihre Blöcke
        Assert.True(TilesOf(ItemIds.WashPanSand).Contains(BlockRegistry.TileSand) && TilesOf(ItemIds.WashPanGravel).Contains(BlockRegistry.TileGravel), "Sand und Kies in der Pfanne");
        Assert.True(TilesOf(ItemIds.WashPan).Contains(BlockRegistry.TilePlanks) && TilesOf(ItemIds.RawWashPan).Contains(BlockRegistry.TileClay), "die Pfanne ist aus Holz, die ungebrannte aus Ton");
    }

    // ---------------- Hand ----------------

    /// <summary>
    /// Malt die Form so, wie die Hand sie beim Trinken zeigt (1600 × 900, Tiefenpuffer), und zählt die Bildpunkte, die man vom Spiegel (<paramref name="tile"/>) sieht, und alle des Gegenstands.
    /// </summary>
    private static (int Fill, int All) Painted(ushort id, int tile, UseStyle style, float progress, bool onOther)
    {
        const int w = 1600, h = 900;
        var mesh = Models.Item(id);
        int n = mesh.VertexCount;
        var sx = new float[n]; var sy = new float[n]; var inv = new float[n];
        for (int i = 0; i < n; i++)
        {
            var c = UseMotion.ItemPoint(style, progress, onOther, (mesh.Positions[i * 3], mesh.Positions[i * 3 + 1], mesh.Positions[i * 3 + 2]));
            var s = UseView.Project(c);
            sx[i] = s.X; sy[i] = s.Y; inv[i] = 1f / MathF.Max(0.01f, -c.Z);
        }
        var near = new float[w * h];
        var layer = new int[w * h];
        Array.Fill(layer, -1);
        for (int t = 0; t + 2 < mesh.Indices.Count; t += 3)
        {
            int a = mesh.Indices[t], b = mesh.Indices[t + 1], c = mesh.Indices[t + 2];
            float den = (sy[b] - sy[c]) * (sx[a] - sx[c]) + (sx[c] - sx[b]) * (sy[a] - sy[c]);
            if (MathF.Abs(den) < 1e-6f) continue;
            int x0 = Math.Max(0, (int)MathF.Floor(MathF.Min(sx[a], MathF.Min(sx[b], sx[c]))));
            int x1 = Math.Min(w - 1, (int)MathF.Ceiling(MathF.Max(sx[a], MathF.Max(sx[b], sx[c]))));
            int y0 = Math.Max(0, (int)MathF.Floor(MathF.Min(sy[a], MathF.Min(sy[b], sy[c]))));
            int y1 = Math.Min(h - 1, (int)MathF.Ceiling(MathF.Max(sy[a], MathF.Max(sy[b], sy[c]))));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float l0 = ((sy[b] - sy[c]) * (px - sx[c]) + (sx[c] - sx[b]) * (py - sy[c])) / den;
                float l1 = ((sy[c] - sy[a]) * (px - sx[c]) + (sx[a] - sx[c]) * (py - sy[c])) / den;
                float l2 = 1 - l0 - l1;
                if (l0 < 0 || l1 < 0 || l2 < 0) continue;
                float z = l0 * inv[a] + l1 * inv[b] + l2 * inv[c]; // 1 / Tiefe: je größer, desto näher
                int k = y * w + x;
                if (layer[k] >= 0 && z <= near[k]) continue;
                near[k] = z;
                layer[k] = (int)mesh.Layers[a];
            }
        }
        int fill = 0, all = 0;
        foreach (int l in layer)
        {
            if (l < 0) continue;
            all++;
            if (l == tile) fill++;
        }
        return (fill, all);
    }

    /// <summary>Wo die Form im Bild (1600 × 900) liegt: links, oben, rechts, unten.</summary>
    private static (float X0, float Y0, float X1, float Y1) SolidOnScreen(ushort id, UseStyle style, float progress, bool onOther)
    {
        var mesh = Models.Item(id);
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < mesh.VertexCount; i++)
        {
            var s = UseView.Project(UseMotion.ItemPoint(style, progress, onOther, (mesh.Positions[i * 3], mesh.Positions[i * 3 + 1], mesh.Positions[i * 3 + 2])));
            x0 = MathF.Min(x0, s.X); x1 = MathF.Max(x1, s.X);
            y0 = MathF.Min(y0, s.Y); y1 = MathF.Max(y1, s.Y);
        }
        return (x0, y0, x1, y1);
    }

    [Test]
    public static void DrinkCupsShowTheirSurfaceWhileDrinking()
    {
        // wie bei Tee, Tinktur und Trank (HealingUiTests): im Bild ganz zu sehen, nicht breiter als ein Zehntel, und der Spiegel ist in jeder Phase mit mindestens 12 % und 1800 Bildpunkten zu sehen (der Tee misst 14 % und 2300)
        foreach (var drink in Drinks.All.Where(d => d.Cup != 0))
        {
            ushort id = drink.Cup;
            int tile = VesselForms.DrinkSurface(drink);
            foreach (bool onOther in new[] { false, true })
            for (int i = 0; i <= 10; i++)
            {
                float p = i / 10f;
                string at = $"{drink.Name} ({UseStyle.Sip}{(onOther ? ", bei anderem" : "")}) bei {p:0.00}";
                var (x0, y0, x1, y1) = SolidOnScreen(id, UseStyle.Sip, p, onOther);
                Assert.True(x0 >= 200 && x1 <= 1400 && y0 >= 900 * 0.40f && y1 <= 900 * 0.84f, $"{at}: nicht im Blick ({x0:0}–{x1:0}, {y0:0}–{y1:0})");
                Assert.True(x1 - x0 <= 1600 * 0.10f, $"{at}: der Becher ist breiter als ein Zehntel des Bildes ({x1 - x0:0} Punkte)");
                Assert.True(y1 - y0 <= 900 * 0.40f, $"{at}: höher als zwei Fünftel des Bildes");
                var (fill, all) = Painted(id, tile, UseStyle.Sip, p, onOther);
                Assert.True(all > 3000, $"{at}: der Gegenstand ist kaum im Bild ({all} Punkte)");
                Assert.True(fill >= 1800 && fill >= all * 0.12f, $"{at}: vom Spiegel sind nur {fill} von {all} Bildpunkten zu sehen");
            }
        }
        // Getränke und Eintöpfe in der Schüssel werden wie Tee zum Mund geführt: ihre Öffnung blickt schräg zur Kamera
        foreach (var drink in Drinks.All.Where(d => d.Cup != 0))
            Assert.Equal(UseStyle.Sip, UseMotion.HandStyleOf(ItemRegistry.Get(drink.Cup)), $"{drink.Name}: wird getrunken");
        for (int i = 0; i < 4; i++)
            Assert.Equal(UseStyle.Sip, UseMotion.HandStyleOf(ItemRegistry.Get((ushort)(ItemIds.BowlMeal0 + i))), $"{ItemRegistry.Get((ushort)(ItemIds.BowlMeal0 + i)).Name}: wird zum Mund geführt");
        Assert.True(UseMotion.HandStyleOf(ItemRegistry.Get(ItemIds.WoundSalve)) == UseStyle.Smear && UseMotion.HandStyleOf(ItemRegistry.Get(ItemIds.HerbTea)) == UseStyle.Sip, "die Heilmittel bleiben, wie sie waren");
    }

    [Test]
    public static void BowlsOfStewShowTheirContentsWhenLiftedToTheMouth()
    {
        for (int k = 0; k < 4; k++)
        {
            ushort id = (ushort)(ItemIds.BowlMeal0 + k);
            int tile = VesselForms.Tile(VesselForms.MeatStew + k);
            foreach (bool onOther in new[] { false, true })
            for (int i = 0; i <= 10; i++)
            {
                float p = i / 10f;
                string at = $"{ItemRegistry.Get(id).Name} ({(onOther ? "bei anderem" : "selbst")}) bei {p:0.00}";
                var (x0, y0, x1, y1) = SolidOnScreen(id, UseStyle.Sip, p, onOther);
                Assert.True(x0 >= 200 && x1 <= 1400 && y0 >= 900 * 0.40f && y1 <= 900 * 0.84f, $"{at}: nicht im Blick ({x0:0}–{x1:0}, {y0:0}–{y1:0})");
                Assert.True(x1 - x0 <= 1600 * 0.15f, $"{at}: die Schüssel ist breiter als 15 % des Bildes ({x1 - x0:0} Punkte)");
                var (fill, all) = Painted(id, tile, UseStyle.Sip, p, onOther);
                Assert.True(all > 3000, $"{at}: der Gegenstand ist kaum im Bild ({all} Punkte)");
                Assert.True(fill >= 3300 && fill >= all * 0.28f, // vorher 40 %: Die Schüssel ist jetzt wie in Vintage Story schmaler und hat dickere Wände
                     $"{at}: vom Inhalt sind nur {fill} von {all} Bildpunkten zu sehen");
            }
        }
    }
}
