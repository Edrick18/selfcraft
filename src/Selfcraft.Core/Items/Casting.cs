using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Umbau Schritt 2: Metall im Tiegel schmelzen und in Gussformen am Boden gießen. Der Tiegel steht in einem eigenen Feld der Feuerstelle
/// oder der Esse, darunter vier Felder für das, was im Tiegel liegt (Erzbrocken, Barren, alte Werkzeuge aus Kupfer und Bronze).
/// Mengen in Einheiten wie in Vintage Story (seit Vintage-Treue 6, Teil 3): ein Erzbrocken 5, ein Barren 100, jede Form 100.
/// </summary>
public static class Casting
{
    public const int UnitsPerNugget = 5, UnitsPerIngot = 100;

    /// <summary>So viel Metallbruch bleibt, wenn eine Form mit so viel flüssigem Metall zerspringt: 70 bis 80 % der Menge, der Rest ist verloren.</summary>
    public static int BitsAfterShatter(int units, double roll) => (int)(units * (0.7 + 0.1 * roll) / UnitsPerNugget);

    /// <summary>So viele Brocken passen in jedes der vier Felder des Tiegels (Vintage Story: 128; im Gepäck stapeln sie bis 64).</summary>
    public const int NuggetsPerSlot = 128;

    /// <summary>So viele Einheiten fasst ein Tiegel: vier volle Felder Erzbrocken (Vintage Story: vier Stapel zu 128).</summary>
    public const int CrucibleCapacity = 4 * NuggetsPerSlot * UnitsPerNugget;

    /// <summary>So viele Stück davon fasst ein Feld des Tiegels: Brocken und Legierungszutaten doppelt so viele wie eine Hand, alles andere wie überall.</summary>
    public static int SlotRoom(ushort id) =>
        AlloyUnits(id) > 0 || Units(new ItemStack(id, 1), out _) == UnitsPerNugget ? NuggetsPerSlot : ItemRegistry.MaxStack(id);

    /// <summary>Jede Form braucht so viel (Vintage Story: 20 Brocken für Barren, Spitzhacke, Beil, Schaufel, Hacke, Hammer, Klingen).</summary>
    public const int UnitsPerMold = 100;

    /// <summary>Felder in Feuerstelle und Esse: der Tiegel und vier Felder für seinen Inhalt.</summary>
    public const int CrucibleSlot = 3, ContentFirst = 4, ContentSlots = 4;

    /// <summary>
    /// So lange schmilzt der Inhalt eines Tiegels, sobald er heiß genug ist: wie in Vintage Story 30 s je 20 Brocken (100 Einheiten),
    /// mindestens 5 s.
    /// </summary>
    public static double MeltSeconds(int units) => System.Math.Max(5, 30.0 * units / UnitsPerIngot);

    /// <summary>Hat der Behälter einen Tiegelplatz?</summary>
    public static bool HasCrucible(ContainerKind kind) => kind is ContainerKind.Campfire or ContainerKind.Forge;

    /// <summary>Einheiten flüssiges Metall, die eine Form braucht.</summary>
    public static int CastUnits(MoldShape s) => s == MoldShape.Anvil ? AnvilUnits : s == MoldShape.HelveHead ? HelveHeadUnits : s == MoldShape.Bell ? BellUnits : UnitsPerMold;

    /// <summary>Die Turmglocke (Paket Music): sechs Barren Bronze.</summary>
    public const int BellUnits = 6 * UnitsPerIngot;

    /// <summary>Der Kopf des Hammerwerks braucht zwei Barren (Vintage Story).</summary>
    public const int HelveHeadUnits = 2 * UnitsPerIngot;

    /// <summary>Amboss-Umbau, Teil D: Kupfer- und Bronzeamboss gießt man aus 900 Einheiten (Vintage Story: 9 Barren).</summary>
    public const int AnvilUnits = 9 * UnitsPerIngot;

