using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket House (28) am Server: setzen, zusammenhalten, bedienen und abbauen. Wasser, Strom und Wärme stehen in GameServer.House.Works.cs.</summary>
public sealed partial class GameServer
{
    // ---------------- Setzen ----------------

    /// <summary>Kennung beim Setzen; null mit <paramref name="refusal"/>, wenn kein Platz oder kein Halt ist.</summary>
    private ushort? HousePlaceFor(PlayerSession s, BlockPos pos, ushort item, byte face, out string refusal)
    {
        refusal = "";
        var spot = HouseIds.Of(item);
        var kind = spot.Kind;
        string name = BlockRegistry.Get(item).Name;
        int look = Doors.FacingFromYaw(s.Yaw), clicked = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 };
        if (kind.Part == HousePart.Tub) // der Hahn an die Stelle, an die man zielt, oder ans andere Ende
        {
            refusal = $"{name}: braucht zwei freie Blöcke nebeneinander auf festem Boden.";
            foreach (int half in (int[])[0, 1])
                if (HouseIds.Make(kind, spot.Style, look, half: half) is var tub && HouseFits(s, pos, tub)) return tub;
            return null;
        }
        var places = new List<(int Mount, int Facing)>();
        void Try(Mount mount, int facing)
        {
            int no = System.Array.IndexOf(kind.Mounts, mount);
            if (no >= 0) places.Add((no, facing & 3));
        }
        if (clicked >= 0) Try(Mount.Wall, clicked); // an die angeklickte Fläche, sonst wo Halt ist
        if (face == 3) Try(Mount.Ceiling, look);
        Try(Mount.Floor, look);
        foreach (int turn in (int[])[0, 1, 3, 2]) Try(Mount.Wall, look + turn);
        Try(Mount.Ceiling, look);
        foreach (var (mount, facing) in places)
            if (HouseIds.Make(kind, spot.Style, facing, mount: mount) is var id && HouseFits(s, pos, id)) return id;
        var where = kind.Mounts.Select(m => m switch { Mount.Wall => "eine feste Wand", Mount.Ceiling => "eine feste Decke", _ => "festen Boden" });
        refusal = kind.Halves > 1 ? $"{name}: braucht {(kind.Halves == 2 ? "zwei" : "drei")} freie Blöcke übereinander auf festem Boden." : $"{name}: braucht {string.Join(" oder ", where)}.";
        return null;
    }

    /// <summary>Sind alle Blöcke frei, steht niemand im Weg, und hat es Halt?</summary>
    private bool HouseFits(PlayerSession s, BlockPos pos, ushort id)
    {
        foreach (var (at, part) in HouseIds.Group(pos, id))
            if (at != pos && !FlatFree(at) || SomeoneIn(at, part) || !HouseHolds(at, part)) return false;
        return true;
    }

    /// <summary>Hat dieser Teil Halt? Schränke stehen wie jeder volle Block für sich, alles andere braucht Boden, Wand oder Decke.</summary>
    private bool HouseHolds(BlockPos pos, ushort id)
    {
        var s = HouseIds.Of(id);
        if (s.Mount == Mount.Wall) return HoldsFlat(Behind(pos, s.Facing), s.Facing) || s.Kind.Part == HousePart.Basin && _world.GetBlock(Behind(pos, s.Facing)) == BlockIds.WaterPipe;
        if (s.Mount == Mount.Ceiling) return Lamps.Solid(_world, pos.Offset(0, 1, 0), side: false, 2);
        return HouseIds.IsBlocky(s.Kind.Part) || s.Half > 0 && s.Kind.Part != HousePart.Tub || Chiseled.Supports(_world, pos.Offset(0, -1, 0));
    }

    /// <summary>Der Block steht; die anderen Teile kommen dazu.</summary>
    private void HousePlaced(BlockPos pos, ushort id)
    {
        if (!HouseIds.Is(id)) return;
        foreach (var (at, part) in HouseIds.Group(pos, id))
            if (at != pos) SetSteamBlock(at, part);
    }

    // ---------------- Abbauen ----------------

    private static bool SamePiece(ushort a, ushort b) => HouseIds.Is(a) && HouseIds.With(a, 0) == HouseIds.With(b, 0);

    /// <summary>Wird ein Teil entfernt, gehen die anderen mit, ohne eigenen Fund.</summary>
    private void RemoveHousePartner(BlockPos pos, ushort removed)
    {
        if (!HouseIds.Is(removed)) return;
        foreach (var (at, part) in HouseIds.Group(pos, removed))
            if (at != pos && SamePiece(_world.GetBlock(at), part)) SetSteamBlock(at, BlockIds.Air);
    }

    /// <summary>Nach jedem Entfernen: was an diesem Block hing oder auf ihm stand, fällt als Gegenstand herunter.</summary>
    private void DropHouseFrom(BlockPos gone)
    {
        for (int d = 0; d < 6; d++)
        {
            var at = PowerNet.Step(gone, d);
            ushort id = _world.GetBlock(at);
            if (!HouseIds.Is(id) || HouseIds.Group(at, id).All(g => HouseHolds(g.Pos, g.Id))) continue;
            SetSteamBlock(at, BlockIds.Air);
            DropContainerContents(at);
            RemoveHousePartner(at, id);
            DropFromBlock(at, new ItemStack(HouseIds.ItemOf(id), 1));
        }
    }

    // ---------------- Bedienen ----------------

    /// <summary>Alle Teile auf diesen Zustand stellen; andere Eigenschaften bleiben.</summary>
    private void SetHousePhase(BlockPos pos, ushort id, int phase)
    {
        foreach (var (at, part) in HouseIds.Group(pos, id))
            if (_world.GetBlock(at) is var here && SamePiece(here, part) && HouseIds.With(part, phase) is var now && now != here) SetSteamBlock(at, now);
    }

    /// <summary>Aus <see cref="HousePack.UseBlock"/>: Kommt für jeden angeklickten Block dran.</summary>
    internal bool HouseUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        if (!HouseIds.Is(block)) return !sneak && s.Inventory.SelectedStack.IsEmpty && SwitchLamp(pos, block);
        var spot = HouseIds.Of(block);
        var held = s.Inventory.SelectedStack;
        if (HouseIds.IsDisplay(block)) return !sneak && UseHouseDisplay(s, pos, block, held);
        if (spot.Kind.IsPowered && spot.Kind.Phases == 3)
        {
            if (sneak) return false;
            ToggleHouse(pos, block);
            return true;
        }
        switch (spot.Kind.Part)
        {
            case HousePart.Sink or HousePart.Basin or HousePart.Tub or HousePart.Shower: return UseTap(s, pos, block, held, sneak);
            case HousePart.Toilet when sneak: return Flush(s, pos, block);
            case HousePart.Toilet or HousePart.Sofa: return !sneak && Sit(s, pos, block);
            case HousePart.TowelRail:
                if (sneak) return false;
                if (s.Vitals.Wetness < 0.02f) return Reply(s, "Du bist schon trocken.");
                s.Vitals.Wetness = 0;
                EmitSound(Sound.WearCloth, pos.Center, 0.8f, 1.1f);
                return Reply(s, "Du trocknest dich ab.");
            case HousePart.WallClock or HousePart.TallClock:
                return !sneak && Reply(s, $"Es ist {_calendar.ClockText} Uhr.");
            case HousePart.Mirror: return !sneak && HouseIds.KindOf(block) == ContainerKind.None; // sich ansehen: das Fenster öffnet das Spiel selbst
            default: return false; // Schränke, Waschmaschine und Kamin öffnen ihr Fenster
        }
    }

    /// <summary>Gerät oder Lampe von Hand aus und wieder an. Leuchtröhren und Lichterketten schalten die ganze Reihe.</summary>
    private void ToggleHouse(BlockPos pos, ushort block)
    {
        bool off = HouseIds.Of(block).Phase != HouseIds.Off;
        foreach (var at in HouseIds.Conducts(block) ? HouseRow(pos, block) : [pos])
            SetHousePhase(at, _world.GetBlock(at), off ? HouseIds.Off : HouseIds.Waiting); // mit Strom geht es im nächsten Takt an
        EmitSound(Sound.SwitchClick, pos.Center, 0.7f, off ? 1 : 1.15f);
    }

    /// <summary>Was mit dieser Leuchtröhre oder Lichterkette zusammenhängt.</summary>
    private List<BlockPos> HouseRow(BlockPos pos, ushort block)
    {
        const int most = 64;
        var part = HouseIds.PartOf(block);
        var row = new List<BlockPos> { pos };
        for (int i = 0; i < row.Count && row.Count < most; i++)
            for (int d = 0; d < 6; d++)
                if (PowerNet.Step(row[i], d) is var next && HouseIds.Is(_world.GetBlock(next), part) && !row.Contains(next)) row.Add(next);
        return row;
    }

    /// <summary>Die Lampen von früher mit der leeren Hand: elektrische aus und an, Kerzen, Laternen und Öllampen löschen und wieder anzünden.</summary>
    private bool SwitchLamp(BlockPos pos, ushort block)
    {
        if (ElectricLamps.Is(block))
        {
            bool off = !ElectricLamps.IsSwitchedOff(block);
            ushort Switched(ushort id) => off ? ElectricLamps.SwitchedOff(id) : ElectricLamps.Plain(id);
            if (ElectricLamps.OtherHalf(pos, block) is { } other && ElectricLamps.Of(_world.GetBlock(other)) == ElectricLamps.Of(block)) SetSteamBlock(other, Switched(_world.GetBlock(other)));
            SetSteamBlock(pos, Switched(block));
            EmitSound(Sound.SwitchClick, pos.Center, 0.7f, off ? 1 : 1.15f);
            return true;
        }
        if (!SnuffedLamps.Switches(block)) return false;
        bool lit = SnuffedLamps.Is(block);
        ushort Turned(ushort id) => lit ? SnuffedLamps.Lit(id) : SnuffedLamps.Out(id) is not 0 and var dark ? dark : id;
        if (Lamps.Of(block) is { Tall: true } kind && pos.Offset(0, Lamps.Placement(block).Top ? -1 : 1, 0) is var beside && Lamps.Of(_world.GetBlock(beside)) == kind)
            SetSteamBlock(beside, Turned(_world.GetBlock(beside)));
        SetSteamBlock(pos, Turned(block));
        EmitSound(lit ? Sound.Ignite : Sound.Breath, pos.Center, lit ? 0.35f : 0.5f, lit ? 1.5f : 1.6f);
        return true;
    }

    // ---------------- Teller, Obstschale, Garderobe ----------------

    /// <summary>Was gehört hierher: auf den Teller und in die Schale Essen, an die Garderobe Kleider, Taschen und Köcher.</summary>
    internal static bool FitsHouseDisplay(ushort block, ushort item) => HouseIds.PartOf(block) == HousePart.CoatRack
        ? ArmorRules.SlotOf(item) >= 0 || Bags.Is(item)
        : ItemRegistry.Get(item).Food is not null || Farming.IsPerishable(item) || Pies.IsBake(item);

    private bool UseHouseDisplay(PlayerSession s, BlockPos pos, ushort block, ItemStack held)
    {
        if (ContainerAt(pos) is not { } c) return true;
        int places = HouseIds.Places(block);
        if (held.IsEmpty)
        {
            int last = System.Array.FindLastIndex(c.Slots, i => !i.IsEmpty);
            if (last < 0) return true;
            GiveOrDrop(s, c.Slots[last], pos.Center);
            c.Slots[last] = default;
        }
        else
        {
            if (!FitsHouseDisplay(block, held.Id))
                return Reply(s, HouseIds.PartOf(block) == HousePart.CoatRack ? "An die Haken kommen Kleider, Rüstung und Taschen." : "Hierauf gehört etwas zu essen.");
            int free = System.Array.FindIndex(c.Slots, 0, places, i => i.IsEmpty);
            if (free < 0) return Reply(s, "Hier ist kein Platz mehr.");
            c.Slots[free] = held.WithCount(1);
            s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
        }
        EmitSound(HouseIds.PartOf(block) == HousePart.CoatRack ? Sound.WearCloth : Sound.ItemClay, pos.Center, 0.6f);
        return true;
    }
}
