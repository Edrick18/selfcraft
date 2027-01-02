using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Paket Protection (Content/Protection): wer wo etwas darf. Landanspruch, Schloss und Verstärkung wie in Vintage Story, dazu die Sichtlinie beim Greifen.
public sealed partial class GameServer
{
    private ProtectionData _protection = new();

    // ---------------- Blöcke aus mehreren Teilen ----------------

    /// <summary>Wo die Verstärkung eines Blocks liegt: Mehrteilige (Tür, Bett, große Truhe, Mast …) teilen sich eine.</summary>
    private BlockPos AnchorOf(BlockPos pos)
    {
        ushort b = _world.GetBlock(pos);
        if (Doors.IsDoor(b)) return Doors.IsUpper(b) ? pos.Offset(0, -1, 0) : pos;
        if (BigGates.Is(b)) return BigGates.Whole(_world, pos)?.At ?? pos;
        if (Draft.IsStampTop(b)) return Draft.StampFoot(pos, b);
        if (Rolling.IsTop(b)) return Rolling.Foot(pos, b);
        if (Hives.IsTop(b)) return pos.Offset(0, -1, 0);
        if (MachineTools.Is(b)) return MachineTools.IsMain(b) ? pos : MachineTools.Main(pos, b);
        if (Content.Wool.WoolIds.Is(b)) return Content.Wool.WoolIds.Main(pos, b); // Paket Wool
        if (Steam.IsBoilerRear(b)) return Steam.BoilerOther(pos, b);
        if (Steam.IsHammerTop(b) || Stainless.IsTankTop(b) || Icebox.IsCabinetTop(b) || Prospecting.IsDrillTop(b) || Draft.IsGinTop(b) || WritingIds.IsTop(b)
            || ArmorStands.Is(b) && ArmorStands.IsUpper(b) || Lamps.Of(b) is { Tall: true } && Lamps.Placement(b).Top
            || ElectricLamps.Of(b) is { Tall: true } && ElectricLamps.Placement(b).Top) return pos.Offset(0, -1, 0);
        if (Overheads.IsPole(b))
        {
            var foot = pos;
            while (Overheads.PolePart(_world.GetBlock(foot)) != 0 && Overheads.IsPole(_world.GetBlock(foot.Offset(0, -1, 0)))) foot = foot.Offset(0, -1, 0);
            return foot;
        }
        if (Stowage.IsRight(b)) return Stowage.OtherHalf(pos, b);
        if (FurnishIds.IsTroughRight(b)) return FurnishIds.TroughOther(pos, b);
        if (FurnishIds.IsDummyTop(b)) return pos.Offset(0, -1, 0);
        if (Hangings.Is(b)) return Hangings.Group(pos, b).First().Pos; // jeder Teil des Bilds gehört zum ersten
        if (HomeIds.IsCarpet(b)) return Carpets.Group(pos, b).First().Pos;
        if (HouseIds.Is(b)) return HouseIds.Group(pos, b).First().Pos;
        if (GardenIds.IsUpperHalf(b)) return pos.Offset(0, -1, 0); // Paket Garden: Brunnen, Sonnenschirm
        if (StudioIds.IsWorks(b)) return StudioIds.Main(pos, b); // Paket Writing: Kamera, Presse, Rahmen
        if (StudioIds.IsFiller(b)) return StudioIds.WallMain(_world.GetBlock, pos, b) ?? pos;
        if (SteelIds.IsTop(b)) return pos.Offset(0, -1, 0); // Paket Steel: Lagerbock, Konverter
        if (LeisureIds.IsSnowmanTop(b)) return pos.Offset(0, -1, 0); // Paket Leisure: Schneemann
        if (KilnIds.IsTop(b)) return pos.Offset(0, -1, 0); // Paket Kiln: Glasmacherofen
        if (MusicIds.Is(b)) return MusicIds.Main(pos, b); // Paket Music: Harfe, Klavier, Glocke
        if (Stainless.IsFreezerRight(b)) return Stainless.FreezerOther(pos, b);
        if (Decor.IsWidePicture(b) && Decor.OtherHalf(pos, b) is var half && Decor.IsWidePicture(_world.GetBlock(half)))
            return (half.X, half.Z).CompareTo((pos.X, pos.Z)) < 0 ? half : pos;
        if (Sleeping.Is(b))
        {
            var at = pos;
            if (Sleeping.IsHead(b) && Sleeping.Partner(pos, b) is { } foot) (at, b) = (foot.Pos, foot.Id);
            return Sleeping.Of(b) is { Upper: true } ? at.Offset(0, -1, 0) : at; // Stockbett: oben gehört zu unten
        }
        return pos;
    }

