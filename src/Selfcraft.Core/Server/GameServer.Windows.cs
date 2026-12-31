using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Mehrere Behälter zugleich offen (Wunsch des Nutzers, Vorbild Vintage Story). Das Hauptfenster bleibt, wie es war (<c>OpenContainer</c>, <c>OpenLoot</c>);
/// daneben stehen bis zu vier einfache Behälter (<see cref="ContainerRules.IsPlain"/>). Kein Behälter ist bei einem Spieler zweimal offen, und jeder Klick
/// nennt sein Fenster (<see cref="SideWindows"/>); ist es schon zu, geschieht nichts.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Ein Nebenfenster: ein Block oder der Laderaum eines Dings.</summary>
    private readonly record struct SideWindow(BlockPos? Block, int? Entity, long Since)
    {
        public bool Open => Block is not null || Entity is not null;
    }

    private BlockContainer? LootOf(int? entity) => entity is { } id && Holding(id) is { Removed: false, Loot: { } loot } ? loot : null;

    private BlockContainer? SideContainer(PlayerSession s, int window) =>
        window < 0 || window >= SideWindows.Max ? null : s.Sides[window].Block is { } pos ? ContainerAt(pos) : LootOf(s.Sides[window].Entity);

    /// <summary>Der Behälter, dessen Felder dieser Bereich zeigt; null, wenn dort nichts mehr offen ist.</summary>
    private BlockContainer? WindowOf(PlayerSession s, SlotArea area) => area == SlotArea.Container ? Opened(s) : SideContainer(s, SideWindows.Of(area));

    /// <summary>Alle offenen Behälter; zuerst der, den der Spieler zuletzt angefasst hat.</summary>
    private List<BlockContainer> Windows(PlayerSession s)
    {
        var areas = Enumerable.Range(0, SideWindows.Max).Select(SideWindows.Area).Prepend(SlotArea.Container).OrderBy(a => a == s.LastWindow ? 0 : 1);
        return [.. areas.Select(a => WindowOf(s, a)).OfType<BlockContainer>()];
    }

    private static bool IsViewing(PlayerSession s, BlockPos pos) => s.OpenContainer == pos || Array.Exists(s.Sides, w => w.Block == pos);

    private static bool IsViewing(PlayerSession s, int entity) => s.OpenLoot == entity || Array.Exists(s.Sides, w => w.Entity == entity);

    private static IEnumerable<BlockPos> ViewedBlocks(PlayerSession s) => s.Sides.Select(w => w.Block).Prepend(s.OpenContainer).OfType<BlockPos>();

    /// <summary>Der Block ist weg oder wird etwas anderes: Bei allen schließt sich sein Fenster.</summary>
    private void CloseViewers(BlockPos pos)
    {
        foreach (var s in _players.Values)
        {
            if (s.OpenContainer == pos) CloseContainer(s);
            for (int i = 0; i < SideWindows.Max; i++) if (s.Sides[i].Block == pos) CloseSide(s, i);
        }
    }

    private void CloseViewers(int entity)
    {
        foreach (var s in _players.Values) CloseLoot(s, entity);
    }

    /// <summary>Sein Fenster zum Laderaum dieses Dings schließen, falls es offen ist.</summary>
    private static void CloseLoot(PlayerSession s, int entity)
    {
        if (s.OpenLoot == entity) CloseContainer(s);
        for (int i = 0; i < SideWindows.Max; i++) if (s.Sides[i].Entity == entity) CloseSide(s, i);
    }

    private static void CloseSide(PlayerSession s, int window)
    {
        if (window < 0 || window >= SideWindows.Max || !s.Sides[window].Open) return;
        s.Sides[window] = default;
        s.Conn.Send(new SideWindowMsg((byte)window, ContainerMsg.Closed));
    }

    // ---------------- Öffnen ----------------

    /// <summary>
    /// Rechtsklick auf die Welt neben den offenen Fenstern. Einfache Behälter bekommen ein Nebenfenster, eine Station das Hauptfenster; stand dort ein
    /// einfacher Behälter, rückt er daneben.
    /// </summary>
    private void HandleOpenBeside(PlayerSession s, OpenBesideMsg m)
    {
        if (s.Dead || s.SleepPos is not null || s.OpenTerminal is not null) return;
        if (m.Entity >= 0)
        {
            if (_entities.Get(m.Entity) is not { Removed: false } e) return;
            if (IsViewing(s, e.Id)) CloseLoot(s, e.Id);
            else if (e.Kind == Entities.EntityKind.Carcass || (e.Kind is Entities.EntityKind.Cart or Entities.EntityKind.Boat || e.Wagon is not null) && (WithHim(s, e) || MayHandle(s, e.Body.Position, Content.ClaimRight.Use)))
                Beside(s, () => OpenVehicle(s, e));
            return;
        }
        if (!InReachUse(s, m.Pos)) return;
        WakeRuinChest(m.Pos);
        if (ContainerAt(m.Pos) is not { } c) return;
        if (ReferenceEquals(Opened(s), c)) CloseContainer(s);
        else if (Array.FindIndex(s.Sides, w => w.Block == c.Pos) is >= 0 and var side) CloseSide(s, side);
        else Beside(s, () => { s.UseMany = false; if (ContainerRules.IsPlain(c.Kind)) UseContainer(s, c.Pos); else HandleUse(s, m.Pos); });
    }

    /// <summary>Der gewöhnliche Weg hinein: Karren, Ausbeute und Lore öffnen sich, ein Boot zeigt seinen Laderaum.</summary>
    private void OpenVehicle(PlayerSession s, ServerEntity e)
    {
        if (e.Boat is { } ride) { if (ReachesBoat(s, ride)) OpenHold(s, e); }
        else if (e.Wagon is not null) UseWagon(s, e, shift: false);
        else if (e.Kind == Entities.EntityKind.Cart) UseCart(s, e, shift: false);
        else if (e.Loot is not null && (e.Body.Position - s.Position).Length <= PlayerAttackReach + 1.5) OpenLoot(s, e);
    }

    /// <summary>
    /// Öffnet etwas auf dem gewöhnlichen Weg und stellt danach das Hauptfenster zurück: Was schon offen war, bleibt dort, das Neue rückt daneben. Eine
    /// Station braucht das Hauptfenster; dann rückt das Alte daneben, wenn es ein einfacher Behälter ist.
    /// </summary>
    private void Beside(PlayerSession s, Action open)
    {
        var (block, loot) = (s.OpenContainer, s.OpenLoot);
        var before = Opened(s);
        s.OpensBeside = true; // UseContainer und OpenLoot melden dann nichts: Erst hier steht fest, in welches Fenster es kommt
        try { open(); }
        finally { s.OpensBeside = false; }
        if (s.OpenContainer == block && s.OpenLoot == loot || Opened(s) is not { } now) return;
        if (ContainerRules.IsPlain(now.Kind))
        {
            var beside = new SideWindow(s.OpenContainer, s.OpenLoot, _tickCount);
            (s.OpenContainer, s.OpenLoot) = (block, loot);
            AddSide(s, beside, now);
            return;
        }
        if (before is not null && ContainerRules.IsPlain(before.Kind)) AddSide(s, new SideWindow(block, loot, _tickCount), before);
        s.LastWindow = SlotArea.Container;
        s.Conn.Send(StateOf(s, now));
    }

    /// <summary>Etwas kommt ins Hauptfenster: Ein Nebenfenster dazu schließt sich, und der Spieler sieht den Inhalt.</summary>
    private void ShowMain(PlayerSession s, Func<ContainerMsg> state)
    {
        for (int i = 0; i < SideWindows.Max; i++)
            if (s.Sides[i].Open && s.Sides[i].Block == s.OpenContainer && s.Sides[i].Entity == s.OpenLoot) CloseSide(s, i);
        if (!s.OpensBeside) s.Conn.Send(state());
    }

    /// <summary>Ins erste freie Nebenfenster; ist keines frei, schließt sich das älteste.</summary>
    private void AddSide(PlayerSession s, SideWindow window, BlockContainer c)
    {
        int i = Array.FindIndex(s.Sides, w => !w.Open);
        if (i < 0)
        {
            i = Enumerable.Range(0, SideWindows.Max).MinBy(n => s.Sides[n].Since);
            CloseSide(s, i);
        }
        s.Sides[i] = window;
        s.LastWindow = SideWindows.Area(i);
        s.Conn.Send(new SideWindowMsg((byte)i, StateOf(s, c)));
    }

    /// <summary>Was das Fenster dieses Behälters zeigt: ein Block oder der Laderaum, den der Spieler gerade offen hat.</summary>
    private ContainerMsg StateOf(PlayerSession s, BlockContainer c) => LootOwner(s, c) is { } e ? LootState(e) : ContainerState(c);

    /// <summary>Das Ding, dessen Laderaum oder Ausbeute dieser Behälter ist; nur unter den offenen Fenstern dieses Spielers.</summary>
    private ServerEntity? LootOwner(PlayerSession s, BlockContainer c) =>
        s.Sides.Select(w => w.Entity).Prepend(s.OpenLoot).Select(id => id is { } n ? Holding(n) : null).FirstOrDefault(e => e is { Removed: false } && ReferenceEquals(e.Loot, c));

    // ---------------- Im Takt ----------------

    /// <summary>Wer zu weit weg ist, dessen Nebenfenster schließt sich; die anderen bleiben offen.</summary>
    private void CheckSides(PlayerSession s)
    {
        for (int i = 0; i < SideWindows.Max; i++)
        {
            var w = s.Sides[i];
            if (w.Block is { } pos && ((pos.Center - s.Position).Length > ContainerReach || ContainerAt(pos) is null || !PlayerMayReach(s, pos))
                || w.Entity is { } id && !ReachesLoot(s, id)) CloseSide(s, i);
        }
    }

    private bool ReachesLoot(PlayerSession s, int entity) => Holding(entity) is { Removed: false, Loot: not null } e
        && (e.Kind == Entities.EntityKind.Carcass || WithHim(s, e) || e.Id < 0 && s.Boat?.Boat == e.Boat || ClaimAllows(s, e.Body.Position.ToBlockPos(), Content.ClaimRight.Use))
        && (e.Boat is { } hold ? HullGap(hold, s.Position) : (e.Body.Position - s.Position).Length) <= (e.Wagon is null ? ContainerReach : PlayerAttackReach + 2);

    /// <summary>Der neue Stand eines Blocks für alle, die ihn in einem Nebenfenster haben.</summary>
    private static void UpdateSides(PlayerSession s, BlockPos pos, Func<ContainerMsg> state)
    {
        for (int i = 0; i < SideWindows.Max; i++) if (s.Sides[i].Block == pos) s.Conn.Send(new SideWindowMsg((byte)i, state()));
    }

    private static void UpdateSides(PlayerSession s, int entity, Func<ContainerMsg> state)
    {
        for (int i = 0; i < SideWindows.Max; i++) if (s.Sides[i].Entity == entity) s.Conn.Send(new SideWindowMsg((byte)i, state()));
    }

    // ---------------- Für Tests ----------------

    /// <summary>Welche Blöcke dieser Spieler gerade offen hat, das Hauptfenster zuerst.</summary>
    public List<BlockPos> ViewedForTest(string name)
    {
        List<BlockPos> all = [];
        RunOnTick(() => { if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s) all = [.. ViewedBlocks(s)]; });
        return all;
    }
}
