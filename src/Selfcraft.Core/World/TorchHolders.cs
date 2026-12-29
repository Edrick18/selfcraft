using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>Was in einem Fackelhalter steckt.</summary>
public enum HolderState : byte { Empty, Lit, Unlit }

/// <summary>
/// Eine Art Fackelhalter: aus welchem Metall (null: der alte aus Ruinen). Ihre Kennungen liegen hintereinander ab <see cref="First"/>:
/// leer, mit brennender und mit erloschener Fackel, je in vier Wandrichtungen.
/// </summary>
public sealed record HolderKind(string Key, string Name, Metal? Metal)
{
    /// <summary>Die erste Kennung (leer, an der Nordwand); zugleich der Gegenstand.</summary>
    public ushort First { get; init; }
}

/// <summary>
/// Fackelhalter (Vorbild Vintage Story): hängen an der Wand, eine Fackel darin brennt ewig; nur Nässe (Regen, Wasser) löscht sie. Aus jedem Metall, dazu
/// ein alter, den man nicht bauen kann (für spätere Ruinen). Die Richtung zeigt zur Wand (0 = Norden −Z, 1 = Osten +X, 2 = Süden +Z,
/// 3 = Westen −X).
/// </summary>
public static class TorchHolders
{
    public const byte Light = 14;
    private const int Turns = 4;

    /// <summary>Kennungen je Art: drei Zustände zu je vier Richtungen.</summary>
    public const int Variants = 3 * Turns;

    public static readonly HolderKind[] Kinds = Number(
    [
        new("copper_torch_holder", "Kupferner Fackelhalter", Items.Metal.Copper),
        new("tin_torch_holder", "Zinnerner Fackelhalter", Items.Metal.Tin),
        new("bronze_torch_holder", "Bronzener Fackelhalter", Items.Metal.Bronze),
        new("iron_torch_holder", "Eiserner Fackelhalter", Items.Metal.Iron),
        new("steel_torch_holder", "Stählerner Fackelhalter", Items.Metal.Steel),
        new("old_torch_holder", "Alter Fackelhalter", null),
    ]);

    private static HolderKind[] Number(HolderKind[] kinds)
    {
        for (int i = 0; i < kinds.Length; i++) kinds[i] = kinds[i] with { First = (ushort)(BlockIds.HolderFrom + i * Variants) };
        return kinds;
    }

    /// <summary>Der Halter aus Messing: eigene Nummern (Paket Furnish), sonst wie die anderen.</summary>
    public static readonly HolderKind Brass = new("brass_torch_holder", "Messing-Fackelhalter", Items.Metal.Brass) { First = Content.FurnishIds.BrassHolder };

    /// <summary>Der alte Halter aus Ruinen.</summary>
    public static HolderKind Old => Kinds[^1];

    public static int Count => Kinds.Length * Variants;

    public static bool Is(ushort id) => id >= BlockIds.HolderFrom && id < BlockIds.HolderFrom + Count || Content.FurnishIds.IsBrassHolder(id);

    public static HolderKind? Of(ushort id) => !Is(id) ? null : Content.FurnishIds.IsBrassHolder(id) ? Brass : Kinds[(id - BlockIds.HolderFrom) / Variants];

    public static HolderState StateOf(ushort id) => Of(id) is { } kind ? (HolderState)((id - kind.First) / Turns) : HolderState.Empty;

    public static int FacingOf(ushort id) => (id - (Content.FurnishIds.IsBrassHolder(id) ? Content.FurnishIds.BrassHolder : BlockIds.HolderFrom)) % Turns;

    public static ushort Make(HolderKind kind, HolderState state, int facing) => (ushort)(kind.First + (int)state * Turns + (facing & 3));

    /// <summary>Derselbe Halter an derselben Wand mit anderem Inhalt.</summary>
    public static ushort With(ushort id, HolderState state) => Make(Of(id)!, state, FacingOf(id));

    public static bool IsLit(ushort id) => Is(id) && StateOf(id) == HolderState.Lit;

    public static bool IsUnlit(ushort id) => Is(id) && StateOf(id) == HolderState.Unlit;

    /// <summary>Die Fackel als Gegenstand, die drinsteckt; 0 = leer oder kein Halter.</summary>
    public static ushort TorchIn(ushort id) => !Is(id) ? (ushort)0 : StateOf(id) switch
    {
        HolderState.Lit => BlockIds.Torch,
        HolderState.Unlit => BlockIds.TorchUnlit,
        _ => (ushort)0,
    };

    // Eigene Kacheln im freien Teil der Herd-Werkstoffe (TextureAtlas.Holders.cs): je Art ein Symbol, blankes Zinn, Rost
    public const int TileIcon0 = BlockRegistry.TileHolder0, TileTin = TileIcon0 + 6, TileRust = TileTin + 1,
        TileCopper = TileRust + 1, TileBronze = TileCopper + 1, TileIron = TileBronze + 1;

    /// <summary>Kachel des Symbols im Inventar.</summary>
    public static int IconTile(HolderKind kind) => kind == Brass ? TileOf(kind) : TileIcon0 + System.Array.FindIndex(Kinds, k => k.Key == kind.Key);

    /// <summary>Kachel des Halters (auch die Splitter beim Abbauen): das Metall, beim alten Rost.</summary>
    public static int TileOf(HolderKind kind) => kind.Metal switch
    {
        null => TileRust,
        Items.Metal.Tin => TileTin, // Zinn ist kein Werkzeugmaterial und hat darum keine Fläche in ToolMaterials
        // Kupfer und Bronze als glattes Blech: die körnigen Werkzeugflächen machten aus den kleinen Teilen Geröll
        Items.Metal.Copper => TileCopper,
        Items.Metal.Bronze => TileBronze,
        Items.Metal.Iron => TileIron,
        Items.Metal.Brass => Content.FurnishPack.PlaqueTile(Items.Metal.Brass),
        { } metal => ToolMaterials.SurfaceTile(metal),
    };

    /// <summary>Kasten in Pixeln (Halter und Fackel an der Wand, für den Umriss).</summary>
    public static (byte X0, byte Y0, byte Z0, byte X1, byte Y1, byte Z1) Box(int facing) => (facing & 3) switch
    {
        0 => (5, 2, 0, 11, 15, 8),
        1 => (8, 2, 5, 16, 15, 11),
        2 => (5, 2, 8, 11, 15, 16),
        _ => (0, 2, 5, 8, 15, 11),
    };
}
