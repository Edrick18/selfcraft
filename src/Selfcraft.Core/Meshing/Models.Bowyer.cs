using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bogenbau: die Stäbe, Arme, Säulen, Sehnen, Nüsse und Rollen, der Schnitzbock und was am Trockengestell hängt. Was aus Holz ist, zeigt seine Holzart
/// (<see cref="GunWood"/>): die Bretter der Art als Schnittfläche, die Rinde ihres Stamms am Rücken eines frischen Stabs. Ohne gemerkte Holzart bleibt
/// der helle Ast der Werkzeugstiele.
/// </summary>
public static partial class Models
{
    private static int Bw(int k) => Modern.Tile(ModernGroup.Guns, k);

    /// <summary>Die Schnittfläche einer Holzart (<see cref="GunWood.Of"/>), 0 oder ohne Bretter: <paramref name="plain"/>.</summary>
    private static int WoodTile(int wood, int plain) =>
        GunWood.Kind(wood) is { } kind && Trees.Def(kind).Planks is > 0 and var planks ? BlockRegistry.Get(planks).TileSide : plain;

    private static int BarkTile(int wood) => GunWood.Kind(wood) is { } kind ? BlockRegistry.Get(Trees.LogOf(kind)).TileSide : BlockRegistry.TileLogSide;

    // ---------------- Holzart an Hand, Symbol und Mitspieler ----------------

    private static readonly Dictionary<(ushort, int), MeshData> WoodItemCache = new();

    /// <summary>Holzart, die man diesem Stück ansieht (<see cref="GunWood.Of"/>), 0 = keine: Dann gilt die Form ohne Holzart.</summary>
    public static int WoodOf(ItemStack s) => !s.IsEmpty && Bowyer.CarriesWood(s.Id) ? GunWood.Of(s) : 0;

    /// <summary>Bögen, Armbrüste und ihre Teile in ihrer Holzart, für <see cref="Item(ItemStack, GunBook?)"/>.</summary>
    private static MeshData WoodenItem(ushort itemId, int wood)
    {
        lock (Lock)
        {
            if (WoodItemCache.TryGetValue((itemId, wood), out var cached)) return cached;
            var m = new MeshData();
            if (Hunting.LauncherOf(itemId) is { } l) Emit(m, Separate(LauncherShape(l, 0, false, true, wood)).Select(b => b.Spun(ToolTurn)).ToList(), 0, 0, 0, 1, 0);
            else if (BowyerForm(itemId, wood) is { } form) Emit(m, Separate(form), -0.5f, -0.5f, -0.5f, 1, 0);
            return WoodItemCache[(itemId, wood)] = m;
        }
    }

    // ---------------- Teile ----------------

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>?> BowyerItemCache = new();

    /// <summary>In der Hand, am Boden und im Fach, ohne Holzart; null für die Waffen und für Fremdes.</summary>
    private static IReadOnlyList<ModelBox>? BowyerItem(ushort id)
    {
        lock (Lock)
        {
            if (BowyerItemCache.TryGetValue(id, out var cached)) return cached;
            return BowyerItemCache[id] = Modern.ItemOf(id) == BlockIds.CarvingHorse ? BowyerBlock(Modern.FacingBase(id)) : BowyerForm(id, 0) is { } raw ? Separate(raw) : null;
        }
    }

