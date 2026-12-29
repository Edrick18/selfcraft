namespace Selfcraft.Core.Items;

/// <summary>
/// Ein Stapel gleicher Gegenstände. Blöcke haben als Gegenstand ihre Blockkennung, alles andere siehe <see cref="ItemIds"/>.
/// <see cref="Data"/> ist bei Werkzeugen die Abnutzung (benutzte Male), bei verderblichem Essen der Verfallszeitpunkt
/// (siehe <see cref="Farming.FreshnessText"/>), bei Eis und Schnee, wie weit es geschmolzen ist (<see cref="Melting"/>). Werkzeuge mit verschiedener
/// Abnutzung verschmelzen nicht, Essen und Eis schon (gemittelt, <see cref="Farming.Blends"/>).
/// </summary>
public readonly record struct ItemStack(ushort Id, int Count, int Data = 0, int Extra = 0) // Extra: Zutaten einer Mahlzeit
{
    public static readonly ItemStack Empty = new(0, 0);

    /// <summary>Farbe des Tons bei Töpferware ohne eigenen Block (<see cref="World.Clays"/>), sonst 0.</summary>
    public byte Hue { get; init; }

    /// <summary>Größter Stapel gewöhnlicher Dinge. Je Gegenstand siehe <see cref="ItemRegistry.MaxStack"/>.</summary>
    public const int MaxStack = 64;

    public bool IsEmpty => Id == 0 || Count <= 0;

    /// <summary>Lässt sich mit dem anderen Stapel zusammenlegen.</summary>
    public bool SameKind(ItemStack other) =>
        !IsEmpty && !other.IsEmpty && Id == other.Id && Extra == other.Extra && Hue == other.Hue && (Data == other.Data || Farming.Blends(Id));

    public ItemStack WithCount(int count) => count <= 0 ? Empty : this with { Count = count };
}

/// <summary>
/// Inventar des Spielers: zehn Felder Schnellleiste, vier Taschenplätze, dahinter die Plätze der getragenen Taschen (<see cref="Bags"/>) als eine
/// durchlaufende Liste, deren Länge sich mit den Taschen ändert. Ein Taschenplatz zeigt seine Tasche mit <see cref="ItemStack.Data"/> = belegte Plätze;
/// verlässt sie ihn, nimmt sie ihren Inhalt mit (<see cref="BagStore.Pack"/>).
///
/// <para>Nichts von selbst fasst die Taschenplätze an: <see cref="Add(ItemStack)"/>, <see cref="CountOf"/>, <see cref="TakeOneOf"/> und
/// <see cref="CanFit"/> überspringen sie. Mit Zahl angelegt (<c>new Inventory(n)</c>) ist es eine schlichte Reihe von Feldern ohne Taschenplätze.</para>
/// </summary>
public sealed class Inventory
{
    public const int HotbarSize = 10;

    /// <summary>Taschenplätze, der erste davon und das erste Feld in einer Tasche.</summary>
    public const int BagSlots = 4, FirstBag = HotbarSize, FirstContent = FirstBag + BagSlots;

    /// <summary>So viele Felder hat, wer keine Tasche trägt (Schnellleiste und Taschenplätze).</summary>
    public const int DefaultSize = FirstContent;

    private readonly bool _hasBags;
    private ItemStack[] _slots; // in den Taschenplätzen nur die Kennung der Tasche
    private int _selected;
    private ItemStack _shown; // was SlotRef an einem Taschenplatz hergibt

    public Inventory()
    {
        _hasBags = true;
        _slots = new ItemStack[DefaultSize];
    }

    public Inventory(int size) => _slots = new ItemStack[size];

    public int Size => _slots.Length;

    /// <summary>Steht für den Aufbau der Liste: Er zählt weiter, sobald sich ein Taschenplatz ändert und damit die Nummern der Felder dahinter.</summary>
    public int Layout { get; private set; }

    /// <summary>Hier liegt der Inhalt der Taschen, die gerade in keinem Platz stecken; am Server für alle derselbe.</summary>
    public BagStore Store { get; set; } = new();

