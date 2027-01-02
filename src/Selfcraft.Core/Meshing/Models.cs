using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Ein Quader eines Modells, wie ein Element einer Vintage-Story-Form: von (X0, Y0, Z0) bis (X1, Y1, Z1) in Pixeln (16 je Block),
/// gedreht um den Punkt (Ox, Oy, Oz), erst um X, dann um Y, dann um Z (Grad). <see cref="EndTile"/> gilt für die beiden Flächen quer
/// zur längsten Seite (Stirnholz), sonst <see cref="Tile"/>; <see cref="TopTile"/> (falls gesetzt) für Deckel und Boden.
/// <see cref="Cross"/>: statt eines Quaders zwei gekreuzte, beidseitige Flächen über die Diagonalen. <see cref="Hide"/>: Seiten, die nicht
/// gezeichnet werden (ein Bit je Fläche, +Y −Y −Z +Z −X +X), weil dort dasselbe Glas weitergeht; bei Durchsichtigem sähe man sie.
/// <see cref="Grain"/>: Achse (0 X, 1 Y, 2 Z), der die Maserung auf allen Seiten folgt; die Kachel ist dann waagerecht gemasert. −1: nach der
/// Seite wie bisher. <see cref="TurnedX"/>: Die Kachel ist senkrecht gemasert (Rinde, Bambusrohr) und liegt an einem Balken längs X. <see cref="Du"/> und <see cref="Dv"/> verschieben die Kachel (in Kacheln), damit nicht jedes Brett dieselbe Stelle zeigt.
/// <see cref="Zoom"/>: So viele Kacheln kommen auf einen Block; über 1 wird das Bild feiner (gemalte Bilder).
/// Die beiden Enden der Z-Achse lassen sich schräg schneiden: <see cref="Cut0"/> und <see cref="Cut1"/> verschieben sie je Pixel Abstand von
/// der Mitte in X (Gehrung im Bogen), <see cref="Lean0"/> und <see cref="Lean1"/> je Pixel in Y (senkrechter Schnitt an einer Schräge, Keil).
/// <see cref="SideV"/>: noch einmal ein Versatz wie <see cref="Dv"/>, nur für die vier Seiten (Hüte der Pilze: oben der Hut, an der Seite sein Rand).
/// </summary>
public readonly record struct ModelBox(
    float X0, float Y0, float Z0, float X1, float Y1, float Z1,
    int Tile, int EndTile = -1,
    float RotX = 0, float RotY = 0, float RotZ = 0,
    float Ox = 0, float Oy = 0, float Oz = 0,
    bool Cross = false, int TopTile = -1, int Hide = 0,
    int Grain = -1, float Du = 0, float Dv = 0, float Zoom = 1,
    float Cut0 = 0, float Cut1 = 0, float Lean0 = 0, float Lean1 = 0, float SideV = 0)
{
    /// <summary>Wert für <see cref="Grain"/>: senkrecht gemaserte Kachel an einem Balken längs X, auf allen Seiten umgelegt. Längs Z tut es die 1.</summary>
    public const int TurnedX = 3;

    /// <summary>Wo die Fläche am Anfang (Z0) oder Ende (Z1) der Z-Achse an dieser Stelle liegt.</summary>
    public float EndAt(bool far, float x, float y) => far
        ? Z1 + Cut1 * (x - (X0 + X1) / 2) + Lean1 * (y - (Y0 + Y1) / 2)
        : Z0 + Cut0 * (x - (X0 + X1) / 2) + Lean0 * (y - (Y0 + Y1) / 2);

    /// <summary>Richtung einer Fläche vor dem Drehen; nur schräg geschnittene Enden weichen von der Achse ab.</summary>
    public (float X, float Y, float Z) Facing(int nx, int ny, int nz) => nz == 0 ? (nx, ny, nz)
        : nz > 0 ? (-Cut1, -Lean1, 1) : (Cut0, Lean0, -1);

    /// <summary>Derselbe Quader zusätzlich um die Z-Achse durch den Ursprung gedreht (für Speichen und Flügel).</summary>
    public ModelBox Spun(float degrees) => this with { RotZ = RotZ + degrees };
}

/// <summary>
/// Teil eines drehenden Modells: Quader um die Blockmitte (Pixel 0 = Mitte), gebaut um die Z-Achse. <see cref="Dir"/> sagt, wohin das
/// lokale +Z zeigt (Richtungen wie <see cref="PowerNet"/>); das Spiel dreht den Teil um diese Richtung, im Drehsinn, den das Netz an
/// dieser Seite vorgibt (<see cref="PowerNet.Turning"/> mal <see cref="PowerNet.PortSign"/>, Alles bewegt sich, Teil 3).
/// </summary>
public readonly record struct SpinPart(IReadOnlyList<ModelBox> Boxes, int Dir);

/// <summary>
/// 3D-Modelle aus Quadern (Vintage-Treue 4). Feste Modelle (Feuerstelle) kommen ins Chunk-Netz; drehende (Wasserrad, Windrotor)
/// zeichnet das Spiel selbst um die Nabe. Rotor-Modelle liegen in der X-Y-Ebene um die Mitte der Nabe (Achse = Z), Pixel 0 = Nabenmitte;
/// Block-Modelle haben den Ursprung an der Blockecke.
/// </summary>
public static partial class Models
{
    private const float Px = 1f / 16;

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>> BlockCache = new();
    private static readonly Dictionary<RotorState, IReadOnlyList<ModelBox>> RotorCache = new();
    private static readonly object Lock = new();

