using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Fische mit der Waffe erlegen, wie in Vintage Story: zustechen, werfen, schießen. Ein Treffer kostet Lebenspunkte (<see cref="FishDef.Health"/>),
/// der Schwarm stiebt davon; ein erlegter Fisch treibt als Gegenstand nach oben. Gezählt wird er wie jeder Fang (<see cref="CatchFish"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Ein Hieb oder Stich mit dem, was der Spieler in der Hand hat.</summary>
    private void StrikeFish(PlayerSession s, ServerEntity e)
    {
        var f = e.Fish!;
        var at = e.Body.Position;
        var weapon = ItemRegistry.Tool(s.Inventory.SelectedStack);
        var gun = GunStats.Of(s.Inventory.SelectedStack, _guns);
        double reach = PlayerAttackReach + (weapon?.ExtraReach ?? 0) + (gun?.Reach ?? 0) + Fishes.HitBox(f.Def, f.Size).Half;
        if ((at - (s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0))).Length > reach) return;
        s.AttackCooldown = ToolForms.AttackSeconds(weapon);
        if (weapon is not null) WearSelected(s);
        EmitSound(Sounds.Struck(weapon, gun is { Stab: > 0 }), at);
        DropFish(CountFish(s, HurtFish(e, s.Position, (weapon?.Damage ?? ItemRegistry.FistDamage) + (gun?.Stab ?? 0), s)), at);
    }

    /// <summary>
    /// Ein Treffer von <paramref name="from"/> her. Überlebt er, flieht er mit seinem Schwarm (am Haken kann er das nicht); sonst ist er aus der Welt
    /// und kommt als Gegenstand zurück.
    /// </summary>
    private ItemStack HurtFish(ServerEntity e, Vec3d from, float damage, PlayerSession? by = null)
    {
        if (e.Fish is not { } f || e.Removed) return default;
        LogStruck(by, f.Def.Name, damage * FishDef.Soft, f.Health);
        f.Health -= damage * FishDef.Soft;
        TellHurt(e);
        if (f.Mood != FishMood.Hooked) f.LuredBy = null; // vom Köder lässt er ab, vom Haken kommt er nicht los
        ScareFish(e, from);
        return f.Health > 0 ? default : CatchFish(e);
    }

    private void DropFish(ItemStack fish, Vec3d at)
    {
        if (!fish.IsEmpty) SpawnDroppedItem(at, fish, Vec3d.Zero, 0.5);
    }

    /// <summary>Für Tests: Leben eines Fischs, null, wenn es ihn nicht mehr gibt.</summary>
    public float? FishHealthForTest(int id)
    {
        float? result = null;
        RunOnTick(() => result = _entities.Get(id) is { Removed: false, Fish: { } f } ? f.Health : null);
        return result;
    }
}
