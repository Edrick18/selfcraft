using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Arten von Rädern und Rotoren.</summary>
public enum RotorKind : byte
{
    None,
    WaterSmall,  // kleines Wasserrad, 3 × 3
    WaterLarge,  // großes Wasserrad, 5 × 5, um das kleine herum gebaut (Stufen 1–3, 3 = fertig)
    WindSmall,   // Windrotor aus Holz mit Segeln, bis 2 Segelsätze (5 × 5)
    WindLarge,   // großer Windrotor aus Eisen mit großen Segeln, bis 4 Segelsätze (9 × 9)
}

/// <summary>
/// Zustand eines Rad- oder Rotorblocks. <see cref="Axis"/> 0: die Achse läuft in X-Richtung, das Rad steht in der Y-Z-Ebene;
/// 1: Achse in Z-Richtung, Rad in der X-Y-Ebene. <see cref="Level"/>: Segelsätze (Windrotor) oder Ausbaustufe (großes Wasserrad);
/// beim kleinen Wasserrad 0 = fertig, 1–5 = im Bau (<see cref="Rotors.SmallStages"/>).
/// </summary>
public readonly record struct RotorState(RotorKind Kind, int Axis, int Level)
{
    public bool IsWater => Kind is RotorKind.WaterSmall or RotorKind.WaterLarge;
    public bool IsWind => Kind is RotorKind.WindSmall or RotorKind.WindLarge;
}

/// <summary>
/// Wasserräder und Windrotoren (Vintage-Treue 4). Muster wie in Vintage Story: Der Block ist nur die Nabe an der Achse; Rad und Segel
/// zeichnet das Spiel darum herum und lässt sie drehen, ohne eigene Blöcke. Was das Rad überstreicht, muss frei bleiben (Luft, Wasser,
/// Gras). Jeder sichtbare Zustand (Achsrichtung, Segelsätze, Ausbaustufe) ist eine eigene Blockkennung, damit der Zeichner ihn ohne
/// Nachricht vom Server kennt. Die Kraft rechnen Server und Zeichner mit denselben Regeln aus der Welt.
/// </summary>
public static class Rotors
{
    /// <summary>Vintage Story: 4 Segel ergeben einen Satz; jeder Satz verlängert die Segel um einen Block.</summary>
    public const int SailsPerSet = 4;

    /// <summary>Segelsätze wie in Vintage Story: Holzrotor bis 5 (11 × 11), Eisenrotor bis 10 (21 × 21).</summary>
    public const int SmallSailSets = 5, LargeSailSets = 10;

    /// <summary>So viele Sätze liegen in den alten Blocknummern, die weiteren ab <see cref="BlockIds.SailFirst"/>.</summary>
    private const int OldSmallSets = 2, OldLargeSets = 4;

    /// <summary>Kraft je Segelsatz bei vollem Wind: Vintage Story 20 kN (Holz) und 25 kN (Eisen); hier 20 kN ≈ 3 Kraft.</summary>
    public const int SmallPowerPerSet = 3, LargePowerPerSet = 4;

    /// <summary>Nur für Tests und den Probelauf: Alle Windräder drehen mit diesem Wind, gleich wie er gerade weht.</summary>
    public static double? HeldWind { get; set; }

    /// <summary>Der Wind, mit dem ein Windrad an dieser Säule jetzt dreht, 0 bis 1.</summary>
    public static double WindAt(IBlockAccess world, int x, int z) =>
        System.Math.Clamp(HeldWind ?? (world as IWindAccess)?.MillWind(x, z) ?? Winds.MeanForce, 0, 1);

    /// <summary>Wasserrad: Kraft je Schaufelfeld in fließendem Wasser und Höchstwert (Vintage Story nennt keine Zahlen).</summary>
    public const int WaterPowerPerCell = 2, SmallWaterMax = 6, LargeWaterMax = 14;

    /// <summary>Großes Wasserrad: Ausbaustufen um das kleine (Speichen, Kranz, Schaufeln) und die Bretter je Stufe (Vintage Story: 48 je Kranz und Schaufeln, dazu Balken).</summary>
    public const int LargeWheelStages = 3;

