using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Zugtiere (Bronzezeit): Ein ausgewachsenes, zahmes Tier bekommt ein Halfter, folgt dem Spieler am Seil und geht an die Arbeit. Wer den Göpel
/// oder den Pflug baut, hängt sich mit <c>DraftGinStep</c>, <c>DraftPlowStep</c>, <c>DraftGinUse</c> und <c>DraftPlowUse</c> ein.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Göpel (GameServer.Draft.Gin.cs) und Pflug (GameServer.Draft.Plow.cs) führen das Tier in diesem Takt selbst: Dann setzen sie
    /// <paramref name="done"/>, und Führen und Umherstreifen ruhen.
    /// </summary>
    partial void DraftGinStep(ServerEntity e, CreatureDef def, CreatureBrain b, ref bool done);
    partial void DraftPlowStep(ServerEntity e, CreatureDef def, CreatureBrain b, ref bool done);

    /// <summary>Rechtsklick auf ein Tier im Halfter, bevor es ums Führen geht (vom Göpel losmachen, den Pflug anhängen).</summary>
    partial void DraftGinUse(PlayerSession s, ServerEntity e, bool shift, ref bool done);
    partial void DraftPlowUse(PlayerSession s, ServerEntity e, bool shift, ref bool done);

    private static HarnessMsg HarnessOf(ServerEntity e) => new(e.Id, e.Harnessed, e.LedBy ?? 0, e.Work);

    /// <summary>Halfter, Führer oder Arbeit haben sich geändert: allen melden, die das Tier sehen.</summary>
    private void ShowHarness(ServerEntity e) => SendToKnowing(e.Id, HarnessOf(e));

    /// <summary>Das Tier, das dieser Spieler führt (das nächste, wenn es mehrere sind).</summary>
    private ServerEntity? LedAnimal(PlayerSession s) => _entities.All.Where(e => !e.Removed && e.LedBy == s.Id)
        .MinBy(e => (e.Body.Position - s.Position).Length);

    private void Lead(ServerEntity e, PlayerSession? by)
    {
        e.LedBy = by?.Id;
        if (e.Brain is { } b) (b.WanderTarget, b.FleeTime, b.TargetPlayer, b.FightTime) = (null, 0, null, 0);
        ShowHarness(e);
    }

    /// <summary>Rechtsklick auf ein Tier: Halfter anlegen, führen und stehen lassen, mit Umschalt abnehmen. Gibt zurück, ob es das war.</summary>
    private bool UseHalter(PlayerSession s, ServerEntity e, CreatureDef def, CreatureBrain b, bool shift)
    {
        ushort held = s.Inventory.SelectedStack.Id;
        if (e.Berth is not null) // steht an Bord (Content/Animals): Halfter oder Seil bindet es los
        {
            if (held is not (ItemIds.Halter or ItemIds.Rope)) return false;
            Untie(s, e);
            return true;
        }
        if (!e.Harnessed)
        {
            if (held != ItemIds.Halter) return false;
            void Say(string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
            string name = Livestock.Name(def.Kind, b.Variant);
            if (Livestock.IsYoungOf(def.Kind, b.Variant)) { Say($"{name}: noch zu klein für das Halfter."); return true; }
            if (Draft.Strength(def.Kind, b.Variant) <= 0) { Say($"{name}: trägt kein Halfter."); return true; }
            if (!b.Tame) { Say($"{name}: noch wild. Erst muss das Tier bei dir gefressen haben."); return true; }
            s.Inventory.TakeOne(s.Inventory.Selected);
            SendInventory(s);
            e.Harnessed = true;
            EmitSound(Audio.Sound.Halter, e.Body.Position + new Vec3d(0, def.Height * 0.7, 0));
            Lead(e, s);
            return true;
        }
        bool done = false;
        DraftGinUse(s, e, shift, ref done);
        if (!done) DraftPlowUse(s, e, shift, ref done);
        if (done) return true;
        if (shift)
        {
            (e.Harnessed, e.Work, e.WorksAt) = (false, DraftWork.None, null);
            EmitSound(Audio.Sound.Halter, e.Body.Position + new Vec3d(0, def.Height * 0.7, 0), 0.8f, 0.9f);
            Lead(e, null);
            GiveOrDrop(s, ItemIds.Halter, 1, e.Body.Position + new Vec3d(0, def.Height / 2, 0));
            return true;
        }
        if (held != 0 && held != ItemIds.Halter) return false; // Eimer, Futter und Messer wirken wie bei jedem anderen Tier
        Lead(e, e.LedBy == s.Id ? null : s);
        return true;
    }

    /// <summary>Ein Takt eines Tiers im Halfter. Gibt false zurück, wenn es frei herumläuft wie jedes andere.</summary>
    private bool TickDraft(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        bool done = false;
        DraftGinStep(e, def, b, ref done);
        if (!done) DraftPlowStep(e, def, b, ref done);
        if (done) return true;
        if (e.LedBy is not { } pid) return false;
        if (!_players.TryGetValue(pid, out var p) || p.Dead || (p.Position - e.Body.Position).Length > Draft.LeadBreakAway)
        {
            Lead(e, null);
            return false;
        }
        WalkTo(e, b, p.Position, Draft.LeadFollow, def.WalkSpeed, def.RunSpeed * 0.8);
        return true;
    }

    /// <summary>Geht auf eine Stelle zu und bleibt im Abstand <paramref name="stop"/> stehen; je weiter weg, desto schneller, bis <paramref name="fastest"/>.</summary>
    private void WalkTo(ServerEntity e, CreatureBrain b, Vec3d goal, double stop, double slowest, double fastest)
    {
        double dx = goal.X - e.Body.Position.X, dz = goal.Z - e.Body.Position.Z;
        double dist = System.Math.Sqrt(dx * dx + dz * dz);
        double wishX = 0, wishZ = 0, speed = 0;
        if (dist > stop)
        {
            (wishX, wishZ) = (dx / dist, dz / dist);
            speed = System.Math.Clamp((dist - stop) * 2.5, slowest, fastest);
            e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
        }
        Move(e, b, wishX, wishZ, speed);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Trägt es ein Halfter, wer führt es, was arbeitet es, wo steht es?</summary>
    public (bool Harnessed, int? LedBy, DraftWork Work, Vec3d At)? DraftForTest(int entityId)
    {
        (bool, int?, DraftWork, Vec3d)? result = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entityId) is { Removed: false } e) result = (e.Harnessed, e.LedBy, e.Work, e.Body.Position);
        });
        return result;
    }

    /// <summary>Legt einem Tier das Halfter an und macht es zahm, ohne Gegenstand und ohne Klick.</summary>
    public void HarnessForTest(int entityId) => RunOnTick(() =>
    {
        if (_entities.Get(entityId) is not { Brain: { } b } e) return;
        (b.Tame, e.Harnessed) = (true, true);
        ShowHarness(e);
    });
}
