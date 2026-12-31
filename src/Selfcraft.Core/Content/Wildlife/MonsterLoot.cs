using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Beute der Monster und was man daraus macht. Jede Art hat einen eigenen Stoff und eine Trophäe; aus jedem Stoff wird etwas, das es sonst nicht gibt, aber nichts,
/// was eine Epoche erspart: Hilfen für Wege, Höhlen und Bauten. Gegenstände 29800–29879, Blöcke 51700–51799, Rezepte 54500–54599 (docs/BEREICHE.md); Texte,
/// Formen und Kacheln hängen am Paket Wildlife. Mengen und Zeiten vorläufig, von Claude; Regeln in <c>GameServer.MonsterLoot.cs</c>.
/// </summary>
public static class MonsterLoot
{
    public const ushort FirstItem = 29800, EndItem = 29880, FirstBlock = 51700, EndBlock = 51800;
    public const int FirstRecipe = 54500;

    // Stoffe
    public const ushort Slime = FirstItem, Claw = FirstItem + 1, Ear = FirstItem + 2, Core = FirstItem + 3, Tongue = FirstItem + 4, Resin = FirstItem + 5,
        Rime = FirstItem + 6, Heartroot = FirstItem + 7, Gill = FirstItem + 8, Glaze = FirstItem + 9;

    // Was man daraus macht
    public const ushort MudCoat = FirstItem + 20, TapClaw = FirstItem + 21, EarTrumpet = FirstItem + 22, QuakeStone = FirstItem + 23, TongueHook = FirstItem + 24,
        RimeStone = FirstItem + 25, GrowthBrew = FirstItem + 26, GillBag = FirstItem + 27;

    // Trophäen, in der Reihenfolge von Kinds
    public const ushort Trophy = FirstItem + 40;

    /// <summary>Dornenstreu, gebundener Sand, Lockurne.</summary>
    public const ushort Caltrops = FirstBlock, BoundSand = FirstBlock + 1, LureUrn = FirstBlock + 2, LastBlock = LureUrn;

    /// <summary>Alle Monster mit Trophäe. Nur hinten anfügen: Die Reihenfolge legt Kennungen und Kacheln fest.</summary>
    public static readonly EntityKind[] Kinds =
    [
        EntityKind.Mudwalker, EntityKind.Crawler, EntityKind.Spitter, EntityKind.Scurrier, EntityKind.Hulk,
        EntityKind.Bogmaw, EntityKind.Duneplow, EntityKind.Rimestilt, EntityKind.Stumpling, EntityKind.Palegill, EntityKind.Urnback,
    ];

    /// <summary>So oft lässt ein Monster seine Trophäe zurück.</summary>
    public const double TrophyChance = 0.1;

    /// <summary>So viele Kacheln braucht die Beute: zwei für Stoffe und Geräte, sechs für die Farben der Trophäen.</summary>
    public const int LootTiles = 2, TrophyTiles = 6, SandTile = LootTiles + TrophyTiles, TileCount = SandTile + 1;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;
    public static bool IsBlock(ushort id) => id is >= FirstBlock and <= LastBlock;

    public static ushort TrophyOf(EntityKind kind) => (ushort)(Trophy + System.Array.IndexOf(Kinds, kind));

    /// <summary>Von welchem Monster diese Trophäe ist, sonst null.</summary>
    public static EntityKind? TrophyKind(ushort id) => id >= Trophy && id < Trophy + Kinds.Length ? Kinds[id - Trophy] : null;

    /// <summary>Der Stoff, den es nur von dieser Art gibt.</summary>
    public static ushort StuffOf(EntityKind kind) => kind switch
    {
        EntityKind.Mudwalker => Slime,
        EntityKind.Crawler => Claw,
        EntityKind.Spitter => ItemIds.Thorn,
        EntityKind.Scurrier => Ear,
        EntityKind.Hulk => Core,
        EntityKind.Bogmaw => Tongue,
        EntityKind.Duneplow => Resin,
        EntityKind.Rimestilt => Rime,
        EntityKind.Stumpling => Heartroot,
        EntityKind.Palegill => Gill,
        EntityKind.Urnback => Glaze,
        _ => 0,
    };

