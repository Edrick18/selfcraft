using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Spielmodi wie in Vintage Story (Paket Modes): /gamemode, Fliegen, kein Schaden, kein Hunger, sofort abbauen und Setzen ohne Verbrauch.
// Zuschauen: durch alles fliegen, nichts anfassen, für die anderen unsichtbar.
// Das Gepäck ist in allen Modi dasselbe; nur Leben, Sättigung und Wirkungen des Überlebens bleiben liegen und kommen beim Zurückschalten wieder.
public sealed partial class GameServer
{
    private sealed class ModeState
    {
        public GameMode Current = GameMode.Survival;
        public bool Creative => Current == GameMode.Creative;
        public bool Spectator => Current == GameMode.Spectator;
        public FlyMode Fly;
        public float Speed = 1;

        /// <summary>Im Kreativ- und Zuschauermodus: Leben, Sättigung und Wirkungen des Überlebens, wie sie zurückkommen (so werden sie auch gespeichert).</summary>
        public PlayerData? Survival;

        /// <summary>Eben zurückgeschaltet, vielleicht in der Luft: Bis zur Landung tut kein Sturz weh.</summary>
        public bool Soft;
    }

    private static bool Creative(PlayerSession s) => s.Mode.Creative;

    private static bool Spectating(PlayerSession s) => s.Mode.Spectator;

    /// <summary>Kreativ oder Zuschauen: nichts tut ihm weh, er hungert und friert nicht, und nichts nutzt sich ab.</summary>
    private static bool Untouchable(PlayerSession s) => s.Mode.Current != GameMode.Survival;

    /// <summary>Tiere und Monster sehen ihn nicht: Er ist tot, im Kreativmodus oder schaut nur zu.</summary>
    private static bool Unseen(PlayerSession s) => s.Dead || Untouchable(s);

    // ---------------- Befehl ----------------

    private static GameMode? ParseMode(string word) => word.ToLowerInvariant() switch
    {
        "kreativ" or "creative" or "c" or "2" => GameMode.Creative,
        "zuschauen" or "zuschauer" or "spectator" or "3" => GameMode.Spectator,
        "überleben" or "ueberleben" or "survival" or "s" or "1" => GameMode.Survival,
        _ => null,
    };

    /// <summary>/gamemode [Modus] [Spieler], auch andersherum. Nur Weltbesitzer und Berechtigte schalten um; ohne Modus sagt es, welcher gilt.</summary>
    private string ModeCommand(PlayerSession? sender, bool admin, string[] parts)
    {
        const string usage = "So geht es: /gamemode kreativ|überleben|zuschauen [Spieler]";
        GameMode? wanted = null;
        string? name = null;
        foreach (var word in parts.Skip(1))
        {
            if (wanted is null && ParseMode(word) is { } mode) wanted = mode;
            else if (name is null) name = word;
            else return usage;
        }
        var target = name is null ? sender : FindPlayer(name);
        if (target is null) return name is null ? "Wem? An der Konsole so: gamemode kreativ <Spieler>" : wanted is null ? usage : $"{name} ist nicht da.";
        if (wanted is not { } now)
        {
            if (target != sender && !admin) return "Dazu fehlen dir die Rechte.";
            if (target == sender) return Own(target.Mode.Current);
            return target.Mode.Current switch
            {
                GameMode.Creative => $"{target.Name} ist im Kreativmodus.",
                GameMode.Spectator => $"{target.Name} ist im Zuschauermodus.",
                _ => $"{target.Name} ist im Überlebensmodus.",
            };
        }
        if (!admin) return "Dazu fehlen dir die Rechte.";
        if (target.Dead) return $"{target.Name} ist tot.";
        SetMode(target, now);
        Write($"{target.Name}: Spielmodus {now}.");
        if (target == sender) return Own(now);
        target.Conn.Send(new ChatMsg(ChatKind.Reply, Own(now)));
        return now switch
        {
            GameMode.Creative => $"{target.Name} ist jetzt im Kreativmodus.",
            GameMode.Spectator => $"{target.Name} ist jetzt im Zuschauermodus.",
            _ => $"{target.Name} ist jetzt im Überlebensmodus.",
        };

        static string Own(GameMode mode) => mode switch
        {
            GameMode.Creative => "Spielmodus: Kreativ.",
            GameMode.Spectator => "Spielmodus: Zuschauen.",
            _ => "Spielmodus: Überleben.",
        };
    }