    /// <summary>Was <see cref="SetSlot"/> aus einem Taschenplatz verdrängt (am Server fällt es vor die Füße).</summary>
    public Action<ItemStack>? Spill { get; set; }

    /// <summary>
    /// Gewähltes Feld: eines der Schnellleiste oder ein Taschenplatz, solange darin eine Tasche steckt; ist er leer geworden, das letzte der
    /// Schnellleiste. So rechnen Spiel und Server ohne eine Nachricht dasselbe aus.
    /// </summary>
    public int Selected => IsBagSlot(_selected) && _slots[_selected].IsEmpty ? HotbarSize - 1 : _selected;

    public ItemStack this[int slot] => IsBagSlot(slot) ? BagView(slot) : _slots[slot];

    public ItemStack SelectedStack => this[Selected];

    public void Select(int slot) => _selected = System.Math.Clamp(slot, 0, _hasBags ? FirstContent - 1 : System.Math.Min(HotbarSize, _slots.Length) - 1);

    // ---------------- Taschen ----------------

    public bool IsBagSlot(int slot) => _hasBags && slot is >= FirstBag and < FirstContent;

    /// <summary>In welchem Taschenplatz (10–13) die Tasche steckt, zu der dieses Feld gehört; −1 bei Schnellleiste und Taschenplätzen.</summary>
    public int BagOf(int slot)
    {
        if (!_hasBags || slot < FirstContent || slot >= _slots.Length) return -1;
        int from = FirstContent;
        for (int b = FirstBag; b < FirstContent; b++)
        {
            from += SlotsOf(b);
            if (slot < from) return b;
        }
        return -1;
    }

    /// <summary>Die Tasche in diesem Taschenplatz oder um dieses Feld, null ohne.</summary>
    public BagDef? BagAt(int slot) => IsBagSlot(slot) ? Bags.Of(_slots[slot].Id) : BagOf(slot) is >= 0 and var b ? Bags.Of(_slots[b].Id) : null;

    /// <summary>Erstes Feld und Zahl der Felder der Tasche in diesem Taschenplatz.</summary>
    public (int First, int Count) ContentOf(int bagSlot)
    {
        int from = FirstContent;
        for (int b = FirstBag; b < bagSlot; b++) from += SlotsOf(b);
        return (from, SlotsOf(bagSlot));
    }

    private int SlotsOf(int bagSlot) => Bags.Of(_slots[bagSlot].Id)?.Slots ?? 0;

    private ItemStack BagView(int slot)
    {
        if (_slots[slot].IsEmpty) return ItemStack.Empty;
        var (first, count) = ContentOf(slot);
        int used = 0;
        for (int i = first; i < first + count; i++)
            if (!_slots[i].IsEmpty) used++;
        return _slots[slot] with { Data = used, Extra = 0 };
    }

    /// <summary>
    /// Steckt eine Tasche in den Platz (oder keine: <see cref="ItemStack.Empty"/>) und gibt die heraus, die darin war, jede mit ihrem eigenen Inhalt. Die
    /// Felder der Taschen dahinter bekommen neue Nummern (<see cref="Layout"/>).
    /// </summary>
    public ItemStack SwapBag(int slot, ItemStack bag)
    {
        if (!IsBagSlot(slot) || !bag.IsEmpty && !Bags.Is(bag.Id)) throw new ArgumentException($"keine Tasche oder kein Taschenplatz: {bag.Id} in {slot}");
        if (Bags.IsFilled(bag) && Store.Inside(bag) is null) throw new ArgumentException("nur das Abbild einer getragenen Tasche"); // ihr Inhalt liegt woanders
        var old = _slots[slot];
        if (old.IsEmpty && bag.IsEmpty) return ItemStack.Empty;
        var (first, count) = ContentOf(slot);
        var inside = _slots[first..(first + count)];
        var fresh = bag.IsEmpty ? [] : Store.Unpack(bag);
        _slots = [.. _slots[..first], .. fresh, .. _slots[(first + count)..]];
        _slots[slot] = bag.IsEmpty ? ItemStack.Empty : new ItemStack(bag.Id, 1);
        Layout++;
        return old.IsEmpty ? ItemStack.Empty : Store.Pack(old.Id, inside);
    }

