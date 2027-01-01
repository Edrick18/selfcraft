using Selfcraft.Core.Server;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Content.Animals;

/// <summary>Was man einem Haustier aufgetragen hat.</summary>
public enum PetOrder : byte { Free, Follow, Stay, Guard }

/// <summary>Was ein Haustier lernen kann. Geübt wird es durch Belohnen gleich nach der Tat.</summary>
public enum PetSkill : byte { Stay, Herd, Warn, Bay, Fetch }

/// <summary>Was der Server zu einem Hund oder einer Katze weiß (an <see cref="BeastCare.Pet"/>).</summary>
public sealed class PetState
{
    public const int Skills = 5;

    /// <summary>Wem es gehört (klein geschrieben); leer: ein Streuner oder wild geboren.</summary>
    public string Owner { get; set; } = "";

    /// <summary>Zutrauen eines Streuners, 0 bis 1.</summary>
    public double Trust { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Farbe des Halsbands (<see cref="Items.Dye"/> + 1), 0: keins, 255: ungefärbt.</summary>
    public byte Collar { get; set; }

    public PetOrder Order { get; set; }

    /// <summary>Sein Platz: Dort bleibt es, dort wacht es, und dorthin kehrt es zurück.</summary>
    public Vec3d? Post { get; set; }

    /// <summary>Wie satt es ist, 0 bis 1.</summary>
    public double Food { get; set; } = 0.6;

    /// <summary>Spieltag der Geburt.</summary>
    public double BornAt { get; set; }

    public double[] Skill { get; set; } = new double[Skills];

    /// <summary>Rasse des Vaters, solange sie trächtig ist.</summary>
    public byte? Father { get; set; }

    // nur für die laufende Welt (Zeiten in Sekunden der Serveruhr)
    public PetPose Pose { get; set; }
    public double PoseUntil { get; set; }
    public double NextIdle { get; set; }
    public double HappyUntil { get; set; }
    public PetSkill? Deed { get; set; }      // wofür es jetzt belohnt werden könnte
    public double DeedAt { get; set; } = double.NegativeInfinity;
    public double FedAt { get; set; } = double.NegativeInfinity;
    public double NextWarn { get; set; }
    public double NextLook { get; set; }
    public int Foe { get; set; }             // verteidigt gegen dieses Wesen
    public double FoeUntil { get; set; }
    public int Quarry { get; set; }          // steht vor, stellt oder jagt es
    public double QuarryUntil { get; set; }
    public int Errand { get; set; }          // holt dieses Ding
    public double ErrandUntil { get; set; }
    public double NextErrand { get; set; }
    public Items.ItemStack Carries { get; set; }
    public double HerdUntil { get; set; }    // treibt das Vieh bis dahin
    public Vec3d? HerdTo { get; set; }
    public double NextDusk { get; set; }
    public double AlertUntil { get; set; }
    public Vec3d? AlertAt { get; set; }
    public double CallUntil { get; set; }    // gerufen
    public double Away { get; set; }         // so lange (Sekunden) ist der Besitzer schon zu weit weg
    public double VoiceAt { get; set; }
    public Queue<Vec3d>? Path { get; set; }
    public Vec3d PathTo { get; set; }
    public double NextPath { get; set; }
    public double Stuck { get; set; }
    public Vec3d StuckAt { get; set; }
    public BlockPos? Perch { get; set; }     // dorthin springt oder geht es zum Ruhen
    public double PerchUntil { get; set; }
    public double NextSurvey { get; set; }   // sieht sich nach Napf, Schlafplatz und Möbeln um
    public BlockPos? Bed { get; set; }
    public BlockPos? Bowl { get; set; }
    public List<BlockPos> Perches { get; } = [];
    public int Load { get; set; }            // trägt diesen kleinen Kadaver im Maul
    public double AteAt { get; set; }        // so lange frisst es schon
    public int Drives { get; set; }          // treibt gerade dieses Tier
    public double DrivesUntil { get; set; }
    public double Circle { get; set; }       // umkreist gestelltes Wild
    public double TruceUntil { get; set; }   // hat eben aufgegeben und greift so lange nichts an
    public double Curious { get; set; }      // Streuner: sieht sich Menschen so lange aus der Nähe an
    public bool Following { get; set; }
    public double StayedAt { get; set; }
    public bool Points { get; set; }         // steht nur vor, jagt nicht
    public double BayFrom { get; set; }
    public double NextPoint { get; set; }
    public double NextPerch { get; set; }
    public double IdleUntil { get; set; }
    public PetPose LastRest { get; set; }
    public bool Lost { get; set; }           // der Weg endet vor dem Ziel
    public double Posed { get; set; }        // hält still für ein Bild
    public PetLook? Sent { get; set; }

    public bool Owned => Owner.Length > 0;

    public double Knows(PetSkill s) => Skill[(int)s];

    public void Did(PetSkill s, double now) => (Deed, DeedAt) = (s, now);
}

/// <summary>Dasselbe im Spielstand.</summary>
public sealed class SavedPet
{
    public string Owner { get; set; } = "";
    public double Trust { get; set; }
    public string Name { get; set; } = "";
    public byte Collar { get; set; }
    public byte Order { get; set; }
    public double[]? Post { get; set; }
    public double Food { get; set; }
    public double BornAt { get; set; }
    public double[]? Skill { get; set; }
    public byte? Father { get; set; }
    public SavedContainer.SavedStack? Carried { get; set; }

    public static SavedPet? Of(PetState? p) => p is null ? null : new()
    {
        Owner = p.Owner, Trust = p.Trust, Name = p.Name, Collar = p.Collar, Order = (byte)p.Order, Post = p.Post is { } at ? [at.X, at.Y, at.Z] : null, Food = p.Food, BornAt = p.BornAt, Skill = [.. p.Skill], Father = p.Father,
        Carried = p.Carries.IsEmpty ? null : new() { Id = p.Carries.Id, Count = p.Carries.Count, Data = p.Carries.Data, Extra = p.Carries.Extra, Hue = p.Carries.Hue },
    };

    public PetState Load()
    {
        var p = new PetState
        {
            Owner = Owner ?? "", Trust = System.Math.Clamp(Trust, 0, 1), Name = PetNames.Clean(Name), Collar = Collar, Order = Enum.IsDefined((PetOrder)Order) ? (PetOrder)Order : PetOrder.Free,
            Post = Post is { Length: 3 } at ? new Vec3d(at[0], at[1], at[2]) : null, Food = System.Math.Clamp(Food, 0, 1), BornAt = BornAt, Father = Father,
        };
        if (Carried is { Id: > 0, Count: > 0 } c && Items.ItemRegistry.Known(c.Id)) p.Carries = new Items.ItemStack(c.Id, c.Count, c.Data, c.Extra) { Hue = c.Hue };
        for (int i = 0; i < PetState.Skills && i < (Skill?.Length ?? 0); i++) p.Skill[i] = System.Math.Clamp(Skill![i], 0, 1);
        return p;
    }
}

public static class PetNames
{
    public const int Longest = 20;

    /// <summary>Ein Name ohne Steuerzeichen und ohne Leerraum am Rand, höchstens <see cref="Longest"/> Zeichen.</summary>
    public static string Clean(string? text)
    {
        string t = new string([.. (text ?? "").Where(c => !char.IsControl(c))]).Trim();
        return t.Length > Longest ? t[..Longest].Trim() : t;
    }
}
