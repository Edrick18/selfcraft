using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Teil eines Schranks: Unterteil mit Sockel, Mittelteil, Oberteil mit Kranz oder ein ganzes Schränkchen mit beidem.</summary>
public enum CabinetPart : byte { Bottom, Middle, Top, Whole }

/// <summary>Was vor den Fächern ist: nichts, Holztüren oder Türen mit Glas, je zu oder offen.</summary>
public enum CabinetDoors : byte { None, Solid, SolidOpen, Glass, GlassOpen }

/// <summary>
/// Schrank als Baukasten (Vintage Story: cabinet): Teile je Holz, elf Pixel tief, zwei Böden mit je vier Plätzen wie im Regal (<see cref="Shelves"/>). Die Türen
/// hängt man als eigenes Ding ein und wieder aus. Kennung = Holz × 80 + Teil × 20 + Türen × 4 + Richtung, in der die Wand liegt.
/// </summary>
public static class Cabinets
{
    public const int Parts = 4, DoorStates = 5, PerPart = DoorStates * 4, PerWood = Parts * PerPart;

    /// <summary>Tiefe des Körpers ohne die Türen und mit ihnen (Pixel ab der Wand).</summary>
    public const byte Depth = 11, DoorDepth = 12;

    /// <summary>Oberkanten der beiden Böden (Pixel), unten zuerst; der Abstand ist wie beim Regal ein halber Block.</summary>
    public const float LowBoard = 1.6f, HighBoard = 8.6f;

    /// <summary>Mitten der vier Plätze eines Bodens von links und ihre Mitte ab der Wand.</summary>
    public static readonly float[] GoodsAt = [2.9f, 6.3f, 9.7f, 13.1f];
    public const float GoodsDepth = 5.4f;

    public static bool Is(ushort id) => id is >= HandIds.Cabinet and < HandIds.Cabinet + HandIds.Woods * PerWood;

    public static int WoodOf(ushort id) => (id - HandIds.Cabinet) / PerWood;
    public static CabinetPart PartOf(ushort id) => (CabinetPart)((id - HandIds.Cabinet) % PerWood / PerPart);
    public static CabinetDoors DoorsOf(ushort id) => (CabinetDoors)((id - HandIds.Cabinet) % PerPart / 4);
    public static int FacingOf(ushort id) => (id - HandIds.Cabinet) & 3;

    public static ushort Make(int wood, CabinetPart part, int facing = 0, CabinetDoors doors = CabinetDoors.None) =>
        (ushort)(HandIds.Cabinet + wood * PerWood + (int)part * PerPart + (int)doors * 4 + (facing & 3));

    public static ushort With(ushort id, CabinetDoors doors) => Make(WoodOf(id), PartOf(id), FacingOf(id), doors);

    public static bool IsShut(ushort id) => Is(id) && DoorsOf(id) is CabinetDoors.Solid or CabinetDoors.Glass;

    /// <summary>Sieht man, was darin steht? Durch geschlossene Holztüren nicht.</summary>
    public static bool Shows(ushort id) => DoorsOf(id) != CabinetDoors.Solid;

    /// <summary>Der andere Zustand derselben Türen: aus zu wird offen und umgekehrt.</summary>
    public static CabinetDoors Swung(CabinetDoors doors) => doors switch
    {
        CabinetDoors.Solid => CabinetDoors.SolidOpen,
        CabinetDoors.SolidOpen => CabinetDoors.Solid,
        CabinetDoors.Glass => CabinetDoors.GlassOpen,
        CabinetDoors.GlassOpen => CabinetDoors.Glass,
        _ => doors,
    };

    /// <summary>Das eingehängte Türpaar als Gegenstand; 0 ohne Türen.</summary>
    public static ushort DoorItem(ushort id) => DoorsOf(id) switch
    {
        CabinetDoors.Solid or CabinetDoors.SolidOpen => (ushort)(HandIds.SolidDoor + WoodOf(id)),
        CabinetDoors.Glass or CabinetDoors.GlassOpen => (ushort)(HandIds.GlassDoor + WoodOf(id)),
        _ => (ushort)0,
    };

