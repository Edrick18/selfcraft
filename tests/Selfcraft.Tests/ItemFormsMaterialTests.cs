using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Gruppe „Rohstoffe, Metalle und Werkzeugteile“ (<c>Models.FormsMaterial*.cs</c>, Kacheln in <c>TextureAtlas.FormsMaterial.cs</c>): Barren, Bleche, Draht, Erze, Kohlen,
/// Kristalle, Pulver, Ziegel, Ton, Fell, Leder, Fasern, Segel, Klingen und Köpfe, Pfeilspitzen, Schmiedestücke, Karren und Bandverbinder haben jeder eine Form aus Quadern statt eines
/// ausgestanzten Bildes, liegen im Block, sind nach ihrem Stoff gemalt (die Metalle wie ihre Werkzeuge) und flimmern nicht.
/// </summary>
public static class ItemFormsMaterialTests
{
    private static IReadOnlyList<ushort> Ids => Models.MaterialFormIds;

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static int Part(int k) => MaterialFormParts.Tile(k);

    /// <summary>Alle Kacheln, die ein Quader der Form benutzt (Seiten, Stirn, Deckel).</summary>
    private static HashSet<int> TilesOf(ushort id)
    {
        var tiles = new HashSet<int>();
        foreach (var b in Models.ItemForm(id)!)
        {
            tiles.Add(b.Tile);
            if (b.EndTile >= 0) tiles.Add(b.EndTile);
            if (b.TopTile >= 0) tiles.Add(b.TopTile);
        }
        return tiles;
    }

    /// <summary>Ausdehnung in Pixeln (Breite, Höhe, Tiefe) und Grenzen des Netzes in Blöcken.</summary>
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

    private static (int R, int G, int B) Average(ushort id, int part) => Average(Part(part));