    private static List<ModelBox>? BowyerForm(ushort id, int wood)
    {
        var l = new List<ModelBox>();
        switch (id)
        {
            case ItemIds.BowStave: SplitBillet(l, wood); return MfFit(l, 14);
            case ItemIds.CrossbowTiller: TillerShape(l, WoodTile(wood, BlockRegistry.TileToolWood)); return Slanted(l, 15);
            case ItemIds.ShapedStave or ItemIds.SeasonedStave or ItemIds.GreenFlatStave or ItemIds.FlatStave or ItemIds.GreenLongStave or ItemIds.LongStave:
                StaveShape(l, id, wood);
                return Slanted(l, id is ItemIds.GreenLongStave or ItemIds.LongStave ? 16 : 14);
            case ItemIds.GluedLimbs or ItemIds.CuredLimbs: LimbShape(l, WoodTile(wood, BlockRegistry.TileToolWood), id == ItemIds.GluedLimbs); return Slanted(l, 14);
            case ItemIds.FlaxString: StringShape(l, Bw(Bowyer.TileFlax), 0.5f); return MfFit(l, 11);
            case ItemIds.SinewString: StringShape(l, Bw(Bowyer.TileSinew), 0.75f); return MfFit(l, 11);
            case ItemIds.RawSinew: RawSinewShape(l); return MfFit(l, 12);
            case ItemIds.HideGlue: GlueShape(l); return MfFit(l, 9.5f);
            case ItemIds.HornPlates: HornShape(l); return MfFit(l, 11);
            case ItemIds.IronProd: ProdForm(l, Metal(2)); return MfFit(l, 14);
            case ItemIds.SteelProd: ProdForm(l, Metal(3)); return MfFit(l, 14);
            case ItemIds.BoneNut: NutForm(l, BlockRegistry.TileToolBone, Metal(2)); return MfFit(l, 9);
            case ItemIds.BronzeNut: NutForm(l, Metal(1), Metal(2)); return MfFit(l, 9);
            case ItemIds.BowCam: CamForm(l); return MfFit(l, 9);
            default: return null;
        }
    }

    /// <summary>Aufrecht Gebautes wie Werkzeug schräg ins Feld gelegt, die längste Kante so lang.</summary>
    private static List<ModelBox> Slanted(List<ModelBox> upright, float size) => MfFit([.. upright.Select(b => b.Spun(ToolTurn))], size);

    /// <summary>Ein gespaltenes Stück Stamm: hinten die Rinde, vorn die helle Spaltfläche mit einer Stufe, wo die Faser ausgerissen ist.</summary>
    private static void SplitBillet(List<ModelBox> l, int wood)
    {
        int cut = WoodTile(wood, BlockRegistry.TileToolWood), bark = BarkTile(wood);
        l.Add(new(-8, -1.5f, -0.4f, 8, 1.6f, 1.3f, cut, Grain: 0));
        l.Add(new(-8, -0.9f, 1.3f, 5.2f, 1.1f, 2, cut, Grain: 0, Dv: 0.4f));
        l.Add(new(-7.9f, -1.9f, -1.3f, 7.9f, 2, -0.4f, bark, cut, Grain: 0));
        l.Add(new(-7.8f, -1.2f, -1.9f, 7.8f, 1.3f, -1.3f, bark, cut, Grain: 0));
    }

    /// <summary>Halbe Länge und Biegung eines Stabs (Pixel), seine Breite im Bild an Griff, Armmitte und Ende, seine Dicke.</summary>
    private static (float Half, float Curve, float Grip, float Limb, float Tip, float Deep) StaveSize(ushort id) => id switch
    {
        ItemIds.GreenFlatStave or ItemIds.FlatStave => (8, 0.7f, 1.3f, 2.7f, 1.2f, 1),
        ItemIds.GreenLongStave or ItemIds.LongStave => (11, 0.5f, 1.5f, 1.35f, 0.75f, 1.35f),
        _ => (8, 1.7f, 1.5f, 1.3f, 0.75f, 1.3f),
    };

    /// <summary>Ein Stab, aufrecht: frisch mit Rinde am Rücken, trocken blank mit Kerben für die Sehne und dunkel geriebenem Griff.</summary>
    private static void StaveShape(List<ModelBox> l, ushort id, int wood)
    {
        int cut = WoodTile(wood, BlockRegistry.TileToolWood), bark = BarkTile(wood);
        bool fresh = Bowyer.HangsAsStave(id);
        var (half, curve, grip, limb, tip, deep) = StaveSize(id);
        const int parts = 5;
        (float X, float Y) At(float t, float side) => (curve * t * t, side * half * t);
        foreach (float side in new[] { 1f, -1f })
            for (int i = 0; i < parts; i++)
            {
                float t0 = i / (float)parts, t1 = (i + 1) / (float)parts, k = (t0 + t1) / 2;
                float width = k < 0.2f ? grip : k < 0.7f ? limb : Lerp(limb, tip, (k - 0.6f) / 0.35f), thick = Lerp(deep, deep * 0.62f, k);
                var (ax, ay) = At(t0, side);
                var (bx, by) = At(t1, side);
                l.Add(Bar(ax, ay, bx, by, width, thick, cut));
                if (fresh && (i * 3 + (side > 0 ? 1 : 0)) % 4 != 3) // der Rücken bleibt, wie er gewachsen ist
                    l.Add(Bar(ax - width / 2 - 0.12f, ay, bx - width / 2 - 0.12f, by, 0.42f, thick * 0.92f, bark, overlap: 0));
            }
        if (fresh) return;
        foreach (float side in new[] { 1f, -1f })
        {
            var (x, y) = At(0.94f, side);
            l.Add(Block(x - tip / 2 - 0.16f, y - 0.3f, -deep * 0.42f, x + tip / 2 + 0.16f, y + 0.3f, deep * 0.42f, BlockRegistry.TileToolLeather));
        }
        l.Add(Block(-grip / 2 - 0.1f, -1.3f, -deep / 2 - 0.1f, grip / 2 + 0.1f, 1.3f, deep / 2 + 0.1f, BlockRegistry.TileToolLeather));
    }

