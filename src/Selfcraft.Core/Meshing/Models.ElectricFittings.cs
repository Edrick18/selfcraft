using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Schalter, Akku, elektrische Lampen und die Formen ihrer Gegenstände. Wandteile werden mit der Wand im Norden (z = 0) gebaut und dann
/// gedreht. Glas, Schirm und Ladelampen haben je eine eigene leuchtende Kachel (<see cref="ElectricLineGlows"/>): Sie sind hell wie Glut,
/// auch wo kein Licht hinfällt, brauchen keine bewegte Flamme und stehen still.
/// </summary>
public static partial class Models
{
    /// <summary>Leuchtet diese Kachel von Lampen und Akku selbst (für <see cref="TileGlows"/>)?</summary>
    private static bool ElectricLineGlows(int tile) => tile == Electrics.TileGlassOn || tile == Electrics.TileShadeOn || tile == Electrics.TileCellOn;

    private static IReadOnlyList<ModelBox> ElectricLine(ushort id) => Electrics.PartOf(id) switch
    {
        ElectricPart.Cable => CableShape(id),
        ElectricPart.Duct => DuctShape(),
        ElectricPart.Switch => TurnTilted(Facings.Of(id), SwitchShape(Electrics.IsOn(id) ? 0 : SwitchTilt)),
        ElectricPart.Battery => BatteryShape(id - BlockIds.Battery),
        _ => ElectricLampShape(id),
    };

    /// <summary>Wie <see cref="TurnBoxes"/>, aber um X gekippte Teile (Hebel) kippen nach dem Drehen um die passende Achse.</summary>
    private static ModelBox[] TurnTilted(int facing, IReadOnlyList<ModelBox> parts) => [.. TurnBoxes(facing, parts).Select(p => (facing & 3) switch
    {
        1 => p with { RotX = 0, RotZ = p.RotX },
        2 => p with { RotX = -p.RotX },
        3 => p with { RotX = 0, RotZ = -p.RotX },
        _ => p,
    })];

    /// <summary>Rundes Stück um eine senkrechte Achse: ein Quader und sein um 45° gedrehter Zwilling; <paramref name="r"/> ist der Halbmesser.</summary>
    private static void Round(List<ModelBox> list, float x, float z, float r, float y0, float y1, int tile, int top = -1)
    {
        float h = r * 0.88f;
        list.Add(new(x - h, y0, z - h, x + h, y1, z + h, tile, TopTile: top));
        list.Add(new(x - h, y0 + 0.05f, z - h, x + h, y1 - 0.05f, z + h, tile, RotY: 45, Ox: x, Oy: 0, Oz: z, TopTile: top));
    }

    // ---------------- Schalter ----------------

    /// <summary>
    /// Messerschalter: zwei Kupfermesser mit einem schwarzen Griff quer darüber, unten im Gelenk, oben in Klemmen. An liegen sie flach in
    /// den Klemmen, aus stehen sie weit von der Wand ab; das sieht man auch von der Seite.
    /// </summary>
    private static List<ModelBox> SwitchShape(float tilt)
    {
        int wood = Electrics.TileBatteryCase, ceramic = Electrics.TileCeramic, brass = Electrics.TileBrass, copper = Electrics.TileCopperWire, black = Electrics.TileSheath;
        var list = new List<ModelBox>
        {
            new(4, 2.5f, 0, 12, 13.5f, 0.9f, wood),
            new(4.8f, 3.3f, 0.9f, 11.2f, 12.7f, 1.6f, ceramic),
        };
        const float hy = 5.2f, hz = 2.9f; // Gelenk
        foreach (float x in new[] { 6.2f, 9.8f })
        {
            list.Add(new(x - 0.9f, 4.2f, 1.6f, x + 0.9f, 6.2f, 2.3f, brass));        // Gelenk: Fuß und Backen
            list.Add(new(x - 0.8f, 4.5f, 2.3f, x - 0.35f, 5.9f, 3.7f, brass));
            list.Add(new(x + 0.35f, 4.5f, 2.3f, x + 0.8f, 5.9f, 3.7f, brass));
            list.Add(new(x - 0.9f, 9.6f, 1.6f, x + 0.9f, 11.4f, 2.3f, brass));       // Klemme
            list.Add(new(x - 0.8f, 9.9f, 2.3f, x - 0.35f, 11.1f, 3.7f, brass));
            list.Add(new(x + 0.35f, 9.9f, 2.3f, x + 0.8f, 11.1f, 3.7f, brass));
            list.Add(new(x - 0.3f, 4.7f, 2.4f, x + 0.3f, 12, 3.4f, copper, RotX: tilt, Ox: 8, Oy: hy, Oz: hz)); // Messer
        }
        list.Add(new(5.4f, 11.7f, 2.2f, 10.6f, 12.9f, 3.6f, black, RotX: tilt, Ox: 8, Oy: hy, Oz: hz));          // Steg
        list.Add(new(7.3f, 12.9f, 2.3f, 8.7f, 15.2f, 3.5f, black, RotX: tilt, Ox: 8, Oy: hy, Oz: hz));           // Griff
        return list;
    }

