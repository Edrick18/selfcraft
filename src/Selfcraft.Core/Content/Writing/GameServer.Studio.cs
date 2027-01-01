using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Paket Writing: Kamera, Dunkelkammertisch, Pressen, Rahmen und angeheftete Blätter in der Welt. Was darin und daran ist, steckt in Behältern ohne Fenster
// (StudioIds.WorksKind, WallKind); so wandert es mit dem Spielstand, fällt beim Abbauen heraus und erreicht über die Anzeige der Behälter alle Spieler.
public sealed partial class GameServer
{
    // ---------------- Setzen ----------------

    /// <summary>Kennung beim Setzen; null mit <paramref name="refusal"/>, wenn kein Platz oder kein Halt ist.</summary>
    private ushort? StudioPlaceFor(PlayerSession s, BlockPos pos, ushort item, byte face, out string refusal)
    {
        refusal = "";
        int look = Doors.FacingFromYaw(s.Yaw);
        if (StudioIds.IsFrame(item))
        {
            var shape = StudioIds.ShapeOf(item);
            refusal = shape.Wide == 1 ? "Der Rahmen braucht eine feste Wand." : $"Der Rahmen braucht eine feste Wand, {shape.Wide} breit und {shape.High} hoch frei.";
            int clicked = WallOf(face);
            if (clicked < 0) clicked = look;
            // Der Block, den man gesetzt hat, ist irgendein Feld; getragen wird es vom Feld unten links
            return WallSpot(pos, StudioIds.Frame(StudioIds.FrameStyle(item), StudioIds.FrameSize(item), clicked)) is { } main
                ? main == pos ? StudioIds.Frame(StudioIds.FrameStyle(item), StudioIds.FrameSize(item), clicked) : RememberWall(pos, main, StudioIds.Frame(StudioIds.FrameStyle(item), StudioIds.FrameSize(item), clicked))
                : null;
        }
        var kind = StudioIds.Of(item).Kind;
        for (int col = 0; col < kind.Wide; col++)
            if (StudioIds.Make(kind, col, 0, look) is var id && StudioFits(s, pos, id)) return id;
        refusal = $"{kind.Name}: braucht {(kind.Wide, kind.High) switch { (1, _) => "zwei freie Blöcke übereinander auf festem Boden", (_, 1) => "zwei freie Blöcke nebeneinander auf festem Boden", _ => "zwei freie Blöcke Breite und Höhe auf festem Boden" }}.";
        return null;
    }