    // ---------------- Umschalten ----------------

    /// <summary>Den Modus wechseln, in jede Richtung: Das Überleben merkt sich seine Werte, Zuschauer stehen auf, steigen aus und verschwinden.</summary>
    private void SetMode(PlayerSession s, GameMode now)
    {
        var before = s.Mode.Current;
        if (before == now) return;
        if (now == GameMode.Spectator) Unseat(s);
        PrepareSwitch(s);
        if (before == GameMode.Survival) s.Mode.Survival = PlayerData.From(s.Position, s.Yaw, s.Pitch, s.Inventory, s.Vitals); // davon zählen nur die Werte
        s.Mode.Current = now;
        s.Vitals.Respawn(); // alles Vorübergehende weg: Gift, Rausch, Nässe, Atemnot; was er dort geschluckt hat, zählt nicht
        if (now == GameMode.Survival)
        {
            s.Mode.Survival?.ApplyVitals(s.Vitals);
            s.Mode.Survival = null;
        }
        else s.Vitals.Satiety = Vitals.MaxSatiety;
        s.Mode.Fly = now == GameMode.Spectator ? FlyMode.NoClip : now == GameMode.Creative && before == GameMode.Spectator ? FlyMode.Fly : FlyMode.Off;
        s.FallStartY = null;
        s.Mode.Soft = now == GameMode.Survival;
        if (now == GameMode.Survival || before == GameMode.Spectator) LiftOut(s);
        Tell(s);
        if (now == GameMode.Spectator || before == GameMode.Spectator) TellHidden(s);
    }

    /// <summary>Aus Bett, Stuhl, Boot, Lore und Sattel.</summary>
    private void Unseat(PlayerSession s)
    {
        if (s.SleepPos is not null) WakePlayer(s, null);
        if (s.FloorSeat is not null) LeaveFloor(s);
        QuitSeat(s);
    }

    private void TellHidden(PlayerSession s)
    {
        foreach (var other in _players.Values)
            if (other.Id != s.Id) other.Conn.Send(new HiddenMsg(s.Id, Spectating(s)));
    }

    /// <summary>Beim Beitreten: Wer schon zuschaut, ist auch für den Neuen unsichtbar, und wer neu ist, beginnt im Modus der Welt.</summary>
    internal void ModesJoined(int player)
    {
        if (PlayerById(player) is not { } s) return;
        foreach (var other in _players.Values)
            if (other.Id != s.Id && Spectating(other)) s.Conn.Send(new HiddenMsg(other.Id, true));
        if (_info.Settings.DefaultMode == GameMode.Creative && _world.Storage.LoadPlayer(s.Name) is null) SetMode(s, GameMode.Creative);
    }

    // ---------------- Was ein Zuschauer darf ----------------

    /// <summary>Er sieht sich um, redet, markiert die Karte und lenkt seinen Flug; alles andere fasst die Welt an.</summary>
    private static bool SpectatorMay(IMessage msg) => msg is MoveMsg or ChatSendMsg or ViewDistanceMsg or FarWishMsg or ClimateMapWishMsg
        or CloseInventoryMsg or CloseSideMsg or ComfortSettingsMsg or QuickMarkMsg or EditMarkMsg or SelectSlotMsg or FlyMsg
        or PongMsg or PlayerListAskMsg or ShareMarkMsg or AnswerMarkMsg or EditGroupMarkMsg // zusammen spielen: anschauen und antworten darf auch er
        or Content.IdentityAnswerMsg or Content.ProtectAskMsg; // der Ausweis bindet den Namen auch beim Zuschauer, Ansehen ändert nichts (Content/Protection)

    /// <summary>Nichts geschieht; das Spiel bekommt, was wirklich dasteht.</summary>
    private void RefuseSpectator(PlayerSession s, IMessage msg)
    {
        if (msg is BreakBlockMsg b) s.Conn.Send(new BlockChangedMsg(b.Pos, _world.GetBlock(b.Pos)));
        else if (msg is PlaceBlockMsg p) s.Conn.Send(new BlockChangedMsg(p.Pos, _world.GetBlock(p.Pos)));
        SendInventory(s);
    }

