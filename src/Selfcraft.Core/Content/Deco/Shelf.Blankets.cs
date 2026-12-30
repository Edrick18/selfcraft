using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Wie eine Satteldecke gemustert ist (auf dem Tier und als Gegenstand).</summary>
public enum BlanketLook : byte
{
    /// <summary>Rohes Fell mit ausgefranstem Rand.</summary>
    Hide,

    /// <summary>Glattes Tuch mit Saum.</summary>
    Plain,

    /// <summary>Ein breiter Streifen längs.</summary>
    Banded,

    /// <summary>Karos.</summary>
    Plaid,

    /// <summary>Saum und gestickte Rauten.</summary>
    Embroidered,

    /// <summary>Doppelstreifen und Fransen.</summary>
    Fringed,

    /// <summary>Winkel, die zum Kopf zeigen.</summary>
    Chevron,

    /// <summary>Vorn die eine Farbe, hinten die andere.</summary>
    Halved,

    /// <summary>Viele schmale Streifen quer.</summary>
    Striped,

    /// <summary>Hermelin: ein breiter heller Rand mit dunklen Schwänzchen, innen Samt.</summary>
    Ermine,

    /// <summary>Damast: große Ranken im selben Ton, goldener Saum.</summary>
    Damask,

    /// <summary>Verstreute Sterne.</summary>
    Starred,

    /// <summary>Aus Flicken genäht.</summary>
    Patchwork,
}

/// <summary>Eine Satteldecke: Name, Muster, Grundfarbe, Saum und Zierde (0xRRGGBB).</summary>
public sealed record Blanket(string Key, string Name, BlanketLook Look, int Body, int Hem, int Trim);

/// <summary>
/// Satteldecken fürs Reittier (Vintage Story: hoovedwearables-blanket): ein eigener Platz am Tier unter dem Sattel, sie ist reine Zierde.
/// Gebaut sind die neun, die man dort selbst herstellen kann, und die Wolldecke vom Händler.
/// </summary>
public static class DecoBlankets
{
    public const ushort First = 24150;

    /// <summary>So viele Stück passen in einen Stapel (Vintage Story: maxstacksize 8).</summary>
    public const int Stack = 8;

    public static readonly Blanket[] All =
    [
        new("blanket_hide", "Rohhaut-Satteldecke", BlanketLook.Hide, 0x8B6A48, 0x5A4028, 0xB09070),
        new("blanket_linen", "Leinen-Satteldecke", BlanketLook.Plain, 0xBFB49A, 0x8C7F66, 0xA89C80),
        new("blanket_earth", "Erdfarbene Satteldecke", BlanketLook.Banded, 0x70503A, 0x4A3424, 0x485E7E),
        new("blanket_commoner", "Bäuerliche Satteldecke", BlanketLook.Banded, 0x2F2B29, 0x1E1B1A, 0x6E4E36),
        new("blanket_plaid", "Blau karierte Satteldecke", BlanketLook.Plaid, 0x45597A, 0x33405A, 0x9A9690),
        new("blanket_azure", "Azurbestickte Satteldecke", BlanketLook.Embroidered, 0x3E6084, 0x2A415C, 0x8FB6C8),
        new("blanket_green", "Grün bestickte Satteldecke", BlanketLook.Embroidered, 0x55683C, 0x394826, 0xBC9C50),
        new("blanket_chateau", "Schloss-Satteldecke", BlanketLook.Embroidered, 0xCFC4A8, 0x6E2E30, 0x8E3C3C),
        new("blanket_herder", "Rentierhirten-Satteldecke", BlanketLook.Fringed, 0x93473C, 0x46587A, 0xD8CEB4),
        new("blanket_wool", "Warme Woll-Satteldecke", BlanketLook.Fringed, 0xC9BA98, 0x8A5A38, 0xA4602E),
    ];

    /// <summary>
    /// Die Decken des Pakets Homeware, nach den Trachten der Vorlage (merchant, messenger, squire, prince, king, deepnoble, lackey, alchemist, survivor) und eine eigene für
    /// Jäger. Kennungen ab <see cref="HomeIds.Blanket"/>; über die Leitung zählen sie hinter den ersten zehn weiter.
    /// </summary>
    public static readonly Blanket[] More =
    [
        new("blanket_merchant", "Kaufmanns-Satteldecke", BlanketLook.Striped, 0x2F4F4E, 0x8C6A34, 0xB98D4A),
        new("blanket_messenger", "Kurier-Satteldecke", BlanketLook.Chevron, 0x8F3A30, 0x3B2B28, 0xD9C9A2),
        new("blanket_squire", "Knappen-Satteldecke", BlanketLook.Halved, 0x4B6A86, 0x2E2C34, 0xCDBF9C),
        new("blanket_prince", "Prinzen-Satteldecke", BlanketLook.Damask, 0x2E3F78, 0xC9A24B, 0x5C6FA8),
        new("blanket_king", "Königs-Satteldecke", BlanketLook.Ermine, 0x6E1F2C, 0xE6DFCF, 0xCFA24A),
        new("blanket_noble", "Hochadels-Satteldecke", BlanketLook.Damask, 0x4A2A52, 0xB8B4A6, 0x7E5A8C),
        new("blanket_lackey", "Lakaien-Satteldecke", BlanketLook.Striped, 0x9A9488, 0x4E4A48, 0x5C6470),
        new("blanket_alchemist", "Alchemisten-Satteldecke", BlanketLook.Starred, 0x26303E, 0x7A5A2C, 0xD8B860),
        new("blanket_patched", "Geflickte Satteldecke", BlanketLook.Patchwork, 0x7D6A4E, 0x54432F, 0x9A5A3C),
        new("blanket_hunter", "Jäger-Satteldecke", BlanketLook.Chevron, 0x4A5A34, 0x6A4A2C, 0xB08A4E),
    ];

    /// <summary>Alle Decken als Gegenstände.</summary>
    public static IEnumerable<ushort> Every => Enumerable.Range(0, All.Length + More.Length).Select(i => ByIndex(i));

    private static ushort ByIndex(int i) => i < All.Length ? Of(i) : (ushort)(HomeIds.Blanket + i - All.Length);

    public static int Count => All.Length;

    public static ushort Of(int k) => (ushort)(First + k);

    public static bool Is(ushort id) => id >= First && id < First + All.Length || HomeIds.IsBlanket(id);

    /// <summary>Die Zahl, die über die Leitung geht: 0 keine Decke, sonst die Nummer der Decke plus eins.</summary>
    public static byte Code(ItemStack worn) => worn.IsEmpty || !Is(worn.Id) ? (byte)0
        : (byte)(HomeIds.IsBlanket(worn.Id) ? All.Length + worn.Id - HomeIds.Blanket + 1 : worn.Id - First + 1);

    public static Blanket? ByCode(byte code) => code == 0 || code > All.Length + More.Length ? null : code <= All.Length ? All[code - 1] : More[code - 1 - All.Length];
}