    /// <summary>So weit steht der offene Hebel von der Wand ab (Grad).</summary>
    private const float SwitchTilt = 62;

    // ---------------- Durchführung ----------------

    /// <summary>Durchführung als Symbol: der Mauerblock mit Hülsen und einem Stück Kabel darin (in der Welt ist sie ein voller Block).</summary>
    private static List<ModelBox> DuctShape()
    {
        var list = new List<ModelBox> { new(1.5f, 1.5f, 1.5f, 14.5f, 14.5f, 14.5f, Electrics.TileDuctBrick) };
        foreach (int side in new[] { 0, 2, 4 })
        {
            list.Add(LineStud(side, 3.2f, 0.4f, 1.5f, Electrics.TileCeramic));
            list.Add(LineStud(side, 1.4f, 0, 0.4f, Electrics.TileSheath));
        }
        return list;
    }

    // ---------------- Akku ----------------

    /// <summary>Stellen der vier Ladelampen längs jeder Seite, von links nach rechts gesehen.</summary>
    private static readonly float[] BatteryLamps = [3.9f, 6.6f, 9.4f, 12.1f];

    /// <summary>
    /// Akku: ein offenes Gestell aus Holz, darin abwechselnd Kupfer- und Zinnplatten, auf dem Deckel zwei Schienen mit Polen und ein
    /// Klemmblock, auf dem ein Kabel liegen kann. Auf jeder der vier Seiten sitzt oben eine Leiste mit vier Lampen; <paramref name="level"/> davon
    /// brennen, von links gezählt.
    /// </summary>
    private static List<ModelBox> BatteryShape(int level)
    {
        int wood = Electrics.TileBatteryCase, brass = Electrics.TileBrass, dark = Electrics.TileSheath, copper = Items.ToolMaterials.SurfaceTile(Items.Metal.Copper), tin = World.TorchHolders.TileTin; // Zinn ist kein Werkzeugmaterial, SurfaceTile kennt es nicht
        var list = new List<ModelBox>
        {
            new(0, 0, 0, 16, 2.4f, 16, wood),
            new(1.6f, 2.4f, 1.6f, 14.4f, 12.6f, 14.4f, dark), // das Dunkel zwischen den Platten
        };
        foreach (float x in new[] { 0f, 13.8f })
        foreach (float z in new[] { 0f, 13.8f })
            list.Add(new(x, 2.4f, z, x + 2.2f, 13.8f, z + 2.2f, wood));
        for (int k = 0; k < 7; k++)
        {
            float x = 2.4f + k * 1.7f;
            list.Add(new(x, 2.4f, 1, x + 1, 12.6f, 15, k % 2 == 0 ? copper : tin));
        }
        foreach (float x in new[] { 1f, 14.4f }) list.Add(new(x, 2.4f, 2.2f, x + 0.6f, 12.6f, 13.8f, x < 8 ? copper : tin)); // Endplatten
        for (int f = 0; f < 4; f++)
        {
            List<ModelBox> side = [new(2.2f, 9.8f, 0.5f, 13.8f, 13.8f, 1.6f, wood), new(2.7f, 10.3f, 0.35f, 13.3f, 13.3f, 0.9f, dark)];
            for (int k = 0; k < 4; k++)
            {
                // von außen gesehen liegt links dort, wo x groß ist
                float x = 16 - BatteryLamps[k];
                bool lit = k < level;
                side.Add(new(x - 1.15f, 10.65f, 0.2f, x + 1.15f, 12.95f, 0.6f, brass));
                side.Add(new(x - 0.85f, 10.95f, 0, x + 0.85f, 12.65f, 0.5f, lit ? Electrics.TileCellOn : Electrics.TileCellOff));
            }
            list.AddRange(TurnBoxes(f, side));
        }
        list.Add(new(0, 13.8f, 0, 16, 14.8f, 16, wood));
        list.Add(new(1.6f, 14.8f, 2.4f, 14.4f, 15.2f, 4.2f, copper));
        list.Add(new(1.6f, 14.8f, 11.8f, 14.4f, 15.2f, 13.6f, tin));
        list.Add(new(3, 15.2f, 2.2f, 5.2f, 16, 4.4f, copper));
        list.Add(new(10.8f, 15.2f, 11.6f, 13, 16, 13.8f, tin));
        list.Add(new(5.4f, 14.8f, 5.6f, 10.6f, 16, 10.4f, dark));
        return list;
    }

