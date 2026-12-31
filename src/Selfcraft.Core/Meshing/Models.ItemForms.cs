using Selfcraft.Core.Items;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Formen aus Quadern für die übrigen Gegenstände, wie bei Werkzeugen (<c>Models.Tools.cs</c>), Schilden und Heilmitteln (<c>Models.Healing.cs</c>):
/// statt eines ein Pixel dicken, aus dem Symbol ausgestanzten Bildes. Fünf Gruppen, je mit eigener Datei (Nahrung <c>Models.FormsFood.cs</c>, Gefäße
/// <c>…FormsVessel.cs</c>, Stoffe <c>…FormsMaterial.cs</c>, Rüstung <c>…FormsArmor.cs</c>, Pflanzen <c>…FormsPlant.cs</c>); jede baut in <c>Build&lt;Gruppe&gt;</c> aus
/// der Gegenstandsnummer die rohen Quader, hier werden sie gegen Flimmern getrennt (<see cref="Separate(IReadOnlyList{ModelBox})"/>) und gemerkt.
/// <see cref="Item"/> hängt sie nach den Werkzeugen, Schilden und Heilmitteln ein, vor dem Ausstanzen.
/// </summary>
public static partial class Models
{
    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>?> ItemFormCache = new();

    /// <summary>Die Form eines Gegenstands der fünf Gruppen in Pixeln von der Blockecke (Mitte 8 | 8 | 8), oder null, wenn er keine eigene hat.</summary>
    public static IReadOnlyList<ModelBox>? ItemForm(ushort itemId)
    {
        lock (Lock)
        {
            if (ItemFormCache.TryGetValue(itemId, out var cached)) return cached;
            var raw = ContentPacks.Owner(itemId)?.ItemForm(itemId) ?? (MoreTiles.IsItem(itemId) ? GlazeForm(itemId) : null) ?? BuildFood(itemId) ?? BuildVessel(itemId) ?? BuildMaterial(itemId) ?? BuildArmor(itemId) ?? BuildPlant(itemId) ?? BuildCoil(itemId) ?? BuildWireDrum(itemId) ?? BuildBoards(itemId) ?? BuildNails(itemId) ?? BuildBits(itemId) ?? BuildCutting(itemId) ?? BuildShroomFarm(itemId);
            // Ausgestopfte Fische sind schon um die Blockmitte entflimmert (TrophyShape); um die Ecke gerechnet rückten ihre fast parallelen
            // Flossenstrahlen wieder zusammen
            float around = Content.TrophyIds.IsStuffed(itemId) || Content.Herdbook.Trophies.Is(itemId) ? -8 : 0;
            return ItemFormCache[itemId] = raw is { Count: > 0 } ? Separate(raw, 4, around, []) : null;
        }
    }

    /// <summary>Ob der Gegenstand irgendeine eigene Form hat (Werkzeug, Schild, Heilmittel, eine der fünf Gruppen), sonst wird sein Bild ausgestanzt.</summary>
    public static bool HasForm(ushort itemId) =>
        Modern.GroupOf(itemId) is not null || Tool(itemId) is not null || Shield(itemId) is not null || HealingForm(itemId) is not null || ItemForm(itemId) is not null;

    /// <summary>Ob der Gegenstand noch als ausgestanztes Bild gezeichnet wird (flach und ohne eigene Form).</summary>
    public static bool IsExtruded(ushort itemId) => LookOf(itemId) == ItemLook.Flat && !HasForm(itemId);
}
