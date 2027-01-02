using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Modes;

/// <summary>
/// Prüft, was eine Vorlage über eine Stelle behauptet, und macht es harmlos. Eine Vorlage kann aus einer anderen Welt, einer anderen Fassung oder aus
/// fremder Hand kommen; in den Takt des Servers darf davon nur, was ein Spieler auch selbst hinstellen könnte.
/// </summary>
public static class CutoutCheck
{
    private const int MaxSlots = 512, MaxInside = 512;

    /// <summary>Was an den Angaben nicht stimmt, oder null.</summary>
    public static string? Wrong(ushort id, CellMore m)
    {
        const string broken = "Die Vorlage ist beschädigt.";
        if (m.Shape is not null && !Chiseled.Is(id)) return broken;
        if (m.Water > 7 || m.Water >= 0 && !Chiseled.Is(id)) return broken;
        if (m.Inlay != 0 && !Constructs.Keeps(id)) return broken;
        if (m.Overlays is { } six && !Mosaics.Sound(six)) return broken;
        if (m.SignPaint > Dyes.Count || m.PostPigment > Dyes.Count || m.Blanket > Shades.Count) return broken;
        if (m.Box is { } box)
        {
            if (box.Slots is null || box.Slots.Count > MaxSlots || m.Goods.Count > MaxSlots) return broken;
            foreach (var s in box.Slots.Concat(m.Goods.SelectMany(g => g.Inside ?? [])))
                if (s is null) return broken;
                else if (s.Id != 0 && !ItemRegistry.Known(s.Id)) return $"Die Vorlage enthält einen unbekannten Gegenstand ({s.Id}).";
            foreach (var g in m.Goods)
                if (g.Inside is { Count: > MaxInside } || g.Gun is { } parts && (parts.Count > 32 || parts.Any(p => p is not { Length: 2 })) || g.Pages is { Count: > 256 }
                    || WrongPicture(g) || g.Leaves is { } leaves && (leaves.Count > PictureStore.AlbumPages || leaves.Any(l => l is not { Leaves: null, Inside: [{ } item] } || !StudioIds.FitsAlbum(item.Id) || WrongPicture(l)))) return broken;
        }
        return null;
    }

    private static bool WrongPicture(CarriedGoods g) =>
        g.Picture is { } data && (g.Kind is < 0 or > (int)PictureKind.Map || data.Length != PictureStore.Length((PictureKind)g.Kind));

    /// <summary>
    /// Nur der Inhalt, die Schrift und die Regeln: Feuer, Garzeiten und halbfertige Arbeit beginnen von vorn, Mengen bleiben im Rahmen, und was zu dem
    /// Block gar nicht gehört, fällt weg.
    /// </summary>
    public static CellMore Neutral(ushort id, CellMore m) => m with
    {
        Overlays = m.Overlays is null ? null : Mosaics.Where(m.Overlays, e => Overlays.Holds(id, e)),
        Box = m.Box is null ? null : Neutral(id, m.Box),
        SignPaint = Signs.IsWritable(id) ? m.SignPaint : (byte)0,
        Post = m.Post is not null && WritingIds.IsFoot(id) ? SignpostData.Clean(m.Post) : null,
        Blanket = Sleeping.IsFoot(id) ? m.Blanket : -1,
    };

    private static SavedContainer? Neutral(ushort id, SavedContainer box)
    {
        var kind = ContainerRules.KindOf(id);
        if (kind == ContainerKind.None || (ContainerKind)box.Kind != kind) return null;
        var bag = Bags.OfBlock(id);
        var clean = SavedContainer.From(bag is null ? new BlockContainer(default, kind) : new BlockContainer(default, bag));
        clean.Slots = [.. box.Slots.Select(Neutral)];
        clean.Text = Signs.Clean(box.Text) is { Length: > 0 } text ? text : null;
        if (kind == ContainerKind.Shelf) clean.Spots = box.Spots is { Count: <= Shelves.ShelfMost } ? [.. box.Spots] : null; // der Server prüft jede Lage (GameServer.ShelfSpace.cs)
        if (kind == ContainerKind.ControlBox) (clean.Setting, clean.Setting2) = (box.Setting, box.Setting2); // beim Benutzen geprüft (ControlRule.Of)
        return clean;
    }

    public static SavedContainer.SavedStack Neutral(SavedContainer.SavedStack s) => s.Id == 0 || s.Count <= 0 || Forging.IsPiece(s.Id) ? new() : new()
    {
        Id = s.Id, Count = System.Math.Clamp(s.Count, 1, System.Math.Max(1, ItemRegistry.MaxStack(s.Id))),
        Data = System.Math.Max(0, s.Data), Hue = s.Hue,
        Extra = GunItems.Of(s.Id) is not null ? GunState.WithBuild(new ItemStack(s.Id, 1, 0, s.Extra), 0).Extra // die Munition darin bleibt
            : HasNumber(s.Id) ? 0 : s.Extra, // Nummern gelten nur in ihrer eigenen Welt; was dahinter steckt, steht in CarriedGoods
    };

    /// <summary>Steht im Gegenstand nur die Nummer von etwas, das der Server anderswo führt?</summary>
    public static bool HasNumber(ushort id) => Bags.Is(id) || id == ItemIds.StorageCell || ArmorParts.IsAssembled(id) || WritingIds.IsWritable(id) || GunItems.Of(id) is not null
        || StudioIds.HasPicture(id) || StudioIds.HasText(id) || id == StudioIds.Album;
}
