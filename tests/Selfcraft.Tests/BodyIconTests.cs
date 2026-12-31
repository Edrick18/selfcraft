using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bilder im Inventar: Blöcke und Gegenstände stehen im Fach als Körper, oben hell, rechts dunkel; was keinen hat oder schon schräg gemalt ist, behält sein Bild.</summary>
public static class BodyIconTests
{
    private const int N = BodyIcons.Size;

    private static List<ItemDef> Bodies() => ItemCatalog.Listed.Where(d => BodyIcons.Is(d.Id)).ToList();

    private static int Alpha(byte[] d, int x, int y) => d[(y * N + x) * 4 + 3];

    /// <summary>Mittlere Helligkeit der deckenden Bildpunkte in einem Feld.</summary>
    private static double Light(byte[] d, int x0, int y0, int x1, int y1)
    {
        var seen = (from y in Enumerable.Range(y0, y1 - y0) from x in Enumerable.Range(x0, x1 - x0) where Alpha(d, x, y) > 150 select (y * N + x) * 4).ToList();
        return seen.Count == 0 ? 0 : seen.Average(i => (d[i] + d[i + 1] + d[i + 2]) / 3.0);
    }

    [Test]
    public static void EveryBodyIsSeenInItsSlot()
    {
        var bad = new List<string>();
        foreach (var item in Bodies())
        {
            var d = BodyIcons.Image(item.Id);
            int solid = Enumerable.Range(0, N * N).Count(i => d[i * 4 + 3] >= 128);
            double light = Light(d, 0, 0, N, N);
            if (d.Length != N * N * 4) bad.Add($"{item.Name}: Größe {d.Length}");
            if (solid < N * N * 0.05) bad.Add($"{item.Name}: nur {solid} Bildpunkte");
            if (light < 45) bad.Add($"{item.Name}: zu dunkel für das Fach ({light:0})"); // das Fach selbst hat etwa 35
            if (Enumerable.Range(0, N).Any(i => Alpha(d, i, 0) + Alpha(d, i, N - 1) + Alpha(d, 0, i) + Alpha(d, N - 1, i) > 0)) bad.Add($"{item.Name}: stößt an den Rand");
        }
        Assert.True(bad.Count == 0, string.Join("; ", bad));
    }

    [Test]
    public static void FullBlocksAreCubesWithLightFromAbove()
    {
        var bad = new List<string>();
        int cubes = 0;
        foreach (var item in Bodies().Where(d => BlockRegistry.Exists(d.Id) && BlockRegistry.Get(d.Id).Render == RenderKind.Opaque && Models.LookOf(d.Id) == ItemLook.Cube))
        {
            cubes++;
            var d = BodyIcons.Image(item.Id);
            var side = TextureAtlas.BuildTileRgba(BlockRegistry.Get(item.Id).TileSide);
            bool leaves = Enumerable.Range(0, side.Length / 4).Any(i => side[i * 4 + 3] < 128);
            // Sechseck: Spitze oben in der Mitte, die Ecken des Fachs frei, die Mitte gefüllt
            if (Alpha(d, 3, 3) + Alpha(d, N - 4, 3) + Alpha(d, 3, N - 4) + Alpha(d, N - 4, N - 4) > 0) bad.Add($"{item.Name}: Ecken nicht frei");
            if (!leaves && Alpha(d, N / 2, N / 2) < 250) bad.Add($"{item.Name}: Mitte leer");
            double left = Light(d, 10, 28, 28, 44), right = Light(d, 36, 28, 54, 44);
            if (left <= right * (leaves ? 1.05 : 1.1)) bad.Add($"{item.Name}: links {left:0}, rechts {right:0}");
        }
        Assert.True(cubes > 60, $"{cubes} volle Würfel");
        Assert.True(bad.Count == 0, string.Join("; ", bad));
        var stone = BodyIcons.Image(BlockIds.Stone); // oben und an den Seiten dieselbe Kachel
        Assert.True(Light(stone, 22, 10, 42, 22) > Light(stone, 10, 28, 28, 44) * 1.1, "die Oberseite ist am hellsten");
    }

