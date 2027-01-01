using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was in einem Glasbecken zu sehen ist: Boden, vier Zierstücke, drei Tiere, Wasser (0–1), Trübung (0–1) und ob satt.</summary>
public sealed record TankView(ushort Ground, ushort[] Decor, ushort[] Animals, double Water, double Cloud, bool Fed)
{
    public static readonly TankView Empty = new(0, [0, 0, 0, 0], [0, 0, 0], 0, 0, false);
}

/// <summary>Zahlen und Fragen des Pakets Leisure, die Server, Bild und Texte teilen. Alles vorläufig, von Claude (in Vintage Story gibt es davon nichts).</summary>
public static class LeisureRules
{
    // ---------------- Springbrunnen ----------------

    /// <summary>Darunter friert der Brunnen ein (°C); so viele Felder bilden höchstens ein Becken.</summary>
    public const double FreezeAt = -1;
    public const int PoolMost = 256;

    // ---------------- Glasbecken ----------------

    /// <summary>Plätze: Bodengrund, Zierat, Tiere.</summary>
    public const int GroundSlot = 0, DecorSlot = 1, DecorPlaces = 4, AnimalSlot = DecorSlot + DecorPlaces, AnimalPlaces = 3, TankSlots = AnimalSlot + AnimalPlaces;

    /// <summary>Ein Eimer füllt einen Block Becken. <c>Setting</c> zählt in feineren Teilen, damit sich Wasser auf mehrere Blöcke verteilt.</summary>
    public const int TankLiters = 10, TankFull = 240, UnitsPerLiter = TankFull / TankLiters;

    /// <summary>So viele Blöcke gehören höchstens zu einem Becken.</summary>
    public const int TankMost = 128;

    /// <summary>So lange macht eine Fütterung satt; so viele Spielstunden braucht ein Tier, bis ein Block Wasser ganz trüb ist.</summary>
    public const double FedHours = 48, CloudHours = 24 * 14;

    /// <summary>Ab hier heißt das Wasser trüb. Zierpflanzen halten es länger klar: jede so viel vom Dreck eines Tiers.</summary>
    public const double CloudyFrom = 0.5, PlantCleans = 0.3;

    /// <summary>So viel Platz in einer geraden Linie braucht ein Fisch, in Vielfachen seiner Länge.</summary>
    public const double FishRoom = 1.6;

    public static bool IsGround(ushort id) =>
        id != 0 && BlockRegistry.Exists(id) && (MoreSands.IsSand(id) || MoreSands.IsGravel(id) || Soil.IsDirt(id) || BlockIds.IsTurf(id) || id is BlockIds.Clay or BlockIds.RedClay);

    public static bool IsDecor(ushort id) => id is >= LeisureIds.TankChest and <= LeisureIds.TankJar || id != 0 && Meshing.Models.TankDecor(id) is not null;

    /// <summary>Lebt diese Zier und hält das Wasser klar?</summary>
    public static bool IsPlant(ushort id) => BlockRegistry.Exists(id) && BlockRegistry.Get(id).Material == BlockMaterial.Plant;

    public static bool IsAnimal(ushort id) => Fishes.OfItem(id) is not null || Butterflies.SpeciesOf(id) is not null || LeisureIds.IsLive(id);

    /// <summary>Braucht das Tier Wasser? Der Frosch nimmt beides, der Falter nur ein trockenes Becken.</summary>
    public static bool NeedsWater(ushort id) => Fishes.OfItem(id) is not null || id is LeisureIds.LiveCrayfish or LeisureIds.LiveCrab;

    public static bool NeedsDry(ushort id) => Butterflies.SpeciesOf(id) is not null;

    public static bool IsFeed(ushort id) => Angling.BaitOf(id) is not (BaitKind.None or BaitKind.Spinner or BaitKind.BronzeSpinner) && !IsAnimal(id) || id == ItemIds.Flour || WildFlowers.Of(id) is not null;

    /// <summary>Was daraus für das Spiel wird: die Plätze, dahinter ein Stapel mit Wasser, Trübung und Hunger.</summary>
    public static ItemStack[] Show(ItemStack[] slots, int water, double cloud, bool fed) =>
        [.. slots, new ItemStack(LeisureIds.Tank, 1, Extra: water | (int)System.Math.Round(System.Math.Clamp(cloud, 0, 1) * 15) << 8 | (fed ? 1 << 12 : 0))];

    public static TankView View(IReadOnlyList<ItemStack>? shown)
    {
        if (shown is null || shown.Count != TankSlots + 1) return TankView.Empty;
        ushort Id(int i) => shown[i].IsEmpty ? (ushort)0 : shown[i].Id;
        int x = shown[TankSlots].Extra;
        return new(Id(GroundSlot), [.. Enumerable.Range(DecorSlot, DecorPlaces).Select(Id)], [.. Enumerable.Range(AnimalSlot, AnimalPlaces).Select(Id)], (x & 255) / (double)TankFull, (x >> 8 & 15) / 15.0, (x >> 12 & 1) != 0);
    }

