using System.Numerics;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Umbau Schritt 1: Feuerstein klopfen, Ton formen (als Werkstück am Boden) und Waschpfanne.</summary>
public sealed partial class GameServer
{
    /// <summary>Werkstücke am Boden (Block <see cref="BlockIds.WorkSpot"/>), gespeichert in workpieces.json.</summary>
    private readonly Dictionary<BlockPos, Workpiece> _workpieces = new();

    /// <summary>
    /// Rechtsklick mit Feuerstein oder Ton oben auf festen Boden legt ein Werkstück darauf, Rechtsklick auf ein Werkstück ohne Vorlage
    /// zeigt die Vorlagen; mit der leeren Waschpfanne auf Sand oder Kies wird die Pfanne gefüllt. Wahr, wenn der Klick damit erledigt ist.
    /// </summary>
    private bool UseWork(PlayerSession s, BlockPos pos, ushort block)
    {
        var held = s.Inventory.SelectedStack;
        if (held.Id == ItemIds.WashPan && Panning.FilledWith(block) is var filled and not 0)
        {
            var above = pos.Offset(0, 1, 0);
            var aboveDef = BlockRegistry.Get(_world.GetBlock(above));
            if (!aboveDef.Replaceable && !aboveDef.NeedsSupport) return true; // nur von oben zugänglichen Sand nehmen
            _world.SetByPlayer(pos, BlockIds.Air);
            BroadcastBlock(pos, BlockIds.Air);
            DropUnsupportedAbove(pos); // was darauf stand (Pflanze, Fackel, Lampe), fällt wie beim Graben
            s.Inventory.SetSlot(s.Inventory.Selected, Panning.Filled(filled, pos.X, pos.Z)); // sie merkt sich, woher der Sand ist
            SendInventory(s);
            return true;
        }
        if (Panning.IsFilled(held.Id)) return true; // ausgewaschen wird durch Halten (HandlePan sagt, wenn das Wasser fehlt)
        if (block == BlockIds.WorkSpot)
        {
            if (WorkAt(pos) is { } existing)
            {
                if (existing.Recipe < 0) s.Conn.Send(WorkMsg(pos, existing, choose: true));
            }
            return true;
        }
        var kind = Workpieces.KindFor(held);
        if (kind == WorkKind.None || !Workpieces.IsWorkSurface(block)) return false;
        var at = pos.Offset(0, 1, 0);
        ushort there = _world.GetBlock(at);
        if (!BlockRegistry.Get(there).Replaceable || BlockRegistry.IsLiquid(there) || !_world.HasChunk(at.Chunk))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Oben auf dem Block muss Platz sein."));
            return true;
        }
        _world.SetByPlayer(at, BlockIds.WorkSpot);
        BroadcastBlock(at, BlockIds.WorkSpot);
        var w = new Workpiece { Kind = kind };
        _workpieces[at] = w;
        BroadcastWork(at, w);
        s.Conn.Send(WorkMsg(at, w, choose: true));
        if (Workpieces.StoneOf(kind) is not null) EmitSound(Sound.KnapPlace, at.Center);
        return true;
    }

    /// <summary>Das Werkstück an dieser Stelle, solange der Block noch dort steht.</summary>
    private Workpiece? WorkAt(BlockPos pos)
    {
        if (!_workpieces.TryGetValue(pos, out var w)) return null;
        if (_world.GetBlock(pos) == BlockIds.WorkSpot) return w;
        _workpieces.Remove(pos);
        BroadcastWorkGone(pos);
        return null;
    }

    private static WorkpieceMsg WorkMsg(BlockPos pos, Workpiece w, bool choose = false) => new(pos, w.Kind, w.Recipe, w.Pack(), choose);

    private void BroadcastWork(BlockPos pos, Workpiece w)
    {
        var msg = WorkMsg(pos, w);
        foreach (var p in _players.Values) p.Conn.Send(msg);
    }

    private void BroadcastWorkGone(BlockPos pos)
    {
        var msg = new WorkpieceMsg(pos, WorkKind.None, -1, []);
        foreach (var p in _players.Values) p.Conn.Send(msg);
    }

    /// <summary>Werkstück fertig oder aufgehoben: Block weg, alle sehen es.</summary>
    private void RemoveWork(BlockPos pos)
    {
        _workpieces.Remove(pos);
        if (_world.GetBlock(pos) == BlockIds.WorkSpot)
        {
            _world.SetByPlayer(pos, BlockIds.Air);
            BroadcastBlock(pos, BlockIds.Air);
        }
        BroadcastWorkGone(pos);
    }

    /// <summary>Der Werkstück-Block wurde abgebaut (oder sein Untergrund): mit Vorlage gibt es den Stoff zurück.</summary>
    private void DropWork(BlockPos pos)
    {
        if (!_workpieces.Remove(pos, out var w)) return;
        BroadcastWorkGone(pos);
        if (Workpieces.IsClay(w.Kind))
        {
            // Ton: was gesetzt oder schon aus der Hand genommen war, ergibt wieder Klumpen (Rest unter 25 Würfeln geht verloren, vorläufig)
            int clay = (w.FilledCount + w.ClayVoxels) / Workpieces.VoxelsPerClay;
            if (clay > 0) DropFromBlock(pos, new ItemStack(Workpieces.Material(w.Kind), clay));
        }
        else if (w.Template is { } r) DropFromBlock(pos, Workpieces.WithWood(new ItemStack(Workpieces.Material(w.Kind), r.Cost), w.Kind));
    }

    /// <summary>Am Werkstück arbeiten. Der Server prüft Abstand, Vorlage und Stoff und meldet allen den neuen Stand.</summary>
    private void HandleWorkAction(PlayerSession s, WorkActionMsg m)
    {
        var at = m.Pos;
        if (WorkAt(at) is not { } w) return;
        if (s.Dead || !InReach(s, at))
        {
            s.Conn.Send(WorkMsg(at, w));
            return;
        }

        bool carving = Workpieces.IsCarving(w.Kind);
        if (carving && m.Action is WorkActionKind.Remove or WorkActionKind.Auto && w.Recipe >= 0 && ItemRegistry.Tool(s.Inventory.SelectedStack)?.Kind != ToolKind.Knife)
        {
            SmithHint(s, "Dafür braucht es ein Messer.");
            s.Conn.Send(WorkMsg(at, w));
            return;
        }

        // Stein auf Stein: Geschlagen wird mit einem zweiten Stein in der Hand (er bleibt ganz)
        if (Workpieces.StoneOf(w.Kind) is not null && m.Action is WorkActionKind.Remove or WorkActionKind.Auto && w.Recipe >= 0 && !Workpieces.IsHammerstone(s.Inventory.SelectedStack.Id))
        {
            SmithHint(s, "Nimm einen zweiten Stein in die Hand und schlag damit.");
            s.Conn.Send(WorkMsg(at, w));
            return;
        }

        WorkResult result;
        int whole = carving ? w.FilledCount : 0;
        switch (m.Action)
        {
            case WorkActionKind.Select:
            {
                if (w.Recipe >= 0 || Workpieces.Get(m.A) is not { } r || !Workpieces.Fits(r, w.Kind)) return;
                ushort material = Workpieces.Material(w.Kind);
                if (Workpieces.IsClay(w.Kind))
                {
                    // Ton wird nicht vorab bezahlt, sondern beim Setzen aus der Hand genommen
                    w.Begin(r);
                    BroadcastWork(at, w);
                    return;
                }
                if (!TakeWorkStuff(s, w.Kind, material, r.Cost))
                {
                    s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Dafür brauchst du {r.Cost} × {ItemRegistry.Get(material).Name}{(Workpieces.IsCarving(w.Kind) && r.Cost > 1 ? " aus einer Holzart" : "")}."));
                    return;
                }
                SendInventory(s);
                w.Begin(r);
                BroadcastWork(at, w);
                return;
            }
            case WorkActionKind.Remove:
            case WorkActionKind.Add:
            {
                bool add = m.Action == WorkActionKind.Add;
                if (!Workpieces.IsClay(w.Kind)) result = w.Apply(add, m.A, m.B, m.C, m.D);
                else if (StrokeClay(s, w, new(add, m.A, m.B, m.C, m.D)) is { } stroke) result = stroke;
                else
                {
                    s.Conn.Send(WorkMsg(at, w));
                    return;
                }
                break;
            }
            case WorkActionKind.CopyLayer:
            {
                if (m.C == 0 && w.CurrentLayer() == 0 && Workpieces.IsClay(w.Kind) && w.Recipe >= 0) SmithHint(s, "Darunter liegt noch keine Schicht.");
                if (w.CountToCopy(m.C) is > 0 and var need && !TakeClayVoxels(s, w, need))
                {
                    s.Conn.Send(WorkMsg(at, w));
                    return;
                }
                int before = w.FilledCount;
                result = w.CopyLayerBelow(m.C, w.ClayVoxels);
                w.ClayVoxels -= w.FilledCount - before;
                break;
            }
            case WorkActionKind.Auto:
            {
                bool clay = Workpieces.IsClay(w.Kind);
                if (w.Recipe < 0 || !clay && !Workpieces.IsKnapping(w.Kind) || !AutoBeat(s, clay ? AutoWork.ClaySeconds : AutoWork.KnapSeconds)) return;
                if (!clay) result = AutoWork.NextChip(w) is var (x, y) ? w.Apply(add: false, x, y, 0, 1) : WorkResult.Nothing;
                else if (AutoWork.NextStroke(w) is not { } next) result = WorkResult.Nothing;
                else if (StrokeClay(s, w, next) is { } stroke) result = stroke;
                else return; // kein Ton mehr in der Hand
                break;
            }
            default:
                return;
        }

        // Ton formt sich weich, Holz knackt leise unter dem Messer, Stein und Feuerstein klingen hart
        if (result != WorkResult.Nothing && carving)
        {
            EmitSound(Sound.Whittle, at.Center);
            int fallen = w.Chips / Workpieces.ChipsPerWear;
            w.Chips += System.Math.Max(0, whole - w.FilledCount);
            if (w.Chips / Workpieces.ChipsPerWear > fallen) WearSelected(s);
        }
        else if (result != WorkResult.Nothing)
            EmitSound(Workpieces.IsClay(w.Kind) ? Sound.ClayPat : result == WorkResult.Done ? Sound.KnapDone : Sound.Knap, at.Center);

        switch (result)
        {
            case WorkResult.Done:
            {
                var output = Clays.Formed(Content.GlazeIds.ByClay(Workpieces.WithWood(w.Template!.Output, w.Kind), w.Kind), w.Kind); // rote Fliesen und Gefäße aus rotem Ton
                // Ton, der schon aus der Hand war und übrig ist (etwa weggenommene Würfel), kommt in ganzen Klumpen zurück
                int spare = Workpieces.IsClay(w.Kind) ? w.ClayVoxels / Workpieces.VoxelsPerClay : 0;
                RemoveWork(at);
                CountMade(s, output); // GameServer.Record.cs
                GiveOrDrop(s, output, at.Center, send: false);
                if (spare > 0) GiveOrDrop(s, new ItemStack(Workpieces.Material(w.Kind), spare), at.Center, send: false);
                SendInventory(s);
                break;
            }
            case WorkResult.Changed:
                BroadcastWork(at, w);
                break;
            case WorkResult.Nothing:
                s.Conn.Send(WorkMsg(at, w)); // falls der Spieler etwas anderes erwartet hat
                break;
        }
    }

    /// <summary>Den Stoff für eine Vorlage aus dem Gepäck nehmen, beim Schnitzen nur Stücke derselben Holzart; falsch (und nichts fehlt), wenn es nicht reicht.</summary>
    private static bool TakeWorkStuff(PlayerSession s, WorkKind kind, ushort material, int count)
    {
        bool Suits(ItemStack x) => !x.IsEmpty && x.Id == material && (!Workpieces.IsCarving(kind) || GunWood.Of(x) == Workpieces.WoodOf(kind));
        var slots = Enumerable.Range(0, s.Inventory.Size).Where(i => Suits(s.Inventory[i])).ToList();
        if (slots.Sum(i => s.Inventory[i].Count) < count) return false;
        foreach (int i in slots) count -= s.Inventory.Take(i, System.Math.Min(count, s.Inventory[i].Count)).Count;
        return true;
    }

    /// <summary>
    /// Ein Pinselstrich am Ton. Er kostet nur, was er setzt: Reicht der Ton in der Hand nicht für alles, bleibt der Rest offen. Null, wenn gar keiner da ist.
    /// </summary>
    private WorkResult? StrokeClay(PlayerSession s, Workpiece w, ClayStroke stroke)
    {
        if (stroke.Add && w.CountToSet(stroke.X, stroke.Y, stroke.Layer, stroke.Brush) is > 0 and var need && !TakeClayVoxels(s, w, need)) return null;
        int before = w.FilledCount;
        var result = w.Apply(stroke.Add, stroke.X, stroke.Y, stroke.Layer, stroke.Brush, w.ClayVoxels);
        w.ClayVoxels -= w.FilledCount - before;
        return result;
    }

    /// <summary>Klopfen, Formen und Schmieden von selbst: Ist der nächste Schlag dieses Spielers fällig? Zu frühe zählen nicht.</summary>
    private bool AutoBeat(PlayerSession s, double seconds) => AutoWork.Beat(ref s.AutoWorkAt, (double)_tickCount / TicksPerSecond, seconds);

    /// <summary>
    /// Ton aus der Hand nehmen, bis mindestens <paramref name="need"/> Würfel bereitliegen (oder kein Ton mehr in der Hand ist).
    /// Falsch, wenn gar kein Würfel mehr übrig ist; das sagt der Server einmal, solange die Taste gehalten bleibt.
    /// </summary>
    private bool TakeClayVoxels(PlayerSession s, Workpiece w, int need)
    {
        bool took = false;
        ushort material = Workpieces.Material(w.Kind);
        while (w.ClayVoxels < need && s.Inventory.SelectedStack.Id == material)
        {
            s.Inventory.Take(s.Inventory.Selected, 1);
            w.ClayVoxels += Workpieces.VoxelsPerClay;
            took = true;
        }
        if (took) SendInventory(s);
        if (w.ClayVoxels > 0) return true;
        double now = (double)_tickCount / TicksPerSecond;
        if (now - s.NoClayAt > 1) s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Kein {ItemRegistry.Get(material).Name} mehr in der Hand."));
        s.NoClayAt = now;
        return false;
    }

    /// <summary>Beim Beitreten: alle Werkstücke am Boden.</summary>
    private void SendWorkpieces(PlayerSession s)
    {
        foreach (var (pos, w) in _workpieces) s.Conn.Send(WorkMsg(pos, w));
    }

    private void LoadWorkpieces(WorldStorage storage)
    {
        foreach (var p in storage.LoadWorkpieces().Pieces)
        {
            var kind = (WorkKind)p.Kind;
            if (!Workpieces.IsKnapping(kind) && !Workpieces.IsClay(kind)) continue;
            var w = Workpiece.Unpack(kind, p.Recipe, p.Cells);
            if (p.Recipe >= 0 && (w.Template is not { } shape || !Workpieces.Fits(shape, kind))) continue;
            // Hat sich die Vorlage seither geändert, fehlt einem angefangenen Stein vielleicht etwas, das jetzt zur Form gehört, und er würde nie
            // fertig: Es ist wieder da
            if (Workpieces.IsKnapping(kind) && w.Template is { } form)
                for (int i = 0; i < w.Cells.Length; i++) w.Cells[i] |= form.Cells[i];
            // Vor Vintage-Treue 1 war der Ton beim Wählen schon bezahlt: der noch nicht gesetzte Teil liegt bereit. Solchen Ständen
            // fehlt das Feld ganz; eine gespeicherte 0 heißt, dass noch nichts bezahlt ist
            w.ClayVoxels = p.ClayVoxels ?? (Workpieces.Base(kind) == WorkKind.Clay && w.Template is { } r && w.FilledCount == 0 ? r.Cost * Workpieces.VoxelsPerClay : 0);
            // Hat die Vorlage inzwischen mehr oder weniger Schichten, passt das Angefangene nicht mehr zu ihr: Es beginnt leer, und der gesetzte Ton liegt
            // zum Setzen bereit
            if (Workpieces.IsClay(kind) && w.Template is { } now && p.Cells.Length != w.Pack().Length)
            {
                int paid = w.ClayVoxels + p.Cells.Sum(b => BitOperations.PopCount(b));
                w.Begin(now);
                w.ClayVoxels = paid;
            }
            _workpieces[new BlockPos(p.X, p.Y, p.Z)] = w;
        }
    }

    private SavedWorkpieces SaveWorkpieces() => new()
    {
        Pieces = _workpieces.Select(kv => new SavedWorkpieces.Piece
        {
            X = kv.Key.X, Y = kv.Key.Y, Z = kv.Key.Z, Kind = (int)kv.Value.Kind, Recipe = kv.Value.Recipe, Cells = kv.Value.Pack(),
            ClayVoxels = kv.Value.ClayVoxels,
        }).ToList(),
    };

    /// <summary>Für Tests und den Probelauf: Stand des Werkstücks an der Stelle (Kopie), oder null.</summary>
    public Workpiece? WorkpieceAt(BlockPos pos)
    {
        Workpiece? result = null;
        RunOnTick(() =>
        {
            if (!_workpieces.TryGetValue(pos, out var w)) return;
            result = Workpiece.Unpack(w.Kind, w.Recipe, w.Pack());
            result.ClayVoxels = w.ClayVoxels;
        });
        return result;
    }

    /// <summary>Für Tests: wie viele Werkstücke am Boden liegen.</summary>
    public int WorkpieceCount
    {
        get
        {
            int n = 0;
            RunOnTick(() => n = _workpieces.Count);
            return n;
        }
    }

    /// <summary>
    /// Auswaschen durch Halten: beim Drücken merkt sich der Server die Zeit, beim Fertigmelden prüft er Haltezeit, gefüllte Pfanne
    /// und Wasser an den Füßen. Ein Durchgang kostet Sättigung und gibt höchstens einen Fund (<see cref="Panning.Roll(Random, ReadOnlySpan{byte})"/>),
    /// je nachdem, wo der Sand herkam; nach <see cref="Panning.Passes"/> Durchgängen ist die Pfanne leer, am Boden liegen die schweren Körner.
    /// </summary>
    private void HandlePan(PlayerSession s, bool finish)
    {
        if (s.Dead) return;
        var held = s.Inventory.SelectedStack;
        if (!Panning.IsFilled(held.Id)) return;
        var feet = s.Position.ToBlockPos();
        if (!Panning.InWater(_world.GetBlock(feet), _world.GetBlock(feet.Offset(0, -1, 0))))
        {
            if (!finish) s.Conn.Send(new ChatMsg(ChatKind.Reply, "Zum Auswaschen musst du im Wasser stehen."));
            s.PanStart = null;
            return;
        }
        double now = (double)_tickCount / TicksPerSecond;
        if (!finish)
        {
            s.PanStart = now;
            return;
        }
        if (s.PanStart is not { } since || now - since < Panning.Seconds - 0.3) return;
        s.PanStart = null;

        bool bones = held.Id == ItemIds.WashPanBones; // Knochenerde verrät nichts über Erze
        var origin = bones ? null : Panning.OriginOf(held, feet.X, feet.Z);
        byte[] levels = origin is var (x, z) ? PanTracesAt(x, z) : [];
        var found = bones ? Panning.RollFrom(_rng, Panning.Bones) : Panning.Roll(_rng, levels);
        int done = held.Data + 1;
        s.Inventory.SetSlot(s.Inventory.Selected, done < Panning.Passes ? held with { Data = done } : new ItemStack(ItemIds.WashPan, 1, 0, Panning.Grains(levels)));
        if (done >= Panning.Passes && origin is var (sx, sz)) RecordSample(s, _lastSample[s.Id] = new OreSample(SampleSource.Pan, sx, sz, Panning.Sample(levels)));
        s.Vitals.Satiety = System.Math.Max(0, s.Vitals.Satiety - Panning.SatietyPerPass);
        if (!found.IsEmpty) GiveOrDrop(s, found, s.Position + new Vec3d(0, 1, 0), send: false);
        // Selten liegt eine alte Münze im Sand (Händler, Content/Trade); ein eigener Wurf, damit die Funde der Pfanne bleiben, wie sie waren
        bool coin = Gen.Hashing.Unit(Generator.Seed ^ 0xC01F, s.Id, (int)_tickCount, feet.X) < Content.Trade.TradeRules.PanCoinChance;
        if (coin) GiveOrDrop(s, new ItemStack(Content.Trade.TradeIds.Coin, 1), s.Position + new Vec3d(0, 1, 0), send: false);
        SendInventory(s);
        if (found.IsEmpty && !coin) s.Conn.Send(new ChatMsg(ChatKind.Reply, "Nichts gefunden."));
    }

    /// <summary>Für Tests: Der laufende Durchgang gilt als lange genug gehalten. Falsch, solange der Server vom Drücken noch nichts weiß.</summary>
    public bool FinishPanTimeForTest(string name)
    {
        bool started = false;
        RunOnTick(() =>
        {
            if (_players.Values.FirstOrDefault(p => p.Name == name) is not { PanStart: not null } s) return;
            s.PanStart -= Panning.Seconds;
            started = true;
        });
        return started;
    }

    /// <summary>Der Weltgenerator (für Tests und den Probelauf: Flüsse, Lagerstätten suchen).</summary>
    public Gen.TerrainGenerator Generator => _world.Generator;
}
