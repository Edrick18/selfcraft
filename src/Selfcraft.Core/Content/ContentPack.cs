using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Inhaltspakete (docs/BEREICHE.md). Die Zahl ist die Nummer des Pakets und bestimmt seine Bereiche: nie umnummerieren, sie steckt in Spielständen und
/// Nachrichten. Ein neues Paket kommt hinten an.
/// </summary>
public enum ContentId : byte
{
    Trade,      // Handel: Händler, Münzen, Auktionshaus, Schatzkarten
    Riding,     // Reiten und Fallen
    Wildlife,   // Tierarten
    Tools,      // Werkzeuge
    Water,      // Wasser und Acker
    Orchard,    // Obstgarten
    Ores,       // Erze, Metalle, Gestein
    Chemistry,  // Chromleder und Chemie
    Blasting,   // Sprengen
    Clothing,   // Kleidung und Rüstung
    Weather,    // Wetter und Wege
    Chests,     // Lager
    Forage,     // Käse, Insekten, Bambus
    Writing,    // Schreiben
    Thrown,     // Wurfwaffen und Fahrt
    Protection, // Schutz und Mehrspieler
    Explore,    // Entdecken
    Classes,    // gesperrt: Figurenklassen, ausgebaut; die Nummer bleibt
    Modes,      // Welt und Modi
    Heads,      // Werkzeugköpfe
    Deco,       // Bauen und Deko
    Masonry,    // Mauerwerk je Gestein (nur Blöcke)
    Joinery,    // Holz-, Metall- und Naturzier (nur Blöcke)
    Flora,      // Pflanzen, Strand- und Wüstenfunde (nur Blöcke)
    Timberwork, // Holzbau und Wandschmuck (nur Blöcke)
    Furnish,    // Möbel, Bilder und Metall (eigene Bereiche: FurnishIds)
    Homeware,   // Textilien, Schilde und Einrichtung (eigene Bereiche: HomeIds)
    Handcraft,  // Bauen und Handwerk (eigene Bereiche: HandIds)
    House,      // Küche, Bad, Wohnen und Lampen (eigene Bereiche: HouseIds)
    Garden,     // Beton, Asphalt, Hecken, Garten (eigene Bereiche: GardenIds)
    Epochs,     // Industrie, Strom und Moderne: Gummi, Akkugeräte, Rüstung, Kleidung (eigene Bereiche: EpochIds)
    Animals,    // Tiere und Boote (eigene Bereiche: AnimalIds)
    Wool,       // Wolle, Spinnen und Weben (eigene Bereiche: Wool.WoolIds)
    Steel,      // Puddelofen, Konverter, Supraleiterkabel (eigene Bereiche: SteelIds)
    Herdbook,   // Tierrassen: Trophäen, Felle und Eier (eigene Bereiche: Herdbook.HerdbookPack)
    Spans,      // Wege über Schluchten: Hängebrücken, Zugbrücken, Seilbahnen, Wurfhaken (eigene Bereiche: SpanIds)
    Leisure,    // Springbrunnen, Glasbecken, Schneemann, Feuerwerk (eigene Bereiche: LeisureIds)
    Kiln,       // Töpferscheibe und Glasbläserei (eigene Bereiche: KilnIds)
    Dyeing,     // Färben mit Pflanzen, Seide, Seife (eigene Bereiche: DyeingIds)
    Pantry,     // Kaffee, Kakao, Zucker und Essig (eigene Bereiche: PantryIds)
    Preserves,  // Einmachgläser und Konservendosen (eigene Bereiche: PreserveIds)
    Hearth,     // Kachelofen, Parkett, Mosaik (eigene Bereiche: HearthIds)
    Pipeline,   // Flüssigkeiten im Lager und Rohrpost (eigene Bereiche: PipeIds)
    Travel,     // Heißluftballon, Schlittschuhe, Ski (eigene Bereiche: TravelIds)
    Relics,     // Schiffswracks, Tempel, Fossilien (eigene Bereiche: RelicIds)
    Games,      // Brettspiele, Kegelbahn, Zielscheiben (eigene Bereiche: GameIds)
    Music,      // Instrumente, Plattenspieler, Glocke (eigene Bereiche: MusicIds)
}

