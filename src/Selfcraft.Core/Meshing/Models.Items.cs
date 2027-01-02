using Selfcraft.Core.Items;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Wie ein Gegenstand in 3D aussieht (Alles bewegt sich, Teil 7).</summary>
public enum ItemLook : byte
{
    /// <summary>flaches Ding: Werkzeuge mit eigener Form (<see cref="Models.Tool"/>), alles andere aus den Pixeln seines Bildes ausgestanzt</summary>
    Flat,
    /// <summary>kleiner Würfel oder Quader mit den Kacheln des Blocks</summary>
    Cube,
    /// <summary>das Modell des Blocks</summary>
    Model,
}

/// <summary>
/// Alles bewegt sich, Teil 7: Gegenstände in 3D, wie in Vintage Story. Am Boden und in der Hand zeigt das Spiel diese Form statt eines
/// flachen Bildes: Blöcke als ihr Modell oder als Würfel, alles andere aus den deckenden Pixeln seines Bildes ausgestanzt
/// (<see cref="ItemThickness"/> dick, die Ränder in der Farbe des Randpixels). Gebaut wird um den Mittelpunkt, ein Block breit, mit
/// vollem Himmelslicht; das Licht an der Stelle setzt das Spiel je Stück.
/// </summary>
public static partial class Models
{
    /// <summary>Dicke eines ausgestanzten Gegenstands in Pixeln.</summary>
    public const float ItemThickness = 1;

    /// <summary>Nur die letzten: Alle zusammen wären über 230 MB, und ein Netz ist im Mittel in einer Zehntelmillisekunde gebaut. Was das Spiel zeigt, liegt ohnehin in der Grafikkarte.</summary>
    private static readonly MeshShelf<ushort> ItemCache = new(150_000);

    public static ItemLook LookOf(ushort itemId)
    {
        itemId = Clays.Base(WoodVariants.Oak(itemId));
        if (!BlockRegistry.Exists(itemId)) return ItemLook.Flat;
        if (itemId is BlockIds.Torch or BlockIds.TorchUnlit or BlockIds.Construct || GroundPiles.Is(itemId)) return ItemLook.Model;
        var def = BlockRegistry.Get(itemId);
        return def.Render switch
        {
            RenderKind.Model when Block(itemId) is { Count: > 0 } => ItemLook.Model,
            RenderKind.Model when VariantMoving(itemId).Count > 0 => ItemLook.Model, // Schaukelstuhl: besteht nur aus Bewegtem
            RenderKind.Rotor when Content.LeisureIds.IsBall(itemId) => ItemLook.Model, // Paket Leisure: Schneekugeln
            RenderKind.Pipe => ItemLook.Model, // Teil 8: Rohr oder Zaun gerade durch (Ost–West)
            RenderKind.Opaque when IsOvenFront(itemId) => ItemLook.Model, // Öfen: Tür, Abstich, Herde mit Vertiefungen
            RenderKind.Opaque when Electrics.PartOf(itemId) == ElectricPart.Duct => ItemLook.Model, // Mauer mit dem Kabel darin
            RenderKind.Opaque when Masonry.IsTimber(itemId) => ItemLook.Model, // Fachwerk: Balken und Gefach
            RenderKind.Opaque when Content.TimberworkPack.IsCorner(itemId) => ItemLook.Model, // Eckstämme mit überstehenden Enden
            RenderKind.Opaque or RenderKind.Box => ItemLook.Cube,
            _ => ItemLook.Flat,
        };
    }