    /// <summary>Kompositarme: vorn die Sehnenlage, in der Mitte das Holz, innen dunkles Horn, die Enden zurückgebogen. Frisch geleimt halten Schnüre alles zusammen.</summary>
    private static void LimbShape(List<ModelBox> l, int wood, bool wrapped)
    {
        int horn = Bw(Bowyer.TileHorn), sinew = Bw(Bowyer.TileSinew), cord = BlockRegistry.TileToolCord, glue = Bw(Bowyer.TileGlue);
        const int parts = 6;
        static (float X, float Y) At(float t, float side)
        {
            float back = MathF.Max(0, t - 0.6f) / 0.4f;
            return (4.2f * t * t - 4 * back * back, side * 8.4f * t);
        }
        foreach (float side in new[] { 1f, -1f })
        {
            for (int i = 0; i < parts; i++)
            {
                float t0 = i / (float)parts, t1 = (i + 1) / (float)parts, k = 1 - 0.45f * t0;
                var (ax, ay) = At(t0, side);
                var (bx, by) = At(t1, side);
                l.Add(Bar(ax, ay, bx, by, 0.75f * k, 1.6f * k, wood));
                l.Add(Bar(ax - 0.62f * k, ay, bx - 0.62f * k, by, 0.55f * k, 1.45f * k, sinew));
                if (i < 5) l.Add(Bar(ax + 0.64f * k, ay, bx + 0.64f * k, by, 0.55f * k, 1.5f * k, horn));
            }
            if (!wrapped) continue;
            foreach (float t in new[] { 0.2f, 0.45f, 0.7f })
            {
                var (ax, ay) = At(t - 0.03f, side);
                var (bx, by) = At(t + 0.03f, side);
                l.Add(Bar(ax, ay, bx, by, 2.5f - t, 2.3f - t, cord, overlap: 0));
            }
            var (dx, dy) = At(0.33f, side); // ein Tropfen Leim quillt aus der Fuge
            l.Add(Block(dx - 0.1f, dy - 0.7f, 0.5f, dx + 0.55f, dy + 0.35f, 0.95f, glue));
        }
        l.Add(Block(-0.95f, -1.2f, -0.95f, 0.95f, 1.2f, 0.95f, wood));
    }

    /// <summary>Eine Sehne, zum Ring gelegt und in der Mitte abgebunden; die beiden Schlaufen hängen heraus.</summary>
    private static void StringShape(List<ModelBox> l, int tile, float thick)
    {
        MfRing(l, 0, 0, -thick, thick, 4 - thick, 4 + thick, tile);
        MfRing(l, 0.5f, -0.3f, thick, thick * 2.4f, 3.7f - thick, 3.7f + thick * 0.8f, tile, 22.5f);
        l.Add(MfB(-1, 2.7f, -thick - 0.25f, 0.9f, 5.1f, thick * 2.4f + 0.25f, BlockRegistry.TileToolLeather));
        foreach (float s in new[] { 1f, -1f })
        {
            float t = thick * 0.8f;
            l.Add(MfR(s * 1.6f - t, -7.6f, -t, s * 1.6f + t, -3.6f, t, tile, 0, 0, s * 12, s * 1.6f, -3.6f, 0));
            MfRing(l, s * 2.6f, -8.4f, -t, t, 0.7f, 0.7f + 1.5f * t, tile);
        }
    }

