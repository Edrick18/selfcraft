using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Bauteile (<see cref="Shapes"/>: Treppen, Halbblöcke und Schornsteine, <see cref="Roofs"/>: Dächer): was beide gemeinsam haben.</summary>
public static class Built
{
    public static bool Is(ushort id) => id >= BlockIds.ShapesFrom && (Shapes.Is(id) || Roofs.Is(id));

    /// <summary>Der Gegenstand zum Block, sonst die Kennung selbst.</summary>
    public static ushort ItemOf(ushort id) => Shapes.Is(id) ? Shapes.ItemOf(id) : Roofs.Is(id) ? Roofs.ItemOf(id) : id;

    /// <summary>Hält das Bauteil einen Raum dicht wie eine Wand (Keller, Wärme)? Durch die offene Hälfte von Treppen und Halbblöcken geht <see cref="Rooms.Find"/> weiter.</summary>
    public static bool ClosesRoom(ushort id) => Is(id);

    /// <summary>Deckt das Bauteil die ganze Breite des Blocks zu, so dass darunter kein Himmel zu sehen ist?</summary>
    public static bool CoversSky(ushort id) => Is(id) && BlockRegistry.Opacity(id) >= LightRegion.MaxLight;

    /// <summary>
    /// Hält das Bauteil etwas, das daran hängt oder darauf steht (Fackel, Lampe, Kabel, Leiter)? <paramref name="dir"/> zeigt von dem Ding zum
    /// Bauteil (<see cref="PowerNet.Dirs"/>). Treppen und Halbblöcke halten nur an einer ganzen Seite. −1: Richtung unbekannt, dann zählt
    /// mit <paramref name="side"/> jede ganze Wandseite, sonst die Oberseite.
    /// </summary>
    public static bool Holds(IBlockAccess world, BlockPos p, ushort id, bool side, int dir = -1)
    {
        if (!Shapes.Is(id)) return true;
        if (dir >= 0) return Shapes.FaceFull(world, p, id, dir ^ 1);
        if (!side) return Shapes.FaceFull(world, p, id, 2);
        foreach (int d in (ReadOnlySpan<int>)[0, 1, 4, 5])
            if (Shapes.FaceFull(world, p, id, d)) return true;
        return false;
    }

    /// <summary>
    /// Wo Licht durch das Bauteil geht (<see cref="LightRegion"/>): offene Viertel aller sechs Seiten, vier Bits je Seite in der Reihenfolge
    /// oben, unten, +X, −X, +Z, −Z (<see cref="Shapes.Gaps"/>); <paramref name="near"/> liest Nachbarn. Was darüber von oben kein
    /// Himmelslicht hindurchlässt, braucht dazu <see cref="BlockDef.LightOpacity"/> 15.
    /// </summary>
    public static int Gaps(ushort id, Func<int, int, int, ushort> near) =>
        Shapes.IsGlassSlab(id) ? AllGaps
        : Shapes.Is(id) ? Shapes.Gaps(Shapes.Octants(id, Shapes.Mask(id, near))) : Roofs.Is(id) ? Roofs.Gaps(id, Roofs.Mask(id, near)) : AllGaps;

    private const int AllGaps = (1 << 24) - 1;

    /// <summary>Kurztext im Nachschlagewerk.</summary>
    public static string Help(ushort id) => Shapes.Is(id) ? Items.ShapeItems.Help(id) : Roofs.Is(id) ? Items.RoofingItems.Help(id) : BuildBlocks.Help(id);
}

/// <summary>
/// Blöcke, an denen Körper und Blick nur das trifft, was wirklich da ist: Bauteile, Möbel, Ablagen, Schmuck und die Platte des Versetzers. Jede Gruppe nennt ihre
/// Kästen, hier steht, was damit geschieht (wie bei <see cref="Glazing"/>).
/// </summary>
public static class Bodies
{
    public static readonly GateBox[] Whole = [new(0, 0, 0, 16, 16, 16)];

    public static bool Is(ushort id) => Fences.Is(id) || id >= BlockIds.MasonryFrom && (Built.Is(id) || Decor.HasBody(id) || Furniture.HasBody(id) || Shelves.HasBody(id) || Rails.Is(id) || Hives.HasBody(id) || Wrecks.HasBody(id) || Clutter.HasBody(id) || Content.Explore.ExploreIds.IsVersetzer(id) || Content.DecoShelf.Is(id) || Content.TimberworkPack.HasBody(id) || Content.HomeIds.IsRailing(id) || Content.Cabinets.Is(id) || Content.HouseShapes.HasBoxes(id));

