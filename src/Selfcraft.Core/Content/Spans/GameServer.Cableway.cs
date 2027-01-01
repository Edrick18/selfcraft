using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Seilbahnen: Tragseile, Gondeln und Lastkörbe. Ein Fahrzeug gehört zu seiner Strecke, nicht zu einem Chunk: Es fährt weiter, wo nichts geladen ist, und wartet an der
/// Station. Kraft kommt über die Welle des Antriebs; ohne sie geht es von Hand langsam voran.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Was der Server je Fahrzeug außer seiner Lage weiß.</summary>
    private sealed class CarRun
    {
        public double Rate, Sent, Wait;
        public long SentAt;
        public bool Warned, Stale;
        public BlockPos? Wall;
    }

    private readonly Dictionary<int, CarRun> _carRuns = new();

    /// <summary>So lange (Sekunden) wartet ein Lastkorb nach dem letzten Stück, ehe er von selbst losfährt.</summary>
    private const double BasketWait = 5;

    private CarRun RunOf(CableCar car) => _carRuns.TryGetValue(car.Id, out var run) ? run : _carRuns[car.Id] = new CarRun();

    private void TellCar(CableCar car)
    {
        var run = RunOf(car);
        (run.Sent, run.SentAt, run.Stale) = (car.Speed, _tickCount, false);
        TellSpan(CarMsg.Of(car));
    }

    // ---------------- Tragseile ----------------

    /// <summary>Ist an dieser Stütze noch Platz für ein Seil? Sagt, warum nicht.</summary>
    private bool CableRoom(PlayerSession s, BlockPos pos, ushort id)
    {
        int most = SpanIds.IsStation(id) ? 1 : 2;
        if (Spans.CablesAt(pos).Count < most) return true;
        Reply(s, most == 1 ? "An dieser Station hängt schon ein Tragseil." : "An dieser Stütze hängen schon zwei Tragseile.");
        return false;
    }

    private bool SpanCable(PlayerSession s, BlockPos a, BlockPos b, int make)
    {
        if (CableEnd.Of(a, _world.GetBlock(a)) is not { } from || CableEnd.Of(b, _world.GetBlock(b)) is not { } to || !CableRoom(s, a, _world.GetBlock(a)) || !CableRoom(s, b, _world.GetBlock(b))) return false;
        if (!MayTouch(s, a, ClaimRight.All, locks: false)) return false;
        var cable = new Cable(_nextSpan, from, to, (byte)make);
        ushort rope = SpanIds.RopeItem(make);
        var way = to.At - from.At;
        double length = cable.Length, flat = (way with { Y = 0 }).Length;
        int cost = Cable.Cost(length);
        string? no = length < Cable.Least ? "Die Stützen stehen zu dicht beieinander."
            : length > Cable.Most(make) ? $"Das ist zu weit: {Footbridge.MakeName(make)} reicht als Tragseil höchstens {Cable.Most(make):0} Blöcke."
            : System.Math.Abs(way.Y) > flat * Cable.MostSlope ? "Das ist zu steil für ein Tragseil."
            : Spans.CablesAt(a).Any(c => c.A.Pos == b || c.B.Pos == b) ? "Zwischen diesen Stützen hängt schon ein Seil."
            : Spans.CablesAt(a).Concat(Spans.CablesAt(b)).Any(c => c.Make != make) ? "An einer Stütze geht es nur mit demselben Seil weiter."
            : CableBlocked(cable) is { } wall ? $"{BlockRegistry.Get(_world.GetBlock(wall)).Name} ist im Weg."
            : !Creative(s) && Has(s, rope) < cost ? $"So weit brauchst du {cost}× {ItemRegistry.Get(rope).Name}." : null;
        if (no is not null)
        {
            Reply(s, no);
            return false;
        }
        PaySpan(s, rope, cost);
        SendInventory(s);
        _nextSpan++;
        Spans.Put(cable);
        TellSpan(new CableMsg(cable));
        EmitSound(Sound.SpanRope, b.Center, 1, make == 2 ? 1.2f : 1);
        return true;
    }

    private BlockPos? CableBlocked(Cable cable)
    {
        int steps = (int)(cable.Length * 4);
        for (int i = 1; i < steps; i++)
            if (cable.Point(i / (double)steps).ToBlockPos() is var p && Loaded(p) && BlockRegistry.IsSolid(_world.GetBlock(p)) && p != cable.A.Pos && p != cable.B.Pos) return p;
        return null;
    }

    private void TakeCable(PlayerSession s, int id)
    {
        if (!Crowbars.Is(s.Inventory.SelectedStack.Id) || Spans.CableOf(id) is not { } cable) return;
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        var near = new[] { cable.Point(cable.Nearest(eye).T), cable.A.Pos.Center, cable.B.Pos.Center }.MinBy(p => (p - eye).Length);
        if (!SpanInReach(s, near)) return;
        if (Spans.Cars.Any(c => Spans.LineFrom(c.Home)?.Cables.Contains(cable) == true))
        {
            Reply(s, "An dieser Strecke hängt noch ein Fahrzeug. Nimm es zuerst ab.");
            return;
        }
        if (_players.Values.Any(p => OnTrolley(p) && Spans.CableAbove(p.Position) is { } on && on.Cable == cable))
        {
            Reply(s, "Am Seil hängt noch jemand.");
            return;
        }
        RemoveCable(cable);
        if (!Creative(s)) GiveOrDrop(s, new ItemStack(SpanIds.RopeItem(cable.Make), Cable.Cost(cable.Length)), s.Position, send: false);
        WearSelected(s);
        SendInventory(s);
        EmitSound(Sound.SpanRope, near, 1, 0.9f);
    }

    private void RemoveCable(Cable cable)
    {
        Spans.RemoveCable(cable.Id);
        TellSpan(new SpanGoneMsg(SpanSort.Cable, cable.Id));
    }

    /// <summary>Eine Stütze ist weg: Das Seil fällt, und mit ihm, was an der Strecke hing. Wer in der Gondel saß, steht wieder, wo er eingestiegen ist.</summary>
    private void DropCable(Cable cable, BlockPos post)
    {
        foreach (var car in Spans.Cars.Where(c => Spans.LineFrom(c.Home)?.Cables.Contains(cable) == true).ToList()) DropCar(car, post);
        RemoveCable(cable);
        DropFromBlock(post, new ItemStack(SpanIds.RopeItem(cable.Make), Cable.Cost(cable.Length)));
        EmitSound(Sound.SpanRope, post.Center, 1.2f, 0.8f);
    }

    /// <summary>Hängt er mit der Laufrolle an einem Seil? Dann fällt er nicht.</summary>
    private bool OnTrolley(PlayerSession s) => Spans.Cables.Count > 0 && s.Inventory.SelectedStack.Id == SpanIds.Trolley && Spans.CableAbove(s.Position, 0.9) is not null;

    // ---------------- Fahrzeuge ----------------

    private void HangCar(PlayerSession s, BlockPos station, ItemStack held)
    {
        if (held.IsEmpty || held.Id is not (SpanIds.Gondola or SpanIds.Basket) || !SpanIds.IsStation(_world.GetBlock(station)) || !InReach(s, station)) return;
        var kind = held.Id == SpanIds.Gondola ? CarKind.Gondola : CarKind.Basket;
        string? no = null;
        if (Spans.LineAt(station) is not var (line, car)) no = "An dieser Station hängt noch kein Tragseil.";
        else if (car is not null) no = "An dieser Strecke hängt schon ein Fahrzeug.";
        else if (line.End.Station == 0) no = "Die Strecke endet an einer Stütze. Am anderen Ende fehlt eine Station.";
        else if (!line.Cables.All(c => c.IsSteel)) no = "Fahrzeuge trägt nur ein Stahlseil.";
        else if (!line.Carries) no = "Eine der beiden Stationen muss ein Seilbahnantrieb sein.";
        else if (CarBlocked(line, kind, CableCar.Stop, line.Length - CableCar.Stop) is { } wall) no = $"{BlockRegistry.Get(_world.GetBlock(wall)).Name} ist auf der Strecke im Weg, bei {wall.X}, {wall.Y}, {wall.Z}.";
        if (no is not null)
        {
            Reply(s, no);
            return;
        }
        s.Inventory.TakeOne(s.Inventory.Selected);
        SendInventory(s);
        var made = new CableCar(_nextSpan++, kind, station);
        Spans.Put(made);
        TellCar(made);
        EmitSound(Sound.SpanDock, station.Center);
    }

    /// <summary>Der erste feste Block, an den das Fahrzeug zwischen diesen Stellen stieße; was nicht geladen ist, gilt als frei.</summary>
    private BlockPos? CarBlocked(CableLine line, CarKind kind, double from, double to)
    {
        double drop = kind == CarKind.Gondola ? CableCar.GondolaDrop : CableCar.BasketDrop, tall = kind == CarKind.Gondola ? 1.9 : 0.8, step = to >= from ? 0.4 : -0.4;
        for (double d = from; ; d += step)
        {
            bool last = step > 0 ? d >= to : d <= to;
            if (last) d = to;
            var p = line.At(d);
            var way = line.Way(d) with { Y = 0 };
            way = way.Length < 1e-6 ? new Vec3d(1, 0, 0) : way.Normalized();
            foreach (double along in (double[])[-0.7, 0, 0.7])
            {
                double x = p.X + way.X * along, z = p.Z + way.Z * along, h = 0.3;
                double y0 = p.Y - drop + 0.03, y1 = y0 + tall;
                if (Solid(x - h, y0, z - h, x + h, y1, z + h) is { } wall) return wall;
            }
            if (Solid(p.X - 0.1, p.Y - drop + tall, p.Z - 0.1, p.X + 0.1, p.Y - 0.35, p.Z + 0.1) is { } bar) return bar; // das Gehänge
            if (last) return null;
        }

        BlockPos? Solid(double x0, double y0, double z0, double x1, double y1, double z1)
        {
            for (int x = (int)System.Math.Floor(x0); x <= (int)System.Math.Floor(x1); x++)
            for (int y = (int)System.Math.Floor(y0); y <= (int)System.Math.Floor(y1); y++)
            for (int z = (int)System.Math.Floor(z0); z <= (int)System.Math.Floor(z1); z++)
                if (new BlockPos(x, y, z) is var c && Loaded(c) && !SpanIds.HoldsCable(_world.GetBlock(c)) && Chiseled.SolidIn(_world, x, y, z, x0, y0, z0, x1, y1, z1)) return c;
            return null;
        }
    }

    /// <summary>Hebel an der Station (<paramref name="id"/> 0) oder aus der Gondel: losschicken, wenn es hier steht, sonst rufen; in Fahrt umkehren.</summary>
    private void SendCar(PlayerSession s, BlockPos station, int id)
    {
        CableCar? car;
        CableLine? line;
        int goal;
        if (id != 0)
        {
            if (s.Car is not { } own || own.Id != id || (line = Spans.LineFrom(own.Home)) is null) return;
            car = own;
            goal = car.Docked(line) is { } at ? -at : car.Goal != 0 ? -car.Goal : 1;
            EmitSound(Sound.WagonLever, car.Floor(line), 0.7f);
        }
        else
        {
            if (!SpanIds.IsStation(_world.GetBlock(station)) || !InReachUse(s, station)) return;
            EmitSound(Sound.WagonLever, station.Center, 0.8f);
            if (Spans.LineAt(station) is not var (found, hung) || (car = hung) is null)
            {
                Reply(s, "An dieser Strecke hängt kein Fahrzeug.");
                return;
            }
            line = found;
            int here = line.StationAt(station) is > 0 ? 1 : -1;
            goal = car.Docked(line) == here || car.Goal == here ? -here : here;
        }
        car.Goal = goal;
        var run = RunOf(car);
        (run.Warned, run.Wall, run.Wait) = (false, null, 0);
        TellCar(car);
    }

    /// <summary>Dreht sich die Welle eines der beiden Antriebe? Ist gerade keiner geladen, gilt, was zuletzt war.</summary>
    private double CarRate(CableLine line, CarRun run)
    {
        double best = 0;
        bool known = false;
        foreach (var end in (CableEnd[])[line.Start, line.End])
        {
            if (end.Station != 1 || !Loaded(end.Pos)) continue;
            known = true;
            if (ShaftAt(end.Pos) > 0) best = System.Math.Max(best, WorksRate(end.Pos));
        }
        return known ? run.Rate = best : run.Rate;
    }

    private static bool Turning(CableLine line, Func<BlockPos, int> supply, Func<BlockPos, bool> loaded) =>
        line.Start.Station == 1 && loaded(line.Start.Pos) && supply(line.Start.Pos) > 0 || line.End.Station == 1 && loaded(line.End.Pos) && supply(line.End.Pos) > 0;

    /// <summary>Braucht dieser Antrieb gerade Kraft?</summary>
    private bool DriveWorks(BlockPos drive) => Spans.LineAt(drive) is (_, { } car) && (car.Goal != 0 || car.Speed != 0);

    private void TickCars()
    {
        foreach (var car in Spans.Cars.ToList())
        {
            if (Spans.LineFrom(car.Home) is not { Carries: true } line)
            {
                DropCar(car, car.Home);
                continue;
            }
            var run = RunOf(car);
            double rate = CarRate(line, run);
            if (car.Goal == 0 && car.Speed == 0)
            {
                if (car.Kind == CarKind.Basket) ShuttleBasket(car, line, run);
                if (run.Stale) TellCar(car);
                SeatRiders(car, line);
                continue;
            }
            var (first, far) = CableCar.Stops(line);
            double end = car.Goal > 0 ? far : first, left = System.Math.Abs(end - car.D), most = CableCar.HandSpeed + (CableCar.ShaftSpeed - CableCar.HandSpeed) * System.Math.Clamp(rate, 0, 1.2);
            double want = car.Goal == 0 ? 0 : car.Goal * System.Math.Min(most, System.Math.Sqrt(2 * CableCar.Push * left) + 0.12);
            double ahead = System.Math.Clamp(car.D + System.Math.Sign(want) * (0.7 + car.Speed * car.Speed / (2 * CableCar.Push) / 2), first, far);
            if (want != 0 && _tickCount % 4 == car.Id % 4) run.Wall = CarBlocked(line, car.Kind, car.D, ahead);
            if (run.Wall is { } wall)
            {
                want = 0;
                if (!run.Warned)
                    foreach (var p in _players.Values)
                        if (p.Car == car || (p.Position - car.Floor(line)).Length < 24) Reply(p, $"Die Seilbahn steht: {BlockRegistry.Get(_world.GetBlock(wall)).Name} ist im Weg.");
                run.Warned = true;
                car.Speed = 0;
            }
            else run.Warned = false;
            double step = CableCar.Push * Dt * (System.Math.Abs(want) < System.Math.Abs(car.Speed) ? 2.5 : 1);
            car.Speed += System.Math.Clamp(want - car.Speed, -step, step);
            car.Glide(line, Dt);
            if (car.Goal != 0 && System.Math.Abs(end - car.D) < 0.01)
            {
                (car.D, car.Speed, car.Goal, run.Wait) = (end, 0, 0, 0);
                EmitSound(Sound.SpanDock, car.Floor(line) + new Vec3d(0, 2, 0));
                run.Stale = true;
            }
            if (run.Stale || System.Math.Abs(run.Sent - car.Speed) > 0.2 || car.Speed == 0 != (run.Sent == 0) || car.Speed != 0 && _tickCount - run.SentAt >= TicksPerSecond) TellCar(car);
            SeatRiders(car, line);
        }
    }

    /// <summary>Der Lastkorb pendelt von selbst, solange die Welle sich dreht: Er wartet, bis eine Weile nichts mehr hinein- oder herausgeht.</summary>
    private void ShuttleBasket(CableCar car, CableLine line, CarRun run)
    {
        if (!Loaded(car.LoadCells(line).First()) || !Turning(line, ShaftAt, Loaded) || (run.Wait += Dt) < BasketWait) return;
        car.Goal = car.Docked(line) == 1 ? -1 : 1;
        (run.Wait, run.Stale) = (0, true);
    }

    private IEnumerable<ItemStack> CarParts(CableCar car) => car.Cargo.Where(c => !c.IsEmpty).Prepend(new ItemStack(car.Kind == CarKind.Gondola ? SpanIds.Gondola : SpanIds.Basket, 1));

    private void RemoveCar(CableCar car)
    {
        foreach (var p in _players.Values.Where(p => p.Car == car).ToList()) LeaveCar(p, forced: true);
        Spans.RemoveCar(car.Id);
        _carRuns.Remove(car.Id);
        TellSpan(new SpanGoneMsg(SpanSort.Car, car.Id));
    }

    private void DropCar(CableCar car, BlockPos at)
    {
        RemoveCar(car);
        foreach (var part in CarParts(car)) DropFromBlock(at, part);
    }

    private void TakeCar(PlayerSession s, int id)
    {
        if (CarInReach(s, id, ClaimRight.All) is not var (car, line) || !s.Inventory.SelectedStack.IsEmpty) return;
        string? no = car.Speed != 0 ? "In Fahrt lässt es sich nicht abnehmen." : car.Empty ? null : car.Kind == CarKind.Gondola ? "In der Gondel sitzt noch jemand." : "Der Lastkorb ist nicht leer.";
        if (no is not null)
        {
            Reply(s, no);
            return;
        }
        RemoveCar(car);
        GiveOrDrop(s, CarParts(car).First(), s.Position);
        SendInventory(s);
        EmitSound(Sound.SpanDock, car.Floor(line), 0.9f, 1.1f);
    }

    private (CableCar Car, CableLine Line)? CarInReach(PlayerSession s, int id, ClaimRight need) =>
        Spans.Car(id) is { } car && Spans.LineFrom(car.Home) is { } line && SpanInReach(s, car.Floor(line) + new Vec3d(0, 0.7, 0), need) ? (car, line) : null;

    // ---------------- Mitfahren ----------------

    private void BoardCar(PlayerSession s, int id)
    {
        if (CarInReach(s, id, ClaimRight.Use) is not var (car, line) || car.Kind != CarKind.Gondola || s.Car == car) return;
        int seat = Array.IndexOf(car.Riders, 0);
        if (seat < 0 || System.Math.Abs(car.Speed) > 1)
        {
            Reply(s, seat < 0 ? "Die Gondel ist voll." : "Zum Einsteigen muss die Gondel stehen.");
            return;
        }
        var from = s.Position;
        QuitSeat(s);
        s.Car = car;
        s.CarSeat = seat;
        s.CarFrom = from;
        s.FallStartY = null;
        car.Riders[seat] = s.Id;
        TellCar(car);
        SeatRiders(car, line);
        EmitSound(Sound.SpanCreak, car.Floor(line), 0.8f);
    }

    private void SeatRiders(CableCar car, CableLine line)
    {
        for (int i = 0; i < car.Riders.Length; i++)
        {
            if (car.Riders[i] == 0) continue;
            if (!_players.TryGetValue(car.Riders[i], out var s) || s.Car != car) { car.Riders[i] = 0; TellCar(car); continue; }
            s.Position = s.LastTickPosition = car.Seat(line, car.D, i);
            s.FallStartY = null;
            if (_tickCount % 2 != 0) continue;
            var now = new PlayerMovedMsg(s.Id, s.Position, s.Yaw, s.Pitch);
            if (now == s.SeatSent) continue;
            s.SeatSent = now;
            foreach (var other in _players.Values)
                if (other.Id != s.Id) other.Conn.Send(now);
        }
    }

    /// <summary>Aussteigen auf festen Boden neben der Gondel. Über dem Abgrund bleibt sie zu; muss er doch hinaus, steht er wieder, wo er einstieg.</summary>
    private void LeaveCar(PlayerSession s, bool forced)
    {
        if (s.Car is not { } car) return;
        var spot = Spans.LineFrom(car.Home) is { } line && System.Math.Abs(car.Speed) < 0.5 ? BesideCar(s, car, line) : null;
        if (spot is null && !forced)
        {
            Reply(s, "Hier geht es hinunter. Steig an der Station aus.");
            return;
        }
        var to = spot ?? s.CarFrom;
        QuitCar(s);
        ShiftTo(s, to);
        s.Conn.Send(new TeleportMsg(to));
    }

    /// <summary>Den Platz frei machen, ohne ihn zu versetzen (Tod, Teleport).</summary>
    private void QuitCar(PlayerSession s)
    {
        if (s.Car is not { } car) return;
        s.Car = null;
        s.FallStartY = null;
        if (car.Riders[s.CarSeat] == s.Id) car.Riders[s.CarSeat] = 0;
        TellCar(car);
    }

    private Vec3d? BesideCar(PlayerSession s, CableCar car, CableLine line)
    {
        var floor = car.Floor(line);
        double yaw = CableCar.Yaw(line, car.D), look = s.Yaw;
        Vec3d? best = null;
        double score = double.MaxValue;
        for (int k = 0; k < 16; k++)
        {
            double a = look + k * System.Math.PI / 8, x = -System.Math.Sin(a), z = -System.Math.Cos(a);
            foreach (double far in (double[])[1.0, 1.35, 1.7])
                foreach (double dy in (double[])[0, 0.5, 1, -0.5, -1, -1.5, -2])
                {
                    var feet = new Vec3d(floor.X + x * far, System.Math.Floor(floor.Y + 0.1) + dy, floor.Z + z * far);
                    double cost = System.Math.Min(k, 16 - k) + far + System.Math.Abs(dy) * 3;
                    if (cost >= score || PlayerBody.Collides(_world, feet) || !PlayerBody.Collides(_world, feet with { Y = feet.Y - 0.1 })) continue;
                    (best, score) = (feet, cost);
                }
        }
        return best;
    }

    // ---------------- Ladung ----------------

    /// <summary>Von Hand: das Gehaltene hinein, mit leerer Hand das zuletzt Hineingelegte heraus.</summary>
    private void HandleBasket(PlayerSession s, int id, ItemStack held)
    {
        if (CarInReach(s, id, ClaimRight.Use) is not var (car, line) || car.Kind != CarKind.Basket || System.Math.Abs(car.Speed) > 1) return;
        if (held.IsEmpty)
        {
            int last = Array.FindLastIndex(car.Cargo, c => !c.IsEmpty);
            if (last < 0) return;
            var taken = car.Cargo[last];
            car.Cargo[last] = ItemStack.Empty;
            GiveOrDrop(s, taken, s.Position);
            EmitPut(taken.Id, car.Floor(line), taken: true);
        }
        else
        {
            var rest = PutInBasket(car, held);
            if (rest.Count == held.Count)
            {
                Reply(s, "Der Lastkorb ist voll.");
                return;
            }
            s.Inventory.SetSlot(s.Inventory.Selected, rest);
            EmitPut(held.Id, car.Floor(line));
        }
        SendInventory(s);
        RunOf(car).Wait = 0;
        TellCar(car);
    }

    private static ItemStack PutInBasket(CableCar car, ItemStack stack)
    {
        int most = ItemRegistry.MaxStack(stack.Id), left = stack.Count;
        for (int pass = 0; pass < 2 && left > 0; pass++)
            for (int i = 0; i < car.Cargo.Length && left > 0; i++)
            {
                var at = car.Cargo[i];
                if (pass == 0 ? at.IsEmpty || at.Count >= most || at.WithCount(1) != stack.WithCount(1) : !at.IsEmpty) continue;
                int put = System.Math.Min(left, most - (pass == 0 ? at.Count : 0));
                car.Cargo[i] = stack.WithCount((pass == 0 ? at.Count : 0) + put);
                left -= put;
            }
        return left == 0 ? ItemStack.Empty : stack.WithCount(left);
    }

    /// <summary>Der Lastkorb, der bei <paramref name="cell"/> an einer Station steht. <paramref name="stop"/>: Dort hält einer, auch wenn gerade keiner da ist.</summary>
    private CableCar? BasketAt(BlockPos cell, out bool stop)
    {
        stop = false;
        foreach (var car in Spans.Cars)
        {
            if (car.Kind != CarKind.Basket || Spans.LineFrom(car.Home) is not { } line) continue;
            foreach (double d in (double[])[CableCar.Stop, line.Length - CableCar.Stop])
            {
                var p = line.At(d);
                if (System.Math.Abs(p.X - cell.X) > 3 || System.Math.Abs(p.Z - cell.Z) > 3 || System.Math.Abs(p.Y - cell.Y) > 5) continue;
                if (!new CableCar(0, CarKind.Basket, car.Home) { D = d }.LoadCells(line).Contains(cell)) continue;
                stop = true;
                if (car.Speed == 0 && System.Math.Abs(car.D - d) < 0.02) return car;
            }
        }
        return null;
    }

    /// <summary>Ein Stück in den Lastkorb bei <paramref name="target"/>; null: Dort hält keiner.</summary>
    private ItemStack? LoadBasket(BlockPos target, ItemStack stack)
    {
        if (Spans.Cars.Count == 0) return null;
        var car = BasketAt(target, out bool stop);
        if (!stop) return null;
        if (car is null || car.Goal != 0) return stack;
        var rest = PutInBasket(car, stack);
        if (rest.Count != stack.Count) BasketTouched(car);
        return rest;
    }

    private bool UnloadBasket(BlockPos source, Func<ItemStack, bool> take)
    {
        if (Spans.Cars.Count == 0 || BasketAt(source, out _) is not { Goal: 0 } car) return false;
        for (int i = 0; i < car.Cargo.Length; i++)
        {
            var st = car.Cargo[i];
            if (st.IsEmpty) continue;
            car.Cargo[i] = st.Count == 1 ? ItemStack.Empty : st.WithCount(st.Count - 1);
            if (!take(st.WithCount(1))) { car.Cargo[i] = st; continue; }
            BasketTouched(car);
            return true;
        }
        return false;
    }

    private void BasketTouched(CableCar car)
    {
        var run = RunOf(car);
        (run.Wait, run.Stale) = (0, true);
    }

    private bool AtBasketStop(BlockPos target)
    {
        if (Spans.Cars.Count == 0) return false;
        BasketAt(target, out bool stop);
        return stop;
    }
}
