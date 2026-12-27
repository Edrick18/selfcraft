using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Handbohrer (<see cref="Prospecting"/>): aufstellen, Bohrkopf und Stangen einsetzen, drehen, den Kern mitnehmen und ansehen. Durchbohrt wird
/// nichts, die Welt bleibt, wie sie ist; der Kern merkt sich je Tiefe den Block, der dort in diesem Augenblick liegt. Wie es um einen Bohrer
/// steht, weiß nur der Server; er meldet es allen (<see cref="DrillStateMsg"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So lange (Takte) dreht der Griff nach der letzten Meldung weiter.</summary>
    private static readonly int DrillHoldTicks = (int)System.Math.Ceiling(PowerNet.HandPingSeconds * 2 * TicksPerSecond);

    /// <summary>Alle so viele Takte knirscht es beim Drehen, und so oft wird nach Bohrern gesehen, deren Block fehlt.</summary>
    private const int DrillSoundTicks = 11, DrillCheckTicks = 2 * TicksPerSecond;

    private sealed class Drill
    {
        /// <summary>Der untere Block.</summary>
        public required BlockPos Pos { get; init; }
        public ItemStack Bit { get; set; }
        public int Rods { get; set; }
        public List<ushort> Layers { get; } = [];

        /// <summary>Wie weit es durch den nächsten Block ist (0 bis 1).</summary>
        public double Progress { get; set; }

        /// <summary>Zählt mit jedem mitgenommenen Kern weiter.</summary>
        public int Hole { get; set; } = 1;

        /// <summary>Unten ist Grundfels.</summary>
        public bool Stuck { get; set; }

        /// <summary>So lang war der Kern, als seine Probe zuletzt gemeldet wurde, und an wen.</summary>
        public int Reported { get; set; }
        public int ReportedTo { get; set; }

        /// <summary>Wer dreht und bis zu welchem Takt; einer genügt, zwei drehen nicht schneller.</summary>
        public int Driver { get; set; }
        public long Until { get; set; }

        /// <summary>Tempo im Block, der gerade dran ist (Anteil je Sekunde), 0 im Stillstand.</summary>
        public double Speed { get; set; }
        public bool Changed { get; set; } = true;

        public int Reach => Prospecting.ReachWith(Bit.IsEmpty ? (ushort)0 : Bit.Id, Rods);
        public DrillCore Core => new(Pos.X, Pos.Y - 1, Pos.Z, [.. Layers]);
        public DrillView View => new(Bit.IsEmpty ? (ushort)0 : Bit.Id, (byte)Rods, Hole, [.. Layers], (float)Progress, (float)Speed, Stuck);
    }

    private readonly Dictionary<BlockPos, Drill> _drills = new();

    /// <summary>Mitgenommene Kerne nach der Nummer, die der Gegenstand trägt.</summary>
    private readonly Dictionary<int, DrillCore> _cores = new();
    private bool _drillsDirty;

    /// <summary>Der Bohrer mit diesem unteren Block; steht dort einer, von dem noch nichts bekannt ist, fängt er leer an.</summary>
    private Drill DrillAt(BlockPos foot)
    {
        if (!_drills.TryGetValue(foot, out var d)) _drills[foot] = d = new Drill { Pos = foot };
        return d;
    }

    private void DrillTouched(Drill d) => d.Changed = _drillsDirty = true;

    // ---------------- Aufstellen und Abbauen ----------------

    private bool PlaceDrill(BlockPos pos, ushort item, int look, ref ushort? id, ref string refusal)
    {
        if (!Prospecting.IsDrill(item)) return false;
        var top = pos.Offset(0, 1, 0);
        if (!WorldConstants.IsInsideHeight(top.Y) || !_world.HasChunk(top.Chunk) || !BlockRegistry.Get(_world.GetBlock(top)).Replaceable
            || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, top)))
        {
            refusal = $"Der {BlockRegistry.Get(BlockIds.CoreDrill).Name} braucht zwei freie Blöcke übereinander.";
            id = null;
        }
        else id = Facings.Make(BlockIds.CoreDrill, look);
        return true;
    }

    private void DrillPlaced(BlockPos pos, ushort id)
    {
        if (!Prospecting.IsDrill(id) || Prospecting.IsDrillTop(id)) return;
        var top = pos.Offset(0, 1, 0);
        ushort upper = (ushort)(BlockIds.CoreDrillTop + Modern.FacingOf(id));
        _world.SetByPlayer(top, upper);
        BroadcastBlock(top, upper);
        DrillTouched(DrillAt(pos));
    }

    /// <summary>Eine Hälfte ist weg: Die andere geht mit (ohne eigenen Fund), und was darin steckte, fällt heraus.</summary>
    private void DrillRemoved(BlockPos pos, ushort removed)
    {
        if (!Prospecting.IsDrill(removed)) return;
        bool wasTop = Prospecting.IsDrillTop(removed);
        var other = pos.Offset(0, wasTop ? -1 : 1, 0);
        ushort id = _world.GetBlock(other);
        if (Prospecting.IsDrill(id) && Prospecting.IsDrillTop(id) != wasTop)
        {
            _world.SetByPlayer(other, BlockIds.Air);
            BroadcastBlock(other, BlockIds.Air);
        }
        DropDrill(Prospecting.DrillFoot(pos, removed));
    }

    /// <summary>Bohrkopf, Stangen und Kern fallen zu Boden, der Bohrer ist vergessen.</summary>
    private void DropDrill(BlockPos foot)
    {
        if (!_drills.Remove(foot, out var d)) return;
        if (!d.Bit.IsEmpty) DropFromBlock(foot, d.Bit);
        if (d.Rods > 0) DropFromBlock(foot, new ItemStack(ItemIds.DrillRod, d.Rods));
        if (d.Layers.Count > 0) DropFromBlock(foot, PackCore(d.Core));
        _drillsDirty = true;
        SendToAll(new DrillStateMsg(foot, null));
    }

    // ---------------- Einsetzen und Drehen ----------------

    /// <summary>Rechtsklick: Bohrkopf oder Verlängerungsstange aus der Hand kommen hinein, ein alter Kopf dafür heraus.</summary>
    private bool UseDrill(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!Prospecting.IsDrill(id)) return false;
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty) return true;
        var foot = Prospecting.DrillFoot(pos, id);
        var above = foot.Center + new Vec3d(0, 0.8, 0);
        if (Prospecting.BitOf(held.Id) is not null)
        {
            var d = DrillAt(foot);
            var old = d.Bit;
            d.Bit = held.WithCount(1);
            s.Inventory.Take(s.Inventory.Selected, 1);
            if (!old.IsEmpty) GiveOrDrop(s, old, above, send: false);
            DrillTouched(d);
        }
        else if (held.Id == ItemIds.DrillRod)
        {
            var d = DrillAt(foot);
            if (d.Rods >= Prospecting.MaxRods)
            {
                SmithHint(s, $"Mehr als {Prospecting.MaxRods} Verlängerungsstangen passen nicht daran.");
                return true;
            }
            d.Rods++;
            s.Inventory.Take(s.Inventory.Selected, 1);
            DrillTouched(d);
        }
        else return true;
        SendInventory(s);
        EmitSound(Sound.StepMetal, above, 0.9f, 1.2f);
        return true;
    }

    /// <summary>Warum es hier nicht weitergeht, oder null.</summary>
    private static string? DrillRefusal(Drill d)
    {
        if (d.Bit.IsEmpty) return "Im Handbohrer steckt kein Bohrkopf.";
        if (d.Stuck) return "Tiefer geht es nicht, unten ist Grundfels.";
        int n = d.Layers.Count;
        if (n < d.Reach) return null;
        if (n >= Prospecting.MaxDrillReach) return $"Tiefer als {Prospecting.MaxDrillReach} Blöcke kommt kein Handbohrer.";
        return Prospecting.BitOf(d.Bit.Id)!.Reach <= n ? $"Tiefer kommt dieser Bohrkopf nicht. Das schafft nur der {ItemRegistry.Get(ItemIds.SteelDrillBit).Name}."
            : $"Tiefer geht es nur mit einer {ItemRegistry.Get(ItemIds.DrillRod).Name}.";
    }

    private void HandleDrillTurn(PlayerSession s, DrillTurnMsg m)
    {
        if (!WorldConstants.IsInsideHeight(m.Pos.Y)) return;
        ushort id = _world.GetBlock(m.Pos);
        if (!Prospecting.IsDrill(id)) return;
        var foot = Prospecting.DrillFoot(m.Pos, id);
        if (!m.On)
        {
            if (_drills.TryGetValue(foot, out var mine) && mine.Driver == s.Id) mine.Until = 0; // TickDrills hält ihn an
            return;
        }
        if (s.Dead || !InReach(s, m.Pos)) return;
        var d = DrillAt(foot);
        if (d.Driver != s.Id && d.Until > _tickCount) return; // hier dreht schon jemand
        if (DrillRefusal(d) is { } why)
        {
            if (m.Start) SmithHint(s, why);
            return;
        }
        d.Driver = s.Id;
        d.Until = _tickCount + DrillHoldTicks;
    }

    private void TickDrills()
    {
        if (_drills.Count == 0) return;
        bool check = _tickCount % DrillCheckTicks == 0;
        foreach (var d in _drills.Values.ToList())
        {
            if (check && Loaded(d.Pos) && _world.GetBlock(d.Pos) is var id && (!Prospecting.IsDrill(id) || Prospecting.IsDrillTop(id)))
            {
                // Der Block ging auf einem anderen Weg verloren: Der Inhalt fällt heraus, die obere Hälfte steht nicht allein weiter
                DropDrill(d.Pos);
                var top = d.Pos.Offset(0, 1, 0);
                if (Prospecting.IsDrillTop(_world.GetBlock(top)))
                {
                    _world.SetByPlayer(top, BlockIds.Air);
                    BroadcastBlock(top, BlockIds.Air);
                }
                continue;
            }
            double before = d.Speed;
            d.Speed = d.Until > _tickCount ? TurnDrill(d) : 0;
            if (d.Speed != before) d.Changed = true;
            if (!d.Changed) continue;
            d.Changed = false;
            SendToAll(new DrillStateMsg(d.Pos, d.View));
        }
    }

    /// <summary>Ein Takt Drehen; gibt das Tempo zurück, 0 heißt: Es geht nicht weiter.</summary>
    private double TurnDrill(Drill d)
    {
        if (!_players.TryGetValue(d.Driver, out var s) || s.Dead || !InReach(s, d.Pos) && !InReach(s, d.Pos.Offset(0, 1, 0)) || DrillRefusal(d) is not null)
        {
            d.Until = 0;
            return 0;
        }
        var at = d.Pos.Offset(0, -d.Layers.Count - 1, 0);
        if (WorldConstants.IsInsideHeight(at.Y) && !_world.HasChunk(at.Chunk)) return 0; // sonst hielte er ungeladenen Fels für einen Hohlraum
        ushort id = WorldConstants.IsInsideHeight(at.Y) ? _world.GetBlock(at) : BlockIds.Bedrock;
        if (!Prospecting.CanDrill(id))
        {
            d.Stuck = true;
            DrillTouched(d);
            HoleDone(d, s);
            return 0;
        }
        ushort layer = Prospecting.LayerOf(id);
        double speed = 1 / Prospecting.DrillSeconds(layer);
        d.Progress += speed / TicksPerSecond;
        _drillsDirty = true;
        bool hollow = Prospecting.IsHollow(layer);
        if (!hollow && _tickCount % DrillSoundTicks == 0)
        {
            bool rock = BlockRegistry.Get(layer).Material == BlockMaterial.Stone;
            EmitSound(Sound.DrillTurn, d.Pos.Center, rock ? 1 : 0.6f, rock ? 1.12f - 0.08f * BlockRegistry.Get(layer).Hardness : 0.8f);
        }
        if (d.Progress < 1 - 1e-6) return speed;

        d.Progress = 0;
        d.Layers.Add(layer);
        d.Changed = true;
        if (hollow) EmitSound(Sound.DrillDrop, d.Pos.Center, 1, layer == BlockIds.Water ? 0.85f : 1);
        else
        {
            s.Vitals.Satiety = System.Math.Max(0, s.Vitals.Satiety - Prospecting.DrillSatiety);
            WearBit(d, s, Prospecting.DrillWear(layer));
        }
        if (d.Bit.IsEmpty || d.Layers.Count < d.Reach) return speed;
        HoleDone(d, s);
        return 0;
    }

    private void WearBit(Drill d, PlayerSession s, int wear)
    {
        if (wear == 0) return;
        d.Bit = WornBy(s, d.Bit, wear);
        if (d.Bit.IsEmpty) EmitSound(Sound.BreakMetal, d.Pos.Center, 0.8f);
    }

    // ---------------- Kern ----------------

    /// <summary>
    /// Das Loch ist zu Ende oder der Kern wird mitgenommen: Die Probe kommt von selbst auf die Karte des Spielers. Wer sie am Ende des Lochs
    /// bekam, bekommt sie beim Mitnehmen nicht noch einmal.
    /// </summary>
    private void HoleDone(Drill d, PlayerSession s)
    {
        if (d.Layers.Count == 0 || d.Reported == d.Layers.Count && d.ReportedTo == s.Id) return;
        (d.Reported, d.ReportedTo) = (d.Layers.Count, s.Id);
        var sample = d.Core.Sample(_world.Generator.SurfaceHeight(d.Pos.X, d.Pos.Z));
        _coreSamples.Add((s.Name, sample));
        if (_coreSamples.Count > 8) _coreSamples.RemoveAt(0);
        RecordSample(s, sample);
    }

    /// <summary>Ein Kern als Gegenstand: Er trägt nur eine Nummer, die es nie ein zweites Mal gibt; was darin steht, bleibt beim Server.</summary>
    private ItemStack PackCore(DrillCore core)
    {
        int key;
        do key = Random.Shared.Next(1, int.MaxValue);
        while (_cores.ContainsKey(key));
        _cores[key] = core;
        _drillsDirty = true;
        return new ItemStack(ItemIds.DrillCore, 1, core.Label(), key);
    }

    private void HandleDrillAct(PlayerSession s, DrillActMsg m)
    {
        if (s.Dead) return;
        if (m.Action == DrillAction.Show)
        {
            var held = s.Inventory.SelectedStack;
            if (held.Id == ItemIds.DrillCore) s.Conn.Send(new DrillCoreMsg(_cores.GetValueOrDefault(held.Extra, DrillCore.Empty)));
            return;
        }
        // Hole: Wer noch den alten Kern sieht, während ein anderer ihn schon hat, bekommt nicht den nächsten
        if (m.Action != DrillAction.Take || !InReach(s, m.Pos) && !InReach(s, m.Pos.Offset(0, 1, 0))
            || !_drills.TryGetValue(m.Pos, out var d) || d.Hole != m.Hole || d.Layers.Count == 0) return;
        HoleDone(d, s);
        var core = PackCore(d.Core);
        d.Layers.Clear();
        d.Progress = 0;
        d.Stuck = false;
        (d.Reported, d.ReportedTo) = (0, 0);
        d.Hole++;
        d.Until = 0;
        DrillTouched(d);
        GiveOrDrop(s, core, d.Pos.Center + new Vec3d(0, 0.6, 0));
        EmitSound(Sound.StepStone, d.Pos.Center, 0.8f, 1.2f);
    }

    // ---------------- Speichern ----------------

    private void SendDrills(PlayerSession s)
    {
        foreach (var d in _drills.Values) s.Conn.Send(new DrillStateMsg(d.Pos, d.View));
    }

    private void LoadDrills(WorldStorage storage)
    {
        var saved = storage.LoadDrills();
        foreach (var c in saved.Cores) _cores[c.Key] = c.ToCore();
        foreach (var x in saved.Drills)
        {
            var d = new Drill
            {
                Pos = new BlockPos(x.X, x.Y, x.Z), Rods = x.Rods, Hole = x.Hole, Progress = x.Progress, Stuck = x.Stuck, Reported = x.Reported,
                Bit = Prospecting.BitOf(x.Bit) is null ? ItemStack.Empty : new ItemStack(x.Bit, 1, x.Wear),
            };
            d.Layers.AddRange(x.Layers.Where(BlockRegistry.Exists));
            _drills[d.Pos] = d;
        }
    }

    /// <summary>
    /// Auch vor jedem Spielerstand: Der kann einen Kern tragen, den die Datei noch nicht kennt, oder einen Bohrkopf, der inzwischen im Bohrer
    /// steckt.
    /// </summary>
    private void SaveDrillsIfChanged()
    {
        if (!_drillsDirty) return;
        _world.Storage.SaveDrills(new SavedDrills
        {
            Drills = [.. _drills.Values.Select(d => new SavedDrills.SavedDrill
            {
                X = d.Pos.X, Y = d.Pos.Y, Z = d.Pos.Z, Bit = d.Bit.IsEmpty ? (ushort)0 : d.Bit.Id, Wear = d.Bit.Data, Rods = d.Rods, Hole = d.Hole,
                Progress = d.Progress, Stuck = d.Stuck, Reported = d.Reported, Layers = [.. d.Layers],
            })],
            Cores = [.. _cores.Select(c => new SavedDrills.SavedCore { Key = c.Key, X = c.Value.X, Top = c.Value.Top, Z = c.Value.Z, Layers = c.Value.Layers })],
        });
        _drillsDirty = false;
    }

    // ---------------- Für Tests ----------------

    private readonly List<(string Player, OreSample Sample)> _coreSamples = [];

    /// <summary>Für Tests: die letzten gemeldeten Proben und wer sie bekam.</summary>
    public (string Player, OreSample Sample)[] CoreSamplesForTest()
    {
        (string, OreSample)[] result = [];
        RunOnTick(() => result = [.. _coreSamples]);
        return result;
    }

    /// <summary>Für Tests: Stand des Bohrers mit diesem unteren Block und die Abnutzung seines Kopfs, oder null.</summary>
    public (DrillView View, int Wear)? DrillForTest(BlockPos foot)
    {
        (DrillView, int)? result = null;
        RunOnTick(() => result = _drills.TryGetValue(foot, out var d) ? (d.View, d.Bit.Data) : null);
        return result;
    }

    /// <summary>Für Tests und den Probelauf: einen Bohrer mit Kopf, Stangen und so vielen fertigen Schichten hinstellen (die Welt darunter muss geladen sein).</summary>
    public void SetDrillForTest(BlockPos foot, int facing, ItemStack bit, int rods, int layers) => RunOnTick(() =>
    {
        ushort lower = Facings.Make(BlockIds.CoreDrill, facing);
        _world.SetByPlayer(foot, lower);
        BroadcastBlock(foot, lower);
        DrillPlaced(foot, lower);
        var d = DrillAt(foot);
        (d.Bit, d.Rods, d.Progress, d.Stuck) = (bit, rods, 0, false);
        d.Layers.Clear();
        for (int i = 1; i <= layers; i++) d.Layers.Add(Prospecting.LayerOf(_world.GetBlock(foot.Offset(0, -i, 0))));
        DrillTouched(d);
    });

    /// <summary>Für Tests: der Kern mit dieser Nummer.</summary>
    public DrillCore? CoreForTest(int key)
    {
        DrillCore? result = null;
        RunOnTick(() => result = _cores.GetValueOrDefault(key));
        return result;
    }
}
