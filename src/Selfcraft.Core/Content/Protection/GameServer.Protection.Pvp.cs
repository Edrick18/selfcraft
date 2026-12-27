using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;

namespace Selfcraft.Core.Server;

// Paket Protection: Spieler gegen Spieler (Vintage Story: AllowPvP, mit /pvp abschaltbar).
public sealed partial class GameServer
{
    /// <summary>
    /// Ein Besucher darf in der Welt nichts schlagen, schießen oder benutzen (Vintage Story: Rolle suvisitor). Setzen, Abbauen und Rechtsklick auf Blöcke
    /// lehnen selbst ab (<see cref="MayTouch"/>), damit das Spiel den richtigen Block zurückbekommt.
    /// </summary>
    private bool VisitorKeptFrom(PlayerSession s, IMessage msg)
    {
        if (!IsUse(msg) || msg is PlaceBlockMsg or BreakBlockMsg or UseBlockMsg or EatMsg || !IsVisitor(s)) return false;
        Deny(s, "Als Besucher darfst du hier nichts anfassen.");
        return true;
    }

    /// <summary>Hieb mit der Hand oder Waffe auf einen Mitspieler; Schild und Rüstung wirken wie gegen Tiere.</summary>
    private void StrikePlayer(PlayerSession s, int targetId)
    {
        if (!PvpOn || !_players.TryGetValue(targetId, out var other) || other == s || other.Dead) return;
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        var weapon = Items.ItemRegistry.Tool(s.Inventory.SelectedStack);
        var gun = Items.GunStats.Of(s.Inventory.SelectedStack, _guns);
        var strike = Combat.StrikeOf(s.Inventory.SelectedStack, gun);
        if (Melee.Gap(s.Position, eye.Y, other.Position, PlayerBody.HalfWidth, PlayerBody.Height) > strike.Blow.Reach + Melee.Slack) return;
        if (!Melee.Sees(_world, eye, Items.Hunting.Direction(s.Yaw, s.Pitch), other.Position, PlayerBody.HalfWidth, PlayerBody.Height)) return;

        s.AttackCooldown = strike.Blow.Seconds - AttackSlack;
        if (weapon is not null) WearSelected(s);
        EmitSound(Sounds.Struck(weapon, gun is { Stab: > 0 }), other.Position + new Vec3d(0, PlayerBody.Height / 2, 0));
        s.Vitals.Exert(Vitals.AttackSatiety);
        HurtPlayer(other, (float)(strike.Damage * ClassFactor(s, Content.Classes.ClassStat.Melee)), DamageCause.Player, s.Position, strike.Type, strike.Blow.Level);
    }

    /// <summary>Pfeil, Bolzen, Speer, Schleuderstein oder Wurfgeschoss eines Mitspielers (nur bei PvP; Schneebälle: Content/Thrown).</summary>
    private void ShotHitsPlayer(ServerEntity e, PlayerSession target, Vec3d at, Vec3d dir)
    {
        var shot = e.Shot!;
        float damage = shot.Damage;
        // Schleuderstein und Granaten verhalten sich wie an einem Hindernis (Content/Thrown), alles andere steckt und fällt herunter
        if (!ThrownImpact(e, null, at, dir, null))
        {
            _entities.Remove(e);
            EmitSound(Sound.ArrowThud, at);
            _players.TryGetValue(shot.Shooter, out var shooter);
            if (shot.Info.Line > 0 && shooter is { Dead: false }) ReturnHarpoon(at, e.Yaw, e.Item, shot);
            else if (_rng.NextDouble() >= shot.Info.BreakOnCreature && WearShot(e.Item, shooter) is { } back) SpawnDroppedItem(at - dir * 0.4, back, RandomToss(1.0), 0.5);
        }
        if (damage > 0) HurtPlayer(target, damage, DamageCause.Player, target.Position - dir, shot.Type, shot.Info.Level, shot: true);
    }
}
