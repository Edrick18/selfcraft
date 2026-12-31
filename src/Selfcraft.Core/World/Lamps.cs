using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Wie eine Lampe angebracht ist.</summary>
public enum Mount : byte { Floor, Wall, Ceiling }

/// <summary>
/// Eine Lampenart: Licht (0–15), Epoche (0 Stein … 5 Industrie) und wo sie sich anbringen lässt. Ihre Kennungen liegen hintereinander ab
/// <see cref="First"/>: stehend, vier Wandrichtungen, hängend (soweit vorhanden); die hohe Straßenlampe hat dahinter noch ihren Kopf.
/// </summary>
public sealed record LampKind(string Key, string Name, int Epoch, byte Light, bool Floor, bool Wall, bool Ceiling, bool Tall = false)
{
    /// <summary>Schlüssel der Eisenlaterne; ihre Form haben auch die aus anderen Metallen (<see cref="Lanterns"/>).</summary>
    public const string Lantern = "iron_lantern";

    /// <summary>Form der kleinen Laterne, in jedem Metall.</summary>
    public const string SmallLantern = "small_lantern";

    /// <summary>Metall und Futter der Laternen aus <see cref="Lanterns"/>, sonst null und ohne.</summary>
    public Items.Metal? Metal { get; init; }
    public Lining Lining { get; init; }

    /// <summary>Die kleine Laterne (<see cref="Lanterns.SmallKinds"/>)?</summary>
    public bool Small { get; init; }

    /// <summary>Schlüssel der Form (<c>Models.Lamp</c>).</summary>
    public string Shape => Small ? SmallLantern : Metal is null ? Key : Lantern;

    /// <summary>Die erste Kennung; zugleich der Gegenstand (stehend, sonst an der Nordwand, sonst hängend).</summary>
    public ushort First { get; init; }

    public int Variants => (Floor ? 1 : 0) + (Wall ? 4 : 0) + (Ceiling ? 1 : 0) + (Tall ? 1 : 0);

    /// <summary>
    /// So viele Schritte um eine gesetzte Lampe ist es am Boden hell genug, dass kein Monster erscheint (Monster brauchen Licht bis 7).
    /// Bei der hohen Lampe sitzt die Flamme einen Block höher.
    /// </summary>
    public int SafeRadius => System.Math.Max(0, Light - 8 - (Tall ? 1 : 0));
}

/// <summary>
/// Lampen je Epoche (Vorbild Vintage Story: Kerzen, Lampen und Laternen brennen ohne Nachfüllen; Fackeln brennen ab) und die Wandfackel.
/// Keine Lampe ist fest; stehend hält sie trotzdem auf (<see cref="Bulk"/>), an Wand und Decke geht man hindurch. Stehend braucht sie festen Boden, an der Wand eine feste Wand, hängend eine feste Decke; fehlt
/// der Halt, fällt sie als Gegenstand herunter. Die Richtung zeigt zur Wand (0 = Norden −Z, 1 = Osten +X, 2 = Süden +Z, 3 = Westen −X).
/// </summary>
public static class Lamps
{
    public static readonly LampKind[] Kinds = Number(
    [
        new("candle", "Kerze", 0, 7, true, false, false), // wie in Vintage Story
        new("candlestick", "Kerzenhalter", 1, 11, true, true, false),
        new("copper_lamp", "Kupferlampe", 1, 12, true, false, true),
        new("sconce", "Wandleuchter", 2, 12, false, true, false),
        new("candelabrum", "Bronzeleuchter", 2, 13, true, false, false),
        new("iron_lantern", "Eisenlaterne", 3, 15, true, true, true), // dort heller als die Fackel (18 bis 20)
        new("chandelier", "Radleuchter", 3, 15, false, false, true), // 15 mit allen Kerzen; leer dunkel, siehe LightWith
        new("reflector_lamp", "Spiegellampe", 4, 14, false, true, false),
        new("clockwork_lamp", "Uhrwerklampe", 4, 15, true, false, false),
        new("miner_lamp", "Grubenlampe", 5, 14, true, true, true),
        new("street_lamp", "Gaslaterne", 5, 15, true, false, false, Tall: true),
    ]);

    private static LampKind[] Number(LampKind[] kinds)
    {
        int next = BlockIds.LampFrom;
        for (int i = 0; i < kinds.Length; i++)
        {
            kinds[i] = kinds[i] with { First = (ushort)next };
            next += kinds[i].Variants;
        }
        return kinds;
    }

