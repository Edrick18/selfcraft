using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    // Strom (Epoche 7, siehe World/Electrics.cs): zweite Reihe, gleich hinter der Wildnis
    public const ushort ElectricFrom = WildsEnd;
    public const ushort CableFrom = ElectricFrom;                 // drei Kabel, je sechs Seiten, an denen sie befestigt sind (Cables)
    public const ushort CableDuct = CableFrom + 18;               // Kabeldurchführung: ein Mauerblock, durch den das Kabel geht
    public const ushort PowerSwitch = CableDuct + 1;              // Stromschalter an der Wand: aus (4 Richtungen), an (4)
    public const ushort Dynamo = PowerSwitch + 8;                 // Dynamo an Rad, Rotor oder Achse (4 Richtungen)
    public const ushort SteamGenerator = Dynamo + 4;              // Dampfgenerator an der Dampfmaschine (4)
    public const ushort Battery = SteamGenerator + 4;             // Akku: fünf Ladestände (0 leer … 4 voll)
    public const ushort ElectricMotor = Battery + 5;              // Elektromotor: aus (4), läuft (4)
    public const ushort DoorDrive = ElectricMotor + 8;            // Türantrieb an der Wand: ohne Strom (4), wach (4)
    public const ushort ElectricFurnace = DoorDrive + 8;          // Elektroofen: kalt (4), heizt (4)
    public const ushort Fridge = ElectricFurnace + 8;             // Kühlschrank: aus (4), kühlt (4)
    public const ushort Charger = Fridge + 8;                     // Ladestation: aus (4), lädt (4)
    public const ushort RadioBoard = Charger + 8;                 // Funkbrett (Lager, Stufe Strom): aus (4), an (4)
    public const ushort ElectricStove = RadioBoard + 8;           // Elektroherd (Stoves): kalt (4), heizt (4)
    public const ushort ElectricLampFrom = ElectricStove + 8;     // elektrische Lampen (ElectricLamps), je aus und an
    public const ushort ElectricEnd = ElectricLampFrom + 20;
}

/// <summary>Was ein Block im Stromnetz ist.</summary>
public enum ElectricPart : byte
{
    None,
    Cable,
    Duct,
    Switch,
    Dynamo,
    SteamGenerator,
    Battery,
    Motor,
    DoorDrive,
    Furnace,
    Fridge,
    Charger,
    RadioBoard,
    Stove,
    Lamp,

    /// <summary>Freileitung (<see cref="Overheads"/>): der Mast steht, der Isolator hängt an einer Fläche.</summary>
    Pole,
    Insulator,

    /// <summary>Moderne (<see cref="Modern"/>): ein Gerät, das seine Gruppe selbst bedient, ein Erzeuger ohne Welle, der Umspanner und ein Schalter, der sich selbst umlegt.</summary>
    Device,
    Solar,
    Transformer,
    Relay,

    /// <summary>Feldschiene (<see cref="Estate"/>): leitet wie ein Kabel, liegt aber auf dem Boden wie ein Block.</summary>
    Rail,
}

/// <summary>
/// Strom (Epoche 7). Vorgabe des Nutzers: Der Einstieg nutzt, was schon steht. Ein <b>Dynamo</b> an Wasserrad, Windrotor oder einer
/// Achse macht aus der übrigen Kraft Strom: wenig, aber ohne Brennstoff und ohne Sorgen. Der <b>Dampfgenerator</b> sitzt an der
/// Dampfmaschine und liefert ein Mehrfaches, solange sie brennt. Kabel verlieren unterwegs etwas (<see cref="Cables"/>), der Akku
/// speichert zwischen. Wer wie viel bekommt, rechnet <see cref="PowerGrid"/>.
///
/// <para><b>Richtung:</b> wie bei den Maschinen zeigt sie vom Spieler weg, also zur Rückseite; dort sitzt bei Dynamo, Dampfgenerator und
/// Motor die Welle. Schalter und Türantrieb hängen an der Wand, zu der ihre Richtung zeigt. Zustand „an“ = Kennung + 4.</para>
///
/// <para>Alle Zahlen vorläufig (Entwurf von Claude).</para>
/// </summary>
public static class Electrics
{
    // ---------------- Erzeugen ----------------

