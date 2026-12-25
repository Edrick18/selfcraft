using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Nahrung als richtige Körper (<c>Models.FormsFood*.cs</c>, Kacheln in <c>TextureAtlas.FormsFood*.cs</c>): jedes Lebensmittel hat eine Form aus Quadern statt eines
/// ausgestanzten Bildes, liegt im Block, ist klein und erkennbar, nach seinem Stoff gemalt, flimmert nicht und ist in der Hand beim Essen gut zu sehen.
/// </summary>
public static class ItemFormsFoodTests
{
    private static IEnumerable<ushort> Ids => Models.FoodFormIds;

    private static string NameOf(ushort id) => ItemRegistry.Get(id).Name;

    /// <summary>Alle Gegenstände der Gruppe: die Lebensmittel (außer Becher, Eintöpfe, Heilmittel) und die Zutaten ohne Nahrungsmerkmal (Ei, Mehl, Teig, frischer Käse …).</summary>
    private static readonly ushort[] Expected =
    [
        ItemIds.RawMeat, ItemIds.CookedMeat, ItemIds.RawPoultry, ItemIds.CookedPoultry, ItemIds.Egg, ItemIds.FertileEgg, ItemIds.CookedEgg, ItemIds.Tallow,
        ItemIds.Berries, ItemIds.Grapes, ItemIds.Carrot, ItemIds.Parsnip, ItemIds.Onion, ItemIds.Turnip, ItemIds.Cabbage, ItemIds.Fennel, ItemIds.Licorice,
        ItemIds.Soybean, ItemIds.Peanut, ItemIds.CassavaRaw, ItemIds.CassavaSoaked, ItemIds.Cassava,
        ItemIds.Pineapple, ItemIds.PineappleSlice, ItemIds.PineappleSeeds, ItemIds.Pumpkin, ItemIds.PumpkinSlice,
        ItemIds.Wheat, ItemIds.RoastedGrain, ItemIds.Rye, ItemIds.Amaranth, ItemIds.Rice, ItemIds.Sunflower, ItemIds.FlaxGrain, ItemIds.SoakedGrain, ItemIds.Malt,
        ItemIds.Flour, ItemIds.Dough, ItemIds.Bread, ItemIds.Loaf, ItemIds.BreadSlice, ItemIds.Sandwich, ItemIds.OpenBread,
        ItemIds.RawPie, ItemIds.Pie, ItemIds.PieSlice, ItemIds.RawCake, ItemIds.Cake, ItemIds.CakeSlice,
        ItemIds.Quark, ItemIds.CheeseYoung, ItemIds.Cheese, ItemIds.Honeycomb,
    ];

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

    /// <summary>Ausdehnung des Stücks in Pixeln (Breite, Höhe, Tiefe) und seine Grenzen in Blöcken, wie das Netz von <c>Models.Item</c> sie hat.</summary>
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

    /// <summary>Mittlere Farbe der Form: die Farben ihrer Kacheln, nach Rauminhalt der Quader gewichtet.</summary>
    private static (double R, double G, double B) FormColour(ushort id)
    {
        double r = 0, g = 0, b = 0, w = 0;
        foreach (var box in Models.ItemForm(id)!)
        {
            double v = (box.X1 - box.X0) * (box.Y1 - box.Y0) * (box.Z1 - box.Z0);
            var c = Average(box.Tile);
            r += c.R * v; g += c.G * v; b += c.B * v; w += v;
        }
        return (r / w, g / w, b / w);
    }

    private static string Signature(ushort id, bool withTiles) =>
        string.Join(";", Models.ItemForm(id)!.Select(b => $"{b.X0:0.#},{b.Y0:0.#},{b.Z0:0.#},{b.X1:0.#},{b.Y1:0.#},{b.Z1:0.#},{(withTiles ? b.Tile : 0)},{b.RotX:0},{b.RotY:0},{b.RotZ:0}").Order());

    // ---------------- Formen ----------------

    [Test]
    public static void TheListIsCompleteAndHasNoVesselsHealingOrSeeds()
    {
        Assert.Equal(Expected.Length, Ids.Count(), "so viele Gegenstände mit Form");
        Assert.Equal(Expected.Length, Ids.Distinct().Count(), "jeder nur einmal");
        foreach (ushort id in Expected) Assert.True(Ids.Contains(id), $"{(ItemRegistry.Exists(id) ? NameOf(id) : id.ToString())}: steht in der Liste");
        foreach (ushort id in Ids) Assert.True(ItemRegistry.Exists(id), $"{id}: gibt es");

        // alles, was ein Lebensmittel ist (Nahrungsmerkmal), steht in der Liste, außer Getränke im Becher, Eintöpfe in Topf und Schüssel und die Heilmittel (anderes Team)
        foreach (var d in ItemRegistry.All.Where(d => d.IsFood && d.Heal is null))
        {
            if (Selfcraft.Core.World.Modern.GroupOf(d.Id) is not null) // Fischfilets: Die Gruppen der Moderne formen ihre Gegenstände selbst (Models.<Gruppe>.cs)
            {
                Assert.True(Models.ModernItem(d.Id).Count >= 3 && !Ids.Contains(d.Id), $"{d.Name}: eigene Form in seiner Gruppe");
                continue;
            }
            if (StuffItems.Is(d.Id) || Selfcraft.Core.World.BlockIds.IsMushroom(d.Id)) // Stoffe aus der Natur (Models.Stuffs.cs) und Pilze (Models.FormsPlant.cs)
            {
                Assert.True(Models.ItemForm(d.Id) is { Count: >= 3 } && !Ids.Contains(d.Id), $"{d.Name}: eigene Form in seiner Gruppe");
                continue;
            }
            bool vessel = d.Name.StartsWith("Becher", StringComparison.Ordinal) || Cooking.IsPotMeal(d.Id) || Cooking.IsBowlMeal(d.Id);
            Assert.True(vessel || Ids.Contains(d.Id), $"{d.Name}: ein Lebensmittel ohne Form");
            Assert.True(!vessel || !Ids.Contains(d.Id), $"{d.Name}: ein Gefäß gehört nicht in diese Gruppe");
        }
        // Samen und Saat sind Sache der Pflanzen (die Ananaskrone ist der einzige „Samen“ unter den Speisen, sie ist die Frucht)
        foreach (var d in ItemRegistry.All.Where(d => d.Key.EndsWith("_seeds", StringComparison.Ordinal) && d.Id != ItemIds.PineappleSeeds && d.Id != ItemIds.PumpkinSeeds))
            Assert.True(!Ids.Contains(d.Id), $"{d.Name}: Samen gehören nicht in diese Gruppe");
        Assert.True(!Ids.Contains(ItemIds.Beeswax), "Bienenwachs ist keine Nahrung");
    }

    [Test]
    public static void EveryFoodItemHasABodyNotAFlatPicture()
    {
        foreach (ushort id in Ids)
        {
            string name = NameOf(id);
            var boxes = Models.ItemForm(id);
            Assert.True(boxes is { Count: >= 3 }, $"{name}: hat eine Form aus Quadern");
            Assert.True(boxes!.Count <= 40, $"{name}: höchstens 40 Quader ({boxes.Count})");
            var m = Models.Item(id);
            Assert.True(!m.IsEmpty, $"{name}: Form nicht leer");
            int triangles = m.Indices.Count / 3;
            Assert.True(triangles >= 12, $"{name}: mindestens zwölf Dreiecke ({triangles})");
            Assert.True(triangles > 36, $"{name}: mehr als drei Quader, ein Bild ist es nicht mehr ({triangles})");
            // das Netz sind genau die Quader, kein ausgestanztes Bild darüber
            Assert.Equal(boxes.Sum(b => b.Cross ? 8 : 24), m.VertexCount, $"{name}: das Netz ist der Körper");
            Assert.True(!boxes.Any(b => b.Cross), $"{name}: keine gekreuzten Bilder");
            Assert.True(Models.HasForm(id), $"{name}: HasForm");
            Assert.True(!Models.IsExtruded(id), $"{name}: wird nicht mehr ausgestanzt");
            Assert.True(Models.Tool(id) is null && Models.Shield(id) is null && Models.HealingForm(id) is null, $"{name}: kein Werkzeug, Schild oder Heilmittel");
            // ItemLook (Hand und Boden rechnen damit) bleibt wie es war: flach, mit dem Maßstab der flachen Dinge
            Assert.Equal(ItemLook.Flat, Models.LookOf(id), $"{name}: ItemLook unverändert");
        }
    }

