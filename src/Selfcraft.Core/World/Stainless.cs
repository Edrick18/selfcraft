using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Gefriertruhe, zwei Blöcke breit: Richtung (von vorn nach hinten), an (+4), rechte Hälfte (+8). Die linke Hälfte (von vorn gesehen) trägt den Inhalt.
    /// </summary>
    public const ushort Freezer = StainlessFrom, FreezerEnd = Freezer + 16;

    /// <summary>Edelstahltank, zwei Blöcke hoch: unten mit dem Hahn (vier Richtungen), oben (+4) mit dem Deckel. Der Inhalt gehört zur unteren Hälfte.</summary>
    public const ushort Tank = FreezerEnd, TankTop = Tank + 4, TankEnd = Tank + 8;

    /// <summary>Baustoffe aus Edelstahl: jeder mit seiner gemeißelten Fassung gleich dahinter. Bis hierher sind vierzig Kennungen frei.</summary>
    public const ushort StainlessWall = StainlessFrom + 64, StainlessWallCut = StainlessWall + 1;
}

/// <summary>Was alle von einer Gefriertruhe sehen: ob jemand den Deckel offen hält, ob sie Strom bekommt, wie kalt es darin ist (ganze Grad).</summary>
public readonly record struct FreezerView(bool Open, bool Power, int Degrees)
{
    private const int Shift = 100; // damit auch Kälte eine positive Zahl ist

    public int Pack() => (Open ? 1 : 0) | (Power ? 2 : 0) | System.Math.Clamp(Degrees + Shift, 0, 255) << 2;

    public static FreezerView Unpack(int v) => new((v & 1) != 0, (v & 2) != 0, (v >> 2 & 255) - Shift);
}

