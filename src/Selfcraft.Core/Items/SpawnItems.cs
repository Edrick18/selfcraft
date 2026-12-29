using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Pilzzucht: Gegenstände 1980–1999.</summary>
    public const ushort SpawnFrom = 1980, SpawnTo = 2000;

    /// <summary>Pilzbrut und ihr Steintopf: im Ansatz (offen), versiegelt und durchwachsen. Die Art steht in <see cref="ItemStack.Extra"/>.</summary>
    public const ushort Spawn = SpawnFrom, SpawnCrock = SpawnFrom + 1, SpawnCrockSealed = SpawnFrom + 2, SpawnCrockGrown = SpawnFrom + 3;
}

/// <summary>
/// Pilzbrut: Ein Pilz (oder eine Portion Brut), Trockengras und Wasser kommen in den abgestellten Steintopf, mit Bienenwachs oder Fett wird er dicht, dann wächst das
/// Geflecht hindurch. Gegenstände, was im Topf steht, und die Handgriffe daran; die Zahlen stehen in <see cref="ShroomFarm"/>.
/// </summary>
public static class SpawnItems
{
    /// <summary>Alle Gegenstände der Gruppe mit eigenem Körper. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.Spawn, ItemIds.SpawnCrock, ItemIds.SpawnCrockSealed, ItemIds.SpawnCrockGrown, .. GrowBags.Ids];

    public static bool Is(ushort id) => id >= ItemIds.SpawnFrom && id < ItemIds.SpawnFrom + Ids.Length;

    /// <summary>Ein Steintopf mit Brut darin, ob im Ansatz, versiegelt oder durchwachsen.</summary>
    public static bool IsCrock(ushort id) => id is ItemIds.SpawnCrock or ItemIds.SpawnCrockSealed or ItemIds.SpawnCrockGrown;

    public static IEnumerable<ItemDef> Defs()
    {
        int web = ShroomTiles.Tile(ShroomTiles.SpawnLump), stone = Meals.TileOf(Meals.TileStoneware);
        return
        [
            new(ItemIds.Spawn, "mushroom_spawn", "Pilzbrut", web),
            new(ItemIds.SpawnCrock, "crock_spawn_mix", "Steintopf mit Brutansatz", stone),
            new(ItemIds.SpawnCrockSealed, "sealed_crock_spawn", "Versiegelter Steintopf mit Pilzbrut", stone),
            new(ItemIds.SpawnCrockGrown, "crock_spawn", "Durchwachsener Steintopf", stone),
            .. GrowBags.Defs(),
        ];
    }

    /// <summary>Der Pilzkasten: ein flacher Kasten aus Brettern (die Menge ist vorläufig, Claude).</summary>
    public static IEnumerable<Recipe> Recipes() =>
        [new(3900, new ItemStack(BlockIds.ShroomBox, 1), [.. Enumerable.Repeat(Items.Recipes.AnyBoard, 5)]) { Shape = "#_#/###", Amounts = [2, 2, 1, 1, 1] }, .. GrowBags.Recipes()];

    // ---------------- Was darin steht ----------------

    private const int KindBits = 0xff, GrassShift = 8, GrassBits = 15, WaterBit = 1 << 12, SpawnBit = 1 << 13;

    /// <summary>Welche Art: bei der Brut und jedem Topf mit Brut; null, solange kein Pilz im Ansatz ist.</summary>
    public static Mushroom? KindOf(ItemStack s) => Is(s.Id) && (s.Extra & KindBits) is > 0 and var k && k <= Mushrooms.All.Count ? Mushrooms.All[k - 1] : null;

    /// <summary>So heißt die Art. Die ganze Pilzzucht (Fach, Infofeld, Lexikon) holt den Namen hier: Er wird je Welt gemischt, und was eine Art bewirkt, steht bei der Zucht nirgends.</summary>
    public static string NameOf(Mushroom kind) => kind.Name;

    /// <summary>Brut dieser Art.</summary>
    public static ItemStack Of(Mushroom kind, int count = 1) => new(ItemIds.Spawn, count, 0, kind.Index + 1);

    /// <summary>Trockengras im Ansatz, 0 bis <see cref="ShroomFarm.GrassPerCrock"/>.</summary>
    public static int GrassIn(ItemStack crock) => crock.Id == ItemIds.SpawnCrock ? crock.Extra >> GrassShift & GrassBits : 0;

    public static bool HasWater(ItemStack crock) => crock.Id == ItemIds.SpawnCrock && (crock.Extra & WaterBit) != 0;

    /// <summary>Alles darin: Der Topf lässt sich versiegeln.</summary>
    public static bool IsComplete(ItemStack crock) => KindOf(crock) is not null && GrassIn(crock) == ShroomFarm.GrassPerCrock && HasWater(crock);