    // ---------------- Lampen ----------------

    /// <summary>
    /// Glaskolben mit der Fassung nach oben (<paramref name="up"/>) oder unten: Messinghülse, Hals, Bauch und Kuppe.
    /// <paramref name="y"/> ist das Ende der Hülse, <paramref name="s"/> die Größe (1: Bauch 2,3 Pixel Halbmesser, 6,6 lang).
    /// </summary>
    private static void Bulb(List<ModelBox> list, float x, float z, float y, bool up, bool on, float s = 1)
    {
        int glass = on ? Electrics.TileGlassOn : Electrics.TileGlassOff;
        int sign = up ? -1 : 1;
        void Part(float r, float from, float to, int tile)
        {
            float a = y + sign * from * s, b = y + sign * to * s;
            Round(list, x, z, r * s, MathF.Min(a, b), MathF.Max(a, b), tile);
        }
        Part(1.15f, 0, 1.1f, Electrics.TileBrass);
        Part(1.3f, 1.1f, 2.2f, glass);
        Part(2.3f, 2.2f, 5.2f, glass);
        Part(1.5f, 5.2f, 6.3f, glass);
    }

    private static IReadOnlyList<ModelBox> ElectricLampShape(ushort id)
    {
        var kind = ElectricLamps.Of(id)!;
        var (mount, facing, top) = ElectricLamps.Placement(id);
        bool on = ElectricLamps.IsOn(id);
        int brass = Electrics.TileBrass, ceramic = Electrics.TileCeramic, cloth = Electrics.TileCloth, iron = BlockRegistry.TileAnvilSide;
        var list = new List<ModelBox>();
        switch (kind.Key, mount)
        {
            case ("bulb_lamp", Mount.Floor):
                Round(list, 8, 8, 3, 0, 0.9f, Electrics.TileBatteryCase);
                Round(list, 8, 8, 2, 0.9f, 3, ceramic);
                Bulb(list, 8, 8, 3, up: false, on, 1.1f);
                break;

            case ("bulb_lamp", Mount.Wall):
                list.Add(new(5.2f, 5.2f, 0, 10.8f, 10.8f, 0.9f, Electrics.TileBatteryCase));
                list.Add(new(6, 6, 0.9f, 10, 10, 1.7f, ceramic));
                list.Add(new(7.5f, 7.5f, 1.7f, 8.5f, 8.5f, 4.2f, brass));       // Arm nach vorn, dann hinauf und in die Fassung
                list.Add(new(7.5f, 7.5f, 4.2f, 8.5f, 11.4f, 5.2f, brass));
                list.Add(new(7.5f, 11.4f, 4.2f, 8.5f, 12.4f, 6.6f, brass));
                Round(list, 8, 6.6f, 1.6f, 9.9f, 11.9f, ceramic);
                Bulb(list, 8, 6.6f, 9.9f, up: true, on);
                break;

            case ("bulb_lamp", _):
                Round(list, 8, 8, 2.8f, 14.8f, 16, ceramic);
                list.Add(new(7.5f, 11.6f, 7.5f, 8.5f, 14.8f, 8.5f, cloth));
                Round(list, 8, 8, 1.6f, 9.6f, 11.6f, ceramic);
                Bulb(list, 8, 8, 9.6f, up: true, on, 1.1f);
                break;

            case ("pendant_lamp", _):
                Round(list, 8, 8, 2.4f, 15, 16, brass);
                list.Add(new(7.55f, 9.4f, 7.55f, 8.45f, 15, 8.45f, brass));
                Round(list, 8, 8, 1.7f, 7.8f, 9.4f, brass);
                Round(list, 8, 8, 0.9f, 6.8f, 7.8f, brass);
                for (int k = 0; k < 3; k++)
                {
                    float turn = k * 120;
                    var arm = new List<ModelBox>
                    {
                        new(9, 8.2f, 7.6f, 13, 9, 8.4f, brass),
                        new(12.2f, 6.4f, 7.2f, 13.8f, 8.2f, 8.8f, brass),
                        new(10.6f, 5.8f, 5.6f, 15.4f, 6.4f, 10.4f, brass), // Schirmchen über jedem Kolben
                        new(11.5f, 6.4f, 6.5f, 14.5f, 7, 9.5f, brass),
                    };
                    int glass = on ? Electrics.TileGlassOn : Electrics.TileGlassOff;
                    arm.Add(new(12.1f, 5, 7.1f, 13.9f, 5.8f, 8.9f, glass));
                    arm.Add(new(11.4f, 2.9f, 6.4f, 14.6f, 5, 9.6f, glass));
                    arm.Add(new(12, 2.2f, 7, 14, 2.9f, 9, glass));
                    list.AddRange(arm.Select(b => b with { X0 = b.X0 - 0.4f, X1 = b.X1 - 0.4f, RotY = turn, Ox = 8, Oy = 0, Oz = 8 }));
                }
                break;

            case ("floor_lamp", _):
                Round(list, 8, 8, 3.4f, 0, 0.9f, iron);
                Round(list, 8, 8, 1.4f, 0.9f, 1.7f, iron);
                list.Add(new(7.5f, 1.7f, 7.5f, 8.5f, 8.6f, 8.5f, iron));
                Round(list, 8, 8, 0.95f, 5, 5.7f, brass);
                Round(list, 8, 8, 1.4f, 6.9f, 8, on ? Electrics.TileGlassOn : Electrics.TileGlassOff); // der Kolben schaut unten hervor
                {
                    int shade = on ? Electrics.TileShadeOn : Electrics.TileShade;
                    for (int k = 0; k < 4; k++) OvenOctagon(list, 6.1f - k * 0.75f, 1.8f - k * 0.2f, 8 + k * 1.8f, 9.8f + k * 1.8f, shade);
                }
                Round(list, 8, 8, 0.8f, 15.2f, 16, brass);
                break;

            case ("yard_lamp", _) when !top:
                Round(list, 8, 8, 3.2f, 0, 1.6f, iron);
                Round(list, 8, 8, 2.1f, 1.6f, 3.4f, iron);
                list.Add(new(7, 3.4f, 7, 9, 16, 9, iron));
                Round(list, 8, 8, 1.7f, 9.4f, 10.4f, iron);
                break;

            default: // Kopf der Hoflampe: ein Querarm mit zwei hängenden Schirmen
                list.Add(new(7, 0, 7, 9, 12.4f, 9, iron));
                Round(list, 8, 8, 1.8f, 12.4f, 13.4f, iron);
                Round(list, 8, 8, 0.9f, 13.4f, 15, brass);
                list.Add(new(2.7f, 10.2f, 7.4f, 13.3f, 11.4f, 8.6f, iron));
                foreach (float x in new[] { 3.4f, 12.6f })
                {
                    Round(list, x, 8, 0.9f, 8.9f, 10.2f, brass);
                    Round(list, x, 8, 1.9f, 7.9f, 8.9f, iron);
                    Round(list, x, 8, 2.7f, 6.9f, 7.9f, iron);
                    Bulb(list, x, 8, 7.4f, up: true, on, 0.78f);
                }
                foreach (int s in new[] { -1, 1 }) // schräge Streben vom Mast zum Arm
                    list.Add(new(8 + s * 2.6f - 0.4f, 6.8f, 7.6f, 8 + s * 2.6f + 0.4f, 10.9f, 8.4f, iron, RotZ: -s * 45, Ox: 8 + s * 2.6f, Oy: 8.8f, Oz: 8));
                break;
        }
        return mount == Mount.Wall ? TurnBoxes(facing, list) : list;
    }

