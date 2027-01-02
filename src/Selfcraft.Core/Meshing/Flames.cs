using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Wie ein Feuer aussieht: offene Flammen mit Funken, nur Glut oder nur Rauch (Ofen, Meiler).</summary>
public enum FireLook : byte
{
    Flame,
    Embers,
    Smoke,
    /// <summary>Grafik-Plan, Teil 7: Dampfstöße (weiß, schnell verflogen), etwa am Zylinder der Dampfmaschine.</summary>
    Steam,
    /// <summary>Getränke, Teil 5: schwirrende Bienen um Stock und bewohnten Korb (kein Feuer).</summary>
    Bees,
    /// <summary>Räuchern: Glut unter Spänen ohne Flamme, dünner Rauch, der sich unter dem Dach sammelt.</summary>
    Smolder,
}

/// <summary>
/// Eine Feuerstelle in einem Block, in Pixeln (0–16): Fußpunkt der Flamme, Breite und Höhe. <see cref="Smoke"/>: steigt Rauch auf.
/// </summary>
public readonly record struct FireSpot(FireLook Look, float X, float Y, float Z, float Width, float Height, bool Smoke)
{
    /// <summary>Glimmt unter einer großen Flamme ein Glutbett? Nicht, wo nur Gras brennt oder die Flamme an einer Wand steht.</summary>
    public bool Bed { get; init; } = true;

    /// <summary>Unter einem Schornstein: So viele Blöcke steigt der Rauch bis in den Zug und keinen weiter. 0: Er steigt frei auf.</summary>
    public float Lift { get; init; }

    /// <summary>Rauchfahne über einer Mündung: so viel raucht das Feuer darunter (<see cref="RoomSmoke.Rate"/>). 0: kein Schornstein.</summary>
    public float Plume { get; init; }

    /// <summary>So viele Blöcke über dem Boden des Feuerblocks liegt die Unterseite der Decke, an der Rauch und Funken enden. 0: Darüber ist frei.</summary>
    public float Roof { get; init; }

    /// <summary>Zu welchen Seiten hat der Rauch unter der Decke Platz? Ein Bit je Richtung wie in <see cref="PowerNet.Dirs"/>.</summary>
    public byte Sides { get; init; }

    /// <summary>Richtung zur Wand, an der die Flamme hochzüngelt (der Fußpunkt liegt auf der Wandfläche); (0, 0): Sie steht frei.</summary>
    public (int X, int Z) Wall { get; init; }
}

/// <summary>Weg des Rauchs durch einen Schornstein: unterste Zelle des Zugs und Luftzelle über seiner Mündung.</summary>
public readonly record struct SmokeWay(BlockPos Lowest, BlockPos Mouth);

/// <summary>
/// Feuer animiert (Umbau „Alles bewegt sich“, Teil 2): Welche Blöcke brennen und wo. Das Spiel zeichnet dort bewegte Flammen,
/// Funken und Rauch (FireRenderer); im Chunk-Netz stehen keine Flammen mehr, nur Holz, Glut und Asche.
/// </summary>
public static class Flames
{
    private static readonly FireSpot[] None = [];

    /// <summary>Brennt oder dampft hier etwas? Schwirrende Bienen zählen nicht (der Blasebalg soll ihretwegen nicht atmen).</summary>
    public static bool Burns(ushort id) => Of(id) is { Count: > 0 } spots && spots[0].Look != FireLook.Bees;

