using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Was ein Tier im Halfter zieht: den Hakenpflug oder einen Karren.</summary>
internal sealed class DraftGear
{
    /// <summary>Der angehängte Pflug samt seiner Abnutzung, leer ohne.</summary>
    public ItemStack Plow { get; set; }

    /// <summary>Saatgut im Kasten der Sämaschine, Garben auf dem Tisch der Mähmaschine (GameServer.FieldTeams.cs).</summary>
    public ItemStack Load { get; set; }

    /// <summary>Der angehängte Karren (Kennung), oder null.</summary>
    public int? Cart { get; set; }

    /// <summary>Wohin der Pflug zeigt (er läuft dem Tier nach), wo es dabei stand und ob die Schar im Boden geht.</summary>
    public double Heading { get; set; }
    public Vec3d At { get; set; }
    public bool Down { get; set; }

    /// <summary>Der Pflüger: wo er zuletzt stand und wie schnell er nach vorn geht (geglättet, Blöcke je Sekunde).</summary>
    public Vec3d? Plowman { get; set; }
    public double Pace { get; set; }

    /// <summary>Gerade Bahn: Himmelsrichtung (0–3, wie der Blick) und die Linie, auf der das Tier geht; null, wenn es dem Blick frei folgt.</summary>
    public (int Quarter, double Line)? Row { get; set; }

    /// <summary>Wo die Schar auf dieser Bahn zuletzt gepflügt hat (längs der Bahn). Schert das Tier beim Einschwenken kurz aus, wird von dort aus ohne Lücke weitergepflügt.</summary>
    public ((int Quarter, double Line) Row, double Along)? Last { get; set; }

    /// <summary>Wann die Schar wieder zu hören ist (Takte).</summary>
    public long NextSound { get; set; }
}

