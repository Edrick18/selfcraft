using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Dampfkessel, zwei Blöcke lang: die Feuerung vorn (kalt, brennend), dahinter der Kessel mit dem Schornstein (kalt, brennend), je vier
    /// Richtungen. Die Richtung zeigt von der Feuertür nach hinten.
    /// </summary>
    public const ushort SteamBoiler = SteamFrom, SteamBoilerRear = SteamBoiler + 8, SteamBoilerEnd = SteamBoiler + 16;

    /// <summary>Gedämmte Dampfleitung. Dahinter sind sieben Kennungen frei.</summary>
    public const ushort SteamMain = SteamBoilerEnd;

    /// <summary>Dampfhammer, zwei Blöcke hoch und über dem Amboss: unten der Bär zwischen den Ständern, oben der Zylinder, je vier Richtungen.</summary>
    public const ushort SteamHammer = SteamFrom + 24, SteamHammerTop = SteamHammer + 4, SteamHammerEnd = SteamHammer + 8;

    /// <summary>Heizkörper: hängt kalt, hängt warm, steht kalt, steht warm, je vier Richtungen (zur Wand).</summary>
    public const ushort Radiator = SteamFrom + 32, RadiatorStanding = Radiator + 8, RadiatorEnd = Radiator + 16;
}

/// <summary>Ein Abnehmer im Dampfnetz: so viel Dampf will er, und so weit ist es bis zum nächsten Kessel (Blöcke).</summary>
public readonly record struct SteamLoad(BlockPos Pos, double Want, int Distance);

/// <summary>
/// So steht ein Dampfnetz gerade: was die Kessel hergeben, was in der Leitung verloren geht, was alle Abnehmer bräuchten, was zusammen aus den
/// Kesseln fließt (mit dem Verlust) und wer davon satt wird.
/// </summary>
public readonly record struct SteamBalance(double Supply, double Loss, double Wanted, double Drawn, IReadOnlySet<BlockPos> Served);

/// <summary>Alles, was an einem Dampfnetz hängt: die Kessel (ihre vordere Hälfte), die Zahl der Leitungsstücke, die Abnehmer mit ihrem Abstand.</summary>
public sealed record SteamNet(IReadOnlyList<BlockPos> Boilers, int Pipes, IReadOnlyList<(BlockPos Pos, int Distance)> Users);

