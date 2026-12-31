using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Betten je Epoche. Jeder Schlafplatz wird einmal als Ganzes gezeichnet: 16 breit, 32 lang (Kopfende bei z = 0, nach Norden), beim
/// Stockbett zwei Blöcke hoch. Daraus entstehen die Blöcke (Kopf- und Fußteil, untere und obere Liege), das verkleinerte Stück in der
/// Hand und das Symbol.
/// </summary>
public static partial class Models
{
    /// <summary>Der ganze Schlafplatz (nicht für die fünf der Steinzeit).</summary>
    public static IReadOnlyList<ModelBox> SleepWhole(SleepSpot spot)
    {
        var list = new List<ModelBox>();
        switch (spot.Item == spot.First ? spot.Key : Sleeping.Of(spot.Item)!.Key)
        {
            case "linen_bag": LinenBag(list); break;
            case "hide_bag": HideBag(list); break;
            case "travel_roll": TravelRoll(list); break;
            case "pelt_bag": PeltBag(list); break;
            case "soldier_bag": SoldierBag(list); break;
            case "bivouac_bag": BivouacBag(list); break;
            case "wax_bag": WaxBag(list); break;
            case "padded_bag": PaddedBag(list); break;
            case "rope_hammock": Hammock(list, net: true); break;
            case "linen_hammock": Hammock(list, net: false); break;
            case "strap_bed": StrapBed(list); break;
            case "box_bed": BoxBed(list); break;
            case "bronze_couch": BronzeCouch(list); break;
            case "alcove_bed": AlcoveBed(list); break;
            case "chest_bed": ChestBed(list); break;
            case "canopy_bed": CanopyBed(list); break;
            case "folding_bed": FoldingBed(list); break;
            case "bunk_bed": BunkBed(list, iron: false); break;
            case "iron_bunk": BunkBed(list, iron: true); break;
            case "spring_bed": SpringBed(list); break;
            case "heat_bed": HeatBedShape(list, on: false); break;
            case "comfort_bed": ComfortBedShape(list, on: false, raised: false); break;
            case "massage_bed" or "sleep_capsule" or "air_mattress" or "bivouac_tent": LateBedShape(list, spot.First, on: false, closed: true); break;
            default: throw new InvalidOperationException($"Kein Modell für {spot.Name}");
        }
        return list;
    }

    /// <summary>Ein Block eines Schlafplatzes: die Hälfte (und beim Stockbett die Etage) aus dem ganzen Modell geschnitten.</summary>
    private static ModelBox[] EpochSleeper(ushort block, SleepSpot spot)
    {
        bool head = Sleeping.IsHead(block), bunk = spot.OtherLevel != 0;
        float z0 = head ? 0 : 16, y0 = bunk && spot.Upper ? 16 : 0, y1 = bunk && !spot.Upper ? 16 : float.MaxValue;
        var parts = new List<ModelBox>();
        foreach (var b in SleepWhole(spot))
        {
            float za = MathF.Max(b.Z0, z0), zb = MathF.Min(b.Z1, z0 + 16), ya = MathF.Max(b.Y0, y0), yb = MathF.Min(b.Y1, y1);
            if (zb - za <= 0.01f || yb - ya <= 0.01f) continue;
            parts.Add(b with { Z0 = za - z0, Z1 = zb - z0, Y0 = ya - y0, Y1 = yb - y0 });
        }
        return TurnBoxes(Facings.Of(block), parts);
    }

    /// <summary>In der Hand und am Boden: das ganze Stück, halb so groß, damit man sieht, was man trägt.</summary>
    private static ModelBox[] SleepItem(ushort itemId)
    {
        var whole = SleepWhole(Sleeping.Of(itemId)!);
        float mid = (whole.Min(b => b.Y0) + whole.Max(b => b.Y1)) / 2;
        float X(float v) => (v - 8) / 2 + 8;
        float Y(float v) => (v - mid) / 2 + 8;
        float Z(float v) => v / 2;
        return [.. whole.Select(b => b with { X0 = X(b.X0), X1 = X(b.X1), Y0 = Y(b.Y0), Y1 = Y(b.Y1), Z0 = Z(b.Z0), Z1 = Z(b.Z1) })];
    }

    private static int BedMetal(Items.Metal m) => ToolMaterials.SurfaceTile(m);

