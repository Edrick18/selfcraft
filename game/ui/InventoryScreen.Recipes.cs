using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Maschinenfenster (Handmühle, Sägewerk, Drahtzieherei, Hammerwerk): was die Maschine macht, als Bilder statt als Textzeile. Liegt
/// etwas darin (beim Hammerwerk auf dem Amboss), tritt seine Zeile hervor. Viele gleichartige Rezepte wechseln sich in einer Zeile ab.
/// </summary>
public partial class InventoryScreen
{
    private const int RecipeIcon = 34;

    /// <summary>So viele Eingaben stehen höchstens nebeneinander; mehr wechseln sich ab.</summary>
    private const int RecipeSideBySide = 4;

    private const double RecipeCycleSeconds = 1.2;

    /// <summary>Eingaben, die sich gegenseitig ersetzen, dazu vielleicht eine zweite Zutat (Koks zum Quarz).</summary>
    private sealed record RecipeVariant(ushort[] Inputs, ushort Output, int InputCount, int OutputCount, ushort Extra = 0, int ExtraCount = 0);

    private sealed class RecipePic
    {
        public required Control Cell { get; init; }
        public required TextureRect Icon { get; init; }
        public required Label Count { get; init; }
        public ushort Id { get; set; }
    }

    private sealed class RecipeRow
    {
        public required Control Control { get; init; }
        public required List<RecipeVariant> Variants { get; init; }
        public List<RecipePic> Inputs { get; } = new();
        public RecipePic Output { get; set; } = null!;
        public RecipePic? Extra { get; set; }
        public int Shown { get; set; }
        public bool Pinned { get; set; } // zeigt, was gerade darin liegt
    }

    private HFlowContainer _recipeBox = null!;
    private ContainerKind _recipeKind;
    private readonly List<RecipeRow> _recipeRows = new();
    private int _recipeTick;

    /// <summary>Für den Probelauf: wie viele Rezeptzeilen das Fenster zeigt.</summary>
    public int RecipeRowsShown => _recipeBox.IsVisibleInTree() ? _recipeRows.Count : 0;

    /// <summary>Für den Probelauf: die gerade gezeigten Eingaben der hervorgehobenen Zeilen.</summary>
    public IReadOnlyList<ushort> RecipeRowLit => _recipeRows.Where(r => r.Control.Modulate.A > 0.9f).SelectMany(r => r.Inputs).Select(p => p.Id).ToList();

    private void BuildRecipes(Control parent)
    {
        _recipeBox = new HFlowContainer { CustomMinimumSize = new Vector2(9 * (SlotSize + 4), 0), Visible = false };
        _recipeBox.AddThemeConstantOverride("h_separation", 24);
        _recipeBox.AddThemeConstantOverride("v_separation", 6);
        parent.AddChild(_recipeBox);
        var cycle = new Timer { WaitTime = RecipeCycleSeconds, Autostart = true };
        cycle.Timeout += () =>
        {
            _recipeTick++;
            foreach (var row in _recipeRows)
                if (!row.Pinned) ShowVariant(row, _recipeTick % row.Variants.Count);
        };
        parent.AddChild(cycle);
    }

    /// <summary>Die Zeilen einer Maschine; jede Zeile ist eine Liste von Varianten, die sich abwechseln.</summary>
    private static IEnumerable<List<RecipeVariant>> RecipeRowsFor(ContainerKind kind)
    {
        if (kind == ContainerKind.TripHammer)
        {
            var forged = Forging.All.Where(r => TripHammers.Forges(r)).ToList();
            foreach (var r in forged.Where(r => r.FromBloom || r.FromBlister))
                yield return [new RecipeVariant([r.FromBloom ? ItemIds.Bloom : ItemIds.BlisterSteel], r.Output.Id, 1, r.Output.Count)];
            yield return forged.Where(r => !r.FromBloom && !r.FromBlister)
                .Select(r => new RecipeVariant([Metals.Ingot(r.Metal)], r.Output.Id, r.Ingots, r.Output.Count)).ToList();
            yield break;
        }
        if (kind == ContainerKind.SteamHammer) // jede Vorlage: eine Zeile für das Ausschmieden, dann eine je Metall
        {
            var forged = Forging.All.Where(r => TripHammers.Forges(r, steam: true)).ToList();
            foreach (var r in forged.Where(r => r.FromBloom || r.FromBlister))
                yield return [new RecipeVariant([r.FromBloom ? ItemIds.Bloom : ItemIds.BlisterSteel], r.Output.Id, 1, r.Output.Count)];
            foreach (var metal in forged.Where(r => !r.FromBloom && !r.FromBlister).GroupBy(r => r.Metal))
                yield return metal.Select(r => new RecipeVariant([Metals.Ingot(r.Metal)], r.Output.Id, r.Ingots, r.Output.Count)).ToList();
            yield break;
        }

        var all = Mechanics.Recipes.Where(r => r.Machine == kind).ToList();
        // Pochwerk: alle Erzklumpen in einer Zeile, alle Kristalle in der nächsten; sonst stünde je Brockenzahl eine da
        foreach (var whole in new System.Predicate<ushort>[] { OreLumps.Is, CrystalOres.Is })
        {
            var ores = all.Where(r => whole(r.Input)).ToList();
            if (ores.Count == 0) continue;
            yield return ores.Select(r => new RecipeVariant([r.Input], r.Output, r.InputCount, r.OutputCount)).ToList();
            all.RemoveAll(ores.Contains);
        }
        var made = all.GroupBy(r => (r.Output, r.OutputCount, r.InputCount, r.Extra, r.ExtraCount))
            .Select(g => (Inputs: g.Select(r => r.Input).ToArray(), g.Key.Output, g.Key.OutputCount, g.Key.InputCount, g.Key.Extra, g.Key.ExtraCount)).ToList();
        // viele Einzelrezepte mit gleicher Menge (jeder Stamm zu seinen Brettern) teilen sich eine Zeile
        foreach (var family in made.Where(g => g.Inputs.Length == 1 && g.ExtraCount == 0).GroupBy(g => (g.OutputCount, g.InputCount)).Where(f => f.Count() > RecipeSideBySide).ToList())
        {
            yield return family.Select(g => new RecipeVariant(g.Inputs, g.Output, g.InputCount, g.OutputCount)).ToList();
            foreach (var g in family) made.Remove(g);
        }
        foreach (var (inputs, output, count, needs, extra, extraCount) in made)
            yield return inputs is [var ore] && Ores.IsSharedChunk(ore) // jedes Erz desselben Metalls, im Wechsel
                ? Ores.ChunksLike(ore).Select(i => new RecipeVariant([i], output, needs, count, extra, extraCount)).ToList()
                : inputs.Length <= RecipeSideBySide
                ? [new RecipeVariant(inputs, output, needs, count, extra, extraCount)]
                : inputs.Select(i => new RecipeVariant([i], output, needs, count)).ToList();
    }