    /// <summary>Woraus die Lampe gebaut ist; null bei der Kerze (Wachs).</summary>
    public static Items.Metal? MetalOf(LampKind k) => k.Key == "candle" ? null : k.Metal ?? k.Epoch switch
    {
        1 => Items.Metal.Copper,
        2 or 4 => Items.Metal.Bronze,
        3 => Items.Metal.Iron,
        _ => Items.Metal.Steel,
    };

    /// <summary>Kachel des Körpers (auch die Splitter beim Abbauen): Wachs, sonst das Metall; die Industrielampen aus dunklem Stahl.</summary>
    public static int TileOf(LampKind k) => k.Metal is { } own ? Lanterns.TileOf(own) :
        MetalOf(k) is not { } metal ? BlockRegistry.TileWax : metal == Items.Metal.Steel ? BlockRegistry.TileAnvilSide : Items.ToolMaterials.SurfaceTile(metal);

    public static LampKind ByKey(string key) => Kinds.First(k => k.Key == key);

    /// <summary>Eine Lampe mit Flamme, auch eine von Hand gelöschte (<see cref="Content.SnuffedLamps"/>).</summary>
    public static bool Is(ushort id) => (id = Content.SnuffedLamps.Lit(id)) >= BlockIds.LampFrom && id < BlockIds.LampEnd || IsCandled(id) || IsBunch(id) || Lanterns.Has(id);

    // ---------------- Kerzenbund ----------------

    /// <summary>So viele Kerzen passen zusammen (Vintage Story).</summary>
    public const int MaxBunch = 9;

    public static bool IsBunch(ushort id) => Content.SnuffedLamps.Lit(id) is >= Content.JoineryIds.Bunch2 and <= Content.JoineryIds.Bunch9;

    /// <summary>Kerzen an dieser Stelle: 1 für die einzelne, 2 bis <see cref="MaxBunch"/> im Bund, 0 für alles andere.</summary>
    public static int BunchCount(ushort id) => IsBunch(id) ? Content.SnuffedLamps.Lit(id) - Content.JoineryIds.Bunch2 + 2 : Content.SnuffedLamps.Lit(id) == Candle ? 1 : 0;

    public static ushort Bunch(int candles) => candles <= 1 ? Candle : (ushort)(Content.JoineryIds.Bunch2 + System.Math.Min(candles, MaxBunch) - 2);

    /// <summary>Der Gegenstand (und die einzelne gesetzte) Kerze.</summary>
    public static ushort Candle => Kinds[0].First;

    /// <summary>Eine Kerze mehr, heller um eine Stufe: die einzelne leuchtet 7, neun leuchten 15.</summary>
    public static byte BunchLight(int candles) => (byte)(6 + candles);

    /// <summary>Wo die Kerzen eines Bunds stehen (Pixel, Mitte) und wie hoch sie sind; ein Bund aus n Kerzen belegt die ersten n Plätze.</summary>
    public static readonly (float X, float Z, float Height)[] BunchSpots =
    [
        (8, 8, 5.8f), (5.2f, 7.2f, 4.4f), (10.8f, 8.8f, 4.9f), (8.6f, 5, 3.6f), (7.4f, 11, 3.9f), (4.8f, 10.2f, 3.1f), (11.2f, 5.6f, 5.2f), (11, 11.6f, 3.3f), (5, 4.6f, 4.7f),
    ];

    // ---------------- Radleuchter ----------------

    public const int MaxCandles = 8;

    /// <summary>Radleuchter mit eingesteckten Kerzen; der leere ist die gewöhnliche Lampe (<see cref="LampKind.First"/>).</summary>
    public static bool IsCandled(ushort id) => (id = Content.SnuffedLamps.Lit(id)) >= BlockIds.ChandelierLitFrom && id <= BlockIds.ChandelierLitLast;

    public static int CandlesOn(ushort id) => IsCandled(id) ? Content.SnuffedLamps.Lit(id) - BlockIds.ChandelierLitFrom + 1 : 0;

    public static ushort WithCandles(int candles) => candles <= 0 ? ByKey("chandelier").First : (ushort)(BlockIds.ChandelierLitFrom + candles - 1);