    // ---------------- Schlafsäcke ----------------

    /// <summary>Grundform eines Sacks: Körper, gerundetes Fußende, Kopfkissen und flache Kapuze.</summary>
    private static void Sack(List<ModelBox> l, int body, int pillow, float h, float x0 = 2)
    {
        float x1 = 16 - x0;
        l.Add(new(x0, 0, 5, x1, h, 29.5f, body));
        l.Add(new(x0 + 0.8f, 0, 29.5f, x1 - 0.8f, h - 0.8f, 31.2f, body));
        l.Add(new(x0 + 0.4f, 0, 1.5f, x1 - 0.4f, MathF.Max(1.5f, h - 1), 5, pillow));
        l.Add(new(x0 + 1.5f, h - 1, 1.8f, x1 - 1.5f, h + 0.9f, 6.5f, pillow));
    }

    private static void LinenBag(List<ModelBox> l)
    {
        int cloth = BlockRegistry.TileClothLinen, cord = BlockRegistry.TileRope;
        Sack(l, cloth, cloth, 3.5f, 2.5f);
        foreach (float z in (float[])[10, 19, 26]) l.Add(new(2.3f, 3.5f, z, 13.7f, 3.9f, z + 0.9f, cord)); // Bindeschnüre
        l.Add(new(7.6f, 3.5f, 7, 8.4f, 3.8f, 10, cord));
    }

    private static void HideBag(List<ModelBox> l)
    {
        int hide = BlockRegistry.TileClothLeather, copper = BedMetal(Items.Metal.Copper), linen = BlockRegistry.TileClothLinen;
        Sack(l, hide, linen, 4.5f);
        l.Add(new(2.3f, 4.5f, 8, 13.7f, 5, 9.6f, linen));                      // umgeschlagener Leinenrand
        foreach (float z in (float[])[14, 23])
        {
            l.Add(new(1.7f, 0, z, 14.3f, 4.8f, z + 1.2f, hide));               // Riemen rundum
            l.Add(new(6.6f, 4.8f, z - 0.3f, 9.4f, 5.6f, z + 1.5f, copper));    // Kupferschnalle
        }
    }

    private static void TravelRoll(List<ModelBox> l)
    {
        int hide = BlockRegistry.TileClothLeather, linen = BlockRegistry.TileClothLinen, bronze = BedMetal(Items.Metal.Bronze);
        l.Add(new(1, 0, 1, 15, 1, 29, hide));                                   // Unterlage aus Leder
        l.Add(new(2.5f, 1, 7, 13.5f, 4, 26, linen));                            // Decke
        l.Add(new(3, 1, 1.5f, 13, 4.5f, 6, linen));                             // zur Rolle gedrehtes Kissen
        l.Add(new(2.6f, 1.5f, 2.5f, 13.4f, 4, 5, linen));
        l.Add(new(1.5f, 0.8f, 27, 14.5f, 4.8f, 31, hide));                      // das Bündel am Fußende
        l.Add(new(1.5f, 0, 28, 14.5f, 5.6f, 30, hide));
        foreach (float x in (float[])[4, 10.6f]) l.Add(new(x, -0.0f, 26.8f, x + 1.4f, 6, 31.2f, bronze)); // Bronzeriemen
        l.Add(new(2.4f, 4, 14, 13.6f, 4.4f, 15, hide));
    }

    private static void PeltBag(List<ModelBox> l)
    {
        int fur = BlockRegistry.TileFurPelt, linen = BlockRegistry.TileClothLinen, bronze = BedMetal(Items.Metal.Bronze);
        Sack(l, linen, fur, 5.5f, 1.8f);
        l.Add(new(1.6f, 5.5f, 9, 14.4f, 6.2f, 29, fur));                        // Pelz obenauf
        l.Add(new(1.2f, 2, 4.5f, 2.6f, 6.6f, 9.5f, fur));                       // Pelzkragen
        l.Add(new(13.4f, 2, 4.5f, 14.8f, 6.6f, 9.5f, fur));
        l.Add(new(1.2f, 5.5f, 8, 14.8f, 6.8f, 9.8f, fur));
        foreach (float z in (float[])[13, 18, 23]) l.Add(new(7.1f, 6.2f, z, 8.9f, 6.9f, z + 1, bronze)); // Bronzeknebel
    }