    /// <summary>Steckt eine Tasche in den ersten freien Taschenplatz. Falsch, wenn keiner frei ist oder es keine Tasche ist.</summary>
    public bool TryEquip(ItemStack bag)
    {
        if (!_hasBags || bag.IsEmpty || !Bags.Is(bag.Id)) return false;
        if (Bags.IsFilled(bag) && Store.Inside(bag) is null) bag = new ItemStack(bag.Id, 1); // zu dieser Nummer gibt es keinen Inhalt
        for (int b = FirstBag; b < FirstContent; b++)
            if (_slots[b].IsEmpty)
            {
                SwapBag(b, bag);
                return true;
            }
        return false;
    }

    /// <summary>Ein Klick auf einen Taschenplatz: nehmen, einstecken oder tauschen. Alles andere am Mauszeiger bleibt dort.</summary>
    public void ClickBag(int slot, ref ItemStack cursor)
    {
        if (cursor.IsEmpty) cursor = SwapBag(slot, ItemStack.Empty);
        else if (Bags.Is(cursor.Id) && cursor.Count == 1) cursor = SwapBag(slot, cursor);
    }

    /// <summary>Der ganze Stand, wie der Server ihn schickt (<see cref="Snapshot"/> und <see cref="Layout"/>). Nur im Spiel: dort gibt es keinen eigenen Inhalt.</summary>
    public void Load(ItemStack[] slots, int layout)
    {
        _slots = (ItemStack[])slots.Clone();
        Layout = layout;
    }

    /// <summary>
    /// Darf das von allein oder mit einem Klick in dieses Feld? Eingeschränkte Taschen nehmen nur ihres, Taschenplätze nur Taschen; eine gefüllte Tasche
    /// passt in kein gewöhnliches Feld.
    /// </summary>
    public bool Accepts(int slot, ItemStack stack) =>
        IsBagSlot(slot) ? Bags.Is(stack.Id) : !Bags.IsFilled(stack) && Fits(slot, stack.Id);

    private bool Fits(int slot, ushort id) => BagAt(slot) is not { Use: not BagUse.Any and var use } || Bags.Fits(use, id);

    // ---------------- Hineinlegen und herausnehmen ----------------

    /// <summary>Setzt den Inhalt eines Feldes. In einem Taschenplatz steckt danach diese Tasche; was darin war, geht an <see cref="Spill"/>, nie verloren.</summary>
    public void SetSlot(int slot, ItemStack stack)
    {
        if (!IsBagSlot(slot))
        {
            _slots[slot] = stack.IsEmpty ? ItemStack.Empty : stack;
            return;
        }
        if (stack == BagView(slot)) return; // sie bleibt, wo sie ist
        var old = SwapBag(slot, stack);
        if (!Bags.IsFilled(old)) return;
        (Spill ?? throw new InvalidOperationException("volle Tasche ohne Platz"))(old);
    }

    /// <summary>
    /// Legt Gegenstände ab, zuerst auf passende Stapel, dann in passende eingeschränkte Taschen, dann in die Schnellleiste und zuletzt in die übrigen
    /// Taschen. Gibt den Rest zurück, der nicht passte; eine gefüllte Tasche passt nie.
    /// </summary>
    public int Add(ushort id, int count) => Add(new ItemStack(id, count));

    /// <summary>Wie <see cref="Add(ushort,int)"/>, mit Abnutzung. Gibt die Zahl zurück, die nicht passte.</summary>
    public int Add(ItemStack stack) => Add(stack, 0, _slots.Length);

