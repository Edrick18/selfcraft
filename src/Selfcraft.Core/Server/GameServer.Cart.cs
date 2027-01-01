using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Karren (Bronzezeit): mit Rechtsklick auf den Boden abstellen, Rechtsklick öffnet die Ladefläche (so groß wie eine Truhe),
/// Umschalt+Rechtsklick spannt ihn an (er folgt dann dem Spieler, oder dem Tier, das er gerade führt) oder löst ihn. Ein leerer Karren
/// lässt sich mit Linksklick wieder aufheben.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Abstand, ab dem ein angespannter Karren nachrollt, und ab dem er sich losreißt.</summary>
    private const double CartFollow = 2.2, CartBreakAway = 12, CartSpeed = 5.5;

    private void PlaceCart(PlayerSession s, BlockPos ground)
    {
        var at = ground.Offset(0, 1, 0);
        if (!BlockRegistry.Get(_world.GetBlock(at)).Replaceable || !BlockRegistry.IsSolid(_world.GetBlock(ground))) return;
        if (s.Inventory.SelectedStack.Id != ItemIds.Cart) return;
        s.Inventory.TakeOne(s.Inventory.Selected);
        SendInventory(s);
        var e = _entities.SpawnCart(new Vec3d(at.X + 0.5, at.Y, at.Z + 0.5), s.Yaw);
        e.Loot = new BlockContainer(default, ContainerKind.Cart);
    }

    private void UseCart(PlayerSession s, ServerEntity e, bool shift)
    {
        if ((e.Body.Position - s.Position).Length > PlayerAttackReach + 1.5) return;
        if (shift)
        {
            if (e.PulledBy == s.Id || AnimalBefore(e) is not null)
            {
                e.PulledBy = null;
                UnhitchCart(e);
                s.Conn.Send(new ChatMsg(ChatKind.Reply, "Karren abgespannt."));
            }
            else if (CartHorse(s, e) is { Brain: { } horse } animal) // GameServer.Draft.Plow.cs
            {
                HitchCart(e, animal);
                EmitSound(Audio.Sound.PlowHitch, e.Body.Position, 0.7f, 0.85f);
                s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Karren angespannt, {Livestock.Name(animal.Kind, horse.Variant)} zieht."));
            }
            else
            {
                e.PulledBy = s.Id;
                s.Conn.Send(new ChatMsg(ChatKind.Reply, "Karren angespannt."));
            }
            return;
        }
        e.Loot ??= new BlockContainer(default, ContainerKind.Cart);
        OpenLoot(s, e);
    }

    /// <summary>Linksklick auf einen Karren: leer wird er aufgehoben, sonst ein Hinweis.</summary>
    private void PickUpCart(PlayerSession s, ServerEntity e)
    {
        if ((e.Body.Position - s.Position).Length > PlayerAttackReach + 1.5) return;
        if (e.Loot is { IsEmpty: false })
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Der Karren ist nicht leer."));
            return;
        }
        CloseViewers(e.Id);
        UnhitchCart(e);
        _entities.Remove(e);
        GiveOrDrop(s, ItemIds.Cart, 1, e.Body.Position + new Vec3d(0, 0.5, 0));
    }

    /// <summary>Karren rollen aus, angespannte folgen ihrem Spieler oder Tier.</summary>
    private void TickCarts()
    {
        foreach (var e in _entities.All.Where(x => x.Kind == EntityKind.Cart).ToList())
        {
            var b = e.Body;
            if (!_world.IsLoaded((int)System.Math.Floor(b.Position.X), (int)System.Math.Floor(b.Position.Y), (int)System.Math.Floor(b.Position.Z))) continue;
            double wishX = 0, wishZ = 0, speed = 0;
            if (e.PulledBy is { } pid)
            {
                if (!_players.TryGetValue(pid, out var p) || p.Dead || (p.Position - b.Position).Length > CartBreakAway)
                {
                    e.PulledBy = null;
                    if (p is not null && !p.Dead) p.Conn.Send(new ChatMsg(ChatKind.Reply, "Der Karren hat sich losgerissen."));
                }
                else
                {
                    double dx = p.Position.X - b.Position.X, dz = p.Position.Z - b.Position.Z;
                    double dist = System.Math.Sqrt(dx * dx + dz * dz);
                    if (dist > CartFollow)
                    {
                        wishX = dx / dist;
                        wishZ = dz / dist;
                        speed = System.Math.Min(CartSpeed * 1.4, CartSpeed * (dist - CartFollow + 0.5));
                        e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
                    }
                }
            }
            else if (e.BehindAnimal is not null) (wishX, wishZ, speed) = FollowAnimal(e); // GameServer.Draft.Plow.cs
            if (speed == 0 && b.OnGround && b.Velocity.Length < 0.01 && b.Collides(_world, b.Position with { Y = b.Position.Y - 0.05 })) continue;
            // Eine ganze Stufe hinauf wie ein Tier (springen), damit er über unebenen Boden kommt; an den Geländern einer Hängebrücke nicht
            bool step = speed > 0 && b.OnGround && b.Collides(_world, b.Position + new Vec3d(wishX * 0.6, 0.55, wishZ * 0.6)) && _world.Spans.BridgeUnder(b.Position) is null;
            b.Step(_world, wishX, wishZ, speed, step, Dt, friction: 8);
            if (b.Collides(_world, b.Position)) b.Position = b.Position with { Y = System.Math.Floor(b.Position.Y) + 1 };
        }
    }

    /// <summary>Für Tests: Karren und ob er angespannt ist.</summary>
    public (int Id, Vec3d Position, bool Pulled)[] Carts()
    {
        (int, Vec3d, bool)[] result = [];
        RunOnTick(() => result = _entities.All.Where(e => e.Kind == EntityKind.Cart).Select(e => (e.Id, e.Body.Position, e.PulledBy is not null || e.BehindAnimal is not null)).ToArray());
        return result;
    }
}
