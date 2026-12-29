using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Sand und Kies halten nur, was unter ihnen liegt, wie in Vintage Story; sonst fällt nichts (vom Nutzer festgelegt). Hier stehen die Regeln
/// ohne Server, damit sie sich testen lassen; bewegt werden die Blöcke in <c>GameServer.Falling.cs</c>. Die Weltregel
/// <c>WorldSettings.FallingBlocks</c> stellt es ab. Alle Zahlen sind vorläufig, von Claude gesetzt.
/// </summary>
public static class Falling
{
    /// <summary>So viele Blöcke fallen höchstens gleichzeitig; der Rest wartet stehend, bis wieder Platz ist.</summary>
    public const int MostInAir = 200;

    /// <summary>So viele Stellen prüft der Server höchstens je Takt auf Halt.</summary>
    public const int ChecksPerTick = 256;

    /// <summary>Die vier Seiten, zu denen ein Block abrutschen kann; ihre Nummer geht mit übers Netz.</summary>
    public static readonly (int X, int Z)[] Sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Fällt der Block, sobald unter ihm nichts mehr trägt? Genau Sand, Kies (jeder Sorte) und steiniger Sand.</summary>
    public static bool IsLoose(ushort id) => id == BlockIds.StonySand || MoreSands.IsSand(id) || MoreSands.IsGravel(id);

    /// <summary>Gibt der Block nach, wenn etwas auf ihn fällt (Luft, Wasser, Gras und anderes, das man auch überbauen kann)?</summary>
    public static bool Yields(ushort id) =>
        id == BlockIds.Air || (BlockRegistry.IsLiquid(id) || BlockRegistry.Get(id).Replaceable) && ContainerRules.KindOf(id) == ContainerKind.None; // die Reuse steht im Wasser und trägt

    /// <summary>
    /// Kleines ohne festen Körper, das nur auf dem Boden steht (Fackel, Lampe, Setzling, Feldfrucht, loser Stein): Ein fallender Block wirft es
    /// um. Betten, Türen und alles mit Inhalt tragen ihn dagegen.
    /// </summary>
    public static bool Topples(ushort id)
    {
        var def = BlockRegistry.Get(id);
        return def is { Solid: false, NeedsSupport: true, Replaceable: false } && !Sleeping.Is(id) && ContainerRules.KindOf(id) == ContainerKind.None
               && (def.Material is BlockMaterial.None or BlockMaterial.Plant || id >= BlockIds.DetailFrom && id < BlockIds.WildsEnd);
    }

    /// <summary>Kommt ein fallender Block durch diesen hindurch?</summary>
    public static bool LetsThrough(ushort id) => Yields(id) || Topples(id);

    /// <summary>Höher als so viele Blöcke zählt eine Wand nicht: Von da an rutscht sie fast immer.</summary>
    public const int MostDrop = 6;

    /// <summary>
    /// So oft rutscht ein Block zur Seite, wenn es neben ihm <paramref name="drop"/> Blöcke hinuntergeht (<see cref="Drop"/>; Ergebnis 0 bis 1).
    /// Zwei Stufen halten meistens, eine hohe Wand kaum. Kies ist kantig und hält besser als Sand.
    /// </summary>
    public static double SlipChance(ushort id, int drop) => 1 - System.Math.Pow(MoreSands.IsGravel(id) ? 0.85 : 0.66, drop - 1);

    /// <summary>
    /// So viele Blöcke tief geht es zu dieser Seite hinunter, höchstens <see cref="MostDrop"/>. Bei 0 und 1 rutscht nichts: Eine einzelne Stufe
    /// bleibt stehen, und jeder Rutsch endet mindestens einen Block tiefer, also kommt alles einmal zur Ruhe.
    /// </summary>
    public static int Drop(IBlockAccess world, BlockPos pos, int side)
    {
        var (dx, dz) = Sides[side];
        int drop = 0;
        while (drop < MostDrop && Open(world, pos.Offset(dx, -drop, dz))) drop++;
        return drop;
    }

    private static bool Open(IBlockAccess world, BlockPos p) => p.Y >= 0 && world.IsLoaded(p.X, p.Y, p.Z) && Yields(world.GetBlock(p.X, p.Y, p.Z));

    /// <summary>
    /// Schaden für den, den der Block nach <paramref name="blocks"/> Blöcken Fall trifft (ein Spieler hat 15 Lebenspunkte). Sand tut wenig, Kies
    /// ist schwerer; mehr als <see cref="MostHurt"/> richtet ein einzelner Block nie an.
    /// </summary>
    public static float Hurt(ushort id, double blocks) => (float)System.Math.Min(MostHurt, System.Math.Max(0, blocks) * (MoreSands.IsGravel(id) ? 0.5 : 0.25));

    public const double MostHurt = 6;
}
