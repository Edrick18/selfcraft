using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Paket Epochs am Server: was die Akkugeräte über den getroffenen Block hinaus tun. Jeder Block kostet einen Schlag Ladung, mit Schleichen bleibt es bei dem
/// einen. Winkelschleifer und Kernbohrer brauchen dazu eine Scheibe oder Krone im Gepäck.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Die getroffene Seite, solange der Block noch steht (weg von ihr), für Spaten und Kernbohrer.</summary>
    private (int X, int Y, int Z)? EpochAhead(PlayerSession s, BlockPos pos, ushort block)
    {
        var held = s.Inventory.SelectedStack;
        if (s.Sneaking || held.Id is not (EpochIds.Spade or EpochIds.CoreDrill) || ElectricItems.IsEmpty(held)) return null;
        if (held.Id == EpochIds.Spade ? !EpochTools.Digs(block) : !ElectricItems.Drills(block)) return null;
        return HitInto(s, pos);
    }

    /// <summary>Wohin der Blick in den Block hineingeht, null, wenn er ihn nicht trifft.</summary>
    private (int X, int Y, int Z)? HitInto(PlayerSession s, BlockPos pos)
    {
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0);
        foreach (var look in (Vec3d[])[Hunting.Direction(s.Yaw, s.Pitch), pos.Center - eye])
            if (VoxelRaycast.Cast(_world, eye, look, ReachDistance + 1, VoxelRaycast.IsSelectable, fit: true) is { } hit && hit.Block == pos
                && (hit.NormalX, hit.NormalY, hit.NormalZ) != (0, 0, 0))
                return (-hit.NormalX, -hit.NormalY, -hit.NormalZ);
        return null;
    }

    /// <summary>Der Winkelschleifer trennt den Felsblock ganz heraus, wenn eine Scheibe da ist. Sonst zerfällt er wie unter der Spitzhacke.</summary>
    private bool CutsWhole(PlayerSession s, ushort block) =>
        s.Inventory.SelectedStack is { Id: EpochIds.Grinder } g && !ElectricItems.IsEmpty(g) && BlockDrops.RockOf(block) != 0 && SpendDisc(s);

    /// <summary>Nach dem getroffenen Block: der Rest der Fläche, des Lochs, der Wiese; und Schrott aus altem Metall.</summary>
    private void EpochWork(PlayerSession s, BlockPos pos, ushort block, ToolInfo? tool, (int X, int Y, int Z)? ahead)
    {
        switch (tool?.Form)
        {
            case ToolForm.PowerSpade when ahead is { } into: DigFace(s, pos, into); break;
            case ToolForm.CoreDrill when ahead is { } into: BoreCore(s, pos, into); break;
            case ToolForm.Brushcutter when !s.Sneaking && EpochTools.Mows(block): MowAround(s, pos); break;
            case ToolForm.Grinder when EpochTools.IsScrapMetal(block) && SpendDisc(s): CutScrap(pos, block); break;
        }
    }

    /// <summary>Ein Block, der einem Akkugerät zusätzlich zum Opfer fällt: geschützt, verstärkt und außerhalb der Welt bleibt er stehen.</summary>
    private bool EpochMay(PlayerSession s, BlockPos p) =>
        WorldConstants.IsInsideHeight(p.Y) && !TradeForbids(s, p) && ClaimAllows(s, p, ClaimRight.All) && !Reinforced(p);

    /// <summary>Akkuspaten: die Fläche von 3 × 3 Blöcken um den Treffer, quer zur Grabrichtung.</summary>
    private void DigFace(PlayerSession s, BlockPos hit, (int X, int Y, int Z) into)
    {
        for (int a = -1; a <= 1; a++)
        for (int b = -1; b <= 1; b++)
        {
            if (a == 0 && b == 0) continue;
            var p = into.X != 0 ? hit.Offset(0, a, b) : into.Y != 0 ? hit.Offset(a, 0, b) : hit.Offset(a, b, 0);
            if (ItemRegistry.Tool(s.Inventory.SelectedStack) is not { Form: ToolForm.PowerSpade } tool) return; // leer
            ushort id = _world.GetBlock(p);
            if (!EpochTools.Digs(id) || !EpochMay(s, p)) continue;
            ushort left = LeftBehind(p, id);
            _world.SetByPlayer(p, left);
            BroadcastBlock(p, left);
            DropContainerContents(p);
            foreach (var drop in BlockDrops.Roll(id, tool, _rng)) DropFromBlock(p, drop);
            WearSelected(s);
            if (left != BlockIds.Construct) DropStanding(p, id);
        }
    }

    /// <summary>Kernbohrer: geradeaus durch jedes gewachsene Gestein und Erz, auch wenn die Art wechselt. Ohne Krone kommt er nicht weiter.</summary>
    private void BoreCore(PlayerSession s, BlockPos hit, (int X, int Y, int Z) into)
    {
        if (!HasSpare(s, EpochIds.DiamondCrown))
        {
            Reply(s, "Tief bohrt er nur mit einer Diamantbohrkrone im Gepäck.");
            return;
        }
        for (int i = 1; i <= EpochTools.CoreDepth; i++)
        {
            var p = hit.Offset(into.X * i, into.Y * i, into.Z * i);
            ushort id = _world.GetBlock(p);
            if (ItemRegistry.Tool(s.Inventory.SelectedStack) is not { Form: ToolForm.CoreDrill } tool || !ElectricItems.Drills(id) || !EpochMay(s, p)
                || !BlockDrops.CanHarvest(BlockRegistry.Get(id), tool) || !HasGrown(p, id) || !Spend(s, EpochIds.DiamondCrown, EpochPack.HolesPerCrown)) return;
            RemoveBlock(p);
            foreach (var drop in BlockDrops.Roll(id, tool, _rng)) DropFromBlock(p, drop);
            WearSelected(s);
        }
    }

    /// <summary>Freischneider: alles Schnittreife im Umkreis, auch eine Stufe höher und tiefer. Was noch wächst, bleibt stehen.</summary>
    private void MowAround(PlayerSession s, BlockPos hit)
    {
        const int r = EpochTools.BrushReach;
        foreach (var p in from dx in Enumerable.Range(-r, 2 * r + 1)
                          from dz in Enumerable.Range(-r, 2 * r + 1)
                          from dy in (int[])[0, -1, 1]
                          where (dx, dy, dz) != (0, 0, 0) && dx * dx + dz * dz <= r * r + 1
                          orderby dx * dx + dz * dz
                          select hit.Offset(dx, dy, dz))
        {
            if (ItemRegistry.Tool(s.Inventory.SelectedStack) is not { Form: ToolForm.Brushcutter } tool) return;
            ushort id = _world.GetBlock(p);
            if (!EpochTools.Mows(id) || !EpochMay(s, p)) continue;
            _world.SetByPlayer(p, BlockIds.Air);
            BroadcastBlock(p, BlockIds.Air);
            foreach (var drop in RollHarvest(p, id, tool)) DropFromBlock(p, drop);
            CutGrass(p, id, tool);
            CutCattail(p, id);
            WearSelected(s);
        }
    }

    /// <summary>Altes Metall aus einer Ruine: immer Schrott, manchmal ein brauchbares Teil.</summary>
    private void CutScrap(BlockPos pos, ushort block)
    {
        DropFromBlock(pos, new ItemStack(FurnishIds.MetalScrap, 1 + _rng.Next(2)));
        if (_rng.NextDouble() < EpochPack.PartChance) DropFromBlock(pos, new ItemStack(FurnishIds.MetalParts, 1));
    }

    /// <summary>Akkuschrauber: mit Schleichen eine Maschine auf der Stelle eine Vierteldrehung weiter. Inhalt und Einstellungen bleiben.</summary>
    private bool UseDriver(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        if (ElectricItems.IsEmpty(s.Inventory.SelectedStack)) return Reply(s, "Der Akku ist leer.");
        if (!sneak || !EpochTools.CanSpin(block)) return UseWrench(s, pos, block, sneak);
        ushort next = EpochTools.Spun(block);
        _world.SetByPlayer(pos, next);
        BroadcastBlock(pos, next);
        WearSelected(s);
        EmitSound(Sound.DriverWhir, pos.Center, 0.7f);
        return true;
    }

    // ---------------- Scheiben und Kronen ----------------

    private static bool HasSpare(PlayerSession s, ushort item) => s.Inventory.CountOf(item) > 0;

    /// <summary>Eine Schleifscheibe, sonst die Diamantscheibe; ohne beide eine Nachricht.</summary>
    private bool SpendDisc(PlayerSession s) =>
        Spend(s, EpochIds.GrindingDisc, EpochPack.CutsPerDisc) || Spend(s, EpochIds.DiamondDisc, EpochPack.CutsPerDiamondDisc)
        || !Reply(s, "Zum Trennen fehlt eine Schleifscheibe im Gepäck.");

    /// <summary>Nach <paramref name="uses"/> Schnitten ist ein Stück verbraucht. False, wenn keines da ist. Wer sich neu anmeldet, beginnt mit einem frischen.</summary>
    private bool Spend(PlayerSession s, ushort item, int uses)
    {
        if (!HasSpare(s, item)) return false;
        int used = s.SpareUses.GetValueOrDefault(item) + 1;
        s.SpareUses[item] = used >= uses ? 0 : used;
        if (used < uses) return true;
        if (!s.Inventory.TakeOneOf(item, out _)) return false;
        SendInventory(s);
        Reply(s, $"{ItemRegistry.Get(item).Name} verbraucht.");
        return true;
    }
}
