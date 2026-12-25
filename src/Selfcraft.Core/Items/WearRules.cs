namespace Selfcraft.Core.Items;

/// <summary>
/// Regel „Haltbarkeit“ (<see cref="Server.WorldSettings.ToolDurability"/>): Die Punkte eines Gegenstands bleiben in jeder Welt dieselben; hält alles
/// doppelt so lang, nutzt nur jede zweite Benutzung ab. So passen Gegenstände in jede Welt, und die Regel lässt sich jederzeit umstellen.
/// </summary>
public static class WearRules
{
    /// <summary>So viele Punkte kosten <paramref name="uses"/> Benutzungen; <paramref name="roll"/> (0 bis unter 1) entscheidet über den Bruchteil.</summary>
    public static int Points(int uses, double factor, double roll) =>
        factor == 1 ? uses : (int)System.Math.Floor(uses / System.Math.Max(0.01, factor) + roll);

    /// <summary>So viele Benutzungen hält etwas mit so vielen Punkten in der gezeigten Welt (<see cref="Help.Lexicon.Rules"/>). Nur zum Anzeigen.</summary>
    public static int Lasts(int points) => (int)System.Math.Round(points * (double)Help.Lexicon.Rules.ToolDurability);

    /// <summary>„41/60“: was noch bleibt, und wie viel es neu waren.</summary>
    public static string Text(int durability, int worn) => $"{Lasts(durability - worn)}/{Lasts(durability)}";
}
