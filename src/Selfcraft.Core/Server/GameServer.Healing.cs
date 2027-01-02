using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Heilmittel anwenden (Verbände, Umschläge, Salben, Tränke): <see cref="Healing"/>; bei sich selbst und bei anderen Spielern (<see cref="HealingOthers"/>).</summary>
public sealed partial class GameServer
{
    private void HandleHeal(PlayerSession s, byte slot, ItemStack stack, HealInfo heal)
    {
        // ohne Verletzung (volles Leben) bleibt es liegen, wie beim Essen mit vollem Bauch
        if (!s.Vitals.CanHeal) return;
        s.EatCooldown = Healing.Pause;
        s.Vitals.ApplyHeal(heal);
        if (stack.Id == ItemIds.SprayBandage) SprayAround(s, heal);
        if (heal.Alcohol > 0) s.Vitals.Drunk = System.Math.Min(1, s.Vitals.Drunk + heal.Alcohol);
        EmitSound(Healing.SoundOf(ItemRegistry.Get(stack.Id)), s.Position + new Vec3d(0, 1.4, 0)); // Verband raschelt, Salbe schmiert, Tee gluckert
        SpendHealing(s, slot, heal);
        SendStats(s);
    }

    /// <summary>
    /// Das Heilmittel im Feld <paramref name="slot"/> ist angewendet: ein Stück weg (der Verbandskasten nutzt sich ab), das Hinterlassene (die Schüssel
    /// der Wundsalbe) geht an <paramref name="s"/>, den Anwender, und er bekommt sein Inventar neu.
    /// </summary>
    private void SpendHealing(PlayerSession s, byte slot, HealInfo heal)
    {
        var used = s.Inventory[slot];
        if (heal.Uses > 1) s.Inventory.Wear(slot); // der Verbandskasten hält so viele Anwendungen
        else s.Inventory.Take(slot, 1);
        if (heal.Leftover != 0) GiveOrDrop(s, Content.TinCups.Like(used, Clays.Like(used, new ItemStack(heal.Leftover, 1))), s.Position, send: false);
        SendInventory(s);
    }

    /// <summary>
    /// Ein Verband, Umschlag oder eine Salbe bei einem anderen Spieler anwenden (<see cref="HealOtherMsg"/>). Nichts davon ist dem Spiel des Anwenders zu glauben:
    /// geprüft wird, dass er lebt und nicht in der Pause ist, das Feld stimmt und ein Heilmittel dieser Art enthält (<see cref="HealingOthers.CanTreat(ItemDef)"/>),
    /// dass das Ziel ein anderer, verbundener, lebender Spieler ist, nicht weiter als <see cref="HealingOthers.ServerReach"/> entfernt (Standorte laut Server)
    /// und ohne Wand dazwischen (<see cref="SightClear"/>), und dass es verletzt ist (bei vollem Leben bleibt alles liegen). Dann wirkt das Heilmittel beim Ziel;
    /// Verbrauch und Hinterlassenes gehen an den Anwender; der Klang ist beim Ziel zu hören. Keine Meldung, kein Fenster.
    /// </summary>
    private void HandleHealOther(PlayerSession s, int targetId, byte slot)
    {
        if (s.Dead || slot >= Inventory.FirstContent || s.EatCooldown > 0) return; // nur was in der Hand liegt; die Nummern dahinter wandern mit den Taschen
        if (targetId == s.Id || !_players.TryGetValue(targetId, out var target) || target.Dead) return; // nur ein anderer, der da ist und lebt
        var stack = s.Inventory[slot];
        if (stack.IsEmpty || !ItemRegistry.Exists(stack.Id)) return;
        var def = ItemRegistry.Get(stack.Id);
        if (def.Heal is not { } heal || !HealingOthers.CanTreat(def)) return; // Tee, Tinktur, Trank und Kräuter nur für sich selbst
        if ((target.Position - s.Position).Length > HealingOthers.ServerReach) return;
        if (!SightClear(s, target)) return; // nicht durch Wände: abgewiesen wie bei zu großem Abstand, nichts wird verbraucht
        if (!target.Vitals.CanHeal) return;
        s.EatCooldown = Healing.Pause;
        target.Vitals.ApplyHeal(heal);
        if (stack.Id == ItemIds.SprayBandage) SprayAround(target, heal);
        if (heal.Alcohol > 0) target.Vitals.Drunk = System.Math.Min(1, target.Vitals.Drunk + heal.Alcohol);
        EmitSound(Healing.SoundOf(def), target.Position + new Vec3d(0, 1.4, 0)); // beim Ziel: Verband raschelt, Salbe schmiert
        SpendHealing(s, slot, heal);
        SendStats(target);
        SendStats(s);
    }

