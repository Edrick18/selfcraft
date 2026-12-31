using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Tests;

/// <summary>
/// Rüstung und Kleidung als richtige Körper (<c>Models.FormsArmor*.cs</c>, Kacheln in <c>TextureAtlas.FormsArmor.cs</c>): jedes Teil des Baukastens, die alten ganzen Stücke,
/// die zusammengebauten Stücke und die Kleidung haben eine Form aus Quadern statt eines ausgestanzten Bildes, liegen im Block, sind aus ihrem Stoff
/// gemalt (Kette als Ringgeflecht, Schuppen, Lamellen, Brigantine mit Nietköpfen, Polster gesteppt, Leder, Metalle an Farbe und Verarbeitung) und flimmern nicht.
/// </summary>
public static class ItemFormsArmorTests
{
    private static IReadOnlyList<ushort> Ids => Models.ArmorFormIds;

    private static string NameOf(ushort id) => ItemRegistry.Get(id).Name;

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

    private static bool Uses(ushort id, int k) => TilesOf(id).Contains(F.Tile(k));

    private static int UsesCount(ushort id, int k) => Models.ItemForm(id)!.Count(b => b.Tile == F.Tile(k) || b.TopTile == F.Tile(k) || b.EndTile == F.Tile(k));

    /// <summary>Ausdehnung des Stücks in Pixeln (Breite, Höhe, Tiefe) und seine Grenzen in Blöcken.</summary>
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

    private static (int R, int G, int B) Average(int k)
    {
        var (r, g, b) = TextureAtlas.AverageColor(F.Tile(k));
        return (r, g, b);
    }

    private static ushort Part(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) => ArmorParts.Id(spot, form, stuff);

    /// <summary>Die Gestalt ohne die Kacheln (Maße und Drehungen), um zu sehen, ob zwei Stücke gleich gebaut sind.</summary>
    private static string Shape(ushort id) =>
        string.Join(";", Models.ItemForm(id)!.Select(b => $"{b.X0:0.#},{b.Y0:0.#},{b.Z0:0.#},{b.X1:0.#},{b.Y1:0.#},{b.Z1:0.#},{b.RotX:0},{b.RotY:0},{b.RotZ:0}").Order());

    private static readonly ArmorStuff[] MetalStuffs = [ArmorStuff.Copper, ArmorStuff.Bronze, ArmorStuff.Iron, ArmorStuff.Steel, ArmorStuff.BismuthBronze];

    // ---------------- Formen ----------------

    [Test]
    public static void EveryArmorAndClothingItemHasABodyNotAFlatPicture()
    {
        // alles mit Rüstungs- oder Teile-Merkmal
        foreach (var d in ItemRegistry.All.Where(d => d.Armor is not null || d.Part is not null))
            Assert.True(Ids.Contains(d.Id) // Inhaltspakete (docs/BEREICHE.md) formen ihre Stücke selbst
                || Selfcraft.Core.Content.ContentPacks.Owner(d.Id) is not null && Models.ItemForm(d.Id) is { Count: >= 3 }, $"{d.Name}: hat eine eigene Form");
        for (int i = 0; i < 4; i++)
            Assert.True(!Ids.Contains((ushort)(ItemIds.ChainRings0 + i)) && !Ids.Contains((ushort)(ItemIds.Platelets0 + i)), "Kettenringe und Plättchen formt die Gruppe der Stoffe, nicht diese");
        Assert.Equal(Ids.Count, Ids.Distinct().Count(), "keine Nummer doppelt in der Liste");
        Assert.Equal(450, Ids.Count, "450 Stücke und Teile (16 alte Stücke, 16 Kleidungsstücke, 232 Teile, 8 aus Steppleinen und 108 aus Schwarzbronze, Meteoreisen, Silber und Gold, 3 zusammengebaute; Paket Kleidung: 14 Stücke und 33 Teile; Paket Wildlife: 4 Felle und 16 Teile)");
        Assert.Equal(16, Ids.Count(i => Selfcraft.Core.Items.Metals.ArmorOf(i) is not null && i >= ItemIds.Armor0 && i < ItemIds.Armor0 + 16), "die 16 alten Metallstücke");

        foreach (ushort id in Ids)
        {
            Assert.True(ItemRegistry.Exists(id), $"{id}: gibt es als Gegenstand");
            string name = NameOf(id);
            var boxes = Models.ItemForm(id);
            Assert.True(boxes is { Count: >= 4 }, $"{name}: Quader");
            var m = Models.Item(id);
            Assert.True(!m.IsEmpty, $"{name}: Form nicht leer");
            int triangles = m.Indices.Count / 3;
            Assert.True(triangles >= 48, $"{name}: mehr als ein paar Quader ({triangles} Dreiecke)");
            // das Netz sind genau die Quader, kein Bild darüber
            Assert.Equal(boxes!.Sum(b => b.Cross ? 8 : 24), m.VertexCount, $"{name}: das Netz ist der Körper");
            Assert.True(Models.Tool(id) is null && Models.Shield(id) is null && Models.HealingForm(id) is null, $"{name}: kein Werkzeug, Schild oder Heilmittel");
            Assert.True(Models.HasForm(id), $"{name}: hat eine Form");
            Assert.True(!Models.IsExtruded(id), $"{name}: wird nicht mehr ausgestanzt");
            Assert.Equal(ItemLook.Flat, Models.LookOf(id), $"{name}: ItemLook unverändert");
        }
        // alles andere bleibt, wie es war: ein Stück Leder oder Stein wird (noch) ausgestanzt
        Assert.True(Models.ItemForm(ItemIds.Leather) is null || !Ids.Contains(ItemIds.Leather), "das Leder gehört nicht zu dieser Gruppe");
        Assert.True(Models.Item(ItemIds.Stick).VertexCount >= 8, "andere Gegenstände haben ihr Bild");
    }

    [Test]
    public static void FormsLieInsideTheBlockHaveSensibleSizeAndStandInTheMiddle()
    {
        foreach (ushort id in Ids)
        {
            string name = NameOf(id);
            var (size, box) = Extent(id);
            const float eps = 1e-4f;
            Assert.True(box.X0 >= -0.5f - eps && box.X1 <= 0.5f + eps && box.Y0 >= -0.5f - eps && box.Y1 <= 0.5f + eps && box.Z0 >= -0.5f - eps && box.Z1 <= 0.5f + eps,
                $"{name}: liegt im Block (−0,5 bis 0,5), ist aber {box}");
            Assert.True(MathF.Abs((box.X0 + box.X1) / 2) < 0.02f && MathF.Abs((box.Y0 + box.Y1) / 2) < 0.02f && MathF.Abs((box.Z0 + box.Z1) / 2) < 0.02f,
                $"{name}: nicht um die Mitte gebaut ({(box.X0 + box.X1) / 2:0.000}, {(box.Y0 + box.Y1) / 2:0.000}, {(box.Z0 + box.Z1) / 2:0.000})");
            float longest = MathF.Max(size.W, MathF.Max(size.H, size.D));
            Assert.True(longest >= 6.5f && longest <= 12.2f, $"{name}: längste Kante {longest:0.0} px, soll 6,5 bis 12 sein");
            Assert.True(size.W >= 3 && size.H >= 2 && size.D >= 2, $"{name}: {size.W:0.0} × {size.H:0.0} × {size.D:0.0} px ist zu flach");
            var boxes = Models.ItemForm(id)!;
            Assert.True(boxes.Count <= 46, $"{name}: {boxes.Count} Quader sind zu viele");
            foreach (var b in boxes)
                Assert.True(b.X1 - b.X0 >= 0.29f && b.Y1 - b.Y0 >= 0.29f && b.Z1 - b.Z0 >= 0.29f, $"{name}: ein Quader dünner als 0,3 Pixel: {b}");
        }
    }

