using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Moderne, Gruppe „Chips und Sonne“ (<see cref="Chips"/>): Löten von Hand am Lötplatz, der Lötautomat und die Solarzelle. Aufgerufen wird
/// alles aus GameServer.Modern.cs. Der Umspanner gehört zum Netz (<see cref="PowerGrid"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah. Kommt für jeden Block dran, also zuerst prüfen, ob er oder das Ding in der Hand gemeint ist.</summary>
    private bool UseChips(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (Chips.IsSnowed(id)) // mit der Hand abwischen
        {
            SetElectricBlock(pos, id, Chips.WithSnow(id, false));
            EmitSound(Sound.StepSnow, pos.Center);
            return true;
        }
        if (!Chips.IsTable(id) || ContainerAt(pos) is not { Kind: ContainerKind.SolderTable } c) return false;
        UseSolderTable(s, c, sneak);
        if (OnTable(c) && HasElectricity(pos)) SetElectricBlock(pos, _world.GetBlock(pos), Modern.With(_world.GetBlock(pos), true)); // gleich, nicht erst in der nächsten Runde
        ShowSolder(c);
        return true;
    }

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceChips(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal) => false;

    /// <summary>Der Block steht; weitere Teile dazusetzen.</summary>
    private void ChipsPlaced(PlayerSession s, BlockPos pos, ushort id) { }

    /// <summary>Der Block ist weg; was dazugehörte, mitnehmen.</summary>
    private void ChipsRemoved(BlockPos pos, ushort removed) { }

    /// <summary>In jedem Takt.</summary>
    private void TickChips()
    {
        TickIrons();
        if (_tickCount % DisplayEveryTicks == 0) ShowSolders();
        if (_workTick % TicksPerSecond == 0) TickPanels();
    }

    /// <summary>So viele Watt will das Gerät (<see cref="ElectricPart.Device"/>) oder gibt der Erzeuger (<see cref="ElectricPart.Solar"/>).</summary>
    private double ChipsWatts(BlockPos p, ushort id)
    {
        if (Chips.IsSolar(id)) return SolarWatts(p, id);
        if (ContainerAt(p) is not { } c) return 0;
        if (Chips.IsTable(id)) return OnTable(c) ? Chips.SolderTableWatts : 0;
        return Chips.IsRobot(id) && RobotNeeds(c) is null ? Chips.SolderRobotWatts : 0;
    }

    /// <summary>Das Gerät bekommt seinen Strom, zweimal je Sekunde.</summary>
    private void ServeChips(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (Chips.IsRobot(id)) ServeRobot(p, id, share, dt);
        else SetElectricBlock(p, id, Chips.WithIron(Modern.With(id, share.Enough), _ironOut.ContainsKey(p)));
    }

    /// <summary>Erste Zeile im Fenster; null nimmt die gewöhnliche („Braucht 60 W“).</summary>
    private string? ChipsText(BlockPos p, ushort id, GridShare g) => Chips.IsRobot(id) ? RobotText(p, g) : null;

    // ---------------- Lötplatz ----------------

    /// <summary>So lange (Takte) behält man den Lötkolben nach dem letzten Druck in der Hand.</summary>
    private const int IronTicks = 4 * TicksPerSecond;

    /// <summary>Wo der Lötkolben eines Lötplatzes gerade ist und bis zu welchem Takt.</summary>
    private readonly Dictionary<BlockPos, (int Spot, long Until)> _ironOut = new();

    /// <summary>Wer den Lötkolben gerade aufdrückt: wo und seit welchem Takt.</summary>
    private readonly Dictionary<int, (BlockPos Table, int Spot, long Since)> _pressing = new();

    /// <summary>Liegt eine Platine mit allen Chips darauf, an der noch etwas zu löten ist?</summary>
    private static bool OnTable(BlockContainer c) =>
        c.Slots[Soldering.BoardSlot].Id == ItemIds.CircuitBoard && c.Slots[Soldering.ChipSlot].Count >= Soldering.ChipsPerBoard;

    private static int SolderPoints(BlockContainer c) => c.Setting + c.Slots[Soldering.TinSlot].Count * Soldering.PointsOf(c.Slots[Soldering.TinSlot].Id);

    /// <summary>Zinn verbrauchen; der angebrochene Barren steht in <see cref="BlockContainer.Setting"/>.</summary>
    private static bool TakePoints(BlockContainer c, int points)
    {
        if (SolderPoints(c) < points) return false;
        while (c.Setting < points)
        {
            c.Setting += Soldering.PointsOf(c.Slots[Soldering.TinSlot].Id); // vor dem Wegnehmen: danach kann das Feld leer sein
            c.Slots[Soldering.TinSlot] = c.Slots[Soldering.TinSlot].WithCount(c.Slots[Soldering.TinSlot].Count - 1);
        }
        c.Setting -= points;
        return true;
    }

    /// <summary>
    /// Rechtsklick auf den Lötplatz: Platine, Chips und Zinn aus der Hand auflegen, die fertige Steuerplatine abnehmen. Mit leerer Hand
    /// kommt eine Platine zurück, an der noch nichts gelötet ist, mit Umschalt alles (gesetztes Zinn ist dann verloren).
    /// </summary>
    private void UseSolderTable(PlayerSession s, BlockContainer c, bool sneak)
    {
        var above = c.Pos.Center + new Vec3d(0, 0.6, 0);
        var held = s.Inventory.SelectedStack;
        void Lay(int slot)
        {
            c.Slots[slot] = held.WithCount(c.Slots[slot].Count + 1);
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - 1));
            SendInventory(s);
            EmitPut(held.Id, above);
        }
        void TakeOff(params int[] slots)
        {
            ushort last = 0;
            foreach (int slot in slots)
            {
                if (c.Slots[slot].IsEmpty) continue;
                last = c.Slots[slot].Id;
                GiveOrDrop(s, c.Slots[slot], above);
                c.Slots[slot] = ItemStack.Empty;
            }
            if (last != 0) EmitPut(last, above, taken: true);
        }
        ref var board = ref c.Slots[Soldering.BoardSlot];
        if (sneak && held.IsEmpty)
        {
            c.Solder = null;
            TakeOff(Soldering.BoardSlot, Soldering.ChipSlot, Soldering.TinSlot);
        }
        else if (board.Id == ItemIds.ControlBoard)
        {
            TakeOff(Soldering.BoardSlot);
            held = s.Inventory.SelectedStack;
            if (held.Id == ItemIds.CircuitBoard) Lay(Soldering.BoardSlot); // gleich die nächste
        }
        else if (held.Id == ItemIds.CircuitBoard)
        {
            if (board.IsEmpty) Lay(Soldering.BoardSlot);
        }
        else if (held.Id == ItemIds.Chip)
        {
            if (board.IsEmpty) SmithHint(s, "Hier liegt keine Platine.");
            else if (c.Slots[Soldering.ChipSlot].Count < Soldering.ChipsPerBoard) Lay(Soldering.ChipSlot);
        }
        else if (Soldering.Fits(Soldering.TinSlot, held.Id))
        {
            if (c.Slots[Soldering.TinSlot] is { IsEmpty: false } on && on.Id != held.Id) SmithHint(s, "Auf der Rolle ist schon anderes Lot.");
            else if (c.Slots[Soldering.TinSlot].Count < ItemRegistry.MaxStack(held.Id)) Lay(Soldering.TinSlot);
        }
        else if (held.IsEmpty && !board.IsEmpty && c.Solder is null or { IsNew: true }) TakeOff(Soldering.BoardSlot, Soldering.ChipSlot);
    }

    private void HandleSolder(PlayerSession s, SolderMsg m)
    {
        if (!m.Down)
        {
            _pressing.Remove(s.Id);
            return;
        }
        ushort id = _world.GetBlock(m.Pos);
        if (s.Dead || !InReach(s, m.Pos) || !Soldering.OnBoard(m.Spot) || !Chips.IsTable(id) || ContainerAt(m.Pos) is not { } c) return;
        if (c.Slots[Soldering.BoardSlot].Id != ItemIds.CircuitBoard) return;
        if (!OnTable(c)) { SmithHint(s, "Es fehlen noch Chips."); return; }
        if (!HasElectricity(m.Pos)) { SmithHint(s, "Der Lötkolben ist kalt: kein Strom."); return; }
        var job = c.Solder ??= new SolderJob();
        int cost = job.Look(m.Spot) switch { SolderTouch.Joint => Soldering.PointsPerJoint, SolderTouch.Blob => Soldering.PointsPerBlob, _ => 0 };
        if (cost > 0 && !TakePoints(c, cost)) { SmithHint(s, "Kein Zinn mehr."); return; }
        var done = job.Touch(m.Spot);
        _ironOut[m.Pos] = (m.Spot, _tickCount + IronTicks);
        if (!Chips.IronOut(id)) SetElectricBlock(m.Pos, id, Chips.WithIron(id, true));
        if (done == SolderTouch.Joint) _pressing[s.Id] = (m.Pos, m.Spot, _tickCount);
        else _pressing.Remove(s.Id);
        SolderSound(m.Pos, done);
        if (job.Ready)
        {
            c.Slots[Soldering.BoardSlot] = new ItemStack(ItemIds.ControlBoard, 1);
            c.Slots[Soldering.ChipSlot] = ItemStack.Empty;
            c.Solder = null;
            CountMade(s, c.Slots[Soldering.BoardSlot]); // GameServer.Record.cs
            _pressing.Remove(s.Id);
            EmitSound(Sound.SwitchClick, m.Pos.Center, 1, 1.2f);
        }
        ShowSolder(c);
    }

    private void SolderSound(BlockPos at, SolderTouch done, float gain = 1)
    {
        if (done == SolderTouch.None) return;
        float pitch = done switch { SolderTouch.Joint => 1 + (float)_rng.NextDouble() * 0.15f, SolderTouch.Blob => 0.8f, _ => 1.25f };
        EmitSound(Sound.Solder, at.Center + new Vec3d(0, 0.25, 0), gain, pitch);
    }

    /// <summary>Wer zu lange auf derselben Stelle bleibt, macht aus dem Punkt einen Klecks; ungenutzt kommt der Lötkolben zurück in den Ständer.</summary>
    private void TickIrons()
    {
        if (_pressing.Count > 0)
            foreach (var (who, p) in _pressing.ToList())
            {
                if (!_players.ContainsKey(who) || !_containers.TryGetValue(p.Table, out var c) || c.Solder is not { } job)
                {
                    _pressing.Remove(who);
                    continue;
                }
                if (_ironOut.ContainsKey(p.Table)) _ironOut[p.Table] = (p.Spot, _tickCount + IronTicks);
                if (_tickCount - p.Since < Soldering.HoldSeconds * TicksPerSecond) continue;
                _pressing.Remove(who);
                SolderSound(p.Table, job.Burn(p.Spot));
                ShowSolder(c);
            }
        if (_ironOut.Count == 0) return;
        foreach (var (pos, iron) in _ironOut.ToList())
        {
            if (_tickCount < iron.Until) continue;
            _ironOut.Remove(pos);
            ushort id = _world.GetBlock(pos);
            if (Chips.IronOut(id)) SetElectricBlock(pos, id, Chips.WithIron(id, false));
            if (_containers.TryGetValue(pos, out var c)) ShowSolder(c);
        }
    }

    // ---------------- Lötautomat ----------------

    /// <summary>Was dem Lötautomaten zum Arbeiten fehlt, null, wenn er kann.</summary>
    private static string? RobotNeeds(BlockContainer c)
    {
        var (board, chips, ready) = (c.Slots[Soldering.BoardSlot], c.Slots[Soldering.ChipSlot], c.Slots[Soldering.OutSlot]);
        if (c.Setting == 0 && c.IsEmpty) return "Leer";
        if (!ready.IsEmpty && ready.Count >= ItemRegistry.MaxStack(ready.Id)) return "Wartet: kein Platz für das Fertige";
        if (board.IsEmpty) return "Wartet: keine Platine";
        if (chips.Count < Soldering.ChipsPerBoard) return $"Wartet: {chips.Count} von {Soldering.ChipsPerBoard} Chips";
        return SolderPoints(c) < Soldering.PointsPerBoard ? "Wartet: zu wenig Zinn" : null;
    }

    /// <summary>Der Automat lötet so schnell, wie Strom da ist; verbraucht wird, wenn die Platine fertig ist.</summary>
    private void ServeRobot(BlockPos p, ushort id, GridShare share, double dt)
    {
        bool works = share.Want > 0 && share.Got > 0;
        SetElectric(p, id, works);
        if (ContainerAt(p) is not { } c) return;
        if (RobotNeeds(c) is not null)
        {
            if (c.Progress == 0) return;
            c.Progress = 0;
        }
        else if (works)
        {
            int before = RobotJoints(c);
            c.Progress += dt * share.Ratio / Chips.RobotSeconds;
            if (c.Progress >= 1)
            {
                c.Progress = 0;
                TakePoints(c, Soldering.PointsPerBoard);
                foreach (var (slot, n) in ((int, int)[])[(Soldering.BoardSlot, 1), (Soldering.ChipSlot, Soldering.ChipsPerBoard)])
                    c.Slots[slot] = c.Slots[slot].WithCount(c.Slots[slot].Count - n);
                c.Slots[Soldering.OutSlot] = new ItemStack(ItemIds.ControlBoard, c.Slots[Soldering.OutSlot].Count + 1);
            }
            else if (RobotJoints(c) != before) SolderSound(p, SolderTouch.Joint, 0.3f);
        }
        else return;
        UpdateViewers(c);
        ShowSolder(c);
    }

    private static int RobotJoints(BlockContainer c) => (int)(c.Progress * Soldering.Pads.Length);

    private string RobotText(BlockPos p, GridShare g)
    {
        if (!_containers.TryGetValue(p, out var c)) return "Leer";
        if (RobotNeeds(c) is { } needs) return needs;
        return g.Want <= 0 ? "Bereit" : g.Enough ? $"Lötet, braucht {Watts(g.Want)}"
            : g.Got > 0 ? $"Lötet langsam: zu wenig Strom, {Watts(g.Got)} von {Watts(g.Want)}" : "Lötet nicht: kein Strom";
    }

    // ---------------- Umspanner ----------------

    /// <summary>Umspanner, an deren Leitung am anderen Ende auch einer steht: jetzt und im Durchgang davor.</summary>
    private HashSet<BlockPos> _highNow = new(), _highBefore = new();

    private void NoteTransformers(IReadOnlyList<BlockPos> net, HighLine? high)
    {
        foreach (var p in net)
        {
            if (Electrics.PartOf(_world.GetBlock(p)) != ElectricPart.Transformer) continue;
            if (high?.Has(p) == true) _highNow.Add(p);
            else _highBefore.Add(p); // auch einer, der so aus dem Spielstand kommt, geht aus
        }
    }

    /// <summary>Nach allen Netzen: das Meldeglas der Umspanner. Wer in keinem Netz mehr vorkam, geht aus.</summary>
    private void ShowTransformers()
    {
        foreach (var p in _highNow.Concat(_highBefore.Except(_highNow)))
            if (Loaded(p) && _world.GetBlock(p) is var id && Electrics.PartOf(id) == ElectricPart.Transformer) SetElectric(p, id, _highNow.Contains(p));
        (_highNow, _highBefore) = (_highBefore, _highNow);
        _highNow.Clear();
    }

    // ---------------- Was darauf zu sehen ist ----------------

    private readonly Dictionary<BlockPos, SolderView> _solderShown = new();

    private SolderView? SolderViewOf(BlockContainer c)
    {
        ushort id = _world.GetBlock(c.Pos);
        if (Chips.IsTable(id) && c.Kind == ContainerKind.SolderTable)
        {
            var v = new SolderView(c.Slots[Soldering.BoardSlot].Id, c.Slots[Soldering.ChipSlot].Count, System.Math.Min(SolderPoints(c), short.MaxValue), false,
                _ironOut.TryGetValue(c.Pos, out var iron) ? iron.Spot : -1, SolderJob.Unpack(c.Solder?.Pack()));
            return v.Board == 0 && v.Points == 0 && v.Spot < 0 ? null : v;
        }
        if (!Chips.IsRobot(id) || c.Kind != ContainerKind.SolderRobot) return null;
        bool can = RobotNeeds(c) is null;
        var (board, ready) = (c.Slots[Soldering.BoardSlot], c.Slots[Soldering.OutSlot]);
        if (!board.IsEmpty)
            return new SolderView(ItemIds.CircuitBoard, System.Math.Min(Soldering.ChipsPerBoard, c.Slots[Soldering.ChipSlot].Count), 0, can && Modern.IsOn(id), -1,
                SolderJob.Unpack([can ? (1 << RobotJoints(c)) - 1 : 0]));
        return ready.IsEmpty ? null : new SolderView(ItemIds.ControlBoard, Soldering.ChipsPerBoard, 0, false, -1, new SolderJob());
    }

    /// <summary>Lötplatz oder Lötautomat allen zeigen, wenn sich seit der letzten Meldung etwas geändert hat.</summary>
    private void ShowSolder(BlockContainer c)
    {
        if (_catchingUp) return; // das holt ShowSolders nach
        var now = SolderViewOf(c);
        bool had = _solderShown.TryGetValue(c.Pos, out var old);
        if (now is null && !had || had && now is not null && now.Same(old!)) return;
        if (now is null) _solderShown.Remove(c.Pos);
        else _solderShown[c.Pos] = now;
        SendToAll(SolderStateMsg.Of(c.Pos, now));
    }

    private void ShowSolders()
    {
        foreach (var (pos, c) in _containers)
            if (c.Kind is ContainerKind.SolderTable or ContainerKind.SolderRobot && _world.HasChunk(pos.Chunk)) ShowSolder(c);
        if (_solderShown.Count == 0) return;
        foreach (var pos in _solderShown.Keys.Where(p => !_containers.ContainsKey(p)).ToList())
        {
            _solderShown.Remove(pos);
            _ironOut.Remove(pos);
            SendToAll(SolderStateMsg.Of(pos, null));
        }
    }

    // ---------------- Solarzelle ----------------

    private double SolarWatts(BlockPos p, ushort id)
    {
        if (Chips.IsSnowed(id) || _calendar.SunElevation <= 0) return 0;
        var w = WeatherAt(p.X, p.Y, p.Z);
        return Chips.SolarWatts(_calendar.SunElevation, Chips.Dimmed(w), w.Precipitation, false, Weather.UnderSky(_world, p.X, p.Y, p.Z));
    }

    /// <summary>Für Tests: fester Wurf (0 bis 1) statt Zufall für den Schnee auf Solarzellen. Bei 0 geschieht sofort, was geschehen kann.</summary>
    public double? PanelRollForTest { get; set; }

    /// <summary>Einmal je Sekunde: Bei Schneefall schneien freie Platten zu, bei Tauwetter werden sie wieder frei (<see cref="Chips.SnowChance"/>).</summary>
    private void TickPanels()
    {
        foreach (var p in _active.ToList())
        {
            ushort id = _world.GetBlock(p);
            if (!Chips.IsSolar(id)) continue;
            bool snowed = Chips.IsSnowed(id);
            double chance = Chips.SnowChance(snowed, WeatherAt(p.X, p.Y, p.Z), AirTemperature(p.X, p.Y, p.Z), Weather.UnderSky(_world, p.X, p.Y, p.Z));
            if ((PanelRollForTest ?? _rng.NextDouble()) >= chance) continue;
            SetElectricBlock(p, id, Chips.WithSnow(id, !snowed));
        }
    }
}
