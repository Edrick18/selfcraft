using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Übergreifendes Feuer wie in Vintage Story (<see cref="Blazes"/>): Funken der Brenngrube und ein undichter Meiler stecken Brennbares an.
/// Jede Flamme verzehrt einen Block und greift auf die Nachbarn über, höchstens <see cref="FireRules.BlazeReach"/> Blöcke weit. Regen, Wasser,
/// ein Eimer, ein Schlag oder ein Block auf die Flamme löschen sie. Die Weltregel <see cref="WorldSettings.FireSpread"/> stellt es ab.
/// </summary>
public sealed partial class GameServer
{
    private sealed class Blaze(ushort block, double left, int reach)
    {
        public readonly ushort Block = block;

        /// <summary>Sekunden, bis der brennende Block verzehrt ist.</summary>
        public double Left = left;

        /// <summary>So viele Schritte darf der Brand von hier noch wandern.</summary>
        public readonly int Reach = reach;
    }

    private readonly Dictionary<BlockPos, Blaze> _blazes = new();

    /// <summary>Wo eine Flamme ihren Platz am brennenden Block sucht: zuerst oben, dann an einer der vier Seiten, zuletzt darunter.</summary>
    private const int BlazeOnTop = 3, BlazeBelow = 2;
    private static readonly int[] BlazeWalls = [0, 4, 1, 5];

    /// <summary>Einmal je Sekunde Arbeitszeit, auch im Zeitraffer: Flammen verzehren, wandern und gehen aus.</summary>
    private void TickBlazes()
    {
        if (_blazes.Count == 0) return;
        foreach (var (pos, blaze) in _blazes.ToList())
        {
            if (!_blazes.ContainsKey(pos) || !_world.IsLoaded(pos.X, pos.Y, pos.Z)) continue;
            if (_world.GetBlock(pos) != blaze.Block) // zugeschüttet, ausgeschlagen oder überflutet
            {
                _blazes.Remove(pos);
                continue;
            }
            var fuel = Blazes.FuelOf(pos, blaze.Block);
            if (fuel is { } wood && !_world.IsLoaded(wood.X, wood.Y, wood.Z)) continue;
            if (AtWater(pos) || InRain(pos) && _rng.NextDouble() < FireRules.RainDousesBlaze || fuel is { } gone && (!Blazes.Burnable(_world.GetBlock(gone)) || Reinforced(gone)))
            {
                if (AtWater(pos) || InRain(pos)) EmitSound(Sound.Quench, pos.Center, 0.4f, 1.2f);
                PutOutBlaze(pos);
                continue;
            }
            blaze.Left -= _options.FireSpeed;
            Spread(fuel ?? pos, blaze.Reach);
            if (blaze.Left > 0) continue;
            PutOutBlaze(pos);
            if (fuel is { } burnt) BurnAway(burnt);
        }
        WakeFromSmoke();
    }

    /// <summary>Greift die Flamme an <paramref name="from"/> in dieser Sekunde über? Sie sucht sich etwas Brennbares ringsum, nach oben zwei weit.</summary>
    private void Spread(BlockPos from, int reach)
    {
        if (reach <= 0) return;
        var near = new List<BlockPos>();
        for (int y = -1; y <= 2; y++)
        for (int z = -1; z <= 1; z++)
        for (int x = -1; x <= 1; x++)
            if ((x, y, z) != (0, 0, 0) && from.Offset(x, y, z) is var p && _world.GetBlock(p) is var id && Blazes.Burnable(id)
                && (Blazes.BurnsInPlace(id) || Neighbors6(p).Any(n => _world.GetBlock(n) == BlockIds.Air))) near.Add(p); // was rundum zugebaut ist, erreicht die Flamme nicht
        if (near.Count == 0) return;
        for (int i = 0; i < System.Math.Clamp(_options.FireSpeed, 1, 20); i++)
        {
            var to = near[_rng.Next(near.Count)];
            bool light = Blazes.BurnSeconds(_world.GetBlock(to)) <= FireRules.LeavesBurnSeconds;
            if (_rng.NextDouble() < (light ? FireRules.SpreadToLeaves : FireRules.SpreadToWood) && FireMayCross(from, to)) Kindle(to, reach - 1);
        }
    }