    /// <summary>
    /// Was aus dem abgestellten Steintopf wird, wenn man mit <paramref name="held"/> darauf klickt, null: Es passt nicht hinein (oder nicht mehr). Die Reihenfolge ist gleich.
    /// <paramref name="used"/>: so viele Stück, beim Eimer so viele Liter.
    /// </summary>
    public static ItemStack? Fill(ItemStack crock, ItemStack held, out int used)
    {
        used = 0;
        if (held.IsEmpty || crock.Id is not (ItemIds.Crock or ItemIds.SpawnCrock)) return null;
        var (extra, data) = crock.Id == ItemIds.SpawnCrock ? (crock.Extra, crock.Data) : (0, 0);
        if (held.Id == ItemIds.DryGrass)
        {
            used = System.Math.Min(held.Count, ShroomFarm.GrassPerCrock - (extra >> GrassShift & GrassBits));
            extra += used << GrassShift;
        }
        else if (held.Id == ItemIds.BucketWater && !Larder.IsSeaWater(held))
        {
            if ((extra & WaterBit) == 0 && Barrels.LitersIn(held) >= ShroomFarm.WaterPerCrock) used = ShroomFarm.WaterPerCrock;
            extra |= WaterBit;
        }
        else if ((held.Id == ItemIds.Spawn ? KindOf(held) : Mushrooms.Of(held.Id)) is { } kind)
        {
            if ((extra & KindBits) == 0) used = 1;
            extra |= kind.Index + 1 | (held.Id == ItemIds.Spawn ? SpawnBit : 0);
            data = held.Data; // wie frisch er war, falls man ihn wieder herausnimmt
        }
        return used == 0 ? null : Clays.Like(crock, new ItemStack(ItemIds.SpawnCrock, 1, data, extra));
    }

    /// <summary>Räumt den offenen Ansatz wieder aus: Pilz oder Brut und das Trockengras kommen heraus, das Wasser ist verloren.</summary>
    public static IEnumerable<ItemStack> Emptied(ItemStack crock)
    {
        if (KindOf(crock) is { } kind)
            yield return (crock.Extra & SpawnBit) != 0 ? Of(kind) with { Data = crock.Data } : new ItemStack(kind.Id, 1, crock.Data);
        if (GrassIn(crock) is > 0 and var grass) yield return new ItemStack(ItemIds.DryGrass, grass);
    }

    /// <summary>Gehört dieses Stück in den Ansatz, auch wenn er davon schon genug hat?</summary>
    public static bool IsPart(ushort held) => held is ItemIds.DryGrass or ItemIds.BucketWater or ItemIds.Spawn || Mushrooms.Is(held);

    /// <summary>Arbeitet man mit <paramref name="held"/> an diesem abgestellten Steintopf? Dann isst man es dort nicht.</summary>
    public static bool Belongs(ItemStack crock, ushort held) =>
        crock.Id is ItemIds.Crock or ItemIds.SpawnCrock && IsPart(held) || crock.Id == ItemIds.SpawnCrock && Cooking.IsSealant(held);

    /// <summary>Versiegelt: Ab jetzt zählt die warme Zeit.</summary>
    public static ItemStack Seal(ItemStack crock) => Clays.Like(crock, new ItemStack(ItemIds.SpawnCrockSealed, 1, 0, crock.Extra & KindBits));

    /// <summary>Lässt den versiegelten Topf so viele Minuten in der Wärme stehen; am Ende ist er durchwachsen.</summary>
    public static ItemStack Grow(ItemStack crock, int minutes) =>
        crock.Id != ItemIds.SpawnCrockSealed ? crock
        : crock.Data + minutes >= ShroomFarm.CrockMinutes ? Clays.Like(crock, new ItemStack(ItemIds.SpawnCrockGrown, 1, 0, crock.Extra))
        : crock with { Data = crock.Data + minutes };

    /// <summary>Wie weit der versiegelte Topf durchwachsen ist, 0 bis 1.</summary>
    public static double Grown(ItemStack crock) => crock.Id switch
    {
        ItemIds.SpawnCrockSealed => System.Math.Min(1, crock.Data / (double)ShroomFarm.CrockMinutes),
        ItemIds.SpawnCrockGrown => 1,
        _ => 0,
    };

    /// <summary>Die Brut aus dem durchwachsenen Topf, so frisch, wie sie darin war.</summary>
    public static ItemStack TakeOut(ItemStack crock) => new(ItemIds.Spawn, ShroomFarm.SpawnPerCrock, crock.Data, crock.Extra);

    // ---------------- Haltbarkeit ----------------

    /// <summary>Stunden frisch, Stunden am Verderben und Verdorbenes je Stück (<see cref="Farming.Perish"/>); null: verdirbt nicht.</summary>
    public static (double Fresh, double Transition, double Rot)? Perish(ushort id) => id is ItemIds.Spawn or ItemIds.SpawnCrockGrown
        ? ((ShroomFarm.SpawnDays - ShroomFarm.SpawnFadeDays) * 24, ShroomFarm.SpawnFadeDays * 24, 0.5) : null;

