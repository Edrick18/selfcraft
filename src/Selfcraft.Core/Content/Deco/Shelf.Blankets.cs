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

    public static int Count => All.Length;

    public static ushort Of(int k) => (ushort)(First + k);

    public static bool Is(ushort id) => id >= First && id < First + All.Length;

    /// <summary>Die Zahl, die über die Leitung geht: 0 keine Decke, sonst die Nummer der Decke plus eins.</summary>
    public static byte Code(ItemStack worn) => !worn.IsEmpty && Is(worn.Id) ? (byte)(worn.Id - First + 1) : (byte)0;

    public static Blanket? ByCode(byte code) => code >= 1 && code <= All.Length ? All[code - 1] : null;
}
