using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Was am Schleppnetz eines Boots gerade läuft (<see cref="BoatRide.Net"/>). Der Fang selbst steht in <see cref="BoatRide.Catch"/>.</summary>
internal sealed class NetState
{
    /// <summary>So viele Takte dreht die Winde noch; 0: Sie steht.</summary>
    public int Winch { get; set; }

    /// <summary>Wo das Boot im letzten Takt war; null, solange das Netz nicht fischt.</summary>
    public Vec3d? Last { get; set; }

    /// <summary>Durchs Wasser gezogene Strecke seit dem letzten Schwarm, nach dem Bestand gerechnet, und wie weit es bis zum nächsten ist.</summary>
    public double Drawn { get; set; }
    public double Next { get; set; }

    /// <summary>So viele Fische aus der Öffnung sind schon im Netz, seit es zuletzt durch einen Schwarm zog: Sie gehören zum nächsten.</summary>
    public int Seen { get; set; }

    /// <summary>In so vielen Takten sieht der Server wieder nach, wie tief das Wasser ist.</summary>
    public int Look { get; set; }
}

/// <summary>
/// Schleppnetz des Fischkutters (<see cref="BoatNet"/>): auslegen, fangen, einholen, und der Fischbestand (<see cref="FishStock"/>), den jeder Fang
/// kleiner macht. Gefangen wird nach der Strecke: Alle paar Blöcke zieht das Netz durch einen Schwarm der Arten, die dort leben. Fische, die man
/// schwimmen sieht, geraten ebenfalls hinein.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So oft sieht der Server nach, wie tief das Wasser unter dem Netz ist, und so oft ist die laufende Winde zu hören (Takte).</summary>
    private const int NetLookTicks = 5, WinchBeat = TicksPerSecond;

    /// <summary>Beim Auslegen taucht das Netz nach diesem Teil der Zeit ein.</summary>
    private const double NetDips = 0.45;

    /// <summary>Weiter fährt kein Boot in einem Takt (Blöcke): Es wurde versetzt.</summary>
    private const double NetLeap = 2;

    /// <summary>In jedem Takt je fertigem Boot.</summary>
    private void TickNet(ServerEntity e, BoatRide ride)
    {
        if (!ride.Def.Trawls) return;
        var net = ride.Net;
        if (net.Winch > 0) TurnWinch(e, ride);
        if (net.Winch > 0 || (ride.Flags & BoatFlags.Net) == 0) { net.Last = null; return; }

        var hull = ride.Hull;
        var way = hull.Position - (net.Last ?? hull.Position);
        if (net.Last is null || way.Length > 0 && --net.Look <= 0) FeelGround(e, ride);
        net.Last = hull.Position;
        double drawn = way.X * hull.Forward.X + way.Z * hull.Forward.Z; // rückwärts fällt das Netz zusammen
        if (drawn <= 0 || drawn > NetLeap || (ride.Flags & BoatFlags.NetGround) != 0 || ride.Load >= 1) return;

        double before = ride.Load;
        NetFishes(ride);
        var mouth = Boats.ToWorld(hull.Position, hull.Yaw, new Vec3d(0, ride.Def.Draft, BoatNet.Mouth));
        net.Drawn += drawn * _fishStock.At(mouth.X, mouth.Z, _calendar.TotalDays);
        if (net.Drawn >= net.Next)
        {
            (net.Drawn, net.Next) = (0, BoatNet.NextShoal(_rng.NextDouble()));
            NetShoal(ride, mouth);
        }
        if (ride.Load != before) SendToKnowing(e.Id, BoatStateOf(e));
    }

    /// <summary>Taste F an Bord: Netz auslegen oder einholen. Hängt noch Fang am Galgen, kommt erst der in den Laderaum.</summary>
    private void SwitchNet(PlayerSession s, ServerEntity e, BoatRide ride)
    {
        var net = ride.Net;
        if (net.Winch > 0) return;
        bool setting = (ride.Flags & BoatFlags.Net) == 0;
        if (setting && ride.Catch.Count > 0)
        {
            Stow(e, ride);
            return;
        }
        ride.Flags = setting ? ride.Flags | BoatFlags.Net : ride.Flags & ~(BoatFlags.Net | BoatFlags.NetGround);
        ride.Still = 0;
        net.Winch = (int)System.Math.Round(BoatNet.WinchSeconds(setting, ride.Load) * TicksPerSecond);
        if (setting) (net.Drawn, net.Next, net.Seen) = (0, BoatNet.NextShoal(_rng.NextDouble()), 0);
        EmitSound(Sound.NetWinch, AtStern(ride), 1, setting ? 1.15f : 1);
        SendToKnowing(e.Id, BoatStateOf(e));
    }

    /// <summary>Das Boot wird zerlegt: Was noch im Netz ist, bekommt der Spieler mit den Teilen.</summary>
    private void HaulForGood(ServerEntity e, BoatRide ride)
    {
        ride.Parts.AddRange(ride.Catch);
        ride.Catch.Clear();
        ride.Load = 0;
    }

    private static Vec3d AtStern(BoatRide ride) => Boats.ToWorld(ride.Hull.Position, ride.Hull.Yaw, new Vec3d(0, ride.Def.Height, ride.Def.HalfLength));

    private void TurnWinch(ServerEntity e, BoatRide ride)
    {
        int left = --ride.Net.Winch;
        bool setting = (ride.Flags & BoatFlags.Net) != 0;
        if (setting && left == (int)((1 - NetDips) * BoatNet.SetSeconds * TicksPerSecond))
            EmitSound(Sound.NetSplash, Boats.ToWorld(ride.Hull.Position, ride.Hull.Yaw, new Vec3d(0, ride.Def.Draft, ride.Def.HalfLength + 1)));
        if (left == 0 && !setting) Stow(e, ride);
        else if (left > WinchBeat / 2 && left % WinchBeat == 0) EmitSound(Sound.NetWinch, AtStern(ride), 1, setting ? 1.15f : 1);
    }

    /// <summary>Den Fang in den Laderaum schütten. Was nicht hineinpasst, bleibt im Netz am Galgen.</summary>
    private void Stow(ServerEntity e, BoatRide ride)
    {
        if (ride.Catch.Count == 0) return;
        var hold = e.Loot ??= new BlockContainer(ride.Def);
        int before = ride.Catch.Sum(c => c.Count);
        ItemStack[] rest = [.. ride.Catch.Select(hold.Insert).Where(c => !c.IsEmpty)];
        if (rest.Sum(c => c.Count) == before) return;
        ride.Catch.Clear();
        ride.Catch.AddRange(rest);
        ride.Load = BoatNet.Load(ride.Catch);
        EmitSound(Sound.NetCatch, AtStern(ride));
        LootChanged(e);
        SendToKnowing(e.Id, BoatStateOf(e));
    }

    // ---------------- Fangen ----------------

    /// <summary>Schleift das Netz über den Grund?</summary>
    private void FeelGround(ServerEntity e, BoatRide ride)
    {
        ride.Net.Look = NetLookTicks;
        bool grounded = NetDepth(ride, BoatNet.Mouth) < BoatNet.LeastDepth || NetDepth(ride, BoatNet.End) < BoatNet.LeastDepth;
        if (grounded == ((ride.Flags & BoatFlags.NetGround) != 0)) return;
        ride.Flags ^= BoatFlags.NetGround;
        SendToKnowing(e.Id, BoatStateOf(e));
    }

    /// <summary>Wasserblöcke so weit hinter der Mitte des Boots (höchstens <see cref="BoatNet.LeastDepth"/> gezählt).</summary>
    private int NetDepth(BoatRide ride, double behind)
    {
        var (x, y, z) = Boats.ToWorld(ride.Hull.Position, ride.Hull.Yaw, new Vec3d(0, ride.Def.Draft, behind)).ToBlockPos();
        return FishHabitat.SurfaceBlock(_world, x, y, z, 1, 1) is { } top ? FishHabitat.DepthBelow(_world, x, top, z, BoatNet.LeastDepth) : 0;
    }

    /// <summary>Fische, die gerade in der Öffnung sind, verschwinden aus dem Wasser. Wer an einer Schnur hängt, gehört dem Angler.</summary>
    private void NetFishes(BoatRide ride)
    {
        foreach (var fish in _fishes)
        {
            if (fish.Removed || fish.Fish is not { LuredBy: null }) continue;
            if (!BoatNet.InMouth(Boats.ToBoat(ride.Hull.Position, ride.Hull.Yaw, fish.Body.Position), ride.Def.Draft)) continue;
            IntoNet(ride, CatchFish(fish));
            ride.Net.Seen++;
            if (ride.Load >= 1) return;
        }
    }

    /// <summary>Das Netz zieht durch einen Schwarm: eine Art, die hier lebt, so viele, wie davon hängen bleiben und noch hineingehen.</summary>
    private void NetShoal(BoatRide ride, Vec3d mouth)
    {
        var (x, near, z) = mouth.ToBlockPos();
        if (FishHabitat.SurfaceBlock(_world, x, near, z, 1, 1) is not { } y) return;
        int area = FishHabitat.Area(_world, x, y, z), depth = FishHabitat.DepthBelow(_world, x, y, z);
        var water = FishHabitat.WaterAt(_world.Generator, _world, x, y, z);
        if (FishHabitat.Pick(water, _climate.MeanTemperature(x, z), depth, area, _rng.NextDouble()) is not { } def) return;
        double shoal = FishSize(), weight = 0;
        int left = BoatNet.Netted(def, _rng.NextDouble()), seen = System.Math.Min(left, ride.Net.Seen); // die man hineinschwimmen sah, zählen mit: Mehr Fische im Wasser machen kein volleres Netz
        ride.Net.Seen -= seen;
        for (left -= seen; left > 0 && ride.Load < 1; left--)
        {
            double size = System.Math.Clamp(shoal + (_rng.NextDouble() - 0.5) * 0.2, SmallestFish, BiggestFish);
            IntoNet(ride, FishItems.Caught(def, size));
            weight += BoatNet.Weight(def, size);
        }
        FishedOut(mouth, weight);
        // Es schleift über den Grund und nimmt mit, was dort läuft
        if (ride.Load < 1 && _rng.NextDouble() < BoatNet.CrabChance && CrabsAt(new BlockPos(x, y, z))) IntoNet(ride, new ItemStack(ItemIds.RawCrab, 1 + _rng.Next(2)));
    }

    private static void IntoNet(BoatRide ride, ItemStack fish)
    {
        if (fish.IsEmpty) return;
        int known = ride.Catch.FindIndex(c => c.SameKind(fish));
        if (known >= 0) ride.Catch[known] = ride.Catch[known] with { Count = ride.Catch[known].Count + fish.Count, Data = Farming.MergedData(ride.Catch[known], fish) };
        else ride.Catch.Add(fish);
        ride.Load = BoatNet.Load(ride.Catch);
    }

    // ---------------- Bestand ----------------

    private readonly FishStock _fishStock = new();

    /// <summary>Abstand der Säulen, an denen das Wasser einer Gegend gezählt wird, und so weit darf es über oder unter der Stelle liegen.</summary>
    private const int StockStep = 4, StockLevel = 2;

    /// <summary>Hier wurde so viel Fisch gefangen, gleich womit (<see cref="BoatNet.Weight"/>).</summary>
    private void FishedOut(Vec3d at, double weight) => _fishStock.Take(at.X, at.Z, weight, WaterAround(at), _calendar.TotalDays);

    /// <summary>Wassersäulen in der Gegend dieser Stelle, gezählt an jeder sechzehnten.</summary>
    private int WaterAround(Vec3d at)
    {
        var p = at.ToBlockPos();
        int y = p.Y;
        for (int i = 0; i < 24 && BlockRegistry.IsLiquid(_world.GetBlock(p.X, y + 1, p.Z)); i++) y++;
        int x0 = FishStock.CellOf(at.X) * FishStock.Size, z0 = FishStock.CellOf(at.Z) * FishStock.Size, found = 0;
        for (int x = x0 + StockStep / 2; x < x0 + FishStock.Size; x += StockStep)
        for (int z = z0 + StockStep / 2; z < z0 + FishStock.Size; z += StockStep)
            if (_world.IsLoaded(x, y, z)
                    ? FishHabitat.SurfaceBlock(_world, x, y, z, StockLevel, StockLevel) is not null
                    : _world.Generator.GroundAt(x, z) is { Flooded: true } ground && System.Math.Abs(ground.Water - y) <= StockLevel) found++;
        return found * StockStep * StockStep;
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Das Netz eines Boots, wie der Server es kennt.</summary>
    public NetInfo NetForTest(int id)
    {
        NetInfo? info = null;
        RunOnTick(() =>
        {
            var e = _entities.Get(id)!;
            info = new NetInfo(e.Boat!.Flags, e.Boat.Net.Winch, e.Boat.Load, [.. e.Boat.Catch], e.Loot is { } hold ? [.. hold.Slots] : []);
        });
        return info!;
    }

    /// <summary>Das Netz hat genau diesen Fang.</summary>
    public void FillNetForTest(int id, params ItemStack[] fish) => RunOnTick(() =>
    {
        var e = _entities.Get(id)!;
        e.Boat!.Catch.Clear();
        e.Boat.Load = 0;
        foreach (var f in fish) IntoNet(e.Boat!, f);
        SendToKnowing(id, BoatStateOf(e));
    });

    /// <summary>Den Laderaum eines Boots füllen; was fehlt, ist leer.</summary>
    public void SetHoldForTest(int id, params ItemStack[] slots) => RunOnTick(() =>
    {
        var e = _entities.Get(id)!;
        var hold = e.Loot ??= new BlockContainer(e.Boat!.Def);
        for (int i = 0; i < hold.Slots.Length; i++) hold.Slots[i] = i < slots.Length ? slots[i] : ItemStack.Empty;
        LootChanged(e);
    });

    /// <summary>
    /// Das Boot ohne Uhr über diese Stellen ziehen, je Takt eine; so lassen sich weite Fahrten rasch prüfen. Gibt zurück, wie viele Takte es waren, bis
    /// das Netz voll war (sonst alle), und wie lange ein Takt des Netzes im Mittel dauerte (Millisekunden).
    /// </summary>
    public (int Ticks, double Cost) TowForTest(int id, IEnumerable<(Vec3d At, double Yaw)> way, bool untilFull = false)
    {
        int ticks = 0;
        long time = 0;
        RunOnTick(() =>
        {
            var e = _entities.Get(id)!;
            CollectFishes();
            foreach (var (at, yaw) in way)
            {
                (e.Boat!.Hull.Position, e.Boat.Hull.Yaw) = (at, yaw);
                long from = System.Diagnostics.Stopwatch.GetTimestamp();
                TickNet(e, e.Boat);
                time += System.Diagnostics.Stopwatch.GetTimestamp() - from;
                ticks++;
                if (untilFull && e.Boat.Load >= 1) break;
            }
        });
        return (ticks, System.Diagnostics.Stopwatch.GetElapsedTime(0, time).TotalMilliseconds / System.Math.Max(1, ticks));
    }

    /// <summary>Mittlere Temperatur an dieser Stelle: Danach richtet sich, welche Fische hier leben.</summary>
    public double MeanTemperatureForTest(double x, double z) => _climate.MeanTemperature((int)System.Math.Floor(x), (int)System.Math.Floor(z));

    /// <summary>Fischbestand an dieser Stelle.</summary>
    public double FishStockForTest(double x, double z)
    {
        double level = 0;
        RunOnTick(() => level = _fishStock.At(x, z, _calendar.TotalDays));
        return level;
    }

    /// <summary>So viel Fisch an dieser Stelle fangen, ohne ihn zu behalten.</summary>
    public void FishOutForTest(Vec3d at, double weight) => RunOnTick(() => FishedOut(at, weight));
}

/// <summary>Das Schleppnetz eines Boots auf dem Server, für Tests und den Probelauf.</summary>
public sealed record NetInfo(BoatFlags Flags, int Winch, double Load, ItemStack[] Catch, ItemStack[] Hold);
