using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Vintage-Treue 6, „Feuer sichtbar“: Was in einem Behälter liegt und in der Welt zu sehen sein soll (Töpferware am Boden und in der
/// Brenngrube, Topf oder Tiegel auf der Feuerstelle), meldet der Server allen Spielern wie die Werkstücke. Statt an jeder Stelle, die
/// Inhalte ändert, eine Nachricht zu schicken, vergleicht er alle paar Ticks mit dem zuletzt Gemeldeten. Dabei zieht er auch die
/// Feuerholzstapel auf die Stufe nach, die zu ihrer Menge passt.
/// </summary>
public sealed partial class GameServer
{
    private const int DisplayEveryTicks = 5;

    private readonly Dictionary<BlockPos, ItemStack[]> _shown = new();

    /// <summary>Was der Behälter zeigt: leer, wenn nichts zu sehen ist.</summary>
    internal ItemStack[] DisplayOf(BlockContainer c)
    {
        switch (c.Kind)
        {
            case ContainerKind.GroundStorage:
            case ContainerKind.PitKiln:
                var ground = c.Slots.Take(ContainerRules.GroundSlots).ToArray();
                if (c.Work is { } work && work.Fits(ground)) return [.. ground, work.Pack()]; // dahinter, wie weit das Stück ist, an dem jemand arbeitet
                return ground.Any(s => !s.IsEmpty) ? ground : [];
            case ContainerKind.CastingMold: // die Form selbst, dahinter, was darin steht (GameServer.Casting.cs)
                if (c.Slots[0].IsEmpty) return [];
                if (!c.Slots[1].IsEmpty) return [c.Slots[0].WithCount(1), CastShown(c) ?? ItemStack.Empty, c.Slots[1].WithCount(1), SecondShown(c) ?? ItemStack.Empty];
                return CastShown(c) is { } cast ? [c.Slots[0].WithCount(1), cast] : [c.Slots[0].WithCount(1)];
            case ContainerKind.Forge: // zu sehen ist das Stück auf den Kohlen: an seiner Farbe sieht man, wie heiß es ist
                return ForgeDisplay(c);
            case ContainerKind.Campfire:
                var input = c.Slots[ContainerRules.InputSlot];
                if (!input.IsEmpty) return [OnTheFire(c, ContainerRules.InputSlot, ContainerRules.OutputSlot, Casting.ContentFirst, Cooking.MaxServings)];
                var output = c.Slots[ContainerRules.OutputSlot];
                return Cooking.IsFireVessel(output.Id) ? [output.WithCount(1)] : [];
            case ContainerKind.Oven:
                return OvenDisplay(c); // GameServer.Hearths.cs
            case ContainerKind.Bloomery:
                return BloomeryDisplay(c);
            case ContainerKind.Stove:
            {
                // Aufbau siehe Stoves: je Kochstelle das Stück oder Gefäß
                var shown = Enumerable.Repeat(ItemStack.Empty, Stoves.DisplayLength).ToArray();
                int servings = StationOf(c)?.Servings ?? Cooking.MaxServings;
                for (int pot = 0; pot < 2; pot++)
                {
                    var cooking = c.Slots[Stoves.PotInput(pot)];
                    var ready = c.Slots[Stoves.PotOutput(pot)];
                    shown[pot == 0 ? Stoves.DisplayPotA : Stoves.DisplayPotB] = !cooking.IsEmpty ? OnTheFire(c, Stoves.PotInput(pot), Stoves.PotOutput(pot), Stoves.ContentFirst(pot), servings)
                        : Cooking.IsFireVessel(ready.Id) ? ready.WithCount(1) : ItemStack.Empty;
                }
                return shown.Any(s => !s.IsEmpty) ? shown : [];
            }
            case ContainerKind.BreadBoard:
                return c.Slots.Any(s => !s.IsEmpty) ? c.Slots.ToArray() : [];
            case ContainerKind.TrophyFigure: // Paket Deko: die Figur, in Extra ihre Richtung
                return c.Setting > 0 ? [new ItemStack(_world.GetBlock(c.Pos), 1, Extra: c.Setting - 1)] : [];
            case ContainerKind.TrophyMount: // Paket Deko: was daran hängt
            case ContainerKind.ArmorStand: // die Teile, wie sie auf dem Ständer stecken (je Stelle und Schicht)
                var worn = c.Slots.Take(ArmorParts.PartSlots).ToArray();
                return worn.Any(s => !s.IsEmpty) ? worn : [];
            case ContainerKind.CellDrive: // die Zellen, je Schacht eine
                return c.Slots.Any(s => !s.IsEmpty) ? c.Slots.ToArray() : [];
            case ContainerKind.Still: // dahinter der Herd, auf dem sie steht: dort hängt der Krug höher
                if (c.IsEmpty) return [];
                return _world.GetBlock(c.Pos.Offset(0, -1, 0)) is var range && StillStand.IsRange(range) ? [.. c.Slots, new ItemStack(Stoves.Of(range)!.First, 1)] : c.Slots.ToArray();
            case ContainerKind.HouseDisplay: // Teller, Obstschale, Garderobe
            case ContainerKind.FruitPress:
            case ContainerKind.SaltPan:
            case ContainerKind.FlowerPot:
            case ContainerKind.Planter:
            case ContainerKind.Tank: // das Standrohr
                return c.Slots.Any(s => !s.IsEmpty) ? c.Slots.ToArray() : [];
            case ContainerKind.Barrel or ContainerKind.Bucket: // oben offen: man sieht hinein; dahinter, was darin entsteht
                return VesselDisplay(c, IceVessels.Of(c.Kind)!); // GameServer.IceVessels.cs
            case ContainerKind.Shelf: // je Stück ein Feld, dazu seine Lage (GameServer.ShelfSpace.cs)
                return ShelfDisplay(c);
            case ContainerKind.ToolWall or ContainerKind.Showcase or ContainerKind.BookShelf or ContainerKind.ScrollRack: // Ablagen: je Platz ein Feld
                return c.IsEmpty ? [] : c.Slots.ToArray();
            case ContainerKind.StrawBed or ContainerKind.ShroomBox or ContainerKind.NotchedLog: // Pilzzucht (GameServer.ShroomFarm.cs)
                return ShroomDisplay(c);
            case ContainerKind.SmokeRack:
                return RackDisplay(c);
            case ContainerKind.DryRack:
                return DryDisplay(c);
            case ContainerKind.SmokePan: // das Holz, das noch nicht glimmt
                return c.IsEmpty ? [] : [c.Slots[0]];
            case ContainerKind.Mill or ContainerKind.StampMill: // beim Pochwerk liegt es im Trog
                var grain = c.Slots[ContainerRules.MachineInSlot];
                var meal = c.Slots[ContainerRules.MachineOutSlot];
                return grain.IsEmpty && meal.IsEmpty ? [] : [grain, meal];
            case ContainerKind.Dummy: // Paket Furnish
                return DummyDisplay(c);
            case ContainerKind.Gomoku: // die Steine, je Kreuzung ein Feld
            case ContainerKind.Henbox or ContainerKind.Trough or ContainerKind.LargeTrough: // Eier und Futter (Models.HandFed.cs)
                return c.IsEmpty ? [] : c.Slots.ToArray();
            case ContainerKind.TripHammer: // nur für das Infofeld: was der Amboss davor aus gebrachten Barren macht
                return ContainerAt(PowerNet.HammerAnvil(c.Pos, _world.GetBlock(c.Pos))) is { Kind: ContainerKind.Anvil } anvil && RememberedRecipe(anvil) is { } wish
                    ? [wish.Output.WithCount(1)] : [];
            case Content.GardenIds.GrillKind or Content.GardenIds.RainBarrelKind: // Paket Garden (Models.Garden.cs)
                return c.IsEmpty ? [] : c.Slots.ToArray();
            case Content.SteelIds.PuddlingKind or Content.SteelIds.ConverterKind or Content.SteelIds.MoldKind: // Paket Steel
                return SteelDisplay(c);
            case >= Content.DyeingIds.KettleKind and <= Content.DyeingIds.MouldKind: // Paket Dyeing
                return DyeingDisplay(c);
            case Content.LeisureIds.TankKind or Content.LeisureIds.SnowmanKind: // Paket Leisure
                return LeisureDisplay(c);
            case Content.HearthIds.FireKind: // Paket Hearth
                return TileStoveDisplay(c);
            case Content.KilnIds.WheelKind or Content.KilnIds.FurnaceKind or Content.KilnIds.LehrKind or Content.KilnIds.MarverKind: // Paket Kiln
                return KilnDisplay(c);
            case Content.MusicIds.PlayerKind: // Paket Music: die Platte auf dem Teller
                return c.IsEmpty ? [] : c.Slots.ToArray();
            case Content.PantryIds.Kind: // Paket Pantry
                return PantryDisplay(c);
            case Content.PreserveIds.KettleKind or Content.PreserveIds.SeamerKind: // Paket Preserves
                return PreservesDisplay(c);
            case ContainerKind.RollingMill: // auch leer: beim Anschauen steht das Programm
                return MillDisplay(c);
            default:
                return [];
        }
    }

    private static bool SameDisplay(ItemStack[] a, ItemStack[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
            if (a[i].IsEmpty != b[i].IsEmpty || !a[i].IsEmpty && (a[i].Id != b[i].Id || a[i].Count != b[i].Count
                    || a[i].Hue != b[i].Hue || a[i].Extra != b[i].Extra && !Hardening.HoldsHeat(a[i].Id) && !GrowBags.IsLive(a[i].Id) // beim Geräucherten: wie dunkel es ist
                    || Content.PreserveIds.IsFilled(a[i].Id) && Content.Canning.OtherDate(a[i], b[i]) // Eingemachtes: das Infofeld nennt die Restzeit
                    || SpawnItems.Look(a[i]) != SpawnItems.Look(b[i]) // Pilzbrut: wie weit sie ist
                    || Hardening.Look(a[i]) != Hardening.Look(b[i]) // Metall: erst, wenn es sichtbar heller oder dunkler glüht
                    || Pies.IsBake(a[i].Id) && Pies.Content(a[i]) != Pies.Content(b[i]) // andere Füllung, anderes Bild
                    || a[i].Id == ItemIds.StorageCell && Cells.LevelOf(a[i]) != Cells.LevelOf(b[i]) // andere Lämpchen
                    || Barrels.LitersIn(a[i]) != Barrels.LitersIn(b[i]) || ArmorParts.IsPart(a[i].Id) && a[i].Data != b[i].Data)) return false; // Stand im Eimer, Abnutzung eines Teils
        return true;
    }

    private void TickDisplays()
    {
        if (_tickCount % DisplayEveryTicks != 0) return;
        foreach (var (pos, c) in _containers.ToList())
        {
            if (!_world.HasChunk(pos.Chunk)) continue;
            if (c.Kind == ContainerKind.FirewoodPile) SyncPile(c);
            else if (c.Kind == ContainerKind.CharcoalPile) ConvertOldCharcoal(c);
            else if (c.Kind == ContainerKind.GroundStorage && !_shown.ContainsKey(pos) && !c.IsEmpty) SyncGoods(c); // eben geladen: Haufen aus älteren Welten bekommen ihre heutige Höhe
            // Block ersetzt, Behälter noch nicht aufgeräumt: nichts mehr zeigen
            var items = ContainerRules.KindOf(_world.GetBlock(pos)) == c.Kind ? c.Kind == ContainerKind.Crafter ? CrafterDisplay(c)
                : c.Kind is ContainerKind.Crate or ContainerKind.MoldRack ? StowageDisplay(c) : c.Kind == ContainerKind.Cupboard ? CupboardDisplay(c) : c.Kind == ContainerKind.Freezer ? FreezerDisplay(c) : Icebox.Is(c.Kind) ? IceboxDisplay(c) : MachineTools.ToolOf(c.Kind) is { } tool ? ToolDisplay(c, tool)
                : c.Kind is ContainerKind.LogHive or ContainerKind.MagazineHive or ContainerKind.AutoHive ? HiveDisplay(c) : c.Kind == ContainerKind.Extractor ? ExtractorDisplay(c) : c.Kind == ContainerKind.Churn ? ChurnDisplay(c) : Content.Wool.WoolIds.IsKind(c.Kind) ? WoolDisplay(c) : Content.StudioIds.IsKind(c.Kind) ? StudioDisplay(c) : c.Kind == ContainerKind.Bellows ? BellowsDisplay(c) : c.Kind is ContainerKind.Thresher or ContainerKind.FieldWinch ? FieldDisplay(c) : DisplayOf(c) : [];
            bool had = _shown.TryGetValue(pos, out var old);
            if (items.Length == 0 && !had || had && SameDisplay(old!, items) && SameSpots(c)) continue;
            if (items.Length == 0) _shown.Remove(pos);
            else _shown[pos] = items;
            SendToAll(new DisplayMsg(pos, items, ShownSpots(c, items)));
        }
        TickAnvils();
        if (_shown.Count == 0) return;
        foreach (var pos in _shown.Keys.Where(p => !_containers.ContainsKey(p)).ToList())
        {
            _shown.Remove(pos);
            _shownSpots.Remove(pos);
            SendToAll(new DisplayMsg(pos, []));
        }
    }

    private void SendToAll(IMessage msg)
    {
        foreach (var p in _players.Values) p.Conn.Send(msg);
    }

    private void SendDisplays(PlayerSession s)
    {
        foreach (var (pos, items) in _shown) s.Conn.Send(new DisplayMsg(pos, items, _shownSpots.GetValueOrDefault(pos)));
        foreach (var (pos, v) in _anvilShown) s.Conn.Send(AnvilMessage(pos, v));
        foreach (var (pos, v) in _solderShown) s.Conn.Send(SolderStateMsg.Of(pos, v));
        foreach (var (pos, v) in _benchShown) s.Conn.Send(new BenchStateMsg(pos, v));
    }

    // ---------------- Amboss-Umbau, Teil A: was auf dem Amboss liegt ----------------

    /// <summary>Gemeldet wird neu, wenn sich Stück, Vorlage oder Würfel ändern oder die Temperatur um diese Stufe.</summary>
    private const double AnvilHeatStep = 25;

    private readonly Dictionary<BlockPos, AnvilView> _anvilShown = new();

    /// <summary>Was auf dem Amboss liegt, oder null.</summary>
    private AnvilView? AnvilViewOf(BlockContainer c)
    {
        var item = c.Slots[ContainerRules.AnvilInputSlot];
        if (item.IsEmpty) return null;
        var piece = PieceOn(c);
        return new AnvilView(item.WithCount(1), piece?.Recipe ?? -1, (byte[])(piece?.Voxels
            ?? (Hardening.HoldsHeat(item.Id) ? new byte[AnvilWork.Count] : Forging.StartVoxels(item.Id, AnvilSeed(c.Pos)))).Clone(), piece?.Turns ?? 0); // Fertiges zeigt sich als sein Körper
    }

    /// <summary>Zufall der Startform je Amboss (Luppe, Blasenstahl): die Vorschau und das Stück nach der Wahl sehen gleich aus.</summary>
    private static int AnvilSeed(BlockPos p) => p.X * 73856093 ^ p.Z * 19349663 ^ p.Y;

    private static bool SameAnvil(AnvilView a, AnvilView b) =>
        a.Item.Id == b.Item.Id && a.Recipe == b.Recipe && a.Turns == b.Turns && Hardening.Look(a.Item) == Hardening.Look(b.Item) && a.Voxels.AsSpan().SequenceEqual(b.Voxels)
        && (int)(Heat.Of(a.Item) / AnvilHeatStep) == (int)(Heat.Of(b.Item) / AnvilHeatStep);

    private static AnvilMsg AnvilMessage(BlockPos pos, AnvilView? v) =>
        v is null ? new AnvilMsg(pos, ItemStack.Empty, -1, []) : new AnvilMsg(pos, v.Item, v.Recipe, AnvilWork.Pack(v.Voxels), v.Turns);

    /// <summary>Den Amboss allen zeigen, wenn sich seit der letzten Meldung etwas geändert hat (auch sofort nach einem Schlag).</summary>
    private void ShowAnvil(BlockContainer c)
    {
        if (_catchingUp) return; // das holt TickAnvils nach
        var pos = c.Pos;
        var now = Anvils.Is(_world.GetBlock(pos)) ? AnvilViewOf(c) : null;
        bool had = _anvilShown.TryGetValue(pos, out var old);
        if (now is null && !had || had && now is not null && SameAnvil(old!, now)) return;
        if (now is null) _anvilShown.Remove(pos);
        else _anvilShown[pos] = now;
        SendToAll(AnvilMessage(pos, now));
    }

    private void TickAnvils()
    {
        foreach (var (pos, c) in _containers)
            if (c.Kind == ContainerKind.Anvil && _world.HasChunk(pos.Chunk)) ShowAnvil(c);
        if (_anvilShown.Count == 0) return;
        foreach (var pos in _anvilShown.Keys.Where(p => !_containers.ContainsKey(p)).ToList())
        {
            _anvilShown.Remove(pos);
            SendToAll(AnvilMessage(pos, null));
        }
    }

    /// <summary>Feuerholzstapel auf die Stufe setzen, die zu seiner Menge passt (nicht, solange er als Meiler glimmt).</summary>
    private void SyncPile(BlockContainer c)
    {
        ushort now = _world.GetBlock(c.Pos);
        if (!Piles.Is(now) || c.Slots[0].IsEmpty) return;
        ushort want = Piles.Block(c.Slots[0].Count);
        if (want == now) return;
        SetContainerBlock(c, want);
    }

    /// <summary>Für Tests: was der Server zuletzt als sichtbar gemeldet hat.</summary>
    public IReadOnlyDictionary<BlockPos, ItemStack[]> ShownForTest => _shown;
}
