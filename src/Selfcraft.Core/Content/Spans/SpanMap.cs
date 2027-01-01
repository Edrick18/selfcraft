using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Alles, was eine Welt über Schluchten spannt: Hängebrücken, Klappen der Zugbrücken, Tragseile mit ihren Fahrzeugen und Seile der Wurfhaken. Nichts davon ist ein
/// Block; jeder Spieler kennt alles, auch wo kein Chunk geladen ist. Für die Körper ist es nach Blockstellen geordnet.
/// </summary>
public sealed class SpanMap
{
    private readonly Dictionary<int, Footbridge> _bridges = new();
    private readonly Dictionary<int, Drawbridge> _flaps = new();
    private readonly Dictionary<int, Cable> _cables = new();
    private readonly Dictionary<int, CableCar> _cars = new();
    private readonly Dictionary<int, HookRope> _hooks = new();

    private readonly Dictionary<BlockPos, List<(int Id, SpanBox Box)>> _decks = new(), _rails = new();
    private readonly Dictionary<BlockPos, List<Drawbridge>> _swept = new();
    private readonly Dictionary<BlockPos, List<Cable>> _ends = new();
    private readonly Dictionary<BlockPos, CableLine?> _lines = new();
    private readonly Dictionary<BlockPos, HookRope> _ropes = new();

    /// <summary>Wächst mit jeder Änderung, nicht aber, wenn sich etwas nur bewegt.</summary>
    public int Version { get; private set; }

    public IReadOnlyCollection<Footbridge> Bridges => _bridges.Values;
    public IReadOnlyCollection<Drawbridge> Flaps => _flaps.Values;
    public IReadOnlyCollection<Cable> Cables => _cables.Values;
    public IReadOnlyCollection<CableCar> Cars => _cars.Values;
    public IReadOnlyCollection<HookRope> Hooks => _hooks.Values;

    public Footbridge? Bridge(int id) => _bridges.GetValueOrDefault(id);
    public Drawbridge? Flap(int id) => _flaps.GetValueOrDefault(id);
    public Cable? CableOf(int id) => _cables.GetValueOrDefault(id);
    public CableCar? Car(int id) => _cars.GetValueOrDefault(id);
    public HookRope? Hook(int id) => _hooks.GetValueOrDefault(id);

    /// <summary>Gibt es hier irgendetwas, woran ein Körper stoßen kann?</summary>
    public bool HasBodies => _decks.Count > 0 || _swept.Count > 0;

    public bool HasRails => _rails.Count > 0;
    public bool HasHooks => _ropes.Count > 0;

    // ---------------- Hängebrücken ----------------

    public void Put(Footbridge bridge)
    {
        Remove(_bridges, bridge.Id);
        _bridges[bridge.Id] = bridge;
        for (int k = 0; k < bridge.Boards; k++)
        {
            if (bridge.Planks[k] != 0) foreach (var box in bridge.BoardBoxes(k)) Enter(_decks, bridge.Id, box);
            foreach (var box in bridge.RailBoxes(k)) Enter(_rails, bridge.Id, box);
        }
        Version++;
    }

    public bool RemoveBridge(int id)
    {
        if (!Remove(_bridges, id)) return false;
        Version++;
        return true;
    }

    private bool Remove(Dictionary<int, Footbridge> from, int id)
    {
        if (!from.Remove(id)) return false;
        foreach (var cells in (Dictionary<BlockPos, List<(int Id, SpanBox Box)>>[])[_decks, _rails])
            foreach (var (cell, list) in cells.ToList())
                if (list.RemoveAll(e => e.Id == id) > 0 && list.Count == 0) cells.Remove(cell);
        return true;
    }

    private static void Enter(Dictionary<BlockPos, List<(int, SpanBox)>> cells, int id, SpanBox b)
    {
        for (int x = Floor(b.X0); x <= Floor(b.X1 - 1e-9); x++)
        for (int y = Floor(b.Y0); y <= Floor(b.Y1 - 1e-9); y++)
        for (int z = Floor(b.Z0); z <= Floor(b.Z1 - 1e-9); z++)
        {
            var cell = new BlockPos(x, y, z);
            if (!cells.TryGetValue(cell, out var list)) cells[cell] = list = [];
            list.Add((id, b));
        }
    }

