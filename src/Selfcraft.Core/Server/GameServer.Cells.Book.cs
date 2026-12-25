using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Denkendes Lager: was in den Speicherzellen liegt. Der Gegenstand trägt nur seine Kennung, der Inhalt steht hier, je Kennung einmal.
/// Steckt die Zelle in einem Laufwerk mit Strom, gehört ihr Inhalt zum Lager wie eine Truhe (<see cref="AddCells"/>); wo die Zelle sonst
/// liegt, ist für ihn gleich.
///
/// <para><b>Zufällige Kennung statt Zähler:</b> Sie wird nie ein zweites Mal vergeben, auch wenn die Welt nach einem Absturz auf einen
/// älteren Stand zurückfällt als das Gepäck eines Spielers.</para>
///
/// <para><b>Gespeichert</b> wird der Inhalt in derselben Datei wie die Truhen (als <see cref="ContainerKind.CellStore"/>, die Kennung
/// steht in X): Was gerade von einer Truhe in eine Zelle gewandert ist, steht so nie in beiden.</para>
/// </summary>
public sealed partial class GameServer
{
    private readonly Dictionary<int, BlockContainer> _cells = new();

    /// <summary>Hat sich seit dem letzten Speichern an Zellen oder Laufwerken etwas geändert?</summary>
    private bool _cellsDirty;

    /// <summary>Altert einen Stapel um die verstrichene Zeit (aus <see cref="TickSpoilage"/>).</summary>
    private delegate bool AgeStack(ref ItemStack stack, int shift);

    /// <summary>Der Inhalt zu dieser Kennung; eine unbekannte ist eine leere Zelle.</summary>
    private BlockContainer CellStoreOf(int key)
    {
        if (!_cells.TryGetValue(key, out var store)) _cells[key] = store = new BlockContainer(default, ContainerKind.CellStore);
        return store;
    }

    private int NewCellKey()
    {
        while (true)
            if (Random.Shared.Next(1, int.MaxValue) is var key && !_cells.ContainsKey(key)) return key;
    }

    private static int FillOf(BlockContainer store) => Cells.PackFill(store.Slots.Sum(s => s.IsEmpty ? 0 : s.Count), store.Slots.Count(s => !s.IsEmpty));

    /// <summary>Zellen im Laufwerk: Neue bekommen ihre Kennung, und jede zeigt, wie voll sie ist.</summary>
    private void SyncDrive(BlockContainer drive)
    {
        for (int i = 0; i < drive.Slots.Length; i++)
        {
            var cell = drive.Slots[i];
            if (cell.Id != ItemIds.StorageCell || cell.IsEmpty) continue;
            if (cell.Extra <= 0) cell = cell with { Extra = NewCellKey() };
            var store = CellStoreOf(cell.Extra);
            store.Pos = drive.Pos;
            drive.Slots[i] = cell with { Data = FillOf(store) };
        }
    }

    /// <summary>Ein Laufwerk mit Strom: Der Inhalt seiner Zellen kommt ins Lager, jede Kennung nur einmal.</summary>
    private void AddCells(StorageNet net, BlockContainer drive)
    {
        SyncDrive(drive);
        foreach (var cell in drive.Slots)
            if (cell.Id == ItemIds.StorageCell && !cell.IsEmpty && net.Cells.Add(cell.Extra)) net.Chests.Add(CellStoreOf(cell.Extra));
    }

    /// <summary>
    /// Vor dem Auffrischen offener Fenster: Der Inhalt einer Zelle hat keines, dafür zeigt ihr Laufwerk den Füllstand. Wahr, wenn es damit
    /// getan ist.
    /// </summary>
    private bool CellsTouched(BlockContainer c)
    {
        if (c.Kind is not (ContainerKind.CellStore or ContainerKind.CellDrive)) return false;
        _cellsDirty = true;
        if (c.Kind == ContainerKind.CellDrive)
        {
            SyncDrive(c);
            return false;
        }
        if (_containers.TryGetValue(c.Pos, out var drive) && drive.Kind == ContainerKind.CellDrive) UpdateViewers(drive);
        return true;
    }

