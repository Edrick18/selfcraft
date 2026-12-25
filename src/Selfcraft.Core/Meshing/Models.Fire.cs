using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Vintage-Treue 6, „Feuer sichtbar“: Schichten der Brenngrube (Gras, Stöcke, Feuerholz, brennend), Feuerholzstapel in Lagen und
/// die Stücke, die auf dem Boden, in der Grube oder auf der Feuerstelle stehen (<see cref="Shown"/>). Die Stücke hängen am Inhalt des
/// Behälters, nicht am Block; der Server meldet sie dem Spiel (DisplayMsg), das Spiel zeichnet sie mit diesen Quadern.
/// </summary>
public static partial class Models
{
    private static IReadOnlyList<ModelBox>? FireBlock(ushort id)
    {
        int stage = Piles.Stage(id);
        if (stage > 0) return PileLayers(stage);
        return id switch
        {
            _ when GroundPiles.IsPlace(id) => [], // was darin liegt, zeichnet das Spiel
            BlockIds.KilnGrass => KilnGrass,
            BlockIds.KilnSticks => [.. KilnGrass, .. KilnSticks],
            BlockIds.PitKiln => [.. KilnGrass, .. KilnSticks, .. KilnWood(lit: false)],
            BlockIds.PitKilnLit => [.. KilnGrass, .. KilnSticks, .. KilnWood(lit: true)], // Flammen: Flames
            _ => null,
        };
    }

    // ---------------- Brenngrube ----------------

    /// <summary>Trockengras als Wall um die Ware und dünn darunter (Vintage Story: Gras zuerst).</summary>
    private static readonly ModelBox[] KilnGrass =
    [
        new(0, 0, 0, 16, 0.5f, 16, BlockRegistry.TileKilnGrass),
        new(0, 0, 0, 16, 3.5f, 2, BlockRegistry.TileKilnGrass),
        new(0, 0, 14, 16, 3.5f, 16, BlockRegistry.TileKilnGrass),
        new(0, 0, 2, 2, 3.5f, 14, BlockRegistry.TileKilnGrass),
        new(14, 0, 2, 16, 3.5f, 14, BlockRegistry.TileKilnGrass),
        // Büschel an den Ecken und in der Mitte der Wälle, damit der Rand struppig wirkt
        new(0.3f, 3.5f, 0.3f, 2.8f, 5, 2.4f, BlockRegistry.TileKilnGrass),
        new(13.4f, 3.5f, 0.4f, 15.7f, 4.6f, 3, BlockRegistry.TileKilnGrass),
        new(0.4f, 3.5f, 13.2f, 3.2f, 4.4f, 15.6f, BlockRegistry.TileKilnGrass),
        new(13, 3.5f, 13.6f, 15.6f, 5.2f, 15.8f, BlockRegistry.TileKilnGrass),
        new(6.4f, 3.5f, 0.2f, 9, 4.4f, 1.8f, BlockRegistry.TileKilnGrass),
        new(0.2f, 3.5f, 7, 1.8f, 4.8f, 9.4f, BlockRegistry.TileKilnGrass),
        new(14.2f, 3.5f, 6.2f, 15.8f, 4.3f, 8.8f, BlockRegistry.TileKilnGrass),
    ];

    /// <summary>Stöcke kreuz und quer über der Ware: sechs längs, zwei quer darüber.</summary>
    private static readonly ModelBox[] KilnSticks = BuildSticks();

    private static ModelBox[] BuildSticks()
    {
        var list = new List<ModelBox>();
        float[] rows = [1.2f, 3.8f, 6.4f, 9.0f, 11.6f, 14.2f];
        for (int i = 0; i < rows.Length; i++)
        {
            float z = rows[i], lift = i % 2 * 0.4f;
            list.Add(new ModelBox(0.3f, 3.5f + lift, z - 0.6f, 15.7f, 4.7f + lift, z + 0.6f, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop,
                RotY: (i % 3 - 1) * 4, Ox: 8, Oz: z));
        }
        list.Add(new ModelBox(4.4f, 5.1f, 0.3f, 5.6f, 6.3f, 15.7f, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop));
        list.Add(new ModelBox(10.4f, 5.1f, 0.3f, 11.6f, 6.3f, 15.7f, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop));
        return [.. list];
    }