    /// <summary>
    /// Einheiten Metall, die ein einzelnes Stück im Tiegel hergibt, 0 = schmilzt nicht. Fertige Werkzeuge und Werkzeugköpfe lassen sich
    /// nicht wieder einschmelzen (Vintage Story).
    /// </summary>
    public static int Units(ItemStack s, out Metal metal)
    {
        metal = Metal.Copper;
        if (s.IsEmpty) return 0;
        if (Ores.IsCopperChunk(s.Id)) return UnitsPerNugget; // jede Sorte gleich viel
        switch (s.Id)
        {
            case ItemIds.Cassiterite: metal = Metal.Tin; return UnitsPerNugget;
            case ItemIds.PigIron: metal = Metal.CastIron; return UnitsPerIngot; // Hochofen-Weg B, Teil 3: eine Massel wie ein Barren
        }
        if (GlazingItems.MeltUnits(s.Id, out metal) is var units and > 0) return units; // Moderne: Glasgemenge und Gold
        if (GunItems.MeltUnits(s.Id, out metal) is var lead and > 0) return lead; // Fernwaffen: Blei
        if (Content.FurnishPack.MeltUnits(s.Id, out metal) is var stones and > 0) return stones; // Paket Furnish: Spielsteine
        if (MachiningItems.MeltUnits(s.Id, out metal) is var brass and > 0) return brass; // Werkzeugmaschinen: Messing und Späne
        if (OreMetals.MeltUnits(s.Id, out metal) is var ore and > 0) return ore; // Paket Erze: Silber, Nickel und die Legierungsbarren
        if (MetalItems.MeltUnits(s.Id, out metal) is var scrap and > 0) return scrap; // Gruppe Metall: Bruch, Blech und Teile
        metal = Metal.Copper;
        // Klumpen und Kristallerz fehlen hier mit Absicht: erst zerschlagen (OreLumps)
        if (Metals.IngotMetal(s.Id) is { } m && (m == Metal.Tin || Metals.Castable(m)))
        {
            metal = m;
            return UnitsPerIngot;
        }
        return 0;
    }

    /// <summary>
    /// Zutaten, die nur in einer Mischung schmelzen und keinen eigenen Barren haben (Zinkblende und Wismutglanz): Einheiten je Stück, 0 für alles
    /// andere. Sie sind kein <see cref="Metal"/>, dessen drei Bit im Tiegel sind voll.
    /// </summary>
    public static int AlloyUnits(ushort id) => id is ItemIds.Sphalerite or ItemIds.Bismuthinite ? UnitsPerNugget : 0;

    /// <summary>Wismutbronze für einen Barren: so viele Brocken Kupfer, Zinkblende und Wismutglanz (60, 25 und 15 %).</summary>
    public const int BismuthBronzeCopper = 12, BismuthBronzeZinc = 5, BismuthBronzeBismuth = 3;

    /// <summary>Messing für einen Barren: so viele Brocken Kupfer und Zinkblende (65 und 35 %).</summary>
    public const int BrassCopper = 13, BrassZinc = 7;

    /// <summary>Erst unter dieser Temperatur lässt sich das Stück aus der Gussform nehmen (Vintage Story: 200 °C).</summary>
    public const double TakeOutBelow = 200;

    /// <summary>Schmilzt das im Tiegel?</summary>
    public static bool CanMelt(ushort id) => Units(new ItemStack(id, 1), out _) > 0 || AlloyUnits(id) > 0;

    /// <summary>
    /// Schwefel aus Pyrit: Im offenen Feuer verbrennt er, im geschlossenen Tiegel schmilzt er heraus. So viele Brocken geben einen Schwefel (mehr als ein
    /// Viertel des Gewichts gibt Pyrit auch wirklich nicht her), ab dieser Hitze, die ein Holzfeuer schafft. In Vintage Story gibt es Schwefel nur als
    /// Erz; Zahlen vorläufig, Claude.
    /// </summary>
    public const int PyritePerSulfur = 4;
    public const double SulfurFrom = 550;

    /// <summary>Darf das in den Tiegel auf der Feuerstelle? Alles, was schmilzt, und Pyrit.</summary>
    public static bool FitsCrucible(ushort id) => CanMelt(id) || id == ItemIds.Pyrite;

    public static int PyriteIn(IEnumerable<ItemStack> content) => content.Where(s => s.Id == ItemIds.Pyrite).Sum(s => s.Count);

    /// <summary>Was aus dem Tiegelinhalt wird: Metall und Einheiten, oder warum es nicht geht.</summary>
    public readonly record struct Charge(Metal? Metal, int Units, double MeltTemperature, string Problem)
    {
        public bool Ok => Metal is not null && Problem.Length == 0;
    }

