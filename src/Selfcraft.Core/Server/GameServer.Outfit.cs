using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Moderne, Gruppe „Ausrüstung“ (<see cref="Outfit"/>): Betten mit Strom, Erzscanner, Stirnlampe, Kühlkompresse und Sprühverband. Was
/// Harpune und Betäubungsgewehr mit den Tieren machen, steht in GameServer.Outfit.Hunt.cs. Aufgerufen wird alles aus GameServer.Modern.cs.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah. Hinlegen macht <see cref="UseBedroll"/> für alle Schlafplätze.</summary>
    private bool UseOutfit(PlayerSession s, BlockPos pos, ushort id, bool sneak) => false;

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceOutfit(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal) => false;

    /// <summary>Der Block steht; das Kopfteil setzt <see cref="PlaceBedHead"/>.</summary>
    private void OutfitPlaced(PlayerSession s, BlockPos pos, ushort id) { }

    /// <summary>Der Block ist weg; das andere Teil des Betts nimmt <see cref="BedRemoved"/> mit.</summary>
    private void OutfitRemoved(BlockPos pos, ushort removed)
    {
        _bedPlug.Remove(pos);
        _bedPowered.Remove(pos);
    }

    /// <summary>In jedem Takt.</summary>
    private void TickOutfit()
    {
        TickReels();
        if (_tickCount % TicksPerSecond == 0) DrainHeadlamps();
    }

    // ---------------- Betten ----------------

    // Gemerkt am Fußteil (mit dem Takt): Das Bett hatte genug Strom, und welches der beiden Teile ihn holt. Ebenso die Gefriertruhe an ihrer linken Hälfte
    private readonly Dictionary<BlockPos, long> _bedPowered = new();
    private readonly Dictionary<BlockPos, (BlockPos Part, long At)> _bedPlug = new();

    /// <summary>So lange gilt das Gemerkte (Takte): Das Netz rechnet zweimal je Sekunde, ein ausgelassener Takt schaltet nichts ab.</summary>
    private const int BedMemoryTicks = TicksPerSecond * 6 / 5;

    private bool Lately(long at) => _tickCount - at <= BedMemoryTicks;

    /// <summary>Holt gerade das andere Teil den Strom für dieses Bett?</summary>
    private bool OtherPartPlugged(BlockPos foot, BlockPos p) => _bedPlug.TryGetValue(foot, out var plug) && plug.Part != p && Lately(plug.At);

    private static BlockPos BedFoot(BlockPos p, ushort id)
    {
        if (!Outfit.IsBedHead(id)) return p;
        var (dx, dz) = Facings.Dir(Modern.FacingOf(id));
        return p.Offset(-dx, 0, -dz);
    }

    private bool BedNight => Sleeping.IsTimeToSleep(_calendar.Daylight);

    /// <summary>
    /// So viele Watt will das Bett. Ein Kabel an einem der beiden Teile genügt: Das Teil, bei dem zuerst Strom ankommt, holt ihn für beide,
    /// sonst zählte das Bett doppelt.
    /// </summary>
    private double OutfitWatts(BlockPos p, ushort id)
    {
        if (!Outfit.IsBed(id) || OtherPartPlugged(BedFoot(p, id), p)) return 0;
        return Outfit.IsHeatBed(id) ? BedNight ? Outfit.HeatBedWatts : 0 : BedNight ? Outfit.ComfortNightWatts : Outfit.ComfortDayWatts;
    }

    /// <summary>
    /// Das Gerät bekommt seinen Strom, zweimal je Sekunde. Heizdeckenbett: heizt, solange es dunkel genug zum Schlafen ist. Verstellbett:
    /// nachts flach mit Leselampe, am Tag mit aufgestellter Lehne; beim Hochfahren in der Dämmerung klingelt der Wecker.
    /// </summary>
    private void ServeOutfit(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (!Outfit.IsBed(id)) return;
        var foot = BedFoot(p, id);
        if (share.Got > 0 && !OtherPartPlugged(foot, p)) _bedPlug[foot] = (p, _tickCount);
        if (share.Enough) _bedPowered[foot] = _tickCount;
        bool power = _bedPowered.TryGetValue(foot, out long at) && Lately(at), night = BedNight;
        if (Outfit.IsHeatBed(id)) { SetBed(foot, power && night, false); return; }
        bool raise = power && _calendar.Daylight >= Outfit.AlarmDaylight;
        bool rises = raise && !Outfit.IsRaised(_world.GetBlock(foot));
        SetBed(foot, power && night, raise);
        if (rises) RingAlarm(foot);
    }

    /// <summary>Beide Teile des Betts in denselben Zustand bringen.</summary>
    private void SetBed(BlockPos foot, bool on, bool raised)
    {
        ushort id = _world.GetBlock(foot);
        if (!Outfit.IsBed(id) || Sleeping.Partner(foot, id) is not { } head) return;
        SetElectricBlock(foot, id, Outfit.BedState(id, on, raised));
        ushort there = _world.GetBlock(head.Pos);
        if (Outfit.IsBedHead(there)) SetElectricBlock(head.Pos, there, Outfit.BedState(there, on, raised));
    }

    /// <summary>Der Wecker: Wer in der Nähe schläft, steht ausgeschlafen auf. Schläft niemand, bleibt er still.</summary>
    private void RingAlarm(BlockPos bed)
    {
        var sleepers = _players.Values.Where(p => p.SleepPos is { } at && (at.Center - bed.Center).Length <= Outfit.AlarmRange).ToList();
        if (sleepers.Count == 0) return;
        EmitSound(Sound.AlarmBell, bed.Center);
        foreach (var p in sleepers) WakePlayer(p, null, rested: true);
    }

    /// <summary>Erste Zeile im Fenster; die Betten haben keines.</summary>
    private string? OutfitText(BlockPos p, ushort id, GridShare g) => null;

    // ---------------- Erzscanner ----------------

    private readonly Dictionary<int, long> _scanned = new();

    /// <summary>Ein Ping: Der Server sucht das Erz und schickt nur die groben Punkte, und nur dem, der ihn ausgelöst hat.</summary>
    private void HandleScan(PlayerSession s, float yaw, float pitch)
    {
        var held = s.Inventory.SelectedStack;
        if (s.Dead || s.SleepPos is not null || held.Id != ItemIds.OreScanner || ElectricItems.IsEmpty(held)) return;
        if (_scanned.TryGetValue(s.Id, out long at) && _tickCount - at < Outfit.ScanPause * TicksPerSecond - 2) return;
        _scanned[s.Id] = _tickCount;
        s.Inventory.Wear(s.Inventory.Selected);
        SendInventory(s);
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        double up = System.Math.Clamp(pitch, -System.Math.PI / 2, System.Math.PI / 2);
        s.Conn.Send(new OreScanMsg([.. OreScan.Scan(_world, eye, Hunting.Direction(yaw, up))]));
        EmitSound(Sound.ScanPing, eye - new Vec3d(0, 0.3, 0));
    }

    // ---------------- Stirnlampe ----------------

    private void ToggleHeadlamp(PlayerSession s)
    {
        if (s.Dead || s.Armor[Outfit.HeadlampSlot] is not { Id: ItemIds.Headlamp } lamp) return;
        s.Armor[Outfit.HeadlampSlot] = Outfit.SwitchLamp(lamp, !Outfit.LampOn(lamp));
        EmitSound(Sound.SwitchClick, s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0), 0.6f, 1.3f);
        SendInventory(s);
    }

    /// <summary>Jede Sekunde: Die leuchtenden Stirnlampen verbrauchen Ladung; ist sie leer, geht die Lampe aus.</summary>
    private void DrainHeadlamps()
    {
        foreach (var s in _players.Values)
        {
            if (s.Dead || !Outfit.LampOn(s.Armor[Outfit.HeadlampSlot])) continue;
            var lamp = s.Armor[Outfit.HeadlampSlot];
            lamp = lamp with { Data = System.Math.Min(ElectricItems.FullCharge(lamp.Id), lamp.Data + (int)Outfit.HeadlampDrain) };
            bool empty = ElectricItems.IsEmpty(lamp);
            s.Armor[Outfit.HeadlampSlot] = empty ? Outfit.SwitchLamp(lamp, false) : lamp;
            if (empty || _tickCount % (10 * TicksPerSecond) == 0) SendInventory(s); // die Anzeige braucht nicht jede Sekunde neu zu sein
        }
    }

    // ---------------- Heilmittel ----------------

    private double _coolCarry;

    /// <summary>
    /// Gelkompressen kühlen im laufenden Kühlschrank durch und sind dann Kühlkompressen; ohne Strom wartet es. In der kalten Gefriertruhe geht es
    /// schneller (<see cref="Stainless.GelSpeed"/>).
    /// </summary>
    private void CoolGelPads(double elapsed)
    {
        _coolCarry += elapsed;
        int minutes = (int)_coolCarry;
        if (minutes <= 0) return;
        _coolCarry -= minutes;
        foreach (var c in _containers.Values)
        {
            int speed = c.Kind == ContainerKind.Freezer ? Stainless.GelSpeed(c.Temperature) : c is { Kind: ContainerKind.Fridge, Lit: true } ? 1 : 0;
            if (speed == 0 || !c.Slots.Any(x => x.Id == ItemIds.GelPad)) continue;
            for (int i = 0; i < c.Slots.Length; i++)
            {
                var s = c.Slots[i];
                if (s.IsEmpty || s.Id != ItemIds.GelPad) continue;
                int cool = s.Data + minutes * speed;
                c.Slots[i] = cool >= Outfit.GelHours * 60 ? new ItemStack(ItemIds.CoolPad, s.Count) : s with { Data = cool };
            }
            UpdateViewers(c);
        }
    }

    /// <summary>Der Nebel des Sprühverbands hilft auch allen Verletzten, die nahe bei <paramref name="center"/> stehen und nicht hinter einer Wand.</summary>
    private void SprayAround(PlayerSession center, HealInfo heal)
    {
        foreach (var p in _players.Values)
        {
            if (p.Id == center.Id || p.Dead || !p.Vitals.CanHeal || (p.Position - center.Position).Length > Outfit.SprayRange || !SightClear(center, p)) continue;
            p.Vitals.ApplyHeal(heal);
            SendStats(p);
        }
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Die Stirnlampe eines Spielers, so wie sie auf dem Server im Feld liegt.</summary>
    public ItemStack HeadlampForTest(string name)
    {
        var lamp = ItemStack.Empty;
        RunOnTick(() => lamp = _players.Values.FirstOrDefault(p => p.Name == name)?.Armor[Outfit.HeadlampSlot] ?? ItemStack.Empty);
        return lamp;
    }

    public void SetHeadlampForTest(string name, ItemStack lamp) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is not { } s) return;
        s.Armor[Outfit.HeadlampSlot] = lamp;
        SendInventory(s);
    });
}