    /// <summary>Dynamo: Watt je Kraft und so viel Kraft nimmt er höchstens (ein großes Wasserrad). Er nimmt nur, was Maschinen übrig lassen.</summary>
    public const double DynamoWattsPerForce = 10;
    public const int DynamoMaxForce = 14;

    /// <summary>Dampfgenerator: doppelt so viel Watt je Kraft, dafür nur direkt an einer brennenden Dampfmaschine.</summary>
    public const double SteamWattsPerForce = 20;

    /// <summary>
    /// Elektromotor: Watt je Kraft, höchste Kraft und Leerlauf. Er braucht doppelt so viel, wie ein Dynamo aus derselben Kraft macht;
    /// Motor und Dynamo im Kreis geben also nie etwas dazu.
    /// </summary>
    public const double MotorWattsPerForce = 20, MotorIdleWatts = 4;
    public const int MotorMaxForce = 8;

    // ---------------- Speichern ----------------

    /// <summary>Akku: fasst so viele Wattsekunden (zwölf Glühlampen zwanzig Minuten lang), nimmt und gibt höchstens so viele Watt.</summary>
    public const double BatteryCapacity = 72_000, BatteryChargeWatts = 120, BatteryGiveWatts = 240;

    /// <summary>Ganz leer gibt der Akku erst ab diesem Anteil wieder etwas ab, sonst flackerten die Lampen im Takt des Netzes.</summary>
    public const double BatteryWakeShare = 0.03;

    /// <summary>Ladestufe im Bild (0 leer … 4 voll) zu einer Ladung in Wattsekunden.</summary>
    public static int BatteryLevel(double charge) => charge <= 0 ? 0 : System.Math.Clamp((int)System.Math.Ceiling(charge / BatteryCapacity * 4 - 1e-9), 1, 4);

    // ---------------- Verbrauchen ----------------

    public const double DoorDriveWatts = 2, FurnaceWatts = 120, FridgeWatts = 15, ChargerWatts = 60, RadioWatts = 20, StoveWattsPerPot = 60;

    /// <summary>Türantrieb: So nah (Blöcke, waagerecht von der Mitte der Tür) muss ein Spieler sein, damit sie aufgeht.</summary>
    public const double DoorDriveRange = 3;

    /// <summary>Funkbrett: So weit (Blöcke, als Kugel um das Brett) findet es Lagerbehälter ohne Leitung.</summary>
    public const int RadioRange = 16;

    /// <summary>Ab diesem Anteil seines Bedarfs gilt ein Gerät, das nur „an“ oder „aus“ kennt, als versorgt.</summary>
    public const double EnoughShare = 0.9;

    // ---------------- Kennungen ----------------

    public static bool Is(ushort id) => id >= BlockIds.ElectricFrom && id < BlockIds.ElectricEnd || Overheads.Is(id) || Constructs.IsInWall(id)
        || Modern.PartOf(id) != ElectricPart.None || Content.Explore.ExploreIds.IsPowered(id)
        || Content.HouseIds.IsPowered(id) || Content.PantryIds.IsBrewer(id) || ElectricLamps.IsSwitchedOff(id) || Content.EpochIds.IsStove(id) || Content.SteelIds.IsCable(id) || Content.KilnIds.IsPowered(id) || Content.PipeIds.IsPowered(id) || Content.MusicIds.IsPowered(id) || Content.GameIds.IsPowered(id);

    /// <summary>
    /// Was das Stromnetz an dieser Stelle sieht: den Block, oder das Kabel im Konstruktionsblock, der dort offen oder verkleidet steht
    /// (<see cref="Constructs.InWall"/>).
    /// </summary>
    public static ushort At(IBlockAccess world, BlockPos p)
    {
        ushort id = world.GetBlock(p.X, p.Y, p.Z);
        return id != BlockIds.Air && !Is(id) && Constructs.CableAt(world, p) is { } cable ? Constructs.InWall(cable, Constructs.SwitchedOff(world, p)) : id;
    }