    /// <summary>Was man aus dem Stoff dieser Art macht.</summary>
    public static ushort MadeFrom(EntityKind kind) => kind switch
    {
        EntityKind.Mudwalker => MudCoat,
        EntityKind.Crawler => TapClaw,
        EntityKind.Spitter => Caltrops,
        EntityKind.Scurrier => EarTrumpet,
        EntityKind.Hulk => QuakeStone,
        EntityKind.Bogmaw => TongueHook,
        EntityKind.Duneplow => BoundSand,
        EntityKind.Rimestilt => RimeStone,
        EntityKind.Stumpling => GrowthBrew,
        EntityKind.Palegill => GillBag,
        EntityKind.Urnback => LureUrn,
        _ => 0,
    };

    /// <summary>Geräte und Mittel, die ein Rechtsklick benutzt.</summary>
    public static bool IsUsed(ushort id) => id is >= MudCoat and <= GillBag;

    // ---------------- Wirkung ----------------

    /// <summary>Schlicktarnung: So lange (Sekunden) bemerken einen Monster erst auf <see cref="MudSense"/> statt auf 16 Blöcke. Wasser wäscht sie ab.</summary>
    public const double MudSeconds = 300, MudSense = 7;

    /// <summary>Klopfklaue: So tief hört man einen Hohlraum hinter der Wand.</summary>
    public const int TapDepth = 12;

    /// <summary>Lauschtrichter: So weit hört man Monster.</summary>
    public const double EarReach = 32;

    /// <summary>Bebenstein: Umkreis, Betäubung, Schwung und Pause.</summary>
    public const double QuakeReach = 5, QuakeStun = 1.5, QuakePush = 9, QuakePause = 8;

    /// <summary>Zungenhaken: So weit holt er Liegendes heran.</summary>
    public const double HookReach = 10;

    /// <summary>Reifstein: Umkreis, in dem Wasser gefriert, und wie lange (Sekunden) das Eis hält.</summary>
    public const double FreezeReach = 2.3, FreezeSeconds = 60;

    /// <summary>Kiemenbeutel: So lange (Sekunden) geht unter Wasser die Luft nicht aus.</summary>
    public const double GillSeconds = 180;

    /// <summary>Dornenstreu: Schaden je Sekunde, Tempo darin und wie oft sie sticht, bis sie platt getreten ist.</summary>
    public const float CaltropDamage = 1;
    public const double CaltropPace = 0.45;
    public const int CaltropPricks = 12;

    /// <summary>Lockurne: So weit lockt sie, und so viele Schläge hält sie aus.</summary>
    public const double LureReach = 14;
    public const int LureBlows = 8;

    // ---------------- Tabellen ----------------

    private static int Tile(int k) => ContentPacks.Of(ContentId.Wildlife).FirstTile + ButterflyTextures.Count + k;

    public static int FirstTile => Tile(0);

