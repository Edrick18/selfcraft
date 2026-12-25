using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Koch-Plan, Schritt 2: der Lehmbackofen (Regeln und Zahlen in <see cref="Baking"/>).</summary>
public sealed partial class GameServer
{
    /// <summary>Feuer heizt auf; ist es aus, hält die Nachhitze und backt den Teig. Wahr, wenn sich etwas Sichtbares geändert hat.</summary>
    private bool TickOven(BlockContainer c, double dt)
    {
        double t = System.Math.Max(c.Temperature, Heat.Ambient);
        bool changed = false;
        if (c.Lit)
        {
            t = System.Math.Min(Baking.MaxTemperature, t + Baking.HeatPerSecond * dt);
            c.BurnLeft -= dt;
            if (c.BurnLeft <= 0)
            {
                if (c.BurnTotal > 0 && _rng.NextDouble() < FireRules.AshChance(c.BurnTotal))
                    DropAtMouth(c.Pos, new ItemStack(ItemIds.WoodAsh, 1));
                if (!c.Slots[Baking.FuelSlot].IsEmpty) BurnWood(c);
                else
                {
                    c.Lit = false;
                    c.BurnLeft = c.BurnTotal = 0;
                    bool hot = t >= Baking.BakeTemperature;
                    if (!hot) c.Timer = 0;
                    SetContainerBlock(c, hot ? BlockIds.ClayOvenHot : BlockIds.ClayOven);
                }
                changed = true;
            }
        }
        else if (c.Timer > 0 && t >= Baking.BakeTemperature)
        {
            // Die Temperatur sinkt gleichmäßig und erreicht die Backtemperatur, wenn die Nachhitze um ist
            double left = System.Math.Max(0, c.Timer - dt);
            t = Baking.BakeTemperature + (t - Baking.BakeTemperature) * left / c.Timer;
            c.Timer = left;
            double carry = c.Progress;
            changed = BakeDough(c, dt, Baking.FirstSlot, Baking.Slots, Baking.BakeSeconds, ref carry);
            c.Progress = carry;
            if (left <= 0)
            {
                SetContainerBlock(c, BlockIds.ClayOven);
                changed = true;
            }
        }
        else
        {
            c.Timer = 0;
            t = System.Math.Max(Heat.Ambient, t - Baking.CoolPerSecond * dt);
            if (Facings.Base(_world.GetBlock(c.Pos)) != BlockIds.ClayOven) SetContainerBlock(c, BlockIds.ClayOven);
        }
        c.Temperature = t;
        return changed;
    }

    /// <summary>Was aus Backofen oder Herd fällt (Asche, Inhalt alter Herde), fällt vor die Öffnung (dem Spieler entgegen); ist davor zugebaut, obenauf.</summary>
    private void DropAtMouth(BlockPos pos, ItemStack stack)
    {
        var (x, z) = Facings.Dir(Facings.Of(_world.GetBlock(pos)) + 2);
        var front = pos.Offset(x, 0, z);
        DropFromBlock(_world.GetBlock(front) == BlockIds.Air ? front : pos.Offset(0, 1, 0), stack);
    }

    /// <summary>
    /// Die <paramref name="count"/> Backplätze ab <paramref name="first"/> backen jeder für sich weiter, ein Teig braucht
    /// <paramref name="seconds"/>. <paramref name="carry"/> sammelt den Bruchteil des nächsten Backschritts der Pasteten und Kuchen.
    /// Wahr, wenn etwas fertig wurde.
    /// </summary>
    private static bool BakeDough(BlockContainer c, double dt, int first, int count, double seconds, ref double carry)
    {
        bool done = false;
        // Pasteten und Kuchen zählen in ganzen Stufen, weil ihr Extra schon die Füllung hält
        carry += dt / seconds * Pies.BakeSteps;
        int steps = (int)carry;
        carry -= steps;
        for (int i = first; i < first + count; i++)
        {
            var s = c.Slots[i];
            if (Pies.IsRaw(s.Id) && steps > 0)
            {
                int at = Pies.Step(s) + steps;
                if (at >= Pies.BakeSteps)
                {
                    c.Slots[i] = new ItemStack(Pies.Baked(s.Id), s.Count, 0, Pies.Content(s));
                    done = true;
                }
                else c.Slots[i] = Pies.WithStep(s, at);
            }
            if (Pies.IsRaw(s.Id) || !Baking.Bakes(s.Id)) continue;
            int progress = s.Extra + (int)System.Math.Ceiling(dt / seconds * Baking.Done);
            if (progress >= Baking.Done)
            {
                c.Slots[i] = new ItemStack(s.Id switch { ItemIds.Dough => ItemIds.Loaf, ItemIds.RawFillet => ItemIds.FriedFillet, _ => ItemIds.Malt }, s.Count); // Keimkorn darrt zu Malz
                done = true;
            }
            else c.Slots[i] = s with { Extra = progress };
        }
        return done;
    }