    /// <summary>Alle Blöcke des Beckens, zu dem dieser gehört, von unten nach oben.</summary>
    public static List<BlockPos> TankGroup(Func<BlockPos, ushort> world, BlockPos pos)
    {
        ushort id = world(pos);
        var found = new List<BlockPos> { pos };
        var seen = new HashSet<BlockPos> { pos };
        for (int i = 0; i < found.Count; i++)
            foreach (var (x, y, z) in Meshing.Models.ConnectSides)
                if (found.Count < TankMost && found[i].Offset(x, y, z) is var p && !seen.Contains(p) && world(p) == id)
                {
                    seen.Add(p);
                    found.Add(p);
                }
        return [.. found.OrderBy(p => p.Y).ThenBy(p => p.X).ThenBy(p => p.Z)];
    }

    /// <summary>Längste gerade Strecke auf einer Höhe in diesem Becken (Blöcke).</summary>
    public static int TankRun(IReadOnlyCollection<BlockPos> group)
    {
        var all = group.ToHashSet();
        int best = 1;
        foreach (var p in all)
            foreach (var (x, z) in ((int, int)[])[(1, 0), (0, 1)])
            {
                if (all.Contains(p.Offset(-x, 0, -z))) continue;
                int n = 1;
                while (all.Contains(p.Offset(x * n, 0, z * n))) n++;
                best = System.Math.Max(best, n);
            }
        return best;
    }

    public static string TankLine(TankView v, bool frame)
    {
        var words = new List<string> { v.Water <= 0 ? "trocken" : v.Water < 0.35 ? "wenig Wasser" : v.Cloud >= 0.85 ? "ganz trübes Wasser" : v.Cloud >= CloudyFrom ? "trübes Wasser" : "klares Wasser" };
        if (v.Animals.Any(a => a != 0)) words.Add(v.Fed ? "Tiere satt" : "Tiere hungrig");
        return string.Join(", ", words);
    }

    // ---------------- Schnee und Eis ----------------

    /// <summary>Spielstunden, bis eine Kugel eine Größe oder eine Eisfigur eine Stufe verliert, bei dieser Wärme über null; darunter nie.</summary>
    public static double MeltHours(double temperature) => System.Math.Clamp(110 / System.Math.Max(0.5, temperature), 4, 60);

    /// <summary>So oft wird bei Frost nachgesehen, und so lange hält eine frische Figur mindestens.</summary>
    public const double FrostLook = 6, FirstLook = 10;

    // ---------------- Bedienen ----------------

    /// <summary>Was die rechte Taste an diesem Block mit diesem Ding in der Hand tut; null, wenn sie tut, was sie sonst tut. So entscheidet das Spiel, ob es den Klick schickt.</summary>
    public static string? Job(ushort block, ushort held, bool sneak)
    {
        if (held == ThrownSnowball) return sneak && (SnowLayers.Is(block) || block == SnowLayers.SnowBlock) ? "Schneekugel anfangen" : LeisureIds.IsBall(block) && sneak ? "Schnee andrücken" : null;
        if (LeisureIds.IsLive(held) && !LeisureIds.IsTank(block)) return !sneak ? "freilassen" : null;
        if (!LeisureIds.Is(block)) return null;
        bool bucket = held is ItemIds.Bucket or ItemIds.BucketWater;
        if (LeisureIds.IsBall(block)) return LeisureIds.IsBall(held) ? held - block > 0 ? null : "aufsetzen" : sneak ? held == 0 ? "hochheben" : null : held == 0 || !BlockRegistry.Exists(held) ? "rollen" : null;
        if (LeisureIds.IsSnowman(block))
            return LeisureIds.IsBall(held) ? "aufsetzen" : held == 0 ? sneak ? "Schmuck abnehmen" : null : Snowmen.SlotFor(held) switch
            {
                Snowmen.Hat => "Hut aufsetzen", Snowmen.Scarf => "Schal umbinden", Snowmen.Nose => "Nase einsetzen", Snowmen.Coal => "Augen, Mund und Knöpfe setzen", Snowmen.Arms => "Arm anstecken",
                Snowmen.Tool => "in den Arm geben", _ => held == ThrownSnowball ? "ausbessern" : null,
            };
        if (LeisureIds.IsTank(block))
            return held == 0 ? sneak ? "Zierat herausnehmen" : "ansehen" : held == ItemIds.BucketWater ? "Wasser eingießen" : held == ItemIds.Bucket ? "Wasser schöpfen" : held == ItemIds.ButterflyNet ? "Tier herausfangen"
                : sneak ? null : IsAnimal(held) ? "einsetzen" : IsFeed(held) && WildFlowers.Of(held) is null ? "füttern" : IsGround(held) ? "Boden einstreuen" : IsDecor(held) ? "hineinstellen" : null;
        if (LeisureIds.IsNozzle(block) && !bucket) return sneak || held != 0 && BlockRegistry.Exists(held) ? null : "Wasserbild wechseln";
        if (LeisureIds.IsFountain(block) || LeisureIds.IsBirdbath(block)) return held == ItemIds.BucketWater ? "füllen" : held == ItemIds.Bucket ? "Wasser schöpfen" : null;
        if (LeisureIds.IsSundial(block)) return sneak || held != 0 && BlockRegistry.Exists(held) ? null : "Zeit ablesen";
        if (LeisureIds.IsChime(block)) return sneak || held != 0 && BlockRegistry.Exists(held) ? null : "anstoßen";
        return null;
    }