    /// <summary>Woran der Block einen Körper aufhält und was der Blick trifft, in Pixeln.</summary>
    public static IReadOnlyList<GateBox> Boxes(IBlockAccess world, BlockPos p, ushort id) =>
        Content.Explore.ExploreIds.IsVersetzer(id) ? Content.Explore.ExploreIds.Plate
        : Content.DecoShelf.Is(id) ? [Content.DecoShelf.Box(id)]
        : Content.TimberworkPack.HasBody(id) ? Content.TimberworkPack.Boxes(world, p, id)
        : Content.HomeIds.IsRailing(id) ? Content.HomeShapes.Boxes(world, p, id)
        : Content.Cabinets.Is(id) ? Content.Cabinets.Boxes(id)
        : Content.HouseShapes.HasBoxes(id) ? Content.HouseShapes.Boxes(world, p, id)
        : Shapes.Is(id) ? Shapes.Boxes(world, p, id) : Roofs.Is(id) ? Roofs.Boxes(world, p, id) : Decor.HasBody(id) ? Decor.Boxes(world, p, id)
        : Furniture.HasBody(id) ? Furniture.Boxes(world, p, id) : Shelves.HasBody(id) ? Shelves.Boxes(world, p, id)
        : Rails.Is(id) ? Rails.Boxes(id) : Hives.HasBody(id) ? Hives.Boxes(id) : Wrecks.HasBody(id) ? Wrecks.Boxes(id) : Clutter.HasBody(id) ? Clutter.Boxes(id) : Fences.Is(id) ? Fences.Boxes(world, p, id) : Whole;

    /// <summary>Was der Blick trifft; nur durch den groben Zaun sieht man hindurch, wo er einen Körper aufhält.</summary>
    private static IReadOnlyList<GateBox> Sight(IBlockAccess world, BlockPos p, ushort id) => Fences.Is(id) ? Fences.SightBoxes(world, p, id) : Boxes(world, p, id);

    /// <summary>Rahmen um alles, was man an diesem Block anvisieren kann.</summary>
    public static GateBox Frame(IBlockAccess world, BlockPos p, ushort id)
    {
        var b = Sight(world, p, id);
        return new(b.Min(k => k.X0), b.Min(k => k.Y0), b.Min(k => k.Z0), b.Max(k => k.X1), b.Max(k => k.Y1), b.Max(k => k.Z1));
    }

    /// <summary>Berührt der Quader (Weltkoordinaten, Grenzen ausschließlich) den Block an dieser Stelle?</summary>
    public static bool SolidIn(IBlockAccess world, ushort id, int x, int y, int z, double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
    {
        foreach (var b in Boxes(world, new BlockPos(x, y, z), id))
            if (Gates.Touches(b, x, y, z, minX, minY, minZ, maxX, maxY, maxZ)) return true;
        return false;
    }

    /// <summary>Trifft ein Strahl (Ursprung im Block gemessen) den Block? Wie <see cref="Gates.Hit"/>.</summary>
    public static (int Nx, int Ny, int Nz, double T)? Hit(IBlockAccess world, BlockPos p, ushort id, Vec3d origin, Vec3d dir)
    {
        (int, int, int, double T)? best = null;
        foreach (var b in Sight(world, p, id))
            if (Gates.Enter(b, origin, dir) is { } h && (best is null || h.T < best.Value.T)) best = h;
        return best;
    }

    /// <summary>Hat der Block oben eine ganze, ebene Fläche, auf der etwas stehen kann, das Halt braucht? Der Schornstein hat dort sein Loch.</summary>
    public static bool TopFull(IBlockAccess world, BlockPos p, ushort id) =>
        Is(id) && BlockRegistry.IsSolid(id) && !Shapes.IsChimney(id) && Boxes(world, p, id).Any(b => b is { X0: 0, Z0: 0, X1: 16, Y1: 16, Z1: 16 });
}

/// <summary>
/// Wohin ein Setzen genau zielte: der Punkt auf der angeklickten Seite, in Pixeln (0–15) des Blocks, in den gesetzt wird. Danach richten
/// sich Halbblöcke (obere oder untere Hälfte) und Treppen kopfüber.
/// </summary>
public readonly record struct PlaceSpot(byte X, byte Y, byte Z)
{
    /// <summary>Unbekannt (alte Aufrufe, Tests): die Mitte unten.</summary>
    public static readonly PlaceSpot None = new(8, 0, 8);

    public ushort Pack() => (ushort)(X | Y << 4 | Z << 8);

    public static PlaceSpot Unpack(ushort v) => new((byte)(v & 15), (byte)(v >> 4 & 15), (byte)(v >> 8 & 15));

    /// <summary>Der Punkt <paramref name="at"/> (Weltkoordinaten) im Block <paramref name="p"/>, an den Rand geschoben, wenn er knapp daneben liegt.</summary>
    public static PlaceSpot Of(Vec3d at, BlockPos p)
    {
        static byte Px(double v) => (byte)System.Math.Clamp((int)System.Math.Floor(v * 16), 0, 15);
        return new(Px(at.X - p.X), Px(at.Y - p.Y), Px(at.Z - p.Z));
    }
}
