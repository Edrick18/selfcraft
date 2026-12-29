using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Muschelformen (Vintage Story: seashell.json). Die Reihenfolge steckt in den Kennungen.</summary>
public enum ShellForm : byte { Scallop, Sundial, Turritella, Clam, Conch, Starfish, Volute }

/// <summary>Die Muschelfarben, ebenso.</summary>
public enum ShellColour : byte { Latte, Plain, Seafoam, Purple, Cinnamon, Turquoise }

/// <summary>Die Blöcke des Pakets Flora (ab 19600) und was der Kern über sie wissen muss.</summary>
public static class FloraIds
{
    public const ushort First = BlockIds.ContentFrom + (int)ContentId.Flora * ContentPacks.BlocksPerPack;

    // ---------------- Tropen ----------------
    public const ushort TreeFernTrunk = First, TreeFernCrownYoung = First + 1, TreeFernCrown = First + 2, TallFern = First + 3;
    public const ushort Rafflesia = First + 4, RafflesiaBrown = First + 5;
    public const ushort Croton0 = First + 10;
    public const int CrotonColours = 8;

    // ---------------- Wüste ----------------
    public const ushort SaguaroStem = First + 20, SaguaroArms = First + 21, SaguaroTop = First + 22, SaguaroBloom = First + 23, SaguaroRipe = First + 24;
    public const ushort SilverTorch = First + 25;
    /// <summary>Je vier Richtungen.</summary>
    public const ushort CowSkull = First + 30, Ribcage = First + 34;

    // ---------------- Strand ----------------
    public const ushort Shell0 = First + 40;
    public const int ShellForms = 7, ShellColours = 6;

    // ---------------- Ranken und Papyrus ----------------
    /// <summary>Vier Richtungen: die Wand liegt in Richtung der Nummer.</summary>
    public const ushort WildVine = First + 90;
    public const ushort Papyrus = First + 100, PapyrusInWater = First + 101, PapyrusCut = First + 102, PapyrusCutInWater = First + 103;

    // ---------------- Eis ----------------
    public const ushort GlacierIce = First + 110, PackedGlacierIce = First + 111;

    public static ushort Croton(int colour) => (ushort)(Croton0 + colour);
    public static ushort Shell(ShellForm form, ShellColour colour) => (ushort)(Shell0 + (int)form * ShellColours + (int)colour);

    public static bool Is(ushort id) => id >= First && id < First + ContentPacks.BlocksPerPack;
    public static bool IsCroton(ushort id) => id >= Croton0 && id < Croton0 + CrotonColours;
    public static bool IsShell(ushort id) => id >= Shell0 && id < Shell0 + ShellForms * ShellColours;
    public static (ShellForm Form, ShellColour Colour) ShellOf(ushort id) => ((ShellForm)((id - Shell0) / ShellColours), (ShellColour)((id - Shell0) % ShellColours));
    public static bool IsSaguaro(ushort id) => id >= SaguaroStem && id <= SaguaroRipe;
    public static bool IsWildVine(ushort id) => id >= WildVine && id < WildVine + 4;
    public static bool IsPapyrus(ushort id) => id >= Papyrus && id <= PapyrusCutInWater;

    /// <summary>Stehende Säulen aus Blöcken: fehlt ein Glied, fallen die darüber.</summary>
    public static bool IsColumn(ushort id) => IsSaguaro(id) || id is TreeFernTrunk or TreeFernCrownYoung or TreeFernCrown;

    /// <summary>Sticht, wer dagegenläuft.</summary>
    public static bool Stings(ushort id) => IsSaguaro(id) || id == SilverTorch;

    /// <summary>Wächst nach einer Weile weiter (Zeitgeber, <c>GameServer.Flora.cs</c>).</summary>
    public static bool Grows(ushort id) => id is SaguaroTop or SaguaroBloom or PapyrusCut or PapyrusCutInWater or BlockIds.TuleCut;

    /// <summary>Hat vier Richtungen: erste Kennung, sonst 0.</summary>
    public static ushort FacingBase(ushort id) =>
        id >= CowSkull && id < CowSkull + 4 ? CowSkull : id >= Ribcage && id < Ribcage + 4 ? Ribcage : IsWildVine(id) ? WildVine : (ushort)0;

    /// <summary>Gibt es nur in der Welt, nicht als Gegenstand: Baumfarn und Saguaro, Rippen (geben Knochen), Pflanzen im Wasser und Stoppeln.</summary>
    public static bool WorldOnly(ushort id) => IsColumn(id) || FacingBase(id) == Ribcage || id is PapyrusInWater or PapyrusCut or PapyrusCutInWater;

    /// <summary>So viele Abwandlungen baut der Mesher je Stelle (gedreht und verschieden groß), 1 für ein festes Modell.</summary>
    public static int Variants(ushort id) => !Is(id) ? 1
        : id is TreeFernCrown or TreeFernCrownYoung or TallFern or Rafflesia or RafflesiaBrown or SilverTorch or SaguaroArms or Papyrus or PapyrusInWater || IsCroton(id) || IsShell(id) ? 8
        : IsWildVine(id) ? 8
        : id is SaguaroStem or SaguaroTop or SaguaroBloom or SaguaroRipe or PapyrusCut or PapyrusCutInWater ? 4
        : 1;
}