    // ---------------- Texte ----------------

    /// <summary>Was an diesem Stück anders ist, in Schritten: Danach zeichnet und meldet der Server neu.</summary>
    public static int Look(ItemStack s) => s.Id == ItemIds.SpawnCrockSealed ? (int)(Grown(s) * 20) : GrowBags.Look(s);

    /// <summary>Art und Stand ohne den Namen, etwa „Steinpilz, zu 40 % durchwachsen“; null für alles andere.</summary>
    public static string? State(ItemStack s, string fresh = "")
    {
        if (!Is(s.Id)) return null;
        var parts = new List<string>();
        if (KindOf(s) is { } kind) parts.Add(NameOf(kind));
        if (s.Id == ItemIds.SpawnCrock)
        {
            if (GrassIn(s) > 0) parts.Add($"{GrassIn(s)} von {ShroomFarm.GrassPerCrock} {ItemRegistry.Get(ItemIds.DryGrass).Name}");
            if (HasWater(s)) parts.Add("Wasser");
        }
        if (s.Id == ItemIds.SpawnCrockSealed) parts.Add($"zu {System.Math.Min(99, (int)(Grown(s) * 100))} % durchwachsen");
        parts.AddRange(GrowBags.State(s));
        if (fresh.Length > 0) parts.Add(fresh);
        return string.Join(", ", parts);
    }

    /// <summary>Name mit Art und Stand (<see cref="ItemRegistry.Describe"/>), null für alles andere.</summary>
    public static string? Describe(ItemStack s, string fresh) =>
        State(s, fresh) is not { } state ? null : state.Length == 0 ? ItemRegistry.Get(s.Id).Name : $"{ItemRegistry.Get(s.Id).Name} ({state})";

    /// <summary>Wozu man es braucht (<see cref="ItemCatalog.OtherUses"/>), null für alles andere.</summary>
    public static string? Use(ushort id) => id switch
    {
        ItemIds.Spawn => "Trockengras, das ein Pilz durchwachsen hat: Damit zieht man neue Pilze derselben Art, und eine Portion reicht für den nächsten Steintopf",
        ItemIds.SpawnCrock => $"Es gehören hinein: ein Pilz oder eine Portion Brut, {ShroomFarm.GrassPerCrock} Trockengras und ein Liter Wasser. Dann mit Bienenwachs oder Fett versiegeln",
        ItemIds.SpawnCrockSealed => $"Darin wächst die Brut: {ShroomFarm.CrockDays:0} Tage über {Mycelium.WarmDay:0} °C. Kältere Zeit zählt nicht",
        BlockIds.ShroomBox => $"Auf den Boden stellen und mit Rechtsklick füllen: {ShroomFarm.CompostPerBox} Kompost und {ShroomFarm.ManurePerBox} Tiermist, dann eine Portion Pilzbrut, darüber eine Erde",
        ItemIds.SpawnCrockGrown => $"Abgestellt gibt er mit leerer Hand {ShroomFarm.SpawnPerCrock} Portionen Pilzbrut her, der Steintopf bleibt",
        _ => GrowBags.Use(id),
    };

    /// <summary>Wo es herkommt (<see cref="ItemCatalog.Source"/>), null für alles andere.</summary>
    public static string? Source(ushort id) => id switch
    {
        ItemIds.Spawn => $"Aus dem durchwachsenen Steintopf: ein Pilz, {ShroomFarm.GrassPerCrock} Trockengras und ein Liter Wasser, versiegelt und {ShroomFarm.CrockDays:0} Tage warm gestellt",
        _ when IsCrock(id) => "Entsteht am abgestellten Steintopf",
        _ => GrowBags.Source(id),
    };

    /// <summary>Steht dieses Verfahren auch für diesen Pilz? Aus jeder Art wird Brut, darum nennt es keine.</summary>
    public static bool Means(ProcessRecipe p, ushort id) => p.Output == ItemIds.Spawn && Mushrooms.Is(id);

    /// <summary>Für das Nachschlagewerk: Brut ansetzen.</summary>
    public static IEnumerable<ProcessRecipe> Processes()
    {
        yield return new ProcessRecipe(ContainerKind.GroundStorage, ItemIds.DryGrass, ItemIds.Spawn, ShroomFarm.GrassPerCrock, ShroomFarm.SpawnPerCrock, ItemIds.Crock,
            $"Im abgestellten Steintopf: ein Pilz beliebiger Art oder eine Portion Brut, {ShroomFarm.GrassPerCrock} Trockengras und ein Liter Wasser aus dem Eimer. Mit Bienenwachs oder Fett versiegeln "
            + $"und {ShroomFarm.CrockDays:0} Tage über {Mycelium.WarmDay:0} °C stehen lassen.", Place: "Im Steintopf", Deed: "wachsen lassen");
        foreach (var p in GrowBags.Processes()) yield return p;
    }
}
