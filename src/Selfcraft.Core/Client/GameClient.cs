using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Ereignisse für die Darstellung, abgeholt mit <see cref="GameClient.Poll"/>.</summary>
public abstract record ClientEvent
{
    public sealed record ChunkLoaded(ChunkPos Pos) : ClientEvent;
    /// <summary>Nachricht eines Inhaltspakets, für die Oberfläche (game/content/).</summary>
    public sealed record ContentNews(ContentMsg Msg) : ClientEvent;
    public sealed record ChunkUnloaded(ChunkPos Pos) : ClientEvent;
    public sealed record BlockChanged(BlockPos Pos, ushort OldBlock, ushort NewBlock) : ClientEvent;
    public sealed record PlayerJoined(int Id, string Name, Vec3d Position, float Yaw, float Pitch, Players.Appearance Look = default) : ClientEvent;
    public sealed record PlayerLeft(int Id) : ClientEvent;
    /// <summary>Ein anderer Spieler hat etwas an- oder ausgezogen; <paramref name="Worn"/> nach den Feldern von ArmorRules (0 = leer).</summary>
    public sealed record PlayerWorn(int Id, ushort[] Worn, int[] Builds) : ClientEvent;
    public sealed record PlayerBags(int Id, ushort[] Bags) : ClientEvent;
    public sealed record ArmorBuildChanged(int Handle) : ClientEvent;
    public sealed record PlayerMoved(int Id, Vec3d Position, float Yaw, float Pitch) : ClientEvent;
    /// <summary>Ein anderer Spieler hält etwas anderes in der Hand (0 = nichts).</summary>
    public sealed record PlayerHeld(int Id, ushort Main, ushort Off, bool Blocking = false, int Look = 0, int OffLook = 0) : ClientEvent;

    /// <summary>Umbausystem: Eine Bauart der Schusswaffen ist neu (<see cref="GameClient.Guns"/>).</summary>
    public sealed record GunBuildAdded(int Number) : ClientEvent;

    /// <summary>Waffenbank: Fenster zum Umbauen oder die Wahl des Bauplans öffnen.</summary>
    public sealed record BenchOpened(BlockPos Pos, bool Refit) : ClientEvent;

    /// <summary>Auf einer Waffenbank liegt etwas anderes (<see cref="GameClient.Benches"/>).</summary>
    public sealed record BenchChanged(BlockPos Pos) : ClientEvent;

    /// <summary>Schusswaffen: Zündpulver brennt, ein Schuss fällt, Geschosse schlagen ein.</summary>
    public sealed record GunLit(int Player) : ClientEvent;
    public sealed record GunFired(GunShotMsg Shot) : ClientEvent;
    public sealed record GunCases(int Player, ushort Case, int Count) : ClientEvent;
    public sealed record BulletsHit((Vec3d At, ushort Block)[] Hits) : ClientEvent;
    /// <summary>Wie voll das Leben eines anderen Spielers ist (<see cref="Items.HealingOthers.FractionByte"/>: 0 = tot, 255 = voll).</summary>
    public sealed record PlayerHealth(int Id, byte Fraction) : ClientEvent;
    /// <summary>Ein anderer Spieler legt sich hin (Kopfende zu <paramref name="Facing"/>) oder steht auf.</summary>
    public sealed record PlayerSleeping(int Id, bool Sleeping, int Facing) : ClientEvent;
    public sealed record InventoryChanged : ClientEvent;
    public sealed record Teleported(Vec3d Position) : ClientEvent;
    public sealed record SleepChanged(bool Sleeping) : ClientEvent;
    /// <summary>In ein Boot gestiegen, den Platz gewechselt oder ausgestiegen (<see cref="GameClient.Aboard"/>).</summary>
    public sealed record SeatChanged : ClientEvent;
    public sealed record Chat(ChatKind Kind, string Text) : ClientEvent;
    /// <summary>Eine Privatnachricht von <paramref name="Name"/>, oder die eigene (<paramref name="Mine"/>) an ihn.</summary>
    public sealed record PrivateChat(string Name, bool Mine, string Text) : ClientEvent;
    /// <summary>Ein Spieler (auch man selbst) macht jetzt diese Geste oder keine mehr; <paramref name="Aim"/>: wie hoch er zeigt.</summary>
    public sealed record PlayerGesture(int PlayerId, Players.Gesture Gesture, float Aim) : ClientEvent;
    public sealed record Disconnected(string Reason) : ClientEvent;
    public sealed record StatsChanged : ClientEvent;
    public sealed record Hurt(float Amount, byte Cause) : ClientEvent;
    public sealed record Died(string Text, int Lives) : ClientEvent;
    public sealed record Knockback(Vec3d Velocity) : ClientEvent;
    public sealed record EntityAdded(ClientEntity Entity) : ClientEvent;
    public sealed record EntityRemoved(int Id) : ClientEvent;
    public sealed record EntityHurt(int Id) : ClientEvent;

    /// <summary>Ein Tier oder Monster holt zum Schlag aus.</summary>
    public sealed record EntityStrike(int Id) : ClientEvent;
    /// <summary>Der Erzscanner in der Hand hat etwas gehört (<see cref="GameClient.OreDots"/>).</summary>
    public sealed record OreScanned : ClientEvent;
    /// <summary>Geologenhammer: eine Probe mehr, abgeprallt, ein Ergebnis oder die Reihe ist verfallen.</summary>
    public sealed record HammerChanged(HammerStateMsg State) : ClientEvent;
    public sealed record SoundPlayed(Sound Sound, Vec3d Position, float Gain, float Pitch) : ClientEvent;
    public sealed record ContainerChanged : ClientEvent;
    public sealed record SideWindowChanged : ClientEvent;
    public sealed record TerminalChanged : ClientEvent;
    /// <summary>Aufträge oder die Liste „Herstellbar“ am offenen Lagerfenster haben sich geändert.</summary>
    public sealed record CraftingChanged : ClientEvent;
    /// <summary>Ein Werkstück am Boden ist neu, anders oder weg; <paramref name="Choose"/>: Vorlagen zur Wahl zeigen.</summary>
    public sealed record WorkpieceChanged(BlockPos Pos, bool Choose) : ClientEvent;
    /// <summary>Text eines Schilds (<see cref="GameClient.SignTexts"/>); <paramref name="Edit"/>: Der Spieler darf ihn jetzt schreiben.</summary>
    public sealed record SignChanged(BlockPos Pos, bool Edit) : ClientEvent;

    /// <summary>Was auf diesem Block zu sehen ist, hat sich geändert (siehe <see cref="GameClient.Displays"/>).</summary>
    public sealed record DisplayChanged(BlockPos Pos) : ClientEvent;
    public sealed record SmithChanged : ClientEvent;
    /// <summary>Was auf diesem Amboss liegt, hat sich geändert (siehe <see cref="GameClient.Anvils"/>).</summary>
    public sealed record AnvilChanged(BlockPos Pos) : ClientEvent;
    /// <summary>Was auf diesem Lötplatz oder in diesem Lötautomaten liegt, hat sich geändert (siehe <see cref="GameClient.Solders"/>).</summary>
    public sealed record SolderChanged(BlockPos Pos) : ClientEvent;
    /// <summary>Ein Admin hat die Karte erlaubt, verboten oder ihr Aussehen geändert (siehe <see cref="GameClient.MapAllowed"/>).</summary>
    public sealed record RulesChanged : ClientEvent;
    /// <summary>Der Spieler weiß jetzt mehr über Pilze (<see cref="GameClient.Shrooms"/>).</summary>
    public sealed record ShroomsChanged : ClientEvent;
    /// <summary>Ein Handbohrer ist neu, anders oder weg (<see cref="GameClient.Drills"/>).</summary>
    public sealed record DrillChanged(BlockPos Pos) : ClientEvent;
    /// <summary>Der Bohrkern in der Hand zeigt, was darin steckt.</summary>
    public sealed record CoreShown(DrillCore Core) : ClientEvent;
    /// <summary>Die Angel eines Spielers ist in einer neuen Phase (auch die eigene); bei None und Lost ist die Schnur drin oder weg.</summary>
    public sealed record FishingChanged(FishingPhase Before, FishingStateMsg Now) : ClientEvent;
}

/// <summary>Was das Spiel vom Amboss weiß: was darauf liegt (mit Temperatur) und, falls eine Vorlage gewählt ist, das Stück.</summary>
public sealed record SmithView(BlockPos Anvil, ItemStack Item)
{
    public Metal? Metal => Forging.SmithMetal(Item.Id);
    public double Temperature => Heat.Of(Item);
    public bool Workable => Metal is { } m && Temperature >= Forging.WorkableFrom(m);
}