    private static void SoldierBag(List<ModelBox> l)
    {
        int drab = BlockRegistry.TileClothDrab, hide = BlockRegistry.TileClothLeather, iron = BedMetal(Items.Metal.Iron);
        Sack(l, drab, drab, 4.5f);
        l.Add(new(1.8f, 4.5f, 15, 14.2f, 5.2f, 24, hide));                      // Lederklappe
        foreach (float x in (float[])[4, 10.5f])
        {
            l.Add(new(x, 4.5f, 9, x + 1.5f, 5, 29.6f, hide));                   // Riemen längs
            l.Add(new(x - 0.3f, 5, 22.5f, x + 1.8f, 5.8f, 24.5f, iron));        // Eisenschnallen
        }
    }

    private static void BivouacBag(List<ModelBox> l)
    {
        int drab = BlockRegistry.TileClothDrab, hide = BlockRegistry.TileClothLeather, iron = BedMetal(Items.Metal.Iron), fur = BlockRegistry.TileFurPelt;
        Sack(l, drab, fur, 5.5f, 1.8f);
        l.Add(new(1.4f, 0, 8, 14.6f, 1.6f, 31.4f, hide));                       // Lederboden
        // das kleine Zelt über dem Kopf
        l.Add(new(1.2f, 0, 0.6f, 2.2f, 9, 7, drab));
        l.Add(new(13.8f, 0, 0.6f, 14.8f, 9, 7, drab));
        l.Add(new(2.2f, 9, 0.6f, 13.8f, 10, 7, drab));
        l.Add(new(2.2f, 0, 0.6f, 13.8f, 9, 1.4f, drab));
        l.Add(new(1, 9.6f, 6.6f, 15, 10.6f, 7.6f, iron));                       // Bügel
        l.Add(new(7, 5.5f, 9, 9, 6.1f, 30, hide));
    }

    private static void WaxBag(List<ModelBox> l)
    {
        int wax = BlockRegistry.TileClothWax, linen = BlockRegistry.TileClothLinen, steel = BedMetal(Items.Metal.Steel);
        Sack(l, wax, linen, 5, 1.8f);
        l.Add(new(7.5f, 5, 7, 8.5f, 5.5f, 30, steel));                          // Reißverschluss
        l.Add(new(7, 5.5f, 9, 9, 6.2f, 10.6f, steel));
        l.Add(new(1.2f, 1, 5, 2.4f, 6.4f, 10, wax));                            // Kapuzenkragen
        l.Add(new(13.6f, 1, 5, 14.8f, 6.4f, 10, wax));
    }

    private static void PaddedBag(List<ModelBox> l)
    {
        int green = BlockRegistry.TileClothGreen, linen = BlockRegistry.TileClothLinen, steel = BedMetal(Items.Metal.Steel);
        Sack(l, green, linen, 5, 1.6f);
        for (float z = 8; z < 28; z += 5) l.Add(new(1.4f, 5, z, 14.6f, 6.5f, z + 3.8f, green)); // dicke Steppwülste
        l.Add(new(7.6f, 6.5f, 8, 8.4f, 6.9f, 27, steel));
    }

    // ---------------- Hängematten ----------------

