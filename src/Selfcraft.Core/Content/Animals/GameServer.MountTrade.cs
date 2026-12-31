using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Ein Reittier beim Schatzsucher kaufen (Content/Animals/MountTrade.cs)
public sealed partial class GameServer
{
    internal void BuyMount(int player, int cellX, int cellZ)
    {
        if (PlayerById(player) is not { Dead: false } s) return;
        void Say(string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
        if (TradingCamp(s, cellX, cellZ) is not { } camp) { Say("Zu weit vom Händler entfernt."); return; }
        if (!MountTrade.Sells(camp.Kind)) return;
        if (!MountTrade.HasTack(s.Inventory)) { Say("Der Schatzsucher gibt sein Tier nur her, wenn du Sattel und Zaumzeug dabeihast."); return; }
        if (TradeRules.Coins(s.Inventory) < MountTrade.Price) { Say($"Ein Reittier kostet {MountTrade.Price} Münzen."); return; }
        if (PlaceForMount(camp, s) is not { } spot) { Say("Vor dem Lager ist kein Platz für das Tier. Komm später wieder."); return; }
        // erst das Tier, dann das Geld: beides im selben Takt
        var e = SpawnAnimal(EntityKind.Wapiti, Livestock.Male, 0, spot, 0.6f, 0);
        e.Yaw = (float)System.Math.Atan2(spot.X - camp.Stand.X, spot.Z - camp.Stand.Z); // es schaut zum Lager
        e.Brain!.Tame = true;
        MakeMount(e).Tamed = true;
        ResendEntity(e);
        TradeRules.PayCoins(s.Inventory, MountTrade.Price);
        SendInventory(s);
        SendMounts();
        EmitSound(Sound.Pickup, camp.Counter.Center, 0.5f);
        var way = spot - s.Position;
        Say($"Abgemacht. Dein Reittier steht im {Compass((int)System.Math.Round(way.X), (int)System.Math.Round(way.Z))} vor dem Lager.");
    }

    /// <summary>
    /// Ein freier Platz acht bis fünfzehn Blöcke vom Händler, außerhalb seines Lagers: Boden unter den Hufen, Platz für den Körper, kein Wasser, freier Himmel.
    /// Zuerst auf der Seite, auf der der Käufer steht.
    /// </summary>
    private Vec3d? PlaceForMount(TradeCamp camp, PlayerSession s)
    {
        double start = System.Math.Atan2(s.Position.X - camp.Stand.X, s.Position.Z - camp.Stand.Z);
        for (int far = MountTrade.Nearest + 1; far <= MountTrade.Farthest; far++)
        for (int k = 0; k < 24; k++)
        {
            double turn = start + (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * System.Math.PI / 12;
            double x = System.Math.Floor(camp.Stand.X + System.Math.Sin(turn) * far) + 0.5, z = System.Math.Floor(camp.Stand.Z + System.Math.Cos(turn) * far) + 0.5;
            for (int step = 0; step <= 12; step++)
            {
                var spot = new Vec3d(x, System.Math.Floor(camp.Stand.Y + 0.01) + (step % 2 == 0 ? step / 2 : -(step + 1) / 2), z);
                var at = spot.ToBlockPos();
                if (BeyondEdge(spot) || !_world.IsLoaded(at.X, at.Y, at.Z) || camp.Contains(at) || MountBody.Collides(_world, spot) || !MountBody.Collides(_world, spot with { Y = spot.Y - 0.1 })
                    || BlockRegistry.IsLiquid(_world.GetBlock(at)) || BlockRegistry.IsLiquid(_world.GetBlock(at.Offset(0, -1, 0)))) continue;
                return spot;
            }
        }
        return null;
    }
}