    /// <summary>Rohsehnen: ein Bündel heller Stränge, am dicken Ende zusammengewachsen, zum anderen hin aufgefächert.</summary>
    private static void RawSinewShape(List<ModelBox> l)
    {
        int sinew = Bw(Bowyer.TileSinew);
        l.Add(MfB(-8, -1.3f, -0.8f, -5.2f, 1.3f, 0.8f, sinew));
        for (int i = 0; i < 6; i++)
        {
            float at = (i - 2.5f) * 0.42f, length = 13 - i * 7 % 5 * 1.1f;
            l.Add(MfR(-6, at - 0.33f, -0.45f + i % 2 * 0.4f, -6 + length, at + 0.33f, 0.15f + i % 2 * 0.4f, sinew, 0, 0, (i - 2.5f) * 4.2f, -6, at, 0));
        }
        l.Add(MfB(-4.4f, -1.5f, -0.95f, -3.6f, 1.5f, 0.95f, BlockRegistry.TileToolCord));
    }

    /// <summary>Hautleim: ein Holzschälchen, darin der erstarrte Leim, ein Spatel steckt darin.</summary>
    private static void GlueShape(List<ModelBox> l)
    {
        int wood = BlockRegistry.TileToolWood, glue = Bw(Bowyer.TileGlue);
        MfDiscFlat(l, 0, 0, 0, 0.8f, 3, wood);
        for (int k = 0; k < 8; k++) l.Add(MfR(-1.8f, 0.5f, 3.4f, 1.8f, 3.4f, 4.2f, wood, 0, k * 45, 0, 0, 0, 0));
        MfDiscFlat(l, 0, 0, 0.8f, 2.7f, 3.5f, glue);
        l.Add(MfB(-1.6f, 2.7f, -1.2f, 1, 3.1f, 1.4f, glue));
        l.Add(MfR(0.6f, 1.2f, -0.35f, 1.5f, 7.6f, 0.35f, wood, 0, 0, -24, 1, 1.5f, 0));
    }

    /// <summary>Drei gebogene Hornplatten, aufgefächert.</summary>
    private static void HornShape(List<ModelBox> l)
    {
        int horn = Bw(Bowyer.TileHorn);
        for (int i = 0; i < 3; i++)
        {
            float z = i * 0.75f, turn = (i - 1) * 17f;
            l.Add(MfR(-1.5f, -5, z, 1.5f, 0.4f, z + 0.6f, horn, 0, 0, turn, 0, -5.5f, z));
            l.Add(MfR(-1.35f, 0.4f, z - 0.12f, 1.35f, 3.6f, z + 0.42f, horn, 0, 0, turn, 0, -5.5f, z));
            l.Add(MfR(-0.95f, 3.6f, z - 0.26f, 0.95f, 5.4f, z + 0.24f, horn, 0, 0, turn, 0, -5.5f, z));
        }
    }

    /// <summary>Ein Armbrustbogen aus Metall: in der Mitte stark, die Enden schlank mit Haken für die Sehne.</summary>
    private static void ProdForm(List<ModelBox> l, int metal)
    {
        const int parts = 5;
        static (float X, float Y) At(float t, float side) => (side * 8 * t, -2.6f * t * t);
        foreach (float side in new[] { 1f, -1f })
        {
            for (int i = 0; i < parts; i++)
            {
                var (ax, ay) = At(i / (float)parts, side);
                var (bx, by) = At((i + 1) / (float)parts, side);
                l.Add(Bar(ax, ay, bx, by, 1.5f - i * 0.16f, 1.5f - i * 0.14f, metal));
            }
            var (tx, ty) = At(1, side);
            l.Add(Block(tx - 0.5f, ty - 0.2f, -0.6f, tx + 0.5f, ty + 0.9f, 0.6f, metal));
        }
        l.Add(Block(-1.3f, -0.95f, -0.95f, 1.3f, 0.95f, 0.95f, metal));
    }