    // ---------------- Symbole und Gegenstände ----------------

    /// <summary>
    /// Modell für das Symbol, wo es vom Block abweicht: Kabel als Bund, die Lampen leuchtend (so erkennt man sie auf dem kleinen Bild) und die
    /// Hoflampe mit Mast und Kopf. Null: wie in der Welt.
    /// </summary>
    private static IReadOnlyList<ModelBox>? ElectricLineIcon(ushort id) => Electrics.PartOf(id) switch
    {
        ElectricPart.Cable => Separate(CoilShape(Cables.Of(id).Index)),
        ElectricPart.Lamp => Separate(ElectricLampWhole(id, on: true)),
        ElectricPart.Switch => Separate(SwitchShape(38)), // halb offen: so sieht man Griff und Klemmen
        ElectricPart.Pole => Separate(PoleWhole()),
        ElectricPart.Battery => Separate(BatteryShape(2)), // zwei Lampen hell, zwei dunkel
        _ => null,
    };

    /// <summary>
    /// Form in der Hand und am Boden, wo sie nicht der Block selbst ist: Kabel als Bund, Lampen aus und in die Mitte gerückt, schmale
    /// vergrößert. Null: die Form des Blocks.
    /// </summary>
    private static IReadOnlyList<ModelBox>? ElectricLineItem(ushort id) => Electrics.PartOf(id) switch
    {
        ElectricPart.Cable => FitItem(CoilShape(Cables.Of(id).Index), 1),
        ElectricPart.Lamp => FitItem(ElectricLampWhole(id, on: false), 1.5f),
        ElectricPart.Switch => FitItem(SwitchShape(38), 1.4f),
        ElectricPart.Pole => FitItem(PoleWhole(), 1),
        ElectricPart.Insulator => FitItem(InsulatorShape(3), 1.25f),
        ElectricPart.Duct => Electric(id), // mit dem Kabel darin
        _ => null,
    };

