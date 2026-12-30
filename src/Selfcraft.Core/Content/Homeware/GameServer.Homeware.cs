using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket Homeware (26) am Server: Teppiche, Vorhänge, Läden, Geländer und Blumenkästen setzen, bedienen und abnehmen.</summary>
public sealed partial class GameServer
{
    // ---------------- Setzen ----------------

    /// <summary>Kennung beim Setzen; null mit <paramref name="refusal"/>, wenn kein Platz ist.</summary>
    private ushort? HomePlaceFor(PlayerSession s, BlockPos pos, ushort item, byte face, out string refusal)
    {
        refusal = "";
        int look = Doors.FacingFromYaw(s.Yaw), wall = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => look };
        if (Hangings.Is(item)) return HangingPlaceFor(pos, item, wall, out refusal);
        if (HomeIds.IsRug(item))
        {
            if (HomeIds.ItemOf(_world.GetBlock(pos)) == HomeIds.ItemOf(item)) { refusal = "Hier liegt schon so ein Teppich."; return null; }
            if (HomeIds.IsRunner(item)) return (ushort)(item + (RunnerAlongX(pos, item, look) ? 1 : 0));
            if (HomeIds.IsDiamond(item)) return item;
            var def = Carpets.Of(item);
            refusal = $"{def.Name} braucht {def.Wide} mal {def.Deep} freie Blöcke auf festem Boden.";
            foreach (int row in Enumerable.Range(0, def.Deep).Reverse()) // von der Stelle aus nach hinten, bei dreien in der Mitte
            foreach (int col in Enumerable.Range(0, def.Wide).OrderBy(c => System.Math.Abs(c - (def.Wide - 1) / 2)))
            {
                ushort cell = Carpets.Make(def, col, row, look);
                if (Carpets.Group(pos, cell).All(c => (c.Pos == pos || FlatFree(c.Pos) && HomeIds.ItemOf(_world.GetBlock(c.Pos)) != def.First) && Chiseled.Supports(_world, c.Pos.Offset(0, -1, 0))))
                    return cell;
            }
            return null;
        }
        if (HomeIds.IsRailing(item))
        {
            var below = pos.Offset(0, -1, 0);
            refusal = "Ein Geländer steht auf festem Boden oder auf einer Treppe.";
            if (!Chiseled.Supports(_world, below) && HomeShapes.Climb(_world.GetBlock(below)) < 0) return null;
            ushort railing = HomeIds.RailingId(HomeIds.RailingStuff(item), 1 << HomeShapes.SideFor(s.UseSpot, look, face));
            if (!SomeoneIn(pos, railing)) return railing;
            refusal = "Da steht jemand im Weg.";
            return null;
        }
        if (HomeIds.IsFlowerBox(item))
        {
            refusal = "Ein Blumenkasten hängt an einer Wand, etwa unter einem Fenster.";
            return HoldsFlat(Behind(pos, wall), wall) ? HomeIds.FlowerBoxId(HomeIds.BoxWood(item), wall) : null;
        }
        if (HomeIds.IsCurtain(item))
        {
            int cloth = HomeIds.CurtainCloth(item);
            ushort shut = HomeIds.CurtainId(cloth, wall), drawn = HomeIds.CurtainId(cloth, wall, true);
            ushort id = Around(pos, wall).Any(p => _world.GetBlock(p) == drawn) && !Around(pos, wall).Any(p => _world.GetBlock(p) == shut) ? drawn : shut; // wie die Reihe, an die er kommt
            refusal = "Ein Vorhang braucht eine Wand oder ein Fenster hinter sich oder einen gleichen Vorhang über sich.";
            return HomeHolds(pos, id) ? id : null;
        }
        // Fensterladen: über oder unter einem gleichen derselbe Flügel, neben einem einzelnen der zweite (mit Umschalt nicht)
        int wood = HomeIds.ShutterWood(item);
        refusal = "Ein Fensterladen braucht eine Wand oder ein Fenster hinter sich.";
        if (!HomeHolds(pos, HomeIds.ShutterId(wood, wall))) return null;
        ushort At(BlockPos p) => _world.GetBlock(p) is var id && HomeIds.IsShutter(id) && HomeIds.ShutterWood(id) == wood && HomeIds.Facing(id) == wall ? id : (ushort)0;
        var (rx, rz) = Facings.Dir(wall + 1);
        if (!s.Sneaking)
        {
            foreach (var (beside, theirs, mine) in new[] { (pos.Offset(-rx, 0, -rz), ShutterPart.Left, ShutterPart.Right), (pos.Offset(rx, 0, rz), ShutterPart.Right, ShutterPart.Left) })
                if (At(beside) is var id and not 0 && (HomeIds.PartOf(id) == ShutterPart.Whole || HomeIds.PartOf(id) == theirs && At(pos) == 0))
                    return HomeIds.ShutterId(wood, wall, mine, HomeIds.IsShutterOpen(id));
        }
        foreach (int dy in (int[])[1, -1])
            if (At(pos.Offset(0, dy, 0)) is var id and not 0) return HomeIds.ShutterId(wood, wall, HomeIds.PartOf(id), HomeIds.IsShutterOpen(id));
        return HomeIds.ShutterId(wood, wall);
    }

    /// <summary>Links, rechts, oben und unten an der Wand in Richtung <paramref name="facing"/>.</summary>
    private static BlockPos[] Around(BlockPos p, int facing)
    {
        var (x, z) = Facings.Dir(facing + 1);
        return [p.Offset(-x, 0, -z), p.Offset(x, 0, z), p.Offset(0, 1, 0), p.Offset(0, -1, 0)];
    }

    /// <summary>Der Läufer setzt einen fort, an dessen Ende er kommt, sonst liegt er in Blickrichtung.</summary>
    private bool RunnerAlongX(BlockPos p, ushort item, int look)
    {
        foreach (int f in (int[])[look, look + 2, look + 1, look + 3])
        {
            var (x, z) = Facings.Dir(f);
            if (_world.GetBlock(p.Offset(x, 0, z)) == (ushort)(item + (x != 0 ? 1 : 0))) return x != 0;
        }
        return (look & 1) == 1;
    }

    /// <summary>
    /// Hat Vorhang, Laden oder Blumenkasten hier noch Halt? Ein Vorhang hängt auch am gleichen darüber oder an der Stange einer Reihe, die höchstens drei Blöcke
    /// weiter eine Wand hat; Läden genügt die Wand neben der Öffnung.
    /// </summary>
    private bool HomeHolds(BlockPos pos, ushort id)
    {
        int facing = HomeIds.Facing(id);
        if (HomeIds.IsFlowerBox(id)) return HoldsFlat(Behind(pos, facing), facing);
        bool Wall(BlockPos p) => _world.GetBlock(Behind(p, facing)) is var b && (HoldsFlat(Behind(p, facing), facing) || Glazing.IsGlazed(b) || BlockRegistry.IsSolid(b));
        if (Wall(pos)) return true;
        var (x, z) = Facings.Dir(facing + 1);
        if (HomeIds.IsShutter(id)) return Wall(pos.Offset(x, 0, z)) || Wall(pos.Offset(-x, 0, -z));
        for (var up = pos.Offset(0, 1, 0); HomeIds.IsCurtain(_world.GetBlock(up)) && HomeIds.ItemOf(_world.GetBlock(up)) == HomeIds.ItemOf(id) && HomeIds.Facing(_world.GetBlock(up)) == facing; up = up.Offset(0, 1, 0))
            if (Wall(up)) return true;
        foreach (int way in (int[])[-1, 1])
            for (int i = 1; i <= 3; i++)
            {
                var p = pos.Offset(x * way * i, 0, z * way * i);
                if (_world.GetBlock(p) is var there && (!HomeIds.IsCurtain(there) || HomeIds.ItemOf(there) != HomeIds.ItemOf(id) || HomeIds.Facing(there) != facing)) break;
                if (Wall(p)) return true;
            }
        return false;
    }

    /// <summary>Noch eine Seite Geländer in denselben Block; true, wenn der Klick damit erledigt ist.</summary>
    private bool PlaceRailingInto(PlayerSession s, BlockPos pos, ushort current, byte slot, byte face, PlaceSpot spot)
    {
        if (!HomeIds.IsRailing(current) || s.Dead || slot >= Inventory.FirstContent) return false;
        ushort item = s.Inventory[slot].Id;
        if (!HomeIds.IsRailing(item) || HomeIds.RailingStuff(item) != HomeIds.RailingStuff(current)) return false;
        int sides = HomeIds.RailingSides(current), more = sides | 1 << HomeShapes.SideFor(spot, Doors.FacingFromYaw(s.Yaw), face);
        ushort now = HomeIds.RailingId(HomeIds.RailingStuff(current), more);
        if (more == sides || !InReach(s, pos) || SomeoneIn(pos, now)) s.Conn.Send(new Net.BlockChangedMsg(pos, current));
        else
        {
            s.Inventory.TakeOne(slot);
            SetSteamBlock(pos, now);
            EmitPlaced(pos, now);
        }
        SendInventory(s);
        return true;
    }

    /// <summary>Der Block steht; was dazugehört, kommt dazu.</summary>
    private void HomePlaced(BlockPos pos, ushort id)
    {
        if (HomeIds.IsCarpet(id))
        {
            foreach (var (at, cell) in Carpets.Group(pos, id))
                if (at != pos) SetSteamBlock(at, cell);
        }
        else if (HomeIds.IsShutter(id) && PartnerOf(pos, id) is var beside && _world.GetBlock(beside) is var other && HomeIds.IsShutter(other) && HomeIds.PartOf(other) == ShutterPart.Whole
                 && HomeIds.PartOf(id) != ShutterPart.Whole && HomeIds.ItemOf(other) == HomeIds.ItemOf(id) && HomeIds.Facing(other) == HomeIds.Facing(id))
            SetSteamBlock(beside, WithPart(other, HomeIds.PartOf(id) == ShutterPart.Left ? ShutterPart.Right : ShutterPart.Left));
    }

    private static ushort WithPart(ushort shutter, ShutterPart part) => HomeIds.ShutterId(HomeIds.ShutterWood(shutter), HomeIds.Facing(shutter), part, HomeIds.IsShutterOpen(shutter));

    /// <summary>Wo der andere Flügel eines Paars hängt.</summary>
    private static BlockPos PartnerOf(BlockPos pos, ushort shutter)
    {
        var (x, z) = Facings.Dir(HomeIds.Facing(shutter) + 1);
        return HomeIds.PartOf(shutter) == ShutterPart.Left ? pos.Offset(x, 0, z) : pos.Offset(-x, 0, -z);
    }

    // ---------------- Bedienen ----------------

    /// <summary>Aus <see cref="HomePack.UseBlock"/>.</summary>
    internal bool HomeUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s || sneak) return false;
        if (HomeIds.IsFlowerBox(block)) return UsePot(s, pos, s.Inventory.SelectedStack);
        if (!HomeIds.IsCurtain(block) && !HomeIds.IsShutter(block)) return false;
        bool open = HomeIds.IsCurtain(block) ? !HomeIds.IsDrawn(block) : !HomeIds.IsShutterOpen(block);
        foreach (var p in MovesWith(pos, block)) SetSteamBlock(p, (ushort)(_world.GetBlock(p) + (open ? 4 : -4)));
        if (HomeIds.IsCurtain(block)) EmitSound(Sound.PlaceCloth, pos.Center, 1.2f, open ? 1.12f : 0.95f);
        else EmitSound(open ? Sound.DoorOpen : Sound.DoorClose, pos.Center, 0.8f, 1.3f);
        return true;
    }

    /// <summary>Beim Vorhang alles, was als gleiche Fläche zusammenhängt; beim Laden die Flügel darüber und darunter und ihre Gegenstücke.</summary>
    private List<BlockPos> MovesWith(BlockPos pos, ushort block)
    {
        const int most = 128;
        var found = new List<BlockPos> { pos };
        for (int i = 0; i < found.Count && found.Count < most; i++)
        {
            ushort id = _world.GetBlock(found[i]);
            IEnumerable<(BlockPos At, ushort Id)> next = HomeIds.IsCurtain(block) ? Around(found[i], HomeIds.Facing(block)).Select(p => (p, block))
                : [(found[i].Offset(0, 1, 0), id), (found[i].Offset(0, -1, 0), id)];
            if (HomeIds.IsShutter(id) && HomeIds.PartOf(id) != ShutterPart.Whole)
                next = next.Append((PartnerOf(found[i], id), WithPart(id, HomeIds.PartOf(id) == ShutterPart.Left ? ShutterPart.Right : ShutterPart.Left)));
            foreach (var (at, want) in next)
                if (_world.GetBlock(at) == want && !found.Contains(at)) found.Add(at);
        }
        return found;
    }

    // ---------------- Abbauen ----------------

    /// <summary>Der Rest eines Bildteppichs geht mit, der zweite Flügel eines Ladens steht wieder für sich.</summary>
    private void RemoveHomePartner(BlockPos pos, ushort removed)
    {
        if (HomeIds.IsCarpet(removed))
        {
            _carpetHoles.Remove(pos);
            foreach (var (at, cell) in Carpets.Group(pos, removed))
                if (at != pos && _world.GetBlock(at) == cell) SetSteamBlock(at, BlockIds.Air);
        }
        else if (HomeIds.IsShutter(removed) && HomeIds.PartOf(removed) != ShutterPart.Whole)
        {
            var beside = PartnerOf(pos, removed);
            if (_world.GetBlock(beside) is var other && HomeIds.IsShutter(other) && HomeIds.PartOf(other) != ShutterPart.Whole && HomeIds.PartOf(other) != HomeIds.PartOf(removed)
                && HomeIds.Facing(other) == HomeIds.Facing(removed)) SetSteamBlock(beside, WithPart(other, ShutterPart.Whole));
        }
    }

    /// <summary>Nach jedem Entfernen: was an diesem Block hing, und Vorhänge, die an seiner Stange oder unter ihm hingen, fallen herunter.</summary>
    private void DropHomeFrom(BlockPos gone)
    {
        var look = new Queue<BlockPos>();
        void Near(BlockPos p)
        {
            for (int f = 0; f < 4; f++)
            {
                var (x, z) = Facings.Dir(f);
                for (int i = 1; i <= 3; i++) look.Enqueue(p.Offset(x * i, 0, z * i)); // auch schräg dahinter: Läden und Stangen reichen über die Öffnung
                look.Enqueue(p.Offset(x + Facings.Dir(f + 1).X, 0, z + Facings.Dir(f + 1).Z));
                look.Enqueue(p.Offset(x, -1, z));
            }
            look.Enqueue(p.Offset(0, -1, 0));
        }
        Near(gone);
        for (int guard = 0; look.Count > 0 && guard < 2000; guard++)
        {
            var at = look.Dequeue();
            ushort id = _world.GetBlock(at);
            if (!HomeIds.IsCurtain(id) && !HomeIds.IsShutter(id) && !HomeIds.IsFlowerBox(id) || HomeHolds(at, id)) continue;
            SetSteamBlock(at, BlockIds.Air);
            DropContainerContents(at);
            RemoveHomePartner(at, id);
            DropFromBlock(at, new ItemStack(HomeIds.ItemOf(id), 1));
            if (HomeIds.IsCurtain(id)) Near(at);
        }
    }

    // ---------------- Möbel auf großen Teppichen ----------------

    /// <summary>Stellen, an denen eben etwas verschwand; fehlt dort ein Stück Bildteppich, liegt es am Ende des Takts wieder da.</summary>
    private readonly HashSet<BlockPos> _carpetHoles = [];

    /// <summary>Aus <see cref="BroadcastBlock"/>.</summary>
    private void HomeBlockChanged(BlockPos pos, ushort id)
    {
        if (id == BlockIds.Air && CarpetAt(pos) != 0) _carpetHoles.Add(pos);
        CheckRopes(pos, id);
    }

    private ushort CarpetAt(BlockPos pos) => HomeShapes.CarpetUnder((x, y, z) => _world.GetBlock(pos.X + x, pos.Y + y, pos.Z + z));

    /// <summary>Auf einem Teppich steht jetzt etwas anderes. Vom Bildteppich bleibt der Rest liegen; erst wenn kein Stück mehr da ist, kommt er zurück. True: Es gibt nichts zurück.</summary>
    private bool CarpetStays(BlockPos pos, ushort rug) =>
        HomeIds.IsCarpet(rug) && Carpets.Group(pos, rug).Any(c => c.Pos != pos && _world.GetBlock(c.Pos) == c.Id);

    internal void HomeTick()
    {
        if (_carpetHoles.Count == 0) return;
        foreach (var pos in _carpetHoles.ToArray())
            if (_world.GetBlock(pos) == BlockIds.Air && CarpetAt(pos) is var cell and not 0 && Chiseled.Supports(_world, pos.Offset(0, -1, 0))) SetSteamBlock(pos, cell);
        _carpetHoles.Clear();
    }
}
