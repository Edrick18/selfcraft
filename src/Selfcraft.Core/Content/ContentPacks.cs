using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Alle Inhaltspakete und ihre Bereiche (docs/BEREICHE.md). Ein neues Paket kommt nur hier in die Liste, mit einer Nummer in <see cref="ContentId"/>; sonst
/// fasst kein Helfer diese Datei an.
/// </summary>
public static class ContentPacks
{
    /// <summary>So viele Pakete haben eigene Gegenstandsnummern. Ab da gehören die Nummern dem Kern (Brote, Wismutbronze), spätere Pakete bringen nur Blöcke.</summary>
    public const int ItemPacks = 21;
    /// <summary>Rezeptnummern der Pakete ab <see cref="ItemPacks"/>: hinter 10000 liegen ab 14300 auch Rezepte des Kerns.</summary>
    public const int BlockPackRecipesFrom = 16000;
    public const int ItemsPerPack = 200, BlocksPerPack = 200, RecipesPerPack = 200, ProbesPerPack = 100;
    public const int EntitiesPerPack = 10, ContainersPerPack = 3, ToolKindsPerPack = 4, SoundsPerPack = 20;
    public const int RecipesFrom = 10000, ProbesFrom = 5000, EntitiesFrom = 50, ContainersFrom = 199, ToolKindsFrom = 60, SoundsFrom = 1000;

    private static ContentPack[] _all =
    [
        new TradePack(), new RidingPack(), new WildlifePack(), new ToolsPack(), new WaterPack(), new OrchardPack(), new OresPack(), new ChemistryPack(), new BlastingPack(),
        new ClothingPack(), new WeatherPack(), new ChestsPack(), new ForagePack(), new WritingPack(), new ThrownPack(), new ProtectionPack(), new ExplorePack(), new ClassesPack(),
        new ModesPack(),
        new HeadsPack(),
        new DecoPack(),
        new MasonryPack(),
        new JoineryPack(),
        new FloraPack(),
        new TimberworkPack(),
        new FurnishPack(),
        new HomePack(),
        new HandcraftPack(),
        new HousePack(),
        new GardenPack(),
        new EpochPack(),
        new Animals.AnimalPack(),
        new Wool.WoolPack(),
        new SteelPack(),
        new Herdbook.HerdbookPack(),
        new SpanPack(),
        new LeisurePack(),
        new KilnPack(),
        new DyeingPack(),
        new PantryPack(),
        new PreservesPack(),
        new HearthPack(),
        new PipelinePack(),
        new TravelPack(),
        new RelicsPack(),
        new GamesPack(),
        new MusicPack(),
    ];

    /// <summary>Alle Pakete, in der Reihenfolge von <see cref="ContentId"/>.</summary>
    public static IReadOnlyList<ContentPack> All => _all;

    /// <summary>
    /// Nur für Tests: setzt ein Probepaket an die Stelle des Pakets mit derselben Nummer, für alles, was im Lauf fragt (Takt, Klick, Nachrichten, Spielstand, Besitzer).
    /// Die beim Start gesammelten Listen (Blöcke, Rezepte, Stapelgrößen, Kacheln) ändert das nicht; Gegenstände setzt <c>ItemRegistry.UseContentItemsForTest</c>.
    /// </summary>
    public static IDisposable UseForTest(ContentPack pack)
    {
        var before = _all;
        _all = [.. before];
        _all[(int)pack.Id] = pack;
        return new Undo(() => _all = before);
    }

    internal sealed class Undo(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }

    private static readonly int[] TileOffsets = Offsets();

    /// <summary>Alle Kacheln aller Pakete zusammen.</summary>
    public static int TileCount => TileOffsets[^1];

    public static int TileOffset(ContentId id) => TileOffsets[(int)id];