/// <summary>Ein Ding, das der Server meldet: liegender Gegenstand, Tier oder Monster.</summary>
public sealed class ClientEntity(int id, EntityKind kind, Vec3d position, float yaw, ushort itemId, int count, int look = 0)
{
    public int Id { get; } = id;
    public EntityKind Kind { get; } = kind;
    public ushort ItemId { get; } = itemId;
    public int Count { get; } = count;

    /// <summary>Was dort liegt oder fliegt, mit allem, was man ihm ansieht (<see cref="HeldLook"/>); nur bei Gegenständen und Geschossen sinnvoll.</summary>
    public ItemStack Item => HeldLook.Stack(ItemId, look);

    /// <summary>Ob es glüht oder gehärtet ist (<see cref="Hardening.Look"/>).</summary>
    public byte Look => Hardening.Look(Item);

    /// <summary>Tier, Kadaver und Knochen: die Rasse (<see cref="Breeds"/>).</summary>
    public byte Breed { get; } = Creatures.TryGet(kind) is not null || Remains.Is(kind) || kind == EntityKind.Butterfly ? BeastLook.Breed(look) : (byte)0;

    /// <summary>Lebendes Tier: was es gerade vorhat, soweit man es ihm ansieht.</summary>
    public Mood Mood { get; set; } = Creatures.TryGet(kind) is not null ? BeastLook.MoodOf(look) : Mood.Calm;

    /// <summary>Tier und Kadaver: was sonst an ihm zu sehen ist, Geweih, Wunden und mehr (Content/Animals, <see cref="Content.Animals.BeastMarks"/>).</summary>
    public int Marks { get; set; } = Creatures.TryGet(kind) is not null || kind == EntityKind.Carcass ? Content.Animals.BeastMarks.Of(look) : 0;
    public byte Antlers => Content.Animals.BeastMarks.Antlers(Marks);

    /// <summary>Hund und Katze: Haltung, Halsband, Name (Content/Animals/Pets).</summary>
    public Content.Animals.PetLook Pet { get; set; }

    /// <summary>Letzte vom Server gemeldete Lage. Die Darstellung gleitet dorthin.</summary>
    public Vec3d Position { get; set; } = position;
    public float Yaw { get; set; } = yaw;

    /// <summary>Tier im Halfter: wer es führt und was es arbeitet; null, wenn es keines trägt.</summary>
    public HarnessMsg? Harness { get; set; }

    /// <summary>Karren: das Tier, hinter dem er rollt (0: keines). Tier vor dem Pflug: ob die Schar im Boden geht.</summary>
    public int BehindAnimal { get; set; }
    public bool PlowDown { get; set; }

    /// <summary>Tier vor Sämaschine oder Mähmaschine: das Saatgut im Kasten, die Garben auf dem Tisch.</summary>
    public ItemStack FieldLoad { get; set; }

    private EntityMark _mark;
    private long _markedAt;

    /// <summary>Was der Server über das Ding sagt: Es schläft oder hängt an Leine oder Seil. Kommt nichts nach, gilt es nicht mehr.</summary>
    public EntityMark Mark => Environment.TickCount64 - _markedAt < EntityMarkMsg.Lasts * 1000 ? _mark : EntityMark.None;

    /// <summary>Der Spieler am anderen Ende von Leine oder Seil.</summary>
    public int MarkPlayer { get; private set; }

    public void SetMark(EntityMarkMsg m) => (_mark, MarkPlayer, _markedAt) = (m.Mark, m.PlayerId, Environment.TickCount64);
}

/// <summary>
/// Der Server verlangt ein Passwort: Es fehlt (<paramref name="missing"/>), oder die Anmeldung mit ihm wurde abgelehnt, mit dem Grund als Text.
/// </summary>
public sealed class JoinPasswordException(string message, bool missing) : IOException(message)
{
    public bool Missing { get; } = missing;
}

/// <summary>
/// Die Seite des Spiels, die mit dem Server spricht. Ohne Godot, damit sie sich testen lässt.
/// Alle Methoden außer <see cref="Connect"/> nur vom Spiel-Thread aufrufen.
/// </summary>
public sealed partial class GameClient : IDisposable
{
    private readonly Connection _conn;
    private bool _disconnectReported;

    private GameClient(Connection conn, WelcomeMsg welcome, ShroomLore shrooms)
    {
        _conn = conn;
        Shrooms = shrooms;
        PlayerId = welcome.PlayerId;
        WorldName = welcome.WorldName;
        StartPosition = welcome.Position;
        StartYaw = welcome.Yaw;
        StartPitch = welcome.Pitch;
        ViewLimit = welcome.ViewDistance;
        FarLimit = welcome.FarDistance;
        ViewDistance = ViewRange.Grant(ViewRange.Start, ViewLimit);
        IsAdmin = welcome.IsAdmin;
        MapKey = welcome.MapKey;
        Rules = welcome.Rules;
        Calendar = new GameCalendar(Rules.DayLengthMinutes, Rules.DaysPerMonth) { TotalDays = welcome.TotalDays, Seasons = Rules.Seasons, HeldMonth = Rules.HeldMonth };
        World.WindSource = WindForceAt; // GameClient.Sky.cs
    }

    public int PlayerId { get; }
    public string WorldName { get; }
    public Vec3d StartPosition { get; }
    public float StartYaw { get; }
    public float StartPitch { get; }

    /// <summary>So viele Chunks weit schickt der Server das Land, und so weit lässt er höchstens sehen.</summary>
    public int ViewDistance { get; private set; }
    public int ViewLimit { get; }

    /// <summary>So weit sehen wollen; der Server gewährt es bis zu seiner Obergrenze und schickt oder nimmt danach die Chunks.</summary>
    public void WishViewDistance(int chunks)
    {
        int granted = ViewRange.Grant(chunks, ViewLimit);
        if (granted == ViewDistance) return;
        ViewDistance = granted;
        _conn.Send(new ViewDistanceMsg(granted));
    }

    /// <summary>
    /// Die Regeln der Welt, wie der Server sie zuletzt gemeldet hat; nur zum Lesen. Ändern kann sie ein Admin mit dem Befehl /regel, danach kommt
    /// <see cref="ClientEvent.RulesChanged"/>.
    /// </summary>
    public WorldSettings Rules { get; private set; }

    /// <summary>Wie die Pilze in dieser Welt heißen, und was der Spieler von ihnen weiß; nach dem ersten Bissen einer Art eine neue (<see cref="ClientEvent.ShroomsChanged"/>).</summary>
    public ShroomLore Shrooms { get; private set; }

    /// <summary>Darf Befehle wie /zeit und /gib benutzen.</summary>
    public bool IsAdmin { get; }

    /// <summary>Kalender und Uhr, laufen mit <see cref="AdvanceTime"/> weiter und werden vom Server abgeglichen.</summary>
    public GameCalendar Calendar { get; }

    public ChunkMap World { get; } = new();

    public Inventory Inventory { get; } = new();

    public bool IsConnected => !_conn.IsClosed;

    /// <summary>Lebenswerte vom Server (null bis zur ersten Meldung).</summary>
    public PlayerStatsMsg? Stats { get; private set; }

    public bool IsDead { get; private set; }

    /// <summary>Der Spieler liegt gerade auf einem Schlafplatz (Block, Kopfrichtung), sonst null.</summary>
    public (BlockPos Pos, int Facing)? Sleeping { get; private set; }

    /// <summary>Bandverbinder: die Bandrolle, die der Server als Anfang gemerkt hat (er prüft alles, das Spiel zeigt sie nur), sonst null.</summary>
    public BlockPos? BandStart { get; private set; }

    /// <summary>Ernte-Portale nach ihrem Schaltkasten; das Spiel zeichnet sie und lässt sie zwischen den Meldungen weiterfahren.</summary>
    public Dictionary<BlockPos, GantryView> Gantries { get; } = new();

    /// <summary>Freileitung: das Ende, von dem dieser Spieler gerade spannt, mit seiner Kennung; null, wenn er keins gewählt hat.</summary>
    public (BlockPos Pos, ushort Form)? WireStart { get; private set; }

    /// <summary>Tempo der Spielzeit; mehr als 1, wenn alle schlafen.</summary>
    public double TimeRate { get; private set; } = 1;

    public Dictionary<int, ClientEntity> Entities { get; } = new();

    private readonly Dictionary<int, (ushort Main, ushort Off)> _othersHeld = new();

