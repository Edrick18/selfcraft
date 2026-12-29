using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Strom: der Türantrieb. Er öffnet Türen, Falltüren, Zauntore und Hubtore im Würfel 3 × 3 × 3 um sich, sobald ein Spieler herankommt, und
/// schließt sie hinter ihm. Alles zusammen heißt hier Durchgang (<see cref="Portal"/>); vom Hubtor genügt es, wenn irgendein Block im
/// Würfel liegt.
///
/// <para><b>Ein Zustand je Durchgang, nicht je Antrieb:</b> Zwei Antriebe an einer Tür und zwei Antriebe an einer Doppeltür entscheiden
/// zusammen (<see cref="TickAutoDoors"/> geht über alle auf einmal), sonst schlüge einer zu, was der andere öffnet.</para>
///
/// <para><b>Von Hand geht vor:</b> Hat jemand die Tür selbst oder mit dem Hebel gestellt, lässt der Antrieb sie so, bis niemand mehr da
/// war und wieder jemand kommt. Ein umgelegter Hebel daneben hält sie offen, der Antrieb ruht dann. Ohne Strom bleibt sie, wie sie
/// steht.</para>
///
/// <para><b>Falltüren</b> öffnet der Antrieb nie unter jemandem: Wer darauf oder dicht daran steht oder gerade auf sie zuläuft, muss sie
/// selbst öffnen (<see cref="OnHatch"/>).</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Alle so viele Takte sieht der Antrieb nach (fünfmal je Sekunde): Wer läuft, steht sonst vor der geschlossenen Tür.</summary>
    private const int AutoDoorInterval = 4;

    /// <summary>So lange war niemand mehr da, dann geht die Tür zu.</summary>
    private const int AutoDoorCloseTicks = TicksPerSecond;

    /// <summary>Falltür: so nah (waagerecht von ihrer Mitte), so tief darunter und so hoch darüber zählt jemand.</summary>
    private const double HatchRange = 1.5, HatchBelow = 4, HatchAbove = 2.5;

    /// <summary>Falltür: so nah am Rand ihrer Platte steht jemand oben noch „auf ihr“, und so nah darf niemand auf sie zulaufen.</summary>
    private const double HatchRim = 0.3, HatchRunUp = 2.2;

    /// <summary>Wer sich zwischen zwei Blicken des Antriebs weniger weit bewegt (Blöcke), steht.</summary>
    private const double StandsStill = 0.1;

    /// <summary>Was der Antrieb über einen Durchgang weiß.</summary>
    private sealed class AutoDoor
    {
        /// <summary>Der Antrieb hat ihn geöffnet: Nur dann schließt er ihn auch.</summary>
        public bool Opened;

        /// <summary>Jemand hat ihn von Hand oder mit dem Hebel gestellt: Der Antrieb ruht, bis wieder jemand neu herankommt.</summary>
        public bool ByHand;

        /// <summary>Wann zuletzt ein Spieler in der Nähe war.</summary>
        public long Near;
    }

    private enum PortalKind : byte { Door, Hatch, FenceGate, Lift, BigGate }

    /// <summary>
    /// Ein Durchgang. <paramref name="At"/> steht für ihn: bei der Tür die untere Hälfte, bei Falltür und Zauntor der Block selbst, beim
    /// Hubtor sein <see cref="LiftGroup.Anchor"/>. Zwei Zauntore, die zusammengehören, sind ein Durchgang: At ist dann immer derselbe Flügel,
    /// <paramref name="Second"/> der andere (<see cref="Gates.PartnerOf"/>). Beim großen Tor sind es die Angelblöcke (<see cref="BigGates"/>).
    /// </summary>
    private readonly record struct Portal(BlockPos At, PortalKind Kind, LiftGroup? Gate = null, BlockPos? Second = null);

    /// <summary>Durchgänge an einem Antrieb, nach <see cref="Portal.At"/>.</summary>
    private readonly Dictionary<BlockPos, AutoDoor> _autoDoors = new();

    /// <summary>Türantriebe an einem Stromnetz und ob sie versorgt sind.</summary>
    private readonly Dictionary<BlockPos, bool> _doorDrives = new();

    /// <summary>Wo die Spieler beim letzten Blick des Antriebs standen (nur für Falltüren).</summary>
    private readonly Dictionary<int, Vec3d> _stoodAt = new();

    /// <summary>Aus der Netzrechnung, zweimal je Sekunde: merkt sich nur, ob der Antrieb Strom hat. Die Türen führt <see cref="TickAutoDoors"/>.</summary>
    private void TickDoorDrive(BlockPos p, ushort id, bool powered) => _doorDrives[p] = powered;

    /// <summary>Alle Durchgänge an Antrieben: öffnen, wenn jemand kommt, schließen, wenn niemand mehr da ist.</summary>
    private void TickAutoDoors()
    {
        if (_doorDrives.Count == 0 || _tickCount % AutoDoorInterval != 0) return;
        foreach (var p in _doorDrives.Keys.Where(p => !Loaded(p) || Electrics.PartOf(_world.GetBlock(p)) != ElectricPart.DoorDrive).ToList())
            _doorDrives.Remove(p);

        // Ein Antrieb öffnet alle Türen um sich zugleich (Doppeltür), ebenso alle Zauntore und Hubtore; jede Falltür geht für sich.
        // Ein Durchgang an mehreren Antrieben hört auf jeden von ihnen
        var portals = new Dictionary<BlockPos, (Portal Portal, bool Someone, bool Powered)>();
        foreach (var (drive, powered) in _doorDrives)
            foreach (var same in PortalsAround(drive).GroupBy(p => p.Kind))
            {
                bool together = same.Key != PortalKind.Hatch && same.Any(SomeoneNear);
                foreach (var p in same)
                {
                    var before = portals.GetValueOrDefault(p.At);
                    portals[p.At] = (p, before.Someone || together || same.Key == PortalKind.Hatch && SomeoneNear(p), before.Powered || powered);
                }
            }
        foreach (var d in _autoDoors.Keys.Where(d => !portals.ContainsKey(d)).ToList()) _autoDoors.Remove(d);
        foreach (var (portal, someone, powered) in portals.Values) RunAutoDoor(portal, someone, powered);

        _stoodAt.Clear();
        if (portals.Values.Any(p => p.Portal.Kind == PortalKind.Hatch))
            foreach (var s in _players.Values) _stoodAt[s.Id] = s.Position;
    }

    /// <summary>Einen Durchgang führen. Ohne Strom merkt sich der Antrieb nur weiter, wer da ist, und lässt ihn in Ruhe.</summary>
    private void RunAutoDoor(Portal portal, bool someone, bool powered)
    {
        bool open = PortalOpen(portal);
        if (!_autoDoors.TryGetValue(portal.At, out var state)) _autoDoors[portal.At] = state = new AutoDoor { Near = long.MinValue / 2 };
        bool away = _tickCount - state.Near > AutoDoorCloseTicks;
        if (someone) state.Near = _tickCount;
        if (LeverHolds(portal))
        {
            state.Opened = false;
            state.ByHand = true;
            return;
        }
        if (!someone)
        {
            if (!away) return;
            state.ByHand = false;
            if (state.Opened && open && powered && !InPortal(portal)) MovePortal(portal, open: false);
            if (!PortalOpen(portal)) state.Opened = false;
            return;
        }
        if (state.ByHand && !away) return;
        // Neu herangekommen: ab jetzt führt der Antrieb die Tür, auch wenn sie noch von Hand offen stand
        state.ByHand = false;
        if (!powered) return;
        if (!open && portal.Kind == PortalKind.Hatch && OnHatch(portal.At)) return; // sonst fiele er hinein; beim nächsten Blick wieder
        state.Opened = true;
        if (!open) MovePortal(portal, open: true);
    }

    /// <summary>
    /// Ein Durchgang sollte von Hand oder mit dem Hebel auf- oder zugehen: Hängt er an einem Antrieb, lässt er ihn vorerst so. Ging er nicht
    /// zu, weil jemand darin steht, holt er das nach, sobald niemand mehr da ist.
    /// </summary>
    private void DoorByHand(BlockPos pos, bool open)
    {
        if (_doorDrives.Count == 0 || PortalAt(pos) is not { } portal) return;
        if (!_autoDoors.TryGetValue(portal.At, out var state)) _autoDoors[portal.At] = state = new AutoDoor(); // ohne Antrieb daneben räumt TickAutoDoors ihn weg
        bool done = PortalOpen(portal) == open;
        state.Opened = !done;
        state.ByHand = done;
        state.Near = _tickCount;
    }

    // ---------------- Durchgänge ----------------

    /// <summary>Der Durchgang, zu dem dieser Block gehört, oder null.</summary>
    private Portal? PortalAt(BlockPos pos)
    {
        if (!Loaded(pos)) return null;
        ushort id = _world.GetBlock(pos);
        if (Doors.IsDoor(id))
        {
            var lower = Doors.IsUpper(id) ? pos.Offset(0, Doors.PartnerOffset(id), 0) : pos;
            return Loaded(lower) && Doors.IsDoor(_world.GetBlock(lower)) ? new Portal(lower, PortalKind.Door) : null;
        }
        if (BigGates.Is(id))
        {
            if (BigGates.Whole(_world, pos) is not { } big) return null;
            if (BigGates.PartnerOf(_world, big.At, big.Id) is not { } wing || !Loaded(wing.At)) return new Portal(big.At, PortalKind.BigGate);
            return big.At.X + big.At.Z < wing.At.X + wing.At.Z
                ? new Portal(big.At, PortalKind.BigGate, Second: wing.At) : new Portal(wing.At, PortalKind.BigGate, Second: big.At);
        }
        if (Gates.IsHatch(id)) return new Portal(pos, PortalKind.Hatch);
        if (Gates.IsFenceGate(id))
        {
            if (Gates.PartnerOf(_world, pos, id) is not { } other || !Loaded(other)) return new Portal(pos, PortalKind.FenceGate);
            return pos.X + pos.Z < other.X + other.Z ? new Portal(pos, PortalKind.FenceGate, Second: other) : new Portal(other, PortalKind.FenceGate, Second: pos);
        }
        return Gates.GroupAt(_world, pos) is { } gate ? new Portal(gate.Anchor, PortalKind.Lift, gate) : null;
    }

    /// <summary>Durchgänge, von denen ein Block im Würfel 3 × 3 × 3 um diese Stelle liegt (jeder einmal): so weit wirken Antrieb und Hebel.</summary>
    private List<Portal> PortalsAround(BlockPos middle)
    {
        var portals = new List<Portal>();
        for (int dy = -1; dy <= 1; dy++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var p = middle.Offset(dx, dy, dz);
            if (portals.Any(q => q.Gate?.Cells.Contains(p) == true)) continue; // das Hubtor steht schon in der Liste
            if (PortalAt(p) is { } portal && portals.All(q => q.At != portal.At)) portals.Add(portal);
        }
        return portals;
    }

    /// <summary>Die Felder eines Durchgangs: beim Hubtor alle, beim Doppeltor beide Flügel.</summary>
    private IEnumerable<BlockPos> PortalCells(Portal p) =>
        p.Kind == PortalKind.BigGate ? BigGateCells(p) : p.Gate is { } gate ? gate.Cells : p.Second is { } other ? [p.At, other] : [p.At];

    /// <summary>Darf er durch den ganzen Durchgang: Land und jedes Schloss daran?</summary>
    private bool PlayerMayPass(PlayerSession s, Portal p) => PortalCells(p).All(c => ClaimAllows(s, c, Content.ClaimRight.Traverse) && !LockedFor(s, c));

    private bool PortalOpen(Portal p) => p.Kind switch
    {
        PortalKind.Door => Doors.IsOpen(_world.GetBlock(p.At)),
        PortalKind.Lift => LiftOpen(p.Gate!),
        PortalKind.BigGate => Hinges(p).Any(h => BigGates.IsOpen(_world.GetBlock(h))),
        _ => Gates.IsOpen(_world.GetBlock(p.At)) || p.Second is { } other && Gates.IsOpen(_world.GetBlock(other)),
    };

    /// <summary>Den Durchgang öffnen oder schließen; steht jemand darin, bleibt er offen.</summary>
    private void MovePortal(Portal p, bool open)
    {
        if (p.Kind == PortalKind.BigGate)
        {
            foreach (var hinge in Hinges(p).ToList()) SwingGate(hinge, open); // jeder Flügel für sich: einer kann festhängen
            return;
        }
        if (PortalOpen(p) == open) return;
        ushort id = _world.GetBlock(p.At);
        if (p.Kind == PortalKind.Door) ToggleDoor(p.At, id);
        else if (p.Kind == PortalKind.Lift) MoveLift(p.Gate!, open);
        else ToggleGate(p.At, id, open, p.Second);
    }

    /// <summary>Hält ein umgelegter Hebel den Durchgang offen? Er wirkt so weit wie sonst auch: 3 × 3 × 3 um sich, auf jeden Block davon.</summary>
    private bool LeverHolds(Portal p)
    {
        BlockPos lo = p.Gate?.Min ?? p.At, hi = p.Gate?.Max ?? p.Second ?? (p.Kind == PortalKind.Door ? p.At.Offset(0, 1, 0) : p.At);
        if (p.Kind == PortalKind.BigGate)
        {
            var cells = BigGateCells(p).ToList();
            lo = new BlockPos(cells.Min(c => c.X), cells.Min(c => c.Y), cells.Min(c => c.Z));
            hi = new BlockPos(cells.Max(c => c.X), cells.Max(c => c.Y), cells.Max(c => c.Z));
        }
        for (int y = lo.Y - 1; y <= hi.Y + 1; y++)
        for (int z = lo.Z - 1; z <= hi.Z + 1; z++)
        for (int x = lo.X - 1; x <= hi.X + 1; x++)
            if (_world.GetBlock(x, y, z) == BlockIds.LeverOn) return true;
        return false;
    }

    /// <summary>
    /// Ist ein wacher Spieler am Durchgang? Waagerecht von der Mitte gemessen, beim Hubtor bis zum nächsten Teil der Öffnung, in der Höhe nur
    /// dasselbe Stockwerk; bei der Falltür zählt, wer dicht darunter oder darüber ist. Am offenen Durchgang reicht der Kreis etwas weiter,
    /// damit er an seinem Rand nicht auf- und zugeht. Wer schläft, zählt nicht: sonst stünde die Tür neben dem Bett die ganze Nacht offen.
    /// </summary>
    private bool SomeoneNear(Portal p)
    {
        bool hatch = p.Kind == PortalKind.Hatch;
        double range = (hatch ? HatchRange : Electrics.DoorDriveRange) + (PortalOpen(p) ? 0.5 : 0);
        double x0 = p.At.X + 0.5, z0 = p.At.Z + 0.5, x1 = x0, z1 = z0;
        if (p.Gate is { } gate)
        {
            if (gate.Axis == 0) (x0, x1) = (gate.Min.X, gate.Max.X + 1);
            else (z0, z1) = (gate.Min.Z, gate.Max.Z + 1);
        }
        else if (p.Kind == PortalKind.BigGate) // von einem Rand der Toröffnung zum anderen
        {
            var cells = BigGateCells(p).ToList();
            (x0, x1) = (cells.Min(c => c.X) + 0.5, cells.Max(c => c.X) + 0.5);
            (z0, z1) = (cells.Min(c => c.Z) + 0.5, cells.Max(c => c.Z) + 0.5);
        }
        else if (p.Second is { } other) (x1, z1) = (other.X + 0.5, other.Z + 0.5); // Doppeltor: von Flügel zu Flügel
        foreach (var s in _players.Values)
        {
            if (s.Dead || s.SleepPos is not null || Spectating(s) || !PlayerMayPass(s, p)) continue; // wem die Tür verschlossen ist, dem öffnet auch der Antrieb nicht
            double dx = s.Position.X - System.Math.Clamp(s.Position.X, x0, x1), dz = s.Position.Z - System.Math.Clamp(s.Position.Z, z0, z1), dy = s.Position.Y - p.At.Y;
            if (dx * dx + dz * dz <= range * range && (hatch ? dy is > -HatchBelow and < HatchAbove : System.Math.Abs(dy) < 2.5)) return true;
        }
        return false;
    }

    /// <summary>
    /// Ginge die geschlossene Falltür unter jemandem auf? Ja, wenn ein Spieler, ein Tier oder ein Karren auf ihr steht, ein Spieler oben dicht
    /// an ihr steht oder gerade in ihrer Nähe läuft (er käme erst einen Augenblick später an und fiele hinein).
    /// </summary>
    private bool OnHatch(BlockPos hatch)
    {
        double plate = hatch.Y + (Gates.IsHigh(_world.GetBlock(hatch)) ? 1 - Gates.Plate / 16.0 : 0) - 0.1; // wer mit den Füßen höher ist, ist oben
        foreach (var s in _players.Values)
        {
            if (s.Dead || Spectating(s) || s.Position.Y < plate || s.Position.Y > plate + HatchAbove) continue;
            double dx = System.Math.Abs(s.Position.X - hatch.X - 0.5), dz = System.Math.Abs(s.Position.Z - hatch.Z - 0.5);
            const double rim = 0.5 + PlayerBody.HalfWidth + HatchRim;
            if (dx < rim && dz < rim) return true;
            bool stands = _stoodAt.TryGetValue(s.Id, out var before)
                          && System.Math.Abs(s.Position.X - before.X) + System.Math.Abs(s.Position.Z - before.Z) < StandsStill;
            if (!stands && dx * dx + dz * dz < HatchRunUp * HatchRunUp) return true;
        }
        foreach (var e in _entities.All)
        {
            if (e.Removed || e.Def is null && e.Kind != EntityKind.Cart && e.Wagon is null) continue;
            var p = e.Body.Position;
            double reach = 0.5 + e.Body.HalfWidth;
            if (p.Y >= plate && p.Y < plate + 1 && System.Math.Abs(p.X - hatch.X - 0.5) < reach && System.Math.Abs(p.Z - hatch.Z - 0.5) < reach) return true;
        }
        return false;
    }

    /// <summary>Steht jemand im Durchgang (Spieler, Tier, Monster oder Karren)? Dann bleibt er offen.</summary>
    private bool InPortal(Portal p) => p.Kind switch
    {
        PortalKind.Door => InDoorway(p.At),
        PortalKind.BigGate => Hinges(p).Any(h => _world.GetBlock(h) is var leaf && BigGates.IsHinge(leaf) && BigGates.Decode(leaf) is var c
                                              && InGateLeaf(c.Facing, BigGates.Cells(h, c.Wood, BigGates.SizeOf(leaf), c.Facing, c.Mirrored, open: false).Select(x => x.Pos))),
        PortalKind.Lift => InGate(p.Gate!.Item, p.Gate.Cells),
        _ => InGate(_world.GetBlock(p.At), p.Second is { } other ? [p.At, other] : [p.At]),
    };

    private bool InDoorway(BlockPos door)
    {
        var top = door.Offset(0, 1, 0);
        if (_players.Values.Any(s => !Spectating(s) && (PlayerBody.Intersects(s.Position, door) || PlayerBody.Intersects(s.Position, top)))) return true;
        foreach (var e in _entities.All)
        {
            if (e.Removed || e.Def is null && e.Kind != EntityKind.Cart && e.Wagon is null) continue;
            var p = e.Body.Position;
            double half = e.Body.HalfWidth;
            if (p.X + half > door.X && p.X - half < door.X + 1 && p.Z + half > door.Z && p.Z - half < door.Z + 1
                && p.Y + e.Body.Height > door.Y && p.Y < door.Y + 2) return true;
        }
        return false;
    }
}