    // ---------------- Feste Modelle ----------------

    /// <summary>Modell eines Blocks mit <see cref="RenderKind.Model"/>, oder null.</summary>
    public static IReadOnlyList<ModelBox>? Block(ushort id)
    {
        lock (Lock)
        {
            if (BlockCache.TryGetValue(id, out var cached)) return cached;
            // anderes Holz: das Eichenmodell umgefärbt. Sonst gegen Flimmern (Models.Flicker.cs); gedrehte Geweihschilder sind schon die
            // entflimmerte Nordform (Models.Trophy.cs)
            var built = WoodVariants.Of(id) is var wood and > 0 ? Block(WoodVariants.Oak(id)) is { } oak ? WoodVariants.Retile(oak, wood) : null
                : Clays.Of(id) is var style and > 0 ? WareTiles.Retile(Block(Clays.Base(id))!, style) // andere Keramikfarbe: ebenso
                : BuildBlock(id) is not { } raw ? null : Content.TrophyIds.IsMount(id) && Content.TrophyIds.MountFacing(id) != 0 ? raw : Separate(raw);
            if (built is not null) BlockCache[id] = built;
            return built;
        }
    }

    /// <summary>
    /// Für die gröbste Stufe, wo ein Block gut drei Bildpunkte groß ist: Runde Möbel aus vielen Quadern, die in Lagern und Kellern in Reihen stehen
    /// (ein Fass hat 912 Dreiecke, ein Hocker 276), sind dort ein Kasten. Null: Das Modell bleibt, wie es ist.
    /// </summary>
    public static IReadOnlyList<ModelBox>? AtHorizon(ushort id)
    {
        if (id == BlockIds.Barrel)
        {
            var def = BlockRegistry.Get(id);
            return [new ModelBox(1.8f, 0, 1.8f, 14.2f, 14, 14.2f, def.TileSide, TopTile: def.TileTop)];
        }
        if (id == Furniture.Stump) return [new ModelBox(2.8f, 0, 2.8f, 13.2f, 7, 13.2f, BlockRegistry.TileLogSide, TopTile: Fu(Furniture.TileStumpTop))];
        if (id == Furniture.Stump + 1) return [new ModelBox(2.2f, 0, 2.2f, 13.8f, 8, 13.8f, BlockRegistry.TileLogSide, TopTile: Fu(Furniture.TileFur))];
        return null;
    }

    private static readonly Dictionary<int, IReadOnlyList<ModelBox>> CrystalCache = new();

    /// <summary>Die Spitze eines Kristalls: Breite und Höhe ihrer Absätze, in Breiten der Säule.</summary>
    private static readonly (float Wide, float High)[] CrystalTip = [(0.8f, 0.24f), (0.56f, 0.26f), (0.32f, 0.26f)];

    /// <summary>Grafik-Plan, Teil 33: Abwandlungen je Kristallgruppe; der Mesher wählt sie nach der Stelle in der Welt.</summary>
    public const int CrystalVariants = 4;