    /// <summary>Steckt die Zelle mit dieser Kennung gerade in ihrem Laufwerk?</summary>
    private bool IsPlugged(int key, BlockContainer store) => _containers.TryGetValue(store.Pos, out var drive) && drive.Kind == ContainerKind.CellDrive
        && drive.Slots.Any(s => s.Id == ItemIds.StorageCell && s.Extra == key);

    /// <summary>Inhalt aller Zellen, die in einem Laufwerk stecken; dort gilt für ihn die Umgebung des Laufwerks.</summary>
    private List<BlockContainer> PluggedCells() => [.. _cells.Where(c => IsPlugged(c.Key, c.Value)).Select(c => c.Value)];

    /// <summary>
    /// Verderben in den Zellen, wie in einer Truhe: im Laufwerk nach der Temperatur dort, sonst mit voller Geschwindigkeit wie im Gepäck.
    /// </summary>
    private void AgeCells(double elapsed, AgeStack age)
    {
        foreach (var (key, store) in _cells.ToList())
        {
            if (!store.Slots.Any(s => !s.IsEmpty && Farming.IsPerishable(s.Id))) continue;
            double rate = IsPlugged(key, store) ? Farming.PerishRate(StoreClimate(store.Pos).Temperature) : 1;
            store.SpoilCarry += elapsed * (1 - rate);
            int shift = (int)System.Math.Truncate(store.SpoilCarry);
            store.SpoilCarry -= shift;
            bool changed = false;
            for (int i = 0; i < store.Slots.Length; i++)
            {
                ushort before = store.Slots[i].Id;
                changed |= age(ref store.Slots[i], shift) && store.Slots[i].Id != before;
            }
            if (!changed) continue;
            Cells.Tidy(store.Slots);
            UpdateViewers(store);
        }
    }

    // ---------------- Speichern ----------------

    private void LoadCell(BlockContainer saved) => _cells[saved.Pos.X] = saved;

    private IEnumerable<SavedContainer> SaveCells()
    {
        foreach (var (key, store) in _cells)
        {
            if (store.IsEmpty) continue;
            var saved = SavedContainer.From(store);
            (saved.X, saved.Y, saved.Z) = (key, 0, 0);
            yield return saved;
        }
    }

    private void SaveAllContainers()
    {
        _world.Storage.SaveContainers(SaveContainers());
        _cellsDirty = false;
    }

    /// <summary>
    /// Vor dem Speichern eines Spielers: Was er zuletzt aus einer Zelle genommen oder hineingelegt hat, gehört in denselben Stand, sonst
    /// wäre es nach einem Absturz doppelt da oder weg.
    /// </summary>
    private void SaveCellsIfChanged()
    {
        if (_cellsDirty) SaveAllContainers();
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests: Inhalt der Zelle mit dieser Kennung (leere Felder weggelassen).</summary>
    public ItemStack[] CellForTest(int key)
    {
        ItemStack[] result = [];
        RunOnTick(() => result = _cells.TryGetValue(key, out var c) ? c.Slots.Where(s => !s.IsEmpty).ToArray() : []);
        return result;
    }

    /// <summary>Für Tests: Stück dieser Sorte im Lager, das an diesem Block hängt.</summary>
    public long StoredForTest(BlockPos pos, ushort item)
    {
        long n = 0;
        RunOnTick(() => n = CountIn(NetworkAt(pos), item));
        return n;
    }

    /// <summary>Für Tests: ins Lager an diesem Block legen; gibt zurück, was nicht hineinpasst.</summary>
    public int StoreForTest(BlockPos pos, ItemStack stack)
    {
        int rest = 0;
        RunOnTick(() => rest = StoreInto(NetworkAt(pos), stack).Count);
        return rest;
    }
}