    /// <summary>Alle Felder des Dings, zu dem <paramref name="pos"/> gehört (bei einteiligen nur dieses).</summary>
    private List<BlockPos> PartsOf(BlockPos pos)
    {
        var anchor = AnchorOf(pos);
        if (BigGates.Whole(_world, anchor) is { } gate) return [.. BigGates.Cells(gate.At, gate.Id).Select(c => c.Pos)]; // großes Tor: bis 2×4 und aufgeschwungen
        var parts = new List<BlockPos> { anchor };
        for (var up = anchor.Offset(0, 1, 0); AnchorOf(up) == anchor; up = up.Offset(0, 1, 0)) parts.Add(up);
        foreach (var at in parts.ToArray())
            foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
                if (at.Offset(dx, 0, dz) is var beside && !parts.Contains(beside) && AnchorOf(beside) == anchor) parts.Add(beside);
        ushort main = _world.GetBlock(anchor);
        if (MachineTools.ToolOf(main) is { } tool)
            for (int i = 0; i < MachineTools.Parts(tool); i++)
                if (MachineTools.PartPos(tool, anchor, Modern.FacingOf(main), i) is var part && !parts.Contains(part) && AnchorOf(part) == anchor) parts.Add(part);
        if (!parts.Contains(pos)) parts.Add(pos);
        return parts;
    }

    private bool ReinforcedAt(BlockPos pos, out BlockPos anchor, out Reinforcement entry)
    {
        anchor = pos;
        entry = null!;
        if (_protection.Reinforced.Count == 0) return false;
        anchor = AnchorOf(pos);
        return _protection.Reinforced.TryGetValue(anchor, out entry!);
    }

    private bool Reinforced(BlockPos pos) => ReinforcedAt(pos, out _, out _);

    /// <summary>Ein Block ist weg: seine Verstärkung auch. Aus <see cref="BroadcastBlock"/>, dem gemeinsamen Weg jeder Änderung.</summary>
    private void ProtectionBlockChanged(BlockPos pos, ushort id)
    {
        if (_protection.Reinforced.Count > 0 && (id == BlockIds.Air || BlockRegistry.Get(id).Replaceable)) _protection.Reinforced.Remove(pos);
    }

    // ---------------- Rollen und Rechte ----------------

    private static string Low(string name) => name.ToLowerInvariant();