    /// <summary>Eine Kerze leuchtet wie eine einzelne (9), jede weitere eine Stufe heller bis 15.</summary>
    public static byte LightWith(int candles) => candles <= 0 ? (byte)0 : (byte)System.Math.Min(15, 8 + candles);

    public static LampKind? Of(ushort id)
    {
        id = Content.SnuffedLamps.Lit(id);
        if (IsCandled(id)) return ByKey("chandelier");
        if (IsBunch(id)) return Kinds[0]; // die Kerze
        if (Lanterns.Has(id)) return Lanterns.KindOf(id);
        if (!Is(id)) return null;
        foreach (var k in Kinds)
            if (id < k.First + k.Variants) return k;
        return null;
    }

    /// <summary>Art der Anbringung und Richtung; <c>Top</c> ist der Kopf der hohen Straßenlampe.</summary>
    public static (Mount Mount, int Facing, bool Top) Placement(ushort id)
    {
        id = Content.SnuffedLamps.Lit(id);
        if (IsCandled(id)) return (Mount.Ceiling, 0, false);
        if (IsBunch(id)) return (Mount.Floor, 0, false);
        var k = Of(id)!;
        int o = id - k.First;
        if (k.Floor && o-- == 0) return (Mount.Floor, 0, false);
        if (k.Wall)
        {
            if (o < 4) return (Mount.Wall, o, false);
            o -= 4;
        }
        if (k.Ceiling && o-- == 0) return (Mount.Ceiling, 0, false);
        return (Mount.Floor, 0, true);
    }

    public static ushort Make(LampKind k, Mount mount, int facing = 0, bool top = false) => (ushort)(k.First + mount switch
    {
        _ when top => k.Variants - 1,
        Mount.Floor => 0,
        Mount.Wall => (k.Floor ? 1 : 0) + (facing & 3),
        _ => (k.Floor ? 1 : 0) + (k.Wall ? 4 : 0),
    });

    // ---------------- Wandfackel ----------------

    public static bool IsWallTorch(ushort id) => id >= BlockIds.TorchWall && id < BlockIds.TorchWall + 12;

    /// <summary>Welche Fackel das ist (brennend, unangezündet, abgebrannt), stehend, an der Wand oder im Halter; 0 = keine Fackel.</summary>
    public static ushort TorchState(ushort id) => id switch
    {
        BlockIds.Torch or BlockIds.TorchUnlit or BlockIds.TorchBurnedOut => id,
        >= BlockIds.TorchWall and < BlockIds.TorchWall + 4 => BlockIds.Torch,
        >= BlockIds.TorchWall + 4 and < BlockIds.TorchWall + 8 => BlockIds.TorchUnlit,
        >= BlockIds.TorchWall + 8 and < BlockIds.TorchWall + 12 => BlockIds.TorchBurnedOut,
        _ => TorchHolders.TorchIn(id),
    };

    public static int TorchFacing(ushort id) => (id - BlockIds.TorchWall) & 3;

    public static ushort WallTorch(ushort state, int facing) =>
        (ushort)(BlockIds.TorchWall + (state == BlockIds.Torch ? 0 : state == BlockIds.TorchUnlit ? 4 : 8) + (facing & 3));

    /// <summary>Dieselbe Fackel an derselben Stelle in einem anderen Zustand (angezündet, abgebrannt; im Halter brennt sie nie ab).</summary>
    public static ushort TorchAs(ushort id, ushort state) =>
        IsWallTorch(id) ? WallTorch(state, TorchFacing(id))
        : TorchHolders.Is(id) ? TorchHolders.With(id, state == BlockIds.Torch ? HolderState.Lit : HolderState.Unlit)
        : state;

    // ---------------- Öllampe aus Ton an Wand und Decke (Vintage Story) ----------------

    /// <summary>Die Öllampe an der Wand (vier Richtungen, die Zahl zeigt zur Wand) und unter der Decke; stehend bleibt sie <see cref="BlockIds.OilLamp"/>.</summary>
    public const ushort OilWall = 14912, OilHung = OilWall + 4;

    public static bool IsOilMounted(ushort id) => Clays.Base(id) is >= OilWall and <= OilHung; // in jeder Tonfarbe

    public static bool IsOil(ushort id) => Clays.Base(id) == BlockIds.OilLamp || IsOilMounted(id);

