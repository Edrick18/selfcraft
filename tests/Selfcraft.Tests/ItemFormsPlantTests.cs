using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Pflanzen, Samen und lose Dinge als richtige Körper statt ausgestanzter Bilder (<c>Models.FormsPlant*.cs</c>, Kacheln in <c>TextureAtlas.FormsPlant.cs</c>): Blumen mit Stängeln
/// und Blüten, Farn, Gebüsch, Gras, Pilze, Blätter, Kristalle, Setzlinge, Kürbisranken, Samen als Säckchen mit Körnern, gemeißelte Stücke, lose Brocken und die Maschinenteile
/// (Achse, Räder, Rotoren, Zahnräder). Jeder hat eine Form aus Quadern in seinem Stoff, liegt im Block, ist von allen Seiten zu sehen und flimmert nicht.
/// </summary>
public static class ItemFormsPlantTests
{
    private static IReadOnlyList<ushort> Ids => _ids ??= [.. Models.PlantFormIds.Where(id => !MoreCuts.IsCut(id))]; // die weiteren gemeißelten Fassungen (Paket Handcraft) gibt es nur in der Welt
    private static IReadOnlyList<ushort>? _ids;

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static IReadOnlyList<ModelBox> Form(ushort id) => Models.ItemForm(id)!;

    /// <summary>Alle Kacheln, die ein Quader der Form benutzt (Seiten, Stirn, Deckel).</summary>
    private static HashSet<int> TilesOf(ushort id)
    {
        var tiles = new HashSet<int>();
        foreach (var b in Form(id))
        {
            tiles.Add(b.Tile);
            if (b.EndTile >= 0) tiles.Add(b.EndTile);
            if (b.TopTile >= 0) tiles.Add(b.TopTile);
        }
        return tiles;
    }

    private static bool Has(ushort id, int part) => TilesOf(id).Contains(PlantParts.Tile(part));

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

    private static (int R, int G, int B) PartAverage(int part) => Average(PlantParts.Tile(part));

    private static int Solid(int tile)
    {
        var rgba = TextureAtlas.BuildTileRgba(tile);
        int solid = 0;
        for (int i = 3; i < rgba.Length; i += 4)
            if (rgba[i] >= 128) solid++;
        return solid;
    }

    private static string Outline(ushort id, bool withTiles) =>
        string.Join(";", Form(id).Select(b => $"{b.X0:0.#},{b.Y0:0.#},{b.Z0:0.#},{b.X1:0.#},{b.Y1:0.#},{b.Z1:0.#},{b.RotX:0},{b.RotY:0},{b.RotZ:0}{(withTiles ? $",{b.Tile},{b.EndTile},{b.TopTile},{b.Du:0.00},{b.Dv:0.00}" : "")}").Order());

    // ---------------- ein kleiner Rasterer: wie viel von der Form man aus einer Richtung sieht ----------------

    private static readonly Dictionary<int, byte[]> TileCache = new();

    private static byte[] Texture(int tile) => TileCache.TryGetValue(tile, out var t) ? t : TileCache[tile] = TextureAtlas.BuildTileRgba(tile);

    /// <summary>
    /// Zahl der Bildpunkte, die die Form aus der Richtung (Drehung, Neigung in Grad) deckt, bei <paramref name="size"/> mal <paramref name="size"/> Bildpunkten und einem Block
    /// von 0,9 Bildbreiten: nur Vorderseiten (wie im Spiel), durchsichtige Bildpunkte der Kacheln zählen nicht.
    /// </summary>
    private static int Coverage(MeshData m, float yawDeg, float pitchDeg, int size = 64)
    {
        var covered = new bool[size * size];
        float yaw = yawDeg * MathF.PI / 180, pitch = pitchDeg * MathF.PI / 180;
        float cy = MathF.Cos(yaw), sy = MathF.Sin(yaw), cp = MathF.Cos(pitch), sp = MathF.Sin(pitch);
        int n = m.VertexCount;
        var sx = new float[n]; var sY = new float[n];
        for (int i = 0; i < n; i++)
        {
            float x = m.Positions[i * 3], y = m.Positions[i * 3 + 1], z = m.Positions[i * 3 + 2];
            float x1 = x * cy + z * sy, z1 = -x * sy + z * cy;
            float y2 = y * cp - z1 * sp;
            sx[i] = size / 2f + x1 * size * 0.9f;
            sY[i] = size / 2f - y2 * size * 0.9f;
        }
        for (int t = 0; t < m.Indices.Count; t += 3)
        {
            int a = m.Indices[t], b = m.Indices[t + 1], c = m.Indices[t + 2];
            float area = (sx[b] - sx[a]) * (sY[c] - sY[a]) - (sx[c] - sx[a]) * (sY[b] - sY[a]);
            if (area <= 0) continue; // Rückseite (im Uhrzeigersinn ist vorn)
            int x0 = Math.Max(0, (int)MathF.Floor(MathF.Min(sx[a], MathF.Min(sx[b], sx[c])))), x1 = Math.Min(size - 1, (int)MathF.Ceiling(MathF.Max(sx[a], MathF.Max(sx[b], sx[c]))));
            int y0 = Math.Max(0, (int)MathF.Floor(MathF.Min(sY[a], MathF.Min(sY[b], sY[c])))), y1 = Math.Min(size - 1, (int)MathF.Ceiling(MathF.Max(sY[a], MathF.Max(sY[b], sY[c]))));
            var tex = Texture((int)m.Layers[a]);
            for (int py = y0; py <= y1; py++)
            for (int px = x0; px <= x1; px++)
            {
                float fx = px + 0.5f, fy = py + 0.5f;
                float w0 = ((sx[b] - fx) * (sY[c] - fy) - (sx[c] - fx) * (sY[b] - fy)) / area;
                float w1 = ((sx[c] - fx) * (sY[a] - fy) - (sx[a] - fx) * (sY[c] - fy)) / area;
                float w2 = 1 - w0 - w1;
                if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                float u = w0 * m.Uvs[a * 2] + w1 * m.Uvs[b * 2] + w2 * m.Uvs[c * 2];
                float v = w0 * m.Uvs[a * 2 + 1] + w1 * m.Uvs[b * 2 + 1] + w2 * m.Uvs[c * 2 + 1];
                int tx = ((int)MathF.Floor(u * 32) % 32 + 32) % 32, ty = ((int)MathF.Floor(v * 32) % 32 + 32) % 32;
                if (tex[(ty * 32 + tx) * 4 + 3] >= 128) covered[py * size + px] = true;
            }
        }
        return covered.Count(c => c);
    }

    // ---------------- Liste und Formen ----------------

