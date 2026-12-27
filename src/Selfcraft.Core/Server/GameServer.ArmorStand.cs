using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Rüstungs-Baukasten: der Rüstungsständer, die zusammengebauten Stücke (<see cref="ArmorBook"/>) und ihre Abnutzung.</summary>
public sealed partial class GameServer
{
    private readonly ArmorBook _armorBook = new();

    /// <summary>Seit dem letzten Schreiben von armor.json geändert.</summary>
    private bool _armorBookDirty;

    /// <summary>Für Tests: woraus die zusammengebauten Stücke bestehen.</summary>
    public ArmorBook ArmorBuilds => _armorBook;

    private void LoadArmorBook(WorldStorage storage)
    {
        foreach (var b in storage.LoadArmorBook())
            _armorBook.Set(b.Handle, [.. b.Parts.Where(p => ArmorParts.IsPart(p.Id)).Select(p => new ItemStack(p.Id, 1, p.Wear))]);
    }

    /// <summary>
    /// Schreibt armor.json, wenn sich etwas geändert hat. Auch vor jedem Spielerstand: Der kann eine Stücknummer tragen, die die Datei
    /// noch nicht kennt (Verlassen zwischen zwei Speicherungen). Nach einem Absturz wäre das Stück sonst leer und seine Nummer würde
    /// neu vergeben.
    /// </summary>
    private void SaveArmorBookIfChanged()
    {
        if (!_armorBookDirty) return;
        _world.Storage.SaveArmorBook(_armorBook.All
            .Select(b => new SavedBuild { Handle = b.Key, Parts = [.. b.Value.Select(p => new SavedBuild.SavedPart { Id = p.Id, Wear = p.Data })] })
            .ToList());
        _armorBookDirty = false;
    }

    private void SendArmorBook(PlayerSession s)
    {
        foreach (var (handle, parts) in _armorBook.All) s.Conn.Send(new ArmorBuildMsg(handle, parts));
    }

    /// <summary>Teile eines Stücks ändern und allen melden. <paramref name="parts"/> danach nicht mehr verändern.</summary>
    private void SetBuild(int handle, ItemStack[] parts)
    {
        _armorBook.Set(handle, parts);
        _armorBookDirty = true;
        SendToAll(new ArmorBuildMsg(handle, parts));
    }

    /// <summary>Ein neues zusammengebautes Stück dieser Zone aus diesen Teilen.</summary>
    private ItemStack NewArmorPiece(ArmorPiece zone, ItemStack[] parts)
    {
        int handle = _armorBook.Add(parts);
        _armorBookDirty = true;
        SendToAll(new ArmorBuildMsg(handle, parts));
        return new ItemStack(ArmorParts.AssembledId(zone), 1, 0, handle);
    }

    // ---------------- Aufstellen und Abbauen ----------------

