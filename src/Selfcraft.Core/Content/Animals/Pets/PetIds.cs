namespace Selfcraft.Core.Content.Animals;

/// <summary>Nummern der Haustiere im Paket Animals: Blöcke 62000–62199, Gegenstände 29130–29199, Rezepte 52010–52199, Probelauf 11400–11449.</summary>
public static class PetIds
{
    // ---------------- Gegenstände ----------------
    public const ushort Collar = 29130, Treat = 29131, Whistle = 29132;

    // ---------------- Blöcke ----------------

    /// <summary>Körbchen mit Kissen; die Hundehütte in vier Richtungen.</summary>
    public const ushort Basket = 62000, Kennel = 62004;

    /// <summary>Napf: leer und mit ein bis drei Portionen.</summary>
    public const ushort Bowl = 62008;
    public const int BowlPortions = 3;

    /// <summary>Mausefalle: entspannt, gespannt mit Köder, zugeschnappt mit Maus; je vier Richtungen.</summary>
    public const ushort Trap = 62012, TrapSet = Trap + 4, TrapFull = Trap + 8, TrapEnd = Trap + 12;

    public const int FirstRecipe = 52010;

    public static bool Is(ushort id) => id == Basket || IsKennel(id) || IsBowl(id) || IsTrap(id);

    public static bool IsKennel(ushort id) => id is >= Kennel and < Kennel + 4;
    public static bool IsBowl(ushort id) => id is >= Bowl and <= Bowl + BowlPortions;
    public static bool IsTrap(ushort id) => id is >= Trap and < TrapEnd;

    /// <summary>Hier schläft ein Hund oder eine Katze gern.</summary>
    public static bool IsBed(ushort id) => id == Basket || IsKennel(id);

    public static int Portions(ushort id) => IsBowl(id) ? id - Bowl : 0;

    /// <summary>Der Gegenstand zu einem Block: Hütte, leerer Napf, entspannte Falle.</summary>
    public static ushort ItemOf(ushort id) => IsKennel(id) ? Kennel : IsBowl(id) ? Bowl : IsTrap(id) ? Trap : id;

    /// <summary>Erste Kennung derselben Form in anderer Richtung; 0: nicht unser Block.</summary>
    public static ushort FacingBase(ushort id) => IsKennel(id) ? Kennel : IsTrap(id) ? (ushort)(id - (id - Trap) % 4) : (ushort)0;

    /// <summary>Dieselbe Falle in einem anderen Stand (<see cref="Trap"/>, <see cref="TrapSet"/>, <see cref="TrapFull"/>).</summary>
    public static ushort TrapIn(ushort id, ushort state) => (ushort)(state + (id - Trap) % 4);

    /// <summary>In diese Richtung (X, Z) zeigt die Öffnung einer Hütte: zu dem, der sie hingestellt hat.</summary>
    public static (int X, int Z) Opening(ushort id) => World.Facings.Dir(id - Kennel) is var (x, z) ? (-x, -z) : default;

    /// <summary>Wände und Dach einer Hütte, an denen man anstößt; vorn steht sie offen, innen ist Platz für einen Hund.</summary>
    public static World.GateBox[] Walls(ushort id)
    {
        // wie das Modell: die Öffnung nach Westen, dann gedreht
        World.GateBox[] west = [new(1, 0, 1, 15, 13, 2), new(1, 0, 14, 15, 13, 15), new(14, 0, 2, 15, 13, 14), new(0, 13, 0, 16, 16, 16)];
        for (int k = (id - Kennel + 3) & 3; k > 0; k--)
            for (int i = 0; i < west.Length; i++)
                west[i] = west[i] with { X0 = (byte)(16 - west[i].Z1), X1 = (byte)(16 - west[i].Z0), Z0 = west[i].X0, Z1 = west[i].X1 };
        return west;
    }

    /// <summary>Was das Schild beim Anvisieren über den Zustand sagt.</summary>
    public static string InfoOf(ushort id) => IsBowl(id) ? Portions(id) == 0 ? "leer" : $"{Portions(id)} von {BowlPortions} Portionen"
        : IsTrap(id) ? id >= TrapFull ? "hat eine Maus gefangen" : id >= TrapSet ? "gespannt" : "ohne Köder" : "";
}