    /// <summary>Was die anderen Spieler in Haupt- und Nebenhand halten, wie der Server es meldet.</summary>
    public IReadOnlyDictionary<int, (ushort Main, ushort Off)> OthersHeld => _othersHeld;

    private readonly Dictionary<int, (int Main, int Off)> _othersLook = new();

    /// <summary>Was die Haupthand (oder die Nebenhand) eines Mitspielers hält, so wie man es sieht (<see cref="HeldLook"/>): mit Bauart, Holzart, Glut und Härte.</summary>
    public ItemStack HeldOf(int player, bool off = false)
    {
        if (!_othersHeld.TryGetValue(player, out var h)) return ItemStack.Empty;
        var look = _othersLook.GetValueOrDefault(player);
        return off ? HeldLook.Stack(h.Off, look.Off) : HeldLook.Stack(h.Main, look.Main);
    }

    private readonly Dictionary<int, byte> _othersHealth = new();

    /// <summary>
    /// Wie voll das Leben der anderen Spieler ist, wie der Server es meldet (<see cref="Items.HealingOthers.FractionByte"/>: 0 = tot, 255 = voll). Wer hier
    /// fehlt, ist noch nicht gemeldet; beim Beitritt kommt der Wert gleich nach dem Spieler. Nur ein verletzter Mitspieler ist beim Verarzten ein Ziel
    /// (<see cref="Items.HealingOthers.NeedsHealing(byte)"/>).
    /// </summary>
    public IReadOnlyDictionary<int, byte> OthersHealth => _othersHealth;

    private readonly HashSet<int> _othersBlocking = new();

    /// <summary>Welche anderen Spieler gerade mit dem Schild blocken.</summary>
    public IReadOnlyCollection<int> OthersBlocking => _othersBlocking;

    private readonly Dictionary<int, int> _othersSleeping = new();

    /// <summary>Welche anderen Spieler gerade schlafen, und wohin ihr Kopfende zeigt (Richtung 0 bis 3).</summary>
    public IReadOnlyDictionary<int, int> OthersSleeping => _othersSleeping;

    private bool _slotKnown; // das gewählte Feld der Schnellleiste steht fest

    /// <summary>Was im Inventarfenster am Mauszeiger hängt.</summary>
    public ItemStack Cursor { get; private set; }

    /// <summary>Angezogene Rüstung: Kopf, Brust, Beine, Füße.</summary>
    public ItemStack[] Armor { get; } = Enumerable.Repeat(ItemStack.Empty, ArmorRules.Slots).ToArray();

    /// <summary>Rüstungs-Baukasten: woraus die zusammengebauten Stücke bestehen (vom Server gemeldet).</summary>
    public ArmorBook Builds { get; } = new();

    /// <summary>Welche Teile an den Schusswaffen sitzen, nach Bauartnummer.</summary>
    public GunBook Guns { get; } = new();

    /// <summary>Amboss-Umbau, Teil B: was in der Nebenhand liegt (links neben der Schnellleiste).</summary>
    public ItemStack OffHand { get; private set; }

    /// <summary>Das 3×3-Herstellraster.</summary>
    public ItemStack[] Grid { get; } = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();

    /// <summary>Geöffneter Block mit Inhalt (Feuerstelle, Brenngrube, Gefäß), null = keiner.</summary>
    public ContainerMsg? Container { get; private set; }

    /// <summary>Weitere offene Behälter in den Nebenfenstern; null, wo keines offen ist.</summary>
    public ContainerMsg?[] Sides { get; } = new ContainerMsg?[SideWindows.Max];

    /// <summary>Offenes Lagerbrett mit dem Inhalt des Lagers, null = keines.</summary>
    public TerminalMsg? Terminal { get; private set; }

    /// <summary>Denkendes Lager: Zellen, Fertiger und Aufträge am offenen Lagerfenster.</summary>
    public CraftStateMsg Crafting { get; private set; } = CraftStateMsg.None;

    /// <summary>Was die Fertiger gerade herstellen können; null, solange der Server noch rechnet oder die Ansicht zu ist.</summary>
    public ushort[]? Craftable { get; private set; }

    /// <summary>Was das Raster gerade ergibt (null = nichts).</summary>
    public Recipe? GridRecipe => Recipes.Match(Grid);

    /// <summary>Was dabei herauskommt, Töpferware in der Farbe der Zutat; leer ohne Rezept.</summary>
    public ItemStack GridOutput => GridRecipe is { } r ? Content.Wardrobe.Crafted(Clays.Crafted(r.Output, Grid), Grid) : ItemStack.Empty;

