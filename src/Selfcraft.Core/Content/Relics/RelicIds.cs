using Selfcraft.Core.Audio;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was aus einem Fossil wird: Knochen, Schale oder Abdruck.</summary>
public enum FossilFamily { Bone, Shell, Print }

/// <summary>Wie weit ein Fossil freigelegt ist.</summary>
public enum FossilStage { Buried, Carved, Dusty, Clean }

/// <summary>
/// Kennungen des Pakets Relics (docs/BEREICHE.md: Blöcke 60700–60999, Gegenstände 25312–25449, Rezepte 57100–57299) und die Fragen an sie: Baustoffe der Wracks,
/// versunkene Kisten, Fossilien im Gestein, Skelettteile, Wandstücke und Sockel. Sie stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class RelicIds
{
    public const ushort First = 60700, End = 61000, FirstItem = 25312, EndItem = 25450;
    public const int FirstRecipe = 57100, RecipeCount = 200, FirstProbe = 12450;

    // ---------------- Baustoffe der Wracks (jeder hat eine gemeißelte Fassung, MoreCuts) ----------------

    public const ushort ShipPlanks = First, GrownPlanks = First + 1, ShipFrame = First + 2, RustPlate = First + 3, GrownPlate = First + 4, Canvas = First + 5,
        IcyPlanks = First + 6, Terracotta = First + 7, StuffEnd = First + 8;

    /// <summary>Kiste am Meeresgrund, steht mitten im Wasser: verschlossen und geöffnet, je vier Richtungen.</summary>
    public const ushort SeaChest = First + 10, SeaChestOpen = First + 14, SeaChestEnd = First + 18;

    /// <summary>Sockel aus Holz, Stein und Marmor.</summary>
    public const ushort Plinth = First + 20;
    public const int Plinths = 3;

    // ---------------- Fossilien im Gestein: Gestein · 12 + Art · 4 + Stufe ----------------

    public const ushort Fossil = First + 30;
    public const int Families = 3, Stages = 4;

    /// <summary>Gesteine, in denen Fossilien liegen: Kalkstein, Sandstein, Schiefer, Schieferton.</summary>
    public static readonly ushort[] Hosts = [BlockIds.Limestone, BlockIds.Sandstone, BlockIds.Slate, MoreRocks.Shale];

    public const int HostCount = 4;
    public const ushort FossilEnd = Fossil + HostCount * Families * Stages;

    // ---------------- Wandstücke und Skelettteile, je vier Richtungen ----------------

    public const ushort Wall = First + 80;
    public const int WallKinds = 8;
    public const ushort WallEnd = Wall + WallKinds * 4;

    public const ushort Part = First + 120;
    public const int Parts = 19;
    public const ushort PartEnd = Part + Parts * 4;

    // ---------------- Gegenstände ----------------

    /// <summary>Pinsel aus Knochen und Borsten; Bruchstück eines zerschlagenen Fossils.</summary>
    public const ushort Brush = FirstItem, Shard = FirstItem + 1, LastItem = Shard;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End;
    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;
    public static bool IsStuff(ushort id) => id is >= ShipPlanks and < StuffEnd;
    public static bool IsPlating(ushort id) => id is RustPlate or GrownPlate;

    public static bool IsSeaChest(ushort id) => id is >= SeaChest and < SeaChestEnd;
    public static bool IsShutSeaChest(ushort id) => id is >= SeaChest and < SeaChestOpen;
    public static bool IsPlinth(ushort id) => id is >= Plinth and < Plinth + Plinths;

    public static bool IsFossil(ushort id) => id is >= Fossil and < FossilEnd;
    public static ushort HostOf(ushort fossil) => Hosts[(fossil - Fossil) / (Families * Stages)];
    public static FossilFamily FamilyOf(ushort fossil) => (FossilFamily)((fossil - Fossil) / Stages % Families);
    public static FossilStage StageOf(ushort fossil) => (FossilStage)((fossil - Fossil) % Stages);
    public static ushort FossilId(int host, FossilFamily family, FossilStage stage) => (ushort)(Fossil + (host * Families + (int)family) * Stages + (int)stage);
    public static ushort WithStage(ushort fossil, FossilStage stage) => (ushort)(fossil - (int)StageOf(fossil) + (int)stage);

    public static bool IsWall(ushort id) => id is >= Wall and < WallEnd;
    public static int WallKindOf(ushort id) => (id - Wall) / 4;
    public static ushort WallOf(int kind) => (ushort)(Wall + kind * 4);

    public static bool IsPart(ushort id) => id is >= Part and < PartEnd;
    public static int PartOf(ushort id) => (id - Part) / 4;
    public static ushort PartId(int part, int facing = 0) => (ushort)(Part + part * 4 + (facing & 3));

    /// <summary>Was sich in der Vitrine, an der Wand und auf dem Sockel zeigen lässt.</summary>
    public static bool IsShowpiece(ushort id) => IsWall(id) || IsPart(id);

    private static bool IsFaced(ushort id) => IsSeaChest(id) || IsWall(id) || IsPart(id);

    public static ushort FacingBase(ushort id) => !IsFaced(id) ? (ushort)0 : IsSeaChest(id) ? (ushort)(id - (id - SeaChest) % 4) : IsWall(id) ? (ushort)(id - (id - Wall) % 4) : (ushort)(id - (id - Part) % 4);

    public static int FacingOf(ushort id) => id - FacingBase(id);

    /// <summary>
    /// Der Gegenstand zu einem Block: nach Norden gerichtet. Fossilien im Gestein und versunkene Kisten hat man nie in der Hand; wer sie zerschlägt, behält Bruchstücke und Planken.
    /// </summary>
    public static ushort ItemOf(ushort id) => IsSeaChest(id) ? ShipPlanks : IsFossil(id) ? Shard : IsFaced(id) ? FacingBase(id) : id;

    /// <summary>Hängt an der Wand oder reiht sich an das Skelett daneben: die Richtung bestimmt das Paket.</summary>
    public static bool PlacesItself(ushort id) => IsShowpiece(id);

    public static SoundGround GroundOf(ushort id) => id is RustPlate or GrownPlate ? SoundGround.Metal : id is Canvas ? SoundGround.Cloth
        : IsStuff(id) && id != Terracotta || IsSeaChest(id) || id == Plinth ? SoundGround.Wood : Is(id) ? SoundGround.Stone : SoundGround.None;
}