    /// <summary>Nach dem Wechsel dem Spiel den neuen Stand.</summary>
    private void Tell(PlayerSession s)
    {
        SendMode(s);
        SendInventory(s);
        SendStats(s);
    }

    /// <summary>Alles Angefangene zu Ende: Angel ein, Raster und Mauszeiger zurück, Fenster zu.</summary>
    private void PrepareSwitch(PlayerSession s)
    {
        StopAngling(s);
        HandleCloseInventory(s);
        s.Broken = null;
    }

    /// <summary>Was nicht im Inventar steht und doch dazugehört: Rüstung, Raster und Mauszeiger, Nebenhand.</summary>
    private void Carried(PlayerData data, PlayerSession s)
    {
        data.Armor = s.Armor.Select((a, i) => (a, i)).Where(x => !x.a.IsEmpty)
            .Select(x => new PlayerData.SlotData { Slot = x.i, Id = x.a.Id, Count = 1, Data = x.a.Data, Extra = x.a.Extra, Hue = x.a.Hue }).ToList();
        data.Loose = [.. s.Grid.Append(s.Cursor).Where(x => !x.IsEmpty).Select(x => PlayerData.SlotData.From(0, x, _bags))];
        data.OffHand = s.OffHand.IsEmpty ? null : new PlayerData.SlotData { Id = s.OffHand.Id, Count = s.OffHand.Count, Data = s.OffHand.Data, Extra = s.OffHand.Extra, Hue = s.OffHand.Hue };
    }

    /// <summary>Wer nach dem Fliegen durch Blöcke im Stein steckt, kommt nach oben ins Freie.</summary>
    private void LiftOut(PlayerSession s)
    {
        var up = PlayerBody.FreeAbove(_world, s.Position);
        if (up == s.Position) return;
        s.Position = s.LastTickPosition = up;
        s.Conn.Send(new TeleportMsg(up));
        foreach (var other in _players.Values)
            if (other.Id != s.Id) other.Conn.Send(new PlayerMovedMsg(s.Id, up, s.Yaw, s.Pitch));
    }

    /// <summary>Wahr, wenn ein Sturz gerade nicht zählt: im Kreativ- und Zuschauermodus und nach dem Zurückschalten bis zur Landung.</summary>
    private bool NoFall(PlayerSession s)
    {
        if (!Untouchable(s) && !s.Mode.Soft) return false;
        s.FallStartY = null;
        if (s.Mode.Soft && (PlayerBody.Collides(_world, s.Position with { Y = s.Position.Y - 0.06 }) || PlayerBody.InLiquid(_world, s.Position))) s.Mode.Soft = false;
        return true;
    }

    // ---------------- Nachrichten ----------------

    private void SendMode(PlayerSession s) => s.Conn.Send(new ModeMsg(s.Mode.Current, s.Mode.Fly, s.Mode.Speed));

    internal void ReceiveModes(int player, ContentMsg msg)
    {
        if (PlayerById(player) is not { } s || s.Dead) return;
        if (msg is FlyMsg f)
        {
            if (!Untouchable(s)) { SendMode(s); return; } // fliegen darf nur, wer kreativ ist oder zuschaut
            var fly = Spectating(s) && f.Fly == FlyMode.Off ? FlyMode.Fly : f.Fly; // ein Zuschauer fällt nie
            (s.Mode.Fly, s.Mode.Speed) = (fly, Flying.Clamp(f.Speed));
        }
        else if (msg is CreativeMsg c) HandleCreative(s, c);
        else ReceiveBuild(s, msg); // Build/
    }

    /// <summary>Das Kreativinventar. Was man hält und nicht dazupasst, verschwindet dort; eine volle Tasche bleibt.</summary>
    private void HandleCreative(PlayerSession s, CreativeMsg c)
    {
        if (!Creative(s)) { SendInventory(s); return; }
        if (c.Act == CreativeAct.Trash) Trash(s);
        else if (CreativeItems.Offers(c.Item))
        {
            var stack = CreativeItems.Stack(c.Item, c.Act == CreativeAct.One ? 1 : int.MaxValue);
            var held = s.Cursor;
            if (c.Act == CreativeAct.Stow) s.Inventory.Add(stack);
            else if (held.IsEmpty) s.Cursor = stack;
            else if (held.Id == stack.Id && held.Data == stack.Data && held.Extra == stack.Extra && held.Hue == stack.Hue)
                s.Cursor = held.WithCount(System.Math.Min(held.Count + stack.Count, System.Math.Max(held.Count, ItemRegistry.MaxStack(held.Id))));
            else Trash(s);
        }
        SendInventory(s);
    }

