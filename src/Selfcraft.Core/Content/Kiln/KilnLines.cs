using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Zeilen und Tastenhinweise zu Töpferscheibe und Glashütte: was ein Gerät gerade tut und was der nächste Griff ist.</summary>
public static class KilnLines
{
    /// <summary>Name mit Zustand: Pfeife mit Stück, Hitze und nächstem Handgriff, Glas mit Farbe; null für alles andere.</summary>
    public static string? Describe(ItemStack s)
    {
        if (!KilnIds.IsPipe(s.Id) && !KilnIds.IsTinted(s.Id) && !(KilnIds.IsGlassVase(s.Id) && s.Data > 0)) return null;
        string name = ItemRegistry.Get(s.Id).Name;
        if (s.Id == KilnIds.Pipe) return $"{name} ({Glassworks.FormName(Glassworks.FormOf(s))})";
        string color = Glassworks.ColorName(KilnIds.ColorOf(s)) is { Length: > 0 } c && !KilnIds.IsGlassVase(s.Id) ? c : "";
        if (s.Id == KilnIds.LoadedPipe)
            return $"{name} ({(color.Length > 0 ? color + ", " : "")}{Glassworks.FormName(Glassworks.FormOf(s))}, {Heat.Text(Heat.Of(s))}, als Nächstes: {Glassworks.StepName(Glassworks.Next(s))})";
        if (s.Data > 0) return color.Length > 0 ? $"{name} ({color}, kühlt noch {s.Data} s)" : $"{name} (kühlt noch {s.Data} s)";
        return color.Length > 0 ? $"{name} ({color})" : name;
    }

    /// <summary>Was ein Gerät gerade tut, beim Anschauen; leer, wenn es nichts zu sagen gibt.</summary>
    public static string Line(ushort block, ItemStack[]? shown)
    {
        if (KilnIds.IsWheel(block))
        {
            if (PotteryWheel.View(shown) is not { } w) return "Die Scheibe ist leer";
            string piece = ItemRegistry.Get(PotteryWheel.Forms[w.Form].Raw).Name;
            return w.Phase == WheelPhase.Done ? $"{piece}: fertig" : $"{piece}: {PotteryWheel.PhaseName(w.Phase)}, {w.Progress * 100:0} %{(w.Wobble > 0.45 ? " · eiert" : "")}";
        }
        if (KilnIds.IsMarver(block)) return shown is { Length: > 0 } ? $"{ItemRegistry.Get(shown[0].Id).Name} liegt bereit" : "";
        if (!KilnIds.Burns(block)) return "";
        if (Glassworks.View(shown) is not { } v) return "Kalt und leer";
        string fire = v.Lit ? $"{v.Temperature:0} °C" : $"Feuer aus · {v.Temperature:0} °C";
        if (KilnIds.IsFurnace(block))
        {
            string glass = v.Units == 0 ? "Hafen leer" : Glassworks.ColorName(v.Color) is { Length: > 0 } color ? $"Hafen: {v.Units} Posten Glas, {color}" : $"Hafen: {v.Units} Posten Glas";
            var batch = v.Slots[Glassworks.BatchSlot];
            return $"{fire} · {glass}{(batch.IsEmpty ? "" : $" · schmilzt: {batch.Count} × {ItemRegistry.Get(batch.Id).Name}")}";
        }
        var parts = new List<string> { fire };
        foreach (var piece in v.Slots.Skip(Glassworks.FirstPiece))
            if (KilnIds.FormOf(piece.Id) is { } form) parts.Add(piece.Data > 0 ? $"{Glassworks.FormName(form)}: noch {piece.Data} s" : $"{Glassworks.FormName(form)}: fertig");
        return string.Join(" · ", parts);
    }

    /// <summary>Was die Benutzen-Taste mit der Glasmacherpfeife an diesem Block tut; leer: nichts.</summary>
    public static string PipeHint(ItemStack pipe, ushort block)
    {
        var work = Glassworks.At(pipe, block);
        return !work.Possible ? "" : work.Step == GlassStep.Done ? "in den Kühlofen stellen (halten)" : $"{Glassworks.StepName(work.Step)} (halten)";
    }

    /// <summary>Was ein Rechtsklick an einem Gerät tut; null: keines von hier.</summary>
    public static string? Hint(ushort block, ItemStack held, ItemStack[]? shown, bool sneak)
    {
        if (KilnIds.IsWheel(block))
        {
            bool clay = Workpieces.IsClay(Workpieces.KindFor(held.Id));
            if (PotteryWheel.View(shown) is not { } w) return clay ? "Form wählen" : "";
            if (w.Phase == WheelPhase.Done) return "abnehmen";
            return sneak && held.IsEmpty ? "Ton zurücknehmen" : clay || held.IsEmpty ? $"{PotteryWheel.PhaseName(w.Phase)} (halten), dem nassen Ring folgen" : "";
        }
        if (KilnIds.IsMarver(block)) return ToolItems.IsShears(held.Id) ? "Schere ablegen" : held.IsEmpty && shown is { Length: > 0 } ? "Schere nehmen" : "";
        if (KilnIds.IsFurnace(block))
            return held.IsEmpty ? "herausnehmen" : Glassworks.Tints(held.Id) > 0 ? "Glas färben" : Glassworks.Melts(held.Id) ? "in den Hafen geben" : Glassworks.Fuels(held.Id) ? "nachlegen" : "";
        if (KilnIds.IsLehr(block)) return held.IsEmpty ? "herausnehmen" : FireRules.FuelSeconds(held.Id) > 0 ? "nachlegen" : "";
        return null;
    }
}