    /// <summary>Die ganze Lampe im Maß eines Blocks; die Hoflampe aus Fuß und Kopf mit verkürztem Mast, sonst wäre sie als Ware ein dünner Strich.</summary>
    private static List<ModelBox> ElectricLampWhole(ushort id, bool on)
    {
        var kind = ElectricLamps.Of(id)!;
        ushort first = ElectricLamps.With(kind.First, on);
        if (!kind.Tall) return [.. ElectricLampShape(first)];
        const float foot = 6, scale = 16 / (foot + 15);
        static ModelBox Small(ModelBox b, float lift) => b with
        {
            X0 = 8 + (b.X0 - 8) * scale, X1 = 8 + (b.X1 - 8) * scale, Y0 = (b.Y0 + lift) * scale, Y1 = (b.Y1 + lift) * scale, Z0 = 8 + (b.Z0 - 8) * scale, Z1 = 8 + (b.Z1 - 8) * scale,
            Ox = 8 + (b.Ox - 8) * scale, Oy = (b.Oy + lift) * scale, Oz = 8 + (b.Oz - 8) * scale,
        };
        return [.. ElectricLampShape(first).Where(b => b.Y0 < foot).Select(b => Small(b with { Y1 = MathF.Min(b.Y1, foot) }, 0)),
            .. ElectricLampShape(ElectricLamps.Make(kind, Mount.Floor, top: true, on: on)).Select(b => Small(b, foot))];
    }

    /// <summary>In die Mitte des Würfels gerückt und bis zum Rand vergrößert, höchstens um <paramref name="most"/>.</summary>
    private static IReadOnlyList<ModelBox> FitItem(IReadOnlyList<ModelBox> boxes, float most)
    {
        var b = Bounds(boxes);
        float scale = MathF.Min(most, 15.4f / 16 / MathF.Max(b.X1 - b.X0, MathF.Max(b.Y1 - b.Y0, b.Z1 - b.Z0)));
        float cx = (b.X0 + b.X1) * 8, cy = (b.Y0 + b.Y1) * 8, cz = (b.Z0 + b.Z1) * 8;
        return Separate([.. boxes.Select(p => p with
        {
            X0 = 8 + (p.X0 - cx) * scale, X1 = 8 + (p.X1 - cx) * scale, Y0 = 8 + (p.Y0 - cy) * scale, Y1 = 8 + (p.Y1 - cy) * scale,
            Z0 = 8 + (p.Z0 - cz) * scale, Z1 = 8 + (p.Z1 - cz) * scale,
            Ox = 8 + (p.Ox - cx) * scale, Oy = 8 + (p.Oy - cy) * scale, Oz = 8 + (p.Oz - cz) * scale,
        })]);
    }

