using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Ein Kochherd mit allen seinen Werten. Seine Kennungen liegen hintereinander ab <see cref="First"/>: ohne Richtung erst kalt, dann
/// brennend (2 Kennungen); mit Richtung (<see cref="Faced"/>) vier kalte (Norden, Osten, Süden, Westen), dann vier brennende
/// (8 Kennungen). Glut sieht aus wie kalt: Den Zustand führt der Behälter (<see cref="BlockContainer.Timer"/>).
/// </summary>
/// <param name="Epoch">1 Kupfer, 2 Bronze, 3 Eisen, 4 Mechanik, 5 Industrie, 6 Strom, 7 Moderne.</param>
/// <param name="CookSpeed">So viel schneller als die Feuerstelle: für beide Töpfe und das Braten.</param>
/// <param name="FuelLasts">So viel länger hält der Brennstoff: Der Abbrand wird dadurch geteilt, auch der im Leerlauf.</param>
/// <param name="Pots">Kochstellen (1 oder 2), jede mit eigenem Topf und eigenem Fortschritt.</param>
/// <param name="Servings">Höchste Portionenzahl je Topf (<see cref="Cooking.Evaluate"/>), höchstens 7.</param>
/// <param name="EmberHours">So viele Spielstunden hält die Glut nach dem Ausgehen.</param>
/// <param name="CoolTau">Zeitkonstante beim Abkühlen in Sekunden (wie <see cref="Heat.FireCoolTau"/>).</param>
/// <param name="Closed">Geschlossen: Regen löscht nicht, und solange die Glut hält, bleiben <see cref="Stoves.EmberTemperature"/> °C.</param>
public sealed record StoveKind(string Key, string Name, int Epoch, bool Faced, double CookSpeed, double FuelLasts, int Pots, int Servings,
    double EmberHours, double CoolTau, bool Closed)
{
    /// <summary>Die erste Kennung (kalt, nach Norden); zugleich der Gegenstand.</summary>
    public ushort First { get; init; }

    /// <summary>Stelle in <see cref="Stoves.Kinds"/> (Symbol: <see cref="BlockRegistry.TileStoveIcon0"/> + Index).</summary>
    public int Index { get; init; }

    public int Variants => Faced ? 8 : 2;

    /// <summary>Ab der Eisenzeit: in einem geschlossenen Raum wärmt er das ganze Haus.</summary>
    public bool HeatsHouse => Epoch >= 3;

    /// <summary>Ab der Mechanik: kocht von allein aus der Kiste daneben (Bratenwender an der Welle, Dampfherd unter Dampf).</summary>
    public bool Automatic => Epoch >= 4;

    /// <summary>Industrie: kein eigenes Feuer, Hitze und Antrieb kommen als Dampf aus der Dampfmaschine.</summary>
    public bool Steam => Epoch == 5;

    /// <summary>Strom: kein Feuer und kein Dampf; heiß, solange genug Strom ankommt.</summary>
    public bool Electric => Epoch >= 6;

    /// <summary>Elektroherd und Induktionsherd holen ohne Leitung aus jedem Vorrat, der höchstens so viele Blöcke entfernt steht.</summary>
    public int PantryReach { get; init; } = Stoves.PantryReach;

    /// <summary>Strombedarf je Topf, der kocht, in Watt.</summary>
    public double WattsPerPot { get; init; } = Electrics.StoveWattsPerPot;

    /// <summary>Moderne: Das Magnetfeld heizt den Topf selbst. Sofort heiß, und Fertiges bleibt warm und frisch, solange Strom anliegt.</summary>
    public bool Induction => Epoch >= 7;

    /// <summary>Hat der Herd ein eigenes Feuer (und damit Brennstoff, Glut und Rauch)?</summary>
    public bool HasFire => !Steam && !Electric;

    /// <summary>Der Bratenwender: von allein kocht er nur mit Kraft an der Welle (Rückseite oder Seiten), sonst von Hand.</summary>
    public bool NeedsShaft => Automatic && HasFire;
}

