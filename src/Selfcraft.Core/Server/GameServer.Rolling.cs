using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Industrie, Gruppe „Walzwerk“ (<see cref="Rolling"/>): hinstellen und abbauen, beschicken, umstellen, walzen und hinten auswerfen. Kraft und Takt
/// laufen mit den anderen Maschinen (GameServer.Mechanics.cs), der Rest wird aus GameServer.Modern.cs aufgerufen.
/// </summary>
public sealed partial class GameServer
{
    private const int MillIn = ContainerRules.MachineInSlot, MillOut = ContainerRules.MachineOutSlot;

    // ---------------- Hinstellen und Abbauen ----------------

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceRolling(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal)
    {
        if (!Rolling.IsMill(item)) return false;
        var top = pos.Offset(0, 1, 0);
        if (!WorldConstants.IsInsideHeight(top.Y) || !_world.HasChunk(top.Chunk) || !BlockRegistry.Get(_world.GetBlock(top)).Replaceable
            || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, top)))
        {
            refusal = $"Das {BlockRegistry.Get(Rolling.Mill).Name} braucht zwei freie Blöcke übereinander.";
            id = null;
        }
        else id = Rolling.MillFor(_world, pos, look);
        return true;
    }

    /// <summary>Der Block steht; weitere Teile dazusetzen.</summary>
    private void RollingPlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!Rolling.HasShaft(id)) return;
        var top = pos.Offset(0, 1, 0);
        ushort upper = (ushort)(Rolling.MillTop + Modern.FacingOf(id));
        _world.SetByPlayer(top, upper);
        BroadcastBlock(top, upper);
    }

    /// <summary>Eine Hälfte ist weg: Die andere geht mit (ohne eigenen Fund), und was zwischen den Walzen lag, fällt heraus.</summary>
    private void RollingRemoved(BlockPos pos, ushort removed)
    {
        if (!Rolling.IsMill(removed)) return;
        bool wasTop = Rolling.IsTop(removed);
        var other = pos.Offset(0, wasTop ? -1 : 1, 0);
        ushort id = _world.GetBlock(other);
        if (Rolling.IsMill(id) && Rolling.IsTop(id) != wasTop)
        {
            _world.SetByPlayer(other, BlockIds.Air);
            BroadcastBlock(other, BlockIds.Air);
        }
        DropContainerContents(Rolling.Foot(pos, removed));
    }

    /// <summary>In jedem Takt: nichts, das Walzwerk läuft im Takt der Maschinen.</summary>
    private void TickRolling() { }

    // ---------------- Bedienen ----------------

    /// <summary>
    /// Rechtsklick auf das Walzwerk. Mit einem Barren in der Hand: einlegen. Mit leerer Hand oben am Handrad: das nächste Programm; unten: herausnehmen,
    /// was zwischen den Walzen liegt. Ein Fenster gibt es nicht. Mit der Zange in der Haupthand gilt die Nebenhand (<see cref="Gripped"/>).
    /// </summary>
    private bool UseRolling(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (!Rolling.IsMill(id)) return false;
        if (ContainerAt(pos) is not { } c) return true;
        ref var held = ref Gripped(s);
        if (!held.IsEmpty) LayByHand(s, c, ref held);
        else if (Rolling.IsTop(id)) TurnHandwheel(s, c);
        else TakeFromMill(s, c);
        return true;
    }

    private static void MillSays(PlayerSession s, string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, text));

    private void LayByHand(PlayerSession s, BlockContainer c, ref ItemStack held)
    {
        var program = Rolling.ProgramOf(c.Setting);
        switch (LayInMill(c, held))
        {
            case RollFeed.Lay:
                held = held.WithCount(held.Count - 1);
                SendInventory(s);
                break;
            case RollFeed.WrongMetal:
                MillSays(s, $"{Rolling.Name(program)} gibt es nicht aus {Metals.Name(Metals.IngotMetal(held.Id)!.Value)}.");
                break;
            case RollFeed.TooCold:
                EmitSound(Sound.RollCold, c.Pos.Center + new Vec3d(0, 0.3, 0));
                MillSays(s, $"Zu kalt zum Walzen: {Metals.Name(Metals.IngotMetal(held.Id)!.Value)} braucht {Forging.WorkableFrom(Metals.IngotMetal(held.Id)!.Value):0} °C.");
                break;
            case RollFeed.Busy:
                MillSays(s, "Zwischen den Walzen liegt schon etwas.");
                break;
            default:
                MillSays(s, "Ins Walzwerk kommen nur glühende Barren.");
                break;
        }
    }

    private void TurnHandwheel(PlayerSession s, BlockContainer c)
    {
        var next = Rolling.Next(Rolling.ProgramOf(c.Setting));
        if (!Rolling.MaySwitch(next, c.Slots[MillIn], c.Slots[MillOut], c.Progress))
        {
            MillSays(s, "Erst das Stück zwischen den Walzen herausnehmen.");
            return;
        }
        c.Setting = (int)next;
        EmitSound(Sound.RollCrank, c.Pos.Center + new Vec3d(0, 1.3, 0));
        ShowMill(c);
    }

    /// <summary>Mit leerer Hand: zuerst Fertiges, sonst die Barren; ein angefangenes Stück ist wieder nur sein Barren.</summary>
    private void TakeFromMill(PlayerSession s, BlockContainer c)
    {
        int slot = c.Slots[MillOut].IsEmpty ? MillIn : MillOut;
        if (c.Slots[slot].IsEmpty) return;
        Gripped(s) = c.Slots[slot];
        c.Slots[slot] = ItemStack.Empty;
        c.Progress = 0;
        SendInventory(s);
        ShowMill(c);
    }

    // ---------------- Beschicken ----------------

    /// <summary>Einen Barren vom Stapel zwischen die Walzen legen, wenn er passt (<see cref="Rolling.Feed"/>). Den Stapel verkleinert der Aufrufer.</summary>
    private RollFeed LayInMill(BlockContainer c, ItemStack stack)
    {
        var answer = Rolling.Feed(Rolling.ProgramOf(c.Setting), c.Slots[MillIn], c.Slots[MillOut], c.Progress, stack);
        if (answer != RollFeed.Lay) return answer;
        c.Slots[MillIn] = Rolling.Lay(c.Slots[MillIn], stack);
        ShowMill(c);
        return answer;
    }

    /// <summary>Greifer, Band, Rutsche oder Trichter bringt <paramref name="stack"/>: Es nimmt ein Stück, wenn es sich gleich walzen lässt. Gibt den Rest zurück.</summary>
    private ItemStack FeedMill(BlockContainer c, ItemStack stack) => LayInMill(c, stack) == RollFeed.Lay ? stack.WithCount(stack.Count - 1) : stack;

    // ---------------- Walzen und Auswerfen ----------------

    private static RollState MillState(BlockContainer c) => Rolling.State(Rolling.ProgramOf(c.Setting), c.Slots[MillIn], c.Slots[MillOut]);

    /// <summary>Im Takt der Maschinen; <paramref name="dt"/>: Sekunden, mit der Leistung der Welle malgenommen (0, wenn sie steht).</summary>
    private void TickRollingMill(BlockContainer c, double dt)
    {
        if (!c.Slots[MillOut].IsEmpty) Discharge(c);
        switch (MillState(c))
        {
            case RollState.Works:
                c.Progress += dt / RollMotion.Seconds;
                if (c.Progress < 1 - 1e-6) break;
                var bars = c.Slots[MillIn];
                var r = Rolling.RecipeFor(Rolling.ProgramOf(c.Setting), bars.Id)!;
                c.Slots[MillOut] = Heat.With(new ItemStack(r.Output, r.OutputCount), Heat.Of(bars));
                c.Slots[MillIn] = bars.WithCount(bars.Count - r.InputCount);
                c.Progress = 0;
                Discharge(c);
                break;
            case RollState.Empty or RollState.Waiting:
                c.Progress = 0;
                break;
        }
        ShowMill(c);
    }

    /// <summary>
    /// Das Fertige hinten hinaus: auf Band oder Rutsche, in Trichter, Behälter oder Lagerzugang dahinter; ist dort frei, fällt es vom Rollgang. Steht
    /// etwas Festes dahinter, das es nicht nimmt (eine Wand, eine volle Truhe, ein Greifer), bleibt es zwischen den Walzen, bis jemand es holt oder Platz ist.
    /// </summary>
    private void Discharge(BlockContainer c)
    {
        if (WorksForStore(c.Pos)) return; // das holt der Fertiger
        ushort id = _world.GetBlock(c.Pos);
        var behind = Rolling.Outlet(c.Pos, id);
        if (!Loaded(behind)) return;
        var rest = Deliver(behind, c.Slots[MillOut], false);
        if (!rest.IsEmpty && !BlockRegistry.IsSolid(_world.GetBlock(behind)))
        {
            var (dx, dz) = Facings.Dir(Facings.Of(id));
            const double edge = 0.5 + EntityManager.ItemHalf + 0.03;
            _entities.SpawnItem(new Vec3d(c.Pos.X + 0.5 + dx * edge, c.Pos.Y + Belt.Surface + 0.04, c.Pos.Z + 0.5 + dz * edge), rest, new Vec3d(dx * 1.4, 0, dz * 1.4), 0.5);
            rest = ItemStack.Empty;
        }
        c.Slots[MillOut] = rest;
    }

    // ---------------- Anzeige ----------------

    /// <summary>Was alle sehen: der Stand des Walzwerks und das Stück darin (<see cref="DisplayOf"/>).</summary>
    private static ItemStack[] MillDisplay(BlockContainer c)
    {
        var state = MillState(c);
        var piece = state == RollState.Blocked ? c.Slots[MillOut] : c.Slots[MillIn];
        int pass = c.Progress > 0 ? RollMotion.PassAt(c.Progress) : 0;
        var view = new RollView(Rolling.ProgramOf(c.Setting), state, pass, System.Math.Min(7, piece.Count), piece.IsEmpty ? 0 : (int)(Heat.Of(piece) / RollView.HeatStep));
        return [Rolling.Marker(view), piece];
    }

    /// <summary>Den neuen Stand gleich allen zeigen, nicht erst beim nächsten Vergleich: Im Bild beginnt damit der nächste Stich.</summary>
    private void ShowMill(BlockContainer c)
    {
        if (_catchingUp) return; // das holt TickDisplays nach
        var items = MillDisplay(c);
        if (_shown.TryGetValue(c.Pos, out var old) && SameDisplay(old, items)) return;
        _shown[c.Pos] = items;
        SendToAll(new DisplayMsg(c.Pos, items));
    }

    // ---------------- Abgekühltes zusammenlegen ----------------

    /// <summary>
    /// Heißes stapelt sich nur mit gleich Heißem, also füllt eine Walzstraße ihre Truhe mit lauter einzelnen Blechen. Sind sie kalt, rücken sie hier
    /// zusammen, überall, wo nur gelagert wird; Ablagen, auf denen jedes Stück seinen Platz hat, bleiben, wie sie sind.
    /// </summary>
    private static void StackCooled(BlockContainer c)
    {
        if (!ContainerRules.IsPantry(c.Kind) && c.Kind is not (ContainerKind.Cart or ContainerKind.BoatHold or ContainerKind.CellStore)) return;
        RollingItems.StackCooled(c.Slots.Length, i => ref c.Slots[i], c.LimitOf);
    }

    /// <summary>Dasselbe im Inventar; was gerade in der Hand liegt, bleibt dort.</summary>
    private static void StackCooled(Inventory inventory) =>
        RollingItems.StackCooled(inventory.Size, i => ref inventory.SlotRef(i), (_, id) => ItemRegistry.MaxStack(id), inventory.Selected);
}