    /// <summary>
    /// Kabel als Ware: der Kupferdraht ein offener Ring aus dünnen Windungen, das isolierte Kabel ein dicker Bund mit Riemen, das
    /// Starkstromkabel auf einer Holztrommel.
    /// </summary>
    private static List<ModelBox> CoilShape(int kind)
    {
        var list = new List<ModelBox>();
        // Ring um eine Achse durch die Mitte: n gerade Stücke, jedes um seine Mitte gedreht
        void Ring(float r, float z, float half, int tile, int n, float turn = 0, bool lying = false)
        {
            float len = r * MathF.Tan(MathF.PI / n) + half * 0.45f;
            for (int k = 0; k < n; k++)
                list.Add(lying
                    ? new(8 - len, z - half, 8 + r - half, 8 + len, z + half, 8 + r + half, tile, RotY: turn + k * 360f / n, Ox: 8, Oy: z, Oz: 8)
                    : new(8 - len, 8 + r - half, z - half, 8 + len, 8 + r + half, z + half, tile, RotZ: turn + k * 360f / n, Ox: 8, Oy: 8, Oz: z));
        }
        switch (kind)
        {
            case 3: return SuperCoil();
            case 0:
            {
                int wire = Electrics.TileCopperWire;
                Ring(5.9f, 6.6f, 0.55f, wire, 12);
                Ring(6.5f, 8, 0.55f, wire, 12, 9);
                Ring(5.5f, 8.2f, 0.55f, wire, 12, 17);
                Ring(6, 9.5f, 0.55f, wire, 12, 4);
                foreach (float turn in new[] { 40f, 160f, 280f }) // Wickel, die den Ring halten
                    list.Add(new(7.3f, 12.5f, 5.7f, 8.7f, 15.5f, 10.3f, wire, RotZ: turn, Ox: 8, Oy: 8, Oz: 8));
                list.Add(new(11.6f, 1.2f, 9.2f, 15.4f, 2.2f, 10.2f, wire, RotZ: 24, Ox: 11.6f, Oy: 1.7f, Oz: 9.7f)); // loses Ende
                break;
            }
            case 1:
            {
                int cloth = Electrics.TileCloth;
                Ring(5.3f, 3.4f, 1.4f, cloth, 8, lying: true);
                Ring(5.1f, 6.2f, 1.4f, cloth, 8, 8, lying: true);
                Ring(5.3f, 9, 1.4f, cloth, 8, 15, lying: true);
                foreach (float turn in new[] { 45f, 165f, 285f }) // Riemen um den Bund
                    list.Add(new(7, 1.8f, 11.5f, 9, 10.7f, 15, Electrics.TileSheath, RotY: turn, Ox: 8, Oy: 8, Oz: 8));
                list.Add(new(8, 10.4f, 11.8f, 13.6f, 12.4f, 13.8f, cloth, RotY: 20, Ox: 8, Oy: 11, Oz: 12.8f)); // loses Ende mit blankem Kern
                list.Add(new(13.6f, 10.9f, 12.3f, 15.4f, 11.9f, 13.3f, Electrics.TileCopperWire, RotY: 20, Ox: 8, Oy: 11, Oz: 12.8f));
                break;
            }
            default:
            {
                int wood = Electrics.TileBatteryCase, black = Electrics.TileSheath;
                foreach (float z in new[] { 2.6f, 12f }) // die Scheiben der Trommel, davor die Eisenbuchse
                {
                    for (int k = 0; k < 4; k++) list.Add(new(8 - 7.2f, 8 - 3, z, 8 + 7.2f, 8 + 3, z + 1.4f, wood, RotZ: k * 45, Ox: 8, Oy: 8, Oz: 8));
                    list.Add(new(6.3f, 6.3f, z - 0.3f, 9.7f, 9.7f, z + 1.7f, LineIron));
                    list.Add(new(7.2f, 7.2f, z - 0.4f, 8.8f, 8.8f, z + 1.8f, black));
                }
                foreach (var (z, r) in new[] { (5.4f, 4.2f), (8f, 4.4f), (10.6f, 4.2f) }) Ring(r, z, 1.4f, black, 8, z * 9);
                list.Add(new(8, 1, 7, 14.8f, 3.4f, 9.4f, black));
                list.Add(new(14.8f, 1.5f, 7.5f, 16.2f, 2.9f, 8.9f, Electrics.TileCopperWire));
                break;
            }
        }
        return list;
    }
}