    private static void Hammock(List<ModelBox> l, bool net)
    {
        int rope = BlockRegistry.TileRope, cloth = BlockRegistry.TileClothLinen, wood = BlockRegistry.TileTransOak;
        // durchhängend: an den Enden hoch, in der Mitte tief
        (float Z0, float Z1, float Y)[] sag = [(3, 6, 8.2f), (6, 9, 6.8f), (9, 12, 5.8f), (12, 20, 5.2f), (20, 23, 5.8f), (23, 26, 6.8f), (26, 29, 8.2f)];
        foreach (var (z0, z1, y) in sag)
            if (net)
            {
                // so dick wie die Stufe zum Nachbarstück, damit die Seile durchlaufen
                foreach (float x in (float[])[2.5f, 5.2f, 7.6f, 10, 12.7f]) l.Add(new(x, y, z0, x + 0.8f, y + 1.5f, z1, rope)); // Längsseile
                for (float z = z0 + 0.6f; z < z1; z += 2.6f) l.Add(new(2.5f, y + 0.1f, z, 13.5f, y + 0.7f, z + 0.7f, rope));    // Querseile
            }
            else
            {
                l.Add(new(3, y, z0, 13, y + 1.5f, z1, cloth));
                l.Add(new(2.3f, y, z0, 3, y + 2.2f, z1, cloth));                 // hochgeschlagene Ränder
                l.Add(new(13, y, z0, 13.7f, y + 2.2f, z1, cloth));
            }
        if (!net) l.Add(new(4, 6.6f, 6.5f, 12, 7.8f, 10.5f, cloth));             // Kissen
        foreach (bool foot in (bool[])[false, true])
        {
            float Z(float z) => foot ? 32 - z : z;
            void Add(float x0, float y0, float za, float x1, float y1, float zb, int tile) =>
                l.Add(new(x0, y0, MathF.Min(Z(za), Z(zb)), x1, y1, MathF.Max(Z(za), Z(zb)), tile));
            Add(1.5f, 8.6f, 2.4f, 14.5f, 9.8f, 3.4f, wood);                      // Spreizstab
            // zwei Seile laufen vom Stab zum Haken an der Wand zusammen
            for (int i = 0; i <= 6; i++)
            {
                float t = i / 6f, x = 3.4f + 3.9f * t, y = 9.2f + 3.2f * t, z = 2.4f - 2.2f * t;
                Add(x, y, z, x + 1.2f, y + 1.2f, z + 0.8f, rope);
                Add(14.8f - x, y, z, 16 - x, y + 1.2f, z + 0.8f, rope);
            }
            Add(6.8f, 12, 0, 9.2f, 14, 0.6f, rope);                              // Knoten am Haken
        }
    }

    // ---------------- Betten ----------------

    /// <summary>Vier Pfosten: am Kopfende bis <paramref name="head"/>, am Fußende bis <paramref name="foot"/>.</summary>
    private static void Posts(List<ModelBox> l, int tile, float head, float foot, float w = 2, int cap = -1)
    {
        foreach (var (x, z, h) in new[] { (0.3f, 0.3f, head), (15.7f - w, 0.3f, head), (0.3f, 31.7f - w, foot), (15.7f - w, 31.7f - w, foot) })
        {
            l.Add(new(x, 0, z, x + w, h, z + w, tile));
            if (cap >= 0) l.Add(new(x - 0.3f, h, z - 0.3f, x + w + 0.3f, h + 1, z + w + 0.3f, cap));
        }
    }

    /// <summary>Zwei Seitenholme und je ein Querholm am Kopf- und Fußende.</summary>
    private static void Rails(List<ModelBox> l, int tile, float y0, float y1)
    {
        l.Add(new(0.6f, y0, 2, 2, y1, 30, tile));
        l.Add(new(14, y0, 2, 15.4f, y1, 30, tile));
        l.Add(new(2, y0, 0.6f, 14, y1, 2, tile));
        l.Add(new(2, y0, 30, 14, y1, 31.4f, tile));
    }

    private static void StrapBed(List<ModelBox> l)
    {
        int wood = BlockRegistry.TilePlanks, hide = BlockRegistry.TileClothLeather, copper = BedMetal(Items.Metal.Copper), linen = BlockRegistry.TileClothLinen;
        Posts(l, BlockRegistry.TileTransOak, 11, 9, 2, copper);
        Rails(l, wood, 4, 6);
        for (float z = 3; z < 29; z += 3.6f) l.Add(new(1.6f, 6, z, 14.4f, 6.6f, z + 1.8f, hide));   // Flechtgurte quer
        foreach (float x in (float[])[4.4f, 9.8f]) l.Add(new(x, 6.2f, 2, x + 1.8f, 6.8f, 30, hide)); // längs
        l.Add(new(2.4f, 6.8f, 3, 13.6f, 8.5f, 29, linen));                                          // dünne Matte
        l.Add(new(3.5f, 8.5f, 3.5f, 12.5f, 10, 8.5f, linen));
        l.Add(new(2.2f, 8.5f, 16, 13.8f, 9.1f, 29.2f, hide));                                       // Lederdecke
    }