    /// <summary>
    /// Steckt den Block an, wenn er brennt, frei steht und trocken ist: Pflanzen brennen an ihrer Stelle, für alles andere kommt die Flamme
    /// in einen freien Block daneben. Falsch, wenn daraus nichts wird.
    /// </summary>
    private bool Kindle(BlockPos pos, int reach, bool lightning = false)
    {
        if (!_info.Settings.FireSpread || !_world.IsLoaded(pos.X, pos.Y, pos.Z) || TradeProtects(pos)) return false;
        if (Reinforced(pos)) return false; // Verstärktes brennt nicht (Vintage Story)
        ushort id = _world.GetBlock(pos);
        double seconds = Blazes.BurnSeconds(id);
        if (seconds <= 0) return false;
        if (Blazes.BurnsInPlace(id))
        {
            if (AtWater(pos) || !lightning && InRain(pos) || TooManyBlazes) return false; // ein Blitz zündet auch im Regen, der Regen löscht danach
            BurnAway(pos);
            return LightBlaze(pos, BlockIds.Blaze, seconds, reach);
        }
        int spot = -1, turn = _rng.Next(4); // nicht immer dieselbe Seite, sonst brennt ein Haus nur innen
        foreach (int side in (int[])[BlazeOnTop, .. Enumerable.Range(turn, 4).Select(i => BlazeWalls[i % 4]), BlazeBelow])
        {
            // Die Flamme steht gegenüber: Liegt das Holz von ihr aus in Richtung side, ist sie vom Holz aus auf der anderen Seite
            var (x, y, z) = Blazes.Sides[side];
            var at = pos.Offset(-x, -y, -z);
            ushort there = _world.GetBlock(at);
            if (there == Blazes.Beside(side)) return false; // brennt schon
            if (spot < 0 && (there == BlockIds.Air || BlockRegistry.Get(there).Replaceable && Blazes.BurnsInPlace(there)) && !AtWater(at) && (lightning || !InRain(at))) spot = side;
        }
        if (spot < 0) return false;
        var (dx, dy, dz) = Blazes.Sides[spot];
        return LightBlaze(pos.Offset(-dx, -dy, -dz), Blazes.Beside(spot), seconds, reach);
    }

    private bool LightBlaze(BlockPos pos, ushort blaze, double seconds, int reach)
    {
        if (TooManyBlazes || !WorldConstants.IsInsideHeight(pos.Y) || !_world.IsLoaded(pos.X, pos.Y, pos.Z)) return false;
        SetPlain(pos, blaze);
        _blazes[pos] = new Blaze(blaze, seconds, reach);
        EmitSound(Sound.Ignite, pos.Center, 0.35f);
        return true;
    }

    private void PutOutBlaze(BlockPos pos)
    {
        _blazes.Remove(pos);
        if (Blazes.Is(_world.GetBlock(pos))) SetPlain(pos, BlockIds.Air);
    }

    /// <summary>Flammen in nicht geladenem Gebiet stehen still und zählen nicht mit.</summary>
    private bool TooManyBlazes => _blazes.Count >= FireRules.MaxBlazes && _blazes.Keys.Count(p => _world.IsLoaded(p.X, p.Y, p.Z)) >= FireRules.MaxBlazes;

    private bool AtWater(BlockPos pos) => Neighbors6(pos).Any(n => Waters.IsWet(_world, n)); // das Watt bei Ebbe hält kein Feuer auf

    /// <summary>Im Regen fängt nichts Feuer, was unter freiem Himmel steht; was dort schon brennt, geht nach und nach aus.</summary>
    private bool InRain(BlockPos pos) => WeatherAt(pos.X, pos.Y, pos.Z).Raining && Weather.UnderSky(_world, pos.X, pos.Y, pos.Z);

    /// <summary>
    /// Der Block ist verbrannt und gibt nichts her. Was darin lag (Truhe, Fass), fällt heraus, Feuerholz verbrennt mit; was auf ihm stand,
    /// fällt, und das Laub eines verbrannten Stamms welkt.
    /// </summary>
    private void BurnAway(BlockPos pos)
    {
        ushort was = _world.GetBlock(pos);
        ushort left = LeftBehind(pos, was);
        if (Piles.Is(was) && ContainerAt(pos) is { } pile) pile.Slots[0] = ItemStack.Empty;
        if (Hives.Is(was)) _containers.Remove(Hives.Foot(pos, was)); // der Stock verbrennt mit allem, was darin hängt
        SetPlain(pos, left);
        DropContainerContents(pos);
        DropRuinChestLoot(pos, was);
        RemoveDoorPartner(pos, was);
        ModernRemoved(pos, was);
        if (Sleeping.Is(was)) BedRemoved(pos, was);
        if (left == BlockIds.Construct) return; // der Rahmen trägt weiter
        if (Trees.IsAnyLog(was)) { QueueLeafDecay(pos); DropHives(pos); }
        DropStanding(pos, was);
    }

