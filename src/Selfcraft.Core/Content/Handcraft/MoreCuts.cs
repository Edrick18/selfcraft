using Selfcraft.Core.Content;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Weitere Baustoffe zum Meißeln (Vintage Story: canChisel, dazu alle vollen Würfel aus Stein, Holz und Keramik): Glas, Fachwerk und Putz, Trockenmauer,
/// Bruchstein, Pflaster, farbige Ziegel, Schindeln, Fliesen, Gletschereis, gedrehte und alte Bretter, Kanthölzer. Ihre gemeißelten Fassungen stehen in der
/// Reihenfolge dieser Liste ab <see cref="HandIds.Cut"/>. Dazu fängt eine Treppe oder ein Halbblock mit seiner eigenen Form an.
/// </summary>
public static class MoreCuts
{
    /// <summary>Volle Blöcke mit gemeißelter Fassung. Nur hinten anfügen: Die Stelle bestimmt die Kennung.</summary>
    public static readonly ushort[] Materials =
    [
        // Glas: klar, dann die neun übrigen Gläser
        Glazing.Block, .. GlazeIds.Glasses,
        BlockIds.DryStoneWall,
        .. Range(6675, 55),    // Fachwerk: Lehm und zehn Putzfarben, je fünf Muster
        .. Range(16200, 9),    // Hornstein bis Obsidianfels
        .. Range(16390, 7),    // Ziegelmauern in Farbe, Klinker
        .. Range(19090, 6),    // Fliesenblöcke
        .. Range(19186, 11),   // Lehmputz
        .. Range(19201, 6), .. Range(19208, 4), .. Range(19214, 4), 19219, 19224, // Trockenmauern
        .. Range(19260, 12), .. Range(19274, 8), 19284,  // Bruchstein
        .. Range(19290, 12), .. Range(19304, 8), 19313, 19314, // Fächerpflaster
        .. Range(19320, 4),    // Rautenfliesen
        .. Range(19330, 60),   // rissige, verwitterte und verwittert polierte Quader
        .. Range(19460, 6),    // alte und verkohlte Bretter
        19710, 19711,          // Gletschereis
        .. Range(19884, 36),   // Viertelstämme und Kanthölzer
        .. Range(37600, 9),    // Schindeln
        .. Range(37616, 13), .. Range(37631, 9), // Ziegelverbände
        .. Range(38000, 36),   // Viertelstämme und Kanthölzer der übrigen Hölzer
        .. Range(40300, 7),    // Fliesen
        .. Range(40440, 6),    // Schädelbruchstein
        .. Range(40600, 3),    // alte Bretter aus Akazie und Ebenholz
        .. Range(40610, 24),   // Bretter mit gedrehter Maserung
        .. Range(40640, 18),   // Säulen aus Akazie
        8901, 18609, 44225,    // Schlotgestein, Kieselsinter, Korallen-Bruchstein
        .. BrickPatterns.All,  // weitere Ziegelverbände
        .. Range(RelicIds.ShipPlanks, RelicIds.StuffEnd - RelicIds.ShipPlanks), // Planken, Spanten und Blech der Wracks
    ];

    private static IEnumerable<ushort> Range(int first, int count) => Enumerable.Range(first, count).Select(i => (ushort)i);

    public static bool IsCut(ushort id) => id >= HandIds.Cut && id < HandIds.Cut + Materials.Length;

    public static ushort MaterialOf(ushort cut) => Materials[cut - HandIds.Cut];

    /// <summary>Durchsichtig: Es lässt Licht durch wie der ganze Block, und zwischen gleichem Glas sieht man keine Fläche.</summary>
    public static bool IsClear(ushort cut) => IsCut(cut) && Shapes.IsGlassMaterial(MaterialOf(cut));

    /// <summary>Lässt der gemeißelte Block überall Licht durch (Glas, Eis)? Sonst nur, wo er offen ist.</summary>
    public static bool PassesLight(ushort cut) => IsCut(cut) && MaterialOf(cut) is var m && (Shapes.IsGlassMaterial(m) || m is 19710 or 19711);

