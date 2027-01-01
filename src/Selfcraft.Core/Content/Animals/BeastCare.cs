using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Content.Animals;

/// <summary>Regeln für das Heilen, Verbinden und Streicheln von Tieren.</summary>
public static class Care
{
    /// <summary>So viel Leben kommt je Spielstunde von selbst zurück (Vintage Story: 0,000333 je Spielsekunde, also 1,2 je Stunde).</summary>
    public const double HealPerHour = 1.2;

    /// <summary>Zahme heilen schneller, ebenso wohlgenährte, und einen Tag lang, wer gestreichelt wurde (vorläufig, von Claude gesetzt).</summary>
    public const double TameFactor = 1.5, FedFactor = 1.5, PettedFactor = 1.25, HungryFactor = 0.5;

    /// <summary>Ab hier gilt ein Tier als wohlgenährt, darunter als abgemagert (<see cref="Entities.Remains.NutritionClass"/>).</summary>
    public const double WellFed = 0.75, Starved = 0.25;

    public static double PerHour(bool tame, double nutrition, bool petted) =>
        HealPerHour * (tame ? TameFactor : 1) * (nutrition >= WellFed ? FedFactor : nutrition < Starved ? HungryFactor : 1) * (petted ? PettedFactor : 1);

    /// <summary>So viel Heilung aus Verbänden wartet höchstens im Körper; große Tiere vertragen mehr als ein Mensch.</summary>
    public static float PoolCap(CreatureDef def) => System.Math.Max(Items.Healing.PoolCap, def.Health * 0.6f);

    /// <summary>Ab dieser Generation lässt sich ein Tier streicheln (Vintage Story „pettable“); Küken, Frischlinge und Welpen schon in der ersten.</summary>
    public const int PetGeneration = 1;

    /// <summary>So lange wirkt das Streicheln (Spielstunden), und so lange genießt es das Tier (Sekunden): Vorher zählt kein zweites Mal.</summary>
    public const double PetHours = 24, PetSeconds = 2.4;

    /// <summary>So viel ruhiger hält ein gestreicheltes Tier beim Melken still.</summary>
    public const double PettedMilkUnrest = 0.5;

    // ---------------- Das Reittier bricht zusammen (Vintage Story „mortallywoundable“) ----------------

    /// <summary>So lange (Spielstunden) liegt es und wartet auf Hilfe, dann stirbt es.</summary>
    public const double DownHours = 24;

    /// <summary>Unter diesem Anteil des Lebens steht es nicht auf (Vintage Story: 6 von 30), und so viel hat es gleich nach dem Sturz.</summary>
    public const float RiseAt = 0.2f, DownWith = 0.05f;

    /// <summary>So lange (Sekunden) nach dem Zusammenbrechen tötet kein Treffer.</summary>
    public const double Grace = 1.5;
}

/// <summary>Was der Server zu Pflege und Geweih eines Tiers weiß (an <c>ServerEntity.Care</c>).</summary>
public sealed class BeastCare
{
    /// <summary>Stufe des Geweihs (<see cref="AntlerGrowth"/>); null: noch nicht bestimmt.</summary>
    public byte? Antlers { get; set; }

    /// <summary>Spielstunde der letzten Schur (<see cref="Wool.Fleece"/>); null: noch nie geschoren.</summary>
    public double? ShornAt { get; set; }

    /// <summary>Bis dahin (Spielstunden) wirkt das Streicheln.</summary>
    public double PetUntil { get; set; }

    /// <summary>Heilung aus Verbänden, die noch wirkt, und wie viel davon je Sekunde.</summary>
    public float HealLeft { get; set; }
    public float HealRate { get; set; }

    /// <summary>Zusammengebrochen: Bis dahin (Spielstunden) lässt es sich retten; 0: Es steht.</summary>
    public double DownUntil { get; set; }

    /// <summary>Hund oder Katze: Besitzer, Name, Können (Pets/PetState.cs); null bei allen anderen.</summary>
    public PetState? Pet { get; set; }

    // nur für die laufende Welt
    public double FellAt { get; set; } = double.NegativeInfinity;
    public double PetAt { get; set; } = double.NegativeInfinity;
    public int SentMarks { get; set; }

    public bool Empty => ShornAt is null && Antlers is (null or AntlerGrowth.Full) && PetUntil <= 0 && HealLeft <= 0 && DownUntil <= 0 && Pet is null;
}

/// <summary>Dasselbe im Spielstand.</summary>
public sealed class SavedCare
{
    public byte? Antlers { get; set; }
    public double PetUntil { get; set; }
    public float HealLeft { get; set; }
    public float HealRate { get; set; }
    public double DownUntil { get; set; }
    public double? ShornAt { get; set; }
    public SavedPet? Pet { get; set; }

    public static SavedCare? Of(BeastCare c) => c.Antlers is null && c.Empty ? null : new() { Antlers = c.Antlers, PetUntil = c.PetUntil, HealLeft = c.HealLeft, HealRate = c.HealRate, DownUntil = c.DownUntil, Pet = SavedPet.Of(c.Pet), ShornAt = c.ShornAt };

    public void To(BeastCare c) => (c.Pet, c.Antlers, c.PetUntil, c.HealLeft, c.HealRate, c.DownUntil, c.ShornAt) =
        (Pet?.Load(), Antlers is { } a ? (byte)(System.Math.Min(a & 7, AntlerGrowth.Full) | a & Wool.Fleece.Woolly) : null, PetUntil, System.Math.Max(0, HealLeft), System.Math.Max(0, HealRate), DownUntil, ShornAt);
}