    /// <summary>Armbrustnuss: eine Walze mit der Rille für die Sehne und der Rast für den Abzug, quer der Stift.</summary>
    private static void NutForm(List<ModelBox> l, int tile, int pin)
    {
        MfDisc(l, 0, 0, -2.4f, -0.8f, 3, tile);
        MfDisc(l, 0, 0, 0.8f, 2.4f, 3, tile);
        MfDisc(l, 0, 0, -0.8f, 0.8f, 1.7f, tile);
        l.Add(MfB(-1, -3.5f, -0.8f, 1, -1.5f, 0.8f, tile));
        foreach (float z in new[] { -2.4f, 1 }) // die beiden Hörner, die die Sehne halten
            l.Add(MfB(0.4f, 2.4f, z, 1.9f, 4, z + 1.4f, tile));
        l.Add(MfB(-0.55f, -0.55f, -3.1f, 0.55f, 0.55f, 3.1f, pin));
    }

    /// <summary>Bogenrolle: Stahlkranz mit Rille, die Buchse sitzt neben der Mitte.</summary>
    private static void CamForm(List<ModelBox> l)
    {
        int steel = Metal(3);
        MfRing(l, 0, 0, -1.1f, -0.5f, 2.8f, 4.3f, steel);
        MfRing(l, 0, 0, 0.5f, 1.1f, 2.8f, 4.3f, steel);
        MfRing(l, 0, 0, -0.5f, 0.5f, 2.6f, 3.7f, steel);
        l.Add(MfB(-0.55f, -3.2f, -0.45f, 0.55f, 3.2f, 0.45f, steel));
        l.Add(MfB(-3.2f, 0.55f, -0.42f, 3.2f, 1.65f, 0.42f, steel));
        MfDisc(l, 0, 1.1f, -1.3f, 1.3f, 1.05f, Metal(0));
    }

    /// <summary>Die Armbrustsäule für sich: Kolben, Säule mit Bolzenrinne, der Kasten für die Nuss, noch ohne Eisen.</summary>
    private static void TillerShape(List<ModelBox> l, int wood)
    {
        int dark = BlockRegistry.TileToolLeather;
        l.Add(Block(-1.15f, -10.4f, -1.25f, 1.15f, -5.4f, 0.95f, wood));
        l.Add(Block(-1.35f, -10.6f, -1.6f, 1.35f, -8.2f, 1.05f, wood));
        l.Add(Block(-0.85f, -5.4f, -0.95f, 0.85f, 7.6f, 0.75f, wood));
        l.Add(Block(-1.15f, -2.6f, -1.05f, 1.15f, 0.2f, 0.9f, wood));
        l.Add(Block(-0.5f, -1.9f, 0.6f, 0.5f, -0.6f, 0.97f, dark));
        l.Add(Block(-0.2f, -0.6f, 0.5f, 0.2f, 7.65f, 0.83f, dark));
        l.Add(Block(-1.05f, 5.6f, -1.1f, 1.05f, 7, 0.85f, wood));
    }

    // ---------------- Auf der Bank ----------------

    /// <summary>Bögen, Armbrüste, Arme und Säulen liegen flach auf der Bank, nicht auf der Seite wie eine Schusswaffe.</summary>
    private static bool LiesFlat(ushort item) => Bowyer.IsStrung(item) || item is ItemIds.GluedLimbs or ItemIds.CrossbowTiller;

    /// <summary>Stab, Arme oder Säule aufrecht und in ihrer Holzart: So liegt das Rohstück auf der Bank. Null für alles andere.</summary>
    private static List<ModelBox>? BowyerRaw(ItemStack s)
    {
        int wood = WoodOf(s), cut = WoodTile(wood, BlockRegistry.TileToolWood);
        var l = new List<ModelBox>();
        switch (s.Id)
        {
            case ItemIds.ShapedStave or ItemIds.SeasonedStave or ItemIds.GreenFlatStave or ItemIds.FlatStave or ItemIds.GreenLongStave or ItemIds.LongStave: StaveShape(l, s.Id, wood); return l;
            case ItemIds.GluedLimbs or ItemIds.CuredLimbs: LimbShape(l, cut, s.Id == ItemIds.GluedLimbs); return l;
            case ItemIds.CrossbowTiller: TillerShape(l, cut); return l;
            default: return null;
        }
    }