    /// <summary>Endet der Strom hier, obwohl der Teil zum Netz gehört (offener Schalter, vom Schalter getrenntes Kabel in der Wand)?</summary>
    public static bool IsOpen(ushort id) => PartOf(id) is ElectricPart.Switch or ElectricPart.Relay && !IsOn(id) || Constructs.IsCut(id);

    public static ElectricPart PartOf(ushort id) => id switch
    {
        _ when Constructs.IsInWall(id) => ElectricPart.Duct,
        _ when Content.Explore.ExploreIds.IsPowered(id) => ElectricPart.Device, // der reparierte Versetzer (Content/Explore)
        _ when Content.HouseIds.IsPowered(id) => ElectricPart.Device, // Geräte und Lampen des Pakets House
        _ when Content.KilnIds.IsPowered(id) => ElectricPart.Device, // Töpferscheibe mit Motor (Content/Kiln)
        _ when Content.MusicIds.IsPowered(id) => ElectricPart.Device, // elektrischer Plattenspieler (Content/Music)
        _ when Content.GameIds.IsPowered(id) => ElectricPart.Device, // Kegelaufsteller mit Motor (Content/Games)
        _ when Content.PantryIds.IsBrewer(id) => ElectricPart.Device, // Kaffeemaschine (Content/Pantry)
        _ when Content.PipeIds.IsPowered(id) => ElectricPart.Device, // Gebläse der Rohrpost (Content/Pipeline)
        _ when ElectricLamps.IsSwitchedOff(id) => ElectricPart.Lamp,
        _ when Content.EpochIds.IsStove(id) => ElectricPart.Stove, // Induktionsherd (Content/Epochs)
        _ when Content.SteelIds.IsCable(id) => ElectricPart.Cable, // Supraleiterkabel (Content/Steel)
        >= BlockIds.ModernFrom => Modern.PartOf(id),
        >= BlockIds.PowerPole and < BlockIds.Insulator => ElectricPart.Pole,
        >= BlockIds.Insulator and < BlockIds.OverheadEnd => ElectricPart.Insulator,
        < BlockIds.ElectricFrom or >= BlockIds.ElectricEnd => ElectricPart.None,
        < BlockIds.CableDuct => ElectricPart.Cable,
        BlockIds.CableDuct => ElectricPart.Duct,
        < BlockIds.Dynamo => ElectricPart.Switch,
        < BlockIds.SteamGenerator => ElectricPart.Dynamo,
        < BlockIds.Battery => ElectricPart.SteamGenerator,
        < BlockIds.ElectricMotor => ElectricPart.Battery,
        < BlockIds.DoorDrive => ElectricPart.Motor,
        < BlockIds.ElectricFurnace => ElectricPart.DoorDrive,
        < BlockIds.Fridge => ElectricPart.Furnace,
        < BlockIds.Charger => ElectricPart.Fridge,
        < BlockIds.RadioBoard => ElectricPart.Charger,
        < BlockIds.ElectricStove => ElectricPart.RadioBoard,
        < BlockIds.ElectricLampFrom => ElectricPart.Stove,
        _ => ElectricPart.Lamp,
    };

    /// <summary>Hat der Teil vier Richtungen? (Kabel, Akku, Durchführung und Lampen nicht.)</summary>
    public static bool IsFaced(ushort id) => Modern.KindAt(id) is { } m ? m.Faced : PartOf(id) is ElectricPart.Switch or ElectricPart.Dynamo or ElectricPart.SteamGenerator or ElectricPart.Motor
        or ElectricPart.DoorDrive or ElectricPart.Furnace or ElectricPart.Fridge or ElectricPart.Charger or ElectricPart.RadioBoard or ElectricPart.Stove;

    /// <summary>Hat der Teil hinter seinen vier Richtungen vier weitere für „an“?</summary>
    public static bool HasOnState(ushort id) => Modern.KindAt(id) is { } m ? m.HasOn : IsFaced(id) && PartOf(id) is not (ElectricPart.Dynamo or ElectricPart.SteamGenerator);