    /// <summary>
    /// Verbindet und meldet an. Wirft eine Ausnahme mit verständlichem Text, wenn es nicht klappt; <see cref="JoinPasswordException"/>, wenn es am Passwort
    /// liegt. <paramref name="password"/> geht nie über das Netz (<see cref="JoinPassword"/>).
    /// </summary>
    public static GameClient Connect(string host, int port, string playerName, TimeSpan timeout, Players.Appearance look = default, string? password = null,
        ClientIdentity? identity = null)
    {
        identity ??= ClientIdentity.Throwaway;
        bool asked = false;
        var conn = Connection.ConnectTo(host, port, timeout);
        conn.Send(new HelloMsg(Protocol.Version, playerName, look.Code));

        WelcomeMsg? welcome = null;
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (conn.TryReceive(out var msg))
            {
                switch (msg)
                {
                    case WelcomeMsg w:
                        welcome = w;
                        continue;
                    case ShroomsMsg names when welcome is not null: // gleich danach: Ohne sie stünde in den ersten Bildern überall nur „Pilz“
                        return new GameClient(conn, welcome, ShroomLore.Told(names.Names, names.Known)) { _identity = identity, _playerName = playerName };
                    case PasswordChallengeMsg question when welcome is null && !asked:
                        asked = true;
                        if (JoinPassword.Clean(password).Length == 0)
                        {
                            conn.Close("Passwort fehlt");
                            throw new JoinPasswordException("Der Server verlangt ein Passwort.", true);
                        }
                        conn.Send(new PasswordAnswerMsg(JoinPassword.Proof(JoinPassword.Key(password!, question.Salt), question.Nonce, playerName)));
                        deadline = DateTime.UtcNow + timeout;
                        continue;
                    case IdentityAskMsg ask when welcome is null: // der Name ist schon vergeben: ausweisen
                        conn.Send(new IdentityAnswerMsg(identity.PublicKey, identity.Sign(ask.Nonce, playerName)));
                        deadline = DateTime.UtcNow + timeout;
                        continue;
                    case RejectMsg r:
                        conn.Close(r.Reason);
                        throw asked ? new JoinPasswordException("Abgelehnt: " + r.Reason, false) : new IOException("Abgelehnt: " + r.Reason);
                    default:
                        conn.Close("Unerwartete Antwort");
                        throw new IOException("Unerwartete Antwort vom Server: " + msg.Type);
                }
            }
            if (conn.IsClosed) throw new IOException(conn.CloseReason ?? "Verbindung beendet");
            Thread.Sleep(5);
        }
        conn.Close("Zeitüberschreitung");
        throw new IOException("Der Server hat nicht rechtzeitig geantwortet.");
    }

    /// <summary>Holt eingegangene Nachrichten ab, wendet sie auf die Welt an und meldet sie.</summary>
    public void Poll(Action<ClientEvent> onEvent, int maxMessages = 2000)
    {
        int n = 0;
        while (n++ < maxMessages && _conn.TryReceive(out var msg))
        {
            switch (msg)
            {
                case ChunkDataMsg c:
                    World.PutChunk(c.Chunk);
                    onEvent(new ClientEvent.ChunkLoaded(c.Chunk.Pos));
                    break;
                case ChunkUnloadMsg u:
                    if (World.RemoveChunk(u.Pos)) onEvent(new ClientEvent.ChunkUnloaded(u.Pos));
                    break;
                case ChiselShapeMsg cs:
                {
                    // Umbau Schritt 7: neue Form eines gemeißelten Blocks, das Netz des Chunks neu bauen
                    if (World.SetShape(cs.Pos, cs.Bits.Length == 0 ? null : cs.Bits))
                    {
                        if (cs.Bits.Length > 0) World.SetShapeWater(cs.Pos, cs.Water); // Teil 4: Wasser im Block
                        ushort id = World.GetBlock(cs.Pos);
                        onEvent(new ClientEvent.BlockChanged(cs.Pos, id, id));
                    }
                    break;
                }
                case InlayMsg inlay:
                {
                    // Konstruktionsblock: ein Kabel kam hinein oder heraus, das Netz des Chunks neu bauen
                    if (World.SetInlay(inlay.Pos, inlay.Value))
                    {
                        ushort id = World.GetBlock(inlay.Pos);
                        onEvent(new ClientEvent.BlockChanged(inlay.Pos, id, id));
                    }
                    break;
                }
                case BlockChangedMsg b:
                {
                    ushort? old = World.SetBlock(b.Pos, b.Block);
                    if (!Signs.IsWritable(b.Block) && !Content.GardenIds.IsMailbox(b.Block)) _signs.Remove(b.Pos);
                    if (old is not null && old != b.Block) onEvent(new ClientEvent.BlockChanged(b.Pos, old.Value, b.Block));
                    break;
                }
                case PlayerJoinedMsg j:
                    onEvent(new ClientEvent.PlayerJoined(j.PlayerId, j.Name, j.Position, j.Yaw, j.Pitch, new Players.Appearance(j.Look)));
                    break;
                case PlayerLeftMsg l:
                    _othersHeld.Remove(l.PlayerId);
                    _othersLook.Remove(l.PlayerId);
                    _othersHealth.Remove(l.PlayerId);
                    _othersBlocking.Remove(l.PlayerId);
                    _othersSleeping.Remove(l.PlayerId);
                    Fishing.Remove(l.PlayerId);
                    Seated.Remove(l.PlayerId);
                    FloorSitters.Remove(l.PlayerId);
                    onEvent(new ClientEvent.PlayerLeft(l.PlayerId));
                    break;
                case PlayerSleepMsg ps:
                    if (ps.Sleeping) _othersSleeping[ps.PlayerId] = ps.Facing;
                    else _othersSleeping.Remove(ps.PlayerId);
                    onEvent(new ClientEvent.PlayerSleeping(ps.PlayerId, ps.Sleeping, ps.Facing));
                    break;
                case PlayerMovedMsg m:
                    onEvent(new ClientEvent.PlayerMoved(m.PlayerId, m.Position, m.Yaw, m.Pitch));
                    break;
                case ArmorBuildMsg build:
                    Builds.Set(build.Handle, build.Parts);
                    onEvent(new ClientEvent.ArmorBuildChanged(build.Handle));
                    break;
                case GunBuildMsg gun:
                    Guns.Set(gun.Number, gun.Build);
                    onEvent(new ClientEvent.GunBuildAdded(gun.Number));
                    break;
                case PlayerWornMsg worn:
                    onEvent(new ClientEvent.PlayerWorn(worn.PlayerId, worn.Worn, worn.Builds));
                    break;
                case PlayerBagsMsg bags:
                    onEvent(new ClientEvent.PlayerBags(bags.PlayerId, bags.Bags));
                    break;
                case PlayerHeldMsg h:
                    _othersHeld[h.PlayerId] = (h.Main, h.Off);
                    _othersLook[h.PlayerId] = (h.Look, h.OffLook);
                    if (h.Blocking) _othersBlocking.Add(h.PlayerId); else _othersBlocking.Remove(h.PlayerId);
                    onEvent(new ClientEvent.PlayerHeld(h.PlayerId, h.Main, h.Off, h.Blocking, h.Look, h.OffLook));
                    break;
                case Content.OverlayMsg laid:
                {
                    // Auflagen auf einem Block: das Netz des Chunks neu bauen, der Block bleibt derselbe
                    if (World.SetOverlays(laid.Pos, laid.Sides))
                    {
                        ushort id = World.GetBlock(laid.Pos);
                        onEvent(new ClientEvent.BlockChanged(laid.Pos, id, id));
                    }
                    break;
                }
                case ContentMsg own:
                    ContentPacks.Of(own.Pack).Apply(this, own);
                    onEvent(new ClientEvent.ContentNews(own));
                    break;
                case PlayerHealthMsg ph:
                    _othersHealth[ph.PlayerId] = ph.Fraction;
                    onEvent(new ClientEvent.PlayerHealth(ph.PlayerId, ph.Fraction));
                    break;
                case InventoryUpdateMsg inv:
                    Inventory.Load(inv.Slots, inv.Layout);
                    // Nur beim Beitritt: Danach wählt allein dieser Spieler. Eine Meldung von kurz vor dem Umschalten nähme es sonst im Bild zurück.
                    if (!_slotKnown) Inventory.Select(inv.Selected);
                    _slotKnown = true;
                    Cursor = inv.Cursor;
                    for (int i = 0; i < Grid.Length; i++) Grid[i] = i < inv.Grid.Length ? inv.Grid[i] : ItemStack.Empty;
                    for (int i = 0; i < Armor.Length; i++) Armor[i] = i < inv.Armor.Length ? inv.Armor[i] : ItemStack.Empty;
                    OffHand = inv.OffHand;
                    onEvent(new ClientEvent.InventoryChanged());
                    break;
                case InventoryClosedMsg:
                    if (_closing > 0) _closing--;
                    break;
                case ContainerMsg when _closing > 0: // noch unterwegs gewesen, das Fenster ist schon zu
                case SideWindowMsg when _closing > 0:
                case TerminalMsg when _closing > 0:
                case CraftStateMsg when _closing > 0:
                case CraftableMsg when _closing > 0:
                    break;
                case CraftStateMsg craft:
                    Crafting = craft;
                    onEvent(new ClientEvent.CraftingChanged());
                    break;
                case CraftableMsg can:
                    Craftable = can.Items;
                    onEvent(new ClientEvent.CraftingChanged());
                    break;
                case ContainerMsg c:
                    Container = c.Kind == ContainerKind.None ? null : c;
                    if (Container is not null) Terminal = null;
                    onEvent(new ClientEvent.ContainerChanged());
                    break;
                case SideWindowMsg side:
                    Sides[side.Window] = side.State.Kind == ContainerKind.None ? null : side.State;
                    onEvent(new ClientEvent.SideWindowChanged());
                    break;
                case WorkpieceMsg wp:
                    if (wp.Kind == WorkKind.None) _workpieces.Remove(wp.Pos);
                    else _workpieces[wp.Pos] = Workpiece.Unpack(wp.Kind, wp.Recipe, wp.Cells);
                    onEvent(new ClientEvent.WorkpieceChanged(wp.Pos, wp.Choose));
                    break;
                case AnvilMsg am:
                    if (am.Voxels.Length == 0) _anvils.Remove(am.Pos);
                    else _anvils[am.Pos] = new AnvilView(am.Item, am.Recipe, AnvilWork.Unpack(am.Voxels), am.Turns);
                    onEvent(new ClientEvent.AnvilChanged(am.Pos));
                    break;
                case BenchStateMsg bench:
                    if (bench.View is { } onBench) _benches[bench.Pos] = onBench;
                    else _benches.Remove(bench.Pos);
                    onEvent(new ClientEvent.BenchChanged(bench.Pos));
                    break;
                case GunLitMsg lit:
                    onEvent(new ClientEvent.GunLit(lit.Player));
                    break;
                case GunShotMsg shot:
                    onEvent(new ClientEvent.GunFired(shot));
                    break;
                case GunCaseMsg cases:
                    onEvent(new ClientEvent.GunCases(cases.Player, cases.Case, cases.Count));
                    break;
                case BulletHitsMsg bullets:
                    onEvent(new ClientEvent.BulletsHit(bullets.Hits));
                    break;
                case BenchOpenMsg open:
                    onEvent(new ClientEvent.BenchOpened(open.Pos, open.Refit));
                    break;
                case SolderStateMsg so:
                    if (so.View is { } solder) _solders[so.Pos] = solder;
                    else _solders.Remove(so.Pos);
                    onEvent(new ClientEvent.SolderChanged(so.Pos));
                    break;
                case WorksRateMsg rate:
                    OnWorksRate(rate);
                    break;
                case DrillStateMsg drill:
                    OnDrillState(drill, onEvent);
                    break;
                case SmokeStateMsg smoke:
                    OnSmokeState(smoke);
                    break;
                case DryStateMsg dry:
                    OnDryState(dry);
                    break;
                case DrillCoreMsg core:
                    onEvent(new ClientEvent.CoreShown(core.Core));
                    break;
                case SignTextMsg sign:
                    if (sign.Text.Length == 0) _signs.Remove(sign.Pos);
                    else _signs[sign.Pos] = sign.Text;
                    onEvent(new ClientEvent.SignChanged(sign.Pos, sign.Edit));
                    break;
                case DisplayMsg d:
                    if (d.Items.Length == 0) _displays.Remove(d.Pos);
                    else _displays[d.Pos] = d.Items;
                    HearShelf(d); // GameClient.Shelves.cs
                    onEvent(new ClientEvent.DisplayChanged(d.Pos));
                    break;
                case SmithStateMsg sm:
                    Smith = !sm.Open ? null : new SmithView(sm.Anvil, sm.Item);
                    onEvent(new ClientEvent.SmithChanged());
                    break;
                case TerminalMsg t:
                    Terminal = t.Tier == 0 ? null : t;
                    if (Terminal is not null) Container = null;
                    else ForgetCrafting();
                    onEvent(new ClientEvent.TerminalChanged());
                    break;
                case TeleportMsg t:
                    IsDead = false; // Wiederbelebt oder zurückgesetzt
                    onEvent(new ClientEvent.Teleported(t.Position));
                    break;
                case TimeMsg time:
                    // Kleine Abweichungen weich ausgleichen, große (Zeit gestellt) sofort übernehmen.
                    double diff = time.TotalDays - Calendar.TotalDays;
                    Calendar.TotalDays = System.Math.Abs(diff) > 0.01 * time.Rate || time.Rate != TimeRate ? time.TotalDays : Calendar.TotalDays + diff * 0.5;
                    TimeRate = time.Rate;
                    break;
                case SleepMsg sleep:
                    Sleeping = sleep.Sleeping ? (sleep.Pos, sleep.Facing) : null;
                    if (!sleep.Sleeping) TimeRate = 1;
                    onEvent(new ClientEvent.SleepChanged(sleep.Sleeping));
                    break;
                case ChatMsg chat:
                    onEvent(new ClientEvent.Chat(chat.Kind, chat.Text));
                    break;
                case ShroomsMsg shrooms:
                    Shrooms = ShroomLore.Told(shrooms.Names, shrooms.Known);
                    onEvent(new ClientEvent.ShroomsChanged());
                    break;
                case WorldRulesMsg rules: // ein Admin hat eine Regel geändert
                    Rules = rules.Rules;
                    onEvent(new ClientEvent.RulesChanged());
                    break;
                case WiresMsg wires:
                    if (wires.Reset) World.Wires.Clear();
                    foreach (var wire in wires.Removed) World.Wires.Remove(wire);
                    foreach (var wire in wires.Added) World.Wires.Add(wire);
                    break;
                case WireStartMsg start:
                    WireStart = start.Active ? (start.Pos, start.Form) : null;
                    break;
                case GantryMsg gantry:
                    if (gantry.Width == 0) Gantries.Remove(gantry.Core);
                    else if (Gantries.TryGetValue(gantry.Core, out var known)) known.Apply(gantry);
                    else Gantries[gantry.Core] = new GantryView(gantry);
                    break;
                case BandLinkMsg link: // Bandverbinder: die gemerkte Rolle hervorheben
                    BandStart = link.Active ? link.Pos : null;
                    break;
                case SoundMsg sound:
                    onEvent(new ClientEvent.SoundPlayed(sound.Sound, sound.Position, sound.Gain, sound.Pitch));
                    break;
                case WeatherMsg weather: // Grafik-Plan, Teil 9
                    (Weather, NaturalWeather, ForcedWeather, WeatherSpell) = (weather.State, weather.Natural, weather.Force, weather.Spell / 100.0);
                    TakeSky(weather); // GameClient.Sky.cs
                    break;
                case ClimateMapMsg climate:
                    TakeClimateMap(climate); // GameClient.ClimateMap.cs
                    break;
                case PlayerStatsMsg stats:
                    Stats = stats;
                    onEvent(new ClientEvent.StatsChanged());
                    break;
                case PlayerHurtMsg hurt:
                    onEvent(new ClientEvent.Hurt(hurt.Amount, hurt.Cause));
                    break;
                case DeathMsg death:
                    IsDead = true;
                    onEvent(new ClientEvent.Died(death.Text, death.Lives));
                    break;
                case KnockbackMsg kb:
                    onEvent(new ClientEvent.Knockback(kb.Velocity));
                    break;
                case EntitySpawnMsg es:
                {
                    var e = new ClientEntity(es.Id, es.Kind, es.Position, es.Yaw, es.ItemId, es.Count, es.Look);
                    if (Entities.TryGetValue(es.Id, out var before) && before.Kind == es.Kind) (e.Harness, e.BehindAnimal, e.PlowDown, e.FieldLoad) = (before.Harness, before.BehindAnimal, before.PlowDown, before.FieldLoad); // neu gemeldet, das Halfter bleibt dran
                    Entities[e.Id] = e;
                    KnowBoat(e);
                    KnowWagon(e);
                    onEvent(new ClientEvent.EntityAdded(e));
                    break;
                }
                case EntityMovesMsg moves:
                    foreach (var m in moves.Moves)
                    {
                        if (!Entities.TryGetValue(m.Id, out var e)) continue;
                        e.Position = m.Position;
                        e.Yaw = m.Yaw;
                        if (Wagons.TryGetValue(m.Id, out var wagon)) wagon.HearLoose(m.Position, m.Yaw);
                    }
                    break;
                case EntityRemoveMsg er:
                    Boats.Remove(er.Id);
                    Wagons.Remove(er.Id);
                    if (Entities.Remove(er.Id)) onEvent(new ClientEvent.EntityRemoved(er.Id));
                    break;
                case EntityHurtMsg eh:
                    onEvent(new ClientEvent.EntityHurt(eh.Id));
                    break;
                case EntityMoodMsg mood:
                    if (Entities.TryGetValue(mood.Id, out var beast)) beast.Mood = mood.Mood;
                    break;
                case EntityStrikeMsg strike:
                    onEvent(new ClientEvent.EntityStrike(strike.Id));
                    break;
                case OreScanMsg scan:
                    OreDots = scan.Dots;
                    onEvent(new ClientEvent.OreScanned());
                    break;
                case HammerStateMsg hammer:
                    onEvent(new ClientEvent.HammerChanged(hammer));
                    break;
                case HarnessMsg harness:
                    if (Entities.TryGetValue(harness.EntityId, out var harnessed)) harnessed.Harness = harness.On ? harness : null;
                    break;
                case DraftGearMsg gear:
                    if (Entities.TryGetValue(gear.EntityId, out var geared)) (geared.BehindAnimal, geared.PlowDown) = (gear.BehindAnimal, gear.PlowDown);
                    break;
                case FarTileMsg or FarStaleMsg or FarRefuseMsg: // GameClient.FarLand.cs
                    HandleFarLand(msg);
                    break;
                case EntityMarkMsg mark:
                    if (Entities.TryGetValue(mark.EntityId, out var marked)) marked.SetMark(mark);
                    break;
                case FishingStateMsg fishing:
                    var phaseBefore = Fishing.TryGetValue(fishing.PlayerId, out var lineBefore) ? lineBefore.Phase : FishingPhase.None;
                    if (fishing.Phase is FishingPhase.None or FishingPhase.Lost) Fishing.Remove(fishing.PlayerId);
                    else Fishing[fishing.PlayerId] = fishing;
                    if (fishing.Phase != phaseBefore) onEvent(new ClientEvent.FishingChanged(phaseBefore, fishing));
                    break;
                case SoilInfoMsg soil:
                    Soil = soil;
                    break;
                case BushInfoMsg bush:
                    Bush = bush;
                    break;
                case RecordMsg record:
                    (Record, RecordVersion) = (record.Record, RecordVersion + 1); // GameClient.Record.cs
                    break;
                case ShroomInfoMsg shrooms:
                    WatchedShrooms = shrooms;
                    break;
                case MarksMsg or MarkChangedMsg or SamplesMsg: // GameClient.Marks.cs
                    HandleMarks(msg);
                    break;
                case PingMsg or PlayerListMsg or PrivateChatMsg or PlayerGestureMsg or MarkOffersMsg or GroupMarksMsg:
                    HandleTogether(msg, onEvent); // GameClient.Together.cs
                    break;
                case SitMsg sit:
                    Handle(sit); // GameClient.Furniture.cs
                    break;
                case BoatStateMsg or BoatMoveMsg or BoatSeatMsg or BoatPushMsg: // GameClient.Boats.cs
                    Handle(msg, onEvent);
                    break;
                case WagonStateMsg or WagonMoveMsg or WagonSeatMsg: // GameClient.Wagons.cs
                    HandleWagons(msg, onEvent);
                    break;
            }
        }

        if (_conn.IsClosed && !_disconnectReported)
        {
            _disconnectReported = true;
            onEvent(new ClientEvent.Disconnected(_kickedFor ?? _conn.CloseReason ?? "Verbindung getrennt"));
        }
    }

    public void SendMove(Vec3d position, float yaw, float pitch, bool sneak = false)
    {
        _windSpot = (position.X, position.Z);
        _conn.Send(new MoveMsg(position, yaw, pitch, sneak));
    }

    /// <summary>Eine Nachricht eines Inhaltspakets an den Server.</summary>
    public void SendContent(ContentMsg msg) => _conn.Send(msg);

    /// <summary>Lässt die Uhr zwischen den Abgleichen des Servers weiterlaufen.</summary>
    public void AdvanceTime(double seconds)
    {
        Calendar.TotalDays += seconds * Calendar.DaysPerSecond * TimeRate;
        World.Tide = Tides.Now(Calendar, Rules); // Ebbe und Flut
    }

    /// <summary>Aufstehen: der Spieler hat sich bewegt oder geklickt, während er schläft.</summary>
    public void WakeUp() => _conn.Send(new WakeUpMsg());

    public void SendChat(string text)
    {
        text = text.Trim();
        if (text.Length == 0) return;
        _conn.Send(new ChatSendMsg(text.Length > ChatSendMsg.MaxLength ? text[..ChatSendMsg.MaxLength] : text));
    }

    public void RequestBreak(BlockPos pos) => _conn.Send(new BreakBlockMsg(pos));

    public void RequestPlace(BlockPos pos, int face = -1, PlaceSpot? spot = null) =>
        _conn.Send(new PlaceBlockMsg(pos, (byte)Inventory.Selected, face < 0 ? (byte)255 : (byte)face, spot ?? PlaceSpot.None));

    /// <summary>Das Lagerbrett in der Hand an die Seite <paramref name="face"/> (PowerNet-Richtung) der Lagerleitung bei <paramref name="pos"/> setzen.</summary>
    /// <summary>Umbau Schritt 7: mit dem Meißel auf den Würfel (x, y, z) des Blocks schlagen, <paramref name="width"/> Würfel breit.</summary>
    public void Chisel(BlockPos pos, int x, int y, int z, int width) => _conn.Send(new ChiselMsg(pos, (byte)x, (byte)y, (byte)z, (byte)width));

    public void AttachToPipe(BlockPos pos, int face) => _conn.Send(new AttachToPipeMsg(pos, (byte)face, (byte)Inventory.Selected));

    public void SelectSlot(int slot)
    {
        _slotKnown = true;
        Inventory.Select(slot);
        _conn.Send(new SelectSlotMsg((byte)Inventory.Selected));
    }

    /// <summary>
    /// Nächstes Tier, Monster, Kadaver oder Knochen auf dem Blickstrahl innerhalb von <paramref name="reach"/>
    /// (liegende Gegenstände zählen nicht). Fische nur mit <paramref name="fish"/>: Man sticht nach ihnen, sonst schwimmen sie nur im Weg.
    /// Ohne <paramref name="swarm"/> geht der Blick durch aufgebrachte Bienen hindurch.
    /// </summary>
    public (int Id, double Distance)? PickCreature(Vec3d eye, Vec3d dir, double reach, bool fish = false, Func<int, bool>? skip = null, bool swarm = true)
    {
        (int Id, double Distance)? best = null;
        foreach (var e in Entities.Values)
        {
            double half, height;
            if (e.Id == MountId || e.Id == PillionId && PillionId != 0) continue; // das eigene Reittier (Content/Riding)
            if (Boats.TryGetValue(e.Id, out var boat))
            {
                if (_seat?.Boat != e.Id && HitBoat(boat, eye, dir) is { } far && far <= reach && (best is null || far < best.Value.Distance)) best = (e.Id, far);
                continue;
            }
            if (Wagons.TryGetValue(e.Id, out var wagon))
            {
                if (HitWagon(wagon, eye, dir) is { } far && far <= reach && (best is null || far < best.Value.Distance)) best = (e.Id, far);
                continue;
            }
            if (e.Kind == EntityKind.Fish)
            {
                if (fish && FishOf(e) is var (kind, size) && Fishes.Hit(kind, size, e.Position, eye, dir) is { } bite && bite <= reach && (best is null || bite < best.Value.Distance))
                    best = (e.Id, bite);
                continue;
            }
            if (!swarm && e.Kind == Content.Thrown.ThrownKinds.BeeMob) continue;
            // Falter nur mit dem Kescher anvisieren, sonst stünden sie beim Abbauen im Weg
            if (e.Kind == EntityKind.Butterfly && Inventory.SelectedStack.Id != ItemIds.ButterflyNet) continue;
            if (e.Kind == EntityKind.Butterfly) (half, height) = (Butterflies.HalfWidth, Butterflies.Height);
            else if (Remains.Is(e.Kind)) (half, height) = Remains.Size(e.Kind, (EntityKind)e.ItemId, e.Breed);
            else if (Creatures.IsCreature(e.Kind) && Creatures.TryGet(e.Kind) is not null && Breeds.Def(e.Kind, e.Breed) is var def) (half, height) = (def.HalfWidth, def.Height);
            else if (e.Kind == EntityKind.Cart) (half, height) = (CartShape.HalfWidth, CartShape.Height);
            else if (Content.Thrown.ThrownKinds.Size(e.Kind) is { } size) (half, height) = size; // Strohpuppe, Bienenvolk
            else continue;
            if (skip?.Invoke(e.Id) == true) continue;
            double w = half + 0.1; // etwas großzügiger treffen
            var lo = new Vec3d(e.Position.X - w, e.Position.Y, e.Position.Z - w);
            var hi = new Vec3d(e.Position.X + w, e.Position.Y + height + 0.1, e.Position.Z + w);
            if (RayBox(eye, dir, lo, hi) is { } d && d <= reach && (best is null || d < best.Value.Distance)) best = (e.Id, d);
        }
        return best;
    }

    /// <summary>Art und Größe eines gemeldeten Fischs: Sie stehen in den Feldern für Gegenstand und Anzahl (Hundertstel).</summary>
    public static (FishDef Kind, double Size) FishOf(ClientEntity e) =>
        (Fishes.All[System.Math.Min((int)e.ItemId, Fishes.All.Length - 1)], System.Math.Clamp(e.Count, 20, 300) / 100.0);

    /// <summary>Abstand bis zum Eintritt in einen achsenparallelen Quader, oder null.</summary>
    public static double? RayBox(Vec3d o, Vec3d d, Vec3d lo, Vec3d hi)
    {
        double tMin = 0, tMax = double.MaxValue;
        for (int axis = 0; axis < 3; axis++)
        {
            double oa = axis == 0 ? o.X : axis == 1 ? o.Y : o.Z;
            double da = axis == 0 ? d.X : axis == 1 ? d.Y : d.Z;
            double la = axis == 0 ? lo.X : axis == 1 ? lo.Y : lo.Z;
            double ha = axis == 0 ? hi.X : axis == 1 ? hi.Y : hi.Z;
            if (System.Math.Abs(da) < 1e-12)
            {
                if (oa < la || oa > ha) return null;
                continue;
            }
            double t1 = (la - oa) / da, t2 = (ha - oa) / da;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tMin = System.Math.Max(tMin, t1);
            tMax = System.Math.Min(tMax, t2);
            if (tMin > tMax) return null;
        }
        return tMin;
    }

    /// <summary>
    /// Rechtsklick auf einen Block (Beeren pflücken); <paramref name="spot"/>: auf welche Stelle, wo es darauf ankommt (Regal), <paramref name="many"/>: mit Strg,
    /// <paramref name="face"/>: auf welche Seite, <paramref name="fine"/>: was genau im Regal (<see cref="ShelfClick"/>).
    /// </summary>
    public void UseBlock(BlockPos pos, bool sneak = false, PlaceSpot? spot = null, bool many = false, byte face = UseBlockMsg.NoFace, int fine = 0) =>
        _conn.Send(new UseBlockMsg(pos, sneak, spot ?? PlaceSpot.None, many, face, fine));
    public void Ignite(BlockPos pos, bool finish) => _conn.Send(new IgniteMsg(pos, finish));

    /// <summary>Handmühle von Hand drehen; solange die Maustaste gehalten wird, wiederholen.</summary>
    public void Grind(BlockPos pos) => _conn.Send(new GrindMsg(pos));

    /// <summary>Das Werkzeug in der Hand hat getroffen: einen Stamm (<see cref="HandworkMsg.Block"/>) oder ein Stück am Boden.</summary>
    public void Work(BlockPos pos, byte slot = HandworkMsg.Block) => _conn.Send(new HandworkMsg(pos, slot));

    /// <summary>Isst, was im gewählten Feld liegt.</summary>
    public void Eat() => _conn.Send(new EatMsg((byte)Inventory.Selected));

    /// <summary>Wendet das Heilmittel im gewählten Feld am anderen Spieler <paramref name="playerId"/> an (Verband, Umschlag, Salbe).</summary>
    public void HealOther(int playerId) => _conn.Send(new HealOtherMsg(playerId, (byte)Inventory.Selected));

    /// <summary>Wirft einen Gegenstand oder den ganzen Stapel aus dem gewählten Feld.</summary>
    public void Drop(bool wholeStack) => _conn.Send(new DropItemMsg((byte)Inventory.Selected, wholeStack, Inventory.Layout));

    public void Respawn() => _conn.Send(new RespawnMsg());

    /// <summary>Gewähltes Feld der Schnellleiste mit der Nebenhand tauschen (Taste X).</summary>
    public void SwapHands() => _conn.Send(new SwapHandsMsg());

    /// <summary>Klick im Inventarfenster. Button: 0 links, 1 rechts, 2 Umschalt+links.</summary>
    public void ClickSlot(SlotArea area, int slot, int button) => _conn.Send(new ClickSlotMsg(area, (byte)slot, (byte)button, Inventory.Layout));

    /// <summary>Mit offenem Fenster einen Behälter in der Welt daneben öffnen (oder wieder schließen): einen Block oder, wenn angegeben, ein Fahrzeug.</summary>
    public void OpenBeside(BlockPos pos, int entity = -1) => _conn.Send(new OpenBesideMsg(pos, entity));

    public void CloseSide(int window) => _conn.Send(new CloseSideMsg((byte)window));

    /// <summary>Das Rezept ins Raster legen, mit <paramref name="many"/> so viele Portionen wie möglich.</summary>
    public void FillRecipe(int recipeId, bool many = false) => _conn.Send(new FillRecipeMsg((ushort)recipeId, many));

    /// <summary>Das zuletzt benutzte Rezept noch einmal (Taste R im Fenster).</summary>
    public void RepeatRecipe(bool many) => _conn.Send(new RepeatRecipeMsg(many));

    /// <summary>„Alles nehmen“ oder „Gleiches einlagern“ am Behälter dieses Bereichs.</summary>
    public void ContainerAction(SlotArea area, ContainerAction action) => _conn.Send(new ContainerActionMsg(area, action));

    /// <summary>Die Taschen (<see cref="SlotArea.Inventory"/>) oder den Behälter dieses Bereichs sortieren.</summary>
    public void Sort(SlotArea area) => _conn.Send(new SortMsg(area));

    /// <summary>Den angesehenen Block aus den Taschen auf diesen Leistenplatz holen (<see cref="Items.PickBlock"/>).</summary>
    public void PickBlock(BlockPos pos, int slot) => _conn.Send(new PickBlockMsg(pos, (byte)slot));

    private bool _refill = true; // so fängt auch der Server an

    /// <summary>Ob aus den Taschen nachgerückt werden soll; nur eine Änderung geht an den Server.</summary>
    public void WishRefill(bool on)
    {
        if (on == _refill) return;
        _refill = on;
        _conn.Send(new ComfortSettingsMsg(on));
    }

    /// <summary>Stapel am Mauszeiger auf mehrere Felder verteilen (links gleichmäßig, rechts je eines).</summary>
    public void SpreadSlots(bool oneEach, IReadOnlyList<(SlotArea Area, int Slot)> slots) =>
        _conn.Send(new SpreadSlotsMsg(oneEach, slots.Select(s => (s.Area, (byte)s.Slot)).ToArray(), Inventory.Layout));

    /// <summary>Klick ins Raster des Lagerbretts (siehe <see cref="TerminalClickMsg"/>).</summary>
    public void TerminalClick(ushort itemId, int data, int button, int extra = 0, byte hue = 0) => _conn.Send(new TerminalClickMsg(itemId, data, (byte)button, extra, hue));

    public void TerminalStoreAll() => _conn.Send(new TerminalStoreAllMsg());

    public void TerminalPin(ushort itemId) => _conn.Send(new TerminalPinMsg(itemId));

    /// <summary>Aufträge am offenen Lagerfenster; was die Werte bedeuten, steht an <see cref="CraftAction"/>.</summary>
    public void Craft(CraftAction action, ushort item = 0, int count = 0, int order = 0)
    {
        if (action == CraftAction.Watch) Craftable = null;
        _conn.Send(new CraftActionMsg(action, item, count, order));
    }

    /// <summary>Mit dem Handterminal in der Hand das Lager per Funk öffnen.</summary>
    public void OpenHandTerminal() => _conn.Send(new HandTerminalMsg());

    private void ForgetCrafting() => (Crafting, Craftable) = (CraftStateMsg.None, null);

    /// <summary>Einstellung im offenen Fenster (Schmiedestück, Truhen-Regel, Vorrat).</summary>
    public void ContainerSetting(SettingKey key, int value) => _conn.Send(new ContainerSettingMsg(key, value));

    /// <summary>Steuerkasten: eine Stelle der Regel im offenen Fenster ändern (Zahlen als Schritt).</summary>
    public void ControlEdit(ControlField field, int value) => _conn.Send(new ControlEditMsg(field, value));

    /// <summary>Hammerschlag auf den Amboss.</summary>
    public void AnvilHit(BlockPos pos) => _conn.Send(new AnvilHitMsg(pos));

    /// <summary>So viele Schließ-Meldungen hat der Server noch nicht bestätigt.</summary>
    private int _closing;

    public void CloseInventory()
    {
        Container = null;
        System.Array.Clear(Sides);
        Terminal = null;
        ForgetCrafting();
        _closing++;
        _conn.Send(new CloseInventoryMsg());
    }

    public void Attack(int entityId) => _conn.Send(new AttackMsg(entityId));

    /// <summary>Ausnehmen eines Kadavers: beim Drücken (false) und nach der Haltezeit (true).</summary>
    public void Butcher(int entityId, bool finish) => _conn.Send(new ButcherMsg(entityId, finish));

    /// <summary>Umbauen: das Teil aus dem Feld <paramref name="from"/> an die Waffe im Feld <paramref name="gun"/> setzen, ohne <paramref name="from"/> das Teil abnehmen.</summary>
    public void FitGunPart(int gun, PartSlot slot, int? from, BlockPos bench = default) =>
        _conn.Send(new GunPartMsg((byte)gun, slot, (byte)(from ?? GunPartMsg.Remove), bench, Inventory.Layout));

    /// <summary>Schusswaffe: laden, anlegen, abdrücken.</summary>
    public void Gun(GunAct act, double yaw = 0, double pitch = 0) => _conn.Send(new GunActMsg(act, (float)yaw, (float)pitch));

    /// <summary>Jagd: Bogen spannen oder Speer ausholen (<paramref name="release"/> false) und loslassen (true).</summary>
    public void Shoot(bool release, double yaw, double pitch) => _conn.Send(new ShootMsg(release, (float)yaw, (float)pitch));

    /// <summary>Schnüre im Wasser oder in der Luft, je Spieler (auch die eigene), wie der Server sie zuletzt gemeldet hat.</summary>
    public Dictionary<int, FishingStateMsg> Fishing { get; } = new();

    /// <summary>Angel auswerfen (<paramref name="power"/> 0 bis 1) und was die Hand danach an der Schnur tut.</summary>
    public void Cast(double yaw, double pitch, double power) => _conn.Send(new CastMsg((float)yaw, (float)pitch, (float)power));
    public void Reel(ReelInput input) => _conn.Send(new ReelMsg(input));

    // ---------------- Karte ----------------

    /// <summary>Darf man in dieser Welt die Karte benutzen, und zeigt sie die Farben der Welt (sonst Pergament)?</summary>
    public bool MapAllowed => Rules.AllowMap;
    public bool MapColor => Rules.ColorAccurateWorldMap;

    /// <summary>Darf die Karte Koordinaten nennen (Welteinstellung AllowCoordinateHud)?</summary>
    public bool MapCoordinates => Rules.AllowCoordinateHud;

    /// <summary>Kennung der Welt, unter der dieser Rechner das Erkundete ablegt; zwei Welten mit gleichem Namen haben verschiedene.</summary>
    public string MapKey { get; }

    /// <summary>Die eigenen Marker und Erzproben, wie der Server sie zuletzt gemeldet hat.</summary>
    public List<MapMark> Marks { get; } = [];
    public List<OreSample> Samples { get; } = [];

    /// <summary>Zählt hoch, sobald sich <see cref="Marks"/> oder <see cref="Samples"/> ändern: Dann zeichnet die Karte neu.</summary>
    public int MarksVersion { get; private set; }

    /// <summary>Die Leuchtpunkte des letzten Pings mit dem Erzscanner.</summary>
    public OreDot[] OreDots { get; private set; } = [];

    /// <summary>Erzscanner: ein Ping in diese Richtung (Bogenmaß).</summary>
    public void Scan(double yaw, double pitch) => _conn.Send(new ScanMsg((float)yaw, (float)pitch));

    /// <summary>Die getragene Stirnlampe ein- oder ausschalten.</summary>
    public void ToggleHeadlamp() => _conn.Send(new HeadlampMsg());

    /// <summary>Waschpfanne auswaschen: beim Drücken und nach der Haltezeit.</summary>
    public void Pan(bool finish) => _conn.Send(new PanMsg(finish));

    private readonly Dictionary<BlockPos, Workpiece> _workpieces = new();
    private readonly Dictionary<BlockPos, ItemStack[]> _displays = new();
    private readonly Dictionary<BlockPos, string> _signs = new();

    /// <summary>Was auf den Schildern steht (<see cref="World.Signs"/>), nur die beschrifteten.</summary>
    public IReadOnlyDictionary<BlockPos, string> SignTexts => _signs;

    /// <summary>Ein Schild beschriften, das in Reichweite ist.</summary>
    public void EditSign(BlockPos pos, string text) => _conn.Send(new EditSignMsg(pos, text));

    /// <summary>Was auf Blöcken zu sehen ist (Töpferware, Topf auf dem Feuer), wie der Server es meldet.</summary>
    public IReadOnlyDictionary<BlockPos, ItemStack[]> Displays => _displays;

    private readonly Dictionary<BlockPos, AnvilView> _anvils = new();

    /// <summary>Amboss-Umbau, Teil A: was auf den Ambossen in der Nähe liegt.</summary>
    public IReadOnlyDictionary<BlockPos, AnvilView> Anvils => _anvils;

    private readonly Dictionary<BlockPos, SolderView> _solders = new();

    private readonly Dictionary<BlockPos, BenchView> _benches = new();

    /// <summary>Was auf den Waffenbänken liegt.</summary>
    public IReadOnlyDictionary<BlockPos, BenchView> Benches => _benches;

    /// <summary>Waffenbank: Plan wählen, abräumen, die Arbeitstaste drücken oder loslassen.</summary>
    public void Bench(BenchAction action, BlockPos pos, int plan = 0) => _conn.Send(new BenchMsg(action, pos, plan));

    /// <summary>Was auf den Lötplätzen und in den Lötautomaten liegt.</summary>
    public IReadOnlyDictionary<BlockPos, SolderView> Solders => _solders;

    /// <summary>Am Lötplatz den Lötkolben auf einen Punkt der Platine drücken oder (<paramref name="down"/> false) wieder abheben.</summary>
    public void Solder(BlockPos table, int spot, bool down) => _conn.Send(new SolderMsg(table, spot, down));

    /// <summary>Werkstücke am Boden (Feuerstein klopfen, Ton formen), wie der Server sie meldet.</summary>
    public IReadOnlyDictionary<BlockPos, Workpiece> Workpieces => _workpieces;

    /// <summary>Am Werkstück an <paramref name="pos"/> arbeiten: Vorlage wählen, Würfel setzen oder wegnehmen, Schicht übertragen.</summary>
    public void WorkAction(BlockPos pos, WorkActionKind action, int a = 0, int b = 0, int c = 0, int d = 1) =>
        _conn.Send(new WorkActionMsg(action, pos, a, b, c, d));

    /// <summary>Amboss, an dem gerade geschmiedet wird (Fenster offen), sonst null.</summary>
    public SmithView? Smith { get; private set; }

    /// <summary>Am Amboss schmieden: Vorlage wählen, Hammer anwenden, Barren nachlegen, Stück abnehmen, Fenster schließen.</summary>
    public void SmithAction(SmithActionKind action, BlockPos anvil, int x = 0, int y = 0, SmithMode mode = SmithMode.Hit, int dir = 0, int recipe = 0,
        int layer = -1) =>
        _conn.Send(new SmithActionMsg(action, anvil, x, y, layer, mode, dir, recipe));

    /// <summary>Einen Zug des Lösers am Amboss ausführen (Probelauf und Tests).</summary>
    public void SmithMove(BlockPos anvil, SmithMove m)
    {
        if (m.AddIngot) SmithAction(SmithActionKind.AddIngot, anvil);
        else SmithAction(SmithActionKind.Hammer, anvil, m.X, m.Y, m.Mode, m.Dir, layer: m.Layer);
    }

    /// <summary>Das Stück auf dem Amboss, wie es angezeigt wird (mit Vorlage), oder null.</summary>
    public SmithPiece? PieceOn(BlockPos anvil) =>
        _anvils.TryGetValue(anvil, out var v) && v.Recipe >= 0 ? new SmithPiece(v.Recipe, (byte[])v.Voxels.Clone(), v.Turns) : null;

    /// <summary>
    /// Was das Hammerwerk an <paramref name="hammer"/> gerade tun kann, aus dem, was der Server über den Amboss vor seinem Kopf meldet
    /// (Amboss-Umbau, Teil G: Stand beim Anschauen und Funken).
    /// </summary>
    public TripState HammerState(BlockPos hammer)
    {
        var anvil = PowerNet.HammerAnvil(hammer, World.GetBlock(hammer));
        var item = _anvils.TryGetValue(anvil, out var v) ? v.Item : ItemStack.Empty;
        bool there = Selfcraft.Core.World.Anvils.Is(World.GetBlock(anvil));
        return TripHammers.State(there, item, PieceOn(anvil), soft: there && Selfcraft.Core.World.Anvils.Tier(World.GetBlock(anvil)) < Selfcraft.Core.World.Anvils.Bronze);
    }

    /// <summary>Rechtsklick auf ein Tier, etwa zum Füttern.</summary>
    public void UseEntity(int entityId, bool shift = false) => _conn.Send(new UseEntityMsg(entityId, shift));

    /// <summary>Zuletzt gemeldete Nährstoffe eines Ackers (der, den man zuletzt angeschaut hat).</summary>
    public SoilInfoMsg? Soil { get; private set; }

    /// <summary>Der Beerenstrauch, den man zuletzt angeschaut hat.</summary>
    public BushInfoMsg? Bush { get; private set; }

    /// <summary>Beeren pflücken oder mit dem Messer einen Steckling schneiden: beim Drücken und nach der Haltezeit.</summary>
    public void TendBush(BlockPos pos, bool finish) => _conn.Send(new TendBushMsg(pos, finish));

    /// <summary>Grafik-Plan, Teil 9: Wetter am Ort des Spielers, vom Server.</summary>
    public Selfcraft.Core.Time.WeatherState Weather { get; private set; } = Selfcraft.Core.Time.WeatherState.Clear;

    private BlockPos? _watchedSoil;
    private double _soilTimer;

    /// <summary>
    /// Den angeschauten Acker oder Beerenstrauch beobachten: fragt den Server sofort beim Wechsel und dann jede Sekunde nach seinem Stand.
    /// Null, wenn man keinen anschaut.
    /// </summary>
    public void WatchSoil(BlockPos? field, double delta)
    {
        if (field is not { } f)
        {
            _watchedSoil = null;
            return;
        }
        _soilTimer -= delta;
        if (_watchedSoil == f && _soilTimer > 0) return;
        _watchedSoil = f;
        _soilTimer = 1;
        _conn.Send(new InspectSoilMsg(f));
    }

    /// <summary>Pilzzucht: was zuletzt über einen angesehenen Block gemeldet wurde.</summary>
    public ShroomInfoMsg? WatchedShrooms { get; private set; }

    private (BlockPos Pos, ushort Held)? _watchedShrooms;
    private double _shroomTimer;

    /// <summary>Wie <see cref="WatchSoil"/> für einen Block, in dem Pilze gezogen werden können; mit Brut in der Hand sagt der Server auch, ob ihm hier eine Stelle zu nah ist.</summary>
    public void WatchShrooms(BlockPos? at, double delta)
    {
        if (at is not { } pos)
        {
            _watchedShrooms = null;
            return;
        }
        _shroomTimer -= delta;
        var now = (pos, Inventory.SelectedStack.Id);
        if (_watchedShrooms == now && _shroomTimer > 0) return;
        _watchedShrooms = now;
        _shroomTimer = 1;
        _conn.Send(new InspectShroomsMsg(pos));
    }

    /// <summary>Spielzeit in Minuten seit Weltbeginn (für die Frische von Essen).</summary>
    public double NowMinutes => Calendar.TotalDays * Farming.MinutesPerDay;

    public void Dispose() => _conn.Close("Spiel beendet");
}