    /// <summary>Legt nur in die Felder <paramref name="from"/> bis vor <paramref name="to"/> (ohne <paramref name="skip"/>), nie in die Taschenplätze.</summary>
    public int Add(ItemStack stack, int from, int to, int skip = -1)
    {
        if (stack.IsEmpty) return 0;
        if (Bags.IsFilled(stack)) return stack.Count;
        int max = ItemRegistry.MaxStack(stack.Id);
        int count = TopUp(stack, from, to, skip);
        for (int pass = 0; pass < 2; pass++) // erst, wofür die Tasche da ist
        for (int i = from; i < to && count > 0; i++)
        {
            if (i == skip || IsBagSlot(i) || !_slots[i].IsEmpty || pass == 0 != IsRestricted(i) || !Fits(i, stack.Id)) continue;
            int put = System.Math.Min(count, max);
            _slots[i] = stack with { Count = put };
            count -= put;
        }
        return count;
    }

    private bool IsRestricted(int slot) => BagAt(slot) is { Use: not BagUse.Any };

    /// <summary>Füllt nur Stapel derselben Sorte auf, nie einen Taschenplatz. Gibt die Zahl zurück, die nicht passte.</summary>
    private int TopUp(ItemStack stack, int from, int to, int skip)
    {
        int max = ItemRegistry.MaxStack(stack.Id), count = stack.Count;
        for (int i = from; i < to && count > 0; i++)
        {
            var s = _slots[i];
            if (i == skip || IsBagSlot(i) || !s.SameKind(stack) || s.Count >= max) continue;
            int put = System.Math.Min(count, max - s.Count);
            _slots[i] = s with { Count = s.Count + put, Data = Farming.MergedData(s, stack.WithCount(put)) };
            count -= put;
        }
        return count;
    }

    /// <summary>Aus einem Behälter geholt: erst vorhandene Stapel, dann die Taschen, dann die Schnellleiste. Gibt die Zahl zurück, die nicht passte.</summary>
    public int AddFromStore(ItemStack stack)
    {
        if (stack.IsEmpty) return 0;
        if (Bags.IsFilled(stack)) return stack.Count;
        int rest = TopUp(stack, 0, _slots.Length, -1);
        if (rest > 0 && _hasBags) rest = Add(stack.WithCount(rest), FirstContent, _slots.Length);
        if (rest > 0) rest = Add(stack.WithCount(rest), 0, System.Math.Min(HotbarSize, _slots.Length));
        return rest;
    }

    /// <summary>
    /// Bringt den Stapel aus <paramref name="from"/> auf <paramref name="to"/>, was dort lag, kommt an seine Stelle oder, wenn die Tasche dort es nicht
    /// nimmt, irgendwo in die Taschen. Falsch, wenn dafür kein Platz ist; dann bleibt alles, wie es war.
    /// </summary>
    public bool Move(int from, int to)
    {
        if (from == to || IsBagSlot(from) || IsBagSlot(to) || _slots[from].IsEmpty) return false;
        var item = _slots[from];
        var there = _slots[to];
        if (there.IsEmpty || Accepts(from, there))
        {
            (_slots[from], _slots[to]) = (there, item);
            return true;
        }
        var before = (ItemStack[])_slots.Clone();
        _slots[from] = ItemStack.Empty;
        _slots[to] = ItemStack.Empty;
        if (_hasBags && Add(there, FirstContent, _slots.Length) == 0)
        {
            _slots[to] = item;
            return true;
        }
        _slots = before;
        return false;
    }

    /// <summary>
    /// Sortiert den Inhalt der Taschen (<see cref="Tidy"/>); die Schnellleiste bleibt, wie sie ist, gefüllte Taschen liegen weiter, wo sie lagen. Falsch,
    /// wenn die eingeschränkten Taschen das nicht zulassen; dann bleibt alles.
    /// </summary>
    public bool SortBags()
    {
        if (!_hasBags) return false;
        var before = (ItemStack[])_slots.Clone();
        var list = new List<ItemStack>();
        for (int i = FirstContent; i < _slots.Length; i++)
        {
            if (_slots[i].IsEmpty || Bags.IsFilled(_slots[i])) continue;
            list.Add(_slots[i]);
            _slots[i] = ItemStack.Empty;
        }
        foreach (var stack in Tidy.Arrange(list))
            if (Add(stack, FirstContent, _slots.Length) > 0)
            {
                _slots = before;
                return false;
            }
        return true;
    }