    /// <summary>
    /// Mischung im Tiegel: nur Kupfer, nur Zinn, nur Bronze oder Kupfer im Verhältnis für Bronze, entweder mit Zinn (8–12 % wie in Vintage Story)
    /// oder mit Zink und Wismut (<see cref="Metals.BronzeZincMin"/>), oder mit Zink allein für Messing (<see cref="Metals.BrassZincMin"/>). Geschmolzen wird erst, wenn das heißeste Metall darin flüssig wird.
    /// </summary>
    public static Charge Mix(IEnumerable<ItemStack> content)
    {
        if (OreMetals.Alloy(content) is { } alloy) return alloy; // Paket Erze: Schwarzbronze, Elektrum, Lote und die übrigen
        int cu = 0, sn = 0, bz = 0, ci = 0, own = 0, zn = 0, bi = 0;
        Metal? added = null; // ein später hinzugekommenes gießbares Metall: nur rein
        bool mixed = false, pyrite = false;
        foreach (var s in content)
        {
            pyrite |= s.Id == ItemIds.Pyrite;
            if (!s.IsEmpty && AlloyUnits(s.Id) is var part and > 0)
            {
                if (s.Id == ItemIds.Sphalerite) zn += part * s.Count;
                else bi += part * s.Count;
                continue;
            }
            int u = Units(s, out var m) * s.Count;
            if (u <= 0) continue;
            switch (m)
            {
                case Metal.Copper: cu += u; break;
                case Metal.Tin: sn += u; break;
                case Metal.CastIron: ci += u; break;
                case Metal.Bronze: bz += u; break;
                case Metal.Zinc: zn += u; break;
                case Metal.Bismuth: bi += u; break;
                default:
                    mixed |= added is { } other && other != m;
                    added = m;
                    own += u;
                    break;
            }
        }
        int total = cu + sn + bz + ci + own + zn + bi;
        if (total == 0) return new Charge(null, 0, 0, "");
        if (pyrite) return new Charge(null, total, 0, "Pyrit gehört allein in den Tiegel.");
        if (total > CrucibleCapacity) return new Charge(null, total, 0, $"Zu viel für einen Tiegel: {total} Einheiten, er fasst {CrucibleCapacity}.");
        if (added is { } a)
            return own == total && !mixed ? new Charge(a, total, Heat.MeltPoint(a), "")
                : new Charge(null, total, 0, a == Metal.Glass ? "Glasgemenge nicht mit Metall mischen." : $"{Metals.Name(a)} nicht mit anderen Metallen mischen.");
        if (ci > 0) return ci == total ? new Charge(Metal.CastIron, total, Heat.MeltPoint(Metal.CastIron), "")
            : new Charge(null, total, 0, "Roheisen nicht mit anderen Metallen mischen.");
        if (bz > 0 && bz < total) return new Charge(null, total, 0, "Bronze nicht mit anderen Metallen mischen.");
        if (bz > 0) return new Charge(Metal.Bronze, total, Heat.MeltPoint(Metal.Bronze), "");
        if (zn > 0 && cu > 0 && sn + bi == 0 && zn / (double)total >= Metals.BrassZincMin - 1e-9) // viel Zink und sonst nur Kupfer: Messing
            return Metals.Within(zn / (double)total, Metals.BrassZincMin, Metals.BrassZincMax) ? new Charge(Metal.Brass, total, Heat.MeltPoint(Metal.Copper), "")
                : new Charge(null, total, 0, $"Zu viel Zink für Messing ({zn * 100 / (double)total:0.#} %, gebraucht {Metals.BrassZincMin * 100:0} bis {Metals.BrassZincMax * 100:0} %).");
        if (zn == total) return new Charge(Metal.Zinc, total, Heat.MeltPoint(Metal.Zinc), ""); // allein zu eigenen Barren (Vintage Story)
        if (bi == total) return new Charge(Metal.Bismuth, total, Heat.MeltPoint(Metal.Bismuth), "");
        if (zn + bi > 0) return BismuthBronze(cu, sn, zn, bi, total);
        if (sn == 0) return new Charge(Metal.Copper, total, Heat.MeltPoint(Metal.Copper), "");
        if (cu == 0) return new Charge(Metal.Tin, total, Heat.MeltPoint(Metal.Tin), "");
        double share = sn / (double)total;
        if (!Metals.IsBronzeMix(cu, sn))
            return new Charge(null, total, 0, share < Metals.BronzeTinMin
                ? $"Zu wenig Zinn für Bronze ({share * 100:0.#} %, gebraucht {Metals.BronzeTinMin * 100:0} bis {Metals.BronzeTinMax * 100:0} %)."
                : $"Zu viel Zinn für Bronze ({share * 100:0.#} %, gebraucht {Metals.BronzeTinMin * 100:0} bis {Metals.BronzeTinMax * 100:0} %).");
        return new Charge(Metal.Bronze, total, Heat.MeltPoint(Metal.Copper), "");
    }