/// <summary>
/// Ein Inhaltspaket: die angemeldete Heimat für alles, was ein Bauhelfer hinzufügt. Jedes Paket hat seinen Ordner <c>Content/&lt;Name&gt;/</c> und überschreibt
/// hier nur, was es braucht; die gemeinsamen Listen (Gegenstände, Blöcke, Rezepte, Stapelgrößen, Katalog, Lexikon, Kacheln, Modelle, Nachrichten, Server,
/// Spielstand) holen es von selbst ab. Ausführliches bauen die Helfer als <c>partial class</c> von <c>GameServer</c>, <c>Lexicon</c>, <c>Models</c> und so fort in
/// ihrem Ordner; die Klasse hier reicht nur durch.
///
/// <para>Vorsicht beim Anlegen: <see cref="Blocks"/> läuft, während die Blockliste entsteht, und darf weder auf <c>ItemRegistry</c> noch auf <c>BlockRegistry.Get</c>
/// zugreifen (Konstanten und <see cref="FirstTile"/> gehen). Der Konstruktor eines Pakets fasst nichts an.</para>
/// </summary>
public abstract class ContentPack
{
    public abstract ContentId Id { get; }

    /// <summary>Kurzname für Dateien und den Spielstand, etwa „trade“.</summary>
    public string Key => Id.ToString().ToLowerInvariant();

    // ---------------- Bereiche (docs/BEREICHE.md) ----------------

    /// <summary>Erste Gegenstandsnummer des Pakets (<see cref="ContentPacks.ItemsPerPack"/> Stück).</summary>
    public virtual ushort FirstItem => (ushort)(ItemIds.SecondRowFrom + (int)Id * ContentPacks.ItemsPerPack);

    /// <summary>Erste Blockkennung des Pakets (<see cref="ContentPacks.BlocksPerPack"/> Stück).</summary>
    public virtual ushort FirstBlock => (ushort)(BlockIds.ContentFrom + (int)Id * ContentPacks.BlocksPerPack);

    public virtual int FirstRecipe => (int)Id < ContentPacks.ItemPacks ? ContentPacks.RecipesFrom + (int)Id * ContentPacks.RecipesPerPack
        : ContentPacks.BlockPackRecipesFrom + ((int)Id - ContentPacks.ItemPacks) * ContentPacks.RecipesPerPack;

    /// <summary>Erste Nummer der Probelauf-Fotos („5000_…“).</summary>
    public virtual int FirstProbe => ContentPacks.ProbesFrom + (int)Id * ContentPacks.ProbesPerPack;

    /// <summary>So viele Nummern hat das Paket; mehr als üblich nur, wo es eigene Bereiche hat.</summary>
    public virtual int ItemSpan => ContentPacks.ItemsPerPack;
    public virtual int BlockSpan => ContentPacks.BlocksPerPack;
    public virtual int RecipeSpan => ContentPacks.RecipesPerPack;

    /// <summary>Erste Zahl der Aufzählung <c>EntityKind</c> für Tiere und andere Wesen.</summary>
    public int FirstEntity => ContentPacks.EntitiesFrom + (int)Id * ContentPacks.EntitiesPerPack;

    /// <summary>Erste Zahl der Aufzählung <c>ContainerKind</c>.</summary>
    public int FirstContainer => ContentPacks.ContainersFrom + (int)Id * ContentPacks.ContainersPerPack;

    /// <summary>Erste Zahl der Aufzählung <c>ToolKind</c>.</summary>
    public int FirstToolKind => ContentPacks.ToolKindsFrom + (int)Id * ContentPacks.ToolKindsPerPack;

    /// <summary>Erste Zahl der Aufzählung <c>Sound</c>.</summary>
    public int FirstSound => ContentPacks.SoundsFrom + (int)Id * ContentPacks.SoundsPerPack;

    // ---------------- Kacheln ----------------

    /// <summary>So viele Kacheln malt das Paket. Sie werden hinten angehängt, die Nummern vergibt der Start.</summary>
    public virtual int TileCount => 0;

    /// <summary>Nummer der ersten eigenen Kachel.</summary>
    public int FirstTile => BlockRegistry.TileContent0 + ContentPacks.TileOffset(Id);

