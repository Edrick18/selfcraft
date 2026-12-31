using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Gruppe „Zweite Ausführungen“ (<see cref="LateIds"/>): Leuchtfarbe und Leuchter setzen und schalten, die vier Betten mit eigenem Können, Betäubung durch den
/// Elektroschlagstock, der weite Schnitt der Machete. Aufgerufen aus GameServer.Modern.cs, .Sleep.cs, .Life.cs und .Creatures.cs.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Setzen und Benutzen ----------------

    private bool UseLate(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (BlockRegistry.IsStillWater(id) && s.Inventory.SelectedStack.Id == LateIds.AirMattress) // aufs Wasser gezielt: Das Spiel meldet den Wasserblock
        {
            while (BlockRegistry.IsStillWater(_world.GetBlock(pos.Offset(0, 1, 0)))) pos = pos.Offset(0, 1, 0);
            HandlePlace(s, pos.Offset(0, 1, 0), (byte)s.Inventory.Selected, 2, default);
            return true;
        }
        if (sneak || !LateIds.Is(id) || Modern.KindAt(id)?.First != LateIds.Candlestick) return false;
        bool lit = !Modern.IsOn(id);
        SetElectricBlock(pos, id, Modern.With(id, lit));
        EmitSound(lit ? Sound.Ignite : Sound.Breath, pos.Center, lit ? 0.35f : 0.5f, lit ? 1.5f : 1.6f); // wie bei jeder Kerze
        return true;
    }

    private bool PlaceLate(BlockPos pos, ushort item, byte face, ref ushort? id, ref string refusal)
    {
        if (!LateIds.IsPaint(item)) return false;
        id = null;
        refusal = "Leuchtfarbe braucht eine feste Fläche.";
        for (int k = -1; k < 6; k++) // die angeklickte Seite, sonst irgendeine
        {
            int f = k < 0 ? face : k;
            if (f is < 0 or > 5) continue;
            var patch = (ushort)(LateIds.GlowPaint + f);
            if (Lamps.Solid(_world, LateBlocks.PaintedOn(pos, patch), side: f is not (2 or 3))) { id = patch; return true; }
        }
        return true;
    }

    /// <summary>Ist der Block hinter einem Farbfleck weg, blättert er ab.</summary>
    private void DropPaintFrom(BlockPos pos)
    {
        for (int f = 0; f < 6; f++)
        {
            var patch = (ushort)(LateIds.GlowPaint + f);
            var back = LateBlocks.PaintedOn(pos, patch);
            var at = new BlockPos(2 * pos.X - back.X, 2 * pos.Y - back.Y, 2 * pos.Z - back.Z);
            if (_world.GetBlock(at) != patch || Lamps.Solid(_world, pos, side: f is not (2 or 3))) continue;
            _world.SetByPlayer(at, BlockIds.Air);
            BroadcastBlock(at, BlockIds.Air);
            DropFromBlock(at, new ItemStack(LateIds.GlowPaint, 1));
        }
    }

    // ---------------- Betten ----------------

    /// <summary>Die Luftmatratze darf auch auf stillem Wasser liegen.</summary>
    private bool FloatsHere(ushort item, BlockPos pos) => item == LateIds.AirMattress && BlockRegistry.IsStillWater(_world.GetBlock(pos.Offset(0, -1, 0)));

    private static BlockPos LateFoot(BlockPos p, ushort id)
    {
        if (!LateBlocks.IsBedHead(id)) return p;
        var (dx, dz) = Facings.Dir(Modern.FacingOf(id));
        return p.Offset(-dx, 0, -dz);
    }

    private bool LateOccupied(BlockPos foot, ushort id) =>
        _players.Values.Any(p => p.SleepPos is { } at && (at == foot || Sleeping.Partner(foot, _world.GetBlock(foot)) is { } head && at == head.Pos));

    private double LateWatts(BlockPos p, ushort id)
    {
        if (!LateBlocks.IsPoweredBed(id)) return 0;
        var foot = LateFoot(p, id);
        if (OtherPartPlugged(foot, p)) return 0;
        bool used = LateOccupied(foot, id);
        return LateBlocks.IsMassage(id) ? used ? LateBlocks.MassageWatts : LateBlocks.MassageIdleWatts : used ? LateBlocks.CapsuleWatts : LateBlocks.CapsuleIdleWatts;
    }

    private void ServeLate(BlockPos p, ushort id, GridShare share)
    {
        if (!LateBlocks.IsPoweredBed(id)) return;
        var foot = LateFoot(p, id);
        if (share.Got > 0 && !OtherPartPlugged(foot, p)) _bedPlug[foot] = (p, _tickCount);
        if (share.Enough) _bedPowered[foot] = _tickCount;
        SetLateBed(foot, _bedPowered.TryGetValue(foot, out long at) && Lately(at), LateOccupied(foot, id));
    }

    private void SetLateBed(BlockPos foot, bool on, bool closed)
    {
        ushort id = _world.GetBlock(foot);
        if (!LateBlocks.IsPoweredBed(id) || Sleeping.Partner(foot, id) is not { } head) return;
        ushort there = _world.GetBlock(head.Pos);
        SetElectricBlock(foot, id, LateBlocks.BedState(id, on, closed));
        if (LateBlocks.IsBedHead(there)) SetElectricBlock(head.Pos, there, LateBlocks.BedState(there, on, closed));
    }

    /// <summary>Jemand legt sich hinein oder steht auf: Die Haube der Schlafkapsel folgt sofort, auch ohne Strom (von Hand).</summary>
    private void MoveCapsuleLid(BlockPos pos, bool closed)
    {
        ushort id = _world.GetBlock(pos);
        if (!LateBlocks.IsCapsule(id) || LateBlocks.IsClosed(id) == closed) return;
        SetLateBed(LateFoot(pos, id), Modern.IsOn(id), closed);
        EmitSound(Sound.Lid, pos.Center, 0.7f, closed ? 0.9f : 1.15f);
    }

    /// <summary>Alle Betten mit Strom der Gruppe: Ob ihr Netz noch liefert, merkt <see cref="ServeLate"/> nur, solange es überhaupt eines gibt.</summary>
    private void LateRemoved(BlockPos pos, ushort removed)
    {
        _bedPlug.Remove(pos);
        _bedPowered.Remove(pos);
    }

    /// <summary>Liegt der Spieler in einer Schlafkapsel?</summary>
    private bool InCapsule(PlayerSession s) => s.SleepPos is { } pos && LateBlocks.IsCapsule(_world.GetBlock(pos));

    /// <summary>Klima unter der Haube, null ohne Strom oder in einem anderen Bett.</summary>
    private double? CapsuleAir(PlayerSession s) =>
        s.SleepPos is { } pos && _world.GetBlock(pos) is var id && LateBlocks.IsCapsule(id) && Modern.IsOn(id) ? LateBlocks.CapsuleClimate : null;

    /// <summary>Hält der Schlafplatz Regen und Schnee ab?</summary>
    private bool RoofedBed(PlayerSession s) => s.SleepPos is { } pos && _world.GetBlock(pos) is var id && (LateBlocks.IsCapsule(id) || LateBlocks.IsTent(id));

    /// <summary>Hier friert man auch in kalter Nacht nicht: Heizdecke und Schlafkapsel, wenn sie Strom haben.</summary>
    private static bool WarmBed(ushort id) => Outfit.Heats(id) || LateBlocks.IsCapsule(id) && Modern.IsOn(id);

    /// <summary>Auf dem laufenden Massagebett genügt schon ein wenig Müdigkeit.</summary>
    private static bool TiredFor(ushort bed, double tiredness) =>
        Sleeping.IsTired(tiredness) || LateBlocks.IsMassage(bed) && Modern.IsOn(bed) && tiredness > LateBlocks.NapTired;

    /// <summary>Um so viel schneller wird man hier munter.</summary>
    private double RestPace(PlayerSession s) =>
        s.SleepPos is { } pos && _world.GetBlock(pos) is var id && LateBlocks.IsMassage(id) && Modern.IsOn(id) ? LateBlocks.MassageRest : 1;

    // ---------------- Waffen ----------------

    /// <summary>
    /// Nach einem Treffer mit dem geladenen Elektroschlagstock steht das Tier eine Weile gelähmt da und schlägt auch nicht mehr zu, was es schon ausgeholt
    /// hatte. Danach ist es kurz unempfindlich, sonst käme es nie wieder zu sich.
    /// </summary>
    private void Shock(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (e.Removed || e.Health <= 0 || Clock < b.ShockAt) return;
        double seconds = LateWeapons.StunOf(def.Health);
        b.Stun = System.Math.Max(b.Stun, seconds);
        b.Swing = 0;
        b.ShockAt = Clock + seconds + LateWeapons.StunPause;
        EmitSound(Sound.StunZap, e.Body.Position + new Vec3d(0, def.Height / 2, 0));
    }

    /// <summary>Machete: Beim Schneiden von Laub, Ranken und Gestrüpp fällt gleich mit, was daneben ist. Beim Schleichen nur der eine Block.</summary>
    private void Slash(PlayerSession s, BlockPos hit, ushort first)
    {
        if (!LateWeapons.Clears(first)) return;
        int left = LateWeapons.MacheteSweep;
        foreach (var p in from dy in (int[])[0, 1, -1]
                          from dx in (int[])[0, -1, 1]
                          from dz in (int[])[0, -1, 1]
                          where (dx, dy, dz) != (0, 0, 0)
                          orderby dx * dx + dy * dy + dz * dz
                          select hit.Offset(dx, dy, dz))
        {
            if (left <= 0 || ItemRegistry.Tool(s.Inventory.SelectedStack) is not { Form: ToolForm.Machete } tool) return;
            ushort id = _world.GetBlock(p);
            if (!LateWeapons.Clears(id) || !EpochMay(s, p) || !InReach(s, p)) continue;
            TakeBlock(p, id, tool);
            WearSelected(s);
            left--;
            if (CutGrass(p, id, tool) || CutCattail(p, id)) continue; // der Stumpf bleibt stehen und wächst nach
            DropVinesBelow(p);
            DropStanding(p, id);
        }
    }

    // ---------------- Für Tests ----------------

    /// <summary>So lange steht das Tier noch gelähmt (Sekunden).</summary>
    public double StunForTest(int entityId)
    {
        double stun = 0;
        RunOnTick(() => stun = _entities.Get(entityId)?.Brain?.Stun ?? 0);
        return stun;
    }
}