    /// <summary>Der Gegenstand zum Block: erste Kennung (aus, nach Norden; Kabel am Boden, Akku leer, Lampe stehend und aus).</summary>
    public static ushort ItemOf(ushort id) => PartOf(id) switch
    {
        _ when Modern.Is(id) => Modern.ItemOf(id), // auch ohne Strom: Was an der Wand hängt, fällt über CheckElectricHold herunter
        _ when Content.Explore.ExploreIds.IsVersetzer(id) => id, // unzerstörbar, fällt nie herunter (Content/Explore)
        _ when Content.HouseIds.Is(id) => Content.HouseIds.ItemOf(id),
        _ when Content.KilnIds.Is(id) => Content.KilnIds.ItemOf(id),
        _ when Content.MusicIds.Is(id) => Content.MusicIds.ItemOf(id),
        _ when Content.GameIds.Is(id) => Content.GameIds.ItemOf(id),
        _ when Content.PantryIds.Is(id) => Content.PantryIds.ItemOf(id),
        _ when Content.PipeIds.Is(id) => Content.PipeIds.ItemOf(id),
        ElectricPart.None => id,
        ElectricPart.Cable => Cables.ItemOf(id),
        ElectricPart.Duct => BlockIds.CableDuct,
        ElectricPart.Switch => BlockIds.PowerSwitch,
        ElectricPart.Dynamo => BlockIds.Dynamo,
        ElectricPart.SteamGenerator => BlockIds.SteamGenerator,
        ElectricPart.Battery => BlockIds.Battery,
        ElectricPart.Motor => BlockIds.ElectricMotor,
        ElectricPart.DoorDrive => BlockIds.DoorDrive,
        ElectricPart.Furnace => BlockIds.ElectricFurnace,
        ElectricPart.Fridge => BlockIds.Fridge,
        ElectricPart.Charger => BlockIds.Charger,
        ElectricPart.RadioBoard => BlockIds.RadioBoard,
        ElectricPart.Stove => Content.EpochIds.IsStove(id) ? Content.EpochIds.Induction : BlockIds.ElectricStove,
        ElectricPart.Pole => BlockIds.PowerPole,
        ElectricPart.Insulator => BlockIds.Insulator,
        _ => ElectricLamps.Of(id)!.First,
    };

    /// <summary>Erste Kennung der Vierergruppe (für <see cref="Facings.Base"/>): „aus“ und „an“ haben je ihre eigene.</summary>
    public static ushort FacingBase(ushort id) => Modern.Is(id) ? Modern.FacingBase(id) : IsFaced(id) ? (ushort)(ItemOf(id) + (id - ItemOf(id)) / 4 * 4) : id;

    /// <summary>Ist der Teil gerade an (Schalter geschlossen, Motor läuft, Lampe leuchtet, Akku nicht leer)?</summary>
    public static bool IsOn(ushort id) => PartOf(id) switch
    {
        _ when Modern.Is(id) => Modern.IsOn(id),
        ElectricPart.Lamp => ElectricLamps.IsOn(id),
        ElectricPart.Battery => id > BlockIds.Battery,
        _ => HasOnState(id) && id - ItemOf(id) >= 4,
    };

    /// <summary>Derselbe Teil in derselben Richtung, an oder aus.</summary>
    public static ushort With(ushort id, bool on)
    {
        if (Modern.Is(id)) return Modern.With(id, on);
        if (PartOf(id) == ElectricPart.Lamp) return ElectricLamps.With(id, on);
        if (!HasOnState(id) || IsOn(id) == on) return id;
        return (ushort)(id + (on ? 4 : -4));
    }

    // ---------------- Rollen im Netz ----------------

    /// <summary>Leitet der Block Strom weiter? Kabel (auch in der Wand), Durchführung und der geschlossene Schalter. Mast und Isolator auch. Geräte sind Enden, keine Leitung.</summary>
    public static bool Conducts(ushort id) => PartOf(id) switch
    {
        ElectricPart.Cable or ElectricPart.Duct => !Constructs.IsCut(id),
        ElectricPart.Switch or ElectricPart.Relay => IsOn(id),
        ElectricPart.Pole or ElectricPart.Insulator or ElectricPart.Transformer or ElectricPart.Rail => true,
        ElectricPart.Solar => true, // eine Reihe Platten braucht nur ein Kabel
        ElectricPart.Device => Content.HouseIds.Conducts(id), // Leuchtröhren und Lichterketten geben ihn weiter
        _ => false,
    };