    /// <summary>
    /// Nimmt einen Gegenstand aus einem Feld. Gibt die Kennung zurück oder 0, wenn das Feld leer war. Eine Tasche verlässt ihren Platz so nicht, ihr
    /// Inhalt ginge verloren.
    /// </summary>
    public ushort TakeOne(int slot)
    {
        var s = _slots[slot];
        if (s.IsEmpty || IsBagSlot(slot)) return 0;
        _slots[slot] = s.Count > 1 ? s with { Count = s.Count - 1 } : ItemStack.Empty;
        return s.Id;
    }

    /// <summary>Nimmt bis zu <paramref name="count"/> Stück aus einem Feld und gibt sie zurück, eine Tasche samt Inhalt.</summary>
    public ItemStack Take(int slot, int count)
    {
        var s = _slots[slot];
        if (s.IsEmpty || count <= 0) return ItemStack.Empty;
        if (IsBagSlot(slot)) return SwapBag(slot, ItemStack.Empty);
        int n = System.Math.Min(count, s.Count);
        _slots[slot] = n == s.Count ? ItemStack.Empty : s with { Count = s.Count - n };
        return s with { Count = n };
    }

    /// <summary>Leert die Felder ab <paramref name="from"/> und gibt den Inhalt zurück; Taschen kommen als ganze Stücke mit dem, was darin ist.</summary>
    public List<ItemStack> TakeAll(int from = 0)
    {
        var list = new List<ItemStack>();
        if (_hasBags)
            for (int b = System.Math.Max(from, FirstBag); b < FirstContent; b++)
                if (SwapBag(b, ItemStack.Empty) is { IsEmpty: false } bag) list.Add(bag);
        for (int i = from; i < _slots.Length; i++)
        {
            if (!_slots[i].IsEmpty) list.Add(_slots[i]);
            _slots[i] = ItemStack.Empty;
        }
        return list;
    }

    /// <summary>Alles weg, auch die Taschen samt Inhalt.</summary>
    public void Clear()
    {
        foreach (var s in TakeAll()) Store.Forget(s);
    }

    /// <summary>Passt dieser Stapel ganz hinein?</summary>
    public bool CanFit(ItemStack stack) => RoomFor(stack, stack.Count) >= stack.Count;

    /// <summary>Wie viele Stück davon hineinpassen; gezählt wird höchstens bis <paramref name="enough"/>.</summary>
    public int RoomFor(ItemStack stack, int enough = int.MaxValue)
    {
        if (Bags.IsFilled(stack)) return 0;
        int max = ItemRegistry.MaxStack(stack.Id), room = 0;
        for (int i = 0; i < _slots.Length && room < enough; i++)
        {
            var s = _slots[i];
            if (IsBagSlot(i)) continue;
            if (s.IsEmpty) room += Fits(i, stack.Id) ? max : 0;
            else if (s.SameKind(stack)) room += System.Math.Max(0, max - s.Count);
        }
        return room;
    }

    /// <summary>Wie viele Stück dieses Gegenstands im Inventar sind, ohne die getragenen Taschen.</summary>
    public int CountOf(ushort id)
    {
        int count = 0;
        for (int i = 0; i < _slots.Length; i++)
            if (!_slots[i].IsEmpty && _slots[i].Id == id && !IsBagSlot(i)) count += _slots[i].Count;
        return count;
    }

    /// <summary>Nimmt ein Stück dieses Gegenstands irgendwo heraus (zuerst aus den Taschen, nie eine getragene Tasche). Falsch, wenn keines da ist.</summary>
    public bool TakeOneOf(ushort id, out ItemStack taken)
    {
        for (int pass = 0; pass < 2; pass++)
        for (int i = 0; i < _slots.Length; i++)
        {
            bool packed = i >= HotbarSize;
            if (packed != (pass == 0) || IsBagSlot(i) || _slots[i].IsEmpty || _slots[i].Id != id) continue;
            taken = Take(i, 1);
            return true;
        }
        taken = ItemStack.Empty;
        return false;
    }

