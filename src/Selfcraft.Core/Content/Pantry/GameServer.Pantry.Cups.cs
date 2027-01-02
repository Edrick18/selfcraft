using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket Pantry: Becher trinken, das Kaffeegedeck, Schokolade in der Hitze, Formen in der Kälte, und Gegorenes, das sauer wird.</summary>
public sealed partial class GameServer
{
    /// <summary>Aus <see cref="PantryPack.Tick"/>.</summary>
    internal void PantryTick()
    {
        if (_tickCount % TicksPerSecond == 11) TickPantryPlants();
    }

    /// <summary>So viele Stunden Müdigkeit nimmt ein Becher je Stärke (<see cref="PantryCup.Awake"/>).</summary>
    public const double AwakeShare = 0.75;

    /// <summary>Ein Becher Kaffee oder Trinkschokolade: macht munter und wärmt.</summary>
    private void DrinkPantry(PlayerSession s, PantryCup cup, float good = 1)
    {
        var groups = new float[ItemRegistry.FoodGroupCount];
        groups[(int)cup.Group] = cup.Satiety * good;
        s.Vitals.Eat(cup.Satiety * good, groups);
        s.Tiredness = (float)System.Math.Max(0, s.Tiredness - cup.Awake * AwakeShare);
        if (s.Vitals.BodyTemperature < Vitals.NormalBodyTemperature) s.Vitals.BodyTemperature = (float)System.Math.Min(Vitals.NormalBodyTemperature, s.Vitals.BodyTemperature + cup.Warmth);
        s.EatCooldown = 0.8;
        EmitSound(Sound.Drink, s.Position + new Vec3d(0, 1.4, 0));
        SendStats(s);
    }

    /// <summary>Was das Paket beim Essen selbst regelt: Becher und die Salatschüssel. Falsch: wie jedes andere Essen.</summary>
    private bool EatPantry(PlayerSession s, byte slot, ItemStack stack)
    {
        if (stack.Id == PantryIds.Salad)
        {
            var meal = Faded(stack, Cooking.NourishmentOf(stack));
            s.Vitals.Eat(meal.Satiety, meal.Groups);
            s.EatCooldown = 0.8;
            s.Inventory.Take(slot, 1);
            GiveOrDrop(s, new ItemStack(ItemIds.Bowl, 1), s.Position, send: false);
            EmitSound(Sound.Eat, s.Position + new Vec3d(0, 1.4, 0));
            SendInventory(s);
            SendStats(s);
            return true;
        }
        if (PantryRules.CupOf(stack.Id) is not { } cup) return false;
        s.Inventory.Take(slot, 1);
        DrinkPantry(s, cup, Farming.Goodness(stack, _calendar.TotalDays * Farming.MinutesPerDay, _info.Settings.FoodSpoilSpeed));
        GiveOrDrop(s, new ItemStack(ItemIds.Cup, 1), s.Position, send: false);
        SendInventory(s);
        return true;
    }

    /// <summary>Das Gedeck mit drei Tassen: aus Kanne oder Becher einschenken, mit leerer Hand trinken.</summary>
    private void UseCupSet(PlayerSession s, BlockContainer c, ItemStack held)
    {
        int[] cups = PantryLook.CupsIn(c.Setting);
        int free = Array.IndexOf(cups, 0);
        if (held.IsEmpty)
        {
            int full = Array.FindIndex(cups, x => x > 0);
            if (full < 0) { Reply(s, "Die Tassen sind leer. Mit Kaffeekanne, Espressokocher oder einem vollen Becher einschenken."); return; }
            if (s.EatCooldown > 0) return;
            DrinkPantry(s, PantryRules.Cups[cups[full] - 1]);
            cups[full] = 0;
        }
        else if (free < 0) { Reply(s, "Alle drei Tassen sind voll."); return; }
        else if (PantryIds.IsCup(held.Id))
        {
            cups[free] = held.Id - PantryIds.CupMild + 1;
            SwapOneHeld(s, new ItemStack(ItemIds.Cup, 1));
            EmitSound(Sound.Pour, c.Pos.Center, 0.6f, 1.5f);
        }
        else
        {
            var b = BrewLook.Of(held.Extra);
            if (b.Cups == 0) { Reply(s, "Die Kanne ist leer."); return; }
            int sort = PantryRules.CupFrom(PantryIds.GearOf(held.Id), b.Sort) - PantryIds.CupMild + 1;
            for (int i = 0; i < cups.Length && b.Cups > 0; i++)
                if (cups[i] == 0) (cups[i], b) = (sort, b with { Cups = b.Cups - 1, Sort = b.Cups == 1 ? 0 : b.Sort });
            s.Inventory.SetSlot(s.Inventory.Selected, held with { Extra = b.Pack() });
            EmitSound(Sound.Pour, c.Pos.Center, 0.8f, 1.35f);
        }
        c.Setting = cups[0] | cups[1] << 3 | cups[2] << 6;
    }