    private static readonly GateBox[][] Bodies = [.. Enumerable.Range(0, 4).SelectMany(f => new GateBox[][]
        { [Gates.Turn(f, new(0, 0, 0, 16, 16, Depth))], [Gates.Turn(f, new(0, 0, 0, 16, 16, DoorDepth))] })];

    /// <summary>Kasten samt den Waren, wie beim Regal: Der Blick darf nicht zwischen ihnen hindurch die Wand treffen.</summary>
    public static IReadOnlyList<GateBox> Boxes(ushort id) => Bodies[FacingOf(id) * 2 + (IsShut(id) ? 1 : 0)];

    private static readonly string[] PartNames = ["Schrankunterteil", "Schrankmittelteil", "Schrankoberteil", "Schränkchen"], PartKeys = ["bottom", "middle", "top", "whole"],
        DoorKeys = ["", "_solid", "_solid_open", "_glass", "_glass_open"];

    public static IEnumerable<BlockDef> Blocks()
    {
        for (int w = 0; w < HandIds.Woods; w++)
        for (int p = 0; p < Parts; p++)
        for (int d = 0; d < DoorStates; d++)
        for (int f = 0; f < 4; f++)
        {
            int planks = HomeIds.WoodTile(w);
            var (x0, z0, x1, z1) = Anvils.TurnRect(f, 0, 0, 16, d is 1 or 3 ? DoorDepth : Depth);
            yield return new BlockDef(Make(w, (CabinetPart)p, f, (CabinetDoors)d), $"cabinet_{PartKeys[p]}_{HomeIds.WoodKey(w)}{DoorKeys[d]}{(f == 0 ? "" : $"_{f}")}",
                $"{PartNames[p]} aus {HomeIds.WoodName(w)}", RenderKind.Model, true, 1.25f, Make(w, (CabinetPart)p), planks, planks, planks)
            {
                Material = BlockMaterial.Wood, Interactable = true, LightOpacity = 1, Box = ((byte)x0, 0, (byte)z0, (byte)x1, 16, (byte)z1),
            };
        }
    }

    /// <summary>
    /// Kennung beim Setzen: der Rücken vom Spieler weg oder an der angeklickten Wand; über, unter und neben einem anderen Teil richtet es sich nach ihm.
    /// </summary>
    public static ushort Placed(IBlockAccess world, BlockPos pos, ushort item, int look, int face)
    {
        int facing = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => look };
        if (face < 6)
        {
            var q = PowerNet.Step(pos, PowerNet.Opposite(face));
            if (world.GetBlock(q.X, q.Y, q.Z) is var beside && Is(beside)) facing = FacingOf(beside);
        }
        return Make(WoodOf(item), PartOf(item), facing);
    }

    // ---------------- Plätze ----------------

    /// <summary>
    /// Worauf der Blick zeigt, wie bei <see cref="Shelves.Aim"/>: Die Höhe zählt an der Vorderseite, die Spalte dort, wo der Blick auf die Reihe der Waren trifft.
    /// </summary>
    public static PlaceSpot Aim(BlockPos p, ushort id, Vec3d eye, Vec3d look, double distance)
    {
        var dir = look.Normalized();
        var at = eye + dir * distance;
        var (dx, dz) = Shelves.Out(FacingOf(id), 0, 1); // von der Wand weg
        double depth = (at.X - p.X - 0.5) * dx + (at.Z - p.Z - 0.5) * dz - (GoodsDepth / 16 - 0.5), speed = dir.X * dx + dir.Z * dz;
        if (speed < -1e-4 && depth > 0)
        {
            var deep = at + dir * (depth / -speed);
            at = new Vec3d(deep.X, at.Y, deep.Z);
        }
        return PlaceSpot.Of(at, p);
    }

    /// <summary>Welchen der acht Plätze der Punkt meint, oben links beginnend.</summary>
    public static int PlaceAt(ushort id, PlaceSpot spot)
    {
        double x = spot.X + 0.5, z = spot.Z + 0.5;
        for (int i = 0; i < FacingOf(id); i++) (x, z) = (z, 16 - x);
        int column = System.Math.Clamp((int)((x - 1.2) * Shelves.PlacesPerBoard / 13.6), 0, Shelves.PlacesPerBoard - 1);
        return column + (spot.Y >= HighBoard - 1 ? 0 : Shelves.PlacesPerBoard);
    }
}