    [Test]
    public static void FormsLieInsideTheBlockAreSmallAndSitInTheMiddle()
    {
        foreach (ushort id in Ids)
        {
            var (size, box) = Extent(id);
            string name = NameOf(id), at = $"{name}: {size.W:0.0} × {size.H:0.0} × {size.D:0.0} px";
            const float eps = 1e-4f;
            Assert.True(box.X0 >= -0.5f - eps && box.X1 <= 0.5f + eps && box.Y0 >= -0.5f - eps && box.Y1 <= 0.5f + eps && box.Z0 >= -0.5f - eps && box.Z1 <= 0.5f + eps,
                $"{at}: liegt im Block (−0,5 bis 0,5), ist aber {box}");
            // um die Mitte gebaut: sonst taumelt das Stück am Boden und sitzt schief in der Hand
            Assert.True(MathF.Abs((box.X0 + box.X1) / 2) < 0.02f && MathF.Abs((box.Y0 + box.Y1) / 2) < 0.02f && MathF.Abs((box.Z0 + box.Z1) / 2) < 0.02f,
                $"{at}: nicht um die Mitte gebaut ({(box.X0 + box.X1) / 2:0.000}, {(box.Y0 + box.Y1) / 2:0.000}, {(box.Z0 + box.Z1) / 2:0.000})");
            // am Boden etwa 0,4 Block (6 bis 12 Pixel längste Kante); nichts wird größer als ein Kürbis oder ein Laib
            float longest = MathF.Max(size.W, MathF.Max(size.H, size.D)), shortest = MathF.Min(size.W, MathF.Min(size.H, size.D));
            Assert.True(longest >= 6f && longest <= 13f, $"{at}: längste Kante 6 bis 13 Pixel");
            // dicker als das ausgestanzte Bild von früher (ein Pixel)
            Assert.True(shortest >= 2.0f, $"{at}: nicht dünner als zwei Pixel");
        }
        // ein paar Gegenstände im Einzelnen: wie sie stehen oder liegen
        var slice = Extent(ItemIds.BreadSlice).Size;
        Assert.True(slice.H >= 8.5f && slice.W >= 8.5f && slice.D <= 3f, $"die Brotscheibe steht aufrecht und ist dünn: {slice}");
        var loaf = Extent(ItemIds.Loaf).Size;
        Assert.True(loaf.W >= 11f && loaf.H <= 6f && loaf.D >= 6f, $"der Laib liegt lang gestreckt: {loaf}");
        var pie = Extent(ItemIds.Pie).Size;
        Assert.True(pie.W >= 10f && pie.H <= 5f && MathF.Abs(pie.W - pie.D) < 1f, $"die Pastete ist rund und flach: {pie}");
        var ring = Extent(ItemIds.PineappleSlice).Size;
        Assert.True(ring.W >= 7.5f && ring.H <= 3f && MathF.Abs(ring.W - ring.D) < 1f, $"die Ananasscheibe liegt als Ring: {ring}");
        var pineapple = Extent(ItemIds.Pineapple).Size;
        Assert.True(pineapple.H > pineapple.W + 2.5f, $"die Ananas ist höher als breit (Krone): {pineapple}");
        foreach (ushort bird in new[] { ItemIds.RawPoultry, ItemIds.CookedPoultry })
        {
            var b = Extent(bird).Size;
            Assert.True(b.W >= 10.5f && b.D >= 8.5f && b.H >= 5.5f, $"{NameOf(bird)}: ein ganzer Vogel, keine flache Platte: {b}");
        }
        Assert.True(Extent(ItemIds.Pumpkin).Size.W > Extent(ItemIds.Pineapple).Size.W + 2f, "der Kürbis ist der breiteste Gegenstand dieser Art");
    }

    [Test]
    public static void NoBoxIsTooThinAndNothingFlickers()
    {
        foreach (ushort id in Ids)
        {
            string name = NameOf(id);
            var m = Models.Item(id);
            var labels = Enumerable.Range(0, m.VertexCount / 4).Select(q => $"#{q / 6}").ToList();
            var hits = FlickerTests.Pairs(m, labels).ToList();
            Assert.True(hits.Count == 0, $"{name}: flimmernde Flächen: {(hits.Count > 0 ? hits[0] : "")}");
            // jeder Quader hat in allen drei Richtungen Ausdehnung, nicht unter 0,4 Pixel (sonst flimmert er mit seiner Rückseite)
            foreach (var b in Models.ItemForm(id)!)
                Assert.True(b.X1 - b.X0 >= 0.39f && b.Y1 - b.Y0 >= 0.39f && b.Z1 - b.Z0 >= 0.39f, $"{name}: ein Quader ist dünner als 0,4 Pixel: {b}");
        }
    }