    /// <summary>Vier runde Scheite Feuerholz obenauf; brennend verkohlt, mit Glut an den Enden und in den Fugen darunter.</summary>
    private static ModelBox[] KilnWood(bool lit)
    {
        int bark = lit ? BlockRegistry.TileCharred : BlockRegistry.TileLogSide, end = lit ? OvGlow : BlockRegistry.TileFirewoodTop;
        float[] z = [0.6f, 4.4f, 8.2f, 12.0f];
        var list = new List<ModelBox>();
        for (int i = 0; i < z.Length; i++)
        {
            float x0 = 0.4f + i % 2 * 0.6f, x1 = 15.4f + i % 2 * 0.2f;
            list.Add(new(x0, 6.3f, z[i] + 0.6f, x1, 9.6f, z[i] + 2.8f, bark, end));
            list.Add(new(x0 + 0.1f, 6.9f, z[i], x1 - 0.1f, 9, z[i] + 3.4f, bark, end));
        }
        // Zunder in den Fugen zwischen den Scheiten
        foreach (float gap in (float[])[3.4f, 7.2f, 11]) list.Add(new(2.5f, 6.3f, gap, 13.5f, 7, gap + 1.8f, lit ? OvGlow : BlockRegistry.TileKilnGrass));
        return [.. list];
    }

    // ---------------- Feuerholzstapel ----------------

    /// <summary>Lagen zu je vier Scheiten (2 Pixel hoch) längs X, das Stirnholz zeigt nach Osten und Westen.</summary>
    private static ModelBox[] PileLayers(int stages)
    {
        var list = new List<ModelBox>();
        for (int l = 0; l < stages; l++)
        for (int i = 0; i < 4; i++)
        {
            float z0 = i * 4 + 0.15f, y0 = l * 2;
            float shift = (l * 3 + i) % 3 * 0.25f;
            list.Add(new ModelBox(0.1f + shift, y0, z0, 15.6f + shift * 0.5f, y0 + 2, z0 + 3.7f, BlockRegistry.TileLogSide, BlockRegistry.TileFirewoodTop));
        }
        return [.. list];
    }

    // ---------------- Gezeigte Stücke ----------------

    /// <summary>
    /// Was auf dem Block <paramref name="block"/> zu sehen ist, wenn der Behälter <paramref name="items"/> zeigt: am Boden und in der
    /// Brenngrube die vier Plätze (Viertel; große Stücke allein in der Mitte), auf der Feuerstelle der Topf oder Tiegel über dem Holz
    /// oder etwas am Spieß. Quader in Pixeln von der Blockecke.
    /// </summary>
    public static IReadOnlyList<ModelBox> Shown(ushort block, IReadOnlyList<ItemStack> items) =>
        // gegen Flimmern auch gegen das Modell des Blocks darunter (beide in Pixeln von der Blockecke)
        Separate(ShownRaw(block, items), 4, 0, FacesIn(FixedPart(block), 4, 0));