    /// <summary>
    /// Grafik-Plan, Teil 33 (Vintage Story: Quarzkristalle als kantige Säulen mit Spitze): eine Gruppe aus fünf bis sieben Säulen, die
    /// mittlere lang und fast gerade, die übrigen kürzer und nach außen geneigt; jede Säule mit einer schmaleren Spitze. Hängende Gruppen
    /// sind die stehenden, an der Waagerechten gespiegelt.
    /// </summary>
    public static IReadOnlyList<ModelBox> Crystal(ushort id, int variant)
    {
        int key = id * 8 + variant;
        lock (Lock)
        {
            if (CrystalCache.TryGetValue(key, out var cached)) return cached;
            bool hanging = id is BlockIds.QuartzHanging or BlockIds.AmethystHanging || Content.GlazeIds.IsHangingCrystal(id) || MoreCrystals.Hangs(id);
            int form = MoreCrystals.Is(id) ? MoreCrystals.FormOf(id) : MoreCrystals.Cluster; // die weiteren Formen: ein großer, viele große, kleine
            int tile = MoreCrystals.Is(id) ? MoreCrystals.Tile(MoreCrystals.TypeOf(id)) : Content.GlazeIds.IsCrystal(id) ? Content.DecoPack.CrystalTile(id)
                : id is BlockIds.Amethyst or BlockIds.AmethystHanging ? BlockRegistry.TileCrystalAmethyst : BlockRegistry.TileCrystalQuartz;
            var list = new List<ModelBox>();
            int count = form switch { MoreCrystals.Large => 1 + variant % 2 * 2, MoreCrystals.Big => 9 + variant % 3, MoreCrystals.Small => 4 + variant % 3, _ => 5 + variant % 3 };
            for (int i = 0; i < count; i++)
            {
                float U(int k) => (float)Gen.Hashing.Unit(4711 + variant * 31, i, k, 33);
                float ang = U(0) * MathF.Tau, dist = i == 0 ? 0 : 1.5f + U(1) * 3.5f;
                float dx = MathF.Cos(ang), dz = MathF.Sin(ang);
                float cx = 8 + dist * dx, cz = 8 + dist * dz;
                float len = i == 0 ? 9 + U(2) * 4 : 4 + U(2) * 6, w = i == 0 ? 2.8f : 1.5f + U(3) * 1.3f;
                float tilt = i == 0 ? U(4) * 10 : 15 + U(4) * 25;
                switch (form)
                {
                    case MoreCrystals.Large: // eine dicke Säule, manchmal zwei Kinder am Fuß
                        (len, w) = i == 0 ? (9.5f + U(2) * 1.6f, 4.6f + U(3) * 0.8f) : (2.6f + U(2) * 2, 1.6f + U(3) * 0.8f);
                        if (i > 0) (cx, cz) = (8 + 2.6f * dx, 8 + 2.6f * dz);
                        tilt = i == 0 ? U(4) * 5 : 24 + U(4) * 12;
                        break;
                    case MoreCrystals.Big: // dicht und breit, die äußeren immer kürzer
                    {
                        float ring = i == 0 ? 0 : i < 5 ? 2.6f : 5f, turn = i * 2.4f + U(0) * 0.7f;
                        (dx, dz) = (MathF.Cos(turn), MathF.Sin(turn));
                        (cx, cz) = (8 + ring * dx, 8 + ring * dz);
                        (len, w) = i == 0 ? (11.5f, 3.4f) : i < 5 ? (7 + U(2) * 2.4f, 2.4f + U(3) * 0.8f) : (3 + U(2) * 2, 1.7f + U(3) * 0.7f);
                        tilt = i == 0 ? U(4) * 6 : i < 5 ? 12 + U(4) * 8 + i * 0.5f : 22 + U(4) * 10; // um das halbe Grad je Säule liegen zwei Flächen nie fast in einer Ebene
                        break;
                    }
                    case MoreCrystals.Small: // ein lockerer Rasen von Spitzen
                        (cx, cz) = (8 + (i == 0 ? 0 : 1.6f + U(1) * 1.8f) * dx, 8 + (i == 0 ? 0 : 1.6f + U(1) * 1.8f) * dz);
                        (len, w) = (1.8f + U(2) * 2.2f, 1.0f + U(3) * 0.6f);
                        tilt = 4 + U(4) * 24;
                        break;
                }
                float rx = tilt * dz, rz = -tilt * dx, at = len;
                var shaft = new ModelBox(cx - w / 2, -1, cz - w / 2, cx + w / 2, len, cz + w / 2, tile, RotX: rx, RotZ: rz, Ox: cx, Oy: 0, Oz: cz);
                // die Unterseiten stecken im Fels oder im Stück darunter; weil man hindurchsieht, fielen sie dort auf
                var parts = new List<ModelBox> { shaft with { Hide = HideFoot } };
                foreach (var (wide, high) in CrystalTip) // die Spitze läuft in Absätzen zu
                {
                    parts.Add(new ModelBox(cx - wide * w / 2, at, cz - wide * w / 2, cx + wide * w / 2, at + high * w, cz + wide * w / 2, tile, RotX: rx, RotZ: rz, Ox: cx, Oy: 0, Oz: cz, Hide: HideFoot));
                    at += high * w;
                }
                foreach (var p in parts)
                    list.Add(hanging ? p with { Y0 = 16 - p.Y1, Y1 = 16 - p.Y0, Oy = 16, RotX = -p.RotX, RotZ = -p.RotZ, Hide = HideTop } : p);
            }
            var built = Separate(list);
            CrystalCache[key] = built;
            return built;
        }
    }