    /// <summary>
    /// Zwei Blöcke übereinander wie eine Tür, die Vorderseite zum Spieler. Den unteren Platz (frei, fester Grund) hat
    /// <see cref="HandlePlace"/> schon geprüft.
    /// </summary>
    private bool PlaceArmorStand(PlayerSession s, BlockPos pos, byte slot)
    {
        var top = pos.Offset(0, 1, 0);
        if (!WorldConstants.IsInsideHeight(top.Y) || !BlockRegistry.Get(_world.GetBlock(top)).Replaceable
            || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, top))) return false;
        int facing = (Doors.FacingFromYaw(s.Yaw) + 2) & 3;
        s.Inventory.TakeOne(slot);
        ushort lower = ArmorStands.Make(facing, upper: false), upper = ArmorStands.Make(facing, upper: true);
        _world.SetByPlayer(pos, lower);
        BroadcastBlock(pos, lower);
        _world.SetByPlayer(top, upper);
        BroadcastBlock(top, upper);
        return true;
    }

    /// <summary>Wird eine Hälfte entfernt, verschwindet die andere mit; was am Ständer steckte, fällt heraus.</summary>
    private void RemoveStandPartner(BlockPos pos, ushort removed)
    {
        var other = pos.Offset(0, ArmorStands.IsUpper(removed) ? -1 : 1, 0);
        ushort id = _world.GetBlock(other);
        if (!ArmorStands.Is(id) || ArmorStands.IsUpper(id) == ArmorStands.IsUpper(removed)) return;
        _world.SetByPlayer(other, BlockIds.Air);
        BroadcastBlock(other, BlockIds.Air);
        DropContainerContents(other);
    }

    // ---------------- Benutzen ----------------

    /// <summary>Rechtsklick, oben wie unten: ein Teil in der Hand wird angesteckt, ein ganzes Stück zerlegt, sonst geht das Fenster auf.</summary>
    private void UseArmorStand(PlayerSession s, BlockPos pos, ushort id)
    {
        if (ArmorStands.IsUpper(id)) pos = pos.Offset(0, -1, 0); // der Inhalt liegt unten
        if (ContainerAt(pos) is not { Kind: ContainerKind.ArmorStand } c) return;
        var held = s.Inventory.SelectedStack;
        if (!GoesOnStand(held))
        {
            UseContainer(s, pos);
            return;
        }
        if (!PutOnStand(s, c, held)) return;
        s.Inventory.Take(s.Inventory.Selected, 1);
        EmitSound(Sound.PlaceWood, pos.Center);
        SendInventory(s);
        UpdateViewers(c);
    }

    /// <summary>Ein Teil, ein zusammengebautes Stück oder eine frühere Metallrüstung.</summary>
    private bool GoesOnStand(ItemStack stack) => ArmorParts.IsPart(stack.Id) || ArmorParts.Of(stack, _armorBook).Count > 0;

    /// <summary>
    /// Ein Teil an seinen Platz stecken oder ein ganzes Stück zerlegen (nur für <see cref="GoesOnStand"/>). Wahr: Ein Stück des Stapels
    /// steckt jetzt am Ständer und muss beim Aufrufer weg. Falsch: nichts geändert, der Spieler hat den Grund bekommen.
    /// </summary>
    private bool PutOnStand(PlayerSession s, BlockContainer c, ItemStack stack)
    {
        if (ArmorParts.Info(stack.Id) is { } part)
        {
            var fit = ArmorParts.CanPlace(c.Slots, stack.Id);
            if (fit != ArmorFit.Ok) return !Reply(s, FitRefusal(c.Slots, part, fit));
            c.Slots[ArmorParts.Slot(part.Spot, part.Layer)] = stack.WithCount(1);
            return true;
        }
        return ArmorParts.Split(c.Slots, ArmorParts.Of(stack, _armorBook)) || !Reply(s, "Dafür müssen die Plätze am Ständer frei sein.");
    }

    /// <summary>Ganz kurz, was fehlt oder im Weg ist.</summary>
    private static string FitRefusal(ItemStack[] slots, ArmorPartInfo part, ArmorFit fit)
    {
        ItemStack At(ArmorLayer layer) => slots[ArmorParts.Slot(part.Spot, layer)];
        string Missing(ArmorForm form) => $"Darunter fehlt: {ArmorParts.PartName(part.Spot, form)}.";
        return fit switch
        {
            ArmorFit.NeedsPadding => Missing(ArmorForm.Padding),
            ArmorFit.NeedsChain => Missing(At(ArmorLayer.Padding).IsEmpty ? ArmorForm.Padding : ArmorForm.Chain),
            ArmorFit.NeedsHelm => "Darunter fehlt: ein Helm.",
            ArmorFit.Occupied => $"Dort steckt schon: {ItemRegistry.Get(At(part.Layer).Id).Name}.",
            _ => TakeOffFirst(slots, part.Spot), // verdeckt
        };
    }

    /// <summary>Das Äußerste zuerst; am Helm sind das Visier und Helmzier, erst danach der Helm selbst.</summary>
    private static string TakeOffFirst(ItemStack[] slots, ArmorSpot spot)
    {
        var outsideIn = ArmorParts.SlotsOf(spot).Reverse();
        if (spot == ArmorSpot.Helm) outsideIn = ArmorParts.SlotsOf(ArmorSpot.Visor).Concat(ArmorParts.SlotsOf(ArmorSpot.Crest)).Concat(outsideIn);
        return $"Erst abnehmen: {ItemRegistry.Get(outsideIn.Select(i => slots[i]).First(x => !x.IsEmpty).Id).Name}.";
    }

    /// <summary>Klick auf ein verdecktes Feld: Sein Teil bleibt stecken, und der Spieler erfährt, was zuerst herunter muss.</summary>
    private static bool StandCovered(PlayerSession s, BlockContainer c, int slot)
    {
        if (!ArmorParts.Covered(c.Slots, slot)) return false;
        if (!c.Slots[slot].IsEmpty) Reply(s, TakeOffFirst(c.Slots, ArmorParts.SpotOfSlot(slot)));
        return true;
    }

    /// <summary>Klick auf das Feld „Zerlegen“ mit einem ganzen Stück am Mauszeiger.</summary>
    private void ClickWholeSlot(PlayerSession s, BlockContainer c)
    {
        if (ArmorParts.Of(s.Cursor, _armorBook).Count == 0 || !PutOnStand(s, c, s.Cursor)) return;
        s.Cursor = s.Cursor.WithCount(s.Cursor.Count - 1);
        ContainerChanged(s, c);
    }

    /// <summary>Umschalt+Klick im Inventar bei offenem Ständer: ein Teil an seinen Platz, ein ganzes Stück wird zerlegt.</summary>
    private void QuickMoveOntoStand(PlayerSession s, BlockContainer c, int slot)
    {
        var stack = s.Inventory[slot];
        if (!GoesOnStand(stack) || !PutOnStand(s, c, stack)) return;
        s.Inventory.Take(slot, 1);
        ContainerChanged(s, c);
    }

    /// <summary>
    /// Die Teile einer Zone mit Nähzeug zu einem Stück verbinden. Es kommt an den Mauszeiger, sonst ins Inventar, sonst vor die Füße.
    /// </summary>
    private void CombineArmor(PlayerSession s, BlockContainer c, int value)
    {
        if (value < (int)ArmorPiece.Helmet || value > (int)ArmorPiece.Legs) return;
        var zone = (ArmorPiece)value;
        var parts = ArmorParts.PartsOfZone(c.Slots, zone);
        if (parts.Length == 0)
        {
            Reply(s, $"Für die {ArmorParts.ZoneName(zone)} steckt nichts am Ständer.");
            return;
        }
        int kit = Array.FindIndex(s.Inventory.Snapshot(), x => x.Id == ItemIds.SewingKit);
        if (kit < 0)
        {
            Reply(s, "Zum Verbinden brauchst du Nähzeug.");
            return;
        }
        WearSlot(s, kit);
        foreach (int slot in ArmorParts.SpotsOf(zone).SelectMany(ArmorParts.SlotsOf)) c.Slots[slot] = ItemStack.Empty;
        var piece = NewArmorPiece(zone, parts);
        if (s.Cursor.IsEmpty) s.Cursor = piece;
        else GiveOrDrop(s, piece, s.Position + new Vec3d(0, 1, 0), send: false);
        SendInventory(s);
        UpdateViewers(c);
    }

    /// <summary>
    /// Alle abgenutzten Teile am Ständer mit Nähzeug und Material aus dem Inventar flicken, Zerbrochenes zuerst. Reicht das Material
    /// nicht, wird geflickt, was geht; das Nähzeug nutzt sich nur ab, wenn dabei etwas geflickt wurde.
    /// </summary>
    private void RepairArmor(PlayerSession s, BlockContainer c)
    {
        var worn = Enumerable.Range(0, ArmorParts.PartSlots)
            .Where(i => ArmorParts.RepairUnits(c.Slots[i]) > 0)
            .OrderByDescending(i => ArmorParts.Broken(c.Slots[i])).ToArray();
        if (worn.Length == 0)
        {
            Reply(s, "Am Ständer ist nichts zu flicken.");
            return;
        }
        int kit = Array.FindIndex(s.Inventory.Snapshot(), x => x.Id == ItemIds.SewingKit);
        if (kit < 0)
        {
            Reply(s, "Zum Flicken brauchst du Nähzeug.");
            return;
        }
        bool mended = false;
        var missing = new Dictionary<ushort, int>();
        foreach (int slot in worn)
        {
            var part = c.Slots[slot];
            ushort item = ArmorParts.RepairItem(ArmorParts.Info(part.Id)!);
            int need = ArmorParts.RepairUnits(part), got = 0;
            var choices = ArmorParts.RepairChoices(item);
            while (got < need && choices.Any(id => s.Inventory.TakeOneOf(id, out _))) got++;
            if (got > 0)
            {
                c.Slots[slot] = ArmorParts.Repaired(part, got);
                mended = true;
            }
            if (got < need) missing[item] = missing.GetValueOrDefault(item) + need - got;
        }
        if (missing.Count > 0)
            Reply(s, $"Zum Flicken fehlt: {string.Join(", ", missing.Select(m => $"{m.Value} × {ItemRegistry.Get(m.Key).Name}"))}.");
        if (!mended) return;
        WearSlot(s, kit);
        SendInventory(s);
        UpdateViewers(c);
    }

    // ---------------- Treffer ----------------

    /// <summary>
    /// Die Teile an der getroffenen Stelle nutzen sich ab, außen am meisten. Eine frühere Metallrüstung wird dabei zu einem zusammengebauten Stück.
    /// </summary>
    private void WearParts(PlayerSession s, ArmorSpot spot)
    {
        var zone = ArmorParts.Zone(spot);
        var piece = s.Armor[(int)zone];
        var parts = ArmorParts.Of(piece, _armorBook);
        if (parts.Count == 0) return;
        var broke = new List<ushort>();
        double endurance = 1 / System.Math.Max(0.1, ClassFactor(s, Content.Classes.ClassStat.ArmorWear)); // weniger Verschleiß = mehr Ausdauer
        var worn = ArmorParts.Hit(parts, spot, broke, uses => WearPoints(uses, endurance));
        if (worn.SequenceEqual(parts)) return; // die Stelle ist nackt oder schon ganz hinüber
        if (ArmorParts.IsAssembled(piece.Id)) SetBuild(piece.Extra, worn);
        else s.Armor[(int)zone] = NewArmorPiece(zone, worn);
        foreach (var id in broke) s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{ItemRegistry.Get(id).Name} ist zerbrochen."));
    }
}