    public static IReadOnlyList<FireSpot> Of(ushort id) => Facings.Base(id) switch
    {
        _ when Clutter.Is(id) => ClutterFlames(id), // Zierat: Lampen und Feuerschale brennen erst wiederhergestellt
        _ when Content.SnuffedLamps.Is(id) => None, // von Hand gelöscht
        _ when Content.PantryIds.Is(id, Content.PantryGear.DrumLit) => Content.PantryShapes.DrumFire(id), // Glut und kleine Flammen unter der Rösttrommel
        _ when Lamps.Is(id) => Models.LampFlames(id),
        _ when Content.KilnIds.IsLit(id) => Models.KilnFlames(id), // Glasmacherofen, Kühlofen
        _ when Content.HearthIds.IsFirebox(id) => Content.HearthIds.IsLit(id) ? Models.StoveFire(id) : None, // Kachelofen
        _ when Lamps.IsOilMounted(id) => [Models.OilFlame(id)],
        _ when TorchHolders.Is(id) => Models.HolderFlames(id),
        _ when Stoves.Is(id) => Models.StoveFlames(id),
        _ when Steam.IsBoilerRear(id) && Modern.IsOn(id) => [Models.BoilerSmoke(id)], // Dampfkessel: Rauch aus dem Schornstein
        Graves.CandleLit => [Models.GraveFlame], // Grablicht
        Content.LateIds.CandlestickLit => Models.CandlestickFlames, // Kerzenleuchter
        _ when Blazes.Is(id) => [BlazeSpot(id) with { Bed = false }],
        _ when Lamps.IsWallTorch(id) => Lamps.TorchState(id) == BlockIds.Torch ? [WallTorchFlame(id)] : None,
        BlockIds.CampfireLit or BlockIds.PitFire => [new(FireLook.Flame, 8, 1.5f, 8, 13, 19, true)], // um die Scheite herum und darüber hinaus
        BlockIds.CampfireEmbers => [new(FireLook.Embers, 8, 1.5f, 8, 8, 2, true)],
        BlockIds.PitKilnLit => [new(FireLook.Flame, 8, 9, 8, 14, 7, true)],
        // Koch-Plan, Schritt 2: Flamme hinten im Ofen, Rauch hinten aus dem Abzug; in der Nachhitze nur Glut
        BlockIds.ClayOvenLit => [OvenSpot(id, FireLook.Flame, 1.9f, 9.5f, 3.4f, 5), OvenSpot(id, FireLook.Flame, 2.6f, 3.6f, 7, 6),
            OvenSpot(id, FireLook.Smoke, 15.9f, 4, 2.5f, 0) with { Smoke = true }],
        BlockIds.ClayOvenHot => [OvenSpot(id, FireLook.Embers, 1.5f, 8, 1.2f, 1)],
        BlockIds.Torch => [new(FireLook.Flame, 8, Models.TorchFlameAt, 8, 2.8f, 5, false)],
        _ when Clays.Base(id) == BlockIds.OilLamp => [new(FireLook.Flame, 8, Models.LampWick, 8 + Models.LampNose, 1.6f, 3, false)], // Teil 6: auf dem Docht
        BlockIds.ForgeLit => [new(FireLook.Embers, 8, Models.ForgeBed, 8, 10, 3, true)], // Teil 6: im Glutbett
        BlockIds.BloomeryLit => [new(FireLook.Flame, 8, 16, 8, 6, 5, true)],
        BlockIds.SmelterLit => [new(FireLook.Flame, 8, 15, 8, 8, 5, true)],
        BlockIds.FineryForgeLit => [new(FireLook.Flame, 8, 13, 8, 8, 8, true)], // Hochofen-Weg B, Teil 3: offener Herd, Flamme in der Mulde
        BlockIds.SteamEngineLit => [Chimney(id), SteamVent(id)],
        BlockIds.StillBoiling => [StillVent(id)], // Getränke, Teil 4: es dampft oben aus dem Kühlfass
        BlockIds.SmokePanLit => [new(FireLook.Smolder, 8, Models.PanGlow, 8, 9, 0, false)], // sein Rauch hängt am Raum darüber
        Larder.CopperPan + 1 or Larder.BronzePan + 1 => [new(FireLook.Steam, 5.5f, 4, 6.5f, 7, 0, false), new(FireLook.Steam, 10.8f, 4, 10, 6, 0, false)], // Siedepfanne
        BlockIds.WildHive => [new(FireLook.Bees, 8, 9, 8, 18, 0, false)], // Teil 5
        BlockIds.SkepBees or BlockIds.SkepFull => [new(FireLook.Bees, 8, 6, 8, 16, 0, false)], // der Korb ist niedriger
        BlockIds.BeeSwarm => [new(FireLook.Bees, 8, 8, 8, 24, 0, false)],
        Content.OreIds.StoneCoffinLit => [CoalFlame],
        Content.PreserveIds.Bath + 2 => [new(FireLook.Steam, 5.5f, 9, 6.5f, 7, 0, false), new(FireLook.Steam, 10.8f, 9, 10, 6, 0, false)], // Einkochkessel
        Content.PreserveIds.Cooker + 2 => [new(FireLook.Steam, 10.5f, 15, 9.4f, 3, 0, false)], // Druckkessel: am Ventil
        BlockIds.BlastHearthLit or BlockIds.CementationFurnaceLit or BlockIds.CharcoalPitLit // Hochofen: Rauch steigt durch den Schacht
            => [new(FireLook.Smoke, 8, 16, 8, 6, 0, true)],
        _ when Content.SteelIds.IsFlue(id) && Content.SteelIds.IsHot(id) => [new(FireLook.Smoke, 8, 16, 8, 6, 0, true)], // Fuchs des Puddelofens
        _ => None,
    };

