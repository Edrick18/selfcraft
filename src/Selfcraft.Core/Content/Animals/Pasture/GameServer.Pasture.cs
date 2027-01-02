using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Drahtzäune und Weidezäune auf dem Server (<see cref="PastureRules"/>): Einmal je Sekunde misst jedes Weidezaungerät seine Litze aus. Was ein Tier an Draht und Litze
/// erlebt, hängt an <see cref="Move"/>; was nicht aufgehalten wird, geht hindurch (<see cref="EntityBody.Yields"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Die Litze an einem Gerät: so viel Spannung, auf so vielen Feldern, von denen so viele zugewachsen sind.</summary>
    private sealed class PastureLine
    {
        public double Volts, NextTick;
        public int Grown;
        public bool Wet;
        public List<BlockPos> Cells = [];
    }

    private readonly Dictionary<BlockPos, PastureLine> _pastures = [];
    private readonly Dictionary<BlockPos, double> _strand = []; // Spannung je Feld (Kilovolt), vom stärksten Gerät
    private readonly HashSet<BlockPos> _pastureOff = [];        // von Hand ausgeschaltet
    private readonly Dictionary<BlockPos, double> _pastureCharge = []; // Akku der Solargeräte (0 bis 1)
    private readonly Dictionary<PlayerSession, (Vec3d At, double Until, bool Touching)> _wireTouch = [];
    private double _pastureHours = double.NaN;

    /// <summary>Ein neues Solargerät bringt so viel Ladung mit, damit es auch am Abend aufgestellt gleich läuft.</summary>
    private const double NewSolarCharge = 0.4;

    internal void TickPasture()
    {
        if (_workTick % TicksPerSecond == 0) MeasurePastures();
        foreach (var (pos, line) in _pastures)
        {
            if (line.Volts <= 0 || Clock < line.NextTick) continue;
            line.NextTick = Clock + PastureRules.Pulse;
            if (_players.Values.Any(s => (s.Position - pos.Center).Length < 12)) EmitSound(Sound.FenceTick, pos.Center, 0.6f);
        }
        foreach (var s in _players.Values) TouchWire(s);
    }

    // ---------------- Strom auf der Litze ----------------

    private void MeasurePastures()
    {
        double hours = double.IsNaN(_pastureHours) ? 0 : System.Math.Max(0, GameHours - _pastureHours);
        _pastureHours = GameHours;
        foreach (var gone in _pastures.Keys.Where(p => _world.HasChunk(p.Chunk) && !PastureIds.IsDevice(_world.GetBlock(p))).ToList()) _pastures.Remove(gone);
        foreach (var p in _active.Where(p => PastureIds.IsDevice(_world.GetBlock(p))).ToList())
        {
            ushort id = _world.GetBlock(p);
            if (PastureIds.IsSolar(id)) id = RunOnSun(p, id, hours);
            if (!_pastures.TryGetValue(p, out var line)) _pastures[p] = line = new PastureLine { NextTick = Clock + _rng.NextDouble() * PastureRules.Pulse };
            line.Cells = StrandFrom(p);
            line.Wet = InRain(p);
            line.Grown = line.Cells.Count(Overgrown);
            line.Volts = Modern.IsOn(id) ? PastureRules.KiloVolts(line.Cells.Count, line.Grown, line.Wet) : 0;
        }
        _strand.Clear();
        foreach (var line in _pastures.Values)
            if (line.Volts > 0)
                foreach (var c in line.Cells)
                    if (_strand.GetValueOrDefault(c) < line.Volts) _strand[c] = line.Volts;
    }

    /// <summary>Solargerät: Die Zelle füllt seinen Akku, das Ticken leert ihn. Gibt den Block zurück, wie er danach dasteht.</summary>
    private ushort RunOnSun(BlockPos p, ushort id, double hours)
    {
        double charge = _pastureCharge.GetValueOrDefault(p, NewSolarCharge);
        charge += SolarWatts(p, id) / Chips.SolarMaxWatts * hours / PastureRules.SunHours - (Modern.IsOn(id) ? hours / PastureRules.SolarHours : 0);
        _pastureCharge[p] = charge = System.Math.Clamp(charge, 0, 1);
        // leer bleibt es aus, bis etwas Vorrat da ist: Sonst ginge es am Morgen an und aus
        ushort now = Modern.With(id, !_pastureOff.Contains(p) && charge > (Modern.IsOn(id) ? 0 : 0.03));
        SetElectricBlock(p, id, now);
        return now;
    }

    private double PastureWatts(BlockPos p) => _pastureOff.Contains(p) ? 0 : PastureRules.Watts;

    private void ServePasture(BlockPos p, ushort id, GridShare share) => SetElectricBlock(p, id, Modern.With(id, share.Enough && !_pastureOff.Contains(p)));

    private bool Conducts(ushort id) => PastureIds.HasStrand(id) && !(PastureIds.IsGate(id) && Gates.IsOpen(id));

    /// <summary>Alle Litze, die an diesem Gerät zusammenhängt: in der Ebene, am Hang und über Eck nach oben; ein ausgehängter Torgriff trennt sie.</summary>
    private List<BlockPos> StrandFrom(BlockPos device)
    {
        var cells = new List<BlockPos>();
        var seen = new HashSet<BlockPos>();
        foreach (var (dx, dz, dir) in PastureShapes.Sides)
            if (device.Offset(dx, 0, dz) is var n && PastureRules.Feeds(_world.GetBlock(n), dir) && seen.Add(n)) cells.Add(n);
        for (int i = 0; i < cells.Count && cells.Count < PastureRules.MostFields; i++)
        {
            var c = cells[i];
            ushort id = _world.GetBlock(c);
            ushort Near(int x, int y, int z) => _world.GetBlock(c.X + x, c.Y + y, c.Z + z);
            void Go(BlockPos n) { if (Conducts(_world.GetBlock(n)) && seen.Add(n)) cells.Add(n); }
            foreach (var (dx, dz, dir) in PastureShapes.Sides)
            {
                ushort beside = Near(dx, 0, dz);
                if (PastureIds.IsGate(id) && !Gates.JoinsFence(id, dir)) continue;
                if (!PastureIds.IsGate(beside) || Gates.JoinsFence(beside, dir)) Go(c.Offset(dx, 0, dz));
                if (PastureIds.IsFence(id) && PastureShapes.Slope(Near, dx, dz) is var up and not 0) Go(c.Offset(dx, up, dz));
            }
            if (!PastureIds.IsFence(id)) continue;
            foreach (int dy in (ReadOnlySpan<int>)[1, -1])
                if (PastureIds.IsFence(Near(0, dy, 0))) Go(c.Offset(0, dy, 0));
        }
        return cells;
    }

    /// <summary>Wächst hier etwas an die Litze? Hohes Gras, Kraut oder Laub in einem Feld daneben.</summary>
    private bool Overgrown(BlockPos c)
    {
        foreach (var (dx, dz, _) in PastureShapes.Sides)
            if (PastureRules.Touches(_world.GetBlock(c.X + dx, c.Y, c.Z + dz))) return true;
        return PastureRules.Touches(_world.GetBlock(c.X, c.Y + 1, c.Z));
    }

    /// <summary>Spannung an diesem Feld (Kilovolt), 0 ohne Strom.</summary>
    private double VoltsAt(int x, int y, int z) => _strand.Count == 0 ? 0 : _strand.GetValueOrDefault(new BlockPos(x, y, z));

    // ---------------- Tiere ----------------

    private double Knows(BeastMind m) => m.Lesson <= 0 ? 0 : PastureRules.Remembers(m.Lesson, _calendar.TotalDays - m.LessonDay);

    /// <summary>Kommt dieses Tier oder Monster durch diesen Draht, statt daran anzustoßen?</summary>
    private bool SlipsThrough(ServerEntity e, CreatureBrain b, int x, int y, int z, ushort id)
    {
        // wer schon darin steckt, kommt auf jeder Seite wieder heraus
        var p = e.Body.Position;
        double half = e.Body.HalfWidth - 0.01;
        if (p.X + half > x && p.X - half < x + 1 && p.Z + half > z && p.Z - half < z + 1 && p.Y < y + 1 && p.Y + e.Body.Height > y) return true;
        switch (PastureIds.WireOf(id))
        {
            case WireKind.Mesh: return false;
            case WireKind.Plain: return PastureRules.IsSmall(e.Kind, e.Body.HalfWidth, e.Body.Height) || PastureRules.Squeezes(e.Kind, e.Body.HalfWidth);
            case WireKind.Barbed: return PastureRules.IsSmall(e.Kind, e.Body.HalfWidth, e.Body.Height) || Clock < b.Beast.SqueezeUntil;
            default:
                return PastureRules.RunsUnder(e.Kind, e.Body.HalfWidth, e.Body.Height) || VoltsAt(x, y, z) < PastureRules.HoldVolts && Knows(b.Beast) < PastureRules.Respect;
        }
    }

    private Func<int, int, int, ushort, bool> Slips(ServerEntity e, CreatureBrain b) => (x, y, z, id) => SlipsThrough(e, b, x, y, z, id);

    /// <summary>Vor jedem Schritt: Wer den Schlag kennt, geht nicht weiter auf eine Litze zu, auch wenn gerade kein Strom darauf ist.</summary>
    private void ShyFromStrand(ServerEntity e, CreatureBrain b, ref double wishX, ref double wishZ)
    {
        e.Body.Yields ??= Slips(e, b);
        var m = b.Beast;
        if (m.Lesson < PastureRules.Respect || wishX == 0 && wishZ == 0 || Clock < m.ProbeUntil || Knows(m) < PastureRules.Respect) return;
        var p = e.Body.Position;
        double reach = e.Body.HalfWidth + PastureRules.Distance;
        int y = (int)System.Math.Floor(p.Y + 0.1);
        bool Strand(double x, double z)
        {
            int bx = (int)System.Math.Floor(x), bz = (int)System.Math.Floor(z);
            for (int k = 1; k >= -1; k--)
                if (_world.GetBlock(bx, y + k, bz) is var id && PastureIds.HasStrand(id) && Gates.HoldsAnimals(id)) return true;
            return false;
        }
        // in zwei Schritten voraus, damit ein schmales Feld nicht übersprungen wird
        bool Ahead(double dx, double dz) => Strand(p.X + dx * reach, p.Z + dz * reach) || Strand(p.X + dx * (reach - 0.6), p.Z + dz * (reach - 0.6));
        bool x = wishX != 0 && Ahead(System.Math.Sign(wishX), 0), z = wishZ != 0 && Ahead(0, System.Math.Sign(wishZ));
        if (!x && !z) return;
        if (b.FleeTime <= 0 && _rng.NextDouble() < PastureRules.ProbesPerSecond * Dt) { m.ProbeUntil = Clock + 3; return; } // ob er noch beißt?
        if (x) wishX = 0;
        if (z) wishZ = 0;
        if (System.Math.Abs(wishX) + System.Math.Abs(wishZ) < 0.3) b.WanderTarget = null; // woandershin
    }

    /// <summary>Nach jedem Schritt: Stößt es an Stacheldraht oder Litze?</summary>
    private void FeelWire(ServerEntity e, CreatureBrain b, double wishX, double wishZ)
    {
        if (!e.Body.Blocked || e.Def is not { } def) return;
        var p = e.Body.Position;
        double reach = e.Body.HalfWidth + 0.06;
        int y = (int)System.Math.Floor(p.Y + 0.05);
        foreach (var (dx, dz) in new[] { (System.Math.Sign(wishX), 0), (0, System.Math.Sign(wishZ)) })
        {
            if (dx == 0 && dz == 0) continue;
            for (int side = -1; side <= 1; side++) // die Mitte und beide Schultern
            {
                double wide = side * (e.Body.HalfWidth - 0.05);
                int x = (int)System.Math.Floor(p.X + dx * reach + (dx == 0 ? wide : 0)), z = (int)System.Math.Floor(p.Z + dz * reach + (dz == 0 ? wide : 0));
                for (int at = y + 1; at >= y - 1; at--)
                {
                    ushort id = _world.GetBlock(x, at, z);
                    if (!PastureIds.IsWired(id) || !Gates.HoldsAnimals(id) || e.Body.Yields?.Invoke(x, at, z, id) == true) continue;
                    var contact = new Vec3d(x + 0.5, at + 0.6, z + 0.5);
                    if (PastureIds.WireOf(id) == WireKind.Barbed) { Scratch(e, def, b, contact, (dx, dz)); return; }
                    if (PastureIds.HasStrand(id)) { ShockOnStrand(e, def, b, contact, (dx, dz), VoltsAt(x, at, z)); return; }
                }
            }
        }
    }

    /// <summary>
    /// Ein Schlag vom Weidezaun: Er tut kurz weh, nimmt nie das letzte Leben, und das Tier läuft weg und merkt ihn sich. Ohne genug Spannung geschieht nichts, und es verlernt
    /// seine Scheu.
    /// </summary>
    private void ShockOnStrand(ServerEntity e, CreatureDef def, CreatureBrain b, Vec3d at, (int X, int Z) into, double volts)
    {
        var m = b.Beast;
        if (Clock < m.ShockedUntil) return;
        if (volts < PastureRules.HoldVolts)
        {
            m.ShockedUntil = Clock + PastureRules.ShockPause * 2;
            (m.Lesson, m.LessonDay) = (System.Math.Max(0, Knows(m) - PastureRules.LessonPerTouch), _calendar.TotalDays);
            return;
        }
        m.ShockedUntil = Clock + PastureRules.ShockPause;
        double strength = volts / PastureRules.FullVolts * (InRain(at.ToBlockPos()) ? PastureRules.WetShock : 1) * (e.Kind == EntityKind.Sheep ? PastureRules.Wool : 1);
        LightPain(e, (float)(PastureRules.ShockDamage * strength));
        EmitSound(Sound.FenceShock, at, (float)(0.6 + 0.4 * strength));
        b.Swing = 0;
        b.Stun = System.Math.Max(b.Stun, 0.2);
        e.Body.Velocity = new Vec3d(-into.X * (2.4 + 1.6 * strength), System.Math.Max(e.Body.Velocity.Y, 1.8), -into.Z * (2.4 + 1.6 * strength));
        BackOff(b, at, PastureRules.ShockFlees);
        if (def.Category == CreatureCategory.Monster) return; // Monster weichen zurück, lernen aber nichts daraus
        (m.Lesson, m.LessonDay) = (System.Math.Min(1, Knows(m) + PastureRules.LessonPerShock), _calendar.TotalDays);
        if (def.Category == CreatureCategory.Predator) LeavePrey(b, 15 + _rng.NextDouble() * 15);
    }

    /// <summary>Stacheldraht kratzt. Raubtiere lassen meist davon ab, und manchmal zwängt sich eines hindurch.</summary>
    private void Scratch(ServerEntity e, CreatureDef def, CreatureBrain b, Vec3d at, (int X, int Z) into)
    {
        var m = b.Beast;
        if (Clock < m.BarbedUntil) return;
        bool predator = def.Category == CreatureCategory.Predator || e.Kind == EntityKind.Dog;
        m.BarbedUntil = Clock + PastureRules.BarbPause;
        // Vieh zerschindet sich nicht von allein: Unter dem halben Leben streift es den Draht nur noch
        if (predator || def.Category == CreatureCategory.Monster || e.Health > def.Health / 2) LightPain(e, PastureRules.BarbDamage * (predator ? 1 : 0.5f));
        EmitSound(Sound.GateRattle, at, 0.35f, 1.5f);
        if (def.Category == CreatureCategory.Monster) return; // sie spüren es, drücken aber weiter
        if (predator && (PastureRollForTest ?? _rng.NextDouble()) < PastureRules.BarbThrough) { m.SqueezeUntil = Clock + PastureRules.BarbSqueeze; return; }
        e.Body.Velocity = new Vec3d(-into.X * 2, e.Body.Velocity.Y, -into.Z * 2);
        BackOff(b, at, predator ? 1.6 : 0.8);
        if (predator) LeavePrey(b, PastureRules.BarbLeast + _rng.NextDouble() * (PastureRules.BarbMost - PastureRules.BarbLeast));
    }

    private void LightPain(ServerEntity e, float amount)
    {
        amount = System.Math.Min(amount, e.Health - PastureRules.LeaveHealth);
        if (amount <= 0) return;
        e.Health -= amount;
        TellHurt(e);
    }

    private static void BackOff(CreatureBrain b, Vec3d from, double seconds)
    {
        (b.FleeTime, b.FleeFrom) = (System.Math.Max(b.FleeTime, seconds), from);
        b.WanderTarget = null;
    }

    /// <summary>Lässt von seiner Beute ab, auch von einem Menschen hinter dem Zaun.</summary>
    private void LeavePrey(CreatureBrain b, double seconds)
    {
        var m = b.Beast;
        if (b.TargetPlayer is { } person) (m.Left, m.LeaveUntil) = (person, Clock + seconds);
        (m.Prey, m.RushSince, m.NoHuntUntil) = (-1, 0, System.Math.Max(m.NoHuntUntil, Clock + seconds));
        (b.TargetPlayer, b.TargetDistance) = (null, double.PositiveInfinity);
    }

    /// <summary>Lockt Beute dieses Raubtier auch hinter diesem Zaun? Durch Draht sieht es sie; wer den Schlag kennt, versucht es nicht mehr.</summary>
    private bool Tempts(ServerEntity hunter, ushort id) =>
        PastureRules.IsSparse(id) && !(PastureIds.HasStrand(id) && hunter.Brain is { } b && Knows(b.Beast) >= PastureRules.Respect);

    // ---------------- Menschen ----------------

    /// <summary>
    /// Berührt ein Spieler Stacheldraht oder eine Litze unter Strom, tut das kurz weh: höchstens ein halber Punkt, nie der letzte, und erst wieder, wenn er
    /// losgelassen hat oder daran entlangstreift.
    /// </summary>
    private void TouchWire(PlayerSession s)
    {
        if (s.Dead || Untouchable(s) || s.Boat is not null || WireAt(s) is not var (at, id))
        {
            if (_wireTouch.TryGetValue(s, out var was) && was.Touching) _wireTouch[s] = was with { Touching = false };
            else if (was.Until < Clock) _wireTouch.Remove(s);
            return;
        }
        var before = _wireTouch.GetValueOrDefault(s);
        bool again = before.Touching && (s.Position - before.At).Length < 0.35;
        if (again || Clock < before.Until) { if (!before.Touching) _wireTouch[s] = (s.Position, before.Until, true); return; }
        _wireTouch[s] = (s.Position, Clock + PastureRules.PlayerPause, true);
        bool strand = PastureIds.HasStrand(id);
        double strength = strand ? System.Math.Min(1, VoltsAt(at.X, at.Y, at.Z) / PastureRules.FullVolts) : 1;
        float pain = System.Math.Min(PastureRules.PlayerDamage * (float)strength, s.Vitals.Health - PastureRules.PlayerDamage); // nie das letzte Leben
        if (pain > 0) HurtPlayer(s, pain, strand ? DamageCause.ElectricFence : DamageCause.Barbs);
        if (!strand) return;
        EmitSound(Sound.FenceShock, at.Center, (float)(0.6 + 0.4 * strength));
        double dx = s.Position.X - at.Center.X, dz = s.Position.Z - at.Center.Z, far = System.Math.Max(0.05, System.Math.Sqrt(dx * dx + dz * dz));
        s.Conn.Send(new KnockbackMsg(new Vec3d(dx / far * 2.2, 1.6, dz / far * 2.2)));
    }

    /// <summary>Der Draht, an den ein Spieler stößt: Stacheldraht, oder Litze mit Strom.</summary>
    private (BlockPos At, ushort Id)? WireAt(PlayerSession s)
    {
        const double half = Physics.PlayerBody.HalfWidth + 0.07;
        var f = s.Position;
        int y0 = (int)System.Math.Floor(f.Y + 0.02), y1 = (int)System.Math.Floor(f.Y + Physics.PlayerBody.Height * 0.8);
        for (int y = y0; y <= y1; y++)
        for (int z = (int)System.Math.Floor(f.Z - half), z1 = (int)System.Math.Floor(f.Z + half); z <= z1; z++)
        for (int x = (int)System.Math.Floor(f.X - half), x1 = (int)System.Math.Floor(f.X + half); x <= x1; x++)
        {
            ushort id = _world.GetBlock(x, y, z);
            if (!PastureIds.IsWired(id) || !Gates.HoldsAnimals(id)) continue;
            bool strand = PastureIds.HasStrand(id);
            if (!strand && PastureIds.WireOf(id) != WireKind.Barbed || strand && VoltsAt(x, y, z) <= 0.5) continue;
            var at = new BlockPos(x, y, z);
            foreach (var box in PastureIds.IsGate(id) ? Gates.SolidBoxes(id) : Fences.Boxes(_world, at, id))
                if (Gates.Touches(box, x, y, z, f.X - half, f.Y, f.Z - half, f.X + half, f.Y + Physics.PlayerBody.Height, f.Z + half)) return (at, id);
        }
        return null;
    }

    // ---------------- Bedienen ----------------

    /// <summary>Gerät: Rechtsklick liest die Spannung ab, mit Umschalt schaltet er es aus und ein. Warnschild in der Hand: an die Litze hängen.</summary>
    internal bool UsePasture(int player, BlockPos pos, ushort block, bool sneak)
    {
        bool sign = PastureIds.IsFence(block) && PastureIds.HasStrand(block);
        if (!sign && !PastureIds.IsDevice(block) || PlayerById(player) is not { } s) return false;
        if (s.Dead || !InReach(s, pos)) return true;
        if (sign)
        {
            if (PastureIds.IsSigned(block) || s.Inventory.SelectedStack.Id != PastureIds.Sign) return false;
            if (!MayHandle(s, pos.Center, ClaimRight.All)) return true;
            s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
            SetElectricBlock(pos, block, PastureIds.WithSign(block, true));
            EmitPut(PastureIds.Sign, pos.Center);
            return true;
        }
        if (sneak)
        {
            if (!MayHandle(s, pos.Center, ClaimRight.All)) return true;
            bool off = _pastureOff.Add(pos);
            if (!off) _pastureOff.Remove(pos);
            EmitSound(Sound.SwitchClick, pos.Center, 1, off ? 0.92f : 1.05f);
            if (off) SetElectricBlock(pos, block, Modern.With(block, false));
            Reply(s, off ? "Weidezaungerät ausgeschaltet." : "Weidezaungerät eingeschaltet.");
            return true;
        }
        Reply(s, PastureText(pos, block));
        return true;
    }

    /// <summary>Was das Gerät anzeigt: Spannung, Länge und Bewuchs, sonst, warum es ruht.</summary>
    private string PastureText(BlockPos pos, ushort id)
    {
        string store = PastureIds.IsSolar(id) ? $" Akku {_pastureCharge.GetValueOrDefault(pos, NewSolarCharge) * 100:0} %." : "";
        if (_pastureOff.Contains(pos)) return $"Ausgeschaltet.{store}";
        if (!Modern.IsOn(id)) return PastureIds.IsSolar(id) ? "Der Akku ist leer, das Gerät wartet auf Sonne." : "Kein Strom: Die Litze ist nur eine Schnur.";
        return _pastures.TryGetValue(pos, out var line) ? PastureRules.Report(line.Volts, line.Cells.Count, line.Grown, line.Wet, store) : $"Misst noch.{store}";
    }

    /// <summary>Abgebaut: Ladung und Schalter gehören zu diesem Gerät.</summary>
    private void PastureRemoved(BlockPos pos)
    {
        _pastures.Remove(pos);
        _pastureOff.Remove(pos);
        _pastureCharge.Remove(pos);
    }

    // ---------------- Spielstand ----------------

    internal JsonNode? SavePasture()
    {
        if (_pastureOff.Count == 0 && _pastureCharge.Count == 0) return null;
        return new JsonObject
        {
            ["off"] = new JsonArray([.. _pastureOff.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z))]),
            ["charge"] = new JsonArray([.. _pastureCharge.Select(c => (JsonNode)new JsonArray(c.Key.X, c.Key.Y, c.Key.Z, System.Math.Round(c.Value, 4)))]),
        };
    }

    internal void LoadPasture(JsonElement data)
    {
        static BlockPos At(JsonElement e) => new(e[0].GetInt32(), e[1].GetInt32(), e[2].GetInt32());
        if (data.TryGetProperty("off", out var off)) foreach (var e in off.EnumerateArray()) _pastureOff.Add(At(e));
        if (data.TryGetProperty("charge", out var charge)) foreach (var e in charge.EnumerateArray()) _pastureCharge[At(e)] = e[3].GetDouble();
    }

    // ---------------- Für Tests und Proben ----------------

    /// <summary>Fester Wurf (0 bis 1), ob sich ein Raubtier durch den Stacheldraht zwängt.</summary>
    public double? PastureRollForTest { get; set; }

    /// <summary>Was ein Gerät zuletzt gemessen hat, oder null.</summary>
    public (double Volts, int Fields, int Grown, bool Wet)? PastureForTest(BlockPos device)
    {
        (double, int, int, bool)? result = null;
        RunOnTick(() => { MeasurePastures(); if (_pastures.TryGetValue(device, out var l)) result = (l.Volts, l.Cells.Count, l.Grown, l.Wet); });
        return result;
    }

    /// <summary>Was ein Tier über die Litze weiß (0 bis 1); mit <paramref name="set"/> weiß es danach so viel.</summary>
    public double LessonForTest(int entityId, double? set = null)
    {
        double lesson = 0;
        RunOnTick(() =>
        {
            if (_entities.Get(entityId)?.Brain?.Beast is not { } m) return;
            if (set is { } to) (m.Lesson, m.LessonDay) = (to, _calendar.TotalDays);
            lesson = Knows(m);
        });
        return lesson;
    }

    /// <summary>Ladung eines Solargeräts (0 bis 1); mit <paramref name="set"/> hat es danach so viel.</summary>
    public double SolarChargeForTest(BlockPos device, double? set = null)
    {
        double charge = 0;
        RunOnTick(() => charge = set is { } to ? _pastureCharge[device] = to : _pastureCharge.GetValueOrDefault(device, NewSolarCharge));
        return charge;
    }
}
