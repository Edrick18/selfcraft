using MfMetal = Selfcraft.Core.Items.Metal;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Gruppe „Rohstoffe, Metalle und Werkzeugteile“ statt ausgestanzter Bilder; die Verteilung auf die Gruppen und der Zwischenspeicher stehen in
/// <c>Models.ItemForms.cs</c>. Jede Familie wird einmal gebaut und nimmt ihren Stoff über die Kachel: Barren, Bleche, Schmiedestücke und Pfeilspitzen aus
/// den Flächen ihres Metalls (<see cref="ToolMaterials.SurfaceTile"/>, genau wie die Werkzeuge), Brocken aus versetzten, gedrehten Quadern, Kristalle als
/// Gruppen schräger Säulen, Pulver als gestufte Haufen, Ziegel, Tonklumpen, Fell, Leder, Federn, Fasern, Segel, Bambus, Knochen und Wachs.
/// <para>Gebaut wird in beliebigen Einheiten und dann mit <see cref="MfFit"/> auf die gewünschte längste Kante (6 bis 12 Pixel, ein Gegenstand am Boden ist
/// etwa 0,4 Block groß) gebracht und in die Blockmitte (8 | 8 | 8) gesetzt. Die Vorderseite zeigt nach +Z.</para>
/// <para>Die Dateien: <c>Models.FormsMaterial.cs</c> (Verteilung, Helfer), <c>…FormsMaterialMetal.cs</c> (Barren bis Karren),
/// <c>…FormsMaterialRock.cs</c> (Brocken, Erze, Pulver, Ziegel), <c>…FormsMaterialSoft.cs</c> (Fell, Fasern, Segel). Namen mit <c>Mf</c> gehören dieser Gruppe.</para>
/// </summary>
public static partial class Models
{
    private static IReadOnlyList<ushort>? materialFormIds;

    /// <summary>Die Gegenstände dieser Gruppe, die eine eigene Form haben (für Tests und den Probeschritt am Boden).</summary>
    public static IReadOnlyList<ushort> MaterialFormIds => materialFormIds ??= MfAllIds();

    private static List<ushort> MfAllIds()
    {
        var ids = new List<ushort>();
        // Barren, Bleche, Schmiedestücke und Pfeilspitzen aller Werkzeugmaterialien
        foreach (var m in ToolMaterials.All)
            foreach (var part in new[] { MaterialPart.Ingot, MaterialPart.Plate, MaterialPart.Piece, MaterialPart.Arrowhead })
                if (ToolMaterials.Id(m.Metal, part) is var id and not 0) ids.Add(id);
        ids.AddRange(
        [
            Content.OreIds.IronAnvilBase, Content.OreIds.IronAnvilTop, Content.OreIds.MeteorAnvilBase, Content.OreIds.MeteorAnvilTop,
            Content.OreIds.SteelAnvilBase, Content.OreIds.SteelAnvilTop,
            MfTinIngot, ItemIds.PigIron, ItemIds.BlisterSteel, ItemIds.CopperWire, ItemIds.Gear, ItemIds.CastIronGear, ItemIds.CastIronPipe, ItemIds.Cart,
            ItemIds.BandLink, ItemIds.FlintArrowhead, ItemIds.StoneArrowhead,
            // Brocken, Erze, Kohlen
            ItemIds.CopperNugget, ItemIds.Cassiterite, ItemIds.IronOreChunk, ItemIds.StoneChunk, ItemIds.Flint, ItemIds.GoldNugget, ItemIds.Phosphorite,
            ItemIds.Coal, ItemIds.Coke, ItemIds.Charcoal, ItemIds.Slag, ItemIds.Bloom, ItemIds.CalcinedFlint, ItemIds.Quicklime, ItemIds.Quartz,
            // Pulver, Pasten, Ton, Ziegel
            ItemIds.Lime, ItemIds.BoneMeal, ItemIds.WoodAsh, ItemIds.Potash, ItemIds.Fertilizer, ItemIds.Saltpeter, ItemIds.Mortar, ItemIds.Daub,
            ItemIds.FlintPowder, ItemIds.Manure, ItemIds.Rot, ItemIds.ClayBall, ItemIds.RedClayBall, ItemIds.FireClay,
            ItemIds.RawBrick, ItemIds.Brick, ItemIds.RawFireBrick, ItemIds.FireBrick,
            // Fell, Fasern, Holz, Knochen, Wachs
            ItemIds.Hide, ItemIds.Leather, ItemIds.Feather, ItemIds.Stick, ItemIds.Firewood, ItemIds.DryGrass, ItemIds.PlantFiber, ItemIds.Cordage,
            ItemIds.FlaxFibers, ItemIds.Linen, ItemIds.Sail, ItemIds.LargeSail, ItemIds.BambooStakes, ItemIds.Bone, ItemIds.Beeswax,
            .. Tanning.BodyIds, ItemIds.MordantLinen,
            .. StuffItems.Ids, DeadWoodItems.DryFirewood,
        ]);
        for (int k = 0; k < 5; k++)
        {
            ids.Add((ushort)(ItemIds.FlintHead0 + k));
            ids.Add((ushort)(ItemIds.StoneHead0 + k));
        }
        for (int k = 0; k < 12; k++) ids.Add((ushort)(ItemIds.CrystalOre0 + k));
        foreach (var m in ArmorParts.AllMetals)
        {
            ids.Add(ArmorParts.ChainRings(m));
            if (ArmorParts.PlateletMetals.Contains(m)) ids.Add(ArmorParts.Platelets(m));
        }
        return ids.Where(ItemRegistry.Exists).Distinct().ToList();
    }

