using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Werkzeuge als richtige Körper mit Stiel und Kopf statt ausgestanzter Bilder. Gebaut wird aufrecht (Stiel entlang +Y, Schneide
/// nach +X, Pixel um die Mitte), dann um <see cref="ToolTurn"/> gedreht: Stiel unten links, Kopf oben rechts wie im
/// Inventarbild. So passen die Formen in die Hand, zu den Mitspielern und auf den Boden.
/// </summary>
public static partial class Models
{
    /// <summary>Wo die Faust den Stiel umfasst (Pixel entlang des aufrechten Stiels).</summary>
    public const float ToolGrip = -7;

    /// <summary>Drehung aus der aufrechten Lage in die Lage des Bildes (Grad um Z).</summary>
    public const float ToolTurn = -45;

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>?> ToolCache = new();

    /// <summary>Die Form eines Werkzeugs, oder null, wenn der Gegenstand keins mit eigener Form ist.</summary>
    public static IReadOnlyList<ModelBox>? Tool(ushort itemId)
    {
        lock (Lock)
        {
            if (ToolCache.TryGetValue(itemId, out var cached)) return cached;
            var built = BuildTool(itemId) is { } upright ? (GunState.Has(itemId) ? SeparateThin(upright) : Separate(upright)).Select(b => b.Spun(ToolTurn)).ToList() : null;
            return ToolCache[itemId] = built;
        }
    }

    /// <summary>
    /// Stabförmiges fasst man an einem Ende, das andere zeigt nach vorn (statt quer vor der Faust): so viele Grad liegt seine Längsachse in der Form über der X-Achse.
    /// Null bei allem anderen.
    /// </summary>
    public static float? RodSlant(ushort id) => id switch
    {
        ItemIds.Stick => 32,
        ItemIds.Bone => 34,
        ItemIds.BowStave => 0,
        Content.SteelIds.Rabble => 88, // senkrecht geformt
        ItemIds.CrossbowTiller or ItemIds.ShapedStave or ItemIds.SeasonedStave or ItemIds.GreenFlatStave or ItemIds.FlatStave or ItemIds.GreenLongStave or ItemIds.LongStave
            or ItemIds.GluedLimbs or ItemIds.CuredLimbs => -ToolTurn,
        _ => Hunting.IsArrow(id) || Hunting.IsBolt(id) ? -ToolTurn : null,
    };

    /// <summary>Wie weit die Spitze eines Geschosses in der aufrechten Lage vom Mittelpunkt entfernt ist (Pixel), oder 0.</summary>
    public static float TipOf(ushort itemId) => itemId == ItemIds.Thorn ? ThornTip : Hunting.IsArrow(itemId) ? 8 : Hunting.IsBolt(itemId) ? 6 : Hunting.IsSpear(itemId) ? 11.5f
        : itemId == ItemIds.Harpoon ? 10 : itemId == ItemIds.SleepDart ? 6.5f : 0; // Ausrüstung

    /// <summary>Pfeil, Bolzen oder Speer im Flug: aufrecht (Schaft entlang +Y), mit der Spitze im Ursprung.</summary>
    public static MeshData Projectile(ushort itemId, byte look = 0)
    {
        var m = new MeshData();
        if ((Calibers.Of(itemId) is { } ball ? FlyingBall(ball) : BuildTool(itemId, look)) is not { } upright) return m;
        Emit(m, Separate(upright), 0, -TipOf(itemId) / 16f, 0, 1, 0);
        return m;
    }

    /// <summary>Der Kopf allein: das Werkzeug ohne Stiel und Bindung, um die Mitte.</summary>
    private static List<ModelBox>? HeadOnly(List<ModelBox>? tool)
    {
        // Ohne Stiel und Griff; Knauf und Schuh sitzen am Stielende (unter dem Griffpunkt) und fallen mit weg
        var head = tool?.Where(b => b.Tile != BlockRegistry.TileToolWood && b.Tile != BlockRegistry.TileToolBone && b.Tile != BlockRegistry.TileToolLeather
            && b.Y1 > ToolGrip).ToList();
        if (head is not { Count: > 0 }) return tool;
        // Schnur bleibt nur, wo sie um den Kopf selbst liegt (Vorschlaghammer), nicht als Wicklung darunter
        var iron = head.Where(b => b.Tile != BlockRegistry.TileToolCord).ToList();
        float left = iron.Min(b => b.X0), right = iron.Max(b => b.X1), low = iron.Min(b => b.Y0), high = iron.Max(b => b.Y1);
        head = head.Where(b => b.Tile != BlockRegistry.TileToolCord || b.X0 >= left && b.X1 <= right && b.Y0 >= low && b.Y1 <= high).ToList();
        float x = (head.Min(b => b.X0) + head.Max(b => b.X1)) / 2, y = (head.Min(b => b.Y0) + head.Max(b => b.Y1)) / 2;
        return [.. head.Select(b => b with { X0 = b.X0 - x, X1 = b.X1 - x, Y0 = b.Y0 - y, Y1 = b.Y1 - y, Ox = b.Ox - x, Oy = b.Oy - y })];
    }

    /// <param name="tempered">Angelassen: Schneide, Spitze oder Bahn strohgelb mit blassblauem Saum (Models.Quench.cs).</param>
    private static List<ModelBox>? BuildTool(ushort itemId, bool tempered = false)
    {
        if (Content.ToolHeads.ToolOf(itemId) is var whole and not 0) return HeadOnly(BuildTool(whole, tempered)); // Werkzeugkopf
        if (itemId == ItemIds.ButterflyNet) // Paket Wildlife: Kescher (Models.Butterflies.cs)
            return ButterflyNetBody(Content.ContentPacks.Of(Content.ContentId.Wildlife).FirstTile + Entities.Butterflies.All.Length);
        if (Content.LateIds.IsWeapon(itemId)) return LateTool(itemId) is { } late ? [.. SeparateThin(late)] : null; // Content/Late
        if (PackTool(itemId, tempered) is { } packed) return packed; // Paket Tools: Schere, Schraubenschlüssel, Grunzstock
        if (PoleShape(itemId) is { } pole) return pole; // Paket Modes: Fluchtstab
        if (CrowbarBody(itemId, tempered) is { } bar) return bar; // Brechstange (Models.Meadow.cs)
        if (WritingTool(itemId) is { } sieve) return sieve; // Paket Writing: Sieb
        if (Content.OreIds.PickMetal(itemId) is { } own) return OrePickTool(own); // Paket Ores (Content/Ores/Models.Ores.cs)
        if (Hunting.LauncherOf(itemId) is { } launcher) return LauncherShape(launcher, 0, false);
        if (BenchToolBody(itemId) is { } benchTool) return benchTool; // Löffelbohrer und Feile (Models.WeaponBench.cs)
        if (itemId == Content.WeatherPack.Shovel) return SnowShovelShape(); // Paket Weather (Models.Snow.cs)
        if (itemId == Content.SkyIds.Broom) return BroomShape(); // ebenso (Models.Himmel.cs)
        if (Calibers.Of(itemId) is not null) return null; // Kugel und Schrot sind kein Werkzeug
        if (ElectricItems.IsPowered(itemId) && Modern.GroupOf(itemId) is null) return BuildPowered(itemId); // Bohrhammer, Kettensäge (Models.PowerTools.cs)
        if (Hunting.ProjectileOf(itemId) is { } projectile)
        {
            if (itemId == ItemIds.Thorn) return ThornShape(); // Models.Monsters.cs
            if (projectile.Kind is Hunting.AmmoKind.Arrow or Hunting.AmmoKind.Broadhead) return Arrow(projectile);
            if (projectile.Kind == Hunting.AmmoKind.Bolt) return Bolt(projectile);
            if (projectile.Kind == Hunting.AmmoKind.Javelin) return Javelin(projectile, tempered);
            if (projectile.Kind == Hunting.AmmoKind.Harpoon) return HarpoonShape(0);
            if (projectile.Kind == Hunting.AmmoKind.Dart) return DartShape();
        }
        if (HammerBody(itemId, tempered) is { } geologist) return geologist; // Geologenhammer (Models.Prospect.Hammer.cs)
        if (RammerBody(itemId) is { } rammer) return rammer; // Holzstampfer (Models.Earthen.cs)
        if (SawBody(itemId, tempered) is { } saw) return saw; // Handsäge (Models.Boards.cs)
        if (!ItemRegistry.Exists(itemId) || ItemRegistry.Tool(itemId) is not { } tool) return null;
        string key = ItemRegistry.Get(itemId).Key;
        int grip = key.EndsWith("_bone") ? BlockRegistry.TileToolBone : BlockRegistry.TileToolWood;
        int cord = BlockRegistry.TileToolCord;
        var made = ToolMaterials.Of(itemId); // aus einem Werkzeugmaterial: dessen Flächen
        var early = StoneAgeMaterials.StuffOf(itemId); // aus einem Werkstoff der Steinzeit
        int head = made is { } from ? ToolMaterials.SurfaceTile(from.Metal)
            : early is { } old ? StoneAgeMaterials.SurfaceTile(old)
            : key.Split('_')[0] is "crank" or "breast" ? BlockRegistry.TileToolMetal0 + 2 // Mechanik: Eisen
            : -1;
        if (tool.Kind == ToolKind.FireStarter) head = BlockRegistry.TileToolWood;
        if (tool.Kind == ToolKind.Needle) head = BlockRegistry.TileToolBone; // Nähzeug: eine Knochennadel
        if (head < 0) return null; // Gussformen und Waschpfanne bleiben Bilder
        bool stone = early is { } rock && rock is not (StoneAgeStuff.Wood or StoneAgeStuff.Bone);
        // Schneiden, Spitzen und Schlagflächen heller als der Körper: so liest man die Form
        int edge = made is { } of ? ToolMaterials.EdgeTile(of.Metal)
            : early is { } soft ? StoneAgeMaterials.EdgeTile(soft)
            : BlockRegistry.TileToolEdge0 + 4;
        int leather = BlockRegistry.TileToolLeather;

        var list = new List<ModelBox>();
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));

        // Geschmiedetes formt jedes Material in seinem eigenen Stil (Models.Smithed)
        if (made is { } metal && SmithedBody(tool, ToolMaterials.Get(metal.Metal).Style, head, edge, grip,
                tempered ? HardTile(metal.Metal, 2) : edge, tempered ? HardTile(metal.Metal, 3) : -1) is { } smithed) return smithed;

        // Steinköpfe haben eigene Umrisse; die Sichel (Bogen mit Zähnen) steht weiter unten
        if (stone && tool.Form != ToolForm.Sickle && StoneBody(tool, early == StoneAgeStuff.Stone, head, edge, grip) is { } rocky) return rocky;

        // Was bleibt: Holz und Knochen, Sicheln der Steinzeit, Kurbelsäge, Brustbohrer und Feuerbohrer
        switch (tool.Form)
        {
            case ToolForm.Sickle:
            {
                // ein gebogener Holz- oder Knochenrücken mit Zähnen aus Feuerstein oder dem eigenen Stein
                int arc = key.StartsWith("bone") ? BlockRegistry.TileToolBone : BlockRegistry.TileToolWood;
                B(-0.8f, -10.25f, -0.7f, 0.8f, -2, 0.7f, grip);
                B(-1, -11.25f, -0.85f, 1, -10.25f, 0.85f, grip);
                B(-0.95f, -5.25f, -0.85f, 0.95f, -3, 0.85f, leather);
                B(-1, -2, -0.9f, 1, -0.75f, 0.9f, cord);
                B(-0.6f, -0.75f, -0.4f, 0.9f, 1.5f, 0.4f, arc);
                B(0.5f, 1, -0.38f, 2.5f, 2.75f, 0.38f, arc);
                B(2, 2.25f, -0.36f, 4, 4.5f, 0.36f, arc);
                B(3, 4.5f, -0.34f, 4.75f, 7, 0.34f, arc);
                B(2, 6.75f, -0.32f, 4, 8.75f, 0.32f, arc);
                B(0, 8, -0.3f, 2.25f, 9.75f, 0.3f, arc);
                B(-2.25f, 7.75f, -0.28f, 0, 9.25f, 0.28f, arc);
                SickleTeeth(list, stone ? head : BlockRegistry.TileToolFlint, stone ? edge : BlockRegistry.TileToolEdge0);
                return list;
            }
            case ToolForm.Club when head == BlockRegistry.TileToolWood:
                B(-0.8f, -10.25f, -0.8f, 0.8f, -1, 0.8f, grip);
                B(-1, -11.25f, -1, 1, -10.25f, 1, grip);
                B(-0.95f, -3, -0.95f, 0.95f, -1, 0.95f, leather);
                B(-1.3f, -1, -1.3f, 1.3f, 3.5f, 1.3f, grip);
                B(-2.1f, 3.5f, -2.1f, 2.1f, 9.25f, 2.1f, grip);
                B(-1.5f, 9.25f, -1.5f, 1.5f, 10.5f, 1.5f, BlockRegistry.TileWoodEnd);
                return list;
            case ToolForm.Mallet when head == BlockRegistry.TileToolWood:
                B(-0.8f, -10.25f, -0.8f, 0.8f, 4, 0.8f, grip);
                B(-1, -11.25f, -1, 1, -10.25f, 1, grip);
                B(-0.95f, -3, -0.95f, 0.95f, -1, 0.95f, leather);
                B(-3.5f, 4, -2, 3.5f, 8.75f, 2, grip);
                foreach (float s in new[] { -1f, 1f })
                    B(MathF.Min(3.5f * s, 4.25f * s), 4.25f, -1.8f, MathF.Max(3.5f * s, 4.25f * s), 8.5f, 1.8f, edge);
                B(-0.7f, 8.75f, -0.7f, 0.7f, 9.25f, 0.7f, edge);
                return list;
            case ToolForm.Saw: // Kurbelsäge: Griff, Getriebe, Blatt mit Zähnen im Bügel
                B(-0.8f, -10.25f, -0.8f, 0.8f, -3, 0.8f, grip);
                B(-1, -11.25f, -1, 1, -10.25f, 1, grip);
                B(-0.95f, -5.25f, -0.95f, 0.95f, -3.25f, 0.95f, leather);
                B(-2, -3, -1.2f, 2, 0.5f, 1.2f, head);
                B(-3.25f, -2, -0.5f, -2, -0.75f, 0.5f, grip);
                B(-4, -2.75f, -0.6f, -3.25f, 0, 0.6f, leather);
                B(0, 0.5f, -0.25f, 1.75f, 10.5f, 0.25f, head);
                for (float y = 1; y < 10; y += 1.5f) B(1.75f, y, -0.2f, 2.75f, y + 0.75f, 0.2f, edge);
                B(-3, 0.5f, -0.5f, -2, 10.5f, 0.5f, head);
                B(-2, 9.5f, -0.45f, 0, 10.5f, 0.45f, head);
                B(-2, 0.5f, -0.45f, 0, 1.25f, 0.45f, head);
                return list;
            case ToolForm.Drill: // Brustbohrer: Brustplatte, Kurbelrad, Bohrer
                B(-2.5f, -10.75f, -1.2f, 2.5f, -9.75f, 1.2f, grip);
                B(-0.7f, -9.75f, -0.7f, 0.7f, -1, 0.7f, grip);
                B(-0.95f, -8, -0.95f, 0.95f, -6, 0.95f, leather);
                B(-1.2f, -1, -1.2f, 1.2f, 3, 1.2f, head);
                B(-3, -2.5f, -0.5f, -1.2f, 2.5f, 0.5f, head);
                B(-3.75f, -1.5f, -0.35f, -3, 1.5f, 0.35f, head);
                B(-4.75f, -0.5f, -0.9f, -3.75f, 0.5f, 0.9f, leather);
                B(-0.6f, 3, -0.6f, 0.6f, 6, 0.6f, head);
                B(-1, 4, -1, 1, 5, 1, head);
                B(-0.45f, 6, -0.45f, 0.45f, 10, 0.45f, edge);
                B(-0.25f, 10, -0.25f, 0.25f, 11.25f, 0.25f, edge);
                return list;
        }

        switch (tool.Kind)
        {
            case ToolKind.Tongs: // aus Holz oder Knochen
                foreach (float s in new[] { -1f, 1f })
                {
                    B(MathF.Min(0.5f * s, 1.7f * s), -10.5f, -0.5f, MathF.Max(0.5f * s, 1.7f * s), 4, 0.5f, head);
                    B(MathF.Min(1.2f * s, 2.5f * s), 4, -0.5f, MathF.Max(1.2f * s, 2.5f * s), 7.5f, 0.5f, head);
                    B(MathF.Min(0.4f * s, 2.5f * s), 7.5f, -0.5f, MathF.Max(0.4f * s, 2.5f * s), 8.75f, 0.5f, edge);
                }
                B(-1.7f, -1, -0.9f, 1.7f, 0.5f, 0.9f, cord); // zusammengebunden
                break;
            case ToolKind.FireStarter: // Bohrstab auf seinem Brettchen, daneben ein Büschel trockenes Gras
            {
                int straw = MfTile(MaterialFormParts.Straw);
                // schräg liegend ragt das Brettchen am weitesten hinaus: darum sitzt alles um so viel höher, dass es im Feld bleibt
                const float up = 2.25f;
                B(-0.75f, -7.6f + up, -0.75f, 0.75f, 10.5f + up, 0.75f, grip);   // Bohrstab
                B(-0.5f, -8.1f + up, -0.5f, 0.5f, -7.6f + up, 0.5f, leather);    // die dunkle Spitze
                B(-6, -9.8f + up, -1.2f, 6, -8 + up, 1.2f, grip);                // der zweite Stock, flach gespalten
                B(-0.95f, -8.3f + up, -1.3f, 0.95f, -7.9f + up, 1.3f, leather);  // verkohlte Mulde
                // ein Büschel dürres Gras neben der Mulde. Werkzeugkörper drehen jeden Quader um den Ursprung: darum erst den Ansatz zurückdrehen
                (float Length, float Turn)[] blades = [(5.6f, -52), (6.4f, -64), (6.8f, -76), (6.2f, -88), (5.0f, -100), (5.4f, -70), (4.8f, -82)];
                for (int i = 0; i < blades.Length; i++) // jeder Halm eine Spur weiter vorn, sonst flimmerten sie, wo sie sich kreuzen
                {
                    var (length, turn) = blades[i];
                    float cos = MathF.Cos(turn * MathF.PI / 180), sin = MathF.Sin(turn * MathF.PI / 180);
                    float x = 0.9f * cos + (up - 7.9f) * sin, y = -0.9f * sin + (up - 7.9f) * cos; // der Ansatz (0,9 | up - 7,9), um -turn gedreht
                    list.Add(new ModelBox(x - 0.36f, y, 1.25f + i * 0.14f, x + 0.36f, y + length, 1.65f + i * 0.14f, straw, RotZ: turn));
                }
                break;
            }
            case ToolKind.Needle: // Knochennadel mit Öhr, am Griff das Knäuel Zwirn
                B(-0.4f, -10.25f, -0.4f, 0.4f, 6, 0.4f, head);
                B(-0.9f, 6, -0.4f, -0.4f, 9, 0.4f, head);
                B(0.4f, 6, -0.4f, 0.9f, 9, 0.4f, head);
                B(-0.9f, 9, -0.4f, 0.9f, 10, 0.4f, head);
                B(-1.6f, -8.5f, -1.6f, 1.6f, -5, 1.6f, cord);
                B(0.2f, 7, -0.2f, 2.4f, 7.5f, 0.2f, cord);  // der Faden hängt aus dem Öhr
                B(1.9f, 1, -0.2f, 2.4f, 7, 0.2f, cord);
                break;
            default:
                return null;
        }
        return list;
    }
}