    public static readonly int[] StagePlanks = [32, 48, 48];

    public static readonly string[] StageNames = ["Speichen", "Radkranz", "Schaufeln"];

    /// <summary>
    /// Das kleine Wasserrad wird auf der Nabe gebaut (Vintage Story, waterwheel.json: 16 Stützbalken, 48 Bretter, 16 Balken, 8 Nägel und
    /// Bänder, 48 Bretter, je 4 Harz; ein Balken zählt wie 4 Bretter). Rechtsklick mit Brettern oder Nägeln setzt die nächste Stufe an.
    /// </summary>
    public static readonly (string Name, ushort Item, int Count, int Resin)[] SmallStages =
        [("Speichen", ItemIds.Board0, 64, 0), ("Radkranz", ItemIds.Board0, 48, 4), ("Streben", ItemIds.Board0, 64, 4), ("Beschläge", ItemIds.Nails0, 8, 0),
            ("Schaufeln", ItemIds.Board0, 48, 4)];

    /// <summary>Ist das kleine Wasserrad noch im Bau (nur die Nabe oder ein Teil des Rads)?</summary>
    public static bool IsBuilding(RotorState s) => s.Kind == RotorKind.WaterSmall && s.Level > 0;

    private static readonly Dictionary<ushort, RotorState> ById = new();
    private static readonly Dictionary<RotorState, ushort> ByState = new();

    static Rotors()
    {
        Add(BlockIds.WaterWheel, RotorKind.WaterSmall, 0, 0);
        Add(BlockIds.RotorFirst, RotorKind.WaterSmall, 1, 0);
        ushort id = BlockIds.RotorFirst + 1;
        for (int stage = 1; stage <= LargeWheelStages; stage++)
        for (int axis = 0; axis < 2; axis++)
            Add(id++, RotorKind.WaterLarge, axis, stage);
        Add(BlockIds.Windmill, RotorKind.WindSmall, 0, 0);
        Add(id++, RotorKind.WindSmall, 1, 0);
        for (int s = 1; s <= OldSmallSets; s++)
        for (int axis = 0; axis < 2; axis++)
            Add(id++, RotorKind.WindSmall, axis, s);
        if (id != BlockIds.WindmillLarge) throw new InvalidOperationException($"Rotor-Kennungen verrutscht: {id}");
        Add(id++, RotorKind.WindLarge, 0, 0);
        Add(id++, RotorKind.WindLarge, 1, 0);
        for (int s = 1; s <= OldLargeSets; s++)
        for (int axis = 0; axis < 2; axis++)
            Add(id++, RotorKind.WindLarge, axis, s);
        if (id != BlockIds.RotorLast + 1) throw new InvalidOperationException($"Rotor-Kennungen verrutscht: {id}");
        ushort more = BlockIds.SailFirst;
        for (int s = OldSmallSets + 1; s <= SmallSailSets; s++)
        for (int axis = 0; axis < 2; axis++)
            Add(more++, RotorKind.WindSmall, axis, s);
        for (int s = OldLargeSets + 1; s <= LargeSailSets; s++)
        for (int axis = 0; axis < 2; axis++)
            Add(more++, RotorKind.WindLarge, axis, s);
        if (more != BlockIds.SailLast + 1) throw new InvalidOperationException($"Rotor-Kennungen verrutscht: {more}");
        for (int stage = 1; stage <= SmallStages.Length; stage++)
        for (int axis = 0; axis < 2; axis++)
            Add((ushort)(BlockIds.WheelBuildFirst + (stage - 1) * 2 + axis), RotorKind.WaterSmall, axis, stage);
    }

    private static void Add(ushort id, RotorKind kind, int axis, int level)
    {
        var st = new RotorState(kind, axis, level);
        ById[id] = st;
        ByState[st] = id;
    }

    /// <summary>Alle Kennungen von Rädern und Rotoren.</summary>
    public static IEnumerable<ushort> AllIds => ById.Keys;

    public static RotorState State(ushort id) => ById.TryGetValue(id, out var s) ? s : default;