    /// <summary>Hängt die gemeißelten Fassungen und dahinter die übrigen Blöcke des Pakets an.</summary>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        if (Materials.Length > HandIds.CutLimit) throw new InvalidOperationException("Zu viele gemeißelte Fassungen");
        var own = ContentPacks.BlocksOf([ContentPacks.Of(ContentId.Handcraft)], all.Select(x => x.Key)).ToDictionary(b => b.Id);
        var list = new List<BlockDef>(all);
        while (list.Count < HandIds.Cut) list.Add(gap);
        for (int i = 0; i < Materials.Length; i++)
        {
            var full = own.TryGetValue(Materials[i], out var mine) ? mine : all[Materials[i]];
            if (full.Id != Materials[i]) throw new InvalidOperationException($"Zum Meißeln fehlt Block {Materials[i]}");
            list.Add(full with
            {
                Id = (ushort)(HandIds.Cut + i), Key = "chiseled_" + full.Key, Name = full.Name + " (gemeißelt)", Render = RenderKind.Chiseled, Interactable = false,
            });
        }
        foreach (var def in own.Values.OrderBy(d => d.Id))
        {
            while (list.Count < def.Id) list.Add(gap);
            list.Add(def);
        }
        return [.. list];
    }

    // ---------------- Treppen und Halbblöcke ----------------

    /// <summary>Treppe oder Halbblock, aus dem sich meißeln lässt.</summary>
    public static bool IsPart(ushort id) => Shapes.IsStair(id) || Shapes.IsSlab(id);

    /// <summary>Womit das Meißeln an diesem Block anfängt: mit seinen Würfeln, bei Treppe und Halbblock mit ihrer Form, sonst mit dem vollen Block (null).</summary>
    public static byte[]? ShapeOf(IBlockAccess world, BlockPos pos, ushort id) =>
        (world as IShapeAccess)?.ShapeAt(pos) ?? (IsPart(id) ? OfOctants(Shapes.Octants(world, pos, id)) : null);

    private static readonly byte[]?[] OctantShapes = new byte[256][];

    /// <summary>Achtel (Bit hx + 2·hy + 4·hz) als Würfel. Das Feld ist geteilt: vor dem Ändern kopieren.</summary>
    public static byte[] OfOctants(int octants)
    {
        if (OctantShapes[octants] is { } known) return known;
        var bits = new byte[Chiseled.Bytes];
        const int half = Chiseled.Size / 2;
        for (int y = 0; y < Chiseled.Size; y++)
        for (int z = 0; z < Chiseled.Size; z++)
        for (int x = 0; x < Chiseled.Size; x++)
            if ((octants >> (x / half + 2 * (y / half) + 4 * (z / half)) & 1) != 0) bits[Chiseled.Index(x, y, z) >> 3] |= (byte)(1 << (Chiseled.Index(x, y, z) & 7));
        return OctantShapes[octants] = bits;
    }

    /// <summary>In welchen Achteln noch Würfel stehen.</summary>
    public static int OctantsIn(byte[] bits)
    {
        int octants = 0;
        const int half = Chiseled.Size / 2;
        for (int o = 0; o < 8; o++)
        for (int i = 0; i < half * half * half && (octants >> o & 1) == 0; i++)
            if (Chiseled.Get(bits, (o & 1) * half + i % half, (o >> 1 & 1) * half + i / (half * half), (o >> 2) * half + i / half % half)) octants |= 1 << o;
        return octants;
    }

    /// <summary>
    /// Was ein gemeißelter Block beim Abbauen hergibt. Passt er ganz in einen Halbblock oder eine Treppe seines Baustoffs, ist es dieses Bauteil, sonst der
    /// ganze Block: Sonst machte der Meißel aus einem Halbblock wieder einen ganzen.
    /// </summary>
    public static ushort Left(ushort cut, byte[]? bits)
    {
        ushort full = Chiseled.MaterialOf(cut);
        int m = System.Array.FindIndex(Shapes.Materials, k => k.Block == full);
        if (m < 0 || bits is null) return full;
        int octants = OctantsIn(bits);
        for (int side = 0; side < Shapes.SlabStates; side++)
            if ((octants & ~Shapes.Octants(Shapes.Slab(m, side))) == 0) return Shapes.Slab(m);
        if (!Shapes.HasStairs(full)) return full;
        for (int corner = 0; corner < Shapes.Corners; corner++)
            for (int state = 0; state < 8; state++)
                if ((octants & ~Shapes.Octants(Shapes.Stair(m, state & 3, state >= 4), corner)) == 0) return Shapes.Stair(m);
        return full;
    }

    /// <summary>Das Bauteil, das von einem gemeißelten Block übrig ist (<see cref="Left"/>); 0, wenn er wie bisher seinen ganzen Block gibt.</summary>
    public static ushort PartLeft(ushort cut, byte[]? bits) =>
        bits is null || !Chiseled.Is(cut) || cut == BlockIds.Construct || LaidLogs.IsWorked(cut) || ShroomLogs.Is(cut) || Left(cut, bits) is var left && left == Chiseled.MaterialOf(cut) ? (ushort)0 : Left(cut, bits);

    // ---------------- Aussehen ----------------

    /// <summary>Balken an der Seite eines gemeißelten Fachwerkblocks: 0 Gefach, 1 waagerecht oder schräg, 2 senkrecht; (u, v) ist der Würfel der Seite, v nach oben.</summary>
    public static int TimberBeam(ushort timber, int u, int v)
    {
        const int wide = 3, last = Chiseled.Size - 1;
        if (v < wide || v > last - wide) return 1;
        if (u < wide || u > last - wide) return 2;
        bool rising = System.Math.Abs(u - v) < 2, falling = System.Math.Abs(u + v - last) < 2;
        return Masonry.PatternOf(timber) switch
        {
            TimberPattern.BraceRight => rising,
            TimberPattern.BraceLeft => falling,
            TimberPattern.Cross => rising || falling,
            TimberPattern.Rail => v is 7 or 8,
            _ => false,
        } ? 1 : 0;
    }

    /// <summary>Kachel und Vierteldrehung einer Fläche (Reihenfolge wie im Zeichner: oben, unten, +X, −X, +Z, −Z).</summary>
    public static (int Tile, int Turn) Face(BlockDef def, int f)
    {
        if (LaidLogs.Lies(def.Id)) return LaidLogs.Face(def.Id, f);
        if (MoreWoods.IsTurned(def.Id)) return MoreWoods.Face(def, f);
        if (TimberworkPack.IsLaidTimber(def.Id)) return TimberworkPack.TimberFace(def, f);
        return (f == 0 ? def.TileTop : f == 1 ? def.TileBottom : def.TileSide, 0);
    }
}