/// <summary>
/// Kochherde je Epoche (Vorbild Vintage Story): ab der Kupferzeit je Zeitalter ein Herd, nur zum Kochen. Werte
/// vorläufig. Alle teilen sich <see cref="ContainerKind.Stove"/>; welcher Herd es ist, sagt der Block (<see cref="Of"/>).
///
/// <para>Jede Epoche bringt eine neue Fähigkeit und behält die früheren: längerer Brennstoff (Lehmherd), zwei Töpfe (Zweilochherd),
/// geschlossen und das Haus heizend (Gemauerter Herd), von allein aus der Kiste daneben (Bratenwender an der Welle), ohne eigenes
/// Feuer unter Dampf (Dampfherd), aus allen Vorräten in der Nähe (Elektroherd), doppelt so schnell und ohne Anheizen (Induktionsherd). Gebacken wird nur im Lehmbackofen.</para>
///
/// <para><b>Felder</b> (<see cref="SlotCount"/> = 14, bei jedem Herd gleich; was er nicht hat, ist versteckt und nimmt nichts an,
/// siehe <see cref="UsesSlot"/>):
/// 0 Brennstoff (nicht beim Dampfherd) · Topf A: 1 Garen (Topf oder Bratgut), 2 Fertig, 4–7 Im Gefäß · 3 unbenutzt ·
/// Topf B: 8 Garen, 9 Fertig, 10–13 Im Gefäß.</para>
///
/// <para><b>Zustand im Behälter:</b> <see cref="BlockContainer.Progress"/> Topf A (Kochen oder Braten),
/// <see cref="BlockContainer.Progress2"/> Topf B, <see cref="BlockContainer.Memory"/> was die Automatik je Topf nachlegt. Brennt er
/// (oder steht er unter Dampf), steht in der Welt die brennende Kennung; bei Glut die kalte mit <see cref="BlockContainer.Timer"/>
/// &gt; 0 (Restsekunden).</para>
///
/// <para><b>Richtung:</b> Wie beim Lehmbackofen zeigt die Richtung vom Spieler weg; die Vorderseite (Feuerluke) liegt bei
/// Richtung + 2. Modelle baut man mit der Vorderseite nach Süden (+Z) und dreht sie um <see cref="Facings.Of"/>.</para>
///
/// <para><b>Sichtbares</b> (<c>DisplayMsg.Items</c>: Der Server füllt, <c>Models.Shown</c> zeichnet): entweder leer (nichts zu sehen)
/// oder genau <see cref="DisplayLength"/> = 2 Einträge, Unbelegtes ist <see cref="ItemStack.Empty"/>.
/// [<see cref="DisplayPotA"/>] Topf A: das Stück im Feld „Garen“ (Anzahl 1), ist das leer, das Gefäß im Feld „Fertig“
/// (nur <see cref="Cooking.IsFireVessel"/>), sonst leer. [<see cref="DisplayPotB"/>] Topf B ebenso.</para>
/// </summary>
public static class Stoves
{
    public const string InductionKey = "induction_range";

    public static readonly StoveKind[] Kinds = Number(
    [
        new("clay_hearth", "Lehmherd", 1, true, 1, 2, 1, 6, 3, 90, false),
        new("twin_hearth", "Zweilochherd", 2, true, 1, 2, 2, 6, 4, 120, false),
        new("brick_stove", "Gemauerter Herd", 3, true, 1, 2, 2, 6, 8, 180, true),
        new("jack_range", "Herd mit Bratenwender", 4, true, 1, 2, 2, 6, 8, 180, true),
        new("kitchen_range", "Dampfherd", 5, true, 1, 2, 2, 6, 0, 150, true),
        new("electric_range", "Elektroherd", 6, true, 1, 2, 2, 6, 0, 150, true),
        new(InductionKey, "Induktionsherd", 7, true, 2, 2, 2, 6, 0, 40, true) { PantryReach = 16, WattsPerPot = 80 },
    ]);