    /// <summary>Ein Liter aus dem Essigeimer in der Hand (GameServer.Walls.cs).</summary>
    private void SpendVinegar(PlayerSession s)
    {
        var held = s.Inventory.SelectedStack;
        s.Inventory.SetSlot(s.Inventory.Selected, Barrels.Left(held, Barrels.LitersIn(held) - 1));
        EmitSound(Sound.Pour, s.Position + new Vec3d(0, 1, 0), 0.4f, 1.6f);
        SendInventory(s);
    }

    // ---------------- Hitze und Kälte ----------------

    /// <summary>Was sich mit der Temperatur ändert: Schokolade und gegossene Formen (<see cref="TickMelting"/>).</summary>
    private static bool FeelsHeat(ushort id) => PantryRules.IsChocolate(id) || PantryIds.IsFullMold(id);

    /// <summary>
    /// Über <see cref="PantryRules.MeltsFrom"/> °C wird Schokolade weich und ist nach <see cref="PantryRules.MeltSoftHours"/> Stunden geschmolzen; in der Kühle wird sie
    /// wieder fest. Eine gegossene Form wird auch im Kühlschrank oder im Gepäck fest. Wahr, wenn man es sieht.
    /// </summary>
    private static bool FeelHeat(ref ItemStack s, double t, double minutes)
    {
        var before = s;
        if (PantryIds.IsFullMold(s.Id))
        {
            var m = MoldLook.Of(s.Extra & MoldBits);
            if (m.Firm >= MoldLook.Done || m.Sort <= 1 && !PantryIds.Is(s.Id, PantryGear.LoafMoldFull) && t >= PantryRules.SetBelow) return false;
            double step = MoldHours(s.Id) * 60 / MoldLook.Done, passed = (s.Extra >> 11) + minutes;
            int more = (int)(passed / step);
            m = m with { Firm = System.Math.Min(MoldLook.Done, m.Firm + more) };
            if (m.Firm >= MoldLook.Done && PantryIds.Is(s.Id, PantryGear.LoafMoldFull)) m = m with { Molasses = System.Math.Min(PantryRules.TrayLiters, m.Molasses + PantryRules.MolassesPerLoaf) };
            s = s with { Extra = m.Pack() | (m.Firm >= MoldLook.Done ? 0 : (int)(passed - more * step)) << 11 };
            return more > 0;
        }
        int soft = (int)(PantryRules.MeltSoftHours * 60);
        if (t < PantryRules.MeltsFrom) { s = s with { Extra = System.Math.Max(0, s.Extra - (int)System.Math.Ceiling(minutes)) }; return before.Extra > 0 && s.Extra == 0; }
        int warm = s.Extra + (int)System.Math.Ceiling(minutes);
        if (warm < soft) { s = s with { Extra = warm }; return before.Extra == 0; }
        ushort molten = PantryRules.Molten(s.Id);
        s = new ItemStack(molten, PantryIds.IsPraline(s.Id) ? (s.Count + 1) / 2 : s.Count, s.Data); // zwei Pralinen sind so viel wie eine Tafel
        return true;
    }

    // ---------------- Was sauer wird ----------------

    /// <summary>Verdorbenes Gegorenes im Gefäß wird Essig statt fort zu sein. Falsch: Es war nichts Gegorenes.</summary>
    private static bool TurnsSour(BlockContainer c, int slot)
    {
        var tank = c.Slots[slot];
        if (!PantryRules.Sours(tank.Id)) return false;
        if (c.Kind == PantryIds.Kind) SourCrock(c);
        else c.Slots[slot] = new ItemStack(PantryIds.VinegarLiquid, tank.Count);
        return true;
    }

    /// <summary>Ebenso im Eimer; null: kein Gegorenes.</summary>
    private static ItemStack? SouredBucket(ItemStack bucket) => PantryRules.Sours(Barrels.LiquidIn(bucket.Id)) ? Barrels.Bucket(PantryIds.VinegarLiquid, Barrels.LitersIn(bucket)) : null;
}
