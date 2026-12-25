namespace Selfcraft.Core.World;

/// <summary>Was an einer Stelle mit den Jahreszeiten wechselt.</summary>
public enum SeasonKind : byte
{
    Ice,   // oberster Wasserblock: Wasser oder Eis
    Firn,  // Boden an der Schneegrenze: Firn oder das, was darunter liegt
    Patch, // Schneefleck auf dem Boden unter der Schneegrenze: Schneeschicht oder nichts
}

/// <summary>
/// Eine Stelle, die im Lauf des Jahres friert und taut. <paramref name="X"/> und <paramref name="Z"/> liegen im Chunk (0 bis 31),
/// <paramref name="Y"/> ist die Welthöhe. Gefroren ist sie an Tagen, an denen der Ersatz für das Jahresmittel (<see cref="SeasonFrost.Ice"/>
/// oder <see cref="SeasonFrost.Firn"/>) unter <paramref name="Cold"/> liegt. Beim Firn ist <paramref name="Depth"/> die Tiefe unter der
/// Oberfläche, <paramref name="Over0"/> und <paramref name="Over1"/> sind der getaute Boden in Tiefe 0 und 1, und unter
/// <paramref name="Snow"/> liegt auf dem ausgetauten Boden noch ein Schneefleck.
/// </summary>
public readonly record struct SeasonSpot(SeasonKind Kind, byte X, byte Y, byte Z, byte Depth, float Mean, float Cold, float Snow,
    ushort Frozen, ushort Thawed, ushort Over0, ushort Over1);

/// <summary>Alle Stellen eines Chunks, die mit den Jahreszeiten wechseln, und für welchen Tag sie zuletzt eingestellt wurden.</summary>
public sealed class SeasonSpots(SeasonSpot[] spots)
{
    public SeasonSpot[] Spots { get; } = spots;

    /// <summary>Spieltag, dessen Zustand der Chunk zeigt; −1 heißt noch gar nicht eingestellt.</summary>
    public int Day { get; set; } = -1;

    public bool Settled => Day >= 0;
}