    /// <summary>Der Zinnbarren (es gibt kein Werkzeugmaterial Zinn: Nummer des Kupferbarrens plus Metall).</summary>
    private static readonly ushort MfTinIngot = (ushort)(ItemIds.CopperIngot + (int)MfMetal.Tin);

    /// <summary>Die rohen Quader des Gegenstands, oder null; <see cref="Models.ItemForm"/> trennt sie gegen Flimmern und merkt sie.</summary>
    private static List<ModelBox>? BuildMaterial(ushort id)
    {
        var raw = MfRaw(id);
        // am Boden (Handelsgröße 0,4) soll jedes Ding noch zu erkennen sein: keine längste Kante unter MfMinLongest Pixeln
        return raw is { } r ? MfFit(r.Boxes, MathF.Max(r.Size, MfMinLongest)) : null;
    }

    /// <summary>Die kleinste längste Kante eines Gegenstands in Pixeln (16 sind ein Block): was kleiner gebaut war, lag am Boden als winziger Klecks.</summary>
    public const float MfMinLongest = 9f;

    /// <summary>Quader in Einheiten nach Belieben und die gewünschte längste Kante in Pixeln.</summary>
    private static (List<ModelBox> Boxes, float Size)? MfRaw(ushort id)
    {
        if (ObsidianForm(id) is { } glass) return glass; // Paket Ores (Content/Ores/Models.Ores.cs)
        if (ToolMaterials.Of(id) is { } made)
        {
            var (metal, part) = made;
            int s = ToolMaterials.SurfaceTile(metal), e = ToolMaterials.EdgeTile(metal);
            switch (part)
            {
                case MaterialPart.Ingot: return (MfIngot(s, e), 11.5f);
                case MaterialPart.Plate: return (StruckMetal(id, s, e), 11);
                case MaterialPart.Piece: return (MfWorkPiece(s, e), 11.5f);
                case MaterialPart.Arrowhead: return (MfMetalArrowhead(ToolMaterials.Get(metal).Style, s, e), 10);
                default: return null;
            }
        }
        int tin = MaterialFormParts.Tile(MaterialFormParts.TinSurface), tinEdge = MaterialFormParts.Tile(MaterialFormParts.TinEdge);
        if (id == MfTinIngot) return (MfIngot(tin, tinEdge), 11.5f);
        if (id == ItemIds.PigIron) return (MfPigIron(), 12);
        if (id == Content.OreIds.IronAnvilBase || id == Content.OreIds.IronAnvilTop) return (MfAnvilPart(MfMetal.Iron, id == Content.OreIds.IronAnvilTop), 11.5f);
        if (id is Content.OreIds.MeteorAnvilBase or Content.OreIds.MeteorAnvilTop) return (MfAnvilPart(MfMetal.MeteoricIron, id == Content.OreIds.MeteorAnvilTop), 11.5f);
        if (id is Content.OreIds.SteelAnvilBase or Content.OreIds.SteelAnvilTop) return (MfAnvilPart(MfMetal.Steel, id == Content.OreIds.SteelAnvilTop), 11.5f);
        if (id == ItemIds.BlisterSteel) return (MfBlisterBar(), 11);
        if (id == ItemIds.CopperWire) return (MfWireCoil(), 9.5f);
        if (id == ItemIds.Gear) return (MfWoodGear(), 9.5f);
        if (id == ItemIds.CastIronGear) return (MfCastGear(), 10.5f);
        if (id == ItemIds.CastIronPipe) return (MfCastPipe(), 11);
        if (id == ItemIds.Cart) return (MfCart(), 12);
        if (id == ItemIds.BandLink) return (MfBandLink(), 10.5f);
        if (id == ItemIds.FlintArrowhead) return (MfKnappedArrowhead(false), 10);
        if (id == ItemIds.StoneArrowhead) return (MfKnappedArrowhead(true), 10);
        if (id >= ItemIds.FlintHead0 && id < ItemIds.FlintHead0 + 5) return (StruckStone(id, id - ItemIds.FlintHead0, ground: false), 11);
        if (id >= ItemIds.StoneHead0 && id < ItemIds.StoneHead0 + 5) return (StruckStone(id, id - ItemIds.StoneHead0, ground: true), 11);
        foreach (var m in ArmorParts.AllMetals)
        {
            if (id == ArmorParts.ChainRings(m)) return (StruckRings(id, ToolMaterials.SurfaceTile(m), ToolMaterials.EdgeTile(m)), 10);
            if (ArmorParts.PlateletMetals.Contains(m) && id == ArmorParts.Platelets(m)) return (StruckPlatelet(id, ToolMaterials.SurfaceTile(m), ToolMaterials.EdgeTile(m)), 9);
        }
        if (id >= ItemIds.CrystalOre0 && id < ItemIds.CrystalOre0 + 12) return (MfCrystalOre((id - ItemIds.CrystalOre0) / 4, (id - ItemIds.CrystalOre0) % 4), 10.5f);
        return MfSoftOrRock(id);
    }