    [Test]
    public static void EachFamilyLooksDifferentAndEveryStateIsVisiblyDifferent()
    {
        // keine zwei Gegenstände haben dieselbe Form samt Kacheln
        var seen = new Dictionary<string, string>();
        foreach (ushort id in Ids)
            Assert.True(seen.TryAdd(Signature(id, true), NameOf(id)), $"{NameOf(id)}: dieselbe Form wie {(seen.TryGetValue(Signature(id, true), out var other) ? other : "?")}");

        // Familien: so viele verschiedene Umrisse (ohne die Kacheln) – Körner sind ein Haufen, Maniok eine Wurzel, der Vogel, die Eier und die Erdnüsse je eine Familie
        int families = Ids.Select(id => Signature(id, false)).Distinct().Count();
        Assert.True(families >= 34, $"mindestens 34 verschiedene Umrisse, es sind {families}");

        // Zustände derselben Sache: roh und gebraten, ungebacken und gebacken, frisch und eingeweicht, geröstet und gekeimt: die Farbe der Form unterscheidet sich deutlich
        (ushort A, ushort B)[] pairs =
        [
            (ItemIds.RawMeat, ItemIds.CookedMeat), (ItemIds.RawPoultry, ItemIds.CookedPoultry), (ItemIds.Egg, ItemIds.FertileEgg), (ItemIds.Egg, ItemIds.CookedEgg),
            (ItemIds.CassavaRaw, ItemIds.CassavaSoaked), (ItemIds.CassavaSoaked, ItemIds.Cassava), (ItemIds.CassavaRaw, ItemIds.Cassava),
            (ItemIds.RawPie, ItemIds.Pie), (ItemIds.RawCake, ItemIds.Cake), (ItemIds.Flour, ItemIds.Dough), (ItemIds.CheeseYoung, ItemIds.Cheese),
            (ItemIds.Wheat, ItemIds.RoastedGrain), (ItemIds.Wheat, ItemIds.SoakedGrain), (ItemIds.Wheat, ItemIds.Malt), (ItemIds.RoastedGrain, ItemIds.Malt),
            (ItemIds.PieSlice, ItemIds.CakeSlice), (ItemIds.Pie, ItemIds.Cake), (ItemIds.Carrot, ItemIds.Parsnip), (ItemIds.Wheat, ItemIds.Rice), (ItemIds.Rye, ItemIds.FlaxGrain),
            (ItemIds.Bread, ItemIds.Loaf), (ItemIds.Sandwich, ItemIds.OpenBread), (ItemIds.Berries, ItemIds.Grapes), (ItemIds.Pineapple, ItemIds.PineappleSeeds),
        ];
        foreach (var (a, b) in pairs)
        {
            var ca = FormColour(a); var cb = FormColour(b);
            double dist = Math.Sqrt((ca.R - cb.R) * (ca.R - cb.R) + (ca.G - cb.G) * (ca.G - cb.G) + (ca.B - cb.B) * (ca.B - cb.B));
            bool otherShape = Signature(a, false) != Signature(b, false);
            Assert.True(otherShape || dist >= 18, $"{NameOf(a)} und {NameOf(b)}: gleiche Form, aber kaum andere Farbe (Abstand {dist:0})");
        }
        // gebackenes ist keine rohe Masse: das rohe ist heller und blasser als das gebackene
        Assert.True(FormColour(ItemIds.RawPie).R > FormColour(ItemIds.Pie).R + 5 && FormColour(ItemIds.RawPie).B > FormColour(ItemIds.Pie).B + 10, "rohe Pastete blass, gebackene goldbraun");
        Assert.True(FormColour(ItemIds.RawMeat).R > FormColour(ItemIds.RawMeat).G * 1.6 && FormColour(ItemIds.CookedMeat).G > FormColour(ItemIds.RawMeat).G + 20, "rohes Fleisch rot, gebratenes braun");
        // frischer Käse ist ein blasser, ganzer Laib ohne Tuch und Schnur (das Leinen bekommt man zurück), der reife ein gelber mit Anschnitt
        Assert.True(TilesOf(ItemIds.CheeseYoung).Distinct().SequenceEqual([FoodParts.Tile(FoodParts.CheeseFresh)]), "frischer Käse: nur Käse");
        var (fresh, ripe) = (FormColour(ItemIds.CheeseYoung), FormColour(ItemIds.Cheese));
        Assert.True(fresh.R > ripe.R && fresh.B > ripe.B + 60 && fresh.R - fresh.B < 70, $"frisch blass ({fresh.R:0}, {fresh.G:0}, {fresh.B:0}), reif gelb ({ripe.R:0}, {ripe.G:0}, {ripe.B:0})");
        Assert.True(TilesOf(ItemIds.Cheese).Contains(FoodParts.Tile(FoodParts.CheeseRind)) && TilesOf(ItemIds.Cheese).Contains(FoodParts.Tile(FoodParts.CheeseCut)), "Käse: Rinde und Anschnitt");
    }

    // ---------------- Vogel und Erdnüsse ----------------

