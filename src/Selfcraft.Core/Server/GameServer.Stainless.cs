using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Moderne, Gruppe „Edelstahl“ (<see cref="Stainless"/>): Gefriertruhe, Tank und das Speiseeis. Wie kalt es in einer Truhe ist, steht in ihrem
/// Behälter (Temperature), ob sie Strom hat, in Lit. Aufgerufen wird alles aus GameServer.Modern.cs, das Kühlen aus
/// <see cref="TickSpoilage"/>. Frieren und Schmelzen stehen in GameServer.Icebox.cs.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Hinstellen, Benutzen, Abbauen ----------------

    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah. Kommt für jeden Block dran, also zuerst prüfen, ob er oder das Ding in der Hand gemeint ist.</summary>
    private bool UseStainless(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (Stainless.IsFreezer(id))
        {
            UseContainer(s, Stainless.FreezerMain(pos, id));
            return true;
        }
        if (!Stainless.IsTank(id)) return false;
        if (ContainerAt(pos) is { Kind: ContainerKind.Tank } c) UseTank(s, c);
        return true;
    }

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceStainless(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal)
    {
        switch (item)
        {
            case BlockIds.Freezer:
                id = Stainless.FreezerFor(pos, look, SteamFree);
                refusal = "Die Gefriertruhe braucht zwei freie Blöcke nebeneinander.";
                return true;
            case BlockIds.Tank:
                id = SteamFree(pos.Offset(0, 1, 0)) ? Facings.Make(BlockIds.Tank, look) : null;
                refusal = "Der Edelstahltank braucht zwei freie Blöcke übereinander.";
                return true;
        }
        return false;
    }

    /// <summary>Der Block steht; die zweite Hälfte dazusetzen.</summary>
    private void StainlessPlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        if (Stainless.IsFreezer(id))
        {
            SetSteamBlock(Stainless.FreezerOther(pos, id), Stainless.FreezerBlock(Modern.FacingOf(id), right: !Stainless.IsFreezerRight(id)));
            ContainerAt(pos); // gleich anlegen: sie kühlt auch leer
        }
        else if (Stainless.IsTank(id) && !Stainless.IsTankTop(id)) SetSteamBlock(pos.Offset(0, 1, 0), (ushort)(BlockIds.TankTop + Modern.FacingOf(id)));
    }

    /// <summary>Eine Hälfte ist weg: Die andere geht mit (ohne eigenen Fund), und was darin lag, fällt heraus; die Flüssigkeit läuft aus.</summary>
    private void StainlessRemoved(BlockPos pos, ushort removed)
    {
        bool freezer = Stainless.IsFreezer(removed);
        if (!freezer && !Stainless.IsTank(removed)) return;
        var other = freezer ? Stainless.FreezerOther(pos, removed) : pos.Offset(0, Stainless.IsTankTop(removed) ? -1 : 1, 0);
        ushort id = _world.GetBlock(other);
        bool pair = freezer ? Stainless.IsFreezerPair(pos, removed, id) : Stainless.IsTank(id) && Stainless.IsTankTop(id) != Stainless.IsTankTop(removed);
        if (pair) SetSteamBlock(other, BlockIds.Air);
        var main = freezer ? Stainless.FreezerMain(pos, removed) : Stainless.TankFoot(pos, removed);
        DropContainerContents(main);
        _bedPlug.Remove(main);
        _bedPowered.Remove(main);
        _openFreezers.Remove(main);
    }

    // ---------------- Tank ----------------

    /// <summary>Eimer und Becher am Tank wie am Fass; mit etwas anderem in der Hand geschieht nichts, der Stand steht am Rohr und beim Anschauen.</summary>
    private void UseTank(PlayerSession s, BlockContainer c)
    {
        var held = s.Inventory.SelectedStack;
        var inside = c.Slots[Stainless.TankSlot];
        if (Barrels.IsBucket(held.Id))
        {
            if (Stainless.UseBucket(c.Slots, held, LitersPerClick(s)) is not { } bucket)
            {
                Reply(s, held.Id == ItemIds.Bucket ? "Der Tank ist leer." : inside.Id == Barrels.LiquidIn(held.Id) ? "Der Tank ist voll." : $"Im Tank ist schon {Barrels.LiquidName(inside.Id)}.");
                return;
            }
            SwapOneHeld(s, bucket);
            EmitSound(Sound.Pour, c.Pos.Center);
        }
        else if (Content.TinCups.IsEmptyCup(held.Id))
        {
            ushort cup = HealingTinctures.ByLiquid(inside.Id)?.Cup ?? Drinks.ByLiquid(inside.Id)?.Cup ?? 0;
            if (cup == 0)
            {
                Reply(s, inside.IsEmpty ? "Der Tank ist leer." : "Das kann man so nicht trinken.");
                return;
            }
            c.Slots[Stainless.TankSlot] = inside.Count > 1 ? inside.WithCount(inside.Count - 1) : ItemStack.Empty;
            FillCup(s, cup, inside);
        }
        else return;
        SendInventory(s);
        UpdateViewers(c);
        Reply(s, $"Tank: {Stainless.TankLine(c.Slots)}.");
    }

    // ---------------- Gefriertruhe: Strom ----------------

    /// <summary>So viele Watt will die Truhe. Ein Kabel an einer der beiden Hälften genügt, wie beim Bett (<see cref="OutfitWatts"/>).</summary>
    private double StainlessWatts(BlockPos p, ushort id) =>
        Stainless.IsFreezer(id) && !OtherPartPlugged(Stainless.FreezerMain(p, id), p) ? Stainless.FreezerWatts : 0;

    /// <summary>Die Truhe bekommt ihren Strom, zweimal je Sekunde. Ob sie ihn hat, merkt sich wie beim Kühlschrank der Behälter (<see cref="ServeFridge"/>).</summary>
    private void ServeStainless(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (!Stainless.IsFreezer(id)) return;
        var main = Stainless.FreezerMain(p, id);
        if (share.Got > 0 && !OtherPartPlugged(main, p)) _bedPlug[main] = (p, _tickCount);
        if (share.Enough && share.Want > 0) _bedPowered[main] = _tickCount;
        bool power = _bedPowered.TryGetValue(main, out long at) && Lately(at);
        ushort first = _world.GetBlock(main);
        if (!Stainless.IsFreezerLeft(first)) return;
        var other = Stainless.FreezerOther(main, first);
        ushort second = _world.GetBlock(other);
        SetElectricBlock(main, first, Modern.With(first, power));
        if (Stainless.IsFreezerPair(main, first, second)) SetElectricBlock(other, second, Modern.With(second, power));
        if (ContainerAt(main) is not { } c || c.Lit == power) return;
        c.Lit = power;
        UpdateViewers(c);
    }

    /// <summary>Text im Fenster der Truhe: wie kalt es ist, dann das Netz der Hälfte, an der das Kabel hängt.</summary>
    private string FreezerInfo(BlockContainer c)
    {
        var at = c.Pos;
        ushort id = _world.GetBlock(at);
        if (_bedPlug.TryGetValue(c.Pos, out var plug) && Lately(plug.At)) at = plug.Part;
        else if (!_grid.ContainsKey(at) && Stainless.IsFreezer(id)) at = Stainless.FreezerOther(at, id);
        return $"{Stainless.Degrees(c.Temperature)}\n{ElectricInfo(at, _world.GetBlock(at))}";
    }

    /// <summary>Erste Zeile zum Strom im Fenster.</summary>
    private string? StainlessText(BlockPos p, ushort id, GridShare g) =>
        !Stainless.IsFreezer(id) ? null : g.Enough ? $"Kühlt, braucht {Watts(g.Want)}" : g.Got > 0 ? $"Kühlt nicht: zu wenig Strom, {Watts(g.Got)} von {Watts(g.Want)}" : "Kühlt nicht: kein Strom";

    // ---------------- Gefriertruhe: Kälte ----------------

    /// <summary>Alle zwei Sekunden, vor dem Verderben: Mit Strom wird es in den Truhen kälter, ohne langsam wärmer.</summary>
    private void ChillFreezers(double minutes)
    {
        foreach (var c in _containers.Values)
        {
            if (c.Kind != ContainerKind.Freezer) continue;
            double before = c.Temperature;
            c.Temperature = Stainless.Chill(before, StoreClimate(c.Pos).Temperature, c.Lit, minutes);
            if (System.Math.Round(before) != System.Math.Round(c.Temperature)) UpdateViewers(c);
        }
    }

    // ---------------- Deckel ----------------

    /// <summary>Truhen, deren Deckel offen steht: solange jemand hineinschaut.</summary>
    private readonly HashSet<BlockPos> _openFreezers = [];

    /// <summary>In jedem Takt.</summary>
    private void TickStainless()
    {
        foreach (var s in _players.Values)
            foreach (var at in ViewedBlocks(s)) if (Stainless.IsFreezerLeft(_world.GetBlock(at)) && _openFreezers.Add(at)) EmitSound(Sound.Lid, Middle(at), 0.7f, 0.85f);
        if (_openFreezers.Count == 0) return;
        foreach (var at in _openFreezers.ToArray())
        {
            if (_players.Values.Any(s => IsViewing(s, at))) continue;
            _openFreezers.Remove(at);
            if (Stainless.IsFreezerLeft(_world.GetBlock(at))) EmitSound(Sound.LidClose, Middle(at), 1, 0.85f); // fällt satt in die Dichtung
        }

        Vec3d Middle(BlockPos at) => (at.Center + Stainless.FreezerOther(at, _world.GetBlock(at)).Center) * 0.5;
    }

    /// <summary>Was alle von der Truhe sehen: Deckel, Strom und Temperatur, und bei offenem Deckel, was obenauf liegt.</summary>
    private ItemStack[] FreezerDisplay(BlockContainer c)
    {
        bool open = _openFreezers.Contains(c.Pos);
        var marker = Stainless.Marker(new FreezerView(open, c.Lit, (int)System.Math.Round(c.Temperature)));
        return open ? [marker, .. c.Slots.Where(s => !s.IsEmpty).Take(Stainless.SeenSlots).Select(s => IceCream.Is(s.Id) ? s with { Extra = 0 } : s)] : [marker];
    }

    // ---------------- Speiseeis ----------------

    /// <summary>Ein Eis oder weiche Eismasse löffeln; die Schüssel bleibt. Bei Hitze geht ein Eis auch mit vollem Bauch und erfrischt, bei Kälte fröstelt man davon.</summary>
    private void EatIceCream(PlayerSession s, byte slot, ItemStack ice)
    {
        var v = s.Vitals;
        bool frozen = IceCream.IsIce(ice.Id), refreshes = frozen && IceCream.Refreshes(s.Felt);
        var meal = Cooking.NourishmentOf(ice);
        if (!v.Eat(meal.Satiety, meal.Groups) && !(refreshes && v.Refreshed <= 0)) return; // satt: die Leiste zeigt es
        s.EatCooldown = 0.8;
        s.Inventory.Take(slot, 1);
        GiveOrDrop(s, Clays.Like(ice, new ItemStack(ItemIds.Bowl, 1)), s.Position, send: false);
        if (refreshes) v.Refreshed = (float)IceCream.RefreshSeconds;
        else if (frozen && s.Felt < IceCream.ChillyBelow) v.BodyTemperature = System.Math.Max(Vitals.MinBodyTemperature, v.BodyTemperature - (float)IceCream.Chill);
        EmitSound(Sound.Eat, s.Position + new Vec3d(0, 1.4, 0));
        SendInventory(s);
        SendStats(s);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Temperatur in der Truhe, ob sie Strom hat und ob ihr Deckel offen steht; null, wenn dort keine ist.</summary>
    public (double Temperature, bool Power, bool Open)? FreezerForTest(BlockPos pos)
    {
        (double, bool, bool)? result = null;
        RunOnTick(() => result = ContainerAt(pos) is { Kind: ContainerKind.Freezer } c ? (c.Temperature, c.Lit, _openFreezers.Contains(c.Pos)) : null);
        return result;
    }

    /// <summary>Die Truhe auf diese Temperatur bringen.</summary>
    public void SetFreezerForTest(BlockPos pos, double temperature) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { Kind: ContainerKind.Freezer } c) c.Temperature = temperature;
    });

    /// <summary>Wie lange ein Spieler noch erfrischt ist (Sekunden).</summary>
    public float RefreshedForTest(string name)
    {
        float left = 0;
        RunOnTick(() => left = _players.Values.FirstOrDefault(p => p.Name == name)?.Vitals.Refreshed ?? 0);
        return left;
    }
}