    /// <summary>Gibt es Strom ins Netz (Dynamo, Dampfgenerator)? Der Akku zählt nicht dazu.</summary>
    public static bool IsGenerator(ushort id) => PartOf(id) is ElectricPart.Dynamo or ElectricPart.SteamGenerator or ElectricPart.Solar;

    /// <summary>Erzeuger, Akkus und Verbraucher: Diese Blöcke lässt der Server von sich aus laufen.</summary>
    public static bool IsDevice(ushort id) => PartOf(id) is not (ElectricPart.None or ElectricPart.Cable or ElectricPart.Duct or ElectricPart.Switch or ElectricPart.Pole or ElectricPart.Insulator
        or ElectricPart.Transformer or ElectricPart.Relay or ElectricPart.Rail);

    /// <summary>Hängt der Teil auch an der Welle (Dynamo, Dampfgenerator, Motor)? Der Anschluss ist seine Rückseite.</summary>
    public static bool HasShaft(ushort id) => PartOf(id) is ElectricPart.Dynamo or ElectricPart.SteamGenerator or ElectricPart.Motor;

    /// <summary>
    /// Lässt sich an dieser Seite (<see cref="PowerNet.Dirs"/>) ein Kabel oder Gerät anschließen? Überall, nur nicht an der Welle; ein
    /// Schalter nicht durch die Wand, an der er hängt (ein Kabel darin schaltet er, <see cref="Constructs.SwitchedOff"/>).
    /// </summary>
    public static bool HasSocket(ushort id, int dir)
    {
        if (!Is(id)) return false;
        if (PartOf(id) == ElectricPart.Lamp && ElectricLamps.Placement(id).Top) return false; // der Strom kommt am Fuß an
        if (PartOf(id) == ElectricPart.Pole) // unten kommen die Kabel an, darüber geht es nur im Mast weiter
            return Overheads.PolePart(id) switch { 0 => true, 1 => PowerNet.AxisOf(dir) == 1, _ => dir == 3 };
        if (HasShaft(id)) return dir != PowerNet.FacingDir(Facings.Of(id));
        if (PartOf(id) == ElectricPart.Switch) return dir != PowerNet.FacingDir(Facings.Of(id));
        if (Modern.Hangs(id)) return dir != PowerNet.FacingDir(Modern.FacingOf(id));
        return true;
    }

    /// <summary>
    /// An welcher Seite der Block befestigt ist (<see cref="PowerNet.Dirs"/>): Kabel, Schalter, Türantrieb und Lampen; −1 bei allem, was
    /// steht oder den Block füllt. Daran richtet sich im Bild aus, wo die Kabel laufen.
    /// </summary>
    public static int MountDir(ushort id) => PartOf(id) switch
    {
        _ when Modern.Is(id) => Modern.Hangs(id) ? PowerNet.FacingDir(Modern.FacingOf(id)) : -1,
        _ when Content.HouseIds.Is(id) => Content.HouseIds.MountDir(id),
        _ when Content.PantryIds.Is(id) => -1,
        ElectricPart.Cable => Cables.MountDir(id),
        ElectricPart.Insulator => Overheads.InsulatorMount(id),
        ElectricPart.Switch or ElectricPart.DoorDrive => PowerNet.FacingDir(Facings.Of(id)),
        ElectricPart.Lamp => ElectricLamps.Placement(id) switch
        {
            (_, _, true) => -1, // der Kopf der Hoflampe
            (Mount.Ceiling, _, _) => 2,
            (Mount.Wall, var facing, _) => PowerNet.FacingDir(facing),
            _ => 3,
        },
        _ => -1,
    };

