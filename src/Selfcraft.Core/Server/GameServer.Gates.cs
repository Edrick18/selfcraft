using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Falltüren, Zauntore und Hubtore: setzen, von Hand bedienen und das Hubtor Reihe für Reihe bewegen (Regeln in <see cref="Gates"/>).
///
/// <para><b>Hubtor:</b> Eine laufende Bewegung (<see cref="LiftMove"/>) merkt sich nur einen Block des Tors und die Richtung. Was offen ist,
/// steht in den Blöcken selbst; so stimmt es auch, wenn jemand unterwegs etwas anbaut oder abbaut. Bleibt ein Tor halb offen stehen (die
/// Welt wurde mitten in der Bewegung gespeichert), geht es beim Laden ganz auf (<see cref="SettleLifts"/>).</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Takte braucht ein Hubtor je Reihe (0,15 s).</summary>
    public const int LiftRowTicks = 3;

    /// <summary>So lange passt ein geschlossenes Hubtor noch auf, ob jemand darin steckt (seine Stellung kam erst jetzt an), und geht dann wieder auf.</summary>
    private const int LiftGuardTicks = TicksPerSecond / 2;

    /// <summary>Für Tests: der laufende Takt. Damit lässt sich eine Dauer messen, auch wenn der Rechner ausgelastet ist und der Server Takte nachholt.</summary>
    public long TickForTest => Interlocked.Read(ref _tickCount);

    /// <summary>Ein Hubtor in Bewegung.</summary>
    private sealed class LiftMove
    {
        /// <summary>Irgendein Block des Tors.</summary>
        public required BlockPos At;
        public bool Opening;

        /// <summary>Wann die nächste Reihe an der Reihe ist.</summary>
        public long Next;

        /// <summary>Nach dem Schließen: bis dahin aufpassen.</summary>
        public long Guard;
    }

    private readonly List<LiftMove> _lifts = [];

    /// <summary>Blöcke von Hubtoren, an denen sich etwas geändert hat oder die gerade geladen wurden.</summary>
    private readonly HashSet<BlockPos> _liftChecks = [];

    // ---------------- Setzen ----------------

    /// <summary>Falltür, Zauntor oder Torblock setzen. Zurück kommt, warum es nicht geht, oder null.</summary>
    private string? PlaceGate(PlayerSession s, BlockPos pos, byte slot, int face)
    {
        ushort id = Gates.Place(_world, pos, s.Inventory[slot].Id, Doors.FacingFromYaw(s.Yaw), face);
        if (Gates.GroupAt(_world, pos, id) is { } g && (g.Width > Gates.MaxWidth || g.Height > Gates.MaxHeight))
            return $"Ein Hubtor wird höchstens {Gates.MaxWidth} Blöcke breit und {Gates.MaxHeight} hoch.";
        s.Inventory.TakeOne(slot);
        SetGate(pos, id);
        if (Gates.Rehung(_world, pos, id) is { } beside) SetGate(beside.At, beside.Id); // Doppeltor: Das vorhandene hängt jetzt außen
        EmitPlaced(pos, id);
        return null;
    }

    /// <summary>Rechtsklick mit einem Torblock auf ein Hubtor derselben Art: Er kommt oben auf diese Spalte. Ist dort kein Platz, bedient der Klick das Tor.</summary>
    private bool ExtendLift(PlayerSession s, BlockPos pos, ushort id)
    {
        if (s.Inventory.SelectedStack.Id != Gates.ItemOf(id)) return false;
        var top = pos;
        for (int i = 0; i <= Gates.MaxHeight && Gates.SameLift(id, _world.GetBlock(top)); i++) top = top.Offset(0, 1, 0);
        ushort there = _world.GetBlock(top);
        if (!Loaded(top) || !BlockRegistry.Get(there).Replaceable || BlockRegistry.IsLiquid(there) || !InReach(s, top)
            || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, top))) return false;
        if (PlaceGate(s, top, (byte)s.Inventory.Selected, 2) is not null) return false;
        SendInventory(s);
        return true;
    }

    private void SetGate(BlockPos pos, ushort id)
    {
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    }

    // ---------------- Bedienen ----------------

    /// <summary>Rechtsklick auf Falltür, Zauntor oder Hubtor.</summary>
    private void UseGate(PlayerSession s, BlockPos pos, ushort id)
    {
        if (Gates.IsLift(id) && ExtendLift(s, pos, id)) return;
        if (PortalAt(pos) is not { } portal) return;
        if (!PlayerMayPass(s, portal)) { Deny(s, "Dieser Block ist verschlossen."); return; } // ein Schloss an einem anderen Flügel oder Feld
        bool open = !PortalOpen(portal);
        MovePortal(portal, open);
        DoorByHand(pos, open); // der Türantrieb lässt sie vorerst so
    }

    /// <summary>
    /// Falltür oder Zauntor auf oder zu, beim Doppeltor (<paramref name="second"/>) beide Flügel zusammen; zu geht es nur, wenn in keinem jemand im Weg steht.
    /// </summary>
    private void ToggleGate(BlockPos pos, ushort id, bool open, BlockPos? second = null)
    {
        BlockPos[] cells = second is { } other ? [pos, other] : [pos];
        if (!open && InGate(id, cells)) return;
        foreach (var p in cells)
            if (_world.GetBlock(p) is var leaf && Gates.IsOpen(leaf) != open) SetGate(p, Gates.With(leaf, open));
        var at = second is null ? pos.Center : (pos.Center + second.Value.Center) * 0.5;
        EmitSound(open ? Sound.DoorOpen : Sound.DoorClose, at, pitch: Gates.IsMetal(id) ? 0.8f : Gates.IsHatch(id) ? 0.95f : 1.2f);
    }

    /// <summary>Steht jemand (Spieler, Tier, Monster oder Karren) dort, wo diese Blöcke geschlossen wären?</summary>
    private bool InGate(ushort id, IReadOnlyCollection<BlockPos> cells)
    {
        bool Touches(Vec3d feet, double half, double height, bool animal = false) => cells.Any(c => Gates.WouldTouch(id, c, feet, half, height, animal: animal));
        if (_players.Values.Any(p => !p.Dead && !Spectating(p) && Touches(p.Position, PlayerBody.HalfWidth, PlayerBody.Height))) return true;
        var near = cells.First().Center;
        return _entities.All.Any(e => !e.Removed && (e.Def is not null || e.Kind == EntityKind.Cart || e.Wagon is not null)
            && (e.Body.Position - near).Length < 16 && Touches(e.Body.Position, e.Body.HalfWidth, e.Body.Height, e.Body.TallFences));
    }

    // ---------------- Hubtor ----------------

    private LiftMove? MoveOf(LiftGroup gate) => _lifts.FirstOrDefault(m => gate.Cells.Contains(m.At));

    /// <summary>Ist das Tor offen (oder geht es gerade auf)?</summary>
    private bool LiftOpen(LiftGroup gate) => MoveOf(gate) is { } m ? m.Opening : gate.Cells.Any(c => Gates.IsOpen(_world.GetBlock(c)));

    /// <summary>Das Tor in Gang setzen; läuft es schon, kehrt es um.</summary>
    private void MoveLift(LiftGroup gate, bool open)
    {
        if (!open && InGate(gate.Item, gate.Cells)) return; // niemanden einklemmen
        if (MoveOf(gate) is not { } m) _lifts.Add(m = new LiftMove { At = gate.Anchor, Next = _tickCount });
        m.Opening = open;
        m.Guard = 0;
    }

    /// <summary>Jeden Takt: Hubtore prüfen, an denen sich etwas geändert hat, und die laufenden eine Reihe weiter bewegen.</summary>
    private void TickLifts()
    {
        if (_liftChecks.Count > 0) SettleLifts();
        for (int i = _lifts.Count - 1; i >= 0; i--)
            if (_tickCount >= _lifts[i].Next && !StepLift(_lifts[i])) _lifts.RemoveAt(i);
    }

    /// <summary>Eine Reihe weiter: von unten nach oben auf, von oben nach unten zu. Falsch: Die Bewegung ist fertig.</summary>
    private bool StepLift(LiftMove m)
    {
        if (!Loaded(m.At) || Gates.GroupAt(_world, m.At) is not { } gate) return false;
        if (!m.Opening && InGate(gate.Item, gate.Cells))
        {
            // Jemand ist dazwischengekommen: wieder auf. Ein Türantrieb holt das Schließen nach, sobald niemand mehr da ist
            m.Opening = true;
            if (_autoDoors.TryGetValue(gate.Anchor, out var state)) state.Opened = true;
        }
        var waiting = gate.Cells.Where(c => Gates.IsOpen(_world.GetBlock(c)) != m.Opening).ToList();
        if (waiting.Count == 0) return !m.Opening && _tickCount < m.Guard;
        int row = m.Opening ? waiting.Min(c => c.Y) : waiting.Max(c => c.Y);
        foreach (var c in waiting.Where(c => c.Y == row)) SetGate(c, Gates.With(_world.GetBlock(c), m.Opening));
        var at = new Vec3d((gate.Min.X + gate.Max.X + 1) / 2.0, row + 0.5, (gate.Min.Z + gate.Max.Z + 1) / 2.0);
        bool heavy = gate.Item == BlockIds.Portcullis;
        EmitSound(Sound.GateRattle, at, pitch: heavy ? 0.8f : 1.1f);
        if (waiting.Any(c => c.Y != row))
        {
            m.Next = _tickCount + LiftRowTicks;
            return true;
        }
        EmitSound(Sound.DoorClose, at, (m.Opening ? 0.5f : 1) * (heavy ? 1.2f : 0.7f), heavy ? 0.8f : 0.92f); // es schlägt an, das Fallgitter schwerer
        m.Guard = _tickCount + LiftGuardTicks;
        m.Next = _tickCount + 1;
        return !m.Opening;
    }

    /// <summary>Nach jeder Blockänderung (aus <see cref="TrackActive"/>): Hubtore an und neben der Stelle im nächsten Takt nachsehen.</summary>
    private void QueueLiftChecks(BlockPos pos)
    {
        ReadOnlySpan<(int, int, int)> dirs = [(0, 0, 0), (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
        foreach (var (dx, dy, dz) in dirs)
        {
            var n = pos.Offset(dx, dy, dz);
            if (Gates.IsLift(_world.GetBlock(n))) _liftChecks.Add(n);
        }
    }

    /// <summary>Die oberste Reihe richtigstellen und Tore, die halb offen stehen geblieben sind, ganz öffnen.</summary>
    private void SettleLifts()
    {
        var checks = _liftChecks.ToList();
        _liftChecks.Clear();
        var seen = new HashSet<BlockPos>();
        foreach (var p in checks)
        {
            ushort id = _world.GetBlock(p);
            if (!Loaded(p) || !Gates.IsLift(id)) continue;
            if (Loaded(p.Offset(0, 1, 0)) && Gates.WithTop(_world, p, id) is var right && right != id) SetGate(p, right);
            if (seen.Contains(p) || Gates.GroupAt(_world, p) is not { } gate) continue;
            seen.UnionWith(gate.Cells);
            if (MoveOf(gate) is null && gate.Cells.Select(c => Gates.IsOpen(_world.GetBlock(c))).Distinct().Count() > 1) MoveLift(gate, open: true);
        }
    }

    /// <summary>Beim Anhalten des Servers: angefangene Bewegungen zu Ende bringen, damit kein Tor halb offen gespeichert wird.</summary>
    private void FinishLifts()
    {
        foreach (var m in _lifts)
        {
            if (!Loaded(m.At) || Gates.GroupAt(_world, m.At) is not { } gate) continue;
            bool open = m.Opening || InGate(gate.Item, gate.Cells);
            foreach (var c in gate.Cells) _world.SetByPlayer(c, Gates.With(_world.GetBlock(c), open));
        }
        _lifts.Clear();
    }
}