    /// <summary>Der angeklickten Seite gegenüber: in welcher Richtung die Wand liegt; -1 für Boden und Decke.</summary>
    private static int WallOf(byte face) => face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 };

    private (BlockPos Filler, BlockPos Main, ushort Id) _wallPlacing;

    private ushort RememberWall(BlockPos pos, BlockPos main, ushort id)
    {
        _wallPlacing = (pos, main, id);
        return (ushort)(StudioIds.Filler + StudioIds.Facing(id));
    }

    /// <summary>Wo das Feld unten links hinkommt, damit dieses Wandstück über <paramref name="pos"/> passt; am liebsten genau dort.</summary>
    private BlockPos? WallSpot(BlockPos pos, ushort id)
    {
        var shape = StudioIds.ShapeOf(id);
        int facing = StudioIds.Facing(id);
        var (x, z) = StudioIds.Right(facing);
        for (int row = 0; row < shape.High; row++)
            for (int col = 0; col < shape.Wide; col++)
            {
                var main = pos.Offset(-x * col, -row, -z * col);
                if (StudioIds.WallGroup(main, id).All(g => (g.Pos == pos || FlatFree(g.Pos)) && HoldsFlat(Behind(g.Pos, facing), facing))) return main;
            }
        return null;
    }

    private bool StudioFits(PlayerSession s, BlockPos pos, ushort id)
    {
        foreach (var (at, part) in StudioIds.Group(pos, id))
            if (at != pos && !FlatFree(at) || SomeoneIn(at, part) || StudioIds.Of(part).Row == 0 && !Chiseled.Supports(_world, at.Offset(0, -1, 0))) return false;
        return true;
    }

    /// <summary>Der Block steht; die anderen Felder kommen dazu.</summary>
    private void StudioPlaced(BlockPos pos, ushort id)
    {
        if (!StudioIds.Is(id)) return;
        if (StudioIds.IsFiller(id) && _wallPlacing.Filler == pos)
        {
            SetSteamBlock(_wallPlacing.Main, _wallPlacing.Id);
            (pos, id) = (_wallPlacing.Main, _wallPlacing.Id);
        }
        foreach (var (at, part) in StudioIds.IsWorks(id) ? StudioIds.Group(pos, id) : StudioIds.WallGroup(pos, id))
            if (at != pos && _world.GetBlock(at) != part) SetSteamBlock(at, part);
        if (StudioIds.IsWorks(id) && ContainerAt(pos) is { } c) ShowStudio(c);
    }

    // ---------------- Abbauen ----------------

    /// <summary>Wird ein Feld entfernt, gehen die anderen mit, ohne eigenen Fund; was darin lag, fällt heraus.</summary>
    private void RemoveStudioPartner(BlockPos pos, ushort removed)
    {
        if (StudioIds.IsWorks(removed))
        {
            foreach (var (at, part) in StudioIds.Group(pos, removed))
                if (at != pos && Loaded(at) && _world.GetBlock(at) == part) SetSteamBlock(at, BlockIds.Air);
            var main = StudioIds.Main(pos, removed);
            if (main != pos) DropContainerContents(main);
            return;
        }
        if (!StudioIds.IsWall(removed)) return;
        var first = pos;
        ushort id = removed;
        if (StudioIds.IsFiller(removed))
        {
            if (StudioIds.WallMain(_world.GetBlock, pos, removed) is not { } at) return;
            (first, id) = (at, _world.GetBlock(at));
            SetSteamBlock(first, BlockIds.Air);
            DropContainerContents(first);
            if (StudioIds.ItemOf(id) is not 0 and var frame) DropFromBlock(pos, new ItemStack(frame, 1));
        }
        foreach (var (at, part) in StudioIds.WallGroup(first, id))
            if (at != pos && at != first && Loaded(at) && _world.GetBlock(at) == part) SetSteamBlock(at, BlockIds.Air);
    }

    /// <summary>Nach jedem Entfernen: Rahmen und Blätter an diesem Block verlieren ihren Halt.</summary>
    private void DropStudioFrom(BlockPos gone)
    {
        for (int facing = 0; facing < 4; facing++)
        {
            var (x, z) = Facings.Dir(facing);
            var at = gone.Offset(-x, 0, -z);
            ushort id = _world.GetBlock(at);
            if (!StudioIds.IsWall(id) || StudioIds.Facing(id) != facing || HoldsFlat(gone, facing)) continue;
            if (StudioIds.WallMain(_world.GetBlock, at, id) is not { } main)
            {
                SetSteamBlock(at, BlockIds.Air);
                continue;
            }
            ushort first = _world.GetBlock(main);
            SetSteamBlock(main, BlockIds.Air);
            DropContainerContents(main);
            RemoveStudioPartner(main, first);
            if (StudioIds.ItemOf(first) is not 0 and var frame) DropFromBlock(at, new ItemStack(frame, 1));
        }
    }

    // ---------------- Bedienen ----------------

    /// <summary>Kommt für jeden angeklickten Block dran (WritingUseBlock).</summary>
    private bool StudioUse(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        if (StudioIds.IsWall(block)) return UseFrame(s, pos, sneak);
        if (!StudioIds.IsWorks(block)) return false;
        if (ContainerAt(pos) is not { } c) return true;
        var part = StudioIds.Of(block).Kind.Part;
        var held = s.Inventory.SelectedStack;
        int slot = StudioWorks.SlotFor(part, held);
        if (slot >= 0) return LoadStudio(s, c, part, slot, held, sneak);
        if (!held.IsEmpty)
        {
            if (WritingIds.IsWritable(held.Id) || held.Id == StudioIds.Exposed) return Reply(s, "Das gehört hier nicht hinein.");
            return !BlockRegistry.Exists(held.Id) && Reply(s, $"Das nimmt {(part is StudioPart.DarkTable ? "der Tisch" : part is StudioPart.PlateCamera ? "die Kamera" : "die Presse")} nicht an.");
        }
        int take = !c.Slots[StudioWorks.Out].IsEmpty ? StudioWorks.Out
            : part == StudioPart.PlateCamera ? c.Slots[StudioWorks.Work] is { IsEmpty: false } plate && (sneak || plate.Id == StudioIds.Exposed) ? StudioWorks.Work : -1
            : sneak ? System.Array.FindIndex(c.Slots, 0, StudioWorks.Slots, x => !x.IsEmpty)
            : part == StudioPart.DarkTable && c.Slots[StudioWorks.Work].Id == StudioIds.Negative && c.Slots[StudioWorks.Paper].IsEmpty ? StudioWorks.Work : -1;
        if (take < 0)
        {
            if (part != StudioPart.PlateCamera && StudioWorks.Next(part, c.Slots, c.Setting, (byte)c.Setting2, out string missing) is null && missing.Length > 0) Reply(s, missing);
            return true;
        }
        var out1 = c.Slots[take];
        c.Slots[take] = ItemStack.Empty;
        if (take is StudioWorks.Work or StudioWorks.Paper) c.Progress = 0;
        GiveOrDrop(s, out1, pos.Center);
        EmitPut(out1.Id, pos.Center, taken: true);
        ShowStudio(c);
        return true;
    }

    private bool LoadStudio(PlayerSession s, BlockContainer c, StudioPart part, int slot, ItemStack held, bool sneak)
    {
        if (slot == StudioWorks.Work && StudioWorks.IsPress(part) && WritingIds.IsWritable(held.Id) && _books.Get(held.Extra) is not { Signed: true })
            return Reply(s, "Gesetzt wird nur, was signiert ist.");
        if (StudioIds.HasPicture(held.Id) && _pictures.Head(held.Extra) is null) return Reply(s, "Darauf ist nichts mehr zu erkennen.");
        var had = c.Slots[slot];
        int most = System.Math.Min(StudioWorks.MostIn(part, slot), slot == StudioWorks.Work ? 1 : int.MaxValue);
        bool swap = !had.IsEmpty && (slot == StudioWorks.Work || !had.SameKind(held));
        if (swap && slot == StudioWorks.Work && had.SameKind(held)) return true;
        int put = System.Math.Min(sneak ? 1 : held.Count, most - (swap ? 0 : had.Count));
        if (put <= 0) return Reply(s, "Mehr passt nicht hinein.");
        c.Slots[slot] = held.WithCount((swap ? 0 : had.Count) + put);
        s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - put));
        if (swap) GiveOrDrop(s, had, c.Pos.Center, send: false); // das Alte kommt zurück
        if (slot is StudioWorks.Work or StudioWorks.Paper && (swap || had.IsEmpty)) c.Progress = 0;
        EmitPut(held.Id, c.Pos.Center);
        SendInventory(s);
        ShowStudio(c);
        if (StudioIds.HasShaft(_world.GetBlock(c.Pos))) _active.Add(c.Pos);
        return true;
    }

    /// <summary>Ein Bild in den Rahmen und heraus; ein angeheftetes Blatt nimmt man ganz ab.</summary>
    private bool UseFrame(PlayerSession s, BlockPos pos, bool sneak)
    {
        if (ContainerAt(pos) is not { } c) return true;
        ushort id = _world.GetBlock(c.Pos);
        var (held, had) = (s.Inventory.SelectedStack, c.Slots[0]);
        if (StudioIds.IsSheet(id))
        {
            if (!held.IsEmpty || !sneak) return true; // ansehen kann es jeder, das macht das Spiel allein
            SetSteamBlock(c.Pos, BlockIds.Air);
            _containers.Remove(c.Pos);
            RemoveStudioPartner(c.Pos, id);
            GiveOrDrop(s, had, pos.Center);
            EmitSound(Sound.PaperPin, pos.Center, 0.8f, 1.1f);
            return true;
        }
        if (!held.IsEmpty && StudioIds.FitsFrame(id, held.Id))
        {
            if (held.Extra == 0 || !had.IsEmpty && had.SameKind(held)) return true;
            c.Slots[0] = held.WithCount(1);
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - 1));
            if (!had.IsEmpty) GiveOrDrop(s, had, pos.Center, send: false);
            SendInventory(s);
        }
        else if (held.IsEmpty && sneak && !had.IsEmpty)
        {
            c.Slots[0] = ItemStack.Empty;
            GiveOrDrop(s, had, pos.Center);
        }
        else return held.Id != StudioIds.Poster && held.Id != StudioIds.TextPoster || Reply(s, held.Id == StudioIds.Poster ? "Ein Plakat braucht einen großen Rahmen." : "Ein Anschlag passt in keinen Rahmen, er wird angeheftet.");
        EmitSound(Sound.PaperPin, pos.Center, 0.8f);
        ShowNow(c, StudioDisplay(c));
        return true;
    }

    /// <summary>Ein Blatt aus der Hand an die Wand heften.</summary>
    private void PinSheet(PlayerSession s, BlockPos wall, byte face)
    {
        var held = s.Inventory.SelectedStack;
        int shape = StudioIds.ShapeFor(held.Id), facing = WallOf(face);
        if (held.IsEmpty || held.Extra == 0 || shape < 0 || facing < 0 || !Loaded(wall) || !InReach(s, wall)) return;
        var (x, z) = Facings.Dir(facing);
        var at = wall.Offset(-x, 0, -z);
        ushort id = StudioIds.Sheet(shape, facing);
        var size = StudioIds.ShapeOf(id);
        if (!FlatFree(at) || WallSpot(at, id) is not { } main)
        {
            Reply(s, size.Wide == 1 ? "Hier ist kein Platz." : $"Ein Plakat braucht eine feste Wand, {size.Wide} breit und {size.High} hoch frei.");
            return;
        }
        if (StudioIds.WallGroup(main, id).Any(g => !MayTouch(s, g.Pos, ClaimRight.All, locks: false))) return;
        foreach (var (spot, part) in StudioIds.WallGroup(main, id)) SetSteamBlock(spot, part);
        if (ContainerAt(main) is not { } c) return;
        c.Slots[0] = held.WithCount(1);
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        EmitSound(Sound.PaperPin, at.Center, 0.9f, 0.9f);
        ShowNow(c, StudioDisplay(c));
    }

    // ---------------- Arbeiten ----------------

    /// <summary>Wer zuletzt an welchem Gerät gearbeitet hat (Takt).</summary>
    private readonly Dictionary<BlockPos, long> _studioHands = [];

    private void WorkStudio(PlayerSession s, BlockPos pos)
    {
        if (Spectating(s) || !InRange(s, pos)) return;
        ushort block = _world.GetBlock(pos);
        if (!StudioIds.IsWorks(block) || StudioIds.Of(block).Kind is not { Demand: 0 } kind || kind.Part == StudioPart.PlateCamera) return;
        pos = StudioIds.Main(pos, block);
        if (_studioHands.ContainsKey(pos)) { _studioHands[pos] = _tickCount; return; }
        if (!InReachUse(s, pos) || ContainerAt(pos) is not { } c) return;
        if (StudioWorks.Next(kind.Part, c.Slots, c.Setting, (byte)c.Setting2, out string missing) is null) { Refuse(s, missing); return; }
        if (kind.Part == StudioPart.DarkTable && TooBright(pos) is { } bright) { Refuse(s, bright); return; }
        _studioHands[pos] = _tickCount;
    }

    /// <summary>Warum es hier zu hell ist, oder null. Gemessen wird über der Tischplatte.</summary>
    private string? TooBright(BlockPos pos)
    {
        return WorldLight(pos.Offset(0, 1, 0)) <= StudioWorks.DarkEnough ? null : "Hier ist es zu hell, die Platte liefe schwarz an.";
    }

    /// <summary>Jeden Takt: Geräte, an denen jemand mit der Hand arbeitet.</summary>
    private void TickStudio()
    {
        if (_studioHands.Count == 0) return;
        foreach (var (pos, at) in _studioHands.ToList())
        {
            if (_tickCount - at > TicksPerSecond * 3 / 4 || !Loaded(pos) || !StudioIds.IsWorks(_world.GetBlock(pos)) || ContainerAt(pos) is not { } c)
            {
                _studioHands.Remove(pos);
                if (Loaded(pos) && ContainerAt(pos) is { } idle && idle.Kind == StudioIds.WorksKind) ShowStudio(idle);
                continue;
            }
            RunStudio(c, StudioIds.Of(_world.GetBlock(pos)).Kind.Part, _options.FireSpeed / TicksPerSecond);
        }
    }

    /// <summary>Im Takt der Maschinen: die Schnellpresse an der Welle.</summary>
    private void TickRapidPress(BlockPos pos, double dt)
    {
        if (ContainerAt(pos) is { } c) RunStudio(c, StudioPart.RapidPress, dt * WorksRate(pos) * StudioWorks.RapidPace);
    }

    private bool StudioWantsPower(BlockPos p) =>
        _containers.TryGetValue(p, out var c) && StudioWorks.Next(StudioPart.RapidPress, c.Slots, c.Setting, (byte)c.Setting2, out _) is not null;

    private void RunStudio(BlockContainer c, StudioPart part, double seconds)
    {
        bool done = false;
        while (seconds > 0 && StudioWorks.Next(part, c.Slots, c.Setting, (byte)c.Setting2, out _) is { } job)
        {
            double left = (1 - c.Progress) * job.Seconds;
            if (seconds < left - 1e-9) { c.Progress += seconds / job.Seconds; break; }
            seconds -= left;
            c.Progress = 0;
            void Use(int slot, int n) => c.Slots[slot] = c.Slots[slot].WithCount(c.Slots[slot].Count - n);
            if (job.Ink > 0)
            {
                if (c.Setting < job.Ink) // ein neuer Topf: die Reste der alten Farbe gehen dabei drauf, wenn es eine andere ist
                {
                    byte hue = c.Slots[StudioWorks.Ink].Hue;
                    (c.Setting, c.Setting2) = (StudioWorks.SheetsPerInk + (hue == c.Setting2 ? c.Setting : 0), hue);
                    Use(StudioWorks.Ink, 1);
                }
                c.Setting -= job.Ink;
            }
            if (job.Chemistry) { Use(StudioWorks.Ink, 1); Use(StudioWorks.Extra, 1); }
            if (job.Paper > 0) Use(StudioWorks.Paper, job.Paper);
            if (job.TakesWork) c.Slots[StudioWorks.Work] = job.Out;
            else c.Slots[StudioWorks.Out] = job.Out.WithCount(c.Slots[StudioWorks.Out].Count + 1);
            EmitSound(part == StudioPart.DarkTable ? Sound.TrayRinse : Sound.PaperPin, c.Pos.Center + new Vec3d(0, 0.5, 0), 0.9f);
            done = true;
        }
        if (done) ShowStudio(c); // dazwischen meldet TickDisplays den Fortschritt, viermal in der Sekunde
    }

    private void ShowStudio(BlockContainer c) => ShowNow(c, StudioDisplay(c));

    /// <summary>Geräte zeigen sich immer, auch leer: Das Spiel zeichnet danach ihre beweglichen Teile. Wandstücke nur, wenn etwas daran hängt.</summary>
    private ItemStack[] StudioDisplay(BlockContainer c)
    {
        if (c.Kind == StudioIds.WallKind) return c.Slots[0].IsEmpty ? [] : [c.Slots[0]];
        ushort block = _world.GetBlock(c.Pos);
        if (!StudioIds.IsWorks(block)) return [];
        bool runs = StudioIds.HasShaft(block) ? WorksRate(c.Pos) > 0 && StudioWantsPower(c.Pos) : _studioHands.ContainsKey(c.Pos);
        return StudioWorks.Show(c.Slots, c.Progress, runs, c.Setting, (byte)c.Setting2);
    }

    // ---------------- Greifer und Trichter ----------------

    private ItemStack FeedStudio(BlockContainer c, ItemStack stack)
    {
        if (c.Kind != StudioIds.WorksKind) return stack;
        var part = StudioIds.Of(_world.GetBlock(c.Pos)).Kind.Part;
        int slot = StudioWorks.SlotFor(part, stack);
        if (slot is not (StudioWorks.Paper or StudioWorks.Ink) && !(slot == StudioWorks.Extra && part == StudioPart.DarkTable)) return stack; // die Vorlage legt man selbst ein
        var had = c.Slots[slot];
        if (!had.IsEmpty && !had.SameKind(stack) || had.Count >= StudioWorks.MostIn(part, slot)) return stack;
        c.Slots[slot] = stack.WithCount(had.Count + 1);
        ShowStudio(c);
        return stack.WithCount(stack.Count - 1);
    }

    /// <summary>Für Tests und den Probelauf: was in einem Gerät oder Rahmen steckt.</summary>
    public ItemStack[] StudioSlotsForTest(BlockPos pos)
    {
        ItemStack[] found = [];
        RunOnTick(() => found = ContainerAt(pos)?.Slots.ToArray() ?? []);
        return found;
    }

    public void SetStudioForTest(BlockPos pos, int slot, ItemStack stack) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { } c) return;
        c.Slots[slot] = stack;
        ShowNow(c, StudioDisplay(c));
        if (StudioIds.HasShaft(_world.GetBlock(c.Pos))) _active.Add(c.Pos);
    });
}