    /// <summary>
    /// Ist die Sicht frei von den Augen des Anwenders <paramref name="healer"/> bis zur Brust des Ziels (<see cref="HealingOthers.ChestHeight"/> über seinen
    /// Füßen)? Dieselbe Regel wie bei Schüssen (<see cref="BlockRegistry.IsSolid"/>) und beim Zielen im Spiel: ein fester Block auf dem Weg versperrt sie;
    /// Luft, Pflanzen, Wasser und alles, was nicht fest ist, lassen sie durch.
    /// </summary>
    private bool SightClear(PlayerSession healer, PlayerSession target)
    {
        var eye = healer.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        var delta = target.Position + new Vec3d(0, HealingOthers.ChestHeight, 0) - eye;
        double length = delta.Length;
        if (length < 1e-6) return true; // übereinander: da ist nichts dazwischen
        return VoxelRaycast.Cast(_world, eye, delta * (1 / length), length, BlockRegistry.IsSolid) is null;
    }

    /// <summary>
    /// Allen anderen melden, wie voll das Leben eines Spielers ist (<see cref="PlayerHealthMsg"/>), damit sie beim Zielen mit einem Heilmittel wissen, wer verletzt
    /// ist. Läuft jeden Schritt hinter dem Überleben, schickt aber nur, wenn sich der Wert geändert hat: sofort, wenn aus gesund verletzt wird oder umgekehrt
    /// (oder wer stirbt oder aufsteht), sonst höchstens einmal je Sekunde, denn das Leben kriecht bei Heilung und Hunger in kleinen Schritten.
    /// </summary>
    private void TickHealth()
    {
        foreach (var s in _players.Values)
        {
            byte now = s.Dead ? (byte)0 : HealingOthers.FractionByte(s.Vitals.Health, s.Vitals.MaxHealth);
            if (now == s.HealthSent) continue;
            bool flips = HealingOthers.NeedsHealing(now) != HealingOthers.NeedsHealing(s.HealthSent);
            if (!flips && _tickCount - s.HealthSentTick < TicksPerSecond) continue;
            s.HealthSent = now;
            s.HealthSentTick = _tickCount;
            foreach (var other in _players.Values)
                if (other.Id != s.Id) other.Conn.Send(new PlayerHealthMsg(s.Id, now));
        }
    }

    /// <summary>Für Tests: Leben setzen, damit sich ein Heilmittel anwenden lässt.</summary>
    public void SetHealthForTest(string name, float health) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s) { s.Vitals.Health = System.Math.Clamp(health, 0.5f, s.Vitals.MaxHealth); SendStats(s); }
    });

    /// <summary>Für Tests: alle Blöcke im Quader von <paramref name="from"/> bis <paramref name="to"/> (beide Ecken eingeschlossen) auf <paramref name="id"/> setzen.</summary>
    public void FillForTest(BlockPos from, BlockPos to, ushort id) => RunOnTick(() =>
    {
        for (int x = System.Math.Min(from.X, to.X); x <= System.Math.Max(from.X, to.X); x++)
        for (int y = System.Math.Min(from.Y, to.Y); y <= System.Math.Max(from.Y, to.Y); y++)
        for (int z = System.Math.Min(from.Z, to.Z); z <= System.Math.Max(from.Z, to.Z); z++)
        {
            var pos = new BlockPos(x, y, z);
            _world.SetByPlayer(pos, id);
            BroadcastBlock(pos, id);
        }
    });
}