    [Test]
    public static void NoTwoBodiesLookTheSame()
    {
        var same = Bodies().GroupBy(d => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BodyIcons.Image(d.Id)))).Where(g => g.Count() > 1);
        Assert.Equal("", string.Join("; ", same.Select(g => string.Join(" = ", g.Select(d => d.Name)))), "gleiche Bilder");
    }

    /// <summary>Alle Gegenstände außer Werkzeug und der Moderne (schon schräg gemalt) sind Körper, und jeder zeigt sich selbst. Was man formt, schlägt oder schmiedet, zeigt das Bild so, wie man es gemacht hat.</summary>
    [Test]
    public static void ItemsAreBodiesToo()
    {
        var flat = ItemCatalog.Listed.Where(d => !BlockRegistry.Exists(d.Id) && !BodyIcons.Is(d.Id) && Models.Tool(d.Id) is null && Modern.GroupOf(d.Id) is null).Select(d => d.Name).ToList();
        Assert.True(flat.Count == 0, $"noch flach: {string.Join(", ", flat)}");
        var made = Workpieces.All.Select(r => r.Output.Id).Concat(Forging.All.Select(r => r.Output.Id)).SelectMany(id => new[] { id, FireRules.Fired(id) }).Where(id => id != 0 && Models.Tool(id) is null && !BodyIcons.Is(id));
        Assert.Equal("", string.Join(", ", made.Distinct().Select(id => ItemRegistry.Get(id).Name)), "Werkstücke mit gemaltem Bild");
        foreach (var item in Bodies().Where(d => !BlockRegistry.Exists(d.Id))) Assert.Equal(item.Id, BodyIcons.Subject(item.Id), item.Name);
    }

    /// <summary>Oberarme, Unterarme, Schenkel und Waden aus einem Stoff muss man am Umriss auseinanderhalten können.</summary>
    [Test]
    public static void ArmAndLegPiecesHaveTheirOwnOutline()
    {
        ArmorSpot[] spots = [ArmorSpot.UpperArms, ArmorSpot.Forearms, ArmorSpot.Thighs, ArmorSpot.Shins];
        foreach (var (form, stuff) in new[] { (ArmorForm.Padding, ArmorStuff.Linen), (ArmorForm.Chain, ArmorStuff.Iron), (ArmorForm.Plate, ArmorStuff.Steel), (ArmorForm.Leather, ArmorStuff.Leather) })
            for (int a = 0; a < spots.Length; a++)
            for (int b = a + 1; b < spots.Length; b++)
            {
                var p = BodyIcons.Image(ArmorParts.Id(spots[a], form, stuff));
                var q = BodyIcons.Image(ArmorParts.Id(spots[b], form, stuff));
                int either = 0, differ = 0;
                for (int i = 3; i < p.Length; i += 4)
                {
                    if (p[i] >= 128 || q[i] >= 128) either++;
                    if (p[i] >= 128 != q[i] >= 128) differ++;
                }
                Assert.True(differ > either * 0.12, $"{form} {stuff}: {spots[a]} und {spots[b]} unterscheiden sich nur in {100 * differ / either} % des Umrisses");
            }
    }

    /// <summary>Schmales und Flaches liegt schräg im Fach: geschlagene Klingen und Köpfe sind kein Strich von der Kante, ein Brett kein waagrechter Streifen.</summary>
    [Test]
    public static void NarrowThingsLieAcrossTheSlot()
    {
        static (int W, int H) Box(ushort id)
        {
            var d = BodyIcons.Image(id);
            var at = Enumerable.Range(0, N * N).Where(i => d[i * 4 + 3] >= 128).ToList();
            return (at.Max(i => i % N) - at.Min(i => i % N) + 1, at.Max(i => i / N) - at.Min(i => i / N) + 1);
        }
        var heads = Enumerable.Range(0, 5).SelectMany(k => new[] { (ushort)(ItemIds.FlintHead0 + k), (ushort)(ItemIds.StoneHead0 + k) });
        foreach (ushort id in heads.Append(ItemIds.Board0))
        {
            var (w, h) = Box(id);
            Assert.True(w >= N / 2 && h >= N / 2, $"{ItemRegistry.Get(id).Name}: nur {w} × {h} Bildpunkte");
        }
    }

    /// <summary>In der Hand dieselbe Form wie im Fach: Hammer im Hammerwerk, Flamme an der Öllampe, Bienen am Korb, Kabel in der Durchführung.</summary>
    [Test]
    public static void HandShowsWhatTheSlotShows()
    {
        var other = Bodies().Where(d => Models.Item(d.Id).VertexCount != Models.IconBody(d.Id).VertexCount).ToList();
        Assert.True(other.All(d => Electrics.PartOf(d.Id) == ElectricPart.Lamp || d.Id == Graves.CandleLit || BlockRegistry.Exists(d.Id) && BlockRegistry.Get(d.Id).Render == RenderKind.Rotor),
            $"anders in der Hand: {string.Join(", ", other.Select(d => d.Name))}"); // nur brennende Lampen und Windräder
        bool Uses(ushort id, int tile) => Models.Item(id).Layers.Any(l => (int)l == tile);
        Assert.True(Uses(BlockIds.OilLamp, BlockRegistry.TileLampFlame) && Uses(BlockIds.SkepBees, BlockRegistry.TileLampFlame), "Flamme und Bienen");
        Assert.True(Models.Item(BlockIds.TripHammer).VertexCount > Models.Block(BlockIds.TripHammer)!.Count * 24, "der Hammer ist dabei");
    }

    /// <summary>Glas ist in der Welt fast unsichtbar, im Fach muss man es sehen.</summary>
    [Test]
    public static void GlassCanBeSeen()
    {
        foreach (var item in Bodies().Where(d => d.Name is "Glasblock" or "Glasscheibe"))
        {
            var d = BodyIcons.Image(item.Id);
            Assert.True(Alpha(d, N / 2, N / 2) > 150 && Light(d, 0, 0, N, N) > 100, item.Name);
        }
    }

    /// <summary>Was man anschaut, zeigt sich wie im Rucksack; was keinen eigenen Körper hat, behält sein gemaltes Bild.</summary>
    [Test]
    public static void WorldBlocksShowTheirItem()
    {
        foreach (ushort item in (ushort[])[BlockIds.Conveyor, BlockIds.ClayOven, BlockIds.Grabber, BlockIds.FruitPress])
        {
            var turned = BlockRegistry.All.Where(b => b is not null && b.Id != item && Facings.Has(b.Id) && Facings.Base(b.Id) == item).ToList();
            Assert.True(turned.Count > 0, $"{ItemRegistry.Get(item).Name}: gedrehte Fassungen gefunden");
            foreach (var b in turned) Assert.Equal(item, BodyIcons.Subject(b.Id), $"{b.Name}, gedreht");
        }
        Assert.Equal(BlockIds.WoodDoor, BodyIcons.Subject(BlockRegistry.All.First(b => b is not null && b.Id != BlockIds.WoodDoor && Doors.IsDoor(b.Id) && Doors.Base(b.Id) == BlockIds.WoodDoor).Id), "offene Tür");
        Assert.Equal(BlockIds.SlagBrick, BodyIcons.Subject(BlockIds.SlagBrick), "Schlackenstein");
        foreach (ushort flat in (ushort[])[BlockIds.TorchBurnedOut, BlockIds.GrapeVine, BlockIds.TallGrassCut, ItemIds.StickRod]) Assert.Equal((ushort)0, BodyIcons.Subject(flat), ItemRegistry.Get(flat).Name);
        foreach (var b in BlockRegistry.All)
            if (b is not null && BodyIcons.Subject(b.Id) is not 0 and var s) Assert.Equal(s, BodyIcons.Subject(s), b.Name); // das Bild gehört dem, der es zeigt
    }

    /// <summary>Lose Funde zeigen den Haufen, der am Boden liegt: jede Sorte ein eigenes Bild in der Farbe ihres Gesteins.</summary>
    [Test]
    public static void LooseFindsShowTheirOwnPile()
    {
        var loose = BlockRegistry.All.Where(b => b is not null && BlockRegistry.IsLoose(b.Id)).ToList();
        Assert.True(loose.Count >= Rocks.Count + 5, $"{loose.Count} lose Funde");
        foreach (var b in loose)
        {
            Assert.Equal(b.Id, BodyIcons.Subject(b.Id), $"{b.Name}: eigenes Bild");
            var d = BodyIcons.Image(b.Id);
            int filled = Enumerable.Range(0, N * N).Count(i => d[i * 4 + 3] > 128);
            Assert.True(filled > N * N / 12, $"{b.Name}: das Bild ist fast leer ({filled} von {N * N} Bildpunkten)");
        }
        var same = loose.GroupBy(b => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(BodyIcons.Image(b.Id)))).Where(g => g.Count() > 1);
        Assert.Equal("", string.Join("; ", same.Select(g => string.Join(" = ", g.Select(b => b.Name)))), "gleiche Bilder");
        double Of(ushort rock) => Light(BodyIcons.Image(Rocks.LooseOf(rock)), 0, 0, N, N);
        Assert.True(Of(Rocks.Chalk) > Of(BlockIds.Slate) * 1.3 && Of(Rocks.Marble) > Of(BlockIds.Basalt) * 1.3, "Kreide und Marmor sind hell, Schiefer und Basalt dunkel");
    }
}