    public static bool Is(ushort id) => ById.ContainsKey(id);

    public static ushort Make(RotorKind kind, int axis, int level) => ByState[new RotorState(kind, axis & 1, level)];

    public static ushort Make(RotorState s) => ByState[s];

    /// <summary>Der Gegenstand zum Block (gibt es beim Abbauen zurück).</summary>
    public static ushort ItemOf(ushort id) => State(id).Kind switch
    {
        RotorKind.WaterSmall or RotorKind.WaterLarge => BlockIds.WaterWheel,
        RotorKind.WindSmall => BlockIds.Windmill,
        RotorKind.WindLarge => BlockIds.WindmillLarge,
        _ => id,
    };

    /// <summary>Achse aus der Blickrichtung beim Setzen: man schaut entlang der Achse auf das Rad.</summary>
    public static int AxisFromFacing(int facing) => (facing & 1) == 0 ? 1 : 0;

    /// <summary>Höchste Stufe: Segelsätze oder Ausbaustufe.</summary>
    public static int MaxLevel(RotorKind kind) => kind switch
    {
        RotorKind.WaterLarge => LargeWheelStages,
        RotorKind.WindSmall => SmallSailSets,
        RotorKind.WindLarge => LargeSailSets,
        _ => 0,
    };

    /// <summary>Wie weit das Rad über die Nabe hinausreicht (Blöcke): 1 = 3 × 3, 2 = 5 × 5, 10 = 21 × 21.</summary>
    public static int Radius(RotorState s) => s.Kind switch
    {
        RotorKind.WaterSmall => 1,
        RotorKind.WaterLarge => 2,
        RotorKind.WindSmall or RotorKind.WindLarge => s.Level,
        _ => 0,
    };

    /// <summary>Feld (a quer, b hoch) in der Ebene des Rads.</summary>
    public static BlockPos Cell(BlockPos hub, int axis, int a, int b) =>
        axis == 0 ? new BlockPos(hub.X, hub.Y + b, hub.Z + a) : new BlockPos(hub.X + a, hub.Y + b, hub.Z);

    private static readonly List<(int A, int B)>[] Disks = Enumerable.Range(0, LargeSailSets + 1).Select(BuildDisk).ToArray();

    private static List<(int A, int B)> BuildDisk(int r)
    {
        var list = new List<(int, int)>();
        for (int b = -r; b <= r; b++)
        for (int a = -r; a <= r; a++)
        {
            // Feld gehört dazu, wenn sein nächster Punkt innerhalb des Halbmessers r + ½ liegt
            double na = System.Math.Max(0, System.Math.Abs(a) - 0.5), nb = System.Math.Max(0, System.Math.Abs(b) - 0.5);
            if ((a != 0 || b != 0) && na * na + nb * nb < (r + 0.5) * (r + 0.5)) list.Add((a, b));
        }
        return list;
    }

    /// <summary>Felder, die ein Rad mit diesem Halbmesser überstreicht (ohne die Nabe): bis 5 × 5 das volle Quadrat, größer rund ohne Ecken.</summary>
    public static IReadOnlyList<(int A, int B)> Disk(int radius) => Disks[System.Math.Clamp(radius, 0, Disks.Length - 1)];

    /// <summary>Äußerer Ring: hier sitzen die Schaufeln eines Wasserrads.</summary>
    public static IEnumerable<(int A, int B)> Ring(int radius)
    {
        var inner = radius > 0 ? Disk(radius - 1).ToHashSet() : [];
        return Disk(radius).Where(c => !inner.Contains(c));
    }

    /// <summary>Darf das Rad durch dieses Feld streichen? Luft, Wasser und Gras ja, alles Feste nein.</summary>
    public static bool IsFree(ushort id) => id == BlockIds.Air || BlockRegistry.IsLiquid(id) || BlockRegistry.Get(id).Replaceable;

    /// <summary>Das erste Feld, in dem etwas im Weg ist, oder null.</summary>
    public static BlockPos? Obstruction(IBlockAccess world, BlockPos hub, RotorState s)
    {
        foreach (var (a, b) in Disk(Radius(s)))
        {
            var p = Cell(hub, s.Axis, a, b);
            if (!IsFree(world.GetBlock(p.X, p.Y, p.Z))) return p;
        }
        return null;
    }