    private static IReadOnlyList<ModelBox>? BuildBlock(ushort id)
    {
        if (ContentPacks.Owner(id)?.BlockModel(id) is { } own) return own; // Inhaltspakete
        if (id >= Content.HouseIds.LampsOff && HouseBlock(id) is { } dark) return dark; // von Hand gelöschte Lampen (Models.House.cs)
        if (World.BigGates.Is(id)) return World.BigGates.IsHinge(id) ? BigGateModel(id) : []; // nur der Angelblock zeigt das Tor (Models.BigGates.cs)
        int stage = Firepits.BuildStage(id);
        if (stage >= 0) return [GrassMat, .. Logs(stage, BlockRegistry.TileLogSide)];
        return id switch
        {
            // Steinring, Bett und Scheite (Models.Ovens); die Flammen zeichnet das Spiel bewegt darüber (Flames, Teil 2)
            BlockIds.Campfire or BlockIds.CampfireLit or BlockIds.CampfireEmbers => Campfire(id),
            BlockIds.Millstone => ProcMillBase,
            BlockIds.SnowLayer => [new ModelBox(0, 0, 0, 16, 2, 16, BlockRegistry.TileSnow)], // Grafik-Plan, Teil 9
            _ when MoreCrystals.Is(id) => Crystal(id, 0),
            _ when MoreWoods.IsThinCypress(id) => ThinLog(id),
            Paths.Aged or Paths.Aged + 1 => Content.WeatherPack.PathModel(id),
            _ when BlockIds.IsWild(id) => Wild(id, 0), // Wildnis (Models.Wilds.cs)
            _ when WildStuffs.IsCutCattail(id) => CutCattail(id, 0), // Stoppeln (Models.Stuffs.cs)
            _ when Ladders.Is(id) => Ladder(id),
            _ when ArmorStands.Is(id) => ArmorStand(id), // Rüstungs-Baukasten (Models.ArmorStand.cs)
            _ when Lamps.Is(id) => Lamp(id),
            _ when Gratings.TierOf(id) > 0 => Gratings.Body(id),
            _ when Lamps.IsOilMounted(id) => OilMounted(id),
            _ when TorchHolders.Is(id) => Holder(id), // Fackelhalter (Models.Holders.cs)
            _ when Gates.IsHatch(id) || Gates.IsFenceGate(id) => Gate(id), // Falltür und Zauntor (Models.Gates.cs, Models.Fences.cs); Hubtore zeichnet Connected
            _ when Modern.Is(id) => ModernModel(id), // Moderne (Models.Modern.cs)
            _ when Wrecks.Is(id) => Wreck(id), // Trümmer (Models.Wrecks.cs)
            _ when Clutter.Is(id) => ClutterModel(id), // Ruinen-Zierat (Models.Clutter.cs)
            _ when Shapes.Is(id) => ShapeForm(id, Shapes.Straight), // Treppen, Halbblöcke, Schornsteine (Models.Shapes.cs)
            _ when MoreRocks.IsRubble(id) => Shrunk(Rubble(id, 0)), // nur für Symbol und Hand; in der Welt legt der Flächenbau das Geröll je Stelle anders
            _ when TimberworkPack.IsCorner(id) => CornerForm(id), // Eckstämme (Models.BuildBlocks.cs)
            _ when Electrics.Is(id) => Electric(id), // Strom (Models.Electric.cs), auch der Elektroherd
            _ when Stoves.Is(id) => Stove(id), // Kochherde je Epoche (Models.Stoves.cs)
            _ when PowerNet.IsHammer(id) => HammerFrame(id), // Alles bewegt sich, Teil 4
            _ when Anvils.Is(id) => Anvil(Anvils.Facing(id), Anvils.Tiles(id)),
            _ when ContainerRules.KindOf(id) == ContainerKind.Oven => Oven(id), // Koch-Plan, Schritt 2
            _ when ContainerRules.KindOf(id) == ContainerKind.BreadBoard => Board(id), // Schritt 3
            _ when ContainerRules.KindOf(id) == ContainerKind.FruitPress => Press(id), // Getränke
            _ when ContainerRules.KindOf(id) == ContainerKind.Still => Still(id),
            _ when ContainerRules.KindOf(id) == ContainerKind.Skep => Skep(id), // Teil 5: Bienen
            _ when Sleeping.Is(id) => Bedroll(id), // Schlafen: Schlafsäcke
            _ when Facings.Base(id) == BlockIds.WildHive => WildHive(id),
            BlockIds.GrapeVine or BlockIds.GrapeVineRipe => Vine(id),
            _ when FireBlock(id) is { } fire => fire,
            _ when PowerBlock(id) is { } power => power,
            _ when MachineBlock(id) is { } machine => machine, // Alles bewegt sich, Teil 3
            _ when BandBlock(id) is { } band => band, // Förderband als Bahn (Models.Band.cs)
            _ when HandlingBlock(id) is { } handling => handling, // Teil 5
            _ when StorageBlock(id) is { } storage => storage, // Lagerblöcke (Models.Storage.cs)
            _ when PropBlock(id) is { } prop => prop, // Teil 6
            _ when RestBlock(id) is { } rest => rest, // Teil 8
            _ when ShroomFarmBlock(id) is { } bed => bed, // Strohbeet und Pilzkasten (Models.ShroomFarm.cs)
            _ => null,
        };
    }

