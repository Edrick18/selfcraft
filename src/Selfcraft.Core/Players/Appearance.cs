using System.Globalization;

namespace Selfcraft.Core.Players;

/// <summary>Was man an seiner Figur einstellen kann. Die Reihenfolge ist Teil der gespeicherten Zahl: neue nur hinten anhängen.</summary>
public enum Feature
{
    Build,
    Skin,
    Hair,
    HairColor,
    Eyes,
    Beard,
    Underwear,
}

/// <summary>Die Figur: breiter oder schmaler Oberkörper.</summary>
public enum BodyBuild { Broad, Slim }

public enum HairStyle { Short, SideParted, Tousled, Shoulder, Ponytail, Braid, Bun, Mohawk, Bald }

public enum BeardStyle { None, Stubble, Moustache, Goatee, Full, Long }

/// <summary>Eine Wahl eines Merkmals: Name im Menü und, bei Farben, die Farbe (0xRRGGBB).</summary>
public readonly record struct Choice(string Name, int? Rgb = null);

/// <summary>
/// Das Aussehen einer Spielerfigur, als eine Zahl: je Merkmal vier Bit (höchstens 16 Wahlen). Die 0 ist die bisherige Figur
/// (kräftig, kurzes braunes Haar, leinene Unterwäsche), sie gilt also auch, wenn nichts gespeichert ist. Kleidung gehört nicht zum
/// Aussehen: man stellt sie her und zieht sie an. Unbekannte Werte werden beim Lesen auf eine gültige Wahl umgebrochen, ein fremdes Spiel kann nichts Ungültiges schicken.
/// </summary>
public readonly record struct Appearance(ulong Code)
{
    private const int Bits = 4;

    private static readonly (string Name, Choice[] Choices)[] Table =
    [
        ("Statur", [new("kräftig"), new("schlank")]),
        ("Hautfarbe",
        [
            new("hell", 0xE6BF99), new("rosig", 0xEFC9B4), new("sehr hell", 0xF6DCC6), new("sandfarben", 0xD6A77A),
            new("oliv", 0xBE9266), new("braun", 0x9A6B45), new("dunkelbraun", 0x6E4A32), new("sehr dunkel", 0x4A3022),
        ]),
        ("Frisur",
        [
            new("kurz"), new("Seitenscheitel"), new("strubbelig"), new("schulterlang"), new("Pferdeschwanz"), new("Zopf"),
            new("Dutt"), new("Irokese"), new("Glatze"),
        ]),
        ("Haarfarbe",
        [
            new("braun", 0x523824), new("dunkelbraun", 0x33221A), new("schwarz", 0x17141A), new("hellbraun", 0x8A633C),
            new("blond", 0xC9A45C), new("hellblond", 0xE6D29A), new("rot", 0x9C4522), new("kupferrot", 0xC06A30),
            new("grau", 0x8E8B86), new("weiß", 0xDCD9D2),
        ]),
        ("Augenfarbe",
        [
            new("braun", 0x5A3A22), new("dunkel", 0x1F1A14), new("blau", 0x3A6FB5), new("grün", 0x4E8A48),
            new("grau", 0x6E7E88), new("bernstein", 0xA8701C),
        ]),
        ("Bart", [new("keiner"), new("Stoppeln"), new("Schnurrbart"), new("Kinnbart"), new("Vollbart"), new("langer Bart")]),
        ("Unterwäsche",
        [
            new("leinen", 0xC9B998), new("weiß", 0xE4E0D6), new("braun", 0x6B503A), new("grau", 0x77777C),
            new("schwarz", 0x2A2A2E), new("blau", 0x4073BF), new("rot", 0xA63A32), new("grün", 0x4F7A3A),
        ]),
    ];

    public static int FeatureCount => Table.Length;

    public static string NameOf(Feature feature) => Table[(int)feature].Name;

    public static IReadOnlyList<Choice> ChoicesOf(Feature feature) => Table[(int)feature].Choices;

    /// <summary>Die gewählte Nummer eines Merkmals, immer gültig.</summary>
    public int this[Feature feature] => (int)((Code >> ((int)feature * Bits)) & 15) % ChoicesOf(feature).Count;

    public Choice Chosen(Feature feature) => ChoicesOf(feature)[this[feature]];

    /// <summary>Dasselbe Aussehen mit einer anderen Wahl; über das Ende hinaus beginnt es wieder vorn (auch rückwärts).</summary>
    public Appearance With(Feature feature, int value)
    {
        int count = ChoicesOf(feature).Count, shift = (int)feature * Bits;
        ulong chosen = (ulong)((value % count + count) % count);
        return new Appearance((Code & ~(15UL << shift)) | (chosen << shift));
    }

    public BodyBuild Build => (BodyBuild)this[Feature.Build];
    public HairStyle Hair => (HairStyle)this[Feature.Hair];
    public BeardStyle Beard => (BeardStyle)this[Feature.Beard];

    /// <summary>Farbe eines Farb-Merkmals als 0xRRGGBB.</summary>
    public int Rgb(Feature feature) => Chosen(feature).Rgb ?? throw new ArgumentException($"{NameOf(feature)} ist keine Farbe", nameof(feature));

    public static Appearance Random(Random random)
    {
        var look = new Appearance(0);
        foreach (var feature in Enum.GetValues<Feature>()) look = look.With(feature, random.Next(ChoicesOf(feature).Count));
        return look;
    }

    /// <summary>Zum Speichern in den Einstellungen.</summary>
    public override string ToString() => Code.ToString("x", CultureInfo.InvariantCulture);

    /// <summary>Liest <see cref="ToString"/>; Unlesbares ergibt die Standardfigur.</summary>
    public static Appearance Parse(string? text) =>
        ulong.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong code) ? new Appearance(code) : default;
}