    public static (Mount Mount, int Facing) OilPlacement(ushort id) => Clays.Base(id) switch
    {
        BlockIds.OilLamp => (Mount.Floor, 0),
        OilHung => (Mount.Ceiling, 0),
        var plain => (Mount.Wall, plain - OilWall),
    };

    /// <summary>Kasten der angebrachten Öllampe in Pixeln.</summary>
    public static (byte X0, byte Y0, byte Z0, byte X1, byte Y1, byte Z1) OilBox(Mount mount, int facing)
    {
        if (mount == Mount.Ceiling) return (5, 7, 5, 11, 16, 11);
        return (facing & 3) switch
        {
            0 => (5, 1, 0, 11, 9, 8),
            1 => (8, 1, 5, 16, 9, 11),
            2 => (5, 1, 8, 11, 9, 16),
            _ => (0, 1, 5, 8, 9, 11),
        };
    }

    // ---------------- Halt ----------------

    /// <summary>Hängt dieser Block an Wand, Decke oder an seinem zweiten Teil? Dann prüft der Server nach jeder Änderung daneben seinen Halt.</summary>
    public static bool NeedsCheck(ushort id) => IsWallTorch(id) || TorchHolders.Is(id) || IsOilMounted(id) || Of(id) is { } k && (k.Tall || Placement(id).Mount != Mount.Floor);

    /// <summary>
    /// Trägt der Block eine Lampe oder Fackel an der Seite oder von unten? Türen und Tore nie (beim Öffnen fiele alles ab), Rüstungsständer nie und
    /// Zäune nicht an der Seite (beide sind schmal, die Lampe schwebte daneben), Treppen und Halbblöcke nur an einer ganzen Seite.
    /// <paramref name="dir"/>: Richtung von der Lampe zum Block, falls bekannt (<see cref="Built.Holds"/>).
    /// </summary>
    internal static bool Solid(IBlockAccess world, BlockPos p, bool side, int dir = -1)
    {
        if (!world.IsLoaded(p.X, p.Y, p.Z)) return true;
        ushort id = world.GetBlock(p.X, p.Y, p.Z);
        return BlockRegistry.IsSolid(id) && !Doors.IsDoor(id) && !Gates.Is(id) && !BigGates.Is(id) && !ArmorStands.Is(id) && !(side && Fences.Is(id))
            && Built.Holds(world, p, id, side, dir);
    }

    /// <summary>Hat die Lampe, Wandfackel oder der Fackelhalter an dieser Stelle noch Halt (nur für Blöcke mit <see cref="NeedsCheck"/>)?</summary>
    public static bool Holds(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (IsWallTorch(id) || TorchHolders.Is(id))
        {
            int wall = PowerNet.FacingDir(IsWallTorch(id) ? TorchFacing(id) : TorchHolders.FacingOf(id));
            return Solid(world, PowerNet.Step(pos, wall), side: true, wall);
        }
        if (IsOilMounted(id))
        {
            var (hung, side) = OilPlacement(id);
            return hung == Mount.Ceiling ? Solid(world, pos.Offset(0, 1, 0), side: false, 2)
                : Solid(world, PowerNet.Step(pos, PowerNet.FacingDir(side)), side: true, PowerNet.FacingDir(side));
        }
        var k = Of(id)!;
        var (mount, facing, top) = Placement(id);
        if (k.Tall)
        {
            var other = pos.Offset(0, top ? -1 : 1, 0);
            return !world.IsLoaded(other.X, other.Y, other.Z) || Content.SnuffedLamps.Lit(world.GetBlock(other.X, other.Y, other.Z)) == Make(k, Mount.Floor, top: !top);
        }
        if (mount == Mount.Ceiling) return Solid(world, pos.Offset(0, 1, 0), side: false, 2);
        return Solid(world, PowerNet.Step(pos, PowerNet.FacingDir(facing)), side: true, PowerNet.FacingDir(facing));
    }