    private static void BoxBed(List<ModelBox> l)
    {
        int wood = BlockRegistry.TilePlanks, straw = BlockRegistry.TileStrawMat, linen = BlockRegistry.TileClothLinen, copper = BedMetal(Items.Metal.Copper);
        l.Add(new(0.4f, 0, 0.4f, 1.8f, 11, 31.6f, wood));                        // Seitenwände bis zum Boden
        l.Add(new(14.2f, 0, 0.4f, 15.6f, 11, 31.6f, wood));
        l.Add(new(1.8f, 0, 0.4f, 14.2f, 14, 1.8f, wood));
        l.Add(new(1.8f, 0, 30.2f, 14.2f, 10.5f, 31.6f, wood));
        l.Add(new(1.8f, 3, 1.8f, 14.2f, 9.4f, 30.2f, straw));
        l.Add(new(1.8f, 9.4f, 9, 14.2f, 10, 30.2f, linen));
        l.Add(new(3, 9.4f, 2.4f, 13, 11.8f, 8, linen));
        foreach (float z in (float[])[0.1f, 30.1f])
            foreach (float x in (float[])[0.1f, 13.9f])
            {
                l.Add(new(x, 8.5f, z, x + 2, 11.4f, z + 1.8f, copper));          // Kupferecken
                l.Add(new(x, 0, z, x + 2, 2.2f, z + 1.8f, copper));
            }
    }

    private static void BronzeCouch(List<ModelBox> l)
    {
        int wood = BlockRegistry.TileTransOak, linen = BlockRegistry.TileClothLinen, bronze = BedMetal(Items.Metal.Bronze), red = BlockRegistry.TileClothRed;
        foreach (float z in (float[])[1, 27.5f])
            foreach (float x in (float[])[0.8f, 11.7f])
            {
                l.Add(new(x, 0, z, x + 3.5f, 1.4f, z + 3.5f, bronze));           // Löwenfuß
                l.Add(new(x + 0.8f, 1.4f, z + 0.8f, x + 2.7f, 5, z + 2.7f, bronze));
            }
        Rails(l, wood, 5, 7);
        l.Add(new(0.4f, 5.4f, 2, 0.6f, 6.6f, 30, bronze));                       // Bronzeband
        l.Add(new(15.4f, 5.4f, 2, 15.6f, 6.6f, 30, bronze));
        l.Add(new(1.6f, 7, 1.6f, 14.4f, 9, 30.4f, linen));                       // Polster
        l.Add(new(1.6f, 9, 1, 14.4f, 11, 4, red));                               // geschwungene Lehne am Kopfende
        l.Add(new(1.6f, 11, 0.4f, 14.4f, 13, 2.2f, red));
        l.Add(new(1, 12.6f, 0, 15, 13.8f, 1.4f, bronze));
        l.Add(new(4, 9, 5, 12, 10.2f, 9, red));                                  // Rollkissen
    }

    private static void AlcoveBed(List<ModelBox> l)
    {
        int wood = BlockRegistry.TilePlanks, dark = BlockRegistry.TileTransOak, linen = BlockRegistry.TileClothLinen, quilt = BlockRegistry.TileQuilt,
            bronze = BedMetal(Items.Metal.Bronze);
        l.Add(new(0, 0, 0, 1.6f, 20, 32, wood));                                 // die Wand entlang der Seite
        l.Add(new(1.6f, 18.4f, 0, 6, 19.6f, 32, dark));                          // Bord darüber
        foreach (float z in (float[])[3, 15, 27]) l.Add(new(1.6f, 15.5f, z, 2.6f, 18.4f, z + 1.6f, bronze)); // Bordwinkel
        l.Add(new(1.6f, 0, 0, 15.6f, 16, 1.6f, wood));                           // Kopfbrett
        l.Add(new(1.6f, 0, 30.4f, 15.6f, 11, 32, wood));
        l.Add(new(14.2f, 0, 1.6f, 15.6f, 6, 30.4f, dark));                       // Bettkante
        l.Add(new(1.6f, 3, 1.6f, 14.2f, 9, 30.4f, quilt));
        l.Add(new(1.6f, 9, 10, 14.4f, 10, 30.4f, linen));                        // Leinenlaken
        l.Add(new(3, 9, 2.4f, 13.4f, 11.6f, 8.6f, linen));
        foreach (float z in (float[])[0.5f, 30.5f]) l.Add(new(14.6f, 6, z, 15.8f, 17, z + 1, bronze));
    }