    /// <summary>Form des Gegenstands, um den Mittelpunkt, ein Block breit (−0,5 bis 0,5).</summary>
    public static MeshData Item(ushort itemId)
    {
        // offene Ofenklappen sind nur ein Zustand in der Welt (sie geben die Ofentür zurück): als Gegenstand sehen sie aus wie die geschlossene Klappe
        itemId = itemId == Content.OreIds.OpenHatch ? BlockIds.CokeOvenDoor : itemId == Content.OreIds.OpenHatchLit ? BlockIds.CokeOvenDoorLit : itemId;
        lock (Lock)
        {
            if (ItemCache.TryGetValue(itemId, out var cached)) return cached;
        }
        var m = new MeshData();
        if (WoodVariants.Of(itemId) is var wood and > 0) // dieselbe Form wie in Eiche, mit den Kacheln des Holzes
        {
            m = Relayered(Item(WoodVariants.Oak(itemId)), l => WoodVariants.Tile(l, wood));
            m.Trim();
            lock (Lock) ItemCache.Put(itemId, m);
            return m;
        }
        if (Clays.Of(itemId) is var style and > 0) // farbige Keramik ebenso
        {
            m = Relayered(Item(Clays.Base(itemId)), l => WareTiles.Clay(l, style));
            m.Trim();
            lock (Lock) ItemCache.Put(itemId, m);
            return m;
        }
        if (HiveLooks.Form(itemId) is { } hive) // Rähmchen und Beuten nach ihrem Zustand
        {
            Emit(m, Separate(hive), -0.5f, -0.5f, -0.5f, 1, 0);
            m.Trim();
            lock (Lock) ItemCache.Put(itemId, m);
            return m;
        }
        switch (LookOf(itemId))
        {
            case ItemLook.Model when World.Roofs.Is(itemId):
                EmitRoof(m, itemId, World.Roofs.Mask(itemId, (_, _, _) => 0), -0.5f, -0.5f, -0.5f, (_, _, _, _, _, _) => (1, 0));
                FitInBlock(m); // ein einzelnes Stück steht an Traufe und Giebel über
                break;
            case ItemLook.Model:
                // Lagerbrett, Lagerzugang, Lagermelder: so, wie sie an die Leitung kommen (in die Mitte geschoben)
                Emit(m, StorageParts.Attachable(itemId) ? PartModel(itemId, 4, -6)
                    : ContainerRules.KindOf(itemId) == ContainerKind.Still ? StillItem()
                    : Ladders.Is(itemId) ? LadderItem(itemId)
                    : ArmorStands.Is(itemId) ? ArmorStandItem()
                    : itemId == BlockIds.Construct ? ConstructFrame()
                    : Content.SkyIds.IsTelescope(itemId) && SkyItem(Content.SkyIds.Telescope) is { } scope ? scope // Paket Weather: ganz in der Hand, es ragt sonst aus dem Block
                    : Content.FurnishIds.Is(itemId) && FurnishItem(itemId) is { } furnish ? furnish // Paket Furnish
                    : Content.HomeIds.Is(itemId) && HomeItem(itemId) is { } home ? home // Paket Homeware
                    : Content.HandIds.Is(itemId) && HandItem(itemId) is { } handcraft ? handcraft // Paket Handcraft
                    : Content.HouseIds.Is(itemId) && HouseItem(itemId) is { } house ? house // Paket House
                    : Content.GardenIds.Is(itemId) && GardenItem(itemId) is { } garden ? garden // Paket Garden
                    : Content.Wool.WoolIds.Is(itemId) && WoolItem(itemId) is { } spun ? spun // Paket Wool
                    : Content.SteelIds.Is(itemId) && SteelItem(itemId) is { } works ? works // Paket Steel
                    : Content.SpanIds.Is(itemId) && SpanBlockItem(itemId) is { } spans ? spans // Paket Spans
                    : Content.LeisureIds.Is(itemId) && LeisureItem(itemId) is { } fun ? fun // Paket Leisure
                    : Content.KilnIds.Is(itemId) && KilnBlockItem(itemId) is { } kiln ? kiln // Paket Kiln
                    : Content.HearthIds.Is(itemId) && HearthForm(itemId) is { } hearth ? hearth // Paket Hearth
                    : Content.MusicIds.Is(itemId) && MusicItem(itemId) is { } music ? music // Paket Music
                    : Content.PantryIds.Is(itemId) && PantryItem(itemId) is { } pantry ? pantry // Paket Pantry
                    : Content.DyeingIds.IsWork(itemId) && DyeingItem(itemId) is { } dyer ? dyer // Paket Dyeing
                    : Content.PreserveIds.Is(itemId) && PreserveItem(itemId) is { } kept ? kept // Paket Preserves
                    : Content.PipeIds.IsPost(itemId) && PipelineBlockItem(itemId) is { } post ? post // Paket Pipeline
                    : Content.GameIds.Is(itemId) && GameItem(itemId) is { } game ? game // Paket Games
                    : StudioBlockItem(itemId) is { } studio ? studio // Paket Writing: Kamera, Presse, Rahmen
                    : LootBlockItem(itemId) is { } loot ? loot // Paket Wildlife: Dornenstreu
                    : Gates.Is(itemId) ? GateItem(itemId)
                    : World.BigGates.Is(itemId) && World.BigGates.IsHinge(itemId) ? BigGateItem(itemId)
                    : Content.TrophyIds.IsFigurehead(itemId) ? FigureheadItem(itemId) // Paket Deko: Figur samt Sockel
                    : Meadow.Is(itemId) && ItemForm(itemId) is { } meadow ? meadow // Gruppe Wiese: Bündel wie ein Strauß, Butterfass samt Stößel
                    : Modern.Is(itemId) ? ModernItem(itemId)
                    : Lamps.Is(itemId) ? LampItem(itemId)
                    : itemId == BlockIds.OilLamp ? OilLampItem
                    : TorchHolders.Is(itemId) || BlockIds.IsWildOnly(itemId) || WildStuffs.IsCutCattail(itemId) ? HolderItem(itemId) // Wildnis: hohes Gras und Kakteen ragen über den Block, hier verkleinert
                    : itemId is BlockIds.Torch or BlockIds.TorchUnlit ? TorchItem(itemId)
                    : Sleeping.Of(itemId) is { Epoch: > 0 } ? SleepItem(itemId)
                    : Stowage.IsLargeChest(itemId) ? LargeChestItem // Paket Chests: die ganze Truhe, nicht nur eine Hälfte
                    : WritingIds.IsSignpost(itemId) ? Block(WritingIds.Signpost)! // Paket Writing: die Blöcke mit Brettern ragen weit hinaus
                    : ElectricLineItem(itemId) ?? DetailItem(itemId) ?? NatureItem(itemId) ?? TimberworkItem(itemId) ?? OvenFacade(itemId, null) ?? Block(BandItem(itemId)) ?? Connected(itemId, Graves.IsPillar(itemId) ? 0 : 0b11), -0.5f, -0.5f, -0.5f, 1, 0);
                if (Content.TrophyIds.IsFigurehead(itemId) || World.BigGates.Is(itemId)) FitInBlock(m); // die Figuren sind größer als ein Block, die Tore auch
                // Paket Flora: Pflanzen und Funde unter 0,8 Block, so stehen sie in der Hand ganz auf der Faust
                if (Content.FloraIds.Is(itemId) || Nature.Is(itemId) || itemId == Content.MonsterLoot.LureUrn || itemId == Content.Animals.PetIds.Basket) FitInBlock(m, 0.78f);
                if (Content.FurnishIds.Is(itemId) || Content.HomeIds.Is(itemId) || Content.HouseIds.Is(itemId) || Content.GardenIds.Is(itemId) || Content.Wool.WoolIds.Is(itemId) || Content.StudioIds.Is(itemId) || Content.LeisureIds.Is(itemId) || Content.PreserveIds.Is(itemId) || Content.RelicIds.Is(itemId) || Content.KilnIds.Is(itemId) || Content.GameIds.Is(itemId) || Content.MusicIds.Is(itemId) || Content.PantryIds.Is(itemId) || Content.DyeingIds.IsWork(itemId) || Content.HearthIds.IsStove(itemId) || Content.PipeIds.IsPost(itemId) || Content.SteelIds.Is(itemId) && !Content.SteelIds.IsCable(itemId) || Content.SpanIds.Is(itemId) || Content.Animals.PetIds.IsKennel(itemId)) FitInBlock(m, 0.9f); // der Trog und die ganze Puppe sind zwei Blöcke groß, die Bilder bis vier
                if (Content.Querns.Is(itemId)) Emit(m, QuernTiles(ProcMillRunner, itemId), 0, 0, 0, 1, 0, 2); // sonst läge nur der Bodenstein da
                if (itemId is BlockIds.Sawmill or BlockIds.WireDrawer or BlockIds.TripHammer) // sonst fehlten Sägeblatt, Trommel und Hammer
                    foreach (var part in Driven(itemId)) Emit(m, part.Boxes, 0, 0, 0, 1, 0, part.Dir);
                if (World.Metalwork.IsBellows(itemId)) // Blasebälge mit Deckel und Welle, klein genug für die Faust
                {
                    foreach (var part in Driven(itemId)) Emit(m, part.Boxes, 0, 0, 0, 1, 0, part.Dir);
                    foreach (var part in Spinning(itemId)) Emit(m, part.Boxes, 0, 0, 0, 1, 0, part.Dir);
                    FitInBlock(m, 0.78f);
                }
                if (World.FieldMachines.Is(itemId)) FieldItemParts(m, itemId); // Models.Fields.Works.cs
                // Bremse, Übertragung, Verteiler: mit Welle und Zahnrädern; Dynamo, Dampfgenerator und Motor: mit Läufer
                if (PowerSpin(itemId) is not null || World.Electrics.HasShaft(itemId))
                    foreach (var part in Spinning(itemId)) Emit(m, part.Boxes, 0, 0, 0, 1, 0, part.Dir);
                if (itemId == BlockIds.TripHammer || Shelves.Is(itemId) || World.Rails.IsSlope(itemId) || World.Shapes.IsChimney(itemId) || Waterlife.Is(itemId) || Waterlife.IsAfloat(itemId) || Wrecks.Is(itemId) || Content.Orchard.FruitTrees.IsWood(itemId) || Content.TimberworkPack.IsCorner(itemId)) FitInBlock(m); // Wasserpflanzen neigen sich weit hinaus, der Hammer schlägt vor dem Block auf den Amboss, Ablagen hängen an der Wand statt in der Mitte, eine Steigung führt über den Block hinaus, ein Kranz steht vor
                if (itemId is BlockIds.SkepBees or BlockIds.SkepFull) Emit(m, SkepBeesItem, -0.5f, -0.5f, -0.5f, 1, 0);
                if (World.Clutter.PieceOf(itemId) is { Over.Any: true }) FitInBlock(m); // große Funde ragen weit über ihren Block
                if (World.Clutter.Is(itemId) && Flames.Of(itemId).Count > 0) // Zierat-Lampen: Flamme wie an der Öllampe, in Hand und Fach
                {
                    Emit(m, [.. IconFlames(itemId)], -0.5f, -0.5f, -0.5f, 1, 0);
                    FitInBlock(m); // sonst ragte der hohe Standleuchter mit seiner Flamme aus der Hand
                }
                break;
            case ItemLook.Cube when Nature.IsHay(itemId): // altes Heu, mit Halmen
                Emit(m, OldHayForm(), -0.5f, -0.5f, -0.5f, 1, 0);
                FitInBlock(m);
                break;
            case ItemLook.Cube when Content.TrophyIds.IsHay(itemId): // Paket Deko: Heuballen mit Halmen und Schnur
                Emit(m, HayForm(), -0.5f, -0.5f, -0.5f, 1, 0);
                FitInBlock(m); // die Halme stehen über den Ballen hinaus
                break;
            case ItemLook.Cube:
            {
                var def = BlockRegistry.Get(itemId);
                var (x0, y0, z0, x1, y1, z1) = def.Render == RenderKind.Box ? def.Box : (0, 0, 0, 16, 16, 16);
                Emit(m, [new ModelBox(x0, y0, z0, x1, y1, z1, def.TileSide, TopTile: def.TileTop)], -0.5f, -0.5f, -0.5f, 1, 0);
                if (Content.HearthIds.IsParquet(itemId)) ParquetCovers(m, itemId); // Muster und Holzfarbe wie in der Welt
                if (CarvedLogs.Is(itemId)) // geschnitzter Stamm: das Muster auf den vier Seiten, wie in der Welt
                    for (int i = 0; i < m.VertexCount; i++) m.Covers.Add(m.Normals[i * 3 + 1] == 0 ? CarvedLogs.PatternTile(CarvedLogs.PatternOf(itemId)) : 0);
                break;
            }
            default:
                if (ContentPacks.Owner(itemId) is not null && ItemForm(itemId) is { } packed) Emit(m, packed, -0.5f, -0.5f, -0.5f, 1, 0); // Inhaltspakete
                else if (Tool(itemId) is { } tool) Emit(m, tool, 0, 0, 0, 1, 0); // Werkzeug mit Stiel und Kopf
                else if (Shield(itemId) is { } shield) Emit(m, shield, 0, 0, 0, 1, 0);
                else if (Modern.GroupOf(itemId) is not null && !Chiseled.Is(itemId)) Emit(m, ModernItem(itemId), -0.5f, -0.5f, -0.5f, 1, 0); // Moderne
                else if (HealingForm(itemId) is { } healing) Emit(m, healing, -0.5f, -0.5f, -0.5f, 1, 0); // Heilmittel: Quader aus ihrem Stoff (Models.Healing.cs)
                else if (ItemForm(itemId) is { } form) Emit(m, form, -0.5f, -0.5f, -0.5f, 1, 0); // übrige Gegenstände: Quader aus ihrem Stoff (Models.ItemForms.cs)
                else Extrude(m, ItemRegistry.Exists(itemId) ? ItemRegistry.Get(itemId).Tile : 0);
                break;
        }
        m.Trim();
        lock (Lock) ItemCache.Put(itemId, m);
        return m;
    }

