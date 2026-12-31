using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Förderband als Bahn: der Bandverbinder. Rechtsklick mit ihm auf eine Bandrolle merkt sie (<c>PlayerSession.BandStart</c>, am Spieler, nicht in der
/// Welt), Rechtsklick auf eine zweite Rolle zieht das Band dazwischen (Planung und Regeln: <see cref="BandLink"/>); der Server prüft alles, das
/// Spiel zeigt nur die gemerkte Rolle (<see cref="BandLinkMsg"/>) und die Antworten im Chat.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Antwort des Bandverbinders an den Spieler (im Chat, nur für ihn).</summary>
    private static void BandSay(PlayerSession s, string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, "Bandverbinder: " + text));

    private void BandForget(PlayerSession s)
    {
        s.BandStart = null;
        s.Conn.Send(new BandLinkMsg(false, default));
    }

    /// <summary>
    /// Rechtsklick mit dem Bandverbinder auf einen Block. Gibt false zurück, wenn er hier nichts zu sagen hat (dann gilt der Block wie sonst: eine
    /// Truhe geht auf); auf eine Bandrolle und, solange eine Rolle gemerkt ist, auf jeden anderen Block antwortet er.
    /// </summary>
    private bool UseBandLink(PlayerSession s, BlockPos pos, ushort id)
    {
        if (s.Inventory.SelectedStack.Id != ItemIds.BandLink) return false;
        if (!Belt.IsRoller(id))
        {
            if (s.BandStart is null) return false;
            BandSay(s, "Das ist keine Bandrolle.");
            return true;
        }
        if (s.BandStart is not { } start)
        {
            s.BandStart = pos;
            s.Conn.Send(new BandLinkMsg(true, pos));
            BandSay(s, $"Bandrolle bei {pos.X}, {pos.Y}, {pos.Z} gemerkt.");
            return true;
        }
        if (start == pos)
        {
            BandSay(s, "Auswahl aufgehoben.");
            BandForget(s);
            return true;
        }

        var kind = Belt.KindOf(id)!; // die Rollen entscheiden, welches Band es wird
        var plan = BandLink.Plan(_world, start, pos, s.Inventory.CountOf(kind.Belt),
            cell => _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, cell)));
        if (!plan.Ok)
        {
            BandSay(s, plan.Text); // nichts geschieht; die erste Rolle bleibt gemerkt
            return true;
        }

        for (int i = 0; i < plan.Fill.Count; i++) s.Inventory.TakeOneOf(kind.Belt, out _);
        foreach (var cell in plan.Cells)
        {
            ushort now = _world.GetBlock(cell);
            ushort want = BandLink.IdFor(kind, now, plan.Slope, plan.Facing); // Rollen und Bänder in Richtung Anfang → Ende
            if (now == want) continue;
            _world.SetByPlayer(cell, want);
            BroadcastBlock(cell, want);
        }
        if (plan.Fill.Count > 0) EmitPlaced(plan.Fill[plan.Fill.Count / 2], kind.Belt);
        SendInventory(s);
        BandForget(s); // gelungen: das Band ist zu sehen, der Chat schweigt
        return true;
    }

    /// <summary>
    /// Stufe 4: Über einer Schräge des Förderbands (und der Rolle an ihrem Fuß) bleiben so viele Blöcke frei, wie ein Fahrender braucht (<see cref="Belt.HeadRows"/>):
    /// die Fläche reicht dort bis in den Block darüber und der Kopf bis in den dritten. Ein fester Block dorthin wird abgewiesen (die Antwort steht hier), statt Fläche
    /// und Körper darin stecken zu lassen. Null, wenn der Platz frei zu haben ist.
    /// </summary>
    private string? BandHeadroomRefusal(BlockPos pos) =>
        Belt.HeadroomOwner(_world, pos, out int rows) is { } owner
            ? $"Über dem Förderband bei {owner.X}, {owner.Y}, {owner.Z} müssen {rows} Blöcke frei bleiben."
            : null;

    private ushort _itemTraceId;
    private List<Vec3d>? _itemTrace;

    /// <summary>Für Tests: schreibt von jetzt an in jedem Takt die Stelle des losen Gegenstands <paramref name="id"/> mit (so, wie sie nach der Bewegung des Taktes bei den Mitspielern ankommt). <see cref="ItemTraceForTest"/> liest sie.</summary>
    public void TraceItemForTest(ushort id) => RunOnTick(() => { _itemTraceId = id; _itemTrace = []; });

    /// <summary>Für Tests: die mitgeschriebenen Stellen, ein Eintrag je Takt (nur Takte, in denen der Gegenstand da war).</summary>
    public Vec3d[] ItemTraceForTest()
    {
        Vec3d[] trace = [];
        RunOnTick(() => trace = _itemTrace?.ToArray() ?? []);
        return trace;
    }

    private void TraceItem(ServerEntity e)
    {
        if (e.Item.Id == _itemTraceId) _itemTrace?.Add(e.Body.Position);
    }

    /// <summary>Jeden Takt: Wer den Bandverbinder nicht mehr in der Hand hat (oder dessen gemerkte Rolle weg ist), vergisst die Rolle.</summary>
    private void TickBandLinks()
    {
        foreach (var s in _players.Values)
        {
            if (s.BandStart is not { } start) continue;
            if (!s.Dead && s.Inventory.SelectedStack.Id == ItemIds.BandLink && Belt.IsRoller(_world.GetBlock(start))) continue;
            BandForget(s);
        }
    }
}
