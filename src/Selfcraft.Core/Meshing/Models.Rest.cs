using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Alles bewegt sich, Teil 8: die letzten Kästen als Modelle. Gussform, Zementierkiste und Türen sind feste Modelle (die Lagerblöcke
/// stehen in Models.Storage.cs); Wasserrohr, Lagerleitung und Flechtzaun richten sich nach ihren Nachbarn (<see cref="Connected"/>,
/// gezeichnet über <see cref="RenderKind.Pipe"/>). Maße in Pixeln (0–16) wie im Block.
/// </summary>
public static partial class Models
{
    /// <summary>Bit je Nachbar für <see cref="Connected"/>: +X, −X, +Y, −Y, +Z, −Z.</summary>
    public static readonly (int X, int Y, int Z)[] ConnectSides = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];

    /// <summary>Höhe des Griffs an der unteren Türhälfte (Pixel); dort fasst man die Tür an.</summary>
    public const float DoorHandleY = 13.5f;

    private static readonly Dictionary<(ushort, int), IReadOnlyList<ModelBox>> ConnectedCache = new();

    private static IReadOnlyList<ModelBox>? RestBlock(ushort id)
    {
        var def = BlockRegistry.Get(id);
        int side = def.TileSide, top = def.TileTop;
        if (Content.GardenIds.IsDoor(id)) return GardenBlock(id); // Paket Garden
        if (Doors.IsDoor(id)) return Door(id);
        switch (id)
        {
            case BlockIds.GreenBamboo or BlockIds.BrownBamboo:
                return [new(5, 0, 5, 11, 16, 11, side, TopTile: top)]; // Vintage-Treue 8, Teil 1: dünnes Bambusrohr
            case >= BlockIds.PumpkinFruit0 and <= BlockIds.PumpkinFruit0 + 3:
            {
                // Vintage-Treue 8, Teil 3: Kürbis am Boden in der Größe seines Kastens, oben ein kurzer Stiel
                var b = def.Box;
                return
                [
                    new(b.X0, 0, b.Z0, b.X1, b.Y1 - 1, b.Z1, side, TopTile: top),
                    new(7, b.Y1 - 1, 7, 9, b.Y1, 9, BlockRegistry.TilePumpkinVine0 + 4, TopTile: BlockRegistry.TilePumpkinVine0 + 4),
                ];
            }
            case BlockIds.CastingMold or BlockIds.CastingMoldHot:
                return []; // welche Form da steht und was darin ist, meldet der Server (Models.Clayware.cs, MoldContents)
            case BlockIds.CementationFurnace or BlockIds.CementationFurnaceLit:
                return CementChest(id == BlockIds.CementationFurnaceLit); // Models.Ovens
        }
        return null;
    }

    /// <summary>
    /// Türblatt nach <see cref="Doors.Box"/>, dazu Beschläge auf beiden Flächen: zwei Bänder an der Angelseite, unten der Griff an der anderen Seite.
    /// Die einfache Tür hat statt Eisen zwei Querstangen.
    /// </summary>
    private static IReadOnlyList<ModelBox> Door(ushort id)
    {
        if (BeehiveKiln.IsDoor(id)) return KilnDoorForm(id); // Ofentür des Bienenkorbofens (Content/Ores/Models.KilnDoor.cs)
        var def = BlockRegistry.Get(id);
        int facing = Doors.Facing(id);
        bool open = Doors.IsOpen(id), upper = Doors.IsUpper(id), crude = Doors.Base(id) == BlockIds.CrudeDoor;
        var (x0, y0, z0, x1, y1, z1) = Doors.Box(facing, open);
        // Angel an der Ecke, um die das Blatt schwenkt (zu und offen haben sie gemeinsam)
        var (hx, hz) = Doors.Hinge(facing);
        bool alongX = x1 - x0 > z1 - z0;
        float t0 = alongX ? z0 : x0, t1 = alongX ? z1 : x1;
        float hinge = alongX ? hx : hz;
        // Auf der Fläche am Blockrand steht nichts vor (dort wären es fremde Kacheln): Das Blatt tritt ein Haar zurück, die Beschläge liegen darin
        const float Flush = 0.08f; // mehr als ein Sechzehntel Pixel, sonst gelten Blatt und Beschlag als dieselbe Ebene
        float in0 = t0 == 0 ? t0 + Flush : t0, in1 = t1 == 16 ? t1 - Flush : t1;
        var leaf = alongX ? new ModelBox(x0, y0, in0, x1, y1, in1, def.TileSide) : new ModelBox(in0, y0, z0, in1, y1, z1, def.TileSide);
        var boxes = new List<ModelBox> { leaf };
        // Stück längs des Blatts von a bis b (ab der Angel gemessen): innen um d vorstehend, außen bündig mit dem Blockrand
        void Along(float a, float b, float ya, float yb, float d, int tile, int topTile = -1)
        {
            float l0 = hinge == 0 ? a : 16 - b, l1 = hinge == 0 ? b : 16 - a;
            foreach (var (m0, m1) in new[] { t0 == 0 ? (t0, in0) : (t0 - d, t0), t1 == 16 ? (in1, t1) : (t1, t1 + d) }) // nur auf der Fläche, sonst flimmert es mit dem Blatt
                boxes.Add(alongX ? new(l0, ya, m0, l1, yb, m1, tile, TopTile: topTile) : new(m0, ya, l0, m1, yb, l1, tile, TopTile: topTile));
        }
        int iron = BlockRegistry.TileAnvilSide, ironTop = BlockRegistry.TileAnvilTop, wood = BlockRegistry.TileLogSide;
        if (crude) Along(0.5f, 15.5f, upper ? 11 : 3, upper ? 12.5f : 4.5f, 0.6f, wood);
        else Along(0, 7, upper ? 11 : 3, upper ? 12.2f : 4.2f, 0.5f, iron, ironTop);
        if (!upper && crude) Along(12.5f, 13.5f, DoorHandleY - 1.5f, DoorHandleY + 1, 0.9f, wood);
        else if (!upper) Along(12.5f, 13.5f, DoorHandleY - 1.5f, DoorHandleY + 1.5f, 0.9f, iron, ironTop);
        return boxes;
    }

    /// <summary>
    /// Modell eines Blocks, der sich nach seinen Nachbarn richtet (<see cref="RenderKind.Pipe"/>): <paramref name="mask"/> hat ein Bit je
    /// verbundener Seite in der Reihenfolge von <see cref="ConnectSides"/>.
    /// </summary>
    public static IReadOnlyList<ModelBox> Connected(ushort id, int mask)
    {
        lock (Lock)
        {
            if (ConnectedCache.TryGetValue((id, mask), out var cached)) return cached;
        }
        if (WoodVariants.Of(id) is var wood and > 0) // anderes Holz: das Eichenmodell umgefärbt
        {
            var other = WoodVariants.Retile(Connected(WoodVariants.Oak(id), mask), wood);
            lock (Lock) ConnectedCache[(id, mask)] = other;
            return other;
        }
        IReadOnlyList<ModelBox> built = Separate(id == BlockIds.WattleFence ? Fence(mask)
            : id is BlockIds.Irrigator or BlockIds.IrrigatorWet ? Irrigator(id, mask)
            : Fences.Is(id) ? FenceForm(id, mask) // Zäune (Models.Fences.cs)
            : Content.Animals.PastureIds.IsDevice(id) ? EnergizerForm(id, mask) // Weidezaungerät (Content/Animals/Pasture)
            : Gates.IsFenceGate(id) ? FenceGateForm(id, pair: mask != 0) // Zauntor, mit zweitem Flügel ohne Pfosten in der Mitte
            : Gates.IsLift(id) ? LiftModel(id, mask) // Hubtor (Models.Gates.cs)
            : Glazing.IsGlazed(id) ? GlassForm(id, mask) // Glas (Models.Glazing.cs)
            : Shapes.IsStair(id) ? ShapeForm(id, mask) // Treppe mit Ecken (Models.Shapes.cs)
            : Shapes.IsGlassSlab(id) ? GlassSlabForm(id, mask) // Glashalbblock (Models.BuildBlocks.cs)
            : Roofs.Is(id) ? RoofForm(id, mask) // Dächer (Models.Roofs.cs)
            : Decor.HasBody(id) ? DecorForm(id, mask) // Teppiche (Models.Decor.cs)
            : Shelves.Joins(id) ? ShelvesForm(id, mask) // Regale (Models.Shelves.cs)
            : Controls.IsSprinkler(id) ? SprinklerShape(id, mask) // Beregner (Models.Controls.cs)
            : Furniture.IsJoining(id) ? FurnitureForm(id, mask) // Bank und Tisch (Models.Furniture.cs)
            : Draft.IsFlume(id) ? FlumeForm(mask) // Holzrinne (Models.Draft.Works.cs)
            : World.Steam.IsJoining(id) ? SteamWorksForm(id, mask) // Dampfleitung und Heizkörper (Models.SteamWorks.cs)
            : Content.TimberworkPack.Joins(id) ? TimberworkForm(id, mask) // Paket Timberwork (Models.Timberwork.cs)
            : Content.HomeShapes.Joins(id) ? HomewareForm(id, mask) // Paket Homeware (Models.Homeware.cs)
            : Content.HouseShapes.Joins(id) ? HouseForm(id, mask) // Paket House (Models.House.cs)
            : Content.GardenIds.Joins(id) ? GardenForm(id, mask) // Paket Garden (Models.Garden.cs)
            : Content.LeisureIds.Joins(id) ? LeisureForm(id, mask) // Paket Leisure (Models.Leisure.cs)
            : Content.PantryIds.Joins(id) ? PantryForm(id, mask) // Paket Pantry (Models.Pantry.cs)
            : Content.PipeIds.IsSwitch(id) ? SwitchShape(id, mask) // Rohrpostweiche (Content/Pipeline)
            : StorageParts.Is(id) ? PipeWithPanel(id, mask) : Pipe(id, mask));
        lock (Lock) ConnectedCache[(id, mask)] = built;
        return built;
    }

    /// <summary>Welche Nachbarn ein Block nach <see cref="BlockRegistry.PipeConnects"/> verbindet, als Maske für <see cref="Connected"/>.</summary>
    public static int ConnectMask(ushort id, Func<int, int, int, ushort> neighbor)
    {
        if (Content.Animals.PastureShapes.Joins(id)) return Content.Animals.PastureShapes.Mask(id, neighbor); // Draht- und Weidezaun
        if (Content.TimberworkPack.Joins(id)) return Content.TimberworkPack.Mask(id, neighbor); // Paket Timberwork: Balken, Palisade, Tapete
        if (Content.HomeShapes.Joins(id)) return Content.HomeShapes.Mask(id, neighbor); // Paket Homeware
        if (Content.HouseShapes.Joins(id)) return Content.HouseShapes.Mask(id, neighbor); // Paket House
        if (Content.GardenIds.Joins(id)) return Content.GardenShapes.Mask(id, neighbor); // Paket Garden
        if (Content.LeisureIds.Joins(id)) return Content.LeisureShapes.Mask(id, neighbor); // Paket Leisure
        if (Content.PantryIds.Joins(id)) return Content.PantryShapes.Mask(neighbor); // Paket Pantry
        if (Content.PipeIds.IsSwitch(id)) return Content.Tubes.Mask(id, neighbor); // Paket Pipeline
        if (Glazing.IsGlazed(id)) return Glazing.Mask(id, neighbor); // Glas schaut auch schräg und unterscheidet seine Nachbarn
        if (Shapes.IsStair(id)) return Shapes.Mask(id, neighbor);
        if (Shapes.IsGlassSlab(id)) return Shapes.GlassMask(id, neighbor);
        if (Roofs.Is(id)) return Roofs.Mask(id, neighbor);
        if (Furniture.IsJoining(id)) return Furniture.Mask(id, neighbor);
        if (Decor.HasBody(id)) return Decor.Mask(id, neighbor);
        if (Shelves.Joins(id)) return Shelves.Mask(id, neighbor);
        int mask = 0;
        for (int s = 0; s < ConnectSides.Length; s++)
        {
            var (dx, dy, dz) = ConnectSides[s];
            if (BlockRegistry.PipeConnects(id, neighbor(dx, dy, dz), s)) mask |= 1 << s;
            if (Controls.IsSprinkler(id) && Electrics.Is(neighbor(dx, dy, dz)) && Cables.Touches(id, s, neighbor(dx, dy, dz))) mask |= 1 << (s + 6); // Beregner: Stutzen für das Kabel
        }
        if (Draft.IsFlume(id)) mask |= Draft.FlumeLook(neighbor); // Holzrinne: Kupferrohr und Schöpfrad
        if (World.Steam.IsMain(id)) mask |= SteamWallMask(mask, neighbor); // Dampfleitung: Platten an der Wand
        return mask;
    }

    /// <summary>
    /// Rohr: rundes Stück (zwei um 45° verdrehte Kästen) von der Mitte zu jeder verbundenen Seite, am Ende eine Muffe; wo es nicht gerade
    /// durchläuft, ein Knoten in der Mitte. Wasserrohr aus Kupfer, Lagerleitung aus Holz mit Eisenbändern.
    /// </summary>
    private static IReadOnlyList<ModelBox> Pipe(ushort id, int mask)
    {
        bool water = id == BlockIds.WaterPipe;
        if (water) return SteamPipe(mask); // Models.Steam: Rohr mit Muffe, Dichtring und Flansch
        int tile = BlockRegistry.Get(id).TileSide;
        int band = water ? tile : BlockRegistry.TileStoreIron;
        float r = water ? 1.8f : 1.6f, ring = r + 0.7f;
        var boxes = new List<ModelBox>();
        for (int s = 0; s < ConnectSides.Length; s++)
        {
            if ((mask & (1 << s)) == 0) continue;
            int axis = s / 2;
            bool plus = s % 2 == 0;
            float a0 = plus ? 8 : 0, a1 = plus ? 16 : 8;
            boxes.Add(Rod(axis, a0, a1, r, tile, 0));
            boxes.Add(Rod(axis, a0, a1, r * 0.95f, tile, 45));
            boxes.Add(Rod(axis, plus ? 15 : 0, plus ? 16 : 1, ring, band, 0));
            if (!water) boxes.Add(Rod(axis, plus ? 11.5f : 3.5f, plus ? 12.5f : 4.5f, r + 0.35f, band, 0)); // Eisenband um die Holzleitung
        }
        bool straight = mask is 0b000011 or 0b001100 or 0b110000;
        if (!straight) boxes.Add(new ModelBox(8 - ring - 0.5f, 8 - ring - 0.5f, 8 - ring - 0.5f, 8 + ring + 0.5f, 8 + ring + 0.5f, 8 + ring + 0.5f, band));
        return boxes;
    }

    /// <summary>Lagerleitung mit Teil: die Leitung nach ihren Nachbarn (nicht zum Teil hin) und das Teil an seiner Seite.</summary>
    private static List<ModelBox> PipeWithPanel(ushort id, int mask)
    {
        int face = StorageParts.Face(id);
        var boxes = new List<ModelBox>(Pipe(BlockIds.StoragePipe, mask & ~(1 << face)));
        boxes.AddRange(PartModel(StorageParts.Attached(id), face));
        return boxes;
    }

    /// <summary>Schritt 6, Teil 4: Rieselrohr, Brause mit Tüllen und Steigrohr; das Modell steht in Models.Steam.</summary>
    private static List<ModelBox> Irrigator(ushort id, int mask) => SteamIrrigator(id, mask);

    /// <summary>Stange längs der Achse (0 = X, 1 = Y, 2 = Z) von a0 bis a1, Querschnitt ±r um die Mitte, um die eigene Achse gedreht.</summary>
    private static ModelBox Rod(int axis, float a0, float a1, float r, int tile, float turn) => axis switch
    {
        0 => new(a0, 8 - r, 8 - r, a1, 8 + r, 8 + r, tile, RotX: turn, Ox: 8, Oy: 8, Oz: 8),
        1 => new(8 - r, a0, 8 - r, 8 + r, a1, 8 + r, tile, RotY: turn, Ox: 8, Oy: 8, Oz: 8),
        _ => new(8 - r, 8 - r, a0, 8 + r, 8 + r, a1, tile, RotZ: turn, Ox: 8, Oy: 8, Oz: 8),
    };

    /// <summary>
    /// Flechtzaun: Pfosten in der Mitte, zu jedem verbundenen Nachbarn (Zaun, Mauer, Tür) ein geflochtenes Feld mit einer Rute obenauf.
    /// </summary>
    private static IReadOnlyList<ModelBox> Fence(int mask)
    {
        int weave = BlockRegistry.TileWattleFence, wood = BlockRegistry.TileLogSide, end = BlockRegistry.TileLogTop;
        var boxes = new List<ModelBox> { new(6.5f, 0, 6.5f, 9.5f, 16, 9.5f, wood, end) };
        foreach (int s in new[] { 0, 1, 4, 5 })
        {
            if ((mask & (1 << s)) == 0) continue;
            bool plus = s % 2 == 0;
            float a0 = plus ? 9.5f : 0, a1 = plus ? 16 : 6.5f;
            if (s < 2)
            {
                boxes.Add(new ModelBox(a0, 1, 7.2f, a1, 14.5f, 8.8f, weave));
                boxes.Add(new ModelBox(a0, 14.5f, 6.9f, a1, 15.4f, 9.1f, wood, end));
            }
            else
            {
                boxes.Add(new ModelBox(7.2f, 1, a0, 8.8f, 14.5f, a1, weave));
                boxes.Add(new ModelBox(6.9f, 14.5f, a0, 9.1f, 15.4f, a1, wood, end));
            }
        }
        return boxes;
    }
}