    private static void ChestBed(List<ModelBox> l)
    {
        int wood = BlockRegistry.TilePlanks, dark = BlockRegistry.TileTransOak, linen = BlockRegistry.TileClothLinen, red = BlockRegistry.TileClothRed,
            iron = BedMetal(Items.Metal.Iron);
        Posts(l, dark, 16, 8);
        Rails(l, wood, 3, 6);
        l.Add(new(2.3f, 6, 0.6f, 13.7f, 14, 1.8f, wood));                        // Kopfbrett
        l.Add(new(2, 6, 2, 14, 11, 22.5f, linen));                               // Matratze
        l.Add(new(1.8f, 10.4f, 10, 14.2f, 11.4f, 22.6f, red));                   // Decke
        l.Add(new(3, 11, 2.6f, 13, 12.8f, 8, linen));
        l.Add(new(0.8f, 0, 23, 15.2f, 9, 31.6f, wood));                          // die Truhe am Fußende
        l.Add(new(0.5f, 9, 22.7f, 15.5f, 11, 31.9f, dark));                      // Deckel
        foreach (float x in (float[])[2.6f, 11.8f])
        {
            l.Add(new(x, 0, 22.8f, x + 1.6f, 11.3f, 32, iron));                  // Eisenbänder
        }
        l.Add(new(6.8f, 6.5f, 31.6f, 9.2f, 9.8f, 32, iron));                     // Schloss
    }

    private static void CanopyBed(List<ModelBox> l)
    {
        int wood = BlockRegistry.TileTransOak, plank = BlockRegistry.TilePlanks, linen = BlockRegistry.TileClothLinen, red = BlockRegistry.TileClothRed,
            quilt = BlockRegistry.TileQuilt, iron = BedMetal(Items.Metal.Iron);
        Posts(l, wood, 28, 28, 1.8f, iron);
        Rails(l, plank, 4, 6.5f);
        l.Add(new(2.1f, 6, 0.6f, 13.9f, 16, 1.8f, plank));
        l.Add(new(2, 6, 2, 14, 10.4f, 30, quilt));
        l.Add(new(1.7f, 9.8f, 12, 14.3f, 11, 30.2f, red));
        l.Add(new(3, 10.4f, 2.6f, 13, 12.6f, 8.6f, linen));
        // Himmel und Blende
        l.Add(new(0, 29, 0, 16, 30.2f, 32, red));
        l.Add(new(0, 26.6f, 0, 0.6f, 29, 32, red));
        l.Add(new(15.4f, 26.6f, 0, 16, 29, 32, red));
        l.Add(new(0.6f, 26.6f, 0, 15.4f, 29, 0.6f, red));
        l.Add(new(0.6f, 26.6f, 31.4f, 15.4f, 29, 32, red));
        // zurückgebundene Vorhänge an den Ecken
        foreach (var (x, z) in new[] { (0.2f, 2.2f), (14.2f, 2.2f), (0.2f, 25.8f), (14.2f, 25.8f) })
        {
            l.Add(new(x, 16, z, x + 1.6f, 26.6f, z + 4, red));
            l.Add(new(x + 0.2f, 14, z + 1, x + 1.4f, 16, z + 3, iron));          // Raffband
            l.Add(new(x, 7, z + 0.6f, x + 1.6f, 14, z + 3.4f, red));
        }
    }

    private static void FoldingBed(List<ModelBox> l)
    {
        int stick = BlockRegistry.TileLogSide, cloth = BlockRegistry.TileClothLinen, wood = BlockRegistry.TileTransOak, gear = BlockRegistry.TilePlanks;
        // gekreuzte Beine in Stufen
        foreach (float x in (float[])[0.8f, 14])
            foreach (float z0 in (float[])[3, 19])
                for (int i = 0; i < 8; i++)
                {
                    float z = z0 + i * 1.05f, back = z0 + (7 - i) * 1.05f, y = i * 0.68f, inner = x == 0.8f ? x + 0.7f : x - 0.7f;
                    l.Add(new(x, y, z, x + 1.2f, y + 1.3f, z + 1.3f, stick));
                    l.Add(new(inner, y, back, inner + 1.2f, y + 1.3f, back + 1.3f, stick));
                }
        foreach (float z0 in (float[])[3, 19])
            foreach (float x in (float[])[0.3f, 14.9f]) l.Add(new(x, 2.4f, z0 + 3.6f, x + 0.8f, 3.9f, z0 + 5.1f, gear)); // Zahnrad als Gelenk
        l.Add(new(0.6f, 6, 1, 2.2f, 7.4f, 31, wood));
        l.Add(new(13.8f, 6, 1, 15.4f, 7.4f, 31, wood));
        l.Add(new(2.2f, 6.8f, 1.5f, 13.8f, 8, 30.5f, cloth));                    // gespanntes Leinen
        l.Add(new(3.5f, 8, 2.5f, 12.5f, 9.8f, 8, cloth));
    }