    /// <summary>Nutzt das Werkzeug (oder die Rüstung) im Feld um so viele Punkte ab. Gibt true zurück, wenn es dabei zerbrochen ist.</summary>
    public bool Wear(int slot, int points = 1)
    {
        var s = _slots[slot];
        if (IsBagSlot(slot) || ItemRegistry.Durability(s) <= 0) return false;
        _slots[slot] = Worn(s, points);
        return _slots[slot].IsEmpty;
    }

    /// <summary>
    /// Ein Werkzeug, um so viele Punkte mehr abgenutzt; leer, wenn es dabei zerbricht. Elektrowerkzeuge zerbrechen nie, sie sind dann nur leer. Der
    /// Server nutzt über <c>GameServer.Worn</c> ab, damit die Regel „Haltbarkeit“ gilt.
    /// </summary>
    public static ItemStack Worn(ItemStack s, int points = 1)
    {
        int durability = ItemRegistry.Durability(s);
        if (s.Data + points < durability) return Sharpening.Dulled(s with { Data = s.Data + points }, s.Data); // Paket Tools: die Schärfe geht mit
        return ElectricItems.IsPowered(s.Id) ? s with { Data = System.Math.Max(s.Data, durability - 1) } : ItemStack.Empty;
    }

    public ItemStack[] Snapshot()
    {
        var all = (ItemStack[])_slots.Clone();
        for (int b = FirstBag; _hasBags && b < FirstContent; b++) all[b] = BagView(b);
        return all;
    }

    // ---------------- Klicken im Inventarfenster ----------------

    /// <summary>
    /// Ein Klick auf ein Feld mit dem Gegenstand „in der Hand“ (am Mauszeiger), wie in Minecraft:
    /// links nimmt, legt ab, legt zusammen oder tauscht; rechts nimmt die Hälfte oder legt einen ab. Zusammengelegt wird höchstens bis zur Stapelgröße oder
    /// zu <paramref name="most"/>; ein Stapel aus alten Welten, der größer ist, geht ganz in ein leeres Feld und wächst nur nicht mehr.
    /// </summary>
    public static void Click(ref ItemStack slot, ref ItemStack cursor, bool right, int most = 0)
    {
        if (cursor.IsEmpty)
        {
            if (slot.IsEmpty) return;
            int take = right ? (slot.Count + 1) / 2 : slot.Count;
            cursor = slot.WithCount(take);
            slot = slot.WithCount(slot.Count - take);
            return;
        }

        int max = System.Math.Max(most, ItemRegistry.MaxStack(cursor.Id));
        if (slot.IsEmpty || slot.SameKind(cursor))
        {
            int have = slot.IsEmpty ? 0 : slot.Count;
            int put = System.Math.Min(right ? 1 : cursor.Count, slot.IsEmpty ? cursor.Count : max - have);
            if (put <= 0)
            {
                if (!right) (slot, cursor) = (cursor, slot);
                return;
            }
            int data = slot.IsEmpty ? cursor.Data : Farming.MergedData(slot, cursor.WithCount(put));
            slot = cursor.WithCount(have + put) with { Data = data };
            cursor = cursor.WithCount(cursor.Count - put);
            return;
        }
        if (!right) (slot, cursor) = (cursor, slot);
    }

    /// <summary>Feld direkt anfassen (für Klicks). An einem Taschenplatz ist es nur ein Abbild: Ihn ändern <see cref="ClickBag"/>, <see cref="Take"/> und <see cref="SetSlot"/>.</summary>
    public ref ItemStack SlotRef(int slot)
    {
        if (!IsBagSlot(slot)) return ref _slots[slot];
        _shown = BagView(slot);
        return ref _shown;
    }
}