    private static IReadOnlyList<FireSpot> ClutterFlames(ushort id)
    {
        if (!Clutter.IsRepaired(id)) return None;
        var piece = Clutter.PieceOf(id)!;
        return [.. piece.Flames.Select(f =>
        {
            var (x, z) = Clutter.Turn(f.X, f.Z, Clutter.FacingOf(id));
            return new FireSpot(FireLook.Flame, x, f.Y, z, f.Width, f.Height, f.Width >= 4) { Bed = false };
        })];
    }

    /// <summary>Übergreifendes Feuer: An der Seite liegt die Flamme auf der ganzen Fläche des brennenden Blocks, unter ihm klebt sie flach an der Unterseite.</summary>
    private static FireSpot BlazeSpot(ushort id)
    {
        if (Blazes.FuelOf(default, id) is not { } at) return new FireSpot(FireLook.Flame, 8, 0.4f, 8, 13, 13, true);
        if (at.Y != 0) return at.Y > 0 ? new FireSpot(FireLook.Flame, 8, 10.5f, 8, 14, 5, false) : new FireSpot(FireLook.Flame, 8, 0.4f, 8, 14, 15, true);
        return new FireSpot(FireLook.Flame, 8 + 8 * at.X, 0, 8 + 8 * at.Z, 15, 17, true) { Wall = (at.X, at.Z) };
    }

    private static FireSpot WallTorchFlame(ushort id)
    {
        var (x, y, z) = Models.WallTorchFlameSpot(Lamps.TorchFacing(id));
        return new FireSpot(FireLook.Flame, x, y, z, 2.8f, 5, false);
    }

    /// <summary>Feuer (oder Rauch) in der Mittellinie des Lehmbackofens (<paramref name="depth"/> von hinten nach vorn), mit dem Ofen gedreht.</summary>
    private static FireSpot OvenSpot(ushort id, FireLook look, float y, float depth, float width, float height)
    {
        var (x, z) = Anvils.Turn(Facings.Of(id), 8, depth);
        return new FireSpot(look, x, y, z, width, height, false);
    }

    /// <summary>
    /// Hochofen-Weg B, Teil 1: Aus dem brennenden Koksofen steigt der Rauch wie in Vintage Story oben aus der Mitte, nicht an der Tür.
    /// Gesucht wird die hohle Mitte hinter der Tür (Luft, darüber Feuerziegelmauer); die Rauchstelle liegt in Pixeln relativ zur Tür auf
    /// dem mittleren Deckenstein. Null, wenn es keine brennende Tür ist oder kein Würfel dahinter steht.
    /// </summary>
    public static FireSpot? CokeOvenSmoke(System.Func<BlockPos, ushort> block, BlockPos door)
    {
        if (block(door) != BlockIds.CokeOvenDoorLit) return null;
        foreach (var (x, z) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            var center = door.Offset(x, 0, z);
            if (block(center) != BlockIds.Air || !Content.OreIds.IsFurnaceWall(block(center.Offset(0, 1, 0)))) continue;
            return new FireSpot(FireLook.Smoke, 8 + x * 16, 32, 8 + z * 16, 8, 0, true);
        }
        return null;
    }