    private static int Floor(double v) => (int)System.Math.Floor(v);

    // ---------------- Körper ----------------

    /// <summary>Berührt der Quader in dieser Blockstelle ein Brett oder eine Klappe?</summary>
    public bool Touches(int x, int y, int z, double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
    {
        var cell = new BlockPos(x, y, z);
        if (_decks.TryGetValue(cell, out var list))
            foreach (var (_, box) in list)
                if (box.Touches(minX, minY, minZ, maxX, maxY, maxZ)) return true;
        if (_swept.TryGetValue(cell, out var flaps))
            foreach (var flap in flaps)
                if (flap.Touches(minX, minY, minZ, maxX, maxY, maxZ)) return true;
        return false;
    }

    /// <summary>
    /// Stößt dieser Körper an ein Geländerseil? Gegenstände und Blickstrahlen gehen hindurch. <paramref name="tall"/>: für Tiere, sie springen nicht darüber.
    /// </summary>
    public bool Rails(double minX, double minY, double minZ, double maxX, double maxY, double maxZ, bool tall)
    {
        const double more = 1.1;
        for (int x = Floor(minX); x <= Floor(maxX - 1e-9); x++)
        for (int y = Floor(minY - (tall ? more : 0)); y <= Floor(maxY - 1e-9); y++)
        for (int z = Floor(minZ); z <= Floor(maxZ - 1e-9); z++)
            if (_rails.TryGetValue(new BlockPos(x, y, z), out var list))
                foreach (var (_, box) in list)
                    if ((tall ? box with { Y1 = box.Y1 + more } : box).Touches(minX, minY, minZ, maxX, maxY, maxZ)) return true;
        return false;
    }

    /// <summary>Trägt hier etwas Gespanntes: ein Brett oder die liegende Klappe? Für Tiere, die nach der Kante sehen.</summary>
    public bool Carries(int x, int y, int z) =>
        _decks.ContainsKey(new BlockPos(x, y, z)) || _swept.TryGetValue(new BlockPos(x, y, z), out var flaps) && flaps.Exists(f => f.Angle < 0.05 && f.In(new BlockPos(x, y, z)));

    /// <summary>Käme ein Block hier in ein Brett, eine Klappe auf ihrem Weg oder ein Fahrzeug?</summary>
    public bool Occupied(BlockPos pos)
    {
        foreach (var bridge in _bridges.Values) if (bridge.In(pos)) return true;
        if (_swept.TryGetValue(pos, out var flaps))
            foreach (var flap in flaps)
                for (int k = 0; k <= 18; k++)
                    if (flap.In(pos, Drawbridge.Upright * k / 18)) return true;
        foreach (var car in _cars.Values)
            if (LineFrom(car.Home) is { } line && car.Floor(line) is var f && System.Math.Abs(f.X - pos.X - 0.5) < 0.95 && System.Math.Abs(f.Z - pos.Z - 0.5) < 0.95 && pos.Y + 1 > f.Y && pos.Y < f.Y + 2) return true;
        return false;
    }

    /// <summary>Die Brücke, auf der dieser Körper steht, und wo; sonst null.</summary>
    public (Footbridge Bridge, double At)? BridgeUnder(Vec3d feet, double above = 0.6)
    {
        foreach (var bridge in _bridges.Values)
            if (bridge.Carries(feet, above) is { } u) return (bridge, u);
        return null;
    }

    // ---------------- Zugbrücken ----------------

    public void Put(Drawbridge flap)
    {
        RemoveFlap(flap.Id);
        _flaps[flap.Id] = flap;
        foreach (var cell in flap.Swept())
        {
            if (!_swept.TryGetValue(cell, out var list)) _swept[cell] = list = [];
            if (!list.Contains(flap)) list.Add(flap);
        }
        Version++;
    }

    public bool RemoveFlap(int id)
    {
        if (!_flaps.Remove(id, out var flap)) return false;
        foreach (var (cell, list) in _swept.ToList())
            if (list.Remove(flap) && list.Count == 0) _swept.Remove(cell);
        Version++;
        return true;
    }

    /// <summary>Die Klappe an diesem Scharnierbalken.</summary>
    public Drawbridge? FlapAt(BlockPos hinge)
    {
        foreach (var flap in _flaps.Values) if (flap.Row().Contains(hinge)) return flap;
        return null;
    }

    public Drawbridge? FlapOfWinch(BlockPos winch)
    {
        foreach (var flap in _flaps.Values) if (flap.Chains?.Winch == winch) return flap;
        return null;
    }

    /// <summary>Alle Klappen ein Stück weiter (im Spiel; der Server prüft vorher, wer im Weg ist).</summary>
    public void Glide(double dt)
    {
        foreach (var flap in _flaps.Values) flap.Glide(dt);
    }

    // ---------------- Tragseile ----------------

    public void Put(Cable cable)
    {
        RemoveCable(cable.Id);
        _cables[cable.Id] = cable;
        foreach (var end in (BlockPos[])[cable.A.Pos, cable.B.Pos])
        {
            if (!_ends.TryGetValue(end, out var list)) _ends[end] = list = [];
            list.Add(cable);
        }
        _lines.Clear();
        Version++;
    }

    public bool RemoveCable(int id)
    {
        if (!_cables.Remove(id, out var cable)) return false;
        foreach (var end in (BlockPos[])[cable.A.Pos, cable.B.Pos])
            if (_ends.TryGetValue(end, out var list) && list.Remove(cable) && list.Count == 0) _ends.Remove(end);
        _lines.Clear();
        Version++;
        return true;
    }

    public IReadOnlyList<Cable> CablesAt(BlockPos support) => _ends.TryGetValue(support, out var list) ? list : [];

    /// <summary>Die Strecke, die an dieser Station beginnt, bis zur nächsten Station oder zum losen Ende; null, wenn hier keine beginnt.</summary>
    public CableLine? LineFrom(BlockPos station)
    {
        if (_lines.TryGetValue(station, out var known)) return known;
        CableLine? line = null;
        var first = CablesAt(station);
        if (first.Count == 1 && EndAt(first[0], station) is { Station: not 0 } start)
        {
            line = new CableLine { Start = start };
            var (cable, at) = (first[0], station);
            for (int guard = 0; guard < 64; guard++)
            {
                bool back = cable.B.Pos == at;
                line.Add(cable, back);
                at = line.End.Pos;
                if (line.End.Station != 0 || CablesAt(at).FirstOrDefault(c => c != cable) is not { } next) break;
                cable = next;
            }
        }
        return _lines[station] = line;
    }

    private static CableEnd EndAt(Cable cable, BlockPos pos) => cable.A.Pos == pos ? cable.A : cable.B;

    /// <summary>Die Strecke über eine Station, von dem Ende aus gezählt, an dem ihr Fahrzeug zählt.</summary>
    public (CableLine Line, CableCar? Car)? LineAt(BlockPos station)
    {
        if (LineFrom(station) is not { } line) return null;
        foreach (var car in _cars.Values)
            if (car.Home == station) return (line, car);
            else if (car.Home == line.End.Pos && LineFrom(car.Home) is { } other && other.End.Pos == station) return (other, car);
        return (line, null);
    }

    /// <summary>Gleitet jemand mit den Füßen hier an einem Seil? Das Seil und die Stelle darauf.</summary>
    public (Cable Cable, double T)? CableAbove(Vec3d feet, double off = 0.5)
    {
        var hands = feet with { Y = feet.Y + CableRide.Hang };
        foreach (var cable in _cables.Values)
            if (cable.Nearest(hands) is var (t, d) && d < off) return (cable, t);
        return null;
    }

    /// <summary>Das Seil, in das man mit der Laufrolle hier einhängen kann.</summary>
    public (Cable Cable, double T)? CableInReach(Vec3d eye, double reach)
    {
        (Cable Cable, double T)? best = null;
        foreach (var cable in _cables.Values)
            if (cable.Nearest(eye) is var (t, d) && d < reach) (best, reach) = ((cable, t), d);
        return best;
    }

    // ---------------- Fahrzeuge und Wurfhaken ----------------

    public void Put(CableCar car)
    {
        _cars[car.Id] = car;
        Version++;
    }

    public bool RemoveCar(int id)
    {
        if (!_cars.Remove(id)) return false;
        Version++;
        return true;
    }

    public void Put(HookRope hook)
    {
        RemoveHook(hook.Id);
        _hooks[hook.Id] = hook;
        foreach (var cell in hook.Cells()) _ropes[cell] = hook;
        Version++;
    }

    public bool RemoveHook(int id)
    {
        if (!_hooks.Remove(id, out var hook)) return false;
        foreach (var cell in hook.Cells()) if (_ropes.GetValueOrDefault(cell) == hook) _ropes.Remove(cell);
        Version++;
        return true;
    }

    /// <summary>Das Seil eines Wurfhakens in dieser Zelle.</summary>
    public HookRope? RopeIn(BlockPos cell) => _ropes.GetValueOrDefault(cell);
}

/// <summary>Die Fahrt mit der Laufrolle: Man hängt mit beiden Händen unter dem Seil und gleitet, so schnell das Gefälle trägt.</summary>
public sealed class CableRide(Cable cable, double t)
{
    /// <summary>So hoch über den Füßen greifen die Hände an die Rolle.</summary>
    public const double Hang = 2.15;