    /// <summary>
    /// Amboss-Umbau, Teil A: Amboss wie in Vintage Story aus Fuß mit Zehen, eingezogener Taille, Körper, aufgeschweißter Bahn mit Hartloch,
    /// rundem, spitz auslaufendem Horn und Ferse, nach Norden gesetzt mit dem Horn nach +X; die Bahn endet auf <see cref="Anvils.Top"/>.
    /// </summary>
    private static ModelBox[] Anvil(int facing, (int Top, int Side, int Item) tiles)
    {
        var (face, side, _) = tiles;
        const float Plate = Anvils.Top - 0.7f; // Unterkante der harten Bahn
        (float, float, float, float, float, float, int)[] parts =
        [
            (3.2f, 0, 4.2f, 12.8f, 1.5f, 11.8f, side),   // Fuß
            (2.4f, 0, 3.3f, 4.6f, 1.2f, 5.2f, side),     // vier Zehen
            (11.4f, 0, 3.3f, 13.6f, 1.2f, 5.2f, side),
            (2.4f, 0, 10.8f, 4.6f, 1.2f, 12.7f, side),
            (11.4f, 0, 10.8f, 13.6f, 1.2f, 12.7f, side),
            (4.2f, 1.5f, 5, 11.8f, 2.7f, 11, side),      // Absatz
            (5, 2.7f, 5.5f, 11, 3.5f, 10.5f, side),      // Taille, eingezogen
            (5.7f, 3.5f, 6.1f, 10.3f, 5.3f, 9.9f, side),
            (4.8f, 5.3f, 5.6f, 11.2f, 6.3f, 10.4f, side),
            (2.6f, 6.3f, 5.1f, 12.2f, 7.7f, 10.9f, side), // Körper
            (2.2f, 7.7f, 4.7f, 12.2f, Plate, 11.3f, side),
            // die Bahn um das Hartloch herum (x 3 bis 4,4, z 7,3 bis 8,7)
            (2.2f, Plate, 4.7f, 3, Anvils.Top, 11.3f, face),
            (3, Plate, 4.7f, 4.4f, Anvils.Top, 7.3f, face),
            (3, Plate, 8.7f, 4.4f, Anvils.Top, 11.3f, face),
            (4.4f, Plate, 4.7f, 11.8f, Anvils.Top, 11.3f, face),
            (3, Plate - 0.3f, 7.3f, 4.4f, Plate + 0.12f, 8.7f, BlockRegistry.TileOvSoot), // Grund des Hartlochs
            // Horn: aus dem Körper heraus in vier Stufen rund zur Spitze, etwas unter der Bahn
            (11.8f, 6.9f, 5.4f, 13.2f, Anvils.Top - 0.35f, 10.6f, side),
            (13.2f, 7.5f, 6.1f, 14.4f, Anvils.Top - 0.45f, 9.9f, side),
            (14.4f, 8.1f, 6.8f, 15.3f, Anvils.Top - 0.55f, 9.2f, side),
            (15.3f, 8.6f, 7.4f, 16, Anvils.Top - 0.7f, 8.6f, side),
            // Ferse mit Stütze
            (0.5f, 8.5f, 5.4f, 2.2f, Anvils.Top, 10.6f, side),
            (1.2f, 7.4f, 6, 2.6f, 8.5f, 10, side),
        ];
        return parts.Select(p =>
        {
            var (x0, z0, x1, z1) = Anvils.TurnRect(facing, p.Item1, p.Item3, p.Item4, p.Item6);
            return new ModelBox(x0, p.Item2, z0, x1, p.Item5, z1, p.Item7);
        }).ToArray();
    }

    private static readonly ModelBox GrassMat = new(3, 0, 3, 13, 1.5f, 13, BlockRegistry.TileKilnGrass);

    /// <summary>Bis zu vier Scheite, zu einem Zelt gegeneinander gelehnt (Vintage Story: vier Feuerholz).</summary>
    private static IEnumerable<ModelBox> Logs(int count, int bark, int end = BlockRegistry.TileLogTop)
    {
        const float a = 25;
        ModelBox[] all =
        [
            new(6.5f, 1, 2, 9.5f, 12.5f, 5, bark, end, RotX: a, Ox: 8, Oy: 1, Oz: 3.5f),
            new(11, 1, 6.5f, 14, 12.5f, 9.5f, bark, end, RotZ: a, Ox: 12.5f, Oy: 1, Oz: 8),
            new(6.5f, 1, 11, 9.5f, 12.5f, 14, bark, end, RotX: -a, Ox: 8, Oy: 1, Oz: 12.5f),
            new(2, 1, 6.5f, 5, 12.5f, 9.5f, bark, end, RotZ: -a, Ox: 3.5f, Oy: 1, Oz: 8),
        ];
        return all.Take(count);
    }

    // ---------------- Drehende Modelle ----------------

    private static readonly Dictionary<ushort, IReadOnlyList<SpinPart>> SpinCache = new();

    /// <summary>Was sich an diesem Block dreht (Rad, Rotor, Achse, Winkelgetriebe, Läuferstein), oder eine leere Liste.</summary>
    public static IReadOnlyList<SpinPart> Spinning(ushort id)
    {
        lock (Lock)
        {
            if (SpinCache.TryGetValue(id, out var cached)) return cached;
        }
        IReadOnlyList<SpinPart> built;
        if (Rotors.Is(id))
        {
            var st = Rotors.State(id);
            built = [new SpinPart(Rotor(st), st.Axis == 0 ? 0 : 4)];
        }
        else if (PowerNet.IsAxle(id)) built = [new SpinPart(AxleRod, PowerNet.AxleAxis(id) * 2)];
        else if (PowerNet.IsGear(id))
        {
            var (a, b) = PowerNet.GearDirs(id);
            built = [new SpinPart(GearWheel, a), new SpinPart(GearWheel, b)]; // gegenläufig über PowerNet.PortSign
        }
        else if (Querns.Is(id)) built = [new SpinPart(QuernTiles(ProcMillRunner, id), 2), new SpinPart(ProcMillSpindle, 2)];
        else built = PressSpin(id) ?? FieldSpin(id) ?? DraftWorksSpin(id) ?? ElevatorSpin(id) ?? SpanSpin(id) ?? PipelineSpin(id) ?? LargeBellowsSpin(id) ?? RollingSpin(id) ?? PreserveSpin(id) ?? MachiningSpin(id) ?? HivesSpin(id) ?? GinShaft(id) ?? PowerSpin(id) ?? MachineSpin(id) ?? ElectricSpin(id) ?? BandSpin(id) ?? (PowerNet.IsHammer(id) ? HammerSpin(id) : []);
        // gegen Flimmern auch gegen den festen Teil des Blocks und gegeneinander (in Ruhe)
        var seen = FacesIn(FixedPart(id), 4, -8);
        built = [.. built.Select(p => p with { Boxes = Separate(p.Boxes, p.Dir, 0, seen) })];
        lock (Lock) SpinCache[id] = built;
        return built;
    }