    /// <summary>Wie viele Bildpunkte die Form überdeckt, wenn man sie von der Seite (<paramref name="yaw"/>) und von oben (<paramref name="pitch"/>) ansieht; ein Block ist <paramref name="px"/> Bildpunkte breit.</summary>
    private static (int Area, int W, int H) Silhouette(ushort id, float yaw, float pitch, int px)
    {
        var m = Models.Item(id);
        float cy = MathF.Cos(yaw * MathF.PI / 180), sy = MathF.Sin(yaw * MathF.PI / 180), cp = MathF.Cos(pitch * MathF.PI / 180), sp = MathF.Sin(pitch * MathF.PI / 180);
        int n = m.VertexCount;
        var X = new float[n]; var Y = new float[n];
        for (int i = 0; i < n; i++)
        {
            float x = m.Positions[i * 3], y = m.Positions[i * 3 + 1], z = m.Positions[i * 3 + 2];
            float xr = x * cy + z * sy, zr = -x * sy + z * cy;
            float y2 = y * cp - zr * sp;
            X[i] = xr * px + 64; Y[i] = 64 - y2 * px;
        }
        var on = new bool[128 * 128];
        for (int t = 0; t + 2 < m.Indices.Count; t += 3)
        {
            int a = m.Indices[t], b = m.Indices[t + 1], c = m.Indices[t + 2];
            float den = (Y[b] - Y[c]) * (X[a] - X[c]) + (X[c] - X[b]) * (Y[a] - Y[c]);
            if (MathF.Abs(den) < 1e-6f) continue;
            for (int y = Math.Max(0, (int)MathF.Min(Y[a], MathF.Min(Y[b], Y[c]))); y <= Math.Min(127, (int)MathF.Max(Y[a], MathF.Max(Y[b], Y[c]))); y++)
            for (int x = Math.Max(0, (int)MathF.Min(X[a], MathF.Min(X[b], X[c]))); x <= Math.Min(127, (int)MathF.Max(X[a], MathF.Max(X[b], X[c]))); x++)
            {
                float l0 = ((Y[b] - Y[c]) * (x + 0.5f - X[c]) + (X[c] - X[b]) * (y + 0.5f - Y[c])) / den;
                float l1 = ((Y[c] - Y[a]) * (x + 0.5f - X[c]) + (X[a] - X[c]) * (y + 0.5f - Y[c])) / den;
                if (l0 >= 0 && l1 >= 0 && 1 - l0 - l1 >= 0) on[y * 128 + x] = true;
            }
        }
        int area = 0, x0 = 128, x1 = -1, y0 = 128, y1 = -1;
        for (int y = 0; y < 128; y++)
        for (int x = 0; x < 128; x++)
            if (on[y * 128 + x]) { area++; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        return (area, x1 - x0 + 1, y1 - y0 + 1);
    }

    [Test]
    public static void PoultryIsAWholeBirdWithLegsWingsAndABreast()
    {
        foreach (ushort id in new[] { ItemIds.RawPoultry, ItemIds.CookedPoultry })
        {
            string name = NameOf(id);
            bool cooked = id == ItemIds.CookedPoultry;
            int skin = FoodParts.Tile(cooked ? FoodParts.CookedPoultry : FoodParts.RawPoultry), edge = FoodParts.Tile(cooked ? FoodParts.PoultryCrisp : FoodParts.PoultryDeep), bone = FoodParts.Tile(FoodParts.Bone);
            var boxes = Models.ItemForm(id)!;
            Assert.True(boxes.Count >= 18, $"{name}: Rumpf, Keulen und Flügel sind mehrere Quader ({boxes.Count})");
            // zwei Keulen: auf jeder Seite des Rumpfs (Mitte 8) ein Knochenschaft und ein Gelenkknopf, hell
            var bones = boxes.Where(b => b.Tile == bone).ToList();
            Assert.Equal(4, bones.Count, $"{name}: zwei Keulen mit Knochenschaft und Knopf");
            Assert.Equal(2, bones.Count(b => (b.Z0 + b.Z1) / 2 < 8), $"{name}: eine Keule links");
            Assert.Equal(2, bones.Count(b => (b.Z0 + b.Z1) / 2 > 8), $"{name}: eine Keule rechts");
            float cz = (boxes.Min(b => b.Z0) + boxes.Max(b => b.Z1)) / 2;
            foreach (var b in bones.Where(b => (b.Z0 + b.Z1) / 2 < cz)) Assert.True(bones.Any(o => MathF.Abs(o.X0 - b.X0) < 0.01f && MathF.Abs((o.Z0 + o.Z1) / 2 - (2 * cz - (b.Z0 + b.Z1) / 2)) < 0.01f), $"{name}: die Keulen liegen spiegelbildlich");
            // Knochenenden ragen aus dem Rumpf heraus: der Knopf liegt hinter (kleineres X als) allem anderen
            float rear = bones.Min(b => b.X0), bodyRear = boxes.Where(b => b.Tile == skin).Min(b => b.X0);
            Assert.True(rear < bodyRear - 1.5f, $"{name}: die Knochenenden ragen hinten heraus ({rear:0.0} gegen {bodyRear:0.0})");
            // Flügel: je Seite ein Quader in der Hautfarbe, hoch am Rumpf, dazu die dunkle Spitze; außerdem Hals und Bürzel in der Kantenfarbe
            var edges = boxes.Where(b => b.Tile == edge).ToList();
            Assert.True(edges.Count >= 5, $"{name}: Flügelspitzen, Hals, Bürzel und Unterseite in der Kantenfarbe ({edges.Count})");
            Assert.True(edges.Count(b => b.Y0 > 4f) >= 2, $"{name}: beide Flügelspitzen sitzen hoch am Rumpf");
            // der Rumpf wölbt sich: oben schmaler als in der Mitte, die Brust vorn (größeres X) ist der höchste Punkt
            var body = boxes.Where(b => b.Tile == skin && b.Z1 - b.Z0 > 2.6f && b.X1 - b.X0 > 3f).OrderBy(b => b.Y0).ToList();
            Assert.True(body.Count >= 4, $"{name}: Rumpf in mindestens vier Lagen");
            Assert.True(body[^1].Z1 - body[^1].Z0 < body[body.Count / 2].Z1 - body[body.Count / 2].Z0 - 1.5f && body[^1].X1 - body[^1].X0 < body[0].X1 - body[0].X0 - 3f, $"{name}: oben schmaler (Brustwölbung)");
            Assert.True((body[^1].X0 + body[^1].X1) / 2 > (body[0].X0 + body[0].X1) / 2 + 1.5f, $"{name}: die Brust liegt vorn");
            var top = boxes.MaxBy(b => b.Y1)!;
            Assert.True(top.Tile == skin && top.Y1 - boxes.Min(b => b.Y0) >= 5.5f, $"{name}: höchste Stelle ist die Brust");
            // aus fünf Richtungen gesehen (auch klein, etwa 40 Bildpunkte): eine Gestalt mit Umriss, keine flache Platte
            foreach (var (yaw, pitch) in new[] { (0f, 0f), (90f, 0f), (-35f, 25f), (35f, 25f), (180f, 25f), (0f, 80f) })
            {
                var (area, w, h) = Silhouette(id, yaw, pitch, 56);
                Assert.True(area >= 420, $"{name} bei {yaw}/{pitch}: zu klein ({area})");
                Assert.True(w >= 26 && h >= 22, $"{name} bei {yaw}/{pitch}: {w} × {h} Bildpunkte, nur ein Streifen");
                // der Umriss hat Einbuchtungen (Keulen, Flügel, Hals): er füllt sein Rechteck nicht ganz aus
                Assert.True(area <= 0.92f * w * h, $"{name} bei {yaw}/{pitch}: Umriss ist ein Rechteck ({area} von {w * h})");
            }
            var (_, sw, sh) = Silhouette(id, 90f, 0f, 56);
            Assert.True(sh * 1.0f >= 0.45f * sw, $"{name}: von vorn so hoch wie breit genug ({sw} × {sh})");
        }
        // roher und gebratener Vogel haben dieselbe Gestalt, aber andere Haut
        Assert.Equal(Models.ItemForm(ItemIds.RawPoultry)!.Count, Models.ItemForm(ItemIds.CookedPoultry)!.Count, "dieselbe Gestalt");
        Assert.True(FormColour(ItemIds.RawPoultry).R > FormColour(ItemIds.CookedPoultry).R - 5 && FormColour(ItemIds.RawPoultry).B > FormColour(ItemIds.CookedPoultry).B + 60, "roh blassrosa, gebraten goldbraun");
    }

    [Test]
    public static void PeanutsAreWaistedPodsAndOneIsBrokenOpenWithTwoKernels()
    {
        var boxes = Models.ItemForm(ItemIds.Peanut)!;
        int shell = FoodParts.Tile(FoodParts.PeanutShell), kernel = FoodParts.Tile(FoodParts.PeanutKernel), inner = FoodParts.Tile(FoodParts.PeanutInner);
        Assert.True(boxes.Count >= 20 && boxes.Count <= 40, $"Erdnüsse: {boxes.Count} Quader");
        // Schoten: Quader gleicher Drehung um denselben Drehpunkt
        var pods = boxes.Where(b => b.Tile == shell).GroupBy(b => (MathF.Round(b.RotY), MathF.Round(b.Ox * 10), MathF.Round(b.Oz * 10))).ToList();
        Assert.Equal(3, pods.Count, "drei Schoten");
        Assert.True(pods.Select(g => g.Key.Item1).Distinct().Count() == 3, "in drei verschiedenen Winkeln");
        var angles = pods.Select(g => g.Key.Item1).ToList();
        Assert.True(angles.Max() - angles.Min() >= 60, $"die Schoten liegen kreuz und quer: {string.Join(", ", angles)}");
        var closed = pods.Where(g => g.Count() == 5).ToList();
        Assert.Equal(2, closed.Count, "zwei geschlossene Schoten");
        foreach (var g in closed)
        {
            var parts = g.OrderBy(b => b.X0).ToList();
            float[] h = parts.Select(b => b.Y1 - b.Y0).ToArray(), len = parts.Select(b => b.X1 - b.X0).ToArray(), th = parts.Select(b => b.Z1 - b.Z0).ToArray();
            // dick, schmal, dick: die Taille ist deutlich dünner als beide Wülste, in der Höhe und in der Tiefe
            Assert.True(h[2] <= h[1] * 0.70f && h[2] <= h[3] * 0.70f && th[2] <= th[1] * 0.70f && th[2] <= th[3] * 0.70f, $"Schote bei {g.Key.Item1}°: Taille nicht schmal genug ({string.Join(" ", h.Select(v => v.ToString("0.0")))})");
            // die Enden sind abgestuft: kleiner als der Wulst daneben
            Assert.True(h[0] <= h[1] * 0.70f && h[4] <= h[3] * 0.70f, $"Schote bei {g.Key.Item1}°: Enden nicht abgestuft");
            float total = parts[^1].X1 - parts[0].X0;
            Assert.True(total >= 7.5f && total <= 9f, $"Schote bei {g.Key.Item1}°: Länge {total:0.0} Pixel");
            Assert.True(len[1] >= 2f && len[3] >= 2f && len[2] <= 1.8f, $"Schote bei {g.Key.Item1}°: zwei Wülste mit kurzer Taille");
        }
        // die zweite liegt auf der ersten (höher), die aufgebrochene am Boden
        Assert.True(closed.Max(g => g.Min(b => b.Y0)) > closed.Min(g => g.Min(b => b.Y0)) + 1.5f, "eine Schote liegt auf der anderen");
        var open = pods.Single(g => g.Count() > 5).ToList();
        Assert.True(open.Count >= 9 && open.Min(b => b.Y0) <= closed.Min(g => g.Min(b => b.Y0)) + 0.01f, "die offene Schale liegt unten");
        // darin genau zwei Kerne (je ein Körper und ein Deckel) mit rotbrauner Kachel, in der Schale (nicht daneben)
        var ker = boxes.Where(b => b.Tile == kernel).ToList();
        Assert.Equal(4, ker.Count, "zwei Kerne aus je zwei Quadern");
        var (sx0, sx1) = (open.Min(b => b.X0), open.Max(b => b.X1));
        var (sz0, sz1) = (open.Min(b => b.Z0), open.Max(b => b.Z1));
        foreach (var k in ker) Assert.True((k.X0 + k.X1) / 2 > sx0 && (k.X0 + k.X1) / 2 < sx1 && (k.Z0 + k.Z1) / 2 > sz0 && (k.Z0 + k.Z1) / 2 < sz1, "ein Kern liegt in der offenen Schote");
        Assert.True(ker.All(k => k.RotY == open[0].RotY), "die Kerne liegen in Richtung der offenen Schote");
        Assert.True(boxes.Any(b => b.TopTile == inner), "innen zeigt die aufgebrochene Schale ihr helles Inneres");
        // viele verschiedene Größen, kein Haufen gleicher Würfel
        int sizes = boxes.Select(b => $"{b.X1 - b.X0:0.#}/{b.Y1 - b.Y0:0.#}/{b.Z1 - b.Z0:0.#}").Distinct().Count();
        Assert.True(sizes >= 10, $"mindestens zehn verschiedene Quadergrößen, es sind {sizes}");
        // klein und von allen Seiten gesehen: der Umriss ist ein lockerer Haufen aus länglichen Teilen, kein ausgefülltes Rechteck
        foreach (var (yaw, pitch) in new[] { (0f, 0f), (-35f, 25f), (35f, 25f), (180f, 25f), (0f, 75f), (90f, 40f) })
        {
            var (area, w, h) = Silhouette(ItemIds.Peanut, yaw, pitch, 56);
            Assert.True(area >= 250 && w >= 24, $"Erdnüsse bei {yaw}/{pitch}: zu klein ({area}, {w} × {h})");
        }
        var top = Silhouette(ItemIds.Peanut, 0, 75, 56);
        Assert.True(top.Area <= 0.80f * top.W * top.H, $"von oben sind es einzelne Schoten mit Lücken, kein ausgefülltes Feld ({top.Area} von {top.W * top.H})");
    }

    // ---------------- Kacheln ----------------

    [Test]
    public static void TilesAreRegisteredPaintedAndUsed()
    {
        Assert.True(FoodParts.Count <= BlockRegistry.FormFoodTiles, $"{FoodParts.Count} Kacheln passen in den Bereich ({BlockRegistry.FormFoodTiles})");
        Assert.Equal(BlockRegistry.TileForm0, BlockRegistry.TileFormFood0, "der Bereich der Nahrung ist der erste der Formen");
        Assert.True(BlockRegistry.TileFormFood0 + BlockRegistry.FormFoodTiles <= BlockRegistry.TileFormVessel0, "der Bereich der Nahrung überschneidet keinen anderen");
        Assert.Equal(BlockRegistry.TileFormFood0 + 5, FoodParts.Tile(5), "Kachel k liegt k hinter dem Anfang des Bereichs");

        var seen = new HashSet<string>();
        var used = new HashSet<int>();
        foreach (ushort id in Ids) used.UnionWith(TilesOf(id));
        for (int k = 0; k < FoodParts.Count; k++)
        {
            int tile = FoodParts.Tile(k);
            var rgba = TextureAtlas.BuildTileRgba(tile);
            int solid = 0;
            double sum = 0, sum2 = 0;
            for (int i = 0; i < rgba.Length; i += 4)
            {
                Assert.True(!(rgba[i] == 255 && rgba[i + 1] == 0 && rgba[i + 2] == 255 && rgba[i + 3] == 255), $"Kachel {k}: Magenta, nicht gemalt");
                if (rgba[i + 3] >= 128) solid++;
                double light = 0.30 * rgba[i] + 0.59 * rgba[i + 1] + 0.11 * rgba[i + 2];
                sum += light; sum2 += light * light;
            }
            Assert.Equal(32 * 32, solid, $"Kachel {k}: nicht ganz gedeckt (ein Quader darf nicht durchsichtig sein)");
            double mean = sum / (32 * 32), sd = Math.Sqrt(Math.Max(0, sum2 / (32 * 32) - mean * mean));
            Assert.True(sd >= 3, $"Kachel {k}: zu glatt, ohne Muster (Streuung {sd:0.0})");
            Assert.True(seen.Add(Convert.ToBase64String(rgba)), $"Kachel {k}: zwei gleiche Bilder");
            Assert.True(used.Contains(tile), $"Kachel {k}: wird von keiner Form benutzt");
        }
        foreach (int tile in used)
            Assert.True(tile >= BlockRegistry.TileFormFood0 && tile < BlockRegistry.TileFormFood0 + FoodParts.Count, $"Kachel {tile}: liegt nicht im gemalten Bereich der Nahrung");
        // der Rest des Bereichs ist frei (magenta bei den anderen Kacheln ist hier nicht Sache der Nahrung)
        Assert.True(Enumerable.Range(0, FoodParts.Count).All(k => used.Contains(FoodParts.Tile(k))), "keine Kachel ist überflüssig");
    }

    [Test]
    public static void MaterialColoursLookLikeTheirMaterial()
    {
        (int R, int G, int B) C(int part) => Average(FoodParts.Tile(part));
        static bool Warm((int R, int G, int B) c) => c.R >= c.G && c.G >= c.B;

        var rawMeat = C(FoodParts.RawMeat);
        Assert.True(rawMeat.R > 150 && rawMeat.G < 120 && rawMeat.B < 120 && rawMeat.R > rawMeat.G * 1.5, $"rohes Fleisch rot: {rawMeat}");
        var cooked = C(FoodParts.CookedMeat);
        Assert.True(Warm(cooked) && cooked.R is > 110 and < 190 && cooked.G is > 60 and < 130 && cooked.B < 90, $"gebratenes Fleisch braun: {cooked}");
        var rawPoultry = C(FoodParts.RawPoultry);
        Assert.True(rawPoultry.R > 215 && rawPoultry.G is > 150 and < 215 && rawPoultry.B is > 140 and < 205 && rawPoultry.R > rawPoultry.G + 25, $"rohes Geflügel blassrosa: {rawPoultry}");
        var deep = C(FoodParts.PoultryDeep);
        Assert.True(deep.R > 200 && deep.R > deep.G + 40 && deep.G < rawPoultry.G - 15, $"Flügelspitzen des rohen Vogels tiefer rosa als die Haut: {deep} gegen {rawPoultry}");
        var crisp = C(FoodParts.PoultryCrisp);
        Assert.True(Warm(crisp) && crisp.R < 150 && crisp.G < 80 && crisp.B < 40, $"dunkle Kanten des Bratens braun: {crisp}");
        var kernel = C(FoodParts.PeanutKernel);
        Assert.True(kernel.R > 140 && kernel.R > kernel.G * 1.4 && kernel.R > kernel.B * 1.8, $"Erdnusskern rotbraun: {kernel}");
        var inner = C(FoodParts.PeanutInner);
        Assert.True(inner.R > 215 && inner.G > 195 && inner.B > 160 && Warm(inner), $"Schoteninneres hell, cremig: {inner}");
        var roast = C(FoodParts.CookedPoultry);
        Assert.True(Warm(roast) && roast.R > 170 && roast.G is > 90 and < 150 && roast.B < 80, $"gebratenes Geflügel goldbraun: {roast}");
        var shell = C(FoodParts.EggShell);
        Assert.True(shell.R > 225 && shell.G > 210 && shell.B > 180 && Warm(shell), $"Eierschale hell, cremig: {shell}");
        var fertile = C(FoodParts.EggFertile);
        Assert.True(fertile.R < shell.R - 12 && fertile.B < shell.B - 30 && Warm(fertile), $"befruchtetes Ei dunkler und bräunlicher: {fertile}");
        var white = C(FoodParts.FriedWhite);
        Assert.True(white.R > 235 && white.G > 235 && white.B > 225, $"Eiweiß weiß: {white}");
        var yolk = C(FoodParts.EggYolk);
        Assert.True(yolk.R > 235 && yolk.G is > 150 and < 205 && yolk.B < 70, $"Dotter orange: {yolk}");
        var tallow = C(FoodParts.Tallow);
        Assert.True(tallow.R > 225 && tallow.G > 215 && tallow.B > 180 && tallow.R >= tallow.B + 12, $"Fett weißlich, wachsig: {tallow}");

        var berry = C(FoodParts.Berry);
        Assert.True(berry.R > 150 && berry.G < 60 && berry.B < 80, $"Beere rot: {berry}");
        var grape = C(FoodParts.Grape);
        Assert.True(grape.B > grape.G + 40 && grape.R > grape.G + 25, $"Traube violett: {grape}");
        var carrot = C(FoodParts.Carrot);
        Assert.True(carrot.R > 210 && carrot.G is > 100 and < 150 && carrot.B < 60, $"Möhre orange: {carrot}");
        var onion = C(FoodParts.Onion);
        Assert.True(Warm(onion) && onion.R > 170 && onion.G is > 120 and < 170 && onion.B < 100, $"Zwiebel goldbraun: {onion}");
        var turnipWhite = C(FoodParts.TurnipWhite);
        Assert.True(turnipWhite.R > 220 && turnipWhite.G > 215 && turnipWhite.B > 200, $"Rübe unten weiß: {turnipWhite}");
        var turnipPurple = C(FoodParts.TurnipPurple);
        Assert.True(turnipPurple.R > turnipPurple.G + 50 && turnipPurple.B > turnipPurple.G + 40, $"Rübe oben violett: {turnipPurple}");
        var cabbage = C(FoodParts.Cabbage);
        Assert.True(cabbage.G > cabbage.R + 35 && cabbage.G > cabbage.B + 60, $"Kohl grün: {cabbage}");
        var parsnip = C(FoodParts.Parsnip);
        Assert.True(Warm(parsnip) && parsnip.R > 215 && parsnip.G > 195 && parsnip.B is > 150 and < 205, $"Pastinake cremeweiß: {parsnip}");
        var leaf = C(FoodParts.LeafGreen);
        Assert.True(leaf.G > leaf.R + 40 && leaf.G > leaf.B + 50, $"Blattgrün: {leaf}");
        var skin = C(FoodParts.PineappleSkin);
        Assert.True(Warm(skin) && skin.R > 190 && skin.G is > 130 and < 190 && skin.B < 90, $"Ananashaut golden: {skin}");
        var flesh = C(FoodParts.PineappleFlesh);
        Assert.True(flesh.R > 235 && flesh.G > 200 && flesh.B < 140, $"Ananasfleisch gelb: {flesh}");
        var pumpkin = C(FoodParts.PumpkinSkin);
        Assert.True(pumpkin.R > 200 && pumpkin.G is > 80 and < 135 && pumpkin.B < 60, $"Kürbis orange: {pumpkin}");
        var bark = C(FoodParts.CassavaBark);
        Assert.True(Warm(bark) && bark.R is > 90 and < 150 && bark.B < 80, $"Maniokrinde braun: {bark}");
        var peeled = C(FoodParts.CassavaWhite);
        Assert.True(peeled.R > 225 && peeled.G > 220 && peeled.B > 200, $"geschälter Maniok weiß: {peeled}");
        var soaked = C(FoodParts.CassavaSoaked);
        Assert.True(Math.Abs(soaked.R - soaked.B) < 70 && soaked.R > bark.R && soaked.R < peeled.R - 30, $"eingeweichter Maniok graubraun, zwischen Rinde und Fleisch: {soaked}");
        var licorice = C(FoodParts.Licorice);
        Assert.True(licorice.R < 100 && licorice.G < 70 && licorice.B < 55, $"Süßholz dunkelbraun: {licorice}");

        // Körner: Reis weiß, Dinkel goldgelb, Röstkorn dunkelbraun, Malz bernsteinfarben
        var rice = C(FoodParts.GrainRice);
        Assert.True(rice.R > 190 && rice.G > 185 && rice.B > 160, $"Reis weiß: {rice}");
        var spelt = C(FoodParts.GrainSpelt);
        Assert.True(Warm(spelt) && spelt.R > 130 && spelt.R > spelt.B * 2 && spelt.G > 100, $"Dinkel goldgelb (mit dunklen Fugen): {spelt}");
        var roasted = C(FoodParts.GrainRoasted);
        Assert.True(Warm(roasted) && roasted.R < 135 && roasted.B < 60, $"geröstetes Korn dunkelbraun: {roasted}");
        var malt = C(FoodParts.GrainMalt);
        Assert.True(Warm(malt) && malt.R > roasted.R + 25 && malt.R < spelt.R + 40, $"Malz bernsteinfarben, heller als Röstkorn: {malt}");
        var sun = C(FoodParts.GrainSunflower);
        Assert.True(Math.Abs(sun.R - sun.B) < 25 && sun.R is > 70 and < 170, $"Sonnenblumenkerne grau gestreift: {sun}");
        var flour = C(FoodParts.Flour);
        Assert.True(flour.R > 235 && flour.G > 230 && flour.B > 215, $"Mehl weiß: {flour}");
        var dough = C(FoodParts.Dough);
        Assert.True(Warm(dough) && dough.R > 215 && dough.B < flour.B - 40, $"Teig cremig, gelber als Mehl: {dough}");
        var sack = C(FoodParts.Sackcloth);
        Assert.True(Warm(sack) && sack.R is > 150 and < 205 && sack.B < 120, $"Sackleinen graubraun: {sack}");

        // Backwaren
        var crust = C(FoodParts.CrustSide);
        Assert.True(Warm(crust) && crust.R is > 170 and < 225 && crust.G is > 100 and < 150 && crust.B < 90, $"Kruste goldbraun: {crust}");
        var crumb = C(FoodParts.CrumbBread);
        Assert.True(Warm(crumb) && crumb.R > 225 && crumb.G > 200 && crumb.B > 150, $"Krume hell: {crumb}");
        var lettuce = C(FoodParts.Lettuce);
        Assert.True(lettuce.G > lettuce.R + 25 && lettuce.G > lettuce.B + 70, $"Salat grün: {lettuce}");
        var cheese = C(FoodParts.CheeseCut);
        Assert.True(cheese.R > 235 && cheese.G > 185 && cheese.B < 110, $"Käse gelb: {cheese}");
        var rind = C(FoodParts.CheeseRind);
        Assert.True(Warm(rind) && rind.R > 215 && rind.G is > 130 and < 180 && rind.B < 90, $"Käserinde orangegelb: {rind}");
        var ham = C(FoodParts.Ham);
        Assert.True(ham.R > 215 && ham.G is > 120 and < 190 && ham.R > ham.G + 40, $"Schinken rosa: {ham}");
        var raw = C(FoodParts.PieRaw);
        Assert.True(raw.R > 205 && raw.G > 185 && raw.B > 145 && raw.R - raw.B < 80, $"roher Teig blass: {raw}");
        var baked = C(FoodParts.PieBaked);
        Assert.True(Warm(baked) && baked.R is > 180 and < 230 && baked.G is > 110 and < 165 && baked.B < 100, $"gebackener Deckel goldbraun: {baked}");
        var jam = C(FoodParts.CakeJam);
        Assert.True(jam.R > 160 && jam.G < 70 && jam.B < 90, $"Konfitüre rot: {jam}");
        var batter = C(FoodParts.CakeRaw);
        Assert.True(batter.R > 225 && batter.G > 205 && batter.B is > 130 and < 190, $"Rührteig hellgelb: {batter}");
        var comb = C(FoodParts.CombFace);
        Assert.True(Warm(comb) && comb.R > 215 && comb.G is > 130 and < 200 && comb.B < 110, $"Wabe golden: {comb}");
        var curd = C(FoodParts.Curd);
        Assert.True(curd.R > 235 && curd.G > 232 && curd.B > 218, $"Quark weiß: {curd}");
    }

    [Test]
    public static void EveryItemIsMadeOfItsOwnMaterial()
    {
        bool Has(ushort id, int part) => TilesOf(id).Contains(FoodParts.Tile(part));
        Assert.True(Has(ItemIds.RawMeat, FoodParts.RawMeat) && Has(ItemIds.RawMeat, FoodParts.Bone) && Has(ItemIds.RawMeat, FoodParts.RawFat), "rohes Fleisch: rot, mit Knochen und Fett");
        Assert.True(Has(ItemIds.CookedMeat, FoodParts.CookedMeat) && Has(ItemIds.CookedMeat, FoodParts.Bone) && !Has(ItemIds.CookedMeat, FoodParts.RawMeat), "gebratenes Fleisch: braun mit Knochen");
        Assert.True(Has(ItemIds.RawPoultry, FoodParts.RawPoultry) && Has(ItemIds.RawPoultry, FoodParts.Bone) && Has(ItemIds.RawPoultry, FoodParts.PoultryDeep) && !Has(ItemIds.RawPoultry, FoodParts.PoultryCrisp), "roher Vogel: Haut, tiefere Flügelspitzen, Knochenenden");
        Assert.True(Has(ItemIds.CookedPoultry, FoodParts.CookedPoultry) && Has(ItemIds.CookedPoultry, FoodParts.Bone) && Has(ItemIds.CookedPoultry, FoodParts.PoultryCrisp) && !Has(ItemIds.CookedPoultry, FoodParts.PoultryDeep), "gebratener Vogel: goldbraune Haut, dunkle Kanten, Knochenenden");
        Assert.True(Has(ItemIds.Egg, FoodParts.EggShell) && Has(ItemIds.FertileEgg, FoodParts.EggFertile), "Eier: Schale");
        Assert.True(Has(ItemIds.CookedEgg, FoodParts.FriedWhite) && Has(ItemIds.CookedEgg, FoodParts.EggYolk) && Has(ItemIds.CookedEgg, FoodParts.FriedEdge), "Spiegelei: Weiß, Dotter, Rand");
        Assert.True(Has(ItemIds.Carrot, FoodParts.Carrot) && Has(ItemIds.Carrot, FoodParts.LeafGreen) && Has(ItemIds.Parsnip, FoodParts.Parsnip) && Has(ItemIds.Parsnip, FoodParts.LeafGreen), "Wurzeln mit Grün");
        Assert.True(Has(ItemIds.Turnip, FoodParts.TurnipWhite) && Has(ItemIds.Turnip, FoodParts.TurnipPurple), "Rübe: weiß und violett");
        Assert.True(Has(ItemIds.Onion, FoodParts.Onion) && Has(ItemIds.Onion, FoodParts.OnionPaper), "Zwiebel: Haut und trockener Hals");
        Assert.True(Has(ItemIds.Cabbage, FoodParts.Cabbage) && Has(ItemIds.Cabbage, FoodParts.CabbageDark), "Kohl: Kopf und äußere Blätter");
        Assert.True(Has(ItemIds.Grapes, FoodParts.Grape) && Has(ItemIds.Grapes, FoodParts.StemBrown), "Trauben: Beeren am Stiel");
        Assert.True(Has(ItemIds.Berries, FoodParts.Berry) && Has(ItemIds.Berries, FoodParts.LeafGreen), "Beeren mit Blatt");
        Assert.True(Has(ItemIds.Pineapple, FoodParts.PineappleSkin) && Has(ItemIds.Pineapple, FoodParts.PineappleLeaf), "Ananas: Haut und Krone");
        Assert.True(Has(ItemIds.PineappleSlice, FoodParts.PineappleFlesh) && Has(ItemIds.PineappleSlice, FoodParts.PineappleSkin), "Scheibe: Fleisch mit Schale");
        Assert.True(Has(ItemIds.PineappleSeeds, FoodParts.PineappleLeaf), "die Krone besteht aus Blättern");
        Assert.True(Has(ItemIds.Pumpkin, FoodParts.PumpkinSkin) && Has(ItemIds.Pumpkin, FoodParts.StemBrown), "Kürbis: Schale und Stiel");
        Assert.True(Has(ItemIds.PumpkinSlice, FoodParts.PumpkinFlesh) && Has(ItemIds.PumpkinSlice, FoodParts.PumpkinSkin), "Kürbisstück: Fleisch mit Schale");
        Assert.True(Has(ItemIds.CassavaRaw, FoodParts.CassavaBark) && Has(ItemIds.CassavaRaw, FoodParts.CassavaWhite), "Maniok: Rinde, Schnittende hell");
        Assert.True(Has(ItemIds.CassavaSoaked, FoodParts.CassavaSoaked) && !Has(ItemIds.CassavaSoaked, FoodParts.CassavaBark), "eingeweicht: weich und grau");
        Assert.True(Has(ItemIds.Cassava, FoodParts.CassavaWhite) && !Has(ItemIds.Cassava, FoodParts.CassavaBark), "geschält: weiß");
        Assert.True(Has(ItemIds.Soybean, FoodParts.Bean) && Has(ItemIds.Soybean, FoodParts.PodGreen) && Has(ItemIds.Peanut, FoodParts.PeanutShell) && Has(ItemIds.Peanut, FoodParts.PeanutKernel) && Has(ItemIds.Peanut, FoodParts.PeanutInner), "Bohnen mit Hülse, Erdnüsse in der Schale mit sichtbarem Kern");
        Assert.True(Has(ItemIds.Fennel, FoodParts.FennelBulb) && Has(ItemIds.Fennel, FoodParts.LeafGreen) && Has(ItemIds.Licorice, FoodParts.Licorice) && Has(ItemIds.Licorice, FoodParts.LicoriceCut), "Fenchel mit Wedeln, Süßholz mit Schnittenden");
        Assert.True(Has(ItemIds.SoakedGrain, FoodParts.Sprout) && !Has(ItemIds.Wheat, FoodParts.Sprout), "Keimkorn hat Keimlinge, Dinkel nicht");
        Assert.True(Has(ItemIds.Flour, FoodParts.Flour) && Has(ItemIds.Flour, FoodParts.Sackcloth) && Has(ItemIds.Flour, FoodParts.Twine), "Mehl im gebundenen Sack");
        Assert.True(Has(ItemIds.Dough, FoodParts.Dough), "Teig");
        Assert.True(Has(ItemIds.Bread, FoodParts.CrustFlat) && Has(ItemIds.Loaf, FoodParts.CrustLoaf) && Has(ItemIds.BreadSlice, FoodParts.CrumbBread) && Has(ItemIds.BreadSlice, FoodParts.CrustSide), "Brote: Kruste, geritzter Laib, Scheibe mit Krume");
        Assert.True(Has(ItemIds.Sandwich, FoodParts.Lettuce) && Has(ItemIds.Sandwich, FoodParts.Ham) && Has(ItemIds.Sandwich, FoodParts.CheeseCut) && Has(ItemIds.Sandwich, FoodParts.CrustSide), "Sandwich: Brot, Salat, Schinken, Käse");
        Assert.True(Has(ItemIds.OpenBread, FoodParts.Butter) && Has(ItemIds.OpenBread, FoodParts.Ham) && !Has(ItemIds.OpenBread, FoodParts.CrustFlat), "Belegtes Brot: Butter und Schinken, kein Deckel");
        Assert.True(Has(ItemIds.RawPie, FoodParts.PieRaw) && !Has(ItemIds.RawPie, FoodParts.PieBaked) && Has(ItemIds.Pie, FoodParts.PieBaked) && Has(ItemIds.PieSlice, FoodParts.PieCut), "Pasteten: roh, gebacken, Anschnitt");
        Assert.True(Has(ItemIds.RawCake, FoodParts.CakeRaw) && Has(ItemIds.Cake, FoodParts.CakeTop) && Has(ItemIds.Cake, FoodParts.CakeJam) && Has(ItemIds.Cake, FoodParts.Berry) && Has(ItemIds.CakeSlice, FoodParts.CakeCut), "Kuchen: Teig, Konfitüre, Beeren, Anschnitt");
        Assert.True(Has(ItemIds.Quark, FoodParts.Curd) && Has(ItemIds.Honeycomb, FoodParts.CombFace) && Has(ItemIds.Honeycomb, FoodParts.HoneyDrip), "Quark; Wabe mit Honig");
    }

    // ---------------- Haltung beim Essen ----------------

    private static readonly bool[] Mask = new bool[1600 * 900];

    /// <summary>Wo die Form des Gegenstands beim Essen im Bild (1600 × 900) liegt: Hülle, bedeckte Bildpunkte, und ob der Punkt in der Bildmitte (Fadenkreuz) bedeckt ist.</summary>
    private static (float X0, float Y0, float X1, float Y1, int Area, bool Crosshair) EatView(ushort id, UseStyle style, float progress)
    {
        const int w = 1600, h = 900;
        var mesh = Models.Item(id);
        int n = mesh.VertexCount;
        var sx = new float[n]; var sy = new float[n];
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            var s = UseView.Project(UseMotion.ItemPoint(style, progress, false, (mesh.Positions[i * 3], mesh.Positions[i * 3 + 1], mesh.Positions[i * 3 + 2])));
            sx[i] = s.X; sy[i] = s.Y;
            x0 = MathF.Min(x0, s.X); x1 = MathF.Max(x1, s.X); y0 = MathF.Min(y0, s.Y); y1 = MathF.Max(y1, s.Y);
        }
        Array.Clear(Mask);
        for (int t = 0; t + 2 < mesh.Indices.Count; t += 3)
        {
            int a = mesh.Indices[t], b = mesh.Indices[t + 1], c = mesh.Indices[t + 2];
            float den = (sy[b] - sy[c]) * (sx[a] - sx[c]) + (sx[c] - sx[b]) * (sy[a] - sy[c]);
            if (MathF.Abs(den) < 1e-6f) continue;
            int xa = Math.Max(0, (int)MathF.Floor(MathF.Min(sx[a], MathF.Min(sx[b], sx[c])))), xb = Math.Min(w - 1, (int)MathF.Ceiling(MathF.Max(sx[a], MathF.Max(sx[b], sx[c]))));
            int ya = Math.Max(0, (int)MathF.Floor(MathF.Min(sy[a], MathF.Min(sy[b], sy[c])))), yb = Math.Min(h - 1, (int)MathF.Ceiling(MathF.Max(sy[a], MathF.Max(sy[b], sy[c]))));
            for (int y = ya; y <= yb; y++)
            for (int x = xa; x <= xb; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float l0 = ((sy[b] - sy[c]) * (px - sx[c]) + (sx[c] - sx[b]) * (py - sy[c])) / den;
                float l1 = ((sy[c] - sy[a]) * (px - sx[c]) + (sx[a] - sx[c]) * (py - sy[c])) / den;
                if (l0 < 0 || l1 < 0 || 1 - l0 - l1 < 0) continue;
                Mask[y * w + x] = true;
            }
        }
        int area = 0;
        foreach (bool on in Mask) if (on) area++;
        bool cross = false;
        for (int y = 449; y <= 450 && !cross; y++)
        for (int x = 799; x <= 800; x++)
            if (Mask[y * w + x]) cross = true;
        return (x0, y0, x1, y1, area, cross);
    }