/// <summary>
/// Industrie, Gruppe „Dampf“: Ein Kesselhaus versorgt über gedämmte Leitungen Dampfmaschinen, Dampfhammer, Dampfherd und Heizkörper.
/// Kennungen ab <see cref="BlockIds.SteamFrom"/>. Der Kessel sammelt Druck, solange er Feuer und Wasser hat; die Abnehmer bekommen ihren Dampf
/// der Reihe nach, die nächsten zuerst (<see cref="Serve"/>). Hier stehen die Regeln und Zahlen, alle vorläufig (Claude); Dampfhammer und
/// Heizkörper in Steam.Users.cs.
/// </summary>
public static partial class Steam
{
    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.SteamBoiler, "steam_boiler", "Dampfkessel")
        {
            Faced = true, HasOn = true, Extra = BlockIds.SteamBoilerEnd - BlockIds.SteamBoiler, OnName = "Dampfkessel unter Feuer", Container = ContainerKind.SteamBoiler,
            Hardness = 3, Light = 9, Tile = TilePlate, Tune = (def, n) => n >= BlockIds.SteamBoilerRear - BlockIds.SteamBoiler ? def with { LightEmission = 0 } : def,
        },
        new(BlockIds.SteamMain, "steam_main", "Dampfleitung")
        {
            Solid = false, Interactable = false, Hardness = 1, Tile = TileLagging, Render = RenderKind.Pipe, Box = _ => ((byte)4, (byte)4, (byte)4, (byte)12, (byte)12, (byte)12),
        },
        new(BlockIds.SteamHammer, "steam_hammer", "Dampfhammer")
        {
            Faced = true, Extra = BlockIds.SteamHammerEnd - BlockIds.SteamHammer, Container = ContainerKind.SteamHammer, Hardness = 3, Tile = TileFrame,
        },
        new(BlockIds.Radiator, "radiator", "Heizkörper")
        {
            Faced = true, HasOn = true, Extra = BlockIds.RadiatorEnd - BlockIds.Radiator, Container = ContainerKind.Radiator, Hangs = true, Stands = n => n >= BlockIds.RadiatorStanding - BlockIds.Radiator,
            Interactable = false, Hardness = 1.5f, Tile = TileRib, Render = RenderKind.Pipe,
            Box = n => n >= BlockIds.RadiatorStanding - BlockIds.Radiator ? TurnBox(n & 3, 1, 0, 2, 15, 15, 10) : TurnBox(n & 3, 1, 2, 1, 15, 15, 10),
        },
    ];

    /// <summary>
    /// Kacheln der Gruppe: verrußtes Kesselblech mit Nietreihen, Dämmung aus Leinen mit Bandagen, gestrichener Guss des Hammergestells, blanker
    /// Stahl des Bären, Guss der Heizkörper, Zifferblatt des Manometers, Schauglas mit Wasser, Schlagfläche, Blechband, Zeiger, roter Bereich der Skala,
    /// angelaufenes Messing, blankgegriffenes Messing (Griffe, Kanten).
    /// </summary>
    public const int TilePlate = 0, TileLagging = 1, TileFrame = 2, TileRam = 3, TileRib = 4, TileGauge = 5, TileGlass = 6, TileFace = 7, TileBand = 8, TileNeedle = 9,
        TileMark = 10, TileBrass = 11, TileBright = 12;

    /// <summary>Oberfläche der Gruppe (0–63).</summary>
    internal static int Tile(int k) => Modern.Tile(ModernGroup.Steam, k);

    /// <summary>Kasten, für die Richtung Norden (Wand an z = 0) angegeben, in die Richtung <paramref name="facing"/> gedreht.</summary>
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

    // ---------------- Dampfmengen ----------------

    /// <summary>So viel Dampf gibt ein Kessel unter Druck her.</summary>
    public const double BoilerSteam = 100;

    /// <summary>
    /// So viel Dampf brauchen die Abnehmer: die Dampfmaschine, der Dampfhammer (nur, während er schlägt), der Dampfherd, ein Heizkörper (nur in
    /// einem geschlossenen Raum, der kälter ist als <see cref="RadiatorTarget"/>).
    /// </summary>
    public const double EngineSteam = 40, HammerSteam = 30, StoveSteam = 10, RadiatorSteam = 4;

    /// <summary>So viel Dampf wird in jedem Stück Leitung wieder zu Wasser.</summary>
    public const double PipeLoss = 0.5;

    // ---------------- Kessel ----------------

    /// <summary>So viel schneller als eine Dampfmaschine verbrennt der Kessel unter Volllast seinen Brennstoff.</summary>
    public const double BoilerFuel = 1.5;

    /// <summary>Liter Wasser je Minute unter Feuer: so viel wie die zweieinhalb Dampfmaschinen, die er ersetzt.</summary>
    public const double BoilerWater = WaterNet.SteamEngineUse * BoilerSteam / EngineSteam;

    /// <summary>So viel Dampf fasst der Kessel bei vollem Druck: Unter vollem Feuer füllt er sich in einer Minute.</summary>
    public const double BoilerStore = BoilerSteam * 60;

    /// <summary>So viel Dampf je Sekunde verliert er an seiner Wand: Ohne Feuer hält ein voller Kessel 20 Minuten Druck.</summary>
    public const double BoilerCooling = 5;

    /// <summary>Erst ab diesem Druck (1 = voll) strömt Dampf in die Leitung, ab dem zweiten die ganze Menge.</summary>
    public const double FlowsFrom = 0.2, FlowsFullyFrom = 0.4;

    /// <summary>Ab diesem Druck drosselt der Zugregler das Feuer, bei vollem Druck (und ohne Wasser) bis auf <see cref="LowFire"/>.</summary>
    public const double DampsFrom = 0.9, LowFire = 0.1;

    /// <summary>Das Sicherheitsventil öffnet bei vollem Druck, bläst so viel Dampf je Sekunde ab und schließt bei diesem Druck wieder.</summary>
    public const double ValveFlow = 90, ValveCloses = 0.97;

    public static bool IsBoiler(ushort id) => id >= BlockIds.SteamBoiler && id < BlockIds.SteamBoilerEnd;

    public static bool IsBoilerRear(ushort id) => id >= BlockIds.SteamBoilerRear && id < BlockIds.SteamBoilerEnd;

    public static bool IsBoilerFront(ushort id) => IsBoiler(id) && !IsBoilerRear(id);

    /// <summary>Kennung einer Hälfte des Kessels.</summary>
    public static ushort Boiler(int facing, bool rear, bool lit) => (ushort)(BlockIds.SteamBoiler + (rear ? 8 : 0) + (lit ? 4 : 0) + (facing & 3));

    /// <summary>Die andere Hälfte des Kessels an dieser Stelle.</summary>
    public static BlockPos BoilerOther(BlockPos pos, ushort id) =>
        PowerNet.Step(pos, PowerNet.FacingDir(Modern.FacingOf(id) + (IsBoilerRear(id) ? 2 : 0)));

    /// <summary>Die vordere Hälfte, zu der dieser Block gehört: Dort sind Brennstoff und Druck.</summary>
    public static BlockPos BoilerFront(BlockPos pos, ushort id) => IsBoilerRear(id) ? BoilerOther(pos, id) : pos;

    /// <summary>So viel Dampf gibt ein Kessel bei diesem Druck (0 bis 1) höchstens her.</summary>
    public static double Supply(double pressure) => BoilerSteam * System.Math.Clamp((pressure - FlowsFrom) / (FlowsFullyFrom - FlowsFrom), 0, 1);

    /// <summary>
    /// Wie stark das Feuer brennt (1 = Volllast): Der Zugregler drosselt es, wenn der Druck fast voll ist, so dass der Kessel nur so viel verbrennt,
    /// wie gebraucht wird. Ohne Wasser glimmt es nur.
    /// </summary>
    public static double Stoke(double pressure, bool water) =>
        !water ? LowFire : System.Math.Clamp(1 - (1 - LowFire) * (pressure - DampsFrom) / (1 - DampsFrom), LowFire, 1);

    /// <summary>So viel Dampf je Sekunde macht das Feuer: unter Volllast genug für alle Abnehmer und die eigene Wand.</summary>
    public static double Made(double pressure, bool lit, bool water) => lit && water ? (BoilerSteam + BoilerCooling) * Stoke(pressure, water) : 0;

    /// <summary>
    /// Druck und Ventil nach <paramref name="seconds"/>, wenn der Kessel <paramref name="made"/> Dampf je Sekunde macht und <paramref name="drawn"/>
    /// abgibt. Mehr als voll wird er nie: Das Ventil bläst ab, bis der Druck auf <see cref="ValveCloses"/> gesunken ist.
    /// </summary>
    public static (double Pressure, bool Blowing) Step(double pressure, bool blowing, double made, double drawn, double seconds)
    {
        double next = pressure + (made - drawn - (pressure > 0 ? BoilerCooling : 0)) * seconds / BoilerStore;
        // Das Ventil lässt nur ab, was über seinem Schließdruck liegt
        if (blowing) next = System.Math.Min(1, System.Math.Max(System.Math.Min(next, ValveCloses), next - ValveFlow * seconds / BoilerStore));
        return next >= 1 ? (1, true) : (System.Math.Max(0, next), blowing && next > ValveCloses);
    }

    // ---------------- Was der Server vom Druck meldet ----------------

    /// <summary>Der Druck in Tausendsteln, wie ihn der Server meldet; bläst das Ventil gerade ab, liegt die Zahl um <see cref="BlowingCode"/> höher.</summary>
    public static ushort GaugeCode(double pressure, bool blowing) => (ushort)((int)System.Math.Round(System.Math.Clamp(pressure, 0, 1) * 1000) + (blowing ? BlowingCode : 0));

    private const int BlowingCode = 2000;

    /// <summary>Druck und Ventil aus der gemeldeten Zahl (dort schon durch tausend geteilt).</summary>
    public static (double Pressure, bool Blowing) ReadGauge(double rate) => rate >= BlowingCode / 1000.0 ? (rate - BlowingCode / 1000.0, true) : (rate, false);

    // ---------------- Leitungen ----------------

    public static bool IsMain(ushort id) => id == BlockIds.SteamMain;

    /// <summary>
    /// Anschlüsse für Dampf als Bitmaske der PowerNet-Richtungen: die Leitung überall, der Kessel oben am Dom und hinten an beiden Seiten, der
    /// Dampfhammer oben und hinten am Zylinder, der Heizkörper an den Enden, unten und oben. Dampfmaschine und Dampfherd nehmen Dampf an dem Stutzen
    /// an, an dem sonst das Wasserrohr sitzt.
    /// </summary>
    public static int Ports(ushort id)
    {
        if (IsMain(id)) return 0b111111;
        if (IsBoiler(id)) return IsBoilerRear(id) ? Sides(id) : 1 << 2;
        if (IsHammerTop(id)) return 1 << 2 | 1 << PowerNet.FacingDir(Modern.FacingOf(id));
        if (IsRadiator(id)) return 0b1100 | Sides(id);
        if (IsEngine(id)) return 1 << WaterNet.FeedDir(id);
        if (IsWindStand(id)) return 1 << PowerNet.FacingDir(Facings.Of(id) + 1) | 1 << PowerNet.FacingDir(Facings.Of(id) + 3); // Lagerbock des Konverters
        return Stoves.Of(id) is { Steam: true } ? 1 << PowerNet.FacingDir(Facings.Of(id)) : 0;
    }

    private static int Sides(ushort id) => 0b11 << (PowerNet.FacingDir(Modern.FacingOf(id) + 1) & ~1);

    /// <summary>Strömt Dampf von <paramref name="a"/> in Richtung <paramref name="dir"/> in den Nachbarn <paramref name="b"/>?</summary>
    public static bool Connects(ushort a, int dir, ushort b) => (Ports(a) >> dir & 1) != 0 && (Ports(b) >> PowerNet.Opposite(dir) & 1) != 0;

    /// <summary>Strömt der Dampf durch diesen Block hindurch weiter (Leitung, Kessel, Heizkörper)? Alle anderen sind das Ende einer Leitung.</summary>
    public static bool Passes(ushort id) => IsMain(id) || IsBoiler(id) || IsRadiator(id);

    /// <summary>Zeigt der Block seine Verbindungen (Leitung und Heizkörper)?</summary>
    public static bool IsJoining(ushort id) => IsMain(id) || IsRadiator(id);

    private static bool IsEngine(ushort id) => Facings.Base(id) is BlockIds.SteamEngine or BlockIds.SteamEngineLit;

    /// <summary>Nimmt der Block Dampf ab?</summary>
    public static bool IsUser(ushort id) => IsEngine(id) || IsHammer(id) || IsRadiator(id) || IsWindStand(id) || Stoves.Of(id) is { Steam: true };

    /// <summary>Untere Hälfte des Lagerbocks: Der Dampf treibt dort das Gebläse des Konverters (Paket Steel).</summary>
    private static bool IsWindStand(ushort id) => Content.SteelIds.IsStand(id) && !Content.SteelIds.IsTop(id);

    /// <summary>Blöcke, die der Server von sich aus laufen lässt.</summary>
    public static bool IsTicked(ushort id) => IsBoilerFront(id) || IsHammer(id) && !IsHammerTop(id) || IsRadiator(id);

    /// <summary>Was mit diesem Block zusammenhängt: die Nachbarn an seinen Anschlüssen und die andere Hälfte des Kessels.</summary>
    private static IEnumerable<BlockPos> Joined(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (IsBoiler(id) && BoilerOther(pos, id) is var other && world.GetBlock(other.X, other.Y, other.Z) is var half && IsBoiler(half) && BoilerOther(other, half) == pos)
            yield return other;
        int ports = Ports(id);
        for (int d = 0; d < 6; d++)
        {
            if ((ports >> d & 1) == 0) continue;
            var n = PowerNet.Step(pos, d);
            if (Connects(id, d, world.GetBlock(n.X, n.Y, n.Z))) yield return n;
        }
    }

    /// <summary>
    /// Das ganze Netz um einen Kessel, eine Leitung oder einen Abnehmer, höchstens <paramref name="most"/> Blöcke. Die Abstände zählen vom
    /// nächsten Kessel; ohne Kessel bleiben sie 0.
    /// </summary>
    public static SteamNet Trace(IBlockAccess world, BlockPos start, int most = 4096)
    {
        ushort At(BlockPos p) => world.GetBlock(p.X, p.Y, p.Z);
        List<(BlockPos Pos, int Distance)> Spread(IEnumerable<BlockPos> from)
        {
            var list = new List<(BlockPos Pos, int Distance)>();
            var seen = new HashSet<BlockPos>();
            foreach (var p in from)
                if (seen.Add(p)) list.Add((p, 0));
            int first = list.Count;
            for (int i = 0; i < list.Count && list.Count < most; i++)
            {
                var (p, distance) = list[i];
                ushort id = At(p);
                if (!Passes(id) && !(i < first && Ports(id) != 0)) continue; // ein Abnehmer leitet nichts weiter
                foreach (var n in Joined(world, p, id))
                    if (seen.Add(n)) list.Add((n, distance + 1));
            }
            return list;
        }

        if (IsHammer(At(start)) && !IsHammerTop(At(start))) start = start.Offset(0, 1, 0); // die Leitung sitzt am Zylinder
        var all = Spread([start]);
        var boilers = all.Where(n => IsBoilerFront(At(n.Pos))).Select(n => n.Pos).ToList();
        var ranked = boilers.Count == 0 ? all : Spread(boilers.SelectMany(b => new[] { b, BoilerOther(b, At(b)) }).Where(p => IsBoiler(At(p))));
        return new SteamNet(boilers, ranked.Count(n => IsMain(At(n.Pos))),
            [.. ranked.Where(n => IsUser(At(n.Pos))).Select(n => (IsHammerTop(At(n.Pos)) ? n.Pos.Offset(0, -1, 0) : n.Pos, boilers.Count == 0 ? 0 : n.Distance))]);
    }

    /// <summary>
    /// Wer bekommt Dampf? Zuerst geht der Verlust der Leitung ab, dann werden die Abnehmer der Reihe nach satt, die nächsten zuerst, bei gleichem
    /// Abstand die kleineren. Halbe Mengen gibt es nicht: Reicht es für einen nicht mehr, bekommt er nichts, und der nächste wird versucht.
    /// </summary>
    public static SteamBalance Serve(double supply, int pipes, IReadOnlyCollection<SteamLoad> loads)
    {
        double loss = pipes * PipeLoss, left = supply - loss, drawn = System.Math.Min(supply, loss);
        var served = new HashSet<BlockPos>();
        foreach (var l in loads.Where(l => l.Want > 0).OrderBy(l => l.Distance).ThenBy(l => l.Want).ThenBy(l => l.Pos.X).ThenBy(l => l.Pos.Y).ThenBy(l => l.Pos.Z))
        {
            if (l.Want > left + 1e-9) continue;
            left -= l.Want;
            drawn += l.Want;
            served.Add(l.Pos);
        }
        return new SteamBalance(supply, loss, loads.Sum(l => l.Want), drawn, served);
    }

    // ---------------- Hinstellen ----------------

    /// <summary>
    /// Richtung beim Setzen: die Feuertür zum Spieler. Ist dahinter kein Platz für die zweite Hälfte, dreht sich der Kessel, bis sie passt;
    /// null, wenn sie nirgends passt.
    /// </summary>
    public static int? BoilerFacing(BlockPos pos, int look, Func<BlockPos, bool> free)
    {
        foreach (int turn in (int[])[0, 1, 3, 2])
            if (free(PowerNet.Step(pos, PowerNet.FacingDir(look + turn)))) return (look + turn) & 3;
        return null;
    }

    // ---------------- Anzeige ----------------

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt. Den Druck sagt <see cref="Line"/>.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (IsRadiator(id)) return Modern.IsOn(id) ? "Heizt" : "Kalt";
        return "";
    }

    /// <summary>
    /// Die Zeile beim Anschauen von Kessel und Leitung: der Druck im Netz. <paramref name="rate"/> gibt zu einem Kessel, was der Server gemeldet hat
    /// (<see cref="GaugeCode"/>); von mehreren Kesseln zählt der mit dem höchsten Druck.
    /// </summary>
    public static string Line(IBlockAccess world, BlockPos pos, ushort id, Func<BlockPos, double> rate)
    {
        if (!IsMain(id) && !IsBoiler(id)) return "";
        if (IsBoiler(id))
        {
            var (pressure, blowing) = ReadGauge(rate(BoilerFront(pos, id)));
            return PressureText(pressure) + (blowing ? " · Ventil offen" : "");
        }
        double best = Trace(world, pos).Boilers.Select(b => ReadGauge(rate(b)).Pressure).DefaultIfEmpty(0).Max();
        return best < FlowsFrom ? "Kein Dampf" : PressureText(best);
    }

    public static string PressureText(double pressure) => $"Druck {System.Math.Floor(pressure * 100 + 1e-6):0} %";
}