    /// <summary>Farbe eines Pixels der Kachel <see cref="FirstTile"/> + <paramref name="index"/>, 32 × 32, von oben. Alpha 0 ist durchsichtig.</summary>
    public virtual (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => default;

    // ---------------- Inhalte ----------------

    /// <summary>Die Gegenstände, mit Kennungen ab <see cref="FirstItem"/>; Lücken sind erlaubt.</summary>
    public virtual IEnumerable<ItemDef> Items() => [];

    /// <summary>Die Blöcke, mit Kennungen ab <see cref="FirstBlock"/>; Lücken sind erlaubt.</summary>
    public virtual IEnumerable<BlockDef> Blocks() => [];

    /// <summary>Die Rezepte, mit Nummern ab <see cref="FirstRecipe"/>.</summary>
    public virtual IEnumerable<Recipe> Recipes() => [];

    /// <summary>Stapelgrößen (<see cref="StackSizes.Rows"/>): jedes Ding, das nicht 64 behält und sich nicht abnutzt, steht in einer Zeile.</summary>
    public virtual IEnumerable<(int Size, ushort[] Items)> StackRows() => [];

    /// <summary>Was bei 64 bleibt (<see cref="StackSizes.Whole"/>).</summary>
    public virtual IEnumerable<ushort> WholeStacks() => [];

    /// <summary>Wie schnell ein eigenes Ding verdirbt (<see cref="Farming.Perish"/>); null = gar nicht.</summary>
    public virtual (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => null;

    /// <summary>Vorgänge an Stationen (Gießen, Mahlen …) für Lexikon und Katalog, zusätzlich zu den Rezepten.</summary>
    public virtual IEnumerable<ProcessRecipe> Processes() => [];

    /// <summary>Wo man ein eigenes Ding findet oder was es tut (<see cref="ItemCatalog.Source"/>); null = nichts zu sagen.</summary>
    public virtual string? Source(ushort id) => null;

    /// <summary>Sagt <see cref="Source"/> vor allem, was das eigene Ding tut (<see cref="ItemCatalog.Explains"/>)?</summary>
    public virtual bool Explains(ushort id) => false;

    /// <summary>Weitere Verwendung eines beliebigen Dings, auch eines fremden (<see cref="ItemCatalog.OtherUses"/>); null = keine.</summary>
    public virtual string? Uses(ushort id) => null;

    /// <summary>Artikel im Lexikon; die Seiten der Gegenstände entstehen von selbst.</summary>
    public virtual IEnumerable<LexiconPage> Pages() => [];

    /// <summary>Körper eines eigenen Gegenstands (Hand, Symbol, Boden); null = aus der Kachel ausgestanzt.</summary>
    public virtual IReadOnlyList<ModelBox>? ItemForm(ushort id) => null;

    /// <summary>Körper eines eigenen Blocks mit <see cref="RenderKind.Model"/>.</summary>
    public virtual IReadOnlyList<ModelBox>? BlockModel(ushort id) => null;

    // ---------------- Nachrichten (MessageType.Content) ----------------

    /// <summary>Liest eine Nachricht dieses Pakets mit der Unterart <paramref name="kind"/>; null = unbekannt.</summary>
    public virtual ContentMsg? ReadMessage(byte kind, BinaryReader r) => null;

    /// <summary>Server: eine Nachricht des Spielers <paramref name="player"/> an dieses Paket. Was er dürfen muss (Reichweite, Tod), prüft das Paket selbst.</summary>
    public virtual void Receive(GameServer server, int player, ContentMsg msg) { }

    /// <summary>Spiel: eine Nachricht an die Welt des Spiels anwenden. Die Oberfläche bekommt sie danach als <see cref="ClientEvent.ContentNews"/>.</summary>
    public virtual void Apply(GameClient client, ContentMsg msg) { }

    // ---------------- Server ----------------

    /// <summary>Jeden Takt, nach der Moderne. Was seltener läuft, zählt selbst.</summary>
    public virtual void Tick(GameServer server) { }

    /// <summary>Rechtsklick auf einen Block in Reichweite, vor fast allem anderen. True: erledigt, sonst geht es weiter wie ohne das Paket.</summary>
    public virtual bool UseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => false;

    /// <summary>Zustand der Welt zum Speichern (content.json); null = nichts.</summary>
    /// <summary>Ein Spieler ist gekommen, mit oder ohne Spielstand (nach <c>LoadPlayer</c>).</summary>
    public virtual void PlayerJoined(GameServer server, int player) { }

    /// <summary>Er geht (auch wenn der Server endet): noch ist alles bei ihm, gespeichert wird danach.</summary>
    public virtual void PlayerLeaves(GameServer server, int player) { }

    /// <summary>Er ist eben gestorben, und noch ist nichts fallen gelassen.</summary>
    public virtual void PlayerDied(GameServer server, int player) { }

    public virtual JsonNode? SaveWorld(GameServer server) => null;

    /// <summary>Lädt, was <see cref="SaveWorld"/> geschrieben hat, beim Start des Servers.</summary>
    public virtual void LoadWorld(GameServer server, JsonElement data) { }

    /// <summary>Stand eines Spielers zum Speichern (im Spielerstand); null = nichts.</summary>
    public virtual JsonNode? SavePlayer(GameServer server, int player) => null;

    /// <summary>Lädt, was <see cref="SavePlayer"/> geschrieben hat, sobald der Spieler beigetreten ist.</summary>
    public virtual void LoadPlayer(GameServer server, int player, JsonElement data) { }
}
