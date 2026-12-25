using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Bewegung der Züge: Kräfte, Anstoßen, Halten und Umkehren. Alle Zahlen stehen in <see cref="Wagons"/>.</summary>
public sealed partial class Railway
{
    /// <summary>Hinter einem Zug mit Lok bleibt so viel Platz (Blöcke).</summary>
    private const double Behind = 0.3;

    /// <summary>So lange drückt eine Lok gegen Loren, die nicht ausweichen können, ehe sie umkehrt (Sekunden).</summary>
    private const double ShoveSeconds = 2;

    /// <summary>Nach so viel Stillstand pfeift die Lok beim Anfahren (Sekunden).</summary>
    private const double WhistleAfter = 1;

    /// <summary>Weiter zurück schaut die Lok beim Halt nicht nach dem Anfang der Haltegleise (Blöcke).</summary>
    private const int LongestHalt = 32;

    /// <summary>Ein Schritt aller Züge.</summary>
    public void Step(double dt)
    {
        Now += dt;
        foreach (var t in _trains.ToList()) Settle(t);
        foreach (var t in _trains.ToList())
        {
            if (t.Mood == TrainMood.AtEdge && !Loaded(t)) t.Speed = 0;
            else Run(t, dt);
            t.Shove = 0;
        }
    }

    private bool Loaded(Train t)
    {
        foreach (var c in t.Path.Cells)
            if (!world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z)) return false;
        return true;
    }

    // ---------------- Das Gleis unter dem Zug ----------------

    /// <summary>Liegt unter dem Zug noch das Gleis, auf dem er steht? Was darauf keinen Halt mehr hat, entgleist; der Rest trennt sich dort.</summary>
    private void Settle(Train t)
    {
        List<(double From, double To)>? gone = null;
        var path = t.Path;
        for (int i = 0; i < path.Cells.Count; i++)
        {
            var c = path.Cells[i];
            if (!world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z))
            {
                Feel(t, TrainMood.AtEdge);
                return;
            }
            ushort now = world.GetBlock(c.Pos.X, c.Pos.Y, c.Pos.Z);
            if (now == c.Id) continue;
            if (c.Holds(now)) path.Renew(i, now);
            else (gone ??= []).Add((path.StartOf(i), path.StartOf(i) + c.Length));
        }
        if (gone is null) return;
        var cars = t.Cars.ToList();
        var off = cars.Where(c => gone.Exists(g => c.At + c.Def.Axle > g.From && c.At - c.Def.Axle < g.To)).ToList();
        for (int k = 1; k < cars.Count; k++) // nur die Kupplung hängt über der Lücke
            if (gone.Exists(g => g.From < cars[k].At && g.To > cars[k - 1].At)) Split(cars[k].Train!, cars[k].Train!.Cars.IndexOf(cars[k]));
        foreach (var c in off)
        {
            Remove(c);
            Events.Add(new RailEvent(RailEventKind.Derail, c));
        }
        foreach (var rest in cars.Except(off).Select(c => c.Train!).Distinct())
        {
            Unregister(rest);
            double from = rest.Back, to = rest.Front;
            foreach (var g in gone)
                if (g.To <= rest.Cars[0].At) from = System.Math.Max(from, g.To);
                else if (g.From >= rest.Cars[^1].At) to = System.Math.Min(to, g.From);
            rest.Path.Trim(from, to);
            Register(rest);
        }
    }

    // ---------------- Fahren ----------------

    private void Feel(Train t, TrainMood mood)
    {
        if (t.Mood == mood) return;
        (t.Mood, t.Since) = (mood, Now);
    }

    /// <summary>Hangabtrieb nach vorn auf dem Weg (Kraft), gemittelt über beide Achsen: So beginnt eine Steigung weich.</summary>
    private static double Slope(Train t)
    {
        double sum = 0;
        foreach (var c in t.Cars)
            sum -= c.Mass * Wagons.Gravity * (t.Path.Place(c.At - c.Def.Axle).Ahead.Y + t.Path.Place(c.At + c.Def.Axle).Ahead.Y) / 2;
        return sum;
    }

    private void Run(Train t, double dt)
    {
        if (t.Speed < 0) t.Flip();
        if (t.Loco is { } loco) Steer(t, loco, dt);
        else Roll(t, dt);
    }

    /// <summary>Ohne Lok: Hang, Schub von Spielern und Reibung.</summary>
    private void Roll(Train t, double dt)
    {
        double mass = t.Mass, force = Slope(t), drag = 0;
        foreach (var c in t.Cars) drag += c.Mass * (Rails.IsHalt(t.Path.Cells[t.Path.IndexAt(c.At)].Id) ? Wagons.HaltRolling : Wagons.Rolling);
        if (t.Shove < 0 || t.Speed < Wagons.PushSpeed) force += t.Shove;
        if (t.Speed < Still)
        {
            t.Speed = 0;
            if (System.Math.Abs(force) <= drag) { Feel(t, TrainMood.Free); return; }
            if (force < 0)
            {
                t.Flip();
                force = -force;
            }
        }
        double before = t.Speed;
        t.Speed = System.Math.Clamp(t.Speed + (force - drag) / mass * dt, 0, Wagons.MaxSpeed);
        if (t.Shove > 0 && t.Speed > Wagons.PushSpeed && before <= Wagons.PushSpeed && force - t.Shove < drag) t.Speed = Wagons.PushSpeed;
        Feel(t, TrainMood.Running);
        if (t.Speed > 0) Advance(t, t.Speed * dt, 0);
    }

    /// <summary>Mit Lok: Dampf treibt, die Bremse hält, und vor jedem Ziel wird rechtzeitig gebremst.</summary>
    private void Steer(Train t, RailCar loco, double dt)
    {
        bool auto = loco.Lever != 0;
        int wish = loco.Manned && loco.Wish != 0 ? loco.Wish : loco.Lever, want = loco.Backward ? -wish : wish;
        loco.Work = 0;
        if (t.Speed < Still)
        {
            t.Speed = 0;
            if (want < 0)
            {
                t.Flip();
                want = 1;
            }
        }
        if (!auto && t.Mood != TrainMood.Free) Feel(t, TrainMood.Free);
        if (t.Speed == 0 && (want == 0 || t.Mood == TrainMood.AtHalt && Now - System.Math.Max(t.Since, t.Handled) < Wagons.HaltSeconds)) return; // die Bremse hält
        bool steam = loco.Steam >= Wagons.LeastSteam;

        var ahead = Look(t, t.Speed * t.Speed / (2 * Wagons.Brake) + 1.5);
        double halt = auto && want > 0 ? NextHalt(t) : double.PositiveInfinity, limit = Limit(t, ahead);
        if (halt < double.PositiveInfinity) limit = System.Math.Min(limit, System.Math.Sqrt(2 * Wagons.Brake * System.Math.Max(0, halt)));

        double mass = t.Mass, slope = Slope(t), drag = mass * Wagons.Rolling, before = t.Speed;
        if (want > 0 && steam)
        {
            double force = loco.Steam * System.Math.Min(Wagons.Pull, Wagons.Power / System.Math.Max(t.Speed, 0.1));
            double gain = System.Math.Min((force + slope - drag) / mass, Wagons.Start);
            t.Speed = System.Math.Min(System.Math.Max(0, t.Speed + gain * dt), System.Math.Max(limit, t.Speed - 1.3 * Wagons.Brake * dt));
            double used = System.Math.Max(0, (t.Speed - before) / dt * mass + drag - slope);
            loco.Work = System.Math.Clamp(used * System.Math.Max(t.Speed, 0.5) / Wagons.Power, 0, 1);
        }
        else
        {
            // ohne Dampf oder Regler: ausrollen. Bremsen, wenn der Hebel auf Halt steht, der Fahrer zurück will oder es zu schnell wird
            double free = t.Speed + (slope - drag) / mass * dt;
            bool brake = want < 0 || !auto && !loco.Manned || free < 0.4;
            t.Speed = System.Math.Clamp(System.Math.Min(brake ? t.Speed - Wagons.Brake * dt : free, System.Math.Max(limit, t.Speed - 1.3 * Wagons.Brake * dt)), 0, Wagons.TopSpeed);
        }

        double way = System.Math.Min(t.Speed * dt, halt), gone = way > 0 ? Advance(t, way, 0) : 0;
        if (before == 0 && t.Speed > 0) // wer sofort wieder ansteht, ist nicht angefahren
        {
            if (Now - t.Rested >= WhistleAfter) Events.Add(new RailEvent(RailEventKind.Depart, loco));
            if (auto) Feel(t, TrainMood.Running);
        }
        if (before > 0 && t.Speed < Still) t.Rested = Now;
        if (!auto) return;
        if (halt - gone < Near)
        {
            t.Speed = 0;
            t.Rested = Now;
            Serve(t);
            t.Mood = TrainMood.AtHalt;
            t.Since = Now;
        }
        else if (t.Speed < Still && steam) StandBefore(t, loco, ahead);
    }

    /// <summary>So schnell darf der Zug hier höchstens sein: Bögen, Gleisende und alles, was im Weg steht.</summary>
    private static double Limit(Train t, Hit ahead)
    {
        double limit = Wagons.TopSpeed;
        if (ahead.Car is not null || ahead.Stop != TrackStop.None)
        {
            bool push = ahead.Car is { Train.Loco: null } && ahead.InLine;
            double touch = push ? Wagons.NudgeSpeed : 0, room = ahead.Room - (ahead.Car is not null && !push ? Behind : 0);
            limit = System.Math.Min(limit, System.Math.Sqrt(touch * touch + 2 * Wagons.Brake * System.Math.Max(0, room)));
        }
        for (int i = 0; i < t.Path.Cells.Count; i++)
        {
            var c = t.Path.Cells[i];
            if (c.From == Track.End || c.To == Track.End || ((c.From ^ c.To) & 1) == 0) continue;
            double room = System.Math.Max(0, t.Path.StartOf(i) - t.Front);
            limit = System.Math.Min(limit, System.Math.Sqrt(Wagons.CurveSpeed * Wagons.CurveSpeed + 2 * Wagons.Brake * room));
        }
        return limit;
    }

    /// <summary>Er steht und wollte doch weiter: am Gleisende kehrt er um, vor anderen wartet er eine Weile.</summary>
    private void StandBefore(Train t, RailCar loco, Hit ahead)
    {
        double wait;
        if (ahead.Car is { } other)
        {
            bool push = other.Train!.Loco is null && ahead.InLine;
            if (ahead.Room > (push ? 0 : Behind) + 0.05) return;
            Feel(t, TrainMood.Waiting);
            wait = push ? ShoveSeconds : Wagons.WaitSeconds;
        }
        else if (ahead.Stop != TrackStop.None && ahead.Room <= 0.02)
        {
            Feel(t, ahead.Stop == TrackStop.End ? TrainMood.AtEnd : TrainMood.AtEdge);
            if (ahead.Stop == TrackStop.Unloaded) return; // die Welt hört hier nur für jetzt auf
            wait = Wagons.TurnSeconds;
        }
        else return;
        if (Now - t.Since < wait) return;
        loco.Lever = -loco.Lever;
        foreach (var c in t.Cars) c.Turns++;
        Feel(t, TrainMood.Running);
    }

    // ---------------- Haltegleise ----------------

    /// <summary>
    /// Wie weit der Zug noch bis zum nächsten Halt rollt. Jedes Fahrzeug hält einmal, mit der Mitte über dem letzten Haltegleis einer Reihe; was dabei
    /// ebenfalls auf der Reihe steht, ist mit bedient.
    /// </summary>
    private double NextHalt(Train t)
    {
        double best = double.PositiveInfinity;
        var cells = t.Path.Cells;
        for (int i = 0; i < cells.Count; i++)
        {
            if (!Rails.IsHalt(cells[i].Id)) continue;
            int last = i;
            while (last + 1 < cells.Count && Rails.IsHalt(cells[last + 1].Id)) last++;
            double middle = t.Path.StartOf(last) + 0.5;
            foreach (var c in t.Cars)
                if (middle - c.At is var way && way > -Near && way < best && !WasServed(c, cells[last].Pos, last - i + 1)) best = way;
            i = last;
        }
        return best;
    }

    private static bool WasServed(RailCar c, BlockPos tile, int run) =>
        c.Served.TryGetValue(tile, out var s) && (c.Odo - s.Odo < run + 1 && c.Turns == s.Turns || c.Turns == s.Turns + 1 && c.Odo - s.Odo < Wagons.SameStop);

    /// <summary>Alle Fahrzeuge, die jetzt auf einem Haltegleis stehen, sind an dieser Reihe bedient.</summary>
    private void Serve(Train t)
    {
        foreach (var c in t.Cars)
        {
            var cell = t.Path.Cells[t.Path.IndexAt(c.At)];
            if (!Rails.IsHalt(cell.Id)) continue;
            if (c.Served.Count > 4 * LongestHalt) c.Served.Clear();
            c.Served[cell.Pos] = (c.Odo, c.Turns);
            foreach (var start in (RailCell[])[cell, cell.Turned])
            {
                var on = start;
                for (int k = 0; k < LongestHalt; k++)
                {
                    if (Track.Next(world, on.Pos, on.Id, on.To) is not { } n || world.GetBlock(n.Pos.X, n.Pos.Y, n.Pos.Z) is var id && !Rails.IsHalt(id)) break;
                    on = new RailCell(n.Pos, id, n.From, n.To);
                    c.Served[on.Pos] = (c.Odo, c.Turns);
                }
            }
        }
    }

    // ---------------- Vorrücken und anstoßen ----------------

    /// <summary>
    /// Den Zug nach vorn schieben, so weit es geht. Lose Loren im Weg bekommen ihren Teil vom Schwung und rücken mit. Gibt zurück, wie weit es ging;
    /// ging es nicht ganz, steht er.
    /// </summary>
    private double Advance(Train t, double way, int depth)
    {
        var hit = Look(t, way + 0.001);
        bool blocked = hit.Room < way && (hit.Car is not null || hit.Stop != TrackStop.None);
        double free = blocked ? System.Math.Max(0, hit.Room) : way;
        Shift(t, free);
        if (!blocked) return way;
        if (hit is { Car.Train: { Loco: null } other, InLine: true } && other != t && depth < 6)
        {
            if (!hit.Same) other.Flip();
            if (t.Speed - other.Speed > BumpFrom) Events.Add(new RailEvent(RailEventKind.Bump, t.Cars[^1], t.Speed - other.Speed));
            t.Speed = other.Speed = (t.Speed * t.Mass + other.Speed * other.Mass) / (t.Mass + other.Mass);
            if (t.Speed <= 0) return free;
            double rest = way - free, got = Advance(other, rest, depth + 1);
            Shift(t, got);
            if (got < rest - 1e-9) t.Speed = other.Speed;
            return free + got;
        }
        if (t.Speed > BumpFrom) Events.Add(new RailEvent(RailEventKind.Bump, t.Cars[^1], t.Speed));
        t.Speed = 0;
        return free;
    }

    private void Shift(Train t, double way)
    {
        if (way <= 0) return;
        Unregister(t);
        double front = t.Front;
        foreach (var c in t.Cars)
        {
            c.At += way;
            c.Odo += way;
        }
        Throw(t, front);
        t.Path.Trim(t.Back, t.Front);
        Register(t);
    }

    /// <summary>Wer gegen die Spitze in eine Weiche fährt, drückt die Zunge auf seine Seite.</summary>
    private void Throw(Train t, double from)
    {
        for (int i = t.Path.IndexAt(from + 1e-9), last = t.Path.IndexAt(t.Front); i <= last; i++)
        {
            var c = t.Path.Cells[i];
            if (!Rails.IsSwitch(c.Id)) continue;
            var (tip, branch, set) = Track.SwitchOf(c.Id);
            if (c.To != tip || set == (c.From == branch)) continue;
            ushort now = (ushort)(Rails.Switch + (c.Id - Rails.Switch ^ 8));
            t.Path.Renew(i, now);
            SwitchThrown?.Invoke(c.Pos, now);
        }
    }
}