    private static void BunkBed(List<ModelBox> l, bool iron)
    {
        int frame = iron ? BedMetal(Items.Metal.Iron) : BlockRegistry.TilePlanks, post = iron ? BedMetal(Items.Metal.Iron) : BlockRegistry.TileTransOak;
        int mattress = iron ? BlockRegistry.TileClothTicking : BlockRegistry.TileStrawMat, blanket = iron ? BlockRegistry.TileClothGreen : BlockRegistry.TileClothDrab;
        int linen = BlockRegistry.TileClothLinen;
        float w = iron ? 1.3f : 2;
        Posts(l, post, 29, 29, w, iron ? BedMetal(Items.Metal.Steel) : -1);
        foreach (float y in (float[])[0, 16]) // untere und obere Liege
        {
            Rails(l, frame, y + 4, y + 5.6f);
            l.Add(new(1.6f, y + 5.6f, 1.6f, 14.4f, y + 7.4f, 30.4f, mattress));
            l.Add(new(1.4f, y + 6.6f, 11, 14.6f, y + 8, 30.5f, blanket));
            l.Add(new(3, y + 7.4f, 2.6f, 13, y + 9, 8, linen));
            l.Add(new(2, y + 9, 0.6f, 14, y + 10.4f, 1.6f, frame));              // Kopfleiste
            l.Add(new(2, y + 9, 30.4f, 14, y + 10.4f, 31.4f, frame));
        }
        // Geländer oben an einer Seite
        l.Add(new(0.5f, 27, 2, 1.7f, 28.4f, 30, frame));
        foreach (float z in (float[])[9, 16, 23]) l.Add(new(0.6f, 21.6f, z, 1.6f, 27, z + 1.2f, frame));
        // Leiter an der anderen Seite, nah am Fußende
        foreach (float z in (float[])[22, 28]) l.Add(new(15, 0, z, 16, 24, z + 1, post));
        for (float y = 3; y < 22; y += 4.5f) l.Add(new(15.1f, y, 23, 15.9f, y + 1, 28, frame));
    }

    private static void SpringBed(List<ModelBox> l)
    {
        int steel = BedMetal(Items.Metal.Steel), ticking = BlockRegistry.TileClothTicking, linen = BlockRegistry.TileClothLinen, green = BlockRegistry.TileClothGreen,
            copper = BedMetal(Items.Metal.Copper);
        Posts(l, steel, 17, 13, 1.3f, steel);
        foreach (var (z, top) in new[] { (0.6f, 17f), (30.4f, 13f) })            // Rohrbögen mit Stäben
        {
            l.Add(new(1.6f, top - 1.4f, z, 14.4f, top - 0.2f, z + 1, steel));
            l.Add(new(1.6f, 8, z, 14.4f, 9, z + 1, steel));
            foreach (float x in (float[])[4.4f, 7.6f, 10.8f]) l.Add(new(x, 9, z + 0.1f, x + 0.8f, top - 1.4f, z + 0.9f, steel));
        }
        Rails(l, steel, 3.4f, 4.6f);
        for (float z = 3; z < 29; z += 3.2f) l.Add(new(1.8f, 4, z, 14.2f, 4.5f, z + 0.6f, copper)); // Federrost
        foreach (float x in (float[])[2.2f, 13]) // Federn an den Seiten
            for (float z = 4; z < 29; z += 3.2f) l.Add(new(x, 4.5f, z, x + 0.8f, 6, z + 1.2f, steel));
        l.Add(new(1.6f, 6, 1.8f, 14.4f, 9.4f, 30.2f, ticking));
        l.Add(new(1.4f, 8.8f, 12, 14.6f, 10, 30.3f, green));
        l.Add(new(1.4f, 9.6f, 12, 14.6f, 10.3f, 15, linen));                     // umgeschlagenes Laken
        l.Add(new(2.8f, 9.4f, 2.4f, 13.2f, 11.8f, 8.6f, linen));
    }
}