    /// <summary>Was das Spiel als festen Teil des Blocks ins Chunk-Netz zeichnet (nur bei <see cref="RenderKind.Model"/>).</summary>
    private static IReadOnlyList<ModelBox>? FixedPart(ushort id) => BlockRegistry.Exists(id) && BlockRegistry.Get(id).Render == RenderKind.Model ? Block(id) : null;

    /// <summary>Holzachse quer durch den Block, 4 Pixel dick (Vintage Story: Holzachse); gedrechselte Welle mit Eisenmuffen (Models.Trans.cs).</summary>
    private static readonly ModelBox[] AxleRod = TransRod();

    /// <summary>
    /// Ein Rad des Winkelgetriebes: Achsstummel zur Seite des Anschlusses, Radscheibe mit acht Zähnen nahe der Blockmitte; das zweite
    /// Rad steht im rechten Winkel dazu, die Zähne greifen an der Ecke ineinander.
    /// </summary>
    private static readonly ModelBox[] GearWheel = BuildGearWheel();

    private static ModelBox[] BuildGearWheel()
    {
        int planks = BlockRegistry.TilePlanks, axle = BlockRegistry.TileAxle, end = BlockRegistry.TileLogTop;
        var list = new List<ModelBox>
        {
            new(-1.5f, -1.5f, 3, 1.5f, 1.5f, 8, axle, end),
            new(-4, -4, 3, 4, 4, 5.5f, planks),
            new ModelBox(-4, -4, 3, 4, 4, 5.5f, planks).Spun(45),
        };
        for (int k = 0; k < 8; k++) list.Add(new ModelBox(-1, 4, 3, 1, 6.5f, 5.5f, planks).Spun(k * 45 + 22.5f));
        return list.ToArray();
    }

    /// <summary>Rad oder Rotor in der X-Y-Ebene um die Nabenmitte (Pixel), Achse entlang Z.</summary>
    public static IReadOnlyList<ModelBox> Rotor(RotorState s)
    {
        lock (Lock)
        {
            if (RotorCache.TryGetValue(s, out var cached)) return cached;
            var built = Separate(s.IsWater ? WaterWheel(s) : Windmill(s));
            RotorCache[s] = built;
            return built;
        }
    }

    // ---------------- Netz ----------------

    /// <summary>
    /// Das Modell an der Y-Z-Ebene gespiegelt: ein Rad oder Rotor, der andersherum läuft, damit Schaufeln und Segel zur Laufrichtung
    /// passen.
    /// </summary>
    public static IReadOnlyList<ModelBox> Mirrored(IReadOnlyList<ModelBox> parts) =>
        [.. parts.Select(p => p with { X0 = -p.X1, X1 = -p.X0, RotY = -p.RotY, RotZ = -p.RotZ, Ox = -p.Ox, Cut0 = -p.Cut0, Cut1 = -p.Cut1 })];

    /// <summary>
    /// Hängt die Quader an <paramref name="m"/> an: Pixel → Blöcke, dazu die Verschiebung (ox, oy, oz) in Blöcken.
    /// Licht gilt für das ganze Modell (das des Blocks selbst).
    /// </summary>
    /// <param name="dir">Wohin das lokale +Z des Modells zeigen soll (Richtungen wie <see cref="PowerNet"/>; 4 = so lassen).</param>
    public static void Emit(MeshData m, IReadOnlyList<ModelBox> parts, float ox, float oy, float oz, float sky, float block, int dir = 4) =>
        Emit(m, parts, ox, oy, oz, (_, _, _, _, _, _) => (sky, block), dir);

    /// <summary>
    /// Licht an einer Ecke (Blöcke, ab der Ecke, an der das Modell steht) einer Fläche mit der Richtung (nx, ny, nz); Himmel und Fackel
    /// 0..1. Feste Modelle im Chunk fragen so je Ecke, damit eine Seite, die vom Licht weg zeigt, nicht das Licht des ganzen Blocks
    /// bekommt (wie bei vollen Blöcken).
    /// </summary>
    public delegate (float Sky, float Block) LightAt(float x, float y, float z, float nx, float ny, float nz);

    /// <summary>Wie oben, aber mit Licht je Ecke (<see cref="LightAt"/>).</summary>
    public static void Emit(MeshData m, IReadOnlyList<ModelBox> parts, float ox, float oy, float oz, LightAt light, int dir = 4)
    {
        foreach (var p in parts)
        {
            if (p.Cross) EmitCross(m, p, ox, oy, oz, light, dir);
            else EmitBox(m, p, ox, oy, oz, light, dir);
        }
    }