    /// <summary>Rückt eine Form, die über den Block hinausragt, in die Mitte und verkleinert sie auf Blockgröße.</summary>
    private static void FitInBlock(MeshData m, float size = 1)
    {
        var at = m.Positions;
        var low = new float[] { float.MaxValue, float.MaxValue, float.MaxValue };
        var high = new float[] { float.MinValue, float.MinValue, float.MinValue };
        for (int i = 0; i < at.Count; i++) (low[i % 3], high[i % 3]) = (MathF.Min(low[i % 3], at[i]), MathF.Max(high[i % 3], at[i]));
        float scale = size / MathF.Max(size, MathF.Max(high[0] - low[0], MathF.Max(high[1] - low[1], high[2] - low[2])));
        for (int i = 0; i < at.Count; i++) at[i] = (at[i] - (low[i % 3] + high[i % 3]) / 2) * scale;
    }

    /// <summary>Die gefüllte Öllampe, wie sie am Boden steht, mit einer Flamme am Docht.</summary>
    private static IReadOnlyList<ModelBox> OilLampItem => field ??= Separate([.. WareInHand(BlockIds.OilLamp)!,
        new(7.1f, LampTip, LampFront - 0.9f, 8.9f, LampTip + 1.8f, LampFront + 0.9f, BlockRegistry.TileLampFlame),
        new(7.6f, LampTip + 1.8f, LampFront - 0.4f, 8.4f, LampTip + 3.2f, LampFront + 0.4f, BlockRegistry.TileLampFlame)]);