    private static int[] Offsets()
    {
        var at = new int[All.Count + 1];
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i].Id != (ContentId)i) throw new InvalidOperationException($"Paket {All[i].GetType().Name} steht an Stelle {i}, hat aber die Nummer {(int)All[i].Id}");
            at[i + 1] = at[i] + All[i].TileCount;
        }
        return at;
    }

    /// <summary>Das Paket mit dieser Nummer, oder null.</summary>
    public static ContentPack? Of(int number) => number >= 0 && number < All.Count ? All[number] : null;

    public static ContentPack Of(ContentId id) => All[(int)id];

    /// <summary>Wem eine Gegenstands- oder Blockkennung gehört, oder null, wenn sie in keinem Paketbereich liegt.</summary>
    public static ContentPack? Owner(ushort id) =>
        id is >= ItemIds.SecondRowFrom and < ItemIds.SecondRowFrom + ItemPacks * ItemsPerPack ? Of((id - ItemIds.SecondRowFrom) / ItemsPerPack)
        : id is >= BlockIds.ContentFrom and < BlockIds.ContentEnd ? Of((id - BlockIds.ContentFrom) / BlocksPerPack)
        : RelicIds.Is(id) || RelicIds.IsItem(id) ? Of(ContentId.Relics) // vor Furnish, aus dessen Reihe die Gegenstände abgezwackt sind
        : FurnishIds.Is(id) || id is >= FurnishIds.FirstItem and < FurnishIds.EndItem ? Of(ContentId.Furnish)
        : DyeingIds.Is(id) || DyeingIds.IsItem(id) ? Of(ContentId.Dyeing) // vor Homeware: Vorhänge und Kissen aus Seide
        : HomeIds.Is(id) || HomeIds.IsItem(id) ? Of(ContentId.Homeware)
        : HandIds.Is(id) || HandIds.IsItem(id) ? Of(ContentId.Handcraft)
        : HouseIds.Is(id) || HouseIds.IsItem(id) ? Of(ContentId.House)
        : MusicIds.Is(id) || MusicIds.IsItem(id) ? Of(ContentId.Music)
        : GardenIds.Is(id) || GardenIds.IsItem(id) ? Of(ContentId.Garden)
        : EpochIds.Is(id) || EpochIds.IsItem(id) ? Of(ContentId.Epochs)
        : Wool.WoolIds.Is(id) || Wool.WoolIds.IsItem(id) ? Of(ContentId.Wool) // vor dem trockenen Holz, dessen Bereich bis 29699 reicht
        : Herdbook.HerdbookPack.IsItem(id) ? Of(ContentId.Herdbook)
        : LateIds.Is(id) || LateIds.IsItem(id) || VariantIds.Is(id) || VariantIds.IsItem(id) ? Of(ContentId.Epochs)
        : SteelIds.Is(id) || SteelIds.IsItem(id) ? Of(ContentId.Steel)
        : SpanIds.Is(id) || SpanIds.IsItem(id) ? Of(ContentId.Spans)
        : LeisureIds.Is(id) || LeisureIds.IsItem(id) ? Of(ContentId.Leisure)
        : KilnIds.Is(id) || KilnIds.IsItem(id) ? Of(ContentId.Kiln)
        : HearthIds.Is(id) || HearthIds.IsItem(id) ? Of(ContentId.Hearth)
        : PantryIds.Is(id) || PantryIds.IsItem(id) ? Of(ContentId.Pantry)
        : PreserveIds.Is(id) || PreserveIds.IsItem(id) ? Of(ContentId.Preserves)
        : PipeIds.Is(id) || PipeIds.IsItem(id) ? Of(ContentId.Pipeline)
        : TravelIds.IsItem(id) ? Of(ContentId.Travel)
        : GameIds.Is(id) || GameIds.IsItem(id) ? Of(ContentId.Games)
        : Nature.Is(id) || NatureItems.Is(id) || Meadow.Is(id) || MeadowItems.Is(id) || DeadWood.Is(id) || DeadWoodItems.Is(id) || SinkPlants.Is(id) ? Of(ContentId.Flora)
        : Wardrobe.Is(id) ? Of(ContentId.Clothing)
        : CarvedLogs.Is(id) || OverlayItems.Is(id) ? Of(ContentId.Timberwork)
        : MetalItems.Is(id) || Metalwork.Is(id) ? Of(ContentId.Ores)
        : Animals.AnimalIds.IsItem(id) || Animals.AnimalIds.IsBlock(id) ? Of(ContentId.Animals)
        : Graves.Is(id) ? Of(ContentId.Masonry)
        : Riding.Curbs.IsItem(id) ? Of(ContentId.Riding)
        : FieldMachines.Is(id) || FieldItems.IsItem(id) ? Of(ContentId.Water)
        : MonsterLoot.IsItem(id) || MonsterLoot.IsBlock(id) ? Of(ContentId.Wildlife)
        : Modes.PoleItems.IsItem(id) ? Of(ContentId.Modes)
        : null;

    // ---------------- Sammeln ----------------

    /// <summary>
    /// Die Gegenstände der angegebenen Pakete, nach Kennung geordnet und geprüft: jeder im Bereich seines Pakets, keine Kennung und kein Kennwort zweimal.
    /// </summary>
    public static ItemDef[] ItemsOf(IEnumerable<ContentPack> packs, IEnumerable<string> takenKeys)
    {
        var keys = takenKeys.ToHashSet(StringComparer.Ordinal);
        var ids = new HashSet<ushort>();
        var all = new List<ItemDef>();
        foreach (var pack in packs)
        foreach (var d in pack.Items())
        {
            if (d.Id < pack.FirstItem || d.Id >= pack.FirstItem + pack.ItemSpan)
                throw new InvalidOperationException($"Gegenstand {d.Key} ({d.Id}) liegt außerhalb des Bereichs von Paket {pack.Key}: {pack.FirstItem}–{pack.FirstItem + pack.ItemSpan - 1}");
            if (!ids.Add(d.Id)) throw new InvalidOperationException($"Gegenstand {d.Key}: Kennung {d.Id} gibt es zweimal");
            if (!keys.Add(d.Key)) throw new InvalidOperationException($"Gegenstand {d.Key} ({d.Id}): dieses Kennwort gibt es schon");
            all.Add(d);
        }
        all.Sort((a, b) => a.Id.CompareTo(b.Id));
        return [.. all];
    }

    /// <summary>
    /// Die Blöcke aller Pakete, nach Kennung geordnet und geprüft: jeder im Bereich seines Pakets, keine Kennung und kein Kennwort zweimal
    /// (auch keines, das unter <paramref name="takenKeys"/> schon vergeben ist; Lagen und Zustände eines Blocks heißen wie überall „name_1“, „name_2“).
    /// </summary>
    public static BlockDef[] BlocksOf(IEnumerable<ContentPack> packs, IEnumerable<string> takenKeys)
    {
        var keys = takenKeys.ToHashSet(StringComparer.Ordinal);
        var all = new List<BlockDef>();
        foreach (var pack in packs)
        foreach (var b in pack.Blocks())
        {
            if (b.Id < pack.FirstBlock || b.Id >= pack.FirstBlock + pack.BlockSpan)
                throw new InvalidOperationException($"Block {b.Key} ({b.Id}) liegt außerhalb des Bereichs von Paket {pack.Key}: {pack.FirstBlock}–{pack.FirstBlock + pack.BlockSpan - 1}");
            if (!keys.Add(b.Key)) throw new InvalidOperationException($"Block {b.Key} ({b.Id}): dieses Kennwort gibt es schon");
            all.Add(b);
        }
        all.Sort((a, b) => a.Id.CompareTo(b.Id));
        for (int i = 1; i < all.Count; i++)
            if (all[i].Id == all[i - 1].Id) throw new InvalidOperationException($"Blockkennung {all[i].Id} gibt es zweimal");
        return [.. all];
    }

    /// <summary>Die Rezepte aller Pakete, je im Nummernbereich seines Pakets.</summary>
    public static IEnumerable<Recipe> Recipes()
    {
        foreach (var pack in All)
        foreach (var r in pack.Recipes())
            yield return r.Id >= pack.FirstRecipe && r.Id < pack.FirstRecipe + pack.RecipeSpan ? r
                : throw new InvalidOperationException($"Rezept {r.Id} liegt außerhalb des Bereichs von Paket {pack.Key}: {pack.FirstRecipe}–{pack.FirstRecipe + pack.RecipeSpan - 1}");
    }

    /// <summary>Farbe eines Pixels, wenn die Kachel einem Paket gehört, sonst null.</summary>
    public static (byte R, byte G, byte B, byte A)? Texel(int tile, int x, int y)
    {
        int at = tile - BlockRegistry.TileContent0;
        if (at < 0 || at >= TileCount) return null;
        int pack = 0;
        while (at >= TileOffsets[pack + 1]) pack++;
        return All[pack].Texel(at - TileOffsets[pack], x, y);
    }

    public static (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => Owner(id)?.Perish(id);

    /// <summary>Liest den Inhalt einer <see cref="MessageType.Content"/>-Nachricht: Paketnummer, Unterart, dann was das Paket schreibt.</summary>
    public static ContentMsg ReadMessage(BinaryReader r)
    {
        byte pack = r.ReadByte(), kind = r.ReadByte();
        var msg = Of(pack)?.ReadMessage(kind, r) ?? throw new InvalidDataException($"Unbekannte Paketnachricht {pack}/{kind}");
        return (byte)msg.Pack == pack && msg.Kind == kind ? msg : throw new InvalidDataException($"Paketnachricht {pack}/{kind} wurde als {(int)msg.Pack}/{msg.Kind} gelesen");
    }
}