    private static int MfTile(int part) => MaterialFormParts.Tile(part);

    // ---------------- Helfer ----------------

    /// <summary>Unterteil (breiter Fuß mit Hals) oder Oberteil (Bahn mit Horn) eines Eisenambosses.</summary>
    private static List<ModelBox> MfAnvilPart(MfMetal metal, bool top)
    {
        int s = ToolMaterials.SurfaceTile(metal), e = ToolMaterials.EdgeTile(metal);
        return top
            ? [MfB(-7, 0, -3, 4, 4, 3, s), MfB(4, 1, -2, 7, 3, 2, e), MfB(7, 1.5f, -1, 10, 2.5f, 1, e), MfB(-3, -2, -2.5f, 2, 0, 2.5f, e)]
            : [MfB(-6, 0, -4.5f, 6, 3, 4.5f, e), MfB(-3.5f, 3, -2.5f, 3.5f, 7, 2.5f, s), MfB(-5, 7, -3.5f, 5, 9, 3.5f, e)];
    }

    private static ModelBox MfB(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1, int top = -1) =>
        new(x0, y0, z0, x1, y1, z1, tile, end, TopTile: top);

    /// <summary>Ein Quader, um (<paramref name="ox"/>, <paramref name="oy"/>, <paramref name="oz"/>) gedreht (erst X, dann Y, dann Z).</summary>
    private static ModelBox MfR(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float rx, float ry, float rz, float ox, float oy, float oz,
        int end = -1, int top = -1) =>
        new(x0, y0, z0, x1, y1, z1, tile, end, rx, ry, rz, ox, oy, oz, TopTile: top);

