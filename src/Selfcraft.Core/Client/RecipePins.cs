using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Client;

/// <summary>Eine Zutat eines angehefteten Rezepts: wie viele man hat und wie viele man braucht.</summary>
public readonly record struct PinPart(ushort Item, string Name, int Have, int Need)
{
    public bool Enough => Have >= Need;
}

/// <summary>Ein angeheftetes Rezept, aus dem Raster (<see cref="Recipe"/>) oder ein Verfahren (<see cref="ProcessRecipe"/>).</summary>
public sealed class RecipePin
{
    private readonly Recipe? _grid;
    private readonly ProcessRecipe? _process;

    public RecipePin(Recipe recipe) => (_grid, Key) = (recipe, KeyOf(recipe));
    public RecipePin(ProcessRecipe process) => (_process, Key) = (process, KeyOf(process));

    /// <summary>Woran man es wiederfindet, auch wenn später Rezepte dazukommen: aus seinen Zutaten, nicht aus seiner Nummer in der Liste.</summary>
    public string Key { get; }

    public ItemStack Output => _grid?.Output ?? new ItemStack(_process!.Output, _process.OutputCount);

    /// <summary>Wo es gemacht wird; leer: im Raster, das hat man immer dabei.</summary>
    public string Place => _process?.StationName ?? "";

    public static string KeyOf(Recipe r) => $"r {r.Output.Id} {r.Output.Count} {Recipes.KeyOf(r)}";
    public static string KeyOf(ProcessRecipe p) => $"p {(int)p.Station} {p.Input} {p.InputCount} {p.Extra} {p.ExtraCount} {p.Needs} {p.Output} {p.OutputCount} {p.Place}";

    /// <summary>Was hineinkommt, gleiche Zutaten zusammengezählt, die Werkzeuge zuletzt.</summary>
    public List<PinPart> Parts(Inventory have)
    {
        var parts = new List<PinPart>();
        void Add(ushort item, string name, int has, int need)
        {
            int same = parts.FindIndex(p => p.Item == item);
            if (same < 0) parts.Add(new(item, name, has, need));
            else parts[same] = parts[same] with { Need = parts[same].Need + need };
        }
        void AddTool(ToolKind kind) => Add(Recipes.ExampleTool(kind), Recipes.ToolName(kind), have.Snapshot().Count(s => Recipes.Serves(s, kind)), 1);

        if (_grid is { } r)
        {
            for (int i = 0; i < r.Inputs.Length; i++)
            {
                ushort id = r.Inputs[i];
                Add(id, r.Strict(id) ? ItemRegistry.Get(id).Name : Recipes.IngredientName(id), Recipes.CountFor(have, id, r.Strict(id)), r.Amount(i));
            }
            foreach (var kind in r.Tools) AddTool(kind);
        }
        else if (_process is { } p)
        {
            Add(p.Input, ItemRegistry.Get(p.Input).Name, Ores.ChunksLike(p.Input).Sum(have.CountOf), p.InputCount);
            if (p.ExtraCount > 0) Add(p.Extra, ItemRegistry.Get(p.Extra).Name, have.CountOf(p.Extra), p.ExtraCount);
            if (p.Fuel != 0) Add(p.Fuel, ItemRegistry.Get(p.Fuel).Name, have.CountOf(p.Fuel), p.FuelCount);
            if (ItemRegistry.Tool(p.Needs) is { } tool) AddTool(tool.Kind);
            else if (p.Needs != 0) Add(p.Needs, ItemRegistry.Get(p.Needs).Name, have.CountOf(p.Needs), 1);
        }
        return parts;
    }
}

/// <summary>Die angehefteten Rezepte einer Welt, höchstens <see cref="Most"/>. Es heftet nur der Spieler selbst etwas an.</summary>
public sealed class RecipePins
{
    public const int Most = 3;

    private readonly List<RecipePin> _pins = [];

    public IReadOnlyList<RecipePin> All => _pins;
    public bool Full => _pins.Count >= Most;

    /// <summary>Steigt mit jeder Änderung.</summary>
    public int Version { get; private set; }

    /// <summary>Es kam eines dazu oder ging eines weg.</summary>
    public event Action? Changed;

    public bool Has(string key) => _pins.Exists(p => p.Key == key);

    /// <summary>Anheften oder, wenn es schon hängt, lösen.</summary>
    /// <returns>Ob es danach hängt.</returns>
    public bool Toggle(RecipePin pin)
    {
        if (Remove(pin.Key) || Full) return false;
        _pins.Add(pin);
        Tell();
        return true;
    }

    public bool Remove(string key)
    {
        if (_pins.RemoveAll(p => p.Key == key) == 0) return false;
        Tell();
        return true;
    }

    private void Tell()
    {
        Version++;
        Changed?.Invoke();
    }

    // ---------------- Speichern ----------------

    public string Write() => string.Join('\n', _pins.Select(p => p.Key));

    /// <summary>Was es nicht mehr gibt, fällt still weg.</summary>
    public void Read(string text)
    {
        _pins.Clear();
        foreach (string key in text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Distinct().Take(Most))
            if (Find(key) is { } pin) _pins.Add(pin);
        Version++;
    }

    private static RecipePin? Find(string key) => key.StartsWith('r')
        ? Recipes.All.FirstOrDefault(r => RecipePin.KeyOf(r) == key) is { } grid ? new(grid) : null
        : ItemCatalog.Processes().FirstOrDefault(p => RecipePin.KeyOf(p) == key) is { } process ? new(process) : null;
}