    [Test]
    public static void EveryPlantItemHasABodyNotAFlatPicture()
    {
        Assert.Equal(Ids.Count, Ids.Distinct().Count(), "jede Kennung steht nur einmal in der Liste");
        Assert.True(Ids.Count >= 90, $"die ganze Gruppe ist da ({Ids.Count} Gegenstände)");
        foreach (var id in Ids)
        {
            Assert.True(ItemRegistry.Exists(id), $"{id}: gibt es als Gegenstand");
            string name = Name(id);
            var boxes = Models.ItemForm(id);
            Assert.True(boxes is { Count: >= 4 }, $"{name}: Quader");
            Assert.True(boxes!.Count <= 40, $"{name}: höchstens vierzig Quader ({boxes.Count})");
            var m = Models.Item(id);
            Assert.True(!m.IsEmpty, $"{name}: Form nicht leer");
            int triangles = m.Indices.Count / 3;
            Assert.True(triangles >= 12, $"{name}: mehr als ein Quader ({triangles} Dreiecke)");
            // das Netz sind genau die Quader, kein Bild darüber
            Assert.Equal(boxes.Sum(b => b.Cross ? 8 : 24 - 4 * System.Numerics.BitOperations.PopCount((uint)b.Hide)), m.VertexCount, $"{name}: das Netz ist der Körper");
            Assert.True(Models.HasForm(id), $"{name}: HasForm");
            Assert.True(!Models.IsExtruded(id), $"{name}: wird nicht mehr ausgestanzt");
            Assert.True(Models.Tool(id) is null && Models.Shield(id) is null && Models.HealingForm(id) is null, $"{name}: kein Werkzeug, Schild oder Heilmittel");
            Assert.Equal(ItemLook.Flat, Models.LookOf(id), $"{name}: ItemLook (Hand und Boden rechnen damit) bleibt flach");
        }
    }

    [Test]
    public static void TheListCoversTheWholeGroup()
    {
        var ids = Ids.ToHashSet();
        // alle Samen der Feldfrüchte (die Ananaskrone gehört zur Nahrung)
        foreach (var crop in Farming.Crops.Where(c => c.Seed != ItemIds.PineappleSeeds))
            Assert.True(ids.Contains(crop.Seed) || Selfcraft.Core.Content.ContentPacks.Owner(crop.Seed) is not null && Models.ItemForm(crop.Seed) is not null || Selfcraft.Core.Content.DyeingIds.IsItem(crop.Seed) && Models.ItemForm(crop.Seed) is { Count: >= 8 }, $"{Name(crop.Seed)}: Samen mit Form"); // die der Färbepflanzen liegen auf Papier (Paket Dyeing)
        foreach (ushort id in new[] { ItemIds.OakSeed, ItemIds.CassavaSeeds })
            Assert.True(ids.Contains(id), $"{Name(id)}: mit Form");
        // Blumen, Pilze, Kristalle, Ranken, Setzlinge
        for (int i = 0; i < BlockIds.FlowerKinds; i++) Assert.True(ids.Contains((ushort)(BlockIds.Flower0 + i)), $"Blume {i}");
        foreach (var d in BlockRegistry.All)
        {
            // der Konstruktionsblock lässt sich meißeln, ist aber kein gemeißeltes Stück: seine Form ist der Rahmen. Liegende Stämme gibt es nur in der Welt, auch die mit Kerben
            if (Mushrooms.Of(d.Id) is { } shroom && shroom.Id == d.Id || BlockIds.IsCrystal(d.Id) || Pumpkins.IsVine(d.Id) || Chiseled.Is(d.Id) && d.Id != BlockIds.Construct && LaidLogs.LogOf(d.Id) == 0 && !ShroomLogs.Is(d.Id) || BlockRegistry.IsLoose(d.Id))
                Assert.True(ids.Contains(d.Id) || MoreCrystals.Is(d.Id) && !Models.IsExtruded(d.Id) || Selfcraft.Core.Content.ContentPacks.Owner(d.Id) is not null && Models.ItemForm(d.Id) is not null, $"{d.Name}: mit Form");
        }
        foreach (ushort id in new[] { BlockIds.Fern, BlockIds.Shrub, BlockIds.BigLeaf, BlockIds.Bromeliad, BlockIds.Vine, BlockIds.TallGrass, BlockIds.TallGrassCut,
                     BlockIds.BerryBush, BlockIds.BerryBushRipe, BlockIds.Sapling, BlockIds.TreeSeedling,
                     BlockIds.Axle, BlockIds.WaterWheel, BlockIds.Windmill, BlockIds.WindmillLarge, BlockIds.AngledGear, BlockIds.LargeGear })
            Assert.True(ids.Contains(id), $"{Name(id)}: mit Form");
        foreach (ushort id in BerryItems.Cuttings) Assert.True(ids.Contains(id), $"{Name(id)}: mit Form");
        // alle gemeißelten Stücke: 18 im ersten Bereich und 16 im zweiten
        Assert.Equal(Chiseled.Materials.Length - LaidLogs.Blocks.Length - MoreCuts.Materials.Length, Ids.Count(Chiseled.Is), "ein gemeißeltes Stück je Material");
    }

    [Test]
    public static void FormsLieInsideTheBlockAreCenteredAndHaveSensibleSize()
    {
        foreach (var id in Ids)
        {
            var (size, box) = Extent(id);
            string at = $"{Name(id)}: {size.W:0.0} × {size.H:0.0} × {size.D:0.0} px";
            const float eps = 1e-4f;
            Assert.True(box.X0 >= -0.5f - eps && box.X1 <= 0.5f + eps && box.Y0 >= -0.5f - eps && box.Y1 <= 0.5f + eps && box.Z0 >= -0.5f - eps && box.Z1 <= 0.5f + eps,
                $"{Name(id)}: liegt im Block (−0,5 bis 0,5), ist aber {box}");
            // um die Mitte gebaut, sonst taumelt es am Boden und sitzt schief in der Hand; flache Blätter nur in der Höhe (ihre Kachel hängt an der Lage in X und Z)
            Assert.True(MathF.Abs((box.X0 + box.X1) / 2) < 0.05f && MathF.Abs((box.Y0 + box.Y1) / 2) < 0.11f && MathF.Abs((box.Z0 + box.Z1) / 2) < 0.07f,
                $"{Name(id)}: nicht um die Mitte gebaut ({(box.X0 + box.X1) / 2:0.000}, {(box.Y0 + box.Y1) / 2:0.000}, {(box.Z0 + box.Z1) / 2:0.000})");
            // am Boden etwa 0,4 Blöcke groß: längste Kante 6 bis 14,6 Pixel, und dicker als das ausgestanzte Bild von früher (ein Pixel)
            float longest = MathF.Max(size.W, MathF.Max(size.H, size.D)), thinnest = MathF.Min(size.W, MathF.Min(size.H, size.D));
            Assert.True(longest >= 6 && longest <= 14.6f, $"{at}: längste Kante 6 bis 14,6");
            Assert.True(thinnest >= 2.5f, $"{at}: nicht dünner als zweieinhalb Pixel");
        }
        // Familien: Blumen sind höher als breit, Kristallgruppen stehen, die Ranken liegen flach, die Achse ist lang
        foreach (ushort id in Enumerable.Range(BlockIds.Flower0, BlockIds.FlowerKinds).Select(i => (ushort)i))
            Assert.True(Extent(id).Size.H >= 10.5f, $"{Name(id)}: hoch gewachsen");
        for (int i = 0; i < 5; i++)
            Assert.True(Extent((ushort)(BlockIds.PumpkinVine0 + i)).Size.H < 6, $"Kürbisranke {i}: liegt flach am Boden");
        Assert.True(Extent(BlockIds.Axle).Size.W > 2.5f * Extent(BlockIds.Axle).Size.H, "Achse: lang und dünn");
        Assert.True(Extent(BlockIds.Quartz).Size.H > Extent(BlockIds.QuartzHanging).Size.H + 2, "stehende Kristallgruppe größer als die hängende");
        Assert.True(Extent(BlockIds.Amethyst).Size.H > Extent(BlockIds.AmethystHanging).Size.H + 2, "stehende Amethystgruppe größer als die hängende");
    }