/// <summary>
/// Hakenpflug: Der Spieler geht hinter dem Pflug her, das Tier läuft voraus in seine Blickrichtung, solange er vorwärts geht. Unter der Schar wird
/// aus Erde und Gras Acker, nach denselben Regeln wie mit der Hacke. Blickt er fast gerade nach Norden, Osten, Süden oder Westen, geht das Gespann
/// schnurgerade an den Blöcken entlang, und nach dem Wenden sucht es sich die nächste freie Bahn daneben. Zahlen in <see cref="Draft"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick mit dem Pflug in der Hand hängt ihn an, der nächste Rechtsklick nimmt ihn ab. Führt niemand das Gespann, nimmt der Klick es erst auf.</summary>
    partial void DraftPlowUse(PlayerSession s, ServerEntity e, bool shift, ref bool done)
    {
        if (e.Gear is { Plow.IsEmpty: false } gear)
        {
            done = true;
            if (UseFieldTeam(s, e, gear, shift)) return; // Saatgut nachfüllen, Garben abnehmen (GameServer.FieldTeams.cs)
            if (!shift && e.LedBy != s.Id) { Lead(e, s); return; }
            var (plow, load) = (gear.Plow, gear.Load);
            (e.Gear, e.Work) = (null, DraftWork.None);
            SendToKnowing(e.Id, LoadOf(e));
            Lead(e, s);
            EmitSound(Sound.PlowHitch, e.Body.Position, 0.8f, 0.92f);
            GiveOrDrop(s, plow, s.Position);
            if (!load.IsEmpty) GiveOrDrop(s, load, s.Position);
            return;
        }
        if (shift) { UnhitchCart(e); return; } // danach kommt das Halfter ab
        if (s.Inventory.SelectedStack is not { IsEmpty: false } held || !FieldMachines.IsImplement(held.Id) || e.Work != DraftWork.None) return;
        done = true;
        if (!FieldMachines.Pulls(e.Kind, held.Id))
        {
            Reply(s, $"Die {ItemRegistry.Get(held.Id).Name} ist zu schwer. Dafür braucht es ein Rind.");
            return;
        }
        if (e.Gear?.Cart is not null)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, GearText(e)!));
            return;
        }
        s.Inventory.TakeOne(s.Inventory.Selected);
        SendInventory(s);
        HitchPlow(e, held.WithCount(1));
        Lead(e, s);
        EmitSound(Sound.PlowHitch, e.Body.Position, 0.8f);
    }

    /// <summary>Warum dieses Tier nichts Neues ziehen kann: Pflug oder Karren hängt schon dran. null, wenn es frei ist.</summary>
    private static string? GearText(ServerEntity e) =>
        e.Gear is not { } g ? null : $"{Livestock.Name(e.Kind, e.Brain!.Variant)}: {(FieldMachines.WorkOf(g.Plow.Id) is DraftWork.Drill or DraftWork.Reaper ? $"zieht schon die {ItemRegistry.Get(g.Plow.Id).Name}." : $"zieht schon den {(g.Plow.IsEmpty ? "Karren" : "Pflug")}.")}";

    private static void HitchPlow(ServerEntity e, ItemStack plow)
    {
        e.Gear = new DraftGear { Plow = plow, Heading = e.Yaw, At = e.Body.Position };
        e.Work = FieldMachines.WorkOf(plow.Id);
    }

    /// <summary>Das Tier stirbt vor dem Pflug: Er bleibt liegen. Ein Karren steht einfach da.</summary>
    private void DropGear(ServerEntity e)
    {
        if (e.Gear is { Plow.IsEmpty: false } g) SpawnDroppedItem(e.Body.Position + new Vec3d(0, 0.4, 0), g.Plow, RandomToss(1), 0.5);
        if (e.Gear is { Load.IsEmpty: false } full) SpawnDroppedItem(e.Body.Position + new Vec3d(0, 0.4, 0), full.Load, RandomToss(1), 0.5);
        UnhitchCart(e);
        (e.Gear, e.Work) = (null, DraftWork.None);
    }

    partial void DraftPlowStep(ServerEntity e, CreatureDef def, CreatureBrain b, ref bool done)
    {
        if (e.Gear is not { } g) return;
        done = true;
        PlayerSession? p = null;
        if (e.LedBy is { } pid && (!_players.TryGetValue(pid, out p) || p.Dead || (p.Position - e.Body.Position).Length > Draft.LeadBreakAway))
        {
            p = null;
            Lead(e, null);
        }
        if (!g.Plow.IsEmpty) StepPlow(e, def, b, g, p);
        else if (p is not null && HorizontalDistance(p.Position, e.Body.Position) is var far && far > Draft.LeadFollow)
            Pull(e, def, b, p.Position - e.Body.Position, System.Math.Clamp((far - Draft.LeadFollow) * 2.5, def.WalkSpeed, def.RunSpeed * 0.8)); // vor dem Karren: in Bögen
        else Pull(e, def, b, default, 0);
    }

    private void StepPlow(ServerEntity e, CreatureDef def, CreatureBrain b, DraftGear g, PlayerSession? p)
    {
        var at = e.Body.Position;
        bool pulling = false, turning = false;
        double facing = g.Heading;
        if (p is null) (g.Plowman, g.Pace, g.Row) = (null, 0, null);
        else
        {
            var look = Draft.Ahead(p.Yaw);
            var step = p.Position - (g.Plowman ?? p.Position);
            g.Plowman = p.Position;
            double pace = (step.X * look.X + step.Z * look.Z) / Dt;
            g.Pace += ((System.Math.Abs(pace) < 20 ? pace : 0) - g.Pace) * 0.35;
            bool going = g.Pace > 0.5;
            if (going) KeepRow(g, p, FieldMachines.RowsOf(g.Plow.Id, e.Kind));

            facing = g.Row is { } row ? row.Quarter * System.Math.PI / 2 : p.Yaw;
            Vec3d dir = Draft.Ahead(facing), right = new(-dir.Z, 0, dir.X);
            double side = g.Row is { } r ? r.Line * (right.X + right.Z) - (p.Position.X * right.X + p.Position.Z * right.Z) : 0; // so weit neben dem Pflüger liegt die Bahn
            var rel = at - p.Position;
            double ahead = rel.X * dir.X + rel.Z * dir.Z, beside = rel.X * right.X + rel.Z * right.Z;
            double lead = Draft.PlowmanBehind(def.HalfWidth);
            if (!going) Pull(e, def, b, default, 0);
            else if (ahead < 0.6)
            {
                // Umgedreht: Das Gespann geht im Bogen um den Pflüger herum wieder nach vorn
                turning = true;
                double way = System.Math.Abs(beside) > 0.3 ? beside : side;
                var past = p.Position + right * (way < 0 ? -1.8 : 1.8) + dir * 1.4;
                Pull(e, def, b, past - at, def.RunSpeed * 0.85);
            }
            else
            {
                var goal = p.Position + right * side + dir * (System.Math.Max(ahead, 0) + 1.6);
                double most = (p.Sneaking ? Draft.RaisedSpeed : Draft.PlowSpeed(e.Kind, b.Variant)) * (ahead < lead * 0.85 ? 1.4 : 1.15);
                double speed = System.Math.Clamp(g.Pace + (lead - ahead) * 2.5, 0, most);
                Pull(e, def, b, goal - at, speed);
                pulling = speed > 0.3;
            }
        }

        double moved = HorizontalDistance(e.Body.Position, g.At);
        g.At = e.Body.Position;
        g.Heading = Draft.Trail(g.Heading, e.Yaw, moved);
        double askew = System.Math.Max(System.Math.Abs(Draft.WrapAngle(g.Heading - facing)), System.Math.Abs(Draft.WrapAngle(g.Heading - e.Yaw)));
        // Zögert der Pflüger und wartet das Tier auf ihn, bleibt sie im Boden: Nur gewendet oder geduckt hebt er sie an
        bool down = p is not null && !p.Sneaking && askew < Draft.PlowAskew * System.Math.PI / 180 && (pulling || g.Down && !turning);
        if (down != g.Down)
        {
            g.Down = down;
            SendToKnowing(e.Id, GearOf(e));
        }
        if (p is null || p.Sneaking || turning) g.Last = null; // wer die Schar selbst anhebt, will die Lücke
        if (down && pulling && moved > 0.01) PlowUnder(e, def, g, p!, facing);
    }

    /// <summary>
    /// Die Bahn, auf der das Tier geht: Blickt der Pflüger fast gerade in eine Himmelsrichtung, rastet sie auf den Blöcken ein. Gewählt wird die
    /// Linie bei ihm, neben einer fertigen Bahn die nächste freie; sie gilt, bis er sich wegdreht oder deutlich zur Seite geht.
    /// </summary>
    private void KeepRow(DraftGear g, PlayerSession p, int rows)
    {
        const double Quarter = System.Math.PI / 2;
        int nearest = (int)System.Math.Round(p.Yaw / Quarter);
        double off = System.Math.Abs(p.Yaw - nearest * Quarter) * 180 / System.Math.PI;
        nearest &= 3;
        bool same = g.Row is { } old && old.Quarter == nearest;
        if (off > (same ? Draft.StraightWithin * 1.5 : Draft.StraightWithin)) { g.Row = null; return; }
        var dir = Draft.Ahead(nearest * Quarter);
        bool alongX = System.Math.Abs(dir.X) > 0.5;
        double across = alongX ? p.Position.Z : p.Position.X;
        if (same && System.Math.Abs(g.Row!.Value.Line - across) < rows + 0.8) return;

        double first = rows == 2 ? System.Math.Round(across) : System.Math.Floor(across) + 0.5, best = first, bestScore = double.NegativeInfinity;
        int fx = (int)System.Math.Round(dir.X), fz = (int)System.Math.Round(dir.Z);
        for (int k = -rows; k <= rows; k++)
        {
            double line = first + k;
            int free = 0;
            for (int n = 1; n <= 6; n++)
                foreach (int c in RowCells(line, rows))
                    if (WorkFor(g, alongX ? (int)System.Math.Floor(p.Position.X) + n * fx : c, alongX ? c : (int)System.Math.Floor(p.Position.Z) + n * fz, p.Position.Y) is not null) free++;
            double score = (double)free / rows - System.Math.Abs(line - across) * 0.7;
            if (score > bestScore) (best, bestScore) = (line, score);
        }
        g.Row = (nearest, best);
    }

    /// <summary>Die Blockreihen einer Bahn: links und rechts der Linie, oder die eine unter ihr.</summary>
    private static int[] RowCells(double line, int rows) =>
        rows == 2 ? [(int)System.Math.Round(line) - 1, (int)System.Math.Round(line)] : [.. Enumerable.Range((int)System.Math.Floor(line) - rows / 2, rows)];

    /// <summary>Der Boden unter der Schar an dieser Stelle, auf Höhe der Füße, eine Stufe höher oder tiefer; null, wenn dort nichts zu pflügen ist.</summary>
    private BlockPos? Furrow(int x, int z, double feetY)
    {
        int y = (int)System.Math.Floor(feetY + 0.3) - 1;
        foreach (int dy in FurrowSteps)
            if (Tillable(new BlockPos(x, y + dy, z))) return new BlockPos(x, y + dy, z);
        return null;
    }

    private static readonly int[] FurrowSteps = [0, 1, -1];

    /// <summary>Unter der Schar wird der Boden zu Acker, je Feld einen Punkt Abnutzung. Der Bewuchs kommt mit unter die Erde.</summary>
    private void PlowUnder(ServerEntity e, CreatureDef def, DraftGear g, PlayerSession p, double facing)
    {
        var share = e.Body.Position - Draft.Ahead(g.Heading) * Draft.ShareBehind(def.HalfWidth);
        Vec3d dir = Draft.Ahead(facing), right = new(-dir.Z, 0, dir.X);
        if (g.Row is { } row)
        {
            bool alongX = (row.Quarter & 1) == 1;
            if (System.Math.Abs((alongX ? share.Z : share.X) - row.Line) > 0.75) return; // erst wenn der Pflug auf der Bahn ist
            share = alongX ? share with { Z = row.Line } : share with { X = row.Line };
            double along = alongX ? share.X : share.Z;
            if (g.Last is { } last && last.Row == row && System.Math.Abs(along - last.Along) is > 1 and < 4)
                for (double way = System.Math.Sign(along - last.Along), at = last.Along + way; (along - at) * way > 0 && e.Gear == g; at += way)
                    PlowAt(e, g, p, alongX ? share with { X = at } : share with { Z = at }, right);
            g.Last = (row, along);
        }
        if (e.Gear == g) PlowAt(e, g, p, share, right);
    }

    /// <summary>Was die Schar an dieser einen Stelle wendet. Zerbricht der Pflug dabei, ist das Tier danach ohne Geschirr.</summary>
    private void PlowAt(ServerEntity e, DraftGear g, PlayerSession p, Vec3d share, Vec3d right)
    {
        int rows = FieldMachines.RowsOf(g.Plow.Id, e.Kind);
        ushort implement = g.Plow.Id;
        bool field = implement != ItemIds.Plow, turned = field && WorkField(e, g, p, share, right); // Sämaschine, Mähmaschine (GameServer.FieldTeams.cs)
        for (int i = 0; i < rows && !field && !g.Plow.IsEmpty; i++)
        {
            var c = share + right * (rows == 2 ? i - 0.5 : 0);
            if (Furrow((int)System.Math.Floor(c.X), (int)System.Math.Floor(c.Z), e.Body.Position.Y) is not { } pos || !OpenGround(e.Body.Position, pos)
                || !ClaimAllows(p, pos, Content.ClaimRight.All)) continue; // fremdes Land bleibt, wie es ist
            var under = Draft.PlowedUnder(_world.GetBlock(pos), _world.GetBlock(pos.Offset(0, 1, 0)));
            TurnSoil(pos);
            if (under.N + under.P + under.K > 0) SoilStateAt(pos, _world.GetBlock(pos)).Pending = under;
            g.Plow = Worn(g.Plow);
            turned = true;
        }
        if (turned && _tickCount >= g.NextSound)
        {
            g.NextSound = _tickCount + (long)(0.42 * TicksPerSecond);
            EmitSound(implement == FieldItems.Drill ? Sound.SeedRun : implement == FieldItems.Reaper ? Sound.ReaperCut : Sound.PlowFurrow, share, 0.8f, 0.94f + 0.12f * (float)_rng.NextDouble());
        }
        if (!g.Plow.IsEmpty) return;
        if (!g.Load.IsEmpty) SpawnDroppedItem(share + new Vec3d(0, 0.5, 0), g.Load, RandomToss(1), 0.5);
        (e.Gear, e.Work) = (null, DraftWork.None);
        ShowHarness(e);
        EmitSound(Sound.BreakWood, share);
        p.Conn.Send(new ChatMsg(ChatKind.Reply, $"{ItemRegistry.Get(implement).Name} ist zerbrochen."));
    }

    /// <summary>Liegt zwischen Tier und Feld kein Zaun und keine Mauer? So reißt der Pflug nichts auf der anderen Seite auf, wenn er um eine Ecke schwenkt.</summary>
    private bool OpenGround(Vec3d animal, BlockPos field)
    {
        double y = System.Math.Max(animal.Y, field.Y + 1) + 0.4;
        double dx = field.X + 0.5 - animal.X, dz = field.Z + 0.5 - animal.Z;
        for (int i = 1; i <= 12; i++)
            if (BlockRegistry.IsSolid(_world.GetBlock((int)System.Math.Floor(animal.X + dx * i / 12), (int)System.Math.Floor(y), (int)System.Math.Floor(animal.Z + dz * i / 12))))
                return false;
        return true;
    }

    /// <summary>
    /// Ein Schritt im Geschirr: Es dreht sich höchstens mit <see cref="Draft.TurnRate"/> und geht dorthin, wohin es schaut, so schwenkt das Gespann
    /// in Bögen. Eine Stufe springt es hinauf, vor Zaun und Mauer bleibt es stehen.
    /// </summary>
    private void Pull(ServerEntity e, CreatureDef def, CreatureBrain b, Vec3d toward, double speed)
    {
        double wishX = 0, wishZ = 0;
        if (speed > 0 && toward.X * toward.X + toward.Z * toward.Z > 0.0025)
        {
            double off = Draft.WrapAngle(System.Math.Atan2(-toward.X, -toward.Z) - e.Yaw), most = Draft.TurnRate * System.Math.PI / 180 * Dt;
            e.Yaw = (float)Draft.WrapAngle(e.Yaw + System.Math.Clamp(off, -most, most));
            var dir = Draft.Ahead(e.Yaw);
            (wishX, wishZ) = (dir.X, dir.Z);
            speed *= System.Math.Max(0.3, System.Math.Cos(off));
        }
        else speed = 0;
        var body = e.Body;
        bool step = speed > 0 && body.Blocked && (body.InWater || body.OnGround && !body.Collides(_world, body.Position + new Vec3d(wishX * 0.35, 1.05, wishZ * 0.35)));
        body.Step(_world, wishX, wishZ, speed, step, Dt, b.Stun > 0 ? 2 : 10);
    }

    // ---------------- Karren hinter dem Tier ----------------

    /// <summary>Das Tier, vor das dieser Karren käme: das nächste, das der Spieler gerade führt und das noch nichts zieht.</summary>
    private ServerEntity? CartHorse(PlayerSession s, ServerEntity cart) => _entities.All
        .Where(e => !e.Removed && e.LedBy == s.Id && e is { Work: DraftWork.None, Gear: null } && (e.Body.Position - cart.Body.Position).Length < 6)
        .MinBy(e => (e.Body.Position - cart.Body.Position).Length);

    private void HitchCart(ServerEntity cart, ServerEntity animal)
    {
        (cart.PulledBy, cart.BehindAnimal) = (null, animal.Id);
        animal.Gear = new DraftGear { Cart = cart.Id, Heading = animal.Yaw, At = animal.Body.Position };
        SendToKnowing(cart.Id, GearOf(cart));
    }

    /// <summary>Tier und Karren trennen, von welcher Seite auch immer.</summary>
    private void UnhitchCart(ServerEntity either)
    {
        var cart = either.Kind == EntityKind.Cart ? either : either.Gear?.Cart is { } id ? _entities.Get(id) : null;
        var animal = either.Kind != EntityKind.Cart ? either : either.BehindAnimal is { } aid ? _entities.Get(aid) : null;
        if (animal?.Gear?.Cart is not null) animal.Gear = null;
        if (cart?.BehindAnimal is null) return;
        cart.BehindAnimal = null;
        if (!cart.Removed) SendToKnowing(cart.Id, GearOf(cart));
    }

    /// <summary>Das Tier vor diesem Karren, solange es noch davor geht.</summary>
    private ServerEntity? AnimalBefore(ServerEntity cart) =>
        cart.BehindAnimal is { } id && _entities.Get(id) is { Removed: false, Harnessed: true } a && a.Gear?.Cart == cart.Id ? a : null;

    /// <summary>
    /// Der Karren hängt mit seiner Deichsel hinter dem Tier und zeigt immer zu ihm hin: Er wird im selben Abstand nachgezogen und auch
    /// zurückgeschoben, wenn es sich vor ihm dreht. Gibt Richtung und Tempo für diesen Takt zurück.
    /// </summary>
    private (double X, double Z, double Speed) FollowAnimal(ServerEntity cart)
    {
        var b = cart.Body;
        if (AnimalBefore(cart) is not { } animal || (animal.Body.Position - b.Position).Length > CartBreakAway)
        {
            if (AnimalBefore(cart) is { LedBy: { } pid } && _players.TryGetValue(pid, out var p)) p.Conn.Send(new ChatMsg(ChatKind.Reply, "Der Karren hat sich losgerissen."));
            UnhitchCart(cart);
            return default;
        }
        double dx = animal.Body.Position.X - b.Position.X, dz = animal.Body.Position.Z - b.Position.Z, dist = System.Math.Sqrt(dx * dx + dz * dz);
        if (dist < 0.05) return default;
        cart.Yaw = (float)System.Math.Atan2(-dx, -dz);
        double off = dist - Draft.CartBehind(animal.Body.HalfWidth);
        if (System.Math.Abs(off) < 0.04 && animal.Body.Velocity.Length < 0.1) return default;
        // so schnell wie das Tier in Zugrichtung, dazu der Rest des Abstands
        var v = animal.Body.Velocity;
        double pull = (v.X * dx + v.Z * dz) / dist + off * 5;
        double sign = pull < 0 ? -1 : 1;
        return (dx / dist * sign, dz / dist * sign, System.Math.Min(System.Math.Abs(pull), sign < 0 ? 2.5 : CartSpeed * 1.4));
    }

    /// <summary>Was die Spiele vom Gespann sehen: hinter welchem Tier der Karren rollt, und ob die Schar im Boden geht.</summary>
    private static DraftGearMsg GearOf(ServerEntity e) => new(e.Id, e.BehindAnimal ?? 0, e.Gear is { Down: true });

    /// <summary>Nach dem Laden: Ein Karren, der angespannt war, hängt wieder am nächsten Tier im Halfter, das nichts anderes zieht.</summary>
    private void HitchAfterLoad(IEnumerable<ServerEntity> carts)
    {
        foreach (var cart in carts)
            if (_entities.All.Where(e => e is { Harnessed: true, Removed: false, Work: DraftWork.None, Gear: null } && (e.Body.Position - cart.Body.Position).Length < 6)
                    .MinBy(e => (e.Body.Position - cart.Body.Position).Length) is { } animal) HitchCart(cart, animal);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Der angehängte Pflug samt Abnutzung, und ob die Schar gerade im Boden geht.</summary>
    public (ItemStack Plow, bool Down, Vec3d Share)? PlowForTest(int entityId)
    {
        (ItemStack, bool, Vec3d)? result = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entityId) is { Removed: false, Gear: { Plow.IsEmpty: false } g } e)
                result = (g.Plow, g.Down, e.Body.Position - Draft.Ahead(g.Heading) * Draft.ShareBehind(e.Body.HalfWidth));
        });
        return result;
    }

    /// <summary>Welches Tier vor dem Karren geht, oder null.</summary>
    public int? CartAnimalForTest(int cartId)
    {
        int? result = null;
        RunOnTick(() => result = _entities.Get(cartId) is { } cart ? AnimalBefore(cart)?.Id : null);
        return result;
    }
}
