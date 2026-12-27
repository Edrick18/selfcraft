using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Blasting;

/// <summary>Die drei Bomben von Vintage Story. Die Zahl steht in Spielständen (Blockkennungen): nur anhängen.</summary>
public enum BombKind : byte
{
    Ore,   // Erzbombe: holt Erz heraus, lässt das übrige Gestein fast stehen
    Stone, // Gesteinsbombe: räumt alles im Umkreis
    Scrap, // Schrottbombe: verletzt nur Lebewesen
}

/// <summary>
/// Sprengen wie in Vintage Story: Sprengpulver, Erz-, Gesteins- und Schrottbombe. Eine Bombe stellt man auf den Boden und zündet sie mit Fackel
/// oder Feuerbohrer; nach <see cref="FuseSeconds"/> geht sie hoch. Reine Regeln, die Sprengung selbst steht in GameServer.Blasting.cs.
/// </summary>
public static class Bombs
{
    public static ushort Powder => (ushort)(ItemIds.SecondRowFrom + (int)ContentId.Blasting * ContentPacks.ItemsPerPack);
    public static ushort IronOxide => (ushort)(Powder + 1);

    private static ushort FirstBlock => (ushort)(BlockIds.ContentFrom + (int)ContentId.Blasting * ContentPacks.BlocksPerPack);

    public static ushort Block(BombKind kind) => (ushort)(FirstBlock + (int)kind);

    /// <summary>Dieselbe Bombe mit brennender Lunte: nur in der Welt, unzerstörbar, bis sie knallt.</summary>
    public static ushort Lit(BombKind kind) => (ushort)(FirstBlock + Kinds + (int)kind);

    public const int Kinds = 3;

    public static readonly BombKind[] All = [BombKind.Ore, BombKind.Stone, BombKind.Scrap];

    public static BombKind? Unlit(ushort id) => id >= FirstBlock && id < FirstBlock + Kinds ? (BombKind)(id - FirstBlock) : null;

    public static bool IsLit(ushort id) => id >= FirstBlock + Kinds && id < FirstBlock + 2 * Kinds;

    public static BombKind? Of(ushort id) => Unlit(id) ?? (IsLit(id) ? (BombKind)(id - FirstBlock - Kinds) : null);

    public static string Name(BombKind kind) => kind switch { BombKind.Ore => "Erzbombe", BombKind.Stone => "Gesteinsbombe", _ => "Schrottbombe" };

    public static string Key(BombKind kind) => kind switch { BombKind.Ore => "ore_bomb", BombKind.Stone => "stone_bomb", _ => "scrap_bomb" };

    // ---------------- Zahlen wie in Vintage Story ----------------

    /// <summary>So lange brennt die Lunte.</summary>
    public const double FuseSeconds = 4;

    /// <summary>So schnell folgt eine zweite Bombe in der Nähe (Kettenreaktion).</summary>
    public const double ChainSeconds = 0.4;

    /// <summary>Sprengradius in Blöcken, je Block um bis zu <see cref="Jitter"/> mehr oder weniger.</summary>
    public const double Radius = 4, Jitter = 1;

    /// <summary>Die Erzbombe räumt Gestein, das kein Erz ist, nur so weit.</summary>
    public const double OreBombRockRadius = 1;

    /// <summary>Wie oft ein Block sich nach der Sprengung aufsammeln lässt.</summary>
    public const double OreDrop = 0.9, RockDrop = 0.25, StoneBombOreDrop = 0.2;

    /// <summary>So oft übersteht ein Kristall die Erzbombe; die Gesteinsbombe zerstört ihn immer.</summary>
    public const double CrystalDrop = 0.1;

    /// <summary>Bis hierher verletzt die Sprengung, die Schrottbombe weiter.</summary>
    public static double HurtRadius(BombKind kind) => kind == BombKind.Scrap ? 15 : 10;

    /// <summary>Schaden dicht an der Bombe; er fällt bis zum Rand auf null. Erzbombe wie in Vintage Story bis 8,2.</summary>
    public static float Damage(BombKind kind) => kind == BombKind.Scrap ? 12 : 8.2f;

    /// <summary>Schaden in diesem Abstand von der Mitte der Bombe.</summary>
    public static float DamageAt(BombKind kind, double distance) =>
        (float)(Damage(kind) * System.Math.Clamp(1 - (distance - 1) / (HurtRadius(kind) - 1), 0, 1));
}

/// <summary>Eisenoxidpulver aus der Mühle (und damit aus dem Pochwerk).</summary>
public static class BlastingItems
{
    public static IEnumerable<MachineRecipe> MillRecipes() =>
        Ores.IronChunks.Select(ore => new MachineRecipe(ContainerKind.Mill, ore, Bombs.IronOxide, 1, 4));
}
