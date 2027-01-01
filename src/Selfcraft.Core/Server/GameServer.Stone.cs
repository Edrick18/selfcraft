using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Vintage-Treue 2, Steinzeit-Anfang wie in Vintage Story: Bäume fällen und Laub zerfallen lassen, Eichensamen pflanzen,
/// Zeitgeber für Blöcke (Fackel brennt 48 Spielstunden, Samen keimt, Setzling wächst, geschnittenes Gras wächst nach),
/// Lehmputz auf den Flechtzaun streichen, Fackeln anzünden.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Zeitgeber je Block ----------------

    /// <summary>Wann ein Block sich verwandelt (Spielstunden seit Weltbeginn). Gilt nur, solange dort noch derselbe Block steht.</summary>
    private readonly Dictionary<BlockPos, (ushort Block, double Due)> _blockTimers = new();

    private double GameHours => _calendar.TotalDays * 24;

    /// <summary>Vintage Story: Fackel brennt 48, Gras wächst nach 200 Spielstunden nach (nur über 8 °C).</summary>
    public const double TorchHours = 48, GrassRegrowHours = 200, GrassRegrowMinTemp = 8;

    /// <summary>
    /// Fackel im Halter: sie brennt ewig, steht aber bei den Zeitgebern, weil der Regen die brennenden Fackeln dort sucht. So spät wird er
    /// nie fällig (endlich, damit er sich speichern lässt).
    /// </summary>
    private const double NeverHours = 1e9;

    private void StartBlockTimer(BlockPos pos, ushort block, double hours) => _blockTimers[pos] = (block, GameHours + hours);

    /// <summary>Ein nie fälliger Zeitgeber räumt sich nicht selbst weg: er geht, sobald dort etwas anderes ist.</summary>
    private void ForgetHolderTimer(BlockPos pos, ushort now)
    {
        if (_blockTimers.TryGetValue(pos, out var t) && t.Block != now && TorchHolders.IsLit(t.Block)) _blockTimers.Remove(pos);
    }

    /// <summary>Wie lange ein Block bis zur Verwandlung braucht (Zufall wie in Vintage Story), 0 = gar nicht.</summary>
    private double TimerHours(ushort block)
    {
        double rate = System.Math.Max(0.01, _info.Settings.SaplingGrowthRate);
        return block switch
        {
            BlockIds.Torch or >= BlockIds.TorchWall and < BlockIds.TorchWall + 4 => TorchHours,
            _ when TorchHolders.IsLit(block) => NeverHours,
            BlockIds.TallGrassCut => GrassRegrowHours,
            // Keimen nach 1,5 ± 0,5 Tagen, Eiche nach 14 ± 4 Tagen (BESapling, plaintreesapling.json), Edelhölzer später (TreeSeeds.Growth)
            _ when TreeSeeds.IsSeedling(block) => (1.5 + (_rng.NextDouble() * 2 - 1) * 0.5) * 24 / rate,
            _ when TreeSeeds.IsSapling(block) && TreeSeeds.Growth(TreeSeeds.KindOf(block)!.Value) is var (days, spread) => (days + (_rng.NextDouble() * 2 - 1) * spread) * 24 / rate,
            _ when Content.FloraIds.Grows(block) => FloraHours(block), // Paket Flora
            _ when Meadow.IsFreshBundle(block) => Content.HerbBundles.DryHours,
            _ when Content.GardenIds.Is(block) => GardenHours(block), // Paket Garden
            _ when Content.LeisureIds.Is(block) => LeisureHours(block), // Paket Leisure: Schneekugel, Eisfigur
            _ => WildStuffs.RegrowHours(block),
        };
    }

    /// <summary>Zufallstakt: Blöcke aus der Weltentstehung oder alten Spielständen bekommen ihren Zeitgeber nachträglich.</summary>
    private void EnsureBlockTimer(BlockPos pos, ushort block)
    {
        if (_blockTimers.TryGetValue(pos, out var t) && t.Block == block) return;
        double hours = TimerHours(block);
        if (hours > 0) StartBlockTimer(pos, block, hours);
    }

    /// <summary>Einmal je Sekunde: fällige Zeitgeber in geladenen Chunks auslösen.</summary>
    private void TickBlockTimers()
    {
        if (_blockTimers.Count == 0) return;
        double now = GameHours;
        List<BlockPos>? due = null;
        foreach (var (pos, t) in _blockTimers)
            if (t.Due <= now && _world.HasChunk(pos.Chunk)) (due ??= new()).Add(pos);
        if (due is null) return;
        foreach (var pos in due)
        {
            var (block, _) = _blockTimers[pos];
            _blockTimers.Remove(pos);
            if (_world.GetBlock(pos) == block) BlockTimerDone(pos, block);
        }
    }

    private void BlockTimerDone(BlockPos pos, ushort block)
    {
        double temp = _climate.Temperature(pos.X, pos.Y, pos.Z, _calendar);
        switch (block)
        {
            case BlockIds.Torch or >= BlockIds.TorchWall and < BlockIds.TorchWall + 4:
                SetPlant(pos, Lamps.TorchAs(block, BlockIds.TorchBurnedOut));
                break;
            case BlockIds.TallGrassCut:
                if (temp > GrassRegrowMinTemp) SetPlant(pos, BlockIds.TallGrass);
                else StartBlockTimer(pos, block, 12);
                break;
            case var _ when TreeSeeds.IsSeedling(block) && TreeSeeds.KindOf(block) is { } kind:
                if (temp < TreeSeeds.LeastTemperature(kind)) StartBlockTimer(pos, block, 12);
                else
                {
                    ushort sapling = TreeSeeds.SaplingOf(kind);
                    SetPlant(pos, sapling);
                    StartBlockTimer(pos, sapling, TimerHours(sapling));
                }
                break;
            case var _ when TreeSeeds.IsSapling(block) && TreeSeeds.KindOf(block) is { } kind:
                if (temp < TreeSeeds.LeastTemperature(kind) || !GrowTree(pos)) StartBlockTimer(pos, block, 12);
                break;
            case var _ when Content.FloraIds.Grows(block): // Paket Flora: Saguaro, Papyrus
                FloraTimerDone(pos, block, temp);
                break;
            case var _ when Meadow.IsFreshBundle(block): // aufgehängte Kräuter sind trocken
                SetPlant(pos, Content.HerbBundles.Dried(Content.HerbBundles.IndexOf(block)));
                break;
            case var _ when Content.GardenIds.Is(block): // Paket Garden: Beton, Hecken, Kletterpflanzen
                GardenTimerDone(pos, block, temp);
                break;
            case var _ when Content.LeisureIds.Is(block): // Paket Leisure: schmilzt
                LeisureTimerDone(pos, block);
                break;
            case BlockIds.ResinLogPicked or MoreWoods.AcaciaResinPicked:
                SetPlant(pos, WildStuffs.WithResin(block, true));
                break;
            case BlockIds.CattailCut or BlockIds.CattailCutInWater:
                if (temp > WildStuffs.CattailMinTemp) SetPlant(pos, WildStuffs.GrownFrom(block));
                else StartBlockTimer(pos, block, 12);
                break;
        }
    }

    /// <summary>Zeitgeber eines Blocks für Tests und den Probelauf vorziehen (fällig in <paramref name="hours"/> Spielstunden).</summary>
    public void SetBlockTimerForTest(BlockPos pos, double hours) => RunOnTick(() =>
    {
        ushort block = _world.GetBlock(pos);
        if (TimerHours(block) > 0) StartBlockTimer(pos, block, hours);
    });

    /// <summary>Für Tests: Spielstunden bis zum Zeitgeber eines Blocks, null wenn keiner läuft.</summary>
    public double? BlockTimerHoursLeftForTest(BlockPos pos)
    {
        double? left = null;
        RunOnTick(() => { if (_blockTimers.TryGetValue(pos, out var t) && t.Block == _world.GetBlock(pos)) left = t.Due - GameHours; });
        return left;
    }

    /// <summary>Für Tests: Lufttemperatur an einer Stelle.</summary>
    public double TemperatureForTest(BlockPos pos)
    {
        double temp = 0;
        RunOnTick(() => temp = _climate.Temperature(pos.X, pos.Y, pos.Z, _calendar));
        return temp;
    }

    private SavedBlockTimers SaveBlockTimers() => new()
    {
        Timers = _blockTimers.Select(kv => new SavedBlockTimers.Timer
            { X = kv.Key.X, Y = kv.Key.Y, Z = kv.Key.Z, Block = kv.Value.Block, Due = kv.Value.Due }).ToList(),
        Blazes = SaveBlazes(),
    };

    private void LoadBlockTimers(WorldStorage storage)
    {
        var saved = storage.LoadBlockTimers();
        LoadBlazes(saved.Blazes);
        foreach (var t in saved.Timers)
            _blockTimers[new BlockPos(t.X, t.Y, t.Z)] = (t.Block, t.Due);
    }

    // ---------------- Bäume fällen, Laub verschwindet ----------------

    /// <summary>Laub, das nach dem Entfernen von Holz noch zu prüfen ist: Ohne Holz im Umkreis von 4 Blöcken verschwindet es.</summary>
    private readonly Queue<BlockPos> _leafDecay = new();

    /// <summary>Laub gefällter Bäume: Es verschwindet Block für Block, der ganze Baum in <see cref="LeafSeconds"/>.</summary>
    private readonly Queue<BlockPos> _leafFall = new();
    private int _leavesPerTick;

    /// <summary>So lange dauert es, bis das Laub eines gefällten Baums weg ist (vorläufig).</summary>
    public const double LeafSeconds = 0.8;

    private const int LeafDecayRange = 4, LeafChecksPerTick = 40;

    /// <summary>
    /// Ein gewachsener Stamm wird abgebaut: Der Baum fällt ab dort ganz (<see cref="Trees.Find"/>), das Laub verschwindet gleich danach.
    /// Mit dem Beil gibt jeder Stamm sein Holz und kostet einen Punkt Haltbarkeit; zerbricht es dabei, fällt der Baum trotzdem zu Ende. Mit
    /// jedem anderen Werkzeug und von Hand gibt es kein Holz.
    /// </summary>
    private bool FellTree(PlayerSession s, BlockPos start)
    {
        var tree = Trees.Find(_world, start);
        if (tree.Count == 0) return false;
        ushort held = s.Inventory.SelectedStack.Id;
        bool harvest = BlockDrops.Suits(BlockRegistry.Get(_world.GetBlock(start)), ItemRegistry.Tool(s.Inventory.SelectedStack));
        if (Sounds.Falls(tree.Count(p => Trees.IsLog(_world.GetBlock(p)))) is var (gain, pitch)) EmitSound(Sound.TreeFall, start.Center + new Vec3d(0, 1.5, 0), gain, pitch);
        foreach (var p in tree)
        {
            ushort id = _world.GetBlock(p);
            if (!Trees.IsLog(id))
            {
                if (ClaimAllows(s, p, Content.ClaimRight.All)) _leafFall.Enqueue(p);
                continue;
            }
            if (!ClaimAllows(s, p, Content.ClaimRight.All) || AbsorbHit(s, p)) continue; // fremdes Land bleibt, Verstärktes verliert einen Punkt
            RemoveBlock(p);
            DropHives(p); // Getränke, Teil 5
            if (!harvest) continue;
            // Vintage-Treue 8, Teil 1: Zypresse gibt Feuerholz, Bambus Bambusstangen
            if (Trees.Drop(id) != BlockIds.Air) DropFromBlock(p, new ItemStack(Trees.Drop(id), 1));
            if (s.Inventory.SelectedStack.Id == held) WearSelected(s); // ist das Beil zerbrochen, trägt nichts anderes den Rest
        }
        // ohne Holz kostet es das Werkzeug wie jeder abgebaute Block einen Punkt
        if (!harvest && ItemRegistry.Tool(s.Inventory.SelectedStack) is { } other && BlockDrops.WearsBreaking(other.Kind)) WearSelected(s);
        _leavesPerTick = System.Math.Max(_leavesPerTick, (int)System.Math.Ceiling(_leafFall.Count / (LeafSeconds * TicksPerSecond)));
        QueueLeafDecay(start);
        TreeFelled(start); // Pilzzucht: Was an seinem Fuß angelegt war, stirbt mit ihm
        return true;
    }

    private void RemoveBlock(BlockPos p)
    {
        ushort left = BehindCover(p, _world.GetBlock(p));
        _world.SetByPlayer(p, left);
        BroadcastBlock(p, left);
        if (left == BlockIds.Construct) return; // der Rahmen bleibt und trägt weiter
        DropVinesBelow(p);
        // Was darauf stand (Pflanze, Fackel), fällt mit
        var above = p.Offset(0, 1, 0);
        var def = BlockRegistry.Get(_world.GetBlock(above));
        if (!def.NeedsSupport) return;
        _world.SetByPlayer(above, BlockIds.Air);
        BroadcastBlock(above, BlockIds.Air);
        DropContainerContents(above);
        RemoveDoorPartner(above, def.Id);
        RemoveLampPartner(above, def.Id);
        ModernRemoved(above, def.Id); // Wegweiser, große Truhe: sonst bliebe die andere Hälfte stehen und gäbe den Gegenstand ein zweites Mal
        if (Sleeping.Is(def.Id)) BedRemoved(above, def.Id); // ein Bett auf dem Block: der andere Teil geht mit
        foreach (var drop in BlockDrops.Roll(def.Id, null, _rng)) DropFromBlock(above, drop);
    }

    /// <summary>Nach dem Entfernen von Holz: Laub ringsum zum Prüfen vormerken.</summary>
    private void QueueLeafDecay(BlockPos around)
    {
        const int r = LeafDecayRange + 2;
        for (int dy = -r; dy <= r + 4; dy++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            var p = new BlockPos(around.X + dx, around.Y + dy, around.Z + dz);
            if (Trees.IsLeaves(_world.GetBlock(p))) _leafDecay.Enqueue(p);
        }
    }

    private bool WoodNear(BlockPos p)
    {
        for (int dy = -LeafDecayRange; dy <= LeafDecayRange; dy++)
        for (int dz = -LeafDecayRange; dz <= LeafDecayRange; dz++)
        for (int dx = -LeafDecayRange; dx <= LeafDecayRange; dx++)
            if (Trees.IsAnyLog(_world.GetBlock(p.X + dx, p.Y + dy, p.Z + dz))) return true;
        return false;
    }

    /// <summary>Jeden Takt: ein Teil des Laubs gefällter Bäume verschwindet, dazu Laub, das kein Holz mehr in der Nähe hat.</summary>
    private void TickLeaves()
    {
        int left = _leavesPerTick;
        while (left > 0 && _leafFall.TryDequeue(out var p))
            if (Trees.IsLeaves(_world.GetBlock(p)))
            {
                DropLeaves(p, yields: true, sound: left == _leavesPerTick && _tickCount % 3 == 0);
                left--;
            }
        if (_leafFall.Count > 0) return; // erst der gefällte Baum, dann was sonst übrig ist
        _leavesPerTick = 0;
        for (int i = 0; i < LeafChecksPerTick && _leafDecay.TryDequeue(out var p); i++)
            if (Trees.IsLeaves(_world.GetBlock(p)) && !WoodNear(p)) DropLeaves(p, yields: false, sound: i == 0);
    }

    /// <summary>
    /// Ein Laubblock geht weg, als hätte ihn jemand abgebaut. Beim Fällen gibt er auch her, was er sonst gibt (<paramref name="yields"/>);
    /// Laub, das nur sein Holz verloren hat, gibt nichts (Vintage Story, LeafBlockDecay).
    /// </summary>
    private void DropLeaves(BlockPos p, bool yields, bool sound)
    {
        ushort id = _world.GetBlock(p);
        RemoveBlock(p); // Fackel oder Lampe auf dem Laub fällt mit
        if (yields)
            foreach (var drop in BlockDrops.Roll(id, null, _rng)) DropFromBlock(p, drop);
        if (sound) EmitSound(Sounds.Break(Sounds.Ground(id)), p.Center);
    }

    /// <summary>Beim Anhalten des Servers: angefangene Bäume zu Ende bringen, sonst hinge ihr Laub nach dem Neustart in der Luft.</summary>
    private void FinishLeaves()
    {
        while (_leafFall.TryDequeue(out var p))
            if (Trees.IsLeaves(_world.GetBlock(p))) DropLeaves(p, yields: true, sound: false);
    }

    // ---------------- Pflanzen, Gras, Lehmputz ----------------

    /// <summary>
    /// Umschalt + Rechtsklick mit einem Baumsamen oben auf Erde, Gras, Acker oder Boden der Klimazonen: der Samen kommt in den Boden (ItemTreeSeed).
    /// </summary>
    private bool UsePlanting(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        if (PlantCutting(s, pos, block)) return true; // Beerensträucher (GameServer.Berries.cs)
        if (!sneak || !TreeSeeds.IsSeed(held.Id) || !Soil.CanPlant(block)) return false;
        var above = pos.Offset(0, 1, 0);
        if (!BlockRegistry.Get(_world.GetBlock(above)).Replaceable) return true;
        s.Inventory.TakeOne(s.Inventory.Selected);
        ushort seedling = TreeSeeds.SeedlingOf(TreeSeeds.KindOf(held.Id)!.Value);
        _world.SetByPlayer(above, seedling);
        BroadcastBlock(above, seedling);
        StartBlockTimer(above, seedling, TimerHours(seedling));
        EmitPlaced(above, BlockIds.Dirt);
        SendInventory(s);
        return true;
    }

    /// <summary>Hohes Gras mit dem Messer geschnitten wird zum Stummel und wächst nach (BlockBehaviorCuttableTallGrass).</summary>
    private bool CutGrass(BlockPos pos, ushort block, ToolInfo? tool)
    {
        if (block != BlockIds.TallGrass || tool?.Kind is not (ToolKind.Knife or ToolKind.Scythe)) return false;
        _world.SetByPlayer(pos, BlockIds.TallGrassCut);
        BroadcastBlock(pos, BlockIds.TallGrassCut);
        StartBlockTimer(pos, BlockIds.TallGrassCut, GrassRegrowHours);
        return true;
    }

    /// <summary>Vintage Story (daubUpgradeAmount): 6 Lehmputz auf den Flechtzaun, dann je einer bis zur fertigen Wand.</summary>
    public static int DaubNeeded(ushort block) => block switch
    {
        BlockIds.WattleFence => 6,
        BlockIds.DaubWattleRaw or BlockIds.DaubWattleCracked => 1,
        _ => 0,
    };

    private bool UseDaub(PlayerSession s, BlockPos pos, ushort block)
    {
        int need = DaubNeeded(block);
        if (need == 0) return false;
        var held = s.Inventory.SelectedStack;
        if (held.Id != ItemIds.Daub || held.Count < need)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Dafür brauchst du {need} Lehmputz."));
            return true;
        }
        s.Inventory.Take(s.Inventory.Selected, need);
        ushort next = block switch
        {
            BlockIds.WattleFence => BlockIds.DaubWattleRaw,
            BlockIds.DaubWattleRaw => BlockIds.DaubWattleCracked,
            _ => BlockIds.WattleDaub,
        };
        _world.SetByPlayer(pos, next);
        BroadcastBlock(pos, next);
        EmitSound(Sound.ClayPat, pos.Center);
        SendInventory(s);
        return true;
    }

    // ---------------- Fackeln ----------------

    /// <summary>Eine unangezündete Fackel in der Hand zündet man an einer brennenden Feuerstelle oder Fackel an (2 s halten).</summary>
    public const double LightTorchSeconds = 2;

    /// <summary>Brennt dieser Block, sodass man eine Fackel daran anzünden kann?</summary>
    public static bool LightsTorch(ushort block) => block is BlockIds.CampfireLit or BlockIds.PitFire || Stoves.IsLit(block) && Stoves.Of(block) is { HasFire: true }
        || Lamps.TorchState(block) == BlockIds.Torch;

    /// <summary>Unangezündete Fackeln in der Hand werden zu brennenden (der ganze Stapel).</summary>
    private void LightHeldTorches(PlayerSession s)
    {
        var held = s.Inventory.SelectedStack;
        if (held.Id != BlockIds.TorchUnlit) return;
        var lit = s.Inventory.Take(s.Inventory.Selected, held.Count);
        s.Inventory.SetSlot(s.Inventory.Selected, new ItemStack(BlockIds.Torch, lit.Count));
        SendInventory(s);
    }

    /// <summary>Wer mit einer brennenden Fackel in der Hand untertaucht, löscht sie (sie lässt sich wieder anzünden).</summary>
    private void DouseHeldTorch(PlayerSession s)
    {
        var held = s.Inventory.SelectedStack;
        if (held.Id != BlockIds.Torch) return;
        s.Inventory.SetSlot(s.Inventory.Selected, new ItemStack(BlockIds.TorchUnlit, held.Count));
        EmitSound(Sound.HissShort, s.Position + new Vec3d(0, 1.3, 0), 0.8f);
        SendInventory(s);
        s.Conn.Send(new ChatMsg(ChatKind.Reply, "Die Fackel ist im Wasser ausgegangen."));
    }
}