    private bool IgniteOven(PlayerSession s, BlockContainer c)
    {
        if (c.Slots[Baking.FuelSlot].IsEmpty)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Im Backofen liegt kein Feuerholz."));
            return false;
        }
        c.Lit = true;
        BurnWood(c);
        SetContainerBlock(c, BlockIds.ClayOvenLit);
        return true;
    }

    /// <summary>Das nächste Scheit verbrennen; jedes verlängert die Nachhitze.</summary>
    private void BurnWood(BlockContainer c)
    {
        var fuel = c.Slots[Baking.FuelSlot];
        c.Slots[Baking.FuelSlot] = fuel.WithCount(fuel.Count - 1);
        c.BurnLeft = c.BurnTotal = FireRules.FuelSeconds(fuel.Id);
        c.BurningFuel = fuel.Id;
        double hold = Baking.HoldHoursPerWood * SecondsPerGameHour;
        c.Timer = System.Math.Min(hold * Baking.MaxWood, c.Timer + hold);
    }

    /// <summary>Für Tests und den Probelauf: der Ofen ist sofort heiß und backt in der Nachhitze (statt erst zu heizen).</summary>
    public void HeatOvenForTest(BlockPos pos, double seconds = 120) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { Kind: ContainerKind.Oven } c) return;
        c.Temperature = 250;
        c.Timer = seconds;
        SetContainerBlock(c, BlockIds.ClayOvenHot);
    });

    /// <summary>Umschalt + Rechtsklick: ein Feuerholz, ein Teig, eine rohe Pastete, ein roher Kuchen oder ein Schub Keimkorn hinein.</summary>
    private bool FeedOven(PlayerSession s, BlockContainer c, ItemStack held)
    {
        if (held.Id != ItemIds.Firewood && !Baking.Bakes(held.Id) && !Hardening.WantsTemper(held)) return false;
        int slot = held.Id == ItemIds.Firewood ? Baking.FuelSlot : System.Array.FindIndex(c.Slots, Baking.FirstSlot, x => x.IsEmpty);
        if (slot < 0) return true; // alle Backplätze belegt
        var target = c.Slots[slot];
        if (slot == Baking.FuelSlot && target.Count >= Baking.MaxWood) return true;
        int n = System.Math.Min(held.Count, Baking.PerSpot(held.Id));
        var put = held.WithCount(n);
        s.Inventory.Take(s.Inventory.Selected, n);
        c.Slots[slot] = target.IsEmpty ? put : target.WithCount(target.Count + n);
        EmitPut(put.Id, c.Pos.Center);
        SendInventory(s);
        UpdateViewers(c);
        return true;
    }

    /// <summary>Zeile im Fenster des Backofens.</summary>
    private string OvenInfo(BlockContainer c)
    {
        double t = System.Math.Max(c.Temperature, Heat.Ambient);
        string tools = string.Join("\n", c.Slots.Skip(Baking.FirstSlot).Where(x => Hardening.HoldsHeat(x.Id)).Select(Hardening.Status)); // was darin anlässt
        if (tools.Length > 0) return tools;
        if (c.Lit || c.Timer <= 0 || t < Baking.BakeTemperature) return ""; // Feuer und Hitze zeigt das Fenster selbst
        var dough = c.Slots.Skip(Baking.FirstSlot).Where(x => Baking.Bakes(x.Id)).Select(x => $"{Baking.Percent(x)} %").ToList();
        return $"noch {c.Timer / SecondsPerGameHour:0.0} Spielstunden zum Backen"
               + (dough.Count > 0 ? " · Backt: " + string.Join(", ", dough) : "");
    }
}