    /// <summary>
    /// Hochofen-Weg B, Teil 2: Über dem glühenden Herd steigt der Schacht (Luft, ringsum Feuerziegelmauer) auf; oben an der Gicht brennt
    /// eine kleine Flamme mit Rauch. Die Stelle liegt in Pixeln relativ zum Herd. Null ohne Schacht.
    /// </summary>
    public static FireSpot? BlastFurnaceTop(System.Func<BlockPos, ushort> block, BlockPos hearth)
    {
        if (block(hearth) != BlockIds.BlastHearthLit) return null;
        int shaft = 0;
        while (shaft < 8 && block(hearth.Offset(0, shaft + 1, 0)) == BlockIds.Air && Content.OreIds.IsFurnaceWall(block(hearth.Offset(1, shaft + 1, 0)))) shaft++;
        return shaft == 0 ? null : new FireSpot(FireLook.Flame, 8, 16 * (shaft + 1), 8, 8, 5, true);
    }

    /// <summary>Öfen-Aussehen: So viel höher als <see cref="CokeOvenSmoke"/> liegt die Mündung des Schornsteins auf dem Koksofen.</summary>
    public const float CokeChimney = 13;

    /// <summary>Öfen-Aussehen: So viel höher als <see cref="BlastFurnaceTop"/> liegt die Flamme, damit sie über den Kranz der Gicht schlägt.</summary>
    public const float BlastRim = 4;

    /// <summary>
    /// Öfen-Aussehen: Der gemauerte Zementationsofen raucht aus dem Schornstein auf seinem Dach, nicht im Dach. Stelle in Pixeln relativ
    /// zur Kiste; null, wenn nichts brennt oder kein Dach darüber liegt.
    /// </summary>
    public static FireSpot? CementationSmoke(System.Func<BlockPos, ushort> block, BlockPos chest) =>
        block(chest) == BlockIds.CementationFurnaceLit && Content.OreIds.IsFurnaceWall(block(chest.Offset(0, 1, 0)))
            && block(chest.Offset(0, 2, 0)) == BlockIds.Air
            ? new FireSpot(FireLook.Smoke, 8, 42, 8, 4, 0, true)
            : null;

    /// <summary>
    /// Der brennende Bienenkorbofen raucht aus dem Schlot oben in der Mitte; gezeigt von der ersten Klappe aus. Stelle in Pixeln relativ
    /// zu dieser Klappe, null für alles andere.
    /// </summary>
    public static FireSpot? KilnSmoke(System.Func<BlockPos, ushort> block, BlockPos hatch)
    {
        if (block(hatch) is not (BlockIds.CokeOvenDoorLit or Content.OreIds.OpenHatchLit) || BeehiveKiln.Around(block, hatch, BeehiveKiln.Cell.Hatch) is not { } kiln
            || BeehiveKiln.HatchSpots(kiln).First() != hatch) return null;
        var top = kiln.At(0, 4, 2);
        return new FireSpot(FireLook.Smoke, 8 + 16 * (top.X - hatch.X), 16 * (top.Y - hatch.Y) + 14, 8 + 16 * (top.Z - hatch.Z), 10, 0, true);
    }

    /// <summary>Die Flammen des Kohlehaufens zwei Blöcke unter einem glühenden Steinsarg.</summary>
    private static readonly FireSpot CoalFlame = new(FireLook.Flame, 8, -26, 8, 12, 6, false);

    /// <summary>
    /// Glühender Steinsarg: die Flamme im Kohlehaufen darunter; aus der Hälfte, die zuerst zählt, dazu der Rauch oben am Schornstein,
    /// Stellen in Pixeln relativ zum Sarg. Null, wenn hier kein glühender Sarg steht.
    /// </summary>
    public static IReadOnlyList<FireSpot>? CoffinSpots(System.Func<BlockPos, ushort> block, BlockPos coffin)
    {
        if (block(coffin) != Content.OreIds.StoneCoffinLit) return null;
        if (CoffinFurnace.Find(block, coffin) is not { } frame) return [CoalFlame];
        var other = frame.Origin == coffin ? frame.Other : frame.Origin;
        if (block(other) == Content.OreIds.StoneCoffinLit && CoffinFurnace.Core(block, coffin) != coffin) return [CoalFlame];
        var top = frame.At(0, 4, 1);
        if (block(top) != BlockIds.Air || BlockRegistry.IsOpaque(block(top.Offset(0, 1, 0)))) return [CoalFlame];
        return
        [
            CoalFlame,
            new FireSpot(FireLook.Smoke, 8 + 16 * (top.X - coffin.X), 16 * (top.Y - coffin.Y) + 18, 8 + 16 * (top.Z - coffin.Z), 4, 0, true),
        ];
    }

