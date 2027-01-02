using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen des Pakets Preserves (docs/BEREICHE.md: Blöcke 56750–56999, Gegenstände 27150–27299, Rezepte 56300–56499, Behälterarten 122/123) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class PreserveIds
{
    public const ushort First = 56750, End = 57000, FirstItem = 27150, EndItem = 27300;
    public const int FirstRecipe = 56300, RecipeCount = 200, FirstProbe = 12250;

    // ---------------- Gegenstände ----------------

    /// <summary>
    /// Einmachglas: leer; gefüllt und offen; mit Gummiring auf dem Rand; Bügeldeckel zu; Bügeldeckel zu, aber ohne Ring; mit Korken; Korken mit Wachs. Was darin ist, steht in
    /// <see cref="ItemStack.Extra"/> (<see cref="Canning"/>).
    /// </summary>
    public const ushort Jar = FirstItem, JarOpen = Jar + 1, JarRing = Jar + 2, JarClosed = Jar + 3, JarLoose = Jar + 4, JarCork = Jar + 5, JarWaxed = Jar + 6;

    /// <summary>Einmachgummi, Deckel mit Bügel, Korken, verzinntes Eisenblech.</summary>
    public const ushort Ring = FirstItem + 7, Lid = FirstItem + 8, Cork = FirstItem + 9, Tinplate = FirstItem + 10;

    /// <summary>Konservendose: leer; Deckel dazu; gefüllt und offen; mit aufgelegtem Deckel; verschlossen; ausgelöffelt.</summary>
    public const ushort Can = FirstItem + 11, CanLid = FirstItem + 12, CanOpen = FirstItem + 13, CanLidded = FirstItem + 14, CanSealed = FirstItem + 15, CanUsed = FirstItem + 16;

    public const ushort Label = FirstItem + 17, Opener = FirstItem + 18, TinCup = FirstItem + 19, LastItem = TinCup;

    // ---------------- Blöcke ----------------

    /// <summary>Einkochkessel und Druckkessel, je leer, mit Wasser, in Betrieb (es kocht, es steht Druck darauf).</summary>
    public const ushort Bath = First, Cooker = First + 3, KettleEnd = First + 6;

    /// <summary>Falzmaschine in vier Richtungen, die Welle sitzt hinten.</summary>
    public const ushort Seamer = First + 10;

    /// <summary>Laterne aus einer leeren Dose.</summary>
    public const ushort CanLantern = First + 14;

    // ---------------- Behälter ----------------

    public const ContainerKind KettleKind = (ContainerKind)128, SeamerKind = (ContainerKind)129;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End;
    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsKettle(ushort id) => id is >= Bath and < KettleEnd;
    public static bool IsCooker(ushort id) => id is >= Cooker and < KettleEnd;
    public static bool IsSeamer(ushort id) => id is >= Seamer and < Seamer + 4;

    /// <summary>0 leer, 1 mit Wasser, 2 in Betrieb.</summary>
    public static int KettleState(ushort id) => (id - Bath) % 3;

    public static ushort WithState(ushort kettle, int state) => (ushort)(kettle - KettleState(kettle) + state);

    /// <summary>Ein Glas oder eine Dose mit etwas darin.</summary>
    public static bool IsFilled(ushort id) => id is >= JarOpen and <= JarWaxed or >= CanOpen and <= CanSealed;

    public static bool IsJar(ushort id) => id is >= Jar and <= JarWaxed;
    public static bool IsCan(ushort id) => id is Can or >= CanOpen and <= CanUsed;

    /// <summary>Dosen mit ebenem Deckel, und leere ineinander: Davon stehen am Boden drei übereinander.</summary>
    public static bool IsStacked(ushort id) => id is Can or CanSealed;

    /// <summary>Zu: hält dicht oder soll es jedenfalls.</summary>
    public static bool IsShut(ushort id) => id is JarClosed or JarLoose or JarCork or JarWaxed or CanLidded or CanSealed;

    public static ushort FacingBase(ushort id) => IsSeamer(id) ? Seamer : (ushort)0;

    public static ushort ItemOf(ushort id) => IsKettle(id) ? WithState(id, 0) : IsSeamer(id) ? Seamer : id;

    public static bool IsKind(ContainerKind kind) => kind is KettleKind or SeamerKind;

    public static ContainerKind KindOf(ushort id) => IsKettle(id) ? KettleKind : IsSeamer(id) ? SeamerKind : ContainerKind.None;

    public static SoundGround GroundOf(ushort id) => Is(id) ? SoundGround.Metal : IsJar(id) ? SoundGround.Glass : SoundGround.None;
}
