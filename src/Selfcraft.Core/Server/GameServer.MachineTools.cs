using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Industrie und Moderne, Gruppe „Werkzeugmaschinen“ (<see cref="MachineTools"/>): hinstellen und abbauen, beladen, Programm wählen, arbeiten, abgeben.
/// Drehbank und Hülsenpresse laufen im Takt der Maschinen (GameServer.Mechanics.cs), Fräsmaschine und Fertigungszentrum mit dem Strom
/// (<see cref="ServeMachineTool"/>). Im Behälter: Setting = Programm, Setting2 = Rest vom Rohling in Hundertsteln, Progress = Fortschritt am Stück.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Wie schnell die Maschine zuletzt lief (1 = volle Leistung), und wann das war; nur für die Anzeige.</summary>
    private readonly Dictionary<BlockPos, (double Rate, long At)> _toolRate = new();

    // ---------------- Hinstellen und Abbauen ----------------

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceMachineTool(BlockPos pos, ushort item, int look, ref ushort? id, ref string refusal)
    {
        if (MachineTools.ToolOf(item) is not { } tool) return false;
        id = MachineTools.BlockAt(tool, _world, pos, look, SteamFree);
        refusal = $"{(tool == MachineTool.MachiningCenter ? "Das" : "Die")} {Machining.Info(tool).Name} braucht "
                  + ((MachineTools.Wide(tool), MachineTools.High(tool)) switch { (2, 1) => "zwei freie Blöcke nebeneinander.", (1, 2) => "zwei freie Blöcke übereinander.", _ => "zwei freie Blöcke in Breite und Höhe." });
        return true;
    }

    /// <summary>Ein Teil steht; die übrigen dazusetzen.</summary>
    private void MachineToolPlaced(BlockPos pos, ushort id)
    {
        if (MachineTools.ToolOf(id) is not { } tool) return;
        int facing = Modern.FacingOf(id), placed = MachineTools.PartOf(id);
        var main = MachineTools.Main(pos, id);
        for (int part = 0; part < MachineTools.Parts(tool); part++)
            if (part != placed) SetSteamBlock(MachineTools.PartPos(tool, main, facing, part), MachineTools.BlockFor(tool, facing, part));
        ContainerAt(main); // gleich anlegen: Schon leer zeigt sie ihr Programm
    }

    /// <summary>Ein Teil ist weg: Die anderen gehen mit (ohne eigenen Fund), und was darin lag, fällt heraus.</summary>
    private void MachineToolRemoved(BlockPos pos, ushort removed)
    {
        if (MachineTools.ToolOf(removed) is not { } tool) return;
        int facing = Modern.FacingOf(removed);
        var main = MachineTools.Main(pos, removed);
        for (int part = 0; part < MachineTools.Parts(tool); part++)
        {
            var at = MachineTools.PartPos(tool, main, facing, part);
            if (at != pos && Loaded(at) && MachineTools.IsPart(tool, facing, part, _world.GetBlock(at))) SetSteamBlock(at, BlockIds.Air);
        }
        DropContainerContents(main);
        _bedPlug.Remove(main);
        _toolRate.Remove(main);
    }

    // ---------------- Bedienen ----------------

    /// <summary>
    /// Rechtsklick. Fräsmaschine und Fertigungszentrum öffnen immer ihr Fenster. An Drehbank und Hülsenpresse legt man mit etwas in der Hand ein, so viel ein
    /// Stück braucht (mit Umschalt den ganzen Stapel); mit leerer Hand öffnen Spindelstock und Pressenkopf das Fenster mit den Programmen (mit Umschalt kommt
    /// gleich das nächste Programm), an der anderen Hälfte nimmt man heraus: Fertiges, dann Späne, dann was noch eingelegt ist.
    /// </summary>
    private bool UseMachineTool(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (MachineTools.ToolOf(id) is not { } tool) return false;
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        bool byHand = !MachineTools.IsElectric(tool);
        if (byHand && !held.IsEmpty) LoadByHand(s, c, tool, held, sneak);
        else if (!MachineTools.IsPanel(id)) TakeFromTool(s, c, tool);
        else if (byHand && sneak) TurnProgram(s, c, tool);
        else UseContainer(s, c.Pos);
        return true;
    }

    private void LoadByHand(PlayerSession s, BlockContainer c, MachineTool tool, ItemStack held, bool all)
    {
        if (RefusesHot(s, c, held)) return;
        var job = MachineTools.JobOf(tool, c.Setting);
        int slot = MachineTools.SlotFor(job, held.Id);
        if (slot < 0 && c.Slots.Take(MachineTools.OutSlot).All(x => x.IsEmpty) && Machining.For(tool).FirstOrDefault(j => Machining.IsBlank(j, held.Id)) is { } other)
        {
            SetProgram(c, tool, other); // leer stellt sie sich auf das ein, was man ihr hinhält
            (job, slot) = (other, MachineTools.BlankSlot);
        }
        if (slot < 0)
        {
            MillSays(s, Machining.For(tool).Any(j => MachineTools.SlotFor(j, held.Id) >= 0) ? $"{job.Name}: dafür passt das nicht." : $"Damit fängt {ToolArticle(tool)} nichts an.");
            return;
        }
        ref var at = ref c.Slots[slot];
        if (!at.IsEmpty && !at.SameKind(held))
        {
            MillSays(s, "Dort liegt schon etwas anderes.");
            return;
        }
        int have = at.IsEmpty ? 0 : at.Count, want = all ? held.Count : slot == MachineTools.BlankSlot ? job.BlankCount : job.Parts[slot - MachineTools.PartSlot].Count;
        int put = System.Math.Min(System.Math.Min(held.Count, want), ItemRegistry.MaxStack(held.Id) - have);
        if (put <= 0)
        {
            MillSays(s, "Mehr passt nicht hinein.");
            return;
        }
        at = held.WithCount(have + put);
        s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - put));
        SendInventory(s);
        EmitSound(Sound.ToolLoad, c.Pos.Center + new Vec3d(0, 0.4, 0));
        ShowTool(c, tool);
        UpdateViewers(c); // ein anderer kann das Fenster offen haben
    }

    private static string ToolArticle(MachineTool tool) => (tool == MachineTool.MachiningCenter ? "das " : "die ") + Machining.Info(tool).Name;

    /// <summary>
    /// Heißes nimmt keine Werkzeugmaschine an, auch nicht im Fenster, und die Antwort ist kurz. Greifer, Band, Trichter und Lagerzugang behalten es, bis es kalt ist
    /// (<see cref="BlockContainer.TooHot"/>). Wahr, wenn es hier nicht weitergeht.
    /// </summary>
    private static bool RefusesHot(PlayerSession s, BlockContainer c, ItemStack stack)
    {
        if (!c.TooHot(stack)) return false;
        if (Machining.For(MachineTools.ToolOf(c.Kind)!.Value).Any(j => MachineTools.SlotFor(j, stack.Id) >= 0)) MillSays(s, "Erst abkühlen lassen.");
        return true;
    }

    private void TurnProgram(PlayerSession s, BlockContainer c, MachineTool tool)
    {
        var job = MachineTools.JobOf(tool, c.Setting);
        var next = MachineTools.Turn(tool, job, c.Slots);
        if (next.Id == job.Id)
        {
            MillSays(s, "Erst herausnehmen, was eingelegt ist.");
            return;
        }
        SetProgram(c, tool, next);
        EmitSound(Sound.RollCrank, c.Pos.Center + new Vec3d(0, 0.6, 0));
        ShowTool(c, tool);
        UpdateViewers(c);
    }

    /// <summary>Ein anderes Programm fängt das Stück neu an; der Rest vom Rohling zählt nur für denselben Rohling weiter.</summary>
    private static void SetProgram(BlockContainer c, MachineTool tool, MachiningJob job)
    {
        var old = MachineTools.JobOf(tool, c.Setting);
        if (old.Id != job.Id) c.Progress = 0;
        if (old.Blank != job.Blank) c.Setting2 = 0;
        c.Setting = job.Id;
    }

    private void TakeFromTool(PlayerSession s, BlockContainer c, MachineTool tool)
    {
        foreach (int slot in (int[])[MachineTools.OutSlot, MachineTools.SwarfSlot, .. Enumerable.Range(MachineTools.BlankSlot, MachineTools.OutSlot)])
        {
            if (c.Slots[slot].IsEmpty) continue;
            s.Inventory.SetSlot(s.Inventory.Selected, c.Slots[slot]);
            c.Slots[slot] = ItemStack.Empty;
            SendInventory(s);
            ShowTool(c, tool);
            UpdateViewers(c);
            return;
        }
    }

    /// <summary>Programm im Fenster gewählt: Was es nicht braucht, bekommt der Spieler zurück.</summary>
    private void ChooseProgram(PlayerSession s, BlockContainer c, MachineTool tool, int jobId)
    {
        if (Machining.Job(jobId) is not { } job || !Machining.Can(tool, job)) return;
        for (int i = MachineTools.BlankSlot; i < MachineTools.OutSlot; i++)
        {
            if (c.Slots[i].IsEmpty || MachineTools.Fits(job, i, c.Slots[i].Id)) continue;
            GiveOrDrop(s, c.Slots[i], c.Pos.Center + new Vec3d(0, 1, 0));
            c.Slots[i] = ItemStack.Empty;
        }
        SetProgram(c, tool, job);
        ShowTool(c, tool);
    }

    // ---------------- Arbeiten ----------------

    private static ToolState ToolStateOf(BlockContainer c, MachineTool tool) => MachineTools.State(tool, MachineTools.JobOf(tool, c.Setting), c.Slots, c.Setting2);

    /// <summary>
    /// Ein Takt Arbeit. <paramref name="dt"/>: Sekunden, <paramref name="rate"/>: Anteil der vollen Leistung (Welle oder Strom), 0, wenn der Antrieb fehlt.
    /// Verbraucht wird, wenn das Stück fertig ist; wer vorher etwas herausnimmt, hat nichts verloren.
    /// </summary>
    private void RunMachineTool(BlockContainer c, MachineTool tool, double dt, double rate)
    {
        var job = MachineTools.JobOf(tool, c.Setting);
        bool changed = HandOver(c, tool);
        for (double left = dt * rate; ;)
        {
            var state = MachineTools.State(tool, job, c.Slots, c.Setting2);
            if (state != ToolState.Works)
            {
                if (state != ToolState.Full && c.Progress != 0) (c.Progress, changed) = (0, true);
                break;
            }
            double seconds = Machining.Seconds(tool, job), need = (1 - c.Progress) * seconds;
            if (left <= 0) break;
            changed = true;
            if (left < need - 1e-6)
            {
                c.Progress += left / seconds;
                break;
            }
            left -= need;
            c.Setting2 = MachineTools.Finish(tool, job, c.Slots, c.Setting2);
            c.Progress = 0;
            HandOver(c, tool);
        }
        _toolRate[c.Pos] = (rate, _tickCount);
        if (changed) UpdateViewers(c);
        ShowTool(c, tool);
    }

    /// <summary>
    /// Fertiges und Späne an der Ausgabe abgeben: auf Band oder Rutsche, in Trichter, Behälter oder Lagerzugang. Steht dort nichts davon, bleibt beides in der
    /// Maschine, auf den Boden wirft sie nichts. Wahr, wenn etwas hinausging.
    /// </summary>
    private bool HandOver(BlockContainer c, MachineTool tool)
    {
        if (WorksForStore(c.Pos)) return false; // das holt der Fertiger
        if (c.Slots[MachineTools.OutSlot].IsEmpty && c.Slots[MachineTools.SwarfSlot].IsEmpty) return false;
        var target = MachineTools.Outlet(c.Pos, _world.GetBlock(c.Pos));
        if (!Loaded(target) || _world.GetBlock(target) == BlockIds.Air) return false;
        bool moved = false;
        foreach (int slot in (int[])[MachineTools.OutSlot, MachineTools.SwarfSlot])
        {
            if (c.Slots[slot].IsEmpty) continue;
            var rest = Deliver(target, c.Slots[slot], false);
            moved |= rest.Count != c.Slots[slot].Count || rest.IsEmpty;
            c.Slots[slot] = rest;
        }
        return moved;
    }

    // ---------------- Strom ----------------

    /// <summary>So viele Watt will die Maschine. Ein Kabel an einem ihrer Teile genügt, wie beim Bett (<see cref="OutfitWatts"/>).</summary>
    private double MachineToolWatts(BlockPos p, ushort id)
    {
        if (MachineTools.ToolOf(id) is not { } tool || !MachineTools.IsElectric(tool)) return 0;
        var main = MachineTools.Main(p, id);
        return OtherPartPlugged(main, p) ? 0 : MachineTools.Watts(tool, ContainerAt(p) is { } c && ToolStateOf(c, tool) == ToolState.Works);
    }

    /// <summary>Zweimal je Sekunde für jeden Teil. Es arbeitet der, an dem das Kabel hängt; hängt keines daran, hält der erste die Anzeige frisch.</summary>
    private void ServeMachineTool(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (MachineTools.ToolOf(id) is not { } tool || !MachineTools.IsElectric(tool) || ContainerAt(p) is not { } c) return;
        var main = c.Pos;
        if (OtherPartPlugged(main, p)) return;
        bool plugged = share.Got > 0;
        if (plugged) _bedPlug[main] = (p, _tickCount);
        else if (p != main || _bedPlug.TryGetValue(main, out var plug) && plug.Part != p && Lately(plug.At)) return;
        double rate = plugged ? share.Ratio : 0;
        bool works = ToolStateOf(c, tool) == ToolState.Works;
        // die Fräsmaschine leuchtet nur bei der Arbeit, im Fertigungszentrum brennt Licht, solange Strom da ist
        SetToolOn(main, tool, plugged && (works || tool == MachineTool.MachiningCenter));
        RunMachineTool(c, tool, dt, works ? rate : 0);
        if (_workTick % TicksPerSecond == 0) UpdateViewers(c);
    }

    private void SetToolOn(BlockPos main, MachineTool tool, bool on)
    {
        int facing = Modern.FacingOf(_world.GetBlock(main));
        for (int part = 0; part < MachineTools.Parts(tool); part++)
        {
            var at = MachineTools.PartPos(tool, main, facing, part);
            if (Loaded(at) && _world.GetBlock(at) is var id && MachineTools.IsPart(tool, facing, part, id)) SetElectricBlock(at, id, Modern.With(id, on));
        }
    }

    /// <summary>Warum die Maschine gerade nichts zu tun hat, null, wenn sie arbeiten kann.</summary>
    private static string? ToolIdleText(BlockContainer c, MachineTool tool) => ToolStateOf(c, tool) switch
    {
        ToolState.Empty => "Leer",
        ToolState.Waiting => $"Es fehlt: {Recipes.IngredientName(MachineTools.Missing(MachineTools.JobOf(tool, c.Setting), c.Slots, c.Setting2))}",
        ToolState.Full => "Voll: Fertiges und Späne herausnehmen",
        _ => null,
    };

    /// <summary>Erste Zeile zum Strom im Fenster.</summary>
    private string? MachineToolText(BlockPos p, ushort id, GridShare g)
    {
        if (MachineTools.ToolOf(id) is not { } tool || ContainerAt(p) is not { } c) return null;
        if (ToolIdleText(c, tool) is { } idle) return idle;
        return g.Enough ? $"Arbeitet, braucht {Watts(g.Want)}" : g.Got > 0 ? $"Arbeitet langsam: zu wenig Strom, {Watts(g.Got)} von {Watts(g.Want)}" : "Steht: kein Strom";
    }

    /// <summary>Text im Fenster: was die Maschine tut, dann die Welle oder das Netz des Teils, an dem das Kabel hängt.</summary>
    private string MachineToolInfo(BlockContainer c)
    {
        if (MachineTools.ToolOf(c.Kind) is { } tool && !MachineTools.IsElectric(tool))
            return $"{ToolIdleText(c, tool) ?? (WorksRate(c.Pos) > 0 ? "Arbeitet" : "Steht: die Welle dreht sich nicht")}\n{PowerText(c.Pos)}";
        var at = _bedPlug.TryGetValue(c.Pos, out var plug) && Lately(plug.At) ? plug.Part : c.Pos;
        return ElectricInfo(at, _world.GetBlock(at));
    }

    // ---------------- Anzeige ----------------

    /// <summary>Was alle sehen: der Stand der Maschine, dann Rohling, Fertiges und Späne (<see cref="DisplayOf"/>).</summary>
    private ItemStack[] ToolDisplay(BlockContainer c, MachineTool tool)
    {
        var job = MachineTools.JobOf(tool, c.Setting);
        var state = ToolStateOf(c, tool);
        double rate = state == ToolState.Works && _toolRate.TryGetValue(c.Pos, out var r) && Lately(r.At) ? r.Rate : 0;
        var swarf = c.Slots[MachineTools.SwarfSlot];
        var view = new ToolView(job.Id, state, swarf.IsEmpty ? 0 : System.Math.Clamp((swarf.Count + 7) / 8, 1, 7), (int)(System.Math.Clamp(c.Progress, 0, 0.9999) * ToolView.Steps),
            rate <= 0 ? 0 : System.Math.Clamp((int)System.Math.Round(rate * ToolView.SpeedSteps), 1, 31));
        return [MachineTools.Marker(tool, view), c.Slots[MachineTools.BlankSlot], c.Slots[MachineTools.OutSlot], swarf];
    }

    /// <summary>Den neuen Stand gleich allen zeigen, nicht erst beim nächsten Vergleich.</summary>
    private void ShowTool(BlockContainer c, MachineTool tool)
    {
        if (_catchingUp) return; // das holt TickDisplays nach
        var items = ToolDisplay(c, tool);
        if (_shown.TryGetValue(c.Pos, out var old) && SameDisplay(old, items)) return;
        _shown[c.Pos] = items;
        SendToAll(new DisplayMsg(c.Pos, items));
    }
}