    /// <summary>
    /// Welche Kennung beim Setzen entsteht. Zuerst zählt die angeklickte Seite <paramref name="face"/> (<see cref="StorageParts.FaceOf"/>):
    /// Wandseite = an diese Wand, Unterseite = an die Decke. Sonst stehend, wenn darunter Halt ist, dann an einer Wand (zuerst in
    /// Blickrichtung), dann an der Decke. Null: hier hält nichts.
    /// </summary>
    public static ushort? Place(IBlockAccess world, BlockPos pos, ushort item, int look, int face, bool floorSupport)
    {
        ushort torch = item is BlockIds.Torch or BlockIds.TorchUnlit ? item : (ushort)0;
        var k = Of(item);
        var holder = TorchHolders.Of(item); // Fackelhalter: nur an Wände, leer
        bool oil = Clays.Base(item) == BlockIds.OilLamp; // die Lampe behält ihre Tonfarbe
        if (torch == 0 && k is null && holder is null && !oil) return null;
        bool walls = torch != 0 || holder is not null || oil || k!.Wall;
        ushort? OnWall(int facing)
        {
            int dir = PowerNet.FacingDir(facing);
            if (!walls || !Solid(world, PowerNet.Step(pos, dir), side: true, dir)) return null;
            if (holder is not null) return TorchHolders.Make(holder, HolderState.Empty, facing);
            if (oil) return Clays.Like(item, (ushort)(OilWall + (facing & 3)));
            return torch != 0 ? WallTorch(torch, facing & 3) : Make(k!, Mount.Wall, facing);
        }
        ushort? OnCeiling() => (oil || k is { Ceiling: true }) && Solid(world, pos.Offset(0, 1, 0), side: false, 2) ? oil ? Clays.Like(item, OilHung) : Make(k!, Mount.Ceiling) : null;

        // Die Wand liegt hinter der angeklickten Seite: Seite +X heißt Wand im Westen, −X im Osten, +Z im Norden, −Z im Süden
        int clicked = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 };
        if (clicked >= 0 && OnWall(clicked) is { } side) return side;
        if (face == 3 && OnCeiling() is { } under) return under;
        if (floorSupport && (torch != 0 || oil || k is { Floor: true })) return torch != 0 ? torch : oil ? item : Make(k!, Mount.Floor);
        foreach (int turn in (int[])[0, 1, 3, 2])
            if (OnWall((look + turn) & 3) is { } wall) return wall;
        return OnCeiling();
    }

    /// <summary>Warum es hier nicht geht.</summary>
    public static string Refusal(ushort item)
    {
        if (TorchHolders.Is(item)) return "Der Fackelhalter braucht eine feste Wand.";
        if (Clays.Base(item) == BlockIds.OilLamp) return "Die Öllampe braucht festen Boden, eine feste Wand oder eine feste Decke.";
        if (Of(item) is not { } k) return "Die Fackel braucht festen Boden oder eine feste Wand.";
        if (k.Tall) return $"{k.Name}: braucht zwei freie Blöcke übereinander auf festem Boden.";
        var places = new List<string>(3);
        if (k.Floor) places.Add("festen Boden");
        if (k.Wall) places.Add("eine feste Wand");
        if (k.Ceiling) places.Add("eine feste Decke");
        return $"{k.Name}: braucht {string.Join(" oder ", places)}.";
    }

    /// <summary>Kasten der Wandfackel in Pixeln (Stiel und Strohbündel schräg von der Wand weg, für den Umriss).</summary>
    public static (byte X0, byte Y0, byte Z0, byte X1, byte Y1, byte Z1) WallTorchBox(int facing) => (facing & 3) switch
    {
        0 => (6, 3, 0, 10, 14, 8),
        1 => (8, 3, 6, 16, 14, 10),
        2 => (6, 3, 8, 10, 14, 16),
        _ => (0, 3, 6, 8, 14, 10),
    };

    /// <summary>Kasten von Mast und Kopf der hohen Straßenlampe.</summary>
    public static (byte X0, byte Y0, byte Z0, byte X1, byte Y1, byte Z1) PostBox => (5, 0, 5, 11, 16, 11);

    /// <summary>Kasten der Lampe in Pixeln (für Trefferprüfung und Umriss).</summary>
    public static (byte X0, byte Y0, byte Z0, byte X1, byte Y1, byte Z1) Box(Mount mount, int facing) => mount switch
    {
        Mount.Ceiling => (3, 4, 3, 13, 16, 13),
        Mount.Floor => (4, 0, 4, 12, 13, 12),
        _ => (facing & 3) switch
        {
            0 => (4, 2, 0, 12, 14, 8),
            1 => (8, 2, 4, 16, 14, 12),
            2 => (4, 2, 8, 12, 14, 16),
            _ => (0, 2, 4, 8, 14, 12),
        },
    };
}