    private static IReadOnlyList<ModelBox> ShownRaw(ushort block, IReadOnlyList<ItemStack> items)
    {
        var list = new List<ModelBox>();
        if (ContainerRules.KindOf(block) == ContainerKind.ArmorStand) return list; // die Teile zeichnet das Spiel in den Formen der Figur
        if (Cells.IsDrive(block))
        {
            DriveContents(list, block, items); // Models.Cells.cs
            return list;
        }
        if (Decor.IsPot(block))
        {
            PotContents(list, block, items); // Models.Decor.cs
            return list;
        }
        if (Cells.IsCrafter(block)) return list; // Portal und Werkstücke zeichnet das Spiel (CrafterRenderer)
        if (Rolling.IsMill(block)) return list; // das glühende Stück ebenso (RollingRenderer)
        if (MachineTools.Is(block)) return list; // Werkstück und Ablage ebenso (MachineToolRenderer)
        if (Stainless.IsFreezer(block)) return list; // die Ware sieht man nur bei offenem Deckel (StainlessRenderer)
        if (Stainless.IsTank(block))
        {
            TankContents(list, block, items); // Models.Stainless.cs
            return list;
        }
        if (Hives.Is(block) || Hives.IsExtractor(block))
        {
            HiveContents(list, block, items); // Models.Hives.cs
            return list;
        }
        if (AutoHives.Is(block))
        {
            AutoHiveContents(list, block, items); // Models.AutoHive.cs
            return list;
        }
        if (Icebox.Is(block)) return list; // Eis und Vorräte sieht man nur, wenn sie offen stehen (IceboxRenderer)
        if (block == BlockIds.StandingBucket)
        {
            PailContents(list, items); // Models.Icebox.cs
            return list;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.Stove)
        {
            StoveContents(list, block, items); // Models.Stoves.cs
            return list;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.StampMill)
        {
            StampContents(list, block, items); // Models.Draft.Works.cs
            return list;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.Mill)
        {
            QuernContents(list, items);
            return list;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.Oven)
        {
            OvenContents(list, block, items);
            return list;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.FruitPress)
        {
            PressContents(list, block, items);
            return list;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.Still)
        {
            StillContents(list, block, items);
            return list;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.SaltPan)
        {
            PanContents(list, block, items); // Models.Larder.Salt.cs
            return list;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.Barrel)
        {
            BarrelContents(list, items);
            return list;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.BreadBoard)
        {
            BoardContents(list, block, items);
            return list;
        }
        if (Larder.IsRack(block) || Larder.IsPan(block)) // Models.Larder.Smoke.cs
        {
            if (Larder.IsPan(block)) SmokePanContents(list, items);
            else SmokeRackContents(list, block, items);
            return list;
        }
        if (Larder.IsDryRack(block))
        {
            DryRackContents(list, block, items); // Models.Larder.Drying.cs
            return list;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.Forge)
        {
            if (items.Count > 0) ForgeContents(list, items[0]); // Models.Quench.cs
            return list;
        }
        if (ContainerRules.KindOf(block) == ContainerKind.Campfire)
        {
            if (items.Count == 0 || items[0].IsEmpty) return list;
            var it = items[0];
            if (Cooking.IsFireVessel(it.Id)) Place(list, Piece(it.Id), 8, 8, 8, 1.15f);
            else if (Hardening.HoldsHeat(it.Id)) Place(list, LyingTool(it.Id, Hardening.Look(it)), 8, 8.6f, 8, 0.64f); // zum Anlassen quer über dem Feuer
            else Place(list, [Sprite(it.Id, 8)], 8, 5, 8, 1); // am Spieß über dem Feuer
            return list;
        }
        float floor = ContainerRules.KindOf(block) == ContainerKind.PitKiln ? 0.5f : 0;
        for (int i = 0; i < items.Count && i < ContainerRules.GroundSlots; i++)
        {
            var it = items[i];
            if (it.IsEmpty || GroundPiles.LiesDown(it.Id) && (floor == 0 || FireRules.KilnBatch(it.Id) == 0 && FireRules.GroundLayout(it.Id).Spots == 0)) continue;
            if (FireRules.GroundLayout(it.Id).Spots == 1 || FireRules.KilnBatch(it.Id) > 0)
            {
                Place(list, Large(it), 8, floor, 8, 1);
                continue;
            }
            float cx = i % 2 == 0 ? 4 : 12, cz = i < 2 ? 4 : 12;
            Place(list, Piece(it.Id), cx, floor, cz, 1);
        }
        return list;
    }

    /// <summary>Quader eines Stücks (um die Mitte, Boden y = 0) verschieben und vergrößern.</summary>
    private static void Place(List<ModelBox> into, IEnumerable<ModelBox> parts, float x, float y, float z, float scale)
    {
        foreach (var p in parts)
            into.Add(p with
            {
                X0 = x + p.X0 * scale, Y0 = y + p.Y0 * scale, Z0 = z + p.Z0 * scale,
                X1 = x + p.X1 * scale, Y1 = y + p.Y1 * scale, Z1 = z + p.Z1 * scale,
                Ox = x + p.Ox * scale, Oy = y + p.Oy * scale, Oz = z + p.Oz * scale,
            });
    }