    private void Trash(PlayerSession s)
    {
        if (Bags.IsFilled(s.Cursor)) return; // ein Klick soll nicht eine ganze Tasche voll kosten
        _bags.Forget(s.Cursor);
        s.Cursor = ItemStack.Empty;
    }

    /// <summary>Block holen, wenn man keinen hat: Er kommt aus dem Nichts auf den Platz. Was dort liegt, zieht in die Taschen um; ohne Raum bleibt es.</summary>
    private void GivePicked(PlayerSession s, PickBlockMsg m)
    {
        foreach (ushort id in PickBlock.Items(BigGates.Seen(_world, m.Pos, _world.GetBlock(m.Pos))))
        {
            if (!CreativeItems.Offers(id)) continue;
            var there = s.Inventory[m.Slot];
            int left = there.IsEmpty ? 0 : s.Inventory.Add(there, Inventory.FirstContent, s.Inventory.Size);
            s.Inventory.SetSlot(m.Slot, left > 0 ? there.WithCount(left) : CreativeItems.Stack(id, 1));
            if (left > 0) Reply(s, "Kein Platz im Gepäck.");
            return;
        }
    }

    // ---------------- Bauen und Abbauen ----------------

    /// <summary>
    /// Kostet das im Kreativmodus nichts? Schlichte Blöcke setzen und säen. Was Inhalt, Zustand oder Abnutzung trägt, zieht wie im Überleben in die
    /// Welt, sonst gäbe es den Inhalt zweimal; alles andere (Einlegen, Anziehen, Füttern, Gießen, Schießen …) geht ohnehin wie im Überleben.
    /// </summary>
    private static bool FreeToUse(PlayerSession s, IMessage msg) => msg switch
    {
        PlaceBlockMsg p => p.Slot < s.Inventory.Size && !s.Inventory.IsBagSlot(p.Slot) && s.Inventory[p.Slot] is { IsEmpty: false, Data: 0, Extra: 0 } held
                           && ItemRegistry.IsBlockId(held.Id) && !Bags.Is(held.Id),
        UseBlockMsg => s.Inventory.SelectedStack is { IsEmpty: false } seed && (Farming.PlantedBy(seed.Id) is not null || TreeSeeds.IsSeed(seed.Id)),
        _ => false,
    };

    /// <summary>Setzen oder Säen ohne Verbrauch. Liegt das Stück danach in einem Behälter oder am Boden (ein Haufen), ist es nur umgezogen und bleibt dort.</summary>
    private void UseFree(PlayerSession s, IMessage msg)
    {
        int slot = msg is PlaceBlockMsg p ? p.Slot : s.Inventory.Selected;
        var held = s.Inventory[slot];
        BlockPos? field = msg is UseBlockMsg u ? u.Pos.Offset(0, 1, 0) : null; // gesät ist nur, wenn darüber jetzt etwas anderes steht
        ushort above = field is { } f ? _world.GetBlock(f) : BlockIds.Air;
        int had = CarriedOf(s, held.Id);
        long lying = LyingAround(held.Id);
        Handle(s, msg);
        var now = s.Inventory[slot];
        if (CarriedOf(s, held.Id) >= had || LyingAround(held.Id) > lying || !now.IsEmpty && now.Id != held.Id) return;
        if (field is { } sown && _world.GetBlock(sown) == above) return;
        s.Inventory.SetSlot(slot, held);
        SendInventory(s);
    }

    /// <summary>So viele Stück liegen irgendwo in der Welt: in Behältern aller Art, in Laderäumen und lose.</summary>
    private long LyingAround(ushort id)
    {
        long count = 0;
        void Add(ItemStack x) { if (!x.IsEmpty && x.Id == id) count += x.Count; }
        foreach (var c in _containers.Values)
            foreach (var x in c.Slots) Add(x);
        foreach (var e in WithCargo())
        {
            if (e.Removed) continue;
            if (e.Kind == Entities.EntityKind.Item) Add(e.Item);
            if (e.Loot is { } loot)
                foreach (var x in loot.Slots) Add(x);
        }
        return count;
    }