    /// <summary>
    /// Wie viele Bildpunkte eines Rasters (<c>n</c> × <c>n</c> über einen Block) das Netz von der gewählten Seite deckt: 0 von vorn (+Z, in Blickrichtung der Hand),
    /// 1 von der Seite, 2 von oben.
    /// </summary>
    private static int Covered(MeshData m, int view, int n = 96)
    {
        float P(int v, int axis) => m.Positions[v * 3 + axis];
        int ax = view == 1 ? 2 : 0, ay = view == 2 ? 2 : 1;
        var hit = new bool[n * n];
        for (int t = 0; t < m.Indices.Count; t += 3)
        {
            int a = m.Indices[t], b = m.Indices[t + 1], c = m.Indices[t + 2];
            (float X, float Y) A = (P(a, ax), P(a, ay)), B = (P(b, ax), P(b, ay)), C = (P(c, ax), P(c, ay));
            float area = (B.X - A.X) * (C.Y - A.Y) - (B.Y - A.Y) * (C.X - A.X);
            if (MathF.Abs(area) < 1e-9f) continue;
            int x0 = Math.Max(0, (int)MathF.Floor((MathF.Min(A.X, MathF.Min(B.X, C.X)) + 0.5f) * n)), x1 = Math.Min(n - 1, (int)MathF.Ceiling((MathF.Max(A.X, MathF.Max(B.X, C.X)) + 0.5f) * n));
            int y0 = Math.Max(0, (int)MathF.Floor((MathF.Min(A.Y, MathF.Min(B.Y, C.Y)) + 0.5f) * n)), y1 = Math.Min(n - 1, (int)MathF.Ceiling((MathF.Max(A.Y, MathF.Max(B.Y, C.Y)) + 0.5f) * n));
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float px = (x + 0.5f) / n - 0.5f, py = (y + 0.5f) / n - 0.5f;
                float w0 = ((B.X - px) * (C.Y - py) - (B.Y - py) * (C.X - px)) / area, w1 = ((C.X - px) * (A.Y - py) - (C.Y - py) * (A.X - px)) / area, w2 = 1 - w0 - w1;
                if (w0 >= 0 && w1 >= 0 && w2 >= 0) hit[y * n + x] = true;
            }
        }
        return hit.Count(h => h);
    }

    /// <summary>Ob ein Strahl in Richtung der Achse <paramref name="axis"/> (0 X, 1 Y, 2 Z) durch den Punkt (<paramref name="u"/>, <paramref name="v"/>) irgendein Dreieck trifft.</summary>
    private static bool RayHits(MeshData m, int axis, float u, float v)
    {
        int a1 = axis == 0 ? 1 : 0, a2 = axis == 2 ? 1 : 2;
        float P(int vtx, int ax) => m.Positions[vtx * 3 + ax];
        for (int t = 0; t < m.Indices.Count; t += 3)
        {
            int a = m.Indices[t], b = m.Indices[t + 1], c = m.Indices[t + 2];
            (float X, float Y) A = (P(a, a1), P(a, a2)), B = (P(b, a1), P(b, a2)), C = (P(c, a1), P(c, a2));
            float area = (B.X - A.X) * (C.Y - A.Y) - (B.Y - A.Y) * (C.X - A.X);
            if (MathF.Abs(area) < 1e-9f) continue;
            float w0 = ((B.X - u) * (C.Y - v) - (B.Y - v) * (C.X - u)) / area, w1 = ((C.X - u) * (A.Y - v) - (C.Y - v) * (A.X - u)) / area, w2 = 1 - w0 - w1;
            if (w0 >= 0 && w1 >= 0 && w2 >= 0) return true;
        }
        return false;
    }

    // ---------------- die Liste ----------------

    [Test]
    public static void TheListCoversTheMaterialThingsAndNothingElse()
    {
        Assert.True(Ids.Count >= 100, $"mindestens hundert Gegenstände haben eine Form ({Ids.Count})");
        Assert.Equal(Ids.Count, Ids.Distinct().Count(), "jeder Gegenstand steht nur einmal in der Liste");
        foreach (ushort id in Ids) Assert.True(ItemRegistry.Exists(id), $"Gegenstand {id} gibt es");

        // alles, was die Beschreibung der Gruppe nennt
        ushort[] expected =
        [
            ItemIds.CopperIngot, (ushort)(ItemIds.CopperIngot + (int)Metal.Tin), ItemIds.CopperIngot + 2, ItemIds.CopperIngot + 3, ItemIds.CopperIngot + 4, ItemIds.PigIron, ItemIds.BlisterSteel,
            ItemIds.CopperPlate, ItemIds.BronzePlate, ItemIds.IronPlate, ItemIds.SteelPlate, ItemIds.CopperWire, ItemIds.Gear, ItemIds.CastIronGear, ItemIds.CastIronPipe,
            ItemIds.Bloom, ItemIds.Slag, ItemIds.Coke, ItemIds.Charcoal, ItemIds.Coal, ItemIds.CopperNugget, ItemIds.Cassiterite, ItemIds.IronOreChunk, ItemIds.StoneChunk, ItemIds.Flint,
            ItemIds.Quartz, ItemIds.GoldNugget, ItemIds.Saltpeter, ItemIds.Phosphorite, ItemIds.Quicklime, ItemIds.Lime, ItemIds.Mortar, ItemIds.Daub, ItemIds.FlintPowder,
            ItemIds.CalcinedFlint, ItemIds.FireClay, ItemIds.ClayBall, ItemIds.RedClayBall, ItemIds.RawBrick, ItemIds.Brick, ItemIds.RawFireBrick, ItemIds.FireBrick,
            ItemIds.Bone, ItemIds.BoneMeal, ItemIds.Manure, ItemIds.WoodAsh, ItemIds.Potash, ItemIds.Fertilizer, ItemIds.Rot, ItemIds.Hide, ItemIds.Leather, ItemIds.Feather,
            ItemIds.Stick, ItemIds.Firewood, ItemIds.DryGrass, ItemIds.PlantFiber, ItemIds.Cordage, ItemIds.Linen, ItemIds.FlaxFibers, ItemIds.Sail, ItemIds.LargeSail,
            ItemIds.BambooStakes, ItemIds.Beeswax, ItemIds.BandLink, ItemIds.Cart, ItemIds.FlintArrowhead, ItemIds.StoneArrowhead,
            ItemIds.CopperArrowhead, ItemIds.BronzeArrowhead, ItemIds.IronArrowhead, ItemIds.SteelArrowhead,
        ];
        foreach (ushort id in expected) Assert.True(Ids.Contains(id), $"{Name(id)} hat eine Form");
        for (int k = 0; k < 5; k++)
        {
            Assert.True(Ids.Contains((ushort)(ItemIds.FlintHead0 + k)) && Ids.Contains((ushort)(ItemIds.StoneHead0 + k)), $"Klinge oder Kopf {k} aus Feuerstein und aus Stein");
            Assert.True(Ids.Contains((ushort)(ItemIds.SmithPiece0 + (k < 4 ? k : 0))), "Schmiedestücke");
        }
        for (int k = 0; k < 12; k++) Assert.True(Ids.Contains((ushort)(ItemIds.CrystalOre0 + k)), $"Kristallerz {k}");
        for (int k = 0; k < 4; k++) Assert.True(Ids.Contains((ushort)(ItemIds.ChainRings0 + k)) && Ids.Contains((ushort)(ItemIds.Platelets0 + k)), $"Kettenringe und Plättchen {k}");

        // Gefäße, Nahrung (auch das Fett), Rüstung und Pflanzen gehören anderen Gruppen
        foreach (ushort id in new[] { ItemIds.Cup, ItemIds.Tallow, ItemIds.Honeycomb, ItemIds.CassavaSeeds, ItemIds.FurHat, ItemIds.LinenShirt, ItemIds.Bread, ItemIds.WheatSeeds, ItemIds.Crucible, ItemIds.RawVessel })
            Assert.True(!Ids.Contains(id), $"{Name(id)} ist nicht Sache dieser Gruppe");
    }

    [Test]
    public static void EveryMaterialItemHasABodyNotAFlatPicture()
    {
        foreach (ushort id in Ids)
        {
            var boxes = Models.ItemForm(id);
            Assert.True(boxes is { Count: >= 2 }, $"{Name(id)}: hat Quader");
            Assert.True(Models.HasForm(id), $"{Name(id)}: HasForm");
            Assert.True(!Models.IsExtruded(id), $"{Name(id)}: wird nicht mehr ausgestanzt");
            Assert.True(Models.Tool(id) is null && Models.Shield(id) is null && Models.HealingForm(id) is null, $"{Name(id)}: kein Werkzeug, Schild oder Heilmittel");
            var m = Models.Item(id);
            Assert.True(!m.IsEmpty, $"{Name(id)}: Form nicht leer");
            int triangles = m.Indices.Count / 3;
            Assert.True(triangles >= 12, $"{Name(id)}: mehr als ein Quader ({triangles} Dreiecke)");
            // das Netz sind genau die Quader (sechs Flächen je Quader), kein Bild darüber
            Assert.Equal(boxes!.Sum(b => b.Cross ? 8 : 24), m.VertexCount, $"{Name(id)}: das Netz ist der Körper");
            Assert.True(ReferenceEquals(Models.ItemForm(id), boxes), $"{Name(id)}: wird gemerkt");
            Assert.Equal(ItemLook.Flat, Models.LookOf(id), $"{Name(id)}: ItemLook unverändert (Hand und Boden rechnen damit)");
        }
    }

    // ---------------- Maße ----------------

    [Test]
    public static void FormsLieInsideTheBlockAndHaveSensibleSize()
    {
        foreach (ushort id in Ids)
        {
            var (size, box) = Extent(id);
            string at = $"{Name(id)}: {size.W:0.0} × {size.H:0.0} × {size.D:0.0} px";
            const float eps = 1e-4f;
            Assert.True(box.X0 >= -0.5f - eps && box.X1 <= 0.5f + eps && box.Y0 >= -0.5f - eps && box.Y1 <= 0.5f + eps && box.Z0 >= -0.5f - eps && box.Z1 <= 0.5f + eps,
                $"{Name(id)}: liegt im Block (−0,5 bis 0,5), ist aber {box}");
            // um die Mitte gebaut: sonst taumelt es am Boden und sitzt schief in der Hand
            Assert.True(MathF.Abs((box.X0 + box.X1) / 2) < 0.02f && MathF.Abs((box.Y0 + box.Y1) / 2) < 0.02f && MathF.Abs((box.Z0 + box.Z1) / 2) < 0.02f,
                $"{Name(id)}: nicht um die Mitte gebaut ({(box.X0 + box.X1) / 2:0.000}, {(box.Y0 + box.Y1) / 2:0.000}, {(box.Z0 + box.Z1) / 2:0.000})");
            float longest = MathF.Max(size.W, MathF.Max(size.H, size.D));
            Assert.True(longest >= Models.MfMinLongest - 0.05f && longest <= 12.6f, $"{at}: längste Kante {Models.MfMinLongest:0} bis 12 Pixel (am Boden sonst ein Klecks)");
            // die Form ist mehr als ein dünner Strich: zwei Kanten sind mindestens zwei Pixel lang oder die dritte ist nicht winzig
            var sorted = new[] { size.W, size.H, size.D }.Order().ToArray();
            Assert.True(sorted[1] >= 2.4f, $"{at}: mehr als ein Stab");
        }
    }

    [Test]
    public static void NoBoxIsTooThinAndNoFormHasTooManyBoxes()
    {
        foreach (ushort id in Ids)
        {
            var boxes = Models.ItemForm(id)!;
            Assert.True(boxes.Count <= 40, $"{Name(id)}: höchstens 40 Quader ({boxes.Count})");
            foreach (var b in boxes)
            {
                float t = MathF.Min(b.X1 - b.X0, MathF.Min(b.Y1 - b.Y0, b.Z1 - b.Z0));
                Assert.True(t >= 0.3f, $"{Name(id)}: ein Quader ist dünner als 0,3 Pixel ({t:0.00}): {b}");
                Assert.True(b.X0 >= 0 && b.Y0 >= 0 && b.Z0 >= 0 && b.X1 <= 16 && b.Y1 <= 16 && b.Z1 <= 16, $"{Name(id)}: ein Quader liegt außerhalb 0..16: {b}");
            }
        }
    }

    [Test]
    public static void FormsFlickerNot()
    {
        foreach (ushort id in Ids)
        {
            var m = Models.Item(id);
            var labels = Enumerable.Range(0, m.VertexCount / 4).Select(q => $"#{q / 6}").ToList();
            var hits = FlickerTests.Pairs(m, labels).ToList();
            Assert.True(hits.Count == 0, $"{Name(id)}: flimmernde Flächen: {(hits.Count > 0 ? hits[0] : "")}");
        }
    }

    [Test]
    public static void TheFrontIsBigEnoughToBeSeenInTheHandAndTheFormIsSolidFromTheSide()
    {
        const int n = 96;
        const float px2 = 256f / (n * n); // ein Rasterpunkt in Pixel² des Modells
        foreach (ushort id in Ids)
        {
            var m = Models.Item(id);
            float front = Covered(m, 0, n) * px2;
            Assert.True(front >= 14, $"{Name(id)}: von vorn nur {front:0.0} px² zu sehen");
            // von vorn deckt es mehr als ein dünner Rahmen
            float box = Extent(id).Size.W * Extent(id).Size.H;
            Assert.True(front >= box * 0.18f, $"{Name(id)}: von vorn nur {front / box:P0} seines Kastens");
            // von oben und von der Seite ist es nirgends nichts
            Assert.True(Covered(m, 1, n) * px2 >= 3 && Covered(m, 2, n) * px2 >= 3, $"{Name(id)}: von der Seite oder von oben kaum zu sehen");
        }
    }

    // ---------------- Familien ----------------

    private static string Outline(ushort id) =>
        string.Join(";", Models.ItemForm(id)!.Select(b => $"{b.X0:0.#},{b.Y0:0.#},{b.Z0:0.#},{b.X1:0.#},{b.Y1:0.#},{b.Z1:0.#},{b.RotX:0},{b.RotY:0},{b.RotZ:0}").Order());

    [Test]
    public static void FamiliesDifferInShapeAndStatesOfOneThingLookDifferent()
    {
        // die Formen sind nicht alle dieselbe: mindestens vierzig verschiedene Umrisse unter den über hundert Gegenständen (Metalle teilen die Form, teilen aber nicht die Kachel)
        var shapes = Ids.Select(Outline).Distinct().Count();
        Assert.True(shapes >= 50, $"verschiedene Formen: {shapes}");
        string Signature(ushort id) => Outline(id) + "|" + string.Join(",", TilesOf(id).Order());
        var seen = new Dictionary<string, string>();
        foreach (ushort id in Ids)
            Assert.True(seen.TryAdd(Signature(id), Name(id)), $"{Name(id)}: sieht genau aus wie {(seen.TryGetValue(Signature(id), out var other) ? other : "?")}");

        // roh und gebrannt, Pulver und Brocken, Tuch und Segel: je Paar eigene Form oder eigener Stoff
        (ushort A, ushort B)[] pairs =
        [
            (ItemIds.RawBrick, ItemIds.Brick), (ItemIds.RawFireBrick, ItemIds.FireBrick), (ItemIds.Quicklime, ItemIds.Lime), (ItemIds.CalcinedFlint, ItemIds.FlintPowder),
            (ItemIds.Hide, ItemIds.Leather), (ItemIds.Sail, ItemIds.LargeSail), (ItemIds.Gear, ItemIds.CastIronGear), (ItemIds.PlantFiber, ItemIds.FlaxFibers),
            (ItemIds.Cordage, ItemIds.CopperWire), (ItemIds.Charcoal, ItemIds.Coke), (ItemIds.Coal, ItemIds.Coke), (ItemIds.Cassiterite, ItemIds.IronOreChunk),
            (ItemIds.Bloom, ItemIds.PigIron), (ItemIds.PigIron, ItemIds.BlisterSteel), (ItemIds.ClayBall, ItemIds.RawBrick), (ItemIds.Beeswax, ItemIds.Lime),
            (ItemIds.FlintHead0, ItemIds.StoneHead0), (ItemIds.FlintHead0 + 1, ItemIds.FlintHead0), (ItemIds.FlintHead0 + 2, ItemIds.FlintHead0 + 3), (ItemIds.FlintHead0 + 4, ItemIds.FlintHead0),
        ];
        foreach (var (a, b) in pairs) Assert.True(Signature((ushort)a) != Signature((ushort)b), $"{Name((ushort)a)} und {Name((ushort)b)} sehen verschieden aus");
        // gebrannter Ziegel: scharfe Kanten und eine Mulde obenauf (mehr Quader), roher: abgerundet mit Stroh
        Assert.True(TilesOf(ItemIds.RawBrick).Contains(Part(MaterialFormParts.Straw)) && !TilesOf(ItemIds.Brick).Contains(Part(MaterialFormParts.Straw)), "roher Ziegel mit Stroh, gebrannter ohne");
        Assert.True(TilesOf(ItemIds.Brick).Contains(Part(MaterialFormParts.BrickRed)), "gebrannter Ziegel ziegelrot");
    }

    [Test]
    public static void MetalsLookLikeTheirToolsAndKeepTheirMetal()
    {
        foreach (var m in ToolMaterials.All)
        {
            int surface = ToolMaterials.SurfaceTile(m.Metal), edge = ToolMaterials.EdgeTile(m.Metal);
            // das Beil aus diesem Metall zeigt dieselbe Fläche
            var axe = ToolMaterials.Id(m.Metal, MaterialPart.Axe);
            Assert.True(TilesOf(ToolMaterials.Id(m.Metal, MaterialPart.Ingot)).Contains(surface), $"{m.Name}: der Barren zeigt die Fläche der Werkzeuge");
            Assert.True(Models.Tool(axe)!.Any(b => b.Tile == surface || b.EndTile == surface || b.TopTile == surface), $"{m.Name}: das Beil auch");
            foreach (var part in new[] { MaterialPart.Plate, MaterialPart.Piece, MaterialPart.Arrowhead })
                Assert.True(TilesOf(ToolMaterials.Id(m.Metal, part)).Contains(surface), $"{m.Name}: {part} zeigt die Fläche der Werkzeuge");
            Assert.True(TilesOf(ToolMaterials.Id(m.Metal, MaterialPart.Ingot)).Contains(edge), $"{m.Name}: der Barren hat blanke Kanten wie die Schneiden");
        }
        // vier Metalle, vier Kacheln: Kupfer, Bronze, Eisen, Stahl unterscheiden sich
        var ingotTiles = ToolMaterials.All.Select(m => TilesOf(ToolMaterials.Id(m.Metal, MaterialPart.Ingot)).Order().First()).Distinct().Count();
        Assert.Equal(ToolMaterials.All.Count, ingotTiles, "jedes Metall hat seinen Stoff");
        // die Farben wie die Werkzeuge: Kupfer rötlich, Bronze goldbraun, Eisen grau, Stahl hell
        (int R, int G, int B) Avg(Metal metal) => Average(ToolMaterials.SurfaceTile(metal));
        var cu = Avg(Metal.Copper); var br = Avg(Metal.Bronze); var fe = Avg(Metal.Iron); var st = Avg(Metal.Steel);
        Assert.True(cu.R > cu.G + 28 && cu.G > cu.B && cu.R - cu.G > br.R - br.G + 10, $"Kupfer rötlich, deutlich röter als Bronze: {cu} {br}");
        Assert.True(br.R > br.B + 38 && br.G > br.B + 20 && br.R - br.G < 70, $"Bronze goldbraun: {br}");
        Assert.True(Math.Abs(fe.R - fe.G) < 25 && fe.R < st.R - 10, $"Eisen grau und dunkler als Stahl: {fe} {st}");
        // Zinn: hell und fast farblos, heller als Eisen
        var tin = Average(Part(MaterialFormParts.TinSurface));
        Assert.True(Math.Abs(tin.R - tin.B) < 30 && tin.R > fe.R, $"Zinn hell, silbrig: {tin}");
        Assert.True(TilesOf((ushort)(ItemIds.CopperIngot + (int)Metal.Tin)).Contains(Part(MaterialFormParts.TinSurface)), "der Zinnbarren zeigt Zinn");
    }

    // ---------------- Kacheln ----------------

    [Test]
    public static void TilesAreInTheirAreaPaintedDistinctAndUsed()
    {
        Assert.Equal(MaterialFormParts.Count, MaterialFormParts.Count, "Zählung");
        Assert.True(MaterialFormParts.Count <= BlockRegistry.FormMaterialTiles, $"genug Kacheln reserviert ({MaterialFormParts.Count} von {BlockRegistry.FormMaterialTiles})");
        var used = new HashSet<int>();
        foreach (ushort id in Ids)
            foreach (int t in TilesOf(id))
            {
                used.Add(t);
                // eigene Kacheln nur im eigenen Bereich; sonst die des Spiels (vor den Bereichen der Formen oder die der Heilmittel) und das Spaltholz der Welt, dazu das trockene Holz
                bool mine = t >= BlockRegistry.TileFormMaterial0 && t < BlockRegistry.TileFormMaterial0 + BlockRegistry.FormMaterialTiles;
                Assert.True(mine || t < BlockRegistry.TileForm0 || t == BlockRegistry.TileSplit0 || t >= BlockRegistry.TileLand0 && t < BlockRegistry.TileLand0 + DeadWood.TileCount, $"{Name(id)}: Kachel {t} liegt im Bereich einer anderen Gruppe");
                Assert.True(t >= 0 && t < BlockRegistry.TileCount, $"{Name(id)}: Kachel {t} gibt es nicht");
            }
        var seen = new HashSet<string>();
        for (int k = 0; k < MaterialFormParts.Count; k++)
        {
            int tile = Part(k);
            var rgba = TextureAtlas.BuildTileRgba(tile);
            int solid = 0;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                Assert.True(!(rgba[i] == 255 && rgba[i + 1] == 0 && rgba[i + 2] == 255 && rgba[i + 3] == 255), $"Kachel {k}: Magenta, nicht gemalt");
                if (rgba[i + 3] >= 128) solid++;
            }
            Assert.True(solid >= 32 * 32, $"Kachel {k}: nicht ganz gefüllt ({solid} Bildpunkte)"); // Körperflächen sind undurchsichtig
            Assert.True(seen.Add(Convert.ToBase64String(rgba)), $"Kachel {k}: zwei gleiche Bilder");
            Assert.True(used.Contains(tile), $"Kachel {k}: wird von keiner Form benutzt");
            // nicht eintönig: mindestens ein paar verschiedene Helligkeiten
            var lum = new HashSet<int>();
            for (int i = 0; i < rgba.Length; i += 4) lum.Add((rgba[i] + rgba[i + 1] + rgba[i + 2]) / 3 / 8);
            Assert.True(lum.Count >= (k == MaterialFormParts.DarkHole ? 2 : 4), $"Kachel {k}: zu eintönig ({lum.Count} Helligkeiten)"); // das Achsloch ist absichtlich fast schwarz
        }
        // alle benutzten Kacheln, auch die des Spiels, sind gemalt (nicht magenta, nicht durchsichtig)
        foreach (int t in used)
        {
            var rgba = TextureAtlas.BuildTileRgba(t);
            int solid = 0;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                Assert.True(!(rgba[i] == 255 && rgba[i + 1] == 0 && rgba[i + 2] == 255 && rgba[i + 3] == 255), $"Kachel {t}: Magenta");
                if (rgba[i + 3] >= 128) solid++;
            }
            Assert.True(solid >= 600, $"Kachel {t}: zu durchsichtig ({solid} Bildpunkte)");
        }
        Assert.Equal(BlockRegistry.TileFormVessel0 + BlockRegistry.FormVesselTiles, BlockRegistry.TileFormMaterial0, "mein Bereich folgt dem der Gefäße");
    }

    [Test]
    public static void MaterialColoursLookLikeTheirMaterial()
    {
        (int R, int G, int B) A(int part) => Average(Part(part));
        var wrong = new List<string>(); // alle Abweichungen auf einmal nennen
        void Check(bool ok, string what) { if (!ok) wrong.Add(what); }
        var gold = A(MaterialFormParts.Gold);
        Check(gold.R > 165 && gold.G > 140 && gold.B < 110 && gold.R > gold.B + 70, $"Gold gelb: {gold}");
        var copper = A(MaterialFormParts.NativeCopper);
        Check(copper.R > copper.G + 8 && copper.G > copper.B + 25 && copper.R < gold.R - 15 && copper.G < gold.G - 15, $"Kupferkies messinggelb, matter als Gold: {copper} statt {gold}");
        var wire = A(MaterialFormParts.WireCopper);
        Check(wire.R > wire.G + 30 && wire.G > wire.B, $"Draht kupferfarben: {wire}");
        foreach (var (part, what) in new[] { (MaterialFormParts.Coal, "Steinkohle"), (MaterialFormParts.Charcoal, "Holzkohle"), (MaterialFormParts.Slag, "Schlacke") })
        {
            var c = A(part);
            Check(c.R < 90 && c.G < 90 && c.B < 100, $"{what} dunkel: {c}");
        }
        var coke = A(MaterialFormParts.Coke);
        Check(coke.R is > 100 and < 190 && Math.Abs(coke.R - coke.B) < 25, $"Koks silbergrau: {coke}");
        var pig = A(MaterialFormParts.PigIron);
        Check(pig.R < 130 && Math.Abs(pig.R - pig.B) < 25, $"Roheisen dunkelgrau: {pig}");
        var cast = A(MaterialFormParts.CastIron);
        Check(cast.R < 110 && cast.B >= cast.R - 4, $"Gusseisen dunkel: {cast}");
        var tin = A(MaterialFormParts.Cassiterite);
        Check(tin.R < 130 && tin.R > tin.B, $"Zinnstein dunkelbraun: {tin}");
        var ore = A(MaterialFormParts.IronOre);
        Check(ore.R > ore.G + 30 && ore.R > ore.B + 40, $"Eisenerz rostrot: {ore}");
        var bloom = A(MaterialFormParts.Bloom);
        Check(bloom.R > bloom.B && bloom.R < 170, $"Eisenluppe rostgrau: {bloom}");
        var quartz = A(MaterialFormParts.Quartz);
        Check(quartz.R > 170 && quartz.G > 185 && quartz.B > 200 && quartz.B >= quartz.R, $"Quarz hell und bläulich: {quartz}");
        var green = A(MaterialFormParts.CrystalCopper);
        Check(green.G > green.R + 50 && green.G > green.B + 20, $"Kupferkristall grün: {green}");
        var brown = A(MaterialFormParts.CrystalTin);
        Check(brown.R < 130 && brown.R >= brown.B, $"Zinnkristall dunkelbraun: {brown}");
        var red = A(MaterialFormParts.CrystalIron);
        Check(red.R > red.G + 45 && red.R > red.B + 45, $"Eisenkristall rot: {red}");
        foreach (var (part, what) in new[] { (MaterialFormParts.Lime, "Kalk"), (MaterialFormParts.Quicklime, "Branntkalk"), (MaterialFormParts.CalcinedFlint, "gebrannter Feuerstein"), (MaterialFormParts.Saltpeter, "Salpeter") })
        {
            var c = A(part);
            Check(c.R > 180 && c.G > 178 && c.B > 150, $"{what} weißlich: {c}");
        }
        var bone = A(MaterialFormParts.BoneMeal);
        Check(bone.R > 200 && bone.B < bone.R - 12, $"Knochenmehl elfenbein: {bone}");
        var ash = A(MaterialFormParts.WoodAsh);
        Check(ash.R is > 110 and < 190 && Math.Abs(ash.R - ash.B) < 20, $"Holzasche grau: {ash}");
        var fert = A(MaterialFormParts.Fertilizer);
        Check(fert.R is > 70 and < 150 && fert.R > fert.B + 20, $"Dünger braun: {fert}");
        var mortar = A(MaterialFormParts.Mortar);
        Check(mortar.R is > 120 and < 190 && Math.Abs(mortar.R - mortar.B) < 35, $"Mörtel graubeige: {mortar}");
        var daub = A(MaterialFormParts.Daub);
        Check(daub.R > daub.G && daub.G > daub.B + 20, $"Lehmputz braun: {daub}");
        var manure = A(MaterialFormParts.Manure);
        Check(manure.R < 130 && manure.R > manure.B + 20, $"Tiermist dunkelbraun: {manure}");
        var rot = A(MaterialFormParts.Rot);
        Check(rot.G > rot.B + 15 && rot.R < 140, $"Verdorbenes olivgrün: {rot}");
        var brick = A(MaterialFormParts.BrickRed);
        Check(brick.R > brick.G + 25 && brick.R > brick.B + 40, $"Ziegel rostrot: {brick}");
        var fur = A(MaterialFormParts.HideFur);
        Check(fur.R > fur.G && fur.G > fur.B + 14 && fur.R < 160, $"Fell braun: {fur}");
        var flesh = A(MaterialFormParts.HideFlesh);
        Check(flesh.R > flesh.G + 20 && flesh.R > 170, $"Fleischseite rosa: {flesh}");
        var leather = A(MaterialFormParts.Leather);
        Check(leather.R > leather.G + 22 && leather.G > leather.B + 20, $"Leder hellbraun: {leather}");
        var vane = A(MaterialFormParts.FeatherVane);
        Check(vane.R > 190 && vane.G > 190 && vane.B > 190, $"Feder weiß: {vane}");
        var bark = A(MaterialFormParts.Bark);
        Check(bark.R is > 70 and < 140 && bark.R > bark.B + 25, $"Rinde braun: {bark}");
        var straw = A(MaterialFormParts.Straw);
        Check(straw.R > 140 && straw.R > straw.B + 35 && straw.G > straw.B + 25, $"Stroh fahlgelb: {straw}");
        var fiber = A(MaterialFormParts.FiberGreen);
        Check(fiber.G >= fiber.R - 6 && fiber.G > fiber.B + 35, $"Pflanzenfaser grünlich: {fiber}");
        var flax = A(MaterialFormParts.FlaxFibre);
        Check(flax.R > 190 && flax.R > flax.B + 35, $"Flachs hell und gelblich: {flax}");
        var cane = A(MaterialFormParts.BambooCane);
        Check(cane.G > cane.R && cane.G > cane.B + 50, $"Bambus grün: {cane}");
        var wax = A(MaterialFormParts.WaxCake);
        Check(wax.R > 175 && wax.G > 140 && wax.B < 110, $"Wachs bernsteingelb: {wax}");
        var canvas = A(MaterialFormParts.Canvas);
        var heavy = A(MaterialFormParts.CanvasHeavy);
        Check(canvas.R > 190 && canvas.B > 140 && heavy.R < canvas.R - 12, $"Segeltuch hell, das große derber und dunkler: {canvas} {heavy}");
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    // ---------------- Gestalt ----------------

    [Test]
    public static void MetalBarsPlatesAndWorkPiecesHaveTheirShape()
    {
        foreach (var m in ToolMaterials.All)
        {
            var (ingot, ingotBox) = Extent(ToolMaterials.Id(m.Metal, MaterialPart.Ingot));
            Assert.True(ingot.W >= 10 && ingot.H <= 4.5f && ingot.D >= 4.5f && ingot.D <= 7 && ingot.W > ingot.D * 1.7f, $"{m.Name}barren flach und lang: {ingot}");
            var boxes = Models.ItemForm(ToolMaterials.Id(m.Metal, MaterialPart.Ingot))!;
            // trapezförmig: unten breiter als oben, in Stufen
            var steps = boxes.Where(b => b.Y1 - b.Y0 > 0.6f).OrderBy(b => b.Y0).ToList();
            Assert.True(steps.Count >= 3 && steps[0].Z1 - steps[0].Z0 > steps[^1].Z1 - steps[^1].Z0 + 1 && steps[0].X1 - steps[0].X0 > steps[^1].X1 - steps[^1].X0 + 1, $"{m.Name}barren verjüngt sich nach oben");
            // oben eine Gussnaht: ein schmaler Grat obenauf
            var seam = boxes.OrderByDescending(b => b.Y1).First();
            Assert.True(seam.Z1 - seam.Z0 < 1.0f && seam.X1 - seam.X0 > 5 && seam.Y1 > boxes.Where(b => b.Y1 - b.Y0 > 0.6f).Max(b => b.Y1) - 0.2f, $"{m.Name}barren: die Gussnaht obenauf");

            var plate = Extent(ToolMaterials.Id(m.Metal, MaterialPart.Plate)).Size;
            Assert.True(plate.W >= 10 && plate.H >= 8 && plate.D <= 3.2f, $"{m.Name}blech breit und dünn: {plate}");
            var piece = Extent(ToolMaterials.Id(m.Metal, MaterialPart.Piece)).Size;
            Assert.True(piece.W >= 10 && piece.H <= 4.2f && piece.D <= 3.6f, $"Schmiedestück aus {m.Name} ein Stab mit dickem Kopf: {piece}");
            var pieceBoxes = Models.ItemForm(ToolMaterials.Id(m.Metal, MaterialPart.Piece))!.OrderBy(b => b.X0).ToList();
            Assert.True(pieceBoxes[0].Y1 - pieceBoxes[0].Y0 > pieceBoxes[^1].Y1 - pieceBoxes[^1].Y0 + 1.2f, $"Schmiedestück aus {m.Name}: dicker Kopf, spitzes Ende");
            var head = Extent(ToolMaterials.Id(m.Metal, MaterialPart.Arrowhead)).Size;
            Assert.True(head.H >= 8 && head.W <= 8.5f, $"Pfeilspitze aus {m.Name} lang und schmal: {head}");
        }
        // das Blech ist, was vom Amboss kommt: quadratisch, eben und dünn, ringsum die hellere, gebrochene Kante
        var copperPlate = Models.ItemForm(ItemIds.CopperPlate)!;
        var sheet = Extent(ItemIds.CopperPlate).Size;
        Assert.True(MathF.Abs(sheet.W - sheet.H) < 0.1f && sheet.D < 1.5f, $"das Blech ist quadratisch und eben: {sheet}");
        Assert.True(copperPlate.Select(b => b.Tile).Distinct().Count() == 2 && copperPlate.Select(b => MathF.Round(b.Z1, 2)).Distinct().Count() == 2, "Fläche und Kante, sonst nichts");
        // Roheisen: länger als der Barren, mit dem Zapfen; Blasenstahl mit Blasen obenauf
        Assert.True(Extent(ItemIds.PigIron).Size.W > Extent(ItemIds.CopperIngot).Size.W, "die Massel ist länger als ein Barren");
        Assert.True(Models.ItemForm(ItemIds.BlisterSteel)!.Count(b => b.RotY != 0) >= 3 && Models.ItemForm(ItemIds.BlisterSteel)!.Count >= 8, "Blasenstahl: Blasen obenauf, einige schief");
    }

    [Test]
    public static void WireCoilGearsPipeCartAndBandLinkAreWhatTheyAre()
    {
        // Kupferdraht: eine Spule mit Loch in der Mitte, vorn gesehen, mit Schnur und losem Ende
        var coil = Models.Item(ItemIds.CopperWire);
        Assert.True(!RayHits(coil, 2, 0, 0), "die Spule ist in der Mitte hohl (der Blick geht hindurch)");
        Assert.True(RayHits(coil, 2, 0, 0.5f * Extent(ItemIds.CopperWire).Size.H / 16 - 0.02f) || RayHits(coil, 2, 0, 0.2f), "aber ringsum sind Windungen");
        Assert.True(TilesOf(ItemIds.CopperWire).Contains(Part(MaterialFormParts.WireCopper)) && TilesOf(ItemIds.CopperWire).Contains(BlockRegistry.TileToolCord), "Draht und die Schnur darum");
        Assert.True(Models.ItemForm(ItemIds.CopperWire)!.Count >= 16, "zwei Lagen Windungen");

        // Zahnräder: Scheibe, acht (Holz) und zwölf (Gusseisen) Zähne, Nabe mit Achsloch
        var wood = Models.ItemForm(ItemIds.Gear)!;
        Assert.True(wood.Count(b => b.RotZ % 45 == 0 && b.RotZ != 0 || b.Tile == BlockRegistry.TileToolWood && b.Y1 - b.Y0 > 1.5f && b.Y1 - b.Y0 < 3.2f) >= 8, "das Holzzahnrad hat Zähne");
        Assert.True(TilesOf(ItemIds.Gear).Contains(BlockRegistry.TileToolWood) && TilesOf(ItemIds.Gear).Contains(Part(MaterialFormParts.DarkHole)), "Holz mit Achsloch");
        var cast = Models.ItemForm(ItemIds.CastIronGear)!;
        Assert.True(cast.Count(b => b.RotZ != 0 && b.RotZ % 30 == 0) >= 8, "das Gusseisenzahnrad hat mehr Zähne");
        Assert.True(TilesOf(ItemIds.CastIronGear).Contains(Part(MaterialFormParts.CastIron)), "aus Gusseisen");
        Assert.True(Extent(ItemIds.Gear).Size.D < Extent(ItemIds.Gear).Size.W * 0.5f && Extent(ItemIds.CastIronGear).Size.D < Extent(ItemIds.CastIronGear).Size.W * 0.5f, "Räder sind Scheiben");
        // das Gusseisenzahnrad ist kein voller Teller: Nabe, Speichen und Kranz decken weniger als die Scheibe, in die es passt
        var cm = Models.Item(ItemIds.CastIronGear);
        float disc = MathF.PI * MathF.Pow(Extent(ItemIds.CastIronGear).Size.W / 2, 2);
        Assert.True(Covered(cm, 0) * 256f / (96 * 96) < disc * 0.92f, "das Gusseisenzahnrad hat Zähne und Speichen, keine volle Scheibe");

        // Rohr: hohl und offen, in X-Richtung, mit Flanschen
        var pipe = Models.Item(ItemIds.CastIronPipe);
        Assert.True(!RayHits(pipe, 0, 0, 0), "das Rohr ist offen (der Blick geht durch die Achse)");
        var ps = Extent(ItemIds.CastIronPipe).Size;
        Assert.True(ps.W > ps.H * 1.4f && Math.Abs(ps.H - ps.D) < 0.3f, $"das Rohr liegt längs: {ps}");
        Assert.True(Models.ItemForm(ItemIds.CastIronPipe)!.Count >= 24, "Rohr und zwei Flansche");

        // Karren: Bett, zwei Räder (vorn und hinten), Deichsel nach links; die Räder reichen tiefer als das Bett
        var cart = Models.ItemForm(ItemIds.Cart)!;
        var wheels = cart.Where(b => b.Tile == BlockRegistry.TileToolWood && b.RotZ != 0 && b.X1 - b.X0 > 5).ToList();
        Assert.True(wheels.Count >= 6, "zwei Räder aus Achtecken");
        Assert.True(wheels.Any(b => b.Z0 > 10) && wheels.Any(b => b.Z1 < 6), "ein Rad vorn, eines hinten");
        float floorY = cart.Where(b => b.Tile == BlockRegistry.TilePlanks && b.Z1 - b.Z0 > 3).Min(b => b.Y0); // ohne die Leisten auf den Rädern
        Assert.True(wheels.Min(b => b.Y0) < floorY - 1, "die Räder stehen unter dem Bett");
        Assert.True(cart.Any(b => b.X1 < cart.Where(c => c.Tile == BlockRegistry.TilePlanks).Min(c => c.X0) - 1 || b.X0 < cart.Where(c => c.Tile == BlockRegistry.TilePlanks).Min(c => c.X0) - 1), "die Deichsel ragt nach links");
        Assert.True(TilesOf(ItemIds.Cart).Contains(BlockRegistry.TilePlanks) && TilesOf(ItemIds.Cart).Contains(ToolMaterials.SurfaceTile(Metal.Bronze)), "Bretter, Holz und Bronze: aus den Barren seines Rezepts");

        // Bandverbinder: zwei Rollen, Band oben und unten, Leisten
        var link = Models.ItemForm(ItemIds.BandLink)!;
        Assert.True(TilesOf(ItemIds.BandLink).Contains(BlockRegistry.TileTransIron) && TilesOf(ItemIds.BandLink).Contains(BeltKind.Wood.TileCleat) && TilesOf(ItemIds.BandLink).Contains(BeltKind.Wood.TileBelt), "Rollen aus Eisen, Band und Leisten wie das Förderband");
        Assert.True(link.Count(b => b.Tile == BeltKind.Wood.TileCleat) == 3 && link.Count(b => b.TopTile == BeltKind.Wood.TileBelt) == 2, "drei Leisten, zwei Bahnen");
    }

    [Test]
    public static void StoneAndFlintBladesHeadsAndArrowheadsHaveTheirOwnOutline()
    {
        // fünf Umrisse, jeder der seiner Vorlage: So breit im Verhältnis zur Länge, wie man ihn geschlagen hat
        var outline = Enumerable.Range(0, 5).Select(k => Extent((ushort)(ItemIds.FlintHead0 + k)).Size).ToArray();
        for (int k = 0; k < 5; k++)
        {
            var cells = Workpieces.Making((ushort)(ItemIds.FlintHead0 + k)).First().Cells;
            var at = Enumerable.Range(0, 256).Where(i => cells[i]).ToArray();
            float wide = at.Max(i => i % 16) - at.Min(i => i % 16) + 1, deep = at.Max(i => i / 16) - at.Min(i => i / 16) + 1;
            Assert.True(MathF.Abs(outline[k].W / outline[k].H - wide / deep) < 0.02f, $"{Name((ushort)(ItemIds.FlintHead0 + k))}: {outline[k]}, geschlagen {wide} × {deep}");
        }
        Assert.True(outline[0].H > outline[0].W * 3, $"Klinge lang und schmal: {outline[0]}");
        Assert.True(outline[2].W >= outline.Max(o => o.W) - 0.01f && outline[2].D < 2.4f, $"Schaufelblatt am breitesten und flach: {outline[2]}");
        Assert.True(outline[3].W > outline[3].H, $"Hackenblatt als Winkel, die Schneide breiter als der Nacken hoch: {outline[3]}");
        Assert.True(outline[4].H >= outline.Max(o => o.H) - 0.01f && outline[4].H > outline[4].W * 1.4f, $"Speerspitze am längsten: {outline[4]}");
        for (int k = 0; k < 5; k++)
        {
            ushort flint = (ushort)(ItemIds.FlintHead0 + k), stone = (ushort)(ItemIds.StoneHead0 + k);
            Assert.True(TilesOf(flint).Contains(BlockRegistry.TileToolFlint) && TilesOf(flint).Contains(BlockRegistry.TileToolEdge0), $"{Name(flint)}: Feuerstein mit heller Schneide");
            Assert.True(TilesOf(stone).Contains(BlockRegistry.TileToolStone) && TilesOf(stone).Contains(BlockRegistry.TileToolEdge0 + 1), $"{Name(stone)}: Stein, geschliffen, mit heller Schneide");
            Assert.True(!TilesOf(stone).Contains(BlockRegistry.TileToolFlint) && !TilesOf(flint).Contains(BlockRegistry.TileToolStone), $"{Name(stone)} und {Name(flint)} nicht vermischt");
            // geschliffener Stein ist dicker als geklopfter Feuerstein
            Assert.True(Extent(stone).Size.D > Extent(flint).Size.D + 0.1f, $"{Name(stone)}: dicker als {Name(flint)}");
            // Schneiden sind dünn: die dünnsten Quader liegen an den Rändern, der Kern ist mehr als doppelt so dick
            var boxes = Models.ItemForm(flint)!;
            Assert.True(boxes.Max(b => b.Z1 - b.Z0) > 1.4f * boxes.Where(b => b.Tile == BlockRegistry.TileToolEdge0).Max(b => b.Z1 - b.Z0), $"{Name(flint)}: Kern dick, Schneide dünn");
        }
        // Feuerstein trägt am stumpfen Ende die Rinde
        Assert.True(TilesOf(ItemIds.FlintHead0).Contains(BlockRegistry.TileCortex), "Feuersteinklinge mit Rinde am Nacken");
        // Pfeilspitzen aus Stein: klein und spitz, ein Blatt mit Angel
        foreach (ushort id in new[] { ItemIds.FlintArrowhead, ItemIds.StoneArrowhead })
        {
            var s = Extent(id).Size;
            Assert.True(s.H >= 8.5f && s.W <= 8 && s.D <= 2.4f, $"{Name(id)}: ein spitzes Blatt, flach: {s}");
        }
        // die Metalle haben je ihre Spitze: Kupfer flach, Bronze mit Tülle und Flügeln, Eisen vierkantig, Stahl mit Widerhaken (alle anders breit und dick)
        var heads = ToolMaterials.All.Select(m => Extent(ToolMaterials.Id(m.Metal, MaterialPart.Arrowhead)).Size).ToArray();
        Assert.True(heads[0].D < 1.6f && heads[1].D > heads[0].D + 0.8f && heads[2].D > heads[0].D + 0.5f && heads.Select(h => MathF.Round(h.W, 1)).Distinct().Count() >= 3, "Pfeilspitzen je Metall anders");
    }

    [Test]
    public static void LumpsAreIrregularAndOreCrystalsGrowWithTheGrade()
    {
        // Brocken: einige gegeneinander gedrehte Quader
        foreach (ushort id in new[] { ItemIds.CopperNugget, ItemIds.Cassiterite, ItemIds.IronOreChunk, ItemIds.StoneChunk, ItemIds.Flint, ItemIds.GoldNugget, ItemIds.Phosphorite, ItemIds.Coal, ItemIds.Coke, ItemIds.Slag, ItemIds.Bloom, ItemIds.CalcinedFlint, ItemIds.Quicklime })
        {
            var boxes = Models.ItemForm(id)!;
            Assert.True(boxes.Count >= 4, $"{Name(id)}: mehrere Quader ({boxes.Count})");
            Assert.True(boxes.Count(b => b.RotY != 0) >= 3 && boxes.Select(b => MathF.Round(b.RotY / 5)).Distinct().Count() >= 3, $"{Name(id)}: gegeneinander gedreht");
            Assert.True(boxes.Select(b => MathF.Round(b.X0 * 2)).Distinct().Count() >= Math.Min(4, boxes.Count - 1), $"{Name(id)}: gegeneinander versetzt");
        }
        // Steinbrocken sind mehrere Steine; Eisenluppe größer als die Brocken
        Assert.True(Extent(ItemIds.Bloom).Size.W > Extent(ItemIds.IronOreChunk).Size.W + 1.5f, "die Eisenluppe ist größer als ein Erzbrocken");
        Assert.True(Extent(ItemIds.GoldNugget).Size.W < Extent(ItemIds.CopperNugget).Size.W, "das Goldnugget ist klein");
        Assert.True(TilesOf(ItemIds.Flint).Contains(BlockRegistry.TileCortex) && TilesOf(ItemIds.Flint).Contains(BlockRegistry.TileToolFlint), "Feuerstein: helle Rinde und dunkle Bruchflächen");

        // Kristallerz: eine Form, unterschiedlich viele Kristalle
        int[] expected = [2, 3, 5, 7];
        for (int metal = 0; metal < 3; metal++)
        {
            int body = Part(MaterialFormParts.CrystalCopper + metal * 2), tip = Part(MaterialFormParts.CrystalCopperTip + metal * 2);
            int lastCrystals = 0;
            for (int q = 0; q < 4; q++)
            {
                ushort id = (ushort)(ItemIds.CrystalOre0 + metal * 4 + q);
                var boxes = Models.ItemForm(id)!;
                int crystals = boxes.Count(b => b.Tile == tip);
                Assert.Equal(expected[q], crystals, $"{Name(id)}: Zahl der Kristalle");
                Assert.True(boxes.Count(b => b.Tile == body) == crystals, $"{Name(id)}: jeder Kristall hat Säule und Spitze");
                Assert.True(crystals > lastCrystals, $"{Name(id)}: mehr Kristalle als die Stufe davor");
                Assert.True(boxes.Any(b => b.Tile == BlockRegistry.TileStone), $"{Name(id)}: sitzt auf Gestein");
                Assert.True(boxes.Any(b => b.RotZ != 0 || b.RotX != 0), $"{Name(id)}: Säulen schräg");
                lastCrystals = crystals;
                Assert.True(TilesOf(id).Contains(body) && TilesOf(id).Contains(tip), $"{Name(id)}: Kupfer grün, Zinn dunkel, Eisen rot (je eigene Kacheln)");
            }
        }
        // Quarz: Büschel heller Säulen mit Spitze
        var quartz = Models.ItemForm(ItemIds.Quartz)!;
        Assert.True(quartz.Count(b => b.Tile == Part(MaterialFormParts.QuartzTip)) >= 4 && quartz.Count(b => b.RotZ != 0 || b.RotX != 0) >= 6, "Quarz: Büschel aus schrägen Säulen mit Spitze");
    }

    [Test]
    public static void PowdersLieInRoundedHeapsAndPastesAreLumps()
    {
        // Haufen: Lagen übereinander, nach oben schmaler
        foreach (var (id, part) in new[]
        {
            (ItemIds.Lime, MaterialFormParts.Lime), (ItemIds.BoneMeal, MaterialFormParts.BoneMeal), (ItemIds.WoodAsh, MaterialFormParts.WoodAsh), (ItemIds.FlintPowder, MaterialFormParts.FlintPowder),
            (ItemIds.Fertilizer, MaterialFormParts.Fertilizer), (ItemIds.Saltpeter, MaterialFormParts.Saltpeter),
        })
        {
            var layers = Models.ItemForm(id)!.Where(b => b.Tile == Part(part) && b.Y1 - b.Y0 > 0.5f).ToList();
            var levels = layers.Select(b => MathF.Round((b.Y0 + b.Y1) / 2, 0)).Distinct().Count();
            Assert.True(levels >= 4, $"{Name(id)}: Lagen übereinander ({levels})");
            float low = layers.Where(b => b.Y0 <= layers.Min(l => l.Y0) + 0.5f).Max(b => b.X1 - b.X0), high = layers.Where(b => b.Y1 >= layers.Max(l => l.Y1) - 0.5f).Max(b => b.X1 - b.X0);
            Assert.True(low > high * 1.5f, $"{Name(id)}: unten breiter als oben ({low:0.0} gegen {high:0.0})");
            Assert.True(Extent(id).Size.W > Extent(id).Size.H * 1.6f, $"{Name(id)}: ein flacher Haufen, kein Turm");
            Assert.True(TilesOf(id).Contains(Part(part)), $"{Name(id)}: aus seinem Pulver");
        }
        // Salpeter: dünne Nadeln; Knochenmehl: Knochensplitter; Holzasche: Kohlereste; Dünger: weiße Kügelchen
        Assert.True(Models.ItemForm(ItemIds.Saltpeter)!.Count(b => b.Tile == Part(MaterialFormParts.Saltpeter) && b.Y1 - b.Y0 > 2.0f && b.X1 - b.X0 < 0.9f) >= 4, "Salpeter: Nadeln");
        Assert.True(TilesOf(ItemIds.BoneMeal).Contains(BlockRegistry.TileToolBone), "Knochenmehl mit Knochensplittern");
        Assert.True(TilesOf(ItemIds.WoodAsh).Contains(Part(MaterialFormParts.Charcoal)), "Holzasche mit Kohlestücken");
        Assert.True(TilesOf(ItemIds.Fertilizer).Contains(Part(MaterialFormParts.Lime)), "Dünger mit weißen Kügelchen");
        // Lehmputz: Lehmklumpen mit Strohhalmen; Tiermist: Ballen mit Stroh; Mörtel mit dem Strich der Kelle; Verdorbenes mit Blasen
        Assert.True(Models.ItemForm(ItemIds.Daub)!.Count(b => b.Tile == Part(MaterialFormParts.Straw)) >= 4, "Lehmputz mit Stroh");
        Assert.True(TilesOf(ItemIds.Manure).Contains(Part(MaterialFormParts.Straw)) && TilesOf(ItemIds.Manure).Contains(Part(MaterialFormParts.Manure)), "Tiermist mit Stroh");
        Assert.True(Models.ItemForm(ItemIds.Mortar)!.Any(b => b.Tile == Part(MaterialFormParts.Mortar) && b.RotY == 14), "Mörtel mit dem Strich der Kelle");
        Assert.True(Models.ItemForm(ItemIds.Rot)!.Count >= 20, "Verdorbenes: Haufen mit Blasen");
        // Potasche ist grob (Brocken, kein feines Pulver); Branntkalk ist Brocken, Kalk Pulver
        Assert.True(Models.ItemForm(ItemIds.Potash)!.Count(b => b.RotY != 0) >= 3, "Pottasche: grobe Brocken");

        // Ton: gerundete Klumpen aus Achteckscheiben, blau, rot, hell
        foreach (var (id, tile) in new[] { (ItemIds.ClayBall, BlockRegistry.TileClay), (ItemIds.RedClayBall, BlockRegistry.TileRedClay), (ItemIds.FireClay, BlockRegistry.TileFireClayFace) })
        {
            Assert.True(TilesOf(id).Contains(tile), $"{Name(id)}: aus seinem Ton");
            Assert.True(Models.ItemForm(id)!.Count(b => b.RotY % 45 == 0 && b.RotY != 0) >= 4, $"{Name(id)}: rund aus Achtecken");
        }
    }

    [Test]
    public static void BricksAreBricksAndSoftThingsAreWhatTheyAre()
    {
        // Ziegel: länglich, etwa 2:1:... ; roher mit gerundeten Kanten, gebrannter mit Mulde
        foreach (ushort id in new[] { ItemIds.RawBrick, ItemIds.Brick, ItemIds.RawFireBrick, ItemIds.FireBrick })
        {
            var s = Extent(id).Size;
            Assert.True(s.W > s.D * 1.8f && s.D > s.H * 1.2f && s.H >= 3.2f, $"{Name(id)}: Ziegelmaße: {s}");
        }
        Assert.True(Models.ItemForm(ItemIds.Brick)!.Count == 5 && Models.ItemForm(ItemIds.FireBrick)!.Count == 5, "gebrannte Ziegel: Block und Rand um die Mulde");
        Assert.True(Models.ItemForm(ItemIds.RawBrick)!.Count(b => b.Tile == Part(MaterialFormParts.Straw)) >= 3, "roher Ziegel: Strohhalme darauf");
        Assert.True(TilesOf(ItemIds.RawBrick).Contains(BlockRegistry.TileClay) && TilesOf(ItemIds.RawFireBrick).Contains(BlockRegistry.TileFireClayFace) && TilesOf(ItemIds.FireBrick).Contains(BlockRegistry.TileFireBrickFace), "Ziegel aus ihrem Ton");

        // Fell: vorn braun, hinten rosa, mit Läufen; Leder: eine flache Haut
        var hide = Models.ItemForm(ItemIds.Hide)!;
        Assert.True(TilesOf(ItemIds.Hide).Contains(Part(MaterialFormParts.HideFur)) && TilesOf(ItemIds.Hide).Contains(Part(MaterialFormParts.HideFlesh)), "Fell hat zwei Seiten");
        Assert.True(hide.Where(b => b.Tile == Part(MaterialFormParts.HideFur)).Min(b => b.Z0) > hide.Where(b => b.Tile == Part(MaterialFormParts.HideFlesh)).Max(b => b.Z0) - 0.01f, "das Fell liegt vorn, das Fleisch hinten");
        Assert.True(hide.Count(b => b.Tile == Part(MaterialFormParts.HideFur) && b.RotZ != 0) >= 4, "vier schiefe Läufe");
        var leather = Models.ItemForm(ItemIds.Leather)!;
        Assert.True(TilesOf(ItemIds.Leather).Contains(Part(MaterialFormParts.Leather)) && leather.Count(b => b.RotX != 0) >= 2 && Extent(ItemIds.Leather).Size.D < 2.5f, "Leder: eine flache Haut mit umgeschlagenen Ecken");

        // Feder, Stock, Feuerholz, Gras, Fasern, Garn
        var feather = Models.ItemForm(ItemIds.Feather)!;
        Assert.True(TilesOf(ItemIds.Feather).SetEquals([Part(MaterialFormParts.FeatherVane), Part(MaterialFormParts.FeatherShaft)]) && feather.Count >= 8 && Extent(ItemIds.Feather).Size.D < 1.2f, "Feder: Kiel und dünne Fahne");
        Assert.True(Extent(ItemIds.Feather).Size.H > 11 && Extent(ItemIds.Feather).Size.W > 6, "Feder: lang und schräg");
        var stick = Extent(ItemIds.Stick).Size;
        Assert.True(stick.W > 10 && stick.H > 6 && stick.D < 2.2f && TilesOf(ItemIds.Stick).Contains(Part(MaterialFormParts.Bark)) && TilesOf(ItemIds.Stick).Contains(BlockRegistry.TileWoodEnd), $"Stock: schräger Ast mit Rinde und Holz an den Enden: {stick}");
        var wood = Models.ItemForm(ItemIds.Firewood)!;
        Assert.True(TilesOf(ItemIds.Firewood).SetEquals([BlockRegistry.TileLogSide, BlockRegistry.TileSplit0, BlockRegistry.TileLogTop]) && wood.All(b => b.EndTile == BlockRegistry.TileLogTop || b.Y1 - b.Y0 < 1),
            "Feuerholz: ein gespaltenes Scheit mit Rinde, Spaltflächen und Jahresringen, nicht gebunden");
        var grass = Models.ItemForm(ItemIds.DryGrass)!;
        Assert.True(grass.Count(b => b.Tile == Part(MaterialFormParts.Straw) && b.RotZ != 0) >= 10 && grass.Select(b => MathF.Round(b.RotZ / 4)).Distinct().Count() >= 5, "Trockengras: gefächerte Halme");
        Assert.True(TilesOf(ItemIds.PlantFiber).Contains(Part(MaterialFormParts.FiberGreen)) && Models.ItemForm(ItemIds.PlantFiber)!.Count(b => b.RotZ != 0) >= 10, "Pflanzenfaser: geknickte Fäden");
        Assert.True(TilesOf(ItemIds.FlaxFibers).Contains(Part(MaterialFormParts.FlaxFibre)) && TilesOf(ItemIds.FlaxFibers).Contains(BlockRegistry.TileToolCord), "Flachs: Strähnen mit Zwirn");
        // Flachsfasern: ein Bündel, das quer liegt (10 bis 12 Pixel lang, 4 bis 5,5 dick), nicht wie Gras und Pflanzenfaser aufrecht, nicht rund wie das Garn
        var flax = Extent(ItemIds.FlaxFibers).Size;
        Assert.True(flax.W >= 10 && flax.W <= 12.6f && flax.H >= 4 && flax.H <= 5.6f && flax.D >= 3.6f && flax.D <= 5.6f, $"Flachsfasern: Bündel von 10 bis 12 Pixeln Länge und 4 bis 5 Dicke: {flax}");
        var strands = Models.ItemForm(ItemIds.FlaxFibers)!.Where(b => b.Tile == Part(MaterialFormParts.FlaxFibre)).ToList();
        Assert.True(strands.Count >= 8 && strands.All(b => b.RotZ is > 60 and < 120), $"Flachsfasern: mindestens acht Strähnen, alle quer gelegt ({strands.Count})");
        Assert.True(strands.Select(b => MathF.Round(b.RotZ / 3)).Distinct().Count() >= 5 && strands.Select(b => MathF.Round((b.Y1 - b.Y0) * 2)).Distinct().Count() >= 5, "Flachsfasern: Enden aufgefächert und ungleich lang");
        Assert.True(Models.ItemForm(ItemIds.FlaxFibers)!.Count(b => b.Tile == BlockRegistry.TileToolCord) >= 2, "Flachsfasern: mindestens eine Wicklung Zwirn");
        Assert.True(flax.W > Extent(ItemIds.DryGrass).Size.W + 1.5f && flax.W > flax.H * 2 && Extent(ItemIds.DryGrass).Size.H > Extent(ItemIds.DryGrass).Size.W, "Flachs liegt breit, Gras steht hoch");
        // am Boden (Maßstab 0,4) ist das Bündel von vorn gut zu sehen
        Assert.True(Covered(Models.Item(ItemIds.FlaxFibers), 0) * 256f / (96 * 96) >= 28, "Flachsfasern: von vorn mindestens 28 Pixel² zu sehen");
        Assert.True(TilesOf(ItemIds.Cordage).SetEquals([BlockRegistry.TileToolCord, BlockRegistry.TileToolWood]) && Models.ItemForm(ItemIds.Cordage)!.Count >= 16, "Flachszwirn: auf ein Stöckchen gewickelt");
    }

    [Test]
    public static void ClothSailsBambooBoneAndWaxHaveTheirShape()
    {
        // Leinen: aufgerollter Ballen mit hängendem Ende; Segel: Rahmen und Tuch in Bahnen; das große aus Eisen
        int linen = HealingParts.Tile(HealingParts.Linen);
        Assert.True(TilesOf(ItemIds.Linen).Contains(linen) && Models.ItemForm(ItemIds.Linen)!.Count(b => b.RotX != 0) >= 3, "Leinen: Rolle aus Leinen");
        var sail = Models.ItemForm(ItemIds.Sail)!;
        Assert.True(TilesOf(ItemIds.Sail).Contains(Part(MaterialFormParts.Canvas)) && TilesOf(ItemIds.Sail).Contains(BlockRegistry.TileToolWood), "Segel: Segeltuch im Holzrahmen");
        Assert.True(sail.Count(b => b.Tile == Part(MaterialFormParts.Canvas)) == 3 && sail.Select(b => MathF.Round(b.Z1, 1)).Distinct().Count() >= 3, "Segel: drei Bahnen, die mittlere gewölbt");
        Assert.True(TilesOf(ItemIds.LargeSail).Contains(Part(MaterialFormParts.CanvasHeavy)) && TilesOf(ItemIds.LargeSail).Contains(ToolMaterials.SurfaceTile(Metal.Iron)) && !TilesOf(ItemIds.LargeSail).Contains(BlockRegistry.TileToolWood), "großes Segel: derbes Tuch im Eisenrahmen");
        Assert.True(Extent(ItemIds.LargeSail).Size.W > Extent(ItemIds.Sail).Size.W && Extent(ItemIds.Sail).Size.D < 2 && Extent(ItemIds.LargeSail).Size.D < 2.4f, "das große Segel ist größer, beide stehen flach");

        // Bambus: fünf Rohre mit Knoten, gebunden und gefächert
        var bamboo = Models.ItemForm(ItemIds.BambooStakes)!;
        Assert.True(bamboo.Count(b => b.Tile == Part(MaterialFormParts.BambooCane) && b.Y1 - b.Y0 > 8) == 5 && bamboo.Count(b => b.Tile == Part(MaterialFormParts.BambooNode) && b.Y1 - b.Y0 < 1) == 10, "Bambus: fünf Rohre mit je zwei Knoten");
        Assert.True(bamboo.Select(b => MathF.Round(b.RotZ)).Distinct().Count() >= 5 && TilesOf(ItemIds.BambooStakes).Contains(BlockRegistry.TileToolCord), "Bambus: gefächert und gebunden");
        // Knochen: Schaft und vier Knorpelköpfe, schräg
        var bone = Models.ItemForm(ItemIds.Bone)!;
        Assert.True(bone.Count == 5 && TilesOf(ItemIds.Bone).SetEquals([BlockRegistry.TileToolBone]) && bone.All(b => b.RotZ != 0) && Extent(ItemIds.Bone).Size.W > 10, "Knochen: Schaft mit zwei geteilten Gelenken, schräg");
        // Wachs
        var wax = Models.ItemForm(ItemIds.Beeswax)!;
        Assert.True(TilesOf(ItemIds.Beeswax).Contains(Part(MaterialFormParts.WaxTop)) && TilesOf(ItemIds.Beeswax).Contains(Part(MaterialFormParts.WaxCake)) && wax.Count >= 9, "Bienenwachs: Kuchen mit Wabenmuster");
        Assert.True(Extent(ItemIds.Beeswax).Size.W > Extent(ItemIds.Beeswax).Size.H * 2, "Wachskuchen flach und rund");

        // Kettenringe: das Geflecht vom Amboss, flach und mit Löchern; Plättchen: ein einzelnes, quadratisch, oben zwei Löcher für die Schnur
        var mesh = Models.Item(ItemIds.ChainRings0);
        var rings = Extent(ItemIds.ChainRings0).Size;
        Assert.True(MathF.Abs(rings.W - rings.H) < 0.1f && rings.D < 1.5f, $"Kettenringe: ein flaches Geflecht: {rings}");
        float share = Covered(mesh, 0) * 256f / (96 * 96) / (rings.W * rings.H);
        Assert.True(share is > 0.55f and < 0.85f, $"Kettenringe: Löcher zwischen den Ringen ({share:P0} gedeckt)");
        var platelet = Extent(ItemIds.Platelets0).Size;
        Assert.True(MathF.Abs(platelet.W - platelet.H) < 0.1f && platelet.D < platelet.W * 0.5f, $"Plättchen: eine kleine Platte: {platelet}");
        Assert.True(Models.ItemForm(ItemIds.Platelets0)!.Count(b => b.Tile == Part(MaterialFormParts.DarkHole)) == 2, "Plättchen: zwei Löcher");
    }
}