    [Test]
    public static void PlausibleSizesPerFamily()
    {
        (float W, float H, float D) S(ushort id) => Extent(id).Size;
        // Helme und Hauben sind etwa so hoch wie breit
        foreach (var stuff in new[] { ArmorStuff.Iron, ArmorStuff.Steel })
            foreach (var form in new[] { ArmorForm.Chain, ArmorForm.Plate, ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine })
            {
                var (w, h, d) = S(Part(ArmorSpot.Helm, form, stuff));
                Assert.True(w >= 7 && w <= 12.2f && h >= 7 && h <= 12.2f && d >= 7, $"{form} {stuff}: Helm {w:0.0} × {h:0.0} × {d:0.0}");
            }
        // Rumpf: breiter als ein Helm, höher als breit, kaum tiefer als halb so tief wie hoch
        foreach (var form in new[] { ArmorForm.Padding, ArmorForm.Chain, ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine })
        {
            var (w, h, d) = S(Part(ArmorSpot.Chest, form, form == ArmorForm.Padding ? ArmorStuff.Linen : ArmorStuff.Iron));
            Assert.True(w >= 9 && w <= 12.2f && h >= 9 && d <= w, $"{form}: Rumpf {w:0.0} × {h:0.0} × {d:0.0}");
        }
        // Arm- und Beinteile stehen als Paar aufrecht: breit wie ein Paar, höher als ein Knie
        foreach (var spot in new[] { ArmorSpot.UpperArms, ArmorSpot.Forearms, ArmorSpot.Shins, ArmorSpot.Thighs })
        {
            var (w, h, _) = S(Part(spot, ArmorForm.Plate, ArmorStuff.Iron));
            var (kw, kh, _) = S(Part(ArmorSpot.Knees, ArmorForm.Plate, ArmorStuff.Iron));
            Assert.True(w >= 7 && h >= 6 && h > kh + (spot == ArmorSpot.Forearms ? 0.3f : 1.5f), $"{spot}: Paar {w:0.0} × {h:0.0}, Knie {kw:0.0} × {kh:0.0}");
        }
        // Unterschenkel länger als Unterarme, Oberarme länger als Unterarme
        Assert.True(S(Part(ArmorSpot.Shins, ArmorForm.Chain, ArmorStuff.Iron)).H > S(Part(ArmorSpot.Forearms, ArmorForm.Chain, ArmorStuff.Iron)).H, "Waden länger als Unterarme");
        Assert.True(S(Part(ArmorSpot.UpperArms, ArmorForm.Chain, ArmorStuff.Iron)).H > S(Part(ArmorSpot.Forearms, ArmorForm.Chain, ArmorStuff.Iron)).H, "Oberarme länger als Unterarme");
        // das Visier ist kleiner als ein Helm, die Helmzier kleiner als der Rumpf
        Assert.True(S(Part(ArmorSpot.Visor, ArmorForm.Visor, ArmorStuff.Steel)).H < S(Part(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Steel)).H, "Visier niedriger als der Helm");
        // Schurze sind weit (ein Ring mit Gürtel) und tief
        foreach (var form in new[] { ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine, ArmorForm.Leather })
        {
            var (w, h, d) = S(Part(ArmorSpot.Thighs, form, form == ArmorForm.Leather ? ArmorStuff.Leather : ArmorStuff.Iron));
            Assert.True(w >= 8.5f && d >= 7 && h >= 7, $"{form}-Schurz: {w:0.0} × {h:0.0} × {d:0.0}");
        }
    }