    [Test]
    public static void FoodIsClearlyVisibleInTheHandWhileEating()
    {
        // Die Haltung beim Essen ist an einem flachen Bild geeicht; hier gilt sie für Körper: ein Stück Brot, ein Fleischstück, ein Käselaib und alles andere, was man isst, ist in jeder
        // Phase der Kaubewegung ganz im Bild, nicht breiter als ein Fünftel, sitzt unter dem Fadenkreuz (verdeckt es nicht), nicht hinter der Schnellleiste und ist als Körper erkennbar
        // (groß genug und nicht nur eine Kante).
        foreach (ushort id in Ids)
        for (int i = 0; i <= 12; i++)
        {
            float p = i / 12f;
            var (x0, y0, x1, y1, area, cross) = EatView(id, UseStyle.Eat, p);
            string at = $"{NameOf(id)} beim Essen bei {p:0.00}: x {x0:0}–{x1:0}, y {y0:0}–{y1:0}, {area} Bildpunkte";
            Assert.True(x0 >= 200 && x1 <= 1400, $"{at}: seitlich nicht im Blick");
            Assert.True(x1 - x0 <= 1600 * 0.20f, $"{at}: breiter als ein Fünftel des Bildes ({(x1 - x0) / 16:0.0} %)");
            Assert.True(y0 >= 450 && y1 <= 900 * 0.84f, $"{at}: nicht zwischen Fadenkreuz und 84 % der Höhe (über dem Fadenkreuz oder hinter der Schnellleiste)");
            Assert.True(!cross, $"{at}: verdeckt das Fadenkreuz");
            Assert.True(area >= 10000, $"{at}: zu klein, um erkannt zu werden");
            Assert.True(y1 - y0 >= 85 && x1 - x0 >= 100, $"{at}: nur ein Streifen");
            // der Körper füllt seine Hülle zu einem guten Teil (kein dünner Faden quer durchs Bild)
            Assert.True(area >= 0.30f * (x1 - x0) * (y1 - y0), $"{at}: füllt seine Hülle kaum");
        }
        // die drei Beispiele der Aufgabe im Einzelnen: sie bleiben in jeder Phase auf ihrer Stelle und wechseln ihre Größe nur wenig
        foreach (ushort id in new[] { ItemIds.BreadSlice, ItemIds.CookedMeat, ItemIds.Cheese })
        {
            float lo = float.MaxValue, hi = 0, cx0 = float.MaxValue, cx1 = 0;
            for (int i = 0; i <= 24; i++)
            {
                var (x0, y0, x1, y1, area, _) = EatView(id, UseStyle.Eat, i / 24f);
                lo = MathF.Min(lo, area); hi = MathF.Max(hi, area);
                cx0 = MathF.Min(cx0, (x0 + x1) / 2); cx1 = MathF.Max(cx1, (x0 + x1) / 2);
            }
            Assert.True(hi <= lo * 1.12f, $"{NameOf(id)}: die Größe im Bild schwankt beim Kauen zu stark ({lo:0}–{hi:0})");
            Assert.True(cx1 - cx0 <= 20, $"{NameOf(id)}: wandert seitlich beim Kauen ({cx1 - cx0:0} Bildpunkte)");
        }
    }

