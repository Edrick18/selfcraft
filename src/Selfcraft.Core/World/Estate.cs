using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    // Hof von allein (Moderne, siehe World/Estate.cs)
    public const ushort PlantingSoil = EstateFrom;          // Pflanzerde
    public const ushort PlantingField = EstateFrom + 1;     // Acker daraus
    public const ushort FieldRail = EstateFrom + 2;         // Feldschiene: Achse X (4: Prellbock keiner, am kleinen, am großen Ende, an beiden), Achse Z (4)
    public const ushort FieldGantry = EstateFrom + 10;      // Ernte-Portal (Schaltkasten auf der Schiene): ohne Strom (4 Richtungen zum Feld), mit Strom (4)
    public const ushort ClimateUnit = EstateFrom + 18;      // Klimagerät: hängt kühlend, hängt heizend, steht kühlend, steht heizend; je aus (4), läuft (4)
}

/// <summary>Warum ein Ernte-Portal kein Feld vor sich hat.</summary>
public enum GantryFault : byte
{
    None,

    /// <summary>Gegenüber liegt keine zweite Schiene im richtigen Abstand.</summary>
    NoFarRail,

    /// <summary>Schon über dem Schaltkasten ist kein Platz für das Portal.</summary>
    Blocked,
}

/// <summary>
/// Das Feld eines Ernte-Portals: die Schienenreihe mit dem Schaltkasten (<paramref name="Core"/>), <paramref name="Width"/> Felder in
/// Richtung <paramref name="Facing"/> und dahinter die zweite Reihe. Reihen zählen ab dem Schaltkasten, von <paramref name="First"/> (≤ 0) bis
/// <paramref name="Last"/> (≥ 0), nach rechts, wenn man über das Feld blickt. Felder zählen ab der eigenen Schiene (0 bis Breite − 1); −1 und
/// die Breite sind die Schienen selbst.
/// </summary>
public readonly record struct GantryField(BlockPos Core, int Facing, int Width, int First, int Last)
{
    /// <summary>Ein Ende der Fahrt ist kein Schienenende, sondern ein Block im Weg.</summary>
    public bool Obstructed { get; init; }

    public int Rows => Last - First + 1;

    /// <summary>Stelle auf Höhe der Schienen und Pflanzen.</summary>
    public BlockPos At(int row, int column) => Estate.At(Core, Facing, row, column);

    /// <summary>Acker unter dieser Stelle.</summary>
    public BlockPos Ground(int row, int column) => At(row, column).Offset(0, -1, 0);

    /// <summary>Die Plätze hinter den Schienenenden (dort stehen Truhe, Lagerzugang oder Band) mit der Reihe, aus der das Portal sie erreicht.</summary>
    public IEnumerable<(BlockPos Pos, int Row, int Column)> Stores()
    {
        foreach (int column in (int[])[-1, Width])
        {
            yield return (At(Last + 1, column), Last, column);
            yield return (At(First - 1, column), First, column);
        }
    }
}

/// <summary>
/// Stellung des Portals: wie weit es gefahren ist (Blöcke ab dem Schaltkasten), wo die Katze steht (Feld, von der eigenen Schiene aus) und wie
/// weit der Arm unten ist (0 oben bis 1 am Boden).
/// </summary>
public readonly record struct GantryPose(double Along, double Across, double Arm);

/// <summary>
/// Moderne, Gruppe „Hof von allein“: Ernte-Portal, Klimagerät, Gewächshaus, Pflanzerde. Kennungen ab <see cref="BlockIds.EstateFrom"/>. Alle Zahlen vorläufig (Entwurf von Claude).
///
/// <para><b>Ernte-Portal:</b> Kernblock ist der Schaltkasten auf einer Schiene; das Portal selbst ist kein Block, sondern eine Stellung
/// (<see cref="GantryPose"/>), die der Server fortschreibt und das Spiel zeichnet. Beide rechnen mit <see cref="Step"/>.</para>
///
/// <para><b>Klimagerät:</b> hält die Luft eines geschlossenen Raums (<see cref="Rooms"/>) auf der Wunschtemperatur, soweit seine Leistung reicht.</para>
/// </summary>
public static class Estate
{
    // ---------------- Kacheln (TextureAtlas.Estate.cs) ----------------