/// <summary>
/// Moderne, Gruppe „Edelstahl“: Gefriertruhe, Edelstahltank und Edelstahlwand. Kennungen ab <see cref="BlockIds.StainlessFrom"/>. Die Kette vom
/// Chromerz bis zum Blech steht in <see cref="StainlessItems"/>, das Speiseeis in <see cref="IceCream"/>. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class Stainless
{
    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.Freezer, "freezer", "Gefriertruhe")
        {
            Faced = true, HasOn = true, Extra = BlockIds.FreezerEnd - BlockIds.Freezer, OnName = "Gefriertruhe (kühlt)", Part = ElectricPart.Device,
            Container = ContainerKind.Freezer, Hardness = 2, Tile = TileBrushed, Box = n => TurnBox(n & 3, (n & 8) != 0 ? 0 : 1, 0, 1, (n & 8) != 0 ? 15 : 16, FreezerHeight, 15),
        },
        new(BlockIds.Tank, "stainless_tank", "Edelstahltank")
        {
            Faced = true, Extra = BlockIds.TankEnd - BlockIds.Tank, Container = ContainerKind.Tank, Hardness = 2, Tile = TileShell,
            Box = n => n < BlockIds.TankTop - BlockIds.Tank ? ((byte)1, (byte)0, (byte)1, (byte)15, (byte)16, (byte)15) : ((byte)1, (byte)0, (byte)1, (byte)15, (byte)14, (byte)15),
        },
        new(BlockIds.StainlessWall, "stainless_wall", "Edelstahlwand")
        {
            Extra = 2, Render = RenderKind.Opaque, Interactable = false, Hardness = 3, Tile = TileWall,
            Tune = (def, n) => def with
            {
                TileTop = Tile(TileWallTop), TileBottom = Tile(TileWallTop), Key = n == 0 ? def.Key : "chiseled_stainless_wall",
                Name = n == 0 ? def.Name : "Edelstahlwand (gemeißelt)", Render = n == 0 ? RenderKind.Opaque : RenderKind.Chiseled,
            },
        },
    ];

    /// <summary>
    /// Kacheln der Gruppe: gebürstetes Blech (Strich waagerecht), dasselbe mit senkrechtem Strich um den Tank, Kante des Blechs, Tafel der Wand und ihre
    /// Oberseite, Innenwanne, Reif an der Wanne, Dichtung, Kühlrippen, Schauglas, Schweißnaht, Schraube und Beschlag, Ferrochrom, Barren, Blech, Zeiger, dann die
    /// Eissorten (gefroren und weich) mit ihrem Obst, die Lämpchen, das Zifferblatt und die Teilung am Standrohr.
    /// </summary>
    public const int TileBrushed = 0, TileShell = 1, TileEdge = 2, TileWall = 3, TileWallTop = 4, TileLiner = 5, TileFrost = 6, TileSeal = 7, TileGrille = 8, TileGlass = 9,
        TileWeld = 10, TileFitting = 11, TileChrome = 12, TileIngot = 13, TileSheet = 14, TileMark = 15, TileIce0 = 16, TileMix0 = 24, TileFruit0 = 32, TileLampOn = 40, TileLampOff = 41,
        TileFace = 42, TileScale = 43;

    /// <summary>Oberfläche der Gruppe (0–63).</summary>
    internal static int Tile(int k) => Modern.Tile(ModernGroup.Stainless, k);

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

    // ---------------- Baustoff ----------------

    /// <summary>Alle vollen Blöcke mit gemeißelter Fassung (für <see cref="Chiseled.Materials"/>: nur anhängen).</summary>
    public static readonly ushort[] Pairs = [BlockIds.StainlessWall];

    /// <summary>Ist das die gemeißelte Fassung eines Baustoffs? Ihr Material ist die Kennung davor.</summary>
    public static bool IsCut(ushort id) => id == BlockIds.StainlessWallCut;

    // ---------------- Gefriertruhe: Bau ----------------

    /// <summary>Höhe der geschlossenen Truhe in Pixeln.</summary>
    public const int FreezerHeight = 15;

    public static bool IsFreezer(ushort id) => id >= BlockIds.Freezer && id < BlockIds.FreezerEnd;

    /// <summary>Die rechte Hälfte; sie hat keinen eigenen Inhalt.</summary>
    public static bool IsFreezerRight(ushort id) => IsFreezer(id) && (id - BlockIds.Freezer & 8) != 0;

    public static bool IsFreezerLeft(ushort id) => IsFreezer(id) && !IsFreezerRight(id);

    public static ushort FreezerBlock(int facing, bool right, bool on = false) => (ushort)(BlockIds.Freezer + (right ? 8 : 0) + (on ? 4 : 0) + (facing & 3));

    /// <summary>Wo die andere Hälfte steht: rechts daneben, wenn man davorsteht, von der rechten aus links.</summary>
    public static BlockPos FreezerOther(BlockPos pos, ushort id) => PowerNet.Step(pos, PowerNet.FacingDir(Modern.FacingOf(id) + (IsFreezerRight(id) ? 3 : 1)));

    /// <summary>Die linke Hälfte, zu der dieser Block gehört: Dort liegt der Inhalt.</summary>
    public static BlockPos FreezerMain(BlockPos pos, ushort id) => IsFreezerRight(id) ? FreezerOther(pos, id) : pos;

    /// <summary>Gehören die beiden Hälften zusammen?</summary>
    public static bool IsFreezerPair(BlockPos pos, ushort id, ushort other) =>
        IsFreezer(id) && IsFreezer(other) && IsFreezerRight(id) != IsFreezerRight(other) && Modern.FacingOf(id) == Modern.FacingOf(other);

    /// <summary>
    /// Kennung beim Setzen an dieser Stelle: Sie wird die linke Hälfte, wenn rechts daneben Platz ist, sonst die rechte; null, wenn nirgends Platz ist.
    /// </summary>
    public static ushort? FreezerFor(BlockPos pos, int look, Func<BlockPos, bool> free)
    {
        foreach (bool right in (bool[])[false, true])
        {
            ushort id = FreezerBlock(look, right);
            if (free(FreezerOther(pos, id))) return id;
        }
        return null;
    }

    // ---------------- Gefriertruhe: Kälte ----------------

    public const int FreezerSlots = 36;

    /// <summary>So viel zieht sie; der Kühlschrank braucht <see cref="Electrics.FridgeWatts"/>.</summary>
    public const double FreezerWatts = 25;

    /// <summary>So kalt hält sie es mit Strom, und so viele Grad je Spielstunde kühlt sie herunter (von 20 °C in knapp vier Stunden).</summary>
    public const double FreezerTemperature = -18, CoolsPerHour = 10;

    /// <summary>
    /// Ohne Strom nähert sich die Kälte darin der Umgebung, so langsam: nach so vielen Spielstunden ist noch gut ein Drittel des Unterschieds da. Bei 20 °C
    /// bleibt es damit einen Spieltag lang unter dem Gefrierpunkt.
    /// </summary>
    public const double WarmsHours = 48;

    /// <summary>
    /// Bis hierher ist alles durchgefroren und verdirbt nur mit <see cref="FrozenRate"/>. Bis <see cref="Farming.FridgeTemperature"/> wird sie zum
    /// Kühlschrank, bis <see cref="WarmFrom"/> zur gewöhnlichen Truhe.
    /// </summary>
    public const double FrozenBelow = -12, WarmFrom = 12, FrozenRate = 0.01;

    /// <summary>Temperatur in der Truhe nach so vielen Spielminuten; <paramref name="around"/> ist die Luft um sie herum.</summary>
    public static double Chill(double inside, double around, bool power, double minutes)
    {
        double hours = System.Math.Max(0, minutes) / 60;
        if (power && inside > FreezerTemperature) return System.Math.Max(FreezerTemperature, inside - CoolsPerHour * hours);
        double drifted = around + (inside - around) * System.Math.Exp(-hours / WarmsHours);
        return power ? System.Math.Min(FreezerTemperature, drifted) : drifted; // draußen noch kälter als darin
    }

    /// <summary>So schnell verdirbt Essen in der Truhe bei dieser Temperatur darin (1 = im Rucksack).</summary>
    public static double FreezerRate(double inside)
    {
        static double Between(double t, double t0, double v0, double t1, double v1) => v0 + (v1 - v0) * (t - t0) / (t1 - t0);
        if (inside <= FrozenBelow) return FrozenRate;
        if (inside <= Farming.FridgeTemperature) return Between(inside, FrozenBelow, FrozenRate, Farming.FridgeTemperature, Farming.FridgeRate);
        double tight = inside >= WarmFrom ? 1 : Between(inside, Farming.FridgeTemperature, Farming.FridgeFactor, WarmFrom, 1);
        return Farming.PerishRate(inside) * tight;
    }

    /// <summary>So viel schneller als im Kühlschrank wird eine Gelkompresse in der Truhe kalt; ist es darin wärmer als im Kühlschrank, gar nicht.</summary>
    public const int GelFaster = 3;

    public static int GelSpeed(double inside) => inside <= FrozenBelow ? GelFaster : inside <= Farming.FridgeTemperature ? 1 : 0;

    // ---------------- Gefriertruhe: Anzeige ----------------

    /// <summary>Der erste gezeigte Stapel: die Truhe selbst mit ihrem Stand; dahinter kommt, was man bei offenem Deckel sieht.</summary>
    public static ItemStack Marker(FreezerView view) => new(BlockIds.Freezer, 1, 0, view.Pack());

    /// <summary>So viele Stapel sieht man bei offenem Deckel.</summary>
    public const int SeenSlots = 8;

    public static FreezerView View(IReadOnlyList<ItemStack>? shown) =>
        shown is { Count: > 0 } && shown[0].Id == BlockIds.Freezer ? FreezerView.Unpack(shown[0].Extra) : new(false, false, (int)Heat.Ambient);

    /// <summary>Die Zeile beim Anschauen: die Temperatur darin und, wenn er fehlt, der Strom.</summary>
    public static string FreezerLine(FreezerView view) => $"{Degrees(view.Degrees)}{(view.Power ? "" : " · kein Strom")}";

    /// <summary>„−18 °C“ mit richtigem Minuszeichen.</summary>
    public static string Degrees(double t) => $"{(System.Math.Round(t) < 0 ? "−" : "")}{System.Math.Abs(System.Math.Round(t)):0} °C";

    // ---------------- Tank ----------------

    /// <summary>So viele Liter fasst der Tank: achtmal das Fass.</summary>
    public const int TankLiters = Barrels.Liters * 8;

    /// <summary>Das eine Feld des Tanks; die Stückzahl sind Liter.</summary>
    public const int TankSlot = 0;

    public static bool IsTank(ushort id) => id >= BlockIds.Tank && id < BlockIds.TankEnd;

    public static bool IsTankTop(ushort id) => id >= BlockIds.TankTop && id < BlockIds.TankEnd;

    /// <summary>Die untere Hälfte, zu der dieser Block gehört: Dort steht, was darin ist.</summary>
    public static BlockPos TankFoot(BlockPos pos, ushort id) => IsTankTop(id) ? pos.Offset(0, -1, 0) : pos;

    /// <summary>
    /// Eimer am Tank: Ein voller gießt hinein (dieselbe Flüssigkeit oder leerer Tank), ein leerer schöpft. Gemischt und angesetzt wird darin nichts.
    /// Je Griff höchstens <paramref name="most"/> Liter (mit Strg einen). Gibt den neuen Eimer zurück, oder null, wenn nichts geht.
    /// </summary>
    public static ItemStack? UseBucket(ItemStack[] slots, ItemStack bucket, int most = Barrels.BucketLiters)
    {
        var tank = slots[TankSlot];
        ushort carried = Barrels.LiquidIn(bucket.Id);
        if (carried != 0)
        {
            if (!tank.IsEmpty && tank.Id != carried) return null;
            int pour = System.Math.Min(System.Math.Min(most, Barrels.LitersIn(bucket)), TankLiters - tank.Count);
            if (pour <= 0) return null;
            slots[TankSlot] = Barrels.Filled(tank, bucket, pour);
            var rest = Barrels.Left(bucket, Barrels.LitersIn(bucket) - pour);
            return Barrels.LitersIn(rest) > 0 ? rest with { Extra = bucket.Extra } : rest; // ein Rest Meerwasser bleibt Meerwasser
        }
        if (bucket.Id != ItemIds.Bucket || tank.IsEmpty) return null;
        int take = System.Math.Min(most, tank.Count);
        slots[TankSlot] = tank.Count > take ? tank.WithCount(tank.Count - take) : ItemStack.Empty;
        return Honey.With(Barrels.Drawn(tank, take), Honey.SortOf(tank));
    }

    /// <summary>Was darin ist: „230 l Milch“ oder „leer“.</summary>
    public static string TankLine(IReadOnlyList<ItemStack>? shown) =>
        shown is { Count: > 0 } && !shown[TankSlot].IsEmpty ? $"{shown[TankSlot].Count} l {Honey.LiquidName(shown[TankSlot])}" : "leer";

    // ---------------- Anzeige ----------------

    /// <summary>Wo der Inhalt dieses Blocks liegt: bei Truhe, Tank und Eisschrank an der ersten Hälfte, sonst am Block selbst.</summary>
    public static BlockPos MainOf(BlockPos pos, ushort id) => IsFreezer(id) ? FreezerMain(pos, id) : Icebox.Is(id) ? Icebox.Foot(pos, id) : TankFoot(pos, id);

    /// <summary>Was beim Anschauen unter dem Namen steht; <paramref name="shown"/> ist, was der Server vom Inhalt meldet. Null für alles andere.</summary>
    public static string? ContentText(ushort block, IReadOnlyList<ItemStack>? shown) =>
        IsFreezer(block) ? FreezerLine(View(shown)) : IsTank(block) ? TankLine(shown) : null;
}