    /// <summary>Dreht einen Punkt so, dass lokales +Z in die Richtung <paramref name="dir"/> zeigt.</summary>
    private static (float X, float Y, float Z) Orient(int dir, (float X, float Y, float Z) v) => dir switch
    {
        0 => (v.Z, v.Y, -v.X),
        1 => (-v.Z, v.Y, v.X),
        2 => (v.X, v.Z, -v.Y),
        3 => (v.X, -v.Z, v.Y),
        5 => (-v.X, v.Y, -v.Z),
        // Haftendes: lokales +Y zeigt von seiner Fläche weg (Models.Waterlife.Reefs.cs): Decke, dann die Wände bei −X, +X, −Z, +Z
        ClingDir + 1 => (v.X, -v.Y, -v.Z),
        ClingDir + 2 => (v.Y, -v.X, v.Z),
        ClingDir + 3 => (-v.Y, v.X, v.Z),
        ClingDir + 4 => (v.X, -v.Z, v.Y),
        ClingDir + 5 => (v.X, v.Z, -v.Y),
        _ => v,
    };

    /// <summary>Größte Entfernung eines Punkts von der Z-Achse durch den Ursprung (Blöcke): wie weit ein Rotor reicht.</summary>
    public static float Reach(IReadOnlyList<ModelBox> parts)
    {
        var m = new MeshData();
        Emit(m, parts, 0, 0, 0, 1, 0);
        float max = 0;
        for (int i = 0; i < m.VertexCount; i++)
        {
            float x = m.Positions[i * 3], y = m.Positions[i * 3 + 1];
            max = System.Math.Max(max, System.MathF.Sqrt(x * x + y * y));
        }
        return max;
    }

    /// <summary>Grenzen des Modells in Blöcken (min x, y, z, max x, y, z).</summary>
    public static (float X0, float Y0, float Z0, float X1, float Y1, float Z1) Bounds(IReadOnlyList<ModelBox> parts, int dir = 4)
    {
        var m = new MeshData();
        Emit(m, parts, 0, 0, 0, 1, 0, dir);
        float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
        for (int i = 0; i < m.VertexCount; i++)
        {
            float x = m.Positions[i * 3], y = m.Positions[i * 3 + 1], z = m.Positions[i * 3 + 2];
            x0 = System.Math.Min(x0, x); y0 = System.Math.Min(y0, y); z0 = System.Math.Min(z0, z);
            x1 = System.Math.Max(x1, x); y1 = System.Math.Max(y1, y); z1 = System.Math.Max(z1, z);
        }
        return (x0, y0, z0, x1, y1, z1);
    }

    // Flächen wie in ChunkMesher.AddCuboid: Ecken (0 = min, 1 = max je Achse) gegen den Uhrzeigersinn von außen.
    private static readonly (int Nx, int Ny, int Nz, int[] C)[] Faces =
    [
        (0, 1, 0, [0, 1, 0, 0, 1, 1, 1, 1, 1, 1, 1, 0]),
        (0, -1, 0, [0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 0, 1]),
        (0, 0, -1, [0, 0, 0, 0, 1, 0, 1, 1, 0, 1, 0, 0]),
        (0, 0, 1, [1, 0, 1, 1, 1, 1, 0, 1, 1, 0, 0, 1]),
        (-1, 0, 0, [0, 0, 1, 0, 1, 1, 0, 1, 0, 0, 0, 0]),
        (1, 0, 0, [1, 0, 0, 1, 1, 0, 1, 1, 1, 1, 0, 1]),
    ];

    private static void EmitBox(MeshData m, in ModelBox p, float ox, float oy, float oz, LightAt light, int dir)
    {
        float dx = p.X1 - p.X0, dy = p.Y1 - p.Y0, dz = p.Z1 - p.Z0;
        int longAxis = dx >= dy && dx >= dz ? 0 : dy >= dz ? 1 : 2;
        for (int k = 0; k < Faces.Length; k++)
        {
            if ((p.Hide >> k & 1) != 0) continue;
            var f = Faces[k];
            int faceAxis = f.Nx != 0 ? 0 : f.Ny != 0 ? 1 : 2;
            int tile = faceAxis == 1 && p.TopTile >= 0 ? p.TopTile : faceAxis == longAxis && p.EndTile >= 0 ? p.EndTile : p.Tile;
            var (nx, ny, nz) = p.Facing(f.Nx, f.Ny, f.Nz);
            var n = Orient(dir, Rotate(p, nx, ny, nz, normal: true));
            bool glows = TileGlows(tile); // Glut und Schmelze leuchten selbst: volles Licht, kein Seitenschatten
            float shade = glows ? 1 : Shade(n.X, n.Y, n.Z);
            int b = m.VertexCount;
            for (int c = 0; c < 4; c++)
            {
                float x = f.C[c * 3] == 0 ? p.X0 : p.X1;
                float y = f.C[c * 3 + 1] == 0 ? p.Y0 : p.Y1;
                float z = p.EndAt(f.C[c * 3 + 2] != 0, x, y);
                // Texturkoordinaten in Kacheln (wiederholt sich bei langen Teilen), Seiten mit „oben“ oben
                var (u, v) = FaceUv(p, faceAxis, x, y, z);
                var r = Orient(dir, Rotate(p, x, y, z, normal: false));
                (x, y, z) = (r.X * Px, r.Y * Px, r.Z * Px);
                var (sky, block) = light(x, y, z, n.X, n.Y, n.Z);
                Vertex(m, ox + x, oy + y, oz + z, n, u, v, tile, shade, sky, glows ? 1 : block);
            }
            m.Indices.Add(b); m.Indices.Add(b + 2); m.Indices.Add(b + 1);
            m.Indices.Add(b); m.Indices.Add(b + 3); m.Indices.Add(b + 2);
        }
    }