    /// <summary>Kupfer mit Zink und Wismut, die beiden nur zusammen und nur ohne Zinn: Wismutbronze.</summary>
    private static Charge BismuthBronze(int cu, int sn, int zn, int bi, int total)
    {
        Charge No(string why) => new(null, total, 0, why);
        if (sn > 0) return No("Zinn nicht mit Zink oder Wismut mischen.");
        if (cu == 0) return No("Zink und Wismut lassen sich ohne Kupfer nicht zusammen gießen, nur einzeln oder mit Kupfer als Bronze.");
        string? Off(string what, int part, double min, double max)
        {
            double share = part / (double)total;
            return Metals.Within(share, min, max) ? null
                : $"Zu {(share < min ? "wenig" : "viel")} {what} für Wismutbronze ({share * 100:0.#} %, gebraucht {min * 100:0} bis {max * 100:0} %).";
        }
        var off = Off("Zink", zn, Metals.BronzeZincMin, Metals.BronzeZincMax) ?? Off("Wismut", bi, Metals.BronzeBismuthMin, Metals.BronzeBismuthMax);
        return off is null ? new Charge(Metal.BismuthBronze, total, Heat.MeltPoint(Metal.Copper), "") : No(off);
    }

    // ---------------- Tiegel mit Metall ----------------

    /// <summary>
    /// Metall (3 Bit), Einheiten (12 Bit) und Temperatur in ganzen Grad (12 Bit) in einer Zahl; Bit 27 kennzeichnet diese Fassung
    /// (seit Vintage-Treue 6, Teil 3). Vorher waren es 8 Bit Einheiten zu 20 je Barren.
    /// </summary>
    public static int Pack(Metal m, int units, double temperature) =>
        ((int)m & 7) | System.Math.Clamp(units, 0, 4095) << 3 | (int)System.Math.Clamp(System.Math.Round(temperature), 0, 4095) << 15 | PackV2
        | ((int)m >> 3 & 7) << 28;

    private const int PackV2 = 1 << 27;

    public static (Metal Metal, int Units, double Temperature) Unpack(int data)
    {
        if ((data & PackV2) != 0) return ((Metal)((data & 7) | (data >> 28 & 7) << 3), (data >> 3) & 4095, (data >> 15) & 4095);
        // alter Tiegel: 20 Einheiten waren ein Barren, jetzt sind es 100
        return ((Metal)(data & 7), ((data >> 3) & 255) * UnitsPerIngot / 20, (data >> 11) & 4095);
    }

    public static ItemStack Molten(Metal m, int units, double temperature) => new(ItemIds.CrucibleMolten, 1, Pack(m, units, temperature));

    /// <summary>Ist das Metall im Tiegel flüssig genug zum Gießen?</summary>
    public static bool IsLiquid(Metal m, double temperature) => temperature >= Heat.MeltPoint(m);

    /// <summary>Name mit Inhalt, etwa „Tiegel mit Kupfer (60 Einheiten, 1210 °C, flüssig)“.</summary>
    public static string Describe(ItemStack s)
    {
        var (m, units, t) = Unpack(s.Data);
        return $"Tiegel mit {Metals.Name(m)} ({units} Einheiten, {Heat.Text(t)}, {(IsLiquid(m, t) ? "flüssig" : "erstarrt")})";
    }

    /// <summary>Was die Form hergibt; 0, wenn das Metall nicht hineinpasst.</summary>
    public static ushort Result(MoldShape s, Metal m) => Metals.CastResult(s, m);

    /// <summary>In so vielen Stufen zeigt sich, wie voll eine Gussform ist.</summary>
    public const int FullForm = 16;

    /// <summary>Welches Metall aus dieser Form dieses Stück gibt; null, wenn keines.</summary>
    public static Metal? MetalOf(MoldShape s, ushort result)
    {
        foreach (var m in Enum.GetValues<Metal>())
            if (Result(s, m) == result) return m;
        return null;
    }

    /// <summary>So viele Stück gibt eine Form: eines, aus der Kugelform gleich mehrere.</summary>
    public static int ResultCount(MoldShape s) => s switch { MoldShape.Ball => GunItems.BallsPerMold, MoldShape.Platelets => Forging.PlateletsPerIngot, _ => 1 };
}