    /// <summary>
    /// Dreht alle Quader ab Nummer <paramref name="from"/> der Liste als Ganzes um einen Punkt. Gilt nur für Quader, die noch nicht gedreht sind
    /// (zwei Drehungen um verschiedene Punkte ließen sich nicht in einer ausdrücken).
    /// </summary>
    private static void MfTurn(List<ModelBox> list, int from, float rx, float ry, float rz, float ox, float oy, float oz)
    {
        for (int i = from; i < list.Count; i++)
        {
            var b = list[i];
            if (b.RotX != 0 || b.RotY != 0 || b.RotZ != 0) throw new InvalidOperationException($"MfTurn: Quader {i} ist schon gedreht");
            list[i] = b with { RotX = rx, RotY = ry, RotZ = rz, Ox = ox, Oy = oy, Oz = oz };
        }
    }

    /// <summary>
    /// Bringt die Form auf die gewünschte längste Kante (Pixel) und setzt die Mitte ihres umschließenden Kastens nach 8 | 8 | 8. Gedrehte Quader
    /// behalten ihre Drehung (Maßstab und Verschiebung gelten für Ecken und Drehpunkt gleich).
    /// </summary>
    private static List<ModelBox> MfFit(List<ModelBox> boxes, float longest)
    {
        var (x0, y0, z0, x1, y1, z1) = Bounds(boxes);
        float w = (x1 - x0) * 16, h = (y1 - y0) * 16, d = (z1 - z0) * 16;
        float k = longest / MathF.Max(w, MathF.Max(h, d));
        float cx = (x0 + x1) * 8, cy = (y0 + y1) * 8, cz = (z0 + z1) * 8;
        float X(float v) => 8 + (v - cx) * k;
        float Y(float v) => 8 + (v - cy) * k;
        float Z(float v) => 8 + (v - cz) * k;
        var result = new List<ModelBox>(boxes.Count);
        foreach (var b in boxes)
            result.Add(MfThicken(b with { X0 = X(b.X0), Y0 = Y(b.Y0), Z0 = Z(b.Z0), X1 = X(b.X1), Y1 = Y(b.Y1), Z1 = Z(b.Z1), Ox = X(b.Ox), Oy = Y(b.Oy), Oz = Z(b.Oz) }));
        return result;
    }

    /// <summary>Kein Quader ist dünner als <see cref="MfMinThick"/> Pixel (sonst flimmert er oder verschwindet beim Verkleinern): dünnere werden um ihre Mitte verdickt.</summary>
    private static ModelBox MfThicken(ModelBox b)
    {
        static (float, float) Grow(float lo, float hi) => hi - lo >= MfMinThick ? (lo, hi) : ((lo + hi) / 2 - MfMinThick / 2, (lo + hi) / 2 + MfMinThick / 2);
        var (x0, x1) = Grow(b.X0, b.X1);
        var (y0, y1) = Grow(b.Y0, b.Y1);
        var (z0, z1) = Grow(b.Z0, b.Z1);
        return b with { X0 = x0, X1 = x1, Y0 = y0, Y1 = y1, Z0 = z0, Z1 = z1 };
    }

    /// <summary>Die kleinste Dicke eines Quaders in Pixeln (die Vorgabe: nicht dünner als 0,4).</summary>
    public const float MfMinThick = 0.45f;

    private const float MfTan22 = 0.41421356f;