    private void RebuildRecipes(ContainerKind kind)
    {
        foreach (var child in _recipeBox.GetChildren()) { _recipeBox.RemoveChild(child); child.QueueFree(); }
        _recipeRows.Clear();
        _recipeKind = kind;
        foreach (var variants in RecipeRowsFor(kind))
        {
            var box = new HBoxContainer();
            box.AddThemeConstantOverride("separation", 4);
            var row = new RecipeRow { Control = box, Variants = variants };
            for (int i = 0; i < variants[0].Inputs.Length; i++) row.Inputs.Add(RecipeCell(box));
            if (variants[0].ExtraCount > 0) row.Extra = RecipeCell(box);
            var arrow = new PaintedArrow(14, 11);
            arrow.Set(1);
            box.AddChild(arrow);
            row.Output = RecipeCell(box);
            _recipeBox.AddChild(box);
            _recipeRows.Add(row);
            ShowVariant(row, _recipeTick % variants.Count);
        }
    }

    private RecipePic RecipeCell(Control row)
    {
        var cell = new Panel { CustomMinimumSize = new Vector2(RecipeIcon, RecipeIcon), MouseFilter = Control.MouseFilterEnum.Stop };
        cell.AddThemeStyleboxOverride("panel", CellStyle);
        var icon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            Position = new Vector2(4, 4),
            Size = new Vector2(RecipeIcon - 8, RecipeIcon - 8),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        cell.AddChild(icon);
        var count = OutlinedLabel();
        count.HorizontalAlignment = HorizontalAlignment.Right;
        count.Position = new Vector2(0, RecipeIcon - 18);
        count.Size = new Vector2(RecipeIcon - 2, 18);
        cell.AddChild(count);
        row.AddChild(cell);
        return new RecipePic { Cell = cell, Icon = icon, Count = count };
    }

    private static void ShowVariant(RecipeRow row, int index)
    {
        row.Shown = index;
        var v = row.Variants[index];
        void Fill(RecipePic pic, ushort id, int count)
        {
            pic.Id = id;
            pic.Icon.ShowIcon(BlockMaterials.Icon(id));
            pic.Count.Text = count > 1 ? count.ToString() : "";
        }
        for (int i = 0; i < row.Inputs.Count && i < v.Inputs.Length; i++) Fill(row.Inputs[i], v.Inputs[i], v.InputCount);
        if (row.Extra is { } second) Fill(second, v.Extra, v.ExtraCount);
        Fill(row.Output, v.Output, v.OutputCount);
    }

    private void RefreshRecipes(ContainerMsg? c)
    {
        bool shown = c?.Kind is ContainerKind.Mill or ContainerKind.Sawmill or ContainerKind.WireDrawer or ContainerKind.TripHammer or ContainerKind.SteamHammer or ContainerKind.ElectricFurnace or ContainerKind.StampMill;
        _recipeBox.Visible = shown;
        if (!shown) return;
        if (_recipeKind != c!.Kind) RebuildRecipes(c.Kind);

        // Was liegt darin? Beim Hammerwerk zählt das Stück auf dem Amboss davor.
        ushort making = 0;
        var input = new List<ushort>();
        if (c.Kind is ContainerKind.TripHammer or ContainerKind.SteamHammer)
        {
            var anvil = c.Kind == ContainerKind.SteamHammer ? Steam.HammerAnvil(c.Pos) : PowerNet.HammerAnvil(c.Pos, _client.World.GetBlock(c.Pos));
            if (_client.Anvils.TryGetValue(anvil, out var v) && !v.Item.IsEmpty)
            {
                if (Forging.IsPiece(v.Item.Id)) making = Forging.Get(v.Recipe)?.Output.Id ?? 0;
                else input.Add(v.Item.Id);
            }
        }
        else input.AddRange(ContainerRules.InputSlots(c.Kind).Where(i => i < c.Slots.Length && !c.Slots[i].IsEmpty).Select(i => c.Slots[i].Id));

        bool Matches(RecipeVariant v) => v.Inputs.Any(input.Contains) || making != 0 && v.Output == making;
        bool known = _recipeRows.Any(r => r.Variants.Any(Matches));
        foreach (var row in _recipeRows)
        {
            int at = known ? row.Variants.FindIndex(Matches) : -1;
            row.Pinned = at >= 0;
            if (at >= 0) ShowVariant(row, at);
            row.Control.Modulate = new Color(1, 1, 1, !known || at >= 0 ? 1 : 0.35f);
        }
    }
}
