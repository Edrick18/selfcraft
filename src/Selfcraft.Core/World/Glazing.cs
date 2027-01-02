using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Moderne, Gruppe „Glas und Gold“: Glas, Fenster, Golderz. Kennungen ab <see cref="BlockIds.GlassFrom"/>. Alle Zahlen vorläufig (Entwurf von
/// Claude).
///
/// <para><b>Glas</b> lässt das Tageslicht ungeschwächt durch, schließt aber einen Raum ab und hält Regen ab. Dünne Teile (alles außer dem
/// Glasblock) richten sich im Bild nach ihren Nachbarn (<see cref="Mask"/>); Körper und Blick treffen nur das, was wirklich da ist
/// (<see cref="SolidBoxes"/>, <see cref="Hit"/>).</para>
/// </summary>
public static class Glazing
{
    // ---------------- Kennungen ----------------

    public const ushort QuartzVein = BlockIds.GlassFrom, GoldVein = BlockIds.GlassFrom + 1, Block = BlockIds.GlassFrom + 2;

    /// <summary>Dünne Scheibe und Sprossenfenster: erst längs X, dann längs Z.</summary>
    public const ushort Pane = BlockIds.GlassFrom + 4, Lattice = BlockIds.GlassFrom + 8;

    /// <summary>Flügelfenster: vier Richtungen zu, vier offen; die Flügel schlagen in seine Richtung auf.</summary>
    public const ushort Casement = BlockIds.GlassFrom + 16;

    /// <summary>Flaches Glasdach: unten im Block, dann oben im Block.</summary>
    public const ushort Skylight = BlockIds.GlassFrom + 24;

    /// <summary>Glasdach-Schräge: steigt in ihre Richtung an.</summary>
    public const ushort Slope = BlockIds.GlassFrom + 32;

    /// <summary>Lüftungsklappe in der Wand: vier Richtungen zu, vier offen (RimWorld: Vent, siehe <see cref="Thermal"/>).</summary>
    public const ushort Vent = BlockIds.GlassFrom + 40;

    // ---------------- Kacheln (0–39) ----------------

    public const int TileVein = 0, TileGoldVein = 1, TileGlass = 2, TileRim = 3, TileClear = 9, TileGlassLast = 9; // TileClear: dünnes Glas ohne Glanzstreifen (Vitrine)
    public const int TileFrame = 10, TileFrameLong = 11, TileFrameEnd = 12, TileBrass = 13, TileHinge = 14, TileBatten = 15, TileBattenLong = 16;
    public const int TileGold = 20, TileGoldEdge = 21, TileBatch = 22, TileGoldChunk = 23;

    /// <summary>Quarzgang und Golderz haben wie anderes Gestein zwei Abwandlungen, sonst sähe man in einem Gang das Muster: 24 bis 27.</summary>
    public const int TileVeinVariants = 24;

    /// <summary>Oberfläche des Quarzgangs oder des Golderzes (Grundbild)?</summary>
    public static bool IsVeinTile(int tile) => tile - BlockRegistry.TileModern0 is TileVein or TileGoldVein;

    /// <summary>Abwandlung 1 oder 2 dieser Kachel.</summary>
    public static int VeinVariant(int tile, int variant) => tile + TileVeinVariants + (variant - 1) * 2;

    /// <summary>Kachel <paramref name="k"/> der Gruppe im Atlas.</summary>
    public static int Tile(int k) => Modern.Tile(ModernGroup.Glazing, k);

    /// <summary>
    /// Ist die Fläche Glas? Solche Flächen zeichnet das Spiel durchsichtig, in einem eigenen Durchgang nach allem anderen
    /// (<see cref="Meshing.MeshData.SplitGlass"/>). Jedes Modell darf sie benutzen.
    /// </summary>
    public static bool IsClearTile(int tile) => (uint)tile < (uint)Clear.Tiles.Length && Clear.Tiles[tile];

    /// <summary>Einmal nachgeschlagen: Der Flächenbau fragt für jede Ecke jedes Netzes.</summary>
    private static class Clear
    {
        public static readonly bool[] Tiles = [.. Enumerable.Range(0, BlockRegistry.TileCount).Select(t => IsGlassTile(t) || MoreCrystals.AllTiles.Contains(t))];
    }

    /// <summary>Wirkliches Glas; Kristalle (<see cref="MoreCrystals.AllTiles"/>) gehen mit ihm in den durchsichtigen Durchgang, sind aber keins.</summary>
    public static bool IsGlassTile(int tile) => tile - BlockRegistry.TileModern0 is >= TileGlass and <= TileGlassLast || Content.DecoPack.IsGlazeGlassTile(tile)
        || BuildBlocks.IsGlassTile(tile) || Content.HandcraftPack.IsGlassTile(tile) || Content.GlassworksTiles.IsGlass(tile);

    // ---------------- Tabelle ----------------

    public static readonly ModernKind[] Kinds =
    [
        new(QuartzVein, "quartz_vein", "Quarzgang")
        {
            Render = RenderKind.Opaque, Hardness = 2.8f, Interactable = false, Tile = TileVein,
            Tune = (d, _) => d with { NeedsTool = true, MinTier = VeinTier, Drop = BlockIds.Air }, // was es gibt, steht in BlockDrops
        },
        new(GoldVein, "gold_vein", "Golderz")
        {
            Render = RenderKind.Opaque, Hardness = 4.5f, Interactable = false, Tile = TileGoldVein,
            Tune = (d, _) => d with { NeedsTool = true, MinTier = GoldTier, Drop = BlockIds.Air },
        },
        Glass(Block, "glass_block", "Glasblock", 1, 0.6f, BlockMaterial.None),
        Glass(Pane, "glass_pane", "Glasscheibe", 2, 0.4f, BlockMaterial.None),
        Glass(Lattice, "lattice_window", "Sprossenfenster", 2, 0.8f, BlockMaterial.Wood),
        new(Casement, "casement_window", "Flügelfenster") { Faced = true, HasOn = true, Hardness = 0.8f, Material = BlockMaterial.Wood, Tile = TileFrame },
        Glass(Skylight, "glass_roof", "Glasdach", 2, 0.6f, BlockMaterial.Wood),
        Glass(Slope, "glass_slope", "Glasdach-Schräge", 0, 0.6f, BlockMaterial.Wood),
        new(Vent, "vent_flap", "Lüftungsklappe") { Faced = true, HasOn = true, Hardness = 0.8f, Material = BlockMaterial.Wood, Tile = TileFrame },
    ];

    private static ModernKind Glass(ushort first, string key, string name, int states, float hardness, BlockMaterial material) => new(first, key, name)
    {
        Render = RenderKind.Pipe, Extra = states, Faced = states == 0, Hardness = hardness, Material = material, Interactable = false, Tile = material == BlockMaterial.None ? TileGlass : TileFrame,
    };

    /// <summary>Spitzhacke für den Quarzgang (Kupfer wie das Gestein) und für das Gold darin (Eisen).</summary>
    public const int VeinTier = 2, GoldTier = 4;

    // ---------------- Arten ----------------

    /// <summary>Glas in irgendeiner Form, auch ein offenes Fenster, und die Fenster je Epoche (<see cref="Content.EpochWindows"/>), auch die ohne Glas.</summary>
    public static bool IsGlazed(ushort id) => id is >= Block and < Slope + 4 && BlockRegistry.Exists(id) || Content.GlazeIds.IsGlass(id) || LeadedGlass.Is(id) || Content.EpochWindows.Is(id);

    /// <summary>Ein voller Block Glas: der Glasblock und das farbige Quarzglas von Bauen und Deko.</summary>
    public static bool IsCube(ushort id) => id == Block || Content.GlazeIds.IsGlass(id);

    /// <summary>Scheibe, Fenster, Dach oder Glasblock: schließt einen Raum ab wie eine Wand, lässt aber das Tageslicht durch (Gewächshaus). Ein offener Fensterflügel nicht; Leinen, Pergament und Horn schließen ab, sind aber kein Glas.</summary>
    public static bool IsGlass(ushort id) => IsGlazed(id) && !IsOpen(id) && !Content.EpochWindows.IsMembrane(id) || Shapes.IsGlassSlab(id);

    /// <summary>Dünnes Glas und die Klappe: Körper und Blick gehen daran vorbei.</summary>
    public static bool IsThin(ushort id) => !IsCube(id) && IsGlazed(id) || IsVent(id);

    public static bool IsVent(ushort id) => id is >= Vent and < Vent + 8;
    public static bool IsOpenVent(ushort id) => id is >= Vent + 4 and < Vent + 8;

    public static bool IsPane(ushort id) => id is >= Pane and < Pane + 2;
    public static bool IsLattice(ushort id) => id is >= Lattice and < Lattice + 2;
    public static bool IsCasement(ushort id) => id is >= Casement and < Casement + 8;
    public static bool IsSkylight(ushort id) => id is >= Skylight and < Skylight + 2;
    public static bool IsSlope(ushort id) => id is >= Slope and < Slope + 4 || Content.EpochWindows.IsRoof(id);

    /// <summary>Offenes Flügelfenster oder ein anderes offenes oder gekipptes Fenster.</summary>
    public static bool IsOpen(ushort id) => id is >= Casement + 4 and < Casement + 8 || Content.EpochWindows.IsOpen(id);

    /// <summary>Flaches Dach oben im Block?</summary>
    public static bool IsHigh(ushort id) => id == Skylight + 1;

    /// <summary>In welcher Ebene ein Fenster steht: 0 längs X, 1 längs Z, −1 für alles andere.</summary>
    public static int AxisOf(ushort id) => IsPane(id) ? id - Pane : IsLattice(id) ? id - Lattice : IsCasement(id) ? id - Casement & 1 : IsVent(id) ? id - Vent & 1
        : LeadedGlass.Is(id) ? LeadedGlass.AxisOf(id) : Content.EpochWindows.Is(id) ? Content.EpochWindows.AxisOf(id) : -1;

    /// <summary>Richtung (0 = Norden, 1 = Osten …), in die ein Flügelfenster aufschlägt und eine Schräge ansteigt.</summary>
    public static int Facing(ushort id) => IsCasement(id) ? id - Casement & 3 : IsVent(id) ? id - Vent & 3 : Content.EpochWindows.Is(id) ? Content.EpochWindows.Facing(id) : IsSlope(id) ? id - Slope : 0;

    // ---------------- Nachbarn ----------------

    /// <summary>Bits 0–5 von <see cref="Mask"/>: siehe dort; Bits ab hier: Auf dieser Seite geht dasselbe Glas weiter, dort ist kein Rand.</summary>
    public const int JoinShift = 6;

    /// <summary>Schräge: Zeile darüber und darunter gehen weiter (in ihrer Neigung).</summary>
    public const int SlopeUp = 1 << 2, SlopeDown = 1 << 3;

    /// <summary>Schräge: Unter ihr und an ihrer hohen Seite steht eine Scheibe in der Ebene des Giebels; dort hat er weder Schwelle noch Pfosten.</summary>
    public const int GableBelow = 1 << JoinShift + 2, GableBehind = 1 << JoinShift + 3;

    /// <summary>Scheibe: Oben geht der Arm längs X oder längs Z in den Giebel einer Schräge oder in ein aufliegendes Glasdach über, dort hat er keinen Rand.</summary>
    public const int GableOverX = 1 << 12, GableOverZ = 1 << 13;

    /// <summary>
    /// Wie der Block in seiner Umgebung aussieht. <paramref name="near"/> liest Nachbarn (Versatz bis 2 je Achse), die Seiten zählen wie
    /// <see cref="PowerNet.Dirs"/> (0 +X, 1 −X, 2 +Y, 3 −Y, 4 +Z, 5 −Z).
    /// <list type="bullet">
    /// <item>Glasblock: Bit 0–5 = diese Seite ist verdeckt (Glasblock oder voller Block daneben).</item>
    /// <item>Scheibe: Bit 0, 1, 4, 5 = in diese Richtung reicht die Scheibe.</item>
    /// <item>Schräge: Bit 0, 1, 4, 5 = hier braucht es keinen Giebel; <see cref="SlopeUp"/>, <see cref="SlopeDown"/>, <see cref="GableBelow"/>, <see cref="GableBehind"/>.</item>
    /// <item>Alle: Bit 6–11 = dort geht dasselbe Glas weiter.</item>
    /// </list>
    /// </summary>
    public static int Mask(ushort id, Func<int, int, int, ushort> near)
    {
        ushort At(int dir)
        {
            var d = PowerNet.Dirs[dir];
            return near(d.X, d.Y, d.Z);
        }
        int mask = 0;
        if (IsCube(id))
        {
            for (int s = 0; s < 6; s++)
            {
                ushort n = At(s);
                if (n == id) mask |= 1 << s | 1 << s + JoinShift;
                else if (BlockRegistry.IsOpaque(n) || IsCube(n)) mask |= 1 << s;
            }
            return mask;
        }
        if (Content.EpochWindows.Is(id) && !IsSlope(id)) return Content.EpochWindows.Mask(id, near);
        if (IsPane(id))
        {
            int arms = 0;
            foreach (int s in (int[])[0, 1, 4, 5])
                if (HoldsPane(At(s), s) || IsSlope(At(s)) && HighSide(At(s)) == (s ^ 1) && OpenGable(At(s), s)) arms |= 1 << s;
            bool x = (arms & 0b11) != 0, z = (arms & 0b110000) != 0;
            // nur in einer Richtung oder gar nicht verbunden: eine ganze Scheibe; an Ecken und Kreuzungen nur die Arme, die es braucht
            if (!x && !z) arms = AxisOf(id) == 0 ? 0b11 : 0b110000;
            else if (!z) arms = 0b11;
            else if (!x) arms = 0b110000;
            mask = arms;
            for (int s = 0; s < 6; s++)
                if (IsPane(At(s)) || IsSlope(At(s)) && HighSide(At(s)) == (s ^ 1)) mask |= 1 << s + JoinShift;
            if (IsSlope(At(2)) && (arms & GableArms(At(2))) != 0) mask |= HighSide(At(2)) < 2 ? GableOverX : GableOverZ;
            if (At(2) == Skylight) mask |= GableOverX | GableOverZ;
            return mask;
        }
        if (IsLattice(id) || LeadedGlass.Is(id))
        {
            for (int s = 0; s < 6; s++)
                if (At(s) == id && (s is 2 or 3 || s / 2 == (AxisOf(id) == 0 ? 0 : 2))) mask |= 1 << s + JoinShift;
            return mask;
        }
        if (IsSkylight(id))
        {
            foreach (int s in (int[])[0, 1, 4, 5])
                if (At(s) == id) mask |= 1 << s + JoinShift;
            return mask;
        }
        if (IsSlope(id))
        {
            var (fx, fz) = Facings.Dir(Facing(id));
            int side = fx == 0 ? 0 : 4; // die beiden Seiten quer zur Neigung
            foreach (int s in (int[])[side, side + 1])
            {
                ushort n = At(s);
                if (Same(n)) mask |= 1 << s | 1 << s + JoinShift;
                else if (BlockRegistry.IsOpaque(n) || IsCube(n) || IsSlope(n) && Facing(n) == Facing(id) || Roofs.Is(n) && Roofs.IsSlope(n) && Roofs.Facing(n) == Facing(id)) mask |= 1 << s; // Fenster im Dach: kein Giebel
            }
            if (Same(near(fx, 1, fz))) mask |= SlopeUp;
            if (Same(near(-fx, -1, -fz))) mask |= SlopeDown;
            // Scheibe darunter oder dahinter, die in der Ebene des Giebels bis hierher reicht
            if (IsPane(near(0, -1, 0)) && (Mask(near(0, -1, 0), (dx, dy, dz) => near(dx, dy - 1, dz)) & GableArms(id)) != 0) mask |= GableBelow;
            if (IsPane(near(fx, 0, fz)) && (Mask(near(fx, 0, fz), (dx, dy, dz) => near(fx + dx, dy, fz + dz)) >> (HighSide(id) ^ 1) & 1) != 0) mask |= GableBehind;
        }
        return mask;

        bool Same(ushort n) => n == id || Content.EpochWindows.IsRoof(id) && Content.EpochWindows.Joins(id, n); // ein Dachfenster neben dem anderen, auch wenn eins offen steht

        // Hat die Schräge in Richtung dir eine freie Seite, also einen Giebel?
        bool OpenGable(ushort slope, int dir)
        {
            var d = PowerNet.Dirs[dir];
            for (int s = HighSide(slope) < 2 ? 4 : 0, end = s + 2; s < end; s++)
                if (near(d.X + PowerNet.Dirs[s].X, 0, d.Z + PowerNet.Dirs[s].Z) is var n && n != slope && !BlockRegistry.IsOpaque(n) && !IsCube(n)) return true;
            return false;
        }
    }

    /// <summary>Seite (<see cref="PowerNet.Dirs"/>), nach der eine Schräge ansteigt.</summary>
    private static int HighSide(ushort slope) => Facing(slope) switch { 0 => 5, 1 => 0, 2 => 4, _ => 1 };

    /// <summary>Arme einer Scheibe, die in der Ebene des Giebels dieser Schräge liegen.</summary>
    private static int GableArms(ushort slope) => HighSide(slope) < 2 ? 0b11 : 0b110000;

    /// <summary>
    /// Hat die Schräge einen Giebel? An jedem freien Ende und überall, wo eine Scheibe ihn fortsetzt. Er steht in der Mitte des Blocks, in
    /// derselben Ebene wie Scheiben und Fenster darunter.
    /// </summary>
    public static bool HasGable(ushort slope, int mask)
    {
        int sides = 0b110011 & ~GableArms(slope);
        return (mask & sides) != sides || (mask & (GableBelow | GableBehind)) != 0;
    }

    /// <summary>Reicht eine Scheibe bis an diesen Nachbarn in Richtung <paramref name="dir"/>?</summary>
    private static bool HoldsPane(ushort n, int dir) =>
        BlockRegistry.IsOpaque(n) || Shapes.FaceFull(n, dir ^ 1) || IsCube(n) || IsPane(n) || Doors.IsDoor(n) || BigGates.Is(n) || Chiseled.Is(n) || AxisOf(n) == (dir < 2 ? 0 : 1);

    private static int MaskAt(IBlockAccess world, BlockPos p, ushort id) => Mask(id, (dx, dy, dz) => world.GetBlock(p.X + dx, p.Y + dy, p.Z + dz));

    // ---------------- Körper und Blick ----------------

    /// <summary>Rahmenbreite der Fenster und Tiefe des flachen Dachs in Pixeln.</summary>
    public const int FrameWidth = 2, RoofPlate = 2;

    private static readonly GateBox Whole = new(0, 0, 0, 16, 16, 16);

    /// <summary>Woran der Block einen Körper aufhält und was der Blick trifft.</summary>
    public static IReadOnlyList<GateBox> SolidBoxes(IBlockAccess world, BlockPos p, ushort id)
    {
        if (IsPane(id))
        {
            int mask = MaskAt(world, p, id);
            byte x0 = (mask & 2) != 0 ? (byte)0 : (byte)7, x1 = (mask & 1) != 0 ? (byte)16 : (byte)9;
            byte z0 = (mask & 32) != 0 ? (byte)0 : (byte)7, z1 = (mask & 16) != 0 ? (byte)16 : (byte)9;
            bool x = (mask & 3) != 0, z = (mask & 48) != 0;
            return x && z ? [new(x0, 0, 7, x1, 16, 9), new(7, 0, z0, 9, 16, z1)] : x ? [new(x0, 0, 7, x1, 16, 9)] : [new(7, 0, z0, 9, 16, z1)];
        }
        if (IsLattice(id) || LeadedGlass.Is(id)) return AxisOf(id) == 0 ? WindowX : WindowZ;
        if (IsVent(id)) return AxisOf(id) == 0 ? WindowX : WindowZ; // die Lamellen drehen sich nur
        if (IsCasement(id)) return IsOpen(id) ? OpenCasement[Facing(id)] : AxisOf(id) == 0 ? WindowX : WindowZ;
        if (IsSkylight(id)) return IsHigh(id) ? RoofHigh : RoofLow;
        if (Content.EpochWindows.Is(id) && !IsSlope(id)) return Content.EpochWindows.SolidBoxes(id);
        return IsSlope(id) ? Steps[Facing(id)] : [Whole];
    }

    private static readonly GateBox[] WindowX = [new(0, 0, 6, 16, 16, 10)], WindowZ = [new(6, 0, 0, 10, 16, 16)],
        RoofLow = [new(0, 0, 0, 16, RoofPlate, 16)], RoofHigh = [new(0, 16 - RoofPlate, 0, 16, 16, 16)];

    /// <summary>Offenes Flügelfenster: der Rahmen und links und rechts die aufgeschlagenen Flügel.</summary>
    private static readonly GateBox[][] OpenCasement = Turned(
        [new(0, 0, 1, 3, 16, 10), new(13, 0, 1, 16, 16, 10), new(3, 0, 6, 13, FrameWidth, 10), new(3, 16 - FrameWidth, 6, 13, 16, 10)]);

    /// <summary>Schräge: vier Stufen entlang der Scheibe, darunter ist frei.</summary>
    private static readonly GateBox[][] Steps = Turned([.. Enumerable.Range(0, 4).Select(i => new GateBox(0, (byte)(i * 4), (byte)(12 - i * 4), 16, (byte)(i * 4 + 4), (byte)(16 - i * 4)))]);

    private static GateBox[][] Turned(GateBox[] boxes) => [.. Enumerable.Range(0, 4).Select(f => boxes.Select(b => Gates.Turn(f, b)).ToArray())];

    /// <summary>Rahmen um alles, was man an diesem Block anvisieren kann.</summary>
    public static GateBox Frame(IBlockAccess world, BlockPos p, ushort id)
    {
        var b = SolidBoxes(world, p, id);
        return new(b.Min(k => k.X0), b.Min(k => k.Y0), b.Min(k => k.Z0), b.Max(k => k.X1), b.Max(k => k.Y1), b.Max(k => k.Z1));
    }

    /// <summary>Berührt der Quader (Weltkoordinaten, Grenzen ausschließlich) das Glas an dieser Stelle?</summary>
    public static bool SolidIn(IBlockAccess world, ushort id, int x, int y, int z, double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
    {
        foreach (var b in SolidBoxes(world, new BlockPos(x, y, z), id))
            if (Gates.Touches(b, x, y, z, minX, minY, minZ, maxX, maxY, maxZ)) return true;
        return false;
    }

    /// <summary>Trifft ein Strahl (Ursprung im Block gemessen) das Glas? Wie <see cref="Gates.Hit"/>.</summary>
    public static (int Nx, int Ny, int Nz, double T)? Hit(IBlockAccess world, BlockPos p, ushort id, Vec3d origin, Vec3d dir)
    {
        (int, int, int, double T)? best = null;
        foreach (var b in SolidBoxes(world, p, id))
            if (Gates.Enter(b, origin, dir) is { } h && (best is null || h.T < best.Value.T)) best = h;
        return best;
    }

    // ---------------- Setzen ----------------

    /// <summary>
    /// Kennung beim Setzen. <paramref name="look"/> ist die Blickrichtung, <paramref name="face"/> die angeklickte Seite des Nachbarn
    /// (<see cref="PowerNet.Dirs"/>). Fenster führen fort, was daneben steht, sonst passen sie sich in die Maueröffnung und stehen im Freien
    /// quer zum Blick.
    /// </summary>
    public static ushort Place(IBlockAccess world, BlockPos pos, ushort item, int look, int face, Vec3d eye)
    {
        ushort At(int dir) => world.GetBlock(pos.X + PowerNet.Dirs[dir].X, pos.Y + PowerNet.Dirs[dir].Y, pos.Z + PowerNet.Dirs[dir].Z);
        switch (item)
        {
            case Pane: return (ushort)(Pane + (look & 1));
            case Lattice: return (ushort)(Lattice + WindowAxis(At, look));
            case Casement:
            {
                for (int s = 0; s < 6; s++) // daneben und darüber dieselbe Seite nach außen
                    if (IsCasement(At(s)) && (s is 2 or 3 || s / 2 == (AxisOf(At(s)) == 0 ? 0 : 2))) return (ushort)(Casement + Facing(At(s)));
                if (WindowAxis(At, look) == (look & 1)) return (ushort)(Casement + look);
                return (ushort)(Casement + ((look & 1) == 0 ? eye.X < pos.X + 0.5 ? 1 : 3 : eye.Z < pos.Z + 0.5 ? 2 : 0));
            }
            case Vent: return (ushort)(Vent + (WindowAxis(At, look) == (look & 1) ? look & 3 : look + 1 & 3));
            case Skylight:
            {
                foreach (int s in (int[])[0, 1, 4, 5])
                    if (IsSkylight(At(s))) return At(s);
                return (ushort)(Skylight + (face == 2 ? 0 : 1)); // auf einer Oberseite liegt es unten, sonst bündig mit der Mauerkrone
            }
            case Slope: return (ushort)(Slope + (look & 3));
            case var leaded when LeadedGlass.Is(leaded): return (ushort)(leaded + WindowAxis(At, look));
            default: return item;
        }
    }

    /// <summary>Achse eines neuen Fensters: wie das Fenster daneben, darüber oder darunter, sonst zwischen zwei Mauern, sonst quer zum Blick.</summary>
    internal static int WindowAxis(Func<int, ushort> at, int look)
    {
        foreach (int s in (int[])[0, 1, 4, 5, 3, 2])
            if (AxisOf(at(s)) is var axis and >= 0 && !IsPane(at(s)) && (s is 2 or 3 || s / 2 == (axis == 0 ? 0 : 2))) return axis;
        bool x = BlockRegistry.IsOpaque(at(0)) || BlockRegistry.IsOpaque(at(1)), z = BlockRegistry.IsOpaque(at(4)) || BlockRegistry.IsOpaque(at(5));
        return x != z ? x ? 0 : 1 : look & 1;
    }

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => IsCasement(id) || IsVent(id) ? IsOpen(id) || IsOpenVent(id) ? "Offen" : "Zu" : "";
}