    public const int TileSoil = 0, TileSoilField = 1, TileRail = 2, TileSleeper = 3, TilePaint = 4, TileSteel = 5, TileHazard = 6, TileCabinet = 7, TileCabinetDoor = 8,
        TileLampOff = 9, TileLampOn = 10, TileCasing = 11, TileLouver = 12, TileBlade = 13, TileLampCool = 14, TileLampHeat = 15, TileDark = 16, TileClaw = 17,
        TileContact = 18, TileCrate = 19, TileLampIdle = 20, TileTread = 21, TileCasingSide = 22, TilePaintEnd = 23, TileScale = 24;

    public static int Tile(int k) => Modern.Tile(ModernGroup.Estate, k);

    // ---------------- Blöcke ----------------

    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.PlantingSoil, "planting_soil", $"Pflanzerde ({Soil.MadePercent} %)")
        {
            Render = RenderKind.Opaque, Hardness = 0.6f, Material = BlockMaterial.Soil, Interactable = false, Tile = TileSoil,
        },
        new(BlockIds.PlantingField, "planting_field", $"Acker aus Pflanzerde ({Soil.MadePercent} %)")
        {
            Render = RenderKind.Opaque, Hardness = 0.6f, Material = BlockMaterial.Soil, Interactable = false, Tile = TileSoil,
            // wie jeder Acker gibt er beim Abbauen nichts her
            Tune = (def, _) => def with { Drop = BlockIds.Air, TileTop = Tile(TileSoilField) },
        },
        new(BlockIds.FieldRail, "field_rail", "Feldschiene")
        {
            Extra = 8, Part = ElectricPart.Rail, Solid = false, Interactable = false, Hardness = 0.6f, Tile = TileRail,
            Box = n => n < 4 ? ((byte)0, (byte)0, (byte)3, (byte)16, (byte)3, (byte)13) : ((byte)3, (byte)0, (byte)0, (byte)13, (byte)3, (byte)16),
            Tune = (def, _) => def with { NeedsSupport = true },
        },
        new(BlockIds.FieldGantry, "field_gantry", "Ernte-Portal")
        {
            Faced = true, HasOn = true, Part = ElectricPart.Device, Container = ContainerKind.Gantry, Hardness = 2.5f, Tile = TileCabinet,
            Box = n => (n & 3) switch // nur der Schaltkasten an der Seite, die vom Feld weg zeigt
            {
                0 => ((byte)2, (byte)0, (byte)11, (byte)14, (byte)16, (byte)16),
                1 => ((byte)0, (byte)0, (byte)2, (byte)5, (byte)16, (byte)14),
                2 => ((byte)2, (byte)0, (byte)0, (byte)14, (byte)16, (byte)5),
                _ => ((byte)11, (byte)0, (byte)2, (byte)16, (byte)16, (byte)14),
            },
            Tune = (def, _) => def with { NeedsSupport = true },
        },
        new(BlockIds.ClimateUnit, "climate_unit", "Klimagerät")
        {
            Faced = true, HasOn = true, Extra = 32, Part = ElectricPart.Device, Container = ContainerKind.Climate, Hangs = true, Stands = n => (n & 16) != 0, Hardness = 1.5f, Tile = TileCasing,
            Box = n => Standing((ushort)(BlockIds.ClimateUnit + n)) ? TurnBox(n & 3, 1, 0, 2, 15, 16, 11) : TurnBox(n & 3, 1, 3, 0, 15, 13, 7),
        },
    ];

    /// <summary>Kasten, für die Richtung Norden (Rückseite an z = 0) angegeben, in die Richtung <paramref name="facing"/> gedreht.</summary>
    private static (byte, byte, byte, byte, byte, byte) TurnBox(int facing, int x0, int y0, int z0, int x1, int y1, int z1)
    {
        var (a, b, c, d) = facing switch
        {
            0 => (x0, z0, x1, z1),
            1 => (16 - z1, x0, 16 - z0, x1),
            2 => (16 - x1, 16 - z1, 16 - x0, 16 - z0),
            _ => (z0, 16 - x1, z1, 16 - x0),
        };
        return ((byte)a, (byte)y0, (byte)b, (byte)c, (byte)y1, (byte)d);
    }

    // ---------------- Schiene ----------------

    public static bool IsRail(ushort id) => id >= BlockIds.FieldRail && id < BlockIds.FieldRail + 8;
    public static bool IsGantry(ushort id) => id >= BlockIds.FieldGantry && id < BlockIds.FieldGantry + 8;

    /// <summary>Verlust je Block Schiene (Anteil) und so viele Watt gehen höchstens hindurch: wie ein gutes Kabel.</summary>
    public const double RailLoss = 0.002, RailMaxWatts = 600;

    /// <summary>Achse eines Stücks Schiene: 0 läuft längs X, 1 längs Z; −1, wenn dort keins liegt. Unter dem Schaltkasten geht die Schiene weiter.</summary>
    public static int RailAxis(ushort id) => IsRail(id) ? (id - BlockIds.FieldRail) >> 2 : IsGantry(id) ? Modern.FacingOf(id) & 1 : -1;

    /// <summary>Hat die Schiene am kleinen (<paramref name="far"/> falsch) oder großen Ende einen Prellbock?</summary>
    public static bool HasStop(ushort id, bool far) => IsRail(id) && ((id - BlockIds.FieldRail) >> (far ? 1 : 0) & 1) != 0;

    /// <summary>Schiene dieser Achse an dieser Stelle, mit Prellböcken dort, wo sie nicht weitergeht.</summary>
    public static ushort Rail(IBlockAccess w, BlockPos p, int axis)
    {
        bool Goes(int step) => RailAxis(w.GetBlock(p.X + (axis == 0 ? step : 0), p.Y, p.Z + (axis == 0 ? 0 : step))) == axis;
        return (ushort)(BlockIds.FieldRail + axis * 4 + (Goes(-1) ? 0 : 1) + (Goes(1) ? 0 : 2));
    }

    /// <summary>Achse beim Setzen: wie eine Schiene, an die sie anschließt (zuerst in Blickrichtung), sonst in Blickrichtung.</summary>
    public static int RailAxisFor(IBlockAccess w, BlockPos p, int look)
    {
        int seen = 1 - (look & 1);
        foreach (int axis in (int[])[seen, 1 - seen])
            foreach (int step in (int[])[-1, 1])
                if (RailAxis(w.GetBlock(p.X + (axis == 0 ? step : 0), p.Y, p.Z + (axis == 0 ? 0 : step))) == axis) return axis;
        return seen;
    }

    // ---------------- Ernte-Portal: das Feld ----------------

    /// <summary>So viele Felder dürfen zwischen den beiden Schienen liegen.</summary>
    public const int MinWidth = 3, MaxWidth = 9;

    /// <summary>
    /// So hoch ist das Portal (Blöcke ab der Schiene). Zwischen den Schienen braucht es erst ab <see cref="ClearHeight"/> Platz: Darunter gehen
    /// Spieler hindurch, stehen Zäune, Rieselrohre und Beregner. Über den Schienen fahren die Beine.
    /// </summary>
    public const int Height = 4, ClearHeight = 2;

    /// <summary>Watt beim Fahren und im Stand.</summary>
    public const double DriveWatts = 120, IdleWatts = 5;

    /// <summary>Blöcke je Sekunde: das Portal auf den Schienen, die Katze am Querträger; Hübe des Arms je Sekunde.</summary>
    public const double DriveSpeed = 1.5, TrolleySpeed = 3, ArmSpeed = 1.6;

    /// <summary>Pflanzen gelten als zu schlecht versorgt, wenn ihr Hauptnährstoff mitsamt dem, was noch im Boden wirkt, unter diesem Wert liegt.</summary>
    public const double FertilizeBelow = 50;

    /// <summary>Stelle auf Höhe der Schiene: <paramref name="row"/> Blöcke die Schiene entlang, <paramref name="column"/> Felder von ihr weg.</summary>
    public static BlockPos At(BlockPos core, int facing, int row, int column)
    {
        var (fx, fz) = Facings.Dir(facing);
        return new BlockPos(core.X - fz * row + fx * (column + 1), core.Y, core.Z + fx * row + fz * (column + 1));
    }

    /// <summary>Richtung der Fahrt (Reihen zählen dorthin) als Schritt in X und Z.</summary>
    public static (int X, int Z) Along(int facing)
    {
        var (fx, fz) = Facings.Dir(facing);
        return (-fz, fx);
    }

    /// <summary>
    /// Das Feld vor einem Schaltkasten: die nächste gleichlaufende Schiene gegenüber (<see cref="MinWidth"/> bis <see cref="MaxWidth"/> Felder
    /// dazwischen) und so weit nach beiden Seiten, wie beide Schienen liegen und das Portal hindurchpasst. Null mit dem Grund, wenn es keins gibt.
    /// Was nicht geladen ist, zählt als Ende.
    /// </summary>
    public static GantryField? FieldAt(IBlockAccess w, BlockPos core, int facing, out GantryFault fault)
    {
        fault = GantryFault.NoFarRail;
        int axis = facing & 1;
        for (int width = MinWidth; width <= MaxWidth; width++)
        {
            if (!OnRail(w, At(core, facing, 0, width), axis)) continue;
            if (!Passes(w, core, facing, 0, width))
            {
                fault = GantryFault.Blocked;
                return null;
            }
            fault = GantryFault.None;
            bool obstructed = false;
            int Reach(int step)
            {
                for (int row = step; ; row += step)
                {
                    if (!OnRail(w, At(core, facing, row, -1), axis) || !OnRail(w, At(core, facing, row, width), axis)) return row - step;
                    if (Passes(w, core, facing, row, width)) continue;
                    obstructed = true;
                    return row - step;
                }
            }
            int first = Reach(-1), last = Reach(1);
            return new GantryField(core, facing, width, first, last) { Obstructed = obstructed };
        }
        return null;
    }

    /// <summary>Liegt hier eine Schiene dieser Achse (ein zweiter Schaltkasten beendet die Reihe)?</summary>
    private static bool OnRail(IBlockAccess w, BlockPos p, int axis) => w.IsLoaded(p.X, p.Y, p.Z) && w.GetBlock(p.X, p.Y, p.Z) is var id && IsRail(id) && RailAxis(id) == axis;

    /// <summary>Passt das Portal in dieser Reihe hindurch? Über den Schienen die Beine, dazwischen Querträger und gehobener Arm.</summary>
    public static bool Passes(IBlockAccess w, BlockPos core, int facing, int row, int width)
    {
        for (int column = -1; column <= width; column++)
        {
            var p = At(core, facing, row, column);
            for (int dy = column < 0 || column == width ? 1 : ClearHeight; dy < Height; dy++)
                if (BlockRegistry.IsSolid(w.GetBlock(p.X, p.Y + dy, p.Z))) return false;
        }
        return true;
    }

    /// <summary>Fährt auf diesen Schienen schon ein Portal (auf derselben Reihe oder gegenüber)?</summary>
    public static bool Occupied(IBlockAccess w, BlockPos core, int facing)
    {
        int axis = facing & 1;
        bool Row(BlockPos start, bool self)
        {
            if (!self && IsGantry(w.GetBlock(start.X, start.Y, start.Z))) return true;
            foreach (int step in (int[])[-1, 1])
                for (int i = step; ; i += step)
                {
                    var p = start.Offset(axis == 0 ? i : 0, 0, axis == 0 ? 0 : i);
                    ushort id = w.GetBlock(p.X, p.Y, p.Z);
                    if (IsGantry(id) && RailAxis(id) == axis) return true;
                    if (RailAxis(id) != axis) break;
                }
            return false;
        }
        if (Row(core, self: true)) return true;
        for (int width = MinWidth; width <= MaxWidth; width++)
        {
            var far = At(core, facing, 0, width);
            if (RailAxis(w.GetBlock(far.X, far.Y, far.Z)) == axis) return Row(far, self: false);
        }
        return false;
    }

    /// <summary>Richtung des Schaltkastens beim Setzen auf eine Schiene dieser Achse: zum Feld mit der zweiten Schiene (zuerst in Blickrichtung), sonst in Blickrichtung.</summary>
    public static int GantryFacingFor(IBlockAccess w, BlockPos p, int axis, int look)
    {
        // Wer die Schiene entlangblickt, meint keine Seite: dann die erste, auf der etwas liegt
        int first = (look & 1) == axis ? look & 3 : axis;
        foreach (int f in (int[])[first, first ^ 2])
            for (int width = MinWidth; width <= MaxWidth; width++)
                if (OnRail(w, At(p, f, 0, width), axis)) return f;
        return first;
    }

    // ---------------- Ernte-Portal: Bewegung ----------------

    private static double Approach(double from, double to, double by) => from < to ? System.Math.Min(to, from + by) : System.Math.Max(to, from - by);

    /// <summary>
    /// So bewegt sich das Portal in <paramref name="dt"/> Sekunden auf sein Ziel zu: erst den Arm heben, dann fahren (Portal und Katze zugleich),
    /// am Ort den Arm senken. Server und Spiel rechnen beide hiermit.
    /// </summary>
    public static GantryPose Step(GantryPose p, GantryPose to, double dt)
    {
        if (p.Along == to.Along && p.Across == to.Across) return p with { Arm = Approach(p.Arm, to.Arm, ArmSpeed * dt) };
        if (p.Arm > 0) return p with { Arm = Approach(p.Arm, 0, ArmSpeed * dt) };
        return p with { Along = Approach(p.Along, to.Along, DriveSpeed * dt), Across = Approach(p.Across, to.Across, TrolleySpeed * dt) };
    }

    // ---------------- Ernte-Portal: Vorrat ----------------

    /// <summary>Felder im Fenster: Saatgut, Dünger, Ernte.</summary>
    public const int SeedSlots = 4, FertilizerSlots = 3, HarvestSlots = 14, HarvestFrom = SeedSlots + FertilizerSlots, GantrySlots = HarvestFrom + HarvestSlots;

    public static bool GantryAccepts(int slot, ushort item) =>
        slot < SeedSlots ? Farming.PlantedBy(item) is not null : slot < HarvestFrom && Nutrients.IsFertilizer(item);

    /// <summary>So viele Stück von jeder Sorte einer Ernte müssen noch Platz haben, bevor der Greifer zupackt (mehr gibt keine Pflanze).</summary>
    private const int HarvestRoom = 18;

    /// <summary>Was eine Ernte dieser Pflanze geben kann.</summary>
    public static ushort[] Yields(CropDef crop) => crop == Farming.Wheat ? [ItemIds.WheatSeeds, ItemIds.Wheat]
        : crop == Farming.Flax ? [ItemIds.FlaxSeeds, ItemIds.FlaxGrain, ItemIds.FlaxFibers]
        : crop.Produce == 0 ? [] : [crop.Seed, crop.Produce];

    /// <summary>Passt die ganze Ernte noch in die Erntefelder?</summary>
    public static bool FitsHarvest(ItemStack[] slots, IReadOnlyCollection<ushort> yields)
    {
        int free = 0, need = 0;
        for (int i = HarvestFrom; i < GantrySlots; i++) if (slots[i].IsEmpty) free++;
        foreach (ushort item in yields)
        {
            int room = 0;
            for (int i = HarvestFrom; i < GantrySlots; i++) if (slots[i].Id == item && !slots[i].IsEmpty) room += System.Math.Max(0, ItemRegistry.MaxStack(item) - slots[i].Count);
            if (room < HarvestRoom) need++;
        }
        return need <= free;
    }

    /// <summary>
    /// Eine Ernte einräumen: Samen füllen zuerst den eigenen Vorrat auf, alles andere kommt zur Ernte. Gibt zurück, was nicht hineinpasst.
    /// </summary>
    public static ItemStack Stow(ItemStack[] slots, ItemStack stack)
    {
        void Into(int from, int to, bool empty)
        {
            for (int i = from; i < to && !stack.IsEmpty; i++)
            {
                var s = slots[i];
                if (empty ? !s.IsEmpty : s.IsEmpty || !s.SameKind(stack)) continue;
                int have = s.IsEmpty ? 0 : s.Count, put = System.Math.Min(stack.Count, ItemRegistry.MaxStack(stack.Id) - have);
                if (put <= 0) continue;
                slots[i] = stack.WithCount(have + put) with { Data = s.IsEmpty ? stack.Data : Farming.MergedData(s, stack.WithCount(put)) };
                stack = stack.WithCount(stack.Count - put);
            }
        }
        if (Farming.PlantedBy(stack.Id) is not null)
        {
            Into(0, SeedSlots, empty: false);
            if (!slots.Take(SeedSlots).Any(s => !s.IsEmpty && s.Id == stack.Id)) Into(0, SeedSlots, empty: true);
        }
        Into(HarvestFrom, GantrySlots, empty: false);
        Into(HarvestFrom, GantrySlots, empty: true);
        return stack;
    }

    /// <summary>
    /// Braucht der Boden dieses Mittel für eine Pflanze, die von <paramref name="main"/> zehrt? Nur, wenn es genau diesen Nährstoff bringt, davon zu
    /// wenig da ist (<see cref="FertilizeBelow"/>, samt Vorrat) und nichts davon verloren ginge.
    /// </summary>
    public static bool Needs(SoilNutrients soil, SoilNutrients pending, Nutrient main, ushort fertilizer) =>
        soil[main] + pending[main] < FertilizeBelow && Nutrients.Effect(fertilizer) is { } effect
        && effect.Any(e => e.Nutrient == main) && effect.All(e => pending[e.Nutrient] + e.Amount <= Nutrients.MaxPending);

    // ---------------- Klimagerät ----------------

    public static bool IsClimateUnit(ushort id) => id >= BlockIds.ClimateUnit && id < BlockIds.ClimateUnit + 32;

    /// <summary>Steht das Klimagerät am Boden (sonst hängt es an der Wand hinter ihm)?</summary>
    public static bool Standing(ushort id) => IsClimateUnit(id) && (id - BlockIds.ClimateUnit & 16) != 0;

    /// <summary>Heizt es (Lämpchen orange) oder kühlt es (blau)?</summary>
    public static bool Heats(ushort id) => IsClimateUnit(id) && (id - BlockIds.ClimateUnit & 8) != 0;

    public static ushort ClimateBlock(int facing, bool standing, bool heats, bool on) =>
        (ushort)(BlockIds.ClimateUnit + (facing & 3) + (on ? 4 : 0) + (heats ? 8 : 0) + (standing ? 16 : 0));

    /// <summary>Wunschtemperatur: von, bis und beim Aufstellen (°C).</summary>
    public const int MinTarget = -18, MaxTarget = 28, StartTarget = 20;

    /// <summary>Verbrauch: Grundbedarf, Höchstleistung und so viele Watt je Grad Unterschied und Einheit Raumgröße (<see cref="RoomSize"/>).</summary>
    public const double ClimateIdleWatts = 5, ClimateMaxWatts = 400, WattsPerDegree = 0.25;

    /// <summary>So viele Grad je Sekunde ändert sich die Luft, wenn das Gerät läuft, wenn der Raum zu bleibt und wenn er offen steht.</summary>
    public const double RegulateRate = 0.25, DriftRate = 0.04, OpenRate = 1;

    /// <summary>Unter diesem Unterschied (Grad) hat das Gerät nichts zu tun.</summary>
    public const double ClimateSlack = 0.5;

    /// <summary>
    /// Raumgröße für den Verbrauch: Wärme geht durch die Wände verloren, und die wachsen langsamer als der Inhalt (Inhalt hoch zwei Drittel).
    /// Eine Kammer 3 × 3 × 3 hat 9, eine Stube 5 × 5 × 3 knapp 18, der größte Raum fast 200.
    /// </summary>
    public static double RoomSize(int cells) => System.Math.Pow(System.Math.Max(1, cells), 2.0 / 3);

    /// <summary>So viele Grad kommt ein einzelnes Gerät in einem Raum dieser Größe höchstens von der Temperatur weg, die er ohne Gerät hätte.</summary>
    public static double ClimateReach(int cells) => (ClimateMaxWatts - ClimateIdleWatts) / (WattsPerDegree * RoomSize(cells));

    /// <summary>
    /// Temperatur, auf die so viele Geräte mit Strom den Raum bringen: die Wunschtemperatur, oder so nah daran, wie ihre Leistung reicht.
    /// <paramref name="natural"/> ist die Temperatur ohne Gerät.
    /// </summary>
    public static double ClimateGoal(double natural, double target, int cells, int units) =>
        units <= 0 ? natural : System.Math.Clamp(target, natural - ClimateReach(cells) * units, natural + ClimateReach(cells) * units);

    /// <summary>Verbrauch eines von <paramref name="units"/> Geräten, die zusammen diesen Raum halten: je größer der Unterschied und der Raum, desto mehr.</summary>
    public static double ClimateWatts(double natural, double target, int cells, int units)
    {
        double degrees = System.Math.Abs(ClimateGoal(natural, target, cells, System.Math.Max(1, units)) - natural);
        return degrees < ClimateSlack ? ClimateIdleWatts
            : System.Math.Min(ClimateMaxWatts, ClimateIdleWatts + WattsPerDegree * degrees * RoomSize(cells) / System.Math.Max(1, units));
    }

    /// <summary>Die Luft im Raum nach <paramref name="seconds"/> Sekunden auf dem Weg zu <paramref name="goal"/>.</summary>
    public static double Regulate(double temperature, double goal, double rate, double seconds) => Approach(temperature, goal, rate * seconds);

    // ---------------- Gewächshaus ----------------

    /// <summary>So viel wärmer als draußen ist es unter Glas von selbst (wie in Vintage Story).</summary>
    public const double GreenhouseWarmth = 5;

    /// <summary>Ab diesem Anteil Glas über den Köpfen gilt ein Raum als Gewächshaus.</summary>
    public const double GreenhouseShare = 0.5;

    /// <summary>
    /// Ist der Raum ein Gewächshaus? Sein Dach muss überwiegend aus Glas sein, über dem nichts Undurchsichtiges mehr liegt. <paramref name="glass"/>
    /// entscheidet, was Glas ist (im Spiel <see cref="Glazing.IsGlass"/>).
    /// </summary>
    public static bool IsGreenhouse(IBlockAccess w, IReadOnlyCollection<BlockPos> cells, Func<ushort, bool>? glass = null)
    {
        glass ??= Glazing.IsGlass;
        var top = new Dictionary<(int, int), int>();
        foreach (var c in cells) top[(c.X, c.Z)] = System.Math.Max(top.GetValueOrDefault((c.X, c.Z), int.MinValue), c.Y);
        int clear = 0;
        foreach (var ((x, z), y) in top)
        {
            if (!glass(w.GetBlock(x, y + 1, z))) continue;
            bool sky = true;
            for (int yy = y + 2; yy < WorldConstants.WorldHeight && sky; yy++) sky = w.GetBlock(x, yy, z) is var id && !BlockRegistry.IsOpaque(id) && !Built.CoversSky(id);
            if (sky) clear++;
        }
        return clear > top.Count * GreenhouseShare;
    }

    // ---------------- Beim Anschauen ----------------

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (IsGantry(id))
            return FieldAt(world, pos, Modern.FacingOf(id), out var fault) is { } f ? $"{f.Width} × {f.Rows} Felder" : FaultText(fault);
        if (IsClimateUnit(id)) return !Modern.IsOn(id) ? "Aus" : Heats(id) ? "Heizt" : "Kühlt";
        return "";
    }

    public static string FaultText(GantryFault fault) => fault switch
    {
        GantryFault.NoFarRail => "Gegenüber fehlt die zweite Schiene",
        GantryFault.Blocked => "Kein Platz für das Portal",
        _ => "",
    };
}