    /// <summary>So viel schiebt ruhiges Flusswasser im Vergleich zu fließendem Wasser und zum schnellen Bach.</summary>
    public const double CalmPush = 0.5;

    /// <summary>Wie viele Schaufelfelder fließendes Wasser schiebt; ruhiges Flusswasser zählt <see cref="CalmPush"/>.</summary>
    public static double PaddlePush(IBlockAccess world, BlockPos hub, RotorState s)
    {
        double push = 0;
        foreach (var (a, b) in Ring(Radius(s)))
        {
            var p = Cell(hub, s.Axis, a, b);
            ushort id = world.GetBlock(p.X, p.Y, p.Z);
            if (BlockRegistry.IsFlowingWater(id) || Streams.IsFast(id)) push++;
            else if (Streams.Is(id)) push += CalmPush;
        }
        return push;
    }

    /// <summary>Schaufelfelder in fließendem Wasser oder im Fluss.</summary>
    public static int FlowingPaddles(IBlockAccess world, BlockPos hub, RotorState s)
    {
        int n = 0;
        foreach (var (a, b) in Ring(Radius(s)))
        {
            var p = Cell(hub, s.Axis, a, b);
            if (world.GetBlock(p.X, p.Y, p.Z) is var id && (BlockRegistry.IsFlowingWater(id) || Streams.Is(id))) n++;
        }
        return n;
    }

    /// <summary>
    /// Wind nach Höhe wie in Vintage Story: ab 10 Blöcken über dem Meer je Block 1 % mehr; darunter weniger
    /// (4 Blöcke unter dem Meer −50 %, 16 Blöcke −80 %, höchstens −96,5 %).
    /// </summary>
    public static double HeightFactor(int y)
    {
        int above = y - WorldConstants.SeaLevel;
        if (above >= 10) return System.Math.Pow(1.01, above - 10);
        if (above >= 0) return 1;
        int d = -above;
        double f = d <= 4 ? 1 - 0.125 * d : d <= 16 ? 0.5 - 0.025 * (d - 4) : 0.2 - 0.0125 * (d - 16);
        return System.Math.Max(0.035, f);
    }

    /// <summary>Unter freiem Himmel? (Vintage Story: Windräder brauchen Sonnenlicht 5 oder mehr, also nicht drinnen und nicht unter Tage.)</summary>
    public static bool OpenSky(IBlockAccess world, BlockPos hub)
    {
        int top = System.Math.Min(WorldConstants.WorldHeight - 1, hub.Y + 48);
        for (int y = hub.Y + 1; y <= top; y++)
            if (world.GetBlock(hub.X, y, hub.Z) is var id && (BlockRegistry.IsOpaque(id) || Built.CoversSky(id))) return false;
        return true;
    }

    /// <summary>Vintage Story: Ein anderer Rotor mit Segeln innerhalb des 1,5-fachen Segelhalbmessers halbiert die Kraft (Verwirbelung).</summary>
    public static bool Turbulent(IBlockAccess world, BlockPos hub, RotorState s)
    {
        double reach = 1.5 * Radius(s);
        int r = (int)System.Math.Ceiling(reach);
        // bei großen Segeln sind das zehntausende Felder: je Chunk nur einmal nachschlagen
        var chunks = world as IChunkSource;
        ChunkPos at = default;
        Chunk? chunk = null;
        bool known = false;
        const int m = WorldConstants.ChunkMask;
        for (int dy = -r; dy <= r; dy++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            if ((dx | dy | dz) == 0 || dx * dx + dy * dy + dz * dz > reach * reach) continue;
            var p = new BlockPos(hub.X + dx, hub.Y + dy, hub.Z + dz);
            ushort id;
            if (chunks is null || !WorldConstants.IsInsideHeight(p.Y)) id = world.GetBlock(p.X, p.Y, p.Z);
            else
            {
                if (!known || at != p.Chunk) (at, chunk, known) = (p.Chunk, chunks.GetChunk(p.Chunk), true);
                id = chunk?.Get(p.X & m, p.Y & m, p.Z & m) ?? BlockIds.Air;
            }
            var o = State(id);
            if (o.IsWind && o.Level > 0) return true;
        }
        return false;
    }

