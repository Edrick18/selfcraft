using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Umbau Schritt 3: Schmieden mit Würfeln am Amboss. Glühendes Metall legt man mit Rechtsklick auf den Amboss, wählt eine Vorlage und
/// formt das Stück seit dem Amboss-Umbau, Teil C, direkt in der Welt mit dem Hammer (Linksklick auf einen Würfel). Der Stand jedes angefangenen Stücks liegt hier (Kennung im Gegenstand), damit man
/// es vom Amboss nehmen, in der Esse wieder erhitzen und weiterschmieden kann.
/// </summary>
public sealed partial class GameServer
{
    private readonly Dictionary<int, SmithPiece> _smithPieces = new();
    private int _nextSmithPiece = 1;

    /// <summary>
    /// Rechtsklick auf den Amboss (Amboss-Umbau, Teil C). Leer: glühendes Metall auflegen; ohne Vorlage öffnet sich die kleine
    /// Vorlagenwahl. Liegt etwas darauf: mit dem Hammer drehen (geduckt andersherum), mit einem glühenden Barren desselben Metalls nachlegen, mit leerer Hand
    /// herunternehmen (ohne Vorlage: die Wahl öffnen). Fertiges, das zu heiß zum Anfassen liegen blieb, nimmt jeder Klick. Wahr, wenn der Klick
    /// damit erledigt ist.
    /// </summary>
    private bool UseAnvil(PlayerSession s, BlockPos pos, ushort block, bool sneak = false)
    {
        if (!Anvils.Is(block) || ContainerAt(pos) is not { } c) return false;
        var above = pos.Center + new Vec3d(0, 0.6, 0);
        // Alte Spielstände: Fertiges aus dem früheren Ergebnisfeld und übrige Barren zurückgeben
        if (!c.Slots[ContainerRules.AnvilOutputSlot].IsEmpty)
        {
            GiveOrDrop(s, c.Slots[ContainerRules.AnvilOutputSlot], above);
            c.Slots[ContainerRules.AnvilOutputSlot] = ItemStack.Empty;
        }
        var on = c.Slots[ContainerRules.AnvilInputSlot];
        if (on.Count > 1)
        {
            GiveOrDrop(s, on.WithCount(on.Count - 1), above);
            c.Slots[ContainerRules.AnvilInputSlot] = on = on.WithCount(1);
        }
        ref var held = ref Gripped(s);

        if (on.IsEmpty)
        {
            if (!Forging.IsSmithable(held.Id))
            {
                s.Conn.Send(new ChatMsg(ChatKind.Reply, held.Id == ItemIds.StainlessIngot ? "Edelstahl ist für den Amboss zu zäh, er gehört ins Walzwerk."
                    : held.Id == ItemIds.BrassIngot ? "Messing reißt unter dem Hammer, es gehört ins Walzwerk." : "Der Amboss ist leer."));
                return true;
            }
            if (Forging.IsPiece(held.Id) && !_smithPieces.ContainsKey(Forging.PieceId(held)))
            {
                s.Conn.Send(new ChatMsg(ChatKind.Reply, "Mit diesem Schmiedestück lässt sich nichts mehr anfangen."));
                return true;
            }
            // Amboss-Umbau, Teil D: Stufen
            int tier = Anvils.Tier(block);
            if (Forging.SmithMetal(held.Id) is { } metalHeld && !Anvils.CanWork(tier, metalHeld))
            {
                s.Conn.Send(new ChatMsg(ChatKind.Reply,
                    $"Auf dem {Anvils.Name(tier)} lässt sich {Metals.Name(metalHeld)} nicht schmieden, dafür braucht es {Anvils.NeededFor(metalHeld)}."));
                return true;
            }
            c.Slots[ContainerRules.AnvilInputSlot] = on = held.WithCount(1);
            held = held.WithCount(held.Count - 1);
            SendInventory(s);
            if (!Forging.IsPiece(on.Id)) OpenPicker(s, c);
            ShowAnvil(c);
            return true;
        }

        if (!Forging.IsSmithable(on.Id))
        {
            TakeOff(s, c);
            return true;
        }

        var piece = PieceOn(c);
        var hammer = ItemRegistry.Tool(held.Id);
        if (hammer?.Kind == ToolKind.Hammer && !ToolForms.CanForge(hammer))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Am Amboss braucht es einen Hammer aus Metall."));
            return true;
        }
        if (ToolForms.CanForge(hammer))
        {
            if (piece is null) OpenPicker(s, c);
            else
            {
                piece.Rotate(clockwise: sneak); // Vintage Story: gegen den Uhrzeigersinn, geduckt mit ihm
                ShowAnvil(c);
            }
            return true;
        }
        if (piece is not null && Forging.PieceMetal(on.Id) is { } metal && held.Id == Metals.Ingot(metal))
        {
            AddIngot(s, c, piece, s.Inventory.Selected);
            return true;
        }
        if (held.IsEmpty)
        {
            if (piece is null) OpenPicker(s, c);
            else TakeOff(s, c);
            return true;
        }
        s.Conn.Send(new ChatMsg(ChatKind.Reply, "Auf dem Amboss liegt schon etwas."));
        return true;
    }

    /// <summary>Linksklick auf den Amboss ohne Würfel im Blick (ältere Spiele): nur ein Hinweis.</summary>
    private void HandleAnvilHit(PlayerSession s, BlockPos pos)
    {
        if (s.Dead || !InReach(s, pos) || !Anvils.Is(_world.GetBlock(pos))) return;
        SmithHint(s, "Kein Würfel im Visier.");
    }

    private SmithPiece? PieceOn(BlockContainer c)
    {
        var item = c.Slots[ContainerRules.AnvilInputSlot];
        return Forging.IsPiece(item.Id) ? _smithPieces.GetValueOrDefault(Forging.PieceId(item)) : null;
    }

    /// <summary>Die kleine Vorlagenwahl öffnen.</summary>
    private void OpenPicker(PlayerSession s, BlockContainer c)
    {
        CloseContainer(s);
        s.SmithAt = c.Pos;
        SendSmith(s, c);
    }

    private void SendSmith(PlayerSession s, BlockContainer c) =>
        s.Conn.Send(new SmithStateMsg(true, c.Pos, c.Slots[ContainerRules.AnvilInputSlot], -1, []));

    private void CloseSmith(PlayerSession s)
    {
        if (s.SmithAt is null) return;
        s.SmithAt = null;
        s.Conn.Send(new SmithStateMsg(false, default, ItemStack.Empty, -1, []));
    }

    private void CloseSmithAt(BlockPos pos)
    {
        foreach (var s in _players.Values.Where(p => p.SmithAt == pos).ToList()) CloseSmith(s);
    }

    /// <summary>Hinweis im Chat, aber höchstens alle zwei Sekunden (beim schnellen Klicken kommen viele Schläge).</summary>
    private void SmithHint(PlayerSession s, string text)
    {
        double now = (double)_tickCount / TicksPerSecond;
        if (now - s.SmithHintAt < 2) return;
        s.SmithHintAt = now;
        s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
    }

    /// <summary>
    /// Fertiges Werkzeug bekommt beim Abnehmen von Amboss und Gussform einen Stock aus dem Gepäck als Stiel. Falsch, wenn keiner da ist:
    /// Dann bleibt das Stück liegen, und das Spiel sagt, was fehlt.
    /// </summary>
    private static bool FitHandle(PlayerSession s, ushort made)
    {
        if (!Forging.NeedsHandle(made) || s.Inventory.TakeOneOf(ItemIds.Stick, out _)) return true;
        s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{ItemRegistry.Get(made).Name}: Für den Stiel fehlt ein Stock. Das Stück bleibt liegen, bis du einen dabeihast."));
        return false;
    }

    private void TakeOff(PlayerSession s, BlockContainer c)
    {
        var item = c.Slots[ContainerRules.AnvilInputSlot];
        if (item.IsEmpty || !FitHandle(s, item.Id)) return;
        c.Slots[ContainerRules.AnvilInputSlot] = ItemStack.Empty;
        Grab(s, item, c.Pos.Center + new Vec3d(0, 0.6, 0));
        CloseSmithAt(c.Pos);
        ShowAnvil(c);
    }

    /// <summary>
    /// Einen glühenden Barren auf das Stück legen: aus Feld <paramref name="slot"/>, sonst den heißesten passenden aus dem Inventar.
    /// <paramref name="calm"/>: Fehlt er, sagt der Server es nur alle zwei Sekunden (beim Schmieden von selbst fragt jeder Schlag danach).
    /// </summary>
    private void AddIngot(PlayerSession s, BlockContainer c, SmithPiece piece, int slot = -1, bool calm = false)
    {
        void Tell(string text)
        {
            if (calm) SmithHint(s, text);
            else s.Conn.Send(new ChatMsg(ChatKind.Reply, text));
        }

        var item = c.Slots[ContainerRules.AnvilInputSlot];
        if (Forging.PieceMetal(item.Id) is not { } metal) return;
        if (piece.Template is { Ingots: 0 })
        {
            Tell("Zu Luppe und Blasenstahl passt kein Barren.");
            return;
        }
        ushort ingot = Metals.Ingot(metal);
        double need = Forging.WorkableFrom(metal);
        if (slot < 0 || s.Inventory[slot].Id != ingot || Heat.Of(s.Inventory[slot]) < need)
        {
            slot = -1;
            for (int i = 0; i < s.Inventory.Size; i++)
                if (s.Inventory[i].Id == ingot && Heat.Of(s.Inventory[i]) >= need && (slot < 0 || Heat.Of(s.Inventory[i]) > Heat.Of(s.Inventory[slot]))) slot = i;
        }
        if (slot < 0)
        {
            Tell($"Dafür brauchst du einen glühenden {ItemRegistry.Get(ingot).Name} (ab {need:0} °C).");
            return;
        }
        var added = s.Inventory[slot];
        if (!piece.AddIngot()) // das Stück behält seine Wärme
        {
            Tell("Auf der Mitte ist kein Platz mehr.");
            return;
        }
        s.Inventory.SetSlot(slot, added.WithCount(added.Count - 1));
        SendInventory(s);
        if (piece.Matches()) Finish(s, c, piece);
        ShowAnvil(c);
    }

    /// <summary>
    /// Ein Schlag „von selbst“: die nächsten Züge des Planers, jeder nutzt den Hammer ab wie ein Schlag von Hand. Fehlt Metall, legt er
    /// statt zu schlagen einen glühenden Barren aus dem Gepäck nach. Falsch, wenn der Hammer nichts getroffen hat.
    /// </summary>
    private bool AutoStrike(PlayerSession s, BlockContainer c, SmithPiece piece)
    {
        bool struck = false;
        for (int i = 0; i < AutoWork.SmithMoves && ToolForms.CanForge(ItemRegistry.Tool(s.Inventory.SelectedStack.Id)); i++)
        {
            if (SmithSolver.Next(piece) is not { } m)
            {
                if (!struck && !piece.Matches()) SmithHint(s, "Zu wenig Metall für diese Vorlage.");
                break;
            }
            if (m.AddIngot)
            {
                if (!struck) AddIngot(s, c, piece, calm: true);
                break;
            }
            if (!piece.Apply(m.Mode, m.X, m.Y, m.Dir, m.Layer)) break;
            struck = true;
            WearSelected(s);
        }
        return struck;
    }

    /// <summary>
    /// Nach einem Schlag oder Barren: Gleicht das Stück der Vorlage, liegt das Fertige da (und der Spieler nimmt es, wenn er kann); ist kein
    /// Metall mehr übrig, ist der Amboss leer.
    /// </summary>
    private void Finish(PlayerSession s, BlockContainer c, SmithPiece piece)
    {
        var item = c.Slots[ContainerRules.AnvilInputSlot];
        if (piece.MetalCount == 0)
        {
            _smithPieces.Remove(Forging.PieceId(item));
            c.Slots[ContainerRules.AnvilInputSlot] = ItemStack.Empty;
            CloseSmithAt(c.Pos);
            return;
        }
        if (!piece.Matches()) return;
        _smithPieces.Remove(Forging.PieceId(item));
        c.Slots[ContainerRules.AnvilInputSlot] = Forging.Finished(piece.Template!, Heat.Of(item));
        if (HasTongs(s) || !Items.Tongs.Burns(c.Slots[ContainerRules.AnvilInputSlot])) TakeOff(s, c); // sonst bleibt es liegen: Niemand hat danach gegriffen
        CloseSmithAt(c.Pos);
    }

    /// <summary>Aus dem Rohstück auf dem Amboss wird ein Schmiedestück mit dieser Vorlage; eine offene Vorlagenwahl schließt sich.</summary>
    private void StartPiece(BlockContainer c, SmithRecipe r)
    {
        int id = _nextSmithPiece++;
        _smithPieces[id] = SmithPiece.Start(r, AnvilSeed(c.Pos));
        c.Slots[ContainerRules.AnvilInputSlot] = new ItemStack(Forging.PieceItem(r.Metal), 1, Forging.PackPiece(id, Heat.Of(c.Slots[ContainerRules.AnvilInputSlot])));
        CloseSmithAt(c.Pos);
    }

    private void HandleSmithAction(PlayerSession s, SmithActionMsg m)
    {
        var pos = m.Pos;
        if (m.Action == SmithActionKind.Close)
        {
            if (s.SmithAt == pos) s.SmithAt = null;
            return;
        }
        if (s.Dead || !InReach(s, pos) || !Anvils.Is(_world.GetBlock(pos)) || ContainerAt(pos) is not { } c)
        {
            if (s.SmithAt == pos) CloseSmith(s);
            return;
        }
        var item = c.Slots[ContainerRules.AnvilInputSlot];
        switch (m.Action)
        {
            case SmithActionKind.TakeOff:
                TakeOff(s, c);
                return;

            case SmithActionKind.Select:
            {
                if (item.IsEmpty || Forging.IsPiece(item.Id) || Forging.Get(m.Recipe) is not { } r || !Forging.For(item.Id).Contains(r)) return;
                StartPiece(c, r);
                c.Setting = TripHammers.Remembers(r, steam: true) ? r.Id + 1 : 0; // für Barren, die Greifer, Band oder Trichter bringen (FeedAnvil)
                ShowAnvil(c);
                return;
            }

            case SmithActionKind.AddIngot:
                if (PieceOn(c) is { } p) AddIngot(s, c, p);
                return;

            case SmithActionKind.Rotate:
                if (PieceOn(c) is not { } turned) return;
                turned.Rotate(clockwise: false);
                ShowAnvil(c);
                return;

            case SmithActionKind.Hammer:
            {
                if (PieceOn(c) is not { } piece || Forging.PieceMetal(item.Id) is not { } metal)
                {
                    SmithHint(s, item.IsEmpty ? "Auf dem Amboss liegt nichts." : "Noch keine Vorlage gewählt.");
                    return;
                }
                var striker = ItemRegistry.Tool(s.Inventory.SelectedStack.Id);
                if (!ToolForms.CanForge(striker))
                {
                    SmithHint(s, "Zum Schmieden brauchst du einen Hammer aus Metall.");
                    return;
                }
                double need = Forging.WorkableFrom(metal);
                bool cold = Heat.Of(item) < need;
                var above = pos.Center + new Vec3d(0, 0.4, 0);
                if (m.Mode != SmithMode.Auto) EmitSound(Sound.AnvilHit, above); // jeder Schlag auf den Amboss klingt
                if (cold)
                {
                    SmithHint(s, $"Zu kalt ({Heat.Of(item):0} °C): {Metals.Name(metal)} erst ab {need:0} °C.");
                    return;
                }
                if (m.Mode == SmithMode.Auto)
                {
                    if (!AutoBeat(s, AutoWork.SmithSeconds) || !AutoStrike(s, c, piece)) return;
                    EmitSound(Sound.AnvilHit, above);
                }
                else
                {
                    int layer = m.Layer < 0 ? piece.Height(m.X, m.Y) - 1 : m.Layer;
                    if (piece.At(m.X, m.Y, layer) == AnvilWork.Empty) return;
                    piece.Apply(m.Mode, m.X, m.Y, m.Dir, layer);
                    WearSelected(s); // jeder Schlag auf einen Würfel kostet, auch wenn er nichts bewegt
                }
                Finish(s, c, piece);
                ShowAnvil(c);
                return;
            }
        }
    }

    /// <summary>Einmal je Sekunde: wer die Vorlagenwahl offen hat, sieht die Temperatur sinken.</summary>
    private void TickSmithViewers()
    {
        foreach (var s in _players.Values)
            if (s.SmithAt is { } pos && ContainerAt(pos) is { Kind: ContainerKind.Anvil } c) SendSmith(s, c);
    }

    // ---------------- Speichern ----------------

    private void LoadSmithing(WorldStorage storage)
    {
        var saved = storage.LoadSmithing();
        _nextSmithPiece = System.Math.Max(1, saved.Next);
        foreach (var p in saved.Pieces)
        {
            if (Forging.Get(p.Recipe) is null) continue;
            // Amboss-Umbau, Teil C: Würfel; ältere Spielstände kennen nur Höhen (alles Metall)
            if (p.Voxels is { Length: AnvilWork.Count / 4 } packed) _smithPieces[p.Id] = new SmithPiece(p.Recipe, AnvilWork.Unpack(packed), p.Turns);
            else if (p.Heights.Length == Forging.Size * Forging.Size) _smithPieces[p.Id] = SmithPiece.FromHeights(p.Recipe, p.Heights);
            else continue;
            _nextSmithPiece = System.Math.Max(_nextSmithPiece, p.Id + 1);
        }
    }

    private SavedSmithing SaveSmithing() => new()
    {
        Next = _nextSmithPiece,
        Pieces = _smithPieces.Select(kv => new SavedSmithing.Piece
        {
            Id = kv.Key, Recipe = kv.Value.Recipe, Heights = kv.Value.Heights, Voxels = AnvilWork.Pack(kv.Value.Voxels), Turns = kv.Value.Turns,
        }).ToList(),
    };

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests und den Probelauf: Stand des Stücks auf dem Amboss (Kopie), oder null.</summary>
    public SmithPiece? SmithPieceAt(BlockPos pos)
    {
        SmithPiece? result = null;
        RunOnTick(() => { if (ContainerAt(pos) is { Kind: ContainerKind.Anvil } c) result = PieceOn(c)?.Copy(); });
        return result;
    }

    /// <summary>Wie viele angefangene Schmiedestücke der Server aufhebt.</summary>
    public int SmithPieceCount
    {
        get
        {
            int n = 0;
            RunOnTick(() => n = _smithPieces.Count);
            return n;
        }
    }
}