    // ---------------- Womit ein Brand anfängt ----------------

    /// <summary>Brennbares, das Funken der Brenngrube an <paramref name="kiln"/> erreichen.</summary>
    private List<BlockPos> WithinEmbers(BlockPos kiln)
    {
        var near = new List<BlockPos>();
        for (int y = 0; y <= FireRules.EmberUp; y++)
        for (int z = -FireRules.EmberSide; z <= FireRules.EmberSide; z++)
        for (int x = -FireRules.EmberSide; x <= FireRules.EmberSide; x++)
            if (kiln.Offset(x, y, z) is var p && Blazes.Burnable(_world.GetBlock(p))) near.Add(p);
        return near;
    }

    /// <summary>Ab und zu fliegt ein Funke aus der brennenden Brenngrube und steckt etwas in der Nähe an.</summary>
    private void FlyEmbers(BlockPos kiln, double hours)
    {
        if (!_info.Settings.FireSpread || _rng.NextDouble() >= hours * FireRules.EmbersPerHour) return;
        var near = WithinEmbers(kiln);
        while (near.Count > 0)
        {
            int i = _rng.Next(near.Count);
            if (FireMayCross(kiln, near[i]) && Kindle(near[i], FireRules.BlazeReach)) return;
            near.RemoveAt(i);
        }
    }

    /// <summary>Gleich nach dem Anzünden der Brenngrube: sagt, was zu nah steht.</summary>
    private void WarnOfEmbers(PlayerSession s, BlockPos kiln)
    {
        if (!_info.Settings.FireSpread) return;
        var names = WithinEmbers(kiln).Select(p => BlockRegistry.Get(_world.GetBlock(p)).Name).Distinct().ToList();
        if (names.Count == 0) return;
        s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Vorsicht, Funken: Zu nah an der Grube steht {string.Join(", ", names.Take(3))}{(names.Count > 3 ? " und mehr" : "")}."));
    }

    /// <summary>Ein offener Meiler verbrennt: Aus dem Stapel schlagen Flammen und stecken an, was ihn berührt.</summary>
    private void PileBlazes(BlockPos pile)
    {
        LightBlaze(pile, BlockIds.Blaze, FireRules.PileBlazeSeconds, FireRules.BlazeReach);
        foreach (var n in Neighbors6(pile))
            if (FireMayCross(pile, n)) Kindle(n, FireRules.BlazeReach);
    }

    // ---------------- Wer dabei ist ----------------

    private void WakeFromSmoke()
    {
        foreach (var s in _players.Values)
            if (s.SleepPos is not null && _blazes.Keys.Any(p => (p.Center - s.Position).Length < FireRules.BlazeWakes)) WakePlayer(s, "Es brennt! Du schreckst hoch.");
    }

    /// <summary>Einmal je Sekunde: Wer in Flammen oder in einer brennenden Feuerstelle steht, verbrennt sich.</summary>
    private void BurnWhoStandsInFire()
    {
        foreach (var s in _players.Values.ToList())
            if (!s.Dead && !s.Carried && BurningAt(s.Position, PlayerBody.HalfWidth, PlayerBody.Height) is { } heat) HurtPlayer(s, heat.Damage, DamageCause.Fire);
        foreach (var e in _entities.All.ToList())
        {
            if (e.Def is not { } def || e.Brain is not { } b || e.Removed || BurningAt(e.Body.Position, def.HalfWidth, def.Height) is not { } fire) continue;
            if (b.Sleep > 0 || b.Doze > 0) WakeCreature(e, b);
            e.Health -= fire.Damage;
            TellHurt(e);
            b.FleeTime = 4;
            b.FleeFrom = fire.From.Center;
            if (e.Health <= 0) CreatureDies(e, def);
        }
    }

    /// <summary>Woran ein Körper sich gerade verbrennt, sonst null.</summary>
    private (BlockPos From, float Damage)? BurningAt(Vec3d feet, double half, double height)
    {
        if (_blazes.Count > 0 && InFlames(feet, half, height) is { } flame) return (flame, FireRules.BlazeDamage);
        // die Feuerstelle hat keinen Körper: man steht mit den Füßen in ihr
        int y = (int)System.Math.Floor(feet.Y);
        if (feet.Y - y >= FireRules.FirepitHeight) return null;
        for (int z = (int)System.Math.Floor(feet.Z - half); z <= (int)System.Math.Floor(feet.Z + half); z++)
        for (int x = (int)System.Math.Floor(feet.X - half); x <= (int)System.Math.Floor(feet.X + half); x++)
            if (_world.IsLoaded(x, y, z) && _world.GetBlock(x, y, z) == BlockIds.CampfireLit) return (new BlockPos(x, y, z), FireRules.FirepitDamage);
        return null;
    }

