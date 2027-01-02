using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Paket Wool am Server: Spinnräder, Webstühle und Maschinen setzen, beschicken und laufen lassen, mit Handkarden und Handspindel arbeiten, Wolldecken auf Betten.
/// Das Scheren steht in GameServer.Shear.cs. <see cref="BlockContainer.Progress"/> ist der Fortschritt des laufenden Gangs (0 bis 1).
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Setzen und Abbauen ----------------

    /// <summary>Kennung beim Setzen; null mit <paramref name="refusal"/>, wenn kein Platz ist. Breite Geräte gehen auch nach links, wenn rechts etwas steht.</summary>
    private ushort? WoolPlaceFor(PlayerSession s, BlockPos pos, ushort item, out string refusal)
    {
        var kind = WoolIds.Of(item).Kind;
        int facing = Doors.FacingFromYaw(s.Yaw);
        refusal = "";
        for (int col = 0; col < kind.Wide; col++)
            if (WoolIds.Make(kind, col, 0, facing) is var id && WoolFits(s, pos, id)) return id;
        refusal = $"{kind.Name}: braucht {(kind.Wide, kind.High) switch { (1, 1) => "festen Boden", (1, _) => "zwei freie Blöcke übereinander auf festem Boden", (_, 1) => "zwei freie Blöcke nebeneinander auf festem Boden", _ => "zwei freie Blöcke Breite und Höhe auf festem Boden" }}.";
        return null;
    }

    private bool WoolFits(PlayerSession s, BlockPos pos, ushort id)
    {
        foreach (var (at, part) in WoolIds.Group(pos, id))
            if (at != pos && !FlatFree(at) || SomeoneIn(at, part) || WoolIds.Of(part).Row == 0 && !Chiseled.Supports(_world, at.Offset(0, -1, 0))) return false;
        return true;
    }

    private void WoolPlaced(BlockPos pos, ushort id)
    {
        if (!WoolIds.Is(id)) return;
        foreach (var (at, part) in WoolIds.Group(pos, id))
            if (at != pos) SetSteamBlock(at, part);
    }

    /// <summary>Wird ein Feld entfernt, gehen die anderen mit, ohne eigenen Fund; was darin lag, fällt heraus.</summary>
    private void RemoveWoolPartner(BlockPos pos, ushort removed)
    {
        if (!WoolIds.Is(removed)) return;
        foreach (var (at, part) in WoolIds.Group(pos, removed))
            if (at != pos && Loaded(at) && _world.GetBlock(at) == part) SetSteamBlock(at, BlockIds.Air);
        var main = WoolIds.Main(pos, removed);
        if (main != pos) DropContainerContents(main);
    }

    // ---------------- Bedienen ----------------

    /// <summary>Aus <see cref="WoolPack.UseBlock"/>: Kommt für jeden angeklickten Block dran.</summary>
    internal bool WoolUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        if (Sleeping.Of(block) is not null) return UseBedBlanket(s, pos, block, sneak);
        if (!WoolIds.Is(block)) return false;
        var kind = WoolIds.Of(block).Kind;
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        var (input, output) = (c.Slots[WoolWorks.InSlot], c.Slots[WoolWorks.OutSlot]);
        if (WoolWorks.Takes(kind.Part, held.Id))
        {
            if (!input.IsEmpty && (input.Id != held.Id || input.Hue != held.Hue || input.Extra != held.Extra)) return Reply(s, "Erst das aufbrauchen, was schon darauf ist.");
            int put = System.Math.Min(sneak ? 1 : held.Count, WoolWorks.MostIn - input.Count);
            if (put <= 0) return Reply(s, "Mehr passt nicht darauf.");
            c.Slots[WoolWorks.InSlot] = held.WithCount(input.Count + put);
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - put));
            EmitPut(held.Id, pos.Center);
        }
        else if (!output.IsEmpty && (held.IsEmpty || held.SameKind(output)))
        {
            GiveOrDrop(s, output, pos.Center);
            c.Slots[WoolWorks.OutSlot] = ItemStack.Empty;
            EmitPut(output.Id, pos.Center, taken: true);
        }
        else if (held.IsEmpty && !input.IsEmpty && (sneak || WoolWorks.Running(kind.Part, input, output) is null))
        {
            GiveOrDrop(s, input, pos.Center); // was angefangen ist, geht verloren wie beim Butterfass
            c.Slots[WoolWorks.InSlot] = ItemStack.Empty;
            c.Progress = 0;
            EmitPut(input.Id, pos.Center, taken: true);
        }
        else if (!held.IsEmpty) return !BlockRegistry.Exists(held.Id) && Reply(s, $"Das gehört nicht auf {WoolText.With(kind.Part)}. Es nimmt: {WoolText.Inputs(kind.Part)}.");
        else return input.IsEmpty ? Reply(s, $"Leer. Es nimmt: {WoolText.Inputs(kind.Part)}.") : true; // gearbeitet wird mit gehaltener Taste (HandleGrind)
        SendInventory(s);
        ShowWool(c, kind.Part);
        _active.Add(c.Pos);
        return true;
    }

    /// <summary>Im Takt der Maschinen, für das erste Feld eines Geräts.</summary>
    private void TickWool(BlockPos pos, ushort id, double dt)
    {
        if (ContainerAt(pos) is not { } c) return;
        var kind = WoolIds.Of(id).Kind;
        double power = kind.HasShaft ? WorksRate(pos) : HandTurned(pos) ? 1 : 0;
        RunWool(c, kind.Part, dt * power);
        if (!kind.HasShaft && power == 0) _active.Remove(pos);
    }

    private void RunWool(BlockContainer c, WoolPart part, double seconds)
    {
        while (seconds > 0 && WoolWorks.Running(part, c.Slots[WoolWorks.InSlot], c.Slots[WoolWorks.OutSlot]) is { } step)
        {
            double left = (1 - c.Progress) * step.Seconds;
            if (seconds < left - 1e-9) { c.Progress += seconds / step.Seconds; seconds = 0; break; }
            seconds -= left;
            c.Progress = 0;
            var (input, output) = (c.Slots[WoolWorks.InSlot], c.Slots[WoolWorks.OutSlot]);
            c.Slots[WoolWorks.OutSlot] = WoolWorks.Made(step, input, output.Count + step.Gives);
            c.Slots[WoolWorks.InSlot] = input.WithCount(input.Count - step.Need);
            if (part is WoolPart.WeightLoom or WoolPart.TreadleLoom or WoolPart.PowerLoom) EmitSound(Sound.WearCloth, c.Pos.Center, 0.6f, 1.1f); // ein Stück Tuch ist fertig
        }
        ShowWool(c, part);
    }

    private bool WoolWorksAt(BlockPos p, ushort id) =>
        _containers.TryGetValue(p, out var c) && WoolWorks.Running(WoolIds.Of(id).Kind.Part, c.Slots[WoolWorks.InSlot], c.Slots[WoolWorks.OutSlot]) is not null;

    private ItemStack[] WoolDisplay(BlockContainer c) => WoolIds.Is(_world.GetBlock(c.Pos)) ? WoolDisplay(c, WoolIds.Of(_world.GetBlock(c.Pos)).Kind.Part) : [];

    private ItemStack[] WoolDisplay(BlockContainer c, WoolPart part)
    {
        if (c.IsEmpty) return [];
        bool turns = WoolIds.Kind(part).HasShaft ? WorksRate(c.Pos) > 0 : HandTurned(c.Pos);
        return [c.Slots[WoolWorks.InSlot], c.Slots[WoolWorks.OutSlot],
            WoolWorks.Marker(part, System.Math.Min(99, (int)(c.Progress * 100)), turns && WoolWorks.Running(part, c.Slots[WoolWorks.InSlot], c.Slots[WoolWorks.OutSlot]) is not null)];
    }

    private void ShowWool(BlockContainer c, WoolPart part) => ShowNow(c, WoolDisplay(c, part));

    // ---------------- Greifer und Trichter ----------------

    private ItemStack FeedWool(BlockContainer c, ItemStack stack)
    {
        var part = WoolIds.Of(_world.GetBlock(c.Pos)).Kind.Part;
        var input = c.Slots[WoolWorks.InSlot];
        if (!WoolWorks.Fits(part, stack, input)) return stack;
        c.Slots[WoolWorks.InSlot] = stack.WithCount(input.Count + 1);
        ShowWool(c, part);
        return stack.WithCount(stack.Count - 1);
    }

    // ---------------- In der Hand ----------------

    /// <summary>Handkarden und Handspindel: beim Drücken und nach der Haltezeit je eine Nachricht, wie beim Auswaschen.</summary>
    internal void WoolByHand(int player, bool finish)
    {
        if (PlayerById(player) is not { Dead: false } s || s.SleepPos is not null) return;
        ushort tool = s.Inventory.SelectedStack.Id;
        if (!WoolWorks.IsHandTool(tool)) return;
        double now = (double)_tickCount / TicksPerSecond;
        if (WoolWorks.NextByHand(tool, i => s.Inventory[i], s.Inventory.Size) is not var (step, slot))
        {
            if (!finish) Reply(s, WoolWorks.MissingText(tool));
            _woolWork.Remove(player);
            return;
        }
        if (!finish) { _woolWork[player] = (tool, now); return; }
        if (!_woolWork.Remove(player, out var work) || work.Tool != tool || now - work.Since < step.Seconds - 0.3) return;
        var material = s.Inventory[slot];
        s.Inventory.SetSlot(slot, material.WithCount(material.Count - step.Need));
        GiveOrDrop(s, new ItemStack(step.Out, 1, 0, Fleece.HasGrade(step.Out) ? Fleece.GradeOf(material) : 0) { Hue = WoolIds.IsColoured(step.Out) ? material.Hue : (byte)0 }, s.Position + new Vec3d(0, 1, 0), send: false);
        SendInventory(s);
        _woolWork[player] = (tool, now); // wer weiter hält, arbeitet gleich weiter
    }

    private readonly Dictionary<int, (ushort Tool, double Since)> _woolWork = new();

    internal void ForgetWoolWork(int player) => _woolWork.Remove(player);

    // ---------------- Wolldecke auf dem Bett ----------------

    /// <summary>Je Fußteil die Farbe der Decke, die darauf liegt.</summary>
    private readonly Dictionary<BlockPos, byte> _bedBlankets = new();

    /// <summary>So viel wärmer (°C) schläft man unter einer Wolldecke.</summary>
    public const double BlanketWarmth = 4;

    private static BlockPos FootOf(BlockPos pos, ushort bed) => Sleeping.IsHead(bed) && Sleeping.Partner(pos, bed) is { } foot ? foot.Pos : pos;

    private bool UseBedBlanket(PlayerSession s, BlockPos pos, ushort bed, bool sneak)
    {
        var foot = FootOf(pos, bed);
        var held = s.Inventory.SelectedStack;
        if (held.Id == WoolIds.Blanket)
        {
            if (Sleeping.Of(bed) is not { SetsSpawn: true } || !Sleeping.IsFoot(_world.GetBlock(foot))) return Reply(s, "Eine Wolldecke gehört auf ein Bett.");
            bool had = _bedBlankets.TryGetValue(foot, out byte old);
            if (had && old == held.Hue) return true;
            LayBlanket(foot, held.Hue);
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - 1));
            if (had) GiveOrDrop(s, new ItemStack(WoolIds.Blanket, 1) { Hue = old }, pos.Center, send: false);
        }
        else if (sneak && held.IsEmpty && _bedBlankets.TryGetValue(foot, out byte hue))
        {
            TakeBlanket(foot);
            GiveOrDrop(s, new ItemStack(WoolIds.Blanket, 1) { Hue = hue }, pos.Center, send: false);
        }
        else return false;
        EmitSound(Sound.WearCloth, pos.Center, 0.8f, 0.9f);
        SendInventory(s);
        return true;
    }

    private void LayBlanket(BlockPos foot, byte hue)
    {
        _bedBlankets[foot] = hue;
        SendToAll(new BedBlanketMsg(foot, true, hue));
    }

    private void TakeBlanket(BlockPos foot)
    {
        if (_bedBlankets.Remove(foot)) SendToAll(new BedBlanketMsg(foot, false, 0));
    }

    /// <summary>Wärme der Decke, unter der dieser Spieler schläft.</summary>
    private double BlanketOver(PlayerSession s) => s.SleepPos is { } at && _bedBlankets.ContainsKey(FootOf(at, _world.GetBlock(at))) ? BlanketWarmth : 0;

    /// <summary>Einmal je Sekunde: Ist ein Bett weg, fällt seine Decke herunter.</summary>
    internal void WoolTick()
    {
        if (_bedBlankets.Count == 0 || _tickCount % TicksPerSecond != 0) return;
        foreach (var (foot, hue) in _bedBlankets.ToList())
        {
            if (!Loaded(foot) || Sleeping.IsFoot(_world.GetBlock(foot))) continue;
            TakeBlanket(foot);
            DropFromBlock(foot, new ItemStack(WoolIds.Blanket, 1) { Hue = hue });
        }
    }

    internal void WoolJoined(int player)
    {
        foreach (var (foot, hue) in _bedBlankets) SendContent(player, new BedBlanketMsg(foot, true, hue));
    }

    internal JsonNode? SaveWool()
    {
        if (_bedBlankets.Count == 0) return null;
        var list = new JsonArray();
        foreach (var (p, hue) in _bedBlankets) list.Add(new JsonArray(p.X, p.Y, p.Z, (int)hue));
        return new JsonObject { ["blankets"] = list };
    }

    internal void LoadWool(JsonElement data)
    {
        _bedBlankets.Clear();
        if (!data.TryGetProperty("blankets", out var list) || list.ValueKind != JsonValueKind.Array) return;
        foreach (var e in list.EnumerateArray())
            if (e.ValueKind == JsonValueKind.Array && e.GetArrayLength() == 4) _bedBlankets[new BlockPos(e[0].GetInt32(), e[1].GetInt32(), e[2].GetInt32())] = (byte)System.Math.Clamp(e[3].GetInt32(), 0, Shades.Count);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Inhalt und Fortschritt eines Geräts, oder null.</summary>
    public (ItemStack In, ItemStack Out, double Progress)? WoolForTest(BlockPos pos)
    {
        (ItemStack, ItemStack, double)? found = null;
        RunOnTick(() =>
        {
            if (WoolIds.Is(_world.GetBlock(pos)) && ContainerAt(pos) is { } c) found = (c.Slots[WoolWorks.InSlot], c.Slots[WoolWorks.OutSlot], c.Progress);
        });
        return found;
    }

    public void SetWoolForTest(BlockPos pos, ItemStack input, ItemStack output = default, double progress = 0) => RunOnTick(() =>
    {
        if (!WoolIds.Is(_world.GetBlock(pos)) || ContainerAt(pos) is not { } c) return;
        (c.Slots[WoolWorks.InSlot], c.Slots[WoolWorks.OutSlot], c.Progress) = (input, output, progress);
        ShowWool(c, WoolIds.Of(_world.GetBlock(pos)).Kind.Part);
    });

    /// <summary>Für Tests: so viele Sekunden mit voller Kraft arbeiten.</summary>
    public void RunWoolForTest(BlockPos pos, double seconds) => RunOnTick(() =>
    {
        if (WoolIds.Is(_world.GetBlock(pos)) && ContainerAt(pos) is { } c) RunWool(c, WoolIds.Of(_world.GetBlock(pos)).Kind.Part, seconds);
    });

    /// <summary>Für Tests und den Probelauf: ein Gerät mit allen Feldern hinstellen; <paramref name="pos"/> ist das Feld unten links.</summary>
    public void BuildWoolForTest(BlockPos pos, WoolPart part, int facing) => RunOnTick(() =>
    {
        foreach (var (at, id) in WoolIds.Group(pos, WoolIds.Make(WoolIds.Kind(part), 0, 0, facing))) SetSteamBlock(at, id);
    });

    public byte? BedBlanketForTest(BlockPos foot)
    {
        byte? hue = null;
        RunOnTick(() => hue = _bedBlankets.TryGetValue(foot, out byte h) ? h : null);
        return hue;
    }

    public void LayBlanketForTest(BlockPos foot, byte hue) => RunOnTick(() => LayBlanket(foot, hue));
}