    /// <summary>Kraft, die das Rad gerade hergibt (0, wenn es nicht dreht).</summary>
    public static int Power(IBlockAccess world, BlockPos hub, ushort id)
    {
        var s = State(id);
        if (s.Kind == RotorKind.None) return 0;
        if (s.IsWater)
        {
            if (s.Kind == RotorKind.WaterLarge && s.Level < LargeWheelStages || IsBuilding(s)) return 0;
            if (Obstruction(world, hub, s) is not null) return 0;
            int max = s.Kind == RotorKind.WaterSmall ? SmallWaterMax : LargeWaterMax;
            return System.Math.Min(max, (int)System.Math.Round(PaddlePush(world, hub, s) * WaterPowerPerCell));
        }
        if (s.Level == 0 || Obstruction(world, hub, s) is not null || !OpenSky(world, hub)) return 0;
        int perSet = s.Kind == RotorKind.WindSmall ? SmallPowerPerSet : LargePowerPerSet;
        double wind = WindAt(world, hub.X, hub.Z);
        if (wind <= 0) return 0;
        double p = s.Level * perSet * wind * HeightFactor(hub.Y) * (Turbulent(world, hub, s) ? 0.5 : 1);
        return (int)System.Math.Round(p);
    }

    /// <summary>Höchste Kraft dieser Art und Stufe (für die Drehgeschwindigkeit im Bild).</summary>
    public static int MaxPower(RotorState s) => s.Kind switch
    {
        RotorKind.WaterSmall => SmallWaterMax,
        RotorKind.WaterLarge => LargeWaterMax,
        RotorKind.WindSmall => System.Math.Max(1, s.Level) * SmallPowerPerSet,
        RotorKind.WindLarge => System.Math.Max(1, s.Level) * LargePowerPerSet,
        _ => 1,
    };

    /// <summary>Drehgeschwindigkeit im Bild (Bogenmaß je Sekunde): große Räder drehen langsamer.</summary>
    public static float SpinSpeed(RotorState s, int power)
    {
        if (power <= 0) return 0;
        double full = s.Kind switch
        {
            RotorKind.WaterSmall => 1.1,
            RotorKind.WaterLarge => 0.7,
            RotorKind.WindSmall => 1.3,
            _ => 0.8,
        };
        return (float)(full * System.Math.Min(1.0, (double)power / MaxPower(s)));
    }

    /// <summary>Name mit Zustand, etwa „Windrotor mit 2 Segelsätzen“.</summary>
    public static string Describe(RotorState s) => s.Kind switch
    {
        RotorKind.WaterSmall when s.Level == 1 => "Wasserradnabe (das Rad fehlt noch)",
        RotorKind.WaterSmall when s.Level > 1 => $"Kleines Wasserrad im Bau (Stufe {s.Level - 1} von {SmallStages.Length})",
        RotorKind.WaterSmall => "Kleines Wasserrad (3 × 3)",
        RotorKind.WaterLarge when s.Level < LargeWheelStages => $"Großes Wasserrad im Bau (Stufe {s.Level} von {LargeWheelStages})",
        RotorKind.WaterLarge => "Großes Wasserrad (5 × 5)",
        RotorKind.WindSmall or RotorKind.WindLarge when s.Level == 0 => (s.Kind == RotorKind.WindSmall ? "Windrotor" : "Großer Windrotor") + " ohne Segel",
        RotorKind.WindSmall => $"Windrotor mit {Sets(s.Level)} ({2 * s.Level + 1} × {2 * s.Level + 1})",
        RotorKind.WindLarge => $"Großer Windrotor mit {Sets(s.Level)} ({2 * s.Level + 1} × {2 * s.Level + 1})",
        _ => "",
    };

    private static string Sets(int n) => n == 1 ? "einem Segelsatz" : $"{n} Segelsätzen";
}