    /// <summary>Die Flamme, in der ein Körper steht, sonst null.</summary>
    private BlockPos? InFlames(Vec3d feet, double half, double height)
    {
        int x0 = (int)System.Math.Floor(feet.X - half), x1 = (int)System.Math.Floor(feet.X + half);
        int y0 = (int)System.Math.Floor(feet.Y), y1 = (int)System.Math.Floor(feet.Y + height);
        int z0 = (int)System.Math.Floor(feet.Z - half), z1 = (int)System.Math.Floor(feet.Z + half);
        for (int y = y0; y <= y1; y++)
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
            if (new BlockPos(x, y, z) is var p && _blazes.ContainsKey(p)) return p;
        return null;
    }

    /// <summary>Rechtsklick mit einem Eimer Wasser ins Feuer: Er löscht alle Flammen ringsum und ist danach leer.</summary>
    private bool UseWaterOnBlaze(PlayerSession s, BlockPos pos)
    {
        if (!Blazes.Douses(s.Inventory.SelectedStack.Id) || !Blazes.Near(_world, pos)) return false;
        foreach (var p in _blazes.Keys.Where(p => System.Math.Abs(p.X - pos.X) <= 2 && System.Math.Abs(p.Y - pos.Y) <= 2 && System.Math.Abs(p.Z - pos.Z) <= 2).ToList())
            PutOutBlaze(p);
        SwapOneHeld(s, new ItemStack(ItemIds.Bucket, 1));
        EmitSound(Sound.Splash, pos.Center, 0.6f);
        EmitSound(Sound.Quench, pos.Center);
        SendInventory(s);
        return true;
    }

    /// <summary>/feuer zeigt, was gilt; Admins stellen mit an oder aus um. Das gilt sofort und steht im Spielstand; aus löscht auch, was brennt.</summary>
    private string FireCommand(bool admin, string[] parts)
    {
        var settings = _info.Settings;
        if (parts.Length > 1)
        {
            if (!admin) return "Dazu fehlen dir die Rechte.";
            switch (parts[1].ToLowerInvariant())
            {
                case "an" or "on": ChangeRule("feuer", 1); break;
                case "aus" or "off": ChangeRule("feuer", 0); break;
                default: return "So geht es: /feuer an|aus";
            }
        }
        return settings.FireSpread ? "Feuer greift auf Brennbares über." : "Feuer greift nicht über.";
    }

    // ---------------- Spielstand und Tests ----------------

    private List<SavedBlockTimers.Blaze> SaveBlazes() => _blazes.Select(kv => new SavedBlockTimers.Blaze
        { X = kv.Key.X, Y = kv.Key.Y, Z = kv.Key.Z, Block = kv.Value.Block, Left = kv.Value.Left, Reach = kv.Value.Reach }).ToList();

    private void LoadBlazes(List<SavedBlockTimers.Blaze> saved)
    {
        foreach (var b in saved) _blazes[new BlockPos(b.X, b.Y, b.Z)] = new Blaze(b.Block, b.Left, b.Reach);
    }

    /// <summary>Für Tests und den Probelauf: einen Block anstecken.</summary>
    public void KindleForTest(BlockPos pos, int reach = FireRules.BlazeReach) => RunOnTick(() => Kindle(pos, reach));

    /// <summary>Für Tests: eine Flamme an dieser Stelle, ohne dass etwas brennt.</summary>
    public void BlazeAtForTest(BlockPos pos) => RunOnTick(() => LightBlaze(pos, BlockIds.Blaze, FireRules.PlantBurnSeconds, 0));

    /// <summary>Für Tests: der Block, wie ihn der Server kennt (in <see cref="HoldForTest"/> hört der Client noch nichts davon).</summary>
    public ushort BlockForTest(BlockPos pos)
    {
        ushort id = 0;
        RunOnTick(() => id = _world.GetBlock(pos));
        return id;
    }

    /// <summary>Für Tests: ein Funke fliegt sofort aus der Brenngrube.</summary>
    public void FlyEmbersForTest(BlockPos kiln) => RunOnTick(() => FlyEmbers(kiln, 1e9));

    /// <summary>Für Tests: so viele Flammen brennen gerade.</summary>
    public int BlazeCountForTest
    {
        get
        {
            int count = 0;
            RunOnTick(() => count = _blazes.Count);
            return count;
        }
    }
}