    /// <summary>Das fertige Stück eines Bogenplans, aufrecht und in seiner Holzart, und zu welchem Schritt jeder Quader gehört; null für alle anderen Pläne.</summary>
    private static (List<ModelBox> Boxes, List<int> Steps)? BowyerBench(BenchPlan plan, ItemStack output)
    {
        if (!LiesFlat(output.Id)) return null;
        var boxes = BowyerRaw(output);
        if (boxes is null)
        {
            var bow = Hunting.LauncherOf(output.Id)!;
            boxes = LauncherShape(bow, 0, false, true, WoodOf(output));
            if (bow is { Crossbow: false, Kind: not BowKind.Compound } && Form(bow.Kind, WoodOf(output)) is var f) // solange der Griff fehlt, sieht man das Holz darunter
                boxes.Add(Block(-1.7f, -f.Half * GripEnd - 0.1f, -0.65f, 0, f.Half * GripEnd + 0.1f, 0.65f, f.Wood));
        }
        return (boxes, [.. boxes.Select(b => BowStep(plan, b))]);
    }

    /// <summary>Die Sehne ist an jedem Bogen der einzige dünne Faden aus Schnur.</summary>
    private static bool IsBowString(ModelBox b) => b.Tile == BlockRegistry.TileToolCord && MathF.Abs(b.X1 - b.X0 - 0.24f) < 0.01f;

    /// <summary>
    /// Mit welchem Schritt ein Quader auf die Bank kommt: mit dem letzten, der seinen Stoff bringt. Der Bogen einer Armbrust sitzt vom ersten an, das Holz kommt
    /// mit dem Stab, und was sonst niemand bringt, war von Anfang an dabei.
    /// </summary>
    private static int BowStep(BenchPlan plan, ModelBox b)
    {
        int Of(params ushort[] items) => Array.FindLastIndex(plan.Steps, s => s.Parts.Any(p => items.Contains(p.Item)));
        if (IsBowString(b)) return plan.Steps.Length - 1;
        var bow = Hunting.LauncherOf(plan.Output);
        var (x, y, z) = RotatePoint(b, (b.X0 + b.X1) / 2, (b.Y0 + b.Y1) / 2, (b.Z0 + b.Z1) / 2);
        int leather = BlockRegistry.TileToolLeather, stick = BlockRegistry.TileToolWood, step;
        bool metal = b.Tile >= Metal(0) && b.Tile <= Metal(3);
        if (bow is { Crossbow: true } && y > 4 && (b.RotZ != 0 || MathF.Abs(x) > 2)) return 0;
        if (bow is { Crossbow: true } && z > 1.3f) step = metal || b.Tile == stick ? Of(Recipes.AnyGear, ItemIds.IronPlate, ItemIds.SteelPlate) : Of(Recipes.AnyPlanks); // Winde und Hebel, Magazin
        else if (bow is { Kind: BowKind.Compound } && metal && MathF.Abs(y) > 6.5f) step = Of(ItemIds.BowCam);
        else if (b.Tile == Metal(0)) step = Of(ItemIds.CopperPlate, ItemIds.CopperWire);
        else if (b.Tile == Metal(1)) step = Of(ItemIds.BronzePlate);
        else if (b.Tile == Metal(2)) step = Of(ItemIds.IronPlate, Recipes.AnyGear);
        else if (b.Tile == Metal(3)) step = Of(ItemIds.SteelPlate, Recipes.AnyGear);
        else if (b.Tile == BlockRegistry.TileToolBone) step = Of(ItemIds.HornPlates, ItemIds.BoneNut, ItemIds.BronzeNut) is >= 0 and var hard ? hard : Of(ItemIds.HideGlue);
        else if (b.Tile == Bw(Bowyer.TileHorn)) step = Of(ItemIds.HornPlates);
        else if (b.Tile == Bw(Bowyer.TileSinew) || b.Tile == Bw(Bowyer.TileGlue)) step = Of(ItemIds.RawSinew);
        else if (b.Tile == leather && plan.Output == ItemIds.CrossbowTiller) step = Of(ItemIds.Tallow); // die Rinne
        else if (b.Tile == leather || b.Tile == BlockRegistry.TileToolCord) step = Of(ItemIds.Leather, ItemIds.Hide, ItemIds.Cordage, ItemIds.RawSinew);
        else step = Array.FindIndex(plan.Steps, s => s.Parts.Any(p => Bowyer.CarriesWood(p.Item)));
        return System.Math.Max(0, step);
    }