    public static IEnumerable<ItemDef> Defs()
    {
        yield return new(Slime, "monster_slime", "Zäher Schlick", Tile(0));
        yield return new(Claw, "monster_stone_claw", "Kluftkralle", Tile(0));
        yield return new(Ear, "monster_ear", "Huscherohr", Tile(0));
        yield return new(Core, "monster_stone_core", "Bebenkern", Tile(0));
        yield return new(Tongue, "monster_tongue", "Klebzunge", Tile(0));
        yield return new(Resin, "monster_dune_resin", "Dünenharz", Tile(0));
        yield return new(Rime, "monster_rime", "Reifkern", Tile(1));
        yield return new(Heartroot, "monster_wood_root", "Wurzelherz", Tile(1));
        yield return new(Gill, "monster_gill", "Leuchtkieme", Tile(1));
        yield return new(Glaze, "monster_clay_glaze", "Alte Glasur", Tile(1));

        yield return new(MudCoat, "mud_coat", "Schlicktarnung", Tile(0));
        yield return new(TapClaw, "stone_tap_claw", "Klopfklaue", Tile(0), Charge: 60);
        yield return new(EarTrumpet, "ear_trumpet", "Lauschtrichter", Tile(0), Charge: 60);
        yield return new(QuakeStone, "quake_stone", "Bebenstein", Tile(0), Charge: 40);
        yield return new(TongueHook, "wood_tongue_hook", "Zungenhaken", Tile(0), Charge: 80);
        yield return new(RimeStone, "rime_stone", "Reifstein", Tile(1), Charge: 24);
        yield return new(GrowthBrew, "clay_growth_brew", "Wuchssud", Tile(1));
        yield return new(GillBag, "gill_bag", "Kiemenbeutel", Tile(1));

        string[] names =
        [
            "Trophäe: Schlickgänger", "Trophäe: Klüftling", "Trophäe: Dornspucker", "Trophäe: Huscher", "Trophäe: Erzrücken", "Trophäe: Moorschlund",
            "Trophäe: Dünenpflug", "Trophäe: Firnstelzer", "Trophäe: Borkenwicht", "Trophäe: Blindkiemer", "Trophäe: Urnenkriecher",
        ];
        for (int k = 0; k < Kinds.Length; k++) yield return new((ushort)(Trophy + k), "monster_trophy_" + Kinds[k].ToString().ToLowerInvariant(), names[k], Tile(LootTiles + k / 2));
    }

    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap) => [.. all, .. Enumerable.Repeat(gap, FirstBlock - all.Length), .. BlockDefs()];

    private static IEnumerable<BlockDef> BlockDefs()
    {
        int loot = Tile(1), sand = Tile(SandTile);
        yield return new BlockDef(Caltrops, "caltrops", "Dornenstreu", RenderKind.Model, false, 0.3f, Caltrops, loot, loot, loot)
            { NeedsSupport = true, Material = BlockMaterial.Plant, Box = (1, 0, 1, 15, 3, 15), ItemTile = loot };
        yield return new BlockDef(BoundSand, "bound_sand", "Gebundener Sand", RenderKind.Opaque, true, 1f, BoundSand, sand, sand, sand) { Material = BlockMaterial.Soil };
        yield return new BlockDef(LureUrn, "clay_lure_urn", "Lockurne", RenderKind.Model, true, 0.8f, LureUrn, loot, loot, loot)
            { NeedsSupport = true, Material = BlockMaterial.Stone, Box = (3, 0, 3, 13, 15, 13), ItemTile = loot };
    }

    public static IEnumerable<Recipe> Recipes()
    {
        yield return new(FirstRecipe, new ItemStack(MudCoat, 2), [Slime, ItemIds.DryGrass, ItemIds.Bowl]) { Shape = "#/#/#", Amounts = [2, 3, 1] };
        yield return new(FirstRecipe + 1, new ItemStack(TapClaw, 1), [Claw, ItemIds.Rope, ItemIds.Stick]) { Shape = "#/#/#", Amounts = [2, 1, 1] };
        yield return new(FirstRecipe + 2, new ItemStack(EarTrumpet, 1), [Ear, Ear, ItemIds.Bone]) { Shape = "#_#/_#_" };
        yield return new(FirstRecipe + 3, new ItemStack(QuakeStone, 1), [ItemIds.Leather, Core, ItemIds.Leather, ItemIds.Stick]) { Shape = "###/_#_" };
        yield return new(FirstRecipe + 4, new ItemStack(TongueHook, 1), [Tongue, ItemIds.Rope, ItemIds.Stick]) { Shape = "__#/_#_/#__", Amounts = [2, 1, 1] };
        yield return new(FirstRecipe + 5, new ItemStack(BoundSand, 8), [BlockIds.Sand, Resin, BlockIds.Sand]) { Shape = "###", Amounts = [4, 1, 4] };
        yield return new(FirstRecipe + 6, new ItemStack(RimeStone, 1), [ItemIds.Rope, Rime, ItemIds.Flint]) { Shape = "#/#/#", Amounts = [1, 2, 1] };
        yield return new(FirstRecipe + 7, new ItemStack(GrowthBrew, 2), [Heartroot, ItemIds.Compost, ItemIds.Bowl]) { Shape = "#/#/#" };
        yield return new(FirstRecipe + 8, new ItemStack(GillBag, 1), [Gill, ItemIds.Leather, Gill]) { Shape = "###" };
        yield return new(FirstRecipe + 9, new ItemStack(LureUrn, 2), [ItemIds.Bowl, Glaze, ItemIds.Bowl]) { Shape = "#/#/#", Amounts = [1, 2, 1] };
        yield return new(FirstRecipe + 10, new ItemStack(Caltrops, 4), [ItemIds.Thorn, ItemIds.Thorn, ItemIds.Thorn, ItemIds.Thorn]) { Shape = "#_#/#_#" };
    }

    // ---------------- Kurztexte ----------------

    public static string? Source(ushort id) => id switch
    {
        Slime => "Vom Schlickgänger. Er haftet auf der Haut und schluckt den Geruch.",
        Claw => "Vom Klüftling. Schlägt man sie an Fels, klingt sie nach dem, was dahinter liegt.",
        Ear => "Vom Huscher. Dünn wie Papier und so groß wie eine Hand.",
        Core => "Vom Erzrücken. Der Stein in seiner Mitte zittert noch.",
        Tongue => "Vom Moorschlund. Sie klebt an allem, was sie berührt.",
        Resin => "Vom Dünenpflug. Damit verklebt er den Sand hinter sich.",
        Rime => "Vom Firnstelzer. Er bleibt eiskalt, auch in der Sonne.",
        Heartroot => "Vom Borkenwicht. Legt man es hin, treibt es aus.",
        Gill => "Vom Blindkiemer. Sie leuchtet schwach und zieht Luft aus dem Wasser.",
        Glaze => "Vom Urnenkriecher. Ihr Schimmer zieht Monster an wie Beute.",
        MudCoat => $"Rechtsklick reibt einen ein: {MudSeconds / 60:0} Minuten lang bemerken einen Monster erst aus der Nähe. Wasser wäscht den Schlick ab.",
        TapClaw => $"Rechtsklick auf eine Wand: Man hört, ob dahinter bis {TapDepth} Blöcke tief etwas hohl ist.",
        EarTrumpet => $"Rechtsklick: Man hört, wo im Umkreis von {EarReach:0} Blöcken das nächste Monster steckt und wie viele es sind.",
        QuakeStone => "Rechtsklick stößt ihn auf den Boden: Monster ringsum fliegen zurück und taumeln.",
        TongueHook => $"Rechtsklick holt liegende Dinge heran, bis {HookReach:0} Blöcke weit in Blickrichtung.",
        RimeStone => $"Rechtsklick auf Wasser: Es gefriert ringsum und trägt etwa {FreezeSeconds:0} Sekunden lang.",
        GrowthBrew => "Rechtsklick auf einen Setzling: Er wächst sofort zum Baum.",
        GillBag => $"Rechtsklick setzt ihn an: {GillSeconds / 60:0} Minuten lang geht einem unter Wasser die Luft nicht aus.",
        Caltrops => "Sticht Monster und Tiere, die hindurchlaufen, und macht sie langsam. Schleichend geht man selbst heil hindurch.",
        BoundSand => "Sieht aus wie Sand, rutscht und fällt aber nicht.",
        LureUrn => $"Monster greifen lieber sie an als einen selbst, bis {LureReach:0} Blöcke weit. Nach {LureBlows} Schlägen ist sie hin.",
        _ => TrophyKind(id) is not null ? "Selten bleibt sie von dem erschlagenen Monster zurück. Sie passt an jede Geweihhalterung." : null,
    };
}