    /// <summary>Hängt der Teil an einer Fläche und fällt ohne sie herunter (Kabel, Schalter, Türantrieb, Lampen, Isolator, Fuß des Masts)?</summary>
    public static bool NeedsHold(ushort id) => PartOf(id) is ElectricPart.Cable or ElectricPart.Switch or ElectricPart.DoorDrive or ElectricPart.Lamp or ElectricPart.Insulator
        || Overheads.IsPole(id) && Overheads.PolePart(id) == 0 || Modern.Hangs(id);

    /// <summary>Hat der Teil an dieser Stelle noch Halt?</summary>
    public static bool Holds(IBlockAccess world, BlockPos pos, ushort id) => PartOf(id) switch
    {
        _ when Modern.Is(id) => Modern.Holds(world, pos, id),
        ElectricPart.Cable => Cables.Holds(world, pos, id),
        ElectricPart.Lamp => ElectricLamps.Holds(world, pos, id),
        ElectricPart.Switch or ElectricPart.DoorDrive => Cables.Carries(world, PowerNet.Step(pos, MountDir(id)), side: true, MountDir(id)),
        ElectricPart.Insulator => Cables.Carries(world, PowerNet.Step(pos, MountDir(id)), PowerNet.AxisOf(MountDir(id)) != 1, MountDir(id)),
        ElectricPart.Pole => Overheads.PolePart(id) != 0 || Cables.Carries(world, PowerNet.Step(pos, 3), side: false),
        _ => true,
    };

    /// <summary>
    /// Richtung von Dynamo, Dampfgenerator und Motor beim Setzen: die Rückseite zum ersten Nachbarn mit passendem Wellenanschluss (zuerst
    /// in Blickrichtung), beim Dampfgenerator nur zu einer Dampfmaschine; ohne solchen vom Spieler weg.
    /// </summary>
    public static ushort PlaceShaft(IBlockAccess w, BlockPos pos, ushort item, int look)
    {
        bool steam = PartOf(item) == ElectricPart.SteamGenerator;
        for (int i = 0; i < 4; i++)
        {
            int f = (look + i) & 3, d = PowerNet.FacingDir(f);
            var n = PowerNet.Step(pos, d);
            ushort nb = w.GetBlock(n.X, n.Y, n.Z);
            if (!PowerNet.HasPort(nb, PowerNet.Opposite(d))) continue;
            if (steam && Facings.Base(nb) is not (BlockIds.SteamEngine or BlockIds.SteamEngineLit)) continue;
            return Facings.Make(ItemOf(item), f);
        }
        return Facings.Make(ItemOf(item), look);
    }

    /// <summary>Fenster des Blocks.</summary>
    public static ContainerKind KindOf(ushort id) => PartOf(id) switch
    {
        _ when Modern.KindAt(id) is { } m => m.Container,
        ElectricPart.Dynamo or ElectricPart.SteamGenerator => ContainerKind.Generator,
        ElectricPart.Battery => ContainerKind.Battery,
        ElectricPart.Motor => ContainerKind.Motor,
        ElectricPart.Furnace => ContainerKind.ElectricFurnace,
        ElectricPart.Fridge => ContainerKind.Fridge,
        ElectricPart.Charger => ContainerKind.Charger,
        ElectricPart.Stove => ContainerKind.Stove,
        _ => ContainerKind.None,
    };

    // ---------------- Kacheln (TextureAtlas.Electric.cs) ----------------