    /// <summary>In welchem Schritt ein Teil im Werkstück aufgeht: in dem, für den es aufliegt, geschnittene Knochenplatten erst beim Leimen.</summary>
    private static int UsedIn(BenchPlan plan, int part)
    {
        var (item, _, step) = plan.Parts[part];
        return item == ItemIds.Bone && Array.FindIndex(plan.Steps, step, s => s.Parts.Any(p => p.Item == ItemIds.HideGlue)) is >= 0 and var glued ? glued : step;
    }

    // ---------------- Schnitzbock ----------------

    /// <summary>
    /// Schnitzbock: ein halber Stamm auf vier gespreizten Ästen, hinten ein Schwenkarm mit Klemmkopf, unten sein Tritt. Oben liegt die Arbeit, wie auf der
    /// Waffenbank in 14 Pixeln Höhe (<see cref="WeaponBench.Top"/>). Gebaut ist er mit der Vorderseite nach Norden; gesetzt zeigt sie wie bei der Waffenbank
    /// zum Spieler.
    /// </summary>
    private static IReadOnlyList<ModelBox>? BowyerBlock(ushort id) =>
        Modern.ItemOf(id) == BlockIds.CarvingHorse ? Separate(Facing((Modern.FacingOf(id) + 2) & 3, HorseShape())) : null;

    private static List<ModelBox> HorseShape()
    {
        int hewn = Bw(Bowyer.TileHewn), bark = BlockRegistry.TileLogSide, ring = BlockRegistry.TileLogTop, stick = BlockRegistry.TileToolWood, cord = BlockRegistry.TileToolCord;
        var l = new List<ModelBox>
        {
            // der halbe Stamm: oben glatt behauen, darunter rund mit Rinde
            new(0.4f, 12.6f, 2.6f, 15.6f, 14, 11.6f, hewn, ring, Grain: 0, TopTile: hewn),
            new(0.5f, 11.2f, 3, 15.5f, 12.6f, 11.2f, bark, ring, Grain: 0),
            new(0.6f, 10, 4.2f, 15.4f, 11.2f, 10, bark, ring, Grain: 0),
            // Kerben und Späne auf der Fläche zeigen, dass hier geschnitten wird
            new(3.2f, 13.9f, 3.4f, 3.5f, 14.06f, 7.4f, BlockRegistry.TileToolLeather),
            new(11.8f, 13.9f, 5.2f, 12.1f, 14.06f, 9.8f, BlockRegistry.TileToolLeather),
        };
        // vier Beine, nach außen gestellt, oben im Stamm verbunden
        foreach (float x in new[] { 2.6f, 13.4f })
            foreach (float z in new[] { 4.4f, 9.8f })
            {
                float rx = z < 7 ? -11 : 11;
                l.Add(new(x - 0.8f, -0.05f, z - 0.8f, x + 0.8f, 11.6f, z + 0.8f, stick, RotX: rx, Ox: x, Oy: 11.6f, Oz: z, Grain: 1));
                l.Add(new(x - 1, 9.2f, z - 1, x + 1, 10.1f, z + 1, cord, RotX: rx, Ox: x, Oy: 11.6f, Oz: z));
            }
        // Schwenkarm hinten, oben der Kopf, der den Stab auf die Bank drückt, unten der Tritt
        l.Add(new(7.2f, 1.6f, 12.3f, 8.8f, 15.2f, 13.7f, stick, Grain: 1));
        l.Add(new(4.4f, 14.4f, 10.8f, 11.6f, 15.9f, 14.2f, hewn, ring, Grain: 0));
        l.Add(new(6.9f, 11.6f, 11.4f, 9.1f, 12.5f, 14, cord));
        l.Add(new(3.6f, 1.2f, 12.1f, 12.4f, 2.5f, 13.9f, stick, Grain: 0));
        // Späne am Boden
        foreach (var (x, z, turn) in ((float, float, float)[])[(5.2f, 4.6f, 24), (8.6f, 7.4f, -38), (10.6f, 3.4f, 61), (6.4f, 9.6f, 8), (11, 9, -14)])
            l.Add(new(x - 0.9f, 0, z - 0.3f, x + 0.9f, 0.3f, z + 0.3f, hewn, RotY: turn, Ox: x, Oz: z, Grain: 0));
        return l;
    }