    /// <summary>Die Rolle zu diesem Namen: die Verwalter des Servers immer als Verwalter.</summary>
    private PlayerRole RoleOfName(string name) =>
        _options.Admins.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase)) ? PlayerRole.Admin
        : _protection.Roles.TryGetValue(Low(name), out var role) ? role : _options.DefaultRole;

    private bool IsVisitor(PlayerSession s) => RoleOfName(s.Name) == PlayerRole.Visitor;

    private bool InGroup(string name, string group) => FindGroup(group)?.Has(name) == true;

    /// <summary>So weit reicht ein mehrteiliges Ding höchstens von einem seiner Felder (Masten sind die längsten).</summary>
    private const int LargestThing = 12;

    /// <summary>
    /// Der erste Anspruch an <paramref name="pos"/>, der <paramref name="name"/> weniger erlaubt als <paramref name="need"/>, sonst null. Ein mehrteiliges
    /// Ding (Bett, große Truhe, Werkzeugmaschine …) zählt mit allen Feldern: Sonst baute man die Hälfte draußen ab und nähme die drinnen mit.
    /// </summary>
    private Claim? BlockingClaim(string name, BlockPos pos, ClaimRight need)
    {
        if (_protection.Claims.Count == 0) return null;
        string key = Low(name);
        if (ClaimOver(key, pos, need) is { } claim) return claim;
        if (!BlockingClaimNear(key, pos, need)) return null;
        foreach (var part in PartsOf(pos))
            if (ClaimOver(key, part, need) is { } other) return other;
        return null;
    }

    private Claim? ClaimOver(string key, BlockPos pos, ClaimRight need)
    {
        foreach (var claim in _protection.Claims)
            if (claim.Contains(pos) && claim.RightOf(key, g => InGroup(key, g)) < need)
                return claim;
        return null;
    }

    private bool BlockingClaimNear(string key, BlockPos pos, ClaimRight need)
    {
        var box = ClaimArea.Between(pos.Offset(-LargestThing, -LargestThing, -LargestThing), pos.Offset(LargestThing, LargestThing, LargestThing));
        return _protection.Claims.Any(c => c.Areas.Any(a => a.Overlaps(box)) && c.RightOf(key, g => InGroup(key, g)) < need);
    }

    /// <summary>Darf er dort, was die Stufe verlangt? Verwalter dürfen überall (Vintage Story).</summary>
    private bool ClaimAllows(PlayerSession s, BlockPos pos, ClaimRight need) => !IsVisitor(s) && (s.IsAdmin || BlockingClaim(s.Name, pos, need) is null);

    // ---------------- Fahrzeuge, Tiere, offene Fenster ----------------

    /// <summary>Darf er einen Behälter an dieser Stelle gerade benutzen: Land und Schloss?</summary>
    private bool PlayerMayReach(PlayerSession s, BlockPos pos) => ClaimAllows(s, pos, ClaimRight.Use) && !LockedFor(s, pos);

    /// <summary>
    /// Karren, Boote, Loren und Tiere auf fremdem Land (Vintage Story: Strohpuppe und Rüstungsständer brauchen „use“). Sagt, warum nicht.
    /// </summary>
    private bool MayHandle(PlayerSession s, Vec3d at, ClaimRight need) => MayTouch(s, at.ToBlockPos(), need, locks: false);

    /// <summary>Worin er sitzt, was er zieht oder führt, bleibt seins, auch wenn er damit über fremdes Land kommt.</summary>
    private static bool WithHim(PlayerSession s, ServerEntity e) => e == s.Boat || e == s.Wagon || e.Id == s.Mounted || e.PulledBy == s.Id || e.LedBy == s.Id;

    // ---------------- Maschinen ----------------

    /// <summary>
    /// Darf eine Maschine bei <paramref name="device"/> an das Ding bei <paramref name="target"/> (etwas herausnehmen, eine Tür stellen)? Auf beanspruchtem
    /// Land nur eine auf demselben Land, an ein Schloss nur eine, die jemandem mit Zutritt gehört: selbst verstärkt oder auf seinem Land. Vintage Story lässt
    /// Trichter auch aus verschlossenen Truhen ziehen; hier wäre das der Weg an jedem Schloss vorbei.
    /// </summary>
    private bool MachineMayReach(BlockPos device, BlockPos target, ClaimRight need = ClaimRight.Use)
    {
        if (_protection.Claims.Count == 0 && _protection.Reinforced.Count == 0) return true;
        foreach (var claim in _protection.Claims)
            if (claim.Everyone < need && claim.Contains(target) && !_protection.Claims.Any(c => c.Owner == claim.Owner && c.Contains(device)))
                return false;
        if (!ReinforcedAt(target, out _, out var locked) || locked.Lock == 0) return true;
        return ReinforcedAt(device, out _, out var own) && HasAccess(own.Owner, locked, ClaimRight.Use)
               || _protection.Claims.Any(c => c.Contains(device) && HasAccess(c.Owner, locked, ClaimRight.Use));
    }

    // ---------------- Setzen am Rand fremden Landes ----------------

    /// <summary>
    /// Setzen, Benutzen und Anzünden prüfen die angeklickte Stelle; was dabei sonst noch entsteht (zweite Betthälfte, Teile einer Maschine, Wasser aus
    /// dem Eimer, Feuer), kann auf fremdem Land liegen. Steht eines in der Nähe, läuft <paramref name="act"/> unter Aufsicht, und ragt das Neue hinein, wird
    /// alles zurückgenommen (Vintage Story prüft jedes Teil). False: Es ist nichts in der Nähe, der Aufrufer macht selbst weiter.
    /// </summary>
    private bool KeptOffClaims(PlayerSession s, BlockPos pos, Action act)
    {
        if (_world.Journal is not null || _protection.Claims.Count == 0 || s.IsAdmin || !BlockingClaimNear(Low(s.Name), pos, ClaimRight.All)) return false;
        var slots = Enumerable.Range(0, s.Inventory.Size).Select(i => s.Inventory[i]).ToArray();
        var offHand = s.OffHand;
        var containers = _containers.Keys.ToHashSet();
        var journal = new List<(BlockPos Pos, ushort Was, ushort Now)>();
        _world.Journal = journal;
        try { act(); }
        finally { _world.Journal = null; }

        string key = Low(s.Name);
        if (!journal.Any(w => w.Was != w.Now && w.Now != BlockIds.Air && (w.Was == BlockIds.Air || BlockRegistry.Get(w.Was).Replaceable)
                              && ClaimOver(key, w.Pos, ClaimRight.All) is not null)) return true;

        var before = new Dictionary<BlockPos, ushort>();
        foreach (var w in journal) before.TryAdd(w.Pos, w.Was);
        var placed = before.Keys.Select(p => (Pos: p, Id: _world.GetBlock(p))).Where(x => x.Id != before[x.Pos]).ToList();
        foreach (var (at, _) in placed)
        {
            if (!containers.Contains(at)) _containers.Remove(at); // eben entstanden und noch leer: sonst fiele heraus, was er zurückbekommt
            _world.SetByPlayer(at, before[at]);
            BroadcastBlock(at, before[at]);
        }
        foreach (var (at, id) in placed) // Merklisten der Maschinen; die anderen Teile sind schon weg
        {
            RemoveDoorPartner(at, id);
            RemovePole(at, id);
            ModernRemoved(at, id);
            RemoveLampPartner(at, id);
            if (Sleeping.Is(id)) BedRemoved(at, id);
        }
        for (int i = 0; i < slots.Length; i++)
            if (s.Inventory[i] != slots[i]) s.Inventory.SetSlot(i, slots[i]);
        s.OffHand = offHand;
        SendInventory(s);
        Deny(s, "Das ragt auf fremdes Land.");
        return true;
    }

    /// <summary>Hat <paramref name="name"/> an dieser Verstärkung mindestens <paramref name="need"/>: als Besitzer, durch die Gruppe oder freigegeben?</summary>
    private bool HasAccess(string name, Reinforcement r, ClaimRight need)
    {
        string key = Low(name);
        if (key == r.Owner || r.Group.Length > 0 && InGroup(key, r.Group)) return true;
        if (!_protection.Grants.TryGetValue(r.Owner, out var grants)) return false;
        if (grants.Players.TryGetValue(key, out var own) && own >= need) return true;
        return grants.Groups.Any(g => g.Value >= need && InGroup(key, g.Key));
    }

    private bool LockedFor(PlayerSession s, BlockPos pos) =>
        ReinforcedAt(pos, out _, out var r) && r.Lock != 0 && !(s.IsAdmin && Creative(s)) && !HasAccess(s.Name, r, ClaimRight.Use);

    private readonly Dictionary<int, long> _deniedAt = new();

    /// <summary>Sagt, warum nicht; höchstens alle zwei Sekunden, die gehaltene Taste fragt oft.</summary>
    private void Deny(PlayerSession s, string text)
    {
        if (_deniedAt.TryGetValue(s.Id, out long at) && _tickCount - at < 2 * TicksPerSecond) return;
        _deniedAt[s.Id] = _tickCount;
        s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
    }

    /// <summary>Prüft Rolle, Anspruch und (mit <paramref name="locks"/>) Schloss; sagt, woran es liegt.</summary>
    private bool MayTouch(PlayerSession s, BlockPos pos, ClaimRight need, bool locks)
    {
        if (IsVisitor(s))
        {
            Deny(s, "Als Besucher darfst du hier nichts anfassen.");
            return false;
        }
        if (!s.IsAdmin && BlockingClaim(s.Name, pos, need) is { } claim)
        {
            Deny(s, need == ClaimRight.All
                ? $"Hier kannst du nicht bauen oder abbauen, das Land gehört {claim.OwnerName}."
                : $"Hier kannst du nichts benutzen, das Land gehört {claim.OwnerName}.");
            return false;
        }
        if (locks && LockedFor(s, pos))
        {
            Deny(s, "Dieser Block ist verschlossen.");
            return false;
        }
        return true;
    }

    /// <summary>Rechtsklick auf eine Tür oder ein Tor reicht das Recht zum Durchgehen, auf alles andere braucht es Benutzen.</summary>
    private ClaimRight UseNeeds(BlockPos pos) => Doors.IsDoor(_world.GetBlock(pos)) || Gates.Is(_world.GetBlock(pos)) || BigGates.Is(_world.GetBlock(pos)) ? ClaimRight.Traverse : ClaimRight.Use;

    /// <summary>
    /// Rechtsklick mit Benutzungsrecht, aber ohne Baurecht: Türen, Tore, Schalter, Ernte und Behälter gehen; nichts, was den Block abbaut oder
    /// etwas hinstellt (Vintage Story: use ohne build).
    /// </summary>
    private void UseOnly(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (Doors.IsDoor(id)) UseDoor(s, pos, id);
        else if (Gates.Is(id)) UseGate(s, pos, id);
        else if (BigGates.Is(id)) UseBigGate(s, pos);
        else if (Content.GardenIds.IsMailbox(id)) UseContainer(s, pos); // einwerfen darf jeder, den Rest regelt der Briefkasten
        else if (!ClaimAllows(s, pos, ClaimRight.Use)) return;
        else if (id is BlockIds.Lever or BlockIds.LeverOn) UseLever(s, pos, id);
        else if (Electrics.PartOf(id) == ElectricPart.Switch) TogglePowerSwitch(pos, id);
        else if (PowerNet.IsBrake(id)) ToggleBrake(pos, id);
        else if (PowerNet.IsClutch(id)) ToggleClutch(pos, id);
        else if (BlockRegistry.TerminalTier(id) > 0) OpenTerminal(s, pos);
        else if (ContainerRules.KindOf(id) != ContainerKind.None) UseContainer(s, pos);
    }

    // ---------------- Abbauen, Sprengen, Brennen ----------------

    /// <summary>
    /// Ein Schlag auf einen verstärkten Block: Er bleibt stehen, die Verstärkung verliert einen Punkt (Vintage Story). True: aufgefangen. Im Kreativmodus
    /// geht sie auf einmal weg, und der Block fällt wie sonst.
    /// </summary>
    private bool AbsorbHit(PlayerSession s, BlockPos pos)
    {
        if (!ReinforcedAt(pos, out var anchor, out var r)) return false;
        if (Creative(s))
        {
            _protection.Reinforced.Remove(anchor);
            return false;
        }
        if (--r.Strength <= 0) _protection.Reinforced.Remove(anchor);
        return true;
    }

    /// <summary>Der Abbau von Hand prallt an der Verstärkung ab: Block und Klang zurück, das Werkzeug nutzt sich trotzdem ab.</summary>
    private bool ProtectionBreak(PlayerSession s, BlockPos pos, ushort current)
    {
        if (!AbsorbHit(s, pos)) return false;
        var tool = ItemRegistry.Tool(s.Inventory.SelectedStack);
        var def = BlockRegistry.Get(current);
        EmitSound(Sounds.Broken(current, tool), pos.Center, 0.6f, 1.3f);
        s.Conn.Send(new BlockChangedMsg(pos, current));
        if (Doors.IsDoor(current) && pos.Offset(0, Doors.PartnerOffset(current), 0) is var other && Doors.IsDoor(_world.GetBlock(other)))
            s.Conn.Send(new BlockChangedMsg(other, _world.GetBlock(other)));
        if (BigGates.Is(current))
            foreach (var part in PartsOf(pos)) s.Conn.Send(new BlockChangedMsg(part, _world.GetBlock(part)));
        if (BlockDrops.Suits(def, tool) && def.Hardness >= 0.1) WearSelected(s);
        return true;
    }

    /// <summary>Eine Sprengung nimmt zwei Punkte, der Block bleibt stehen (Vintage Story).</summary>
    private bool ProtectionBlast(BlockPos pos)
    {
        if (!ReinforcedAt(pos, out var anchor, out var r)) return false;
        r.Strength -= 2;
        if (r.Strength <= 0) _protection.Reinforced.Remove(anchor);
        return true;
    }

    /// <summary>
    /// Berührt der Würfel der Sprengung ein Land, in dem der Zünder nicht bauen darf, geht die Lunte aus (Vintage Story, BEBomb). Unbekannter Zünder:
    /// kein beanspruchtes Land.
    /// </summary>
    private bool MayBlast(BlockPos at, string? lighter, int radius)
    {
        if (_protection.Claims.Count == 0 || lighter is not null && RoleOfName(lighter) == PlayerRole.Admin) return true;
        var cube = ClaimArea.Between(at.Offset(-radius, -radius, -radius), at.Offset(radius, radius, radius));
        string key = lighter is null ? "" : Low(lighter);
        foreach (var claim in _protection.Claims)
            if (claim.Areas.Any(a => a.Overlaps(cube)) && (lighter is null || claim.RightOf(key, g => InGroup(key, g)) < ClaimRight.All))
                return false;
        return true;
    }

    /// <summary>Ein Brand springt nicht von außen in ein beanspruchtes Land; drinnen brennt er wie überall.</summary>
    private bool FireMayCross(BlockPos from, BlockPos to)
    {
        foreach (var claim in _protection.Claims)
            if (claim.Contains(to) && !claim.Contains(from))
                return false;
        return true;
    }

    // ---------------- Sichtlinie ----------------

    /// <summary>Für Prüfungen, die durch Wände greifen, weil es ihnen um anderes geht.</summary>
    public bool NoSightForTest { get; set; }

    /// <summary>
    /// Sieht er die Stelle? Nachsichtig, weil Ort und Blick dem Spiel etwas nachhängen: von den Augen (auch ein wenig tiefer, geduckt) zur Mitte, zu den
    /// Flächen und Ecken des Blocks, und entlang des Blicks. Nur ganze, undurchsichtige Würfel verdecken.
    /// </summary>
    private bool InSight(PlayerSession s, BlockPos pos)
    {
        if (NoSightForTest) return true;
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        var lower = eye - new Vec3d(0, 0.35, 0);
        if (Sees(eye, pos.Center, pos) || Sees(lower, pos.Center, pos)) return true;
        for (int i = 0; i < 14; i++)
        {
            var (x, y, z) = SightSpots[i];
            var spot = new Vec3d(pos.X + x, pos.Y + y, pos.Z + z);
            if (Sees(eye, spot, pos) || Sees(lower, spot, pos)) return true;
        }
        // entlang des Blicks: Er trifft den Block oder läuft vorher durch sein Feld (Setzen in die Lücke neben der angeklickten Fläche)
        var look = Hunting.Direction(s.Yaw, s.Pitch);
        var wall = VoxelRaycast.Cast(_world, eye, look, ReachDistance + 1, Hides);
        if (wall is { } hit && hit.Block == pos) return true;
        var corner = new Vec3d(pos.X, pos.Y, pos.Z);
        return Client.GameClient.RayBox(eye, look, corner, corner + new Vec3d(1, 1, 1)) is { } at && at <= (wall?.Distance ?? ReachDistance + 1);
    }

    /// <summary>Die Flächenmitten und Ecken, knapp innen.</summary>
    private static readonly (double X, double Y, double Z)[] SightSpots =
    [
        (0.5, 0.95, 0.5), (0.5, 0.05, 0.5), (0.95, 0.5, 0.5), (0.05, 0.5, 0.5), (0.5, 0.5, 0.95), (0.5, 0.5, 0.05),
        (0.05, 0.95, 0.05), (0.95, 0.95, 0.05), (0.05, 0.95, 0.95), (0.95, 0.95, 0.95), (0.05, 0.05, 0.05), (0.95, 0.05, 0.05), (0.05, 0.05, 0.95), (0.95, 0.05, 0.95),
    ];

    private static bool Hides(ushort id) => BlockRegistry.IsSolid(id) && BlockRegistry.Hides(id) && BlockRegistry.Get(id).Box == (0, 0, 0, 16, 16, 16);

    private bool Sees(Vec3d from, Vec3d to, BlockPos target)
    {
        var way = to - from;
        double length = way.Length;
        return length < 0.01 || VoxelRaycast.Cast(_world, from, way * (1 / length), length, Hides) is not { } hit || hit.Block == target;
    }
}
