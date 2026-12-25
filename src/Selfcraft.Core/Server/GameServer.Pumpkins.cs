using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Vintage-Treue 8, Teil 3: Kürbisranken und Kürbisse wie in Vintage Story 1.22 (PumpkinCropBehavior, BlockEntityPumpkinVine;
/// Regeln und Zeiten in <see cref="Pumpkins"/>). Die Ranken merken sich Mutter, Richtung und Schritt, die Kürbisse den nächsten
/// Wachstumsschritt; gespeichert in pumpkins.json. Verpasste Schritte werden nachgeholt, sobald der Chunk geladen ist.
/// </summary>
public sealed partial class GameServer
{
    private sealed class VineState
    {
        public BlockPos Parent;
        public int Dir;
        public int Steps;
        public bool CanBloom;
        public int Tries;
        /// <summary>Nächster Schritt (Spielstunden seit Weltbeginn).</summary>
        public double Next;
    }

    private readonly Dictionary<BlockPos, VineState> _vines = new();
    private readonly Dictionary<BlockPos, double> _pumpkinFruits = new();

    private const int MaxPumpkinSteps = 800;

    private static bool CanReplaceForPumpkin(ushort id) =>
        BlockRegistry.IsFreeOnLand(id);

    private bool PumpkinSupportAt(BlockPos pos) => BlockRegistry.IsSolid(_world.GetBlock(pos.Offset(0, -1, 0)));

    private static BlockPos Side(BlockPos pos, int dir) => pos.Offset(Pumpkins.Sides[dir].X, 0, Pumpkins.Sides[dir].Z);

    /// <summary>
    /// Die Mutterpflanze kommt in Stufe <paramref name="next"/>. Ab Stufe 3 treibt sie eine Ranke auf die erste freie Seite; die letzte
    /// Stufe erreicht sie erst, wenn keine Ranke daneben mehr grünt (dann false: sie bleibt stehen).
    /// </summary>
    private bool PumpkinStageReached(BlockPos plant, ushort next, double hours)
    {
        var crop = Farming.Pumpkin;
        if (next == crop.RipeStage)
        {
            for (int d = 0; d < 4; d++)
                if (_world.GetBlock(Side(plant, d)) is var id && Pumpkins.IsVine(id) && id != Pumpkins.VineWithered) return false;
            return true;
        }
        if (next - crop.FirstStage + 1 < Pumpkins.VineFromStage) return true;
        for (int d = 0; d < 4; d++)
        {
            var at = Side(plant, d);
            if (!CanReplaceForPumpkin(_world.GetBlock(at)) || !PumpkinSupportAt(at)) continue;
            SetPlant(at, Pumpkins.VineYoung);
            _vines[at] = new VineState { Parent = plant, Dir = d, Next = hours + Pumpkins.VineHours };
            break;
        }
        return true;
    }

    /// <summary>Einmal je Sekunde: fällige Ranken und Kürbisse in geladenen Chunks.</summary>
    private void TickPumpkins()
    {
        if (_vines.Count == 0 && _pumpkinFruits.Count == 0) return;
        double now = GameHours;
        foreach (var pos in _vines.Where(kv => kv.Value.Next <= now && _world.HasChunk(kv.Key.Chunk)).Select(kv => kv.Key).ToList())
            if (_vines.TryGetValue(pos, out var st)) CatchUpVine(pos, st, now);
        foreach (var pos in _pumpkinFruits.Where(kv => kv.Value <= now && _world.HasChunk(kv.Key.Chunk)).Select(kv => kv.Key).ToList())
            CatchUpFruit(pos, now);
    }

    private void CatchUpVine(BlockPos pos, VineState st, double now)
    {
        int n = 0;
        while (st.Next <= now && n++ < MaxPumpkinSteps)
        {
            if (!Pumpkins.IsVine(_world.GetBlock(pos))) { _vines.Remove(pos); return; }
            // Vintage Story: ohne Mutterpflanze oder Mutterranke stirbt die Ranke ab
            if (_world.HasChunk(st.Parent.Chunk) && _world.GetBlock(st.Parent) is var parent
                && Farming.CropOf(parent) != Farming.Pumpkin && !Pumpkins.IsVine(parent))
            {
                SetPlant(pos, BlockIds.Air);
                _vines.Remove(pos);
                return;
            }
            GrowVine(pos, st);
            st.Next += Pumpkins.VineHours;
        }
    }

    /// <summary>Ein Schritt einer Ranke (BlockEntityPumpkinVine.GrowVine).</summary>
    private void GrowVine(BlockPos pos, VineState st)
    {
        double t = st.Next;
        st.Steps++;
        int stage = Pumpkins.VineStage(_world.GetBlock(pos));
        if (st.Steps > Pumpkins.WitherAfter && stage < 4) SetPlant(pos, Pumpkins.VineBlock(stage + 1));
        if (_world.GetBlock(pos) == Pumpkins.VineBlooming)
        {
            if (st.Tries >= Pumpkins.MaxFruitTries || _rng.NextDouble() < Pumpkins.DebloomChance)
            {
                st.Tries = 0;
                SetPlant(pos, Pumpkins.VineBlock(3));
            }
            else
            {
                st.Tries++;
                TrySpawnPumpkinFruit(pos, t);
            }
        }
        if (stage == 3)
        {
            if (st.CanBloom && _rng.NextDouble() < Pumpkins.BloomChance) SetPlant(pos, Pumpkins.VineBlooming);
            st.CanBloom = false;
        }
        if (stage == 2)
        {
            if (_rng.NextDouble() < Pumpkins.NewVineChance) TrySpawnNewVine(pos, st, t);
            st.Next += Pumpkins.VineStage2ExtraHours;
            st.CanBloom = true;
            SetPlant(pos, Pumpkins.VineBlock(3));
        }
        if (stage < 2) SetPlant(pos, Pumpkins.VineBlock(stage + 1));
    }

    private void TrySpawnPumpkinFruit(BlockPos vine, double t)
    {
        for (int d = 0; d < 4; d++)
        {
            var at = Side(vine, d);
            if (!CanReplaceForPumpkin(_world.GetBlock(at)) || !PumpkinSupportAt(at)) continue;
            SetPlant(at, BlockIds.PumpkinFruit0);
            _pumpkinFruits[at] = t + Pumpkins.FruitHours;
            return;
        }
    }

    /// <summary>Neue Ranke: mit 75 % in der eigenen Richtung, sonst nach links oder rechts.</summary>
    private void TrySpawnNewVine(BlockPos vine, VineState st, double t)
    {
        int dir = _rng.NextDouble() < Pumpkins.PreferredDirChance ? st.Dir : (st.Dir + (_rng.Next(2) == 0 ? 1 : 3)) % 4;
        var at = Side(vine, dir);
        if (!CanReplaceForPumpkin(_world.GetBlock(at)) || !PumpkinSupportAt(at)) return;
        SetPlant(at, Pumpkins.VineYoung);
        _vines[at] = new VineState { Parent = vine, Dir = dir, Next = t + Pumpkins.VineHours };
    }

    private void CatchUpFruit(BlockPos pos, double now)
    {
        int n = 0;
        while (_pumpkinFruits.TryGetValue(pos, out double next) && next <= now && n++ < MaxPumpkinSteps)
        {
            ushort id = _world.GetBlock(pos);
            if (!Pumpkins.IsFruit(id) || id == Pumpkins.FruitRipe) { _pumpkinFruits.Remove(pos); return; }
            SetPlant(pos, (ushort)(id + 1));
            if (id + 1 == Pumpkins.FruitRipe) _pumpkinFruits.Remove(pos);
            else _pumpkinFruits[pos] = next + Pumpkins.FruitHours;
        }
    }

    /// <summary>Für Tests und den Probelauf: lässt Ranken und Kürbisse so viele Spielstunden schneller wachsen.</summary>
    public void AdvancePumpkinsForTest(double hours) => RunOnTick(() =>
    {
        foreach (var st in _vines.Values) st.Next -= hours;
        foreach (var pos in _pumpkinFruits.Keys.ToList()) _pumpkinFruits[pos] -= hours;
        // neue Ranken entstehen mit der Zeit ihrer Mutter und sind dann vielleicht schon fällig
        for (int i = 0; i < 50 && (_vines.Values.Any(v => v.Next <= GameHours) || _pumpkinFruits.Values.Any(f => f <= GameHours)); i++)
            TickPumpkins();
    });

    /// <summary>
    /// Für Tests: grünt keine Ranke mehr und ist jeder Kürbis reif? Wie lange das dauert, hängt vom Zufall ab (wie viele Ranken
    /// nacheinander wachsen, wann eine Blüte noch einen Kürbis ansetzt).
    /// </summary>
    public bool PumpkinsSettledForTest()
    {
        bool settled = false;
        RunOnTick(() => settled = _pumpkinFruits.Count == 0
            && _vines.Keys.All(p => !_world.HasChunk(p.Chunk) || _world.GetBlock(p) is var id && (!Pumpkins.IsVine(id) || id == Pumpkins.VineWithered)));
        return settled;
    }

    /// <summary>Für Tests: wie viele Ranken der Server führt.</summary>
    public int PumpkinVineCountForTest()
    {
        int n = 0;
        RunOnTick(() => n = _vines.Count);
        return n;
    }

    private SavedPumpkins SavePumpkins() => new()
    {
        Vines = _vines.Select(kv => new SavedPumpkins.Vine
        {
            X = kv.Key.X, Y = kv.Key.Y, Z = kv.Key.Z, ParentX = kv.Value.Parent.X, ParentY = kv.Value.Parent.Y, ParentZ = kv.Value.Parent.Z,
            Dir = kv.Value.Dir, Steps = kv.Value.Steps, CanBloom = kv.Value.CanBloom, Tries = kv.Value.Tries, Next = kv.Value.Next,
        }).ToList(),
        Fruits = _pumpkinFruits.Select(kv => new SavedPumpkins.Fruit { X = kv.Key.X, Y = kv.Key.Y, Z = kv.Key.Z, Next = kv.Value }).ToList(),
    };

    private void LoadPumpkins(WorldStorage storage)
    {
        var data = storage.LoadPumpkins();
        foreach (var v in data.Vines)
            _vines[new BlockPos(v.X, v.Y, v.Z)] = new VineState
            {
                Parent = new BlockPos(v.ParentX, v.ParentY, v.ParentZ), Dir = v.Dir, Steps = v.Steps, CanBloom = v.CanBloom, Tries = v.Tries, Next = v.Next,
            };
        foreach (var f in data.Fruits) _pumpkinFruits[new BlockPos(f.X, f.Y, f.Z)] = f.Next;
    }
}