    /// <summary>Ein Stück für ein Viertel (höchstens 7 Pixel breit).</summary>
    private static IEnumerable<ModelBox> Piece(ushort id)
    {
        if (PotPiece(id) is { } pot) return pot; // Models.Decor.cs
        bool raw = id is ItemIds.RawCup or ItemIds.RawCookingPot or ItemIds.RawCrucible or ItemIds.RawBowl or ItemIds.RawWashPan or ItemIds.RawOilLamp || Metals.IsRawMold(id);
        int clay = raw ? BlockRegistry.TileClay : BlockRegistry.TileFiredClay;
        if (id is ItemIds.CookingPot or ItemIds.RawCookingPot || Cooking.IsPotMeal(id))
            return Vessel(3.2f, 5, 6.3f, clay, Cooking.IsPotMeal(id) ? id == ItemIds.HerbTeaPot ? HealingHerbs.TeaTopTile : MealTop(id) : -1);
        if (id is ItemIds.Crucible or ItemIds.RawCrucible or ItemIds.CrucibleMolten)
            return Vessel(2.4f, 4, 5, clay, id == ItemIds.CrucibleMolten ? BlockRegistry.TileMoltenTop : -1);
        if (id is ItemIds.Bowl or ItemIds.RawBowl || Cooking.IsBowlMeal(id))
            return Dish(3.4f, 2.6f, clay, Cooking.IsBowlMeal(id) ? MealTop(id) : -1);
        if (id is ItemIds.Crock or ItemIds.RawCrock || Cooking.IsCrockMeal(id)) return CrockPiece(id); // Models.Meals.cs
        if (id is ItemIds.Cup or ItemIds.RawCup) return Vessel(1.8f, 3.2f, 4, clay, -1);
        if (Drinks.ByCup(id) is { } drink) return Vessel(1.8f, 3.2f, 4, BlockRegistry.TileFiredClay, JuiceTop(drink));
        if (HealingTinctures.TopTileOfCup(id) is var tincture and >= 0) return Vessel(1.8f, 3.2f, 4, BlockRegistry.TileFiredClay, tincture); // Heilmittel: Kräutertinktur, Heiltrank
        if (id == ItemIds.HerbTea) return Vessel(1.8f, 3.2f, 4, BlockRegistry.TileFiredClay, HealingHerbs.TeaTopTile); // ein Becher Heilkräutertee wie jeder Becher: Ton mit Teespiegel (kein Papier-Bild)
        if (id == ItemIds.RawWashPan) return Dish(3.5f, 1.6f, clay, -1);
        if (id is ItemIds.RawOilLamp or ItemIds.OilLampEmpty) return Dish(2.4f, 1.8f, clay, -1); // Vintage-Treue 7, Teil 4
        if (Panning.IsPan(id)) return Dish(3.5f, 1.6f, BlockRegistry.TilePlanks, -1); // Vintage-Treue 7, Teil 2: Holzpfanne
        if (Metals.IsRawMold(id) || Metals.MoldOf(id) is not null) return Tray(2.6f, 3.4f, 2.2f, clay);
        return [Sprite(id, 6)];
    }

    /// <summary>Ein großes Stück allein auf dem Platz: Vorratsgefäß, Ziegelstapel, Gussform.</summary>
    private static IEnumerable<ModelBox> Large(ItemStack it)
    {
        if (it.Id == ItemIds.RawVessel)
            return
            [
                new(-4, 0, -4, 4, 10, 4, BlockRegistry.TileClay),
                new(-2.5f, 10, -2.5f, 2.5f, 12, 2.5f, BlockRegistry.TileClay),
                new(-3.2f, 12, -3.2f, 3.2f, 13, 3.2f, BlockRegistry.TileClay),
            ];
        if (it.Id is ItemIds.RawBrick or ItemIds.Brick) return Bricks(it.Count, it.Id == ItemIds.RawBrick ? BlockRegistry.TileClay : BlockRegistry.TileFiredClay);
        if (it.Id is ItemIds.RawFireBrick or ItemIds.FireBrick) return Bricks(it.Count, it.Id == ItemIds.RawFireBrick ? BlockRegistry.TileFireClayFace : BlockRegistry.TileFireBrickFace);
        if (it.Id is ItemIds.RawRoofTile or ItemIds.RoofTile) return RoofTileStack(it.Count, it.Id == ItemIds.RawRoofTile ? BlockRegistry.TileClay : Modern.Tile(ModernGroup.Roofing, 27));
        bool raw = Metals.IsRawMold(it.Id);
        return Tray(6, 6, 2.6f, raw ? BlockRegistry.TileClay : BlockRegistry.TileFiredClay);
    }