    /// <summary>Werkstoffe der Strom-Teile, danach (ab <see cref="TileIcon0"/>) je Gegenstand ein Symbol.</summary>
    // Eigenschaften statt Felder: BlockRegistry und Electrics brauchen einander beim Start
    /// <summary>blanker Kupferdraht</summary>
    public static int TileCopperWire => BlockRegistry.TileElectric0 + 0;
    /// <summary>gewachstes Leinen um den Draht</summary>
    public static int TileCloth => BlockRegistry.TileElectric0 + 1;
    /// <summary>dicker Mantel des Starkstromkabels</summary>
    public static int TileSheath => BlockRegistry.TileElectric0 + 2;
    /// <summary>Kupferwicklung</summary>
    public static int TileCoil => BlockRegistry.TileElectric0 + 3;
    /// <summary>Gehäuse aus dunklem Eisen</summary>
    public static int TileHousing => BlockRegistry.TileElectric0 + 4;
    /// <summary>Messingbeschlag</summary>
    public static int TileBrass => BlockRegistry.TileElectric0 + 5;
    /// <summary>weiße Keramik der Isolatoren</summary>
    public static int TileCeramic => BlockRegistry.TileElectric0 + 6;
    /// <summary>Glaskolben, aus</summary>
    public static int TileGlassOff => BlockRegistry.TileElectric0 + 7;
    /// <summary>Glaskolben, leuchtend</summary>
    public static int TileGlassOn => BlockRegistry.TileElectric0 + 8;
    /// <summary>Kasten des Akkus</summary>
    public static int TileBatteryCase => BlockRegistry.TileElectric0 + 9;
    /// <summary>Ladelampe aus</summary>
    public static int TileCellOff => BlockRegistry.TileElectric0 + 10;
    /// <summary>Ladelampe an</summary>
    public static int TileCellOn => BlockRegistry.TileElectric0 + 11;
    /// <summary>weißes Email (Kühlschrank, Herd)</summary>
    public static int TileEnamel => BlockRegistry.TileElectric0 + 12;
    /// <summary>Heizdraht kalt</summary>
    public static int TileHeaterOff => BlockRegistry.TileElectric0 + 13;
    /// <summary>Heizdraht glühend</summary>
    public static int TileHeaterOn => BlockRegistry.TileElectric0 + 14;
    /// <summary>bereifte Innenwand</summary>
    public static int TileFrost => BlockRegistry.TileElectric0 + 15;
    /// <summary>Zifferblatt</summary>
    public static int TileDial => BlockRegistry.TileElectric0 + 16;
    /// <summary>blanker dunkler Stahl</summary>
    public static int TileSteelDark => BlockRegistry.TileElectric0 + 17;
    /// <summary>Mauerwerk der Durchführung</summary>
    public static int TileDuctBrick => BlockRegistry.TileElectric0 + 18;
    /// <summary>Lampenschirm aus</summary>
    public static int TileShade => BlockRegistry.TileElectric0 + 19;
    /// <summary>Lampenschirm von innen beleuchtet</summary>
    public static int TileShadeOn => BlockRegistry.TileElectric0 + 20;
    /// <summary>Anzeige des Funkbretts dunkel</summary>
    public static int TileScreenOff => BlockRegistry.TileElectric0 + 21;
    /// <summary>Anzeige des Funkbretts hell</summary>
    public static int TileScreenOn => BlockRegistry.TileElectric0 + 22;
    /// <summary>Gummi und schwarzes Leder</summary>
    public static int TileRubber => BlockRegistry.TileElectric0 + 23;

    public static int TileIcon0 => BlockRegistry.TileElectric0 + BlockRegistry.ElectricSurfaceTiles;

    /// <summary>Alle Gegenstände der Epoche mit eigenem Symbol, in der Reihenfolge ihrer Kacheln ab <see cref="TileIcon0"/>.</summary>
    public static readonly ushort[] IconItems =
    [
        Cables.Kinds[0].First, Cables.Kinds[1].First, Cables.Kinds[2].First, BlockIds.CableDuct, BlockIds.PowerSwitch, BlockIds.Dynamo,
        BlockIds.SteamGenerator, BlockIds.Battery, BlockIds.ElectricMotor, BlockIds.DoorDrive, BlockIds.ElectricFurnace, BlockIds.Fridge,
        BlockIds.Charger, BlockIds.RadioBoard, BlockIds.ElectricStove, ElectricLamps.Kinds[0].First, ElectricLamps.Kinds[1].First,
        ElectricLamps.Kinds[2].First, ElectricLamps.Kinds[3].First, ItemIds.Coil, ItemIds.PowerDrill, ItemIds.Chainsaw, BlockIds.Construct,
        BlockIds.PowerPole, BlockIds.Insulator, ItemIds.OverheadWire,
    ];

    /// <summary>Kachel des Symbols eines Gegenstands (auch für jede andere Kennung desselben Blocks).</summary>
    public static int IconTile(ushort id) => TileIcon0 + System.Array.IndexOf(IconItems, ItemOf(id));
}