    // ---------------- Am Trockengestell ----------------

    /// <summary>
    /// Ein Stab hängt an zwei Schlingen aufrecht unter der Stange (<paramref name="y"/>); je trockener, desto weniger Rinde. Pulverkuchen und was sonst weder
    /// Fleisch noch Stab ist, liegt auf einem Brettchen an zwei Schnüren.
    /// </summary>
    private static void DryStave(List<ModelBox> l, ItemStack s, float x, float y, float z, int stage, int seed)
    {
        int cord = BlockRegistry.TileToolCord, wood = WoodTile(WoodOf(s), BlockRegistry.TileToolWood);
        float swing = (seed * 5 % 5 - 2) * 1.6f, top = y - DryPoleR;
        ModelBox Hung(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int grain = 1) =>
            new(x + x0, top + y0, z + z0, x + x1, top + y1, z + z1, tile, RotX: swing, Ox: x, Oy: y, Oz: z, Grain: grain, Dv: seed * 0.19f % 1);
        l.Add(new(x - 0.35f, y - 0.6f, z - DryPoleR - 0.14f, x + 0.35f, y + DryPoleR + 0.14f, z + DryPoleR + 0.14f, cord));
        if (!Bowyer.CarriesWood(s.Id))
        {
            l.Add(Hung(-0.95f, -3.6f, -0.12f, -0.7f, 0, 0.12f, cord));
            l.Add(Hung(0.7f, -3.6f, -0.12f, 0.95f, 0, 0.12f, cord));
            l.Add(Hung(-1.25f, -3.9f, -1.5f, 1.25f, -3.5f, 1.5f, wood, 2));
            l.Add(Hung(-0.95f, -3.5f, -1.1f, 0.95f, -2.5f, 1.1f, BlockRegistry.TileCharred, 2));
            return;
        }
        bool limbs = s.Id is ItemIds.GluedLimbs or ItemIds.CuredLimbs, flat = s.Id is ItemIds.GreenFlatStave or ItemIds.FlatStave, tall = s.Id is ItemIds.GreenLongStave or ItemIds.LongStave;
        float length = tall ? 6.6f : 6, half = flat ? 1.05f : 0.55f, deep = flat ? 0.35f : 0.5f;
        l.Add(Hung(-0.18f, -0.8f, -0.18f, 0.18f, 0.2f, 0.18f, cord));
        l.Add(Hung(-half * 0.6f, -1.7f, -deep * 0.8f, half * 0.6f, -0.5f, deep * 0.8f, wood));
        l.Add(Hung(-half, -length + 1.1f, -deep, half, -1.7f, deep, wood));
        l.Add(Hung(-half * 0.6f, -length, -deep * 0.8f, half * 0.6f, -length + 1.1f, deep * 0.8f, wood));
        if (limbs)
        {
            l.Add(Hung(-half * 0.9f, -length + 0.8f, deep, half * 0.9f, -1.2f, deep + 0.3f, Bw(Bowyer.TileSinew)));
            l.Add(Hung(-half * 0.9f, -length + 1.4f, -deep - 0.3f, half * 0.9f, -1.8f, -deep, Bw(Bowyer.TileHorn)));
            if (stage < Larder.SmokeStages - 1 && s.Id == ItemIds.GluedLimbs)
                foreach (float at in new[] { -2.4f, -3.9f }) l.Add(Hung(-half - 0.2f, at - 0.25f, -deep - 0.5f, half + 0.2f, at + 0.25f, deep + 0.5f, cord));
            return;
        }
        // die Rinde am Rücken fällt beim Trocknen Stück für Stück ab
        int bark = BarkTile(WoodOf(s)), left = Bowyer.HangsAsStave(s.Id) ? Larder.SmokeStages - 1 - stage : 0;
        for (int i = 0; i < 3 && i < left + 1 && left > 0; i++)
            l.Add(Hung(-half * 0.92f, -length + 1.2f + i * 1.15f, -deep - 0.2f, half * 0.92f, -length + 2.25f + i * 1.15f, -deep, bark));
    }
}