    /// <summary>Gefäß mit Bauch und Rand: halbe Breite <paramref name="r"/>, Bauch bis <paramref name="body"/>, Rand bis <paramref name="rim"/>.</summary>
    private static IEnumerable<ModelBox> Vessel(float r, float body, float rim, int tile, int fill)
    {
        float w = 0.7f, rr = r - 0.4f;
        yield return new ModelBox(-r, 0, -r, r, body, r, tile);
        yield return new ModelBox(-rr, body, -rr, rr, rim, -rr + w, tile);
        yield return new ModelBox(-rr, body, rr - w, rr, rim, rr, tile);
        yield return new ModelBox(-rr, body, -rr + w, -rr + w, rim, rr - w, tile);
        yield return new ModelBox(rr - w, body, -rr + w, rr, rim, rr - w, tile);
        if (fill >= 0) yield return new ModelBox(-rr + w, body, -rr + w, rr - w, rim - 0.8f, rr - w, fill);
    }

    /// <summary>Flache Schale: schmaler Fuß, Boden, niedrige Wand.</summary>
    private static IEnumerable<ModelBox> Dish(float r, float h, int tile, int fill)
    {
        float w = 0.6f;
        yield return new ModelBox(-r * 0.6f, 0, -r * 0.6f, r * 0.6f, 0.8f, r * 0.6f, tile);
        yield return new ModelBox(-r + w, 0.8f, -r + w, r - w, 1.2f, r - w, tile);
        yield return new ModelBox(-r, 0.8f, -r, r, h, -r + w, tile);
        yield return new ModelBox(-r, 0.8f, r - w, r, h, r, tile);
        yield return new ModelBox(-r, 0.8f, -r + w, -r + w, h, r - w, tile);
        yield return new ModelBox(r - w, 0.8f, -r + w, r, h, r - w, tile);
        if (fill >= 0) yield return new ModelBox(-r + w, 1.2f, -r + w, r - w, h - 0.4f, r - w, fill);
    }

    /// <summary>Gussform: flache Platte mit erhöhtem Rand um die Form.</summary>
    private static IEnumerable<ModelBox> Tray(float rx, float rz, float h, int tile)
    {
        float w = 1, b = h * 0.55f;
        yield return new ModelBox(-rx, 0, -rz, rx, b, rz, tile);
        yield return new ModelBox(-rx, b, -rz, rx, h, -rz + w, tile);
        yield return new ModelBox(-rx, b, rz - w, rx, h, rz, tile);
        yield return new ModelBox(-rx, b, -rz + w, -rx + w, h, rz - w, tile);
        yield return new ModelBox(rx - w, b, -rz + w, rx, h, rz - w, tile);
    }

    /// <summary>Ziegel in Lagen zu vier, jede Lage quer zur vorigen (wie Ziegel zum Trocknen gestapelt).</summary>
    private static IEnumerable<ModelBox> Bricks(int count, int tile)
    {
        for (int i = 0; i < count; i++)
        {
            int layer = i / 4, k = i % 4;
            float a = -6 + k * 3 + 0.15f, b = a + 2.7f, y0 = layer * 2.2f;
            yield return layer % 2 == 0
                ? new ModelBox(-3.5f, y0, a, 3.5f, y0 + 2.2f, b, tile)
                : new ModelBox(a, y0, -3.5f, b, y0 + 2.2f, 3.5f, tile);
        }
    }

    /// <summary>Alles andere als gekreuztes Bild des Gegenstands (wie eine Pflanze), <paramref name="size"/> Pixel breit.</summary>
    private static ModelBox Sprite(ushort id, float size)
    {
        float h = size / 2;
        return new ModelBox(-h * 0.7f, 0, -h * 0.7f, h * 0.7f, size, h * 0.7f, ItemRegistry.Get(id).Tile, Cross: true);
    }
}