    /// <summary>Wo in der Hand der Docht endet (Pixel).</summary>
    private const float LampTip = 8 + (LampWick - 1.5f) * HandWare, LampFront = 8 + LampNose * HandWare;

    /// <summary>Drei Bienen um den bewohnten Korb, der sonst aussähe wie der leere: über dem Korb und frei neben seinem Umriss.</summary>
    private static readonly IReadOnlyList<ModelBox> SkepBeesItem = [.. new (float X, float Y, float Z)[] { (0, 14, 13), (13, 15.5f, 0), (14.5f, 9.5f, 1.5f) }
        .SelectMany(b => Enumerable.Range(0, 3).Select(i => new ModelBox(b.X + i, b.Y, b.Z, b.X + i + 1, b.Y + 2, b.Z + 2, i == 1 ? BlockRegistry.TileSkepHole : BlockRegistry.TileLampFlame)))];

    /// <summary>Der Körper im Fach (<see cref="BodyIcons"/>): wie in der Hand, nur brennen die elektrischen Lampen, und was sich dreht, hat Achsen und Zahnräder.</summary>
    public static MeshData IconBody(ushort itemId)
    {
        if (HiveLooks.Is(itemId)) return Item(itemId);
        if (GunIcon(new ItemStack(itemId, 1), null) is { } gun) return gun;
        if (BlockRegistry.IsLoose(itemId))
        {
            var pile = new MeshData();
            Emit(pile, Loose(itemId, LooseIconVariant), -0.5f, -0.5f, -0.5f, 1, 0);
            return pile;
        }
        if (Content.SkyIds.IsFlotsam(itemId)) // Funde im Watt, wie sie daliegen
        {
            var find = new MeshData();
            Emit(find, WaterlifeForm(itemId, 0, WaterlifeEnd.Free), -0.5f, -0.5f, -0.5f, 1, 0);
            return find;
        }
        if (BlockIds.IsErratic(itemId)) // wie in der Welt ringsum verwittert, der bemooste oben grün; sonst sähe er aus wie der glatte Fels
        {
            var boulder = new MeshData();
            int rock = BlockIds.RockIn(itemId);
            Emit(boulder, [new ModelBox(0, 0, 0, 16, 16, 16, BlockRegistry.WeatheredTile(rock), TopTile: BlockIds.IsMossyErratic(itemId) ? BlockRegistry.MossTile(rock, true) : BlockRegistry.WeatheredTile(rock))],
                -0.5f, -0.5f, -0.5f, 1, 0);
            return boulder;
        }
        if (BlockRegistry.Exists(itemId) && Burning(itemId))
        {
            var fire = new MeshData();
            if (!Blazes.Is(itemId)) // das Feuer selbst zeigt nur die Flamme, nicht die verkohlten Halme darunter
            {
                var cold = Item(itemId); // nur, was das Bild braucht
                fire.Positions.AddRange(cold.Positions);
                fire.Normals.AddRange(cold.Normals);
                fire.Uvs.AddRange(cold.Uvs);
                fire.Layers.AddRange(cold.Layers);
                fire.Indices.AddRange(cold.Indices);
            }
            Emit(fire, [.. IconFlames(itemId)], -0.5f, -0.5f, -0.5f, 1, 0);
            return fire;
        }
        bool electric = World.Electrics.Is(itemId) && !Modern.Is(itemId) && itemId != BlockIds.Construct && !Content.HouseIds.Is(itemId) && !Content.KilnIds.Is(itemId) && !Content.MusicIds.Is(itemId) && !Content.GameIds.Is(itemId) && !Content.PantryIds.Is(itemId) && !Content.PipeIds.Is(itemId)
            && !Content.Explore.ExploreIds.IsVersetzer(itemId); // hat ein eigenes Modell (Paket Erkunden); das Strom-Symbol wäre nur eine glatte Platte
        bool turning = LookOf(itemId) == ItemLook.Flat && !HasForm(itemId); // in der Hand nur ein ausgestanztes Bild
        if (!electric && !turning) return Item(itemId);
        var m = new MeshData();
        Emit(m, electric ? ElectricIconModel(itemId) : Block(itemId) ?? [], -0.5f, -0.5f, -0.5f, 1, 0);
        if (turning) foreach (var part in Spinning(itemId)) Emit(m, part.Boxes, 0, 0, 0, 1, 0, part.Dir);
        return m;
    }