    /// <summary>So viele Blöcke Abdeckung über einem glimmenden Stapel sucht <see cref="PitSmoke"/> nach der Oberfläche ab.</summary>
    public const int PitCover = 6;

    /// <summary>
    /// Meiler wie in Vintage Story: Der Rauch steigt über der Abdeckung auf, nicht in ihr, und nur einmal je Säule. Stelle in Pixeln relativ
    /// zum glimmenden Stapel; null, wenn über ihm noch ein Stapel glimmt oder das offene Feuer obenauf selbst raucht.
    /// </summary>
    public static FireSpot? PitSmoke(System.Func<BlockPos, ushort> block, BlockPos pile)
    {
        bool fire = false;
        for (int up = 1; up <= PitCover; up++)
        {
            ushort id = block(pile.Offset(0, up, 0));
            if (id == BlockIds.CharcoalPitLit) return null;
            if (id == BlockIds.PitFire) { fire = true; continue; }
            if (BlockRegistry.IsOpaque(id)) { fire = false; continue; }
            return fire ? null : new FireSpot(FireLook.Smoke, 8, 16 * up, 8, 8, 0, true);
        }
        return new FireSpot(FireLook.Smoke, 8, 16 * PitCover, 8, 8, 0, true);
    }

    /// <summary>
    /// Der Schornstein, durch den der Rauch dieses Feuers abzieht (<see cref="Flues.LowestOver"/>), oder null. <paramref name="spots"/>: wo es im Bild
    /// brennt und raucht; bei Koksofen, Meiler und Zementationsofen steht der Zug dort, wo der Rauch aus dem Bauwerk kommt. Eine Fackel raucht
    /// zu schwach für eine Fahne.
    /// </summary>
    public static SmokeWay? FlueOver(IBlockAccess world, BlockPos fire, IReadOnlyList<FireSpot> spots)
    {
        if (RoomSmoke.Rate(world.GetBlock(fire.X, fire.Y, fire.Z)) <= RoomSmoke.TorchRate) return null;
        var from = fire;
        foreach (var s in spots)
        {
            if (!s.Smoke) continue;
            from = fire.Offset((int)MathF.Floor(s.X / 16), System.Math.Max(0, (int)MathF.Ceiling(s.Y / 16) - 1), (int)MathF.Floor(s.Z / 16));
            while (from.Y > fire.Y && !BlockRegistry.IsOpaque(world.GetBlock(from.X, from.Y, from.Z))) from = from.Offset(0, -1, 0);
            break;
        }
        return Flues.LowestOver(world, from) is { } lowest && Flues.MouthAbove(world, lowest) is { } mouth ? new SmokeWay(lowest, mouth) : null;
    }

    /// <summary>So niedrig über dem Rauch (Blöcke) lohnt kein Faden mehr: Der Zug sitzt gleich auf dem Feuer.</summary>
    private const float LeastLift = 0.6f;

    /// <summary>Dieselben Stellen, wenn der Rauch durch den Schornstein geht: am Feuer nur noch bis zum Zug, die Fahne steht über der Mündung.</summary>
    public static IReadOnlyList<FireSpot> Through(SmokeWay way, BlockPos fire, ushort id, IReadOnlyList<FireSpot> spots)
    {
        var list = new List<FireSpot>();
        foreach (var s in spots)
        {
            float lift = way.Lowest.Y - fire.Y - (s.Y + s.Height) / 16;
            if (s.Smoke && lift >= LeastLift) list.Add(s with { Lift = lift });
            else if (s.Look != FireLook.Smoke) list.Add(s with { Smoke = false });
        }
        var (x, y, z) = (way.Mouth.X - fire.X, way.Mouth.Y - fire.Y, way.Mouth.Z - fire.Z);
        list.Add(new FireSpot(FireLook.Smoke, 8 + 16 * x, 16 * y - 3, 8 + 16 * z, 7, 0, true) { Plume = (float)RoomSmoke.Rate(id) });
        return list;
    }