    private static StoveKind[] Number(StoveKind[] kinds)
    {
        int next = BlockIds.StoveFrom;
        for (int i = 0; i < kinds.Length; i++)
        {
            // Der Elektroherd liegt bei den übrigen Strom-Blöcken in der zweiten Reihe, der Induktionsherd im Paket Epochs
            kinds[i] = kinds[i] with { First = kinds[i].Induction ? Content.EpochIds.Induction : kinds[i].Electric ? BlockIds.ElectricStove : (ushort)next, Index = i };
            if (!kinds[i].Electric) next += kinds[i].Variants;
        }
        return kinds;
    }

    /// <summary>Wärme, die ein geschlossener Herd hält, solange die Glut glimmt (über 75 °C verdirbt nichts).</summary>
    public const double EmberTemperature = 90;

    /// <summary>
    /// Der Elektroherd holt ohne Leitung aus jedem Vorrat, der höchstens so viele Blöcke entfernt steht (die älteren Herde nur aus dem
    /// direkt daneben), und stellt Fertiges dorthin.
    /// </summary>
    public const int PantryReach = 8;

    /// <summary>So heiß ist der Dampfherd unter Dampf und der Elektroherd mit Strom (genug für jeden Topf; Teig und Kalk bräuchten mehr).</summary>
    public const double SteamTemperature = 150;

    /// <summary>
    /// Offene Kamine (Paket House): Feuerstelle im Wohnzimmer mit einem Topfplatz, sie wärmt das ganze Haus. Eigene Liste, damit die Leiter der sechs Herde bleibt, wie sie ist.
    /// Vorläufig von Claude: hält den Brennstoff wie die offene Feuerstelle, der gemauerte Rücken glimmt fünf Stunden nach.
    /// </summary>
    public static readonly StoveKind[] Hearths = [.. Content.HouseIds.Hearths.Select((h, i) =>
        new StoveKind(h.Key, h.Name, 3, true, 1, 1, 1, 6, 5, 150, false) { First = Content.HouseIds.Make(Content.HousePart.Fireplace, i), Index = Kinds.Length }),
        new StoveKind("brazier", "Kohlebecken", 2, true, 1, 1.5, 1, 6, 4, 60, false) { First = Content.VariantIds.Brazier, Index = Kinds.Length + 1 }]; // trägt man dahin, wo es kalt ist (Content/Variants)

    public static bool Is(ushort id) => id >= BlockIds.StoveFrom && id < BlockIds.StoveEnd || Content.HouseIds.IsFireplace(id) || Content.VariantIds.IsBrazier(id) || Electrics.PartOf(id) == ElectricPart.Stove;

    public static StoveKind? Of(ushort id)
    {
        if (!Is(id)) return null;
        foreach (var k in Kinds)
            if (id >= k.First && id < k.First + k.Variants) return k;
        foreach (var k in Hearths)
            if (id >= k.First && id < k.First + k.Variants) return k;
        return null;
    }

    public static StoveKind ByKey(string key) => Kinds.First(k => k.Key == key);

    /// <summary>Die brennende Kennung eines Herds? Falsch für alles andere.</summary>
    public static bool IsLit(ushort id) => Of(id) is { } k && id - k.First >= k.Variants / 2;

    /// <summary>Derselbe Herd in derselben Richtung, kalt. Andere Blöcke bleiben, wie sie sind.</summary>
    public static ushort Cold(ushort id) => IsLit(id) ? (ushort)(id - Of(id)!.Variants / 2) : id;

    /// <summary>Derselbe Herd in derselben Richtung, brennend. Andere Blöcke bleiben, wie sie sind.</summary>
    public static ushort Lit(ushort id) => Is(id) && !IsLit(id) ? (ushort)(id + Of(id)!.Variants / 2) : id;