    /// <summary>Brennt offen, und die Flamme fehlt noch in der Form: Fackeln, Lampen, Halter und Zierat haben ihre schon.</summary>
    private static bool Burning(ushort id) => id is not BlockIds.Torch && !Lamps.IsOil(id) && !Lamps.Is(id) && !Lamps.IsWallTorch(id) && !TorchHolders.Is(id) && !World.Clutter.Is(id)
        && Flames.Of(id).Any(f => f.Look == FireLook.Flame);

    /// <summary>
    /// Bild einer Kachel als flaches Stück: Vorder- und Rückseite zeigen die ganze Kachel (durchsichtige Pixel verwirft der Shader),
    /// an jedem Rand eines deckenden Pixels zu einem durchsichtigen hin eine schmale Fläche in der Farbe dieses Pixels.
    /// </summary>
    private static void Extrude(MeshData m, int tile)
    {
        const int n = TextureAtlas.GridSize; // Form nach der 16er-Grundzeichnung
        var rgba = TextureAtlas.BuildGridRgba(tile);
        bool Solid(int x, int y) => x >= 0 && y >= 0 && x < n && y < n && rgba[(y * n + x) * 4 + 3] >= 128;
        float z0 = 8 - ItemThickness / 2, z1 = 8 + ItemThickness / 2;

        // Vorder- und Rückseite über die ganze Kachel
        Face(m, 3, (0, 0, z0), (16, 16, z1), tile, (x, y, _) => (x / 16, 1 - y / 16));
        Face(m, 2, (0, 0, z0), (16, 16, z1), tile, (x, y, _) => (x / 16, 1 - y / 16));

        // Ränder: Bildzeile y von oben ist im Modell die Höhe 15 − y
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            if (!Solid(x, y)) continue;
            (float, float, float) lo = (x, 15 - y, z0), hi = (x + 1, 16 - y, z1);
            float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
            if (!Solid(x, y - 1)) Face(m, 0, lo, hi, tile, (_, _, _) => (u, v));
            if (!Solid(x, y + 1)) Face(m, 1, lo, hi, tile, (_, _, _) => (u, v));
            if (!Solid(x - 1, y)) Face(m, 4, lo, hi, tile, (_, _, _) => (u, v));
            if (!Solid(x + 1, y)) Face(m, 5, lo, hi, tile, (_, _, _) => (u, v));
        }
    }

    /// <summary>Eine Seite (<see cref="Faces"/>) eines Quaders in Pixeln, um den Blockmittelpunkt gelegt, mit eigenen Texturkoordinaten.</summary>
    private static void Face(MeshData m, int face, (float X, float Y, float Z) lo, (float X, float Y, float Z) hi, int tile,
        Func<float, float, float, (float U, float V)> uv)
    {
        var f = Faces[face];
        (float, float, float) normal = (f.Nx, f.Ny, f.Nz);
        float shade = Shade(f.Nx, f.Ny, f.Nz);
        int b = m.VertexCount;
        for (int c = 0; c < 4; c++)
        {
            float x = f.C[c * 3] == 0 ? lo.X : hi.X;
            float y = f.C[c * 3 + 1] == 0 ? lo.Y : hi.Y;
            float z = f.C[c * 3 + 2] == 0 ? lo.Z : hi.Z;
            var (u, v) = uv(x, y, z);
            Vertex(m, x * Px - 0.5f, y * Px - 0.5f, z * Px - 0.5f, normal, u, v, tile, shade, 1, 0);
        }
        m.Indices.Add(b); m.Indices.Add(b + 2); m.Indices.Add(b + 1);
        m.Indices.Add(b); m.Indices.Add(b + 3); m.Indices.Add(b + 2);
    }
}