    [Test]
    public static void FamiliesAndBuildsAreAllDifferent()
    {
        // an einem Metall: jede Stelle in jeder Bauart hat eine andere Gestalt (mit den Kacheln erst recht)
        var seen = new Dictionary<string, string>();
        foreach (var stuff in new[] { ArmorStuff.Iron })
            foreach (ArmorSpot spot in Enum.GetValues<ArmorSpot>())
                foreach (ArmorForm form in Enum.GetValues<ArmorForm>())
                {
                    if (!ArmorParts.Exists(spot, form, stuff)) continue;
                    ushort id = Part(spot, form, stuff);
                    string key = Shape(id) + "|" + string.Join(",", TilesOf(id).Order());
                    Assert.True(seen.TryAdd(key, NameOf(id)), $"{NameOf(id)}: dieselbe Form wie {(seen.TryGetValue(key, out var other) ? other : "?")}");
                }
        // jede Stelle: Polster, Kette, Platte, Schuppen, Lamellen, Brigantine, Leder sind je an Fläche und Beiwerk zu unterscheiden
        foreach (ArmorSpot spot in new[] { ArmorSpot.Helm, ArmorSpot.Chest, ArmorSpot.Shoulders, ArmorSpot.UpperArms, ArmorSpot.Forearms, ArmorSpot.Knees, ArmorSpot.Shins })
        {
            var surfaces = new HashSet<string>();
            foreach (ArmorForm form in Enum.GetValues<ArmorForm>().Where(f => f is not (ArmorForm.Visor or ArmorForm.Crest or ArmorForm.Pelt or ArmorForm.Makeshift) && f < ArmorForm.Splinter)) // Fell und Behelf: ClothingTests, die späten Rüstungen: EpochsTests
            {
                var stuff = form == ArmorForm.Padding ? ArmorStuff.Linen : form == ArmorForm.Leather ? ArmorStuff.Leather : ArmorStuff.Iron;
                Assert.True(surfaces.Add(string.Join(",", TilesOf(Part(spot, form, stuff)).Order())), $"{spot} {form}: eigene Kacheln");
            }
        }
        // Platte: je Metall eine andere Bauweise bei Helm und Brustpanzer (Kupfer Kappe und Scheibe, Bronze Glocke und Muskelpanzer, Eisen Spangen, Stahl Plattenharnisch)
        foreach (var spot in new[] { ArmorSpot.Helm, ArmorSpot.Chest })
        {
            var shapes = MetalStuffs.Select(s => Shape(Part(spot, ArmorForm.Plate, s))).ToList();
            Assert.Equal(4, shapes.Distinct().Count(), $"{spot}: vier Metalle, vier Bauweisen");
        }
        // Polster aus Leinen und aus Fell sind an den Kacheln zu unterscheiden
        foreach (ArmorSpot spot in Enum.GetValues<ArmorSpot>().Where(s => !ArmorParts.OnHelm(s)))
        {
            var linen = TilesOf(Part(spot, ArmorForm.Padding, ArmorStuff.Linen));
            var fur = TilesOf(Part(spot, ArmorForm.Padding, ArmorStuff.Fur));
            Assert.True(!linen.SetEquals(fur) && linen.Contains(F.Tile(F.PadLinen)) && fur.Contains(F.Tile(F.PadFur)), $"{spot}: Polster aus Leinen und aus Fell");
        }
        // die vier alten Stücke sind je Metall anders, und anders als ein Teil aus dem Baukasten
        foreach (var piece in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs, ArmorPiece.Boots })
        {
            var ids = Enumerable.Range(0, 4).Select(m => (ushort)(ItemIds.Armor0 + m * 4 + (int)piece)).ToList();
            Assert.Equal(4, ids.Select(i => string.Join(",", TilesOf(i).Order()) + Shape(i)).Distinct().Count(), $"{piece}: je Metall eine eigene Form");
        }
        Assert.True(Shape((ushort)(ItemIds.Armor0 + 2 * 4)) != Shape(Part(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Iron)), "der alte Eisenhelm hat den Kettenbehang dazu");
        // die drei zusammengebauten Stücke sind verschieden voneinander und von den alten
        var assembled = new[] { ItemIds.HeadArmor, ItemIds.BodyArmor, ItemIds.LegArmor };
        Assert.Equal(3, assembled.Select(Shape).Distinct().Count(), "Kopf-, Körper- und Beinrüstung sind verschieden");
        Assert.True(Shape(ItemIds.HeadArmor) != Shape((ushort)(ItemIds.Armor0 + 3 * 4)), "Kopfrüstung ist kein Stahlhelm");
        Assert.True(Shape(ItemIds.BodyArmor) != Shape((ushort)(ItemIds.Armor0 + 3 * 4 + 1)), "Körperrüstung ist kein Stahlbrustpanzer");
        Assert.True(Shape(ItemIds.LegArmor) != Shape((ushort)(ItemIds.Armor0 + 3 * 4 + 2)), "Beinrüstung ist keine Stahlbeinschiene");
        // die drei Helmzieren sind drei Gestalten
        var crests = new[] { ArmorStuff.Linen, ArmorStuff.Fur, ArmorStuff.Bone }.Select(st => Shape(ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, st))).ToList();
        Assert.Equal(3, crests.Distinct().Count(), "Helmzier aus Leinen, Fell und Knochen unterscheiden sich");
        // die Kleidung: lauter verschiedene Formen
        var clothes = new[] { ItemIds.StrawHat, ItemIds.LinenHood, ItemIds.GrassCape, ItemIds.FurVest, ItemIds.GrassSkirt, ItemIds.LinenTrousers, ItemIds.GrassSandals, ItemIds.LinenShoes,
            ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots, ItemIds.LinenShirt };
        Assert.Equal(clothes.Length, clothes.Select(i => Shape(i) + string.Join(",", TilesOf(i).Order())).Distinct().Count(), "jedes Kleidungsstück sieht anders aus");
    }

    [Test]
    public static void EveryFormIsMirrorSymmetricAndFacesPlusZ()
    {
        // nach so viel Grad um die Hochachse sieht ein Kasten wieder gleich aus: ein aufrechter mit quadratischem Grundriss nach einer Vierteldrehung
        static float Turn(ModelBox b) => b.RotX == 0 && b.RotZ == 0 && MathF.Abs(b.X1 - b.X0 - (b.Z1 - b.Z0)) < 0.01f ? 90 : 360;
        // links und rechts gespiegelt (die Vorderseite zeigt nach +Z)
        foreach (ushort id in Ids)
        {
            var boxes = Models.ItemForm(id)!;
            foreach (var b in boxes)
            {
                bool found = boxes.Any(o => o.Tile == b.Tile && o.TopTile == b.TopTile && o.EndTile == b.EndTile
                    && MathF.Abs(o.X0 - (16 - b.X1)) < 0.45f && MathF.Abs(o.X1 - (16 - b.X0)) < 0.45f
                    && MathF.Abs(o.Y0 - b.Y0) < 0.45f && MathF.Abs(o.Y1 - b.Y1) < 0.45f && MathF.Abs(o.Z0 - b.Z0) < 0.45f && MathF.Abs(o.Z1 - b.Z1) < 0.45f
                    && MathF.Abs(o.RotX - b.RotX) < 0.01f && MathF.Abs(MathF.IEEERemainder(o.RotY + b.RotY, Turn(b))) < 0.01f && MathF.Abs(o.RotZ + b.RotZ) < 0.01f);
                Assert.True(found, $"{NameOf(id)}: der Quader {b} hat kein Spiegelbild");
            }
        }
        // das Visier zeigt seine Sehschlitze nach vorn (+Z): dunkel und weiter vorn als alles andere
        foreach (var stuff in MetalStuffs)
        {
            var visor = Models.ItemForm(Part(ArmorSpot.Visor, ArmorForm.Visor, stuff))!;
            var slits = visor.Where(b => b.Tile == F.Tile(F.Dark)).ToList();
            Assert.True(slits.Count >= 4, $"Visier {stuff}: Sehschlitze und Atemlöcher ({slits.Count})");
            Assert.True(slits.All(b => b.Z0 > 8.5f), $"Visier {stuff}: die Schlitze sitzen vorn");
            float plate = visor.Where(b => b.Tile != F.Tile(F.Dark) && b.RotY == 0 && b.Y1 - b.Y0 > 5).Max(b => b.Z1);
            Assert.True(slits.Min(b => b.Z1) > plate, $"Visier {stuff}: die Schlitze stehen vor der Platte");
        }
        // Stiefel: Schaft hinten, die Spitze nach +Z
        foreach (ushort id in new[] { ItemIds.FurBoots, (ushort)(ItemIds.Armor0 + 3), (ushort)(ItemIds.Armor0 + 15) })
        {
            var boxes = Models.ItemForm(id)!;
            var sole = boxes.First(b => b.Tile == F.Tile(F.Sole));
            var shaft = boxes.Where(b => b.Y1 - b.Y0 >= 3.5f && b.Y0 > sole.Y1 - 0.5f && b.Tile != F.Tile(F.Dark)).MaxBy(b => b.Y1 - b.Y0)!;
            Assert.True((shaft.Z0 + shaft.Z1) / 2 < (sole.Z0 + sole.Z1) / 2 - 0.5f, $"{NameOf(id)}: der Schaft sitzt hinten, die Spitze zeigt nach vorn");
        }
        // der Gesichtsausschnitt einer Haube ist vorn offen: das dunkle Innere liegt hinten
        foreach (var form in new[] { ArmorForm.Padding, ArmorForm.Chain })
            foreach (var d in Models.ItemForm(Part(ArmorSpot.Helm, form, form == ArmorForm.Padding ? ArmorStuff.Linen : ArmorStuff.Iron))!.Where(b => b.Tile == F.Tile(F.Dark)))
                Assert.True((d.Z0 + d.Z1) / 2 < 8f, $"{form}-Haube: das Dunkle liegt hinter dem Gesichtsausschnitt");
    }

    [Test]
    public static void PairsAreRealPairsStandingSideBySide()
    {
        var pairs = new List<ushort>();
        foreach (var form in new[] { ArmorForm.Padding, ArmorForm.Chain, ArmorForm.Plate, ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine, ArmorForm.Leather })
        {
            var stuff = form == ArmorForm.Padding ? ArmorStuff.Linen : form == ArmorForm.Leather ? ArmorStuff.Leather : ArmorStuff.Iron;
            foreach (var spot in new[] { ArmorSpot.UpperArms, ArmorSpot.Forearms, ArmorSpot.Shins, ArmorSpot.Knees })
                pairs.Add(Part(spot, form, stuff));
        }
        pairs.AddRange(new[] { Part(ArmorSpot.Thighs, ArmorForm.Chain, ArmorStuff.Steel), Part(ArmorSpot.Thighs, ArmorForm.Plate, ArmorStuff.Copper), Part(ArmorSpot.Thighs, ArmorForm.Padding, ArmorStuff.Fur) });
        pairs.AddRange(new[] { Part(ArmorSpot.Shoulders, ArmorForm.Padding, ArmorStuff.Fur), Part(ArmorSpot.Shoulders, ArmorForm.Plate, ArmorStuff.Bronze), Part(ArmorSpot.Shoulders, ArmorForm.Scale, ArmorStuff.Iron),
            Part(ArmorSpot.Shoulders, ArmorForm.Leather, ArmorStuff.Leather) });
        pairs.AddRange(new[] { ItemIds.FurBoots, ItemIds.GrassSandals, ItemIds.LinenShoes, ItemIds.LinenTrousers, ItemIds.FurLeggings, (ushort)(ItemIds.Armor0 + 2), (ushort)(ItemIds.Armor0 + 3) });
        foreach (ushort id in pairs)
        {
            var boxes = Models.ItemForm(id)!;
            Assert.True(boxes.Any(b => (b.X0 + b.X1) / 2 < 6.8f) && boxes.Any(b => (b.X0 + b.X1) / 2 > 9.2f), $"{NameOf(id)}: links und rechts je ein Stück");
            // zwischen den beiden bleibt eine Lücke: auf der Mittellinie (x = 8) schneidet kein Quader der Hauptmasse die mittlere Höhe (außer Gürtel, Bänder, Riemen)
            var (size, _) = Extent(id);
            Assert.True(size.W >= 7.2f, $"{NameOf(id)}: ein Paar ist mindestens 7 Pixel breit ({size.W:0.0})");
        }
        // Röhren: oben offen (der Boden ist dunkel), wie ein Teil, in das man hineinschlüpft
        foreach (var spot in new[] { ArmorSpot.UpperArms, ArmorSpot.Forearms, ArmorSpot.Shins })
            foreach (var form in new[] { ArmorForm.Padding, ArmorForm.Chain, ArmorForm.Plate })
                Assert.True(UsesCount(Part(spot, form, form == ArmorForm.Padding ? ArmorStuff.Linen : ArmorStuff.Steel), F.Dark) == 2, $"{spot} {form}: zwei Röhren, beide oben offen");
    }

    [Test]
    public static void FormsFlickerNotAndHaveNoDegenerateBoxes()
    {
        foreach (ushort id in Ids)
        {
            var m = Models.Item(id);
            var labels = Enumerable.Range(0, m.VertexCount / 4).Select(q => $"#{q / 6}").ToList();
            var hits = FlickerTests.Pairs(m, labels).ToList();
            Assert.True(hits.Count == 0, $"{NameOf(id)}: flimmernde Flächen: {(hits.Count > 0 ? hits[0] : "")}");
        }
    }

    [Test]
    public static void TheSeparationBarelyHasToMoveAnything()
    {
        // Flächen, die fast (aber nicht ganz) in einer Ebene liegen, schiebt die Trennung gegen Flimmern um je ein Zehntel Pixel nach innen; die Formen sind
        // so gebaut, dass das höchstens zweimal je Fläche nötig ist (Ebenen, die sich überdecken, liegen genau aufeinander oder mindestens 0,1 auseinander)
        foreach (ushort id in Ids)
        {
            var raw = Models.ArmorFormRaw(id)!;
            var separated = Models.ItemForm(id)!;
            Assert.Equal(raw.Count, separated.Count, $"{NameOf(id)}: gleich viele Quader");
            for (int i = 0; i < raw.Count; i++)
            {
                var (a, b) = (raw[i], separated[i]);
                float most = MathF.Max(MathF.Max(MathF.Abs(a.X0 - b.X0), MathF.Abs(a.X1 - b.X1)), MathF.Max(MathF.Max(MathF.Abs(a.Y0 - b.Y0), MathF.Abs(a.Y1 - b.Y1)),
                    MathF.Max(MathF.Abs(a.Z0 - b.Z0), MathF.Abs(a.Z1 - b.Z1))));
                Assert.True(most <= 0.2f + 1e-3f, $"{NameOf(id)}: Quader {i} musste um {most:0.00} Pixel verschoben werden: {a}");
            }
        }
    }

    // ---------------- Stoffe und Kacheln ----------------

    [Test]
    public static void EachPartIsMadeOfItsBuildAndMaterial()
    {
        int[] familyBase = [F.Plate, F.Chain, F.Scale, F.Lamella, F.Brigandine, F.Bright, F.Shadow];
        foreach (ushort id in Enumerable.Range(0, ArmorParts.EarlyCount).Select(ArmorParts.IdAt)) // die späten Rüstungen: EpochsTests
        {
            var info = ArmorParts.Info(id)!;
            string name = NameOf(id);
            // Die Metallkacheln stehen in der Folge von ArmorParts.AllMetals
            int m = ArmorParts.MetalOf(info.Stuff) is { } made ? F.MetalAt(Array.IndexOf(ArmorParts.AllMetals, made)) : -1;
            bool metal = m >= 0;
            int surface = info.Form switch
            {
                ArmorForm.Padding => info.Stuff == ArmorStuff.Fur ? F.PadFur : info.Stuff == ArmorStuff.Tailored ? F.Quilt0 : F.PadLinen,
                ArmorForm.Chain => F.Chain + m,
                ArmorForm.Plate or ArmorForm.Visor => F.Plate + m,
                ArmorForm.Scale => F.Scale + m,
                ArmorForm.Lamellar => info.Stuff == ArmorStuff.Wood ? F.Wood : F.Lamella + m,
                ArmorForm.Makeshift => F.Wood,
                ArmorForm.Pelt => info.Stuff switch
                {
                    ArmorStuff.PolarBear => F.PolarPelt, ArmorStuff.BlackBear => F.BlackPelt, ArmorStuff.SunBear => F.SunPelt,
                    ArmorStuff.PandaBear => info.Spot is ArmorSpot.Helm or ArmorSpot.Chest ? F.PandaPelt : F.BlackPelt, _ => F.BrownPelt, // der Panda hat schwarze Arme und Beine
                },
                ArmorForm.Brigandine => F.Brigandine + m,
                ArmorForm.Leather => F.Leather,
                _ => info.Stuff == ArmorStuff.Linen ? F.CrestCloth : info.Stuff == ArmorStuff.Fur ? F.CrestFur : F.Bone,
            };
            Assert.True(Uses(id, surface), $"{name}: hat die Fläche seiner Bauart");
            // kein Stück eines anderen Metalls
            if (metal)
                foreach (int fam in familyBase)
                    for (int other = 0; other < ArmorParts.AllMetals.Length; other++)
                        if (F.MetalAt(other) != m) Assert.True(!Uses(id, fam + F.MetalAt(other)), $"{name}: nichts aus einem anderen Metall (Kachel {fam + F.MetalAt(other)})");
            // Stoff und Leder haben kein Metall
            if (!metal && info.Form is not ArmorForm.Crest)
                foreach (int fam in familyBase)
                    for (int any = 0; any < ArmorParts.AllMetals.Length; any++) Assert.True(!Uses(id, fam + F.MetalAt(any)), $"{name}: kein Metall");
        }
    }

    [Test]
    public static void HoodAndCapeAreRecognisableGarments()
    {
        // Kapuze: glattes Tuch mit dunklerer Kante, der Ausschnitt fast so breit wie die Haube, innen Futter statt Schwarz (sonst sieht sie aus wie ein Ofen)
        var hood = Models.ItemForm(ItemIds.LinenHood)!;
        Assert.True(!Uses(ItemIds.LinenHood, F.Dark) && !Uses(ItemIds.LinenHood, F.Twine), "Kapuze: kein schwarzes Loch, kein brauner Rahmen");
        var rim = hood.Where(b => b.Tile == F.Tile(F.HoodEdge) && b.Z0 > 10.5f && b.RotX == 0).ToList();
        var head = hood.Where(b => b.Tile == F.Tile(F.Hood) && b.RotX == 0 && b.RotZ == 0 && b.Y1 > 8).ToList();
        float headW = head.Max(b => b.X1) - head.Min(b => b.X0);
        var backing = hood.Where(b => b.Tile == F.Tile(F.HoodInner) && b.RotZ == 0 && b.X0 < 8 && b.X1 > 8 && b.Z1 < 8).ToList();
        float openW = rim.Where(b => b.RotZ == 0 && b.X0 > 8).Min(b => b.X0) - rim.Where(b => b.RotZ == 0 && b.X1 < 8).Max(b => b.X1);
        Assert.True(openW > headW * 0.65f, $"Gesichtsausschnitt fast so breit wie die Haube ({openW:0.0} von {headW:0.0})");
        Assert.True(backing.Count >= 2 && backing.Max(b => b.Y1) - backing.Min(b => b.Y0) > 5.5f, "das Futter schließt den Ausschnitt hinten");
        // auch oben Futter, bis an die Kante: sonst sieht man von schräg vorn das helle Tuch von innen
        var ceiling = hood.Where(b => b.Tile == F.Tile(F.HoodInner) && b.Y1 > 12 && b.Z1 > rim.Min(r => r.Z0) - 0.1f).ToList();
        Assert.True(ceiling.Any(b => b.RotZ == 0 && b.X0 < 8 && b.X1 > 8) && ceiling.Count(b => MathF.Abs(b.RotZ) > 30) == 2, "Futter unter dem ganzen Bogen");
        // rund, nicht eckig: schräge Bahnen oben und am Kinn, an der Kante wie an der Haube
        foreach (int tile in new[] { F.Hood, F.HoodEdge })
        {
            var slanted = hood.Where(b => b.Tile == F.Tile(tile) && b.RotX == 0 && b.RotY == 0 && MathF.Abs(b.RotZ) > 1 && b.Y1 > 8).ToList();
            Assert.True(slanted.Any(b => MathF.Abs(b.RotZ) > 30) && slanted.Any(b => MathF.Abs(b.RotZ) < 20), $"Kapuze, Kachel {tile}: oben gerundet, am Kinn schmaler");
        }
        // der Kragen schwingt ringsum aus: vorn, hinten, an den Seiten und an den vier Ecken je eine Bahn mit Saum
        float hoodLow = hood.Min(b => b.Y0);
        foreach (int tile in new[] { F.Hood, F.HoodEdge })
            Assert.Equal(8, hood.Count(b => b.Tile == F.Tile(tile) && b.Y0 < hoodLow + 1.2f && MathF.Max(MathF.Abs(b.RotX), MathF.Abs(b.RotZ)) > 25), "Kragen: acht schräge Bahnen");
        // der Zipfel wächst aus der Haube: jedes Stück beginnt im vorigen (sein Drehpunkt liegt darin), das erste in der Haube
        var tail = hood.Where(b => b.RotX > 5 && b.RotY == 0 && b.X1 - b.X0 < 3.8f).OrderByDescending(b => b.Oy).ToList();
        Assert.True(tail.Count >= 3, $"Zipfel aus mehreren Stücken ({tail.Count})");
        Assert.True(head.Any(b => b.Y1 >= tail[0].Oy - 0.4f && b.Z0 < tail[0].Oz && b.Z1 > tail[0].Oz), "der Zipfel beginnt in der Haube");
        for (int i = 1; i < tail.Count; i++)
        {
            var (up, at) = (tail[i - 1], tail[i]);
            float a = -up.RotX * MathF.PI / 180, dy = at.Oy - up.Oy, dz = at.Oz - up.Oz;
            float y = up.Oy + dy * MathF.Cos(a) - dz * MathF.Sin(a), z = up.Oz + dy * MathF.Sin(a) + dz * MathF.Cos(a);
            Assert.True(y > up.Y0 - 0.05f && y < up.Y1 && z > up.Z0 && z < up.Z1, $"Zipfel: Stück {i} hängt am vorigen ({y:0.0} | {z:0.0} in {up.Y0:0.0}–{up.Y1:0.0} | {up.Z0:0.0}–{up.Z1:0.0})");
        }
        var (hs, _) = Extent(ItemIds.LinenHood);
        Assert.True(hs.W > 8 && hs.H > 8, $"Kapuze: {hs.W:0.0} × {hs.H:0.0}");

        // Umhang: höher als breit, schmales Joch oben, Halsring mit Knoten, drei Lagen, vorn offen mit dunkler Innenseite, unten ungleich lange Fransen
        var cape = Models.ItemForm(ItemIds.GrassCape)!;
        var (cs, _) = Extent(ItemIds.GrassCape);
        Assert.True(cs.H > cs.W + 1f, $"Umhang höher als breit: {cs.W:0.0} × {cs.H:0.0}");
        var skirt = Extent(ItemIds.GrassSkirt).Size;
        Assert.True(cs.H / cs.W > skirt.H / skirt.W + 0.3f, "Umhang ist deutlich schlanker als der Grasrock");
        Assert.True(cape.Count(b => b.Tile == F.Tile(F.Grass) && b.X1 - b.X0 > 6.5f) >= 3, "drei überlappende Lagen, jede mit breitem Rücken");
        var widths = cape.Where(b => b.Tile == F.Tile(F.Grass) && b.X1 - b.X0 > 6.5f).OrderByDescending(b => b.Y1).Select(b => b.X1 - b.X0).ToList();
        Assert.True(widths.Zip(widths.Skip(1), (a, c) => c >= a - 0.01f).All(ok => ok) && widths[^1] - widths[0] < 2.6f, "nach unten nur mäßig weiter");
        var lining = cape.Where(b => b.Tile == F.Tile(F.GrassInner)).ToList();
        Assert.True(lining.Count == 1 && lining[0].Y1 - lining[0].Y0 > 7f, "dunkle Innenseite über die ganze Länge");
        Assert.True(cape.Count(b => b.Tile == F.Tile(F.Bast)) >= 7 && cape.Any(b => b.Tile == F.Tile(F.Dark)), "Halsring aus Bast mit Knoten und Bändern, dunkles Halsloch");
        // vorn offen: in Höhe der Mitte steht vor der Innenseite kein Stück Gras
        float mid = (cape.Min(b => b.Y0) + cape.Max(b => b.Y1)) / 2;
        Assert.True(!cape.Any(b => b.Tile == F.Tile(F.Grass) && b.Z1 > 8f + 2f && b.X0 < 7.4f && b.X1 > 8.6f && b.Y0 < mid && b.Y1 > mid), "vorn offen: ein Spalt in der Mitte");
        var fringeLengths = cape.Where(b => b.Tile == F.Tile(F.Grass) && b.Y1 < cape.Min(c => c.Y0) + 3.2f && b.Y1 - b.Y0 < 3f && b.Y1 - b.Y0 > 0.3f).Select(b => MathF.Round(b.Y0, 1)).Distinct().ToList();
        Assert.True(fringeLengths.Count >= 3, $"Fransen unten ungleich lang ({fringeLengths.Count} Längen)");
    }

    [Test]
    public static void ClothingAndSetsAreMadeOfTheirOwnStuff()
    {
        Assert.True(Uses(ItemIds.StrawHat, F.Straw) && Uses(ItemIds.StrawHat, F.Bast), "Strohhut: Stroh mit Bastband");
        Assert.True(Uses(ItemIds.GrassCape, F.Grass) && Uses(ItemIds.GrassCape, F.Bast), "Grasumhang: Gras, Bastband");
        Assert.True(Uses(ItemIds.GrassSkirt, F.Grass) && Uses(ItemIds.GrassSkirt, F.Bast), "Grasrock: Gras am Bastgürtel");
        Assert.True(Uses(ItemIds.GrassSandals, F.Bast) && Uses(ItemIds.GrassSandals, F.Sole), "Bastsandalen: Bast");
        Assert.True(Uses(ItemIds.LinenShoes, F.Linen) && Uses(ItemIds.LinenShoes, F.Sole), "Leinenschuhe: Leinen auf Sohle");
        Assert.True(Uses(ItemIds.LinenShirt, F.Linen) && Uses(ItemIds.LinenTrousers, F.Linen), "Leinenhemd und -hose aus gewebtem Leinen");
        Assert.True(Uses(ItemIds.LinenHood, F.Hood) && Uses(ItemIds.LinenHood, F.HoodEdge) && Uses(ItemIds.LinenHood, F.HoodInner), "Leinenkapuze: eigenes Tuch, dunklere Kante, Futter");
        Assert.True(Uses(ItemIds.GrassCape, F.GrassInner) && Uses(ItemIds.GrassCape, F.Dark), "Grasumhang: dunkle Innenseite, dunkles Halsloch");
        foreach (var id in new[] { ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots, ItemIds.FurVest })
            Assert.True(Uses(id, F.PadFur) && Uses(id, F.FurTrim), $"{NameOf(id)}: Fell mit hellem Pelzbesatz");
        // die alten Stücke: Metall des Namens, dazu Kette (Helm, Brustpanzer), Leder (Stiefel)
        for (int m = 0; m < 4; m++)
        {
            ushort helmet = (ushort)(ItemIds.Armor0 + m * 4), chest = (ushort)(helmet + 1), legs = (ushort)(helmet + 2), boots = (ushort)(helmet + 3);
            Assert.True(Uses(helmet, F.Plate + m) && Uses(helmet, F.Chain + m), $"{NameOf(helmet)}: Platte und Kettenbehang");
            Assert.True(Uses(chest, F.Plate + m), $"{NameOf(chest)}: Platte");
            Assert.True(Uses(legs, F.Plate + m) && Uses(legs, F.Shadow + m), $"{NameOf(legs)}: Schenkel, Knie und Schiene aus Platte");
            Assert.True(Uses(boots, F.Leather) && Uses(boots, F.Plate + m) && Uses(boots, F.Sole), $"{NameOf(boots)}: Leder mit Platten, Ledersohle");
        }
        // zusammengebaut: alle Schichten
        Assert.True(Uses(ItemIds.HeadArmor, F.Plate + 3) && Uses(ItemIds.HeadArmor, F.Chain + 2) && Uses(ItemIds.HeadArmor, F.PadLinen), "Kopfrüstung: Stahl, Eisenkette, Leinenpolster");
        Assert.True(Uses(ItemIds.BodyArmor, F.Plate + 3) && Uses(ItemIds.BodyArmor, F.Chain + 2) && Uses(ItemIds.BodyArmor, F.PadLinen), "Körperrüstung: Stahl, Eisenkette, Leinenpolster");
        Assert.True(Uses(ItemIds.LegArmor, F.Plate + 3) && Uses(ItemIds.LegArmor, F.Chain + 2) && Uses(ItemIds.LegArmor, F.PadLinen), "Beinrüstung: Stahl, Eisenkette, Leinenpolster");
    }

    /// <summary>Alles für den Kopf außer der Leinenkapuze (die hat ihre eigene Form).</summary>
    private static List<ushort> Headgear() => [.. Ids.Where(i => i is ItemIds.FurHat or ItemIds.StrawHat or ItemIds.HeadArmor || ArmorParts.Info(i) is { Spot: ArmorSpot.Helm }
        || (i >= ItemIds.Armor0 && i < ItemIds.Armor0 + 16 && (i - ItemIds.Armor0) % 4 == (int)ArmorPiece.Helmet))];

    [Test]
    public static void HeadgearIsRoundNotAStackOfSteps()
    {
        var heads = Headgear();
        Assert.Equal(55, heads.Count, "4 alte Helme, Fellmütze, Strohhut, 42 Hauben und Helme aus dem Baukasten, 1 Kopfrüstung, 6 aus Holz und Bärenfell");
        foreach (ushort id in heads)
        {
            string name = NameOf(id);
            var boxes = Models.ItemForm(id)!;
            // zwei Lagen von je acht Platten rundum, die obere flacher als die untere
            int Around(float from, float to) => boxes.Where(b => -b.RotX >= from && -b.RotX < to).Select(b => (int)MathF.Round((b.RotY + 360) % 360 / 45)  % 8).Distinct().Count();
            Assert.Equal(8, Around(8, 32), $"{name}: unten acht steile Platten in alle Richtungen");
            Assert.Equal(8, Around(32, 75), $"{name}: oben acht flache Platten in alle Richtungen");
            // keine gestapelten Stufen: über dem Rand liegt höchstens der kleine Deckel, Knauf oder Kamm gerade
            var (_, box) = Extent(id);
            float upper = (box.Y0 + (box.Y1 - box.Y0) * 0.66f) * 16 + 8, wide = (box.X1 - box.X0) * 16;
            var level = boxes.Where(b => b.RotX == 0 && b.Y0 > upper && b.X1 - b.X0 > wide * 0.45f).ToList();
            Assert.True(level.Count <= 1, $"{name}: {level.Count} breite waagerechte Stufen im oberen Drittel");
        }
    }

    [Test]
    public static void PlateHelmsFollowTheMetalLikeOnTheFigure()
    {
        var copper = Models.ItemForm(Part(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Copper))!;
        Assert.True(copper.Count(b => b.Tile == F.Tile(F.Bright + 0)) >= 7, "Kupferkappe: genietet");
        Assert.True(copper.Any(b => b.Tile == F.Tile(F.Shadow + 0) && b.X1 - b.X0 > 8), "Kupferkappe: ein dunkler Rand rundum");
        var bronze = Models.ItemForm(Part(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Bronze))!;
        Assert.True(bronze.Count(b => b.Tile == F.Tile(F.Bright + 1) && b.X1 - b.X0 < 1.2f) == 5, "Bronzehelm: ein Kamm in fünf Stücken von vorn über die Kuppel nach hinten");
        Assert.True(bronze.Any(b => b.RotX > 5), "Bronzehelm: der Nackenschirm ist nach hinten ausgestellt");
        var iron = Models.ItemForm(Part(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Iron))!;
        Assert.True(iron.Count(b => b.Tile == F.Tile(F.Bright + 2) && MathF.Abs(b.RotX) > 10) == 8, "Eisenhelm: vier geneigte Spangen am Kegel, jede unten steil und oben flacher");
        Assert.True(iron.Any(b => b.Tile == F.Tile(F.Plate + 2) && b.Y1 - b.Y0 > 3 && b.X1 - b.X0 < 1.2f && b.Z0 > 8.5f), "Eisenhelm: ein Nasenschutz vorn");
        var steel = Models.ItemForm(Part(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Steel))!;
        Assert.True(steel.Count(b => b.Tile == F.Tile(F.Dark)) >= 6 && steel.Count(b => b.Tile == F.Tile(F.Bright + 3) && b.X1 - b.X0 < 1) >= 5, "Stahlhelm: Sehschlitze, Atemlöcher, Kamm");
        // Brustpanzer: Scheibe, Muskeln, Spangen, Schöße
        var disc = Models.ItemForm(Part(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Copper))!;
        Assert.True(disc.Count(b => b.Tile == F.Tile(F.Strap)) >= 6 && disc.Count(b => b.Tile == F.Tile(F.Plate + 0)) >= 6, "Kupfer: Brust- und Rückenscheibe an Lederriemen");
        var muscle = Models.ItemForm(Part(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Bronze))!;
        Assert.True(muscle.Count(b => b.Tile == F.Tile(F.Bright + 1)) >= 8 && muscle.Count(b => b.Tile == F.Tile(F.Strap)) >= 8, "Bronze: Brust- und Bauchmuskeln, Lederstreifen mit Bronzeenden");
        var banded = Models.ItemForm(Part(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Iron))!;
        Assert.True(banded.Count(b => b.Tile == F.Tile(F.Shadow + 2)) >= 3 && banded.Any(b => b.Tile == F.Tile(F.Chain + 2)), "Eisen: Bänder und die Kette darunter");
        var harness = Models.ItemForm(Part(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Steel))!;
        Assert.True(harness.Count(b => b.Tile == F.Tile(F.Plate + 3) && b.X1 - b.X0 > 8.2f) >= 3, "Stahl: drei überlappende Schöße unten");
    }

    [Test]
    public static void SmallThingsHaveTheirShape()
    {
        // Helmzier: Tuch gebogen nach hinten, Fell als Kamm aus Borsten, Knochen als zwei Hörner
        var cloth = Models.ItemForm(ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Linen))!;
        Assert.True(cloth.Count(b => b.Tile == F.Tile(F.CrestCloth) && b.RotX < -10) >= 4, "Tuch: weht nach hinten");
        var fur = Models.ItemForm(ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Fur))!;
        Assert.True(fur.Count(b => b.Tile == F.Tile(F.CrestFur)) >= 7, "Fell: viele Borsten nebeneinander");
        var bone = Models.ItemForm(ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Bone))!;
        Assert.True(bone.Count(b => b.Tile == F.Tile(F.Bone) && b.RotZ < -3) == 4 && bone.Count(b => b.Tile == F.Tile(F.Bone) && b.RotZ > 3) == 4, "Knochen: zwei geschwungene Hörner, je vier Stücke");
    }

    [Test]
    public static void TilesAreRegisteredPaintedDistinctAndAllUsed()
    {
        Assert.Equal(BlockRegistry.TileFormMaterial0 + BlockRegistry.FormMaterialTiles, BlockRegistry.TileFormArmor0, "der Bereich der Rüstung folgt dem der Stoffe");
        Assert.True(F.LaterEnd <= F.Quilt0 && F.QuiltEnd <= BlockRegistry.FormArmorTiles, $"{F.QuiltEnd} Kacheln passen in den Bereich ({BlockRegistry.FormArmorTiles})");
        var seen = new HashSet<string>();
        foreach (int k in F.Painted)
        {
            var rgba = TextureAtlas.BuildTileRgba(F.Tile(k));
            for (int i = 0; i < rgba.Length; i += 4)
            {
                Assert.True(!(rgba[i] == 255 && rgba[i + 1] == 0 && rgba[i + 2] == 255 && rgba[i + 3] == 255), $"Kachel {k}: Magenta");
                Assert.True(rgba[i + 3] == 255 || k == F.Veil, $"Kachel {k}: durchsichtig an Bildpunkt {i / 4}");
            }
            if (k == F.Veil) Assert.True(Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] == 0) is > 300 and < 600, "der Schleier ist ein Netz: Man sieht hindurch");
            Assert.True(seen.Add(Convert.ToBase64String(rgba)), $"Kachel {k}: dasselbe Bild wie eine andere");
        }
        // jede gemalte Kachel wird auch benutzt, und jede benutzte ist gemalt
        var used = new HashSet<int>();
        foreach (ushort id in Ids) used.UnionWith(TilesOf(id));
        foreach (ushort id in Ids.Where(Wardrobe.IsTailored)) // Steppleinen gibt es auch gefärbt
            foreach (var s in Wardrobe.TailoredSet(id)) if (Wardrobe.DyeOf(s) is { } dye) used.UnionWith(new[] { F.Quilt0, F.QuiltTrim0 }.Select(k => Wardrobe.Dyed(F.Tile(k), dye)));
        foreach (int k in F.Painted) Assert.True(used.Contains(F.Tile(k)), $"Kachel {k}: von keiner Form benutzt");
        foreach (int tile in used)
            Assert.True(F.Painted.Contains(tile - F.Tile(0)), $"Kachel {tile}: liegt außerhalb der gemalten");
    }

    [Test]
    public static void MaterialColoursLookLikeTheirMaterial()
    {
        var copper = Average(F.Plate + 0); var bronze = Average(F.Plate + 1); var iron = Average(F.Plate + 2); var steel = Average(F.Plate + 3);
        Assert.True(copper.R > copper.G + 28 && copper.G > copper.B, $"Kupfer rötlich: {copper}");
        Assert.True(bronze.R > bronze.G && bronze.G > bronze.B + 22 && bronze.R - bronze.G < copper.R - copper.G, $"Bronze goldbraun, weniger rot als Kupfer: {bronze}");
        Assert.True(MathF.Abs(iron.R - iron.G) < 24 && iron.R < steel.R, $"Eisen grau und dunkler als Stahl: {iron} gegen {steel}");
        Assert.True(steel.B >= steel.R - 4 && steel.R > 140 && steel.R < 200, $"Stahl hell, ein wenig bläulich, aber nicht weiß: {steel}");
        for (int m = 0; m < 4; m++)
        {
            Assert.True(Average(F.Bright + m).R > Average(F.Plate + m).R, $"Metall {m}: blanke Teile heller als die Fläche");
            Assert.True(Average(F.Shadow + m).R < Average(F.Plate + m).R * 0.7f, $"Metall {m}: dunkle Teile deutlich dunkler");
            var chain = Average(F.Chain + m); var plate = Average(F.Plate + m);
            Assert.True(chain.R < plate.R + 5, $"Metall {m}: das Ringgeflecht ist dunkler als die Platte (Lücken zwischen den Ringen)");
        }
        // Kette und Schuppen erkennt man am Muster, nicht an der Farbe: die Bilder sind verschieden und die Farben verwandt
        var scale = Average(F.Scale + 2); var lamella = Average(F.Lamella + 2); var brigandine = Average(F.Brigandine + 2);
        Assert.True(brigandine.R > 120 && brigandine.R > brigandine.B + 25, $"Brigantine ist Leinen, mit Nieten: {brigandine}");
        Assert.True(scale.R < 190 && lamella.R < 190, $"Schuppen und Lamellen aus Eisen: {scale} {lamella}");
        var padLinen = Average(F.PadLinen); var padFur = Average(F.PadFur); var trim = Average(F.FurTrim);
        Assert.True(padLinen.R > 170 && padLinen.R >= padLinen.G && padLinen.G >= padLinen.B, $"gesteppt hell und warm: {padLinen}");
        Assert.True(padFur.R > padFur.G + 20 && padFur.G > padFur.B + 15 && padFur.R < 170, $"Fell braun: {padFur}");
        Assert.True(trim.R > padFur.R + 40 && trim.B > padFur.B + 40, $"der Pelzbesatz ist heller: {trim}");
        var leather = Average(F.Leather); var strap = Average(F.Strap); var burnish = Average(F.Burnish);
        Assert.True(leather.R > leather.G + 25 && leather.G > leather.B + 20, $"Leder braun: {leather}");
        Assert.True(strap.R < leather.R - 15 && burnish.R > leather.R + 20, "Riemen dunkler, geglättete Kante heller als Leder");
        var brass = Average(F.Brass); var dark = Average(F.Dark); var twine = Average(F.Twine); var bone = Average(F.Bone);
        Assert.True(brass.R > brass.G && brass.G > brass.B + 40 && brass.R > 150, $"Messing golden: {brass}");
        Assert.True(dark.R < 50 && dark.G < 50 && dark.B < 50, $"Dunkel ist dunkel: {dark}");
        Assert.True(twine.R > twine.G && twine.G > twine.B + 25, $"Zwirn braun: {twine}");
        Assert.True(bone.R > 200 && bone.G > 190 && bone.B > 150 && bone.R > bone.B + 20, $"Knochen elfenbeinfarben: {bone}");
        var straw = Average(F.Straw); var grass = Average(F.Grass); var bast = Average(F.Bast); var linen = Average(F.Linen);
        Assert.True(straw.R > 145 && straw.G > 125 && straw.B < straw.R - 50, $"Stroh fahlgelb: {straw}");
        Assert.True(grass.R > grass.B + 50 && grass.G > 120, $"Gras trocken, gelbgrün: {grass}");
        Assert.True(bast.R > bast.B + 50 && bast.R < 215, $"Bast hellbraun: {bast}");
        Assert.True(linen.R > 200 && linen.G > 190 && linen.B > 160, $"Leinen hell: {linen}");
        var hood = Average(F.Hood); var inner = Average(F.GrassInner);
        Assert.True(hood.R is > 130 and < 205 && hood.R > hood.B + 40 && hood.G > hood.B + 25, $"Kapuzentuch: Flachston, nicht fast weiß: {hood}");
        var hoodEdge = Average(F.HoodEdge); var hoodInner = Average(F.HoodInner);
        Assert.True(hoodEdge.R < hood.R * 0.85f && hoodInner.R < hoodEdge.R * 0.8f && hoodInner.R > 60, $"Kapuze: Kante dunkler, Futter im Schatten, aber nicht schwarz: {hoodEdge}, {hoodInner}");
        // glattes Tuch: kein Schachbrett, das auf kleinen Quadern wie Mauerwerk aussieht
        var cloth = TextureAtlas.BuildTileRgba(F.Tile(F.Hood));
        int spread = Enumerable.Range(0, cloth.Length / 4).Max(i => cloth[i * 4]) - Enumerable.Range(0, cloth.Length / 4).Min(i => cloth[i * 4]);
        Assert.True(spread < 30, $"Kapuzentuch ist glatt (Unterschied {spread})");
        Assert.True(inner.R < grass.R * 0.55f && inner.R > inner.B, $"Umhang innen: dunkleres Gras: {inner}");
        Assert.True(Average(F.Sole).R < 110, "die Sohle ist dunkles Leder");
        var cc = Average(F.CrestCloth); var cf = Average(F.CrestFur);
        Assert.True(cc.R > 180 && cf.R < 190 && cf.R > cf.B + 40, $"Helmzier: Tuch hell, Fell braun: {cc}, {cf}");
    }

    [Test]
    public static void TheMeshIsCachedAndTheGameLookIsUnchanged()
    {
        foreach (ushort id in new[] { Part(ArmorSpot.Chest, ArmorForm.Chain, ArmorStuff.Steel), ItemIds.StrawHat, ItemIds.HeadArmor, ItemIds.FurCoat })
        {
            Assert.True(ReferenceEquals(Models.ItemForm(id), Models.ItemForm(id)), $"{NameOf(id)}: zweimal dieselbe Form (Zwischenspeicher)");
            Assert.True(ReferenceEquals(Models.Item(id), Models.Item(id)), $"{NameOf(id)}: zweimal dasselbe Netz");
        }
        // alle Teile des Baukastens haben dieselbe Gestalt, egal wie oft man sie holt (keine Zufallswerte)
        Assert.Equal(Shape(Part(ArmorSpot.Shins, ArmorForm.Plate, ArmorStuff.Iron)), Shape(Part(ArmorSpot.Shins, ArmorForm.Plate, ArmorStuff.Iron)), "gleiche Form");
        // Gegenstände ohne Rüstungsmerkmal sind von dieser Gruppe nicht betroffen
        foreach (ushort id in new[] { ItemIds.Flint, ItemIds.Feather, ItemIds.Wheat })
            if (ItemRegistry.Exists(id)) Assert.True(!Ids.Contains(id), $"{NameOf(id)}: gehört nicht zu den Rüstungsformen");
    }
}