    /// <summary>
    /// Dieselben Stellen, wenn kein Schornstein zieht: Liegt über Flamme oder Rauch eine Decke, steht ihre Höhe in <see cref="FireSpot.Roof"/>, und
    /// <see cref="FireSpot.Sides"/> sagt, wohin sich der Rauch darunter ausbreiten kann. Laub hält ihn nicht auf.
    /// </summary>
    public static IReadOnlyList<FireSpot> Under(IBlockAccess world, BlockPos fire, IReadOnlyList<FireSpot> spots)
    {
        FireSpot[]? list = null;
        for (int i = 0; i < spots.Count; i++)
        {
            var s = spots[i];
            if (s.Look is not (FireLook.Flame or FireLook.Embers or FireLook.Smoke)) continue;
            // eine Flamme an der Wand hat ihren Fußpunkt genau auf der Blockkante: ein Pixel davor nachsehen
            var cell = fire.Offset((int)MathF.Floor((s.X - s.Wall.X) / 16), System.Math.Max(0, (int)MathF.Ceiling(s.Y / 16) - 1), (int)MathF.Floor((s.Z - s.Wall.Z) / 16));
            if (RoofOver(world, cell) is not { } roof) continue;
            list ??= [.. spots];
            list[i] = s with { Roof = cell.Y - fire.Y + roof.Height, Sides = roof.Sides };
        }
        return list ?? spots;
    }

    /// <summary>Die erste Decke über dieser Zelle: Unterseite in Blöcken über dem Zellenboden und die offenen Seiten der Zelle darunter; null, wenn dort keine ist.</summary>
    private static (float Height, byte Sides)? RoofOver(IBlockAccess world, BlockPos cell)
    {
        for (int up = 1; up <= Flues.Reach && WorldConstants.IsInsideHeight(cell.Y + up); up++)
        {
            var p = cell.Offset(0, up, 0);
            ushort id = world.GetBlock(p.X, p.Y, p.Z);
            if (id == BlockIds.Air || !Flues.Stops(world, p, id)) continue;
            // Halbblock an der oberen Hälfte, Treppe kopfüber, Dachschräge: Die Unterseite liegt höher als der Zellenboden
            float under = Built.Is(id) ? Bodies.Boxes(world, p, id).Where(b => b is { X0: < 10, X1: > 6, Z0: < 10, Z1: > 6 }).Select(b => b.Y0 / 16f).DefaultIfEmpty(0).Min() : 0;
            byte sides = 0;
            for (int k = 0; k < PowerNet.Dirs.Length; k++)
            {
                var (dx, dy, dz) = PowerNet.Dirs[k];
                if (dy != 0) continue;
                var n = p.Offset(dx, under > 0 ? 0 : -1, dz);
                ushort beside = world.GetBlock(n.X, n.Y, n.Z);
                if (Shapes.Is(beside) ? Shapes.GapTo(world, n, beside, k ^ 1) != 0 : !Rooms.Closes(world, n, beside, new BlockPos(dx, 0, dz))) sides |= (byte)(1 << k);
            }
            return (up + under, sides);
        }
        return null;
    }

    /// <summary>Grafik-Plan, Teil 7: Am Zylinder der laufenden Dampfmaschine puffen Dampfstöße heraus, mit der Maschine gedreht.</summary>
    private static FireSpot SteamVent(ushort id)
    {
        var (x, _, z) = Models.Turn(Models.BodyDir(id), (2.4f, 0, 0.5f));
        return new(FireLook.Steam, 8 + x, 12.5f, 8 + z, 1.5f, 0, false);
    }

    private static FireSpot StillVent(ushort id)
    {
        var (x, z) = Anvils.Turn(Facings.Of(id), 13.4f, 8);
        return new(FireLook.Steam, x, 10, z, 4.5f, 0, false);
    }

    /// <summary>Teil 5: Der Rauch der Dampfmaschine steigt aus ihrem Schornstein, der mit der Maschine gedreht ist.</summary>
    private static FireSpot Chimney(ushort id)
    {
        var (x, _, z) = Models.Turn(Models.BodyDir(id), (-3.25f, 0, -5.25f));
        return new(FireLook.Smoke, 8 + x, 16, 8 + z, 2.5f, 0, true);
    }
}