    public static ushort Make(StoveKind kind, bool lit, int facing = 0) =>
        (ushort)(kind.First + (lit ? kind.Variants / 2 : 0) + (kind.Faced ? facing & 3 : 0));

    // ---------------- Alte Spielstände ----------------

    /// <summary>
    /// Kennungen der früheren Leiter mit zehn Herden (bis 969), die es nicht mehr gibt, auf den nächstliegenden heutigen Herd in
    /// derselben Richtung, kalt. Null, wenn die Kennung keine davon ist. Nur solange kein neuer Block die Nummer belegt.
    /// </summary>
    public static ushort? Retired(ushort id) => BlockRegistry.Exists(id) ? null : id switch
    {
        >= 954 and < 960 => Make(Kinds[3], false, id - 952), // Herd mit Bratenwender (ab 952, vier kalt, vier brennend)
        960 or 961 => Make(Kinds[2], false),                 // Kanonenofen → Gemauerter Herd
        >= 962 and < 970 => Make(Kinds[4], false, id - 962), // Küchenherd → Dampfherd
        _ => null,
    };

    /// <summary>
    /// Ein Herd als Gegenstand aus einem alten Spielstand: die damalige erste Kennung auf den heutigen Herd. Jede andere Kennung
    /// bleibt, wie sie ist (keine der alten Nummern ist heute selbst ein Gegenstand, außer 914).
    /// </summary>
    public static ushort UpgradeItem(ushort id) => id switch
    {
        916 => Kinds[0].First,
        924 or 926 => Kinds[1].First,
        934 or 936 => Kinds[2].First,
        944 or 952 => Kinds[3].First,
        960 when !BlockRegistry.Exists(id) => Kinds[2].First,
        962 when !BlockRegistry.Exists(id) => Kinds[4].First,
        _ => id,
    };

    // ---------------- Felder ----------------

    public const int SlotCount = 14;
    public const int FuelSlot = 0;
    public const int PotInputA = 1, PotOutputA = 2, ContentFirstA = 4;
    public const int UnusedSlot = 3;
    public const int PotInputB = 8, PotOutputB = 9, ContentFirstB = 10;
    /// <summary>Felder unter jedem Topf (wie an der Feuerstelle).</summary>
    public const int ContentSlots = Casting.ContentSlots;

    /// <summary>Feld „Garen“, „Fertig“ und erstes Inhaltsfeld von Topf 0 (A) oder 1 (B).</summary>
    public static int PotInput(int pot) => pot == 0 ? PotInputA : PotInputB;
    public static int PotOutput(int pot) => pot == 0 ? PotOutputA : PotOutputB;
    public static int ContentFirst(int pot) => pot == 0 ? ContentFirstA : ContentFirstB;

    public static bool IsPotInput(int slot) => slot is PotInputA or PotInputB;
    public static bool IsPotOutput(int slot) => slot is PotOutputA or PotOutputB;
    public static bool IsContent(int slot) =>
        slot >= ContentFirstA && slot < ContentFirstA + ContentSlots || slot >= ContentFirstB && slot < ContentFirstB + ContentSlots;

    /// <summary>Zu welchem Topf das Feld gehört (0 A, 1 B), −1 bei Brennstoff und Feld 3.</summary>
    public static int PotOf(int slot) =>
        slot is PotInputA or PotOutputA || slot >= ContentFirstA && slot < ContentFirstA + ContentSlots ? 0
        : slot is PotInputB or PotOutputB || slot >= ContentFirstB && slot < ContentFirstB + ContentSlots ? 1
        : -1;

    /// <summary>Hat dieser Herd das Feld?</summary>
    public static bool UsesSlot(StoveKind kind, int slot) =>
        slot == FuelSlot ? kind.HasFire : PotOf(slot) >= 0 && PotOf(slot) < kind.Pots;

    // ---------------- Sichtbares (siehe oben) ----------------

    public const int DisplayPotA = 0, DisplayPotB = 1, DisplayLength = 2;
}