    private static ushort ThrownSnowball => Thrown.ThrownItems.Snowball;

    // ---------------- Körper ----------------

    public static GateBox[] Body(ushort id)
    {
        static GateBox Mid(int half, int high, int low = 0) => new((byte)(8 - half), (byte)low, (byte)(8 - half), (byte)(8 + half), (byte)high, (byte)(8 + half));
        if (LeisureIds.IsColumn(id)) return [Mid(4, 16)];
        if (LeisureIds.IsBowl(id)) return [Mid(4, 6), Mid(8, 10, 6)];
        if (LeisureIds.IsNozzle(id)) return [Mid(3, 9)];
        if (LeisureIds.IsTank(id)) return [Mid(8, 16)];
        if (LeisureIds.IsBall(id)) return [Mid((int)Snowmen.Radius(id - LeisureIds.Ball), (int)(Snowmen.Radius(id - LeisureIds.Ball) * 2))];
        if (LeisureIds.IsSnowman(id)) return LeisureIds.IsSnowmanTop(id) ? [Mid(5, 7), Mid(4, 14, 7)] : [Mid(7, 14), Mid(6, 16, 14)];
        if (LeisureIds.IsIce(id)) return [Mid(5, LeisureIds.IceStage(id) switch { 0 => 14, 1 => 10, _ => 6 })];
        if (LeisureIds.IsSundial(id)) return [Mid(4, 9), Mid(7, 11, 9), Mid(1, 14, 11)];
        if (LeisureIds.IsBirdbath(id)) return [Mid(4, 9), Mid(7, 13, 9)];
        if (LeisureIds.IsFount(id)) return [Mid(5, 11)];
        if (LeisureIds.IsCandle(id)) return [Mid(2, 14)];
        if (id == LeisureIds.Battery) return [Mid(6, 9)];
        if (LeisureIds.IsSpout(id))
        {
            var (ax, az, bx, bz) = Anvils.TurnRect(LeisureIds.Facing(id), 4, 0, 12, 7);
            return [new((byte)ax, 3, (byte)az, (byte)bx, 14, (byte)bz)];
        }
        return [];
    }

    /// <summary>Körper eines Brunnenbeckens je nach verbundenen Seiten: Boden und Rand, dazwischen watet man. Der Rand zählt etwas niedriger als zu sehen, so steigt man ohne Sprung hinein.</summary>
    public static GateBox[] PoolBody(int sides)
    {
        var l = new List<GateBox> { new(0, 0, 0, 16, 2, 16) };
        if ((sides & LeisureShapes.North) == 0) l.Add(new(0, 2, 0, 16, 8, 3));
        if ((sides & LeisureShapes.South) == 0) l.Add(new(0, 2, 13, 16, 8, 16));
        if ((sides & LeisureShapes.West) == 0) l.Add(new(0, 2, 0, 3, 8, 16));
        if ((sides & LeisureShapes.East) == 0) l.Add(new(13, 2, 0, 16, 8, 16));
        return [.. l];
    }

    /// <summary>Hat einen Körper: alles außer Rakete, Feuerrad, Böller, Zündschnur und Windspiel.</summary>
    public static bool HasBody(ushort id) => LeisureIds.Is(id) && !LeisureIds.IsBasin(id) && Body(id).Length > 0;

    // ---------------- Garten ----------------

    /// <summary>Uhrzeit, wie sie der Schatten zeigt; null bei Nacht.</summary>
    public static string SundialReads(double hour, bool sunny) =>
        hour is < 5 or > 19 ? "Ohne Sonne zeigt sie nichts." : !sunny ? "Der Himmel ist zu, sie wirft keinen Schatten." : $"Der Schatten steht bei {(int)System.Math.Floor(hour)}{((int)(hour % 1 * 4) is var q and > 0 ? $".{q * 15:00}" : "")} Uhr.";
}
