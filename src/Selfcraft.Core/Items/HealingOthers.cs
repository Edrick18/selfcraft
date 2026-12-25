using Selfcraft.Core.Effects;

namespace Selfcraft.Core.Items;

/// <summary>
/// Heilmittel an anderen Spielern anwenden (Mehrspieler): Was man anlegt oder aufträgt, lässt sich einem anderen anlegen oder auftragen: Verbände, der
/// Verbandskasten, Umschläge und Salben. Was man trinkt oder kaut (Tees, Tinkturen, Tränke, Kräuter), wirkt nur bei einem selbst. Die Regel steht an dieser
/// einen Stelle (<see cref="CanTreat(ItemDef)"/>); Client, Server und Lexikon fragen sie, damit neue Heilmittel ohne Zutun die richtige Art bekommen.
/// Alle Zahlen sind vorläufig, von Claude gesetzt.
/// </summary>
public static class HealingOthers
{
    /// <summary>So weit (Blöcke, vom Auge bis zur Figur des anderen) reicht das Fadenkreuz beim Verarzten; weiter weg wird nur man selbst verarztet. Vorläufig, von Claude gesetzt.</summary>
    public const double Reach = 3.5;

    /// <summary>
    /// So weit dürfen Anwender und Verletzter laut Server höchstens auseinander stehen (Abstand der beiden Standorte). Etwas mehr als <see cref="Reach"/>,
    /// weil der Standort die Füße meint und die Meldungen der Bewegung ein wenig hinterherlaufen. Vorläufig, von Claude gesetzt.
    /// </summary>
    public const double ServerReach = 4.0;

    /// <summary>Lässt sich dieses Heilmittel einem anderen anlegen oder auftragen? Ja bei Verbänden, Umschlägen und Salben (<see cref="UseMotion.StyleOf(ItemDef)"/> ist Wickeln, Streichen oder Andrücken).</summary>
    public static bool CanTreat(ItemDef def) => def.Heal is not null && UseMotion.StyleOf(def) is UseStyle.Wrap or UseStyle.Smear or UseStyle.Press;

    public static bool CanTreat(ushort id) => ItemRegistry.Exists(id) && CanTreat(ItemRegistry.Get(id));

    /// <summary>
    /// So hoch (Blöcke über den Füßen) liegt die Brust eines Spielers für die Sichtlinie des Servers: das Ziel ist die Mitte des Rumpfs, nicht Kopf oder Füße,
    /// damit eine Kante knapp daneben nicht ablehnt, was man sieht. Liegt einer im Schlafplatz, liegt der Punkt gleich über dem Bett.
    /// </summary>
    public const double ChestHeight = 1.2;

    /// <summary>Der gemeldete Bruchteil bei vollem Leben (das Byte ganz voll); 0 meldet einen Toten.</summary>
    public const byte FullFraction = 255;

    /// <summary>So nah am höchsten Leben gilt es als voll: dieselbe Schwelle wie beim Server (<c>Vitals.CanHeal</c>), damit Spiel und Server über „verletzt“ nie verschieden urteilen.</summary>
    public const float FullTolerance = 0.01f;

    /// <summary>
    /// Der Bruchteil des Lebens als Byte für die Meldung an die Mitspieler: 0 für wen tot ist, 255 für volles Leben, dazwischen anteilig; wer lebt, bekommt
    /// mindestens 1 (und wer nicht voll ist, höchstens 254), damit „tot“ und „gesund“ nie mit „verletzt“ verwechselt werden. Voll ist, wer höchstens
    /// <see cref="FullTolerance"/> unter dem höchsten Leben liegt.
    /// </summary>
    public static byte FractionByte(float health, float maxHealth)
    {
        if (!(health > 0) || !(maxHealth > 0)) return 0; // tot (und alles, was keine Zahl ist)
        if (health >= maxHealth - FullTolerance) return FullFraction;
        return (byte)System.Math.Clamp((int)System.MathF.Round(health / maxHealth * FullFraction), 1, FullFraction - 1);
    }

    /// <summary>Der Bruchteil 0..1 zu einem gemeldeten Byte (<see cref="FractionByte"/>).</summary>
    public static float FractionOf(byte fraction) => fraction / (float)FullFraction;

    /// <summary>
    /// Braucht dieser Mitspieler ein Heilmittel? <paramref name="fraction"/> ist der Bruchteil seines Lebens (0..1, wie der Server ihn meldet): ja, wenn er
    /// lebt (mehr als 0) und nicht ganz voll ist (weniger als 1). Wer volles Leben hat, wird beim Zielen nicht zum Ziel, wer tot ist, auch nicht.
    /// </summary>
    public static bool NeedsHealing(float fraction) => fraction > 0f && fraction < 1f;

    /// <summary>Wie <see cref="NeedsHealing(float)"/>, für das gemeldete Byte.</summary>
    public static bool NeedsHealing(byte fraction) => NeedsHealing(FractionOf(fraction));

    /// <summary>
    /// Wen trifft das Fadenkreuz: von den Spielern auf dem Blickstrahl (Kennung, Abstand, gemeldeter Bruchteil des Lebens) der nächste, der ein Heilmittel braucht
    /// (<see cref="NeedsHealing(byte)"/>). Wer gesund ist, zählt nicht und verdeckt auch niemanden hinter sich; gibt es keinen, ist das Ergebnis leer.
    /// </summary>
    public static (int Id, double Distance)? Nearest(IEnumerable<(int Id, double Distance, byte Fraction)> hits)
    {
        (int Id, double Distance)? best = null;
        foreach (var (id, distance, fraction) in hits)
            if (NeedsHealing(fraction) && (best is null || distance < best.Value.Distance)) best = (id, distance);
        return best;
    }

    /// <summary>Alle Heilmittel, die sich bei anderen anwenden lassen (für das Lexikon und die Tests).</summary>
    public static IEnumerable<ItemDef> All() => ItemRegistry.All.Where(CanTreat);
}