    /// <summary>Abbauen im Kreativmodus: sofort, ohne Fund und ohne Verschleiß. Was in Behältern lag, fällt trotzdem heraus.</summary>
    private void BreakCreative(PlayerSession s, BlockPos pos, ushort current)
    {
        EmitSound(Sounds.Broken(current, null), pos.Center);
        if (StorageParts.Is(current)) // erst das Teil, die Leitung bleibt
        {
            DropContainerContents(pos);
            _world.SetByPlayer(pos, BlockIds.StoragePipe);
            BroadcastBlock(pos, BlockIds.StoragePipe);
            return;
        }
        if (Charring.IsCoal(current))
        {
            SetPlain(pos, BlockIds.Air);
            DropUnsupportedAbove(pos);
            return;
        }
        ushort left = LeftBehind(pos, current);
        _world.SetByPlayer(pos, left);
        BroadcastBlock(pos, left);
        DropContainerContents(pos);
        DropRuinChestLoot(pos, current);
        RemoveDoorPartner(pos, current);
        RemovePole(pos, current);
        ModernRemoved(pos, current);
        RemoveLampPartner(pos, current);
        if (Sleeping.Is(current)) BedRemoved(pos, current);
        if (left == BlockIds.Construct) return;
        if (Trees.IsAnyLog(current))
        {
            QueueLeafDecay(pos);
            DropHives(pos);
        }
        if (current == BlockIds.Vine) DropVinesBelow(pos);
        DropStanding(pos, current);
    }

    // ---------------- Spielstand ----------------

    internal JsonNode? SaveModes(int player)
    {
        if (PlayerById(player) is not { } s) return null;
        var m = s.Mode;
        if (m.Current == GameMode.Survival && !m.Soft && m.Speed == 1) return null;
        return new JsonObject { ["creative"] = m.Creative, ["spectator"] = m.Spectator, ["fly"] = (int)m.Fly, ["speed"] = m.Speed, ["soft"] = m.Soft };
    }

    /// <summary>Beim Beitreten: Gepäck und Werte sind schon geladen; wer kreativ oder als Zuschauer gegangen ist, ist es wieder.</summary>
    internal void LoadModes(int player, JsonElement data)
    {
        if (PlayerById(player) is not { } s || data.ValueKind != JsonValueKind.Object) return;
        var m = s.Mode;
        m.Speed = data.TryGetProperty("speed", out var speed) && speed.ValueKind == JsonValueKind.Number ? Flying.Clamp(speed.GetSingle()) : 1;
        m.Soft = data.TryGetProperty("soft", out var soft) && soft.ValueKind == JsonValueKind.True; // in der Luft gegangen: die Landung bleibt weich
        var want = data.TryGetProperty("spectator", out var spectator) && spectator.ValueKind == JsonValueKind.True ? GameMode.Spectator
            : data.TryGetProperty("creative", out var creative) && creative.ValueKind == JsonValueKind.True ? GameMode.Creative : GameMode.Survival;
        if (want == GameMode.Survival) return;
        var fly = data.TryGetProperty("fly", out var f) && f.ValueKind == JsonValueKind.Number && Flying.Is((FlyMode)f.GetInt32()) ? (FlyMode)f.GetInt32() : FlyMode.Off;
        SetMode(s, want);
        s.Mode.Fly = want == GameMode.Spectator && fly == FlyMode.Off ? FlyMode.NoClip : fly;
        SendMode(s);
    }

    /// <summary>Im Kreativ- und Zuschauermodus stehen im Spielerstand die Werte des Überlebens, das Gepäck so, wie es gerade ist.</summary>
    private static void KeepSurvival(PlayerSession s, PlayerData data)
    {
        if (s.Mode.Survival is not { } own) return;
        data.Washed = own.Washed > 0 ? own.Washed : null;
        (data.Health, data.Satiety, data.Nutrients, data.BodyTemperature, data.Drunk, data.Refreshed) = (own.Health, own.Satiety, own.Nutrients, own.BodyTemperature, own.Drunk, own.Refreshed);
        (data.RegenPool, data.RegenSeconds, data.PoisonPool, data.PoisonSeconds, data.Wetness, data.WetDay) = (own.RegenPool, own.RegenSeconds, own.PoisonPool, own.PoisonSeconds, own.Wetness, own.WetDay);
    }
}