    /// <summary>
    /// Die vier Rechtecke eines Achtecks haben alle dieselben Ober- und Unterseiten: sie flimmerten gegeneinander, und <see cref="Separate(IReadOnlyList{ModelBox})"/>
    /// würde sie nacheinander so oft nach innen rücken, dass das letzte kaum noch Dicke hat. Darum wächst jedes um <see cref="MfStep"/> mehr als das vorige nach
    /// außen: die Flächen liegen verschieden, ohne dass etwas dünner wird (ein, zwei Zehntel Pixel Stufe sieht man nicht).
    /// </summary>
    private const float MfStep = 0.1f;

    /// <summary>Achteck als Scheibe in der X-Y-Ebene (Achse Z): vier Rechtecke von Fläche zu Fläche, bei 0, 45, 90 und 135 Grad.</summary>
    private static void MfDisc(List<ModelBox> list, float cx, float cy, float z0, float z1, float apothem, int tile, int end = -1)
    {
        float s = apothem * MfTan22;
        for (int k = 0; k < 4; k++)
            list.Add(MfR(cx - apothem, cy - s, z0 - k * MfStep, cx + apothem, cy + s, z1 + k * MfStep, tile, 0, 0, k * 45, cx, cy, (z0 + z1) / 2, end));
    }

    /// <summary>Achteck als liegende Scheibe in der X-Z-Ebene (Achse Y); <paramref name="top"/> für Ober- und Unterseite, <paramref name="turn"/> dreht sie um die Hochachse.</summary>
    private static void MfDiscFlat(List<ModelBox> list, float cx, float cz, float y0, float y1, float apothem, int tile, int top = -1, float turn = 0)
    {
        float s = apothem * MfTan22;
        for (int k = 0; k < 4; k++)
            list.Add(MfR(cx - apothem, y0 - k * MfStep, cz - s, cx + apothem, y1 + k * MfStep, cz + s, tile, 0, turn + k * 45, 0, cx, (y0 + y1) / 2, cz, -1, top));
    }

    /// <summary>Walze mit der Achse in X-Richtung (Rollen, Stoffballen, Rohre ohne Loch): vier Rechtecke, bei 0, 45, 90 und 135 Grad um X gedreht.</summary>
    private static void MfRoll(List<ModelBox> list, float x0, float x1, float cy, float cz, float apothem, int tile, int end = -1)
    {
        float s = apothem * MfTan22;
        for (int k = 0; k < 4; k++)
            list.Add(MfR(x0 - k * MfStep, cy - apothem, cz - s, x1 + k * MfStep, cy + apothem, cz + s, tile, k * 45, 0, 0, (x0 + x1) / 2, cy, cz, end));
    }

    /// <summary>Hohles Achteck (Rohr oder Reif) mit der Achse in X-Richtung: acht Wände, innen <paramref name="inner"/>, außen <paramref name="outer"/> Abstand von der Achse.</summary>
    private static void MfTubeX(List<ModelBox> list, float x0, float x1, float cy, float cz, float inner, float outer, int tile, int end = -1)
    {
        float s = outer * MfTan22;
        for (int k = 0; k < 8; k++)
            list.Add(MfR(x0, cy + inner, cz - s, x1, cy + outer, cz + s, tile, k * 45, 0, 0, (x0 + x1) / 2, cy, cz, end));
    }

    /// <summary>Hohles Achteck (Ring, Reif, Spule) in der X-Y-Ebene, Achse Z.</summary>
    private static void MfRing(List<ModelBox> list, float cx, float cy, float z0, float z1, float inner, float outer, int tile, float turn = 0, int end = -1)
    {
        float s = outer * MfTan22;
        for (int k = 0; k < 8; k++)
            list.Add(MfR(cx - s, cy + inner, z0, cx + s, cy + outer, z1, tile, 0, 0, k * 45 + turn, cx, cy, (z0 + z1) / 2, end));
    }

    /// <summary>Eine Zahl 0..1 aus Saat und Nummern, immer dieselbe (damit die Brocken nicht bei jedem Start anders aussehen).</summary>
    private static float MfRand(int seed, int a, int b) => (float)Hashing.Unit(seed, a, b, 77);
}
