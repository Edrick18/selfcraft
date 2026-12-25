namespace Selfcraft.Core.World;

/// <summary>Sichtweite in Chunks: was das Spiel anbietet und was ein Server davon gewährt.</summary>
public static class ViewRange
{
    /// <summary>Kleinste und größte Sichtweite, die man einstellen kann (vorläufig; mehr, sobald das Zeichnen schneller ist).</summary>
    public const int Min = 2, Max = 16;

    /// <summary>Die Vorgabe. So weit schickt der Server auch, bis das Spiel seinen Wunsch meldet.</summary>
    public const int Start = 8;

    /// <summary>Was ein Spieler bekommt, der sich <paramref name="wish"/> wünscht: höchstens <paramref name="limit"/>, die Obergrenze des Servers.</summary>
    public static int Grant(int wish, int limit) => System.Math.Min(limit, System.Math.Clamp(wish, Min, Max));
}