    [Test]
    public static void FormsAreSeenFromEverySide()
    {
        // von acht Richtungen und von oben deckt jede Form genug Bildpunkte: nichts ist aus einer Richtung nur eine Kante (sie dreht sich am Boden)
        (float Yaw, float Pitch)[] views = [(0, 25), (45, 25), (90, 25), (135, 25), (180, 25), (225, 25), (270, 25), (315, 25), (0, 70)];
        foreach (var id in Ids)
        {
            var m = Models.Item(id);
            var counts = views.Select(v => Coverage(m, v.Yaw, v.Pitch)).ToList();
            int min = counts.Min(), max = counts.Max();
            Assert.True(min >= 160, $"{Name(id)}: aus einer Richtung nur {min} Bildpunkte (von {max})");
            Assert.True(min * 4 >= max || max < 900, $"{Name(id)}: aus einer Richtung viel weniger zu sehen als aus der besten ({min} gegen {max})");
        }
    }

    [Test]
    public static void FormsAreAllDifferentAndEachItemKeepsItsOwnLook()
    {
        var seen = new Dictionary<string, string>();
        foreach (var id in Ids)
            Assert.True(seen.TryAdd(Outline(id, true), Name(id)), $"{Name(id)}: dieselbe Form und dieselben Kacheln wie {(seen.TryGetValue(Outline(id, true), out var other) ? other : "?")}");
        // auch ohne die Kacheln gibt es viele verschiedene Körper: die Familien sind eigene Formen, nur Sorten gleichen sich in der Gestalt (Samen, Erze, gemeißelte Stücke)
        int shapes = Ids.Select(id => Outline(id, false)).Distinct().Count();
        Assert.True(shapes >= 38, $"mindestens achtunddreißig verschiedene Körper ({shapes})");
        // die Sorten unterscheiden sich in der Kachel: jedes gemeißelte Stück zeigt sein Material, jedes Säckchen seine Körner
        var chiseled = Ids.Where(Chiseled.Is).ToList();
        Assert.Equal(chiseled.Count, chiseled.Select(id => string.Join(",", TilesOf(id).Order())).Distinct().Count(), "gemeißelte Stücke: je Material eigene Kacheln");
        Assert.Equal(16, Models.PlantFormIds.Count(id => Farming.PlantedBy(id) is not null && id != ItemIds.CassavaSeeds && id != ItemIds.PineappleSeeds), "sechzehn Sorten Samen im Säckchen");
    }

    [Test]
    public static void FormsFlickerNotAndHaveNoDegenerateBoxes()
    {
        foreach (var id in Ids)
        {
            var m = Models.Item(id);
            var labels = Enumerable.Range(0, m.VertexCount / 4).Select(q => $"#{q / 6}").ToList();
            var hits = FlickerTests.Pairs(m, labels).ToList();
            Assert.True(hits.Count == 0, $"{Name(id)}: flimmernde Flächen: {(hits.Count > 0 ? hits[0] : "")}");
            // jeder Quader hat Ausdehnung in allen drei Richtungen, mindestens 0,4 Pixel (dünner flimmert)
            foreach (var b in Form(id))
                Assert.True(b.X1 - b.X0 >= 0.39f && b.Y1 - b.Y0 >= 0.39f && b.Z1 - b.Z0 >= 0.39f, $"{Name(id)}: ein Quader dünner als 0,4 Pixel: {b}");
        }
    }

    // ---------------- Kacheln ----------------