    /// <summary>Reibung (Blöcke je Sekunde²), Luftwiderstand, höchstes Tempo, und wie schnell man sich von Hand weiterzieht; vorläufig.</summary>
    public const double Friction = 0.7, Air = 0.035, Fastest = 13, Pull = 1.1;

    /// <summary>So weit vor der Stütze ist Schluss, damit niemand gegen den Mast schlägt.</summary>
    private const double Stop = 0.5;

    public Cable Cable { get; private set; } = cable;
    public double T { get; private set; } = t;

    /// <summary>Tempo längs des Seils, positiv nach B.</summary>
    public double Speed { get; private set; }

    public Vec3d Feet => Cable.Point(T) is var p ? p with { Y = p.Y - Hang } : p;

    /// <summary>Schwung mitnehmen, den der Körper beim Einhängen hatte.</summary>
    public void Enter(Vec3d velocity) => Speed = Cable.Dot(velocity, Way) * 0.8;

    private Vec3d Way => (Cable.Point(System.Math.Min(1, T + 0.01)) - Cable.Point(System.Math.Max(0, T - 0.01))).Normalized();

    public Vec3d Velocity => Way * Speed;

    /// <summary>Ein Schritt. <paramref name="pull"/>: wohin er sich zieht (−1 bis 1 in Richtung B). Falsch: Das Seil ist zu Ende.</summary>
    public bool Step(SpanMap spans, double pull, double dt)
    {
        var way = Way;
        Speed += -way.Y * Physics.PlayerBody.Gravity * 0.55 * dt;
        double drag = (Friction + Air * Speed * Speed) * dt;
        Speed = System.Math.Abs(Speed) <= drag ? 0 : Speed - System.Math.Sign(Speed) * drag;
        if (System.Math.Abs(pull) > 0.1 && Speed * System.Math.Sign(pull) < Pull) Speed += (pull * Pull - Speed) * System.Math.Min(1, 9 * dt);
        Speed = System.Math.Clamp(Speed, -Fastest, Fastest);
        double t = T + Speed * dt / Cable.Length, room = Stop / Cable.Length;
        if (t > room && t < 1 - room || t <= room && Speed > 0 || t >= 1 - room && Speed < 0)
        {
            T = System.Math.Clamp(t, 0, 1);
            return true;
        }
        // über die Stütze hinweg aufs nächste Seil
        var end = Speed >= 0 ? Cable.B : Cable.A;
        foreach (var next in spans.CablesAt(end.Pos))
        {
            if (next == Cable) continue;
            bool forward = next.A.Pos == end.Pos;
            Speed = System.Math.Abs(Speed) * (forward ? 1 : -1);
            double skip = (Stop + 0.02) / next.Length;
            (Cable, T) = (next, forward ? skip : 1 - skip);
            return true;
        }
        Speed = 0;
        T = System.Math.Clamp(t, room, 1 - room);
        return false;
    }
}