    /// <summary>Texturkoordinaten eines Punkts auf der Seite quer zur Achse <paramref name="face"/> (0 X, 1 Y, 2 Z), in Kacheln.</summary>
    private static (float U, float V) FaceUv(in ModelBox p, int face, float x, float y, float z)
    {
        float u = face == 0 ? z / 16 : x / 16, v = face == 1 ? z / 16 : 1 - y / 16;
        // Maserung längs: die waagerechte Richtung der Kachel folgt der Achse des Holzes, auch auf Deckeln und an stehenden Balken
        if (p.Grain == ModelBox.TurnedX || p.Grain >= 0 && p.Grain != face && p.Grain == (face == 1 ? 2 : 1)) (u, v) = (v, u);
        return (u * p.Zoom + p.Du, v * p.Zoom + p.Dv + (face == 1 ? 0 : p.SideV));
    }

    private static void EmitCross(MeshData m, in ModelBox p, float ox, float oy, float oz, LightAt light, int dir)
    {
        // beidseitig: Licht in der Mitte des Kastens
        var mid = Orient(dir, Rotate(p, (p.X0 + p.X1) / 2, (p.Y0 + p.Y1) / 2, (p.Z0 + p.Z1) / 2, normal: false));
        var (sky, block) = light(mid.X * Px, mid.Y * Px, mid.Z * Px, 0, 0, 0);
        ReadOnlySpan<(float X0, float Z0, float X1, float Z1)> planes = [(p.X0, p.Z0, p.X1, p.Z1), (p.X0, p.Z1, p.X1, p.Z0)];
        foreach (var (x0, z0, x1, z1) in planes)
        {
            // dünne Halme und Zweige: Licht wie von oben, wie beim gewöhnlichen Gras (sonst ist eine Seite im Gegenlicht fast schwarz)
            (float, float, float) n = (0, 1, 0);
            int b = m.VertexCount;
            ReadOnlySpan<(float X, float Y, float Z, float U, float V)> corners =
                [(x0, p.Y0, z0, 0, 1), (x0, p.Y1, z0, 0, 0), (x1, p.Y1, z1, 1, 0), (x1, p.Y0, z1, 1, 1)];
            foreach (var c in corners)
            {
                var r = Orient(dir, Rotate(p, c.X, c.Y, c.Z, normal: false));
                Vertex(m, ox + r.X * Px, oy + r.Y * Px, oz + r.Z * Px, n, c.U, c.V, p.Tile, 1f, sky, block);
            }
            // beidseitig
            m.Indices.Add(b); m.Indices.Add(b + 2); m.Indices.Add(b + 1);
            m.Indices.Add(b); m.Indices.Add(b + 3); m.Indices.Add(b + 2);
            m.Indices.Add(b); m.Indices.Add(b + 1); m.Indices.Add(b + 2);
            m.Indices.Add(b); m.Indices.Add(b + 2); m.Indices.Add(b + 3);
        }
    }

    /// <summary>Punkt (oder Richtung) erst um X, dann Y, dann Z um den Drehpunkt drehen.</summary>
    private static (float X, float Y, float Z) Rotate(in ModelBox p, float x, float y, float z, bool normal)
    {
        if (!normal) { x -= p.Ox; y -= p.Oy; z -= p.Oz; }
        if (p.RotX != 0)
        {
            var (s, c) = SinCos(p.RotX);
            (y, z) = (y * c - z * s, y * s + z * c);
        }
        if (p.RotY != 0)
        {
            var (s, c) = SinCos(p.RotY);
            (x, z) = (x * c + z * s, -x * s + z * c);
        }
        if (p.RotZ != 0)
        {
            var (s, c) = SinCos(p.RotZ);
            (x, y) = (x * c - y * s, x * s + y * c);
        }
        if (normal)
        {
            float len = System.MathF.Sqrt(x * x + y * y + z * z);
            return len > 0 ? (x / len, y / len, z / len) : (0, 1, 0);
        }
        return (x + p.Ox, y + p.Oy, z + p.Oz);
    }

    private static (float S, float C) SinCos(float degrees)
    {
        float r = degrees * System.MathF.PI / 180;
        return (System.MathF.Sin(r), System.MathF.Cos(r));
    }

    /// <summary>Helligkeit der Seite nach ihrer Richtung, wie bei Blöcken (oben 1, unten 0,55, X 0,8, Z 0,7).</summary>
    private static float Shade(float nx, float ny, float nz) =>
        nx * nx * 0.8f + nz * nz * 0.7f + ny * ny * (ny >= 0 ? 1f : 0.55f);

    private static void Vertex(MeshData m, float x, float y, float z, (float X, float Y, float Z) n, float u, float v, int tile, float shade,
        float sky, float block)
    {
        m.Positions.Add(x); m.Positions.Add(y); m.Positions.Add(z);
        m.Normals.Add(n.X); m.Normals.Add(n.Y); m.Normals.Add(n.Z);
        m.Uvs.Add(u); m.Uvs.Add(v);
        m.Layers.Add(tile);
        m.Tints.Add(0);
        m.Shades.Add(shade);
        m.SkyLight.Add(sky);
        m.BlockLight.Add(block);
    }
}