    [Test]
    public static void PartTilesAreRegisteredPaintedAndDistinct()
    {
        Assert.True(PlantParts.Count <= BlockRegistry.FormPlantTiles, $"{PlantParts.Count} Kacheln passen in den Bereich ({BlockRegistry.FormPlantTiles})");
        Assert.Equal(BlockRegistry.TileFormArmor0 + BlockRegistry.FormArmorTiles, BlockRegistry.TileFormPlant0, "der Bereich der Pflanzen folgt dem der Rüstung");
        Assert.Equal(BlockRegistry.TileFormPlant0 + PlantParts.Count - 1, PlantParts.Tile(PlantParts.Clear), "die durchsichtige Kachel ist die letzte");
        var seen = new HashSet<string>();
        for (int k = 0; k < PlantParts.Count; k++)
        {
            int tile = PlantParts.Tile(k);
            var rgba = TextureAtlas.BuildTileRgba(tile);
            for (int i = 0; i < rgba.Length; i += 4)
                Assert.True(!(rgba[i] == 255 && rgba[i + 1] == 0 && rgba[i + 2] == 255 && rgba[i + 3] == 255), $"Kachel {k}: Magenta (nicht gemalt)");
            int solid = Solid(tile);
            if (k == PlantParts.Clear) { Assert.Equal(0, solid, "die Randkachel ist ganz durchsichtig"); continue; }
            bool leaf = k is PlantParts.Frond or PlantParts.BigLeaf or PlantParts.BromLeaf or PlantParts.PumpkinLeaves or PlantParts.PumpkinLeavesDry;
            Assert.True(solid > (leaf ? 60 : 900), $"Kachel {k}: zu leer ({solid} Bildpunkte)");
            Assert.True(seen.Add(Convert.ToBase64String(rgba)), $"Kachel {k}: zwei gleiche Bilder");
        }
        // jede Kachel, die eine Form benutzt, liegt im Atlas und ist da (nicht magenta, nicht ganz leer)
        var used = new HashSet<int>();
        foreach (var id in Ids) used.UnionWith(TilesOf(id));
        foreach (int tile in used)
        {
            Assert.True(tile >= 0 && tile < BlockRegistry.TileCount, $"Kachel {tile}: im Atlas");
            var rgba = TextureAtlas.BuildTileRgba(tile);
            bool magenta = true, any = false;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                if (!(rgba[i] == 255 && rgba[i + 1] == 0 && rgba[i + 2] == 255 && rgba[i + 3] == 255)) magenta = false;
                if (rgba[i + 3] >= 128) any = true;
            }
            Assert.True(!magenta, $"Kachel {tile}: Magenta");
            Assert.True(any || tile == PlantParts.Tile(PlantParts.Clear), $"Kachel {tile}: ganz durchsichtig");
        }
        // alle Kacheln dieser Gruppe werden benutzt; die der beiden alten Pilze sind frei, seit sie eigene haben (ShroomParts)
        for (int k = 0; k < PlantParts.Count; k++)
            if (k is not (PlantParts.CapBrown or PlantParts.CapRed or PlantParts.CapRedDots or PlantParts.Gills)) Assert.True(used.Contains(PlantParts.Tile(k)), $"Kachel {k} wird von keiner Form benutzt");
    }

    [Test]
    public static void LeavesHaveTransparentEdgesAndSolidSurfaces()
    {
        // Blätter: breite Flächen oben und unten mit dem Umriss in der Kachel, schmale Ränder ganz durchsichtig; sonst ist keine Kachel dieser Gruppe durchsichtig
        foreach (int part in new[] { PlantParts.Frond, PlantParts.BigLeaf, PlantParts.BromLeaf, PlantParts.PumpkinLeaves, PlantParts.PumpkinLeavesDry })
        {
            var rgba = TextureAtlas.BuildTileRgba(PlantParts.Tile(part));
            Assert.True(rgba[3] < 128, $"Blatt {part}: die Ecke der Kachel ist durchsichtig");
            int solid = Solid(PlantParts.Tile(part));
            Assert.True(solid < 32 * 32 * 0.6, $"Blatt {part}: hat einen Umriss ({solid} von 1024 Bildpunkten gedeckt)");
        }
        for (int part = 0; part < PlantParts.Clear; part++)
        {
            bool leaf = part is PlantParts.Frond or PlantParts.BigLeaf or PlantParts.BromLeaf or PlantParts.PumpkinLeaves or PlantParts.PumpkinLeavesDry;
            if (!leaf) Assert.True(Solid(PlantParts.Tile(part)) == 1024, $"Kachel {part}: deckend (nur Blätter haben einen durchsichtigen Rand)");
        }
        int clear = PlantParts.Tile(PlantParts.Clear);
        foreach (var (id, part) in new (ushort, int)[] { (BlockIds.Fern, PlantParts.Frond), (BlockIds.BigLeaf, PlantParts.BigLeaf), (BlockIds.Bromeliad, PlantParts.BromLeaf),
                     ((ushort)(BlockIds.PumpkinVine0 + 2), PlantParts.PumpkinLeaves), ((ushort)(BlockIds.PumpkinVine0 + 4), PlantParts.PumpkinLeavesDry) })
        {
            var plates = Form(id).Where(b => b.TopTile == PlantParts.Tile(part)).ToList();
            Assert.True(plates.Count >= 1, $"{Name(id)}: hat Blätter");
            foreach (var p in plates)
            {
                Assert.True(p.Tile == clear, $"{Name(id)}: die Ränder des Blatts sind durchsichtig");
                Assert.True(p.Y1 - p.Y0 is >= 0.39f and <= 0.6f, $"{Name(id)}: das Blatt ist ein flaches Plättchen ({p.Y1 - p.Y0:0.00} px dick)");
            }
        }
        Assert.Equal(7, Form(BlockIds.Fern).Count(b => b.TopTile == PlantParts.Tile(PlantParts.Frond)), "Farn: sieben Wedel");
        Assert.Equal(8, Form(BlockIds.Bromeliad).Count(b => b.TopTile == PlantParts.Tile(PlantParts.BromLeaf)), "Bromelie: acht Blätter");
        Assert.Equal(3, Form(BlockIds.BigLeaf).Count(b => b.TopTile == PlantParts.Tile(PlantParts.BigLeaf)), "Großblatt: drei Blätter");
        // die Wedel eines Farns zeigen nach allen Seiten und steigen verschieden steil an
        var fronds = Form(BlockIds.Fern).Where(b => b.TopTile == PlantParts.Tile(PlantParts.Frond)).ToList();
        Assert.True(fronds.Select(b => (int)b.RotY).Distinct().Count() == 7 && fronds.Select(b => (int)b.RotX).Distinct().Count() >= 5, "Farn: Wedel in verschiedene Richtungen und Steilheiten");
    }

    [Test]
    public static void MaterialColoursLookLikeTheirMaterial()
    {
        var red = PartAverage(PlantParts.PetalRed);
        Assert.True(red.R > 190 && red.G < 90 && red.B < 90, $"Mohn rot: {red}");
        var blue = PartAverage(PlantParts.PetalBlue);
        Assert.True(blue.B > 190 && blue.R < 110, $"Kornblume blau: {blue}");
        var white = PartAverage(PlantParts.PetalWhite);
        Assert.True(white.R > 220 && white.G > 220 && white.B > 205, $"Margerite weiß: {white}");
        var yellow = PartAverage(PlantParts.PetalYellow);
        Assert.True(yellow.R > 220 && yellow.G > 170 && yellow.B < 100, $"Hahnenfuß gelb: {yellow}");
        var grass = PartAverage(PlantParts.Grass);
        Assert.True(grass.G > grass.R + 25 && grass.G > grass.B + 60, $"Halm grün: {grass}");
        var foliage = PartAverage(PlantParts.Foliage);
        Assert.True(foliage.G > foliage.R + 30 && foliage.G > foliage.B + 40, $"Laub grün: {foliage}");
        Assert.True(PartAverage(PlantParts.FoliageLight).G > foliage.G + 12, "das Laub des Beerenstrauchs ist heller");
        var bolete = PartAverage(PlantParts.CapBrown);
        Assert.True(bolete.R > bolete.G + 25 && bolete.G > bolete.B + 20 && bolete.R is > 110 and < 200, $"Steinpilz braun: {bolete}");
        var agaric = PartAverage(PlantParts.CapRedDots);
        Assert.True(agaric.R > 190 && agaric.G < 120 && agaric.B < 110, $"Fliegenpilz rot: {agaric}");
        var stalk = PartAverage(PlantParts.Stalk);
        Assert.True(stalk.R > 210 && stalk.G > 200 && stalk.B > 170 && stalk.R >= stalk.B + 20, $"Stiel cremeweiß: {stalk}");
        var berry = PartAverage(PlantParts.Berry);
        Assert.True(berry.R > berry.G + 100 && berry.R > 150, $"Beere rot: {berry}");
        var sack = PartAverage(PlantParts.Sack);
        Assert.True(sack.R > sack.G && sack.G > sack.B + 30, $"Sackleinen braungelb: {sack}");
        var acorn = PartAverage(PlantParts.Acorn);
        Assert.True(acorn.R > acorn.G && acorn.G > acorn.B + 40, $"Eichel braun: {acorn}");
        var copper = PartAverage(PlantParts.NuggetCopper);
        Assert.True(copper.R > copper.G + 8 && copper.G > copper.B + 20 && copper.R > 115, $"Kupferkies matt messinggelb: {copper}");
        var tin = PartAverage(PlantParts.NuggetTin);
        Assert.True(tin.R < 130 && tin.R >= tin.B && tin.R - tin.B < 40, $"Zinnstein dunkelbraungrau: {tin}");
        var iron = PartAverage(PlantParts.NuggetIron);
        Assert.True(iron.R > iron.G + 25 && iron.R > iron.B + 30 && iron.R < 190, $"Eisenerz rostrot: {iron}");
        var flint = PartAverage(PlantParts.Flint);
        Assert.True(flint.R < 140 && flint.B >= flint.R - 5 && Math.Abs(flint.R - flint.G) < 20, $"Feuerstein dunkelgrau: {flint}");
        // Samen: jede Sorte eine eigene, deutlich andere Farbe
        var colours = Enumerable.Range(0, PlantParts.SeedKinds).Select(k => PartAverage(PlantParts.Seed0 + k)).ToList();
        for (int i = 0; i < colours.Count; i++)
        for (int j = i + 1; j < colours.Count; j++)
        {
            int d = Math.Abs(colours[i].R - colours[j].R) + Math.Abs(colours[i].G - colours[j].G) + Math.Abs(colours[i].B - colours[j].B);
            Assert.True(d >= 24, $"Samen {Name(Models.PlantFormIds.First(id => Farming.PlantedBy(id) is not null && id != ItemIds.CassavaSeeds && id != ItemIds.PineappleSeeds && Seed(id) == i))} und {j}: Farben zu ähnlich ({d})");
        }
        Assert.True(PartAverage(PlantParts.Seed0 + 3).R < 70 && PartAverage(PlantParts.Seed0 + 11).R < 90, "Zwiebel- und Sonnenblumensamen sind dunkel");
        var wheat = PartAverage(PlantParts.Seed0);
        Assert.True(wheat.R > 150 && wheat.G > 100 && wheat.R > wheat.B + 90 && wheat.R > wheat.G + 25, $"Dinkel goldgelb: {wheat}");
    }

    /// <summary>Welche Sorte (0 bis 15) ein Säckchen zeigt: aus der Kachel der Körner.</summary>
    private static int Seed(ushort id) => TilesOf(id).Where(t => t >= PlantParts.Tile(PlantParts.Seed0) && t < PlantParts.Tile(PlantParts.Seed0 + PlantParts.SeedKinds)).Select(t => t - PlantParts.Tile(PlantParts.Seed0)).DefaultIfEmpty(-1).Single();

    // ---------------- Familien ----------------

    [Test]
    public static void FlowersHaveStemsPetalsAndLeaves()
    {
        (ushort Id, int Petal, int Centre)[] flowers =
        [
            (BlockIds.Flower0, PlantParts.PetalRed, PlantParts.CenterDark), (BlockIds.Flower0 + 1, PlantParts.PetalBlue, PlantParts.CenterDark),
            (BlockIds.Flower0 + 2, PlantParts.PetalWhite, PlantParts.CenterGold), (BlockIds.Flower0 + 3, PlantParts.PetalYellow, PlantParts.CenterGold),
        ];
        foreach (var (id, petal, centre) in flowers)
        {
            var boxes = Form(id);
            Assert.True(Has(id, petal) && Has(id, centre) && Has(id, PlantParts.Grass), $"{Name(id)}: Blütenblätter, Mitte und Blätter");
            Assert.True(boxes.Any(b => b.Tile == HealingParts.Tile(HealingParts.Stem)), $"{Name(id)}: Stängel");
            var stems = boxes.Where(b => b.Tile == HealingParts.Tile(HealingParts.Stem) && b.Y1 - b.Y0 > 5).ToList();
            Assert.True(stems.Count >= 3, $"{Name(id)}: drei Stängel aus einer Wurzel ({stems.Count})");
            Assert.True(stems.Any(b => b.RotX > 5) && stems.Any(b => b.RotX == 0), $"{Name(id)}: ein Stängel steht gerade, die anderen sind geneigt");
            Assert.True(boxes.Count(b => b.Tile == PlantParts.Tile(petal)) >= 6, $"{Name(id)}: viele Blütenblätter");
        }
        // Lavendel und Schafgarbe sind die Pflanzen mit den Kacheln der Kräuter, aber ohne Zwirn (die Heilkräuter sind gebunden)
        Assert.True(TilesOf(BlockIds.Flower0 + 4).Contains(HealingParts.Tile(HealingParts.LavenderBud)) && !TilesOf(BlockIds.Flower0 + 4).Contains(HealingParts.Tile(HealingParts.Twine)), "Lavendel: violette Ähren, ungebunden");
        Assert.True(TilesOf(BlockIds.Flower0 + 5).Contains(HealingParts.Tile(HealingParts.YarrowHead)) && !TilesOf(BlockIds.Flower0 + 5).Contains(HealingParts.Tile(HealingParts.Twine)), "Schafgarbe: Dolden, ungebunden");
        string Healing(ushort id) => string.Join(";", Models.HealingForm(id)!.Select(b => $"{b.X0:0.#},{b.Y0:0.#},{b.Z0:0.#},{b.X1:0.#},{b.Y1:0.#},{b.Z1:0.#},{b.RotX:0},{b.RotY:0},{b.RotZ:0}").Order());
        Assert.True(Outline(BlockIds.Flower0 + 4, false) != Healing(ItemIds.HerbLavender) && Outline(BlockIds.Flower0 + 5, false) != Healing(ItemIds.HerbYarrow), "Lavendel und Schafgarbe: eigene Formen, nicht die der Heilkräuter");
    }

    [Test]
    public static void MushroomsShowTheirOwnCap()
    {
        foreach (var kind in Mushrooms.All)
        {
            var boxes = Form(kind.Id);
            var look = ShroomLooks.Of(kind);
            int cap = ShroomParts.Cap(kind);
            var caps = boxes.Where(b => b.Tile == cap || b.TopTile == cap).ToList();
            Assert.True(caps.Count >= 5, $"{kind.Name}: der Hut besteht aus Stufen oder Lappen ({caps.Count})");
            foreach (var stalk in Enum.GetValues<ShroomStalk>().Where(s => s != ShroomStalk.None))
                Assert.Equal(look.Stalk == stalk || look.Cup && stalk == ShroomStalk.White, boxes.Any(b => b.Tile == ShroomParts.Stalk(stalk)), $"{kind.Name}: sein Stiel und kein anderer ({stalk})");
            foreach (var under in Enum.GetValues<ShroomUnder>().Where(u => u != ShroomUnder.None))
                Assert.Equal(look.Under == under, boxes.Any(b => b.Tile == ShroomParts.Under(under)), $"{kind.Name}: seine Unterseite und keine andere ({under})");
            foreach (var bit in Enum.GetValues<ShroomBit>().Where(b => b != ShroomBit.None))
                Assert.Equal(look.Bit == bit, boxes.Any(b => b.Tile == ShroomParts.Bit(bit)), $"{kind.Name}: Warzen und Tropfen nur, wo sie hingehören ({bit})");
            Assert.True(boxes.All(b => ShroomParts.IsTile(b.Tile)), $"{kind.Name}: nur eigene Kacheln");
        }
    }

    [Test]
    public static void CrystalsAreGroupsOfPointsOnRock()
    {
        foreach (var (id, tile, small) in new (ushort, int, bool)[]
        {
            (BlockIds.Quartz, BlockRegistry.TileCrystalQuartz, false), (BlockIds.QuartzHanging, BlockRegistry.TileCrystalQuartz, true),
            (BlockIds.Amethyst, BlockRegistry.TileCrystalAmethyst, false), (BlockIds.AmethystHanging, BlockRegistry.TileCrystalAmethyst, true),
        })
        {
            var boxes = Form(id);
            var crystals = boxes.Where(b => b.Tile == tile).ToList();
            Assert.True(TilesOf(id).Contains(BlockRegistry.TileStone), $"{Name(id)}: steht auf Gestein");
            Assert.True(!TilesOf(id).Contains(tile == BlockRegistry.TileCrystalQuartz ? BlockRegistry.TileCrystalAmethyst : BlockRegistry.TileCrystalQuartz), $"{Name(id)}: nur seine Kristallsorte");
            Assert.Equal(small ? 8 : 12, crystals.Count, $"{Name(id)}: {(small ? 4 : 6)} Säulen mit Spitze");
            // jede Säule hat eine schmalere Spitze obendrauf, die längste steht fast gerade, die anderen sind geneigt
            var shafts = crystals.Where((b, i) => i % 2 == 0).ToList();
            var tips = crystals.Where((b, i) => i % 2 == 1).ToList();
            for (int i = 0; i < shafts.Count; i++)
                Assert.True(tips[i].X1 - tips[i].X0 < shafts[i].X1 - shafts[i].X0 - 0.5f && Math.Abs(tips[i].Y0 - shafts[i].Y1) < 0.01f, $"{Name(id)}: Spitze {i} sitzt schmaler auf der Säule");
            var longest = shafts.MaxBy(b => b.Y1 - b.Y0);
            Assert.True(longest.RotX < 8 && shafts.Count(b => b.RotX > 15) >= shafts.Count - 2, $"{Name(id)}: die mittlere Säule steht gerade, die anderen sind geneigt");
        }
    }

    [Test]
    public static void SeedsAreSacksWithTheirOwnGrains()
    {
        int sack = PlantParts.Tile(PlantParts.Sack);
        var seedIds = Ids.Where(id => Farming.PlantedBy(id) is not null && id != ItemIds.CassavaSeeds && id != ItemIds.PineappleSeeds).ToList();
        Assert.Equal(16, seedIds.Count, "sechzehn Sorten Samen");
        var kinds = new HashSet<int>();
        foreach (var id in seedIds)
        {
            int kind = Seed(id);
            Assert.True(kind >= 0 && kinds.Add(kind), $"{Name(id)}: eigene Körnerkachel");
            var boxes = Form(id);
            Assert.True(TilesOf(id).Contains(sack), $"{Name(id)}: ein Säckchen aus Sackleinen");
            int grains = PlantParts.Tile(PlantParts.Seed0 + kind);
            Assert.True(boxes.Count(b => b.Tile == grains) >= 8, $"{Name(id)}: Körnerhaufen und lose Körner");
            // das Säckchen ist zugebunden, die Körner liegen davor am Boden
            Assert.True(TilesOf(id).Contains(BlockRegistry.TileToolLeather), $"{Name(id)}: zugebunden");
            float front = boxes.Where(b => b.Tile == sack).Max(b => b.Z1);
            Assert.True(boxes.Count(b => b.Tile == grains && b.Z1 > front + 1) >= 6, $"{Name(id)}: Körner vor dem Säckchen");
            Assert.True(boxes.Count(b => b.Tile == grains && b.Y1 - b.Y0 < 1) >= 5, $"{Name(id)}: ein paar Körner liegen daneben");
        }
        // Eicheln und Stecklinge haben ihre eigenen Stoffe
        Assert.True(Has(ItemIds.OakSeed, PlantParts.Acorn) && Has(ItemIds.OakSeed, PlantParts.AcornCap), "Eichensamen: Nuss und Hütchen");
        Assert.True(Form(ItemIds.OakSeed).Select(b => (b.Ox, b.Oy, b.Oz)).Distinct().Count() == 1, "Eichensamen: eine einzelne Eichel, alles um dieselbe Mitte");
        Assert.True(Has(ItemIds.CassavaSeeds, PlantParts.Cassava) && TilesOf(ItemIds.CassavaSeeds).Contains(HealingParts.Tile(HealingParts.Twine)), "Maniokstecklinge: Holz, mit Zwirn gebunden");
        Assert.True(Form(ItemIds.CassavaSeeds).Count(b => b.Tile == PlantParts.Tile(PlantParts.Cassava)) == 4, "Maniokstecklinge: vier Stücke");
    }

    [Test]
    public static void ChiseledPiecesKeepTheirMaterialAndAreCarved()
    {
        foreach (var id in Ids.Where(Chiseled.Is))
        {
            var def = BlockRegistry.Get(Chiseled.MaterialOf(id));
            var tiles = TilesOf(id);
            Assert.True(tiles.Contains(def.TileSide) && tiles.Contains(def.TileTop), $"{Name(id)}: Kacheln seines Materials ({BlockRegistry.Get(Chiseled.MaterialOf(id)).Name})");
            Assert.Equal(def.TileTop != def.TileSide ? 2 : 1, tiles.Count, $"{Name(id)}: nur die Kacheln des Materials");
            var boxes = Form(id);
            Assert.Equal(8, boxes.Count, $"{Name(id)}: sechs Stücke Würfel und zwei Splitter");
            // der Würfel ist 9 Pixel groß, aber nicht ganz: Rinne und Stufe sind herausgeschlagen
            var body = boxes.Take(6).ToList();
            float volume = body.Sum(b => (b.X1 - b.X0) * (b.Y1 - b.Y0) * (b.Z1 - b.Z0));
            Assert.True(volume < 9 * 9 * 9 - 30 && volume > 9 * 9 * 9 * 0.7f, $"{Name(id)}: ein Würfel mit herausgeschlagenen Ecken (Rauminhalt {volume:0} von 729)");
            Assert.True(body.Max(b => b.X1) - body.Min(b => b.X0) is > 8.9f and < 9.1f && body.Max(b => b.Y1) - body.Min(b => b.Y0) is > 8.9f and < 9.1f, $"{Name(id)}: neun Pixel breit und hoch");
            Assert.True(boxes.Skip(6).All(b => b.X1 - b.X0 < 2 && b.Y1 - b.Y0 < 2), $"{Name(id)}: zwei kleine Splitter daneben");
        }
        // das Holz bleibt Holz: Stämme zeigen Rinde und Jahresringe, Bretter ihre Fugen; Ziegel bleiben Ziegel
        Assert.True(TilesOf(Chiseled.Of(BlockIds.Log)).Contains(BlockRegistry.TileLogSide), "Eichenstamm (gemeißelt): Rinde");
        Assert.True(TilesOf(Chiseled.Of(BlockIds.Planks)).Contains(BlockRegistry.TilePlanks), "Eichenbretter (gemeißelt): Bretter");
        Assert.True(TilesOf(Chiseled.Of(BlockIds.Stone)).Contains(BlockRegistry.TileStone), "Stein (gemeißelt): Stein");
    }

    [Test]
    public static void LooseThingsAreLumpsOfTheirStuff()
    {
        Assert.True(TilesOf(BlockIds.LooseStones).SetEquals([BlockRegistry.TileStone]), "Lose Steine: aus Stein");
        Assert.True(Form(BlockIds.LooseStones).Count == 5 && Form(BlockIds.LooseStones).Select(b => (int)b.RotY).Distinct().Count() >= 4, "Lose Steine: fünf Brocken, gegeneinander verdreht");
        foreach (var (id, part) in new[] { (BlockIds.LooseCopper, PlantParts.NuggetCopper), (BlockIds.LooseTin, PlantParts.NuggetTin), (BlockIds.LooseIron, PlantParts.NuggetIron) })
        {
            Assert.True(TilesOf(id).SetEquals([PlantParts.Tile(part)]), $"{Name(id)}: aus seinem Erz");
            Assert.True(Form(id).Count(b => b.Y1 - b.Y0 > 2.7f) >= 3, $"{Name(id)}: ein grober Brocken aus mehreren Stücken");
        }
        Assert.True(TilesOf(BlockIds.LooseFlint).SetEquals([PlantParts.Tile(PlantParts.Flint)]), "Loser Feuerstein: aus Feuerstein");
        Assert.True(Form(BlockIds.LooseFlint).Count >= 5 && Form(BlockIds.LooseFlint).Any(b => b.Y1 - b.Y0 < 1.2f), "Loser Feuerstein: Knollen und flache Abschläge");
        Assert.True(TilesOf(BlockIds.LooseSticks).SetEquals([BlockRegistry.TileLogSide, BlockRegistry.TileLogTop]), "Lose Stöcke: Rinde und Schnittflächen");
        Assert.True(Form(BlockIds.LooseSticks).Count == 6 && Form(BlockIds.LooseSticks).Select(b => b.RotY).Distinct().Count() >= 5, "Lose Stöcke: sechs, kreuz und quer");
        // Brocken liegen: breiter als hoch
        foreach (ushort id in new[] { BlockIds.LooseStones, BlockIds.LooseCopper, BlockIds.LooseTin, BlockIds.LooseIron, BlockIds.LooseFlint, BlockIds.LooseSticks })
            Assert.True(Extent(id).Size.W > Extent(id).Size.H, $"{Name(id)}: liegt am Boden");
    }

    [Test]
    public static void MachinePartsLookLikeTheirParts()
    {
        int timber = BlockRegistry.TileRotorTimber, iron = BlockRegistry.TileRotorWrought, cloth = BlockRegistry.TileSailCloth, planks = BlockRegistry.TilePlanks;
        // Achse: Eichenholz mit Eisenmuffen, quer
        Assert.True(TilesOf(BlockIds.Axle).SetEquals([BlockRegistry.TileAxle, BlockRegistry.TileLogTop, iron]) && Form(BlockIds.Axle).Count(b => b.Tile == iron) == 3, "Achse: Welle mit drei Eisenmuffen");
        // Wasserradnabe: rund (so hoch wie breit), die Achse steht vorn und hinten heraus, Eichenholz mit Eisenreifen
        var wheel = Extent(BlockIds.WaterWheel).Size;
        Assert.True(Math.Abs(wheel.W - wheel.H) < 0.5f && wheel.D > wheel.W, $"Nabe: rund mit Achse ({wheel.W:0.0} × {wheel.H:0.0} × {wheel.D:0.0})");
        Assert.True(TilesOf(BlockIds.WaterWheel).Contains(timber) && TilesOf(BlockIds.WaterWheel).Contains(BlockRegistry.TileRotorTimberUp) && TilesOf(BlockIds.WaterWheel).Contains(iron), "Nabe: Eichenholz mit Eisen");
        // Windrotoren: vier Ruten mit Segeltuch, das angestellt ist; der große hat Eisenruten
        foreach (ushort id in new[] { BlockIds.Windmill, BlockIds.WindmillLarge })
        {
            var sails = Form(id).Where(b => b.Tile == cloth).ToList();
            Assert.Equal(4, sails.Count, $"{Name(id)}: vier Segel");
            Assert.True(sails.All(b => Math.Abs(b.RotY) > 10) && sails.Select(b => b.RotZ).Distinct().Count() == 4, $"{Name(id)}: die Segel sind angestellt und zeigen in vier Richtungen");
            var size = Extent(id).Size;
            Assert.True(Math.Abs(size.W - size.H) < 0.6f && size.D < size.W * 0.8f, $"{Name(id)}: Rad in der X-Y-Ebene ({size.W:0.0} × {size.H:0.0} × {size.D:0.0})");
        }
        Assert.True(Form(BlockIds.WindmillLarge).Count(b => b.Tile == iron) > Form(BlockIds.Windmill).Count(b => b.Tile == iron), "der große Windrotor hat mehr Eisen");
        Assert.True(Form(BlockIds.Windmill).Count(b => b.Tile == BlockRegistry.TileRotorTimberUp) == 4 && Form(BlockIds.WindmillLarge).Count(b => b.Tile == BlockRegistry.TileRotorTimberUp) == 0, "Ruten aus Holz beim kleinen, aus Eisen beim großen");
        Assert.True(Extent(BlockIds.WindmillLarge).Size.W > Extent(BlockIds.Windmill).Size.W, "der große Windrotor ist größer");
        // Zahnräder: Eichenbretter, Zähne rundum
        Assert.True(TilesOf(BlockIds.AngledGear).Contains(planks) && TilesOf(BlockIds.LargeGear).Contains(planks), "Zahnräder aus Eichenbrettern");
        Assert.Equal(16, Form(BlockIds.AngledGear).Count(b => b.Tile == planks && (b.Y1 - b.Y0 > 1.5f) && (b.RotX != 0 || b.RotZ != 0) && b.Y1 > 3.5f + 8), "Winkelgetriebe: zweimal acht Zähne");
        Assert.True(Form(BlockIds.AngledGear).Count(b => b.RotZ != 0) >= 9 && Form(BlockIds.AngledGear).Count(b => b.RotX != 0) >= 9, "Winkelgetriebe: ein Rad in der X-Y-, eines in der Y-Z-Ebene");
        Assert.Equal(12, Form(BlockIds.LargeGear).Count(b => b.Tile == planks && b.Z1 - b.Z0 < 2.2f && b.RotY != 0 || b.Tile == planks && b.Z1 - b.Z0 < 2.2f && b.X1 - b.X0 < 2), "Großes Zahnrad: zwölf Zähne");
        var gear = Extent(BlockIds.LargeGear).Size;
        Assert.True(gear.H < gear.W * 0.95f && Math.Abs(gear.W - gear.D) < 0.5f, $"Großes Zahnrad: liegt waagerecht, die Welle steht senkrecht durch ({gear.W:0.0} × {gear.H:0.0} × {gear.D:0.0})");
        Assert.True(Form(BlockIds.LargeGear).Any(b => b.Tile == BlockRegistry.TileAxle && b.Y1 - b.Y0 > 10), "Großes Zahnrad: senkrechte Welle");
    }

    [Test]
    public static void PumpkinVinesGrowBloomAndWither()
    {
        int green = PlantParts.Tile(PlantParts.PumpkinLeaves), dry = PlantParts.Tile(PlantParts.PumpkinLeavesDry);
        var leaves = Enumerable.Range(0, 5).Select(i => Form((ushort)(BlockIds.PumpkinVine0 + i)).Count(b => b.TopTile == green || b.TopTile == dry)).ToList();
        Assert.True(leaves[0] < leaves[1] && leaves[1] < leaves[2] && leaves[2] == leaves[3] && leaves[4] == 3, $"die Ranke bekommt Blätter, bis sie ausgewachsen ist ({string.Join(", ", leaves)})");
        var widths = Enumerable.Range(0, 3).Select(i => Extent((ushort)(BlockIds.PumpkinVine0 + i)).Size.W).ToList();
        Assert.True(widths[0] < widths[1] && widths[1] <= widths[2], "und länger");
        Assert.True(Has(BlockIds.PumpkinVine0 + 3, PlantParts.PetalYellow) && !Has(BlockIds.PumpkinVine0 + 2, PlantParts.PetalYellow), "nur die blühende trägt eine gelbe Blüte");
        Assert.True(Has(BlockIds.PumpkinVine0 + 4, PlantParts.DryStem) && Form(BlockIds.PumpkinVine0 + 4).Any(b => b.TopTile == dry) && !Form(BlockIds.PumpkinVine0 + 4).Any(b => b.TopTile == green), "die verwelkte: dürrer Trieb und braune Blätter");
        Assert.True(Form(BlockIds.PumpkinVine0 + 4).Where(b => b.TopTile == dry).All(b => Math.Abs(b.RotX) >= 15), "die welken Blätter hängen schlaff");
        Assert.True(Form(BlockIds.PumpkinVine0 + 2).Where(b => b.TopTile == green).All(b => Math.Abs(b.RotX) < 15), "die grünen Blätter stehen");
    }

    [Test]
    public static void BushesGrassAndSaplingsAreBuiltFromTheirOwnStuff()
    {
        Assert.True(TilesOf(BlockIds.Shrub).Contains(PlantParts.Tile(PlantParts.Foliage)) && !Has(BlockIds.Shrub, PlantParts.Berry), "Gebüsch: dunkles Laub ohne Beeren");
        Assert.True(Has(BlockIds.BerryBush, PlantParts.FoliageLight) && !Has(BlockIds.BerryBush, PlantParts.Berry), "Beerenstrauch: helleres Laub, noch ohne Beeren");
        Assert.True(Has(BlockIds.BerryBushRipe, PlantParts.Berry) && Form(BlockIds.BerryBushRipe).Count(b => b.Tile == PlantParts.Tile(PlantParts.Berry)) >= 8, "Beerenstrauch mit Beeren: reife rote Beeren");
        Assert.True(Form(BlockIds.Shrub).Count(b => b.Tile == PlantParts.Tile(PlantParts.Foliage)) >= 8 && Form(BlockIds.Shrub).Select(b => (int)b.RotY).Distinct().Count() >= 6, "Gebüsch: ein Haufen gegeneinander verdrehter Laubwürfel");
        var grass = Form(BlockIds.TallGrass);
        Assert.True(grass.Count(b => b.Tile == PlantParts.Tile(PlantParts.Grass)) >= 20 && grass.Select(b => (int)b.RotY).Distinct().Count() >= 10, "Hohes Gras: viele Halme nach allen Seiten");
        Assert.True(grass.Where(b => b.Y1 - b.Y0 > 4).Max(b => b.Y1) - 2 >= 8, "Hohes Gras: die Halme sind hoch");
        var cut = Form(BlockIds.TallGrassCut);
        Assert.True(cut.Any(b => b.Tile == BlockRegistry.TileDirt) && cut.Count(b => b.TopTile == PlantParts.Tile(PlantParts.Stalk)) >= 8, "Geschnittenes Gras: Rasenstück mit hellen Schnittflächen der Stoppeln");
        Assert.True(Extent(BlockIds.TallGrassCut).Size.H < Extent(BlockIds.TallGrass).Size.H - 4, "Geschnittenes Gras ist viel niedriger als hohes");
        Assert.True(TilesOf(BlockIds.Sapling).Contains(BlockRegistry.TileLeaves) && TilesOf(BlockIds.Sapling).Contains(BlockRegistry.TileLogSide) && TilesOf(BlockIds.Sapling).Contains(BlockRegistry.TileDirt), "Eichensetzling: Krone, Stamm, Rasenstück");
        Assert.True(Form(BlockIds.Sapling).Count(b => b.Tile == BlockRegistry.TileLeaves) >= 5, "Eichensetzling: Krone aus Laubwürfeln");
        Assert.True(Has(BlockIds.TreeSeedling, PlantParts.Acorn) && Has(BlockIds.TreeSeedling, PlantParts.FoliageLight) && TilesOf(BlockIds.TreeSeedling).Contains(BlockRegistry.TileDirt), "Gepflanzter Eichensamen: Eichel, Keim mit Blättern, Rasenstück");
        Assert.True(!Form(BlockIds.TreeSeedling).Any(b => b.Tile == PlantParts.Tile(PlantParts.AcornCap) && b.X1 - b.X0 > 2), "Gepflanzter Eichensamen: die Schale ist aufgeplatzt (ohne Hütchen)");
        Assert.True(Extent(BlockIds.Sapling).Size.H > Extent(BlockIds.TreeSeedling).Size.H + 2, "der Setzling ist größer als der Keim");
        Assert.True(Has(BlockIds.Vine, PlantParts.FoliageLight) && Extent(BlockIds.Vine).Size.H > 12 && Extent(BlockIds.Vine).Size.W < 6, "Liane: ein langer, schmaler Strang mit Blättern");
    }

    // ---------------- Welt-Zustände, die nie Gegenstände sind ----------------

    [Test]
    public static void WorldStatesWithoutAFormNeverBecomeItems()
    {
        // Diese Kennungen aus der Liste der ausgestanzten Gegenstände haben keine Form, weil sie nie als Gegenstand in ein Inventar oder auf den Boden kommen: Wachstumsstufen,
        // Wasser, Radzustände, Richtungen von Achsen und Getrieben, Wandfackeln, Werkstück und Abgestelltes. Hier steht der Beleg: nicht in der Gegenstandsliste und nie das Ergebnis eines Abbauens.
        var omitted = new List<ushort> { BlockIds.Water, BlockIds.DeadCrop, BlockIds.AxleY, BlockIds.AxleZ, BlockIds.WorkSpot, BlockIds.GroundStorage, BlockIds.TorchBurnedOut };
        foreach (var d in BlockRegistry.All)
        {
            if (d.Render == RenderKind.Liquid) omitted.Add(d.Id);
            else if (Farming.CropOf(d.Id) is not null) omitted.Add(d.Id);
            else if (Rotors.Is(d.Id) && d.Id != Rotors.ItemOf(d.Id)) omitted.Add(d.Id);
            else if (PowerNet.IsGear(d.Id) && d.Id != BlockIds.AngledGear) omitted.Add(d.Id);
            else if (Lamps.IsWallTorch(d.Id)) omitted.Add(d.Id);
        }
        Assert.True(omitted.Count > 150, $"viele Kennungen ohne Form ({omitted.Count})");
        var listed = ItemCatalog.Listed.Select(d => d.Id).ToHashSet();
        var tools = ItemRegistry.All.Where(d => d.Tool is not null).Select(d => d.Tool!).GroupBy(t => (t.Kind, t.Tier)).Select(g => g.First()).Cast<ToolInfo?>().Prepend(null).ToList();
        var dropped = new HashSet<ushort>();
        var rng = new Random(7);
        foreach (var d in BlockRegistry.All)
        {
            if (d.Drop != BlockIds.Air) dropped.Add(d.Drop);
            foreach (var tool in tools)
                for (int i = 0; i < 4; i++)
                    foreach (var s in BlockDrops.Roll(d.Id, tool, rng)) dropped.Add(s.Id);
        }
        foreach (var id in omitted)
        {
            Assert.True(!Ids.Contains(id), $"{id}: steht nicht in der Liste der Formen");
            Assert.True(!listed.Contains(id), $"{BlockRegistry.Get(id).Name} ({id}): steht in der Gegenstandsliste, braucht also eine Form");
            Assert.True(!dropped.Contains(id), $"{BlockRegistry.Get(id).Name} ({id}): fällt beim Abbauen eines Blocks, braucht also eine Form");
        }
        // die Maschinenteile, die man wirklich bekommt, haben dagegen alle eine Form
        foreach (ushort id in new[] { BlockIds.Axle, BlockIds.WaterWheel, BlockIds.Windmill, BlockIds.WindmillLarge, BlockIds.AngledGear, BlockIds.LargeGear })
            Assert.True(listed.Contains(id) && dropped.Contains(id) && Ids.Contains(id), $"{Name(id)}: ein Gegenstand, den man bekommt, mit Form");
    }
}
