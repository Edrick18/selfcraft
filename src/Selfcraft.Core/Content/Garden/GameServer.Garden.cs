using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Paket Garden (29) am Server: setzen, bedienen, wachsen, sammeln, grillen, Post.</summary>
public sealed partial class GameServer
{
    // ---------------- Setzen ----------------

    /// <summary>Kennung beim Setzen; null mit <paramref name="refusal"/>, wenn kein Platz ist.</summary>
    private ushort? GardenPlaceFor(PlayerSession s, BlockPos pos, ushort item, byte face, out string refusal)
    {
        int look = Doors.FacingFromYaw(s.Yaw), wall = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => look };
        var below = pos.Offset(0, -1, 0);
        ushort under = _world.GetBlock(below);
        if (GardenIds.IsBlind(item))
        {
            refusal = "Eine Jalousie hängt vor einem Fenster, an einer Wand oder unter einer gleichen.";
            var beside = Around(pos, wall).Select(_world.GetBlock).FirstOrDefault(id => GardenIds.IsBlind(id) && GardenIds.ItemOf(id) == item && GardenIds.Facing(id) == wall);
            ushort id = GardenIds.BlindId(GardenIds.BlindKind(item), wall, beside == 0 ? BlindState.Half : GardenIds.BlindStateOf(beside)); // wie die, an die sie kommt
            return GardenHolds(pos, id) ? id : null;
        }
        if (GardenIds.IsTrellis(item))
        {
            refusal = "Ein Rankgitter lehnt an einer Wand, steht auf festem Boden oder auf einem anderen.";
            foreach (int dy in (int[])[-1, 1])
                if (_world.GetBlock(pos.Offset(0, dy, 0)) is var next && GardenIds.IsTrellis(next) && (face is 2 or 3 || !HoldsFlat(Behind(pos, wall), wall))) wall = GardenIds.Facing(next);
            ushort id = (ushort)(item + wall);
            return GardenHolds(pos, id) ? id : null;
        }
        if (GardenIds.IsPergolaPost(item))
        {
            refusal = "Ein Pergolapfosten steht auf festem Boden oder auf einem anderen.";
            return GardenHolds(pos, item) ? item : null;
        }
        if (GardenIds.IsPergolaBeam(item))
        {
            refusal = $"Ein Pergolabalken liegt auf einem Pfosten oder reicht bis zu {GardenRules.BeamReach} Blöcke von Pfosten oder Wand weg.";
            bool alongZ = face is 4 or 5 || face is not (0 or 1) && (look & 1) == 0;
            ushort id = (ushort)(item + (alongZ ? GardenIds.Growths : 0)), other = (ushort)(item + (alongZ ? 0 : GardenIds.Growths));
            return GardenHolds(pos, id) ? id : GardenHolds(pos, other) ? other : null;
        }
        if (GardenIds.IsHedge(item))
        {
            refusal = $"Eine Hecke wächst auf Erde oder Gras, höchstens {GardenRules.HedgeHeight} Blöcke hoch.";
            return GardenHolds(pos, item) ? item : null;
        }
        if (GardenIds.IsWell(item))
        {
            refusal = "Ein Brunnen braucht gewachsenen Boden, drei Blöcke tief, und zwei freie Blöcke übereinander.";
            for (int d = 1; d <= 3; d++)
                if (!BlockRegistry.IsOpaque(_world.GetBlock(pos.Offset(0, -d, 0)))) return null;
            return RoomAbove(pos) && Grown(under) ? (ushort)(item + look) : null;
        }
        if (GardenIds.IsGutter(item))
        {
            refusal = "Eine Dachrinne hängt unter der Traufe: an einer Wand, am Dach oder neben einer anderen.";
            ushort id = (ushort)(item + wall);
            if (GardenHolds(pos, id)) return id;
            foreach (var (x, z) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)]) // neben einer anderen wie sie
                if (_world.GetBlock(pos.Offset(x, 0, z)) is var next && GardenIds.IsGutter(next) && GardenHolds(pos, (ushort)(item + GardenIds.Facing(next)))) return (ushort)(item + GardenIds.Facing(next));
            return null;
        }
        if (GardenIds.IsDownpipe(item))
        {
            refusal = "Ein Fallrohr hängt unter einer Dachrinne, unter einem anderen Fallrohr oder an einer Wand.";
            ushort above = _world.GetBlock(pos.Offset(0, 1, 0));
            ushort id = (ushort)(item + (GardenIds.IsGutter(above) || GardenIds.IsDownpipe(above) ? GardenIds.Facing(above) : GardenIds.IsDownpipe(under) ? GardenIds.Facing(under) : wall));
            return GardenHolds(pos, id) ? id : null;
        }
        if (GardenIds.IsParasol(item))
        {
            refusal = "Ein Sonnenschirm braucht zwei freie Blöcke übereinander.";
            return RoomAbove(pos) ? (ushort)(item + 2) : null;
        }
        refusal = "";
        return (ushort)(item + look); // Briefkasten: die Klappe zum Spieler
    }

    private bool RoomAbove(BlockPos pos) => FlatFree(pos.Offset(0, 1, 0));

    /// <summary>Boden, unter dem Grundwasser steht: Erde, Gras, Sand, Kies, Ton, gewachsener Stein.</summary>
    private static bool Grown(ushort id) => Soil.CanPlant(id) || BlockRegistry.Get(id).Material == BlockMaterial.Soil || id is BlockIds.Sand or BlockIds.Gravel || BlockRegistry.IsRock(id);

    /// <summary>Hat das Stück hier noch Halt? Was auf <see cref="BlockDef.NeedsSupport"/> steht, prüft das Spiel selbst.</summary>
    private bool GardenHolds(BlockPos pos, ushort id)
    {
        int facing = GardenIds.Facing(id);
        var below = pos.Offset(0, -1, 0);
        ushort under = _world.GetBlock(below), above = _world.GetBlock(pos.Offset(0, 1, 0));
        bool Wall(BlockPos p) => HoldsFlat(Behind(p, facing), facing) || _world.GetBlock(Behind(p, facing)) is var b && (Glazing.IsGlazed(b) || BlockRegistry.IsSolid(b) && !BlockRegistry.IsLiquid(b));
        if (GardenIds.IsBlind(id))
        {
            if (Wall(pos) || GardenIds.IsBlind(above) && GardenIds.ItemOf(above) == GardenIds.ItemOf(id) && GardenIds.Facing(above) == facing) return true;
            var (x, z) = Facings.Dir(facing + 1);
            return BlockRegistry.IsOpaque(_world.GetBlock(pos.Offset(0, 1, 0))) || Wall(pos.Offset(x, 0, z)) || Wall(pos.Offset(-x, 0, -z)); // an der Decke, am Rand einer Öffnung
        }
        if (GardenIds.IsTrellis(id)) return Wall(pos) || Chiseled.Supports(_world, below) || GardenIds.IsTrellis(under) && GardenIds.Facing(under) == facing || GardenIds.IsTrellis(above) && GardenIds.Facing(above) == facing && Wall(pos.Offset(0, 1, 0));
        if (GardenIds.IsPergolaPost(id)) return Chiseled.Supports(_world, below) || GardenIds.IsPergolaPost(under);
        if (GardenIds.IsPergolaBeam(id))
        {
            if (GardenIds.IsPergolaPost(under)) return true;
            // von hier aus über andere Balken bis zu einem Pfosten oder einer Wand
            var seen = new HashSet<BlockPos> { pos };
            var edge = new List<(BlockPos At, bool AlongZ)> { (pos, GardenIds.AlongZ(id)) };
            for (int step = 0; step < GardenRules.BeamReach; step++)
            {
                var next = new List<(BlockPos, bool)>();
                foreach (var (at, alongZ) in edge)
                foreach (var (x, z) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
                {
                    var p = at.Offset(x, 0, z);
                    ushort there = _world.GetBlock(p);
                    bool mine = z != 0 == alongZ; // in Richtung dieses Balkens; quer nur an einen anderen, der hierher zeigt
                    if (mine && BlockRegistry.IsOpaque(there) || GardenIds.IsPergolaPost(there) && mine) return true;
                    if (!GardenIds.IsPergolaBeam(there) || !mine && GardenIds.AlongZ(there) != (z != 0) || !seen.Add(p)) continue;
                    if (GardenIds.IsPergolaPost(_world.GetBlock(p.Offset(0, -1, 0)))) return true;
                    next.Add((p, GardenIds.AlongZ(there)));
                }
                edge = next;
            }
            return false;
        }
        if (GardenIds.IsHedge(id))
        {
            if (GardenIds.FormOf(id) == HedgeForm.Arch) return ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)] is var ways && ways.Count(w => GardenIds.IsHedge(_world.GetBlock(pos.Offset(w.Item1, 0, w.Item2)))) >= 1;
            int high = 1;
            for (var p = below; GardenIds.IsHedge(_world.GetBlock(p)); p = p.Offset(0, -1, 0)) high++;
            return high <= GardenRules.HedgeHeight && (high > 1 || Soil.CanPlant(under));
        }
        if (GardenIds.IsGutter(id))
        {
            if (Wall(pos) || Built.Is(_world.GetBlock(Behind(pos, facing))) || Built.Is(above) || BlockRegistry.IsOpaque(above)) return true;
            var (x, z) = Facings.Dir(facing + 1);
            foreach (int way in (int[])[-1, 1]) // zwei Stücke weit trägt sie sich selbst
                for (int i = 1; i <= 2; i++)
                {
                    var p = pos.Offset(x * way * i, 0, z * way * i);
                    if (!GardenIds.IsGutter(_world.GetBlock(p))) break;
                    if (Wall(p) || Built.Is(_world.GetBlock(Behind(p, facing)))) return true;
                }
            return false;
        }
        if (GardenIds.IsDownpipe(id)) return Wall(pos) || GardenIds.IsGutter(above) || GardenIds.IsDownpipe(above);
        return true;
    }

    /// <summary>Der Block steht; was dazugehört, kommt dazu.</summary>
    private void GardenPlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!GardenIds.Is(id)) return;
        if (GardenIds.IsWell(id))
        {
            SetSteamBlock(pos.Offset(0, 1, 0), (ushort)(id + 4));
            if (ContainerAt(pos) is { } well) SetWell(well, GardenRules.WellLiters / 3);
        }
        else if (GardenIds.IsParasol(id)) SetSteamBlock(pos.Offset(0, 1, 0), (ushort)(id + 1));
        else if (GardenIds.IsMailbox(id) && ContainerAt(pos) is { } box) NameMailbox(box, s.Name); // wer ihn aufstellt, dem gehört er
        else if (id == GardenIds.RainBarrel) ContainerAt(pos); // wird getaktet, sobald sie steht
        else if (GardenIds.IsFrame(id)) // was daneben schon wächst, greift bald herüber
            foreach (var p in FramesBeside(pos))
                if (_world.GetBlock(p) is var there && GardenIds.StageOf(GardenIds.GrowthOf(there)) == GardenIds.Stages) StartBlockTimer(p, there, GardenRules.SpreadDays * 24);
    }

    /// <summary>
    /// Die Schiebetür, die an diese Stelle kommt: neben einer gleichen, noch einzelnen die Gegenseite, so dass beide auseinandergehen. Steht die einzelne rechts, dreht sie
    /// selbst ihre Laufrichtung (<see cref="PairSlider"/>).
    /// </summary>
    private ushort SliderFor(BlockPos pos, ushort item, int facing)
    {
        if (!GardenIds.IsSlider(item)) return item;
        var (x, z) = Facings.Dir(facing + 1);
        return SingleSlider(pos.Offset(-x, 0, -z), item, facing) ? GardenIds.Running(item, true) : item;
    }

    /// <summary>Steht hier unten eine geschlossene, gleich gerichtete Schiebetür dieser Art, die nach links läuft und rechts keine Gegenseite außer dem Platz daneben hat?</summary>
    private bool SingleSlider(BlockPos at, ushort item, int facing) =>
        _world.GetBlock(at) is var id && GardenIds.IsSlider(id) && GardenIds.DoorItem(id) == GardenIds.DoorItem(item) && Doors.Facing(id) == facing && !Doors.IsUpper(id) && !GardenIds.SlidesRight(id) && !Doors.IsOpen(id);

    /// <summary>Eben gesetzt: Rechts daneben eine einzelne, dann läuft sie von nun an nach rechts.</summary>
    private void PairSlider(BlockPos pos)
    {
        ushort id = _world.GetBlock(pos);
        if (!GardenIds.IsSlider(id) || GardenIds.SlidesRight(id)) return;
        int facing = Doors.Facing(id);
        var (x, z) = Facings.Dir(facing + 1);
        var beside = pos.Offset(x, 0, z);
        if (!SingleSlider(beside, id, facing) || SliderPartner(beside, _world.GetBlock(beside)) is not null) return;
        foreach (var p in (BlockPos[])[beside, beside.Offset(0, 1, 0)])
            if (GardenIds.IsSlider(_world.GetBlock(p))) SetSteamBlock(p, GardenIds.Running(_world.GetBlock(p), true));
    }

    /// <summary>Wo die Gegenseite einer Schiebetür steht: links laufende haben sie rechts neben sich und umgekehrt.</summary>
    private BlockPos? SliderPartner(BlockPos pos, ushort id)
    {
        if (!GardenIds.IsSlider(id)) return null;
        var (x, z) = Facings.Dir(Doors.Facing(id) + 1);
        int way = GardenIds.SlidesRight(id) ? -1 : 1;
        var at = pos.Offset(x * way, 0, z * way);
        ushort other = _world.GetBlock(at);
        return GardenIds.IsSlider(other) && GardenIds.SlidesRight(other) != GardenIds.SlidesRight(id) && GardenIds.DoorItem(other) == GardenIds.DoorItem(id)
            && Doors.Facing(other) == Doors.Facing(id) && Doors.IsUpper(other) == Doors.IsUpper(id) ? at : null; // offen oder zu, das darf verschieden sein
    }

    // ---------------- Bedienen ----------------

    /// <summary>Aus <see cref="GardenPack.UseBlock"/>.</summary>
    internal bool GardenUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (!GardenIds.Is(block) || PlayerById(player) is not { } s) return false;
        var held = s.Inventory.SelectedStack;
        ushort hand = held.IsEmpty ? (ushort)0 : held.Id;
        if (block == GardenIds.Formwork) return GardenIds.IsFresh(hand) && PourConcrete(s, pos, hand);
        if (GardenIds.IsFresh(block) || GardenIds.IsPoured(block)) return hand == 0 && Reply(s, $"Der Beton ist in {HoursLeft(pos)} Stunden fest.");
        if (GardenIds.IsCured(block)) return StripForm(s, pos, block);
        if (GardenIds.IsHedge(block)) return GardenRules.CutsHedges(hand) && (ElectricItems.IsEmpty(held) ? Reply(s, "Der Akku ist leer.") : TrimHedge(s, pos, block, sneak));
        if (GardenIds.IsFrame(block)) return UseFrame(s, pos, block, hand);
        if (GardenIds.IsMailbox(block)) return UseMailbox(s, pos, block);
        if (GardenIds.IsGrill(block)) return UseGrill(s, pos, sneak);
        if (GardenIds.IsWell(block) || block == GardenIds.RainBarrel) return UseTank(s, pos, block, hand);
        if (sneak) return false;
        if (GardenIds.IsBlind(block))
        {
            var next = GardenIds.BlindStateOf(block) switch { BlindState.Shut => BlindState.Half, BlindState.Half => BlindState.Up, _ => BlindState.Shut };
            foreach (var p in Together(pos, p => _world.GetBlock(p) == block, Around, GardenIds.Facing(block), 128)) SetSteamBlock(p, GardenIds.BlindId(GardenIds.BlindKind(block), GardenIds.Facing(block), next));
            EmitSound(Sound.GateRattle, pos.Center, 0.35f, next == BlindState.Up ? 1.9f : 1.6f);
            return true;
        }
        if (GardenIds.IsParasol(block))
        {
            var foot = GardenIds.IsParasolTop(block) ? pos.Offset(0, -1, 0) : pos;
            foreach (var p in (BlockPos[])[foot, foot.Offset(0, 1, 0)])
                if (GardenIds.IsParasol(_world.GetBlock(p))) SetSteamBlock(p, (ushort)(GardenIds.Parasol + (_world.GetBlock(p) - GardenIds.Parasol ^ 2)));
            EmitSound(Sound.SailSet, foot.Offset(0, 1, 0).Center, 0.7f, GardenIds.IsParasolOpen(block) ? 1.5f : 1.3f);
            return true;
        }
        return false;
    }

    private int HoursLeft(BlockPos pos) => _blockTimers.TryGetValue(pos, out var t) ? System.Math.Max(1, (int)System.Math.Ceiling(t.Due - GameHours)) : (int)GardenRules.CureHours;

    /// <summary>Alles, was von <paramref name="pos"/> aus über <paramref name="around"/> zusammenhängt.</summary>
    private static List<BlockPos> Together(BlockPos pos, Func<BlockPos, bool> same, Func<BlockPos, int, BlockPos[]> around, int facing, int most)
    {
        var found = new List<BlockPos> { pos };
        for (int i = 0; i < found.Count && found.Count < most; i++)
            foreach (var p in around(found[i], facing))
                if (found.Count < most && !found.Contains(p) && same(p)) found.Add(p);
        return found;
    }

    /// <summary>Frischen Beton in eine leere Schalung gießen.</summary>
    private bool PourConcrete(PlayerSession s, BlockPos pos, ushort fresh)
    {
        ushort now = (ushort)(GardenIds.Poured + fresh - GardenIds.Fresh);
        s.Inventory.Take(s.Inventory.Selected, 1);
        SetSteamBlock(pos, now);
        StartBlockTimer(pos, now, TimerHours(now));
        SendInventory(s);
        EmitSound(Sound.ScoopPour, pos.Center, 1, 0.7f);
        return true;
    }

    /// <summary>Ausschalen: Die Bretter kommen zurück, stehen bleibt der Beton mit ihren Abdrücken.</summary>
    private bool StripForm(PlayerSession s, BlockPos pos, ushort block)
    {
        SetSteamBlock(pos, (ushort)(GardenIds.Boarded + block - GardenIds.Cured));
        GiveOrDrop(s, new ItemStack(GardenIds.Formwork, 1), pos.Center);
        EmitSound(Sound.BreakWood, pos.Center, 0.6f, 1.2f);
        return true;
    }

    // ---------------- Hecke ----------------

    private static readonly (int X, int Y, int Z)[] AllAround = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];

    /// <summary>
    /// Schneiden: Ausgetriebenes wird glatt, bis zu <see cref="GardenRules.TrimBlocks"/> Blöcke auf einmal. Glattes wird niedrig; mit Umschalt schneidet man in eine zwei
    /// Blöcke hohe Hecke einen Durchgang mit Bogen.
    /// </summary>
    private bool TrimHedge(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        var form = GardenIds.FormOf(block);
        int kind = GardenIds.HedgeKind(block), cut = 0;
        if (sneak)
        {
            var top = GardenIds.IsHedge(_world.GetBlock(pos.Offset(0, 1, 0))) ? pos.Offset(0, 1, 0) : pos;
            var foot = top.Offset(0, -1, 0);
            if (form == HedgeForm.Arch || !GardenIds.IsHedge(_world.GetBlock(foot)) || GardenIds.IsHedge(_world.GetBlock(foot.Offset(0, -1, 0))) || !GardenHolds(top, GardenIds.HedgeId(kind, HedgeForm.Arch)))
                return Reply(s, "Ein Durchgang braucht eine Hecke, die zwei Blöcke hoch ist und daneben weitergeht.");
            SetSteamBlock(foot, BlockIds.Air);
            SetHedge(top, GardenIds.HedgeKind(_world.GetBlock(top)), HedgeForm.Arch);
            DropGardenFrom(top);
            cut = 4;
        }
        else if (form is HedgeForm.Wild or HedgeForm.LowWild)
            foreach (var p in Together(pos, p => _world.GetBlock(p) is var id && GardenIds.IsHedge(id) && GardenIds.FormOf(id) is HedgeForm.Wild or HedgeForm.LowWild,
                         (p, _) => [.. AllAround.Select(d => p.Offset(d.X, d.Y, d.Z))], 0, GardenRules.TrimBlocks))
            {
                ushort id = _world.GetBlock(p);
                SetHedge(p, GardenIds.HedgeKind(id), GardenIds.FormOf(id) == HedgeForm.Wild ? HedgeForm.Trimmed : HedgeForm.LowTrimmed);
                cut++;
            }
        else if (form == HedgeForm.Trimmed && !GardenIds.IsHedge(_world.GetBlock(pos.Offset(0, 1, 0))))
        {
            SetHedge(pos, kind, HedgeForm.LowTrimmed);
            cut = 1;
        }
        else return true;
        WearSelected(s);
        for (int i = 0; i < cut; i++)
            if (_rng.NextDouble() < 0.5) DropFromBlock(pos, new ItemStack(_rng.NextDouble() < 0.6 ? Trees.Def(GardenIds.HedgeTrees[kind]).Leaves : ItemIds.Stick, 1));
        SendInventory(s);
        EmitSound(Sound.Reap, pos.Center, 1, 1.25f);
        return true;
    }

    private void SetHedge(BlockPos pos, int kind, HedgeForm form)
    {
        ushort id = GardenIds.HedgeId(kind, form);
        SetSteamBlock(pos, id);
        if (TimerHours(id) is var hours and > 0) StartBlockTimer(pos, id, hours);
    }

    // ---------------- Kletterpflanzen ----------------

    /// <summary>Einpflanzen, ernten, zurückschneiden.</summary>
    private bool UseFrame(PlayerSession s, BlockPos pos, ushort block, ushort hand)
    {
        int growth = GardenIds.GrowthOf(block), climber = GardenIds.ClimberOf(growth), stage = GardenIds.StageOf(growth);
        if (GardenIds.IsSeedling(hand))
        {
            if (growth > 0) return true;
            if (GardenIds.IsPergolaBeam(block) || !Soil.CanPlant(_world.GetBlock(pos.Offset(0, -1, 0)))) return Reply(s, "Die Pflanze braucht unter dem Gitter oder Pfosten Erde zum Wurzeln.");
            s.Inventory.Take(s.Inventory.Selected, 1);
            SetFrame(pos, block, GardenIds.Growth(hand - GardenIds.Seedling, 1));
            SendInventory(s);
            EmitSound(Sound.Pluck, pos.Center, 1, 0.8f);
            return true;
        }
        if (climber < 0) return false;
        if (GardenRules.CutsHedges(hand)) // ein Ableger, die Ranke treibt wieder aus
        {
            if (ElectricItems.IsEmpty(s.Inventory.SelectedStack)) return Reply(s, "Der Akku ist leer.");
            if (stage > 1) GiveOrDrop(s, new ItemStack((ushort)(GardenIds.Seedling + climber), 1), pos.Center, send: false);
            SetFrame(pos, block, stage > 1 ? GardenIds.Growth(climber, stage - 1) : 0);
            WearSelected(s);
            SendInventory(s);
            EmitSound(Sound.Reap, pos.Center, 1, 1.35f);
            return true;
        }
        if (climber != 4 || stage < GardenIds.Stages || hand != 0 && BlockRegistry.Exists(hand)) return false;
        GiveOrDrop(s, new ItemStack(ItemIds.Grapes, _rng.Next(3, 7)), pos.Center);
        SetFrame(pos, block, GardenIds.Growth(climber, GardenIds.Stages - 1));
        EmitSound(Sound.Pluck, pos.Center, 1, 0.92f);
        return true;
    }

    private void SetFrame(BlockPos pos, ushort block, int growth)
    {
        ushort id = GardenIds.WithGrowth(block, growth);
        SetSteamBlock(pos, id);
        if (TimerHours(id) is var hours and > 0) StartBlockTimer(pos, id, hours);
    }

    /// <summary>Wohin eine Kletterpflanze von hier aus greift: am Gitter nach oben und zur Seite, am Pfosten hinauf, über die Balken.</summary>
    private IEnumerable<BlockPos> FramesBeside(BlockPos pos)
    {
        foreach (var (x, y, z) in AllAround)
            if (pos.Offset(x, y, z) is var p && GardenIds.IsFrame(_world.GetBlock(p))) yield return p;
        if (GardenIds.IsTrellis(_world.GetBlock(pos)))
            foreach (var (x, z) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)]) // vom Gitter an der Wand auf den Balken darüber, der davor beginnt
                if (pos.Offset(x, 1, z) is var p && GardenIds.IsPergolaBeam(_world.GetBlock(p))) yield return p;
    }

    // ---------------- Zeitgeber ----------------

    /// <summary>Spielstunden bis zur nächsten Verwandlung, 0 = keine (aus <see cref="TimerHours"/>).</summary>
    private double GardenHours(ushort id)
    {
        if (!GardenIds.Is(id)) return 0;
        double rate = System.Math.Max(0.01, _info.Settings.SaplingGrowthRate), day = 24 / rate * (0.8 + _rng.NextDouble() * 0.4);
        if (GardenIds.IsFresh(id) || GardenIds.IsPoured(id)) return GardenRules.CureHours;
        if (GardenIds.IsHedge(id))
            return GardenIds.FormOf(id) switch
            {
                HedgeForm.Young => GardenRules.YoungDays * day,
                HedgeForm.LowWild => GardenRules.LowDays * day,
                HedgeForm.Trimmed or HedgeForm.LowTrimmed => GardenRules.NeatDays * day,
                _ => 0,
            };
        if (GardenIds.IsFrame(id) && GardenIds.GrowthOf(id) is var g and > 0) return (GardenIds.StageOf(g) < GardenIds.Stages ? GardenRules.ClimbDays : GardenRules.SpreadDays) * day;
        return 0;
    }

    /// <summary>Aus <see cref="BlockTimerDone"/>.</summary>
    private void GardenTimerDone(BlockPos pos, ushort block, double temperature)
    {
        if (GardenIds.IsFresh(block))
        {
            SetSteamBlock(pos, (ushort)(GardenIds.Smooth + block - GardenIds.Fresh));
            return;
        }
        if (GardenIds.IsPoured(block))
        {
            SetSteamBlock(pos, (ushort)(GardenIds.Cured + block - GardenIds.Poured));
            return;
        }
        if (temperature < GardenRules.GrowTemperature)
        {
            StartBlockTimer(pos, block, 12);
            return;
        }
        if (GardenIds.IsHedge(block))
        {
            SetHedge(pos, GardenIds.HedgeKind(block), GardenIds.FormOf(block) is HedgeForm.Young or HedgeForm.LowTrimmed ? HedgeForm.LowWild : HedgeForm.Wild);
            return;
        }
        int growth = GardenIds.GrowthOf(block), climber = GardenIds.ClimberOf(growth), stage = GardenIds.StageOf(growth);
        if (climber < 0) return;
        if (stage < GardenIds.Stages)
        {
            SetFrame(pos, block, growth + 1);
            return;
        }
        // Ausgewachsen: Sie greift auf das nächste leere Stück; ist keines mehr da, ruht der Zeitgeber, bis jemand eines dazubaut
        var free = FramesBeside(pos).Where(p => GardenIds.GrowthOf(_world.GetBlock(p)) == 0).ToList();
        if (free.Count == 0) return;
        var to = free[_rng.Next(free.Count)];
        SetFrame(to, _world.GetBlock(to), GardenIds.Growth(climber, 1));
        if (free.Count > 1) StartBlockTimer(pos, block, GardenHours(block));
    }

    // ---------------- Wasser ----------------

    private void SetWell(BlockContainer well, int liters)
    {
        well.Slots[0] = liters > 0 ? new ItemStack(ItemIds.WaterLiquid, liters) : ItemStack.Empty;
        well.Timer = GameHours;
    }

    /// <summary>Eimer und Gießkanne an Brunnen und Regentonne; in die Tonne kann man auch gießen.</summary>
    private bool UseTank(PlayerSession s, BlockPos pos, ushort block, ushort hand)
    {
        bool pump = VariantIds.IsPump(block), well = pump || GardenIds.IsWell(block); // die Schwengelpumpe ist ein Brunnen mit eigenen Zahlen (Content/Variants)
        var foot = !pump && well && block >= GardenIds.WellTop ? pos.Offset(0, -1, 0) : pos;
        if (ContainerAt(foot) is not { } c || c.Kind != (well ? GardenIds.WellKind : GardenIds.RainBarrelKind)) return false;
        int liters = pump ? VariantBlocks.PumpLevel(c.Slots[0].Count, c.Timer, GameHours) : well ? GardenRules.WellLevel(c.Slots[0].Count, c.Timer, GameHours) : c.Slots[0].Count;
        void Now(int left)
        {
            if (well) SetWell(c, left);
            else c.Slots[0] = left > 0 ? new ItemStack(ItemIds.WaterLiquid, left) : ItemStack.Empty;
            UpdateViewers(c);
            SendInventory(s);
        }
        string Level(int now) => pump ? $"Im Rohr der Pumpe stehen {now} l Wasser." : well ? $"Im Brunnen stehen {now} l Wasser." : $"In der Regentonne sind {now} von {GardenRules.BarrelLiters} l Wasser.";
        string Dry() => pump ? "Die Pumpe zieht Luft, das Grundwasser läuft nach." : well ? "Der Brunnen ist leer, das Grundwasser läuft nach." : "Die Regentonne ist leer.";
        if (WaterCans.Holds(hand) && WaterCans.HasRoom(s.Inventory.SelectedStack))
        {
            if (liters < 1) return Reply(s, Dry());
            s.Inventory.SetSlot(s.Inventory.Selected, WaterCans.Filled(s.Inventory.SelectedStack));
            Now(System.Math.Max(0, liters - 2));
            if (pump) SwingPump(foot, block);
            EmitSound(Sound.BucketFill, foot.Center, 0.8f, 1.25f);
            return true;
        }
        if (hand == ItemIds.Bucket)
        {
            int take = System.Math.Min(LitersPerClick(s), liters);
            if (take < 1) return Reply(s, Dry());
            SwapOneHeld(s, Barrels.Bucket(ItemIds.WaterLiquid, take));
            Now(liters - take);
            if (pump) SwingPump(foot, block);
            else if (well) EmitSound(Sound.PressCreak, foot.Center, 0.6f, 1.3f);
            EmitSound(Sound.BucketFill, foot.Center);
            return Reply(s, Level(liters - take));
        }
        if (hand == ItemIds.BucketWater && !well)
        {
            var bucket = s.Inventory.SelectedStack;
            int put = System.Math.Min(System.Math.Min(Barrels.LitersIn(bucket), LitersPerClick(s)), GardenRules.BarrelLiters - liters);
            if (put < 1) return Reply(s, "Die Regentonne ist voll.");
            SwapOneHeld(s, Barrels.Left(bucket, Barrels.LitersIn(bucket) - put));
            Now(liters + put);
            EmitSound(Sound.Pour, foot.Center);
            return Reply(s, Level(liters + put));
        }
        if (hand == 0 || !BlockRegistry.Exists(hand))
        {
            int area = well ? 0 : GardenRules.RoofArea(_world, foot);
            return Reply(s, Level(liters) + (well ? "" : area == 0 ? " Ohne Fallrohr und freien Himmel kommt kein Regen hinein." : $" Regen läuft von {area} {(area == 1 ? "Block" : "Blöcken")} Fläche hinein."));
        }
        return false;
    }

    // ---------------- Grill ----------------

    /// <summary>Wie weit die Stücke auf dem Rost sind (Sekunden je Platz). Nach einem Neustart fangen sie von vorn an.</summary>
    private readonly Dictionary<BlockPos, double[]> _grilled = new();

    private bool UseGrill(PlayerSession s, BlockPos pos, bool sneak)
    {
        if (ContainerAt(pos) is not { } c || c.Kind != GardenIds.GrillKind) return false;
        var held = s.Inventory.SelectedStack;
        ushort hand = held.IsEmpty ? (ushort)0 : held.Id;
        if (hand is BlockIds.Torch or BlockIds.TorchUnlit or ItemIds.FireDrill) return false; // Anzünden durch Halten
        if (GardenRules.GrillBurns(hand))
        {
            var fuel = c.Slots[GardenRules.GrillFuelSlot];
            if (!fuel.IsEmpty && fuel.Id != hand) return Reply(s, "Im Kessel liegt schon anderer Brennstoff.");
            int put = System.Math.Min(s.UseMany ? held.Count : 1, GardenRules.GrillFuelMost - fuel.Count);
            if (put < 1) return Reply(s, "Mehr passt nicht unter den Rost.");
            c.Slots[GardenRules.GrillFuelSlot] = new ItemStack(hand, fuel.Count + put);
            s.Inventory.Take(s.Inventory.Selected, put);
            SendInventory(s);
            EmitPut(hand, pos.Center);
            return true;
        }
        if (GardenRules.Grills(hand))
        {
            int at = Enumerable.Range(0, GardenRules.GrillPlaces).FirstOrDefault(i => c.Slots[i].IsEmpty, -1);
            if (at < 0) return Reply(s, "Der Rost ist voll.");
            c.Slots[at] = held.WithCount(1);
            Grilling(pos)[at] = 0;
            s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
            EmitPut(hand, pos.Center);
            if (c.Timer > 0) EmitSound(Sound.HissShort, pos.Center, 0.6f, 1.2f);
            else if (c.Slots.Take(GardenRules.GrillPlaces).Count(x => !x.IsEmpty) == 1) Reply(s, c.Slots[GardenRules.GrillFuelSlot].IsEmpty ? "Es fehlt noch Holzkohle." : "Der Grill ist noch nicht an: mit Fackel oder Feuerbohrer anzünden.");
            return true;
        }
        if (hand != 0 && BlockRegistry.Exists(hand) && !sneak) return Reply(s, "Das gehört nicht auf den Grill.");
        // Wegnehmen: erst Gares, dann was noch roh ist, zuletzt (mit Umschalt) die Kohle
        int from = Enumerable.Range(0, GardenRules.GrillPlaces).Where(i => !c.Slots[i].IsEmpty).OrderBy(i => GardenRules.Grills(c.Slots[i].Id)).ThenBy(i => i).FirstOrDefault(-1);
        if (from < 0 && sneak && !c.Slots[GardenRules.GrillFuelSlot].IsEmpty) from = GardenRules.GrillFuelSlot;
        if (from < 0) return Reply(s, c.Timer > 0 ? "Die Glut ist bereit." : c.Slots[GardenRules.GrillFuelSlot].IsEmpty ? "Der Grill braucht Holzkohle." : $"Unter dem Rost liegen {c.Slots[GardenRules.GrillFuelSlot].Count} Stück Brennstoff.");
        var taken = c.Slots[from];
        c.Slots[from] = ItemStack.Empty;
        GiveOrDrop(s, taken, pos.Center);
        EmitPut(taken.Id, pos.Center, taken: true);
        return true;
    }

    private double[] Grilling(BlockPos pos) => _grilled.TryGetValue(pos, out var done) ? done : _grilled[pos] = new double[GardenRules.GrillPlaces];

    /// <summary>Aus <see cref="Ignite"/>: Wahr, wenn der Grill jetzt brennt.</summary>
    private bool LightGrill(PlayerSession s, BlockContainer c)
    {
        var fuel = c.Slots[GardenRules.GrillFuelSlot];
        if (fuel.IsEmpty) return !Reply(s, "Unter dem Rost liegt keine Holzkohle.");
        if (Wet(c.Pos)) return !Reply(s, "Im Regen geht er nicht an. Ein offener Sonnenschirm hält ihn trocken.");
        BurnGrill(c);
        return true;
    }

    private void BurnGrill(BlockContainer c)
    {
        var fuel = c.Slots[GardenRules.GrillFuelSlot];
        c.Slots[GardenRules.GrillFuelSlot] = fuel.WithCount(fuel.Count - 1);
        c.Timer = GardenRules.GrillCharcoalSeconds * FireRules.FuelSeconds(fuel.Id) / FireRules.FuelSeconds(ItemIds.Charcoal);
        SetGrill(c, true);
    }

    /// <summary>Für den Probelauf: der Grill brennt, wenn Kohle darin liegt.</summary>
    public void LightGrillForTest(BlockPos pos) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { } c && c.Kind == GardenIds.GrillKind && !c.Slots[GardenRules.GrillFuelSlot].IsEmpty) BurnGrill(c);
    });

    private void SetGrill(BlockContainer c, bool lit)
    {
        ushort now = _world.GetBlock(c.Pos), want = (ushort)(GardenIds.Grill + GardenIds.Facing(now) + (lit ? 4 : 0));
        if (now != want) SetSteamBlock(c.Pos, want);
    }

    private bool Wet(BlockPos pos) => WeatherAt(pos.X, pos.Y, pos.Z).Raining && Weather.UnderSky(_world, pos.X, pos.Y, pos.Z) && !GardenRules.UnderParasol(_world, pos);

    private void TickGrill(BlockContainer c, double dt)
    {
        if (c.Timer <= 0) return;
        c.Timer -= dt;
        var done = Grilling(c.Pos);
        for (int i = 0; i < GardenRules.GrillPlaces; i++)
        {
            ushort id = c.Slots[i].Id;
            if (c.Slots[i].IsEmpty || !GardenRules.Grills(id)) continue;
            if ((done[i] += dt) < GardenRules.GrillSeconds(id)) continue;
            done[i] = 0;
            c.Slots[i] = new ItemStack(Cooking.Single(id).Output, 1);
            EmitSound(Sound.HissShort, c.Pos.Center, 0.5f, 1.3f);
        }
        if (c.Timer > 0 && !(Wet(c.Pos) && _rng.NextDouble() < dt / 20)) return;
        bool wet = c.Timer > 0;
        c.Timer = 0;
        if (!wet && !c.Slots[GardenRules.GrillFuelSlot].IsEmpty) BurnGrill(c);
        else
        {
            SetGrill(c, false);
            if (wet) EmitSound(Sound.HissLong, c.Pos.Center, 0.7f, 1);
            else if (_rng.NextDouble() < 0.5) DropFromBlock(c.Pos, new ItemStack(ItemIds.WoodAsh, 1));
        }
    }

    // ---------------- Briefkasten ----------------

    /// <summary>Wer ihn aufgestellt hat, öffnet ihn; alle anderen werfen ein, was sie in der Hand haben.</summary>
    private bool UseMailbox(PlayerSession s, BlockPos pos, ushort block)
    {
        if (ContainerAt(pos) is not { } c || c.Kind != GardenIds.MailboxKind) return false;
        if (OwnsMailbox(s, c))
        {
            if (c.Text.Length == 0) NameMailbox(c, s.Name);
            UseContainer(s, pos);
            return true;
        }
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty) return Reply(s, $"Der Briefkasten gehört {c.Text}. Nimm in die Hand, was du einwerfen willst.");
        var rest = held.WithCount(s.UseMany ? held.Count : 1);
        int before = rest.Count;
        rest = c.Insert(rest);
        if (rest.Count == before) return Reply(s, "Der Briefkasten ist voll.");
        s.Inventory.Take(s.Inventory.Selected, before - rest.Count);
        SendInventory(s);
        UpdateViewers(c);
        ShowMail(c);
        EmitSound(Sound.LidClose, pos.Center, 0.6f, 1.5f);
        return Reply(s, $"Eingeworfen bei {c.Text}.");
    }

    /// <summary>Der Name steht vorn auf dem Schild und reist wie der Text eines Schilds.</summary>
    private void NameMailbox(BlockContainer c, string name)
    {
        c.Text = name;
        SendToAll(new SignTextMsg(c.Pos, name));
    }

    private static bool OwnsMailbox(PlayerSession s, BlockContainer c) => c.Text.Length == 0 || c.Text.Equals(s.Name, StringComparison.OrdinalIgnoreCase);

    /// <summary>Das Fähnchen steht, solange etwas darin liegt.</summary>
    private void ShowMail(BlockContainer c)
    {
        ushort id = _world.GetBlock(c.Pos);
        if (GardenIds.IsMailbox(id) && GardenIds.HasMail(id) == c.Slots.All(x => x.IsEmpty)) SetSteamBlock(c.Pos, (ushort)(GardenIds.Mailbox + (id - GardenIds.Mailbox ^ 4)));
    }

    // ---------------- Takt ----------------

    /// <summary>Bruchteile eines Liters, die noch nicht in der Tonne zählen, und die zuletzt vermessene Dachfläche.</summary>
    private readonly Dictionary<BlockPos, (double Part, int Area, long Seen)> _rain = new();

    internal void GardenTick()
    {
        double dt = _options.FireSpeed / TicksPerSecond;
        bool second = _tickCount % TicksPerSecond == 0;
        foreach (var c in _containers.Values.Where(c => c.Kind is GardenIds.GrillKind or GardenIds.MailboxKind or GardenIds.RainBarrelKind).ToList())
        {
            if (!_world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z) || ContainerRules.KindOf(_world.GetBlock(c.Pos)) != c.Kind) continue;
            if (c.Kind == GardenIds.GrillKind) TickGrill(c, dt);
            else if (second && c.Kind == GardenIds.MailboxKind) ShowMail(c);
            else if (second) CatchRain(c);
        }
    }

    /// <summary>In solchen Schritten (Spielstunden) holt die Tonne nach, was in der Zwischenzeit fiel, höchstens so viele davon.</summary>
    private const double RainStep = 0.5;
    private const int MostRainSteps = 3000;

    /// <summary>
    /// Fängt den Regen seit dem letzten Mal auf (der Zeitpunkt steht im Behälter und wird gespeichert): wach jede Sekunde ein wenig, nach dem Schlafen oder
    /// wenn lange niemand in der Nähe war, Schritt für Schritt nach dem Wetter, das es hier wirklich gab.
    /// </summary>
    private void CatchRain(BlockContainer c)
    {
        double now = GameHours, from = c.Timer;
        c.Timer = now;
        if (from <= 0 || from >= now || c.Slots[0].Count >= GardenRules.BarrelLiters) return;
        from = System.Math.Max(from, now - MostRainSteps * RainStep);
        double fell = 0;
        var (part, area, seen) = _rain.GetValueOrDefault(c.Pos, (0, 0, -1));
        while (from < now)
        {
            double to = System.Math.Min(now, from + RainStep), day = (from + to) / 48;
            _stepCalendar ??= new Time.GameCalendar(_calendar.DayLengthMinutes, _calendar.DaysPerMonth);
            _stepCalendar.TotalDays = day;
            var weather = SkyAt(c.Pos.X, c.Pos.Z, day, AirTemperatureForTest ?? _climate.Temperature(c.Pos.X, c.Pos.Y, c.Pos.Z, _stepCalendar));
            if (weather.Raining) fell += weather.Precipitation * (to - from);
            from = to;
        }
        if (fell <= 0) return;
        if (seen < 0 || _tickCount - seen > 5 * TicksPerSecond) (area, seen) = (GardenRules.RoofArea(_world, c.Pos), _tickCount);
        part += fell * GardenRules.RainLitersPerHour * area;
        int whole = (int)System.Math.Min(part, GardenRules.BarrelLiters);
        _rain[c.Pos] = (part - (int)part, area, seen);
        if (whole > 0) c.Slots[0] = new ItemStack(ItemIds.WaterLiquid, System.Math.Min(GardenRules.BarrelLiters, c.Slots[0].Count + whole));
    }

    // ---------------- Abbauen ----------------

    /// <summary>Die andere Hälfte von Brunnen und Sonnenschirm geht mit; eine Schiebetür ohne Gegenseite läuft wieder nach links.</summary>
    private void RemoveGardenPartner(BlockPos pos, ushort removed)
    {
        if (GardenIds.IsWell(removed) || GardenIds.IsParasol(removed))
        {
            bool top = GardenIds.IsWell(removed) ? removed >= GardenIds.WellTop : GardenIds.IsParasolTop(removed);
            var other = pos.Offset(0, top ? -1 : 1, 0);
            ushort there = _world.GetBlock(other);
            if (there == 0 || GardenIds.ItemOf(there) != GardenIds.ItemOf(removed)) return;
            SetSteamBlock(other, BlockIds.Air);
            if (!top) return;
            _containers.Remove(other);
            DropFromBlock(other, new ItemStack(GardenIds.ItemOf(removed), 1));
        }
    }

    /// <summary>Nach jedem Entfernen: was an diesem Block hing oder auf ihm wuchs, fällt herunter.</summary>
    private void DropGardenFrom(BlockPos gone)
    {
        var look = new Queue<BlockPos>();
        void Near(BlockPos p)
        {
            for (int f = 0; f < 4; f++)
            {
                var (x, z) = Facings.Dir(f);
                for (int i = 1; i <= GardenRules.BeamReach; i++) look.Enqueue(p.Offset(x * i, 0, z * i));
                look.Enqueue(p.Offset(x + Facings.Dir(f + 1).X, 0, z + Facings.Dir(f + 1).Z));
                look.Enqueue(p.Offset(x, 1, z)); // Balken, der vom Pfosten eben weg war
                look.Enqueue(p.Offset(x, -1, z));
            }
            look.Enqueue(p.Offset(0, -1, 0));
            look.Enqueue(p.Offset(0, 1, 0));
        }
        Near(gone);
        for (int guard = 0; look.Count > 0 && guard < 4000; guard++)
        {
            var at = look.Dequeue();
            ushort id = _world.GetBlock(at);
            if (!GardenIds.OnWall(id) && !GardenIds.IsPergola(id) && !GardenIds.IsHedge(id) || GardenHolds(at, id)) continue;
            SetSteamBlock(at, BlockIds.Air);
            foreach (var drop in BlockDrops.Roll(id, null, _rng)) DropFromBlock(at, drop);
            Near(at);
        }
    }
}