    [Test]
    public static void ChewingDoesNotChangeWhatHerbsAndOthersNeed()
    {
        // die Essen-Haltung ist die der Kräuter: sie bleiben, was sie waren (rechte Hand, linker Arm frei, kein Unterarm im Bild); nur ihre Lage im Bild wanderte ein Stück nach unten
        Assert.True(!UseMotion.ShowsForearm(UseStyle.Eat), "beim Essen kein Unterarm im Bild");
        var start = UseMotion.Item(UseStyle.Eat, 0);
        Assert.True(start.Pitch > 0 && start.Scale is > 0.6f and < 1.0f, $"Gegenstand der Essen-Haltung: {start}");
        // Anfang und Ende gleich, damit die Bewegung ohne Sprung von vorn beginnt
        var end = UseMotion.Item(UseStyle.Eat, 1);
        Assert.True(MathF.Abs(start.Pitch - end.Pitch) < 1e-3f && MathF.Abs(start.Roll - end.Roll) < 1e-3f, "Anfang und Ende gleich");
        var herb = UseMotion.ItemCenter(UseStyle.Eat, 0);
        var mid = UseView.Project(herb);
        Assert.True(mid.Y is > 500 and < 700 && mid.X is > 700 and < 900, $"die Mitte liegt unterhalb des Fadenkreuzes, nahe der Bildmitte: {mid}");
    }
}
